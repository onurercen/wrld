using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir.EditorTools
{
    /// <summary>
    /// Oyuncu direksiyonuyla sürüş (ch_surus) ve GPU/bellek ölçümü (ch_gpu). Sürüş gerçek oyuncu yolundan geçer: PlayerController.UpdateCar, gerçek
    /// çarpışma, gerçek trafik ve takip kamerası; yalnız girdi (GameInput.ForceMove) rotayı izleyen bir sürücüden gelir. GPS yolu hedefe göre her bacakta yeniden kurulur.
    /// </summary>
    public static partial class AutoShot
    {
        static void Drive_()
        {
            var ar = Environment.GetCommandLineArgs(); int half = Array.IndexOf(ar, "-yari") < 0 ? 0 : int.Parse(ar[Array.IndexOf(ar, "-yari") + 1]);
            // hedefler: caddeler boydan boya, sonra her yeni sokağın ortası ve ağzındaki cadde/çevre yolu
            var legs = half == 0
                ? new (string n, float x, float z)[] { ("King's Road doğudan batıya", -950, 512), ("Dovehouse Street", -912, 442), ("King's Road'a çıkış", -800, 445), ("Sydney Street", -829, 420), ("Cale Street", -900, 381), ("çevre yolu batı", -960, 350), ("Manresa Road", -897, 410), ("King's Road doğu", -720, 425), ("Beaufort Street", -704, 365), ("Britten Street", -740, 356), ("kuzey kapısından çıkış", -768, 270), ("Beaufort kapısından giriş", -704, 335), ("Walton Street", -672, 387) }
                : new (string n, float x, float z)[] { ("Fulham Road batıdan doğuya", -660, 440), ("Flood Street kuzey", -699, 495), ("Tite Street", -670, 510), ("doğu kapısından çıkış", -590, 512), ("Greek Road", -690, 601), ("Flood Street", -699, 540), ("Fulham Road batı", -800, 490), ("Chelsea Manor Street", -838, 550), ("St Leonard's Terrace", -870, 606), ("Old Church Street", -893, 575), ("Fulham Road'a çıkış", -940, 570), ("Oakley Street", -768, 610) };
            // -parca 0/1: yarının ilk ya da ikinci kısmı; ikinci kısım, ilk kısmın son hedefinden başlar
            int part = Array.IndexOf(ar, "-parca") < 0 ? -1 : int.Parse(ar[Array.IndexOf(ar, "-parca") + 1]), cut = Array.IndexOf(ar, "-kes") < 0 ? legs.Length / 2 : int.Parse(ar[Array.IndexOf(ar, "-kes") + 1]); var from = legs[cut - 1]; if (part == 0) legs = legs.Take(cut).ToArray(); else if (part == 1) legs = legs.Skip(cut).ToArray();
            var s0 = part == 1 ? new Vector2(from.x, from.z) : half == 0 ? new Vector2(-650, 412) : new Vector2(-952, 577);
            Car car = null; List<Vector2> path = null; int at = 0; bool on = false, done = false; float t0 = 0, len = 0, still = 0, stillMax = 0, off = 0, offMax = -99, pv = 0, prog = 0, brakeT = 0, avgT = 0, dist = 0; int crash = 0, frames = 0; Vector2 pp = default; string leg = ""; bool shot = false; var tot = new List<string>(); int bad = 0; float revT = 0, waitT = 0; bool dumped = false;
            void Tick()
            {
                if (!on || car == null || path == null || done) return; float dt = Time.deltaTime; if (dt <= 0) return; frames++;
                var p = new Vector2(car.x, car.z); dist += (p - pp).magnitude; pp = p; avgT += dt;
                // yol üzerindeki yer: ileri doğru en yakın nokta
                float bd = 1e9f; int bi = at; for (int k = at; k < Mathf.Min(at + 30, path.Count); k++) { float d = (path[k] - p).magnitude; if (d < bd) { bd = d; bi = k; } } at = bi;
                if ((path[path.Count - 1] - p).magnitude < 7 || at >= path.Count - 3) { done = true; GameInput.ForceMove = new Vector2(0, 0); return; }
                int la = Mathf.Min(path.Count - 1, at + 4 + (int)(Mathf.Abs(car.v) * .45f)); var u = (path[Mathf.Min(la + 2, path.Count - 1)] - path[Mathf.Max(la - 2, 0)]).normalized;
                float wd = StreetZone.Asphalt(path[la].x, path[la].y); var g = path[la] + new Vector2(u.y, -u.x) * Mathf.Clamp(-wd * .5f, .8f, 1.9f);   // solda
                float want = Mathf.Atan2(g.x - p.x, g.y - p.y), df = Mathf.DeltaAngle(car.h * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad; float st = Mathf.Clamp(df * 2.6f, -1, 1);
                var f2 = path[Mathf.Min(path.Count - 1, at + 16)] - path[Mathf.Min(path.Count - 1, at + 9)]; var f1 = path[Mathf.Min(path.Count - 1, at + 5)] - path[Mathf.Max(0, at - 1)]; float bend = Vector2.Angle(f1, f2); float vt = Mathf.Abs(df) > .9f ? 3.5f : bend > 50 ? 5 : bend > 22 ? 7.5f : 11.5f; if (wd > -3.9f && StreetZone.Inner(car.x, car.z) > 0) vt = Mathf.Min(vt, 7);   // dar sokakta 25 km/sa
                // önde araç: dur
                float gap = 99; for (int k = at + 3; k < Mathf.Min(path.Count - 1, at + 16) && gap > 90; k++)
                {
                    var tv = (path[k + 1] - path[k - 1]).normalized; float w2 = StreetZone.Asphalt(path[k].x, path[k].y); var q = path[k] + new Vector2(tv.y, -tv.x) * Mathf.Clamp(-w2 * .5f, .8f, 1.9f);
                    foreach (var o in Cars.all) { if (o == car || o.parked) continue; float s = Mathf.Sin(o.h), c = Mathf.Cos(o.h), dx = q.x - o.x, dz = q.y - o.z; if (Mathf.Abs(dx * s + dz * c) < (o.bl ? 5.5f : 2.3f) + .4f && Mathf.Abs(dx * c - dz * s) < (o.bl ? 1.3f : .95f) + 1.05f) { gap = k - at; break; } }
                }
                if (gap < 15) vt = Mathf.Min(vt, Mathf.Max(0, (gap - 5) * 1.1f)); if (vt < .5f) brakeT += dt;
                if (vt < .5f) { waitT += dt; if (waitT > 6 && !dumped) { dumped = true; T($"BEKLEME;{leg};oyuncu {F2(car.x)},{F2(car.z)} h {F2(car.h)};{Wait_(car)}"); ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"bekleme_{half}{tot.Count:00}.png")); } } else { waitT = 0; dumped = false; }
                if (Mathf.Abs(df) > 2f && still > 1.5f) vt = 3.5f;
                float th = car.v < vt - .4f ? Mathf.Clamp((vt - car.v) * .35f, .2f, 1) : car.v > vt + .6f ? -Mathf.Clamp((car.v - vt) * .25f, .2f, 1) : 0; if (Time.time < revT) { th = -.6f; st = -st; } else if (still > 1.2f && gap > 15) { revT = Time.time + 1.6f; T($"takıldı;{leg};{F2(car.x)},{F2(car.z)};{Near_(car)}"); }
                GameInput.ForceMove = new Vector2(-st, th);
                if (pv > 4 && car.v < pv - 28 * dt - 2.2f) { crash++; T($"çarpma;{leg};{F2(car.x)},{F2(car.z)};{F2(pv)}->{F2(car.v)};dt {F2(dt * 1000)} ms;{Near_(car)}"); } pv = car.v;
                if (Mathf.Abs(car.v) < .4f) { still += dt; stillMax = Mathf.Max(stillMax, still); } else still = 0;
                if (StreetZone.Inner(car.x, car.z) > 0) { float q = StreetZone.Asphalt(car.x, car.z); offMax = Mathf.Max(offMax, q); if (q > -.6f) off += dt; }
                if (!shot && at > path.Count * .55f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{half}{Mathf.Max(part, 0)}{tot.Count:00}_{Slug(leg)}.png")); }
            }
            string Slug(string s) => new string(s.ToLowerInvariant().Select(c => c < 128 && char.IsLetterOrDigit(c) ? c : '_').ToArray());
            Do(() => { Clock.tod = .3f; StreetZone.Ready(); Rig.enabled = true; Teleport(s0.x, s0.y, 0, .3f, 9); }, 3);
            Do(() => { car = Cars.Add(Car.Make("sehir", 0x8a2326)); car.x = s0.x; car.z = s0.y; car.h = half == 0 ? -Mathf.PI / 2 : Mathf.PI / 2; if (part == 1) { Gps.ComputeForTest(s0.x, s0.y, legs[0].x, legs[0].z); var gp = Gps.Path; Vector2 a = gp[0], b = gp[1]; for (int k = 1; k < gp.Count && (b - a).magnitude < 4; k++) b = gp[k]; var gd = (b - a).normalized; car.x = a.x + gd.y * 1.6f; car.z = a.y - gd.x * 1.6f; car.h = Mathf.Atan2(gd.x, gd.y); } car.Sync(); Pl.EnterCar(car); T($"araçta;{Pl.inCar}"); pp = s0; Application.onBeforeRender += Tick; on = true; }, 1);
            foreach (var L in legs)
            {
                Do(() =>
                {
                    Clock.tod = .3f; leg = L.n; Gps.ComputeForTest(car.x, car.z, L.x, L.z); var raw = Gps.Path.ToList(); if (raw.Count < 2) { T($"bacak;{leg};ROTA YOK"); bad++; done = true; return; } raw.Add(new Vector2(L.x, L.z));
                    // 1 m aralıkla örnekle
                    path = new List<Vector2>(); for (int k = 0; k + 1 < raw.Count; k++) { float l = (raw[k + 1] - raw[k]).magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(l)); for (int q = 0; q < n; q++) path.Add(Vector2.Lerp(raw[k], raw[k + 1], q / (float)n)); } path.Add(raw[raw.Count - 1]);
                    at = 0; len = path.Count; done = shot = false; t0 = Time.time; crash = 0; still = stillMax = off = brakeT = dist = avgT = 0; offMax = -99; Waypoint.Set(L.x, L.z, 1, car.x, car.z);
                });
                Until(L.n, () => done || Time.time - t0 > Mathf.Max(45, len / 5.5f), 200);
                Do(() => { bool ok = done && crash == 0; if (!ok) bad++; tot.Add(leg); T($"bacak;{leg};{(done ? "vardı" : "VARAMADI")};rota m;{F2(len)};süre;{F2(Time.time - t0)};ort km/sa;{F2(dist / Mathf.Max(.1f, avgT) * 3.6f)};çarpma;{crash};yoldan taşma sn;{F2(off)};en çok;{F2(offMax)};en uzun duruş;{F2(stillMax)};trafik beklemesi;{F2(brakeT)};yer;{F2(car.x)},{F2(car.z)}"); });
            }
            Do(() => { on = false; Application.onBeforeRender -= Tick; GameInput.ForceMove = null; T($"sürüş toplam;{legs.Length};sorunlu;{bad}"); });
        }

        /// <summary>16 m içindeki araçların neden durduğu: bölge durumu, düğüm, düğümü tutan, düğüme uzaklıklar.</summary>
        static string Wait_(Car c)
        {
            string s = ""; foreach (var o in Cars.all)
            {
                if (o == c || o.parked || Hypot(o.x - c.x, o.z - c.z) > 30) continue; s += $"\n   CHT;  araç @{F2(o.x)},{F2(o.z)} h {F2(o.h)} sp {F2(o.sp)} bisiklet {o.bike} otobüs {o.bl} cadde {(o.av != null)} oyuncuya {F2(Hypot(o.x - c.x, o.z - c.z))}";
                var q = o.zs; if (q == null) continue; var n = q.node; s += $" | link {q.link} kalan {F2(q.Len - q.s)} takılı {F2(q.stuck)} düğüm {n.id} @{F2(n.p.x)},{F2(n.p.y)} ana {n.Main} tutan {(n.holder == null ? "yok" : n.holder == o ? "kendisi" : n.holder == c ? "OYUNCU" : $"{F2(n.holder.x)},{F2(n.holder.z)}")} oyuncu–düğüm {F2(Hypot(n.p.x - c.x, n.p.y - c.z))} hedef {F2(q.gx)},{F2(q.gz)}";
            }
            return s;
        }

        /// <summary>ch_tikan: oyuncunun aracı kavşak ağzına 7,5 m kala şeridinde DURURKEN, öbür koldan gelen araç kavşaktan geçebiliyor mu (12 sn).</summary>
        static void Jam_()
        {
            Car me = null, npc = null; float t0 = 0, tg = -1; int ok = 0, all = 0; StreetZone.Node nd = null;
            Do(() => { Clock.tod = .3f; StreetZone.Ready(); Rig.enabled = true; Teleport(-800, 480, 0, .3f, 9); me = Cars.Add(Car.Make("sehir", 0x8a2326)); me.x = -800; me.z = 480; me.Sync(); Pl.EnterCar(me); }, 1);
            void Tick() { if (npc == null || nd == null || tg >= 0) return; if (npc.zs == null || npc.zs.node != nd) tg = Time.time - t0; }
            Do(() => Application.onBeforeRender += Tick);
            for (int m = 0; m < 8; m++)
            {
                int mm = m / 2; float dn = m % 2 == 0 ? 7.5f : 3.5f;
                Do(() =>
                {
                    var L = StreetZone.Nodes.Where(n => !n.Main && n.end < 0 && !n.Gate && n.outs.Count >= 3 && n.outs.All(o => StreetZone.Dirs[o].Len > 14)).ToList(); if (mm >= L.Count) { nd = null; T($"tıkanma;{mm};düğüm yok"); return; }
                    nd = L[mm]; int inA = nd.outs[0] ^ 1, inB = nd.outs[1] ^ 1; foreach (var c in Cars.all.ToList()) if (c != me && !c.bl && !c.parked && Hypot(c.x - nd.p.x, c.z - nd.p.y) < 60) Cars.Remove(c); nd.holder = null;
                    var A = StreetZone.Dirs[inA]; var p = StreetZone.At(A.lane, A.cum, A.Len, out var d); while ((p - nd.p).magnitude > dn && Vector2.Dot(nd.p - p, d) > .3f) p += d * .1f; me.x = p.x; me.z = p.y; me.v = 0; me.h = Mathf.Atan2(d.x, d.y); me.Sync(); Pl.x = p.x; Pl.z = p.y;
                    var D = StreetZone.Dirs[inB]; npc = Object.FindAnyObjectByType<Traffic>().SpawnOnZone(inB, D.Len - 10); t0 = Time.time; tg = -1;
                });
                Until("geçiş", () => nd == null || tg >= 0 || Time.time - t0 > 12, 30);
                Do(() => { if (nd == null) return; all++; if (tg >= 0) ok++; T($"tıkanma;düğüm {nd.id} @{F2(nd.p.x)},{F2(nd.p.y)};oyuncu uzaklığı {F2(Hypot(me.x - nd.p.x, me.z - nd.p.y))} hız {F2(me.v)};{(tg >= 0 ? "GEÇTİ " + F2(tg) + " sn" : "GEÇEMEDİ (12 sn)")};{(tg < 0 ? Wait_(me) : "")}"); });
            }
            Do(() => { Application.onBeforeRender -= Tick; T($"tıkanma toplam;{ok}/{all}"); });
        }

        static string ZSt_(Car o) { var q = o.zs; if (q == null) return "bölge dışı"; var n = q.node; var h = n.holder; return $"link {q.link} kalan {F2(q.Len - q.s)} düğüm {n.id} @{F2(n.p.x)},{F2(n.p.y)} ana {n.Main} uç {n.end} hedef {F2(q.gx)},{F2(q.gz)} tutan {(h == null ? "yok" : h == o ? "kendisi" : $"{F2(h.x)},{F2(h.z)} zs {h.zs != null}")}"; }

        static string Near_(Car c)
        {
            string s = ""; foreach (var o in Cars.all) if (o != c && Hypot(o.x - c.x, o.z - c.z) < 5) s += $"[araç {o.kind} park:{o.parked} bisiklet:{o.bike} otobüs:{o.bl} hız {F2(o.v)} @{F2(o.x)},{F2(o.z)}]";
            foreach (var q in ChunkManager.I.NearCols(c.x, c.z)) if (q.Contains(c.x, c.z, 3.4f)) s += $"[engel h{F2(q.h)} {F2(q.hw)}x{F2(q.hd)} araç:{q.car} @{F2(q.cx)},{F2(q.cz)}]"; return s;
        }

        static void Gpu_()
        {
            var rec = new List<(string n, Unity.Profiling.ProfilerRecorder r)>(); var ft = new FrameTiming[1]; var gpu = new List<double>(); var cpu = new List<double>(); var ren = new List<double>(); bool on = false; ulong lastS = 0;
            void Tick() { if (!on) return; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) < 1 || ft[0].frameStartTimestamp == lastS) return; lastS = ft[0].frameStartTimestamp; if (ft[0].gpuFrameTime > 0) gpu.Add(ft[0].gpuFrameTime); cpu.Add(ft[0].cpuFrameTime); ren.Add(ft[0].cpuRenderThreadFrameTime); }
            string Q(List<double> v) { if (v.Count == 0) return "yok"; v.Sort(); return string.Format(CultureInfo.InvariantCulture, "p10;{0:F2};medyan;{1:F2};p95;{2:F2};n;{3}", v[v.Count / 10], v[v.Count / 2], v[(int)(v.Count * .95)], v.Count); }
            void Mem(string tag)
            {
                float M(long b) => b / 1048576f; long mv = 0, mi = 0; int mc = 0; foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) { mc++; mv += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m); }
                long z = 0; foreach (var ch in ChunkManager.I.Chunks) if (ch.i >= -15 && ch.i <= -11 && ch.j >= 5 && ch.j <= 9) foreach (var f in ch.go.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh) { z += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(f.sharedMesh); mi += f.sharedMesh.vertexCount; }
                T($"bellek;{tag};ayrılmış MB;{F2(M(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()))};grafik sürücüsü MB;{F2(M(UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver()))};mono MB;{F2(M(GC.GetTotalMemory(true)))};mesh sayısı;{mc};mesh MB;{F2(M(mv))};Chelsea 25 blok mesh MB;{F2(M(z))};Chelsea köşe;{mi}");
            }
            Do(() => { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Clock.tod = .3f; Teleport(-800, 480, 0, .3f, 9); T($"aygıt;{SystemInfo.graphicsDeviceName};{SystemInfo.graphicsDeviceType};{Screen.width}x{Screen.height};kalite;{Save.gq}"); Application.onBeforeRender += Tick; }, 8);
            Do(() => Mem("gündüz"), .5f);
            foreach (var (tag, tod) in new[] { ("gunduz", .3f), ("gece", .8f) })
                foreach (var c in CAMS.Where(q => q.n.StartsWith("k01") || q.n.StartsWith("k05") || q.n.StartsWith("k07") || q.n.StartsWith("k08") || q.n.StartsWith("k11")))
                {
                    Do(() => { UnityEngine.Random.InitState(7); Clock.tod = tod; Rig.enabled = true; Teleport(Mathf.Clamp(c.x, -940, -660), Mathf.Clamp(c.z, 330, 630), 0, .3f, 9); FreeCam(c.x, c.y, c.z, c.tx, c.ty, c.tz); }, 2);
                    Do(() => { gpu.Clear(); cpu.Clear(); ren.Clear(); on = true; }, 3.5f);
                    Do(() => { on = false; T($"süre;{tag};{c.n};GPU;{Q(gpu)}"); T($"süre;{tag};{c.n};CPU;{Q(cpu)}"); });
                }
            Do(() => Application.onBeforeRender -= Tick);
        }
    }
}
