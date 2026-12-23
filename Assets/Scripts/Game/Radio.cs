using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Araba radyosu (Unity'ye özel). Müzik dosyası yok: her şarkı tohumdan bestelenip sentezlenir (arka plan iş parçacığında),
    /// şarkı bitince sıradaki hazırdır; yani istasyonlar kendini tekrar etmez. R istasyon değiştirir; arabadan inince susar,
    /// istasyonlar o sırada "yayına devam eder" (dönünce şarkı ilerlemiş olur). Ayar: Save.rad (0 kapalı), Save.rvol.
    /// </summary>
    [DefaultExecutionOrder(310)]
    public class Radio : MonoBehaviour
    {
        public static Radio I { get; private set; }
        public static readonly string[] Names = { "Kapalı", "Thames FM · pop", "Boğaz FM · oryantal", "Camden Lo-Fi", "Shoreditch Bass · garage" };

        class Station { public AudioClip clip; public float t0; public Task<float[]> job; public float[] data; public int seed; public bool failed; }
        readonly Station[] st = new Station[Names.Length];
        AudioSource src, fx; AudioClip hiss;
        PlayerController pl;
        int tuned; bool started; float labelUntil = -1;

        /// <summary>Göstergede kısa süre görünen istasyon adı (yoksa null).</summary>
        public static string Label => I && Time.unscaledTime < I.labelUntil && I.pl && I.pl.Driving ? (Save.rad > 0 ? "Radyo · " + Names[Save.rad] : "Radyo kapalı") : null;
        /// <summary>Test günlüğü.</summary>
        public string State() => $"istasyon {tuned} çalıyor {started && src.isPlaying} ses {src.volume:F2} konum {(src.clip ? src.time : 0):F1}/{(src.clip ? src.clip.length : 0):F1} sn";

        /// <summary>İstasyon değiştir (R, dokunmatik düğme, duraklatma menüsü).</summary>
        public static void Step(int d)
        {
            Save.rad = (Save.rad + d + Names.Length) % Names.Length;
            if (I) { I.labelUntil = Time.unscaledTime + 3; if (I.pl && I.pl.Driving) I.fx.PlayOneShot(I.hiss, .5f * Save.rvol); }
        }

        void Awake()
        {
            I = this;
            src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.loop = false; src.volume = 0;
            fx = gameObject.AddComponent<AudioSource>(); fx.playOnAwake = false;
            int s0 = System.Environment.TickCount & 0xffffff;
            for (int k = 1; k < st.Length; k++) st[k] = new Station { seed = s0 + k * 7919 };
            var h = new float[(int)(.3f * RadioSynth.SR)]; var r = new System.Random(5);
            for (int i = 0; i < h.Length; i++) h[i] = ((float)r.NextDouble() * 2 - 1) * .25f * Mathf.Sin(Mathf.PI * i / h.Length);
            hiss = Make("cizirti", h);
        }
        void OnDestroy() { foreach (var s in st) if (s != null && s.clip) Destroy(s.clip); if (hiss) Destroy(hiss); if (I == this) I = null; }

        static AudioClip Make(string n, float[] d) { var c = AudioClip.Create(n, d.Length, 1, RadioSynth.SR, false); c.SetData(d, 0); return c; }

        void Update()
        {
            if (!pl) { pl = FindAnyObjectByType<PlayerController>(); if (!pl) return; }
            bool inCar = pl.Driving;
            if (inCar && !Hud.Busy && Input.GetKeyDown(KeyCode.R)) Step(1);

            Compose();
            int want = inCar ? Mathf.Clamp(Save.rad, 0, Names.Length - 1) : 0;
            if (want != tuned)
            {
                if (started && tuned > 0) { st[tuned].t0 = Time.time - src.time; src.Stop(); }
                started = false; tuned = want; src.volume = 0;
                if (want > 0) labelUntil = Time.unscaledTime + 3;
            }
            if (tuned == 0) return;
            var s = st[tuned];
            // isPlaying dinleyici duraklatılınca yanıltabilir; yalnız ses akarken bak
            if (started && !AudioListener.pause && !src.isPlaying) { started = false; src.clip = null; Destroy(s.clip); s.clip = null; }
            if (!started)
            {
                float at = Time.time - s.t0;
                if (s.clip && at > s.clip.length - 1) { Destroy(s.clip); s.clip = null; }
                if (!s.clip && s.data != null) { s.clip = Make("radyo" + tuned, s.data); s.data = null; s.t0 = Time.time; at = 0; }
                if (s.clip) { src.clip = s.clip; src.time = Mathf.Max(0, at); src.Play(); started = true; }
            }
            src.volume = Mathf.Lerp(src.volume, Save.rvol * (Hud.Busy ? .45f : 1), 1 - Mathf.Exp(-Time.unscaledDeltaTime * 4));
        }

        /// <summary>Arka planda sırayla (aynı anda tek iş) besteler: önce açık istasyon, sonra diğerlerinin ilk şarkısı.</summary>
        void Compose()
        {
            for (int k = 1; k < st.Length; k++)
            {
                var s = st[k]; if (s.job == null) continue;
                if (!s.job.IsCompleted) return;
                if (s.job.IsFaulted) { Debug.LogException(s.job.Exception); s.failed = true; } else s.data = s.job.Result;
                s.job = null;
            }
            int pick = 0, sel = Mathf.Clamp(Save.rad, 0, st.Length - 1);
            if (sel > 0 && st[sel].data == null && !st[sel].failed) pick = sel;
            else for (int k = 1; k < st.Length && pick == 0; k++) if (st[k].data == null && !st[k].clip && !st[k].failed) pick = k;
            if (pick == 0) return;
            int id = pick, seed = st[pick].seed; st[pick].seed += 104729;
            st[pick].job = Task.Run(() => RadioSynth.Song(id, seed));
        }
    }

    /// <summary>Şarkı üretici: istasyon + tohum → tek kanallı ses. Unity nesnesi kullanmaz (iş parçacığında çalışır).</summary>
    public static class RadioSynth
    {
        public const int SR = 22050;
        const float TAU = Mathf.PI * 2;

        public static float[] Song(int station, int seed)
        {
            var c = new Composer(seed);
            switch (station)
            {
                case 1: return c.Pop();
                case 2: return c.Oriental();
                case 3: return c.LoFi();
                default: return c.Garage();
            }
        }

        sealed class Composer
        {
            readonly System.Random r;
            float[] drum, low, mid, lead; float beat; int bars;
            public Composer(int seed) { r = new System.Random(seed); }
            float U() => (float)r.NextDouble();
            float N() => (float)r.NextDouble() * 2 - 1;
            T Pick<T>(params T[] a) => a[r.Next(a.Length)];
            static float Hz(float midi) => 440 * Mathf.Pow(2, (midi - 69) / 12);

            void Begin(float bpm, int nBars)
            {
                beat = 60 / bpm; bars = nBars; int n = (int)((nBars * 4 * beat + 1.5f) * SR);
                drum = new float[n]; low = new float[n]; mid = new float[n]; lead = new float[n];
            }
            /// <summary>Ölçü + onaltılık → saniye; swing tek onaltılıkları geciktirir.</summary>
            float At(int bar, float six, float swing = 0) => (bar * 4 + six / 4) * beat + ((int)six % 2 == 1 ? swing * beat / 4 : 0);

            // ---------- çalgılar ----------
            /// <summary>Hafif akortsuz iki testere dişi (yaylı/synth). vib: titreşim derinliği.</summary>
            void Saw(float[] o, float t, float dur, float f, float a, float att, float rel, float vib = 0)
            {
                int s0 = (int)(t * SR), n = (int)((dur + rel) * SR); float p = U(), q = U(), d1 = f * 1.003f / SR, d2 = f * .997f / SR;
                for (int i = 0; i < n && s0 + i < o.Length; i++)
                {
                    float x = i / (float)SR, e = Mathf.Min(1, x / att) * (x > dur ? 1 - (x - dur) / rel : 1);
                    float v = vib > 0 ? 1 + vib * Mathf.Sin(TAU * 5.4f * x) * Mathf.Clamp01(x * 4) : 1;
                    p += d1 * v; if (p >= 1) p -= 1; q += d2 * v; if (q >= 1) q -= 1;
                    o[s0 + i] += (p + q - 1) * a * e;
                }
            }
            /// <summary>FM tuşlu: elektrik piyano (oran 1) / çan (oran 3) / org vuruşu.</summary>
            void Fm(float[] o, float t, float dur, float f, float a, float decay, float ratio, float index)
            {
                int s0 = Mathf.Max(0, (int)(t * SR)), n = (int)((dur + .08f) * SR); float w = TAU * f / SR;
                for (int i = 0; i < n && s0 + i < o.Length; i++)
                {
                    float x = i / (float)SR, e = Mathf.Min(1, x / .004f) * Mathf.Exp(-x * decay) * (x > dur ? 1 - (x - dur) / .08f : 1);
                    o[s0 + i] += Mathf.Sin(w * i + index * e * Mathf.Sin(w * ratio * i)) * a * e;
                }
            }
            void Bass(float t, float dur, float f, float a, float grit)
            {
                int s0 = (int)(t * SR), n = (int)((dur + .03f) * SR); float w = TAU * f / SR;
                for (int i = 0; i < n && s0 + i < low.Length; i++)
                {
                    float x = i / (float)SR, e = Mathf.Min(1, x / .006f) * (x > dur ? 1 - (x - dur) / .03f : 1) * (.6f + .4f * Mathf.Exp(-x * 6));
                    low[s0 + i] += (Mathf.Sin(w * i) + grit * Mathf.Sin(2 * w * i) + grit * .5f * Mathf.Sin(3 * w * i)) * a * e;
                }
            }
            /// <summary>Karplus-Strong tel (bağlama benzeri).</summary>
            void Pluck(float[] o, float t, float dur, float f, float a)
            {
                float per = SR / f - .5f; int L = (int)per; float fr = per - L; var d = new float[L + 2]; float lp = 0;
                for (int i = 0; i < d.Length; i++) { lp += .6f * (N() - lp); d[i] = lp; }
                int s0 = (int)(t * SR), n = (int)((dur + .05f) * SR), k = 0, M = d.Length; float prev = 0;
                for (int i = 0; i < n && s0 + i < o.Length; i++)
                {   // M = L+2 uzunluklu halka: k'nin L ve L+1 örnek gerisi
                    float y0 = d[(k + 2) % M], y1 = d[(k + 1) % M], y = y0 + (y1 - y0) * fr, v = (y + prev) * .4985f; prev = y;
                    d[k] = v; k = (k + 1) % M;
                    float x = i / (float)SR; o[s0 + i] += v * a * (x > dur ? 1 - (x - dur) / .05f : 1);
                }
            }
            void Kick(float t, float a, float f0 = 48, float sweep = 110, float dec = 9)
            {
                int s0 = (int)(t * SR), n = (int)(.35f * SR); float p = 0;
                for (int i = 0; i < n && s0 + i < drum.Length; i++) { float x = i / (float)SR; p += TAU * (f0 + sweep * Mathf.Exp(-x * 40)) / SR; drum[s0 + i] += Mathf.Sin(p) * Mathf.Exp(-x * dec) * a; }
            }
            void Snare(float t, float a, float tone = 190, float dec = 18)
            {
                int s0 = (int)(t * SR), n = (int)(.25f * SR); float lp = 0;
                for (int i = 0; i < n && s0 + i < drum.Length; i++) { float x = i / (float)SR, w = N(); lp += .25f * (w - lp); drum[s0 + i] += ((w - lp) * .55f * Mathf.Exp(-x * dec) + Mathf.Sin(TAU * tone * x) * .5f * Mathf.Exp(-x * 28)) * a; }
            }
            void Hat(float t, float a, float dec = 60)
            {
                int s0 = (int)(t * SR), n = (int)(Mathf.Min(.25f, 5 / dec) * SR); float p1 = 0;
                for (int i = 0; i < n && s0 + i < drum.Length; i++) { float x = i / (float)SR, w = N(); drum[s0 + i] += (w - p1) * .3f * Mathf.Exp(-x * dec) * a; p1 = w; }
            }
            /// <summary>Darbuka: düm (kalın) / tek (tiz kenar).</summary>
            void Dum(float t, float a) => Kick(t, a, 78, 60, 11);
            void Tek(float t, float a)
            {
                int s0 = (int)(t * SR), n = (int)(.12f * SR);
                for (int i = 0; i < n && s0 + i < drum.Length; i++) { float x = i / (float)SR; drum[s0 + i] += (Mathf.Sin(TAU * 620 * x) * .4f * Mathf.Exp(-x * 45) + Mathf.Sin(TAU * 1130 * x) * .25f * Mathf.Exp(-x * 60) + N() * .4f * Mathf.Exp(-x * 80)) * a; }
            }

            // ---------- karıştırma ----------
            static void LP(float[] d, float fc) { float a = 1 - Mathf.Exp(-TAU * fc / SR), y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; } }
            static void HP(float[] d, float fc) { float a = 1 - Mathf.Exp(-TAU * fc / SR), y = 0; for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] -= y; } }
            static void Echo(float[] d, float sec, float fb) { int k = (int)(sec * SR); for (int i = k; i < d.Length; i++) d[i] += d[i - k] * fb; }
            /// <summary>Her vuruşta kısılma (pompalama).</summary>
            void Duck(float[] d, float amt) { for (int i = 0; i < d.Length; i++) { float x = i / (float)SR % beat; d[i] *= 1 - amt * Mathf.Exp(-x * 9); } }
            /// <summary>Topla, istasyonlar eşit duyulsun diye RMS'e göre düzeyle, yumuşak kırp, sonu söndür.</summary>
            float[] Finish(float d, float l, float m, float e)
            {
                var o = new float[drum.Length]; double sq = 0;
                for (int i = 0; i < o.Length; i++) o[i] = drum[i] * d + low[i] * l + mid[i] * m + lead[i] * e;
                HP(o, 30);
                foreach (var v in o) sq += v * v;
                float k = .2f / Mathf.Max(1e-5f, Mathf.Sqrt((float)(sq / o.Length))); int end = o.Length, fo = (int)(2.5f * SR);
                for (int i = 0; i < end; i++) o[i] = (float)System.Math.Tanh(o[i] * k) * .85f * Mathf.Min(1, (end - 1 - i) / (float)fo) * Mathf.Min(1, i / 200f);
                return o;
            }

            /// <summary>Dört ölçülük ezgi motifi: (onaltılık, uzunluk, gam basamağı).</summary>
            List<(int s, int l, int deg)> Motif(int span, float rest, int maxLeap, params int[] lens)
            {
                var m = new List<(int, int, int)>(); int s = 0, deg = r.Next(3) + 1, len = 64;
                while (s < len)
                {
                    int l = Mathf.Min(Pick(lens), len - s);
                    deg += r.Next(-maxLeap, maxLeap + 1); if (deg < 0) deg = -deg; if (deg > span) deg = 2 * span - deg;
                    if (U() > rest) m.Add((s, l, deg));
                    s += l;
                }
                return m;
            }
            static readonly int[] PENTA_MAJ = { 0, 2, 4, 7, 9 }, PENTA_MIN = { 0, 3, 5, 7, 10 }, HICAZ = { 0, 1, 4, 5, 7, 8, 10 };
            static int Deg(int[] sc, int d) { int o = Mathf.FloorToInt(d / (float)sc.Length); return sc[d - o * sc.Length] + 12 * o; }

            // ---------- istasyonlar ----------
            public float[] Pop()
            {
                Begin(108 + r.Next(16), 32); int key = 57 + r.Next(6);   // La–Re
                int[][] progs = { new[] { 0, 7, 9, 5 }, new[] { 9, 5, 0, 7 }, new[] { 0, 9, 5, 7 }, new[] { 5, 7, 9, 0 } };
                var P = Pick(progs); var A = Motif(8, .25f, 2, 2, 2, 4, 4, 6); var arp = Pick(new[] { 0, 1, 2, 1 }, new[] { 0, 2, 1, 2 }, new[] { 2, 1, 0, 1 });
                for (int b = 0; b < bars; b++)
                {
                    int root = P[b % 4], third = root == 9 ? 3 : 4; int rr = root > 6 ? root - 12 : root; int[] ch = { rr, rr + third, rr + 7 };
                    bool brk = b >= 16 && b < 20, on = b >= 4 && !brk && b < 31, mel = (b >= 8 && b < 20) || (b >= 24 && b < 31);
                    foreach (int n in ch) Saw(mid, At(b, 0), 4 * beat - .1f, Hz(key + n), .12f, .06f, .15f);
                    for (int s = 0; s < 16; s += 2) Fm(lead, At(b, s), beat * .45f, Hz(key + 12 + ch[arp[s / 2 % 4]]), .13f, 7, 1, 1.2f);
                    if (b >= 2 && !brk) for (int s = 0; s < 16; s += 2) Bass(At(b, s), beat * .42f, Hz(key - 24 + rr + (s % 8 == 6 ? 12 : 0)), .5f, .3f);
                    if (on)
                    {
                        for (int s = 0; s < 16; s += 4) { Kick(At(b, s), 1); Hat(At(b, s + 2), .8f, 28); }
                        Snare(At(b, 4), .8f); Snare(At(b, 12), .8f);
                        for (int s = 1; s < 16; s += 2) Hat(At(b, s), .3f);
                        if (b % 8 == 7) for (int s = 12; s < 16; s++) Snare(At(b, s), .35f + (s - 12) * .15f);
                    }
                    if (mel) foreach (var (s, l, d) in A) if (s / 16 == b % 4) Saw(lead, At(b, s % 16), l * beat / 4 * .85f, Hz(key + 12 + Deg(PENTA_MAJ, d)), .16f, .01f, .08f, .004f);
                }
                LP(mid, 1800); LP(mid, 3000); Duck(mid, .55f); LP(lead, 4200); Echo(lead, beat * .75f, .28f);
                return Finish(.55f, .38f, 1.4f, 1.1f);
            }

            public float[] Oriental()
            {
                Begin(94 + r.Next(16), 28); int key = 57 + r.Next(5);
                var A = Motif(7, .1f, 1, 2, 2, 1, 1, 4); var B2 = Motif(9, .1f, 2, 2, 2, 4, 1, 1);
                // cümle sonları karar sesine insin
                A.RemoveAll(q => q.s >= 56); A.Add((56, 4, 1)); A.Add((60, 4, 0)); B2.RemoveAll(q => q.s >= 56); B2.Add((56, 4, 4)); B2.Add((60, 4, 3));
                int[] roots = { 0, 0, 5, 0 }, roots2 = { 5, 1, 1, 0 };
                for (int b = 0; b < bars; b++)
                {
                    bool two = b / 4 % 3 == 2; int root = (two ? roots2 : roots)[b % 4];
                    if (b >= 2 && b < 27)
                    {   // maksum: düm tek · tek düm · tek ·
                        Dum(At(b, 0), 1); Tek(At(b, 2), .8f); Tek(At(b, 6), .8f); Dum(At(b, 8), .9f); Tek(At(b, 12), .85f);
                        foreach (int s in new[] { 3, 5, 10, 11, 14, 15 }) if (U() < .55f) Tek(At(b, s), .22f + .15f * U());
                        for (int s = 0; s < 16; s += 2) Hat(At(b, s), .3f, 45);   // zilli tef
                    }
                    if (b >= 2) foreach (int s in new[] { 0, 6, 8, 12 }) Bass(At(b, s), beat * .5f, Hz(key - 24 + root + (s == 6 ? 7 : 0)), .5f, .35f);
                    Saw(mid, At(b, 0), 4 * beat - .1f, Hz(key - 12), .06f, .2f, .2f); Saw(mid, At(b, 0), 4 * beat - .1f, Hz(key - 5), .05f, .2f, .2f);
                    foreach (var (s, l, d) in two ? B2 : A)
                    {
                        if (s / 16 != b % 4) continue;
                        float f = Hz(key + Deg(HICAZ, d)), t = At(b, s % 16), len = l * beat / 4;
                        if (b < 27)
                        {
                            Pluck(lead, t, len * 1.3f, f, 1.1f); Pluck(lead, t + .012f, len * 1.3f, f / 2, .5f);
                            if (l >= 4) for (float u = beat / 4; u < len; u += beat / 4) Pluck(lead, t + u, beat / 4, f, .5f);   // tezene titretmesi
                        }
                        if (b >= 12) Saw(mid, t, len * .9f, f * (two ? 2 : 1), .13f, .04f, .07f, .008f);   // kemanlar katılır
                    }
                }
                LP(mid, 2600); Echo(mid, .11f, .2f); Echo(lead, beat * .5f, .14f);
                return Finish(.9f, .65f, .9f, 1);
            }

            public float[] LoFi()
            {
                Begin(72 + r.Next(12), 22); int key = 53 + r.Next(7);
                int[][] progs = { new[] { 2, 7, 0, 9 }, new[] { 0, 9, 2, 7 }, new[] { 5, 4, 2, 0 } }; var P = Pick(progs); var A = Motif(8, .45f, 2, 2, 3, 4, 6);
                for (int b = 0; b < bars; b++)
                {
                    int q = P[b % 4], rr = q > 6 ? q - 12 : q; int[] ch = q == 0 || q == 5 ? new[] { 0, 4, 7, 11, 14 } : q == 7 ? new[] { 0, 4, 10, 14 } : q == 4 ? new[] { 0, 3, 7, 10 } : new[] { 0, 3, 7, 10, 14 };
                    int k = 0; foreach (int n in ch) { float d = .012f * k++; Fm(mid, At(b, 0) + d, beat * 2.3f, Hz(key + rr + n), .17f, 1.1f, 1, 1.4f); Fm(mid, At(b, 10, .3f) + d, beat * 1.3f, Hz(key + rr + n), .12f, 1.6f, 1, 1.1f); }
                    if (b >= 2)
                    {
                        Bass(At(b, 0), beat * 1.6f, Hz(key - 24 + (rr < -3 ? rr + 12 : rr)), .55f, .12f); Bass(At(b, 10), beat * 1.2f, Hz(key - 24 + (rr < -3 ? rr + 12 : rr)), .45f, .12f);
                        if (b % 8 != 7 && b < bars - 1)
                        {
                            Kick(At(b, 0), 1); Kick(At(b, 10), .8f); if (U() < .4f) Kick(At(b, 7, .4f), .5f);
                            Snare(At(b, 4) + .012f, .6f, 170, 14); Snare(At(b, 12) + .012f, .6f, 170, 14);
                            for (int s = 0; s < 16; s += 2) Hat(At(b, s) + (s % 4 == 2 ? beat * .08f : 0), .35f + .25f * U(), 50);
                        }
                    }
                    if (b >= 4 && b / 4 % 2 == 1 || b >= 16) foreach (var (s, l, d) in A) if (s / 16 == b % 4) Fm(lead, At(b, s % 16, .3f), l * beat / 4 + .1f, Hz(key + 12 + Deg(PENTA_MAJ, d)), .2f, 3, 3, .5f);
                }
                LP(drum, 5000); LP(mid, 2400); LP(lead, 3000); Echo(lead, beat * .75f, .35f);
                for (int i = 0; i < drum.Length; i++) { float h = N(); drum[i] += h * .006f; if (U() < 4f / SR) for (int j = 0; j < 12 && i + j < drum.Length; j++) drum[i + j] += N() * .16f * (1 - j / 12f); }   // plak cızırtısı
                return Finish(.6f, .42f, 1.1f, .95f);
            }

            public float[] Garage()
            {
                Begin(130 + r.Next(6), 36); int key = 53 + r.Next(6); const float sw = .28f;
                int[][] progs = { new[] { 0, 0, -4, -2 }, new[] { 0, 3, -4, -2 }, new[] { 0, -2, -4, -5 } }; var P = Pick(progs);
                int[][] stabs = { new[] { 0, 3, 6, 11 }, new[] { 2, 5, 10, 13 }, new[] { 0, 6, 9, 14 } }; var S = Pick(stabs);
                int[][] bl = { new[] { 0, 3, 7, 10, 14 }, new[] { 0, 6, 9, 11 }, new[] { 0, 5, 8, 11, 13 } }; var BL = Pick(bl); var A = Motif(7, .4f, 2, 1, 2, 2, 3);
                for (int b = 0; b < bars; b++)
                {
                    int root = P[b % 4]; bool brk = b >= 18 && b < 22, on = b >= 2 && !brk && b < bars - 1;
                    int[] ch = root == -4 || root == 3 ? new[] { 0, 4, 7, 11 } : root == -2 ? new[] { 0, 4, 7, 9 } : new[] { 0, 3, 7, 10 };
                    foreach (int s in S) foreach (int n in ch) Fm(mid, At(b, s, sw), beat * .32f, Hz(key + 12 + root + n), .15f, 6, 2, .9f);
                    if (on)
                    {
                        Kick(At(b, 0), 1.1f); Kick(At(b, 10), .95f); if (b % 4 == 3) Kick(At(b, 7, sw), .7f);
                        Snare(At(b, 4), .85f, 220, 22); Snare(At(b, 12), .85f, 220, 22); if (b % 2 == 1) Snare(At(b, 15, sw), .3f, 240, 35);
                        for (int s = 0; s < 16; s++) Hat(At(b, s, sw), s % 4 == 2 ? .85f : s % 2 == 1 ? .45f : .25f, s % 4 == 2 ? 25 : 70);
                    }
                    if (b >= 4 && !brk) foreach (int s in BL) Bass(At(b, s, sw), beat * (s == 0 ? .6f : .35f), Hz(key - 24 + root + (s == 11 ? 12 : 0)), .75f, .35f);
                    if (b >= 10) foreach (var (s, l, d) in A) if (s / 16 == b % 4) Saw(lead, At(b, s % 16, sw), l * beat / 4 * .7f, Hz(key + 12 + Deg(PENTA_MIN, d)), .14f, .008f, .05f, .003f);
                }
                LP(mid, 3500); Echo(mid, beat * .75f, .2f); LP(lead, 2600); Echo(lead, beat * .75f, .35f); Duck(mid, .25f);
                return Finish(.6f, .36f, 1.2f, 1.1f);
            }
        }
    }
}
