using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Duraklatma ve ayarlar (JS: #pause, openPause/closePause, applySettings, #sens/#snd/#shd, #reset, #pstat).
    /// Esc/P: açık dükkan menüsünü, sonra büyük haritayı kapatır, yoksa duraklatmayı açar/kapatır — Esc'in tek sahibi burası.
    /// Pencere odağı gidince kendiliğinden duraklar (JS: pointer lock kaybı). Açıkken Time.timeScale = 0 (JS: paused()).
    /// Unity'ye özel: "Oyundan çık" (yalnız derlenmiş oyunda çalışır).
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool Open { get; private set; }
        public static Light Sun;   // Bootstrap atar (gölge ayarı)
        static float openedAt;
        static bool resetArm;

        /// <summary>Ayarları uygula (JS: applySettings + sens/snd). Açılışta ve her değişiklikte.</summary>
        public static void Apply()
        {
            Gfx.Apply();
            if (Sun) Sun.shadows = Save.shd != 0 ? Gfx.ShadowKind : LightShadows.None;
            AudioListener.volume = Save.snd != 0 ? 1 : 0;
        }

        public static void Show()
        {
            if (Open) return;
            var map = FindAnyObjectByType<CityMap>(); if (CityMap.Open && map) map.CloseMap();
            if (Hud.Menu != null) Hud.CloseMenu();
            Open = true; openedAt = Time.unscaledTime; resetArm = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Time.timeScale = 0; AudioListener.pause = true;   // arayüz sesi (Sfx.ui) duraklamadan etkilenmez
        }

        public static void Hide()
        {
            if (!Open) return;
            Open = false; Time.timeScale = 1; AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }

        void Update()
        {
            if (!(Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))) return;
            if (Hud.Menu != null) { Hud.CloseMenu(); return; }
            if (CityMap.Open) { if (Input.GetKeyDown(KeyCode.Escape)) FindAnyObjectByType<CityMap>()?.CloseMap(); return; }
            if (Hud.Busy && !Open) return;   // film perdesi vb.
            if (Open) { if (Time.unscaledTime - openedAt > .3f) Hide(); }
            else Show();
        }

        void OnApplicationFocus(bool f)
        {
            if (!f && !Save.Testing && !Hud.Busy) Show();
        }

        void OnDisable() { if (Open) { Open = false; Time.timeScale = 1; } }

        // ---------- pencere (uGUI; MenuUI kurar) ----------
        static System.Action Re(System.Action a) => () => { a(); MenuUI.Dirty(); };
        static System.Action<int> Re(System.Action<int> a) => i => { a(i); MenuUI.Dirty(); };
        internal static void Build(UiKit.Window W)
        {
            var p = W.content;
            UiKit.Btn(p, "Devam et", Hide, -1, 40, UiKit.Look.Primary, true, 16);
            UiKit.Btn(p, "Haritayı aç", () => { Open = false; Time.timeScale = 1; AudioListener.pause = false; FindAnyObjectByType<CityMap>()?.OpenMap(); }, -1, 32, UiKit.Look.Ghost);

            UiKit.Gap(p, 6); UiKit.Txt(p, "AYARLAR", 12, UiKit.Sec);
            UiKit.Slide(p, "Fare hassasiyeti", .3f, 2.5f, Save.sens, v => v.ToString("0.0"), v => Save.sens = Mathf.Round(v * 10) / 10);   // JS: step 0.1
            UiKit.Check(p, "Sesler", Save.snd != 0, on => { Save.snd = on ? 1 : 0; Apply(); if (on) Hud.Chime(); });

            UiKit.Stepper(p, "Radyo", Radio.Names[Save.rad], true, true, Re(() => Radio.Step(-1)), Re(() => Radio.Step(1)));
            UiKit.Slide(p, "Radyo sesi", 0, 1, Save.rvol, v => "%" + Mathf.RoundToInt(v * 100), v => Save.rvol = v);

            UiKit.Gap(p, 6); UiKit.Txt(p, "GÖRÜNTÜ", 12, UiKit.Sec);
            UiKit.Choice(p, "Kalite", Gfx.QNames, Gfx.Q, Re(i => { Save.gq = i; Apply(); }));
            UiKit.Check(p, "Gölgeler (kapatmak oyunu hızlandırır)", Save.shd != 0, on => { Save.shd = on ? 1 : 0; Apply(); });
            UiKit.Choice(p, "Zemin", Gfx.WetNames, Mathf.Clamp(Save.wet, 0, 2), Re(i => Save.wet = i));
            UiKit.Stepper(p, "Yansımalar", PlanarReflection.Name, Save.yan > 0, Save.yan < PlanarReflection.Levels.Length, Re(() => Save.yan--), Re(() => Save.yan++));
            UiKit.Stepper(p, "Hacimsel ışık", Volumetric.Name, Save.hac > 0, Save.hac < Volumetric.Levels.Length, Re(() => Save.hac--), Re(() => Save.hac++));
            UiKit.Check(p, "Sinema renk düzeni", Save.renk != 0, on => { Save.renk = on ? 1 : 0; Grading.On = on; });
            UiKit.Choice(p, "Kare sınırı", Gfx.FpsNames, Gfx.Fps, Re(i => { Save.fps = i; Apply(); }));
            if (!Application.isEditor || Save.Testing)   // editörde ekran ayarı etkisiz; testte satırlar yine görünsün
            {
                UiKit.Choice(p, "Ekran", new[] { "Tam ekran", "Pencere" }, Gfx.Full ? 0 : 1, Re(i => Gfx.SetFull(i == 0)));
                var rs = Gfx.Resolutions(); int ri = rs.IndexOf(Gfx.Current);
                UiKit.Stepper(p, "Çözünürlük", $"{Gfx.Current.x} × {Gfx.Current.y}", ri > 0, ri < rs.Count - 1, Re(() => Gfx.StepRes(-1)), Re(() => Gfx.StepRes(1)));
            }

            UiKit.Gap(p, 6); UiKit.Txt(p, "KONTROLLER", 12, UiKit.Sec);
            string[] ctl = { "<b>W A S D</b>  yürü / sür", "<b>Shift</b>  koş / nitro", "<b>Boşluk</b>  zıpla / el freni", "<b>E</b>  bin, in, dükkana gir",
                             "<b>M</b>  büyük harita", "<b>C</b>  arabanı çağır", "<b>Esc / P</b>  duraklat", "<b>Tekerlek</b>  kamera uzaklığı", "<b>H</b>  korna", "<b>R</b>  radyo istasyonu (arabada)", "<b>F</b>  durakta otobüs / tramvay şoförü ol", "" };
            for (int k = 0; k < ctl.Length; k += 2)
            {
                var row = UiKit.Box(p, false, 8, TextAnchor.MiddleLeft); row.childForceExpandWidth = true;
                UiKit.Txt(row.transform, ctl[k], 13, UiKit.Sub, FontStyle.Normal); UiKit.Txt(row.transform, ctl[k + 1], 13, UiKit.Sub, FontStyle.Normal);
            }
            if (TouchControls.Active) UiKit.Sec_(p, "Dokunmatik: sol altta joystick, ekranı sürükleyerek bak · Zıpla/Fren, E, Harita, Nitro düğmeleri", 13);

            UiKit.Gap(p, 6); UiKit.Txt(p, "İLERLEME", 12, UiKit.Sec);
            UiKit.Sec_(p, $"{Save.n} yolculuk · {Save.cars.Count} araba · {Save.props.Count} mülk · kira {Mission.Fmt(Economy.Rent())}/dk · motor seviye {Save.Up.motor}", 14, UiKit.Ink);
            UiKit.Btn(p, resetArm ? "Emin misin? Tüm para ve eşyalar silinir · tekrar tıkla" : "İlerlemeyi sıfırla",
                Re(() => { if (!resetArm) resetArm = true; else { resetArm = false; ResetProgress(); } }), -1, 32, UiKit.Look.Ghost);
            if (!Application.isEditor) UiKit.Btn(p, "Oyundan çık", () => { Save.Persist(true); Application.Quit(); }, -1, 32, UiKit.Look.Ghost);
        }

        /// <summary>JS: #reset — ayarlar korunur, geri kalan her şey varsayılana döner; sahip olunan araba kaldırılır.</summary>
        public static void ResetProgress()
        {
            float sens = Save.sens; int snd = Save.snd, shd = Save.shd, gq = Save.gq, fps = Save.fps, wet = Save.wet, yan = Save.yan, hac = Save.hac, renk = Save.renk, rad = Save.rad; float rvol = Save.rvol;
            Save.Reset(); Save.sens = sens; Save.snd = snd; Save.shd = shd; Save.gq = gq; Save.fps = fps; Save.wet = wet; Save.yan = yan; Save.hac = hac; Save.renk = renk; Grading.On = renk != 0; Save.rad = rad; Save.rvol = rvol;
            var pl = FindAnyObjectByType<PlayerController>();
            if (pl)
            {
                ShopMenus.Dress(pl.hero);
                if (Cars.myCar != null) { if (pl.inCar && pl.pcar == Cars.myCar) pl.ExitCar(); Cars.Remove(Cars.myCar); }
            }
            Save.Persist(true);
            Hud.Toast("İlerleme sıfırlandı");
        }
    }
}
