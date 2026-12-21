using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Thames teleferiği (Unity'ye özel; sehir.html'de yok): Greenwich yarımadası (blok 20,9) ↔ Royal Docks (blok 22,6).
    /// Terminal binaları ChunkManager.Extra.cs'deki ek yapı bloklarıyla kurulur (BuildTerminal); kablo, nehirdeki kule ve
    /// kabinler burada, her zaman yüklü. Kabinler tek bir döngüde sürekli döner; istasyonda yavaşlar (ayrılabilir kavrama gibi),
    /// bullwheel'in etrafından dönüp karşı perondan çıkar. Biniş: terminalde, kalkış peronunda kabin varken E.
    /// Yerel düzen: W0/W1 bullwheel merkezleri, U = W0→W1, N = yanal. Gidiş hattı +N, dönüş −N tarafında.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class CableCar : MonoBehaviour
    {
        public static CableCar I { get; private set; }
        public const float FARE = 8, GAP = 3, HS = 3.95f, HT = 46, PL = 14, TR = 6, SLOW = 1.2f, MID = 3.5f, FAST = 7, FLOOR = 3.52f;
        const int NCAB = 14;
        public static readonly string[] NAMES = { "Greenwich Peninsula", "Royal Docks" };
        public static readonly (int i, int j)[] BLK = { (20, 9), (22, 6) };
        /// <summary>Terminal blokları ayrıldıysa (ChunkManager.RegisterExtras).</summary>
        public static bool Ready;
        public static Vector2 U, N, W0, W1; public static float D, TowerD;
        static bool laid;

        /// <summary>Düzeni (bir kez) hesapla: bullwheel'ler blok merkezinden 7 m geride, kule nehrin ortasında.</summary>
        public static void Layout()
        {
            if (laid) return; laid = true;
            Vector2 a = new Vector2(BLK[0].i * B + B / 2, BLK[0].j * B + B / 2), b = new Vector2(BLK[1].i * B + B / 2, BLK[1].j * B + B / 2);
            U = (b - a).normalized; N = new Vector2(-U.y, U.x);
            W0 = a - U * 7; W1 = b + U * 7; D = (W1 - W0).magnitude;
            float f = -1, l = -1;
            for (float d = 0; d <= D; d += 1) { var p = W0 + U * d; if (Wet(p.x, p.y)) { if (f < 0) f = d; l = d; } }
            TowerD = f >= 0 ? (f + l) / 2 : D / 2;
        }

        /// <summary>Taşıyıcı halatın yüksekliği (d: W0'dan eksen boyunca). İstasyonda HS, kuleye doğru sarkık yükselir.</summary>
        public static float CableY(float d)
        {
            const float E = PL + TR;
            if (d <= E || d >= D - E) return HS;
            float a0 = d < TowerD ? E : D - E, len = Mathf.Abs(TowerD - a0), q = Mathf.Abs(d - a0) / len;
            return Mathf.Lerp(HS, HT, q) - .05f * len * 4 * q * (1 - q);
        }

        // ---------- döngü: yay uzunluğu s → konum ----------
        static float LT => 2 * D + 2 * Mathf.PI * GAP;
        /// <summary>Döngüde s'deki kavrama noktası (x,z), eksen konumu d, gidiş yönü.</summary>
        public static void Pose(float s, out Vector2 p, out float d, out Vector2 dir)
        {
            float arc = Mathf.PI * GAP;
            s = Mathf.Repeat(s, LT);
            if (s < D) { d = s; p = W0 + U * d + N * GAP; dir = U; return; }
            s -= D;
            if (s < arc) { float a = s / GAP; p = W1 + (N * Mathf.Cos(a) + U * Mathf.Sin(a)) * GAP; dir = -N * Mathf.Sin(a) + U * Mathf.Cos(a); d = D; return; }
            s -= arc;
            if (s < D) { d = D - s; p = W0 + U * d - N * GAP; dir = -U; return; }
            s -= D;
            { float a = s / GAP; p = W0 + (-N * Mathf.Cos(a) - U * Mathf.Sin(a)) * GAP; dir = N * Mathf.Sin(a) - U * Mathf.Cos(a); d = 0; }
        }
        static float Speed(float s)
        {
            s = Mathf.Repeat(s, LT);
            float d;
            if (s < D) d = s; else if (s < D + Mathf.PI * GAP) return SLOW; else if (s < 2 * D + Mathf.PI * GAP) d = 2 * D + Mathf.PI * GAP - s; else return SLOW;
            float e = Mathf.Min(d, D - d);
            return e < PL ? SLOW : e < PL + TR ? MID : FAST;
        }
        // biniş/iniş pencereleri (yay uzunluğu): terminal 0 = W0, 1 = W1
        static float BoardS(int t) => t == 0 ? 3 : D + Mathf.PI * GAP + 3;
        static float AlightS(int t) => t == 1 ? D - 7 : 2 * D + Mathf.PI * GAP - 7;
        const float BOARDW = 8;

        // zaman tablosu: s → kabinin oraya varış zamanı (döngü başından)
        const float STEP = .25f;
        float[] tab; float Tc, T;
        float TimeAt(float s) { s = Mathf.Repeat(s, LT); int k = Mathf.Min((int)(s / STEP), tab.Length - 2); float f = (s - k * STEP) / STEP; return Mathf.Lerp(tab[k], tab[k + 1], f); }
        float SAt(float t)
        {
            t = Mathf.Repeat(t, Tc); int lo = 0, hi = tab.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (tab[m] <= t) lo = m; else hi = m; }
            float f = (t - tab[lo]) / Mathf.Max(1e-5f, tab[hi] - tab[lo]); return (lo + f) * STEP;
        }

        // ---------- kabinler ----------
        class Cab { public Transform g; public float s; }
        readonly List<Cab> cabs = new List<Cab>();
        PlayerController pl;
        int rideFrom = -1;

        void Awake() { I = this; }

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            if (!Ready) { Debug.LogWarning("[AsfaltSehir] teleferik kurulmadı: terminal blokları uygun değil"); enabled = false; return; }
            Layout();
            int n = Mathf.CeilToInt(LT / STEP) + 1; tab = new float[n];
            for (int k = 1; k < n; k++) tab[k] = tab[k - 1] + STEP / Speed((k - .5f) * STEP);
            { float kf = LT / STEP; int k0 = Mathf.Min((int)kf, n - 2); Tc = Mathf.Lerp(tab[k0], tab[k0 + 1], kf - k0); }
            BuildStatic();
            var glass = new Material(Shader.Find("Sprites/Default"));
            string[] roofs = { "#1d9bb0", "#e94e3c", "#f4b400", "#3aa655" };
            var meshes = new Dictionary<string, (Mesh, Mesh)>();
            for (int k = 0; k < NCAB; k++)
            {
                string rc = roofs[k % roofs.Length];
                if (!meshes.TryGetValue(rc, out var mm)) meshes[rc] = mm = CabinMesh(Ct.Hex(rc));
                var o = new GameObject("teleferik kabini " + k).transform; o.SetParent(transform, false);
                var b = new GameObject("govde"); b.transform.SetParent(o, false);
                b.AddComponent<MeshFilter>().sharedMesh = mm.Item1; b.AddComponent<MeshRenderer>().sharedMaterial = CityAssets.Plain;
                var gl = new GameObject("cam"); gl.transform.SetParent(o, false);
                gl.AddComponent<MeshFilter>().sharedMesh = mm.Item2; var gr = gl.AddComponent<MeshRenderer>(); gr.sharedMaterial = glass; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                cabs.Add(new Cab { g = o });
            }
            Debug.Log($"[AsfaltSehir] teleferik: {D:F0} m, kule d={TowerD:F0}, tur {Tc:F0} sn, {NCAB} kabin");
        }

        void Update()
        {
            using var _perf = Perf.Cable.Auto();
            float dt = Mathf.Min(.05f, Time.deltaTime); T += dt;
            for (int k = 0; k < cabs.Count; k++)
            {
                var c = cabs[k]; c.s = SAt(T + k * Tc / NCAB);
                Pose(c.s, out var p, out float d, out var dir);
                float sway = Mathf.Sin(T * 1.3f + k) * .6f;
                c.g.SetPositionAndRotation(Ct.W(p.x, CableY(Mathf.Clamp(d, 0, D)), p.y), Ct.Yaw(Mathf.Atan2(dir.x, dir.y)) * Quaternion.Euler(sway, 0, 0));
            }
            if (pl && pl.ms == "cable" && pl.cab >= 0) Ride();
        }

        /// <summary>Binilen kabinle birlikte taşı; varış peronuna gelince indir.</summary>
        void Ride()
        {
            var c = cabs[pl.cab]; var t = c.g;
            var seat = t.TransformPoint(new Vector3(0, -FLOOR + .42f - .8f, .78f));   // arka sıraya oturmuş (Unity yerel z = −şehir z), yüzü gidiş yönüne
            pl.x = seat.x; pl.z = -seat.z; pl.y = seat.y; pl.vy = 0;
            Person.RotX(pl.hero.legL, -1.45f); Person.RotX(pl.hero.legR, -1.45f); Person.RotX(pl.hero.armL, -.45f); Person.RotX(pl.hero.armR, -.45f);
            pl.hero.g.transform.SetPositionAndRotation(seat, t.rotation);
            int dest = 1 - rideFrom; float a = AlightS(dest);
            if (c.s >= a && c.s < a + 6)
            {
                Pose(c.s, out var p, out _, out _);
                float side = dest == 1 ? 1 : -1;   // varış peronu: W1'de +N, W0'da −N
                var q = p + N * side * 2.8f;
                pl.AlightCable(q.x, q.y, Mathf.Atan2(N.x * side, N.y * side), NAMES[dest]);
                rideFrom = -1;
            }
        }

        // ---------- oyuncu tarafı ----------
        /// <summary>Oyuncu bir terminalin içinde mi (0/1) ya da −1.</summary>
        public static int TerminalAt(float x, float z)
        {
            if (!Ready) return -1;
            Layout();
            for (int t = 0; t < 2; t++)
            {
                Vector2 W = t == 0 ? W0 : W1, e = t == 0 ? U : -U, r = new Vector2(x, z) - W;
                float u = Vector2.Dot(r, e), v = Vector2.Dot(r, N);
                if (u > -5.5f && u < 20 && Mathf.Abs(v) < 8) return t;
            }
            return -1;
        }
        /// <summary>t terminalinin kalkış peronunda binilebilecek kabin ya da −1.</summary>
        public int Boardable(int t)
        {
            float s0 = BoardS(t);
            for (int k = 0; k < cabs.Count; k++) { float ds = Mathf.Repeat(cabs[k].s - s0, LT); if (ds < BOARDW) return k; }
            return -1;
        }
        /// <summary>Sonraki kabinin kalkış peronuna gelmesine kalan süre (sn).</summary>
        public int NextIn(int t)
        {
            float best = 1e9f, ts = TimeAt(BoardS(t));
            foreach (var c in cabs) best = Mathf.Min(best, Mathf.Repeat(ts - TimeAt(c.s), Tc));
            return Mathf.Max(1, Mathf.RoundToInt(best));
        }
        public void Board(int k, int from) { rideFrom = from; }
        /// <summary>Yolculukta varışa kalan süre (sn).</summary>
        public int Eta(int k)
        {
            if (rideFrom < 0) return 0;
            return Mathf.Max(0, Mathf.RoundToInt(Mathf.Repeat(TimeAt(AlightS(1 - rideFrom)) - TimeAt(cabs[k].s), Tc)));
        }
        public int RideFrom => rideFrom;
        /// <summary>Kabinin o anki yüksekliği (yerden, m).</summary>
        public float Height(int k) { Pose(cabs[k].s, out _, out float d, out _); return CableY(Mathf.Clamp(d, 0, D)) - FLOOR; }

        // ---------- geometri ----------
        /// <summary>a→b arasında kare kesitli kiriş (yan yüzler dışa bakar).</summary>
        static void Beam(Geo g, Vector3 a, Vector3 b, float r, Color c)
        {
            var ax = (b - a).normalized; var up = Mathf.Abs(ax.y) > .9f ? Vector3.right : Vector3.up;
            var s1 = Vector3.Cross(ax, up).normalized * r; var s2 = Vector3.Cross(ax, s1).normalized * r;
            Vector3[] o = { s1 + s2, s1 - s2, -s1 - s2, -s1 + s2 };
            for (int k = 0; k < 4; k++) { var p = o[k]; var q = o[(k + 1) & 3]; g.QuadAuto(a + q, a + p, b + p, b + q, c); }
        }
        static Vector3 V3(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>Halatlar, bullwheel çevresi ve nehirdeki kule.</summary>
        void BuildStatic()
        {
            var g = new Geo(); Color rope = Ct.Hex(0x2a2d33), white = Ct.Hex(0xf1f3f5), teal = Ct.Hex(0x1d9bb0), conc = Ct.Hex(0xb9b4aa);
            foreach (int sv in new[] { -1, 1 })
            {
                Vector3 prev = default;
                for (float d = 0; d <= D + .01f; d += 2.5f)
                {
                    var cur = V3(W0 + U * d + N * GAP * sv, CableY(d) + .05f);
                    if (d > 0) Beam(g, prev, cur, .08f, rope);
                    prev = cur;
                }
            }
            foreach (var (W, e) in new[] { (W0, -U), (W1, U) })
            {
                Vector3 prev = default;
                for (int k = 0; k <= 12; k++)
                {
                    float a = k * Mathf.PI / 12; var cur = V3(W + (N * Mathf.Cos(a) + e * Mathf.Sin(a)) * GAP, HS + .05f);
                    if (k > 0) Beam(g, prev, cur, .08f, rope); prev = cur;
                }
            }
            // kule: kesonun üstünde A çerçeve, tepede halat makaraları
            var P = W0 + U * TowerD;
            g.Cyl(P.x, -4, P.y, 5.2f, 5, 5.2f, conc, 16);
            g.Cyl(P.x, 1, P.y, 4.2f, .5f, 4.2f, Ct.Hex(0x8f8a80), 16);
            // bacaklar tepede ±0.9'a daralır (kabinler ±GAP'te, gövdeleri 1.9 m içeri girer); halat makaraları tepedeki koldan sarkar
            float top = HT - 2.6f, arm = HT + 1.4f;
            foreach (int sv in new[] { -1, 1 })
                foreach (int su in new[] { -1, 1 })
                    Beam(g, V3(P + N * 6.5f * sv + U * 2.2f * su, 1.5f), V3(P + N * .9f * sv + U * .6f * su, top), .42f, white);
            foreach (float y in new[] { 12f, 23f, 33f })
            {
                float f = (y - 1.5f) / (top - 1.5f), w = Mathf.Lerp(6.5f, .9f, f), du = Mathf.Lerp(2.2f, .6f, f);
                foreach (int su in new[] { -1, 1 }) Beam(g, V3(P - N * w + U * du * su, y), V3(P + N * w + U * du * su, y), .3f, white);
                foreach (int sv in new[] { -1, 1 }) Beam(g, V3(P + N * w * sv - U * du, y), V3(P + N * w * sv + U * du, y), .3f, white);
            }
            Beam(g, V3(P, top - 1), V3(P, arm + .5f), .7f, white);
            Beam(g, V3(P - N * (GAP + 1), arm), V3(P + N * (GAP + 1), arm), .5f, white);
            Beam(g, V3(P - N * (GAP + .9f), arm + .55f), V3(P + N * (GAP + .9f), arm + .55f), .1f, teal);
            foreach (int sv in new[] { -1, 1 })
            {
                Beam(g, V3(P + N * (GAP - .7f) * sv, arm), V3(P + N * (GAP - .7f) * sv, HT - .45f), .16f, white);
                Beam(g, V3(P + N * (GAP - .45f) * sv - U * 2.6f, HT - .45f), V3(P + N * (GAP - .45f) * sv + U * 2.6f, HT - .45f), .28f, rope);
            }
            g.Ball(P.x, arm + 1.3f, P.y, .35f, Ct.Hex(0xd0302a));
            var o = g.ToObject("teleferik halat ve kule", transform, CityAssets.Plain);
            o.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Kabin: kavrama, askı kolu, çatı, beyaz alt gövde, köşe dikmeleri, iki sıra; cam ayrı (yarı saydam).</summary>
        static (Mesh, Mesh) CabinMesh(Color roof)
        {
            var g = new Geo(); var gl = new Geo();
            Color white = Ct.Hex(0xeef1f4), dark = Ct.Hex(0x2a2d33), grey = Ct.Hex(0x8c939c), seat = Ct.Hex(0x4d5866), floor = Ct.Hex(0x6b7280);
            const float X = 1.1f, Zc = 1.1f, Y0 = -FLOOR - .08f, Yw = -2.7f, Yt = -1.62f;
            g.Box(-.28f, -.32f, -.45f, .28f, .18f, .45f, dark);
            g.Box(-.07f, -1.35f, -.07f, .07f, -.32f, .07f, grey);
            g.Box(-X - .06f, -1.48f, -Zc - .06f, X + .06f, -1.3f, Zc + .06f, roof);
            g.Box(-X, Yt, -Zc, X, -1.48f, Zc, white);
            g.Box(-X, Y0, -Zc, X, Y0 + .08f, Zc, floor);
            foreach (int sx in new[] { -1, 1 }) { g.Box(sx > 0 ? X - .06f : -X, Y0, -Zc, sx > 0 ? X : -X + .06f, Yw, Zc, white); g.Box(-X, Y0, sx > 0 ? Zc - .06f : -Zc, X, Yw, sx > 0 ? Zc : -Zc + .06f, white); }
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) g.Box(sx * X - .07f, Yw, sz * Zc - .07f, sx * X + .07f, Yt, sz * Zc + .07f, white);
            foreach (int sz in new[] { -1, 1 }) g.Box(-X + .06f, Y0 + .08f, sz > 0 ? Zc - .5f : -Zc + .06f, X - .06f, Y0 + .5f, sz > 0 ? Zc - .06f : -Zc + .5f, seat);
            // cam: dört yan (yarı saydam, iki yüzlü malzeme)
            Color gc = new Color(.55f, .75f, .85f, .32f);
            float y0 = Yw, y1 = Yt;
            gl.Quad(new Vector3(-X, y0, Zc), new Vector3(X, y0, Zc), new Vector3(X, y1, Zc), new Vector3(-X, y1, Zc), Vector3.forward, 0, 0, gc);
            gl.Quad(new Vector3(X, y0, -Zc), new Vector3(-X, y0, -Zc), new Vector3(-X, y1, -Zc), new Vector3(X, y1, -Zc), Vector3.back, 0, 0, gc);
            gl.Quad(new Vector3(X, y0, Zc), new Vector3(X, y0, -Zc), new Vector3(X, y1, -Zc), new Vector3(X, y1, Zc), Vector3.right, 0, 0, gc);
            gl.Quad(new Vector3(-X, y0, -Zc), new Vector3(-X, y0, Zc), new Vector3(-X, y1, Zc), new Vector3(-X, y1, -Zc), Vector3.left, 0, 0, gc);
            return (g.ToMesh(), gl.ToMesh());
        }

        /// <summary>Terminal binası (ek yapı bloğuna kurulur): açık peron holü, arka duvar, çatı, bullwheel, peron çizgileri, tabelalar.</summary>
        public static void BuildTerminal(int t, Geo S, Transform parent, List<Col> cols)
        {
            Layout();
            Vector2 W = t == 0 ? W0 : W1, e = t == 0 ? U : -U; float a = Mathf.Atan2(-e.y, e.x);
            Vector2 P(float u, float v) => W + e * u + N * v;
            void OB(float u0, float u1, float v0, float v1, float y0, float y1, Color c) { var p = P((u0 + u1) / 2, (v0 + v1) / 2); S.OBox(p.x, p.y, u1 - u0, v1 - v0, a, y0, y1, c); }
            Color white = Ct.Hex(0xeef0f2), pave = Ct.Hex(0xc9ccd1), teal = Ct.Hex(0x1d9bb0), dark = Ct.Hex(0x3a3f46), yel = Ct.Hex(0xe8c21a), glass = Ct.Hex(0x9fc3d6);
            OB(-6, 21, -8, 8, .25f, .3f, pave);
            OB(-6, -5.5f, -8, 8, .25f, 8.2f, white);
            OB(-6.5f, 21.5f, -8.5f, 8.5f, 7, 7.45f, white);
            OB(-6.5f, 21.5f, -8.55f, 8.55f, 6.6f, 7, teal);
            OB(-5.5f, 13, -6, 6, 7.45f, 8.6f, glass);
            foreach (float u in new[] { -5f, 3f, 11f, 19.5f })
                foreach (int sv in new[] { -1, 1 })
                {
                    OB(u - .3f, u + .3f, sv * 7.6f - .3f, sv * 7.6f + .3f, .3f, 6.6f, white);
                    var p = P(u, sv * 7.6f); cols.Add(Col.Circle(p.x, p.y, .45f, 6.6f));
                }
            { var p = P(-5.75f, 0); cols.Add(Col.OBB(p.x, p.y, .25f, 8, a, 8.2f)); }
            // bullwheel ve tavandan askısı
            S.Cyl(W.x, HS + .25f, W.y, GAP + .35f, .35f, GAP + .35f, dark, 20);
            S.Cyl(W.x, HS + .6f, W.y, .3f, 7 - HS - .6f, .3f, dark, 8);
            // peron kenarı çizgileri (kabinlerin iki yanında)
            foreach (int sv in new[] { -1, 1 }) foreach (float off in new[] { GAP - 1.6f, GAP + 1.6f })
                    OB(0, PL, sv * off - .1f, sv * off + .1f, .3f, .32f, yel);
            // tabelalar: arka duvarda istasyon adı, yan dikmelerde kalkış / varış
            string me = NAMES[t], other = NAMES[1 - t];
            int dep = t == 0 ? 1 : -1;   // kalkış peronu tarafı (N işareti)
            { var p = P(-5.45f, 0); Sign.Make(parent, "CABLE CAR · " + me, teal, Color.white, p.x, 5.2f, p.y, Mathf.Atan2(e.x, e.y), 9, 1.1f, 0); }
            { var p = P(3, dep * 7.95f); Sign.Make(parent, "Cable Car → " + other, teal, Color.white, p.x, 4.2f, p.y, Mathf.Atan2(N.x * dep, N.y * dep), 4.6f, .7f, 0); }
            { var p = P(3, -dep * 7.95f); Sign.Make(parent, "Arrivals · Way out", Ct.Hex(0xffd300), Ct.Hex(0x111111), p.x, 4.2f, p.y, Mathf.Atan2(-N.x * dep, -N.y * dep), 4, .7f, 0); }
        }
    }
}
