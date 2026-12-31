using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: organik sokak bölgesinin (Core/StreetZone.cs) blok kurulumu. Eski üretici aynı sırayla çalışır (binalar yerinde kalır); burada
    /// yeni sokağın koridoru onun geometrisinden kesilir, zemin asfalt alanına göre yeniden döşenir, bordür/çizgi/geçit/eşya ve yeni sıra evler eklenir.
    /// Yerleşim Geo.TH ile konumdan türer; blok Rng'si tüketilmez.
    /// </summary>
    public partial class ChunkManager
    {
        const float ZWALK = 2;   // sokak kenarında eski bahçe duvarı/çit/kulübe bırakılmayan şerit
        /// <summary>Test sayaçları.</summary>
        public static int ZoneHouses, ZoneSkipped;

        static void ZoneBlock(Ctx x)
        {
            Geo.Zone = null; bool luke = LukeNear(x.i, x.j); float bx = x.i * B, bz = x.j * B; bool Mine(Vector2 p) => p.x >= bx && p.x < bx + B && p.y >= bz && p.y < bz + B;
            var hs = new List<StreetZone.House>(); foreach (var h in StreetZone.Houses) if (Hypot(h.o.cx - bx - 32, h.o.cz - bz - 32) < 62) hs.Add(h);
            float Sd(float px, float pz) { float d = StreetZone.StreetD(px, pz) - ZWALK; foreach (var h in hs) d = Mathf.Min(d, StreetZone.ColD(h.o, px, pz) - .5f); foreach (var p in StreetZone.Passages) d = Mathf.Min(d, StreetZone.SegD(p, px, pz) - 1.9f); if (luke) d = Mathf.Min(d, LUKE.D(px, pz) - LUKEM); if (CourtsOn) foreach (var o in ORG) if (Mathf.Abs(o.p[0] - px) < 45 && Mathf.Abs(o.p[1] - pz) < 45) d = Mathf.Min(d, OrgD(o.p, px, pz) + .35f); return Mathf.Min(d, StreetZone.PavedD(px, pz) - .3f); }
            // 1) eski zemin ve koridor
            bool Flat(Vector3 a, Vector3 b, Vector3 c) => Mathf.Max(a.y, Mathf.Max(b.y, c.y)) <= .27f && StreetZone.Inner((a.x + b.x + c.x) / 3, (a.z + b.z + c.z) / 3) > -.02f;
            bool No(Vector3 a, Vector3 b, Vector3 c) => false;
            x.S.ZoneCut(Flat, Sd, .27f); foreach (var g in new[] { x.pr, x.pd, x.T, x.tx }) g.ZoneCut(No, Sd, .27f);
            if (luke) x.cols.RemoveAll(o => o.h > 4 && o.hw > 1.5f && o.hd > 1.5f && LukeHit(o)); ZoneCols(x.cols, Sd); LukeBlock(x); x.spots.RemoveAll(s => StreetZone.Asphalt(s.x, s.z) < .3f || Sd(s.x, s.z) < 0 && StreetZone.StreetD(s.x, s.z) > ZWALK);
            x.ins.Prune((q, at) => { float d = StreetZone.Asphalt(at.x, at.z); return StreetZone.StreetD(at.x, at.z) < .25f || (d > 3 && Sd(at.x, at.z) < 0); });
            // 2) zemin: kaldırım, bahçe çimi
            float X0 = Mathf.Max(bx, StreetZone.X0 + RW), X1 = Mathf.Min(bx + B, StreetZone.X1 - RW), Z0 = Mathf.Max(bz, StreetZone.Z0 + RW), Z1 = Mathf.Min(bz + B, StreetZone.Z1 - RW);
            float Yard(float a, float b) { float d = 99; foreach (var h in hs) if (Mathf.Abs(h.o.cx - a) < 12 && Mathf.Abs(h.o.cz - b) < 12) d = Mathf.Min(d, StreetZone.ColD(h.o, a, b) - 1.1f); return Mathf.Min(d, StreetZone.Asphalt(a, b) < 9 ? d - 1.2f : d); }   // sıra evin önü taş avlu
            float Lawn(float a, float b) => Mathf.Min(Mathf.Min(StreetZone.Asphalt(a, b) - 3.4f, StreetZone.AveD(a, b) - 13), Mathf.Min(PassD(a, b) - 2.2f, Mathf.Min(StreetZone.PavedD(a, b) - .6f, Yard(a, b))));
            x.S.ZoneGround(bx, bz, (int)B, X0, Z0, X1, Z1, .25f, 0, cWalk, (a, b) => StreetZone.Asphalt(a, b) - .1f, Lawn);   // kenarı ,22 m'lik bordür taşının altında; yan yüz bordürden
            x.S.ZoneGround(bx, bz, (int)B, X0, Z0, X1, Z1, .285f, .04f, cLawn, Lawn);
            // 3) yeni evler
            foreach (var h in StreetZone.Houses)
            {
                if (!Mine(new Vector2(h.o.cx, h.o.cz)) || luke && LukeHit(h.o)) continue; bool hit = false;
                foreach (var c in x.cols) if (c.h > 4 && c.hw > 1.5f && c.hd > 1.5f && Col.ObbHit(c, h.o, -.1f)) { hit = true; break; }
                if (hit) { ZoneSkipped++; Debug.LogWarning($"[AsfaltSehir] yeni ev yer bulamadı {h.o.cx:F1},{h.o.cz:F1}"); continue; }
                var o = new Col { cx = h.o.cx, cz = h.o.cz, hw = h.o.hw, hd = h.o.hd, c = h.o.c, s = h.o.s, h = h.h }; x.cols.Add(o); ZoneHouses++;
                var nb = AddB(x, o.cx, o.cz, o.hw * 2, o.hd * 2, Mathf.Atan2(o.s, o.c), h.h, o, false, h.st); if (nb == null) continue; nb.face = h.face;
                int fs = h.face == 0 ? 1 : -1; var FF = new Fr(o.cx - o.c * o.hw - o.s * o.hd * fs, o.cz + o.s * o.hw - o.c * o.hd * fs, o.c, -o.s, o.s * fs, o.c * fs);   // ön cephenin çerçevesi
                if (h.shop) ShopRow(x, FF, o.hw * 2); if (h.mews) MewsDoor(x, FF, o.hw * 2, o.cx, o.cz);
            }
            var old = x.nearRoad; x.nearRoad = (a, b) => (old != null && old(a, b)) || StreetZone.StreetD(a, b) < 5 || StreetZone.AveD(a, b) < 5;
            // 4) bordür, sarı çizgi, sokak eşyası
            foreach (var L in StreetZone.Kerbs)
            {
                float lampAt = 13, treeAt = 6, itemAt = 17, aveLamp = 9; int nl = 0;
                for (int q = 0; q + 1 < L.p.Length; q++)
                {
                    Vector2 a = L.p[q], b = L.p[q + 1], m = (a + b) / 2, e = b - a; float len = e.magnitude, s = L.cum[q]; if (len < .02f) continue; e /= len;
                    bool mine = Mine(m); var n = (L.n[q] + L.n[q + 1]).normalized; float rim = StreetZone.Inner(m.x, m.y); if (rim < -.3f && !BoundaryClosed(m)) mine = false;
                    // önceki parçayla dik kalsın: normal parçanın kendisinden
                    var pn = new Vector2(-e.y, e.x); if (Vector2.Dot(pn, n) < 0) pn = -pn; var F = new Fr(a.x, a.y, e.x, e.y, pn.x, pn.y); float ad = Mathf.Abs(StreetZone.AveD(m.x, m.y)), sd = StreetZone.StreetD(m.x, m.y);
                    bool rimEdge = Mathf.Abs(rim) < .12f, ave = ad < .15f, street = sd < 1.6f && !rimEdge && ad > .6f;
                    if (mine)
                    {
                        KerbPiece(x.S, x.mk, F, -.012f, len + .012f, s);
                        bool line = !rimEdge && (ave ? !ZoneAveBay(m) : !ZoneBay(m) && NearNode(m, 20));
                        if (line && !NearCross(m, 2.2f)) { Flat4(x.mk, F, 0, len, -.45f, -.35f, MY, cYel); Flat4(x.mk, F, 0, len, -.65f, -.55f, MY, cYel); }
                    }
                    // caddenin lambası: eski üretici kıvrımlı caddeye çok seyrek koyar, ızgara köşesindekiler de kalktı
                    if (ave && !rimEdge && sd > 7 && s > aveLamp && !NearCross(m, 3.2f) && !NearNode(m, 9))
                    {
                        aveLamp = s + 27; var lp = F.P(len / 2, .62f); bool ok = mine && StreetZone.Asphalt(lp.x, lp.y) > .3f;
                        if (ok) foreach (var c in x.cols) if (Mathf.Abs(c.cx - lp.x) < 14 && Mathf.Abs(c.cz - lp.y) < 14 && c.Contains(lp.x, lp.y, .3f)) { ok = false; break; }
                        if (ok && x.lamps != null) foreach (var l in x.lamps) if (Hypot(l.x - lp.x, l.z - lp.y) < 12) { ok = false; break; }
                        if (ok) LampPost(x, new Vector3(lp.x, .25f, lp.y), true);
                    }
                    if (!street) continue;
                    // döngü boyunca aralıklı: karar blok sınırından bağımsız
                    bool free = sd < .12f && !NearCross(m, 3.2f) && !NearNode(m, 9) && StreetZone.PavedD(m.x, m.y) > 1.6f; var W = F.At(len / 2, 0);
                    bool Room(float v, float r) { var p = W.P(0, v); foreach (var c in x.cols) if (Mathf.Abs(c.cx - p.x) < 14 && Mathf.Abs(c.cz - p.y) < 14 && c.Contains(p.x, p.y, r)) return false; return StreetZone.Asphalt(p.x, p.y) > .3f; }
                    if (s > lampAt && free && !TightBend(L, q)) { lampAt = s + 27; nl++; if (mine && Room(.62f, .3f)) LampPost(x, new Vector3(W.P(0, .62f).x, .25f, W.P(0, .62f).y), true); treeAt = Mathf.Max(treeAt, s + 6); itemAt = Mathf.Max(itemAt, s + 4); continue; }
                    if (s > treeAt && free) { treeAt = s + 13.5f; itemAt = Mathf.Max(itemAt, s + 3.5f); if (mine && Geo.TH(m.x, m.y, 981) < .72f && Room(.72f, .5f) && Room(2.8f, .2f)) StreetTree(x, W.At(0, .72f)); continue; }
                    if (s > itemAt && free) { itemAt = s + 21; float r = Geo.TH(m.x, m.y, 982); if (mine && Room(.66f, .8f)) { if (r < .3f) Bin(x, W.At(0, .66f), false); else if (r < .55f) Planter(x, W.At(0, .66f)); else if (r < .75f) Bench2(x, W.At(0, .66f)); else BikeRack(x, W.At(0, .66f)); } }
                }
            }
            ZoneMarks(x, Mine); ZoneNames(x, Mine); ZonePark(x, Mine);
            // 5) yaya geçitleri (iki cadde arası), bahçe, arka bahçe ağaçları
            foreach (var p in StreetZone.Passages)
            {
                float L = Hypot(p.z - p.x, p.w - p.y), ux = (p.z - p.x) / L, uz = (p.w - p.y) / L; var F = new Fr(p.x, p.y, ux, uz, -uz, ux);
                x.S.SlabPred(X0, Z0, X1, Z1, .245f, .29f, cPave, (a, b) => PassD(p, a, b) < 1.7f && StreetZone.Asphalt(a, b) > .4f);
                foreach (float u in new[] { 2.8f, L - 2.8f }) for (float v = -1.35f; v <= 1.4f; v += 1.35f) { var q = F.P(u, v); if (!Mine(q)) continue; CylC(x.S, q.x, .75f, q.y, .1f, 1, .1f, cPole, 8); x.cols.Add(Col.AABB(q.x - .1f, q.y - .1f, q.x + .1f, q.y + .1f, 1.25f)); }
                { var q = F.P(L / 2, 1.9f); if (Mine(q)) LampPost(x, new Vector3(q.x, .25f, q.y), true); }
            }
            OrgBuild(x, Mine, X0, Z0, X1, Z1); foreach (var q in StreetZone.Squares) ZoneGarden(x, q, Mine); foreach (var m in StreetZone.Mews) ZoneMews(x, m, Mine);
            for (int a = Mathf.FloorToInt(bx / 8); a <= (bx + B) / 8; a++) for (int b = Mathf.FloorToInt(bz / 8); b <= (bz + B) / 8; b++)
                {
                    var p = new Vector2((a + .2f + .6f * Geo.TH(a, b, 983)) * 8, (b + .2f + .6f * Geo.TH(a, b, 984)) * 8);
                    if (!Mine(p) || luke && LUKE.D(p.x, p.y) < 2.4f || Geo.TH(a, b, 985) > .45f || InOrg(p.x, p.y, 1) || StreetZone.Asphalt(p.x, p.y) < 5 || StreetZone.AveD(p.x, p.y) < 13 || PassD(p.x, p.y) < 3.5f || StreetZone.PavedD(p.x, p.y) < 1.6f) continue;
                    bool ok = true; foreach (var c in x.cols) if (Mathf.Abs(c.cx - p.x) < 16 && Mathf.Abs(c.cz - p.y) < 16 && c.Contains(p.x, p.y, c.h > 4 ? 2.4f : .7f)) { ok = false; break; }
                    if (ok) foreach (var h in hs) if (StreetZone.ColD(h.o, p.x, p.y) < 2.4f) { ok = false; break; } if (ok) SolidTree(x, p.x, .25f, p.y, .65f + .4f * Geo.TH(a, b, 986));
                }
        }

        static float PassD(float a, float b) { float d = 99; foreach (var p in StreetZone.Passages) d = Mathf.Min(d, PassD(p, a, b)); return d; }
        static float PassD(Vector4 p, float a, float b) => StreetZone.SegD(p, a, b);
        static bool NearNode(Vector2 m, float r) { foreach (var n in StreetZone.Nodes) if ((n.p - m).sqrMagnitude < (r + (n.Main ? 5 : 0)) * (r + (n.Main ? 5 : 0))) return true; return false; }
        static bool NearCross(Vector2 m, float r)
        { foreach (var c in StreetZone.Crosses) { var d = m - c.c; if (Mathf.Abs(Vector2.Dot(d, c.u)) < r && Mathf.Abs(d.x * -c.u.y + d.y * c.u.x) < c.half + 4) return true; } return false; }
        /// <summary>Dar sokağın (asfalt 6 m'den az) virajı: lamba burada konmaz, bordürün düzeldiği ilk yere kayar.</summary>
        static bool TightBend(StreetZone.Loop L, int q)
        {
            var m = L.p[q]; bool narrow = false; foreach (var S in StreetZone.Streets) if (S.hw < 3) for (int k = 0; k + 1 < S.p.Length && !narrow; k++) narrow = StreetZone.SegD(new Vector4(S.p[k].x, S.p[k].y, S.p[k + 1].x, S.p[k + 1].y), m.x, m.y) < S.hw + .5f; if (!narrow) return false;
            int a = q, b = q; while (a > 0 && L.cum[q] - L.cum[a] < 6) a--; while (b + 2 < L.p.Length && L.cum[b] - L.cum[q] < 6) b++;
            return Vector2.Angle(L.p[a + 1] - L.p[a], L.p[b + 1] - L.p[b]) > 14;
        }
        static bool ZoneCrossNear(float px, float pz) => NearCross(new Vector2(px, pz), 9);
        /// <summary>Çevre yolu şeridinde, eski üreticinin döşediği kapalı parçayı kesen cadde kıyısı (iç dikdörtgenin dışında kalan bordür).</summary>
        static bool BoundaryClosed(Vector2 m) => StreetZone.Asphalt(m.x, m.y) < .5f && Mathf.Abs(StreetZone.AveD(m.x, m.y)) < .2f;
        static bool ZoneAveBay(Vector2 m)
        {
            Net.Seg g = null; float bd = RW + 1, t = 0; foreach (var q in mkAve) { if (q.ped) continue; float d = Net.SegDist(m.x, m.y, q); if (d < bd) { bd = d; g = q; } }
            if (g == null) return false; t = Clamp((m.x - g.ax) * g.dx + (m.y - g.az) * g.dz, 0, g.len); return AveBay(g, (m.x - g.ax) * g.nx + (m.y - g.az) * g.nz > 0 ? 1 : -1, g.s0 + t);
        }

        /// <summary>Koridora giren çarpışma kutuları: uzun ince olanlar (çit, duvar) parçalanır, ötekiler merkezine göre kalır ya da kalkar.</summary>
        static void ZoneCols(List<Col> cols, System.Func<float, float, float> sd)
        {
            var add = new List<Col>();
            for (int k = cols.Count - 1; k >= 0; k--)
            {
                var o = cols[k]; bool body = o.h > 4 && o.hw > 1.5f && o.hd > 1.5f; if (body) { if (StreetZone.Removed(o.cx, o.cz)) cols.RemoveAt(k); continue; }
                float r = Hypot(o.hw, o.hd); if (sd(o.cx, o.cz) > r) continue; bool lu = o.hw > o.hd; float L = lu ? o.hw : o.hd, T = lu ? o.hd : o.hw;
                if (o.round || o.car || L < 1.2f || T > .8f) { if (sd(o.cx, o.cz) < Mathf.Min(T, 1)) cols.RemoveAt(k); continue; }
                float ux = lu ? o.c : o.s, uz = lu ? -o.s : o.c; int n = Mathf.CeilToInt(2 * L / .4f), st = -1; float q = 2 * L / n; bool all = true; cols.RemoveAt(k); int c0 = add.Count;
                for (int a = 0; a <= n; a++)
                {
                    float v = -L + (a + .5f) * q; bool ok = a < n && sd(o.cx + ux * v, o.cz + uz * v) > 0; if (a < n && !ok) all = false; if (ok && st < 0) st = a; if (ok || st < 0) continue;
                    float v0 = -L + st * q, v1 = -L + a * q, vm = (v0 + v1) / 2, hl = (v1 - v0) / 2; add.Add(new Col { cx = o.cx + ux * vm, cz = o.cz + uz * vm, hw = lu ? hl : o.hw, hd = lu ? o.hd : hl, c = o.c, s = o.s, h = o.h, step = o.step }); st = -1;
                }
                if (all) { add.RemoveRange(c0, add.Count - c0); add.Add(o); }
            }
            cols.AddRange(add);
        }

        // ---------- çizgiler ----------
        static void Box4(Geo g, Vector2 c, Vector2 u, float l, float w, Color k) { var F = new Fr(c.x, c.y, u.x, u.y, -u.y, u.x); Flat4(g, F, -l / 2, l / 2, -w / 2, w / 2, MY, k); }
        static void ZoneMarks(Ctx x, System.Func<Vector2, bool> mine)
        {
            var g = x.mk;
            // caddelerin orta çizgisi: ana yolda kavşak boyunca sürer
            foreach (var A in Net.AVE)
            {
                bool near = false; foreach (var q in A.segs) if (mkAve.Contains(q)) { near = true; break; } if (!near) continue;
                for (float s = 4.5f; s < A.len - 3; s += 6)
                {
                    var q = Traffic.AvePos(A, s); var c = new Vector2(q.x, q.y); if (!mine(c) || A.PedS(s) || StreetZone.Inner(c.x, c.y) < 1.8f || NearCross(c, 11)) continue; bool end = false;
                    foreach (var n in StreetZone.Nodes) if (n.end >= 0 && (n.p - c).magnitude < TRIMM) end = true; if (!end) Box4(g, c, new Vector2(q.z, q.w), 3, .14f, cWht);
                }
            }
            for (int di = 0; di < StreetZone.Dirs.Count; di++)
            {
                var d = StreetZone.Dirs[di]; var S = StreetZone.Streets[d.st]; var cum = StreetZone.Cum(d.c); float L = cum[cum.Length - 1]; Vector2 u;
                // orta çizgi (parça başına bir yön): ana sokakta kesik, dar sokakta yalnız kavşağa yaklaşırken
                if (di % 2 == 0)
                    for (float s = 9; s < L - 9; s += 6)
                    {
                        bool warn = s < 24 || s > L - 24; if (!S.major && !(s < 18 || s > L - 18)) continue; var c = StreetZone.At(d.c, cum, s + (warn ? 2 : 1), out u);
                        if (mine(c) && !NearCross(c, 3.6f) && StreetZone.Asphalt(c.x, c.y) < -S.hw + .9f) Box4(g, c, u, warn ? 4 : 2, .1f, cWht);
                    }
                // yol ver: d.b düğümünde bu kol tali ise yaklaşan şeritte çift kesik çizgi
                var nb = StreetZone.Nodes[d.b]; if (!nb.Main && nb.through == d.st) continue; float hm = nb.Main || nb.end >= 0 ? RW : nb.through >= 0 ? StreetZone.Streets[nb.through].hw : 5;
                float at = L - hm - .35f; var p = StreetZone.At(d.c, cum, at, out u); if (!mine(p)) continue; var ln = new Vector2(u.y, -u.x);
                foreach (float b in new[] { 0, .4f }) for (float v = .45f; v < S.hw - .4f; v += .9f) { var c = p + ln * v - u * b; if (StreetZone.Asphalt(c.x, c.y) < -.3f) Box4(g, c, ln, .6f, .2f, cWht); }
                { var c = p + ln * S.hw / 2 - u * 3.2f; var F = new Fr(c.x, c.y, ln.x, ln.y, u.x, u.y); bool zeb = false; foreach (var q in StreetZone.Crosses) if (q.zebra && (q.c - c).magnitude < q.half + 1 && Mathf.Abs(Vector2.Dot(q.c - c, u)) < 4.6f) zeb = true; if (nb.Main && !zeb) { Tri4(g, F, -.62f, .62f, -1.9f, 1.6f); } }
            }
            // geçişler
            foreach (var c in StreetZone.Crosses)
            {
                if (c.lb < 0) continue; var n = new Vector2(-c.u.y, c.u.x);
                if (mine(c.c) && c.zebra)
                {
                    for (float v = -c.half + .45f; v < c.half - .3f; v += 1.2f) Box4(g, c.c + n * (v + .3f), c.u, 3, .6f, cWht);
                    foreach (int s in new[] { -1, 1 }) { var a = c.c + c.u * s * 1.95f; float side = s > 0 ? 1 : -1; for (float v = .3f; v < c.half - .4f; v += .8f) Box4(g, a + n * side * (v + .25f), n, .5f, .2f, cWht);
                        if (c.ave) foreach (float vc in new[] { -c.half + .8f, 0, c.half - .8f }) for (int k = 0; k < 4; k++) { float z = (k % 2 == 0 ? .16f : -.16f), l = 1.9f; var p = c.c + c.u * s * (2.5f + (k + .5f) * l) + n * vc; var dir = (c.u * l + n * z * 2).normalized; Box4(g, p, dir, l, .1f, cWht); } }
                }
                foreach (int s in new[] { -1, 1 })
                {
                    var p = c.c + n * s * c.half; if (!mine(p)) continue; var F = new Fr(p.x, p.y, c.u.x, c.u.y, n.x * s, n.y * s);
                    for (float a = -1.5f; a < 1.4f; a += .5f)
                    {
                        Vector3 A = F.P3(a, .24f, .262f), A2 = F.P3(a + .5f, .24f, .262f), C2 = F.P3(a + .5f, .85f, .262f), C1 = F.P3(a, .85f, .262f); if (StreetZone.Asphalt(A.x, A.z) < .15f || StreetZone.Asphalt(A2.x, A2.z) < .15f) continue;
                        if (Vector3.Cross(A2 - A, C2 - A).y > 0) x.S.KerbQuad(A, A2, C2, C1, Vector3.up, cTactile, a, a + .5f, Geo.TACTV); else x.S.KerbQuad(A2, A, C1, C2, Vector3.up, cTactile, a + .5f, a, Geo.TACTV);
                    }
                    if (c.zebra && !Blocked(x, F.P(2.1f * s, .42f), .25f)) Belisha(x, F.At(2.1f * s, .42f));
                }
            }
        }
        const float TRIMM = 12;
        static void Tri4(Geo g, Fr F, float u0, float u1, float v0, float v1)
        {   // yol ver üçgeni: tepesi sürücüye
            void Side(Vector2 a, Vector2 b) { Vector2 A = F.P(a.x, a.y), B_ = F.P(b.x, b.y), d = B_ - A; Box4(g, (A + B_) / 2, d.normalized, d.magnitude, .16f, cWht); }
            var t = new Vector2(0, v0); Side(new Vector2(u0, v1), new Vector2(u1, v1)); Side(new Vector2(u0, v1), t); Side(new Vector2(u1, v1), t);
        }

        // ---------- park cepleri (yalnız 11 m'lik ana sokaklar) ----------
        static bool BayAt(StreetZone.Street S, float s)
        {
            if (!S.major || s < 16 || s > S.Len - 16) return false; foreach (float q in S.ns) if (Mathf.Abs(q - s) < 19) return false;
            var c = StreetZone.At(S.p, S.cum, s, out var u); if (NearCross(c, 5.5f)) return false; foreach (var w in StreetZone.Mews) if ((w.a - c).magnitude < S.hw + 5.5f) return false; foreach (int k in new[] { -1, 1 }) { var n = new Vector2(-u.y, u.x) * k; if (Mathf.Abs(StreetZone.Asphalt(c.x + n.x * S.hw, c.y + n.y * S.hw)) > .15f) return false; } return true;
        }
        static bool ZoneBay(Vector2 m)
        {
            foreach (var S in StreetZone.Streets) { if (!S.major) continue; for (int q = 0; q + 1 < S.p.Length; q++) { var e = S.p[q + 1] - S.p[q]; float l = e.magnitude; e /= l; float t = Vector2.Dot(m - S.p[q], e); if (t < 0 || t > l) continue; if (Mathf.Abs(Mathf.Abs(e.x * (m.y - S.p[q].y) - e.y * (m.x - S.p[q].x)) - S.hw) < .3f && BayAt(S, S.cum[q] + t)) return true; } }
            return false;
        }
        static void ZonePark(Ctx x, System.Func<Vector2, bool> mine)
        {
            foreach (var S in StreetZone.Streets)
            {
                if (!S.major) continue;
                for (float s = 3; s < S.Len; s += 6)
                {
                    var c = StreetZone.At(S.p, S.cum, s, out var u); if (!BayAt(S, s - 3) || !BayAt(S, s + 3) || !BayAt(S, s)) continue;
                    foreach (int k in new[] { -1, 1 })
                    {
                        var n = new Vector2(-u.y, u.x) * k; var p = c + n * (S.hw - 1.05f); if (!mine(p)) continue;
                        for (float a = -3; a < 2.9f; a += 1.5f) Box4(x.mk, c + n * (S.hw - 2.1f) + u * (a + .5f), u, .9f, .1f, cWht);
                        if (Geo.TH(p.x, p.y, 991) > .68f) continue; int dir = Geo.TH(p.x, p.y, 992) < .85f ? -k : k; ParkedCar(x, p.x, p.y, u.x * dir, u.y * dir, 5);
                    }
                }
            }
        }

        static void ZoneNames(Ctx x, System.Func<Vector2, bool> mine)
        {
            foreach (var d in StreetZone.Dirs)
            {
                var S = StreetZone.Streets[d.st]; if (!StreetZone.Nodes[d.a].Main && StreetZone.Nodes[d.a].through == d.st) continue; var cum = StreetZone.Cum(d.c); float L = cum[cum.Length - 1];
                for (float s = 13; s < Mathf.Min(30, L - 8); s += 1.5f)
                {
                    var c = StreetZone.At(d.c, cum, s, out var u); var n = new Vector2(-u.y, u.x); var e = c + n * S.hw; if (Mathf.Abs(StreetZone.Asphalt(e.x, e.y)) > .12f) continue; var F = new Fr(e.x, e.y, u.x, u.y, n.x, n.y); var q = F.P(0, 2.75f);
                    if (!mine(q)) break; if (Blocked(x, q, 1) || StreetZone.Asphalt(q.x, q.y) < 2.4f) continue; NamePlate(x, F.At(0, 2.75f), S.name.ToUpperInvariant()); break;
                }
            }
        }

        static readonly Color cStock = Ct.Hex(0x94805f);
        /// <summary>Bölgedeki 1930'lar ikiz evi yerine, aynı tabanda (2 × 5,6 × 8,4 m) üç katlı iki ev; ön cephesi gerçek sokağa döner (Arch).
        /// Rng tam SemiPair kadar ve aynı sırayla tüketilir: bloğun öteki binaları yerinde kalır.</summary>
        static void ZonePair(Ctx x, Frame F, float u0, float back, List<Vector4> tr)
        {
            float vb = VB, um = u0 + HW, u1 = u0 + PW; if (back > vb + 1) { F.Box(x.S, um - .1f, vb, um + .1f, back, .3f, 1.9f, cStock); x.cols.Add(F.Col(um - .1f, vb, um + .1f, back, 1.9f)); }
            x.r.Pick(SEMI_BRICK); x.r.Pick(SEMI_RENDER); x.r.Pick(SEMI_ROOF); int style = x.R() < .22f ? 1 : x.R() < .2f ? 2 : 0; x.R();
            for (int h = 0; h < 2; h++)
            {
                float a = h == 0 ? u0 : um, b = h == 0 ? um : u1, gm = (a + b) / 2; if (style != 1 && h == 1 && x.R() < .3f) x.r.Pick(SEMI_RENDER); x.r.Pick(SEMI_DOOR);
                if (back - vb > 6 && x.R() < .35f) { } else if (back - vb > 4 && x.R() < .55f) { var q = F.P(gm + (x.R() - .5f) * 2, vb + 2 + x.R() * Mathf.Max(0, back - vb - 4)); tr.Add(new Vector4(q.x, .25f, q.y, .6f + x.R() * .35f)); }
                var m = F.P(gm, (FG + vb) / 2); const float H = 9.85f; var o = F.Col(a, FG, b, vb, H); x.cols.Add(o); AddB(x, m.x, m.y, HW, HD, Mathf.Atan2(-F.t.y, F.t.x), H, o);
            }
        }
        static readonly Color cSett = Mt(Ct.Hex(0x9a958e), FacGeo.BRICK), cChan = Mt(Ct.Hex(0x716d69), FacGeo.BRICK), cYork = Ct.Hex(0xc9bfa9);
        /// <summary>Parke taşı (22 × 12 cm): tuğla örgüsü yere yatırılır.</summary>
        static void Setts(Fr F, float u0, float u1, float v0, float v1, float y, Color c, float seed)
        {
            const float K = .6f; Vector4 T(float u, float v) => new Vector4(v, u * K, seed);   // sıralar sokağa dik
            Vector3 A = F.P3(u0, v0, y), B_ = F.P3(u1, v0, y), C = F.P3(u1, v1, y), D = F.P3(u0, v1, y); facS.Q(A, B_, C, D, Vector3.up, c, T(u0, v0), T(u1, v0), T(u1, v1), T(u0, v1), default);
        }
        /// <summary>Mews: ortasında oluklu parke taşı zemin, ağzında taş kemer ve ad levhası, duvar lambaları, saksılar; araç girmesin diye baba yok, sokak kaldırımdan açılır.</summary>
        static void ZoneMews(Ctx x, StreetZone.Lane w, System.Func<Vector2, bool> mine)
        {
            var d = w.b - w.a; float L = d.magnitude; d /= L; var F = new Fr(w.a.x, w.a.y, d.x, d.y, -d.y, d.x); float sd = Geo.TH(w.a.x, w.a.y, 971);
            for (float u = 0; u < L; u += 4)
            {
                float e = Mathf.Min(u + 4, L); if (!mine(F.P((u + e) / 2, 0))) continue;
                Setts(F, u, e, -w.hw - .4f, -.22f, .268f, cSett, sd); Setts(F, u, e, .22f, w.hw + .4f, .268f, cSett, sd); Setts(F, u, e, -.22f, .22f, .262f, cChan, sd);
            }
            const float AU = 4.6f; var q = F.P(AU, 0);
            if (mine(q))
            {   // kemer: iki ayak, basık yay, korniş
                var c = Ct.Hex(0xe6dfcf); var dk = Mul(c, .86f); float r = w.hw - .1f;
                foreach (int s in new[] { -1, 1 }) { F.Box(x.pr, AU - .32f, AU + .32f, s * (r + .02f), s * (r + .56f), .25f, 4.05f, c); F.Box(x.pr, AU - .38f, AU + .38f, s * (r - .04f), s * (r + .62f), .25f, .6f, dk); F.Box(x.pr, AU - .38f, AU + .38f, s * (r - .04f), s * (r + .62f), 2.95f, 3.1f, dk); x.cols.Add(F.Hit(AU - .32f, AU + .32f, s * (r + .02f), s * (r + .56f), 4.2f)); }
                float Y(float v) => 3.1f + .72f * Mathf.Sqrt(Mathf.Max(0, 1 - v * v / r / r)); const int N_ = 16;
                for (int k = 0; k < N_; k++)
                {   // ön, arka ve alt yüz: düzgün eğri
                    float v0 = -r * Mathf.Cos(Mathf.PI * k / N_), v1 = -r * Mathf.Cos(Mathf.PI * (k + 1) / N_); float y0 = Y(v0), y1 = Y(v1); const float D = .28f;
                    x.pr.QuadAuto(F.P3(AU - D, v0, y0), F.P3(AU - D, v1, y1), F.P3(AU - D, v1, 4.06f), F.P3(AU - D, v0, 4.06f), c); x.pr.QuadAuto(F.P3(AU + D, v1, y1), F.P3(AU + D, v0, y0), F.P3(AU + D, v0, 4.06f), F.P3(AU + D, v1, 4.06f), c); x.pr.QuadAuto(F.P3(AU + D, v0, y0), F.P3(AU + D, v1, y1), F.P3(AU - D, v1, y1), F.P3(AU - D, v0, y0), dk);
                }
                F.Box(x.pr, AU - .42f, AU + .42f, -r - .7f, r + .7f, 4.05f, 4.24f, dk); F.Box(x.pr, AU - .3f, AU + .3f, -r - .6f, r + .6f, 4.24f, 4.6f, c); F.Box(x.pr, AU - .4f, AU + .4f, -r - .7f, r + .7f, 4.6f, 4.7f, dk);
                Txt(x, w.name.ToUpperInvariant(), F.P3(AU - .31f, 0, 4.42f), new Vector2(-d.x, -d.y), 2.6f, .2f, Hx(0x1b1c1f));
            }
            int n = 0; for (float u = 9.5f; u < L - 2; u += 5.6f, n++)
            {
                int s = n % 2 == 0 ? 1 : -1; var W = new Fr(F.P(u, s * (w.hw + .02f)).x, F.P(u, s * (w.hw + .02f)).y, d.x, d.y, -d.y * s, d.x * s); if (!mine(new Vector2(W.ox, W.oz)) || Blocked(x, W.P(0, -.35f), .3f)) continue;
                if (n % 3 == 1) LampPost(x, new Vector3(W.P(0, -.3f).x, .25f, W.P(0, -.3f).y), true); else Planter(x, W.At(0, -.2f));
            }
        }
        /// <summary>Mews evinin zemin katı: ahır/araba kapısı (iki kanat, üstte cam bölme) ve taş lento.</summary>
        static void MewsDoor(Ctx x, Fr F, float w, float cx, float cz)
        {
            bool right = Geo.TH(cx, cz, 901) < .5f; float c = right ? w * .73f : w * .27f, hw = 1.16f; var g = x.pd; var col = Ct.Hex(DOORC[(int)(Geo.TH(cx, cz, 972) * DOORC.Length)]); var dk = Mul(col, .72f);
            F.Box(g, c - hw - .16f, c + hw + .16f, -.1f, .05f, .25f, 2.95f, Hx(0xe4dfd2)); F.Box(g, c - hw - .3f, c + hw + .3f, -.15f, .05f, 2.95f, 3.2f, Hx(0xcfc7b5));
            foreach (int s in new[] { -1, 1 })
            {
                float a = s < 0 ? c - hw : c + .015f, b = s < 0 ? c - .015f : c + hw; F.Bar(g, a, b, -.13f, -.09f, .29f, 2.86f, col);
                for (int k = 0; k < 4; k++) F.Front(g, a + .07f + k * .265f, a + .3f + k * .265f, -.134f, 2.2f, 2.72f, Hx(0x2c3942, .92f));
                F.Front(g, a + .08f, b - .08f, -.134f, 1.3f, 2.08f, dk); F.Front(g, a + .08f, b - .08f, -.134f, .42f, 1.18f, dk);
            }
        }

        /// <summary>Çitli bahçe meydanı: York taşı çevre yolu, mızraklı demir parmaklık ve çit, çimde çapraz yollar, tarh, bank, çınarlar; iki uçtan girilir.</summary>
        static void ZoneGarden(Ctx x, StreetZone.Square Q, System.Func<Vector2, bool> mine)
        {
            var G = Q.r; float cx = (G.x + G.z) / 2, cz = (G.y + G.w) / 2, hw = (G.z - G.x) / 2, hd = (G.w - G.y) / 2; if (!mine(new Vector2(cx, cz))) return; float R = StreetZone.RING, sd = Geo.TH(cx, cz, 973);
            { float lx = Q.link.z - Q.link.x, ll = Mathf.Abs(lx), s = Mathf.Sign(lx); x.S.Box(Mathf.Min(Q.link.x, Q.link.z), .25f, Q.link.y - 1.3f, Mathf.Max(Q.link.x, Q.link.z), .262f, Q.link.y + 1.3f, cYork); }
            x.S.Box(G.x - R, .25f, G.y - R, G.z + R, .262f, G.y, cYork); x.S.Box(G.x - R, .25f, G.w, G.z + R, .262f, G.w + R, cYork); x.S.Box(G.x - R, .25f, G.y, G.x, .262f, G.w, cYork); x.S.Box(G.z, .25f, G.y, G.z + R, .262f, G.w, cYork);
            x.S.Box(G.x, .245f, G.y, G.z, .29f, G.w, cLawn); x.S.Box(G.x, .28f, cz - .8f, G.z, .302f, cz + .8f, cPave); CylC(x.S, cx, .29f, cz, 2.4f, .06f, 2.4f, cPave, 20);
            // taş kaide + parmaklık; kapılar doğu ve batı uçta
            var iron = Color.white; iron = fIron; void Fence(Fr F, float len, float gap)
            {
                void Run(float a, float b) { F.Box(x.S, a, b, -.14f, .14f, .25f, .5f, Ct.Hex(0xb9b2a4)); x.det.Add(t => Rail(t.r, F, a, b, 0, .5f, 1.15f, iron, 1)); x.cols.Add(F.Hit(a, b, -.14f, .14f, 1.65f)); }
                if (gap <= 0) { Run(0, len); return; } Run(0, len / 2 - gap); Run(len / 2 + gap, len); foreach (int s in new[] { -1, 1 }) { F.Box(x.pr, len / 2 + s * gap - .17f, len / 2 + s * gap + .17f, -.17f, .17f, .25f, 1.95f, Ct.Hex(0xcfc6b4)); F.Box(x.pr, len / 2 + s * gap - .23f, len / 2 + s * gap + .23f, -.23f, .23f, 1.95f, 2.08f, Ct.Hex(0xb9b2a4)); }
            }
            Fence(new Fr(G.x, G.y, 1, 0, 0, 1), 2 * hw, 0); Fence(new Fr(G.x, G.w, 1, 0, 0, -1), 2 * hw, 0); Fence(new Fr(G.x, G.y, 0, 1, 1, 0), 2 * hd, 1); Fence(new Fr(G.z, G.y, 0, 1, -1, 0), 2 * hd, 1);
            foreach (int t in new[] { -1, 1 })
            {
                float b = cz + t * (hd - .75f); Hedge(x, G.x + .4f, b - .35f, G.z - .4f, b + .35f, .95f);
                foreach (int s in new[] { -1, 1 })
                {
                    SolidTree(x, cx + s * hw * .62f, .29f, cz + t * hd * .52f, 1.05f + .15f * s * t); Bed(x, cx + s * hw * .32f, cz + t * hd * .5f, 0, 2.2f, 1.5f, s + t + 3);
                    Bench2(x, new Fr(cx + s * hw * .5f, cz + t * 1.25f, 1, 0, 0, t));
                }
            }
            NamePlate(x, new Fr(cx, G.y - .5f, 1, 0, 0, 1), Q.name.ToUpperInvariant());
            foreach (int s in new[] { -1, 1 }) LampPost(x, new Vector3(cx + s * (hw + R - .5f), .25f, cz + s * (hd + R - .5f)), true);
        }
    }
}
