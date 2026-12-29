using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>Organik sokak bölgesinde yürüyenler: ada kaldırımını dolaşır (StreetZone.Loops), geçişlerde karşıya ya da dış bloklara geçer.</summary>
    public partial class Peds
    {
        /// <summary>Test: bölgede yürüyen, karşıya geçen sayısı.</summary>
        public static int ZoneCrossN, ZoneInN, ZoneOutN;
        /// <summary>Test için: k. yayanın durumu (döngü, geçiş kipi).</summary>
        public (int lp, int cr, float y) ZoneInfo(int k) => (peds[k].lp, peds[k].cr, peds[k].y);

        void ZoneSpawn(int i, int j)
        {
            StreetZone.Ready(); if (StreetZone.Loops.Count == 0 || Random.value > .7f) return;
            // blokta rastgele nokta: ona en yakın kaldırım
            var q = new Vector2((i + Random.value) * B, (j + Random.value) * B); int lp = -1; float t = 0, bd = 24 * 24;
            for (int k = 0; k < StreetZone.Loops.Count; k++) { var L = StreetZone.Loops[k]; for (int a = 0; a < L.p.Length; a += 2) { float d = (L.p[a] - q).sqrMagnitude; if (d < bd) { bd = d; lp = k; t = L.cum[a]; } } }
            if (lp < 0) return; var P = new Ped { lp = lp, t = t, dir = Random.value < .5f ? 1 : -1, sp = 1.1f + Random.value * .6f, ph = Random.value * 6 };
            var v = Pos(P); P.x = v.x; P.z = v.y; if (!first && Seen(P.x, P.z)) return; Dress(P, District(i, j)); peds.Add(P); Put(P);
        }

        static Vector4 Pos0(Ped P) { var a = P.zb ? P.zx.b : P.zx.a; var u = P.zx.u; return new Vector4(a.x, a.y, 0, 0); }
        static void ZoneCross(Ped P, StreetZone.Cross c, bool fromB) { P.cr = 2; P.zx = c; P.zb = fromB; P.q = 0; P.cw = 0; }

        Vector4 ZoneWalk(Ped P, float dt, out bool stand)
        {
            stand = false;
            if (P.cr == 2)
            {
                var X = P.zx; Vector2 a = P.zb ? X.b : X.a, b = P.zb ? X.a : X.b, e = b - a; float L = e.magnitude; e /= L; float edge = Mathf.Max(.5f, (L - 2 * X.half) / 2 - .35f);
                if (P.q < edge) P.q = Mathf.Min(edge, P.q + P.sp * dt);
                else if (P.q == edge) { P.cw += dt; if (ZoneClear(X, P.cw)) P.q += .01f; else stand = true; }
                else
                {   // yolda önüne araba çıktıysa bekler
                    bool car = false; if (P.cw < 9) foreach (var o in Cars.all) { float dx = o.x - P.x, dz = o.z - P.z, u = dx * e.x + dz * e.y, w = dx * e.y - dz * e.x; if (u > 0 && u < 2.6f && Mathf.Abs(w) < (o.bl ? 5.8f : 2.4f)) { car = true; break; } }
                    if (car) { P.cw += dt * 3; stand = true; } else P.q += P.sp * 1.15f * dt;
                }
                if (P.q > edge && P.q < L - edge) Crossers.Add(new Vector2(P.x, P.z));
                if (P.q < L) { var p = a + e * P.q; return new Vector4(p.x, p.y, 0, 0); }
                P.cr = 0; ZoneCrossN++; P.dir = Random.value < .5f ? 1 : -1;
                if (P.zb) { P.lp = X.la; P.t = X.ta + P.dir * .5f; if (X.lb < 0) ZoneInN++; }
                else if (X.lb >= 0) { P.lp = X.lb; P.t = X.tb + P.dir * .5f; }
                else { P.lp = -1; P.i = X.bi; P.j = X.bj; P.t = X.bt + P.dir * .5f; ZoneOutN++; }
                var w0 = Pos(P); P.slide = new Vector2(b.x - w0.x, b.y - w0.y); return w0;
            }
            float t0 = P.t; P.t += P.dir * P.sp * dt; float len = StreetZone.Loops[P.lp].Len;
            if (P.slide.sqrMagnitude < .1f)
                foreach (var c in StreetZone.ByLoop[P.lp])
                    for (int side = 0; side < 2; side++)
                    {
                        bool atB = side == 1;
                        if ((atB ? c.lb : c.la) != P.lp) continue; float d0 = Mathf.Repeat((atB ? c.tb : c.ta) - t0 + len / 2, len) - len / 2, d1 = Mathf.Repeat((atB ? c.tb : c.ta) - P.t + len / 2, len) - len / 2;
                        if (Mathf.Abs(d0) < 2 && d0 * d1 <= 0 && d0 != 0 && Random.value < (c.ave || c.lb < 0 ? .45f : .32f)) { ZoneCross(P, c, atB); P.slide = new Vector2(P.x - (atB ? c.b : c.a).x, P.z - (atB ? c.b : c.a).y); return Pos0(P); }
                    }
            return Pos(P);
        }

        /// <summary>Geçişin üstünde ya da hızla yaklaşan araç yok.</summary>
        static bool ZoneClear(StreetZone.Cross X, float wait)
        {
            var n = new Vector2(-X.u.y, X.u.x);
            foreach (var c in Cars.all)
            {
                float dx = c.x - X.c.x, dz = c.z - X.c.y, r = dx * X.u.x + dz * X.u.y, a = dx * n.x + dz * n.y, half = c.bl ? 6.5f : 3.6f; if (Mathf.Abs(a) > X.half + 1.5f || Mathf.Abs(r) > 26) continue;
                if (Mathf.Abs(r) < half + .8f) return false; float v = c.ai ? c.sp * (c.dx * X.u.x + c.dz * X.u.y) : c.v * (Mathf.Sin(c.h) * X.u.x + Mathf.Cos(c.h) * X.u.y);
                if (v * r < 0 && Mathf.Abs(v) > 1.5f && Mathf.Abs(r) < half + Mathf.Abs(v) * (wait > 5 ? .8f : 1.7f)) return false;
            }
            return true;
        }
    }
}
