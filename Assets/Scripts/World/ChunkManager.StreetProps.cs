using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: sokak eşyası modelleri. Bloğun üç mesh'ine girer: x.pr ("esya": arabalar, direkler, dükkânlar), x.pd ("ufak esya":
    /// 125 m'den uzakta çizilmez) — ikisi de CityProp malzemesi, köşe alfası = yüzey türü — ve x.tx ("yazi": harfler, 90 m). Yerleşim ChunkManager.Street.cs (kaldırım) ve ChunkManager.Kerb.cs (yol kenarı) içinde.
    /// Marka adları uydurmadır. Hiçbiri blok rastgelesini tüketmez.
    /// </summary>
    public partial class ChunkManager
    {
        // ---------- yüzey türleri (CityProp: köşe alfası) ----------
        const float GLOSS = .5f, PAINT = .36f, GLASS = .3f, SHOPGL = .2f, NIGHTLIT = .1f, LIT = 0;
        static Color Al(Color c, float a) { c.a = a; return c; }
        static Color Hx(int hex, float a = 1) => Al(Ct.Hex(hex), a);
        static readonly Color pBlack = Hx(0x1c1f22, .6f), pSteel = Hx(0x8d9296, GLOSS), pGalv = Hx(0x787d80, .7f), pGlass = Hx(0x161b20, GLASS), pTyre = Hx(0x17181a),
            pRim = Hx(0x9a9ea3, GLOSS), pChrome = Hx(0xb4b8bc, .32f), pWood = Hx(0x7d5f42), pGold = Hx(0xb8963e, GLOSS), pRed = Hx(0xb51226, PAINT), pWhite = Hx(0xe4e2dc, .8f),
            pGreen = Hx(0x2f4a3a, .7f), pIron = Hx(0x3b3936, .75f), pIronD = Hx(0x232220, .8f), pConc = Hx(0x9d9a93), pSignBack = Hx(0x6d7276, .7f), pAmber = Hx(0xffa412, LIT),
            pBlue = Hx(0x1f4fa3, .8f), pSoil = Hx(0x3d2f22);

        /// <summary>Yol kenarı çerçevesi: o köşe, u kenar boyunca, v yoldan içeri (kaldırıma) doğru; birim ve dik.</summary>
        struct Fr
        {
            public float ox, oz, ux, uz, vx, vz;
            public Fr(float ox, float oz, float ux, float uz, float vx, float vz) { this.ox = ox; this.oz = oz; this.ux = ux; this.uz = uz; this.vx = vx; this.vz = vz; }
            public Vector2 P(float u, float v) => new Vector2(ox + ux * u + vx * v, oz + uz * u + vz * v);
            public Vector3 P3(float u, float v, float y) => new Vector3(ox + ux * u + vx * v, y, oz + uz * u + vz * v);
            public float Ang => Mathf.Atan2(-uz, ux);
            public Fr At(float u, float v) { var p = P(u, v); return new Fr(p.x, p.y, ux, uz, vx, vz); }
            public void Box(Geo g, float u0, float u1, float v0, float v1, float y0, float y1, Color c)
            {
                var p = P((u0 + u1) / 2, (v0 + v1) / 2);
                g.OBox(p.x, p.y, Mathf.Abs(u1 - u0), Mathf.Abs(v1 - v0), Ang, y0, y1, c);
            }
            public void Cyl(Geo g, float u, float v, float y0, float r, float h, Color c, int seg = 8, float top = -1) { var p = P(u, v); g.Tube(p.x, y0, p.y, r, h, c, seg, top); }
            /// <summary>Yalnız yola bakan yüz (4 köşe).</summary>
            public void Front(Geo g, float u0, float u1, float v, float y0, float y1, Color c) => Panel(g, P3((u0 + u1) / 2, v, (y0 + y1) / 2), N(false, -1), Mathf.Abs(u1 - u0), y1 - y0, c);
            /// <summary>Yola bakan yüz ve iki yanı (12 köşe): duvara dayalı ince profiller.</summary>
            public void Bar(Geo g, float u0, float u1, float v0, float v1, float y0, float y1, Color c)
            {
                Front(g, u0, u1, v0, y0, y1, c); float vm = (v0 + v1) / 2, ym = (y0 + y1) / 2;
                Panel(g, P3(u0, vm, ym), N(true, -1), v1 - v0, y1 - y0, c); Panel(g, P3(u1, vm, ym), N(true, 1), v1 - v0, y1 - y0, c);
            }
            /// <summary>Yatay üst yüz (4 köşe): yere gömülü kapaklar.</summary>
            public void Top(Geo g, float u0, float u1, float v0, float v1, float y, Color c) => Flat4(g, this, u0, u1, v0, v1, y, c);
            public Col Hit(float u0, float u1, float v0, float v1, float h) { var p = P((u0 + u1) / 2, (v0 + v1) / 2); return Col.OBB(p.x, p.y, Mathf.Abs(u1 - u0) / 2, Mathf.Abs(v1 - v0) / 2, Ang, h); }
            /// <summary>Düşey levha yüzü: yön s = -1 yola, +1 binaya bakar (along: u ekseni yönünde ±1 bakar).</summary>
            public Vector2 N(bool along, float s) => along ? new Vector2(ux * s, uz * s) : new Vector2(vx * s, vz * s);
        }

        /// <summary>Düşey dörtgen: merkez o, bakış yönü n (yatay birim), w × h.</summary>
        static void Panel(Geo g, Vector3 o, Vector2 n, float w, float h, Color c)
        {
            var r = new Vector3(n.y, 0, -n.x) * (w / 2); var up = new Vector3(0, h / 2, 0);
            g.Quad(o - r - up, o + r - up, o + r + up, o - r + up, new Vector3(n.x, 0, n.y), 0, 0, c);
        }
        /// <summary>Düşey yuvarlak levha (k köşeli); a0 ile üçgen/sekizgen döndürülür.</summary>
        static void Disc(Geo g, Vector3 o, Vector2 n, float r, Color c, int k = 14, float a0 = 0) =>
            g.Fan(o, new Vector3(n.y, 0, -n.x), Vector3.up, r, k, new Vector3(n.x, 0, n.y), c, a0);
        static Vector3 Off(Vector3 o, Vector2 n, float d) => new Vector3(o.x + n.x * d, o.y, o.z + n.y * d);
        static void Txt(Ctx x, string s, Vector3 o, Vector2 n, float w, float h, Color c) => SignAtlas.Text(x.tx, s, o, n.x, n.y, w, h, c);

        // =====================================================================
        //  park etmiş arabalar (durağan: Cars.all'da değil, trafik kararlarını etkilemez; çarpışma kutusu var)
        // =====================================================================
        struct CarShape { public float L, W, H, belt, hood, g0, g1, r0, r1; public bool van, cab; }   // L yarı boy; g0/g1 cam altı arka/ön, r0/r1 tavan arka/ön (ileri +)
        static readonly CarShape[] CARS = {
            new CarShape { L = 1.98f, W = .87f, H = 1.47f, belt = .93f, hood = .86f, g0 = -1.86f, g1 = 1.05f, r0 = -1.5f, r1 = .3f },     // hatchback
            new CarShape { L = 2.28f, W = .9f, H = 1.44f, belt = .92f, hood = .85f, g0 = -1.6f, g1 = 1.12f, r0 = -.85f, r1 = .3f },       // sedan
            new CarShape { L = 2.2f, W = .93f, H = 1.68f, belt = 1.06f, hood = 1f, g0 = -2.05f, g1 = 1.15f, r0 = -1.75f, r1 = .4f },      // SUV
            new CarShape { L = 2.45f, W = .95f, H = 2.1f, belt = 1.12f, hood = 1.05f, g0 = -2.4f, g1 = 1.65f, r0 = -2.36f, r1 = .95f, van = true },
            new CarShape { L = 2.27f, W = .9f, H = 1.82f, belt = 1.05f, hood = .97f, g0 = -2.02f, g1 = 1f, r0 = -1.8f, r1 = .42f, cab = true } };
        static readonly int[] CARCOL = { 0xd9dadb, 0x17191c, 0x8f959b, 0x4e545b, 0xc9cdd0, 0x1f2f4a, 0x26282b, 0x7a1f22, 0x5d6b78, 0xe6e4df, 0x31483c, 0x9a8f7c };
        /// <summary>Test sayacı: çizilen park etmiş araba.</summary>
        public static int CarN;
        const string PLL = "ABCDEFGHJKLMNOPRSTUVWXY";

        /// <summary>(cx, cz) merkezli, (fx, fz) yönüne bakan araba. Boy 4–4,9 m, tekerlek yarıçapı ,32 (oyundaki arabalarla aynı ölçek).</summary>
        static void ParkedCar(Ctx x, float cx, float cz, float fx, float fz, int seed)
        {
            CarN++; var g = x.pr; float Hs(int k) => Geo.TH(cx, cz, 700 + seed * 17 + k);
            float t = Hs(0); var S = CARS[t < .4f ? 0 : t < .64f ? 1 : t < .86f ? 2 : t < .95f ? 3 : 4];
            var body = S.cab ? Hx(0x111214, PAINT) : S.van && Hs(1) < .7f ? Hx(0xdcdcda, PAINT) : Hx(CARCOL[(int)(Hs(1) * CARCOL.Length)], PAINT);
            float dust = .9f + .12f * Hs(2); body = new Color(body.r * dust, body.g * dust, body.b * dust, PAINT + .22f * Hs(3));   // kimi cilalı, kimi tozlu
            float rx = fz, rz = -fx;   // sağ
            Vector3 V3(float r, float y, float f) => new Vector3(cx + rx * r + fx * f, y, cz + rz * r + fz * f);
            // dörtgeni m noktasından dışarı bakacak şekilde çevir
            void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
            {
                var n = Vector3.Cross(b - a, c - a); var mid = (a + b + c + d) / 4 - V3(0, .7f, 0);
                if (Vector3.Dot(n, mid) < 0) g.QuadAuto(a, d, c, b, col); else g.QuadAuto(a, b, c, d, col);
            }
            // ---- alt gövde: istasyonlar (ileri, alt, üst, yarı genişlik) ----
            float L = S.L, W = S.W, b0 = S.belt, hd = S.hood;
            float[] sf = { -L, -L + .12f, S.g0 + .05f, S.g1 - .05f, L - .22f, L }, sb = { .36f, .24f, .2f, .2f, .24f, .34f },
                st = { b0 - .2f, b0 - .02f, b0, hd + .03f, hd - .13f, hd - .3f }, sw = { W - .09f, W - .02f, W, W, W - .04f, W - .15f };
            for (int k = 0; k < 5; k++)
            {
                Q(V3(-sw[k], st[k], sf[k]), V3(sw[k], st[k], sf[k]), V3(sw[k + 1], st[k + 1], sf[k + 1]), V3(-sw[k + 1], st[k + 1], sf[k + 1]), body);
                foreach (int sd in new[] { -1, 1 })
                    Q(V3(sd * sw[k], sb[k], sf[k]), V3(sd * sw[k + 1], sb[k + 1], sf[k + 1]), V3(sd * sw[k + 1], st[k + 1], sf[k + 1]), V3(sd * sw[k], st[k], sf[k]), body);
            }
            Q(V3(-sw[0], sb[0], -L), V3(sw[0], sb[0], -L), V3(sw[0], st[0], -L), V3(-sw[0], st[0], -L), body);
            Q(V3(-sw[5], sb[5], L), V3(sw[5], sb[5], L), V3(sw[5], st[5], L), V3(-sw[5], st[5], L), body);
            // ---- kabin: önce boyalı yüzler, üstüne içeri çekilmiş camlar (direkler kendiliğinden kalır) ----
            float gw = W - .05f, rw = S.van ? W - .12f : W - .2f, yb = b0 - .01f, yr = S.H;
            Vector3 A0 = V3(-gw, yb, S.g0), A1 = V3(gw, yb, S.g0), B0 = V3(-gw, yb, S.g1), B1 = V3(gw, yb, S.g1),
                C0 = V3(-rw, yr, S.r0), C1 = V3(rw, yr, S.r0), D0 = V3(-rw, yr, S.r1), D1 = V3(rw, yr, S.r1);
            void Win(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float u1, float w0, float w1, Color col)   // a-b alt, d-c üst kenar
            {
                Vector3 Bi(float u, float w) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), w);
                var n = Vector3.Cross(b - a, d - a).normalized; if (Vector3.Dot(n, (a + b + c + d) / 4 - V3(0, .7f, 0)) < 0) n = -n;
                Q(Bi(u0, w0) + n * .008f, Bi(u1, w0) + n * .008f, Bi(u1, w1) + n * .008f, Bi(u0, w1) + n * .008f, col);
            }
            Q(A0, A1, C1, C0, body); Q(B0, B1, D1, D0, body); Q(C0, C1, D1, D0, body); Q(A0, B0, D0, C0, body); Q(A1, B1, D1, C1, body);
            Win(B0, B1, D1, D0, .05f, .95f, .06f, .93f, pGlass); if (!S.van) Win(A0, A1, C1, C0, .07f, .93f, .14f, .9f, pGlass);
            foreach (int sd in new[] { -1, 1 })
            {
                Vector3 a = sd < 0 ? A0 : A1, b = sd < 0 ? B0 : B1, c = sd < 0 ? D0 : D1, d = sd < 0 ? C0 : C1;
                if (S.van) Win(a, b, c, d, .66f, .95f, .1f, .8f, pGlass);
                else { Win(a, b, c, d, .1f, .49f, .08f, .88f, pGlass); Win(a, b, c, d, .53f, .94f, .08f, .88f, pGlass); }
                // eşik ve kapı derzleri
                float o = sd * (W + .004f);
                Q(V3(o, .2f, -L + .95f), V3(o, .2f, L - 1f), V3(o, .3f, L - 1f), V3(o, .3f, -L + .95f), pBlack);
                foreach (float df in S.van ? new[] { .55f } : new[] { -.75f, .16f, 1f }) Q(V3(o, .32f, df), V3(o, .32f, df + .015f), V3(o, b0 - .06f, df + .015f), V3(o, b0 - .06f, df), pBlack);
                // ayna
                Vector3 m0 = V3(sd * (W + .02f), b0 + .02f, S.g1 - .42f), m1 = V3(sd * (W + .17f), b0 + .02f, S.g1 - .42f), my = Vector3.up * .13f, mf = new Vector3(fx, 0, fz) * .1f;
                g.QuadAuto(sd < 0 ? m0 : m1, sd < 0 ? m1 : m0, (sd < 0 ? m1 : m0) + my, (sd < 0 ? m0 : m1) + my, pGlass);
                Q(m0 + mf, m1 + mf, m1 + mf + my, m0 + mf + my, body); Q(m0 + my, m1 + my, m1 + mf + my, m0 + mf + my, body); Q(m1, m1 + mf, m1 + mf + my, m1 + my, body);
                // tekerlekler: çamurluk boşluğu, lastik, jant, yere değen sırt
                foreach (float wf in new[] { -L + .74f, L - .8f })
                {
                    var o3 = V3(sd * (W + .002f), .33f, wf); var ex = new Vector3(fx, 0, fz) * -sd; var nn = new Vector3(rx, 0, rz) * sd; const float R = .32f;
                    g.Fan(o3, ex, Vector3.up, .385f, 10, nn, pTyre, -.35f, Mathf.PI + .7f);
                    g.Fan(o3 + nn * .006f - Vector3.up * .01f, ex, Vector3.up, R, 12, nn, pTyre);
                    g.Fan(o3 + nn * .012f - Vector3.up * .01f, ex, Vector3.up, .205f, 10, nn, pRim);
                    g.Fan(o3 + nn * .016f - Vector3.up * .01f, ex, Vector3.up, .06f, 6, nn, pBlack);
                    for (int k = 0; k < 4; k++)
                    {
                        float a0 = Mathf.PI * (1.12f + .19f * k), a1 = a0 + Mathf.PI * .19f; var c0 = o3 - Vector3.up * .01f;
                        Vector3 T(float an, float inn) => c0 + ex * (Mathf.Cos(an) * R) + Vector3.up * (Mathf.Sin(an) * R) - nn * inn;
                        g.QuadAuto(T(a0, 0), T(a0, .2f), T(a1, .2f), T(a1, 0), pTyre);
                    }
                }
            }
            // ---- farlar, stoplar, ızgara, tamponlar, plaka ----
            Vector2 F = new Vector2(fx, fz);
            foreach (int sd in new[] { -1, 1 })
            {
                Panel(g, V3(sd * (W - .33f), hd - .37f, L + .006f), F, .3f, .13f, Hx(0xd6dbe0, GLASS));
                Panel(g, V3(sd * (W - .23f), b0 - .3f, -L - .006f), -F, .22f, S.van ? .34f : .16f, Hx(0x8e1015, GLASS));
            }
            Panel(g, V3(0, hd - .41f, L + .006f), F, .7f, .15f, pBlack); Panel(g, V3(0, .42f, L + .008f), F, 1.25f, .13f, pBlack); Panel(g, V3(0, .42f, -L - .008f), -F, 1.3f, .1f, pBlack);
            string pl = $"{PLL[(int)(Hs(4) * PLL.Length)]}{PLL[(int)(Hs(5) * PLL.Length)]}{(int)(Hs(6) * 2) * 50 + 14 + (int)(Hs(7) * 11)} {PLL[(int)(Hs(8) * PLL.Length)]}{PLL[(int)(Hs(9) * PLL.Length)]}{PLL[(int)(Hs(10) * PLL.Length)]}";
            Panel(g, V3(0, .43f, L + .014f), F, .52f, .11f, pWhite); Txt(x, pl, V3(0, .43f, L + .02f), F, .47f, .07f, pTyre);
            Panel(g, V3(0, .6f, -L - .014f), -F, .52f, .11f, Hx(0xe2b81c, .8f)); Txt(x, pl, V3(0, .6f, -L - .02f), -F, .47f, .07f, pTyre);
            if (S.cab)
            {
                float a = Mathf.Atan2(-rz, rx); var p = V3(0, 0, .28f); g.OBox(p.x, p.z, .55f, .14f, a, yr, yr + .15f, Hx(0xf2a51d, NIGHTLIT));
                Txt(x, "TAXI", V3(0, yr + .075f, .355f), F, .45f, .09f, pTyre);
            }
            var hit = Col.OBB(cx, cz, W + .03f, L, Mathf.Atan2(-rz, rx), yr); hit.car = true; x.cols.Add(hit);
        }

        // =====================================================================
        //  aydınlatma direkleri
        // =====================================================================
        /// <summary>Lamba direği. Merkezde (yoğunluk > ,62) dökme demir direkli fener, başka yerde yola uzanan kollu LED armatür.
        /// Kol, en yakın araç yoluna bakar. Gece ışığı (DayNight havuzu) armatürün altından gelir.</summary>
        static void LampPost(Ctx x, Vector3 p, bool heritage)
        {
            var g = x.pr; Vector2 d = RoadDir(x, p.x, p.z); float hy;
            if (heritage)
            {
                hy = 4.35f;
                g.Tube(p.x, p.y, p.z, .24f, .16f, pBlack, 8); g.Tube(p.x, p.y + .16f, p.z, .17f, .75f, pBlack, 8, .72f);
                g.Tube(p.x, p.y + .91f, p.z, .14f, .07f, pGold, 8); g.Tube(p.x, p.y + .98f, p.z, .085f, 2.75f, pBlack, 8, .72f);
                g.Tube(p.x, p.y + 3.72f, p.z, .12f, .06f, pBlack, 8);
                float a = Mathf.Atan2(-d.y, d.x); g.OBox(p.x, p.z, .06f, .75f, a, p.y + 3.42f, p.y + 3.47f, pBlack);     // merdiven kolu
                // fener: ters kesik koni cam, siyah köşe çubuklu şapka
                x.bulb.Tube(p.x, p.y + 3.8f, p.z, .14f, .52f, cLamp, 6, 1.6f, false);
                for (int k = 0; k < 6; k++) { float q = k * Mathf.PI / 3; g.OBox(p.x + Mathf.Cos(q) * .195f, p.z + Mathf.Sin(q) * .195f, .025f, .025f, 0, p.y + 3.78f, p.y + 4.34f, pBlack); }
                g.Tube(p.x, p.y + 4.32f, p.z, .27f, .2f, pBlack, 6, .35f); g.Tube(p.x, p.y + 4.52f, p.z, .05f, .16f, pGold, 6, .3f);
                x.lamps?.Add(new Vector3(p.x, p.y + hy, p.z));
                return;
            }
            hy = 6.6f; const float ARM = 1.15f;
            g.Tube(p.x, p.y, p.z, .13f, 1.25f, pGalv, 8); g.Tube(p.x, p.y + 1.25f, p.z, .12f, .1f, pGalv, 8, .65f); g.Tube(p.x, p.y + 1.35f, p.z, .078f, hy - 1.3f, pGalv, 8, .72f);
            float an = Mathf.Atan2(-d.y, d.x), mx = p.x + d.x * ARM / 2, mz = p.z + d.y * ARM / 2, ex = p.x + d.x * (ARM + .15f), ez = p.z + d.y * (ARM + .15f);
            g.OBox(mx, mz, ARM, .06f, an, p.y + hy - .08f, p.y + hy - .02f, pGalv);
            g.OBox(ex, ez, .72f, .27f, an, p.y + hy - .06f, p.y + hy + .04f, pGalv); g.OBox(ex + d.x * .02f, ez + d.y * .02f, .4f, .16f, an, p.y + hy + .04f, p.y + hy + .09f, pGalv);
            x.bulb.OBox(ex, ez, .6f, .22f, an, p.y + hy - .1f, p.y + hy - .055f, cLamp);
            // servis kapağı ve direk numarası
            var n2 = new Vector2(d.x, d.y); Panel(g, new Vector3(p.x + d.x * .131f, p.y + .7f, p.z + d.y * .131f), n2, .11f, .42f, pSignBack);
            x.lamps?.Add(new Vector3(ex, p.y + hy, ez));
        }

        /// <summary>(px, pz) kaldırım noktasından en yakın araç yoluna birim yön (blok kenarları ve çapraz caddeler).</summary>
        static Vector2 RoadDir(Ctx x, float px, float pz)
        {
            float best = 1e9f; var r = new Vector2(1, 0); int i = x.i, j = x.j;
            void T(bool open, float d, float dx, float dz) { if (open && d > -RW && d < best) { best = d; r = new Vector2(dx, dz); } }
            T(!Net.VClosed(i, j), px - x.x0, -1, 0); T(!Net.VClosed(i + 1, j), x.x0 + x.w - px, 1, 0);
            T(!Net.HClosed(i, j), pz - x.z0, 0, -1); T(!Net.HClosed(i, j + 1), x.z0 + x.w - pz, 0, 1);
            foreach (var s in mkAve)
            {
                if (s.ped) continue; float d = Net.SegDist(px, pz, s) - RW; if (d >= best || d < 0) continue;
                float o = (px - s.ax) * s.nx + (pz - s.az) * s.nz; best = d; r = o > 0 ? new Vector2(-s.nx, -s.nz) : new Vector2(s.nx, s.nz);
            }
            return r;
        }

        // =====================================================================
        //  trafik ışığı, Belisha küresi, tabelalar
        // =====================================================================
        /// <summary>Trafik ışığı: siyah gövde, beyaz kenarlı arka levha, siperlikli üç göz; yaya kutusu ve düğme. s: ışığın u yönünde baktığı taraf.
        /// Yapay zekâ trafiği ışığa uymadığı için sarı yanar (yanıp sönen sarı = "dikkatli geç"); kırmızıda geçen araba görünmez.</summary>
        static void Signal(Ctx x, Fr F, float s, bool head)
        {
            var g = x.pr; F.Cyl(g, 0, 0, .25f, .09f, .12f, pBlack); F.Cyl(g, 0, 0, .37f, .057f, head ? 3.35f : 2.45f, pBlack);
            var n = F.N(true, s);
            if (head)
            {
                F.Box(g, -.13f, .13f, -.17f, .17f, 2.72f, 3.72f, pBlack);
                var c = F.P3(s * .135f, 0, 3.22f); Panel(g, Off(c, n, -.004f), n, .62f, 1.24f, pWhite); Panel(g, c, n, .56f, 1.18f, pBlack); Panel(g, Off(c, n, -.012f), -n, .62f, 1.24f, pBlack);
                int[] col = { 0x3a0d0d, 0xffa412, 0x0b2f1c };
                for (int k = 0; k < 3; k++)
                {
                    var o = F.P3(s * .15f, 0, 3.53f - .31f * k); Disc(g, Off(o, n, -.004f), n, .125f, pIronD, 12); Disc(g, o, n, .105f, Hx(col[k], k == 1 ? LIT : GLASS), 12);
                    F.Box(g, s * .14f, s * .3f, -.115f, .115f, 3.53f - .31f * k + .11f, 3.53f - .31f * k + .125f, pBlack);
                }
            }
            // yaya kutusu: geçide dik (yola) bakar
            F.Box(g, -.12f, .12f, -.2f, -.07f, 2.2f, 2.66f, pBlack); var pn = F.N(false, -1);
            Disc(g, F.P3(0, -.205f, 2.54f), pn, .075f, Hx(0x4a1212, GLASS), 10); Disc(g, F.P3(0, -.205f, 2.34f), pn, .075f, Hx(0x12402a, GLASS), 10);
            F.Box(g, -.07f, .07f, -.13f, -.05f, 1.2f, 1.42f, Hx(0xd8a81e, .7f)); Disc(g, F.P3(0, -.135f, 1.27f), pn, .025f, pSteel, 8);
            x.cols.Add(F.Hit(-.12f, .12f, -.12f, .12f, 3.4f));
        }

        /// <summary>Yaya geçidi direği (Belisha): siyah-beyaz bantlı direk, ışıyan sarı küre.</summary>
        static void Belisha(Ctx x, Fr F)
        {
            var g = x.pr; F.Cyl(g, 0, 0, .25f, .085f, .1f, pBlack);
            for (int k = 0; k < 6; k++) F.Cyl(g, 0, 0, .35f + k * .38f, .045f, .38f, k % 2 == 0 ? pBlack : pWhite, 6);
            var p = F.P(0, 0); g.Tube(p.x, 2.62f, p.y, .1f, .09f, pAmber, 8, 1.6f); g.Tube(p.x, 2.71f, p.y, .16f, .13f, pAmber, 8); g.Tube(p.x, 2.84f, p.y, .16f, .09f, pAmber, 8, .5f);
            x.cols.Add(F.Hit(-.1f, .1f, -.1f, .1f, 2.9f));
        }

        enum RS_ { Limit20, Parking, NoWait, Bus, Crossing, NoEntry }
        /// <summary>Direkli yol levhası; u yönünde s tarafına bakar (yaklaşan sürücüye). Levha altı 2,1 m.</summary>
        static void RoadSign(Ctx x, Fr F, float s, RS_ k)
        {
            var g = x.pd; F.Cyl(g, 0, 0, .25f, .035f, 2.75f, pGalv, 6); var n = F.N(true, s); var o = F.P3(s * .045f, 0, 2.62f); Vector3 Z(float d) => Off(o, n, d);
            var red = Hx(0xc01522, .8f); var ink = Hx(0x141414);
            switch (k)
            {
                case RS_.Limit20: Disc(g, o, n, .3f, red, 16); Disc(g, Z(.003f), n, .235f, pWhite, 16); Txt(x, "20", Z(.008f), n, .34f, .19f, ink); break;
                case RS_.NoEntry: Disc(g, o, n, .3f, red, 16); Panel(g, Z(.003f), n, .44f, .1f, pWhite); break;
                case RS_.NoWait:
                    {
                        Disc(g, o, n, .24f, red, 16); Disc(g, Z(.003f), n, .185f, pBlue, 16); var r = new Vector3(n.y, 0, -n.x); Vector3 a = Z(.006f), e = (r + Vector3.up).normalized, f = (Vector3.up - r).normalized;
                        g.Quad(a - e * .19f - f * .022f, a + e * .19f - f * .022f, a + e * .19f + f * .022f, a - e * .19f + f * .022f, new Vector3(n.x, 0, n.y), 0, 0, red); break;
                    }
                case RS_.Parking:
                    Panel(g, o, n, .46f, .66f, pWhite); Panel(g, Z(.003f) + Vector3.up * .11f, n, .4f, .38f, pBlue); Txt(x, "P", Z(.008f) + Vector3.up * .11f, n, .3f, .24f, Color.white);
                    Txt(x, "Mon - Sat", Z(.008f) - Vector3.up * .15f, n, .38f, .05f, ink); Txt(x, "8.30 am - 6.30 pm", Z(.008f) - Vector3.up * .25f, n, .4f, .045f, ink); break;
                case RS_.Bus:
                    Panel(g, o, n, .56f, .7f, pWhite); Panel(g, Z(.003f), n, .53f, .67f, pBlue); Txt(x, "BUS", Z(.008f) + Vector3.up * .14f, n, .42f, .15f, Color.white); Txt(x, "LANE", Z(.008f) - Vector3.up * .1f, n, .42f, .13f, Color.white); break;
                default:
                    Disc(g, o, n, .36f, red, 3, Mathf.PI / 2); Disc(g, Z(.003f), n, .25f, pWhite, 3, Mathf.PI / 2); Panel(g, Z(.006f) - Vector3.up * .03f, n, .035f, .13f, ink); Disc(g, Z(.006f) + Vector3.up * .06f, n, .025f, ink, 8); break;
            }
            // levha arkası: aynı biçim, gri
            int sides = k == RS_.Crossing ? 3 : 16;
            if (k == RS_.Parking || k == RS_.Bus) Panel(g, Z(-.006f), -n, k == RS_.Bus ? .56f : .46f, k == RS_.Bus ? .7f : .66f, pSignBack);
            else Disc(g, Z(-.006f), -n, k == RS_.Crossing ? .36f : k == RS_.NoWait ? .24f : .3f, pSignBack, sides, sides == 3 ? Mathf.PI / 2 : 0);
            x.cols.Add(F.Hit(-.06f, .06f, -.06f, .06f, 2.9f));
        }

        static readonly string[] STN_A = { "Holland", "Carlisle", "Ashby", "Wellesley", "Marlow", "Harcourt", "Tavistock", "Linden", "Penrose", "Bramley", "Cavendish", "Egerton", "Foley", "Granby", "Hatton", "Ivor", "Kemble", "Lambourne",
            "Maddox", "Norfolk", "Orchard", "Portland", "Quill", "Radnor", "Selwyn", "Thayer", "Upton", "Vere", "Wigmore", "Yarrow", "Aldwyn", "Belmont", "Chandos", "Dunraven", "Elm", "Fairfax" };
        static readonly string[] STN_B = { "STREET", "ROAD", "STREET", "PLACE", "ROAD", "STREET", "LANE", "GARDENS" };
        /// <summary>Izgara yolunun adı: yol numarası ve 5 blokluk dilimden türer (aynı sokağın iki ucunda aynı ad yazar).</summary>
        public static string StreetName(bool alongX, int road, int seg)
        {
            int sl = Mathf.FloorToInt(seg / 5f); float a = Geo.TH(road * 3 + (alongX ? 0 : 7000), sl * 5, 811), b = Geo.TH(road * 3 + (alongX ? 0 : 7000), sl * 5, 812);
            return STN_A[(int)(a * STN_A.Length)].ToUpperInvariant() + " " + STN_B[(int)(b * STN_B.Length)];
        }
        static string Postcode(float px, float pz) => (pz < 0 ? "N" : "S") + (px < 0 ? "W" : "E") + (1 + (int)(Hypot(px, pz) / 220));

        /// <summary>İki ayaklı alçak sokak adı levhası (yola bakar).</summary>
        static void NamePlate(Ctx x, Fr F, string name)
        {
            var g = x.pd; float w = Mathf.Clamp(name.Length * .085f + .25f, .9f, 1.7f);
            foreach (float u in new[] { -w / 2 + .12f, w / 2 - .12f }) F.Box(g, u - .025f, u + .025f, .02f, .07f, .25f, .95f, pBlack);
            F.Box(g, -w / 2, w / 2, -.015f, .02f, .66f, .97f, pWhite); var n = F.N(false, -1); var c = F.P3(0, -.02f, .815f);
            Panel(g, F.P3(0, .022f, .815f), F.N(false, 1), w, .31f, pSignBack);
            Txt(x, name, c + Vector3.up * .035f, n, w - .12f, .115f, Hx(0x111111)); Txt(x, Postcode(F.ox, F.oz), c - Vector3.up * .1f, n, .4f, .055f, Hx(0xb51226));
            x.cols.Add(F.Hit(-w / 2, w / 2, -.03f, .08f, .97f));
        }

        // =====================================================================
        //  reklam panosu, vitrin, tabela
        // =====================================================================
        static readonly (int bg, int fg, int ac, string a, string b)[] ADS = {
            (0x14324f, 0xf4efe2, 0xe0a030, "SEE THE CITY", "Open-top tours daily"), (0xd8482f, 0xfff4e0, 0x2b1a16, "FRESH ROAST", "Harbour Coffee Co."), (0xe7dfcf, 0x222a2c, 0x3f7d6a, "GROW WILD", "Botanic Garden this spring"),
            (0x1d1d22, 0xf0f0f0, 0xb23bd6, "NIGHT MOVES", "Live at the Alma Hall"), (0x2b6f8f, 0xffffff, 0xf2d04a, "SUMMER SALE", "Up to 50% off"), (0xf0c419, 0x1a1a1a, 0xc4352b, "EAT LOCAL", "Borough street food"),
            (0x51324a, 0xf6e7ee, 0xe58fa8, "THE LAST TRAIN", "A new thriller"), (0x2e4a34, 0xf1f4e4, 0xa8c256, "CYCLE MORE", "Hire from 1.65 pounds") };

        /// <summary>Sokak reklam panosu (6-sheet): 1,3 × 2,55 m, içten aydınlık, iki yüzü ayrı afiş. Yayalara bakar (kaldırıma dik).</summary>
        static void AdPanel(Ctx x, Fr F, int seed)
        {
            var g = x.pr; const float W = 1.02f; F.Box(g, -.1f, .1f, -W / 2, W / 2, .25f, .42f, pBlack); F.Box(g, -.09f, .09f, -W / 2, W / 2, .42f, 2.7f, pBlack);
            foreach (int s in new[] { -1, 1 })
            {
                var A = ADS[(int)(Geo.TH(F.ox, F.oz, 640 + seed + s) * ADS.Length)]; var n = F.N(true, s); var o = F.P3(s * .095f, 0, 1.6f); var r = new Vector3(n.y, 0, -n.x); Vector3 Z(float d, float u, float y) => Off(o, n, d) + r * u + Vector3.up * y;
                Panel(g, o, n, W - .12f, 2.08f, Hx(A.bg, NIGHTLIT));
                g.Fan(Z(.003f, .06f, .22f), r, Vector3.up, .36f, 20, new Vector3(n.x, 0, n.y), Hx(A.ac, NIGHTLIT)); g.Fan(Z(.005f, -.14f, .06f), r, Vector3.up, .2f, 16, new Vector3(n.x, 0, n.y), Hx(A.fg, NIGHTLIT));
                Panel(g, Z(.004f, 0, -.78f), n, W - .12f, .5f, Hx(A.ac, NIGHTLIT)); Txt(x, A.a, Z(.008f, 0, .84f), n, W - .24f, .14f, Hx(A.fg)); Txt(x, A.b, Z(.008f, 0, -.4f), n, W - .24f, .06f, Hx(A.fg));
            }
            x.cols.Add(F.Hit(-.12f, .12f, -W / 2, W / 2, 2.7f));
        }

        static readonly string[] SHOPN = { "Corner Café", "Lamb & Daughters", "Marlow Books", "The Bread Room", "Alma Dry Cleaners", "Quick Print", "Kaya Barbers", "Penrose Pharmacy", "Golden Wok", "Bramley Hardware", "Little Florist", "Noor Grocers",
            "Vintage Row", "City Phones & Repair", "Orchard Fruit & Veg", "The Crown Tavern", "Ivor's Fish & Chips", "Thread & Needle", "Tavistock Opticians", "Rosa's Deli", "Record Store", "Harbour Coffee Co.", "Pizza Al Forno", "Bright Nails",
            "Selwyn Estates", "The Cycle Shed", "Paper & Ink", "Spice Garden", "Union Bank", "Mini Market" };
        static readonly int[] SHOPC = { 0x1f3a33, 0x23304a, 0x5b1f2a, 0x1d1e20, 0x7a4a22, 0x2f5a4a, 0x8a2a24, 0xd9d2c0, 0x36506b, 0x4a3a5a, 0xb8892f, 0x3b3f42 };

        /// <summary>Zemin kat dükkân önü: duvara yapışık (F.o duvarın sol alt ucu, v ekseni binaya doğru; dükkân yola −v yönünde ,3 m çıkar).
        /// Mermer süpürgelik, vitrin camı, girintili kapı, yan pilastrlar, adı yazılı alınlık, bazen tente ve dik tabela.</summary>
        static void ShopFront(Ctx x, Fr F, float w, int seed)
        {
            float Hs(int k) => Geo.TH(F.ox, F.oz, 500 + seed * 13 + k);
            var g = x.pr; int ci = (int)(Hs(0) * SHOPC.Length); var c = Hx(SHOPC[ci], .75f); bool light = ci == 7; var ink = light ? Hx(0x23231f) : Hx(0xf3ead2); string name = SHOPN[(int)(Hs(1) * SHOPN.Length)];
            float kind = Hs(6); if (kind > .56f && w > 3) { if (ShopModern(x, F, w, c, ink, name, kind, Hs(7), Hs(8))) return; }
            const float D = -.24f; float y0 = .25f, yt = 3.5f, dw = 1f, du = Hs(2) < .5f ? .4f : w - .4f - dw;
            F.Bar(g, 0, .24f, D - .04f, 0, y0, yt, c); F.Bar(g, w - .24f, w, D - .04f, 0, y0, yt, c);                         // pilastrlar
            float a = .24f, b = w - .24f;
            void Glass(float u0, float u1)
            {
                if (u1 - u0 < .3f) return;
                F.Front(g, u0, u1, D, y0, .72f, Mul2(c, .8f)); F.Top(g, u0, u1, D, D + .07f, .72f, c); F.Front(g, u0, u1, D + .07f, .72f, 2.82f, Hx(0x20262b, SHOPGL));
                int nb = Mathf.Max(1, Mathf.RoundToInt((u1 - u0) / 1.5f));
                for (int k = 0; k <= nb; k++) { float u = Mathf.Lerp(u0, u1, (float)k / nb); F.Bar(g, u - .03f, u + .03f, D, D + .08f, .72f, 2.82f, c); }
                F.Front(g, u0, u1, D + .01f, 2.3f, 2.36f, c);
            }
            Glass(a, du - .05f); Glass(du + dw + .05f, b);
            // kapı
            F.Front(g, du, du + dw, D + .16f, y0, 2.82f, Hx(0x20262b, SHOPGL)); foreach (float q in new[] { du - .05f, du + dw - .02f }) F.Bar(g, q, q + .07f, D, D + .18f, y0, 2.82f, c);
            F.Front(g, du, du + dw, D + .15f, y0, .55f, c); F.Bar(g, du + dw - .16f, du + dw - .13f, D + .09f, D + .16f, 1f, 1.5f, pChrome); F.Front(g, du, du + dw, D + .15f, 2.32f, 2.4f, c);
            // alınlık ve saçak
            F.Bar(g, 0, w, D - .06f, 0, 2.82f, 3.4f, c); F.Box(g, -.02f, w + .02f, D - .16f, 0, 3.4f, 3.5f, Mul2(c, .85f));
            Txt(x, name, F.P3(w / 2, D - .068f, 3.11f), F.N(false, -1), w - .7f, .26f, ink);
            if (Hs(3) < .32f && w > 3.5f)
            {   // tente: çizgili eğik bez, 1,1 m; kaldırım yürüyüş çizgisi (1,5 m) üstünde 2,3 m'den yüksek
                int nb = Mathf.Max(4, Mathf.RoundToInt((w - .4f) / .45f)); var c2 = Hx(0xe9e2d0); float st = (w - .4f) / nb; const float OUT = -1.25f;
                for (int k = 0; k < nb; k++)
                {
                    float u0 = .2f + k * st, u1 = u0 + st; var cc = k % 2 == 0 ? Hx(SHOPC[ci]) : c2; Vector3 p0 = F.P3(u0, OUT, 2.42f), p1 = F.P3(u1, OUT, 2.42f), p2 = F.P3(u1, D - .06f, 2.86f), p3 = F.P3(u0, D - .06f, 2.86f);
                    bool up = Vector3.Cross(p1 - p0, p2 - p0).y > 0;
                    if (up) { g.QuadAuto(p0, p1, p2, p3, cc); g.QuadAuto(p3, p2, p1, p0, Mul2(cc, .6f)); } else { g.QuadAuto(p3, p2, p1, p0, cc); g.QuadAuto(p0, p1, p2, p3, Mul2(cc, .6f)); }
                    Panel(g, F.P3((u0 + u1) / 2, OUT, 2.33f), F.N(false, -1), st, .18f, cc);
                }
            }
            else if (Hs(4) < .5f)
            {   // dik (bayrak) tabela
                F.Box(g, .1f, .13f, D - .8f, D, 3.02f, 3.06f, pBlack); F.Box(g, .08f, .15f, D - .78f, D - .2f, 2.52f, 3f, c);
                string sh = name.StartsWith("The ") ? name.Substring(4) : name; int sp = sh.IndexOf(' '); if (sp > 0) sh = sh.Substring(0, sp);
                foreach (int s in new[] { -1, 1 }) Txt(x, sh, F.P3(.115f + s * .042f, D - .49f, 2.76f), F.N(true, s), .5f, .13f, ink);
            }
        }
        /// <summary>Geleneksel ahşap vitrin dışındaki dükkânlar: çağdaş boydan cam, karolu birahane/fırın cephesi, kepengi inik dükkân.</summary>
        static bool ShopModern(Ctx x, Fr F, float w, Color c, Color ink, string name, float kind, float r1, float r2)
        {
            var g = x.pr; const float y0 = .25f; var N = F.N(false, -1); var gl = Hx(0x20262b, SHOPGL);
            if (kind < .78f)
            {   // çağdaş: ince koyu doğrama, girintili kapı, kutu harfli ışıklı tabela
                var fr = Hx(r1 < .6f ? 0x24272a : 0xd8d6d0, .6f); float dw = 1.7f, du = r2 < .5f ? w - dw - .3f : w / 2 - dw / 2; var pn = r1 < .35f ? c : r1 < .7f ? Hx(0x2a2d30, .7f) : Hx(0xe2ded4, .8f);
                F.Bar(g, 0, .18f, -.12f, 0, y0, 3.75f, fr); F.Bar(g, w - .18f, w, -.12f, 0, y0, 3.75f, fr); F.Front(g, .18f, du, -.06f, y0 + .12f, 2.95f, gl); F.Front(g, du + dw, w - .18f, -.06f, y0 + .12f, 2.95f, gl); F.Front(g, du, du + dw, -.02f, y0, 2.95f, gl);
                F.Bar(g, .18f, du, -.1f, 0, y0, y0 + .14f, fr); F.Bar(g, du + dw, w - .18f, -.1f, 0, y0, y0 + .14f, fr); foreach (float u in new[] { du, du + dw / 2, du + dw }) F.Bar(g, u - .035f, u + .035f, -.1f, 0, y0, 2.95f, fr); for (float u = du - 1.7f; u > .6f; u -= 1.7f) F.Bar(g, u - .02f, u + .02f, -.09f, 0, y0, 2.95f, fr);
                F.Bar(g, du + dw / 2 - .1f, du + dw / 2 - .07f, -.16f, -.04f, 1f, 1.7f, pChrome); F.Box(g, .02f, w - .02f, -.2f, 0, 2.95f, 3.75f, pn); bool dark = pn.grayscale < .5f;
                float tw = Mathf.Min(w - .8f, name.Length * .24f); Txt(x, name, F.P3(r2 < .5f ? .4f + tw / 2 : w / 2, -.208f, 3.36f), N, tw, .3f, dark ? Hx(0xf6f2e6) : Hx(0x202326));
                // camda afiş ve indirim şeridi
                if (r1 > .3f && du > 1.4f) { F.Front(g, .4f, 1.0f, -.068f, 1.2f, 2.05f, Hx(r2 < .4f ? 0xd9b43a : r2 < .7f ? 0xc8473d : 0x5b86a8)); F.Front(g, .46f, .94f, -.072f, 1.7f, 1.95f, Hx(0xf0ece0)); }
                return true;
            }
            if (kind < .9f)
            {   // karolu cephe: renkli sır karo ayaklar, küçük bölmeli camlar, tabela lambaları, asılı pano
                var tile = Hx(r1 < .35f ? 0x1f4a3c : r1 < .6f ? 0x5c1f24 : r1 < .8f ? 0x1f3350 : 0x6e5a2a, .45f); var tr = Hx(0xcdb06a, GLOSS); int nb = Mathf.Max(2, JsRound_(w / 1.9f)); float st = w / nb; int kd = (int)(r2 * nb);
                F.Front(g, 0, w, -.1f, y0, 3.6f, tile);
                for (int k = 0; k < nb; k++)
                {
                    float a = k * st + .28f, b = (k + 1) * st - .28f; if (k == kd) { F.Front(g, a, b, -.106f, y0, 2.8f, Hx(0x2b1c14, .7f)); F.Front(g, a + .14f, b - .14f, -.112f, 1.3f, 2.6f, gl); F.Bar(g, b - .2f, b - .16f, -.2f, -.1f, 1.05f, 1.35f, pGold); }
                    else { F.Front(g, a, b, -.106f, 1.1f, 2.8f, gl); foreach (float y in new[] { 1.1f, 2.2f, 2.8f }) F.Bar(g, a, b, -.16f, -.1f, y - .04f, y + .04f, Hx(0x2b1c14, .7f)); for (int q = 0; q <= 2; q++) { float u = Mathf.Lerp(a, b, q / 2f); F.Bar(g, u - .03f, u + .03f, -.15f, -.1f, 1.1f, 2.8f, Hx(0x2b1c14, .7f)); } F.Front(g, a + .1f, b - .1f, -.108f, .5f, .95f, Mul2(tile, 1.35f)); }
                    F.Bar(g, k * st - .02f, k * st + .14f, -.2f, -.1f, y0, 3f, Mul2(tile, .8f));
                }
                F.Bar(g, w - .14f, w, -.2f, -.1f, y0, 3f, Mul2(tile, .8f)); F.Box(g, 0, w, -.26f, 0, 3f, 3.55f, Mul2(tile, .7f)); F.Box(g, -.02f, w + .02f, -.34f, 0, 3.55f, 3.66f, tr); Txt(x, name, F.P3(w / 2, -.268f, 3.28f), N, w - .9f, .28f, Hx(0xe7cf8e));
                for (int k = 0; k < nb; k++) { float u = (k + .5f) * st; F.Box(g, u - .015f, u + .015f, -.62f, -.3f, 3.78f, 3.81f, pBlack); F.Box(g, u - .07f, u + .07f, -.7f, -.56f, 3.7f, 3.8f, Hx(0xffe2a8, NIGHTLIT)); }
                F.Box(g, w - .36f, w - .3f, -1.1f, 0, 4.72f, 4.77f, pBlack); F.Box(g, w - .37f, w - .29f, -1.05f, -.35f, 3.85f, 4.7f, Mul2(tile, .9f)); return true;
            }
            // kepenk inik: oluklu çelik, üstünde soluk tabela
            var sh = Hx(r1 < .5f ? 0x8c9094 : 0x5f6d70, .75f); F.Bar(g, 0, .2f, -.2f, 0, y0, 3.5f, Mul2(c, .8f)); F.Bar(g, w - .2f, w, -.2f, 0, y0, 3.5f, Mul2(c, .8f)); int ns = 14; for (int k = 0; k < ns; k++) { float a = y0 + 2.6f * k / ns, b = y0 + 2.6f * (k + 1) / ns; F.Front(g, .2f, w - .2f, k % 2 == 0 ? -.06f : -.09f, a, b, Mul2(sh, k % 2 == 0 ? .82f : 1)); }
            F.Box(g, .15f, w - .15f, -.3f, 0, 2.85f, 3.05f, Mul2(sh, .7f)); F.Box(g, 0, w, -.24f, 0, 3.05f, 3.55f, Mul2(c, .85f)); Txt(x, name, F.P3(w / 2, -.248f, 3.3f), N, w - .8f, .24f, Color.Lerp(ink, c, .35f)); return true;
        }
        static int JsRound_(float v) => Mathf.FloorToInt(v + .5f);
        static Color Mul2(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        /// <summary>Duvar boyunca (F.o sol uç, u boyunca len) dükkânları dizer; dar parça tek dükkân.</summary>
        static void ShopRow(Ctx x, Fr F, float len)
        {
            if (Geo.Cuts != null) for (float u = 0; u <= len; u += 2) { var p = F.P(u, -.2f); if (Geo.CutPt(p.x, p.y, 1.2f)) return; }
            x.shopAt.Add(F.P(len / 2, 0));   // cephe zemin katı boş bırakılır (ChunkManager.Arch.cs)
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 6.5f)); float w = len / n; for (int k = 0; k < n; k++) ShopFront(x, F.At(k * w + .08f, 0), w - .16f, k);
        }
        /// <summary>Blok kenarı çarşı mı: yoğun semtte çoğu kenar, orta yoğunlukta yarısı, seyrek yerde tek tük mahalle dükkânı.</summary>
        static bool ShopSide(Ctx x, int side, float d) => ShopSide(x.i, x.j, side, d);
        public static bool ShopSide(int i, int j, int side, float d) => Geo.TH(i * 64 + side * 9, j * 64, 471) < (d > .62f ? .75f : d > .42f ? .55f : .12f);

        // =====================================================================
        //  küçük eşya
        // =====================================================================
        static void Bin(Ctx x, Fr F, bool bags)
        {
            var g = x.pd; F.Cyl(g, 0, 0, .25f, .25f, .06f, pBlack, 10); F.Cyl(g, 0, 0, .31f, .27f, .78f, pBlack, 10); F.Cyl(g, 0, 0, .86f, .28f, .05f, pGold, 10);
            for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2 + .4f; F.Cyl(g, Mathf.Cos(a) * .24f, Mathf.Sin(a) * .24f, 1.09f, .02f, .2f, pBlack, 4); }
            F.Cyl(g, 0, 0, 1.09f, .23f, .02f, pIronD, 10); F.Cyl(g, 0, 0, 1.28f, .29f, .05f, pBlack, 10); F.Cyl(g, 0, 0, 1.33f, .29f, .1f, pBlack, 10, .4f);
            Txt(x, "LITTER", F.P3(0, -.285f, .68f), F.N(false, -1), .3f, .055f, pGold);
            x.cols.Add(F.Hit(-.29f, .29f, -.29f, .29f, 1.4f));
            if (bags) Bags(x, F.At(.62f, .02f), 2);
        }
        /// <summary>Çöp torbaları: büzülmüş, yere yayılmış.</summary>
        static void Bags(Ctx x, Fr F, int n)
        {
            var g = x.pd;
            for (int k = 0; k < n; k++)
            {
                float h1 = Geo.TH(F.ox + k, F.oz, 660), u = k * .44f, v = (h1 - .5f) * .2f; var c = h1 < .6f ? Hx(0x1b1c1f, .55f) : Hx(0x5a3f7a, .6f);
                F.Cyl(g, u, v, .25f, .2f, .14f, c, 7, 1.18f); F.Cyl(g, u, v, .39f, .236f, .16f, c, 7, .62f); F.Cyl(g, u, v, .55f, .146f, .07f, c, 7, .3f); F.Cyl(g, u, v, .61f, .05f, .07f, c, 5, 1.5f);
            }
            x.cols.Add(F.Hit(-.22f, (n - 1) * .44f + .22f, -.25f, .25f, .6f));
        }
        static void Bench2(Ctx x, Fr F)
        {
            var g = x.pd;   // F.o: bankın ortası; yola bakar
            foreach (float u in new[] { -.82f, 0, .82f })
            {
                F.Box(g, u - .03f, u + .03f, -.25f, -.19f, .25f, .7f, pBlack); F.Box(g, u - .03f, u + .03f, .15f, .21f, .25f, 1.16f, pBlack);
                F.Box(g, u - .03f, u + .03f, -.25f, .2f, .64f, .69f, pBlack); if (u != 0) F.Box(g, u - .035f, u + .035f, -.25f, .2f, .9f, .94f, pBlack);
            }
            for (int k = 0; k < 4; k++) F.Box(g, -.95f, .95f, -.25f + k * .11f, -.16f + k * .11f, .69f, .725f, pWood);
            for (int k = 0; k < 3; k++) F.Box(g, -.95f, .95f, .12f, .15f, .8f + k * .13f, .9f + k * .13f, pWood);
            x.cols.Add(F.Hit(-.95f, .95f, -.27f, .22f, 1.18f));
        }
        static void BikeRack(Ctx x, Fr F)
        {
            var g = x.pd;
            for (int q = -1; q <= 1; q++)
            {
                F.Cyl(g, q, -.33f, .25f, .025f, .78f, pSteel, 6); F.Cyl(g, q, .33f, .25f, .025f, .78f, pSteel, 6); F.Box(g, q - .025f, q + .025f, -.35f, .35f, 1.02f, 1.07f, pSteel);
                if (Geo.TH(F.ox + q, F.oz, 671) < .5f) Bike(g, F.At(q + .09f, 0), Geo.TH(F.ox + q, F.oz, 672));
            }
            x.cols.Add(F.Hit(-1.1f, 1.15f, -.5f, .5f, 1.1f));
        }
        /// <summary>Demire bağlı bisiklet: v ekseni boyunca ~1,6 m (kaldırım yürüyüş çizgisine taşmaz: ±,5 m'ye sıkışık çizilir).</summary>
        static void Bike(Geo g, Fr F, float h)
        {
            var c = Hx(h < .3f ? 0x7a1f22 : h < .6f ? 0x1f2f4a : 0x2c2f31, GLOSS); var n = F.N(true, 1); var ev = new Vector3(F.vx, 0, F.vz);
            foreach (int s in new[] { -1, 1 })
            {
                var o = F.P3(0, s * .32f, .5f);
                for (int k = 0; k < 10; k++)
                {   // lastik halkası, iki yüzlü
                    float a0 = k * Mathf.PI / 5, a1 = a0 + Mathf.PI / 5; Vector3 Pt(float a, float r) => o + ev * (Mathf.Cos(a) * r) + Vector3.up * (Mathf.Sin(a) * r);
                    var nn = new Vector3(n.x, 0, n.y); g.QuadAuto(Pt(a0, .2f), Pt(a0, .24f), Pt(a1, .24f), Pt(a1, .2f), pTyre); g.QuadAuto(Pt(a1, .2f), Pt(a1, .24f), Pt(a0, .24f), Pt(a0, .2f), pTyre);
                }
            }
            F.Box(g, -.015f, .015f, -.32f, .3f, .48f, .52f, c); F.Box(g, -.015f, .015f, -.16f, .24f, .9f, .94f, c); F.Box(g, -.015f, .015f, -.18f, -.14f, .5f, 1.06f, c); F.Box(g, -.015f, .015f, .24f, .28f, .5f, 1.12f, c);
            F.Box(g, -.05f, .05f, -.26f, -.05f, 1.05f, 1.1f, pBlack); F.Box(g, -.22f, .22f, .25f, .28f, 1.1f, 1.13f, pBlack);
        }
        static void Cabinet(Ctx x, Fr F, float h)
        {   // telekom / elektrik dolabı: iki kapaklı, üstü çıkıntılı; bazen çıkartmalı
            var g = x.pr; float w = h < .5f ? .8f : 1.25f; F.Box(g, -w / 2 - .04f, w / 2 + .04f, -.2f, .22f, .25f, .33f, pConc); F.Box(g, -w / 2, w / 2, -.17f, .19f, .33f, 1.45f, pGreen); F.Box(g, -w / 2 - .03f, w / 2 + .03f, -.2f, .22f, 1.45f, 1.5f, pGreen);
            var n = F.N(false, -1); Panel(g, F.P3(0, -.174f, .88f), n, .015f, 1.04f, pIronD); foreach (int s in new[] { -1, 1 }) { Panel(g, F.P3(s * .07f, -.176f, .95f), n, .03f, .14f, pSteel); Panel(g, F.P3(s * w * .28f, -.175f, .5f), n, w * .3f, .1f, pIronD); }
            if (h > .3f) Panel(g, F.P3(-w * .22f, -.177f, 1.12f), n, .16f, .11f, Hx(h > .6f ? 0xd8cf5a : 0xd7d7d2)); if (h > .7f) Panel(g, F.P3(w * .2f, -.177f, 1.2f), n, .12f, .16f, Hx(0xb8483a));
            x.cols.Add(F.Hit(-w / 2, w / 2, -.2f, .22f, 1.5f));
        }
        static void WheelieBin(Ctx x, Fr F, int col)
        {
            var g = x.pd; var c = Hx(col, .7f); F.Box(g, -.25f, .25f, -.27f, .27f, .32f, 1.2f, c); F.Box(g, -.28f, .28f, -.31f, .33f, 1.2f, 1.27f, Mul2(c, .85f)); F.Box(g, -.24f, .24f, .3f, .36f, 1.12f, 1.16f, Mul2(c, .8f));
            foreach (int s in new[] { -1, 1 }) F.Box(g, s * .27f - .03f, s * .27f + .03f, .14f, .36f, .25f, .46f, pTyre);
            Panel(g, F.P3(0, -.275f, .8f), F.N(false, -1), .16f, .12f, pWhite); x.cols.Add(F.Hit(-.28f, .28f, -.31f, .36f, 1.27f));
        }
        static void PayMachine(Ctx x, Fr F)
        {
            var g = x.pd; F.Box(g, -.15f, .15f, -.12f, .12f, .25f, 1.72f, Hx(0x2e3b46, .6f)); F.Box(g, -.17f, .17f, -.15f, .14f, 1.72f, 1.78f, pBlack); var n = F.N(false, 1);
            Panel(g, F.P3(0, .122f, 1.5f), n, .2f, .12f, Hx(0x9fb59a, NIGHTLIT)); Panel(g, F.P3(0, .122f, 1.25f), n, .22f, .2f, pSteel); F.Cyl(g, 0, 0, 1.78f, .03f, .55f, pGalv, 6); Disc(g, F.P3(.035f, 0, 2.25f), F.N(true, 1), .17f, pBlue, 14); Disc(g, F.P3(-.035f, 0, 2.25f), F.N(true, -1), .17f, pBlue, 14);
            foreach (int s in new[] { -1, 1 }) Txt(x, "P", F.P3(s * .042f, 0, 2.25f), F.N(true, s), .2f, .19f, Color.white);
            x.cols.Add(F.Hit(-.17f, .17f, -.15f, .14f, 1.8f));
        }
        static void ABoard(Ctx x, Fr F, int seed)
        {   // kaldırım karatahtası (A levha)
            var g = x.pd; string[] T = { "FRESH COFFEE", "LUNCH 7.95", "SALE TODAY", "HOT PIES", "WALK-INS OK", "2 FOR 1" };
            foreach (int s in new[] { -1, 1 })
            {
                var n = F.N(true, s); Vector3 a = F.P3(s * .24f, -.3f, .27f), b = F.P3(s * .24f, .3f, .27f), c = F.P3(s * .03f, .3f, 1.25f), d = F.P3(s * .03f, -.3f, 1.25f);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), new Vector3(n.x, 0, n.y)) < 0) (a, b, c, d) = (b, a, d, c);
                g.QuadAuto(a, b, c, d, Hx(0x1c211f)); F.Box(g, s * .03f - .02f, s * .03f + .02f, -.32f, .32f, 1.23f, 1.28f, pWood); F.Box(g, s * .24f - .02f, s * .24f + .02f, -.32f, .32f, .25f, .3f, pWood);
                Txt(x, T[(int)(Geo.TH(F.ox, F.oz, 690 + seed) * T.Length)], F.P3(s * .165f, 0, .85f), n, .5f, .085f, Hx(0xefe9d8));
            }
            x.cols.Add(F.Hit(-.26f, .26f, -.32f, .32f, 1.27f));
        }
        static void Planter(Ctx x, Fr F)
        {
            var g = x.pd; F.Box(g, -.6f, .6f, -.28f, .28f, .25f, .8f, Hx(0x4a4d4c, .8f)); F.Box(g, -.55f, .55f, -.23f, .23f, .8f, .81f, pSoil);
            for (int k = 0; k < 4; k++) { float h = Geo.TH(F.ox + k, F.oz, 695); var p = F.P(-.42f + k * .28f, (h - .5f) * .1f); x.pd.Tube(p.x, .8f, p.y, .12f, .2f, Hx(0x3f6a35), 6, 1.7f); x.pd.Tube(p.x, 1f, p.y, .2f, .16f + h * .14f, h < .5f ? Hx(0x4d7d3c) : Hx(0x5b8a45), 6, .3f); }
            x.cols.Add(F.Hit(-.6f, .6f, -.28f, .28f, 1.1f));
        }
        static void PostBox(Ctx x, Fr F)
        {
            var g = x.pd; F.Cyl(g, 0, 0, .25f, .29f, .14f, pBlack, 14); F.Cyl(g, 0, 0, .39f, .26f, 1.16f, pRed, 14); F.Cyl(g, 0, 0, 1.55f, .3f, .08f, pRed, 14); F.Cyl(g, 0, 0, 1.63f, .3f, .12f, pRed, 14, .45f);
            var n = F.N(false, -1); Panel(g, F.P3(0, -.272f, 1.38f), n, .24f, .045f, pIronD); Panel(g, F.P3(0, -.271f, 1.08f), n, .17f, .22f, pWhite); Panel(g, F.P3(0, -.268f, .78f), n, .24f, .5f, Mul2(pRed, .88f)); Txt(x, "POST", F.P3(0, -.278f, 1.47f), n, .2f, .05f, pGold);
            x.cols.Add(F.Hit(-.3f, .3f, -.3f, .3f, 1.75f));
        }
        static void Bollards(Ctx x, Fr F)
        {
            foreach (float u in new[] { -.9f, .9f })
            {
                F.Cyl(x.pd, u, 0, .25f, .11f, .1f, pBlack, 8); F.Cyl(x.pd, u, 0, .35f, .075f, .66f, pBlack, 8, .85f); F.Cyl(x.pd, u, 0, .86f, .085f, .05f, pWhite, 8); F.Cyl(x.pd, u, 0, 1.01f, .095f, .05f, pBlack, 8); F.Cyl(x.pd, u, 0, 1.06f, .085f, .08f, pBlack, 8, .35f);
                x.cols.Add(F.Hit(u - .11f, u + .11f, -.11f, .11f, 1.15f));
            }
        }
    }
}
