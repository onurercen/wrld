using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace AsfaltSehir
{
    /// <summary>
    /// Sabit dünya geometrisi: Thames rıhtım duvarları ve köprüleri, kıyı yürüyüş yolu ve tüm simge yapılar
    /// (Big Ben, London Eye, Shard, Gherkin, Tower Bridge, stadyumlar, Wembley, Richmond Park geyikleri...).
    /// JS'de bloklardan bağımsız, açılışta bir kez kuruluyor; burada Tools/bake_landmarks.js'in sehir.html'i
    /// gerçek three.js ile çalıştırıp pişirdiği Resources/Landmarks/Landmarks.bytes yükleniyor.
    /// Çarpışmalar JS'deki gibi (metroCols) noktanın 110 m çevresinden verilir.
    /// </summary>
    public class Landmarks : MonoBehaviour
    {

        [System.Serializable] class ColD { public float x0, x1, z0, z1, h, cx, cz, r; }
        [System.Serializable] public class Label { public string name; public float x, z; }
        [System.Serializable] public class Bridge { public string o, name; public float c, a, b; }
        [System.Serializable] class V3 { public float x, y, z; }
        [System.Serializable] class Spr { public float x, y, z, w, h; public int tex, u; public float[] f; public string k; }
        [System.Serializable] class Info { public ColD[] cols; public Label[] labels; public Bridge[] bridges; public V3 eye, cwlight; public Spr[] sprites; public float[] trees; }

        /// <summary>Harita etiketleri (JS: LMLAB); CityMap çizer.</summary>
        public static Label[] Labels = new Label[0];
        /// <summary>Thames köprü tabliyeleri (JS: BRIDGES).</summary>
        public static Bridge[] Bridges = new Bridge[0];

        readonly List<Col> cols = new List<Col>();
        readonly Dictionary<(int, int), List<int>> grid = new Dictionary<(int, int), List<int>>();
        const float CELL = 64, NEAR = 110;
        public static Landmarks I { get; private set; }
        /// <summary>Merkezi verilen karenin içindeki simge yapı kutuları (Atmosphere yükseklik haritası).</summary>
        public void AddRange(float x, float z, float r, List<Col> res) { foreach (var c in cols) if (Mathf.Abs(c.cx - x) < r + c.hw && Mathf.Abs(c.cz - z) < r + c.hd) res.Add(c); }
        Transform eye; GameObject cwLight;
        float eyeAngle;
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        void Awake()
        {
            I = this;
            CityAssets.Init();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var info = JsonUtility.FromJson<Info>(Resources.Load<TextAsset>("Landmarks/LandmarkInfo").text);
            var lab = new List<Label>(info.labels); lab.AddRange(ChunkManager.ExtraLabels); Labels = lab.ToArray(); Bridges = info.bridges;
            foreach (var c in info.cols)
            {
                if (ChunkManager.BakedStep(c.x0, c.z1)) continue;   // merdivenli kaide: blokla kurulur
                var col = c.r > 0 ? Col.Circle(c.cx, c.cz, c.r, c.h) : Col.AABB(c.x0, c.z0, c.x1, c.z1, c.h);
                // JS nearCols kutu merkezine bakar: |merkez - p| < 110
                float mx = (c.x0 + c.x1) / 2, mz = (c.z0 + c.z1) / 2;
                var key = (Mathf.FloorToInt(mx / CELL), Mathf.FloorToInt(mz / CELL));
                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>();
                l.Add(cols.Count); cols.Add(col);
            }

            Transform eyeT = null, cwT = null;
            if (info.eye != null)
            {
                eyeT = new GameObject("London Eye çarkı").transform; eyeT.SetParent(transform, false);
                eyeT.localPosition = Ct.W(info.eye.x, info.eye.y, info.eye.z);
                eye = eyeT;
            }
            if (info.cwlight != null)
            {
                cwT = new GameObject("One Canada Square ışığı").transform; cwT.SetParent(transform, false);
                cwT.localPosition = Ct.W(info.cwlight.x, info.cwlight.y, info.cwlight.z);
                cwLight = cwT.gameObject;
            }

            this.eyeT = eyeT; this.cwT = cwT;
            low.Clear(); var (nObj, nTri) = LoadFile("Landmarks/Landmarks", transform); rp = null; rc = null; rt = null;
            int nTree = BuildTrees(info.trees);
            ugRoot = new GameObject("Yer altı (metro)").transform; ugRoot.SetParent(transform, false);
            int nSpr = 0;
            foreach (var sp in info.sprites) { var par = sp.u == 1 ? ugRoot : transform; if (sp.f != null && sp.f.Length == 2) { if (sp.k == "panel") MkPanel(sp, par); else MkRoundel(sp, par); } else MkSprite(sp, par); nSpr++; }
            Debug.Log($"[AsfaltSehir] simge yapılar: {nObj} nesne, {nTri} üçgen, {nTree} ağaç, {cols.Count} çarpışma, {Labels.Length} etiket, {nSpr} tabela, {sw.ElapsedMilliseconds} ms");
        }

        /// <summary>Simge yapı ağaçları (Unity'ye özel): bake JS'teki G.leaf/G.trunk örneklerini mesh yerine konum olarak verir
        /// (x, y, z, ölçek, yaprak rengi ×5); burada Geo.Tree ile 64 m hücrelerde, iki seviyeli LOD ile kurulur.</summary>
        int BuildTrees(float[] t)
        {
            if (t == null || t.Length < 5) return 0;
            var cells = new Dictionary<(int, int), Geo>();
            var trunk = Ct.Hex(0x6b4a2e);
            for (int k = 0; k + 4 < t.Length; k += 5)
            {
                var key = (Mathf.FloorToInt(t[k] / 64), Mathf.FloorToInt(t[k + 2] / 64));   // blok boyu: LOD geçişi grup merkezine göre
                if (!cells.TryGetValue(key, out var g)) cells[key] = g = new Geo();
                g.Tree(t[k], t[k + 1], t[k + 2], t[k + 3], trunk, Ct.Hex((int)t[k + 4]));
            }
            var root = new GameObject("Simge ağaçları").transform; root.SetParent(transform, false);
            foreach (var kv in cells) kv.Value.ToObjectLod("agac " + kv.Key.Item1 + "," + kv.Key.Item2, root, CityAssets.Tree);
            return t.Length / 5;
        }

        Transform eyeT, cwT, ugRoot;
        bool ugLoaded;
        /// <summary>Tüneller, salonlar, peronlar (JS: katman 1). Yalnız metroya inilince gerekir; ilk çağrıda yüklenir.</summary>
        public void LoadUnderground()
        {
            if (ugLoaded) return; ugLoaded = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var (n, t) = LoadFile("Landmarks/Underground", ugRoot);
            foreach (var tr in ugRoot.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = Metro.UL;
            Interiors.Load(); Cinema.Build(ugRoot);   // sinema perdesi canlı çizilir (pişirilmez)
            Debug.Log($"[AsfaltSehir] yer altı: {n} nesne, {t} üçgen, {sw.ElapsedMilliseconds} ms");
        }

        (int, int) LoadFile(string res, Transform root)
        {
            var bytes = Resources.Load<TextAsset>(res).bytes;
            int nObj = 0, nTri = 0;
            using (var gz = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
            using (var ms = new MemoryStream())
            {
                gz.CopyTo(ms); ms.Position = 0;
                var br = new BinaryReader(ms);
                if (new string(br.ReadChars(4)) != "ASLM" || br.ReadUInt32() != 2) throw new IOException(res + " bozuk ya da eski sürüm");
                uint nb = br.ReadUInt32();
                for (int b = 0; b < nb; b++)
                {
                    string key = Str(br);
                    var k = key.Split('|'); // tür | doku | saydamlık | ışıma | parlak | yüz | polygonOffset | katman
                    bool unlit = k[0] == "U"; int tex = int.Parse(k[1]);
                    float alpha = float.Parse(k[2], System.Globalization.CultureInfo.InvariantCulture);
                    bool dbl = k[5] == "2";
                    var mat = MatFor(unlit, tex, alpha, k[3]);
                    uint nc = br.ReadUInt32();
                    for (int c = 0; c < nc; c++)
                    {
                        string cell = Str(br);
                        var mesh = ReadMesh(br, tex >= 0, dbl, root == transform, out int tris);
                        nTri += tris; if (root == transform && cell != "eye" && cell != "cwlight" && !unlit && alpha >= 1) KeepLow();
                        Transform parent = cell == "eye" ? eyeT : cell == "cwlight" ? cwT : root;
                        var go = new GameObject(cell + " " + (unlit ? "isiksiz" : alpha < 1 ? "saydam" : "duz") + (tex >= 0 ? " doku" + tex : ""));
                        go.transform.SetParent(parent, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = unlit || alpha < 1 ? ShadowCastingMode.Off : ShadowCastingMode.On;
                        go.isStatic = parent == root;
                        if (parent == transform && mr.bounds.max.y < FAR_TALL) { farR.Add(mr); farB.Add(mr.bounds); }
                        nObj++;
                    }
                }
            }
            return (nObj, nTri);
        }

        static Mesh spriteMesh;
        readonly Dictionary<int, Material> sprMats = new Dictionary<int, Material>();
        /// <summary>Kameraya dönük tabela (JS: THREE.Sprite). Boyut her sprite'ın kendi mesh'inde (normal.xy).</summary>
        void MkSprite(Spr sp, Transform parent)
        {
            var m = new Mesh { name = "sprite" };
            m.vertices = new Vector3[4];
            var nn = new Vector3(sp.w, sp.h, 0); m.normals = new[] { nn, nn, nn, nn };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            float e = Mathf.Max(sp.w, sp.h); m.bounds = new Bounds(Vector3.zero, Vector3.one * e);
            if (!sprMats.TryGetValue(sp.tex, out var mt))
                sprMats[sp.tex] = mt = new Material(Shader.Find("AsfaltSehir/CitySprite")) { mainTexture = Resources.Load<Texture2D>("Landmarks/tex_" + sp.tex) };
            var go = new GameObject("tabela"); go.transform.SetParent(parent, false);
            go.transform.localPosition = Ct.W(sp.x, sp.y, sp.z);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mt; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            if (sp.u == 1) go.layer = Metro.UL;
        }

        // ---------- katı roundel (Unity'ye özel; JS'te kameraya dönük sprite) ----------
        static Mesh ringMesh, discMesh;
        readonly Dictionary<int, Material> rndMats = new Dictionary<int, Material>();

        /// <summary>Underground / Overground / DLR (halka + çubuk) ya da National Rail (dolu disk) tabelası: kalınlığı olan,
        /// ışık alan, gölge düşüren, iki yüzü de okunur 3B nesne. Yüzler sprite'ın kendi dokusundan düzlemsel UV ile
        /// boyanır (256 px doku = 1,9 m); yan yüzler halkanın / çubuğun renginden örneklenir. Yön bake'ten (f = şehir x,z).</summary>
        void MkRoundel(Spr sp, Transform parent)
        {
            bool nr = sp.k == "nr";
            var mesh = nr ? (discMesh ??= BuildRoundel(true)) : (ringMesh ??= BuildRoundel(false));
            if (!rndMats.TryGetValue(sp.tex, out var mt))
            {
                rndMats[sp.tex] = mt = new Material(Shader.Find("AsfaltSehir/CityLit")) { mainTexture = Resources.Load<Texture2D>("Landmarks/tex_" + sp.tex) };
                mt.mainTexture.wrapMode = TextureWrapMode.Clamp;
            }
            var go = new GameObject(nr ? "roundel NR" : "roundel"); go.transform.SetParent(parent, false);
            go.transform.localPosition = Ct.W(sp.x, sp.y, sp.z);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(sp.f[0], 0, -sp.f[1]));
            go.transform.localScale = new Vector3(sp.w / 1.9f, sp.h / 1.9f, 1);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mt;
            if (sp.u == 1) go.layer = Metro.UL;
        }

        // ---------- katı isim paneli (Unity'ye özel; JS'te roundel üstündeki 7 × 1,5 m sprite şerit) ----------
        readonly Dictionary<(float, float), Mesh> panelMeshes = new Dictionary<(float, float), Mesh>();

        /// <summary>Hat · durak adı şeridi: 8 cm kalın, iki yüzü de okunur panel, koyu gri çerçeveli. Roundel ile aynı yöne bakar.</summary>
        void MkPanel(Spr sp, Transform parent)
        {
            if (!panelMeshes.TryGetValue((sp.w, sp.h), out var mesh)) panelMeshes[(sp.w, sp.h)] = mesh = BuildPanel(sp.w, sp.h);
            if (!rndMats.TryGetValue(sp.tex, out var mt))
            {
                rndMats[sp.tex] = mt = new Material(Shader.Find("AsfaltSehir/CityLit")) { mainTexture = Resources.Load<Texture2D>("Landmarks/tex_" + sp.tex) };
                mt.mainTexture.wrapMode = TextureWrapMode.Clamp;
            }
            mt.mainTexture.anisoLevel = 8;   // 2048 px yazı eğik bakınca da keskin kalsın
            var go = new GameObject("isim paneli"); go.transform.SetParent(parent, false);
            go.transform.localPosition = Ct.W(sp.x, sp.y, sp.z);
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(sp.f[0], 0, -sp.f[1]));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mt;
            // çerçeve ve askılar: düz renkli (doku yok) ayrı mesh
            panelFrame ??= BuildPanelFrame(sp.w, sp.h);
            var fr = new GameObject("cerceve"); fr.transform.SetParent(go.transform, false);
            fr.AddComponent<MeshFilter>().sharedMesh = panelFrame;
            fr.AddComponent<MeshRenderer>().sharedMaterial = frameMat ??= new Material(Shader.Find("AsfaltSehir/CityLit")) { color = Ct.Hex(0x2b2f36) };
            if (sp.u == 1) { go.layer = Metro.UL; fr.layer = Metro.UL; }
        }
        static Mesh panelFrame; static Material frameMat;

        static Mesh BuildPanel(float w, float h)
        {
            float hw = w / 2, hh = h / 2, d = .04f;
            var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ue)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) { (b, e) = (e, b); (ub, ue) = (ue, ub); }
                int s = P.Count; P.Add(a); P.Add(b); P.Add(c); P.Add(e);
                for (int k = 0; k < 4; k++) N.Add(n);
                U.Add(ua); U.Add(ub); U.Add(uc); U.Add(ue);
                T.Add(s); T.Add(s + 1); T.Add(s + 2); T.Add(s); T.Add(s + 2); T.Add(s + 3);
            }
            const float iu = 1.5f / 2048, iv = 1.5f / 440;   // kenardaki tuval pikselinden içeri (bake: label4, 2048×440)
            // ön yüz (+Z): bakanın sağı -X → u ayna; arka yüz düz
            Quad(new Vector3(-hw, -hh, d), new Vector3(hw, -hh, d), new Vector3(hw, hh, d), new Vector3(-hw, hh, d), Vector3.forward,
                new Vector2(1 - iu, iv), new Vector2(iu, iv), new Vector2(iu, 1 - iv), new Vector2(1 - iu, 1 - iv));
            Quad(new Vector3(-hw, -hh, -d), new Vector3(hw, -hh, -d), new Vector3(hw, hh, -d), new Vector3(-hw, hh, -d), Vector3.back,
                new Vector2(iu, iv), new Vector2(1 - iu, iv), new Vector2(1 - iu, 1 - iv), new Vector2(iu, 1 - iv));
            var e2 = new Vector2(.01f, .5f);   // kenarlar: zemin rengi
            Quad(new Vector3(-hw, hh, d), new Vector3(hw, hh, d), new Vector3(hw, hh, -d), new Vector3(-hw, hh, -d), Vector3.up, e2, e2, e2, e2);
            Quad(new Vector3(-hw, -hh, d), new Vector3(hw, -hh, d), new Vector3(hw, -hh, -d), new Vector3(-hw, -hh, -d), Vector3.down, e2, e2, e2, e2);
            Quad(new Vector3(hw, -hh, d), new Vector3(hw, hh, d), new Vector3(hw, hh, -d), new Vector3(hw, -hh, -d), Vector3.right, e2, e2, e2, e2);
            Quad(new Vector3(-hw, -hh, d), new Vector3(-hw, hh, d), new Vector3(-hw, hh, -d), new Vector3(-hw, -hh, -d), Vector3.left, e2, e2, e2, e2);
            var m = new Mesh { name = "isim paneli" };
            m.SetVertices(P); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0);
            var cols = new Color[P.Count]; for (int k = 0; k < cols.Length; k++) cols[k] = Color.white; m.colors = cols;
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Panelin çevresinde ince koyu çerçeve. (Roundel'in tepesi — panel merkezinin 1,5 − 0,8 m altı — panelin alt
        /// kenarına 10 cm girer: roundel panelin altına takılı görünür, askı gerekmez.)</summary>
        static Mesh BuildPanelFrame(float w, float h)
        {
            var g = new List<(Vector3 a, Vector3 b)>();
            float hw = w / 2, hh = h / 2, t = .05f, d = .05f;
            g.Add((new Vector3(-hw - t, hh, -d), new Vector3(hw + t, hh + t, d)));      // üst
            g.Add((new Vector3(-hw - t, -hh - t, -d), new Vector3(hw + t, -hh, d)));    // alt
            g.Add((new Vector3(-hw - t, -hh, -d), new Vector3(-hw, hh, d)));            // sol
            g.Add((new Vector3(hw, -hh, -d), new Vector3(hw + t, hh, d)));              // sağ
            var P = new List<Vector3>(); var N = new List<Vector3>(); var T = new List<int>();
            foreach (var (a, b) in g)
            {
                Vector3[] n = { Vector3.forward, Vector3.back, Vector3.up, Vector3.down, Vector3.right, Vector3.left };
                foreach (var nn in n)
                {
                    // nn yönündeki yüzün 4 köşesi
                    Vector3 c = (a + b) / 2, e = (b - a) / 2;
                    Vector3 u = nn.x != 0 ? Vector3.up : Vector3.right, v = Vector3.Cross(nn, u);
                    Vector3 Pt(float su, float sv) => c + Vector3.Scale(nn + u * su + v * sv, e);
                    Vector3 p0 = Pt(-1, -1), p1 = Pt(1, -1), p2 = Pt(1, 1), p3 = Pt(-1, 1);
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), nn) < 0) (p1, p3) = (p3, p1);
                    int s = P.Count; P.Add(p0); P.Add(p1); P.Add(p2); P.Add(p3);
                    for (int k = 0; k < 4; k++) N.Add(nn);
                    T.Add(s); T.Add(s + 1); T.Add(s + 2); T.Add(s); T.Add(s + 2); T.Add(s + 3);
                }
            }
            var m = new Mesh { name = "panel cercevesi" };
            m.SetVertices(P); m.SetNormals(N); m.SetTriangles(T, 0);
            var cols = new Color[P.Count]; for (int k = 0; k < cols.Length; k++) cols[k] = Color.white; m.colors = cols;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRoundel(bool disc)
        {
            const float S = 1.9f / 256;   // metre / piksel (JS: 256 px tuval, sprite 1,9 m)
            var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>();
            // yerel: +X sağ, +Y yukarı, +Z ön yüz normali. Ön yüze bakan kişinin sağı -X → ön yüzde u ayna (yazı düz okunur).
            Vector2 Uv(float px, float py, bool front) => new Vector2(.5f + (front ? -px : px) / 256f, .5f + py / 256f);
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) { (b, c) = (c, b); (ub, uc) = (uc, ub); }
                int s = P.Count; P.Add(a); P.Add(b); P.Add(c); N.Add(n); N.Add(n); N.Add(n); U.Add(ua); U.Add(ub); U.Add(uc);
                T.Add(s); T.Add(s + 1); T.Add(s + 2);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            { Tri(a, b, c, n, ua, ub, uc); Tri(a, c, d, n, ua, uc, ud); }
            const int SEG = 64;
            Vector2 Dir(int k) { float a = k * Mathf.PI * 2 / SEG; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

            if (disc)
            {
                // National Rail: beyaz kenarlı kırmızı disk (r 124 px), kalınlık 8 cm
                const float R = 124, d = .04f, ur = 121, side = 118;
                for (int k = 0; k < SEG; k++)
                {
                    Vector2 a = Dir(k), b = Dir(k + 1);
                    foreach (bool fr in new[] { true, false })
                    {
                        float z = fr ? d : -d; var n = new Vector3(0, 0, fr ? 1 : -1);
                        Tri(new Vector3(0, 0, z), new Vector3(a.x * R * S, a.y * R * S, z), new Vector3(b.x * R * S, b.y * R * S, z), n,
                            Uv(0, 0, fr), Uv(a.x * ur, a.y * ur, fr), Uv(b.x * ur, b.y * ur, fr));
                    }
                    var m = (a + b).normalized;
                    Quad(new Vector3(a.x * R * S, a.y * R * S, d), new Vector3(b.x * R * S, b.y * R * S, d), new Vector3(b.x * R * S, b.y * R * S, -d), new Vector3(a.x * R * S, a.y * R * S, -d),
                        new Vector3(m.x, m.y, 0), Uv(a.x * side, a.y * side, true), Uv(b.x * side, b.y * side, true), Uv(b.x * side, b.y * side, true), Uv(a.x * side, a.y * side, true));
                }
            }
            else
            {
                // halka: iç 72 px, dış 108 px, kalınlık 7 cm; UV kenarlardan 3 px içeriden (tuvaldeki yumuşak kenar saydam piksel getirmesin)
                const float R0 = 72, R1 = 108, d = .035f, u0 = 75, u1 = 105;
                for (int k = 0; k < SEG; k++)
                {
                    Vector2 a = Dir(k), b = Dir(k + 1); var m = (a + b).normalized;
                    Vector3 V(Vector2 q, float r, float z) => new Vector3(q.x * r * S, q.y * r * S, z);
                    foreach (bool fr in new[] { true, false })
                    {
                        float z = fr ? d : -d; var n = new Vector3(0, 0, fr ? 1 : -1);
                        Quad(V(a, R0, z), V(a, R1, z), V(b, R1, z), V(b, R0, z), n,
                            Uv(a.x * u0, a.y * u0, fr), Uv(a.x * u1, a.y * u1, fr), Uv(b.x * u1, b.y * u1, fr), Uv(b.x * u0, b.y * u0, fr));
                    }
                    Vector2 so = Uv(m.x * 98, m.y * 98, true), si = Uv(m.x * 80, m.y * 80, true);
                    Quad(V(a, R1, d), V(b, R1, d), V(b, R1, -d), V(a, R1, -d), new Vector3(m.x, m.y, 0), so, so, so, so);
                    Quad(V(a, R0, d), V(b, R0, d), V(b, R0, -d), V(a, R0, -d), new Vector3(-m.x, -m.y, 0), si, si, si, si);
                }
                // çubuk: x 6–250, y 102–154 px (merkez 128) → ±122 × ±26 px, halkadan biraz kalın (11 cm)
                const float HW = 122, HH = 26, db = .055f, uw = 120, uh = 24;
                float hw = HW * S, hh = HH * S;
                foreach (bool fr in new[] { true, false })
                {
                    float z = fr ? db : -db; var n = new Vector3(0, 0, fr ? 1 : -1);
                    Quad(new Vector3(-hw, -hh, z), new Vector3(hw, -hh, z), new Vector3(hw, hh, z), new Vector3(-hw, hh, z), n,
                        Uv(-uw, -uh, fr), Uv(uw, -uh, fr), Uv(uw, uh, fr), Uv(-uw, uh, fr));
                }
                var sb = Uv(uw, uh, true);   // çubuğun mavi köşesi
                Quad(new Vector3(-hw, hh, db), new Vector3(hw, hh, db), new Vector3(hw, hh, -db), new Vector3(-hw, hh, -db), Vector3.up, sb, sb, sb, sb);
                Quad(new Vector3(-hw, -hh, db), new Vector3(hw, -hh, db), new Vector3(hw, -hh, -db), new Vector3(-hw, -hh, -db), Vector3.down, sb, sb, sb, sb);
                Quad(new Vector3(hw, -hh, db), new Vector3(hw, hh, db), new Vector3(hw, hh, -db), new Vector3(hw, -hh, -db), Vector3.right, sb, sb, sb, sb);
                Quad(new Vector3(-hw, -hh, db), new Vector3(-hw, hh, db), new Vector3(-hw, hh, -db), new Vector3(-hw, -hh, -db), Vector3.left, sb, sb, sb, sb);
            }
            var mesh = new Mesh { name = disc ? "roundel NR" : "roundel" };
            mesh.SetVertices(P); mesh.SetNormals(N); mesh.SetUVs(0, U); mesh.SetTriangles(T, 0);
            var cols = new Color[P.Count]; for (int k = 0; k < cols.Length; k++) cols[k] = Color.white; mesh.colors = cols;   // CityLit köşe rengiyle çarpar
            mesh.RecalculateBounds();
            return mesh;
        }

        static string Str(BinaryReader br) { int n = br.ReadUInt16(); return System.Text.Encoding.UTF8.GetString(br.ReadBytes(n)); }

        /// <summary>Three koordinatındaki indeksli mesh'i Unity'ye çevirir: z ters, üçgen sırası ters;
        /// çift yüzlüyse ters normalli köşe kopyaları ve özgün sıralı (Unity'de arka) üçgenler eklenir.</summary>
        // ---------- çim örtüsü için alçak yatay yüzeyler (Foliage): blok başına üçgen + renk ----------
        public struct LowTri { public Vector3 a, b, c; public Color32 col; }
        static readonly Dictionary<(int, int), List<LowTri>> low = new Dictionary<(int, int), List<LowTri>>(); static Vector3[] rp; static Color32[] rc; static int[] rt;
        public static List<LowTri> Low(int i, int j) => low.TryGetValue((i, j), out var l) ? l : null;
        public static bool HasLow(int i, int j) => low.ContainsKey((i, j));
        static void KeepLow()
        {
            for (int k = 0; k < rt.Length; k += 3)
            {
                Vector3 a = rp[rt[k]], b = rp[rt[k + 1]], c = rp[rt[k + 2]]; if (a.y < 0 || a.y > 3.5f || b.y > 3.5f || c.y > 3.5f) continue; var n = Vector3.Cross(b - a, c - a); if (n.y < .7f * n.magnitude || n.y < .02f) continue;
                int i0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x) / City.B), i1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / City.B), j0 = Mathf.FloorToInt(-Mathf.Max(a.z, b.z, c.z) / City.B), j1 = Mathf.FloorToInt(-Mathf.Min(a.z, b.z, c.z) / City.B); if ((i1 - i0) * (j1 - j0) > 400) continue;
                for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++) { if (!low.TryGetValue((i, j), out var l)) low[(i, j)] = l = new List<LowTri>(); l.Add(new LowTri { a = a, b = b, c = c, col = rc[rt[k]] }); }
            }
        }

        static Mesh ReadMesh(BinaryReader br, bool uv, bool dbl, bool lift, out int tris)
        {
            int n = (int)br.ReadUInt32(), vm = dbl ? n * 2 : n;
            var p = new Vector3[vm]; var nr = new Vector3[vm]; var cl = new Color32[vm]; var u = uv ? new Vector2[vm] : null;
            for (int k = 0; k < n; k++) { float x = br.ReadSingle(), y = br.ReadSingle(), z = br.ReadSingle(); p[k] = new Vector3(x, lift ? Thames.Lift(x, y, z) : y, -z); }   // Lift: altı açık köprüler
            for (int k = 0; k < n; k++) { float x = br.ReadSByte() / 127f, y = br.ReadSByte() / 127f, z = br.ReadSByte() / 127f; nr[k] = new Vector3(x, y, -z); }
            for (int k = 0; k < n; k++) cl[k] = new Color32(br.ReadByte(), br.ReadByte(), br.ReadByte(), 255);
            if (uv) for (int k = 0; k < n; k++) u[k] = new Vector2(br.ReadSingle(), br.ReadSingle());
            int m = (int)br.ReadUInt32();
            var t = new int[dbl ? m * 2 : m];
            for (int k = 0; k < m; k += 3) { t[k] = (int)br.ReadUInt32(); int b1 = (int)br.ReadUInt32(), b2 = (int)br.ReadUInt32(); t[k + 1] = b2; t[k + 2] = b1; }
            if (dbl)
            {
                for (int k = 0; k < n; k++) { p[n + k] = p[k]; nr[n + k] = -nr[k]; cl[n + k] = cl[k]; if (uv) u[n + k] = u[k]; }
                for (int k = 0; k < m; k += 3) { t[m + k] = t[k] + n; t[m + k + 1] = t[k + 2] + n; t[m + k + 2] = t[k + 1] + n; }
            }
            tris = t.Length / 3; rp = p; rc = cl; rt = t;
            var mesh = new Mesh { indexFormat = vm > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = p; mesh.normals = nr; mesh.colors32 = cl; if (uv) mesh.uv = u;
            mesh.triangles = t;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>em (bake anahtarı k[3]): "0" yok; "nwall" JS wallMat → CityAssets.Wall (gece pencereleri); "nlamp"/"nclock"/"ntband"
        /// gece yanan → DayNight.Register; onaltılık renk → sürekli ışıma (neon, tabela ışıkları; JS emissive×yoğunluk).</summary>
        Material MatFor(bool unlit, int tex, float alpha, string em)
        {
            string key = (unlit ? "U" : "L") + tex + "|" + alpha + "|" + em;
            if (mats.TryGetValue(key, out var mt)) return mt;
            if (!unlit && em == "nwall") return mats[key] = CityAssets.Wall;
            Texture2D tx = tex >= 0 ? Resources.Load<Texture2D>("Landmarks/tex_" + tex) : null;
            bool glow = !unlit && alpha >= 1 && em != "0" && !string.IsNullOrEmpty(em);
            if (!unlit && alpha >= 1 && tx == null && !glow) mt = CityAssets.LmGround;   // Unity'ye özel: çim/taş ayrıntısı (yalnız alçak yatay yüzeyler)
            else
            {
                mt = new Material(Shader.Find(unlit ? "AsfaltSehir/CityUnlit" : alpha < 1 ? "AsfaltSehir/CityLitAlpha" : "AsfaltSehir/CityLit"));
                mt.color = new Color(1, 1, 1, alpha);
                if (tx != null) mt.mainTexture = tx;
                if (glow)
                {
                    if (em[0] == 'n') DayNight.Register(mt, em);
                    else if (ColorUtility.TryParseHtmlString("#" + em, out var ec)) { mt.SetColor("_Emission", ec); DayNight.Register(mt, "nneon"); }
                }
            }
            mats[key] = mt; return mt;
        }

        /// <summary>Noktanın 110 m çevresindeki simge yapı çarpışmalarını ekler. JS: nearCols'taki metroCols taraması.</summary>
        public void AddNear(float x, float z, List<Col> res)
        {
            int ci = Mathf.FloorToInt(x / CELL), cj = Mathf.FloorToInt(z / CELL), R = Mathf.CeilToInt(NEAR / CELL);
            for (int a = -R; a <= R; a++) for (int b = -R; b <= R; b++)
                    if (grid.TryGetValue((ci + a, cj + b), out var l))
                        foreach (int k in l) { var c = cols[k]; if (Mathf.Abs(c.cx - x) < NEAR && Mathf.Abs(c.cz - z) < NEAR) res.Add(c); }
        }

        // Unity'ye özel: sis bitiminin (≈251 m) ötesindeki alçak simge parçalarını çizme. JS'de gök düz sis rengiydi, oradaki
        // her şey zaten görünmezdi; Unity'nin gradyanlı göğünde yalnız yüksek silüetler (≥ FAR_TALL) anlamlı, onlar kalır.
        const float FAR_TALL = 45;
        readonly List<MeshRenderer> farR = new List<MeshRenderer>(); readonly List<Bounds> farB = new List<Bounds>();
        float farT; public static int FarHidden; Occlusion.Group occ;
        /// <summary>Durağan alçak parçalar (Occlusion.cs).</summary>
        public Occlusion.Group Occ => occ ??= new Occlusion.Group(gameObject, farR.ConvertAll(r => (Renderer)r), false);
        void FarCull()
        {
            var cam = Camera.main; if (!cam) return;
            Vector3 p = cam.transform.position; float lim = City.B * City.CR * .98f + 8, l2 = lim * lim; int hid = 0;
            for (int k = 0; k < farR.Count; k++)
            {
                bool on = farB[k].SqrDistance(p) < l2; if (!on) hid++;
                if (farR[k].enabled != on) farR[k].enabled = on;
            }
            FarHidden = hid;
        }

        void Update()
        {
            using var _perf = Perf.Landmarks.Auto();
            if ((farT -= Time.unscaledDeltaTime) < 0) { farT = .25f; FarCull(); }
            // JS frame: eyeWheel.rotation.z += dt*.025; cwLight.visible = floor(now/700)%2==0
            if (eye) { eyeAngle += Time.deltaTime * .025f; eye.localRotation = Quaternion.Euler(0, 0, eyeAngle * Mathf.Rad2Deg); }
            if (cwLight) cwLight.SetActive(Mathf.FloorToInt(Time.time * 1000 / 700) % 2 == 0);
        }
    }
}
