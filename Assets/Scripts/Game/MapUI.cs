using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AsfaltSehir
{
    /// <summary>
    /// Büyük harita penceresi, uGUI ile (JS: #big — başlık, Lejant/Konumum/Kapat, #bigc tuvali, #legend, alt not).
    /// Harita CityMap.RenderBig ile ekran çözünürlüğünde dokuya çizilir, yazılar (simge yapı, semt, cadde, dükkan adları)
    /// havuzlanmış uGUI metinleri olarak üstüne konur. Oyun haritada durduğu için yalnız görünüm değişince yeniden çizilir.
    /// Fare: sürükle kaydır, tekerlek yakınlaştır, tıkla waypoint. Dokunmatik: tek parmak kaydır/dokun, iki parmak sıkıştır.
    /// </summary>
    public class MapUI : MonoBehaviour
    {
        const float HEAD = 48, FOOT = 30, ROW = 24;
        CityMap map;
        RectTransform root, view, labelRoot; CanvasScaler scaler; GameObject legendGo;
        RawImage img; RenderTexture rt, legRT; RawImage legIcons;
        readonly List<Painter.Label> labels = new List<Painter.Label>();
        readonly List<Text> pool = new List<Text>();
        Vector4 lastView; Vector3 lastWp; Vector2 lastSize; bool lastHas, shown; int lastGps = -1;
        Vector2 downPos; bool down; float pinch = -1;

        void Start()
        {
            map = GetComponent<CityMap>();
            var cgo = new GameObject("Harita Canvas", typeof(RectTransform)); cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 15;
            scaler = cgo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.referencePixelsPerUnit = 100;
            cgo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)cgo.transform;

            // harita alanı (başlık ile alt not arası)
            view = UiKit.RT("harita", root); img = view.gameObject.AddComponent<RawImage>(); img.color = Color.white; img.raycastTarget = true;
            view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one; view.offsetMin = new Vector2(0, FOOT); view.offsetMax = new Vector2(0, -HEAD);
            labelRoot = UiKit.RT("yazilar", view); UiKit.Stretch(labelRoot);
            var fw = view.gameObject.AddComponent<MapInput>(); fw.ui = this;

            // başlık
            var hd = UiKit.Img(root, "baslik", new Color(.055f, .067f, .086f, 1), null, false, true).rectTransform;
            hd.anchorMin = new Vector2(0, 1); hd.anchorMax = Vector2.one; hd.pivot = new Vector2(.5f, 1); hd.sizeDelta = new Vector2(0, HEAD);
            var hb = UiKit.Box(hd, false, 8, TextAnchor.MiddleLeft); UiKit.Stretch((RectTransform)hb.transform); hb.padding = new RectOffset(16, 12, 8, 8); hb.childForceExpandWidth = false;
            var tt = UiKit.Txt(hb.transform, "Şehir haritası", 20, UiKit.Ink); UiKit.LE(tt, -1, -1, 1);
            UiKit.Btn(hb.transform, "Lejant", () => map.Legend = !map.Legend, 84, 32, UiKit.Look.Normal);
            UiKit.Btn(hb.transform, "Konumum", () => map.Recenter(), 100, 32, UiKit.Look.Normal);
            UiKit.Btn(hb.transform, "Kapat", () => map.CloseMap(), 80, 32, UiKit.Look.Normal);

            // alt not
            var ft = UiKit.Img(root, "not", new Color(.055f, .067f, .086f, 1), null, false, true).rectTransform;
            ft.anchorMin = Vector2.zero; ft.anchorMax = new Vector2(1, 0); ft.pivot = new Vector2(.5f, 0); ft.sizeDelta = new Vector2(0, FOOT);
            var nt = UiKit.Txt(ft, "Tekerlek ya da +/− ile yakınlaştır · sürükleyerek kaydır · <b>tıkla: waypoint koy / kaldır</b> · L lejant · M ile kapat", 13, UiKit.Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
            UiKit.Stretch(nt.rectTransform);

            // lejant (JS: #legend)
            var lg = UiKit.Img(view, "lejant", new Color(14 / 255f, 17 / 255f, 22 / 255f, .84f), UiKit.Round, true, false);
            legendGo = lg.gameObject; var lr = lg.rectTransform; UiKit.Place(lr, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -10));
            float lw = 0; foreach (var (_, n) in CityMap.LEG) lw = Mathf.Max(lw, Painter.Measure(n, 13, FontStyle.Normal).x);
            lr.sizeDelta = new Vector2(lw + 22 + 8 + 22, 30 + CityMap.LEG.Length * ROW);
            var lt = UiKit.Txt(lr, "LEJANT", 12, UiKit.Yellow); UiKit.Place(lt.rectTransform, new Vector2(0, 1), new Vector2(0, .5f), new Vector2(10, -15));
            legIcons = UiKit.RT("ikonlar", lr).gameObject.AddComponent<RawImage>(); legIcons.raycastTarget = false;
            var ir = legIcons.rectTransform; UiKit.Place(ir, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -30)); ir.sizeDelta = new Vector2(22, CityMap.LEG.Length * ROW);
            for (int i = 0; i < CityMap.LEG.Length; i++)
            {
                var t = UiKit.Txt(lr, CityMap.LEG[i].n, 13, new Color(.92f, .93f, .95f), FontStyle.Normal);
                UiKit.Place(t.rectTransform, new Vector2(0, 1), new Vector2(0, .5f), new Vector2(10 + 22 + 8, -30 - (i + .5f) * ROW));
            }
            root.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!root) return;
            bool open = CityMap.Open;
            if (root.gameObject.activeSelf != open) root.gameObject.SetActive(open);
            if (!open) { shown = false; down = false; pinch = -1; return; }
            float sc = HudUI.Scale; scaler.scaleFactor = sc;
            Pinch();
            var r = view.rect; int w = Mathf.Max(16, Mathf.RoundToInt(r.width * sc)), h = Mathf.Max(16, Mathf.RoundToInt(r.height * sc));
            if (!rt || rt.width != w || rt.height != h)
            {
                if (rt) rt.Release();
                rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "BuyukHarita" }; rt.Create(); img.texture = rt; shown = false;
            }
            if (!legRT)
            {
                int k = Mathf.CeilToInt(2 * sc);   // keskin ikonlar
                legRT = new RenderTexture(22 * k, Mathf.RoundToInt(CityMap.LEG.Length * ROW * k), 0, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "Lejant" }; legRT.Create();
                map.RenderLegendIcons(legRT, ROW); legIcons.texture = legRT;
            }
            var v = map.View; var wp = new Vector3(Waypoint.X, Waypoint.Z, 0);
            if (!shown || v != lastView || wp != lastWp || Waypoint.Has != lastHas || Gps.Version != lastGps || new Vector2(w, h) != lastSize)
            {
                shown = true; lastView = v; lastWp = wp; lastHas = Waypoint.Has; lastGps = Gps.Version; lastSize = new Vector2(w, h);
                map.RenderBig(rt, labels);
                PlaceLabels(sc, r);
            }
            if (legendGo.activeSelf != map.Legend) legendGo.SetActive(map.Legend);
        }

        /// <summary>Toplanan yazıları havuzdaki uGUI metinlerine yerleştir (Painter.TextAbs ile aynı hizalama).</summary>
        void PlaceLabels(float sc, Rect r)
        {
            int n = 0;
            foreach (var L in labels)
            {
                if (L.x < -200 || L.y < -40 || L.x > r.width * sc + 200 || L.y > r.height * sc + 40) continue;
                Text t;
                if (n < pool.Count) t = pool[n];
                else
                {
                    t = UiKit.Txt(labelRoot, "", 12, Color.white); var o = t.gameObject.AddComponent<Outline>(); o.effectDistance = new Vector2(1.2f, -1.2f);
                    t.supportRichText = false; t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0, 1); t.rectTransform.sizeDelta = Vector2.zero;
                    pool.Add(t);
                }
                n++;
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                t.text = L.t; t.fontSize = L.size; t.fontStyle = L.fs; t.color = L.col;
                t.alignment = L.center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                var rr = t.rectTransform; rr.pivot = new Vector2(L.center ? .5f : 0, .5f);
                rr.anchoredPosition = new Vector2(L.x / sc, -L.y / sc); rr.localEulerAngles = new Vector3(0, 0, -L.angle);
                var ol = t.GetComponent<Outline>(); ol.enabled = L.outline.HasValue; if (L.outline.HasValue) ol.effectColor = L.outline.Value;
            }
            for (int i = n; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        /// <summary>İki parmakla yakınlaştır (JS'te yoktu; dokunmatikte tekerlek olmadığı için).</summary>
        void Pinch()
        {
            if (Input.touchCount < 2) { pinch = -1; return; }
            float d = (Input.GetTouch(0).position - Input.GetTouch(1).position).magnitude;
            if (pinch > 0 && d > 1) map.Zoom(d / pinch);
            pinch = d; down = false;
        }

        // ---------- girdi (harita alanındaki MapInput iletir) ----------
        Vector2 ToPx(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(view, screen, null, out var l);
            var r = view.rect; float sc = HudUI.Scale;
            return new Vector2((l.x - r.xMin) * sc, (r.yMax - l.y) * sc);
        }
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left && Input.touchCount < 2) { down = true; downPos = e.position; } }
        public void OnDrag(PointerEventData e) { if (pinch < 0 && e.button == PointerEventData.InputButton.Left) map.Pan(e.delta.x, -e.delta.y); }
        public void OnPointerUp(PointerEventData e)
        {
            if (!down || e.button != PointerEventData.InputButton.Left) return; down = false;
            if ((e.position - downPos).magnitude < 6) { var p = ToPx(e.position); map.ClickAt(p.x, p.y, rt.width, rt.height); }
        }
        public void OnScroll(PointerEventData e) => map.Zoom(Mathf.Exp(e.scrollDelta.y * .15f));   // IMGUI'de çentik başı delta ≈3 · .05

        void OnDestroy() { if (rt) rt.Release(); if (legRT) legRT.Release(); }
    }

    /// <summary>Harita görüntüsündeki işaretçi olaylarını MapUI'ye iletir.</summary>
    public class MapInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler, IBeginDragHandler
    {
        internal MapUI ui;
        public void OnPointerDown(PointerEventData e) => ui.OnPointerDown(e);
        public void OnPointerUp(PointerEventData e) => ui.OnPointerUp(e);
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => ui.OnDrag(e);
        public void OnScroll(PointerEventData e) => ui.OnScroll(e);
    }
}
