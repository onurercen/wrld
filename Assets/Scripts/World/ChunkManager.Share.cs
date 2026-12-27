using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: sokak eşyasının ortak modelleri. Model işlevi (Bench2, Bin, LampPost, ParkedCar…) ilk çağrıda boş bir çerçevede bir kez çalıştırılır, çıkan mesh'ler
    /// ve çarpışma kutuları saklanır; sonraki her çağrı yalnız konum ekler. Yerleşim, biçim ve çarpışma mesh'e gömülü halle aynı kalır. Aynalı çerçevenin modeli ayrı saklanır (yazılar ters dönmesin).
    /// </summary>
    public partial class ChunkManager
    {
        static readonly Dictionary<string, Instancing.Proto> shared = new Dictionary<string, Instancing.Proto>();
        static readonly Vector4 noTint = new Vector4(1, 1, 1, 0);
        static readonly Dictionary<string, Mesh> farTree = new Dictionary<string, Mesh>();   // 135 m'den uzakta çeşit ayırt edilmez: aynı uzak kütle paylaşılır
        const float TREE1 = 52, TREE2 = 135, CARLO = 42;

        /// <summary>Paylaşılan modeli ekle; false: şu an modelin kendisi üretiliyor, çağıran çizsin. key biçimi belirler, vr yer rastgelesine bağlı ayrıntının çeşidi.</summary>
        static bool Share(Ctx x, string key, int vr, Fr F, System.Action<Ctx, Fr> mk, float dy = 0, float scale = 1, Vector4? tint = null, float jit = 0, float tall = 1)
        {
            if (x.cap) return false; if (Geo.Cuts != null && Geo.CutPt(F.ox, F.oz, .3f)) return true;
            bool neg = F.ux * F.vz - F.uz * F.vx < 0; key = key + "#" + vr + (neg ? "-" : ""); if (!shared.TryGetValue(key, out var p)) shared[key] = p = Capture(key, vr, neg, mk);
            foreach (var c in p.cols)
            {
                var q = F.P(c.cx * scale, (neg ? -c.cz : c.cz) * scale); float ax = c.c, az = neg ? c.s : -c.s, dx = F.ux * ax + F.vx * az, dz = F.uz * ax + F.vz * az;   // kutunun x ekseni çerçevede
                x.cols.Add(new Col { cx = q.x, cz = q.y, hw = c.hw * scale, hd = c.hd * scale, c = Mathf.Abs(dx) < 1e-5f ? 0 : dx, s = Mathf.Abs(dz) < 1e-5f ? 0 : -dz, h = c.h * scale + dy, round = c.round, car = c.car, step = c.step });
            }
            foreach (var s in p.spots) { float nx = Mathf.Sin(s.face), nz = Mathf.Cos(s.face); if (neg) nz = -nz; AddSpot(x, F, s.x, neg ? -s.z : s.z, s.y + dy, new Vector2(F.ux * nx + F.vx * nz, F.uz * nx + F.vz * nz), s.role, s.act, s.h0, s.h1, s.p); }
            if (p.parts.Count == 0) return true; float vx = F.vx * (neg ? -1 : 1), vz = F.vz * (neg ? -1 : 1), px = F.ox, pz = F.oz;
            if (jit > 0)
            {   // elle konmuş gibi: birkaç derece dönük, birkaç santim kaymış (çarpışma kutusunun payı içinde)
                float a = (Geo.TH(px, pz, 931) - .5f) * 2 * jit, c = Mathf.Cos(a), k = Mathf.Sin(a), du = (Geo.TH(px, pz, 932) - .5f) * jit; (vx, vz) = (vx * c + vz * k, vz * c - vx * k); px += F.ux * du; pz += F.uz * du;
            }
            x.ins.Add(p, Mtx(px, dy, pz, vx, vz, scale, scale * tall), scale * Mathf.Max(1, tall), tint ?? Wear(F.ox, F.oz), 1);
            return true;
        }
        /// <summary>Boyası olmayan eşyada örnek değeri yalnız kir desenini ve yıpranmayı ayırır (CityProp): aynı bankın iki kopyası aynı yerinden kirlenmez.</summary>
        static Vector4 Wear(float px, float pz) => new Vector4(Geo.TH(px, pz, 933), Geo.TH(px, pz, 934), Geo.TH(px, pz, 935), .001f);
        /// <summary>Semt tarzı: 3×3 blokluk bölge aynı bank, kutu ve babayı kullanır; belediye sokağı tek kalemden döşer.</summary>
        static int Style(Ctx x, int k, int n) => (int)(Geo.TH(Mathf.FloorToInt(x.i / 3f) * 64, Mathf.FloorToInt(x.j / 3f) * 64, 936 + k) * n);
        /// <summary>Bakımlılık 0–1: yaprak, ot ve çöp yoğunluğu semtten semte değişir, komşu bloklarda birbirine yakındır.</summary>
        static float Unkempt(int i, int j) { float V(int a, int b) => Geo.TH(a * 64, b * 64, 939); float u = i / 4f, v = j / 4f; int a0 = Mathf.FloorToInt(u), b0 = Mathf.FloorToInt(v); u -= a0; v -= b0; return Mathf.Lerp(Mathf.Lerp(V(a0, b0), V(a0 + 1, b0), u), Mathf.Lerp(V(a0, b0 + 1), V(a0 + 1, b0 + 1), u), v); }
        /// <summary>Şehir konumu + modelin +v ekseninin şehirdeki yönü (birim) → Unity matrisi. pitch: u ekseni çevresinde yatırma (çatı eğimi).</summary>
        static Matrix4x4 Mtx(float px, float y, float pz, float vx, float vz, float s, float sy, float pitch = 0)
        {
            var m = Matrix4x4.identity; float c = Mathf.Cos(pitch), k = Mathf.Sin(pitch); Vector3 X = new Vector3(vz, 0, vx) * s, Z0 = new Vector3(-vx, 0, vz), Y = (Vector3.up * c + Z0 * k) * sy, Z = (Z0 * c - Vector3.up * k) * s;   // yerel Unity z = −v
            m.SetColumn(0, X); m.SetColumn(1, Y); m.SetColumn(2, Z); m.SetColumn(3, new Vector4(px, y, -pz, 1)); return m;
        }

        static Instancing.Proto Capture(string key, int vr, bool neg, System.Action<Ctx, Fr> mk, float far = 1e9f, System.Action<Instancing.Proto> last = null)
        {
            var cuts = Geo.Cuts; Geo.Cuts = null; float ox = vr * 64; var F = new Fr(ox, 0, 1, 0, 0, neg ? -1 : 1); var p = new Instancing.Proto { name = key, cols = new List<Col>(), spots = new List<Spot>(), far = far };   // ox: yer rastgelesi (Geo.TH) çeşide göre değişsin
            Ctx New() { Ctx.own = true; var c = new Ctx { cap = true, cols = p.cols, spots = p.spots, pt = new Geo() }; Ctx.own = false; return c; }
            try
            {
                var x = New(); mk(x, F); void Pt(Mesh m, Material mat, float d0, float d1, bool sh) { if (!m) return; Shift(m, ox); m.UploadMeshData(false); p.parts.Add(new Instancing.Part { mesh = m, mat = mat, d0 = d0, d1 = d1, shadow = sh }); }
                bool lod = x.hasLo; Pt(Join(x.pt, x.pr), CityAssets.PropI, 0, lod ? CARLO : 1e9f, true); Pt(x.pd.ToMesh(), CityAssets.PropI, 0, 125, true); Pt(x.bulb.ToMesh(), CityAssets.BulbI, 0, 1e9f, false); Pt(x.tx.ToMesh(), CityAssets.LettersI, 0, lod ? 60 : 90, false);
                if (x.T.VertexCount > 0) { bool l3 = x.T.Lod != null && x.T.Lod.VertexCount > 0; Pt(x.T.ToMesh(), CityAssets.TreeI, 0, l3 ? TREE1 : 1e9f, true); if (l3) { Pt(x.T.Lod.ToMesh(), CityAssets.TreeI, TREE1, TREE2, true); if (x.T.Lod2 != null) { string fk = key.StartsWith("agac") ? key.Substring(0, key.IndexOf('#')) + vr % 2 : key; if (!farTree.TryGetValue(fk, out var fm)) { farTree[fk] = fm = x.T.Lod2.ToMesh(); if (fm) Shift(fm, ox); } if (fm) p.parts.Add(new Instancing.Part { mesh = fm, mat = CityAssets.TreeI, d0 = TREE2, d1 = 1e9f, shadow = true }); } } }
                if (lod) { int nc = p.cols.Count, ns = p.spots.Count; var y = New(); y.lo = true; mk(y, F); p.cols.RemoveRange(nc, p.cols.Count - nc); p.spots.RemoveRange(ns, p.spots.Count - ns); Pt(Join(y.pt, y.pr), CityAssets.PropI, CARLO, 1e9f, true); }
            }
            finally { Geo.Cuts = cuts; }
            foreach (var c in p.cols) c.cx -= ox; for (int k = 0; k < p.spots.Count; k++) { var s = p.spots[k]; s.x -= ox; p.spots[k] = s; }
            last?.Invoke(p); Instancing.Register(p); return p;
        }
        static void Shift(Mesh m, float ox) { if (ox == 0) return; var v = m.vertices; for (int k = 0; k < v.Length; k++) v[k].x -= ox; m.vertices = v; m.RecalculateBounds(); }
        /// <summary>Boyanabilir (pt) ve sabit renkli yüzeyler tek mesh'te; boyanabilir köşede uv3.x = 1 (CityProp: _Tint yalnız onlara).</summary>
        static Mesh Join(Geo pt, Geo pr)
        {
            var a = pt.ToMesh(); var b = pr.ToMesh(); if (!a) return b; int na = a.vertexCount; var m = a;
            if (b) { m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.CombineMeshes(new[] { new CombineInstance { mesh = a }, new CombineInstance { mesh = b } }, true, false); }
            if (b)
            {   // metal türü (uv1) parçalardan yalnız birinde olabilir: birleştirmeye bırakılmaz, elle taşınır
                var ma = a.uv2; var mb = b.uv2; if (ma.Length + mb.Length > 0) { var mu = new Vector2[m.vertexCount]; ma.CopyTo(mu, 0); mb.CopyTo(mu, na); m.SetUVs(1, mu); }
            }
            var uv = new Vector2[m.vertexCount]; for (int k = 0; k < na; k++) uv[k].x = 1; m.SetUVs(3, uv); m.RecalculateBounds(); return m;
        }

        // ---------- ağaçlar ----------
        /// <summary>Ağaç: 10 park, 6 kaldırım ağacı biçimi; dönüş, boy ve ton her ağaçta ayrı. Çarpışmayı çağıran ekler.</summary>
        static void PutTree(Ctx x, float px, float y, float pz, float s, Color leaf, bool street = false)
        {
            float a = Geo.TH(px, pz, 4) * Mathf.PI * 2, b = .93f + .14f * Geo.TH(px, pz, 1), w = Geo.TH(px, pz, 2) - .5f, tall = .92f + .18f * Geo.TH(px, pz, 22); int vr = (int)(Geo.TH(px, pz, 21) * (street ? 6 : 10));
            var t = new Vector4(leaf.r / cLeaf.r * b * (1 + .16f * w), leaf.g / cLeaf.g * b, leaf.b / cLeaf.b * b * (1 - .2f * w), 0); var F = new Fr(px, pz, Mathf.Cos(a), -Mathf.Sin(a), Mathf.Sin(a), Mathf.Cos(a));
            if (street) Share(x, "agac kaldirim", vr, F, (c, G) => c.T.StreetTree(G.ox, 0, G.oz, 1, Hx(0x6d6353), cLeaf), y, s, t, 0, tall);
            else Share(x, "agac park", vr, F, (c, G) => c.T.Tree(G.ox, 0, G.oz, 1, cTrunk, cLeaf), y, s, t, 0, tall);
        }
    }
}
