using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// JS'deki Geo sınıfı: şehir koordinatlarında düz gölgeli (flat) birleşik mesh kurar.
    /// ToMesh() z'yi çevirip üçgen sırasını ters çevirerek Unity mesh'i üretir.
    /// </summary>
    public partial class Geo
    {
        readonly List<Vector3> p = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> u = new List<Vector2>();
        readonly List<Vector2> u1 = new List<Vector2>();   // yalnız bitki örtüsü: yaprak atlası konumu
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();
        /// <summary>CityProp'ta metal sayılan köşe renkleri → uv1 (−100 − tür, ton). ToMesh doldurur; türler CityProp.shader METAL tablosunun sırası.</summary>
        public static readonly Dictionary<Color, Vector2> Metals = new Dictionary<Color, Vector2>();
        public const float STEEL = 1, GALV = 2, CHROME = 3, GOLD = 4, ALLOY = 5;
        static readonly List<Vector2> sM = new List<Vector2>();
        /// <summary>Mesh'te metal varsa sM'yi doldurur. Aynı renkli köşeler art arda gelir: tabloya yalnız renk değişince bakılır.</summary>
        bool MetalUV()
        {
            bool any = false; sM.Clear(); Color last = default; var v = Vector2.zero;
            for (int k = 0; k < c.Count; k++) { var q = c[k]; if (k == 0 || !q.Equals(last)) { last = q; v = default; if (q.a < .95f && Metals.TryGetValue(q, out v)) any = true; } sM.Add(v); }
            return any;
        }
        static readonly System.Random wr = new System.Random(7);

        internal List<Vector3> TestP => p; internal List<int> TestT => t;   // çatı geometri denetimi (ChunkManager.RoofTest.cs)
        public int VertexCount => p.Count;
        /// <summary>Yeniden kullanım için boşalt (kapasite kalır; blok kurulumunda çöp azalsın diye). Lod da boşalır.</summary>
        public Geo Clear() { p.Clear(); n.Clear(); u.Clear(); u1.Clear(); c.Clear(); t.Clear(); Lod?.Clear(); Lod2?.Clear(); return this; }

        public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 nn, float uw, float vh, Color col, float uo = 0)
        {
            int s = p.Count;
            p.Add(a); p.Add(b); p.Add(cc); p.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); }
            u.Add(new Vector2(uo, 0)); u.Add(new Vector2(uo + uw, 0)); u.Add(new Vector2(uo + uw, vh)); u.Add(new Vector2(uo, vh));
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        /// <summary>UV'si dünya x/z'den gelen dörtgen (yol dokusu ızgaraya hizalı döşensin diye).</summary>
        public void QuadUV(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 nn, Color col, float uvs)
        {
            int s = p.Count;
            p.Add(a); p.Add(b); p.Add(cc); p.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); }
            u.Add(new Vector2(a.x, a.z) * uvs); u.Add(new Vector2(b.x, b.z) * uvs); u.Add(new Vector2(cc.x, cc.z) * uvs); u.Add(new Vector2(d.x, d.z) * uvs);
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        /// <summary>Köşe köşe UV verilen dörtgen (yazı harfleri, bordür).</summary>
        public void QuadTex(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 nn, Color col, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int s = p.Count;
            p.Add(a); p.Add(b); p.Add(cc); p.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); }
            u.Add(ua); u.Add(ub); u.Add(uc); u.Add(ud);
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        /// <summary>CityGround bordür/hissedilir zemin deseni: uv.y = KERBV ya da TACTV, uv.x = kenar boyunca metre (a-d ile b-c kenarları).</summary>
        public const float KERBV = 3000.5f, TACTV = 4000.5f, GUTV = 5000;
        public void KerbQuad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 nn, Color col, float ua, float ub, float v = KERBV) =>
            QuadTex(a, b, cc, d, nn, col, new Vector2(ua, v), new Vector2(ub, v), new Vector2(ub, v), new Vector2(ua, v));

        /// <summary>Düz çokgen disk: merkez o, düzlem eksenleri ex/ey (birim), normal nn = ex × ey yönünde görünür. n köşe.</summary>
        public void Fan(Vector3 o, Vector3 ex, Vector3 ey, float r, int k, Vector3 nn, Color col, float a0 = 0, float sweep = Mathf.PI * 2)
        {
            int s = p.Count; bool full = sweep > 6.28f; int m = full ? k : k + 1;
            for (int q = 0; q < m; q++)
            {
                float a = a0 + sweep * q / k;
                p.Add(o + ex * (Mathf.Cos(a) * r) + ey * (Mathf.Sin(a) * r)); n.Add(nn); c.Add(col); u.Add(Vector2.zero);
            }
            for (int q = 1; q + 1 < m; q++) { t.Add(s); t.Add(s + q); t.Add(s + q + 1); }
        }

        /// <summary>Normali otomatik hesaplanan dörtgen (yüzey yukarı/dışarı bakacak şekilde a,b,c,d saat yönü tersine — Three düzeni).</summary>
        public void QuadAuto(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, float uw = 0, float vh = 0)
        {
            var nn = Vector3.Cross(b - a, cc - a);
            if (nn.sqrMagnitude < 1e-12f) nn = Vector3.Cross(cc - a, d - a);
            Quad(a, b, cc, d, nn.normalized, uw, vh, col);
        }

        static float U(float w) => w / 3 / 8;
        float WinOff() => wr.Next(8) / 8f;

        /// <summary>Eksen hizalı kutu. top verilirse çatı yüzü o Geo'ya (çatı malzemesi) gider.</summary>
        // ---------- istasyon alanı kesikleri (JS: CUTS, cutHit, clipRect) ----------
        /// <summary>Blok kurulurken istasyon binası / Overground merdiveni alanları (x0,z0,x1,z1). Doluyken
        /// .36 m'den yüksek kutular kırpılır ya da atlanır.</summary>
        public static List<Vector4> Cuts;
        public static bool CutHit(float x0, float z0, float x1, float z1, out Vector4 hit)
        {
            foreach (var c in Cuts) if (x1 > c.x && x0 < c.z && z1 > c.y && z0 < c.w) { hit = c; return true; }
            hit = default; return false;
        }
        public static bool CutPt(float x, float z, float m)
        {
            if (Zone != null && Zone(x, z) < m + .8f) return true;   // organik sokak bölgesi (StreetZone)
            foreach (var c in Cuts) if (x > c.x - m && x < c.z + m && z > c.y - m && z < c.w + m) return true;
            return false;
        }
        /// <summary>Kesiklere taşan dikdörtgeni en büyük kalan parçaya kırp; %40'tan azı kalırsa false. JS: clipRect.</summary>
        public static bool ClipRect(ref float X0, ref float Z0, ref float X1, ref float Z1)
        {
            float a = (X1 - X0) * (Z1 - Z0);
            for (int n = 0; n < 4; n++)
            {
                if (!CutHit(X0, Z0, X1, Z1, out var c)) return true;
                Vector4 best = default; float ba = 0; bool any = false;
                foreach (var r in new[] { new Vector4(X0, Z0, Mathf.Min(X1, c.x), Z1), new Vector4(Mathf.Max(X0, c.z), Z0, X1, Z1), new Vector4(X0, Z0, X1, Mathf.Min(Z1, c.y)), new Vector4(X0, Mathf.Max(Z0, c.w), X1, Z1) })
                { float ar = Mathf.Max(0, r.z - r.x) * Mathf.Max(0, r.w - r.y); if (ar > ba) { ba = ar; best = r; any = true; } }
                if (!any || ba < a * .4f) return false;
                X0 = best.x; Z0 = best.y; X1 = best.z; Z1 = best.w;
            }
            return false;
        }
        static bool CutSkip(float cx, float cz, float ex, float ez, float y1) => Cuts != null && y1 > .36f && CutHit(cx - ex, cz - ez, cx + ex, cz + ez, out _);

        public void Box(float x0, float y0, float z0, float x1, float y1, float z1, Color col, Geo top = null, Color? tc = null)
        {
            if (Cuts != null && y1 > .36f)
            {
                float X0 = Mathf.Min(x0, x1), X1 = Mathf.Max(x0, x1), Z0 = Mathf.Min(z0, z1), Z1 = Mathf.Max(z0, z1);
                if (CutHit(X0, Z0, X1, Z1, out _)) { if (!ClipRect(ref X0, ref Z0, ref X1, ref Z1)) return; x0 = X0; z0 = Z0; x1 = X1; z1 = Z1; }
            }
            float vh = (y1 - y0) / 3.4f / 8, o = WinOff();
            Quad(V(x0, y0, z1), V(x1, y0, z1), V(x1, y1, z1), V(x0, y1, z1), new Vector3(0, 0, 1), U(x1 - x0), vh, col, o);
            Quad(V(x1, y0, z0), V(x0, y0, z0), V(x0, y1, z0), V(x1, y1, z0), new Vector3(0, 0, -1), U(x1 - x0), vh, col, o);
            Quad(V(x1, y0, z1), V(x1, y0, z0), V(x1, y1, z0), V(x1, y1, z1), new Vector3(1, 0, 0), U(z1 - z0), vh, col, o);
            Quad(V(x0, y0, z0), V(x0, y0, z1), V(x0, y1, z1), V(x0, y1, z0), new Vector3(-1, 0, 0), U(z1 - z0), vh, col, o);
            (top ?? this).Quad(V(x0, y1, z1), V(x1, y1, z1), V(x1, y1, z0), V(x0, y1, z0), Vector3.up, 0, 0, tc ?? col);
        }

        /// <summary>Döndürülmüş kutu (merkez, genişlik, derinlik, açı).</summary>
        public void OBox(float cx, float cz, float w, float d, float a, float y0, float y1, Color col, Geo top = null, Color? tc = null)
        {
            float c_ = Mathf.Cos(a), s = Mathf.Sin(a), hw = w / 2, hd = d / 2;
            Vector2 P(float uu, float vv) => new Vector2(cx + uu * c_ + vv * s, cz - uu * s + vv * c_);
            Vector2 p00 = P(-hw, -hd), p10 = P(hw, -hd), p11 = P(hw, hd), p01 = P(-hw, hd);
            if (CutSkip(cx, cz, Mathf.Abs(c_) * hw + Mathf.Abs(s) * hd, Mathf.Abs(s) * hw + Mathf.Abs(c_) * hd, y1)) return;
            float vh = (y1 - y0) / 3.4f / 8, o = WinOff();
            void Wl(Vector2 A, Vector2 Q, Vector3 nn, float len) =>
                Quad(V(A.x, y0, A.y), V(Q.x, y0, Q.y), V(Q.x, y1, Q.y), V(A.x, y1, A.y), nn, U(len), vh, col, o);
            Wl(p01, p11, new Vector3(s, 0, c_), w); Wl(p10, p00, new Vector3(-s, 0, -c_), w);
            Wl(p11, p10, new Vector3(c_, 0, -s), d); Wl(p00, p01, new Vector3(-c_, 0, s), d);
            (top ?? this).Quad(V(p01.x, y1, p01.y), V(p11.x, y1, p11.y), V(p10.x, y1, p10.y), V(p00.x, y1, p00.y), Vector3.up, 0, 0, tc ?? col);
        }

        /// <summary>Beşik çatı: rc çatı rengi, wc alın duvarı rengi.</summary>
        public void Gable(float cx, float cz, float w, float d, float a, float y1, float y2, Color rc, Color wc, bool keep = false)
        {
            if (d > w && !keep) { (w, d) = (d, w); a += Mathf.PI / 2; }
            float c_ = Mathf.Cos(a), s = Mathf.Sin(a), hw = w / 2 + .5f, hd = d / 2 + .5f, g = w / 2;
            if (Cuts != null && CutSkip(cx, cz, Mathf.Abs(c_) * hw + Mathf.Abs(s) * hd, Mathf.Abs(s) * hw + Mathf.Abs(c_) * hd, 99)) return;
            Vector3 P(float uu, float vv, float y) => new Vector3(cx + uu * c_ + vv * s, y, cz - uu * s + vv * c_);
            RoofQuad(P(-hw, hd, y1), P(hw, hd, y1), P(hw, 0, y2), P(-hw, 0, y2), rc);
            RoofQuad(P(hw, -hd, y1), P(-hw, -hd, y1), P(-hw, 0, y2), P(hw, 0, y2), rc);
            Tri(P(g, d / 2, y1), P(g, -d / 2, y1), P(g, 0, y2), wc);
            Tri(P(-g, -d / 2, y1), P(-g, d / 2, y1), P(-g, 0, y2), wc);
        }

        /// <summary>Eksene hizalı kırma (dört yana eğimli) çatı: (x0,z0)-(x1,z1) saçak dikdörtgeni, y1 saçak, y2 mahya.
        /// Mahya uzun kenar boyunca; kısa kenarlarda üçgen kalkan yüzleri (Unity'ye özel, 1930'lar ikiz evleri).</summary>
        public void Hip(float x0, float z0, float x1, float z1, float y1, float y2, Color rc) =>
            OHip((x0 + x1) / 2, (z0 + z1) / 2, Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0), 0, y1, y2, rc);

        /// <summary>Döndürülmüş kırma çatı (OBox ile aynı merkez/genişlik/derinlik/açı kuralı; saçak payı çağırandan).</summary>
        public void OHip(float cx, float cz, float w, float d, float a, float y1, float y2, Color rc)
        {
            if (d > w) { (w, d) = (d, w); a += Mathf.PI / 2; }
            float c_ = Mathf.Cos(a), s = Mathf.Sin(a), hw = w / 2, hd = d / 2, h = hd;
            if (CutSkip(cx, cz, Mathf.Abs(c_) * hw + Mathf.Abs(s) * hd, Mathf.Abs(s) * hw + Mathf.Abs(c_) * hd, 99)) return;
            Vector3 P(float uu, float vv, float y) => new Vector3(cx + uu * c_ + vv * s, y, cz - uu * s + vv * c_);
            RoofQuad(P(-hw, hd, y1), P(hw, hd, y1), P(hw - h, 0, y2), P(-hw + h, 0, y2), rc);
            RoofQuad(P(hw, -hd, y1), P(-hw, -hd, y1), P(-hw + h, 0, y2), P(hw - h, 0, y2), rc);
            RoofTri(P(hw, hd, y1), P(hw, -hd, y1), P(hw - h, 0, y2), rc);
            RoofTri(P(-hw, -hd, y1), P(-hw, hd, y1), P(-hw + h, 0, y2), rc);
        }

        // ---------- çatı yüzleri (Unity'ye özel: kiremit/arduvaz deseni) ----------
        /// <summary>Çatı UV'si: x = saçak boyunca metre (a'dan), y = ROOFV + saçaktan mahyaya eğim boyunca metre.
        /// CityGround shader'ı y ≥ ROOFV olan yüzlere renge göre kil kiremit ya da arduvaz deseni çizer (diğer yüzlerde UV küçük).</summary>
        public const float ROOFV = 1000;
        static Vector2 RoofUV(Vector3 q, Vector3 a, Vector3 e)
        {
            var d = q - a; float uu = Vector3.Dot(d, e);
            return new Vector2(uu, ROOFV + (d - e * uu).magnitude);
        }
        /// <summary>Eğimli çatı dörtgeni: a→b saçak (alt kenar), c, d mahya tarafı. Normal QuadAuto gibi.</summary>
        public void RoofQuad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col)
        {
            var nn = Vector3.Cross(b - a, cc - a);
            if (nn.sqrMagnitude < 1e-12f) nn = Vector3.Cross(cc - a, d - a);
            nn.Normalize(); var e = (b - a).normalized;
            int s = p.Count;
            p.Add(a); p.Add(b); p.Add(cc); p.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); }
            u.Add(RoofUV(a, a, e)); u.Add(RoofUV(b, a, e)); u.Add(RoofUV(cc, a, e)); u.Add(RoofUV(d, a, e));
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }
        /// <summary>Düz çatı çakıl katmanı (yukarı bakan dörtgen, sıra Box üst yüzü gibi): UV = (0, GRAVELV) — CityGround çakıl deseni.</summary>
        public const float GRAVELV = 2000;
        public void GravelQuad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col)
        {
            int s = p.Count;
            p.Add(a); p.Add(b); p.Add(cc); p.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(Vector3.up); c.Add(col); u.Add(new Vector2(0, GRAVELV)); }
            t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }
        /// <summary>Eğimli çatı üçgeni (kırma çatının kalkan yüzü): a→b saçak, cc tepe.</summary>
        public void RoofTri(Vector3 a, Vector3 b, Vector3 cc, Color col)
        {
            int s0 = p.Count; var nn = Vector3.Cross(b - a, cc - a).normalized; var e = (b - a).normalized;
            p.Add(a); p.Add(b); p.Add(cc);
            for (int k = 0; k < 3; k++) { n.Add(nn); c.Add(col); }
            u.Add(RoofUV(a, a, e)); u.Add(RoofUV(b, a, e)); u.Add(RoofUV(cc, a, e));
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 cc, Color col)
        {
            int s0 = p.Count; var nn = Vector3.Cross(b - a, cc - a).normalized;
            p.Add(a); p.Add(b); p.Add(cc);
            for (int k = 0; k < 3; k++) { n.Add(nn); c.Add(col); u.Add(Vector2.zero); }
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2);
        }

        // ---------- ağaç (Unity'ye özel; JS: G.trunk silindir + G.leaf ikosahedron, düz renk) ----------
        /// <summary>Uzak görünüm: tek ikosahedronlu sade ağaç. Tree() doldurur; ToObjectLod iki seviyeli LODGroup kurar.</summary>
        public Geo Lod, Lod2;

        /// <summary>Normal + UV verilen üçgen (ağaçta UV = (AO, rüzgâr ağırlığı); gövdede AO+2).</summary>
        void TriNU(Vector3 a, Vector3 b, Vector3 cc, Vector3 na, Vector3 nb, Vector3 nc, Color col, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            int s0 = p.Count;
            p.Add(a); p.Add(b); p.Add(cc); n.Add(na); n.Add(nb); n.Add(nc);
            c.Add(col); c.Add(col); c.Add(col); u.Add(ua); u.Add(ub); u.Add(uc); for (int k = 0; k < 3; k++) u1.Add(new Vector2(-1, 0));   // dolu yüzey; gövde üstüne yazar
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2);
        }

        /// <summary>Konuma bağlı tekrarlanabilir rastgele [0,1) — Rng TÜKETMEZ (blok üretim sırası JS ile aynı kalsın).</summary>
        public static float TH(float x, float z, int k)
        {
            unchecked
            {
                uint a = (uint)Mathf.RoundToInt(x * 8) * 73856093u ^ (uint)Mathf.RoundToInt(z * 8) * 19349663u ^ (uint)(k + 1) * 83492791u;
                a ^= a >> 13; a *= 0x5bd1e995u; a ^= a >> 15; a *= 0x27d4eb2du; a ^= a >> 16;
                return (a & 0xffffff) / 16777216f;
            }
        }

        static readonly Vector3[] ICO;
        static readonly int[] ICOF = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                       3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        static Geo()
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var v = new[] { V(-1,g,0), V(1,g,0), V(-1,-g,0), V(1,-g,0), V(0,-1,g), V(0,1,g), V(0,-1,-g), V(0,1,-g), V(g,0,-1), V(g,0,1), V(-g,0,-1), V(-g,0,1) };
            ICO = new Vector3[12]; for (int k = 0; k < 12; k++) ICO[k] = v[k].normalized;
        }

        /// <summary>Yaprak topağı: pürüzlü ikosahedron; normaller topak ve taç merkezinin karışımı (yumuşak, yuvarlak ışık).
        /// AO: tacın altı ve içi koyu; rüzgâr ağırlığı yükseklikle artar.</summary>
        void Lump(Vector3 lc, float r, Vector3 cc, float R, float y0, float hTop, Color col, float sx, float sz, int seed, float rough)
        {
            var vp = new Vector3[12]; var vn = new Vector3[12]; var vu = new Vector2[12];
            for (int k = 0; k < 12; k++)
            {
                var d = ICO[k];
                float j = 1 + rough * (TH(sx, sz, seed * 13 + k) - .5f) * 2;
                var q = lc + new Vector3(d.x * r * j, d.y * r * j * .86f, d.z * r * j);
                vp[k] = q;
                var nTop = (q - cc).normalized;
                vn[k] = (d * .4f + nTop * 1.7f + V(0, .3f, 0)).normalized;
                float up = Mathf.Clamp01((q.y - (cc.y - R * .85f)) / (R * 1.7f));
                float outr = Mathf.Clamp01((q - cc).magnitude / R);
                float ao = Mathf.Lerp(.42f, 1, up) * Mathf.Lerp(.72f, 1, outr);
                float w = Mathf.Clamp01((q.y - y0) / hTop); vu[k] = new Vector2(ao, w * w);
            }
            for (int f = 0; f < ICOF.Length; f += 3)
            {
                int ia = ICOF[f], ib = ICOF[f + 1], ic = ICOF[f + 2];
                // dışa bakan sıra (Three: CCW) — ICOF zaten tutarlı, yine de garanti
                if (Vector3.Dot(Vector3.Cross(vp[ib] - vp[ia], vp[ic] - vp[ia]), (vp[ia] + vp[ib] + vp[ic]) / 3 - lc) < 0) { int sw = ib; ib = ic; ic = sw; }
                TriNU(vp[ia], vp[ib], vp[ic], vn[ia], vn[ib], vn[ic], col, vu[ia], vu[ib], vu[ic]);
            }
        }

        /// <summary>Konik gövde (seg kenarlı), yumuşak normaller. UV.x = 2 + AO (shader'da kabuk).</summary>
        void Trunk(float x, float y, float z, float r0, float r1, float h, int seg, Color col, float a0, float hTop, float ao0 = .55f, float ao1 = 1)
        {
            for (int k = 0; k < seg; k++)
            {
                float a = a0 + k * Mathf.PI * 2 / seg, b = a0 + (k + 1) * Mathf.PI * 2 / seg;
                Vector3 da = V(Mathf.Cos(a), 0, Mathf.Sin(a)), db = V(Mathf.Cos(b), 0, Mathf.Sin(b));
                Vector3 p0 = V(x, y, z) + da * r0, p1 = V(x, y, z) + db * r0, p2 = V(x, y + h, z) + db * r1, p3 = V(x, y + h, z) + da * r1;
                Vector2 u0 = new Vector2(2 + ao0, 0), u1 = new Vector2(2 + ao1, Mathf.Pow(h / hTop, 2));
                // Three düzeni: dışarıdan bakınca saat yönü tersi
                TriNU(p0, p3, p2, da, da, db, col, u0, u1, u1);
                TriNU(p0, p2, p1, da, db, db, col, u0, u1, u0);
                float ca = a * Mathf.Max(r0, .1f), cb = b * Mathf.Max(r0, .1f); int m = this.u1.Count - 6;
                this.u1[m] = new Vector2(ca, y); this.u1[m + 1] = new Vector2(ca, y + h); this.u1[m + 2] = new Vector2(cb, y + h); this.u1[m + 3] = new Vector2(ca, y); this.u1[m + 4] = new Vector2(cb, y + h); this.u1[m + 5] = new Vector2(cb, y);
            }
        }

        /// <summary>Yaprak kartı: merkez o, ışık normali nn, düzlemin iki ekseni (yarı boylar dahil), atlas gözü (Foliage). Çift taraflı.</summary>
        void Card(Vector3 o, Vector3 nn, Vector3 ex, Vector3 ey, int cell, bool flip, Color col, float ao, float wd)
        {
            int s0 = p.Count; p.Add(o - ex - ey); p.Add(o + ex - ey); p.Add(o + ex + ey); p.Add(o - ex + ey); float x0 = cell % 2 * .5f + .004f, y0 = cell / 2 * .5f + .004f, x1 = x0 + .492f, y1 = y0 + .492f; if (flip) (x0, x1) = (x1, x0);
            u1.Add(new Vector2(x0, y0)); u1.Add(new Vector2(x1, y0)); u1.Add(new Vector2(x1, y1)); u1.Add(new Vector2(x0, y1));
            for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); u.Add(new Vector2(ao, wd)); }
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2); t.Add(s0); t.Add(s0 + 2); t.Add(s0 + 3);
        }
        /// <summary>Topağın yüzeyine dağılmış yaprak kartları. m kart, hs yarı boy; kartlar yüzeye yatık değil: dalların uçları gibi dışa ve yana döner.</summary>
        void Leaves(Vector3 lc, float r, float sqy, int m, float hs, Vector3 cc, float R, float y0, float hTop, Color col, float sx, float sz, int seed, int cell)
        {
            float off = TH(sx, sz, seed * 31 + 400) * 6.28f;
            for (int k = 0; k < m; k++)
            {
                float yy = 1 - 2 * (k + .5f) / m, q = Mathf.Sqrt(1 - yy * yy), a = off + k * 2.39996f; float h1 = TH(sx + k, sz, seed + 410), h2 = TH(sx, sz + k, seed + 420), h3 = TH(sx + k, sz - k, seed + 430);
                var d = V(Mathf.Cos(a) * q, yy, Mathf.Sin(a) * q); var o = lc + V(d.x * r, d.y * r * sqy, d.z * r) * (.74f + .26f * h1);
                var nTop = (o - cc).normalized; var nn = (d * .4f + nTop * 1.7f + V(0, .3f, 0)).normalized;   // ışık topağa değil tacın bütününe göre
                var side = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var up = Vector3.Cross(side, d); float ro = h2 * 6.28f, ti = .35f + .75f * h3;   // dışa eğim
                var e1 = side * Mathf.Cos(ro) + up * Mathf.Sin(ro); var e2 = (Vector3.Cross(d, e1) * Mathf.Cos(ti) + d * Mathf.Sin(ti)).normalized; float s = hs * (.8f + .4f * h1);
                float hu = Mathf.Clamp01((o.y - (cc.y - R * .85f)) / (R * 1.7f)), ou = Mathf.Clamp01((o - cc).magnitude / R), ao = Mathf.Lerp(.5f, 1, hu) * Mathf.Lerp(.62f, 1, ou * ou), w = Mathf.Clamp01((o.y - y0) / hTop);
                var cl = col * (.9f + .2f * h2); cl.a = 1; Card(o, nn, e1 * s, e2 * s, h3 > .8f && cell == 0 ? 3 : cell, h1 > .5f, cl, ao, w * w);
            }
        }
        readonly List<(Vector3 c, float r)> crown = new List<(Vector3, float)>();
        /// <summary>Taç: topaklar (crown) üç ayrıntı düzeyinde. Yakın: sık kart + içte koyu kütle; orta: az ve iri kart; uzak: tek kütle + birkaç kart.</summary>
        void Crown(Vector3 cc, float R, float y, float hTop, Color lc, float x, float z)
        {
            Lod ??= new Geo(); Lod2 ??= new Geo(); int k = 0;
            foreach (var (o, r) in crown)
            {
                var cl = lc * (.97f + .06f * TH(x, z, 50 + k)); cl.a = 1; float big = Mathf.Clamp(r / 1.1f, .5f, 1.8f); int m = Mathf.RoundToInt(17 * Mathf.Sqrt(big) + 3);
                Lump(o, r * .5f, cc, R, y, hTop, cl, x, z, k, .25f); Leaves(o, r, .88f, m, Mathf.Min(.6f, .27f + .24f * r), cc, R, y, hTop, cl, x, z, k, 0);
                Lod.Lump(o, r * .62f, cc, R, y, hTop, cl, x, z, k, .2f); Lod.Leaves(o, r, .88f, 5, .3f + .4f * r, cc, R, y, hTop, cl, x, z, k, 0); k++;
            }
            Lod2.Lump(cc, .82f * R, cc, R, y, hTop, lc, x, z, 0, .22f); Lod2.Leaves(cc, R * .95f, .9f, 9, .52f * R, cc, R, y, hTop, lc, x, z, 0, 0); crown.Clear();
        }
        /// <summary>Topağa giden dal: gövde ucundan topağın içine, üç kenarlı koni.</summary>
        void Limb(Vector3 a, Vector3 b, float r0, float r1, Color col, float y0, float hTop)
        {
            var d = (b - a).normalized; var s = Vector3.Cross(d, Vector3.up).normalized; var e = Vector3.Cross(s, d); float wa = Mathf.Pow(Mathf.Clamp01((a.y - y0) / hTop), 2), wb = Mathf.Pow(Mathf.Clamp01((b.y - y0) / hTop), 2);
            for (int k = 0; k < 4; k++)
            {
                float q = k * Mathf.PI / 2, w = q + Mathf.PI / 2; var n0 = s * Mathf.Cos(q) + e * Mathf.Sin(q); var n1 = s * Mathf.Cos(w) + e * Mathf.Sin(w); Vector2 ua = new Vector2(2.7f, wa), ub = new Vector2(2.55f, wb);
                TriNU(a + n0 * r0, b + n0 * r1, b + n1 * r1, n0, n0, n1, col, ua, ub, ub); TriNU(a + n0 * r0, b + n1 * r1, a + n1 * r0, n0, n1, n1, col, ua, ub, ua); int m = u1.Count - 6; float L = (b - a).magnitude;
                u1[m] = new Vector2(q * .1f, 0); u1[m + 1] = new Vector2(q * .1f, L); u1[m + 2] = new Vector2(w * .1f, L); u1[m + 3] = new Vector2(q * .1f, 0); u1[m + 4] = new Vector2(w * .1f, L); u1[m + 5] = new Vector2(w * .1f, 0);
            }
        }

        /// <summary>Ağaç: JS ile aynı yer ve ölçüler (taç merkezi 3,2s, yarıçap 1,8s; çarpışma ayrı). Unity'ye özel: dallanan gövde,
        /// yaprak kartlarından taç, üç ayrıntı düzeyi. Ağaç başına ton/şekil konumdan gelir (TH), Rng tüketmez.</summary>
        public void Tree(float x, float y, float z, float s, Color trunk, Color leaf)
        {
            float R = 1.8f * s, cy = y + 3.2f * s, hTop = cy + R - y, br = .84f + .24f * TH(x, z, 1), hu = TH(x, z, 2);
            var lc = leaf * br; lc = hu < .5f ? Color.Lerp(lc, new Color(lc.r * .84f, lc.g * .96f, lc.b * 1.1f), (.5f - hu) * 1.6f) : Color.Lerp(lc, new Color(lc.r * 1.12f, lc.g * 1.0f, lc.b * .8f), (hu - .5f) * 1.6f); lc.a = 1;
            var tc = Color.Lerp(trunk, new Color(.39f, .365f, .31f), .75f) * (.85f + .25f * TH(x, z, 3)); tc.a = 1; var cc = V(x, cy, z); float a0 = TH(x, z, 4) * Mathf.PI * 2, fork = y + 1.45f * s;
            var top = V(x + (TH(x, z, 8) - .5f) * .3f * s, fork, z + (TH(x, z, 9) - .5f) * .3f * s);
            Trunk(x, y - .08f, z, .34f * s, .2f * s, .45f * s, 8, tc, a0, hTop, .5f, .85f); Trunk(x, y + .37f * s, z, .2f * s, .15f * s, fork - y - .37f * s, 8, tc, a0, hTop, .85f, .8f);
            crown.Clear(); crown.Add((cc + V(0, .06f * R, 0), .56f * R)); Limb(V(x, fork - .1f, z), cc + V(0, .2f * R, 0), .14f * s, .05f * s, tc, y, hTop);
            int lm = 6 + (TH(x, z, 12) > .5f ? 1 : 0);
            for (int k = 0; k < lm; k++)
            {
                float an = a0 + k * Mathf.PI * 2 / lm + (TH(x, z, 10 + k) - .5f) * .8f, dd = (.5f + .24f * TH(x, z, 20 + k)) * R, dy = (-.2f + .55f * TH(x, z, 30 + k)) * R; var o = cc + V(Mathf.Cos(an) * dd, dy, Mathf.Sin(an) * dd);
                crown.Add((o, (.3f + .13f * TH(x, z, 40 + k)) * R)); Limb(V(x, fork - .15f, z), Vector3.Lerp(V(x, fork, z), o, .85f), .11f * s, .035f * s, tc, y, hTop);
            }
            crown.Add((cc + V((TH(x, z, 5) - .5f) * .5f * R, .58f * R, (TH(x, z, 6) - .5f) * .5f * R), .4f * R)); crown.Add((cc + V((TH(x, z, 15) - .5f) * .9f * R, .42f * R, (TH(x, z, 16) - .5f) * .9f * R), .3f * R)); Crown(cc, R, y, hTop, lc, x, z);
            Lod.Trunk(x, y - .05f, z, .3f * s, .14f * s, 2.3f * s, 5, tc, a0, hTop); Lod2.Trunk(x, y - .05f, z, .28f * s, .14f * s, 2.3f * s, 4, tc, a0, hTop);
        }

        /// <summary>Kaldırım ağacı: budanmış yüksek gövde (taç 3 m'nin üstünde), dar taç.</summary>
        public void StreetTree(float x, float y, float z, float s, Color trunk, Color leaf)
        {
            float R = 1.5f * s, cy = y + 4.35f * s + .3f, hTop = cy + R * 1.2f - y; var cc = V(x, cy, z); float a0 = TH(x, z, 4) * Mathf.PI * 2, br = .88f + .2f * TH(x, z, 1), fork = cy - R * 1.12f; var lc = leaf * br; lc.a = 1;
            Trunk(x, y - .05f, z, .19f, .13f, .4f, 8, trunk, a0, hTop, .5f, .85f); Trunk(x, y + .35f, z, .13f, .1f, fork - y - .35f, 8, trunk, a0, hTop, .85f, .8f); crown.Clear(); crown.Add((cc, .56f * R)); crown.Add((cc + V((TH(x, z, 5) - .5f) * .4f * R, .7f * R, (TH(x, z, 6) - .5f) * .4f * R), .42f * R)); Limb(V(x, fork - .05f, z), cc + V(0, .5f * R, 0), .095f, .03f, trunk, y, hTop);
            for (int k = 0; k < 6; k++) { float an = a0 + k * Mathf.PI / 3 + (TH(x, z, 60 + k) - .5f) * .7f; var o = cc + V(Mathf.Cos(an) * .54f * R, (-.3f + .75f * TH(x, z, 30 + k)) * R, Mathf.Sin(an) * .54f * R); crown.Add((o, (.3f + .13f * TH(x, z, 40 + k)) * R)); Limb(V(x, fork - .1f, z), Vector3.Lerp(V(x, fork, z), o, .85f), .07f, .025f, trunk, y, hTop); }
            Crown(cc, R, y, hTop, lc, x, z); Lod.Trunk(x, y - .05f, z, .16f, .1f, fork - y + .4f, 5, trunk, a0, hTop); Lod2.Trunk(x, y - .05f, z, .16f, .1f, fork - y + .5f, 4, trunk, a0, hTop);
        }
        /// <summary>Çalı topağı.</summary>
        public void Bush(float x, float y, float z, float r, float h, Color leaf)
        {
            Lod ??= new Geo(); Lod2 ??= new Geo(); var o = V(x, y, z); float R = Mathf.Max(r, h); var lc = leaf * (.88f + .22f * TH(x, z, 7)); lc.a = 1; Lump(o, R * .72f, o, r * 1.1f, y - h, h * 9, lc, x, z, 0, .2f); Leaves(o, R * .95f, .9f, 15, .24f + .2f * R, o, R, y - h, h * 9, lc, x, z, 0, 1);
            Lod.Lump(o, R * .85f, o, r * 1.1f, y - h, h * 9, lc, x, z, 0, .2f); Lod.Leaves(o, R, .9f, 4, .6f * R, o, R, y - h, h * 9, lc, x, z, 0, 1); Lod2.Lump(o, R, o, r * 1.1f, y - h, h * 9, lc, x, z, 0, .1f);
        }
        /// <summary>Küçük bitki (saksı, pencere önü, tarh): yalnız kartlar; m kart, hs yarı boy. Ayrıntı düzeyi yok.</summary>
        public void Sprig(float x, float y, float z, float r, float h, int m, float hs, Color leaf, int cell = 1)
        { var o = V(x, y, z); leaf.a = 1; Leaves(o, r, h / r, m, hs, o, Mathf.Max(r, h), y - h, h * 14, leaf, x, z, 3, cell); }
        /// <summary>Tarh öbeği: altta yaprak, üstte çiçek rengi kartlar; orta uzaklıkta tek kart, uzakta yok.</summary>
        public void Flower(float x, float y, float z, float r, Color leaf, Color bloom)
        { Lod ??= new Geo(); Lod2 ??= new Geo(); Sprig(x, y, z, r, r * .7f, 7, r * .85f, leaf); Sprig(x, y + r * .55f, z, r * .75f, r * .4f, 5, r * .5f, bloom); Lod.Sprig(x, y, z, r * .6f, r * .5f, 2, r * 1.3f, leaf); Lod.Sprig(x, y + r * .6f, z, r * .5f, r * .3f, 2, r * .8f, bloom); }
        /// <summary>Budanmış çit: içte dolu gövde, yüzlerinde sık küçük yaprak kartları (kutu gibi durmaz ama hizalı kalır). a: yön (x ekseni → u).</summary>
        public void Hedge(float cx, float cz, float w, float d, float a, float y0, float h, Color leaf)
        {
            Lod ??= new Geo(); Lod2 ??= new Geo(); leaf.a = 1; float ca = Mathf.Cos(a), sa = Mathf.Sin(a); Vector3 U = V(ca, 0, -sa), W = V(sa, 0, ca), C = V(cx, y0, cz);
            void Core(Geo g, float ins, float ao)
            {
                float hw = w / 2 - ins, hd = d / 2 - ins, H = h - ins;
                void F(Vector3 o, Vector3 ex, Vector3 ey, Vector3 nn, bool side) { Vector2 lo = new Vector2(side ? ao * .55f : ao, 0), hi = new Vector2(ao, 0); g.TriNU(o - ex - ey, o + ex - ey, o + ex + ey, nn, nn, nn, leaf, lo, lo, hi); g.TriNU(o - ex - ey, o + ex + ey, o - ex + ey, nn, nn, nn, leaf, lo, hi, hi); }
                var up = V(0, H / 2, 0); F(C + W * hd + up, U * hw, up, W, true); F(C - W * hd + up, -U * hw, up, -W, true); F(C + U * hw + up, -W * hd, up, U, true); F(C - U * hw + up, W * hd, up, -U, true); F(C + V(0, H, 0), U * hw, -W * hd, Vector3.up, false);
            }
            Core(this, .1f, .62f); Core(Lod, .03f, 1.25f); Core(Lod2, 0, 1.3f);
            void Face(Vector3 o, Vector3 ex, Vector3 ey, float lx, float ly, Vector3 nn)
            {
                const float st = .4f; int nx = Mathf.Max(1, Mathf.RoundToInt(lx / st)), ny = Mathf.Max(1, Mathf.RoundToInt(ly / st));
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
                    {
                        float h1 = TH(cx + i * .7f + nn.x * 9, cz + j * .7f + nn.z * 9, 440), h2 = TH(cx + j + nn.x * 5, cz + i * .7f + nn.y * 9, 441), h3 = TH(cx - i, cz - j * .5f + nn.z * 5, 442); var q = o + ex * ((i + .5f + (h1 - .5f) * .6f) / nx - .5f) * lx + ey * ((j + .5f + (h2 - .5f) * .6f) / ny - .5f) * ly - nn * (.03f + .06f * h3);
                        float ro = h2 * 6.28f, ti = (h3 - .3f) * .7f; var e1 = ex * Mathf.Cos(ro) + ey * Mathf.Sin(ro); var e2 = Vector3.Cross(nn, e1) * Mathf.Cos(ti) + nn * Mathf.Sin(ti); float s = .3f + .06f * h1, up = Mathf.Clamp01((q.y - y0) / h); var cl = leaf * (.86f + .28f * h1); cl.a = 1;
                        Card(q, (nn + V(0, .35f, 0) + (V(h1, h2, h3) - V(.5f, .5f, .5f)) * .4f).normalized, e1 * s, e2 * s, 1, h2 > .5f, cl, Mathf.Lerp(.55f, 1, up), .06f * up);
                    }
            }
            var m = V(0, h / 2, 0); Face(C + W * (d / 2) + m, U, Vector3.up, w, h, W); Face(C - W * (d / 2) + m, U, Vector3.up, w, h, -W); Face(C + U * (w / 2) + m, W, Vector3.up, d, h, U); Face(C - U * (w / 2) + m, W, Vector3.up, d, h, -U); Face(C + V(0, h, 0), U, W, w, d, Vector3.up);
        }
        public void HedgeAABB(float x0, float z0, float x1, float z1, float y0, float h, Color leaf) => Hedge((x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0, 0, y0, h, leaf);

        /// <summary>Bitki Geo'su için üç seviyeli LODGroup: yakın ≈ farM/2 metreye kadar, orta farM·1,4'e kadar, sonrası uzak. Tüm grup birlikte geçer.</summary>
        public GameObject ToObjectLod(string name, Transform parent, Material mat, float farM = 130)
        {
            if (Lod == null || Lod2 == null) return ToObject(name, parent, mat);
            var root = new GameObject(name); root.transform.SetParent(parent, false); var gs = new[] { ToObject("yakin", root.transform, mat), Lod.ToObject("orta", root.transform, mat), Lod2.ToObject("uzak", root.transform, mat) };
            if (gs[0] == null || gs[1] == null || gs[2] == null) return root; var lg = root.AddComponent<LODGroup>(); LOD L(float h, int k) => new LOD(h, new Renderer[] { gs[k].GetComponent<Renderer>() });
            lg.SetLODs(new[] { L(.5f, 0), L(.1f, 1), L(.001f, 2) }); lg.RecalculateBounds();
            // göreli yükseklik = boyut / (2·tan(fov/2)·mesafe); kamera fov 62°
            float T(float m) => lg.size / (2 * Mathf.Tan(31 * Mathf.Deg2Rad) * m) / Mathf.Max(.1f, QualitySettings.lodBias); float t0 = Mathf.Clamp(T(farM * .58f), .004f, .95f), t1 = Mathf.Min(T(farM * 1.4f), t0 * .8f);
            lg.SetLODs(new[] { L(t0, 0), L(t1, 1), L(.0005f, 2) }); return root;
        }

        /// <summary>farM metreden uzakta hiç çizilmeyen mesh (küçük sokak eşyası, yazılar).</summary>
        public GameObject ToObjectNear(string name, Transform parent, Material mat, float farM, bool castShadow = true)
        {
            var go = ToObject(name, parent, mat, castShadow); if (go == null) return null;
            var lg = go.AddComponent<LODGroup>(); var r = new Renderer[] { go.GetComponent<Renderer>() };
            lg.SetLODs(new[] { new LOD(.5f, r) }); lg.RecalculateBounds();
            float t0 = lg.size / (2 * Mathf.Tan(31 * Mathf.Deg2Rad) * farM) / Mathf.Max(.1f, QualitySettings.lodBias);
            lg.SetLODs(new[] { new LOD(Mathf.Clamp(t0, .002f, .95f), r) }); return go;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // ---------- çokgen döşemeler (JS: slab, slabPred, ivals) ----------
        public static float PolyArea(List<Vector2> p)
        {
            float s = 0;
            for (int k = 0; k < p.Count; k++) { var a = p[k]; var b = p[(k + 1) % p.Count]; s += a.x * b.y - b.x * a.y; }
            return s / 2;
        }

        /// <summary>Yarım düzlem kırpması: sg*(p·n - c) ≥ 0 kalan kısım. JS: clipHalf.</summary>
        public static List<Vector2> ClipHalf(List<Vector2> poly, float nx, float nz, float c, float sg)
        {
            var o = new List<Vector2>();
            for (int k = 0; k < poly.Count; k++)
            {
                Vector2 P = poly[k], Q = poly[(k + 1) % poly.Count];
                float a = sg * (P.x * nx + P.y * nz - c), b = sg * (Q.x * nx + Q.y * nz - c);
                if (a >= 0) o.Add(P);
                if ((a >= 0) != (b >= 0)) { float t = a / (a - b); o.Add(P + (Q - P) * t); }
            }
            return o;
        }

        /// <summary>Yıldız biçimli çokgenden (poly[0]'dan yelpaze) kalınlıklı döşeme. JS: Geo.slab.</summary>
        public void Slab(List<Vector2> poly, float y0, float y1, Color col)
        {
            if (PolyArea(poly) > 0) { poly = new List<Vector2>(poly); poly.Reverse(); }
            var q = new List<Vector2>();
            for (int k = 0; k < poly.Count; k++)
            {
                Vector2 a = poly[k], b = poly[(k + 1) % poly.Count];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 5));
                for (int t = 0; t < n; t++) q.Add(a + (b - a) * t / n);
            }
            int m = q.Count;
            for (int k = 1; k < m - 1; k++) TriN(V(q[0].x, y1, q[0].y), V(q[k].x, y1, q[k].y), V(q[k + 1].x, y1, q[k + 1].y), Vector3.up, col);
            for (int k = 0; k < m; k++)
            {
                Vector2 p0 = q[k], p1 = q[(k + 1) % m]; float ex = p1.x - p0.x, ez = p1.y - p0.y, l = Mathf.Sqrt(ex * ex + ez * ez); if (l < 1e-6f) l = 1;
                Quad(V(p0.x, y0, p0.y), V(p1.x, y0, p1.y), V(p1.x, y1, p1.y), V(p0.x, y1, p0.y), new Vector3(-ez / l, 0, ex / l), 0, 0, col);
            }
        }

        void TriN(Vector3 a, Vector3 b, Vector3 cc, Vector3 nn, Color col)
        {
            int s0 = p.Count; p.Add(a); p.Add(b); p.Add(cc);
            for (int k = 0; k < 3; k++) { n.Add(nn); c.Add(col); u.Add(Vector2.zero); }
            t.Add(s0); t.Add(s0 + 1); t.Add(s0 + 2);
        }

        /// <summary>z satırında pred'i sağlayan x aralıkları (kenarlar ikiye bölmeyle inceltilir). JS: ivals.</summary>
        public static List<Vector2> Ivals(float z, float x0, float x1, System.Func<float, float, bool> pred, float step = .5f)
        {
            var o = new List<Vector2>();
            int n = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / step)); float st = (x1 - x0) / n;
            bool pv = pred(x0, z); float a = x0;
            for (int q = 1; q <= n; q++)
            {
                float x = x0 + q * st; bool v = pred(x, z);
                if (v != pv)
                {
                    float lo = x - st, hi = x;
                    for (int it = 0; it < 7; it++) { float mm = (lo + hi) / 2; if (pred(mm, z) == pv) lo = mm; else hi = mm; }
                    float e = (lo + hi) / 2;
                    if (pv) o.Add(new Vector2(a, e)); else a = e;
                    pv = v;
                }
            }
            if (pv) o.Add(new Vector2(a, x1));
            o.RemoveAll(v => v.y - v.x <= .05f);
            return o;
        }

        /// <summary>Dikdörtgen içinde pred'i sağlayan alanı kavisli kenarlı döşeme olarak üretir. uvs>0 ise üst yüz dünya UV'li. JS: slabPred.</summary>
        public void SlabPred(float x0, float z0, float x1, float z1, float y0, float y1, Color col, System.Func<float, float, bool> pred, float uvs = 0, Geo sides = null, float rowStep = 1, float colStep = .5f)
        {
            var S = sides ?? this; int[] ma = new int[8], mb = new int[8]; bool[] da = new bool[8], db = new bool[8]; var grp = new List<int>();
            int n = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / rowStep)); float st = (z1 - z0) / n;
            var R = new List<(float z, List<Vector2> iv)>();
            for (int k = 0; k <= n; k++) { float z = z0 + k * st; R.Add((z, Ivals(Mathf.Clamp(z, z0 + .02f, z1 - .02f), x0, x1, pred, colStep))); }
            void Side(Vector2 a, Vector2 b)
            {
                float ex = b.x - a.x, ez = b.y - a.y, l = Mathf.Sqrt(ex * ex + ez * ez); if (l < 1e-3f) return;
                S.Quad(V(a.x, y0, a.y), V(b.x, y0, b.y), V(b.x, y1, b.y), V(a.x, y1, a.y), new Vector3(-ez / l, 0, ex / l), 0, 0, col);
            }
            float Lr(float a, float b, float tt) => a + (b - a) * tt;
            void TopQ(Vector3 a, Vector3 b, Vector3 cc, Vector3 d) { if (uvs > 0) QuadUV(a, b, cc, d, Vector3.up, col, uvs); else Quad(a, b, cc, d, Vector3.up, 0, 0, col); }
            void Trap(float za, Vector2 A, float zb, Vector2 Bv)
            {
                int m = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(A.y - A.x, Bv.y - Bv.x) / 5));
                for (int k = 0; k < m; k++)
                {
                    float t0 = (float)k / m, t1 = (float)(k + 1) / m;
                    TopQ(V(Lr(Bv.x, Bv.y, t0), y1, zb), V(Lr(Bv.x, Bv.y, t1), y1, zb), V(Lr(A.x, A.y, t1), y1, za), V(Lr(A.x, A.y, t0), y1, za));
                }
                Side(new Vector2(A.x, za), new Vector2(Bv.x, zb)); Side(new Vector2(Bv.y, zb), new Vector2(A.y, za));
            }
            void SideX(float a, float b, float z, bool f)
            {
                int m = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(b - a) / 5));
                for (int k = 0; k < m; k++)
                {
                    float pp = Lr(a, b, (float)k / m), qq = Lr(a, b, (float)(k + 1) / m);
                    if (f) Side(new Vector2(qq, z), new Vector2(pp, z)); else Side(new Vector2(pp, z), new Vector2(qq, z));
                }
            }
            // Unity'ye özel: eşi olmayan aralığın ucu. JS'te yarım satırda düz kesiliyordu; kenar satırlara neredeyse paralelse
            // (kavisli cadde kıyısı) her satırda bir basamak kalıyordu. Şimdi aralık boyunca ~1 m'de bir, kenarın zr'den zf'ye
            // doğru nerede bittiği ikiye bölmeyle bulunur ve döşeme o eğriye kadar uzar.
            void Cap(Vector2 v, float zr, float zf)
            {
                int m = Mathf.Max(1, Mathf.CeilToInt((v.y - v.x) / 1f));
                var xs = new float[m + 1]; var zs = new float[m + 1];
                for (int k2 = 0; k2 <= m; k2++)
                {
                    float px = Mathf.Lerp(v.x + .01f, v.y - .01f, (float)k2 / m), lo = zr, hi = zf;
                    if (!pred(px, zr)) hi = zr;
                    else if (pred(px, zf)) lo = hi = zf;
                    else for (int it = 0; it < 6; it++) { float mm = (lo + hi) / 2; if (pred(px, mm)) lo = mm; else hi = mm; }
                    xs[k2] = px; zs[k2] = (lo + hi) / 2;
                }
                xs[0] = v.x; xs[m] = v.y;
                bool up = zf > zr;   // satırın üstüne (+z) mi uzanıyor
                for (int k2 = 0; k2 < m; k2++)
                {
                    float xa = xs[k2], xb = xs[k2 + 1];
                    if (up) TopQ(V(xa, y1, zs[k2]), V(xb, y1, zs[k2 + 1]), V(xb, y1, zr), V(xa, y1, zr));
                    else TopQ(V(xa, y1, zr), V(xb, y1, zr), V(xb, y1, zs[k2 + 1]), V(xa, y1, zs[k2]));
                    if (up) Side(new Vector2(xa, zs[k2]), new Vector2(xb, zs[k2 + 1])); else Side(new Vector2(xb, zs[k2 + 1]), new Vector2(xa, zs[k2]));
                }
                if (up) { Side(new Vector2(v.x, zr), new Vector2(v.x, zs[0])); Side(new Vector2(v.y, zs[m]), new Vector2(v.y, zr)); }
                else { Side(new Vector2(v.x, zs[0]), new Vector2(v.x, zr)); Side(new Vector2(v.y, zr), new Vector2(v.y, zs[m])); }
            }
            // tek aralık (one, z1) ↔ öbür satırda grp'deki aralıklar (many, z2): one aradaki boşlukların ortasından parçalanır,
            // her parça karşılığıyla yamuk olur; boşlukların altında/üstünde kalan kenar Cap ile aranır
            void Fan(Vector2 one, float z1, List<Vector2> many, float z2)
            {
                for (int g = 0; g < grp.Count; g++)
                {
                    var mv = many[grp[g]];
                    float s0 = g == 0 ? one.x : (many[grp[g - 1]].y + mv.x) / 2, s1 = g == grp.Count - 1 ? one.y : (mv.y + many[grp[g + 1]].x) / 2;
                    var sub = new Vector2(s0, s1);
                    if (z1 < z2) Trap(z1, sub, z2, mv); else Trap(z2, mv, z1, sub);
                    if (g < grp.Count - 1) Cap(new Vector2(mv.y, many[grp[g + 1]].x), z1, z2);
                }
            }
            foreach (var v in R[0].iv) SideX(v.x, v.y, z0, true);
            foreach (var v in R[n].iv) SideX(v.x, v.y, z1, false);
            for (int k = 0; k < n; k++)
            {
                var (za, A) = R[k]; var (zb, Bv) = R[k + 1];
                // Unity'ye özel: aralıklar tek tek eşlenir. JS'te iki satırın aralık sayısı tutmazsa (bir şerit bitince, ikiye
                // bölününce) satırdaki TÜM aralıklar yarım satırlık dikdörtgen oluyordu → kavisli kenarlarda basamaklar.
                // Şimdi birebir örtüşen çift yamuk olur; bölünme/birleşmede tek aralık boşluk ortalarından parçalanıp eşlerine bağlanır (Fan),
                // hiç eşi olmayan aralığın ucu satır arasında ikiye bölmeyle bulunup kapatılır (Cap); karışık artık yarım satır dikdörtgen kalır.
                int na = A.Count, nb = Bv.Count;
                if (ma.Length < na) ma = new int[na * 2]; if (mb.Length < nb) mb = new int[nb * 2];
                for (int q = 0; q < na; q++) ma[q] = -1; for (int q = 0; q < nb; q++) mb[q] = -1;
                for (int qa = 0; qa < na; qa++) for (int qb = 0; qb < nb; qb++)
                        if (A[qa].x < Bv[qb].y && Bv[qb].x < A[qa].y) { ma[qa] = ma[qa] == -1 ? qb : -2; mb[qb] = mb[qb] == -1 ? qa : -2; }
                float zm = (za + zb) / 2;
                if (da.Length < na) da = new bool[na * 2]; if (db.Length < nb) db = new bool[nb * 2];
                for (int q = 0; q < na; q++) da[q] = false; for (int q = 0; q < nb; q++) db[q] = false;
                // birebir
                for (int q = 0; q < na; q++) if (ma[q] >= 0 && mb[ma[q]] == q) { Trap(za, A[q], zb, Bv[ma[q]]); da[q] = db[ma[q]] = true; }
                // bölünme (A'daki bir aralık B'de birkaç aralığa) ve birleşme (tersi): yalnız o aralıklara örtüşüyorlarsa
                for (int q = 0; q < na; q++)
                {
                    if (ma[q] != -2) continue; grp.Clear(); bool clean = true;
                    for (int qb = 0; qb < nb; qb++) if (A[q].x < Bv[qb].y && Bv[qb].x < A[q].y) { grp.Add(qb); if (mb[qb] != q) clean = false; }
                    if (!clean) continue;
                    Fan(A[q], za, Bv, zb); da[q] = true; foreach (int qb in grp) db[qb] = true;
                }
                for (int q = 0; q < nb; q++)
                {
                    if (mb[q] != -2 || db[q]) continue; grp.Clear(); bool clean = true;
                    for (int qa = 0; qa < na; qa++) if (A[qa].x < Bv[q].y && Bv[q].x < A[qa].y) { grp.Add(qa); if (ma[qa] != q) clean = false; }
                    if (!clean) continue;
                    Fan(Bv[q], zb, A, za); db[q] = true; foreach (int qa in grp) da[qa] = true;
                }
                // kalanlar: hiç örtüşmeyen → kenar aranır; karışık örtüşme → JS'teki gibi yarım satır
                for (int q = 0; q < na; q++)
                {
                    if (da[q]) continue;
                    if (ma[q] == -1) Cap(A[q], za, zb);
                    else { var v = A[q]; Trap(za, v, zm, v); Side(new Vector2(v.x, zm), new Vector2(v.y, zm)); }
                }
                for (int q = 0; q < nb; q++)
                {
                    if (db[q]) continue;
                    if (mb[q] == -1) Cap(Bv[q], zb, za);
                    else { var v = Bv[q]; Trap(zm, v, zb, v); Side(new Vector2(v.y, zm), new Vector2(v.x, zm)); }
                }
            }
        }

        /// <summary>Dikey silindir (n kenarlı prizma), taban y0, yükseklik h, yarıçaplar rx/rz. JS: G.cyl ölçekli.</summary>
        public void Cyl(float cx, float y0, float cz, float rx, float h, float rz, Color col, int seg = 12, float rTop = -1)
        {
            if (CutSkip(cx, cz, Mathf.Abs(rx), Mathf.Abs(rz), y0 + h)) return;   // JS addMesh(G.cyl) kesik denetimi
            float k2 = rTop < 0 ? 1 : rTop;
            float y1 = y0 + h;
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                Vector3 b0 = V(cx + Mathf.Cos(a0) * rx, y0, cz + Mathf.Sin(a0) * rz), b1 = V(cx + Mathf.Cos(a1) * rx, y0, cz + Mathf.Sin(a1) * rz);
                Vector3 t0 = V(cx + Mathf.Cos(a0) * rx * k2, y1, cz + Mathf.Sin(a0) * rz * k2), t1 = V(cx + Mathf.Cos(a1) * rx * k2, y1, cz + Mathf.Sin(a1) * rz * k2);
                float am = (a0 + a1) / 2;
                Quad(b1, b0, t0, t1, new Vector3(Mathf.Cos(am), 0, Mathf.Sin(am)), 0, 0, col);
                TriN(V(cx, y1, cz), t1, t0, Vector3.up, col);
            }
        }

        /// <summary>Cyl'in ucuz ve yumuşak gölgeli hali (sokak eşyası): yan yüz köşeleri paylaşılır (kenar başına 7 yerine 3 köşe).</summary>
        public void Tube(float cx, float y0, float cz, float r, float h, Color col, int seg = 8, float rTop = -1, bool cap = true)
        {
            if (CutSkip(cx, cz, r, r, y0 + h)) return;
            float r1 = rTop < 0 ? r : r * rTop, sl = (r - r1) / Mathf.Max(h, 1e-3f); int s = p.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2 / seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a); var nn = new Vector3(ca, sl, sa).normalized;
                p.Add(V(cx + ca * r, y0, cz + sa * r)); p.Add(V(cx + ca * r1, y0 + h, cz + sa * r1));
                for (int q = 0; q < 2; q++) { n.Add(nn); c.Add(col); u.Add(Vector2.zero); }
            }
            for (int k = 0; k < seg; k++) { int b = s + k * 2; t.Add(b + 2); t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b + 1); t.Add(b + 3); }
            if (cap) Fan(V(cx, y0 + h, cz), Vector3.back, Vector3.left, r1, seg, Vector3.up, col, -Mathf.PI / 2);
        }

        /// <summary>Halka (yatay düzlem), iç/dış yarıçap. JS: RingGeometry.</summary>
        public void Ring(float cx, float y, float cz, float r0, float r1, Color col, int seg = 56)
        {
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                Vector3 i0 = V(cx + Mathf.Cos(a0) * r0, y, cz + Mathf.Sin(a0) * r0), i1 = V(cx + Mathf.Cos(a1) * r0, y, cz + Mathf.Sin(a1) * r0);
                Vector3 o0 = V(cx + Mathf.Cos(a0) * r1, y, cz + Mathf.Sin(a0) * r1), o1 = V(cx + Mathf.Cos(a1) * r1, y, cz + Mathf.Sin(a1) * r1);
                Quad(i1, o1, o0, i0, Vector3.up, 0, 0, col);
            }
        }

        /// <summary>Basit küre (düşük poligon), ampuller için.</summary>
        public void Ball(float x, float y, float z, float r, Color col)
        {
            Vector3 top = V(x, y + r, z), bot = V(x, y - r, z);
            for (int k = 0; k < 6; k++)
            {
                float a0 = k * Mathf.PI / 3, a1 = (k + 1) * Mathf.PI / 3;
                Vector3 p0 = V(x + Mathf.Cos(a0) * r, y, z + Mathf.Sin(a0) * r), p1 = V(x + Mathf.Cos(a1) * r, y, z + Mathf.Sin(a1) * r);
                Tri(p0, top, p1, col); Tri(p1, bot, p0, col);
            }
        }

        static readonly List<Vector3> sP = new List<Vector3>(), sN = new List<Vector3>(); static readonly List<int> sT = new List<int>();
        public Mesh ToMesh()
        {
            if (p.Count == 0) return null;
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            // ortak tamponlar (ana iş parçacığı; Set* kopyalar) → her mesh için dizi çöpü yok
            sP.Clear(); sN.Clear(); sT.Clear();
            for (int k = 0; k < p.Count; k++) { var v = p[k]; sP.Add(new Vector3(v.x, v.y, -v.z)); var q = n[k]; sN.Add(new Vector3(q.x, q.y, -q.z)); }
            // z'yi çevirmek görüntüyü Three ile aynı tutar; ama Three'de ön yüz saat yönü tersi (CCW),
            // Unity'de saat yönü (CW) olduğundan üçgen sırası ters çevrilir.
            for (int k = 0; k < t.Count; k += 3) { sT.Add(t[k]); sT.Add(t[k + 2]); sT.Add(t[k + 1]); }
            m.SetVertices(sP); m.SetNormals(sN); m.SetUVs(0, u); if (u1.Count == p.Count) m.SetUVs(1, u1); else if (MetalUV()) m.SetUVs(1, sM); m.SetColors(c); m.SetTriangles(sT, 0, false);
            m.RecalculateBounds();
            return m;
        }

        public GameObject ToObject(string name, Transform parent, Material mat, bool castShadow = true)
        {
            var mesh = ToMesh();
            if (mesh == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }
    }

    /// <summary>
    /// Çarpışma kutusu (JS'deki cols öğeleri: {x0,x1,z0,z1,h} veya obb). Şehir koordinatlarında, yönlü kutu.
    /// Oyun JS'deki gibi kendi basit fiziğini kullanır; Unity Physics şimdilik kullanılmıyor.
    /// </summary>
    public class Col
    {
        public float cx, cz, hw, hd, c = 1, s = 0, h;
        /// <summary>0'dan büyükse yerden havada duran kütle (avlu geçidinin üstündeki kat): altından geçilir; ışık haritası ve kamera için vardır.</summary>
        public float lo;
        public static Col AABB(float x0, float z0, float x1, float z1, float h) =>
            new Col { cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, hw = Mathf.Abs(x1 - x0) / 2, hd = Mathf.Abs(z1 - z0) / 2, h = h };
        public static Col OBB(float cx, float cz, float hw, float hd, float a, float h) =>
            new Col { cx = cx, cz = cz, hw = hw, hd = hd, c = Mathf.Cos(a), s = Mathf.Sin(a), h = h };
        /// <summary>Daire çarpışması (JS: {cx,cz,r}).</summary>
        public static Col Circle(float cx, float cz, float r, float h) => new Col { cx = cx, cz = cz, hw = r, hd = r, h = h, round = true };
        public bool round;
        /// <summary>Yol kenarına park etmiş durağan araba (ChunkManager.ParkedCar); testler yol engellerinden ayırsın diye.</summary>
        public bool car;
        /// <summary>Üstüne çıkılabilen yüzey (merdiven basamağı, sahanlık), üstü h'de. Yayaya, ayağından en çok CLIMB yüksekse zemin, değilse duvar;
        /// araba ve kamera için her zaman katı. Unity'ye özel.</summary>
        public bool step;
        public const float CLIMB = .5f;
        public static Col Step(float x0, float z0, float x1, float z1, float h) { var c = AABB(x0, z0, x1, z1, h); c.step = true; return c; }
        /// <summary>Ayağı y'de olan yayaya engel mi.</summary>
        public bool Blocks(float y) => !step || h - y > CLIMB;

        /// <summary>İki yönlü kutu çakışıyor mu (ayırıcı eksen testi), m pay. JS: obbHit.</summary>
        public static bool ObbHit(Col A, Col Q, float m)
        {
            float Pr(Col o, float ux, float uz) => Mathf.Abs(o.hw * (o.c * ux - o.s * uz)) + Mathf.Abs(o.hd * (o.s * ux + o.c * uz));
            foreach (var (ux, uz) in new[] { (A.c, -A.s), (A.s, A.c), (Q.c, -Q.s), (Q.s, Q.c) })
                if (Mathf.Abs((Q.cx - A.cx) * ux + (Q.cz - A.cz) * uz) > Pr(A, ux, uz) + Pr(Q, ux, uz) + m) return false;
            return true;
        }

        // yerel eksenler: u = (c, -s), v = (s, c)  (Geo.OBox ile aynı)
        void ToLocal(float x, float z, out float lu, out float lv) { float dx = x - cx, dz = z - cz; lu = dx * c - dz * s; lv = dx * s + dz * c; }

        public bool Contains(float x, float z, float margin)
        {
            if (round) return CityMath.Hypot(x - cx, z - cz) < hw + margin;
            ToLocal(x, z, out float lu, out float lv);
            return Mathf.Abs(lu) < hw + margin && Mathf.Abs(lv) < hd + margin;
        }

        /// <summary>r yarıçaplı daireyi kutunun dışına iter. Değiştiyse true.</summary>
        public bool PushOut(ref float x, ref float z, float r)
        {
            if (lo > 0) return false;
            if (round)
            {
                float ddx = x - cx, ddz = z - cz, dd = Mathf.Sqrt(ddx * ddx + ddz * ddz), R = hw + r;
                if (dd >= R) return false;
                if (dd < 1e-5f) { ddx = 1; ddz = 0; dd = 1; }
                x = cx + ddx / dd * R; z = cz + ddz / dd * R; return true;
            }
            ToLocal(x, z, out float lu, out float lv);
            float qu = Mathf.Clamp(lu, -hw, hw), qv = Mathf.Clamp(lv, -hd, hd);
            float du = lu - qu, dv = lv - qv, d2 = du * du + dv * dv;
            if (d2 >= r * r) return false;
            if (d2 > 1e-8f) { float d = Mathf.Sqrt(d2); lu = qu + du / d * r; lv = qv + dv / d * r; }
            else
            {   // merkez kutunun içinde: en yakın kenardan çıkar
                float ex = hw - Mathf.Abs(lu), ez = hd - Mathf.Abs(lv);
                if (ex < ez) lu = Mathf.Sign(lu == 0 ? 1 : lu) * (hw + r); else lv = Mathf.Sign(lv == 0 ? 1 : lv) * (hd + r);
            }
            x = cx + lu * c + lv * s; z = cz - lu * s + lv * c;
            return true;
        }
    }
}
