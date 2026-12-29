using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Izgara yollarının şerit işaretleri (Unity'ye özel). JS'te tüm şehre aynı yol dokusu döşeniyordu: her kavşağın dört kolunda
    /// yaya geçidi, her parçada sarı orta çizgi ve beyaz kenar çizgisi vardı. Kapalı sokakların yerini alan çapraz caddelerde bu
    /// işaretler caddenin asfaltında görünüyor, düz geçen yolda kesişme yokken yaya geçidi çiziliyordu. Burada işaretler yol
    /// ağına bakarak geometri olarak çizilir:
    ///  • kesik beyaz orta çizgi ve bordür dibinde çift sarı çizgi (park yasağı) yalnız araçlara açık parçalarda; kesişme olmayan düz
    ///    geçişte kesintisiz; park cebi olan yanda (BayOn) sarı çizgi yerine kesik beyaz cep çizgisi,
    ///  • yaya geçidi yalnız gerçek kavşak kollarında (3+ kol ya da caddenin girdiği düğüm): ışıklı kavşakta (Signalled) noktalı geçit +
    ///    dur çizgisi, ötekilerde zebra + yol ver çizgisi + zikzaklar; orta çizgi geçitten önce biter,
    ///  • T/L kavşakta kapalı kolun önünde kenar çizgisi kavşak boyunca sürer,
    ///  • çapraz cadde (ızgaraya paralel olmayan) ya da göbek asfaltına, suya düşen parçalar atlanır.
    /// Ölçüler eski dokudan: kenar çizgisi eksenden 6,4–6,65 m, geçit eksenden RW+0,8 … RW+3,8 m, şerit 0,7 m / 1,4 m aralık.
    /// Blok (i,j) kendi H(i,j), V(i,j) parçalarını ve (i,j) düğümünü çizer.
    /// </summary>
    public partial class ChunkManager
    {
        const float MY = .012f, EDGE0 = 6.4f, EDGE1 = 6.65f, CW0 = RW + .8f, CW1 = RW + 3.8f;
        static readonly Color cYel = Ct.Hex(0xf1c232), cWht = Ct.Hex(0xd9d9d9);
        const float ZZ = 8;   // zebra öncesi zikzak boyu

        enum NodeKind { None, Dead, Straight, Corner, Junction }

        static NodeKind KindOf(int I, int J, out bool e, out bool w, out bool s, out bool n)
        {
            e = !Net.HClosed(I, J); w = !Net.HClosed(I - 1, J); s = !Net.VClosed(I, J); n = !Net.VClosed(I, J - 1);
            if (StreetZone.On) { e |= StreetZone.Arm(I, J, 1, 0); w |= StreetZone.Arm(I, J, -1, 0); s |= StreetZone.Arm(I, J, 0, 1); n |= StreetZone.Arm(I, J, 0, -1); }   // organik sokak kapısı
            if (Net.RbAt(I, J) != null || Net.PEDN.Contains((I, J))) return NodeKind.None;   // göbek / yaya meydanı kendi işaretini çizer
            int arms = (e ? 1 : 0) + (w ? 1 : 0) + (s ? 1 : 0) + (n ? 1 : 0);
            if (Net.AVN.ContainsKey((I, J)) && arms > 0) return NodeKind.Junction;
            if (arms >= 3) return NodeKind.Junction;
            if (arms == 2) return (e && w) || (s && n) ? NodeKind.Straight : NodeKind.Corner;
            return arms == 1 ? NodeKind.Dead : NodeKind.None;
        }

        // blok başına bir kez hazırlanan aday listeleri (işaret parçası başına tam test pahalıydı: kurulum %35 uzuyordu)
        static readonly System.Collections.Generic.List<Net.Seg> mkAve = new System.Collections.Generic.List<Net.Seg>();
        static bool mkWater, mkRb;
        static void PrepMarks(int i, int j)
        {
            mkAve.Clear();
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                {
                    var m = Net.AveIn(i + a, j + b); if (m == null) continue;
                    foreach (var g in m.Keys)
                    {   // yalnız bu hücreye (12 m payla) 12 m'den yakın olabilecek parçalar: kıvrımlı caddede komşuluk 60+ parça tutuyor
                        const float P = 24; float X0 = i * B - P, X1 = (i + 1) * B + P, Z0 = j * B - P, Z1 = (j + 1) * B + P;
                        if (Mathf.Max(g.ax, g.bx) < X0 || Mathf.Min(g.ax, g.bx) > X1 || Mathf.Max(g.az, g.bz) < Z0 || Mathf.Min(g.az, g.bz) > Z1) continue;
                        if (!mkAve.Contains(g)) mkAve.Add(g);
                    }
                }
            float cx = (i + .5f) * B, cz = (j + .5f) * B;
            mkWater = RiverD(cx, cz) < HWR + B * 1.6f || DockD(cx, cz) < B * 1.6f;
            mkRb = false;
            for (int a = -1; a <= 2; a++) for (int b = -1; b <= 2; b++) if (Net.RbAt(i + a, j + b) != null) mkRb = true;
        }

        /// <summary>Nokta çapraz cadde asfaltında mı (ızgara eksenine paralel olmayan cadde parçası; alongX: işaretin yönü x mi).</summary>
        static bool OnCrossAve(float x, float z, bool alongX)
        {
            foreach (var g in mkAve)
                if (Mathf.Abs(alongX ? g.dx : g.dz) < .9f && Net.SegDist(x, z, g) < RW + .3f) return true;
            return false;
        }
        static bool MarkOk(float x, float z, bool alongX) =>
            (!StreetZone.On || !StreetZone.In(x, z) || StreetZone.Inner(x, z) < -1 || StreetZone.StreetD(x, z) > 0) && (!mkWater || !Wet(x, z)) && (!mkRb || !Net.OnRbRoad(x, z)) && (mkAve.Count == 0 || !OnCrossAve(x, z, alongX));

        /// <summary>Eksen hizalı işaret şeridi: (u0..u1) boyunca, (v0..v1) enine; along x ise u = x, v = z. 1 m'lik parçalar halinde,
        /// her parça ayrı denetlenir (cadde/göbek/su).</summary>
        static void Strip(Geo g, bool alongX, float u0, float u1, float v0, float v1, Color c, float piece = 1f, float y = MY)
        {
            if (u1 - u0 < .05f) return;
            // çevrede cadde/göbek/su yoksa bölmeye gerek yok: tek dörtgen
            bool clear = !mkWater && !mkRb && mkAve.Count == 0 && !StreetZone.In(alongX ? (u0 + u1) / 2 : v0, alongX ? v0 : (u0 + u1) / 2);
            int k = clear ? 1 : Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / piece)); float st = (u1 - u0) / k, vm = (v0 + v1) / 2;
            for (int q = 0; q < k; q++)
            {
                float a = u0 + q * st, b = a + st, m = (a + b) / 2;
                if (!clear && !(alongX ? MarkOk(m, vm, true) : MarkOk(vm, m, false))) continue;
                if (alongX) g.Quad(new Vector3(a, y, v1), new Vector3(b, y, v1), new Vector3(b, y, v0), new Vector3(a, y, v0), Vector3.up, 0, 0, c);
                else g.Quad(new Vector3(v0, y, b), new Vector3(v1, y, b), new Vector3(v1, y, a), new Vector3(v0, y, a), Vector3.up, 0, 0, c);
            }
        }

        static void RoadMarks(Ctx x)
        {
            int i = x.i, j = x.j; var g = x.mk;
            PrepMarks(i, j);
            var nk = KindOf(i, j, out bool e, out bool w, out bool s, out bool n);
            // ---- parçalar: H(i,j) düğüm (i,j)→(i+1,j), V(i,j) düğüm (i,j)→(i,j+1) ----
            if (!Net.HClosed(i, j)) Segment(x, true, i * B, j * B, nk, KindOf(i + 1, j, out _, out _, out _, out _), i, j);
            if (!Net.VClosed(i, j)) Segment(x, false, j * B, i * B, nk, KindOf(i, j + 1, out _, out _, out _, out _), i, j);
            // ---- düğüm: T/L kavşakta kapalı kolların önünde kenar çizgisi ----
            if (nk == NodeKind.Junction || nk == NodeKind.Corner)
            {
                // kavşakta açık kolların kenar çizgisi kaldırım köşesinde (RW) başlar → kapalı kol çizgisi de ±RW; L'de iki çizgi köşede birleşir
                float cx = i * B, cz = j * B, L = nk == NodeKind.Junction ? RW : EDGE1;
                // (organik bölgenin kapattığı kolda bordürü ve çizgisini bölge çizer)
                if (!n && !StreetZone.ClosedV(i, j - 1)) Yellow(g, true, cx - L, cx + L, cz, -1);
                if (!s && !StreetZone.ClosedV(i, j)) Yellow(g, true, cx - L, cx + L, cz, 1);
                if (!w && !StreetZone.ClosedH(i - 1, j)) Yellow(g, false, cz - L, cz + L, cx, -1);
                if (!e && !StreetZone.ClosedH(i, j)) Yellow(g, false, cz - L, cz + L, cx, 1);
            }
        }

        /// <summary>Bordür dibinde çift sarı çizgi (sg yanı): 10 cm + 10 cm, arası 10 cm.</summary>
        static void Yellow(Geo g, bool alongX, float u0, float u1, float c, float sg)
        {
            foreach (float e in new[] { EDGE0 - .05f, EDGE1 - .1f }) { float a = c + sg * e, b = c + sg * (e + .1f); Strip(g, alongX, u0, u1, Mathf.Min(a, b), Mathf.Max(a, b), cYel); }
        }

        /// <summary>Bir yol parçası: s0 = parçanın başladığı düğümün ekseni üzerindeki konumu (along x ise x), c = yol ekseni.</summary>
        static void Segment(Ctx x, bool alongX, float s0, float c, NodeKind a, NodeKind b, int I, int J)
        {
            var g = x.mk; float s1 = s0 + B; bool sa = Signalled(I, J), sb = alongX ? Signalled(I + 1, J) : Signalled(I, J + 1);
            // uçlardaki düğüme göre çizgilerin nerede bittiği
            float Edge(NodeKind k, bool sig) => k == NodeKind.Straight ? 0 : k == NodeKind.Corner ? EDGE0 : k == NodeKind.Junction ? CW1 + (sig ? .5f : ZZ + .6f) : RW;
            float Center(NodeKind k, bool sig) => k == NodeKind.Straight ? 0 : k == NodeKind.Junction ? CW1 + (sig ? 1f : ZZ + .6f) : RW;
            float e0 = s0 + Edge(a, sa), e1 = s1 - Edge(b, sb), c0 = s0 + Center(a, sa), c1 = s1 - Center(b, sb);
            // kenar: çift sarı; park cebinde kesik beyaz cep çizgisi
            foreach (int sg in new[] { -1, 1 })
            {
                if (!BayOn(alongX, I, J, sg)) { Yellow(g, alongX, e0, e1, c, sg); continue; }
                float b0 = s0 + BAY0, b1 = s0 + BAY1, v0 = c + sg * 4.82f, v1 = c + sg * 4.92f, va = c + sg * 4.82f, vb = c + sg * 6.75f;
                Yellow(g, alongX, e0, b0 - .3f, c, sg); Yellow(g, alongX, b1 + .3f, e1, c, sg);
                for (float u = b0; u < b1 - .5f; u += 1.5f) Strip(g, alongX, u, u + .9f, Mathf.Min(v0, v1), Mathf.Max(v0, v1), cWht);
                foreach (float u in new[] { b0, b1 - .1f }) Strip(g, alongX, u, u + .1f, Mathf.Min(va, vb), Mathf.Max(va, vb), cWht);
            }
            // kesik beyaz orta çizgi: 2 m çizgi 4 m boşluk; kavşağa yaklaşırken uyarı çizgisi (4 m / 2 m)
            for (float u = s0; u < s1; u += 6)
            {
                bool warn = (a == NodeKind.Junction && u < s0 + 24) || (b == NodeKind.Junction && u > s1 - 25);
                float p = Mathf.Max(u + 1, c0), q = Mathf.Min(u + (warn ? 5 : 3), c1); if (q - p > .6f) Strip(g, alongX, p, q, c - .06f, c + .06f, cWht);
            }
            // yaya geçidi: yalnız gerçek kavşak kolunda; yaklaşan şerit (sağdan trafik): x boyunca −x yönü +z yanında, z boyunca −z yönü −x yanında
            if (a == NodeKind.Junction) Crossing(x, alongX, s0, 1, c, sa, alongX ? 1 : -1);
            if (b == NodeKind.Junction) Crossing(x, alongX, s1, -1, c, sb, alongX ? -1 : 1);
            // otobüs şeridi: hattın geçtiği yan
            foreach (int sg in new[] { -1, 1 })
                if (Traffic.BusLane(alongX, I, J, sg)) BusLaneMark(g, alongX, c0 + (a == NodeKind.Junction ? 0 : 1), c1 - (b == NodeKind.Junction ? 0 : 1), c, sg);
        }

        // ---------- otobüs şeridi (Unity'ye özel) ----------
        // Londra usulü: kırmızı asfalt, iç kenarda kalın beyaz çizgi (kavşağa girişte kesik), şerit başında "BUS LANE" yazısı.
        // Güzergah noktaları şerit ortasında (eksenden 3,5 m) → kırmızı bant eksenden 2 m'den kenar çizgisine (6,4 m) kadar.
        static readonly Color cBusLane = Ct.Hex(0x7d3a33);
        const float BL0 = 2f, BLY = .009f;
        static readonly string[] GLYPH = {
            "B", "110101110101110", "U", "101101101101111", "S", "111100111001111", "L", "100100100100111",
            "A", "111101111101101", "N", "101111111111101", "E", "111100110100111", " ", "000000000000000" };
        static string Glyph(char ch) { for (int k = 0; k < GLYPH.Length; k += 2) if (GLYPH[k][0] == ch) return GLYPH[k + 1]; return GLYPH[GLYPH.Length - 1]; }

        static void BusLaneMark(Geo g, bool alongX, float u0, float u1, float c, int sg)
        {
            if (u1 - u0 < 10) return;
            // gidiş yönü (Traffic.LaneOf): x boyunca şerit yanı = -dx, z boyunca = +dz; ekranda trafik soldan akar (yazı aynalı olmasın diye sütunlar kaldırımdan eksene)
            int su = alongX ? -sg : sg;
            float lo = Mathf.Min(c + sg * BL0, c + sg * EDGE0), hi = Mathf.Max(c + sg * BL0, c + sg * EDGE0);
            Strip(g, alongX, u0, u1, lo, hi, cBusLane, 1f, BLY);
            // iç kenar çizgisi: son 9 m (kavşağa yaklaşırken) kesik
            float l0 = c + sg * (BL0 - .25f), l1 = c + sg * BL0, la = Mathf.Min(l0, l1), lb = Mathf.Max(l0, l1);
            float dashFrom = su > 0 ? u1 - 9 : u0 + 9;
            if (su > 0) { Strip(g, alongX, u0, dashFrom, la, lb, cWht); for (float u = dashFrom + .5f; u + 1 <= u1; u += 2) Strip(g, alongX, u, u + 1, la, lb, cWht); }
            else { Strip(g, alongX, dashFrom, u1, la, lb, cWht); for (float u = dashFrom - .5f; u - 1 >= u0; u -= 2) Strip(g, alongX, u - 1, u, la, lb, cWht); }
            // "BUS LANE": şerit girişinden 3 m sonra, sürücüye doğru okunur (satır = gidiş yönünde 0,5 m uzatılmış, sütun = 0,13 m)
            const float PX = .13f, PY = .5f; string txt = "BUS LANE";
            float width = txt.Length * 4 * PX - PX, v0 = BL0 + (EDGE0 - BL0 - width) / 2, ue = su > 0 ? u0 + 3 : u1 - 3;
            for (int ci = 0; ci < txt.Length; ci++)
            {
                string gl = Glyph(txt[ci]);
                for (int r = 0; r < 5; r++) for (int col = 0; col < 3; col++)
                    {
                        if (gl[r * 3 + col] != '1') continue;
                        int py = 4 - r;   // alt satır sürücüye en yakın
                        float va = c + sg * (v0 + width - (ci * 4 + col + 1) * PX), vb = va + sg * PX;   // trafik soldan: sürücünün solu kaldırım
                        float ua = ue + su * py * PY, ub = ua + su * PY;
                        Strip(g, alongX, Mathf.Min(ua, ub), Mathf.Max(ua, ub), Mathf.Min(va, vb), Mathf.Max(va, vb), cWht);
                    }
            }
        }

        /// <summary>Geçit çizilebilir mi: bir şeridi bile caddeye/göbeğe/suya düşüyorsa (cadde kavşağın içinden geçiyor) hiç çizilmez,
        /// yarım geçit olmasın. um = geçidin ortası (yol boyunca).</summary>
        static bool CrossOk(bool alongX, float um, float c)
        {
            const float H = (CW1 - CW0) / 2 - .1f;
            for (float k = -RW + .5f; k < RW - .3f; k += 1.4f)
            {
                float vm = c + k + .35f;
                if (!(alongX ? MarkOk(um, vm, true) && MarkOk(um - H, vm, true) && MarkOk(um + H, vm, true)
                             : MarkOk(vm, um, false) && MarkOk(vm, um - H, false) && MarkOk(vm, um + H, false))) return false;
            }
            return true;
        }

        // ---------- "LOOK RIGHT" / "LOOK LEFT" (Unity'ye özel) ----------
        // Ekranda trafik soldan akar: kaldırımdan inen yaya önce sağına, orta çizgiyi geçince soluna bakar. Yazı yürüyüş yönünde okunur.
        // Işıklı geçitte noktaların arasında, zebrada şeritlerin kavşak yanında durur. Kaldırım yazısı 5,2 m'de başlar: köşede dik kolun yazısına binmesin.
        const float LKW = .107f, LKH = .125f, LK0 = 5.2f, LKB = 1.7f;   // harf birimi (en, boy), kaldırım yazısının dış kenarı, iki satırın boyu
        /// <summary>u: geçidin yol boyunca ortası, c: yol ekseni.</summary>
        static void LookWords(Ctx x, bool alongX, float u, float c)
        {
            foreach (int s in new[] { -1, 1 })   // yayanın indiği kaldırım
                foreach (bool left in new[] { false, true })
                {
                    float near = left ? -s * .3f : s * LK0, far = near - s * LKB; bool ok = true;   // okuyana yakın / uzak kenar
                    foreach (float du in new[] { -1.15f, 0, 1.15f }) foreach (float v in new[] { near, (near + far) / 2, far }) ok &= alongX ? MarkOk(u + du, c + v, true) : MarkOk(c + v, u + du, false);
                    if (!ok) continue;   // yarım yazı olmasın
                    float fx = alongX ? 0 : -s, fz = alongX ? -s : 0;   // yürüyüş yönü; sağı (−fz, fx)
                    var F = new Fr(alongX ? u : c + near, alongX ? c + near : u, -fz, fx, -fx, -fz);
                    Share(x, left ? "bak sol" : "bak sag", 0, F, (y, f) => { Word(y.pd, f, "LOOK", LKB - 6 * LKH); Word(y.pd, f, left ? "LEFT" : "RIGHT", 0); });
                }
        }
        // harf: 4×6 birimlik kutuda (x, y) dörtgenleri; bant = dış/iç nokta çiftleri
        static readonly float[] RING = { 4,3.2f,3,3.2f, 4,5,3,4.6f, 3,6,2.6f,5, 1,6,1.4f,5, 0,5,1,4.6f, 0,1,1,1.4f, 1,0,1.4f,1, 3,0,2.6f,1, 4,1,3,1.4f, 4,3.2f,3,3.2f };
        static readonly float[] BOWL = { 1,6,1,5, 3,6,2.6f,5, 4,5,3,4.6f, 4,3.6f,3,4, 3,2.6f,2.6f,3.6f, 1,2.6f,1,3.6f };
        static readonly float[] GBAND = { 4,4.2f,3,4.2f, 4,5,3,4.6f, 3,6,2.6f,5, 1,6,1.4f,5, 0,5,1,4.6f, 0,1,1,1.4f, 1,0,1.4f,1, 3,0,2.6f,1, 4,1,3,1.4f, 4,3.2f,3,3.2f };
        /// <summary>Tek satır, u ekseninde ortalı; v0: satırın okuyana yakın kenarının uzaklığı.</summary>
        static void Word(Geo g, Fr F, string w, float v0)
        {
            float x = 0; foreach (char ch in w) x += (ch == 'I' ? 1 : 4) + .9f; x = -(x - .9f) / 2;
            void Q(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
            {
                Vector3 V(float px, float py) => F.P3((x + px) * LKW, -(v0 + py * LKH), .016f); Vector3 a = V(ax, ay), b = V(bx, by), c = V(cx, cy), d = V(dx, dy);
                if (Vector3.Cross(b - a, c - a).y > 0) g.Quad(a, b, c, d, Vector3.up, 0, 0, cWht); else g.Quad(d, c, b, a, Vector3.up, 0, 0, cWht);
            }
            void R(float x0, float y0, float x1, float y1) => Q(x0, y0, x1, y0, x1, y1, x0, y1);
            void Band(float[] p) { for (int k = 0; k + 7 < p.Length; k += 4) Q(p[k], p[k + 1], p[k + 4], p[k + 5], p[k + 6], p[k + 7], p[k + 2], p[k + 3]); }
            foreach (char ch in w)
            {
                if (ch != 'O' && ch != 'G' && ch != 'T') R(0, 0, 1, 6);
                switch (ch)
                {
                    case 'O': Band(RING); break;
                    case 'G': Band(GBAND); R(2.1f, 2.3f, 4, 3.2f); break;
                    case 'L': R(1, 0, 4, 1); break;
                    case 'E': R(1, 0, 4, 1); R(1, 5, 4, 6); R(1, 2.5f, 3.4f, 3.5f); break;
                    case 'F': R(1, 5, 4, 6); R(1, 2.5f, 3.4f, 3.5f); break;
                    case 'H': R(3, 0, 4, 6); R(1, 2.5f, 3, 3.5f); break;
                    case 'T': R(1.5f, 0, 2.5f, 5); R(0, 5, 4, 6); break;
                    case 'R': Band(BOWL); Q(1.6f, 2.6f, 2.8f, 2.6f, 4, 0, 2.8f, 0); break;
                    case 'K': Q(1, 2.1f, 1, 3.5f, 2.8f, 6, 4, 6); Q(1.5f, 3.2f, 2.3f, 4, 4, 0, 2.8f, 0); break;
                }
                x += (ch == 'I' ? 1 : 4) + .9f;
            }
        }

        /// <summary>Kavşak kolundaki geçit: n düğüm konumu, eu kavşaktan uzaklaşan yön, lane yaklaşan şeridin yanı (±1).</summary>
        static void Crossing(Ctx x, bool alongX, float n, int eu, float c, bool sig, int lane)
        {
            if (!CrossOk(alongX, n + eu * (CW0 + CW1) / 2, c)) return;
            var g = x.mk; LookWords(x, alongX, n + eu * (sig ? (CW0 + CW1) / 2 : CW0 - 1.3f), c);
            void S(float a, float b, float v0, float v1, Color col, float piece = 1) => Strip(g, alongX, Mathf.Min(n + eu * a, n + eu * b), Mathf.Max(n + eu * a, n + eu * b), Mathf.Min(c + v0, c + v1), Mathf.Max(c + v0, c + v1), col, piece);
            if (sig)
            {   // ışıklı geçit: iki sıra 10 cm'lik kare nokta, yaklaşan şeritte dur çizgisi
                foreach (float u in new[] { CW0, CW1 - .12f }) for (float v = -RW + .5f; v < RW - .4f; v += .5f) S(u, u + .12f, v, v + .12f, cWht);
                S(CW1 + .5f, CW1 + .8f, lane * .1f, lane * 6.25f, cWht);
                return;
            }
            for (float k = -RW + .5f; k < RW - .3f; k += 1.4f) S(CW0, CW1, k, k + .7f, cWht, 3.1f);
            for (float v = .15f; v < 6.2f; v += .8f) S(CW1 + .4f, CW1 + .6f, lane * v, lane * (v + .5f), cWht);   // yol ver
            // zikzak: kenarlarda ve ortada, 2 m'lik kırıklar
            foreach (float vc in new[] { -6.2f, 0, 6.2f })
                for (int k = 0; k < 4; k++)
                {
                    float a = n + eu * (CW1 + .8f + k * 1.9f), b = n + eu * (CW1 + .65f + (k + 1) * 1.9f), d = k % 2 == 0 ? .16f : -.16f, m = (a + b) / 2;
                    if (!(alongX ? MarkOk(m, c + vc, true) : MarkOk(c + vc, m, false))) continue;
                    Vector3 V(float u, float v) => alongX ? new Vector3(u, MY, c + vc + v) : new Vector3(c + vc + v, MY, u);
                    Vector3 p0 = V(a, -d - .05f), p1 = V(b, d - .05f), p2 = V(b, d + .05f), p3 = V(a, -d + .05f);
                    if (Vector3.Cross(p1 - p0, p2 - p0).y > 0) g.Quad(p0, p1, p2, p3, Vector3.up, 0, 0, cWht); else g.Quad(p3, p2, p1, p0, Vector3.up, 0, 0, cWht);
                }
        }
    }
}
