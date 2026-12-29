using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: yol kenarı yerleşimi. Park cepleri ve park etmiş arabalar (ızgara yolları ve çapraz caddeler), cadde bordürü,
    /// cadde kaldırımı eşyası, ışıklı kavşak seçimi. Park eden araba eksenden 5,95 m'de durur (iç yanı ~5 m); trafik 3,5 m'de sürer (dış yanı
    /// 4,5 m), Traffic.Ahead yalnız Cars.all'a baktığından bu arabalar trafiği durdurmaz. Otobüs/tramvay güzergahı, durak, istasyon girişi,
    /// viyadük ayağı, simge yapı, köprü, dükkân/ev bloğu ve kavşak yakınına konmaz.
    /// </summary>
    public partial class ChunkManager
    {
        const float BAY0 = 17, BAY1 = 47, PARKV = 5.95f;

        /// <summary>Işıklı kavşak mı (değilse yaya geçidi zebra + Belisha küreleri). Konumdan türer: bloklar arası tutarlı.</summary>
        public static bool Signalled(int I, int J) => !Suburb(I, J) && Geo.TH(I * 64, J * 64, 733) < (District(I, J) > .5f ? .8f : .35f);

        /// <summary>Izgara parçasının sg yanında park cebi var mı. Şerit işaretleri, arabalar ve P levhası aynı kararı kullanır.</summary>
        static bool BayOn(bool alongX, int I, int J, int sg)
        {
            var key = (alongX, I, J, sg); if (!bays.TryGetValue(key, out bool r)) bays[key] = r = BayCalc(alongX, I, J, sg);
            return r;
        }
        static readonly Dictionary<(bool, int, int, int), bool> bays = new Dictionary<(bool, int, int, int), bool>();
        static readonly Dictionary<(int, int, int), bool> aveBays = new Dictionary<(int, int, int), bool>();
        static bool BayCalc(bool alongX, int I, int J, int sg)
        {
            float s0 = (alongX ? I : J) * B, c = (alongX ? J : I) * B;
            int bi = alongX ? I : (sg > 0 ? I : I - 1), bj = alongX ? (sg > 0 ? J : J - 1) : J;
            if (!InMap(bi, bj) || Geo.TH(alongX ? s0 + 32 : c + sg * 8, alongX ? c + sg * 8 : s0 + 32, 741) > (Suburb(bi, bj) ? .45f : .62f)) return false;
            if (Traffic.BusLane(alongX, I, J, sg) || (!alongX && I == 0 && J == 0)) return false;   // V(0,0): oyuncunun başlangıç arabası
            var f = GetBlockInfo(bi, bj); if (f.shop != null || f.shore || (f.kind != BlockKind.Normal && f.kind != BlockKind.Ave && f.kind != BlockKind.Park)) return false;
            foreach (var s in Traffic.StopPts())
            {
                float u = (alongX ? s.x : s.y) - s0, v = ((alongX ? s.y : s.x) - c) * sg;
                if (u > BAY0 - 14 && u < BAY1 + 14 && v > 0 && v < RW + SW + 2) return false;
            }
            float mx = alongX ? s0 + 32 : c + sg * PARKV, mz = alongX ? c + sg * PARKV : s0 + 32; if (Net.RailD(mx, mz) < 26 || WetD(mx, mz) < 22) return false;
            for (float u = BAY0; u <= BAY1; u += 6) if (!ParkOk(alongX ? s0 + u : c + sg * PARKV, alongX ? c + sg * PARKV : s0 + u, alongX)) return false;
            return true;
        }

        // ---------- hat güzergahları (otobüs + tramvay): 1 m'lik hücre kümesi ----------
        static HashSet<(int, int)> routeCells; static bool tramCells;
        static void AddRoute(float ax, float az, float bx, float bz)
        {
            float l = Hypot(bx - ax, bz - az); int n = Mathf.Max(1, Mathf.CeilToInt(l));
            for (int k = 0; k <= n; k++) routeCells.Add((Mathf.FloorToInt(Mathf.Lerp(ax, bx, (float)k / n)), Mathf.FloorToInt(Mathf.Lerp(az, bz, (float)k / n))));
        }
        /// <summary>Hat güzergahına 3 m'den yakın mı.</summary>
        static bool NearRoute(float x, float z)
        {
            if (routeCells == null)
            {
                routeCells = new HashSet<(int, int)>();
                foreach (var P in Traffic.RoutePts()) for (int k = 0, m = P.Length / 2; k < m; k++) { int q = (k + 1) % m; AddRoute(P[k * 2], P[k * 2 + 1], P[q * 2], P[q * 2 + 1]); }
            }
            var T = Tramlink.I;
            if (!tramCells && T != null && T.P.Count > 1) { tramCells = true; for (int k = 0; k < T.P.Count; k++) { var a = T.P[k]; var b = T.P[(k + 1) % T.P.Count]; AddRoute(a.x, a.y, b.x, b.y); } }
            int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
            for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++) if (routeCells.Contains((cx + a, cz + b))) return true;
            return false;
        }

        static readonly List<Col> lmBuf = new List<Col>();
        /// <summary>(px, pz) merkezli araba buraya sığar mı: yol düz ve açık, çevrede güzergah/istasyon/ayak/simge yapı yok.</summary>
        static bool ParkOk(float px, float pz, bool alongX, bool ave = false)
        {
            if (GY(px, pz) != 0 || NearRoute(px, pz) || (ave && (WetD(px, pz) < 5 || Net.RailD(px, pz) < 9))) return false;
            if (!ave && (!MarkOk(px, pz, alongX) || (mkAve.Count > 0 && MinSegD(mkAve, px, pz) < RW + 5) || (mkRb && Net.OnRbRoad(px, pz)))) return false;
            if (Net.OnAveRoad(px, pz) != ave) return false;
            foreach (var A in Metro.ACC) if (Mathf.Abs(A.kx - px) < 11 && Mathf.Abs(A.kz - pz) < 11) return false;
            int cx = Mathf.FloorToInt(px / 16), cz = Mathf.FloorToInt(pz / 16);
            for (int a = cx - 1; a <= cx + 1; a++) for (int b = cz - 1; b <= cz + 1; b++)
                    if (Metro.PIERS.TryGetValue((a, b), out var L)) foreach (var q in L) if (Hypot(q.x - px, q.y - pz) < q.z + 3.2f) return false;
            if (Landmarks.I) { lmBuf.Clear(); Landmarks.I.AddNear(px, pz, lmBuf); foreach (var o in lmBuf) if (o.Contains(px, pz, 2.6f)) return false; }
            return true;
        }

        /// <summary>Izgara parçasının iki yanındaki ceplere araba dizer (yerlerin ~%70'i dolu).</summary>
        static void BayCars(Ctx x, bool alongX, float s0, float c, int I, int J)
        {
            foreach (int sg in new[] { -1, 1 })
            {
                if (!BayOn(alongX, I, J, sg)) continue;
                int dir = alongX ? -sg : sg;   // o yandaki trafiğin yönü (Traffic.LaneOf)
                for (int k = 0; k < 5; k++)
                {
                    float u = s0 + BAY0 + 3 + k * 6, v = c + sg * PARKV, px = alongX ? u : v, pz = alongX ? v : u, h = Geo.TH(px, pz, 751);
                    { var F = new Fr(alongX ? u : c + sg * RW, alongX ? c + sg * RW : u, alongX ? 1 : 0, alongX ? 0 : 1, alongX ? 0 : sg, alongX ? sg : 0); if (BayScene(x, F, k, alongX ? s0 + 32 : v, alongX ? v : s0 + 32, Suburb(x.i, x.j), District(x.i, x.j), dir)) continue; }
                    if (h > .7f)
                    {   // boş cep: yoğun semtte bazen motosikletler
                        if (h < .8f && !Suburb(x.i, x.j) && District(x.i, x.j) > .42f && (Geo.Cuts == null || !Geo.CutPt(px, pz, 3))) Motorbikes(x, new Fr(alongX ? u : c + sg * RW, alongX ? c + sg * RW : u, alongX ? 1 : 0, alongX ? 0 : 1, alongX ? 0 : sg, alongX ? sg : 0));
                        continue;
                    }
                    float j1 = (Geo.TH(px, pz, 752) - .5f) * .7f, j2 = (Geo.TH(px, pz, 753) - .5f) * .16f, an = (Geo.TH(px, pz, 754) - .5f) * .05f, f = Geo.TH(px, pz, 755) < .86f ? dir : -dir;
                    float fu = Mathf.Cos(an) * f, fv = Mathf.Sin(an) * f; u += j1; v += j2;
                    ParkedCar(x, alongX ? u : v, alongX ? v : u, alongX ? fu : fv, alongX ? fv : fu, k);
                }
            }
        }

        // =====================================================================
        //  bordür
        // =====================================================================
        /// <summary>Bordür parçası: üst yüz (v −,015…,22) ve yola bakan ön yüz; a, b çerçevenin u ekseninde. Desen CityGround'da (uv.y = KERBV).</summary>
        static readonly Color cAsph = Ct.Hex(0x3b3e44);
        static void KerbPiece(Geo g, Geo mk, Fr F, float a, float b, float uv0)
        {
            if (Geo.Zone != null) return;   // bölgede bordürü ZoneBlock tek çizgiden kurar
            const float V = -.015f, Y = .264f;
            Vector3 A = F.P3(a, V, Y), A2 = F.P3(b, V, Y), C2 = F.P3(b, .22f, Y), C1 = F.P3(a, .22f, Y), D0 = F.P3(a, V, 0), D1 = F.P3(b, V, 0);
            // oluk: bordür dibinde ,85 m'lik asfalt şeridi; kir ve yaprak CityGround'da uv.y ile (GUTV + bordüre yakınlık)
            {
                Vector3 g0 = F.P3(a, -.85f, .004f), g1 = F.P3(b, -.85f, .004f), g2 = F.P3(b, 0, .004f), g3 = F.P3(a, 0, .004f); Vector2 fa = new Vector2(uv0 + a, Geo.GUTV), ne = new Vector2(uv0 + a, Geo.GUTV + 1);
                if (Vector3.Cross(g1 - g0, g2 - g0).y > 0) mk.QuadTex(g0, g1, g2, g3, Vector3.up, cAsph, fa, fa, ne, ne); else mk.QuadTex(g1, g0, g3, g2, Vector3.up, cAsph, fa, fa, ne, ne);
            }
            var n = new Vector3(-F.vx, 0, -F.vz); float u0 = uv0 + a, u1 = uv0 + b;
            if (Vector3.Cross(A2 - A, C2 - A).y > 0) g.KerbQuad(A, A2, C2, C1, Vector3.up, cKerb, u0, u1); else g.KerbQuad(A2, A, C1, C2, Vector3.up, cKerb, u1, u0);
            if (Vector3.Dot(Vector3.Cross(D1 - D0, A2 - D0), n) > 0) g.KerbQuad(D0, D1, A2, A, n, cKerb, u0, u1); else g.KerbQuad(D1, D0, A, A2, n, cKerb, u1, u0);
        }

        /// <summary>Yolda yatay dörtgen (çerçeve ölçüleriyle) — şerit işareti mesh'ine.</summary>
        static void Flat4(Geo g, Fr F, float u0, float u1, float v0, float v1, float y, Color c)
        {
            Vector3 a = F.P3(u0, v0, y), b = F.P3(u1, v0, y), d = F.P3(u1, v1, y), e = F.P3(u0, v1, y);
            if (Vector3.Cross(b - a, d - a).y > 0) g.Quad(a, b, d, e, Vector3.up, 0, 0, c); else g.Quad(b, a, e, d, Vector3.up, 0, 0, c);
        }

        static void GullyAt(Geo g, Fr F, float u)
        {   // yağmur ızgarası: dökme demir çerçeve, içinde koyu boşluk ve enine çubuklar
            F.Top(g, u - .3f, u + .3f, -.4f, -.03f, .013f, pIron); F.Top(g, u - .25f, u + .25f, -.36f, -.07f, .0145f, Hx(0x0c0c0d));
            for (int k = 0; k < 5; k++) F.Top(g, u - .22f + k * .1f, u - .18f + k * .1f, -.36f, -.07f, .016f, pIron);
        }
        static void ManholeAt(Geo g, float px, float pz)
        {   // rögar: asfalt halkası, çerçeve, kapak, baklava kabartmalar
            void D(float r, float y, Color c) => g.Fan(new Vector3(px, y, pz), Vector3.right, Vector3.back, r, 14, Vector3.up, c);
            D(.5f, .008f, Hx(0x2b2c2e)); D(.39f, .012f, pIron); D(.345f, .0135f, pIronD); D(.33f, .015f, pIron);
            float a = Geo.TH(px, pz, 761) * 3;
            for (int p = -1; p <= 1; p++) for (int q = -1; q <= 1; q++)
                { float b = a + ((p + q) % 2 == 0 ? .78f : -.78f), ca = Mathf.Cos(b), sa = Mathf.Sin(b), u = p * .16f, v = q * .16f; new Fr(px + u * Mathf.Cos(a) + v * Mathf.Sin(a), pz - u * Mathf.Sin(a) + v * Mathf.Cos(a), ca, -sa, sa, ca).Top(g, -.05f, .05f, -.018f, .018f, .017f, pIronD); }
        }

        // =====================================================================
        //  çapraz caddeler: bordür, kenar çizgisi, oluk, park edenler, eşya
        // =====================================================================
        /// <summary>AveBlock'un sonunda (aveKeep/aveMask geçerliyken) çağrılır. lamps/tr: caddeye konmuş lamba ve ağaçlar; placed: binalar.</summary>
        static void AveKerb(Ctx x, List<Net.Seg> segs, SegField field, List<Vector3> lamps, List<Vector4> tr, List<Col> placed)
        {
            float X0 = x.x0, Z0 = x.z0, X1 = X0 + x.w, Z1 = Z0 + x.w; bool any = aveKeep != null || aveMask != null, suburb = Suburb(x.i, x.j);
            bool In(Vector2 p, float m) => p.x > X0 + m && p.x < X1 - m && p.y > Z0 + m && p.y < Z1 - m;
            bool Walk(Vector2 p, float m) => In(p, m) && (!any || OnWalk(p.x, p.y, m)) && field.D(p.x, p.y) >= RW + m - .03f;
            // bordür: kaldırım döşemesinin kendi koşulu (SlabPred maskesi) — hücre testi kenarda delik bırakıyordu
            bool Edge(Vector2 p) => In(p, 0) && (aveMask != null ? aveMask.Edge(p.x, p.y) : aveKeep == null || OnKeep(p.x, p.y, 0)) && field.D(p.x, p.y) >= RW + .1f;
            // kaldırılmış sokak şeridini (meydan/yaya yolu döşemesi) kesen cadde: karenin dışında ama bu hücrede kalan yükseltilmiş zemin
            bool Strip25(Vector2 p, Vector2 q) => !In(p, 0) && p.x >= x.i * B && p.x < (x.i + 1) * B && p.y >= x.j * B && p.y < (x.j + 1) * B && Net.GY(p.x, p.y) == .25f && Net.GY(q.x, q.y) == 0;
            foreach (var g in segs)
            {
                if (g.ped) continue;
                foreach (int sd in new[] { -1, 1 })
                {
                    var F = new Fr(g.ax + g.nx * sd * RW, g.az + g.nz * sd * RW, g.dx, g.dz, g.nx * sd, g.nz * sd);
                    int n = Mathf.Max(1, Mathf.CeilToInt(g.len / 1.5f)); float st = g.len / n;
                    for (int k = 0; k < n; k++)
                    {
                        float a = k * st, b = a + st;
                        if (!Edge(F.P((a + b) / 2, .18f)) && !Strip25(F.P((a + b) / 2, .18f), F.P((a + b) / 2, -.3f))) continue;
                        if (Geo.Cuts != null && (Geo.CutPt(F.P(a, .1f).x, F.P(a, .1f).y, .2f) || Geo.CutPt(F.P(b, .1f).x, F.P(b, .1f).y, .2f))) continue;
                        KerbPiece(x.S, x.mk, F, a, b, g.s0);
                        if (Geo.Zone == null && !AveBay(g, sd, g.s0 + (a + b) / 2)) { Flat4(x.mk, F, a, b, -.45f, -.35f, MY, cYel); Flat4(x.mk, F, a, b, -.65f, -.55f, MY, cYel); }
                    }
                    // S: cadde boyunca mutlak konum → kısa (kıvrımlı) parçalarda da aralık bozulmaz
                    void Every(float step, float off, System.Action<float, Fr> f)
                    { for (float s = Mathf.Ceil((g.s0 - off) / step) * step + off; s < g.s0 + g.len; s += step) f(s - g.s0, F); }
                    Every(22, 9 + sd, (t, f) => { if (Walk(f.P(t, .4f), .3f)) GullyAt(x.pd, f, t); });
                    Every(6, 3, (t, f) =>
                    {
                        if (!AveBay(g, sd, g.s0 + t)) return;
                        var p = f.P(t, PARKV - RW); if (!In(p, 4.3f) || Geo.TH(p.x, p.y, 782) > .7f) return;   // yayaların blok çevresi çizgisine (1,5 m) taşmasın
                        // Traffic.AveLane: ln = (dz, −dx)·dn; n = (nx, nz) ile işaret karşılaştırması
                        int dir = (g.dz * g.nx - g.dx * g.nz) * sd > 0 ? 1 : -1; if (Geo.TH(p.x, p.y, 756) > .86f) dir = -dir;
                        ParkedCar(x, p.x, p.y, g.dx * dir, g.dz * dir, 3);
                    });
                    Every(38, 17 + sd * 6, (t, f) => { var p = f.P(t, -RW + 1.6f + 2 * Geo.TH(f.ox, f.oz + t, 762)); if (In(p, 3)) ManholeAt(x.pd, p.x, p.y); });
                    // eşya
                    Every(11, 6 + sd * 2, (t, f) =>
                    {
                        var c = f.P(t, 1.5f); float h = Geo.TH(c.x, c.y, 771), h2 = Geo.TH(c.x, c.y, 772); if (h > .8f) return;
                        float v = .66f, r = 1f; if (!Walk(f.P(t - r, v), .3f) || !Walk(f.P(t + r, v), .3f) || !In(c, SW + .8f)) return;
                        foreach (var l in lamps) if (Hypot(l.x - c.x, l.z - c.y) < 2.4f) return;
                        foreach (var l in tr) if (Hypot(l.x - c.x, l.z - c.y) < 2.4f) return;
                        foreach (var o in placed) if (o.Contains(f.P(t, v).x, f.P(t, v).y, 1f)) return;
                        foreach (var s in Traffic.StopPts()) if ((s - c).sqrMagnitude < 81) return;
                        if (Geo.Cuts != null && Geo.CutPt(c.x, c.y, 2.2f)) return;
                        int face = (g.dz * g.nx - g.dx * g.nz) * sd > 0 ? -1 : 1;   // yaklaşan sürücüye bakan levha
                        KerbItem(x, f.At(t, v), h / .8f, h2, face, suburb, AveBay(g, sd, g.s0 + t));
                    });
                    // cadde adı: kavşaktan sonra ilk uygun yer
                    if (g.s0 < 1 || g.s0 + g.len > Net.AVE[g.k].len - 1 || Mathf.FloorToInt(g.s0 / 130) != Mathf.FloorToInt((g.s0 + g.len) / 130))
                    {
                        float t = Mathf.Clamp(g.s0 < 1 ? 14 : g.len / 2, 0, g.len); var p = F.P(t, 2.55f);
                        if (Walk(p, .8f) && In(p, SW + 1) && !Blocked(x, p, 1f)) NamePlate(x, F.At(t, 2.55f), Net.AVE[g.k].name.ToUpperInvariant());
                    }
                }
            }
        }
        static bool Blocked(Ctx x, Vector2 p, float m) { foreach (var o in x.cols) if (o.Contains(p.x, p.y, m)) return true; return Geo.Cuts != null && Geo.CutPt(p.x, p.y, m + .5f); }

        /// <summary>Caddenin s konumunda (sd yanında) park cebi: 36 m'lik dilimlerin bir kısmı; kavşaklardan ve başka yollardan uzakta.
        /// Dilimin beş yeri de uygun olmalı; karar bir kez verilir.</summary>
        static bool AveBay(Net.Seg g, int sd, float s)
        {
            int cell = Mathf.FloorToInt(s / 36); float q = s - cell * 36; if (q < 3 || q > 33) return false;
            var key = (g.k, cell, sd); if (!aveBays.TryGetValue(key, out bool r)) aveBays[key] = r = AveBayCalc(g.k, cell, sd);
            return r;
        }
        static bool AveBayCalc(int k, int cell, int sd)
        {
            var A = Net.AVE[k]; float s0 = cell * 36; if (s0 < 21 || s0 + 36 > A.len - 21 || Geo.TH(k * 16, cell * 8 + sd, 781) > .55f) return false;
            for (float s = s0 + 1.5f; s <= s0 + 34.5f; s += 1.5f)
            {
                var g = A.segs[0]; foreach (var o in A.segs) if (s >= o.s0) g = o;
                if (g.ped) return false;
                float t = s - g.s0, px = g.ax + g.dx * t + g.nx * sd * PARKV, pz = g.az + g.dz * t + g.nz * sd * PARKV; if (StreetZone.In(px, pz) && (StreetZone.StreetD(px, pz) < 8 || ZoneCrossNear(px, pz))) return false; if (!InMap(Mathf.FloorToInt(px / B), Mathf.FloorToInt(pz / B))) return false;
                // keskin dönüş: cebin iç yanı caddenin öteki parçasındaki şeride taşmasın (park yeri her parçadan ~PARKV uzakta kalmalı)
                foreach (var o in A.segs) if (Net.SegDist(px, pz, o) < PARKV - .3f) return false;
                if (((int)((s - s0) / 1.5f) & 3) != 2) continue;   // aşağıdaki pahalı denetimler 6 m'de bir (araba ortaları)
                // açık ızgara yolundan uzak
                int I = JsRound(px / B), J = JsRound(pz / B), ci = Mathf.FloorToInt(px / B), cj = Mathf.FloorToInt(pz / B);
                if ((Mathf.Abs(px - I * B) < RW + 9 && !Net.VClosed(I, cj)) || (Mathf.Abs(pz - J * B) < RW + 9 && !Net.HClosed(ci, J))) return false;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { var m = Net.AveIn(ci + a, cj + b); if (m != null) foreach (var o in m.Keys) if ((o.k != k || Mathf.Abs(o.s0 - s) > 60) && Net.SegDist(px, pz, o) < RW + 6) return false; }
                foreach (var st in Traffic.StopPts()) if (Hypot(st.x - px, st.y - pz) < 18) return false;
                if (Net.OnRbRoad(px, pz) || !ParkOk(px, pz, false, true)) return false;
            }
            return true;
        }

        /// <summary>Bordür yanındaki eşya yuvası (F.o yuvanın ortası, v ≈ ,66 m). r 0–1 tür seçer; face: levhanın bakacağı u yönü.</summary>
        static void KerbItem(Ctx x, Fr F, float r, float r2, int face, bool suburb, bool bay)
        {
            if (suburb && r >= .48f && (r < .6f || r >= .84f && !bay)) { if (r2 < .4f) Planter(x, F); return; }   // banliyö caddesi: bisiklet demiri ve bank dizisi yok
            if (r < .2f) { Bin(x, F, r2 < .35f && !suburb); Litter(x, F, 2, .5f); }
            else if (r < .36f) RoadSign(x, F.At(0, -.25f), face, r2 < .4f ? RS_.Limit20 : bay ? RS_.Parking : r2 < .8f ? RS_.NoWait : RS_.Crossing);
            else if (r < .48f) Bollards(x, F.At(0, -.2f));
            else if (r < .6f) BikeRack(x, F);
            else if (r < .7f) Cabinet(x, F, r2);
            else if (r < .84f) { if (suburb) Planter(x, F); else AdPanel(x, F, 0); }
            else if (r < .93f) Bench2(x, F);
            else if (bay) PayMachine(x, F); else Planter(x, F);
        }
    }
}
