using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Gotik dönemler (Unity'ye özel). Her dönemin öğeleri ayrı; ortaçağ yapısı Neo-Gotik öğe, Neo-Gotik yapı ortaçağ düzeni almaz:
    ///   Erken (Southwark): oyasız, kademeli mızrak pencereler, dişli konsol sırası, sade parapet, düz payanda.
    ///   Süslü (Westminster Abbey nefi ve transepti): geometrik taş oyalı geniş pencereler, gül pencere, kademeli ana kapı, uçan payandalar, tomurcuklu fialler.
    ///   Dikey (Abbey batı kuleleri): ızgara kayıtlı pencere, kör pano, mazgal — Monuments.cs'deki Gothic().
    ///   Neo-Gotik: Parlamento (dikey canlandırma), St Luke's, Kraliyet Mahkemeleri (13. yy canlandırması), St Pancras (çok renkli Viktorya).
    /// Kapatma: -eskigotik.
    /// </summary>
    public partial class ChunkManager
    {
        public static bool GothicOn = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-eskigotik") < 0;
        const int GP_OLD = 0, GP_EARLY = 1, GP_DECO = 2, GP_COURTS = 3, GP_POLY = 4; static int gothP; static Color gothC;
        static void Period(int p, Color second = default) { gothP = GothicOn ? p : GP_OLD; gothC = second; }

        // ---------- ortak parçalar ----------
        /// <summary>Sivri yayın noktası: s taraf, f 0..1 başlangıçtan tepeye, ex dışa kaçıklık; ya yay başlangıcı, sp tepe yüksekliği.</summary>
        static Vector2 ArcP(float uc, float hw, float ya, float sp, int s, float f, float ex) { float an = f * 1.0472f, R = 2 * hw + ex; return new Vector2(uc + s * Mathf.Max(0, R * Mathf.Cos(an) - hw), ya + Mathf.Sin(an) * R * (sp / (hw * 1.732f))); }
        /// <summary>Sivri kemerli pencere: cam v'de, köşeleri örten duvar parçaları cv'de.</summary>
        static void GWin(FacGeo g, Fr F, float uc, float hw, float y0, float y1, float sp, float v, float cv, Color wall, Color fr, float type, float id, float sd, int N = 5)
        {
            Win(g, F, uc - hw, uc + hw, v, y0, y1, fr, type, id); var nn = new Vector3(-F.vx, 0, -F.vz); float ya = y1 - sp;
            foreach (int s in new[] { -1, 1 }) { var o = F.P3(uc + s * hw, cv, y1 + .02f); for (int e = 0; e < N; e++) { var a = ArcP(uc, hw, ya, sp, s, e / (float)N, 0); var b = ArcP(uc, hw, ya, sp, s, (e + 1f) / N, 0); g.Tri(o, F.P3(a.x, cv, a.y), F.P3(b.x, cv, b.y), nn, wall, sd); } }
        }
        /// <summary>Kemer silmesi: iç kaçıklık e0, dış e1; ön yüz v0, sırtı v1'e iner. alt: taş taş iki renk.</summary>
        static void Mould(FacGeo g, Fr F, float uc, float hw, float ya, float sp, float e0, float e1, float v0, float v1, Color c, float sd, int N = 6, Color? alt = null)
        {
            var nn = new Vector3(-F.vx, 0, -F.vz); foreach (int s in new[] { -1, 1 }) for (int e = 0; e < N; e++)
                {
                    float f0 = e / (float)N, f1 = (e + 1f) / N; Vector2 a = ArcP(uc, hw, ya, sp, s, f0, e0), b = ArcP(uc, hw, ya, sp, s, f1, e0), d = ArcP(uc, hw, ya, sp, s, f0, e1), h = ArcP(uc, hw, ya, sp, s, f1, e1); var k = alt.HasValue && e % 2 == 1 ? alt.Value : c; Vector4 T(Vector2 p) => new Vector4(p.x, p.y, sd);
                    g.Q(F.P3(a.x, v0, a.y), F.P3(b.x, v0, b.y), F.P3(h.x, v0, h.y), F.P3(d.x, v0, d.y), nn, k, T(a), T(b), T(h), T(d), default);
                    var t = h - d; var m = new Vector3(F.ux * t.y * s, Mathf.Abs(t.x), F.uz * t.y * s).normalized; g.Q(F.P3(d.x, v0, d.y), F.P3(h.x, v0, h.y), F.P3(h.x, v1, h.y), F.P3(d.x, v1, d.y), m, k, T(d), T(h), T(h), T(d), default);
                    t = b - a; m = -new Vector3(F.ux * t.y * s, Mathf.Abs(t.x), F.uz * t.y * s).normalized; g.Q(F.P3(a.x, v0, a.y), F.P3(b.x, v0, b.y), F.P3(b.x, v1, b.y), F.P3(a.x, v1, a.y), m, Mx(k, .75f), T(a), T(b), T(b), T(a), default);
                }
        }
        /// <summary>Düşey düzlemde halka (oya dairesi, gül pencere kasnağı).</summary>
        static void Ring(FacGeo g, Fr F, float uc, float yc, float r0, float r1, float v, Color c, float sd, int N = 12, float depth = 0)
        {
            var nn = new Vector3(-F.vx, 0, -F.vz); for (int k = 0; k < N; k++)
            {
                float a = k * 2 * Mathf.PI / N, b = a + 2 * Mathf.PI / N; Vector3 P(float an, float r, float w) => F.P3(uc + Mathf.Cos(an) * r, w, yc + Mathf.Sin(an) * r); g.Q(P(a, r0, v), P(b, r0, v), P(b, r1, v), P(a, r1, v), nn, c, new Vector4(a, r0, sd), new Vector4(b, r0, sd), new Vector4(b, r1, sd), new Vector4(a, r1, sd), default);
                if (depth <= 0) continue; float m = (a + b) / 2; var q = new Vector3(F.ux * Mathf.Cos(m), Mathf.Sin(m), F.uz * Mathf.Cos(m)); g.Q(P(a, r0, v), P(b, r0, v), P(b, r0, v + depth), P(a, r0, v + depth), -q, Mx(c, .75f), default, default, default, default, default); g.Q(P(a, r1, v), P(b, r1, v), P(b, r1, v + depth), P(a, r1, v + depth), q, c, default, default, default, default, default);
            }
        }
        /// <summary>Eğik ince çubuk (gül ışınları): iki nokta arası, w kalınlık.</summary>
        static void Spoke(FacGeo g, Fr F, Vector2 a, Vector2 b, float w, float v, Color c, float sd) { var d = (b - a).normalized * w / 2; var p = new Vector2(-d.y, d.x); g.Q(F.P3(a.x + p.x, v, a.y + p.y), F.P3(b.x + p.x, v, b.y + p.y), F.P3(b.x - p.x, v, b.y - p.y), F.P3(a.x - p.x, v, a.y - p.y), new Vector3(-F.vx, 0, -F.vz), c, default, default, default, default, default); }
        /// <summary>Üçgen alınlık: taban u0–u1, y; tepe yt; ön yüz v0, sırtı v1.</summary>
        static void Gablet(FacGeo g, Fr F, float u0, float u1, float y, float yt, float v0, float v1, Color c, Color cope, float sd)
        {
            float um = (u0 + u1) / 2; var nn = new Vector3(-F.vx, 0, -F.vz); g.Tri(F.P3(u0, v0, y), F.P3(u1, v0, y), F.P3(um, v0, yt), nn, c, sd); g.Tri(F.P3(u0, v1, y), F.P3(u1, v1, y), F.P3(um, v1, yt), -nn, c, sd);
            foreach (var (a, s) in new[] { (u0, -1f), (u1, 1f) }) { var n = new Vector3(F.ux * s * (yt - y), Mathf.Abs(um - a), F.uz * s * (yt - y)).normalized; float o = .07f; g.Q(F.P3(a + s * o, v0 - .06f, y), F.P3(um, v0 - .06f, yt + o * 1.6f), F.P3(um, v1 + .06f, yt + o * 1.6f), F.P3(a + s * o, v1 + .06f, y), n, cope, default, default, default, default, default); g.Q(F.P3(a + s * o, v0 - .06f, y), F.P3(um, v0 - .06f, yt + o * 1.6f), F.P3(um, v0 - .06f, yt - .16f), F.P3(a - s * .12f, v0 - .06f, y), nn, cope, default, default, default, default, default); }
        }
        /// <summary>Fial: gövde, dört yüzünde minik alınlık, külah; yakında köşe tomurcukları, tepede çiçek (finial).</summary>
        static void Pinnacle(Dt t, float cx, float cz, float r, float y0, float ys, float h, Color c, float sd)
        {
            var g = t.g; var F = new Fr(cx, cz, 1, 0, 0, 1); FB4(g, F, -r, r, -r, r, y0, ys, c, sd); Spire(g, cx, cz, r * .92f, ys, h, Mx(c, .92f), sd);
            foreach (var G in new[] { new Fr(cx, cz - r, 1, 0, 0, 1), new Fr(cx, cz + r, -1, 0, 0, -1), new Fr(cx - r, cz, 0, -1, 1, 0), new Fr(cx + r, cz, 0, 1, -1, 0) }) g.Tri(G.P3(-r * 1.1f, -.04f, ys - .05f), G.P3(r * 1.1f, -.04f, ys - .05f), G.P3(0, -.04f, ys + r * 2.4f), new Vector3(-G.vx, 0, -G.vz), Mx(c, 1.06f), sd);
            if (!t.near) return; for (int k = 1; k < 5; k++) { float f = k / 5f, q = r * .92f * (1 - f); foreach (var (a, b) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) FB4(g, F, a * q - .05f, a * q + .05f, b * q - .05f, b * q + .05f, ys + h * f - .05f, ys + h * f + .06f, c, sd); }
            FB4(g, F, -.1f, .1f, -.1f, .1f, ys + h - .12f, ys + h + .04f, c, sd); FB4(g, F, -.04f, .04f, -.04f, .04f, ys + h, ys + h + .28f, c, sd);
        }

        // ---------- döneme göre duvar ----------
        static void GothicP(Dt t, int per, Fr F, float L, float y0, float y1, int fl, float bay, Color c, float cor, Color c2)
        {
            var g = t.g; float sd = Geo.TH(F.ox, F.oz, 931), a = cor > 0 ? cor * .62f : 0; int n = Mathf.Max(1, Mathf.RoundToInt((L - 2 * a) / bay)); float w = (L - 2 * a) / n, bs = y0 < 1 ? 1.2f : .4f, H = (y1 - y0 - bs) / fl; Color d = Mx(c, .86f), hi = per >= GP_COURTS ? c2 : Mx(c, 1.07f), dark = Ct.Hex(0x3a3733); bool near = t.near;
            FW(g, F, 0, L, -.05f, y0, y1, c, sd); FB(g, F, 0, L, -.3f, -.05f, y0, y0 + bs, per == GP_POLY ? hi : d, sd, 15);
            // payandalar
            for (int k = 0; k <= n; k++)
            {
                if (cor > 0 && (k == 0 || k == n)) continue; float u = a + k * w, r = per == GP_DECO ? .3f : .27f; if (k == 0) u += r; if (k == n) u -= r; float ys = y0 + (y1 - y0) * (per == GP_EARLY ? .7f : .58f);
                if (per == GP_EARLY) { FB(g, F, u - r, u + r, -.42f, -.05f, y0, ys, c, sd, 7); Sl(u, r, ys, ys + .55f, -.42f, -.2f); FB(g, F, u - r, u + r, -.2f, -.05f, ys, y1 - .5f, c, sd, 7); Sl(u, r, y1 - .5f, y1 - .2f, -.2f, -.06f); }
                else if (per == GP_DECO)
                {
                    FB(g, F, u - r, u + r, -.52f, -.05f, y0, ys, c, sd, 7); Gablet(g, F, u - r, u + r, ys, ys + .85f, -.52f, -.1f, c, hi, sd); FB(g, F, u - r * .85f, u + r * .85f, -.34f, -.05f, ys, y1 + .5f, c, sd, 7); var p = F.P(u, -.14f); Pinnacle(t, p.x, p.y, .24f, y1 + .1f, y1 + 1.6f, 2.5f, hi, sd);
                    if (near) { FB(g, F, u - .13f, u + .13f, -.5f - .035f, -.5f, y0 + bs + .5f, ys - .5f, d, sd, 1); }
                }
                else if (per == GP_COURTS) { FB(g, F, u - r * .8f, u + r * .8f, -.36f, -.05f, y0, y1 - .9f, c, sd, 7); Sl(u, r * .8f, y1 - .9f, y1 - .3f, -.36f, -.08f); }
                else FB(g, F, u - .22f, u + .22f, -.2f, -.05f, y0 + bs, y1, c, sd, 7);
            }
            void Sl(float u, float r, float ya, float yb, float va, float vb) => g.Q(F.P3(u - r, va, ya), F.P3(u + r, va, ya), F.P3(u + r, vb, yb), F.P3(u - r, vb, yb), new Vector3(-F.vx * (yb - ya), vb - va, -F.vz * (yb - ya)).normalized, hi, new Vector4(0, ya, sd), new Vector4(2 * r, ya, sd), new Vector4(2 * r, yb, sd), new Vector4(0, yb, sd), default);

            for (int q = 0; q < fl; q++)
            {
                float yb = y0 + bs + q * H, id0 = q * 7; FB(g, F, 0, L, -.2f, -.05f, yb - .1f, yb + .08f, hi, sd, 27);
                for (int k = 0; k < n; k++)
                {
                    float uc = a + (k + .5f) * w, id = Geo.TH(F.ox + k, F.oz + q, 932);
                    if (per == GP_EARLY)
                    {   // kademeli mızrak pencereler: 5 / 3 / 2'li, aralarında ince sütunce
                        int m = w > 9 ? 5 : w > 3.4f ? 3 : 2; float s = Mathf.Min(1.85f, (w - .9f) / m), hw = s * .31f, w0 = yb + Mathf.Min(1.5f, H * .24f), wt = yb + H - .75f; if (wt - w0 < 1.4f) continue;
                        for (int e = 0; e < m; e++)
                        {
                            float o = e - (m - 1) / 2f, u = uc + o * s, y = wt - (m == 2 ? 0 : Mathf.Abs(o) * Mathf.Min(1.1f, H * .13f)), sp = hw * 2.5f; GWin(g, F, u, hw, w0, y, sp, -.075f, -.12f, c, dark, 4, id, sd, near ? 5 : 3); Mould(g, F, u, hw, y - sp, sp, .02f, .17f, -.22f, -.05f, hi, sd, near ? 6 : 3);
                            if (!near) continue; foreach (int z in new[] { -1, 1 }) { float us = u + z * (hw + .1f); FB(g, F, us - .055f, us + .055f, -.2f, -.05f, w0, y - sp, hi, sd, 7); FB(g, F, us - .09f, us + .09f, -.24f, -.05f, y - sp - .14f, y - sp + .02f, hi, sd); FB(g, F, us - .08f, us + .08f, -.23f, -.05f, w0, w0 + .14f, hi, sd, 15); }
                        }
                        FB(g, F, uc - m * s / 2 - .05f, uc + m * s / 2 + .05f, -.26f, -.05f, w0 - .16f, w0, hi, sd, 27);
                    }
                    else if (per == GP_DECO)
                    {   // geniş pencere: gözler, alt kemercikler, tepede büyük daire ve dört yapraklı oya
                        float hw = Mathf.Max(.5f, w / 2 - .68f), sp = hw * 1.45f, w0 = yb + Mathf.Min(1.3f, H * .22f), wt = yb + H - .5f, ya = wt - sp; if (ya - w0 < .6f) { sp = Mathf.Max(.8f, (wt - w0) * .5f); ya = wt - sp; }
                        GWin(g, F, uc, hw, w0, wt, sp, -.075f, -.13f, c, dark, 4, id, sd); Mould(g, F, uc, hw, ya, sp, 0, .2f, -.28f, -.05f, hi, sd, near ? 7 : 4); foreach (int z in new[] { -1, 1 }) FB(g, F, uc + z * (hw + .1f) - .1f, uc + z * (hw + .1f) + .1f, -.28f, -.05f, w0, ya, hi, sd, 7);
                        float cy = ya + sp * .43f, cr = hw * .43f; Ring(g, F, uc, cy, cr - .08f, cr + .05f, -.17f, hi, sd, near ? 14 : 8); FB(g, F, uc - .06f, uc + .06f, -.18f, -.05f, w0, cy - cr, hi, sd, 7);
                        FB(g, F, uc - hw - .2f, uc + hw + .2f, -.32f, -.05f, w0 - .18f, w0, hi, sd, 27); if (!near) continue;
                        int li = hw > 1.35f ? 2 : 1; foreach (int z in new[] { -1, 1 })
                        {
                            float c2_ = uc + z * hw / 2, h2 = hw / 2 - .05f, s2 = h2 * 1.5f; Mould(g, F, c2_, h2, ya - .1f, s2, -.09f, .02f, -.17f, -.08f, hi, sd, 5); if (li == 2) { FB(g, F, c2_ - .04f, c2_ + .04f, -.15f, -.05f, w0, ya + s2 * .25f, hi, sd, 7); foreach (int y in new[] { -1, 1 }) Mould(g, F, c2_ + y * h2 / 2, h2 / 2 - .02f, ya - .35f, h2 * .75f, -.05f, .02f, -.15f, -.08f, hi, sd, 4); Ring(g, F, c2_, ya + s2 * .42f, h2 * .26f, h2 * .26f + .06f, -.15f, hi, sd, 10); }
                        }
                        for (int e = 0; e < 4; e++) { float an = e * Mathf.PI / 2 + Mathf.PI / 4; Ring(g, F, uc + Mathf.Cos(an) * cr * .42f, cy + Mathf.Sin(an) * cr * .42f, cr * .33f, cr * .33f + .05f, -.16f, hi, sd, 9); }
                        // pencere altında üç yapraklı kör kemer dizisi
                        if (q == 0 && w0 - yb > .9f) { int m = Mathf.Max(3, Mathf.RoundToInt(w / .95f)); float s = (w - .7f) / m; for (int e = 0; e < m; e++) { float u = uc - (w - .7f) / 2 + (e + .5f) * s; Mould(g, F, u, s * .36f, w0 - .55f, s * .36f, 0, .07f, -.16f, -.05f, hi, sd, 4); FB(g, F, u + s / 2 - .04f, u + s / 2 + .04f, -.16f, -.05f, yb + .08f, w0 - .5f, hi, sd, 7); } }
                    }
                    else if (per == GP_COURTS)
                    {   // Kraliyet Mahkemeleri: ortak kemer altında ikiz mızrak ve tek daire; zemin katta açıklıklı galeri
                        float hw = Mathf.Min(1.25f, w / 2 - .55f), sp = hw * 1.25f, w0 = yb + (q == 0 && y0 < 1 ? .15f : Mathf.Min(.95f, H * .2f)), wt = yb + H - .6f, ya = wt - sp; if (ya - w0 < .5f) { wt = yb + H - Mathf.Min(.6f, H * .16f); sp = Mathf.Min(sp, (wt - w0) * .58f); hw = Mathf.Min(hw, sp / 1.08f); ya = wt - sp; }   // alçak kat: kemer küçülür, pencere atlanmaz
                        GWin(g, F, uc, hw, w0, wt, sp, -.075f, -.13f, c, dark, 4, id, sd, near ? 5 : 3); Mould(g, F, uc, hw, ya, sp, 0, .24f, -.24f, -.05f, hi, sd, near ? 6 : 3); FB(g, F, uc - .07f, uc + .07f, -.2f, -.05f, w0, ya + sp * .12f, hi, sd, 7); FB(g, F, uc - hw - .2f, uc + hw + .2f, -.26f, -.05f, w0 - .14f, w0, hi, sd, 27); if (!near) continue;
                        foreach (int z in new[] { -1, 1 }) { Mould(g, F, uc + z * hw / 2, hw / 2 - .05f, ya - .05f, hw * .62f, -.07f, .03f, -.17f, -.08f, hi, sd, 5); float us = uc + z * (hw + .1f); FB(g, F, us - .08f, us + .08f, -.24f, -.05f, w0, ya, hi, sd, 7); FB(g, F, us - .14f, us + .14f, -.3f, -.05f, ya - .18f, ya, hi, sd); } Ring(g, F, uc, ya + sp * .5f, hw * .2f, hw * .2f + .08f, -.17f, hi, sd, 10);
                    }
                    else
                    {   // St Pancras: ikiz ya da üçüz pencere, kırmızı-beyaz kemer taşları, granit sütunce
                        int m = w > 3.6f ? 3 : 2; float s = (w - .9f) / m, hw = s * .36f, sp = hw * 1.25f, w0 = yb + Mathf.Min(1, H * .22f), wt = yb + H - .75f - (q % 2) * .1f; if (wt - w0 < 1.2f) continue;
                        for (int e = 0; e < m; e++) { float u = uc + (e - (m - 1) / 2f) * s; GWin(g, F, u, hw, w0, wt, sp, -.075f, -.12f, c, Ct.Hex(0x3d2f28), 2, Mathf.Repeat(id + e * .37f, 1), sd, near ? 5 : 3); Mould(g, F, u, hw, wt - sp, sp, 0, .24f, -.14f, -.05f, hi, sd, near ? 7 : 3, Mx(c, .8f)); if (near && e > 0) FB(g, F, u - s / 2 - .06f, u - s / 2 + .06f, -.2f, -.05f, w0, wt - sp, Mt(Ct.Hex(0x7d6f6a), FacGeo.STONE), sd, 7); }
                        FB(g, F, uc - m * s / 2, uc + m * s / 2, -.22f, -.05f, w0 - .16f, w0, hi, sd, 27); FB(g, F, 0 + a + k * w, a + (k + 1) * w, -.09f, -.05f, wt - sp - .12f, wt - sp + .1f, hi, sd, 25);
                    }
                }
            }
            // üst bitiş
            if (per == GP_EARLY) { FB4(g, F, 0, L, -.24f, .25f, y1 - .12f, y1 + .1f, hi, sd); FB4(g, F, 0, L, -.12f, .18f, y1 + .1f, y1 + .8f, c, sd); FB4(g, F, 0, L, -.18f, .24f, y1 + .8f, y1 + .94f, hi, sd); if (near) for (float u = .3f; u < L; u += .62f) FB(g, F, u - .11f, u + .11f, -.22f, -.05f, y1 - .42f, y1 - .12f, d, sd, 23); }
            else if (per == GP_DECO)
            {
                FB4(g, F, 0, L, -.3f, .25f, y1 - .14f, y1 + .1f, hi, sd); FB4(g, F, 0, L, -.12f, .12f, y1 + .1f, y1 + .28f, c, sd); FB4(g, F, 0, L, -.16f, .16f, y1 + .95f, y1 + 1.1f, hi, sd);   // ajurlu korkuluk
                int m = Mathf.Max(2, Mathf.RoundToInt(L / .72f)); float s = L / m; for (int k = 0; k <= m; k++) { float u = Mathf.Clamp(k * s, .06f, L - .06f); if (near || k % 2 == 0) FB4(g, F, u - .06f, u + .06f, -.08f, .08f, y1 + .28f, y1 + .95f, c, sd); if (near && k < m) Ring(g, F, (k + .5f) * s, y1 + .615f, .2f, .29f, 0, hi, sd, 8); }
            }
            else if (per == GP_COURTS)
            {   // korniş, alçak korkuluk; her ikinci aksta dik üçgen alınlık ve küçük pencere
                FB4(g, F, 0, L, -.32f, .2f, y1 - .2f, y1 + .06f, hi, sd); FB4(g, F, 0, L, -.12f, .12f, y1 + .06f, y1 + .7f, c, sd); FB4(g, F, 0, L, -.17f, .17f, y1 + .7f, y1 + .82f, hi, sd); if (near) for (float u = .35f; u < L; u += .7f) FB(g, F, u - .13f, u + .13f, -.28f, -.05f, y1 - .5f, y1 - .2f, hi, sd, 23);
                for (int k = 1; k < n; k += 2) { float uc = a + (k + .5f) * w, hw = Mathf.Min(1.5f, w * .42f); FB(g, F, uc - hw, uc + hw, -.16f, .5f, y1, y1 + 1.5f, c, sd, 7); GWin(g, F, uc, .42f, y1 + .5f, y1 + 2, .75f, -.2f, -.22f, c, dark, 4, .3f, sd, 3); Gablet(g, F, uc - hw, uc + hw, y1 + 1.5f, y1 + 1.5f + hw * 1.9f, -.16f, .5f, c, hi, sd); var p = F.P(uc, .1f); if (near) FB4(g, new Fr(p.x, p.y, 1, 0, 0, 1), -.07f, .07f, -.07f, .07f, y1 + 1.5f + hw * 1.9f, y1 + 2.1f + hw * 1.9f, hi, sd); }
            }
            else
            {
                if (y0 < 1 && H > 4.5f) for (int k = 1; k < n; k += 3)
                    {   // basamaklı alınlıklı çatı penceresi
                        float uc = a + (k + .5f) * w, hw = Mathf.Min(1.35f, w * .4f); FB(g, F, uc - hw, uc + hw, -.2f, .9f, y1 + .1f, y1 + 2.4f, c, sd, 7); GWin(g, F, uc, .55f, y1 + .8f, y1 + 2.7f, .7f, -.23f, -.25f, c, Ct.Hex(0x3d2f28), 2, .4f, sd, 3); Mould(g, F, uc, .55f, y1 + 2, .7f, 0, .2f, -.3f, -.2f, hi, sd, near ? 6 : 3, Mx(c, .8f));
                        for (int s = 0; s < 4; s++) { float q = hw * (1 - s * .25f), y = y1 + 2.4f + s * .55f; FB(g, F, uc - q, uc + q, -.2f, .3f, y, y + .55f, c, sd, 7); FB(g, F, uc - q - .05f, uc + q + .05f, -.26f, .36f, y + .5f, y + .62f, hi, sd); }
                    }
                FB4(g, F, 0, L, -.3f, .2f, y1 - .25f, y1, hi, sd); FB4(g, F, 0, L, -.16f, .14f, y1, y1 + .5f, c, sd); FB4(g, F, 0, L, -.2f, .18f, y1 + .5f, y1 + .62f, hi, sd); if (near) for (float u = .3f; u < L; u += .55f) FB(g, F, u - .12f, u + .12f, -.26f, -.05f, y1 - .5f, y1 - .25f, c, sd, 23); }
        }

        // ---------- Neo-Gotik kurum yapıları ----------
        /// <summary>Mevcut parselde Neo-Gotik kurum binası (okul, banka, hukuk yapısı): yalnız Westminster ve City, yalnız dükkânsız, geniş, iki sokağa bakan köşe. Sıradan sıra ev almaz.</summary>
        static int GothLot(Bld b, int q)
        {
            if (!GothicOn || q != Q_WEST && q != Q_CITY || b.tower || b.plainFront || b.free || b.cw > 0 || b.gq >= 0 || b.step > 0 || b.n < 3 || b.n > 6 || b.st != MANS && b.st != STON && b.st != VICT || Mathf.Min(b.w, b.d) < 8.5f || b.w * b.d < 95) return 0;
            int s = 0; foreach (var f in b.f) { if (f.shop) return 0; if (f.kind == 1) s++; } if (s < 2 || Geo.TH(b.cx, b.cz, 1501) > .4f) return 0; return q == Q_WEST ? GP_COURTS : GP_POLY;
        }
        static void GothPal(Bld b) { if (b.goth == GP_POLY) { b.wall = Mt(Ct.Hex(b.seed < .5f ? 0x99493a : 0xa3573f), FacGeo.BRICK); b.trim = Mt(Ct.Hex(0xd8ccb2), FacGeo.STONE); } else { b.wall = Mt(Ct.Hex(b.seed < .5f ? 0xcdc3ad : 0xc2b69c), FacGeo.STONE); b.trim = Mt(Ct.Hex(0xe0d8c5), FacGeo.STONE); } }
        static void GothFacade(Dt t, Bld b, BFace f)
        {
            GothicP(t, b.goth, f.F, f.len, b.yb, b.Top, b.n, 3.3f, b.wall, 0, b.trim); if (!f.main) return; int nb = Mathf.Max(1, Mathf.RoundToInt(f.len / 3.3f)); float uc = f.len / nb * (nb / 2 + .5f); FB(t.g, f.F, uc - 1.5f, uc + 1.5f, -.17f, -.05f, b.yb, b.fy[1] - .1f, b.wall, b.seed, 7); Portal(t, new Fr(f.F.ox - f.F.vx * .12f, f.F.oz - f.F.vz * .12f, f.F.ux, f.F.uz, f.F.vx, f.F.vz), uc, 1.5f, Mathf.Min(3.3f, b.fy[1] - .5f), b.wall, b.trim, b.seed, false);
        }

        // ---------- Kraliyet Mahkemeleri, St Pancras ----------
        static readonly Color gothSlate = Ct.Hex(0x4f555c);
        /// <summary>Pişirilmiş düz çatı kutusunu örten dik arduvaz çatı: alt dik yamaç, üstte kırma, mahyada demir tarak. (bx0..) kutunun kendisi, over: saçağın dışa payı.</summary>
        static void GothRoof(Ctx x, float bx0, float bz0, float bx1, float bz1, float y0, float y1, float over, float k, Color sl)
        {
            const float M = .06f; Vector3 P(float a, float y, float b) => new Vector3(a, y, b); float ax = bx0 - over, bx = bx1 + over, az = bz0 - over, bz = bz1 + over, cx0 = bx0 - M, cx1 = bx1 + M, cz0 = bz0 - M, cz1 = bz1 + M, h = (cz1 - cz0) / 2, zm = (cz0 + cz1) / 2, yt = y1 + M, yr = yt + h * k;
            Rq(x.S, P(ax, y0, az), P(bx, y0, az), P(cx1, yt, cz0), P(cx0, yt, cz0), sl); Rq(x.S, P(ax, y0, bz), P(bx, y0, bz), P(cx1, yt, cz1), P(cx0, yt, cz1), sl); Rq(x.S, P(ax, y0, az), P(ax, y0, bz), P(cx0, yt, cz1), P(cx0, yt, cz0), sl); Rq(x.S, P(bx, y0, az), P(bx, y0, bz), P(cx1, yt, cz1), P(cx1, yt, cz0), sl);
            float r0 = cx0 + h * .7f, r1 = cx1 - h * .7f; Rq(x.S, P(cx0, yt, cz0), P(cx1, yt, cz0), P(r1, yr, zm), P(r0, yr, zm), sl); Rq(x.S, P(cx0, yt, cz1), P(cx1, yt, cz1), P(r1, yr, zm), P(r0, yr, zm), sl); Rq(x.S, P(cx0, yt, cz0), P(cx0, yt, cz1), P(r0, yr, zm), P(r0, yr, zm - .01f), sl); Rq(x.S, P(cx1, yt, cz0), P(cx1, yt, cz1), P(r1, yr, zm), P(r1, yr, zm - .01f), sl);
            var F = new Fr(r0, zm, 1, 0, 0, 1); float L = r1 - r0; FB4(facS, F, 0, L, -.12f, .12f, yr - .1f, yr + .1f, Mt(fLead, FacGeo.METAL), .2f); x.det.Add(t => Rail(t.r, F, 0, L, 0, yr + .1f, .7f, fIron, 2));
        }
        /// <summary>Külah kabuğu ve iki yanında küçük çatı penceresi.</summary>
        static void GothSpire(Dt t, float cx, float cz, float r, float y, float h, Color sl, Color hi, float sd)
        {
            Spire(t.g, cx, cz, r, y, h, Mt(sl, FacGeo.CONC), sd); var F = new Fr(cx, cz, 1, 0, 0, 1); FB4(t.g, F, -r - .1f, r + .1f, -r - .1f, r + .1f, y - .14f, y + .1f, hi, sd); FB4(t.g, F, -.05f, .05f, -.05f, .05f, y + h - .2f, y + h + 1.1f, Mt(Ct.Hex(0x8c7a45), FacGeo.METAL), sd); if (r < 1.8f) return;
            foreach (var G in new[] { new Fr(cx, cz - r, 1, 0, 0, 1), new Fr(cx, cz + r, -1, 0, 0, -1), new Fr(cx - r, cz, 0, -1, 1, 0), new Fr(cx + r, cz, 0, 1, -1, 0) }) { float v = r * .12f, w = r * .2f, y2 = y + h * .1f; FB(t.g, G, -w, w, v - .15f, v + r * .25f, y2, y2 + h * .11f, hi, sd, 7); FW(t.g, G, -w * .55f, w * .55f, v - .17f, y2 + .1f, y2 + h * .1f, Mt(Ct.Hex(0x2b2825), FacGeo.CONC), sd); Gablet(t.g, G, -w, w, y2 + h * .11f, y2 + h * .11f + w * 2.1f, v - .15f, v + r * .25f, hi, hi, sd); }
        }
        /// <summary>Royal Courts of Justice (G. E. Street, 1882): 13. yy canlandırması; Portland taşı, ikiz mızraklar, dik alınlıklar, külahlı kuleler, tepede sivri fleş.</summary>
        static void RoyalCourts(Ctx x)
        {
            Color c = Mt(Ct.Hex(0xcfc7b3), FacGeo.STONE), hi = Mt(Ct.Hex(0xe2dbc9), FacGeo.STONE); Period(GP_COURTS, hi); Around(x, 75, 146, 117, 164.12f, 0, 16, 3, 4.2f, c, true, 15);
            foreach (float u in new[] { 76.6f, 86.6f, 100.6f, 110.6f }) { Around(x, u, 164, u + 4.8f, 169, 0, 23, 5, 4.8f, c, true, 14); x.det.Add(t => GothSpire(t, u + 2.4f, 166.5f, 2.3f, 23.1f, 10.5f, gothSlate, hi, .3f)); }
            Around(x, 92.4f, 157, 99.6f, 166.12f, 16, 33, 3, 3.6f, c, true, 15); Period(GP_OLD); GothRoof(x, 76, 147, 116, 163, 15.9f, 19.5f, .85f, .75f, gothSlate);
            x.det.Add(t => { GothSpire(t, 96, 161.5f, 3.75f, 33.1f, 16.6f, gothSlate, hi, .4f); foreach (float a in new[] { 92.6f, 99.4f }) foreach (float b in new[] { 157.2f, 165.9f }) Pinnacle(t, a, b, .38f, 31, 35, 4, hi, .4f); });
            var F = new Fr(99.6f, 166.12f, -1, 0, 0, -1); x.det.Add(t =>
            {   // ana giriş: derin kapı, üstünde gül pencere ve heykel sırası
                const float L = 7.2f; float sd = .37f; var g = t.g; FW(g, F, 0, L, -.05f, 0, 16, c, sd); FB(g, F, 0, L, -.3f, -.05f, 0, 1.1f, hi, sd, 15); Portal(t, F, L / 2, 3.2f, 6.2f, c, hi, sd, true); foreach (float u in new[] { .4f, L - .4f }) { FB(g, F, u - .36f, u + .36f, -.48f, -.05f, 0, 13.5f, c, sd, 7); Gablet(g, F, u - .36f, u + .36f, 13.5f, 14.7f, -.48f, -.05f, c, hi, sd); }
                FB(g, F, 0, L, -.24f, -.05f, 9.3f, 9.5f, hi, sd, 27); Rose(t, F, L / 2, 12.4f, 2.3f, c, hi, sd); FB(g, F, 0, L, -.3f, -.05f, 15.5f, 15.9f, hi, sd);
            });
        }
        /// <summary>St Pancras (G. G. Scott, 1873): çok renkli Viktorya Gotiği; kırmızı tuğla, taş kuşak, iki renkli kemer taşları, basamaklı alınlıklar, demir mahya tarağı, saat kulesi.</summary>
        static void StPancras(Ctx x)
        {
            Color c = Mt(Ct.Hex(0x9e4b38), FacGeo.BRICK), hi = Mt(Ct.Hex(0xddd0b4), FacGeo.STONE); Period(GP_POLY, hi); Around(x, 74.95f, -469.08f, 117.05f, -459.86f, 0, 22, 4, 3.5f, c, true, 15); Around(x, 109, -468, 116, -461, 24, 41.4f, 3, 3.5f, c, true, 15); Period(GP_OLD);
            GothRoof(x, 75.5f, -468.5f, 116.5f, -460.5f, 21.9f, 25, .42f, 1.05f, gothSlate); x.det.Add(t =>
            {
                for (int k = 0; k < 4; k++) GothSpire(t, 78 + 8 * k, -464.5f, 1.6f, 24.9f, 8, gothSlate, hi, .2f); GothSpire(t, 112.5f, -464.5f, 3.95f, 52.1f, 17, gothSlate, hi, .3f);
                foreach (float a in new[] { 109.05f, 115.95f }) foreach (float b in new[] { -467.95f, -461.05f }) { var P = new Fr(a, b, 1, 0, 0, 1); FB4(t.g, P, -.5f, .5f, -.5f, .5f, 24, 52, c, .3f); for (float y = 27; y < 52; y += 4.9f) FB4(t.g, P, -.58f, .58f, -.58f, .58f, y, y + .4f, hi, .3f); Pinnacle(t, a, b, .55f, 52, 54.6f, 4.6f, hi, .3f); }
                foreach (var F in new[] { new Fr(109, -468, 1, 0, 0, 1), new Fr(116, -461, -1, 0, 0, -1), new Fr(109, -461, 0, -1, 1, 0), new Fr(116, -468, 0, 1, -1, 0) })
                {   // saatin çevresi: taş çerçeve, üstünde kör kemer dizisi
                    var g = t.g; const float sd = .3f; FB(g, F, .5f, 6.5f, -.3f, 0, 41.5f, 42.2f, hi, sd); FB(g, F, .5f, 6.5f, -.3f, 0, 47.8f, 48.4f, hi, sd); foreach (float u in new[] { .7f, 6.3f }) FB(g, F, u - .22f, u + .22f, -.26f, 0, 42.2f, 47.8f, hi, sd, 7); FW(g, F, .5f, 6.5f, -.06f, 48.4f, 52, c, sd); for (int k = 0; k < 5; k++) { float u = 1.3f + k * 1.1f; FB(g, F, u - .32f, u + .32f, -.08f, 0, 48.8f, 50.4f, Mt(Ct.Hex(0x2e2623), FacGeo.CONC), sd, 1); Mould(g, F, u, .32f, 50.2f, .55f, 0, .18f, -.2f, -.06f, hi, sd, t.near ? 5 : 3, Mx(c, .8f)); } FB(g, F, .3f, 6.7f, -.35f, 0, 51.5f, 52.05f, hi, sd);
                }
                var A = new Fr(117.05f, -459.92f, -1, 0, 0, -1); Portal(t, A, 4.5f, 3, 5.4f, c, hi, .3f, true); Portal(t, A, 31.6f, 2.6f, 4.9f, c, hi, .5f, true);
            });
        }

        // ---------- Westminster Abbey ----------
        /// <summary>Gül pencere: cam karenin köşeleri duvarla örtülür; iki kasnak, ışınlar, dış sırada daireler.</summary>
        static void Rose(Dt t, Fr F, float uc, float yc, float r, Color wall, Color hi, float sd)
        {
            var g = t.g; Win(g, F, uc - r, uc + r, -.075f, yc - r, yc + r, Ct.Hex(0x3a3733), 4, .37f); var nn = new Vector3(-F.vx, 0, -F.vz); const int N = 16;
            for (int k = 0; k < N; k++) { float a = k * 2 * Mathf.PI / N, b = a + 2 * Mathf.PI / N; Vector2 C(float an) => new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * r; Vector2 S(float an) { var c = C(an); return c * (r / Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.y))) * 1.02f; } Vector3 P(Vector2 p) => F.P3(uc + p.x, -.13f, yc + p.y); Vector4 T(Vector2 p) => new Vector4(uc + p.x, yc + p.y, sd); g.Q(P(C(a)), P(C(b)), P(S(b)), P(S(a)), nn, wall, T(C(a)), T(C(b)), T(S(b)), T(S(a)), default); }
            Ring(g, F, uc, yc, r - .06f, r + .24f, -.32f, hi, sd, t.near ? 24 : 12, .27f); Ring(g, F, uc, yc, r * .2f, r * .2f + .12f, -.2f, hi, sd, t.near ? 12 : 8); if (t.near) Ring(g, F, uc, yc, r * .6f, r * .6f + .09f, -.19f, hi, sd, 20);
            int m = t.near ? 12 : 6; for (int k = 0; k < m; k++) { float a = k * 2 * Mathf.PI / m; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var o = new Vector2(uc, yc); Spoke(g, F, o + d * r * .22f, o + d * r * .97f, .11f, -.18f, hi, sd); if (!t.near) continue; float b = a + Mathf.PI / m; Ring(g, F, uc + Mathf.Cos(b) * r * .79f, yc + Mathf.Sin(b) * r * .79f, r * .13f, r * .13f + .06f, -.17f, hi, sd, 9); }
        }
        /// <summary>Kademeli sivri kemerli ana kapı: iç içe silmeler, sütunceler, çift kanat, üstte alınlık.</summary>
        static void Portal(Dt t, Fr F, float uc, float w, float h, Color c, Color hi, float sd, bool gable)
        {
            var g = t.g; float hw = w / 2, sp = hw * 1.5f, ya = h - sp; Color dk = Mx(c, .55f); FB(g, F, uc - hw - .75f, uc + hw + .75f, -.12f, -.05f, .25f, h + .2f, c, sd, 7);
            GWin(g, F, uc, hw, .25f, h, sp, -.125f, -.14f, c, dk, 4, .2f, sd); FB(g, F, uc - hw, uc + hw, -.135f, -.12f, .25f, ya - .1f, Mt(Ct.Hex(0x3b2a1f), FacGeo.CONC), sd, 1); FB(g, F, uc - .1f, uc + .1f, -.24f, -.1f, .25f, ya + .1f, hi, sd, 7); FB(g, F, uc - hw, uc + hw, -.22f, -.1f, ya - .15f, ya + .05f, hi, sd);
            for (int k = 0; k < 3; k++) { float e0 = .02f + k * .24f, v = -.2f - k * .13f; Mould(g, F, uc, hw, ya, sp, e0, e0 + .24f, v, -.1f, k % 2 == 0 ? hi : c, sd, t.near ? 8 : 5); foreach (int z in new[] { -1, 1 }) { float u = uc + z * (hw + e0 + .12f); FB(g, F, u - .1f, u + .1f, v, -.1f, .25f, ya, k % 2 == 0 ? hi : c, sd, 7); if (t.near) { FB(g, F, u - .13f, u + .13f, v - .05f, -.1f, ya - .22f, ya, hi, sd); FB(g, F, u - .13f, u + .13f, v - .05f, -.1f, .25f, .6f, hi, sd, 15); } } }
            if (gable) { Gablet(g, F, uc - hw - 1, uc + hw + 1, ya + sp * .35f, h + hw * 1.5f, -.17f, -.06f, c, hi, sd); Ring(g, F, uc, h + hw * .55f, hw * .2f, hw * .2f + .1f, -.24f, hi, sd, 12); }
        }
        /// <summary>Uçan payanda: ayrı ayak, tepesinde fial; duvara yükselen eğimli kol ve alt yayı. F duvar yüzü, dep ayağın duvara uzaklığı.</summary>
        static void Flyer(Dt t, Fr F, float u, float dep, float yLow, float yHigh, Color c, Color hi, float sd)
        {
            var g = t.g; var p = F.P(u, -dep); var G = new Fr(p.x, p.y, F.ux, F.uz, F.vx, F.vz); FB4(g, G, -.42f, .42f, -.6f, .6f, .25f, 1.5f, Mx(c, .88f), sd); FB4(g, G, -.34f, .34f, -.5f, .5f, 1.5f, yLow + .6f, c, sd); FB4(g, G, -.42f, .42f, -.58f, .58f, yLow + .6f, yLow + .8f, hi, sd); Pinnacle(t, p.x, p.y, .3f, yLow + .8f, yLow + 2.2f, 2.8f, hi, sd);
            const int N = 6; float r = .2f; Vector3 U = new Vector3(F.ux, 0, F.uz); for (int k = 0; k < N; k++)
            {
                float f0 = k / (float)N, f1 = (k + 1f) / N, v0 = Mathf.Lerp(-dep + .45f, -.04f, f0), v1 = Mathf.Lerp(-dep + .45f, -.04f, f1), a0 = Mathf.Lerp(yLow, yHigh, f0), a1 = Mathf.Lerp(yLow, yHigh, f1), b0 = Mathf.Lerp(yLow - 1.7f, yHigh - .6f, Mathf.Sin(f0 * Mathf.PI / 2)), b1 = Mathf.Lerp(yLow - 1.7f, yHigh - .6f, Mathf.Sin(f1 * Mathf.PI / 2)); b0 = Mathf.Min(b0, a0 - .4f); b1 = Mathf.Min(b1, a1 - .4f);
                foreach (int s in new[] { -1, 1 }) g.Q(F.P3(u + s * r, v0, b0), F.P3(u + s * r, v1, b1), F.P3(u + s * r, v1, a1), F.P3(u + s * r, v0, a0), U * s, c, new Vector4(v0, b0, sd), new Vector4(v1, b1, sd), new Vector4(v1, a1, sd), new Vector4(v0, a0, sd), default);
                g.Q(F.P3(u - r - .05f, v0, a0), F.P3(u + r + .05f, v0, a0), F.P3(u + r + .05f, v1, a1), F.P3(u - r - .05f, v1, a1), Vector3.up, hi, default, default, default, default, default); g.Q(F.P3(u - r, v0, b0), F.P3(u + r, v0, b0), F.P3(u + r, v1, b1), F.P3(u - r, v1, b1), Vector3.down, Mx(c, .7f), default, default, default, default, default);
            }
        }
        static void AbbeyGothic(Ctx x, Color c)
        {
            Color hi = Mx(c, 1.07f); Period(GP_DECO); Around(x, -240, 345, -206, 359, 0, 16, 2, 4.2f, c, true, 11); Around(x, -227, 333, -217, 371, 0, 15, 2, 3.4f, c, true, 12); Period(GP_OLD);
            // transept uçları: üçlü kapı düzeni yerine tek ana kapı, üstünde kör kemer dizisi ve gül pencere
            foreach (var F in new[] { new Fr(-227, 333, 1, 0, 0, 1), new Fr(-217, 371, -1, 0, 0, -1) }) x.det.Add(t =>
            {
                var g = t.g; const float L = 10; float sd = .43f; FW(g, F, 0, L, -.05f, 0, 15, c, sd); FB(g, F, 0, L, -.3f, -.05f, 0, 1.1f, Mx(c, .86f), sd, 15); Portal(t, F, 5, 2.6f, 4.6f, c, hi, sd, false);
                foreach (float u in new[] { 2f, 8 }) { GWin(g, F, u, .55f, 2, 4.9f, 1, -.075f, -.13f, c, Ct.Hex(0x3a3733), 4, .3f, sd); Mould(g, F, u, .55f, 3.9f, 1, 0, .18f, -.24f, -.05f, hi, sd); }
                FB(g, F, 0, L, -.24f, -.05f, 5.5f, 5.7f, hi, sd, 27); for (int k = 0; k < 9; k++) { float u = 1.2f + k * .95f; Mould(g, F, u, .34f, 6.75f, .55f, 0, .1f, -.2f, -.05f, hi, sd, t.near ? 5 : 3); FB(g, F, u - .34f, u + .34f, -.065f, -.05f, 5.75f, 6.75f, Mx(c, .6f), sd, 1); FB(g, F, u - .5f, u - .42f, -.2f, -.05f, 5.7f, 6.8f, hi, sd, 7); }
                FB(g, F, 0, L, -.24f, -.05f, 7.55f, 7.75f, hi, sd, 27); Rose(t, F, 5, 11.1f, 2.95f, c, hi, sd);
                foreach (float u in new[] { .55f, L - .55f }) { FB(g, F, u - .5f, u + .5f, -.5f, -.05f, 0, 10, c, sd, 7); Gablet(g, F, u - .5f, u + .5f, 10, 11.2f, -.5f, -.1f, c, hi, sd); FB(g, F, u - .42f, u + .42f, -.32f, -.05f, 10, 15.4f, c, sd, 7); var p = F.P(u, -.05f); Pinnacle(t, p.x, p.y, .42f, 15, 17.4f, 3.6f, hi, sd); }
                FB4(g, F, 0, L, -.3f, .25f, 14.86f, 15.1f, hi, sd); FB4(g, F, 0, L, -.12f, .12f, 15.1f, 15.9f, c, sd); FB4(g, F, 0, L, -.17f, .17f, 15.9f, 16.05f, hi, sd);
            });
            // batı cephesi, kulelerin arası: ana kapı ve büyük dikey pencere
            { var F = new Fr(-240, 357, 0, -1, 1, 0); x.det.Add(t => { var g = t.g; float sd = .51f; FW(g, F, 0, 10, -.05f, 0, 16, c, sd); Portal(t, F, 5, 3, 5, c, hi, sd, true); GWin(g, F, 5, 2.7f, 7.4f, 14.9f, 3.2f, -.075f, -.13f, c, Ct.Hex(0x3a3733), 4, .6f, sd, 7); Mould(g, F, 5, 2.7f, 11.7f, 3.2f, 0, .3f, -.36f, -.05f, hi, sd, 8); for (int k = -3; k <= 3; k++) FB(g, F, 5 + k * .72f - .05f, 5 + k * .72f + .05f, -.2f, -.05f, 7.4f, 13.9f - Mathf.Abs(k) * .62f, hi, sd, 7); foreach (float y in new[] { 9.4f, 11.6f }) FB(g, F, 2.3f, 7.7f, -.2f, -.05f, y - .07f, y + .07f, hi, sd, 25); FB4(g, F, 0, 10, -.28f, .3f, 15.9f, 16.15f, hi, sd); FB4(g, F, 0, 10, -.12f, .18f, 16.15f, 16.9f, c, sd); }); }
            // uçan payandalar: nefin iki yanında, transeptin batısında ve doğusunda; ayakları çimde
            foreach (var F in new[] { new Fr(-240, 345, 1, 0, 0, 1), new Fr(-206, 359, -1, 0, 0, -1) }) foreach (float wx in new[] { -235.7f, -231.5f, -213, -208.8f })
                { float u = (wx - F.ox) * F.ux; x.det.Add(t => Flyer(t, F, u, 3.5f, 8.6f, 12.6f, c, hi, .47f)); var p = F.P(u, -3.5f); x.cols.Add(Col.AABB(p.x - .42f, p.y - .6f, p.x + .42f, p.y + .6f, 10)); }
        }
    }
}
