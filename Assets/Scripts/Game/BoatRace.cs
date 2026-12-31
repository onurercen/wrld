using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Thames tekne yarışı (Unity'ye özel): Westminster iskelesindeki kulübede E ile kayıt (£25), üç rakip, dokuz şamandıra kapısı, bitiş Greenwich'te.
    /// W gaz, S geri, A/D dümen, Shift nitro (araba yükseltmesinden bağımsız, yolda dolar). Kaçırılan her kapı +3 sn. Oyuncu durumu: ms "boat".
    /// Hareket Vehicles/BoatSim.cs, parkur Course, görünen parçalar World/RiverWorld.cs.
    /// </summary>
    public static class BoatRace
    {
        public enum Phase { None, Count, Race, Done }
        public static Phase phase; public static bool On => phase != Phase.None;
        public const float FEE = 25, MISS = 3; static readonly float[] PRIZE = { 300, 140, 60, 0 }; const float RECORD = 100;
        static readonly float[] SKILL = { 1.02f, .96f, .9f };

        /// <summary>Sıradaki kapı (Course.Gates sırası) ve kaçırılan kapı sayısı.</summary>
        public static int next, missed; public static float t, nitro, cd, doneT, total; public static int place; public static bool boosting;
        static readonly BoatPilot[] ai = new BoatPilot[3]; static BoatPilot auto; static readonly float[] fin = new float[3]; static float hitT;

        public static BoatSim Me => RiverWorld.I.boats[RiverWorld.ME].sim;
        public static Vector2 Goal => Course.Gates[Mathf.Min(next, Course.Gates.Length - 1)].p;

        /// <summary>Yeni oyun/Play başında (domain reload kapalı).</summary>
        public static void Reset() { phase = Phase.None; next = missed = 0; boosting = false; auto = null; }

        public static string Time_(float s) { int d = Mathf.RoundToInt(s * 10); return $"{d / 600}:{d / 10 % 60:00}.{d % 10}"; }

        /// <summary>Kıyıdaki kulübede yaya için; başka yerde null.</summary>
        public static PlayerController.Act? AtKiosk(PlayerController pl)
        {
            if (!RiverWorld.I || pl.ms != "none" || pl.inCar || pl.sit != null) return null;
            var k = Thames.Kiosk; if (Hypot(pl.x - k.x, pl.z - k.y) > 2.6f) return null;
            return new PlayerController.Act { text = $"E  Thames tekne yarışı · {Mission.Fmt(FEE)}{(Save.tb > 0 ? " · en iyi " + Time_(Save.tb) : "")}", fn = () => Start(pl) };
        }

        public static PlayerController.Act Interaction(PlayerController pl)
        {
            if (phase == Phase.Race && Me.Speed < 2.5f && t > 3) return new PlayerController.Act { text = "E  yarışı bırak", fn = () => { Leave(pl); Hud.Toast("Yarışı bıraktın"); } };
            return new PlayerController.Act { text = phase == Phase.Count ? "W gaz · A/D dümen · Shift nitro · parlayan şamandıraların arasından geç" : null };
        }

        public static void Start(PlayerController pl)
        {
            if (On || !RiverWorld.I || !Save.Spend(FEE)) return;
            Mission.Suspend(); var R = RiverWorld.I; var d = Thames.Dir(Course.StartS); float h = Mathf.Atan2(d.x, d.y); int r = 0;
            for (int g = 0; g < Course.GRID.Length; g++)
            {
                bool me = g == Course.GRIDME; int k = me ? RiverWorld.ME : r++; var p = Thames.At(Course.StartS, Course.GRID[g]); var b = R.boats[k]; b.Put(p.x, p.y, h); b.Crew(true);
                if (me) auto = new BoatPilot(b.sim, Course.Line(1, 0), .9f); else { ai[k] = new BoatPilot(b.sim, Course.Line(k, Course.GRID[g]), SKILL[k]); fin[k] = 0; }
            }
            phase = Phase.Count; cd = 3.6f; t = 0; next = missed = 0; nitro = 1; boosting = false; place = 0; hitT = 0; R.Next(0);
            pl.ms = "boat"; pl.vy = 0; pl.ground = true; pl.hero.g.SetActive(false); pl.Look(h + Mathf.PI, .26f); Follow(pl); Sfx.Door();
        }

        static void Follow(PlayerController pl) { var b = Me; pl.x = b.x; pl.z = b.z; pl.y = WY; pl.face = b.h; Hud.Speed = b.Speed * 3.6f; Hud.Nitro = nitro; }

        /// <summary>Kaçıncı (1–4).</summary>
        public static int Rank() { int n = 1; for (int k = 0; k < 3; k++) if (fin[k] > 0 || ai[k].b.s > Me.s) n++; return n; }

        /// <summary>Her kare, ms "boat" iken (PlayerController.Update).</summary>
        public static void Drive(PlayerController pl, float dt)
        {
            if (!On || !RiverWorld.I) { pl.ms = "none"; pl.hero.g.SetActive(true); return; }
            var me = Me;
            if (phase == Phase.Count)
            {
                int a = Mathf.CeilToInt(cd); cd -= dt; int b = Mathf.CeilToInt(cd);
                if (cd <= 0) { phase = Phase.Race; Hud.Toast("BAŞLA!", 1.2f); Hud.Chime(); } else if (b != a && b <= 3) { Hud.Toast(b.ToString(), .95f); Sfx.Tick(); }
                Follow(pl); return;
            }
            float s0 = me.s; t += dt;
            if (phase == Phase.Race)
            {
                var inp = GameInput.Move(out _); float thr = GameInput.Jump ? -1 : inp.y; boosting = GameInput.Sprint && nitro > 0 && thr > .1f && (boosting || nitro > .08f);
                nitro = boosting ? Mathf.Max(0, nitro - dt * .26f) : Mathf.Min(1, nitro + dt * .055f); me.Step(dt, thr, inp.x, boosting ? 1.55f : 1);
            }
            else { boosting = false; auto.Step(dt, me.s); }
            for (int k = 0; k < 3; k++) { ai[k].Step(dt, me.s); if (fin[k] == 0 && ai[k].b.s >= Course.FinishS) fin[k] = t; }
            for (int i = 0; i < 4; i++) for (int j = i + 1; j < 4; j++) BoatSim.Touch(RiverWorld.I.boats[i].sim, RiverWorld.I.boats[j].sim);
            hitT -= dt; if (me.hit > 2.5f && hitT <= 0) { hitT = .3f; Sfx.Crash(me.hit); pl.shake = Mathf.Max(pl.shake, Mathf.Min(.4f, me.hit * .03f)); }
            Follow(pl);
            if (phase == Phase.Race) Gates(me);
            else if ((doneT -= dt) <= 0) Result(pl);
        }

        static void Gates(BoatSim me)
        {
            var G = Course.Gates; if (me.s < G[next].s) return;
            bool last = next == G.Length - 1, ok = last || Mathf.Abs(me.lat - G[next].lat) <= G[next].hw;
            if (!ok) { missed++; Hud.Toast($"Kapıyı kaçırdın · +{MISS:0} sn"); } else if (!last) Sfx.Tick();
            next++; RiverWorld.I.Next(next); if (!last) return;
            // sıralama cezalı süreyle; henüz varmamış rakibin süresi kalan yolundan kestirilir
            total = t + missed * MISS; place = 1; for (int k = 0; k < 3; k++) if ((fin[k] > 0 ? fin[k] : t + (Course.FinishS - ai[k].b.s) / 25) < total) place++;
            phase = Phase.Done; doneT = 3.2f; Hud.Chime(); Hud.Toast($"Bitiş! {place}. oldun · {Time_(total)}", 3);
        }

        static void Result(PlayerController pl)
        {
            bool rec = Save.tb <= 0 || total < Save.tb - .05f, beat = rec && Save.tb > 0; float sum = PRIZE[place - 1] + (beat ? RECORD : 0);
            if (rec) Save.tb = total; if (place == 1) Save.tw++; Save.m += sum; if (sum > 0) Sfx.Cash();
            string sub = $"Süre {Time_(total)}{(missed > 0 ? $" ({missed} kapı cezası dahil)" : "")}{(beat ? " · yeni rekor!" : rec ? "" : " · en iyi " + Time_(Save.tb))}{(sum > 0 ? " · " + Mission.Fmt(sum) : "")}";
            Hud.Overlay(place == 1 ? "Yarışı kazandın!" : place + ". oldun", sub, 4, () => { }); Leave(pl);
        }

        /// <summary>İskeleye dön (bitişte ya da yarış bırakılınca).</summary>
        public static void Leave(PlayerController pl)
        {
            phase = Phase.None; boosting = false; var R = RiverWorld.I; R.Next(-1); R.Moor(); Hud.Nitro = -1; Hud.Speed = 0;
            var k = Thames.Kiosk; var d = Thames.Dir(Thames.PierS); pl.ms = "none"; pl.x = k.x; pl.z = k.y; pl.y = GY(k.x, k.y); pl.vy = 0; pl.ground = true; pl.face = Mathf.Atan2(-d.y, d.x);
            pl.hero.g.SetActive(true); pl.hero.Animate(0, 0); pl.hero.Place(pl.x, pl.y, pl.z, pl.face); pl.Look(pl.face + Mathf.PI, .3f);
            ChunkManager.I.UpdateChunks(pl.x, pl.z, 200);   // 1,4 km geri: çevre hemen kurulsun
        }

        public static string Text() => phase == Phase.Count ? "Thames yarışı · Westminster → Greenwich" : phase == Phase.Done ? $"Bitiş · {place}. · {Time_(total)}"
            : $"{Rank()}. / 4 · {(next < Course.Gates.Length - 1 ? $"Kapı {next + 1}/{Course.Gates.Length - 1}" : "Bitişe")} · {Mathf.RoundToInt(Mathf.Max(0, Course.Gates[next].s - Me.s))} m · {Time_(t)}{(missed > 0 ? $" +{missed * MISS:0} sn" : "")}";
    }
}
