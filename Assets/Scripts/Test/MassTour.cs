using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Build'de kütle düzeni turu: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; -asfaltKutle → semt semt sabit kameralarda kare süresi, çizim çağrısı, üçgen, bellek,
    /// blok kurulum süresi ve görüntü (-gorselsiz: görüntü yok). Eski sürümlerde de bulunan arayüzü kullanır: aynı dosya iki sürüme konup karşılaştırılabilir.
    /// </summary>
    public class MassTour : MonoBehaviour
    {
        public string dir;
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);
        static string I(System.FormattableString s) => System.FormattableString.Invariant(s);
        static readonly (string n, float cx, float cy, float cz, float tx, float ty, float tz, float tod)[] V = {
            ("isinma", 118, 1.75f, 3, 165, 13, -13, .3f), ("city_sokak1", 118, 1.75f, 3, 165, 13, -13, .3f), ("city_sokak2", 308, 1.75f, -61, 352, 15, -80, .3f), ("city_orta1", 95, 34, 52, 165, 10, -25, .3f), ("city_orta2", 285, 42, -10, 352, 10, -88, .3f), ("city_orta3", 515, 38, 25, 470, 12, -42, .3f),
            ("city_ufuk", 400, 70, 250, 345, 18, -40, .3f), ("city_ufuk2", 34, 13, 540, 330, 32, 60, .3f),
            ("west_sokak", -208, 1.75f, 128, -165, 8, 118, .3f), ("west_orta", -480, 42, 130, -400, 6, 235, .3f), ("west_ufuk", -90, 55, 215, -165, 6, 110, .3f),
            ("soho_sokak", -256, 1.75f, -122, -246, 9, -82, .3f), ("soho_orta", -320, 42, -165, -215, 5, -65, .3f), ("soho_arka", -284, 27, -66, -278, 9, -30, .3f),
            ("chel_sokak", -784, 1.75f, 443, -740, 6, 433, .3f), ("chel_orta", -800, 45, 520, -780, 5, 430, .3f),
            ("nehir_sokak", 322, 1.75f, 642, 356, 11, 655, .3f), ("nehir_orta", 330, 32, 590, 356, 9, 668, .3f), ("nehir_orta2", 640, 34, 960, 678, 9, 895, .3f),
            ("gece_city", 308, 1.75f, -61, 352, 15, -80, .72f), ("gece_orta", 95, 34, 52, 165, 10, -25, .72f), ("gece_ufuk", 400, 70, 250, 345, 18, -40, .72f), ("gece_nehir", 330, 32, 590, 356, 9, 668, .72f) };
        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(5); bool pics = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gorselsiz") < 0;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var pl = FindAnyObjectByType<PlayerController>(); FindAnyObjectByType<CameraRig>().enabled = false; var cam = Camera.main.transform;
            Log($"KUTLE {Screen.width}x{Screen.height} kalite {Save.gq} {SystemInfo.graphicsDeviceName} gölge {QualitySettings.shadowDistance}"); int k = 0; var v = new List<float>(); double sum = 0;
            ProfilerRecorder R(ProfilerCategory c, string n) => ProfilerRecorder.StartNew(c, n);
            var dc = R(ProfilerCategory.Render, "Draw Calls Count"); var tr = R(ProfilerCategory.Render, "Triangles Count"); var sp = R(ProfilerCategory.Render, "SetPass Calls Count"); var mem = R(ProfilerCategory.Memory, "Total Used Memory"); var gfx = R(ProfilerCategory.Memory, "Gfx Used Memory");
            foreach (var (n, cx, cy, cz, tx, ty, tz, tod) in V)
            {
                float dx = tx - cx, dz = tz - cz, l = Mathf.Sqrt(dx * dx + dz * dz), px = cx - dx / l * 9, pz = cz - dz / l * 9; pl.x = px; pl.z = pz; pl.y = Net.GY(px, pz);
                var sw = System.Diagnostics.Stopwatch.StartNew(); ChunkManager.I.UpdateChunks(px, pz, 200); double build = sw.Elapsed.TotalMilliseconds; Clock.tod = tod; cam.position = Ct.W(cx, cy, cz); cam.LookAt(Ct.W(tx, ty, tz));
                yield return new WaitForSecondsRealtime(2.2f); v.Clear(); double d = 0, t = 0, s = 0; for (float e = Time.realtimeSinceStartup + 3; Time.realtimeSinceStartup < e;) { yield return null; v.Add(Time.unscaledDeltaTime * 1000); d += dc.LastValue; t += tr.LastValue; s += sp.LastValue; }
                int c = v.Count; v.Sort(); if (k > 0) sum += v[c / 2]; Log(I($"KUTLE {n} {v[c / 2]:F3} {v[(int)(c * .99f)]:F3} {d / c:F0} {t / c:F0} {s / c:F0} {build:F1} {mem.LastValue / 1048576f:F0} {gfx.LastValue / 1048576f:F0} {c}"));
                if (pics) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{k:00}_{n}.png")); yield return null; yield return null; } k++;
            }
            Log(I($"KUTLE ORTALAMA {sum / (V.Length - 1):F3}"));
            // sürüş: Westminster'dan City'ye düz hat (z = 0 sokağı üstünde), 20 m/sn; bloklar yolda kurulur
            Clock.tod = .3f; v.Clear(); float x = -420; pl.x = x; pl.z = 0; ChunkManager.I.UpdateChunks(x, 0, 200); yield return new WaitForSecondsRealtime(2); long g0 = System.GC.CollectionCount(0);
            for (float e = Time.realtimeSinceStartup + 24; Time.realtimeSinceStartup < e;) { x += Mathf.Min(Time.unscaledDeltaTime, .05f) * 40; pl.x = x; pl.z = 0; pl.y = Net.GY(x, 0); cam.position = Ct.W(x, 9, 0); cam.LookAt(Ct.W(x + 20, 9, 0)); yield return null; v.Add(Time.unscaledDeltaTime * 1000); }
            v.Sort(); Log(I($"KUTLE SURUS {v[v.Count / 2]:F3} {v[(int)(v.Count * .99f)]:F3} {v[v.Count - 1]:F2} {v.Count} gc {System.GC.CollectionCount(0) - g0}")); Log("KUTLE bitti"); Application.Quit();
        }
    }
}
