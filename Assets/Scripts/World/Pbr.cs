using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace AsfaltSehir
{
    /// <summary>
    /// Taranmış (CC0) malzeme kütüphanesi: Resources/Pbr → üç Texture2DArray (CityPbr.cginc). Dokuların ayarı Assets/Editor/PbrImport.cs, üretimi Tools/pbr_kutuphane.py.
    /// Diziye yalnız dizi=1 malzemeler girer (ekran kartında ~1K × 13 × 3); ötekiler Assets/PbrYedek'te bekler: build'e girmez, bellek tutmaz. Bütün şehirde; Düşük kalitede kapalı.
    /// </summary>
    public static class Pbr
    {
        [Serializable] public class Mat { public string ad; public float boy, normal, renk, puruz, ao; public int dizi; public float[] ort; }
        [Serializable] class Lib { public Mat[] malzemeler; }
        static readonly string[] Order = { "tugla_kirmizi", "tugla_eski", "tugla_londra", "tugla_koyu", "beton_duz", "beton_eski", "siva_boyali", "siva_eski", "tas_yuzey", "asfalt_temiz", "asfalt_eski", "kaldirim_plaka", "granit" };   // CityPbr.cginc P_*
        /// <summary>Uygulandığı bölge (şehir x, z, yarıçap m; bütün şehir) ve ayrıntının bittiği uzaklık (m).</summary>
        public static Vector4 Zone = new Vector4(0, 0, 1e6f, 130);
        public static bool On = Array.IndexOf(Environment.GetCommandLineArgs(), "-pbrKapali") < 0;   // sınama: dokular hiç yüklenmeden çalışma
        public static Mat[] Used { get; private set; }
        static bool ready;

        /// <summary>Açılışta ve kalite değişince (Gfx.Apply).</summary>
        public static void Apply()
        {
            bool on = On && Gfx.Q > 0; if (on && !ready) Load();
            Shader.SetGlobalVector("_PbrZ", new Vector4(Zone.x, -Zone.y, on && ready ? Zone.z : 0, Zone.w));
        }

        public static void Push()
        {
            var A = new Vector4[16]; var B = new Vector4[16];
            for (int k = 0; k < Used.Length; k++) { var m = Used[k]; A[k] = new Vector4(m.ort[0], m.ort[1], m.ort[2], m.renk); B[k] = new Vector4(1 / m.boy, m.puruz, m.normal, m.ao); }
            Shader.SetGlobalVectorArray("_PbrA", A); Shader.SetGlobalVectorArray("_PbrB", B);
        }

        static void Load()
        {
            var t0 = Time.realtimeSinceStartup; var ta = Resources.Load<TextAsset>("Pbr/kutuphane"); if (!ta || !SystemInfo.supports2DArrayTextures || SystemInfo.copyTextureSupport == 0) { On = false; return; }
            Used = JsonUtility.FromJson<Lib>(ta.text).malzemeler.Where(m => m.dizi == 1).ToArray();
            if (!Used.Select(m => m.ad).SequenceEqual(Order)) { Debug.LogError("[AsfaltSehir] Pbr: katman sırası CityPbr.cginc ile uyuşmuyor"); On = false; return; }
            long mem = 0; foreach (var (suf, prop) in new[] { ("_c", "_PbrC"), ("_n", "_PbrN"), ("_m", "_PbrM") })
            {
                Texture2DArray arr = null;
                for (int k = 0; k < Used.Length; k++)
                {
                    var t = Resources.Load<Texture2D>("Pbr/" + Used[k].ad + suf);
                    if (t && !arr)
                    {   // önce Apply(…, true): işlemci kopyası bırakılır; sonra katmanlar ekran kartında kopyalanır (Apply sonradan çağrılırsa siler)
                        arr = new Texture2DArray(t.width, t.height, Used.Length, t.graphicsFormat, TextureCreationFlags.MipChain, t.mipmapCount) { name = "Pbr" + suf, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
                        arr.Apply(false, true);
                    }
                    if (!t || t.graphicsFormat != arr.graphicsFormat || t.width != arr.width || t.mipmapCount != arr.mipmapCount) { Debug.LogError($"[AsfaltSehir] Pbr: {Used[k].ad}{suf} yok ya da biçimi farklı ({(t ? t.graphicsFormat.ToString() : "-")})"); On = false; return; }
                    Graphics.CopyTexture(t, 0, arr, k); Resources.UnloadAsset(t);
                }
                Shader.SetGlobalTexture(prop, arr); mem += (long)(GraphicsFormatUtility.ComputeMipmapSize(arr.width, arr.height, arr.graphicsFormat) * 4f / 3) * arr.depth;
                Debug.Log($"[AsfaltSehir] Pbr{suf}: {arr.width}² × {arr.depth}, {arr.mipmapCount} boy, {arr.graphicsFormat}");
            }
            Push(); ready = true; Debug.Log($"[AsfaltSehir] Pbr: {mem / 1048576f:F0} MB, {(Time.realtimeSinceStartup - t0) * 1000:F0} ms");
        }
    }
}
