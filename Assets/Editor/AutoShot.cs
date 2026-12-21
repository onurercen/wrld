using System;
using System.Collections.Generic;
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
                    Log($"kasket {Pl.hero.hat.gameObject.activeSelf} saç {Pl.hero.hair.gameObject.activeSelf} gözlük {Pl.hero.glasses.gameObject.activeSelf} para {Save.m}");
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
                    Log($"kafe {E.n}: {it.n} ₺{m0 - Save.m}, kafein {Economy.caf} sn, koşu çarpanı {Economy.RunMul}, gösterge '{Economy.BuffText()}'");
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
                    System.IO.Directory.CreateDirectory(sd); Clock.tod = .4f; Teleport(8.5f, 27, 0, .35f, 8);
                    int n = 0;
                    foreach (var f in typeof(Sfx).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                    {
                        if (f.GetValue(null) is AudioClip c) { Sfx.WriteClip(System.IO.Path.Combine(sd, "klip_" + c.name + ".wav"), c); n++; }
                        else if (f.GetValue(null) is AudioClip[] cs) foreach (var c2 in cs) { Sfx.WriteClip(System.IO.Path.Combine(sd, "klip_" + c2.name + ".wav"), c2); n++; }
                    }
                    rec = Camera.main.gameObject.AddComponent<SfxRec>();
                    Log($"ses: {n} klip yazıldı · çıkış {AudioSettings.outputSampleRate} Hz {AudioSettings.speakerMode} · dinleyici ses {AudioListener.volume} duraklı {AudioListener.pause}");
                }, 4);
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
            if (scen == "taksi")
            {
                Car C = null; float m0 = 0;
                void Put(float x, float z) { C.x = x; C.z = z; C.v = 0; C.sp = 0; ChunkManager.I.UpdateChunks(x, z, 200); }
                Do(() => { C = Cars.all.Find(c => c.taxi); m0 = Save.m; Pl.EnterCar(C); Log($"taksiye binildi: {Pl.inCar}"); }, 2.5f);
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
                foreach (var (n, bx, bz) in new[] { ("croydon", 2.5f, 35f), ("fulham_craven", -20f, 12.5f), ("fulham_stamford", -16f, 9.5f), ("putney", -21f, 17.5f), ("wimbledon", -20.5f, 26f) })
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
            if (scen == "ek")
            {
                foreach (var e in ChunkManager.EXTRAS)
                {
                    var E = e; float cx = E.i * City.B + City.B / 2, cz = E.j * City.B + City.B / 2;
                    Do(() =>
                    {
                        Teleport(cx - 40, cz - 40, 0, .3f, 8); FreeCam(cx - 45, 22, cz - 50, cx, 8, cz);
                        var inf = City.GetBlockInfo(E.i, E.j);
                        Log($"{E.name}: blok {inf.kind} {inf.lm}, çevre çarpışma {ChunkManager.I.NearCols(cx, cz).Count}");
                    }, 2.5f);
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
            if (t0 < 0) { Build(); t0 = now + 3; return; }  // ilk açılışta bekle
            if (untilFn != null)
            {
                bool ok = false; try { ok = untilFn(); } catch (Exception e) { Debug.LogException(e); ok = true; }
                if (!ok && now < untilEnd) return;
                Log(ok ? $"tamam: {untilWhat}" : $"ZAMAN AŞIMI: {untilWhat} — senaryo durduruldu · {(Pl ? Where() : "")}"); untilFn = null; t0 = now;
                if (!ok) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "zaman_asimi.png")); idx = steps.Count - 1; t0 = now + 1; return; }
            }
            if (now < t0) return;
            idx++;
            if (idx >= steps.Count) { GameInput.ForceMove = null; SessionState.SetBool("asfaltShotDone", true); EditorApplication.Exit(0); return; }
            var st = steps[idx];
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
