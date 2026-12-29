using System;
using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Unity'ye özel: sokak bölgesi (Core/StreetZone.cs) için geometri kesme. Bölge dışında Zone boştur, hiçbir maliyeti yoktur.</summary>
    public partial class Geo
    {
        /// <summary>Bölge bloğunda eski üretici çalışırken dolu: eşya konmaması gereken yerlere uzaklık (CutPt okur).</summary>
        public static Func<float, float, float> Zone;

        /// <summary>drop(üçgen) olanları atar; kalanlardan sd &lt; 0 olan kısmı düşey kesikle ayırır. flat: tepesi bundan alçak üçgenlere kesik uygulanmaz.</summary>
        public void ZoneCut(Func<Vector3, Vector3, Vector3, bool> drop, Func<float, float, float> sd, float flat)
        {
            Lod?.ZoneCut(drop, sd, flat); Lod2?.ZoneCut(drop, sd, flat); if (t.Count == 0) return;
            var T = t.ToArray(); t.Clear(); bool leaf = u1.Count == p.Count;
            int Mid(int a, int b, float f)
            { p.Add(Vector3.Lerp(p[a], p[b], f)); n.Add(n[a]); u.Add(Vector2.Lerp(u[a], u[b], f)); c.Add(c[a]); if (leaf) u1.Add(Vector2.Lerp(u1[a], u1[b], f)); return p.Count - 1; }
            void Tri3(int a, int b, int d, int dep)
            {
                Vector3 A = p[a], B = p[b], C = p[d], m = (A + B + C) / 3; float r = Mathf.Sqrt(Mathf.Max(Mathf.Max(Sq(A - m), Sq(B - m)), Sq(C - m))), sm = sd(m.x, m.z);
                if (sm > r) { t.Add(a); t.Add(b); t.Add(d); return; } if (sm < -r) return;
                float ab = Sq(A - B), bc = Sq(B - C), ca = Sq(C - A), mx = Mathf.Max(ab, Mathf.Max(bc, ca));
                if (mx > .8f && dep < 14)
                {
                    if (mx == ab) { int k = Mid(a, b, .5f); Tri3(a, k, d, dep + 1); Tri3(k, b, d, dep + 1); }
                    else if (mx == bc) { int k = Mid(b, d, .5f); Tri3(a, b, k, dep + 1); Tri3(a, k, d, dep + 1); }
                    else { int k = Mid(d, a, .5f); Tri3(a, b, k, dep + 1); Tri3(k, b, d, dep + 1); }
                    return;
                }
                float fa = sd(A.x, A.z), fb = sd(B.x, B.z), fc = sd(C.x, C.z); int pos = (fa > 0 ? 1 : 0) + (fb > 0 ? 1 : 0) + (fc > 0 ? 1 : 0);
                if (pos == 3) { t.Add(a); t.Add(b); t.Add(d); return; } if (pos == 0) return;
                // tek kalan köşe başa gelsin
                bool want = pos == 1; for (int k = 0; k < 2 && fa > 0 != want; k++) { (a, b, d) = (b, d, a); (fa, fb, fc) = (fb, fc, fa); }
                int q = Mid(a, b, fa / (fa - fb)), w = Mid(a, d, fa / (fa - fc));
                if (want) { t.Add(a); t.Add(q); t.Add(w); } else { t.Add(q); t.Add(b); t.Add(d); t.Add(q); t.Add(d); t.Add(w); }
            }
            for (int k = 0; k < T.Length; k += 3)
            {
                Vector3 A = p[T[k]], B = p[T[k + 1]], C = p[T[k + 2]]; if (drop(A, B, C)) continue;
                if (Mathf.Max(A.y, Mathf.Max(B.y, C.y)) <= flat) { t.Add(T[k]); t.Add(T[k + 1]); t.Add(T[k + 2]); } else Tri3(T[k], T[k + 1], T[k + 2], 0);
            }
            // kullanılmayan köşeleri at
            var map = new int[p.Count]; for (int k = 0; k < t.Count; k++) map[t[k]] = 1; int m2 = 0;
            for (int k = 0; k < map.Length; k++) { if (map[k] == 0) continue; p[m2] = p[k]; n[m2] = n[k]; u[m2] = u[k]; c[m2] = c[k]; if (leaf) u1[m2] = u1[k]; map[k] = m2++; }
            void Cut<V>(List<V> l) { if (l.Count > m2) l.RemoveRange(m2, l.Count - m2); } Cut(p); Cut(n); Cut(u); Cut(c); if (leaf) Cut(u1); for (int k = 0; k < t.Count; k++) t[k] = map[t[k]];
        }
        /// <summary>f > 0 olan yere düz zemin (y1). f bir uzaklık alanı: büyük kareler tek bakışta içeride/dışarıda sayılır, yalnız sınır 1 m'ye bölünür ve
        /// sınır çizgisi köşe değerlerinden geçirilir; içerideki kareler dikdörtgenlere birleştirilir. skip > 0: üstü başka zeminle örtülü, çizilmez.
        /// lip: kenar yüzü yüksekliği (0: yok). (bx, bz): blok köşesi; (x0..z1): kırpma — hepsi tam metre.</summary>
        public void ZoneGround(float bx, float bz, int size, float x0, float z0, float x1, float z1, float y1, float lip, Color col, Func<float, float, float> f, Func<float, float, float> skip = null)
        {
            const int BIG = 8, MAXR = 8; var full = new bool[size * size]; var q = new Vector2[8]; var e = new bool[8];
            void Side(Vector2 p, Vector2 o, float u, float v, ref int n) { if (u > 0) { e[n] = false; q[n++] = p; } if (u > 0 != v > 0) { e[n] = u > 0; q[n++] = Vector2.Lerp(p, o, u / (u - v)); } }
            void Cell(int i, int j, int s)
            {
                float x = bx + i, z = bz + j; if (x >= x1 - .01f || z >= z1 - .01f || x + s <= x0 + .01f || z + s <= z0 + .01f) return;
                bool whole = x >= x0 - .01f && z >= z0 - .01f && x + s <= x1 + .01f && z + s <= z1 + .01f; float r = s * .78f + .1f, m = f(x + s / 2f, z + s / 2f);
                if (m < -r) return; if (whole && skip != null && skip(x + s / 2f, z + s / 2f) > r + .3f) return;
                if (whole && m > r) { for (int b = j; b < j + s; b++) for (int a = i; a < i + s; a++) full[b * size + a] = true; return; }
                if (s > 1) { int h = s / 2; Cell(i, j, h); Cell(i + h, j, h); Cell(i, j + h, h); Cell(i + h, j + h, h); return; }
                if (!whole) return;
                // köşeler tepe yüzünün sırasıyla; işaret değişen kenarda ara nokta
                Vector2 A = new Vector2(x, z + 1), B = new Vector2(x + 1, z + 1), C = new Vector2(x + 1, z), D = new Vector2(x, z); float fa = f(A.x, A.y), fb = f(B.x, B.y), fc = f(C.x, C.y), fd = f(D.x, D.y);
                if (fa > 0 && fb > 0 && fc > 0 && fd > 0) { full[j * size + i] = true; return; }
                int n = 0; Side(A, B, fa, fb, ref n); Side(B, C, fb, fc, ref n); Side(C, D, fc, fd, ref n); Side(D, A, fd, fa, ref n); if (n < 3) return;
                int k = p.Count; for (int g = 0; g < n; g++) { p.Add(V(q[g].x, y1, q[g].y)); this.n.Add(Vector3.up); u.Add(Vector2.zero); c.Add(col); }
                for (int g = 1; g + 1 < n; g++) { t.Add(k); t.Add(k + g); t.Add(k + g + 1); }
                if (lip > 0) for (int g = 0; g < n; g++) if (e[g])
                { Vector2 p0 = q[g], p1 = q[(g + 1) % n], w = p1 - p0; if (w.sqrMagnitude < 1e-6f) continue; w.Normalize(); Quad(V(p0.x, y1, p0.y), V(p0.x, y1 - lip, p0.y), V(p1.x, y1 - lip, p1.y), V(p1.x, y1, p1.y), new Vector3(-w.y, 0, w.x), 0, 0, col); }
            }
            for (int j = 0; j < size; j += BIG) for (int i = 0; i < size; i += BIG) Cell(i, j, BIG);
            for (int j = 0; j < size; j++) for (int i = 0; i < size; i++)
                {
                    if (!full[j * size + i]) continue; int w = 1, h = 1; while (w < MAXR && i + w < size && full[j * size + i + w]) w++;
                    for (; h < MAXR && j + h < size; h++) { bool ok = true; for (int a = 0; a < w && ok; a++) ok = full[(j + h) * size + i + a]; if (!ok) break; }
                    for (int b = 0; b < h; b++) for (int a = 0; a < w; a++) full[(j + b) * size + i + a] = false; float xa = bx + i, za = bz + j;
                    Quad(V(xa, y1, za + h), V(xa + w, y1, za + h), V(xa + w, y1, za), V(xa, y1, za), Vector3.up, 0, 0, col);
                }
        }
        static float Sq(Vector3 v) => v.x * v.x + v.z * v.z;
    }
}
