using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Düzlemsel yansımanın ayarları: yüzey başına görünüş (Surfaces → CityPlanar.cginc) ve kalite düzeyleri (Levels). Davranış burada değildir.
    /// </summary>
    public sealed partial class PlanarReflection
    {
        // ---------------------------------------------------------------- yüzey ayarları
        /// <summary>k: yansıma gücü · puruz: yansıtan tabakanın pürüzü (0 ayna) · bulanik: pürüzün bulanıklığa etkisi · karisim: düzlemsel yansımanın eski yaklaşık çevreye (CityEnv) üstünlüğü, 0–1.</summary>
        public sealed class Surface { public string ad; public float k, puruz, bulanik, karisim; }
        /// <summary>Sıra CityPlanar.cginc'teki PS_ sabitleriyle aynı. Malzemenin rengi, F0'ı ve metalliği burada değildir: yansıma onların Fresnel'iyle çarpılır.</summary>
        public static readonly Surface[] Surfaces = {
            new Surface { ad = "su",       k = 1,   puruz = 0,    bulanik = 1, karisim = 1 },      // pürüzü dalgadan hesaplanır
            new Surface { ad = "golet",    k = 1,   puruz = .07f, bulanik = 1, karisim = 1 },
            new Surface { ad = "birikinti",k = 1,   puruz = .06f, bulanik = 1, karisim = 1 },
            new Surface { ad = "yol",      k = .9f, puruz = .38f, bulanik = 1, karisim = 1 },      // ıslak asfalt filmi
            new Surface { ad = "kaldirim", k = .8f, puruz = .3f,  bulanik = 1, karisim = 1 },      // ıslak taş
            new Surface { ad = "metal",    k = .9f, puruz = .28f, bulanik = 1, karisim = 1 },      // ıslak rögar, ızgara, kapak
            new Surface { ad = "mermer",   k = 2.2f, puruz = .1f, bulanik = 1, karisim = .9f },    // cilalı taş
            new Surface { ad = "ahsap",    k = 1.8f, puruz = .2f,  bulanik = 1, karisim = .9f },    // cilalı parke
        };
        public const int MARBLE = 6, WOOD = 7;
        public static void Push() { var a = new Vector4[8]; for (int k = 0; k < Surfaces.Length; k++) { var s = Surfaces[k]; a[k] = new Vector4(s.k, s.puruz, s.bulanik, s.karisim); } Shader.SetGlobalVectorArray("_PlanarS", a); }

        // ---------------------------------------------------------------- kalite
        /// <summary>coz: ekranın payı olarak çözünürlük · hz: saniyede en çok yenileme (0 = her kare) · uzak: görüş (m) · ufak: SMALL katmanının uzaklığı (m) · esya: ortak modellerin uzaklığı (m, 0 = yok) · sade: ortak modellerde ayrıntı düzeyi uzaklık çarpanı · lod: LODGroup payı · yuva: aynı anda en çok düzlem · aa: dokunun kenar yumuşatması (ince çizgiler kamera oynarken titremesin).</summary>
        public sealed class Level { public string ad; public float coz, hz, uzak, ufak, esya, sade, lod; public int yuva, aa = 1; }
        public static readonly Level[] Levels = {
            new Level { ad = "Kapalı" },
            new Level { ad = "Düşük",      coz = .2f,  hz = 20, uzak = 180, ufak = 20,  esya = 0,   sade = 2,    lod = .4f, yuva = 1 },
            new Level { ad = "Orta",       coz = .25f, hz = 30, uzak = 262, ufak = 35,  esya = 0,   sade = 2,    lod = .5f, yuva = 1 },
            new Level { ad = "Yüksek",     coz = .5f,  hz = 60, uzak = 262, ufak = 70,  esya = 150, sade = 1.6f, lod = .7f, yuva = 2, aa = 2 },
            new Level { ad = "Çok yüksek", coz = .75f, hz = 0,  uzak = 520, ufak = 160, esya = 300, sade = 1.2f, lod = 1,   yuva = 2, aa = 4 },
        };
        /// <summary>Menü sırası: 0 oyun kalitesine göre (Düşük → kapalı, Orta → Orta…), sonra Levels.</summary>
        public static string Name => Save.yan <= 0 ? "Otomatik (" + L.ad + ")" : L.ad;
        public static Level L => Levels[Save.yan > 0 ? Mathf.Min(Save.yan - 1, Levels.Length - 1) : Gfx.Q == 0 ? 0 : Gfx.Q + 1];
    }
}
