using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Futbol stadları (Unity'ye özel), gerçek ölçüde: 105 × 68 m saha, 2–5 blokluk tek alan (City.SITES), içine girilebilir. Kase: Emirates, London
    /// Stadium, Tottenham, Wembley; dört tribünlü: Stamford Bridge, Craven Cottage, Loftus Road, The Den, Selhurst Park, Brentford, The Valley,
    /// Brisbane Road. sehir.html'deki tek blokluk hallerinin hepsi bake'te atlanır (Tools/unity_patches.js); yalnız Wembley kemeri pişmiştir.
    ///
    /// Stad bloklara dilimlenir: tribün ~7 m'lik bölmelere (kase: N dilime) ayrılır, her bölmeyi ortasının düştüğü blok kurar (Own). Böylece yük
    /// blok akışına yayılır, çarpışmalar doğru blokta durur.
    ///
    /// Tribün: sahadan arkaya alt kat sıraları (0,8 m derin), sahaya bakan LED pano, öne taşan üst kat, loca camları, konsol çatı ve altında projektör
    /// şeridi (gece yanar). Ortadaki bölmede saha seviyesine inen tünel; ağzında araç geçirmeyen bariyer.
    /// Yürünebilirlik: StadiumFloor (PlayerController) alt sıraları basamaklı zemin olarak verir; 0,8 m'den yüksek basamak duvardır.
    /// </summary>
    public partial class ChunkManager
    {
        const float TUN_W = 2.4f, TUN_H = 2.9f, PITCH_Y = .39f, PLX = 56, PLZ = 37; const int NOTUN = 99;   // PLX/PLZ: saha + kenar payı yarı ölçüsü
        static readonly Color cConc = Ct.Hex(0x9a978f), cConc2 = Ct.Hex(0xb8b4aa), cSoffit = Ct.Hex(0x6f7276), cGlassB = Ct.Hex(0x2a3d4f),
            cMull = Ct.Hex(0x1d2024), cDarkS = Ct.Hex(0x2b2f36), cRunoff = Ct.Hex(0x3a7f35), cRoofGlass = Ct.Hex(0xdfe8ee);

        // ---------- alan ----------
        /// <summary>Nokta bu bloğun hücresinde mi (stad parçasını tek blok kursun).</summary>
        static bool Own(Ctx x, float px, float pz) => Mathf.FloorToInt(px / B) == x.i && Mathf.FloorToInt(pz / B) == x.j;
        static bool Own(Ctx x, Vector2 p) => Own(x, p.x, p.y);
        /// <summary>Alanın taş zemini: bloğun hücresi, çevre kaldırımının içi (aradaki sokak şeritleri dahil).</summary>
        static void SiteGround(Ctx x, Site s)
        {
            const float M = RW + SW;
            x.S.Box(Mathf.Max(x.i * B, s.X0 + M), .245f, Mathf.Max(x.j * B, s.Z0 + M), Mathf.Min((x.i + 1) * B, s.X1 - M), .295f, Mathf.Min((x.j + 1) * B, s.Z1 - M), cStone);
        }
        /// <summary>Nokta stad alanının çevre kaldırımından içeride mi.</summary>
        static bool SiteIn(Site s, float px, float pz, float m) => px > s.X0 + m && px < s.X1 - m && pz > s.Z0 + m && pz < s.Z1 - m;

        // ---------- zemin kaydı ----------
        abstract class StadFloor { public abstract float Floor(float x, float z, float y); }
        static readonly Dictionary<string, StadFloor> stadFloors = new Dictionary<string, StadFloor>();

        /// <summary>(x, z) bir stadın sahası ya da alt tribünü üstündeyse zemin yüksekliği (y: oyuncunun şimdiki yüksekliği; tünel
        /// üstündeki sıralar ancak yukarıdan gelene zemin olur).</summary>
        public static bool StadiumFloor(float x, float z, float y, out float g)
        {
            g = 0; var s = SiteAt(Mathf.FloorToInt(x / B), Mathf.FloorToInt(z / B));
            if (s == null || !stadFloors.TryGetValue(s.key, out var f)) return false;
            g = f.Floor(x, z, y);
            return !float.IsNaN(g);
        }

        /// <summary>Tribün kesiti: alt kat sıraları (saha kenarından DL derinliğe), H ≥ 12 ise öne taşan üst kat (du'dan arka duvar D'ye).</summary>
        class Prof
        {
            public float D, DL, H, rd, rise, lowTop, du, sy, urd, urise; public int n, m; public bool upper;
            public Prof(float D, float H)
            {
                this.D = D; this.H = H; upper = H >= 12; DL = upper ? D * .6f : D;
                n = Mathf.Max(3, Mathf.RoundToInt(DL / .8f)); rd = DL / n; rise = Mathf.Min(.45f, (H - 1) / n); lowTop = .9f + (n - 1) * rise; sy = lowTop + 2.6f;
                if (!upper) return;
                du = DL - 3; m = Mathf.Max(3, Mathf.RoundToInt((D - du) / .95f)); urd = (D - du) / m; urise = Mathf.Clamp((.9f + H - (sy + .6f)) / (m - 1), .3f, 1.1f);
            }
            public int Row(float d) => Mathf.Clamp((int)(d / rd), 0, n - 1);
            public float Low(float d) => .9f + Row(d) * rise;
            public float Up(int k) => sy + .6f + k * urise;
            /// <summary>Tünel tavanının üstünü kapatan ilk sıra (köprü).</summary>
            public int FirstBridge { get { for (int k = 0; k < n; k++) if (.9f + k * rise > TUN_H + .4f) return k; return n; } }
            /// <summary>Tünel bandında zemin: aşağıdaysa tünel tabanı, köprü sıralarının üstündeyse sıra.</summary>
            public float TunnelFloor(float d, float y) { float fy = Low(d); return y > TUN_H - .2f && fy > TUN_H + .4f ? fy : .25f; }
        }

        /// <summary>Uzunluğu L olan tribünün bölmeleri: tek sayıda, ~7 m; tünel ortadaki bölmede (kaydırma: bölme sayısı).</summary>
        static int Bays(float L) => Mathf.RoundToInt(L / 14) * 2 + 1;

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
                var p = P[s]; if (d > p.DL) return float.NaN;
                if (!float.IsNaN(tu[s]) && Mathf.Abs(u - tu[s]) < TUN_W / 2) return p.TunnelFloor(d, y);
                return p.Low(d);
            }
        }

        class BowlFloor : StadFloor
        {
            public float cx, cz, sz, rp; public Prof P; public bool[] gate; public int N;
            public override float Floor(float x, float z, float y)
            {
                float u = x - cx, v = (z - cz) / sz, rho = Hypot(u, v);
                if (rho < rp) return PITCH_Y;
                float d = rho - rp; if (d > P.DL) return float.NaN;
                float th = Mathf.Atan2(v, u) / (2 * Mathf.PI) * N + .5f;   // dilimler açının ortasında: k. dilim (k ± ½)
                int k = ((Mathf.FloorToInt(th) % N) + N) % N;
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

        // ---------- dış cephe ----------
        /// <summary>Stadın dış görünüşü: takım renkleri ve kaplama.</summary>
        class Skin { public Color seat, seat2, wall, roof, pil, band; public int T = 6; }

        /// <summary>Dış cephenin bir bölmesi (duvar yüzü v = E): dikey pilastr, cam şeritler, zeminde kapı, üstte renk bandı. H: duvar üstü.</summary>
        static void FacadeBay(Ctx x, Frame F, float u0, float u1, float E, float H, Skin k, bool tun, bool door)
        {
            var S = x.S; float um = (u0 + u1) / 2;
            F.Box(S, u0 - .3f, E, u0 + .3f, E + .35f, .25f, H - .4f, k.pil);
            for (float y = 5.4f, n = 0; y + 2.2f < H - 4.6f; y += 5.2f, n++)
            {
                F.Box(S, u0 + .3f, E, u1 - .3f, E + .08f, y, y + 2.2f, cGlassB);
                F.Box(S, um - .06f, E + .08f, um + .06f, E + .14f, y, y + 2.2f, k.wall);
                F.Box(S, u0 + .3f, E, u1 - .3f, E + .2f, y - .25f, y, Mul(k.wall, .8f));
            }
            F.Box(S, u0, E, u1, E + .22f, H - 3, H - 1.4f, k.band);
            if (tun) return;
            if (door)
            {   // turnike kapısı ve renkli saçağı
                F.Box(S, um - 1.8f, E, um + 1.8f, E + .1f, .25f, 3, cDarkS);
                foreach (float o in new[] { -.9f, 0, .9f }) F.Box(S, um + o - .05f, E + .1f, um + o + .05f, E + .16f, .25f, 3, cConc2);
                F.Box(S, um - 2.1f, E, um + 2.1f, E + 1.1f, 3.1f, 3.35f, k.band); Ceil(S, F, um - 2.1f, E, um + 2.1f, E + 1.1f, 3.1f, k.band);
            }
            else F.Box(S, u0 + .6f, E, u1 - .6f, E + .08f, 1.2f, 3.2f, cGlassB);
        }

        // ---------- dört tribünlü stad ----------
        static Vector3 N3(Vector2 n) => new Vector3(n.x, 0, n.y);
        /// <summary>Sahaya bakan sıra basamağı: ön yüz (y0–y1) ve üst (v0–v1).</summary>
        static void Tread(Geo g, Frame F, float u0, float u1, float v0, float v1, float y0, float y1, Color c)
        {
            Face(g, V3(F.P(u0, v0), y0), V3(F.P(u1, v0), y0), V3(F.P(u1, v0), y1), V3(F.P(u0, v0), y1), c, -N3(F.n));
            Face(g, V3(F.P(u0, v0), y1), V3(F.P(u1, v0), y1), V3(F.P(u1, v1), y1), V3(F.P(u0, v1), y1), c, Vector3.up);
        }
        /// <summary>u'da, v0–v1 arasında yana (dir) bakan dik yüz.</summary>
        static void Side(Geo g, Frame F, float u, float v0, float v1, float y0, float y1, Color c, float dir) =>
            Face(g, V3(F.P(u, v0), y0), V3(F.P(u, v1), y0), V3(F.P(u, v1), y1), V3(F.P(u, v0), y1), c, N3(F.t) * dir);

        /// <summary>Tribünün bir bölmesi [u0, u1]. F: u yanal, v sahadan dışarı (0 = saha kenarı, D = dış duvarın iç yüzü). endL/endR: tribünün açık ucu.</summary>
        static void StandBay(Ctx x, Frame F, float u0, float u1, Prof P, bool tun, bool endL, bool endR, Skin k, Color wall)
        {
            var S = x.S; float D = P.D, H = P.H, um = (u0 + u1) / 2, t0 = um - TUN_W / 2, t1 = um + TUN_W / 2, top = H + 4;
            // tünel bandını atlayan kutu; yb üstündeki kısım tünelin üstünden geçer
            void BoxL(float v0, float v1, float y0, float y1, Color c, float yb)
            {
                if (!tun || y0 >= yb) { F.Box(S, u0, v0, u1, v1, y0, y1, c); return; }
                F.Box(S, u0, v0, t0, v1, y0, y1, c); F.Box(S, t1, v0, u1, v1, y0, y1, c);
                if (y1 > yb + .4f) F.Box(S, t0, v0, t1, v1, yb, y1, c);
            }
            BoxL(-.15f, 0, .25f, 1.15f, cDarkS, 99); BoxL(-.17f, -.15f, .55f, .95f, Bright(k.seat), 99);   // LED pano
            void Seats(float a, float b, float v, float dp, float y, Color c)
            {
                if (b - a < .3f) return;
                F.Box(S, a, v + dp * .45f, b, v + dp * .85f, y + .1f, y + .42f, c);
            }
            for (int r = 0; r < P.n; r++)
            {
                float v0 = r * P.rd, v1 = v0 + P.rd, y = .9f + r * P.rise, yp = r == 0 ? .25f : y - P.rise; var c = (r * k.T / P.n) % 2 == 0 ? k.seat : k.seat2; float a0 = u0 + .9f;
                F.Box(S, u0, v0 + P.rd * .5f, a0, v1, y, y + P.rise * .5f, cConc2);   // merdiven koridoru
                if (tun && y <= TUN_H + .4f)
                {
                    Tread(S, F, u0, t0, v0, v1, yp, y, cConc); Tread(S, F, t1, u1, v0, v1, yp, y, cConc);
                    Side(S, F, t0, v0, v1, .25f, y, cConc, 1); Side(S, F, t1, v0, v1, .25f, y, cConc, -1);
                    Seats(a0, t0 - .15f, v0, P.rd, y, c); Seats(t1 + .15f, u1, v0, P.rd, y, c);
                }
                else
                {
                    Tread(S, F, u0, u1, v0, v1, yp, y, cConc); Seats(a0, u1, v0, P.rd, y, c);
                    if (tun) { Side(S, F, t0, v0, v1, .25f, TUN_H, cConc, 1); Side(S, F, t1, v0, v1, .25f, TUN_H, cConc, -1); }
                }
                if (endL) Side(S, F, u0, v0, v1, .25f, y, wall, -1); if (endR) Side(S, F, u1, v0, v1, .25f, y, wall, 1);
            }
            if (tun)
            {   // köprünün ön yüzü (tünel tavanından ilk köprü sırasına)
                int fb = P.FirstBridge; float v = fb * P.rd, y = .9f + (fb - 1) * P.rise;
                Face(S, V3(F.P(t0, v), TUN_H), V3(F.P(t1, v), TUN_H), V3(F.P(t1, v), y), V3(F.P(t0, v), y), cConc, -N3(F.n));
            }
            if (P.upper)
            {
                // loca katı: alt sıraların arkasındaki hizmet hacmi (tünel içinden geçer), cam şerit
                BoxL(P.DL, D, .25f, P.sy, wall, TUN_H);
                BoxL(P.DL - .06f, P.DL, P.lowTop + .5f, P.sy - .1f, cGlassB, TUN_H);
                foreach (float u in new[] { u0, (u0 + um) / 2, um, (um + u1) / 2 }) F.Box(S, u - .05f, P.DL - .1f, u + .05f, P.DL, P.lowTop + .5f, P.sy - .1f, cMull);
                // üst kat: alt yüzü, cephe bandı, sıralar
                Ceil(S, F, u0, P.du, u1, P.DL, P.sy, cSoffit);
                F.Box(S, u0, P.du - .15f, u1, P.du, P.sy, P.sy + 1.25f, wall); Ceil(S, F, u0, P.du - .15f, u1, P.du, P.sy, wall);
                F.Box(S, u0, P.du - .17f, u1, P.du - .15f, P.sy + .35f, P.sy + .8f, Bright(k.seat2));
                for (int r = 0; r < P.m; r++)
                {
                    float v0 = P.du + r * P.urd, v1 = v0 + P.urd, y = P.Up(r); var c = (r * k.T / P.m) % 2 == 0 ? k.seat : k.seat2;
                    Tread(S, F, u0, u1, v0, v1, r == 0 ? P.sy + .3f : y - P.urise, y, cConc); Seats(u0 + .9f, u1, v0, P.urd, y, c);
                    F.Box(S, u0, v0 + P.urd * .5f, u0 + .9f, v1, y, y + P.urise * .5f, cConc2);
                    if (endL) Side(S, F, u0, v0, v1, P.sy, y, wall, -1); if (endR) Side(S, F, u1, v0, v1, P.sy, y, wall, 1);
                }
            }
            BoxL(D, D + .6f, .25f, top, wall, TUN_H + .3f);
            // çatı: konsol tabla, ön kiriş, projektör şeridi, üstte kafes, önde cam bant
            float a1 = D * .25f, ry = top;
            F.Box(S, u0, a1, u1, D + .6f, ry, ry + .45f, k.roof); Ceil(S, F, u0, a1, u1, D + .6f, ry, Mul(k.roof, .72f));
            F.Box(S, u0, a1, u1, a1 + .5f, ry - .6f, ry, cDarkS); Ceil(S, F, u0, a1, u1, a1 + .5f, ry - .6f, cDarkS);
            F.Box(x.bulb, u0 + .5f, a1 + .1f, u1 - .5f, a1 + .4f, ry - .8f, ry - .6f, cLamp); Ceil(x.bulb, F, u0 + .5f, a1 + .1f, u1 - .5f, a1 + .4f, ry - .8f, cLamp);
            F.Box(S, u0, a1 + .5f, u1, a1 + D * .22f, ry + .45f, ry + .47f, cRoofGlass);
            F.Box(S, u0 - .15f, a1, u0 + .15f, D + .6f, ry + .45f, ry + 1.5f, Mul(k.roof, .85f)); F.Box(S, um - .1f, a1, um + .1f, D + .6f, ry + .45f, ry + .8f, Mul(k.roof, .85f));
            F.Box(S, u0 - .12f, a1 + .5f, u0 + .12f, D, ry - .7f, ry, Mul(k.roof, .6f));
            float V = P.upper ? P.DL : D;
            if (!tun) { x.cols.Add(F.Col(u0, V, u1, D + .6f, top)); return; }
            // tünel: zemin, tavan, ağız çerçevesi, araç bariyeri
            F.Box(S, t0, 0, t1, D + 1.2f, .25f, .3f, cConc2); Ceil(S, F, t0, P.FirstBridge * P.rd, t1, D + .6f, TUN_H, cSoffit);
            F.Box(S, t0 - .35f, D + .6f, t0, D + .95f, .25f, TUN_H + .3f, cDarkS); F.Box(S, t1, D + .6f, t1 + .35f, D + .95f, .25f, TUN_H + .3f, cDarkS);
            F.Box(S, u0 + .4f, D + .6f, u1 - .4f, D + 1.8f, TUN_H + .3f, TUN_H + .75f, k.band); Ceil(S, F, u0 + .4f, D + .6f, u1 - .4f, D + 1.8f, TUN_H + .3f, k.band);
            var b = F.P(um, D + 1.5f);
            S.Cyl(b.x, .25f, b.y, .14f, 1, .14f, cDarkS, 8); S.Ball(b.x, 1.25f, b.y, .15f, Bright(k.seat)); x.cols.Add(Col.Circle(b.x, b.y, .16f, 1.2f));
            x.cols.Add(F.Col(u0, V, t0, D + .6f, top)); x.cols.Add(F.Col(t1, V, u1, D + .6f, top));
        }

        /// <summary>
        /// Dört tribünlü stad. dx/dz: doğu-batı / kuzey-güney tribün derinliği; H = {kuzey, güney, batı, doğu} tribün yükseklikleri; wall aynı sırada duvarlar (null: kaplama rengi).
        /// corner = false olan köşe açık kalır (sıra: KB, KD, GB, GD). tun: tribün başına tünelin bölme kayması (NOTUN: tünel yok).
        /// </summary>
        static void RectStad(Ctx x, Site s, float dx, float dz, float[] H, Skin k, Color[] wall = null, bool[] corner = null, int[] tun = null)
        {
            float cx = s.Cx, cz = s.Cz; var fl = new RectFloor { cx = cx, cz = cz, lx = PLX, lz = PLZ };
            bool Cn(int sx, int sz) => corner == null || corner[(sz < 0 ? 0 : 2) + (sx < 0 ? 0 : 1)];
            for (int q = 0; q < 4; q++)
            {
                bool ns = q < 2; float D = ns ? dz : dx, L = 2 * (ns ? PLX : PLZ), sg = q % 2 == 0 ? -1 : 1; var nrm = ns ? new Vector2(0, sg) : new Vector2(sg, 0);
                var F = new Frame { O = new Vector2(cx, cz) + nrm * (ns ? PLZ : PLX), t = ns ? new Vector2(1, 0) : new Vector2(0, 1), n = nrm };
                var P = fl.P[q] = new Prof(D, H[q]); int nb = Bays(L), tb = tun != null && tun[q] == NOTUN ? -1 : nb / 2 + (tun == null ? 0 : tun[q]); float bw = L / nb; var wl = wall == null ? k.wall : wall[q];
                fl.tu[q] = tb < 0 ? float.NaN : -L / 2 + (tb + .5f) * bw;
                bool c0 = ns ? Cn(-1, (int)sg) : Cn((int)sg, -1), c1 = ns ? Cn(1, (int)sg) : Cn((int)sg, 1);
                for (int b = 0; b < nb; b++)
                {
                    float u0 = -L / 2 + b * bw, u1 = u0 + bw; if (!Own(x, F.P((u0 + u1) / 2, D / 2))) continue;
                    StandBay(x, F, u0, u1, P, b == tb, b == 0 && !c0, b == nb - 1 && !c1, k, wl); FacadeBay(x, F, u0, u1, D + .6f, H[q] + 4, k, b == tb, b % 3 == 1);
                }
                // köşe kulelerinin bu yöne bakan cephesi
                float W = (ns ? dx : dz) + .6f, wb = W / Mathf.Max(1, Mathf.RoundToInt(W / 7));
                foreach (int e in new[] { -1, 1 })
                    if (e < 0 ? c0 : c1)
                        for (float a = 0; a < W - .1f; a += wb)
                        {
                            float u0 = e < 0 ? -L / 2 - a - wb : L / 2 + a; if (!Own(x, F.P(u0 + wb / 2, D / 2))) continue;
                            FacadeBay(x, F, u0, u0 + wb, D + .6f, CornerTop(H, ns ? e : (int)sg, ns ? (int)sg : e), k, false, false);
                        }
            }
            foreach (int sz in new[] { -1, 1 })
                foreach (int sx in new[] { -1, 1 })
                {
                    float x0 = cx + sx * PLX, z0 = cz + sz * PLZ, x1 = x0 + sx * (dx + .6f), z1 = z0 + sz * (dz + .6f); if (!Cn(sx, sz) || !Own(x, (x0 + x1) / 2, (z0 + z1) / 2)) continue;
                    float h = CornerTop(H, sx, sz);
                    BoxMM(x.S, x0, .25f, z0, x1, h, z1, k.wall); BoxMM(x.S, x0, h, z0, x1 + sx * .3f, h + .45f, z1 + sz * .3f, k.roof);
                    BoxMM(x.S, x0 - sx * .05f, h - 3.4f, z0 - sz * .05f, x1 - sx, h - 1, z1 - sz, cGlassB);   // sahaya bakan kontrol odası camı
                    x.cols.Add(Col.AABB(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1), h));
                }
            stadFloors[s.key] = fl; Field105(x, s, PLX, PLZ);
        }
        static float CornerTop(float[] H, int sx, int sz) => Mathf.Min(H[sz < 0 ? 0 : 1], H[sx < 0 ? 2 : 3]) + 4;

        /// <summary>105 × 68 m saha ve kenar payı (ortadaki blok kurar); lx = 0: yalnız saha.</summary>
        static void Field105(Ctx x, Site s, float lx, float lz)
        {
            if (!Own(x, s.Cx, s.Cz)) return;
            if (lx > 0) x.S.Box(s.Cx - lx, .25f, s.Cz - lz, s.Cx + lx, .34f, s.Cz + lz, cRunoff);
            Pitch(x.S, s.Cx, s.Cz, 111.8f, 74);   // çizgiler 105 × ~68: çim payı 3,4 m
            // yedek kulübeleri (batı-doğu ekseninde orta çizginin iki yanı, güney kenarı)
            foreach (int e in new[] { -1, 1 })
            {
                float px = s.Cx + e * 14, pz = s.Cz + 35.4f; x.S.Box(px - 4, .41f, pz, px + 4, 2.4f, pz + .15f, cGlassB); x.S.Box(px - 4, 2.4f, pz - 1.4f, px + 4, 2.5f, pz + .15f, cRoofGlass);
                x.S.Box(px - 3.8f, .41f, pz - .6f, px + 3.8f, .85f, pz - .1f, cDarkS); x.cols.Add(Col.AABB(px - 4, pz - .6f, px + 4, pz + .15f, 2.4f));
            }
        }

        // ---------- kase stad ----------
        /// <summary>Elips kase: r dış yarıçap (x), sz z ölçeği, rp saha kenarı yarıçapı, H tribün üstü. gates: tünellerin açıları (derece, 0 = doğu, 90 = güney).</summary>
        static void Bowl(Ctx x, Site s, float r, float sz, float rp, float H, Skin sk, int[] gates, int N = 128)
        {
            float cx = s.Cx, cz = s.Cz, dth = 2 * Mathf.PI / N, rw = r - .6f, W = H + 4; Color seat = sk.seat, seat2 = sk.seat2, outer = sk.wall, roof = sk.roof;
            var S = x.S; var P = new Prof(rw - rp, H); var gate = new bool[N]; foreach (int g in gates) gate[Mathf.RoundToInt(g / 360f * N) % N] = true;
            Vector2 E(float th, float rho) => new Vector2(cx + rho * Mathf.Cos(th), cz + rho * sz * Mathf.Sin(th));
            Vector3 Rad(float th) => new Vector3(Mathf.Cos(th) * sz, 0, Mathf.Sin(th)).normalized;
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
            float rl = rp + P.DL, ru = rp + P.du, fb = rp + P.FirstBridge * P.rd, ri = rp + P.D * .22f; stadFloors[s.key] = new BowlFloor { cx = cx, cz = cz, sz = sz, rp = rp, P = P, gate = gate, N = N };
            for (int k = 0; k < N; k++)
            {
                float a = (k - .5f) * dth, b = a + dth, m = k * dth; if (!Own(x, E(m, (rp + r) / 2))) continue; bool gt = gate[k];
                float sa = a + dth * (k % 2 == 0 ? .2f : 0);   // iki dilimde bir merdiven koridoru
                if (!gt) { Ring(S, a, b, rp - .15f, rp, .25f, 1.15f, cDarkS); Wall(S, a, b, rp - .17f, .55f, .95f, Bright(seat), true); }
                for (int i = 0; i < P.n; i++)
                {
                    float r0 = rp + i * P.rd, r1 = r0 + P.rd, y = .9f + i * P.rise, yp = i == 0 ? .25f : y - P.rise; var c = (i * sk.T / P.n) % 2 == 0 ? seat : seat2; bool br = y > TUN_H + .4f;
                    if (gt) { float ye = br ? TUN_H : y; End(S, a, r0, r1, .25f, ye, cConc, 1); End(S, b, r0, r1, .25f, ye, cConc, -1); if (!br) continue; if (r0 <= fb + .01f) yp = TUN_H; }
                    Ring(S, a, b, r0, r1, yp, y, cConc); Ring(S, sa, b, r0 + P.rd * .45f, r0 + P.rd * .85f, y + .1f, y + .42f, c);
                    if (sa > a) Ring(S, a, sa, r0 + P.rd * .5f, r1, y, y + P.rise * .5f, cConc2);
                }
                if (gt)
                {
                    Top(S, a, b, rp - .2f, r + 1.5f, .3f, cConc2); Bot(S, a, b, fb, r, TUN_H, cSoffit);
                    End(S, a, rl, r, .25f, TUN_H + .3f, cConc, 1); End(S, b, rl, r, .25f, TUN_H + .3f, cConc, -1);
                }
                // loca camları, üst kat
                Wall(S, a, b, rl, P.lowTop, P.sy, outer, true); Wall(S, a, b, rl - .05f, P.lowTop + .5f, P.sy - .1f, cGlassB, true);
                Bot(S, a, b, ru - .15f, rl, P.sy, cSoffit); Ring(S, a, b, ru - .15f, ru, P.sy, P.sy + 1.25f, outer); Wall(S, a, b, ru - .17f, P.sy + .35f, P.sy + .8f, Bright(seat2), true);
                for (int i = 0; i < P.m; i++)
                {
                    float r0 = ru + i * P.urd, r1 = r0 + P.urd, y = P.Up(i); var c = (i * sk.T / P.m) % 2 == 0 ? seat : seat2;
                    Ring(S, a, b, r0, r1, i == 0 ? P.sy + .3f : y - P.urise, y, cConc); Ring(S, sa, b, r0 + P.urd * .45f, r0 + P.urd * .85f, y + .1f, y + .42f, c);
                    if (sa > a) Ring(S, a, sa, r0 + P.urd * .5f, r1, y, y + P.urise * .5f, cConc2);
                }
                // dış duvar: zemin katı (kapılar), cam şeritler, kaburga, renk bandı
                float y0 = gt ? TUN_H + .3f : .25f; Ring(S, a, b, rw, r, y0, W, outer, true, true, false);
                for (float y = 5.4f; y + 2.6f < W - 5; y += 5.2f) { Wall(S, a, b, r + .06f, y, y + 2.6f, cGlassB, false); Ring(S, a, b, r, r + .25f, y - .3f, y, Mul(outer, .82f), false, true, true, true); }
                Ring(S, a - .1f * dth, a + .1f * dth, r, r + .4f, .25f, W - .3f, sk.pil, false, true, true, false, true);
                Ring(S, a, b, r, r + .3f, W - 3.4f, W - 1.6f, sk.band, false, true, true, true);
                if (gt) Ring(S, a, b, r, r + 1.6f, TUN_H + .3f, TUN_H + .8f, sk.band, false, true, true, true);
                else if (k % 4 == 2) { Wall(S, a + dth * .15f, b - dth * .15f, r + .08f, .25f, 3, cDarkS, false); Ring(S, a + dth * .1f, b - dth * .1f, r, r + 1.1f, 3.1f, 3.35f, sk.band, false, true, true, true, true); }
                else Wall(S, a + dth * .12f, b - dth * .12f, r + .06f, 1.2f, 3.2f, cGlassB, false);
                // çatı halkası: alt yüzü, iç kenarda kiriş ve projektör şeridi, üstte kaburgalar
                Ring(S, a, b, ri, r + .4f, W, W + .5f, roof, true, true); Bot(S, a, b, ri, r + .4f, W, Mul(roof, .72f));
                Ring(S, a, b, ri, ri + .6f, W - .9f, W, cDarkS, true, true, false, true); Ring(x.bulb, a + .05f * dth, b - .05f * dth, ri + .1f, ri + .5f, W - 1.15f, W - .9f, cLamp, true, false, false, true);
                Top(S, a, b, ri + .6f, ri + P.D * .22f, W + .52f, cRoofGlass);
                Ring(S, a - .03f * dth, a + .03f * dth, ri, r + .4f, W + .5f, W + (k % 4 == 0 ? 2 : 1.1f), Mul(roof, .85f), true, true, true, false, true);
                if (k % 2 == 0) Ring(S, a - .03f * dth, a + .03f * dth, ri + .6f, rw, W - .9f, W, Mul(roof, .6f), false, false, false, true, true);
                // çarpışma: hizmet hacmi ve dış duvar; tünelde bariyer
                if (!gt)
                {
                    Vector2 q0 = E(a, (rl + r) / 2), q1 = E(b, (rl + r) / 2), t = q1 - q0, c0 = E(m, (rl + r) / 2); float hd = (E(m, r) - E(m, rl)).magnitude / 2;
                    x.cols.Add(Col.OBB(c0.x, c0.y, t.magnitude / 2 + .05f, hd, Mathf.Atan2(-t.y, t.x), W));
                }
                else
                    foreach (float o in new[] { -1.7f, 0, 1.7f })
                    {
                        var q = E(m + o / r, r + 1);
                        S.Cyl(q.x, .25f, q.y, .14f, 1, .14f, cDarkS, 8); S.Ball(q.x, 1.25f, q.y, .15f, Bright(seat)); x.cols.Add(Col.Circle(q.x, q.y, .16f, 1.2f));
                    }
            }
            if (Own(x, cx, cz))
            {
                var poly = new List<Vector2>(); for (int k = 0; k < N; k++) poly.Add(E(-(k + .5f) * dth, rp + .05f));
                S.Slab(poly, .25f, .34f, cRunoff);
            }
            Field105(x, s, 0, 0);
        }

        // ---------- stadlar ----------
        static float[] H4(float h) => new[] { h, h, h, h };
        /// <summary>Tabela: yerini kapsayan blok kurar.</summary>
        static void Sg(Ctx x, string t, Color bg, Color fg, float px, float y, float pz, float ry, float w, float h) { if (Own(x, px, pz)) Sign.Make(x.go, t, bg, fg, px, y, pz, ry, w, h, 0); }
        /// <summary>Dört cephede ad tabelaları: n/s/w/e (null: yok). ex/ez: dış yüzün merkezden uzaklığı.</summary>
        static void Names(Ctx x, Site s, float ex, float ez, float y, float h, Color bg, Color fg, string n, string so, string w, string e)
        {
            float L(string t) => Mathf.Max(h * 2.4f, t.Length * h * .52f + h);
            if (n != null) Sg(x, n, bg, fg, s.Cx, y, s.Cz - ez, Mathf.PI, L(n), h); if (so != null) Sg(x, so, bg, fg, s.Cx, y, s.Cz + ez, 0, L(so), h);
            if (w != null) Sg(x, w, bg, fg, s.Cx - ex, y, s.Cz, -Mathf.PI / 2, L(w), h); if (e != null) Sg(x, e, bg, fg, s.Cx + ex, y, s.Cz, Mathf.PI / 2, L(e), h);
        }
        /// <summary>Köşe projektör direği: kafes direk, üstte lamba tablası sahaya bakar.</summary>
        static void Pylon(Ctx x, Site s, float px, float pz, float h)
        {
            if (!Own(x, px, pz)) return; var d = (new Vector2(s.Cx - px, s.Cz - pz)).normalized; var t = new Vector2(-d.y, d.x); float ry = Mathf.Atan2(-t.y, t.x);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) StBeam(x.S, new Vector3(px + a * 1.1f, .25f, pz + b * 1.1f), new Vector3(px + a * .4f, h, pz + b * .4f), .12f, cDarkS);
            for (float y = 3; y < h - 2; y += 3.5f) { float w = 1.1f - .7f * y / h; StBeam(x.S, new Vector3(px - w, y, pz - w), new Vector3(px + w, y + 1.6f, pz + w), .06f, cDarkS); StBeam(x.S, new Vector3(px + w, y, pz - w), new Vector3(px - w, y + 1.6f, pz + w), .06f, cDarkS); }
            x.S.OBox(px, pz, 6, .4f, ry, h, h + 4, cDarkS);
            for (int r = 0; r < 3; r++) for (int c = -2; c <= 2; c++) x.bulb.OBox(px + d.x * .25f + t.x * c * 1.15f, pz + d.y * .25f + t.y * c * 1.15f, .8f, .2f, ry, h + .5f + r * 1.2f, h + 1.3f + r * 1.2f, cLamp);
            x.cols.Add(Col.AABB(px - 1.3f, pz - 1.3f, px + 1.3f, pz + 1.3f, h));
        }
        static void StBeam(Geo g, Vector3 a, Vector3 b, float r, Color c)
        {
            var ax = (b - a).normalized; var up = Mathf.Abs(ax.y) > .9f ? Vector3.right : Vector3.up; var s1 = Vector3.Cross(ax, up).normalized * r; var s2 = Vector3.Cross(ax, s1).normalized * r;
            Vector3[] o = { s1 + s2, s1 - s2, -s1 - s2, -s1 + s2 };
            for (int k = 0; k < 4; k++) { var p = o[k]; var q = o[(k + 1) & 3]; Face(g, a + q, a + p, b + p, b + q, c, p + q); }
        }

        /// <summary>Stad alanındaki bloğun payı: zemin ve gövde dilimi.</summary>
        static void StadiumBuild(Ctx x, Site s)
        {
            float cx = s.Cx, cz = s.Cz; var S = x.S; Color wt = C(0xf4f6f8), dk = C(0x2b2f36); SiteGround(x, s);
            Skin Sk(int seat, int seat2, int wall, int roof, int pil, int band, int T = 6) => new Skin { seat = C(seat), seat2 = C(seat2), wall = C(wall), roof = C(roof), pil = C(pil), band = C(band), T = T };
            switch (s.key)
            {
                case "wembley":
                {
                    Bowl(x, s, 140, .8f, 80, 42, Sk(0xc8102e, 0xa30d25, 0xe6e9ec, 0xf4f6f8, 0xcfd4d8, 0xc8102e), new[] { 0, 45, 90, 135, 180, 225, 270, 315 }, 144);
                    Names(x, s, 141, 113, 27, 5, wt, C(0x1d3d8f), null, "WEMBLEY STADIUM", "WEMBLEY STADIUM", "WEMBLEY STADIUM");
                    // güneyde Bobby Moore heykeli
                    float hx = cx + 14, hz = cz + 116; if (Own(x, hx, hz)) { var bz = C(0x6b5a3a); S.Box(hx - 1, .25f, hz - 1, hx + 1, 2.4f, hz + 1, cStone); S.Cyl(hx, 2.4f, hz, .4f, 1.7f, .32f, bz, 10); S.Ball(hx, 4.4f, hz, .28f, bz); x.cols.Add(Col.AABB(hx - 1, hz - 1, hx + 1, hz + 1, 4)); }
                    return;
                }
                case "emirates":
                    Bowl(x, s, 114, .74f, 74, 28, Sk(0xc8102e, 0xb00f28, 0xe9eef2, 0xf4f6f8, 0xc3cbd2, 0xc8102e), new[] { 0, 90, 180, 270 });
                    Names(x, s, 115, 85.4f, 18.5f, 4.4f, C(0xc8102e), wt, "ARSENAL", "EMIRATES STADIUM", "ARSENAL", "ARSENAL"); return;
                case "olympic":
                {
                    Bowl(x, s, 114, .74f, 76, 24, Sk(0x7a263a, 0x1bb1e7, 0xdfe3e6, 0xffffff, 0xb9c1c8, 0x7a263a, 4), new[] { 0, 90, 180, 270 });
                    Names(x, s, 115, 85.4f, 13.6f, 4, C(0x7a263a), wt, "LONDON STADIUM", "WEST HAM UNITED", "LONDON STADIUM", "WEST HAM UNITED");
                    for (int k = 0; k < 14; k++)
                    {   // çatının iç kenarında üçgen projektör kafesleri
                        float a = (k + .5f) / 14 * 2 * Mathf.PI, da = .07f; Vector3 Q(float th, float rho, float y) => new Vector3(cx + Mathf.Cos(th) * rho, y, cz + Mathf.Sin(th) * rho * .74f);
                        var tp = Q(a, 88, 45); if (!Own(x, tp.x, tp.z)) continue; Vector3 l = Q(a - da, 92, 28.5f), r = Q(a + da, 92, 28.5f), bk = Q(a, 104, 28.5f);
                        foreach (var q in new[] { l, r, bk }) StBeam(S, q, tp, .28f, wt); StBeam(S, l, r, .2f, wt); StBeam(S, Vector3.Lerp(l, tp, .55f), Vector3.Lerp(r, tp, .55f), .2f, wt); StBeam(x.bulb, Vector3.Lerp(l, tp, .75f), Vector3.Lerp(r, tp, .75f), .5f, cLamp);
                    }
                    return;
                }
                case "spurs":
                {
                    Bowl(x, s, 114, .74f, 74, 31, Sk(0x132257, 0x1d3180, 0xc9ced4, 0xf4f6f8, 0x9aa3ac, 0x132257), new[] { 0, 90, 180, 270 });
                    Names(x, s, 115, 85.4f, 21.5f, 4.4f, C(0x132257), wt, "TOTTENHAM", "TOTTENHAM HOTSPUR", "TOTTENHAM", "TOTTENHAM");
                    float bz = cz + 65; if (!Own(x, cx, bz)) return; var gd = C(0xd4af37);   // güney çatısında altın horoz, topun üstünde
                    S.Cyl(cx, 35.4f, bz, .5f, 1.6f, .5f, gd, 10); S.Ball(cx, 38.6f, bz, 2, gd); foreach (float o in new[] { -.6f, .6f }) StBeam(S, new Vector3(cx + o, 40.2f, bz), new Vector3(cx + o, 41.8f, bz), .15f, gd);
                    S.Ball(cx, 43.2f, bz, 1.7f, gd); S.Ball(cx, 45.4f, bz + 1.5f, .85f, gd); StBeam(S, new Vector3(cx, 43.6f, bz + .6f), new Vector3(cx, 45.2f, bz + 1.4f), .55f, gd);
                    StBeam(S, new Vector3(cx, 45.3f, bz + 2.1f), new Vector3(cx, 45.1f, bz + 3), .16f, gd); foreach (float o in new[] { -.5f, 0, .5f }) StBeam(S, new Vector3(cx, 43.4f, bz - 1), new Vector3(cx + o, 46.4f, bz - 2.8f), .3f, gd);
                    return;
                }
                case "stamford":
                    RectStad(x, s, 25, 25, new[] { 20f, 20, 24, 20 }, Sk(0x034694, 0x0a56b0, 0x22356b, 0xd9dde2, 0x3b5490, 0x034694));
                    Names(x, s, 82.4f, 63.4f, 17, 3.6f, C(0x034694), wt, "CHELSEA FC", "STAMFORD BRIDGE", "STAMFORD BRIDGE", "CHELSEA FC"); return;
                case "craven":
                {   // tuğla Johnny Haynes tribünü (kuzey), KD köşesinde beyaz Cottage
                    Color cw = C(0xe8e4da), br = C(0x9c4a32); var k = Sk(0x1c1c1c, 0xf2f2f2, 0xe8e4da, 0xcfd4d8, 0xd4cfc2, 0x1c1c1c, 4);
                    RectStad(x, s, 22, 13, new[] { 11f, 13, 11, 11 }, k, new[] { br, cw, cw, cw }, new[] { true, false, true, true });
                    Names(x, s, 79.4f, 51.4f, 10.4f, 2.4f, C(0x111111), wt, "FULHAM FC", "CRAVEN COTTAGE", "FULHAM FC", "CRAVEN COTTAGE");
                    float hx = cx + PLX + 9, hz = cz - PLZ - 6.5f; if (!Own(x, hx, hz)) return;
                    S.Box(hx - 5, .25f, hz - 4, hx + 5, 7.6f, hz + 4, wt); S.Gable(hx, hz, 10, 8, 0, 7.6f, 11, C(0x3e4449), wt);
                    S.Box(hx - 5.1f, 3.8f, hz + 4, hx + 5.1f, 4, hz + 5.4f, dk); S.Box(hx - 5.1f, 4, hz + 5.3f, hx + 5.1f, 5, hz + 5.4f, wt);   // sahaya bakan balkon
                    foreach (float o in new[] { -4.9f, -1.7f, 1.7f, 4.9f }) S.Box(hx + o - .1f, .25f, hz + 5.2f, hx + o + .1f, 3.8f, hz + 5.4f, wt);
                    foreach (float y in new[] { 1.2f, 4.9f }) foreach (float o in new[] { -3.4f, 0, 3.4f }) foreach (int e in new[] { -1, 1 }) S.Box(hx + o - .6f, y, hz + e * 4.03f - .03f, hx + o + .6f, y + 1.6f, hz + e * 4.03f + .03f, C(0x3a4a5a));
                    S.Box(hx - 3.6f, 8, hz - .6f, hx - 2.8f, 12.4f, hz + .2f, br); x.cols.Add(Col.AABB(hx - 5, hz - 4, hx + 5, hz + 5.4f, 11)); return;
                }
                case "loftus":     // mavi-beyaz çemberler, dört projektör direği
                {
                    float[] H = { 13, 13, 13, 14 }; RectStad(x, s, 14, 13, H, Sk(0x1d5ba4, 0xf4f6f8, 0x1a4c8c, 0xd6dade, 0x1a4c8c, 0xf4f6f8));
                    Hoops(x, s, 14, 13, wt, 4.1f, 8.9f); Names(x, s, 71.6f, 51.6f, 11.6f, 2.6f, C(0x1d5ba4), wt, "QUEENS PARK RANGERS", "LOFTUS ROAD", "QPR", "QPR");
                    foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Pylon(x, s, cx + a * 74, cz + b * 47, 26); return;
                }
                case "den":
                    RectStad(x, s, 22, 13, H4(13.5f), Sk(0x0b2a5c, 0x16407f, 0x9aa1a9, 0xcfd4d8, 0x1c2a44, 0x0b2a5c, 5), new[] { C(0x1c2a44), C(0x1c2a44), C(0x9aa1a9), C(0x1c2a44) }, new[] { false, false, false, false });
                    Names(x, s, 79.4f, 51.4f, 11.8f, 2.6f, C(0x0b2a5c), wt, "MILLWALL FC", "THE DEN", "MILLWALL", "THE DEN"); return;
                case "selhurst":   // güneyde yüksek Holmesdale tribünü
                    RectStad(x, s, 20, 13, new[] { 10f, 17, 11, 12 }, Sk(0xc8102e, 0x1b458f, 0x2b2f36, 0xcfd4d8, 0x1b458f, 0xc8102e, 5), new[] { dk, C(0x1b458f), dk, C(0xe8e4da) }, new[] { false, true, true, true });
                    Names(x, s, 77.4f, 51.4f, 9.6f, 2.6f, C(0x1b458f), wt, "CRYSTAL PALACE FC", "SELHURST PARK", "CRYSTAL PALACE FC", "SELHURST PARK"); return;
                case "brentford":  // gümüş kaplama, kırmızı dikey şeritler, köşeleri kapalı çatı
                    RectStad(x, s, 18, 13, new[] { 13f, 13, 13, 15 }, Sk(0xe30613, 0xf4f4f4, 0xc9ced3, 0xf0f2f4, 0xe30613, 0xe30613, 5));
                    Names(x, s, 75.4f, 51.4f, 11.4f, 2.6f, C(0x111111), wt, "BRENTFORD COMMUNITY STADIUM", "BRENTFORD FC", "BRENTFORD FC", "BRENTFORD FC"); return;
                case "valley":     // iki katlı yüksek kuzey, batı, doğu; alçak tek katlı Jimmy Seed (güney) tribünü
                    RectStad(x, s, 24, 20, new[] { 17f, 10, 19, 17 }, Sk(0xd4021d, 0xb00018, 0xe9e6e1, 0xf2f4f6, 0xd4021d, 0xd4021d), null, new[] { true, true, false, false });
                    Names(x, s, 81.4f, 58.4f, 13, 3.2f, C(0xd4021d), Color.white, "CHARLTON ATHLETIC FC", null, "THE VALLEY", "CHARLTON ATHLETIC"); Names(x, s, 81.4f, 58.4f, 8.2f, 2.4f, C(0xd4021d), Color.white, null, "CHARLTON ATHLETIC", null, null); return;
                case "brisbane":
                {   // dört ayrı alçak tribün, köşelerinde apartmanlar (stadın simgesi)
                    RectStad(x, s, 14, 13, new[] { 8f, 8, 12, 7 }, Sk(0xd9001b, 0xf2f2f2, 0xc9ced3, 0xdfe3e7, 0xb4bac0, 0xd9001b, 5), new[] { C(0xc9ced3), C(0xc9ced3), C(0x8f1d24), C(0xc9ced3) }, new[] { false, false, false, false });
                    Names(x, s, 71.6f, 51.6f, 7.4f, 2.2f, C(0xd9001b), Color.white, "LEYTON ORIENT", "LEYTON ORIENT", "BRISBANE ROAD", "LEYTON ORIENT FC");
                    int n = 0;
                    foreach (int e in new[] { -1, 1 }) foreach (int d in new[] { -1, 1 })
                        {
                            float fh = 19.45f + n % 2 * 3.2f, xa = cx + d * (PLX + 1), xb = cx + d * (PLX + 15), za = cz + e * (PLZ + 1), zb = cz + e * (PLZ + 13.6f); var c = C(n == 0 || n == 3 ? 0xb5654a : 0xd9cdb4); n++;
                            if (!Own(x, (xa + xb) / 2, (za + zb) / 2)) continue; BoxMM(x.W, xa, .25f, za, xb, fh, zb, c); BoxMM(S, xa - d * .2f, fh, za - e * .2f, xb + d * .2f, fh + .6f, zb + e * .2f, dk);
                            for (float y = 6.7f; y < fh - 1.5f; y += 3.2f) { BoxMM(S, xa, y, za, xb, y + .15f, za - e * 1.2f, C(0xe8e8e8)); BoxMM(S, xa, y + .15f, za - e * 1.12f, xb, y + 1.1f, za - e * 1.2f, C(0x9aa3ab)); }
                            x.cols.Add(Col.AABB(Mathf.Min(xa, xb), Mathf.Min(za, zb), Mathf.Max(xa, xb), Mathf.Max(za, zb), fh));
                        }
                    return;
                }
            }
        }
        /// <summary>Dört cepheyi dolanan yatay bantlar (köşeler kapalıyken); her blok kendi hücresindeki parçayı çizer.</summary>
        static void Hoops(Ctx x, Site s, float dx, float dz, Color c, params float[] ys)
        {
            float ex = PLX + dx + .6f, ez = PLZ + dz + .6f, a = Mathf.Max(x.i * B, s.Cx - ex), b = Mathf.Min((x.i + 1) * B, s.Cx + ex), p = Mathf.Max(x.j * B, s.Cz - ez), q = Mathf.Min((x.j + 1) * B, s.Cz + ez);
            foreach (float y in ys) foreach (int e in new[] { -1, 1 })
                {
                    if (a < b && Mathf.FloorToInt((s.Cz + e * ez) / B) == x.j) BoxMM(x.S, a, y, s.Cz + e * ez, b, y + .9f, s.Cz + e * (ez + .4f), c);
                    if (p < q && Mathf.FloorToInt((s.Cx + e * ex) / B) == x.i) BoxMM(x.S, s.Cx + e * ex, y, p, s.Cx + e * (ex + .4f), y + .9f, q, c);
                }
        }
    }
}
