using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Tramlink (Unity'ye özel): Wimbledon ↔ Croydon sokak tramvayı.
    /// Güzergah açılışta ızgara yollarından aranır (Traffic.SegOpen; göbekler hariç, dönüş başına ağır ceza → az dönüşlü yol).
    /// İki uçta blok çevresinde tek yönlü dönüş döngüsü (gerçek Tramlink'in Croydon merkezindeki döngüsü gibi; Wimbledon'da da
    /// aynısı), böylece hat tek kapalı şerit çizgisi olur: gidişte bir şeritten, dönüşte karşı şeritten. Köşeler 7 m yarıçaplı yay.
    /// Raylar asfalta gömülü (iki şerit çizgisi boyunca 1,435 m açıklıkta çelik bant); duraklarda kaldırım kenarında sarı hissedilir
    /// şerit, sundurma, Tramlink direği ve ad tabelası.
    /// Tramvay = 3 gövde (her biri ayrı Car: bl=true, tram=true): öndeki sürer, ötekiler güzergahta 10,5 m arkadan gelir → körük
    /// virajda kıvrılır; trafik arabaları (Ahead), oyuncu çarpması (BusPush) gövde başına mevcut otobüs mantığıyla çalışır.
    /// Durakta orta gövde perona hizalanır, 12 sn (uçta 20 sn) bekler. Binme/inme: PlayerController.Tram.cs.
    /// </summary>
    [DefaultExecutionOrder(9)]   // Traffic'ten (10) önce: trafik tramvayın bu karedeki yerini görsün, SyncAll yerleştirsin
    public class Tramlink : MonoBehaviour
    {
        public static Tramlink I { get; private set; }
        public bool Ready { get; private set; }

        public const float SEC = 10.5f, VMAX = 11, ACC = 1.3f, DEC = 1.6f, R = 7;
        const float TURNPEN = 4 * B;

        public class Stop { public string name, dest; public float s; public Vector2 p, d, side; public bool term; }
        public class Unit { public Car[] cars = new Car[3]; public bool drv; public float s, sp, dw, wait, ghost, door, dwT; public int si, cur; public readonly List<(Transform m, int k, int sd, float dz, int lf)> leaves = new List<(Transform, int, int, float, int)>(); public Car Lead => cars[0]; public Car Mid => cars[1]; }

        public readonly List<Vector2> P = new List<Vector2>();      // şerit ekseni, kapalı
        float[] cum; public float L;
        readonly List<(float s, float v)> slow = new List<(float, float)>();
        public readonly List<Stop> stops = new List<Stop>();          // güzergah sırasıyla
        public readonly List<Unit> units = new List<Unit>();
        /// <summary>Harita için hattın ızgara ekseni (iki yön üst üste) ve durak adları/yerleri (yön başına tek).</summary>
        public readonly List<Vector2> MapLine = new List<Vector2>();
        public readonly List<(string name, Vector2 p)> MapStops = new List<(string, Vector2)>();

        static readonly string[] MIDNAMES = { "Dundonald Road", "Merton Park", "Morden Road", "Phipps Bridge", "Belgrave Walk", "Mitcham",
            "Mitcham Junction", "Beddington Lane", "Therapia Lane", "Ampere Way", "Waddon Marsh", "Wandle Park", "Reeves Corner", "Church Street" };

        PlayerController pl;
        Transform root;

        void Awake() { I = this; }

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            root = new GameObject("Tramlink").transform; root.SetParent(transform, false);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (!BuildRoute()) { Debug.LogWarning("[AsfaltSehir] Tramlink: güzergah bulunamadı"); enabled = false; return; }
            BuildRails(); BuildStops(); BuildTrams();
            Ready = true;
            Debug.Log($"[AsfaltSehir] Tramlink: {L:F0} m döngü, {stops.Count} peron, {units.Count} tramvay, {sw.ElapsedMilliseconds} ms");
        }

        // =====================================================================
        //  güzergah
        // =====================================================================
        static readonly Vector2Int[] DIRS = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        static bool InGrid(Vector2Int n) => n.x >= XI0 && n.x <= XI1 && n.y >= ZJ0 && n.y <= ZJ1;
        static bool NodeOk(Vector2Int n) => InGrid(n) && Net.RbAt(n.x, n.y) == null;
        static bool Open(Vector2Int n, Vector2Int d) => NodeOk(n) && NodeOk(n + d) && Traffic.SegOpen(n.x, n.y, d);
        static Vector2 LaneOf(Vector2 d) => new Vector2(d.y, -d.x);   // sağ şerit yanı (Traffic.LaneOf)

        /// <summary>a'dan b'ye ızgara düğümleri (dönüş cezalı Dijkstra; durum = düğüm × geliş yönü).</summary>
        static List<Vector2Int> FindPath(Vector2Int a, Vector2Int b)
        {
            var dist = new Dictionary<(Vector2Int, int), float>(); var prev = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
            var open = new SortedSet<(float c, int id, Vector2Int n, int d)>(Comparer<(float c, int id, Vector2Int n, int d)>.Create((p, q) => p.c != q.c ? p.c.CompareTo(q.c) : p.id.CompareTo(q.id)));
            int ids = 0;
            for (int d = 0; d < 4; d++) { dist[(a, d)] = 0; open.Add((0, ids++, a, d)); }
            while (open.Count > 0)
            {
                var cur = open.Min; open.Remove(cur);
                if (cur.c > dist[(cur.n, cur.d)]) continue;
                if (cur.n == b)
                {
                    var path = new List<Vector2Int>(); var k = (cur.n, cur.d);
                    while (true) { path.Add(k.Item1); if (!prev.TryGetValue(k, out var pk)) break; k = pk; }
                    path.Reverse(); return path;
                }
                for (int nd = 0; nd < 4; nd++)
                {
                    var D = DIRS[nd]; if (DIRS[cur.d] == -D && cur.n != a) continue;
                    if (!Open(cur.n, D)) continue;
                    float c = cur.c + B + (cur.n != a && nd != cur.d ? TURNPEN : 0);
                    var key = (cur.n + D, nd);
                    if (!dist.TryGetValue(key, out float old) || c < old) { dist[key] = c; prev[key] = (cur.n, cur.d); open.Add((c, ids++, cur.n + D, nd)); }
                }
            }
            return null;
        }

        /// <summary>n[k]'ya d yönünde gelen yol için blok çevresi döngüsü: n[k] → n[k]+X → n[k-1]+X → n[k-1]. X yoksa null.</summary>
        static Vector2Int? LoopSide(Vector2Int nk, Vector2Int nk1, Vector2Int d)
        {
            foreach (var X in new[] { new Vector2Int(-d.y, d.x), new Vector2Int(d.y, -d.x) })
                if (Open(nk, X) && Open(nk + X, -d) && Open(nk1 + X, -X)) return X;
            return null;
        }

        static IEnumerable<Vector2Int> Around(Vector2Int c, int r)
        {
            var l = new List<Vector2Int>();
            for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) l.Add(new Vector2Int(c.x + a, c.y + b));
            l.Sort((p, q) => ((p - c).sqrMagnitude).CompareTo((q - c).sqrMagnitude));
            return l;
        }

        bool BuildRoute()
        {
            // Wimbledon merkezi (etiket -1240,1800) ve Croydon merkezi (West Croydon istasyonu 192,2240 / Croydon etiketi 220,2330)
            var W0 = new Vector2Int(-19, 28); var C0 = new Vector2Int(3, 36);
            List<Vector2Int> best = null; Vector2Int X = default, Y = default;
            foreach (var w in Around(W0, 2))
            {
                if (!NodeOk(w)) continue;
                foreach (var c in Around(C0, 2))
                {
                    if (!NodeOk(c)) continue;
                    var path = FindPath(w, c); if (path == null || path.Count < 6) continue;
                    // uçlarda döngü yoksa yolu kısalt (en çok 3 düğüm)
                    for (int cut = 0; cut <= 3 && path.Count >= 6; cut++)
                    {
                        int k = path.Count - 1;
                        var x = LoopSide(path[k], path[k - 1], path[k] - path[k - 1]);
                        var y = LoopSide(path[0], path[1], path[0] - path[1]);
                        if (x.HasValue && y.HasValue) { best = path; X = x.Value; Y = y.Value; break; }
                        if (!x.HasValue) path.RemoveAt(k); else path.RemoveAt(0);
                    }
                    if (best != null) break;
                }
                if (best != null) break;
            }
            if (best == null) return false;
            var n = best; int K = n.Count - 1;
            // kapalı düğüm dizisi: n1..nK, nK+X, nK-1+X, nK-1..n1, n0, n0+Y, n1+Y (→ n1)
            var cyc = new List<Vector2Int>();
            for (int i = 1; i <= K; i++) cyc.Add(n[i]);
            cyc.Add(n[K] + X); cyc.Add(n[K - 1] + X);
            for (int i = K - 1; i >= 0; i--) cyc.Add(n[i]);
            cyc.Add(n[0] + Y); cyc.Add(n[1] + Y);
            int m = cyc.Count;
            // şerit çizgisi + köşe yayları; her kenarın (cyc[e]→cyc[e+1]) düz kısmının s aralığı
            var eS0 = new float[m]; var eS1 = new float[m];
            P.Clear(); slow.Clear();
            float acc = 0; Vector2? last = null;
            void Add(Vector2 q) { if (last.HasValue) acc += (q - last.Value).magnitude; P.Add(q); last = q; }
            for (int i = 0; i < m; i++)
            {
                Vector2 node = (Vector2)cyc[i] * B, din = ((Vector2)(cyc[i] - cyc[(i - 1 + m) % m])).normalized, dout = ((Vector2)(cyc[(i + 1) % m] - cyc[i])).normalized;
                if (Vector2.Dot(din, dout) > .9f) { Add(node + LaneOf(din) * LANE); eS1[(i - 1 + m) % m] = acc; eS0[i] = acc; continue; }
                var Pc = node + LaneOf(din) * LANE + LaneOf(dout) * LANE; var A = Pc - din * R; var C = A + dout * R;
                Add(A); eS1[(i - 1 + m) % m] = acc; float s0 = acc;
                for (int q = 1; q <= 8; q++) { float th = q / 8f * Mathf.PI / 2; Add(C - dout * R * Mathf.Cos(th) + din * R * Mathf.Sin(th)); }
                eS0[i] = acc; slow.Add(((s0 + acc) / 2, 4.5f));
            }
            // kapat: ilk noktaya dönüş
            acc += (P[0] - P[P.Count - 1]).magnitude; eS1[m - 1] = acc;
            L = acc;
            cum = new float[P.Count]; float a2 = 0;
            for (int q = 0; q < P.Count; q++) { cum[q] = a2; a2 += (P[(q + 1) % P.Count] - P[q]).magnitude; }
            // ilk kenarın başlangıcı ilk düğümde (düz) ya da ilk yay sonunda: eS0[0] zaten doğru; ilk düğüm köşeyse ilk yay P'nin başında
            // ---- duraklar ----
            stops.Clear();
            Stop MkStop(int e, string name, string dest, bool term)
            {
                Vector2 a = (Vector2)cyc[e] * B, b = (Vector2)cyc[(e + 1) % m] * B, d = (b - a).normalized;
                var mid = (a + b) / 2;
                return new Stop { name = name, dest = dest, s = (eS0[e] + eS1[e]) / 2, p = mid + LaneOf(d) * (RW + 1.3f), d = d, side = LaneOf(d), term = term };
            }
            // ara duraklar n_i–n_{i+1} parçasında (i = 1..K-2; n0–n1 ve nK-1–nK yalnız tek yönde geçilir).
            // gidiş n_i → n_{i+1} = cyc kenarı i-1; dönüş n_{i+1} → n_i = cyc kenarı 2K - i (cyc[K+2+j] = n_{K-1-j})
            int outN = K - 2, nMid = Mathf.Clamp(Mathf.RoundToInt(outN * B / 260f), 2, MIDNAMES.Length);
            var pick = new List<int>();
            for (int q = 0; q < nMid && outN > 0; q++) { int i = 1 + Mathf.FloorToInt((q + .5f) * outN / nMid); if (!pick.Contains(i)) pick.Add(i); }
            var names = new List<string>(); for (int q = 0; q < pick.Count; q++) names.Add(MIDNAMES[Mathf.RoundToInt(q * (MIDNAMES.Length - 1f) / Mathf.Max(1, pick.Count - 1))]);
            for (int q = 0; q < pick.Count; q++) stops.Add(MkStop(pick[q] - 1, names[q], "West Croydon", false));
            stops.Add(MkStop(K, "West Croydon", "Wimbledon", true));                                   // nK+X → nK-1+X
            for (int q = pick.Count - 1; q >= 0; q--) stops.Add(MkStop(2 * K - pick[q], names[q], "Wimbledon", false));
            stops.Add(MkStop(m - 2, "Wimbledon", "West Croydon", true));                              // n0+Y → n1+Y
            stops.Sort((p, q) => p.s.CompareTo(q.s));
            // harita: ızgara ekseni boyunca
            MapLine.Clear(); foreach (var c in cyc) MapLine.Add((Vector2)c * B); MapLine.Add((Vector2)cyc[0] * B);
            MapStops.Clear();
            foreach (var st in stops)
            {
                var axis = st.p - st.side * (RW + 1.3f);
                int f = MapStops.FindIndex(t => t.name == st.name);
                if (f < 0) MapStops.Add((st.name, axis)); else MapStops[f] = (st.name, (MapStops[f].p + axis) / 2);
            }
            return true;
        }

        /// <summary>Güzergahta s'deki nokta ve yön.</summary>
        public Vector2 Pos(float s, out Vector2 dir)
        {
            s = Mod(s, L); int lo = 0, hi = cum.Length - 1;
            while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (cum[mid] <= s) lo = mid; else hi = mid - 1; }
            Vector2 a = P[lo], b = P[(lo + 1) % P.Count]; float l = (b - a).magnitude;
            dir = l > 1e-4f ? (b - a) / l : Vector2.up;
            return a + dir * (s - cum[lo]);
        }

        // =====================================================================
        //  raylar ve duraklar (sabit geometri)
        // =====================================================================
        static readonly Color cRail = Ct.Hex(0x7d828a), cGroove = Ct.Hex(0x2a2c30);

        void BuildRails()
        {
            var g = new Geo();
            float Y(float x, float z) { float b = Net.BrY(x, z); return (b > .25f ? b : 0) + .016f; }
            void Band(Vector2 a, Vector2 b, float off, float w, Color c)
            {
                var f = (b - a); float l = f.magnitude; if (l < 1e-3f) return; f /= l; var n = new Vector2(-f.y, f.x);
                Vector2 a0 = a + n * (off + w / 2), a1 = a + n * (off - w / 2), b0 = b + n * (off + w / 2), b1 = b + n * (off - w / 2);
                g.Quad(new Vector3(a0.x, Y(a0.x, a0.y), a0.y), new Vector3(b0.x, Y(b0.x, b0.y), b0.y), new Vector3(b1.x, Y(b1.x, b1.y), b1.y), new Vector3(a1.x, Y(a1.x, a1.y), a1.y), Vector3.up, 0, 0, c);
            }
            for (int q = 0; q < P.Count; q++)
            {
                Vector2 a = P[q], b = P[(q + 1) % P.Count];
                // uzun düz parçaları böl (köprü yüksekliği örneklensin)
                int k = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 8));
                for (int t = 0; t < k; t++)
                {
                    Vector2 u = Vector2.Lerp(a, b, t / (float)k), v = Vector2.Lerp(a, b, (t + 1) / (float)k);
                    foreach (float sd in new[] { -.7175f, .7175f }) { Band(u, v, sd, .13f, cRail); Band(u, v, sd - Mathf.Sign(sd) * .1f, .07f, cGroove); }   // oluk rayın iç yanında
                }
            }
            var go = new GameObject("raylar"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh();
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = CityAssets.Plain; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static readonly Color cLime = Ct.Hex(0x84bd00), cTactile = Ct.Hex(0xe3c12a), cPost = Ct.Hex(0x2d3134), cGlass = Ct.Hex(0x9fc0cc), cRoof = Ct.Hex(0x3a3f44);

        void BuildStops()
        {
            var g = new Geo();
            foreach (var st in stops)
            {
                Vector2 d = st.d, sd = st.side, c = st.p - sd * (RW + 1.3f);   // c: yol ekseninde peron ortası
                // eksen hizalı kutu: u boyunca (d), v enine (sd); v ölçüsü eksenden
                void Bx(float u0, float u1, float v0, float v1, float y0, float y1, Color col)
                {
                    Vector2 p0 = c + d * u0 + sd * v0, p1 = c + d * u1 + sd * v1;
                    g.Box(Mathf.Min(p0.x, p1.x), y0, Mathf.Min(p0.y, p1.y), Mathf.Max(p0.x, p1.x), y1, Mathf.Max(p0.y, p1.y), col);
                }
                Bx(-15, 15, RW + .05f, RW + .5f, .25f, .27f, cTactile);                        // hissedilir kenar şeridi
                Bx(-15, 15, RW + .5f, RW + .56f, .25f, .27f, Color.white);
                // sundurma: kaldırımın arkasında, 6 m
                float v0 = RW + SW - 1.35f, v1 = RW + SW - .25f;
                Bx(-3, 3, v0 - .15f, v1 + .05f, 2.55f, 2.68f, cRoof);
                Bx(-3, 3, v1 - .06f, v1, .4f, 2.5f, cGlass);
                foreach (float u in new[] { -3f, 3f }) { Bx(u - .05f, u + .05f, v0, v1, .4f, 2.5f, cGlass); Bx(u - .07f, u + .07f, v1 - .1f, v1, .25f, 2.6f, cPost); }
                Bx(-2.2f, 2.2f, v1 - .55f, v1 - .1f, .7f, .78f, Ct.Hex(0x5d4632));                // bank
                Bx(-3, 3, v0 - .15f, v0 - .05f, 2.35f, 2.55f, cLime);                                // saçak bandı (Tramlink yeşili)
                // direk ve Tramlink tabelası (peronun gelen tramvaya bakan başında)
                float up = 12;
                Bx(up - .06f, up + .06f, RW + 1.1f, RW + 1.22f, .25f, 3.3f, cPost);
                var pp = c + d * up + sd * (RW + 1.16f);
                float ry = Mathf.Atan2(-sd.x, -sd.y), rd = Mathf.Atan2(-d.x, -d.y);
                Sign.Make(root, "TRAM", cLime, Color.white, pp.x - d.x * .08f, 2.95f, pp.y - d.y * .08f, rd, 1.3f, .55f, 0);
                Sign.Make(root, st.name, Ct.Hex(0x1b5e20), Color.white, pp.x - d.x * .08f, 2.3f, pp.y - d.y * .08f, rd, 1.9f, .4f, 0);
                // ad tabelası: saçağın altında, yola bakan
                var bp = c + sd * (v0 - .2f);
                Sign.Make(root, st.name, Ct.Hex(0x1b5e20), Color.white, bp.x, 2.05f, bp.y, ry, 3.2f, .4f, 0);
            }
            var go = new GameObject("duraklar"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = g.ToMesh();
            go.AddComponent<MeshRenderer>().sharedMaterial = CityAssets.Plain;
        }

        // =====================================================================
        //  tramvaylar
        // =====================================================================
        static Mesh[] secMesh; static Mesh lightMesh; static Material lightM, leafM, leafGM;
        // kapı boşlukları (gövde yerel z): çift kanatlı kapılar dz ± .7, y .78 … 2.8 (Unity'ye özel: gerçekten açılır)
        static readonly float[] DZ = { -2.3f, 2.3f };
        const float DH = .7f, DY0 = .78f, DY1 = 2.8f, BX = 1.32f;
        static List<(float, float)> Segs(float a, float b)
        {
            var r = new List<(float, float)>(); float z = a;
            foreach (float dz in DZ) { if (dz - DH > z) r.Add((z, dz - DH)); z = dz + DH; }
            if (b > z) r.Add((z, b)); return r;
        }
        /// <summary>Gövde içi boş kabuk: yan duvarlar ince levhalar, kapı boşlukları açık; içeride zemin, tavan, iç duvar ve
        /// pencereler, koltuklar, direkler (kapı açılınca dışarıdan görünür).</summary>
        static Mesh SectionMesh(int k)
        {
            if (secMesh == null) secMesh = new Mesh[3];
            if (secMesh[k]) return secMesh[k];
            var U = new Geo(); Color W = Ct.Hex(0xf1f2ef), GL = Ct.Hex(0x1d2630), SK = Ct.Hex(0x2b2d30), RF = Ct.Hex(0xc4c8cc);
            Color wall = Ct.Hex(0xe3e6e4), seat = Ct.Hex(0x2c3a6b), sbase = Ct.Hex(0x50565c), pole = Ct.Hex(0x9ccc2a), floor = Ct.Hex(0x4a4f55);
            void bx(float x0, float y0, float z0, float x1, float y1, float z1, Color c) => U.Box(x0, y0, z0, x1, y1, z1, c);
            void sb(int sd, float a, float b, float y0, float y1, float z0, float z1, Color c) => bx(sd > 0 ? a : -b, y0, z0, sd > 0 ? b : -a, y1, z1, c);   // yan levha (|x| a…b)
            bx(-1.25f, .32f, -5, 1.25f, .75f, 5, SK);                                   // etek
            bx(-BX, 3.15f, -5, BX, 3.25f, 5, W);                                        // çatı
            bx(-1.2f, 3.25f, -4.9f, 1.2f, 3.42f, 4.9f, RF);
            foreach (int e in new[] { -1, 1 }) bx(-BX, .75f, e > 0 ? 4.96f : -5, BX, 3.15f, e > 0 ? 5 : -4.96f, W);   // uç duvarlar (dış)
            bx(-1.28f, .7f, -4.96f, 1.28f, DY0, 4.96f, floor);                            // zemin
            U.Quad(new Vector3(-1.28f, 3.1f, -4.96f), new Vector3(1.28f, 3.1f, -4.96f), new Vector3(1.28f, 3.1f, 4.96f), new Vector3(-1.28f, 3.1f, 4.96f), Vector3.down, 0, 0, wall);   // tavan
            foreach (int sd in new[] { -1, 1 })
            {
                foreach (var (z0, z1) in Segs(-5, 5))
                {
                    sb(sd, 1.28f, BX, .75f, 3.15f, z0, z1, W);                              // dış duvar
                    sb(sd, BX, 1.34f, .75f, 1.22f, z0, z1, cLime);                          // yeşil kuşak
                    sb(sd, 1.18f, 1.28f, DY0, 1.45f, z0, z1, wall); sb(sd, 1.18f, 1.28f, 2.7f, 3.15f, z0, z1, wall);   // iç duvar
                    sb(sd, 1.24f, 1.28f, 1.45f, 2.7f, z0, z1, GL);                          // pencere (içten)
                }
                foreach (var (z0, z1) in Segs(-4.6f, 4.6f)) sb(sd, BX, 1.345f, 1.45f, 2.7f, z0, z1, GL);   // pencere bandı
                foreach (float dz in DZ)
                {
                    sb(sd, 1.18f, BX, DY1, 3.15f, dz - DH, dz + DH, W);                     // kapı üstü
                    sb(sd, BX, 1.35f, DY1, 2.88f, dz - DH, dz + DH, cLime);                  // kapı üstü yeşil şerit
                    sb(sd, 1.18f, 1.36f, .75f, DY0, dz - DH, dz + DH, Ct.Hex(0xb9a000));    // eşik (sarı)
                    foreach (int e in new[] { -1, 1 }) { float zp = dz + e * (DH + .12f); bx(sd * .95f - .03f, DY0, zp - .03f, sd * .95f + .03f, 3.1f, zp + .03f, pole); }   // kapı yanı direkleri
                }
                foreach (var (z0, z1) in new[] { (-4.85f, -3.15f), (-1.45f, 1.45f), (3.15f, 4.85f) })
                {
                    sb(sd, .78f, 1.18f, 1.12f, 1.24f, z0, z1, seat); sb(sd, 1.06f, 1.18f, 1.24f, 1.95f, z0, z1, seat); sb(sd, .82f, 1.18f, DY0, 1.12f, z0 + .1f, z1 - .1f, sbase);
                }
                bx(sd * .7f - .025f, 2.55f, -4.8f, sd * .7f + .025f, 2.6f, 4.8f, pole);    // tutamak borusu
            }
            if (k == 1)
            {   // orta gövde: körükler ve pantograf
                bx(-1.18f, .8f, 5, 1.18f, 3.1f, 5.5f, Ct.Hex(0x222428)); bx(-1.18f, .8f, -5.5f, 1.18f, 3.1f, -5, Ct.Hex(0x222428));
                bx(-.6f, 3.42f, -.7f, .6f, 3.55f, .7f, SK);
                bx(-.05f, 3.55f, -.05f, .05f, 4.6f, .9f, SK); bx(-.7f, 4.55f, .75f, .7f, 4.65f, .95f, SK);
            }
            else
            {   // uç gövde: kabin (k=0 önde +z, k=2 arkada -z)
                float s = k == 0 ? 1 : -1, zf = 5 * s, zn = 5.45f * s;
                float za = Mathf.Min(zf, zn), zb = Mathf.Max(zf, zn);
                bx(-1.26f, .75f, za, 1.26f, 3.15f, zb, W);
                bx(-1.27f, .75f, za, 1.27f, 1.22f, zb, cLime);
                bx(-1.12f, 1.55f, s > 0 ? zb - .02f : za - .02f, 1.12f, 3f, s > 0 ? zb + .02f : za + .02f, GL);
                bx(-1.2f, .32f, za, 1.2f, .75f, zb, SK);
                bx(-.7f, 3.15f, za, .7f, 3.4f, zb, GL);                                         // hat tabelası yeri
            }
            foreach (float z in new[] { -3.2f, 3.2f }) bx(-1.05f, .12f, z - 1, 1.05f, .45f, z + 1, SK);   // boji
            return secMesh[k] = U.ToMesh();
        }

        Car MakeSection(int k, int no, Unit T)
        {
            Car.InitMats();
            var c = new Car { kind = "tram", st = CarKind.All["bus"], bl = true, tram = true, ai = true, max = VMAX, g = new GameObject($"Tramvay {no}.{k}") };
            c.g.transform.SetParent(root, false);
            var body = new GameObject("govde"); body.transform.SetParent(c.g.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = SectionMesh(k); body.AddComponent<MeshRenderer>().sharedMaterial = CityAssets.Plain;
            c.body = body.transform;
            if (k == 0) foreach (float lx in new[] { -.85f, .85f }) Person.Bx(c.g.transform, .34f, .16f, .06f, Car.head, lx, 1.4f, 5.47f);
            if (k == 2) foreach (float lx in new[] { -.85f, .85f }) Person.Bx(c.g.transform, .34f, .16f, .06f, Car.tail, lx, 1.4f, -5.47f);
            // tavan lambaları (ışıksız malzeme) ve kayar kapı kanatları
            if (!lightMesh)
            {
                var lg = new Geo(); foreach (float x in new[] { -.45f, .45f }) lg.Quad(new Vector3(x - .1f, 3.09f, -4.7f), new Vector3(x + .1f, 3.09f, -4.7f), new Vector3(x + .1f, 3.09f, 4.7f), new Vector3(x - .1f, 3.09f, 4.7f), Vector3.down, 0, 0, Color.white);
                lightMesh = lg.ToMesh(); lightM = Sign.Unlit(Ct.Hex(0xfff6dc)); leafM = CityAssets.Mat(Ct.Hex(0x3c464c)); leafGM = CityAssets.Mat(Ct.Hex(0x1d2630));
            }
            var lo = new GameObject("lamba"); lo.transform.SetParent(c.g.transform, false);
            lo.AddComponent<MeshFilter>().sharedMesh = lightMesh; var lr = lo.AddComponent<MeshRenderer>(); lr.sharedMaterial = lightM; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (int sd in new[] { -1, 1 }) foreach (float dz in DZ) foreach (int lf in new[] { -1, 1 })
                    {
                        var m = new GameObject("kapi").transform; m.SetParent(c.g.transform, false); m.localPosition = new Vector3(sd * 1.355f, (DY0 + DY1) / 2, -(dz + lf * DH / 2));
                        Person.Bx(m, .05f, DY1 - DY0, DH, leafM, 0, 0, 0); Person.Bx(m, .06f, 1.15f, DH - .2f, leafGM, 0, .3f, 0);
                        T.leaves.Add((m, k, sd, dz, lf));
                    }
            return c;
        }

        void BuildTrams()
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(L / 700), 3, 9);
            for (int u = 0; u < n; u++)
            {
                var T = new Unit { s = Mod(u * L / n + 40, L) };
                T.si = NextStop(T.s);
                for (int k = 0; k < 3; k++) { T.cars[k] = MakeSection(k, u + 1, T); Cars.Add(T.cars[k]); }
                Place(T); units.Add(T);
            }
        }

        /// <summary>Öndeki gövdenin s'sinden sonraki ilk durak (orta gövde perona hizalanınca öndeki s = durak s + SEC).</summary>
        int NextStop(float s)
        {
            int best = 0; float bd = 1e9f;
            for (int q = 0; q < stops.Count; q++) { float d = Mod(StopLead(q) - s, L); if (d < bd) { bd = d; best = q; } }
            return best;
        }
        public float StopLead(int q) => Mod(stops[q].s + SEC, L);

        void Place(Unit T)
        {
            for (int k = 0; k < 3; k++)
            {
                var c = T.cars[k]; var p = Pos(T.s - k * SEC, out var d);
                // gövde ekseni: ön ve arka bojinin güzergah noktaları arası (virajda kirişi izler)
                var f = Pos(T.s - k * SEC + 3.2f, out _); var b = Pos(T.s - k * SEC - 3.2f, out _);
                var ax = f - b; if (ax.sqrMagnitude < 1e-4f) ax = d;
                var m = (f + b) / 2;
                c.x = m.x; c.z = m.y; c.dx = ax.normalized.x; c.dz = ax.normalized.y; c.h = Mathf.Atan2(c.dx, c.dz); c.sp = T.sp;
            }
        }

        bool Ahead(Car c, float x, float z, float len)
        {
            float rx = x - c.x, rz = z - c.z, al = rx * c.dx + rz * c.dz;
            return al > 0 && al < len && Mathf.Abs(rx * c.dz - rz * c.dx) < 2.2f;
        }

        void Update()
        {
            if (!Ready || Hud.Busy) return;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            foreach (var T in units) Step(T, dt);
        }

        void Step(Unit T, float dt)
        {
            if (T.drv) { Drive(T, dt); Place(T); Doors(T, dt); return; }
            bool me = pl && pl.ms == "tram" && pl.tram == T; int ns = stops.Count;
            if (T.dw > 0)
            {
                T.dw -= dt; T.sp = 0;
                if (T.dw <= 0) { T.si = (T.si + 1) % ns; if (me) Hud.Toast("Tramlink · Sonraki durak: " + stops[T.si].name); }
            }
            else if (dt > 0)
            {
                float tgt = StopLead(T.si), ds = Mod(tgt - T.s, L);
                float v = Mathf.Min(VMAX, Mathf.Sqrt(2 * DEC * Mathf.Max(0, ds - .3f)));
                // virajlar: ön gövde yaya girmeden yavaşla, son gövde çıkana dek yavaş kal
                foreach (var (sq, vq) in slow)
                {
                    float dq = Mod(sq - T.s, L);
                    if (dq > L - (2 * SEC + 12)) v = Mathf.Min(v, vq);
                    else if (dq < 45) v = Mathf.Min(v, Mathf.Sqrt(vq * vq + 2 * DEC * dq));
                }
                var lead = T.Lead; bool bl = false;
                foreach (var o in Cars.all) if (o != T.cars[0] && o != T.cars[1] && o != T.cars[2] && Ahead(lead, o.x, o.z, 9 + T.sp * 1.2f)) { bl = true; break; }
                if (!bl && pl && !pl.inCar && pl.ms == "none" && Ahead(lead, pl.x, pl.z, 12)) bl = true;
                if (T.ghost > 0) { T.ghost -= dt; bl = false; } else if (bl) { if ((T.wait += dt) > 6) { T.ghost = 2.5f; T.wait = 0; } } else T.wait = 0;
                if (bl) v = 0;
                T.sp += Clamp(v - T.sp, -(bl ? 6 : DEC + .6f) * dt, ACC * dt); T.s = Mod(T.s + T.sp * dt, L);
                float d2 = Mod(tgt - T.s, L);
                if ((d2 < .6f || d2 > L - 3) && T.sp < 1)
                {
                    T.s = tgt; T.sp = 0; T.dw = T.dwT = stops[T.si].term ? 20 : 12; T.cur = T.si;
                    if (me) { Hud.Chime(); Hud.Toast("Tramlink · " + stops[T.si].name + (stops[T.si].term ? " · son durak" : "") + " · inmek için E"); }
                }
            }
            Place(T);
            Doors(T, dt);
        }

        // ---------- oyuncu vatmanken (Game/Shift.cs) ----------
        const float CURVEMAX = 7;
        /// <summary>Tramvay virajda mı (gövdelerden biri yayda) ya da gap metre içinde viraj var mı.</summary>
        bool InCurve(Unit T, float gap) { foreach (var (sq, _) in slow) { float dq = Mod(sq - T.s, L); if (dq > L - 2 * SEC || dq < gap) return true; } return false; }
        /// <summary>Bu hızla girilirse savrulacak viraj yaklaşıyor.</summary>
        public bool CurveAhead(Unit T) => T.sp > CURVEMAX && InCurve(T, 10 + (T.sp * T.sp - CURVEMAX * CURVEMAX) / 5);
        /// <summary>40 m içinde ya da altında viraj var (gösterge: hız sınırı).</summary>
        public bool CurveNear(Unit T) => InCurve(T, 40);
        float skidT;   // aynı virajda tek ceza
        /// <summary>Gaz/fren; geri gitmez. Öndeki araca otomatik imdat freni (4 sn takılınca hayalet geçiş). Virajda 25 km/h üstü sarsar.</summary>
        void Drive(Unit T, float dt)
        {
            float iy = GameInput.Move(out _).y;
            if (Shift.doorT > 0) { T.dw = Mathf.Max(.01f, T.dw - dt); T.sp = 0; }   // kalkışı Shift.Depart verir
            else
            {
                T.dw = 0; var lead = T.Lead; bool bl = false;
                foreach (var o in Cars.all) if (o != T.cars[0] && o != T.cars[1] && o != T.cars[2] && Ahead(lead, o.x, o.z, 8.5f + T.sp * T.sp / 16)) { bl = true; break; }
                if (T.ghost > 0) { T.ghost -= dt; bl = false; } else if (bl && T.sp < .1f && iy > 0) { if ((T.wait += dt) > 4) { T.ghost = 2.5f; T.wait = 0; } } else T.wait = 0;
                float a = bl ? -9 : GameInput.Jump ? -6 : iy > .1f ? 2 * iy : iy < -.1f ? 3.5f * iy : -.25f;
                T.sp = Clamp(T.sp + a * dt, 0, 15); T.s = Mod(T.s + T.sp * dt, L);
                bool inC = InCurve(T, 0); if (!inC) skidT = Mathf.Max(0, skidT - dt);
                if (inC && T.sp > CURVEMAX + .5f && skidT <= 0) { skidT = 1.5f; pl.shake = .4f; Shift.Bump("Viraj! Yolcular savruldu"); }
            }
            Hud.Speed = T.sp * 3.6f; Hud.Nitro = -1;
        }

        /// <summary>Kapılar: durduktan .6 sn sonra peron yanındakiler açılır, kalkıştan 1.6 sn önce kapanır.</summary>
        void Doors(Unit T, float dt)
        {
            float open = T.dw > 1.6f && T.dw < T.dwT - .6f ? 1 : 0;
            if (open == 0 && T.door <= 0) return;
            T.door += Clamp(open - T.door, -dt * 1.4f, dt * 1.4f);
            var pp = stops[T.cur].p; int[] osd = new int[3];
            for (int k = 0; k < 3; k++)
            {   // gövdenin yerel +x'i perona mı bakıyor
                var c = T.cars[k]; var tr = c.g.transform; var r = tr.TransformDirection(Vector3.right);
                osd[k] = (r.x * (pp.x - c.x) + -r.z * (pp.y - c.z)) > 0 ? 1 : -1;
            }
            foreach (var (m, k, sd, dz, lf) in T.leaves)
            {
                float o = sd == osd[k] ? T.door : 0; var p = m.localPosition; p.z = -(dz + lf * (DH / 2 + o * (DH - .04f))); m.localPosition = p;
            }
        }

        // =====================================================================
        //  oyuncu için
        // =====================================================================
        /// <summary>(x,z) bir peronda mı (peron boyu ±16 m, kaldırımda).</summary>
        public Stop StopAt(float x, float z)
        {
            foreach (var st in stops)
            {
                var r = new Vector2(x, z) - (st.p - st.side * (RW + 1.3f)); float u = Vector2.Dot(r, st.d), v = Vector2.Dot(r, st.side);
                if (Mathf.Abs(u) < 16 && v > RW - .5f && v < RW + SW + .5f) return st;
            }
            return null;
        }
        /// <summary>Peronda kapısı açık tramvay.</summary>
        public Unit BoardableAt(Stop st)
        {
            if (st == null) return null;
            foreach (var T in units) if (T.dw > 0 && T.door > .6f && stops[T.cur] == st) return T;
            return null;
        }
        public string Eta(Stop st)
        {
            int q = stops.IndexOf(st); float best = 1e9f;
            foreach (var T in units)
            {
                float t = T.dw > 0 && T.cur == q ? 0 : Mod(StopLead(q) - T.s, L) / 8f + Mathf.Max(0, T.dw);
                best = Mathf.Min(best, t);
            }
            return best < 1 ? "kapıda" : "~" + Mathf.RoundToInt(best) + " sn";
        }
        public Stop StopOf(Unit T, bool next) => stops[next ? T.si : T.cur];
    }
}
