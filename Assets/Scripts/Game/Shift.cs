using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Otobüs/tramvay şoförlüğü (Unity'ye özel). Duraktaki otobüste ya da tramvayda F (içindeyken otobüsün önünde E, giderken tramvayda E).
    /// Otobüs: hat otobüsü yapay zekâdan alınır, serbest sürülür (PlayerController.Drive.cs; inCar, ms "none").
    /// Tramvay: rayda kalır, yalnız gaz/fren (Tramlink.Drive; ms "tram").
    /// Durakta hizalanıp durunca kapılar açılır, yolcular iner/biner, ücret yazılır: 30 + binen başına 8, tarifeye uyunca +30,
    /// çarpma/savrulma başına −15; durağı kaçırmak −40; hattın bütün durakları tamamlanınca durak başına +40.
    /// Vardiya bitince araç hattına döner (hattan uzakta bırakılan otobüs, oyuncu 200 m uzaklaşınca).
    /// </summary>
    public static class Shift
    {
        public enum Mode { None, Bus, Tram }
        public static Mode mode;
        public static bool On => mode != Mode.None;
        public static bool BusOn => mode == Mode.Bus;
        public static bool TramOn => mode == Mode.Tram;

        public static Car bus; public static Tramlink.Unit tram;
        static Traffic.BusLine R;
        public static int target, onboard, served, stopsDone, bumps; public static float earned, legT, legLim, prog, off;
        /// <summary>Kapılar açık: kalan süre (araç kıpırdamaz).</summary>
        public static float doorT;
        static float doorLen, pay, searchT; static int boards; static string payNote;
        static readonly List<Car> left = new List<Car>();   // hattan uzakta bırakılan otobüsler

        static int StopCount => BusOn ? R.stopS.Length : Tramlink.I.stops.Count;
        static float Len => BusOn ? R.L : Tramlink.I.L;
        static float StopS(int k) => BusOn ? R.stopS[k] : Tramlink.I.StopLead(k);
        static Vector2 At(float s) => BusOn ? Traffic.BusPos(R, s) : Tramlink.I.Pos(s, out _);
        static Vector2 DirAt(float s) { var d = At(s + 2) - At(s - 2); return d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.up; }
        static string LineName => BusOn ? R.no : "Tramlink";
        static string Name(int k) => BusOn ? PlayerController.StopName(R, k) : Tramlink.I.stops[k].name;
        /// <summary>Sıradaki durağa hat boyunca kalan yol.</summary>
        public static float Remaining => Mod(StopS(target) - prog, Len);
        /// <summary>Durağın yoldaki yeri (ok, harita, ışıklı işaret).</summary>
        public static Vector2 Goal => BusOn ? At(StopS(target)) : At(Tramlink.I.stops[target].s);
        public static string GoalName => Name(target);

        /// <summary>Yeni oyun/Play başında (domain reload kapalı).</summary>
        public static void Reset() { mode = Mode.None; bus = null; tram = null; doorT = 0; left.Clear(); pool.Clear(); wait.Clear(); leave.Clear(); mark = null; root = null; }

        // ---------- başlat / bitir ----------
        /// <summary>F: yakındaki/içindeki otobüs ya da tramvayın şoförü ol.</summary>
        public static void TryStart(PlayerController pl)
        {
            if (On) return;
            if (pl.ms == "bus" && pl.bus != null) { StartBus(pl, pl.bus); return; }
            if (pl.ms == "tram" && pl.tram != null) { StartTram(pl, pl.tram); return; }
            if (pl.ms != "none" || pl.inCar || pl.sit != null) return;
            var b = Parked(pl) ?? pl.NearBus(); if (b != null) { StartBus(pl, b); return; }
            var T = Tramlink.I; if (T == null || !T.Ready) return;
            var u = T.BoardableAt(T.StopAt(pl.x, pl.z)); if (u != null) StartTram(pl, u);
        }
        /// <summary>Yanında durulan, bırakılmış otobüs.</summary>
        public static Car Parked(PlayerController pl)
        {
            foreach (var c in left) { float x = pl.x, z = pl.z; if (Traffic.BusPush(c, ref x, ref z, 3.4f)) return c; }
            return null;
        }

        public static void StartBus(PlayerController pl, Car c)
        {
            if (pl.ms == "bus") { BusInterior.Detach(c); pl.ms = "none"; pl.bus = null; pl.bseat = null; }
            Begin(Mode.Bus); bus = c; R = Traffic.BLINES[c.li]; bool parked = left.Remove(c);
            int next = c.dw > 0 && !parked ? (c.si + 1) % R.stopS.Length : c.si;
            c.ai = false; c.parked = false; c.dw = c.wait = c.ghost = 0; c.v = c.sp; prog = c.s; off = 0;
            pl.pcar = c; pl.inCar = true; pl.hero.g.SetActive(false); pl.Look(c.h + Mathf.PI, .32f);
            SetTarget(next); Hud.Toast($"{R.no} hattının şoförüsün · İlk durak: {Name(next)}");
        }
        public static void StartTram(PlayerController pl, Tramlink.Unit u)
        {
            Begin(Mode.Tram); tram = u; int next = u.dw > 0 ? (u.si + 1) % Tramlink.I.stops.Count : u.si;
            u.drv = true; u.dw = u.wait = u.ghost = 0; u.si = next; prog = u.s; off = 0;
            pl.ms = "tram"; pl.tram = u; pl.vy = 0; pl.ground = true; pl.hero.g.SetActive(false); pl.Look(u.Lead.h + Mathf.PI, .32f);
            SetTarget(next); Hud.Toast($"Tramvayın vatmanısın · W gaz, S fren · İlk durak: {Name(next)}");
        }
        static void Begin(Mode m)
        {
            Mission.Suspend(); Sfx.Door(); mode = m; earned = 0; served = stopsDone = bumps = 0; doorT = 0; onboard = Random.Range(4, 13);
        }

        public static void End(PlayerController pl)
        {
            if (!On) return;
            Vector2 at; float h;
            if (BusOn)
            {
                var c = bus; h = c.h; at = new Vector2(c.x + 4.2f * Mathf.Cos(h) + 3 * Mathf.Sin(h), c.z - 4.2f * Mathf.Sin(h) + 3 * Mathf.Cos(h));
                if (Water(at.x, at.y)) at = new Vector2(c.x - 3 * Mathf.Cos(h), c.z + 3 * Mathf.Sin(h));
                c.v = c.sp = 0; c.s = prog; c.si = target; pl.pcar = null; pl.inCar = false; Hud.Nitro = -1;
                var d = DirAt(prog);
                if (off < 6 && Mathf.Sin(h) * d.x + Mathf.Cos(h) * d.y > .5f) Resume(c); else { c.parked = true; left.Add(c); }
            }
            else
            {
                var u = tram; h = u.Mid.h; var sd = new Vector2(Mathf.Cos(h), -Mathf.Sin(h)); at = new Vector2(u.Mid.x, u.Mid.z) + sd * (RW + 1.4f - LANE);
                u.drv = false; u.sp = 0; if (doorT <= 0) u.dw = 0; pl.tram = null; pl.ms = "none";
            }
            pl.x = at.x; pl.z = at.y; foreach (var col in ChunkManager.I.NearCols(pl.x, pl.z)) col.PushOut(ref pl.x, ref pl.z, .45f);
            pl.y = GY(pl.x, pl.z); pl.vy = 0; pl.ground = true; pl.hero.g.SetActive(true); pl.hero.Animate(0, 0); pl.Look(h - Mathf.PI / 2, .3f);
            Sfx.Door(); Hud.Toast($"Vardiya bitti · {stopsDone} durak · {Mission.Fmt(earned)}");
            Clear(); if (mark) mark.SetActive(false); mode = Mode.None; bus = null; tram = null; doorT = 0;
        }

        /// <summary>Otobüsü hattına geri ver; olduğu yerden şeride kayarak girer (ox/oz).</summary>
        static void Resume(Car c)
        {
            var L = Traffic.BLINES[c.li]; var p = Traffic.BusPos(L, c.s); bool near = Hypot(c.x - p.x, c.z - p.y) < 7;
            c.ox = near ? c.x - p.x : 0; c.oz = near ? c.z - p.y : 0;
            int n = L.stopS.Length; c.si = (c.si - 1 + n) % n; c.cur = c.si; c.dw = 4;   // BusStep bekleme bitince si'yi ilerletir
            c.v = c.sp = 0; c.wait = c.ghost = 0; c.parked = false; c.ai = true;
        }

        // ---------- durak akışı ----------
        static void SetTarget(int k)
        {
            target = k; legT = 0; bumps = 0; float d = Remaining; legLim = JsRound(d / (BusOn ? 8.5f : 8f) + 14);
            if (BusOn) { bus.si = k; } else tram.si = k;
            Clear(); Build(); var g = Goal; mark.transform.position = Ct.W(g.x, GY(g.x, g.y), g.y); mark.SetActive(true);
            // bekleyen yolcular: kapıların geleceği yerde sıra
            boards = Random.Range(1, 7); var dir = StopDir(k); var side = new Vector2(dir.y, -dir.x); var kerb = g + side * (RW + .9f - LANE);
            for (int i = 0; i < boards; i++)
            {
                var p = BusOn ? kerb + dir * (3.6f - i * 1.0f) : kerb + dir * ((i % 2 == 0 ? 2.3f : -2.3f) + (i / 2 - 1) * .9f) + side * (.3f * (i / 2));
                wait.Add(new Walk { p = Take(), at = p, face = Mathf.Atan2(-side.x, -side.y), delay = (BusOn ? i : i / 2) * .55f });
            }
            foreach (var w in wait) { w.p.Animate(0, 0); w.p.Place(w.at.x, GY(w.at.x, w.at.y), w.at.y, w.face); }
        }
        static Vector2 StopDir(int k) => BusOn ? DirAt(R.stopS[k]) : Tramlink.I.stops[k].d;

        /// <summary>Hizalı ve durmuş: kapıları aç, ücreti hesapla.</summary>
        static void Open()
        {
            int alight = Random.Range(0, Mathf.Min(6, onboard) + 1); var dir = StopDir(target); var side = new Vector2(dir.y, -dir.x);
            for (int i = 0; i < alight; i++)
            {
                var d = Door(false, i); var to = d + side * 3.2f - dir * (1.5f + i * .6f);
                leave.Add(new Walk { p = Take(), at = d, to = to, delay = .5f + i * .5f });
            }
            onboard += boards - alight; doorLen = doorT = Mathf.Clamp(2.6f + Mathf.Max(boards, alight) * .55f, 3.5f, 6.5f);
            bool onTime = legT <= legLim; pay = Mathf.Max(0, 30 + 8 * boards + (onTime ? 30 : 0) - 15 * bumps);
            payNote = (onTime ? " · zamanında" : $" · {Mathf.CeilToInt(legT - legLim)} sn geç") + (bumps > 0 ? " · sarsıntı kesintisi" : "");
            Earn(pay); stopsDone++; served++;
            Hud.Chime(); Sfx.Door(); Sfx.Cash(); Hud.Toast($"{Name(target)} · {boards} bindi, {alight} indi · {Mission.Fmt(pay)}{payNote}");
            if (TramOn) { tram.cur = target; tram.dw = tram.dwT = doorLen; }
            mark.SetActive(false);
        }
        static void Earn(float m) { Save.m = Mathf.Max(0, Save.m + m); earned += m; }

        static void Depart()
        {
            doorT = 0; if (TramOn) tram.dw = 0; Sfx.Door(); string x = "";
            if (served >= StopCount) { float b = 40 * StopCount; Earn(b); served = 0; x = $"Tam tur ikramiyesi {Mission.Fmt(b)} · "; Hud.Chime(); }
            SetTarget((target + 1) % StopCount); Hud.Toast(x + "Sonraki durak: " + Name(target));
        }
        static void Missed()
        {
            string n = Name(target); Earn(-Mathf.Min(40, Save.m)); served = 0;
            SetTarget((target + 1) % StopCount); Hud.Toast($"{n} durağını kaçırdın · −₺ 40 · Sonraki: {Name(target)}");
        }

        /// <summary>Otobüs çarptı ya da tramvay virajda savruldu.</summary>
        public static void Bump(string why) { if (!On || doorT > 0) return; bumps++; if (why != null) Hud.Toast(why); }

        /// <summary>Her kare (oyun durmuyorken; PlayerController.Update).</summary>
        public static void Tick(PlayerController pl, float dt)
        {
            for (int i = left.Count - 1; i >= 0; i--)
                if (Hypot(left[i].x - pl.x, left[i].z - pl.z) > 200) { var c = left[i]; left.RemoveAt(i); Resume(c); c.ox = c.oz = 0; }
            if (!On) return;
            if (ring) ring.localScale = Vector3.one * (1 + Mathf.Sin(Time.time * 5) * .08f);
            if (BusOn) Track(dt); else prog = tram.s;
            if (doorT > 0)
            {
                doorT -= dt; float t = doorLen - doorT;
                for (int i = 0; i < wait.Count; i++) wait[i].Step(t, dt, Door(true, i));
                foreach (var w in leave) w.Step(t, dt, w.to);
                if (doorT <= 0) Depart();
                return;
            }
            legT += dt;
            if (BusOn)
            {
                var g = Goal; var d = StopDir(target); var r = new Vector2(bus.x, bus.z) - g; float u = Vector2.Dot(r, d), v = r.x * d.y - r.y * d.x;
                bool aligned = Mathf.Abs(u) < 5 && Mathf.Abs(v) < 2.6f && Mathf.Sin(bus.h) * d.x + Mathf.Cos(bus.h) * d.y > .85f;
                if (aligned && Mathf.Abs(bus.v) < .6f) { bus.v = 0; Open(); return; }
                float rem = Remaining; if (off < 12 && rem > R.L - 150 && rem < R.L - 25) Missed();
            }
            else
            {
                float rem = Remaining, L = Len; bool over = rem > L - 60;
                if ((rem < 4 || rem > L - 4) && tram.sp < .3f) { tram.sp = 0; Open(); }
                else if (over && rem < L - 4) Missed();
            }
        }

        /// <summary>Otobüsün hat üstündeki izdüşümü (prog) ve hattan uzaklığı (off).</summary>
        static void Track(float dt)
        {
            var p = new Vector2(bus.x, bus.z); float s0 = prog - 30, s1 = prog + 40, step = 2;
            if (off > 12)
            {   // hattan ayrıldı: durağa kadar olan bütün kesimde ara (kestirmeden dönebilir), seyrek
                if ((searchT -= dt) > 0) return; searchT = .25f; s0 = prog - 60; s1 = prog + Mathf.Min(Remaining, R.L - 100) + 40; step = 4;
            }
            float bd = 1e9f, bs = prog;
            for (float s = s0; s <= s1; s += step) { float d = (At(s) - p).sqrMagnitude; if (d < bd) { bd = d; bs = s; } }
            for (float q = step / 2; q > .1f; q /= 2) foreach (float s in new[] { bs - q, bs + q }) { float d = (At(s) - p).sqrMagnitude; if (d < bd) { bd = d; bs = s; } }
            off = Mathf.Sqrt(bd); if (off < 12) { prog = Mod(bs, R.L); bus.s = prog; }
        }

        // ---------- gösterge ----------
        public static string Text()
        {
            if (doorT > 0) return $"{LineName} · {Name(target)} · Yolcular iniyor / biniyor";
            float m = BusOn && off > 12 ? Hypot(Goal.x - bus.x, Goal.y - bus.z) : Remaining; if (m > Len - 30) m = 0;
            float t = legLim - legT; string warn = TramOn && Tramlink.I.CurveAhead(tram) ? " · VİRAJ, yavaşla!" : TramOn && Tramlink.I.CurveNear(tram) ? " · viraj, en çok 25 km/h" : BusOn && off > 25 ? " · hattan çıktın" : "";
            return $"{LineName} · {Name(target)} · {Mathf.RoundToInt(m)} m · {(t >= 0 ? Mathf.CeilToInt(t) + " sn" : "Geç " + Mathf.CeilToInt(-t) + " sn")} · {onboard} yolcu{warn}";
        }
        static float Speed => BusOn ? Mathf.Abs(bus.v) : tram.sp;
        public static PlayerController.Act Interaction(PlayerController pl)
        {
            if (doorT <= 0 && Speed > 1)
            {
                float rem = Remaining;
                return new PlayerController.Act { text = rem < 60 ? (BusOn ? "Yeşil işarete yanaş ve dur" : "Durakta dur") : null };
            }
            return new PlayerController.Act { text = $"E  vardiyayı bitir · kazanç {Mission.Fmt(earned)}", fn = () => End(pl) };
        }

        static float pathS = -1; static int pathT = -1;
        /// <summary>Haritadaki rota: araçtan durağa hat boyunca. Değişmediyse false.</summary>
        public static bool RoutePath(List<Vector2> o, bool force)
        {
            if (!force && pathT == target && Mathf.Abs(pathS - prog) < 2) return false;
            pathS = prog; pathT = target; o.Clear(); var c = BusOn ? bus : tram.Lead; o.Add(new Vector2(c.x, c.z));
            float d = Remaining; if (d > Len - 30) d = 0; float step = Mathf.Max(4, d / 150);
            for (float s = 0; s < d; s += step) o.Add(At(prog + s));
            o.Add(At(prog + d)); return true;
        }

        // ---------- yolcular ve işaret ----------
        class Walk
        {
            public Person p; public Vector2 at, to; public float face, delay, ph;
            public void Step(float t, float dt, Vector2 goal)
            {
                if (p == null || t < delay) return;
                if (!p.g.activeSelf) p.g.SetActive(true);
                var d = goal - at; float l = d.magnitude;
                if (l < .25f) { p.g.SetActive(false); pool.Add(p); p = null; return; }
                at += d / l * Mathf.Min(l, 2.6f * dt); ph += dt * 9; p.Animate(ph, .6f); p.Place(at.x, GY(at.x, at.y), at.y, Mathf.Atan2(d.x, d.y));
            }
        }
        static readonly List<Walk> wait = new List<Walk>(), leave = new List<Walk>(); static readonly List<Person> pool = new List<Person>();
        static GameObject mark; static Transform ring, root;
        static readonly int[] SHIRT = { 0x2e86de, 0xc0392b, 0x27ae60, 0xf5f6fa, 0x8e44ad, 0x7f8c8d, 0xe67e22 }, SKIN = { 0xf1c9a5, 0xd8a47f, 0x8d5a3b, 0xe0b08c };

        /// <summary>Kapının kaldırım yanı: otobüste önden binilir ortadan inilir, tramvayda orta gövdenin iki kapısı.</summary>
        static Vector2 Door(bool board, int i)
        {
            var c = BusOn ? bus : tram.Mid; float dz = BusOn ? (board ? 4 : .3f) : i % 2 == 0 ? 2.3f : -2.3f, s = Mathf.Sin(c.h), k = Mathf.Cos(c.h);
            return new Vector2(c.x + 1.55f * k + dz * s, c.z - 1.55f * s + dz * k);
        }
        static Person Take()
        {
            Build(); Person p;
            if (pool.Count > 0) { int i = Random.Range(0, pool.Count); p = pool[i]; pool.RemoveAt(i); }
            else p = Person.Make(root, SHIRT[Random.Range(0, SHIRT.Length)], 0x2d3a55, SKIN[Random.Range(0, SKIN.Length)], 0x2b1d14, true);
            p.g.SetActive(wait != null && doorT <= 0); return p;
        }
        static void Clear()
        {
            foreach (var l in new[] { wait, leave }) { foreach (var w in l) if (w.p != null) { w.p.g.SetActive(false); pool.Add(w.p); } l.Clear(); }
        }
        static void Build()
        {
            if (mark) return;
            root = new GameObject("Vardiya").transform; mark = Mission.Marker(root, Ct.Hex(0x3ee07a), out ring);
        }
    }
}
