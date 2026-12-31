using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: giydirme cephe. Ofis (OFFI) ve ticari çağdaş (CONT) binalarla cam kulelerin (TGLASS) dolu yüzleri tek cam yüzeye döner;
    /// kayıt, kat bandı, panel ve cam tonu CityFacade'in 2. yüzey türünde çizilir (uv0.w = desen + 8·ton; 0 eski ızgara). Uzaktan da ayırt edilen
    /// iri parçalar (kanat, güneş kırıcı, köşe dikmesi) gerçek geometridir. Yeni nesne ya da malzeme yoktur, cam opaktır.
    /// Seçim konumdan türer (Geo.TH tuzları 1301–1312), Rng tüketmez. CurtainOn = false ya da -eskicam: eski cepheler.
    /// </summary>
    public partial class ChunkManager
    {
        public static bool CurtainOn = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-eskicam") < 0;
        public const int CW_GRID = 1, CW_VERT = 2, CW_HORZ = 3, CW_UNIT = 4;
        // cam tonu: 0 nötr, 1 mavi-gri, 2 koyu, 3 gri-yeşil. Çerçeve: doğal alüminyum, koyu bronz, antrasit, açık gri
        static readonly int[] CWFRAME = { 0x9aa0a3, 0x6b5a4a, 0x474d52, 0xc2c5c4 };

        /// <summary>Semte göre giydirme cephe olasılığı: ofis, ticari çağdaş.</summary>
        static Vector2 CurtainOdds(int q, float d) => q == Q_CITY ? new Vector2(.9f, .6f) : q == Q_WEST || q == Q_SOHO ? new Vector2(.6f, .3f) : q == Q_CHEL ? Vector2.zero : q == Q_RIVER ? new Vector2(.65f, .4f) : d > .55f ? new Vector2(.75f, .5f) : new Vector2(.45f, 0);

        /// <summary>Üslup ve kat sayısı kesinleşince: uygun çağdaş binaya desen ve ton. last: blokta en son verilen desen (yan yana aynı olmasın).</summary>
        static void Curtain(Ctx x, Bld b, int q, float d, ref int last)
        {
            if (b.plainFront || Suburb(x.i, x.j) && q != Q_CITY) return; float r = Geo.TH(b.cx, b.cz, 1301), k = Geo.TH(b.cx, b.cz, 1302);
            if (b.st == TGLASS) { b.cw = k < .3f ? CW_GRID : k < .62f ? CW_VERT : k < .82f ? CW_HORZ : CW_UNIT; }
            else
            {
                if (b.st != OFFI && b.st != CONT || Mathf.Min(b.w, b.d) < 6) return; var o = CurtainOdds(q, d);
                if (b.st == OFFI ? b.n < 2 || r >= o.x : b.n < 5 || r >= o.y) return;   // CONT'un alçakları konut: tuğla ve balkon kalır
                b.cw = b.st == OFFI ? (k < .28f ? CW_GRID : k < .56f ? CW_VERT : k < .8f ? CW_HORZ : CW_UNIT) : k < .18f ? CW_GRID : k < .4f ? CW_VERT : k < .62f ? CW_HORZ : CW_UNIT;
            }
            if (b.cw == last) b.cw = b.cw % 4 + 1; last = b.cw; float t = Geo.TH(b.cx, b.cz, 1303); b.cwt = t < .34f ? 0 : t < .68f ? 1 : t < .88f ? 2 : 3;
        }
        /// <summary>Çerçeve ve dolu panel rengi; çatı parapeti ve üst hacimler de b.wall'ı kullanır.</summary>
        static void CurtainPal(Bld b)
        {
            float t = Geo.TH(b.cx, b.cz, 1304); int c = b.cw == CW_HORZ ? (t < .65f ? 3 : 0) : b.cw == CW_UNIT && t < .25f ? 2 : t < .5f ? 0 : t < .8f ? 3 : 1;   // koyu çerçeve yalnız panelde: ötekilerde desen uzaktan seçilmez
            var k = Mul(Ct.Hex(CWFRAME[c]), .95f + .1f * Geo.TH(b.cx, b.cz, 1305)); b.wall = b.trim = Mt(k, FacGeo.METAL); b.frame = Mul(k, .8f);
        }

        static float CwBay(int cw) => cw == CW_HORZ ? 3 : cw == CW_VERT ? 1.35f : 1.5f;
        /// <summary>Cam yüzey: [y0, y1] arasında fl kat. big: yalnız uzaktan görünen iri parçalar; değilse kayıtlar da kabartma.</summary>
        static void CurtainSkin(FacGeo g, Fr F, float L, float y0, float y1, int fl, Bld b, bool near, float lim = 9)
        {
            if (L < .3f || y1 - y0 < 1) return; int cw = b.cw, nb = Mathf.Max(1, JsRound(L / CwBay(cw))); float pit = L / nb, fh = (y1 - y0) / Mathf.Max(1, fl), H = y1 - y0, sd = b.seed, w = cw + 8 * b.cwt, sr = cw == CW_GRID ? .27f : cw == CW_VERT ? .2f : cw == CW_HORZ ? .34f : .3f; var c = b.wall;
            g.Q(F.P3(0, 0, y0), F.P3(L, 0, y0), F.P3(L, 0, y1), F.P3(0, 0, y1), new Vector3(-F.vx, 0, -F.vz), c, new Vector4(0, 0, sd, w), new Vector4(L, 0, sd, w), new Vector4(L, H, sd, w), new Vector4(0, H, sd, w), new Vector4(2, pit, fh, sr));
            void Fin(float u, float r, float o) { o = Mathf.Min(o, lim); u = Mathf.Clamp(u, r, L - r); FB(g, F, u - r, u + r, -o, 0, y0, y1, c, sd, 7); }
            switch (cw)
            {
                case CW_GRID:   // eşit kayıt ve kuşak
                    if (near) { for (int k = 1; k < nb; k++) Fin(pit * k, .035f, .13f); for (int k = 1; k < fl; k++) { FB(g, F, 0, L, -.1f, 0, y0 + k * fh - .05f, y0 + k * fh + .05f, c, sd, 25); FB(g, F, 0, L, -.08f, 0, y0 + k * fh + fh * sr - .03f, y0 + k * fh + fh * sr + .03f, c, sd, 25); } }
                    else for (int k = 1; k < fl; k++) FB(g, F, 0, L, -.1f, 0, y0 + k * fh - .06f, y0 + k * fh + .06f, c, sd, 1);
                    break;
                case CW_VERT:   // kesintisiz derin kanatlar
                    { float o = .3f + .22f * Geo.TH(b.cx, b.cz, 1306); for (int k = 1; k < nb; k++) Fin(pit * k, .05f, o); break; }
                case CW_HORZ:   // kat boyu güneş kırıcı
                    { float o = Mathf.Min(lim, .4f + .25f * Geo.TH(b.cx, b.cz, 1307)); for (int k = 0; k < fl; k++) { float y = y0 + k * fh + fh * sr; if (k > 0) FB(g, F, 0, L, -Mathf.Min(lim, .1f), 0, y0 + k * fh, y, c, sd, 31); FB(g, F, 0, L, -o, 0, y + fh * .5f, y + fh * .5f + .07f, c, sd); if (near) { FB(g, F, 0, L, -o * .8f, 0, y + fh * .58f, y + fh * .58f + .04f, c, sd); for (int m = 1; m < nb; m++) { float u = pit * m; FB(g, F, u - .03f, u + .03f, -o, 0, y + fh * .48f, y + fh * .62f, c, sd, 23); } } } break; }
                case CW_UNIT:   // panel: kat derzi ve tek tük öne çıkan kapalı kutu
                    for (int k = 1; k < fl; k++) if (near) FB(g, F, 0, L, -.05f, 0, y0 + k * fh - .03f, y0 + k * fh + .03f, Mx(c, .5f), sd, 25);
                    for (int k = 0; k < fl; k++) for (int m = 0; m < nb; m++) if (lim > 1 && Geo.TH(F.ox + m * 1.9f, F.oz + k * 2.7f, 1308) < .1f) { float u = pit * m + (k % 2 == 1 ? pit * .5f : 0); if (u + pit > L) continue; FB(g, F, u + .06f, u + pit - .06f, -.28f, 0, y0 + k * fh + .08f, y0 + (k + 1) * fh - .08f, Mx(c, .9f), sd); }
                    break;
            }
            float oc = Mathf.Min(lim, .16f); FB(g, F, 0, .16f, -oc, 0, y0, y1, c, sd, 7); FB(g, F, L - .16f, L, -oc, 0, y0, y1, c, sd, 7);   // köşe dikmesi
        }

        /// <summary>Sokak cephesi: çift yükseklikte camlı zemin (ya da dükkân), üstte cam yüzey, metal parapet.</summary>
        static void CurtainFacade(Dt t, Bld b, BFace f, int q)
        {
            var g = t.g; var F = f.F; float L = f.len, sd = b.seed, y0 = b.yb, top = b.Top, ph = b.st == OFFI ? .6f : .9f; int fl = b.n; var c = b.wall; bool ground = !b.upper && b.n > 1;
            if (ground)
            {
                float y1 = b.fy[1]; fl--;
                if (f.shop) FW(g, F, 0, L, 0, y0, y1, Mx(c, .8f), sd);
                else
                {
                    float w = CW_GRID + 8 * (b.cwt == 2 ? 2 : 0); int nb = Mathf.Max(1, JsRound(L / 3)); float pit = L / nb, H = y1 - y0;
                    g.Q(F.P3(0, 0, y0), F.P3(L, 0, y0), F.P3(L, 0, y1), F.P3(0, 0, y1), new Vector3(-F.vx, 0, -F.vz), c, new Vector4(0, 0, sd, w), new Vector4(L, 0, sd, w), new Vector4(L, H, sd, w), new Vector4(0, H, sd, w), new Vector4(2, pit / 2, H, .04f));
                    for (int k = 0; k <= nb; k += 2) { float u = Mathf.Clamp(pit * k, .28f, L - .28f); FB(g, F, u - .28f, u + .28f, -.22f, 0, y0, y1, Mt(Mul(c, .9f), FacGeo.STONE), sd, 7); }
                    if (f.main)
                    {   // giriş: portal çerçevesi ve kapı
                        float uc = pit * (nb / 2 + .5f); Win(g, F, uc - .95f, uc + .95f, -.04f, y0 + .02f, y0 + 2.7f, b.frame, 10, sd); foreach (float s in new[] { -1.1f, 1.1f }) FB(g, F, uc + s - .12f, uc + s + .12f, -.45f, 0, y0, y0 + 3, Mx(c, .7f), sd, 7); FB(g, F, uc - 1.22f, uc + 1.22f, -.9f, 0, y0 + 2.85f, y0 + 3.05f, Mx(c, .7f), sd);
                    }
                }
                FB(g, F, 0, L, -.2f, 0, y1 - .42f, y1 + .06f, c, sd); y0 = y1;
            }
            CurtainSkin(g, F, L, y0, top, fl, b, t.near); FW(g, F, 0, L, 0, top, top + ph, c, sd); FB(g, F, 0, L, -.12f, 0, top - .08f, top + .12f, c, sd, 27); FB(g, F, 0, L, -.06f, 0, top + ph - .06f, top + ph, c, sd, 27);
        }
        /// <summary>Avluya bakan yüz: aynı cam yüzey, sade zemin kat (her zaman çizilen mesh'te).</summary>
        static void CurtainRear(FacGeo g, Bld b, BFace f)
        {
            float y0 = b.yb; int fl = b.n; if (!b.upper && b.n > 1) { FW(g, f.F, 0, f.len, 0, y0, b.fy[1], Mx(b.wall, .8f), b.seed); y0 = b.fy[1]; fl--; }
            CurtainSkin(g, f.F, f.len, y0, b.Top, fl, b, false, .08f);   // sığ: avlu köşesinde komşuya girmesin
        }
    }
}
