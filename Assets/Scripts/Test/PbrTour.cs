using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Build'de taranmış malzeme karşılaştırması: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; -asfaltPbr &lt;görüşler.txt&gt; [-olc]. Aynı karede kapalı (_once) ve açık (_sonra) görüntü;
    /// -olc: iki durum dönüşümlü ölçülür (ısınma ikisine eşit dağılır; ekran kartı süresi enableFrameTimingStats ister). Dosya satırları (şehir koordinatı):
    /// parlama eşik şiddet yayılma (gece; -parlama ile) · islak 0–2 · duzey cozunurluk hz uzak ufak esya sade lod yuva aa (o anki PlanarReflection.L) · yansi yüzey güç pürüz bulanıklık karışım (PlanarReflection.Surfaces) · gor ad  kamera x y z  hedef x y z · bolge x z yarıçap uzaklık · ayar malzeme normal renk · saat gunduz|gece|ikisi
    /// </summary>
    public class PbrTour : MonoBehaviour
    {
        public string dir, file; PlayerController pl; Transform cam; readonly List<(string n, Vector3 c, Vector3 t)> V = new List<(string, Vector3, Vector3)>(); string saat = "ikisi";
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);
        static float Med(List<float> v) { if (v.Count == 0) return 0; v.Sort(); return v[v.Count / 2]; }
        /// <summary>En yavaş %2 atılmış ortalama: yansıma her kare yenilenmeyince ortanca onu hiç görmez.</summary>
        static float Avg(List<float> v) { if (v.Count == 0) return 0; v.Sort(); int n = Mathf.Max(1, v.Count * 98 / 100); float s = 0; for (int k = 0; k < n; k++) s += v[k]; return s / n; }
        static float P95(List<float> v) { if (v.Count == 0) return 0; v.Sort(); return v[v.Count * 95 / 100]; }
        static bool Olc => Array.IndexOf(Environment.GetCommandLineArgs(), "-olc") >= 0;
        void Awake() { UnityEngine.Random.InitState(7); if (!Olc) Time.captureFramerate = 60; }

        void Read()
        {
            foreach (var l in File.ReadAllLines(file))
            {
                var q = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (q.Length == 0 || q[0][0] == '#') continue; float f(int k) => float.Parse(q[k], CultureInfo.InvariantCulture);
                if (q[0] == "gor") V.Add((q[1], new Vector3(f(2), f(3), f(4)), new Vector3(f(5), f(6), f(7))));
                else if (q[0] == "bolge") Pbr.Zone = new Vector4(f(1), f(2), f(3), f(4));
                else if (q[0] == "ayar") { var m = Pbr.Used.First(k => k.ad == q[1]); m.normal = f(2); m.renk = f(3); Pbr.Push(); }
                else if (q[0] == "yansi") { var m = PlanarReflection.Surfaces.First(k => k.ad == q[1]); m.k = f(2); m.puruz = f(3); m.bulanik = f(4); m.karisim = f(5); PlanarReflection.Push(); }
                else if (q[0] == "duzey") { var m = PlanarReflection.L; m.coz = f(1); m.hz = f(2); m.uzak = f(3); m.ufak = f(4); m.esya = f(5); m.sade = f(6); m.lod = f(7); m.yuva = (int)f(8); m.aa = q.Length > 9 ? (int)f(9) : 1; }
                else if (q[0] == "parlama") { var b = Atmosphere.I.bloom; b.threshold = f(1); b.intensity = f(2); b.radius = f(3); }
                else if (q[0] == "islak") Save.wet = (int)f(1);
                else if (q[0] == "saat") saat = q[1];
            }
        }
        /// <summary>-yansima: malzeme yerine düzlemsel yansıma kapatılıp açılır. -kalite n: 0–3. -ykalite n: Save.yan. -hz x: yenileme. -denetim: PlanarCheck. -titre: kamera karede 0,03° dönerken 12'şer kare (_k/_a/_b: kapalı, açık, iki karede bir yenilenen). -bayat derece metre: _bayat görüntüsü, kamera bu kadar oynadıktan sonra eski dokuyla. -dalga x: yansımalı suda dalga payı (0 = ayna gibi durgun; geometri denetimi).</summary>
        static readonly bool Yan = Array.IndexOf(Environment.GetCommandLineArgs(), "-yansima") >= 0;
        static readonly bool Par = Array.IndexOf(Environment.GetCommandLineArgs(), "-parlama") >= 0;   // -parlama: eski / yeni parlama ve ışıma
        static void Set(bool on) { if (Par) { Bloom.On = on; return; } if (Yan) { PlanarReflection.On = on; return; } Pbr.On = on; Pbr.Apply(); }
        void Go(Vector3 c, Vector3 t) { pl.x = c.x; pl.z = c.z + 4; pl.y = Net.GY(pl.x, pl.z); ChunkManager.I.UpdateChunks(c.x, c.z, 200); cam.position = Ct.W(c.x, c.y, c.z); cam.LookAt(Ct.W(t.x, t.y, t.z)); }
        IEnumerator Shot(string n) { yield return null; yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); yield return null; }

        IEnumerator Start()
        {
            for (int k = 0; k < 120; k++) yield return null;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; pl = FindAnyObjectByType<PlayerController>(); FindAnyObjectByType<CameraRig>().enabled = false; cam = Camera.main.transform;
            foreach (var c in FindObjectsByType<Canvas>()) c.enabled = false; foreach (var r in pl.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; { var ar = Environment.GetCommandLineArgs(); int k = Array.IndexOf(ar, "-ykalite"); if (k >= 0) Save.yan = int.Parse(ar[k + 1]); k = Array.IndexOf(ar, "-kalite"); if (k >= 0) Save.gq = int.Parse(ar[k + 1]); k = Array.IndexOf(ar, "-hz"); if (k >= 0) PlanarReflection.L.hz = float.Parse(ar[k + 1], CultureInfo.InvariantCulture); } Read(); PlanarReflection.Skip = Yan; { var ar = Environment.GetCommandLineArgs(); int kd = Array.IndexOf(ar, "-dalga"); if (kd >= 0) CityAssets.River.SetFloat("_Calm", float.Parse(ar[kd + 1], CultureInfo.InvariantCulture)); int kq = Array.IndexOf(ar, "-kalite"); if (kq >= 0) { Save.gq = int.Parse(ar[kq + 1]); Gfx.Apply(); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; } } var T = saat == "gunduz" ? new[] { .3f } : saat == "gece" ? new[] { .72f } : new[] { .3f, .72f };
            Log($"PBR {Screen.width}x{Screen.height} kalite {Gfx.Q} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} doku {Texture.currentTextureMemory / 1048576f:F0} MB");
            var S = new Dictionary<string, List<float>>(); var ft = new FrameTiming[1]; string[] cn = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count" }; var ek = new string[2]; long gm = 0; var rec = cn.Select(c => ProfilerRecorder.StartNew(ProfilerCategory.Render, c)).ToArray();
            foreach (var v in V) foreach (float tod in T)
                {
                    string ad = v.n + (tod < .5f ? "_gunduz" : "_gece"); Go(v.c, v.t); for (int k = 0; k < 100; k++) { Clock.tod = tod; yield return null; }
                    if (!Olc) { Time.timeScale = 0; Set(false); yield return Shot(ad + "_once"); Set(true); if (Yan || Par) for (int k = 0; k < 4; k++) yield return null; yield return Shot(ad + "_sonra"); if (Array.IndexOf(Environment.GetCommandLineArgs(), "-denetim") >= 0) yield return PlanarCheck.Run(ad, Camera.main, Log); int kb = Array.IndexOf(Environment.GetCommandLineArgs(), "-bayat"); if (kb >= 0) { var ar = Environment.GetCommandLineArgs(); float fb(int k) => float.Parse(ar[kb + k], CultureInfo.InvariantCulture); PlanarReflection.Hold = true; cam.Rotate(0, fb(1), 0, Space.World); cam.position += cam.forward * fb(2); yield return Shot(ad + "_bayat"); PlanarReflection.Hold = false; yield return null; yield return null; yield return Shot(ad + "_taze"); } if (Array.IndexOf(Environment.GetCommandLineArgs(), "-titre") >= 0)
                            foreach (string dz in new[] { "k", "a", "b" })
                            {
                                var r0 = cam.rotation; Set(dz != "k"); for (int k = 0; k < 4; k++) yield return null;
                                for (int k = 0; k < 12; k++) { PlanarReflection.Hold = dz == "b" && k % 2 == 1; cam.Rotate(0, .03f, 0, Space.World); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{ad}_{dz}{k:00}.png")); yield return null; }
                                PlanarReflection.Hold = false; cam.rotation = r0;
                            }
                        Time.timeScale = 1; continue; }
                    var a = new[] { new List<float>(), new List<float>() }; var g = new[] { new List<float>(), new List<float>() }; var dc = new[] { new long[4], new long[4] };
                    for (int r = 0; r < 6; r++)
                    {   // 0 1 1 0 0 1: doğrusal kayma iki duruma eşit düşer
                        int on = r == 1 || r == 2 || r == 5 ? 1 : 0; Set(on == 1); int n0 = 0, f0 = 0; long gc = 0; double dm = 0; for (int k = 0; k < 12; k++) { Clock.tod = tod; yield return null; }
                        for (float e = Time.realtimeSinceStartup + .6f; Time.realtimeSinceStartup < e;) { if (f0++ == 0) n0 = PlanarReflection.Renders; { long m = GC.GetTotalMemory(false); if (f0 > 1 && m > gm) gc += m - gm; gm = m; } dm += PlanarReflection.DecideMs; Clock.tod = tod; FrameTimingManager.CaptureFrameTimings(); yield return null; a[on].Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) g[on].Add((float)ft[0].gpuFrameTime); }
                        if (r > 3) ek[on] = FormattableString.Invariant($"cizim/kare {(PlanarReflection.Renders - n0) / (float)f0:F2} karar {dm / f0:F3} ms cop {gc / f0} B doku {PlanarReflection.Mem / 1048576f:F1} MB");
                        for (int k = 0; k < 4; k++) dc[on][k] = rec[k].Valid ? rec[k].LastValue : -1;
                    }
                    for (int on = 0; on < 2; on++) { foreach (var (k, x) in new[] { ("kare", Med(a[on])), ("gpu", Med(g[on])), ("ortk", Avg(a[on])), ("ortg", Avg(g[on])), ("p95", P95(a[on])) }) { string key = k + on; if (!S.TryGetValue(key, out var L)) S[key] = L = new List<float>(); L.Add(x); } }
                    if (Yan) Log(FormattableString.Invariant($"YANSIMA {ad} çiziliyor {PlanarReflection.Active} işlemci {(PlanarReflection.Active ? PlanarReflection.Ms : 0):F2} ms | {ek[0]} | {ek[1]} | ORT kare {Avg(a[0]):F2} -> {Avg(a[1]):F2} p95 {P95(a[0]):F2} -> {P95(a[1]):F2} gpu {Avg(g[0]):F2} -> {Avg(g[1]):F2}"));
                    Log(FormattableString.Invariant($"OLCUM {ad} kare {Med(a[0]):F2} -> {Med(a[1]):F2}  gpu {Med(g[0]):F2} -> {Med(g[1]):F2}  cizim/yigin/gecis/ucgen {string.Join("/", dc[0])} -> {string.Join("/", dc[1])}"));
                }
            if (Olc) Log(FormattableString.Invariant($"OLCUM ORTALAMA kare {S["kare0"].Average():F2} -> {S["kare1"].Average():F2}  gpu {S["gpu0"].Average():F2} -> {S["gpu1"].Average():F2}  | ORTALAMA kare {S["ortk0"].Average():F2} -> {S["ortk1"].Average():F2} gpu {S["ortg0"].Average():F2} -> {S["ortg1"].Average():F2} p95 {S["p950"].Average():F2} -> {S["p951"].Average():F2}"));
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-omur") >= 0)
            {   // doku ömrü: düzey değiştikçe tek doku kalmalı, kapanınca hemen, kullanılmayınca 10 sn sonra bırakılmalı
                Set(true); int Rt() => Resources.FindObjectsOfTypeAll<RenderTexture>().Count(r => r.name == "Düzlemsel yansıma"); string t = "";
                for (int r = 0; r < 3; r++) for (int n = 1; n <= 5; n++) { Save.yan = n; for (int k = 0; k < 20; k++) yield return null; t += FormattableString.Invariant($" {PlanarReflection.L.ad}:{Rt()} doku/{PlanarReflection.Mem / 1048576f:F1}"); }
                Log("OMUR" + t); PlanarReflection.On = false; yield return new WaitForSecondsRealtime(3); int a3 = Rt(); yield return new WaitForSecondsRealtime(9); Log($"OMUR kapandıktan 3 sn sonra {a3} doku, 12 sn sonra {Rt()} doku"); PlanarReflection.On = true; for (int k = 0; k < 20; k++) yield return null; Log($"OMUR yeniden açılınca {Rt()} doku");
            }
            yield return null; Log("PBR bitti"); Application.Quit();
        }
    }
}
