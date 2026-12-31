using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AsfaltSehir
{
    /// <summary>
    /// Sürekli görünen gösterge, uGUI ile (JS: #hud — #tl para/yolculuk/buffs, #mission + #arrow, #hint, #mapbox: #map, #clock,
    /// #pauseb, #wpd; #drive: #speed + #nitro; #prompt, #toast, #cine; dokunmatikte #joy/#knob ve .tb düğmeleri).
    /// Kod içinde kurulur; yazılar yalnız değişince yenilenir. Ölçek: CSS pikseli × Scale (yoğun ekranda büyür).
    /// Açılan menüler (dükkan, sinema, duraklatma, büyük harita) IMGUI'de kalır ve bunun üstünde çizilir.
    /// </summary>
    public class HudUI : MonoBehaviour
    {
        /// <summary>Arayüz ölçeği (JS'teki CSS pikseli → ekran pikseli).</summary>
        public static float Scale => Screen.dpi > 0 ? Mathf.Clamp(Screen.dpi / 160f, 1, 4) : 1;

        static readonly Color Ink = new Color(.953f, .945f, .918f), Yellow = new Color(1, .79f, .16f), PillBg = new Color(.055f, .067f, .086f, .7f);

        class Pill
        {
            public GameObject go; public Text t; string last;
            public void Set(string s) { if (s != last) { last = s; t.text = s; } }
            public void Show(bool b) { if (go.activeSelf != b) go.SetActive(b); }
        }

        Font font; Sprite round, disc, arrowSp;
        CanvasScaler scaler;
        PlayerController pl; CameraRig rig; CityMap map;

        float hintT;
        Pill money, trips, buffs, mission, hint, clock, wp, prompt, speed, radio, toast;
        RectTransform arrow, nitroBar, nitroFill, kLbl, touch, knob;
        RawImage mini; GameObject pauseBtn, overlay; Text ovTitle, ovSub, jumpLbl;
        Image jumpIn, jumpRim, nosIn, nosRim; GameObject nosBtn, radBtn;
        RectTransform speedRT;
        float lastMoney = float.NaN; int lastTrips = -1;

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>(); rig = FindAnyObjectByType<CameraRig>(); map = FindAnyObjectByType<CityMap>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            round = RoundSprite(); disc = DiscSprite(); arrowSp = ArrowSprite();
            if (!EventSystem.current) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));   // Duraklat düğmesi için

            var cgo = new GameObject("HUD Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.pixelPerfect = false;
            scaler = cgo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.referencePixelsPerUnit = 100;
            cgo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)cgo.transform;

            // sol üst: para · yolculuk · etkiler
            var tl = Column(root, "sol ust", new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -14), false, 8, TextAnchor.UpperLeft);
            money = MkPill(tl, 16, Yellow); trips = MkPill(tl, 16, Ink); buffs = MkPill(tl, 16, Ink);

            // üst orta: görev kutusu (ok + yazı), altında klavye ipucu
            var tc = Column(root, "ust orta", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -14), true, 8, TextAnchor.UpperCenter);
            mission = MkPill(tc, 16, Ink);
            var hl = mission.go.GetComponent<HorizontalLayoutGroup>(); hl.padding.left = 10; hl.spacing = 6;
            arrow = RT("ok", mission.go.transform); arrow.SetAsFirstSibling();
            var ai = arrow.gameObject.AddComponent<Image>(); ai.sprite = arrowSp; ai.raycastTarget = false;
            var le = arrow.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = 22;
            hint = MkPill(tc, 14, Ink);
            hint.Set("Tıkla: fareyi kilitle · WASD yürü/sür · Shift koş/nitro · Space zıpla/el freni · E bin/in · F otobüs/tramvay sür · C arabanı çağır · R radyo · M harita");

            // sağ üst: mini harita, altında saat, waypoint, Duraklat
            var mr = RT("mini harita", root); Place(mr, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14)); mr.sizeDelta = new Vector2(CityMap.MINI, CityMap.MINI);
            mini = mr.gameObject.AddComponent<RawImage>(); mini.raycastTarget = false; mini.enabled = false;
            var kt = MkText(mr, 12, Yellow); kLbl = kt.rectTransform; kt.text = "K";
            var ol = kt.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0, 0, 0, .8f); ol.effectDistance = new Vector2(1, -1);
            var rc = Column(root, "sag ust", new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(-14 - CityMap.MINI / 2, -14 - CityMap.MINI - 6), true, 6, TextAnchor.UpperCenter);
            clock = MkPill(rc, 14, Ink); wp = MkPill(rc, 14, new Color(1, .76f, .89f));
            {
                var br = RT("Duraklat", rc); pauseBtn = br.gameObject;
                var im = pauseBtn.AddComponent<Image>(); im.sprite = round; im.type = Image.Type.Sliced; im.color = new Color(.14f, .16f, .2f, .9f);
                var bt = pauseBtn.AddComponent<Button>(); bt.targetGraphic = im; bt.onClick.AddListener(PauseMenu.Show);
                var cb = bt.colors; cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f); bt.colors = cb;
                var bl = pauseBtn.AddComponent<LayoutElement>(); bl.preferredWidth = 100; bl.preferredHeight = 28;
                var t = MkText(br, 14, Ink); t.fontStyle = FontStyle.Normal; t.text = "Duraklat"; Stretch(t.rectTransform);
            }

            // alt: etkileşim ipucu; sağ alt: hız ve nitro
            prompt = MkPill(root, 14, Ink); Place((RectTransform)prompt.go.transform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 60));
            speed = MkPill(root, 30, Ink); speedRT = (RectTransform)speed.go.transform; Place(speedRT, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-14, 16));
            radio = MkPill(root, 14, Ink); Place((RectTransform)radio.go.transform, new Vector2(1, 0), new Vector2(1, 0), Vector2.zero);
            nitroBar = RT("nitro", root); Place(nitroBar, new Vector2(1, 0), new Vector2(1, 0), Vector2.zero); nitroBar.sizeDelta = new Vector2(140, 10);
            nitroBar.gameObject.AddComponent<Image>().color = Color.black;
            nitroFill = RT("dolu", nitroBar); nitroFill.anchorMin = Vector2.zero; nitroFill.anchorMax = new Vector2(0, 1); nitroFill.pivot = new Vector2(0, .5f); nitroFill.sizeDelta = new Vector2(140, 0);
            nitroFill.gameObject.AddComponent<Image>().color = new Color(.23f, .78f, 1f);

            // dokunmatik: joystick + düğmeler (JS: #joy, #knob, #jump, #act, #mapb, #nos)
            touch = RT("dokunmatik", root); Stretch(touch);
            {
                var jb = RT("joystick", touch); Place(jb, Vector2.zero, new Vector2(.5f, .5f), new Vector2(24 + 60, 40 + 60)); jb.sizeDelta = new Vector2(120, 120);
                Disc(jb, 120, new Color(1, 1, 1, .25f)); Disc(jb, 116, new Color(1, 1, 1, .1f));
                knob = Disc(jb, 50, new Color(1, .79f, .16f, .85f)).rectTransform;
            }
            Btn(TouchControls.Btn.Jump, "Zıpla", new Color(1, .79f, .16f, .75f), Ct.Hex(0x1d1600), out jumpRim, out jumpIn, out jumpLbl);
            Btn(TouchControls.Btn.Act, "E", new Color(1, .79f, .16f, .75f), Ct.Hex(0x1d1600), out _, out _, out _);
            Btn(TouchControls.Btn.Map, "Harita", new Color(.055f, .067f, .086f, .75f), Ink, out _, out _, out _);
            nosBtn = Btn(TouchControls.Btn.Nos, "Nitro", new Color(.31f, .63f, 1, .8f), Ct.Hex(0x1d1600), out nosRim, out nosIn, out _);

            radBtn = Btn(TouchControls.Btn.Radio, "Radyo", new Color(.055f, .067f, .086f, .75f), Ink, out _, out _, out _);

            toast = MkPill(root, 16, Ink); Place((RectTransform)toast.go.transform, new Vector2(.5f, .7f), new Vector2(.5f, 1), Vector2.zero);
            { var tc2 = toast.go.AddComponent<Canvas>(); tc2.overrideSorting = true; tc2.sortingOrder = 20; }   // pencerelerin (MenuUI, 10) üstünde

            // film perdesi (JS: #cine) en üstte
            var ov = RT("perde", root); Stretch(ov); overlay = ov.gameObject; overlay.AddComponent<Image>().color = Color.black;
            ovTitle = MkText(ov, 44, Ink); Place(ovTitle.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero);
            ovSub = MkText(ov, 14, Ink); Place(ovSub.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, 1), new Vector2(0, -8));
            overlay.SetActive(false);

            LateUpdate();
        }

        void LateUpdate()
        {
            using var _perf = Perf.Hud.Auto();
            if (money == null) return;
            if (!pl) pl = FindAnyObjectByType<PlayerController>();
            scaler.scaleFactor = Scale;
            bool touchOn = TouchControls.Active;

            if (Save.m != lastMoney) { lastMoney = Save.m; money.Set(Mission.Fmt(Save.m)); }
            if (Save.n != lastTrips) { lastTrips = Save.n; trips.Set(Save.n + " yolculuk"); }
            var bt = Economy.BuffText(); buffs.Show(bt != null); if (bt != null) buffs.Set(bt);

            bool ovOn = Hud.OverlayOn;
            if (overlay.activeSelf != ovOn) overlay.SetActive(ovOn);
            if (ovOn) { ovTitle.text = Hud.OverlayTitle; ovSub.text = Hud.OverlaySub; }

            var mt = pl && !ovOn ? (BoatRace.On ? BoatRace.Text() : Shift.On ? Shift.Text() : Mission.Text(pl)) : null;
            mission.Show(mt != null);
            if (mt != null) { mission.Set(mt); arrow.localEulerAngles = new Vector3(0, 0, -Mission.ArrowAngle(pl, rig ? rig.yaw : 0) * Mathf.Rad2Deg); }
            if (!ovOn) hintT += Time.unscaledDeltaTime;   // tuş yardımı oyuna girince 10 sn durur; sonra Duraklat menüsünde
            hint.Show(hintT < 10 && !ovOn && Cursor.lockState != CursorLockMode.Locked && Hud.Menu == null && !PauseMenu.Open && !touchOn);

            if (map && map.MiniTex)
            {
                if (!mini.enabled) { mini.enabled = true; mini.texture = map.MiniTex; mini.material = map.MiniMat; }
                float th = map.MiniRot, kr = CityMap.MINI / 2 - 11;
                kLbl.anchoredPosition = new Vector2(Mathf.Sin(th) * kr, Mathf.Cos(th) * kr);
            }
            clock.Set(Clock.Text);
            bool wpOn = Waypoint.Has && pl && pl.ms == "none"; wp.Show(wpOn); if (wpOn) wp.Set("Waypoint · " + Waypoint.DistText);
            bool pb = !Hud.Busy && Cursor.lockState != CursorLockMode.Locked; if (pauseBtn.activeSelf != pb) pauseBtn.SetActive(pb);

            prompt.Show(!string.IsNullOrEmpty(Hud.Prompt)); if (!string.IsNullOrEmpty(Hud.Prompt)) prompt.Set(Hud.Prompt);
            bool car = pl && pl.Driving; speed.Show(car);
            float bot = touchOn ? 270 : 16;   // JS: .touch #drive{bottom:270px}
            if (car)
            {
                speed.Set(Mathf.RoundToInt(Hud.Speed) + " km/h"); speedRT.anchoredPosition = new Vector2(-14, bot);
                bool nb = Hud.Nitro >= 0; if (nitroBar.gameObject.activeSelf != nb) nitroBar.gameObject.SetActive(nb);
                if (nb) { nitroBar.anchoredPosition = new Vector2(-14, bot + speedRT.rect.height + 6); nitroFill.sizeDelta = new Vector2(140 * Mathf.Clamp01(Hud.Nitro), 0); }
            }
            else if (nitroBar.gameObject.activeSelf) nitroBar.gameObject.SetActive(false);

            var rl = Radio.Label; radio.Show(rl != null);
            if (rl != null) { radio.Set(rl); ((RectTransform)radio.go.transform).anchoredPosition = new Vector2(-14, bot + speedRT.rect.height + 24); }

            var ts = Hud.ToastNow; bool tOn = ts != null;
            toast.Show(tOn);
            if (tOn)
            {
                toast.Set(ts); var tr = (RectTransform)toast.go.transform;
                if (MenuUI.WinTop >= 0)
                {   // pencerenin hemen üstünde (JS: #toast menüden önce görünür)
                    float top = MenuUI.WinTop;
                    Place(tr, new Vector2(.5f, 1), new Vector2(.5f, 0), new Vector2(0, -Mathf.Max(56 + 30, top - 8)));
                }
                else Place(tr, new Vector2(.5f, .7f), new Vector2(.5f, 1), Vector2.zero);
            }

            bool tc = touchOn && !Hud.Busy;
            if (touch.gameObject.activeSelf != tc) touch.gameObject.SetActive(tc);
            if (tc)
            {
                knob.anchoredPosition = TouchControls.Joy * TouchControls.KnobMax;
                jumpLbl.text = TouchControls.OnFoot ? "Zıpla" : "Fren";
                Press(jumpRim, jumpIn, new Color(1, .79f, .16f, .75f), TouchControls.JumpHeld);
                if (radBtn.activeSelf != car) radBtn.SetActive(car);
                bool ns = TouchControls.NosShown; if (nosBtn.activeSelf != ns) nosBtn.SetActive(ns);
                if (ns) Press(nosRim, nosIn, new Color(.31f, .63f, 1, .8f), TouchControls.Nos);
            }
        }

        static void Press(Image rim, Image inner, Color fill, bool down)
        {
            if (down) fill.a = Mathf.Min(1, fill.a + .2f);
            inner.color = fill; rim.color = new Color(1, 1, 1, down ? .7f : .3f);
        }

        // ---------- kurulum yardımcıları ----------
        static RectTransform RT(string n, Transform p)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(p, false); return (RectTransform)g.transform;
        }
        static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos) { r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        RectTransform Column(Transform p, string n, Vector2 anchor, Vector2 pivot, Vector2 pos, bool vertical, float spacing, TextAnchor align)
        {
            var r = RT(n, p); Place(r, anchor, pivot, pos);
            HorizontalOrVerticalLayoutGroup g = vertical ? r.gameObject.AddComponent<VerticalLayoutGroup>() : r.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.childAlignment = align; g.childControlWidth = g.childControlHeight = true; g.childForceExpandWidth = g.childForceExpandHeight = false;
            var f = r.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return r;
        }

        Text MkText(Transform p, int size, Color c)
        {
            var r = RT("yazi", p); var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.color = c; t.alignment = TextAnchor.MiddleCenter; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        /// <summary>Yuvarlak köşeli koyu kutu (JS: .pill) + yazı; boyu yazıya göre.</summary>
        Pill MkPill(Transform p, int size, Color ink)
        {
            var r = RT("hap", p);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = round; img.type = Image.Type.Sliced; img.color = PillBg; img.raycastTarget = false;
            var h = r.gameObject.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(14, 14, 6, 6); h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            if (!p.GetComponent<LayoutGroup>()) { var f = r.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize; }
            return new Pill { go = r.gameObject, t = MkText(r, size, ink) };
        }

        Image Disc(Transform p, float d, Color c)
        {
            var r = RT("daire", p); Place(r, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero); r.sizeDelta = new Vector2(d, d);
            var i = r.gameObject.AddComponent<Image>(); i.sprite = disc; i.color = c; i.raycastTarget = false; return i;
        }

        GameObject Btn(TouchControls.Btn b, string label, Color fill, Color ink, out Image rim, out Image inner, out Text lbl)
        {
            float r = 0, bt = 0;   // JS CSS: right / bottom
            switch (b) { case TouchControls.Btn.Jump: r = 26; bt = 110; break; case TouchControls.Btn.Act: r = 100; bt = 40; break; case TouchControls.Btn.Map: r = 26; bt = 190; break; case TouchControls.Btn.Nos: r = 100; bt = 120; break; case TouchControls.Btn.Radio: r = 100; bt = 194; break; }
            var rt = RT(label, touch); Place(rt, new Vector2(1, 0), new Vector2(.5f, .5f), new Vector2(-(r + TouchControls.BtnR), bt + TouchControls.BtnR));
            rt.sizeDelta = new Vector2(64, 64);
            rim = Disc(rt, 64, new Color(1, 1, 1, .3f)); inner = Disc(rt, 60, fill);
            lbl = MkText(rt, 14, ink); lbl.text = label;
            return rt.gameObject;
        }

        // ---------- koddan üretilen sprite'lar ----------
        static Sprite RoundSprite()
        {
            const int R = 16, N = 2 * R + 2;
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

        static Sprite DiscSprite()
        {
            const int N = 128;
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

        /// <summary>Görev oku (JS svg: M12 2 20 20 12 15 4 20Z, dolgu #ffc928, siyah 1 birim kontur), 64 px.</summary>
        static Sprite ArrowSprite()
        {
            const int N = 64; const float k = N / 24f;
            Vector2[] P = { new Vector2(12, 2), new Vector2(20, 20), new Vector2(12, 15), new Vector2(4, 20) };
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N]; Color fill = new Color(1, .79f, .16f);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                var q = new Vector2((x + .5f) / k, 24 - (y + .5f) / k);   // svg koordinatı (y aşağı)
                bool inside = false; float d = 1e9f;
                for (int a = 0, b = P.Length - 1; a < P.Length; b = a++)
                {
                    Vector2 A = P[a], B = P[b];
                    if ((A.y > q.y) != (B.y > q.y) && q.x < (B.x - A.x) * (q.y - A.y) / (B.y - A.y) + A.x) inside = !inside;
                    var e = B - A; float t = Mathf.Clamp01(Vector2.Dot(q - A, e) / e.sqrMagnitude); d = Mathf.Min(d, (q - (A + e * t)).magnitude);
                }
                float stroke = Mathf.Clamp01((.5f - d) * k + .5f), cov = inside ? 1 : 0;
                var c = Color.Lerp(fill, Color.black, stroke); c.a = Mathf.Max(stroke, cov);
                px[y * N + x] = c;
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100);
        }
    }
}
