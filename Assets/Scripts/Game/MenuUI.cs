using UnityEngine;
using UnityEngine.UI;

namespace AsfaltSehir
{
    /// <summary>
    /// Açılan pencereler, uGUI ile (JS: #menu + renderMenu, #pause, sinema bilet/büfe menüsü). HUD'un üstündeki ayrı canvas'ta.
    /// Pencere içeriği JS'teki gibi her işlemden sonra baştan kurulur (Dirty); kaydırma konumu korunur.
    /// Hangi pencere: duraklatma açıksa o, yoksa Hud.Menu (dükkanlar ShopMenus.Build, "sinema" BuildCine). Büyük harita MapUI'de.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        static bool dirty;
        /// <summary>Açık pencereyi bir sonraki karede yeniden kur (işlem sonrası; JS: renderMenu tekrar).</summary>
        public static void Dirty() => dirty = true;
        /// <summary>Açık pencerenin üst kenarı (canvas birimi, ekranın üstünden); yoksa -1. Bildirim bunun üstüne konur.</summary>
        public static float WinTop = -1;

        RectTransform root; CanvasScaler scaler; GameObject dim;
        UiKit.Window win; string shown; Vector2 lastScreen;
        PlayerController pl;

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            var cgo = new GameObject("Menu Canvas", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            scaler = cgo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.referencePixelsPerUnit = 100;
            cgo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)cgo.transform;
            var d = UiKit.Img(root, "karartma", new Color(0, 0, 0, .45f), null, false, true); UiKit.Stretch(d.rectTransform); dim = d.gameObject; dim.SetActive(false);
        }

        void LateUpdate()
        {
            if (!root) return;
            if (!pl) pl = FindAnyObjectByType<PlayerController>();
            scaler.scaleFactor = HudUI.Scale;
            string key = PauseMenu.Open ? "pause" : Hud.Menu != null && (Hud.Menu == "sinema" || ShopMenus.Has(Hud.Menu)) ? Hud.Menu : null;
            var scr = new Vector2(Screen.width, Screen.height);
            if (key != shown || dirty || scr != lastScreen)
            {
                float keep = win != null && key == shown ? win.scroll.verticalNormalizedPosition : 1;
                if (win != null) { Destroy(win.root.gameObject); win = null; }
                shown = key; dirty = false; lastScreen = scr;
                dim.SetActive(key == "pause");
                if (key != null)
                {
                    Canvas.ForceUpdateCanvases(); Build(key);
                    // pencere içeriğe göre kısalır (JS: .panel max-height; içerik azsa boşluk kalmaz)
                    // önce kök: viewport genişliği belli olsun, yoksa metinler 0 genişlikte sarılıp yüksekliği şişirir
                    LayoutRebuilder.ForceRebuildLayoutImmediate(win.root);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(win.content);
                    float need = LayoutUtility.GetPreferredHeight(win.content) + 12 + 14 + 34 + 8 + 2;
                    if (need < win.root.sizeDelta.y) win.root.sizeDelta = new Vector2(win.root.sizeDelta.x, need);
                    Canvas.ForceUpdateCanvases(); win.scroll.verticalNormalizedPosition = keep;
                }
            }
            if (win != null) { win.money.text = Mission.Fmt(Save.m); WinTop = (root.rect.height - win.root.rect.height) / 2; } else WinTop = -1;
        }

        void Build(string key)
        {
            if (key == "pause") { win = UiKit.MakeWindow(root, 540, 780, "Duraklatıldı", null); PauseMenu.Build(win); return; }
            if (key == "sinema") { win = UiKit.MakeWindow(root, 560, 520, "West Norwood Picturehouse", Hud.CloseMenu); BuildCine(win); return; }
            win = UiKit.MakeWindow(root, 560, 560, ShopMenus.Title(key), Hud.CloseMenu);
            ShopMenus.Build(win, key, pl);
        }

        /// <summary>Bilet & büfe (JS: renderMenu 'sinema'); büfe tokluk/kafein verir (Economy).</summary>
        static void BuildCine(UiKit.Window W)
        {
            var C = Interiors.Cine; var p = W.content;
            UiKit.Sec_(p, (Cinema.ticket >= 0 ? "Biletin var: " + C.films[Cinema.ticket].name + " · " : "") + "Bilet al, Salon 1'e geç ve bir koltuğa otur · film perdede başlar, istersen sonuna kadar sararsın", 13);
            float now = Clock.Minutes;
            for (int k = 0; k < C.films.Length; k++)
            {
                var F = C.films[k]; float st = Cinema.NextShow(k, now); int kk = k;
                UiKit.Row(p, F.name, $"{F.genre} · {(int)F.min / 60} sa {(int)F.min % 60} dk · seans {Cinema.Hhmm(st)} · Salon {k + 1}", -1, Mission.Fmt(F.price), Save.m >= F.price,
                    () => { if (Cinema.Buy(kk)) Hud.CloseMenu(); }, 90);
            }
            UiKit.Gap(p, 4); UiKit.Txt(p, "Büfe", 15, UiKit.Ink);
            foreach (var it in C.snacks)
            {
                var ii = it;
                UiKit.Row(p, it.name, Economy.Fx(it.full, it.caf), -1, Mission.Fmt(it.price), Save.m >= it.price,
                    () => { if (Save.m >= ii.price) Economy.Eat(ii.name, ii.price, ii.full, ii.caf); Dirty(); }, 90);
            }
        }
    }
}
