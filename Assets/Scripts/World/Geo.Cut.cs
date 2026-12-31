using System;
using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Hazır yüzeylerden dışbükey bir hacmi eksiltme (avlu geçidi, ChunkManager.Court.cs). Unity'ye özel.</summary>
    public static class GeoCut
    {
        static readonly List<int> poly = new List<int>(), oin = new List<int>(), oout = new List<int>();
        /// <summary>t0'dan sonraki üçgenlerin, bütün düzlemlerin içinde (xyz·p + w > 0) kalan kısmını atar.</summary>
        public static void Sub(List<int> t, int t0, List<Vector3> p, Func<int, int, float, int> mid, Vector4[] pl)
        {
            var T = t.GetRange(t0, t.Count - t0); t.RemoveRange(t0, t.Count - t0); float D(int v, Vector4 q) { var a = p[v]; return a.x * q.x + a.y * q.y + a.z * q.z + q.w; }
            for (int k = 0; k < T.Count; k += 3)
            {
                int a = T[k], b = T[k + 1], c = T[k + 2]; bool off = false; foreach (var q in pl) if (D(a, q) < 1e-3f && D(b, q) < 1e-3f && D(c, q) < 1e-3f) { off = true; break; }
                if (off) { t.Add(a); t.Add(b); t.Add(c); continue; }
                poly.Clear(); poly.Add(a); poly.Add(b); poly.Add(c);
                foreach (var q in pl)
                {
                    oin.Clear(); oout.Clear(); bool ai = false, ao = false; foreach (int v in poly) { float d = D(v, q); if (d > 1e-3f) ai = true; if (d < -1e-3f) ao = true; }
                    if (!ao) continue; if (!ai) { Fan(t, poly); poly.Clear(); break; }
                    for (int m = 0; m < poly.Count; m++)
                    {
                        int u = poly[m], w = poly[(m + 1) % poly.Count]; float du = D(u, q), dw = D(w, q); if (du >= 0) oin.Add(u); if (du <= 0) oout.Add(u);
                        if (du > 0 && dw < 0 || du < 0 && dw > 0) { int n = mid(u, w, du / (du - dw)); oin.Add(n); oout.Add(n); }
                    }
                    Fan(t, oout); poly.Clear(); poly.AddRange(oin);
                }
            }
        }
        static void Fan(List<int> t, List<int> q) { for (int m = 1; m + 1 < q.Count; m++) { t.Add(q[0]); t.Add(q[m]); t.Add(q[m + 1]); } }
    }
    public partial class Geo
    {
        public int Mark => t.Count;
        public void Sub(int t0, Vector4[] pl)
        {
            bool leaf = u1.Count == p.Count && u1.Count > 0;
            GeoCut.Sub(t, t0, p, (a, b, f) => { p.Add(Vector3.Lerp(p[a], p[b], f)); n.Add(n[a]); u.Add(Vector2.Lerp(u[a], u[b], f)); c.Add(c[a]); if (leaf) u1.Add(Vector2.Lerp(u1[a], u1[b], f)); return p.Count - 1; }, pl);
        }
    }
    public sealed partial class FacGeo
    {
        public int Mark => t.Count;
        public void Sub(int t0, Vector4[] pl) => GeoCut.Sub(t, t0, p, (q, w, f) => { p.Add(Vector3.Lerp(p[q], p[w], f)); n.Add(n[q]); c.Add(c[q]); a.Add(Vector4.Lerp(a[q], a[w], f)); b.Add(b[q]); return p.Count - 1; }, pl);
    }
}
