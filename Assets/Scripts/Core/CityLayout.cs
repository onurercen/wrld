using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Şehrin yerleşimi: ızgara sabitleri, Thames (Catmull-Rom), rıhtımlar, köprüler, parklar, simge yapı blokları.
    /// sehir.html satır ~158-420'nin karşılığı. Henüz taşınmayanlar (sonraki aşamalar):
    /// çapraz caddeler (AVE), göbekli kavşaklar (RB), kaldırılan ara sokaklar (REM), raylar, meydanlar.
    /// </summary>
    public static class City
    {
        // ---------- ızgara ----------
        public const float B = 64, RW = 7, SW = 3, LANE = 3.5f;
        public const int CR = 4;
        public const int XI0 = -28, XI1 = 24, ZJ0 = -16, ZJ1 = 38;
        public const float LX0 = XI0 * B - 150, LX1 = XI1 * B + 150, LZ0 = ZJ0 * B - 150, LZ1 = ZJ1 * B + 150;
        public const float HWR = 42, WY = -2.6f;

        public static bool InBlock(float x, float z)
        {
            float a = Mod(x, B), b = Mod(z, B);
            return a > RW && a < B - RW && b > RW && b < B - RW;
        }
        public static bool InMap(int i, int j) => i >= XI0 && i < XI1 && j >= ZJ0 && j < ZJ1;
        public static bool Field(float x, float z) => x < XI0 * B - RW || x > XI1 * B + RW || z < ZJ0 * B - RW || z > ZJ1 * B + RW;

        // ---------- Thames ----------
        static readonly float[] RCP = {
            -1990,500, -1600,505, -1532,565, -1525,760, -1420,930, -1250,968, -1060,945, -880,822, -720,772, -480,776,
            -300,745, -252,640, -246,505, -192,452, -110,500, 0,524, 120,522, 260,535, 380,560, 480,572, 600,558, 700,500,
            766,560, 776,700, 800,860, 880,925, 1000,945, 1110,895, 1145,760, 1145,560, 1170,470, 1260,430, 1360,470,
            1400,600, 1405,760, 1450,850, 1700,870 };
        public static readonly List<Vector2> RS = new List<Vector2>();
        static readonly Dictionary<int, List<int>> RIDX = new Dictionary<int, List<int>>();

        static City()
        {
            int n0 = RCP.Length / 2;
            Vector2 P(int k) => new Vector2(RCP[k * 2], RCP[k * 2 + 1]);
            for (int k = 0; k < n0 - 1; k++)
            {
                Vector2 p0 = P(Mathf.Max(0, k - 1)), p1 = P(k), p2 = P(k + 1), p3 = P(Mathf.Min(n0 - 1, k + 2));
                int n = Mathf.Max(2, Mathf.CeilToInt(Hypot(p2.x - p1.x, p2.y - p1.y) / 8));
                for (int q = 0; q < n; q++)
                {
                    float t = (float)q / n, t2 = t * t, t3 = t2 * t;
                    RS.Add(.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3));
                }
            }
            RS.Add(P(n0 - 1));
            for (int k = 0; k < RS.Count - 1; k++)
            {
                Vector2 a = RS[k], b = RS[k + 1]; const float PAD = 112;
                for (int i = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - PAD) / B); i <= Mathf.FloorToInt((Mathf.Max(a.x, b.x) + PAD) / B); i++)
                    for (int j = Mathf.FloorToInt((Mathf.Min(a.y, b.y) - PAD) / B); j <= Mathf.FloorToInt((Mathf.Max(a.y, b.y) + PAD) / B); j++)
                    {
                        int key = i * 1000 + j;
                        if (!RIDX.TryGetValue(key, out var q)) RIDX[key] = q = new List<int>();
                        q.Add(k);
                    }
            }
            foreach (var kv in LMRAW) LM[kv.Key] = kv.Value;
            for (int i = -28; i <= -25; i++) for (int j = 20; j <= 24; j++) LM[(i, j)] = "rpark";
            for (int i = 18; i <= 19; i++) for (int j = 16; j <= 17; j++) LM[(i, j)] = "gpark";
            for (int i = 7; i <= 8; i++) for (int j = -9; j <= -8; j++) LM[(i, j)] = "vpark";
            LM[(2, 30)] = "picture";
            foreach (var s in SITES) for (int a = s.i; a < s.i + s.w; a++) for (int b = s.j; b < s.j + s.h; b++) LM[(a, b)] = s.key;
        }

        static Vector4[] RSEG; // (ax, az, ex, ez) — RS parçaları, önceden hesaplı
        static float[] RINV;   // 1/(ex²+ez²)
        // İnce dizin (Unity'ye özel hızlandırma): her 64 m'lik hücre 8×8 alt hücreye bölünür; alt hücre yalnız en yakın
        // olabilecek parçaları tutar (alt sınırı, en iyi üst sınırdan büyük olanlar elenir) → sonuç kaba listeyle birebir aynı.
        const int FN = 8; const float FS = B / FN;
        static readonly Dictionary<int, int[][]> RFINE = new Dictionary<int, int[][]>();
        static float SegD2(int k, float x, float z)
        {
            var g = RSEG[k]; float px = x - g.x, pz = z - g.y, t = (px * g.z + pz * g.w) * RINV[k];
            if (t < 0) t = 0; else if (t > 1) t = 1;
            float dx = px - g.z * t, dz = pz - g.w * t; return dx * dx + dz * dz;
        }
        static int[][] Fine(int key, int ci, int cj, List<int> q)
        {
            var f = new int[FN * FN][]; float hd = FS * .7072f;   // yarım köşegen (biraz pay)
            var keep = new List<int>();
            for (int a = 0; a < FN; a++) for (int b = 0; b < FN; b++)
                {
                    float x0 = ci * B + a * FS, z0 = cj * B + b * FS, cx = x0 + FS / 2, cz = z0 + FS / 2, U = float.PositiveInfinity;
                    foreach (int k in q)
                    {   // nokta-parça uzaklığı dışbükey: kutu üzerindeki en büyüğü köşelerde
                        float m = Mathf.Max(Mathf.Max(SegD2(k, x0, z0), SegD2(k, x0 + FS, z0)), Mathf.Max(SegD2(k, x0, z0 + FS), SegD2(k, x0 + FS, z0 + FS)));
                        if (m < U) U = m;
                    }
                    float Us = Mathf.Sqrt(U) + .01f; keep.Clear();
                    foreach (int k in q) if (Mathf.Sqrt(SegD2(k, cx, cz)) - hd <= Us) keep.Add(k);
                    keep.Sort();   // kaba listedeki sırayla aynı (k artan): eşit uzaklıkta da aynı sonuç
                    f[a * FN + b] = keep.ToArray();
                }
            RFINE[key] = f; return f;
        }
        public static float RiverD(float x, float z)
        {
            int ci = Mathf.FloorToInt(x / B), cj = Mathf.FloorToInt(z / B), key = ci * 1000 + cj;
            if (!RIDX.TryGetValue(key, out var q)) return 999;
            if (RSEG == null)
            {
                RSEG = new Vector4[RS.Count - 1]; RINV = new float[RS.Count - 1];
                for (int k = 0; k < RS.Count - 1; k++) { Vector2 a = RS[k], b = RS[k + 1]; RSEG[k] = new Vector4(a.x, a.y, b.x - a.x, b.y - a.y); RINV[k] = 1 / ((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)); }
            }
            if (!RFINE.TryGetValue(key, out var f)) f = Fine(key, ci, cj, q);
            int fa = Mathf.Clamp(Mathf.FloorToInt((x - ci * B) / FS), 0, FN - 1), fb = Mathf.Clamp(Mathf.FloorToInt((z - cj * B) / FS), 0, FN - 1);
            var c = f[fa * FN + fb];
            float d2 = 999 * 999;
            for (int n = 0; n < c.Length; n++) { float e = SegD2(c[n], x, z); if (e < d2) d2 = e; }
            return Mathf.Sqrt(d2);
        }
        /// <summary>Doğrulama: ince dizinsiz eski hesap (AutoShot "perf" karşılaştırır).</summary>
        public static float RiverDSlow(float x, float z)
        {
            if (!RIDX.TryGetValue(Mathf.FloorToInt(x / B) * 1000 + Mathf.FloorToInt(z / B), out var q)) return 999;
            RiverD(x, z);   // RSEG hazırla
            float d2 = 999 * 999; foreach (int k in q) { float e = SegD2(k, x, z); if (e < d2) d2 = e; }
            return Mathf.Sqrt(d2);
        }

        // ---------- West India rıhtımları ----------
        public static readonly Rect[] DOCKS = { Rect.MinMaxRect(790, 530, 1082, 560), Rect.MinMaxRect(790, 724, 1082, 756) };
        public static float DockD(float x, float z)
        {
            float d = 999;
            foreach (var q in DOCKS)
            {
                float dx = Mathf.Max(q.xMin - x, x - q.xMax), dz = Mathf.Max(q.yMin - z, z - q.yMax);
                d = Mathf.Min(d, dx > 0 || dz > 0 ? Hypot(Mathf.Max(dx, 0), Mathf.Max(dz, 0)) : Mathf.Max(dx, dz));
            }
            return d;
        }
        public static float WetD(float x, float z) => Mathf.Min(RiverD(x, z) - HWR, DockD(x, z));
        public static bool Wet(float x, float z) => WetD(x, z) < 0;

        // ---------- köprüler ----------
        struct Bridge { public int idx; public string name; public bool ranged; public float a, b; }
        static Bridge Br(int i, string n) => new Bridge { idx = i, name = n };
        static Bridge Br(int i, string n, float a, float b) => new Bridge { idx = i, name = n, ranged = true, a = a, b = b };
        static readonly Bridge[] BRV = {
            Br(-27,"Kew Bridge"), Br(-20,"Putney Bridge"), Br(-17,"Wandsworth Bridge"), Br(-12,"Albert Bridge"), Br(-7,"Chelsea Bridge"),
            Br(-3,"Westminster Bridge"), Br(0,"Waterloo Bridge"), Br(4,"Blackfriars Bridge"), Br(8,"Tower Bridge"),
            Br(14,"",450,800), Br(16,"Greenwich Bridge",450,1100), Br(20,"Blackwall Bridge"), Br(23,"Woolwich Bridge") };
        static readonly Bridge[] BRH = {
            Br(8,"Lambeth Bridge",-330,-180), Br(10,"Vauxhall Bridge",-330,-180), Br(10,"Hammersmith Bridge",-1700,-1400),
            Br(10,"Rotherhithe Bridge",700,850), Br(10,"Silvertown Bridge",1090,1210), Br(11,"Barrier Bridge",1300,1500) };
        public static bool BrV(int i, float z) { foreach (var b in BRV) if (b.idx == i && (!b.ranged || (z >= b.a && z <= b.b))) return true; return false; }
        public static bool BrH(int j, float x) { foreach (var b in BRH) if (b.idx == j && x >= b.a && x <= b.b) return true; return false; }

        static readonly Dictionary<(bool, int, int), bool> SWC = new Dictionary<(bool, int, int), bool>();
        public static bool SegWet(bool h, int i, int j)
        {
            if (SWC.TryGetValue((h, i, j), out bool v)) return v;
            v = false;
            float[] offs = { 1 - RW, 0, RW - 1 };
            for (float t = 0; t <= B && !v; t += 2)
                foreach (float o in offs)
                    if (Wet(h ? i * B + t : i * B + o, h ? j * B + o : j * B + t)) { v = true; break; }
            SWC[(h, i, j)] = v;
            return v;
        }
        public static bool HBr(int i, int j) => SegWet(true, i, j) && BrH(j, (i + .5f) * B);
        public static bool VBr(int i, int j) => SegWet(false, i, j) && BrV(i, (j + .5f) * B);
        public static bool HW(int i, int j) => SegWet(true, i, j) && !HBr(i, j);
        public static bool VW(int i, int j) => SegWet(false, i, j) && !VBr(i, j);

        static readonly Dictionary<(int, int), int> WBC = new Dictionary<(int, int), int>();
        /// <summary>0 = kuru blok, 1 = kıyı bloğu, 2 = tamamen su.</summary>
        public static int WInfo(int i, int j)
        {
            if (WBC.TryGetValue((i, j), out int v)) return v;
            int n = 0, w = 0; float mn = 999;
            for (int a = 0; a <= 10; a++) for (int b = 0; b <= 10; b++)
                {
                    float d = WetD(i * B + RW + a * (B - 2 * RW) / 10, j * B + RW + b * (B - 2 * RW) / 10);
                    n++; if (d < 0) w++; if (d < mn) mn = d;
                }
            v = w == n ? 2 : mn < 11 ? 1 : 0;
            WBC[(i, j)] = v;
            return v;
        }
        public static bool WB(int i, int j) => InMap(i, j) && WInfo(i, j) == 2;
        public static bool ShoreB(int i, int j) => InMap(i, j) && WInfo(i, j) == 1;

        /// <summary>Yürünemeyen su (köprü şeritleri hariç).</summary>
        public static bool Water(float x, float z)
        {
            if (!Wet(x, z)) return false;
            int I = JsRound(x / B), J = JsRound(z / B);
            if (Mathf.Abs(x - I * B) < RW + SW - .3f && BrV(I, z)) return false;
            if (Mathf.Abs(z - J * B) < RW + SW - .3f && BrH(J, x)) return false;
            return true;
        }

        // ---------- parklar ----------
        public static bool CPP(int i, int j) => i >= 5 && i <= 8 && j >= 28 && j <= 30;
        public static bool RPP(int i, int j) => i >= -28 && i <= -25 && j >= 20 && j <= 24;
        public static bool GPP(int i, int j) => i >= 18 && i <= 19 && j >= 16 && j <= 17;
        public static bool VPP(int i, int j) => i >= 7 && i <= 8 && j >= -9 && j <= -8;
        public static bool PKP(int i, int j) => CPP(i, j) || RPP(i, j) || GPP(i, j) || VPP(i, j);
        public static bool HP(int i, int j) => (i >= -11 && i <= -8 && j >= -3 && j <= 0) || PKP(i, j);
        public static float Irr(int i, int j) => Clamp((Hypot(i + .5f, j + .5f) - 3) / 5, 0, 1);

        // ---------- futbol stadları (Unity'ye özel) ----------
        /// <summary>Gerçek ölçülü stad alanı: w × h blok, arada sokak yok (Net.HRem/VRem), tek kapalı alan. Yol verisi Tools/stadyum_alani.py ile
        /// hazırlanır: alan değişirse araç yeniden çalıştırılmalı. Gövde: ChunkManager.StadiumBuild.cs.</summary>
        public sealed class Site
        {
            public readonly string key, name; public readonly int i, j, w, h;
            public Site(string key, int i, int j, int w, int h, string name) { this.key = key; this.i = i; this.j = j; this.w = w; this.h = h; this.name = name; }
            public float X0 => i * B; public float Z0 => j * B; public float X1 => (i + w) * B; public float Z1 => (j + h) * B;
            public float Cx => (i + w / 2f) * B; public float Cz => (j + h / 2f) * B;
        }
        public static readonly Site[] SITES = {
            new Site("wembley", -25, -16, 5, 4, "Wembley Stadium"),
            new Site("emirates", 5, -14, 4, 3, "Emirates Stadium"),
            new Site("spurs", 9, -16, 4, 3, "Tottenham Hotspur Stadium"),
            new Site("olympic", 17, -13, 4, 3, "London Stadium · West Ham"),
            new Site("stamford", -18, 9, 3, 3, "Stamford Bridge · Chelsea"),
            new Site("craven", -21, 12, 3, 2, "Craven Cottage · Fulham"),
            new Site("loftus", -24, -6, 3, 2, "Loftus Road · QPR"),
            new Site("den", 11, 17, 3, 2, "The Den · Millwall"),
            new Site("selhurst", -1, 32, 3, 2, "Selhurst Park · Crystal Palace"),
            new Site("brentford", -28, 4, 3, 2, "Brentford Community Stadium · Brentford"),
            new Site("valley", 21, 15, 3, 3, "The Valley · Charlton Athletic"),
            new Site("brisbane", 17, -16, 3, 2, "Brisbane Road · Leyton Orient") };
        static Dictionary<(int, int), Site> siteBlk;
        /// <summary>Blok bir stad alanındaysa o alan.</summary>
        public static Site SiteAt(int i, int j)
        {
            if (siteBlk == null) { var m = new Dictionary<(int, int), Site>(); foreach (var s in SITES) for (int a = s.i; a < s.i + s.w; a++) for (int b = s.j; b < s.j + s.h; b++) m[(a, b)] = s; siteBlk = m; }
            return siteBlk.TryGetValue((i, j), out var r) ? r : null;
        }

        // ---------- simge yapılar ----------
        public static readonly Dictionary<(int, int), string> LM = new Dictionary<(int, int), string>();
        static readonly Dictionary<(int, int), string> LMRAW = new Dictionary<(int, int), string> {
            {(-21,26),"wimbledon"},{(17,16),"cutty"},{(-7,25),"ebrixton"},{(-4,25),"brixton"},
            {(2,35),"nocroydon"},{(-3,5),"parliament"},{(2,3),"stpauls"},{(-2,9),"eye"},{(6,10),"shard"},{(7,10),"lbstation"},
            {(7,-2),"gherkin"},{(-2,2),"trafalgar"},{(-6,2),"palace"},{(-10,13),"battersea"},{(0,14),"strata"},{(7,7),"tower"},
            {(-2,-5),"bttower"},{(-10,1),"alberthall"},{(-9,2),"nhm"},{(-4,5),"abbey"},{(2,9),"globe"},{(19,8),"o2"},
            {(13,9),"cw"},{(14,9),"cw"},{(15,9),"cw"},{(16,9),"cw"},{(13,10),"cw"},{(14,10),"cw"},{(15,10),"cw"},{(16,10),"cw"},
            {(-2,-1),"leicester"},{(-1,-3),"covent"},{(5,6),"monument"},{(1,2),"rcj"},{(0,4),"somerset"},{(1,9),"tate"},
            {(1,-8),"stpancras"},{(6,1),"walkie"},{(6,-2),"cheese"},{(-12,-1),"kpalace"},{(-7,0),"harrods"},
            {(18,-9),"orbit"},{(-26,6),"kew"},
            {(5,28),"cpark"},{(5,29),"cpark"},{(5,30),"cpark"},{(6,28),"cpark"},{(6,29),"cpark"},
            {(6,30),"cpark"},{(7,28),"cpark"},{(7,29),"cpark"},{(7,30),"cpark"},{(8,28),"cpark"},{(8,29),"cpark"},{(8,30),"cpark"},
            {(-2,-13),"camden"},{(-1,-13),"camden"},{(0,-6),"bmuseum"},{(6,-1),"lloyds"},{(-5,-8),"regpark"},
            {(-4,-8),"regpark"},{(-3,-9),"zoo"},{(-10,-8),"lords"},{(-11,-9),"abbeyrd"},{(-15,-5),"portobello"},{(-16,-8),"trellick"},
            {(-20,-10),"kensal"},{(-17,-15),"neasden"},{(2,-16),"allypally"},{(0,-8),"blib"},{(2,-9),"granary"},{(5,-4),"boxpark"},
            {(8,-4),"bricklane"},{(17,-10),"aquatics"},{(15,-9),"marsh"},{(16,-9),"marsh"} };

        // ---------- semt yoğunluğu ----------
        public static float District(int i, int j)
        {
            float g(float a, float b, float r, float v) => Mathf.Max(0, 1 - Hypot(i - a, j - b) / r) * v;
            return .28f + (float)Noise(i * .21 + 5, j * .21 - 3) * .14f + g(7, -2, 4, .5f) + g(15, 10, 3, .6f) + g(0, -2, 6, .16f) + g(6, 10, 2.5f, .25f)
                 + g(1, 13, 3, .22f) + g(-5, 25, 3, .24f) + g(2, 35, 3.5f, .45f) + g(-6, 31, 2.5f, .14f);
        }

        public enum BlockKind { Out, Water, Landmark, Park, Home, Rb, Ave, Normal }
        public struct BlockInfo
        {
            public BlockKind kind; public float d; public string lm, shop; public bool park, hp, shore;
            public Net.RB rb; public System.Collections.Generic.Dictionary<Net.Seg, float> ave;
        }

        /// <summary>JS: blockInfo.</summary>
        public static BlockInfo GetBlockInfo(int i, int j)
        {
            float d = District(i, j);
            double r0 = new Rng(i, j).NextD();
            if (!InMap(i, j)) return new BlockInfo { kind = BlockKind.Out, d = d };
            if (WB(i, j)) return new BlockInfo { kind = BlockKind.Water, d = d };
            if (LM.TryGetValue((i, j), out string lm)) return new BlockInfo { kind = BlockKind.Landmark, d = d, lm = lm };
            if (HP(i, j)) return new BlockInfo { kind = BlockKind.Park, d = d, park = true, hp = true };
            if (i == 0 && j == 0) return new BlockInfo { kind = BlockKind.Home, d = d };
            var rb = Net.RbBlk(i, j);
            if (rb != null) return new BlockInfo { kind = BlockKind.Rb, d = d, rb = rb };
            var ave = Net.AveIn(i, j); bool sh = ShoreB(i, j);
            bool common = ChunkManager.InCommon(i, j);   // Unity'ye özel Clapham Common (haritada yeşil)
            if (ave != null || sh) return new BlockInfo { kind = BlockKind.Ave, d = d, ave = ave ?? new System.Collections.Generic.Dictionary<Net.Seg, float>(), shore = sh, park = common };
            string shop = Net.ShopAt(i, j);
            return new BlockInfo { kind = BlockKind.Normal, d = d, shop = shop, park = shop == null && (common || r0 < (d < .45f ? .14f : .06f)) };
        }

        /// <summary>Zemin yüksekliği. JS: gy().</summary>
        public static float GY(float x, float z) => Net.GY(x, z);

        public static readonly string[] ROOFS = { "#9c4a33", "#7a3b2c", "#5b5f66", "#8a6a4a", "#a8553a" };
        public static readonly string[] PAL_DOWN = { "#7d93a8", "#5d7387", "#9aa9b5", "#4f6070", "#86a2a8", "#b7b0a3" };
        public static readonly string[] PAL_MID = { "#d8cdb4", "#c9b48e", "#a0563f", "#e0dccf", "#b9784f", "#cfc6b0" };
        public static readonly string[] PAL_RES = { "#8b4a37", "#a0563f", "#b9784f", "#7a3f30", "#e0dccf", "#c4a57c", "#9a5a45" };
    }
}
