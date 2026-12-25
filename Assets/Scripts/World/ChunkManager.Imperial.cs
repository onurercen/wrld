using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Imperial College London, South Kensington (Unity'ye özel; sehir.html'de yok). Royal Albert Hall (-10,1) ile Natural History
    /// Museum (-9,2) arasındaki boş bloklardan ilk uygun olana kurulur. Gerçekteki dizilişe göre:
    ///  • Queen's Tower: 1887'den kalan Imperial Institute'un tek kulesi; taş gövde, köşe payeleri, kemerli çan katı, bakır kubbe ve fener (~87 m),
    ///  • Queen's Lawn: kulenin önünde çim ve yürüyüş yolları,
    ///  • Sherfield Building: arkada uzun, 1960'lar beton ve cam bloğu,
    ///  • ana giriş (Exhibition Road): camlı, beyaz kanatlı modern bina ve IMPERIAL tabelası.
    /// </summary>
    public partial class ChunkManager
    {
        const string IMPERIAL = "ximperial";
        static readonly (int i, int j)[] IMPERIAL_AT = { (-10, 2), (-9, 1), (-11, 2), (-10, 3), (-8, 1), (-11, 1), (-9, 3) };
        static (int i, int j) imperialBlk = (int.MinValue, 0);

        /// <summary>İlk uygun (sıradan, dükkânsız, istasyon kesiksiz, başka simge yok) bloğu Imperial yap.</summary>
        static void RegisterImperial()
        {
            foreach (var (i, j) in IMPERIAL_AT)
            {
                var f = GetBlockInfo(i, j);
                if (f.kind != BlockKind.Normal || f.shop != null || Metro.CutsAt(i, j) != null || LM.ContainsKey((i, j))) continue;
                LM[(i, j)] = IMPERIAL; imperialBlk = (i, j);
                ExtraLabels.Add(new Landmarks.Label { name = "Imperial College London", x = i * B + B / 2, z = j * B + B / 2 });
                Debug.Log($"[AsfaltSehir] Imperial College: blok {i},{j}");
                return;
            }
            Debug.LogWarning("[AsfaltSehir] Imperial College: South Kensington'da uygun blok yok, atlandı");
        }

        static bool ImperialExtra(Ctx x, string key)
        {
            if (key != IMPERIAL) return false;
            // ön cephe güneye (+z), Natural History Museum'a bakar
            var R = new R4 { cx = x.ax + x.A / 2, cz = x.az + x.A / 2, fx = 0, fz = 1 };
            var S = x.S; var W = x.W;
            Color stone = C("#e6dcc6"), stone2 = C("#cfc3a8"), copper = C("#5fa18a"), copperD = C("#3f7a66"), dark = C("#2a2622"),
                navy = C("#003e74"), glass = C("#5e7f97"), fin = C("#eef1f3"), conc = C("#b4b0a6"), conc2 = C("#8e8a82");

            // ---------- Queen's Lawn: çim, çapraz yollar, ağaçlar, banklar ----------
            R.Box(S, -21, .26f, -6, 7, .32f, 21, cUniLawn);
            R.Box(S, -21, .27f, 7.2f, 7, .33f, 9.2f, cPortland2);              // doğu-batı yolu
            R.Box(S, -1.2f, .27f, -6, .8f, .33f, 21, cPortland2);              // kuzey-güney yolu
            foreach (var (u, v) in new[] { (-17f, 16f), (3.5f, 16f), (-17f, 1f), (3.5f, -2f), (-12f, 19f) }) R.Tree(x, u, v, 1.15f);
            foreach (float u in new[] { -15f, -6f, 4f }) R.Box(S, u - 1, .3f, 9.6f, u + 1, .75f, 10.1f, C("#6b4a2e"));   // banklar

            // ---------- Queen's Tower ----------
            float tu = -10, tv = 1;   // kule merkezi
            void TB(float h0, float h1, float r, Color c, Geo g = null) => R.Box(g ?? S, tu - r, h0, tv - r, tu + r, h1, tv + r, c);
            TB(.25f, 2.4f, 4.6f, stone2);                                     // kaide
            for (int s = 0; s < 3; s++) { float r = 5.2f + s * .5f; R.Step(x, tu - r, tv - r, tu + r, tv + r, .25f + (3 - s) * .3f, stone2); }   // basamaklar (dışa doğru alçalır)
            TB(2.4f, 58, 3.4f, stone);                                         // gövde
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })   // köşe payeleri
                    R.Box(S, tu + a * 3.4f - .55f, 2.4f, tv + b * 3.4f - .55f, tu + a * 3.4f + .55f, 59, tv + b * 3.4f + .55f, stone2);
            for (float y = 12; y < 58; y += 11.5f) TB(y, y + .55f, 3.65f, stone2);   // kat silmeleri
            // dar pencere yarıkları (dört yüzde)
            for (float y = 6; y < 54; y += 11.5f)
                foreach (int sd in new[] { -1, 1 })
                {
                    R.Box(S, tu - .45f, y, tv + sd * 3.4f - (sd > 0 ? 0 : .08f), tu + .45f, y + 3.6f, tv + sd * 3.4f + (sd > 0 ? .08f : 0), dark);
                    R.Box(S, tu + sd * 3.4f - (sd > 0 ? 0 : .08f), y, tv - .45f, tu + sd * 3.4f + (sd > 0 ? .08f : 0), y + 3.6f, tv + .45f, dark);
                }
            // çan katı: her yüzde üç kemer (koyu boşluk) ve taş payeler
            TB(58, 59, 3.9f, stone2);
            TB(59, 69, 3.3f, dark);
            foreach (int sd in new[] { -1, 1 })
                for (int k = 0; k < 4; k++)
                {
                    float o = -3.9f + k * 2.6f;
                    R.Box(S, tu + o - .3f, 59, tv + sd * 3.9f - .45f, tu + o + .3f, 69, tv + sd * 3.9f + .45f, stone);
                    R.Box(S, tu + sd * 3.9f - .45f, 59, tv + o - .3f, tu + sd * 3.9f + .45f, 69, tv + o + .3f, stone);
                }
            for (int k = 0; k < 3; k++)   // kemer başları
            {
                float o = -2.6f + k * 2.6f;
                foreach (int sd in new[] { -1, 1 })
                {
                    R.Box(S, tu + o - 1, 67.4f, tv + sd * 3.9f - .4f, tu + o + 1, 69, tv + sd * 3.9f + .4f, stone);
                    R.Box(S, tu + sd * 3.9f - .4f, 67.4f, tv + o - 1, tu + sd * 3.9f + .4f, 69, tv + o + 1, stone);
                }
            }
            TB(69, 70.2f, 4.3f, stone2);                                       // saçak
            TB(70.2f, 71.4f, 3.9f, stone);                                     // korkuluk
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })   // köşe kuleleri
                {
                    R.Cyl(S, tu + a * 3.7f, 70.2f, tv + b * 3.7f, .55f, 3.2f, stone, 8);
                    R.Cyl(S, tu + a * 3.7f, 73.4f, tv + b * 3.7f, .65f, 1.8f, copper, 8, .1f);
                }
            // bakır kubbe (dilimler), fener, tepe
            float rd = 3.6f, y0 = 71.4f;
            R.Cyl(S, tu, y0, tv, rd, 1.2f, copperD, 16); y0 += 1.2f;
            for (int s = 0; s < 6; s++)
            {
                float a0 = s * Mathf.PI / 12, a1 = (s + 1) * Mathf.PI / 12, r0 = rd * Mathf.Cos(a0), r1 = rd * Mathf.Cos(a1), h = rd * 1.5f * (Mathf.Sin(a1) - Mathf.Sin(a0));
                R.Cyl(S, tu, y0, tv, r0, h, copper, 16, r1 / r0); y0 += h;
            }
            R.Cyl(S, tu, y0 - .3f, tv, .95f, 3, stone, 8);
            R.Cyl(S, tu, y0 + 2.7f, tv, 1.15f, 1.6f, copper, 8, .15f);
            R.Cyl(S, tu, y0 + 4.3f, tv, .08f, 2.4f, C("#c9a227"), 6);
            R.Box(S, tu - .9f, .25f, tv + 4.6f, tu + .9f, 3.4f, tv + 4.65f, dark);   // giriş kapısı
            R.Sign(x, "QUEEN'S TOWER", stone2, C("#2b2b2b"), tu, 4.3f, tv + 4.7f, 4.6f, .7f);
            R.Col(x, tu - 4.6f, tv - 4.6f, tu + 4.6f, tv + 4.6f, 72);

            // ---------- Sherfield Building: arkada uzun beton ve cam blok ----------
            R.Box(S, -21, .25f, -21, 21, 3.8f, -8, C("#2f3a44"));                 // camlı zemin kat
            R.Box(W, -21, 3.8f, -21, 21, 24, -8, conc, S, conc2);
            for (float yb = 3.8f; yb < 24; yb += 4.05f) R.Box(S, -21.2f, yb, -21.2f, 21.2f, yb + .5f, -7.8f, C("#cfccc4"));
            for (float u = -19; u <= 19; u += 4.75f) R.Box(S, u - .4f, .25f, -8.6f, u + .4f, 3.8f, -7.8f, conc);   // pilotiler
            R.Sign(x, "SHERFIELD BUILDING", C("#2f3a44"), Color.white, -10, 2.8f, -7.75f, 9, .8f);
            R.Col(x, -21, -21, 21, -8, 24);

            // ---------- ana giriş: camlı modern bina, beyaz dikey kanatlar ----------
            R.Box(W, 10, .25f, -6, 21, 19, 21, glass, S, C("#9aa3a9"));
            for (float v = -5; v <= 20.5f; v += 1.6f) R.Box(S, 9.6f, .25f, v - .12f, 10, 19, v + .12f, fin);     // batı cephesi kanatları
            for (float u = 10.8f; u <= 20.5f; u += 1.6f) R.Box(S, u - .12f, .25f, 21, u + .12f, 19, 21.4f, fin);   // güney cephesi kanatları
            R.Box(S, 9.6f, 19, -6.2f, 21.2f, 19.8f, 21.4f, fin);                                                    // saçak
            R.Box(S, 12.5f, .25f, 21.35f, 18.5f, 4, 21.45f, dark);                                                  // giriş
            R.Box(S, 11.5f, 4, 21.4f, 19.5f, 4.3f, 22.6f, fin);                                                     // giriş saçağı
            R.Sign(x, "IMPERIAL", navy, Color.white, 15.5f, 7, 21.5f, 9, 2);
            R.Sign(x, "IMPERIAL COLLEGE LONDON", navy, Color.white, 15.5f, 5.1f, 22.65f, 8, .8f);
            R.Col(x, 9.6f, -6, 21.4f, 21.4f, 19.8f);
            return true;
        }
    }
}
