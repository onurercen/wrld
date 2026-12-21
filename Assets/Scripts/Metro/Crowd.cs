using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Peronda bekleyen, trene binen, trenden inen ve perona gelen yolcular (JS: crowdFor, crowdAdd, updateCrowd).
    /// Yalnızca oyuncunun bulunduğu (ya da treninin durduğu) istasyon için tutulur.
    /// </summary>
    public class Crowd
    {
        class Q { public Person p; public int sd; public float al, la, tal, tla, ph, sp, t, wall; public string mode; }
        int si = -1; GameObject g; readonly List<Q> ppl = new List<Q>(); readonly HashSet<string> seen = new HashSet<string>();
        static float Rnd => Random.value;

        public void Clear() { if (g) Object.Destroy(g); g = null; ppl.Clear(); seen.Clear(); si = -1; }

        Q Add(int sd, float al, float la, string mode, float? tal = null)
        {
            var st = Metro.STN[si];
            var p = Person.Make(g.transform, ChunkManager.Pick(ChunkManager.SHIRT), ChunkManager.Pick(ChunkManager.PANTS), ChunkManager.Pick(ChunkManager.SKIN), ChunkManager.Pick(ChunkManager.HAIR), true);
            int layer = Metro.LINES[st.line].over ? Metro.BOTH : Metro.UL;
            foreach (var o in p.g.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = layer;
            foreach (var r in p.g.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var q = new Q { p = p, sd = sd, al = al, la = la, mode = mode, tal = tal ?? al, ph = Rnd * 6, sp = .9f + Rnd * .5f };
            ppl.Add(q); return q;
        }

        void For(int s)
        {
            if (si == s && g) return;
            Clear(); si = s; var st = Metro.STN[s]; g = new GameObject("Peron kalabaligi " + st.name);
            foreach (int sd in new[] { -1, 1 }) { int n = 4 + (int)(Rnd * 5); for (int k = 0; k < n; k++) Add(sd, (Rnd - .5f) * 40, sd * (st.pc - .5f + Rnd * 1.8f), "wait"); }
        }

        public void Update(float dt, string ms, int a, Metro.Train ride)
        {
            int s = -1;
            if (ms == "platform") s = Metro.ACC[a].st; else if (ms == "ride" && ride.dwell) s = ride.st;
            if (s < 0) { if (ms != "ride") Clear(); return; }
            For(s);
            var st = Metro.STN[s]; var L = Metro.LINES[st.line]; var D = st.dir; var N = st.inw;
            var trains = Metro.I.trains;
            for (int ti = 0; ti < trains.Count; ti++)
            {
                var t = trains[ti]; if (!t.dwell || t.st != s || t.door < .7f) continue;
                int sd = L.off != 0 ? (int)Mathf.Sign(t.lat) : 1; string key = t.li + ":" + ti + ":" + JsRound(t.s);
                if (!seen.Add(key)) continue;
                foreach (var q in ppl) if (q.mode == "wait" && (L.off == 0 || q.sd == sd) && Rnd < .75f) { q.mode = "board"; q.t = 0; }
                foreach (int sg in L.off != 0 ? new[] { sd } : new[] { -1, 1 })
                {
                    int n = 1 + (int)(Rnd * 4);
                    for (int k = 0; k < n; k++) { float ca = ((int)(Rnd * 3) - 1) * 12.8f + (Rnd < .5f ? -3 : 3); var q = Add(sg, ca, sg * (st.pc - 1.4f), "leave", 7); q.wall = sg * (st.pc + 1.2f); }
                }
            }
            int cm = 0, cp = 0; foreach (var q in ppl) if (q.mode == "wait" || q.mode == "arrive") { if (q.sd < 0) cm++; else cp++; }
            foreach (int sd in new[] { -1, 1 })
                if ((sd < 0 ? cm : cp) < 3 && Rnd < dt * .35f) { var q = Add(sd, 7, sd * (st.pc + 1.3f), "arrive", (Rnd - .5f) * 40); q.tla = sd * (st.pc - .5f + Rnd * 1.8f); }
            for (int n = ppl.Count - 1; n >= 0; n--)
            {
                var q = ppl[n]; float mx = 0, mz = 0; q.t += dt;
                if (q.mode == "board")
                {
                    float tg = q.sd * (st.pc - 1.9f); mz = Mathf.Sign(tg - q.la) * 1.3f * dt; q.la += mz;
                    if (Mathf.Abs(q.la - tg) < .1f || q.t > 6) { Object.Destroy(q.p.g); ppl.RemoveAt(n); continue; }
                }
                else if (q.mode == "leave")
                {
                    float tgl = q.wall;
                    if (Mathf.Abs(q.la - tgl) > .1f) { mz = Mathf.Sign(tgl - q.la) * Mathf.Min(Mathf.Abs(tgl - q.la), q.sp * dt); q.la += mz; }
                    else { mx = Mathf.Sign(q.tal - q.al) * Mathf.Min(Mathf.Abs(q.tal - q.al), q.sp * dt); q.al += mx; }
                    if ((Mathf.Abs(q.al - q.tal) < .2f && Mathf.Abs(q.la - tgl) < .2f) || q.t > 40) { Object.Destroy(q.p.g); ppl.RemoveAt(n); continue; }
                }
                else if (q.mode == "arrive")
                {
                    if (Mathf.Abs(q.al - q.tal) > .15f) { mx = Mathf.Sign(q.tal - q.al) * Mathf.Min(Mathf.Abs(q.tal - q.al), q.sp * dt); q.al += mx; }
                    else if (Mathf.Abs(q.la - q.tla) > .1f) { mz = Mathf.Sign(q.tla - q.la) * Mathf.Min(Mathf.Abs(q.tla - q.la), q.sp * dt); q.la += mz; }
                    else q.mode = "wait";
                }
                float x = st.x + D.x * q.al + N.x * q.la, z = st.z + D.z * q.al + N.z * q.la;
                if (mx != 0 || mz != 0)
                {
                    float vx = D.x * mx + N.x * mz, vz = D.z * mx + N.z * mz;
                    q.p.Place(x, st.y, z, Mathf.Atan2(vx, vz)); q.ph += dt * q.sp * 5; q.p.Animate(q.ph, .6f);
                }
                else
                {
                    q.p.Place(x, st.y, z, Mathf.Atan2(-N.x * q.sd, -N.z * q.sd)); q.p.Animate(0, 0);
                    q.p.armL.localRotation = Quaternion.Euler(0, 0, .05f * Mathf.Sin(q.t * 1.3f + q.ph) * Mathf.Rad2Deg);
                }
            }
        }
    }
}
