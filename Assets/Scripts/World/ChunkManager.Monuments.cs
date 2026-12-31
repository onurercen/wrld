using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Simge yapıların cephe işçiliği (Unity'ye özel): pişirilmiş düz kutuların 5 cm önüne kesme taş kabuk + payanda, sivri kemerli
    /// pencere, silme, mazgal, kule külahı. Ölçüler sehir.html'deki kutulardan; çarpışma kutuları aynen kalır (payandalar ≤ 0,55 m taşar).
    /// Parlamento + Big Ben + Victoria Kulesi (−3,5), Westminster Abbey (−4,5), St Paul's (2,3).
    /// Yakında tam işçilik, uzakta (x.det kuralı) pencere, payanda ve mazgal kütlesi kalır.
    /// </summary>
    public partial class ChunkManager
    {
        static void Monument(Ctx x, string lm)
        {
            if (lm == "parliament")
            {
                var c = Mt(Ct.Hex(0xc9ae7e), FacGeo.STONE); Around(x, -176, 354, -146, 374, 0, 16, 3, 3.1f, c, true, 0b1011);   // güney-doğu ucu Victoria Kulesi'ne değer
                Around(x, -145, 354, -133, 366, 0, 42, 6, 4, c, true, 15, 1.5f); BigBen(x, c);
                x.det.Add(t => { for (float u = -174; u <= -148; u += 4.5f) foreach (float v in new[] { 355.5f, 372.5f }) { var F = new Fr(u, v, 1, 0, 0, 1); FB4(t.g, F, -.62f, .62f, -.62f, .62f, 16, 16.9f, c, .4f); foreach (float y in new[] { 17.9f, 19.1f, 20.05f }) FB4(t.g, F, -.64f, .64f, -.64f, .64f, y - .12f, y + .12f, Mx(c, 1.07f), .4f); Spire(t.g, u, v, .56f, 20.17f, 2.9f, Mx(c, .88f), .4f); } });   // çatı bacaları → fenerli fial
                return;
            }
            if (lm == "abbey") { var c = Mt(Ct.Hex(0xc4bca8), FacGeo.STONE); if (GothicOn) AbbeyGothic(x, c); else { Around(x, -240, 345, -206, 359, 0, 16, 2, 4.2f, c, true, 15); Around(x, -227, 333, -217, 371, 0, 15, 2, 3.4f, c, true, 15); } Around(x, -247, 340, -240, 347, 0, 33, 4, 3.5f, c, true, 15, .9f); Around(x, -247, 357, -240, 364, 0, 33, 4, 3.5f, c, true, 15, .9f); return; }
            if (lm == "rcj" && GothicOn) { RoyalCourts(x); return; } if (lm == "stpancras" && GothicOn) { StPancras(x); return; }
            if (lm == "stpauls") { var c = Mt(Ct.Hex(0xcfc9ba), FacGeo.STONE); Around(x, 141, 203, 179, 244, 0, 18, 2, 4.2f, c, false, 15); Around(x, 136, 215, 184, 231, 0, 18, 2, 4, c, false, 15); Around(x, 143, 238, 149, 244, 18, 26, 1, 3, c, false, 15); Around(x, 171, 238, 177, 244, 18, 26, 1, 3, c, false, 15); }
        }
        /// <summary>Eksene hizalı kutunun dört yüzü. sides: 1 −z, 2 +z, 4 −x, 8 +x. cor: köşe kulesi yarı genişliği (0 yok).</summary>
        static void Around(Ctx x, float x0, float z0, float x1, float z1, float y0, float y1, int fl, float bay, Color c, bool gothic, int sides, float cor = 0)
        {
            var A = new[] { (new Fr(x0, z0, 1, 0, 0, 1), x1 - x0), (new Fr(x1, z1, -1, 0, 0, -1), x1 - x0), (new Fr(x0, z1, 0, -1, 1, 0), z1 - z0), (new Fr(x1, z0, 0, 1, -1, 0), z1 - z0) };
            for (int k = 0; k < 4; k++) if ((sides >> k & 1) != 0) { var (F, L) = A[k]; int per = gothP; var c2 = gothC; x.det.Add(t => { if (gothic && per != GP_OLD) GothicP(t, per, F, L, y0, y1, fl, bay, c, cor, c2); else if (gothic) Gothic(t, F, L, y0, y1, fl, bay, c, cor); else Classic(t, F, L, y0, y1, fl, bay, c); }); }
            if (cor > 0) x.det.Add(t => { foreach (float cx in new[] { x0, x1 }) foreach (float cz in new[] { z0, z1 }) Turret(t, cx, cz, cor * .62f, y0, y1 + 2.4f, c); });
        }
        /// <summary>Dört yanı da görünen kutu (FB arka yüzü çizmez).</summary>
        static void FB4(FacGeo g, Fr F, float u0, float u1, float v0, float v1, float y0, float y1, Color c, float sd) { FB(g, F, u0, u1, v0, v1, y0, y1, c, sd); FW(g, new Fr(F.ox, F.oz, -F.ux, -F.uz, -F.vx, -F.vz), -u1, -u0, -v1, y0, y1, c, sd); }
        static void Spire(FacGeo g, float cx, float cz, float r, float y, float h, Color c, float sd)
        {
            var top = new Vector3(cx, y + h, cz); for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2 + Mathf.PI / 4, b = a + Mathf.PI / 2, q = r * 1.414f; var p = new Vector3(cx + Mathf.Cos(a) * q, y, cz + Mathf.Sin(a) * q); var w = new Vector3(cx + Mathf.Cos(b) * q, y, cz + Mathf.Sin(b) * q); float m = (a + b) / 2; g.Tri(p, w, top, new Vector3(Mathf.Cos(m), r / h, Mathf.Sin(m)).normalized, c, sd); }
        }
        static void Turret(Dt t, float cx, float cz, float r, float y0, float y1, Color c)
        {
            var F = new Fr(cx, cz, 1, 0, 0, 1); float sd = Geo.TH(cx, cz, 930); FB4(t.g, F, -r, r, -r, r, y0, y1, c, sd); foreach (float y in new[] { y0 + 1.1f, (y0 + y1) * .36f, (y0 + y1) * .66f, y1 - 1.1f, y1 }) FB4(t.g, F, -r - .12f, r + .12f, -r - .12f, r + .12f, y - .16f, y + .16f, Mx(c, 1.06f), sd);
            Spire(t.g, cx, cz, r * .95f, y1 + .16f, r * 4.6f, Mx(c, .9f), sd); if (!t.near) return;
            for (float y = y1 - (y1 - y0) * .3f; y < y1 - 1.6f; y += 3.2f) foreach (var G in new[] { new Fr(cx, cz - r, 1, 0, 0, 1), new Fr(cx, cz + r, -1, 0, 0, -1), new Fr(cx - r, cz, 0, -1, 1, 0), new Fr(cx + r, cz, 0, 1, -1, 0) }) FB(t.g, G, -.13f, .13f, -.012f, 0, y, y + 1.9f, Mt(Ct.Hex(0x2c2a27), FacGeo.CONC), sd, 1);
        }

        /// <summary>Dikey Gotik duvar: payandalarla bölünmüş akslar, kat kat iki gözlü sivri pencereler, altlarında kör panel, mazgallı korkuluk, sivri fial.</summary>
        static void Gothic(Dt t, Fr F, float L, float y0, float y1, int fl, float bay, Color c, float cor)
        {
            var g = t.g; float sd = Geo.TH(F.ox, F.oz, 931), a = cor > 0 ? cor * .62f : 0; int n = Mathf.Max(1, Mathf.RoundToInt((L - 2 * a) / bay)); float w = (L - 2 * a) / n, base_ = y0 < 1 ? 1.2f : .4f, H = (y1 - y0 - base_) / fl; Color d = Mx(c, .84f), hi = Mx(c, 1.07f), dark = Ct.Hex(0x3a3733);
            FW(g, F, 0, L, -.05f, y0, y1, c, sd); FB(g, F, 0, L, -.3f, -.05f, y0, y0 + base_, d, sd, 15);
            for (int k = 0; k <= n; k++)
            {   // payanda: iki kademeli, eğimli omuz, tepede fial
                if (cor > 0 && (k == 0 || k == n)) continue; float u = a + k * w, r = .27f; if (k == 0) u += r; if (k == n) u -= r; float ys = y0 + (y1 - y0) * .62f;
                FB(g, F, u - r, u + r, -.5f, -.05f, y0, ys, c, sd, 15); FB4(g, F, u - r * .8f, u + r * .8f, -.32f, -.05f, ys, y1 + 1.1f, c, sd); var p = F.P(u, -.16f); FB4(g, F, u - .2f, u + .2f, -.36f, .04f, y1 + 1.1f, y1 + 1.55f, hi, sd); Spire(g, p.x, p.y, .17f, y1 + 1.55f, 1.7f, d, sd);
            }
            for (int q = 0; q < fl; q++)
            {
                float yb = y0 + base_ + q * H, pan = Mathf.Min(1.15f, H * .24f), wy0 = yb + pan, wy1 = yb + H - .55f; FB(g, F, 0, L, -.24f, -.05f, yb - .1f, yb + .1f, hi, sd, 27);
                for (int k = 0; k < n; k++)
                {
                    float uc = a + (k + .5f) * w, hw = Mathf.Max(.45f, w / 2 - .72f), sp = hw * .95f; if (wy1 - wy0 < 1.2f) continue; float ya = wy1 - sp; float id = Geo.TH(F.ox + k, F.oz + q, 932);
                    Win(g, F, uc - hw, uc + hw, -.075f, wy0, wy1, dark, 4, id);
                    // sivri kemer: üst iki köşeyi örten taş yarım yelpazeler
                    foreach (int s in new[] { -1, 1 })
                    {
                        const int N = 5; var nn = new Vector3(-F.vx, 0, -F.vz); var o = F.P3(uc + s * hw, -.13f, wy1 + .02f); for (int e = 0; e < N; e++) { Vector3 P(float f) { float an = f * 1.0472f; return F.P3(uc + s * (hw * 2 * Mathf.Cos(an) - hw), -.13f, ya + Mathf.Sin(an) * hw * 2 * (sp / (hw * 1.732f))); } g.Tri(o, P(e / (float)N), P((e + 1f) / N), nn, c, sd); }
                        if (t.near) { FB(g, F, uc + s * (hw + .06f) - .07f, uc + s * (hw + .06f) + .07f, -.26f, -.05f, wy0 - .1f, ya, hi, sd, 7); Vector3 Q(float f, float ex) { float an = f * 1.0472f; return F.P3(uc + s * ((hw * 2 + ex) * Mathf.Cos(an) - hw), -.26f, ya + Mathf.Sin(an) * (hw * 2 + ex) * (sp / (hw * 1.732f))); } for (int e = 0; e < 5; e++) g.Wall(Q(e / 5f, 0), Q(e / 5f, .16f), Q((e + 1) / 5f, .16f), Q((e + 1) / 5f, 0), hi, sd); }
                    }
                    if (!t.near) continue;
                    FB(g, F, uc - .06f, uc + .06f, -.2f, -.05f, wy0, wy1 - sp * .45f, hi, sd, 7); float ym = Mathf.Lerp(wy0, ya, .55f); FB(g, F, uc - hw, uc + hw, -.17f, -.05f, ym - .05f, ym + .05f, hi, sd, 25);
                    FB(g, F, uc - hw - .14f, uc + hw + .14f, -.3f, -.05f, wy0 - .16f, wy0, hi, sd, 27);
                    int m = Mathf.Max(3, Mathf.RoundToInt(hw * 2 / .42f)); for (int e = 0; e <= m; e++) { float u = uc - hw + e * 2 * hw / m; FB(g, F, u - .035f, u + .035f, -.14f, -.05f, yb + .12f, wy0 - .2f, hi, sd, 7); }   // kör panel kaburgaları
                }
            }
            FB4(g, F, 0, L, -.28f, .3f, y1 - .12f, y1 + .14f, hi, sd); FB4(g, F, 0, L, -.12f, .18f, y1 + .14f, y1 + .75f, c, sd); int mm = Mathf.Max(2, Mathf.RoundToInt(L / 1.1f)); for (int k = 0; k < mm; k++) { float u = (k + .5f) * L / mm; FB4(g, F, u - .29f, u + .29f, -.13f, .19f, y1 + .75f, y1 + 1.25f, c, sd); }
        }

        /// <summary>Klasik duvar (St Paul's): çift plaster, kemerli/alınlıklı pencere, ağır silme, korkuluk.</summary>
        static void Classic(Dt t, Fr F, float L, float y0, float y1, int fl, float bay, Color c)
        {
            var g = t.g; float sd = Geo.TH(F.ox, F.oz, 933), base_ = y0 < 1 ? 1 : .3f, H = (y1 - y0 - base_) / fl; int n = Mathf.Max(1, Mathf.RoundToInt(L / bay)); float w = L / n; Color hi = Mx(c, 1.05f), d = Mx(c, .86f); var dark = Ct.Hex(0x2f2c29);
            FW(g, F, 0, L, -.05f, y0, y1, c, sd); FB(g, F, 0, L, -.35f, -.05f, y0, y0 + base_, Mt(d, FacGeo.RUST), sd, 15);
            for (int q = 0; q < fl; q++)
            {
                float yb = y0 + base_ + q * H, yt = yb + H; FB(g, F, 0, L, -.42f, -.05f, yt - .42f, yt - .1f, hi, sd); FB(g, F, 0, L, -.24f, -.05f, yt - .85f, yt - .42f, c, sd, 17); if (t.near) for (int k = 0; k < L / .45f; k++) FB(g, F, k * .45f + .1f, k * .45f + .28f, -.34f, -.24f, yt - .55f, yt - .42f, hi, sd, 23);
                for (int k = 0; k < n; k++)
                {
                    float uc = (k + .5f) * w; foreach (float s in new[] { -.42f, .42f }) { float u = uc + s * w; FB(g, F, u - .22f, u + .22f, -.2f, -.05f, yb, yt - .85f, hi, sd, 7); if (t.near) { FB(g, F, u - .3f, u + .3f, -.28f, -.05f, yb, yb + .3f, hi, sd, 15); FB(g, F, u - .3f, u + .3f, -.3f, -.05f, yt - 1.35f, yt - .85f, hi, sd, 23); } }
                    float hw = Mathf.Min(.85f, w * .24f), a0 = yb + H * .16f, a1 = yt - H * .3f; Win(g, F, uc - hw, uc + hw, -.075f, a0, a1, dark, 4, Geo.TH(F.ox + k, F.oz + q, 934)); if (!t.near) continue;
                    foreach (int s in new[] { -1, 1 }) FB(g, F, uc + s * (hw + .12f) - .12f, uc + s * (hw + .12f) + .12f, -.18f, -.05f, a0 - .1f, a1, hi, sd, 7); FB(g, F, uc - hw - .34f, uc + hw + .34f, -.32f, -.05f, a1, a1 + .22f, hi, sd); FB(g, F, uc - hw - .3f, uc + hw + .3f, -.26f, -.05f, a0 - .28f, a0 - .1f, hi, sd);
                    var nn = new Vector3(-F.vx, 0, -F.vz); g.Tri(F.P3(uc - hw - .34f, -.24f, a1 + .22f), F.P3(uc + hw + .34f, -.24f, a1 + .22f), F.P3(uc, -.24f, a1 + .75f), nn, hi, sd);
                }
            }
            FB4(g, F, 0, L, -.3f, .2f, y1, y1 + .18f, hi, sd); FB4(g, F, 0, L, -.24f, .1f, y1 + .85f, y1 + 1.02f, hi, sd); int m = Mathf.Max(2, (int)(L / (t.near ? .38f : 1.2f))); for (int k = 0; k < m; k++) { float u = (k + .5f) * L / m; bool big = k % 8 == 0; float r = big ? .24f : .075f; FB(g, F, u - r, u + r, big ? -.27f : -.14f, big ? .13f : .01f, y1 + .18f, y1 + .85f, hi, sd, 7); }
        }

        /// <summary>Elizabeth Kulesi: dikey panelli gövde, yaldızlı saat çerçevesi (kadran pişirilmiş dokudadır, önü açık kalır), çan katı, köşe fialleri.</summary>
        static void BigBen(Ctx x, Color c)
        {
            const float X0 = -183, Z0 = 363, S = 7, YC = 44; var A = new[] { new Fr(X0, Z0, 1, 0, 0, 1), new Fr(X0 + S, Z0 + S, -1, 0, 0, -1), new Fr(X0, Z0 + S, 0, -1, 1, 0), new Fr(X0 + S, Z0, 0, 1, -1, 0) }; var gold = Mt(Ct.Hex(0xb8923f), FacGeo.METAL); Color hi = Mx(c, 1.07f), d = Mx(c, .85f), dark = Ct.Hex(0x35322e);
            for (int k = 0; k < 4; k++)
            {
                var F = A[k]; float sd = .31f + k * .17f; x.det.Add(t =>
                {
                    var g = t.g; const float o = -.05f, h = 2.86f; float u0 = S / 2 - h, u1 = S / 2 + h, c0 = YC - h, c1 = YC + h;
                    FW(g, F, 0, S, o, 0, c0, c, sd); FW(g, F, 0, u0, o, c0, c1, c, sd); FW(g, F, u1, S, o, c0, c1, c, sd); FW(g, F, 0, S, o, c1, 50, c, sd); FB(g, F, 0, S, -.35f, o, 0, 1.6f, d, sd, 15);
                    // gövde: 6 dikey kaburga, aralarında dar sivri pencereler; kat silmeleri
                    int n = 5; float a = .75f, w = (S - 2 * a) / n; for (int q = 0; q <= n; q++) FB(g, F, a + q * w - .09f, a + q * w + .09f, -.24f, o, 1.6f, c0 - .9f, hi, sd, 7);
                    for (float y = 4.2f; y < c0 - 4; y += 5.6f) { FB(g, F, 0, S, -.32f, o, y - .16f, y + .16f, hi, sd, 27); if (t.near) for (int q = 0; q < n; q++) { float uc = a + (q + .5f) * w; Win(g, F, uc - .24f, uc + .24f, -.07f, y + 1, y + 4.2f, dark, 4, Geo.TH(q + k * 7, y, 935)); FB(g, F, uc - .3f, uc + .3f, -.13f, o, y + 4.2f, y + 4.45f, hi, sd); FB(g, F, uc - .24f, uc + .24f, -.12f, o, y + 2.5f, y + 2.62f, hi, sd, 25); } }
                    // saat katı: konsollu çıkma, yaldızlı kare çerçeve ve köşe süsleri
                    FB(g, F, -.15f, S + .15f, -.55f, o, c0 - .9f, c0 - .5f, hi, sd); FB(g, F, -.05f, S + .05f, -.4f, o, c0 - .5f, c0 - .18f, gold, sd); foreach (var (p0, p1, y0, y1) in new[] { (u0 - .22f, u1 + .22f, c0 - .18f, c0 + .04f), (u0 - .22f, u1 + .22f, c1 - .04f, c1 + .18f), (u0 - .22f, u0 + .04f, c0, c1), (u1 - .04f, u1 + .22f, c0, c1) }) FB(g, F, p0, p1, -.34f, o, y0, y1, gold, sd);
                    FB(g, F, -.1f, S + .1f, -.5f, o, c1 + .18f, c1 + .5f, hi, sd);
                    // çan katı: yedi dar kemer
                    float b0 = c1 + .55f; for (int q = 0; q < 7; q++) { float uc = .85f + (q + .5f) * (S - 1.7f) / 7; FB(g, F, uc - .24f, uc + .24f, -.065f, o, b0 + .1f, 49.3f, Mt(dark, FacGeo.CONC), sd, 1); FB(g, F, uc + .29f, uc + .47f, -.22f, o, b0, 49.4f, hi, sd, 7); } FB(g, F, -.3f, S + .3f, -.6f, .3f, 49.4f, 50, hi, sd); FB(g, F, -.3f, S + .3f, -.5f, -.4f, 50, 50.5f, gold, sd);
                });
            }
            x.det.Add(t => { foreach (float cx in new[] { X0, X0 + S }) foreach (float cz in new[] { Z0, Z0 + S }) Turret(t, cx, cz, .5f, 0, 50.6f, c); });
        }
    }
}
