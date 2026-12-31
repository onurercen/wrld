using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Ses sistemi. JS'de yalnız chime (WebAudio, üç sinüs) vardı; Unity'de bütün sesler açılışta koddan sentezlenir
    /// (ses dosyası yok): motor, rüzgâr/yol, lastik, nitro, korna, kapı, çarpma, adım, kasa, zil, şehir uğultusu,
    /// yer altı vınlaması, tren, kuş, uzak siren. Döngüler AudioSource.loop + pitch/volume ile sürülür.
    /// Ayar: Save.snd (PauseMenu.Apply → AudioListener.volume); duraklatınca AudioListener.pause (zil hariç).
    /// </summary>
    [DefaultExecutionOrder(300)]
    public class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }
        const int SR = 44100;
        const float TAU = Mathf.PI * 2;

        public static AudioClip cChime, cCash, cCrash, cDoor, cSiren, cTick;
        public static AudioClip[] cStep, cPave, cBird;
        public static AudioClip lEngine, lWind, lSkid, lNitro, lHorn, lCity, lHum, lTrain;

        AudioSource ui, fx, foot, engine, wind, skid, nitroS, horn, city, hum, train, trainNear, bird, siren;
        readonly AudioSource[] traf = new AudioSource[4]; readonly Car[] trafCar = new Car[4];
        AudioReverbFilter rev; AudioReverbPreset revNow = AudioReverbPreset.User;
        PlayerController pl; Transform lis;
        float rpm, trafT, birdT = 4, sirenT = 60, stepK = float.NaN; bool wasGround = true; int lastStep = -1;

        // ---------- dış arayüz ----------
        public static void Chime() { if (I) I.ui.PlayOneShot(cChime, .9f); }
        public static void Cash() { if (I) I.ui.PlayOneShot(cCash, .55f); }
        public static void Door() { if (I) I.fx.PlayOneShot(cDoor, .8f); }
        /// <summary>Kısa bip (yarış geri sayımı, geçilen kapı).</summary>
        public static void Tick() { if (I) I.ui.PlayOneShot(cTick, .5f); }
        /// <summary>Çarpma: v m/s cinsinden çarpma hızı.</summary>
        public static void Crash(float v) { if (I) { I.fx.pitch = Random.Range(.85f, 1.1f); I.fx.PlayOneShot(cCrash, Mathf.Min(.75f, .3f + v / 40)); } }

        /// <summary>Test günlüğü: döngülerin ses/perde durumu.</summary>
        public string State()
        {
            string F(AudioSource s) => $"{s.volume:F2}/{s.pitch:F2}";
            int n = 0; float tv = 0; for (int i = 0; i < traf.Length; i++) if (trafCar[i] != null) { n++; tv = Mathf.Max(tv, traf[i].volume); }
            return $"motor {F(engine)} rüzgâr {F(wind)} lastik {F(skid)} nitro {F(nitroS)} korna {F(horn)} şehir {F(city)} yeraltı {F(hum)} tren {F(train)} trenYakın {F(trainNear)} trafik {n} (en çok {tv:F2}) yankı {revNow} adım {(pl && OnPave() ? "kaldırım" : "yumuşak")}";
        }
        public void TestSiren() { sirenT = 0; }

        void Awake()
        {
            I = this;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Synth();
            ui = Src("Arayuz", null, false); ui.ignoreListenerPause = true;
            fx = Src("Efekt", null, false); foot = Src("Adim", null, false);
            engine = Src("Motor", lEngine, true); wind = Src("Ruzgar", lWind, true); skid = Src("Lastik", lSkid, true);
            nitroS = Src("Nitro", lNitro, true); horn = Src("Korna", lHorn, true);
            city = Src("Sehir", lCity, true); hum = Src("YerAlti", lHum, true); train = Src("Tren", lTrain, true);
            trainNear = Src("TrenYakin", lTrain, true, 6, 90);
            bird = Src("Kus", null, false, 4, 45); siren = Src("Siren", null, false);
            for (int i = 0; i < traf.Length; i++) traf[i] = Src("Trafik" + i, lEngine, true, 3, 45);
            Debug.Log($"[AsfaltSehir] ses: {sw.ElapsedMilliseconds} ms'de sentezlendi");
        }

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            var al = FindAnyObjectByType<AudioListener>();
            if (al) { lis = al.transform; rev = al.gameObject.AddComponent<AudioReverbFilter>(); rev.reverbPreset = AudioReverbPreset.Off; revNow = AudioReverbPreset.Off; }
        }

        AudioSource Src(string n, AudioClip c, bool loop, float min = 0, float max = 0)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false);
            var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.clip = c; s.loop = loop; s.dopplerLevel = 0;
            if (max > 0) { s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = min; s.maxDistance = max; }
            if (loop) { s.volume = 0; s.Play(); }
            return s;
        }

        static void Fade(AudioSource s, float vol, float pitch, float dt, float k = 6)
        {
            s.volume = Mathf.Lerp(s.volume, vol, 1 - Mathf.Exp(-dt * k));
            s.pitch = Mathf.Lerp(s.pitch, pitch, 1 - Mathf.Exp(-dt * k * 1.5f));
        }

        // ---------- her kare ----------
        void Update()
        {
            using var _perf = Perf.Sfx.Auto();
            if (!pl) return;
            float dt = Time.unscaledDeltaTime; bool busy = Hud.Busy || Time.timeScale == 0;
            string ms = pl.ms;
            int env = Metro.I != null ? Metro.I.EnvMode : -1; bool outdoor = env <= Metro.ENV_STREET;
            float night = DayNight.Night;
            if (rev)
            {
                var want = pl.inCar ? AudioReverbPreset.Off : env == Metro.ENV_UG ? AudioReverbPreset.StoneCorridor : env == Metro.ENV_HOME ? AudioReverbPreset.Livingroom : env == Metro.ENV_CINE ? AudioReverbPreset.Auditorium : env == Metro.ENV_MUS ? AudioReverbPreset.Stoneroom : AudioReverbPreset.Off;
                if (want != revNow) { rev.reverbPreset = want; revNow = want; }
            }

            // araba
            float eV = 0, eP = engine.pitch, wV = 0, wP = wind.pitch, sV = 0, nV = 0, hV = 0;
            if (!busy && pl.inCar && pl.pcar != null)
            {
                var c = pl.pcar; var K = c.st; float sp = Mathf.Abs(c.v), max = K.max * (1 + .1f * Save.Up.motor);
                var inp = GameInput.Move(out _);
                float r = Mathf.Clamp01(sp / max), g = Mathf.Min(r * 5, 4.999f); int gi = (int)g;   // 5 vites
                float want = gi == 0 ? .1f + .9f * (g - gi) : .3f + .7f * (g - gi);
                if (c.v < 0) want = .1f + Mathf.Clamp01(sp / 9) * .6f;
                bool thr = Mathf.Abs(inp.y) > .1f;
                if (thr && sp < 1) want = .35f;   // ilk kalkış: devir
                rpm = Mathf.Lerp(rpm, want, 1 - Mathf.Exp(-dt * (want < rpm ? 9 : 5)));
                float km = KindPitch(K);
                eP = km * (.7f + rpm * 2.1f); eV = .32f + (thr ? .26f : 0) + rpm * .12f;
                wV = Mathf.Pow(Mathf.Clamp01(sp / 45), 1.5f) * .55f; wP = .7f + sp / 70;
                if (GameInput.Jump && sp > 6) sV = Mathf.Clamp01((sp - 6) / 18) * .75f;
                else if (Mathf.Abs(inp.x) > .5f && sp > 22) sV = Mathf.Clamp01((sp - 22) / 18) * .4f;
                if (Save.Up.nitro > 0 && GameInput.Sprint && pl.nitro > 0 && inp.y > 0) nV = .55f;
                if (GameInput.Horn) hV = .7f;
            }
            else if (!busy && ms == "bus" && pl.bus != null)
            { float sp = Mathf.Abs(pl.bus.sp); eP = KindPitch(pl.bus.st) * (.75f + Mathf.Clamp01(sp / 14) * 1.3f); eV = .2f; wV = Mathf.Clamp01(sp / 20) * .12f; wP = .6f; }
            else if (!busy && BoatRace.On && RiverWorld.I)
            {   // tekne: kalın motor; gazda ve hızda yükselir, su gürültüsü rüzgârın yerinde
                float sp = BoatRace.Me.Speed, thr = BoatRace.phase == BoatRace.Phase.Race ? Mathf.Abs(GameInput.Move(out _).y) : 0;
                eP = .62f + Mathf.Clamp01(sp / 34) * 1.05f + thr * .22f; eV = .3f + thr * .2f; wV = Mathf.Pow(Mathf.Clamp01(sp / 30), 1.2f) * .6f; wP = .85f + sp / 55; if (BoatRace.boosting) nV = .5f; if (GameInput.Horn) hV = .5f;
            }
            else if (!busy && ms == "cable") { wV = .14f; wP = .55f; }
            else if (!busy && ms == "tram" && pl.tram != null) { float sp = pl.tram.sp; eP = .55f + Mathf.Clamp01(sp / 11) * .5f; eV = .08f + Mathf.Clamp01(sp / 11) * .1f; wV = Mathf.Clamp01(sp / 11) * .16f; wP = .5f; if (Shift.On && GameInput.Horn) hV = .5f; }   // elektrik motoru uğultusu
            Fade(engine, eV, eP, dt, 10); Fade(wind, wV, wP, dt); Fade(skid, sV, 1, dt, 12); Fade(nitroS, nV, 1, dt, 10); Fade(horn, hV, 1, dt, 30);

            // ortam
            Fade(city, busy || !outdoor ? 0 : (.3f - .1f * night) * (pl.inCar ? .55f : 1), 1, dt, 2);
            Fade(hum, busy ? 0 : env == Metro.ENV_UG ? .4f : 0, 1, dt, 2);
            Trains(dt, busy, ms, outdoor);
            Traffic(dt, busy, outdoor);
            if (!busy && outdoor && lis)
            {
                birdT -= dt; sirenT -= dt;
                if (birdT < 0) { birdT = Random.Range(2.5f, 8f); if (DayNight.Day > .4f && !pl.inCar) Spot(bird, cBird[Random.Range(0, cBird.Length)], Random.Range(.25f, .5f), Random.Range(.9f, 1.15f)); }
                if (sirenT < 0) { sirenT = Random.Range(70f, 160f); if (night > .5f) { siren.panStereo = Random.Range(-.7f, .7f); siren.PlayOneShot(cSiren, .16f); } }
            }

            // adımlar (Person.Animate: bacak salınımı sin(ph) → her π'de bir adım)
            bool walk = !pl.inCar && ms != "ride" && ms != "bus" && ms != "cable" && ms != "tram" && ms != "boat" && pl.hero != null && pl.hero.g.activeSelf;
            if (walk && !busy)
            {
                float k = Mathf.Floor(pl.ph / Mathf.PI);
                if (pl.ground && k != stepK && !float.IsNaN(stepK)) Step(GameInput.Sprint ? .5f : .32f);
                else if (pl.ground && !wasGround) Step(.6f);
                stepK = k;
            }
            else stepK = float.NaN;
            wasGround = pl.ground;
        }

        static float KindPitch(CarKind K) => K.bus ? .55f : K.id == "dag" ? .78f : K.sp ? 1.18f : 1;

        /// <summary>Oyuncu sokakta, taş zemin yüksekliğinde mi (merdiven, peron, tribün, iç mekân hariç).</summary>
        bool OnPave() => pl.ms == "mus" || pl.ms == "none" && (Mathf.Abs(pl.y - .25f) < .06f && ChunkManager.OnPavement(pl.x, pl.z) || ChunkManager.StepFloor(pl.x, pl.z, pl.y, out float sy) && Mathf.Abs(pl.y - sy) < .06f);   // taş basamaklar da

        void Step(float v)
        {
            bool pave = OnPave(); var set = pave ? cPave : cStep;
            int k = Random.Range(0, set.Length); if (k == lastStep) k = (k + 1) % set.Length;   // aynı klip art arda çalmasın
            lastStep = k; foot.pitch = pave ? Random.Range(.94f, 1.07f) : Random.Range(.9f, 1.12f);
            foot.PlayOneShot(set[k], v * (pave ? Random.Range(.85f, 1.05f) : 1));
        }

        void Spot(AudioSource s, AudioClip c, float v, float p)
        {
            float a = Random.Range(0, TAU), d = Random.Range(8f, 22f);
            s.transform.position = lis.position + new Vector3(Mathf.Cos(a) * d, Random.Range(3f, 8f), Mathf.Sin(a) * d);
            s.pitch = p; s.PlayOneShot(c, v);
        }

        void Trains(float dt, bool busy, string ms, bool outdoor)
        {
            var M = Metro.I;
            if (busy || M == null || lis == null) { Fade(train, 0, 1, dt); Fade(trainNear, 0, 1, dt); return; }
            if (ms == "ride" && pl.train != null)
            {
                float v = Mathf.Abs(pl.train.v);
                Fade(train, .22f + .45f * Mathf.Clamp01(v / 20), .55f + v / 28, dt, 3);
                Fade(trainNear, 0, 1, dt); return;
            }
            Fade(train, 0, 1, dt);
            Metro.Train best = null; float bd = 1e9f; Vector3 bp = default;
            foreach (var t in M.trains)
            {
                if (t.cars == null || t.cars.Length == 0) continue;
                var p = t.cars[t.cars.Length / 2].position; float d = (p - lis.position).sqrMagnitude;
                if (d < bd) { bd = d; best = t; bp = p; }
            }
            if (best == null) { Fade(trainNear, 0, 1, dt); return; }
            trainNear.transform.position = bp;
            float sv = Mathf.Abs(best.v), vol = .15f + .85f * Mathf.Clamp01(sv / 12);
            if (outdoor && !Metro.LINES[best.li].over) vol *= .1f;   // sokaktan, yerin altındaki tren: boğuk
            Fade(trainNear, vol, .55f + sv / 28, dt, 4);
        }

        void Traffic(float dt, bool busy, bool outdoor)
        {
            trafT -= dt;
            if (trafT < 0 && lis)
            {   // en yakın 4 yapay zekâ arabası (yeni girenler sıfırdan açılır)
                trafT = .3f;
                var near = new List<(float d, Car c)>();
                Vector3 L = lis.position;
                foreach (var c in Cars.all)
                {
                    if (c.parked || c.bike || !c.ai || c == pl.pcar || c.g == null) continue;
                    float d = (c.g.transform.position - L).sqrMagnitude; if (d < 45 * 45) near.Add((d, c));
                }
                near.Sort((a, b) => a.d.CompareTo(b.d));
                var keep = new HashSet<Car>(); for (int i = 0; i < Mathf.Min(near.Count, traf.Length); i++) keep.Add(near[i].c);
                for (int i = 0; i < traf.Length; i++) if (trafCar[i] != null && !keep.Contains(trafCar[i])) trafCar[i] = null;
                foreach (var c in keep)
                {
                    if (System.Array.IndexOf(trafCar, c) >= 0) continue;
                    for (int i = 0; i < traf.Length; i++) if (trafCar[i] == null) { trafCar[i] = c; traf[i].volume = 0; traf[i].pitch = KindPitch(c.st) * .8f; traf[i].time = Random.Range(0, lEngine.length * .9f); break; }
                }
            }
            for (int i = 0; i < traf.Length; i++)
            {
                var c = trafCar[i];
                if (c == null || c.g == null || busy || !outdoor) { Fade(traf[i], 0, traf[i].pitch, dt); continue; }
                traf[i].transform.position = c.g.transform.position;
                float sp = Mathf.Abs(c.sp);
                Fade(traf[i], (c.st.bus ? .55f : .38f) * (.55f + .45f * Mathf.Clamp01(sp / 10)), KindPitch(c.st) * (.72f + Mathf.Clamp01(sp / 16) * 1.1f), dt, 4);
            }
        }

        // ---------- sentez ----------
        sealed class Rnd
        {
            uint s; public Rnd(uint seed) { s = seed * 2654435761u + 0x9E3779B9u; if (s == 0) s = 1; }
            public float N() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s / 4294967296f * 2 - 1; }
        }
        static float[] Buf(float secs) => new float[(int)(secs * SR)];
        static AudioClip Clip(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, SR, false); c.SetData(d, 0); return c; }
        static void LP(float[] d, float fc) { float a = 1 - Mathf.Exp(-TAU * fc / SR), y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; } }
        static void HP(float[] d, float fc) { float a = 1 - Mathf.Exp(-TAU * fc / SR), y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] -= y; } }
        /// <summary>RBJ bant geçiren (0 dB tepe).</summary>
        static void BP(float[] d, float f, float q)
        {
            float w = TAU * f / SR, al = Mathf.Sin(w) / (2 * q), a0 = 1 + al;
            float b0 = al / a0, b2 = -al / a0, a1 = -2 * Mathf.Cos(w) / a0, a2 = (1 - al) / a0, x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < d.Length; i++) { float x = d[i], y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; d[i] = y; }
        }
        static void Norm(float[] d, float peak) { float m = 1e-6f; foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v)); float k = peak / m; for (int i = 0; i < d.Length; i++) d[i] *= k; }
        /// <summary>Döngü dikişi: son xf örneği başa eşit güçle karıştırır (çıktı xf kısa).</summary>
        static float[] Loop(float[] d, float xfSec)
        {
            int X = (int)(xfSec * SR), L = d.Length - X; var o = new float[L];
            for (int i = 0; i < L; i++) o[i] = d[i];
            for (int i = 0; i < X; i++) { float u = (float)i / X; o[i] = d[i] * Mathf.Sin(u * Mathf.PI / 2) + d[L + i] * Mathf.Cos(u * Mathf.PI / 2); }
            return o;
        }
        static float[] Noise(float secs, uint seed) { var r = new Rnd(seed); var d = Buf(secs); for (int i = 0; i < d.Length; i++) d[i] = r.N(); return d; }
        static float[] Brown(float secs, uint seed) { var r = new Rnd(seed); var d = Buf(secs); float y = 0; for (int i = 0; i < d.Length; i++) { y = y * .997f + r.N() * .05f; d[i] = y; } return d; }
        static void Mix(float[] d, float[] s, float k, int at = 0) { for (int i = 0; i < s.Length && i + at < d.Length; i++) d[i + at] += s[i] * k; }

        static void Synth()
        {
            if (lEngine != null) return;   // alan yeniden yüklenmez: klipler oyunlar arası kalır

            // zil (JS chime: 784/988/1319 Hz, .22 sn arayla, .02 sn atak, .7 sn sönüm)
            var ch = Buf(1.25f);
            for (int k = 0; k < 3; k++)
            {
                float f = new[] { 784f, 988f, 1319f }[k]; int s0 = (int)(k * .22f * SR);
                for (int i = 0; i < .75f * SR && s0 + i < ch.Length; i++)
                { float t = i / (float)SR, e = t < .02f ? t / .02f : Mathf.Exp(Mathf.Log(.001f / .12f) * (t - .02f) / .68f); ch[s0 + i] += Mathf.Sin(TAU * f * t) * e * .12f; }
            }
            Norm(ch, .5f); cChime = Clip("zil", ch);

            { var tk = Buf(.16f); for (int i = 0; i < tk.Length; i++) { float t = i / (float)SR; tk[i] = Mathf.Sin(TAU * 880 * t) * Mathf.Min(1, t / .004f) * Mathf.Exp(-t * 26); } Norm(tk, .5f); cTick = Clip("bip", tk); }

            // kasa: çekmece tıkı + çan
            var ca = Noise(.8f, 11); LP(ca, 3000);
            for (int i = 0; i < ca.Length; i++)
            {
                float t = i / (float)SR, b = t - .06f; ca[i] *= Mathf.Exp(-t * 90) * .8f;
                if (b > 0) { float e = Mathf.Exp(-b * 5.5f) * Mathf.Min(1, b / .004f); ca[i] += e * (Mathf.Sin(TAU * 2637 * b) * .5f + Mathf.Sin(TAU * 3520 * b) * .35f + Mathf.Sin(TAU * 5274 * b) * .15f + Mathf.Sin(TAU * 1319 * b) * .25f * Mathf.Exp(-b * 3)); }
            }
            Norm(ca, .6f); cCash = Clip("kasa", ca);

            // çarpma: alçak gümleme + gürültü + metal tınısı
            var cr = Noise(.9f, 23); LP(cr, 1600); float ph = 0;
            var mt = Noise(.9f, 29); BP(mt, 2300, 3);
            for (int i = 0; i < cr.Length; i++)
            {
                float t = i / (float)SR, f = 35 + 40 * Mathf.Exp(-t * 18); ph += TAU * f / SR;
                cr[i] = cr[i] * Mathf.Exp(-t * 13) * 1.4f + Mathf.Sin(ph) * Mathf.Exp(-t * 10) * 1.1f
                      + (Mathf.Sin(TAU * 383 * t) + Mathf.Sin(TAU * 617 * t) * .7f + Mathf.Sin(TAU * 1043 * t) * .5f + Mathf.Sin(TAU * 1487 * t) * .3f) * Mathf.Exp(-t * 7) * .22f
                      + mt[i] * Mathf.Exp(-t * 20) * 1.5f;
            }
            for (int i = 0; i < cr.Length; i++) cr[i] = (float)System.Math.Tanh(cr[i] * 1.6f);
            Norm(cr, .9f); cCrash = Clip("carpma", cr);

            // araba kapısı: gümleme + kilit tıkı
            var dr = Noise(.4f, 31); HP(dr, 1500);
            for (int i = 0; i < dr.Length; i++)
            {
                float t = i / (float)SR, t2 = t - .055f;
                dr[i] = dr[i] * (Mathf.Exp(-t * 120) + (t2 > 0 ? Mathf.Exp(-t2 * 160) * .6f : 0)) * .7f + Mathf.Sin(TAU * 85 * t) * Mathf.Exp(-t * 22) + Mathf.Sin(TAU * 170 * t) * Mathf.Exp(-t * 35) * .3f;
            }
            Norm(dr, .8f); cDoor = Clip("kapi", dr);

            // adımlar: dört çeşit kısa boğuk tık
            cStep = new AudioClip[4];
            for (int v = 0; v < 4; v++)
            {
                var s = Noise(.14f, 41u + (uint)v); LP(s, 500 + v * 140); LP(s, 1400);
                for (int i = 0; i < s.Length; i++) { float t = i / (float)SR; s[i] = s[i] * Mathf.Exp(-t * 48) * 2.4f + Mathf.Sin(TAU * (95 + v * 12) * t) * Mathf.Exp(-t * 55) * .5f; }
                Norm(s, .55f); cStep[v] = Clip("adim" + v, s);
            }

            // kaldırım adımı: sert topuk vuruşu, ardından daha hafif taban teması ve taş üstünde kum hışırtısı
            cPave = new AudioClip[6]; var rp = new Rnd(131);
            for (int v = 0; v < cPave.Length; v++)
            {
                const float secs = .24f; uint sd = 140u + (uint)v * 5;
                var s = Buf(secs); var body = Noise(secs, sd); var click = Noise(secs, sd + 1); var sole = Noise(secs, sd + 2); var grit = Noise(secs, sd + 3);
                BP(body, 780 + 130 * rp.N(), 1.6f); BP(click, 2300 + 350 * rp.N(), 1.1f); BP(sole, 1250 + 200 * rp.N(), .9f); HP(grit, 2600); LP(grit, 6500);
                float toe = .068f + .012f * rp.N(), soft = .42f + .1f * rp.N(), scuff = .1f + .04f * rp.N(), fT = 135 + 15 * rp.N();
                for (int i = 0; i < s.Length; i++)
                {
                    float t = i / (float)SR, u = t - toe, at = Mathf.Min(1, t / .0008f);
                    s[i] = at * (body[i] * Mathf.Exp(-t * 75) * 1.7f + click[i] * Mathf.Exp(-t * 170) * 1.3f + Mathf.Sin(TAU * fT * t) * Mathf.Exp(-t * 60) * .45f);
                    if (u > 0) s[i] += Mathf.Min(1, u / .003f) * soft * (sole[i] * Mathf.Exp(-u * 60) * 1.5f + body[i] * Mathf.Exp(-u * 70));
                    s[i] += grit[i] * scuff * Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .015f) / .15f));
                }
                Norm(s, .75f); cPave[v] = Clip("kaldirim" + v, s);
            }

            // kuşlar: hızlı süpürülen ötüş heceleri
            cBird = new AudioClip[3]; var rb = new Rnd(57);
            for (int v = 0; v < 3; v++)
            {
                var b = Buf(1.1f); int n = 3 + v * 2; float at = 0, f0 = 2600 + v * 700, phb = 0;
                for (int k = 0; k < n; k++)
                {
                    float len = .05f + .04f * Mathf.Abs(rb.N()), up = 900 + 900 * rb.N(), gap = .03f + .05f * Mathf.Abs(rb.N());
                    int s0 = (int)(at * SR), L = (int)(len * SR);
                    for (int i = 0; i < L && s0 + i < b.Length; i++)
                    { float x = (float)i / L, f = f0 + up * x + 180 * Mathf.Sin(TAU * 38 * x * len); phb += TAU * f / SR; b[s0 + i] += Mathf.Sin(phb) * Mathf.Sin(Mathf.PI * x); }
                    at += len + gap;
                }
                Norm(b, .5f); cBird[v] = Clip("kus" + v, b);
            }

            // uzak siren (iki ton), boğuk
            var si = Buf(6); float phs = 0;
            for (int i = 0; i < si.Length; i++)
            {
                float t = i / (float)SR, f = ((int)(t / .55f) % 2 == 0) ? 960 : 770; phs += TAU * f / SR;
                si[i] = (float)System.Math.Tanh(2 * Mathf.Sin(phs)) * Mathf.Clamp01(t / 1.5f) * Mathf.Clamp01((6 - t) / 2);
            }
            LP(si, 1400); LP(si, 2200); Norm(si, .45f); cSiren = Clip("siren", si);

            // ---------- döngüler ----------
            // motor: 50 Hz ateşleme darbeleri (4 silindir ≈ 1500 d/dk); 2 sn = 100 tam çevrim → dikişsiz
            {
                const float f0 = 50, secs = 2; var e = Buf(secs); var r = new Rnd(71); int n = (int)(f0 * secs);
                var amp = new float[n]; for (int k = 0; k < n; k++) amp[k] = 1 + .22f * r.N();
                var cn = Noise(secs, 73); LP(cn, 1800);
                for (int i = 0; i < e.Length; i++)
                {
                    float t = i / (float)SR, pc = t * f0; int k = (int)pc % n; float fr = pc - (int)pc, env = Mathf.Exp(-fr * 4.5f);
                    float pulse = env * (Mathf.Sin(TAU * fr * 2) * .8f + Mathf.Sin(TAU * fr * 5) * .35f + Mathf.Sin(TAU * fr * 9) * .12f) * amp[k];
                    e[i] = pulse + Mathf.Sin(TAU * f0 * .5f * t) * .28f + cn[i] * env * .35f;
                }
                // dikişsiz: iki tur art arda süz, ikinci turu al (filtre durumu ısınmış, sinyal tam periyodik)
                var e2 = new float[e.Length * 2]; for (int i = 0; i < e2.Length; i++) e2[i] = e[i % e.Length];
                LP(e2, 1500); LP(e2, 1500);
                for (int i = 0; i < e.Length; i++) e[i] = (float)System.Math.Tanh(e2[e.Length + i] * 1.8f);
                Norm(e, .7f); lEngine = Clip("motor", e);
            }
            { var w = Brown(3.4f, 81); LP(w, 700); HP(w, 50); var h = Noise(3.4f, 83); BP(h, 2500, .7f); Mix(w, h, .015f); Norm(w, .7f); lWind = Clip("ruzgar", Loop(w, .4f)); }
            {
                var s = Noise(2.4f, 91); var s2 = (float[])s.Clone(); BP(s, 1150, 9); BP(s2, 1720, 11); Mix(s, s2, .8f); float p1 = 0;
                for (int i = 0; i < s.Length; i++) { float t = i / (float)SR, f = 1250 + 90 * Mathf.Sin(TAU * 3.1f * t) + 40 * Mathf.Sin(TAU * 7.7f * t); p1 += TAU * f / SR; s[i] = s[i] * 3 + Mathf.Sin(p1) * .12f * (.6f + .4f * Mathf.Sin(TAU * 5.3f * t)); }
                Norm(s, .55f); lSkid = Clip("lastik", Loop(s, .3f));
            }
            { var s = Noise(2.4f, 97); HP(s, 2200); var lo = Brown(2.4f, 99); LP(lo, 200); Mix(s, lo, 4); Norm(s, .5f); lNitro = Clip("nitro", Loop(s, .3f)); }
            {   // korna: 400 + 500 Hz, 1 sn tam çevrim
                var h = Buf(1); for (int i = 0; i < h.Length; i++) { float t = i / (float)SR; h[i] = (float)(System.Math.Tanh(2.5f * Mathf.Sin(TAU * 400 * t)) + System.Math.Tanh(2.5f * Mathf.Sin(TAU * 500 * t)) * .8f); }
                LP(h, 2600); LP(h, 2600); Norm(h, .45f); lHorn = Clip("korna", Loop(h, .02f));
            }
            {   // şehir: derin trafik uğultusu, yavaş kabarmalar
                var c = Brown(8.5f, 101); LP(c, 260); var m = Brown(8.5f, 103); LP(m, 1100); HP(m, 200);
                for (int i = 0; i < c.Length; i++) { float t = i / (float)SR; c[i] = c[i] + m[i] * (.25f + .2f * Mathf.Sin(TAU * t / 4.25f) + .15f * Mathf.Sin(TAU * t / 1.7f + 1)); }
                HP(c, 30); Norm(c, .6f); lCity = Clip("sehir", Loop(c, .5f));
            }
            {   // yer altı: 50/100/150 Hz şebeke vınlaması + havalandırma
                var h = Noise(4.4f, 107); LP(h, 380); LP(h, 600);
                for (int i = 0; i < h.Length; i++) { float t = i / (float)SR; h[i] = h[i] * 2.2f + Mathf.Sin(TAU * 50 * t) * .18f + Mathf.Sin(TAU * 100 * t) * .12f + Mathf.Sin(TAU * 150 * t) * .05f; }
                Norm(h, .5f); lHum = Clip("yeralti", Loop(h, .4f));
            }
            {   // tren: alçak gürültü + ray eklerinden "da-dum" + motor ıslığı
                var tr = Brown(2.3f, 109); LP(tr, 300); var cl = Noise(2.3f, 113); LP(cl, 900);
                float[] hits = { .0f, .13f, 1.0f, 1.13f };
                for (int i = 0; i < tr.Length; i++)
                {
                    float t = i / (float)SR, c = 0;
                    foreach (var h in hits) { float u = t - h; if (u >= 0 && u < .2f) c += Mathf.Exp(-u * 35) * (cl[i] * 1.6f + Mathf.Sin(TAU * 310 * u) * .3f); }
                    tr[i] = tr[i] * 1.2f + c + Mathf.Sin(TAU * 420 * t) * .03f;
                }
                Norm(tr, .65f); lTrain = Clip("tren", Loop(tr, .3f));
            }
        }

        // ---------- WAV (test ve dinleme için) ----------
        public static void WriteWav(string path, float[] d, int ch, int sr)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = d.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(sr); w.Write(sr * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in d) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 32767));
        }
        public static void WriteClip(string path, AudioClip c) { var d = new float[c.samples * c.channels]; c.GetData(d, 0); WriteWav(path, d, c.channels, c.frequency); }
    }

    /// <summary>Test: dinleyicinin karışık çıktısını kaydeder (AutoShot "ses").</summary>
    public class SfxRec : MonoBehaviour
    {
        public readonly List<float> data = new List<float>(); public int ch = 2; public bool on = true;
        void OnAudioFilterRead(float[] d, int channels) { ch = channels; if (!on) return; lock (data) data.AddRange(d); }
    }
}
