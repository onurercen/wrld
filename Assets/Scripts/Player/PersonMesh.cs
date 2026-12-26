using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// İnsan modeli (Unity'ye özel): halkalardan örülen gövde, uzuvlar, baş, saç ve kıyafet; 11 kemikli SkinnedMesh. İki ayrıntı düzeyi
    /// (yakın ~1500, uzak ~450 üçgen). Ölçüler 1,75 m boy için metre; kıvrım yerlerinde kemik ağırlığı karışır, diz ve dirsek kırılmaz.
    /// Yerel eksen: x yan, y yukarı, z ileri (şehir); Emit'te Unity'ye z çevrilir.
    /// </summary>
    public class PersonMesh
    {
        public Mesh hi, lo; public Look look;
        // kemikler ve bağlanma konumları
        public const int PELV = 0, CHEST = 1, HEAD = 2, LEGL = 3, SHINL = 4, LEGR = 5, SHINR = 6, ARML = 7, FOREL = 8, ARMR = 9, FORER = 10, NB = 11;
        public static readonly int[] PARENT = { -1, 0, 1, 0, 3, 0, 5, 1, 7, 1, 9 };
        public static readonly Vector3[] BIND = { new Vector3(0, .9f, 0), new Vector3(0, 1.08f, 0), new Vector3(0, 1.5f, 0), new Vector3(-.092f, .88f, 0), new Vector3(-.092f, .47f, 0), new Vector3(.092f, .88f, 0), new Vector3(.092f, .47f, 0),
            new Vector3(-.2f, 1.42f, 0), new Vector3(-.215f, 1.13f, 0), new Vector3(.2f, 1.42f, 0), new Vector3(.215f, 1.13f, 0) };

        struct R { public Vector3 c; public float rx, rz; public int b0, b1; public float w; public R(float x, float y, float z, float rx, float rz, int b0, int b1 = -1, float w = 0) { c = new Vector3(x, y, z); this.rx = rx; this.rz = rz; this.b0 = b0; this.b1 = b1 < 0 ? b0 : b1; this.w = w; } }

        static readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>(); static readonly List<Color> C = new List<Color>(); static readonly List<Vector2> U = new List<Vector2>(), U2 = new List<Vector2>();
        static readonly List<BoneWeight> W = new List<BoneWeight>(); static readonly List<int> T = new List<int>();
        static bool lod; static float tint, pat;

        static BoneWeight Bw(int a, int b, float w) => new BoneWeight { boneIndex0 = a, weight0 = 1 - w, boneIndex1 = b, weight1 = w };
        static int V(Vector3 p, Vector3 n, Color c, Vector2 uv, BoneWeight w) { P.Add(p); N.Add(n); C.Add(c); U.Add(uv); U2.Add(new Vector2(pat, tint)); W.Add(w); return P.Count - 1; }

        /// <summary>Halkaları örer. horiz: halka düzlemi yatay (gövde, uzuv) ya da ileri eksenine dik (ayakkabı). bw verilirse köşe ağırlığını o belirler; push köşeyi oynatır (saç çizgisi).</summary>
        static void Loft(R[] r, int seg, Color col, bool horiz = true, bool cap0 = true, bool cap1 = true, System.Func<Vector3, BoneWeight> bw = null, System.Func<int, float, Vector3, Vector3> push = null, System.Func<Vector3, Color> cf = null)
        {
            if (lod) seg = Mathf.Max(5, seg / 2 + 1); int s = P.Count, n = r.Length; float vy = 0;
            for (int k = 0; k < n; k++)
            {
                if (k > 0) vy += (r[k].c - r[k - 1].c).magnitude;
                for (int q = 0; q <= seg; q++)
                {
                    float a = q * Mathf.PI * 2 / seg, ca = Mathf.Sin(a), sa = Mathf.Cos(a);   // a = 0 öne bakar
                    var p = r[k].c + (horiz ? new Vector3(ca * r[k].rx, 0, sa * r[k].rz) : new Vector3(ca * r[k].rx, sa * r[k].rz, 0));
                    if (push != null) p = push(k, a, p);
                    V(p, Vector3.zero, cf != null ? cf(p) : col, new Vector2(a * Mathf.Max(r[k].rx, .05f), horiz ? p.y : vy), bw != null ? bw(p) : Bw(r[k].b0, r[k].b1, r[k].w));
                }
            }
            int t0 = T.Count; var ax = r[n - 1].c - r[0].c;
            for (int k = 0; k + 1 < n; k++) for (int q = 0; q < seg; q++)
                {
                    int a = s + k * (seg + 1) + q, b = a + 1, c = a + seg + 1, d = c + 1; var ctr = (r[k].c + r[k + 1].c) / 2;
                    Tri(a, b, d, ctr); Tri(a, d, c, ctr);
                }
            // yumuşak normal: yüz normallerinin toplamı, dikiş köşeleri birleştirilir
            for (int k = t0; k < T.Count; k += 3) { var fn = Vector3.Cross(P[T[k + 1]] - P[T[k]], P[T[k + 2]] - P[T[k]]); for (int q = 0; q < 3; q++) N[T[k + q]] += fn; }
            for (int k = 0; k < n; k++) { int a = s + k * (seg + 1), b = a + seg; var m = N[a] + N[b]; N[a] = m; N[b] = m; }
            for (int k = s; k < P.Count; k++) N[k] = N[k].sqrMagnitude > 1e-12f ? N[k].normalized : Vector3.up;
            void Cap(int k, Vector3 dir) { if (r[k].rx < .004f) return; int c0 = V(r[k].c, dir, cf != null ? cf(r[k].c) : col, Vector2.zero, bw != null ? bw(r[k].c) : Bw(r[k].b0, r[k].b1, r[k].w)); int b = s + k * (seg + 1); for (int q = 0; q < seg; q++) TriD(c0, b + q, b + q + 1, dir); }
            if (cap0) Cap(0, -ax.normalized); if (cap1) Cap(n - 1, ax.normalized);
        }
        static void Tri(int a, int b, int c, Vector3 ctr) { var n = Vector3.Cross(P[b] - P[a], P[c] - P[a]); if (Vector3.Dot(n, (P[a] + P[b] + P[c]) / 3 - ctr) < 0) { T.Add(a); T.Add(c); T.Add(b); } else { T.Add(a); T.Add(b); T.Add(c); } }
        static void TriD(int a, int b, int c, Vector3 d) { var n = Vector3.Cross(P[b] - P[a], P[c] - P[a]); if (Vector3.Dot(n, d) < 0) { T.Add(a); T.Add(c); T.Add(b); } else { T.Add(a); T.Add(b); T.Add(c); } }

        /// <summary>Tek kemiğe bağlı kutu; taper üst yüzü daraltır.</summary>
        static void Box(int bone, Vector3 c, Vector3 s, Color col, float taper = 1)
        {
            Vector3 h = s / 2; var w = Bw(bone, bone, 0);
            Vector3 K(int x, int y, int z) { float k = y > 0 ? taper : 1; return c + new Vector3(x * h.x * k, y * h.y, z * h.z * k); }
            void F(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 n) { int i = V(a, n, col, new Vector2(a.x + a.z, a.y), w); V(b, n, col, new Vector2(b.x + b.z, b.y), w); V(d, n, col, new Vector2(d.x + d.z, d.y), w); V(e, n, col, new Vector2(e.x + e.z, e.y), w); TriD(i, i + 1, i + 2, n); TriD(i, i + 2, i + 3, n); }
            F(K(-1, -1, 1), K(1, -1, 1), K(1, 1, 1), K(-1, 1, 1), Vector3.forward); F(K(-1, -1, -1), K(1, -1, -1), K(1, 1, -1), K(-1, 1, -1), Vector3.back);
            F(K(1, -1, -1), K(1, -1, 1), K(1, 1, 1), K(1, 1, -1), Vector3.right); F(K(-1, -1, -1), K(-1, -1, 1), K(-1, 1, 1), K(-1, 1, -1), Vector3.left);
            F(K(-1, 1, -1), K(1, 1, -1), K(1, 1, 1), K(-1, 1, 1), Vector3.up); F(K(-1, -1, -1), K(1, -1, -1), K(1, -1, 1), K(-1, -1, 1), Vector3.down);
        }
        /// <summary>Yüzde küçük dörtgen (göz, kaş, ağız): baş yüzeyinin biraz önünde.</summary>
        static void Dab(float x, float y, float hw, float hh, float z, Color col, float tilt = 0)
        {
            var w = Bw(HEAD, HEAD, 0); var n = new Vector3(x * 5, 0, 1).normalized; float s = x < 0 ? -1 : 1; float Z(float px) => z - Mathf.Abs(px) * Mathf.Abs(px) * 7;
            int i = V(new Vector3(x - hw, y - hh - tilt * s, Z(x - hw)), n, col, Vector2.zero, w); V(new Vector3(x + hw, y - hh + tilt * s, Z(x + hw)), n, col, Vector2.zero, w); V(new Vector3(x + hw, y + hh + tilt * s, Z(x + hw)), n, col, Vector2.zero, w); V(new Vector3(x - hw, y + hh - tilt * s, Z(x - hw)), n, col, Vector2.zero, w);
            TriD(i, i + 1, i + 2, n); TriD(i, i + 2, i + 3, n);
        }
        static Color Mu(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        static Color Al(Color c, float a) { c.a = a; return c; }

        public static PersonMesh Build(Look k)
        {
            var o = new PersonMesh { look = k }; lod = false; o.hi = Make(k); lod = true; o.lo = Make(k); return o;
        }

        static Mesh Make(Look k)
        {
            P.Clear(); N.Clear(); C.Clear(); U.Clear(); U2.Clear(); W.Clear(); T.Clear(); tint = pat = 0;
            float f = k.fem ? 1 : 0, w = k.w; Color dark = Al(Ct.Hex(0x15120f), .3f);
            bool longT = k.t == Look.Top.Coat || k.t == Look.Top.Dress, bulky = k.t == Look.Top.Puffer || k.t == Look.Top.Coat; float th = bulky ? .022f : k.t == Look.Top.Hoodie || k.t == Look.Top.Jacket || k.t == Look.Top.Suit || k.t == Look.Top.Knit ? .012f : .004f;
            // ---------------- bacaklar ----------------
            foreach (int sd in new[] { -1, 1 })
            {
                int L = sd < 0 ? LEGL : LEGR, S = sd < 0 ? SHINL : SHINR; float x = sd * .092f; bool tight = k.l == Look.Leg.Leggings, bare = k.l == Look.Leg.Bare || k.l == Look.Leg.Skirt, wide = k.l == Look.Leg.Trousers || k.l == Look.Leg.Jeans;
                float e = wide ? .01f : 0, ww = Mathf.Lerp(1, w, .7f); var lc = bare ? k.skin : k.leg; if (k.l == Look.Leg.Skirt && !lod) lc = Al(Mu(k.skin, .8f), 1);
                R Rg(float y, float r, int b0, int b1 = -1, float t = 0, float z = 0) => new R(x, y, z, r * ww, r * ww * 1.06f, b0, b1, t);
                if (k.l == Look.Leg.Shorts)
                {
                    Loft(new[] { Rg(.93f, .088f, PELV, L, .5f), Rg(.8f, .1f, L), Rg(.55f, .096f, L) }, 10, k.leg);
                    Loft(new[] { Rg(.56f, .064f, L), Rg(.47f, .054f, L, S, .5f, .004f), Rg(.33f, .056f, S, -1, 0, -.012f), Rg(.12f, .036f, S) }, 10, k.skin);
                }
                else Loft(new[] { Rg(.94f, .085f, PELV, L, .4f), Rg(.86f, .096f + e * .4f, PELV, L, .75f), Rg(.74f, .088f + e, L), Rg(.58f, .068f + e, L), Rg(.51f, .06f + e, L, S, .3f, .006f), Rg(.47f, .058f + e, L, S, .5f, .008f), Rg(.42f, .057f + e, L, S, .75f, .002f), Rg(.31f, .058f + e, S, -1, 0, -.012f), Rg(.13f, wide ? .056f : .038f, S), Rg(.075f, wide ? .055f : .035f, S) }, 10, lc);
                // ayakkabı: ileri eksende, tabanı düz
                bool boot = k.t == Look.Top.Vest; var sole = Al(k.shoe.grayscale > .6f ? Ct.Hex(0xe9e7e2) : Ct.Hex(0x1a1817), 1); float x0 = x + sd * .008f;
                Loft(new[] { new R(x0, .05f, -.085f, .02f, .03f, S), new R(x0, .052f, -.068f, .036f, .05f, S), new R(x0, .056f, -.01f, .041f, .055f, S), new R(x0, .042f, .07f, .046f, .04f, S), new R(x0, .032f, .14f, .044f, .03f, S), new R(x0, .024f, .178f, .024f, .02f, S) }, 10, k.shoe, false, true, true, null, (q, a, p) => { p.y = Mathf.Max(p.y, .006f); return p; }, p => p.y < .014f ? sole : k.shoe);
                Loft(new[] { new R(x0, .045f, -.028f, .04f, .046f, S), new R(x0, boot ? .17f : .095f, -.022f, boot ? .048f : .038f, boot ? .05f : .042f, S) }, 9, k.shoe, true, false, true);
            }
            // etek / manto / elbise eteği: iki bacak arasında paylaşılan ağırlık
            float hem = k.t == Look.Top.Coat ? .5f : k.t == Look.Top.Dress ? .44f : .46f;
            BoneWeight Sk(Vector3 p)
            {
                float d = Mathf.Clamp01((.92f - p.y) / .3f) * .82f, l = Mathf.Clamp01(.5f - p.x / .2f); var b = new BoneWeight { boneIndex0 = PELV, weight0 = 1 - d, boneIndex1 = LEGL, weight1 = d * l, boneIndex2 = LEGR, weight2 = d * (1 - l) }; return b;
            }
            if (longT || k.l == Look.Leg.Skirt)
            {
                var c = longT ? k.top : k.leg; float fl = k.t == Look.Top.Dress ? .05f : k.t == Look.Top.Coat ? .02f : -.01f; pat = longT ? k.pat : 0; tint = longT && k.tintTop ? 1 : 0; float g = longT ? th : .006f;
                Loft(new[] { new R(0, 1.03f, 0, (.15f + g) * w, (.108f + g) * w, PELV), new R(0, .93f, 0, (.176f + g) * w, (.124f + g) * w, PELV), new R(0, .82f, 0, (.182f + g + fl * .3f) * w, (.13f + g + fl * .3f) * w, PELV), new R(0, .66f, 0, (.18f + g + fl * .7f) * w, (.132f + g + fl * .7f) * w, PELV), new R(0, hem, 0, (.176f + g + fl) * w, (.13f + g + fl) * w, PELV) }, 14, c, true, false, false, Sk);
                Loft(new[] { new R(0, hem, 0, (.176f + g + fl) * w, (.13f + g + fl) * w, PELV), new R(0, hem + .12f, 0, .1f, .08f, PELV) }, 14, Mu(c, .35f), true, false, true, Sk); pat = tint = 0;
            }
            else   // kalça
                Loft(new[] { new R(0, .84f, 0, .14f * w, .105f * w, PELV), new R(0, .9f, 0, (.168f + .008f * f) * w, .122f * w, PELV), new R(0, .98f, 0, (.158f + .006f * f) * w, .114f * w, PELV), new R(0, 1.04f, 0, .146f * w, .106f * w, PELV) }, 14, k.leg);
            // ---------------- üst gövde ----------------
            {
                float lowY = k.t == Look.Top.Shirt || k.t == Look.Top.Tee ? .93f : k.t == Look.Top.Suit ? .84f : k.t == Look.Top.Puffer || k.t == Look.Top.Hoodie || k.t == Look.Top.Vest ? .88f : longT ? 1 : .9f, bust = .02f * f; pat = k.pat; tint = k.tintTop ? 1 : 0; var tc = k.top;
                float bel = k.age == 2 && !k.kid ? .02f : 0;
                var tr = new[] { new R(0, lowY, 0, (.168f + .006f * f + th) * w, (.12f + th) * w, PELV), new R(0, 1.0f, 0, (.158f - .006f * f + th) * w, (.112f + th + bel) * w, PELV, CHEST, .2f), new R(0, 1.09f, .004f, (.15f - .02f * f + th) * w, (.106f + th + bel) * w, PELV, CHEST, .55f), new R(0, 1.2f, .004f, (.163f - .012f * f + th) * w, (.112f + th + bust * .4f) * w, CHEST),
                    new R(0, 1.31f, .004f + bust * .6f, (.176f - .012f * f + th) * w, (.116f + th + bust) * w, CHEST), new R(0, 1.385f, 0, (.174f - .014f * f + th) * w, (.1f + th + bust * .3f) * w, CHEST), new R(0, 1.44f, -.004f, (.136f - .01f * f + th) * w, .082f + th, CHEST), new R(0, 1.474f, -.006f, .084f + th, .066f + th * .6f, CHEST), new R(0, 1.505f, -.004f, .058f + th * .5f, .058f + th * .5f, CHEST) };
                System.Func<Vector3, Color> cf = null;
                if (k.t == Look.Top.Vest) cf = p => (p.y > 1.02f && p.y < 1.07f) || (p.y > 1.14f && p.y < 1.19f) ? Al(Ct.Hex(0xd6d8d4), .3f) : tc;
                Loft(tr, 14, tc, true, false, true, null, null, cf);
                if (k.t == Look.Top.Vest) foreach (float y in new[] { 1.0f, 1.13f }) { float q = Mathf.InverseLerp(.88f, 1.31f, y); Loft(new[] { new R(0, y, .003f, (.166f + .01f) * w, (.118f + .012f) * w, PELV, CHEST, q), new R(0, y + .045f, .003f, (.164f + .01f) * w, (.118f + .012f) * w, PELV, CHEST, q) }, 14, Al(Ct.Hex(0xd9dbd6), .3f), true, false, false); }
                pat = tint = 0; float zf = (.116f + th + bust) * w;
                // ön: açık ceket yakası, fermuar, kravat, önlük
                if (k.t == Look.Top.Suit || k.t == Look.Top.Coat || (k.t == Look.Top.Jacket && !k.pack))
                {
                    var u = k.under; var wt = Bw(CHEST, CHEST, 0); float dy = k.t == Look.Top.Suit ? 1.16f : 1.24f; Vector3 F(float x, float y) => new Vector3(x, y, .008f + (y > 1.4f ? Mathf.Lerp(zf, .066f, (y - 1.4f) / .1f) : y > 1.2f ? zf : Mathf.Lerp((.112f + th) * w + .002f, zf, (y - 1.09f) / .11f)));
                    int i = V(F(-.05f, 1.485f), Vector3.forward, u, Vector2.zero, wt); V(F(.05f, 1.485f), Vector3.forward, u, Vector2.zero, wt); V(F(.045f, 1.38f), Vector3.forward, u, Vector2.zero, wt); V(F(0, dy), Vector3.forward, u, Vector2.zero, wt); V(F(-.045f, 1.38f), Vector3.forward, u, Vector2.zero, wt);
                    TriD(i, i + 1, i + 2, Vector3.forward); TriD(i, i + 2, i + 4, Vector3.forward); TriD(i + 4, i + 2, i + 3, Vector3.forward);
                    if (!lod) foreach (int s in new[] { -1, 1 }) { var lp = Mu(k.top, .78f); Vector3 G(float x, float y) => F(s * x, y) + Vector3.forward * .005f; int j = V(G(.045f, 1.495f), Vector3.forward, lp, Vector2.zero, wt); V(G(.075f, 1.44f), Vector3.forward, lp, Vector2.zero, wt); V(G(.082f, 1.38f), Vector3.forward, lp, Vector2.zero, wt); V(G(0, dy - .015f), Vector3.forward, lp, Vector2.zero, wt); V(G(.04f, 1.38f), Vector3.forward, lp, Vector2.zero, wt); TriD(j, j + 1, j + 4, Vector3.forward); TriD(j + 1, j + 2, j + 4, Vector3.forward); TriD(j + 2, j + 3, j + 4, Vector3.forward); }
                    if (k.tie) { int j = V(F(-.014f, 1.475f) + Vector3.forward * .008f, Vector3.forward, k.extra, Vector2.zero, wt); V(F(.014f, 1.475f) + Vector3.forward * .008f, Vector3.forward, k.extra, Vector2.zero, wt); V(F(.024f, 1.24f) + Vector3.forward * .008f, Vector3.forward, k.extra, Vector2.zero, wt); V(F(0, 1.19f) + Vector3.forward * .008f, Vector3.forward, k.extra, Vector2.zero, wt); V(F(-.024f, 1.24f) + Vector3.forward * .008f, Vector3.forward, k.extra, Vector2.zero, wt); TriD(j, j + 1, j + 2, Vector3.forward); TriD(j, j + 2, j + 4, Vector3.forward); TriD(j + 4, j + 2, j + 3, Vector3.forward); }
                }
                else if (k.t == Look.Top.Puffer && !lod) Box(CHEST, new Vector3(0, 1.26f, zf + .002f), new Vector3(.012f, .34f, .012f), Mu(k.top, .4f));
                if (k.t == Look.Top.Hoodie) { tint = k.tintTop ? 1 : 0; Loft(new[] { new R(0, 1.455f, -.035f, .105f, .085f, CHEST), new R(0, 1.49f, -.045f, .1f, .088f, CHEST), new R(0, 1.53f, -.05f, .078f, .066f, CHEST) }, 11, Mu(k.top, .9f)); if (!lod) Box(PELV, new Vector3(0, 1.0f, (.112f + th) * w + .006f), new Vector3(.17f, .1f, .016f), Mu(k.top, .9f), .8f); tint = 0; }
                if (k.t == Look.Top.Coat || k.t == Look.Top.Jacket || k.t == Look.Top.Puffer) Loft(new[] { new R(0, 1.46f, -.008f, .085f + th * .4f, .08f, CHEST), new R(0, 1.52f, -.012f, .074f + th * .4f, .072f, CHEST) }, 11, Mu(k.top, .85f), true, false, false);
                if (k.scarf) Loft(new[] { new R(0, 1.455f, 0, .1f, .092f, CHEST), new R(0, 1.49f, .004f, .096f, .094f, CHEST), new R(0, 1.53f, .002f, .076f, .074f, CHEST) }, 11, k.extra);
                if (k.apron) { Box(CHEST, new Vector3(0, 1.24f, zf + .018f), new Vector3(.22f, .26f, .02f), k.extra, .9f); Loft(new[] { new R(0, 1.12f, 0, (.152f + th) * w + .008f, (.112f + th) * w + .01f, PELV), new R(0, .9f, 0, .178f * w + .008f, .128f * w + .012f, PELV), new R(0, .62f, 0, .17f * w, .135f * w, PELV) }, 14, k.extra, true, false, false, Sk, (q, a, p) => { if (a > 1.9f && a < 4.4f) { p.x *= .7f; p.z *= .5f; } return p; }); }
                if (k.pack) { var pc = Mu(k.extra, .8f); pc.a = 1; if (pc.maxColorComponent < .05f) pc = Al(Ct.Hex(0x2f3a48), 1); Loft(new[] { new R(0, 1.03f, -.19f, .12f, .055f, CHEST), new R(0, 1.08f, -.2f, .135f, .075f, CHEST), new R(0, 1.3f, -.195f, .13f, .07f, CHEST), new R(0, 1.42f, -.17f, .1f, .045f, CHEST) }, 10, pc); foreach (int s in new[] { -1, 1 }) Box(CHEST, new Vector3(s * .095f, 1.33f, zf - .008f), new Vector3(.035f, .22f, .02f), Mu(pc, .8f)); }
                if (k.parcelPack) Box(CHEST, new Vector3(0, 1.27f, -.33f), new Vector3(.42f, .42f, .38f), Al(Mu(k.extra, .9f), 1));
                if (k.satchel) { var bc = Al(k.fem ? Ct.Hex(0x4a2f22) : Ct.Hex(0x3a3b38), .3f); Box(PELV, new Vector3(.23f * w, .92f, .01f), new Vector3(.09f, .2f, .27f), bc, .92f); if (!lod) { Box(CHEST, new Vector3(-.02f, 1.27f, zf + .004f), new Vector3(.03f, .02f, .008f), bc); Strap(bc, zf, w); } }
            }
            // ---------------- kollar ----------------
            bool shortS = k.t == Look.Top.Tee || (k.t == Look.Top.Dress && k.fem && k.w < 1.05f) || (k.t == Look.Top.Vest && false);
            foreach (int sd in new[] { -1, 1 })
            {
                int A = sd < 0 ? ARML : ARMR, E = sd < 0 ? FOREL : FORER; float aw = Mathf.Lerp(1, w, .6f), t2 = th * .8f; var sc = k.t == Look.Top.Vest ? k.under : k.top; R G(float x, float y, float r, int b0, int b1 = -1, float t = 0, float z = 0) => new R(sd * x, y, z, r * aw, r * aw, b0, b1, t);
                pat = k.t == Look.Top.Vest ? 0 : k.pat; tint = k.tintTop ? 1 : 0;
                if (shortS)
                {
                    Loft(new[] { G(.14f, 1.445f, .02f, CHEST, A, .3f), G(.172f, 1.424f, .046f, CHEST, A, .55f), G(.194f, 1.37f, .053f, A), G(.206f, 1.27f, .054f, A) }, 10, sc); pat = tint = 0;
                    Loft(new[] { G(.206f, 1.29f, .044f, A), G(.212f, 1.18f, .041f, A, E, .2f), G(.215f, 1.13f, .04f, A, E, .5f), G(.217f, 1.05f, .04f, E), G(.22f, .9f, .028f, E) }, 10, k.skin);
                }
                else Loft(new[] { G(.14f, 1.447f, .02f + t2, CHEST, A, .3f), G(.172f, 1.426f, .044f + t2, CHEST, A, .55f), G(.194f, 1.365f, .05f + t2, A), G(.207f, 1.25f, .047f + t2, A), G(.213f, 1.17f, .046f + t2, A, E, .25f), G(.215f, 1.13f, .045f + t2, A, E, .5f, -.003f), G(.217f, 1.08f, .044f + t2, A, E, .8f), G(.219f, .98f, .041f + t2, E), G(.22f, .895f, .036f + t2 * .8f, E) }, 10, sc);
                pat = tint = 0;
                // el: başparmaklı, hafif kıvrık
                Loft(new[] { new R(sd * .22f, .905f, 0, .024f, .028f, E), new R(sd * .221f, .86f, .002f, .021f, .036f, E), new R(sd * .22f, .81f, .008f, .019f, .038f, E), new R(sd * .214f, .755f, .016f, .015f, .03f, E), new R(sd * .207f, .728f, .02f, .008f, .016f, E) }, 8, k.skin);
                if (!lod) Loft(new[] { new R(sd * .214f, .855f, .03f, .011f, .012f, E), new R(sd * .208f, .815f, .05f, .01f, .01f, E), new R(sd * .204f, .79f, .054f, .006f, .006f, E) }, 5, k.skin);
            }
            if (k.hand == 1) { var c = Al(Ct.Hex(0xcfc4a8), 1); Box(FORER, new Vector3(.225f, .5f, .01f), new Vector3(.07f, .32f, .3f), c, .9f); if (!lod) foreach (int s in new[] { -1, 1 }) Box(FORER, new Vector3(.225f, .72f, .01f + s * .06f), new Vector3(.01f, .16f, .02f), c); }
            if (k.hand == 2) { var c = Al(k.fem ? Ct.Hex(0xe6e1d6) : Ct.Hex(0xa9805a), 1); Box(FORER, new Vector3(.225f, .52f, .01f), new Vector3(.11f, .28f, .24f), c); if (!lod) foreach (int s in new[] { -1, 1 }) Box(FORER, new Vector3(.225f, .705f, .01f + s * .05f), new Vector3(.006f, .1f, .008f), Mu(c, .6f)); }
            if (k.hand == 3) { var c = Al(Ct.Hex(0x33231a), .3f); Box(FORER, new Vector3(.225f, .57f, .01f), new Vector3(.08f, .26f, .37f), c); Box(FORER, new Vector3(.225f, .715f, .01f), new Vector3(.02f, .025f, .1f), c); }
            // ---------------- baş ----------------
            float hs = k.kid ? 1.22f : 1; float hy = 1.52f; int h0 = P.Count;
            Loft(new[] { new R(0, 1.45f, -.008f, .052f, .054f, CHEST), new R(0, 1.51f, -.004f, .049f, .052f, CHEST, HEAD, .5f), new R(0, 1.57f, -.002f, .049f, .054f, HEAD) }, 10, k.skin, true, false, false);
            float jw = k.fem ? .92f : 1;
            Loft(new[] { new R(0, 1.523f, .05f, .018f * jw, .016f, HEAD), new R(0, 1.532f, .042f, .034f * jw, .034f, HEAD), new R(0, 1.552f, .026f, .05f * jw, .056f, HEAD), new R(0, 1.582f, .012f, .061f * jw, .076f, HEAD), new R(0, 1.615f, .006f, .068f, .086f, HEAD), new R(0, 1.65f, .002f, .072f, .09f, HEAD), new R(0, 1.685f, -.001f, .073f, .093f, HEAD), new R(0, 1.715f, -.004f, .069f, .088f, HEAD), new R(0, 1.742f, -.008f, .055f, .071f, HEAD), new R(0, 1.757f, -.01f, .032f, .042f, HEAD), new R(0, 1.761f, -.01f, .006f, .008f, HEAD) }, 14, k.skin);
            {   // burun, kulak, göz, kaş, ağız
                var w0 = Bw(HEAD, HEAD, 0); var nc = Mu(k.skin, .96f); int i = V(new Vector3(0, 1.655f, .092f), new Vector3(0, .3f, 1).normalized, nc, Vector2.zero, w0); V(new Vector3(-.014f, 1.607f, .09f), new Vector3(-.8f, 0, .6f), nc, Vector2.zero, w0); V(new Vector3(0, 1.609f, .113f), new Vector3(0, 0, 1), nc, Vector2.zero, w0); V(new Vector3(.014f, 1.607f, .09f), new Vector3(.8f, 0, .6f), nc, Vector2.zero, w0); V(new Vector3(0, 1.6f, .09f), Vector3.down, Mu(k.skin, .7f), Vector2.zero, w0);
                TriD(i, i + 1, i + 2, new Vector3(-1, 0, .6f)); TriD(i, i + 2, i + 3, new Vector3(1, 0, .6f)); TriD(i + 1, i + 4, i + 2, Vector3.down); TriD(i + 2, i + 4, i + 3, Vector3.down);
                foreach (int s in new[] { -1, 1 })
                {
                    if (k.hr != Look.Hair.Hijab) Box(HEAD, new Vector3(s * .076f, 1.64f, -.004f), new Vector3(.014f, .05f, .03f), k.skin, .9f);
                    Dab(s * .029f, 1.651f, .0135f, .0062f, .0935f, Al(Ct.Hex(0xe4ddd3), .15f)); Dab(s * .029f, 1.6512f, .0055f, .006f, .0945f, Al(Ct.Hex(0x1d1410), .3f)); Dab(s * .029f, 1.659f, .0155f, .0022f, .0945f, Mu(k.skin, .45f));
                    Dab(s * .03f, 1.673f, .018f, .0033f, .0965f, k.age == 2 ? Mu(k.hairC, .8f) : k.hr == Look.Hair.Hijab ? Al(Ct.Hex(0x1d1410), 0) : Mu(k.hairC, .8f), -.0012f);
                }
                Dab(0, 1.578f, .021f, .0042f, .0925f, Al(new Color(k.skin.r * .72f, k.skin.g * .48f, k.skin.b * .46f), .15f)); Dab(0, 1.5785f, .02f, .0009f, .0935f, Mu(k.skin, .3f));
                if (k.glasses) { var g = Al(Ct.Hex(0x17181b), .3f); if (k.t == Look.Top.Suit && k.tie && k.tintTop == false && k.w > 1.035f && k.w < 1.045f) foreach (int s in new[] { -1, 1 }) Dab(s * .03f, 1.65f, .022f, .014f, .1f, g); foreach (int s in new[] { -1, 1 }) { Dab(s * .03f, 1.6655f, .022f, .002f, .1005f, g); Dab(s * .03f, 1.6365f, .02f, .0014f, .1005f, g); Box(HEAD, new Vector3(s * .0765f, 1.662f, .04f), new Vector3(.003f, .005f, .1f), g); } Dab(0, 1.66f, .01f, .0015f, .104f, g); }
                if (k.beard) { var bc = Mu(k.hairC, 1); Loft(new[] { new R(0, 1.515f, .048f, .022f, .024f, HEAD), new R(0, 1.532f, .04f, .042f, .044f, HEAD), new R(0, 1.553f, .026f, .057f, .064f, HEAD), new R(0, 1.585f, .01f, .067f, .078f, HEAD), new R(0, 1.612f, .004f, .071f, .082f, HEAD) }, 14, bc, true, true, false, null, (q, a, p) => { float d = Mathf.Min(a, 6.283f - a); if (q >= 3 && d < 1.0f) return new Vector3(p.x * .8f, p.y, p.z * .8f); if (d > 1.9f) return new Vector3(p.x * .7f, p.y, p.z * .7f); return p; }); Dab(0, 1.589f, .024f, .0035f, .0945f, bc); }
            }
            HairOf(k);
            if (k.kid) for (int q = h0; q < P.Count; q++) if (W[q].boneIndex0 == HEAD || W[q].boneIndex1 == HEAD) P[q] = new Vector3(P[q].x * hs, hy + (P[q].y - hy) * hs, P[q].z * hs);
            if (k.headset) { var c = Al(Ct.Hex(0x1d1e20), .3f); foreach (int s in new[] { -1, 1 }) Box(HEAD, new Vector3(s * .09f, 1.645f, 0), new Vector3(.025f, .07f, .06f), c); Loft(new[] { new R(-.088f, 1.66f, 0, .008f, .012f, HEAD), new R(-.07f, 1.745f, 0, .008f, .012f, HEAD), new R(0, 1.785f, 0, .008f, .012f, HEAD), new R(.07f, 1.745f, 0, .008f, .012f, HEAD), new R(.088f, 1.66f, 0, .008f, .012f, HEAD) }, 5, c); }
            return Emit();
        }
        static void Strap(Color c, float zf, float w)
        {   // omuzdan kalçaya çapraz kayış: önde ve arkada ince şerit
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 a = new Vector3(-.1f, 1.475f, s * .06f), b = new Vector3(.0f, 1.31f, s * (zf + .008f)), d = new Vector3(.19f * w, .99f, s * .09f); var n = new Vector3(0, 0, s); int i = V(a, n, c, Vector2.zero, Bw(CHEST, CHEST, 0)); V(a + new Vector3(.035f, 0, 0), n, c, Vector2.zero, Bw(CHEST, CHEST, 0));
                V(b, n, c, Vector2.zero, Bw(CHEST, CHEST, 0)); V(b + new Vector3(.035f, 0, 0), n, c, Vector2.zero, Bw(CHEST, CHEST, 0)); V(d, n, c, Vector2.zero, Bw(PELV, PELV, 0)); V(d + new Vector3(.02f, .03f, 0), n, c, Vector2.zero, Bw(PELV, PELV, 0));
                TriD(i, i + 1, i + 3, n); TriD(i, i + 3, i + 2, n); TriD(i + 2, i + 3, i + 5, n); TriD(i + 2, i + 5, i + 4, n);
            }
        }

        static void HairOf(Look k)
        {
            var hc = k.hairC; float Fr(float a) => Mathf.Min(a, 6.283f - a);   // 0 ön … π arka
            // kafa kabuğu: alın çizgisinin altında ön köşeler kafanın içine itilir
            void Shell(float off, float back, float line, float side, Color c)
            {
                var ys = new[] { back, 1.6f, 1.635f, 1.67f, 1.7f, 1.728f, 1.752f, 1.77f, 1.775f }; var rx = new[] { .06f, .066f, .071f, .073f, .0715f, .063f, .046f, .024f, .005f }; var rz = new[] { .078f, .084f, .089f, .092f, .091f, .08f, .06f, .031f, .006f }; var r = new R[ys.Length];
                for (int q = 0; q < r.Length; q++) r[q] = new R(0, ys[q] + (q > 5 ? off * .6f : 0), -.006f - (q < 4 ? .004f : 0), rx[q] + off, rz[q] + off, HEAD);
                Loft(r, 14, c, true, false, true, null, (q, a, p) => { float d = Fr(a), y = r[q].c.y, lim = d < side ? line : Mathf.Lerp(line, back - .01f, Mathf.Clamp01((d - side) / .5f)); return y < lim ? new Vector3(p.x * .78f, p.y, p.z * .78f) : p; });
            }
            // omuza dökülen perde: arkada ve yanlarda
            void Fall(float to, float r0, float back)
            {
                var r = new[] { new R(0, 1.68f, -.01f, .08f, .098f, HEAD), new R(0, 1.6f, -.014f, .082f, .096f, HEAD), new R(0, Mathf.Lerp(1.6f, to, .5f), -.02f, .084f + r0 * .5f, .09f, HEAD, CHEST, .25f), new R(0, to, -.026f - back, .078f + r0, .078f, HEAD, CHEST, .55f) };
                Loft(r, 14, hc, true, false, true, null, (q, a, p) => Fr(a) < 1.25f ? new Vector3(p.x * .7f, p.y, Mathf.Min(p.z, .02f) * .5f) : p);
            }
            switch (k.hr)
            {
                case Look.Hair.Bald: if (k.age > 0) Shell(.003f, 1.575f, 1.9f, 1.4f, hc); break;
                case Look.Hair.Short: Shell(.01f, 1.575f, 1.708f, 1.15f, hc); break;
                case Look.Hair.Side: Shell(.017f, 1.57f, 1.7f, 1.0f, hc); break;
                case Look.Hair.Bob: Shell(.014f, 1.56f, 1.7f, 1.05f, hc); Fall(1.53f, .012f, 0); break;
                case Look.Hair.Long: Shell(.013f, 1.56f, 1.706f, 1.05f, hc); Fall(1.35f, .03f, .035f); break;
                case Look.Hair.Bun: Shell(.007f, 1.565f, 1.71f, 1.15f, hc); Loft(new[] { new R(0, 1.68f, -.115f, .012f, .012f, HEAD), new R(0, 1.695f, -.118f, .034f, .03f, HEAD), new R(0, 1.725f, -.112f, .037f, .034f, HEAD), new R(0, 1.75f, -.1f, .018f, .018f, HEAD) }, 9, hc); break;
                case Look.Hair.Tail: Shell(.007f, 1.565f, 1.71f, 1.15f, hc); Loft(new[] { new R(0, 1.72f, -.1f, .016f, .016f, HEAD), new R(0, 1.7f, -.13f, .026f, .022f, HEAD), new R(0, 1.6f, -.135f, .03f, .024f, HEAD), new R(0, 1.48f, -.125f, .022f, .018f, HEAD), new R(0, 1.42f, -.12f, .006f, .006f, HEAD) }, 8, hc); break;
                case Look.Hair.Afro: Shell(.048f, 1.58f, 1.72f, 1.05f, hc); break;
                case Look.Hair.Hijab:
                    var sc = Al(k.scarf || k.extra.maxColorComponent > .05f ? k.extra : Ct.Hex(0x6d7480), 1); var hr = new[] { new R(0, 1.4f, 0, .15f, .115f, CHEST), new R(0, 1.47f, 0, .11f, .1f, CHEST), new R(0, 1.52f, .004f, .078f, .088f, HEAD, CHEST, .5f), new R(0, 1.56f, .006f, .076f, .09f, HEAD), new R(0, 1.62f, 0, .086f, .1f, HEAD), new R(0, 1.68f, -.004f, .089f, .104f, HEAD), new R(0, 1.725f, -.006f, .08f, .097f, HEAD), new R(0, 1.76f, -.01f, .052f, .066f, HEAD), new R(0, 1.778f, -.01f, .008f, .01f, HEAD) };
                    Loft(hr, 14, sc, true, false, true, null, (q, a, p) => Fr(a) < .85f && q >= 3 && q <= 5 ? new Vector3(p.x * .8f, p.y, p.z * .75f) : p); break;
                case Look.Hair.Beanie: Shell(.006f, 1.575f, 1.9f, 1.4f, hc); { var c = Al(k.extra.maxColorComponent > .05f ? k.extra : Ct.Hex(0x3a4048), .7f); Loft(new[] { new R(0, 1.672f, -.004f, .086f, .105f, HEAD), new R(0, 1.71f, -.006f, .087f, .106f, HEAD), new R(0, 1.711f, -.006f, .082f, .1f, HEAD), new R(0, 1.75f, -.01f, .07f, .085f, HEAD), new R(0, 1.785f, -.014f, .04f, .05f, HEAD), new R(0, 1.8f, -.016f, .006f, .008f, HEAD) }, 13, c); } break;
                case Look.Hair.Cap: Shell(.007f, 1.575f, 1.9f, 1.4f, hc); { var c = Al(Ct.Hex(k.top.grayscale > .5f ? 0x24324a : 0x6d6a60), 1); Loft(new[] { new R(0, 1.692f, -.006f, .083f, .102f, HEAD), new R(0, 1.735f, -.01f, .078f, .094f, HEAD), new R(0, 1.768f, -.014f, .05f, .06f, HEAD), new R(0, 1.777f, -.014f, .006f, .008f, HEAD) }, 13, c); Box(HEAD, new Vector3(0, 1.694f, .125f), new Vector3(.12f, .008f, .09f), Mu(c, .85f)); } break;
                case Look.Hair.Helmet: Shell(.006f, 1.575f, 1.9f, 1.4f, hc); Loft(new[] { new R(0, 1.69f, 0, .118f, .14f, HEAD), new R(0, 1.697f, 0, .1f, .12f, HEAD), new R(0, 1.75f, -.006f, .094f, .113f, HEAD), new R(0, 1.795f, -.008f, .062f, .076f, HEAD), new R(0, 1.81f, -.008f, .008f, .01f, HEAD) }, 14, k.extra); break;
                case Look.Hair.Bike: Shell(.006f, 1.575f, 1.9f, 1.4f, hc); Loft(new[] { new R(0, 1.685f, 0, .09f, .115f, HEAD), new R(0, 1.72f, -.01f, .096f, .124f, HEAD), new R(0, 1.77f, -.016f, .075f, .1f, HEAD), new R(0, 1.8f, -.02f, .01f, .014f, HEAD) }, 13, k.extra); break;
            }
        }

        static Matrix4x4[] binds;
        static Mesh Emit()
        {
            var m = new Mesh { name = "insan" }; var v = new List<Vector3>(P.Count); var n = new List<Vector3>(P.Count); var t = new List<int>(T.Count);
            for (int k = 0; k < P.Count; k++) { v.Add(new Vector3(P[k].x, P[k].y, -P[k].z)); n.Add(new Vector3(N[k].x, N[k].y, -N[k].z)); }
            for (int k = 0; k < T.Count; k += 3) { t.Add(T[k]); t.Add(T[k + 2]); t.Add(T[k + 1]); }
            m.SetVertices(v); m.SetNormals(n); m.SetColors(C); m.SetUVs(0, U); m.SetUVs(1, U2); m.SetTriangles(t, 0); m.boneWeights = W.ToArray();
            if (binds == null) { binds = new Matrix4x4[NB]; for (int k = 0; k < NB; k++) binds[k] = Matrix4x4.Translate(-new Vector3(BIND[k].x, BIND[k].y, -BIND[k].z)); }
            m.bindposes = binds; m.RecalculateBounds(); return m;
        }
    }
}
