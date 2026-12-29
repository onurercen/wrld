using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Organik sokak bölgesinde (Core/StreetZone.cs) araç sürüşü. Araba şerit çizgisini izler; kavşakta şeritten şeride eğriyle (Bezier) geçer: konum ve
    /// yön süreklidir. Kavşağa aynı anda tek araç girer (Node.holder), caddeye/çevre yoluna çıkan önce boşluk bekler; ızgaradaki "hayalet geçiş" burada yoktur.
    /// </summary>
    public partial class Traffic
    {
        /// <summary>e ≥ 0: şu anki (ya da eğrinin çıktığı) yönlü parça; link: kavşak eğrisinde. Hedef: to ≥ 0 parça; değilse cadde (k, s, dn) ya da ızgara (gx, gz, gd).</summary>
        public class ZoneState { public int e = -1, to = -1, k = -1, dn; public float s, ks, gx, gz, stuck; public bool link; public Vector2Int gd; public Vector2[] p; public float[] cum; public StreetZone.Node node; public float Len => cum[cum.Length - 1]; }
        /// <summary>Test sayaçları.</summary>
        public static int nZoneIn, nZoneOut, nZoneTurn; public static readonly Dictionary<int, int> ZoneUse = new Dictionary<int, int>();
        const float ZV = 8, ZTURN = 4.6f;

        // ---------- hedefler ----------
        struct ZOut { public int to, k, dn; public float ks; public Vector2Int gd; public Vector2 p, d; public float w; }
        static readonly List<ZOut> zo = new List<ZOut>();
        static ZOut Lane(int di, float w) { var D = StreetZone.Dirs[di]; return new ZOut { to = di, k = -1, p = D.lane[0], d = (D.lane[1] - D.lane[0]).normalized, w = w }; }
        static ZOut AveOut(int k, float s, int dn, float w) { var q = AvePos(Net.AVE[k], s); var d = new Vector2(q.z, q.w) * dn; return new ZOut { to = -1, k = k, dn = dn, ks = s, p = new Vector2(q.x + d.y * LANE, q.y - d.x * LANE), d = d, w = w }; }
        /// <summary>n düğümünden çıkılabilecek yerler; from: gelinen yönlü parça (geri dönülmez), −1: dışarıdan (yalnız sokaklar).</summary>
        static void ZoneOuts(StreetZone.Node n, int from, Vector2 dir)
        {
            zo.Clear();
            foreach (int o in n.outs) { if (from >= 0 && (o ^ 1) == from || StreetZone.Wrong(o)) continue; var q = Lane(o, 1); if (Vector2.Dot(q.d, dir) < -.8f) continue; q.w = .5f + Mathf.Max(0, Vector2.Dot(q.d, dir)); zo.Add(q); }
            if (from < 0) return; const float T = StreetZone.TRIM + 1;
            if (n.k >= 0) foreach (int dn in new[] { 1, -1 }) { var A = Net.AVE[n.k]; float s = n.s + dn * T; if (s > 2 && s < A.len - 2 && !A.PedS(s)) zo.Add(AveOut(n.k, s, dn, .8f)); }
            if (n.end >= 0) { float L = Net.AVE[n.end].len; zo.Add(AveOut(n.end, n.endDn > 0 ? T : L - T, n.endDn, .8f)); }
            if (n.Gate)
                foreach (var g in DIRS)
                {
                    if (g == n.into || (n.mid ? g.x != 0 : !SegOpen(n.I, n.J, g))) continue; var ln = LaneOf(g);
                    zo.Add(new ZOut { to = -1, k = -1, gd = g, p = n.p + new Vector2(g.x * T + ln.x * LANE, g.y * T + ln.y * LANE), d = g, w = .8f });
                }
        }
        static bool ZonePick(out ZOut r) { r = default; float t = 0; foreach (var o in zo) t += o.w; if (zo.Count == 0) return false; float q = Random.value * t; r = zo[zo.Count - 1]; foreach (var o in zo) if ((q -= o.w) < 0) { r = o; break; } return true; }

        // ---------- izin: kavşak boş, hedef şeritte yer, ana yolda boşluk ----------
        static bool Held(StreetZone.Node n, Car me)
        {
            var h = n.holder; if (h == null || h == me) return false; if (!h.g || !Cars.all.Contains(h)) { n.holder = null; return false; }
            if (h.zs != null && h.zs.link && h.zs.node == n) return true;
            if (Hypot(h.x - n.p.x, h.z - n.p.y) < StreetZone.Trim(n) + 3.2f && Time.time - n.held < 12) return true; n.holder = null; return false;
        }
        static bool ZoneFree(Car me, StreetZone.Node n, in ZOut o, bool crossing)
        {
            if (Held(n, me)) return false;
            foreach (var c in Cars.all)
            {
                if (c == me) continue; float dx = c.x - o.p.x, dz = c.z - o.p.y, al = dx * o.d.x + dz * o.d.y, la = Mathf.Abs(dx * o.d.y - dz * o.d.x);
                float half = c.bl ? 5.5f : 2.3f; if (al > -half - 2.6f && al < half + 3.2f && la < 2) return false;                                   // hedef şeritte yer yok
                if (c.zs != null) continue; float nx = n.p.x - c.x, nz = n.p.y - c.z, d = Hypot(nx, nz), v = c.ai ? c.sp : Mathf.Abs(c.v);
                if (!c.ai && v < .6f) { if (OnCurve(me, o, c)) return false; continue; }   // duran oyuncu ya da park etmiş araç yalnız geçeceğim yolun üstündeyse kapatır; yoksa kavşak süresiz kilitlenirdi
                if (!n.Main && n.end < 0) { if (d < 9) return false; continue; }
                if (d < 9 + half) return false; if (crossing && d < 11 + half + v * 2.4f && d < 48 && (nx * c.dx + nz * c.dz) / d > .8f) return false;   // kavşağa yaklaşan
            }
            return true;
        }

        const int CN = 18; static readonly Vector2[] tmp = new Vector2[CN + 1];
        /// <summary>Aracın bulunduğu yerden hedef şeride kavşak eğrisi.</summary>
        static Vector2[] Curve(Car c, in ZOut o, Vector2[] into = null)
        {
            Vector2 a = new Vector2(c.x, c.z), da = new Vector2(c.dx, c.dz), b = o.p, db = o.d; float L = (b - a).magnitude, dot = Vector2.Dot(da, db), k = L * Mathf.Lerp(.55f, .34f, (dot + 1) / 2); var p = into ?? new Vector2[CN + 1];
            for (int q = 0; q <= CN; q++) { float t = q / (float)CN, u = 1 - t; p[q] = u * u * u * a + 3 * u * u * t * (a + da * k) + 3 * u * t * t * (b - db * k) + t * t * t * b; }
            return p;
        }
        static bool OnCurve(Car me, in ZOut o, Car still) { foreach (var p in Curve(me, o, tmp)) if (BoxHit(still, p, 1.1f)) return true; return false; }

        static void ZLink(Car c, StreetZone.Node n, in ZOut o, int from)
        {
            var p = Curve(c, o);
            c.zs = new ZoneState { e = from, link = true, p = p, cum = StreetZone.Cum(p), node = n, to = o.to, k = o.k, dn = o.dn, ks = o.ks, gx = o.p.x, gz = o.p.y, gd = o.gd }; c.av = null; c.next = null; c.ghost = 0; c.wait = 0; n.holder = c; n.held = Time.time; nZoneTurn++;
        }
        static void OnLane(Car c, int di, float s) { var D = StreetZone.Dirs[di]; c.zs = new ZoneState { e = di, p = D.lane, cum = D.cum, s = s, node = StreetZone.Nodes[D.b] }; ZoneUse.TryGetValue(di, out int q); ZoneUse[di] = q + 1; Pick(c); }
        /// <summary>Şeride girerken sonraki hedef seçilir (dönüş önceden belli: beklerken değişmez).</summary>
        static void Pick(Car c) { var q = c.zs; var P = q.p; ZoneOuts(q.node, q.e, (P[P.Length - 1] - P[P.Length - 2]).normalized); if (ZonePick(out var o)) { q.to = o.to; q.k = o.k; q.dn = o.dn; q.ks = o.ks; q.gd = o.gd; q.gx = o.p.x; q.gz = o.p.y; } }
        static ZOut Target(ZoneState q) => q.to >= 0 ? Lane(q.to, 1) : q.k >= 0 ? AveOut(q.k, q.ks, q.dn, 1) : new ZOut { to = -1, k = -1, gd = q.gd, p = new Vector2(q.gx, q.gz), d = q.gd };

        // ---------- giriş ----------
        /// <summary>Izgarada sonraki düğümde ya da parça ortasında kapı varsa ve bu araç girecekse Next'i kurar.</summary>
        /// <summary>Bölge kenarında kapanan ızgara kolunun, aynı çizgide süren caddeye karışması: (−15,8) düğümüne batıdan gelen sokak
        /// King's Road ile neredeyse üst üste; kol kapanınca araç orada geri dönmesin, düz devam edip caddeye katılsın.</summary>
        static void ZoneJoins()
        {
            if (!StreetZone.On) return; int k = Net.AVE.FindIndex(A => A.name == "King's Road"); if (k < 0) return; var K = Net.AVE[k]; float at = StreetZone.X0 + 15, best = 1e9f, bs = 0;
            for (float q = 0; q <= K.len; q += .25f) { var p = AvePos(K, q); if (Mathf.Abs(p.x - at) < best) { best = Mathf.Abs(p.x - at); bs = q; } }
            var e = AvePos(K, bs); if (best < 1 && Mathf.Abs(e.y - 8 * B) < 5) LINKS.Add(new Link { I = StreetZone.I0, J = 8, d = new Vector2Int(1, 0), k = k, dn = e.z > 0 ? 1 : -1, s = bs, at = e.x });
        }

        static bool ZonePlan(Car c, Vector2Int d, float p, int s)
        {
            if (c.x < StreetZone.X0 - 90 || c.x > StreetZone.X1 + 90 || c.z < StreetZone.Z0 - 90 || c.z > StreetZone.Z1 + 90) return false; StreetZone.Ready(); bool ax = d.x != 0; const float T = StreetZone.TRIM + 1;
            StreetZone.Node best = null; float bu = B;   // yalnız önündeki ilk düğüme kadar
            float nx = s > 0 ? (Mathf.Floor(p / B) + 1) * B : (Mathf.Ceil(p / B) - 1) * B, lim = (nx - p) * s + .1f;
            foreach (var n in StreetZone.Nodes)
            {
                if (!n.Gate || Mathf.Abs(ax ? c.z - n.p.y : c.x - n.p.x) > LANE + .6f) continue; float u = ((ax ? n.p.x : n.p.y) - p) * s; if (u < T + .3f || u > lim || u > bu) continue; if (n.into == -d) continue; bu = u; best = n;
            }
            if (best == null) return false; bool only = !best.mid; if (only) foreach (var o in new[] { d, RightOf(d), -RightOf(d) }) if (SegOpen(best.I, best.J, o)) only = false;
            if (!only && Random.value > .42f) return false; ZoneOuts(best, -1, new Vector2(d.x, d.y)); if (!ZonePick(out var r)) return false;
            c.next = new Next { at = (ax ? best.p.x : best.p.y) - s * T, zd = r.to }; return true;
        }
        static bool ZoneFromGrid(Car c, int di) { var n = StreetZone.Nodes[StreetZone.Dirs[di].a]; var o = Lane(di, 1); bool right = Vector2.Dot(o.p - new Vector2(c.x, c.z), LnV(c)) < -2; if (!ZoneFree(c, n, o, right)) return false; ZLink(c, n, o, -1); nZoneIn++; return true; }
        static Vector2 LnV(Car c) => new Vector2(c.dz, -c.dx);
        static bool ZoneFromAve(Car c, float s0)
        {
            const float T = StreetZone.TRIM + 1; StreetZone.Ready();
            foreach (var n in StreetZone.Nodes)
            {
                bool end = n.end == c.av.k; if (n.k != c.av.k && !end) continue; float at = end ? EndHold(n) : n.s - c.av.dn * T; if (end && c.av.dn == n.endDn) continue;
                if ((s0 - at) * (c.av.s - at) > 0 || s0 == at) continue; if (!end && Random.value > .3f) continue;
                float keep = c.av.s; c.av.s = at; var l = AveLane(c); float ox = c.x, oz = c.z; c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w; ZoneOuts(n, -1, new Vector2(c.dx, c.dz)); if (n.end >= 0) zo.RemoveAll(q => q.k == n.end);
                if (!ZonePick(out var o)) { c.av.s = keep; continue; }
                bool right = Vector2.Dot(o.p - new Vector2(c.x, c.z), LnV(c)) < -2; if (!ZoneFree(c, n, o, right)) { if (end) { c.av.s = s0; l = AveLane(c); c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w; c.sp = 0; return true; } c.av.s = keep; continue; }
                ZLink(c, n, o, -1); nZoneIn++; return true;
            }
            return false;
        }
        /// <summary>Bölgede biten caddenin (A1, A2) ucunda kavşak doluysa bekler.</summary>
        static bool ZoneHold(Car c)
        {
            if (c.av == null) return false; const float T = StreetZone.TRIM + 1;
            foreach (var n in StreetZone.Nodes)
            {
                if (n.end == c.av.k && c.av.dn != n.endDn) { float u = (EndHold(n) - c.av.s) * c.av.dn; if (u > -.1f && u < 1.2f + c.sp * c.sp / 40 && Held(n, c)) return true; }
                else if (n.k == c.av.k) { float u = (n.s - c.av.dn * T - c.av.s) * c.av.dn; if (u > -1.5f && u < 1.5f + c.sp * c.sp / 24 && CutsMe(n, c)) return true; }
            }
            return false;
        }
        /// <summary>Kavşakta dönmekte olan araç, düz geçecek bu cadde aracının şeridini henüz kesiyor mu (kesiyorsa beklenir).</summary>
        static bool CutsMe(StreetZone.Node n, Car c)
        {
            var h = n.holder; if (h == null || h == c || h.zs == null || !h.zs.link || h.zs.node != n) return false; var q = h.zs; if (q.k == c.av.k && q.dn == c.av.dn && q.s > q.Len * .6f) return false;
            var a = AvePos(Net.AVE[n.k], n.s); var d = new Vector2(a.z, a.w) * c.av.dn; var l = new Vector2(a.x + d.y * LANE, a.y - d.x * LANE);
            for (float s = Mathf.Max(0, q.s - 2.5f); s <= q.Len; s += 1) { var p = StreetZone.At(q.p, q.cum, s, out _) - l; if (Mathf.Abs(p.x * d.y - p.y * d.x) < 2.1f) return true; }
            return false;
        }
        static readonly Dictionary<StreetZone.Node, float> endHold = new Dictionary<StreetZone.Node, float>();
        /// <summary>Bölgede biten caddede bekleme yeri (yay konumu): dar açıyla birleşen sokağın şeritlerine taşmayan ilk nokta.</summary>
        static float EndHold(StreetZone.Node n)
        {
            if (endHold.TryGetValue(n, out float r)) return r; var A = Net.AVE[n.end]; float u = StreetZone.TRIM + 1;
            for (; u < 45; u += .5f)
            {
                float front = u - 2.6f, m = 99; var q = AvePos(A, n.endDn > 0 ? front : A.len - front); var d = new Vector2(q.z, q.w) * -n.endDn; var p = new Vector2(q.x + d.y * LANE, q.y - d.x * LANE);
                foreach (int o in n.outs) foreach (int e in new[] { o, o ^ 1 }) { var l = StreetZone.Dirs[e].lane; for (int k = 0; k + 1 < l.Length; k++) m = Mathf.Min(m, StreetZone.SegD(new Vector4(l[k].x, l[k].y, l[k + 1].x, l[k + 1].y), p.x, p.y)); }
                if (m > 2.5f) break;
            }
            Debug.Log($"[AsfaltSehir] sokak bölgesi: {A.name} ucu ({n.id}) bekleme {u:F1} m"); return endHold[n] = n.endDn > 0 ? u : A.len - u;
        }

        // ---------- sürüş ----------
        static bool BoxHit(Car o, Vector2 p, float m)
        { float s = Mathf.Sin(o.h), k = Mathf.Cos(o.h), dx = p.x - o.x, dz = p.y - o.z; return Mathf.Abs(dx * s + dz * k) < (o.bl ? 5.5f : 2.3f) + m && Mathf.Abs(dx * k - dz * s) < (o.bl ? 1.3f : .95f) + m; }
        void ZoneStep(Car c, float dt)
        {
            var q = c.zs; float left = q.Len - q.s, tgt = Mathf.Min(c.max, q.link ? ZTURN : ZV); var pos = new Vector2(c.x, c.z);
            if (!q.link) tgt = Mathf.Min(tgt, Mathf.Sqrt(ZTURN * ZTURN + 2 * 3.5f * left));
            // yolun ilerisi: kendi çizgim boyunca, kavşakta hedef şeridin başı
            float look = 3.6f + c.sp * c.sp / 11 + 2.2f; Vector2 tail = q.p[q.p.Length - 1], td = (tail - q.p[q.p.Length - 2]).normalized; bool blocked = false;
            for (float u = 2.2f; u <= look && !blocked; u += 1.1f)
            {
                if (!q.link && q.s + u > q.Len + .5f) break; var p = q.s + u <= q.Len ? StreetZone.At(q.p, q.cum, q.s + u, out _) : tail + td * (q.s + u - q.Len);
                foreach (var o in Cars.all) { if (o == c || Mathf.Abs(o.x - c.x) > 18 || Mathf.Abs(o.z - c.z) > 18) continue; if (BoxHit(o, p, u < 3 ? .75f : .95f)) { blocked = true; break; } }
                if (!pl.inCar && pl.ms == "none" && (p - new Vector2(pl.x, pl.z)).sqrMagnitude < 2.6f) blocked = true; foreach (var w in Peds.Crossers) if ((p - w).sqrMagnitude < 3.2f) { blocked = true; break; }
            }
            // kavşak izni
            if (!q.link && left < 1.5f + c.sp * c.sp / 7)
            {
                var o = Target(q); if (q.node.holder != c || Held(q.node, c)) { if (ZoneFree(c, q.node, o, true)) { q.node.holder = c; q.node.held = Time.time; } else tgt = Mathf.Min(tgt, left < .35f ? 0 : Mathf.Sqrt(2 * 3.2f * Mathf.Max(0, left - .3f))); }
            }
            if (blocked) tgt = 0; c.sp += Clamp(tgt - c.sp, -14 * dt, 3.5f * dt); q.stuck = c.sp < .2f ? q.stuck + dt : 0; q.s += c.sp * dt;
            if (q.s >= q.Len)
            {
                float over = q.s - q.Len;
                if (!q.link) { if (q.node.holder == c) { var e = StreetZone.At(q.p, q.cum, q.Len, out var ed); c.x = e.x; c.z = e.y; c.dx = ed.x; c.dz = ed.y; ZLink(c, q.node, Target(q), q.e); q = c.zs; q.s = over; } else { q.s = q.Len; c.sp = 0; } }
                else if (q.to >= 0) { OnLane(c, q.to, over); q = c.zs; }
                else
                {   // bölgeden çıkış: caddeye ya da çevre yoluna
                    nZoneOut++; c.zs = null; if (q.k >= 0) { c.av = new AveState { k = q.k, dn = q.dn, s = q.ks + q.dn * over }; var l = AveLane(c); c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w; } else { SetDir(c, q.gd); c.x = q.gx + q.gd.x * over; c.z = q.gz + q.gd.y * over; PlanNext(c); }
                    Turn(c, dt); return;
                }
            }
            { var p = StreetZone.At(q.p, q.cum, q.s, out var d); c.x = p.x; c.z = p.y; c.dx = d.x; c.dz = d.y; } Turn(c, dt);
        }
        static void Turn(Car c, float dt) { float th = Mathf.Atan2(c.dx, c.dz); c.h += Mathf.Atan2(Mathf.Sin(th - c.h), Mathf.Cos(th - c.h)) * Mathf.Min(1, dt * 9); }

        // ---------- doğma ----------
        Car ZoneSpawn(float px, float pz, bool near)
        {
            if (px < StreetZone.X0 - 200 || px > StreetZone.X1 + 200 || pz < StreetZone.Z0 - 200 || pz > StreetZone.Z1 + 200 || Random.value > .4f) return null; StreetZone.Ready();
            int inZone = 0; foreach (var c in Cars.all) if (c.zs != null) inZone++; if (inZone >= 10) return null;
            for (int k = 0; k < 6; k++)
            {
                int di = (int)(Random.value * StreetZone.Dirs.Count) % StreetZone.Dirs.Count; var D = StreetZone.Dirs[di]; if (D.Len < 14 || StreetZone.Wrong(di)) continue; float s = 4 + Random.value * (D.Len - 10); var p = StreetZone.At(D.lane, D.cum, s, out _);
                float dist = Hypot(p.x - px, p.y - pz); if (dist < (near ? 20 : 70) || dist > 260 || Crowded(p.x, p.y)) continue; return SpawnOnZone(di, s);
            }
            return null;
        }
        /// <summary>di yönlü parçasının s noktasına araba koy (test de kullanır).</summary>
        public Car SpawnOnZone(int di, float s)
        { var c = Car.Make("sehir", null, Random.value < .2f); c.g.transform.SetParent(root, false); OnLane(c, di, s); var p = StreetZone.At(c.zs.p, c.zs.cum, s, out var d); c.x = p.x; c.z = p.y; c.dx = d.x; c.dz = d.y; c.h = Mathf.Atan2(d.x, d.y); c.sp = Mathf.Min(c.max, 6); return Cars.Add(c); }
    }
}
