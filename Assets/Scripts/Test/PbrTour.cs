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
    /// gor ad  kamera x y z  hedef x y z · bolge x z yarıçap uzaklık · ayar malzeme normal renk · saat gunduz|gece|ikisi
    /// </summary>
    public class PbrTour : MonoBehaviour
    {
        public string dir, file; PlayerController pl; Transform cam; readonly List<(string n, Vector3 c, Vector3 t)> V = new List<(string, Vector3, Vector3)>(); string saat = "ikisi";
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);
        static float Med(List<float> v) { if (v.Count == 0) return 0; v.Sort(); return v[v.Count / 2]; }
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
                else if (q[0] == "saat") saat = q[1];
            }
        }
        static void Set(bool on) { Pbr.On = on; Pbr.Apply(); }
        void Go(Vector3 c, Vector3 t) { pl.x = c.x; pl.z = c.z + 4; pl.y = Net.GY(pl.x, pl.z); ChunkManager.I.UpdateChunks(c.x, c.z, 200); cam.position = Ct.W(c.x, c.y, c.z); cam.LookAt(Ct.W(t.x, t.y, t.z)); }
        IEnumerator Shot(string n) { yield return null; yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); yield return null; }

        IEnumerator Start()
        {
            for (int k = 0; k < 120; k++) yield return null;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; pl = FindAnyObjectByType<PlayerController>(); FindAnyObjectByType<CameraRig>().enabled = false; cam = Camera.main.transform;
            foreach (var c in FindObjectsByType<Canvas>()) c.enabled = false; foreach (var r in pl.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; Read(); var T = saat == "gunduz" ? new[] { .3f } : saat == "gece" ? new[] { .72f } : new[] { .3f, .72f };
            Log($"PBR {Screen.width}x{Screen.height} kalite {Gfx.Q} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} doku {Texture.currentTextureMemory / 1048576f:F0} MB");
            var S = new Dictionary<string, List<float>>(); var ft = new FrameTiming[1]; string[] cn = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count" }; var rec = cn.Select(c => ProfilerRecorder.StartNew(ProfilerCategory.Render, c)).ToArray();
            foreach (var v in V) foreach (float tod in T)
                {
                    string ad = v.n + (tod < .5f ? "_gunduz" : "_gece"); Go(v.c, v.t); for (int k = 0; k < 100; k++) { Clock.tod = tod; yield return null; }
                    if (!Olc) { Time.timeScale = 0; Set(false); yield return Shot(ad + "_once"); Set(true); yield return Shot(ad + "_sonra"); Time.timeScale = 1; continue; }
                    var a = new[] { new List<float>(), new List<float>() }; var g = new[] { new List<float>(), new List<float>() }; var dc = new[] { new long[4], new long[4] };
                    for (int r = 0; r < 6; r++)
                    {   // 0 1 1 0 0 1: doğrusal kayma iki duruma eşit düşer
                        int on = r == 1 || r == 2 || r == 5 ? 1 : 0; Set(on == 1); for (int k = 0; k < 12; k++) { Clock.tod = tod; yield return null; }
                        for (float e = Time.realtimeSinceStartup + .6f; Time.realtimeSinceStartup < e;) { Clock.tod = tod; FrameTimingManager.CaptureFrameTimings(); yield return null; a[on].Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) g[on].Add((float)ft[0].gpuFrameTime); }
                        for (int k = 0; k < 4; k++) dc[on][k] = rec[k].Valid ? rec[k].LastValue : -1;
                    }
                    for (int on = 0; on < 2; on++) { foreach (var (k, x) in new[] { ("kare", Med(a[on])), ("gpu", Med(g[on])) }) { string key = k + on; if (!S.TryGetValue(key, out var L)) S[key] = L = new List<float>(); L.Add(x); } }
                    Log(FormattableString.Invariant($"OLCUM {ad} kare {Med(a[0]):F2} -> {Med(a[1]):F2}  gpu {Med(g[0]):F2} -> {Med(g[1]):F2}  cizim/yigin/gecis/ucgen {string.Join("/", dc[0])} -> {string.Join("/", dc[1])}"));
                }
            if (Olc) Log(FormattableString.Invariant($"OLCUM ORTALAMA kare {S["kare0"].Average():F2} -> {S["kare1"].Average():F2}  gpu {S["gpu0"].Average():F2} -> {S["gpu1"].Average():F2}"));
            yield return null; Log("PBR bitti"); Application.Quit();
        }
    }
}
