using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Gösterge durumu (JS: #hud, toast, openMenu/closeMenu, #cine): mesajlar, açık menü, film perdesi zamanlayıcısı.
    /// Çizim uGUI'de: gösterge HudUI, pencereler MenuUI (dükkan, sinema, duraklatma), büyük harita MapUI.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static string Prompt; public static float Speed; public static float Nitro = -1;
        static string toast; static float toastUntil;
        /// <summary>Gösterilecek kısa mesaj (yoksa null).</summary>
        public static string ToastNow => toast != null && Time.time < toastUntil ? toast : null;

        public static void Toast(string s, float secs = 2.6f) { toast = s; toastUntil = Time.time + secs; }
        /// <summary>Kısa zil sesi (JS: chime → Sfx).</summary>
        public static void Chime() => Sfx.Chime();

        // ---------- menü ve perde kaplaması (JS: openMenu/closeMenu, #cine; paused()) ----------
        public static string Menu;
        static string ovTitle, ovSub; static float ovUntil; static System.Action ovDone;
        public static bool OverlayOn => ovDone != null;
        public static string OverlayTitle => ovTitle; public static string OverlaySub => ovSub;
        /// <summary>Menü ya da film kaplaması açıkken oyun durur.</summary>
        public static bool Busy => Menu != null || ovDone != null || CityMap.Open || PauseMenu.Open;
        public static void OpenMenu(string t) { Menu = t; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        /// <summary>Menüyü kapat, fareyi yeniden kilitle (JS: closeMenu → lock).</summary>
        public static void CloseMenu() { Menu = null; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        public static void Overlay(string title, string sub, float secs, System.Action done) { ovTitle = title; ovSub = sub; ovUntil = Time.unscaledTime + secs; ovDone = done; }

        void Update()
        {
            if (ovDone != null && Time.unscaledTime >= ovUntil) { var d = ovDone; ovDone = null; d(); }
        }

        void Start()
        {
            gameObject.AddComponent<HudUI>();
            gameObject.AddComponent<MenuUI>();   // dükkan / sinema / duraklatma pencereleri
        }
    }
}
