using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Build'de semt turu: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; -asfaltTur → on semtte sınırsız kare hızı (ortanca, en yavaş %1), bir caddede sürüş ve
    /// göz hizasından görüntüler; sonra kapanır (-surus: yalnız sürüş). Yalnız eski sürümlerde de bulunan arayüzü kullanır: dosya eski bir commit'e konup önce/sonra karşılaştırılabilir.
    /// </summary>
    public class CityTour : MonoBehaviour
    {
        public string dir;
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);
        static string Stat(List<float> v) { v.Sort(); float m = v[v.Count / 2], p = v[(int)(v.Count * .99f)]; return System.FormattableString.Invariant($"ortanca {m:F2} ms ({1000 / m:F0} fps), %99 {p:F2} ms, {v.Count} kare"); }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(4);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var pl = FindAnyObjectByType<PlayerController>(); var rig = FindAnyObjectByType<CameraRig>(); rig.enabled = false; var cam = Camera.main.transform;
            Log($"TUR {Screen.width}x{Screen.height} kalite {Save.gq} {SystemInfo.graphicsDeviceName}"); var v = new List<float>(); int n = 0;
            foreach (var (name, px, pz, cx, cy, cz, tx, ty, tz, tod) in new (string, float, float, float, float, float, float, float, float, float)[] {
                ("sokak", -195, 98, -197.5f, 1.75f, 70, -178, 5.5f, 100, .3f), ("merkez", 8, 27, 3, 1.7f, 32, 22, 3.5f, 52, .3f), ("banliyo", -900, 900, -899, 1.8f, 868, -884, 3, 900, .3f), ("park", -290, -470, -297, 1.8f, -489, -306, 1.5f, -498, .3f),
                ("cadde", -205, -170, -203, 1.8f, -178, -193, 4, -150, .3f), ("yuksek", 360, 100, 326.5f, 1.8f, 70, 342, 5, 104, .3f), ("kaldirim", 136, 40, 136.6f, 1.7f, 10, 136, 1.1f, 40, .33f), ("banliyo2", -1080, 1158, -1100, 1.8f, 1150, -1080, 1, 1158, .25f),
                ("kus", 40, 90, -120, 60, -60, 40, 5, 90, .3f), ("gece", -205, -170, -203, 1.8f, -178, -193, 4, -150, .72f) })
            {
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-surus") >= 0) break;
                pl.x = px; pl.z = pz; pl.y = Net.GY(px, pz); ChunkManager.I.UpdateChunks(px, pz, 200); Clock.tod = tod; cam.position = Ct.W(cx, cy, cz); cam.LookAt(Ct.W(tx, ty, tz));
                yield return new WaitForSecondsRealtime(2.5f); v.Clear(); for (float t = Time.realtimeSinceStartup + 4; Time.realtimeSinceStartup < t;) { yield return null; v.Add(Time.unscaledDeltaTime * 1000); }
                Log($"TUR {name}: {Stat(v)}"); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"tur{n++:00}_{name}.png")); yield return null;
            }
            // sürüş: en uzun taşıt caddesinde 15 m/sn, bloklar yolda kurulur
            Clock.tod = .3f; Net.Ave A = null; foreach (var a in Net.AVE) if (!a.minor && !a.segs[0].ped && (A == null || a.len > A.len)) A = a;
            v.Clear(); float s = 0; pl.x = A.segs[0].ax; pl.z = A.segs[0].az; ChunkManager.I.UpdateChunks(pl.x, pl.z, 200); yield return new WaitForSecondsRealtime(2.5f);
            for (float e = Time.realtimeSinceStartup + 20; Time.realtimeSinceStartup < e;)
            {
                s += Time.unscaledDeltaTime * 15; float r = Mathf.Min(s, A.len - 1); foreach (var g in A.segs) { if (r > g.len) { r -= g.len; continue; } float x = g.ax + g.dx * r + g.nx * 3.5f, z = g.az + g.dz * r + g.nz * 3.5f, y = Net.GY(x, z); pl.x = x; pl.z = z; pl.y = y; cam.position = Ct.W(x, y + 3, z); cam.LookAt(Ct.W(x + g.dx * 20, y + 2.5f, z + g.dz * 20)); break; }
                yield return null; v.Add(Time.unscaledDeltaTime * 1000);
            }
            Log($"TUR surus ({A.name}, {s:F0} m): {Stat(v)}, en uzun kare {v[v.Count - 1]:F1} ms"); yield return new WaitForSecondsRealtime(.5f); Log("TUR bitti"); Application.Quit();
        }
    }
}
