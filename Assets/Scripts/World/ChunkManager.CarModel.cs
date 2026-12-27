using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: araç modelleri. Park etmiş arabalar (durağan, bloğun "esya" mesh'inde, çarpışması var, Cars.all'da değil) ve trafikteki /
    /// oyuncunun arabaları (Car.Make → CarParts) aynı gövde üreticisini kullanır; ikincisinde boya, ayrıntı, far ve stop ayrı mesh'tir
    /// (boya rengi değişebilir, farlar gece parlar, tekerlekler döner). Firma adları uydurmadır.
    /// </summary>
    public partial class ChunkManager
    {
        // L yarı boy; g0/g1 cam altı arka/ön, r0/r1 tavan arka/ön (ileri +); box: arkada kasa
        public struct CarShape { public float L, W, H, belt, hood, g0, g1, r0, r1; public bool van, cab, box, sport; }
        public const int HATCH = 0, SEDAN = 1, SUV = 2, VAN = 3, CAB = 4, ESTATE = 5, CITY = 6, TRUCK = 7, COUPE = 8, SUPER = 9, MPV = 10;
        public static readonly CarShape[] CARS = {
            new CarShape { L = 1.98f, W = .87f, H = 1.47f, belt = .93f, hood = .86f, g0 = -1.86f, g1 = 1.05f, r0 = -1.5f, r1 = .3f },
            new CarShape { L = 2.28f, W = .9f, H = 1.44f, belt = .92f, hood = .85f, g0 = -1.6f, g1 = 1.12f, r0 = -.85f, r1 = .3f },
            new CarShape { L = 2.2f, W = .93f, H = 1.68f, belt = 1.06f, hood = 1f, g0 = -2.05f, g1 = 1.15f, r0 = -1.75f, r1 = .4f },
            new CarShape { L = 2.45f, W = .95f, H = 2.1f, belt = 1.12f, hood = 1.05f, g0 = -2.4f, g1 = 1.65f, r0 = -2.36f, r1 = .95f, van = true },
            new CarShape { L = 2.27f, W = .9f, H = 1.82f, belt = 1.05f, hood = .97f, g0 = -2.02f, g1 = 1f, r0 = -1.8f, r1 = .42f, cab = true },
            new CarShape { L = 2.32f, W = .9f, H = 1.47f, belt = .92f, hood = .85f, g0 = -2.2f, g1 = 1.12f, r0 = -1.92f, r1 = .32f },      // station
            new CarShape { L = 1.76f, W = .81f, H = 1.5f, belt = .93f, hood = .88f, g0 = -1.68f, g1 = 1.02f, r0 = -1.42f, r1 = .34f },     // şehir arabası
            new CarShape { L = 2.95f, W = 1.02f, H = 2.12f, belt = 1.2f, hood = 1.1f, g0 = .55f, g1 = 2.25f, r0 = .6f, r1 = 1.62f, van = true, box = true },
            new CarShape { L = 2.2f, W = .92f, H = 1.3f, belt = .87f, hood = .8f, g0 = -1.75f, g1 = 1f, r0 = -.75f, r1 = .12f, sport = true },
            new CarShape { L = 2.3f, W = .98f, H = 1.16f, belt = .8f, hood = .7f, g0 = -1.55f, g1 = 1.35f, r0 = -.55f, r1 = .3f, sport = true },
            new CarShape { L = 2.18f, W = .9f, H = 1.62f, belt = 1f, hood = .94f, g0 = -2.05f, g1 = 1.3f, r0 = -1.75f, r1 = .5f } };
        static readonly int[] CARCOL = { 0xd9dadb, 0x17191c, 0x8f959b, 0x4e545b, 0xc9cdd0, 0x1f2f4a, 0x26282b, 0x7a1f22, 0x5d6b78, 0xe6e4df, 0x31483c, 0x9a8f7c };
        /// <summary>Test sayacı: çizilen park etmiş araba.</summary>
        public static int CarN;
        const string PLL = "ABCDEFGHJKLMNOPRSTUVWXY";
        static readonly (string a, string b, int bg, int fg)[] FIRM = {
            ("Marlow & Sons", "Plumbing · Heating", 0xe9e8e4, 0x1f3f6b), ("Noor Fresh", "Fruit & Veg Wholesale", 0xe9e8e4, 0x2f6a3a), ("Alma Laundry", "Linen Service", 0x24405a, 0xf0ece0), ("Quill Electrical", "24 hr call out", 0xe9e8e4, 0xb03a2a),
            ("The Bread Room", "Baked every morning", 0x3a2a20, 0xe9d9b0), ("Bramley Removals", "House · Office · Storage", 0xd9b43a, 0x1d1d1f), ("Penrose Glass", "Windows & Doors", 0xe9e8e4, 0x2a6a7a), ("City Parcel", "Same day delivery", 0x4a2f5a, 0xf0ece0) };

        /// <summary>Sokakta görülen araç türü; semt yoğunluğu arttıkça taksi ve minibüs çoğalır.</summary>
        static int PickShape(float t, float dn) { float work = dn > .5f ? .24f : .14f; if (t < work) return t < work * .55f ? VAN : t < work * .72f ? TRUCK : CAB; t = (t - work) / (1 - work); return t < .27f ? HATCH : t < .4f ? CITY : t < .55f ? SEDAN : t < .67f ? ESTATE : t < .88f ? SUV : t < .96f ? MPV : COUPE; }

        /// <summary>(cx, cz) merkezli, (fx, fz) yönüne bakan park etmiş araba. Boy 3,5–5,9 m, tekerlek yarıçapı ,32 (oyundaki arabalarla aynı ölçek).</summary>
        static void ParkedCar(Ctx x, float cx, float cz, float fx, float fz, int seed, int shape = -1)
        {
            CarN++; float Hs(int k) => Geo.TH(cx, cz, 700 + seed * 17 + k); int si = shape >= 0 ? shape : PickShape(Hs(0), District(x.i, x.j)); if (si == TRUCK && shape < 0) si = VAN;   // kamyon cebe sığmaz: yalnız sahnede
            var S = CARS[si]; int firm = S.van && Hs(1) < .75f ? (int)(Hs(12) * FIRM.Length) : -1;
            // ortak model: tür + firma + plaka çeşidi; renk, cila ve toz örnek başına (_Tint)
            var body = S.cab ? Hx(0x111214) : firm >= 0 ? Color.white : S.van ? Hx(0xdcdcda) : Hx(CARCOL[(int)(Hs(1) * CARCOL.Length)]); float dust = .9f + .12f * Hs(2); var F = new Fr(cx, cz, fz, -fx, fx, fz);
            Share(x, "araba" + si + "/" + firm, firm >= 0 ? 0 : (int)(Hs(13) * 4), F, (c, G) => { c.hasLo = true; CarGeo(firm >= 0 ? c.pr : c.pt, c.pr, null, null, c.tx, G.ox, G.oz, 0, 1, S, firm >= 0 ? Hx(FIRM[firm].bg, PAINT) : Hx(0xffffff, PAINT), firm, k => Geo.TH(G.ox + si * 9, firm, 700 + k), true, c.lo); }, 0, 1,
                new Vector4(body.r * dust, body.g * dust, body.b * dust, .22f * Hs(3)));
            var hit = Col.OBB(cx, cz, S.W + .03f, S.L, Mathf.Atan2(fx, fz), S.box ? 3 : S.H); hit.car = true; x.cols.Add(hit);
        }

        /// <summary>Araç gövdesi. gp boyalı yüzeyler, g ayrıntılar (CityProp), hl/tl far ve stop (null: g'ye sönük cam), wheels: tekerlekleri de çiz.</summary>
        static void CarGeo(Geo gp, Geo g, Geo hl, Geo tl, Geo tx, float cx, float cz, float fx, float fz, CarShape S, Color body, int firm, System.Func<int, float> Hs, bool wheels, bool lo = false)
        {
            float rx = fz, rz = -fx;   // sağ
            Vector3 V3(float r, float y, float f) => new Vector3(cx + rx * r + fx * f, y, cz + rz * r + fz * f);
            void Qg(Geo o, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
            {   // dörtgeni gövde merkezinden dışarı bakacak şekilde çevir
                var n = Vector3.Cross(b - a, c - a); var mid = (a + b + c + d) / 4 - V3(0, .7f, 0);
                if (Vector3.Dot(n, mid) < 0) o.QuadAuto(a, d, c, b, col); else o.QuadAuto(a, b, c, d, col);
            }
            void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) => Qg(g, a, b, c, d, col);
            // ---- alt gövde: istasyonlar (ileri, alt, üst, yarı genişlik); yan yüz marşpiyelde ve omuzda içeri döner ----
            float L = S.L, W = S.W, b0 = S.belt, hd = S.hood, nose = S.sport ? .1f : 0;
            float[] sf = { -L, -L + .12f, S.g0 + .05f, S.g1 - .05f, L - .42f, L - .14f, L }, sb = { .36f, .24f, .2f, .2f, .2f, .26f, .36f },
                st = { b0 - .2f, b0 - .02f, b0, hd + .03f, hd - .07f - nose * .5f, hd - .17f - nose, hd - .32f - nose }, sw = { W - .1f, W - .02f, W, W, W - .015f, W - .08f, W - .2f };
            for (int k = 0; k < 6; k++)
            {
                const float IN = .05f; float ha = st[k] - .1f, hb = st[k + 1] - .1f;
                Qg(gp, V3(-sw[k] + IN, st[k], sf[k]), V3(sw[k] - IN, st[k], sf[k]), V3(sw[k + 1] - IN, st[k + 1], sf[k + 1]), V3(-sw[k + 1] + IN, st[k + 1], sf[k + 1]), body);
                foreach (int sd in new[] { -1, 1 })
                {
                    Qg(gp, V3(sd * (sw[k] - IN), st[k], sf[k]), V3(sd * (sw[k + 1] - IN), st[k + 1], sf[k + 1]), V3(sd * sw[k + 1], hb, sf[k + 1]), V3(sd * sw[k], ha, sf[k]), body);
                    Qg(gp, V3(sd * sw[k], .42f, sf[k]), V3(sd * sw[k + 1], .42f, sf[k + 1]), V3(sd * sw[k + 1], hb, sf[k + 1]), V3(sd * sw[k], ha, sf[k]), body);
                    Qg(gp, V3(sd * (sw[k] - .03f), sb[k], sf[k]), V3(sd * (sw[k + 1] - .03f), sb[k + 1], sf[k + 1]), V3(sd * sw[k + 1], .42f, sf[k + 1]), V3(sd * sw[k], .42f, sf[k]), body);
                }
            }
            Qg(gp, V3(-sw[0], sb[0], -L), V3(sw[0], sb[0], -L), V3(sw[0] - .05f, st[0], -L), V3(-sw[0] + .05f, st[0], -L), body);
            Qg(gp, V3(-sw[6], sb[6], L), V3(sw[6], sb[6], L), V3(sw[6], st[6], L), V3(-sw[6], st[6], L), body);
            // ---- kabin: önce boyalı yüzler, üstüne içeri çekilmiş camlar (direkler kendiliğinden kalır) ----
            float gw = W - .05f, rw = S.van ? W - .12f : W - .2f, yb = b0 - .01f, yr = S.H;
            Vector3 A0 = V3(-gw, yb, S.g0), A1 = V3(gw, yb, S.g0), B0 = V3(-gw, yb, S.g1), B1 = V3(gw, yb, S.g1),
                C0 = V3(-rw, yr - .03f, S.r0), C1 = V3(rw, yr - .03f, S.r0), D0 = V3(-rw, yr - .03f, S.r1), D1 = V3(rw, yr - .03f, S.r1);
            void Win(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u0, float u1, float w0, float w1, Color col)   // a-b alt, d-c üst kenar
            {
                Vector3 Bi(float u, float w) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), w);
                var n = Vector3.Cross(b - a, d - a).normalized; if (Vector3.Dot(n, (a + b + c + d) / 4 - V3(0, .7f, 0)) < 0) n = -n;
                Q(Bi(u0, w0) + n * .008f, Bi(u1, w0) + n * .008f, Bi(u1, w1) + n * .008f, Bi(u0, w1) + n * .008f, col);
            }
            Qg(gp, A0, A1, C1, C0, body); Qg(gp, B0, B1, D1, D0, body); Qg(gp, A0, B0, D0, C0, body); Qg(gp, A1, B1, D1, C1, body);
            {   // bombeli tavan
                float ri = rw - .16f; Vector3 c0 = V3(-ri, yr, S.r0 + .1f), c1 = V3(ri, yr, S.r0 + .1f), d0 = V3(-ri, yr, S.r1 - .1f), d1 = V3(ri, yr, S.r1 - .1f);
                Qg(gp, c0, c1, d1, d0, body); Qg(gp, C0, C1, c1, c0, body); Qg(gp, D0, D1, d1, d0, body); Qg(gp, C0, D0, d0, c0, body); Qg(gp, C1, D1, d1, c1, body);
            }
            Win(B0, B1, D1, D0, .05f, .95f, .06f, .93f, pGlass); if (!S.van) Win(A0, A1, C1, C0, .07f, .93f, .14f, .9f, pGlass);
            foreach (int sd in new[] { -1, 1 })
            {
                Vector3 a = sd < 0 ? A0 : A1, b = sd < 0 ? B0 : B1, c = sd < 0 ? D0 : D1, d = sd < 0 ? C0 : C1; float o = sd * (W + .004f);
                if (S.box) Win(a, b, c, d, .3f, .92f, .1f, .82f, pGlass); else if (S.van) Win(a, b, c, d, .66f, .95f, .1f, .8f, pGlass);
                else if (S.sport) Win(a, b, c, d, .3f, .94f, .1f, .86f, pGlass);
                else if (S.L > 2.3f || S.g0 < -2f) { Win(a, b, c, d, .07f, .27f, .1f, .88f, pGlass); Win(a, b, c, d, .31f, .59f, .08f, .88f, pGlass); Win(a, b, c, d, .62f, .94f, .08f, .88f, pGlass); }
                else { Win(a, b, c, d, .1f, .49f, .08f, .88f, pGlass); Win(a, b, c, d, .53f, .94f, .08f, .88f, pGlass); }
                if (!lo) {   // eşik, kapı derzleri ve kolları
                Q(V3(o, .2f, -L + .95f), V3(o, .2f, L - 1f), V3(o, .3f, L - 1f), V3(o, .3f, -L + .95f), pBlack);
                foreach (float df in S.box ? new[] { .75f, 1.85f } : S.van ? new[] { .55f, 1.45f } : S.sport ? new[] { -.6f, .75f } : new[] { -.75f, .16f, 1f }) Q(V3(o, .32f, df), V3(o, .32f, df + .015f), V3(o, b0 - .1f, df + .015f), V3(o, b0 - .1f, df), pBlack);
                foreach (float df in S.van || S.sport ? new[] { S.box ? .85f : S.sport ? -.5f : .65f } : new[] { -.66f, .25f }) Q(V3(o + sd * .012f, b0 - .2f, df), V3(o + sd * .012f, b0 - .2f, df + .15f), V3(o + sd * .012f, b0 - .17f, df + .15f), V3(o + sd * .012f, b0 - .17f, df), Mul2(body, .55f));
                // ayna
                Vector3 m0 = V3(sd * (W - .08f), b0 + .02f, S.g1 - .42f), m1 = V3(sd * (W + .17f), b0 + .02f, S.g1 - .42f), my = Vector3.up * (S.van ? .26f : .13f), mf = new Vector3(fx, 0, fz) * .1f;
                g.QuadAuto(sd < 0 ? m0 : m1, sd < 0 ? m1 : m0, (sd < 0 ? m1 : m0) + my, (sd < 0 ? m0 : m1) + my, pGlass); var mc = S.van ? pBlack : body;
                Q(m0 + mf, m1 + mf, m1 + mf + my, m0 + mf + my, mc); Q(m0 + my, m1 + my, m1 + mf + my, m0 + mf + my, mc); Q(m1, m1 + mf, m1 + mf + my, m1 + my, mc); }
                foreach (float wf in Axles(S))
                {
                    var o3 = V3(sd * (W + .002f), .33f, wf); var ex = new Vector3(fx, 0, fz) * -sd; var nn = new Vector3(rx, 0, rz) * sd; const float R = .32f;
                    g.Fan(o3, ex, Vector3.up, .385f, lo ? 6 : 12, nn, pTyre, -.35f, Mathf.PI + .7f); if (!wheels) continue; if (lo) { g.Fan(o3 + nn * .006f - Vector3.up * .01f, ex, Vector3.up, R, 8, nn, pTyre); g.Fan(o3 + nn * .012f - Vector3.up * .01f, ex, Vector3.up, .2f, 7, nn, Hx(0x5a5d60, .7f)); continue; }
                    g.Fan(o3 + nn * .006f - Vector3.up * .01f, ex, Vector3.up, R, 12, nn, pTyre); Rim(g, o3 + nn * .012f - Vector3.up * .01f, ex, nn);
                    for (int k = 0; k < 4; k++)
                    {
                        float a0 = Mathf.PI * (1.12f + .19f * k), a1 = a0 + Mathf.PI * .19f; var c0 = o3 - Vector3.up * .01f;
                        Vector3 T(float an, float inn) => c0 + ex * (Mathf.Cos(an) * R) + Vector3.up * (Mathf.Sin(an) * R) - nn * inn;
                        g.QuadAuto(T(a0, 0), T(a0, .2f), T(a1, .2f), T(a1, 0), pTyre);
                    }
                }
            }
            // ---- farlar, stoplar, ızgara, tamponlar, plaka ----
            Vector2 F = new Vector2(fx, fz); float ly = hd - .37f - nose;
            foreach (int sd in new[] { -1, 1 })
            {
                // far: burnun köşesine sarılan mercek
                Vector3 h0 = V3(sd * (W - .52f), ly - .07f, L + .006f), h1 = V3(sd * (W - .21f), ly - .06f, L + .006f), h2 = V3(sd * (W - .07f), ly - .02f, L - .13f), up = Vector3.up * .14f; var hc = Hx(0xd6dbe0, GLASS);
                Qg(hl ?? g, h0, h1, h1 + up, h0 + up, hl != null ? Color.white : hc); Qg(hl ?? g, h1, h2, h2 + up, h1 + up, hl != null ? Color.white : hc);
                float th = S.van ? .36f : .15f, ty = b0 - .3f; Panel(tl ?? g, V3(sd * (W - .23f), ty, -L - .006f), -F, .24f, th, tl != null ? Color.white : Hx(0x8e1015, GLASS)); Panel(g, V3(sd * (W - .23f), ty - th * .33f, -L - .009f), -F, .2f, th * .2f, Hx(0xd9d6cf, GLASS));
            }
            Panel(g, V3(0, hd - .42f - nose, L + .006f), F, W * .95f, .12f, pBlack); Panel(g, V3(0, .42f, L + .008f), F, W * 1.4f, .14f, pBlack); Panel(g, V3(0, .42f, -L - .008f), -F, W * 1.45f, .1f, pBlack);
            string pl = $"{PLL[(int)(Hs(4) * PLL.Length)]}{PLL[(int)(Hs(5) * PLL.Length)]}{(int)(Hs(6) * 2) * 50 + 14 + (int)(Hs(7) * 11)} {PLL[(int)(Hs(8) * PLL.Length)]}{PLL[(int)(Hs(9) * PLL.Length)]}{PLL[(int)(Hs(10) * PLL.Length)]}";
            void Tx(string s, Vector3 o, Vector2 n, float w, float h, Color c) => SignAtlas.Text(tx, s, o, n.x, n.y, w, h, c);
            Panel(g, V3(0, .43f, L + .014f), F, .52f, .11f, pWhite); Tx(pl, V3(0, .43f, L + .02f), F, .47f, .07f, pTyre);
            Panel(g, V3(0, .6f, -L - .014f), -F, .52f, .11f, Hx(0xe2b81c, .8f)); Tx(pl, V3(0, .6f, -L - .02f), -F, .47f, .07f, pTyre);
            float an2 = Mathf.Atan2(-rz, rx); Vector2 rt = new Vector2(rx, rz);
            if (S.cab) { var p = V3(0, 0, .28f); g.OBox(p.x, p.z, .55f, .14f, an2, yr, yr + .15f, Hx(0xf2a51d, NIGHTLIT)); Tx("TAXI", V3(0, yr + .075f, .355f), F, .45f, .09f, pTyre); }
            if (S.sport && S.H < 1.2f) { var p = V3(0, 0, -L + .12f); g.OBox(p.x, p.z, W * 1.7f, .22f, an2, b0 + .17f, b0 + .2f, pBlack); foreach (int s in new[] { -1, 1 }) { var q = V3(s * .55f, 0, -L + .14f); g.OBox(q.x, q.z, .04f, .1f, an2, b0 - .06f, b0 + .17f, pBlack); } }
            if (S.box)
            {   // kasa: kabinin arkasında, alüminyum köşebentli; arkada kepenk
                var bc = firm >= 0 ? body : Hx(0xdedcd6, .6f); var p = V3(0, 0, (-L + .5f) / 2 - .05f); float bl = L + .5f; g.OBox(p.x, p.z, 2.1f, bl, an2, .78f, 3.05f, bc); g.OBox(p.x, p.z, 2.14f, bl + .04f, an2, .74f, .86f, pGalv); g.OBox(p.x, p.z, 2.14f, bl + .04f, an2, 2.99f, 3.08f, pGalv);
                float bk = (-L + .5f) / 2 - .05f - bl / 2; for (int k = 0; k < 9; k++) Panel(g, V3(0, .98f + k * .225f, bk - .03f), -F, 1.9f, .2f, Met(Mul2(pGalv, k % 2 == 0 ? .95f : 1.1f), Geo.GALV, k % 2 == 0 ? .95f : 1.1f));
                if (firm >= 0) foreach (int s in new[] { -1, 1 }) { Tx(FIRM[firm].a, V3(s * 1.075f, 2.2f, p.x * 0 + (-L + .5f) / 2 - .05f), rt * s, bl - .7f, .34f, Hx(FIRM[firm].fg)); Tx(FIRM[firm].b, V3(s * 1.075f, 1.7f, (-L + .5f) / 2 - .05f), rt * s, bl - 1f, .15f, Hx(FIRM[firm].fg)); }
            }
            else if (S.van && firm >= 0) foreach (int s in new[] { -1, 1 }) { Tx(FIRM[firm].a, V3(s * (W - .045f), 1.6f, -.95f), rt * s, 2f, .19f, Hx(FIRM[firm].fg)); Tx(FIRM[firm].b, V3(s * (W + .012f), .92f, -.8f), rt * s, 1.8f, .085f, Hx(FIRM[firm].fg)); }
            if (S.van && !S.box) Panel(g, V3(0, 1.2f, -L - .012f), -F, .015f, 1.5f, pBlack);
        }
        public static float[] Axles(CarShape S) => S.box ? new[] { -S.L + 1.15f, S.L - .85f } : new[] { -S.L + .74f, S.L - .8f };
        /// <summary>Beş kollu jant.</summary>
        static void Rim(Geo g, Vector3 o, Vector3 ex, Vector3 nn)
        {
            g.Fan(o, ex, Vector3.up, .215f, 14, nn, Hx(0x2a2c2e, .7f));
            for (int k = 0; k < 5; k++) { float a = k * 1.2566f + .3f; Vector3 d = ex * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a), t = Vector3.Cross(nn, d) * .034f, p = o + nn * .004f; g.Quad(p + d * .03f - t, p + d * .205f - t * .8f, p + d * .205f + t * .8f, p + d * .03f + t, nn, 0, 0, pRim); }
            g.Fan(o + nn * .007f, ex, Vector3.up, .055f, 8, nn, pRim);
        }

        // ---------- hareketli araçlar ----------
        public class CarParts { public Mesh paint, detail, head, tail, text; public CarShape S; public int firm; }
        static readonly Dictionary<(int, int), CarParts> parts = new Dictionary<(int, int), CarParts>(); static Mesh wheelMesh;
        /// <summary>Şeklin hazır mesh'leri; v: plaka ve firma çeşidi. Yerel eksende ileri +z (şehir).</summary>
        public static CarParts Parts(int shape, int v)
        {
            if (parts.TryGetValue((shape, v), out var r)) return r;
            Geo p = new Geo(), d = new Geo(), h = new Geo(), t = new Geo(), x = new Geo(); var S = CARS[shape]; int firm = S.van ? (v * 3 + shape) % FIRM.Length : -1;
            CarGeo(p, d, h, t, x, 0, 0, 0, 1, S, S.box && firm >= 0 ? Hx(FIRM[firm].bg, PAINT) : Color.white, firm, k => Geo.TH(shape * 31, v * 17, 700 + k), false);
            return parts[(shape, v)] = new CarParts { paint = p.ToMesh(), detail = d.ToMesh(), head = h.ToMesh(), tail = t.ToMesh(), text = x.ToMesh(), S = S, firm = firm };
        }
        public static Color FirmPaint(int firm) => firm >= 0 ? Hx(FIRM[firm].bg) : Hx(0xdcdcda);
        public static int StreetShape(float dn) => PickShape(Random.value, dn);
        /// <summary>Tekerlek: yarıçap ,32, ekseni x; iki yüzü jantlı.</summary>
        public static Mesh WheelMesh()
        {
            if (wheelMesh) return wheelMesh; var g = new Geo(); const float R = .32f, H = .1f; const int N = 16;
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2 / N, b = a + Mathf.PI * 2 / N; Vector3 P(float an, float x) => new Vector3(x, Mathf.Sin(an) * R, Mathf.Cos(an) * R); var n = new Vector3(0, Mathf.Sin((a + b) / 2), Mathf.Cos((a + b) / 2));
                Vector3 p0 = P(a, -H), p1 = P(a, H), p2 = P(b, H), p3 = P(b, -H); if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0) g.Quad(p0, p1, p2, p3, n, 0, 0, pTyre); else g.Quad(p0, p3, p2, p1, n, 0, 0, pTyre);
            }
            foreach (int s in new[] { -1, 1 }) { var n = Vector3.right * s; var ex = Vector3.back * s; g.Fan(n * H, ex, Vector3.up, R, N, n, pTyre); Rim(g, n * (H + .004f), ex, n); }
            return wheelMesh = g.ToMesh();
        }

        // ---------- iki katlı otobüs ----------
        public static (Mesh paint, Mesh detail, Mesh glass, Mesh text) BusMesh()
        {
            Geo p = new Geo(), d = new Geo(), gl = new Geo(), tx = new Geo(); var red = Color.white; const float W = 1.25f, Z = 5.4f;
            // gövde: köşeleri yuvarlatılmış kesit, önde ve arkada içeri dönen istasyonlar (z, yarı en, üst)
            var S = new[] { new Vector3(-Z, 1.13f, 4.2f), new Vector3(-Z + .22f, W, 4.38f), new Vector3(Z - .55f, W, 4.38f), new Vector3(Z - .16f, 1.2f, 4.32f), new Vector3(Z, 1.02f, 4.05f) };
            Vector3[] Sec(Vector3 s) => new[] { new Vector3(-s.y, .34f, s.x), new Vector3(-s.y, s.z - .32f, s.x), new Vector3(-s.y + .1f, s.z - .1f, s.x), new Vector3(-s.y + .34f, s.z, s.x), new Vector3(s.y - .34f, s.z, s.x), new Vector3(s.y - .1f, s.z - .1f, s.x), new Vector3(s.y, s.z - .32f, s.x), new Vector3(s.y, .34f, s.x) };
            void Q(Geo g, Vector3 a, Vector3 b, Vector3 c, Vector3 e, Color col) { var n = Vector3.Cross(b - a, c - a); var m = (a + b + c + e) / 4 - new Vector3(0, 2.3f, 0); m.z *= .25f; if (Mathf.Abs(a.z) > 5 && Mathf.Abs(b.z) > 5 && Mathf.Abs(c.z) > 5 && Mathf.Abs(e.z) > 5) m.z *= 8; if (Vector3.Dot(n, m) < 0) g.QuadAuto(a, e, c, b, col); else g.QuadAuto(a, b, c, e, col); }
            for (int k = 0; k + 1 < S.Length; k++) { var a = Sec(S[k]); var b = Sec(S[k + 1]); for (int q = 0; q < 7; q++) Q(p, a[q], a[q + 1], b[q + 1], b[q], red); }
            foreach (int e in new[] { 0, S.Length - 1 }) { var a = Sec(S[e]); for (int q = 0; q < 3; q++) Q(p, a[q], a[q + 1], a[6 - q], a[7 - q], red); }
            d.Box(-1.18f, .24f, -Z + .1f, 1.18f, .4f, Z - .1f, pBlack);
            foreach (int sd in new[] { -1, 1 })
            {
                var n = new Vector2(sd, 0); void Pn(Geo g, float z0, float z1, float y0, float y1, float o, Color c) => Panel(g, new Vector3(sd * (W + o), (y0 + y1) / 2, (z0 + z1) / 2), n, z1 - z0, y1 - y0, c);
                // camlar: siyah bant üstünde bölmeler
                Pn(d, -4.95f, sd > 0 ? 3.3f : 4.55f, 1.28f, 2.3f, .004f, Hx(0x141618, .4f)); Pn(d, -5.05f, 4.75f, 2.95f, 3.88f, .004f, Hx(0x141618, .4f));
                for (float z = -4.85f; z < (sd > 0 ? 3.1f : 4.3f); z += 1.32f) { if (sd > 0 && z + 1.24f > -.4f && z < 1) { continue; } Pn(gl, z, Mathf.Min(z + 1.24f, sd > 0 ? 3.25f : 4.5f), 1.34f, 2.24f, .009f, white); }
                for (float z = -4.95f; z < 4.4f; z += 1.32f) Pn(gl, z, Mathf.Min(z + 1.24f, 4.7f), 3.01f, 3.82f, .009f, white);
                // katlar arası reklam: iki afiş
                var A = ADS[sd > 0 ? 1 : 6]; Pn(d, -3.9f, 1.9f, 2.4f, 2.88f, .012f, Hx(A.bg)); Txt2(tx, A.a, new Vector3(sd * (W + .018f), 2.66f, -.9f), n, 3.4f, .27f, Hx(A.fg)); Pn(d, -3.9f, -3.55f, 2.4f, 2.88f, .015f, Hx(A.ac)); Pn(d, 1.55f, 1.9f, 2.4f, 2.88f, .015f, Hx(A.ac)); Txt2(tx, A.b, new Vector3(sd * (W + .018f), 2.46f, -.9f), n, 3f, .09f, Hx(A.fg));
                foreach (float wz in new[] { 3.6f, -3.3f }) d.Fan(new Vector3(sd * (W + .006f), .5f, wz), new Vector3(0, 0, -sd), Vector3.up, .56f, 14, new Vector3(sd, 0, 0), pTyre, -.25f, Mathf.PI + .5f);
                Pn(d, -2.6f, 2.95f, .4f, .46f, .006f, pBlack); foreach (float z in new[] { -4.4f, -1.6f, 2.1f }) Pn(d, z, z + .015f, .46f, 1.26f, .005f, pBlack);
                foreach (float z in new[] { -4.9f, -1.7f, 1.6f }) Pn(d, z, z + .12f, 1.1f, 1.16f, .01f, Hx(0xd98a1e, GLASS));
                // ayna kolu
                d.Box(sd * 1.12f - .03f, 2.5f, Z - .1f, sd * 1.12f + .03f, 2.56f, Z + .32f, pBlack); d.Box(sd * 1.2f - .11f, 2.05f, Z + .24f, sd * 1.2f + .11f, 2.52f, Z + .34f, pBlack);
            }
            // kapılar (+x yanı): kanatlı cam, sarı tutamak
            foreach (var (z0, z1) in new[] { (3.4f, 4.6f), (-.3f, .9f) })
            {
                Panel(d, new Vector3(W + .012f, 1.4f, (z0 + z1) / 2), Vector2.right, z1 - z0, 2.02f, Hx(0x141618, .4f)); float m = (z0 + z1) / 2; foreach (var (a, b) in new[] { (z0 + .06f, m - .03f), (m + .03f, z1 - .06f) }) Panel(gl, new Vector3(W + .02f, 1.42f, (a + b) / 2), Vector2.right, b - a, 1.8f, white);
                foreach (float z in new[] { m - .09f, m + .06f }) d.Box(W + .03f, .8f, z, W + .055f, 1.9f, z + .03f, Hx(0xe0b400, .5f));
            }
            // ön ve arka
            var F = Vector2.up; Panel(d, new Vector3(0, 1.86f, Z + .004f), F, 1.96f, 1.24f, Hx(0x141618, .4f)); Panel(gl, new Vector3(0, 1.84f, Z + .01f), F, 1.86f, 1.12f, white); Panel(d, new Vector3(0, 3.38f, Z + .004f), F, 1.96f, .98f, Hx(0x141618, .4f)); foreach (float u in new[] { -.47f, .47f }) Panel(gl, new Vector3(u, 3.38f, Z + .01f), F, .9f, .88f, white);
            Panel(d, new Vector3(0, .62f, Z + .006f), F, 1.9f, .2f, pBlack); Panel(d, new Vector3(0, .62f, Z + .014f), F, .52f, .11f, pWhite); Txt2(tx, "LX64 BHV", new Vector3(0, .62f, Z + .02f), F, .47f, .07f, pTyre); foreach (float u in new[] { -.25f, .3f }) d.Box(u - .02f, 1.3f, Z + .02f, u + .4f, 1.32f, Z + .035f, pBlack);
            Panel(d, new Vector3(0, 1.0f, -Z - .004f), -F, 1.5f, .9f, Hx(0x5a0d16, .6f)); for (int k = 0; k < 6; k++) Panel(d, new Vector3(0, .72f + k * .12f, -Z - .01f), -F, 1.3f, .05f, pBlack); Panel(gl, new Vector3(0, 3.4f, -Z - .008f), -F, 1.7f, .75f, white); Panel(d, new Vector3(0, .5f, -Z - .012f), -F, .52f, .11f, Hx(0xe2b81c, .8f)); Txt2(tx, "LX64 BHV", new Vector3(0, .5f, -Z - .018f), -F, .47f, .07f, pTyre);
            return (p.ToMesh(), d.ToMesh(), gl.ToMesh(), tx.ToMesh());
        }
        static void Txt2(Geo tx, string s, Vector3 o, Vector2 n, float w, float h, Color c) => SignAtlas.Text(tx, s, o, n.x, n.y, w, h, c);
    }
}
