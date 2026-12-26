using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// University of London kampüsü, Bloomsbury (Unity'ye özel; sehir.html'de yok). British Museum'un (0,-6) kuzeyinde, British
    /// Library'nin (0,-8) batısında ve güneyinde dört blok; Camden Town'ın (j −12) epey güneyinde. Gerçekteki dizilişe göre:
    ///  • (0,-7) Senate House: Portland taşı Art Deco kütle, kademeli kule, dikey taş payeler; ön cephe güneyde British Museum'a bakar,
    ///  • (-1,-8) UCL Wilkins Building: portik (10 sütun, alınlık), kubbe, U planlı kanatlar ve çimenli avlu; doğuya (Gower St.) bakar,
    ///  • (-1,-7) SOAS ve Birkbeck: tuğla ve taş binalar, ağaçlı avlu,
    ///  • (1,-7) Gordon Square bahçesi (parmaklıklı, ağaçlı) ve brütalist Institute of Education.
    /// Russell Square istasyonunun kesikleri (Geo.Cuts) bloklar kurulurken otomatik kırpılır.
    /// </summary>
    public partial class ChunkManager
    {
        public static readonly (int i, int j, string key, string name, int fx, int fz)[] CAMPUS = {
            (0, -7, "xuol_senate", "Senate House · University of London", 0, 1),
            (-1, -8, "xuol_ucl", "UCL", 1, 0),
            (-1, -7, "xuol_soas", "SOAS · Birkbeck", 0, 1),
            (1, -7, "xuol_square", "Gordon Square · IOE", 0, 1),
        };

        /// <summary>Kampüs bloklarını simge bloğu yap (sıradan, dükkânsız blok; istasyon kesiği olabilir).</summary>
        static void RegisterCampus()
        {
            int n = 0;
            foreach (var c in CAMPUS)
            {
                var f = GetBlockInfo(c.i, c.j);
                if (f.kind != BlockKind.Normal || f.shop != null) { Debug.LogWarning($"[AsfaltSehir] kampüs: blok {c.i},{c.j} uygun değil ({f.kind})"); continue; }
                LM[(c.i, c.j)] = c.key; n++;
                if (c.key != "xuol_senate") ExtraLabels.Add(new Landmarks.Label { name = c.name, x = c.i * B + B / 2, z = c.j * B + B / 2 });
            }
            if (n > 0) ExtraLabels.Add(new Landmarks.Label { name = "University of London", x = B / 2, z = -7 * B + B / 2 });
        }

        /// <summary>Bloğun merkezinde, ön yüzü f yönüne bakan yerel çerçeve: u sağ, v ileri (ön cephe +v). 90°'lik dönüşler: kutular eksen hizalı kalır.</summary>
        struct R4
        {
            public float cx, cz; public int fx, fz;
            public Vector2 P(float u, float v) => new Vector2(cx + u * fz + v * fx, cz - u * fx + v * fz);
            public void Box(Geo g, float u0, float y0, float v0, float u1, float y1, float v1, Color c, Geo top = null, Color? tc = null)
            {
                Vector2 a = P(u0, v0), b = P(u1, v1);
                g.Box(Mathf.Min(a.x, b.x), y0, Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), y1, Mathf.Max(a.y, b.y), c, top, tc);
            }
            public void Col(Ctx x, float u0, float v0, float u1, float v1, float h)
            {
                Vector2 a = P(u0, v0), b = P(u1, v1);
                x.cols.Add(AsfaltSehir.Col.AABB(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), h));
            }
            /// <summary>Üstüne çıkılabilen dolu kutu: çizim + basamak çarpışması.</summary>
            public void Step(Ctx x, float u0, float v0, float u1, float v1, float y, Color c) { Box(x.S, u0, .25f, v0, u1, y, v1, c); StepCol(x, u0, v0, u1, v1, y); }
            public void StepCol(Ctx x, float u0, float v0, float u1, float v1, float y) { Col(x, u0, v0, u1, v1, y); x.cols[x.cols.Count - 1].step = true; }
            /// <summary>Sütun gövdesi çarpışması.</summary>
            public void Post(Ctx x, float u, float v, float r, float h) { var p = P(u, v); x.cols.Add(AsfaltSehir.Col.Circle(p.x, p.y, r, h)); }
            public void Cyl(Geo g, float u, float y0, float v, float r, float h, Color c, int seg = 12, float rTop = -1)
            { var p = P(u, v); g.Cyl(p.x, y0, p.y, r, h, r, c, seg, rTop); }
            public void Hedge(Ctx x, float u0, float v0, float u1, float v1, float y0, float h) { Vector2 a = P(u0, v0), b = P(u1, v1); x.T.HedgeAABB(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), y0, h, cHedge); }
            public void Tree(Ctx x, float u, float v, float s) { var p = P(u, v); SolidTree(x, p.x, .3f, p.y, s); }
            /// <summary>Ön cepheye (v sabit) dik, dışa bakan tabela.</summary>
            public void Sign(Ctx x, string t, Color bg, Color fg, float u, float y, float v, float w, float h)
            { var p = P(u, v); AsfaltSehir.Sign.Make(x.go, t, bg, fg, p.x, y, p.y, Mathf.Atan2(fx, fz), w, h, 0); }
            /// <summary>Mahyası ileri (v) yönünde beşik çatı / alınlık: uzunluk len (v), açıklık span (u).</summary>
            public void Pediment(Geo g, float u, float v, float len, float span, float y1, float y2, Color rc, Color wc)
            { var p = P(u, v); g.Gable(p.x, p.y, len, span, Mathf.Atan2(-fz, fx), y1, y2, rc, wc, true); }
        }

        static bool CampusExtra(Ctx x, string key)
        {
            int k = System.Array.FindIndex(CAMPUS, c => c.key == key); if (k < 0) return false;
            var R = new R4 { cx = x.ax + x.A / 2, cz = x.az + x.A / 2, fx = CAMPUS[k].fx, fz = CAMPUS[k].fz };
            switch (key)
            {
                case "xuol_senate": SenateHouse(x, R); break;
                case "xuol_ucl": Ucl(x, R); break;
                case "xuol_soas": Soas(x, R); break;
                default: GordonSquare(x, R); break;
            }
            return true;
        }

        static readonly Color cPortland = Ct.Hex(0xe2dccb), cPortland2 = Ct.Hex(0xcdc5b0), cLead = Ct.Hex(0x7b8a89), cSlate = Ct.Hex(0x4f555c),
            cDarkDoor = Ct.Hex(0x2e2a26), cUniLawn = Ct.Hex(0x5f9e48), cRail = Ct.Hex(0x23262a), cConcrete = Ct.Hex(0xa9a69e), cUniBrick = Ct.Hex(0x93573c);

        // ---------- Senate House: E planlı taş kütle, ortada kademeli kule ----------
        static void SenateHouse(Ctx x, R4 R)
        {
            var S = x.S; var W = x.W;
            // ön avlu çimenleri ve basamaklar
            foreach (int sd in new[] { -1, 1 }) R.Box(S, sd * 7, .26f, 13.5f, sd * 20, .32f, 21, cUniLawn);
            for (int s = 0; s < 3; s++) R.Step(x, -5, 12 + s * .6f, 5, 12.6f + s * .6f, .25f + (3 - s) * .18f, cPortland2);
            // alçak kanatlar: ön ve arka sıra, yan kanatlar (iki iç avlu)
            R.Box(W, -20, .25f, 4, 20, 13, 12, cPortland, S, cSlate);
            R.Box(W, -20, .25f, -20, 20, 13, -12, cPortland, S, cSlate);
            R.Box(W, -20, .25f, -12, -14, 13, 4, cPortland, S, cSlate);
            R.Box(W, 14, .25f, -12, 20, 13, 4, cPortland, S, cSlate);
            // parapet bandı
            R.Box(S, -20.2f, 12.4f, 11.9f, 20.2f, 13.4f, 12.2f, cPortland2);
            // orta gövde ve kademeli kule
            R.Box(W, -9, .25f, -12, 9, 20, 4, cPortland, S, cPortland2);
            var st = new (float u, float v0, float v1, float y0, float y1)[] { (8, -9, 1, 20, 34), (6.5f, -7.5f, -.5f, 34, 44), (5, -6.2f, -1.8f, 44, 52), (3.4f, -5.2f, -2.8f, 52, 57) };
            foreach (var t in st)
            {
                R.Box(W, -t.u, t.y0, t.v0, t.u, t.y1, t.v1, cPortland, S, cPortland2);
                // dikey taş payeler (Art Deco): ön ve arka yüzde 1,6 m arayla, yanlarda 2 m
                for (float u = -t.u + .8f; u < t.u - .5f; u += 1.6f)
                {
                    R.Box(S, u - .22f, t.y0, t.v1, u + .22f, t.y1 - .3f, t.v1 + .35f, cPortland2);
                    R.Box(S, u - .22f, t.y0, t.v0 - .35f, u + .22f, t.y1 - .3f, t.v0, cPortland2);
                }
                for (float v = t.v0 + 1; v < t.v1 - .5f; v += 2)
                    foreach (int sd in new[] { -1, 1 }) R.Box(S, sd > 0 ? t.u : -t.u - .35f, t.y0, v - .22f, sd > 0 ? t.u + .35f : -t.u, t.y1 - .3f, v + .22f, cPortland2);
            }
            R.Cyl(S, 0, 57, -4, .14f, 8, cRail, 6);
            R.Box(S, .14f, 62.6f, -4.05f, 2.4f, 64, -3.95f, C("#c8102e"));
            // giriş: derin kapı, taş çerçeve, üstünde yazılar
            R.Box(S, -3.2f, .25f, 11.95f, 3.2f, 7.5f, 12.15f, cDarkDoor);
            foreach (int sd in new[] { -1, 1 }) R.Box(S, sd * 3.2f - .4f, .25f, 12, sd * 3.2f + .4f, 8.2f, 12.5f, cPortland2);
            R.Box(S, -3.6f, 7.5f, 12, 3.6f, 8.2f, 12.5f, cPortland2);
            R.Sign(x, "SENATE HOUSE", cPortland2, C("#2b2b2b"), 0, 9.2f, 12.55f, 9, 1.1f);
            R.Sign(x, "UNIVERSITY OF LONDON", C("#0d2b52"), C("#f2efe6"), 0, 31, 1.45f, 13, 1.5f);
            // çarpışma
            R.Col(x, -20, 4, 20, 12, 13); R.Col(x, -20, -20, 20, -12, 13); R.Col(x, -20, -12, -14, 4, 13); R.Col(x, 14, -12, 20, 4, 13);
            R.Col(x, -9, -12, 9, 4, 57);
        }

        // ---------- UCL Wilkins Building: portik, kubbe, U planlı kanatlar ----------
        static void Ucl(Ctx x, R4 R)
        {
            var S = x.S; var W = x.W; Color st = C("#e8e1cf");
            // avlu çimeni, orta yol, ağaçlar
            R.Box(S, -12, .26f, -1, 12, .32f, 21, cUniLawn);
            R.Box(S, -1.6f, .27f, -1, 1.6f, .33f, 21, cPortland2);
            foreach (var (u, v) in new[] { (-8f, 6f), (8f, 6f), (-8f, 15f), (8f, 15f) }) R.Tree(x, u, v, 1.1f);
            // ana gövde ve kanatlar
            R.Box(W, -20, .25f, -20, 20, 15, -6, st, S, cSlate);
            R.Box(W, -20, .25f, -6, -12, 13, 18, st, S, cSlate);
            R.Box(W, 12, .25f, -6, 20, 13, 18, st, S, cSlate);
            foreach (int sd in new[] { -1, 1 }) R.Box(S, sd > 0 ? 12 : -20, 12.6f, 17.9f, sd > 0 ? 20 : -12, 13.6f, 18.3f, cPortland2);
            // portik: podyum, basamaklar, 10 sütun, saçaklık, alınlık
            R.Step(x, -9, -6, 9, -1, 2.6f, st);
            for (int s = 0; s < 7; s++) R.Step(x, -7, -1 + s * .5f, 7, -.5f + s * .5f, 2.6f - (s + 1) * .294f, cPortland2);
            for (int c = 0; c < 10; c++) { R.Cyl(S, -8.1f + c * 1.8f, 2.6f, -1.8f, .43f, 9, st, 10); R.Post(x, -8.1f + c * 1.8f, -1.8f, .43f, 11.6f); }   // aralarından geçilebilsin
            R.Box(S, -9, 11.6f, -6, 9, 12.9f, -1.2f, st);
            R.Pediment(S, 0, -3.6f, 5, 18.4f, 12.9f, 16.2f, cLead, st);
            R.Box(S, -3, 2.6f, -6.05f, 3, 8, -5.95f, cDarkDoor);
            R.Sign(x, "UNIVERSITY COLLEGE LONDON", st, C("#2b2b2b"), 0, 12.25f, -1.15f, 12, .9f);
            // kubbe: kolonlu kasnak, kurşun kubbe (kesik koni dilimleri), fener
            float dv = -13;
            R.Cyl(S, 0, 15, dv, 5.2f, 3.4f, st, 16);
            for (int c = 0; c < 16; c++) { float a = c * Mathf.PI / 8; R.Cyl(S, Mathf.Cos(a) * 5.55f, 15, dv + Mathf.Sin(a) * 5.55f, .22f, 3.2f, cPortland2, 6); }
            R.Cyl(S, 0, 18.3f, dv, 5.9f, .5f, cPortland2, 16);
            float rd = 5.3f, y = 18.8f;
            for (int s = 0; s < 6; s++)
            {
                float a0 = s * Mathf.PI / 12, a1 = (s + 1) * Mathf.PI / 12, r0 = rd * Mathf.Cos(a0), r1 = rd * Mathf.Cos(a1), h = rd * (Mathf.Sin(a1) - Mathf.Sin(a0));
                R.Cyl(S, 0, y, dv, r0, h, cLead, 16, r1 / r0); y += h;
            }
            R.Cyl(S, 0, y - .4f, dv, 1, 2.6f, st, 8); R.Cyl(S, 0, y + 2.2f, dv, 1.2f, .7f, cLead, 8, .2f);
            // çarpışma
            R.Col(x, -20, -20, 20, -6, 15); R.Col(x, -20, -6, -12, 18, 13); R.Col(x, 12, -6, 20, 18, 13);
        }

        // ---------- SOAS ve Birkbeck: tuğla arka blok, taş ön bina, ağaçlı avlu ----------
        static void Soas(Ctx x, R4 R)
        {
            var S = x.S; var W = x.W; Color st = C("#d9cfba");
            // Birkbeck: arka tuğla blok, üst kat geri çekilmiş taş
            R.Box(W, -21, .25f, -21, 21, 16, -5, cUniBrick, S, cSlate);
            R.Box(W, -19, 16, -19, 19, 19.5f, -7, st, S, cSlate);
            for (float yb = 3.8f; yb < 16; yb += 3.6f) R.Box(S, -21.15f, yb, -5.1f, 21.15f, yb + .25f, -4.85f, st);
            R.Box(S, -2.5f, .25f, -4.95f, 2.5f, 3.4f, -4.8f, cDarkDoor);
            R.Sign(x, "BIRKBECK", C("#5b2a6e"), Color.white, 0, 4.6f, -4.75f, 6, 1.1f);
            // SOAS: ön taş bina (sol), ağaçlı avlu (sağ)
            R.Box(W, -21, .25f, 1, -3, 12, 21, st, S, cSlate);
            R.Box(S, -21.15f, 11.6f, 20.9f, -2.85f, 12.6f, 21.2f, cPortland2);
            R.Box(S, -14.5f, .25f, 20.95f, -9.5f, 3.6f, 21.1f, cDarkDoor);
            R.Sign(x, "SOAS", C("#8a1538"), Color.white, -12, 4.8f, 21.15f, 5, 1.3f);
            R.Box(S, 0, .26f, -2, 21, .32f, 21, cUniLawn);
            R.Box(S, 0, .27f, 8.5f, 21, .33f, 10.5f, cPortland2);
            foreach (var (u, v) in new[] { (5f, 3f), (15f, 3f), (5f, 16f), (15f, 16f), (10f, 18.5f) }) R.Tree(x, u, v, 1.15f);
            R.Col(x, -21, -21, 21, -5, 19.5f); R.Col(x, -21, 1, -3, 21, 12);
        }

        // ---------- Gordon Square bahçesi ve Institute of Education ----------
        static void GordonSquare(Ctx x, R4 R)
        {
            var S = x.S; var W = x.W;
            // bahçe: çimen, çapraz yollar, parmaklık, ağaçlar
            R.Box(S, -21, .26f, -21, 3, .32f, 21, cUniLawn);
            R.Box(S, -10.2f, .27f, -21, -7.8f, .33f, 21, cPortland2);
            R.Box(S, -21, .27f, -1.2f, 3, .33f, 1.2f, cPortland2);
            // parmaklık: yolların uçlarında kapı boşlukları
            void RailCol(float u0, float v0, float u1, float v1) { R.Box(S, u0, .3f, v0, u1, 1.3f, v1, cRail); R.Col(x, u0, v0, u1, v1, 1.3f); }
            RailCol(-21, -21, -10.2f, -20.85f); RailCol(-7.8f, -21, 3, -20.85f);
            RailCol(-21, 20.85f, -10.2f, 21); RailCol(-7.8f, 20.85f, 3, 21);
            RailCol(-21, -21, -20.85f, -1.2f); RailCol(-21, 1.2f, -20.85f, 21);
            RailCol(2.85f, -21, 3, -1.2f); RailCol(2.85f, 1.2f, 3, 21);
            foreach (var (u, v) in new[] { (-16f, -15f), (-3f, -15f), (-16f, 15f), (-3f, 15f), (-16f, -5f), (-3f, 6f), (-14f, 7f), (-4f, -6f) }) R.Tree(x, u, v, 1.2f);
            // Institute of Education: uzun brütalist beton blok, kat bantları, dışa taşan merdiven kuleleri, pilotili zemin kat
            R.Box(S, 6.5f, .25f, -21, 20, 3.6f, 21, C("#2f3a44"));                          // camlı zemin kat
            R.Box(W, 6, 3.6f, -21, 21, 22, 21, cConcrete, S, Ct.Hex(0x8c8a84));
            for (float yb = 3.6f; yb < 22; yb += 3.6f) R.Box(S, 5.7f, yb, -21.2f, 21.2f, yb + .45f, 21.2f, Ct.Hex(0xbdbab2));
            foreach (float v in new[] { -14f, 0f, 14f }) R.Box(S, 3.8f, .25f, v - 2, 6, 25, v + 2, cConcrete, null, Ct.Hex(0x8c8a84));
            for (float v = -19; v <= 19; v += 4.75f) R.Box(S, 6.3f, .25f, v - .4f, 7.1f, 3.6f, v + .4f, cConcrete);
            R.Sign(x, "INSTITUTE OF EDUCATION", Ct.Hex(0x2f3a44), Color.white, 13.5f, 2.6f, 21.25f, 11, .9f);
            R.Col(x, 6, -21, 21, 21, 22);
            foreach (float v in new[] { -14f, 0f, 14f }) R.Col(x, 3.8f, v - 2, 6, v + 2, 25);
        }
    }
}
