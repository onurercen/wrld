using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: bina mimarisi. JS'de her bina tek kutu + tekrar eden pencere dokusuydu. Şimdi blok kurucuları yalnız arsayı verir (AddB);
    /// Arch() blok bitince her arsaya üslup, kat düzeni, cephe geri çekmesi ve çatı seçer, cephelerini sokağa bakan / avluya bakan / komşuya
    /// yaslanan diye ayırır. Sokak cephesi iki kez üretilebilir: uzak hali (düz duvar + pencere dörtgenleri) blokla kurulur, yakın hali
    /// (gerçek pencere boşluğu, denizlik, söve, cumba, balkon, kapı, basamak) blok NEARM'den yakınken ayrıca kurulup uzağın yerine geçer.
    /// Seçimler konumdan türer (Geo.TH), blok rastgelesini tüketmez. Çarpışma kutusu arsanın tamamıdır (ön bahçe / avlu parmaklığı dahil).
    /// </summary>
    public partial class ChunkManager
    {
        const int GEOR = 0, STUC = 1, VICT = 2, MANS = 3, STON = 4, WARE = 5, POST = 6, CONT = 7, OFFI = 8, TGLASS = 9, TCONC = 10, TRES = 11;

        /// <summary>Üslup ölçüleri: aks, pencere eni, pervaz derinliği, kat yükseklikleri (zemin, 1., ara, son), denizlik payları (zemin, 1., ara), lento payları.</summary>
        struct Sty { public float bay, ww, rev, h0, h1, hu, ht, s0, s1, su, g0, g1, gu, mat; public int sash, sash2; }
        static readonly Sty[] STY = {
            new Sty { bay = 2.35f, ww = 1.08f, rev = .2f, h0 = 3.5f, h1 = 3.65f, hu = 3.05f, ht = 2.5f, s0 = .8f, s1 = .42f, su = .72f, g0 = .6f, g1 = .55f, gu = .5f, mat = FacGeo.BRICK, sash = 1, sash2 = 0 },
            new Sty { bay = 2.5f, ww = 1.15f, rev = .22f, h0 = 3.8f, h1 = 3.9f, hu = 3.25f, ht = 2.8f, s0 = .85f, s1 = .2f, su = .75f, g0 = .65f, g1 = .7f, gu = .6f, mat = FacGeo.RENDER, sash = 1, sash2 = 2 },
            new Sty { bay = 2.9f, ww = 1.2f, rev = .18f, h0 = 3.4f, h1 = 3.2f, hu = 3f, ht = 2.8f, s0 = .8f, s1 = .75f, su = .75f, g0 = .55f, g1 = .5f, gu = .5f, mat = FacGeo.BRICK, sash = 2, sash2 = 0 },
            new Sty { bay = 2.7f, ww = 1.25f, rev = .2f, h0 = 3.6f, h1 = 3.35f, hu = 3.2f, ht = 3f, s0 = .85f, s1 = .7f, su = .7f, g0 = .6f, g1 = .55f, gu = .5f, mat = FacGeo.BRICK, sash = 2, sash2 = 1 },
            new Sty { bay = 3.1f, ww = 1.7f, rev = .32f, h0 = 4.5f, h1 = 3.9f, hu = 3.6f, ht = 3.1f, s0 = .7f, s1 = .5f, su = .7f, g0 = .7f, g1 = .55f, gu = .55f, mat = FacGeo.STONE, sash = 4, sash2 = 3 },
            new Sty { bay = 3.2f, ww = 2f, rev = .28f, h0 = 4f, h1 = 3.7f, hu = 3.6f, ht = 3.4f, s0 = .9f, s1 = .9f, su = .9f, g0 = .6f, g1 = .55f, gu = .55f, mat = FacGeo.BRICK, sash = 4, sash2 = 4 },
            new Sty { bay = 3.3f, ww = 2.1f, rev = .12f, h0 = 3f, h1 = 2.8f, hu = 2.8f, ht = 2.8f, s0 = .9f, s1 = .9f, su = .9f, g0 = .4f, g1 = .35f, gu = .35f, mat = FacGeo.BRICK, sash = 3, sash2 = 5 },
            new Sty { bay = 3.2f, ww = 1.5f, rev = .3f, h0 = 3.7f, h1 = 3.05f, hu = 3.05f, ht = 3.05f, s0 = .5f, s1 = .32f, su = .32f, g0 = .5f, g1 = .38f, gu = .38f, mat = FacGeo.BRICK, sash = 5, sash2 = 5 },
            new Sty { bay = 3f, ww = 2.5f, rev = .35f, h0 = 4.6f, h1 = 3.7f, hu = 3.7f, ht = 3.7f, s0 = .1f, s1 = .8f, su = .8f, g0 = .6f, g1 = .35f, gu = .35f, mat = FacGeo.STONE, sash = 10, sash2 = 5 } };

        static readonly int[][] WALLC = {
            new[] { 0x9a7f5c, 0x8d7353, 0xa38a66, 0x7b6751, 0x6d5b4d, 0x94724f, 0x8a6248 },                       // Georgian: Londra sarı/kahve tuğlası
            new[] { 0xefe9dc, 0xe9e0cd, 0xf1ede4, 0xe4dac8, 0xefe9dc, 0xd3dade, 0xe9d6bd, 0xd5d9c4, 0xe3cbc4 },   // sıvalı: krem, tek tük pastel
            new[] { 0x8f4c3a, 0x9d5843, 0xa98d66, 0xb0a389, 0x84483a, 0xa2694c, 0x94785a },
            new[] { 0x9a4734, 0x8b4032, 0xa5563f, 0x93503c, 0xad6549 },
            new[] { 0xd3cdbe, 0xc8c1b1, 0xdad4c6, 0xbab3a4, 0xcfc4ae },                                            // Portland taşı
            new[] { 0x8d6e50, 0x7d5844, 0x977553, 0x6f5647, 0xa08362 },
            new[] { 0x9c6e56, 0x8c7963, 0xab9c86, 0x7f5a48, 0xb5aa9a },
            new[] { 0xb39a7e, 0x5f5650, 0x8d614d, 0xc6baa5, 0x474442, 0xa77c5e },
            new[] { 0xcbc5b8, 0x9ea4a8, 0xb9b0a0, 0x6c7277, 0xd6d2c8 },
            new[] { 0x4a5258, 0x7f898f, 0x2f353a, 0xa9b0b4 }, new[] { 0xc3bdb0, 0xada79b, 0xd2cdc2, 0x9b958a }, new[] { 0xb8a48b, 0xd9d3c6, 0x8a6a55, 0x757a7d, 0xc9c4ba } };
        static readonly int[] DOORC = { 0x1b2a41, 0x16181a, 0x6e1a22, 0x1f4634, 0x2c4d63, 0x7a2f1c, 0xe3dfd3, 0x4b2d3e, 0xb58a2c, 0x35566b, 0x16181a };
        static readonly Color32 fIron = Ct.Hex(0x17191b); static readonly Color fTrimW = Ct.Hex(0xe9e4d8), fTrimS = Ct.Hex(0xd2c9b5), fPot = Ct.Hex(0xa65f41), fLead = Ct.Hex(0x6b7075), fSlate = Ct.Hex(0x565b63);

        class BFace { public Fr F; public float len, set; public int kind; public bool shop, main; }   // kind: 0 komşuya yaslı, 1 sokak, 2 avlu
        class Bld
        {
            public float cx, cz, w, d, a, h, seed; public int st, n, front, face = -1; public bool free, tower, plainFront, noProj; public Color pf; public float yb = .25f;
            public int step, hide = -1; public bool upper, level, noAttic; public float mansK = 1; public float[] cut; public RoofRow row; public float eave; public int cov; public Bld[] mate; public float ridge; public int cw, cwt; public bool ct, noDoor; public int gq = -1, goth; public float gu;   // semte göre kütle (ChunkManager.Massing.cs)
            public Color wall, trim, frame, door; public float[] fy; public BFace[] f; public Col col;
            public float Top => fy[n];
            public Vector2 P(float u, float v) { float c = Mathf.Cos(a), s = Mathf.Sin(a); return new Vector2(cx + u * c + v * s, cz - u * s + v * c); }
        }
        /// <summary>Cephe üretiminin hedefi: uzak ya da yakın. p yalnız yakında dolu (CityProp malzemesi).</summary>
        public class Dt { public FacGeo g, r; public Geo p, lf; public bool near; }
        static readonly Dt dFar = new Dt { g = new FacGeo(), r = new FacGeo() }, dNear = new Dt { g = new FacGeo(), r = new FacGeo(), p = new Geo(), lf = new Geo(), near = true };
        static readonly FacGeo facS = new FacGeo();   // her zaman çizilen: avlu ve komşu duvarları, bacalar, çatı pencereleri, kuleler

        static Color Mt(Color c, float mat) { c.a = mat; return c; }
        static Color Mx(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // =====================================================================
        //  arsa kaydı ve üslup seçimi
        // =====================================================================
        /// <summary>Arsaya bina koy (OBox ölçüleri). h istenen yükseklik; çarpışma yüksekliği üslubun kat yüksekliklerine göre düzeltilir.</summary>
        static Bld AddB(Ctx x, float cx, float cz, float w, float d, float a, float h, Col col, bool free = false, int st = -1, float yb = .25f)
        {
            if (Geo.Zone != null && StreetZone.Removed(cx, cz)) return null;   // yeni sokağın üstünde kalan bina
            if (Geo.Zone != null && LukeNear(x.i, x.j) && LukeHit(col ?? Col.OBB(cx, cz, w / 2, d / 2, a, h))) return null;   // St Luke's Chelsea'nin yeri
            if (Geo.Cuts != null)
            {
                float c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a)), ex = c * w / 2 + s * d / 2, ez = s * w / 2 + c * d / 2;
                if (Geo.CutHit(cx - ex, cz - ez, cx + ex, cz + ez, out _))
                {
                    if (c > .01f && s > .01f) return null;
                    float X0 = cx - ex, X1 = cx + ex, Z0 = cz - ez, Z1 = cz + ez; if (!Geo.ClipRect(ref X0, ref Z0, ref X1, ref Z1)) return null;
                    cx = (X0 + X1) / 2; cz = (Z0 + Z1) / 2; bool turned = s > .5f; w = turned ? Z1 - Z0 : X1 - X0; d = turned ? X1 - X0 : Z1 - Z0;
                }
            }
            var b = new Bld { cx = cx, cz = cz, w = w, d = d, a = a, h = h, free = free, st = st, col = col, yb = yb, tower = st >= TGLASS, seed = Geo.TH(cx, cz, 800) };
            if (Geo.Cuts != null) for (int k = 0; k < 4 && !b.noProj; k++) { var p = b.P((k < 2 ? -1 : 1) * w / 2, (k % 2 == 0 ? -1 : 1) * d / 2); b.noProj = Geo.CutPt(p.x, p.y, 2.5f); }
            x.blds.Add(b); return b;
        }

        /// <summary>Semt karakteri: ~4 blokluk düzensiz bölgeler (0 sıvalı/Belgravia, 1 Georgian, 2 Viktorya, 3 karışık/savaş sonrası, 4 depo).</summary>
        static int Zone(int i, int j, float d)
        {
            float px = i + 1.3f * Mathf.Sin(j * .9f), pz = j + 1.3f * Mathf.Sin(i * .8f + 2); float t = Geo.TH(Mathf.Floor(px / 4), Mathf.Floor(pz / 4), 811);
            if (i >= -13 && i <= -4 && j >= -3 && j <= 4) t *= .45f;                                         // batı: Belgravia / Kensington / Notting Hill
            if (i >= 8 && i <= 16 && j >= -4 && j <= 6) t = .62f + t * .38f;                                   // doğu: Shoreditch / Docklands
            return t < .2f ? 0 : t < .42f ? 1 : t < .72f ? 2 : t < .88f ? 3 : 4;
        }
        static readonly float[][] MIX = {   //        GEOR  STUC  VICT  MANS  STON  WARE  POST  CONT  OFFI
            new[] { .2f, .55f, .06f, .12f, .02f, 0f, .02f, .03f, 0f }, new[] { .58f, .12f, .12f, .08f, .02f, .01f, .03f, .04f, 0f }, new[] { .1f, .06f, .56f, .12f, .01f, .03f, .06f, .06f, 0f },
            new[] { .12f, .05f, .22f, .13f, .04f, .06f, .2f, .16f, .02f }, new[] { .08f, 0f, .18f, .08f, .04f, .36f, .06f, .18f, .02f } };
        static int PickStyle(Ctx x, Bld b, float d, int n, bool shop)
        {
            // komşu 2–4 ev aynı girişimin işi: üslup ~18 m'lik gruplarla seçilir; altıda biri sonradan araya girmiş farklı yapı
            float gx = Mathf.Floor(b.cx / 18), gz = Mathf.Floor(b.cz / 18), r = Geo.TH(gx, gz, 821); bool infill = Geo.TH(b.cx, b.cz, 822) < .16f; if (infill) r = Geo.TH(b.cx, b.cz, 823);
            if (d > .62f) { float[] m = { .03f, .03f, .06f, .2f, .32f, .08f, .03f, .11f, .14f }; for (int k = 0; k < 9; k++) { if (r < m[k]) return Tall(k, n); r -= m[k]; } return STON; }
            var mix = MIX[infill ? 3 : Zone(x.i, x.j, d)]; for (int k = 0; k < 9; k++) { if (r < mix[k]) return Tall(k, n); r -= mix[k]; }
            return Tall(VICT, n);
        }
        /// <summary>Chelsea bölgesi: savaş sonrası/çağdaş/depo üslubu yerine Georgian, sıvalı, Viktorya ve kırmızı tuğla konak (boyut ve yer değişmez).</summary>
        static int Chelsea(Bld b)
        {
            if (b.st <= MANS || b.n > 6) return b.st; float r = Geo.TH(Mathf.Floor(b.cx / 18), Mathf.Floor(b.cz / 18), 824);
            return b.n >= 5 || Mathf.Min(b.w, b.d) > 13 ? MANS : r < .3f ? GEOR : r < .55f ? STUC : VICT;
        }
        /// <summary>Sıra ev üslupları 5 kattan yükseğe çıkmaz: apartman ya da taş cepheye döner.</summary>
        static int Tall(int st, int n) => n > 8 && st < STON ? CONT : n > 5 && (st == GEOR || st == VICT) ? MANS : n > 6 && st == STUC ? STON : n > 6 && st == POST ? CONT : st;

        // =====================================================================
        //  blok sonu: cephe türleri, geri çekme, üretim
        // =====================================================================
        static void Arch(Ctx x, Chunk ch)
        {
            var L = x.blds; float ax = x.ax, az = x.az, A = x.A, dn = District(x.i, x.j); ch.det = x.det; int mq = Quarter(x.i, x.j), mid = mq == Q_NONE || RULE[mq].level <= 0 ? 0 : MidFloors(L); bool zn = StreetZone.Block(x.i, x.j); int cwLast = 0;   // organik bölge: cephe yönü gerçek sokağa göre
            foreach (var b in L)
            {
                b.n = Mathf.Max(1, JsRound((b.h - b.yb) / 3.2f)); if (!b.tower) b.n = Mathf.Min(b.n, Mathf.Max(2, JsRound(Mathf.Min(b.w, b.d) * 1.05f + .5f)));   // dar arsada kalem gibi bina olmasın
                Frames(b, null);
                float best = -1;
                for (int q = 0; q < 4; q++)
                {
                    var f = b.f[q]; int cov = 0;
                    for (int k = 1; k <= 3; k++) { var p = f.F.P(f.len * k / 4, -.6f); foreach (var o in L) if (o != b && o.col != null && o.col.Contains(p.x, p.y, 0)) { cov++; break; } }
                    var m = f.F.P(f.len / 2, -2.2f); bool street = b.free || m.x < ax - .4f || m.x > ax + A + .4f || m.y < az - .4f || m.y > az + A + .4f || (x.nearRoad != null && x.nearRoad(m.x, m.y));
                    float fd = 0; if (zn) { fd = StreetZone.FrontD(m.x, m.y); street = b.free || fd < 6.5f; if (b.face == q) { street = true; cov = 0; } }
                    f.kind = cov >= 2 ? 0 : street ? 1 : 2;
                    foreach (var s in x.shopAt) { float du = (s.x - f.F.ox) * f.F.ux + (s.y - f.F.oz) * f.F.uz, dv = (s.x - f.F.ox) * f.F.vx + (s.y - f.F.oz) * f.F.vz; if (Mathf.Abs(dv) < .5f && du > 0 && du < f.len) f.shop = true; }
                    if (f.kind == 1) { float sc = f.len + (q < 2 ? 4 : 0) + (f.shop ? 6 : 0) + Geo.TH(b.cx, b.cz, 830 + q); if (zn) sc = 60 - 4 * fd + (f.shop ? 30 : 0) + f.len * .3f + (b.face == q ? 200 : 0); if (sc > best) { best = sc; b.front = q; } }
                }
                if (zn && best < 0)
                {   // hiçbir yüzü sokağa yakın değil: en yakın sokağa bakan açık yüz ön cephe olur
                    float bd = 1e9f; int bq = -1; for (int q = 0; q < 4; q++) { if (b.f[q].kind == 0) continue; var m = b.f[q].F.P(b.f[q].len / 2, -2.2f); float fd = StreetZone.FrontD(m.x, m.y); if (fd < bd) { bd = fd; bq = q; } }
                    if (bq >= 0) { b.f[bq].kind = 1; b.front = bq; best = 0; }
                }
                if (best >= 0) b.f[b.front].main = true;
                bool shop = false; foreach (var f in b.f) shop |= f.shop;
                bool own = b.st >= 0; if (!own) { b.st = PickStyle(x, b, dn, b.n, shop); if (zn) b.st = Chelsea(b); }
                Mass(x, b, mq, mid, own); if (CurtainOn) Curtain(x, b, mq, dn, ref cwLast);
            }
            if (RoofsOn) RoofRows(x, L, mq, dn);   // sıralar, çatı kararı, ortak saçak (ChunkManager.Roofs.cs)
            if (zn && CourtsOn) OrgMark(x, L); else if (x.ct != null) CourtMark(x, L);   // avlu planı ve geçit (ChunkManager.Court.cs)
            foreach (var b in L)
            {
                bool shop = false; foreach (var f in b.f) shop |= f.shop;
                b.goth = GothLot(b, mq); if (b.goth > 0) { b.noProj = true; b.step = 0; } Palette(b); if (b.goth > 0) GothPal(b); if (b.plainFront) { b.wall = b.pf; b.trim = Mt(Mul(b.pf, .82f), FacGeo.STONE); b.front = 0; foreach (var f in b.f) f.main = false; b.f[0].main = true; } if (b.cw > 0) CurtainPal(b);
                if (!b.tower) { Floors(b, shop); if (b.row != null) EaveFit(b); } else { b.n = 1; b.fy = new[] { b.yb, b.h }; }
                // cephe geri çekmesi: dükkânsız sıra evlerde blok kenarı boyunca ortak (ön bahçe / avlu); sokak böylece yer yer genişler
                if (!b.tower && !b.free && !b.noProj)
                {
                    var set = new float[4];
                    for (int q = 0; q < 4; q++)
                    {
                        var f = b.f[q]; if (f.kind != 1 || f.shop || b.st > MANS) continue;
                        float across = q < 2 ? b.d : b.w; if (b.face >= 0) { if (q == b.face && across > 6.3f) set[q] = 1.35f; continue; } if (across < 8.5f) continue;
                        int side = Mathf.Abs(f.F.vx) > Mathf.Abs(f.F.vz) ? (f.F.vx > 0 ? 0 : 1) : (f.F.vz > 0 ? 2 : 3); float r = Geo.TH(x.i * 64 + side * 7, x.j * 64, 831);
                        set[q] = b.st == MANS ? (r < .5f ? 1.1f : 0) : r < .2f ? 0 : r < .5f ? 1.35f : r < .8f ? 1.9f : 2.5f;
                    }
                    if (set[0] + set[1] + set[2] + set[3] > 0) Frames(b, set);
                }
                massP.Clear(); if (b.tower) { if (b.col != null) b.col.h = b.Top; Tower(x, b); continue; }
                Split(b, mq); if (massP.Count > 0) PartCols(x, b); else if (b.col != null) b.col.h = b.Top;
                for (int q = 0; q < 4; q++)
                {
                    var f = b.f[q]; int qq = q; var bb = b;
                    if (CourtSkin(x, b, f, q, f.kind == 1)) { } else if (f.kind == 1 && f.len > 2.2f) x.det.Add(t => Facade(t, bb, bb.f[qq], qq)); else Rear(facS, b, f, q); WallScatter(x, b, f, q);
                }
                if (massP.Count == 0) RoofOf(x, b); else Parts(x, b); if (b.gq < 0) Solid(x, b, b.Top);
            }
            if (x.ct != null && x.ct.gate != null) CourtBuild(x);
            if (RoofsOn) RoofBuild(x); if (RoofTest != null) RoofCensus(x, L, mq); if (MimTest != null) MimCensus(x, L, mq);
            dFar.g.Clear(); dFar.r.Clear(); foreach (var a in x.det) a(dFar);
        }

        /// <summary>Binanın dolu gövdesi örtme elemesine (Occlusion.cs). Çatı, baca, cumba ve balkon sayılmaz: eksik örtmek görüntüyü bozmaz.</summary>
        static void Solid(Ctx x, Bld b, float top) => x.solid.Add(new Occlusion.Box { cx = b.cx, cz = -b.cz, c = Mathf.Cos(b.a), s = Mathf.Sin(b.a), hw = b.w / 2, hd = b.d / 2, top = top - .05f });

        static void Frames(Bld b, float[] set)
        {
            float hw = b.w / 2, hd = b.d / 2, u0 = -hw, u1 = hw, v0 = -hd, v1 = hd; if (set != null) { v0 += set[0]; v1 -= set[1]; u0 += set[2]; u1 -= set[3]; }
            float c = Mathf.Cos(b.a), s = Mathf.Sin(b.a); var o = b.P(u0, v0); var p01 = b.P(u0, v1); var p10 = b.P(u1, v0); var old = b.f;
            if (set != null) { var m = b.P((u0 + u1) / 2, (v0 + v1) / 2); b.cx = m.x; b.cz = m.y; b.w = u1 - u0; b.d = v1 - v0; }
            b.f = new[] { new BFace { F = new Fr(o.x, o.y, c, -s, s, c), len = u1 - u0 }, new BFace { F = new Fr(p01.x, p01.y, c, -s, -s, -c), len = u1 - u0 },
                          new BFace { F = new Fr(o.x, o.y, s, c, c, -s), len = v1 - v0 }, new BFace { F = new Fr(p10.x, p10.y, s, c, -c, s), len = v1 - v0 } };
            if (old != null) for (int q = 0; q < 4; q++) { b.f[q].kind = old[q].kind; b.f[q].shop = old[q].shop; b.f[q].main = old[q].main; b.f[q].set = set[q]; }
        }

        static void Palette(Bld b)
        {
            float g = b.free ? b.seed : Geo.TH(Mathf.Floor(b.cx / 18), Mathf.Floor(b.cz / 18), 841); var W = WALLC[b.st];
            if (b.st == STUC && Geo.TH(b.cx, b.cz, 842) < .35f) g = b.seed;                                   // sıvalı evlerde her sahip kendi rengini boyar
            var c = Ct.Hex(W[(int)(g * W.Length) % W.Length]); float k = .93f + .13f * Geo.TH(b.cx, b.cz, 843), wm = (Geo.TH(b.cx, b.cz, 844) - .5f) * .05f;
            c = new Color(c.r * k + wm, c.g * k, c.b * k - wm); float mat = b.st < STY.Length ? STY[b.st].mat : b.st == TGLASS ? FacGeo.METAL : b.st == TRES && g > .6f ? FacGeo.BRICK : FacGeo.CONC;
            if (b.st == POST && g > .8f) mat = FacGeo.RENDER; if (b.st == OFFI && g > .35f && g < .8f) mat = FacGeo.METAL;
            b.wall = Mt(c, mat);
            float t = Geo.TH(b.cx, b.cz, 845);
            b.trim = Mt(b.st == GEOR || b.st == STUC ? Mul(fTrimW, .92f + .1f * t) : b.st == STON ? Mul(c, 1.04f) : b.st == POST || b.st == CONT ? Ct.Hex(t < .5f ? 0xb8b2a6 : 0x8f8b84) : Mul(fTrimS, .88f + .16f * t), FacGeo.RENDER);
            b.frame = b.st <= MANS ? (t < .84f ? Ct.Hex(0xe8e5dc) : t < .92f ? Ct.Hex(0x2a2d30) : Ct.Hex(0x4c5a52)) : b.st == STON ? Ct.Hex(t < .5f ? 0x2e3b36 : 0x3a3d40) : b.st == WARE ? Ct.Hex(t < .6f ? 0x25282a : 0x33463f) : b.st == POST ? Ct.Hex(0xdedbd2) : Ct.Hex(t < .7f ? 0x2b2e31 : 0x55504a);
            b.door = Ct.Hex(DOORC[(int)(Geo.TH(b.cx, b.cz, 846) * DOORC.Length)]);
        }

        static void Floors(Bld b, bool shop)
        {
            var S = STY[b.st]; float k = .965f + .07f * (b.level ? Geo.TH(Mathf.Floor(b.cx / 36), Mathf.Floor(b.cz / 36), 1117) : Geo.TH(b.cx, b.cz, 850)); b.fy = new float[b.n + 1]; b.fy[0] = b.yb;
            for (int q = 0; q < b.n; q++)
            {
                float h = q == 0 ? S.h0 : q == 1 ? S.h1 : q == b.n - 1 ? S.ht : S.hu; if (q == 0 && shop) h = Mathf.Max(3.85f, h);
                b.fy[q + 1] = b.fy[q] + h * (q == 0 && shop ? 1 : k);
            }
        }

        // =====================================================================
        //  cephe parçaları
        // =====================================================================
        /// <summary>Yola bakan düz duvar parçası (çerçevede v düzleminde).</summary>
        static void FW(FacGeo g, Fr F, float u0, float u1, float v, float y0, float y1, Color c, float seed)
        {
            if (u1 - u0 < .012f || y1 - y0 < .012f) return;
            g.Q(F.P3(u0, v, y0), F.P3(u1, v, y0), F.P3(u1, v, y1), F.P3(u0, v, y1), new Vector3(-F.vx, 0, -F.vz), c, new Vector4(u0, y0, seed), new Vector4(u1, y0, seed), new Vector4(u1, y1, seed), new Vector4(u0, y1, seed), default);
        }
        /// <summary>Çıkma kutu: v0 dış yüz, v1 duvar. mask: 1 ön, 2 sol, 4 sağ, 8 üst, 16 alt.</summary>
        static void FB(FacGeo g, Fr F, float u0, float u1, float v0, float v1, float y0, float y1, Color c, float seed, int mask = 31)
        {
            if ((mask & 1) != 0) FW(g, F, u0, u1, v0, y0, y1, c, seed);
            Vector3 U = new Vector3(F.ux, 0, F.uz);
            if ((mask & 2) != 0) g.Q(F.P3(u0, v1, y0), F.P3(u0, v0, y0), F.P3(u0, v0, y1), F.P3(u0, v1, y1), -U, c, new Vector4(v1, y0, seed), new Vector4(v0, y0, seed), new Vector4(v0, y1, seed), new Vector4(v1, y1, seed), default);
            if ((mask & 4) != 0) g.Q(F.P3(u1, v0, y0), F.P3(u1, v1, y0), F.P3(u1, v1, y1), F.P3(u1, v0, y1), U, c, new Vector4(v0, y0, seed), new Vector4(v1, y0, seed), new Vector4(v1, y1, seed), new Vector4(v0, y1, seed), default);
            if ((mask & 8) != 0) g.Q(F.P3(u0, v0, y1), F.P3(u1, v0, y1), F.P3(u1, v1, y1), F.P3(u0, v1, y1), Vector3.up, c, new Vector4(u0, v0, seed), new Vector4(u1, v0, seed), new Vector4(u1, v1, seed), new Vector4(u0, v1, seed), default);
            if ((mask & 16) != 0) g.Q(F.P3(u0, v0, y0), F.P3(u1, v0, y0), F.P3(u1, v1, y0), F.P3(u0, v1, y0), Vector3.down, Mx(c, .7f), new Vector4(u0, v0, seed), new Vector4(u1, v0, seed), new Vector4(u1, v1, seed), new Vector4(u0, v1, seed), default);
        }
        static void Win(FacGeo g, Fr F, float u0, float u1, float v, float y0, float y1, Color fr, float type, float id)
        {
            fr.a = 1; g.Q(F.P3(u0, v, y0), F.P3(u1, v, y0), F.P3(u1, v, y1), F.P3(u0, v, y1), new Vector3(-F.vx, 0, -F.vz), fr, new Vector4(0, 0, id, type), new Vector4(1, 0, id, type), new Vector4(1, 1, id, type), new Vector4(0, 1, id, type), new Vector4(1, u1 - u0, y1 - y0, 0));
        }
        /// <summary>Parmaklık (CityRail): çerçevede v düzleminde u0–u1; tip 0 düz, 1 mızraklı, 2 süslü, 3 dolu panel.</summary>
        static void Rail(FacGeo r, Fr F, float u0, float u1, float v, float y, float H, Color c, float type)
        {
            if (u1 - u0 < .05f) return;
            r.Q(F.P3(u0, v, y), F.P3(u1, v, y), F.P3(u1, v, y + H), F.P3(u0, v, y + H), new Vector3(-F.vx, 0, -F.vz), c, new Vector4(u0, 0, H, type), new Vector4(u1, 0, H, type), new Vector4(u1, H, H, type), new Vector4(u0, H, H, type), default);
        }
        static Fr Side(Fr F, float u, float s) { var o = F.P(u, 0); return new Fr(o.x, o.y, F.vx, F.vz, F.ux * s, F.uz * s); }   // yan yüz çerçevesi: u ekseni içeri, v ekseni s·u
        static void RailBox(FacGeo r, Fr F, float u0, float u1, float v0, float v1, float y, float H, Color c, float type)
        { Rail(r, F, u0, u1, v0, y, H, c, type); Rail(r, Side(F, u0, 1), v0, v1, 0, y, H, c, type); Rail(r, Side(F, u1, 1), v0, v1, 0, y, H, c, type); }

        struct Op { public float u0, u1, y0, y1, type, id; public int deco; public bool blind; public Color fr; }
        static readonly List<Op> ops = new List<Op>(), ops2 = new List<Op>();

        /// <summary>Kat şeridi [ya, yb]: yakında boşluklu duvar + pervaz + içeride cam; uzakta yalnız duvarın önüne pencere dörtgeni.</summary>
        static void Strip(Dt t, Fr F, float len, float ya, float yb, List<Op> O, Color wc, Color rc, float seed, float rev, bool farWall = false)
        {
            var g = t.g;
            if (!t.near) { if (farWall) FW(g, F, 0, len, 0, ya, yb, wc, seed); foreach (var o in O) if (!o.blind) Win(g, F, o.u0, o.u1, -.035f, o.y0, o.y1, o.fr, o.type, o.id); return; }
            float cur = 0; Vector3 U = new Vector3(F.ux, 0, F.uz);
            foreach (var o in O)
            {
                FW(g, F, cur, o.u0, 0, ya, yb, wc, seed); FW(g, F, o.u0, o.u1, 0, ya, o.y0, wc, seed); FW(g, F, o.u0, o.u1, 0, o.y1, yb, wc, seed); cur = o.u1;
                float R = o.blind ? rev * .5f : rev;
                FJ(g, F, o.u0, R, o.y0, o.y1, U, rc, seed); FJ(g, F, o.u1, R, o.y0, o.y1, -U, rc, seed);
                g.Q(F.P3(o.u0, 0, o.y1), F.P3(o.u1, 0, o.y1), F.P3(o.u1, R, o.y1), F.P3(o.u0, R, o.y1), Vector3.down, Mx(rc, .6f), default, default, default, default, default);
                if (o.y0 > ya + .02f) g.Q(F.P3(o.u0, 0, o.y0), F.P3(o.u1, 0, o.y0), F.P3(o.u1, R, o.y0), F.P3(o.u0, R, o.y0), Vector3.up, rc, default, default, default, default, default);
                if (o.blind) FW(g, F, o.u0, o.u1, R, o.y0, o.y1, Mx(wc, .94f), seed); else Win(g, F, o.u0, o.u1, R, o.y0, o.y1, o.fr, o.type, o.id);
            }
            FW(g, F, cur, len, 0, ya, yb, wc, seed);
        }
        static void FJ(FacGeo g, Fr F, float u, float R, float y0, float y1, Vector3 n, Color c, float seed) =>
            g.Q(F.P3(u, 0, y0), F.P3(u, R, y0), F.P3(u, R, y1), F.P3(u, 0, y1), n, Mx(c, .88f), new Vector4(0, y0, seed), new Vector4(R, y0, seed), new Vector4(R, y1, seed), new Vector4(0, y1, seed), default);

        /// <summary>Avluya bakan ya da komşuya yaslanan cephe: düz duvar; avluda sade pencereler.</summary>
        static void Rear(FacGeo g, Bld b, BFace f, int q)
        {
            if (b.cw > 0 && f.kind == 2 && f.len >= 2.4f) { CurtainRear(g, b, f); return; }
            var wc = b.cw > 0 ? Mt(Ct.Hex(0x9b9890), FacGeo.CONC) : b.st == STUC || b.st == STON || b.st == OFFI ? Mt(Ct.Hex(WALLC[GEOR][(int)(b.seed * 5)]), FacGeo.BRICK) : Mx(b.wall, .95f);
            FW(g, f.F, 0, f.len, 0, b.yb, b.Top, wc, b.seed); if (f.kind != 2 || f.len < 2.4f) return;
            int nb = Mathf.Max(1, JsRound(f.len / 3)); float st = f.len / nb;
            for (int fl = 0; fl < b.n; fl++) for (int k = 0; k < nb; k++)
                {
                    float r = Geo.TH(f.F.ox + k * 1.7f, f.F.oz, 860 + q); if (r < .14f || Geo.TH(f.F.ox + k * 1.7f, f.F.oz + fl * 2.3f, 864 + q) < .08f) continue;   // düşey diziler kattan kata hizalı
                    float ww = r < .35f ? .75f : 1.15f, uc = st * (k + .5f) + (r - .5f) * .35f, y0 = b.fy[fl] + (r < .35f ? 1.25f : .9f), y1 = b.fy[fl + 1] - .5f; if (fl == 0 && r > .85f) { y0 = b.fy[0]; ww = .95f; }
                    Win(g, f.F, uc - ww / 2, uc + ww / 2, -.03f, y0, y1, Ct.Hex(0xdcd9d0), fl == 0 && r > .85f ? 7 : r > .5f ? 0 : 3, r * 7.77f % 1);
                }
        }

        // =====================================================================
        //  sokak cephesi
        // =====================================================================
        static void Facade(Dt t, Bld b, BFace f, int q)
        {
            var S = STY[b.st]; var F = f.F; float L = f.len, seed = b.seed, yb = b.yb; int n = b.n; bool near = t.near; var g = t.g;
            float H(int k) => Geo.TH(b.cx + q * 5.1f, b.cz, 900 + k);
            float Hw(int fl, int k) => Geo.TH(F.ox + k * 2.3f, F.oz + fl * 3.1f, 940 + q);
            if (b.goth > 0) { GothFacade(t, b, f); return; } if (b.plainFront && f.main) { PlainFront(t, b, f); return; } if (b.cw > 0) { CurtainFacade(t, b, f, q); if (near && f.main && !f.shop && !b.upper) F.Box(t.p, L * .5f + 1.3f, L * .5f + 1.48f, -.3f, -.22f, yb + 1.15f, yb + 1.5f, pSteel); return; }
            int nb = Mathf.Max(1, JsRound(L / (S.bay * (.94f + .14f * Geo.TH(b.cx, b.cz, 901))))); float pit = L / nb, ww = Mathf.Min(S.ww * (.94f + .13f * Geo.TH(b.cx, b.cz, 902)), pit - .62f); if (ww < .6f) ww = Mathf.Min(.6f, pit * .6f);
            bool res = b.st <= MANS || b.st == POST || b.st == CONT, porchRoom = f.set >= 1.3f;
            int kd = f.main && !f.shop && !b.noDoor ? (nb < 3 ? (H(1) < .5f ? 0 : nb - 1) : b.st >= STON ? nb / 2 : H(1) < .4f ? 0 : H(1) < .8f ? nb - 1 : nb / 2) : -1;
            var gc = b.st == GEOR && H(2) < .7f || b.st == STUC ? Mt(b.trim, H(3) < .75f ? FacGeo.RUST : FacGeo.RENDER) : b.st == STON ? Mt(b.wall, FacGeo.STONE) : b.st == MANS && H(2) < .5f ? Mt(b.trim, FacGeo.STONE) : b.wall;
            var rc = b.st == GEOR || b.st == STUC ? Mt(b.trim, FacGeo.RENDER) : b.wall;
            if (!near) { FW(g, F, 0, L, 0, yb, b.fy[1], gc, seed); FW(g, F, 0, L, 0, b.fy[1], b.Top, b.wall, seed); }

            // ---- cumbalar ----
            int bayA = -1, bayB = -1, bf0 = 0, bf1 = 0; float bdep = .78f;
            if (!b.noProj && !f.shop | n > 2 && L > 4.6f && pit > 2.1f)
            {
                float hb = H(5);
                if (b.st == VICT && hb < .72f) { bf0 = f.shop || f.set < 1.3f && !b.free ? 1 : 0; bf1 = Mathf.Min(n, hb < .3f ? bf0 + 1 : 2 + (hb < .5f ? 1 : 0)); bayA = kd == 0 ? nb - 1 : kd == nb - 1 ? 0 : (int)(H(6) * nb); }
                else if (b.st == MANS && hb < .75f) { bf0 = f.set > .9f && !f.shop ? 0 : 1; bf1 = Mathf.Max(bf0 + 1, n - (hb < .4f ? 1 : 0)); bayA = nb > 3 ? 1 : (kd == 0 ? nb - 1 : 0); if (nb > 4) bayB = nb - 2; if (kd == bayA || kd == bayB) bf0 = Mathf.Max(bf0, 1); }
                if (bf1 <= bf0) bayA = bayB = -1;
            }
            bool IsBay(int k, int fl) => (k == bayA || k == bayB) && fl >= bf0 && fl < bf1;
            // ---- balkon kolonları (çağdaş / savaş sonrası) ----
            int balM = b.st == CONT ? (H(8) < .75f ? 2 + (int)(H(9) * 2) : 0) : b.st == POST ? (H(8) < .6f ? 2 : 0) : 0, balO = (int)(H(10) * 3); bool stag = H(11) < .35f;
            bool Bal(int k, int fl) => balM > 0 && !b.noProj && fl > 0 && nb > 1 && (k + balO + (stag ? fl : 0)) % balM == 0;

            for (int fl = 0; fl < n; fl++)
            {
                float ya = b.fy[fl], yc = b.fy[fl + 1]; var wc = fl == 0 ? gc : b.wall; ops.Clear();
                if (fl == 0 && f.shop) { if (near) FW(g, F, 0, L, 0, ya, yc, wc, seed); }
                else
                {
                    for (int k = 0; k < nb; k++)
                    {
                        if (IsBay(k, fl)) continue; float uc = pit * (k + .5f), r = Hw(fl, k), id = r * 13.37f % 1; var o = new Op { id = id, fr = b.frame, deco = 1 };
                        if (k == kd && fl == 0)
                        {
                            float dw = b.st >= STON ? Mathf.Min(1.9f, pit - .5f) : 1.08f; o.u0 = uc - dw / 2; o.u1 = uc + dw / 2; o.y0 = ya + (b.st <= VICT ? .3f : .02f); o.y1 = Mathf.Min(yc - .45f, o.y0 + (b.st >= STON ? 3f : 2.72f));
                            o.type = b.st >= CONT || b.st == STON || b.st == WARE ? 10 : b.st == VICT || b.st == POST ? 7 : 8; o.fr = b.st >= STON ? b.frame : b.door; o.deco = 2; ops.Add(o); continue;
                        }
                        float s = fl == 0 ? S.s0 : fl == 1 ? S.s1 : S.su, gp = fl == 0 ? S.g0 : fl == 1 ? S.g1 : S.gu, w2 = ww; o.type = r < .13f ? S.sash2 : S.sash;
                        if (b.st == GEOR && fl > 1) o.type = r < .1f ? 0 : 1; if (fl == n - 1 && n > 3 && b.st <= STUC) gp += .12f;
                        if (b.st == OFFI && fl == 0) { w2 = pit - .5f; o.type = 10; }
                        if (b.st == STON && fl == 0) w2 = Mathf.Min(pit - .8f, 2.2f);
                        if (b.st == CONT) { bool big = (Geo.TH(b.cx + k, b.cz, 903) < .4f) ^ (stag && fl % 2 == 0); w2 = big ? Mathf.Min(pit - .6f, 2.3f) : ww; uc += (stag ? (fl % 2 == 0 ? .28f : -.28f) : 0) * (pit > 2.6f ? 1 : 0); }
                        if (Bal(k, fl)) { s = .05f; o.type = 6; w2 = Mathf.Min(1.9f, pit - .5f); }
                        if (fl == 0 && b.gq == q && GateBay(b, q, uc, w2)) continue;   // avlu geçidinin yeri
                        o.u0 = uc - w2 / 2; o.u1 = uc + w2 / 2; o.y0 = ya + s; o.y1 = yc - gp;
                        if ((b.st == GEOR || b.st == VICT || b.st == WARE) && r > .965f) o.blind = true;                       // örülmüş (kör) pencere
                        ops.Add(o);
                    }
                    Strip(t, F, L, ya, yc, ops, wc, rc, seed, S.rev);
                }
                if (near) foreach (var o in ops) Trim(t, b, F, o, fl, n, H(12));
                // balkonlar
                if (balM > 0) for (int k = 0; k < nb; k++) if (Bal(k, fl) && !(fl == 0))
                        {
                            float u0 = pit * k + .12f, u1 = pit * (k + 1) - .12f, vb = b.st == CONT ? -1.25f : -1.05f; bool solid = H(13) < .35f; var rl = solid ? (Color)Ct.Hex(b.st == POST ? (H(14) < .5f ? 0x9fb0ae : 0xc2b59b) : 0x6d6a66) : (Color)fIron;
                            FB(g, F, u0, u1, vb, 0, ya - .16f, ya + .02f, b.trim, seed); RailBox(t.r, F, u0 + .03f, u1 - .03f, vb + .04f, 0, ya, 1.1f, rl, solid ? 3 : 0);
                            if (near && Hw(fl, k + 9) < .5f) Clutter(t, F, u0 + .2f, u1 - .2f, vb + .2f, ya + .02f, Hw(fl, k + 5));
                        }
            }
            if (bayA >= 0) { BayWin(t, b, F, pit * (bayA + .5f), Mathf.Min(pit - .35f, 3f), bdep, bf0, bf1, H(15)); if (bayB >= 0) BayWin(t, b, F, pit * (bayB + .5f), Mathf.Min(pit - .35f, 3f), bdep, bf0, bf1, H(15)); }

            Orders(t, b, f, q, nb, pit, kd, bayA, bayB, H);
            if (near) { if (kd >= 0) Entrance(t, b, f, pit * (kd + .5f), H); if (f.set > .9f) Forecourt(t, b, f, kd >= 0 ? pit * (kd + .5f) : -9, H); if (!b.upper) Weather(t, b, f, nb, pit, bayA, H); }
        }

        /// <summary>Pencere çevresi: denizlik, lento/söve, alınlık, küçük demir balkon, çiçeklik.</summary>
        static void Trim(Dt t, Bld b, Fr F, Op o, int fl, int n, float hv)
        {
            var g = t.g; float w = o.u1 - o.u0, sd = b.seed; var tr = b.trim;
            if (o.deco == 2) return;
            bool toFloor = o.type == 6;
            switch (b.st)
            {
                case GEOR:   // yassı tuğla kemer + taş denizlik
                    if (fl > 0 || b.fy[1] - o.y1 > .3f) FW(g, F, o.u0 - .1f, o.u1 + .1f, -.012f, o.y1, o.y1 + .28f, Mt(Color.Lerp(b.wall, Ct.Hex(0xa3593f), .55f), FacGeo.BRICK), sd + .31f);
                    FB(g, F, o.u0 - .08f, o.u1 + .08f, -.09f, 0, o.y0 - .1f, o.y0, tr, sd, 27);
                    if (fl == 1 && hv < .55f && !b.noProj) { FB(g, F, o.u0 - .14f, o.u1 + .14f, -.34f, 0, o.y0 - .16f, o.y0 - .08f, tr, sd, 31); RailBox(t.r, F, o.u0 - .12f, o.u1 + .12f, -.32f, 0, o.y0 - .08f, .78f, fIron, 2); }
                    break;
                case STUC:   // sıva söve, birinci katta saçaklı alınlık
                    FB(g, F, o.u0 - .17f, o.u0, -.07f, 0, o.y0 - .04f, o.y1 + .17f, tr, sd, 7); FB(g, F, o.u1, o.u1 + .17f, -.07f, 0, o.y0 - .04f, o.y1 + .17f, tr, sd, 7); FB(g, F, o.u0, o.u1, -.07f, 0, o.y1, o.y1 + .17f, tr, sd, 17);
                    FB(g, F, o.u0 - .2f, o.u1 + .2f, -.13f, 0, o.y0 - .12f, o.y0 - .02f, tr, sd);
                    if (fl == 1 || fl == 0 && hv < .3f)
                    {
                        FB(g, F, o.u0 - .3f, o.u1 + .3f, -.24f, 0, o.y1 + .24f, o.y1 + .34f, tr, sd);
                        if (hv > .5f && fl == 1)
                        {   // üçgen alınlık
                            float u0 = o.u0 - .3f, u1 = o.u1 + .3f, y = o.y1 + .34f, yt = y + .34f, um = (u0 + u1) / 2; var nn = new Vector3(-F.vx, 0, -F.vz);
                            if (yt < b.fy[2 <= n ? 2 : n] - .05f) { g.Tri(F.P3(u0, -.18f, y), F.P3(u1, -.18f, y), F.P3(um, -.18f, yt), nn, tr, sd); g.Wall(F.P3(u0, -.24f, y), F.P3(um, -.24f, yt + .03f), F.P3(um, 0, yt + .03f), F.P3(u0, 0, y), tr, sd); g.Wall(F.P3(um, -.24f, yt + .03f), F.P3(u1, -.24f, y), F.P3(u1, 0, y), F.P3(um, 0, yt + .03f), tr, sd); }
                        }
                    }
                    break;
                case VICT:   // taş lento (kimi kilit taşlı), taş denizlik
                    FB(g, F, o.u0 - .16f, o.u1 + .16f, -.05f, 0, o.y1 - .02f, o.y1 + .27f, tr, sd, 23); if (hv < .5f) FB(g, F, (o.u0 + o.u1) / 2 - .1f, (o.u0 + o.u1) / 2 + .1f, -.1f, 0, o.y1 - .05f, o.y1 + .33f, tr, sd, 23);
                    FB(g, F, o.u0 - .12f, o.u1 + .12f, -.1f, 0, o.y0 - .12f, o.y0, tr, sd);
                    break;
                case MANS:   // taş bantlı söve
                    FB(g, F, o.u0 - .2f, o.u1 + .2f, -.06f, 0, o.y1, o.y1 + .3f, tr, sd, 23); FB(g, F, o.u0 - .14f, o.u1 + .14f, -.12f, 0, o.y0 - .13f, o.y0, tr, sd);
                    for (int k = 0; k < 3; k++) { float y = o.y0 + (o.y1 - o.y0) * (k + .5f) / 3 - .13f; FW(g, F, o.u0 - .24f, o.u0, -.03f, y, y + .26f, tr, sd); FW(g, F, o.u1, o.u1 + .24f, -.03f, y, y + .26f, tr, sd); }
                    break;
                case STON:
                    FB(g, F, o.u0 - .12f, o.u1 + .12f, -.08f, 0, o.y0 - .1f, o.y0, tr, sd);
                    if (fl > 0) { FB(g, F, o.u0 - .16f, o.u0, -.06f, 0, o.y0, o.y1 + .16f, tr, sd, 7); FB(g, F, o.u1, o.u1 + .16f, -.06f, 0, o.y0, o.y1 + .16f, tr, sd, 7); FB(g, F, o.u0, o.u1, -.06f, 0, o.y1, o.y1 + .16f, tr, sd, 17); }
                    if (fl == 1 || hv < .35f) FB(g, F, (o.u0 + o.u1) / 2 - .13f, (o.u0 + o.u1) / 2 + .13f, -.14f, 0, o.y1 - .06f, o.y1 + .32f, tr, sd, 23);
                    break;
                case WARE:   // koyu tuğla kemer, mavi tuğla denizlik
                    FW(g, F, o.u0 - .14f, o.u1 + .14f, -.015f, o.y1, o.y1 + .34f, Mt(Color.Lerp(b.wall, Ct.Hex(0x6a3f30), .6f), FacGeo.BRICK), sd + .4f); FB(g, F, o.u0 - .06f, o.u1 + .06f, -.08f, 0, o.y0 - .11f, o.y0, Mt(Ct.Hex(0x54565c), FacGeo.CONC), sd, 27);
                    break;
                case CONT:   // metal pervaz
                    if (!toFloor) FB(g, F, o.u0 - .03f, o.u1 + .03f, -.06f, 0, o.y0 - .05f, o.y0, Mt(b.frame, FacGeo.METAL), sd, 27);
                    break;
                case POST: if (!toFloor) FB(g, F, o.u0 - .1f, o.u1 + .1f, -.09f, 0, o.y0 - .09f, o.y0, tr, sd, 27); break;
            }
            // çiçeklik
            if (b.st <= MANS && !o.blind && o.id > .9f && fl > 0 && t.p != null)
            { F.Box(t.p, o.u0 + .08f, o.u1 - .08f, -.2f, -.03f, o.y0, o.y0 + .17f, Hx(0x4a4038)); int m = Mathf.Max(3, (int)(w / .2f)); for (int k = 0; k < m; k++) { float u = o.u0 + .14f + (w - .28f) * k / (m - 1), hh = .12f + .12f * Geo.TH(u, o.y0, 77); var q = F.P(u, -.13f); if (t.lf != null) t.lf.Sprig(q.x, o.y0 + .15f + hh * .5f, q.y, .1f, hh * .6f, 5, .1f, k % 3 == 1 ? Ct.Hex(hv < .5f ? 0xc2433f : 0xd08fb8) : Ct.Hex(0x4d7a3c)); } }
        }

        /// <summary>Balkondaki eşya: saksı, sandalye, bisiklet yerine kutu; her balkon aynı durmasın.</summary>
        static void Clutter(Dt t, Fr F, float u0, float u1, float v, float y, float r)
        {
            var p = t.p; float u = Mathf.Lerp(u0, u1, r); F.Cyl(p, u, v + .1f, y, .15f, .28f, Hx(0x9a5a3f), 7, 1.2f); { var q = F.P(u, v + .1f); t.lf.Sprig(q.x, y + .48f + r * .12f, q.y, .2f, .22f + r * .14f, 14, .17f, Ct.Hex(0x4b783c), r > .6f ? 0 : 1); }
            if (r > .25f) { float s = Mathf.Lerp(u1 - .3f, u0 + .3f, r); F.Box(p, s - .22f, s + .22f, v + .15f, v + .55f, y + .4f, y + .45f, Hx(0x8b6b48)); F.Box(p, s - .22f, s + .22f, v + .52f, v + .56f, y, y + .85f, Hx(0x8b6b48)); }
        }

        /// <summary>Üç yüzlü cumba (bf0–bf1 katları); zeminden başlamıyorsa altı eğik konsol, üstü kurşun/arduvaz örtü.</summary>
        static void BayWin(Dt t, Bld b, Fr F, float uc, float bw, float dep, int f0, int f1, float hv)
        {
            var g = t.g; float c = Mathf.Min(.62f, bw * .28f), u0 = uc - bw / 2, u1 = uc + bw / 2, y0 = b.fy[f0], y1 = b.fy[f1], sd = b.seed; var S = STY[b.st]; bool sq = b.st == MANS && hv < .4f; if (sq) c = .001f;
            var P = new[] { F.P(u0, 0), F.P(u0 + c, -dep), F.P(u1 - c, -dep), F.P(u1, 0) }; bool painted = hv < .45f && b.st == VICT; var wc = painted ? b.trim : b.wall;
            for (int k = 0; k < 3; k++)
            {
                var A = P[k]; var d = P[k + 1] - A; float len = d.magnitude; d /= len; Vector2 vi = new Vector2(-d.y, d.x); if (vi.x * F.vx + vi.y * F.vz < 0 && k == 1) vi = -vi;
                if (k != 1) { var m = (A + P[k + 1]) / 2 - F.P(uc, 0); if (Vector2.Dot(vi, m) > 0) vi = -vi; }
                var Q = new Fr(A.x, A.y, d.x, d.y, vi.x, vi.y);
                for (int fl = f0; fl < f1; fl++)
                {
                    float ya = b.fy[fl], yc = b.fy[fl + 1]; ops2.Clear(); float m = k == 1 ? .2f : .13f, r = Geo.TH(A.x + fl, A.y, 960 + k);
                    if (len > .55f) ops2.Add(new Op { u0 = m, u1 = len - m, y0 = ya + .72f, y1 = yc - .5f, type = k == 1 && len > 1.5f ? 2 : S.sash == 4 ? 3 : 0, id = r, fr = b.frame });
                    Strip(t, Q, len, ya, yc, ops2, wc, b.trim, sd, .1f, true);
                    if (t.near) { FB(g, Q, -.03f, len + .03f, -.07f, 0, ya + .6f, ya + .72f, b.trim, sd, 25); FB(g, Q, -.03f, len + .03f, -.05f, 0, yc - .5f, yc - .26f, b.trim, sd, 17); }
                    FB(g, Q, -.05f, len + .05f, -.1f, 0, yc - .1f, yc + .04f, b.trim, sd, 25);
                }
            }
            // üst örtü ve (konsolsa) alt
            Vector3 T3(Vector2 p, float y) => new Vector3(p.x, y, p.y); float yt = y1 + (f1 == b.n ? .04f : .55f); Vector3 b0 = F.P3(u0 + .1f, .02f, yt), b1 = F.P3(u1 - .1f, .02f, yt); var up = Vector3.up; var lead = Mt(f1 == b.n ? fLead : fSlate, FacGeo.METAL);
            Vector3 n3(Vector3 a, Vector3 q, Vector3 w) { var v = Vector3.Cross(q - a, w - a).normalized; return v.y < 0 ? -v : v; }
            void Tq(Vector3 a, Vector3 q, Vector3 w, Vector3 e) => g.Q(a, q, w, e, n3(a, q, w), lead, default, default, default, default, default);
            Tq(T3(P[1], y1 + .04f), T3(P[2], y1 + .04f), b1, b0); g.Tri(T3(P[0], y1 + .04f), T3(P[1], y1 + .04f), b0, n3(T3(P[0], y1 + .04f), T3(P[1], y1 + .04f), b0), lead, sd); g.Tri(T3(P[3], y1 + .04f), T3(P[2], y1 + .04f), b1, n3(T3(P[3], y1 + .04f), T3(P[2], y1 + .04f), b1), lead, sd);
            if (f0 > 0)
            {
                Vector3 k0 = F.P3(u0 + bw * .22f, 0, y0 - .65f), k1 = F.P3(u1 - bw * .22f, 0, y0 - .65f), a = T3(P[1], y0), e = T3(P[2], y0); var nn = Vector3.Cross(e - a, k1 - a).normalized; if (nn.y > 0) nn = -nn;
                g.Q(a, e, k1, k0, nn, b.trim, default, default, default, default, default); foreach (var (p, k, s) in new[] { (P[0], k0, -1f), (P[3], k1, 1f) }) { var o = s < 0 ? a : e; var m = Vector3.Cross(o - T3(p, y0), k - T3(p, y0)).normalized; if (m.y > 0) m = -m; g.Tri(T3(p, y0), o, k, m, b.trim, sd); }
            }
        }

        /// <summary>Cephe düzeni: subasman, kat silmeleri, saçak kornişi, plastırlar, köşe taşları, sürekli balkon, beton bantlar.</summary>
        static void Orders(Dt t, Bld b, BFace f, int q, int nb, float pit, int kd, int bayA, int bayB, System.Func<int, float> H)
        {
            var g = t.g; var F = f.F; float L = f.len, sd = b.seed, top = b.Top; bool near = t.near; int n = b.n; var tr = b.trim;
            if (near && !f.shop && !b.upper)
            {   // subasman, kapı boşluğu dışında
                float du0 = kd >= 0 ? pit * (kd + .5f) - (b.st >= STON ? 1f : .56f) : L, du1 = kd >= 0 ? pit * (kd + .5f) + (b.st >= STON ? 1f : .56f) : L; var pc = Mx(b.st == GEOR || b.st == STUC ? tr : Mt(tr, FacGeo.STONE), .86f);
                FB(g, F, 0, du0, -.07f, 0, b.yb, b.yb + .45f, pc, sd, 13); FB(g, F, du1, L, -.07f, 0, b.yb, b.yb + .45f, pc, sd, 11);
            }
            void Band(float y, float h, float o, Color c, int m = 27) => FB(g, F, -(o > .12f ? .02f : 0), L + (o > .12f ? .02f : 0), -o, 0, y, y + h, c, sd, m);
            void Cornice(float y, float s)
            {   // üç kademeli saçak; büyükse altında diş (dentil) sırası
                Band(y - .3f * s, .12f * s, .1f * s, tr); Band(y - .18f * s, .12f * s, .24f * s, tr, 31); Band(y - .06f * s, .12f * s, .4f * s, tr, 31);
                if (near && s > .95f) { int m = Mathf.Max(2, (int)(L / .42f)); for (int k = 0; k < m; k++) { float u = L * (k + .5f) / m; FB(g, F, u - .08f, u + .08f, -.2f * s, 0, y - .4f * s, y - .29f * s, tr, sd, 23); } }
            }
            switch (b.st)
            {
                case GEOR:
                    Band(b.fy[1] - .1f, .18f, .06f, tr); if (H(20) < .5f && n > 3) Band(b.fy[n - 1] - .06f, .12f, .05f, tr); Band(top + .72f, .14f, .1f, tr); FW(g, F, 0, L, 0, top, top + .75f, b.wall, sd); break;
                case STUC:
                    Band(b.fy[1] - .12f, .2f, .1f, tr); if (n > 3) Cornice(b.fy[n - 1], .7f); Cornice(top, 1.1f); FW(g, F, 0, L, 0, top, top + .65f, b.wall, sd); Band(top + .62f, .12f, .08f, tr);
                    if (!f.shop && n > 1 && f.main && H(21) < .6f && !b.noProj)
                    {   // birinci kat boyunca balkon
                        float y = b.fy[1]; FB(g, F, .1f, L - .1f, -.85f, 0, y - .02f, y + .12f, tr, sd); RailBox(t.r, F, .14f, L - .14f, -.81f, 0, y + .12f, .92f, fIron, 2);
                        if (near) for (int k = 0; k <= nb; k++) { float u = Mathf.Clamp(pit * k, .3f, L - .3f); FB(g, F, u - .09f, u + .09f, -.6f, 0, y - .32f, y - .02f, tr, sd, 23); }
                    }
                    break;
                case VICT:
                    for (int k = 1; k < n; k++) if (H(22 + k) < .6f) Band(b.fy[k] - .02f, H(22) < .5f ? .15f : .3f, .035f, H(23) < .5f ? tr : Mt(Color.Lerp(b.wall, Ct.Hex(0xc9a878), .55f), FacGeo.BRICK), 25);
                    Band(top - .32f, .14f, .07f, Mt(b.wall, FacGeo.BRICK)); Band(top - .18f, .18f, .16f, tr);
                    break;
                case MANS:
                    for (int k = 1; k < n; k++) Band(b.fy[k] - .05f, .2f, .06f, tr, 25); if (near) for (int k = 1; k < n; k++) { float y = (b.fy[k] + b.fy[k + 1]) / 2; FW(g, F, 0, .5f, -.02f, y, y + .16f, tr, sd); FW(g, F, L - .5f, L, -.02f, y, y + .16f, tr, sd); }
                    Cornice(top, 1);
                    if (near && nb > 2 && H(24) < .6f && bayA >= 0) for (int k = 0; k < nb; k++) if (k != bayA && k != bayB) for (int fl = 1; fl < n; fl++) if ((fl + k) % 2 == 1 || H(25) < .4f)
                                    { float u0 = pit * k + .15f, u1 = pit * (k + 1) - .15f, y = b.fy[fl]; FB(g, F, u0, u1, -.62f, 0, y - .02f, y + .1f, tr, sd); RailBox(t.r, F, u0 + .03f, u1 - .03f, -.59f, 0, y + .1f, .85f, fIron, H(26) < .5f ? 2 : 0); }
                    break;
                case STON:
                    {
                        float y1 = b.fy[1], y2 = b.fy[Mathf.Max(1, n - 1)]; Cornice(y1, .8f); Cornice(top, 1.5f); if (n > 3) Band(y2 - .15f, .24f, .14f, tr, 31);
                        for (int k = 0; k <= nb; k++) { if (nb > 4 && k % 2 == 1 && H(27) < .5f) continue; float u = Mathf.Clamp(pit * k, .3f, L - .3f), pw = .27f; if (y2 - y1 > 3) { FB(g, F, u - pw, u + pw, -.17f, 0, y1, y2 - .15f, tr, sd, 7); if (near) { FB(g, F, u - pw - .07f, u + pw + .07f, -.24f, 0, y2 - .55f, y2 - .15f, tr, sd); FB(g, F, u - pw - .06f, u + pw + .06f, -.23f, 0, y1, y1 + .3f, tr, sd); } } }
                        FW(g, F, 0, L, 0, top, top + .7f, tr, sd); Band(top + .66f, .14f, .07f, tr); break;
                    }
                case WARE:
                    for (int k = 0; k <= nb; k++) { float u = Mathf.Clamp(pit * k, .26f, L - .26f); FB(g, F, u - .26f, u + .26f, -.14f, 0, b.yb, top - .3f, b.wall, sd, 7); }
                    Band(top - .3f, .3f, .2f, Mt(Mul(b.wall, .85f), FacGeo.BRICK), 31); FW(g, F, 0, L, 0, top, top + .8f, b.wall, sd); Band(top + .78f, .12f, .07f, Mt(Ct.Hex(0x8b867b), FacGeo.CONC));
                    if (near && f.main && n > 2 && H(28) < .6f) { float u = pit * (nb / 2 + (nb % 2 == 0 ? 0 : .5f)), y = top - .7f; if (nb % 2 == 0) { FB(g, F, u - .09f, u + .09f, -1.5f, 0, y, y + .2f, Mt(Ct.Hex(0x2c3033), FacGeo.METAL), sd); FB(g, F, u - .14f, u + .14f, -1.45f, -1.15f, y - .35f, y, Mt(Ct.Hex(0x2c3033), FacGeo.METAL), sd); } }
                    break;
                case POST:
                    for (int k = 1; k <= n; k++) Band(b.fy[k] - .22f, .24f, .05f, tr, 25); FW(g, F, 0, L, 0, top, top + .5f, tr, sd); break;
                case CONT:
                    FW(g, F, 0, L, 0, top, top + .9f, b.wall, sd); Band(top + .88f, .06f, .04f, Mt(b.frame, FacGeo.METAL)); if (H(29) < .4f) for (int k = 1; k < n; k++) Band(b.fy[k] - .12f, .2f, .04f, tr, 25); break;
                case OFFI:
                    for (int k = 0; k <= nb; k++) { float u = Mathf.Clamp(pit * k, .22f, L - .22f); FB(g, F, u - .22f, u + .22f, -.3f, 0, b.yb, top, b.wall, sd, 7); }
                    for (int k = 1; k <= n; k++) Band(b.fy[k] - .28f, .5f, .16f, b.wall, 27); FW(g, F, 0, L, 0, top, top + .6f, b.wall, sd); break;
            }
        }

        /// <summary>Kapı önü: basamak, söve/alınlık ya da sütunlu saçak, lamba, zil paneli.</summary>
        static void Entrance(Dt t, Bld b, BFace f, float uc, System.Func<int, float> H)
        {
            var g = t.g; var F = f.F; float sd = b.seed, y = b.yb; var tr = b.trim;
            if (b.st >= STON) { FB(g, F, uc - 1.25f, uc + 1.25f, -.9f, 0, y + 3.05f, y + 3.2f, Mt(Ct.Hex(0x34383b), FacGeo.METAL), sd); F.Box(t.p, uc + 1.12f, uc + 1.3f, -.06f, 0, y + 1.15f, y + 1.5f, pSteel); return; }
            float out_ = Mathf.Min(f.set > .5f ? f.set - .1f : .32f, 1.35f); int ns = b.st == POST || b.st == CONT || b.st == MANS ? 1 : 2; float sh = (b.st <= VICT ? .3f : .12f) / ns;
            for (int k = 0; k < ns; k++) FB(g, F, uc - .72f - k * .06f, uc + .72f + k * .06f, -out_ * (k + 1) / ns, 0, y, y + sh * (ns - k), Mt(Ct.Hex(0xb9b3a6), FacGeo.STONE), sd, 15);
            float top = y + (b.st <= VICT ? .3f : .02f) + 2.72f;
            if (b.st == STUC && f.set > 1.3f || b.st == VICT && f.set > 1.3f && H(31) < .4f || b.st == MANS && H(31) < .5f && f.set > .9f)
            {   // sütunlu giriş
                float pr = Mathf.Min(f.set - .15f, 1.3f), yt = top + .12f; foreach (float s in new[] { -.82f, .82f }) { var p = F.P(uc + s, -pr + .16f); FB(g, F, uc + s - .19f, uc + s + .19f, -pr - .03f, -pr + .35f, y, y + .28f, tr, sd, 15); t.p.Tube(p.x, y + .28f, p.y, .145f, yt - y - .5f, Al(tr, 1), 9, .86f, false); FB(g, F, uc + s - .19f, uc + s + .19f, -pr - .03f, -pr + .35f, yt - .22f, yt, tr, sd); FB(g, F, uc + s - .12f, uc + s + .12f, -.09f, 0, y, yt, tr, sd, 7); }
                FB(g, F, uc - 1.06f, uc + 1.06f, -pr - .1f, 0, yt, yt + .34f, tr, sd); FB(g, F, uc - 1.16f, uc + 1.16f, -pr - .2f, 0, yt + .34f, yt + .44f, tr, sd); if (b.st == STUC) RailBox(t.r, F, uc - 1.05f, uc + 1.05f, -pr - .08f, 0, yt + .44f, .7f, fIron, 2);
            }
            else
            {   // yassı söve + konsollu saçak
                foreach (float s in new[] { -.72f, .72f }) { FB(g, F, uc + s - .13f, uc + s + .13f, -.1f, 0, y, top + .1f, tr, sd, 7); FB(g, F, uc + s - .08f, uc + s + .08f, -.3f, 0, top - .12f, top + .1f, tr, sd, 23); }
                FB(g, F, uc - .95f, uc + .95f, b.st == POST || b.st == CONT ? -.85f : -.38f, 0, top + .1f, top + .24f, b.st == POST || b.st == CONT ? Mt(Ct.Hex(0x74787a), FacGeo.METAL) : tr, sd);
            }
            var lp = F.P3(uc + .98f, -.16f, y + 2.3f); t.p.Ball(lp.x, lp.y, lp.z, .1f, Hx(0xffe9b8, NIGHTLIT)); F.Box(t.p, uc + .94f, uc + 1.02f, -.14f, 0, y + 2.4f, y + 2.46f, pBlack);
            if (b.st >= MANS) F.Box(t.p, uc + .9f, uc + 1.06f, -.04f, 0, y + 1.1f, y + 1.5f, pSteel);
        }

        /// <summary>Geri çekilmiş cephenin önü: Georgian/sıvalıda mızraklı parmaklık ve taş avlu, Viktorya'da alçak duvar, çalı, çakıl.</summary>
        static void Forecourt(Dt t, Bld b, BFace f, float ud, System.Func<int, float> H)
        {
            var F = f.F; float L = f.len, o = -f.set + .12f, sd = b.seed, y = b.yb; bool iron = b.st <= STUC || b.st == MANS && H(33) < .6f; var p = t.p; float a = ud - .62f, e = ud + .62f; if (ud < 0) { a = L; e = L; }
            F.Top(p, 0, L, o, -.02f, y + .012f, iron ? Hx(0x8f8a80) : Hx(H(34) < .4f ? 0x77705f : H(34) < .7f ? 0x5d7d47 : 0x8d8678)); if (ud >= 0) F.Top(p, a + .06f, e - .06f, o, -.02f, y + .02f, H(35) < .4f && b.st == VICT ? Hx(0x5b3b33) : Hx(0xa9a396));
            void Seg(float u0, float u1)
            {
                if (u1 - u0 < .3f) return;
                if (iron) { FB(t.g, F, u0, u1, o - .1f, o + .1f, y, y + .2f, Mt(Ct.Hex(0xa8a296), FacGeo.STONE), sd, 15); Rail(t.r, F, u0, u1, o, y + .2f, 1.12f, fIron, 1); }
                else
                {
                    FB(t.g, F, u0, u1, o - .11f, o + .11f, y, y + .72f, Mt(b.wall, FacGeo.BRICK), sd, 7); FB(t.g, F, u0 - .02f, u1 + .02f, o - .15f, o + .15f, y + .72f, y + .8f, Mt(b.trim, FacGeo.STONE), sd); FB(t.g, F, u0, u1, o + .11f, o + .12f, y, y + .72f, Mt(b.wall, FacGeo.BRICK), sd, 0);
                    if (H(36) < .6f && f.set > 1.5f) { int m = Mathf.Max(1, (int)((u1 - u0) / .8f)); for (int k = 0; k < m; k++) { float u = u0 + (u1 - u0) * (k + .5f) / m, hh = .95f + .5f * Geo.TH(F.ox + u, F.oz, 97), w = (u1 - u0) / m * .55f; if (t.lf == null) { F.Box(p, u - w, u + w, o + .16f, o + .62f, y, y + hh, Hx(0x3f6632)); continue; } var q = F.P(u, o + .4f); var gc = Ct.Hex(k % 2 == 0 ? 0x44703a : 0x4f7a3e); if (H(40) < .5f) t.lf.Hedge(q.x, q.y, w * 1.9f, .48f, F.Ang, y, hh, gc); else t.lf.Bush(q.x, y + hh * .5f, q.y, .42f, hh * .5f, gc); } }
                }
            }
            Seg(0, a); Seg(e, L); foreach (float u in new[] { a, e }) if (ud >= 0) FB(t.g, F, u - .13f, u + .13f, o - .14f, o + .14f, y, y + (iron ? 1.45f : 1.05f), iron ? Mt(Ct.Hex(0x1b1d1f), FacGeo.METAL) : Mt(b.trim, FacGeo.STONE), sd, 15);
            if (f.set > 1.8f && b.st != STUC && H(37) < .5f && ud >= 0) { float u = ud > L / 2 ? Mathf.Max(.5f, a - 1.1f) : Mathf.Min(L - .9f, e + .5f); F.Box(p, u, u + .55f, o + .75f, o + 1.4f, y, y + 1.02f, Hx(H(38) < .5f ? 0x2f3336 : 0x33573a, .8f)); F.Box(p, u - .02f, u + .57f, o + .72f, o + 1.42f, y + 1.02f, y + 1.09f, Hx(0x25282b, .8f)); }
        }

        /// <summary>Zamanın izleri: yağmur borusu, alarm kutusu, çanak, klima, kablo.</summary>
        static void Weather(Dt t, Bld b, BFace f, int nb, float pit, int bayA, System.Func<int, float> H)
        {
            var F = f.F; float L = f.len, top = b.Top; var p = t.p; var g = t.g; var pc = b.st == STUC ? Mt(b.wall, FacGeo.METAL) : Mt(Ct.Hex(H(41) < .7f ? 0x24272a : 0x7d8184), FacGeo.METAL);
            if (b.st <= WARE || b.st == POST)
            {   // yağmur borusu + hazne
                float u = H(40) < .5f ? .14f : L - .14f, y0 = f.shop ? b.fy[1] - .1f : b.yb + .1f; if (b.st == STON || b.st == WARE) u = u < 1 ? .62f : L - .62f;
                FB(g, F, u - .05f, u + .05f, -.13f, -.03f, y0, top - .35f, pc, b.seed, 7); FB(g, F, u - .14f, u + .14f, -.22f, 0, top - .5f, top - .28f, pc, b.seed); for (int k = 1; k < b.n; k++) FB(g, F, u - .08f, u + .08f, -.14f, 0, b.fy[k] + .4f, b.fy[k] + .46f, pc, b.seed, 7);
            }
            if (H(42) < .3f && b.n > 1) F.Box(p, L * .5f - .15f, L * .5f + .15f, -.1f, 0, b.fy[1] + .12f, b.fy[1] + .38f, Hx(H(43) < .5f ? 0xe2ddd0 : 0xc23b34, .8f));
            if ((b.st == VICT || b.st == POST) && H(44) < .35f && b.n > 1)
            {   // çanak anten
                float u = L * (H(45) < .5f ? .08f : .92f), y = b.fy[b.n] - .8f; var o = F.P3(u, -.32f, y); var nn = F.N(false, -1); F.Box(p, u - .02f, u + .02f, -.3f, 0, y - .02f, y + .02f, pSteel); Disc(p, o, nn, .3f, Hx(0xb9bcbe, .8f), 10); Disc(p, Off(o, nn, -.02f), -nn, .3f, Hx(0x8a8d90, .8f), 10);
            }
            if (b.st == GEOR && H(46) < .3f && b.n > 2) { float y = b.fy[2] - .25f; F.Box(p, .2f, L - .2f, -.03f, -.012f, y, y + .025f, pBlack); }   // cepheye sonradan çekilmiş kablo
            // bağlama demiri (S / yuvarlak plaka): eski tuğla duvarlarda
            if ((b.st == WARE || b.st == VICT || b.st == GEOR) && H(47) < .3f && b.n > 2) foreach (float u in new[] { pit, L - pit }) if (u > .4f && u < L - .4f) Disc(p, F.P3(u, -.03f, b.fy[2] - .12f), F.N(false, -1), .14f, pBlack, 10);
        }

        /// <summary>Oyuncunun girdiği dükkân / lokanta bloğunun ön cephesi: tabela ve vitrin ayrı çizilir; burada yalnız plastır, korniş, parapet.</summary>
        static void PlainFront(Dt t, Bld b, BFace f)
        {
            var F = f.F; float L = f.len, top = b.Top, sd = b.seed; var g = t.g; FW(g, F, 0, L, 0, b.yb, top, b.wall, sd);
            for (int k = 0; k <= 6; k++) { float u = Mathf.Clamp(L * k / 6, .3f, L - .3f); if (Mathf.Abs(u - L / 2) < 8.6f && k != 0 && k != 6) continue; FB(g, F, u - .3f, u + .3f, -.2f, 0, b.yb, top - .3f, b.trim, sd, 7); }
            // üst kat: tabelanın iki yanında söveli pencereler
            foreach (float o in new[] { -16.2f, -12f, 12f, 16.2f }) { float u = L / 2 + o; if (u < 1.6f || u > L - 1.6f || top < 8) continue; Win(g, F, u - .95f, u + .95f, -.03f, 5.75f, 8f, b.frame, 4, Geo.TH(F.ox + o, F.oz, 897)); foreach (float s in new[] { -1.03f, 1.03f }) FB(g, F, u + s - .09f, u + s + .09f, -.14f, 0, 5.65f, 8.15f, b.trim, sd, 7); FB(g, F, u - 1.2f, u + 1.2f, -.18f, 0, 8f, 8.2f, b.trim, sd); FB(g, F, u - 1.2f, u + 1.2f, -.2f, 0, 5.55f, 5.7f, b.trim, sd); }
            FB(g, F, 0, L, -.16f, 0, top - .45f, top - .28f, b.trim, sd); FB(g, F, -.02f, L + .02f, -.36f, 0, top - .28f, top - .1f, b.trim, sd); FW(g, F, 0, L, 0, top, top + .7f, b.wall, sd); FB(g, F, 0, L, -.08f, 0, top + .66f, top + .78f, b.trim, sd);
        }
    }
}
