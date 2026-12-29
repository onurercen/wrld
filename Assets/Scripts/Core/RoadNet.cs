using System;
using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Yol ağı: çapraz caddeler (AVE), göbekli kavşaklar (RB), kaldırılan sokaklar (REM), ray koridorları,
    /// yaya meydanları, zemin yüksekliği gy(). sehir.html satır ~229-420.
    /// Tek seferlik üretimin sonucu Resources/CityData.json'dan okunur (Tools/bake_city.js ile sehir.html'den üretilir).
    /// </summary>
    public static class Net
    {
        // ---------- pişirilmiş veri ----------
        [Serializable] class Data { public AveD[] ave; public string[] remH, remV, railH, railV, railCH, railCV; public LineD[] lines; public StnD[] stations; }
        [Serializable] class AveD { public string name; public bool minor, curvy; public float[] pts; }
        [Serializable] public class LineD { public string name; public float y; public bool over, ground, loop; public float[] pts; public Vector4 bb; public bool hasBB; }
        [Serializable] public class StnD { public string name; public int line; public float s, x, z; }

        public class Seg { public int k; public float ax, az, bx, bz, len, dx, dz, s0, nx, nz; public bool ped; }
        public class Ave { public string name; public bool minor, curvy; public Vector2[] pts; public readonly List<Seg> segs = new List<Seg>(); public float len;
            /// <summary>Yaya kısmının yay uzunluğu aralığı (yaya caddesi değilse 0..0).</summary>
            public float pedS0, pedS1;
            /// <summary>Yay uzunluğu s yaya kısmında (ya da ona 6 m'den yakın: bollard sırası + araç boyu) mı.</summary>
            public bool PedS(float s) => pedS1 > pedS0 && s > pedS0 - 6 && s < pedS1 + 6;
            /// <summary>Araç yolu / yaya kısımlarının kesintisiz nokta dizileri (harita çizimi).</summary>
            public readonly List<Vector2[]> roadRuns = new List<Vector2[]>(), pedRuns = new List<Vector2[]>(); }

        public static readonly List<Ave> AVE = new List<Ave>();
        public static readonly List<Seg> AVSEG = new List<Seg>();
        public static readonly Dictionary<(int, int), Dictionary<Seg, float>> AVB = new Dictionary<(int, int), Dictionary<Seg, float>>();
        static readonly HashSet<(bool, int, int)> AVS = new HashSet<(bool, int, int)>();   // (yatay mı, i, j)
        public static readonly Dictionary<(int, int), List<(int k, int dn)>> AVN = new Dictionary<(int, int), List<(int, int)>>();
        public static LineD[] LINES;
        public static StnD[] STN;
        static HashSet<(int, int)> remH, remV, railAH, railAV, railHs, railVs;

        // ---------- göbekli kavşaklar ----------
        public class RB { public int i, j; public string name, kind; public float x, z; }
        public static readonly RB[] RBS = {
            new RB{i=1,j=13,name="Elephant & Castle",kind="elephant"}, new RB{i=-7,j=2,name="Hyde Park Corner",kind="wellington"},
            new RB{i=-7,j=-4,name="Marble Arch",kind="marble"}, new RB{i=-3,j=4,name="Parliament Square",kind="parlsq"},
            new RB{i=4,j=-9,name="Old Street",kind="oldst"} };
        static readonly Dictionary<(int, int), RB> RBN = new Dictionary<(int, int), RB>();
        public const float RI = 8.5f, RC = 13, RO = 19;

        // ---------- yaya meydanları, Camden ----------
        public static readonly Rect CAM = Rect.MinMaxRect(-118, -811.5f, -10, -802.5f);
        public static readonly HashSet<(int, int)> CAMB = new HashSet<(int, int)> { (-2, -13), (-1, -13) };
        public static readonly HashSet<(int, int)> PEDH = new HashSet<(int, int)> { (-2, 2), (-2, -1), (-2, 0), (-1, -2), (-1, -3), (14, 10), (15, 10), (2, 3) };
        public static readonly HashSet<(int, int)> PEDV = new HashSet<(int, int)> { (-1, 2), (-1, -3), (15, 9), (15, 10), (2, 3), (-1, -13), (-2, -1), (-1, -1) };
        public static readonly HashSet<(int, int)> PEDN = new HashSet<(int, int)> { (15, 10) };

        // ---------- raylar üstündeki araç köprüleri ----------
        struct RXBr { public float x, z; public bool hz; }
        static readonly RXBr[] RXB = { new RXBr { x = 192, z = -640, hz = true }, new RXBr { x = 192, z = -832, hz = true },   // LNER hattının üstünden (Unity'ye özel, Tools/unity_patches.js)
            new RXBr { x = 640, z = 1024, hz = true }, new RXBr { x = 448, z = 1344, hz = false }, new RXBr { x = 320, z = 1600, hz = true }, new RXBr { x = 320, z = 1728, hz = true } };
        public const float RBH = 6.2f, RBD = 9, RBR = 38;
        public static readonly HashSet<(int, int)> RBNODE = new HashSet<(int, int)>();

        static Net()
        {
            var d = JsonUtility.FromJson<Data>(Resources.Load<TextAsset>("CityData").text);
            for (int k = 0; k < d.ave.Length; k++)
            {
                var src = d.ave[k];
                var A = new Ave { name = src.name, minor = src.minor, curvy = src.curvy, pts = new Vector2[src.pts.Length / 2] };
                for (int q = 0; q < A.pts.Length; q++) A.pts[q] = new Vector2(src.pts[q * 2], src.pts[q * 2 + 1]);
                for (int n = 0; n < A.pts.Length - 1; n++)
                {
                    Vector2 a = A.pts[n], b = A.pts[n + 1]; float len = Hypot(b.x - a.x, b.y - a.y);
                    var g = new Seg { k = k, ax = a.x, az = a.y, bx = b.x, bz = b.y, len = len, dx = (b.x - a.x) / len, dz = (b.y - a.y) / len, s0 = A.len };
                    g.nx = -g.dz; g.nz = g.dx; A.segs.Add(g); AVSEG.Add(g); A.len += len;
                }
                foreach (var (p, dn) in new[] { (A.pts[0], 1), (A.pts[A.pts.Length - 1], -1) })
                {
                    var key = (JsRound(p.x / B), JsRound(p.y / B));
                    if (!AVN.TryGetValue(key, out var l)) AVN[key] = l = new List<(int, int)>();
                    l.Add((k, dn));
                }
                AVE.Add(A);
            }
            foreach (var g in AVSEG)
                for (float t = 0; t <= g.len; t += 1)
                {
                    float x = g.ax + g.dx * t, z = g.az + g.dz * t; int ci = Mathf.FloorToInt(x / B), cj = Mathf.FloorToInt(z / B);
                    for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                        {
                            int i = ci + a, j = cj + b; float x0 = i * B + RW, z0 = j * B + RW, x1 = x0 + B - 2 * RW, z1 = z0 + B - 2 * RW;
                            float dd = Hypot(x - Clamp(x, x0, x1), z - Clamp(z, z0, z1));
                            if (dd < RW + SW + 9)
                            {
                                if (!AVB.TryGetValue((i, j), out var m)) AVB[(i, j)] = m = new Dictionary<Seg, float>();
                                if (!m.TryGetValue(g, out float old) || old > dd) m[g] = dd;
                            }
                        }
                    float lz = z - JsRound(z / B) * B, lx = x - JsRound(x / B) * B;
                    if (Mathf.Abs(lz) < RW + SW + 1) AVS.Add((true, Mathf.FloorToInt(x / B), JsRound(z / B)));
                    if (Mathf.Abs(lx) < RW + SW + 1) AVS.Add((false, JsRound(x / B), Mathf.FloorToInt(z / B)));
                }
            PedK = new bool[AVE.Count];
            for (int k = 0; k < AVE.Count; k++)
            {
                var A = AVE[k];
                if (PEDAVE.TryGetValue(A.name, out var r))
                {
                    int a = Mathf.Clamp(r.from, 0, A.segs.Count), b = Mathf.Clamp(r.to < 0 ? A.segs.Count : r.to, a, A.segs.Count);
                    for (int q = a; q < b; q++) A.segs[q].ped = true;
                    if (b > a) { PedK[k] = true; A.pedS0 = A.segs[a].s0; A.pedS1 = A.segs[b - 1].s0 + A.segs[b - 1].len; }
                }
                // ardışık aynı türden segmentler bir dizi
                int st = 0;
                for (int q = 1; q <= A.segs.Count; q++)
                    if (q == A.segs.Count || A.segs[q].ped != A.segs[st].ped)
                    {
                        var run = new Vector2[q - st + 1]; for (int u = st; u <= q; u++) run[u - st] = A.pts[u];
                        (A.segs[st].ped ? A.pedRuns : A.roadRuns).Add(run); st = q;
                    }
            }
            LINES = d.lines; STN = d.stations;
            remH = Set(d.remH); remV = Set(d.remV); railAH = Set(d.railH); railAV = Set(d.railV);
            remH.ExceptWith(OPENH); remV.ExceptWith(OPENV);
            railHs = new HashSet<(int, int)>(railAH); railHs.UnionWith(Set(d.railCH));
            railVs = new HashSet<(int, int)>(railAV); railVs.UnionWith(Set(d.railCV));
            foreach (var r in RBS) { r.x = r.i * B; r.z = r.j * B; RBN[(r.i, r.j)] = r; }
            foreach (var b in RXB) RBNODE.Add((JsRound(b.x / B), JsRound(b.z / B)));
        }

        // ---------- çıkmaz sokak onarımı (Unity'ye özel) ----------
        /// <summary>Kaldırılan sokak listesinden (REM) geri açılan parçalar: haritada tek kolu açık 79 çıkmaz düğüm vardı
        /// (ör. Putney'de Rushton Street'in güney ucu). Her birinde, kaldırılmış komşu parça yol ağına bağlanacak biçimde açıldı
        /// (düz devam tercihli); iki yanındaki blok sıradan ya da cadde bloğu (simge yapı, park, Common değil) ve simge yapı
        /// çarpışma kutusuna değmiyor. Liste AutoShot "cikmaz" senaryosuyla üretildi; kalan 5 çıkmaz su/simge yapı kıyısında.
        /// Mews yerine yol gelir: o parçanın mews binası kalkar, trafik/GPS/şerit işaretleri/harita kendiliğinden uyar.</summary>
        static readonly (int, int)[] OPENH = {
            (-28, 3), (-25, 16), (-24, -15), (-22, 34), (-21, 23), (-20, 20), (-18, 10), (-18, 18), (-18, 20), (-15, -14), (-14, -6), (-10, 22),
            (-7, 9), (-7, 19), (-7, 27), (-4, -1), (-3, 30), (-2, 15), (-1, 22), (0, 20), (0, 27), (3, -2), (3, 14), (5, -11), (5, 17), (5, 33),
            (6, 3), (7, -10), (7, 24), (12, 1), (14, -13), (16, 17), (19, -2), (20, 19), (20, 36), (20, 37), (21, -13), (21, 24), (21, 30), (23, 23) };
        static readonly (int, int)[] OPENV = {
            (-26, 31), (-25, 27), (-25, 34), (-24, 5), (-23, -5), (-21, -1), (-21, 21), (-17, -10), (-17, -3), (-16, 30), (-15, 23), (-14, 15),
            (-12, 23), (-11, 37), (-4, -2), (-4, 20), (-2, 10), (-1, -12), (5, 36), (6, -14), (10, 31), (12, -2), (12, 25), (13, 29), (16, -1),
            (16, 24), (17, 1), (18, 0), (20, 14), (21, 28), (21, 30) };

        static HashSet<(int, int)> Set(string[] keys)
        {
            var s = new HashSet<(int, int)>();
            foreach (var k in keys) { var p = k.Split(','); s.Add((int.Parse(p[0]), int.Parse(p[1]))); }
            return s;
        }

        /// <summary>Static ctor'u erkenden tetiklemek için (yükleme süresini ilk kareye yaymamak).</summary>
        public static void Warm() { }

        // ---------- caddeler ----------
        public static float SegDist(float x, float z, Seg g)
        {
            float t = Clamp((x - g.ax) * g.dx + (z - g.az) * g.dz, 0, g.len);
            return Hypot(x - g.ax - g.dx * t, z - g.az - g.dz * t);
        }
        public static Dictionary<Seg, float> AveIn(int i, int j) => AVB.TryGetValue((i, j), out var m) ? m : null;
        /// <summary>Araç yolu olan cadde asfaltında mı (yayalaştırılmış caddeler hariç).</summary>
        public static bool OnAveRoad(float x, float z)
        {
            var m = AveIn(Mathf.FloorToInt(x / B), Mathf.FloorToInt(z / B));
            if (m == null) return false;
            foreach (var g in m.Keys) if (!g.ped && SegDist(x, z, g) < RW) return true;
            return false;
        }

        // ---------- yayalaştırılmış caddeler (Unity'ye özel) ----------
        /// <summary>Araç trafiğine kapatılıp taş döşeli yaya yoluna çevrilen caddeler. Cadde verisi (AVB/AVS) aynen kalır:
        /// bina yerleşimi ve Rng sırası değişmez; yalnız trafik, zemin, yükseklik ve harita farklıdır.
        /// Tooley Street: London Bridge istasyonu ile Thames arasındaki kıyı caddesi; nehre uzanan iskele şeritleri onu
        /// çıkmaz parçalara bölüyordu. Yalnız batı kısmı (segment 0–6, London Bridge tarafı, x ≤ 480) yaya: Tower Bridge'in
        /// güney ucu Tooley Street'e çıkar (x=512 sokağı güneyde ray koridoruna kapalı), doğu kısmı araç yolu kalmalı.
        /// Değer: yaya segment aralığı [from, to) (to &lt; 0: sona kadar).</summary>
        public static readonly Dictionary<string, (int from, int to)> PEDAVE = new Dictionary<string, (int, int)> { { "Tooley Street", (0, 7) } };
        /// <summary>Caddenin yaya kısmı var mı (yerleri Ave.pedS0–pedS1; trafik o kısma girmez).</summary>
        public static bool[] PedK = new bool[0];
        public static bool OnPedAve(float x, float z, float m = 0)
        {
            var am = AveIn(Mathf.FloorToInt(x / B), Mathf.FloorToInt(z / B));
            if (am == null) return false;
            foreach (var g in am.Keys) if (g.ped && SegDist(x, z, g) < RW + m) return true;
            return false;
        }
        /// <summary>Araçlara açık ızgara yolu (parça ya da açık kolu olan düğüm) üstünde mi.</summary>
        public static bool OnOpenGrid(float x, float z)
        {
            int I = JsRound(x / B), J = JsRound(z / B); float lx = x - I * B, lz = z - J * B;
            bool nv = Mathf.Abs(lx) < RW, nh = Mathf.Abs(lz) < RW;
            if (nv && nh) return !HClosed(I, J) || !HClosed(I - 1, J) || !VClosed(I, J) || !VClosed(I, J - 1);
            if (nh) return !HClosed(Mathf.FloorToInt(x / B), J);
            if (nv) return !VClosed(I, Mathf.FloorToInt(z / B));
            return false;
        }

        // ---------- göbekli kavşaklar ----------
        public static RB RbAt(int i, int j) => RBN.TryGetValue((i, j), out var r) ? r : null;
        public static RB RbBlk(int i, int j) => RbAt(i, j) ?? RbAt(i + 1, j) ?? RbAt(i, j + 1) ?? RbAt(i + 1, j + 1);
        public static bool OnRbRoad(float x, float z) { var r = RbAt(JsRound(x / B), JsRound(z / B)); return r != null && Hypot(x - r.x, z - r.z) < RO; }
        public static bool RbSegH(int i, int j) => RBN.ContainsKey((i, j)) || RBN.ContainsKey((i + 1, j));
        public static bool RbSegV(int i, int j) => RBN.ContainsKey((i, j)) || RBN.ContainsKey((i, j + 1));

        // ---------- sokak parçası durumları ----------
        public static bool HOut(int i, int j) => !(j >= ZJ0 && j <= ZJ1 && i >= XI0 && i < XI1);
        public static bool VOut(int i, int j) => !(i >= XI0 && i <= XI1 && j >= ZJ0 && j < ZJ1);
        public static bool ProtH(int i, int j) => j == ZJ0 || j == ZJ1 || (j == 5 && i >= 6 && i <= 13) || (j == -8 && i >= -27 && i <= 20) || (j == 31 && i >= 3 && i <= 8)
            || (Mathf.Abs(j) == 5 && i >= -6 && i <= 4) || ((j == 4 || j == -3) && i >= -27 && i <= 18);
        public static bool ProtV(int i, int j) => i == XI0 || i == XI1 || (i == 14 && j >= 5 && j <= 13) || (i == 9 && j >= -11 && j <= 30) || (i == 3 && j >= 31 && j <= 35)
            || (Mathf.Abs(i) == 5 && j >= -5 && j <= 4) || (i == 0 && j >= -13 && j <= 14) || (i == -6 && j >= -5 && j <= 24) || (i == 2 && j >= -13 && j <= -5);

        public static float RailD(float x, float z)
        {
            float d = 1e9f;
            foreach (var L in LINES)
            {
                if (!L.ground) continue;
                if (!L.hasBB)
                {
                    float a0 = 1e9f, a1 = -1e9f, b0 = 1e9f, b1 = -1e9f;
                    for (int k = 0; k < L.pts.Length; k += 2) { a0 = Mathf.Min(a0, L.pts[k]); a1 = Mathf.Max(a1, L.pts[k]); b0 = Mathf.Min(b0, L.pts[k + 1]); b1 = Mathf.Max(b1, L.pts[k + 1]); }
                    L.bb = new Vector4(a0 - 90, a1 + 90, b0 - 90, b1 + 90); L.hasBB = true;
                }
                if (x < L.bb.x || x > L.bb.y || z < L.bb.z || z > L.bb.w) continue;
                for (int k = 2; k < L.pts.Length; k += 2)
                {
                    float ax = L.pts[k - 2], az = L.pts[k - 1], ex = L.pts[k] - ax, ez = L.pts[k + 1] - az, l2 = ex * ex + ez * ez;
                    float t = Clamp(((x - ax) * ex + (z - az) * ez) / (l2 > 0 ? l2 : 1), 0, 1);
                    d = Mathf.Min(d, Hypot(x - ax - ex * t, z - az - ez * t));
                }
            }
            return d;
        }
        public static bool RailH(int i, int j) => railHs.Contains((i, j));
        public static bool RailV(int i, int j) => railVs.Contains((i, j));
        public static bool RailAH(int i, int j) => railAH.Contains((i, j));
        public static bool RailAV(int i, int j) => railAV.Contains((i, j));

        // ---------- stad alanları (Unity'ye özel; City.SITES): iki yanı aynı stad olan sokak parçası / kavşak yoktur ----------
        public static bool SiteH(int i, int j) { var s = SiteAt(i, j); return s != null && s == SiteAt(i, j - 1); }
        public static bool SiteV(int i, int j) { var s = SiteAt(i, j); return s != null && s == SiteAt(i - 1, j); }
        public static bool SiteNode(int I, int J) => SiteH(I, J) && SiteH(I - 1, J) && SiteV(I, J);

        /// <summary>Yatay sokak parçası (i,j)→(i+1,j) araçlara kapalı mı (meydan/mews/park/ray). JS: hRem.</summary>
        public static bool HRem(int i, int j) => StreetZone.ClosedH(i, j) || HRem0(i, j);
        /// <summary>Organik sokak bölgesi sayılmadan (eski ızgaradaki hali).</summary>
        public static bool HRem0(int i, int j)
        {
            if (RailH(i, j) || SiteH(i, j)) return true;
            if (HOut(i, j) || HW(i, j) || (ProtH(i, j) && !PEDH.Contains((i, j))) || RbSegH(i, j) || (AVS.Contains((true, i, j)) && !remH.Contains((i, j)))) return false;
            if (PEDH.Contains((i, j))) return true;
            if (HP(i, j) && HP(i, j - 1)) return true;
            return remH.Contains((i, j));
        }
        public static bool VRem(int i, int j) => StreetZone.ClosedV(i, j) || VRem0(i, j);
        public static bool VRem0(int i, int j)
        {
            if (RailV(i, j) || SiteV(i, j)) return true;
            if (VOut(i, j) || VW(i, j) || VBr(i, j) || ProtV(i, j) || RbSegV(i, j) || (AVS.Contains((false, i, j)) && !PEDV.Contains((i, j)) && !remV.Contains((i, j)))) return false;
            if (PEDV.Contains((i, j))) return true;
            if (HP(i, j) && HP(i - 1, j)) return true;
            return remV.Contains((i, j));
        }
        /// <summary>Parça yalnız kaldırılan sokak listesi yüzünden mi kapalı (ray, yaya meydanı, park değil): açılabilir aday.</summary>
        public static bool RemOnlyH(int i, int j) => remH.Contains((i, j)) && HRem(i, j) && !RailH(i, j) && !PEDH.Contains((i, j)) && !(HP(i, j) && HP(i, j - 1));
        public static bool RemOnlyV(int i, int j) => remV.Contains((i, j)) && VRem(i, j) && !RailV(i, j) && !PEDV.Contains((i, j)) && !(HP(i, j) && HP(i - 1, j));
        public static bool HClosed(int i, int j) => HOut(i, j) || HW(i, j) || HRem(i, j);
        public static bool VClosed(int i, int j) => VOut(i, j) || VW(i, j) || VRem(i, j);
        public static bool MewsH(int i, int j) => !SiteH(i, j) && remH.Contains((i, j)) && (AVS.Contains((true, i, j)) || Hash(i * 17 + 3, j * 23 - 5) > .15);
        public static bool MewsV(int i, int j) => !SiteV(i, j) && remV.Contains((i, j)) && (AVS.Contains((false, i, j)) || Hash(i * 19 + 9, j * 13 + 7) > .15);
        public static bool ParkNode(int I, int J) => HP(I - 1, J - 1) && HP(I, J - 1) && HP(I - 1, J) && HP(I, J) && HRem(I - 1, J) && HRem(I, J) && VRem(I, J - 1) && VRem(I, J);
        public static bool DeadNode(int I, int J) => SiteNode(I, J) || !PEDN.Contains((I, J)) && !AVN.ContainsKey((I, J)) && !AVS.Contains((true, I, J)) && !AVS.Contains((true, I - 1, J))
            && !AVS.Contains((false, I, J)) && !AVS.Contains((false, I, J - 1)) && !ParkNode(I, J) && HRem(I - 1, J) && HRem(I, J) && VRem(I, J - 1) && VRem(I, J);
        public static bool RailNode(int I, int J) => RailD(I * B, J * B) < RW + 8 && HRem(I - 1, J) && HRem(I, J) && VRem(I, J - 1) && VRem(I, J);
        public static bool HWP(int i, int j) => !HOut(i, j) && HW(i, j);
        public static bool VWP(int i, int j) => !VOut(i, j) && VW(i, j);
        public static bool RivN(int I, int J)
        {
            bool a = HWP(I - 1, J) || HOut(I - 1, J), b = HWP(I, J) || HOut(I, J), c = VWP(I, J - 1) || VOut(I, J - 1), e = VWP(I, J) || VOut(I, J);
            return a && b && c && e && (HWP(I - 1, J) || HWP(I, J) || VWP(I, J - 1) || VWP(I, J));
        }

        // Unity'ye özel: kıyı düğümü cebi. Kollarından biri nehre dalan döşeli sokak ucu (HWP/VWP), açık kolları ise düğüme
        // varmadan kavisli caddeye bağlanıyorsa (cadde kolu kesiyor) düğüm RivN sayılmıyordu: caddenin nehir tarafında kalan
        // kare asfalt cep olarak kalıyor, kıyı yürüyüş yolunu düz bir kesikle bölüyordu. Bu cep de döşenir.
        static readonly Dictionary<(int, int), bool> shoreN = new();
        static readonly (int di, int dj, int dx, int dz)[] ARMS = { (-1, 0, -1, 0), (0, 0, 1, 0), (0, -1, 0, -1), (0, 0, 0, 1) };
        static bool ArmClosed(int k, int I, int J) => k < 2 ? HClosed(I + ARMS[k].di, J) : VClosed(I, J + ARMS[k].dj);
        public static bool ShoreNode(int I, int J)
        {
            if (shoreN.TryGetValue((I, J), out bool r)) return r;
            r = !RivN(I, J) && !PEDN.Contains((I, J)) && (HWP(I - 1, J) || HWP(I, J) || VWP(I, J - 1) || VWP(I, J));
            for (int k = 0; r && k < 4; k++)
            {
                if (ArmClosed(k, I, J)) continue;
                // açık kolun düğüme açılan ağzı (ilk 3 m, orta ve iki kenar çizgisi) baştan sona caddenin altında mı
                for (float t = RW; t <= RW + 3 && r; t += 1)
                    for (int s = -1; s <= 1 && r; s++)
                    {
                        float o = s * (RW - 1.5f);
                        r = OnAveRoad(I * B + ARMS[k].dx * t + ARMS[k].dz * o, J * B + ARMS[k].dz * t + ARMS[k].dx * o);
                    }
            }
            shoreN[(I, J)] = r; return r;
        }
        /// <summary>Kıyı düğümü karesinde nokta caddenin nehir tarafında mı: her açık kol yönünde caddeye çarpar.</summary>
        public static bool ShorePocket(float x, float z, int I, int J)
        {
            if (OnAveRoad(x, z)) return false;
            for (int k = 0; k < 4; k++)
            {
                if (ArmClosed(k, I, J)) continue;
                // kol yönünde düğüm karesinden çıkmadan (en çok RW + 4 ötesine dek) caddeye çarpmalı
                float edge = ARMS[k].dx != 0 ? ARMS[k].dx * (I * B - x) + RW : ARMS[k].dz * (J * B - z) + RW, lim = edge + 4;
                bool hit = false;
                for (float t = 0; t <= lim && !hit; t += .5f) hit = OnAveRoad(x + ARMS[k].dx * t, z + ARMS[k].dz * t);
                if (!hit) return false;
            }
            return true;
        }

        /// <summary>Kapalı sokak / meydan zemini (yükseltilmiş). JS: onPlaza.</summary>
        public static bool OnPlaza(float x, float z)
        {
            if (StreetZone.In(x, z)) return !InBlock(x, z) && StreetZone.Asphalt(x, z) >= 0;
            if (OnAveRoad(x, z)) return false;
            float a = Mod(x, B), b = Mod(z, B); bool nh = b < RW || b > B - RW, nv = a < RW || a > B - RW;
            if (nh && nv) { int I = JsRound(x / B), J = JsRound(z / B); return PEDN.Contains((I, J)) || ParkNode(I, J) || DeadNode(I, J) || RivN(I, J) || RailNode(I, J) || (ShoreNode(I, J) && ShorePocket(x, z, I, J)); }
            if (nh && !nv) { int I = Mathf.FloorToInt(x / B), J = JsRound(z / B); return HRem(I, J) || HWP(I, J); }
            if (nv && !nh) { int I = JsRound(x / B), J = Mathf.FloorToInt(z / B); return VRem(I, J) || VWP(I, J); }
            return false;
        }

        public static float GY0(float x, float z) => StreetZone.In(x, z) ? (StreetZone.Asphalt(x, z) >= 0 ? .25f : 0) : (InBlock(x, z) && !OnAveRoad(x, z) && !OnRbRoad(x, z)) || Field(x, z) || OnPlaza(x, z)
            || (OnPedAve(x, z) && !OnOpenGrid(x, z)) ? .25f : 0;
        public static float BrY(float x, float z)
        {
            foreach (var b in RXB)
            {
                float u = Mathf.Abs(b.hz ? x - b.x : z - b.z), v = Mathf.Abs(b.hz ? z - b.z : x - b.x);
                if (v < RW + .6f && u < RBD + RBR) return u <= RBD ? RBH : RBH * (1 - (u - RBD) / RBR);
            }
            return 0;
        }
        /// <summary>Zemin yüksekliği (köprü rampaları dahil). JS: gy.</summary>
        public static float GY(float x, float z) { float b = BrY(x, z); return b > .25f ? b : GY0(x, z); }

        // ---------- dükkanlar ----------
        static readonly Dictionary<(int, int), string> FIX = new Dictionary<(int, int), string> { { (-1, 0), "galeri" }, { (1, -1), "atolye" }, { (0, 1), "butik" }, { (1, 1), "emlak" }, { (-1, 1), "kafe" }, { (1, 0), "restoran" } };
        static readonly string[] BASEK = { "galeri", "atolye", "butik", "emlak" };
        public static string ShopAt(int i, int j)
        {
            if (FIX.TryGetValue((i, j), out var f)) return f;
            if (Mathf.Abs(i) <= 1 && Mathf.Abs(j) <= 1) return null;
            if (Hash(i * 7 + 3, j * 13 - 5) < .05) return BASEK[(int)(Hash(j * 5 - 1, i * 3 + 2) * 4)];
            if (Hash(i * 11 - 2, j * 7 + 9) < (District(i, j) > .42f ? .1 : .06)) return Hash(i * 3 - 8, j * 9 + 4) < .5 ? "kafe" : "restoran";
            return null;
        }
        public static Vector2 ShopSpot(int i, int j) => new Vector2(i * B + RW + SW + (B - 2 * RW - 2 * SW) / 2, j * B + RW + SW + 6);
        public struct ShopDef { public string name, col, wall; public bool eat; }
        public static readonly Dictionary<string, ShopDef> SHOPS = new Dictionary<string, ShopDef> {
            {"galeri",new ShopDef{name="Car Dealer",col="#d64541",wall="#e9e4da"}}, {"atolye",new ShopDef{name="Tuning Garage",col="#3b7dd8",wall="#c9ccd2"}},
            {"butik",new ShopDef{name="Boutique",col="#e86a9a",wall="#f2e6ea"}}, {"emlak",new ShopDef{name="Estate Agent",col="#2fa36b",wall="#e2ead9"}},
            {"kafe",new ShopDef{name="Café",col="#c0793a",wall="#efe2cf",eat=true}}, {"restoran",new ShopDef{name="Restaurant",col="#9b3b4a",wall="#eadcc8",eat=true}} };
    }
}
