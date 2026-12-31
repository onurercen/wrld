using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Bina cephesi mesh'i (Unity'ye özel; CityFacade / CityRail gölgelendiricileri). Geo'dan farkı köşe başına iki Vector4 taşıması:
    /// duvarda uv0 = (yatay metre, yükseklik, bina tohumu, –), uv1.x = 0; pencerede uv0 = (0..1, 0..1, pencere tohumu, doğrama tipi),
    /// uv1 = (1, genişlik, yükseklik, –); giydirme cephede uv0 = (metre, metre, tohum, –), uv1 = (2, aks, kat, parapet oranı).
    /// Köşe rengi = duvar/doğrama rengi, alfa = malzeme (aşağıdaki sabitler). Koordinatlar şehir düzeninde; ToObject z'yi çevirir.
    /// </summary>
    public sealed partial class FacGeo
    {
        public const float BRICK = 1, RENDER = .85f, STONE = .7f, CONC = .55f, METAL = .4f, RUST = .25f;   // RUST: derin derzli taş görünümlü sıva (zemin kat)
        readonly List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector4> a = new List<Vector4>(), b = new List<Vector4>();
        readonly List<Color32> c = new List<Color32>(); readonly List<int> t = new List<int>();
        public int Count => p.Count; internal List<Vector3> TestP => p; internal List<int> TestT => t;
        public FacGeo Clear() { p.Clear(); n.Clear(); a.Clear(); b.Clear(); c.Clear(); t.Clear(); return this; }

        /// <summary>Dörtgen; köşe sırası ne olursa olsun yüzü nn yönüne bakar.</summary>
        public void Q(Vector3 A, Vector3 B, Vector3 C, Vector3 D, Vector3 nn, Color32 col, Vector4 ua, Vector4 ub, Vector4 uc, Vector4 ud, Vector4 k)
        {
            int s = p.Count; p.Add(A); p.Add(B); p.Add(C); p.Add(D); a.Add(ua); a.Add(ub); a.Add(uc); a.Add(ud);
            for (int q = 0; q < 4; q++) { n.Add(nn); c.Add(col); b.Add(k); }
            // Unity'ye z çevrilerek gider: şehirde saat yönü tersi olan yüz Unity'de saat yönü olur
            if (Vector3.Dot(Vector3.Cross(B - A, C - A), nn) > 0) { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
            else { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
        }
        /// <summary>Duvar malzemeli dörtgen: UV a köşesinden metre cinsinden (u: ab boyunca, y: gerçek yükseklik + eğimde ad boyu).</summary>
        public void Wall(Vector3 A, Vector3 B, Vector3 C, Vector3 D, Color32 col, float seed, float u0 = 0)
        {
            var nn = Vector3.Cross(B - A, C - A); if (nn.sqrMagnitude < 1e-10f) nn = Vector3.Cross(C - A, D - A); nn.Normalize();
            var e = (B - A).normalized; float L(Vector3 q) => u0 + Vector3.Dot(q - A, e); bool flat = Mathf.Abs(nn.y) > .7f;
            float H(Vector3 q) { if (!flat) return q.y; var d = q - A; return A.y + (d - e * Vector3.Dot(d, e)).magnitude; }
            Q(A, B, C, D, nn, col, new Vector4(L(A), H(A), seed), new Vector4(L(B), H(B), seed), new Vector4(L(C), H(C), seed), new Vector4(L(D), H(D), seed), default);
        }
        public void Tri(Vector3 A, Vector3 B, Vector3 C, Vector3 nn, Color32 col, float seed)
        {
            int s = p.Count; var e = Vector3.Cross(Vector3.up, nn).normalized;
            foreach (var q in new[] { A, B, C }) { p.Add(q); n.Add(nn); c.Add(col); b.Add(default); a.Add(new Vector4(Vector3.Dot(q - A, e), q.y, seed)); }
            t.Add(s); if (Vector3.Dot(Vector3.Cross(B - A, C - A), nn) > 0) { t.Add(s + 2); t.Add(s + 1); } else { t.Add(s + 1); t.Add(s + 2); }
        }

        static readonly List<Vector3> sp = new List<Vector3>(), sn = new List<Vector3>();
        public GameObject ToObject(string name, Transform parent, Material mat, bool shadow = true)
        {
            if (p.Count == 0) return null;
            sp.Clear(); sn.Clear();
            for (int k = 0; k < p.Count; k++) { var v = p[k]; sp.Add(new Vector3(v.x, v.y, -v.z)); var q = n[k]; sn.Add(new Vector3(q.x, q.y, -q.z)); }
            var m = new Mesh { indexFormat = p.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(sp); m.SetNormals(sn); m.SetColors(c); m.SetUVs(0, a); m.SetUVs(1, b); m.SetTriangles(t, 0, false); m.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.receiveShadows = true;
            mr.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
