using System;
using UnityEngine;
using UnityEngine.UI;

namespace AsfaltSehir
{
    /// <summary>
    /// Koddan uGUI kurmak için ortak parçalar (JS'teki .panel, .btn, .btn.ghost, .pill, .row, .sw renk örnekleri, range/checkbox).
    /// Ölçüler canvas birimi = JS CSS pikseli; canvas'ın scaleFactor'ü HudUI.Scale.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(.953f, .945f, .918f), Yellow = new Color(1, .79f, .16f), DarkInk = new Color(.114f, .086f, 0),
            PillBg = new Color(.055f, .067f, .086f, .7f), PanelBg = new Color(.055f, .067f, .086f, .97f), Sub = new Color(.8f, .82f, .85f), Sec = new Color(.62f, .66f, .72f);

        static Font font; static Sprite round, disc;
        public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        /// <summary>Yuvarlak köşeli 9 dilimli kutu (yarıçap 16).</summary>
        public static Sprite Round => round ? round : (round = MakeRound(16));
        public static Sprite Disc => disc ? disc : (disc = MakeDisc(128));

        // ---------- temel ----------
        public static RectTransform RT(string n, Transform p)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); return (RectTransform)g.transform;
        }
        public static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos) { r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; }
        public static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        public static LayoutElement LE(Component c, float w = -1, float h = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>(); if (!le) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w; le.preferredHeight = h; le.flexibleWidth = flexW; le.flexibleHeight = flexH; if (h > 0) le.minHeight = h; if (w > 0) le.minWidth = w;
            return le;
        }
        public static Image Img(Transform p, string n, Color c, Sprite s = null, bool sliced = false, bool raycast = false)
        {
            var r = RT(n, p); var i = r.gameObject.AddComponent<Image>(); i.color = c; i.sprite = s; i.raycastTarget = raycast;
            if (sliced) i.type = Image.Type.Sliced; return i;
        }

        public static Text Txt(Transform p, string s, int size, Color c, FontStyle fs = FontStyle.Bold, TextAnchor al = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var r = RT("yazi", p); var t = r.gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.fontStyle = fs; t.color = c; t.alignment = al; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = s; return t;
        }

        public static HorizontalOrVerticalLayoutGroup Box(Transform p, bool vertical, float spacing, TextAnchor align, string n = "kutu")
        {
            var r = RT(n, p);
            HorizontalOrVerticalLayoutGroup g = vertical ? r.gameObject.AddComponent<VerticalLayoutGroup>() : r.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.childAlignment = align; g.childControlWidth = g.childControlHeight = true;
            g.childForceExpandWidth = vertical; g.childForceExpandHeight = false;
            return g;
        }

        // ---------- düğmeler ----------
        public enum Look { Normal, Primary, Ghost }
        /// <summary>Düğme (JS .btn sarı, .btn.ghost şeffaf). w &lt;= 0: esnek genişlik.</summary>
        public static Button Btn(Transform p, string label, Action on, float w = -1, float h = 34, Look look = Look.Normal, bool enabled = true, int size = 14)
        {
            var bg = look == Look.Primary ? Yellow : look == Look.Ghost ? new Color(1, 1, 1, .06f) : new Color(1, 1, 1, .12f);
            var im = Img(p, label, bg, Round, true, true);
            var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im;
            var cb = b.colors; cb.highlightedColor = new Color(1.18f, 1.18f, 1.18f); cb.pressedColor = new Color(.85f, .85f, .85f); cb.disabledColor = new Color(1, 1, 1, .35f); cb.fadeDuration = .05f; b.colors = cb;
            b.interactable = enabled;
            if (on != null) b.onClick.AddListener(() => on());
            var t = Txt(im.transform, label, size, look == Look.Primary ? DarkInk : Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform); if (!enabled) t.color = new Color(t.color.r, t.color.g, t.color.b, .5f);
            if (look == Look.Ghost) { var o = im.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1, 1, 1, .18f); o.effectDistance = new Vector2(1, -1); }
            LE(im, w, h, w > 0 ? 0 : 1);
            return b;
        }

        // ---------- pencere ----------
        public class Window
        {
            public RectTransform root, content; public Text title, money; public ScrollRect scroll; public Transform header;
        }
        /// <summary>Ortada sabit boyutlu panel: başlık satırı (başlık, sağda para, isteğe bağlı ✕) + kaydırılabilir içerik.</summary>
        public static Window MakeWindow(Transform canvas, float maxW, float maxH, string title, Action onClose)
        {
            var W = new Window();
            var cr = ((RectTransform)canvas).rect;
            float w = Mathf.Min(maxW, cr.width - 40), h = Mathf.Min(maxH, cr.height - 40);
            var bg = Img(canvas, "pencere", PanelBg, Round, true, true); W.root = bg.rectTransform;
            Place(W.root, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero); W.root.sizeDelta = new Vector2(w, h);
            var v = W.root.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(18, 18, 12, 14); v.spacing = 8;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var hd = Box(W.root, false, 10, TextAnchor.MiddleLeft, "baslik"); W.header = hd.transform; LE(hd, -1, 34);
            W.title = Txt(hd.transform, title, 20, Ink); LE(W.title, -1, -1, 1);
            W.money = Txt(hd.transform, "", 16, Yellow, FontStyle.Bold, TextAnchor.MiddleRight);
            if (onClose != null) Btn(hd.transform, "✕", onClose, 34, 30, Look.Ghost, true, 16);

            // kaydırma alanı
            var sr = RT("kaydir", W.root); LE(sr, -1, -1, 1, 1);
            W.scroll = sr.gameObject.AddComponent<ScrollRect>(); W.scroll.horizontal = false; W.scroll.scrollSensitivity = 30; W.scroll.movementType = ScrollRect.MovementType.Clamped;
            var vp = RT("gorunum", sr); Stretch(vp); vp.gameObject.AddComponent<RectMask2D>(); vp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            var ct = RT("icerik", vp); ct.anchorMin = new Vector2(0, 1); ct.anchorMax = new Vector2(1, 1); ct.pivot = new Vector2(.5f, 1); ct.sizeDelta = Vector2.zero;
            var cv = ct.gameObject.AddComponent<VerticalLayoutGroup>(); cv.spacing = 6; cv.padding = new RectOffset(0, 6, 0, 4);
            cv.childControlWidth = cv.childControlHeight = true; cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;
            ct.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            W.scroll.viewport = vp; W.scroll.content = ct; W.content = ct;
            return W;
        }

        // ---------- içerik parçaları ----------
        /// <summary>Küçük gri bölüm yazısı (JS: .note / h3).</summary>
        public static Text Sec_(Transform p, string s, int size = 12, Color? c = null) { var t = Txt(p, s, size, c ?? Sub, FontStyle.Normal, TextAnchor.MiddleLeft, true); return t; }
        public static void Gap(Transform p, float h) { var r = RT("bosluk", p); LE(r, -1, h); }

        /// <summary>Satır: başlık, açıklama, isteğe bağlı çubuk (0–1), sağda düğme (JS: .row).</summary>
        public static Button Row(Transform p, string title, string sub, float bar, string btn, bool enabled, Action on, float btnW = 130)
        {
            var row = Box(p, false, 12, TextAnchor.MiddleLeft, "satir"); LE(row, -1, 50);
            var col = Box(row.transform, true, 3, TextAnchor.MiddleLeft); col.childForceExpandWidth = true; LE(col, -1, -1, 1);
            Txt(col.transform, title, 15, Ink);
            if (!string.IsNullOrEmpty(sub)) Txt(col.transform, sub, 12, Sub, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            if (bar >= 0)
            {
                var bb = Img(col.transform, "cubuk", new Color(1, 1, 1, .15f)); LE(bb, 160, 6); bb.rectTransform.sizeDelta = new Vector2(160, 6);
                var lg = col.GetComponent<VerticalLayoutGroup>(); lg.childForceExpandWidth = false;
                var f = Img(bb.transform, "dolu", Yellow).rectTransform; f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(Mathf.Clamp01(bar), 1); f.offsetMin = f.offsetMax = Vector2.zero;
            }
            return Btn(row.transform, btn, on, btnW, 34, Look.Normal, enabled);
        }

        /// <summary>Renk örnekleri (JS: .sw, seçili olan .on sarı çerçeveli).</summary>
        public static void Swatches(Transform p, int[] cols, int selected, bool enabled, Action<int> on)
        {
            var row = Box(p, false, 4, TextAnchor.MiddleLeft, "renkler"); row.childForceExpandWidth = false;
            foreach (int c in cols)
            {
                var rim = Img(row.transform, "renk", c == selected ? Yellow : new Color(0, 0, 0, 0), Round, true, true); LE(rim, 34, 34);
                var inn = Img(rim.transform, "ic", enabled ? Ct.Hex(c) : Ct.Hex(c) * new Color(1, 1, 1, .35f), Round, true);
                inn.rectTransform.anchorMin = Vector2.zero; inn.rectTransform.anchorMax = Vector2.one; inn.rectTransform.offsetMin = new Vector2(3, 3); inn.rectTransform.offsetMax = new Vector2(-3, -3);
                if (!enabled) continue;
                var b = rim.gameObject.AddComponent<Button>(); b.targetGraphic = inn; int cc = c; b.onClick.AddListener(() => on(cc));
            }
        }

        /// <summary>Kaydırıcı (JS: input range); etiket solda, değer sağda.</summary>
        public static Slider Slide(Transform p, string label, float min, float max, float val, Func<float, string> fmt, Action<float> on)
        {
            var row = Box(p, false, 12, TextAnchor.MiddleLeft, "kaydirici"); LE(row, -1, 36);
            var l = Txt(row.transform, label, 14, Ink, FontStyle.Normal); LE(l, 150);
            var sr = RT("slider", row.transform); LE(sr, -1, 20, 1);
            var bg = Img(sr, "zemin", new Color(1, 1, 1, .15f), Round, true); var bgr = bg.rectTransform; bgr.anchorMin = new Vector2(0, .5f); bgr.anchorMax = new Vector2(1, .5f); bgr.sizeDelta = new Vector2(0, 6);
            var fa = RT("dolgu alani", sr); fa.anchorMin = new Vector2(0, .5f); fa.anchorMax = new Vector2(1, .5f); fa.sizeDelta = new Vector2(-10, 6);
            var fill = Img(fa, "dolgu", Yellow, Round, true); fill.rectTransform.sizeDelta = new Vector2(10, 0);
            var ha = RT("tutamak alani", sr); Stretch(ha); ha.offsetMin = new Vector2(9, 0); ha.offsetMax = new Vector2(-9, 0);
            var hd = Img(ha, "tutamak", Ink, Disc, false, true); hd.rectTransform.sizeDelta = new Vector2(18, 18);
            var s = sr.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = hd.rectTransform; s.targetGraphic = hd;
            s.minValue = min; s.maxValue = max; s.value = val;
            var v = Txt(row.transform, fmt(val), 14, Ink, FontStyle.Normal, TextAnchor.MiddleRight); LE(v, 40);
            s.onValueChanged.AddListener(x => { on(x); v.text = fmt(s.value); });
            return s;
        }

        /// <summary>Onay kutusu (JS: checkbox).</summary>
        public static Toggle Check(Transform p, string label, bool on, Action<bool> changed)
        {
            var row = Box(p, false, 10, TextAnchor.MiddleLeft, "onay"); row.childForceExpandWidth = false; LE(row, -1, 32);
            var box = Img(row.transform, "kutu", new Color(1, 1, 1, .15f), Round, true, true); LE(box, 22, 22);
            var mark = Img(box.transform, "isaret", Yellow, Round, true); var mr = mark.rectTransform; mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one; mr.offsetMin = new Vector2(4, 4); mr.offsetMax = new Vector2(-4, -4);
            var t = box.gameObject.AddComponent<Toggle>(); t.targetGraphic = box; t.graphic = mark; t.isOn = on;
            t.onValueChanged.AddListener(x => changed(x));
            var l = Txt(row.transform, label, 14, Ink, FontStyle.Normal); LE(l, -1, -1, 1);
            return t;
        }

        /// <summary>Seçenek satırı: solda etiket, sağda eşit genişlikte düğmeler; seçili olan sarı.</summary>
        public static void Choice(Transform p, string label, string[] opts, int sel, Action<int> on)
        {
            var row = Box(p, false, 6, TextAnchor.MiddleLeft, "secim"); row.childForceExpandWidth = false; LE(row, -1, 32);
            var l = Txt(row.transform, label, 14, Ink, FontStyle.Normal); LE(l, 150);
            for (int k = 0; k < opts.Length; k++)
            {
                int kk = k;
                Btn(row.transform, opts[k], () => on(kk), -1, 30, k == sel ? Look.Primary : Look.Normal, true, 13);
            }
        }

        /// <summary>Adım satırı: etiket, ◀ değer ▶ (sınırda düğme sönük).</summary>
        public static void Stepper(Transform p, string label, string value, bool canPrev, bool canNext, Action prev, Action next)
        {
            var row = Box(p, false, 6, TextAnchor.MiddleLeft, "adim"); row.childForceExpandWidth = false; LE(row, -1, 32);
            var l = Txt(row.transform, label, 14, Ink, FontStyle.Normal); LE(l, 150);
            Btn(row.transform, "◀", prev, 40, 30, Look.Normal, canPrev, 13);
            var v = Txt(row.transform, value, 14, Ink, FontStyle.Bold, TextAnchor.MiddleCenter); LE(v, -1, 30, 1);
            Btn(row.transform, "▶", next, 40, 30, Look.Normal, canNext, 13);
        }

        // ---------- sprite'lar ----------
        static Sprite MakeRound(int R)
        {
            int N = 2 * R + 2;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float cx = Mathf.Clamp(x + .5f, R, N - R), cy = Mathf.Clamp(y + .5f, R, N - R);
                float d = Mathf.Sqrt((x + .5f - cx) * (x + .5f - cx) + (y + .5f - cy) * (y + .5f - cy));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(R - d + .5f) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
        }
        static Sprite MakeDisc(int N)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = Mathf.Sqrt((x + .5f - N / 2f) * (x + .5f - N / 2f) + (y + .5f - N / 2f) * (y + .5f - N / 2f));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(N / 2f - d) * 255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100);
        }
    }
}
