using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Gerçek düzlemsel yansıma (Unity'ye özel): ana kamera yansıtan düzleme göre aynalanır, sahne o gözden bir kez daha çizilir; malzemeler sonucu
    /// CityPlanar.cginc ile okur. İki yuva vardır:
    ///   SU    Thames ve doklar (y = WY).
    ///   ZEMİN o an ayak altındaki düzlem: müze zemini, ıslak yol/kaldırım (Gfx.WetK) ya da yakındaki gölet.
    ///  • Görüş = ana görüş × ayna matrisi; ayna üçgen yönünü çevirdiği için çizim boyunca GL.invertCulling açıktır.
    ///  • Yakın düzlem yansıtan düzleme yatırılır (oblique): düzlemin altındaki geometri yansımaya karışmaz.
    ///  • Hedef doğrusal HDR'dir, CityPost uygulanmaz. Gök çizilmez (alfa 0): malzeme kendi göğünü (SkyAt) koyar.
    ///  • Su NOREFL katmanındadır, yansıma kamerası onu görmez; çizim boyunca iki yuva da malzemelere kapalıdır (P = 0) ve Render iç içe çağrılmaz (busy):
    ///    yansımanın yansıması oluşmaz.
    ///  • Gölge haritası çizilmez, güneş gölgesi yükseklik haritasından gelir (_ShFar = 0). Ekrana bağlı kovuk karartması kapalıdır.
    /// Düzlem görünmüyorsa (görüş dışı ya da binaların arkası) o yuva çizilmez. Aynı yükseklikteki bütün yüzeyler (Thames + doklar; yol + kaldırım + kapaklar + birikintiler) tek çizimi paylaşır.
    ///  • Maliyet Levels tablosundadır: çözünürlük, saniyedeki yenileme, uzaklıklar. Yenilenmeyen karede doku, çizildiği anın matrisiyle (_PlanarM) okunur; kamera belirgin
    ///    oynadıysa sıra beklenmez. İki yuva aynı kareye denk gelirse biri bir kare bekler.
    /// Dosyalar: .cs karar ve yaşam döngüsü · .Quality.cs ayarlar · .Planes.cs görünen düzlem · .Render.cs kamera, doku, çizim. Malzeme tarafı: CityPlanar.cginc.
    /// Sıra: CameraRig'den sonra, Instancing'den (500) önce karar verir; çizim ana kameranın OnPreCull'ındadır.
    /// </summary>
    [DefaultExecutionOrder(450)]
    public sealed partial class PlanarReflection : MonoBehaviour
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

        Camera cam; int tick, sig; static readonly int WET = Shader.PropertyToID("_CityWet");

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
    }
}
