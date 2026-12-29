using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Gece-gündüz (JS: updateSky). Gün saati Clock.tod (DAY = 480 sn; PlayerController ilerletir, menü/duraklatmada durur).
    /// Güneş yönü (cos a, sin a, .4), a = tod·2π; gök/sis rengi gündüz → alacakaranlık → gece; yarım küre ışığı .3+.4·gün;
    /// güneş (gece ay: ters yön, .18, mavimsi); ışıyan malzemeler: cephe pencereleri (_CityNight global, CityWall), sokak
    /// lambaları ×1,4, farlar .3+gece, stoplar .3+gece·.8, tren pencere bandı gece·.9 (yer altında hep .9), saat kadranları gece·.8.
    /// Unity'ye özel: gök, güneş rengi, ortam ışığı ve pozlama Atmosphere'de; en yakın sokak lambalarında gerçek
    /// nokta ışıklar (havuz), oyuncunun arabasında far ışığı. Yer altında/iç mekânda (Metro env ≠ sokak) yalnız malzemeler güncellenir.
    /// </summary>
    [DefaultExecutionOrder(200)]   // CameraRig → Metro.ApplyEnv'den sonra
    public class DayNight : MonoBehaviour
    {
        public static float Night, Day, SunY;
        static readonly List<(Material m, string k)> mats = new List<(Material, string)>();
        static bool under;

        /// <summary>Gece/gündüze göre ışıması değişen malzeme. k: nlamp, nclock, ntband, nbus, nhead, ntail; nneon: renk sabit, yalnız şiddeti artar.</summary>
        public static void Register(Material m, string k) { if (!m) return; mats.Add((m, k)); Set(m, k); }

        static void Set(Material m, string k)
        {
            Emissive.Apply(m, k); Color c; float n = Night;
            switch (k)
            {
                case "nlamp": c = Ct.Hex(0xffd890) * n * 1.4f; break;
                case "nclock": c = Ct.Hex(0xffe9b0) * n * .8f; break;
                case "ntband": c = Ct.Hex(0xffe7b0) * (under ? .9f : n * .9f); break;
                case "nbus": c = Ct.Hex(0xffe9c0) * n * .38f; break;
                case "nhead": c = Ct.Hex(0xfff6d8) * (.3f + n); break;
                case "ntail": c = Ct.Hex(0xff2020) * (.3f + n * .8f); break;
                default: return;
            }
            m.SetColor("_Emission", c);
        }

        static readonly Color skyDay = Ct.Hex(0xa7bfd3), skyDusk = Ct.Hex(0xe99a6b), skyNight = Ct.Hex(0x10142a);

        Light sun, carLight; Camera cam; PlayerController pl;
        readonly Light[] pool = new Light[8];
        const float LRANGE = 17; readonly Vector4[] lampP = new Vector4[8];
        /// <summary>Yanan ışıklar gölgelendiriciye: örneklenen eşya (Instancing) ek ışık geçişi almaz, lambaları taban geçişinde toplar (CityLight.cginc → CityLamps).</summary>
        void ShareLights()
        {
            int n = 0; foreach (var l in pool) if (l.enabled) { var p = l.transform.position; lampP[n++] = new Vector4(p.x, p.y, p.z, 1 / (LRANGE * LRANGE)); }
            Shader.SetGlobalFloat("_LampN", n); if (n > 0) { Shader.SetGlobalVectorArray("_LampP", lampP); Shader.SetGlobalVector("_LampC", pool[0].color * pool[0].intensity); }
            if (!carLight.enabled) { Shader.SetGlobalVector("_SpotC", Vector4.zero); return; }
            var t = carLight.transform; Vector4 q = t.position, d = t.forward, c = carLight.color * carLight.intensity; q.w = 1 / (carLight.range * carLight.range); d.w = Mathf.Cos(carLight.spotAngle * .5f * Mathf.Deg2Rad); c.w = 1;
            Shader.SetGlobalVector("_SpotP", q); Shader.SetGlobalVector("_SpotD", d); Shader.SetGlobalVector("_SpotC", c);
        }
        readonly List<(float d, Vector3 p)> near = new List<(float, Vector3)>();
        float poolT;

        void Start()
        {
            sun = PauseMenu.Sun; cam = Camera.main; pl = FindAnyObjectByType<PlayerController>();
            QualitySettings.pixelLightCount = pool.Length + 2;
            var root = new GameObject("Lamba isiklari").transform; root.SetParent(transform, false);
            for (int k = 0; k < pool.Length; k++)
            {
                var l = new GameObject("lamba " + k).AddComponent<Light>(); l.transform.SetParent(root, false);
                l.type = LightType.Point; l.range = LRANGE; l.cullingMask = ~(1 << Instancing.UNLITL); l.color = Atmosphere.Lin(Ct.Hex(0xffd49a)); l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.enabled = false;
                pool[k] = l;
            }
            carLight = new GameObject("Far").AddComponent<Light>(); carLight.transform.SetParent(transform, false);
            carLight.type = LightType.Spot; carLight.cullingMask = ~(1 << Instancing.UNLITL); carLight.range = 45; carLight.spotAngle = 70; carLight.innerSpotAngle = 35; carLight.color = Atmosphere.Lin(Ct.Hex(0xfff3dd));
            carLight.shadows = LightShadows.None; carLight.renderMode = LightRenderMode.ForcePixel; carLight.enabled = false;
        }

        void LateUpdate()
        {
            using var _perf = Perf.DayNight.Auto();
            float a = Clock.tod * Mathf.PI * 2;
            var sd = new Vector3(Mathf.Cos(a), Mathf.Sin(a), .4f).normalized; float sy = sd.y; SunY = sy;
            Color sky;
            if (sy > .25f) { sky = skyDay; }
            else if (sy > 0) { sky = Color.Lerp(skyDusk, skyDay, sy / .25f); }
            else if (sy > -.2f) { sky = Color.Lerp(skyNight, skyDusk, (sy + .2f) / .2f); }
            else { sky = skyNight; }
            Day = Mathf.Clamp01(sy * 4); Night = 1 - Mathf.Clamp01((sy + .05f) * 6);
            Shader.SetGlobalFloat("_CityNight", Night);

            under = Metro.I != null && Metro.I.EnvMode > 0;
            Emissive.Push(!under); foreach (var (m, k) in mats) if (m) Set(m, k);

            if (under || !sun || !cam)
            {   // yer altı / ev / sinema: ortamı Metro.ApplyEnv yönetir
                foreach (var l in pool) l.enabled = false; carLight.enabled = false; ShareLights(); if (under && Atmosphere.I) Atmosphere.I.Indoor();
                return;
            }

            var sunU = Ct.W(sd.x, sd.y, sd.z); RenderSettings.fogColor = sky;   // sis rengi artık yalnız harita/test için: hava perspektifi göğün kendisinden (CityLight)
            sun.transform.rotation = Quaternion.LookRotation(sy > -.012f ? -sunU : sunU);
            if (Atmosphere.I) Atmosphere.I.Street(sunU, sun, Night);   // güneş rengi, ortam, pozlama, bulutlar

            var sk = CityAssets.Sky;
            if (sk) { sk.SetVector("_SunDir", sunU); sk.SetColor("_SunCol", Atmosphere.SunTint); sk.SetFloat("_Stars", Mathf.Clamp01(-sy * 5)); sk.SetFloat("_Moon", 1); }

            Lamps();
            CarLight(); ShareLights();
        }

        /// <summary>Kameraya en yakın sokak lambalarına havuzdan nokta ışık (yalnız gece; 0,2 sn'de bir seçilir).</summary>
        void Lamps()
        {
            bool on = Night > .05f && ChunkManager.I;
            if (!on) { foreach (var l in pool) l.enabled = false; return; }
            if ((poolT -= Time.unscaledDeltaTime) <= 0)
            {
                poolT = .2f; near.Clear();
                var cp = cam.transform.position; float cx = cp.x, cz = -cp.z;
                foreach (var ch in ChunkManager.I.Chunks)
                {
                    if (Mathf.Abs((ch.i + .5f) * B - cx) > 140 || Mathf.Abs((ch.j + .5f) * B - cz) > 140) continue;
                    foreach (var p in ch.lamps) { float d = (p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz); if (d < 90 * 90) near.Add((d, p)); }
                }
                near.Sort((u, v) => u.d.CompareTo(v.d)); if (Atmosphere.I) Atmosphere.I.vol.Lamps(near);
                for (int k = 0; k < pool.Length; k++)
                {
                    if (k < near.Count) { pool[k].transform.position = Ct.W(near[k].p.x, near[k].p.y - .4f, near[k].p.z); pool[k].enabled = true; }
                    else pool[k].enabled = false;
                }
            }
            foreach (var l in pool) l.intensity = 2.6f * Night / Atmosphere.Exposure;
        }

        /// <summary>Unity'ye özel: oyuncu kendi arabasındayken gece far ışığı.</summary>
        void CarLight()
        {
            var c = pl && pl.inCar ? pl.pcar : Shift.TramOn ? Shift.tram.Lead : null;
            if (c == null || Night < .05f) { carLight.enabled = false; return; }
            float fx = Mathf.Sin(c.h), fz = Mathf.Cos(c.h), nose = c.bl ? 5.7f : 2.4f;
            carLight.transform.position = Ct.W(c.x + fx * nose, c.bl ? 1.4f : 1, c.z + fz * nose);
            carLight.transform.rotation = Quaternion.LookRotation(Ct.W(fx, -.2f, fz));
            carLight.intensity = 2.8f * Night / Atmosphere.Exposure; carLight.enabled = true;
        }
    }
}
