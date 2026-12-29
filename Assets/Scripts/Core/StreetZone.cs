using System;
using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Organik sokak bölgesi (Unity'ye özel; Chelsea pilotu). Izgaranın i −15..−11, j 5..9 blokları arasındaki sokakları kapanır, yerlerini
    /// gerçek genişlikli kıvrımlı sokaklar alır; bölgenin çevre yolları ve çapraz caddeler (King's Road, Fulham Road…) aynen kalır.
    /// Veri: Resources/ChelseaStreets.json. TEK AYAR: oradaki "acik" (false → eski ızgara, tek bir köşe bile değişmez); denemek için -eskiizgara.
    /// Asfalt sınırı tek kaynaktan gelir: Asphalt(x, z) = asfalta işaretli uzaklık (eksi: yolda). Zemin, bordür, çizgiler, yükseklik,
    /// yaya yolları ve testler hep onu okur. Bina yerleşimi ve blok Rng'si değişmez; sokağın üstünde kalan binalar "kalkan" listesindedir.
    /// </summary>
    public static class StreetZone
    {
        [Serializable] class SD { public string ad; public float hw; public bool ana; public string[] dugum; public int[] idx; public float[] pts; }
        [Serializable] class RD { public string ad; public float[] r, yol; public float hw; }
        [Serializable] class Data { public bool acik; public SD[] sokak; public float[] kalkan, ev, gecit; public RD[] meydan, mews; }

        public const int I0 = -15, I1 = -11, J0 = 5, J1 = 9;
        public const float X0 = I0 * B, X1 = (I1 + 1) * B, Z0 = J0 * B, Z1 = (J1 + 1) * B, TRIM = 10;
        public static readonly bool On;
        static readonly Data D;

        public class Street { public string name; public float hw; public bool major; public Vector2[] p; public float[] cum; public int[] node; public float[] ns; public float Len => cum[cum.Length - 1]; }
        /// <summary>grid: ızgara düğümünde (I,J) — bölge kenarında kapı, içeride cadde ucu; k ≥ 0: k. caddenin s noktasında; mid: V(I,J) parçasının ortasında kapı.</summary>
        public class Node
        {
            public string id; public Vector2 p; public bool grid, mid; public int I, J, k = -1, end = -1, endDn; public float s; public int through = -1; public Vector2Int into;
            public readonly List<int> outs = new List<int>(); public Car holder; public float held;
            public bool Gate => (grid && end < 0) || mid; public bool Main => k >= 0 || Gate;
        }
        /// <summary>Yönlü sokak parçası (2n ve 2n+1 aynı parçanın iki yönü): şerit çizgisi, iki uçta kavşak payı kısaltılmış.</summary>
        public class Dir { public int a, b, st; public float s0, s1; public Vector2[] c, lane; public float[] cum; public float Len => cum[cum.Length - 1]; }
        /// <summary>Yaya geçişi: a, b kaldırımdaki uçlar; la/lb kaldırım döngüsü, ta/tb oradaki yer. lb &lt; 0: dış bloğa (bi, bj, bt).</summary>
        public class Cross { public Vector2 a, b; public int la, lb; public float ta, tb, hw; public bool zebra, ave; public int bi, bj, side; public float bt; public Vector2 c, u; public float half; }
        public class Loop { public Vector2[] p, n; public float[] cum; public float Len; }

        public static readonly List<Street> Streets = new List<Street>();
        public static readonly List<Node> Nodes = new List<Node>();
        public static readonly List<Dir> Dirs = new List<Dir>();
        public static readonly List<Cross> Crosses = new List<Cross>();
        /// <summary>Kaldırım döngüsüne değen geçişler (yaya güncellemesi her karede yalnız bunlara bakar).</summary>
        public static List<Cross>[] ByLoop;
        /// <summary>Kaldırım yürüyüş döngüleri (bordürden 1,5 m) ve bordür çizgileri (kapalı/açık).</summary>
        public static readonly List<Loop> Loops = new List<Loop>(), Kerbs = new List<Loop>();
        /// <summary>face: ön cephe (0: −v, 1: +v); shop: zemin katı dükkân; mews: ara sokakta alçak ev.</summary>
        public struct House { public Col o; public float h; public int st, face; public bool shop, mews; }
        public static readonly List<House> Houses = new List<House>();
        /// <summary>Yaya geçitleri (x0,z0,x1,z1).</summary>
        public static readonly List<Vector4> Passages = new List<Vector4>();
        /// <summary>Bahçe meydanı: r çitli bahçe (x0,z0,x1,z1), çevresinde RING m taş yürüyüş yolu, link en yakın sokağa patika.</summary>
        public struct Square { public string name; public Vector4 r, link; }
        /// <summary>Ahır sokağı (mews): a sokak kenarındaki ağız, b dip; kaldırım düzeyinde parke taşı, araç ağına bağlı değil.</summary>
        public struct Lane { public string name; public Vector2 a, b; public float hw; public Vector4 Seg => new Vector4(a.x, a.y, b.x, b.y); }
        public const float RING = 3.2f;
        public static readonly List<Square> Squares = new List<Square>(); public static readonly List<Lane> Mews = new List<Lane>();

        static StreetZone()
        {
            var t = Resources.Load<TextAsset>("ChelseaStreets"); if (!t) return;
            D = JsonUtility.FromJson<Data>(t.text); On = D.acik && Array.IndexOf(Environment.GetCommandLineArgs(), "-eskiizgara") < 0;
        }

        // ---------- hızlı sorgular (kapalıyken hepsi false) ----------
        public static bool ClosedH(int i, int j) => On && i >= I0 && i <= I1 && j > J0 && j <= J1;
        public static bool ClosedV(int i, int j) => On && j >= J0 && j <= J1 && i > I0 && i <= I1;
        public static bool Block(int i, int j) => On && i >= I0 && i <= I1 && j >= J0 && j <= J1;
        public static bool In(float x, float z) => On && x > X0 && x < X1 && z > Z0 && z < Z1;
        /// <summary>Çevre yollarının iç kenarına uzaklık (artı: içeride). Bu dikdörtgenin zeminini bölge, dışını eski üretici döşer.</summary>
        public static float Inner(float x, float z) => Mathf.Min(Mathf.Min(x - X0, X1 - x), Mathf.Min(z - Z0, Z1 - z)) - RW;
        /// <summary>Çevre düğümünde bölgeye giren sokak var mı (dx, dz: düğümden kol yönü).</summary>
        public static bool Arm(int I, int J, int dx, int dz)
        {
            if (!On || I < I0 || I > I1 + 1 || J < J0 || J > J1 + 1) return false; Ready();
            foreach (var n in Nodes) if (n.grid && n.end < 0 && n.I == I && n.J == J && n.into.x == dx && n.into.y == dz) return true;
            return false;
        }

        /// <summary>Dar sokak (asfalt 6 m'den az) trafik için tek yön: ters yönlü parçaya araç girmez. Oyuncuya ve GPS'e kapalı değildir.</summary>
        public static bool Wrong(int dir) => (dir & 1) == 1 && D.sokak[Dirs[dir].st].hw < 3;

        // ---------- mesafe alanı ----------
        const float H = .5f, PAD = 10; const int NG = (int)((X1 - X0 + 2 * PAD) / H) + 1; const float FAR = 30;
        static float[] fa, fs, fv;   // asfalt, yeni sokaklar, caddeler
        static bool ready, building;
        static float Bil(float[] f, float x, float z)
        {
            Ready(); float u = (x - X0 + PAD) / H, v = (z - Z0 + PAD) / H; if (u < 0 || v < 0 || u >= NG - 1 || v >= NG - 1) return FAR;
            int a = (int)u, b = (int)v; u -= a; v -= b; int k = b * NG + a;
            return Mathf.Lerp(Mathf.Lerp(f[k], f[k + 1], u), Mathf.Lerp(f[k + NG], f[k + NG + 1], u), v);
        }
        public static float Asphalt(float x, float z) => Bil(fa, x, z);
        /// <summary>Yeni sokakların asfaltına uzaklık (caddeler ve çevre yolları hariç).</summary>
        public static float StreetD(float x, float z) => Bil(fs, x, z);
        public static float AveD(float x, float z) => Bil(fv, x, z);
        /// <summary>Eski üreticinin eşyasını uzak tutan alan: yeni sokaklar ve yeni evler.</summary>
        public static float Keep(float x, float z)
        {
            float d = StreetD(x, z); if (d > 0 && d < 5 && AveD(x, z) > 0 && Inner(x, z) > 0) d = Mathf.Min(d, Asphalt(x, z) - .3f);   // köşe yuvarlaması
            foreach (var h in Houses) { float q = ColD(h.o, x, z) + 1.5f; if (q < d) d = q; }
            foreach (var p in Passages) d = Mathf.Min(d, SegD(p, x, z) - .6f); return Mathf.Min(d, PavedD(x, z) - .3f);
        }
        /// <summary>Bahçe meydanının bahçesine uzaklık (eksi: içeride).</summary>
        public static float SquareD(Vector4 r, float x, float z) => Mathf.Max(Mathf.Max(r.x - x, x - r.z), Mathf.Max(r.y - z, z - r.w));
        /// <summary>Mews taşına, meydanın çevre yoluna ve patikasına uzaklık (eksi: üstünde).</summary>
        public static float PavedD(float x, float z)
        {
            float d = 99; foreach (var m in Mews) d = Mathf.Min(d, SegD(m.Seg, x, z) - m.hw);
            foreach (var q in Squares) d = Mathf.Min(d, Mathf.Min(SquareD(q.r, x, z) - RING, SegD(q.link, x, z) - 1.3f)); return d;
        }
        /// <summary>Cephenin bakacağı yere uzaklık: asfalt, mews ya da meydan yolu.</summary>
        public static float FrontD(float x, float z) => Mathf.Min(Asphalt(x, z), PavedD(x, z) + 1.5f);
        public static float SegD(Vector4 p, float x, float z)
        { float ex = p.z - p.x, ez = p.w - p.y, t = Mathf.Clamp01(((x - p.x) * ex + (z - p.y) * ez) / (ex * ex + ez * ez)); return Hypot(x - p.x - ex * t, z - p.y - ez * t); }
        public static float ColD(Col o, float x, float z)
        { float dx = x - o.cx, dz = z - o.cz, u = Mathf.Abs(dx * o.c - dz * o.s) - o.hw, v = Mathf.Abs(dx * o.s + dz * o.c) - o.hd; return Hypot(Mathf.Max(u, 0), Mathf.Max(v, 0)) + Mathf.Min(Mathf.Max(u, v), 0); }
        public static bool Removed(float cx, float cz) { for (int k = 0; k < D.kalkan.Length; k += 7) if (Mathf.Abs(D.kalkan[k] - cx) < .06f && Mathf.Abs(D.kalkan[k + 1] - cz) < .06f) return true; return false; }
        public static int RemovedCount => D.kalkan.Length / 7;

        static float Smin(float a, float b, float k) { float h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k; return Mathf.Min(a, b) - h * h * k / 4; }

        public static void Ready()
        {
            if (ready || building || !On) return; building = true; var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var h in Chunk(D.ev, 8)) Houses.Add(new House { o = new Col { cx = h[0], cz = h[1], hw = h[2], hd = h[3], c = h[4], s = h[5], h = h[6] }, h = h[6], st = (int)h[7] % 10, shop = ((int)h[7] / 10 & 1) != 0, mews = ((int)h[7] / 10 & 2) != 0, face = (int)h[7] / 40 });
            foreach (var g in Chunk(D.gecit, 4)) Passages.Add(new Vector4(g[0], g[1], g[2], g[3]));
            Vector4 V4(float[] a) => new Vector4(a[0], a[1], a[2], a[3]); if (D.meydan != null) foreach (var q in D.meydan) Squares.Add(new Square { name = q.ad, r = V4(q.r), link = V4(q.yol) });
            if (D.mews != null) foreach (var q in D.mews) Mews.Add(new Lane { name = q.ad, a = new Vector2(q.r[0], q.r[1]), b = new Vector2(q.r[2], q.r[3]), hw = q.hw });
            BuildNet(); BuildField(); Contours(0, Kerbs, false); Contours(1.5f, Loops, true); BuildCrosses(); ByLoop = new List<Cross>[Loops.Count]; for (int k = 0; k < ByLoop.Length; k++) ByLoop[k] = Crosses.FindAll(c => c.la == k || c.lb == k); ready = true; building = false;
            Debug.Log($"[AsfaltSehir] sokak bölgesi: {Streets.Count} sokak, {Dirs.Count / 2} parça, {Nodes.Count} düğüm, {Loops.Count} kaldırım döngüsü, {Crosses.Count} yaya geçişi, {sw.ElapsedMilliseconds} ms");
        }
        static IEnumerable<float[]> Chunk(float[] a, int n) { if (a != null) for (int k = 0; k + n <= a.Length; k += n) { var o = new float[n]; Array.Copy(a, k, o, 0, n); yield return o; } }

        // ---------- ağ ----------
        static void BuildNet()
        {
            var id = new Dictionary<string, int>(); var cnt = new Dictionary<string, int>();
            foreach (var s in D.sokak) for (int k = 0; k < s.dugum.Length; k++) { cnt.TryGetValue(s.dugum[k], out int c); cnt[s.dugum[k]] = c + (k == 0 || k == s.dugum.Length - 1 ? 1 : 2); }
            foreach (var s in D.sokak)
            {
                int n = s.pts.Length / 2; var S = new Street { name = s.ad, hw = s.hw, major = s.ana, p = new Vector2[n], cum = new float[n] };
                for (int q = 0; q < n; q++) { S.p[q] = new Vector2(s.pts[q * 2], s.pts[q * 2 + 1]); if (q > 0) S.cum[q] = S.cum[q - 1] + (S.p[q] - S.p[q - 1]).magnitude; }
                var ids = new List<int>(); var ns = new List<float>(); int si = Streets.Count; Streets.Add(S);
                for (int k = 0; k < s.dugum.Length; k++)
                {
                    string nm = s.dugum[k]; bool tip = k == 0 || k == s.dugum.Length - 1; if (cnt[nm] == 2 && !tip && !AveEnd(S.p[s.idx[k]])) continue;   // yalnız biçim noktası (cadde ucu ise gerçek kavşak)
                    if (!id.TryGetValue(nm, out int ni)) { ni = id[nm] = Nodes.Count; Nodes.Add(MakeNode(nm, S.p[s.idx[k]])); }
                    if (!tip && Nodes[ni].through < 0 && Nodes[ni].k < 0) Nodes[ni].through = si; ids.Add(ni); ns.Add(S.cum[s.idx[k]]);
                }
                S.node = ids.ToArray(); S.ns = ns.ToArray();
            }
            for (int si = 0; si < Streets.Count; si++)
            {
                var S = Streets[si];
                for (int k = 0; k + 1 < S.node.Length; k++)
                {
                    float s0 = S.ns[k], s1 = S.ns[k + 1]; var run = Run(S.p, S.cum, s0, s1); int a = S.node[k], b = S.node[k + 1];
                    foreach (bool rev in new[] { false, true })
                    {
                        var c = (Vector2[])run.Clone(); if (rev) Array.Reverse(c); var d = new Dir { a = rev ? b : a, b = rev ? a : b, st = si, s0 = s0, s1 = s1, c = c };
                        Nodes[d.a].outs.Add(Dirs.Count); Dirs.Add(d);
                    }
                }
            }
            foreach (var d in Dirs)
            {
                float L = Cum(d.c)[d.c.Length - 1], ta = Mathf.Min(Trim(Nodes[d.a]), L * .36f), tb = Mathf.Min(Trim(Nodes[d.b]), L * .36f), off = LaneOff(Streets[d.st]);
                var c = Run(d.c, Cum(d.c), ta, L - tb); var l = new Vector2[c.Length];
                for (int q = 0; q < c.Length; q++) { var t = (c[Mathf.Min(q + 1, c.Length - 1)] - c[Mathf.Max(q - 1, 0)]).normalized; l[q] = c[q] + new Vector2(t.y, -t.x) * off; }
                d.lane = l; d.cum = Cum(l);
            }
            foreach (var n in Nodes) if (n.grid && n.end < 0) { var q = Dirs[n.outs[0]].c; var t = q[Mathf.Min(6, q.Length - 1)] - q[0]; n.into = n.I == I0 ? new Vector2Int(1, 0) : n.I == I1 + 1 ? new Vector2Int(-1, 0) : new Vector2Int(0, n.J == J0 ? 1 : -1); }
                else if (n.mid) n.into = new Vector2Int(1, 0);
        }
        public static float LaneOff(Street s) => s.major ? 1.95f : Mathf.Min(2.1f, s.hw / 2);
        public static float Trim(Node n) => n.Main || n.end >= 0 ? TRIM + 1 : 9;
        static bool AveEnd(Vector2 p)
        { int I = JsRound(p.x / B), J = JsRound(p.y / B); return Mathf.Abs(p.x - I * B) < .05f && Mathf.Abs(p.y - J * B) < .05f && I > I0 && I <= I1 && J > J0 && J <= J1 && Net.AVN.ContainsKey((I, J)); }
        static Node MakeNode(string nm, Vector2 p)
        {
            var n = new Node { id = nm, p = p }; int I = JsRound(p.x / B), J = JsRound(p.y / B);
            if (Mathf.Abs(p.x - I * B) < .05f && Mathf.Abs(p.y - J * B) < .05f)
            {
                n.grid = true; n.I = I; n.J = J;
                if (Net.AVN.TryGetValue((I, J), out var L) && I > I0 && I <= I1 && J > J0 && J <= J1) foreach (var e in L) { n.end = e.k; n.endDn = e.dn; }   // içerideki cadde ucu
                return n;
            }
            if (Mathf.Abs(p.x - X0) < .05f) { n.mid = true; n.I = I0; n.J = Mathf.FloorToInt(p.y / B); return n; }
            float bd = 1.2f;
            for (int k = 0; k < Net.AVE.Count; k++) foreach (var g in Net.AVE[k].segs)
                { float t = Clamp((p.x - g.ax) * g.dx + (p.y - g.az) * g.dz, 0, g.len), d = Hypot(p.x - g.ax - g.dx * t, p.y - g.az - g.dz * t); if (d < bd) { bd = d; n.k = k; n.s = g.s0 + t; } }
            return n;
        }
        public static float[] Cum(Vector2[] p) { var c = new float[p.Length]; for (int q = 1; q < p.Length; q++) c[q] = c[q - 1] + (p[q] - p[q - 1]).magnitude; return c; }
        public static Vector2 At(Vector2[] p, float[] cum, float s, out Vector2 dir)
        {
            int lo = 0, hi = p.Length - 2; while (lo < hi) { int m = (lo + hi + 1) >> 1; if (cum[m] <= s) lo = m; else hi = m - 1; }
            var e = p[lo + 1] - p[lo]; float l = e.magnitude; dir = l > 1e-5f ? e / l : Vector2.right; return p[lo] + dir * Clamp(s - cum[lo], 0, l);
        }
        static Vector2[] Run(Vector2[] p, float[] cum, float s0, float s1)
        { var o = new List<Vector2> { At(p, cum, s0, out _) }; for (int q = 0; q < p.Length; q++) if (cum[q] > s0 + .05f && cum[q] < s1 - .05f) o.Add(p[q]); o.Add(At(p, cum, s1, out _)); return o.ToArray(); }

        // ---------- alanın kurulması ----------
        static void BuildField()
        {
            int N = NG * NG; fa = new float[N]; fs = new float[N]; fv = new float[N]; var g = new float[N]; for (int k = 0; k < N; k++) fa[k] = fs[k] = fv[k] = g[k] = FAR;
            // 1) çevre yolları: açık parçalar + düğüm kareleri
            void Box(float x0, float z0, float x1, float z1)
            {
                // FAR'dan uzağı zaten değişmez: yalnız çevresindeki hücreler
                int Lo(float w, float o) => Mathf.Clamp((int)((w - FAR - o + PAD) / H), 0, NG); int Hi(float w, float o) => Mathf.Clamp((int)((w + FAR - o + PAD) / H) + 2, 0, NG);
                for (int b = Lo(z0, Z0), b1 = Hi(z1, Z0); b < b1; b++) for (int a = Lo(x0, X0), a1 = Hi(x1, X0); a < a1; a++)
                    { float x = X0 - PAD + a * H, z = Z0 - PAD + b * H, u = Mathf.Max(x0 - x, x - x1), v = Mathf.Max(z0 - z, z - z1), d = Hypot(Mathf.Max(u, 0), Mathf.Max(v, 0)) + Mathf.Min(Mathf.Max(u, v), 0); int k = b * NG + a; if (d < fa[k]) fa[k] = d; }
            }
            foreach (int J in new[] { J0, J1 + 1 }) for (int i = I0; i <= I1; i++) if (!Net.HClosed(i, J)) Box(i * B - RW, J * B - RW, (i + 1) * B + RW, J * B + RW);
            foreach (int I in new[] { I0, I1 + 1 }) for (int j = J0; j <= J1; j++) if (!Net.VClosed(I, j)) Box(I * B - RW, j * B - RW, I * B + RW, (j + 1) * B + RW);
            int ru0 = NG, ru1 = -1, rv0 = NG, rv1 = -1;   // son çizginin dokunduğu hücreler
            void Line(Vector2[] p, float hw, float[] dst)
            {
                float M = 13 + hw;
                for (int q = 0; q + 1 < p.Length; q++)
                {
                    Vector2 a = p[q], b = p[q + 1]; if (Mathf.Max(a.x, b.x) < X0 - PAD - M || Mathf.Min(a.x, b.x) > X1 + PAD + M || Mathf.Max(a.y, b.y) < Z0 - PAD - M || Mathf.Min(a.y, b.y) > Z1 + PAD + M) continue;
                    int u0 = Mathf.Max(0, (int)((Mathf.Min(a.x, b.x) - M - X0 + PAD) / H)), u1 = Mathf.Min(NG - 1, (int)((Mathf.Max(a.x, b.x) + M - X0 + PAD) / H) + 1), v0 = Mathf.Max(0, (int)((Mathf.Min(a.y, b.y) - M - Z0 + PAD) / H)), v1 = Mathf.Min(NG - 1, (int)((Mathf.Max(a.y, b.y) + M - Z0 + PAD) / H) + 1);
                    ru0 = Mathf.Min(ru0, u0); ru1 = Mathf.Max(ru1, u1); rv0 = Mathf.Min(rv0, v0); rv1 = Mathf.Max(rv1, v1); float ex = b.x - a.x, ez = b.y - a.y, l2 = ex * ex + ez * ez + 1e-9f;
                    for (int v = v0; v <= v1; v++) for (int u = u0; u <= u1; u++)
                        { float x = X0 - PAD + u * H - a.x, z = Z0 - PAD + v * H - a.y, t = Mathf.Clamp01((x * ex + z * ez) / l2); x -= ex * t; z -= ez * t; float d = Mathf.Sqrt(x * x + z * z) - hw; int k = v * NG + u; if (d < dst[k]) dst[k] = d; }
                }
            }
            void Merge(float k0, float[] into) { for (int v = rv0; v <= rv1; v++) for (int k = v * NG + ru0; k <= v * NG + ru1; k++) { if (g[k] < into[k]) into[k] = g[k]; if (g[k] < FAR) fa[k] = Smin(fa[k], g[k], k0); } }
            void Reset() { for (int v = rv0; v <= rv1; v++) for (int k = v * NG + ru0; k <= v * NG + ru1; k++) g[k] = FAR; ru0 = rv0 = NG; ru1 = rv1 = -1; }
            foreach (var A in Net.AVE) foreach (var run in A.roadRuns)
                {
                    bool near = false; foreach (var p in run) near |= p.x > X0 - 40 && p.x < X1 + 40 && p.y > Z0 - 40 && p.y < Z1 + 40; if (!near) continue;
                    Reset(); Line(run, RW, g); Merge(3, fv);
                }
            // King's Road'un batı girişi: (−15,8) düğümüne gelen ızgara sokağıyla aynı çizgide; kuzey bordürü basamak yapmasın, sokağın bordüründen caddeninkine sürsün
            Box(X0 - RW, 8 * B - RW, X0 + 30, 8 * B + RW);
            // çevre yoluyla küçük yarıçap: köşedeki geçit ve hissedilir zemin yerinde kalsın
            foreach (var S in Streets) { Reset(); Line(S.p, S.hw, g); for (int v = rv0; v <= rv1; v++) for (int k = v * NG + ru0; k <= v * NG + ru1; k++) { if (g[k] < fs[k]) fs[k] = g[k]; if (g[k] >= FAR) continue; float x = X0 - PAD + k % NG * H, z = Z0 - PAD + k / NG * H; fa[k] = Smin(fa[k], g[k], Inner(x, z) < 9 ? 2.5f : 5); } }
            // 2) yola gömülü küçük kaldırım adacıkları
            var seen = new bool[N]; var st = new List<int>();
            for (int k = 0; k < N; k++)
            {
                if (seen[k] || fa[k] <= 0) continue; st.Clear(); st.Add(k); seen[k] = true;
                for (int h = 0; h < st.Count; h++) { int c = st[h], a = c % NG, b = c / NG; void Go(int aa, int bb) { if (aa < 0 || bb < 0 || aa >= NG || bb >= NG) return; int q = bb * NG + aa; if (!seen[q] && fa[q] > 0) { seen[q] = true; st.Add(q); } } Go(a + 1, b); Go(a - 1, b); Go(a, b + 1); Go(a, b - 1); }
                if (st.Count * H * H < 18) foreach (int c in st) fa[c] = -.4f;
            }
        }

        // ---------- eş uzaklık çizgileri ----------
        /// <summary>Alanın iso değerindeki çizgileri zincirlenmiş ve ~1,2 m aralıkla örneklenmiş. n: kaldırıma doğru birim yön. ped: çevre yolunda kapalı parçada da döngü kapanır.</summary>
        static void Contours(float iso, List<Loop> res, bool ped)
        {
            int o = (int)(PAD / H), m = NG - 2 * o; float V(int a, int b) { float f = fa[(b + o) * NG + a + o]; return (ped ? Mathf.Min(f, Inner(X0 + a * H, Z0 + b * H)) : f) - iso; }
            var next = new Dictionary<int, List<int>>(); var pos = new Dictionary<int, Vector2>();
            int Ed(int a, int b, bool hz) { int key = (b * m + a) * 2 + (hz ? 0 : 1); if (!pos.ContainsKey(key)) { float p = V(a, b), q = hz ? V(a + 1, b) : V(a, b + 1), t = p / (p - q); pos[key] = new Vector2(X0 + (a + (hz ? t : 0)) * H, Z0 + (b + (hz ? 0 : t)) * H); } return key; }
            void Link(int p, int q) { if (!next.TryGetValue(p, out var l)) next[p] = l = new List<int>(2); l.Add(q); if (!next.TryGetValue(q, out l)) next[q] = l = new List<int>(2); l.Add(p); }
            for (int b = 0; b + 1 < m; b++) for (int a = 0; a + 1 < m; a++)
                {
                    bool A = V(a, b) > 0, B_ = V(a + 1, b) > 0, C = V(a + 1, b + 1) > 0, D_ = V(a, b + 1) > 0; int c = (A ? 1 : 0) | (B_ ? 2 : 0) | (C ? 4 : 0) | (D_ ? 8 : 0); if (c == 0 || c == 15) continue;
                    var e = new List<int>(4); if (A != B_) e.Add(Ed(a, b, true)); if (B_ != C) e.Add(Ed(a + 1, b, false)); if (C != D_) e.Add(Ed(a, b + 1, true)); if (D_ != A) e.Add(Ed(a, b, false));
                    if (e.Count == 2) Link(e[0], e[1]); else if (A) { Link(e[0], e[1]); Link(e[2], e[3]); } else { Link(e[0], e[3]); Link(e[1], e[2]); }
                }
            var used = new HashSet<int>(); var keys = new List<int>(next.Keys); keys.Sort((p, q) => next[p].Count != next[q].Count ? next[p].Count - next[q].Count : p - q);   // önce açık uçlar
            foreach (int k0 in keys)
            {
                if (!used.Add(k0)) continue; var l = new List<Vector2> { pos[k0] }; int c = k0; bool closed = false;
                while (true) { int nx = -1; foreach (int q in next[c]) if (!used.Contains(q)) { nx = q; break; } if (nx < 0) { closed = l.Count > 3 && next[k0].Count == 2 && next[c].Contains(k0); break; } used.Add(nx); l.Add(pos[nx]); c = nx; }
                if (closed) l.Add(l[0]); var p = l.ToArray(); var cum = Cum(p); float L = cum[p.Length - 1]; if (L < (ped ? 30 : 2)) continue; if (ped && !closed) continue;
                int n = Mathf.Max(3, Mathf.RoundToInt(L / 1.2f)); var R = new Loop { p = new Vector2[n + 1], n = new Vector2[n + 1] };
                for (int q = 0; q <= n; q++) R.p[q] = At(p, cum, L * q / n, out _); if (closed) R.p[n] = R.p[0];
                for (int q = 0; q <= n; q++)
                {
                    var t = R.p[closed ? (q + 1) % n : Mathf.Min(q + 1, n)] - R.p[closed ? (q - 1 + n) % n : Mathf.Max(q - 1, 0)]; var nn = new Vector2(-t.y, t.x).normalized; var w = R.p[q];
                    float s1 = ped ? Mathf.Min(Raw(w + nn * .5f), Inner(w.x + nn.x * .5f, w.y + nn.y * .5f)) : Raw(w + nn * .5f), s2 = ped ? Mathf.Min(Raw(w - nn * .5f), Inner(w.x - nn.x * .5f, w.y - nn.y * .5f)) : Raw(w - nn * .5f); R.n[q] = s1 >= s2 ? nn : -nn;
                }
                R.cum = Cum(R.p); R.Len = R.cum[n]; res.Add(R);
            }
        }
        static float Raw(Vector2 p) { bool r = ready; ready = true; float v = Bil(fa, p.x, p.y); ready = r; return v; }
        static float RawV(Vector2 p) { bool r = ready; ready = true; float v = Bil(fv, p.x, p.y); ready = r; return v; }

        // ---------- yaya geçişleri ----------
        static bool Near(Vector2 q, float max, out int lp, out float t)
        {
            lp = -1; t = 0; float bd = max;
            for (int k = 0; k < Loops.Count; k++) { var L = Loops[k]; for (int a = 0; a + 1 < L.p.Length; a++) { var e = L.p[a + 1] - L.p[a]; float l = e.magnitude; if (l < 1e-4f) continue; float u = Clamp(Vector2.Dot(q - L.p[a], e) / l, 0, l), d = (q - L.p[a] - e * (u / l)).magnitude; if (d < bd) { bd = d; lp = k; t = L.cum[a] + u; } } }
            return lp >= 0;
        }
        public static Vector2 LoopAt(int lp, float t, out Vector2 n)
        {
            var L = Loops[lp]; t = Mod(t, L.Len); int lo = 0, hi = L.p.Length - 2; while (lo < hi) { int m = (lo + hi + 1) >> 1; if (L.cum[m] <= t) lo = m; else hi = m - 1; }
            float l = L.cum[lo + 1] - L.cum[lo], u = l > 1e-5f ? (t - L.cum[lo]) / l : 0; n = Vector2.Lerp(L.n[lo], L.n[lo + 1], u).normalized; return Vector2.Lerp(L.p[lo], L.p[lo + 1], u);
        }
        static bool TryCross(Vector2 c, Vector2 u, float hw, bool zebra, bool ave)
        {
            var n = new Vector2(-u.y, u.x); Vector2 a = c + n * (hw + 1.5f), b = c - n * (hw + 1.5f);
            foreach (float o in new[] { -1.4f, 0, 1.4f }) foreach (int s in new[] { -1, 1 }) if (Mathf.Abs(Raw(c + u * o + n * s * hw)) > .4f || Raw(c + u * o + n * s * (hw + 1.5f)) < 1.2f || Raw(c + u * o + n * s * (hw - 1)) > -.7f) return false;
            if (!Near(a, .8f, out int la, out float ta) || !Near(b, .8f, out int lb, out float tb)) return false;
            foreach (var q in Crosses) if ((q.c - c).magnitude < (ave && q.ave ? 45 : 9)) return false;
            Crosses.Add(new Cross { a = LoopAtRaw(la, ta), b = LoopAtRaw(lb, tb), la = la, lb = lb, ta = ta, tb = tb, hw = hw, zebra = zebra, ave = ave, c = c, u = u, half = hw }); return true;
        }
        static Vector2 LoopAtRaw(int l, float t) => LoopAt(l, t, out _);
        static void BuildCrosses()
        {
            // cadde kavşaklarının yanında zebra
            foreach (bool maj in new[] { true, false }) foreach (var n in Nodes)
                {
                    if (n.k < 0) continue; bool m = false; foreach (int o in n.outs) m |= Streets[Dirs[o].st].major; if (m != maj) continue; var A = Net.AVE[n.k]; bool ok = false;
                    for (float ds = 12; ds < 24 && !ok; ds += 1.5f) foreach (int sg in new[] { 1, -1 }) { float s = n.s + sg * ds; if (s < 5 || s > A.len - 5) continue; var q = Traffic.AvePos(A, s); if (Inner(q.x, q.y) < 6) continue; if (TryCross(new Vector2(q.x, q.y), new Vector2(q.z, q.w), RW, true, true)) { ok = true; break; } }
                }
            // sokak ağızları
            foreach (var n in Nodes) foreach (int o in n.outs)
                {
                    var d = Dirs[o]; var S = Streets[d.st]; var cum = Cum(d.c); float L = cum[cum.Length - 1];
                    for (float s = n.Main ? RW + 1.8f : 5; s < Mathf.Min(24, L * .55f); s += .5f) { var c = At(d.c, cum, s, out var u); if (Inner(c.x, c.y) < 1.7f) continue; if (TryCross(c, u, S.hw, S.major && n.Main, false)) break; }
                }
            // çevre yolunun karşısı: dış bloğun köşesinden (eski yaya sistemi) bölgenin kaldırımına
            const float PE = RW + 1.5f, PL = B - 2 * PE;
            void Outer(int i, int j, int k, int cd, float kx, float kz, int hx, int hz, float bt)
            {
                if (!ChunkManager.PedCross(kx, kz, hx, hz)) return; var e = new Vector2(kx + hx * 2 * PE, kz + hz * 2 * PE); if (!Near(e, 4, out int la, out float ta)) return; var q = LoopAtRaw(la, ta);
                Crosses.Add(new Cross { a = q, b = new Vector2(kx, kz), la = la, ta = ta, lb = -1, bi = i, bj = j, bt = bt, side = k * 2 + (cd > 0 ? 1 : 0), hw = RW, zebra = false, c = (q + new Vector2(kx, kz)) / 2, u = new Vector2(hz, hx), half = RW });
            }
            for (int j = J0; j <= J1; j++) foreach (int e in new[] { 0, 1 })
                {
                    float kz = j * B + PE + e * PL;
                    Outer(I0 - 1, j, e == 0 ? 0 : 2, e == 0 ? 1 : -1, (I0 - 1) * B + PE + PL, kz, 1, 0, e == 0 ? PL : 2 * PL); Outer(I1 + 1, j, e == 0 ? 0 : 2, e == 0 ? -1 : 1, (I1 + 1) * B + PE, kz, -1, 0, e == 0 ? 0 : 3 * PL);
                }
            for (int i = I0; i <= I1; i++) foreach (int e in new[] { 0, 1 })
                {
                    float kx = i * B + PE + e * PL;
                    Outer(i, J0 - 1, e == 0 ? 3 : 1, e == 0 ? -1 : 1, kx, (J0 - 1) * B + PE + PL, 0, 1, e == 0 ? 3 * PL : 2 * PL); Outer(i, J1 + 1, e == 0 ? 3 : 1, e == 0 ? 1 : -1, kx, (J1 + 1) * B + PE, 0, -1, e == 0 ? 0 : PL);
                }
        }
        public static Cross OuterCross(int i, int j, int k, int cd) { if (!On) return null; Ready(); int sd = k * 2 + (cd > 0 ? 1 : 0); foreach (var c in Crosses) if (c.lb < 0 && c.bi == i && c.bj == j && c.side == sd) return c; return null; }

        /// <summary>(x, z)'ye en yakın yeni sokağın bordür dibindeki park yeri (oyuncunun arabasını çağırması).</summary>
        public static bool Park(float x, float z, out float cx, out float cz, out float h)
        {
            cx = cz = h = 0; if (!On || Inner(x, z) < 0) return false; Ready(); float bd = 1e9f;
            foreach (var S in Streets) for (float s = 14; s < S.Len - 12; s += 2)
                { var p = At(S.p, S.cum, s, out var u); float d = Hypot(p.x - x, p.y - z); if (d >= bd) continue; var n = new Vector2(-u.y, u.x); if (Vector2.Dot(new Vector2(x, z) - p, n) < 0) n = -n; var q = p + n * (S.hw - 1.1f); float f = Asphalt(q.x, q.y); if (f > -.9f || f < -1.4f) continue; bd = d; cx = q.x; cz = q.y; h = Mathf.Atan2(u.x, u.y); }
            foreach (var A in Net.AVE) foreach (var g in A.segs)
                { if (g.ped) continue; float t = Clamp((x - g.ax) * g.dx + (z - g.az) * g.dz, 0, g.len), px = g.ax + g.dx * t, pz = g.az + g.dz * t, d = Hypot(px - x, pz - z); if (d >= bd || Inner(px, pz) < 4) continue; int s = (x - px) * g.nx + (z - pz) * g.nz < 0 ? -1 : 1; float qx = px + g.nx * s * (RW - 1.1f), qz = pz + g.nz * s * (RW - 1.1f), f = Asphalt(qx, qz); if (f > -.9f || f < -1.4f) continue; bd = d; cx = qx; cz = qz; h = Mathf.Atan2(g.dx, g.dz); }
            return bd < 1e8f;
        }
    }
}
