using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Izgara yollarının şerit işaretleri (Unity'ye özel). JS'te tüm şehre aynı yol dokusu döşeniyordu: her kavşağın dört kolunda
    /// yaya geçidi, her parçada sarı orta çizgi ve beyaz kenar çizgisi vardı. Kapalı sokakların yerini alan çapraz caddelerde bu
    /// işaretler caddenin asfaltında görünüyor, düz geçen yolda kesişme yokken yaya geçidi çiziliyordu. Burada işaretler yol
    /// ağına bakarak geometri olarak çizilir:
    ///  • sarı çift orta çizgi ve beyaz kenar çizgileri yalnız araçlara açık parçalarda; kesişme olmayan düz geçişte kesintisiz,
    ///  • yaya geçidi yalnız gerçek kavşak kollarında (3+ kol ya da caddenin girdiği düğüm), orta çizgi geçitten önce biter,
    ///  • T/L kavşakta kapalı kolun önünde kenar çizgisi kavşak boyunca sürer,
    ///  • çapraz cadde (ızgaraya paralel olmayan) ya da göbek asfaltına, suya düşen parçalar atlanır.
    /// Ölçüler eski dokudan: kenar çizgisi eksenden 6,4–6,65 m, geçit eksenden RW+0,8 … RW+3,8 m, şerit 0,7 m / 1,4 m aralık.
    /// Blok (i,j) kendi H(i,j), V(i,j) parçalarını ve (i,j) düğümünü çizer.
    /// </summary>
    public partial class ChunkManager
    {
        const float MY = .012f, EDGE0 = 6.4f, EDGE1 = 6.65f, CW0 = RW + .8f, CW1 = RW + 3.8f;
        static readonly Color cYel = Ct.Hex(0xf1c232), cWht = Ct.Hex(0xd9d9d9);

        enum NodeKind { None, Dead, Straight, Corner, Junction }

        static NodeKind KindOf(int I, int J, out bool e, out bool w, out bool s, out bool n)
        {
            e = !Net.HClosed(I, J); w = !Net.HClosed(I - 1, J); s = !Net.VClosed(I, J); n = !Net.VClosed(I, J - 1);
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
                    foreach (var g in m.Keys) if (!mkAve.Contains(g)) mkAve.Add(g);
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
            (!mkWater || !Wet(x, z)) && (!mkRb || !Net.OnRbRoad(x, z)) && (mkAve.Count == 0 || !OnCrossAve(x, z, alongX));

        /// <summary>Eksen hizalı işaret şeridi: (u0..u1) boyunca, (v0..v1) enine; along x ise u = x, v = z. 1 m'lik parçalar halinde,
        /// her parça ayrı denetlenir (cadde/göbek/su).</summary>
        static void Strip(Geo g, bool alongX, float u0, float u1, float v0, float v1, Color c, float piece = 1f, float y = MY)
        {
            if (u1 - u0 < .05f) return;
            // çevrede cadde/göbek/su yoksa bölmeye gerek yok: tek dörtgen
            bool clear = !mkWater && !mkRb && mkAve.Count == 0;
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
            if (!Net.HClosed(i, j)) Segment(g, true, i * B, j * B, nk, KindOf(i + 1, j, out _, out _, out _, out _), i, j);
            if (!Net.VClosed(i, j)) Segment(g, false, j * B, i * B, nk, KindOf(i, j + 1, out _, out _, out _, out _), i, j);
            // ---- düğüm: T/L kavşakta kapalı kolların önünde kenar çizgisi ----
            if (nk == NodeKind.Junction || nk == NodeKind.Corner)
            {
                // kavşakta açık kolların kenar çizgisi kaldırım köşesinde (RW) başlar → kapalı kol çizgisi de ±RW; L'de iki çizgi köşede birleşir
                float cx = i * B, cz = j * B, L = nk == NodeKind.Junction ? RW : EDGE1;
                if (!n) Strip(g, true, cx - L, cx + L, cz - EDGE1, cz - EDGE0, cWht);
                if (!s) Strip(g, true, cx - L, cx + L, cz + EDGE0, cz + EDGE1, cWht);
                if (!w) Strip(g, false, cz - L, cz + L, cx - EDGE1, cx - EDGE0, cWht);
                if (!e) Strip(g, false, cz - L, cz + L, cx + EDGE0, cx + EDGE1, cWht);
            }
        }

        /// <summary>Bir yol parçası: s0 = parçanın başladığı düğümün ekseni üzerindeki konumu (along x ise x), c = yol ekseni.</summary>
        static void Segment(Geo g, bool alongX, float s0, float c, NodeKind a, NodeKind b, int I, int J)
        {
            float s1 = s0 + B;
            // uçlardaki düğüme göre çizgilerin nerede bittiği
            float Edge(NodeKind k) => k == NodeKind.Straight ? 0 : k == NodeKind.Corner ? EDGE0 : RW;
            float Center(NodeKind k) => k == NodeKind.Straight ? 0 : k == NodeKind.Junction ? CW1 + .6f : RW;
            // kenar çizgileri (L kavşakta iç köşede, kavşak kenarındaki çizgiyle birleşsin diye eksenden 6,4 m'de biter)
            foreach (float sg in new[] { -1f, 1f })
            {
                float v0 = c + sg * EDGE0, v1 = c + sg * EDGE1;
                Strip(g, alongX, s0 + (a == NodeKind.Corner ? EDGE0 : Edge(a)), s1 - (b == NodeKind.Corner ? EDGE0 : Edge(b)), Mathf.Min(v0, v1), Mathf.Max(v0, v1), cWht);
            }
            // sarı çift orta çizgi (eski dokudaki tek kalın bant yerine 0,12 m + 0,12 m, aralık 0,12 m)
            float c0 = s0 + Center(a), c1 = s1 - Center(b);
            Strip(g, alongX, c0, c1, c - .18f, c - .06f, cYel);
            Strip(g, alongX, c0, c1, c + .06f, c + .18f, cYel);
            // yaya geçidi: yalnız gerçek kavşak kolunda
            if (a == NodeKind.Junction) Zebra(g, alongX, s0 + CW0, s0 + CW1, c);
            if (b == NodeKind.Junction) Zebra(g, alongX, s1 - CW1, s1 - CW0, c);
            // otobüs şeridi: hattın geçtiği yan
            foreach (int sg in new[] { -1, 1 })
                if (Traffic.BusLane(alongX, I, J, sg)) BusLaneMark(g, alongX, c0 + (a == NodeKind.Junction ? 0 : 1), c1 - (b == NodeKind.Junction ? 0 : 1), c, sg);
        }

        // ---------- otobüs şeridi (Unity'ye özel) ----------
        // Londra usulü: kırmızı asfalt, iç kenarda kalın beyaz çizgi (kavşağa girişte kesik), şerit başında "BUS LANE" yazısı.
        // Güzergah noktaları şerit ortasında (eksenden 3,5 m) → kırmızı bant eksenden 2 m'den kenar çizgisine (6,4 m) kadar.
        static readonly Color cBusLane = Ct.Hex(0x8f2a25);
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

        static void Zebra(Geo g, bool alongX, float u0, float u1, float c)
        {
            // geçidin bir şeridi bile caddeye/göbeğe/suya düşüyorsa (cadde kavşağın içinden geçiyor) geçit hiç çizilmez: yarım geçit olmasın
            float um = (u0 + u1) / 2;
            for (float k = -RW + .5f; k < RW - .3f; k += 1.4f)
            {
                float vm = c + k + .35f;
                if (!(alongX ? MarkOk(um, vm, true) && MarkOk(u0 + .1f, vm, true) && MarkOk(u1 - .1f, vm, true)
                             : MarkOk(vm, um, false) && MarkOk(vm, u0 + .1f, false) && MarkOk(vm, u1 - .1f, false))) return;
            }
            for (float k = -RW + .5f; k < RW - .3f; k += 1.4f)
                Strip(g, alongX, u0, u1, c + k, c + k + .7f, cWht, 3.1f);
        }
    }
}
