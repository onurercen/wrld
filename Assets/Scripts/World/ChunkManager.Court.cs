using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Avlular (Unity'ye özel): dört yanı binayla çevrili bloğun ortası gerçek bir avlu olur; bir binanın altındaki kemerli geçitten yürünerek girilir.
    /// Kararlar blok ve konum karmasından (Geo.TH); bloğun Rng'si, parseller ve bina ölçüleri değişmez. Kapatma: -eskiavlu.
    /// </summary>
    public partial class ChunkManager
    {
        public static bool CourtsOn = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-eskiavlu") < 0;
        const int CT_RECT = 0, CT_SPLIT = 1, CT_U = 2, CT_L = 3, CT_ORG = 4;
        public const float GATER = 1.5f; const float GRISE = .6f, CMIN = 6;   // geçidin yarı genişliği, yay yüksekliği; avlunun en dar yeri
        class Court
        {
            public int i, j, gs, kind, surf, mot, q; public float ins, gt, H, x0, z0, x1, z1; public Vector2 lot; public bool hasLot, glaze; public System.Action old; public Bld gate;
            public readonly List<Bld> wings = new List<Bld>(), around = new List<Bld>(); public readonly List<Vector4> free = new List<Vector4>(); public readonly List<Vector4> lanes = new List<Vector4>(); public readonly List<Vector2> doors = new List<Vector2>();
            public float R(int k) => Geo.TH(i * 64, j * 64, 1401 + k);
        }

        /// <summary>Yerleşimden önce: bu blokta avlu olacak mı, geçit hangi sokakta aranacak. ins: sıra evlerin derinliği.</summary>
        static void CourtPlan(Ctx x, float d, float ins)
        {
            if (!CourtsOn || Geo.Cuts != null || Geo.Zone != null) return; float S = x.A - 2 * ins; if (S < 14) return; int q = Quarter(x.i, x.j);
            var c = new Court { i = x.i, j = x.j, q = q, ins = ins, x0 = x.ax + ins, z0 = x.az + ins, x1 = x.ax + x.A - ins, z1 = x.az + x.A - ins };
            float p = q == Q_WEST || q == Q_SOHO ? .95f : q == Q_CITY ? .9f : q == Q_RIVER ? .8f : d > .42f ? .6f : .4f; if (c.R(0) > p) return;
            var open = RoadSides(x.i, x.j); int s0 = (int)(c.R(1) * 3.99f); c.gs = -1; for (int k = 0; k < 4 && c.gs < 0; k++) if (open[(s0 + k) & 3]) c.gs = (s0 + k) & 3; if (c.gs < 0) return;
            c.gt = ins + S * (.08f + .4f * c.R(2)); x.ct = c;
        }
        /// <summary>Geçidin açılacağı parsel mi (dükkân konmaz). s0: kenar boyunca blok köşesinden uzaklık.</summary>
        static bool CourtLot(Ctx x, int side, float s0, float wd)
        {
            var c = x.ct; if (c == null || c.hasLot || side != c.gs || wd < 6.2f || s0 < c.ins - .05f || s0 + wd > x.A - c.ins + .05f || s0 + wd < c.gt) return false;
            float m = s0 + wd / 2, h = c.ins / 2; c.lot = side == 0 ? new Vector2(x.ax + m, x.az + h) : side == 1 ? new Vector2(x.ax + m, x.az + x.A - h) : side == 2 ? new Vector2(x.ax + h, x.az + m) : new Vector2(x.ax + x.A - h, x.az + m); return c.hasLot = true;
        }

        // =====================================================================
        //  bina türleri belli olunca: geçit binası, avlunun planı
        // =====================================================================
        static void CourtMark(Ctx x, List<Bld> L)
        {
            var c = x.ct; var hs = new List<float>(); bool In(Vector2 p) => p.x > c.x0 && p.x < c.x1 && p.y > c.z0 && p.y < c.z1;
            foreach (var b in L) foreach (var f in b.f) if (f.kind == 2 && In(f.F.P(f.len / 2, -1))) { b.ct = true; }
            foreach (var b in L) if (b.ct) { c.around.Add(b); hs.Add(b.n * 3.25f + .25f); }
            void No() { x.ct = null; foreach (var b in L) b.ct = false; c.old?.Invoke(); }   // girilemeyen avlu yapılmaz: eski bahçe kalır
            if (hs.Count < 4) { No(); return; }
            hs.Sort(); c.H = hs[hs.Count / 2]; var open = RoadSides(x.i, x.j);
            // geçit: dükkânsız, iki yüzü açık bina; kapısına ve kaldırımdaki eşyaya gelmeyen yer
            float best = 1e9f; int bq = 0; float bu = 0;
            foreach (var b in L)
            {
                if (!b.ct || b.tower || b.plainFront || b.free || b.n < 2) continue;
                for (int q = 0; q < 4; q++)
                {
                    var f = b.f[q]; if (f.kind != 1 || f.shop || b.f[q ^ 1].kind != 2 || f.len < 5.4f) continue; int side = Mathf.Abs(f.F.vx) > Mathf.Abs(f.F.vz) ? (f.F.vx > 0 ? 2 : 3) : f.F.vz > 0 ? 0 : 1; if (!open[side]) continue;
                    float D = b.f[q < 2 ? 2 : 0].len, basep = c.hasLot && Hypot(b.cx - c.lot.x, b.cz - c.lot.y) < 1 ? 0 : 20; if (b.cw > 0) basep += 8; if (b.step > 0) basep += 6;
                    for (float u = GATER + .55f; u <= f.len - GATER - .55f; u += .15f)
                    {
                        var m = f.F.P(u, D + 1); if (!In(m)) continue; float s = basep + Mathf.Abs(u - f.len / 2) * .2f;
                        foreach (var o in x.cols) { if (o.h > 6) continue; for (float v = -.3f; v > -2.3f; v -= .5f) { var p = f.F.P(u, v); if (o.Contains(p.x, p.y, .5f)) { s += 2; break; } } }
                        if (s < best) { best = s; c.gate = b; bq = q; bu = u; }
                    }
                }
            }
            if (c.gate == null) { No(); return; }
            var G = c.gate; G.gq = bq; G.gu = bu; G.noProj = true; G.step = 0; G.cw = 0; G.noDoor = Mathf.Abs(DoorU(G, bq) - bu) < GATER + (G.st >= STON ? 1.25f : .85f);

            // plan: en dar yer CMIN ve çevre yüksekliğinin yarısından az olamaz
            float S = c.x1 - c.x0, need = Mathf.Max(CMIN, c.H / 2), r = c.R(3); bool sp = (S - 5) / 2 >= need, uu = S - 9.2f >= Mathf.Max(8, need), ll = S * .56f >= need;
            float ws = c.q == Q_CITY ? .45f : c.q == Q_SOHO ? .3f : .2f, wu = c.q == Q_WEST || c.q == Q_NONE ? .3f : .2f, wl = c.q == Q_SOHO ? .4f : .22f;
            c.kind = r < ws ? (sp ? CT_SPLIT : ll ? CT_L : CT_RECT) : r < ws + wu ? (uu ? CT_U : CT_RECT) : r < ws + wu + wl ? (ll ? CT_L : CT_RECT) : CT_RECT;
            c.surf = c.R(4) < (c.q == Q_SOHO ? .7f : c.q == Q_CITY ? .35f : .25f) ? 1 : c.R(4) > .88f ? 2 : 0; c.mot = (int)(c.R(5) * 3.99f); c.glaze = c.q == Q_CITY && c.R(6) < .5f || c.q == Q_SOHO && c.R(6) < .25f;
            Palette(G); CourtWings(x, c);
            foreach (var b in c.around) if (b.step < 0) foreach (var w in c.wings) if (Col.ObbHit(Col.OBB(b.cx, b.cz, b.w / 2, b.d / 2, b.a, 1), w.col, .1f)) { b.step = 0; break; }   // kanadın yaslandığı arka duvar düz kalır
        }
        /// <summary>Ana kapının ekseni (Facade'daki kuralın aynısı); kapı yoksa uzak bir değer.</summary>
        static float DoorU(Bld b, int q)
        {
            var f = b.f[q]; if (!f.main || f.shop) return -99; var S = STY[b.st]; int nb = Mathf.Max(1, JsRound(f.len / (S.bay * (.94f + .14f * Geo.TH(b.cx, b.cz, 901))))); float H1 = Geo.TH(b.cx + q * 5.1f, b.cz, 901);
            int kd = nb < 3 ? (H1 < .5f ? 0 : nb - 1) : b.st >= STON ? nb / 2 : H1 < .4f ? 0 : H1 < .8f ? nb - 1 : nb / 2; return f.len / nb * (kd + .5f);
        }

        /// <summary>Alçak iç kanatlar: a = 0, u = +x, v = +z. Yüz sırası: 0 −z, 1 +z, 2 −x, 3 +x. abut: yaslandığı yüzler.</summary>
        static Bld CourtWing(Ctx x, Court c, float x0, float z0, float x1, float z1, int abut, int n)
        {
            var b = new Bld { cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, w = x1 - x0, d = z1 - z0, n = n, st = Mathf.Min(c.gate.st, WARE), noProj = true, upper = false, ct = true, front = 0 }; b.seed = Geo.TH(b.cx, b.cz, 840); b.h = n * 3.2f + .25f;
            Frames(b, null); for (int q = 0; q < 4; q++) b.f[q].kind = (abut >> q & 1) != 0 ? 0 : 2; Palette(b); b.wall = Mx(CourtWall(c, c.gate), .97f); Floors(b, false); b.col = Col.AABB(x0, z0, x1, z1, b.Top); c.wings.Add(b); return b;
        }
        static void CourtWings(Ctx x, Court c)
        {
            float mn = 99; foreach (var b in c.around) mn = Mathf.Min(mn, b.n); int n = mn >= 4 && c.R(7) < .5f ? 3 : mn >= 3 ? 2 : 1; var g = c.gate; var gp = g.f[g.gq].F.P(g.gu, 0); bool ax = c.gs < 2 || Mathf.Abs(g.f[g.gq].F.vz) > .5f; if (Mathf.Abs(g.f[g.gq].F.vx) > .5f) ax = false;
            float X0 = c.x0, X1 = c.x1, Z0 = c.z0, Z1 = c.z1, xm = (X0 + X1) / 2, zm = (Z0 + Z1) / 2, S = X1 - X0; bool near0 = ax ? gp.y < zm : gp.x < xm;   // geçit −z / −x yanında mı
            c.free.Clear(); void Free(float a, float b, float e, float f) => c.free.Add(new Vector4(a, b, e, f));
            switch (c.kind)
            {
                case CT_SPLIT:
                    {   // geçide paralel alçak kanat: iki dar uzun avlu, arada ikinci geçit; tam ortada değil
                        float need = Mathf.Max(CMIN, c.H / 2), sl = Mathf.Max(0, (S - 5) / 2 - need), o = (c.R(8) - .5f) * 2 * Mathf.Min(sl, 2); Bld w;
                        if (ax) { float a = zm - 2.5f + o; w = CourtWing(x, c, X0, a, X1, a + 5, 12, Mathf.Min(n, 2)); Free(X0, Z0, X1, a); Free(X0, a + 5, X1, Z1); w.gq = 0; w.gu = Mathf.Clamp(gp.x - X0, 2.4f, S - 2.4f); }
                        else { float a = xm - 2.5f + o; w = CourtWing(x, c, a, Z0, a + 5, Z1, 3, Mathf.Min(n, 2)); Free(X0, Z0, a, Z1); Free(a + 5, Z0, X1, Z1); w.gq = 2; w.gu = Mathf.Clamp(gp.y - Z0, 2.4f, S - 2.4f); }
                        break;
                    }
                case CT_U:
                    {   // iki yan kanat: geçidin karşısındaki binayla U; kolları eşit değil
                        float l0 = S * (.55f + .12f * c.R(8)), l1 = S * (.45f + .2f * c.R(9)); const float D = 4.6f;
                        if (ax) { if (near0) { CourtWing(x, c, X0, Z1 - l0, X0 + D, Z1, 2 | 4, n); CourtWing(x, c, X1 - D, Z1 - l1, X1, Z1, 2 | 8, n); } else { CourtWing(x, c, X0, Z0, X0 + D, Z0 + l0, 1 | 4, n); CourtWing(x, c, X1 - D, Z0, X1, Z0 + l1, 1 | 8, n); } Free(X0 + D, Z0, X1 - D, Z1); }
                        else { if (near0) { CourtWing(x, c, X1 - l0, Z0, X1, Z0 + D, 1 | 8, n); CourtWing(x, c, X1 - l1, Z1 - D, X1, Z1, 2 | 8, n); } else { CourtWing(x, c, X0, Z0, X0 + l0, Z0 + D, 1 | 4, n); CourtWing(x, c, X0, Z1 - D, X0 + l1, Z1, 2 | 4, n); } Free(X0, Z0 + D, X1, Z1 - D); }
                        break;
                    }
                case CT_L:
                    {   // geçide uzak köşede tek kanat: L planlı avlu
                        float a = S * (.34f + .1f * c.R(8)), b = S * (.34f + .1f * c.R(9)); bool hx = ax ? gp.x < xm : near0, hz = ax ? near0 : gp.y < zm;   // hx: kanat +x yanında
                        float wx0 = hx ? X1 - a : X0, wz0 = hz ? Z1 - b : Z0; CourtWing(x, c, wx0, wz0, wx0 + a, wz0 + b, (hx ? 8 : 4) | (hz ? 2 : 1), n); float cx0 = hx ? X0 : X0 + a, cz0 = hz ? Z0 : Z0 + b; Free(cx0, Z0, cx0 + S - a, Z1); Free(hx ? X1 - a : X0, cz0, hx ? X1 : X0 + a, cz0 + S - b); break;
                    }
                default: Free(X0, Z0, X1, Z1); break;
            }
        }

        // =====================================================================
        //  avluya bakan cephe
        // =====================================================================
        static Color CourtWall(Court c, Bld b) => c.glaze ? Mt(Mul(Ct.Hex(0xd3d0c4), .95f + .08f * b.seed), FacGeo.BRICK) : b.st == STUC || b.st == STON || b.st == OFFI ? Mt(Ct.Hex(WALLC[GEOR][(int)(b.seed * 5)]), FacGeo.BRICK) : Mx(b.wall, .95f);
        static bool CourtDoor(Bld b, Fr F, int nb, int k, int q) => k == (int)(Geo.TH(F.ox, F.oz, 1420 + q) * nb * .999f);
        static bool GateBay(Bld b, int q, float uc, float w) => (b.gq == q || b.gq >= 0 && (b.gq ^ 1) == q) && Mathf.Abs(uc - b.gu) < w / 2 + GATER + .32f;
        static void CourtFace(Dt t, Court c, Bld b, BFace f, int q)
        {
            var g = t.g; var F = f.F; float L = f.len, sd = b.seed; var wc = CourtWall(c, b); var S = STY[b.st]; int nb = Mathf.Max(1, JsRound(L / 3)); float st = L / nb; var tr = Mt(Mul(fTrimS, .92f), FacGeo.STONE); var ar = Mt(Color.Lerp(wc, Ct.Hex(0xa3593f), c.glaze ? .15f : .5f), FacGeo.BRICK);
            if (!t.near) FW(g, F, 0, L, 0, b.yb, b.Top, wc, sd);
            for (int fl = 0; fl < b.n; fl++)
            {
                float ya = b.fy[fl], yc = b.fy[fl + 1]; ops.Clear();
                for (int k = 0; k < nb; k++)
                {
                    float r = Geo.TH(F.ox + k * 1.7f, F.oz, 860 + q), uc = st * (k + .5f), id = Geo.TH(F.ox + k * 1.7f, F.oz + fl * 2.3f, 864 + q); bool door = fl == 0 && b.yb < 1 && CourtDoor(b, F, nb, k, q), small = r < .22f && !door;
                    float w = door ? 1.06f : small ? .72f : b.st >= WARE ? 1.7f : 1.12f; w = Mathf.Min(w, st - .5f); if (w < .5f || fl == 0 && GateBay(b, q, uc, w)) continue;
                    var o = new Op { u0 = uc - w / 2, u1 = uc + w / 2, y0 = door ? ya + .16f : ya + (small ? 1.35f : .82f), y1 = door ? Mathf.Min(yc - .4f, ya + 2.75f) : yc - .48f, id = id, fr = door ? b.door : b.st <= MANS ? Ct.Hex(0xe3e0d6) : b.frame, type = door ? (b.st == VICT ? 7 : 8) : small ? 0 : r < .5f ? S.sash2 : S.sash, deco = door ? 2 : 0 };
                    if (o.y1 - o.y0 < .7f || CourtHid(c, b, F, uc, w, o.y0)) continue; ops.Add(o);
                }
                Strip(t, F, L, ya, yc, ops, wc, wc, sd, .16f);
                if (!t.near) continue;
                foreach (var o in ops)
                {
                    FW(g, F, o.u0 - .1f, o.u1 + .1f, -.012f, o.y1, o.y1 + .24f, ar, sd + .31f); if (o.deco != 2) { FB(g, F, o.u0 - .08f, o.u1 + .08f, -.09f, 0, o.y0 - .1f, o.y0, tr, sd, 27); continue; }
                    FB(g, F, o.u0 - .3f, o.u1 + .3f, -.42f, 0, ya, o.y0, tr, sd, 15); FB(g, F, o.u0 - .14f, o.u0, -.05f, 0, o.y0, o.y1, tr, sd, 7); FB(g, F, o.u1, o.u1 + .14f, -.05f, 0, o.y0, o.y1, tr, sd, 7); FB(g, F, o.u0 - .24f, o.u1 + .24f, -.38f, 0, o.y1 + .02f, o.y1 + .12f, Mt(fLead, FacGeo.METAL), sd);   // eşik, söve, kurşun örtülü küçük saçak
                }
            }
        }
        /// <summary>Pencere, avludaki bir kanadın (ya da çatısının) arkasında mı kalıyor.</summary>
        static bool CourtHid(Court c, Bld b, Fr F, float uc, float w, float y0)
        { foreach (var o in c.wings) { if (o == b || y0 > o.Top + Mathf.Min(o.w, o.d) * .3f + .15f) continue; foreach (int e in new[] { -1, 0, 1 }) { var p = F.P(uc + e * (w / 2 + .18f), -.4f); if (o.col.Contains(p.x, p.y, 0)) return true; } } return false; }
        /// <summary>Cepheyi ekle (sokak, avlu ya da eski sade arka duvar); geçit varsa kemerini oy.</summary>
        static bool CourtSkin(Ctx x, Bld b, BFace f, int q, bool street)
        {
            var c = x.ct; if (c == null || !(b.ct && (f.kind == 2 && f.len >= 2.4f && b.cw == 0 || b.gq == q))) return false; bool hole = b.gq >= 0 && (b.gq == q || (b.gq ^ 1) == q);
            x.det.Add(t => { int m0 = t.g.Mark, m1 = t.r.Mark, m2 = t.p?.Mark ?? 0, m3 = t.lf?.Mark ?? 0; if (street) Facade(t, b, b.f[q], q); else CourtFace(t, c, b, b.f[q], q); if (hole) foreach (var pl in GatePlanes(b, q)) { t.g.Sub(m0, pl); t.r.Sub(m1, pl); t.p?.Sub(m2, pl); t.lf?.Sub(m3, pl); } });
            return true;
        }

        // =====================================================================
        //  geçit
        // =====================================================================
        const int GSEG = 10; static float GateRise(Bld b) => b.fy[1] - .46f - GRISE - b.yb < 2.05f ? .34f : GRISE; static float GateSpring(Bld b) => Mathf.Min(b.fy[1] - .46f - GateRise(b), b.yb + 3.1f);
        static float GateY(Bld b, float du) => GateSpring(b) + GateRise(b) * Mathf.Sqrt(Mathf.Max(0, 1 - du * du / GATER / GATER));
        static float GateU(int k) => -GATER * Mathf.Cos(Mathf.PI * k / GSEG);
        /// <summary>Kemer boşluğu: yay boyunca düşey dilimler; cephenin önündeki çıkıntılar da kesilir.</summary>
        static IEnumerable<Vector4[]> GatePlanes(Bld b, int q)
        {
            var F = b.f[q].F; Vector4 Pl(float a, float y, float v, float w) => new Vector4(F.ux * a + F.vx * v, y, F.uz * a + F.vz * v, w - a * (F.ox * F.ux + F.oz * F.uz) - v * (F.ox * F.vx + F.oz * F.vz));   // a·u + y·yü + v·vü + w
            for (int k = 0; k < GSEG; k++)
            { float u0 = GateU(k), u1 = GateU(k + 1), y0 = GateY(b, u0), y1 = GateY(b, u1), m = (y1 - y0) / (u1 - u0); u0 += b.gu; u1 += b.gu; yield return new[] { Pl(1, 0, 0, -u0), Pl(-1, 0, 0, u1), Pl(m, -1, 0, y0 - m * u0), Pl(0, 1, 0, -.2f), Pl(0, 0, 1, 2.6f), Pl(0, 0, -1, .6f) }; }
        }
        static void GateBuild(Ctx x, Court c, Bld b, bool street)
        {
            int q = b.gq; var F = b.f[q].F; var R = b.f[q ^ 1].F; float D = b.f[q < 2 ? 2 : 0].len, L = b.f[q].len, u = b.gu, a = u - GATER, e = u + GATER, sp = GateSpring(b), gr = GateRise(b), cr = sp + gr, sd = b.seed; var fs = facS;
            // çarpışma: iki yan gövde yerde katı; geçidin üstü (b.col) yalnız ışık haritası, harita ve kamera için
            int at = x.cols.IndexOf(b.col); b.col.lo = cr; if (at < 0) x.cols.Add(b.col); foreach (var (p0, p1) in new[] { (0f, a), (e, L) }) x.cols.Add(F.Hit(p0, p1, 0, D, b.Top));
            foreach (var (p0, p1) in new[] { (0f, a), (e, L) }) { var m = F.P((p0 + p1) / 2, D / 2); x.solid.Add(new Occlusion.Box { cx = m.x, cz = -m.y, c = Mathf.Cos(F.Ang), s = Mathf.Sin(F.Ang), hw = (p1 - p0) / 2, hd = D / 2, top = b.Top - .05f }); }
            // iç: duvarlar, tonoz, taş döşeme
            bool tile = sd < .4f; var wl = tile ? Mt(Ct.Hex(0xcfccbf), FacGeo.BRICK) : Mt(Ct.Hex(0xb9ab93), FacGeo.BRICK); var ce = Mt(Ct.Hex(0xc4beb0), FacGeo.RENDER); var low = Mt(Ct.Hex(tile ? 0x4a5a4e : 0x6b6259), FacGeo.BRICK);
            foreach (int s in new[] { -1, 1 }) { var W = Side(F, u + s * GATER, s); FW(fs, W, 0, D, 0, b.yb, b.yb + 1.25f, low, sd); FW(fs, W, 0, D, 0, b.yb + 1.25f, sp, wl, sd); FB(fs, W, .02f, D - .02f, -.04f, 0, b.yb + 1.2f, b.yb + 1.3f, Mt(Mul(fTrimS, .8f), FacGeo.STONE), sd, 25); }
            for (int k = 0; k < GSEG; k++)
            {
                float d0 = GateU(k), d1 = GateU(k + 1), y0 = GateY(b, d0), y1 = GateY(b, d1); var nn = new Vector3(-F.ux * (y1 - y0), 0, -F.uz * (y1 - y0)); nn = (new Vector3(F.ux, 0, F.uz) * (y1 - y0) + Vector3.down * (d1 - d0)).normalized;
                fs.Q(F.P3(u + d0, 0, y0), F.P3(u + d1, 0, y1), F.P3(u + d1, D, y1), F.P3(u + d0, D, y0), nn, ce, new Vector4(d0, 0, sd), new Vector4(d1, 0, sd), new Vector4(d1, D, sd), new Vector4(d0, D, sd), default);
                // taş kemer: ön ve arka yüzde çıkma halka
                foreach (var (G, first) in new[] { (F, true), (R, false) })
                {
                    if (!first && !street) { } var stn = Mt(Mul(b.st >= GEOR && b.st <= MANS ? (Color)b.trim : fTrimS, k % 2 == 0 ? .97f : .9f), FacGeo.STONE); const float W_ = .3f, O = -.09f; float K0 = (GATER + W_) / GATER; Vector3 P(float du, float y, float k1, float v) => G.P3(u + du * k1, v, k1 > 1 ? sp + (y - sp) * (gr + W_) / gr : y);
                    var n = new Vector3(-G.vx, 0, -G.vz); fs.Q(P(d0, y0, 1, O), P(d1, y1, 1, O), P(d1, y1, K0, O), P(d0, y0, K0, O), n, stn, new Vector4(d0, y0 + .3f, sd), new Vector4(d1, y1 + .3f, sd), new Vector4(d1 * K0, y1 + .6f, sd), new Vector4(d0 * K0, y0 + .6f, sd), default); fs.Q(P(d0, y0, 1, O), P(d1, y1, 1, O), P(d1, y1, 1, 0), P(d0, y0, 1, 0), nn, Mx(stn, .8f), default, default, default, default, default); fs.Q(P(d0, y0, K0, O), P(d1, y1, K0, O), P(d1, y1, K0, 0), P(d0, y0, K0, 0), -nn, stn, default, default, default, default, default);
                }
            }
            foreach (var G in new[] { F, R })
            {
                var stn = Mt(b.st >= GEOR && b.st <= MANS ? (Color)b.trim : fTrimS, FacGeo.STONE); foreach (int s in new[] { -1, 1 }) { float m = u + s * (GATER + .15f); FB(fs, G, m - .15f, m + .15f, -.09f, 0, b.yb, sp, stn, sd, 7); FB(fs, G, m - .2f, m + .2f, -.14f, 0, sp - .16f, sp + .02f, stn, sd); FB(fs, G, m - .19f, m + .19f, -.15f, 0, b.yb, b.yb + .4f, Mx(stn, .85f), sd, 15); }
                FB(fs, G, u - .15f, u + .15f, -.16f, 0, cr - .04f, cr + .36f, stn, sd);   // kilit taşı
            }
            Setts(F, a, u - .2f, -.02f, D + .02f, .268f, cSett, sd); Setts(F, u + .2f, e, -.02f, D + .02f, .268f, cSett, sd); Setts(F, u - .2f, u + .2f, -.02f, D + .02f, .262f, cChan, sd);
            // içerideki eşya: cephe süsleri geçide denk geldiyse kalkar
            x.ins.Prune((pr, w) => { if (w.y > cr + .3f) return false; float du = (w.x - F.ox) * F.ux + (w.z - F.oz) * F.uz, dv = (w.x - F.ox) * F.vx + (w.z - F.oz) * F.vz; return Mathf.Abs(du - u) < GATER + .3f && dv > -.4f && dv < D + .4f; });
            if (street)
            {   // geçidin önündeki kaldırım açık kalır: çöp kutusu, dolap, saksı kalkar (direk ve ağaç durur)
                bool Way(float wx, float wz) { float du = (wx - F.ox) * F.ux + (wz - F.oz) * F.uz, dv = (wx - F.ox) * F.vx + (wz - F.oz) * F.vz; return Mathf.Abs(du - u) < GATER + .45f && dv > -2.1f && dv < .1f; }
                x.cols.RemoveAll(o => !o.car && o.h < 3.2f && o.hw < 1.4f && Way(o.cx, o.cz)); x.ins.Prune((pr, w) => w.y < 1 && Way(w.x, w.z)); x.spots?.RemoveAll(s => Way(s.x, s.z));
            }
            // tavanda fener, gece ışığı
            { var p = F.P(u, D * .5f); x.pr.Tube(p.x, cr - .3f, p.y, .02f, .3f, pBlack, 4); x.bulb.Tube(p.x, cr - .58f, p.y, .1f, .26f, cLamp, 6, 1.25f); x.pr.Tube(p.x, cr - .33f, p.y, .16f, .07f, pBlack, 6, .3f); x.lamps?.Add(new Vector3(p.x, cr - .6f, p.y)); }
            c.lanes.Add(V4(F.P(u, -3), F.P(u, D + 3.2f))); if (!street) return;
            // araç girmesin: ortada tek baba (iki yanından 1,3 m geçilir); demir kapı kanatları duvara açık durur
            { var p = F.P(u, .45f); F.Cyl(x.pr, u, .45f, .25f, .11f, .1f, pBlack, 8); F.Cyl(x.pr, u, .45f, .35f, .075f, .66f, pBlack, 8, .85f); F.Cyl(x.pr, u, .45f, 1.01f, .095f, .05f, pBlack, 8); x.cols.Add(Col.Circle(p.x, p.y, .1f, 1.1f)); }
            float gh = Mathf.Min(sp - b.yb - .05f, 2.3f); foreach (int s in new[] { -1, 1 }) { var W = Side(F, u + s * (GATER - .07f), s); x.det.Add(t => Rail(t.r, W, .25f, .25f + GATER - .05f, 0, b.yb + .06f, gh, fIron, 1)); }
            // ad levhası
            string[] A = { "Bell", "Angel", "Crown", "Rose", "Lamb", "Star", "Swan", "Anchor", "Mitre", "Fountain", "Plough", "Saddlers", "Coopers", "Lantern", "Quill", "Falcon" }, B_ = { "Court", "Yard", "Court", "Place" };
            string nm = A[(int)(c.R(10) * 15.99f)] + " " + B_[(int)(c.R(11) * 3.99f)]; float su = u + GATER + 1.05f > L - .2f ? u - GATER - 1.05f : u + GATER + 1.05f; if (su > .6f && su < L - .6f) { var n = F.N(false, -1); FB(fs, F, su - .55f, su + .55f, -.03f, 0, b.yb + 2.42f, b.yb + 2.7f, Mt(Ct.Hex(0xece9df), FacGeo.METAL), sd); Txt(x, nm.ToUpperInvariant(), F.P3(su, -.036f, b.yb + 2.56f), n, .96f, .12f, Hx(0x1b1c1f)); }
        }
        static Vector4 V4(Vector2 a, Vector2 b) => new Vector4(a.x, a.y, b.x, b.y);

        // =====================================================================
        //  avlunun içi (binalar kesinleştikten sonra)
        // =====================================================================
        static void CourtBuild(Ctx x)
        {
            var c = x.ct; var g = x.S; foreach (var b in c.wings)
            {
                x.cols.Add(b.col); for (int q = 0; q < 4; q++) if (b.f[q].kind == 2 && !CourtSkin(x, b, b.f[q], q, false)) Rear(facS, b, b.f[q], q); CourtRoof(x, b); if (b.gq < 0) Solid(x, b, b.Top);
                x.ins.Prune((p, w) => w.y < b.Top + .5f && b.col.Contains(w.x, w.z, .1f));
            }
            GateBuild(x, c, c.gate, true); foreach (var b in c.wings) if (b.gq >= 0) GateBuild(x, c, b, false);
            foreach (var L in new[] { c.around, c.wings }) foreach (var b in L) for (int q = 0; q < 4; q++) { var f = b.f[q]; if (f.kind != 2 || f.len < 2.4f) continue; int nb = Mathf.Max(1, JsRound(f.len / 3)); for (int k = 0; k < nb; k++) if (CourtDoor(b, f.F, nb, k, q)) c.doors.Add(f.F.P(f.len / nb * (k + .5f), -.9f)); }
            // zemin: York taşı, parke taşı ya da tuğla; parkede duvar dibi taş yol
            float sd = c.R(12); if (c.surf == 0) g.Box(c.x0, .245f, c.z0, c.x1, .295f, c.z1, Mul(cYork, .94f + .1f * sd));
            else
            {
                var F = new Fr(c.x0, c.z0, 1, 0, 0, 1); float S = c.x1 - c.x0; Setts(F, 0, S, 0, S, .268f, c.surf == 1 ? cSett : Mt(Ct.Hex(0x8f5f49), FacGeo.BRICK), sd);
                foreach (var r in c.free) { const float P = 1.05f; g.Box(r.x, .245f, r.y, r.z, .29f, r.y + P, cYork); g.Box(r.x, .245f, r.w - P, r.z, .29f, r.w, cYork); g.Box(r.x, .245f, r.y + P, r.x + P, .29f, r.w - P, cYork); g.Box(r.z - P, .245f, r.y + P, r.z, .29f, r.w - P, cYork); }
            }
            for (int k = 0; k < c.free.Count; k++) CourtRoom(x, c, c.free[k], k);
        }
        static bool CourtOk(Ctx x, Court c, Vector2 p, float m)
        {
            foreach (var l in c.lanes) if (StreetZone.SegD(l, p.x, p.y) < m + 1.25f) return false; foreach (var d in c.doors) if (Hypot(d.x - p.x, d.y - p.y) < m + .75f) return false;
            foreach (var o in x.cols) if (o.Contains(p.x, p.y, m)) return false; return true;
        }
        /// <summary>Bir avlu parçasının düzeni: çim ve ağaç, taş meydan, çalışma avlusu; dar parçada duvar boyunca saksı sırası.</summary>
        static void CourtRoom(Ctx x, Court c, Vector4 r, int no)
        {
            float W = r.z - r.x, H = r.w - r.y, mn = Mathf.Min(W, H), mx = Mathf.Max(W, H), cx = (r.x + r.z) / 2, cz = (r.y + r.w) / 2, h = Geo.TH(cx, cz, 1430); int mot = (c.mot + no) % 4; bool wide = W >= H; if (mn < 5) return; if (c.kind == CT_L && no == 1) mot = 9;
            Fr At(Vector2 p, Vector2 to) { var v = (p - to).normalized; if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) v = new Vector2(Mathf.Sign(v.x), 0); else v = new Vector2(0, Mathf.Sign(v.y)); return new Fr(p.x, p.y, v.y, -v.x, v.x, v.y); }   // −v yönü 'to'ya bakar
            void Bench(Vector2 p) { if (CourtOk(x, c, p, .75f)) Bench2(x, At(p, new Vector2(cx, cz))); } void Pot(Vector2 p) { if (CourtOk(x, c, p, .55f)) Planter(x, At(p, new Vector2(cx, cz))); }
            var mid = new Vector2(cx, cz); if (mot == 9) { }
            else if (mn >= 11 && mot < 2)
            {   // bahçe: taş kenarlı çim, köşelerde çalı, bir-iki ağaç; ikiye bölünmüş çeşidi ortadan yol geçirir
                float m = 2.9f + .5f * h, X0 = r.x + m, X1 = r.z - m, Z0 = r.y + m, Z1 = r.w - m; var parts = new List<Vector4>(); if (mot == 0) parts.Add(new Vector4(X0, Z0, X1, Z1)); else if (wide) { parts.Add(new Vector4(X0, Z0, cx - .9f, Z1)); parts.Add(new Vector4(cx + .9f, Z0, X1, Z1)); } else { parts.Add(new Vector4(X0, Z0, X1, cz - .9f)); parts.Add(new Vector4(X0, cz + .9f, X1, Z1)); }
                foreach (var q in parts)
                {
                    x.S.Box(q.x - .16f, .245f, q.y - .16f, q.z + .16f, .37f, q.w + .16f, Mul(cStone, .92f)); x.S.Box(q.x, .3f, q.y, q.z, .385f, q.w, cLawn); float hq = Geo.TH(q.x, q.y, 1431), a = q.z - q.x, b = q.w - q.y;
                    var tp = new Vector2(q.x + a * (.35f + .3f * hq), q.y + b * (.65f - .3f * hq)); if (CourtOk(x, c, tp, .4f)) SolidTree(x, tp.x, .38f, tp.y, Mathf.Clamp(mn * .055f, .6f, .95f));
                    foreach (var (sx, sz) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) }) for (int k = 0; k < 3; k++) { float e = Geo.TH(q.x + sx + k, q.y + sz, 1432); x.T.Bush(q.x + (sx == 0 ? .5f + .5f * k * .8f : a - .5f - .4f * k), .55f + .1f * e, q.y + (sz == 0 ? .5f + .25f * e : b - .5f - .25f * e), .42f, .34f + .16f * e, e < .5f ? Ct.Hex(0x4d7d3c) : Ct.Hex(0x5f8a48)); }
                }
                Bench(new Vector2(r.x + 1.1f, cz + H * .16f)); Bench(new Vector2(r.z - 1.1f, cz - H * .16f)); if (h < .6f) Bench(new Vector2(cx + W * .14f, r.w - 1.1f));
            }
            else if (mn >= 9 && mot == 2)
            {   // taş meydan: havuz, halka oturaklı ağaç ya da kaideli vazo
                if (h < .4f && CourtOk(x, c, mid, 1.9f))
                {
                    var st = Mul(cStone, .95f); CylC(x.S, cx, .5f, cz, 1.75f, .5f, 1.75f, st, 20); CylC(x.S, cx, .735f, cz, 1.5f, .04f, 1.5f, cWater, 20); CylC(x.S, cx, 1.1f, cz, .2f, .8f, .2f, st, 10); x.S.Cyl(cx, 1.45f, cz, .25f, .22f, .25f, st, 14, .72f); CylC(x.S, cx, 1.68f, cz, .64f, .03f, .64f, cWater, 14); CylC(x.S, cx, 1.85f, cz, .1f, .4f, .1f, st, 8); x.cols.Add(Col.Circle(cx, cz, 1.8f, 1.2f));
                }
                else if (h < .75f && CourtOk(x, c, mid, 1.4f))
                {
                    x.S.Box(cx - 1.05f, .25f, cz - 1.05f, cx + 1.05f, .68f, cz + 1.05f, Mul(cStone, .9f)); x.S.Box(cx - .75f, .6f, cz - .75f, cx + .75f, .7f, cz + .75f, Ct.Hex(0x5a4a38)); PutTree(x, cx, .7f, cz, .85f, cLeaf); x.cols.Add(Col.AABB(cx - 1.05f, cz - 1.05f, cx + 1.05f, cz + 1.05f, 1.1f));
                }
                else if (CourtOk(x, c, mid, .8f))
                { var st = Mul(cStone, .97f); x.S.Box(cx - .55f, .25f, cz - .55f, cx + .55f, .5f, cz + .55f, st); x.S.Box(cx - .38f, .5f, cz - .38f, cx + .38f, 1.35f, cz + .38f, st); x.S.Box(cx - .47f, 1.35f, cz - .47f, cx + .47f, 1.46f, cz + .47f, st); x.S.Cyl(cx, 1.46f, cz, .16f, .5f, .16f, st, 12, 2.4f); x.T.Bush(cx, 2.12f, cz, .4f, .32f, Ct.Hex(0x4d7d3c)); x.cols.Add(Col.AABB(cx - .55f, cz - .55f, cx + .55f, cz + .55f, 2)); }
                foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) Pot(new Vector2(cx + sx * W * .27f, cz + sz * H * .27f)); Bench(new Vector2(r.x + 1.1f, cz)); Bench(new Vector2(r.z - 1.1f, cz)); Bench(new Vector2(cx, r.y + 1.1f)); Bench(new Vector2(cx, r.w - 1.1f));
            }
            else
            {   // çalışma avlusu / dar avlu: duvar dibinde çöp kutuları, bisikletlik, saksılar; uzun eksende ağaç
                Vector2 P(float s, float o) => wide ? new Vector2(r.x + s * W, o < 0 ? r.y - o : r.w - o) : new Vector2(o < 0 ? r.x - o : r.z - o, r.y + s * H); int[] BC = { 0x2f3336, 0x33573a, 0x5b3b33, 0x2b4a6b };
                float b0 = .16f + .1f * h; { var p = P(b0, 1.15f); if (CourtOk(x, c, p, 1.1f)) { var F = At(p, wide ? new Vector2(p.x, cz) : new Vector2(cx, p.y)); BikeRack(x, F); } }
                for (int k = 0; k < 3; k++) { var p = P(.72f + k * .7f / mx, .5f); if (CourtOk(x, c, p, .4f)) WheelieBin(x, At(p, wide ? new Vector2(p.x, cz) : new Vector2(cx, p.y)), BC[(int)(Geo.TH(p.x, p.y, 1433) * 3.99f)]); }
                for (int k = 0; k < 4; k++) { var p = P(.14f + .24f * k, -.55f); if (CourtOk(x, c, p, .6f)) Planter(x, At(p, wide ? new Vector2(p.x, cz) : new Vector2(cx, p.y))); }
                for (int k = 0; k < (mx > 17 ? 2 : 1); k++) { var p = wide ? new Vector2(r.x + W * (.3f + .42f * k), cz) : new Vector2(cx, r.y + H * (.3f + .42f * k)); if (!CourtOk(x, c, p, .8f)) continue; x.S.Box(p.x - .7f, .27f, p.y - .7f, p.x + .7f, .31f, p.y + .7f, Ct.Hex(0x5a4a38)); SolidTree(x, p.x, .3f, p.y, Mathf.Clamp(mn * .06f, .5f, .8f)); }
                { var p = P(.5f, 1.0f); if (CourtOk(x, c, p, .75f)) Bench2(x, At(p, wide ? new Vector2(p.x, cz) : new Vector2(cx, p.y))); }
            }
            foreach (var p in new[] { new Vector2(r.x + 1.3f, r.y + 1.3f), new Vector2(r.z - 1.3f, r.w - 1.3f), new Vector2(r.z - 1.3f, r.y + 1.3f), new Vector2(r.x + 1.3f, r.w - 1.3f) }) if (mot != 9 && CourtOk(x, c, p, .3f)) { LampPost(x, new Vector3(p.x, .27f, p.y), true); break; }
        }
        /// <summary>İç kanadın çatısı: uzun eksende beşik; açık uçta üçgen duvar, yaslandığı uçta duvara kadar.</summary>
        static void CourtRoof(Ctx x, Bld b)
        {
            bool al = b.w >= b.d; var F = al ? b.f[0].F : b.f[2].F; float L = al ? b.w : b.d, D = al ? b.d : b.w, top = b.Top, k = .62f, p = D / 2, rg = top + p * k, sd = b.seed; var wc = CourtWall(x.ct, b); int q0 = al ? 0 : 2, a0 = al ? 2 : 0; var slate = Mul(Ct.Hex(0x565b63), .95f + .1f * sd);
            bool o0 = b.f[q0].kind == 2, o1 = b.f[q0 ^ 1].kind == 2; float v0 = o0 ? -.16f : 0, v1 = o1 ? .16f : 0; Rq(x.S, F.P3(0, v0, top + v0 * k), F.P3(L, v0, top + v0 * k), F.P3(L, p, rg), F.P3(0, p, rg), slate); Rq(x.S, F.P3(0, D + v1, top - v1 * k), F.P3(L, D + v1, top - v1 * k), F.P3(L, p, rg), F.P3(0, p, rg), slate);
            FB(facS, F, 0, L, p - .1f, p + .1f, rg - .06f, rg + .06f, Mt(Mul(slate, .8f), FacGeo.CONC), sd, 11); foreach (int q in new[] { q0, q0 ^ 1 }) if (b.f[q].kind == 2) FB(facS, b.f[q].F, 0, L, -.22f, 0, top - .16f, top - .04f, Mt(Ct.Hex(0x24272a), FacGeo.METAL), sd);   // oluk
            foreach (int q in new[] { a0, a0 + 1 }) if (b.f[q].kind == 2) { var G = b.f[q].F; facS.Tri(G.P3(0, 0, top), G.P3(b.f[q].len, 0, top), G.P3(p, 0, rg), new Vector3(-G.vx, 0, -G.vz), wc, sd); }
        }
    }
}
