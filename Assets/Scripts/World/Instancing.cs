using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: GPU instancing. Aynı eşya (araba, ağaç, lamba, bank, levha, yaprak öbeği…) her blokta yeniden üretilip bloğun mesh'ine gömülmez;
    /// bir kez üretilir (Proto), bloklar yalnız konum/dönüş/ölçek/renk tutar (Set). Her karede blok → 16 m hücre → örnek sırasıyla görüş alanı ve binaların arkası (Occlusion.cs) elenir, uzaklığa
    /// göre ayrıntı düzeyi seçilir. Bütün modeller 32 üçgenlik parçalar halinde tek GPU köşe tamponundadır (CityInst.cginc): görünen parçalar bir listeye yazılır ve malzeme
    /// başına en çok iki çağrıyla (gölgeli / gölgesiz) çizilir; model çeşidi çağrı eklemez. (Graphics.RenderMeshInstanced denendi: her çeşit × geçiş ayrı çağrı, kare 3–4 ms uzuyordu.)
    /// Görüş dışında kalan ama gölgesi içeri düşenler de listeye girer. Yerleştirme kuralları: ChunkManager.Share.cs (var olan eşya), ChunkManager.Scatter.cs (ayrıntılar).
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class Instancing : MonoBehaviour
    {
        /// <summary>Modelin bir malzemesi, bir ayrıntı düzeyi: [d0, d1) metre arasında çizilir. c0/cn: kitaplıktaki ilk parça ve sayısı, mi: malzeme sırası.</summary>
        public struct Part { public Mesh mesh; public Material mat; public float d0, d1; public bool shadow; internal int c0, cn, mi; }
        public sealed class Proto
        {
            public string name; public readonly List<Part> parts = new List<Part>(); internal Part[] arr; public Vector3 c; public float r;   // yerel sınır küresi
            public bool detail; public float far = 1e9f;      // detail: yakında çizilen, uzaklaştıkça seyrelip küçülerek biten ayrıntı
            public List<Col> cols; public List<Spot> spots;
        }
        internal struct Item { public Matrix4x4 m; public Vector4 tint; public Vector3 c; public float r, cut; public Proto p; public int cell; }
        internal struct Cell { public Bounds b; public int a, d, e; }   // [a,d) her zaman, [d,e) ayrıntı
        /// <summary>Bir bloğun yerleşimi.</summary>
        public sealed class Set
        {
            readonly List<Item> raw = new List<Item>(); Item[] it; internal Cell[] cells; internal Bounds b; internal Item[] Items => it;
            public int Count => it?.Length ?? raw.Count;
            public void Add(Proto p, Matrix4x4 m, float scale, Vector4 tint, float cut) => raw.Add(new Item { p = p, m = m, tint = tint, cut = cut, c = m.MultiplyPoint3x4(p.c), r = p.r * scale });
            /// <summary>Koşulu sağlayanları at (kurulum sonunda: içi eşyayla dolan yerdeki ayrıntılar).</summary>
            public void Prune(System.Func<Proto, Vector3, bool> bad) => raw.RemoveAll(i => bad(i.p, new Vector3(i.m.m03, i.m.m13, -i.m.m23)));
            public IEnumerable<(string name, float x, float y, float z, bool detail)> List() { foreach (var i in it) yield return (i.p.name, i.m.m03, i.m.m13, -i.m.m23, i.p.detail); }
            public IEnumerable<(string name, Matrix4x4 m)> Mats() { foreach (var i in it) yield return (i.p.name, i.m); }
            /// <summary>Test (denetim): model, yer matrisi, modelin yerel sınırı.</summary>
            public IEnumerable<(Proto p, Matrix4x4 m, Bounds b)> Audit() { foreach (var i in it) { if (i.p.parts.Count == 0) continue; var b = i.p.parts[0].mesh.bounds; foreach (var q in i.p.parts) b.Encapsulate(q.mesh.bounds); yield return (i.p, i.m, b); } }
            internal void Bake(int ci, int cj)
            {
                for (int k = 0; k < raw.Count; k++) { var i = raw[k]; int a = Mathf.Clamp((int)((i.m.m03 - ci * B) / 16), 0, 3), b = Mathf.Clamp((int)((-i.m.m23 - cj * B) / 16), 0, 3); i.cell = (b * 4 + a) * 2 + (i.p.detail ? 1 : 0); raw[k] = i; }
                raw.Sort((x, y) => x.cell.CompareTo(y.cell)); it = raw.ToArray(); raw.Clear(); raw.TrimExcess(); var L = new List<Cell>(); int n = 0;
                while (n < it.Length)
                {
                    int id = it[n].cell / 2; var c = new Cell { a = n, d = -1 }; c.b = new Bounds(it[n].c, Vector3.zero);
                    for (; n < it.Length && it[n].cell / 2 == id; n++) { if (it[n].p.detail && c.d < 0) c.d = n; c.b.Encapsulate(new Bounds(it[n].c, Vector3.one * (2 * it[n].r))); }
                    c.e = n; if (c.d < 0) c.d = n; if (L.Count == 0) b = c.b; else b.Encapsulate(c.b); L.Add(c);
                }
                cells = L.ToArray(); Dirty = true;
            }
        }
        // GPU'daki düzen: CityInst.cginc
        struct Gpu { public Matrix4x4 m; public Vector4 t; }
        struct Vtx { public Vector3 p, n; public Vector4 c; public Vector2 u0, u1; public float dye; }
        struct Chk { public uint inst, chunk; }
        /// <summary>Bir çizim çağrısının parçaları ve kapladığı hacim.</summary>
        sealed class Draw { public Chk[] a = new Chk[1024]; public int n; public Vector3 lo, hi; public float r; }

        public static Instancing I { get; private set; }
        /// <summary>Test: son karedeki çizim çağrısı, görünen ve yerleşik örnek sayısı, işlemci süresi.</summary>
        public static int Draws, Shown, Total; public static double Ms;
        /// <summary>Test: bu koşula uyan modeller çizilmez; NoSh: gölge atılmaz.</summary>
        public static System.Func<string, bool> Skip; public static bool NoSh; /// <summary>Test (döküm): ayrıntı katmanı kapalı; hesap yapılır ama çizilmez; hiç çalışmaz.</summary>
        public static bool NoDetail, NoDraw, Idle;
        const int TRI = 32, VC = TRI * 3;   // parça başına üçgen ve köşe
        public const float DETAIL = 46;
        /// <summary>Örneklerin katmanı: lamba ve far ışıkları bu katmanı atlar, aynı ışık taban geçişinde hesaplanır (DayNight.ShareLights).</summary>
        public const int UNLITL = 29;
        static readonly List<Proto> protos = new List<Proto>(); static readonly List<Material> mats = new List<Material>(); static readonly List<Vtx> lib = new List<Vtx>(); static readonly Dictionary<Mesh, (int, int)> ranges = new Dictionary<Mesh, (int, int)>();
        static readonly int BASE = Shader.PropertyToID("_InstBase"), INST = Shader.PropertyToID("_Inst"), INSTC = Shader.PropertyToID("_InstC"), INSTV = Shader.PropertyToID("_InstV");
        readonly List<Draw> draws = new List<Draw>(); Gpu[] inst = new Gpu[2048]; Chk[] all = new Chk[16384]; GraphicsBuffer bufI, bufC, bufV; int libN; Mesh unit; MaterialPropertyBlock mpb; Camera cam;
        readonly Plane[] fr = new Plane[6]; readonly Vector4[] fp = new Vector4[5];   // uzak düzlem gerekmez: dünya sisle biter

        void Awake()
        {
            I = this; mpb = new MaterialPropertyBlock(); unit = new Mesh { name = "parça" }; var uv = new Vector2[VC]; var tr = new int[VC]; var up = new Vector3[VC];
            for (int k = 0; k < VC; k++) { tr[k] = k; uv[k].x = k; up[k] = Vector3.up; }
            unit.vertices = new Vector3[VC]; unit.normals = up; unit.colors = new Color[VC]; unit.uv = uv; unit.SetTriangles(tr, 0, false); unit.bounds = new Bounds(Vector3.zero, Vector3.one);   // uv.x: köşe sırası
        }
        void OnDestroy() { bufI?.Dispose(); bufC?.Dispose(); bufV?.Dispose(); bufI = bufC = bufV = null; if (unit) Destroy(unit); }

        // ---------- model kitaplığı ----------
        public static void Register(Proto p)
        {
            if (p.detail) for (int k = 0; k < p.parts.Count; k++) { var q = p.parts[k]; q.shadow = false; p.parts[k] = q; }   // yaprak, ot, çöp: gölgesi seçilmez
            bool any = false; var b = new Bounds(); p.arr = p.parts.ToArray();
            for (int k = 0; k < p.arr.Length; k++)
            {
                ref var q = ref p.arr[k]; if (!any) b = q.mesh.bounds; else b.Encapsulate(q.mesh.bounds); any = true;
                q.mi = mats.IndexOf(q.mat); if (q.mi < 0) { q.mi = mats.Count; mats.Add(q.mat); }
                if (!ranges.TryGetValue(q.mesh, out var g)) ranges[q.mesh] = g = Append(q.mesh); (q.c0, q.cn) = g;
            }
            p.c = b.center; p.r = b.extents.magnitude; protos.Add(p);
        }
        /// <summary>Mesh'i üçgen listesi olarak kitaplığa ekle; son parça sıfır alanlı üçgenlerle dolar.</summary>
        static (int, int) Append(Mesh m)
        {
            var v = m.vertices; var n = m.normals; var c = m.colors; var u0 = m.uv; var u1 = m.uv2; var d = new List<Vector2>(); m.GetUVs(3, d); int c0 = lib.Count / VC;
            foreach (int k in m.triangles) lib.Add(new Vtx { p = v[k], n = n[k], c = c[k], u0 = u0.Length > 0 ? u0[k] : default, u1 = u1.Length > 0 ? u1[k] : default, dye = d.Count > 0 ? d[k].x : 0 });
            while (lib.Count % VC != 0) lib.Add(lib[lib.Count - 1]); return (c0, lib.Count / VC - c0);
        }
        /// <summary>Test: model sayısı, köşe sayısı ve bellek (mesh + GPU kitaplığı).</summary>
        public static (int protos, long verts, long mem) Library()
        {
            long v = 0, m = 0; foreach (var q in ranges.Keys) { v += q.vertexCount; m += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(q); } return (protos.Count, v, m + lib.Count * 60L);
        }

        // ---------- eleme ----------
        // Düzlemsel yansımanın listesi ayrıdır: aynalanmış görüşe giren, yeterince yakın ve iri modeller, daha sade düzeyde, yalnız yansıma kamerasına. Noktayı aynalamak düzlemleri aynalamakla aynıdır.
        int mir; readonly float[] mirY = new float[2]; float mirFar, mirSmall; bool Mir(in Vector3 c, float r) { r += (c - lastO).magnitude * .04f; for (int k = 0; k < mir; k++) if (Side(new Vector3(c.x, mirY[k] - c.y, c.z)) > -r) return true; return false; }
        float Side(in Vector3 c) { float m = 1e9f; for (int k = 0; k < 5; k++) { ref var f = ref fp[k]; float d = f.x * c.x + f.y * c.y + f.z * c.z + f.w; if (d < m) m = d; } return m; }
        /// <summary>c'den e'ye süpürülen küre görüş alanına değiyor mu (e: gölgenin ucu).</summary>
        bool Swept(in Vector3 c, in Vector3 e, float r) { for (int k = 0; k < 5; k++) { ref var f = ref fp[k]; if (f.x * c.x + f.y * c.y + f.z * c.z + f.w < -r && f.x * e.x + f.y * e.y + f.z * e.z + f.w < -r) return false; } return true; }

        // Seçim biraz geniş görüş alanıyla yapılır, kamera belirgin kıpırdayana (ya da en çok KEEP kare) kadar tamponlar olduğu gibi yeniden çizilir: hesap işlemcide kare başına ~0,4 ms tutuyordu.
        const int KEEP = 8; const float WIDE = 3, TURN = .9998f, MOVE = .35f;   // görüş açısına eklenen derece; ~1,1° dönüş; metre
        /// <summary>Blok kuruldu ya da kalktı: seçim yenilenir.</summary>
        public static bool Dirty; int kept; Vector3 lastO, lastF, lastU; float lastFov; readonly List<(int k, int first, int n, Bounds b)> calls = new List<(int, int, int, Bounds)>();
        bool Reuse()
        {
            if (Dirty || Occlusion.On || NoSh || NoDetail || NoDraw || Idle || Skip != null || calls.Count == 0 || ++kept > KEEP) return false; var t = cam.transform;
            return (t.position - lastO).sqrMagnitude < MOVE * MOVE && Vector3.Dot(t.forward, lastF) > TURN && Vector3.Dot(t.up, lastU) > TURN && Mathf.Abs(cam.fieldOfView - lastFov) < .3f;
        }

        void LateUpdate()
        {
            Draws = 0; if (!ChunkManager.I) return; if (!cam) cam = Camera.main; if (!cam || (cam.cullingMask & 1) == 0) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); if (Reuse()) { Issue(); Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; return; }
            Dirty = NoSh || NoDetail || NoDraw || Idle || Skip != null; kept = 0; calls.Clear(); lastO = cam.transform.position; lastF = cam.transform.forward; lastU = cam.transform.up; lastFov = cam.fieldOfView; Shown = Total = 0; while (draws.Count < mats.Count * 3) draws.Add(new Draw()); int ni = 0;
            GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(cam.fieldOfView + WIDE, cam.aspect, cam.nearClipPlane, cam.farClipPlane) * cam.worldToCameraMatrix, fr); for (int k = 0; k < 5; k++) { var n = fr[k].normal; fp[k] = new Vector4(n.x, n.y, n.z, fr[k].distance + MOVE); }
            mir = PlanarReflection.Mirrors(mirY, out mirFar, out mirSmall); float mirLod = PlanarReflection.L.sade;
            // kalite: uzaklıklar ve ayrıntı yoğunluğu birlikte iner
            int q = Gfx.Q; float dk = q == 0 ? .6f : q == 1 ? .8f : q == 2 ? 1 : 1.25f, det = DETAIL * dk, sh = QualitySettings.shadowDistance, dens = q == 0 ? .85f : q == 1 ? .72f : 0; var o = cam.transform.position;
            var sun = PauseMenu.Sun; bool shadows = !NoSh && sun && sun.enabled && sun.shadows != LightShadows.None && sun.intensity > .001f; var ld = sun ? sun.transform.forward : Vector3.down; var ls = ld / Mathf.Max(.22f, -ld.y);   // 1 m yüksekliğin gölge yolu
            Occlusion.Run(cam, ls, shadows, sh); if (Idle) return; if (NoDetail) det = -1;
            foreach (var ch in ChunkManager.I.Chunks)
            {
                var S = ch.ins; if (S == null || S.cells == null || !ch.go.activeSelf) continue; Total += S.Items.Length; if (S.cells.Length == 0) continue; var items = S.Items;
                bool chNear = shadows && S.b.SqrDistance(o) < sh * sh; float sr = S.b.extents.magnitude; bool chM = mir > 0 && S.b.SqrDistance(o) < mirFar * mirFar && Mir(S.b.center, sr), chV = Swept(S.b.center, chNear ? S.b.center + ls * 12 : S.b.center, sr); if (!chV && !chM) continue;
                foreach (var c in S.cells)
                {
                    float cd = Mathf.Sqrt(c.b.SqrDistance(o)), cr = c.b.extents.magnitude; bool cs = shadows && cd < sh; bool cm = chM && cd < mirFar && Mir(c.b.center, cr), cv = chV && Swept(c.b.center, cs ? c.b.center + ls * 12 : c.b.center, cr); if (!cv && !cm) continue;
                    bool hid = Occlusion.Hidden(c.b); if (hid) cm = false; if (hid && (!cs || Occlusion.HiddenShadow(c.b, ls))) continue;   // binaların arkasında
                    bool inside = Side(c.b.center) > cr; int end = cv && cd < det ? c.e : c.d;
                    for (int k = c.a; k < end; k++)
                    {
                        ref var i = ref items[k]; var p = i.p; if (Skip != null && Skip(p.name)) continue; float dx = i.c.x - o.x, dy = i.c.y - o.y, dz = i.c.z - o.z, d2 = dx * dx + dy * dy + dz * dz; if (p.detail && (d2 > det * det || i.cut < dens)) continue;
                        float d = Mathf.Sqrt(d2), fade = 1; if (p.detail) { float lim = Mathf.Min(p.far * dk, det) * i.cut; if (d > lim) continue; fade = Mathf.Min(1, (lim - d) / (lim * .18f)); }
                        bool vis = !hid && cv && (inside || Side(i.c) > -i.r), rf = cm && !p.detail && d < mirFar && i.r > d * mirSmall && Mir(i.c, i.r); if ((vis || rf) && !p.detail && Occlusion.Hidden(i.c, i.r)) vis = rf = false; if (!vis && !rf && (!cs || p.detail || d > sh || !Swept(i.c, i.c + ls * (i.r * 2), i.r) || Occlusion.HiddenShadow(i.c, i.r, ls))) continue;
                        float dl = d / dk; bool drawn = false, sh1 = cv && cs && d <= sh; var pa = p.arr;
                        for (int m = 0; m < pa.Length; m++)
                        {
                            ref var g = ref pa[m]; if (rf && dl * mirLod >= g.d0 && dl * mirLod < g.d1) { Put(draws[g.mi * 3 + 2], i, g, ni); drawn = true; }
                            if (dl < g.d0 || dl >= g.d1 || !vis && !(g.shadow && sh1)) continue; Put(draws[g.mi * 3 + (g.shadow && cs ? 0 : 1)], i, g, ni); drawn = true;
                        }
                        if (!drawn) continue; if (vis) Shown++; if (ni == inst.Length) System.Array.Resize(ref inst, ni * 2); ref var gi = ref inst[ni++]; gi.m = i.m; gi.t = i.tint;
                        if (fade < 1) { ref var mm = ref gi.m; mm.m00 *= fade; mm.m10 *= fade; mm.m20 *= fade; mm.m01 *= fade; mm.m11 *= fade; mm.m21 *= fade; mm.m02 *= fade; mm.m12 *= fade; mm.m22 *= fade; }
                    }
                }
            }
            if (NoDraw) foreach (var l in draws) l.n = 0; else if (ni > 0) Submit(ni); Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        static void Put(Draw w, in Item i, in Part g, int ni)
        {
            if (w.n + g.cn > w.a.Length) System.Array.Resize(ref w.a, Mathf.Max(w.a.Length * 2, w.n + g.cn));
            if (w.n == 0) { w.lo = w.hi = i.c; w.r = i.r; }
            else { if (i.c.x < w.lo.x) w.lo.x = i.c.x; if (i.c.y < w.lo.y) w.lo.y = i.c.y; if (i.c.z < w.lo.z) w.lo.z = i.c.z; if (i.c.x > w.hi.x) w.hi.x = i.c.x; if (i.c.y > w.hi.y) w.hi.y = i.c.y; if (i.c.z > w.hi.z) w.hi.z = i.c.z; if (i.r > w.r) w.r = i.r; }
            for (int z = 0; z < g.cn; z++) { ref var e = ref w.a[w.n++]; e.inst = (uint)ni; e.chunk = (uint)(g.c0 + z); }
        }
        static void Fit<T>(ref GraphicsBuffer b, T[] a, int n, int stride) where T : struct
        {
            if (b == null || b.count < n) { b?.Dispose(); b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(Mathf.Max(n, 1024)), stride); } b.SetData(a, 0, 0, n);
        }
        void Submit(int ni)
        {
            int tot = 0; foreach (var l in draws) tot += l.n; if (tot > all.Length) all = new Chk[Mathf.NextPowerOfTwo(tot)];
            tot = 0; foreach (var l in draws) { System.Array.Copy(l.a, 0, all, tot, l.n); tot += l.n; }
            Fit(ref bufI, inst, ni, 80); Fit(ref bufC, all, tot, 8); if (libN != lib.Count) { libN = lib.Count; Fit(ref bufV, lib.ToArray(), libN, 60); }   // kitaplık yalnız yeni model eklenince yüklenir
            Shader.SetGlobalBuffer(INST, bufI); Shader.SetGlobalBuffer(INSTC, bufC); Shader.SetGlobalBuffer(INSTV, bufV); tot = 0;
            for (int k = 0; k < draws.Count; k++)
            {
                var l = draws[k]; if (l.n == 0) continue; calls.Add((k, tot, l.n, new Bounds((l.lo + l.hi) / 2, l.hi - l.lo + Vector3.one * (2 * l.r)))); tot += l.n; l.n = 0;
            }
            Issue();
        }
        void Issue()
        {
            var rc = mir > 0 ? PlanarReflection.Cam : null; bool due = rc && PlanarReflection.Due;
            foreach (var (k, first, n, b) in calls)
            {
                bool r = k % 3 == 2; if (r && !due) continue;   // yansıma bu karede yenilenmiyor
                mpb.SetFloat(BASE, first); var rp = new RenderParams(mats[k / 3]) { camera = r ? rc : rc ? cam : null, layer = UNLITL, matProps = mpb, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off,
                    worldBounds = b, shadowCastingMode = k % 3 == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off };
                Graphics.RenderMeshPrimitives(rp, unit, 0, n); Draws++;
            }
        }
    }
}
