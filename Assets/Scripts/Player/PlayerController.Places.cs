using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Ev, sinema, barlar ve otobüs (JS: enterHome/exitHome/sleepHome, enterCine/exitCine/sitBar/standBar,
    /// nearBus/nearStop/stopEta/boardBus/alightBus/busSeatNear/busSit/busStand/updateBusRide ve interaction'ın ilgili dalları).
    /// Durumlar: home (evde, y=-70), cine (sinemada, y=-110), bus (otobüste). Barda/sinemada oturma: sit.
    /// </summary>
    public partial class PlayerController
    {
        public const float BUSFARE = 3;
        public Interiors.Seat sit;                     // JS: pl.sit (bar ya da sinema koltuğu)
        public Car bus; public int deck; public BusInterior.BSeat bseat;
        float cineHint = -9;

        // ---------- ev ----------
        void EnterHome()
        {
            Interiors.Load(); Landmarks.I.LoadUnderground();
            ms = "home"; x = 20.4f; z = 32; y = Interiors.Home.y; vy = 0; face = Mathf.PI / 2;
            if (rig) { rig.yaw = -Mathf.PI / 2; rig.pitch = .35f; }
            Hud.Toast("Unterschlupf · evine hoş geldin");
        }
        void ExitHome()
        {
            var D = Interiors.Home.door; ms = "none"; x = D.x - .6f; z = D.z; y = GY(x, z); vy = 0; face = -Mathf.PI / 2;
            if (rig) rig.yaw = Mathf.PI / 2;
        }
        void SleepHome() { Clock.tod = 2f / 24; Hud.Toast("Güzel bir uyku · saat 08:00"); }

        // ---------- sinema ----------
        void EnterCine()
        {
            Interiors.Load(); Landmarks.I.LoadUnderground();
            ms = "cine"; sit = null; x = 172.5f; z = 1952; y = Interiors.Cine.fy; vy = 0; face = -Mathf.PI / 2;
            if (rig) { rig.yaw = Mathf.PI / 2; rig.pitch = .3f; }
            Hud.Toast("West Norwood Picturehouse · bilet ve büfe solda");
        }
        void ExitCine()
        {
            var D = Interiors.Cine.door; ms = "none"; sit = null; hero.g.SetActive(true); Cinema.showK = -1;
            x = D.x + 1.2f; z = D.z; y = GY(x, z); vy = 0; face = Mathf.PI / 2;
            if (rig) rig.yaw = -Mathf.PI / 2;
        }

        // ---------- müzeler (Unity'ye özel; ChunkManager.Museums.cs) ----------
        public ChunkManager.Museum museum;
        void EnterMuseum(ChunkManager.MusDoor d)
        {
            museum = ChunkManager.BuildMuseum(d); ms = "mus"; sit = null;
            var p = museum.P(0, museum.V - 4.2f); x = p.x; z = p.y; y = ChunkManager.MUS_Y + ChunkManager.MF; vy = 0; ground = true; face = Mathf.Atan2(-d.fx, -d.fz);
            if (rig) { rig.yaw = Mathf.Atan2(d.fx, d.fz); rig.pitch = .14f; }
            Hud.Toast(d.name + " · hoş geldin, giriş ücretsiz");
        }
        void ExitMuseum()
        {
            var d = museum.door; ChunkManager.DropMuseum(museum); museum = null; ms = "none"; Hud.Toast(null);
            var p = d.At; x = p.x; z = p.y; y = d.y; vy = 0; ground = true; face = Mathf.Atan2(d.fx, d.fz);
            if (rig) { rig.yaw = face + Mathf.PI; rig.pitch = .3f; }
        }

        // ---------- oturma (bar taburesi, sinema koltuğu) ----------
        void SitBar(Interiors.Seat S)
        {
            sit = S;
            if (rig) { rig.yaw = S.face + Mathf.PI; rig.pitch = S.cine ? -.12f : .12f; }
            Hud.Toast(S.bar + " · oturdun · kalkmak için E ya da yürü");
        }
        void StandBar()
        {
            var S = sit; sit = null; if (S == null) return;
            if (S.cine) { x = S.x - .95f; z = S.z; y = Interiors.CineY(x, z); vy = 0; return; }
            x = S.x - Mathf.Sin(S.face) * .55f; z = S.z - Mathf.Cos(S.face) * .55f; y = GY(x, z); vy = 0;
        }
        /// <summary>Otururken: yürümeye ya da zıplamaya basınca kalk, yoksa oturuş pozu. JS: updateFoot'un pl.sit dalı.</summary>
        bool UpdateSit()
        {
            if (sit == null) return false;
            GameInput.Move(out float il);
            if (il > .3f || GameInput.Jump) { StandBar(); return false; }
            var S = sit; x = S.x; z = S.z; y = S.y - .8f; vy = 0; ground = true; face = S.face;
            Person.RotX(hero.legL, -1.45f); Person.RotX(hero.legR, -1.45f); Person.RotX(hero.armL, -.45f); Person.RotX(hero.armR, -.45f);
            hero.Place(x, y, z, face); return true;
        }

        // ---------- otobüs ----------
        static Vector2 BusDoorW(Car c, float dz) { float s = Mathf.Sin(c.h), k = Mathf.Cos(c.h); return new Vector2(c.x + 1.6f * k + dz * s, c.z - 1.6f * s + dz * k); }
        public Car NearBus()
        {
            foreach (var c in Traffic.buses)
            {
                if (c.dw <= .3f) continue;
                foreach (float dz in new[] { 4f, .3f }) { var p = BusDoorW(c, dz); if (Hypot(p.x - x, p.y - z) < 2.6f) return c; }
            }
            return null;
        }
        Traffic.BusStop NearStop()
        {
            foreach (var S in Traffic.BSTOPS) if (Mathf.Abs(S.px - x) < 3.4f && Mathf.Abs(S.pz - z) < 3.4f) return S;
            return null;
        }
        static string StopEta(Traffic.BusStop S)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (int q = 0; q < S.li.Length; q++)
            {
                var R = Traffic.BLINES[S.li[q]]; float best = 1e9f;
                foreach (var c in Traffic.buses)
                {
                    if (c.li != S.li[q]) continue;
                    float t = c.dw > 0 && Mathf.Abs(c.s - S.s[q]) < 1 ? 0 : Mod(S.s[q] - c.s, R.L) / 7.5f + Mathf.Max(0, c.dw);
                    if (t < best) best = t;
                }
                parts.Add(R.no + (best < 1 ? " · kapıda" : " · ~" + Mathf.RoundToInt(best) + " sn"));
            }
            return string.Join("  |  ", parts);
        }
        public static string StopName(Traffic.BusLine Ln, int k) => Traffic.BSTOPS[Ln.stopI[k]].name;

        public void BoardBus(Car c)
        {
            if (!Save.Spend(BUSFARE)) return;
            var f = BusDoorW(c, 4); var m = BusDoorW(c, .3f);
            ms = "bus"; bus = c; bseat = null; deck = 0; rx = .7f; rz = Hypot(f.x - x, f.y - z) < Hypot(m.x - x, m.y - z) ? 4 : .3f; bob = 0; sit = null;
            hero.g.SetActive(false); BusInterior.Attach(c);
            if (rig) { rig.yaw = Mathf.PI; rig.pitch = .05f; }
            var Ln = Traffic.BLINES[c.li];
            Hud.Toast($"{Ln.no} · {Ln.dest} hattı · Sonraki durak: {StopName(Ln, (c.si + 1) % Ln.stopS.Length)}");
        }
        public void AlightBus()
        {
            var c = bus; float s = Mathf.Sin(c.h), k = Mathf.Cos(c.h), dz = rz > 2 ? 4 : .3f;
            BusInterior.Detach(c);
            ms = "none"; bus = null; bseat = null; x = c.x + 4.2f * k + dz * s; z = c.z - 4.2f * s + dz * k; y = GY(x, z); vy = 0; ground = true; hero.g.SetActive(true);
            if (rig) { rig.yaw = c.h - Mathf.PI / 2; rig.pitch = .3f; }
            Hud.Toast(StopName(Traffic.BLINES[c.li], c.cur));
        }
        BusInterior.BSeat BusSeatNear()
        {
            BusInterior.BSeat b = null; float bd = .95f;
            foreach (var s in BusInterior.seats) { if (s.deck != deck) continue; float d = Hypot(s.x * .5f - rx, s.z - rz); if (d < bd) { bd = d; b = s; } }
            return b;
        }
        void BusSit(BusInterior.BSeat s) { bseat = s; if (rig) { rig.yaw = Mathf.PI; rig.pitch = .05f; } Hud.Toast("Oturdun · kalkmak için E"); }
        void BusStand() { var s = bseat; bseat = null; rx = Mathf.Sign(s.x) * .35f; rz = s.z + .3f; }

        /// <summary>Otobüste yürüme: alt katta koridor ve kapılar, üst katta koridor. JS: updateBusRide.</summary>
        void UpdateBusRide(float dt)
        {
            var c = bus; x = c.x; z = c.z; y = .25f; if (bseat != null) return;
            float yaw = rig ? rig.yaw : 0; var inp = GameInput.Move(out float il);
            float fx = -Mathf.Sin(yaw), fz = -Mathf.Cos(yaw), rxx = Mathf.Cos(yaw), rzz = -Mathf.Sin(yaw), sp = GameInput.Sprint ? 3 : 1.7f;
            float nx = rx + (fx * inp.y + rxx * inp.x) * sp * dt, nz = rz + (fz * inp.y + rzz * inp.x) * sp * dt;
            if (deck == 1) { nz = Clamp(nz, -2.9f, 4.9f); nx = Clamp(nx, -.45f, .45f); }
            else { nz = Clamp(nz, -3, 4.6f); bool dr = Mathf.Abs(nz - 4) < .62f || Mathf.Abs(nz - .3f) < .62f; nx = Clamp(nx, nz > 3.05f ? -.3f : -.45f, dr ? 1.1f : .45f); }
            rx = nx; rz = nz; if (il > .1f) bob += dt * sp * 5;
        }

        /// <summary>Ev/sinema/otobüs/bar için E tuşunun işi; ilgisizse null. JS: interaction'ın ilgili dalları.</summary>
        Act? PlaceInteraction()
        {
            if (ms == "cine")
            {
                var C = Interiors.Cine; var F = Cinema.ticket >= 0 ? C.films[Cinema.ticket] : null;
                if (sit != null) return F != null ? new Act { text = $"{F.name} oynuyor · E sonuna kadar izle · yürü: kalk", fn = () => Cinema.Watch(Cinema.ticket) } : new Act { text = "Bilet yok, film başlamıyor · E kalk", fn = StandBar };
                if (Hypot(x - C.din.x, z - C.din.z) < 1.8f) return new Act { text = "E  dışarı çık · Norwood High Street", fn = ExitCine };
                if (Hypot(x - C.desk.x, z - C.desk.z) < 2.4f) return new Act { text = "E  Bilet & büfe", fn = () => Hud.OpenMenu("sinema") };
                var s = x < C.fx ? Interiors.NearCineSeat(x, z) : null;
                if (s != null) return new Act { text = "E  koltuğa otur" + (F != null ? " · film başlasın" : ""), fn = () => SitBar(s) };
                return new Act { text = F != null ? $"Biletin var · {F.name} · Salon 1'e geç, boş bir koltuğa otur" : "West Norwood Picturehouse · bilet için büfeye git" };
            }
            if (ms == "mus" && museum != null)
            {
                if (museum.AtExit(x, z)) return new Act { text = "E  dışarı çık", fn = ExitMuseum };
                var e = museum.Near(x, z); if (e != null) return new Act { text = "E  incele · " + e.name, fn = () => Hud.Toast(e.name + ": " + e.info, 8) };
                return new Act { text = museum.door.name + " · eserlere yaklaş" };
            }
            if (ms == "home")
            {
                var Hm = Interiors.Home;
                if (Hypot(x - Hm.din.x, z - Hm.din.z) < 1.8f) return new Act { text = "E  dışarı çık", fn = ExitHome };
                if (Hypot(x - Hm.bed.x, z - Hm.bed.z) < 2.6f) return new Act { text = "E  yatakta uyu · sabah 08:00 olur", fn = SleepHome };
                return new Act { text = "Unterschlupf · evindesin, burası güvenli" };
            }
            if (ms == "bus")
            {
                var c = bus; var Ln = Traffic.BLINES[c.li]; bool open = c.dw > .3f; string here = StopName(Ln, c.cur), nx = StopName(Ln, c.si), info = open ? "Durak: " + here : "Sonraki durak: " + nx;
                if (bseat != null) return new Act { text = $"{Ln.no} · {info} · E kalk", fn = BusStand };
                if (deck == 0 && open && rx > .6f) return new Act { text = "E  in · " + here, fn = AlightBus };
                if (deck == 0 && rz > 3.2f && rx < .15f) return new Act { text = $"E  direksiyona geç · {Ln.no} şoförü ol", fn = () => Shift.StartBus(this, c) };
                if (deck == 0 && rz < -2.55f) return new Act { text = "E  merdivenden üst kata çık", fn = () => { deck = 1; rz = -2.3f; rx = -.2f; } };
                if (deck == 1 && rz < -2.5f) return new Act { text = "E  merdivenden alt kata in", fn = () => { deck = 0; rz = -2.4f; rx = .2f; } };
                var s = BusSeatNear(); if (s != null) return new Act { text = "E  boş koltuğa otur · " + info, fn = () => BusSit(s) };
                return new Act { text = $"{Ln.no} {Ln.dest} · {info}{(deck == 0 && open ? " · inmek için kapıya yürü" : "")}" };
            }
            if (ms != "none" || inCar) return null;
            if (sit != null) return new Act { text = sit.bar + " · E kalk", fn = StandBar };
            {
                var b = NearBus(); if (b != null) { var Ln = Traffic.BLINES[b.li]; return new Act { text = $"E  {Ln.no} otobüsüne bin · {Ln.dest} · {Fmt(BUSFARE)} · F şoför ol", fn = () => BoardBus(b) }; }
                var S = NearStop(); if (S != null) return new Act { text = $"Otobüs durağı · {S.name} · {StopEta(S)}" };
            }
            var bs = Interiors.NearBarSeat(x, z); if (bs != null) return new Act { text = "E  otur · " + bs.bar, fn = () => SitBar(bs) };
            var md = ChunkManager.NearMuseum(x, y, z); if (md != null) return new Act { text = "E  " + md.name + " · içeri gir", fn = () => EnterMuseum(md) };
            var Cd = Interiors.Cine.door; if (Hypot(x - Cd.x, z - Cd.z) < 3.6f) return new Act { text = "E  West Norwood Picturehouse · içeri gir", fn = EnterCine };
            var Hd = Interiors.Home.door; if (Hypot(x - Hd.x, z - Hd.z) < 2.6f) return new Act { text = "E  Unterschlupf · evine gir", fn = EnterHome };
            return null;
        }
    }
}
