using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Kaldırımda yürüyen yayalar (JS: peds, PEDSEG, spawnPed, pedPos, updatePeds).
    /// İki tür: blok çevresini kaldırımdan dolaşanlar ve yaya meydanlarında (PEDH/PEDV) gidip gelenler.
    /// Oyuncunun arabası yaklaşınca kenara çekilir, çarparsa yere düşer.
    /// </summary>
    [DefaultExecutionOrder(11)]
    public class Peds : MonoBehaviour
    {
        public const int MaxPeds = 92;
        const float PE = RW + 1.5f, PL = B - 2 * PE;

        class Ped
        {
            public Person p; public float[] seg; public int i, j;
            public float lat, t, dir, sp, off, down, ph, x, z, face;
        }

        readonly List<Ped> peds = new List<Ped>();
        static readonly List<float[]> PEDSEG = new List<float[]>();
        PlayerController pl;
        Transform root;
        float manage;

        public int Count => peds.Count;
        /// <summary>k. yayanın konumu ve yere düşmüş mü (test için).</summary>
        public Vector3 Info(int k) => new Vector3(peds[k].x, peds[k].z, peds[k].down);

        void Awake() { root = new GameObject("Yayalar").transform; root.SetParent(transform, false); }

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            if (PEDSEG.Count == 0)
            {
                foreach (var (i, j) in Net.PEDH) PEDSEG.Add(new[] { i * B + RW, j * B, (i + 1) * B - RW, j * B });
                foreach (var (i, j) in Net.PEDV) PEDSEG.Add(new[] { i * B, j * B + RW, i * B, (j + 1) * B - RW });
            }
            for (int k = 0; k < MaxPeds; k++) Spawn();
        }

        static T Pick<T>(IList<T> a) => a[Mathf.Min(a.Count - 1, (int)(Random.value * a.Count))];
        static bool PedH(int i, int j) => Net.PEDH.Contains((i, j)) && Net.HRem(i, j);
        static bool PedV(int i, int j) => Net.PEDV.Contains((i, j)) && Net.VRem(i, j);

        Person MakePerson() => Person.Make(root, Pick(ChunkManager.SHIRT), Pick(ChunkManager.PANTS), Pick(ChunkManager.SKIN), Pick(ChunkManager.HAIR), true);

        /// <summary>JS: spawnPed.</summary>
        void Spawn()
        {
            var near = new List<float[]>();
            foreach (var q in PEDSEG) if (Hypot((q[0] + q[2]) / 2 - pl.x, (q[1] + q[3]) / 2 - pl.z) < 170) near.Add(q);
            if (near.Count > 0 && Random.value < .45f)
            {
                var q = Pick(near); bool hz = q[1] == q[3];
                if (hz ? PedH(Mathf.FloorToInt((q[0] + 1) / B), JsRound(q[1] / B)) : PedV(JsRound(q[0] / B), Mathf.FloorToInt((q[1] + 1) / B)))
                {
                    var P = new Ped { p = MakePerson(), seg = q, lat = (Random.value - .5f) * 9, t = Random.value * 100, dir = Random.value < .5f ? 1 : -1, sp = .8f + Random.value * .7f, ph = Random.value * 6 };
                    var v = Pos(P); P.x = v.x; P.z = v.y; peds.Add(P); P.p.Place(P.x, .25f, P.z, 0); return;
                }
            }
            int bi = Mathf.FloorToInt(pl.x / B) + (int)(Random.value * 7) - 3, bj = Mathf.FloorToInt(pl.z / B) + (int)(Random.value * 7) - 3;
            if (!InMap(bi, bj) || WB(bi, bj) || ShoreB(bi, bj) || Net.RbBlk(bi, bj) != null || Net.CAMB.Contains((bi, bj))) return;
            var Q = new Ped { p = MakePerson(), i = bi, j = bj, t = Random.value * PL * 4, dir = Random.value < .5f ? 1 : -1, sp = 1.1f + Random.value * .8f, ph = Random.value * 6 };
            var w = Pos(Q); Q.x = w.x; Q.z = w.y; peds.Add(Q); Q.p.Place(Q.x, .25f, Q.z, 0);
        }

        /// <summary>(x, z, normal x, normal z) — normal: kenara çekilme yönü. JS: pedPos.</summary>
        static Vector4 Pos(Ped p)
        {
            if (p.seg != null)
            {
                float a = p.seg[0], b = p.seg[1], c = p.seg[2], d = p.seg[3], L = Hypot(c - a, d - b), t = Mod(p.t, 2 * L), f = t < L ? t : 2 * L - t, ux = (c - a) / L, uz = (d - b) / L;
                return new Vector4(a + ux * f - uz * p.lat, b + uz * f + ux * p.lat, -uz, ux);
            }
            float tt = Mod(p.t, PL * 4); int k = Mathf.FloorToInt(tt / PL); float ff = tt - k * PL, x0 = p.i * B + PE, z0 = p.j * B + PE, x1 = x0 + PL, z1 = z0 + PL;
            return k == 0 ? new Vector4(x0 + ff, z0, 0, 1) : k == 1 ? new Vector4(x1, z0 + ff, -1, 0) : k == 2 ? new Vector4(x1 - ff, z1, 0, -1) : new Vector4(x0, z1 - ff, 1, 0);
        }

        void Update()
        {
            using var _perf = Perf.Peds.Auto();
            float dt = Mathf.Min(.05f, Time.deltaTime);
            var c = pl.pcar;
            for (int n = peds.Count - 1; n >= 0; n--)
            {
                var P = peds[n]; var tr = P.p.g.transform;
                if (Hypot(P.x - pl.x, P.z - pl.z) > 210) { Destroy(P.p.g); peds.RemoveAt(n); continue; }
                if (P.down > 0)
                {
                    // yere düşmüş: JS rotation.x = -1.45·k (Three'de x, yönelmeden sonra dünya x ekseninde)
                    P.down -= dt; float k = Mathf.Min(1, P.down * 2);
                    tr.SetPositionAndRotation(Ct.W(P.x, .25f + .3f * k, P.z), Quaternion.Euler(1.45f * k * Mathf.Rad2Deg, 0, 0) * Ct.Yaw(P.face));
                    continue;
                }
                P.t += P.dir * P.sp * dt;
                var v = Pos(P);
                bool close = c != null && Hypot(c.x - P.x, c.z - P.z) < 9 && Mathf.Abs(c.v) > 2;
                P.off += Clamp((close ? 1.4f : 0) - P.off, -dt * 3, dt * 5);
                float ox = P.x, oz = P.z; P.x = v.x + v.z * P.off; P.z = v.y + v.w * P.off;
                Avoid(P, v.z, v.w);
                if (c != null && Hypot(c.x - P.x, c.z - P.z) < 1.9f && Mathf.Abs(c.v) > 3) { P.down = 3; c.v *= .75f; continue; }
                P.ph += dt * P.sp * 4; P.p.Animate(P.ph, .6f);
                if (Hypot(P.x - ox, P.z - oz) > 1e-3f) P.face = Mathf.Atan2(P.x - ox, P.z - oz);
                P.p.Place(P.x, .25f, P.z, P.face);
            }
            if ((manage += dt) > .5f) { manage = 0; if (peds.Count < MaxPeds) Spawn(); }
        }

        /// <summary>Overground merdivenleri, viyadük ayakları ve kaldırımdaki metro merdivenlerinin çevresinden dolaş.</summary>
        static void Avoid(Ped p, float nx, float nz)
        {
            foreach (var A in Metro.OVA)
            {
                if (Mathf.Abs(A.kx - p.x) > 12 || Mathf.Abs(A.kz - p.z) > 12) continue;
                var D = Metro.STN[A.st].dir; float dx = p.x - A.kx, dz = p.z - A.kz, u = dx * D.x + dz * D.z, w = dx * A.sv.x + dz * A.sv.z;
                float f = CityMath.Clamp((A.oh + 2.4f - Mathf.Abs(u + .1f)) / 1.2f, 0, 1);
                if (f > 0 && w > -2.1f) { float k = (-2.1f - w) * f; p.x += A.sv.x * k; p.z += A.sv.z * k; }
            }
            int cx = Mathf.FloorToInt(p.x / 16), cz = Mathf.FloorToInt(p.z / 16);
            for (int a = cx - 1; a <= cx + 1; a++) for (int b = cz - 1; b <= cz + 1; b++)
                    if (Metro.PIERS.TryGetValue((a, b), out var L))
                        foreach (var q in L)
                        {
                            float dx = p.x - q.x, dz = p.z - q.y, d = CityMath.Hypot(dx, dz), R = q.z + .45f;
                            if (d < R) { float ux = d > 1e-3f ? dx / d : nx, uz = d > 1e-3f ? dz / d : nz; p.x = q.x + ux * R; p.z = q.y + uz * R; }
                        }
            foreach (var A in Metro.SIDEW)
            {
                if (Mathf.Abs(A.kx - p.x) > 6 || Mathf.Abs(A.kz - p.z) > 6) continue;
                var D = Metro.STN[A.st].dir; float dx = p.x - A.kx, dz = p.z - A.kz, u = dx * D.x + dz * D.z, w = dx * A.sv.x + dz * A.sv.z;
                float f = CityMath.Clamp((3.6f - Mathf.Abs(u)) / 1.2f, 0, 1);
                if (f > 0 && w > -2.1f) { float k = (-2.1f - w) * f; p.x += A.sv.x * k; p.z += A.sv.z * k; }
            }
        }
    }
}
