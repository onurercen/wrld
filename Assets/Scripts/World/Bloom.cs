using System;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Parlama (CityBloom.shader). Atmosphere.OnRenderImage çağırır; sonucu CityPost film eğrisinden önce ekler.
    /// Ayarlar oynarken Kamera → Atmosphere → Bloom altında değiştirilebilir. Eşik pozlanmış değerdir: 1 ≈ tam aydınlık beyaz yüzey.
    /// Hangi ışık kaynağının ne kadar parlak olduğu burada değil, Emissive.cs'dedir.
    /// </summary>
    [Serializable]
    public class Bloom
    {
        /// <summary>false: eski eşiksiz parlama ve eski ışıma değerleri (karşılaştırma ve geri dönüş).</summary>
        public static bool On = true;

        /// <summary>0 kapalı (yalnız hale yok), 1 düşük, 2 orta (varsayılan; aşağıdaki değerler), 3 yüksek. Preset ile değiştirilir.</summary>
        public static int Level = 2;
        public void Preset(int l) { Level = l; if (l == 0) return; threshold = new[] { 0, 1.2f, 1, .9f }[l]; intensity = new[] { 0, .14f, .26f, .42f }[l]; dayThreshold = new[] { 0, 1.8f, 1.6f, 1.4f }[l]; dayIntensity = new[] { 0, .03f, .05f, .08f }[l]; radius = new[] { 0, .7f, .8f, .88f }[l]; }
        [Header("Gece")]
        [Range(0, 4)] public float threshold = 1;
        [Range(0, .5f)] public float intensity = .26f;
        [Header("Gündüz, yer altı ve iç mekân")]
        [Range(0, 4)] public float dayThreshold = 1.6f;
        [Range(0, .5f)] public float dayIntensity = .05f;
        [Header("Ortak")]
        [Tooltip("Eşiğin çevresindeki yumuşak geçiş")] [Range(0, 1)] public float knee = .5f;
        [Tooltip("Yayılma: 0 dar hale, 1 geniş")] [Range(0, 1)] public float radius = .8f;
        [Tooltip("Eşiğin altındaki ışığın payı: merceğin genel saçılması")] [Range(0, 1)] public float scatter = .1f;
        [Tooltip("En parlak pikselin sayılacağı üst sınır")] [Range(2, 40)] public float cap = 12;

        static readonly int P = Shader.PropertyToID("_BlP"), TAP = Shader.PropertyToID("_BlTap"), UP = Shader.PropertyToID("_BlUp"), TEX = Shader.PropertyToID("_Bloom"), K = Shader.PropertyToID("_BloomK"), A = Shader.PropertyToID("_BloomA");
        const int MAX = 8; const int LAST = 24;   // en küçük kademe ~16 satır: hale her çözünürlükte ekranın aynı payını kaplar
        readonly RenderTexture[] mip = new RenderTexture[MAX]; Material mat; RenderTextureFormat fmt;

        /// <summary>src → parlama → dst. post: CityPost; night 0–1.</summary>
        public void Render(RenderTexture src, RenderTexture dst, Material post, float night, int quality)
        {
            if (!mat)
            {
                mat = new Material(Shader.Find("Hidden/AsfaltSehir/CityBloom"));
                fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGBHalf;   // yarı bant genişliği
            }
            if (Level == 0) { post.SetTexture(TEX, Texture2D.blackTexture); post.SetFloat(A, 1); post.SetFloat(K, 0); Graphics.Blit(src, dst, post, 5); return; }
            int step = quality == 0 || Level == 1 ? 4 : 2, w = src.width, h = src.height, n = 0; var s = src;
            mat.SetVector(P, new Vector4(Mathf.Lerp(dayThreshold, threshold, night), Mathf.Max(knee, 1e-3f), scatter, cap)); mat.SetFloat(TAP, step / 2); mat.SetFloat(UP, radius);
            do
            {
                w = Mathf.Max(2, w / step); h = Mathf.Max(2, h / step); step = 2;
                var t = RenderTexture.GetTemporary(w, h, 0, fmt, RenderTextureReadWrite.Linear); t.filterMode = FilterMode.Bilinear; t.wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(s, t, mat, n == 0 ? 0 : 1); mip[n++] = s = t;
            } while (n < MAX && h >= LAST);
            float sum = 1, q = 1; for (int k = 1; k < n; k++) sum += q *= radius;   // yayılma değişince toplam ışık aynı kalır
            for (int k = n - 1; k > 0; k--) Graphics.Blit(mip[k], mip[k - 1], mat, 2);
            post.SetTexture(TEX, mip[0]); post.SetFloat(A, 1); post.SetFloat(K, Mathf.Lerp(dayIntensity, intensity, night) / sum); Graphics.Blit(src, dst, post, 5);
            for (int k = 0; k < n; k++) { RenderTexture.ReleaseTemporary(mip[k]); mip[k] = null; }
        }
    }
}
