using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Hangi düzlem görünüyor: su (ıslak noktalar), gölet (zemin mesh'i taraması), ayak altındaki zemin. Çizim yapmaz, yalnız ana kameraya bakar.
    /// </summary>
    public sealed partial class PlanarReflection
    {
        // ---------------------------------------------------------------- görünürlük
        const float STEP = 16; static readonly Dictionary<(int, int), Vector2[]> wets = new Dictionary<(int, int), Vector2[]>(); static readonly List<Vector2> tmp = new List<Vector2>(); readonly Plane[] fr = new Plane[6];
        /// <summary>Bloktaki ıslak noktalar (16 m ara). Su verisi sabittir, bir kez hesaplanır.</summary>
        static Vector2[] Wets(int i, int j)
        {
            if (wets.TryGetValue((i, j), out var w)) return w; tmp.Clear();
            for (float a = STEP / 2; a < B; a += STEP) for (float b = STEP / 2; b < B; b += STEP) if (WetD(i * B + a, j * B + b) < 4) tmp.Add(new Vector2(i * B + a, j * B + b));
            return wets[(i, j)] = tmp.ToArray();
        }
        Vector3 hit; bool Seen()
        {
            var o = cam.transform.position; int ci = Mathf.FloorToInt(o.x / B), cj = Mathf.FloorToInt(-o.z / B); GeometryUtility.CalculateFrustumPlanes(cam, fr);
            if (hit.y < 0 && (hit - o).sqrMagnitude < 4 * B * 4 * B && Inside(hit, STEP) && !Atmosphere.Blocked(o, hit)) return true;   // son görülen nokta genellikle hâlâ görünür
            for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++) foreach (var w in Wets(ci + a, cj + b))
                    {
                        var p = new Vector3(w.x, WY, -w.y); if (Inside(p, STEP) && !Atmosphere.Blocked(o, p)) { hit = p; return true; }
                    }
            hit = Vector3.zero; return false;
        }
        bool Inside(Vector3 p, float r) { for (int f = 0; f < 4; f++) if (fr[f].GetDistanceToPoint(p) < -r) return false; return true; }
        /// <summary>Ekranın alt kenarı ufkun altına bakıyor mu (yukarı bakarken zemin yoktur).</summary>
        bool Down() => Mathf.Asin(Mathf.Clamp(cam.transform.forward.y, -1, 1)) * Mathf.Rad2Deg < cam.fieldOfView * .5f;

        // ---------- göletler: zemin mesh'lerindeki su mavisi yatay yüzeyler (CityGround'daki kural ile aynı) ----------
        struct Pool { public Vector3 c; public float r, y; }
        static readonly Dictionary<(int, int), Pool> pools = new Dictionary<(int, int), Pool>(); static readonly List<Vector3> mv = new List<Vector3>(); static readonly List<Color32> mc = new List<Color32>();
        public static bool Blue(Color32 c) => c.b > c.g * 1.08f && c.b > c.r * 1.3f && c.g > c.r * 1.1f && c.b > 90;
        static Pool Scan(ChunkManager.Chunk ch)
        {
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, y = -1; void Add(Vector3 v) { if (v.y < .02f || v.y > .9f) return; if (v.x < x0) x0 = v.x; if (v.x > x1) x1 = v.x; if (v.z < z0) z0 = v.z; if (v.z > z1) z1 = v.z; if (v.y > y) y = v.y; }
            var t = ch.go.transform.Find("zemin+cati"); if (t) { var m = t.GetComponent<MeshFilter>().sharedMesh; m.GetColors(mc); m.GetVertices(mv); for (int k = 0; k < mc.Count; k++) if (Blue(mc[k])) Add(mv[k]); }
            var low = Landmarks.Low(ch.i, ch.j); if (low != null) foreach (var q in low) if (Blue(q.col)) { Add(q.a); Add(q.b); Add(q.c); }
            float r = Mathf.Max(x1 - x0, z1 - z0) / 2; return y < 0 || r < 1 ? new Pool { y = -1 } : new Pool { c = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2), r = r, y = y };
        }
        /// <summary>Görünen en yakın gölet (90 m içinde). Yeni bloklar kare başına bir tane taranır.</summary>
        bool Pond(out float y)
        {
            y = 0; var o = cam.transform.position; if (o.y > 60) return false; bool did = false; float bd = 90; GeometryUtility.CalculateFrustumPlanes(cam, fr);
            foreach (var ch in ChunkManager.I.Chunks)
            {
                if (Mathf.Abs((ch.i + .5f) * B - o.x) > 130 || Mathf.Abs(-(ch.j + .5f) * B - o.z) > 130) continue;
                if (!pools.TryGetValue((ch.i, ch.j), out var p)) { if (did) continue; pools[(ch.i, ch.j)] = p = Scan(ch); did = true; }
                if (p.y < 0) continue; float d = Mathf.Max(0, Vector3.Distance(o, p.c) - p.r); if (d < bd && Inside(p.c, p.r) && (d < 15 || !Atmosphere.Blocked(o, p.c + Vector3.up))) { bd = d; y = p.y; }
            }
            return bd < 90;
        }
    }
}
