using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Metro ve banliyö hatları (JS: LINES, STN, ACC, lpos, latOff, sideFor, mkTrain, nextStation, updateTrains, updHoles).
    /// Hat/istasyon/giriş verisi Tools/bake_landmarks.js ile Resources/Landmarks/MetroData.json'a pişirilir; tüneller, perronlar,
    /// viyadükler ve sokak girişleri Landmarks'ın sabit geometrisinde (yer altı ayrı dosyada, metroya inince yüklenir).
    /// Yer altı nesneleri UL katmanındadır; kamera sokaktayken bu katmanı çizmez.
    /// </summary>
    [DefaultExecutionOrder(9)]
    public class Metro : MonoBehaviour
    {
        public static Metro I { get; private set; }
        /// <summary>Yer altı katmanı (JS: layers 1).</summary>
        public const int UL = 8;
        /// <summary>Hem sokaktan hem yer altından görünen (oyuncu, vagon içi, yer üstü peron kalabalığı).</summary>
        public const int BOTH = 9;
        public const float HALLY = -5, TICKET = 5;

        [System.Serializable] public class XZ { public float x, z; }
        [System.Serializable]
        public class Line
        {
            public string name, css; public int col, body; public float y, r, off, len; public bool loop, over, ground, nr, dlr, poly;
            public XZ dir, perp; public float[] pts;
            [System.NonSerialized] public float[] cum; [System.NonSerialized] public List<int> ids; [System.NonSerialized] public int n;
        }
        [System.Serializable] public class Stn { public string name; public int line; public float s, x, z, y, pc; public XZ dir, inw; }
        [System.Serializable] public class Acc { public int st, side, dn; public XZ sv; public string lbl; public float kx, kz, ex, ez, al, lat, pu, oh, fac; public bool over, bld; }
        [System.Serializable] class Cut { public string k; public float[] r; }
        [System.Serializable] class TrainD { public int li, st, dn; public float lat, t; }
        [System.Serializable] class Data { public float dwell; public Line[] lines; public Stn[] stations; public Acc[] acc; public Cut[] cuts; public float[] piers; public TrainD[] trains; }

        public static Line[] LINES = new Line[0];
        public static Stn[] STN = new Stn[0];
        public static Acc[] ACC = new Acc[0];
        public static float DWELL = 10;
        static readonly Dictionary<(int, int), List<Vector4>> CUTS = new Dictionary<(int, int), List<Vector4>>();
        /// <summary>Viyadük ayakları (x, z, r), 16 m'lik ızgarada (JS: PIERS).</summary>
        public static readonly Dictionary<(int, int), List<Vector3>> PIERS = new Dictionary<(int, int), List<Vector3>>();
        /// <summary>Sokak ortasındaki merdivenler (JS: SIDEW) ve Overground merdivenleri (JS: OVA).</summary>
        public static readonly List<Acc> SIDEW = new List<Acc>(), OVA = new List<Acc>();
        static bool loaded;

        public class Train { public int li, st, dn; public float s, v, t, lat, door; public bool dwell = true; public Transform[] cars; public GameObject[] holes; public List<(Transform m, float dz, float lf)>[] doors; }
        public readonly List<Train> trains = new List<Train>();
        Transform root;

        /// <summary>Veriyi (bir kez) yükler; ChunkManager'ın CUTS sorgusu Metro bileşeninden önce de çalışabilir.</summary>
        public static void Load()
        {
            if (loaded) return; loaded = true;
            var d = JsonUtility.FromJson<Data>(Resources.Load<TextAsset>("Landmarks/MetroData").text);
            LINES = d.lines; STN = d.stations; ACC = d.acc; DWELL = d.dwell;
            for (int li = 0; li < LINES.Length; li++)
            {
                var L = LINES[li]; L.n = L.pts.Length / 2; L.cum = new float[L.n]; float acc = 0;
                for (int k = 1; k < L.n; k++) { acc += Hypot(L.pts[k * 2] - L.pts[k * 2 - 2], L.pts[k * 2 + 1] - L.pts[k * 2 - 1]); L.cum[k] = acc; }
                if (L.dir != null && L.dir.x == 0 && L.dir.z == 0) L.dir = null;
                if (L.perp != null && L.perp.x == 0 && L.perp.z == 0) L.perp = null;
                L.ids = new List<int>();
            }
            for (int i = 0; i < STN.Length; i++) LINES[STN[i].line].ids.Add(i);
            foreach (var L in LINES) L.ids.Sort((p, q) => STN[p].s.CompareTo(STN[q].s));
            foreach (var c in d.cuts)
            {
                var ij = c.k.Split(','); var l = new List<Vector4>();
                for (int k = 0; k < c.r.Length; k += 4) l.Add(new Vector4(c.r[k], c.r[k + 1], c.r[k + 2], c.r[k + 3]));
                CUTS[(int.Parse(ij[0]), int.Parse(ij[1]))] = l;
            }
            for (int k = 0; k < d.piers.Length; k += 3)
            {
                var key = (Mathf.FloorToInt(d.piers[k] / 16), Mathf.FloorToInt(d.piers[k + 1] / 16));
                if (!PIERS.TryGetValue(key, out var l)) PIERS[key] = l = new List<Vector3>();
                l.Add(new Vector3(d.piers[k], d.piers[k + 1], d.piers[k + 2]));
            }
            foreach (var A in ACC) { if (A.over) OVA.Add(A); else if (!A.bld) SIDEW.Add(A); }
            trainData = d.trains;
        }
        static TrainD[] trainData;

        /// <summary>Bloğun istasyon kesikleri ya da null. JS: SCUT.get(key).</summary>
        public static List<Vector4> CutsAt(int i, int j) { Load(); return CUTS.TryGetValue((i, j), out var l) ? l : null; }

        void Awake()
        {
            I = this; Load();
            root = new GameObject("Trenler").transform; root.SetParent(transform, false);
            foreach (var t in trainData) trains.Add(MkTrain(t.li, t.st, t.dn, t.lat, t.t));
            Debug.Log($"[AsfaltSehir] metro: {LINES.Length} hat, {STN.Length} istasyon, {ACC.Length} giriş, {trains.Count} tren");
        }

        // =====================================================================
        //  hat geometrisi
        // =====================================================================
        /// <summary>Hat üzerinde s'deki nokta ve parça indeksi. JS: lpos.</summary>
        public static Vector3 LPos(Line L, float s)
        {
            s = L.loop ? Mod(s, L.len) : Clamp(s, 0, L.len);
            int lo = 0, hi = L.n - 2;
            while (lo < hi) { int m = (lo + hi + 1) >> 1; if (L.cum[m] <= s) lo = m; else hi = m - 1; }
            int k = lo; float sl = L.cum[k + 1] - L.cum[k], f = sl > 0 ? (s - L.cum[k]) / sl : 0;
            return new Vector3(L.pts[k * 2] + (L.pts[k * 2 + 2] - L.pts[k * 2]) * f, L.pts[k * 2 + 1] + (L.pts[k * 2 + 3] - L.pts[k * 2 + 1]) * f, k);
        }
        public static Vector2 LatOff(Line L, float s, float lat)
        {
            if (L.off == 0) return Vector2.zero;
            if (L.perp != null) return new Vector2(L.perp.x * lat * L.off, L.perp.z * lat * L.off);
            Vector3 a = LPos(L, s - 1), b = LPos(L, s + 1); float l = Hypot(b.x - a.x, b.y - a.y); if (l == 0) l = 1;
            return new Vector2(-(b.y - a.y) / l * lat * L.off, (b.x - a.x) / l * lat * L.off);
        }
        public static int SideFor(Line L, int dn)
        {
            if (L.off == 0) return 1; if (L.poly) return dn;
            float dx = L.dir.x * dn, dz = L.dir.z * dn, rx = -dz, rz = dx;   // rightOf
            return (int)Mathf.Sign(rx * L.perp.x + rz * L.perp.z);
        }
        public static bool ServesSide(Train t, Acc A) => LINES[t.li].off == 0 || ((int)Mathf.Sign(t.lat) == A.side && Mathf.Abs(t.lat) > .9f);

        /// <summary>(istasyon, uzaklık) ya da (-1, ...). JS: nextStation.</summary>
        public static (int, float) NextStation(Train t)
        {
            var L = LINES[t.li]; int best = -1; float bd = 1e9f;
            foreach (int i in L.ids) { float d = L.loop ? Mod(STN[i].s - t.s, L.len) : (STN[i].s - t.s) * t.dn; if (d > .01f && d < bd) { bd = d; best = i; } }
            return (best, bd);
        }

        // =====================================================================
        //  trenler
        // =====================================================================
        static Material tbody, tband, door, dark;
        static readonly Dictionary<int, Material> colMat = new Dictionary<int, Material>();
        static Material ColMat(int c) { if (!colMat.TryGetValue(c, out var m)) colMat[c] = m = CityAssets.Mat(Ct.Hex(c)); return m; }
        static readonly Dictionary<int, Mesh> carMesh = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> hideMesh = new Dictionary<int, Mesh>();

        // kapı boşlukları (vagon yerel z, yarı genişlik, alt/üst y) — kanatlar dz ± .46, .92 genişlik; y -1.4 … .9
        static readonly float[] DOORZ = { -3f, 3f };
        const float DHW = .92f, DY0 = -1.4f, DY1 = .9f;
        static Mesh liteLight; static Material liteLightM;
        /// <summary>[a, b] aralığının kapı boşlukları dışındaki parçaları.</summary>
        static List<(float, float)> CarSegs(float a, float b)
        {
            var r = new List<(float, float)>(); float z = a;
            foreach (float dz in DOORZ) { if (dz - DHW > z) r.Add((z, dz - DHW)); z = dz + DHW; }
            if (b > z) r.Add((z, b)); return r;
        }
        /// <summary>Yalnız dışa (sd yönüne) bakan yan yüz.</summary>
        static void Side(Geo g, int sd, float x, float z0, float z1, float y0, float y1, Color c)
        {
            if (sd > 0) g.Quad(new Vector3(x, y0, z1), new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), Vector3.right, 0, 0, c);
            else g.Quad(new Vector3(-x, y0, z0), new Vector3(-x, y0, z1), new Vector3(-x, y1, z1), new Vector3(-x, y1, z0), Vector3.left, 0, 0, c);
        }
        /// <summary>Dışarıdan açık kapıdan görünen vagon içi (binilen vagonda gizlenir, yerine tam iç gelir): zemin, tavan,
        /// iç duvar + pencereler, kapı pervazları, uç duvarlar, koltuklar, direkler. Yolcu yok (ucuz kalsın).</summary>
        static void LiteInterior(Geo g)
        {
            float F = IF, Hc = IHc; Color wall = Ct.Hex(0xd9dde2), win = Ct.Hex(0x1d2633), seat = Ct.Hex(0x22346e), sbase = Ct.Hex(0x555c66), pole = Ct.Hex(0xf2c200);
            void bx(float x0, float y0, float z0, float x1, float y1, float z1, Color c) => g.Box(x0, y0, z0, x1, y1, z1, c);
            bx(-1.4f, -1.5f, -6, 1.4f, F, 6, Ct.Hex(0x3d4450));   // zemin (üst yüzü F)
            g.Quad(new Vector3(-1.4f, Hc, -6), new Vector3(1.4f, Hc, -6), new Vector3(1.4f, Hc, 6), new Vector3(-1.4f, Hc, 6), Vector3.down, 0, 0, Ct.Hex(0xeef0f2));   // tavan
            foreach (int sd in new[] { -1, 1 })
            {
                float a = sd > 0 ? 1.3f : -1.4f, b = sd > 0 ? 1.4f : -1.3f;
                foreach (var (z0, z1) in CarSegs(-5.95f, 5.95f))
                {
                    bx(a, F, z0, b, -.35f, z1, wall); bx(a, .8f, z0, b, Hc, z1, wall);
                    bx(sd > 0 ? 1.36f : -1.4f, -.35f, z0, sd > 0 ? 1.4f : -1.36f, .8f, z1, win);   // pencere (karanlık tünel)
                }
                foreach (float dz in DOORZ) bx(a, DY1, dz - DHW, b, Hc, dz + DHW, wall);   // kapı üstü
                foreach (float zc in new[] { -5.2f, -4.2f, -1.6f, -.5f, .5f, 1.6f, 4.2f, 5.2f }) bx(sd > 0 ? 1.28f : -1.36f, -.35f, zc - .08f, sd > 0 ? 1.36f : -1.28f, .8f, zc + .08f, Ct.Hex(0xc9ced5));
                foreach (var (z0, z1) in new[] { (-5.85f, -4.05f), (-1.95f, 1.95f), (4.05f, 5.85f) })
                {
                    float c0 = sd > 0 ? .82f : -1.3f, c1 = sd > 0 ? 1.3f : -.82f;
                    bx(c0, -.98f, z0, c1, -.86f, z1, seat); bx(sd > 0 ? 1.15f : -1.3f, -.86f, z0, sd > 0 ? 1.3f : -1.15f, -.15f, z1, seat); bx(c0, F, z0 + .1f, c1, -.98f, z1 - .1f, sbase);
                }
                foreach (float z in new[] { -4f, -2f, 2f, 4f }) bx(sd * .78f - .035f, F, z - .035f, sd * .78f + .035f, Hc, z + .035f, pole);
                bx(sd * .72f - .03f, 1.02f, -5.7f, sd * .72f + .03f, 1.08f, 5.7f, pole);
            }
            foreach (int e in new[] { -1, 1 }) bx(-1.3f, F, e > 0 ? 5.9f : -5.96f, 1.3f, Hc, e > 0 ? 5.96f : -5.9f, wall);   // uç duvarlar
        }

        /// <summary>Üç vagonlu tren. JS: mkTrain (gövde, pencere bandı, hat rengi şerit, alt şasi, kapı boşlukları ve kanatlar).</summary>
        Train MkTrain(int li, int st0, int dn, float lat, float t0)
        {
            if (!tbody) { tbody = CityAssets.Mat(Ct.Hex(0xeef0f2)); tband = CityAssets.Mat(Ct.Hex(0x1d2633)); door = CityAssets.Mat(Ct.Hex(0x4a5566)); dark = CityAssets.Mat(Ct.Hex(0x1d1d1f)); DayNight.Register(tband, "ntband"); }
            var L = LINES[li];
            if (!carMesh.TryGetValue(li, out var mesh))
            {
                // gövde parçaları tek mesh'te: renkler köşe renginde (malzeme beyaz)
                // gövde içi boş kabuk: yan yüzler yalnız dışa bakar ve kapı boşlukları gerçekten açıktır (Unity'ye özel;
                // JS'de dolu kutu + kapı boşluğunda düz ışık paneli vardı). Kapı açılınca içerisi (kapi boslugu) görünür.
                var g = new Geo(); Color body = Ct.Hex(L.body >= 0 ? L.body : 0xeef0f2), band = Ct.Hex(0x1d2633);
                const float W = 1.4f, H = 1.5f, D = 6, BW = 1.44f, BY0 = -.025f, BY1 = .925f, BD = 5.6f;
                g.Quad(new Vector3(-W, H, D), new Vector3(W, H, D), new Vector3(W, H, -D), new Vector3(-W, H, -D), Vector3.up, 0, 0, body);   // çatı
                foreach (int e in new[] { -1, 1 })   // uç yüzler
                {
                    float z = e * D;
                    if (e > 0) g.Quad(new Vector3(-W, -H, z), new Vector3(W, -H, z), new Vector3(W, H, z), new Vector3(-W, H, z), Vector3.forward, 0, 0, body);
                    else g.Quad(new Vector3(W, -H, z), new Vector3(-W, -H, z), new Vector3(-W, H, z), new Vector3(W, H, z), Vector3.back, 0, 0, body);
                }
                foreach (int sd in new[] { -1, 1 })
                {
                    foreach (var (z0, z1) in CarSegs(-D, D)) Side(g, sd, W, z0, z1, -H, H, body);
                    foreach (float dz in DOORZ) { Side(g, sd, W, dz - DHW, dz + DHW, -H, DY0, body); Side(g, sd, W, dz - DHW, dz + DHW, DY1, H, body); }
                    // pencere bandı (dışa taşan, kapı boşluklarında kesik) ve taşan kısmın üst/alt kenarları
                    foreach (var (z0, z1) in CarSegs(-BD, BD))
                    {
                        Side(g, sd, BW, z0, z1, BY0, BY1, band);
                        float a = sd > 0 ? W : -BW, b = sd > 0 ? BW : -W;
                        g.Quad(new Vector3(a, BY1, z1), new Vector3(b, BY1, z1), new Vector3(b, BY1, z0), new Vector3(a, BY1, z0), Vector3.up, 0, 0, band);
                        g.Quad(new Vector3(a, BY0, z0), new Vector3(b, BY0, z0), new Vector3(b, BY0, z1), new Vector3(a, BY0, z1), Vector3.down, 0, 0, band);
                        foreach (float z in new[] { z0, z1 })
                        {
                            bool f = z == z1; var n = f ? Vector3.forward : Vector3.back;
                            if (f) g.Quad(new Vector3(a, BY0, z), new Vector3(b, BY0, z), new Vector3(b, BY1, z), new Vector3(a, BY1, z), n, 0, 0, band);
                            else g.Quad(new Vector3(b, BY0, z), new Vector3(a, BY0, z), new Vector3(a, BY1, z), new Vector3(b, BY1, z), n, 0, 0, band);
                        }
                    }
                }
                mesh = carMesh[li] = g.ToMesh();
            }
            if (!hideMesh.TryGetValue(li, out var holeMesh))
            {
                // binilen vagonda gizlenenler (JS: children[2], children[3] ve M.hole): hat renkli şerit ve alt şasi vagonun
                // tüm genişliğinde kutular, içeriden zemin gibi görünürler; kapı boşluğu ışığı da iç kapıları örter
                // Unity'ye özel: kapı boşluğundaki düz ışık paneli yerine dışarıdan görünen hafif vagon içi
                var g = new Geo();
                void hb(float w, float h, float d, float y, Color c, float x = 0, float z = 0) => g.Box(x - w / 2, y - h / 2, z - d / 2, x + w / 2, y + h / 2, z + d / 2, c);
                Color lc = Ct.Hex(L.col);
                foreach (int sd in new[] { -1, 1 }) foreach (var (z0, z1) in CarSegs(-6.02f, 6.02f)) g.Box(sd > 0 ? 1.4f : -1.43f, -.84f, z0, sd > 0 ? 1.43f : -1.4f, -.56f, z1, lc);   // hat rengi şerit
                hb(2.2f, 1, 10.4f, -2, Ct.Hex(0x1d1d1f));   // alt şasi
                LiteInterior(g);
                holeMesh = hideMesh[li] = g.ToMesh();
            }
            var t = new Train { li = li, s = STN[st0].s, t = t0, st = st0, dn = dn, lat = lat, cars = new Transform[3], holes = new GameObject[3], doors = new List<(Transform, float, float)>[3] };
            for (int k = 0; k < 3; k++)
            {
                var car = new GameObject($"{L.name} vagon {k}"); car.transform.SetParent(root, false);
                var go = new GameObject("govde"); go.transform.SetParent(car.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = CityAssets.Plain;
                var ho = new GameObject("kapi boslugu"); ho.transform.SetParent(car.transform, false);
                ho.AddComponent<MeshFilter>().sharedMesh = holeMesh; var hr = ho.AddComponent<MeshRenderer>(); hr.sharedMaterial = CityAssets.Plain; t.holes[k] = ho;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!liteLight) { var lg = new Geo(); foreach (float x in new[] { -.6f, .6f }) lg.Quad(new Vector3(x + .11f, IHc - .01f, 5.7f), new Vector3(x - .11f, IHc - .01f, 5.7f), new Vector3(x - .11f, IHc - .01f, -5.7f), new Vector3(x + .11f, IHc - .01f, -5.7f), Vector3.down, 0, 0, Color.white); liteLight = lg.ToMesh(); liteLightM = Sign.Unlit(Ct.Hex(0xfff6dc)); }
                var lo = new GameObject("isik"); lo.transform.SetParent(ho.transform, false);
                lo.AddComponent<MeshFilter>().sharedMesh = liteLight; var lr = lo.AddComponent<MeshRenderer>(); lr.sharedMaterial = liteLightM; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                t.doors[k] = new List<(Transform, float, float)>();
                foreach (int sd in new[] { -1, 1 }) foreach (float dz in new[] { -3f, 3f }) foreach (int lf in new[] { -1, 1 })
                            t.doors[k].Add((Person.Bx(car.transform, .1f, 2.3f, .92f, door, sd * 1.51f, -.25f, dz + lf * .46f), dz, lf));
                // JS: yer üstü hatlar iki katmanda (sokaktan ve perondan görünür), yer altı yalnız katman 1
                if (!L.over) foreach (var tr in car.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = UL;
                t.cars[k] = car.transform;
            }
            return t;
        }

        /// <summary>JS: updateTrains (anons/çan aşama 6b'de).</summary>
        void UpdateTrains(float dt)
        {
            foreach (var t in trains)
            {
                var L = LINES[t.li];
                if (t.dwell) { if ((t.t -= dt) <= 0) t.dwell = false; }
                else
                {
                    var (ni, ds) = NextStation(t); float vt = Mathf.Max(1.5f, Mathf.Min(22, Mathf.Sqrt(2 * 2.4f * ds)));
                    t.v = Mathf.Min(t.v + 3 * dt, vt);
                    if (t.v * dt >= ds - .05f)
                    {
                        t.s = STN[ni].s; t.v = 0; t.dwell = true; t.t = DWELL; t.st = ni;
                        if (!L.loop && NextStation(t).Item1 < 0) t.dn = -t.dn;
                        OnArrive?.Invoke(t, ni);
                    }
                    else t.s = L.loop ? Mod(t.s + t.v * t.dn * dt, L.len) : t.s + t.v * t.dn * dt;
                    if (L.off != 0) t.lat += Clamp(SideFor(L, t.dn) - t.lat, -dt * .3f, dt * .3f);
                }
                float open = t.dwell && t.t > 1.4f && t.t < DWELL - .8f ? 1 : 0;
                t.door += Clamp(open - t.door, -dt * 1.6f, dt * 1.6f);
                for (int k = 0; k < 3; k++)
                {
                    foreach (var (m, dz, lf) in t.doors[k]) { var p = m.localPosition; p.z = -(dz + lf * (.46f + t.door * .9f)); m.localPosition = p; }
                    if (tInt && tInt.transform.parent == t.cars[k]) foreach (var (m, dz, lf) in intDoors) { var p = m.localPosition; p.z = -(dz + lf * (.46f + t.door * .9f)); m.localPosition = p; }
                    float sc = t.s - (k - 1) * 12.8f * t.dn; Vector3 a = LPos(L, sc + 5.5f * t.dn), b = LPos(L, sc - 5.5f * t.dn); var o = LatOff(L, sc, t.lat);
                    t.cars[k].SetPositionAndRotation(Ct.W((a.x + b.x) / 2 + o.x, L.y + 1.6f, (a.y + b.y) / 2 + o.y), Ct.Yaw(Mathf.Atan2(a.x - b.x, a.y - b.y)));
                }
            }
        }
        /// <summary>Tren istasyona vardı (tren, istasyon). Aşama 6b: perondaysan çan ve anons.</summary>
        public System.Action<Train, int> OnArrive;

        // =====================================================================
        //  sokaktaki merdiven ağızları: zemin shader'ı bu dikdörtgenleri deler (JS: HOLE, updHoles)
        // =====================================================================
        readonly Vector4[] holeA = new Vector4[12], holeB = new Vector4[12];
        readonly List<(float d, Acc A)> near = new List<(float, Acc)>();
        PlayerController pl;
        public float Eta(int a)
        {
            var A = ACC[a]; var st = STN[A.st]; float best = 1e9f;
            foreach (var t in trains)
            {
                if (t.li != st.line) continue; var L = LINES[t.li]; float ds;
                if (L.loop) ds = Mod(st.s - t.s, L.len);
                else { float U(float s, int dn) => dn > 0 ? s : 2 * L.len - s; int dnA = A.side == SideFor(L, 1) ? 1 : -1; ds = Mod(U(st.s, dnA) - U(t.s, t.dn), 2 * L.len); }
                if (ds < 1) continue; float e = ds / 14 + Mathf.Floor(ds / 330) * DWELL + (t.dwell ? t.t : 0); if (e < best) best = e;
            }
            return Mathf.Max(1, JsRound(best));
        }

        void UpdHoles()
        {
            near.Clear();
            if (pl && pl.ms == "none")
                foreach (var A in ACC) { if (A.over) continue; float d = Mathf.Abs(A.kx - pl.x) + Mathf.Abs(A.kz - pl.z); if (d < 300) near.Add((d, A)); }
            near.Sort((p, q) => p.d.CompareTo(q.d));
            for (int k = 0; k < 12; k++)
            {
                if (k >= near.Count) { holeA[k] = Vector4.zero; holeB[k] = Vector4.zero; continue; }
                var A = near[k].A; var D = STN[A.st].dir;
                holeA[k] = new Vector4(A.kx, A.kz, D.x, D.z); holeB[k] = new Vector4(A.bld ? 5.225f : 2.1f, 1.35f, A.bld ? -3.125f : 0, 0);
            }
            Shader.SetGlobalVectorArray("_HoleA", holeA); Shader.SetGlobalVectorArray("_HoleB", holeB);
        }

        void Start() { pl = FindAnyObjectByType<PlayerController>(); }

        public readonly Crowd crowd = new Crowd();
        void Update()
        {
            using var _perf = Perf.Metro.Auto();
            float dt = Mathf.Min(.05f, Time.deltaTime);
            UpdHoles();
            UpdateTrains(dt);
            if (pl)
            {
                if (pl.ms == "ride") { var g = pl.train.cars[1]; var p = g.position; pl.x = p.x; pl.z = -p.z; pl.y = LINES[pl.train.li].y; }  // JS: updateMetro
                crowd.Update(dt, pl.ms, pl.acc, pl.train);
                Prefetch();
            }
        }

        /// <summary>Yer altı geometrisini oyuncu bir metro girişine yaklaşınca (ya da girince) yükle; ilk inişte takılma olmasın.</summary>
        void Prefetch()
        {
            if (ugAsked || !Landmarks.I) return;
            bool want = pl.ms != "none" && pl.ms != "bus" && pl.ms != "cable" && pl.ms != "mus";
            if (!want) foreach (var A in ACC) if (!A.over && Mathf.Abs(A.kx - pl.x) < 40 && Mathf.Abs(A.kz - pl.z) < 40) { want = true; break; }
            if (!want && Interiors.Home != null && (CityMath.Hypot(pl.x - Interiors.Home.door.x, pl.z - Interiors.Home.door.z) < 40 || CityMath.Hypot(pl.x - Interiors.Cine.door.x, pl.z - Interiors.Cine.door.z) < 40)) want = true;
            if (want) { ugAsked = true; Landmarks.I.LoadUnderground(); }
        }
        bool ugAsked;

        // =====================================================================
        //  ortam: sokak / yer altı (JS: cam.layers.set, scene.background = ugBg, sis 22–170, güneş kapalı)
        // =====================================================================
        int envMode = -1; float envAmb = -1; Light sun; float sunI;
        /// <summary>Son uygulanan ortam (-1 henüz yok = sokak). DayNight sokakta gök/ışığı kendisi yönetir.</summary>
        public int EnvMode => envMode;
        Color fogC, ambS, ambE, ambG; float fogN, fogF;
        public const int ENV_STREET = 0, ENV_UG = 1, ENV_HOME = 2, ENV_CINE = 3, ENV_MUS = 4;
        /// <summary>mode: sokak / yer altı / ev / sinema; amb: yarım küre ışığı (JS: hemi.intensity — yer altı 1, ev .75, sinema .7 ya da film oynarken salonda .3).</summary>
        public void ApplyEnv(Camera cam, int mode, float amb = 1)
        {
            if (mode == envMode && Mathf.Approximately(amb, envAmb)) return;
            if (envMode < 0) { foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) sun = l; if (sun) sunI = sun.intensity; fogC = RenderSettings.fogColor; fogN = RenderSettings.fogStartDistance; fogF = RenderSettings.fogEndDistance; ambS = RenderSettings.ambientSkyColor; ambE = RenderSettings.ambientEquatorColor; ambG = RenderSettings.ambientGroundColor; bg = cam.backgroundColor; }
            envMode = mode; envAmb = amb;
            if (mode != ENV_STREET)
            {
                bool h = mode != ENV_UG; var bgc = Ct.Hex(mode == ENV_CINE ? 0x0b0a0e : mode == ENV_HOME ? 0x2a2018 : 0x07080b);
                cam.cullingMask = (1 << UL) | (1 << BOTH); cam.backgroundColor = bgc; cam.clearFlags = CameraClearFlags.SolidColor;
                RenderSettings.fogColor = bgc; RenderSettings.fogStartDistance = h ? 60 : 22; RenderSettings.fogEndDistance = h ? 200 : 170;
                float k = amb * .95f;
                RenderSettings.ambientSkyColor = Color.white * k; RenderSettings.ambientEquatorColor = Color.Lerp(Color.white, Ct.Hex(0x8a8580), .5f) * k; RenderSettings.ambientGroundColor = Ct.Hex(0x8a8580) * k;
                if (sun) sun.intensity = 0;
            }
            else
            {
                cam.cullingMask = ~(1 << UL); cam.backgroundColor = bg; cam.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                RenderSettings.fogColor = fogC; RenderSettings.fogStartDistance = fogN; RenderSettings.fogEndDistance = fogF;
                RenderSettings.ambientSkyColor = ambS; RenderSettings.ambientEquatorColor = ambE; RenderSettings.ambientGroundColor = ambG;
                if (sun) sun.intensity = sunI;
            }
        }
        Color bg;

        // =====================================================================
        //  vagonun içi (JS: trainInterior): koltuklar, direkler, pencereler, yolcular, iç sürgülü kapılar
        // =====================================================================
        GameObject tInt; Material stripM;
        public readonly List<Vector2> seats = new List<Vector2>(), stand = new List<Vector2>();
        readonly List<(Transform m, float dz, float lf)> intDoors = new List<(Transform, float, float)>();
        public const float IF = -1.4f, IHc = 1.25f, IX = 1.36f;

        GameObject Interior()
        {
            if (tInt) return tInt;
            tInt = new GameObject("vagon ici"); var gt = tInt.transform;
            var U = new Geo(); float F = IF, Hc = IHc, X = IX; float[] doorZ = { -3, 3 };
            bool inDoor(float z) { foreach (var d in doorZ) if (Mathf.Abs(z - d) < .95f) return true; return false; }
            void bx(float x0, float y0, float z0, float x1, float y1, float z1, int c) => U.Box(x0, y0, z0, x1, y1, z1, Ct.Hex(c));
            bx(-X, F - .06f, -5.95f, X, F, 5.95f, 0x3d4450); bx(-X, Hc, -5.95f, X, Hc + .06f, 5.95f, 0xeef0f2);
            foreach (int sx in new[] { -1, 1 })
            {
                float a = sx > 0 ? X - .05f : -X, b = sx > 0 ? X : -X + .05f;
                for (float z = -5.95f; z < 5.95f; z += .25f) { float z1 = z + .25f; if (inDoor(z + .12f)) continue; bx(a, F, z, b, -.35f, z1, 0xd9dde2); bx(a, .8f, z, b, Hc, z1, 0xd9dde2); }
                foreach (float zc in new[] { -5.2f, -4.2f, -1.6f, -.5f, .5f, 1.6f, 4.2f, 5.2f }) bx(a, -.35f, zc - .08f, b, .8f, zc + .08f, 0xc9ced5);
                foreach (var (z0, z1) in new[] { (-5.85f, -4.05f), (-1.95f, 1.95f), (4.05f, 5.85f) })
                {
                    float c0 = sx > 0 ? .82f : -X + .02f, c1 = sx > 0 ? X - .02f : -.82f;
                    bx(c0, -.98f, z0, c1, -.86f, z1, 0x22346e); bx(sx > 0 ? X - .2f : -X + .05f, -.86f, z0, sx > 0 ? X - .05f : -X + .2f, -.15f, z1, 0x22346e); bx(c0, F, z0 + .1f, c1, -.98f, z1 - .1f, 0x555c66);
                }
            }
            foreach (float z in new[] { -5.95f, 5.89f }) { bx(-X, F, z, -.5f, Hc, z + .06f, 0xd9dde2); bx(.5f, F, z, X, Hc, z + .06f, 0xd9dde2); bx(-.5f, .9f, z, .5f, Hc, z + .06f, 0xd9dde2); }
            U.ToObject("ic", gt, CityAssets.Plain, false);
            var lm = Sign.Unlit(Ct.Hex(0xfff6dc));
            foreach (float x in new[] { -.6f, .6f }) Person.Bx(gt, .22f, .03f, 11.4f, lm, x, Hc - .02f, 0);
            var ym = CityAssets.Mat(Ct.Hex(0xf2c200));
            Transform Pole(float x, float y, float z, float len, bool horiz)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(o.GetComponent<Collider>()); o.GetComponent<MeshRenderer>().sharedMaterial = ym;
                o.transform.SetParent(gt, false); o.transform.localPosition = new Vector3(x, y, -z); o.transform.localScale = new Vector3(.07f, len / 2, .07f);
                if (horiz) o.transform.localRotation = Quaternion.Euler(90, 0, 0); return o.transform;
            }
            foreach (int sx in new[] { -1, 1 }) foreach (float z in new[] { -4f, -2f, 2f, 4f }) Pole(sx * .78f, (Hc + F) / 2, z, Hc - F, false);
            foreach (int sx in new[] { -1, 1 }) Pole(sx * .72f, 1.05f, 0, 11.4f, true);
            stripM = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { color = Color.white };
            foreach (int sx in new[] { -1, 1 }) Person.Bx(gt, .03f, .16f, 11.4f, stripM, sx * (X - .07f), .92f, 0);
            var pass = new[] { (1.05f, -5.2f, true), (1.05f, -.9f, true), (-1.05f, .6f, true), (-1.05f, 4.9f, true), (1.05f, 1.3f, true), (.35f, 3.4f, false), (-.45f, 1.1f, false), (.3f, 4.7f, false) };
            foreach (var (x, z, seat) in pass)
            {
                var p = Person.Make(gt, ChunkManager.Pick(ChunkManager.SHIRT), ChunkManager.Pick(ChunkManager.PANTS), ChunkManager.Pick(ChunkManager.SKIN), ChunkManager.Pick(ChunkManager.HAIR), true);
                p.g.transform.localScale = Vector3.one * .92f;
                if (seat)
                {
                    p.g.transform.localPosition = new Vector3(x, -1.62f, -z); p.g.transform.localRotation = Ct.Yaw(x > 0 ? -Mathf.PI / 2 : Mathf.PI / 2);
                    Person.RotX(p.legL, -1.45f); Person.RotX(p.legR, -1.45f); Person.RotX(p.armL, -.5f); Person.RotX(p.armR, -.5f);
                }
                else { p.g.transform.localPosition = new Vector3(x, F, -z); p.g.transform.localRotation = Ct.Yaw(Random.value * 6.28f); Person.RotX(p.armR, Mathf.PI * .9f); stand.Add(new Vector2(x, z)); }
            }
            foreach (int sx in new[] { -1, 1 })
                foreach (var (z0, z1) in new[] { (-5.85f, -4.05f), (-1.95f, 1.95f), (4.05f, 5.85f) })
                    for (float z = z0 + .3f; z < z1; z += .6f)
                    {
                        bool taken = false; foreach (var (px, pz, st) in pass) if (st && Mathf.Sign(px) == sx && Mathf.Abs(pz - z) < .45f) taken = true;
                        if (!taken) seats.Add(new Vector2(sx * 1.05f, z));
                    }
            var dM = CityAssets.Mat(Ct.Hex(0xc3c8ce)); var gM = CityAssets.Mat(Ct.Hex(0x2a3440)); var rM = CityAssets.Mat(Ct.Hex(0x1a1a1a));
            foreach (int sx in new[] { -1, 1 }) foreach (float dz in doorZ) foreach (int lf in new[] { -1, 1 })
                    {
                        var m = new GameObject("ic kapi").transform; m.SetParent(gt, false); m.localPosition = new Vector3(sx * (X + .03f), (F + Hc) / 2, -(dz + lf * .46f));
                        Person.Bx(m, .05f, Hc - F, .92f, dM, 0, 0, 0); Person.Bx(m, .07f, .95f, .56f, gM, 0, .55f, 0); Person.Bx(m, .08f, Hc - F, .05f, rM, 0, 0, -lf * .44f);
                        intDoors.Add((m, dz, lf));
                    }
            foreach (var o in tInt.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = BOTH;
            foreach (var r in tInt.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return tInt;
        }

        /// <summary>Vagon içini trenin orta vagonuna tak / çıkar (JS: boardTrain / alight).</summary>
        public void AttachInterior(Train t)
        {
            var ti = Interior(); stripM.color = Ct.Hex(LINES[t.li].col);
            ti.transform.SetParent(t.cars[1], false); ti.transform.localPosition = Vector3.zero; ti.transform.localRotation = Quaternion.identity; ti.SetActive(true);
            t.holes[1].SetActive(false);
            foreach (var (m, dz, lf) in intDoors) { var p = m.localPosition; p.z = -(dz + lf * (.46f + t.door * .9f)); m.localPosition = p; }
        }
        public void DetachInterior(Train t)
        {
            if (!tInt) return; t.holes[1].SetActive(true); tInt.SetActive(false); tInt.transform.SetParent(transform, false);
        }
    }
}
