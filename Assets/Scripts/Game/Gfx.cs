using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Grafik ayarları (Unity'ye özel; duraklatma penceresindeki "GÖRÜNTÜ" bölümü).
    /// Kalite: kenar yumuşatma (MSAA) + gölge çözünürlüğü/mesafesi/kademe sayısı; "Yüksek" eski sabit ayardır.
    /// Kare sınırı: 30/60/120/sınırsız ya da VSync. İkisi kayda yazılır (Save.gq, Save.fps).
    /// Ekran modu ve çözünürlük yalnız derlenmiş oyunda: Unity bunları kendisi saklar (bir sonraki açılışta aynı gelir).
    /// </summary>
    public static class Gfx
    {
        public static readonly string[] QNames = { "Düşük", "Orta", "Yüksek", "Çok yüksek" };
        public static readonly string[] FpsNames = { "30", "60", "120", "Sınırsız", "VSync" };
        /// <summary>Islak zemin (yağmur sonrası): yollar, kaldırımlar ve kapaklar parlar, çukurlarda su birikir.</summary>
        public static readonly string[] WetNames = { "Kuru", "Nemli", "Islak" };
        public static float WetK => Save.wet <= 0 ? 0 : Save.wet == 1 ? .45f : 1;
        static readonly int[] FpsVals = { 30, 60, 120, -1, 0 };   // 0 = VSync
        static readonly int[] Msaa = { 0, 2, 4, 8 };
        static readonly ShadowResolution[] ShRes = { ShadowResolution.Medium, ShadowResolution.High, ShadowResolution.VeryHigh, ShadowResolution.VeryHigh };
        static readonly float[] ShDist = { 70, 110, 140, 200 };
        static readonly int[] ShCasc = { 1, 2, 2, 4 };

        public static int Q => Mathf.Clamp(Save.gq, 0, QNames.Length - 1);
        public static int Fps => Mathf.Clamp(Save.fps, 0, FpsNames.Length - 1);

        /// <summary>Kayıttaki kalite ve kare sınırını uygula (açılışta ve her değişiklikte; PauseMenu.Apply çağırır).</summary>
        public static void Apply()
        {
            int q = Q;
            QualitySettings.antiAliasing = Msaa[q];
            QualitySettings.shadowResolution = ShRes[q];
            QualitySettings.shadowDistance = ShDist[q];
            QualitySettings.shadowCascades = ShCasc[q];
            Pbr.Apply();   // Düşük: taranmış malzeme kapalı
            int f = FpsVals[Fps];
            QualitySettings.vSyncCount = f == 0 ? 1 : 0;
            Application.targetFrameRate = f == 0 ? -1 : f;
        }
        /// <summary>Gölge türü: düşük kalitede sert (daha ucuz), yoksa yumuşak.</summary>
        public static LightShadows ShadowKind => Q == 0 ? LightShadows.Hard : LightShadows.Soft;

        // ---------- ekran (yalnız derlenmiş oyun) ----------
        public static bool Full => Screen.fullScreenMode != FullScreenMode.Windowed;

        /// <summary>Monitörün desteklediği çözünürlükler (yenileme hızı farkı atılır), küçükten büyüğe; şu anki de listede.</summary>
        public static List<Vector2Int> Resolutions()
        {
            var l = new List<Vector2Int>();
            foreach (var r in Screen.resolutions) { var v = new Vector2Int(r.width, r.height); if (v.x >= 800 && !l.Contains(v)) l.Add(v); }
            var cur = Current; if (!l.Contains(cur)) l.Add(cur);
            l.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return l;
        }
        public static Vector2Int Current => new Vector2Int(Screen.width, Screen.height);

        public static void SetFull(bool on)
        {
            if (on == Full) return;
            // tam ekrana geçerken masaüstü çözünürlüğü; pencereye geçerken bir boy küçüğü (pencere kenarı sığsın)
            Vector2Int r;
            if (on) r = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            else { var l = Resolutions(); int i = l.IndexOf(Current); r = l[Mathf.Max(0, i - 1)]; }
            Screen.SetResolution(r.x, r.y, on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public static void StepRes(int d)
        {
            var l = Resolutions(); int i = Mathf.Clamp(l.IndexOf(Current) + d, 0, l.Count - 1);
            Screen.SetResolution(l[i].x, l[i].y, Screen.fullScreenMode);
        }
    }
}
