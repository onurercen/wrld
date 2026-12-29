using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity sürümüne özel: Güney Londra banliyöleri (Croydon, Thornton Heath, Norbury, Streatham, Norwood, Selhurst...)
    /// sıradan bloklarında dağınık binalar ve sıra evler yerine 1930'lar tarzı iki katlı ikiz evler (semi-detached):
    /// alt kat tuğla, üst kat sıva, iki katlı cumba, ortak kırma çatı ve bacası, ön bahçe duvarı/çit, yan yol, arka bahçe çitleri.
    /// Ayrıca Selhurst Park'ın yanındaki Sainsbury's (BuildExtra → SainsburysExtra).
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>İkiz evlerin kurulduğu banliyö bölgeleri: Brixton/Dulwich'in güneyi (j ≥ 27, Croydon merkezi dahil; simge yapı
        /// blokları — No. 1 Croydon vb. — olduğu gibi kalır) ve Fulham: Craven Cottage (-21,13) ile Stamford Bridge (-16,10)
        /// çevresi (i -24..-13, j 7..16; Thames kıyısı blokları kıyı cephesini korur); Putney, Roehampton ve Wimbledon'ın kuzeyi
        /// (i -28..-15, j 17..26; Wimbledon'ın güneyi zaten j ≥ 27); Clapham (i -14..-9, j 20..26; Clapham Common parkı ve
        /// Holy Trinity aynı kalır); Brixton ve Streatham'ın kuzeyi (i -8..-2, j 22..26; Brixton simge blokları aynı kalır,
        /// Streatham'ın güneyi zaten j ≥ 27).</summary>
        public static bool Suburb(int i, int j) => j >= 27 || (i >= -24 && i <= -13 && j >= 7 && j <= 16) || (i <= -15 && j >= 17 && j <= 26)
            || (i >= -14 && i <= -9 && j >= 20 && j <= 26) || (i >= -8 && i <= -2 && j >= 22 && j <= 26);

        /// <summary>Yerel çerçeve: u sokak boyunca, v sokaktan içeri (metre). P(u,v) = O + t·u + n·v; t ve n birim, birbirine dik.
        /// Blok kenarları için Edge(dir) (0: ön yüz kuzeyde/-z, 1: güneyde/+z, 2: batıda/-x, 3: doğuda/+x); açılı caddeler için t,n caddeden.</summary>
        struct Frame
        {
            public Vector2 O, t, n;
            public static Frame Edge(float ax, float az, float A, int dir) => dir switch
            {
                0 => new Frame { O = new Vector2(ax, az), t = new Vector2(1, 0), n = new Vector2(0, 1) },
                1 => new Frame { O = new Vector2(ax + A, az + A), t = new Vector2(-1, 0), n = new Vector2(0, -1) },
                2 => new Frame { O = new Vector2(ax, az + A), t = new Vector2(0, -1), n = new Vector2(1, 0) },
                _ => new Frame { O = new Vector2(ax + A, az), t = new Vector2(0, 1), n = new Vector2(-1, 0) },
            };
            public Vector2 P(float u, float v) => O + t * u + n * v;
            float Ang => Mathf.Atan2(-t.y, t.x);
            /// <summary>Ön yüze (sokağa, -n yönüne) bakan tabelanın y dönüşü (Sign.Make).</summary>
            public float FrontRy => Mathf.Atan2(-n.x, -n.y);
            public void Box(Geo g, float u0, float v0, float u1, float v1, float y0, float y1, Color c, Geo top = null, Color? tc = null)
            {
                var m = P((u0 + u1) / 2, (v0 + v1) / 2);
                g.OBox(m.x, m.y, Mathf.Abs(u1 - u0), Mathf.Abs(v1 - v0), Ang, y0, y1, c, top, tc);
            }
            public void Hedge(Geo g, float u0, float v0, float u1, float v1, float y0, float h, Color c) { var m = P((u0 + u1) / 2, (v0 + v1) / 2); g.Hedge(m.x, m.y, Mathf.Abs(u1 - u0), Mathf.Abs(v1 - v0), Ang, y0, h, c); }
            public void Hip(Geo g, float u0, float v0, float u1, float v1, float y1, float y2, Color c)
            {
                var m = P((u0 + u1) / 2, (v0 + v1) / 2);
                g.OHip(m.x, m.y, Mathf.Abs(u1 - u0), Mathf.Abs(v1 - v0), Ang, y1, y2, c);
            }
            public Col Col(float u0, float v0, float u1, float v1, float h)
            {
                var m = P((u0 + u1) / 2, (v0 + v1) / 2);
                return AsfaltSehir.Col.OBB(m.x, m.y, Mathf.Abs(u1 - u0) / 2, Mathf.Abs(v1 - v0) / 2, Ang, h);
            }
        }

        static readonly string[] SEMI_BRICK = { "#8b4a37", "#a0563f", "#7a3f30", "#9a5a45", "#b06a4e", "#86503c" };
        static readonly string[] SEMI_RENDER = { "#efe9dc", "#f4f1ea", "#e6dcc6", "#d9d2c2", "#eae2cf", "#f1ece1", "#cfc8b8" };
        static readonly string[] SEMI_ROOF = { "#7a3b2c", "#8a4b38", "#5b5f66", "#6e4a3a", "#4f5359", "#94533c" };
        static readonly string[] SEMI_DOOR = { "#1f3a5f", "#7b1e24", "#24513a", "#1d1d1f", "#f2f2f2", "#5a3a26", "#2f5f6b" };
        static readonly Color cFence = Ct.Hex(0x7a5a3a), cDrive = Ct.Hex(0x9d978d), cGlassW = Ct.Hex(0xf4f4f0), cLawn = Ct.Hex(0x5f9e48);

        /// <summary>Banliyö bloğu: iki sıra sırt sırta ikiz ev (bloğun iki karşı yüzü sokağa bakar), arada arka bahçeler.</summary>
        static void SemiBlock(Ctx x, float d)
        {
            float ax = x.ax, az = x.az, A = x.A;
            x.S.Box(ax, .245f, az, ax + A, .295f, az + A, cLawn);
            // sıraların yönü bloğa göre değişir: hem doğu-batı hem kuzey-güney sokaklarda ev cepheleri olsun
            bool alongX = Hash(x.i * 7 + 3, x.j * 11 + 5) < .62;
            var tr = new List<Vector4>();
            for (int s = 0; s < 2; s++)
            {
                SemiRow(x, Frame.Edge(ax, az, A, alongX ? s : 2 + s), A, s == 0, tr);
            }
            Trees(x, tr);
        }

        const float HW = 5.6f, PW = HW * 2, FG = 5.2f, HD = 8.4f, H1 = 3.65f, H2 = 6.85f, VB = FG + HD;   // VB: evin arka yüzü

        /// <summary>Sokağa bakan bir sıra: 3 ikiz ev (6 konut). backFence: arka bahçelerin ortadaki ortak çiti bu sırayla kurulsun.</summary>
        static void SemiRow(Ctx x, Frame F, float A, bool backFence, List<Vector4> tr)
        {
            float half = A / 2; const int N = 3;
            float gap = (A - N * PW) / (N + 1), vb = VB;
            var S = x.S;
            var cFence = StreetZone.Block(x.i, x.j) ? cStock : ChunkManager.cFence;
            if (backFence) F.Box(S, 0, half - .05f, A, half + .05f, .3f, 1.7f, cFence);
            if (backFence) x.cols.Add(F.Col(0, half - .05f, A, half + .05f, 1.7f));
            // ikiz ev aralarındaki yan yollar (araba yolu) ve sokak tarafındaki ön bahçe sınırı
            for (int g = 0; g <= N; g++)
            {
                float u0 = g * (PW + gap), u1 = u0 + gap;
                if (!StreetZone.Block(x.i, x.j)) F.Box(S, u0 + .15f, 0, u1 - .15f, vb + .5f, .295f, .32f, cDrive);
                // yan yolun sonunda bahçe kapısı ve çit: arka bahçeleri ayırır (blok uçlarında da)
                if (g > 0 && g < N) { F.Box(S, u0 + gap / 2 - .04f, vb, u0 + gap / 2 + .04f, half, .3f, 1.7f, cFence); x.cols.Add(F.Col(u0 + gap / 2 - .04f, vb, u0 + gap / 2 + .04f, half, 1.7f)); }
                F.Box(S, u0 + .2f, vb + .2f, u1 - .2f, vb + .28f, .3f, 1.8f, Mul(cFence, .85f));
            }
            for (int p = 0; p < N; p++) SemiPair(x, F, gap + p * (PW + gap), half, 0, tr);
        }

        /// <summary>Bir ikiz ev (iki konut) u0..u0+PW arasında; arka bahçe v = back'e kadar. ge > 0: iki yanda ge genişliğinde
        /// araba yolu ve arsa çitleri de kurulur (cadde bloklarında tek tek yerleştirilen evler).</summary>
        static readonly int[] UPVC = { 0xeceae4, 0xeceae4, 0xe6e4dc, 0xd9d6cc, 0x3a3f42, 0x4b3a2c };
        static Color SemiMat(Color c) => Mt(c, c.r - c.b > .2f ? FacGeo.BRICK : FacGeo.RENDER);
        /// <summary>İkiz evin bir konutu: ön (kapı üstü penceresi), arka (mutfak kapısı, iki pencere) ve dış yan duvar.</summary>
        static void SemiWalls(Ctx x, Frame Q, float a, float b, float fg, float vb, bool left, Color low, Color up)
        {
            var F = new Fr(Q.O.x, Q.O.y, Q.t.x, Q.t.y, Q.n.x, Q.n.y); var fr = Ct.Hex(UPVC[(int)(Geo.TH(F.P(a, fg).x, F.P(a, fg).y, 856) * 6)]); float L = b - a, r = Geo.TH(F.P(b, fg).x, F.P(b, fg).y, 857); low = SemiMat(low); up = SemiMat(up);
            var A = F.At(a, fg); float du = left ? 1.07f : L - 1.07f; HWall(x, A, L, .25f, H1, low, fr, .12f); HWall(x, A, L, H1, H2, up, fr, .12f, OpW(du - .5f, du + .5f, H1 + .95f, H2 - .55f, r < .5f ? 3 : 5));
            var K = new Fr(F.P(a, vb).x, F.P(a, vb).y, F.ux, F.uz, -F.vx, -F.vz); HWall(x, K, L, .25f, H1, low, fr, .1f, OpW(.7f, 1.6f, .3f, 2.45f, 7), OpW(2.5f, 4.7f, .3f + (r < .4f ? 0 : .7f), 2.45f, r < .4f ? 6 : 3)); HWall(x, K, L, H1, H2, up, fr, .1f, OpW(.8f, 1.9f, H1 + .9f, H2 - .55f, 3), OpW(3.1f, 4.7f, H1 + .9f, H2 - .55f, 3));
            float u = left ? a : b; var S_ = new Fr(F.P(u, fg).x, F.P(u, fg).y, F.vx, F.vz, left ? F.ux : -F.ux, left ? F.uz : -F.uz); HWall(x, S_, vb - fg, .25f, H1, low, fr, .1f, OpW(5.6f, 6.5f, 1.3f, 2.4f, 5)); HWall(x, S_, vb - fg, H1, H2, up, fr, .1f, OpW(3.6f, 4.4f, H1 + .9f, H2 - .6f, 3));
        }
        /// <summary>İki katlı cumba: ön yüz üçlü pencere, yanlarda dar pencere.</summary>
        static void SemiBay(Ctx x, Frame Q, float u0, float u1, float fg, Color c)
        {
            var F = new Fr(Q.O.x, Q.O.y, Q.t.x, Q.t.y, Q.n.x, Q.n.y); var fr = Ct.Hex(UPVC[(int)(Geo.TH(F.P(u0, fg).x, F.P(u0, fg).y, 858) * 6)]); float w = u1 - u0, yt = H2 - .3f; c = SemiMat(c);
            foreach (var (y0, y1) in new[] { (.25f, H1), (H1, yt) })
            {
                HWall(x, F.At(u0, fg - .85f), w, y0, y1, c, fr, .09f, OpW(.14f, w / 3, y0 + .85f, y1 - .45f, 5), OpW(w / 3 + .06f, 2 * w / 3 - .06f, y0 + .85f, y1 - .45f, 3), OpW(2 * w / 3, w - .14f, y0 + .85f, y1 - .45f, 5));
                foreach (float s in new[] { 1f, -1f }) { var o = F.P(s > 0 ? u0 : u1, fg - .85f); HWall(x, new Fr(o.x, o.y, F.vx, F.vz, F.ux * s, F.uz * s), .85f, y0, y1, c, fr, .09f, OpW(.12f, .7f, y0 + .85f, y1 - .45f, 5)); }
            }
        }

        static void SemiPair(Ctx x, Frame F, float u0, float back, float ge, List<Vector4> tr)
        {
            if (StreetZone.Block(x.i, x.j)) { ZonePair(x, F, u0, back, tr); return; }   // Chelsea: aynı tabanda iki sıra ev (ChunkManager.Zone.cs)
            var S = x.S; var W = x.W; float vb = VB, half = back;
            float um = u0 + HW, u1 = u0 + PW;
            // ortak duvar boyunca arka bahçe çiti
            if (back > vb + 1) { F.Box(S, um - .04f, vb, um + .04f, back, .3f, 1.7f, cFence); x.cols.Add(F.Col(um - .04f, vb, um + .04f, back, 1.7f)); }
            if (ge > 0)
            {
                foreach (float g0 in new[] { u0 - ge, u1 })
                {
                    F.Box(S, g0 + .1f, 0, g0 + ge - .1f, vb + .5f, .295f, .32f, cDrive);
                    F.Box(S, g0 + .15f, vb + .2f, g0 + ge - .15f, vb + .28f, .3f, 1.8f, Mul(cFence, .85f));
                }
                if (back > vb + 1)
                    foreach (float fu in new[] { u0 - ge, u1 + ge })
                    { F.Box(S, fu - .04f, vb, fu + .04f, back, .3f, 1.7f, cFence); x.cols.Add(F.Col(fu - .04f, vb, fu + .04f, back, 1.7f)); }
                if (back > vb + 1) { F.Box(S, u0 - ge, back - .08f, u1 + ge, back, .3f, 1.7f, cFence); x.cols.Add(F.Col(u0 - ge, back - .08f, u1 + ge, back, 1.7f)); }
            }
            {

                var brick = C(x.r.Pick(SEMI_BRICK)); var render = C(x.r.Pick(SEMI_RENDER)); var roof = C(x.r.Pick(SEMI_ROOF));
                int style = x.R() < .22f ? 1 : x.R() < .2f ? 2 : 0;   // 0 tuğla+sıva, 1 tamamen tuğla, 2 tamamen sıva (çakıl sıva)
                bool hedge = x.R() < .4f;
                for (int h = 0; h < 2; h++)
                {
                    // her konutun sahibi biraz farklı: sağ evin üst katı bazen başka renge boyanmış, kapı renkleri ayrı
                    float a = h == 0 ? u0 : um, b = h == 0 ? um : u1, outer = h == 0 ? a : b, sg = h == 0 ? 1 : -1;   // sg: dıştan ortak duvara doğru
                    var up = style == 1 ? brick : (h == 1 && x.R() < .3f ? C(x.r.Pick(SEMI_RENDER)) : render);
                    var low = style == 2 ? up : brick;
                    SemiWalls(x, F, a, b, FG, vb, h == 0, low, up);
                    // alt-üst kat arası ince bant
                    F.Box(S, a, FG - .06f, b, FG, H1 - .08f, H1 + .08f, cGlassW);
                    // iki katlı cumba (ortak duvara yakın), üstünde küçük kırma çatı
                    float c0 = um - sg * .45f, c1 = c0 - sg * 2.7f, bu0 = Mathf.Min(c0, c1), bu1 = Mathf.Max(c0, c1);
                    SemiBay(x, F, bu0, bu1, FG, up);
                    F.Box(S, bu0 - .05f, FG - .9f, bu1 + .05f, FG, .25f, .75f, low);   // cumba altı tuğla
                    F.Box(S, bu0 - .05f, FG - .9f, bu1 + .05f, FG, H1 - .1f, H1 + .1f, cGlassW);
                    F.Hip(S, bu0 - .2f, FG - 1.1f, bu1 + .2f, FG + .2f, H2 - .3f, H2 + .45f, roof);
                    x.cols.Add(F.Col(bu0, FG - .85f, bu1, FG, H2));
                    // kapı (dış tarafta, yan yola yakın), saçaklı giriş, kapıya giden yol
                    float d0 = outer + sg * .55f, d1 = d0 + sg * 1.05f, du0 = Mathf.Min(d0, d1), du1 = Mathf.Max(d0, d1);
                    F.Box(S, du0, FG - .08f, du1, FG, .3f, 2.45f, C(x.r.Pick(SEMI_DOOR)));
                    F.Box(S, du0 - .1f, FG - .1f, du1 + .1f, FG - .06f, 2.45f, 2.7f, cGlassW);
                    F.Box(S, du0 - .35f, FG - 1f, du1 + .35f, FG, 2.75f, 2.92f, roof);
                    F.Box(S, du0 - .1f, 0, du1 + .1f, FG - .85f, .295f, .33f, cPave);
                    // ön bahçe sınırı: alçak tuğla duvar ya da çit; kapı yolunda ve yan yolda boşluk
                    float e0 = Mathf.Min(a, b), e1 = Mathf.Max(a, b);
                    void Front(float f0, float f1)
                    {
                        if (f1 - f0 < .3f) return;
                        if (hedge) F.Hedge(x.T, f0, .15f, f1, .85f, .25f, .9f, cHedge); else { F.Box(S, f0, .25f, f1, .55f, .25f, .75f, brick); F.Box(S, f0 - .03f, .22f, f1 + .03f, .58f, .75f, .82f, cStone); }
                        x.cols.Add(F.Col(f0, .15f, f1, .85f, hedge ? 1.15f : .82f));
                    }
                    Front(e0, du0 - .1f); Front(du1 + .1f, e1);
                    // arka bahçe: bazen kulübe ya da ağaç
                    float gm = (a + b) / 2;
                    if (back - vb > 6 && x.R() < .35f)
                    {
                        float s0 = gm - 1.1f, s1 = gm + 1.1f, v0 = half - 2.6f, v1 = half - .5f;
                        F.Box(S, s0, v0, s1, v1, .25f, 2.1f, Mul(cFence, 1.1f));
                        F.Hip(S, s0 - .15f, v0 - .15f, s1 + .15f, v1 + .15f, 2.1f, 2.5f, Ct.Hex(0x4a4d52));
                        x.cols.Add(F.Col(s0, v0, s1, v1, 2.5f));
                    }
                    else if (back - vb > 4 && x.R() < .55f)
                    {
                        var q = F.P(gm + (x.R() - .5f) * 2, vb + 2 + x.R() * Mathf.Max(0, half - vb - 4));
                        tr.Add(new Vector4(q.x, .25f, q.y, .6f + x.R() * .35f));
                    }
                }
                // ortak kırma çatı ve ortak duvar üstündeki baca
                { var Q = new Fr(F.O.x, F.O.y, F.t.x, F.t.y, F.n.x, F.n.y); FB(facS, Q, u0 - .35f, u1 + .35f, FG - .35f, vb + .35f, H2 - .12f, H2, Mt(cGlassW, FacGeo.RENDER), 0, 31 - 8); var K = new Fr(Q.P(u0, vb).x, Q.P(u0, vb).y, Q.ux, Q.uz, -Q.vx, -Q.vz); FW(facS, K, -.35f, PW + .35f, -.35f, H2 - .12f, H2, Mt(cGlassW, FacGeo.RENDER), 0); }   // saçak altı, alın tahtası
                F.Hip(S, u0 - .35f, FG - .35f, u1 + .35f, vb + .35f, H2, H2 + (HD + .7f) * .42f, roof);
                float vm = FG + HD / 2;
                F.Box(S, um - .45f, vm - .35f, um + .45f, vm + .35f, H2 + 2, H2 + (HD + .7f) * .42f + 1.1f, brick);
                F.Box(S, um - .5f, vm - .4f, um + .5f, vm + .4f, H2 + (HD + .7f) * .42f + 1.1f, H2 + (HD + .7f) * .42f + 1.25f, cStone);
                foreach (float o in new[] { -.22f, .22f }) F.Box(S, um + o - .09f, vm - .09f, um + o + .09f, vm + .09f, H2 + (HD + .7f) * .42f + 1.25f, H2 + (HD + .7f) * .42f + 1.6f, Ct.Hex(0xa0563f));
                x.cols.Add(F.Col(u0, FG, u1, vb, H2 + 2));
            }
        }


        /// <summary>Banliyödeki cadde bloğu (AveBlock'tan): önce açılı caddeye, sonra ızgara sokaklarına bakan ikiz evler; her biri
        /// ön bahçe + ev + küçük arka bahçe (arsa) olarak yer bulursa kurulur. ok: nokta blokta ve caddeden uzak mı.</summary>
        static void SemiAve(Ctx x, List<Net.Seg> segs, Dictionary<Net.Seg, float> segMap, System.Func<float, float, bool> ok, List<Col> placed, List<Vector4> tr)
        {
            float ax = x.ax, az = x.az, A = x.A;
            const float GE = 1.5f, PL = PW + 2 * GE;
            x.S.SlabPred(ax, az, ax + A, az + A, .245f, .295f, cLawn, ok);
            bool Fits(Frame F, float u, float depth, out Col o)
            {
                o = null;
                for (int a = 0; a <= 3; a++) for (int b = 0; b <= 2; b++)
                    {
                        var q = F.P(u + a * PL / 3, .2f + b * (depth - .2f) / 2);
                        if (!ok(q.x, q.y)) return false;
                    }
                o = F.Col(u, 0, u + PL, depth, H2 + 2);
                foreach (var q in placed) if (Col.ObbHit(o, q, .1f)) return false;
                return true;
            }
            // önce arka bahçeli arsa, sığmazsa (üçgen köşeler) bahçesiz
            bool Try(Frame F, float u)
            {
                foreach (float depth in new[] { VB + 6.5f, VB + .8f })
                    if (Fits(F, u, depth, out var o)) { placed.Add(o); SemiPair(x, F, u + GE, depth, GE, tr); return true; }
                return false;
            }
            if (segs != null) foreach (var g in segs)
            {
                if (segMap[g] > RW + SW + 6) continue;
                float tmin = float.MaxValue, tmax = float.MinValue;
                foreach (var (px, pz) in new[] { (ax, az), (ax + A, az), (ax + A, az + A), (ax, az + A) })
                { float tt = (px - g.ax) * g.dx + (pz - g.az) * g.dz; tmin = Mathf.Min(tmin, tt); tmax = Mathf.Max(tmax, tt); }
                float t0 = Mathf.Max(0, tmin - 2), t1 = Mathf.Min(g.len, tmax + 2);
                foreach (float sd in new[] { -1f, 1f })
                {
                    var n = new Vector2(g.nx * sd, g.nz * sd);
                    var F = new Frame { O = new Vector2(g.ax, g.az) + n * (RW + SW + .6f), t = new Vector2(g.dx, g.dz), n = n };
                    for (float t = t0; t < t1;) t += Try(F, t) ? PL + .2f : 1.5f;
                }
            }
            for (int dir = 0; dir < 4; dir++)
            {
                var F = Frame.Edge(ax, az, A, dir);
                for (float u = 0; u + PL <= A + .01f;) u += Try(F, u) ? PL : 1.5f;
            }
        }

        // ---------- Sainsbury's · Selhurst (Selhurst Park'ın kuzeyi, Whitehorse Lane tribününün arkası) ----------
        /// <summary>Market bloğunun ön yüzü (otopark tarafı) Selhurst Park'a ters yönde: stad (0,32) bloğuna göre seçilir.</summary>
        static int SainsburysDir(int i, int j)
        {
            int di = 0 - i, dj = 32 - j;   // stada doğru
            if (dj > 0) return 0;          // stad güneyde → otopark kuzeyde
            if (dj < 0) return 1;
            return di > 0 ? 2 : 3;
        }

        static bool SainsburysExtra(Ctx x, string key)
        {
            if (key != "xsainsburys") return false;
            var F = Frame.Edge(x.ax, x.az, x.A, SainsburysDir(x.i, x.j));
            float A = x.A, um = A / 2; var S = x.S;
            Color orange = Ct.Hex(0xf06c00), clad = Ct.Hex(0xd9dcdf), clad2 = Ct.Hex(0xb9bec4), asph = Ct.Hex(0x45484d), glass = Ct.Hex(0x2f4a5c), line = Ct.Hex(0xeeeeee), dk = Ct.Hex(0x2b2f36);
            const float V0 = 19.5f, H = 8.2f;   // mağaza ön yüzü ve yüksekliği
            // otopark: asfalt, iki sıra park yeri, ortada yol; girişte yaya geçidi
            F.Box(S, 0, 0, A, V0 - 1.6f, .295f, .315f, asph);
            F.Box(S, 0, V0 - 1.6f, A, V0, .295f, .34f, cPave);
            for (int r = 0; r < 2; r++)
            {
                float v0 = r == 0 ? 1 : 11.2f, v1 = v0 + 5;
                for (float u = 3; u <= A - 3 + .01f; u += 2.6f)
                    if (Mathf.Abs(u - um) > 3.5f) F.Box(S, u - .06f, v0, u + .06f, v1, .315f, .325f, line);
                F.Box(S, 3, r == 0 ? v1 - .06f : v0, A - 3, r == 0 ? v1 : v0 + .06f, .315f, .325f, line);
            }
            for (int k = 0; k < 6; k++) F.Box(S, um - 3 + k * 1.1f, V0 - 5.4f, um - 2.5f + k * 1.1f, V0 - 1.7f, .315f, .325f, line);
            // mağaza: gri kaplama, ön yüzün ortası cam, üstte turuncu bant ve tabela, girişte saçak
            F.Box(S, 1.5f, V0, A - 1.5f, A - .5f, .25f, H, clad);
            for (float u = 3; u < A - 2; u += 2.4f) F.Box(S, u, A - .55f, u + .12f, A - .45f, .25f, H, clad2);   // arka cephe şeritleri
            F.Box(S, 1.4f, V0 - .1f, A - 1.4f, A - .4f, H, H + .5f, clad2);   // parapet
            F.Box(S, 1.4f, V0 - .15f, A - 1.4f, V0, H - 1.6f, H + .5f, orange);
            F.Box(S, um - 11, V0 - .08f, um + 11, V0, .25f, 4.6f, glass);
            for (float u = um - 11; u <= um + 11.01f; u += 2.2f) F.Box(S, u - .07f, V0 - .12f, u + .07f, V0, .25f, 4.6f, clad);
            F.Box(S, um - 2, V0 - .14f, um + 2, V0 - .08f, .3f, 3, Ct.Hex(0x1c2b36));   // otomatik kapı
            F.Box(S, um - 8, V0 - 3.2f, um + 8, V0, 4.6f, 5, clad2);   // saçak
            F.Box(S, um - 8, V0 - 3.25f, um + 8, V0 - 3.05f, 4.4f, 5, orange);
            foreach (float u in new[] { um - 7.6f, um + 7.6f }) F.Box(S, u - .12f, V0 - 3.1f, u + .12f, V0 - 2.86f, .3f, 4.6f, dk);
            Vector2 sp = F.P(um, V0 - .2f);
            Sign.Make(x.go, "Sainsbury's", orange, Color.white, sp.x, H - .8f, sp.y, F.FrontRy, 15, 1.5f, 0);
            // yan cephede de tabela (stad tarafından gelenler için değil, sokak boyunca)
            // alışveriş arabası sundurması
            F.Box(S, um + 11.5f, V0 - 5.5f, um + 15.5f, V0 - 3.5f, 2.3f, 2.45f, orange);
            foreach (float u in new[] { um + 11.6f, um + 15.4f }) foreach (float v in new[] { V0 - 5.4f, V0 - 3.6f }) F.Box(S, u - .05f, v - .05f, u + .05f, v + .05f, .3f, 2.3f, dk);
            for (int k = 0; k < 4; k++) F.Box(S, um + 12 + k * .8f, V0 - 5.2f, um + 12.5f + k * .8f, V0 - 3.8f, .3f, 1.1f, Ct.Hex(0x8c939a));
            // otopark girişinde direk tabela
            {
                F.Box(S, 1.2f, .6f, 1.5f, .9f, .3f, 5.2f, dk);
                Vector2 tp = F.P(1.35f, .45f);
                F.Box(S, .1f, .55f, 2.6f, .95f, 4, 6.4f, orange);
                Sign.Make(x.go, "Sainsbury's", orange, Color.white, tp.x, 5.2f, tp.y, F.FrontRy, 2.4f, .9f, 0);
            }
            x.cols.Add(F.Col(1.5f, V0, A - 1.5f, A - .5f, H + .5f));
            // otopark lambaları
            var lp = new List<Vector3>();
            foreach (float u in new[] { A * .2f, A * .5f, A * .8f }) { var q = F.P(u, 8.6f); lp.Add(new Vector3(q.x, .3f, q.y)); }
            Lamps(x, lp);
            return true;
        }
    }
}
