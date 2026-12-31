using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel mimarinin ikinci yarısı: çatılar (mansart, beşik, parapet arkası), bacalar, çatı pencereleri; kuleler; merkez bloklarının
    /// düzeni (kesintisiz sokak cephesi ya da taban + kule); banliyö ikiz evlerinin duvarları; yakın cephelerin kurulup sökülmesi.
    /// </summary>
    public partial class ChunkManager
    {
        // =====================================================================
        //  çatı
        // =====================================================================
        static void Rq(Geo g, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { if (Vector3.Cross(b - a, c - a).y < 0) g.RoofQuad(b, a, d, c, col); else g.RoofQuad(a, b, c, d, col); }
        static Color Tint(Color c, float cx, float cz, int k) => Mul(c, .88f + .22f * Geo.TH(cx, cz, k));

        static void Roof(Ctx x, Bld b)
        {
            float r = Geo.TH(b.cx, b.cz, 870), r2 = Geo.TH(b.cx, b.cz, 871), top = b.Top, hw = b.w / 2, hd = b.d / 2; var fs = facS; bool small = b.w < 4 || b.d < 5;
            Vector3 P(float u, float v, float y) { var p = b.P(u, v); return new Vector3(p.x, y, p.y); }
            float[] PH = { .86f, .74f, 0, .5f, .8f, .9f, .5f, .94f, .6f }; float ph = b.plainFront ? .78f : PH[b.st];
            bool pitched = b.st == VICT && !small, mans = !small && !b.plainFront && b.n > 1 && (b.st == GEOR && r < .35f * b.mansK || b.st == STUC && r < .5f * b.mansK || b.st == MANS && r < .8f * b.mansK || b.st == STON && r < .6f * b.mansK);
            var slate = Tint(r2 < .72f || b.st != VICT ? fSlate : C(ROOFS[(int)(r * 5)]), b.cx, b.cz, 872);
            if (!pitched) for (int q = 0; q < 4; q++)
                {   // parapet: sokakta cephenin devamı, arkada/komşuda alçak duvar
                    var f = b.f[q]; bool st = f.kind == 1 && f.len > 2.2f; float h = st ? ph : .42f; var c = Mx(b.wall, .92f); if (!st) FW(fs, f.F, 0, f.len, 0, top, top + h, c, b.seed);
                    var I = new Fr(f.F.P(0, .26f).x, f.F.P(0, .26f).y, f.F.ux, f.F.uz, -f.F.vx, -f.F.vz); FW(fs, I, 0, f.len, 0, top, top + h, c, b.seed); FB(fs, f.F, 0, f.len, -.03f, .29f, top + h - .01f, top + h + .05f, Mt(Ct.Hex(0xa9a498), FacGeo.CONC), b.seed, 9);
                }
            void Soffit(float o, float y) { for (int q = 0; q < 4; q++) if (b.free || q < 2) FB(fs, b.f[q].F, b.free ? -o : 0, b.f[q].len + (b.free ? o : 0), -o, 0, y - .11f, y, b.trim, b.seed, 17); }   // saçak altı ve alın tahtası
            float ridge = top + .5f;
            if (pitched)
            {
                bool alongW = b.w >= b.d * .6f || !b.free; float s = Mathf.Min((alongW ? hd : hw) * .72f, 3.6f), e = .32f; ridge = top + s;
                if (b.free && r < .5f) { x.S.OHip(b.cx, b.cz, b.w + .7f, b.d + .7f, b.a, top - .05f, ridge, slate); Soffit(.35f, top - .04f); }
                else if (alongW)
                {
                    float k = s / hd; Solar(x, b, k, top, hd); Soffit(e, top - e * k + .01f); Rq(x.S, P(-hw, -hd - e, top - e * k), P(hw, -hd - e, top - e * k), P(hw, 0, ridge), P(-hw, 0, ridge), slate); Rq(x.S, P(-hw, hd + e, top - e * k), P(hw, hd + e, top - e * k), P(hw, 0, ridge), P(-hw, 0, ridge), slate);
                    for (int q = 2; q < 4; q++) { float u = q == 2 ? -hw : hw; var n = b.f[q].F; fs.Tri(P(u, -hd, top), P(u, hd, top), P(u, 0, ridge), new Vector3(-n.vx, 0, -n.vz), b.wall, b.seed); }
                    // ön alınlık ya da çatı penceresi
                    int fq = b.f[0].kind == 1 ? 0 : b.f[1].kind == 1 ? 1 : -1;
                    if (fq >= 0 && b.f[fq].len > 4.5f && s > 2)
                    {
                        var f = b.f[fq]; float gw = Mathf.Min(f.len * .55f, 3.6f), gh = Mathf.Min(gw * .62f, s * .8f), uc = r2 < .5f ? gw / 2 + .35f : f.len - gw / 2 - .35f, vb = gh / k;
                        if (r < .5f)
                        {
                            fs.Tri(f.F.P3(uc - gw / 2, -.05f, top - .05f), f.F.P3(uc + gw / 2, -.05f, top - .05f), f.F.P3(uc, -.05f, top + gh), new Vector3(-f.F.vx, 0, -f.F.vz), b.wall, b.seed);
                            foreach (float sg in new[] { -1f, 1f }) { Rq(x.S, f.F.P3(uc + sg * (gw / 2 + .2f), -.35f, top - .16f), f.F.P3(uc + sg * (gw / 2 + .2f), 0, top - .16f), f.F.P3(uc, vb, top + gh), f.F.P3(uc, -.35f, top + gh), slate); Barge(fs, f.F, uc + sg * (gw / 2 + .2f), uc, -.36f, top - .16f, top + gh, b.trim); }
                            Win(fs, f.F, uc - .38f, uc + .38f, -.08f, top + .25f, top + .25f + Mathf.Min(1f, gh * .45f), b.frame, 2, b.seed);
                        }
                        else if (r < .8f) { int m = f.len > 7.5f ? 2 : 1; for (int q = 0; q < m; q++) Dormer(fs, f.F, f.len * (q + .5f) / m, .9f, top + .9f * k - .1f, 1.45f, 1.5f / Mathf.Max(k, .3f), b, true); }
                        else for (int q = 0; q < 2; q++) { float u = f.len * (.3f + .4f * q), v0 = hd * .35f, v1 = v0 + 1; Rq(x.S, f.F.P3(u - .35f, v0, top + v0 * k + .06f), f.F.P3(u + .35f, v0, top + v0 * k + .06f), f.F.P3(u + .35f, v1, top + v1 * k + .06f), f.F.P3(u - .35f, v1, top + v1 * k + .06f), Ct.Hex(0x2b3238)); }
                    }
                    FB(fs, b.f[0].F, 0, b.w, hd - .11f, hd + .11f, ridge - .06f, ridge + .07f, Mt(Mul(slate, .8f), FacGeo.CONC), b.seed);
                }
                else x.S.Gable(b.cx, b.cz, b.d, b.w, b.a + Mathf.PI / 2, top, ridge, slate, b.wall, true);
            }
            else if (mans)
            {
                float hgt = b.st == STON ? 3.2f : 2.55f, ins = 1.05f; var lo = new float[4]; var hi = new float[4]; for (int q = 0; q < 4; q++) { bool s = b.f[q].kind == 1; lo[q] = s ? .38f : .27f; hi[q] = s ? lo[q] + ins : .27f; }
                float y0 = top + .02f, y1 = top + hgt; ridge = y1;
                Vector3 A(int cu, int cv, bool up) { var z = up ? hi : lo; return P(cu < 0 ? -hw + z[2] : hw - z[3], cv < 0 ? -hd + z[0] : hd - z[1], up ? y1 : y0); }
                for (int q = 0; q < 4; q++)
                {
                    int ua = q == 3 ? 1 : -1, va = q == 1 ? 1 : -1, ub = q == 2 ? -1 : 1, vb = q == 0 ? -1 : 1; Vector3 a = A(ua, va, false), e = A(ub, vb, false), c = A(ub, vb, true), d = A(ua, va, true); var F = b.f[q].F;
                    if (b.f[q].kind == 1) Rq(x.S, a, e, c, d, slate); else { var n = new Vector3(-F.vx, 0, -F.vz); fs.Q(a, e, c, d, n, Mx(b.wall, .95f), new Vector4(0, a.y, b.seed), new Vector4((e - a).magnitude, e.y, b.seed), new Vector4((e - a).magnitude, c.y, b.seed), new Vector4(0, d.y, b.seed), default); }
                    if (b.f[q].kind == 1 && b.f[q].len > 3) { int m = Mathf.Max(1, JsRound(b.f[q].len / (2.7f + r2))); for (int k = 0; k < m; k++) { float u = b.f[q].len * (k + .5f) / m; if (u < 1.7f || u > b.f[q].len - 1.7f) if (m > 1) continue; Dormer(fs, F, u, .5f, y0 + .35f, hgt - .85f, 1.5f, b, b.st == MANS || r2 < .4f); } }
                }
                float cu0 = -hw + hi[2], cu1 = hw - hi[3], cv0 = -hd + hi[0], cv1 = hd - hi[1]; var m0 = b.P((cu0 + cu1) / 2, (cv0 + cv1) / 2); FlatRoof(x, m0.x, m0.y, cu1 - cu0, cv1 - cv0, b.a, y1, b.wall, Ct.Hex(0x6a6964), parapet: false, equip: b.st == STON);
            }
            else if (b.st == GEOR && !small && !b.plainFront)
            {   // parapet arkasında alçak eğimli arduvaz
                float s = 1.25f; ridge = top + s; Rq(x.S, P(-hw + .25f, -hd + .3f, top + .05f), P(hw - .25f, -hd + .3f, top + .05f), P(hw - .25f, 0, ridge), P(-hw + .25f, 0, ridge), slate); Rq(x.S, P(-hw + .25f, hd - .3f, top + .05f), P(hw - .25f, hd - .3f, top + .05f), P(hw - .25f, 0, ridge), P(-hw + .25f, 0, ridge), slate);
                for (int q = 2; q < 4; q++) { float u = q == 2 ? -hw + .25f : hw - .25f; var n = b.f[q].F; fs.Tri(P(u, -hd + .3f, top + .05f), P(u, hd - .3f, top + .05f), P(u, 0, ridge), new Vector3(-n.vx, 0, -n.vz), b.wall, b.seed); }
            }
            else
            {
                FlatRoof(x, b.cx, b.cz, b.w - .5f, b.d - .5f, b.a, top, b.wall, Mul(b.wall, .5f), parapet: false, equip: b.st >= STON || b.plainFront);
                if (!b.noAttic && (b.st == CONT || b.st == OFFI || b.st == WARE) && r < .5f && b.w > 8 && b.d > 9)
                {   // geri çekilmiş çatı katı ve teras korkuluğu
                    var F = b.f[0].F; float m = 2.1f, y1 = top + 3.05f; var fr = Mt(b.frame, FacGeo.METAL); for (int q = 0; q < 4; q++) { var f = b.f[q]; var o = f.F.P(m, m); var I = new Fr(o.x, o.y, f.F.ux, f.F.uz, f.F.vx, f.F.vz); Grid(fs, I, f.len - 2 * m, top, y1, fr, 1.6f, 3.05f, .04f, b.seed); }
                    FB(fs, F, m - .5f, b.w - m + .5f, m - .5f, b.d - m + .5f, y1, y1 + .22f, Mt(Ct.Hex(0x8b8b86), FacGeo.CONC), b.seed);
                }
            }
            // bacalar: her ortak duvarda bir (sol yan), eski üsluplarda
            if (b.st <= MANS && !small && !b.plainFront)
            {
                float yt = ridge + 1.05f + .7f * r; var bc = Mt(b.st == STUC && r2 < .5f ? b.wall : Mul(b.st == STUC ? C(WALLC[GEOR][1]) : b.wall, .86f), b.st == STUC && r2 < .5f ? FacGeo.RENDER : FacGeo.BRICK); int nc = b.d > 9.5f ? 2 : 1; var F = b.f[2].F; float D = b.f[2].len;
                for (int k = 0; k < nc; k++)
                {
                    float uc = nc == 1 ? D * .5f : D * (.27f + .46f * k), cw = .75f + .35f * Geo.TH(b.cx, b.cz + k, 874); FB(fs, F, uc - cw, uc + cw, .02f, .62f, top - .1f, yt, bc, b.seed, 11 | 4); var B = new Fr(F.P(0, .62f).x, F.P(0, .62f).y, F.ux, F.uz, -F.vx, -F.vz); FW(fs, B, uc - cw, uc + cw, 0, top - .1f, yt, bc, b.seed);
                    FB(fs, F, uc - cw - .06f, uc + cw + .06f, -.05f, .69f, yt - .22f, yt - .08f, bc, b.seed); int np = 2 + (int)(cw * 2.6f); for (int q = 0; q < np; q++) { var p = F.P(uc - cw + .2f + (2 * cw - .4f) * q / Mathf.Max(1, np - 1), .32f); float h = .32f + .38f * Geo.TH(p.x, p.y, 875); if (Geo.TH(p.x, p.y, 876) < .1f) continue; x.S.Tube(p.x, yt, p.y, .115f, h, Geo.TH(p.x, p.y, 877) < .8f ? fPot : Ct.Hex(0xb9ad93), 6, .85f); }
                    if (k == 0 && r2 < .45f) { var p = F.P(uc, .32f); x.S.OBox(p.x, p.y, .035f, .035f, 0, yt, yt + 1.7f, cVent); x.S.OBox(p.x, p.y, .03f, .95f, b.a + r2, yt + 1.6f, yt + 1.63f, cVent); foreach (float o in new[] { -.4f, -.2f, 0f, .2f, .4f }) { var a = new Vector2(p.x + Mathf.Sin(b.a + r2) * o, p.y + Mathf.Cos(b.a + r2) * o); x.S.OBox(a.x, a.y, .5f, .02f, b.a + r2, yt + 1.6f, yt + 1.62f, cVent); } }   // televizyon anteni
                }
            }
        }
        /// <summary>Alınlık kenar tahtası (eğik ince levha).</summary>
        static void Barge(FacGeo g, Fr F, float u0, float u1, float v, float y0, float y1, Color c)
        { var n = new Vector3(-F.vx, 0, -F.vz); g.Q(F.P3(u0, v, y0 - .2f), F.P3(u1, v, y1 - .2f), F.P3(u1, v, y1 + .02f), F.P3(u0, v, y0 + .02f), n, c, default, default, default, default, default); }

        /// <summary>Çatı penceresi: ön yüz v0'da, geriye doğru dep; üstü kurşun ya da küçük beşik.</summary>
        static void Dormer(FacGeo g, Fr F, float u, float v0, float y, float h, float dep, Bld b, bool gab)
        {
            if (RoofTest != null) tDorm.Add((F, u, v0, y, h, dep, gab)); const float W = .66f; var ck = Mt(fLead, FacGeo.METAL); FB(g, F, u - W, u + W, v0, v0 + dep, y, y + h, ck, b.seed, 6); FW(g, F, u - W, u + W, v0, y, y + h, b.trim, b.seed); Win(g, F, u - W + .14f, u + W - .14f, v0 - .025f, y + .12f, y + h - .1f, b.frame, b.st == STON ? 3 : b.st == VICT ? 0 : 1, Geo.TH(F.ox + u, F.oz, 878));
            if (!gab) { FB(g, F, u - W - .12f, u + W + .12f, v0 - .16f, v0 + dep, y + h, y + h + .12f, ck, b.seed, 15); return; }
            float yt = y + h + .5f; g.Tri(F.P3(u - W, v0, y + h), F.P3(u + W, v0, y + h), F.P3(u, v0, yt), new Vector3(-F.vx, 0, -F.vz), b.trim, b.seed); var sc = Mt(fSlate, FacGeo.CONC);
            foreach (float s in new[] { -1f, 1f }) { Vector3 a = F.P3(u + s * (W + .13f), v0 - .15f, y + h - .06f), e = F.P3(u + s * (W + .13f), v0 + dep, y + h - .06f), c = F.P3(u, v0 + dep, yt), d = F.P3(u, v0 - .15f, yt); var n = Vector3.Cross(e - a, c - a).normalized; if (n.y < 0) n = -n; g.Q(a, e, c, d, n, sc, default, default, default, default, default); }
        }

        // =====================================================================
        //  kuleler
        // =====================================================================
        /// <summary>Giydirme cephe yüzeyi: aks × kat ızgarası gölgelendiricide.</summary>
        static void Grid(FacGeo g, Fr F, float L, float y0, float y1, Color c, float bay, float fl, float sr, float seed)
        {
            if (L < .1f) return; bay = L / Mathf.Max(1, JsRound(L / bay)); fl = (y1 - y0) / Mathf.Max(1, JsRound((y1 - y0) / fl)); float H = y1 - y0;
            g.Q(F.P3(0, 0, y0), F.P3(L, 0, y0), F.P3(L, 0, y1), F.P3(0, 0, y1), new Vector3(-F.vx, 0, -F.vz), c, new Vector4(0, 0, seed, 0), new Vector4(L, 0, seed, 0), new Vector4(L, H, seed, 0), new Vector4(0, H, seed, 0), new Vector4(2, bay, fl, sr));
        }
        static void Tower(Ctx x, Bld b)
        {
            float r = Geo.TH(b.cx, b.cz, 880), h = b.Top, hw = b.w / 2, hd = b.d / 2, y = b.yb;
            if (r < .34f && h - y > 30)
            {   // iki kaydırılmış dilim, biri daha alçak
                float s = b.d * (.42f + .14f * r), k = 1.4f + 2 * r; TBox(x, b, -hw, hw - k, -hd, -hd + s, y, h, true); TBox(x, b, -hw + k, hw, -hd + s, hd, y, y + (h - y) * (.7f + .3f * r), false);
            }
            else if (r < .67f && h - y > 34 && Quarter(x.i, x.j) == Q_CITY) TierTower(x, b, y, h);
            else if (r < .67f && h - y > 34)
            {   // kademeli: üst üçte bir içeri çekilir
                float m = Mathf.Min(b.w, b.d) * .13f, ym = y + (h - y) * (.6f + .2f * r); TBox(x, b, -hw, hw, -hd, hd, y, ym, false); TBox(x, b, -hw + m, hw - m, -hd + m, hd - m, ym, h, true);
            }
            else TBox(x, b, -hw, hw, -hd, hd, y, h, true);
        }
        static void TBox(Ctx x, Bld b, float u0, float u1, float v0, float v1, float y0, float y1, bool crown)
        {
            var g = facS; var m = b.P((u0 + u1) / 2, (v0 + v1) / 2); var t = new Bld { cx = m.x, cz = m.y, w = u1 - u0, d = v1 - v0, a = b.a }; Frames(t, null); Solid(x, t, y1); float sd = b.seed, w = t.w, d = t.d; var c = b.wall; bool ground = y0 < 1;
            float yl = ground ? y0 + 5.6f : y0; int fl = Mathf.Max(1, JsRound((y1 - yl) / (b.st == TRES ? 3.05f : 3.7f))); float fh = (y1 - yl) / fl; var lead = Mt(b.frame, FacGeo.METAL);
            for (int q = 0; q < 4; q++)
            {
                var F = t.f[q].F; float L = t.f[q].len; int nb = Mathf.Max(1, JsRound(L / 3)); float pit = L / nb;
                if (ground)
                {   // çift kat yüksekliğinde lobi, kalın ayaklar
                    Grid(g, F, L, y0, yl, lead, 3, 5.6f, .03f, sd); for (int k = 0; k <= nb; k += 2) { float u = Mathf.Clamp(pit * k, .4f, L - .4f); FB(g, F, u - .4f, u + .4f, -.35f, 0, y0, yl, Mt(c, b.st == TGLASS ? FacGeo.METAL : FacGeo.STONE), sd, 7); } FB(g, F, -.3f, L + .3f, -.5f, 0, yl - .5f, yl + .1f, c, sd);
                }
                if (b.st == TGLASS && b.cw > 0)
                {
                    CurtainSkin(g, F, L, yl, y1, fl, b, false); for (int k = 9; k < fl; k += 11) FB(g, F, 0, L, -.18f, 0, yl + k * fh, yl + k * fh + fh * .85f, Mx(c, .75f), sd, 25);
                }
                else if (b.st == TGLASS)
                {
                    bool fins = sd < .6f; Grid(g, F, L, yl, y1, c, 1.5f, fh, sd < .3f ? .12f : .3f, sd); int st = fins ? 1 : 2; for (int k = 0; k <= nb; k += st) { float u = Mathf.Clamp(pit * k, .08f, L - .08f); FB(g, F, u - .06f, u + .06f, fins ? -.3f : -.14f, 0, yl, y1, c, sd, 7); }
                    for (int k = 9; k < fl; k += 11) FB(g, F, 0, L, -.1f, 0, yl + k * fh, yl + k * fh + fh * .85f, Mx(c, .75f), sd, 25);                       // tesisat katı panjuru
                }
                else if (b.st == TCONC)
                {
                    bool vert = sd < .5f; Grid(g, F, L, yl, y1, lead, 1.5f, fh, 0, sd); float pw = vert ? .5f : .3f; for (int k = 0; k <= nb; k++) { float u = Mathf.Clamp(pit * k, pw, L - pw); FB(g, F, u - pw, u + pw, vert ? -.55f : -.28f, 0, yl, y1, c, sd, 7); }
                    for (int k = 0; k <= fl; k++) FB(g, F, 0, L, vert ? -.25f : -.5f, 0, yl + k * fh - (k == 0 ? 0 : .5f), yl + k * fh + .55f, c, sd, 25);
                }
                else
                {   // konut kulesi: köşe/orta kolonda üst üste balkonlar
                    FW(g, F, 0, L, 0, yl, y1, c, sd); int bm = sd < .5f ? 0 : 1; var tr = Mt(Ct.Hex(0xbab5aa), FacGeo.CONC);
                    for (int f = 0; f < fl; f++)
                    {
                        float ya = yl + f * fh; if (f % 1 == 0) FB(g, F, 0, L, -.06f, 0, ya - .12f, ya + .12f, tr, sd, 25);
                        for (int k = 0; k < nb; k++)
                        {
                            bool bal = bm == 0 ? k == 0 || k == nb - 1 : (k + q) % 3 == 1; float uc = pit * (k + .5f), id = Geo.TH(F.ox + k, F.oz + f, 881);
                            Win(g, F, uc - (bal ? 1.1f : .8f), uc + (bal ? 1.1f : .8f), -.03f, ya + (bal ? .15f : .75f), ya + fh - .4f, b.frame, bal ? 6 : 5, id);
                            if (bal) { FB(g, F, uc - pit * .44f, uc + pit * .44f, -1.4f, 0, ya - .1f, ya + .1f, tr, sd); FB(g, F, uc - pit * .44f, uc + pit * .44f, -1.4f, -1.36f, ya + .1f, ya + 1.12f, sd < .5f ? Mt(Ct.Hex(0x7e9098), FacGeo.METAL) : tr, sd, 7); }
                        }
                    }
                }
                FB(g, F, 0, L, -.12f, .25f, y1 - .1f, y1 + (crown ? 1.5f : 1.05f), Mx(c, .95f), sd, 15); var I = new Fr(F.P(0, .25f).x, F.P(0, .25f).y, F.ux, F.uz, -F.vx, -F.vz); FW(g, I, 0, L, 0, y1, y1 + (crown ? 1.5f : 1.05f), Mx(c, .8f), sd);
            }
            FlatRoof(x, m.x, m.y, w - .5f, d - .5f, b.a, y1, c, Mul(c, .5f), parapet: false, keepR: crown ? Mathf.Min(w, d) * .3f : 0);
            if (crown)
            {   // tesisat kulesi (panjurlu) ve kimi kulede direk
                float s = Mathf.Min(w, d) * .27f, ht = 3.2f + 2 * sd; var F = t.f[0].F; FB(g, F, w / 2 - s, w / 2 + s, d / 2 - s, d / 2 + s, y1, y1 + ht, Mt(Mul(c, .8f), FacGeo.METAL), sd, 15); var B = t.f[1].F; FW(g, B, w / 2 - s, w / 2 + s, d / 2 - s, y1, y1 + ht, Mt(Mul(c, .8f), FacGeo.METAL), sd);
                if (y1 > 70 && sd < .5f) x.S.Tube(m.x, y1 + ht, m.y, .16f, 8 + 12 * sd, new Color(.6f, .6f, .62f), 6, .4f);
            }
        }

        // =====================================================================
        //  merkez bloğu: JS'de bloğu tek başına kaplayan 1–2 kule
        // =====================================================================
        static void Downtown(Ctx x, float d)
        {
            int i = x.i, j = x.j; float ax = x.ax, az = x.az, A = x.A; float R(int k) => Geo.TH(i * 64, j * 64, 890 + k); var open = RoadSides(i, j); bool wharf = i > 11 && j > 6;
            void Lot(float cx, float cz, float w, float dp, float a, float h, int st, int side)
            {
                var c = Col.OBB(cx, cz, w / 2, dp / 2, a, h); x.cols.Add(c); AddB(x, cx, cz, w, dp, a, h, c, false, st);
                if (side >= 0 && !CourtLot(x, side, (side < 2 ? cx - ax : cz - az) - w / 2, w) && open[side] && ShopSide(x, side, d)) ShopRow(x, SideFr(side, cx, cz, w, dp / 2), w);
            }
            if (!wharf && R(0) < .55f)
            {   // kesintisiz sokak cephesi: 9–20 m'lik parseller, 6–10 kat, ortada avlu
                float dp = 13 + 2 * R(1), hb = 6 + 2.5f * R(2); int s = 0; CourtPlan(x, d, dp);
                foreach (int side in new[] { 0, 1, 2, 3 })
                {
                    float len = side < 2 ? A : A - 2 * dp, o = side < 2 ? 0 : dp, p = 0;
                    while (p < len - .5f)
                    {
                        float wd = Mathf.Min(len - p, 9 + 11 * R(10 + s)); if (len - p - wd < 7) wd = len - p; int n = Mathf.Max(4, JsRound(hb + (R(40 + s) - .5f) * 4.5f)); s++;
                        float u = ax + o + p + wd / 2, v = az + o + p + wd / 2; if (side < 2) Lot(u, side == 0 ? az + dp / 2 : az + A - dp / 2, wd, dp, 0, n * 3.2f + .25f, -1, side); else Lot(side == 2 ? ax + dp / 2 : ax + A - dp / 2, v, wd, dp, Mathf.PI / 2, n * 3.2f + .25f, -1, side); p += wd;
                    }
                }
                return;
            }
            // sokağa hizalı alçak taban (dükkânlar) + geri çekilmiş, daha ince kule
            float hT = 34 + R(3) * R(3) * 105 + (wharf ? 25 : 0); int pn = 3 + (int)(R(4) * 3); float pm = R(5) < .5f ? 0 : 1.6f; int ts = R(6) < (wharf ? .8f : .45f) ? TGLASS : R(6) < .82f ? TCONC : TRES;
            float cx0 = ax + A / 2, cz0 = az + A / 2, W = A - 2 * pm; var pc = Col.AABB(ax + pm, az + pm, ax + A - pm, az + A - pm, pn * 3.7f); x.cols.Add(pc); var pb = AddB(x, cx0, cz0, W, W, 0, pn * 3.2f + .25f, pc, false, R(7) < .5f ? OFFI : R(7) < .8f ? STON : CONT);
            for (int side = 0; side < 4; side++) if (open[side] && ShopSide(x, side, d)) ShopRow(x, SideFr(side, cx0, cz0, W, W / 2), W);
            if (pb == null) return; float tw = W * (.5f + .16f * R(8)), td = W * (.5f + .16f * R(9)), ox = (R(20) - .5f) * (W - tw - 6), oz = (R(21) - .5f) * (W - td - 6);
            float py = PodTop(pb); var tc = Col.AABB(cx0 + ox - tw / 2, cz0 + oz - td / 2, cx0 + ox + tw / 2, cz0 + oz + td / 2, hT); x.cols.Add(tc); var tb = AddB(x, cx0 + ox, cz0 + oz, tw, td, 0, hT, tc, true, ts, py);
            if (tb != null && R(22) < .4f && W - td > 13) { float h2 = py + 14 + 16 * R(23), d2 = Mathf.Min(11, W - td - 5); float z2 = oz > 0 ? cz0 - W / 2 + 2 + d2 / 2 : cz0 + W / 2 - 2 - d2 / 2; var c2 = Col.AABB(cx0 - W * .36f, z2 - d2 / 2, cx0 + W * .36f, z2 + d2 / 2, h2); if (Mathf.Abs(z2 - cz0 - oz) > (d2 + td) / 2 + 1) { x.cols.Add(c2); AddB(x, cx0, z2, W * .72f, d2, 0, h2, c2, true, TRES, py); } }
        }
        static float PodTop(Bld b) { b.n = Mathf.Max(1, JsRound((b.h - b.yb) / 3.2f)); Floors(b, true); return b.Top; }
        /// <summary>Blok kenarındaki (side) binanın sokak cephesi çerçevesi; bina kenara ne kadar yakınsa cephe orada.</summary>
        static Fr SideFr(int side, float cx, float cz, float w, float half) =>
            side == 0 ? new Fr(cx - w / 2, cz - half, 1, 0, 0, 1) : side == 1 ? new Fr(cx - w / 2, cz + half, 1, 0, 0, -1) : side == 2 ? new Fr(cx - half, cz - w / 2, 0, 1, 1, 0) : new Fr(cx + half, cz - w / 2, 0, 1, -1, 0);

        /// <summary>Oyuncunun girdiği dükkân bloğu: öndeki -z cephesi vitrin + tabela düzeninde, ötekiler sıradan cephe.</summary>
        static void ShopHall(Ctx x, float x0, float z0, float x1, float z1, float h, Color wall, Color acc, bool glazed)
        {
            var b = AddB(x, (x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0, 0, h, null, true, OFFI); if (b == null) return; b.plainFront = true; b.pf = Mt(wall, FacGeo.RENDER);
            if (!glazed) return; var F = new Fr(x0, z0, 1, 0, 0, 1); float L = x1 - x0; var g = x.pr; var fr = Al(Mul(acc, .8f), .6f);
            for (float u = 1.2f; u < L - 3; u += 3.05f) { float e = Mathf.Min(u + 2.9f, L - 1.2f); if (e - u < 1) break; F.Front(g, u, e, -.05f, .8f, 4.6f, Hx(0x20262b, SHOPGL)); F.Bar(g, u - .08f, u + .08f, -.16f, 0, .25f, 4.7f, fr); F.Bar(g, u, e, -.14f, 0, .25f, .8f, fr); F.Bar(g, u, e, -.12f, 0, 3.5f, 3.6f, fr); }
            F.Bar(g, 1.1f, L - 1.1f, -.2f, 0, 4.6f, 5f, fr); F.Front(g, L / 2 - 1.2f, L / 2 + 1.2f, -.1f, .25f, 3.4f, Hx(0x20262b, SHOPGL)); foreach (float u in new[] { -1.25f, 0f, 1.25f }) F.Bar(g, L / 2 + u - .06f, L / 2 + u + .06f, -.18f, 0, .25f, 3.5f, fr);
        }

        // =====================================================================
        //  yakın cephelerin kurulup sökülmesi
        // =====================================================================
        const float NEARM = 78, FARM = 100;   // bloğun kenarına uzaklık (m): kur / sök
        static float ChunkDist(Chunk c, float px, float pz)
        { float dx = Mathf.Max(0, Mathf.Max(c.i * B - px, px - (c.i + 1) * B)), dz = Mathf.Max(0, Mathf.Max(c.j * B - pz, pz - (c.j + 1) * B)); return Hypot(dx, dz); }
        /// <summary>Son yakın cephe kurulumunun süresi (test).</summary>
        public static double DetMs; public static int DetN;
        void UpdateDetail(float px, float pz, bool all, bool busy)
        {
            Chunk best = null; float bd = NEARM;
            foreach (var c in chunks.Values)
            {
                if (c.det == null || c.det.Count == 0) continue; float d = ChunkDist(c, px, pz);
                if (c.near) { if (d > FARM) { foreach (var mf in c.near.GetComponentsInChildren<MeshFilter>()) Destroy(mf.sharedMesh); Destroy(c.near); c.near = null; if (c.far) c.far.SetActive(true); } }
                else if (all) { if (d < NEARM) BuildDetail(c); }
                else if (d < bd) { bd = d; best = c; }
            }
            // blok kurulan karede yalnız dibimizdeki blok beklemez
            if (best != null && (!busy || bd < 12)) BuildDetail(best);
        }
        static void BuildDetail(Chunk c)
        {
            using var _p = Perf.Build.Auto(); var sw = System.Diagnostics.Stopwatch.StartNew(); dNear.g.Clear(); dNear.r.Clear(); dNear.p.Clear(); dNear.lf.Clear(); foreach (var a in c.det) a(dNear);
            var root = new GameObject("cephe yakin"); root.transform.SetParent(c.go.transform, false); var p = root.transform;
            dNear.g.ToObject("cephe", p, CityAssets.Facade); foreach (var o in new[] { dNear.r.ToObject("parmaklik", p, CityAssets.Rail), dNear.p.ToObject("cephe esya", p, CityAssets.Prop), dNear.lf.ToObject("cephe bitki", p, CityAssets.Tree) }) Lay(o, PlanarReflection.SMALL); c.near = root; if (c.far) c.far.SetActive(false); DetMs = sw.Elapsed.TotalMilliseconds; DetN++;
        }

        // =====================================================================
        //  banliyö ikiz evleri: tuğla/çakıl sıva duvar, gerçek pencere boşlukları
        // =====================================================================
        static void HWall(Ctx x, Fr F, float len, float y0, float y1, Color c, Color fr, float rev, params Op[] O)
        {
            float sd = Geo.TH(F.ox, F.oz, 895); for (int k = 0; k < O.Length; k++) { O[k].fr = fr; O[k].id = Geo.TH(F.ox + k, F.oz + y0, 896); }
            x.det.Add(t =>
            {
                ops2.Clear(); ops2.AddRange(O); Strip(t, F, len, y0, y1, ops2, c, Mx(c, .95f), sd, rev, true); if (!t.near) return;
                foreach (var o in O) { FB(t.g, F, o.u0 - .06f, o.u1 + .06f, -.08f, 0, o.y0 - .08f, o.y0, Mt(Ct.Hex(0xd9d5ca), FacGeo.CONC), sd, 27); if (c.a > .95f) FW(t.g, F, o.u0 - .08f, o.u1 + .08f, -.012f, o.y1, o.y1 + .22f, Mt(Mul(c, .86f), FacGeo.BRICK), sd + .3f); }
            });
        }
        static Op OpW(float u0, float u1, float y0, float y1, float type) => new Op { u0 = u0, u1 = u1, y0 = y0, y1 = y1, type = type };
    }
}
