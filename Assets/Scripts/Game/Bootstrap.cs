using UnityEngine;
using UnityEngine.Rendering;

namespace AsfaltSehir
{
    /// <summary>
    /// Sahneyi koddan kurar: herhangi bir (boş) sahnede Play'e basmak yeter.
    /// JS'deki "sahne" bölümü: sis, gökyüzü rengi, yarım küre ışığı, güneş + gölge.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<PlayerController>()) return; // sahne zaten kurulu

            // eski kamera/ışıkları kaldır
            foreach (var c in Object.FindObjectsByType<Camera>()) Object.Destroy(c.gameObject);
            foreach (var l in Object.FindObjectsByType<Light>()) Object.Destroy(l.gameObject);

            Save.Load(); Economy.Reset(); Mission.Reset(); Shift.Reset(); BoatRace.Reset();   // oyuncu kaydı (PlayerController.Start sahip olunan arabayı buna göre koyar)
            new GameObject("Kayit").AddComponent<SaveKeeper>();

            var sky = Ct.Hex(0x9cc4e4);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 90;
            RenderSettings.fogEndDistance = City.B * City.CR * .98f;
            RenderSettings.skybox = null;   // gökyüzü malzemesi CityAssets.Init'ten sonra (aşağıda) atanır
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Ct.Hex(0xcfe6ff) * .6f;
            RenderSettings.ambientEquatorColor = Color.Lerp(Ct.Hex(0xcfe6ff), Ct.Hex(0x4a4640), .5f) * .6f;
            RenderSettings.ambientGroundColor = Ct.Hex(0x4a4640) * .6f;
            // gölge mesafesi/çözünürlüğü, MSAA, kare sınırı: Gfx.Apply (aşağıda PauseMenu.Apply içinden; kayıttaki kalite ayarı)

            var sunGo = new GameObject("Gunes");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Ct.Hex(0xfff1d6);
            sun.intensity = 1;
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = .05f;
            sunGo.transform.rotation = Quaternion.Euler(50, -35, 0);   // DayNight her kare gün saatine göre çevirir
            PauseMenu.Sun = sun; PauseMenu.Apply();   // kayıttaki gölge/ses ayarı
            new GameObject("Duraklat").AddComponent<PauseMenu>(); // TODO(aşama 7): gün/gece döngüsü

            var world = new GameObject("Sehir");
            ChunkManager.RegisterExtras();   // Unity'ye özel ek simge yapıların blokları
            world.AddComponent<ChunkManager>();
            world.AddComponent<Landmarks>();
            world.AddComponent<Metro>();
            world.AddComponent<RiverWorld>();   // Unity'ye özel: Thames tekne yarışı
            world.AddComponent<CableCar>();   // Unity'ye özel teleferik
            world.AddComponent<Traffic>();
            world.AddComponent<Tramlink>();   // Unity'ye özel: Wimbledon ↔ Croydon tramvayı
            world.AddComponent<Peds>();
            world.AddComponent<Instancing>();   // Unity'ye özel: ortak modellerin GPU instancing çizimi
            world.AddComponent<Foliage>();   // Unity'ye özel: dikili çim
            world.AddComponent<Life>();   // Unity'ye özel: yerinde duran şehir halkı, duraklar, bisikletliler, güvercinler
            world.AddComponent<DayNight>();   // gece-gündüz (JS: updateSky)

            var camGo = new GameObject("Kamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;   // Unity'ye özel: gradyanlı gök + güneş (CitySky); yer altında Metro.ApplyEnv düz renge çevirir
            cam.backgroundColor = sky;
            RenderSettings.skybox = CityAssets.Sky;
            cam.cullingMask = ~(1 << Metro.UL);   // yer altı (JS katman 1) sokaktan görünmez; aşama 6b metroda değişir
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraRig>(); camGo.AddComponent<Atmosphere>(); camGo.AddComponent<PlanarReflection>();   // Unity'ye özel: gök, dolaylı ışık, gölge, film eğrisi

            var player = new GameObject("Oyuncu");
            var pc = player.AddComponent<PlayerController>();
            new GameObject("HUD").AddComponent<Hud>();
            new GameObject("Ses").AddComponent<Sfx>();   // sentezlenmiş sesler (JS: yalnız chime)
            new GameObject("Radyo").AddComponent<Radio>();   // araba radyosu (koddan bestelenen müzik)
            new GameObject("Harita").AddComponent<CityMap>();
            new GameObject("Dokunmatik").AddComponent<TouchControls>();   // joystick + düğmeler (dokunmatik ekranda)
            BuildShot.Install();   // yalnız -asfaltBuildShot ile (build duman testi)

            // başlangıçta yakın blokları hemen kur (ilk karede boşluk görünmesin)
            ChunkManager.I.UpdateChunks(pc.x, pc.z, 30);
            // JS: başla düğmesindeki karşılama
            Hud.Toast(Save.FromTL > 0 ? $"Paran sterline çevrildi · {Save.FromTL:0} TL → {Mission.Fmt(Save.m)}" : Save.Loaded && Save.n > 0 ? "Tekrar hoş geldin · " + Mission.Fmt(Save.m) : Save.Loaded ? "Kayıt yüklendi · " + Mission.Fmt(Save.m) : "Yanındaki siyah taksiye bin (E)");
        }
    }
}
