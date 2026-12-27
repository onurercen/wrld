using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AsfaltSehir.EditorTools
{
    /// <summary>
    /// Otomatik duman testi: editör "-asfaltShot &lt;klasör&gt; [senaryo]" argümanıyla açılırsa sahneyi oynatır,
    /// senaryodaki adımları sırayla yürütür (ışınla, girdi ver, bekle, ekran görüntüsü al) ve kapanır.
    /// Senaryolar: "yerler" (varsayılan: şehir test noktaları), "surus" (araba).
    /// Normal kullanımda hiçbir şey yapmaz.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoShot
    {
        struct Step { public float wait; public Action act; public string shot; public Func<bool> until; public string what; }
        [Serializable] class LmCol { public float x0, x1, z0, z1, h, cx, cz, r; }
        [Serializable] class LmInfo { public LmCol[] cols; }
        static readonly List<Step> steps = new List<Step>();
        static string dir, scen = "yerler"; static double t0 = -1; static int idx = -1;

        static PlayerController Pl => Object.FindAnyObjectByType<PlayerController>();
        static CameraRig Rig => Object.FindAnyObjectByType<CameraRig>();
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);

        static AutoShot()
        {
            var args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-asfaltShot");
            if (k < 0 || k + 1 >= args.Length) return;
            dir = args[k + 1];
            if (k + 2 < args.Length && !args[k + 2].StartsWith("-")) scen = args[k + 2];
            // 6000.6'da SessionState yeni editör sürecine taşınabiliyor (Unity Data Store arkada açık kalırsa):
            // önceki testin "bitti" bayrağı yeni testi açılır açılmaz kapatıyordu. Bayraklar süreç kimliğine bağlanır.
            int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
            if (SessionState.GetInt("asfaltShotPid", 0) != pid)
            {
                SessionState.SetInt("asfaltShotPid", pid);
                SessionState.EraseBool("asfaltShotDone"); SessionState.EraseBool("asfaltShotStarted");
            }
            EditorApplication.update += Tick;
        }

        static void Do(Action a, float wait = 0) => steps.Add(new Step { act = a, wait = wait });
        static void Shot(string name, float wait = .6f) => steps.Add(new Step { shot = name, wait = wait });
        /// <summary>Koşul sağlanana kadar (en çok max sn) bekle; zaman aşımı günlüğe yazılır.</summary>
        static void Until(string what, Func<bool> c, float max) => steps.Add(new Step { until = c, wait = max, what = what });
        static Func<bool> untilFn; static double untilEnd; static string untilWhat;

        // ---------- donma bekçisi ----------
        // Adımlar gerçek saatle, oyun ise kareyle ilerler. Editör kare üretmeyi keserse (ör. pencere odağı gidince) adımlar boşa
        // akıp anlamsız sonuç yazıyordu. Kare gelmediği sürece adım saati de durur; çok uzarsa koşu geçersiz sayılır.
        // Çıkış kodu: 0 tamamlandı, 2 zaman aşımı, 3 geçersiz (oyun dondu).
        const double StallMin = .5, StallMax = 20; const int MinFrames = 3;
        static int lastFrame = -1, stepFrame, exitCode; static double lastAdv, lastTick, stalled; static bool inStall;

        /// <summary>Kare ilerlemiyorsa bekleyen adımların saatini kaydırır; koşu geçersizse editörü kapatıp false döner.</summary>
        static bool Alive(double now)
        {
            double dt = now - lastTick; lastTick = now;
            if (lastFrame < 0 || Time.frameCount != lastFrame)
            {
                if (inStall) { Log($"DONMA bitti: {now - lastAdv:F1} sn kare gelmedi (adım {idx}, kare {Time.frameCount})"); inStall = false; }
                lastFrame = Time.frameCount; lastAdv = now; return true;
            }
            if (now - lastAdv < StallMin) return true;
            if (!inStall) { inStall = true; Log($"DONMA: kare {lastFrame} ilerlemiyor (adım {idx}, odak {UnityEditorInternal.InternalEditorUtility.isApplicationActive}, arka planda çalış {Application.runInBackground})"); }
            stalled += dt; t0 += dt; untilEnd += dt;
            if (now - lastAdv < StallMax) return true;
            Log($"GEÇERSİZ: oyun {StallMax:F0} sn boyunca kare üretmedi (adım {idx}/{steps.Count}, kare {lastFrame}); sonuçlar kullanılamaz, testi yeniden çalıştır");
            exitCode = 3; Finish(); return false;
        }

        static void Finish()
        {
            Log($"KOŞU BİTTİ: kod {exitCode}, {Time.frameCount} kare, donma {stalled:F1} sn");
            GameInput.ForceMove = null; SessionState.SetBool("asfaltShotDone", true); EditorApplication.Exit(exitCode);
        }

        static void Teleport(float x, float z, float yaw, float pitch, float dist)
        {
            var pl = Pl; var rig = Rig;
            pl.x = x; pl.z = z; pl.y = Net.GY(x, z); rig.yaw = yaw; rig.pitch = pitch; rig.dist = dist;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ChunkManager.I.UpdateChunks(x, z, 200);
            Log($"ışınlandı ({x},{z}) kurulum {sw.ElapsedMilliseconds} ms");
        }

        static void FreeCam(float cx, float cy, float cz, float tx, float ty, float tz)
        {
            Rig.enabled = false; var c = Camera.main.transform; c.position = Ct.W(cx, cy, cz); c.LookAt(Ct.W(tx, ty, tz));
        }

        static void Build()
        {
            steps.Clear();
            if (scen == "surus")
            {
                Car taxi = null;
                Do(() => Teleport(8.5f, 27, 0, .35f, 8), 1);   // taksinin (5.9, 25) yanı
                Shot("surus0_baslangic");
                Do(() => { var it = Pl.Interaction(); Log("ipucu: " + it.text); it.fn?.Invoke(); taxi = Pl.pcar; Log("arabada mı: " + Pl.inCar); });
                Do(() => GameInput.ForceMove = new Vector2(0, 1), 3);
                Do(() => Log($"3 sn gaz: hız {Mathf.Abs(taxi.v) * 3.6f:F0} km/h, konum ({taxi.x:F1},{taxi.z:F1})"));
                Shot("surus1_gaz");
                Do(() => GameInput.ForceMove = new Vector2(1, 1), 1.2f);
                Do(() => Log($"sağa dönüş: yön {taxi.h * Mathf.Rad2Deg:F0}°, konum ({taxi.x:F1},{taxi.z:F1})"));
                Shot("surus2_donus");
                Do(() => GameInput.ForceMove = new Vector2(0, 1), 5);   // düz git: bir şeye çarpmalı
                Do(() =>
                {
                    bool inside = false;
                    foreach (var c in ChunkManager.I.NearCols(taxi.x, taxi.z)) if (c.Contains(taxi.x, taxi.z, 0)) inside = true;
                    Log($"5 sn düz: hız {Mathf.Abs(taxi.v) * 3.6f:F0} km/h, konum ({taxi.x:F1},{taxi.z:F1}), bina içinde mi: {inside}, su: {City.Water(taxi.x, taxi.z)}");
                });
                Shot("surus3_carpma");
                Do(() => { GameInput.ForceMove = new Vector2(0, 0); GameInput.ForceJump = true; }, 2);
                Do(() => { GameInput.ForceJump = false; Log($"el freni: hız {Mathf.Abs(taxi.v) * 3.6f:F1} km/h"); var it = Pl.Interaction(); Log("ipucu: " + it.text); it.fn?.Invoke(); Log($"indi, arabada mı: {Pl.inCar}, oyuncu ({Pl.x:F1},{Pl.z:F1})"); });
                Do(() => GameInput.ForceMove = null, .5f);
                Shot("surus4_indi");
                return;
            }
            if (scen == "olcum")
            {
                // editör odaksızken kareyi ~30 fps'e kısıyor; bu yüzden duvar saati değil, ana iş parçacığının
                // PlayerLoop süresi (betikler + kamera çizimi komutları) ve render iş parçacığı süresi ölçülür
                Unity.Profiling.ProfilerRecorder loop = default, rend = default;
                void Bench(string tag, System.Action setup)
                {
                    Do(() => setup(), 1);
                    Do(() => { loop = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop", 60);
                               rend = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Camera.Render", 60); }, 2.5f);
                    Do(() => {
                        double Avg(Unity.Profiling.ProfilerRecorder r) { if (r.Count == 0) return -1; double t = 0; for (int i = 0; i < r.Count; i++) t += r.GetSample(i).Value; return t / r.Count / 1e6; }
                        Log($"ÖLÇÜM {tag}: PlayerLoop {Avg(loop):F2} ms, Camera.Render {Avg(rend):F2} ms ({loop.Count} kare)"); loop.Dispose(); rend.Dispose(); });
                }
                GameObject W() => ChunkManager.I.gameObject;
                GameObject Child(string n) => W().transform.Find(n).gameObject;
                Do(() => Teleport(8.5f, 27, .6f, .5f, 30), 3);
                for (int r = 0; r < 2; r++) Bench("tekrar" + r, () => { });
                Do(() => Log($"bellek: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB, nesne: {Object.FindObjectsByType<Transform>().Length}, mesh: {Resources.FindObjectsOfTypeAll<Mesh>().Length}, malzeme: {Resources.FindObjectsOfTypeAll<Material>().Length}"));
                Bench("hepsi", () => { });
                Bench("yayasız", () => Child("Yayalar").SetActive(false));
                Bench("yayasız+trafiksiz", () => { Child("Trafik").SetActive(false); });
                Bench("+simge yok", () => { foreach (Transform t in W().transform) if (t.name != "Trafik" && t.name != "Yayalar" && !t.name.StartsWith("Blok")) t.gameObject.SetActive(false); });
                Bench("+gölge yok", () => QualitySettings.shadows = ShadowQuality.Disable);
                return;
            }
            if (scen == "trafik")
            {
                var pos = new Dictionary<Car, Vector2>();
                void Stats(string tag)
                {
                    int ai = 0, inside = 0, wet = 0; foreach (var c in Cars.all) { if (!c.ai) continue; ai++;
                        foreach (var col in ChunkManager.I.NearCols(c.x, c.z)) if (col.h > 1.5f && col.Contains(c.x, c.z, -.3f)) { inside++; break; }
                        if (City.Water(c.x, c.z) && Net.GY(c.x, c.z) < .1f) wet++; }
                    Log($"{tag}: araba(ai) {ai - Traffic.buses.Count}, otobüs {Traffic.buses.Count}, yaya {Object.FindAnyObjectByType<Peds>().Count}, bina içinde {inside}, suda {wet}; göbeğe giriş {Traffic.nRb}, caddeye giriş {Traffic.nAve}, caddeden çıkış {Traffic.nAveOut}");
                }
                void Snap() { pos.Clear(); foreach (var c in Cars.all) pos[c] = new Vector2(c.x, c.z); }
                void Moved(string tag)
                {
                    int n = 0, still = 0; float sum = 0;
                    foreach (var kv in pos) { var c = kv.Key; if (!Cars.all.Contains(c) || !c.ai || c.bl) continue; float d = Vector2.Distance(kv.Value, new Vector2(c.x, c.z)); n++; sum += d; if (d < 1) still++; }
                    float bs = 0; foreach (var b in Traffic.buses) if (pos.TryGetValue(b, out var p0)) bs += Vector2.Distance(p0, new Vector2(b.x, b.z));
                    Log($"{tag}: {n} araba ort. {(n > 0 ? sum / n : 0):F1} m gitti, duran {still}; otobüsler ort. {bs / Mathf.Max(1, Traffic.buses.Count):F1} m");
                }
                Do(() => Teleport(8.5f, 27, .6f, .5f, 30), 3);
                Do(() => { Stats("başlangıç"); Snap(); }, 5);
                Do(() => Moved("5 sn"));
                Shot("trafik0_ev");
                Do(() => { Snap(); }, 20);
                Do(() => { Moved("20 sn"); Stats("20 sn sonra"); });
                // hedefli çekimler: kamerayı bir aracın arkasına/üstüne koy
                void Follow(System.Func<Car> pick, string name, float back, float up)
                {
                    Do(() =>
                    {
                        var c = pick();
                        if (c == null) { Log(name + ": uygun araç yok"); return; }
                        Log($"{name}: ({c.x:F0},{c.z:F0}) hız {c.sp * 3.6f:F0} km/h{(c.rb != null ? " göbekte" : "")}{(c.av != null ? " caddede: " + Net.AVE[c.av.k].name : "")}{(c.bl ? " hat " + Traffic.BLINES[c.li].no + ", sıradaki durak " + Traffic.BSTOPS[Traffic.BLINES[c.li].stopI[c.si]].name : "")}");
                        Rig.enabled = false; var cam = Camera.main.transform;
                        cam.position = Ct.W(c.x - c.dx * back + c.dz * back * .5f, up, c.z - c.dz * back - c.dx * back * .5f); cam.LookAt(Ct.W(c.x, 1, c.z));
                    }, .05f);
                    Shot(name, .05f);
                }
                Car Find(System.Func<Car, bool> f2) { Car best = null; float bd = 1e9f; foreach (var c in Cars.all) if (c.ai && f2(c)) { float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(Pl.x, Pl.z)); if (d < bd) { bd = d; best = c; } } return best; }
                Do(() => { var b = Traffic.buses[0]; Teleport(b.x, b.z, 0, .3f, 8); }, 4);
                Follow(() => Traffic.buses[0], "trafik1_otobus", 16, 9);
                Do(() => Teleport(64, 790, 3.4f, .7f, 40), 1);
                for (int k = 0; k < 40; k++) Do(() => { }, .5f); // göbeğe araba girmesini bekle (çekim aşağıda koşullu)
                Follow(() => Find(c => c.rb != null), "trafik2_gobek", 14, 10);
                Do(() => Teleport(-205, -170, 2.6f, .45f, 26), 6);
                Car tc = null;
                Do(() =>
                {
                    int bk = 0; float bd = 1e9f;   // oyuncuya en yakın ana cadde (ara sokak değil)
                    for (int k = 0; k < Net.AVE.Count; k++) { if (Net.AVE[k].minor) continue; foreach (var g in Net.AVE[k].segs) { float d = Net.SegDist(Pl.x, Pl.z, g); if (d < bd) { bd = d; bk = k; } } }
                    var A = Net.AVE[bk]; tc = Traffic.I.SpawnOnAve(bk, A.len - 40, 1);
                    Log($"test arabası: {A.name} (uzunluk {A.len:F0} m), s={A.len - 40:F0}");
                }, 1);
                Follow(() => tc, "trafik3_cadde", 12, 7);
                Do(() => { }, 6);
                Do(() =>
                {
                    bool inside = false; foreach (var col in ChunkManager.I.NearCols(tc.x, tc.z)) if (col.h > 1.5f && col.Contains(tc.x, tc.z, -.3f)) inside = true;
                    Log($"6 sn sonra test arabası: caddede mi {tc.av != null}, ({tc.x:F1},{tc.z:F1}) yön ({tc.dx:F2},{tc.dz:F2}), bina içinde {inside}, cadde çıkışı {Traffic.nAveOut}");
                });
                Follow(() => tc, "trafik3b_cikis", 12, 7);

                Do(() => Teleport(8.5f, 27, .6f, .5f, 30), 3);
                Do(() =>
                {
                    var P = Object.FindAnyObjectByType<Peds>(); int bk = 0; float bd = 1e9f;
                    for (int k = 0; k < P.Count; k++) { var v = P.Info(k); float d = Vector2.Distance(new Vector2(v.x, v.y), new Vector2(Pl.x, Pl.z)); if (d < bd) { bd = d; bk = k; } }
                    var w = P.Info(bk); Log($"yaya ({w.x:F0},{w.y:F0})");
                    FreeCam(w.x + 6, 4, w.y + 6, w.x, 1, w.y);
                }, .05f);
                Shot("trafik4_yaya", .05f);
                return;
            }
            if (scen == "vagon")
            {
                Do(() =>
                {
                    Metro.Train T = null; foreach (var t in Metro.I.trains) if (!Metro.LINES[t.li].over) { T = t; break; }
                    Pl.BoardTrain(T); Log("vagon: " + Metro.LINES[T.li].name);
                }, 2f);
                Shot("vagon0_ileri");
                Do(() => { Rig.pitch = 1.2f; }, .5f); Shot("vagon1_asagi");
                Do(() => { Rig.pitch = .1f; Rig.yaw = Mathf.PI / 2; Pl.rx = 0; Pl.rz = 0; }, .5f); Shot("vagon2_yan");
                Do(() => { Rig.yaw = 0; Pl.rz = 5; }, .5f); Shot("vagon3_geri");
                return;
            }
            if (scen == "kapi")
            {   // peronda tren gelişi: yaklaşma, kapı açılma, açık kapıdan içerisi, kapanma; yer altı + Overground
                int ai = -1; Metro.Train T = null; int stI = -1;
                Do(() =>
                {
                    ap = Pl.gameObject.AddComponent<Autopilot>(); float best = 1e9f;
                    for (int i = 0; i < Metro.ACC.Length; i++)
                    {
                        var A = Metro.ACC[i]; if (A.over || A.bld) continue; if (Hall.Y - Metro.STN[A.st].y > 28) continue;
                        float e = Metro.I.Eta(i), sc = e < 45 ? 1000 + e : e - 45; if (sc < best) { best = sc; ai = i; }
                    }
                    var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir; stI = Ac.st;
                    Teleport(Ac.kx + D.x * 4, Ac.kz + D.z * 4, Mathf.Atan2(D.x, D.z), .35f, 6);
                    Log($"giriş: {Metro.STN[Ac.st].name} ({Metro.LINES[Metro.STN[Ac.st].line].name}), tren ~{Metro.I.Eta(ai)} sn");
                }, 2.5f);
                Do(() => { var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir; ap.pts.Enqueue(() => new Vector2(Ac.kx - D.x * 2, Ac.kz - D.z * 2)); });
                Until("salona inildi", () => Pl.ms == "hall", 15);
                HallDown("kapi_");
                Do(() => { ap.pts.Clear(); GameInput.ForceMove = null; Log("peron: " + Where()); var st = Metro.STN[stI]; Rig.yaw = Mathf.Atan2(st.dir.x, st.dir.z) + Mathf.PI / 2; Rig.pitch = .15f; }, .5f);
                Until("tren yaklaşıyor", () => { foreach (var t in Metro.I.trains) { if (t.li != Metro.STN[stI].line || t.dwell) continue; var st = Metro.STN[stI]; var c = t.cars[1].position; if (Mathf.Abs(Metro.LINES[t.li].y - st.y) < 3 && Vector2.Distance(new Vector2(c.x, -c.z), new Vector2(st.x, st.z)) < 70) { T = t; return true; } } return false; }, 200);
                Shot("kapi1_yaklasma", .1f);
                Until("durdu", () => T.dwell && T.st == stI, 30);
                Shot("kapi2_durdu", .1f);
                Until("kapı yarı", () => T.door > .45f, 10); Shot("kapi3_aciliyor", .0f);
                Until("kapı açık", () => T.door > .99f, 10); Shot("kapi4_acik", .1f);
                Do(() => { var c = T.cars[1].position; Rig.enabled = false; var cam = Camera.main.transform; var side = T.cars[1].right; var pp = new Vector3(Pl.x, 0, -Pl.z); float sd = Mathf.Sign(Vector3.Dot(pp - c, side)); cam.position = c + side * sd * 4.2f + Vector3.up * .3f + T.cars[1].forward * 3; cam.LookAt(c + T.cars[1].forward * 3 + Vector3.up * .1f); }, .3f);
                Shot("kapi5_icerisi_yakin", .1f);
                Do(() => { var c = T.cars[1].position; var cam = Camera.main.transform; var side = T.cars[1].right; var pp = new Vector3(Pl.x, 0, -Pl.z); float sd = Mathf.Sign(Vector3.Dot(pp - c, side)); cam.position = c + side * sd * 3.0f + Vector3.up * .1f + T.cars[1].forward * 4.2f; cam.LookAt(c - side * sd * 1f + T.cars[1].forward * 3); }, .3f);
                Shot("kapi6_kapidan", .1f);
                Do(() => Rig.enabled = true);
                Until("kapı kapanıyor", () => T.door < .6f && T.door > .2f, 40); Shot("kapi7_kapaniyor", .0f);
                Until("kalktı", () => !T.dwell, 10); Do(() => { }, 1.5f); Shot("kapi8_kalkis", .1f);
                // içeriden: bin, sonraki istasyonda kapı açılırken
                Until("sonraki tren kapıda", () => Pl.Interaction().fn != null && Pl.Interaction().text.Contains("board"), 200);
                Do(() => { Pl.Interaction().fn?.Invoke(); Rig.yaw = Mathf.PI / 2; Rig.pitch = .1f; Log("bindi: " + Where()); }, 1f);
                Shot("kapi9_ic_kapi_acik", .1f);
                Until("kapı kapandı", () => Pl.train != null && Pl.train.door < .05f, 30); Shot("kapi10_ic_kapali", .1f);
                Until("sonraki istasyon", () => Pl.train != null && Pl.train.dwell && Pl.train.door > .5f, 120); Shot("kapi11_ic_varis", .1f);
                Do(() => { Rig.yaw = -Mathf.PI / 2; }, .4f); Shot("kapi12_ic_varis_obur", .1f);
                return;
            }
            if (scen == "binis" || scen == "asansor") { Binis(scen == "asansor"); return; }
            if (scen == "wc")
            {   // Waterloo & City: Waterloo girişinden asansörle perona, trenle Bank'a
                int ai = -1;
                Do(() =>
                {
                    ap = Pl.gameObject.AddComponent<Autopilot>();
                    for (int i = 0; i < Metro.ACC.Length && ai < 0; i++) { var A = Metro.ACC[i]; var st = Metro.STN[A.st]; if (Metro.LINES[st.line].name == "Waterloo & City" && st.name == "Waterloo") ai = i; }
                    var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir;
                    Teleport(Ac.kx + D.x * 4, Ac.kz + D.z * 4, Mathf.Atan2(D.x, D.z), .35f, 9);
                    Log($"giriş: {Metro.STN[Ac.st].name} {Ac.lbl} bina {Ac.bld} ({Metro.LINES[Metro.STN[Ac.st].line].name}), tren ~{Metro.I.Eta(ai)} sn, istem: {Pl.Interaction().text}");
                }, 2.5f);
                Do(() => { var Ac = Metro.ACC[ai]; var st = Metro.STN[Ac.st]; FreeCam(st.x - Ac.sv.x * 8 + st.dir.x * 14, 9, st.z - Ac.sv.z * 8 + st.dir.z * 14, Ac.kx + Ac.sv.x * 4, 4, Ac.kz + Ac.sv.z * 4); }, 1);
                Shot("wc0_giris", .1f);
                Do(() => Rig.enabled = true);
                Do(() => { var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir; float k = Ac.bld ? 7.5f : 2; ap.pts.Enqueue(() => new Vector2(Ac.kx - D.x * k, Ac.kz - D.z * k)); });
                Until("salona inildi", () => Pl.ms == "hall", 20);
                Do(() =>
                {
                    var b = GameObject.Find("hat semasi Waterloo")?.transform; Log($"pano: {(b ? "var" : "YOK")}");
                    if (b) { Rig.enabled = false; var c = Camera.main.transform; c.position = b.TransformPoint(new Vector3(0, -.4f, -6)); c.LookAt(b.position); }
                }, 1);
                Shot("wc1_pano");
                Do(() => Rig.enabled = true);
                HallDown("wc2");
                Shot("wc3_peron", .1f);
                Until("tren geldi, kapılar açık", () => Pl.Interaction().fn != null && Pl.Interaction().text.Contains("board"), 120);
                Do(() => { Log("istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log("bindi: " + Where()); }, 1f);
                Until("tren kalktı", () => Pl.train == null || !Pl.train.dwell, 20);
                Do(() => Log("yolda: " + Where() + " hız " + Pl.train.v.ToString("F1")), 6);
                Shot("wc4_yolda", .1f);
                Until("Bank, kapılar açık", () => Pl.train != null && Pl.train.dwell && Pl.train.door > .7f, 90);
                Do(() => { Log("istasyon: " + Metro.STN[Pl.train.st].name + " · istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log("indi: " + Where()); }, 1.5f);
                Shot("wc5_bank", .1f);
                return;
            }
            if (scen == "teleferik")
            {
                Vector2 At(int t, float u, float v) { CableCar.Layout(); var W = t == 0 ? CableCar.W0 : CableCar.W1; var e = t == 0 ? CableCar.U : -CableCar.U; return W + e * u + CableCar.N * v; }
                Do(() =>
                {
                    var p = At(0, 8, 6); var q = At(0, 8, 3);
                    Teleport(p.x, p.y, Mathf.Atan2(p.x - q.x, p.y - q.y) + .6f, .25f, 9);
                    Log($"teleferik hazır {CableCar.Ready}, bileşen {(CableCar.I && CableCar.I.enabled)}, terminal {CableCar.TerminalAt(Pl.x, Pl.z)}, istem: {Pl.Interaction().text}");
                    var inf = City.GetBlockInfo(CableCar.BLK[0].i, CableCar.BLK[0].j); Log($"blok: {inf.kind} {inf.lm}");
                }, 3);
                Shot("tel0_terminal");
                Do(() => { var a = At(0, 30, -40); var b = At(0, 4, 0); FreeCam(a.x, 16, a.y, b.x, 4, b.y); }, 1);
                Shot("tel1_dis");
                Do(() => { var m = CableCar.W0 + CableCar.U * CableCar.D * .5f - CableCar.N * 170; var c = CableCar.W0 + CableCar.U * CableCar.D * .5f; FreeCam(m.x, 60, m.y, c.x, 18, c.y); }, 1.5f);
                Shot("tel2_genel");
                Do(() => Rig.enabled = true);
                Until("kabin kalkış peronunda", () => Pl.Interaction().fn != null && Pl.Interaction().text.Contains("teleferiğe bin"), 30);
                Do(() => { float m0 = Save.m; Log("istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log($"bindi: {Where()} kabin {Pl.cab}, ücret {m0 - Save.m}"); }, 1);
                Shot("tel3_binis");
                Until("kabin yükseldi", () => Pl.ms != "cable" || CableCar.I.Height(Pl.cab) > 25, 60);
                Do(() => Log($"yolda: {Where()} · {Pl.Interaction().text}"), .5f);
                Shot("tel4_yolda");
                Until("kule tepesi", () => Pl.ms != "cable" || CableCar.I.Height(Pl.cab) > CableCar.HT - CableCar.FLOOR - 1.5f, 40);
                Do(() => { Log($"tepe: {Where()} · {Pl.Interaction().text}"); Rig.pitch = .45f; }, .5f);
                Shot("tel5_tepe");
                Until("indi", () => Pl.ms == "none", 90);
                Do(() => Log($"indi: {Where()} terminal {CableCar.TerminalAt(Pl.x, Pl.z)} · istem: {Pl.Interaction().text}"), 1.5f);
                Shot("tel6_varis");
                Do(() => { var M = Object.FindAnyObjectByType<CityMap>(); M.OpenMap(); var F = typeof(CityMap).GetField("s", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); F.SetValue(M, (float)F.GetValue(M) * 2.2f); }, 1.5f);
                Shot("tel7_harita");
                Do(() => Object.FindAnyObjectByType<CityMap>().CloseMap());
                return;
            }
            if (scen == "pano")
            {   // istasyon salonundaki hat şeması (lineBoard)
                int ai = -1;
                Do(() =>
                {
                    ap = Pl.gameObject.AddComponent<Autopilot>();
                    for (int i = 0; i < Metro.ACC.Length && ai < 0; i++) { var A = Metro.ACC[i]; if (!A.over && !A.bld && Hall.Y - Metro.STN[A.st].y <= 28) ai = i; }
                    var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir;
                    Teleport(Ac.kx + D.x * 4, Ac.kz + D.z * 4, Mathf.Atan2(D.x, D.z), .35f, 6);
                    Log($"giriş: {Metro.STN[Ac.st].name} ({Metro.LINES[Metro.STN[Ac.st].line].name})");
                }, 2.5f);
                Do(() => { var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir; ap.pts.Enqueue(() => new Vector2(Ac.kx - D.x * 2, Ac.kz - D.z * 2)); });
                Until("merdivenden salona inildi", () => Pl.ms == "hall", 15);
                foreach (var (nm, dist, side) in new[] { ("pano_yakin", 5.5f, 0f), ("pano_aci", 7f, 4f) })
                {
                    Do(() =>
                    {
                        var b = GameObject.Find("hat semasi " + Metro.STN[Metro.ACC[ai].st].name)?.transform;
                        Log($"pano: {(b ? "var" : "YOK")}");
                        if (!b) return;
                        Rig.enabled = false; var c = Camera.main.transform;
                        c.position = b.TransformPoint(new Vector3(side, -.4f, -dist)); c.LookAt(b.position);
                    }, 1);
                    Shot(nm);
                }
                return;
            }
            if (scen == "kayit")
            {
                // kalıcı kayıt: geçici dosyaya yaz, sıfırla, geri oku; bozuk dosya; atomik yazımın .tmp kalıntısı
                string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "asfalt_kayit_test");
                System.IO.Directory.CreateDirectory(dir);
                string f = System.IO.Path.Combine(dir, "asfalt-v1.json");
                foreach (var q in System.IO.Directory.GetFiles(dir)) System.IO.File.Delete(q);
                bool ok = true; void Chk(string ad, bool c) { Log((c ? "TAMAM " : "HATA  ") + ad); ok &= c; }
                Do(() =>
                {
                    Save.PathOverride = f; Save.Enabled = true;
                    Save.Load(); Chk("dosya yokken varsayılan", !Save.Loaded && Save.m == 100 && Save.cars.Count == 0);
                    Save.m = 12345; Save.n = 7; Save.cars.Add("kaplan"); Save.sel = "kaplan"; Save.col["kaplan"] = 0xe86a9a;
                    Save.Up.motor = 2; Save.Up.nitro = 1; Save.props.Add("p1"); Save.sens = 1.5f;
                    Save.Persist(); Chk("dosya yazıldı", System.IO.File.Exists(f) && !System.IO.File.Exists(f + ".tmp"));
                    Log(System.IO.File.ReadAllText(f).Replace("\n", " "));
                    Save.Reset(); Chk("sıfırlandı", Save.m == 100 && Save.sel == null);
                    Save.Load();
                    Chk("geri okundu", Save.Loaded && Save.m == 12345 && Save.n == 7 && Save.sel == "kaplan" && Save.cars.Count == 1
                        && Save.col["kaplan"] == 0xe86a9a && Save.Up.motor == 2 && Save.Up.nitro == 1 && Save.Up.grip == 0 && Save.props[0] == "p1" && Save.sens == 1.5f);
                    var t0 = System.IO.File.GetLastWriteTimeUtc(f); System.Threading.Thread.Sleep(30);
                    Save.Persist(); Chk("değişmeyince yazmaz", System.IO.File.GetLastWriteTimeUtc(f) == t0);
                    // eski/eksik alanlı dosya (JS'teki Object.assign gibi varsayılanlar korunur) + bilinmeyen araba
                    System.IO.File.WriteAllText(f, "{\"m\":500,\"cars\":[\"yok_boyle\",\"kaplan\"],\"sel\":\"yok_boyle\"}");
                    Save.Load(); Chk("eksik alanlı dosya", Save.Loaded && Save.m == 500 && Save.n == 0 && Save.cars.Count == 1 && Save.sel == null && Save.shirt == 0xffc928 && Save.sens == 1);
                    // TL döneminin kaydı (ver 1): bakiye kurla çevrilir, varlıklar kalır; ikinci açılışta yeniden çevrilmez
                    System.IO.File.WriteAllText(f, "{\"ver\":1,\"m\":881,\"n\":5,\"cars\":[\"kaplan\"],\"sel\":\"kaplan\",\"motor\":2,\"props\":[\"studyo\"]}");
                    for (int k = 0; k < 2; k++) { Save.Load(); Chk($"TL kaydı → sterlin, açılış {k + 1}: {Mission.Fmt(Save.m)}", Mission.Fmt(Save.m) == "£13.33" && Save.n == 5 && Save.sel == "kaplan" && Save.Up.motor == 2 && Save.props.Contains("studyo") && (k == 0 ? Save.FromTL == 881 : Save.FromTL == 0) && System.IO.File.ReadAllText(f + ".tl").Contains("881")); }
                    Chk("para biçimi", Mission.Fmt(12345) == "£12,345" && Mission.Fmt(3) == "£3" && Mission.Fmt(-40) == "−£40");
                    System.IO.File.WriteAllText(f, "{bozuk json");
                    Save.Load(); Chk("bozuk dosya → varsayılan + yedek", !Save.Loaded && Save.m == 100 && System.IO.File.Exists(f + ".bozuk"));
                    System.IO.File.Delete(f); System.IO.File.WriteAllText(f + ".tmp", "{\"m\":777}");
                    Save.Load(); Chk(".tmp kalıntısından kurtarma", Save.Loaded && Save.m == 777);
                    Save.Wipe(); Chk("silindi", !System.IO.File.Exists(f) && Save.m == 100);
                    Save.Enabled = false; Save.PathOverride = null;
                    Log(ok ? "KAYIT TESTİ GEÇTİ" : "KAYIT TESTİ BAŞARISIZ");
                }, 1.5f);
                return;
            }
            if (scen == "ev") { Ev(); return; }
            if (scen == "sinema") { Sinema(); return; }
            if (scen == "bar") { Bar(); return; }
            if (scen == "otobus") { Otobus(); return; }
            if (scen == "galeri")
            {
                var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                void Call(string n, params object[] a) => typeof(ShopMenus).GetMethod(n, BF).Invoke(null, a);
                var G = Net.ShopSpot(-1, 0); var A = Net.ShopSpot(1, -1);
                Do(() => { Save.m = 20000; Teleport(G.x, G.y + 1.5f, Mathf.PI, .25f, 8); }, 2);
                Do(() => { var it = Pl.Interaction(); Log($"galeri önü: '{it.text}'"); it.fn?.Invoke(); Log($"menü: {Hud.Menu}"); }, 1);
                Shot("galeri_menu");
                Do(() => { Call("Buy", "kaplan"); Log($"alındı: {string.Join(",", Save.cars)} sel {Save.sel} para {Save.m}"); }, 1);
                Shot("galeri_alindi");
                Do(() => { Call("Take", "kaplan", Pl); Log($"bindi: {Pl.inCar} {Pl.pcar?.kind} menü {Hud.Menu}"); }, 2);
                Shot("galeri_araba");
                Do(() => { var c = Pl.pcar; c.x = A.x; c.z = A.y + 3; c.h = Mathf.PI / 2; c.v = 0; ChunkManager.I.UpdateChunks(c.x, c.z, 200); }, 2);
                Do(() => { var it = Pl.Interaction(); Log($"atölye önü: '{it.text}'"); it.fn?.Invoke(); Log($"menü: {Hud.Menu}"); }, 1);
                Shot("atolye_menu");
                Do(() =>
                {
                    for (int k = 0; k < 3; k++) if (Save.Spend(ShopMenus.MOTOR[Save.Up.motor])) Save.Up.motor++;
                    if (Save.Spend(ShopMenus.NITRO)) Save.Up.nitro = 1; if (Save.Spend(ShopMenus.GRIP)) Save.Up.grip = 1;
                    Call("Paint", 0xe86a9a, Pl);
                    Log($"yükseltmeler: motor {Save.Up.motor} nitro {Save.Up.nitro} lastik {Save.Up.grip} boya {(Save.col.TryGetValue("kaplan", out int cc) ? cc.ToString("x6") : "-")} para {Save.m}");
                }, 1);
                Shot("atolye_bitti");
                Do(() => { Hud.CloseMenu(); }, 1.5f);
                Shot("atolye_boyali");
                return;
            }
            if (scen == "dukkan")
            {
                // butik, emlak, kafe, restoran menüleri + etkileri (tişört/kasket/gözlük, kira, kafein, tokluk)
                var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                void Call(string n, params object[] a) => typeof(ShopMenus).GetMethod(n, BF).Invoke(null, a);
                void Visit(int i, int j, string nm)
                {
                    var G = Net.ShopSpot(i, j);
                    Do(() => { Hud.CloseMenu(); Teleport(G.x, G.y + 1.5f, Mathf.PI, .25f, 8); }, 2);
                    Do(() => { var it = Pl.Interaction(); Log($"{nm} önü: '{it.text}'"); it.fn?.Invoke(); Log($"menü: {Hud.Menu}"); }, 1);
                    Shot(nm + "_menu");
                }
                Do(() => { Save.m = 50000; }, 1);
                Visit(0, 1, "butik");
                Do(() =>
                {
                    Call("Shirt", 0xd64541, Pl); float m0 = Save.m; Call("Shirt", 0xd64541, Pl);
                    Log($"tişört: {Save.shirt:x6} (aynı renk ikinci kez ücretsiz mi: {m0 == Save.m}), gömlek malzemesi {ColorUtility.ToHtmlStringRGB(Pl.hero.shirtMat.color)}");
                    if (Save.Spend(ShopMenus.HATP)) { Save.hat = 1; Save.hatOn = 1; } if (Save.Spend(ShopMenus.GLP)) { Save.gl = 1; Save.glOn = 1; }
                    ShopMenus.Dress(Pl.hero);
                    Log($"kasket {Pl.hero.hat.gameObject.activeSelf} gözlük {Pl.hero.glasses.gameObject.activeSelf} para {Save.m}");
                }, 1);
                Shot("butik_alindi");
                Do(() => { Hud.CloseMenu(); var h = Pl.hero.g.transform.position; Rig.enabled = false; var c = Camera.main.transform; c.position = h + Pl.hero.g.transform.forward * -2.6f + Vector3.up * 2.1f; c.LookAt(h + Vector3.up * 1.7f); }, 1);
                Shot("butik_oyuncu");
                Do(() => Rig.enabled = true);
                Visit(1, 1, "emlak");
                Do(() =>
                {
                    float m0 = Save.m; Call("BuyProp", Economy.PROPS[0]); Call("BuyProp", Economy.PROPS[1]);
                    Log($"mülkler: {string.Join(",", Save.props)} kira/dk {Economy.Rent()} para {m0} → {Save.m}");
                    m0 = Save.m; Economy.Tick(60.01f); Log($"bir dakika sonra kira: +{Save.m - m0}");
                }, 1);
                Shot("emlak_alindi");
                Visit(-1, 1, "kafe");
                Do(() =>
                {
                    var E = Economy.EatInfo(-1, 1, "kafe"); var it = E.m[1]; float m0 = Save.m;
                    Economy.Eat(it.n, it.price, it.full, it.caf);
                    Log($"kafe {E.n}: {it.n} £{m0 - Save.m}, kafein {Economy.caf} sn, koşu çarpanı {Economy.RunMul}, gösterge '{Economy.BuffText()}'");
                }, 1);
                Shot("kafe_yedi");
                Visit(1, 0, "restoran");
                Do(() =>
                {
                    var E = Economy.EatInfo(1, 0, "restoran"); var it = E.m[0];
                    for (int k = 0; k < 4; k++) Economy.Eat(it.n, it.price, it.full, it.caf);
                    Log($"restoran {E.n} ({E.c}): {it.n} ×4 → tok {Economy.full} sn (en çok {Economy.FULLMAX}), gösterge '{Economy.BuffText()}'");
                }, 1);
                Shot("restoran_yedi");
                Do(() => { Hud.CloseMenu(); var G = Net.ShopSpot(0, 1); Rig.enabled = false; Camera.main.transform.position = Ct.W(G.x + 14, 8, G.y + 16); Camera.main.transform.LookAt(Ct.W(G.x, 4, G.y)); }, 1.5f);
                Shot("dukkan_isaret");
                return;
            }
            if (scen == "kopru")
            {
                // Tower Bridge (x=512, tabliye z 526,5–615,5): yol yüksekliği/su/çarpışma profili, taksiyle kuzeyden güneye geçiş
                Car C = null;
                Do(() =>
                {
                    Teleport(512, 470, 0, .3f, 9);
                    var sb = new System.Text.StringBuilder("profil x=509 (sağ şerit):");
                    for (float z = 480; z <= 660; z += 6) { var cs = ChunkManager.I.NearCols(509, z); int hit = 0; var q = Col.AABB(508.9f, z - .1f, 509.1f, z + .1f, 1); foreach (var c in cs) if (Col.ObbHit(c, q, 0)) hit++; sb.Append($" z{z}:gy{Net.GY(509, z):F1}{(City.Water(509, z) ? "/SU" : "")}{(hit > 0 ? "/ENGEL" + hit : "")}"); }
                    Log(sb.ToString());
                }, 2);
                Do(() => { FreeCam(560, 40, 470, 512, 0, 571); }, 1.5f); Shot("kopru0_kus");
                Do(() => { FreeCam(512, 3, 500, 512, 2, 571); }, 1); Shot("kopru1_kuzey_giris");
                Do(() => { FreeCam(512, 3, 640, 512, 2, 571); }, 1); Shot("kopru2_guney_giris");
                Do(() => { Rig.enabled = true; C = Cars.all.Find(c => c.taxi); C.x = 509; C.z = 560; C.h = 0; C.v = 0; C.ai = false; Pl.x = 509; Pl.z = 556; Pl.EnterCar(C); GameInput.ForceMove = new Vector2(0, 1); }, .2f);
                for (int k = 0; k < 5; k++) Do(() => Log($"sürüş: ({C.x:F1},{C.z:F1}) gy {Net.GY(C.x, C.z):F2} hız {C.v * 3.6f:F0} km/h"), .4f);
                Shot("kopru3_surus", .1f);
                // Tooley Street'e dön (doğuya), sonra düz
                Do(() => { GameInput.ForceMove = new Vector2(-1, .5f); }, .1f);
                for (int k = 0; k < 2; k++) Do(() => Log($"dönüş: ({C.x:F1},{C.z:F1}) h {C.h:F2} hız {C.v * 3.6f:F0} km/h"), .4f);
                Do(() => { GameInput.ForceMove = new Vector2(0, 1); }, .1f);
                for (int k = 0; k < 6; k++) Do(() => Log($"tooley: ({C.x:F1},{C.z:F1}) h {C.h:F2} hız {C.v * 3.6f:F0} km/h"), .5f);
                Shot("kopru4_tooley", .1f);
                // trafik: Tooley'nin araç kısmında yaya ucuna doğru giden araba geri dönmeli
                Car T = null; float minS = 1e9f; int flips = 0, lastDn = -1;
                Do(() => { int k = Net.AVE.FindIndex(A => A.name == "Tooley Street"); var A = Net.AVE[k]; T = Object.FindAnyObjectByType<Traffic>().SpawnOnAve(k, A.pedS1 + 30, -1); Log($"tooley trafik: yaya sınırı s={A.pedS1:F0}, araba s={T.av.s:F0} dn -1"); }, .1f);
                for (int k = 0; k < 40; k++) Do(() => { if (T.av != null) { minS = Mathf.Min(minS, T.av.s); if (T.av.dn != lastDn) { flips++; lastDn = T.av.dn; } } }, .1f);
                Do(() => Log($"tooley trafik: en küçük s {minS:F0}, yön değişimi {flips}, şimdi s {(T.av != null ? T.av.s.ToString("F0") : "cadde dışı")} dn {T.av?.dn}"));
                // köprü ↔ Tooley bağlantısı: köprüden güneye inen 6 araba Tooley'e katılmalı; Tooley'den batıya giden 8 arabanın bir kısmı köprüye dönmeli
                var down = new System.Collections.Generic.List<Car>(); var west = new System.Collections.Generic.List<Car>(); int in0 = 0, out0 = 0;
                Do(() =>
                {
                    var L = Traffic.LINKS.Count > 0 ? Traffic.LINKS[0] : null;
                    Log(L == null ? "bağlantı YOK" : $"bağlantı: düğüm ({L.I},{L.J}) → {Net.AVE[L.k].name} s={L.s:F1} z={L.at:F1}");
                    foreach (var c in Cars.all.ToArray()) if (c.ai && !c.bl && c != C) Cars.Remove(c);
                    in0 = Traffic.nLinkIn; out0 = Traffic.nLinkOut; var tr = Object.FindAnyObjectByType<Traffic>();
                    for (int q = 0; q < 6; q++) down.Add(tr.SpawnOnGrid(512 + 3.5f, 570 - q * 14, new Vector2Int(0, 1)));
                    for (int q = 0; q < 8; q++) west.Add(tr.SpawnOnAve(L.k, L.s + 30 + q * 22, -1));
                }, .1f);
                for (int k = 0; k < 6; k++) Do(() => Log($"bağlantı: köprüden Tooley'e {Traffic.nLinkIn - in0}, Tooley'den köprüye {Traffic.nLinkOut - out0}; inen arabalar: " + string.Join(" ", down.ConvertAll(c => c.av != null ? $"T{c.av.s:F0}" : $"({c.x:F0},{c.z:F0})")) + " · batıya: " + string.Join(" ", west.ConvertAll(c => c.av != null ? $"T{c.av.s:F0}" : $"({c.x:F0},{c.z:F0})"))), 3f);
                Do(() => FreeCam(540, 30, 650, 512, 0, 590), .5f); Shot("kopru5_trafik");
                Do(() => { GameInput.ForceMove = null; Log($"son: ({C.x:F1},{C.z:F1}) hız {C.v * 3.6f:F0}"); }, .5f);
                return;
            }
            if (scen == "menuler")
            {
                // uGUI pencereleri: her dükkan, sinema, duraklatma, büyük harita; düğmelere gerçekten basılır (onClick)
                UnityEngine.UI.Button Find(string label)
                {
                    foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>()) { var t = b.GetComponentInChildren<UnityEngine.UI.Text>(); if (t && t.text == label && b.interactable) return b; }
                    return null;
                }
                void Press(string label) { var b = Find(label); Log($"düğme '{label}': {(b ? "basıldı" : "YOK")}"); if (b) b.onClick.Invoke(); }
                void Visit(int i, int j, string nm)
                {
                    var G = Net.ShopSpot(i, j);
                    Do(() => { Hud.CloseMenu(); Teleport(G.x, G.y + 1.5f, Mathf.PI, .25f, 8); }, 2);
                    Do(() => { Pl.Interaction().fn?.Invoke(); }, .6f);
                    Do(() => Log($"{nm}: menü {Hud.Menu}, düğme {Object.FindObjectsByType<UnityEngine.UI.Button>().Length}"));
                    Shot("menu_" + nm, .3f);
                }
                Do(() => { Save.m = 50000; }, 1);
                Visit(-1, 0, "galeri");
                Do(() => { int n0 = Save.cars.Count; Press(Mission.Fmt(CarKind.All["kaplan"].price)); Log($"araba sayısı {n0} → {Save.cars.Count}, para {Save.m}"); }, .5f);
                Shot("menu_galeri_alindi", .2f);
                Visit(1, -1, "atolye");
                Do(() => { Press(Mission.Fmt(ShopMenus.MOTOR[0])); Log($"motor {Save.Up.motor}"); }, .5f);
                Shot("menu_atolye_motor", .2f);
                Visit(0, 1, "butik"); Visit(1, 1, "emlak"); Visit(-1, 1, "kafe"); Visit(1, 0, "restoran");
                Do(() => { Hud.CloseMenu(); Hud.OpenMenu("sinema"); }, .6f);
                Shot("menu_sinema", .3f);
                Do(() => { Press("✕"); Log($"✕ sonrası menü: {Hud.Menu ?? "-"}"); PauseMenu.Show(); }, .6f);
                Shot("menu_duraklat", .3f);
                Do(() => { var sl = Object.FindAnyObjectByType<UnityEngine.UI.Slider>(); sl.value = 1.7f; Log($"kaydırıcı → hassasiyet {Save.sens}"); Press("İlerlemeyi sıfırla"); }, .4f);
                Do(() => Log($"sıfırlama onayı: {(Find("Emin misin? Tüm para ve eşyalar silinir · tekrar tıkla") ? "var" : "YOK")}"), .2f);
                Shot("menu_duraklat_onay", .2f);
                Do(() => { Press("Düşük"); Press("60"); Log($"grafik: kalite {Save.gq} MSAA {QualitySettings.antiAliasing} gölge {QualitySettings.shadowDistance} m/{QualitySettings.shadowResolution}/{PauseMenu.Sun?.shadows} · kare {Application.targetFrameRate} vsync {QualitySettings.vSyncCount}"); }, .4f);
                Shot("menu_grafik", .2f);
                Do(() => { Press("Yüksek"); Press("VSync"); Log($"grafik geri: kalite {Save.gq} MSAA {QualitySettings.antiAliasing} gölge {QualitySettings.shadowDistance} m/{PauseMenu.Sun?.shadows} · kare {Application.targetFrameRate} vsync {QualitySettings.vSyncCount}"); }, .3f);
                Do(() => { Press("Devam et"); Save.sens = 1; Log($"devam: duraklat {PauseMenu.Open}, timeScale {Time.timeScale}"); }, .5f);
                Do(() => { Teleport(8.5f, 32, 0, .3f, 8); Object.FindAnyObjectByType<CityMap>().OpenMap(); }, 1.5f);
                Shot("menu_harita", .3f);
                Do(() =>
                {
                    var M = Object.FindAnyObjectByType<CityMap>(); var t = typeof(CityMap); var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    t.GetMethod("Zoom", BF).Invoke(M, new object[] { 2f }); t.GetMethod("Pan", BF).Invoke(M, new object[] { -200f, 0f });
                    t.GetMethod("ClickAt", BF).Invoke(M, new object[] { 960f, 500f, 1920f, 1002f });
                    Log($"waypoint {Waypoint.Has} ({Waypoint.X:F0},{Waypoint.Z:F0}) · yazı {Object.FindObjectsByType<UnityEngine.UI.Text>().Length}");
                    Press("Lejant");
                }, .6f);
                Shot("menu_harita_yakin", .3f);
                Do(() => { Press("Kapat"); Log($"harita kapalı: {!CityMap.Open}, timeScale {Time.timeScale}"); }, .5f);
                return;
            }
            if (scen == "tabela")
            {
                // dükkan / kafe / restoran / ev tabelalarının yazısı; gece kafe ışık zinciri; blok silinip kurulunca ortak dörtgen sağlam mı
                void Front(int i, int j, string nm, float tod)
                {
                    var G = Net.ShopSpot(i, j);
                    Do(() => { Clock.tod = tod; Rig.enabled = true; Teleport(G.x, G.y - 4, 0, .2f, 6); FreeCam(G.x, 4.5f, G.y - 13, G.x, 6.5f, G.y + 12); }, 2.5f);
                    Do(() => { int n = 0; foreach (var tm in Object.FindObjectsByType<TextMesh>()) if (Vector3.Distance(tm.transform.position, Ct.W(G.x, 6, G.y + 10)) < 14) { n++; Log($"{nm} tabela: '{tm.text}' ölçek {tm.transform.lossyScale.x:F3} renk {ColorUtility.ToHtmlStringRGB(tm.color)}"); } Log($"{nm}: yakın yazı {n}"); });
                    Shot("tabela_" + nm);
                }
                Front(-1, 0, "galeri", .3f); Front(1, -1, "atolye", .3f); Front(0, 1, "butik", .3f); Front(1, 1, "emlak", .3f);
                Front(-1, 1, "kafe", .3f); Front(1, 0, "restoran", .3f); Front(-1, 1, "kafe_gece", .75f);
                Do(() => { Clock.tod = .3f; Teleport(8.5f, 32, 0, .2f, 6); FreeCam(9, 3.2f, 33.5f, 17, 3.1f, 32); }, 2.5f);
                Shot("tabela_ev");
                Do(() =>
                {
                    string h1 = ChunkManager.I.RebuildHash(-1, 0); ChunkManager.I.RebuildHash(0, 0); string h2 = ChunkManager.I.RebuildHash(-1, 0);
                    int bad = 0; foreach (var mf in Object.FindObjectsByType<MeshFilter>()) if (mf.name == "zemin" && !mf.sharedMesh) bad++;
                    Log($"yeniden kurulum aynı mı: {h1 == h2} · mesh'i silinmiş tabela: {bad}");
                }, 1);
                return;
            }
            if (scen == "dokunmatik")
            {
                // dokunmatik kontroller: joystick ile yürü/koş, sürükleyerek bak, E ile taksiye bin, sür, nitro, el freni, harita düğmesi
                Car taxi = null; Vector3 p0 = default; float y0 = 0;
                Vector2 J(float dx, float dy) => TouchControls.JoyCenter + new Vector2(dx, dy) * TouchControls.S;
                Vector2 Bc(TouchControls.Btn b) => TouchControls.BtnCenter(b);
                void Tap(TouchControls.Btn b, int id) { Do(() => TouchControls.SimDown(id, Bc(b)), .15f); Do(() => TouchControls.SimUp(id), .3f); }
                Do(() => { TouchControls.Force = true; Save.Up.nitro = 1; Teleport(8.5f, 32, 0, .3f, 8); Log($"dokunmatik açık {TouchControls.Active} ölçek {TouchControls.S} joystick {TouchControls.JoyCenter} imleç {Cursor.lockState}"); }, 2);
                Shot("dokun0_duzen");
                Do(() => { p0 = new Vector3(Pl.x, 0, Pl.z); TouchControls.SimDown(1, J(0, 0)); }, .1f);
                Do(() => TouchControls.SimMove(1, J(0, -30)), 2);   // yarım itiş: yürü
                Do(() => { float d = Vector2.Distance(new Vector2(Pl.x, Pl.z), new Vector2(p0.x, p0.z)); Log($"yarım joystick 2 sn: {d:F1} m (~5,5 m/sn → ~{2 * 5.5f * 30 / 45:F1}), Joy {TouchControls.Joy}, koşu {GameInput.Sprint}"); p0 = new Vector3(Pl.x, 0, Pl.z); TouchControls.SimMove(1, J(0, -80)); }, 2);   // tam itiş: koş
                Do(() => { float d = Vector2.Distance(new Vector2(Pl.x, Pl.z), new Vector2(p0.x, p0.z)); Log($"tam joystick 2 sn: {d:F1} m (koşu 11 m/sn), Joy {TouchControls.Joy}, koşu {GameInput.Sprint}"); });
                Shot("dokun1_yuru", .1f);
                Do(() => TouchControls.SimUp(1), .3f);
                Do(() => { Log($"bırakınca Joy {TouchControls.Joy}"); y0 = Rig.yaw; TouchControls.SimDown(2, new Vector2(Screen.width * .55f, Screen.height * .5f)); }, .1f);
                Do(() => TouchControls.SimMove(2, new Vector2(Screen.width * .55f + 200, Screen.height * .5f)), .3f);
                Do(() => { TouchControls.SimUp(2); Log($"200 px sağa sürükleme: yaw {y0:F2} → {Rig.yaw:F2} (beklenen −{200 * .0032f * Save.sens * Rig.sens:F2})"); }, .3f);
                Do(() => { Pl.x = 8.5f; Pl.z = 27; Pl.y = Net.GY(8.5f, 27); }, 1);   // taksinin yanı
                Do(() => Log("E ipucu: " + Pl.Interaction().text));
                Tap(TouchControls.Btn.Act, 3);
                Do(() => { taxi = Pl.pcar; Log($"E düğmesi → arabada {Pl.inCar}"); TouchControls.SimDown(1, J(0, -60)); }, 3);
                Do(() => Log($"3 sn joystick gaz: {Mathf.Abs(taxi.v) * 3.6f:F0} km/h, nitro {Pl.nitro:F2}"));
                Shot("dokun2_surus", .1f);
                Do(() => TouchControls.SimDown(4, Bc(TouchControls.Btn.Nos)), 1);
                Do(() => { Log($"nitro 1 sn: {Mathf.Abs(taxi.v) * 3.6f:F0} km/h, nitro {Pl.nitro:F2}"); TouchControls.SimUp(4); TouchControls.SimUp(1); TouchControls.SimDown(5, Bc(TouchControls.Btn.Jump)); }, .8f);
                Do(() => { Log($"el freni .8 sn: {Mathf.Abs(taxi.v) * 3.6f:F0} km/h (Jump {GameInput.Jump})"); TouchControls.SimUp(5); }, .3f);
                Tap(TouchControls.Btn.Map, 6);
                Do(() => Log($"Harita düğmesi → açık {CityMap.Open}, timeScale {Time.timeScale}"), .3f);
                Shot("dokun3_harita");
                Do(() => { Object.FindAnyObjectByType<CityMap>().CloseMap(); TouchControls.SimOff(); TouchControls.Force = false; Save.Up.nitro = 0; }, .5f);
                return;
            }
            if (scen == "duraklat")
            {
                // duraklatma ve ayarlar: aç/kapat, zaman durur mu, hassasiyet, gölge, haritaya geçiş, ilerlemeyi sıfırlama
                Do(() => { Save.m = 7777; Save.n = 3; Save.cars.Add("kaplan"); Save.sel = "kaplan"; Save.props.Add("studyo"); Save.Up.motor = 2; Save.shirt = 0x27ae60; ShopMenus.Dress(Pl.hero); Teleport(8.5f, 32, 0, .3f, 8); }, 2);
                Do(() => { PauseMenu.Show(); Log($"açık {PauseMenu.Open} timeScale {Time.timeScale} Busy {Hud.Busy} imleç {Cursor.lockState}"); }, .5f);
                Shot("duraklat_menu");
                Do(() => { Save.sens = 2.2f; Save.shd = 0; PauseMenu.Apply(); Log($"hassasiyet {Save.sens} gölge {PauseMenu.Sun.shadows}"); PauseMenu.Hide(); Log($"kapandı: açık {PauseMenu.Open} timeScale {Time.timeScale}"); }, 1);
                Shot("duraklat_golgesiz");
                Do(() => { Save.shd = 1; PauseMenu.Apply(); PauseMenu.Show(); Hud.OpenMenu("butik"); Log($"menü açılınca duraklatma: {PauseMenu.Open} (menü {Hud.Menu})"); Hud.CloseMenu(); PauseMenu.Show(); }, .5f);
                Do(() =>
                {
                    var map = Object.FindAnyObjectByType<CityMap>(); PauseMenu.Hide(); map.OpenMap(); PauseMenu.Show();
                    Log($"haritadayken duraklat: harita {CityMap.Open} duraklat {PauseMenu.Open} timeScale {Time.timeScale}");
                    PauseMenu.ResetProgress();
                    Log($"sıfırlandı: para {Save.m} yolculuk {Save.n} araba {Save.cars.Count} sel {Save.sel ?? "-"} mülk {Save.props.Count} motor {Save.Up.motor} tişört {Save.shirt:x6} · ayar korundu: hassasiyet {Save.sens} gölge {Save.shd}");
                }, .5f);
                Shot("duraklat_sifir");
                Do(() => { PauseMenu.Hide(); Save.sens = 1; Log($"son: timeScale {Time.timeScale} Busy {Hud.Busy}"); }, .5f);
                return;
            }
            if (scen == "gece")
            {
                // gece-gündüz: aynı sokak farklı saatlerde, gece Thames + Big Ben, gece arabayla far; çizim süresi gündüz/gece
                Unity.Profiling.ProfilerRecorder rend = default;
                void Bench(string tag)
                {
                    Do(() => rend = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Camera.Render", 60), 2.5f);
                    Do(() => { double t = 0; for (int i = 0; i < rend.Count; i++) t += rend.GetSample(i).Value; Log($"ÖLÇÜM {tag}: Camera.Render {(rend.Count > 0 ? t / rend.Count / 1e6 : -1):F2} ms"); rend.Dispose(); });
                }
                void At(float tod, string nm) { Do(() => { Clock.tod = tod; }, 1.2f); Do(() => Log($"{nm}: saat {Clock.Text} güneş y {DayNight.SunY:F2} gece {DayNight.Night:F2} sis {ColorUtility.ToHtmlStringRGB(RenderSettings.fogColor)}")); Shot(nm); }
                Do(() => Teleport(-205, -170, 2.6f, .18f, 12), 2.5f);
                At(.3f, "gece0_ogle"); Bench("gündüz");
                At(.47f, "gece1_gunbatimi"); At(.52f, "gece2_alacakaranlik"); At(.75f, "gece3_gece_yarisi"); Bench("gece");
                At(.98f, "gece4_safak");
                Do(() => { Clock.tod = .75f; Teleport(-192, 470, 0, .3f, 8); FreeCam(-140, 22, 470, -185, 30, 380); }, 3); Shot("gece5_bigben");
                Do(() => FreeCam(-192, 30, 470, 120, 0, 330), 1.5f); Shot("gece6_thames");
                Do(() => { Rig.enabled = true; Teleport(-205, -170, 2.6f, .12f, 9); var C = Cars.all.Find(c => c.taxi); C.x = -205; C.z = -165; C.h = Mathf.PI; C.v = 0; Pl.EnterCar(C); }, 2.5f);
                Do(() => { foreach (var l in Object.FindObjectsByType<Light>()) if (l.name == "Far" || l.name == "lamba 0") Log($"ışık {l.name}: açık {l.enabled} {l.type} konum {l.transform.position} yön {l.transform.forward} şiddet {l.intensity} menzil {l.range} mod {l.renderMode} · araba ({Pl.pcar?.x:F1},{Pl.pcar?.z:F1}) h {Pl.pcar?.h:F2}"); Log($"pixelLightCount {QualitySettings.pixelLightCount}"); });
                Shot("gece7_far");
                Bench("gece arabada");
                Do(() => { Pl.ExitCar(); Clock.tod = 11f / 24; });
                return;
            }
            if (scen == "ses")
            {
                // ses: tüm klipleri WAV'a döker, dinleyici çıktısını kaydeder (sokak, sürüş, çarpma, korna, gece, metro)
                SfxRec rec = null; string sd = System.IO.Path.Combine(dir, "ses"); int ai = -1;
                void St(string tag) => Do(() => Log($"SES {tag}: {Sfx.I.State()} · saat {Clock.Text} · ms {Pl.ms}"));
                var BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Do(() =>
                {
                    System.IO.Directory.CreateDirectory(sd); Clock.tod = .4f; Save.rad = 0; Teleport(8.5f, 27, 0, .35f, 8);
                    int n = 0;
                    foreach (var f in typeof(Sfx).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                    {
                        if (f.GetValue(null) is AudioClip c) { Sfx.WriteClip(System.IO.Path.Combine(sd, "klip_" + c.name + ".wav"), c); n++; }
                        else if (f.GetValue(null) is AudioClip[] cs) foreach (var c2 in cs) { Sfx.WriteClip(System.IO.Path.Combine(sd, "klip_" + c2.name + ".wav"), c2); n++; }
                    }
                    rec = Camera.main.gameObject.AddComponent<SfxRec>();
                    Log($"ses: {n} klip yazıldı · çıkış {AudioSettings.outputSampleRate} Hz {AudioSettings.speakerMode} · dinleyici ses {AudioListener.volume} duraklı {AudioListener.pause}");
                }, 4);
                Do(() => { foreach (var (n, px, pz) in new[] { ("kaldırım", 8.5f, 27f), ("asfalt", 2f, 27f), ("Hyde Park çimi", -9.5f * 64, -.5f * 64), ("Clapham çimi", -930f, 1650f), ("Trafalgar", -1.5f * 64, 2.5f * 64) }) Log($"zemin {n}: taş {ChunkManager.OnPavement(px, pz)}"); });
                St("sokak, yaya"); Shot("ses0_sokak", .1f);
                Do(() => GameInput.ForceMove = new Vector2(0, 1), 2.5f); St("yürüyüş");
                Do(() => GameInput.ForceSprint = true, 2); St("koşu");
                Do(() => { GameInput.ForceSprint = false; GameInput.ForceMove = null; Teleport(8.5f, 27, 0, .35f, 8); }, 1);
                Do(() => { var it = Pl.Interaction(); it.fn?.Invoke(); Log("arabada: " + Pl.inCar); }, 1.5f); St("rölanti");
                Do(() => GameInput.ForceMove = new Vector2(0, 1), 1.5f); St("gaz 1,5 sn");
                Do(() => { }, 1.5f); St("gaz 3 sn");
                Do(() => GameInput.ForceMove = new Vector2(1, 1), 1.2f); St("dönüş");
                Do(() => GameInput.ForceMove = new Vector2(0, 1), 2.5f); St("düz");
                Do(() => { }, 2.5f); St("düz 5 sn");
                Do(() => { GameInput.ForceMove = Vector2.zero; GameInput.ForceJump = true; }, .6f); St("el freni");
                Do(() => { GameInput.ForceJump = false; GameInput.ForceHorn = true; }, .8f); St("korna");
                Do(() => { GameInput.ForceHorn = false; Hud.Chime(); }, 1.6f);
                Do(() => { Save.m += 5; Save.Spend(5); }, 1.2f);
                Do(() => { GameInput.ForceMove = null; Pl.ExitCar(); }, 1.5f);
                Do(() => { Clock.tod = .75f; Sfx.I.TestSiren(); }, 6.5f); St("gece, siren");
                Do(() =>
                {
                    float best = 1e9f;
                    for (int i = 0; i < Metro.ACC.Length; i++) { var A = Metro.ACC[i]; if (A.over || A.bld) continue; float e = Metro.I.Eta(i), sc = e < 12 ? 1000 + e : e - 12; if (sc < best) { best = sc; ai = i; } }
                    var Ac = Metro.ACC[ai]; Teleport(Ac.kx, Ac.kz, 0, .35f, 6);
                    typeof(PlayerController).GetMethod("EnterHall", BF).Invoke(Pl, new object[] { ai, true });   // peron katından: merdivenden sokağa atılmasın
                    Log($"salon: {Metro.STN[Ac.st].name}, tren ~{Metro.I.Eta(ai)} sn");
                }, 3); St("salon"); Shot("ses1_salon", .1f);
                Do(() => typeof(PlayerController).GetMethod("HallToPlatform", BF).Invoke(Pl, null), 6); St("peron");
                Do(() => { }, 6); St("peron +6");
                Do(() => { }, 6); St("peron +12");
                Do(() =>
                {
                    rec.on = false; float[] d; lock (rec.data) d = rec.data.ToArray();
                    string f = System.IO.Path.Combine(sd, "kayit.wav"); Sfx.WriteWav(f, d, rec.ch, AudioSettings.outputSampleRate);
                    float pk = 0; int clip = 0; foreach (var v in d) { pk = Mathf.Max(pk, Mathf.Abs(v)); if (Mathf.Abs(v) >= .999f) clip++; }
                    Log($"kayıt: {d.Length / Mathf.Max(1, rec.ch) / (float)AudioSettings.outputSampleRate:F1} sn, tepe {pk:F2}, kırpılan örnek {clip} → {f}");
                    Clock.tod = 11f / 24;
                });
                return;
            }
            if (scen == "perf")
            {
                // performans: birkaç görünümde zaman/çizim sayaçları + betik işaretleri (Perf.cs), sonra hızlı geçişte takılmalar
                var recs = new List<(string n, Unity.Profiling.ProfilerRecorder r)>();
                void Start()
                {
                    void R(Unity.Profiling.ProfilerCategory c, string n) => recs.Add((n, Unity.Profiling.ProfilerRecorder.StartNew(c, n, 300)));
                    R(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop"); R(Unity.Profiling.ProfilerCategory.Render, "Camera.Render");
                    R(Unity.Profiling.ProfilerCategory.Render, "Batches Count"); R(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
                    R(Unity.Profiling.ProfilerCategory.Render, "Triangles Count"); R(Unity.Profiling.ProfilerCategory.Render, "Shadow Casters Count");
                    R(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
                    foreach (var n in Perf.Names) R(Unity.Profiling.ProfilerCategory.Scripts, n);
                    Perf.Track = true; Perf.ResetBytes(); ChunkManager.LogSlow = true;
                }
                void Stop(string tag)
                {
                    var sb = new System.Text.StringBuilder($"PERF {tag}:");
                    foreach (var (n, r) in recs)
                    {
                        int c = r.Count; double t = 0, mx = 0; int slow = 0;
                        for (int i = 0; i < c; i++) { double v = r.GetSample(i).Value; t += v; mx = System.Math.Max(mx, v); if (n == "PlayerLoop" && v > 16.7e6) slow++; }
                        double avg = c > 0 ? t / c : 0;
                        bool time = r.UnitType == Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds;
                        if (time && avg < 1e4 && mx < 1e5) continue;   // boşları atla
                        sb.Append(time ? $" | {n} {avg / 1e6:F2} ms (en çok {mx / 1e6:F1})" : n.StartsWith("GC") ? $" | GC {avg / 1024:F1} KB/kare (en çok {mx / 1024:F0})" : $" | {n.Replace(" Count", "")} {avg:F0}");
                        if (n == "PlayerLoop") sb.Append($" [{c} kare, >16,7 ms: {slow}]");
                    }
                    Log(sb.ToString()); foreach (var (_, r) in recs) r.Dispose(); recs.Clear();
                    var gb = new System.Text.StringBuilder($"PERF-GC {tag}:"); foreach (var m in Perf.All) if (m.calls > 0 && m.bytes > 0) gb.Append($" {m.name} {m.bytes / (double)m.calls / 1024:F2} KB/çağrı ({m.calls})");
                    Log(gb.ToString()); Perf.Track = false;
                }
                void Bench(string tag, Action setup, float secs = 3) { Do(setup, 2); Do(Start, secs); Do(() => Stop(tag)); }
                Do(() => { Clock.tod = .4f; Teleport(8.5f, 27, .6f, .35f, 8); }, 3);
                Do(() =>
                {   // ince nehir dizini doğrulaması: rastgele 200 bin noktada eski hesapla birebir aynı mı
                    var rr = new System.Random(5); int bad = 0; float worst = 0;
                    for (int n = 0; n < 200000; n++)
                    {
                        float px = (float)(rr.NextDouble() * 3000 - 1500), pz = (float)(rr.NextDouble() * 2000 - 400);
                        float a1 = City.RiverD(px, pz), a2 = City.RiverDSlow(px, pz); if (a1 != a2) { bad++; worst = Mathf.Max(worst, Mathf.Abs(a1 - a2)); }
                    }
                    var sw = System.Diagnostics.Stopwatch.StartNew(); float acc = 0; for (int n = 0; n < 100000; n++) acc += City.RiverD(-200 + n % 300, 300 + n / 300 % 300); long tf = sw.ElapsedTicks;
                    sw.Restart(); for (int n = 0; n < 100000; n++) acc += City.RiverDSlow(-200 + n % 300, 300 + n / 300 % 300); long ts = sw.ElapsedTicks;
                    Log($"NEHİR DİZİNİ: 200 bin noktada fark {bad} (en çok {worst}), hız ince {tf * 1000.0 / System.Diagnostics.Stopwatch.Frequency:F1} ms / eski {ts * 1000.0 / System.Diagnostics.Stopwatch.Frequency:F1} ms (100 bin çağrı) {acc:F0}");
                });
                Bench("sokak", () => { });
                Do(() => Log($"uzak gizlenen simge parçası: {Landmarks.FarHidden}"));
                Do(() =>
                {   // havuzlanan Geo'lar bloklar arası durum taşımamalı: aynı blok farklı bloklardan sonra aynı çıkmalı
                    var CM = ChunkManager.I; string a1 = CM.RebuildHash(-3, 8), b1 = CM.RebuildHash(0, 0); CM.RebuildHash(4, 9);
                    string a2 = CM.RebuildHash(-3, 8); CM.RebuildHash(-2, 6); string b2 = CM.RebuildHash(0, 0);
                    Log($"YENİDEN KURULUM: (-3,8) {a1} → {(a1 == a2 ? "aynı" : "FARKLI: " + a2)}; (0,0) {b1} → {(b1 == b2 ? "aynı" : "FARKLI: " + b2)}");
                });
                Do(() =>
                {   // görünür çizimlerin dökümü: üst grup → renderer, üçgen, gölge, ayrı malzeme
                    var g = new Dictionary<string, (int n, long tri, int sh, HashSet<Material> m)>(); var allM = new HashSet<Material>();
                    foreach (var r in Object.FindObjectsByType<Renderer>())
                    {
                        if (!r.isVisible || !r.enabled) continue;
                        var t = r.transform; while (t.parent != null && t.parent.parent != null) t = t.parent;
                        string k = t.parent == null ? t.name : t.parent.name + "/" + System.Text.RegularExpressions.Regex.Replace(t.name, @"[-\d ,()]+$", "");
                        long tri = 0; if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh) tri = mf.sharedMesh.triangles.LongLength / 3; else if (r is SkinnedMeshRenderer sk && sk.sharedMesh) tri = sk.sharedMesh.triangles.LongLength / 3;
                        g.TryGetValue(k, out var e); e.m ??= new HashSet<Material>(); foreach (var m in r.sharedMaterials) { e.m.Add(m); allM.Add(m); }
                        g[k] = (e.n + 1, e.tri + tri, e.sh + (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off ? 1 : 0), e.m);
                    }
                    Log($"GÖRÜNÜR: {g.Count} grup, {allM.Count} ayrı malzeme");
                    foreach (var kv in System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(g, x => x.Value.tri * 4 + x.Value.n * 2000 + x.Value.m.Count * 4000), 30))
                        Log($"  {kv.Key}: {kv.Value.n} renderer, {kv.Value.tri / 1000} bin üçgen, {kv.Value.sh} gölge, {kv.Value.m.Count} malzeme");
                    var mc = new Dictionary<string, int>(); foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) { string k = m.shader ? m.shader.name : "?"; mc[k] = mc.TryGetValue(k, out var c) ? c + 1 : 1; }
                    Log("MALZEME/shader: " + string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.OrderByDescending(mc, x => x.Value), x => x.Key + " " + x.Value)));
                });
                Bench("kuşbakışı", () => { Rig.pitch = 1.2f; Rig.dist = 22; });
                Bench("big ben", () => { Teleport(-192, 470, 0, .3f, 8); FreeCam(-140, 22, 470, -185, 30, 380); });
                Bench("gece sokak", () => { Rig.enabled = true; Clock.tod = .75f; Teleport(8.5f, 27, .6f, .35f, 8); });
                Bench("gündüz sokak tekrar", () => { Clock.tod = .4f; });
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-deney") >= 0)
                {
                    Bench("D0 taban", () => Teleport(8.5f, 27, .6f, .35f, 8));
                    Bench("D1 far 320", () => Camera.main.farClipPlane = 320);
                    Bench("D2 +yaya gölgesiz", () => { foreach (var r in ChunkManager.I.transform.Find("Yayalar").GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; });
                    Bench("D3 +ışıksız doku yok", () => { foreach (var r in Object.FindObjectsByType<MeshRenderer>()) if (r.name.Contains("isiksiz doku")) r.enabled = false; });
                    Bench("D4 +gölge yok", () => QualitySettings.shadows = ShadowQuality.Disable);
                    Bench("D5 far 1500 gölge var", () => { Camera.main.farClipPlane = 1500; QualitySettings.shadows = ShadowQuality.All; });
                    Bench("D6 gölge 110 m", () => QualitySettings.shadowDistance = 110);
                    Bench("D7 gölge 110 m, 4 kademe", () => QualitySettings.shadowCascades = 4);
                    Bench("D8 gölge 140 m, 2 kademe, Medium", () => { QualitySettings.shadowCascades = 2; QualitySettings.shadowDistance = 140; QualitySettings.shadowResolution = ShadowResolution.Medium; });
                    Do(() => QualitySettings.shadowResolution = ShadowResolution.VeryHigh);
                }
                // hızlı geçiş: 70 m/s düz gidiş, bloklar oyun içindeki gibi kare başına kurulur
                float gz = 27; double t0 = 0;
                Do(() => { Teleport(1, gz, 0, .3f, 8); Start(); t0 = EditorApplication.timeSinceStartup; });
                Until("geçiş", () => { float dt = Mathf.Min(Time.deltaTime, .05f); gz += 70 * dt; Pl.x = 1; Pl.z = gz; Pl.y = Net.GY(1, gz); return EditorApplication.timeSinceStartup - t0 > 8; }, 12);
                Do(() => { Stop($"70 m/s geçiş ({gz - 27:F0} m)"); Log($"bellek: {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB, Transform {Object.FindObjectsByType<Transform>().Length}, Renderer {Object.FindObjectsByType<MeshRenderer>().Length}, mesh {Resources.FindObjectsOfTypeAll<Mesh>().Length}, malzeme {Resources.FindObjectsOfTypeAll<Material>().Length}, ışık {Object.FindObjectsByType<Light>().Length}"); Clock.tod = 11f / 24; });
                return;
            }
            if (scen == "vardiyabus" || scen == "vardiyabus2" || scen == "vardiyaviraj" || scen == "vardiyatram")
            {
                void St(string tag) => Log($"VARDİYA {tag}: {Shift.mode} durak {(Shift.On ? Shift.GoalName : "-")} kalan {(Shift.On ? Shift.Remaining : 0):F0} m hattan {Shift.off:F1} m süre {Shift.legT:F0}/{Shift.legLim:F0} sarsıntı {Shift.bumps} yolcu {Shift.onboard} yapılan {Shift.stopsDone} para {Save.m} hız {Hud.Speed:F0} · '{(Shift.On ? Shift.Text() : "")}' · ipucu '{Pl.Interaction().text}' · mesaj '{Hud.ToastNow}' · rota {Gps.Path.Count}");
                Do(() => Save.m = 500);
                if (scen != "vardiyatram")
                {
                    Car b = null; Traffic.BusLine R = null; float maxOff = 0;
                    // otomatik sürücü: hattın 9 m ilerisine yönel, viraj ve durakta yavaşla
                    void Auto()
                    {
                        if (!Shift.BusOn) return;
                        var p = Traffic.BusPos(R, Shift.prog + 8); float a = Mathf.Atan2(p.x - b.x, p.y - b.z), e = Mathf.Atan2(Mathf.Sin(a - b.h), Mathf.Cos(a - b.h)), d = Shift.Remaining, v = 13;
                        var q = Traffic.BusPos(R, Shift.prog + 22) - Traffic.BusPos(R, Shift.prog + 18); float tn = Mathf.Abs(Mathf.DeltaAngle(b.h * Mathf.Rad2Deg, Mathf.Atan2(q.x, q.y) * Mathf.Rad2Deg));
                        if (tn > 15 || Mathf.Abs(e) > .2f) v = 5; v = Mathf.Min(v, Mathf.Sqrt(2 * 4 * Mathf.Max(0, d - .5f))); if (d < 1 || d > R.L - 6) v = 0;
                        foreach (var o in Cars.all) { if (o == b || o.ghost > 0) continue; float rx = o.x - b.x, rz = o.z - b.z, al = rx * b.dx + rz * b.dz; if (al > 0 && al < 13 && Mathf.Abs(rx * b.dz - rz * b.dx) < 2.4f) v = 0; }
                        GameInput.ForceMove = new Vector2(Mathf.Clamp(-e * 3, -1, 1), b.v < v - .3f ? 1 : b.v > v + .3f ? -1 : 0); maxOff = Mathf.Max(maxOff, Shift.off);
                    }
                    if (scen == "vardiyaviraj")
                    {   // köşe dönüşü: üç hatta, içinde viraj olan en kısa etap baştan sona sürülür
                        foreach (int li in new[] { 0, 1, 3 })
                        {
                            Do(() =>
                            {
                                b = Traffic.buses.Find(c => c.li == li); R = Traffic.BLINES[li]; int n = R.stopS.Length, bk = 0; float bl = 1e9f; int bc = 0;
                                for (int k = 0; k < n; k++) { float len = CityMath.Mod(R.stopS[(k + 1) % n] - R.stopS[k], R.L); int cv = 0; for (int q = 0; q < R.slow.Length; q += 2) if (CityMath.Mod(R.slow[q] - R.stopS[k], R.L) < len) cv++; if (cv > 0 && len < bl) { bl = len; bk = k; bc = cv; } }
                                b.s = R.stopS[bk] + 1; b.si = (bk + 1) % n; b.dw = 0; b.sp = 0; var p = Traffic.BusPos(R, b.s); var q1 = Traffic.BusPos(R, b.s + 2) - p; b.x = p.x; b.z = p.y; b.h = Mathf.Atan2(q1.x, q1.y);
                                Teleport(b.x, b.z, 0, .3f, 8); maxOff = 0; Shift.StartBus(Pl, b); Log($"hat {R.no}: etap {bl:F0} m, viraj noktası {bc}");
                            }, .3f);
                            Until("etap " + li, () => { Auto(); return Shift.stopsDone >= 1; }, 110); Do(() => { GameInput.ForceMove = null; St("viraj etabı"); Log($"en çok sapma {maxOff:F1} m"); Shift.End(Pl); }, .3f);
                        }
                        return;
                    }
                    Do(() => { b = Traffic.buses[0]; R = Traffic.BLINES[b.li]; b.s = CityMath.Mod(R.stopS[b.si] - 12, R.L); var p0 = Traffic.BusPos(R, b.s); b.x = p0.x; b.z = p0.y; Teleport(b.x, b.z, 0, .3f, 8); Pl.x += 6; }, .5f);
                    Until("otobüs durakta", () => { Pl.x = b.x + 9 * Mathf.Cos(b.h); Pl.z = b.z - 9 * Mathf.Sin(b.h); return b.dw > 3; }, 60);
                    Do(() => { float s = Mathf.Sin(b.h), k = Mathf.Cos(b.h); Pl.x = b.x + 2.6f * k + 4 * s; Pl.z = b.z - 2.6f * s + 4 * k; }, .2f);
                    Do(() => { St("durakta"); Shift.TryStart(Pl); St("başladı"); }, .4f); Shot("vb_basla");
                    if (scen == "vardiyabus") {
                    Until("1. durak", () => { Auto(); return Shift.stopsDone >= 1; }, 75); Do(() => { GameInput.ForceMove = null; St("yolcu"); Log($"en çok sapma {maxOff:F1} m"); }, .9f);
                    Shot("vb_yolcu"); Until("kalkış", () => Shift.doorT <= 0, 9);
                    Until("yolda", () => { Auto(); return Shift.legT > 6; }, 10); Shot("vb_yolda", .1f);
                    Until("2. durak", () => { Auto(); return Shift.stopsDone >= 2; }, 75); Do(() => St("2. durak")); Until("kalkış 2", () => Shift.doorT <= 0, 9);
                    Do(() => Object.FindAnyObjectByType<CityMap>().OpenMap(), 1); Shot("vb_harita"); Do(() => Object.FindAnyObjectByType<CityMap>().CloseMap(), .2f);
                    // çarpma: önündeki park etmiş arabaya
                    Car wall = null; Do(() => { wall = Car.Make("sehir"); wall.ai = false; wall.parked = true; wall.x = b.x + b.dx * 30; wall.z = b.z + b.dz * 30; Cars.Add(wall); GameInput.ForceMove = new Vector2(0, 1); });
                    Until("çarpma", () => Shift.bumps > 0, 10); Do(() => { GameInput.ForceMove = null; St("çarptı"); Cars.Remove(wall); });
                    return; }
                    // durağı kaçır: hattın üstünde durağın 30 m ötesine
                    Do(() => { float s = R.stopS[Shift.target] + 30; var p = Traffic.BusPos(R, s); Shift.prog = CityMath.Mod(s - 5, R.L); b.x = p.x; b.z = p.y; var q = Traffic.BusPos(R, s + 2) - p; b.h = Mathf.Atan2(q.x, q.y); }, .4f);
                    Do(() => { St("kaçırdı"); b.v = 0; }, .1f);
                    Do(() => { Pl.Interaction().fn?.Invoke(); St("bitti"); Log($"otobüs hatta: ai {b.ai} s {b.s:F0} si {b.si} dw {b.dw:F1} oyuncu {Vector2.Distance(new Vector2(Pl.x, Pl.z), new Vector2(b.x, b.z)):F1} m ötede"); }, .6f); Shot("vb_bitti");
                    float s1 = 0; Do(() => s1 = b.s, 6); Do(() => Log($"yapay zekâ sürüyor: {CityMath.Mod(b.s - s1 + 5, R.L) - 5:F0} m, hız {b.sp:F1}"));
                    // hattan uzakta bırak, geri bin, yine bırak, uzaklaş
                    Do(() => { Shift.StartBus(Pl, b); b.x += 64; b.z += 3; b.v = 0; }, .5f); Do(() => { St("hattan uzak"); Shift.End(Pl); Log($"bırakıldı: ai {b.ai} ipucu '{Pl.Interaction().text}'"); Pl.Interaction().fn?.Invoke(); St("geri bindi"); Shift.End(Pl); Teleport(8.5f, 1027, 0, .3f, 8); }, .5f);
                    Do(() => Log($"uzaklaşınca: ai {b.ai} parked {b.parked}"));
                    // içeriden: otobüse bin, öne yürü
                    Do(() => { Pl.BoardBus(b); Pl.rx = 0; Pl.rz = 4.2f; }, .3f); Do(() => { Log("içeride önde: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); }, .4f); Do(() => { St("içeriden başladı"); Shift.bus.v = 0; Pl.ExitCar(); St("ExitCar"); Log($"görev {Mission.stage} ms {Pl.ms} arabada {Pl.inCar}"); });
                }
                else
                {
                    Tramlink T = null; Tramlink.Unit u = null; float vm = 14; bool warned = false;
                    void Auto() { if (!Shift.TramOn) return; float d = Shift.Remaining, v = Mathf.Min(vm, Mathf.Sqrt(2 * 2.6f * Mathf.Max(0, d - .5f))); warned |= T.CurveAhead(u); if (T.CurveAhead(u) && vm < 15) v = 5; if (d < 1 || d > T.L - 4) v = 0; GameInput.ForceMove = new Vector2(0, u.sp < v - .2f ? 1 : u.sp > v + .2f ? -1 : 0); }
                    Do(() => { T = Tramlink.I; u = T.units[0]; u.s = CityMath.Mod(T.StopLead(u.si) - 15, T.L); Teleport(u.Mid.x, u.Mid.z, 0, .3f, 9); }, .3f);
                    Until("tramvay durakta", () => { var st = T.StopOf(u, true); if (u.dw <= 0) { Pl.x = st.p.x; Pl.z = st.p.y; } return u.dw > 3 && u.door > .9f; }, 70);
                    Do(() => { var st = T.StopOf(u, false); Pl.x = st.p.x; Pl.z = st.p.y; St("peronda"); Shift.TryStart(Pl); St("başladı"); }, .5f); Shot("vt_basla");
                    Until("yolda", () => { Auto(); return u.sp > 9; }, 12); Do(() => St("yolda")); Shot("vt_yolda", .1f);
                    Until("1. durak", () => { Auto(); return Shift.stopsDone >= 1; }, 80); Do(() => { GameInput.ForceMove = null; }, 1.3f); Do(() => { St("yolcu"); Log($"kapı {u.door:F2} viraj uyarısı {warned}"); var st = T.StopOf(u, false); FreeCam(st.p.x + st.d.x * 11 + st.side.x * 1.5f, 3, st.p.y + st.d.y * 11 + st.side.y * 1.5f, u.Mid.x, 1.5f, u.Mid.z); }, .1f);
                    Shot("vt_yolcu", .1f); Do(() => Rig.enabled = true); Until("kalkış", () => Shift.doorT <= 0, 9);
                    Do(() => { St("kalktı"); u.s = T.StopLead(Shift.target) + 1; u.sp = 14; }, 1); Do(() => { St("kaçırdı"); vm = 15; });
                    // virajın 25 m önüne tam hızla koy: tek savrulma cezası beklenir
                    Do(() => { float s = u.s; u.sp = 7.5f; for (int k = 0; k < 4000 && T.CurveNear(u); k++) u.s = CityMath.Mod(u.s + 1, T.L); for (int k = 0; k < 4000 && !T.CurveNear(u); k++) u.s = CityMath.Mod(u.s + 1, T.L); u.sp = 13; Shift.bumps = 0; GameInput.ForceMove = new Vector2(0, 1); Log($"viraj önü s {s:F0} → {u.s:F0}"); }, 1);
                    Do(() => St("viraja giriyor")); Until("savrulma", () => Shift.bumps > 0, 8); Do(() => { }, 1.5f); Do(() => { St("savruldu"); Log($"ceza sayısı {Shift.bumps} (beklenen 1)"); });
                    Do(() => GameInput.ForceMove = new Vector2(0, -1), 5); Do(() => { GameInput.ForceMove = null; St("durdu"); Pl.Interaction().fn?.Invoke(); St("bitti"); Log($"sürücüsüz: {!u.drv} oyuncu {Vector2.Distance(new Vector2(Pl.x, Pl.z), new Vector2(u.Mid.x, u.Mid.z)):F1} m ötede ms {Pl.ms}"); }, .5f); Shot("vt_bitti");
                    float s1 = 0; Do(() => s1 = u.s, 6); Do(() => Log($"yapay zekâ sürüyor: {CityMath.Mod(u.s - s1, T.L):F0} m, dw {u.dw:F1}"));
                }
                return;
            }
            if (scen == "gorev")
            {   // görev türleri: simge yapıya yolculuk, kurye (teslim + gecikme), VIP (yumuşak, çarpma, inme)
                Car C = null; float m0 = 0;
                void Put(float x, float z) { C.x = x; C.z = z; C.v = 0; C.sp = 0; Pl.x = x; Pl.z = z; ChunkManager.I.UpdateChunks(x, z, 200); }
                void St(string tag) => Log($"GÖREV {tag}: aşama {Mission.stage} tür {Mission.kind} ({Mission.x:F0},{Mission.z:F0}) yol {Mission.dist:F0} m süre {Mission.lim} konfor {Mission.comfort:F0} para {Save.m} · '{Mission.Text(Pl)}' · rota {Gps.Path.Count} nokta {Gps.Length:F0} m · mesaj '{Hud.ToastNow}'");
                void Next(Mission.Kind k, string shot)
                {
                    Do(() => { Mission.Force = k; Mission.cool = 0; }); Until("teklif " + k, () => Mission.stage == 1, 5);
                    Do(() => { St("teklif"); m0 = Save.m; Put(Mission.x - 3, Mission.z + 22); FreeCam(Mission.x + 8, 4, Mission.z + 8, Mission.x, 1, Mission.z); }, 1); Shot(shot);
                    Do(() => { Rig.enabled = true; Put(Mission.x, Mission.z); }); Until("alındı " + k, () => Mission.stage == 2, 3);
                    Do(() => { }, .5f); Do(() => St("bindi"));
                }
                void Drop() { Do(() => Put(Mission.x, Mission.z), .6f); Do(() => { St("bırakıldı"); Log($"kazanç {Save.m - m0}"); }); }
                Do(() =>
                {
                    int bad = 0; float far = 0; var L = Mission.Places; string names = "";
                    foreach (var (n, p) in L) { names += n + "; "; if (Gps.RoadLength(8, 32, p.x, p.y) <= 0) { bad++; Log("rota yok: " + n); } far = Mathf.Max(far, Gps.Length); }
                    Log($"yerler: {L.Count}, rotasız {bad}: {names}");
                    C = Cars.all.Find(c => c.taxi); Pl.EnterCar(C);
                }, .5f);
                Next(Mission.Kind.Place, "gorev_yer");
                Shot("gorev_yer_rota"); Do(() => Object.FindAnyObjectByType<CityMap>().OpenMap(), 1); Shot("gorev_yer_harita"); Do(() => Object.FindAnyObjectByType<CityMap>().CloseMap(), .3f);
                Drop(); Shot("gorev_yer_varis");
                Next(Mission.Kind.Parcel, "gorev_kurye"); Drop();
                Next(Mission.Kind.Parcel, "gorev_kurye2"); Do(() => Mission.t = Mission.lim + .1f, .3f); Do(() => { St("gecikti"); Log($"kazanç {Save.m - m0}"); });
                Next(Mission.Kind.Vip, "gorev_vip"); Drop();
                Next(Mission.Kind.Vip, "gorev_vip2");
                Do(() => GameInput.ForceMove = new Vector2(0, 1), 1.2f); Do(() => { St("gaz"); GameInput.ForceMove = new Vector2(0, -1); }, .6f);
                Do(() => { St("sert fren"); GameInput.ForceMove = null; Mission.OnCrash(20); St("çarpma"); }, .1f);
                Do(() => { Mission.OnCrash(30); Mission.OnCrash(30); }, .3f); Do(() => { St("VIP indi mi"); });
                Next(Mission.Kind.Parcel, "gorev_kurye3"); Do(() => { Pl.ExitCar(); St("arabadan inildi"); Mission.Force = null; }, .3f);
                return;
            }
            if (scen == "radyo")
            {   // her istasyondan iki şarkı WAV; oyunda istasyon değiştirme, inme/binme, şarkı sonu
                var R = Radio.I;
                Do(() =>
                {
                    for (int k = 1; k < Radio.Names.Length; k++) for (int q = 0; q < 2; q++)
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew(); var d = RadioSynth.Song(k, 1000 * k + q); long ms = sw.ElapsedMilliseconds;
                        float pk = 0; double sq = 0; int nan = 0; foreach (var v in d) { if (float.IsNaN(v)) nan++; pk = Mathf.Max(pk, Mathf.Abs(v)); sq += v * v; }
                        Log($"RADYO {Radio.Names[k]} #{q}: {d.Length / (float)RadioSynth.SR:F1} sn, {ms} ms, tepe {pk:F2}, rms {System.Math.Sqrt(sq / d.Length):F3}, NaN {nan}");
                        Sfx.WriteWav(System.IO.Path.Combine(dir, $"radyo_{k}_{q}.wav"), d, 1, RadioSynth.SR);
                    }
                    R = Radio.I; Log("yaya: " + R.State()); Pl.EnterCar(Cars.all.Find(c => c.taxi));
                }, .1f);
                Until("çalıyor", () => R.State().Contains("çalıyor True"), 30);
                Do(() => { }, 1.5f); Do(() => Log("arabada: " + R.State() + " · " + Radio.Label)); Shot("radyo_etiket", .1f);
                for (int k = 0; k < 3; k++) { Do(() => Radio.Step(1), .1f); Until("istasyon", () => R.State().Contains("çalıyor True"), 30); Do(() => { }, 1); Do(() => Log("değişti: " + R.State() + " · " + Radio.Label)); }
                Do(() => Radio.Step(1), .5f); Do(() => Log("kapalı: " + R.State() + " · " + Radio.Label)); Do(() => Radio.Step(1), 1); Do(() => Log("başa döndü (şarkı ilerlemiş olmalı): " + R.State()));
                Do(() => Pl.ExitCar(), 3); Do(() => { Log("indi: " + R.State()); Pl.EnterCar(Cars.all.Find(c => c.taxi)); }, 1); Do(() => Log("yeniden bindi (≈+4 sn): " + R.State()));
                Do(() => { var s = R.GetComponent<AudioSource>(); s.time = s.clip.length - .5f; }, 2.5f); Do(() => Log("şarkı bitti, yenisi: " + R.State()));
                Do(() => PauseMenu.Show(), 1); Do(() => Log("duraklatıldı: " + R.State())); Shot("radyo_duraklat"); Do(() => PauseMenu.Hide(), 1); Do(() => Log("devam: " + R.State()));
                return;
            }
            if (scen == "taksi")
            {
                Car C = null; float m0 = 0;
                void Put(float x, float z) { C.x = x; C.z = z; C.v = 0; C.sp = 0; ChunkManager.I.UpdateChunks(x, z, 200); }
                Do(() => { Mission.Force = Mission.Kind.Taxi; C = Cars.all.Find(c => c.taxi); m0 = Save.m; Pl.EnterCar(C); Log($"taksiye binildi: {Pl.inCar}"); }, 2.5f);
                Do(() => Log($"görev: aşama {Mission.stage} ({Mission.x:F0},{Mission.z:F0}) · {Mission.Text(Pl)}"), .2f);
                Do(() => { Put(Mission.x - 3, Mission.z + 22); }, 1.5f);
                Shot("taksi_yolcu");
                Do(() => { FreeCam(Mission.x + 9, 5, Mission.z + 9, Mission.x, 1.2f, Mission.z); }, 1);
                Shot("taksi_yolcu_yakin");
                Do(() => { Rig.enabled = true; Put(Mission.x, Mission.z); }, 1.5f);
                Do(() => Log($"yolcu alındı mı: aşama {Mission.stage}, mesafe {Mission.dist:F0} m, süre sınırı {Mission.lim} sn · {Mission.Text(Pl)}"), .2f);
                Shot("taksi_varisa");
                Do(() => Object.FindAnyObjectByType<CityMap>().OpenMap(), 1);
                Shot("taksi_harita");
                Do(() => { Object.FindAnyObjectByType<CityMap>().CloseMap(); Put(Mission.x, Mission.z); }, 1.5f);
                Do(() => Log($"teslim: aşama {Mission.stage}, para {m0} → {Save.m}, yolculuk {Save.n}"), .2f);
                Shot("taksi_tamam");
                Do(() => { Log($"bekleme sonrası yeni görev: aşama {Mission.stage}"); Pl.ExitCar(); }, 5);
                Do(() => Log($"indikten sonra: aşama {Mission.stage}"), 1);
                return;
            }
            if (scen == "mini")
            {
                CityMap M() => Object.FindAnyObjectByType<CityMap>();
                var RM = typeof(CityMap).GetMethod("RenderMini", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Do(() => { Teleport(8.5f, 32, 0, .3f, 9); Cars.PlaceOwned("sehir", 40, 100, 0, null); }, 2);
                Shot("mini_yon0");
                Do(() => { Rig.yaw = Mathf.PI / 2; }, 1.5f);
                Shot("mini_yon90");
                Do(() => { Waypoint.Set(900, 700, 1, Pl.x, Pl.z); Rig.yaw = Mathf.PI; }, 1.5f);
                Shot("mini_waypoint");
                Do(() =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 20; k++) RM.Invoke(M(), null);
                    Log($"mini harita çizimi: {sw.ElapsedMilliseconds / 20f:F2} ms/kare (0,08 sn'de bir)");
                    Teleport(-180, 330, .8f, .3f, 9);
                }, 2);
                Shot("mini_bigben");
                return;
            }
            if (scen == "harita")
            {
                CityMap M() => Object.FindAnyObjectByType<CityMap>();
                var F = typeof(CityMap).GetField("s", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Do(() => { Waypoint.Set(300, 720, 1, Pl.x, Pl.z); Cars.PlaceOwned("sehir", 40, 100, 0, null); M().OpenMap(); Log($"harita açık: {CityMap.Open}, Busy {Hud.Busy}, timeScale {Time.timeScale}"); }, 2);
                Shot("harita_acilis");
                Do(() => F.SetValue(M(), (float)F.GetValue(M()) * 2.2f), 1.5f);
                Shot("harita_yakin");
                Do(() => F.SetValue(M(), (float)F.GetValue(M()) * 2.5f), 1.5f);
                Shot("harita_cok_yakin");
                Do(() => F.SetValue(M(), 0.01f), 1.5f);
                Shot("harita_uzak");
                Do(() => { M().CloseMap(); Log($"harita kapalı: {CityMap.Open}, timeScale {Time.timeScale}"); Teleport(250, 660, 0, .2f, 10); FreeCam(200, 25, 600, 300, 60, 720); }, 2);
                Shot("waypoint_sutun");
                return;
            }
            if (scen == "gps")
            {
                // GPS rotası: rastgele 300 rota yol dışına çıkıyor mu (uçlardaki yola oturma kısımları hariç), süre; harita görüntüleri;
                // yolu kapatan merdivenleri düzeltilen yükseltilmiş istasyonlar (Tools/unity_patches.js 'merdiven yeri', 'limehouse')
                CityMap M() => Object.FindAnyObjectByType<CityMap>();
                var F = typeof(CityMap).GetField("s", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Do(() => Teleport(8.5f, 32, 0, .3f, 9), 2);
                Do(() =>
                {
                    Log($"GPS graf: {Gps.EdgeCount} yönlü kenar");
                    var rnd = new System.Random(7); int ok = 0, none = 0, bad = 0; double ms = 0, ratio = 0;
                    bool Road(float x, float z) => Net.OnOpenGrid(x, z) || Net.OnAveRoad(x, z) || Net.OnRbRoad(x, z);
                    for (int n = 0; n < 300; n++)
                    {
                        float sx, sz, gx, gz;
                        do { sx = rnd.Next(City.XI0 * 64, City.XI1 * 64); sz = rnd.Next(City.ZJ0 * 64, City.ZJ1 * 64); } while (!Road(sx, sz));
                        do { gx = rnd.Next(City.XI0 * 64, City.XI1 * 64); gz = rnd.Next(City.ZJ0 * 64, City.ZJ1 * 64); } while (!Road(gx, gz));
                        var sw = System.Diagnostics.Stopwatch.StartNew(); Gps.ComputeForTest(sx, sz, gx, gz); ms += sw.Elapsed.TotalMilliseconds;
                        if (Gps.Path.Count < 2) { none++; if (none <= 5) Log($"rota yok: ({sx},{sz}) → ({gx},{gz})"); continue; }
                        int off = 0; Vector2 first = default;
                        for (int q = 0; q + 1 < Gps.Path.Count; q++)
                        {
                            Vector2 a = Gps.Path[q], b = Gps.Path[q + 1]; float l = (b - a).magnitude;
                            for (float t = 0; t < l; t += 2) { var p = a + (b - a) * (t / l); if (!Road(p.x, p.y) && !Traffic.OnLinkRoad(p.x, p.y)) { if (off++ == 0) first = p; } }
                        }
                        if (off > 0) { bad++; if (bad <= 5) Log($"yol dışı {off * 2} m (ilk {first}): ({sx},{sz}) → ({gx},{gz})"); } else ok++;
                        ratio += Gps.Length / Mathf.Max(1, Mathf.Abs(gx - sx) + Mathf.Abs(gz - sz));
                    }
                    Log($"GPS 300 rota: temiz {ok}, yol dışı {bad}, rotasız {none}; ortalama {ms / 300:F2} ms; rota/manhattan {ratio / Mathf.Max(1, ok + bad):F2}");
                    Waypoint.Set(900, 700, 1, Pl.x, Pl.z);
                }, 1.5f);
                Do(() => Log($"waypoint rotası: {Gps.Path.Count} nokta, {Gps.Length:F0} m, gösterge '{Waypoint.DistText}'"), .5f);
                Shot("gps_mini");
                Do(() => M().OpenMap(), 1.5f);
                Shot("gps_harita");
                Do(() => F.SetValue(M(), (float)F.GetValue(M()) * 2.5f), 1.5f);
                Shot("gps_harita_yakin");
                // sapma: oyuncu rotanın dışına ışınlanınca yeniden hesaplanmalı
                Do(() => { M().CloseMap(); Teleport(-200, -300, 0, .3f, 9); }, 2);
                Do(() => { M().OpenMap(); Log($"saptıktan sonra: {Gps.Path.Count} nokta, {Gps.Length:F0} m, ilk nokta {Gps.Path[0]}"); }, 1.5f);
                Shot("gps_sapma");
                Do(() => { M().CloseMap(); Waypoint.Clear(); }, 1);
                foreach (var (n, cx, cy, cz, tx, ty, tz) in new[] {
                    ("ist_queenstown", -600f, 5f, 990f, -640f, 6f, 960f), ("ist_queenstown_k", -640f, 4f, 920f, -640f, 6f, 975f),
                    ("ist_vauxhall", -430f, 5f, 860f, -390f, 6f, 835f), ("ist_limehouse", 650f, 5f, 345f, 690f, 6f, 320f),
                    ("ist_forest_hill", 600f, 5f, 1830f, 576f, 6f, 1800f) })
                {
                    Do(() => { Teleport(tx, tz, 0, .3f, 9); FreeCam(cx, cy, cz, tx, ty, tz); }, 2.5f);
                    Shot(n);
                }
                return;
            }
            if (scen == "tramvay")
            {
                // Tramlink (Vehicles/Tramlink.cs): güzergah, duraklar, raylar, uç döngüleri, binme/inme, trafikle çakışma, harita;
                // Norwood viyadüğü altındaki bollardlar (ChunkManager.EndBollards)
                Tramlink TL() => Tramlink.I;
                Tramlink.Stop st0 = null; Tramlink.Unit ridden = null;
                Do(() =>
                {
                    var T = TL(); Log($"Tramlink hazır: {T && T.Ready}, döngü {T.L:F0} m, {T.stops.Count} peron, {T.units.Count} tramvay");
                    foreach (var s in T.stops) Log($"  durak {s.name} → {s.dest} s={s.s:F0} ({s.p.x:F0},{s.p.y:F0}){(s.term ? " uç" : "")}");
                    // yolun üstünde mi: hat noktaları açık ızgarada
                    int off = 0; for (float s = 0; s < T.L; s += 2) { var p = T.Pos(s, out _); if (!Net.OnOpenGrid(p.x, p.y)) off++; }
                    Log($"hat yol dışı örnek: {off} / {Mathf.RoundToInt(T.L / 2)}");
                    st0 = T.stops.Find(s => !s.term);
                    var a = st0.p - st0.side * (City.RW + 1.3f);
                    Teleport(st0.p.x, st0.p.y, 0, .3f, 9);
                    FreeCam(a.x - st0.side.x * 14 - st0.d.x * 20, 16, a.y - st0.side.y * 14 - st0.d.y * 20, a.x, 0, a.y);
                }, 2.5f);
                Shot("tram_durak_hava");
                Do(() => { var a = st0.p - st0.side * (City.RW + 1.3f); FreeCam(st0.p.x + st0.d.x * 22, 1.7f, st0.p.y + st0.d.y * 22, a.x - st0.d.x * 5, 1.5f, a.y - st0.d.y * 5); }, 1);
                Shot("tram_durak_yer");
                Do(() => { var a = st0.p - st0.side * (City.RW + 1.3f) + st0.side * City.LANE; FreeCam(a.x + st0.d.x * 6, 1.2f, a.y + st0.d.y * 6, a.x - st0.d.x * 10, 0, a.y - st0.d.y * 10); }, 1);
                Shot("tram_ray");
                // bir tramvay bu durağa gelsin: bekle, bin
                Until("tramvay durakta", () => TL().BoardableAt(st0) != null, 240);
                Do(() =>
                {
                    var u = TL().BoardableAt(st0); var m = u.Mid; var a = new Vector2(m.x, m.z);
                    FreeCam(a.x - st0.d.x * 30 + st0.side.x * 9, 6, a.y - st0.d.y * 30 + st0.side.y * 9, a.x, 2, a.y);
                    Log($"tramvay durakta: orta gövde ({m.x:F1},{m.z:F1}), peron ({st0.p.x:F1},{st0.p.y:F1}) → uzaklık {Vector2.Distance(a, st0.p - st0.side * (City.RW + 1.3f - City.LANE)):F2} m");
                }, .6f);
                Shot("tram_durakta");
                Do(() =>
                {
                    var u = TL().BoardableAt(st0); var tr = u.Mid.g.transform; Rig.enabled = false; var cam = Camera.main.transform;
                    var r = tr.right; var toP = Ct.W(st0.p.x, 0, st0.p.y) - tr.position; float sd = Mathf.Sign(Vector3.Dot(r, toP));
                    var door = tr.TransformPoint(new Vector3(sd * 1.3f, 1.8f, -2.3f));
                    cam.position = door + r * sd * 3.2f + tr.forward * 1.6f + Vector3.up * .2f; cam.LookAt(door - r * sd * 1.2f);
                    Log($"tram kapı: {u.door:F2}, kanat sayısı {u.leaves.Count}");
                }, .3f);
                Shot("tram_kapi_ici");
                Do(() => { var u = TL().BoardableAt(st0); var tr = u.Mid.g.transform; var cam = Camera.main.transform; var r = tr.right; var toP = Ct.W(st0.p.x, 0, st0.p.y) - tr.position; float sd = Mathf.Sign(Vector3.Dot(r, toP)); var c = tr.position + Vector3.up * 1.7f; cam.position = c + r * sd * 9 - tr.forward * 9 + Vector3.up * 1.2f; cam.LookAt(c); }, .3f);
                Shot("tram_kapilar_acik");
                Do(() => Rig.enabled = true);
                Do(() =>
                {
                    Rig.enabled = true; Pl.x = st0.p.x; Pl.z = st0.p.y; Pl.y = Net.GY(Pl.x, Pl.z);
                    var it = Pl.Interaction(); Log("ipucu: " + it.text); float m0 = Save.m; it.fn?.Invoke(); ridden = Pl.tram;
                    Log($"bindi mi: {Pl.ms} (para {m0} → {Save.m})");
                }, 4);
                Shot("tram_yolculuk");
                Until("sonraki durak, kapılar açık", () => ridden != null && ridden.dw > 1 && ridden.door > .9f && TL().StopOf(ridden, false) != st0, 240);
                Do(() => { var it = Pl.Interaction(); Log("ipucu: " + it.text); it.fn?.Invoke(); Log($"indi: {Pl.ms}, konum ({Pl.x:F1},{Pl.z:F1}) zemin {Net.GY(Pl.x, Pl.z):F2}, kaldırımda {!Net.OnOpenGrid(Pl.x, Pl.z)}"); }, 1.5f);
                Shot("tram_indi");
                // trafikle çakışma: 15 sn boyunca tramvay gövdesi içine giren araba sayısı
                int over = 0, samples = 0;
                for (int k = 0; k < 30; k++)
                    Do(() =>
                    {
                        foreach (var u in TL().units) foreach (var c in u.cars)
                                foreach (var o in Cars.all)
                                {
                                    if (o.tram || o.bl) continue; samples++;
                                    float s = Mathf.Sin(c.h), q = Mathf.Cos(c.h), dx = o.x - c.x, dz = o.z - c.z;
                                    if (Mathf.Abs(dx * s + dz * q) < 5.2f && Mathf.Abs(dx * q - dz * s) < 1.4f) over++;
                                }
                    }, .5f);
                Do(() => Log($"tramvay–araba üst üste binme: {over} (örnek {samples})"));
                // uç döngüleri (havadan)
                foreach (var (n, term) in new[] { ("tram_croydon", "West Croydon"), ("tram_wimbledon", "Wimbledon") })
                {
                    Do(() => { var s = TL().stops.Find(t => t.name == term); var a = s.p; Teleport(a.x, a.y, 0, .3f, 9); FreeCam(a.x + 40, 70, a.y + 40, a.x, 0, a.y); }, 3);
                    Shot(n);
                }
                Do(() => { Rig.enabled = true; Teleport(-500, 2100, 0, .3f, 9); var M = Object.FindAnyObjectByType<CityMap>(); M.OpenMap(); }, 2);
                Shot("tram_harita");
                Do(() => { Object.FindAnyObjectByType<CityMap>().CloseMap(); Teleport(304, 1984, 0, .3f, 9); FreeCam(250, 1.7f, 1984, 304, 5, 1984); }, 2.5f);
                Shot("norwood_bollard");
                return;
            }
            if (scen == "kavsakist")
            {
                // altındaki sokak ray yüzünden kapalı (RAILC) yükseltilmiş istasyonlar: Rotherhithe, Canada Water, Norwood Junction
                foreach (var (n, px, pz, cx, cy, cz, tx, ty, tz) in new[] {
                    ("rot_hava", 576f, 672f, 540f, 45f, 620f, 576f, 0f, 680f), ("rot_yer_g", 576f, 672f, 576f, 1.7f, 730f, 576f, 5f, 672f),
                    ("rot_yer_k", 576f, 672f, 576f, 1.7f, 610f, 576f, 5f, 672f), ("rot_yan", 576f, 672f, 610f, 3f, 690f, 576f, 4f, 672f),
                    ("cw_hava", 576f, 800f, 540f, 45f, 750f, 576f, 0f, 805f),
                    ("nor_hava", 304f, 1984f, 350f, 45f, 1940f, 304f, 0f, 1990f), ("nor_yer_d", 304f, 1984f, 360f, 1.7f, 1984f, 304f, 5f, 1984f),
                    ("nor_yer_b", 304f, 1984f, 250f, 1.7f, 1984f, 304f, 5f, 1984f), ("nor_yan", 304f, 1984f, 300f, 3f, 2020f, 304f, 4f, 1984f),
                    ("nor_tepe_b", 256f, 1984f, 256.1f, 60f, 1984f, 256f, 0f, 1984f), ("nor_tepe_d", 384f, 1984f, 384.1f, 60f, 1984f, 384f, 0f, 1984f) })
                {
                    Do(() => { Teleport(px, pz, 0, .3f, 9); FreeCam(cx, cy, cz, tx, ty, tz); }, 2.5f);
                    Shot(n);
                }
                return;
            }
            if (scen == "agac")
            {
                // Unity'ye özel ağaç/çim: simge parkı (Regent's Park, bake ağaçları), Clapham Common (blok ağaçları), arkadan ışık, çim yakın, LOD
                Unity.Profiling.ProfilerRecorder rend = default;
                void Bench(string tag)
                {
                    Do(() => rend = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Camera.Render", 60), 2.5f);
                    Do(() => { double t = 0; for (int i = 0; i < rend.Count; i++) t += rend.GetSample(i).Value; Log($"ÖLÇÜM {tag}: Camera.Render {(rend.Count > 0 ? t / rend.Count / 1e6 : -1):F2} ms"); rend.Dispose(); });
                }
                void Trees(bool on) { foreach (var g in Object.FindObjectsByType<LODGroup>()) g.gameObject.SetActive(on); }
                Do(() => Teleport(-290, -470, 0, .3f, 9), 3);
                Do(() => FreeCam(-297, 2.6f, -489, -306, 3.4f, -498), 1); Shot("agac0_yakin");
                Do(() => FreeCam(-306 - .37f * 11, 2.2f, -498 - .53f * 11, -306, 4.2f, -498), 1); Shot("agac1_arkadan_isik");
                Do(() => FreeCam(-225, 18, -440, -290, 0, -495), 1); Shot("agac2_regents");
                Do(() => { Rig.enabled = true; Teleport(-900, 1620, 0, .3f, 9); }, 3);
                Do(() => FreeCam(-720, 35, 1490, -900, 0, 1650), 1); Shot("agac3_clapham");
                Do(() => FreeCam(-905, 1.6f, 1598, -925, 0, 1612), 1); Shot("agac4_cim_yakin");
                Do(() => FreeCam(-880, 4, 1580, -960, 0, 1650), 1); Shot("agac5_cim_orta");
                Do(() => FreeCam(-905, 9, 1560, -975, 2, 1730), 1); Shot("agac6_uzak_lod");
                Do(() =>
                {
                    int grp = 0; long t0 = 0, t1 = 0;
                    foreach (var g in Object.FindObjectsByType<LODGroup>()) { grp++; var L = g.GetLODs(); t0 += L[0].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3; t1 += L[1].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3; }
                    Log($"ağaç grupları {grp}, yakın {t0} üçgen, uzak {t1} üçgen");
                });
                Bench("ağaçlı");
                Do(() => Trees(false)); Bench("ağaçsız");
                Do(() => Trees(true));
                return;
            }
            if (scen == "clapham")
            {
                Do(() =>
                {
                    Teleport(-770, 1530, 0, .3f, 9);
                    int ave = 0; foreach (var (i, j) in ChunkManager.COMMON) { var f = City.GetBlockInfo(i, j); if (f.kind == City.BlockKind.Ave) ave++; if (!f.park) Log($"park değil: {i},{j} {f.kind}"); }
                    Log($"Clapham Common: {ChunkManager.COMMON.Length} blok, {ave} caddeli");
                }, 3);
                Do(() => FreeCam(-700, 120, 1480, -900, 0, 1650), 1.5f); Shot("cc0_genel");
                Do(() => FreeCam(-770, 14, 1528, -800, 6, 1562), 1); Shot("cc1_kilise");
                Do(() => FreeCam(-850, 7, 1550, -864, 3, 1568), 1); Shot("cc2_bandstand");
                Do(() => FreeCam(-970, 14, 1608, -992, 0, 1632), 1); Shot("cc3_mountpond");
                Do(() => FreeCam(-905, 12, 1675, -930, 0, 1700), 1); Shot("cc4_longpond");
                Do(() => { Rig.enabled = true; Teleport(-930, 1620, 0, .3f, 9); var M = Object.FindAnyObjectByType<CityMap>(); M.OpenMap(); var F = typeof(CityMap).GetField("s", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); F.SetValue(M, (float)F.GetValue(M) * 1.6f); }, 2);
                Shot("cc5_harita");
                Do(() => Object.FindAnyObjectByType<CityMap>().CloseMap());
                return;
            }
            if (scen == "kx")
            {   // King's Cross: dış/iç görüntüler, concourse'tan merdivenle perona, LNER treniyle Finsbury Park'a
                Do(() =>
                {
                    ap = Pl.gameObject.AddComponent<Autopilot>();
                    Teleport(179, -458, Mathf.PI, .3f, 9);
                    foreach (var (i, j) in ChunkManager.KXBLK) { var f = City.GetBlockInfo(i, j); Log($"KX blok {i},{j}: {f.kind} {f.lm}"); }
                    int li = System.Array.FindIndex(Metro.LINES, L => L.name.StartsWith("LNER")); Log($"LNER hat {li}, duraklar: {string.Join(", ", System.Array.ConvertAll(System.Array.FindAll(Metro.STN, s => s.line == li), s => s.name))}");
                }, 3);
                Do(() => FreeCam(262, 62, -408, 186, 6, -488), 1.5f); Shot("kx0_genel");
                Do(() => FreeCam(184, 3.5f, -446, 186, 15, -471), 1); Shot("kx1_cephe");
                Do(() => FreeCam(149, 3.4f, -479, 175, 7, -497), 1); Shot("kx2_concourse");
                Do(() => FreeCam(128, 9, -462, 152, 5, -488), 1); Shot("kx2b_concourse_dis");
                Do(() => FreeCam(176, 5.5f, -474, 196, 4, -503), 1); Shot("kx3_hangar");
                Do(() => FreeCam(262, 70, -640, 192, 0, -820), 1.5f); Shot("kx4_raylar");
                Do(() => { Rig.enabled = true; Teleport(179, -462, Mathf.PI, .3f, 7); }, 1.5f);
                Do(() => { foreach (var p in new[] { new Vector2(179, -467), new Vector2(179, -476), new Vector2(180.6f, -490), new Vector2(180.6f, -505.6f), new Vector2(183.25f, -505.6f), new Vector2(183.25f, -494) }) { var q = p; ap.pts.Enqueue(() => q); } });
                Until("perona çıkıldı", () => Pl.ms == "platform", 40);
                Do(() => { Log("peron: " + Where() + " · istem: " + Pl.Interaction().text); Pl.z = -486; }, 1);
                Shot("kx5_peron", .1f);
                Until("tren geldi, kapılar açık", () => Pl.Interaction().fn != null && Pl.Interaction().text.Contains("board"), 150);
                Do(() => { Log("istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log("bindi: " + Where()); }, 1f);
                Until("tren kalktı", () => Pl.train == null || !Pl.train.dwell, 30);
                Do(() => Log("yolda: " + Where()), 8);
                Shot("kx6_yolda", .1f);
                Until("Finsbury Park, kapılar açık", () => Pl.train != null && Pl.train.dwell && Pl.train.door > .7f, 120);
                Do(() => { Log("istasyon: " + Metro.STN[Pl.train.st].name + " · istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log("indi: " + Where()); }, 1.5f);
                Shot("kx7_finsbury", .1f);
                Do(() => { Teleport(190, -480, 0, .3f, 9); var M = Object.FindAnyObjectByType<CityMap>(); M.OpenMap(); }, 2);
                Shot("kx8_harita");
                Do(() => Object.FindAnyObjectByType<CityMap>().CloseMap());
                return;
            }
            if (scen == "stadlar")
            {
                foreach (var key in new[] { "xvalley", "xbrisbane" })
                {
                    var E = System.Array.Find(ChunkManager.EXTRAS, q => q.key == key); float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2;
                    Do(() =>
                    {
                        Teleport(cx - 40, cz + 34, 0, .3f, 8);
                        Log($"{E.name}: blok {E.i},{E.j} LM={(City.LM.TryGetValue((E.i, E.j), out var v) ? v : "-")}");
                    }, 3);
                    Do(() => FreeCam(cx - 52, 34, cz + 46, cx, 4, cz), 1.5f); Shot(key + "_1");
                    Do(() => FreeCam(cx + 50, 26, cz - 44, cx, 6, cz), 1); Shot(key + "_2");
                    Do(() => FreeCam(cx - 6, 16, cz + 4, cx + 16, 9, cz - 4), 1); Shot(key + "_ic");
                    Do(() => FreeCam(cx - 34, 4, cz + 8, cx, 8, cz), 1); Shot(key + "_giris");
                }
                return;
            }
            if (scen == "waterloo")
            {
                // Waterloo terminali (ChunkManager.Waterloo.cs): Victory Arch, tren holü, peron, sokak altı
                Do(() => Teleport(150, 790, 0, .3f, 8), 2);
                var views = new (string n, float cx, float cy, float cz, float tx, float ty, float tz)[] {
                    ("wl_arch", 182, 14, 790, 140, 18, 768),
                    ("wl_kus", 170, 70, 700, 80, 10, 768),
                    ("wl_hol", 30, 36, 735, 75, 14, 768),
                    ("wl_peron", 84, 10.7f, 773.4f, 116, 13.5f, 768),
                    ("wl_sokak", 160, 1.8f, 766, 100, 6, 768),
                    ("wl_bati", -10, 18, 768, 60, 15, 768) };
                foreach (var v in views) { var V = v; Do(() => FreeCam(V.cx, V.cy, V.cz, V.tx, V.ty, V.tz), 3); Shot(V.n, 1); }
                return;
            }
            if (scen == "blokdok")
            {
                // -blok i0,i1,j0,j1: blok türleri, simgeler, istasyon kesikleri ve yakındaki istasyon girişleri
                var ab = Environment.GetCommandLineArgs(); int bi = Array.IndexOf(ab, "-blok");
                var bv = (bi >= 0 && bi + 1 < ab.Length ? ab[bi + 1] : "-2,3,9,13").Split(',').Select(int.Parse).ToArray();
                Do(() =>
                {
                    for (int j = bv[2]; j <= bv[3]; j++) for (int i = bv[0]; i <= bv[1]; i++)
                        {
                            var f = City.GetBlockInfo(i, j);
                            Log($"blok {i},{j}: {f.kind} lm={f.lm} shop={f.shop} park={f.park} ave={(f.ave != null ? f.ave.Count : 0)} cut={(Metro.CutsAt(i, j) != null)}");
                        }
                    float x0 = bv[0] * City.B, x1 = (bv[1] + 1) * City.B, z0 = bv[2] * City.B, z1 = (bv[3] + 1) * City.B;
                    foreach (var a in Metro.ACC) if (a.kx > x0 && a.kx < x1 && a.kz > z0 && a.kz < z1)
                            Log($"giriş {Metro.LINES[Metro.STN[a.st].line].name} · {Metro.STN[a.st].name}: k=({a.kx:0.0},{a.kz:0.0}) over={a.over} bld={a.bld} al={a.al:0.0} lat={a.lat:0.0} oh={a.oh:0.0}");
                    foreach (var A in Net.AVE) foreach (var g in A.segs)
                            if (Mathf.Max(g.ax, g.bx) > x0 && Mathf.Min(g.ax, g.bx) < x1 && Mathf.Max(g.az, g.bz) > z0 && Mathf.Min(g.az, g.bz) < z1)
                                Log($"cadde {A.name}: ({g.ax:0},{g.az:0}) → ({g.bx:0},{g.bz:0})");
                    float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2; Teleport(cx, cz, 0, .3f, 8); FreeCam(cx, 260, cz + 1, cx, 0, cz);
                }, 2);
                Shot("blok_kus", 3);
                return;
            }
            if (scen == "vauxhall")
            {
                // Vauxhall (South Western Railway) beyaz Viktorya kanopisi (Tools/unity_patches.js)
                Do(() => Teleport(-384, 815, 0, .3f, 8), 2);
                var views = new (string n, float cx, float cy, float cz, float tx, float ty, float tz)[] {
                    ("vx_peron", -404, 10.7f, 837.6f, -370, 11.2f, 835.5f),
                    ("vx_peron2", -368, 10.7f, 826.6f, -400, 11.6f, 829.5f),
                    ("vx_dis", -345, 20, 800, -384, 11, 832),
                    ("vx_yan", -430, 13, 860, -384, 12, 832) };
                foreach (var v in views) { var V = v; Do(() => FreeCam(V.cx, V.cy, V.cz, V.tx, V.ty, V.tz), 3); Shot(V.n, 1); }
                return;
            }
            if (scen == "hatlar")
            {
                // Metropolitan, Hammersmith & City, South Western Railway (Tools/unity_patches.js)
                Do(() =>
                {
                    for (int li = 15; li < Metro.LINES.Length; li++)
                    {
                        var L = Metro.LINES[li]; var sb = new System.Text.StringBuilder();
                        for (int k = 0; k < Metro.STN.Length; k++) if (Metro.STN[k].line == li) sb.Append($"{Metro.STN[k].name} ({Metro.STN[k].x:0},{Metro.STN[k].z:0}) ");
                        int acc = Metro.ACC.Count(a => Metro.STN[a.st].line == li), tr = 0;
                        Log($"hat {li} {L.name}: {sb}| giriş {acc}");
                    }
                    Teleport(-384, 820, 0, .3f, 8);
                }, 2);
                var views = new (string n, float cx, float cy, float cz, float tx, float ty, float tz)[] {
                    ("swr_vauxhall", -330, 22, 790, -384, 9, 832),
                    ("swr_vauxhall_yer", -400, 1.8f, 845, -330, 10, 832),
                    ("swr_waterloo", 180, 30, 720, 60, 6, 790),
                    ("swr_kus", -300, 260, 1250, -450, 0, 950),
                    ("swr_clapham", -980, 25, 1330, -1024, 8, 1400) };
                foreach (var v in views) { var V = v; Do(() => { Teleport(V.tx, V.tz + 20, 0, .3f, 8); }, 1); Do(() => FreeCam(V.cx, V.cy, V.cz, V.tx, V.ty, V.tz), 3); Shot(V.n, 1); }
                Do(() => { Rig.enabled = true; Teleport(-256, -560, 0, .25f, 7); }, 3);
                Shot("met_bakerst", 1);
                Do(() => { Teleport(736, -370, 0, .25f, 7); }, 3);
                Shot("hc_whitechapel", 1);
                return;
            }
            if (scen == "imperial")
            {   // Imperial College London (ChunkManager.Imperial.cs): blok merkezine göre görünümler
                float cx = 0, cz = 0;
                Do(() =>
                {
                    var L = ChunkManager.ExtraLabels.Find(l => l.name == "Imperial College London");
                    if (L == null) { Log("Imperial etiketi yok!"); return; }
                    cx = L.x; cz = L.z; Log($"Imperial merkez ({cx},{cz})"); Teleport(cx, cz + 40, 0, .3f, 8);
                }, 2.5f);
                var views = new (string n, float dx, float dy, float dz, float tx, float ty, float tz)[] {
                    ("imp_genel", 70, 60, 110, 0, 25, 0),
                    ("imp_kule", -30, 12, 45, -10, 40, 1),
                    ("imp_kule_tepe", -2, 78, 22, -10, 76, 1),
                    ("imp_giris", 30, 3, 36, 15, 6, 21),
                    ("imp_cim", -20, 1.8f, 26, 0, 6, -10),
                    ("imp_arka", -40, 30, -70, 0, 12, -10),
                    ("imp_kus", 5, 130, 30, 0, 0, 0) };
                foreach (var v in views) { var V = v; Do(() => FreeCam(cx + V.dx, V.dy, cz + V.dz, cx + V.tx, V.ty, cz + V.tz), 2.5f); Shot(V.n, 1); }
                Do(() => { Clock.tod = .68f; FreeCam(cx + 70, 40, cz + 110, cx, 25, cz); }, 3);
                Shot("imp_gece", 1);
                return;
            }
            if (scen == "kampus")
            {
                // University of London kampüsü (ChunkManager.Campus.cs) + otobüs şeridi yazısı
                Do(() => { foreach (var c in ChunkManager.CAMPUS) Log($"kampüs {c.key}: lm={City.GetBlockInfo(c.i, c.j).lm}"); Teleport(32, -380, 0, .3f, 8); }, 2);
                var views = new (string n, float cx, float cy, float cz, float tx, float ty, float tz)[] {
                    ("kampus_genel", 120, 110, -250, 10, 0, -450),
                    ("kampus_senate", 60, 26, -340, 32, 22, -420),
                    ("kampus_ucl", 30, 16, -465, -32, 10, -482),
                    ("kampus_soas", -10, 24, -360, -32, 6, -416),
                    ("kampus_square", 80, 30, -355, 100, 4, -420),
                    ("kampus_kus", 40, 140, -470, 32, 0, -440) };
                foreach (var v in views) { var V = v; Do(() => FreeCam(V.cx, V.cy, V.cz, V.tx, V.ty, V.tz), 2); Shot(V.n, 1); }
                Do(() => { Rig.enabled = true; Teleport(-4, -482, Mathf.PI / 2, .15f, 6); }, 2);
                Shot("kampus_yaya", 1);
                Do(() =>
                {
                    var R = Traffic.BLINES.First(l => l.ok); int m = R.pts.Length / 2;
                    for (int k = 0; k < m; k++)
                    {
                        float ax = R.pts[k * 2], az = R.pts[k * 2 + 1], bx = R.pts[(k + 1) % m * 2], bz = R.pts[(k + 1) % m * 2 + 1], l = CityMath.Hypot(bx - ax, bz - az);
                        if (l > 50) { float ex = (bx - ax) / l, ez = (bz - az) / l; Teleport(ax, az, 0, .3f, 8); FreeCam(ax + ex * 2, 1.8f, az + ez * 2, ax + ex * 14, 0, az + ez * 14); break; }
                    }
                }, 2);
                Shot("buslane_yazi", 1);
                return;
            }
            if (scen == "buslane")
            {
                // bloomsbury blok dökümü (kampüs yeri için) + otobüs şeridi kareleri
                Do(() =>
                {
                    for (int j = -13; j <= -6; j++) for (int i = -3; i <= 3; i++)
                        {
                            var f = City.GetBlockInfo(i, j);
                            Log($"blok {i},{j}: {f.kind} lm={f.lm} shop={f.shop} park={f.park} ave={(f.ave != null ? f.ave.Count : 0)} cut={(Metro.CutsAt(i, j) != null)}");
                        }
                    foreach (var s in Metro.STN) if (s.x > -260 && s.x < 260 && s.z < -280 && s.z > -900) Log($"istasyon {s.name} {s.x:0},{s.z:0}");
                    int n = 0; for (int I = -40; I <= 40; I++) for (int J = -40; J <= 40; J++) foreach (int sg in new[] { -1, 1 }) { if (Traffic.BusLane(true, I, J, sg)) n++; if (Traffic.BusLane(false, I, J, sg)) n++; }
                    Log($"otobüs şeridi parçası: {n}");
                }, 2);
                // ilk hattın düz bir parçası
                Do(() =>
                {
                    var R = Traffic.BLINES.First(l => l.ok); int m = R.pts.Length / 2;
                    for (int k = 0; k < m; k++)
                    {
                        float ax = R.pts[k * 2], az = R.pts[k * 2 + 1], bx = R.pts[(k + 1) % m * 2], bz = R.pts[(k + 1) % m * 2 + 1];
                        if (CityMath.Hypot(bx - ax, bz - az) > 50) { float mx = (ax + bx) / 2, mz = (az + bz) / 2; Teleport(mx, mz, 0, .3f, 8); FreeCam(mx + (bz - az) * .25f, 14, mz - (bx - ax) * .25f, mx, 0, mz); Log($"şerit karesi {R.no} {mx:0},{mz:0}"); break; }
                    }
                }, 3);
                Shot("buslane_kus", 1);
                Do(() => { var R = Traffic.BLINES.First(l => l.ok); int m = R.pts.Length / 2;
                    for (int k = 0; k < m; k++) { float ax = R.pts[k * 2], az = R.pts[k * 2 + 1], bx = R.pts[(k + 1) % m * 2], bz = R.pts[(k + 1) % m * 2 + 1], l = CityMath.Hypot(bx - ax, bz - az);
                        if (l > 50) { float ex = (bx - ax) / l, ez = (bz - az) / l; FreeCam(ax + ex * 2, 1.8f, az + ez * 2, ax + ex * 14, 0, az + ez * 14); break; } } }, 1);
                Shot("buslane_surucu", 1);
                Do(() => FreeCam(0, 160, -150, 32, 0, -520), 1);
                Shot("bloomsbury", 2);
                return;
            }
            if (scen == "stadyurur")
            {
                // gerçek yürüme: dışarıdan tünele, sahaya, tribüne; tünelden yana (yüksek sıralara) geçilemesin
                foreach (var (k, bi, bj, bowl) in new[] { ("stamford", -16, 10, false), ("wembley", -21, -16, true) })
                {
                    float cx = bi * City.B + City.B / 2, cz = bj * City.B + City.B / 2; string K = k;
                    // dikdörtgen: güney tüneli (z+); kase: doğu kapısı (x+)
                    Vector2 outP = bowl ? new Vector2(cx + 25, cz + .7f) : new Vector2(cx + .7f, cz + 24), inP = bowl ? new Vector2(cx + 16, cz) : new Vector2(cx, cz + 15),
                        side = bowl ? new Vector2(cx + 16, cz + 4) : new Vector2(cx + 4, cz + 15), stand = new Vector2(cx + 4, cz - 13.5f);   // x=0 kasede kuzey tüneline denk gelir
                    Do(() => { Teleport(outP.x, outP.y, 0, .35f, 7); ap = ap ?? Pl.gameObject.AddComponent<Autopilot>(); ap.reach = .5f; }, 2);
                    Do(() => ap.pts.Enqueue(() => inP));
                    Until(K + " tünele", () => ap.Done, 12);
                    Do(() => Log($"{K}: tünelde ({Pl.x - cx:0.0},{Pl.z - cz:0.0}) y {Pl.y:0.00}"));
                    Do(() => { FreeCam(Pl.x + 3, Pl.y + 2.5f, Pl.z + (bowl ? 0 : 4), Pl.x - (bowl ? 6 : 0), Pl.y + 1, Pl.z - (bowl ? 0 : 6)); }, .5f); Shot(K + "_tunel");
                    Do(() => { Rig.enabled = true; ap.pts.Enqueue(() => side); }, 4);
                    Do(() => { ap.pts.Clear(); Log($"{K}: tünelden yana deneme → ({Pl.x - cx:0.0},{Pl.z - cz:0.0}) y {Pl.y:0.00} (hedef {side.x - cx:0},{side.y - cz:0}; ulaşmamalı)"); });
                    Do(() => ap.pts.Enqueue(() => new Vector2(cx, cz)));
                    Until(K + " sahaya", () => ap.Done, 15);
                    Do(() => Log($"{K}: sahada ({Pl.x - cx:0.0},{Pl.z - cz:0.0}) y {Pl.y:0.00}"));
                    Do(() => ap.pts.Enqueue(() => stand));
                    Until(K + " tribüne", () => ap.Done, 15);
                    Do(() => Log($"{K}: tribünde ({Pl.x - cx:0.0},{Pl.z - cz:0.0}) y {Pl.y:0.00}{(Pl.y > 1 ? "" : " SORUN: sıralara çıkılmadı")}"), .5f);
                    Shot(K + "_tribun", .3f);
                }
                return;
            }
            if (scen == "stadyum")
            {
                // içine girilebilir stadyumlar (ChunkManager.StadiumBuild.cs); -stad anahtar1,anahtar2 ile süzülür
                var list = new List<(string k, int i, int j, bool bowl)> {
                    ("stamford", -16, 10, false), ("craven", -21, 13, false), ("loftus", -22, -6, false), ("den", 9, 15, false),
                    ("selhurst", 0, 32, false), ("brentford", -27, 5, false), ("emirates", 3, -15, true), ("olympic", 18, -10, true),
                    ("spurs", 6, -16, true), ("wembley", -21, -16, true) };
                foreach (var key in new[] { "xvalley", "xbrisbane" }) { var E = Array.Find(ChunkManager.EXTRAS, q => q.key == key); list.Add((key, E.i, E.j, false)); }
                var ar = Environment.GetCommandLineArgs(); int si = Array.IndexOf(ar, "-stad");
                foreach (var st in list)
                {
                    if (si >= 0 && si + 1 < ar.Length && !ar[si + 1].Split(',').Contains(st.k)) continue;
                    var S = st; float cx = S.i * City.B + City.B / 2, cz = S.j * City.B + City.B / 2;
                    // tribün içi nokta: kuzey tribününün 3. sırası (kase: kuzey yönünde aynı derinlik)
                    float sx = cx + 4, sz = S.bowl ? cz - (13 + 2.2f) * .86f : cz - 11 - 2.2f;
                    Do(() => { Teleport(cx + 2, cz + 1, 0, .3f, 8); }, 2.5f);
                    Do(() =>
                    {
                        bool ok = ChunkManager.StadiumFloor(cx + 2, cz + 1, 0, out float g1);
                        ChunkManager.StadiumFloor(sx, sz, 5, out float g2);
                        Log($"{S.k}: saha zemini {(ok ? g1.ToString("0.00") : "YOK")}, oyuncu y {Pl.y:0.00}; tribün ({sx - cx:0},{sz - cz:0}) zemini {g2:0.00}");
                        Pl.x = sx; Pl.z = sz; Pl.y = g2;
                    }, 1.5f);
                    Do(() => Log($"{S.k}: tribünde oyuncu y {Pl.y:0.00}"), .1f);
                    Do(() => FreeCam(cx - 60, 42, cz - 58, cx, 4, cz), 1.2f); Shot(S.k + "_kus");
                    Do(() => FreeCam(cx - 3, 7, cz - (S.bowl ? 15 : 16), cx + 8, 3, cz + 6), 1); Shot(S.k + "_ic");
                    Do(() => FreeCam(cx + 1, 1.7f, cz + 1, cx - 14, 6, cz - 10), 1); Shot(S.k + "_saha");
                    Do(() => FreeCam(cx, 1.7f, cz + (S.bowl ? 21 * .86f + 6 : 26), cx, 2, cz), 1); Shot(S.k + "_giris");
                }
                return;
            }
            if (scen == "semtler")
            {   // yalnız banliyö semtlerinin kuş bakışı görüntüleri (banliyo senaryosunun kısa hali)
                foreach (var (n, bx, bz) in new[] { ("croydon", 2.5f, 35f), ("fulham_craven", -20f, 12.5f), ("fulham_stamford", -16f, 9.5f), ("putney", -21f, 17.5f), ("wimbledon", -20.5f, 26f), ("clapham", -11.5f, 23.5f), ("brixton", -5f, 24f), ("streatham", -6f, 28f) })
                {
                    if (Environment.GetCommandLineArgs() is var ar && Array.IndexOf(ar, "-semt") is int si && si >= 0 && si + 1 < ar.Length && !ar[si + 1].Split(',').Contains(n)) continue;
                    float cx = bx * City.B + City.B / 2, cz = bz * City.B + City.B / 2;
                    Do(() => Teleport(cx, cz, 0, .3f, 8), 3);
                    Do(() => FreeCam(cx - 110, 70, cz - 110, cx, 0, cz), 1.5f); Shot(n + "_kus");
                    Do(() => FreeCam(cx + 90, 45, cz + 80, cx, 0, cz), 1); Shot(n + "_kus2");
                }
                return;
            }
            if (scen == "banliyo")
            {
                // banliyö ikiz evleri (ChunkManager.Suburb.cs) ve Selhurst Park yanındaki Sainsbury's
                Do(() =>
                {
                    int semi = 0, ave = 0, tower = 0, other = 0;
                    for (int i = City.XI0; i < City.XI1; i++) for (int j = 27; j < City.ZJ1; j++)
                        {
                            var f = City.GetBlockInfo(i, j);
                            if (f.kind == City.BlockKind.Normal && f.shop == null && !f.park) { if (f.d <= .62f) semi++; else tower++; }
                            else if (f.kind == City.BlockKind.Ave || f.kind == City.BlockKind.Rb) ave++; else other++;
                        }
                    Log($"banliyö blokları: ikiz ev {semi}, yoğun (kule) {tower}, cadde/göbek {ave}, diğer {other}");
                    var E = System.Array.Find(ChunkManager.EXTRAS, q => q.key == "xsainsburys");
                    Log($"Sainsbury's: blok {E.i},{E.j} LM={(City.LM.TryGetValue((E.i, E.j), out var v) ? v : "-")}");
                }, .1f);
                {
                    var E = System.Array.Find(ChunkManager.EXTRAS, q => q.key == "xsainsburys"); float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2;
                    Do(() => Teleport(cx, cz - 40, 0, .3f, 8), 3);
                    Do(() => FreeCam(cx - 40, 30, cz - 60, cx, 4, cz + 20), 1.5f); Shot("sainsburys_1");
                    Do(() => FreeCam(cx + 6, 5, cz - 34, cx, 5, cz), 1); Shot("sainsburys_2");
                }
                // Croydon merkezi (No. 1 Croydon 2,35) ve Fulham (Craven Cottage -21,13 · Stamford Bridge -16,10)
                foreach (var (n, bx, bz) in new[] { ("croydon", 2.5f, 35f), ("fulham_craven", -20f, 12.5f), ("fulham_stamford", -16f, 9.5f), ("putney", -21f, 17.5f), ("wimbledon", -20.5f, 26f), ("clapham", -11.5f, 23.5f), ("brixton", -5f, 24f), ("streatham", -6f, 28f) })
                {
                    float cx = bx * City.B + City.B / 2, cz = bz * City.B + City.B / 2;
                    Do(() => Teleport(cx, cz, 0, .3f, 8), 3);
                    Do(() => FreeCam(cx - 110, 70, cz - 110, cx, 0, cz), 1.5f); Shot(n + "_kus");
                    Do(() => FreeCam(cx + 90, 45, cz + 80, cx, 0, cz), 1); Shot(n + "_kus2");
                }
                // ikiz ev bulunan ilk bloklar (Thornton Heath / Norbury çevresi)
                int found = 0; bool gotN = false, gotA = false;
                for (int j = 33; j >= 28 && found < 2; j--)
                    for (int i = -4; i <= 4 && found < 2; i++)
                    {
                        var f = City.GetBlockInfo(i, j);
                        if (f.d > .62f || f.shop != null || f.park || f.shore) continue;
                        if (f.kind == City.BlockKind.Normal && !gotN) gotN = true;
                        else if (f.kind == City.BlockKind.Ave && !gotA) gotA = true;
                        else continue;
                        found++; float cx = i * City.B + City.B / 2, cz = j * City.B + City.B / 2; string n = "semi" + found;
                        int bi = i, bj = j;
                        Do(() => { Teleport(cx, cz - 36, 0, .3f, 8); Log($"{n}: blok {bi},{bj} {City.GetBlockInfo(bi, bj).kind}"); }, 3);
                        Do(() => FreeCam(cx - 50, 34, cz - 50, cx, 2, cz), 1.5f); Shot(n + "_kus");
                        Do(() => FreeCam(cx - 12, 2.2f, cz - 32.5f, cx + 10, 4, cz - 20), 1); Shot(n + "_sokak1");
                        Do(() => FreeCam(cx + 14, 2.2f, cz + 32.5f, cx - 8, 4, cz + 20), 1); Shot(n + "_sokak2");
                        Do(() => FreeCam(cx - 34, 2.2f, cz + 10, cx - 18, 4, cz - 6), 1); Shot(n + "_yan");
                    }
                return;
            }
            if (scen == "ek2")
            {
                // ikinci tur simge yapılar (ChunkManager.Extra2.cs): gündüz, önden (LandmarkFront) ve tepeden
                foreach (var e in ChunkManager.EXTRAS)
                {
                    if (e.alt == null || e.alt.Length > 0) continue;
                    var E = e; float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2, k = E.key == "xbarbican" ? 1.6f : 1; var (fx, fz) = ChunkManager.LandmarkFront(E.i, E.j);
                    void Cam(float u, float h, float v, float th) => FreeCam(cx + u * fz + v * fx, h, cz - u * fx + v * fz, cx, th, cz);
                    Do(() =>
                    {
                        Clock.tod = 11f / 24; Teleport(cx + 30 * fx, cz + 30 * fz, 0, .3f, 8); Cam(6, 9, 38, 8 * k * k);
                        int pier = 0; foreach (var l in Metro.PIERS.Values) foreach (var p in l) if (Mathf.Abs(p.x - cx) < 23 && Mathf.Abs(p.y - cz) < 23) pier++;
                        Log($"{E.name}: blok {City.GetBlockInfo(E.i, E.j).lm}, cephe {(fx, fz)}, viyadük ayağı {pier}");
                    }, 1);
                    Shot("ek_" + E.key, .3f);
                    Do(() => Cam(24, 62 * k, 44 * k, 3), .3f);
                    Shot("ek_" + E.key + "_ust", .3f);
                }
                return;
            }
            if (scen == "agaccarp")
            {
                // her ağacın gövdesinde çarpışma var mı: gövdeler çizilen mesh'ten bulunur (UV.x = 2,5 taban köşeleri; Geo.Tree/StreetTree), kurulum kodundan bağımsız.
                // Bütün şehir taranır; simge yapı bloklarındaki ağaçlara ayrıca yürünür ve arabayla çarpılır.
                var BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var foot = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateFoot", BF));
                var drive = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateCar", BF));
                var seen = new HashSet<(int, int)>(); int miss = 0, lmN = 0, walks = 0, walkBad = 0, walkOther = 0, drives = 0, driveBad = 0; const float DT = 1 / 60f;
                bool InCol(float x, float z, float m) { foreach (var c in ChunkManager.I.NearCols(x, z)) if (c.Contains(x, z, m)) return true; return false; }
                List<Vector2> Trunks(MeshFilter mf)
                {
                    var res = new List<Vector2>(); var vs = mf.sharedMesh.vertices; var uv = new List<Vector2>(); mf.sharedMesh.GetUVs(0, uv); Vector2 sum = default; int n = 0;
                    for (int k = 0; k < vs.Length; k++)
                    {
                        if (Mathf.Abs(uv[k].x - 2.5f) > .002f) continue;
                        var w = mf.transform.TransformPoint(vs[k]); var p = new Vector2(w.x, -w.z);
                        sum += p; if (++n == 24) { res.Add(sum / n); n = 0; sum = default; }   // 8 kenar × 3 taban köşesi
                    }
                    if (n > 0) Log($"AGAC UYARI: yarım gövde ({n} köşe)"); return res;
                }
                for (int I = City.XI0 + 2; I < City.XI1 + 4; I += 6) for (int J = City.ZJ0 + 2; J < City.ZJ1 + 4; J += 6)
                {
                    float tx = (I + .5f) * City.B, tz = (J + .5f) * City.B;
                    Do(() =>
                    {
                        Pl.x = tx; Pl.z = tz; Pl.y = Net.GY(tx, tz); ChunkManager.I.UpdateChunks(tx, tz, 200); var lm = new List<Vector2>();
                        void One(Vector2 p)
                        {
                            int bi = Mathf.FloorToInt(p.x / City.B), bj = Mathf.FloorToInt(p.y / City.B);
                            if (!ChunkManager.I.Chunks.Any(c => c.i == bi && c.j == bj) || !seen.Add((Mathf.RoundToInt(p.x * 4), Mathf.RoundToInt(p.y * 4)))) return;
                            if (!InCol(p.x, p.y, 0)) { miss++; if (miss <= 40) Log($"AGAC çarpışmasız ({p.x:0.0},{p.y:0.0}) blok ({bi},{bj})"); }
                            if (City.LM.ContainsKey((bi, bj))) lm.Add(p);
                        }
                        foreach (var ch in ChunkManager.I.Chunks) foreach (var q in ch.ins.List()) if (q.name.StartsWith("agac park") || q.name.StartsWith("agac kaldirim")) One(new Vector2(q.x, q.z));   // bloklardaki ağaçlar: ortak model
                        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)) if (mf.name == "yakin" && mf.sharedMesh) foreach (var p in Trunks(mf)) One(p);   // simge yapı ağaçları: mesh
                        if (lm.Count == 0) return;
                        lmN += lm.Count; Pl.enabled = false; GameInput.ForceMove = new Vector2(0, 1); GameInput.ForceSprint = true;
                        foreach (var p in lm) for (int d = 0; d < 4; d++)
                        {
                            float a = d * Mathf.PI / 2 + .3f, sx = p.x + Mathf.Cos(a) * 3, sz = p.y + Mathf.Sin(a) * 3, mn = 99; if (InCol(sx, sz, .45f)) continue; walks++;
                            Pl.x = sx; Pl.z = sz; Pl.y = Net.GY(sx, sz); for (int f = 0; f < 50; f++) { Rig.yaw = Mathf.Atan2(-(p.x - Pl.x), -(p.y - Pl.z)); foot(DT); mn = Mathf.Min(mn, CityMath.Hypot(Pl.x - p.x, Pl.z - p.y)); }
                            if (mn > 2.4f) walkOther++;   // ağaca varmadan başka bir engel
                            else if (mn < .6f) { walkBad++; if (walkBad < 15) Log($"AGAC yürüme sorunu ({p.x:0.0},{p.y:0.0}) yön {d}, en yakın {mn:F2} m"); }
                        }
                        GameInput.ForceSprint = false; var car = Cars.Add(Car.Make()); Pl.EnterCar(car); Pl.enabled = false;
                        foreach (var p in lm) for (int d = 0; d < 4; d++)
                        {
                            float a = d * Mathf.PI / 2 + .3f, sx = p.x + Mathf.Cos(a) * 7, sz = p.y + Mathf.Sin(a) * 7, mn = 99; if (InCol(sx, sz, 3f)) continue; drives++;
                            car.x = sx; car.z = sz; car.h = Mathf.Atan2(p.x - sx, p.y - sz); car.v = 40; for (int f = 0; f < 40; f++) { drive(DT); mn = Mathf.Min(mn, CityMath.Hypot(car.x - p.x, car.z - p.y)); }
                            if (mn < 1) { driveBad++; if (driveBad < 15) Log($"AGAC sürüş sorunu ({p.x:0.0},{p.y:0.0}) yön {d}, en yakın {mn:F2} m"); }
                        }
                        GameInput.ForceMove = null; Pl.enabled = true; Pl.ExitCar(); Cars.all.Remove(car); Object.Destroy(car.g);
                    }, .05f);
                }
                Do(() => Log($"AGAC TOPLAM: {seen.Count} ağaç, çarpışmasız {miss}; simge bloklarında {lmN} ağaç, {walks} yürüme (sorun {walkBad}, yolu başka engelle kesilen {walkOther}), {drives} araba çarpması (sorun {driveBad})"));
                return;
            }
            if (scen == "merdiven")
            {
                // basamaklı girişler: aşağıdan yukarı ve geri yürüme (60 ve 20 kare/sn, yürüme ve koşu), görünen basamakla uyum, yandan çıkılamama, arabaya engel
                var BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var foot = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateFoot", BF));
                var drive = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateCar", BF)); int tot = 0;
                Vector2 V(float u, float v) => new Vector2(u, v);
                var list = new List<(string n, string key, float top, Vector2[] path, Vector2 side0, Vector2 side1)> {
                    ("iwm", "xiwm", 1.75f, new[] { V(0, 5), V(0, -4) }, V(10, -2), V(0, -2)), ("kenwood", "xkenwood", 1.15f, new[] { V(0, 3), V(0, -7.2f) }, V(8.5f, -6), V(0, -6)),
                    ("chiswick", "xchiswick", 4, new[] { V(0, 13), V(0, .3f) }, V(8, 7), V(0, 7)), ("chiswick_sag", "xchiswick", 4, new[] { V(13, 2), V(0, 1.5f) }, V(7, 6.5f), V(7, 0)),
                    ("chiswick_sol", "xchiswick", 4, new[] { V(-13, 2), V(0, 1.5f) }, V(-7, 6.5f), V(-7, 0)), ("ucl", "xuol_ucl", 2.6f, new[] { V(0, 6), V(0, -5.4f) }, V(10.5f, -3), V(0, -3)),
                    ("senate", "xuol_senate", .79f, new[] { V(0, 17), V(0, 12.5f) }, default, default), ("imperial", "ximperial", 1.15f, new[] { V(-10, 10), V(-10, 6.1f) }, default, default),
                    ("neasden", "neasden", 2.5f, new[] { V(1, 23), V(1, 10.6f) }, V(23, 0), V(0, 0)),
                    ("british", null, 1.5f, new[] { V(0, 26), V(0, 13) }, default, default) };
                foreach (var e in list)
                {
                    var E = e; var b = E.key == null ? (0, -6) : City.LM.First(k => k.Value == E.key).Key; float cx = (b.Item1 + .5f) * City.B, cz = (b.Item2 + .5f) * City.B;
                    var ca = Array.Find(ChunkManager.CAMPUS, c => c.key == E.key); var (fx, fz) = ca.key != null ? (ca.fx, ca.fz) : E.key == null || E.key == "ximperial" || E.key == "neasden" ? (0, 1) : ChunkManager.LandmarkFront(b.Item1, b.Item2);
                    Vector2 P(Vector2 p) => new Vector2(cx + p.x * fz + p.y * fx, cz - p.x * fx + p.y * fz);
                    Do(() => Teleport(P(E.path[0]).x, P(E.path[0]).y, 0, .35f, 8), .2f);
                    Do(() =>
                    {
                        var mcs = new List<MeshCollider>(); foreach (var mf in ChunkManager.I.GetComponentsInChildren<MeshFilter>())
                            if ((mf.name == "zemin+cati" || mf.name == "duvar") && mf.sharedMesh && (mf.GetComponent<Renderer>().bounds.center - Ct.W(cx, 0, cz)).magnitude < 70) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mcs.Add(mc); }
                        Physics.SyncTransforms(); Pl.enabled = false; GameInput.ForceMove = new Vector2(0, 1); var err = new List<string>(); float worst = 0; int onStep = 0, onPave = 0; bool baked = E.key == null || E.key == "neasden";
                        void Put(Vector2 p) { var w = P(p); Pl.x = w.x; Pl.z = w.y; Pl.y = Net.GY(w.x, w.y); }
                        bool Go(Vector2 p, float dt, bool vis)
                        {
                            var t = P(p); float lim = 8;
                            for (float s = 0; s < lim; s += dt)
                            {
                                if (CityMath.Hypot(Pl.x - t.x, Pl.z - t.y) < .4f) return true;
                                Rig.yaw = Mathf.Atan2(-(t.x - Pl.x), -(t.y - Pl.z)); float oy = Pl.y; foot(dt); if (Pl.y - oy > .51f) err.Add($"sıçrama {Pl.y - oy:F2}");
                                if (vis && Pl.y > .4f && Pl.ground) { onStep++; if (Sfx.I.State().EndsWith("adım kaldırım")) onPave++; }
                                if (vis && !baked)
                                {   // basamak kenarında ışın iki yana da düşebilir: ±3 cm'deki en yakın sonuç
                                    float bd = 9; foreach (var (a, c) in new[] { (0f, 0f), (.03f, 0f), (-.03f, 0f), (0f, .03f), (0f, -.03f) }) if (Physics.Raycast(Ct.W(Pl.x + a, Pl.y + 1.2f, Pl.z + c), Vector3.down, out var h, 6)) bd = Mathf.Min(bd, Mathf.Abs(h.point.y - Pl.y));
                                    if (bd > worst) { worst = bd; if (bd > .12f) err.Add($"fark {bd:F2} y={Pl.y:F2} ({(Pl.x - cx) * fz - (Pl.z - cz) * fx:F2},{(Pl.x - cx) * fx + (Pl.z - cz) * fz:F2})"); }
                                }
                            }
                            return false;
                        }
                        foreach (float dt in new[] { 1 / 60f, 1 / 20f }) foreach (bool run in new[] { false, true })
                        {
                            GameInput.ForceSprint = run; string tag = $"{1 / dt:F0}kare{(run ? " koşu" : "")}"; Put(E.path[0]);
                            if (!Go(E.path[1], dt, true)) err.Add($"{tag}: yukarı varamadı y={Pl.y:F2} kalan {CityMath.Hypot(Pl.x - P(E.path[1]).x, Pl.z - P(E.path[1]).y):F1}"); else { for (float s = 0; s < .3f; s += dt) foot(dt); }   // kapıya dayanana kadar
                            if (Mathf.Abs(Pl.y - E.top) > .03f) err.Add($"{tag}: tepe {Pl.y:F2}, beklenen {E.top}");
                            if (!Go(E.path[0], dt, false)) err.Add($"{tag}: aşağı inemedi"); for (int f = 0; f < 5; f++) foot(dt); if (Pl.y > .3f) err.Add($"{tag}: inişte y={Pl.y:F2}");
                            if (E.side0 != default) { Put(E.side0); float my = 0; var t = P(E.side1); for (float s = 0; s < 2; s += dt) { Rig.yaw = Mathf.Atan2(-(t.x - Pl.x), -(t.y - Pl.z)); foot(dt); my = Mathf.Max(my, Pl.y); } if (my > .5f) err.Add($"{tag}: yandan çıkıldı y={my:F2}"); }
                        }
                        if (onStep == 0 || onPave < onStep) err.Add($"basamakta taş sesi {onPave}/{onStep} kare");
                        GameInput.ForceSprint = false; foreach (var mc in mcs) Object.DestroyImmediate(mc);
                        var car = Cars.Add(Car.Make()); Pl.EnterCar(car); Pl.enabled = false; { var s = P(E.path[0]); var t = P(E.path[1]); car.x = s.x; car.z = s.y; car.h = Mathf.Atan2(t.x - s.x, t.y - s.y); car.v = 25; int inside = 0; for (int f = 0; f < 90; f++) { drive(1 / 60f); foreach (var c in ChunkManager.I.NearCols(car.x, car.z)) if (c.Contains(car.x, car.z, .3f)) { inside++; break; } } if (inside > 0) err.Add($"araba basamağa girdi {inside} kare"); }
                        GameInput.ForceMove = null; Pl.enabled = true; Pl.ExitCar(); Cars.all.Remove(car); Object.Destroy(car.g); tot += err.Count;
                        Log($"MERDIVEN {E.n}: tepe {E.top}, görünenle en büyük fark {(baked ? "ölçülmedi" : worst.ToString("F2"))}, taş sesi {onPave}/{onStep} kare, sorun {err.Count} {string.Join(" · ", err.Take(6))}");
                        var top = P(E.path[1]); Pl.x = top.x; Pl.z = top.y; Pl.y = E.top; Clock.tod = .3f; var o = P(E.path[0] + (E.path[0] - E.path[1]).normalized * 5 + V(3, 0));
                        FreeCam(o.x, E.top + 3.5f, o.y, top.x, E.top + .5f, top.y);
                    }, .8f);
                    Shot("merdiven_" + E.n); Do(() => Rig.enabled = true);
                }
                Do(() => Log($"MERDIVEN TOPLAM sorun: {tot}"));
                return;
            }
            if (scen == "muze")
            {
                // girilebilen müzeler: merdivenden kapıya yürü, gir, bütün eserlere ve çıkışa ulaşılabiliyor mu (ızgara taraması), rastgele yürüyüş, çık. -muze id1,id2 ile süzülür
                var BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; int tot = 0; var ar = Environment.GetCommandLineArgs(); int mi = Array.IndexOf(ar, "-muze");
                Action<float> foot = null; var enter = new Dictionary<string, float> { { "british", 13 }, { "nhm", 5 }, { "iwm", 9 }, { "horniman", 6 }, { "kenwood", 9 }, { "chiswick", 13 }, { "ucl", 10 } };
                foreach (var id in enter.Keys)
                {
                    if (mi >= 0 && !ar[mi + 1].Split(',').Contains(id)) continue; string K = id; ChunkManager.MusDoor d = null; ChunkManager.Museum M = null;
                    void Bad(string s) { tot++; Log($"MUZE {K} SORUN: {s}"); }
                    Do(() =>
                    {
                        d = ChunkManager.MusDoors.Find(q => q.id == K); if (d == null) { Bad("kapı yok"); return; } foot ??= (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateFoot", BF));
                        Clock.tod = .3f; var a = d.At; Teleport(a.x + d.fx * enter[K], a.y + d.fz * enter[K], Mathf.Atan2(d.fx, d.fz), .3f, 8);
                    }, .5f);
                    Do(() =>
                    {   // kapıya gerçek yürüyüş
                        if (d == null) return; var a = d.At; Pl.enabled = false; GameInput.ForceMove = new Vector2(0, 1); int f = 0; while (f++ < 400 && CityMath.Hypot(Pl.x - a.x, Pl.z - a.y) > .3f) { Rig.yaw = Mathf.Atan2(-(a.x - Pl.x), -(a.y - Pl.z)); foot(1 / 60f); }
                        GameInput.ForceMove = null; Pl.enabled = true; if (f >= 400) Bad($"kapıya yürünemedi, kalan {CityMath.Hypot(Pl.x - a.x, Pl.z - a.y):F1} m y {Pl.y:F2}"); if (Mathf.Abs(Pl.y - d.y) > .05f) Bad($"kapıda y {Pl.y:F2}, beklenen {d.y}");
                    }, .4f);
                    Shot("muze_" + K + "_0kapi", .2f);
                    Do(() => { var it = Pl.Interaction(); if (it.text == null || !it.text.Contains("içeri gir")) Bad("istem yok: " + it.text); else it.fn(); M = Pl.museum; if (Pl.ms != "mus" || M == null) Bad("girilemedi"); }, .8f);
                    Shot("muze_" + K + "_1giris", .2f);
                    Do(() =>
                    {
                        if (M == null) return; float Y = ChunkManager.MUS_Y; const float G = .125f; var seen = new Dictionary<(int, int, int), Vector3>(); var q = new Queue<Vector3>(); var l0 = M.L(Pl.x, Pl.z);
                        bool Free(float x, float z, float y) { var l = M.L(x, z); if (Mathf.Abs(l.x) > M.U - .45f || Mathf.Abs(l.y) > M.V - .45f) return false; foreach (var c in M.cols) if (c.Blocks(y - Y) && c.Contains(x, z, .45f)) { float a = x, b = z; if (c.PushOut(ref a, ref b, .449f)) return false; } return true; }
                        q.Enqueue(new Vector3(l0.x, Pl.y, l0.y)); seen[(Mathf.RoundToInt(l0.x / G), Mathf.RoundToInt(l0.y / G), 0)] = q.Peek(); float top = 0;
                        while (q.Count > 0) { var c = q.Dequeue(); foreach (var (a, b) in new[] { (G, 0f), (-G, 0f), (0f, G), (0f, -G) }) { float u = c.x + a, v = c.z + b; var p = M.P(u, v); if (!Free(p.x, p.y, c.y)) continue; float y = M.Floor(p.x, p.y, c.y); var k = (Mathf.RoundToInt(u / G), Mathf.RoundToInt(v / G), Mathf.RoundToInt((y - Y) * 4)); if (seen.ContainsKey(k)) continue; var n = new Vector3(u, y, v); seen[k] = n; top = Mathf.Max(top, y - Y); q.Enqueue(n); } }
                        var un = M.ex.Where(e => !seen.Values.Any(s => { var p = M.P(s.x, s.z); return M.Near(p.x, p.y) == e; })).Select(e => e.name).ToList(); if (un.Count > 0) Bad("ulaşılamayan eser: " + string.Join(", ", un));
                        foreach (var w in M.walk) foreach (var t in w.path) if (!Free(t.x, t.y, Y + .25f)) { var l = M.L(t.x, t.y); Bad($"gezen ziyaretçi noktası engelde ({l.x:0.0},{l.y:0.0})"); }
                        foreach (var w in M.walk) for (int k = 0; k < w.path.Length; k++) for (float s = 0; s < 1; s += .02f) { var t = Vector2.Lerp(w.path[k], w.path[(k + 1) % w.path.Length], s); if (M.cols.Any(c => c.Contains(t.x, t.y, .2f))) { var l = M.L(t.x, t.y); Bad($"ziyaretçi yolu engelden geçiyor ({l.x:0.0},{l.y:0.0})"); break; } }
                        // rastgele koşu: engele ve duvara girmesin
                        var sx = Pl.x; var sz = Pl.z; var sy = Pl.y; Pl.enabled = false; GameInput.ForceMove = new Vector2(0, 1); GameInput.ForceSprint = true; int bad = 0; float maxY = 0; UnityEngine.Random.InitState(7); var sw = System.Diagnostics.Stopwatch.StartNew(); const int N = 12000;
                        for (int f = 0; f < N; f++) { if (f % 90 == 0) Rig.yaw = UnityEngine.Random.value * 6.28f; foot(f % 3 == 0 ? .05f : 1 / 60f); float x = Pl.x, z = Pl.z, y = Pl.y; maxY = Mathf.Max(maxY, y - Y); var l = M.L(x, z); if (Mathf.Abs(l.x) > M.U - .4f || Mathf.Abs(l.y) > M.V - .4f || y < Y + .2f) bad++; else foreach (var c in M.cols) if (c.Blocks(y - Y) && c.Contains(x, z, .1f)) { bad++; if (bad < 4) Log($"MUZE {K} engel içinde ({l.x:0.0},{l.y:0.0}) y {y - Y:0.00}"); break; } }
                        if (bad > 0) Bad($"yürüyüşte {bad} kare engel içinde"); GameInput.ForceMove = null; GameInput.ForceSprint = false; Pl.enabled = true; Pl.x = sx; Pl.z = sz; Pl.y = sy;
                        Log($"MUZE {K}: {M.ex.Count} eser, ulaşılan hücre {seen.Count}, en yüksek zemin {top:0.00} (rastgelede {maxY:0.00}), rastgele yürüyüş {N} kare {sw.ElapsedMilliseconds} ms");
                        var o = M.P(-M.U * .55f, M.V * .8f); var t2 = M.P(M.U * .15f, -M.V * .4f); FreeCam(o.x, Y + Mathf.Min(6, M.H * .62f), o.y, t2.x, Y + 2.4f, t2.y);
                    }, .5f);
                    if (K == "nhm" || K == "iwm") Do(() =>
                    {   // galeriye gerçek yürüyüşle çık, in
                        if (M == null) return; float su = K == "nhm" ? 0 : 11, sx = Pl.x, sz = Pl.z, sy = Pl.y; Pl.enabled = false; Rig.enabled = true;
                        void Go(float v0, float v1, float want) { var a = M.P(su, v0); var b = M.P(su, v1); Pl.x = a.x; Pl.z = a.y; GameInput.ForceMove = new Vector2(0, 1); int f = 0; while (f++ < 500 && CityMath.Hypot(Pl.x - b.x, Pl.z - b.y) > .3f) { Rig.yaw = Mathf.Atan2(-(b.x - Pl.x), -(b.y - Pl.z)); foot(1 / 60f); } GameInput.ForceMove = null; if (f >= 500 || Mathf.Abs(Pl.y - ChunkManager.MUS_Y - want) > .05f) Bad($"merdiven {v0}->{v1}: y {Pl.y - ChunkManager.MUS_Y:F2}, beklenen {want}"); else Log($"MUZE {K} merdiven {v0}->{v1} tamam y {want}"); }
                        float hi = K == "nhm" ? -15 : -13, lo = K == "nhm" ? -6 : -4; Pl.y = ChunkManager.MUS_Y + .25f; Go(lo, hi, 3.25f); Go(hi, lo, .25f); Pl.x = sx; Pl.z = sz; Pl.y = sy; Pl.enabled = true;
                        Rig.enabled = false;
                    }, .2f);
                    Shot("muze_" + K + "_2genel", .2f);
                    Do(() => { if (M == null) return; var o = M.P(M.U * .6f, -M.V * .1f); var t2 = M.P(-M.U * .5f, -M.V * .7f); FreeCam(o.x, ChunkManager.MUS_Y + Mathf.Min(5, M.H * .55f), o.y, t2.x, ChunkManager.MUS_Y + 2.2f, t2.y); }, .3f);
                    Shot("muze_" + K + "_3arka", .2f);
                    Do(() => { if (M == null) return; Rig.enabled = true; var e = M.ex[0]; var l = M.L(e.at.x, e.at.y); var p = M.P(l.x, l.y + e.r - .3f); Pl.x = p.x; Pl.z = p.y; Rig.yaw = Mathf.Atan2(M.fx, M.fz) + .5f; }, .3f);
                    Do(() => { if (M == null) return; var it = Pl.Interaction(); if (it.text == null || !it.text.Contains("incele")) Bad("incele istemi yok: " + it.text); else { it.fn(); Log($"MUZE {K} istem: {it.text}"); } }, .4f);
                    Shot("muze_" + K + "_4incele", .2f);
                    Do(() =>
                    {
                        if (M == null) return; var p = M.P(0, M.V - 1.2f); Pl.x = p.x; Pl.z = p.y; Pl.y = ChunkManager.MUS_Y + .25f; var it = Pl.Interaction(); if (it.text == null || !it.text.Contains("dışarı çık")) { Bad("çıkış istemi yok: " + it.text); return; } it.fn();
                    }, .5f);
                    Do(() => { if (M == null) return; if (Pl.ms != "none" || Mathf.Abs(Pl.y - d.y) > .05f) Bad($"çıkışta ms {Pl.ms} y {Pl.y:F2}"); foreach (var c in ChunkManager.I.NearCols(Pl.x, Pl.z)) if (c.Blocks(Pl.y) && c.Contains(Pl.x, Pl.z, .2f)) { Bad("çıkışta engel içinde"); break; } if (M.go) Bad("iç mekân silinmedi"); });
                }
                Do(() => Log($"MUZE TOPLAM sorun: {tot}"));
                return;
            }
            if (scen == "ek2yol")
            {
                // ikinci tur simge yapılar: çarpışma/görünen geometri uyumu, yürüme ve sürüş. Oyunun UpdateFoot/UpdateCar kodu sabit 1/60 sn adımla çalıştırılır.
                var BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var foot = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateFoot", BF));
                var drive = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), Pl, typeof(PlayerController).GetMethod("UpdateCar", BF));
                const float DT = 1 / 60f; int totBad = 0;
                var tour = new Dictionary<string, Vector2[]> {   // yerel (u, v) güzergâhları: girilebilmesi gereken yerler
                    { "xhampton", new[] { new Vector2(0, 23.5f), new Vector2(0, -2.5f), new Vector2(8, -6) } }, { "xbbc", new[] { new Vector2(2, 23.5f), new Vector2(2, .3f) } },
                    { "xpeckham", new[] { new Vector2(4.7f, 23.5f), new Vector2(4.7f, -2.5f) } }, { "xeltham", new[] { new Vector2(0, 23.5f), new Vector2(0, 10) } },
                    { "xbarbican", new[] { new Vector2(11.2f, 23.5f), new Vector2(11.2f, -6) } }, { "xwalthamstow", new[] { new Vector2(21.5f, 23.5f), new Vector2(21.5f, -8), new Vector2(0, -8) } } };
                foreach (var e in ChunkManager.EXTRAS)
                {
                    if (e.alt == null || e.alt.Length > 0) continue;
                    var E = e; float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2; var (fx, fz) = ChunkManager.LandmarkFront(E.i, E.j);
                    Vector2 P(float u, float v) => new Vector2(cx + u * fz + v * fx, cz - u * fx + v * fz);
                    Vector2 L(float x, float z) => new Vector2((x - cx) * fz - (z - cz) * fx, (x - cx) * fx + (z - cz) * fz);
                    bool InCol(float x, float z, float m) { foreach (var c in ChunkManager.I.NearCols(x, z)) if (c.Contains(x, z, m)) return true; return false; }
                    Do(() => Teleport(P(0, 24).x, P(0, 24).y, 0, .35f, 8), .3f);
                    Do(() =>
                    {   // 1) ızgara: oyuncunun durabildiği noktada gövde hizasında geometri (içinden geçilen duvar) / boş yerde çarpışma (görünmez engel)
                        var mcs = new List<MeshCollider>();
                        foreach (var mf in ChunkManager.I.GetComponentsInChildren<MeshFilter>())
                            if ((mf.name == "zemin+cati" || mf.name == "duvar") && mf.sharedMesh && Mathf.Abs(mf.GetComponent<Renderer>().bounds.center.x - Ct.W(cx, 0, cz).x) < 20 && Mathf.Abs(mf.GetComponent<Renderer>().bounds.center.z - Ct.W(cx, 0, cz).z) < 20)
                            { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mcs.Add(mc); }
                        Physics.SyncTransforms(); var pass = new List<string>(); var ghost = new List<string>(); int n = 0;
                        for (float u = -21.75f; u < 22; u += .5f) for (float v = -21.75f; v < 22; v += .5f)
                        {
                            var p = P(u, v); n++;
                            if (!InCol(p.x, p.y, .45f)) { if (Physics.CheckCapsule(Ct.W(p.x, .95f, p.y), Ct.W(p.x, 1.6f, p.y), .2f)) pass.Add($"({u:0.#},{v:0.#})"); }
                            else if (InCol(p.x, p.y, -.4f) && Physics.Raycast(Ct.W(p.x, 200, p.y), Vector3.down, out var h, 300) && h.point.y < .45f) ghost.Add($"({u:0.#},{v:0.#})");
                        }
                        foreach (var mc in mcs) Object.DestroyImmediate(mc);
                        totBad += pass.Count; Log($"YOL {E.key} ızgara: mesh {mcs.Count}, {n} nokta, içinden geçilen {pass.Count} {string.Join(" ", pass.Take(14))} · görünmez engel {ghost.Count} {string.Join(" ", ghost.Take(14))}");
                    });
                    Do(() =>
                    {   // 2) yürüme: çevreden 48 yönde merkeze koşu, sonra güzergâh
                        Pl.enabled = false; int bad = 0, reach = 0; float maxStep = 0, maxY = 0; GameInput.ForceMove = new Vector2(0, 1); GameInput.ForceSprint = true;
                        void Go(Vector2 t) { Rig.yaw = Mathf.Atan2(-(t.x - Pl.x), -(t.y - Pl.z)); float ox = Pl.x, oz = Pl.z; foot(DT); maxStep = Mathf.Max(maxStep, CityMath.Hypot(Pl.x - ox, Pl.z - oz)); maxY = Mathf.Max(maxY, Pl.y); float px = Pl.x, py = Pl.y, pz = Pl.z; foreach (var c in ChunkManager.I.NearCols(px, pz)) if (c.Blocks(py) && c.Contains(px, pz, .2f)) { bad++; break; } }
                        for (int k = 0; k < 48; k++)
                        {
                            float q = (k % 12) * 4 - 22, r = 23.6f; var s = k < 12 ? P(q, r) : k < 24 ? P(r, q) : k < 36 ? P(q, -r) : P(-r, q);
                            if (InCol(s.x, s.y, .45f)) continue;
                            Pl.x = s.x; Pl.z = s.y; Pl.y = Net.GY(s.x, s.y); for (int f = 0; f < 240; f++) Go(new Vector2(cx, cz)); if (CityMath.Hypot(Pl.x - cx, Pl.z - cz) < 1) reach++;
                        }
                        string tr = "-";
                        if (tour.TryGetValue(E.key, out var T))
                        {
                            var s = P(T[0].x, T[0].y); Pl.x = s.x; Pl.z = s.y; Pl.y = Net.GY(s.x, s.y); tr = "tamam"; GameInput.ForceSprint = false;
                            for (int k = 1; k < T.Length; k++) { var t = P(T[k].x, T[k].y); int f = 0; while (f++ < 600 && CityMath.Hypot(Pl.x - t.x, Pl.z - t.y) > .3f) Go(t); if (f >= 600) { var l = L(Pl.x, Pl.z); tr = $"TAKILDI nokta {k}, ({l.x:0.0},{l.y:0.0})"; totBad++; break; } }
                        }
                        // kaldırımda tam tur (köşeler), takılırsa yeri
                        string lap = "tamam"; { var s = P(23.6f, 23.6f); Pl.x = s.x; Pl.z = s.y; }
                        foreach (var (u, v) in new[] { (-23.6f, 23.6f), (-23.6f, -23.6f), (23.6f, -23.6f), (23.6f, 23.6f) }) { var t = P(u, v); int f = 0; while (f++ < 900 && CityMath.Hypot(Pl.x - t.x, Pl.z - t.y) > .6f) Go(t); if (f >= 900) { var l = L(Pl.x, Pl.z); lap = $"takıldı ({l.x:0.0},{l.y:0.0})"; break; } }
                        GameInput.ForceMove = null; GameInput.ForceSprint = false; Pl.enabled = true; totBad += bad;
                        Log($"YOL {E.key} yürüme: bina içinde {bad} kare, en büyük adım {maxStep:F2} m, en yüksek zemin {maxY:F2}, merkeze varan {reach}/48, güzergâh {tr}, kaldırım turu {lap}");
                    });
                    Do(() =>
                    {   // 3) sürüş: dört yandan üç hızla yapıya çarpma, sonra geri vites
                        var car = Cars.Add(Car.Make()); Pl.EnterCar(car); Pl.enabled = false; int runs = 0, bad = 0, stuck = 0, through = 0; string where = "";
                        for (int side = 0; side < 4; side++) foreach (float v0 in new[] { 12f, 28f, 45f }) for (float q = -18; q <= 18; q += 4.5f)
                        {
                            var s = side == 0 ? P(q, 30) : side == 1 ? P(30, q) : side == 2 ? P(q, -30) : P(-30, q); var d = side == 0 ? P(q, 0) : side == 1 ? P(0, q) : side == 2 ? P(q, 0) : P(0, q);
                            if (InCol(s.x, s.y, 1.3f)) continue; runs++;
                            car.x = s.x; car.z = s.y; car.h = Mathf.Atan2(d.x - s.x, d.y - s.y); car.v = v0; GameInput.ForceMove = new Vector2(0, 1); bool inside = false;
                            for (int f = 0; f < 150; f++) { drive(DT); if (InCol(car.x, car.z, .3f)) { bad++; inside = true; } }
                            if (inside && where.Length < 120) { var l = L(car.x, car.z); where += $" yan{side} q{q} v{v0}→({l.x:0.0},{l.y:0.0})"; }
                            var o = new Vector2(car.x, car.z); car.v = 0; GameInput.ForceMove = new Vector2(0, -1); for (int f = 0; f < 120; f++) drive(DT);
                            if (CityMath.Hypot(car.x - o.x, car.z - o.y) < .5f) { GameInput.ForceMove = new Vector2(0, 1); for (int f = 0; f < 120; f++) drive(DT); if (CityMath.Hypot(car.x - o.x, car.z - o.y) < .5f) { stuck++; var l = L(car.x, car.z); where += $" SIKIŞTI yan{side} q{q}→({l.x:0.0},{l.y:0.0})"; } }
                        }
                        GameInput.ForceMove = null; Pl.enabled = true; Pl.ExitCar(); Cars.all.Remove(car); Object.Destroy(car.g); totBad += bad + stuck;
                        Log($"YOL {E.key} sürüş: {runs} çarpma denemesi, bina içinde {bad} kare, sıkışan {stuck}{where}");
                    });
                }
                Do(() => Log($"YOL TOPLAM sorun: {totBad}"));
                return;
            }
            if (scen == "ek2perf")
            {
                // simge yapıların önünde duruş ve önünden gerçek zamanlı sürüş: kare süresi, çizim, üçgen; blok kurulum süresi
                var rc = new List<(string n, Unity.Profiling.ProfilerRecorder r)>(); Car car = null; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                void Go() { void R(Unity.Profiling.ProfilerCategory c, string n) => rc.Add((n, Unity.Profiling.ProfilerRecorder.StartNew(c, n, 2000)));
                    R(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop"); R(Unity.Profiling.ProfilerCategory.Render, "Camera.Render"); R(Unity.Profiling.ProfilerCategory.Render, "Batches Count"); R(Unity.Profiling.ProfilerCategory.Render, "Triangles Count"); }
                void End(string tag) { var sb = new System.Text.StringBuilder($"PF {tag}");
                    foreach (var (n, r) in rc) { var a = new List<double>(); for (int i = 0; i < r.Count; i++) a.Add(r.GetSample(i).Value); a.Sort(); if (a.Count == 0) a.Add(0); bool t = !n.EndsWith("Count"); double k = t ? 1e6 : 1; sb.Append($" | {n.Replace(" Count", "")} {(a[a.Count / 2] / k).ToString(t ? "F2" : "F0")}"); if (n == "PlayerLoop") sb.Append($" p99 {a[(int)((a.Count - 1) * .99)] / k:F1} max {a[a.Count - 1] / k:F1} n {a.Count}"); r.Dispose(); }
                    rc.Clear(); Log(sb.ToString()); }
                foreach (var e in ChunkManager.EXTRAS)
                {
                    if (e.alt == null || e.alt.Length > 0) continue;
                    var E = e; float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2; var (fx, fz) = ChunkManager.LandmarkFront(E.i, E.j);
                    Do(() => { Clock.tod = 11f / 24; Teleport(cx + 34 * fx, cz + 34 * fz, 0, .3f, 8); FreeCam(cx + 38 * fx, 9, cz + 38 * fz, cx, 8, cz); }, .8f);
                    Do(Go, 1.2f); Do(() => End(E.key + " duruş"));
                    Do(() => { var sw = System.Diagnostics.Stopwatch.StartNew(); double b = 1e9; string h = ""; for (int k = 0; k < 3; k++) { sw.Restart(); h = ChunkManager.I.RebuildHash(E.i, E.j); b = Math.Min(b, sw.Elapsed.TotalMilliseconds); } Log($"PF {E.key} blok | kurulum+özet {b:F1} ms | {h}"); });
                    Do(() => { Rig.enabled = true; car = Cars.Add(Car.Make()); Pl.EnterCar(car); car.x = cx + 30.25f * fx - 60 * fz; car.z = cz + 30.25f * fz + 60 * fx; car.h = Mathf.Atan2(fz, -fx); car.v = 20; Rig.yaw = car.h + Mathf.PI; GameInput.ForceMove = new Vector2(0, 1); Go(); }, 2.4f);
                    Do(() => { GameInput.ForceMove = null; End($"{E.key} sürüş | yol {Mathf.Abs((car.x - cx) * fz - (car.z - cz) * fx + 60):F0} m, hız {car.v * 3.6f:F0}"); Pl.ExitCar(); Cars.all.Remove(car); Object.Destroy(car.g); });
                }
                return;
            }
            if (scen == "ek")
            {
                foreach (var e in ChunkManager.EXTRAS)
                {
                    var E = e; float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2;
                    Do(() =>
                    {
                        Teleport(cx - 40, cz - 40, 0, .3f, 8); FreeCam(cx - 45, 22, cz - 50, cx, 8, cz);
                        var inf = City.GetBlockInfo(E.i, E.j);
                        int pier = 0; foreach (var l in Metro.PIERS.Values) foreach (var p in l) if (Mathf.Abs(p.x - cx) < 23 && Mathf.Abs(p.y - cz) < 23) pier++;
                        Log($"{E.name}: blok {inf.kind} {inf.lm}, çevre çarpışma {ChunkManager.I.NearCols(cx, cz).Count}, viyadük ayağı {pier}");
                    }, 1);
                    Shot("ek_" + E.key);
                }
                return;
            }
            if (scen == "metro")
            {
                var M = Metro.I; float[] s0 = null;
                Do(() =>
                {
                    s0 = new float[M.trains.Count]; for (int k = 0; k < s0.Length; k++) s0[k] = M.trains[k].s;
                    int over = 0; foreach (var t in M.trains) if (Metro.LINES[t.li].over) over++;
                    Log($"trenler: {M.trains.Count} (yer üstü {over}), SIDEW {Metro.SIDEW.Count}, OVA {Metro.OVA.Count}, ayak hücresi {Metro.PIERS.Count}");
                }, 8f);
                Do(() =>
                {
                    int moved = 0, dw = 0; float far = 0;
                    for (int k = 0; k < s0.Length; k++) { var t = M.trains[k]; float d = Mathf.Abs(t.s - s0[k]); if (d > .5f) moved++; if (t.dwell) dw++; far = Mathf.Max(far, d); }
                    Log($"8 sn sonra: {moved}/{s0.Length} tren yol aldı, {dw} istasyonda bekliyor, en çok {far:F0} m");
                });
                // 1) istasyon binası (bld) girişi
                Metro.Acc B = null; foreach (var A in Metro.ACC) if (A.bld) { B = A; break; }
                Do(() =>
                {
                    Teleport(B.kx + B.sv.x * 14, B.kz + B.sv.z * 14, 0, .3f, 8);
                    FreeCam(B.kx + B.sv.x * 22 + 6, 9, B.kz + B.sv.z * 22 + 6, B.kx, 3, B.kz);
                    Log($"istasyon binası: {Metro.STN[B.st].name} ({B.kx:F0},{B.kz:F0}), kesik var: {Metro.CutsAt(Mathf.FloorToInt(B.kx / City.B), Mathf.FloorToInt(B.kz / City.B)) != null}");
                }, 2f);
                Shot("metro0_bina");
                // 2) kaldırımdaki merdiven ağzı (zemin deliği)
                var S = Metro.SIDEW[0];
                Do(() =>
                {
                    Teleport(S.kx + S.sv.x * 5, S.kz + S.sv.z * 5, 0, .3f, 8);
                    var D = Metro.STN[S.st].dir;
                    FreeCam(S.kx + D.x * 7 + S.sv.x * 3, 6, S.kz + D.z * 7 + S.sv.z * 3, S.kx, -1, S.kz);
                    Log($"merdiven: {Metro.STN[S.st].name} {S.lbl} ({S.kx:F0},{S.kz:F0})");
                }, 2f);
                Shot("metro1_merdiven");
                // 3) yer üstü tren (viyadük / Overground)
                Metro.Train T = null;
                Do(() =>
                { foreach (var t in M.trains) if (Metro.LINES[t.li].over && !Metro.LINES[t.li].ground) { T = t; break; }
                    if (T == null) foreach (var t in M.trains) if (Metro.LINES[t.li].over) { T = t; break; }
                    var p = T.cars[1].position; Teleport(p.x + 12, -p.z + 12, 0, .3f, 8);
                }, 2f);
                Do(() =>
                {
                    var p = T.cars[1].position; float x = p.x, z = -p.z, y = p.y;
                    FreeCam(x + 22, y + 9, z + 18, x, y, z);
                    Log($"yer üstü tren: {Metro.LINES[T.li].name} y={y:F1} ({x:F0},{z:F0}) hız {T.v:F1} m/sn");
                }, .05f);
                Shot("metro2_tren", .1f);
                // 4) yer altı: dosyayı yükle, peron
                Do(() =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew(); Landmarks.I.LoadUnderground(); Log($"yer altı yüklendi {sw.ElapsedMilliseconds} ms");
                    Metro.Stn st = null; foreach (var q in Metro.STN) if (!Metro.LINES[q.line].over) { st = q; break; }
                    Camera.main.cullingMask = ~0;
                    FreeCam(st.x + st.inw.x * 3, st.y + 3.2f, st.z + st.inw.z * 3, st.x + st.dir.x * 25, st.y + 1, st.z + st.dir.z * 25);
                    Log($"peron: {st.name} ({Metro.LINES[st.line].name}) y={st.y}");
                }, 2f);
                Shot("metro3_peron");
                return;
            }
            if (scen == "grafik")
            {
                // Unity'ye özel görüntü iyileştirmeleri: su, gök, cephe camları, asfalt, kaldırım
                Do(() => { Teleport(-192, 470, 0, .3f, 8); FreeCam(-192, 14, 470, -40, 0, 530); }, 2.5f); Shot("grafik0_thames");
                Do(() => FreeCam(-140, 5, 455, -40, -2, 470), 1); Shot("grafik1_su_yakin");
                Do(() => FreeCam(-192, 30, 470, 120, 0, 330), 1); Shot("grafik2_gunes_parlama");
                Do(() => { Rig.enabled = true; Teleport(8.5f, 32, 0, .12f, 6); }, 2); Shot("grafik3_sokak");
                Do(() => Teleport(-205, -170, 2.6f, .18f, 12), 2); Shot("grafik4_cadde");
                Do(() => Teleport(64, 806, 3.4f, .95f, 10), 2); Shot("grafik5_asfalt");
                Do(() => { Teleport(300, 300, 0, .3f, 8); FreeCam(250, 90, 250, 420, 30, 640); }, 2.5f); Shot("grafik6_panorama");
                return;
            }
            if (scen == "lbr")
            {
                // London Bridge istasyonunun nehir tarafı: yol parçaları ve düğümler + havadan görüntü
                Do(() =>
                {
                    Teleport(420, 640, 0, .3f, 8);
                    for (int i = 4; i <= 9; i++) for (int j = 8; j <= 11; j++)
                            Log($"düğüm ({i},{j}) ({i * City.B},{j * City.B}): H açık {!Net.HClosed(i, j)} (W {City.HW(i, j)} Rem {Net.HRem(i, j)} Out {Net.HOut(i, j)}) · V açık {!Net.VClosed(i, j)} (W {City.VW(i, j)} Rem {Net.VRem(i, j)} Br {City.VBr(i, j)}) · RivN {Net.RivN(i, j)} HWP {Net.HWP(i, j)} VWP {Net.VWP(i, j)} · blok {City.GetBlockInfo(i, j).kind} {City.GetBlockInfo(i, j).lm} kıyı {City.GetBlockInfo(i, j).shore}");
                    foreach (var s in Metro.STN) if (s.name.Contains("London Bridge")) Log($"istasyon {s.name} ({s.x},{s.z}) hat {Metro.LINES[s.line].name}");
                }, 3);
                Do(() => FreeCam(420, 150, 700, 420, 0, 590), 1.5f); Shot("lbr0_genel");
                Do(() => FreeCam(420, 70, 640, 420, 0, 600), 1); Shot("lbr1_yakin");
                Do(() => FreeCam(300, 3.5f, 600, 420, 2, 616), 1); Shot("lbr2_yer");
                Do(() => FreeCam(400, 12, 628, 460, 0, 612), 1); Shot("lbr3_bekleme");
                Do(() => { Teleport(262, 628, 0, .3f, 8); FreeCam(252, 6, 652, 280, 0, 606); }, 1.5f); Shot("lbr4_bati_uc");
                Do(() => { Teleport(690, 590, 0, .3f, 8); FreeCam(712, 7, 600, 682, 0, 572); }, 1.5f); Shot("lbr5_dogu_uc");
                Do(() => { Rig.enabled = true; Teleport(300, 610, 1.4f, .12f, 6); }, 1.5f); Shot("lbr6_oyuncu");
                Do(() => { int k = Net.AVE.FindIndex(a => a.name == "Tooley Street"); Log($"Tooley Street k={k} yaya={Net.PedK[k]} uzunluk {Net.AVE[k].len:F0} m · GY(420,616)={Net.GY(420, 616)} · trafik yaya caddesinde: {System.Linq.Enumerable.Count(Cars.all, c => c.av != null && Net.PedK[c.av.k])}"); });
                return;
            }
            if (scen == "kavsak")
            {
                // kavşak türleri: açık kol sayısı (D,B,G,K) + cadde/göbek/ray/yaya; her türden birkaç düğüm yukarıdan
                var picks = new List<(string tag, int i, int j)>(); var count = new Dictionary<string, int>();
                for (int i = -12; i <= 16; i++) for (int j = -12; j <= 16; j++)
                    {
                        bool e = !Net.HClosed(i, j), w = !Net.HClosed(i - 1, j), s = !Net.VClosed(i, j), n = !Net.VClosed(i, j - 1);
                        int arms = (e ? 1 : 0) + (w ? 1 : 0) + (s ? 1 : 0) + (n ? 1 : 0);
                        string tag = Net.AVN.ContainsKey((i, j)) ? "cadde" : Net.RBNODE.Contains((i, j)) || Net.RbAt(i, j) != null ? "gobek"
                            : Net.RailNode(i, j) ? "ray" : Net.PEDN.Contains((i, j)) ? "yaya" : Net.DeadNode(i, j) ? "olu" : "kol" + arms + (arms == 2 ? (e == w ? "_duz" : "_L") : "");
                        if (Net.AveIn(i, j) != null && tag.StartsWith("kol")) tag = "caddeblok_" + tag;
                        count[tag] = count.TryGetValue(tag, out var c) ? c + 1 : 1;
                        if (count[tag] <= 3 && City.InMap(i, j)) picks.Add((tag, i, j));
                    }
                Do(() => Log("kavşak türleri: " + string.Join(", ", System.Linq.Enumerable.Select(count, kv => kv.Key + "=" + kv.Value))));
                foreach (var p in picks)
                {
                    var q = p; float x = q.i * City.B, z = q.j * City.B;
                    Do(() => { Teleport(x + 20, z + 20, 0, .3f, 8); FreeCam(x, 42, z + 8, x, 0, z); Log($"kavşak {q.tag} ({q.i},{q.j})"); }, 1.5f);
                    Shot($"k_{q.tag}_{q.i}_{q.j}");
                }
                Do(() => Log($"şerit işaretleri: {ChunkManager.MarkN} blok, ortalama {ChunkManager.MarkTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Mathf.Max(1, ChunkManager.MarkN):F3} ms/blok"));
                return;
            }
            if (scen == "denetim")
            {
                // bütün şehirde ortak modellerin yerleşimi: iç içe geçme, dayanaksız (havada) durma, gömülme, şeritte/yaya çizgisinde kutusuz engel. Sonda en sık sorunların görüntüsü.
                var bad = new Dictionary<string, List<(Vector3 at, string w)>>(); int nI = 0, nB = 0, T = 7; string Nm(string s) => s.Split('#', '~')[0].TrimEnd("0123456789".ToCharArray()); var wall = new HashSet<string> { "menfez", "sayac", "hidrant", "klima", "baca", "canak", "aplik", "kamera", "emlak", "bayrak", "boru" };
                void Bad(string k, float x, float y, float z, string w) { if (!bad.TryGetValue(k, out var l)) bad[k] = l = new List<(Vector3, string)>(); l.Add((new Vector3(x, y, z), w)); }
                for (int ti = City.XI0 + 3; ti < City.XI1 + 3; ti += T) for (int tj = City.ZJ0 + 3; tj < City.ZJ1 + 3; tj += T)
                    {
                        int I = ti, J = tj; Do(() =>
                        {
                            Pl.x = (I + .5f) * City.B; Pl.z = (J + .5f) * City.B; ChunkManager.I.UpdateChunks(Pl.x, Pl.z, 200);
                            foreach (var ch in ChunkManager.I.Chunks)
                            {
                                if (Mathf.Abs(ch.i - I) > 3 || Mathf.Abs(ch.j - J) > 3 || !City.InMap(ch.i, ch.j)) continue; nB++; var own = new List<(Col c, string n, int id, float y)>(); var its = ch.ins.Audit().ToList(); int id = 0;
                                foreach (var (p, m, b) in its)
                                {
                                    id++; nI++; float s = m.GetColumn(0).magnitude; foreach (var c in p.cols)
                                    {   // modelin çarpışma kutusunun dünyadaki yeri
                                        var o = m.MultiplyPoint3x4(new Vector3(c.cx, 0, -c.cz)); var u = m.MultiplyVector(new Vector3(c.c, 0, c.s)).normalized; own.Add((new Col { cx = o.x, cz = -o.z, hw = c.hw * s, hd = c.hd * s, c = u.x, s = u.z, h = c.h * s, round = c.round, car = c.car, step = c.step }, Nm(p.name), id, o.y));
                                    }
                                }
                                var other = ch.cols.Where(c => !c.step && c.h > .4f && !own.Any(o => Mathf.Abs(o.c.cx - c.cx) + Mathf.Abs(o.c.cz - c.cz) < .3f && Mathf.Abs(o.c.hw - c.hw) + Mathf.Abs(o.c.hd - c.hd) < .02f)).ToList();
                                for (int a = 0; a < own.Count; a++)
                                {
                                    var A = own[a]; if (A.c.step) continue; for (int q = a + 1; q < own.Count; q++) { var Q = own[q]; if (Q.id != A.id && !Q.c.step && Col.ObbHit(A.c, Q.c, -.08f)) Bad("icice " + string.Join("+", new[] { A.n, Q.n }.OrderBy(t => t)), A.c.cx, 0, A.c.cz, Q.n); }
                                    foreach (var c in other) if (Col.ObbHit(A.c, c, -.08f)) Bad($"icice {A.n}+{(c.hw * c.hd > 2 ? "yapi" : "kutu")}", A.c.cx, 0, A.c.cz, FormattableString.Invariant($"kutu {c.hw * 2:F1}x{c.hd * 2:F1} h {c.h:F1}"));
                                }
                                foreach (var (p, m, b) in its)
                                {
                                    string n = Nm(p.name); var o = m.MultiplyPoint3x4(b.center); float x = o.x, z = -o.z, bx = m.m03, bz = -m.m23, lo = 1e9f, hi = -1e9f;
                                    for (int k = 0; k < 8; k++) { float y = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(k % 2 * 2 - 1, k / 2 % 2 * 2 - 1, k / 4 * 2 - 1))).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                                    float g = Net.GY(bx, bz), H = hi - lo; string w = FormattableString.Invariant($"alt {lo:F2} zemin {g:F2} boy {H:F2}");
                                    if (m.m13 - g > .9f || wall.Contains(n)) { if (!ch.cols.Any(c => c.h > m.m13 - 3 && c.Contains(bx, bz, .45f)) && !its.Any(t => t.p != p && t.b.size.y > 2.5f && Mathf.Abs(t.m.m03 - m.m03) + Mathf.Abs(t.m.m23 - m.m23) < .5f)) Bad("dayanaksiz " + n, bx, m.m13, bz, w); continue; }
                                    if (lo - g > .1f && !other.Any(c => c.Contains(bx, bz, 0))) Bad("havada " + n, bx, lo, bz, w); if (hi < g - .005f || lo < g - 1) Bad("gomulu " + n, bx, g, bz, w);
                                    if (n is "agac kaldirim" or "agac park") { float r = Mathf.Max(b.extents.x, b.extents.z) * m.GetColumn(0).magnitude; if (ch.solid.Count > 0 && other.Any(c => c.h > 5 && c.hw * c.hd > 4 && c.Contains(bx, bz, r * .45f))) Bad("tac duvarda " + n, bx, 3, bz, FormattableString.Invariant($"yaricap {r:F1}")); }
                                    if (p.cols.Count > 0) continue;
                                    if (H < .3f || n == "motosiklet" || n.StartsWith("bak ")) continue;
                                    foreach (var c in other) if (c.Contains(x, z, -.1f) && Mathf.Abs(c.cx - x) + Mathf.Abs(c.cz - z) > 1f) { Bad("icinde " + n, x, 0, z, FormattableString.Invariant($"kutu {c.hw * 2:F1}x{c.hd * 2:F1} h {c.h:F1}")); break; }
                                    if (other.Any(c => c.Contains(x, z, .2f))) continue; float fx = Mathf.Repeat(x + 32, 64) - 32, fz = Mathf.Repeat(z + 32, 64) - 32; int ri = Mathf.FloorToInt(x / 64), rj = Mathf.FloorToInt(z / 64);
                                    if ((Mathf.Abs(fz) < 5.2f && Mathf.Abs(fx) > 8 && !Net.HClosed(ri, Mathf.RoundToInt(z / 64))) || (Mathf.Abs(fx) < 5.2f && Mathf.Abs(fz) > 8 && !Net.VClosed(Mathf.RoundToInt(x / 64), rj))) Bad("seritte " + n, x, 0, z, w);
                                }
                            }
                        }, .02f);
                    }
                Do(() => { Log($"DENETIM {nB} blok, {nI} ornek"); foreach (var e in bad.OrderByDescending(e => e.Value.Count)) Log($"DENETIM {e.Key}: {e.Value.Count} | " + string.Join(" ", e.Value.Take(3).Select(t => FormattableString.Invariant($"({t.at.x:F1},{t.at.z:F1}) {t.w};")))); }, .3f);
                for (int q = 0; q < 36; q++)
                {
                    int k = q; Do(() => { var L = bad.OrderByDescending(e => e.Value.Count).ToList(); if (k / 2 >= L.Count) return; var a = L[k / 2].Value[(L[k / 2].Value.Count - 1) * (1 + k % 2 * 2) / 4].at; Teleport(a.x, a.z, 0, .3f, 9); Clock.tod = .3f; FreeCam(a.x + 4.5f, a.y + 3, a.z + 5, a.x, a.y + .4f, a.z); Log(FormattableString.Invariant($"DENETIM kare {k:00}: {L[k / 2].Key} ({a.x:F1},{a.z:F1})")); }, .4f);
                    Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 40); Shot($"d{k:00}", .15f);
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "bakyazi")
            {
                // geçitlerdeki LOOK RIGHT / LOOK LEFT: ışıklı ve zebralı birer dört kollu kavşak; tepeden, kaldırımdan, yolun ortasından
                foreach (bool sig in new[] { true, false })
                {
                    int bi = 0, bj = 0; float best = 1e9f;
                    for (int i = -12; i <= 12; i++) for (int j = -12; j <= 12; j++)
                        {
                            float x0 = i * City.B, z0 = j * City.B, P = City.RW + 1.5f; bool all = City.InMap(i, j) && ChunkManager.Signalled(i, j) == sig && i * i + j * j < best;
                            foreach (int a in new[] { -1, 1 }) all = all && ChunkManager.PedCross(x0 + a * P, z0 + P, 0, -1) && ChunkManager.PedCross(x0 + P, z0 + a * P, -1, 0);
                            if (all) { best = i * i + j * j; bi = i; bj = j; }
                        }
                    float x = bi * City.B, z = bj * City.B, u = sig ? 9.3f : 6.5f; string n = sig ? "isikli" : "zebra";
                    Do(() => { Time.timeScale = 1; Teleport(x + 25, z + 12, 0, .3f, 8); FreeCam(x, 24, z + 4, x, 0, z); Log($"{n}: düğüm ({bi},{bj})"); }, 2f); Shot($"bak_{n}_tepe");
                    Do(() => FreeCam(x + u, 2.2f, z + 9f, x + u, 0, z + 2.5f), .5f); Shot($"bak_{n}_kaldirim");
                    Do(() => FreeCam(x + u, 2.2f, z + 2.8f, x + u, 0, z - 2.5f), .5f); Shot($"bak_{n}_orta");
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "cephe")
            {
                // bina cepheleri: 1024 px pencere dokusu (CityAssets.MakeWinTex) + tuğla örgüsü (CityWall); yakın, orta, uzak (karıncalanma)
                foreach (var (n, cx, cy, cz, tx, ty, tz) in new[] {
                    ("cephe0_yakin", -256f, 2.5f, 1300f, -226f, 7f, 1318f), ("cephe1_sokak", -256f, 1.8f, 1270f, -248f, 6f, 1340f),
                    ("cephe2_orta", -300f, 22f, 1240f, -200f, 4f, 1330f), ("cephe3_uzak", -500f, 90f, 1000f, -200f, 0f, 1350f),
                    ("cephe4_banliyo", -1120f, 3f, 1140f, -1080f, 5f, 1175f), ("cephe5_merkez", 8.5f, 2f, 32f, 60f, 12f, 80f) })
                {
                    Do(() => { Teleport(tx, tz - 10, 0, .3f, 9); FreeCam(cx, cy, cz, tx, ty, tz); }, 2.5f);
                    Shot(n);
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "tfl")
            {
                // TfL tabelaları (Johnston benzeri Hammersmith One): istasyon binası cephesi, UNDERGROUND bandı, roundel, hol tabelaları
                Metro.Acc B = null;
                foreach (var A in Metro.ACC) if (A.bld && Metro.STN[A.st].name == "Embankment") { B = A; break; }
                if (B == null) foreach (var A in Metro.ACC) if (A.bld) { B = A; break; }
                Do(() =>
                {
                    Teleport(B.kx - B.sv.x * 12, B.kz - B.sv.z * 12, 0, .3f, 8);
                    FreeCam(B.kx - B.sv.x * 11 + B.sv.z * 1.5f, 2f, B.kz - B.sv.z * 11 - B.sv.x * 1.5f, B.kx + B.sv.x * 2, 3.8f, B.kz + B.sv.z * 2);
                    Log($"istasyon binası: {Metro.STN[B.st].name} ({B.kx:F0},{B.kz:F0})");
                }, 2.5f);
                Shot("tfl0_cephe");
                Do(() => FreeCam(B.kx - B.sv.x * 5, 1.8f, B.kz - B.sv.z * 5, B.kx + B.sv.x * 2, 3.4f, B.kz + B.sv.z * 2), 1.5f);
                Shot("tfl1_yakin");
                Do(() => FreeCam(B.kx - B.sv.x * 8 - B.sv.z * 7, 2.5f, B.kz - B.sv.z * 8 + B.sv.x * 7, B.kx + B.sv.x * 2, 3.5f, B.kz + B.sv.z * 2), 1.5f);
                Shot("tfl2_yan");
                // hol tabelaları (yeraltı katında): aynı yazı tipi, fontta olmayan oklar yedek fonttan
                Do(() =>
                {
                    var r = new GameObject("tfl test").transform;
                    float x0 = B.kx - B.sv.x * 9, z0 = B.kz - B.sv.z * 9, ry = Mathf.Atan2(B.sv.x, B.sv.z);
                    Sign.Make(r, "Way out ↑ Street", Ct.Hex(0xffd300), Ct.Hex(0x111111), x0, 3.2f, z0, ry, 3.2f, .55f, 0, true);
                    Sign.Make(r, "Escalators ↓ to platforms", Ct.Hex(0x0019a8), Color.white, x0, 2.5f, z0, ry, 3.6f, .5f, 0, true);
                    Sign.Make(r, "Northern line · Morden  →", Ct.Hex(0x111111), Color.white, x0, 1.8f, z0, ry, 3.6f, .5f, 0, true);
                    FreeCam(x0 + B.sv.x * 4, 2.5f, z0 + B.sv.z * 4, x0, 2.5f, z0);
                }, 1.5f);
                Shot("tfl3_oklar");
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "kavis")
            {
                // kavisli cadde / kıyı bloklarında WalkMask'ın attığı dar kama ve adacıklar: liste + en büyüklerine yukarıdan bakış
                var kvSpots = new List<(float a, Vector2 c, int i, int j)>(); int nb = 0, isl = 0; float trim = 0;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = City.XI0; i < City.XI1; i++) for (int j = City.ZJ0; j < City.ZJ1; j++)
                    {
                        var m = Net.AveIn(i, j); if (m == null || ChunkManager.InCommon(i, j)) continue;
                        float x0 = i * City.B + City.RW, z0 = j * City.B + City.RW, w = City.B - 2 * City.RW, cx = x0 + w / 2, cz = z0 + w / 2;
                        bool curvy = m.Keys.Any(g => Net.AVE[g.k].curvy), shore = City.WetD(cx, cz) < City.B;
                        if (!curvy && !shore) continue;
                        var segs = m.Keys.ToList(); nb++;
                        var cut = segs.Where(g => !g.ped).ToList();   // ChunkManager.AveBlock ile aynı koşul
                        var mk = new WalkMask(x0, z0, w, (px, pz) => City.WetD(px, pz) >= 0 && cut.All(g => Net.SegDist(px, pz, g) >= City.RW), ChunkManager.RoadSides(i, j));
                        isl += mk.Islands; trim += mk.Trimmed;
                        foreach (var s in mk.Spots) kvSpots.Add((s.a, s.c, i, j));
                    }
                kvSpots.Sort((p, q) => q.a.CompareTo(p.a));
                Debug.Log($"[AsfaltSehir] kavis: {nb} blok, {kvSpots.Count} atılan bölge ({isl} adacık, {trim:F0} m² kama), {sw.ElapsedMilliseconds} ms");
                foreach (var s in kvSpots.Take(40)) Debug.Log($"[AsfaltSehir] kavis bölge blok {s.i},{s.j} alan {s.a:F1} merkez {s.c.x:F0},{s.c.y:F0}");
                int nShot = 0;
                foreach (var s in kvSpots)
                {
                    if (nShot >= 6) break; var cc = s.c; int k2 = nShot++;
                    Do(() => { Teleport(cc.x, cc.y, 0, .3f, 9); FreeCam(cc.x - 6, 24, cc.y - 15, cc.x, 0, cc.y); }, 2.5f);
                    Shot($"kav{k2}_{s.i}_{s.j}");
                }
                // sabit: nehre dalan sokak ucu döşemesi (Isle of Dogs kıyısı), eskiden basamaklı kenar
                Do(() => { Teleport(980, 903, 0, .3f, 9); FreeCam(974, 24, 888, 980, 0, 903); }, 2.5f);
                Shot("kav_sokakucu");
                Do(() => { FreeCam(992, 45, 897.9f, 992, 0, 898); }, 1.5f);
                Shot("kav_sokakucu_tepe");
                // kıyı düğümü cepleri (Net.ShoreNode): caddenin nehir tarafında kalan düğüm karesi döşenir
                var sn = new List<(int, int)>();
                for (int i = City.XI0; i <= City.XI1; i++) for (int j = City.ZJ0; j <= City.ZJ1; j++) if (Net.ShoreNode(i, j)) sn.Add((i, j));
                Debug.Log($"[AsfaltSehir] kavis kıyı düğümü: {sn.Count} → " + string.Join(" ", sn.Select(p => $"({p.Item1},{p.Item2})")));
                foreach (var (si, sj) in sn.Take(4))
                {
                    float nx = si * City.B, nz = sj * City.B;
                    Do(() => { Teleport(nx, nz - 12, 0, .3f, 9); FreeCam(nx - 10, 22, nz - 22, nx, 0, nz); }, 2.5f);
                    Shot($"kav_kiyidugum_{si}_{sj}");
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "kaldirim")
            {
                // çapraz cadde bloklarında kesilen kaldırım parçaları: küçük/ince olanları listele, en küçüklerine yukarıdan bak
                var small = new List<(float a, float th, Vector2 c, int i, int j)>(); int all = 0;
                for (int i = City.XI0; i < City.XI1; i++) for (int j = City.ZJ0; j < City.ZJ1; j++)
                    {
                        var m = Net.AveIn(i, j); if (m == null || ChunkManager.InCommon(i, j)) continue;
                        if (m.Keys.Any(g => Net.AVE[g.k].curvy)) continue;
                        float x0 = i * City.B + City.RW, z0 = j * City.B + City.RW, w = City.B - 2 * City.RW;
                        var pcs = new List<List<Vector2>> { new List<Vector2> { new Vector2(x0, z0), new Vector2(x0 + w, z0), new Vector2(x0 + w, z0 + w), new Vector2(x0, z0 + w) } };
                        foreach (var g in m.Keys.Where(g => m[g] < City.RW))
                        {
                            float c = g.ax * g.nx + g.az * g.nz; var np = new List<List<Vector2>>();
                            foreach (var p in pcs) foreach (float sg in new[] { 1f, -1f })
                                { var q = Geo.ClipHalf(p, g.nx, g.nz, c + sg * City.RW, sg); if (q.Count > 2 && Mathf.Abs(Geo.PolyArea(q)) > .3f) np.Add(q); }
                            pcs = np;
                        }
                        foreach (var p in pcs)
                        {
                            all++; float A = Mathf.Abs(Geo.PolyArea(p)), P = 0; var cen = Vector2.zero;
                            for (int k = 0; k < p.Count; k++) { P += (p[(k + 1) % p.Count] - p[k]).magnitude; cen += p[k]; }
                            cen /= p.Count; float th = 2 * A / P;
                            if (A < 40 || th < 1.5f) small.Add((A, th, cen, i, j));
                        }
                    }
                small.Sort((p, q) => p.a.CompareTo(q.a));
                Debug.Log($"[AsfaltSehir] kaldirim: {all} parça, {small.Count} küçük/ince");
                foreach (var s in small) Debug.Log($"[AsfaltSehir] kaldirim parça blok {s.i},{s.j} alan {s.a:F1} kalınlık {s.th:F2} merkez {s.c.x:F0},{s.c.y:F0}");
                int nShot = 0; var seenA = new HashSet<int>();
                foreach (var s in small)
                {
                    if (nShot >= 8) break; if (!seenA.Add(Mathf.RoundToInt(s.a))) continue;   // her boydan bir örnek
                    var cc = s.c; int k2 = nShot++;
                    Do(() => { Teleport(cc.x, cc.y, 0, .3f, 9); FreeCam(cc.x - 6, 22, cc.y - 14, cc.x, 0, cc.y); }, 2.5f);
                    Shot($"kal{k2}_{s.i}_{s.j}");
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "sokak")
            {
                // sokak ayrıntıları (ChunkManager.Street.cs): bordür, hissedilir zemin, eşya, rögar/ızgara; göz hizası, yukarıdan, orta, banliyö
                foreach (var (n, cx, cy, cz, tx, ty, tz) in new[] {
                    ("sok0_goz", 80f, 1.8f, 2f, 100f, 1f, 9f), ("sok1_goz2", 126f, 1.8f, 80f, 133f, .8f, 100f),
                    ("sok2_ust", 96f, 9f, -6f, 104f, 0f, 6f), ("sok3_orta", 180f, 16f, 120f, 230f, 0f, 175f),
                    ("sok4_banliyo", -1100f, 1.8f, 1150f, -1080f, 1f, 1158f), ("sok5_kavsak", 120f, 7f, 120f, 131f, 0f, 131f) })
                {
                    Do(() => { Teleport(tx, tz, 0, .3f, 9); FreeCam(cx, cy, cz, tx, ty, tz); }, 2.5f);
                    Shot(n);
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "duzcati")
            {
                // düz çatılar: parapet, çakıl (Geo.GravelQuad + CityGround), ekipman (ChunkManager.Roof.cs); merkez, orta yoğunluk, yakın
                foreach (var (n, cx, cy, cz, tx, ty, tz) in new[] {
                    ("duz0_merkez", 300f, 110f, 20f, 400f, 30f, -90f), ("duz1_city", 520f, 80f, -40f, 450f, 40f, -140f),
                    ("duz2_orta", 60f, 60f, 180f, 130f, 10f, 260f), ("duz3_yakin", -372f, 30f, -92f, -345f, 12f, -62f),
                    ("duz4_bati", -420f, 70f, -120f, -330f, 12f, -40f), ("duz5_uzak", 0f, 220f, 400f, 300f, 0f, -200f) })
                {
                    Do(() => { Teleport(tx, tz, 0, .3f, 9); FreeCam(cx, cy, cz, tx, ty, tz); }, 2.5f);
                    Shot(n);
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "cati")
            {
                // eğimli çatılar: kil kiremit / arduvaz deseni (Geo.RoofQuad + CityGround); yakın, orta, uzak
                foreach (var (n, cx, cy, cz, tx, ty, tz) in new[] {
                    ("cati0_banliyo_yakin", -1120f, 16f, 1135f, -1095f, 7f, 1170f), ("cati1_banliyo_orta", -1150f, 40f, 1100f, -1080f, 5f, 1190f),
                    ("cati2_brixton", -300f, 30f, 1240f, -220f, 8f, 1320f), ("cati3_uzak", -1300f, 110f, 900f, -1050f, 0f, 1250f),
                    ("cati4_sokak", -1120f, 1.8f, 1152f, -1090f, 8f, 1175f) })
                {
                    Do(() => { Teleport(tx, tz - 10, 0, .3f, 9); FreeCam(cx, cy, cz, tx, ty, tz); }, 2.5f);
                    Shot(n);
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "kivrimveri")
            {
                // Tools/curve_avenues.js için engel dökümü: blok türleri (ek simge yapılar dahil), istasyon kesikleri, kapalı parçalar, tramvay durakları
                Do(() => Teleport(8.5f, 32, 0, .3f, 9), 2);
                Do(() =>
                {
                    var sb = new System.Text.StringBuilder("{\"blocks\":["); bool first = true;
                    for (int i = City.XI0; i < City.XI1; i++) for (int j = City.ZJ0; j < City.ZJ1; j++)
                        {
                            var f = City.GetBlockInfo(i, j); int B01(bool b) => b ? 1 : 0;
                            // sıradan (cadde girebilir) blok: Normal, dükkânsız, parksız; cadde bloğu zaten caddeli
                            sb.Append(first ? "" : ",").Append($"[{i},{j},\"{f.kind}\",{B01(f.shop != null)},{B01(f.park)},{B01(ChunkManager.InCommon(i, j))},{B01(Metro.CutsAt(i, j) != null)}]"); first = false;
                        }
                    sb.Append("],\"closedH\":["); first = true;
                    for (int i = City.XI0; i < City.XI1; i++) for (int j = City.ZJ0; j <= City.ZJ1; j++) if (Net.HClosed(i, j)) { sb.Append(first ? "" : ",").Append($"[{i},{j},{(Net.RailH(i, j) || Net.PEDH.Contains((i, j)) ? 1 : 0)}]"); first = false; }
                    sb.Append("],\"closedV\":["); first = true;
                    for (int i = City.XI0; i <= City.XI1; i++) for (int j = City.ZJ0; j < City.ZJ1; j++) if (Net.VClosed(i, j)) { sb.Append(first ? "" : ",").Append($"[{i},{j},{(Net.RailV(i, j) || Net.PEDV.Contains((i, j)) ? 1 : 0)}]"); first = false; }
                    sb.Append("],\"stops\":["); first = true;
                    foreach (var s in Tramlink.I.stops) { sb.Append(first ? "" : ",").Append(FormattableString.Invariant($"[{s.p.x},{s.p.y}]")); first = false; }
                    sb.Append("]}"); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "engeller.json"), sb.ToString()); Log("engeller.json yazıldı");
                });
                return;
            }
            if (scen == "isik0" || scen == "isik1")
            {
                // ışık ve atmosfer (Atmosphere.cs): aynı yerler farklı saatlerde; iki yarı aynı anda koşabilir
                void Ready() { Do(() => { }, .4f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .5f); }
                var V = new (string n, float px, float pz, float cx, float cy, float cz, float tx, float ty, float tz, float[] tods)[] {
                    ("sokak", -195, 98, -197.5f, 1.75f, 70, -178, 5.5f, 100, new[] { .3f, .13f, .455f, .495f, .53f, .72f }),
                    ("cadde", -205, -170, -203, 1.8f, -178, -193, 6, -150, new[] { .3f, .42f, .72f }),
                    ("nehir", -192, 470, -140, 9, 440, -190, 14, 380, new[] { .3f, .45f, .72f }),
                    ("kus", -120, -60, -120, 95, -60, 40, 10, 90, new[] { .2f, .46f }),
                    ("gok", -120, -60, -120, 60, -60, -20, 110, 60, new[] { .15f, .3f, .47f }),
                    ("park", 8, 27, 3, 1.7f, 32, 22, 3.5f, 52, new[] { .12f, .3f }) };
                int sn = 0;
                foreach (var v in V) foreach (float tod in v.tods)
                    { var q = v; float td = tod; int k = sn++; if (k % 2 != (scen == "isik1" ? 1 : 0)) continue; Do(() => { Teleport(q.px, q.pz, 0, .3f, 9); Clock.tod = td; FreeCam(q.cx, q.cy, q.cz, q.tx, q.ty, q.tz); }, .3f); Ready(); Do(() => Log(FormattableString.Invariant($"ISIK {q.n} {td}: pozlama {Atmosphere.Exposure:F2} güneş {Shader.GetGlobalVector("_CitySunCol")} gök {Shader.GetGlobalVectorArray("_AmbCube")[2]}"))); Shot($"i{k:00}_{q.n}_{td * 100:00}", .15f); }
                if (scen == "isik1") foreach (bool gec in new[] { false, true })
                    { Do(() => { Rig.enabled = true; Teleport(-205, -170, 2.6f, .12f, 7); Clock.tod = gec ? .72f : .33f; var C = Cars.all.Find(c => c.taxi) ?? Cars.all.Find(c => !c.bl); if (!Pl.inCar) { C.x = -205; C.z = -165; C.h = Mathf.PI; C.v = 0; Pl.EnterCar(C); } }, 1.5f); Ready(); Shot("i90_araba" + (gec ? "_gece" : ""), .2f); }
                else Do(() => { foreach (var r in new[] { "_CityAO", "_GIH", "_GIS", "_GIV", "_GIB", "_SkyLut", "_CloudA" }) Log($"harita {r}: {Shader.GetGlobalTexture(r)}"); });
                return;
            }
            if (scen == "insan")
            {
                // insan modeli (Person/PersonMesh/Look): rollerden sıra, yakın yüz, oturan, uzak ayrıntı düzeyi
                void Ready() { Do(() => { }, .4f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .4f); }
                var ps = new List<Person>(); var root = new GameObject("insan testi").transform; var rs = new[] { "any", "biz", "any", "work", "any", "kid", "cour", "any", "keep", "tour", "any", "old", "jog", "any" };
                Do(() =>
                {
                    Teleport(-195, 98, 0, .3f, 9); Clock.tod = .3f;
                    for (int r = 0; r < 3; r++) for (int k = 0; k < rs.Length; k++) { var p = Person.Make(root, rs[k]); ps.Add(p); p.Place(-198 + k * .95f + (r % 2) * .4f, 0, 84 + r * 1.6f, Mathf.PI + (r == 1 ? .8f : 0)); if (r == 0) p.Idle(k * 3, k); else if (r == 1) p.Animate(k * .9f, .5f); else p.Animate(k * .9f, .5f); }
                    FreeCam(-191.8f, 1.6f, 78.6f, -191.8f, 1.1f, 84);
                }, 1f); Ready(); Shot("in0_sira", .2f);
                Do(() => FreeCam(-196.6f, 1.65f, 82.1f, -196.6f, 1.5f, 84)); Shot("in1_yuz", .2f);
                Do(() => FreeCam(-191.2f, 1.65f, 82.1f, -191.2f, 1.5f, 84)); Shot("in2_yuz", .2f);
                Do(() => { for (int k = 0; k < rs.Length; k++) ps[k].Sit(); FreeCam(-193, 1.3f, 81.2f, -194, .9f, 84); }); Shot("in3_otur", .2f);
                Do(() => { foreach (var p in ps) p.Lod(true); FreeCam(-203, 1.7f, 88f, -195, 1.0f, 85); }); Shot("in4_uzak", .2f);
                Do(() => { Rig.enabled = true; Pl.x = -195; Pl.z = 90; Pl.face = 1; Pl.y = City.GY(Pl.x, Pl.z); }, .4f); Shot("in5_oyuncu", .3f);
                return;
            }
            if (scen == "arac")
            {
                // araç gövdeleri: her türden biri, otobüs, park eden ve gece farları
                void Ready() { Do(() => { }, .4f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .4f); }
                var root = new GameObject("araç testi").transform;
                Do(() =>
                {
                    Teleport(-195, 98, 0, .3f, 9); Clock.tod = .3f;
                    for (int k = 0; k < ChunkManager.CARS.Length; k++)
                    {
                        var P = ChunkManager.Parts(k, k % 4); var g = new GameObject("a" + k).transform; g.SetParent(root, false); var S = P.S;
                        Car.Part(g, "boya", P.paint, S.box ? CityAssets.Prop : Car.MatFor(k == ChunkManager.CAB ? 0x131416 : S.van ? 0xe9e8e4 : new[] { 0x8a2326, 0xd9dadb, 0x1f2f4a, 0, 0, 0x5d6b78, 0x2f5f8f, 0, 0xe6e4df, 0xe0a020, 0x8f959b }[k]));
                        Car.Part(g, "ayrinti", P.detail, CityAssets.Prop); Car.Part(g, "far", P.head, CityAssets.Mat(Color.white)); Car.Part(g, "stop", P.tail, CityAssets.Mat(Ct.Hex(0x8e1015))); Car.Part(g, "yazi", P.text, CityAssets.Letters);
                        foreach (float wz in ChunkManager.Axles(S)) foreach (int sd in new[] { -1, 1 }) Car.Part(g, "t", ChunkManager.WheelMesh(), CityAssets.Prop).localPosition = new Vector3(sd * (S.W - .095f), .32f, -wz);
                        g.SetPositionAndRotation(Ct.W(-210 + k % 6 * 3.4f, 40, 100 + k / 6 * 8), Ct.Yaw(Mathf.PI + .5f));
                    }
                    var fl = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; fl.SetParent(root, false); fl.localScale = new Vector3(60, .1f, 60); fl.position = Ct.W(-200, 39.95f, 100); fl.GetComponent<Renderer>().sharedMaterial = CityAssets.Mat(Ct.Hex(0x55585c));
                    FreeCam(-203, 43.2f, 88, -202, 40.6f, 103);
                }, 1f); Ready(); Shot("ar0_hepsi", .2f);
                Do(() => FreeCam(-209, 41.5f, 95, -207.5f, 40.7f, 101)); Shot("ar1_on", .2f); Do(() => FreeCam(-196, 41.6f, 95, -197, 40.7f, 101)); Shot("ar2_on", .2f); Do(() => FreeCam(-208, 41.8f, 114.5f, -206, 40.7f, 106)); Shot("ar3_arka", .2f); Do(() => FreeCam(-193, 42.2f, 115, -198, 40.7f, 106)); Shot("ar4_arka", .2f);
                foreach (var (n, a, tod) in new[] { ("ar5_otobus", .6f, .3f), ("ar6_otobus", 2.6f, .3f), ("ar7_otobus_gece", .6f, .74f) }) { Do(() => { Clock.tod = tod; var b = Traffic.buses[0]; Teleport(b.x, b.z, 0, .3f, 9); }, 1.5f); Ready(); Do(() => { var b = Traffic.buses[0]; float h = b.h + a; FreeCam(b.x + Mathf.Sin(h) * 11, 2.6f, b.z + Mathf.Cos(h) * 11, b.x, 2.1f, b.z); }, .02f); Shot(n, 0); }
                return;
            }
            if (scen == "yasam0" || scen == "yasam1" || scen == "yasam2")
            {
                // sokak yaşamı (ChunkManager.Life.cs, Life.cs, Peds.cs): 0 yerlerin denetimi + fotoğraflar, 1 davranış (geçit, durak, bisiklet, güvercin) + akşam/gece
                void Ready() { Do(() => { }, .9f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .5f); }
                int sh = 0; var used = new HashSet<(float, float)>();
                void At(string n, float tod, float X, float Z, System.Func<Spot, bool> f, float dist = 5.5f, float side = 2.2f, float up = 1.75f, float at = .9f)
                {
                    Spot sp = default; bool ok = false;
                    Do(() => { Clock.tod = tod; Teleport(X, Z, 0, .3f, 9); }, 1.2f);
                    Do(() => { float best = 1e9f; foreach (var ch in ChunkManager.I.Chunks) foreach (var s in ch.spots) { float d = CityMath.Hypot(s.x - X, s.z - Z); if (d < best && f(s) && !used.Contains((s.x, s.z))) { best = d; sp = s; ok = true; } } if (!ok) { Log(n + ": yer yok"); return; } used.Add((sp.x, sp.z)); float sn = Mathf.Sin(sp.face), c = Mathf.Cos(sp.face); Teleport(sp.x + sn * 16, sp.z + c * 16, 0, .3f, 9); FreeCam(sp.x + sn * dist + c * side, up, sp.z + c * dist - sn * side, sp.x, at, sp.z); });
                    Ready(); Shot($"y{sh++:00}_{n}", .1f);
                }
                if (scen == "yasam0")
                {
                    Do(() =>
                    {
                        int n = 0, bad = 0; var kinds = new Dictionary<string, int>(); foreach (var (X, Z) in new[] { (-195f, 98f), (-600f, 300f), (300f, -400f), (-1100f, 900f), (200f, 1700f) })
                        {
                            Teleport(X, Z, 0, .3f, 9); foreach (var ch in ChunkManager.I.Chunks) foreach (var s in ch.spots) { n++; string k = s.role + "/" + s.act; kinds.TryGetValue(k, out int q); kinds[k] = q + 1; if (s.act == Act.Sit || s.act == Act.Ground || s.act == Act.Pigeons) continue; foreach (var c in ChunkManager.I.NearCols(s.x, s.z)) if (c.Contains(s.x, s.z, .02f) && !c.step) { bad++; if (bad < 12) Log($"yer çarpışmada: {k} ({s.x:F1},{s.z:F1}) kutu {c.hw:F1}x{c.hd:F1} h{c.h:F1}"); break; } }
                        }
                        Log($"YAŞAM yer {n}, çarpışan {bad}, mal {ChunkManager.GoodsN}, sahne {ChunkManager.SceneN}: " + string.Join(" ", kinds.Select(k => k.Key + "=" + k.Value)));
                    }, .5f);
                    At("sokak", .3f, -195, 98, s => s.act == Act.Stand && s.role == "keep", 7, 4); At("dukkan", .3f, -195, 98, s => s.act == Act.Stand && s.role == "keep", 6, -3); At("kafe", .3f, -195, 98, s => s.act == Act.Sit && s.y > -.082f && s.y < -.078f, 4.5f, 3); At("pazar", .3f, -195, 98, s => s.role == "keep" && s.act == Act.Talk, 6.5f, 3); At("pazar", .3f, -195, 98, s => s.role == "keep" && s.act == Act.Talk, 9, 9, 3.2f);
                    At("isci", .3f, -195, 98, s => s.role == "work" && s.act == Act.Work, 6, 4); At("isci", .3f, -195, 98, s => s.role == "work" && s.act == Act.Work, 6, 4); At("park", .3f, -195, 98, s => s.act == Act.Photo, -12, 8, 4); At("oyunalani", .3f, -195, 98, s => s.role == "kid" && s.act == Act.Sit, 8, 5, 2.6f); At("piknik", .3f, -195, 98, s => s.act == Act.Ground, 5, 4); At("bisikletkira", .3f, -195, 98, s => s.role == "any" && s.act == Act.Phone && s.y < .1f, -7, 4, 2.2f); At("teslimat", .3f, -195, 98, s => s.role == "cour", 6, 4); At("nakliye", .3f, -900, 900, s => s.act == Act.Work && s.role == "any", 6, 4, 2.2f); At("seksek", .43f, -900, 900, s => s.role == "kid" && s.act == Act.Talk && s.y < .26f, 4, 3); At("banliyo", .3f, -900, 900, s => s.act == Act.Sit, 8, 7);
                    return;
                }
                if (scen == "yasam1")
                {
                int c0 = 0, ov = 0, smp = 0; float t0 = 0;
                Do(() => { Clock.tod = .12f; Traffic.BusStop S = null; float b2 = 1e9f; foreach (var b in Traffic.buses) { var R = Traffic.BLINES[b.li]; float d = CityMath.Mod(R.stopS[b.si] - b.s, R.L); if (d > 60 && d < b2) { b2 = d; S = Traffic.BSTOPS[R.stopI[b.si]]; } } Teleport(S.px + 14, S.pz + 6, 0, .3f, 9); FreeCam(S.x + (S.x - S.px) * 1.6f - S.dx * 7, 2.6f, S.z + (S.z - S.pz) * 1.6f - S.dz * 7, S.px, .9f, S.pz); c0 = Peds.CrossN; Time.timeScale = 3; t0 = Time.time; }, 2);
                Ready(); Shot("d0_durak", .1f);
                Until("binen", () => { smp++; foreach (var q in Peds.Crossers) foreach (var c in Cars.all) if (!c.bike && CityMath.Hypot(c.x - q.x, c.z - q.y) < 1.1f) ov++; if (smp % 400 == 0) Log($"  {Time.time - t0:F0} sn: binen {Life.Boarded} inen {Life.Alighted} bekleyen {Life.I.Waiting} geçen {Peds.CrossN - c0}, durakta otobüs {Traffic.buses.Count(b => b.dw > 0 && CityMath.Hypot(b.x - Pl.x, b.z - Pl.z) < 60)}"); return (Life.Boarded > 0 && Life.Alighted > 0 && Time.time - t0 > 75) || Time.time - t0 > 130; }, 70);
                Do(() => { Time.timeScale = 1; Log($"DAVRANIŞ {Time.time - t0:F0} sn: geçitten geçen {Peds.CrossN - c0}, binen {Life.Boarded}, inen {Life.Alighted}, bekleyen {Life.I.Waiting}, bisikletli {Life.I.Riders}, yerinde {Life.I.People}, yaya {Object.FindAnyObjectByType<Peds>().Count}, araçla çakışma {ov}/{smp}"); }); Shot("d1_durak", .1f);
                Do(() => { foreach (var r in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (r.name == "bisikletli") { var p = r.position; Teleport(p.x + 6, -p.z + 6, 0, .3f, 9); FreeCam(p.x + 2.6f, 1.8f, -p.z + 2.8f, p.x, .9f, -p.z); break; } }); Shot("d2_bisiklet", 0); return;
                }
                At("pub", .5f, -195, 98, s => s.act == Act.Drink, 1.2f, 4.5f); At("pub2", .5f, -195, 98, s => s.act == Act.Drink, 1.2f, -4.5f); At("calgici", .5f, -195, 98, s => s.act == Act.Busk, 5, 2.5f); At("guvercin", .3f, -195, 98, s => s.act == Act.Pigeons, 5, 2, 1.5f, .2f);
                Do(() => { var f = Life.FlewN; Pl.x = -999; Log("güvercin önce " + f); }); Do(() => { }, .1f);
                At("aksam", .5f, -195, 98, s => s.act == Act.Talk && s.role == "any", 9, 5); At("gece", .7f, -195, 98, s => s.act == Act.Sit, 9, 5);
                foreach (var (n, X, Z, tod) in new[] { ("sabah", -205f, 100f, .1f), ("ogle", -205f, 100f, .3f), ("cadde", -330f, -60f, .3f), ("banliyo", -900f, 900f, .3f) }) { Do(() => { Clock.tod = tod; Teleport(X, Z, 0, .3f, 9); float I = Mathf.Round(X / 64) * 64, J = Mathf.Round(Z / 64) * 64; FreeCam(I - 5, 2.4f, J - 12, I + 6, 1.8f, J + 30); }, 1); Ready(); Shot("g_" + n, .1f); }
                return;
            }
            if (scen == "gorsel0" || scen == "gorsel1")
            {
                // görsel kalite turu: bitki, zemin, cephe, simge yapı, su, araç; iki yarı aynı anda koşabilir
                void Ready() { Do(() => { }, .6f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .6f); }
                int sn = 0; foreach (var (n, px, pz, cx, cy, cz, tx, ty, tz, tod) in new (string, float, float, float, float, float, float, float, float, float)[] {
                    ("kapi", 8, 27, 9.5f, 1.7f, 31, 17, 1.7f, 32.3f, .3f), ("butik", 8, -20, 4, 1.7f, -8, 40, 4, 20, .3f), ("ev", 8, 27, 3, 1.7f, 32, 22, 3.5f, 52, .3f), ("cit", 8, 27, 6.5f, 1.5f, 17, 11.5f, .8f, 22, .3f), ("agac", -290, -470, -297, 1.8f, -489, -306, 4, -498, .3f), ("agac_isik", -290, -470, -310, 2.2f, -504, -306, 4.2f, -498, .42f),
                    ("regents", -290, -470, -225, 18, -440, -290, 0, -495, .3f), ("cim", -900, 1620, -905, 1.6f, 1598, -925, .6f, 1612, .3f), ("clapham", -900, 1620, -880, 4, 1580, -960, 0, 1650, .3f), ("bigben", -192, 470, -140, 9, 440, -190, 14, 380, .3f),
                    ("parlamento", -170, 380, -160, 1.8f, 392, -172, 9, 374, .3f), ("sokak", -195, 98, -197.5f, 1.75f, 70, -178, 5.5f, 100, .3f), ("yol", -195, 98, -194, 1.2f, 74, -189, .1f, 82, .3f), ("bordur", 8, 27, 4.5f, 1.3f, 24, 7.6f, .1f, 28, .3f),
                    ("su", -192, 470, -150, 3, 470, -215, 0, 500, .3f), ("su_aksam", -192, 470, -150, 3, 470, -215, 2, 500, .455f), ("stpauls", 160, 262, 122, 2.2f, 262, 160, 20, 224, .3f), ("shard", 400, 660, 395, 1.8f, 690, 430, 30, 660, .3f), ("cw", 860, 600, 850, 2, 600, 910, 40, 620, .3f), ("cadde", -205, -170, -203, 1.8f, -178, -193, 6, -150, .42f), ("kus", -120, -60, -120, 95, -60, 40, 10, 90, .3f) })
                { int k = sn++; string only = System.Environment.GetEnvironmentVariable("ASFALT_KARE"); if (k % 2 != (scen == "gorsel1" ? 1 : 0) || (!string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), n) < 0)) continue; Do(() => { Teleport(px, pz, 0, .3f, 9); Clock.tod = tod; FreeCam(cx, cy, cz, tx, ty, tz); }, .3f); Ready(); Shot($"g{k:00}_{n}", .15f); }
                Do(() => Log($"GÖRSEL çim öbeği {Foliage.Tufts}, örtü haritası {Foliage.MaskMs:F1} ms, karo {Foliage.TileMs:F1} ms")); return;
            }
            if (scen == "bisiklet0" || scen == "bisiklet1")
            {
                // arabayla bisikletliye çarpma: araba geri sekmez, bisikletli düşer, kalkıp yoluna devam eder; yaya itilmez
                Car C = null, K = null; int bad = 0; float v0 = 0, vm = 0, t0 = 0, px = 0, pz = 0; void Ck(bool ok, string m) { if (!ok) bad++; Log($"BISIKLET {(ok ? "tamam" : "HATA")}: {m}"); }
                Do(() => { Clock.tod = .3f; Teleport(-195, 98, 0, .3f, 9); }, 2);
                int sn = 0; foreach (float V in scen == "bisiklet0" ? new[] { 6f, 14f } : new[] { 28f, -5f, 14f })
                {
                    float VV = V; int q = scen == "bisiklet0" ? sn++ : 5;
                    Until("bisikletli", () => { K = Cars.all.Find(c => c.bike && !c.Down && c.av == null && c.rb == null && Mathf.Abs(c.next.at - (c.dx != 0 ? c.x : c.z)) > 26); if (K == null) Traffic.I.SpawnCar(true, true); return K != null; }, 20);
                    Do(() =>
                    {
                        Rig.enabled = true; if (C == null) { C = Car.Make("sehir", null); C.ai = false; Cars.Add(C); Pl.EnterCar(C); }
                        foreach (var o in Cars.all.ToArray()) if (o != C && o != K && !o.bl && CityMath.Hypot(o.x - K.x, o.z - K.z) < 40) Cars.Remove(o);
                        float s = Mathf.Sin(K.h), k = Mathf.Cos(K.h), b = VV > 0 ? -(4 + VV * .3f) : 5.5f; C.x = K.x + s * b; C.z = K.z + k * b; C.h = K.h; C.v = VV; v0 = VV; vm = VV; t0 = Time.time; GameInput.ForceMove = new Vector2(0, VV > 0 ? .3f : -.5f); Rig.yaw = K.h + 2.2f; Rig.pitch = .3f; Rig.dist = 8;
                    });
                    Until("çarpma", () => { vm = VV > 0 ? Mathf.Min(vm, C.v) : Mathf.Max(vm, C.v); return K.Down; }, 5);
                    Do(() => { }, .25f); if (q == 1) Shot("b0_savrulma", .01f);
                    Do(() => { vm = VV > 0 ? Mathf.Min(vm, C.v) : Mathf.Max(vm, C.v); GameInput.ForceMove = new Vector2(0, 0); GameInput.ForceJump = true; Ck(K.Down, $"hız {VV}: düştü"); Ck(vm * VV > 0 && Mathf.Abs(vm) > Mathf.Abs(VV) * .75f, $"hız {VV}: araba yön değiştirmedi, en düşük {vm:F1}"); }, 1.4f);
                    if (q < 2) { Do(() => { var w = K.g.transform.position; Rig.enabled = false; FreeCam(w.x + 3.2f, 1.9f, -w.z + 2.6f, w.x, .4f, -w.z); }, .1f); Shot($"b{q + 1}_yerde", .05f); }
                    if (q == 1) { Do(() => { }, 2.6f); Shot("b3_oturuyor", .05f); Do(() => { }, 1.3f); Shot("b4_kalkiyor", .05f); Do(() => { }, .6f); Shot("b5_biniyor", .05f); }
                    Until("kalkma", () => !K.Down, 9); Do(() => { px = K.x; pz = K.z; GameInput.ForceJump = false; C.x = K.x - Mathf.Sin(K.h) * 30; C.z = K.z - Mathf.Cos(K.h) * 30; }, 2.5f); Do(() => { float m = CityMath.Hypot(K.x - px, K.z - pz); Ck(m > 1.5f, $"hız {VV}: yoluna devam etti, {m:F1} m"); C.v = 0; }, .3f);
                }
                Do(() => { GameInput.ForceMove = null; Rig.enabled = true; Log($"BISIKLET SONUC: hata {bad}"); });
                return;
            }
            if (scen == "ortme0" || scen == "ortme1" || scen == "ortmehiz")
            {
                // örtme elemesi (Occlusion.cs): ortme0/1 zaman durmuşken aynı kareyi eleme kapalı (a), açık (c), kapalı (b) çeker; bulut kayar, onun dışında c öncekiyle ve sonrakiyle aynı olmalı; ortmehiz dönüşümlü süre
                int sn = 0; bool hiz = scen == "ortmehiz"; Unity.Profiling.ProfilerRecorder rr = default, rg = default; Unity.Profiling.ProfilerRecorder Rec(Unity.Profiling.ProfilerCategory c, string q) => Unity.Profiling.ProfilerRecorder.StartNew(c, q, 400); void Ready() => Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90);
                foreach (var (n, px, pz, cx, cy, cz, tx, ty, tz, tod) in new (string, float, float, float, float, float, float, float, float, float)[] {
                    ("sokak", -195, 98, -197.5f, 1.75f, 70, -178, 5.5f, 100, .3f), ("merkez", 8, 27, 3, 1.7f, 32, 22, 3.5f, 52, .3f), ("banliyo", -900, 900, -899, 1.8f, 868, -884, 3, 900, .3f), ("cadde", -205, -170, -203, 1.8f, -178, -193, 4, -150, .3f), ("yuksek", 360, 100, 326.5f, 1.8f, 70, 342, 5, 104, .3f),
                    ("kus", -120, -60, -122, 60, -88, -105, 5, -56, .3f), ("cati", -195, 98, -195, 24, 98, -100, 10, 160, .45f), ("alcakgunes", -195, 98, -197.5f, 1.75f, 70, -190, 2, 130, .03f), ("gece", -205, -170, -203, 1.8f, -178, -193, 4, -150, .72f), ("nehir", -192, 470, -140, 5, 440, -185, 15, 380, .3f) })
                {
                    if (!hiz && sn % 2 != (scen == "ortme1" ? 1 : 0)) { sn++; continue; } sn++; if (hiz && n != "sokak" && n != "merkez" && n != "cadde" && n != "kus") continue;
                    Do(() => { Time.timeScale = 1; Occlusion.On = true; Teleport(px, pz, 0, .3f, 9); Clock.tod = tod; FreeCam(cx, cy, cz, tx, ty, tz); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }, 2); Ready(); Do(() => Time.timeScale = 0, .5f);
                    if (hiz)
                    {   // on karede bir açılıp kapanır: işlemci hızı dalgalansa da iki hal aynı koşulda ölçülür; geçişten sonraki üç kare sayılmaz
                        var v = new[] { new List<double>(), new List<double>(), new List<double>(), new List<double>(), new List<double>(), new List<double>() }; int f0 = 0, last = -1, dc0 = 0, dc1 = 0, tr0 = 0, tr1 = 0; double Med(List<double> l) { l.Sort(); return l.Count == 0 ? -1 : l[l.Count / 2]; }
                        Do(() => { rr = Rec(Unity.Profiling.ProfilerCategory.Render, "Camera.Render"); rg = Rec(Unity.Profiling.ProfilerCategory.Render, "GPU Frame Time"); f0 = Time.frameCount; });
                        Until("ölçüm", () =>
                        {
                            int f = Time.frameCount - f0; if (f == last) return false; last = f; int o = f / 10 % 2; if (f % 10 >= 5) { v[o].Add(rr.LastValue / 1e6); v[2 + o].Add(rg.LastValue / 1e6); v[4 + o].Add(Instancing.Ms); if (o == 0) { dc0 = UnityStats.drawCalls; tr0 = UnityStats.triangles; } else { dc1 = UnityStats.drawCalls; tr1 = UnityStats.triangles; } }
                            Occlusion.On = (f + 1) / 10 % 2 == 1; return f >= 360;
                        }, 20);
                        Do(() => { Log($"ORTME {n} kapalı → açık: çizim {Med(v[0]):F2} → {Med(v[1]):F2}, yerleşim+eleme {Med(v[4]):F2} → {Med(v[5]):F2}, işlemci toplam {Med(v[0]) + Med(v[4]):F2} → {Med(v[1]) + Med(v[5]):F2}, GPU {Med(v[2]):F2} → {Med(v[3]):F2} ms; çağrı {dc0} → {dc1}, üçgen {tr0 / 1000} → {tr1 / 1000} bin ({v[0].Count} kare)"); rr.Dispose(); rg.Dispose(); });
                    }
                    else { Do(() => Occlusion.On = false, .4f); Shot($"{n}_a", .1f); Do(() => Occlusion.On = true, .3f); Shot($"{n}_c", .1f); Do(() => Log($"ORTME {n}: gizli {Occlusion.Off}, yalnız gölge {Occlusion.ShadowOnly}, örten {Occlusion.Boxes}"), .1f); Do(() => Occlusion.On = false, .3f); Shot($"{n}_b", .1f); }
                }
                Do(() => { Time.timeScale = 1; Occlusion.On = false; }); return;
            }
            if (scen == "insthiz")
            {
                // örneklemenin hangi parçası ne kadar tutuyor: aynı sokakta parçalar sırayla kapatılır (ikişer tur)
                Do(() => { Teleport(-195, 98, 0, .3f, 9); Clock.tod = .3f; FreeCam(-197.5f, 1.75f, 70, -178, 5.5f, 100); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }, 3); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90);
                bool Tr(string n) => n.StartsWith("agac"); bool Cr(string n) => n.StartsWith("araba"); bool Dt(string n) => n.Contains("~"); int n0 = 0; float t0 = 0;
                for (int tur = 0; tur < 2; tur++) foreach (var (ad, sk, nosh) in new (string, Func<string, bool>, bool)[] { ("hepsi", null, false), ("hic", n => true, false), ("gölgesiz", null, true), ("ağaçsız", Tr, false), ("arabasız", Cr, false), ("ayrıntısız", Dt, false), ("yalnız ağaç", n => !Tr(n), false), ("yalnız eşya", n => Tr(n) || Cr(n) || Dt(n), false) })
                {
                    Do(() => { Instancing.Skip = sk; Instancing.NoSh = nosh; }, .3f); Do(() => { n0 = Time.frameCount; t0 = Time.realtimeSinceStartup; }, 2);
                    Do(() => Log($"INSTHIZ {tur} {ad}: {(Time.realtimeSinceStartup - t0) * 1000 / (Time.frameCount - n0):F2} ms, {Instancing.Draws} çağrı, çizim {UnityStats.drawCalls}, işlemci {Instancing.Ms:F2} ms"));
                }
                return;
            }
            if (scen == "ornek0" || scen == "ornek1")
            {
                // kurallı ayrıntı katmanı: her türün en yakın örneğine bakan kareler; ASFALT_KARE ile yalnız seçilenler
                void Ready() { Do(() => { }, .5f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .4f); }
                int sn = 0; foreach (var (key, dist, up, bx, bz) in new (string, float, float, float, float)[] { ("korkuluk", 4, 1.6f, 8, 27), ("kumkutusu", 3, 1.5f, -900, 900), ("motosiklet", 5, 1.6f, 8, 27), ("kirabisiklet", 4, 1.5f, 8, 27), ("emlak", 7, 1.8f, -195, 98), ("bayrak", 10, 1.8f, 8, 27), ("klima", 9, 6, -195, 98),
                    ("sepet", 6, 1.8f, 200, 250), ("flama", 9, 1.8f, -195, 98), ("kircicegi", 3, 1.3f, -290, -470), ("cali", 5, 1.6f, -290, -470), ("yaprak", 2.6f, 1.4f, -195, 98), ("hindiba", 2, 1, -195, 98), ("cop", 2, 1.1f, 8, 27), ("gunespaneli", 10, 16, -195, 98), ("boru", 9, 4, -195, 98) })
                {
                    if (sn++ % 2 != (scen == "ornek1" ? 1 : 0)) continue; string only = System.Environment.GetEnvironmentVariable("ASFALT_KARE"); if (!string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), key) < 0) continue; int id = sn;
                    Do(() => { Teleport(bx, bz, 0, .3f, 9); Clock.tod = .3f; FreeCam(bx, 12, bz, bx + 5, 0, bz); }, 1.5f);
                    Do(() =>
                    {
                        float best = 1e9f; Matrix4x4 M = default; foreach (var ch in ChunkManager.I.Chunks) foreach (var (n, m) in ch.ins.Mats()) if (n.StartsWith(key + "~")) { float d = CityMath.Hypot(m.m03 - bx, -m.m23 - bz); if (d > 12 && d < best) { best = d; M = m; } }
                        if (best > 1e8f) { Log($"ORNEK {key}: çevrede yok"); return; } float vx = -M.m02, vz = M.m22, l = CityMath.Hypot(vx, vz); vx /= l; vz /= l; float px = M.m03, py = M.m13, pz = -M.m23;
                        FreeCam(px - vx * dist * .85f + vz * dist * .5f, py > 2 ? Mathf.Max(up, py * .5f) : up, pz - vz * dist * .85f - vx * dist * .5f, px, py + .2f, pz); Log($"ORNEK {key}: ({px:F1},{py:F1},{pz:F1})");
                    }); Ready(); Shot($"o{id:00}_{key}", .1f);
                }
                Do(() => Log("ORNEK sayılar: " + string.Join(", ", ChunkManager.ScatterN.OrderByDescending(e => e.Value).Select(e => $"{e.Key} {e.Value}")))); return;
            }
            if (scen == "yogun0" || scen == "yogun1")
            {
                // yerleştirme/instancing turu: altı semtte mesh yükü (tür tür köşe, bellek), çizim çağrısı, kare süresi ve göz hizasından kareler
                void Ready() { Do(() => { }, 1.2f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { }, .4f); }
                int sn = 0, n0 = 0; float t0 = 0; foreach (var (n, px, pz, cx, cy, cz, tx, ty, tz) in new (string, float, float, float, float, float, float, float, float)[] {
                    ("sokak", -195, 98, -197.5f, 1.75f, 70, -178, 5.5f, 100), ("merkez", 8, 27, 3, 1.7f, 32, 22, 3.5f, 52), ("banliyo", -900, 900, -899, 1.8f, 868, -884, 3, 900), ("park", -290, -470, -297, 1.8f, -489, -306, 1.5f, -498), ("cadde", -205, -170, -203, 1.8f, -178, -193, 4, -150), ("yuksek", 360, 100, 326.5f, 1.8f, 70, 342, 5, 104) })
                {
                    if (sn++ % 2 != (scen == "yogun1" ? 1 : 0)) continue; Do(() => { Teleport(px, pz, 0, .3f, 9); Clock.tod = .3f; FreeCam(cx, cy, cz, tx, ty, tz); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }, 2); Ready();
                    Do(() => { n0 = Time.frameCount; t0 = Time.realtimeSinceStartup; }, 3);
                    Do(() =>
                    {
                        float ms = (Time.realtimeSinceStartup - t0) * 1000 / (Time.frameCount - n0); var by = new SortedDictionary<string, long>(); long mem = 0, all = 0;
                        foreach (var ch in ChunkManager.I.Chunks) foreach (var mf in ch.go.GetComponentsInChildren<MeshFilter>(true)) { var m = mf.sharedMesh; if (!m) continue; string k = mf.transform.parent.name is "agac" ? "agac" : mf.name; by.TryGetValue(k, out long v); by[k] = v + m.vertexCount; all += m.vertexCount; mem += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m); }
                        Log($"YOGUN {n}: {ms:F2} ms, çağrı {UnityStats.drawCalls}, instance {UnityStats.instancedBatchedDrawCalls}, üçgen {UnityStats.triangles / 1000} bin, gölge {UnityStats.shadowCasters}, blok {ChunkManager.I.Chunks.Count()}, köşe {all / 1000} bin, mesh belleği {mem / 1048576} MB, son kurulum {ChunkManager.BuildMs:F1} ms"); var lib = Instancing.Library(); Log($"YOGUN {n} örnekler: {Instancing.Total} yerleşik, {Instancing.Shown} çizilen, {Instancing.Draws} çağrı, {Instancing.Ms:F2} ms; {lib.protos} model, {lib.verts / 1000} bin köşe, {lib.mem / 1048576} MB");
                        Log($"YOGUN {n} türler: " + string.Join(", ", by.Where(e => e.Value > 20000).OrderByDescending(e => e.Value).Select(e => $"{e.Key} {e.Value / 1000}")));
                    }); Shot($"n{sn:00}_{n}", .15f);
                    Do(() => { Clock.tod = .72f; }, .4f); Ready(); Shot($"n{sn:00}_{n}_gece", .15f);
                }
                return;
            }
            if (scen == "isikhiz")
            {
                // kare süresi (ekran kartı dahil): sınır kapalı, dört kalite kademesi × üç görünüm
                int q0 = Save.gq, n0 = 0; float t0 = 0; var fr = new List<float>();
                foreach (var (n, x, z, y, tod) in new[] { ("sokak", -195f, 98f, 1.75f, .3f), ("kus", -120f, -60f, 60f, .3f), ("gece", -205f, -170f, 1.8f, .72f) }) for (int q = 0; q < 4; q++)
                    {
                        int Q = q; Do(() => { Teleport(x, z, 0, .3f, 9); Clock.tod = tod; FreeCam(x - 2, y, z - 28, x + 15, 5, z + 4); Save.gq = Q; Gfx.Apply(); PauseMenu.Apply(); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }, 2.5f);
                        Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 90); Do(() => { n0 = Time.frameCount; t0 = Time.realtimeSinceStartup; }, 3);
                        Do(() => Log($"HIZ {n} kalite {Q}: {(Time.realtimeSinceStartup - t0) * 1000 / (Time.frameCount - n0):F2} ms/kare ({Time.frameCount - n0} kare) {Screen.width}x{Screen.height}")); if (q == 0 || q == 3) Shot($"h_{n}_{q}", .15f);
                    }
                Do(() => { Save.gq = q0; PauseMenu.Apply(); });
                return;
            }
            if (scen == "mimari0" || scen == "mimari1")
            {
                // bina mimarisi (ChunkManager.Arch*.cs): semt türlerine göre sokak görüntüleri, çatılar, siluet, gece; yakın cephe kurulum süresi
                void Ready() { Do(() => { }, .35f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 60); Do(() => { }, .35f); }
                var got = new Dictionary<string, int>(); int sn = 0, half = scen == "mimari1" ? 1 : 0;   // iki kopyada aynı anda koşabilsin
                for (int r = 0; r < 26; r++) for (int i = -r; i <= r; i++) for (int j = -r; j <= r; j++)
                        {
                            if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != r || !City.InMap(i, j)) continue; var f = City.GetBlockInfo(i, j); float d = City.District(i, j);
                            if (f.kind != City.BlockKind.Normal || f.park || Net.VClosed(i, j) || Metro.CutsAt(i, j) != null || Net.RailD(i * City.B, j * City.B + 32) < 40) continue;
                            bool sub = ChunkManager.Suburb(i, j), irr = !sub && City.Irr(i, j) > .3f && CityMath.Hash(i * 3 + 1, j * 5 + 7) < .45;
                            string t = f.shop != null ? "dukkan" : sub ? (Geo.TH(i * 64, j * 64, 854) < .3f ? "viktsira" : "ikiz") : irr ? (d > .62f ? "kuleler" : d > .42f ? "site" : "villa") : d > .62f ? "merkez" : d > .42f ? "orta" : "konut";
                            int max = t == "orta" || t == "konut" || t == "merkez" ? 4 : t == "dukkan" ? 1 : 2; got.TryGetValue(t, out int c); if (c >= max || (c > 0 && (i + j * 3) % 4 != 0)) continue; got[t] = c + 1;
                            float X = i * City.B, Z = j * City.B; string nm = $"m{sn++:00}_{t}{c}"; if (sn % 2 != half) continue; bool tall = t == "merkez" || t == "kuleler";
                            Do(() => { Teleport(X - 3, Z + 30, 0, .3f, 9); Clock.tod = .3f; FreeCam(X - 5.5f, 1.75f, Z + 6, X + 14, tall ? 14 : 5.5f, Z + 36); Log($"{nm} blok {i},{j}"); }, .3f); Ready(); Shot(nm + "_a", .15f);
                            if (c < 2) { Do(() => FreeCam(X - 22, tall ? 60 : 26, Z - 14, X + 28, tall ? 14 : 4, Z + 34), .2f); Ready(); Shot(nm + "_b", .15f); }
                            if (c == 0) { Do(() => FreeCam(X + 6.5f, 1.8f, Z + 22, X + 10, 2.7f, Z + 27), .2f); Ready(); Shot(nm + "_c", .15f); Do(() => { Clock.tod = .72f; FreeCam(X - 5.5f, 1.75f, Z + 6, X + 14, tall ? 14 : 5.5f, Z + 36); }, .2f); Ready(); Shot(nm + "_g", .15f); }
                        }
                foreach (var nm in half == 0 ? new[] { "Regent Street", "Clapham Road" } : new string[0])
                {
                    var A = Net.AVE.Find(a => a.name == nm); if (A == null) continue; var q = A.segs[Mathf.Max(0, A.segs.Count / 2 - 5)];
                    Do(() => { Teleport(q.ax, q.az, 0, .3f, 9); Clock.tod = .3f; FreeCam(q.ax, 2.2f, q.az, q.ax + q.dx * 20 + q.nx * 5, 5f, q.az + q.dz * 20 + q.nz * 5); }, .3f); Ready(); Shot("n_" + nm.Replace(' ', '_'), .2f);
                }
                foreach (var (n, x, z, h, tx, tz) in new[] { ("o_siluet", 300f, 60f, 70f, 480f, -130f), ("o_kus", -120f, -60f, 120f, 40f, 90f), ("o_docklands", 820f, 560f, 60f, 980f, 660f) }.Where(_ => half == 1))
                { Do(() => { Teleport(x, z, 0, .3f, 9); Clock.tod = .3f; FreeCam(x, h, z, tx, 10, tz); }, .3f); Ready(); Shot(n, .15f); }
                Do(() => { Log($"MIMARI yakın cephe son {ChunkManager.DetMs:F1} ms, {ChunkManager.DetN} kurulum"); Rig.enabled = true; });
                return;
            }
            if (scen == "esya" || scen == "esyafoto")
            {
                // sokak eşyası (ChunkManager.StreetProps/Kerb/Street): araç şeridi, otobüs güzergahı ve yaya yürüyüş çizgisi üstünde çarpışma
                // kutusu var mı; blok kurulum süresi ve köşe sayısı. esyafoto: gündüz/gece görüntüleri.
                if (scen == "esya")
                {
                    int nL = 0, bL = 0, nP = 0, bP = 0, nR = 0, bR = 0, nB = 0, nM = 0, T = 7; double ms = 0, worst = 0; long vP = 0, vE = 0, vAll = 0; var boy = new Dictionary<string, int>(); var ex = new Dictionary<string, int>();
                    var routes = Traffic.RoutePts().ToList();
                    string Hit(float x, float z, float m) { foreach (var c in ChunkManager.I.NearCols(x, z)) if (c.h > .4f && c.Blocks(0) && c.Contains(x, z, m)) return FormattableString.Invariant($"({c.cx:F1},{c.cz:F1}) {c.hw * 2:F2}x{c.hd * 2:F2} h {c.h:F2}"); return null; }
                    void Bad(string k, float x, float z, string w) { ex[k] = ex.TryGetValue(k, out var q) ? q + 1 : 1; if (ex[k] <= 12) Log(FormattableString.Invariant($"ESYA {k} ({x:F1},{z:F1}) kutu {w}")); }
                    for (int ti = City.XI0 + 3; ti < City.XI1 + 3; ti += T) for (int tj = City.ZJ0 + 3; tj < City.ZJ1 + 3; tj += T)
                        {
                            int I = ti, J = tj;
                            Do(() =>
                            {
                                for (int i = I - 4; i <= I + 4; i++) for (int j = J - 4; j <= J + 4; j++)
                                    {
                                        if (!City.InMap(i, j)) continue;
                                        ChunkManager.I.RebuildHash(i, j); double e = ChunkManager.BuildMs;
                                        if (Mathf.Abs(i - I) > 3 || Mathf.Abs(j - J) > 3) continue;
                                        ms += e; nB++; if (e > worst) worst = e;
                                    }
                                foreach (var mf in ChunkManager.I.GetComponentsInChildren<MeshFilter>()) { if (!mf.sharedMesh) continue; vAll += mf.sharedMesh.vertexCount; if (mf.name == "yol") nM++; if (mf.name == "esya") vE += mf.sharedMesh.vertexCount; if (mf.name == "ufak esya" || mf.name == "yazi") vP += mf.sharedMesh.vertexCount; }
                                for (int i = I - 3; i <= I + 3; i++) for (int j = J - 3; j <= J + 3; j++)
                                    {
                                        if (!City.InMap(i, j)) continue; float B = City.B;
                                        foreach (bool h in new[] { true, false })
                                        {
                                            if (h ? Net.HClosed(i, j) : Net.VClosed(i, j)) continue;
                                            for (float t = 0; t < B; t += 2) foreach (float o in new[] { -3.5f, 0, 3.5f })
                                                {
                                                    float x = h ? i * B + t : i * B + o, z = h ? j * B + o : j * B + t; nL++; var w = Hit(x, z, 1.1f); if (w != null) { bL++; Bad("serit", x, z, w); }
                                                }
                                        }
                                        var f = City.GetBlockInfo(i, j); if (f.kind != City.BlockKind.Normal && f.kind != City.BlockKind.Ave && f.kind != City.BlockKind.Park) continue;
                                        float a = i * B + City.RW + 1.5f, b = j * B + City.RW + 1.5f, L = B - 2 * City.RW - 3;
                                        for (int s = 0; s < 4; s++) for (float t = 0; t <= L; t += .5f)
                                            { float x = s == 0 || s == 2 ? a + t : s == 1 ? a + L : a, z = s == 0 ? b : s == 2 ? b + L : b + t; nP++; var w = Hit(x, z, .22f); if (w != null) { bP++; Bad("yaya", x, z, w); var bk = w.Substring(w.IndexOf(')') + 2).Replace(" h ", "x"); boy[bk] = boy.TryGetValue(bk, out var bq) ? bq + 1 : 1; } }
                                    }
                                foreach (var A in Net.AVE) foreach (var g in A.segs)
                                    {
                                        if (g.ped) continue; int gi = Mathf.FloorToInt(g.ax / City.B), gj = Mathf.FloorToInt(g.az / City.B); if (Mathf.Abs(gi - I) > 3 || Mathf.Abs(gj - J) > 3) continue;
                                        for (float t = 0; t < g.len; t += 2) foreach (float o in new[] { -3.5f, 0, 3.5f }) { float x = g.ax + g.dx * t + g.nx * o, z = g.az + g.dz * t + g.nz * o; nL++; var w = Hit(x, z, 1.1f); if (w != null) { bL++; Bad("cadde", x, z, w); } }
                                    }
                                foreach (var P in routes) for (int k = 0; k < P.Length / 2; k++)
                                    {
                                        int q = (k + 1) % (P.Length / 2); float ax = P[k * 2], az = P[k * 2 + 1], bx = P[q * 2], bz = P[q * 2 + 1], l = CityMath.Hypot(bx - ax, bz - az);
                                        for (float t = 0; t < l; t += 2) { float x = Mathf.Lerp(ax, bx, t / l), z = Mathf.Lerp(az, bz, t / l); if (Mathf.Abs(Mathf.FloorToInt(x / City.B) - I) > 3 || Mathf.Abs(Mathf.FloorToInt(z / City.B) - J) > 3) continue; nR++; var w = Hit(x, z, 1.35f); if (w != null) { bR++; Bad("hat", x, z, w); } }
                                    }
                                Pl.x = (I + .5f) * City.B; Pl.z = (J + .5f) * City.B;
                            }, .02f);
                        }
                    Do(() =>
                    {
                        Log($"ESYA SONUC: serit {bL}/{nL}, otobus hatti {bR}/{nR}, yaya cizgisi {bP}/{nP} | park eden araba {ChunkManager.CarN}");
                        Log($"ESYA kurulum: {nB} blok, ortalama {ms / Mathf.Max(1, nB):F2} ms, en cok {worst:F1} ms; kose/blok: esya {vE / (nM + 1)}, ufak+yazi {vP / (nM + 1)}, toplam {vAll / (nM + 1)}"); Log($"ESYA isaret+yol: {ChunkManager.MarkTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Mathf.Max(1, ChunkManager.MarkN):F2} ms/blok"); Log("ESYA yaya kutu boylari: " + string.Join(" ", boy.OrderByDescending(k => k.Value).Take(24).Select(k => k.Key + "=" + k.Value)));
                    }, .5f);
                    return;
                }
                // derlenmemiş varyant camgöbeği yer tutucuyla çizilir: her görüntüden önce derlemenin bitmesi beklenir
                void Ready() { Do(() => { }, .35f); Until("gölgelendirici", () => !ShaderUtil.anythingCompiling, 40); Do(() => { }, .35f); }
                foreach (var (n, tod, cx, cy, cz, tx, ty, tz) in new[] {
                    ("es00_goz", .25f, 80f, 1.8f, 2f, 100f, 1f, 9f), ("es01_goz2", .25f, 129f, 1.8f, 72f, 134f, .9f, 95f), ("es02_ust", .25f, 96f, 9f, -6f, 104f, 0f, 6f), ("es03_orta", .25f, 180f, 16f, 120f, 230f, 0f, 175f),
                    ("es04_banliyo", .25f, -1100f, 1.8f, 1150f, -1080f, 1f, 1158f), ("es05_kavsak", .25f, 112f, 7f, 112f, 131f, 0f, 131f), ("es06_yer", .25f, 101f, 1.1f, 3f, 104f, 0f, 6f), ("es07_yol", .33f, 126.5f, 1.5f, 12f, 124f, .7f, 45f),
                    ("es08_kaldirim", .33f, 136.6f, 1.7f, 10f, 136f, 1.1f, 40f), ("es09_merkez", .33f, 455f, 1.8f, -140f, 452f, 2f, -100f), ("es10_uzak", .33f, 128f, 3f, 10f, 128f, 1f, 80f),
                    ("es11_gece", .72f, 126.5f, 1.7f, 12f, 124f, 1.2f, 45f), ("es12_gece2", .72f, 455f, 1.8f, -140f, 452f, 2f, -100f), ("es13_gecekaldirim", .72f, 136.6f, 1.7f, 10f, 136f, 1.3f, 40f) })
                { Do(() => { Teleport(tx, tz, 0, .3f, 9); Clock.tod = tod; FreeCam(cx, cy, cz, tx, ty, tz); }, .3f); Ready(); Shot(n, .15f); }
                foreach (var nm in new[] { "Brixton Road", "Regent Street", "Clapham Road" })
                {
                    var A = Net.AVE.Find(a => a.name == nm); if (A == null) continue; var q = A.segs[Mathf.Max(0, A.segs.Count / 2 - 5)];
                    Do(() => { Teleport(q.ax, q.az, 0, .3f, 9); Clock.tod = .3f; FreeCam(q.ax + q.nx * 8.6f, 1.9f, q.az + q.nz * 8.6f, q.ax + q.dx * 20 + q.nx * 6, 1.3f, q.az + q.dz * 20 + q.nz * 6); }, 2f); Shot("es20_" + nm.Replace(' ', '_'), .2f);
                    Do(() => FreeCam(q.ax - q.dx * 6, 9, q.az - q.dz * 6, q.ax + q.dx * 18, 0, q.az + q.dz * 18), .4f); Shot("es21_" + nm.Replace(' ', '_'), .2f);
                }
                // çarşı kenarları: sıra ev ve kule tabanı dükkânları, gündüz ve gece
                {
                    int got = 0; bool lo = false, hi = false;
                    for (int r = 0; r < 12 && got < 2; r++) for (int i = -r; i <= r && got < 2; i++) for (int j = -r; j <= r && got < 2; j++)
                            {
                                if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != r) continue; var f = City.GetBlockInfo(i, j); float d = City.District(i, j);
                                if (f.kind != City.BlockKind.Normal || f.shop != null || f.park || ChunkManager.Suburb(i, j) || Net.VClosed(i, j) || !ChunkManager.ShopSide(i, j, 2, d) || City.Irr(i, j) > .3f || Metro.CutsAt(i, j) != null) continue;
                                if (d > .62f ? hi : lo) continue; if (d > .62f) hi = true; else lo = true;
                                float X = i * City.B, Z = j * City.B; string t = d > .62f ? "kule" : "ev"; got++;
                                foreach (var (tag, tod) in new[] { ("gun", .3f), ("gece", .72f) })
                                {
                                    Do(() => { Teleport(X - 3, Z + 50, 0, .3f, 9); Clock.tod = tod; FreeCam(X + 1, 1.8f, Z + 14, X + 10, 1.9f, Z + 25); Log($"carsi {t} {X:F0},{Z:F0}"); }, .3f); Ready(); Shot($"es25_{t}_{tag}", .15f);
                                    Do(() => FreeCam(X + 8.4f, 1.8f, Z + 12, X + 9f, 1.7f, Z + 32), .2f); Ready(); Shot($"es26_{t}_{tag}", .15f);
                                }
                            }
                }
                // en yakın park etmiş arabaya bak
                Do(() => { Teleport(131, 96, 0, .3f, 9); Clock.tod = .3f; }, 2f);
                Do(() => { Col best = null; float bd = 1e9f; foreach (var c in ChunkManager.I.NearCols(131, 96)) if (Mathf.Abs(c.hd - 1.98f) < .5f && c.hw > .85f && c.hw < 1 && c.h < 2.2f) { float d = CityMath.Hypot(c.cx - 131, c.cz - 96); if (d < bd) { bd = d; best = c; } }
                    if (best != null) { float ux = best.c, uz = -best.s, fx = best.s, fz = best.c; float sx = Mathf.Abs(ux) > .5f ? Mathf.Sign(131 - best.cx) : 0; Log($"araba ({best.cx:F1},{best.cz:F1})"); FreeCam(best.cx - ux * 3.6f + fx * 3.4f, 1.6f, best.cz - uz * 3.6f + fz * 3.4f, best.cx, .7f, best.cz); } }, .6f); Shot("es30_araba", .2f);
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "kivrim")
            {
                // kıvrımlı caddeler (Tools/curve_avenues.js): şehrin tamamı karo karo kurulur; cadde asfaltına düşen çarpışma kutusu, su,
                // ek simge yapıların yerleri, blok kurulum süresi; sonra havadan/sokaktan görüntüler ve harita
                int bad = 0, nPt = 0, nBlk = 0; double ms = 0, worst = 0; var badBy = new Dictionary<string, int>(); const int T = 7;
                for (int ti = City.XI0 + 3; ti < City.XI1 + 3; ti += T) for (int tj = City.ZJ0 + 3; tj < City.ZJ1 + 3; tj += T)
                    {
                        int I = ti, J = tj;
                        Do(() =>
                        {
                            for (int i = I - 3; i <= I + 3; i++) for (int j = J - 3; j <= J + 3; j++)
                                    if (City.InMap(i, j) && Net.AveIn(i, j) != null) { var sw = System.Diagnostics.Stopwatch.StartNew(); ChunkManager.I.RebuildHash(i, j); double e = sw.Elapsed.TotalMilliseconds; ms += e; nBlk++; worst = Math.Max(worst, e); }
                            Pl.x = (I + .5f) * City.B; Pl.z = (J + .5f) * City.B;
                            foreach (var A in Net.AVE) foreach (var g in A.segs)
                                {
                                    if (g.ped) continue;
                                    for (float t = 0; t < g.len; t += 3) foreach (float o in new[] { -5.5f, -3.5f, 0, 3.5f, 5.5f })
                                        {
                                            float x = g.ax + g.dx * t + g.nx * o, z = g.az + g.dz * t + g.nz * o;
                                            if (Mathf.FloorToInt(x / City.B) < I - 3 || Mathf.FloorToInt(x / City.B) > I + 3 || Mathf.FloorToInt(z / City.B) < J - 3 || Mathf.FloorToInt(z / City.B) > J + 3) continue;
                                            nPt++; bool hit = City.Water(x, z); string why = "su";
                                            foreach (var c in ChunkManager.I.NearCols(x, z)) if (c.h > .4f && !(c.car && Mathf.Abs(o) > 5) && c.Blocks(0) && c.Contains(x, z, .2f)) { hit = true; why = $"kutu ({c.cx:F1},{c.cz:F1}) {c.hw * 2:F1}×{c.hd * 2:F1} h {c.h:F1}"; break; }
                                            if (hit) { bad++; if (!badBy.ContainsKey(A.name)) Log($"KIVRIM engel: {A.name} ({x:F0},{z:F0}) yanal {o} {why}"); badBy[A.name] = badBy.TryGetValue(A.name, out var n) ? n + 1 : 1; }
                                        }
                                }
                        }, .02f);
                    }
                Do(() =>
                {
                    Log($"KIVRIM: {Net.AVE.Count(a => a.curvy)}/{Net.AVE.Count} kıvrımlı, {nPt} nokta, engelli {bad} ({string.Join(", ", badBy.Select(k => k.Key + " " + k.Value))})");
                    Log($"KIVRIM kurulum: {nBlk} cadde bloğu, ortalama {ms / Mathf.Max(1, nBlk):F2} ms, en çok {worst:F1} ms");
                    Log("KIVRIM simgeler: " + string.Join(" ", City.LM.Where(k => k.Value[0] == 'x').OrderBy(k => k.Value).Select(k => $"{k.Value}@{k.Key.Item1},{k.Key.Item2}")));
                }, .5f);
                foreach (var nm in new[] { "Brixton Road", "Clapham Road", "Denmark Hill", "Edgware Road", "Regent Street", "Stanstead Road", "Denmark Terrace" })
                {
                    var A = Net.AVE.Find(a => a.name == nm); if (A == null) continue; var m = A.segs[A.segs.Count / 2]; var q = A.segs[Mathf.Max(0, A.segs.Count / 2 - 5)];
                    Do(() => { Teleport(m.ax, m.az, 0, .3f, 9); Clock.tod = .25f; FreeCam(m.ax + 40, 130, m.az + 110, m.ax, 0, m.az); }, 1.6f); Shot("kvr_hava_" + nm.Replace(' ', '_'), .2f);
                    Do(() => FreeCam(q.ax, 3.2f, q.az, q.ax + q.dx * 20, 2.4f, q.az + q.dz * 20), .5f); Shot("kvr_yer_" + nm.Replace(' ', '_'), .2f);
                }
                Do(() => { Rig.enabled = true; Teleport(-200, 900, 0, .3f, 9); Object.FindAnyObjectByType<CityMap>().OpenMap(); }, 1.5f); Shot("kvr_harita", .2f);
                return;
            }
            if (scen == "cikmaz")
            {
                // çıkmaz sokaklar: tek kolu açık düğümler (ızgara kolları + cadde uçları; içinden cadde geçen düğüm bağlı sayılır).
                // Onarım önerisi: kaldırılan (yalnız REM listesi yüzünden kapalı) komşu parçayı aç; iki yanındaki blok sıradan/cadde
                // bloğu olmalı (simge yapı, park, Common değil), simge yapı çarpışma kutusuna değmemeli. Sonuç C# listesi olarak yazılır.
                CityMap M() => Object.FindAnyObjectByType<CityMap>();
                var F = typeof(CityMap).GetField("s", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Do(() => Teleport(8.5f, 32, 0, .3f, 9), 2);
                Do(() =>
                {
                    var xH = new HashSet<(int, int)>(); var xV = new HashSet<(int, int)>();
                    bool Ho(int i, int j) => !Net.HClosed(i, j) || xH.Contains((i, j));
                    bool Vo(int i, int j) => !Net.VClosed(i, j) || xV.Contains((i, j));
                    int Deg(int I, int J)
                    {
                        int d = (Ho(I, J) ? 1 : 0) + (Ho(I - 1, J) ? 1 : 0) + (Vo(I, J) ? 1 : 0) + (Vo(I, J - 1) ? 1 : 0);
                        if (Net.AVN.TryGetValue((I, J), out var l)) d += l.Count; else if (Net.OnAveRoad(I * City.B, J * City.B)) d += 2;
                        if (Net.RbAt(I, J) != null) d += 4;
                        foreach (var L in Traffic.LINKS) if (L.I == I && L.J == J) d++;
                        return d;
                    }
                    var info = JsonUtility.FromJson<LmInfo>(Resources.Load<TextAsset>("Landmarks/LandmarkInfo").text);
                    bool BlkOk(int i, int j)
                    {
                        var b = City.GetBlockInfo(i, j);
                        return (b.kind == City.BlockKind.Normal || b.kind == City.BlockKind.Ave) && !ChunkManager.InCommon(i, j) && !Net.CAMB.Contains((i, j));
                    }
                    bool LmHit(float x0, float z0, float x1, float z1)
                    {
                        foreach (var c in info.cols)
                        {
                            if (c.h < .6f) continue;
                            float a0 = c.r > 0 ? c.cx - c.r : c.x0, a1 = c.r > 0 ? c.cx + c.r : c.x1, b0 = c.r > 0 ? c.cz - c.r : c.z0, b1 = c.r > 0 ? c.cz + c.r : c.z1;
                            if (a1 > x0 && a0 < x1 && b1 > z0 && b0 < z1) return true;
                        }
                        return false;
                    }
                    bool Can(bool h, int i, int j) => h
                        ? Net.RemOnlyH(i, j) && BlkOk(i, j) && BlkOk(i, j - 1) && !LmHit(i * City.B, j * City.B - City.RW, (i + 1) * City.B, j * City.B + City.RW)
                        : Net.RemOnlyV(i, j) && BlkOk(i, j) && BlkOk(i - 1, j) && !LmHit(i * City.B - City.RW, j * City.B, i * City.B + City.RW, (j + 1) * City.B);
                    List<(int, int)> Dead()
                    {
                        var l = new List<(int, int)>();
                        for (int I = City.XI0; I <= City.XI1; I++) for (int J = City.ZJ0; J <= City.ZJ1; J++) if (Deg(I, J) == 1) l.Add((I, J));
                        return l;
                    }
                    var d0 = Dead();
                    Log($"çıkmaz düğüm (önce): {d0.Count}: " + string.Join(" ", d0.Select(p => $"({p.Item1},{p.Item2})")));
                    for (int pass = 0; pass < 4; pass++)
                    {
                        int fixedN = 0;
                        foreach (var (I, J) in Dead())
                        {
                            if (Deg(I, J) != 1) continue;
                            // açık kol yönü (düz devam tercih edilir)
                            int ox = Ho(I, J) ? 1 : Ho(I - 1, J) ? -1 : 0, oz = Vo(I, J) ? 1 : Vo(I, J - 1) ? -1 : 0;
                            (bool h, int i, int j, int nI, int nJ, int dx, int dz)[] arms = {
                                (true, I, J, I + 1, J, 1, 0), (true, I - 1, J, I - 1, J, -1, 0), (false, I, J, I, J + 1, 0, 1), (false, I, J - 1, I, J - 1, 0, -1) };
                            float best = -1; int bk = -1;
                            for (int k = 0; k < 4; k++)
                            {
                                var a = arms[k];
                                if ((a.h ? Ho(a.i, a.j) : Vo(a.i, a.j)) || !Can(a.h, a.i, a.j)) continue;
                                int nd = Deg(a.nI, a.nJ);
                                float sc = (nd >= 1 ? 10 : pass >= 2 ? 1 : -1) + (a.dx == -ox && a.dz == -oz ? 2 : 0) + (nd >= 3 ? 1 : 0);
                                if (sc > best) { best = sc; bk = k; }
                            }
                            if (bk < 0 || best < 0) continue;
                            var A = arms[bk]; (A.h ? xH : xV).Add((A.i, A.j)); fixedN++;
                        }
                        Log($"geçiş {pass}: {fixedN} parça açıldı");
                        if (fixedN == 0) break;
                    }
                    var d1 = Dead();
                    Log($"çıkmaz düğüm (sonra): {d1.Count}: " + string.Join(" ", d1.Select(p => $"({p.Item1},{p.Item2})")));
                    Log("OPENH " + xH.Count + ": " + string.Join(", ", xH.OrderBy(p => p.Item1).ThenBy(p => p.Item2).Select(p => $"({p.Item1}, {p.Item2})")));
                    Log("OPENV " + xV.Count + ": " + string.Join(", ", xV.OrderBy(p => p.Item1).ThenBy(p => p.Item2).Select(p => $"({p.Item1}, {p.Item2})")));
                }, 1);
                // Putney / Roehampton (kullanıcının gördüğü bölge) haritada
                Do(() => { Teleport(-1250, 1250, 0, .3f, 9); M().OpenMap(); F.SetValue(M(), (float)F.GetValue(M()) * 1.3f); }, 2);
                Shot("cikmaz_putney");
                Do(() => { M().CloseMap(); Teleport(-600, 1700, 0, .3f, 9); M().OpenMap(); F.SetValue(M(), (float)F.GetValue(M()) * 1.3f); }, 2);
                Shot("cikmaz_brixton");
                Do(() => { M().CloseMap(); Teleport(300, -500, 0, .3f, 9); M().OpenMap(); F.SetValue(M(), (float)F.GetValue(M()) * 1.3f); }, 2);
                Shot("cikmaz_kuzey");
                Do(() => M().CloseMap(), 1);
                // açılan parçalardan birkaçı yukarıdan (mews binası kalktı, yol ve kaldırım düzgün mü)
                foreach (var (n, x, z) in new[] { ("cikmaz_3d_putney", -1120f, 1152f), ("cikmaz_3d_brixton", -256f, 1312f), ("cikmaz_3d_dogu", 1376f, 1472f) })
                {
                    Do(() => { Teleport(x, z + 20, 0, .3f, 9); FreeCam(x, 55, z + 40, x, 0, z); }, 2);
                    Shot(n);
                }
                Do(() => Rig.enabled = true);
                return;
            }
            if (scen == "roundel")
            {
                // katı roundel'ler: { x, z, yön x, yön z } — Underground, Overground, DLR, National Rail
                float[][] rs = { new[] { -164.4f, 310f, -1f, 0f }, new[] { -1616.1f, -522.2f, 1f, 0f }, new[] { 486.3f, 309.8f, 1f, 0f }, new[] { 423.5f, 629.8f, 1f, 0f } };
                for (int k = 0; k < rs.Length; k++)
                {
                    var r = rs[k]; float fx = r[2], fz = r[3], rx = -fz, rz = fx;
                    Do(() => { Teleport(r[0] + fx * 6, r[1] + fz * 6, 0, .3f, 8); FreeCam(r[0] + fx * 4.5f + rx * 1.5f, 3.2f, r[1] + fz * 4.5f + rz * 1.5f, r[0], 3.8f, r[1]); }, 2);
                    Shot("roundel" + k + "_on");
                    Do(() => FreeCam(r[0] - fx * .6f + rx * 2.6f, 3.6f, r[1] - fz * .6f + rz * 2.6f, r[0], 4f, r[1]), 1);
                    Shot("roundel" + k + "_yan");
                    Do(() => FreeCam(r[0] - fx * 4f - rx * 1f, 3.3f, r[1] - fz * 4f - rz * 1f, r[0], 3.9f, r[1]), 1);
                    Shot("roundel" + k + "_arka");
                }
                return;
            }
            if (scen == "simge")
            {
                // { oyuncu x, z,  kamera x, y, z,  bakılan x, y, z } (şehir koordinatı); kamera serbest
                float[][] lm = {
                    new[]{ -150f, 420f,  -95f, 22f, 452f,   -168f, 32f, 362f },    // Big Ben + Parlamento
                    new[]{ -96f, 560f,   -40f, 18f, 690f,   -96f, 35f, 592f },     // London Eye
                    new[]{ 416f, 640f,   300f, 55f, 520f,   416f, 75f, 672f },     // Shard
                    new[]{ 480f, -60f,   410f, 30f, -10f,   480f, 40f, -96f },     // Gherkin
                    new[]{ 470f, 560f,   440f, 22f, 640f,   512f, 25f, 570f },     // Tower Bridge
                    new[]{ 960f, 650f,   860f, 70f, 520f,   975f, 60f, 640f },     // Canary Wharf
                    new[]{ 224f, -928f,  150f, 60f, -840f,  224f, 5f, -928f },     // Emirates Stadyumu
                    new[]{ -1312f, -992f, -1220f, 70f, -880f, -1312f, 15f, -992f },// Wembley
                    new[]{ -1598f, 1322f, -1580f, 6f, 1300f, -1598f, 1f, 1322f },  // Richmond Park geyikleri
                };
                for (int k = 0; k < lm.Length; k++)
                {
                    var s = lm[k];
                    Do(() => { Teleport(s[0], s[1], 0, .3f, 8); Rig.enabled = false; var c = Camera.main.transform; c.position = Ct.W(s[2], s[3], s[4]); c.LookAt(Ct.W(s[5], s[6], s[7])); }, 2f);
                    Do(() => Log($"çevre çarpışma sayısı: {ChunkManager.I.NearCols(s[0], s[1]).Count}"));
                    Shot("simge" + k);
                }
                return;
            }
            float[][] spots = {
                new[]{ 8.5f, 32f, 0f, .3f, 8f },          // başlangıç (ev önü)
                new[]{ 64f, 806f, 3.4f, .7f, 22f },       // Elephant & Castle göbeği
                new[]{ -205f, -170f, 2.6f, .55f, 22f },   // Regent Street (çapraz cadde)
                new[]{ -192f, 470f, 0f, .35f, 22f },      // Westminster Köprüsü
                new[]{ -96f, 128f, 1.57f, .6f, 20f },     // Trafalgar yaya meydanı
            };
            for (int k = 0; k < spots.Length; k++) { var s = spots[k]; Do(() => Teleport(s[0], s[1], s[2], s[3], s[4]), 1.5f); Shot("shot" + k); }
        }

        // ---------- metro binişi (aşama 6b) ----------
        static Autopilot ap;
        static void Go(float u, float v) => ap.pts.Enqueue(() => Pl.hall.F.ToW(u, v));
        static float Run(Hall.Frame F) { float drop = Hall.Y - F.Py; return drop <= 28 ? Mathf.Max(4.5f, drop * 1.6f) : 0; }
        static bool Walked() => ap.Done;
        static string Where() { var p = Pl; return $"durum {p.ms}, ({p.x:F1},{p.y:F2},{p.z:F1}), para {Save.m}"; }

        /// <summary>Salonda sokaktan perona: turnike → yürüyen merdiven ya da asansör → koridor → peron.</summary>
        static void HallDown(string tag)
        {
            Do(() => { var F = Pl.hall.F; Log($"salon: {F.st.name} ({Metro.LINES[F.st.line].name}) peron y={F.Py} {(Run(F) > 0 ? "yürüyen merdiven" : "asansör")}"); Go(-9, F.v0); Go(-14, F.v0 + 1); });
            Until("turnike önü", Walked, 20); Shot(tag + "_turnike", .1f);
            Do(() => { var F = Pl.hall.F; Go(-18, F.v0 + 1); });
            Until("turnikeden geçildi", Walked, 15); Do(() => Log("turnike sonrası " + Where() + ", ödendi " + Pl.paid));
            Do(() =>
            {
                var F = Pl.hall.F; float run = Run(F);
                if (run > 0) { float ub = -30 - run; Go(-29.2f, F.E0 + 1); Go(ub - 1.5f, F.E0 + 1); Go(ub - 1.5f, 1.5f); Go(0, 1.5f); Go(0, -.4f); }
                else { Go(-29.2f, F.E0 + 1.85f); Go(-32, F.E0 + 1.85f); }
            });
            Until("aşağı inildi ya da asansöre binildi", () => Walked() || Pl.ms != "hall", 40);
            Do(() => { if (Pl.ms == "hall" && Pl.hall.lift != null) Log("asansörde: " + Where()); });
            Until("asansör alt katta", () => Pl.ms != "hall" || Pl.hall.lift == null || (Mathf.Abs(Pl.hall.lift.y - Pl.hall.lift.bot) < .01f && Pl.y < Hall.Y - .5f), 40);
            Do(() => { if (Pl.ms == "hall" && Pl.hall.lift != null) { Shot2(tag + "_asansor"); Go(-28, 1.5f); Go(0, 1.5f); Go(0, -.4f); } });
            Until("perona çıkıldı", () => Pl.ms == "platform", 40);
            Do(() =>
            {
                Log("peron: " + Where()); var A = Metro.ACC[Pl.acc]; var st = Metro.STN[A.st];
                // çıkış kapısının önünden ayrıl: perondan trenin ortasına doğru yürü
                float al = A.al * .5f, pe = st.pc + .3f; var to = new Vector2(st.x + st.dir.x * al + A.sv.x * pe, st.z + st.dir.z * al + A.sv.z * pe);
                ap.pts.Enqueue(() => to);
            });
            Until("peronda yürüdü", Walked, 15);
            Do(() => { var A = Metro.ACC[Pl.acc]; var st = Metro.STN[A.st]; Rig.yaw = Mathf.Atan2(A.sv.x * 2 + st.dir.x, A.sv.z * 2 + st.dir.z); Rig.pitch = .2f; Log("istem: " + Pl.Interaction().text); }, 1f);
        }
        /// <summary>Perondan sokağa: sarı kapı → koridor → yukarı → turnike → merdiven.</summary>
        static void HallUp()
        {
            Do(() =>
            {
                var F = Pl.hall.F; float run = Run(F); Log($"dönüş salonu: {F.st.name} {(run > 0 ? "yürüyen merdiven" : "asansör")}");
                if (run > 0) { float ub = -30 - run; Go(0, 1.5f); Go(ub - 1.5f, 1.5f); Go(ub - 1.5f, F.E0 + 2.8f); Go(-29.2f, F.E0 + 2.8f); }
                else { Go(0, 1.5f); Go(-28, 1.5f); Go(-32, F.E0 + 1.85f); }
            });
            Until("yukarı çıkış yolu", Walked, 40);
            Until("asansör üst katta", () => Pl.hall.lift == null || (Mathf.Abs(Pl.hall.lift.y - Pl.hall.lift.top) < .01f && Pl.y > Hall.Y - .5f), 40);
            Do(() => { var F = Pl.hall.F; Log("bilet salonu katında: " + Where()); Go(-29, F.E0 + 1.85f); Go(-18, F.v0 + 1); Go(-14, F.v0 + 1); Go(-9, F.v0); Go(2, F.v0); });
            Until("sokağa çıkıldı", () => Pl.ms == "none", 40);
            Do(() => Log("sokak: " + Where() + " yerde " + Pl.ground));
        }
        static void Shot2(string n) { Log(n); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, n + ".png")); }

        // ---------- ev, sinema, bar, otobüs (aşama 6c) ----------
        static void StartAp() => Do(() => { if (!Pl.GetComponent<Autopilot>()) ap = Pl.gameObject.AddComponent<Autopilot>(); else ap = Pl.GetComponent<Autopilot>(); });
        static void Walk(params Vector2[] p) => Do(() => { foreach (var q in p) { var v = q; ap.pts.Enqueue(() => v); } });
        /// <summary>E'ye bas: istem beklenen metni içeriyorsa işini yap, yoksa günlüğe HATA yaz.</summary>
        static void Press(string expect, float wait = 1)
        {
            Do(() =>
            {
                var it = Pl.Interaction();
                if (it.fn != null && it.text != null && it.text.Contains(expect)) { Log($"E: \"{it.text}\""); it.fn(); }
                else Log($"HATA: \"{expect}\" istemi yok, istem: \"{it.text}\" · {Where()}");
            }, wait);
        }

        static void Ev()
        {
            StartAp();
            Do(() => Teleport(11.5f, 32, -Mathf.PI / 2, .3f, 6), 2);
            Walk(new Vector2(14.4f, 32)); Until("kapının önü", Walked, 10);
            Shot("ev0_kapi", .1f);
            Press("evine gir", 1.5f);
            Do(() => Log("evde: " + Where()));
            Shot("ev1_ic", .1f);
            Walk(new Vector2(24, 32), new Vector2(26.05f, 35.6f)); Until("yatağın yanı", Walked, 12);
            Do(() => { Rig.yaw = -2.2f; Rig.pitch = .5f; Log("saat önce " + Clock.Text); }, .6f);
            Press("uyu"); Do(() => Log("saat sonra " + Clock.Text));
            Shot("ev2_yatak", .1f);
            Walk(new Vector2(22, 32), new Vector2(18.5f, 32)); Until("iç kapı", Walked, 12);
            Press("dışarı çık", 1.5f); Do(() => Log("dışarıda: " + Where()));
            Shot("ev3_disari", .1f);
        }

        static void Sinema()
        {
            Interiors.Seat seat = null;
            StartAp();
            Do(() => Teleport(183, 1952, Mathf.PI / 2, .25f, 7), 2.5f);
            Walk(new Vector2(180, 1952)); Until("sinema kapısı", Walked, 10);
            Shot("sinema0_dis", .1f);
            Press("içeri gir", 2);
            Do(() => { Log("fuaye: " + Where()); Rig.yaw = Mathf.PI / 2 + .5f; Rig.pitch = .25f; }, .5f);
            Shot("sinema1_fuaye", .1f);
            // biletsiz salona geçmeye çalış: geçememeli
            Walk(new Vector2(158, 1952)); Do(() => { }, 4);
            Do(() => { Log($"biletsiz: x={Pl.x:F2} (sınır {Interiors.Cine.fx + .9f:F2}), istem: {Pl.Interaction().text}"); ap.pts.Clear(); });
            Walk(new Vector2(163, 1946), new Vector2(163, 1937), new Vector2(167.5f, 1935.2f)); Until("büfe", Walked, 15);
            Press("Bilet"); Do(() => Log("menü: " + Hud.Menu), .3f);
            Shot("sinema2_menu", .1f);
            Do(() => { float m0 = Save.m; Cinema.Buy(0); Hud.CloseMenu(); Log($"bilet: {Cinema.ticket}, para {m0} → {Save.m}"); }, .5f);
            // salona geç, 4. sıranın boş bir koltuğu
            Do(() =>
            {
                var C = Interiors.Cine; float c = C.tx + 3 * C.tw + 1.35f;
                foreach (var S in C.seats) if (!S.taken && Mathf.Abs(S.x - (c - .05f)) < .01f && S.z > 1944 && S.z < 1951) { seat = S; break; }
                Log($"hedef koltuk ({seat.x:F2},{seat.z:F2})");
                var sx = seat.x - .95f; var sz = seat.z;
                foreach (var v in new[] { new Vector2(163, 1937), new Vector2(163, 1952), new Vector2(156, 1952), new Vector2(sx, 1952), new Vector2(sx, sz) }) { var q = v; ap.pts.Enqueue(() => q); }
            });
            Until("koltuğun yanı", Walked, 25);
            Do(() => { Rig.yaw = Mathf.PI / 2; Rig.pitch = .2f; Log("salonda: " + Where()); }, .5f);
            Shot("sinema3_salon", .1f);
            Press("koltuğa otur", 1);
            Do(() => Log($"oturdu: {Pl.sit != null}, film: {Cinema.Showing}"), 2);
            Shot("sinema4_jenerik", .1f);
            Do(() => { }, 6); Shot("sinema5_film", .1f);
            Do(() => Log("saat önce " + Clock.Text));
            Press("sonuna kadar izle", 1.5f);
            Shot("sinema6_perde", .1f);
            Do(() => { }, 4);
            Do(() => Log($"film bitti: saat {Clock.Text}, bilet {Cinema.ticket}, oynuyor {Cinema.Showing}"));
            Press("kalk", .5f);
            Do(() => Log("kalktı: " + Where()));
            Do(() => { foreach (var v in new[] { new Vector2(Pl.x, 1952), new Vector2(165, 1952), new Vector2(173.5f, 1952) }) { var q = v; ap.pts.Enqueue(() => q); } });
            Until("çıkış kapısı", Walked, 25);
            Press("dışarı çık", 1.5f); Do(() => Log("dışarıda: " + Where()));
            Shot("sinema7_disari", .1f);
        }

        static void Bar()
        {
            Interiors.Seat S = null;
            StartAp();
            Do(() =>
            {
                foreach (var s in Interiors.Bars) if (!s.taken && s.bar != "Camden Market") { S = s; break; }
                float x = S.x - Mathf.Sin(S.face) * .9f, z = S.z - Mathf.Cos(S.face) * .9f;
                Teleport(x, z, S.face + Mathf.PI, .3f, 6); Pl.y = Net.GY(x, z);
                Log($"bar: {S.bar} koltuk ({S.x:F1},{S.z:F1}) y {S.y}, bar içinde {Interiors.InBar(x, z)}");
            }, 2.5f);
            Shot("bar0_ayakta", .1f);
            Press("otur ·", 1);
            Do(() => Log($"oturdu: {Pl.sit != null} ({Pl.x:F1},{Pl.y:F2},{Pl.z:F1}), istem: {Pl.Interaction().text}"));
            Shot("bar1_oturdu", .1f);
            Do(() => { var q = new Vector2(Pl.x - Mathf.Sin(S.face) * 3, Pl.z - Mathf.Cos(S.face) * 3); ap.pts.Enqueue(() => q); }, 1);
            Do(() => { ap.pts.Clear(); Log($"yürüyünce kalktı: {Pl.sit == null}, {Where()}"); });
        }

        static void Otobus()
        {
            Car B = null; int cur0 = -1;
            Until("durakta bekleyen otobüs", () => { foreach (var c in Traffic.buses) if (c.dw > 4) { B = c; return true; } return false; }, 60);
            Do(() =>
            {
                float s = Mathf.Sin(B.h), k = Mathf.Cos(B.h);
                Teleport(B.x + 3 * k + .3f * s, B.z - 3 * s + .3f * k, B.h + Mathf.PI / 2, .25f, 6);
                Log($"otobüs {Traffic.BLINES[B.li].no}: bekleme {B.dw:F1} sn, para {Save.m}");
            }, .5f);
            Shot("otobus0_durak", .1f);
            Press("otobüsüne bin", 1);
            Do(() => { Log("bindi: " + Where() + $", kat {Pl.deck}"); cur0 = B.cur; });
            Shot("otobus1_ici", .1f);
            Do(() => { Pl.rx = .2f; Pl.rz = -2.7f; }, .3f);
            Press("üst kata çık", .6f);
            Do(() => { Rig.yaw = Mathf.PI; Rig.pitch = .05f; }, .3f);
            Shot("otobus2_ust", .1f);
            Do(() => { foreach (var s in BusInterior.seats) if (s.deck == 1 && s.z > -1.5f) { Pl.rx = s.x * .5f; Pl.rz = s.z; break; } }, .3f);
            Press("koltuğa otur", 1);
            Do(() => Log($"oturdu: {Pl.bseat != null}, istem: {Pl.Interaction().text}"));
            Until("otobüs kalktı", () => B.dw <= 0 && B.sp > 2, 30);
            Shot("otobus3_yolda", .1f);
            Until("sonraki durak", () => B.dw > .5f && B.cur != cur0, 150);
            Do(() => Log("durakta: " + Pl.Interaction().text));
            Press("kalk", .3f);
            Do(() => { Pl.rx = 0; Pl.rz = -2.7f; }, .3f);
            Press("alt kata in", .3f);
            Do(() => { Pl.rx = .8f; Pl.rz = .3f; }, .3f);
            Press("in ·", 1.5f);
            Do(() => Log($"indi: {Where()}, otobüs gövdesi görünür {B.body.gameObject.activeSelf}"));
            Do(() =>
            {
                var cam = Camera.main; var ct = cam.transform;
                Log($"kamera: konum {ct.position}, ileri {ct.forward}, arka plan {cam.backgroundColor}, maske {cam.cullingMask}, sis {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance} {RenderSettings.fogColor}, ortam {RenderSettings.ambientSkyColor}, kahraman {Pl.hero.g.activeSelf} {Pl.hero.g.transform.position}, rig {Rig.enabled} yaw {Rig.yaw} pitch {Rig.pitch}");
            });
            Do(RayLog);
            Shot("otobus4_indi", .1f);
            Do(() => { Rig.yaw += Mathf.PI; }, 1); Shot("otobus5_ters", .1f);
            Do(() => { Rig.yaw += Mathf.PI / 2; Rig.dist = 4; }, 1); Shot("otobus6_yan", .1f);
            Do(RayLog);
        }

        /// <summary>Kameranın önündeki (6 m) ve içinde kaldığı görünür nesneleri günlüğe yaz.</summary>
        static void RayLog()
        {
            var cam = Camera.main; var ray = new Ray(cam.transform.position, cam.transform.forward); var hits = new List<string>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || (cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                if (r.bounds.IntersectRay(ray, out float d) && d < 6) hits.Add($"{r.name}/{r.transform.parent?.name} d={d:F2} b={r.bounds.size}");
                else if (r.bounds.Contains(cam.transform.position)) hits.Add($"İÇİNDE {r.name}/{r.transform.parent?.name} b={r.bounds.size}");
            }
            Log("kamera önü: " + string.Join(" | ", hits));
        }

        static void Binis(bool lift)
        {
            int ai = -1;
            Do(() =>
            {
                ap = Pl.gameObject.AddComponent<Autopilot>();
                // kaldırımdaki (bina olmayan) bir giriş; treni çok beklememek için ~35 sn sonra tren gelecek olanı seç
                float best = 1e9f;
                for (int i = 0; i < Metro.ACC.Length; i++)
                {
                    var A = Metro.ACC[i]; if (A.over || A.bld) continue; bool isLift = Hall.Y - Metro.STN[A.st].y > 28; if (isLift != lift) continue;
                    float e = Metro.I.Eta(i), sc = e < 35 ? 1000 + e : e - 35; if (sc < best) { best = sc; ai = i; }
                }
                var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir;
                Teleport(Ac.kx + D.x * 4, Ac.kz + D.z * 4, Mathf.Atan2(D.x, D.z), .35f, 6);
                Log($"giriş: {Metro.STN[Ac.st].name} {Ac.lbl} ({Metro.LINES[Metro.STN[Ac.st].line].name}), tren ~{Metro.I.Eta(ai)} sn");
            }, 2.5f);
            Shot("binis0_giris", .1f);
            Do(() => { var Ac = Metro.ACC[ai]; var D = Metro.STN[Ac.st].dir; ap.pts.Enqueue(() => new Vector2(Ac.kx - D.x * 2, Ac.kz - D.z * 2)); });
            Until("merdivenden salona inildi", () => Pl.ms == "hall", 15);
            HallDown("binis1");
            if (lift) { Shot("asansor_peron"); return; }
            Shot("binis2_peron", .1f);
            Until("tren geldi, kapılar açık", () => Pl.Interaction().fn != null && Pl.Interaction().text.Contains("board"), 150);
            Do(() => { Log("istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log("bindi: " + Where()); }, 1f);
            Shot("binis3_vagon", .1f);
            Until("tren kalktı", () => Pl.train == null || !Pl.train.dwell, 20);
            Do(() => Log("yolda: " + Where() + " hız " + Pl.train.v.ToString("F1")), 3);
            Shot("binis4_yolda", .1f);
            Until("sonraki istasyon, kapılar açık", () => Pl.train != null && Pl.train.dwell && Pl.train.door > .7f, 120);
            Do(() => { Log("istem: " + Pl.Interaction().text); Pl.Interaction().fn?.Invoke(); Log("indi: " + Where()); }, 1.5f);
            Shot("binis5_inildi", .1f);
            Do(() =>
            {
                var A = Metro.ACC[Pl.acc]; var st = Metro.STN[A.st]; float al = A.pu, pe = st.pc + .5f;
                Pl.x = st.x + st.dir.x * al + A.sv.x * pe; Pl.z = st.z + st.dir.z * al + A.sv.z * pe;
                ap.pts.Enqueue(() => new Vector2(st.x + st.dir.x * al + A.sv.x * (pe + 3), st.z + st.dir.z * al + A.sv.z * (pe + 3)));
            });
            Until("sarı kapıdan salona", () => Pl.ms != "platform", 15);
            Do(() => { ap.pts.Clear(); GameInput.ForceMove = null; Log("çıkış: " + Where()); });
            HallUp();
            Shot("binis6_sokak", .1f);
            // Overground: sokaktan merdivenle perona, sonra geri
            int oi = -1;
            Do(() =>
            {
                oi = Metro.OVA[0] == null ? -1 : Array.IndexOf(Metro.ACC, Metro.OVA[0]); var A = Metro.ACC[oi]; var D = Metro.STN[A.st].dir;
                Teleport(A.kx + D.x * (A.oh + 2), A.kz + D.z * (A.oh + 2), Mathf.Atan2(D.x, D.z), .35f, 6);
                ap.pts.Enqueue(() => new Vector2(A.kx - D.x * (A.oh + 1), A.kz - D.z * (A.oh + 1)));
                Log($"Overground merdiveni: {Metro.STN[A.st].name} oh={A.oh}");
            }, 2f);
            Until("Overground peronuna çıkıldı", () => Pl.ms == "platform", 20);
            Do(() => { ap.pts.Clear(); GameInput.ForceMove = null; Log("Overground peron: " + Where() + " OverNow " + Pl.OverNow); }, 1f);
            Shot("binis7_overground", .1f);
            Do(() =>
            {
                var A = Metro.ACC[Pl.acc]; var st = Metro.STN[A.st]; float al = A.pu, pe = st.pc + .5f;
                Pl.x = st.x + st.dir.x * al + A.sv.x * pe; Pl.z = st.z + st.dir.z * al + A.sv.z * pe;
                ap.pts.Enqueue(() => new Vector2(st.x + st.dir.x * al + A.sv.x * (pe + 3), st.z + st.dir.z * al + A.sv.z * (pe + 3)));
            });
            Until("Overground'dan sokağa", () => Pl.ms == "none", 15);
            Do(() => { ap.pts.Clear(); GameInput.ForceMove = null; Log("sokak: " + Where()); }, 1f);
            Shot("binis8_sokak", .1f);
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling) return;
            // Unity 6.x editörü penceresi odakta değilken oyun döngüsünü durdurabiliyor; test için her adımda zorla ilerlet
            if (EditorApplication.isPlaying)
            {
                // editörün kendi hataları (ör. ilk açılışta arama indeksi) "Error Pause" ile oyunu duraklatabiliyor
                if (EditorApplication.isPaused) { Log("oyun duraklatılmıştı, devam ettiriliyor"); EditorApplication.isPaused = false; }
                if (!Application.runInBackground) Application.runInBackground = true;   // proje ayarı kapalı: odak gidince oyun döngüsü duruyordu
                EditorApplication.QueuePlayerLoopUpdate();
            }
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (SessionState.GetBool("asfaltShotDone", false)) { EditorApplication.Exit(0); return; }
                if (SessionState.GetBool("asfaltShotStarted", false)) return;
                SessionState.SetBool("asfaltShotStarted", true);
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Sehir.unity");
                EditorApplication.EnterPlaymode();
                return;
            }
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (t0 < 0) { Build(); lastTick = EditorApplication.timeSinceStartup; t0 = lastTick + 3; return; }  // ilk açılışta bekle
            if (!Alive(now)) return;
            if (untilFn != null)
            {
                bool ok = false; try { ok = untilFn(); } catch (Exception e) { Debug.LogException(e); ok = true; }
                if (!ok && now < untilEnd) return;
                Log(ok ? $"tamam: {untilWhat}" : $"ZAMAN AŞIMI: {untilWhat} — senaryo durduruldu · {(Pl ? Where() : "")}"); untilFn = null; t0 = now;
                if (!ok) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "zaman_asimi.png")); exitCode = 2; idx = steps.Count - 1; t0 = now + 1; return; }
            }
            if (now < t0) return;
            if (idx >= 0 && idx < steps.Count && steps[idx].wait > 0 && Time.frameCount - stepFrame < MinFrames) return;   // bekleme, oyunun da işlediği bir süre olsun
            idx++;
            if (idx >= steps.Count) { Finish(); return; }
            var st = steps[idx]; stepFrame = Time.frameCount;
            try { st.act?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            if (st.until != null) { untilFn = st.until; untilEnd = now + st.wait; untilWhat = st.what; t0 = now; return; }
            if (st.shot != null)
            {
                Log($"{st.shot}: blok {ChunkManager.I.transform.childCount}, kare {Time.frameCount}, oyun saati {Time.time:F1} sn");
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, st.shot + ".png"));
            }
            t0 = now + st.wait;
        }
    }
}
