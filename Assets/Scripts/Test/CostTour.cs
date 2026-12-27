using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Build'de maliyet dökümü: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; -asfaltDokum → ortak modellerin ve örtme elemesinin parçaları aynı koşuda dönüşümlü kapatılır (ısınma kayması sonucu bozmaz),
    /// ortanca kare süreleri Player.log'a. -screen-width/-screen-height ile küçük pencerede de koşulursa süre ekran kartına mı işlemciye mi bağlı görülür.
    /// </summary>
    public class CostTour : MonoBehaviour
    {
        static readonly (string n, System.Action on)[] M = {
            ("tam", () => { }), ("örtme açık", () => Occlusion.On = true), ("gölgesiz", () => Instancing.NoSh = true), ("her kare seç", () => Instancing.Skip = never), ("çizimsiz", () => Instancing.NoDraw = true), ("hiçbiri", () => { Instancing.Idle = true; }) };
        static readonly System.Func<string, bool> never = _ => false;
        static void Reset() { Instancing.Skip = null; Occlusion.On = false; Instancing.NoSh = Instancing.NoDetail = Instancing.NoDraw = Instancing.Idle = false; }
        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(4); QualitySettings.vSyncCount = 0; if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kalite3") >= 0) { Save.gq = 3; Gfx.Apply(); PauseMenu.Apply(); QualitySettings.vSyncCount = 0; } Application.targetFrameRate = -1; var pl = FindAnyObjectByType<PlayerController>(); FindAnyObjectByType<CameraRig>().enabled = false; var cam = Camera.main.transform; var sum = new float[M.Length]; int views = 0;
            foreach (var (name, px, pz, cx, cy, cz, tx, ty, tz) in new (string, float, float, float, float, float, float, float, float)[] {
                ("sokak", -195, 98, -197.5f, 1.75f, 70, -178, 5.5f, 100), ("merkez", 8, 27, 3, 1.7f, 32, 22, 3.5f, 52), ("banliyo", -900, 900, -899, 1.8f, 868, -884, 3, 900), ("cadde", -205, -170, -203, 1.8f, -178, -193, 4, -150), ("kaldirim", 136, 40, 136.6f, 1.7f, 10, 136, 1.1f, 40), ("kus", 40, 90, -120, 60, -60, 40, 5, 90) })
            {
                pl.x = px; pl.z = pz; pl.y = Net.GY(px, pz); ChunkManager.I.UpdateChunks(px, pz, 200); Clock.tod = .3f; cam.position = Ct.W(cx, cy, cz); cam.LookAt(Ct.W(tx, ty, tz)); yield return new WaitForSecondsRealtime(2);
                var v = new List<float>[M.Length]; for (int k = 0; k < M.Length; k++) v[k] = new List<float>(); double ms = 0; int mn = 0;
                for (float e = Time.realtimeSinceStartup + 7; Time.realtimeSinceStartup < e;) for (int k = 0; k < M.Length; k++) { Reset(); M[k].on(); for (int f = 0; f < 10; f++) { yield return null; if (f >= 4) { v[k].Add(Time.unscaledDeltaTime * 1000); if (k == 0) { ms += Instancing.Ms; mn++; } } } }
                Reset(); var s = $"DOKUM {name}:"; for (int k = 0; k < M.Length; k++) { v[k].Sort(); float m = v[k][v[k].Count / 2]; sum[k] += m; s += $" {M[k].n} {m:F2} |"; } views++; Debug.Log($"[AsfaltSehir] {s} hesap {ms / mn:F2} ms, {Instancing.Shown} görünen");
            }
            var t = "DOKUM ORTALAMA:"; for (int k = 0; k < M.Length; k++) t += $" {M[k].n} {sum[k] / views:F2} |"; Debug.Log($"[AsfaltSehir] {t} {Screen.width}x{Screen.height} kalite {Gfx.Q}"); Application.Quit();
        }
    }
}
