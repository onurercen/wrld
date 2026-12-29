using System;
using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Hacimsel ışık (CityVol.shader): havadaki pusun güneşi, sokak lambalarını ve farları göze saçması. Düşük çözünürlükte, derinliğe göre ışın yürütülür;
    /// sonucu CityPost'un son geçişi derinliğe duyarlı büyütüp pozlamadan önce ekler. Güneşin gölgesi şehir yükseklik haritasından (_GIS), lamba ve
    /// farın duvar arkasında kalması _GIH'ten. Işık şiddetleri sahnedekiyle aynıdır (DayNight): koni kendi başına parlaklık uydurmaz.
    /// On = false ya da "Kapalı": geçiş hiç çalışmaz, görüntü eskisinin aynısı.
    /// </summary>
    [Serializable]
    public class Volumetric
    {
        public static bool On = true;

        // ---------------------------------------------------------------- kalite
        /// <summary>bol: çözünürlük böleni · gunes: güneş ışınındaki adım · uzak: güneşin yürüdüğü uzaklık (m) · lamba / araba: en çok kaç ışık · adim: ışık başına adım.</summary>
        public sealed class Level { public string ad; public int bol, gunes, lamba, araba, adim; public float uzak; }
        public static readonly Level[] Levels = {
            new Level { ad = "Kapalı" },
            new Level { ad = "Düşük",  bol = 4, gunes = 8,  uzak = 140, lamba = 4,  araba = 1, adim = 4 },
            new Level { ad = "Orta",   bol = 3, gunes = 14, uzak = 200, lamba = 8,  araba = 3, adim = 5 },
            new Level { ad = "Yüksek", bol = 2, gunes = 20, uzak = 260, lamba = 12, araba = 5, adim = 6 },
            new Level { ad = "Ultra",  bol = 2, gunes = 40, uzak = 300, lamba = 16, araba = 8, adim = 10 },
        };
        /// <summary>Menü sırası: 0 oyun kalitesine göre (Düşük → kapalı, Orta → Düşük…), sonra Levels.</summary>
        public static string Name => Save.hac <= 0 ? "Otomatik (" + L.ad + ")" : L.ad;
        public static Level L => Levels[Mathf.Clamp(Save.hac > 0 ? Save.hac - 1 : Gfx.Q, 0, Levels.Length - 1)];

        // ---------------------------------------------------------------- hava
        [Header("Pus (1/m): sokak düzeyindeki saçılma")]
        [Range(0, .02f)] public float dry = .0022f;
        [Range(0, .03f)] public float wet = .005f;
        [Tooltip("Güneş ufuktayken ve gece eklenen, yere ve suya yatan sis")] [Range(0, .02f)] public float mist = .0022f;
        [Header("Kaynak payları (1 = sahnedeki ışığın kendisi)")]
        [Range(0, 4)] public float sun = 2.2f;
        [Range(0, 6)] public float lamps = 2.4f;
        [Range(0, 12)] public float beams = 4.5f;

        // ---------------------------------------------------------------- ışık yuvaları: seçim değişince koni yavaşça açılır, söner
        const int LN = 16, SN = 8; const float LRANGE = 17, SRANGE = 45;
        struct Lamp { public Vector3 p; public float w; public bool on; }
        struct Beam { public Car c; public float w; public bool on; }
        readonly Lamp[] lamp = new Lamp[LN]; readonly Beam[] beam = new Beam[SN]; readonly List<(float d, Car c)> cars = new List<(float, Car)>(); float carT;
        readonly Vector4[] lampP = new Vector4[LN], spotP = new Vector4[SN], spotD = new Vector4[SN];
        static readonly Comparison<(float d, Car c)> ByD = (a, b) => a.d.CompareTo(b.d);

        static readonly int P = Shader.PropertyToID("_VolP"), RAY = Shader.PropertyToID("_VolRay"), CAM = Shader.PropertyToID("_VolCam"), SUN = Shader.PropertyToID("_VolSun"), LP = Shader.PropertyToID("_VolLampP"), LC = Shader.PropertyToID("_VolLampC"), SP = Shader.PropertyToID("_VolSpotP"), SD = Shader.PropertyToID("_VolSpotD"), SC = Shader.PropertyToID("_VolSpotC"), N = Shader.PropertyToID("_VolN"), TEX = Shader.PropertyToID("_Vol"), TX = Shader.PropertyToID("_VolTx");
        Material mat; RenderTexture rt; readonly Color lampCol = Atmosphere.Lin(Ct.Hex(0xffd49a)), headCol = Atmosphere.Lin(Ct.Hex(0xfff3dd)); int nl, ns;

        /// <summary>DayNight, lamba havuzunu seçince: near kameraya uzaklığa göre sıralı lambalar.</summary>
        public void Lamps(List<(float d, Vector3 p)> near)
        {
            int n = Mathf.Min(On ? L.lamba : 0, near.Count);
            for (int s = 0; s < LN; s++) lamp[s].on = false;
            for (int k = 0; k < n; k++)
            {
                var p = Ct.W(near[k].p.x, near[k].p.y - .4f, near[k].p.z); int at = -1, free = -1;
                for (int s = 0; s < LN; s++) { if (lamp[s].w > 0 && lamp[s].p == p) { at = s; break; } if (free < 0 && lamp[s].w <= 0 && !lamp[s].on) free = s; }
                if (at < 0) { if (free < 0) continue; at = free; lamp[at].p = p; lamp[at].w = 0; }
                lamp[at].on = true;
            }
        }

        void Pick(Camera cam, PlayerController pl, int max)
        {
            var o = cam.transform.position; var f = cam.transform.forward; cars.Clear();
            foreach (var c in Cars.all)
            {
                if (c.bike || c.parked && c != pl.pcar || c.tram) continue; var d = Ct.W(c.x, 1, c.z) - o; float m = d.magnitude; if (m > 80) continue;
                if (c == pl.pcar) m = -1; else if (Vector3.Dot(d, f) < -25) continue; cars.Add((m, c));
            }
            cars.Sort(ByD); for (int s = 0; s < SN; s++) beam[s].on = false;
            for (int k = 0; k < Mathf.Min(max, cars.Count); k++)
            {
                var c = cars[k].c; int at = -1, free = -1; for (int s = 0; s < SN; s++) { if (beam[s].c == c) { at = s; break; } if (free < 0 && beam[s].c == null) free = s; }
                if (at < 0) { if (free < 0) continue; at = free; beam[at].c = c; beam[at].w = 0; } beam[at].on = true;
            }
        }

        /// <summary>Kare sonunda, parlamadan önce (Atmosphere.OnRenderImage). Sonuç dokusunu post'a bağlar; Done bırakır.</summary>
        public void Render(Camera cam, PlayerController pl, Material post, Vector4 sunCol, float night, float sunY)
        {
            var l = L; if (!On || l.bol == 0 || !cam) { post.SetVector(TX, Vector4.zero); return; }
            if (!mat) mat = new Material(Shader.Find("Hidden/AsfaltSehir/CityVol"));
            float dt = Time.unscaledDeltaTime * 2.5f, low = 1 - Mathf.Clamp01(Mathf.Abs(sunY) * 3);
            // ---- lambalar ve farlar (yalnız gece)
            nl = ns = 0;
            if (night > .05f)
            {
                for (int s = 0; s < LN; s++) { lamp[s].w = Mathf.Clamp01(lamp[s].w + (lamp[s].on ? dt : -dt)); if (lamp[s].w > 0) { var p = lamp[s].p; lampP[nl++] = new Vector4(p.x, p.y, p.z, lamp[s].w); } }
                if (pl && (carT -= Time.unscaledDeltaTime) <= 0) { carT = .2f; Pick(cam, pl, l.araba); }
                for (int s = 0; s < SN; s++)
                {
                    var c = beam[s].c; if (c == null) continue; if (!c.g) { beam[s] = default; continue; }
                    beam[s].w = Mathf.Clamp01(beam[s].w + (beam[s].on ? dt : -dt)); if (beam[s].w <= 0) { if (!beam[s].on) beam[s] = default; continue; }
                    float fx = Mathf.Sin(c.h), fz = Mathf.Cos(c.h), nose = c.bl ? 5.7f : 2.4f; Vector3 q = Ct.W(c.x + fx * nose, (c.bl ? 1.1f : .8f) + Net.GY(c.x, c.z), c.z + fz * nose), d = Ct.W(fx, -.06f, fz).normalized;
                    spotP[ns] = new Vector4(q.x, q.y, q.z, beam[s].w); spotD[ns++] = d;
                }
            }
            else { for (int s = 0; s < LN; s++) lamp[s].w = 0; for (int s = 0; s < SN; s++) beam[s] = default; }
            float sc = Mathf.Max(sunCol.x, Mathf.Max(sunCol.y, sunCol.z)) * Atmosphere.Exposure; int steps = sc > .03f ? l.gunes : 0;   // ay ışığının saçılması görünmez: hiç yürünmez
            if (steps == 0 && nl == 0 && ns == 0) { post.SetVector(TX, Vector4.zero); return; }

            int w = Mathf.Max(8, cam.pixelWidth / l.bol), h = Mathf.Max(8, cam.pixelHeight / l.bol); var pr = cam.projectionMatrix; float inv = 1 / Atmosphere.Exposure;
            mat.SetVector(P, new Vector4(Mathf.Lerp(dry, wet, Gfx.WetK), mist * Mathf.Max(low, night), l.uzak, l.adim)); mat.SetVector(RAY, new Vector4(1 / pr.m00, 1 / pr.m11, w, h)); mat.SetMatrix(CAM, cam.cameraToWorldMatrix);
            mat.SetVector(SUN, new Vector4(sunCol.x, sunCol.y, sunCol.z, 0) * sun); mat.SetVector(N, new Vector4(steps, nl, ns, 0));
            mat.SetVectorArray(LP, lampP); mat.SetVector(LC, lampCol * (2.6f * night * inv * lamps)); mat.SetVectorArray(SP, spotP); mat.SetVectorArray(SD, spotD); mat.SetVector(SC, headCol * (2.8f * night * inv * beams));
            var a = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); a.filterMode = rt.filterMode = FilterMode.Point; a.wrapMode = rt.wrapMode = TextureWrapMode.Clamp;
            Graphics.Blit(null, a, mat, 0); Graphics.Blit(a, rt, mat, 1); RenderTexture.ReleaseTemporary(a);
            post.SetTexture(TEX, rt); post.SetVector(TX, new Vector4(1f / w, 1f / h, w, h));
        }
        public void Done() { if (rt) { RenderTexture.ReleaseTemporary(rt); rt = null; } }
    }
}
