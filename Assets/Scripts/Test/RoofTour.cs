using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Build'de çatı turu: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; -asfaltCati &lt;kameralar.txt&gt; [-eskicati] [-gorselsiz]. Satır: ad cx cy cz tx ty tz saat. Aynı EXE, aynı kameralar: yalnız çatı anahtarı değişir.</summary>
    public class RoofTour : MonoBehaviour
    {
        public string dir, file;
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);
        static double Med(List<double> l) { if (l.Count == 0) return -1; l.Sort(); return l[l.Count / 2]; }
        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(4); bool pics = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gorselsiz") < 0;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var pl = FindAnyObjectByType<PlayerController>(); FindAnyObjectByType<CameraRig>().enabled = false; var cam = Camera.main.transform; var v = new List<float>(); double sum = 0; int k = 0; var ft = new FrameTiming[1]; var gp = new List<double>(); var cp = new List<double>();
            ProfilerRecorder R(ProfilerCategory c, string n) => ProfilerRecorder.StartNew(c, n); var dc = R(ProfilerCategory.Render, "Draw Calls Count"); var tr = R(ProfilerCategory.Render, "Triangles Count"); var sp = R(ProfilerCategory.Render, "SetPass Calls Count"); var mem = R(ProfilerCategory.Memory, "Total Used Memory");
            Log($"CATI yeni {ChunkManager.RoofsOn} cam {ChunkManager.CurtainOn} {Screen.width}x{Screen.height} kalite {Save.gq} {SystemInfo.graphicsDeviceName}"); var L = File.ReadAllLines(file); var list = new List<string>(L); if (!pics) list.Insert(0, L[0]);   // ilk görünüm ısınma
            foreach (var s in list)
            {
                var p = s.Split(' '); if (p.Length < 8) continue; float N(int q) => float.Parse(p[q], CultureInfo.InvariantCulture); float cx = N(1), cy = N(2), cz = N(3), tx = N(4), ty = N(5), tz = N(6); float dx = tx - cx, dz = tz - cz, l = Mathf.Sqrt(dx * dx + dz * dz), px = cx - dx / l * 9, pz = cz - dz / l * 9; pl.x = px; pl.z = pz; pl.y = Net.GY(px, pz);
                var sw = System.Diagnostics.Stopwatch.StartNew(); ChunkManager.I.UpdateChunks(px, pz, 200); double build = sw.Elapsed.TotalMilliseconds; Clock.tod = N(7); cam.position = Ct.W(cx, cy, cz); cam.LookAt(Ct.W(tx, ty, tz)); yield return new WaitForSecondsRealtime(1.6f);
                if (!pics) { v.Clear(); gp.Clear(); cp.Clear(); double d = 0, t = 0, q = 0; for (float e = Time.realtimeSinceStartup + 1.6f; Time.realtimeSinceStartup < e;) { FrameTimingManager.CaptureFrameTimings(); yield return null; if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { gp.Add(ft[0].gpuFrameTime); cp.Add(ft[0].cpuMainThreadFrameTime); } v.Add(Time.unscaledDeltaTime * 1000); d += dc.LastValue; t += tr.LastValue; q += sp.LastValue; } int c = v.Count; v.Sort(); if (k > 0) sum += v[c / 2]; Log(System.FormattableString.Invariant($"CATI {p[0]} {v[c / 2]:F3} {v[(int)(c * .99f)]:F3} {d / c:F0} {t / c:F0} {q / c:F0} {build:F1} {mem.LastValue / 1048576f:F0} {Med(gp):F3} {Med(cp):F3} {Resources.FindObjectsOfTypeAll<Mesh>().Length} {Resources.FindObjectsOfTypeAll<Material>().Length}")); }
                else { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, p[0] + ".png")); yield return null; yield return null; } k++;
            }
            if (!pics) Log(System.FormattableString.Invariant($"CATI ORTALAMA {sum / (k - 1):F3}")); Log("CATI bitti"); Application.Quit();
        }
    }
}
