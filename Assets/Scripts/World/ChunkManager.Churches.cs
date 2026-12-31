using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Kiliseler (Unity'ye özel): Westminster Cathedral, Southwark Cathedral, Christ Church Spitalfields, St Luke's Chelsea.
    /// Ölçüler gerçek metredir (plan: OpenStreetMap bina izi; yükseklik: yayımlanmış ölçüler) ve dördü de aynı CHK oranıyla kurulur;
    /// böylece hem kendi içlerinde hem birbirlerine göre gerçek oranda kalırlar. Yerel çerçeve: u ön cepheden arkaya, v (cepheye bakana göre) sağa.
    /// İlk üçü yan yana iki bloğa yayılır; aradaki sokak zaten trafiğe kapalıdır (mews yerine düz zemin). St Luke's Chelsea'nin organik bölgesindedir.
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>Ortak ölçek: en geniş kilise (Westminster Cathedral, 47 m) 50 m'lik blok şeridine kaldırım bırakarak sığsın.</summary>
        public const float CHK = .92f;

        /// <summary>i, j batıdaki blok (pair: i+1 de); ox: ön cephenin x'i, oz: eksenin z'si, d: ön cepheden arkaya x yönü; len, hw: gerçek boy ve yarı en.</summary>
        public sealed class Church
        {
            public string key, name; public int i, j, d; public bool pair, stone; public float ox, oz, len, hw; public Color ground;
            public float X0 => Mathf.Min(ox, ox + d * len * CHK); public float X1 => Mathf.Max(ox, ox + d * len * CHK);
            public float Z0 => oz - hw * CHK; public float Z1 => oz + hw * CHK;
            public bool Hit(float x, float z, float m) => x > X0 - m && x < X1 + m && z > Z0 - m && z < Z1 + m;
            /// <summary>Kilise dikdörtgenine uzaklık (eksi: içeride).</summary>
            public float D(float x, float z) => Mathf.Max(Mathf.Max(X0 - x, x - X1), Mathf.Max(Z0 - z, z - Z1));
        }
        public static readonly Church[] CHURCHES = {
            new Church { key = "xwcath", name = "Westminster Cathedral", i = -9, j = 3, pair = true, stone = true, d = -1, ox = -461.3f, oz = 224, len = 110.2f, hw = 23.6f },
            new Church { key = "xswark", name = "Southwark Cathedral", i = 3, j = 10, pair = true, d = 1, ox = 218.5f, oz = 672, len = 81.6f, hw = 20 },
            new Church { key = "xspital", name = "Christ Church Spitalfields", i = 9, j = -4, pair = true, d = 1, ox = 590, oz = -224, len = 61.4f, hw = 11.7f } };
        /// <summary>Sydney Street'in doğusu, Cale Street'in güneyi (gerçek yeri).</summary>
        public static readonly Church LUKE = new Church { key = "luke", name = "St Luke's Church", i = -13, j = 6, d = 1, ox = -818, oz = 402.3f, len = 56.1f, hw = 10.4f };

        static readonly HashSet<(int, int)> churchMid = new HashSet<(int, int)>(), churchBlk = new HashSet<(int, int)>();
        /// <summary>V(I, j) sokağı iki bloğa yayılan bir kilisenin altında mı.</summary>
        public static bool ChurchV(int I, int j) => churchMid.Contains((I, j));
        /// <summary>İki bloğa yayılan kilisenin bloğu mu (yayalar blok çevresini dolaşamaz; dış kaldırımda yürürler).</summary>
        public static bool ChurchBlock(int i, int j) => churchBlk.Contains((i, j));

        static void RegisterChurches()
        {
            foreach (var c in CHURCHES)
            {
                bool Ok(int i) { var f = GetBlockInfo(i, c.j); return (f.kind == BlockKind.Normal || f.kind == BlockKind.Ave && !f.shore) && f.shop == null && Metro.CutsAt(i, c.j) == null; }
                if (!Ok(c.i) || !Ok(c.i + 1) || !Net.VRem(c.i + 1, c.j) || Net.RailV(c.i + 1, c.j)) { Debug.LogWarning($"[AsfaltSehir] {c.name} atlandı: blok {c.i},{c.j} ya da doğusu uygun değil"); continue; }
                LM[(c.i, c.j)] = c.key; LM[(c.i + 1, c.j)] = c.key; churchMid.Add((c.i + 1, c.j)); churchBlk.Add((c.i, c.j)); churchBlk.Add((c.i + 1, c.j));
                ExtraLabels.Add(new Landmarks.Label { name = c.name, x = (c.X0 + c.X1) / 2, z = c.oz });
            }
            if (StreetZone.On) ExtraLabels.Add(new Landmarks.Label { name = LUKE.name, x = (LUKE.X0 + LUKE.X1) / 2, z = LUKE.oz });
        }

        static Church ChurchOf(string key) { foreach (var c in CHURCHES) if (c.key == key) return c; return null; }

        static bool ChurchExtra(Ctx x, string key)
        {
            var c = ChurchOf(key); if (c == null) return false; bool west = x.i == c.i;
            // iki bloğun ve aradaki kapalı sokağın ortak zemini
            float gx0 = west ? x.ax : x.x0 - RW, gx1 = west ? x.x0 + x.w + RW : x.ax + x.A;
            x.S.Box(gx0, .24f, x.az, gx1, .3f, x.az + x.A, c.stone ? cPave : cGrass);
            var g = new CB(x, c, west);
            switch (key) { case "xwcath": WestminsterCathedral(g); break; case "xswark": SouthwarkCathedral(g); break; default: ChristChurch(g); break; }
            // avluda ağaçlar
            if (!c.stone)
                foreach (float tz in new[] { x.az + 2.5f, x.az + x.A - 2.5f }) for (float tx = x.ax + 4; tx < x.ax + x.A; tx += 9)
                    { bool free = c.D(tx, tz) > 2.6f; foreach (var q in x.cols) if (q.Contains(tx, tz, 2)) free = false; if (free) SolidTree(x, tx, .3f, tz, .75f + .25f * Geo.TH(tx, tz, 990)); }
            return true;
        }

        // ---------- St Luke's: organik bölgede yer açma (ChunkManager.Zone.cs, Arch.cs) ----------
        const float LUKEM = 1.4f;
        /// <summary>Eski üreticinin St Luke's alanına giren binası.</summary>
        static bool LukeHit(Col o) => Col.ObbHit(o, Col.AABB(LUKE.X0, LUKE.Z0, LUKE.X1, LUKE.Z1, 1), LUKEM);
        static bool LukeNear(int i, int j) => StreetZone.On && j == LUKE.j && (i == LUKE.i || i == LUKE.i + 1);
        static void LukeBlock(Ctx x) { if (LukeNear(x.i, x.j)) StLuke(new CB(x, LUKE, x.i == LUKE.i)); }

        // =====================================================================
        //  kurucu: gerçek metre → şehir
        // =====================================================================
        /// <summary>Çizim yalnız batı bloğunda yapılır; çarpışma kutuları blok sınırından bölünüp iki bloğa dağıtılır.</summary>
        sealed class CB
        {
            public readonly Ctx x; public readonly Church c; public readonly bool draw; readonly float bx;
            public CB(Ctx x, Church c, bool draw) { this.x = x; this.c = c; this.draw = draw; bx = x.i * B; }
            public float X(float u) => c.ox + c.d * u * CHK; public float Z(float v) => c.oz + c.d * v * CHK; public static float Y(float y) => .28f + y * CHK;
            public Vector3 P(float u, float v, float y) => new Vector3(X(u), Y(y), Z(v));
            /// <summary>Yerel yön (u, v) → şehir.</summary>
            Vector3 Dir(float u, float v) => new Vector3(c.d * u, 0, c.d * v);

            public void Box(float u0, float u1, float v0, float v1, float y0, float y1, Color k)
            {
                if (!draw) return; x.S.Box(Mathf.Min(X(u0), X(u1)), Y(y0), Mathf.Min(Z(v0), Z(v1)), Mathf.Max(X(u0), X(u1)), Y(y1), Mathf.Max(Z(v0), Z(v1)), k);
                if (y0 > 2) Quad(P(u0, v0, y0), P(u1, v0, y0), P(u1, v1, y0), P(u0, v1, y0), 0, -1, 0, Mx(k, .75f));   // taşan silmenin altı (Geo.Box alt yüz çizmez)
            }
            public void Cyl(float u, float v, float y0, float r, float h, Color k, int seg = 12, float top = -1) { if (draw) x.S.Cyl(X(u), Y(y0), Z(v), r * CHK, h * CHK, r * CHK, k, seg, top); }
            public void Dome(float u, float v, float y, float r, float h, Color k, int seg = 20)
            {
                const int N = 6; for (int s = 0; s < N; s++)
                { float a0 = s * Mathf.PI / 2 / N, a1 = (s + 1) * Mathf.PI / 2 / N, r0 = r * Mathf.Cos(a0), r1 = r * Mathf.Cos(a1); Cyl(u, v, y + h * Mathf.Sin(a0), r0, h * (Mathf.Sin(a1) - Mathf.Sin(a0)), k, seg, r1 / r0); }
            }
            /// <summary>Beşik çatı; along: mahya u yönünde mi.</summary>
            public void Gable(float u0, float u1, float v0, float v1, float y0, float y1, Color roof, Color wall, bool along)
            {
                if (!draw) return; float cu = X((u0 + u1) / 2), cv = Z((v0 + v1) / 2), lu = (u1 - u0) * CHK, lv = (v1 - v0) * CHK;
                if (along) x.S.Gable(cu, cv, lu, lv, 0, Y(y0), Y(y1), roof, wall, true); else x.S.Gable(cu, cv, lv, lu, Mathf.PI / 2, Y(y0), Y(y1), roof, wall, true);
            }
            /// <summary>Dörtgen; yüzü (nu, ny, nv) tarafına bakar.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 e, Vector3 f, float nu, float ny, float nv, Color k)
            { if (!draw) return; var n = Dir(nu, nv); n.y = ny; if (Vector3.Dot(Vector3.Cross(b - a, e - a), n) < 0) x.S.QuadAuto(f, e, b, a, k); else x.S.QuadAuto(a, b, e, f, k); }
            /// <summary>Yan nef sundurma çatısı: dış kenar vo/yo, iç kenar vi/yi.</summary>
            public void Lean(float u0, float u1, float vo, float yo, float vi, float yi, Color k) => Quad(P(u0, vo, yo), P(u1, vo, yo), P(u1, vi, yi), P(u0, vi, yi), 0, 1, 0, k);
            /// <summary>Dört yüzlü sivri külah.</summary>
            public void Pyr(float u, float v, float y, float r, float h, Color k, int seg = 4)
            {
                if (!draw) return; var t = P(u, v, y + h);
                for (int s = 0; s < seg; s++)
                {
                    float a = (s + .5f) * 2 * Mathf.PI / seg, b = a + 2 * Mathf.PI / seg, q = r / Mathf.Cos(Mathf.PI / seg), m = (a + b) / 2;
                    Quad(P(u + Mathf.Cos(a) * q, v + Mathf.Sin(a) * q, y), P(u + Mathf.Cos(b) * q, v + Mathf.Sin(b) * q, y), t, t, Mathf.Cos(m), .3f, Mathf.Sin(m), k);
                }
            }
            /// <summary>Duvar yüzünde yarım daire kemerli pano: (u, v) taban ortası, (nu, nv) dış normal, w en, h kemer başlangıcına kadar boy, o yüzden çıkma (m).</summary>
            public void Arch(float u, float v, float y, float w, float h, int nu, int nv, float o, Color k)
            {
                if (!draw) return; Vector3 n = Dir(nu, nv), e = Vector3.Cross(Vector3.up, n), p = P(u, v, y) + n * o; float r = w / 2 * CHK, H = h * CHK;
                if (h > 0) x.S.QuadAuto(p - e * r, p + e * r, p + e * r + Vector3.up * H, p - e * r + Vector3.up * H, k);
                x.S.Fan(p + Vector3.up * H, e, Vector3.up, r, 12, n, k, 0, Mathf.PI);
            }
            /// <summary>Pervazlı kemerli açıklık.</summary>
            public void Win(float u, float v, float y, float w, float h, int nu, int nv, Color trim, Color dark, float t = .45f, float o = .05f)
            { Arch(u, v, y - t * .5f, w + 2 * t, h + t * .5f, nu, nv, o, trim); Arch(u, v, y, w, h, nu, nv, o + .05f, dark); }
            /// <summary>Dolu kütlenin çarpışması; bu bloğa düşen parçası eklenir.</summary>
            public void Col(float u0, float u1, float v0, float v1, float h, bool step = false)
            {
                float a = Mathf.Max(bx, Mathf.Min(X(u0), X(u1))), b = Mathf.Min(bx + B, Mathf.Max(X(u0), X(u1))); if (b - a < .02f) return;
                var q = AsfaltSehir.Col.AABB(a, Mathf.Min(Z(v0), Z(v1)), b, Mathf.Max(Z(v0), Z(v1)), Y(h)); q.step = step; x.cols.Add(q);
            }
            public void Post(float u, float v, float r, float h) { float px = X(u); if (px >= bx && px < bx + B) x.cols.Add(AsfaltSehir.Col.Circle(px, Z(v), r * CHK, Y(h))); }
            /// <summary>Çizim + çarpışma.</summary>
            public void Mass(float u0, float u1, float v0, float v1, float h, Color k) { Box(u0, u1, v0, v1, 0, h, k); Col(u0, u1, v0, v1, h); }
            /// <summary>Üstüne çıkılan basamak.</summary>
            public void Step(float u0, float u1, float v0, float v1, float h, Color k) { Box(u0, u1, v0, v1, 0, h, k); Col(u0, u1, v0, v1, h, true); }
            /// <summary>Gotik cephe işçiliği (Monuments.cs). f ön, b arka, l sol (−v), r sağ (+v) yüz.</summary>
            public void Gothic(float u0, float u1, float v0, float v1, float y0, float y1, int fl, float bay, Color k, bool f, bool b, bool l, bool r, float cor = 0)
            {
                if (!draw) return; bool p = c.d > 0; int s = ((p ? l : r) ? 1 : 0) | ((p ? r : l) ? 2 : 0) | ((p ? f : b) ? 4 : 0) | ((p ? b : f) ? 8 : 0);
                Around(x, Mathf.Min(X(u0), X(u1)), Mathf.Min(Z(v0), Z(v1)), Mathf.Max(X(u0), X(u1)), Mathf.Max(Z(v0), Z(v1)), y0 <= 0 ? .25f : Y(y0), Y(y1), fl, bay * CHK, k, true, s, cor * CHK);
            }
        }

        static readonly Color chDark = Ct.Hex(0x26262a), chLead = Ct.Hex(0x7d8a8c), chSlate = Ct.Hex(0x565c63), chDoor = Ct.Hex(0x4a3020), chGold = Ct.Hex(0xc9a24a);

        // =====================================================================
        //  Westminster Cathedral (J. F. Bentley, 1903): 110 × 47 m, çan kulesi haçla 87 m
        // =====================================================================
        static void WestminsterCathedral(CB g)
        {
            Color brick = C("#a5503c"), stone = C("#e6dac2"), dome = C("#9aa39c"), green = C("#6f9488");
            // tuğla kütle + yatay taş kuşaklar (yapının imzası)
            void Str(float u0, float u1, float v0, float v1, float y0, float y1, float step = 2.4f, float band = .7f)
            {
                g.Box(u0, u1, v0, v1, y0, y1, brick);
                for (float y = Mathf.Ceil((y0 + .4f) / step) * step; y < y1 - band; y += step) g.Box(u0 - .07f, u1 + .07f, v0 - .07f, v1 + .07f, y, y + band, stone);
                g.Box(u0 - .25f, u1 + .25f, v0 - .25f, v1 + .25f, y1 - .5f, y1 + .15f, stone);
                g.Box(u0 + .35f, u1 - .35f, v0 + .35f, v1 - .35f, y1 + .1f, y1 + .22f, chLead);   // kurşun kaplı teras
            }
            float[] bay = { 24, 43, 62 };   // nef kubbeleri; 81: kutsal alan
            // şapeller, galeriler, orta nef: üç kademe
            Str(11, 86, -21.5f, 21.5f, 0, 13); g.Col(11, 86, -21.5f, 21.5f, 13);
            Str(12, 86, -15.8f, 15.8f, 13, 22.5f);
            Str(12, 90, -11, 11, 22.5f, 30);
            // transeptler
            Str(66, 77, -23.5f, 23.5f, 0, 25); g.Col(66, 77, -23.5f, 23.5f, 25);
            g.Gable(66, 77, -23.5f, 23.5f, 25.1f, 28.4f, dome, brick, false);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float u in new[] { 69.3f, 73.7f }) { g.Win(u, s * 23.5f, 5, 2.4f, 6, 0, s, stone, chDark, .45f, .1f); g.Win(u, s * 23.5f, 15, 2.4f, 5, 0, s, stone, chDark, .45f, .1f); }
                foreach (float b in bay)
                {
                    if (b < 60) for (int k = -1; k <= 1; k++) g.Win(b + k * 5.6f, s * 21.5f, 5, 2.6f, 3.6f, 0, s, stone, chDark, .4f, .1f);
                    if (b < 60) for (int k = -1; k <= 1; k++) g.Win(b + k * 5, s * 15.8f, 15.2f, 2.2f, 3.6f, 0, s, stone, chDark, .4f, .1f);
                    g.Win(b, s * 11, 23.6f, 7.6f, .6f, 0, s, stone, chDark, .5f, .1f);   // kubbe altı yarım ay pencere
                }
                foreach (float u in new[] { 33.5f, 52.5f }) { Str(u - 1.6f, u + 1.6f, s < 0 ? -17.5f : 11, s < 0 ? -11 : 17.5f, 13, 27.5f); }   // kubbeler arası payanda
            }
            // basık kubbeler (18,3 m çap)
            foreach (float b in bay) { g.Cyl(b, 0, 30, 9.6f, 1.1f, stone, 24); g.Dome(b, 0, 31.1f, 9.15f, 5.2f, dome, 24); g.Cyl(b, 0, 36.2f, .5f, 1.1f, stone, 8); }
            // kutsal alan: pencereli kasnaklı kubbe, iki yanda küçük kuleler, yarım daire apsis
            g.Cyl(81, 0, 30, 8.6f, 3.6f, brick, 24); g.Cyl(81, 0, 31.9f, 8.7f, .6f, stone, 24); g.Cyl(81, 0, 33.6f, 9, .5f, stone, 24); g.Dome(81, 0, 34.1f, 8.6f, 4.6f, dome, 24); g.Cyl(81, 0, 38.6f, .5f, 1.4f, stone, 8);
            for (int k = 0; k < 12; k++) { float a = (k + .5f) * Mathf.PI / 6; g.Box(81 + Mathf.Cos(a) * 8.45f - .5f, 81 + Mathf.Cos(a) * 8.45f + .5f, Mathf.Sin(a) * 8.45f - .5f, Mathf.Sin(a) * 8.45f + .5f, 32.6f, 33.5f, chDark); }
            foreach (int s in new[] { -1, 1 })
            {
                Str(86, 93, s < 0 ? -14 : 8, s < 0 ? -8 : 14, 0, 34); g.Col(86, 93, s < 0 ? -14 : 8, s < 0 ? -8 : 14, 34); g.Cyl(89.5f, s * 11, 34, 2.7f, 2.6f, stone, 8); g.Dome(89.5f, s * 11, 36.6f, 2.8f, 2.8f, green, 12); g.Cyl(89.5f, s * 11, 39.3f, .15f, 1.8f, chGold, 6);
                g.Mass(86, 98, s < 0 ? -21.5f : 14, s < 0 ? -14 : 21.5f, 9, brick); g.Box(85.9f, 98.1f, s < 0 ? -21.6f : 14, s < 0 ? -14 : 21.6f, 6, 6.7f, stone); g.Box(85.8f, 98.2f, s < 0 ? -21.7f : 14, s < 0 ? -14 : 21.7f, 8.6f, 9.2f, stone);
            }
            Str(86, 100.5f, -8, 8, 0, 26); g.Col(86, 100.5f, -8, 8, 26); g.Gable(86, 100.5f, -8, 8, 26.1f, 29.5f, dome, brick, true);
            g.Cyl(100.8f, 0, 0, 8, 21, brick, 28); for (float y = 2.4f; y < 20.5f; y += 2.4f) g.Cyl(100.8f, 0, y, 8.08f, .7f, stone, 28); g.Cyl(100.8f, 0, 21, 8.3f, .5f, stone, 28); g.Cyl(100.8f, 0, 21.5f, 8.1f, 4, dome, 28, .08f);
            g.Post(100.8f, 0, 8, 21);

            // batı cephesi: iç içe kemerli ana kapı, kademeli kalkan, kubbecikli kuleler
            Str(3, 12, -20, 20, 0, 12); g.Col(3, 12, -20, 20, 12);
            Str(1.2f, 12, -8.4f, 8.4f, 0, 19); g.Col(1.2f, 12, -8.4f, 8.4f, 19);
            Str(6, 12, -10.5f, 10.5f, 19, 27);
            g.Gable(6, 12, -10.5f, 10.5f, 27.1f, 31.5f, dome, brick, true);
            g.Arch(1.2f, 0, 0, 13.4f, 7, -1, 0, .1f, stone); g.Arch(1.2f, 0, 0, 12, 7, -1, 0, .15f, brick); g.Arch(1.2f, 0, 0, 10.8f, 7, -1, 0, .2f, stone); g.Arch(1.2f, 0, 6, 9.4f, 1, -1, 0, .25f, C("#3f6fa0")); g.Arch(1.2f, 0, 7.1f, 8.6f, 0, -1, 0, .3f, chGold);   // mozaik alınlık
            foreach (float v in new[] { -3, 0, 3 }) { g.Box(.98f, 1.1f, v - 1.1f, v + 1.1f, 0, 5.2f, chDoor); }
            g.Win(6, 0, 20.2f, 8.5f, .5f, -1, 0, stone, chDark, .7f, .1f);
            foreach (int s in new[] { -1, 1 })
            {
                g.Win(3, s * 12.4f, 0, 3.4f, 5, -1, 0, stone, chDoor, .6f, .1f); g.Win(3, s * 17.3f, 3, 1.8f, 3.6f, -1, 0, stone, chDark, .4f, .1f);
                Str(1.8f, 5.4f, s < 0 ? -10.4f : 6.8f, s < 0 ? -6.8f : 10.4f, 0, 25); g.Col(1.8f, 5.4f, s < 0 ? -10.4f : 6.8f, s < 0 ? -6.8f : 10.4f, 25); g.Cyl(3.6f, s * 8.6f, 25, 1.7f, 2.4f, stone, 8); g.Dome(3.6f, s * 8.6f, 27.4f, 1.9f, 2.1f, green, 12); g.Cyl(3.6f, s * 8.6f, 29.4f, .12f, 1.4f, chGold, 6);
            }

            // çan kulesi (St Edward's Tower): 9,8 m kare, cepheye bakana göre solda
            const float tu = 13.5f, tv = -16.4f, r = 4.7f; g.Col(tu - r, tu + r, tv - r, tv + r, 60);
            g.Box(tu - r, tu + r, tv - r, tv + r, 0, 60, brick);
            g.Box(tu - r - .3f, tu + r + .3f, tv - r - .3f, tv + r + .3f, 0, 2.4f, stone);
            for (float y = 4.8f; y < 16; y += 2.4f) g.Box(tu - r - .07f, tu + r + .07f, tv - r - .07f, tv + r + .07f, y, y + .7f, stone);
            foreach (float y in new[] { 19f, 33, 47, 58.6f }) g.Box(tu - r - .3f, tu + r + .3f, tv - r - .3f, tv + r + .3f, y, y + 1.4f, stone);
            for (int q = -2; q <= 2; q++)
            {   // gövdeyi boydan boya çizen dikey payeler
                float o = q * 2.2f; foreach (int s in new[] { -1, 1 })
                {
                    g.Box(tu + o - .3f, tu + o + .3f, tv + s * r - .22f, tv + s * r + .22f, 20, 59, brick); g.Box(tu + s * r - .22f, tu + s * r + .22f, tv + o - .3f, tv + o + .3f, 20, 59, brick);
                    if (q == 2) continue; foreach (float y in new[] { 26f, 40, 52 }) { g.Arch(tu + o + 1.1f, tv + s * r, y, .7f, 3, 0, s, .06f, chDark); g.Arch(tu + s * r, tv + o + 1.1f, y, .7f, 3, s, 0, .06f, chDark); }
                }
            }
            // çan katı: her yüzde kemerli açıklıklar, balkon, köşe kulecikleri, sekizgen fener, kubbe, haç
            g.Box(tu - r - .8f, tu + r + .8f, tv - r - .8f, tv + r + .8f, 60, 61, stone); Str(tu - 4.1f, tu + 4.1f, tv - 4.1f, tv + 4.1f, 61, 69.5f, 2.1f);
            foreach (int s in new[] { -1, 1 }) for (int q = -1; q <= 1; q++) { g.Win(tu + q * 2.4f, tv + s * 4.1f, 62, 1.3f, 4.4f, 0, s, stone, chDark, .3f, .1f); g.Win(tu + s * 4.1f, tv + q * 2.4f, 62, 1.3f, 4.4f, s, 0, stone, chDark, .3f, .1f); }
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { g.Cyl(tu + a * 3.7f, tv + b * 3.7f, 69.5f, .75f, 2.6f, stone, 8); g.Dome(tu + a * 3.7f, tv + b * 3.7f, 72.1f, .8f, 1, green, 8); }
            g.Cyl(tu, tv, 69.6f, 3.3f, 5.6f, brick, 8); foreach (float y in new[] { 71f, 72.8f }) g.Cyl(tu, tv, y, 3.36f, .5f, stone, 8); g.Cyl(tu, tv, 75.2f, 3.6f, .6f, stone, 8);
            g.Dome(tu, tv, 75.8f, 3.3f, 4.6f, green, 16); g.Cyl(tu, tv, 80.2f, .6f, 2, stone, 8); g.Box(tu - .13f, tu + .13f, tv - .13f, tv + .13f, 82.2f, 87, chGold); g.Box(tu - .13f, tu + .13f, tv - 1.1f, tv + 1.1f, 85, 85.3f, chGold);
        }

        // =====================================================================
        //  Southwark Cathedral: 81,6 × 40 m, orta kule 39,5 m + fialler 49,9 m
        // =====================================================================
        static void SouthwarkCathedral(CB g)
        {
            Color st = Mt(Ct.Hex(0xb8ae98), FacGeo.STONE), wall = C("#a89e88"), hi = C("#cfc6b1");
            Period(GP_EARLY);   // 13. yy gövdesi Erken Gotik; kule 14–15. yy: Dikey (Gotik dönemleri: ChunkManager.Gothic.cs)
            // orta nef (batı) ve koro (doğu): yan neflerin üstünde yüksek duvar + kurşun çatı
            foreach (var (a, b) in new[] { (0f, 34.5f), (45.5f, 69f) })
            {
                g.Mass(a, b, -10.3f, 10.3f, 9.2f, wall); g.Box(a, b, -5.7f, 5.7f, 9, 17.2f, wall); g.Gable(a, b, -5.7f, 5.7f, 17.3f, 23, chLead, wall, true);
                g.Gothic(a, b, -10.3f, 10.3f, 0, 9.2f, 1, 4.9f, st, a == 0, false, true, true); g.Gothic(a, b, -5.7f, 5.7f, 12.2f, 17.2f, 1, 4.9f, st, false, false, true, true);
                foreach (int s in new[] { -1, 1 }) g.Lean(a, b, s * 10.2f, 9.3f, s * 5.7f, 12.2f, chLead);
            }
            // batı ucu: büyük pencereli orta cephe, köşe kulecikleri
            g.Gothic(0, 34.5f, -5.7f, 5.7f, 0, 17.2f, 1, 11.4f, st, true, false, false, false, 1.3f);
            // transeptler
            g.Mass(34.5f, 45.5f, -20, 20, 17, wall); g.Gothic(34.5f, 45.5f, -20, 20, 0, 17, 2, 5.4f, st, false, false, true, true, 1.2f);
            foreach (int s in new[] { -1, 1 }) { g.Gable(34.5f, 45.5f, s < 0 ? -20 : 5.3f, s < 0 ? -5.3f : 20, 17.1f, 23, chLead, wall, false); }
            foreach (int s in new[] { -1, 1 }) { g.Gothic(34.5f, 45.5f, s < 0 ? -20 : 10.4f, s < 0 ? -10.4f : 20, 0, 17, 2, 4.8f, st, true, true, false, false); }
            // arka koro: yan yana üç alınlık
            g.Mass(69, 81.6f, -10.5f, 10.5f, 9.5f, wall); g.Gothic(69, 81.6f, -10.5f, 10.5f, 0, 9.5f, 1, 5.2f, st, false, true, true, true, 1.1f);
            for (int k = -1; k <= 1; k++) g.Gable(69, 81.4f, k * 7 - 3.5f, k * 7 + 3.5f, 9.6f, 13.6f, chLead, wall, true);
            // Harvard Şapeli (kuzey transeptin doğusu) ve güneybatı kapısı
            g.Mass(45.5f, 54, -18.5f, -10.3f, 7, wall); g.Gothic(45.5f, 54, -18.5f, -10.3f, 0, 7, 1, 4, st, false, true, true, false); g.Gable(45.5f, 54, -18.5f, -10.3f, 7.1f, 9.6f, chLead, wall, true);
            g.Mass(4, 9.5f, 10.3f, 13.2f, 6.5f, wall); g.Gable(4, 9.5f, 10.3f, 13.2f, 6.6f, 9.2f, chLead, hi, false);
            g.Arch(6.75f, 13.2f, 0, 3.6f, 2.6f, 0, 1, .06f, hi); g.Arch(6.75f, 13.2f, 0, 2.6f, 2.6f, 0, 1, .1f, chDoor);
            Period(GP_OLD);
            // orta kule: 10,7 m kare; iki kat ikiz pencere, mazgal, köşelerde sivri fialler, saat
            const float cu = 40, r = 5.35f; g.Box(cu - r, cu + r, -r, r, 17, 39.5f, wall); g.Gothic(cu - r, cu + r, -r, r, 21, 38.3f, 2, 4.2f, st, true, true, true, true, 1.2f);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                {
                    float u = cu + a * (r - .2f), v = b * (r - .2f); g.Box(u - .9f, u + .9f, v - .9f, v + .9f, 38, 42.6f, hi); g.Box(u - 1.05f, u + 1.05f, v - 1.05f, v + 1.05f, 42.3f, 42.8f, hi);
                    g.Pyr(u, v, 42.8f, .85f, 6.6f, hi); g.Cyl(u, v, 48.6f, .07f, 1.3f, chGold, 6);
                }
            g.Box(cu - .07f, cu + .07f, -.07f, .07f, 39.5f, 47, C("#e8e8e8"));   // bayrak direği
        }

        // =====================================================================
        //  Christ Church Spitalfields (N. Hawksmoor, 1729): 61,4 × 23,3 m, kule külahı 62 m
        // =====================================================================
        static void ChristChurch(CB g)
        {
            Color st = C("#e4dfd0"), sh = C("#cbc4b1"), hi = C("#efebdf");
            void Cornice(float u0, float u1, float v0, float v1, float y, float o = .5f) { g.Box(u0 - o, u1 + o, v0 - o, v1 + o, y, y + .45f, hi); g.Box(u0 - o * .5f, u1 + o * .5f, v0 - o * .5f, v1 + o * .5f, y - .45f, y, sh); }
            // gövde: yan neflerin üstünde yüksek orta nef
            g.Mass(12.5f, 57.4f, -11.65f, 11.65f, 15, st); Cornice(12.5f, 57.4f, -11.65f, 11.65f, 15);
            g.Box(12.5f, 57.4f, -7.2f, 7.2f, 15, 20.5f, st); Cornice(12.5f, 57.4f, -7.2f, 7.2f, 20.5f); g.Gable(12.7f, 57.2f, -7, 7, 21, 24, chLead, st, true);
            g.Box(12.2f, 57.7f, -11.95f, 11.95f, 0, 1.6f, sh); g.Box(12.35f, 57.55f, -11.8f, 11.8f, 7.1f, 7.6f, hi);
            foreach (int s in new[] { -1, 1 })
            {
                for (int k = 0; k < 7; k++)
                {   // altta küçük, ortada uzun kemerli, üstte yuvarlak pencere
                    float u = 16.5f + k * 6.1f; bool door = k == 3;
                    if (!door) g.Win(u, s * 11.65f, 3, 1.5f, 1.8f, 0, s, hi, chDark, .35f); g.Win(u, s * 11.65f, 8.4f, 2.2f, 3.6f, 0, s, hi, chDark, .4f);
                    if (k < 6 || true) { g.Win(u, s * 7.2f, 16.8f, 1.7f, 1.2f, 0, s, hi, chDark, .3f); }
                }
                // yan kapı önü: merdiven ve basit revak
                g.Step(31.5f, 38, s < 0 ? -14.4f : 11.65f, s < 0 ? -11.65f : 14.4f, .45f, sh); g.Win(34.8f, s * 11.65f, .4f, 2.2f, 3.4f, 0, s, hi, chDoor, .5f, .4f);
                // doğu ucundaki merdiven kuleleri
                g.Mass(57.4f, 61.3f, s < 0 ? -10.4f : 6, s < 0 ? -6 : 10.4f, 15, st); Cornice(57.4f, 61.3f, s < 0 ? -10.4f : 6, s < 0 ? -6 : 10.4f, 15, .35f); g.Win(61.3f, s * 8.2f, 5, 1.2f, 3, 1, 0, hi, chDark, .3f, .4f);
            }
            // doğu cephesi: üçlü pencere
            g.Win(57.4f, 0, 6, 4, 5, 1, 0, hi, chDark, .5f, .4f); g.Win(57.4f, 0, 16.6f, 2.4f, 1, 1, 0, hi, chDark, .3f, .4f);

            // batı: geniş merdiven, dört dev Toskana sütun, ortada tonozlu kemer
            for (int k = 0; k < 6; k++) g.Step(-1.8f + k * .45f, 5.2f, -7.4f, 7.4f, .3f + k * .3f, sh);
            foreach (float v in new[] { -6.3f, -3.1f, 3.1f, 6.3f }) { g.Box(1.1f, 3.1f, v - 1, v + 1, 1.8f, 2.4f, hi); g.Cyl(2.1f, v, 2.4f, .82f, 8.8f, st, 16, .86f); g.Box(1.2f, 3, v - .95f, v + .95f, 11.2f, 11.8f, hi); g.Post(2.1f, v, .9f, 12); }
            foreach (int s in new[] { -1, 1 }) { g.Box(.9f, 5.4f, s < 0 ? -7.5f : 2, s < 0 ? -2 : 7.5f, 11.8f, 13.6f, st); g.Box(.6f, 5.4f, s < 0 ? -7.8f : 1.9f, s < 0 ? -1.9f : 7.8f, 13.6f, 14.1f, hi); }
            {   // beşik tonoz: iç yarıçap 2,2, dış 3,6 m
                const int N = 14; for (int k = 0; k < N; k++)
                {
                    float a = k * Mathf.PI / N, b = (k + 1) * Mathf.PI / N, ca = Mathf.Cos(a), sa = Mathf.Sin(a), cb = Mathf.Cos(b), sb = Mathf.Sin(b), m = (a + b) / 2; const float y = 14.1f, r0 = 2.2f, r1 = 3.8f;
                    g.Quad(g.P(.9f, ca * r1, y + sa * r1), g.P(.9f, cb * r1, y + sb * r1), g.P(5.4f, cb * r1, y + sb * r1), g.P(5.4f, ca * r1, y + sa * r1), 0, Mathf.Sin(m), Mathf.Cos(m), hi);
                    g.Quad(g.P(.9f, ca * r0, y + sa * r0), g.P(.9f, cb * r0, y + sb * r0), g.P(5.4f, cb * r0, y + sb * r0), g.P(5.4f, ca * r0, y + sa * r0), 0, -Mathf.Sin(m), -Mathf.Cos(m), sh);
                    g.Quad(g.P(.9f, ca * r0, y + sa * r0), g.P(.9f, cb * r0, y + sb * r0), g.P(.9f, cb * r1, y + sb * r1), g.P(.9f, ca * r1, y + sa * r1), -1, 0, 0, st);
                }
            }
            // kule: alt gövde, geniş kemerli orta kat, çan katı, sivri külah
            g.Mass(5.2f, 12.6f, -7.5f, 7.5f, 22, st); Cornice(5.2f, 12.6f, -7.5f, 7.5f, 22);
            g.Win(5.2f, 0, 1.8f, 2.8f, 5, -1, 0, hi, chDoor, .5f, .06f); foreach (int s in new[] { -1, 1 }) { g.Win(5.2f, s * 4.7f, 2.6f, 1.3f, 3, -1, 0, hi, chDark, .3f, .06f); g.Win(5.2f, s * 5.6f, 15.6f, 1.6f, 3, -1, 0, hi, chDark, .35f, .06f); }
            // orta kat: önden bakışta geniş (yanları payandalı), dev kemer nişi
            g.Box(5.8f, 12, -6.6f, 6.6f, 22.4f, 33, st); Cornice(5.8f, 12, -6.6f, 6.6f, 33); foreach (int n in new[] { -1, 1 }) { float u = n < 0 ? 5.8f : 12; g.Win(u, 0, 23.6f, 3.6f, 5, n, 0, hi, chDark, .6f); foreach (int s in new[] { -1, 1 }) { g.Win(u, s * 4.6f, 24, 1.3f, 4.6f, n, 0, hi, sh, .3f); g.Win(8.9f, s * 6.6f, 24, 2, 5, 0, s, hi, chDark, .4f); } }
            g.Box(6.1f, 11.7f, -4.6f, 4.6f, 33.4f, 41, st); Cornice(6.1f, 11.7f, -4.6f, 4.6f, 41); foreach (int n in new[] { -1, 1 }) { g.Win(n < 0 ? 6.1f : 11.7f, 0, 34.6f, 2.4f, 3.4f, n, 0, hi, chDark, .5f); foreach (int s in new[] { -1, 1 }) g.Arch(n < 0 ? 6.1f : 11.7f, s * 3.2f, 34.6f, 1, 3, n, 0, .06f, sh); g.Win(8.9f, n * 4.6f, 34.6f, 2.2f, 3.4f, 0, n, hi, chDark, .5f); }
            g.Box(6.1f, 11.7f, -2.8f, 2.8f, 41.4f, 43.6f, st); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) { g.Box(8.9f + a * 2.4f - .4f, 8.9f + a * 2.4f + .4f, b * 2.4f - .4f, b * 2.4f + .4f, 43.6f, 45, hi); g.Pyr(8.9f + a * 2.4f, b * 2.4f, 45, .4f, 1.6f, hi); }
            g.Pyr(8.9f, 0, 43.6f, 2.75f, 17, st, 8); foreach (float y in new[] { 46.5f, 50f, 53.5f }) { float q = 2.75f * (1 - (y - 43.6f) / 17) + .02f; foreach (int s in new[] { -1, 1 }) { g.Box(8.9f - .3f, 8.9f + .3f, s < 0 ? -q - .1f : q - .3f, s < 0 ? -q + .3f : q + .1f, y, y + 1, chDark); g.Box(s < 0 ? 8.9f - q - .1f : 8.9f + q - .3f, s < 0 ? 8.9f - q + .3f : 8.9f + q + .1f, -.3f, .3f, y, y + 1, chDark); } }
            g.Cyl(8.9f, 0, 60.1f, .35f, .5f, chGold, 8); g.Box(8.84f, 8.96f, -.06f, .06f, 60.4f, 62, chGold);
        }

        // =====================================================================
        //  St Luke's Chelsea (J. Savage, 1824): 56,1 × 20,8 m, kule 43,3 m (142 ft), nef 18,3 m
        // =====================================================================
        static void StLuke(CB g)
        {
            Color st = Mt(Ct.Hex(0xd6c7a3), FacGeo.STONE), wall = C("#c9ba96"), hi = C("#e2d6b8");
            const float V = 10.2f, N = 5.8f;
            // batı revakı: beş sivri kemer, enine boydan boya
            g.Mass(1.2f, 4, -V, V, 7.4f, wall); g.Gothic(1.2f, 4, -V, V, 0, 7.4f, 1, 4.05f, st, true, false, true, true, .9f);
            for (int k = -2; k <= 2; k++) g.Arch(1.2f, k * 4, 0, 2.5f, 4.6f, -1, 0, .34f, k == 0 ? chDoor : chDark);
            // yan nefler, orta nef, uçan payandalar
            g.Mass(4, 47.6f, -V, V, 8.4f, wall); g.Gothic(4, 47.6f, -V, V, 0, 8.4f, 1, 4.85f, st, false, true, true, true, .9f);
            g.Box(9, 47.6f, -N, N, 8, 19, wall); g.Gothic(12.4f, 47.6f, -N, N, 10.4f, 19, 1, 4.4f, st, false, false, true, true); g.Gable(12, 47.4f, -N + .3f, N - .3f, 19.2f, 22, chSlate, wall, true);
            foreach (int s in new[] { -1, 1 })
            {
                g.Lean(4, 47.6f, s * (V - .1f), 8.5f, s * N, 10.4f, chLead);
                for (int k = 1; k < 8; k++)
                {
                    float u = 12.4f + k * 4.4f; g.Box(u - .35f, u + .35f, s > 0 ? V - .9f : -V + .1f, s > 0 ? V - .1f : -V + .9f, 8, 12.2f, hi); g.Pyr(u, s * (V - .5f), 12.2f, .42f, 2.2f, hi);
                    for (int q = 0; q < 6; q++)
                    {   // kemerli kol: nefe doğru yükselir
                        float f0 = q / 6f, f1 = (q + 1) / 6f, v0 = s * Mathf.Lerp(V - .9f, N, f0), v1 = s * Mathf.Lerp(V - .9f, N, f1), a = 11 + 4.6f * Mathf.Sin(f0 * Mathf.PI / 2), b = 11 + 4.6f * Mathf.Sin(f1 * Mathf.PI / 2), l = u - .25f, r1 = u + .25f;
                        g.Quad(g.P(l, v0, a + 1), g.P(r1, v0, a + 1), g.P(r1, v1, b + 1), g.P(l, v1, b + 1), 0, 1, 0, hi); g.Quad(g.P(l, v0, a), g.P(r1, v0, a), g.P(r1, v1, b), g.P(l, v1, b), 0, -1, 0, wall);
                        foreach (int e in new[] { -1, 1 }) { float w = u + e * .25f; g.Quad(g.P(w, v0, a), g.P(w, v1, b), g.P(w, v1, b + 1), g.P(w, v0, a + 1), e, 0, 0, hi); }
                    }
                }
            }
            // doğu ucu: büyük mihrap penceresi, alçak ayin odaları
            g.Gothic(12.4f, 47.6f, -N, N, 8.4f, 19, 1, 11.6f, st, false, true, false, false, 1.1f);
            g.Mass(47.6f, 56, -5.2f, 4.1f, 6, wall); g.Gothic(47.6f, 56, -5.2f, 4.1f, 0, 6, 1, 4.2f, st, false, true, true, true);
            // batı kulesi: üç kat, köşelerde sekizgen kulecikler, ajurlu külahlar
            const float cu = 7.9f, r = 4.5f; g.Mass(cu - r, cu + r, -r, r, 36, wall); 
            const float iw = 2.7f; g.Gothic(cu - r, cu + r, -iw, iw, 7.8f, 34.6f, 3, 6, st, true, false, false, false); g.Gothic(cu - r, cu + r, -iw, iw, 22.2f, 34.6f, 1, 6, st, false, true, false, false);   // köşe kulecikleri arasında tek pencere
            g.Gothic(cu - iw, cu + iw, -r, r, 7.8f, 34.6f, 3, 6, st, false, false, true, true);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                {
                    float u = cu + a * (r - .1f), v = b * (r - .1f); g.Cyl(u, v, 0, 1.15f, 37.6f, hi, 8); foreach (float y in new[] { 8f, 17, 26, 34.4f, 37.4f }) g.Cyl(u, v, y, 1.3f, .4f, hi, 8);
                    g.Cyl(u, v, 37.8f, .95f, 1.6f, wall, 8); g.Pyr(u, v, 39.4f, .95f, 3.9f, hi, 8);
                }
            foreach (int s in new[] { -1, 1 }) g.Arch(cu, s * r, 28.2f, 1.7f, 1.7f, 0, s, .5f, C("#1f2a33"));
        }
    }
}
