using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Oyuncu (JS: pl + updateFoot + updateCar + enterCar/exitCar + interaction + callCar). Konum şehir koordinatlarında.
    /// Metro durumları PlayerController.Metro.cs'de; ev, sinema, bar ve otobüs PlayerController.Places.cs'de. Taksi görevleri: Game/Mission.cs. Henüz yok: dükkan menüleri (aşama 7).
    /// </summary>
    public partial class PlayerController : MonoBehaviour
    {
        public float x = 8.5f, y = .25f, z = B / 2, vy, face = Mathf.PI, ph;
        public bool ground = true;
        public Person hero;
        public bool inCar; public Car pcar;
        public float nitro = 1, shake;
        CameraRig rig;

        public const float Radius = .45f, Walk = 5.5f, Run = 11f, JumpV = 9f, Gravity = 28f;

        void Start()
        {
            rig = FindAnyObjectByType<CameraRig>();
            hero = Person.Make(transform, 0xffc928, 0x26324a, 0xf1c9a5, 0x2b1d14);
            hero.Place(x, y, z, face);
            ShopMenus.Dress(hero);   // kayıttaki tişört/kasket/gözlük (JS: dressHero)
            foreach (var o in hero.g.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = Metro.BOTH;  // salonda/peronda da görünsün
            InitMetro(); Interiors.Load();
            // JS başlangıcı: evin önünde park etmiş bir taksi; sahip olunan araba varsa onun da arkasında
            var t = Car.Make("sehir", null, true); t.x = RW - 1.1f; t.z = B / 2 - 7; t.ai = false; t.parked = true; t.h = 0; Cars.Add(t);
            if (Save.sel != null) Cars.PlaceOwned(Save.sel, RW - 1.1f, B / 2 + 7, 0, pcar);
        }

        void Update()
        {
            using var _perf = Perf.Player.Auto();
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (Hud.Busy) { Hud.Prompt = null; return; }   // menü ya da film perdesi açık (JS: paused())
            Clock.Tick(dt);
            ChunkManager.I.UpdateChunks(x, z, ChunkManager.I.budgetPerFrame);
            if (Input.GetKeyDown(KeyCode.E)) { var it = Interaction(); it.fn?.Invoke(); }
            if (Input.GetKeyDown(KeyCode.F)) Shift.TryStart(this);   // otobüs/tramvay şoförlüğü
            if (Input.GetKeyDown(KeyCode.C) && ms == "none" && !Shift.On) CallCar();
            if (ms == "boat") BoatRace.Drive(this, dt);
            else if (ms == "hall") UpdateHall(dt);
            else if (ms == "ride") UpdateRide(dt);
            else if (ms == "bus") UpdateBusRide(dt);
            else if (ms == "cable") { }   // kabin taşır (CableCar.Ride)
            else if (ms == "tram") UpdateTramRide();
            else if (Shift.BusOn) UpdateBusDrive(dt); else if (inCar) UpdateCar(dt); else UpdateFoot(dt);
            if (ms == "cine") Cinema.Update(dt, this); else if (ms == "mus") museum?.Tick(dt, x, z);
            Shift.Tick(this, dt);
            Mission.Update(this, dt);
            Economy.Tick(dt);   // tokluk/kafein, dakikalık kira (JS: updBuffs, rentT)
            var cur = Interaction(); Hud.Prompt = cur.text;
        }

        // ---------- etkileşim ----------
        public struct Act { public string text; public System.Action fn; }

        /// <summary>E tuşunun o an ne yapacağı (JS: interaction — şimdilik yalnızca arabalar).</summary>
        public Act Interaction()
        {
            if (Shift.On) return Shift.Interaction(this);
            if (BoatRace.On) return BoatRace.Interaction(this);
            var br = BoatRace.AtKiosk(this); if (br.HasValue) return br.Value;
            if (ms == "none" && !inCar && sit == null && Shift.Parked(this) is Car pb) return new Act { text = "E  direksiyona geç · hat şoförü", fn = () => Shift.StartBus(this, pb) };
            var ca = CableInteraction(); if (ca.HasValue) return ca.Value;
            var ta = TramInteraction(); if (ta.HasValue) return ta.Value;
            var pi = PlaceInteraction(); if (pi.HasValue) return pi.Value;
            if (ms == "none")
            {   // dükkanlar (JS: nearShop)
                var sh = ChunkManager.I.NearShop(x, z, inCar ? 5.5f : 3.5f);
                if (sh != null && ShopMenus.Has(sh.shop) && (!inCar || Mathf.Abs(pcar.v) < 3))
                    return new Act { text = "E  " + ShopMenus.Prompt(sh), fn = () => ShopMenus.Open(sh) };
            }
            if (ms != "none") return MetroInteraction();
            if (inCar) return new Act { text = "E  arabadan in", fn = ExitCar };
            var c = NearestCar();
            if (c != null) return new Act { text = "E  arabaya bin", fn = () => EnterCar(c) };
            return default;
        }

        Car NearestCar()
        {
            Car best = null; float bd = 4.5f;
            foreach (var c in Cars.all) { if (c.bl || c.bike) continue; float d = Hypot(c.x - x, c.z - z); if (d < bd) { bd = d; best = c; } }
            return best;
        }

        public void EnterCar(Car c)
        {
            c.ai = false; c.parked = false; c.v = c.sp; pcar = c; inCar = true; Sfx.Door(); hero.g.SetActive(false); Mission.OnEnterCar();
            if (rig) rig.yaw = c.h + Mathf.PI;
        }

        public void ExitCar()
        {
            if (Shift.On) { Shift.End(this); return; }
            var c = pcar; float rx = -Mathf.Cos(c.h), rz = Mathf.Sin(c.h);
            x = c.x + rx * 2.4f; z = c.z + rz * 2.4f;
            foreach (var col in ChunkManager.I.NearCols(x, z)) col.PushOut(ref x, ref z, .45f);
            c.parked = true; c.v = 0; c.sp = 0; pcar = null; inCar = false; Sfx.Door(); hero.g.SetActive(true);
            y = GY(x, z); vy = 0;
            Mission.OnExitCar();
        }

        /// <summary>C: arabanı en yakın sokak kenarına çağır (£25). JS: callCar.</summary>
        void CallCar()
        {
            if (Save.sel == null) { Hud.Toast("Önce galeriden bir araba al"); return; }
            if (inCar && pcar == Cars.myCar) { Hud.Toast("Zaten arabandasın"); return; }
            if (Cars.myCar != null && Hypot(Cars.myCar.x - x, Cars.myCar.z - z) < 40) { Hud.Toast("Araban hemen yanında"); return; }
            if (!Save.Spend(25)) return;
            float lx = Mod(x, B), lz = Mod(z, B), dx = Mathf.Min(lx, B - lx), dz = Mathf.Min(lz, B - lz), cx, cz, h;
            if (StreetZone.Park(x, z, out cx, out cz, out h)) { }   // organik sokak bölgesi
            else if (dx < dz) { float k = JsRound(x / B) * B, s = Mathf.Sign(x - k); if (x == k) s = 1; cx = k + s * (RW - 1.1f); cz = z + 4; h = 0; }
            else { float k = JsRound(z / B) * B, s = Mathf.Sign(z - k); if (z == k) s = 1; cz = k + s * (RW - 1.1f); cx = x + 4; h = Mathf.PI / 2; }
            Cars.PlaceOwned(Save.sel, cx, cz, h, pcar);
            Hud.Toast(CarKind.All[Save.sel].name + " geldi");
        }

        // ---------- yürüme ----------
        /// <summary>(ox, oz)'den (x, z)'ye çarpışarak ilerle. Yarıçaptan kısa parçalarla: düşük kare hızında koşarken kutunun içine
        /// düşüp başka kenarından fırlamasın. fy: ayak yüksekliği (basamaklar için).</summary>
        void Push(System.Collections.Generic.List<Col> near, float ox, float oz, float fy)
        {
            float sx = x - ox, sz = z - oz; int parts = Mathf.Max(1, Mathf.CeilToInt(Hypot(sx, sz) / (Radius * .8f)));
            x = ox; z = oz;
            for (int k = 0; k < parts; k++) { x += sx / parts; z += sz / parts; foreach (var c in near) if (c.Blocks(fy)) c.PushOut(ref x, ref z, Radius); }
        }

        void UpdateFoot(float dt)
        {
            if (UpdateSit()) return;
            float yaw = rig ? rig.yaw : 0;
            var inp = GameInput.Move(out float il);
            float fx = -Mathf.Sin(yaw), fz = -Mathf.Cos(yaw), rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw);
            float mx = fx * inp.y + rx * inp.x, mz = fz * inp.y + rz * inp.x;
            bool moving = il > .1f;
            float spd = (GameInput.Sprint ? Run : Walk) * Economy.RunMul;   // kafein: +%35

            float ox = x, oz = z;
            x += mx * spd * dt; z += mz * spd * dt;
            bool plat = ms == "platform", home = ms == "home", cine = ms == "cine", mus = ms == "mus" && museum != null;

            if (home)
            {
                foreach (var c in Interiors.homeCols) c.PushOut(ref x, ref z, .4f);
                var r = Interiors.Home.r; x = Clamp(x, r.x0 + .4f, r.x1 - .4f); z = Clamp(z, r.z0 + .4f, r.z1 - .4f);
            }
            else if (cine)
            {
                var C = Interiors.Cine;
                foreach (var c in Interiors.cineCols) c.PushOut(ref x, ref z, .4f);
                x = Clamp(x, C.box.x0 + .4f, C.box.x1 - .4f); z = Clamp(z, C.box.z0 + .4f, C.box.z1 - .4f);
                // bilet yoksa salona geçilmez
                if (Cinema.ticket < 0 && ox >= C.fx + .9f && x < C.fx + .9f) { x = ox; if (Time.time - cineHint > 2.5f) { cineHint = Time.time; Hud.Toast("Salona girmek için önce büfeden bilet al"); } }
            }
            else if (mus) { Push(museum.cols, ox, oz, y - ChunkManager.MUS_Y); museum.Clamp(ref x, ref z, Radius); }
            else if (!plat)
            {
                if (Water(x, z))
                {
                    if (!Water(ox, z)) x = ox;
                    else if (!Water(x, oz)) z = oz;
                    else { x = ox; z = oz; }
                }
                x = Clamp(x, LX0, LX1); z = Clamp(z, LZ0, LZ1);
            }
            if (plat)
            {
                // peronun ucundaki çıkış: Overground'da sokak merdiveni, metroda sarı kapıdan salona
                var A = Metro.ACC[acc]; var st = Metro.STN[A.st]; float qx = x - st.x, qz = z - st.z;
                if (Mathf.Abs(qx * st.dir.x + qz * st.dir.z - A.pu) < (A.over ? 1.4f : 1.15f) && qx * A.sv.x + qz * A.sv.z > st.pc + 1.35f)
                { if (A.over) OverToStair(acc); else EnterHall(acc, true); hero.Place(x, y, z, face); return; }
                ClampPlatform();
            }
            else if (!home && !cine && !mus)
            {
                Push(ChunkManager.I.NearCols(x, z), ox, oz, y);
                foreach (var c in Cars.all)
                {
                    if (c.bl) { Traffic.BusPush(c, ref x, ref z, Radius); continue; }
                    if (c.bike) { if (!c.Down) { var q = c.BikeAt; float ax = x - q.x, az = z - q.y, e = Hypot(ax, az); if (e < .8f && e > 1e-4f) { x = q.x + ax / e * .8f; z = q.y + az / e * .8f; } } continue; }
                    float dx = x - c.x, dz = z - c.z, d = Hypot(dx, dz);
                    if (d < 1.9f && d > 1e-4f) { x = c.x + dx / d * 1.9f; z = c.z + dz / d * 1.9f; }
                }
                if (StreetStairCheck()) { hero.Place(x, y, z, face); return; }
                // Unity'ye özel: stadyum tribünleri basamaklı zemin; 0,8 m'den yüksek basamak duvar gibi (yana kayarak)
                if (ChunkManager.StadiumFloor(x, z, y, out float sf) && sf - y > .8f)
                {
                    if (!(ChunkManager.StadiumFloor(x, oz, y, out sf) && sf - y > .8f)) z = oz;
                    else if (!(ChunkManager.StadiumFloor(ox, z, y, out sf) && sf - y > .8f)) x = ox;
                    else { x = ox; z = oz; }
                }
            }

            float g;
            if (plat) g = Metro.STN[Metro.ACC[acc].st].y;
            else if (home) g = Interiors.Home.y;
            else if (cine) g = Interiors.CineY(x, z);
            else if (mus) g = museum.Floor(x, z, y);
            else if (WellAt(x, z, out var wl)) g = Hall.StairY(wl.u);
            else if (OvAt(x, z, out var ov)) g = OvRamp(ov.u, ov.y, ov.h);
            else if (ChunkManager.StadiumFloor(x, z, y, out float sg)) g = sg;
            else if (ChunkManager.StepFloor(x, z, y, out float sp)) g = sp;   // Unity'ye özel: merdiven basamakları
            else g = GY(x, z);
            if (ground && GameInput.Jump) { vy = JumpV; ground = false; }
            vy -= Gravity * dt; y += vy * dt;
            if (y <= g || (ground && y - g < Col.CLIMB)) { y = g; vy = 0; ground = true; } else ground = false;

            if (moving)
            {
                float tf = Mathf.Atan2(mx, mz);
                face += Mathf.Atan2(Mathf.Sin(tf - face), Mathf.Cos(tf - face)) * Mathf.Min(1, dt * 12);
                ph += dt * spd * 1.5f;
            }
            hero.Animate(ph, moving ? .75f : 0);
            hero.Place(x, y, z, face);
        }

        // ---------- sürüş (JS: updateCar) ----------
        static readonly float[] AXLES = { 1.25f, -1.25f };
        void UpdateCar(float dt)
        {
            var c = pcar; var inp = GameInput.Move(out _); float ix = inp.x, iy = inp.y;
            bool hand = GameInput.Jump;
            bool boost = Save.Up.nitro > 0 && GameInput.Sprint && nitro > 0 && iy > 0;
            if (boost) nitro = Mathf.Max(0, nitro - dt * .35f); else nitro = Mathf.Min(1, nitro + dt * .07f);
            float mot = 1 + .1f * Save.Up.motor, max = c.st.max * mot * (boost ? 1.3f : 1), acc = c.st.acc * (1 + .15f * Save.Up.motor) * (boost ? 1.8f : 1), turn = c.st.turn * (Save.Up.grip > 0 ? 1.18f : 1);
            if (iy > .1f) c.v += (c.v < 0 ? 26 : acc) * iy * dt;
            else if (iy < -.1f) c.v += (c.v > .5f ? -28 : -10) * -iy * dt;
            else c.v -= Mathf.Sign(c.v) * Mathf.Min(Mathf.Abs(c.v), 4 * dt);
            if (hand) c.v -= Mathf.Sign(c.v) * Mathf.Min(Mathf.Abs(c.v), 30 * dt);
            if (c.v > max) c.v = Mathf.Max(max, c.v - 20 * dt);
            c.v = Mathf.Max(-9, c.v);
            float steer = -ix;
            c.h += steer * turn * Clamp(c.v / 7, -1, 1) * dt * (hand ? 1.5f : 1) * (Mathf.Abs(c.v) > 40 ? .75f : 1);
            c.Steer(steer * .45f);

            float ox = c.x, oz = c.z;
            c.x += Mathf.Sin(c.h) * c.v * dt; c.z += Mathf.Cos(c.h) * c.v * dt;
            var cols = ChunkManager.I.NearCols(c.x, c.z); bool hit = false;
            float fs = c.v == 0 ? 1 : Mathf.Sign(c.v);
            if (Water(c.x + Mathf.Sin(c.h) * 2 * fs, c.z + Mathf.Cos(c.h) * 2 * fs) || c.x < LX0 || c.x > LX1 || c.z < LZ0 || c.z > LZ1) { c.x = ox; c.z = oz; hit = true; }
            foreach (float k in AXLES)
            {
                float fx = Mathf.Sin(c.h) * k, fz = Mathf.Cos(c.h) * k, px = c.x + fx, pz = c.z + fz; bool any = false;
                foreach (var col in cols) any |= col.PushOut(ref px, ref pz, 1.1f);
                if (any) { hit = true; c.x = px - fx; c.z = pz - fz; }
            }
            foreach (var o in Cars.all)
            {
                if (o == c) continue;
                if (o.bike) { if (o.RunOver(c.x, c.z, c.h, 2.15f, .95f, c.v)) { Sfx.Crash(Mathf.Abs(c.v) * .4f); shake = Mathf.Max(shake, .15f); c.v *= .88f; } continue; }   // bisikletli arabayı durdurmaz, düşer
                if (o.bl) { if (Traffic.BusPush(o, ref c.x, ref c.z, 1.1f)) hit = true; continue; }
                float dx = c.x - o.x, dz = c.z - o.z, d = Hypot(dx, dz);
                if (d < 2.3f && d > 1e-4f) { c.x = o.x + dx / d * 2.3f; c.z = o.z + dz / d * 2.3f; hit = true; }
            }
            if (hit && Mathf.Abs(c.v) > 6) { Sfx.Crash(Mathf.Abs(c.v)); Mission.OnCrash(Mathf.Abs(c.v)); c.v *= c.kind == "dag" ? .3f : -.25f; shake = .4f; }
            else if (hit) c.v *= .6f;
            x = c.x; z = c.z; y = GY(c.x, c.z);
            Hud.Speed = Mathf.Abs(c.v) * 3.6f; Hud.Nitro = Save.Up.nitro > 0 ? nitro : -1;
        }
    }
}
