using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Sürat teknesinin hareketi (Unity'ye özel). Nesne kurmaz: oyuncu ve rakipler aynı hesabı kullanır. Yön şehir koordinatında, ileri = (sin h, cos h).
    /// Suda kayar: hız vektörü burnu gecikmeyle izler.
    /// </summary>
    public class BoatSim
    {
        public float x, z, h, vx, vz, yr;
        /// <summary>Nehir boyunca yol ve orta çizgiden uzaklık (Thames.Project).</summary>
        public float s, lat; public int seg = -1;
        /// <summary>Bu adımda çarpılan şeyin yüzeyine dik hız (m/sn), yoksa 0.</summary>
        public float hit;
        public float Fwd => vx * Mathf.Sin(h) + vz * Mathf.Cos(h);
        public float Speed => Hypot(vx, vz);
        const float R = 1.15f, ARM = 1.95f, ACC = 9.5f;

        public void Put(float px, float pz, float ph) { x = px; z = pz; h = ph; vx = vz = yr = 0; seg = -1; s = Thames.Project(x, z, ref seg, out lat, out _); }

        /// <summary>thr, steer −1…1 (steer &gt; 0: sağ tuşu); power: motor gücü çarpanı (nitro 1,55 → ~125 km/h, normal ~97 km/h).</summary>
        public void Step(float dt, float thr, float steer, float power)
        {
            float sn = Mathf.Sin(h), cs = Mathf.Cos(h), f = vx * sn + vz * cs, l = vx * cs - vz * sn, av = Mathf.Abs(f);
            f += (thr > 0 ? thr * ACC * power : thr * (f > .5f ? 9 : 4)) * dt;
            f -= (f * av * .0086f + f * .12f + f * Mathf.Abs(yr) * .13f) * dt;
            l *= Mathf.Exp(-dt * 2.2f);
            float want = -steer * 1.25f * Mathf.Min(1, av / 7) * Mathf.Sign(f) * (1 - .25f * Mathf.Min(1, av / 30));
            yr += (want - yr) * (1 - Mathf.Exp(-dt * 5)); h += yr * dt;
            vx = sn * f + cs * l; vz = cs * f - sn * l; x += vx * dt; z += vz * dt;
            hit = 0; Collide(); s = Thames.Project(x, z, ref seg, out lat, out _);
        }

        void Collide()
        {
            foreach (int e in Ends)
            {
                float sn = Mathf.Sin(h), cs = Mathf.Cos(h), px = x + sn * ARM * e, pz = z + cs * ARM * e, ox = px, oz = pz; int g = seg;
                Thames.Project(px, pz, ref g, out float la, out var c); float over = Mathf.Abs(la) - (Thames.BANK - R);
                if (over > 0) { float d = Mathf.Max(.01f, Mathf.Abs(la)); px += (c.x - px) / d * over; pz += (c.y - pz) / d * over; }
                foreach (var q in Thames.Cols) q.PushOut(ref px, ref pz, R);
                float mx = px - ox, mz = pz - oz; if (mx * mx + mz * mz < 1e-8f) continue;
                x += mx; z += mz; h += Clamp((mx * cs - mz * sn) * e / ARM * .5f, -.12f, .12f);   // burun duvardan sıyrılıp döner
                Bounce(mx, mz, 1.3f);
            }
        }
        static readonly int[] Ends = { 1, -1 };
        /// <summary>(mx, mz) yönünde itildi: içeri giden hızı al, biraz geri sektir.</summary>
        void Bounce(float mx, float mz, float k)
        {
            float m = Hypot(mx, mz), nx = mx / m, nz = mz / m, vn = vx * nx + vz * nz; if (vn >= 0) return;
            vx -= nx * vn * k; vz -= nz * vn * k; hit = Mathf.Max(hit, -vn);
        }
        /// <summary>İki tekne birbirine değiyorsa ayırır, dik hızlarını paylaştırır.</summary>
        public static void Touch(BoatSim a, BoatSim b)
        {
            foreach (int p in Ends) foreach (int q in Ends)
                {
                    float dx = a.x + Mathf.Sin(a.h) * ARM * p - b.x - Mathf.Sin(b.h) * ARM * q, dz = a.z + Mathf.Cos(a.h) * ARM * p - b.z - Mathf.Cos(b.h) * ARM * q, d = Hypot(dx, dz);
                    if (d >= 2 * R || d < 1e-4f) continue;
                    dx /= d; dz /= d; float o = (2 * R - d) / 2; a.x += dx * o; a.z += dz * o; b.x -= dx * o; b.z -= dz * o;
                    float vn = (a.vx - b.vx) * dx + (a.vz - b.vz) * dz; if (vn >= 0) continue;
                    float j = vn * .6f; a.vx -= dx * j; a.vz -= dz * j; b.vx += dx * j; b.vz += dz * j; a.hit = Mathf.Max(a.hit, -vn * .6f); b.hit = Mathf.Max(b.hit, -vn * .6f);
                }
        }
    }

    /// <summary>Yarış parkuru: şamandıra kapıları, bitiş ve rakiplerin izlediği çizgiler. Nesne kurmaz.</summary>
    public static class Course
    {
        public struct Gate { public float s, lat, hw; public Vector2 p, d; }
        public static Gate[] Gates { get { Init(); return gates; } }
        static Gate[] gates;
        public static float StartS, FinishS;
        /// <summary>Başlangıçtaki dört sıranın orta çizgiden uzaklığı; oyuncu GRIDME'de.</summary>
        public static readonly float[] GRID = { -10.5f, -3.5f, 3.5f, 10.5f }; public const int GRIDME = 2;
        /// <summary>Rakiplerin köprü köprü seçtiği açıklık (açıklığın ortası; köprü boyunca koordinat).</summary>
        static readonly float[][] GAP = {
            new[] { 420.5f, 511.25f, 548.25f, 563, 762.25f, 950.25f }, new[] { 441.25f, 537.25f, 522.25f, 571, 788.25f, 924.25f }, new[] { 467.25f, 537.25f, 548.25f, 579, 762.25f, 950.25f } };
        /// <summary>Kapılar: (köprü arası sırası, aradaki oranı, orta çizgiden uzaklığı).</summary>
        static readonly (int leg, float t, float lat)[] G = {
            (0, .5f, 8), (1, .5f, -8), (2, .5f, 9), (3, .28f, -9), (3, .55f, 10), (3, .8f, -4), (4, .25f, 9), (4, .5f, -9), (4, .75f, 6) };

        public static void Init()
        {
            if (gates != null) return;
            StartS = Thames.SAt(-236, 482); FinishS = Thames.SAt(985, 942);
            var bs = new float[Thames.OPEN.Length]; for (int k = 0; k < bs.Length; k++) { var b = Thames.OPEN[k]; var m = b.P(0, (b.a + b.b) / 2); bs[k] = Thames.SAt(m.x, m.y); }
            var L = new List<Gate>();
            foreach (var (leg, t, lat) in G) L.Add(Mk(Mathf.Lerp(bs[leg], bs[leg + 1], t), lat, 11));
            L.Add(Mk(FinishS, 0, 17)); gates = L.ToArray();
        }
        static Gate Mk(float s, float lat, float hw) => new Gate { s = s, lat = lat, hw = hw, p = Thames.At(s, lat), d = Thames.Dir(s) };

        /// <summary>k. rakibin çizgisi: başlangıç yeri → köprü açıklıkları ve kapılar → bitişin 60 m ötesi. ~3 m aralıklı noktalar.</summary>
        public static List<Vector2> Line(int k, float grid)
        {
            Init(); var P = new List<(float s, Vector2 p)>(); float off = (k - 1) * 3.2f;
            P.Add((StartS, Thames.At(StartS, grid)));
            for (int n = 0; n < Thames.OPEN.Length; n++) foreach (int sd in new[] { -1, 1 }) { var q = Thames.OPEN[n].P(sd * 13, GAP[k][n]); P.Add((Thames.SAt(q.x, q.y), q)); }
            for (int n = 0; n < gates.Length - 1; n++) { var g = gates[n]; P.Add((g.s, Thames.At(g.s, g.lat + off))); }
            P.Add((FinishS + 95, Thames.At(FinishS + 95, off))); P.Sort((a, b) => a.s.CompareTo(b.s));
            var o = new List<Vector2>();
            for (int n = 0; n + 1 < P.Count; n++)
            {   // Hermite: teğet komşu noktalardan (uzunluğa göre), köprüde neredeyse düz
                Vector2 T(int i) => (P[Mathf.Min(P.Count - 1, i + 1)].p - P[Mathf.Max(0, i - 1)].p).normalized;
                Vector2 a = P[n].p, b = P[n + 1].p; float l = (b - a).magnitude; int m = Mathf.Max(1, Mathf.CeilToInt(l / 3)); Vector2 ta = T(n) * l, tb = T(n + 1) * l;
                for (int i = 0; i < m; i++) { float t = (float)i / m, t2 = t * t, t3 = t2 * t; o.Add(a * (2 * t3 - 3 * t2 + 1) + ta * (t3 - 2 * t2 + t) + b * (3 * t2 - 2 * t3) + tb * (t3 - t2)); }
            }
            o.Add(P[P.Count - 1].p); return o;
        }
    }

    /// <summary>Rakip kaptan: çizgisini ileriye bakarak izler, keskin dönüşten önce gazı keser, oyuncuyla arası açılınca hafifçe hızlanır/yavaşlar.</summary>
    public class BoatPilot
    {
        public readonly BoatSim b; readonly List<Vector2> line; readonly float skill; int at; float stuck;
        public BoatPilot(BoatSim b, List<Vector2> line, float skill) { this.b = b; this.line = line; this.skill = skill; }
        Vector2 Ahead(float m) => line[Mathf.Min(line.Count - 1, at + Mathf.RoundToInt(m / 3))];
        public void Step(float dt, float playerS)
        {
            var p = new Vector2(b.x, b.z); float bd = float.MaxValue; int best = at;
            for (int k = Mathf.Max(0, at - 4); k <= Mathf.Min(line.Count - 1, at + 14); k++) { float d = (line[k] - p).sqrMagnitude; if (d < bd) { bd = d; best = k; } }
            at = best; float v = b.Speed; bool end = at >= line.Count - 8;
            var q = Ahead(7 + v * .55f) - p; float e = Mathf.Atan2(q.x, q.y) - b.h; e = Mathf.Atan2(Mathf.Sin(e), Mathf.Cos(e));
            Vector2 d0 = Ahead(12) - Ahead(0), d1 = Ahead(48) - Ahead(36); float turn = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(d0.x, d0.y) * Mathf.Rad2Deg, Mathf.Atan2(d1.x, d1.y) * Mathf.Rad2Deg));
            float cap = Mathf.Lerp(40, 17, Mathf.Clamp01((turn - 22) / 60)), power = skill * (1 + Clamp((playerS - b.s) / 900, -.1f, .14f));
            if (end) { b.Step(dt, v > 3 ? -.35f : 0, 0, 1); return; }
            b.Step(dt, v > cap ? -.2f : 1, Clamp(-e * 2.6f, -1, 1), power);
            stuck = v < 2.5f ? stuck + dt : 0;
            if (stuck > 3) { stuck = 0; var f = Ahead(6) - line[at]; b.Put(line[at].x, line[at].y, Mathf.Atan2(f.x, f.y)); }
        }
    }
}
