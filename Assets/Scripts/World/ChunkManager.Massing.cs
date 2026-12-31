using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: semte göre kütle düzeni. Arsa, yol ve blok rastgelesi (Rng) değişmez; yalnız Arch()'ın üslup, kat sayısı, çatı ve üst kat
    /// geri çekmesi kararlarına semt kuralı uygulanır. Kural tablosu RULE; semt sınırları Quarter. Kuralı olmayan yerlerde çıktı eskisiyle aynıdır.
    /// Kademeli bina: alt gövde + içeri çekilmiş üst hacimler (Bld.upper). Hepsi bloğun birleşik mesh'lerine girer, yeni nesne/malzeme yoktur.
    /// Her hacmin kendi çarpışma kutusu vardır (yükseklik haritası ışığı ve gölgeyi terasa göre hesaplasın diye).
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>Kapalıyken şehir eski kütlesiyle kurulur (blok kurulmadan önce değiştirilmeli).</summary>
        public static bool MassingOn = true;

        public const int Q_NONE = 0, Q_WEST = 1, Q_SOHO = 2, Q_CHEL = 3, Q_CITY = 4, Q_RIVER = 5;
        struct Rule
        {
            public float historic;       // savaş sonrası/çağdaş yapının tarihî üsluba dönme olasılığı
            public float office;         // Viktorya sıra evinin taş/ofis/çağdaş yapıya dönme olasılığı (City)
            public float level;          // kat sayısının blok ortasına çekilme olasılığı; spread: izin verilen fark
            public int spread;
            public float mans;           // mansart olasılığı çarpanı
            public float step;           // uygun çağdaş binada kademe olasılığı
            public int maxStep;          // en çok kademe
            public float raise;          // uygun çağdaş binanın lo–hi kata yükselme olasılığı (kademeliler dahil)
            public int lo, hi;
            public float rear;           // arka kanat (alçak arka hacim) olasılığı
            public bool attic;           // eski geri çekilmiş çatı katı (Roof) kalsın mı
        }
        static readonly Rule[] RULE = {
            new Rule { mans = 1, attic = true },
            new Rule { historic = .65f, level = .8f, spread = 1, mans = 1.3f },                                                  // Westminster
            new Rule { historic = .5f, level = 1, spread = 1, mans = 1.1f, rear = .15f, attic = true },                         // Soho
            new Rule { level = .7f, spread = 1, mans = 1.2f },                                                                  // Chelsea
            new Rule { office = .7f, mans = 1, step = .55f, maxStep = 3, raise = 1, lo = 6, hi = 10, attic = true },            // City
            new Rule { mans = 1, step = .35f, maxStep = 2, raise = .6f, lo = 5, hi = 8, attic = true } };                       // nehir kıyısı
        const float SETMIN = 1.5f, SETLO = .08f, SETHI = .18f, UPMIN = 6.5f;   // geri çekme: derinliğin %8–18'i, en az 1,5 m; üst hacim en az 6,5 m

        /// <summary>Bloğun semti. Sınırlar simge yapıların oyundaki yerine göre (St Paul's 2,3 · Gherkin 7,-2 · Monument 5,6 · Leicester Square -2,-1 · Parlamento -3,5).</summary>
        public static int Quarter(int i, int j)
        {
            if (!MassingOn) return Q_NONE;
            if (StreetZone.Block(i, j)) return Q_CHEL;   // banliyö sınırıyla çakışan Chelsea blokları da buraya girer
            if (Suburb(i, j)) return Q_NONE;
            if (i >= 2 && i <= 8 && j >= -3 && j <= 6) return Q_CITY;
            if (i >= -5 && i <= -2 && j >= -4 && j <= -1) return Q_SOHO;
            if (i >= -8 && i <= -2 && j >= 0 && j <= 8) return Q_WEST;
            for (int a = 0; a <= 2; a++) for (int b = 0; b <= 2; b++) if (RiverD((i + a * .5f) * B, (j + b * .5f) * B) - HWR < 85) return Q_RIVER;
            return Q_NONE;
        }

        /// <summary>Kat sınırı: St Paul's ve Tower of London'ın 130 m çevresinde 6 kat (gerçekteki görüş koruması).</summary>
        static int ViewCap(float x, float z) => Hypot(x - 160, z - 223) < 130 || Hypot(x - 477, z - 480) < 130 ? 6 : 99;
        static int Slim(Bld b) => Mathf.Max(2, JsRound(Mathf.Min(b.w, b.d) * 1.05f + .5f));   // Arch'taki narinlik sınırı

        /// <summary>Bloktaki sıra binaların ortanca kat sayısı (mews ve kuleler dışında).</summary>
        static int MidFloors(List<Bld> L)
        {
            var c = new int[16]; int n = 0, s = 0; foreach (var b in L) { if (b.tower || b.plainFront || b.yb > 1) continue; int k = Mathf.Min(Mathf.Max(1, JsRound((b.h - b.yb) / 3.2f)), Slim(b)); if (k > 2) { c[Mathf.Min(k, 15)]++; n++; } }
            for (int k = 3; k < 16; k++) { s += c[k]; if (s * 2 >= n && n > 0) return k; }
            return 0;
        }

        /// <summary>Üslup seçildikten sonra: semte göre üslup ve kat düzeltmesi. own: arsayı veren kod üslubu kendisi seçmişti.</summary>
        static void Mass(Ctx x, Bld b, int q, int mid, bool own)
        {
            if (q == Q_NONE || b.tower || b.plainFront || b.yb > 1 || Mathf.Min(b.w, b.d) > 30) return;   // kule tabanına dokunma: kule onun üstünde
            ref readonly Rule R = ref RULE[q]; float gx = Mathf.Floor(b.cx / 18), gz = Mathf.Floor(b.cz / 18), g = Geo.TH(gx, gz, 1101), r = Geo.TH(b.cx, b.cz, 1102); int cap = Slim(b), st0 = b.st; b.mansK = R.mans; b.noAttic = !R.attic; b.level = R.level > 0 && q != Q_SOHO;
            if (!own && R.historic > 0 && (b.st == POST || b.st == CONT || b.st == OFFI) && r < R.historic) b.st = Tall(g < .4f ? GEOR : g < .62f ? (q == Q_WEST ? STUC : VICT) : g < .85f ? MANS : STON, b.n);
            if (R.level > 0 && mid > 0 && b.n > 2)
            {   // sokak boyunca ortak saçak: blok ortasına çekilir, kalanı en çok spread kat ayrılır
                int n = Geo.TH(b.cx, b.cz, 1103) < R.level && q != Q_SOHO ? mid : Mathf.Clamp(b.n, mid - R.spread, mid + R.spread); b.n = Mathf.Min(n, cap); if (!own) b.st = Tall(b.st, b.n);
            }
            if (R.office > 0 && !own && b.st == VICT && g < R.office && Mathf.Min(b.w, b.d) >= 6.5f)
            { float k = Geo.TH(b.cx, b.cz, 1104); b.st = k < .48f ? STON : k < .7f ? OFFI : k < .86f ? CONT : MANS; }
            bool modern = b.st == CONT || b.st == OFFI, big = b.w >= 8 && b.d >= 9; float thin = Mathf.Min(b.w, b.d); bool lone = true; foreach (var f in b.f) if (f.kind == 0) lone = false;   // lone: komşuya yaslanmıyor; dar olanı yükselmez, yoksa meydanda ince kule gibi durur
            int rise = Mathf.Min(cap, JsRound(thin * (lone && thin < 14 ? .55f : .8f)));
            if (q == Q_CITY && !b.free && (b.st == STON || modern || b.st == MANS && st0 == VICT))
            {   // City: blokta ortak taban yükseklik, parselde ±1 kat
                float t = R.lo + (R.hi - R.lo) * Geo.TH(x.i * 64, x.j * 64, 1105) * .75f; int n = JsRound(t + (Geo.TH(b.cx, b.cz, 1106) - .5f) * 2.6f); n = Mathf.Min(n, b.st == MANS ? 7 : b.st == STON ? 8 : 10); n = Mathf.Min(n, rise);
                b.n = Mathf.Max(b.n, Mathf.Min(n, ViewCap(b.cx, b.cz)));
            }
            else if (q == Q_RIVER && modern && big && b.n < R.lo && Geo.TH(b.cx, b.cz, 1107) < R.raise) b.n = Mathf.Max(b.n, Mathf.Min(rise, R.lo + (int)((R.hi - R.lo + 1) * .999f * Geo.TH(b.cx, b.cz, 1108))));
            // kademe sayısı: yalnız yeterince geniş ve 5+ katlı çağdaş/ofis yapıda
            if (R.step > 0 && modern && big && b.n >= 5 && Geo.TH(b.cx, b.cz, 1107) < R.step) b.step = Mathf.Min(R.maxStep, 1 + (int)(Geo.TH(b.cx, b.cz, 1109) * (lone && thin < 14 ? 1 : b.n >= 8 ? 3 : b.n >= 6 ? 2 : 1)));
            else if (R.rear > 0 && !b.free && b.n >= 4 && Mathf.Max(b.w, b.d) >= 9 && Geo.TH(b.cx, b.cz, 1110) < R.rear) b.step = -1;
        }

        /// <summary>Cepheler ve katlar kesinleşince: binayı alt gövde ve üst hacimlere ayırır. Dönen liste alttan üste (b dahil değil); boşsa bina bölünmedi.</summary>
        static readonly List<Bld> massP = new List<Bld>();
        static void Split(Bld b, int q)
        {
            massP.Clear(); if (b.step == 0) return;
            if (b.step < 0) { RearWing(b); return; }
            int K = Mathf.Min(b.step, b.n - 3), top = b.n; var fy = b.fy; float pct = SETLO + (SETHI - SETLO) * Geo.TH(b.cx, b.cz, 1111); var cur = b; int river = q == Q_RIVER ? RiverFace(b) : -1;
            bool two = b.n >= 8 && K < 3 && Geo.TH(b.cx, b.cz, 1112) < .5f;   // en alttaki geri çekilme iki kat yüksek
            int baseN = top - K - (two ? 1 : 0); bool back = Geo.TH(b.cx, b.cz, 1113) < .5f; int at = baseN;
            for (int k = 0; k < K; k++)
            {
                var s = new float[4]; bool any = false;
                for (int e = 0; e < 4; e++)
                {
                    var f = b.f[e]; if (f.kind == 0) continue; float dim = e < 2 ? cur.d : cur.w, v = Mathf.Max(SETMIN, dim * pct);
                    if (river >= 0) { if (e == river) v = Mathf.Max(2, v * 1.25f); else if (f.kind != 1) continue; else v = SETMIN; }   // kıyıda derin teras nehre bakar
                    else if (f.kind == 2 && !back) continue;
                    s[e] = v; any = true;
                }
                if (!any || cur.d - s[0] - s[1] < UPMIN || cur.w - s[2] - s[3] < UPMIN) break;
                int n = k == 0 && two ? 2 : 1; if (k == K - 1) n = top - at;
                var u = Upper(b, cur, s, fy, at, n); cur.cut = s; at += n; massP.Add(u); cur = u;
            }
            if (massP.Count == 0) { b.step = 0; return; }
            b.noAttic = true;
            var last = massP[massP.Count - 1]; int from = 0; foreach (var p in massP) if (p != last) from += p.n;   // yer kalmadıysa son hacim kalan katları alır
            int f0 = baseN + from; if (last.n != top - f0) { last.n = top - f0; last.fy = new float[last.n + 1]; System.Array.Copy(fy, f0, last.fy, 0, last.n + 1); last.yb = last.fy[0]; }
            b.n = baseN; b.fy = new float[baseN + 1]; System.Array.Copy(fy, b.fy, baseN + 1);
        }

        static Bld Upper(Bld b, Bld on, float[] s, float[] fy, int from, int n)
        {
            var u = new Bld { cx = on.cx, cz = on.cz, w = on.w, d = on.d, a = b.a, h = b.h, seed = b.seed, st = b.st, n = n, free = b.free, noProj = true, upper = true, wall = b.wall, trim = b.trim, frame = b.frame, door = b.door, front = b.front, ct = b.ct, cw = b.cw, cwt = b.cwt };
            u.f = on.f; Frames(u, s); foreach (var f in u.f) { f.main = f.shop = false; f.set = 0; }
            u.fy = new float[n + 1]; System.Array.Copy(fy, from, u.fy, 0, n + 1); u.yb = u.fy[0];
            if (b.cw == 0 && b.st == CONT && Geo.TH(b.cx, b.cz, 1114) < .55f) u.wall = Mt(Ct.Hex(b.seed < .5f ? 0x5c6266 : 0x8a8f90), FacGeo.METAL);   // üst katlarda çinko/bakır levha kaplama yaygın
            return u;
        }

        /// <summary>Soho: Londra sıra evinin dar arka kanadı (closet wing). Ana gövde arkadan 2–2,8 m kısalır; boşalan şeridin %55–65'i, ortak duvara yaslı, bir-iki kat alçak kanat olur. Sokak cephesi değişmez.</summary>
        static void RearWing(Bld b)
        {
            int r = b.front ^ 1, e0 = b.front < 2 ? 2 : 0; float dep = 2 + .8f * Geo.TH(b.cx, b.cz, 1111), dim = r < 2 ? b.d : b.w, wid = r < 2 ? b.w : b.d; int wall = b.f[e0].kind == 0 ? e0 : b.f[e0 + 1].kind == 0 ? e0 + 1 : -1;
            if (wall < 0 || b.f[r].kind != 2 || dim - dep < UPMIN || wid < 5) { b.step = 0; return; }
            var w = new Bld { cx = b.cx, cz = b.cz, w = b.w, d = b.d, a = b.a, h = b.h, seed = b.seed, st = b.st, noProj = true, upper = true, wall = b.wall, trim = b.trim, frame = b.frame, door = b.door, front = r, yb = b.yb, f = b.f, hide = b.front, ct = b.ct, cw = b.cw, cwt = b.cwt };
            var s = new float[4]; s[b.front] = dim - dep; s[wall ^ 1] = wid * (.35f + .1f * b.seed); Frames(w, s); foreach (var f in w.f) { f.main = f.shop = false; f.set = 0; } w.f[wall ^ 1].kind = 2;
            w.n = b.n - (b.n > 4 && Geo.TH(b.cx, b.cz, 1112) < .5f ? 2 : 1); w.fy = new float[w.n + 1]; System.Array.Copy(b.fy, w.fy, w.n + 1);
            var m = new float[4]; m[r] = dep; var keep = new float[4]; for (int e = 0; e < 4; e++) keep[e] = b.f[e].set; Frames(b, m); for (int e = 0; e < 4; e++) b.f[e].set = keep[e]; massP.Add(w);
        }

        /// <summary>Nehre en çok yaklaşan, komşuya yaslanmayan yüz.</summary>
        static int RiverFace(Bld b)
        {
            float best = RiverD(b.cx, b.cz) - 1; int q = -1; for (int e = 0; e < 4; e++) { if (b.f[e].kind == 0) continue; var p = b.f[e].F.P(b.f[e].len / 2, -4); float d = RiverD(p.x, p.y); if (d < best) { best = d; q = e; } }
            return q;
        }

        /// <summary>Hacimlerin çarpışma kutuları: b.col arsa boyunca en alt hacme iner, üst hacimler kendi kutusunu alır. Arka kanatta b.col arsanın tamamı kalır (avluya girilmez).</summary>
        static void PartCols(Ctx x, Bld b)
        {
            if (b.col == null) return; if (b.step < 0) { b.col.h = b.Top; return; } b.col.h = b.Top;
            foreach (var p in massP) x.cols.Add(Col.OBB(p.cx, p.cz, p.w / 2, p.d / 2, p.a, p.Top));
        }

        /// <summary>Bölünmüş binanın üst hacimleri, terasları ve çatıları.</summary>
        static void Parts(Ctx x, Bld b)
        {
            bool wing = b.step < 0; if (wing) RoofOf(x, b); else Deck(x, b);
            foreach (var p in massP)
            {
                for (int q = 0; q < 4; q++)
                {
                    if (q == p.hide) continue; var f = p.f[q]; int qq = q; var pp = p;
                    if (CourtSkin(x, p, f, q, false)) { } else if (!wing && f.kind == 1 && f.len > 2.2f) x.det.Add(t => Facade(t, pp, pp.f[qq], qq)); else Rear(facS, p, f, q); if (wing) WallScatter(x, p, f, q);
                }
                if (wing) { FlatRoof(x, p.cx, p.cz, p.w, p.d, p.a, p.Top, p.wall, Mul(p.wall, .5f), parapet: false, equip: false); for (int q = 0; q < 4; q++) if (q != p.hide) Par(p, q, 0, p.f[q].len, .42f, true); }
                else if (p.cut != null) Deck(x, p); else Roof(x, p);
                Solid(x, p, p.Top);
            }
        }
        /// <summary>Parapet parçası: iç yüz ve denizlik; outer: dış yüz de (sokakta dış yüzü Orders çizer).</summary>
        static void Par(Bld b, int q, float u0, float u1, float h, bool outer)
        {
            if (u1 - u0 < .1f) return; var F = b.f[q].F; float top = b.Top; var c = Mx(b.wall, .92f); if (outer) FW(facS, F, u0, u1, 0, top, top + h, c, b.seed);
            var o = F.P(0, .26f); FW(facS, new Fr(o.x, o.y, F.ux, F.uz, -F.vx, -F.vz), u0, u1, 0, top, top + h, c, b.seed); FB(facS, F, u0, u1, -.03f, .29f, top + h - .01f, top + h + .05f, Mt(Ct.Hex(0xa9a498), FacGeo.CONC), b.seed, 15);
        }
        /// <summary>Teras: çakıl zemin, açık kenarlarda parapet, alçak parapette korkuluk, tek tük saksı. Üst hacmin yaslandığı yüzde parapet yalnız iki uçtaki şeritte.</summary>
        static void Deck(Ctx x, Bld b)
        {
            float top = b.Top, ph = b.st == OFFI ? .6f : .9f; var s = b.cut; FlatRoof(x, b.cx, b.cz, b.w - .5f, b.d - .5f, b.a, top, b.wall, Mul(b.wall, .5f), parapet: false, equip: false);
            for (int q = 0; q < 4; q++)
            {
                var f = b.f[q]; var F = f.F; float L = f.len; bool outer = f.kind != 1 || L <= 2.2f; if (s[q] <= 0) { int e = q < 2 ? 2 : 0; Par(b, q, 0, s[e], ph, outer); Par(b, q, L - s[e + 1], L, ph, outer); continue; }
                Par(b, q, 0, L, ph, outer); if (f.kind == 1 && ph < .8f) x.det.Add(t => Rail(t.r, F, .1f, L - .1f, .13f, top + ph + .05f, .5f, fIron, 0));
                if (Geo.TH(b.cx + q, b.cz, 1115) < .45f) for (float u = 1.2f + 2 * Geo.TH(b.cx, b.cz + q, 1116); u < L - 2.7f; u += 4.2f)
                    { FB(facS, F, u, u + 1.5f, .4f, .85f, top, top + .5f, Mt(Ct.Hex(0x6b6660), FacGeo.CONC), b.seed, 15); var p = F.P(u + .75f, .62f); x.S.OBox(p.x, p.y, 1.36f, .34f, b.a + (q < 2 ? 0 : Mathf.PI / 2), top + .5f, top + .95f, Ct.Hex(0x4a6b3c)); }
            }
        }
        /// <summary>City kulesi: 2–4 kademe, her biri kısa kenarın %8–12'si kadar içeri.</summary>
        static void TierTower(Ctx x, Bld b, float y, float h)
        {
            int K = 2 + (int)(Geo.TH(b.cx, b.cz, 1118) * 2.99f); float m = Mathf.Min(b.w, b.d) * (.08f + .04f * Geo.TH(b.cx, b.cz, 1119)), y0 = y, f0 = .5f + .12f * Geo.TH(b.cx, b.cz, 1120);
            for (int k = 0; k < K; k++) { float y1 = k == K - 1 ? h : y + (h - y) * (f0 + (1 - f0) * k / (K - 1) * .85f), o = m * k; TBox(x, b, -b.w / 2 + o, b.w / 2 - o, -b.d / 2 + o, b.d / 2 - o, y0, y1, k == K - 1); y0 = y1; }
        }
    }
}
