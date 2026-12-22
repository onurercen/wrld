using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel stadyumlar (2026-12-21): içine girilebilir, ayrıntılı tribünler. sehir.html'deki stadium() (kase: Emirates,
    /// London Stadium, Tottenham, Wembley) ve rectStad() (Stamford Bridge, Craven Cottage, Loftus Road, The Den, Selhurst Park,
    /// Brentford) gövdeleri bake'te atlanır (Tools/unity_patches.js); burada aynı ölçülerle kurulur. Tabelalar, armalar, Wembley
    /// kemeri, horoz vb. süslemeler pişmiş olarak kalır. The Valley ve Brisbane Road (ChunkManager.Stadiums.cs) da RectStad'ı kullanır.
    ///
    /// Tribün: sahadan arkaya 0,8 m derin, 0,5 m yükselen sıralar (koltuk şeridi, merdiven koridorları), sahaya bakan LED pano,
    /// yüksek tribünlerde öne taşan üst kat (alt yüzü, cephe bandı), loca camları, kafes kirişli çatı ve altında projektör şeridi
    /// (gece yanar). Her tribünün ortasından (ya da Offset'ten) saha seviyesine inen tünel girişi; ağzında araç geçirmeyen bariyer.
    /// Yürünebilirlik: StadiumFloor (PlayerController) sıraları basamaklı zemin olarak verir; 0,8 m'den yüksek basamak duvardır.
    /// </summary>
    public partial class ChunkManager
    {
        const float TUN_W = 2.4f, TUN_H = 2.9f, PITCH_Y = .41f;
        static readonly Color cConc = Ct.Hex(0x9a978f), cConc2 = Ct.Hex(0xb8b4aa), cSoffit = Ct.Hex(0x6f7276), cGlassB = Ct.Hex(0x2a3d4f),
            cMull = Ct.Hex(0x1d2024), cDarkS = Ct.Hex(0x2b2f36), cRunoff = Ct.Hex(0x3a7f35), cRoofGlass = Ct.Hex(0xdfe8ee);

        // ---------- zemin kaydı ----------
        abstract class StadFloor { public abstract float Floor(float x, float z, float y); }
        static readonly Dictionary<(int, int), StadFloor> stadFloors = new Dictionary<(int, int), StadFloor>();

        /// <summary>(x, z) bir stadın sahası ya da alt tribünü üstündeyse zemin yüksekliği (y: oyuncunun şimdiki yüksekliği; tünel
        /// üstündeki sıralar ancak yukarıdan gelene zemin olur).</summary>
        public static bool StadiumFloor(float x, float z, float y, out float g)
        {
            g = 0;
            if (!stadFloors.TryGetValue((Mathf.FloorToInt(x / B), Mathf.FloorToInt(z / B)), out var f)) return false;
            g = f.Floor(x, z, y);
            return !float.IsNaN(g);
        }

        /// <summary>Tribün kesiti: alt kat sıraları (D derinliğin tamamı), H ≥ 9,5 ise öne taşan üst kat.</summary>
        class Prof
        {
            public float D, H, rd, rise, lowTop, du, sy, urd, urise; public int n, m; public bool upper;
            public Prof(float D, float H)
            {
                this.D = D; this.H = H;
                n = Mathf.Max(3, Mathf.RoundToInt(D / .8f)); rd = D / n; rise = Mathf.Min(.5f, H * .7f / n); lowTop = .9f + (n - 1) * rise;
                upper = H >= 9.5f && D >= 5.5f;
                if (upper)
                {
                    du = D * .42f; sy = lowTop + 2.6f; m = Mathf.Max(3, Mathf.RoundToInt((D - du) / .75f)); urd = (D - du) / m;
                    urise = Mathf.Clamp((.9f + H - (sy + .6f)) / Mathf.Max(1, m - 1), .35f, 1.1f);
                }
            }
            public int Row(float d) => Mathf.Clamp((int)(d / rd), 0, n - 1);
            public float Low(float d) => .9f + Row(d) * rise;
            public float Up(int k) => sy + .6f + k * urise;
            /// <summary>Tünel tavanının üstünü kapatan ilk sıra (köprü).</summary>
            public int FirstBridge { get { for (int k = 0; k < n; k++) if (.9f + k * rise > TUN_H + .4f) return k; return n; } }
            /// <summary>Tünel bandında zemin: aşağıdaysa tünel tabanı, köprü sıralarının üstündeyse sıra.</summary>
            public float TunnelFloor(float d, float y) { float fy = Low(d); return y > TUN_H - .2f && fy > TUN_H + .4f ? fy : .25f; }
        }

        class RectFloor : StadFloor
        {
            public float cx, cz, lx, lz; public Prof[] P = new Prof[4]; public float[] tu = new float[4];
            public override float Floor(float x, float z, float y)
            {
                float px = x - cx, pz = z - cz; int s; float d, u;
                if (Mathf.Abs(px) <= lx && Mathf.Abs(pz) <= lz) return PITCH_Y;
                if (Mathf.Abs(px) <= lx && pz < -lz) { s = 0; d = -pz - lz; u = px; }
                else if (Mathf.Abs(px) <= lx && pz > lz) { s = 1; d = pz - lz; u = px; }
                else if (Mathf.Abs(pz) <= lz && px < -lx) { s = 2; d = -px - lx; u = pz; }
                else if (Mathf.Abs(pz) <= lz && px > lx) { s = 3; d = px - lx; u = pz; }
                else return float.NaN;
                var p = P[s]; if (d > p.D) return float.NaN;
                if (!float.IsNaN(tu[s]) && Mathf.Abs(u - tu[s]) < TUN_W / 2) return p.TunnelFloor(d, y);
                return p.Low(d);
            }
        }

        class BowlFloor : StadFloor
        {
            public float cx, cz, r, sz, rp; public Prof P; public bool[] gate; public int N;
            public override float Floor(float x, float z, float y)
            {
                float u = x - cx, v = (z - cz) / sz, rho = Hypot(u, v);
                if (rho < rp) return PITCH_Y;
                float d = rho - rp; if (d > P.D) return float.NaN;
                float th = Mathf.Atan2(v, u); if (th < 0) th += 2 * Mathf.PI;
                int k = Mathf.Clamp((int)(th / (2 * Mathf.PI) * N), 0, N - 1);
                return gate[k] ? P.TunnelFloor(d, y) : P.Low(d);
            }
        }

        // ---------- yardımcılar ----------
        /// <summary>Dörtgen; köşe sırası ne olursa olsun yüzü want yönüne bakar (Geo.QuadAuto: cross(b-a, c-a) dışarı).</summary>
        static void Face(Geo g, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 want)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), want) < 0) g.QuadAuto(d, c, b, a, col); else g.QuadAuto(a, b, c, d, col);
        }
        static Vector3 V3(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        /// <summary>Aşağı bakan yüz (tavan, çatı altı, üst kat altı): Geo.Box alt yüz çizmez.</summary>
        static void Ceil(Geo g, Frame F, float u0, float v0, float u1, float v1, float y, Color c) =>
            Face(g, V3(F.P(u0, v0), y), V3(F.P(u1, v0), y), V3(F.P(u1, v1), y), V3(F.P(u0, v1), y), c, Vector3.down);
        static Color Bright(Color c) { var o = Color.Lerp(c, Color.white, .25f); o.a = 1; return o; }

        /// <summary>Koltuk dizileri: yaklaşık 7 m'de bir 0,9 m merdiven koridoru; tünel bandı (varsa) dışarıda kalır.</summary>
        static List<Vector2> SeatRuns(float L, float tu, out List<float> aisles)
        {
            int nb = Mathf.Max(2, Mathf.RoundToInt(L / 7)); float bw = L / nb;
            aisles = new List<float>(); var runs = new List<Vector2>();
            float s = -L / 2 + .1f;
            for (int j = 1; j < nb; j++) { float a = -L / 2 + j * bw; aisles.Add(a); runs.Add(new Vector2(s, a - .45f)); s = a + .45f; }
            runs.Add(new Vector2(s, L / 2 - .1f));
            if (float.IsNaN(tu)) return runs;
            float t0 = tu - TUN_W / 2 - .15f, t1 = tu + TUN_W / 2 + .15f; var o = new List<Vector2>();
            foreach (var r in runs)
            {
                if (r.y <= t0 || r.x >= t1) { o.Add(r); continue; }
                if (r.x < t0) o.Add(new Vector2(r.x, t0));
                if (r.y > t1) o.Add(new Vector2(t1, r.y));
            }
            aisles.RemoveAll(a => a > t0 - .5f && a < t1 + .5f);
            return o;
        }

        // ---------- dikdörtgen stad ----------
        /// <summary>Bir tribün. F: u yanal (-L/2..L/2), v sahadan dışarı (0 = saha kenarı, D = arka duvarın iç yüzü).</summary>
        static void RectStand(Ctx x, Frame F, float L, Prof P, float tu, int T, Color seat, Color seat2, Color wall, Color roof, bool facade)
        {
            var S = x.S; float D = P.D, H = P.H; bool tun = !float.IsNaN(tu); float t0 = tu - TUN_W / 2, t1 = tu + TUN_W / 2;
            // tünel bandını atlayan kutu; yb üstündeki kısım tünelin üstünden geçer (köprü)
            void BoxL(Geo g, float v0, float v1, float y0, float y1, Color c, float yb)
            {
                if (!tun || y0 >= yb) { F.Box(g, -L / 2, v0, L / 2, v1, y0, y1, c); return; }
                F.Box(g, -L / 2, v0, t0, v1, y0, y1, c); F.Box(g, t1, v0, L / 2, v1, y0, y1, c);
                if (y1 > yb + .4f) F.Box(g, t0, v0, t1, v1, yb, y1, c);
            }
            // sahaya bakan LED panolar
            BoxL(S, -.15f, 0, .25f, 1.15f, cDarkS, 99);
            BoxL(S, -.17f, -.15f, .55f, .95f, Bright(seat), 99);
            // alt kat sıraları (her sıra arkaya kadar dolu basamak), koltuklar, merdiven basamakları
            var runs = SeatRuns(L, tun ? tu : float.NaN, out var aisles);
            for (int k = 0; k < P.n; k++)
            {
                float v0 = k * P.rd, y = .9f + k * P.rise; var c = (k * T / P.n) % 2 == 0 ? seat : seat2;
                BoxL(S, v0, D, .25f, y, cConc, TUN_H);
                foreach (var r in runs) F.Box(S, r.x, v0 + P.rd * .45f, r.y, v0 + P.rd * .85f, y, y + .42f, c);
                foreach (float a in aisles) F.Box(S, a - .45f, v0 + P.rd * .5f, a + .45f, v0 + P.rd, y, y + P.rise * .5f, cConc2);
            }
            float topLow = P.lowTop, glassTop = P.upper ? P.sy - .1f : topLow + 2.6f;
            // arka duvar (tünel ağzı açık), iç yüzde loca camları
            BoxL(S, D, D + .6f, .25f, H + 4, wall, TUN_H + .3f);
            BoxL(S, D - .06f, D, topLow + .5f, glassTop, cGlassB, TUN_H + .3f);
            for (float u = -L / 2 + 1.6f; u < L / 2 - .5f; u += 1.6f)
                F.Box(S, u - .05f, D - .09f, u + .05f, D, tun && u > t0 - .1f && u < t1 + .1f ? Mathf.Max(TUN_H + .3f, topLow + .5f) : topLow + .5f, glassTop, cMull);
            // üst kat: alt yüzü, cephe bandı (renk şeridi), sıralar
            if (P.upper)
            {
                F.Box(S, -L / 2, P.du, L / 2, D, P.sy, P.sy + .3f, cSoffit);
                Ceil(S, F, -L / 2, P.du, L / 2, D, P.sy, cSoffit);
                F.Box(S, -L / 2, P.du - .15f, L / 2, P.du, P.sy, P.sy + 1.25f, wall);
                Ceil(S, F, -L / 2, P.du - .15f, L / 2, P.du, P.sy, wall);
                F.Box(S, -L / 2, P.du - .17f, L / 2, P.du - .15f, P.sy + .35f, P.sy + .8f, Bright(seat2));
                var runsU = SeatRuns(L, float.NaN, out var aislesU);
                for (int k = 0; k < P.m; k++)
                {
                    float v0 = P.du + k * P.urd, y = P.Up(k); var c = (k * T / P.m) % 2 == 0 ? seat : seat2;
                    F.Box(S, -L / 2, v0, L / 2, D, P.sy + .3f, y, cConc);
                    foreach (var r in runsU) F.Box(S, r.x, v0 + P.urd * .45f, r.y, v0 + P.urd * .85f, y, y + .42f, c);
                    foreach (float a in aislesU) F.Box(S, a - .45f, v0 + P.urd * .5f, a + .45f, v0 + P.urd, y, y + P.urise * .5f, cConc2);
                }
            }
            // çatı: konsol tabla (alt yüzü), ön kiriş, altında projektör şeridi (gece yanar), üstte kafes kirişler, önde açık renk bant
            float a0 = D * .25f, ry = H + 4;
            F.Box(S, -L / 2, a0, L / 2, D + .6f, ry, ry + .45f, roof);
            Ceil(S, F, -L / 2, a0, L / 2, D + .6f, ry, Mul(roof, .72f));
            F.Box(S, -L / 2, a0, L / 2, a0 + .5f, ry - .4f, ry, cDarkS);
            Ceil(S, F, -L / 2, a0, L / 2, a0 + .5f, ry - .4f, cDarkS);
            F.Box(x.bulb, -L / 2 + .6f, a0 + .12f, L / 2 - .6f, a0 + .38f, ry - .55f, ry - .4f, cLamp);
            Ceil(x.bulb, F, -L / 2 + .6f, a0 + .12f, L / 2 - .6f, a0 + .38f, ry - .55f, cLamp);
            F.Box(S, -L / 2, a0 + .5f, L / 2, a0 + 2.2f, ry + .45f, ry + .47f, cRoofGlass);
            for (float u = -L / 2 + 1.5f; u < L / 2 - 1; u += 4) F.Box(S, u - .12f, a0, u + .12f, D + .6f, ry + .45f, ry + 1.1f, Mul(roof, .85f));
            // dış cephe: dikey pilastrlar ve üstte takım renginde bant
            if (facade)
            {
                for (float u = -L / 2 + 1.6f; u < L / 2 - 1; u += 3.2f)
                    if (!tun || u + .25f < t0 - .4f || u - .25f > t1 + .4f) F.Box(S, u - .25f, D + .6f, u + .25f, D + .75f, .25f, H + 3.6f, Mul(wall, .8f));
                F.Box(S, -L / 2, D + .6f, L / 2, D + .8f, H + 2.6f, H + 3.4f, seat);
            }
            // tünel: zemin, tavan, ağız çerçevesi, araç bariyeri
            if (tun)
            {
                F.Box(S, t0, 0, t1, D + 1.2f, .25f, .3f, cConc2);
                Ceil(S, F, t0, P.FirstBridge * P.rd, t1, D + .6f, TUN_H, cSoffit);
                F.Box(S, t0 - .35f, D + .6f, t0, D + .95f, .25f, TUN_H + .3f, cDarkS); F.Box(S, t1, D + .6f, t1 + .35f, D + .95f, .25f, TUN_H + .3f, cDarkS);
                F.Box(S, t0 - .35f, D + .6f, t1 + .35f, D + .95f, TUN_H + .3f, TUN_H + .75f, seat);
                var b = F.P(tu, D + 1.5f);
                S.Cyl(b.x, .25f, b.y, .14f, 1, .14f, cDarkS, 8); S.Ball(b.x, 1.25f, b.y, .15f, Bright(seat));
                x.cols.Add(Col.Circle(b.x, b.y, .16f, 1.2f));
                x.cols.Add(F.Col(-L / 2, D, t0, D + .6f, H + 4)); x.cols.Add(F.Col(t1, D, L / 2, D + .6f, H + 4));
            }
            else x.cols.Add(F.Col(-L / 2, D, L / 2, D + .6f, H + 4));
        }

        /// <summary>
        /// Dört tribünlü dikdörtgen stad. H = {kuzey, güney, batı, doğu} tribün yükseklikleri, wall aynı sırada arka duvarlar.
        /// corner = false olan köşe dolgusu kurulmaz (sıra: KB, KD, GB, GD). tun: tribün başına tünel yanal kayması (NaN: tünel yok;
        /// null: hepsi ortada). facade: dış cephede pilastr + renk bandı (pişmiş cephe süsü olan stadlarda kapalı).
        /// </summary>
        static void RectStad(Ctx x, float cx, float cz, float lx, float lz, float dx, float dz, float[] H, int T, Color seat, Color seat2, Color[] wall, Color roof, Color cwall, bool[] corner = null, float[] tun = null, bool facade = false)
        {
            var S = x.S; var fl = new RectFloor { cx = cx, cz = cz, lx = lx, lz = lz };
            var nrm = new[] { new Vector2(0, -1), new Vector2(0, 1), new Vector2(-1, 0), new Vector2(1, 0) };
            for (int s = 0; s < 4; s++)
            {
                bool ns = s < 2; float r0 = ns ? lz : lx, D = ns ? dz : dx, L = ns ? 2 * lx : 2 * lz;
                var F = new Frame { O = new Vector2(cx, cz) + nrm[s] * r0, t = ns ? new Vector2(1, 0) : new Vector2(0, 1), n = nrm[s] };
                fl.P[s] = new Prof(D, H[s]); fl.tu[s] = tun == null ? 0 : tun[s];
                RectStand(x, F, L, fl.P[s], fl.tu[s], T, seat, seat2, wall[s], roof, facade);
            }
            int c = 0;
            foreach (int sz in new[] { -1, 1 })
                foreach (int sx in new[] { -1, 1 })
                {
                    if (corner == null || corner[c])
                    {
                        float h = Mathf.Min(H[sz < 0 ? 0 : 1], H[sx < 0 ? 2 : 3]) + 2;
                        BoxMM(S, cx + sx * lx, .25f, cz + sz * lz, cx + sx * (lx + dx + .6f), h, cz + sz * (lz + dz + .6f), cwall);
                        x.cols.Add(Col.AABB(Mathf.Min(cx + sx * lx, cx + sx * (lx + dx + .6f)), Mathf.Min(cz + sz * lz, cz + sz * (lz + dz + .6f)),
                            Mathf.Max(cx + sx * lx, cx + sx * (lx + dx + .6f)), Mathf.Max(cz + sz * lz, cz + sz * (lz + dz + .6f)), h));
                    }
                    c++;
                }
            S.Box(cx - lx, .25f, cz - lz, cx + lx, .37f, cz + lz, cRunoff);
            Pitch(S, cx, cz, 2 * lx - 1, 2 * lz - 1);
            stadFloors[(x.i, x.j)] = fl;
        }

        // ---------- kase stad ----------
        /// <summary>Elips kase (JS stadium: r dış yarıçap, sz z ölçeği). gates: tünel girişlerinin açıları (derece, 0 = +x, 90 = +z).
        /// bands: dış cephede koltuk renginde bant (London Stadium'un pişmiş bantları varken kapalı).</summary>
        static void Bowl(Ctx x, float cx, float cz, float r, float sz, Color outer, Color seat, Color roof, float[] gates, bool bands = true)
        {
            const int N = 48; const int T = 6; float dth = 2 * Mathf.PI / N, rp = r - 8, rw = r - .6f;
            var S = x.S; var seat2 = Mul(seat, .8f); var P = new Prof(rw - rp, 13.5f);
            var gate = new bool[N];
            foreach (float g in gates) { int k0 = Mathf.RoundToInt(g / 360 * N); gate[((k0 - 1) % N + N) % N] = true; gate[(k0 % N + N) % N] = true; }
            Vector2 E(float th, float rho) => new Vector2(cx + rho * Mathf.Cos(th), cz + rho * sz * Mathf.Sin(th));
            Vector3 Rad(float th) => new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th) * sz).normalized;
            void Top(Geo g, float a, float b, float r0, float r1, float y, Color c) => Face(g, V3(E(a, r0), y), V3(E(b, r0), y), V3(E(b, r1), y), V3(E(a, r1), y), c, Vector3.up);
            void Bot(Geo g, float a, float b, float r0, float r1, float y, Color c) => Face(g, V3(E(a, r0), y), V3(E(b, r0), y), V3(E(b, r1), y), V3(E(a, r1), y), c, Vector3.down);
            void Wall(Geo g, float a, float b, float rho, float y0, float y1, Color c, bool inward) =>
                Face(g, V3(E(a, rho), y0), V3(E(b, rho), y0), V3(E(b, rho), y1), V3(E(a, rho), y1), c, inward ? -Rad((a + b) / 2) : Rad((a + b) / 2));
            void End(Geo g, float th, float r0, float r1, float y0, float y1, Color c, float dir)
            {
                var tg = new Vector3(-Mathf.Sin(th), 0, Mathf.Cos(th) * sz) * dir;
                Face(g, V3(E(th, r0), y0), V3(E(th, r1), y0), V3(E(th, r1), y1), V3(E(th, r0), y1), c, tg);
            }
            void Ring(Geo g, float a, float b, float r0, float r1, float y0, float y1, Color c, bool inner = true, bool outerF = false, bool top = true, bool bottom = false, bool ends = false)
            {
                if (top) Top(g, a, b, r0, r1, y1, c);
                if (bottom) Bot(g, a, b, r0, r1, y0, c);
                if (inner) Wall(g, a, b, r0, y0, y1, c, true);
                if (outerF) Wall(g, a, b, r1, y0, y1, c, false);
                if (ends) { End(g, a, r0, r1, y0, y1, c, -1); End(g, b, r0, r1, y0, y1, c, 1); }
            }
            float ru = rp + P.du, fb = rp + P.FirstBridge * P.rd, glassTop = P.upper ? P.sy - .1f : P.lowTop + 2.6f;
            for (int k = 0; k < N; k++)
            {
                float a = k * dth, b = a + dth; bool gt = gate[k], aisle = k % 6 == 0;
                bool gPrev = gate[(k + N - 1) % N], gNext = gate[(k + 1) % N];
                // saha kenarı LED pano
                if (!gt) { Ring(S, a, b, rp - .15f, rp, .25f, 1.15f, cDarkS); Wall(S, a, b, rp - .17f, .55f, .95f, Bright(seat), true); }
                // alt kat
                for (int i = 0; i < P.n; i++)
                {
                    float r0 = rp + i * P.rd, y = .9f + i * P.rise; var c = (i * T / P.n) % 2 == 0 ? seat : seat2;
                    if (!gt)
                    {
                        Ring(S, a, b, r0, rw, .25f, y, cConc);
                        // tünele bakan yan yüzler
                        if (gNext) End(S, b, r0, r0 + P.rd, .25f, y, cConc, 1);
                        if (gPrev) End(S, a, r0, r0 + P.rd, .25f, y, cConc, -1);
                        float sa = aisle ? a + dth * .3f : a;
                        Ring(S, sa, b, r0 + P.rd * .45f, r0 + P.rd * .85f, y, y + .42f, c, true, false, true, false, aisle);
                        if (aisle) Ring(S, a, sa, r0 + P.rd * .5f, r0 + P.rd, y, y + P.rise * .5f, cConc2);
                    }
                    else if (y > TUN_H + .4f) Ring(S, a, b, r0, rw, TUN_H, y, cConc);
                }
                if (gt)
                {
                    Top(S, a, b, rp - .2f, r + 1.5f, .3f, cConc2);
                    Bot(S, a, b, fb, r, TUN_H, cSoffit);
                }
                // loca camları
                Wall(S, a, b, rw - .02f, P.lowTop + .5f, glassTop, cGlassB, true);
                // üst kat
                if (P.upper)
                {
                    Ring(S, a, b, ru, rw, P.sy, P.sy + .3f, cSoffit, false, false, true, true);
                    Ring(S, a, b, ru - .15f, ru, P.sy, P.sy + 1.25f, outer, true, false, true, true);
                    Wall(S, a, b, ru - .17f, P.sy + .35f, P.sy + .8f, Bright(seat2), true);
                    for (int i = 0; i < P.m; i++)
                    {
                        float r0 = ru + i * P.urd, y = P.Up(i); var c = (i * T / P.m) % 2 == 0 ? seat : seat2;
                        Ring(S, a, b, r0, rw, P.sy + .3f, y, cConc);
                        float sa = aisle ? a + dth * .3f : a;
                        Ring(S, sa, b, r0 + P.urd * .45f, r0 + P.urd * .85f, y, y + .42f, c, true, false, true, false, aisle);
                        if (aisle) Ring(S, a, sa, r0 + P.urd * .5f, r0 + P.urd, y, y + P.urise * .5f, cConc2);
                    }
                }
                // dış duvar (tünel ağzı açık), dikey kaburgalar, renk bandı
                if (!gt) Ring(S, a, b, rw, r, .25f, 16.3f, outer, true, true, false);
                else
                {
                    Ring(S, a, b, rw, r, TUN_H + .3f, 16.3f, outer, true, true, false, true);
                    if (!gPrev) End(S, a, rw, r, .25f, TUN_H + .3f, outer, 1);
                    if (!gNext) End(S, b, rw, r, .25f, TUN_H + .3f, outer, -1);
                }
                if (k % 2 == 0)
                {
                    float y0 = gt ? TUN_H + .3f : .25f;
                    Ring(S, a - .006f, a + .006f, r, r + .22f, y0, 16.1f, Mul(outer, .82f), false, true, true, false, true);
                }
                if (bands) Ring(S, a, b, r, r + .04f, 14.6f, 15.3f, seat, false, true, true, true);
                if (gt) Ring(S, a, b, r, r + .3f, TUN_H + .3f, TUN_H + .75f, seat, false, true, true, true);
                // çatı halkası: alt yüzü, iç kenarda koyu kiriş ve projektör şeridi, üstte kaburgalar
                Ring(S, a, b, r - 7, r + .3f, 16.3f, 16.7f, roof, true, true, true, false);
                Bot(S, a, b, r - 7, r + .3f, 16.3f, Mul(roof, .72f));
                Ring(S, a, b, r - 7, r - 6.6f, 15.9f, 16.3f, cDarkS, true, false, false, true);
                Ring(x.bulb, a, b, r - 6.95f, r - 6.7f, 15.75f, 15.9f, cLamp, true, false, false, true);
                Top(S, a, b, r - 6.6f, r - 5.2f, 16.72f, cRoofGlass);
                if (k % 2 == 0) Ring(S, a - .005f, a + .005f, r - 7, r + .3f, 16.7f, 17.3f, Mul(roof, .85f), true, true, true, false, true);
                // çarpışma: dış duvar parçası (tünel ağızlarında bariyer)
                if (!gt)
                {
                    Vector2 p0 = E(a, r - .3f), p1 = E(b, r - .3f), m = (p0 + p1) / 2, t = (p1 - p0);
                    x.cols.Add(Col.OBB(m.x, m.y, t.magnitude / 2 + .05f, .35f, Mathf.Atan2(-t.y, t.x), 16.3f));
                }
                else if (!gPrev)
                {
                    foreach (float o in new[] { -1.3f, 0, 1.3f })
                    {
                        float th = b + o / r; var q = E(th, r + .8f);
                        S.Cyl(q.x, .25f, q.y, .14f, 1, .14f, cDarkS, 8); S.Ball(q.x, 1.25f, q.y, .15f, Bright(seat));
                        x.cols.Add(Col.Circle(q.x, q.y, .16f, 1.2f));
                    }
                }
            }
            // saha: elips çim ve çizgili saha
            var poly = new List<Vector2>();
            for (int k = 0; k < N; k++) poly.Add(E(-k * dth, rp + .05f));
            S.Slab(poly, .25f, .37f, cRunoff);
            float pw = (r - 8) * 1.5f; Pitch(S, cx, cz, pw, pw * sz * .68f);
            stadFloors[(x.i, x.j)] = new BowlFloor { cx = cx, cz = cz, r = r, sz = sz, rp = rp, P = P, gate = gate, N = N };
        }

        // ---------- pişmiş stadlar (sehir.html ölçüleri) ----------
        static float[] H4(float h) => new[] { h, h, h, h };
        static Color[] W4(Color c) => new[] { c, c, c, c };
        static bool StadiumBuild(Ctx x, string key)
        {
            float cx = x.ax + x.A / 2, cz = x.az + x.A / 2;
            switch (key)
            {
                case "stamford":   // Chelsea: mavi
                    RectStad(x, cx, cz, 15.5f, 11, 5.5f, 8, H4(12), 6, C(0x034694), C(0x0a56b0), W4(C(0x22356b)), C(0xd9dde2), C(0x22356b), null, null, true); return true;
                case "craven":     // Fulham: siyah-beyaz, tuğla Johnny Haynes tribünü, KD köşesinde Cottage
                {
                    Color cw = C(0xe8e4da);
                    RectStad(x, cx, cz, 15.5f, 11, 5, 7.5f, H4(8), 4, C(0x1c1c1c), C(0xf2f2f2), new[] { C(0x9c4a32), cw, cw, cw }, C(0xcfd4d8), cw, new[] { true, false, true, true }); return true;
                }
                case "loftus":     // QPR: mavi-beyaz çember; güney giş kulübeleri ortada → tünel 3 m doğuda
                    RectStad(x, cx, cz, 14, 9.5f, 6, 7, H4(11), 6, C(0x1d5ba4), C(0xf4f6f8), W4(C(0x1a4c8c)), C(0xd6dade), C(0x1a4c8c), null, new[] { 0, 3f, 0, 0 }); return true;
                case "den":        // Millwall: lacivert
                {
                    Color wl = C(0x1c2a44), gy = C(0x9aa1a9);
                    RectStad(x, cx, cz, 14, 9.5f, 5.5f, 7, H4(10), 5, C(0x0b2a5c), C(0x16407f), new[] { wl, wl, gy, wl }, C(0xcfd4d8), gy); return true;
                }
                case "selhurst":   // Crystal Palace: kırmızı-mavi; güneyde pişmiş Holmesdale duvarı → güney tüneli yok
                {
                    Color dk = C(0x2b2f36);
                    RectStad(x, cx, cz, 15.5f, 11, 5.5f, 8, H4(10), 5, C(0xc8102e), C(0x1b458f), new[] { dk, dk, dk, C(0xe8e4da) }, C(0xcfd4d8), dk, null, new[] { 0, float.NaN, 0, 0 }, true); return true;
                }
                case "brentford":  // Brentford: kırmızı-beyaz, gümüş kaplama
                    RectStad(x, cx, cz, 15.5f, 11, 5.5f, 8, H4(11), 5, C(0xe30613), C(0xf4f4f4), W4(C(0xc9ced3)), C(0xf0f2f4), C(0xc9ced3)); return true;
                case "emirates":   // Arsenal
                    Bowl(x, cx, cz, 21, .86f, C(0xe9eef2), C(0xc8102e), C(0xf4f6f8), new[] { 0f, 90, 180, 270 }); return true;
                case "olympic":    // West Ham (dış bantlar pişmiş)
                    Bowl(x, cx, cz, 21, .84f, C(0xdfe3e6), C(0x7a263a), C(0xffffff), new[] { 0f, 90, 180, 270 }, false); return true;
                case "spurs":      // Tottenham: güney cephesinde pişmiş tabela bandı → güney girişi yok
                    Bowl(x, cx, cz, 21, .86f, C(0xc9ced4), C(0x132257), C(0xf4f6f8), new[] { 0f, 180, 270 }); return true;
                case "wembley":
                    Bowl(x, cx, cz, 21, .86f, C(0xe6e9ec), C(0xc8102e), C(0xf4f6f8), new[] { 0f, 90, 180, 270 }); return true;
            }
            return false;
        }
    }
}
