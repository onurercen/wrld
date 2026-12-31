using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Dokunmatik kontroller (JS: isTouch, #joy/#knob, .tb düğmeleri, canvas pointer sürükleme → look).
    /// Sol altta joystick (120 px, topuz en çok 45 px), sağ altta Zıpla (basılı tutunca el freni), E (etkileşim),
    /// Harita, arabada nitro yükseltmesi varsa Nitro. Ekranın geri kalanında sürüklemek kamerayı çevirir.
    /// Yayayken joystick sonuna kadar itilince koşar (JS: isTouch &amp;&amp; il &gt; .95).
    /// Mobil platformda hep açık; masaüstünde ilk dokunuşta açılır, dokunmadan klavye/fareye basılınca kapanır.
    /// Girdiyi GameInput okur; bu bileşen oyuncudan önce çalışır. Çizim HudUI'de (uGUI).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class TouchControls : MonoBehaviour
    {
        /// <summary>Testler için: dokunmatik düzeni zorla aç.</summary>
        public static bool Force;
        static bool seen;
        public static bool Active => Force || seen || Application.isMobilePlatform;

        // GameInput'un okuduğu durum
        public static Vector2 Joy; public static bool JumpHeld, Nos; static int jumpFrame = -9;
        public static bool JumpPulse => Time.frameCount - jumpFrame <= 1;   // çok kısa dokunuş da bir kare zıplatsın
        static Vector2 look;
        /// <summary>Bu karedeki sürükleme (px, y aşağı pozitif; JS look(dx, dy)).</summary>
        public static Vector2 Look => look;
        /// <summary>Yayayken (arabada değil) — tam itilmiş joystick koşturur.</summary>
        public static bool OnFoot;

        /// <summary>Arayüz ölçeği: JS'teki CSS pikseli (yoğun ekranda büyür).</summary>
        public static float S => HudUI.Scale;

        // ---------- yerleşim (GUI koordinatı: sol üst köşe 0, y aşağı) ----------
        public static Vector2 JoyCenter => new Vector2((24 + 60) * S, Screen.height - (40 + 60) * S);
        public const float JoyR = 60, KnobMax = 45, BtnR = 32;
        public enum Btn { None, Jump, Act, Map, Nos, Radio }
        /// <summary>Düğme merkezi (JS: right/bottom CSS değerleri, 64 px daire).</summary>
        public static Vector2 BtnCenter(Btn b)
        {
            float r = 0, bt = 0;
            switch (b) { case Btn.Jump: r = 26; bt = 110; break; case Btn.Act: r = 100; bt = 40; break; case Btn.Map: r = 26; bt = 190; break; case Btn.Nos: r = 100; bt = 120; break; case Btn.Radio: r = 100; bt = 194; break; }
            return new Vector2(Screen.width - (r + BtnR) * S, Screen.height - (bt + BtnR) * S);
        }
        public static bool NosShown => !OnFoot && !Shift.On && (Save.Up.nitro > 0 || BoatRace.On);
        static Btn HitBtn(Vector2 p)
        {
            foreach (var b in new[] { Btn.Jump, Btn.Act, Btn.Map, Btn.Nos, Btn.Radio })
                if ((b != Btn.Nos || NosShown) && (b != Btn.Radio || !OnFoot) && (p - BtnCenter(b)).magnitude <= BtnR * S) return b;
            return Btn.None;
        }

        // ---------- parmaklar ----------
        enum Role { Joy, Look, Btn, Ignore }
        class Finger { public Role role; public Btn btn; public Vector2 last; }
        readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
        int joyId = -1;
        PlayerController pl; CityMap map;

        // testler için sahte dokunuşlar (Input.touches yerine): Down/Move/Up sonraki karede Began/Moved/Ended olur
        class SimT { public Vector2 pos; public bool began = true, up; }
        static readonly Dictionary<int, SimT> sim = new Dictionary<int, SimT>();
        static bool simOn;
        /// <summary>GUI koordinatında (y aşağı) parmak bas / sürükle / kaldır.</summary>
        public static void SimDown(int id, Vector2 gui) { simOn = true; sim[id] = new SimT { pos = gui }; }
        public static void SimMove(int id, Vector2 gui) { if (sim.TryGetValue(id, out var t)) t.pos = gui; }
        public static void SimUp(int id) { if (sim.TryGetValue(id, out var t)) t.up = true; }
        public static void SimOff() { sim.Clear(); simOn = false; }

        readonly List<Touch> buf = new List<Touch>();
        List<Touch> Touches()
        {
            buf.Clear();
            if (simOn)
            {
                var done = new List<int>();
                foreach (var kv in sim)
                {
                    var t = kv.Value;
                    buf.Add(new Touch { fingerId = kv.Key, position = new Vector2(t.pos.x, Screen.height - t.pos.y), phase = t.began ? TouchPhase.Began : t.up ? TouchPhase.Ended : TouchPhase.Moved });
                    if (t.began) t.began = false; else if (t.up) done.Add(kv.Key);
                }
                foreach (var k in done) sim.Remove(k);
                return buf;
            }
            for (int k = 0; k < Input.touchCount; k++) buf.Add(Input.GetTouch(k));
            return buf;
        }

        void Start() { pl = FindAnyObjectByType<PlayerController>(); map = FindAnyObjectByType<CityMap>(); }

        void Update()
        {
            look = Vector2.zero;
            if (!pl) pl = FindAnyObjectByType<PlayerController>();
            OnFoot = !(pl && pl.Driving);
            var ts = Touches();
            if (ts.Count > 0 && !seen) { seen = true; Input.multiTouchEnabled = true; }
            // dokunmadan klavye/fare kullanılırsa masaüstü düzenine dön (dokunuşun taklit ettiği fare tıkı sayılmaz)
            if (seen && !Application.isMobilePlatform && !simOn && Input.touchCount == 0 && Input.anyKeyDown) seen = false;
            if (!Active) { ReleaseAll(); return; }
            if (Cursor.lockState == CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }   // dokunmatikte fare kilidi yok (JS: lock() isTouch'ta döner)
            if (Hud.Busy) { ReleaseAll(); return; }   // menü/harita/duraklatma: dokunuşlar IMGUI'ye

            foreach (var t in ts)
            {
                var p = new Vector2(t.position.x, Screen.height - t.position.y);
                fingers.TryGetValue(t.fingerId, out var f);
                if (t.phase == TouchPhase.Began)
                {
                    f = new Finger { last = p };
                    var b = HitBtn(p);
                    if (joyId < 0 && (p - JoyCenter).magnitude <= JoyR * S) { f.role = Role.Joy; joyId = t.fingerId; JoyMove(p); }
                    else if (b != Btn.None) { f.role = Role.Btn; f.btn = b; Press(b); }
                    else if (OverHudButton(p)) f.role = Role.Ignore;
                    else f.role = Role.Look;
                    fingers[t.fingerId] = f;
                    continue;
                }
                if (f == null) continue;
                bool end = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                switch (f.role)
                {
                    case Role.Joy: if (end) { joyId = -1; Joy = Vector2.zero; } else JoyMove(p); break;
                    case Role.Look: if (!end) look += (p - f.last) / S; break;
                    case Role.Btn: if (end) Release(f.btn, t.phase == TouchPhase.Ended && HitBtn(p) == f.btn); break;
                }
                f.last = p;
                if (end) fingers.Remove(t.fingerId);
            }
        }

        /// <summary>Mini harita ve altındaki saat/"Duraklat" düğmesi IMGUI'nin (simüle fare tıkı); bakış başlatmasın.</summary>
        static bool OverHudButton(Vector2 p) { var r = CityMap.MiniRect; return p.x > r.x - 20 * S && p.y < r.yMax + 110 * S; }

        void JoyMove(Vector2 p)
        {
            var d = (p - JoyCenter) / S; float l = d.magnitude;
            if (l > KnobMax) d *= KnobMax / l;
            Joy = new Vector2(d.x / KnobMax, -d.y / KnobMax);
        }

        void Press(Btn b)
        {
            if (b == Btn.Jump) { JumpHeld = true; jumpFrame = Time.frameCount; }
            else if (b == Btn.Nos) Nos = true;
        }

        /// <summary>E ve Harita "click" gibi: parmak düğmenin üstünde kalkınca (JS: click).</summary>
        void Release(Btn b, bool click)
        {
            if (b == Btn.Jump) JumpHeld = false;
            else if (b == Btn.Nos) Nos = false;
            else if (click && b == Btn.Act && pl) { var it = pl.Interaction(); it.fn?.Invoke(); }
            else if (click && b == Btn.Radio) global::AsfaltSehir.Radio.Step(1);
            else if (click && b == Btn.Map) { if (!map) map = FindAnyObjectByType<CityMap>(); if (map && !Hud.Busy) map.OpenMap(); }
        }

        void ReleaseAll() { fingers.Clear(); joyId = -1; Joy = Vector2.zero; JumpHeld = Nos = false; }
    }
}
