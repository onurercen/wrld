using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// İkinci tur ek simge yapılar (Unity'ye özel; sehir.html'de yok): simgesiz kalan boş bloklara, gerçekteki yerlerine yakın.
    /// Bloklar EXTRAS listesinde (alt boş: başka bloğa taşınmaz); BuildExtra buraya düşer. Ön cephe trafiğe açık sokağa bakar (LandmarkFront).
    /// Yerel çerçeve R4: u sağa, v öne; blok içi ±22 m. Rng kullanılmaz.
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>Ön cephenin yönü: trafiğe açık ilk kenar (önce güneşli +z, sonra -z, +x, -x); kapalı sokakta cepheyi ev sırası örterdi.</summary>
        public static (int fx, int fz) LandmarkFront(int i, int j)
        {
            var o = RoadSides(i, j);   // -z, +z, -x, +x
            return o[1] ? (0, 1) : o[0] ? (0, -1) : o[3] ? (1, 0) : o[2] ? (-1, 0) : (0, 1);
        }

        static bool LandmarksExtra(Ctx x, string key)
        {
            var (fx, fz) = LandmarkFront(x.i, x.j);
            var R = new R4 { cx = x.ax + x.A / 2, cz = x.az + x.A / 2, fx = fx, fz = fz };
            switch (key)
            {
                case "xbarbican": Barbican(x, R); return true;
                case "xiwm": WarMuseum(x, R); return true;
                case "xpeckham": PeckhamLibrary(x, R); return true;
                case "xhorniman": Horniman(x, R); return true;
                case "xeltham": ElthamPalace(x, R); return true;
                case "xkenwood": Kenwood(x, R); return true;
                case "xwalthamstow": Walthamstow(x, R); return true;
                case "xcroydonair": CroydonAirport(x, R); return true;
                case "xbbc": TelevisionCentre(x, R); return true;
                case "xchiswick": ChiswickHouse(x, R); return true;
                case "xtwickenham": Twickenham(x, R); return true;
                case "xhampton": HamptonCourt(x, R); return true;
            }
            return false;
        }

        // ---------- ortak parçalar ----------
        /// <summary>Dilimli kubbe: r yarıçap, h yükseklik.</summary>
        static void Dome(R4 R, Geo g, float u, float y, float v, float r, float h, Color c, int seg = 16)
        {
            for (int s = 0; s < 6; s++)
            {
                float a0 = s * Mathf.PI / 12, a1 = (s + 1) * Mathf.PI / 12, r0 = r * Mathf.Cos(a0), r1 = r * Mathf.Cos(a1), dh = h * (Mathf.Sin(a1) - Mathf.Sin(a0));
                R.Cyl(g, u, y, v, r0, dh, c, seg, r1 / r0); y += dh;
            }
        }
        /// <summary>Mahyası u yönünde beşik çatı.</summary>
        static void RidgeU(R4 R, Geo g, float u, float v, float len, float span, float y1, float y2, Color rc, Color wc)
        { var p = R.P(u, v); g.Gable(p.x, p.y, len, span, R.fx != 0 ? Mathf.PI / 2 : 0, y1, y2, rc, wc, true); }
        /// <summary>Çevresinde mazgal dişleri olan korkuluk.</summary>
        static void Crenel(R4 R, Geo g, float u0, float v0, float u1, float v1, float y, Color c)
        {
            for (float u = u0; u <= u1 - .9f; u += 2) { R.Box(g, u, y, v0, u + 1, y + 1, v0 + .4f, c); R.Box(g, u, y, v1 - .4f, u + 1, y + 1, v1, c); }
            for (float v = v0 + 2; v <= v1 - 1.9f; v += 2) { R.Box(g, u0, y, v, u0 + .4f, y + 1, v + 1, c); R.Box(g, u1 - .4f, y, v, u1, y + 1, v + 1, c); }
        }
        /// <summary>Basamaklı, sütunlu, alınlıklı giriş: arka yüzü v0, ön yüzü v1. Merdivenle sahanlığa çıkılır.</summary>
        static void Portico(Ctx x, R4 R, float u, float hw, float v0, float v1, float yb, float yt, int n, Color c, Color step)
        {
            int st = Mathf.Max(1, Mathf.RoundToInt((yb - .25f) / .3f));
            for (int s = 0; s < st; s++) R.Step(x, u - hw - .4f, v1, u + hw + .4f, v1 + .5f + s * .5f, yb - s * .3f, step);
            R.Step(x, u - hw - .4f, v0, u + hw + .4f, v1 + .1f, yb, step);
            float sp = (2 * hw - 1.4f) / (n - 1), cr = Mathf.Min(.6f, (sp - .94f) / 2);   // sütun aralarından geçilebilsin
            for (int k = 0; k < n; k++)
            {
                float cu = u - hw + .7f + k * sp, b = cr + .2f, cv = v1 - .8f;
                R.Box(x.S, cu - b, yb, cv - b, cu + b, yb + .4f, cv + b, c); R.StepCol(x, cu - b, cv - b, cu + b, cv + b, yb + .4f);
                R.Cyl(x.S, cu, yb + .4f, cv, cr, yt - yb - .9f, c, 12, .86f); R.Post(x, cu, cv, cr, yt);
                R.Box(x.S, cu - b, yt - .5f, cv - b, cu + b, yt, cv + b, c);
            }
            R.Box(x.S, u - hw - .3f, yt, v0, u + hw + .3f, yt + 1.3f, v1 + .3f, c);
            R.Pediment(x.S, u, (v0 + v1) / 2, v1 - v0, 2 * hw + .2f, yt + 1.3f, yt + 1.3f + hw * .42f, c, c);
        }

        // ---------- Neasden Tapınağı'nın merdiveni ----------
        static readonly (int, int) NEASDEN = (-17, -15);
        /// <summary>Tapınak pişirilmiş (Landmarks); kaidesinin çarpışması orada atlanır (BakedStep), burada basamak olarak kurulur.
        /// Pişirilmiş kademeler 0,55-1,1 m yüksek olduğundan aralarına ek basamaklar çizilir.</summary>
        static void NeasdenSteps(Ctx x)
        {
            var R = new R4 { cx = -1056, cz = -928, fx = 0, fz = 1 }; var c = C("#e9e2d4");
            R.StepCol(x, -20, -16, 20, 14, 2.5f); R.StepCol(x, -8, 14, 8, 18, 1.4f); R.StepCol(x, -6, 18, 6, 20, .8f);
            for (int k = 0; k < 3; k++) R.Step(x, -6, 14, 6, 14.5f + k * .5f, 2.22f - k * .275f, c);
            R.Step(x, -6, 18, 6, 18.5f, 1.1f, c); R.Step(x, -6, 20, 6, 20.5f, .52f, c);
            for (int k = -6; k <= 6; k++) R.Post(x, k * 2, 11.6f, .4f, 11);
        }
        /// <summary>British Museum: pişirilmiş iki yüksek kademenin arasına ek basamaklar; kaide ve ön sütunlar.</summary>
        static readonly (int, int) BRITISH = (0, -6);
        static void BritishSteps(Ctx x)
        {
            var R = new R4 { cx = 32, cz = -352, fx = 0, fz = 1 }; var c = C("#d9d1bc");
            R.StepCol(x, -20, 12, 20, 16.5f, 1.5f); R.StepCol(x, -9, 16.5f, 9, 19.5f, 1.5f); R.StepCol(x, -8, 19.5f, 8, 21.4f, .85f);
            R.Step(x, -8, 19.5f, 8, 20.1f, 1.18f, c); R.Step(x, -8, 21.4f, 8, 21.95f, .55f, c);
            R.Box(x.S, -1.6f, 1.5f, 12, 1.6f, 6.6f, 12.06f, c); R.Box(x.S, -1.2f, 1.5f, 12, 1.2f, 6.2f, 12.12f, C("#2e2a26"));   // kapı
            for (float u = -8; u <= 8; u += 2.3f) R.Post(x, u, 18.7f, .6f, 13.5f); for (float u = -19; u <= 19; u += 2.5f) if (Mathf.Abs(u) > 9) R.Post(x, u, 15.5f, .55f, 13.5f);
        }
        /// <summary>Çarpışması blokla (basamaklı) kurulan pişirilmiş kaideler: Neasden, British Museum.</summary>
        static readonly Vector2[] BAKED_STEPS = { new Vector2(-1076, -914), new Vector2(-1064, -910), new Vector2(12, -335.5f), new Vector2(23, -332.5f) };
        public static bool BakedStep(float x0, float z1) { foreach (var b in BAKED_STEPS) if (Mathf.Abs(x0 - b.x) < .1f && Mathf.Abs(z1 - b.y) < .1f) return true; return false; }

        // ---------- Barbican: üç brütalist kule, teras blokları, göl ----------
        static void Barbican(Ctx x, R4 R)
        {
            var S = x.S; Color conc = C("#a39a8c"), dk = C("#857c70"), brick = C("#8a4f3c"), white = C("#e9e6df");
            R.Box(S, -22, .28f, -22, 22, .34f, 22, brick);
            foreach (var (u, v, h) in new[] { (-14.5f, -13f, 104f), (0f, -13f, 112f), (14.5f, -13f, 108f) })
            {
                R.Box(x.W, u - 4.4f, .3f, v - 4.4f, u + 4.4f, h, v + 4.4f, conc, S, dk);
                for (float y = 9; y < h - 4; y += 3.4f)
                {   // testere dişli balkonlar: her katta düz tabla, köşelerde yukarı kıvrık uç
                    R.Box(S, u - 5.6f, y, v - 3, u + 5.6f, y + .7f, v + 3, conc); R.Box(S, u - 3, y, v - 5.6f, u + 3, y + .7f, v + 5.6f, conc);
                    foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                            R.Box(S, u + a * 4.5f - .8f, y + .3f, v + b * 4.5f - .8f, u + a * 4.5f + .8f, y + 1.3f, v + b * 4.5f + .8f, dk);
                }
                R.Box(S, u - 5, h, v - 5, u + 5, h + 2.5f, v + 5, dk); R.Box(S, u - 2.5f, h + 2.5f, v - 2.5f, u + 2.5f, h + 6, v + 2.5f, conc);
                R.Col(x, u - 5.3f, v - 5.3f, u + 5.3f, v + 5.3f, h);
            }
            foreach (int s in new[] { -1, 1 })
            {   // teras blokları: beton bantlar, beyaz tonoz çatılar
                float a = s < 0 ? -21 : 13;
                R.Box(x.W, a, .3f, -5, a + 8, 20, 21, conc, S, dk);
                for (float y = 3.5f; y < 20; y += 3.4f) R.Box(S, a - .5f, y, -5.3f, a + 8.5f, y + .8f, 21.3f, conc);
                for (float v = -3; v < 20; v += 4) for (int k = 0; k < 3; k++) R.Box(S, a + .3f, 20 + k * .7f, v - 1.7f + k * .5f, a + 7.7f, 20.7f + k * .7f, v + 1.7f - k * .5f, white);
                R.Col(x, a - .5f, -5.3f, a + 8.5f, 21.3f, 21);
            }
            R.Box(S, -9.5f, .3f, -4, 9.5f, .8f, 12, conc); R.Box(S, -9, .5f, -3.5f, 9, .86f, 11.5f, cWater);
            foreach (float u in new[] { -5f, 0, 5 }) { R.Cyl(S, u, .8f, 3, .9f, .3f, conc, 10); R.Cyl(S, u, 1.1f, 3, .12f, 2.2f, white, 6, .3f); }
            R.Col(x, -9.5f, -4, 9.5f, 12, 1);
            R.Box(S, -6, .34f, 19.6f, 6, 3, 20.2f, conc); R.Sign(x, "BARBICAN", conc, C("#e8641b"), 0, 1.8f, 20.25f, 10, 1.8f); R.Col(x, -6, 19.6f, 6, 20.2f, 3);
        }

        // ---------- Imperial War Museum: revak, yüksek bakır kubbe, iki gemi topu ----------
        static void WarMuseum(Ctx x, R4 R)
        {
            var S = x.S; Color brick = C("#b99a72"), stone = C("#ddd5c2"), copper = C("#5fa18a"), slate = C("#4f555c"), gun = C("#5b636b");
            R.Box(x.W, -21, .3f, -16, 21, 12, -5, brick, S, slate); R.Box(S, -21.3f, 11.6f, -16.3f, 21.3f, 12.4f, -4.7f, stone);
            RidgeU(R, S, 0, -10.5f, 42, 10.5f, 12.4f, 15.5f, slate, brick);
            foreach (int s in new[] { -1, 1 }) { R.Box(x.W, s * 18 - 3.5f, .3f, -17, s * 18 + 3.5f, 13.5f, -3.5f, brick, S, slate); R.Box(S, s * 18 - 3.8f, 13.3f, -17.3f, s * 18 + 3.8f, 14, -3.2f, stone); }
            R.Box(S, -7, .3f, -15, 7, 15.5f, -4.5f, stone);
            Portico(x, R, 0, 7, -4.6f, 0, 1.75f, 11, 6, stone, C("#c4bca8"));
            R.Box(S, -1.3f, 1.75f, -4.6f, 1.3f, 6, -4.4f, C("#2e2a26"));
            R.Cyl(S, 0, 15.5f, -10, 5.2f, 1.2f, stone, 20); R.Cyl(S, 0, 16.7f, -10, 4.3f, 7, stone, 16);
            for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6; R.Cyl(S, Mathf.Cos(a) * 4.7f, 16.7f, -10 + Mathf.Sin(a) * 4.7f, .32f, 6.6f, stone, 8); }
            R.Cyl(S, 0, 23.3f, -10, 5.2f, .8f, stone, 20); Dome(R, S, 0, 24.1f, -10, 4.6f, 7, copper);
            R.Cyl(S, 0, 30.8f, -10, .8f, 2, stone, 8); R.Cyl(S, 0, 32.8f, -10, .95f, 1.3f, copper, 8, .1f);
            R.Col(x, -21.3f, -16.3f, 21.3f, -4.8f, 16); foreach (int s in new[] { -1, 1 }) R.Col(x, s * 18 - 3.6f, -17, s * 18 + 3.6f, -3.5f, 14);
            // 15 inçlik iki top: kaide, kundak, öne doğru hafif kalkık namlu
            R.Box(S, -5.5f, .3f, 7, 5.5f, 1.1f, 14, stone);
            foreach (int s in new[] { -1, 1 })
            {
                R.Box(S, s * 2.2f - 1, 1.1f, 7.6f, s * 2.2f + 1, 2.6f, 11, gun);
                for (int k = 0; k < 13; k++)
                {
                    float v = 7.4f + k, y = 2.9f + k * .16f, r = .78f - k * .033f;
                    R.Box(S, s * 2.2f - r, y - r * .5f, v, s * 2.2f + r, y + r * .5f, v + 1.02f, gun); R.Box(S, s * 2.2f - r * .5f, y - r, v, s * 2.2f + r * .5f, y + r, v + 1.02f, gun);
                }
            }
            R.Col(x, -5.5f, 7, 5.5f, 14, 4);
            foreach (int s in new[] { -1, 1 }) { R.Box(S, s * 9 - 1.5f, .3f, 2, s * 9 + 1.5f, .33f, 22, C("#cdc5b0")); foreach (float v in new[] { 4f, 12, 19 }) R.Tree(x, s * 16, v, 1.2f); }
            R.Sign(x, "IMPERIAL WAR MUSEUM", stone, C("#2b2b2b"), 0, 11.65f, .35f, 12, .9f);
        }

        // ---------- Peckham Library: ters L, turkuaz bakır, turuncu bere ----------
        static void PeckhamLibrary(Ctx x, R4 R)
        {
            var S = x.S; Color turq = C("#3fa79a"), turq2 = C("#348c82"), steel = C("#6a7278"), orange = C("#e4572e");
            R.Box(S, -22, .28f, -22, 22, .34f, 22, C("#c2b8a6"));
            R.Box(x.W, -14, .3f, -14, 14, 22, -4, C("#8fb6c0"), S, turq2);                       // dikey camlı kütle
            Color[] pane = { C("#d94f70"), C("#f0c43c"), C("#4aa3d8"), C("#6fbf73") };
            for (int k = 0; k < 9; k++) for (int f = 0; f < 5; f++) if ((k * 3 + f * 5) % 4 != 1) R.Box(S, -13 + k * 3, 2 + f * 4, -14.15f, -11 + k * 3, 4.8f + f * 4, -14, pane[(k + f * 2) % 4]);
            R.Box(S, -14.4f, 13, -14.4f, 14.4f, 22.4f, 7, turq);                                 // öne taşan üst kütle
            for (float u = -13.6f; u <= 13.6f; u += 1.7f) R.Box(S, u - .08f, 13, 7, u + .08f, 22.4f, 7.12f, turq2);
            for (int k = 0; k < 8; k++) R.Box(S, -12.6f + k * 3.3f, 15.2f + k % 3, 7, -11 + k * 3.3f, 17.2f + k % 3, 7.18f, C("#22323a"));
            foreach (var (u, v) in new[] { (-12f, 5f), (-7.5f, 3f), (-2f, 5.4f), (2.5f, 3f), (7f, 5.2f), (12f, 3.4f) }) { R.Cyl(S, u, .3f, v, .28f, 12.7f, steel, 8); R.Col(x, u - .3f, v - .3f, u + .3f, v + .3f, 13); }
            R.Cyl(S, -3, 22.4f, -3, 5.5f, 1.4f, C("#4c5559"), 16, .8f); R.Cyl(S, -3, 23.8f, -2.4f, 6.5f, .9f, orange, 20, 1.05f); R.Cyl(S, -3, 24.7f, -2.4f, 6.8f, 1, orange, 20, .5f);   // bere
            foreach (var (t, u) in new[] { ("L", 2f), ("I", 3.6f), ("B", 5.2f), ("R", 7f), ("A", 8.8f), ("R", 10.6f), ("Y", 12.4f) })
            { R.Sign(x, t, steel, Color.white, u, 23.7f, 5.1f, 1.7f, 2.4f); R.Box(S, u - .1f, 22.4f, 4.7f, u + .1f, 24.9f, 5, steel); }
            R.Box(S, -3, .3f, -4, 3, 3.6f, -3.8f, C("#22323a")); R.Sign(x, "PECKHAM LIBRARY", turq2, Color.white, 0, 4.5f, -3.75f, 9, 1.1f);
            R.Col(x, -14, -14, 14, -4, 24);
            foreach (float u in new[] { -17f, -6, 6, 17 }) R.Tree(x, u, 18, 1);
            foreach (float u in new[] { -11f, 0, 11 }) { R.Box(S, u - 1.5f, .34f, 13, u + 1.5f, .8f, 13.7f, C("#6b4a2e")); R.Col(x, u - 1.5f, 13, u + 1.5f, 13.7f, .8f); }
        }

        // ---------- Horniman Museum: saat kulesi, tonozlu salon, kış bahçesi ----------
        static void Horniman(Ctx x, R4 R)
        {
            var S = x.S; Color stone = C("#d9bd8b"), st2 = C("#c4a673"), roof = C("#5b6a72"), glass = C("#cfe6ea"), white = C("#f4f6f4"), dark = C("#2e2a26");
            R.Box(S, -4, .3f, -22, 4, 13, 8, stone); // tonozlu ana salon
            for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 12, b = (k + 1) * Mathf.PI / 12; R.Box(S, -4 * Mathf.Cos(a) - .3f, 13 + 4 * Mathf.Sin(a), -22, 4 * Mathf.Cos(a) + .3f, 13 + 4 * Mathf.Sin(b), k < 5 ? 8.2f : 7.8f, k == 0 ? st2 : roof); }
            R.Box(x.W, 4, .3f, -20, 17, 9, 4, stone, S, roof); R.Box(S, 4, 8.7f, -20.3f, 17.3f, 9.5f, 4.3f, st2);
            R.Box(S, -3, 4.5f, 8, 3, 10.5f, 8.12f, C("#3f8fa8"));                                    // mozaik pano
            for (int k = 0; k < 8; k++) R.Box(S, -2.7f + k * .7f, 5 + k % 3 * .5f, 8.12f, -2.3f + k * .7f, 8.6f + k % 2 * .8f, 8.17f, k % 2 == 0 ? C("#e9c46a") : C("#e8e2d0"));
            // kule: köşeleri yuvarlak gövde, dört saat, köşe kulecikleri
            float tu = -8, tv = 4;
            R.Box(S, tu - 3, .3f, tv - 3.8f, tu + 3, 26, tv + 3.8f, stone); R.Box(S, tu - 3.8f, .3f, tv - 3, tu + 3.8f, 26, tv + 3, stone);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                { R.Cyl(S, tu + a * 2.9f, .3f, tv + b * 2.9f, 1, 29, stone, 12); R.Cyl(S, tu + a * 2.9f, 29.3f, tv + b * 2.9f, 1.25f, .5f, st2, 12); Dome(R, S, tu + a * 2.9f, 29.8f, tv + b * 2.9f, 1, 1.4f, st2, 10); }
            foreach (float y in new[] { 8f, 17, 25.4f }) R.Box(S, tu - 4, y, tv - 4, tu + 4, y + .5f, tv + 4, st2);
            R.Cyl(S, tu, 26, tv, 3, 4, stone, 16); Dome(R, S, tu, 30, tv, 2.9f, 2.6f, st2);
            foreach (int s in new[] { -1, 1 })
            {   // saat kadranı: basamaklı disk + akrep/yelkovan
                for (int k = 0; k < 5; k++) { float h = -1.6f + k * .64f, w = Mathf.Sqrt(1.75f * 1.75f - Mathf.Pow(h + .32f, 2)); float f = tv + s * 3.8f; R.Box(S, tu - w, 21.3f + h, Mathf.Min(f, f + s * .12f), tu + w, 21.94f + h, Mathf.Max(f, f + s * .12f), white); }
                float g0 = tv + s * 3.92f, g1 = tv + s * 3.98f; R.Box(S, tu - .08f, 21.3f, Mathf.Min(g0, g1), tu + .08f, 22.7f, Mathf.Max(g0, g1), dark); R.Box(S, tu, 21.22f, Mathf.Min(g0, g1), tu + 1, 21.38f, Mathf.Max(g0, g1), dark);
            }
            R.Box(S, tu - 1.1f, .3f, tv + 3.8f, tu + 1.1f, 3.6f, tv + 3.86f, dark);
            R.Sign(x, "HORNIMAN MUSEUM", st2, C("#2b2b2b"), 0, 3.6f, 8.2f, 7.4f, .9f);
            // Viktorya dönemi kış bahçesi: beyaz çerçeve, cam, ortada kubbe
            R.Box(S, -20, .3f, -20, -9, 4.5f, -8, glass); RidgeU(R, S, -14.5f, -14, 11, 12, 4.5f, 8, glass, glass);
            for (float u = -20; u <= -9; u += 1.375f) { R.Box(S, u - .07f, .3f, -8, u + .07f, 4.6f, -7.9f, white); R.Box(S, u - .07f, .3f, -20.1f, u + .07f, 4.6f, -20, white); }
            R.Box(S, -20.1f, 4.4f, -20.1f, -8.9f, 4.7f, -7.9f, white); R.Cyl(S, -14.5f, 6.5f, -14, 2.2f, 2.4f, white, 12); Dome(R, S, -14.5f, 8.9f, -14, 2.2f, 1.8f, glass, 12);
            R.Col(x, -20, -20, -9, -8, 8); R.Col(x, -4, -22, 4, 8.2f, 17); R.Col(x, 4, -20, 17, 4.3f, 10); R.Col(x, tu - 4, tv - 4, tu + 4, tv + 4, 32);
            R.Box(S, -11, .3f, 11, 8, .33f, 14, C("#d6cbb2"));
            foreach (var (u, v) in new[] { (-18f, 17f), (-17f, -2f), (13f, 9f), (18f, 17f), (5f, 19f) }) R.Tree(x, u, v, 1.1f);
        }

        // ---------- Eltham Palace: ortaçağ büyük salonu, Art Deco kanat, hendek ----------
        static void ElthamPalace(Ctx x, R4 R)
        {
            var S = x.S; Color stone = C("#cbbd9f"), brick = C("#a5634a"), tile = C("#7a4a38"), lead = C("#6f7d80"), dark = C("#2f3a44");
            foreach (var (a, b, c, d) in new[] { (-22f, 15f, -3f, 20f), (3f, 15f, 22f, 20f) })   // hendek (köprünün iki yanı)
            { R.Box(S, a, .3f, b - .4f, c, .8f, d + .4f, stone); R.Box(S, a + .3f, .5f, b, c - .3f, .86f, d, cWater); R.Col(x, a, b - .4f, c, d + .4f, 1); }
            R.Box(S, -3, .3f, 10, 3, .36f, 22, C("#b7ab93")); foreach (int s in new[] { -1, 1 }) { R.Box(S, s * 2.7f - .25f, .3f, 14, s * 2.7f + .25f, 1.4f, 21, stone); R.Col(x, s * 2.7f - .25f, 14, s * 2.7f + .25f, 21, 1.4f); }
            // büyük salon
            R.Box(S, -21, .3f, -14, 2, 10, -3, stone); RidgeU(R, S, -9.5f, -8.5f, 23, 11, 10, 18, tile, stone);
            for (int k = 0; k < 7; k++)
            {
                float u = -20.2f + k * 3.6f; R.Box(S, u - .4f, .3f, -3, u + .4f, 8, -1.9f, stone); R.Box(S, u - .4f, 8, -3, u + .4f, 9, -2.4f, stone);
                if (k < 6) foreach (float o in new[] { 1.25f, 2.35f }) { R.Box(S, u + o - .4f, 4.2f, -3, u + o + .4f, 8.6f, -2.9f, dark); R.Box(S, u + o - .5f, 6.3f, -2.95f, u + o + .5f, 6.5f, -2.85f, stone); }
            }
            R.Cyl(S, -9.5f, 17, -8.5f, .9f, 2.6f, stone, 6); R.Cyl(S, -9.5f, 19.6f, -8.5f, 1.1f, 2.4f, lead, 6, .05f);
            // 1930'lar kanadı: yuvarlak giriş holü, kavisli revak, köşe pavyonları
            R.Box(x.W, 4, .3f, -20, 21, 9, -1, brick, S, tile); R.Box(S, 3.8f, 8.7f, -20.2f, 21.2f, 9.4f, -.8f, stone);
            RidgeU(R, S, 12.5f, -10.5f, 17, 18, 9.4f, 14.5f, tile, brick);
            R.Cyl(S, 5.5f, .3f, 1, 5.5f, 9.5f, stone, 24); R.Cyl(S, 5.5f, 9.8f, 1, 5.8f, .6f, lead, 24); Dome(R, S, 5.5f, 10.4f, 1, 4.4f, 1.8f, C("#cfe6ea"), 20);
            for (int k = 0; k < 5; k++) R.Box(S, 1.9f + k * 1.8f - .3f, .3f, 6.3f, 1.9f + k * 1.8f + .3f, 5.2f, 6.9f, stone);
            R.Box(S, 1.2f, 5.2f, 5, 9.8f, 6, 7.1f, stone); R.Box(S, 4.3f, .3f, 6.4f, 6.7f, 3.8f, 6.55f, dark);
            foreach (float u in new[] { 17f, 20f }) { R.Box(S, u - .7f, 9, -11, u + .7f, 18, -9.6f, brick); R.Box(S, u - .9f, 17.4f, -11.2f, u + .9f, 18, -9.4f, stone); }
            R.Col(x, -21, -14, 2, -1.9f, 16); R.Col(x, 4, -20, 21, -1, 14); x.cols.Add(AsfaltSehir.Col.Circle(R.P(5.5f, 1).x, R.P(5.5f, 1).y, 5.7f, 11)); R.Col(x, 1.2f, 5, 9.8f, 7.1f, 6);
            R.Sign(x, "ELTHAM PALACE", stone, C("#2b2b2b"), 5.5f, 5.6f, 7.2f, 7, .7f);
            foreach (var (u, v) in new[] { (-17f, 7f), (-8f, 10f), (17f, 8f), (-16f, -19f) }) R.Tree(x, u, v, 1.2f);
        }

        // ---------- Kenwood House: beyaz neoklasik köşk, limonluk, çim ve gölet ----------
        static void Kenwood(Ctx x, R4 R)
        {
            var S = x.S; Color cream = C("#f3ecd8"), white = C("#fbf9f2"), slate = C("#5a626a"), glass = C("#33424c");
            R.Box(x.W, -9, .3f, -18, 9, 13, -8, cream, S, slate); R.Box(S, -9.3f, 12.6f, -18.3f, 9.3f, 13.4f, -7.7f, white); 
            { var p = R.P(9.3f, -18.3f); var q = R.P(-9.3f, -7.7f); S.Hip(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y), 13.4f, 16.5f, slate); }
            foreach (int s in new[] { -1, 1 })
            {
                R.Box(S, s * 15.2f - 6.2f, .3f, -16, s * 15.2f + 6.2f, 6.5f, -8.5f, cream); R.Box(S, s * 15.2f - 6.4f, 6.3f, -16.2f, s * 15.2f + 6.4f, 7.2f, -8.3f, white);
                for (int k = 0; k < 5; k++)
                {   // limonluk / kütüphane: yüksek kemerli pencereler arasında ince payeler
                    float u = s * 15.2f - 4.4f + k * 2.2f; R.Box(S, u - .7f, 1, -8.5f, u + .7f, 5, -8.42f, glass); R.Box(S, u - .45f, 5, -8.5f, u + .45f, 5.5f, -8.42f, glass);
                    R.Box(S, u - 1.25f, .3f, -8.5f, u - .95f, 6.3f, -8.25f, white);
                }
                R.Box(S, s * 6 - .8f, 13, -14, s * 6 + .8f, 18, -12, cream); R.Col(x, s * 15.2f - 6.3f, -16.2f, s * 15.2f + 6.3f, -8.2f, 7);
            }
            Portico(x, R, 0, 5.5f, -8, -4, 1.15f, 10.6f, 4, white, C("#d8d0bc")); R.Box(S, -1.1f, 1.15f, -8, 1.1f, 5, -7.9f, glass);
            R.Col(x, -9.3f, -18.3f, 9.3f, -7.8f, 16);
            R.Sign(x, "KENWOOD HOUSE", white, C("#2b2b2b"), 0, 11.25f, -3.65f, 8, .8f);
            R.Box(S, -21, .3f, -2, 21, .33f, .5f, C("#d6cbb2")); R.Box(S, -1.2f, .3f, 0, 1.2f, .33f, 8, C("#d6cbb2"));
            { var p = R.P(0, 14.5f); bool t = R.fx != 0; S.Cyl(p.x, .25f, p.y, t ? 5.6f : 15, .12f, t ? 15 : 5.6f, C("#8d8a78"), 32); S.Cyl(p.x, .26f, p.y, t ? 5 : 14.4f, .16f, t ? 14.4f : 5, cWater, 32); for (float u = -13; u < 13; u += 2) { float d = 5 * Mathf.Sqrt(1 - (u + 1) * (u + 1) / (14.4f * 14.4f)); R.Col(x, u, 14.5f - d, u + 2, 14.5f + d, .6f); } }
            foreach (var (u, v) in new[] { (-19f, 6f), (-18f, 20f), (19f, 5f), (18.5f, 20f), (-12f, 5f), (12f, 5f) }) R.Tree(x, u, v, 1.4f);
        }

        // ---------- Walthamstow Stadium: neonlu Art Deco cephe, arkada tazı pisti ----------
        static void Walthamstow(Ctx x, R4 R)
        {
            var S = x.S; Color white = C("#f4f2ec"), black = C("#1d1d1f"), red = C("#ff3b30"), blue = C("#3aa0ff"), sand = C("#d9bf8c");
            void Oval(float hu, float r, float y, Color c) { R.Box(S, -hu, .28f, -8 - r, hu, y, -8 + r, c); foreach (int s in new[] { -1, 1 }) R.Cyl(S, s * hu, .28f, -8, r, y - .28f, c, 28); }
            Oval(9.5f, 12, .36f, sand); Oval(9.5f, 7.6f, .4f, cGrass);
            for (float u = -9; u <= 9; u += 3) foreach (float o in new[] { -7.6f, 12f, -12f, 7.6f }) R.Box(S, u - .06f, .3f, -8 + o - .06f, u + .06f, 1.3f, -8 + o + .06f, white);
            foreach (float o in new[] { -12f, 7.6f, -7.6f, 12f }) { R.Box(S, -9.5f, 1.2f, -8 + o - .06f, 9.5f, 1.32f, -8 + o + .06f, white); R.Col(x, -9.5f, -8 + o - .06f, 9.5f, -8 + o + .06f, 1.3f); }   // pist korkuluğu: virajlar açık
            // cephe: basamaklı beyaz duvar, siyah şeritler, neon kenarlar
            R.Box(S, -20, .3f, 9, 20, 8, 14, white); R.Box(S, -13, 8, 9, 13, 11.5f, 14, white); R.Box(S, -7, 11.5f, 9, 7, 15, 14, white);
            foreach (var (hw, y) in new[] { (20f, 8f), (13f, 11.5f), (7f, 15f) }) R.Box(x.bulb, -hw, y - .12f, 14, hw, y + .12f, 14.18f, hw == 13 ? blue : red);
            foreach (var (u, y0, y1) in new[] { (13f, 8f, 11.5f), (7f, 11.5f, 15f), (20f, .5f, 8f) }) foreach (int s in new[] { -1, 1 }) R.Box(x.bulb, s * u - .12f, y0, 14, s * u + .12f, y1, 14.18f, u == 13 ? blue : red);
            foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) R.Box(S, s * 16.5f - 2.6f, 2 + k * 1.8f, 14, s * 16.5f + 2.6f, 2.7f + k * 1.8f, 14.1f, black);
            R.Sign(x, "WALTHAMSTOW", black, red, 0, 10, 14.12f, 22, 2.4f); R.Sign(x, "STADIUM", black, blue, 0, 6.8f, 14.12f, 14, 1.9f);
            // tabelanın tepesindeki neon tazı
            R.Box(S, -4, 15, 11.4f, -3.8f, 16.2f, 11.6f, black); R.Box(S, 3.8f, 15, 11.4f, 4, 16.2f, 11.6f, black);
            foreach (var (a, b, c, d) in new[] { (-3f, 16.8f, 2.4f, 17.6f), (2f, 17.4f, 3.2f, 18.5f), (3f, 17.9f, 4.4f, 18.3f), (-3.6f, 16.2f, -2.8f, 16.9f), (-4.8f, 16, -3.4f, 16.3f), (2, 16.2f, 3.4f, 16.9f), (3.2f, 16, 4.8f, 16.3f), (-4.6f, 17.4f, -3, 17.6f) })
                R.Box(x.bulb, a, b, 11.4f, c, d, 11.6f, red);
            R.Box(S, -5, 3.6f, 14, 5, 4.1f, 17, black); R.Box(x.bulb, -5, 3.75f, 17, 5, 3.95f, 17.1f, blue);
            for (int k = 0; k < 4; k++) R.Box(S, -4.2f + k * 2.2f, .3f, 14, -2.4f + k * 2.2f, 3.3f, 14.08f, C("#2f3a44"));
            R.Col(x, -20, 9, 20, 14.1f, 15);
            foreach (int s in new[] { -1, 1 }) { R.Cyl(S, s * 20.5f, .3f, -20, .25f, 17, C("#6a7278"), 8); R.Box(x.bulb, s * 20.5f - 1.2f, 16.6f, -20.3f, s * 20.5f + 1.2f, 18.4f, -19.8f, cLamp); R.Col(x, s * 20.5f - .3f, -20.3f, s * 20.5f + .3f, -19.7f, 17); }
        }

        // ---------- Croydon Airport: 1928 terminali, kontrol kulesi, ayaklar üstünde Heron ----------
        static void CroydonAirport(Ctx x, R4 R)
        {
            var S = x.S; Color stone = C("#d6d0c2"), st2 = C("#bdb6a5"), glass = C("#7fa6b8"), silver = C("#dfe3e6"), red = C("#b3262e"), steel = C("#6a7278");
            R.Box(x.W, -21, .3f, -18, 21, 9, -6, stone, S, st2); R.Box(S, -21.3f, 8.8f, -18.3f, 21.3f, 9.7f, -5.7f, st2);
            R.Box(x.W, -8, .3f, -19, 8, 12, -4.5f, stone, S, st2); R.Box(S, -8.3f, 11.8f, -19.3f, 8.3f, 12.6f, -4.2f, st2);
            R.Box(S, -3.6f, 12.6f, -14, 3.6f, 17, -7, stone); R.Box(S, -4.4f, 17, -14.8f, 4.4f, 17.5f, -6.2f, st2); R.Box(S, -3.8f, 17.5f, -14.2f, 3.8f, 20.5f, -6.8f, glass);
            foreach (float u in new[] { -3.8f, -1.3f, 1.3f, 3.8f }) foreach (float v in new[] { -14.2f, -6.8f }) R.Box(S, u - .12f, 17.5f, v - .12f, u + .12f, 20.5f, v + .12f, silver);
            R.Box(S, -4.2f, 20.5f, -14.6f, 4.2f, 21, -6.4f, st2); R.Cyl(S, 0, 21, -10.5f, .12f, 7, steel, 6); R.Box(S, .1f, 26.2f, -10.55f, 2.2f, 27.6f, -10.45f, red);
            for (int k = 0; k < 4; k++) R.Box(S, -5.4f + k * 3.2f, .3f, -4.5f, -4.2f + k * 3.2f, 8, -4, st2);
            R.Box(S, -1.6f, .3f, -4.5f, 1.6f, 4, -4.4f, C("#2e2a26"));
            R.Sign(x, "CROYDON AIRPORT", st2, C("#1f3f6e"), 0, 10.4f, -4.4f, 13, 1.5f); R.Col(x, -21.3f, -18.3f, 21.3f, -5.7f, 10); R.Col(x, -8.3f, -19.3f, 8.3f, -4, 13);
            // de Havilland Heron: dört motorlu, burnu sola, dört ayak üstünde
            float y = 6, v0 = 9;
            foreach (var (u, v) in new[] { (-3f, 6f), (-3f, 12f), (3f, 9f) }) { R.Cyl(S, u, .3f, v, .25f, y - .6f, steel, 8); R.Col(x, u - .3f, v - .3f, u + .3f, v + .3f, 5); }
            for (int k = 0; k < 14; k++)
            {
                float u = -8 + k * 1.15f, r = k == 0 ? .55f : k == 1 ? .85f : k < 9 ? 1 : 1 - (k - 8) * .13f, c = y + (k > 8 ? (k - 8) * .07f : 0);
                R.Box(S, u, c - r * .55f, v0 - r, u + 1.17f, c + r * .55f, v0 + r, silver); R.Box(S, u, c - r, v0 - r * .55f, u + 1.17f, c + r, v0 + r * .55f, silver);
                if (k > 1 && k < 10) R.Box(S, u + .3f, c + .1f, v0 - r - .02f, u + .8f, c + .5f, v0 + r + .02f, C("#22323a"));
            }
            R.Box(S, -8, y - .1f, v0 - 1.03f, 3, y + .02f, v0 + 1.03f, red); R.Box(S, -7, y + .45f, v0 - .75f, -6, y + .85f, v0 + .75f, C("#22323a"));
            R.Box(S, -3.2f, y - .75f, v0 - 10, -.8f, y - .5f, v0 + 10, silver); R.Box(S, 6, y + .5f, v0 - 3.6f, 7.4f, y + .68f, v0 + 3.6f, silver); R.Box(S, 5.8f, y + .5f, v0 - .12f, 7.8f, y + 3.4f, v0 + .12f, red);
            foreach (float o in new[] { -5.6f, -3, 3, 5.6f }) { R.Box(S, -4.4f, y - .95f, v0 + o - .38f, -1.8f, y - .25f, v0 + o + .38f, silver); R.Box(S, -4.6f, y - 1.6f, v0 + o - .08f, -4.5f, y + .4f, v0 + o + .08f, C("#1d1d1f")); }
            R.Box(S, -21, .28f, -2, 21, .33f, 1.5f, C("#8b8d90"));
            foreach (float u in new[] { -18f, 13f, 19f }) R.Tree(x, u, 17, 1);
        }

        // ---------- BBC Television Centre: halka bina, Helios heykeli, noktalı stüdyo duvarı ----------
        static void TelevisionCentre(Ctx x, R4 R)
        {
            var S = x.S; Color brick = C("#a3664b"), band = C("#ded8ca"), glass = C("#5e7f97"), gold = C("#c9a227"), dark = C("#22282e");
            const int N = 28; const float r = 13.5f, dep = 7; float cu = 2, cv = -4.5f;
            for (int k = 0; k < N; k++)
            {
                float a = (k + .5f) * Mathf.PI * 2 / N; if (k == 6 || k == 7) continue;   // öndeki geçit
                var p = R.P(cu + Mathf.Cos(a) * r, cv + Mathf.Sin(a) * r); var c = R.P(cu, cv); float th = Mathf.Atan2(p.y - c.y, p.x - c.x), ang = Mathf.Atan2(-Mathf.Cos(th), -Mathf.Sin(th));
                float w = 2 * (r + dep / 2) * Mathf.Tan(Mathf.PI / N) + .02f;
                x.W.OBox(p.x, p.y, w, dep, ang, .3f, 21, k % 2 == 0 ? glass : Color.Lerp(glass, band, .15f), S, C("#77797b"));
                for (int f = 0; f < 6; f++) S.OBox(p.x, p.y, w + .05f, dep + .3f, ang, 3.6f + f * 3.5f, 4.5f + f * 3.5f, f == 5 ? band : brick);
                x.cols.Add(AsfaltSehir.Col.OBB(p.x, p.y, w / 2, dep / 2, ang, 21));
            }
            { var p = R.P(cu, cv); S.Cyl(p.x, .28f, p.y, 9.8f, .08f, 9.8f, C("#c9c2b4"), 32); S.Cyl(p.x, .3f, p.y, 3.4f, .5f, 3.4f, band, 24); S.Cyl(p.x, .5f, p.y, 3.1f, .36f, 3.1f, cWater, 24); x.cols.Add(AsfaltSehir.Col.Circle(p.x, p.y, 3.4f, 1)); }
            R.Cyl(S, cu, .5f, cv, .4f, 9, band, 10); R.Cyl(S, cu, 9.5f, cv, .55f, .4f, gold, 10);   // Helios
            R.Cyl(S, cu, 9.9f, cv, .3f, 1.9f, gold, 8, .7f); { var p = R.P(cu, cv); S.Ball(p.x, 12.2f, p.y, .32f, gold); }
            foreach (int s in new[] { -1, 1 }) R.Box(S, Mathf.Min(cu, cu + s * 1.4f), 11.3f, cv - .12f, Mathf.Max(cu, cu + s * 1.4f), 11.5f, cv + .12f, gold);
            // Stüdyo 1: penceresiz tuğla küp, "atom noktaları"
            R.Box(S, -21.5f, .3f, 8, -8, 15, 21, brick); R.Box(S, -21.7f, 14.6f, 7.8f, -7.8f, 15.4f, 21.2f, band);
            for (int a = 0; a < 6; a++) for (int b = 0; b < 4; b++) R.Box(S, -20.4f + a * 2.1f, 6.6f + b * 2, 21, -19.9f + a * 2.1f, 7.1f + b * 2, 21.2f, band);
            R.Box(S, -16.5f, .3f, 21, -13, 3.4f, 21.08f, dark);
            R.Sign(x, "BBC TELEVISION CENTRE", dark, Color.white, -14.75f, 4.9f, 21.12f, 12.5f, 1.3f); R.Col(x, -21.5f, 8, -8, 21.1f, 15);
            foreach (var (u, v) in new[] { (12f, 18f), (19f, 14f), (4f, 19f) }) R.Tree(x, u, v, 1);
        }

        // ---------- Chiswick House: Palladio tarzı villa, sekizgen kubbe, dikilitaş bacalar ----------
        static void ChiswickHouse(Ctx x, R4 R)
        {
            var S = x.S; Color stone = C("#ebe3cd"), st2 = C("#d3c9ae"), lead = C("#8b979b"), dark = C("#33424c"), gravel = C("#d6cbb2");
            R.Box(S, -10.5f, .3f, -20, 10.5f, 4, 0, st2); R.Box(S, -10, 4, -19.5f, 10, 12, -.5f, stone); R.Box(S, -10.5f, 11.8f, -20, 10.5f, 12.8f, 0, st2);
            foreach (int s in new[] { -1, 1 })
            {
                R.Box(S, s * 7.8f - .9f, 5.6f, -.5f, s * 7.8f + .9f, 9.4f, -.42f, dark); R.Box(S, s * 7.8f - 1.3f, 9.4f, -.5f, s * 7.8f + 1.3f, 9.9f, -.3f, st2); R.Box(S, s * 7.8f - .7f, 1.4f, 0, s * 7.8f + .7f, 2.8f, .08f, dark);
                foreach (float v in new[] { -16f, -10, -4 }) R.Box(S, s > 0 ? 10 : -10.08f, 5.6f, v - .8f, s > 0 ? 10.08f : -10, 9.4f, v + .8f, dark);
                for (int k = 0; k < 4; k++) R.Cyl(S, s * 9.4f, 12.8f, -17.5f + k * 5, .75f, 4.6f, stone, 4, .3f);   // dikilitaş bacalar
                // iki yana açılan çift kollu merdiven
                for (int k = 0; k < 10; k++) { float a = 5.2f + k * .55f; R.Step(x, s > 0 ? a : -a - .55f, 1, s > 0 ? a + .55f : -a, 4, 4 - k * .37f, st2); }
            }
            R.Step(x, -5.6f, 0, 5.6f, 4.4f, 4, st2);
            Portico(x, R, 0, 5, -.5f, 4, 4, 10.6f, 6, stone, st2);
            R.Box(S, -1, 4, -.5f, 1, 8, -.4f, dark);
            R.Cyl(S, 0, 12.8f, -10, 6, 3.6f, stone, 8); R.Cyl(S, 0, 16.4f, -10, 6.4f, .6f, st2, 8);
            for (int k = 0; k < 4; k++) R.Cyl(S, 0, 17 + k * .35f, -10, 5.9f - k * .45f, .35f, lead, 8); Dome(R, S, 0, 18.4f, -10, 4.3f, 2.8f, lead, 8);
            R.Col(x, -10.5f, -20, 10.5f, -.5f, 17); R.StepCol(x, -10.5f, -.5f, 10.5f, 0, 4);
            R.Box(S, -2, .3f, 6, 2, .33f, 22, gravel); R.Box(S, -21, .3f, 8, 21, .33f, 10.5f, gravel);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float v in new[] { 13f, 19f }) { R.Box(S, s * 3.6f - .5f, .3f, v - .5f, s * 3.6f + .5f, 1.6f, v + .5f, stone); R.Cyl(S, s * 3.6f, 1.6f, v, .3f, .9f, stone, 10, 2); R.Col(x, s * 3.6f - .5f, v - .5f, s * 3.6f + .5f, v + .5f, 2.5f); }
                R.Box(S, s * 11 - 5, .3f, 12, s * 11 + 5, 1.2f, 12.7f, C("#3f7a35")); R.Col(x, s * 11 - 5, 12, s * 11 + 5, 12.7f, 1.2f);
                foreach (float v in new[] { -16f, -6, 4, 18 }) R.Tree(x, s * 17, v, 1.3f);
            }
            R.Sign(x, "CHISWICK HOUSE", stone, C("#2b2b2b"), 0, 11.25f, 4.35f, 7.5f, .8f);
        }

        // ---------- Twickenham: ragbi stadyumu ----------
        static void Twickenham(Ctx x, R4 R)
        {
            var S = x.S; Color green = C("#1f5c46"), seat = C("#2f7a5c"), conc = C("#c9c7c0"), roof = C("#e4e8ea"), steel = C("#8d969c"), white = Color.white, red = C("#c8102e");
            R.Box(S, -9, .3f, -13, 9, .36f, 13, C("#3f8f3a"));
            for (int k = 0; k < 6; k += 2) foreach (int s in new[] { -1, 1 }) R.Box(S, -9, .36f, s > 0 ? k * 2 : -k * 2 - 2, 9, .37f, s > 0 ? k * 2 + 2 : -k * 2, C("#4a9d44"));
            foreach (float v in new[] { -11f, -5, 0, 5, 11 }) R.Box(S, -8, .37f, v - .08f, 8, .385f, v + .08f, white);
            foreach (int s in new[] { -1, 1 })
            {
                R.Box(S, s * 8 - .08f, .37f, -12.4f, s * 8 + .08f, .385f, 12.4f, white);
                foreach (int a in new[] { -1, 1 }) R.Box(S, a * 1.4f - .09f, .3f, s * 11 - .09f, a * 1.4f + .09f, 7, s * 11 + .09f, white); R.Col(x, -1.5f, s * 11 - .1f, 1.5f, s * 11 + .1f, 7);   // H kale
                R.Box(S, -1.4f, 2.6f, s * 11 - .08f, 1.4f, 2.78f, s * 11 + .08f, white);
                for (int k = 0; k < 10; k++)
                {   // iki kat tribün: basamak basamak yükselen sıralar
                    float o = 9.6f + k * .95f, y = 1.2f + k * 1.25f + (k > 4 ? 2.4f : 0); var c = k == 5 ? conc : k % 2 == 0 ? seat : green;
                    R.Box(S, s > 0 ? o : -21.4f, .3f, -21.4f, s > 0 ? 21.4f : -o, y, 21.4f, c);
                    float e = 13.4f + k * .7f; R.Box(S, -9.6f, .3f, s > 0 ? e : -21.4f, 9.6f, y, s > 0 ? 21.4f : -e, c);
                }
                // dış cephe: beton kuşaklar ve dikey ayaklar
                for (float y = 4; y < 17; y += 4) { R.Box(S, s > 0 ? 21.4f : -21.8f, y, -21.8f, s > 0 ? 21.8f : -21.4f, y + .8f, 21.8f, conc); R.Box(S, -21.8f, y, s > 0 ? 21.4f : -21.8f, 21.8f, y + .8f, s > 0 ? 21.8f : -21.4f, conc); }
                for (float t = -20; t <= 20; t += 5) { R.Box(S, s * 21.6f - .3f, .3f, t - .3f, s * 21.6f + .3f, 21, t + .3f, steel); R.Box(S, t - .3f, .3f, s * 21.6f - .3f, t + .3f, 21, s * 21.6f + .3f, steel); }
                // çatı: sahaya açık çerçeve
                R.Box(S, s > 0 ? 11.5f : -22, 21, -22, s > 0 ? 22 : -11.5f, 21.8f, 22, roof); R.Box(S, -11.5f, 21, s > 0 ? 14.6f : -22, 11.5f, 21.8f, s > 0 ? 22 : -14.6f, roof);
                R.Box(x.bulb, s > 0 ? 11.4f : -11.7f, 20.6f, -12, s > 0 ? 11.7f : -11.4f, 20.9f, 12, cLamp);
                R.Col(x, s > 0 ? 9.6f : -21.9f, -21.9f, s > 0 ? 21.9f : -9.6f, 21.9f, 22); R.Col(x, -9.6f, s > 0 ? 13.4f : -21.9f, 9.6f, s > 0 ? 21.9f : -13.4f, 22);
            }
            R.Sign(x, "TWICKENHAM", white, red, 0, 14.4f, 21.95f, 18, 2.4f); R.Sign(x, "HOME OF ENGLAND RUGBY", green, white, 0, 10.4f, 21.95f, 18, 1.4f);
            R.Box(S, -4, .3f, 21.4f, 4, 3.8f, 21.92f, C("#22282e"));
        }

        // ---------- Hampton Court: Tudor kapı kulesi, mazgallı kanatlar, avlu, bacalar ----------
        static void HamptonCourt(Ctx x, R4 R)
        {
            var S = x.S; Color brick = C("#a2513a"), bk2 = C("#8a4331"), stone = C("#ddd2b8"), lead = C("#6f7d80"), dark = C("#2e2a26"), gravel = C("#d6cbb2");
            void Wing(float u0, float v0, float u1, float v1, float h)
            { R.Box(x.W, u0, .3f, v0, u1, h, v1, brick, S, lead); R.Box(S, u0 - .15f, h - 1.2f, v0 - .15f, u1 + .15f, h - .8f, v1 + .15f, stone); Crenel(R, S, u0, v0, u1, v1, h, stone); R.Col(x, u0, v0, u1, v1, h); }
            Wing(-21, 0, -5, 7, 9.5f); Wing(5, 0, 21, 7, 9.5f); Wing(-21, -21, -14, 0, 9.5f); Wing(14, -21, 21, 0, 9.5f);
            // arkada Büyük Salon
            R.Box(S, -14, .3f, -21, 14, 12, -12, brick); Crenel(R, S, -14, -21, 14, -12, 12, stone); RidgeU(R, S, 0, -16.5f, 26, 7.6f, 12, 18, lead, brick); R.Col(x, -14, -21, 14, -12, 17);
            for (int k = 0; k < 6; k++) { float u = -11.5f + k * 4.6f; R.Box(S, u - 1, 5, -12, u + 1, 10.4f, -11.9f, dark); foreach (float o in new[] { -1.05f, 0, 1.05f }) R.Box(S, u + o - .1f, 5, -11.95f, u + o + .1f, 10.6f, -11.82f, stone); }
            // büyük kapı kulesi: kemerli geçit açık, köşelerde sekizgen kuleler
            foreach (int s in new[] { -1, 1 }) { R.Box(S, s > 0 ? 1.9f : -5, .3f, -.5f, s > 0 ? 5 : -1.9f, 16, 8, brick); R.Col(x, s > 0 ? 1.9f : -5, -.5f, s > 0 ? 5 : -1.9f, 8, 18); foreach (float v in new[] { -.3f, 7.9f }) { var p = R.P(s * 5, v); x.cols.Add(AsfaltSehir.Col.Circle(p.x, p.y, 1.35f, 18)); } }
            R.Box(S, -1.9f, 5, -.5f, 1.9f, 16, 8, brick); R.Box(S, -2.3f, 4.4f, 7.8f, 2.3f, 5.1f, 8.15f, stone);
            foreach (int s in new[] { -1, 1 }) R.Box(S, s > 0 ? 1.9f : -2.3f, .3f, 7.9f, s > 0 ? 2.3f : -1.9f, 5, 8.15f, stone);
            R.Box(S, -1.7f, 7.4f, 8, 1.7f, 13.4f, 8.9f, stone); for (int k = 0; k < 3; k++) { R.Box(S, -1.45f + k, 8, 8.9f, -.55f + k, 10, 8.96f, dark); R.Box(S, -1.45f + k, 10.8f, 8.9f, -.55f + k, 12.8f, 8.96f, dark); }
            Crenel(R, S, -5, -.5f, 5, 8, 16, stone);
            foreach (int a in new[] { -1, 1 }) foreach (float v in new[] { -.3f, 7.9f })
                { R.Cyl(S, a * 5, .3f, v, 1.25f, 18.5f, bk2, 8); foreach (float y in new[] { 5.2f, 11, 15.6f }) R.Cyl(S, a * 5, y, v, 1.4f, .35f, stone, 8); R.Cyl(S, a * 5, 18.8f, v, 1.45f, .6f, stone, 8); Dome(R, S, a * 5, 19.4f, v, 1.2f, 2, lead, 8); R.Cyl(S, a * 5, 21.3f, v, .06f, 1.4f, C("#c9a227"), 6); }
            // bezemeli Tudor bacaları
            foreach (var (u, v) in new[] { (-17.5f, 3.5f), (-10f, 3.5f), (10f, 3.5f), (17.5f, 3.5f), (-17.5f, -10f), (17.5f, -10f) })
            { R.Box(S, u - 1.3f, 9.5f, v - .7f, u + 1.3f, 11, v + .7f, bk2); foreach (float o in new[] { -.65f, .65f }) { R.Cyl(S, u + o, 11, v, .42f, 3.4f, brick, 8); R.Cyl(S, u + o, 14.4f, v, .6f, .5f, bk2, 8); } }
            R.Box(S, -14, .3f, -12, 14, .34f, 0, C("#b7ab93")); R.Cyl(S, 0, .34f, -6, 2, .7f, stone, 8); R.Cyl(S, 0, .6f, -6, 1.7f, .5f, cWater, 8); R.Cyl(S, 0, 1, -6, .3f, 2.2f, stone, 8); R.Col(x, -2, -8, 2, -4, 1.2f);
            R.Box(S, -1.9f, .3f, -.5f, 1.9f, .35f, 22, gravel);
            foreach (int s in new[] { -1, 1 })
            {
                R.Box(S, s * 11.5f - 7, .3f, 11.5f, s * 11.5f + 7, 1, 12, C("#3f7a35")); R.Col(x, s * 11.5f - 7, 11.5f, s * 11.5f + 7, 12, 1);
                foreach (float u in new[] { 6f, 12, 18 }) { R.Cyl(S, s * u, .3f, 17, 1.3f, 4.6f, C("#2f6b33"), 10, .08f); R.Col(x, s * u - .8f, 16.2f, s * u + .8f, 17.8f, 4); }   // budanmış porsuklar
            }
            R.Sign(x, "HAMPTON COURT PALACE", stone, C("#2b2b2b"), 0, 6.3f, 8.12f, 7, .8f);
        }
    }
}
