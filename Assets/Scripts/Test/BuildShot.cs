using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Build'de duman testi: AsfaltSehir.exe -asfaltBuildShot &lt;klasör&gt; → sokak, taksi, duraklatma, harita görüntüleri ve
    /// kare süresi Player.log'a; sonra kapanır. Kayıt dosyasına dokunmaz (Save.Testing). Normal açılışta hiçbir şey yapmaz.
    /// </summary>
    public class BuildShot : MonoBehaviour
    {
        string dir;
        public static void Install()
        {
            var a = Environment.GetCommandLineArgs(); int k = Array.IndexOf(a, "-asfaltBuildShot");
            if (k < 0 || k + 1 >= a.Length) return;
            var b = new GameObject("BuildShot").AddComponent<BuildShot>(); b.dir = a[k + 1]; Directory.CreateDirectory(b.dir);
        }
        static void Log(string s) => Debug.Log("[AsfaltSehir] " + s);

        IEnumerator Shot(string n)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png"));
            Log($"görüntü {n}: kare {Time.frameCount}, {Screen.width}×{Screen.height}");
        }

        IEnumerator Start()
        {
            Log($"build testi: {Application.platform} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} · sürüm {Application.unityVersion}");
            yield return new WaitForSecondsRealtime(6);
            float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
            yield return new WaitForSecondsRealtime(3);
            Log($"ÖLÇÜM sokak: {(Time.frameCount - f0) / (Time.realtimeSinceStartup - t0):F0} fps");
            yield return Shot("build0_sokak");
            var pl = FindAnyObjectByType<PlayerController>();
            pl.x = 8.5f; pl.z = 27; pl.y = Net.GY(8.5f, 27);   // başlangıçtaki taksinin yanı
            yield return null;
            var it = pl.Interaction(); Log("ipucu: " + it.text); it.fn?.Invoke(); Log("arabada: " + pl.inCar);
            GameInput.ForceMove = new Vector2(0, 1);
            yield return new WaitForSecondsRealtime(3);
            GameInput.ForceMove = null;
            Log($"sürüş: {Hud.Speed:F0} km/h");
            yield return Shot("build1_surus");
            yield return new WaitForSecondsRealtime(1);
            PauseMenu.Show();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("build2_duraklat");
            // çözünürlük adımı (pencere modunda; tam ekrana geçilmez, ekranı kırpıştırmasın)
            var r0 = Gfx.Current; Log($"ekran: {r0.x}×{r0.y} tam ekran {Gfx.Full}, {Gfx.Resolutions().Count} çözünürlük");
            Gfx.StepRes(-1); yield return new WaitForSecondsRealtime(1);
            Log($"çözünürlük ◀: {Screen.width}×{Screen.height}");
            yield return Shot("build2_kucuk");
            Gfx.StepRes(1); yield return new WaitForSecondsRealtime(1);
            Log($"çözünürlük ▶: {Screen.width}×{Screen.height}");
            yield return new WaitForSecondsRealtime(.5f);
            PauseMenu.Hide(); FindAnyObjectByType<CityMap>().OpenMap();
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("build3_harita");
            yield return new WaitForSecondsRealtime(.5f);
            FindAnyObjectByType<CityMap>().CloseMap(); Clock.tod = .75f;
            yield return new WaitForSecondsRealtime(2);
            yield return Shot("build4_gece");
            yield return new WaitForSecondsRealtime(1);
            Log("build testi bitti");
            Application.Quit();
        }
    }
}
