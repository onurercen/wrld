using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: sokak ayrıntıları. JS'te kaldırım düz bir kutu, yol yalnız dokuydu. Şimdi:
    ///  • yolda: kaldırım dibinde yağmur ızgaraları, şeritlerde rögar kapakları, kenarda dikdörtgen altyapı kapakları, park cepleri,
    ///  • kaldırımda: granit bordür, yaya geçidi ağzında hissedilir zemin, trafik ışığı ya da Belisha küresi, sokak adı levhası, çöp
    ///    kutusu/torbası, bank, bisiklet demirleri, bollard, trafik levhası, reklam panosu, telekom dolabı, saksı, tekerlekli çöp kabı,
    ///    dükkân karatahtası; blok başına bir kırmızı posta kutusu ve bazen telefon kulübesi. Modeller: ChunkManager.StreetProps.cs.
    /// Yerleşim konumdan türeyen hash'le (Geo.TH): blok rastgelesini (x.R) TÜKETMEZ, şehir düzeni değişmez.
    /// Eşyalar lambalardan, köşelerden, metro girişlerinden, otobüs/tramvay duraklarından, caddelerden ve sudan uzak durur.
    /// Yayalar kaldırımda yol kenarından 1,5 m içeride yürür: o çizgi boş bırakılır (eşyalar 0,3–1,1 m ya da 1,9–2,9 m'de).
    /// RoadMarks'tan sonra çağrılmalı (PrepMarks'ın hazırladığı cadde/su/göbek listelerini kullanır).
    /// </summary>
    public partial class ChunkManager
    {
        static readonly Color cKerb = Ct.Hex(0xdcd8cf), cTactile = Ct.Hex(0xb5a27f), cTactR = Ct.Hex(0x8a5044);

        // ---------- yol: rögar, ızgara, altyapı kapakları ----------
        static void RoadDetail(Ctx x)
        {
            int i = x.i, j = x.j;
            if (!Net.HClosed(i, j)) RoadSeg(x, true, i * B, j * B);
            if (!Net.VClosed(i, j)) RoadSeg(x, false, j * B, i * B);
        }

        /// <summary>Bir yol parçası (Segment ile aynı kural): s0 başlangıç düğümünün konumu, c yol ekseni.</summary>
        static void RoadSeg(Ctx x, bool alongX, float s0, float c)
        {
            var g = x.pd; int k = 0;
            float H() => Geo.TH(alongX ? s0 : c, alongX ? c : s0, 211 + k++);
            // yağmur ızgaraları: bordür dibinde, iki yanda, geçitlerden uzak
            foreach (int sd in new[] { -1, 1 })
            {
                var F = alongX ? new Fr(s0, c + sd * RW, 1, 0, 0, sd) : new Fr(c + sd * RW, s0, 0, 1, sd, 0);
                foreach (float du in new[] { 13f, B / 2 + 3, B - 13 }) { var q = F.P(du, -.2f); if (MarkOk(q.x, q.y, alongX)) GullyAt(g, F, du); }
            }
            // rögar kapakları: şerit içinde 1–2 tane
            int nm = 1 + (H() < .5f ? 1 : 0);
            for (int q = 0; q < nm; q++)
            {
                float u = s0 + 14 + H() * (B - 28), v = c + (H() < .5f ? -1 : 1) * (1.4f + H() * 2.8f);
                float px = alongX ? u : v, pz = alongX ? v : u;
                if (MarkOk(px, pz, alongX)) ManholeAt(g, px, pz);
            }
            // dikdörtgen altyapı kapakları (su/telefon): çift kapaklı, demir çerçeveli
            if (H() < .6f)
            {
                float u = s0 + 14 + H() * (B - 28), v = c + (H() < .5f ? -1 : 1) * (4.9f - 3 * H()), px = alongX ? u : v, pz = alongX ? v : u;
                if (MarkOk(px, pz, alongX))
                {
                    var F = alongX ? new Fr(px, pz, 1, 0, 0, 1) : new Fr(px, pz, 0, 1, 1, 0);
                    F.Top(g, -.62f, .62f, -.4f, .4f, .009f, Hx(0x2b2c2e)); F.Top(g, -.54f, .54f, -.32f, .32f, .013f, pIron);
                    foreach (int e in new[] { -1, 1 }) { F.Top(g, e * .27f - .25f, e * .27f + .25f, -.29f, .29f, .0145f, pIronD); for (int q = 0; q < 4; q++) F.Top(g, e * .27f - .2f, e * .27f + .2f, -.23f + q * .13f, -.19f + q * .13f, .016f, pIron); }
                }
            }
            BayCars(x, alongX, s0, c, x.i, x.j);
        }

        // ---------- kaldırım: bordür, hissedilir zemin, sokak eşyası ----------
        /// <summary>ave: çapraz cadde bloğu (AveBlock'un sonunda, aveKeep/aveMask geçerliyken) — kesilmiş kaldırımın dışına taşmaz.</summary>
        static void SidewalkDetail(Ctx x, bool ave = false)
        {
            int i = x.i, j = x.j; float x0 = x.x0, z0 = x.z0, w = x.w, dn = District(i, j);
            var stops = Traffic.StopPts(); var tram = Tramlink.I; bool suburb = Suburb(i, j), masked = ave && (aveKeep != null || aveMask != null);
            bool post = false, booth = false, park = !ave && GetBlockInfo(i, j).park;
            // kenarlar: 0 güney (H(i,j)), 1 kuzey (H(i,j+1)), 2 batı (V(i,j)), 3 doğu (V(i+1,j))
            for (int side = 0; side < 4; side++)
            {
                bool open = side == 0 ? !Net.HClosed(i, j) : side == 1 ? !Net.HClosed(i, j + 1) : side == 2 ? !Net.VClosed(i, j) : !Net.VClosed(i + 1, j);
                if (!open) continue;
                // çerçeve: t (u) kenar boyunca, v yoldan içeri
                var F = side == 0 ? new Fr(x0, z0, 1, 0, 0, 1) : side == 1 ? new Fr(x0, z0 + w, 1, 0, 0, -1) : side == 2 ? new Fr(x0, z0, 0, 1, 1, 0) : new Fr(x0 + w, z0, 0, 1, -1, 0);
                bool alongX = side < 2; int I = side == 3 ? i + 1 : i, J = side == 1 ? j + 1 : j, sg = side == 0 || side == 2 ? 1 : -1;
                int dir = alongX ? -sg : sg;                       // bu kenardaki şeridin gidiş yönü (t ekseninde)
                bool bay = BayOn(alongX, I, J, sg), shop = !suburb && !ave && ShopSide(x, side, dn), bus = Traffic.BusLane(alongX, I, J, sg);
                bool OnW(float t, float v, float m) { if (!masked) return true; var p = F.P(t, v); return OnWalk(p.x, p.y, m); }
                // yassı şeritler kesik denetiminden geçmez (Geo.Box y1 ≤ ,36): metro merdiveni ağzına basmasın diye parça parça
                void Pieces(float t0, float t1, float v, System.Action<float, float> draw)
                {
                    bool plain = Geo.Cuts == null && mkAve.Count == 0 && !mkRb && !mkWater;
                    int n = plain ? 1 : Mathf.CeilToInt((t1 - t0) / 1.5f); float st = (t1 - t0) / n;
                    for (int q = 0; q < n; q++)
                    {
                        float a = t0 + q * st, m = a + st / 2; Vector2 p0 = F.P(a, 0), p1 = F.P(a + st, v), pm = F.P(m, v / 2);
                        if (!plain)
                        {
                            if (Geo.Cuts != null && Geo.CutHit(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.y, p1.y), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.y, p1.y), out _)) continue;
                            if (mkWater && Wet(pm.x, pm.y)) continue;
                            if (mkRb && Net.OnRbRoad(pm.x, pm.y)) continue;
                            if (mkAve.Count > 0 && (MinCarSegD(p0.x, p0.y) < RW + .05f || MinCarSegD(p1.x, p1.y) < RW + .05f)) continue;
                            if (masked && !(aveMask != null ? aveMask.Edge(F.P(m, .18f).x, F.P(m, .18f).y) : OnKeep(F.P(m, .18f).x, F.P(m, .18f).y, 0))) continue;
                        }
                        draw(a, a + st);
                    }
                }
                // eşyanın yeri uygun mu: (t, v) çevresinde r yarıçapında
                bool Free(float t, float v, float r)
                {
                    var p = F.P(t, v);
                    if (Geo.Cuts != null && Geo.CutPt(p.x, p.y, r + .6f)) return false;
                    if (mkWater && WetD(p.x, p.y) < r + 1.5f) return false;
                    if (mkAve.Count > 0 && MinSegD(mkAve, p.x, p.y) < RW + SW + r + .5f) return false;
                    if (masked && !(OnW(t - r, v, .2f) && OnW(t + r, v, .2f))) return false;
                    if (v < 1.6f) for (int q = -1; q < 2; q++) { var e = F.P(t + q * r, -.5f); if (Net.BrY(e.x, e.y) > .25f) return false; }   // köprü rampasının istinat duvarı kaldırımın kenarını kaplar
                    if (mkRb && (Net.OnRbRoad(p.x, p.y) || Net.OnRbRoad(F.P(t, -1).x, F.P(t, -1).y))) return false;
                    foreach (var s in stops) if ((s - p).sqrMagnitude < 8 * 8) return false;
                    if (tram != null && tram.stops.Count > 0 && tram.StopAt(p.x, p.y) != null) return false;
                    return true;
                }

                // bordür taşı (kuzey/güney tam boy, doğu/batı köşe karelerine binmesin diye kısa)
                Pieces(alongX ? 0 : .22f, alongX ? w : w - .22f, .22f, (a, b) => KerbPiece(x.S, x.mk, F, a, b, 0));
                // düğümler: geçit ağzında hissedilir zemin, trafik ışığı / Belisha küresi, sokak adı
                for (int e = 0; e < 2; e++)
                {
                    int nI = I + (e == 1 && alongX ? 1 : 0), nJ = J + (e == 1 && !alongX ? 1 : 0); float T(float t) => e == 0 ? t : w - t; int eu = e == 0 ? 1 : -1;   // eu: kavşaktan uzaklaşan yön
                    if (KindOf(nI, nJ, out _, out _, out _, out _) != NodeKind.Junction) continue;
                    float t0 = Mathf.Min(T(CW0 - RW), T(CW1 - RW)), t1 = Mathf.Max(T(CW0 - RW), T(CW1 - RW)), nc = alongX ? nI * B : nJ * B, rc = alongX ? J * B : I * B;
                    bool sig = Signalled(nI, nJ), cross = CrossOk(alongX, nc + eu * (CW0 + CW1) / 2, rc);
                    if (cross)
                    {
                        var tac = sig ? cTactR : cTactile;   // İngiltere: ışıklı geçitte kırmızı, zebrada devetüyü karo
                        Pieces(t0, t1, .85f, (a, b) =>
                        {
                            Vector3 A = F.P3(a, .22f, .262f), A2 = F.P3(b, .22f, .262f), C2 = F.P3(b, .85f, .262f), C1 = F.P3(a, .85f, .262f);
                            if (Vector3.Cross(A2 - A, C2 - A).y > 0) x.S.KerbQuad(A, A2, C2, C1, Vector3.up, tac, a, b, Geo.TACTV); else x.S.KerbQuad(A2, A, C1, C2, Vector3.up, tac, b, a, Geo.TACTV);
                        });
                        float tp = T(CW1 - RW + .35f); bool appr = dir == -eu;                     // bu kenardaki şerit bu kavşağa mı yaklaşıyor
                        if (Free(tp, .42f, .2f)) { if (sig) Signal(x, F.At(tp, .42f), eu, appr); else Belisha(x, F.At(tp, .42f)); }
                    }
                    if (Free(T(4.1f), 2.6f, .8f) && !suburb | e == 0) NamePlate(x, F.At(T(4.1f), shop ? 2.35f : 2.6f), StreetName(alongX, alongX ? J : I, alongX ? i : j));
                }

                if (!ave && TreeStreet(alongX, I, J)) foreach (float t in new[] { 9.6f, 21f, 33.6f, 39.6f }) if (Free(t, .7f, .9f) && !(bay && Mathf.Abs(t - w / 2 - 2.2f) < 1)) StreetTree(x, F.At(t, .7f));   // yuvaların arasına
                // eşya yuvaları: köşelerden 6,5 m içeride, 6 m arayla; ortadaki lambanın yanı boş
                int k = 0; float H() => Geo.TH(F.ox + side * 7.1f, F.oz, 307 + k++);
                bool Jn(int e, out bool sg2) { int nI = I + (e == 1 && alongX ? 1 : 0), nJ = J + (e == 1 && !alongX ? 1 : 0); bool ok = KindOf(nI, nJ, out _, out _, out _, out _) == NodeKind.Junction; sg2 = ok && Signalled(nI, nJ); return ok; }
                bool open0 = Jn(0, out bool sg0), open1 = Jn(1, out bool sg1);
                float vi = shop ? .66f : 2.45f;                    // iri eşya: vitrin varsa bordür yanında, yoksa bina dibinde (yürüyüş çizgisi 1,5 m boş)
                if (bay && Free(w / 2 + 2.2f, .42f, .3f)) RoadSign(x, F.At(w / 2 + 2.2f, .42f), -dir, RS_.Parking);
                if (bus) { float ts = dir > 0 ? 7.6f : w - 7.6f; if (Free(ts, .42f, .3f)) RoadSign(x, F.At(ts, .42f), -dir, RS_.Bus); }
                for (float t = 6.6f; t <= w - 6; t += 6)
                {
                    float r = H(), jt = (H() - .5f) * 1f, r2 = H(), tt = t + jt;
                    if (Mathf.Abs(tt - w / 2) < 1.9f) tt = w / 2 - 1.9f;
                    if (bay && Mathf.Abs(tt - w / 2 - 2.2f) < 1.4f) continue;
                    if (bus && Mathf.Abs(tt - (dir > 0 ? 7.6f : w - 7.6f)) < 1.4f) continue;
                    if (!post && r < .1f && !park && Free(tt, .7f, .5f)) { post = true; PostBox(x, F.At(tt, .7f)); continue; }
                    if (!booth && !shop && !suburb && !park && r > .95f && Free(tt, 2.45f, .7f)) { booth = true; PhoneBox(x, F.At(tt, 2.45f)); continue; }
                    // bağlam: kavşak ağzı (görüş açık kalsın, köşe korunsun), durak yakını, çarşı, konut, banliyö, park
                    var at = F.P(tt, 0); float ds = 99; foreach (var s in stops) ds = Mathf.Min(ds, (s - at).magnitude); bool corner = tt < 11 && open0 || tt > w - 11 && open1, stop = ds < 18, entry = dir > 0 ? tt < 14 : tt > w - 14, home = !shop && !suburb && !park;
                    switch (Pick(r,
                        shop ? 2.2f : park ? 1.8f : stop ? 2 : home ? .45f : .15f,                                  // 0 çöp kutusu: yaya nerede çoksa
                        park ? 2.4f : stop ? 1.2f : shop ? .8f : home && dn > .42f ? .25f : 0,                      // 1 bank: park, durak, çarşı
                        corner || suburb ? 0 : shop ? 1.3f : park ? .9f : dn > .42f ? .5f : .1f,                    // 2 bisiklet demiri
                        corner ? (shop || dn > .55f ? 1.6f : .3f) : 0,                                              // 3 baba: araba kaldırıma çıkmasın diye köşede
                        entry ? 2 : bay ? .3f : .5f,                                                                // 4 levha: hız sınırı sokağa girişte
                        corner || park ? 0 : home ? .7f : .4f,                                                      // 5 telekom dolabı
                        corner || suburb || park || dn <= .36f ? 0 : shop ? 1.1f : stop ? 1 : .15f,                 // 6 reklam panosu: çarşı ve durak; köşede görüşü kapatmaz
                        shop || park || corner ? 0 : suburb ? 1.6f : dn < .55f ? 1.3f : .2f,                        // 7 tekerlekli kova: konut önü
                        shop ? 1.2f : 0,                                                                            // 8 karatahta: dükkân önü
                        shop && !corner ? .9f : home && dn > .5f ? .7f : 0,                                         // 9 saksı
                        bay && !corner ? 1 : 0,                                                                     // 10 park ödeme / şarj: yalnız cep başında
                        shop ? .45f : home ? .35f : 0,                                                              // 11 torba
                        suburb ? 3.2f : park ? 2 : home ? 1.8f : .9f))                                              // 12 boş
                    {
                        case 0: if (Free(tt, .68f, .9f)) { Bin(x, F.At(tt, .68f), shop && r2 < .3f); Litter(x, F.At(tt, .68f), shop || stop ? 3 : 1, .5f); } break;
                        case 1: { float vb = park ? 2.45f : vi; if (Free(tt, vb, 1.1f)) Bench2(x, F.At(tt, vb)); break; }
                        case 2: if (Free(tt, vi, 1.3f)) BikeRack(x, F.At(tt, vi)); break;
                        case 3: if (Free(tt, .45f, 1.1f)) Bollards(x, F.At(tt, .45f)); break;
                        case 4: if (Free(tt, .42f, .3f)) RoadSign(x, F.At(tt, .42f), -dir, entry ? RS_.Limit20 : bay ? RS_.Parking : RS_.NoWait); break;
                        case 5: if (Free(tt, vi - .03f, .9f) && Vacant(x, F, tt - .6f, tt + .6f, vi - .4f, vi + .35f)) Cabinet(x, F.At(tt, vi - .03f), r2); break;
                        case 6: if (Free(tt, .68f, .6f)) AdPanel(x, F.At(tt, .68f), side); break;
                        case 7: if (Free(tt, 2.5f, .9f)) Wheelies(x, F.At(tt, 2.5f), r2); break;
                        case 8: if (Free(tt, 2.28f, .5f)) ABoard(x, F.At(tt, 2.28f), side); break;
                        case 9: { float vp = shop ? .62f : 2.5f; if (Free(tt, vp, .9f)) Planter(x, F.At(tt, vp)); break; }
                        case 10: if (Free(tt, .62f, .8f)) { if (r2 < .5f) EvCharger(x, F.At(tt, .4f)); else PayMachine(x, F.At(tt, .62f)); } break;
                        case 11: if (Free(tt, .6f, 1f)) Bags(x, F.At(tt - .4f, .6f), 2 + (int)(r2 * 2.9f)); break;
                    }
                }
                Stories(x, F, w, suburb, shop, Free); KerbScatter(x, F, w, suburb, shop, bay, park, open0, open1, sg0, sg1, dn, Free);
                // kaldırım kapakları (telekom, su vanası, çöp kovası izi değil): yüzeye gömülü
                for (int q = 0; q < 3; q++)
                {
                    float t = 7 + H() * (w - 14), v = 1.2f + H() * 1f, a = H(); if (!Free(t, v, .4f)) continue;
                    if (a < .45f) { F.Top(x.pd, t - .32f, t + .32f, v - .24f, v + .24f, .2545f, pIron); F.Top(x.pd, t - .29f, t + .29f, v - .21f, v + .21f, .2565f, a < .2f ? pConc : pIronD); }
                    else if (a < .8f) { F.Top(x.pd, t - .09f, t + .09f, v - .09f, v + .09f, .256f, pIronD); }
                    else { var p = F.P(t, v); x.pd.Tube(p.x, .25f, p.y, .17f, .005f, pIron, 10); x.pd.Tube(p.x, .25f, p.y, .15f, .007f, pIronD, 10); }
                }
            }
        }
        /// <summary>Ağırlıklı seçim: r 0–1.</summary>
        static int Pick(float r, params float[] w) { float t = 0; foreach (float q in w) t += q; r *= t; for (int k = 0; k < w.Length; k++) if ((r -= w[k]) < 0) return k; return w.Length - 1; }
        /// <summary>Araç caddelerine en kısa uzaklık (yaya caddeleri hariç).</summary>
        static float MinCarSegD(float px, float pz) { float m = 99; foreach (var g in mkAve) if (!g.ped) m = Mathf.Min(m, Net.SegDist(px, pz, g)); return m; }

        static void Wheelies(Ctx x, Fr F, float r) { WheelieBin(x, F.At(-.35f, 0), 0x2b2d2f); WheelieBin(x, F.At(.32f, .03f), r < .5f ? 0x2f5a35 : 0x6a4a2c); }

        /// <summary>Kırmızı telefon kulübesi: çerçeve, cam paneller, krem başlık bandı, kubbeli tavan. F.o ortası.</summary>
        static void PhoneBox(Ctx x, Fr F)
        {
            if (Share(x, "telefon", 0, F, PhoneBox)) return;
            var g = x.pr; const float R = .47f; F.Box(g, -R, R, -R, R, .25f, .5f, pRed); F.Box(g, -R + .05f, R - .05f, -R + .05f, R - .05f, .5f, 2.2f, Hx(0x4a585c, GLASS));
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) F.Box(g, a * (R - .05f) - .05f, a * (R - .05f) + .05f, b * (R - .05f) - .05f, b * (R - .05f) + .05f, .5f, 2.2f, pRed);
            for (int q = 0; q < 6; q++) { float y = .78f + q * .26f; F.Box(g, -R + .02f, R - .02f, -R + .02f, R - .02f, y, y + .03f, pRed); }
            F.Box(g, -R, R, -R, R, 2.2f, 2.6f, pRed); F.Box(g, -R + .06f, R - .06f, -R - .012f, R + .012f, 2.3f, 2.47f, Hx(0xefe9da, NIGHTLIT)); F.Box(g, -R - .012f, R + .012f, -R + .06f, R - .06f, 2.3f, 2.47f, Hx(0xefe9da, NIGHTLIT));
            foreach (int s in new[] { -1, 1 }) { Txt(x, "TELEPHONE", F.P3(0, s * (R + .018f), 2.385f), F.N(false, s), .74f, .085f, pBlack); Txt(x, "TELEPHONE", F.P3(s * (R + .018f), 0, 2.385f), F.N(true, s), .74f, .085f, pBlack); }
            F.Box(g, -R - .04f, R + .04f, -R - .04f, R + .04f, 2.6f, 2.68f, pRed); F.Cyl(g, 0, 0, 2.68f, .5f, .16f, pRed, 12, .45f); x.cols.Add(F.Hit(-R, R, -R, R, 2.8f));
        }
    }
}
