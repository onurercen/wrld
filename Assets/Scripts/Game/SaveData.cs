using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Oyuncu kaydı (JS: save / DEF / persist, localStorage 'asfalt-v1').
    /// Kalıcı: Application.persistentDataPath/asfalt-v1.json. Çağıranlar alanları doğrudan değiştirir;
    /// SaveKeeper saniyede bir JSON'u son yazılanla karşılaştırıp değiştiyse yazar (çıkışta/odak kaybında hemen).
    /// Duman testinde (-asfaltShot) dosya okunmaz/yazılmaz → testler hep varsayılan kayıtla başlar.
    /// </summary>
    public static class Save
    {
        public static float m = 100;               // para (£)
        public static int n = 0;                   // yolculuk sayısı
        public static string sel = null;           // seçili (sahip olunan) araba türü
        public static readonly List<string> cars = new List<string>();
        public static readonly Dictionary<string, int> col = new Dictionary<string, int>();
        public static class Up { public static int motor = 0, nitro = 0, grip = 0; }
        // butik / emlak (menüleri henüz yok; biçim şimdiden hazır)
        public static int shirt = 0xffc928, hat = 0, gl = 0, hatOn = 0, glOn = 0;
        public static readonly List<string> props = new List<string>();
        // ayarlar (JS: save.set)
        public static float sens = 1;
        public static int snd = 1, shd = 1;
        // radyo (Unity'ye özel): istasyon (0 kapalı) ve ses
        public static int rad = 1; public static float rvol = .6f;
        // grafik (Unity'ye özel, Gfx): kalite 0–3 (2 = Yüksek), kare sınırı 0–4 (4 = VSync)
        public static int gq = 2, fps = 4, wet, yan, hac, renk = 1;   // wet: ıslak zemin 0–2 (0 = kuru); yan: yansıma 0 = kaliteye göre, 1–5 = PlanarReflection.Levels; hac: hacimsel ışık, aynı düzen (Volumetric.Levels); renk: sinema renk düzeni

        // Thames tekne yarışı (Unity'ye özel): en iyi süre (sn, 0 = yok) ve birincilikler
        public static float tb; public static int tw;

        public static bool Spend(float p)
        {
            if (m < p) { Hud.Toast("Yeterli paran yok"); return false; }
            m -= p; if (p > 0) Sfx.Cash(); return true;
        }

        // ---------- kalıcılık ----------
        const int VER = 2;   // 1: para TL, 2: sterlin
        /// <summary>Eski kaydın TL bakiyesi bir kez bu kurla çevrilir (27.12.2026 piyasa ortası).</summary>
        public const float TRY_PER_GBP = 66.09f;
        /// <summary>Bu açılışta çevrilen TL bakiye (yoksa 0; karşılama mesajı için).</summary>
        public static float FromTL { get; private set; }
        /// <summary>false ise dosyaya dokunulmaz (duman testi).</summary>
        public static readonly bool Testing = Array.IndexOf(Environment.GetCommandLineArgs(), "-asfaltShot") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), "-asfaltBuildShot") >= 0;
        public static bool Enabled = !Testing;
        public static string PathOverride;   // test için
        public static string FilePath => PathOverride ?? System.IO.Path.Combine(Application.persistentDataPath, "asfalt-v1.json");
        /// <summary>Dosyadan geri dönen oyuncu mu (karşılama mesajı için).</summary>
        public static bool Loaded { get; private set; }
        static string last;   // en son yazılan/okunan JSON
        static string Json() => JsonUtility.ToJson(Capture(), true);

        [Serializable] class KV { public string k; public int v; }
        [Serializable]
        class Data
        {
            public int ver = VER;
            public float m = 100; public int n; public string sel = "";
            public List<string> cars = new List<string>();
            public List<KV> col = new List<KV>();
            public int motor, nitro, grip;
            public int shirt = 0xffc928, hat, gl, hatOn, glOn;
            public List<string> props = new List<string>();
            public float sens = 1; public int snd = 1, shd = 1;
            public int rad = 1; public float rvol = .6f;
            public int gq = 2, fps = 4, wet, yan, hac, renk = 1; public float tb; public int tw;   // eski kayıtta yoksa bu varsayılanlar kalır
        }

        /// <summary>Varsayılana dön (JS: DEF). Domain reload kapalı olduğundan her Play'de gerekli.</summary>
        public static void Reset() => Apply(new Data());

        static void Apply(Data d)
        {
            m = d.m; n = d.n; sel = string.IsNullOrEmpty(d.sel) ? null : d.sel;
            cars.Clear(); if (d.cars != null) foreach (var c in d.cars) if (CarKind.All.ContainsKey(c) && !cars.Contains(c)) cars.Add(c);
            if (sel != null && !cars.Contains(sel)) sel = null;
            col.Clear(); if (d.col != null) foreach (var kv in d.col) if (kv?.k != null) col[kv.k] = kv.v;
            Up.motor = Mathf.Clamp(d.motor, 0, 3); Up.nitro = d.nitro > 0 ? 1 : 0; Up.grip = d.grip > 0 ? 1 : 0;
            shirt = d.shirt; hat = d.hat; gl = d.gl; hatOn = d.hatOn; glOn = d.glOn;
            props.Clear(); if (d.props != null) props.AddRange(d.props);
            sens = d.sens > 0 ? d.sens : 1; snd = d.snd; shd = d.shd; gq = d.gq; fps = d.fps; wet = d.wet; yan = Mathf.Clamp(d.yan, 0, 5); hac = Mathf.Clamp(d.hac, 0, 5); renk = d.renk; Grading.On = renk != 0;
            rad = Mathf.Clamp(d.rad, 0, Radio.Names.Length - 1); rvol = Mathf.Clamp01(d.rvol); tb = Mathf.Max(0, d.tb); tw = Mathf.Max(0, d.tw);
        }

        static Data Capture()
        {
            var d = new Data { m = m, n = n, sel = sel ?? "", motor = Up.motor, nitro = Up.nitro, grip = Up.grip,
                shirt = shirt, hat = hat, gl = gl, hatOn = hatOn, glOn = glOn, sens = sens, snd = snd, shd = shd, gq = gq, fps = fps, wet = wet, yan = yan, hac = hac, renk = renk, rad = rad, rvol = rvol, tb = tb, tw = tw };
            d.cars.AddRange(cars); d.props.AddRange(props);
            foreach (var kv in col) d.col.Add(new KV { k = kv.Key, v = kv.Value });
            return d;
        }

        /// <summary>Oyun başında: varsayılana dön, dosya varsa üstüne uygula (JS: Object.assign(save, s)).</summary>
        public static void Load()
        {
            Reset(); Loaded = false; FromTL = 0; last = Json();
            if (!Enabled) return;
            string p = FilePath;
            if (!File.Exists(p)) { string tmp = p + ".tmp"; if (File.Exists(tmp)) File.Move(tmp, p); else return; }
            try
            {
                string txt = File.ReadAllText(p);
                var d = JsonUtility.FromJson<Data>(txt);
                if (d == null || float.IsNaN(d.m)) throw new Exception("boş kayıt");
                bool tl = d.ver < 2; if (tl) { File.Copy(p, p + ".tl", true); FromTL = d.m; d.m = (float)Math.Round(d.m / (double)TRY_PER_GBP, 2); }   // araba, mülk ve yükseltmeler olduğu gibi kalır
                Apply(d); Loaded = true; last = Json(); if (tl) Persist(true);   // yeni sürümle yazılır: ikinci kez çevrilmez
            }
            catch (Exception e)
            {
                // bozuk dosyayı kenara al, üstüne yazıp kaybetme
                string bad = p + ".bozuk";
                try { File.Copy(p, bad, true); } catch { }
                Debug.LogWarning($"Kayıt okunamadı ({e.Message}); yedek: {bad}");
                Reset();
            }
        }

        /// <summary>Değiştiyse diske yaz (JS: persist). force: değişmese de yaz.</summary>
        public static void Persist(bool force = false)
        {
            if (!Enabled) return;
            string js = Json();
            if (!force && js == last) return;
            string p = FilePath, tmp = p + ".tmp";
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
                File.WriteAllText(tmp, js);   // önce geçici dosyaya: yazarken kapanırsa eski kayıt sağlam kalır
                if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
                last = js;
            }
            catch (Exception e) { Debug.LogWarning("Kayıt yazılamadı: " + e.Message); }
        }

        /// <summary>Kaydı sil ve varsayılana dön.</summary>
        public static void Wipe()
        {
            if (Enabled) try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
            Reset(); Loaded = false; last = Json();
        }
    }

    /// <summary>Kaydı arka planda diske yazar (Bootstrap kurar).</summary>
    public class SaveKeeper : MonoBehaviour
    {
        float t;
        void Update() { t += Time.unscaledDeltaTime; if (t >= 1) { t = 0; Save.Persist(); } }
        void OnApplicationPause(bool p) { if (p) Save.Persist(); }
        void OnApplicationFocus(bool f) { if (!f) Save.Persist(); }
        void OnApplicationQuit() => Save.Persist();
        void OnDisable() => Save.Persist();   // editörde Play'den çıkış
    }
}
