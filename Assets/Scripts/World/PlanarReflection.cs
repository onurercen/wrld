using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Gerçek düzlemsel yansıma (Unity'ye özel): ana kamera yansıtan düzleme göre aynalanır, sahne o gözden bir kez daha çizilir; malzemeler sonucu
    /// CityPlanar.cginc ile okur. İki yuva vardır:
    ///   SU    Thames ve doklar (y = WY).
    ///   ZEMİN o an ayak altındaki düzlem: müze zemini, ıslak yol/kaldırım (Gfx.Wet) ya da yakındaki gölet.
    ///  • Görüş = ana görüş × ayna matrisi; ayna üçgen yönünü çevirdiği için çizim boyunca GL.invertCulling açıktır.
    ///  • Yakın düzlem yansıtan düzleme yatırılır (oblique): düzlemin altındaki geometri yansımaya karışmaz.
    ///  • Hedef doğrusal HDR'dir, CityPost uygulanmaz. Gök çizilmez (alfa 0): malzeme kendi göğünü (SkyAt) koyar.
    ///  • Su NOREFL katmanındadır, yansıma kamerası onu görmez; çizim boyunca iki yuva da malzemelere kapalıdır (P = 0) ve Render iç içe çağrılmaz (busy):
    ///    yansımanın yansıması oluşmaz.
    ///  • Gölge haritası çizilmez, güneş gölgesi yükseklik haritasından gelir (_ShFar = 0). Ekrana bağlı kovuk karartması kapalıdır.
    /// Düzlem görünmüyorsa (görüş dışı ya da binaların arkası) o yuva çizilmez. Aynı yükseklikteki bütün yüzeyler (Thames + doklar; yol + kaldırım + kapaklar + birikintiler) tek çizimi paylaşır.
    ///  • Maliyet Levels tablosundadır: çözünürlük, saniyedeki yenileme, uzaklıklar. Yenilenmeyen karede doku, çizildiği anın matrisiyle (_PlanarM) okunur; kamera belirgin
    ///    oynadıysa sıra beklenmez. İki yuva aynı kareye denk gelirse biri bir kare bekler.
    /// Sıra: CameraRig'den sonra, Instancing'den (500) önce karar verir; çizim ana kameranın OnPreCull'ındadır.
    /// </summary>
    [DefaultExecutionOrder(450)]
    public sealed class PlanarReflection : MonoBehaviour
    {
        /// <summary>Yansımada görünmeyen katman: su düzlemi ve dikili çim.</summary>
        public const int NOREFL = 4;
        /// <summary>Küçük eşya katmanı (levha yazısı, ufak eşya, parmaklık, yaya): yansımada yalnız Level.ufak metreye kadar çizilir. Ana kamera için sıradan katmandır.</summary>
        public const int SMALL = 10;
        /// <summary>Test anahtarı: kapalıyken malzemeler yaklaşık yansımayla (CityEnv) kalır.</summary>
        public static bool On = true;
        /// <summary>Test: yumuşak açılış beklenmez (tek kare görüntüleri).</summary>
        public static bool Skip;
        /// <summary>Test: son karedeki yansıma çizimlerinin işlemci süresi (ms).</summary>
        public static double Ms;

        // ---------------------------------------------------------------- yüzey ayarları
        /// <summary>k: yansıma gücü · puruz: yansıtan tabakanın pürüzü (0 ayna) · bulanik: pürüzün bulanıklığa etkisi · karisim: düzlemsel yansımanın eski yaklaşık çevreye (CityEnv) üstünlüğü, 0–1.</summary>
        public sealed class Surface { public string ad; public float k, puruz, bulanik, karisim; }
        /// <summary>Sıra CityPlanar.cginc'teki PS_ sabitleriyle aynı. Malzemenin rengi, F0'ı ve metalliği burada değildir: yansıma onların Fresnel'iyle çarpılır.</summary>
        public static readonly Surface[] Surfaces = {
            new Surface { ad = "su",       k = 1,   puruz = 0,    bulanik = 1, karisim = 1 },      // pürüzü dalgadan hesaplanır
            new Surface { ad = "golet",    k = 1,   puruz = .07f, bulanik = 1, karisim = 1 },
            new Surface { ad = "birikinti",k = 1,   puruz = .06f, bulanik = 1, karisim = 1 },
            new Surface { ad = "yol",      k = .9f, puruz = .38f, bulanik = 1, karisim = 1 },      // ıslak asfalt filmi
            new Surface { ad = "kaldirim", k = .8f, puruz = .3f,  bulanik = 1, karisim = 1 },      // ıslak taş
            new Surface { ad = "metal",    k = .9f, puruz = .28f, bulanik = 1, karisim = 1 },      // ıslak rögar, ızgara, kapak
            new Surface { ad = "mermer",   k = 2.2f, puruz = .1f, bulanik = 1, karisim = .9f },    // cilalı taş
            new Surface { ad = "ahsap",    k = 1.8f, puruz = .2f,  bulanik = 1, karisim = .9f },    // cilalı parke
        };
        public const int MARBLE = 6, WOOD = 7;
        public static void Push() { var a = new Vector4[8]; for (int k = 0; k < Surfaces.Length; k++) { var s = Surfaces[k]; a[k] = new Vector4(s.k, s.puruz, s.bulanik, s.karisim); } Shader.SetGlobalVectorArray("_PlanarS", a); }

        // ---------------------------------------------------------------- kalite
        /// <summary>coz: ekranın payı olarak çözünürlük · hz: saniyede en çok yenileme (0 = her kare) · uzak: görüş (m) · ufak: SMALL katmanının uzaklığı (m) · esya: ortak modellerin uzaklığı (m, 0 = yok) · sade: ortak modellerde ayrıntı düzeyi uzaklık çarpanı · lod: LODGroup payı · yuva: aynı anda en çok düzlem.</summary>
        public sealed class Level { public string ad; public float coz, hz, uzak, ufak, esya, sade, lod; public int yuva; }
        public static readonly Level[] Levels = {
            new Level { ad = "Kapalı" },
            new Level { ad = "Düşük",      coz = .2f,  hz = 20, uzak = 180, ufak = 20,  esya = 0,   sade = 2,    lod = .4f, yuva = 1 },
            new Level { ad = "Orta",       coz = .25f, hz = 30, uzak = 262, ufak = 35,  esya = 0,   sade = 2,    lod = .5f, yuva = 1 },
            new Level { ad = "Yüksek",     coz = .5f,  hz = 60, uzak = 262, ufak = 70,  esya = 150, sade = 1.6f, lod = .7f, yuva = 2 },
            new Level { ad = "Çok yüksek", coz = .75f, hz = 0,  uzak = 520, ufak = 160, esya = 300, sade = 1.2f, lod = 1,   yuva = 2 },
        };
        /// <summary>Menü sırası: 0 oyun kalitesine göre (Düşük → kapalı, Orta → Orta…), sonra Levels.</summary>
        public static string Name => Save.yan <= 0 ? "Otomatik (" + L.ad + ")" : L.ad;
        public static Level L => Levels[Save.yan > 0 ? Mathf.Min(Save.yan - 1, Levels.Length - 1) : Gfx.Q == 0 ? 0 : Gfx.Q + 1];
        const float TURN = 2.5f, MOVE = .5f, KEEP = 10;   // bu kadar dönen (derece) ya da yürüyen (m) kamera yenilemeyi bekletmez; kullanılmayan doku bu kadar saniye sonra bırakılır

        // ---------------------------------------------------------------- yuvalar
        sealed class Slot
        {
            public readonly int tex, p, m; public RenderTexture rt; public float k, y, seen = -9, used, at, py; public bool on, due, ok; public Vector3 pos, fwd, up; public float fov;   // at/py/pos/fwd/up/fov: son çizimin anı, düzlemi ve gözü
            public Slot(string t, string q, string v) { tex = Shader.PropertyToID(t); p = Shader.PropertyToID(q); m = Shader.PropertyToID(v); }
            public void Clear() => Shader.SetGlobalVector(p, Vector4.zero);
            public void Free() { ok = false; if (rt) { Shader.SetGlobalTexture(tex, Texture2D.blackTexture); rt.Release(); Destroy(rt); rt = null; } }
        }
        static readonly Slot water = new Slot("_PlanarTex", "_PlanarP", "_PlanarM"), ground = new Slot("_PlanarTexG", "_PlanarPG", "_PlanarMG"); static readonly Slot[] slots = { water, ground };
        public static bool Active => water.on || ground.on;
        /// <summary>Çizilecek düzlemler (Instancing yansıma için ayrı, kısa bir liste seçer). far: en uzak model; small: modelin yarıçapı/uzaklığı bundan küçükse atlanır (yansımada ~3 piksel).</summary>
        public static int Mirrors(float[] y, out float far, out float small) { int n = 0; far = L.esya; small = props ? 3 / Mathf.Max(1, I.cam.pixelHeight * L.coz * .5f * I.cam.projectionMatrix.m11) : 0; if (props) foreach (var s in slots) if (s.on) y[n++] = 2 * s.y; return n; }
        /// <summary>Yansıma kamerası; bu karede çizim var mı.</summary>
        public static Camera Cam => I ? I.rc : null; public static bool Due => water.due || ground.due;
        /// <summary>Test: çizilen yansıma sayısı, karar süresi (ms), doku belleği (bayt); Hold: yenileme durur (eski dokunun hatasını ölçmek için).</summary>
        public static int Renders; public static double DecideMs; public static long Mem { get { long b = 0; foreach (var s in slots) if (s.rt) b += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(s.rt); return b; } } public static bool Hold;
        static PlanarReflection I; static bool props; static float roomY = float.NaN;
        /// <summary>Müze açıkken cilalı zeminin yüksekliği; kapanınca NaN.</summary>
        public static void Room(float y) => roomY = y;

        Camera cam, rc; bool busy; int tick, sig; Level set; readonly float[] cull = new float[32];
        static readonly int AO = Shader.PropertyToID("_CityAOn"), SH = Shader.PropertyToID("_ShFar"), WET = Shader.PropertyToID("_CityWet");

        void Awake() { I = this; Hold = false; cam = GetComponent<Camera>(); roomY = float.NaN; Push(); MakeCam(); foreach (var s in slots) { s.on = false; s.k = 0; s.seen = -9; s.due = s.ok = false; s.Clear(); Shader.SetGlobalTexture(s.tex, Texture2D.blackTexture); } }
        void OnDisable() { foreach (var s in slots) { s.on = s.due = false; s.k = 0; s.Clear(); } Instancing.Dirty = true; }
        void OnDestroy() { if (rc) Destroy(rc.gameObject); foreach (var s in slots) s.Free(); if (I == this) I = null; }

        void LateUpdate()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); bool street = (cam.cullingMask & 1) != 0, room = !street && !float.IsNaN(roomY); float wet = street ? Gfx.WetK : 0; Shader.SetGlobalFloat(WET, wet);
            var lv = L; bool can = On && lv.coz > 0 && ChunkManager.I; float now = Time.unscaledTime, ey = cam.transform.position.y; bool look = tick++ % 3 == 0;
            if (look && can && street) { if (ey > WY + .3f && Seen()) { water.seen = now; water.y = WY; } }
            // zemin yuvası: müze > ıslak sokak > gölet
            if (can && room) { ground.seen = now; ground.y = roomY; }
            else if (can && street && wet > 0) { if (ey > .4f && ey < 60 && Down()) { ground.seen = now; ground.y = 0; } }
            else if (can && street && look && Pond(out float py)) { ground.seen = now; ground.y = py; }
            foreach (var s in slots)
            {
                bool want = can && now - s.seen < .5f && ey > s.y + .3f && (s == water ? street : street || room);   // görünmez olunca yarım saniye daha sürer: kenarda açılıp kapanmasın
                if (lv.yuva < 2 && s == ground && water.on) want = false;
                s.k = !can || Skip ? (want ? 1 : 0) : Mathf.MoveTowards(s.k, want ? 1 : 0, Time.unscaledDeltaTime * 5); s.on = s.k > 0 && ey > s.y + .3f; if (!s.on) s.Clear();
            }
            props = lv.esya > 0; Plan(lv, now); int g = (water.on ? 1 : 0) + (ground.on ? 2 : 0) + (props ? 4 : 0) + (ground.on ? Mathf.RoundToInt(ground.y * 100) * 8 : 0); if (g != sig) { sig = g; Instancing.Dirty = true; }
            DecideMs = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }
        /// <summary>Bu karede hangi yuva yenilenecek; uzun süredir kullanılmayan doku bırakılır.</summary>
        void Plan(Level lv, float now)
        {
            var t = cam.transform; Vector3 o = t.position, f = t.forward, u = t.up; Slot late = null; int n = 0;
            foreach (var s in slots)
            {
                s.due = false; if (!s.on) { s.ok = false; if (s.rt && (lv.coz <= 0 || now - s.used > KEEP)) s.Free(); continue; }
                s.used = now; bool must = !s.ok || s.py != s.y || !s.rt || !s.rt.IsCreated() || !Fits(s.rt, lv) || Mathf.Abs(s.fov - cam.fieldOfView) > 2; if (Hold && !must) continue;
                bool moved = (o - s.pos).sqrMagnitude > MOVE * MOVE || Vector3.Angle(f, s.fwd) > TURN || Vector3.Angle(u, s.up) > TURN;
                if (!must && !moved && lv.hz > 0 && now - s.at < 1 / lv.hz - Time.unscaledDeltaTime * .5f) continue;   // yarım kare pay: 60 karede 30 Hz tam iki karede bir olsun
                s.due = true; n++; if (!must && !moved && lv.hz > 0 && (late == null || s.at > late.at)) late = s;
            }
            if (n > 1 && late != null) late.due = false;   // yük iki kareye dağılır; bekleyen, sonraki karede en eskidir
        }
        bool Fits(RenderTexture r, Level lv) => r.width == Size(cam.pixelWidth, lv) && r.height == Size(cam.pixelHeight, lv);
        static int Size(int px, Level lv) => Mathf.Max(64, Mathf.RoundToInt(px * lv.coz));

        // ---------------------------------------------------------------- görünürlük
        const float STEP = 16; static readonly Dictionary<(int, int), Vector2[]> wets = new Dictionary<(int, int), Vector2[]>(); static readonly List<Vector2> tmp = new List<Vector2>(); readonly Plane[] fr = new Plane[6];
        /// <summary>Bloktaki ıslak noktalar (16 m ara). Su verisi sabittir, bir kez hesaplanır.</summary>
        static Vector2[] Wets(int i, int j)
        {
            if (wets.TryGetValue((i, j), out var w)) return w; tmp.Clear();
            for (float a = STEP / 2; a < B; a += STEP) for (float b = STEP / 2; b < B; b += STEP) if (WetD(i * B + a, j * B + b) < 4) tmp.Add(new Vector2(i * B + a, j * B + b));
            return wets[(i, j)] = tmp.ToArray();
        }
        Vector3 hit; bool Seen()
        {
            var o = cam.transform.position; int ci = Mathf.FloorToInt(o.x / B), cj = Mathf.FloorToInt(-o.z / B); GeometryUtility.CalculateFrustumPlanes(cam, fr);
            if (hit.y < 0 && (hit - o).sqrMagnitude < 4 * B * 4 * B && Inside(hit, STEP) && !Atmosphere.Blocked(o, hit)) return true;   // son görülen nokta genellikle hâlâ görünür
            for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++) foreach (var w in Wets(ci + a, cj + b))
                    {
                        var p = new Vector3(w.x, WY, -w.y); if (Inside(p, STEP) && !Atmosphere.Blocked(o, p)) { hit = p; return true; }
                    }
            hit = Vector3.zero; return false;
        }
        bool Inside(Vector3 p, float r) { for (int f = 0; f < 4; f++) if (fr[f].GetDistanceToPoint(p) < -r) return false; return true; }
        /// <summary>Ekranın alt kenarı ufkun altına bakıyor mu (yukarı bakarken zemin yoktur).</summary>
        bool Down() => Mathf.Asin(Mathf.Clamp(cam.transform.forward.y, -1, 1)) * Mathf.Rad2Deg < cam.fieldOfView * .5f;

        // ---------- göletler: zemin mesh'lerindeki su mavisi yatay yüzeyler (CityGround'daki kural ile aynı) ----------
        struct Pool { public Vector3 c; public float r, y; }
        static readonly Dictionary<(int, int), Pool> pools = new Dictionary<(int, int), Pool>(); static readonly List<Vector3> mv = new List<Vector3>(); static readonly List<Color32> mc = new List<Color32>();
        public static bool Blue(Color32 c) => c.b > c.g * 1.08f && c.b > c.r * 1.3f && c.g > c.r * 1.1f && c.b > 90;
        static Pool Scan(ChunkManager.Chunk ch)
        {
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, y = -1; void Add(Vector3 v) { if (v.y < .02f || v.y > .9f) return; if (v.x < x0) x0 = v.x; if (v.x > x1) x1 = v.x; if (v.z < z0) z0 = v.z; if (v.z > z1) z1 = v.z; if (v.y > y) y = v.y; }
            var t = ch.go.transform.Find("zemin+cati"); if (t) { var m = t.GetComponent<MeshFilter>().sharedMesh; m.GetColors(mc); m.GetVertices(mv); for (int k = 0; k < mc.Count; k++) if (Blue(mc[k])) Add(mv[k]); }
            var low = Landmarks.Low(ch.i, ch.j); if (low != null) foreach (var q in low) if (Blue(q.col)) { Add(q.a); Add(q.b); Add(q.c); }
            float r = Mathf.Max(x1 - x0, z1 - z0) / 2; return y < 0 || r < 1 ? new Pool { y = -1 } : new Pool { c = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2), r = r, y = y };
        }
        /// <summary>Görünen en yakın gölet (90 m içinde). Yeni bloklar kare başına bir tane taranır.</summary>
        bool Pond(out float y)
        {
            y = 0; var o = cam.transform.position; if (o.y > 60) return false; bool did = false; float bd = 90; GeometryUtility.CalculateFrustumPlanes(cam, fr);
            foreach (var ch in ChunkManager.I.Chunks)
            {
                if (Mathf.Abs((ch.i + .5f) * B - o.x) > 130 || Mathf.Abs(-(ch.j + .5f) * B - o.z) > 130) continue;
                if (!pools.TryGetValue((ch.i, ch.j), out var p)) { if (did) continue; pools[(ch.i, ch.j)] = p = Scan(ch); did = true; }
                if (p.y < 0) continue; float d = Mathf.Max(0, Vector3.Distance(o, p.c) - p.r); if (d < bd && Inside(p.c, p.r) && (d < 15 || !Atmosphere.Blocked(o, p.c + Vector3.up))) { bd = d; y = p.y; }
            }
            return bd < 90;
        }

        // ---------------------------------------------------------------- çizim
        void MakeCam()
        {
            var g = new GameObject("Yansıma kamerası"); g.transform.SetParent(transform.parent, false); rc = g.AddComponent<Camera>(); rc.enabled = false; rc.allowMSAA = false; rc.allowHDR = true;
            rc.renderingPath = RenderingPath.Forward; rc.depthTextureMode = DepthTextureMode.None; rc.useOcclusionCulling = false; rc.clearFlags = CameraClearFlags.SolidColor; rc.backgroundColor = Color.clear; rc.layerCullSpherical = true;
        }
        void Setup(Slot s, Level lv)
        {
            if (set != lv) { set = lv; cull[SMALL] = lv.ufak; rc.layerCullDistances = cull; }
            if (s.rt && Fits(s.rt, lv)) { if (!s.rt.IsCreated()) s.rt.Create(); return; }
            s.Free(); s.rt = new RenderTexture(Size(cam.pixelWidth, lv), Size(cam.pixelHeight, lv), 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "Düzlemsel yansıma", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; s.rt.Create();
        }

        /// <summary>y = h düzlemine göre ayna.</summary>
        public static Matrix4x4 Mirror(float h) { var m = Matrix4x4.identity; m.m11 = -1; m.m13 = 2 * h; return m; }

        void OnPreCull()
        {
            if (busy || !Active) return; var lv = L; if (lv.coz <= 0) return;
            if (Due)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); float ao = Shader.GetGlobalFloat(AO), sh = Shader.GetGlobalFloat(SH), sd = QualitySettings.shadowDistance, lb = QualitySettings.lodBias; bool inv = GL.invertCulling;
                busy = true; Shader.SetGlobalFloat(AO, 0); if (sh < 9e4f) Shader.SetGlobalFloat(SH, 0); QualitySettings.shadowDistance = 0; QualitySettings.lodBias = lb * lv.lod; GL.invertCulling = !inv; foreach (var s in slots) s.Clear();
                try { foreach (var s in slots) if (s.on && s.due) Draw(s, lv); }
                finally { GL.invertCulling = inv; QualitySettings.shadowDistance = sd; QualitySettings.lodBias = lb; Shader.SetGlobalFloat(SH, sh); Shader.SetGlobalFloat(AO, ao); busy = false; }
                Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            }
            foreach (var s in slots) if (s.on && s.ok) Shader.SetGlobalVector(s.p, new Vector4(s.k, s.py, s.rt.height, cam.projectionMatrix.m11));
        }
        void Draw(Slot s, Level lv)
        {
            Setup(s, lv); float y = s.y;
            // ayna göz: konum ve yön (gölgelendiricilerin _WorldSpaceCameraPos'u, sıralama), sonra kesin görüş matrisi
            var t = cam.transform; Vector3 o = t.position, f = t.forward, u = t.up; s.pos = o; s.fwd = f; s.up = u; s.fov = cam.fieldOfView; s.at = Time.unscaledTime; s.py = y; s.ok = true; Renders++;
            Shader.SetGlobalMatrix(s.m, ToUv(cam.projectionMatrix * cam.worldToCameraMatrix)); o.y = 2 * y - o.y; f.y = -f.y; u.y = -u.y; rc.transform.SetPositionAndRotation(o, Quaternion.LookRotation(f, u));
            rc.fieldOfView = cam.fieldOfView; rc.aspect = cam.aspect; rc.nearClipPlane = cam.nearClipPlane; rc.farClipPlane = lv.uzak; rc.ResetProjectionMatrix();
            rc.worldToCameraMatrix = cam.worldToCameraMatrix * Mirror(y); rc.cullingMatrix = rc.projectionMatrix * rc.worldToCameraMatrix;   // eleme, yatırılmamış izdüşümle
            var v = rc.worldToCameraMatrix; Vector3 cn = v.MultiplyVector(Vector3.up).normalized, cp = v.MultiplyPoint(new Vector3(0, y - (s == water ? .06f : -.015f), 0)); rc.projectionMatrix = rc.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));   // zeminde düzlemin kendisi de kesilir
            rc.cullingMask = cam.cullingMask & ~(1 << NOREFL) & (props ? ~0 : ~(1 << Instancing.UNLITL)); rc.targetTexture = s.rt; rc.Render(); s.rt.GenerateMips(); Shader.SetGlobalTexture(s.tex, s.rt);
        }
        /// <summary>Kırpma uzayını 0–1 doku konumuna çevirir (x/w, y/w bölmesinden sonra).</summary>
        static Matrix4x4 ToUv(Matrix4x4 m) { for (int c = 0; c < 4; c++) { m[0, c] = (m[0, c] + m[3, c]) * .5f; m[1, c] = (m[1, c] + m[3, c]) * .5f; } return m; }
    }
}
