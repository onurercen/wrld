using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: sokak ayrıntıları. JS'te kaldırım düz bir kutu, yol yalnız dokuydu. Şimdi:
    ///  • yolda: kaldırım dibinde yağmur ızgaraları, şeritlerde rögar kapakları, kenarda dikdörtgen altyapı kapakları,
    ///  • kaldırımda: açık bordür taşı şeridi, yaya geçidi ağzında hissedilir (sarımsı) zemin, çöp kutusu, bank, bisiklet park
    ///    demirleri, bollard çifti, mavi park tabelası; blok başına bir kırmızı posta kutusu ve bazen kırmızı telefon kulübesi.
    /// Yerleşim konumdan türeyen hash'le (Geo.TH): blok rastgelesini (x.R) TÜKETMEZ, şehir düzeni değişmez.
    /// Eşyalar lambalardan, köşelerden, metro girişlerinden, otobüs/tramvay duraklarından, caddelerden ve sudan uzak durur.
    /// Yayalar kaldırımda yol kenarından 1,5 m içeride yürür: o çizgi boş bırakılır (eşyalar 0,3–1,1 m ya da 1,9–2,9 m'de).
    /// RoadMarks'tan sonra çağrılmalı (PrepMarks'ın hazırladığı cadde/su/göbek listelerini kullanır).
    /// </summary>
    public partial class ChunkManager
    {
        static readonly Color cKerb = Ct.Hex(0xdcd8cf), cTactile = Ct.Hex(0xc9a75e), cIron = Ct.Hex(0x45433f), cIronD = Ct.Hex(0x2c2b29),
            cGully = Ct.Hex(0x1e1f21), cUtil = Ct.Hex(0x77746e), cBinK = Ct.Hex(0x1e2124), cGold = Ct.Hex(0xb8963e), cPostRed = Ct.Hex(0xc8102e),
            cBoothGl = Ct.Hex(0x5f6d73), cCream = Ct.Hex(0xefe9da), cSignBlue = Ct.Hex(0x2456a6), cRack = Ct.Hex(0x8f959b);

        // ---------- yol: rögar, ızgara, altyapı kapakları ----------
        static void RoadDetail(Ctx x)
        {
            int i = x.i, j = x.j;
            if (!Net.HClosed(i, j)) RoadSeg(x, true, i * B, j * B);
            if (!Net.VClosed(i, j)) RoadSeg(x, false, j * B, i * B);
        }

        /// <summary>Bir yol parçası (Segment ile aynı kural): s0 başlangıç düğümünün konumu, c yol ekseni.</summary>
        static void RoadSeg(Ctx x, bool alongX, float s0, float c)
        {
            var g = x.S; int k = 0;
            float H() => Geo.TH(alongX ? s0 : c, alongX ? c : s0, 211 + k++);
            // (u, v) → dünya; ölçüler u boyunca du, v boyunca dv
            void Bx(float u, float v, float du, float dv, float y1, Color col)
            {
                float px = alongX ? u : v, pz = alongX ? v : u, sx = alongX ? du : dv, sz = alongX ? dv : du;
                if (!MarkOk(px, pz, alongX)) return;
                g.Box(px - sx / 2, 0, pz - sz / 2, px + sx / 2, y1, pz + sz / 2, col);
            }
            // yağmur ızgaraları: kenar çizgisi (6,65 m) ile bordür (7 m) arasında, iki yanda, geçitlerden uzak
            foreach (float du in new[] { 13f, B / 2 + 3, B - 13 })
                foreach (int sd in new[] { -1, 1 })
                {
                    float v = c + sd * 6.83f;
                    Bx(s0 + du, v, .9f, .34f, .014f, cIron);
                    Bx(s0 + du, v, .76f, .24f, .016f, cGully);
                }
            // rögar kapakları: şerit içinde 1–2 tane
            int nm = 1 + (H() < .5f ? 1 : 0);
            for (int q = 0; q < nm; q++)
            {
                float u = s0 + 14 + H() * (B - 28), v = c + (H() < .5f ? -1 : 1) * (1.4f + H() * 2.8f);
                float px = alongX ? u : v, pz = alongX ? v : u;
                if (!MarkOk(px, pz, alongX)) continue;
                g.Cyl(px, 0, pz, .38f, .015f, .38f, cIron, 12);
                g.Cyl(px, 0, pz, .29f, .018f, .29f, cIronD, 12);
            }
            // dikdörtgen altyapı kapağı (su/telefon), kenara yakın
            if (H() < .55f)
            {
                float u = s0 + 14 + H() * (B - 28), v = c + (H() < .5f ? -1 : 1) * 5.4f;
                Bx(u, v, 1f, .65f, .015f, cUtil);
            }
        }

        // ---------- kaldırım: bordür, hissedilir zemin, sokak eşyası ----------
        static void SidewalkDetail(Ctx x)
        {
            int i = x.i, j = x.j; float x0 = x.x0, z0 = x.z0, w = x.w;
            var stops = Traffic.StopPts(); var tram = Tramlink.I;
            bool post = false, booth = false;
            // kenarlar: 0 güney (H(i,j)), 1 kuzey (H(i,j+1)), 2 batı (V(i,j)), 3 doğu (V(i+1,j))
            for (int side = 0; side < 4; side++)
            {
                bool open = side == 0 ? !Net.HClosed(i, j) : side == 1 ? !Net.HClosed(i, j + 1) : side == 2 ? !Net.VClosed(i, j) : !Net.VClosed(i + 1, j);
                if (!open) continue;
                // yerel (t kenar boyunca, v yoldan içeri) → dünya
                Vector2 P(float t, float v) => side == 0 ? new Vector2(x0 + t, z0 + v) : side == 1 ? new Vector2(x0 + t, z0 + w - v)
                    : side == 2 ? new Vector2(x0 + v, z0 + t) : new Vector2(x0 + w - v, z0 + t);
                void Bx(float t0, float t1, float v0, float v1, float y0, float y1, Color col)
                {
                    Vector2 a = P(t0, v0), b = P(t1, v1);
                    x.S.Box(Mathf.Min(a.x, b.x), y0, Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), y1, Mathf.Max(a.y, b.y), col);
                }
                void ColTV(float t0, float t1, float v0, float v1, float h)
                {
                    Vector2 a = P(t0, v0), b = P(t1, v1);
                    x.cols.Add(Col.AABB(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), h));
                }
                void Cy(float t, float v, float y0, float r, float h, Color col, float rTop = -1) { var p = P(t, v); x.S.Cyl(p.x, y0, p.y, r, h, r, col, 10, rTop); }
                // yassı şeritler kesik denetiminden geçmez (Geo.Box y1 ≤ ,36): metro merdiveni ağzına basmasın diye parça parça
                void Flat(float t0, float t1, float v0, float v1, float y1, Color col)
                {
                    int n = Geo.Cuts == null ? 1 : Mathf.CeilToInt((t1 - t0) / 1.5f); float st = (t1 - t0) / n;
                    for (int q = 0; q < n; q++)
                    {
                        float a = t0 + q * st; Vector2 p0 = P(a, v0), p1 = P(a + st, v1);
                        if (Geo.Cuts != null && Geo.CutHit(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.y, p1.y), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.y, p1.y), out _)) continue;
                        if (mkWater && Wet((p0.x + p1.x) / 2, (p0.y + p1.y) / 2)) continue;
                        Bx(a, a + st, v0, v1, .25f, y1, col);
                    }
                }
                // eşyanın yeri uygun mu: (t, v) çevresinde r yarıçapında
                bool Free(float t, float v, float r)
                {
                    var p = P(t, v);
                    if (Geo.Cuts != null && Geo.CutPt(p.x, p.y, r + .6f)) return false;
                    if (mkWater && WetD(p.x, p.y) < r + 1.5f) return false;
                    if (mkAve.Count > 0 && MinSegD(mkAve, p.x, p.y) < RW + SW + r + .5f) return false;
                    if (mkRb && (Net.OnRbRoad(p.x, p.y) || Net.OnRbRoad(P(t, -1).x, P(t, -1).y))) return false;
                    foreach (var s in stops) if ((s - p).sqrMagnitude < 8 * 8) return false;
                    if (tram != null && tram.stops.Count > 0 && tram.StopAt(p.x, p.y) != null) return false;
                    return true;
                }

                // bordür taşı (kuzey/güney tam boy, doğu/batı köşe karelerine binmesin diye kısa)
                bool ns = side < 2;
                Flat(ns ? 0 : .22f, ns ? w : w - .22f, 0, .22f, .265f, cKerb);
                // yaya geçidi ağzında hissedilir zemin (geçit eksenden RW+,8 … RW+3,8 → kenarda t ,8 … 3,8)
                (int, int) n0 = side == 0 ? (i, j) : side == 1 ? (i, j + 1) : side == 2 ? (i, j) : (i + 1, j);
                (int, int) n1 = side == 0 ? (i + 1, j) : side == 1 ? (i + 1, j + 1) : side == 2 ? (i, j + 1) : (i + 1, j + 1);
                if (KindOf(n0.Item1, n0.Item2, out _, out _, out _, out _) == NodeKind.Junction) Flat(CW0 - RW, CW1 - RW, .22f, .85f, .262f, cTactile);
                if (KindOf(n1.Item1, n1.Item2, out _, out _, out _, out _) == NodeKind.Junction) Flat(w - (CW1 - RW), w - (CW0 - RW), .22f, .85f, .262f, cTactile);

                // eşya yuvaları: köşelerden 6 m içeride, 7 m arayla; ortadaki lambanın yanı boş
                int k = 0; float H() => Geo.TH(P(0, 0).x + side * 7.1f, P(0, 0).y, 307 + k++);
                for (float t = 6; t <= w - 6; t += 7)
                {
                    if (Mathf.Abs(t - w / 2) < 1.6f) continue;
                    float r = H(), jt = (H() - .5f) * 1.6f, tt = t + jt;
                    if (!post && r < .14f && Free(tt, .75f, .5f))
                    {   // posta kutusu (silindir gövde, siyah taban, kubbe başlık, yola bakan ağız)
                        post = true;
                        Cy(tt, .75f, .25f, .33f, .12f, cBinK);
                        Cy(tt, .75f, .37f, .3f, 1.15f, cPostRed);
                        Cy(tt, .75f, 1.52f, .35f, .1f, cPostRed);
                        Cy(tt, .75f, 1.62f, .35f, .14f, cPostRed, .55f);
                        Bx(tt - .14f, tt + .14f, .43f, .46f, 1.22f, 1.28f, cBinK);
                        ColTV(tt - .4f, tt + .4f, .4f, 1.1f, 1.75f);
                        continue;
                    }
                    if (!booth && r > .9f && Free(tt, 2.45f, .7f))
                    {   // telefon kulübesi: kırmızı çerçeve, cam paneller, krem başlık bandı, kubbeli tavan
                        booth = true; float v0 = 1.95f, v1 = 2.95f, t0 = tt - .5f, t1 = tt + .5f;
                        Bx(t0, t1, v0, v1, .25f, .5f, cPostRed);
                        Bx(t0 + .06f, t1 - .06f, v0 + .06f, v1 - .06f, .5f, 2.2f, cBoothGl);
                        foreach (float ct in new[] { t0, t1 - .1f }) foreach (float cv in new[] { v0, v1 - .1f }) Bx(ct, ct + .1f, cv, cv + .1f, .5f, 2.2f, cPostRed);
                        Bx(t0, t1, v0, v1, 2.2f, 2.6f, cPostRed);
                        Bx(t0 - .01f, t1 + .01f, v0 - .01f, v1 + .01f, 2.3f, 2.45f, cCream);
                        Bx(t0 - .04f, t1 + .04f, v0 - .04f, v1 + .04f, 2.6f, 2.7f, cPostRed);
                        Cy(tt, (v0 + v1) / 2, 2.7f, .5f, .14f, cPostRed, .45f);
                        ColTV(t0, t1, v0, v1, 2.8f);
                        continue;
                    }
                    if (r < .34f)
                    {
                        if (!Free(tt, .7f, .4f)) continue;
                        // çöp kutusu: siyah gövde, altın bant
                        Cy(tt, .7f, .25f, .27f, .95f, cBinK);
                        Cy(tt, .7f, .96f, .285f, .08f, cGold);
                        Cy(tt, .7f, 1.2f, .3f, .06f, cBinK);
                        ColTV(tt - .3f, tt + .3f, .4f, 1f, 1.26f);
                    }
                    else if (r < .5f)
                    {
                        if (!Free(tt, 2.45f, 1.1f)) continue;
                        // bank: yola bakar, sırtı binaya
                        Bx(tt - .95f, tt + .95f, 2.2f, 2.65f, .66f, .72f, cBenchW);
                        Bx(tt - .95f, tt + .95f, 2.62f, 2.7f, .78f, 1.18f, cBenchW);
                        foreach (float lt in new[] { -.8f, .8f }) { Bx(tt + lt - .04f, tt + lt + .04f, 2.25f, 2.7f, .25f, .66f, cMetal); Bx(tt + lt - .04f, tt + lt + .04f, 2.64f, 2.7f, .66f, 1.18f, cMetal); }
                        ColTV(tt - .95f, tt + .95f, 2.2f, 2.7f, 1.2f);
                    }
                    else if (r < .62f)
                    {
                        if (!Free(tt, 2.2f, 1.6f)) continue;
                        // bisiklet park demirleri: ters U, yola dik
                        for (int q = -1; q <= 1; q++)
                        {
                            float st = tt + q * 1f;
                            Bx(st - .03f, st + .03f, 1.9f, 1.96f, .25f, 1.05f, cRack);
                            Bx(st - .03f, st + .03f, 2.5f, 2.56f, .25f, 1.05f, cRack);
                            Bx(st - .03f, st + .03f, 1.9f, 2.56f, 1f, 1.06f, cRack);
                        }
                        ColTV(tt - 1.05f, tt + 1.05f, 1.9f, 2.56f, 1.06f);
                    }
                    else if (r < .74f)
                    {
                        if (!Free(tt, .45f, 1.1f)) continue;
                        // bollard çifti
                        foreach (float bt in new[] { -.9f, .9f })
                        {
                            Cy(tt + bt, .45f, .25f, .11f, .85f, cBollard);
                            Cy(tt + bt, .45f, 1.1f, .12f, .06f, cGold);
                            ColTV(tt + bt - .12f, tt + bt + .12f, .33f, .57f, 1.16f);
                        }
                    }
                    else if (r < .82f)
                    {
                        if (!Free(tt, .35f, .4f)) continue;
                        // park tabelası: direk, beyaz çerçeveli mavi levha (yola bakar)
                        Cy(tt, .35f, .25f, .04f, 2.65f, cMetal);
                        Bx(tt - .3f, tt + .3f, .27f, .29f, 2.15f, 2.8f, cSignBlue);
                        Bx(tt - .33f, tt + .33f, .29f, .31f, 2.12f, 2.83f, cCream);
                    }
                }
            }
        }
    }
}
