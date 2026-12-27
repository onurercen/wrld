using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Build'de malzeme turu: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; -asfaltMalzeme → sabit kare adımı ve sabit tohumla semt görüntüleri (gündüz/gece) ve
    /// çelik, galvaniz, krom, altın, boyalı metal eşyaya yakın çekim. -olc: görüntü yerine kare, işlemci ve ekran kartı süresi (enableFrameTimingStats açık build ister).
    /// Yalnız d82daaa'da da bulunan arayüzü kullanır: dosya eski bir commit'e konup önce/sonra karşılaştırılabilir.
    /// </summary>
    public class MaterialTour : MonoBehaviour
    {
        public string dir; PlayerController pl; Transform cam;
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);
        static float Med(List<float> v) { if (v.Count == 0) return 0; v.Sort(); return v[v.Count / 2]; }
        static readonly (string n, float px, float pz, Vector3 c, Vector3 t)[] V = {
            ("sokak", -195, 98, new Vector3(-197.5f, 1.75f, 70), new Vector3(-178, 5.5f, 100)), ("merkez", 8, 27, new Vector3(3, 1.7f, 32), new Vector3(22, 3.5f, 52)),
            ("banliyo", -900, 900, new Vector3(-899, 1.8f, 868), new Vector3(-884, 3, 900)), ("cadde", -205, -170, new Vector3(-203, 1.8f, -178), new Vector3(-193, 4, -150)),
            ("kaldirim", 136, 40, new Vector3(136.6f, 1.7f, 10), new Vector3(136, 1.1f, 40)), ("kus", 40, 90, new Vector3(-120, 60, -60), new Vector3(40, 5, 90)) };
        // malzeme, model adı, bakılan nokta ve kamera (modelin yerel ekseni: x yol boyunca, z yola doğru)
        static readonly (string mat, string proto, Vector3 at, Vector3 from)[] M = {
            ("celik", "bisikletlik", new Vector3(0, .8f, 0), new Vector3(.9f, 1.4f, 1.6f)), ("celik", "baba2", new Vector3(-.9f, .8f, 0), new Vector3(-.4f, 1.4f, 1.2f)), ("galvaniz", "korkuluk", new Vector3(0, .6f, 0), new Vector3(.8f, 1.3f, 1.5f)),
            ("galvaniz", "levha", new Vector3(0, 1.6f, 0), new Vector3(.4f, 1.8f, 1)), ("krom", "motosiklet~1", new Vector3(-.3f, .4f, -.1f), new Vector3(-.6f, .9f, -1.1f)), ("altin", "cop kutusu0", new Vector3(0, .9f, 0), new Vector3(.4f, 1.4f, 1.1f)),
            ("altin", "baba1", new Vector3(-.9f, .85f, 0), new Vector3(-.5f, 1.3f, .9f)), ("boyali", "araba", new Vector3(0, .7f, 0), new Vector3(3.2f, 1.7f, 3.2f)), ("boyali", "posta", new Vector3(0, 1, 0), new Vector3(.7f, 1.7f, 1.7f)), ("jant", "araba", new Vector3(.9f, .33f, 1.4f), new Vector3(2.1f, .8f, 1.7f)), ("jant", "araba", new Vector3(1.3f, .33f, .9f), new Vector3(1.7f, .8f, 2.1f)) };

        void Awake() { Random.InitState(7); if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-olc") < 0) Time.captureFramerate = 60; }
        void Go(float x, float z) { pl.x = x; pl.z = z; pl.y = Net.GY(x, z); ChunkManager.I.UpdateChunks(x, z, 200); }
        IEnumerator Hold(float tod, int n) { for (int k = 0; k < n; k++) { Clock.tod = tod; yield return null; } }
        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); yield return null; }

        IEnumerator Start()
        {
            for (int k = 0; k < 120; k++) yield return null;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; pl = FindAnyObjectByType<PlayerController>(); FindAnyObjectByType<CameraRig>().enabled = false; cam = Camera.main.transform;
            Log($"MALZEME {Screen.width}x{Screen.height} kalite {Gfx.Q} {SystemInfo.graphicsDeviceName}");
            if (Time.captureFramerate == 0) { yield return Measure(); Log("MALZEME bitti"); Application.Quit(); yield break; }
            foreach (var v in V)
            {
                Go(v.px, v.pz); cam.position = Ct.W(v.c.x, v.c.y, v.c.z); cam.LookAt(Ct.W(v.t.x, v.t.y, v.t.z));
                yield return Hold(.3f, 150); yield return Shot("s_" + v.n + "_gunduz"); yield return Hold(.72f, 150); yield return Shot("s_" + v.n + "_gece");
            }
            var todo = M.ToList();
            foreach (var v in V)
            {
                if (todo.Count == 0) break; Go(v.px, v.pz); yield return Hold(.3f, 60); var c0 = Ct.W(v.px, 0, v.pz);
                foreach (var q in todo.ToArray())
                {
                    var at = new List<Matrix4x4>(); foreach (var ch in ChunkManager.I.Chunks) if (ch.ins != null) foreach (var (p, m, b) in ch.ins.Audit()) if (p.name.StartsWith(q.proto) && m.m13 < 3) at.Add(m);
                    if (at.Count == 0) continue; todo.Remove(q); var P = at.OrderBy(a => ((Vector3)a.GetColumn(3) - c0).sqrMagnitude).ThenBy(a => a.m03).First();
                    var name = "m_" + q.mat + "_" + q.proto.Replace(' ', '_').Replace('~', '_') + (q.mat == "jant" ? q.at.x > 1 ? "_b" : "_a" : ""); cam.position = P.MultiplyPoint3x4(q.from); cam.LookAt(P.MultiplyPoint3x4(q.at)); var o = P.GetColumn(3);
                    foreach (var s in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include)) s.forceRenderingOff = true;   // geçen yaya kadraja girmesin
                    Log($"MALZEME {name}: {o.x:F1} {-o.z:F1}"); yield return Hold(.3f, 90); yield return Shot(name + "_gunduz"); yield return Hold(.72f, 120); yield return Shot(name + "_gece");
                }
            }
            foreach (var q in todo) Log("MALZEME adlar: " + string.Join(" ", ChunkManager.I.Chunks.Where(k => k.ins != null).SelectMany(k => k.ins.List()).Select(k => k.name).Distinct().OrderBy(k => k)));
            foreach (var q in todo) Log("MALZEME bulunamadı: " + q.proto);
            yield return null; Log("MALZEME bitti"); Application.Quit();
        }

        IEnumerator Measure()
        {
            var ft = new FrameTiming[1]; var S = new float[3]; int n = 0;
            foreach (var v in V) foreach (float tod in new[] { .3f, .72f })
                {
                    Go(v.px, v.pz); cam.position = Ct.W(v.c.x, v.c.y, v.c.z); cam.LookAt(Ct.W(v.t.x, v.t.y, v.t.z)); for (float e = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < e;) { Clock.tod = tod; yield return null; }
                    var a = new List<float>(); var c = new List<float>(); var g = new List<float>();
                    for (float e = Time.realtimeSinceStartup + 3; Time.realtimeSinceStartup < e;) { Clock.tod = tod; FrameTimingManager.CaptureFrameTimings(); yield return null; a.Add(Time.unscaledDeltaTime * 1000); if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { c.Add((float)ft[0].cpuMainThreadFrameTime); if (ft[0].gpuFrameTime > 0) g.Add((float)ft[0].gpuFrameTime); } }
                    int cnt = a.Count; float p99; a.Sort(); p99 = a[(int)(cnt * .99f)]; S[0] += Med(a); S[1] += Med(c); S[2] += Med(g); n++;
                    Log(System.FormattableString.Invariant($"OLCUM {v.n} {(tod < .5f ? "gunduz" : "gece")} kare {Med(a):F2} p99 {p99:F2} islemci {Med(c):F2} gpu {Med(g):F2} ornek {cnt}/{g.Count}"));
                }
            Log(System.FormattableString.Invariant($"OLCUM ORTALAMA kare {S[0] / n:F2} islemci {S[1] / n:F2} gpu {S[2] / n:F2}"));
        }
    }
}
