using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: semte ve bina sırasına göre çatı. Bitişik evler tek sıra (RoofRow) sayılır; çatı tipi, eğim, çift beşik sayısı, arduvaz rengi
    /// ve çatı penceresi düzeni sıra için bir kez seçilir, saçak kotu sıra içinde ortaklaştırılır. Uygun olmayan yapı (kule, çağdaş, ofis, savaş
    /// sonrası, depo, kademeli, pek dar) eski Roof()'a gider. Rng tüketmez (Geo.TH tuzları 1201–1230). RoofsOn = false ya da -eskicati:
    /// şehir eski çatılarıyla, köşesi köşesine aynı kurulur.
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>Kapalıyken eski çatılar (blok kurulmadan önce değiştirilmeli).</summary>
        public static bool RoofsOn = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-eskicati") < 0;

        const int R_GABLE = 1, R_MANS = 2, R_FLAT = 3;
        class RoofRow
        {
            public int type, piles = 1, count; public float k, low, r, r2, r3, depth, dn; public bool hip, gab; public Color slate;
        }
        /// <summary>Semtin hedef dağılımı (mansart, beşik, öteki): kota değil, sıranın uygunluğuyla (ROOFSTY ve RowStyle) çarpılan ağırlık. Uygunluktan sonra beklenen sonuç: Westminster 55/25/20, Soho 35/50/15, Chelsea 30/60/10, City 25/20/55.</summary>
        static readonly Vector3[] ROOFMIX = {
            default,
            new Vector3(.55f, .19f, .30f),   // Westminster
            new Vector3(.32f, .56f, .16f),   // Soho
            new Vector3(.50f, .42f, .16f),   // Chelsea
            new Vector3(.19f, .19f, .70f),   // City (yalnız tarihî yapılar)
            new Vector3(.25f, .45f, .30f) }; // nehir kıyısı
        static readonly Vector3[] ROOFZONE = { new Vector3(.5f, .3f, .2f), new Vector3(.3f, .55f, .15f), new Vector3(.2f, .7f, .1f), new Vector3(.25f, .5f, .25f), new Vector3(.15f, .55f, .3f) };   // semt kuralı olmayan yerler: Zone karakteri
        static readonly Vector3[] ROOFSTY = { new Vector3(.85f, 1.25f, .6f), new Vector3(1.35f, .65f, 1.1f), new Vector3(.4f, 1.6f, .3f), new Vector3(1.8f, .45f, .8f), new Vector3(1.5f, .12f, 1.6f) };   // GEOR STUC VICT MANS STON
        const float OVER = .32f, PARIN = .26f, STEEP = 2.62f, KNEE = .27f, COPW = .24f, COPH = .24f, RISEMAX = 3.9f;   // STEEP: tan 69°

        static bool RoofFit(Bld b) => !b.tower && !b.plainFront && !b.upper && b.step <= 0 && b.yb <= 1 && b.st >= GEOR && b.st <= STON && b.w >= 4 && b.d >= 5 && Mathf.Min(b.w, b.d) <= 30;

        // =====================================================================
        //  sıraları bul
        // =====================================================================
        /// <summary>a'nın ea, b'nin eb yan yüzü (2/3) ortak duvar mı? gap: aradaki açıklık.</summary>
        static bool Abut(Bld a, Bld b, float maxGap, out int ea, out int eb)
        {
            ea = eb = -1; if (Hypot(a.cx - b.cx, a.cz - b.cz) > (a.w + b.w) / 2 + 6) return false;
            for (int p = 2; p < 4; p++) for (int q = 2; q < 4; q++)
                {
                    var A = a.f[p].F; var Q = b.f[q].F; if (A.vx * Q.vx + A.vz * Q.vz > -.96f) continue; float la = a.f[p].len, lb = b.f[q].len; var ca = A.P(la / 2, 0); var cb = Q.P(lb / 2, 0); float dx = cb.x - ca.x, dz = cb.y - ca.y;
                    float gap = -(dx * A.vx + dz * A.vz), lat = Mathf.Abs(dx * A.ux + dz * A.uz); if (gap < -.35f || gap > maxGap || Mathf.Min(Mathf.Min(la, lb), (la + lb) / 2 - lat) < .7f * Mathf.Max(la, lb)) continue;
                    ea = p; eb = q; return true;
                }
            return false;
        }
        static bool RowMate(Bld a, Bld b) => Mathf.Abs(a.n - b.n) <= 1 && (a.st == STON) == (b.st == STON) && a.free == b.free;

        class Chain { public RoofRow row; public Dictionary<int, float> eave = new Dictionary<int, float>(); }
        static Dictionary<(int, int), Chain> chains; static (int, int) HKey(float x, float z) => (Mathf.RoundToInt(x * 20), Mathf.RoundToInt(z * 20));
        static int HouseN(Bld b) => Mathf.Min(Mathf.Max(1, JsRound((b.h - b.yb) / 3.2f)), Slim(b));
        /// <summary>Chelsea'de blok sınırını aşan yeni ev sıraları: karar yalnız sokak verisinden, bloklar hangi sırayla kurulursa kurulsun aynı.</summary>
        static void Chains()
        {
            chains = new Dictionary<(int, int), Chain>(); var L = new List<Bld>(); var shop = new List<bool>();
            foreach (var h in StreetZone.Houses) { var b = new Bld { cx = h.o.cx, cz = h.o.cz, w = h.o.hw * 2, d = h.o.hd * 2, a = Mathf.Atan2(h.o.s, h.o.c), h = h.h, st = h.st, level = true }; b.n = HouseN(b); Frames(b, null); if (h.st < 0 || !RoofFit(b)) continue; L.Add(b); shop.Add(h.shop); }
            var id = Groups(L, .95f, null);
            foreach (var g in id)
            {
                bool cross = false; foreach (int k in g) if (Mathf.Floor(L[k].cx / B) != Mathf.Floor(L[g[0]].cx / B) || Mathf.Floor(L[k].cz / B) != Mathf.Floor(L[g[0]].cz / B)) cross = true; if (!cross) continue;
                var c = new Chain(); var M = new List<Bld>(); var dd = new List<float>(); bool sh = false; foreach (int k in g) { M.Add(L[k]); sh |= shop[k]; Floors(L[k], shop[k]); dd.Add(L[k].d - (L[k].d > 6.3f && !shop[k] ? 1.35f : 0)); } c.row = RowStyle(M, ROOFMIX[Q_CHEL], sh); dd.Sort(); c.row.dn = dd[dd.Count / 2];
                foreach (var b in M) if (!c.eave.ContainsKey(b.n)) { var t = new List<float>(); foreach (var o in M) if (o.n == b.n) t.Add(o.Top); t.Sort(); c.eave[b.n] = t[t.Count / 2]; }
                foreach (var b in M) chains[HKey(b.cx, b.cz)] = c;
            }
        }

        /// <summary>Ortak duvarla bağlı ve uyumlu binaların grupları (dizin listeleri). link: bulunan komşuluklar.</summary>
        static List<List<int>> Groups(List<Bld> E, float zoneGap, System.Action<int, int, int, int> link)
        {
            int n = E.Count; var p = new int[n]; for (int k = 0; k < n; k++) p[k] = k; int R(int k) { while (p[k] != k) k = p[k] = p[p[k]]; return k; }
            for (int a = 0; a < n; a++) for (int b = a + 1; b < n; b++)
                { if ((E[a].face >= 0) != (E[b].face >= 0) || !Abut(E[a], E[b], E[a].face >= 0 || zoneGap > .9f ? .95f : .3f, out int ea, out int eb)) continue; link?.Invoke(a, b, ea, eb); if (RowMate(E[a], E[b])) p[R(a)] = R(b); }
            var map = new Dictionary<int, List<int>>(); var o = new List<List<int>>(); for (int k = 0; k < n; k++) { int r = R(k); if (!map.TryGetValue(r, out var l)) { map[r] = l = new List<int>(); o.Add(l); } l.Add(k); }
            return o;
        }

        static readonly List<Bld> roofQ = new List<Bld>();
        /// <summary>Üslup ve kat kesinleşince (Mass), cepheler üretilmeden önce: sıralar, çatı kararı, ortak saçak.</summary>
        static void RoofRows(Ctx x, List<Bld> L, int q, float dn)
        {
            roofQ.Clear(); var E = new List<Bld>(); bool hist = q == Q_WEST || q == Q_SOHO || q == Q_CHEL; if (chains == null && StreetZone.Block(x.i, x.j)) Chains();
            foreach (var b in L)
            {
                if (!RoofFit(b)) continue; bool pod = false; foreach (var o in L) if (o != b && o.tower && o.cx > b.cx - b.w / 2 && o.cx < b.cx + b.w / 2 && o.cz > b.cz - b.d / 2 && o.cz < b.cz + b.d / 2) pod = true; if (pod) continue;   // kulenin tabanı
                b.cov = 0; for (int e = 0; e < 4; e++) { bool c = b.f[e].kind == 0; for (int k = 0; k < 9 && !c; k++) { var p = b.f[e].F.P(b.f[e].len * (k + .5f) / 9, -.3f); foreach (var o in L) if (o != b && o.col != null && o.col.Contains(p.x, p.y, 0)) { c = true; break; } } if (c) b.cov |= 1 << e;
                    foreach (float u in new[] { .04f, b.f[e].len - .04f }) { var p = b.f[e].F.P(u, -.2f); foreach (var o in L) if (o != b && o.col != null && o.col.Contains(p.x, p.y, .02f)) b.cov |= 16 << e; } }   // 16: köşesinde komşu var, saçak taşmaz
                E.Add(b);
            }
            foreach (var b in E) if (b.face >= 0 && chains != null && chains.TryGetValue(HKey(b.cx, b.cz), out var c)) { int n = HouseN(b); if (!c.eave.TryGetValue(n, out float t)) continue; b.n = n; b.eave = t; b.row = c.row; }
            var nb = new Dictionary<Bld, Bld[]>(); foreach (var b in E) nb[b] = b.mate = new Bld[2];
            foreach (var g in Groups(E, 0, (a, b, ea, eb) => { E[a].mate[ea - 2] = E[b]; E[b].mate[eb - 2] = E[a]; }))
            {
                var M = new List<Bld>(); foreach (int k in g) if (E[k].row == null) M.Add(E[k]); if (M.Count == 0) continue;
                var F0 = M[0].f[0].F; M.Sort((a, b) => (a.cx * F0.ux + a.cz * F0.uz).CompareTo(b.cx * F0.ux + b.cz * F0.uz)); int c = M.Count;
                if (hist && c > 2)   // tarihî semt: iki komşusu aynı katta olan tek ev onlara uyar
                    for (int k = 1; k < c - 1; k++) if (M[k - 1].n == M[k + 1].n && M[k].n != M[k - 1].n && M[k - 1].n <= Mathf.Max(Slim(M[k]), M[k].n) && M[k - 1].n > 1) M[k].n = M[k - 1].n;
                if ((q == Q_WEST || q == Q_CHEL) && c > 2) { if (M[0].n < M[1].n && M[1].n <= Slim(M[0])) M[0].n = M[1].n; if (M[c - 1].n < M[c - 2].n && M[c - 2].n <= Slim(M[c - 1])) M[c - 1].n = M[c - 2].n; }   // uçta alçak ev kalmasın (yüksek köşe binası olabilir)
                bool shop = false; var tops = new float[c]; for (int k = 0; k < c; k++) { bool s = false; foreach (var f in M[k].f) s |= f.shop; shop |= s; Floors(M[k], s); tops[k] = M[k].Top; }
                for (int a = 0; a < c;)
                {   // aynı katlı ardışık evler: ortak saçak (ortanca)
                    int e = a; while (e + 1 < c && M[e + 1].n == M[a].n) e++; var t = new List<float>(); for (int k = a; k <= e; k++) t.Add(tops[k]); t.Sort(); if (e > a) for (int k = a; k <= e; k++) M[k].eave = t[t.Count / 2]; a = e + 1;
                }
                var row = RowStyle(M, q != Q_NONE ? ROOFMIX[q] : ROOFZONE[Zone(x.i, x.j, dn)], shop); foreach (var b in M) b.row = row;
            }
        }
        /// <summary>Floors'tan sonra: zemin üstü katlar orantılı ayarlanır, bina tepesi sıranın saçak kotuna oturur.</summary>
        static void EaveFit(Bld b)
        {
            if (b.eave <= 0) return; bool shop = false; foreach (var f in b.f) shop |= f.shop; float y1 = b.fy[1], g = y1 - b.yb, all = (b.eave - b.yb) / (b.Top - b.yb), g2 = shop ? g : b.n == 1 ? g * all : Mathf.Clamp(g * all, Mathf.Min(g, 3.3f), g * 1.12f);   // zemin kat: kapı ve dükkân sığacak kadar
            float y2 = b.yb + g2; if (b.n == 1) { if (!shop && all > .85f && all < 1.18f) b.fy[1] = b.eave; return; } float k = (b.eave - y2) / (b.Top - y1); if (k < .72f || k > 1.3f) return;
            for (int q = b.n; q >= 1; q--) b.fy[q] = y2 + (b.fy[q] - y1) * k; b.fy[b.n] = b.eave;
        }

        // =====================================================================
        //  karar
        // =====================================================================
        static RoofRow RowStyle(List<Bld> M, Vector3 mix, bool shop)
        {
            var m0 = M[0]; foreach (var b in M) if (b.cx < m0.cx - .01f || Mathf.Abs(b.cx - m0.cx) <= .01f && b.cz < m0.cz) m0 = b;
            float H(int k) => Geo.TH(m0.cx, m0.cz, 1200 + k); int c = M.Count; float w = 0, n = 0; var af = Vector3.zero; int vict = 0, para = 0, mans = 0, ston = 0; var ds = new List<float>(); float wmin = 99, dmin = 99;
            foreach (var b in M)
            {
                bool swap = c == 1 && LoneAcross(b); float bw = swap ? b.d : b.w, bd = swap ? b.w : b.d; w += bw; n += b.n; af += ROOFSTY[b.st]; ds.Add(bd); wmin = Mathf.Min(wmin, bw); dmin = Mathf.Min(dmin, bd);
                if (b.st == VICT) vict++; else if (b.st == MANS) mans++; else if (b.st == STON) ston++; else para++;
            }
            w /= c; n /= c; af /= c; ds.Sort(); float dep = ds[c / 2];
            var g = Vector3.Scale(mix, af);   // x mansart, y beşik, z öteki
            if (w < 6.5f) g.y *= 1.3f; if (w > 11) { g.x *= 1.35f; g.y *= .6f; }   // dar parsel beşik, geniş parsel mansart
            if (n >= 5) { g.x *= 1.3f; g.y *= .6f; } if (n <= 2.4f) { g.x *= .25f; g.y *= 1.4f; }
            if (dep > 16) g.y *= .45f; if (shop) g.x *= 1.15f; if (c >= 5) g.y *= 1.15f; if (vict * 2 > c) g.z *= .15f;
            if (dep > 24) g.y = 0; if (wmin < 4.3f || dmin < 5.6f || n < 1.9f) g.x = 0;
            float r = H(1) * (g.x + g.y + g.z); var row = new RoofRow { count = c, r = H(2), r2 = H(3), r3 = H(4), depth = dep }; row.type = r < g.x ? R_MANS : r < g.x + g.y ? R_GABLE : R_FLAT;
            bool tile = vict * 2 > c && row.type == R_GABLE && row.r2 >= .74f; row.slate = Mul(tile ? C(ROOFS[(int)(row.r * 5)]) : fSlate, .9f + .2f * H(5));
            if (row.type == R_MANS) { row.low = ston * 2 > c ? 3.1f : 2.45f + .25f * row.r3; row.k = Mathf.Tan((16 + 3.5f * row.r) * Mathf.Deg2Rad); row.gab = mans * 2 > c || row.r2 < .4f; }
            else
            {
                row.k = Mathf.Tan((para * 2 > c ? 30 + 4 * row.r3 : 32.5f + 5 * row.r3) * Mathf.Deg2Rad); row.piles = Mathf.Max(1, Mathf.CeilToInt(dep * row.k / 2 / RISEMAX)); if (para * 2 > c && dep >= 9.5f && row.r < .6f) row.piles = Mathf.Max(2, row.piles);   // Georgian: M çatı
                row.hip = M[0].free && row.r < .5f && row.type == R_GABLE; if (row.hip) row.piles = 1; row.gab = row.r2 < .6f;
            }
            return row;
        }
        /// <summary>Komşusuz binada mahya: belirgin uzun kenar boyunca; kareye yakınsa ana cepheye paralel. true: mahya binanın d ekseninde.</summary>
        static bool LoneAcross(Bld b)
        {
            if (b.mate != null && (b.mate[0] != null || b.mate[1] != null)) return false; if (b.w > b.d * 1.2f) return false; if (b.d > b.w * 1.2f) return true; return b.f[b.front].main && b.front >= 2;
        }

        // =====================================================================
        //  geometri
        // =====================================================================
        static void RoofOf(Ctx x, Bld b) { if (b.row != null) roofQ.Add(b); else Roof(x, b); }

        /// <summary>Blok cepheleri kesinleşince: sıraların ortak derinliği, sonra çatılar.</summary>
        static void RoofBuild(Ctx x)
        {
            foreach (var b in roofQ) if (b.row.dn == 0) { var t = new List<float>(); foreach (var o in roofQ) if (o.row == b.row && o.step >= 0) t.Add(o.f[2].len); if (t.Count == 0) t.Add(b.row.depth); t.Sort(); b.row.dn = t[t.Count / 2]; }
            foreach (var b in roofQ) { if (RoofTest != null) RoofMark(x); NewRoof(x, b); } foreach (var a in stackQ) a(); stackQ.Clear(); roofQ.Clear();
        }
        static readonly List<Vector2> prof = new List<Vector2>();   // (v, y) önden arkaya çatı kesiti
        static void NewRoof(Ctx x, Bld b)
        {
            var R = b.row; var fs = facS; float top = b.Top, r = Geo.TH(b.cx, b.cz, 870), r2 = Geo.TH(b.cx, b.cz, 871); bool lone = b.mate[0] == null && b.mate[1] == null, across = R.count == 1 && lone && LoneAcross(b);
            float[] PH = { .86f, .74f, .5f, .5f, .8f }; bool para = b.st != VICT || R.type != R_GABLE; float ph = PH[b.st];
            int e0 = across ? 2 : 0; if (b.f[e0 ^ 1].main || b.f[e0].kind != 1 && b.f[e0 ^ 1].kind == 1 && !b.f[e0].main) e0 ^= 1; int e1 = e0 ^ 1, a0 = across ? 0 : 2, a1 = a0 + 1;
            var F = b.f[e0].F; float L = b.f[e0].len, D = b.f[a0].len; bool St(int q) => b.f[q].kind == 1 && b.f[q].len > 2.2f; bool Cov(int q) => (b.cov >> q & 1) != 0; bool Sl(int q) => St(q) || b.f[q].kind == 2 && b.f[q].len > 2.2f && !Cov(q) && (across || q < 2 ? lone && R.count == 1 : b.mate[q - 2] == null);   // mansartta eğimli yüz: sokak ve komşusuz açık yüzler
            var slate = Mul(R.slate, .97f + .06f * r2); var wc = Mx(b.wall, .95f); if (b.st == STUC || b.st == STON) wc = Mt(Ct.Hex(WALLC[GEOR][(int)(b.seed * 5)]), FacGeo.BRICK);
            Vector3 P(float u, float v, float y) => F.P3(u, v, y); Vector3 nF = new Vector3(-F.vx, 0, -F.vz), nU = new Vector3(F.ux, 0, F.uz); var lead = Mt(fLead, FacGeo.METAL);
            void Slope(float ua, float ub, float va, float ya, float uc, float ud, float vb, float yb) => Rq(x.S, P(ua, va, ya), P(ub, va, ya), P(ud, vb, yb), P(uc, vb, yb), slate);   // (ua..ub, va) alt kenar, (uc..ud, vb) üst kenar
            void Flat(float ua, float ub, float va, float vb, float y) => fs.Q(P(ua, va, y), P(ub, va, y), P(ub, vb, y), P(ua, vb, y), Vector3.up, lead, new Vector4(ua, va, b.seed), new Vector4(ub, va, b.seed), new Vector4(ub, vb, b.seed), new Vector4(ua, vb, b.seed), default);
            float ridge;

            if (R.type == R_FLAT)
            {
                for (int q = 0; q < 4; q++) Par(b, q, 0, b.f[q].len, St(q) ? ph : .42f, !St(q) || b.st == VICT);
                FlatRoof(x, b.cx, b.cz, b.w - .4f, b.d - .4f, b.a, top, b.wall, Mul(b.wall, .5f), parapet: false, equip: b.st == STON && Mathf.Min(b.w, b.d) > 9); Stacks(x, b, b.f[a0].F, D, 0, top + .5f, r, r2, 1); RoofDone(x, b, top, top); return;
            }

            // uçlar: kırma mı (sokağa bakan mansart ucu, bağımsız kırma çatı, ana cephesi yanda olan köşe evi), duvar mı
            bool Hip(int q) => R.type == R_MANS ? Sl(q) : R.hip || R.piles == 1 && St(q) && b.f[q].main && !Cov(q);
            bool h0 = Hip(a0), h1 = Hip(a1), hip = h0 || h1; float U0 = 0, U1 = L; float yf0 = top, yb0 = top; prof.Clear();
            if (R.type == R_MANS)
            {
                bool sf = Sl(e0), sb = Sl(e1); float low = R.low, ins = low / STEEP, y0 = top + .02f, y1 = top + low, vA = sf ? KNEE : 0, vB = D - (sb ? KNEE : 0), vA1 = sf ? KNEE + ins : 0, vB1 = D - (sb ? KNEE + ins : 0), uA = h0 ? KNEE : 0, uB = L - (h1 ? KNEE : 0), uA1 = h0 ? KNEE + ins : 0, uB1 = L - (h1 ? KNEE + ins : 0);
                foreach (int q in new[] { e0, e1, a0, a1 }) if (Sl(q)) Par(b, q, 0, b.f[q].len, St(q) ? ph : .42f, b.st == VICT || !St(q));
                void Wall4(Vector3 a, Vector3 e, Vector3 c, Vector3 d, Vector3 n) { float w = (e - a).magnitude; fs.Q(a, e, c, d, n, wc, new Vector4(0, a.y, b.seed), new Vector4(w, e.y, b.seed), new Vector4(w, c.y, b.seed), new Vector4(0, d.y, b.seed), default); }
                if (sf) Slope(uA, uB, vA, y0, uA1, uB1, vA1, y1); else Wall4(P(uA, 0, top), P(uB, 0, top), P(uB1, 0, y1), P(uA1, 0, y1), nF);
                if (sb) Slope(uA, uB, vB, y0, uA1, uB1, vB1, y1); else Wall4(P(uA, D, top), P(uB, D, top), P(uB1, D, y1), P(uA1, D, y1), -nF);
                if (h0) Rq(x.S, P(uA, vA, y0), P(uA, vB, y0), P(uA1, vB1, y1), P(uA1, vA1, y1), slate); if (h1) Rq(x.S, P(uB, vA, y0), P(uB, vB, y0), P(uB1, vB1, y1), P(uB1, vA1, y1), slate);
                // kırılma hattında kurşun bant
                if (sf) FB(fs, F, uA1, uB1, vA1 - .05f, vA1 + .1f, y1 - .06f, y1 + .06f, lead, b.seed, 9); if (sb) FB(fs, b.f[e1].F, uA1, uB1, D - vB1 - .05f, D - vB1 + .1f, y1 - .06f, y1 + .06f, lead, b.seed, 9);
                foreach (int q in new[] { a0, a1 }) if (q == a0 ? h0 : h1) FB(fs, b.f[q].F, vA1, vB1, KNEE + ins - .05f, KNEE + ins + .1f, y1 - .06f, y1 + .06f, lead, b.seed, 9);
                float yr = y1, dn = R.dn - (sf ? KNEE + ins : 0) - (sb ? KNEE + ins : 0); bool inRow = R.count > 1 && !across, rowR = inRow && !hip && !sb; float rise = Upper(uA1, uB1, vA1, vB1, y1, R.k, inRow ? Mathf.Min(2.3f, dn / 2 * R.k) : 2.3f, h0, h1, rowR, ref yr); ridge = y1 + rise; float hr = rise / R.k; if (yr > y1 + .02f) FW(fs, b.f[e1].F, 0, L, 0, y1, yr, wc, b.seed);
                if (sf) prof.Add(new Vector2(vA, top)); prof.Add(new Vector2(vA1, y1)); prof.Add(new Vector2(vA1 + hr, ridge)); if (vB1 - vA1 - 2 * hr > .02f) prof.Add(new Vector2(vB1 - hr, ridge)); prof.Add(new Vector2(vB1, yr)); if (sb) prof.Add(new Vector2(vB, top));
                foreach (int q in new[] { e0, e1 }) if (!Sl(q) && b.f[q].kind == 2 && !Cov(q))
                    { int m = Mathf.Max(1, JsRound(L / 3.2f)); for (int k = 0; k < m; k++) { float u = L * (k + .5f) / m; if (u > uA1 + .9f && u < uB1 - .9f || !hip) Win(fs, b.f[q].F, u - .5f, u + .5f, -.03f, top + .7f, top + low - .55f, Ct.Hex(0xdcd9d0), 0, Geo.TH(F.ox + u, F.oz, 879)); } }   // sıranın arka duvarında çatı katı pencereleri
                foreach (int q in new[] { e0, e1, a0, a1 })
                {   // çatı pencereleri
                    if (!Sl(q) || (q == a0 && !h0) || (q == a1 && !h1)) continue; var f = b.f[q]; bool side = q >= 2 != across; float mg = KNEE + ins + .84f, m0 = side ? (Sl(Mathf.Min(e0, e1)) ? mg : 1.15f) : h0 ? mg : 1.45f, m1 = side ? (Sl(Mathf.Max(e0, e1)) ? mg : 1.15f) : h1 ? mg : 1.15f;
                    float av = f.len - m0 - m1; if (av < 0) { if (f.len > 3.4f && !hip) Dormer(fs, f.F, f.len / 2, .5f, top + .37f, low - .85f, 1.6f, b, R.gab); continue; }
                    int m = Mathf.Max(1, JsRound((av + 1.2f) / (2.6f + R.r2))); if (av < 1.7f) m = 1; for (int k = 0; k < m; k++) Dormer(fs, f.F, m == 1 ? m0 + av / 2 : m0 + av * k / (m - 1), .5f, top + .37f, low - .85f, 1.6f, b, R.gab);
                }
            }
            else if (hip)
            {   // kırma uçlu tek beşik: dört saçak aynı düzlemde başlar
                bool any = b.cov != 0; float s = para ? PARIN : any ? 0 : -OVER, uA = h0 ? s : 0, uB = L - (h1 ? s : 0), y = top + s * R.k;
                for (int q = 0; q < 4; q++) if ((q == a0 && !h0) || (q == a1 && !h1)) continue; else if (para) Par(b, q, 0, b.f[q].len, St(q) ? ph : .42f, !St(q)); else if (s < 0) FB(fs, b.f[q].F, q == a0 || q == a1 ? s : h0 ? s : 0, b.f[q].len - (q == a0 || q == a1 ? s : h1 ? s : 0), s, 0, y - .1f, y + .01f, b.trim, b.seed, 17);
                float yq = y, rise = Upper(uA, uB, s, D - s, y, R.k, 4.4f, h0, h1, false, ref yq); ridge = y + rise; float hr = rise / R.k; prof.Add(new Vector2(s, y)); prof.Add(new Vector2(s + hr, ridge)); if (D - 2 * s - 2 * hr > .02f) prof.Add(new Vector2(D - s - hr, ridge)); prof.Add(new Vector2(D - s, y));
            }
            else
            {   // beşik / çift beşik (M): kesit önden arkaya zikzak
                bool pf = para && St(e0), pb = para && St(e1); int m = R.piles; float k = R.k; if (R.dn < 7) m = 1; bool rowR = R.count > 1 && !across && !(pb && D < R.dn - .1f) && D > R.dn * .62f; float p = rowR ? R.dn / (2 * m) : D / (2 * m); float last = p * (2 * m - 1); bool deep = rowR && D > 2 * m * p + .01f && k * p / (D - last) < .46f; float Z(float v) { if (v >= last) return deep ? top + Mathf.Max(.02f, k * (2 * m * p - v)) : D > 2 * m * p + .01f ? top + k * p * Mathf.Max(0, (D - v) / (D - last)) : top + k * (2 * m * p - v); float t = v / (2 * p); t -= Mathf.Floor(t); return top + k * 2 * p * Mathf.Min(t, 1 - t); }
                float ov0 = pf ? PARIN : Cov(e0) || Cov(e0 + 4) ? 0 : -OVER, ov1 = pb ? PARIN : Cov(e1) || Cov(e1 + 4) || deep ? 0 : -OVER, kb = D > 2 * m * p + .01f ? k * p / (D - last) : k; if (Z(D) > top + .3f && !pb) ov1 = 0; ridge = top + k * p; const float GU = .2f;
                if (pf) Par(b, e0, 0, L, ph, false); if (pb) Par(b, e1, 0, L, ph, false);
                prof.Add(new Vector2(ov0, top + ov0 * k)); for (int q = 0; q < m; q++) { float va = p * (2 * q + 1), vg = p * (2 * q + 2); if (va < D - .05f) prof.Add(new Vector2(va, ridge)); if (q < m - 1 && vg < D - GU - .05f) { prof.Add(new Vector2(vg - GU, top + GU * k)); prof.Add(new Vector2(vg + GU, top + GU * k)); } }
                if (deep) prof.Add(new Vector2(2 * m * p - .02f / k, top + .02f)); float ye = ov1 < 0 ? top + ov1 * kb : ov1 > 0 ? Z(D - ov1) : Z(D); prof.Add(new Vector2(D - ov1, ye));
                for (int q = 0; q + 1 < prof.Count; q++) { var a = prof[q]; var e = prof[q + 1]; if (Mathf.Abs(a.y - e.y) < .01f) Flat(U0, U1, a.x, e.x, a.y); else if (a.y < e.y) Slope(U0, U1, a.x, a.y, U0, U1, e.x, e.y); else Slope(U0, U1, e.x, e.y, U0, U1, a.x, a.y); }
                if (ov0 < 0) FB(fs, F, 0, L, ov0, 0, top + ov0 * k - .1f, top + ov0 * k + .01f, b.trim, b.seed, 17); if (ov1 < 0) FB(fs, b.f[e1].F, 0, L, ov1, 0, top + ov1 * kb - .1f, top + ov1 * kb + .01f, b.trim, b.seed, 17);
                if (ye > top + .05f && ov1 == 0) FW(fs, b.f[e1].F, 0, L, 0, top, ye, wc, b.seed);
                for (int q = 0; q + 2 < prof.Count; q++) if (prof[q].y < ridge - .01f && prof[q + 1].y > ridge - .01f) FB(fs, F, 0, L, prof[q + 1].x - .11f, prof[q + 1].x + .11f, ridge - .06f, ridge + .07f, Mt(Mul(slate, .8f), FacGeo.CONC), b.seed, 11);   // mahya kiremidi
                if (m == 1 && !across) Solar(x, b, k, top, p); if (St(e0)) FrontFeature(p, k);
            }

            // uç duvarları ve ortak duvar harpuştası: bitişik ve aynı kesitli komşuyla aradaki duvarı yalnız biri çizer
            foreach (int q in new[] { a0, a1 })
            {
                if (q == a0 ? h0 : h1) continue; var o = across ? null : b.mate[q - 2]; bool flush = false; if (o != null && o.row == R && Mathf.Abs(o.Top - top) < .02f && Mathf.Abs(b.f[q].len - o.f[o.mate[0] == b ? 2 : 3].len) < .06f && (o.step < 0) == (b.step < 0))
                { var c0 = b.f[q].F.P(0, 0); var g = o.f[o.mate[0] == b ? 2 : 3]; var p0 = g.F.P(0, 0); var p1 = g.F.P(g.len, 0); flush = Mathf.Min(Hypot(p0.x - c0.x, p0.y - c0.y), Hypot(p1.x - c0.x, p1.y - c0.y)) < .12f && b.st == VICT == (o.st == VICT); }
                bool street = St(q) && para; float uo = street ? .29f : 0; if (street) Par(b, q, 0, b.f[q].len, ph, b.st == VICT);
                float u = q == a0 ? uo : L - uo; var nn = q == a0 ? -nU : nU;
                if (!flush) for (int s = 0; s + 1 < prof.Count; s++) { var a = prof[s]; var e = prof[s + 1]; Clip(ref a, ref e); if (e.x - a.x < .01f) continue; fs.Q(P(u, a.x, top), P(u, e.x, top), P(u, e.x, e.y), P(u, a.x, a.y), nn, wc, new Vector4(a.x, top, b.seed), new Vector4(e.x, top, b.seed), new Vector4(e.x, e.y, b.seed), new Vector4(a.x, a.y, b.seed), default); }
                if (flush && (b.cx > o.cx + .01f || Mathf.Abs(b.cx - o.cx) <= .01f && b.cz > o.cz)) continue; if (o != null && o.Top > top + .4f) continue; Coping(q == a0 ? u : u - COPW, q == a0 ? u + COPW : u);
            }
            void Clip(ref Vector2 a, ref Vector2 e) { if (a.x < 0 && e.x > 0) { a = Vector2.Lerp(a, e, -a.x / (e.x - a.x)); } if (e.x > D && a.x < D) e = Vector2.Lerp(a, e, (D - a.x) / (e.x - a.x)); }
            b.ridge = ridge; float rdg = ridge;
            if (R.type == R_GABLE && !hip) { int c = R.piles; float i0 = St(a0) && para ? .29f : 0, i1 = St(a1) && para ? .29f : 0; bool one = across; stackQ.Add(() => PartyStacks(x, b, a0, one ? a0 : a1, i0, i1, D, rdg, r, r2, c)); }
            else if (h0 && h1) Stacks(x, b, b.f[a0].F, D, L / 2 - .31f, ridge, r, r2, 1); else { int q = h0 ? a1 : a0, z = h1 ? a0 : a1, c = D > 9.5f ? 2 : 1; stackQ.Add(() => PartyStacks(x, b, q, z, 0, 0, D, rdg, r, r2, c)); }
            RoofDone(x, b, top, ridge); return;

            // ---- düşük eğimli üst çatı / kırma: taban dikdörtgeni, eğim k, en çok max yükseklik (fazlası kurşun düzlük)
            float Upper(float uA, float uB, float vA, float vB, float y, float k, float max, bool ha, bool hb, bool rowR, ref float yBack)
            {
                float half = (vB - vA) / 2, w = uB - uA, rise = rowR ? Mathf.Min(max, (vB - vA) * .9f * k) : Mathf.Min(half * k, max); float kh = k < .4f ? .43f : k * 1.12f; if (ha || hb) rise = Mathf.Min(rise, kh * w * (ha && hb ? .5f : .92f));   // dar kırma uçta tepe kurşun düzlük olur, eğim bozulmaz
                float i = rise / k, iu = Mathf.Min(i, w * (ha && hb ? .5f : .92f)), ca = uA + (ha ? iu : 0), cb = uB - (hb ? iu : 0), yr = y + rise; if (vB - vA < 2 * i - .01f) { yBack = yr - k * (vB - vA - i); Slope(uA, uB, vA, y, ca, cb, vA + i, yr); Slope(uA, uB, vB, yBack, ca, cb, vA + i, yr); return rise; }   // sıradan sığ ev: mahya sırayla aynı, arka duvar yükselir
                Slope(uA, uB, vA, y, ca, cb, vA + i, yr); Slope(uA, uB, vB, y, ca, cb, vB - i, yr); if (ha) Rq(x.S, P(uA, vA, y), P(uA, vB, y), P(ca, vB - i, yr), P(ca, vA + i, yr), slate); if (hb) Rq(x.S, P(uB, vA, y), P(uB, vB, y), P(cb, vB - i, yr), P(cb, vA + i, yr), slate);
                if (vB - vA - 2 * i > .02f) { if (cb - ca > .02f) Flat(ca, cb, vA + i, vB - i, yr); } else if (cb - ca > .3f) FB(fs, F, ca, cb, vA + i - .11f, vA + i + .11f, yr - .06f, yr + .07f, Mt(Mul(slate, .8f), FacGeo.CONC), b.seed, 11); return rise;
            }
            // ---- eğim yönünde yükselen ortak duvar başlığı
            void Coping(float ua, float ub)
            {
                int n = prof.Count; var c = Mx(b.wall, .9f); if (b.st == STUC) c = wc; var cap = Mt(Ct.Hex(0xa9a498), FacGeo.CONC); var pt = new List<Vector2>(); for (int q = 0; q < n; q++) { var a = prof[q]; if (q == 0 && a.x < 0) { var e = prof[1]; Clip(ref a, ref e); } if (q == n - 1 && a.x > D) { var e = a; a = prof[q - 1]; Clip(ref a, ref e); a = e; } pt.Add(a); }
                var of = new Vector2[n]; for (int q = 0; q < n; q++) { Vector2 N(int s) { var d = (pt[s + 1] - pt[s]).normalized; return new Vector2(-d.y, d.x); } var na = q > 0 ? N(q - 1) : N(0); var ne = q < n - 1 ? N(q) : N(n - 2); of[q] = pt[q] + (na + ne) * (COPH / (1 + Vector2.Dot(na, ne))); of[q].x = Mathf.Clamp(of[q].x, 0, D); }
                for (int q = 0; q + 1 < n; q++)
                {
                    Vector2 a = pt[q], e = pt[q + 1], a2 = of[q], e2 = of[q + 1]; var d = (e2 - a2).normalized; var nn = nF * d.y + Vector3.up * d.x; Vector4 T(float u, Vector2 z) => new Vector4(z.x, z.y, b.seed);
                    fs.Q(P(ua, a2.x, a2.y), P(ub, a2.x, a2.y), P(ub, e2.x, e2.y), P(ua, e2.x, e2.y), nn, cap, T(ua, a2), T(ub, a2), T(ub, e2), T(ua, e2), default);
                    foreach (float s in new[] { ua, ub }) fs.Q(P(s, a.x, a.y), P(s, e.x, e.y), P(s, e2.x, e2.y), P(s, a2.x, a2.y), s == ua ? -nU : nU, c, T(s, a), T(s, e), T(s, e2), T(s, a2), default);
                }
                fs.Q(P(ua, pt[0].x, pt[0].y), P(ub, pt[0].x, pt[0].y), P(ub, of[0].x, of[0].y), P(ua, of[0].x, of[0].y), nF, cap, default, default, default, default, default); fs.Q(P(ua, pt[n - 1].x, pt[n - 1].y), P(ub, pt[n - 1].x, pt[n - 1].y), P(ub, of[n - 1].x, of[n - 1].y), P(ua, of[n - 1].x, of[n - 1].y), -nF, cap, default, default, default, default, default);
            }
            // ---- sokak yamacı: sıra için tek düzen (alınlık / çatı penceresi / cam), evden eve küçük fark
            void FrontFeature(float p, float k)
            {
                if (L < 4.4f) return; float s = p * k; int kind = R.r3 < .38f && b.st == VICT ? 0 : R.r3 < .78f ? 1 : 2; if (r < .14f) kind = 2;
                float hd = Mathf.Min(1.45f, (p - .95f) * k - .46f); if (kind == 1 && hd < .92f) kind = 2; if (kind == 0 && s < 1.9f) kind = 2;
                if (kind == 0)
                {
                    float gw = Mathf.Min(L * .55f, 3.6f), gh = Mathf.Min(gw * .62f, s * .8f), uc = r2 < .5f ? gw / 2 + .95f : L - gw / 2 - .5f, vb = gh / k; if (gw > L - 1.6f) return;
                    fs.Tri(P(uc - gw / 2, -.05f, top - .05f), P(uc + gw / 2, -.05f, top - .05f), P(uc, -.05f, top + gh), nF, b.wall, b.seed);
                    foreach (float sg in new[] { -1f, 1f }) { Rq(x.S, P(uc + sg * (gw / 2 + .2f), -.35f, top - .16f), P(uc + sg * (gw / 2 + .2f), 0, top - .16f), P(uc, vb, top + gh), P(uc, -.35f, top + gh), slate); Barge(fs, F, uc + sg * (gw / 2 + .2f), uc, -.36f, top - .16f, top + gh, b.trim); }
                    Win(fs, F, uc - .38f, uc + .38f, -.08f, top + .25f, top + .25f + Mathf.Min(1f, gh * .45f), b.frame, 2, b.seed);
                }
                else if (kind == 1) { int m = L > 7.5f ? 2 : 1; for (int q = 0; q < m; q++) Dormer(fs, F, L * (q + .5f) / m, .95f, top + .95f * k - .06f, hd, (hd + (R.gab ? .46f : .1f)) / k, b, R.gab); }
                else for (int q = 0; q < (L > 6 ? 2 : 1); q++) { float u = L > 6 ? L * (.32f + .36f * q) : L * .5f, v0 = p * .35f, v1 = Mathf.Min(v0 + 1, p * .8f); Rq(x.S, P(u - .35f, v0, top + v0 * k + .06f), P(u + .35f, v0, top + v0 * k + .06f), P(u + .35f, v1, top + v1 * k + .06f), P(u - .35f, v1, top + v1 * k + .06f), Ct.Hex(0x2b3238)); }
            }
        }

        /// <summary>Bacalar (eski Roof()'takiyle aynı biçim): F ortak duvar çerçevesi, inn duvardan içeri kayma; piles > 1: her mahyada bir.</summary>
        static readonly List<System.Action> stackQ = new List<System.Action>(); const float FLUE = .6f, FLUEMAX = 3.2f;
        /// <summary>Ortak duvarın öbür yanındaki en yüksek çatı (yoksa -99).</summary>
        static float NextRidge(Ctx x, Bld b, int q, float D)
        {
            float y = -99; var F = b.f[q].F; foreach (var o in x.blds) { if (o == b || o.f == null) continue; for (int k = 1; k < 6; k++) { var p = F.P(D * k / 6, -.4f); float dx = p.x - o.cx, dz = p.y - o.cz, c = Mathf.Cos(o.a), s = Mathf.Sin(o.a); if (Mathf.Abs(dx * c - dz * s) < o.w / 2 && Mathf.Abs(dx * s + dz * c) < o.d / 2) { y = Mathf.Max(y, Mathf.Max(o.ridge, o.Top + .3f)); break; } } }
            return y;
        }
        /// <summary>Baca ağzı bitişik çatının altında kalmasın: gerekirse alçak komşunun duvarına geçer, yetmezse FLUEMAX'a kadar yükselir. Bütün mahyalar bilindikten sonra çağrılır.</summary>
        static void PartyStacks(Ctx x, Bld b, int q0, int q1, float i0, float i1, float D, float ridge, float r, float r2, int piles)
        {
            float own = ridge + .85f + .5f * r, n0 = NextRidge(x, b, q0, D) + FLUE, n1 = q1 == q0 ? n0 : NextRidge(x, b, q1, D) + FLUE; bool sw = n0 > own && n1 < n0 - .3f; float need = sw ? n1 : n0, up = need > own && need - own <= FLUEMAX ? need - own : 0;
            if (RoofTest != null) RoofMark(x); Stacks(x, b, b.f[sw ? q1 : q0].F, D, sw ? i1 : i0, ridge, r, r2, piles, up); if (RoofTest != null && b.st <= MANS) StackDone(x, b, sw, up, need - own - up);
        }
        static void Stacks(Ctx x, Bld b, Fr F0, float D, float inn, float ridge, float r, float r2, int piles, float up = 0)
        {
            if (b.st > MANS) return; var fs = facS; var F = F0.At(0, inn); float top = b.Top, yt = ridge + .85f + .5f * r + up; var bc = Mt(b.st == STUC && r2 < .5f ? b.wall : Mul(b.st == STUC ? C(WALLC[GEOR][1]) : b.wall, .86f), b.st == STUC && r2 < .5f ? FacGeo.RENDER : FacGeo.BRICK); int nc = D > 9.5f && inn < 1 ? 2 : 1;
            for (int k = 0; k < nc; k++)
            {
                float uc = nc == 1 ? D * .5f : D * (piles == 1 ? .29f + .42f * k : piles == 2 ? .25f + .5f * k : .17f + .66f * k), cw = .75f + .35f * Geo.TH(b.cx, b.cz + k, 874); FB(fs, F, uc - cw, uc + cw, .02f, .62f, top - .1f, yt, bc, b.seed, 11 | 4); var B = new Fr(F.P(0, .62f).x, F.P(0, .62f).y, F.ux, F.uz, -F.vx, -F.vz); FW(fs, B, uc - cw, uc + cw, 0, top - .1f, yt, bc, b.seed);
                FB(fs, F, uc - cw - .06f, uc + cw + .06f, inn > 0 ? -.05f : 0, .69f, yt - .22f, yt - .08f, bc, b.seed); int np = 2 + (int)(cw * 2.6f); for (int q = 0; q < np; q++) { var p = F.P(uc - cw + .2f + (2 * cw - .4f) * q / Mathf.Max(1, np - 1), .32f); float h = .32f + .38f * Geo.TH(p.x, p.y, 875); if (Geo.TH(p.x, p.y, 876) < .1f) continue; x.S.Tube(p.x, yt, p.y, .115f, h, Geo.TH(p.x, p.y, 877) < .8f ? fPot : Ct.Hex(0xb9ad93), 6, .85f); }
                if (k == 0 && r2 < .45f) { var p = F.P(uc, .32f); x.S.OBox(p.x, p.y, .035f, .035f, 0, yt, yt + 1.7f, cVent); x.S.OBox(p.x, p.y, .03f, .95f, b.a + r2, yt + 1.6f, yt + 1.63f, cVent); foreach (float o in new[] { -.4f, -.2f, 0f, .2f, .4f }) { var a = new Vector2(p.x + Mathf.Sin(b.a + r2) * o, p.y + Mathf.Cos(b.a + r2) * o); x.S.OBox(a.x, a.y, .5f, .02f, b.a + r2, yt + 1.6f, yt + 1.62f, cVent); } }
            }
        }
    }
}
