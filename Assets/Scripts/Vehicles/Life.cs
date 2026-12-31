using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Yerinde duran şehir halkı (Unity'ye özel): blokların bıraktığı yerleri (Chunk.spots) oyuncunun çevresinde saate göre doldurur —
    /// bankta oturan, tezgâhtar, kuyruktaki, işçi, sokak çalgıcısı. Otobüs duraklarında bekleyenler gelen otobüse biner, inenler Peds'e katılır.
    /// Güvercinler yaklaşınca havalanır; gece banliyöde tilki dolaşır.
    /// Kimse ekranda belirip kaybolmaz: değişiklik görüş dışında ya da uzakta olur.
    /// </summary>
    [DefaultExecutionOrder(12)]
    public class Life : MonoBehaviour
    {
        const float R1 = 70, R2 = 84; const int MAXN = 64;
        class Who { public Person p; public Spot s; public float seed; public string role; }
        class Flock { public Transform g; public Spot s; public Transform[] b, wl, wr; public Vector3[] o; public float fly = -1; }
        class Wait { public Person p; public string role; public Vector2 at, to; public float seed, x, z, delay, face; public int mode; public Car bus; }   // 0 bekler, 1 biner, 2 iner

        readonly Dictionary<(float, float), Who> who = new Dictionary<(float, float), Who>(); readonly Dictionary<(float, float), Flock> flocks = new Dictionary<(float, float), Flock>();
        readonly Dictionary<Traffic.BusStop, List<Wait>> stops = new Dictionary<Traffic.BusStop, List<Wait>>(); readonly HashSet<(Car, int)> served = new HashSet<(Car, int)>();
        readonly Dictionary<string, Stack<Person>> pool = new Dictionary<string, Stack<Person>>();
        readonly List<(float d, Spot s)> cand = new List<(float, Spot)>(); readonly List<(float, float)> drop = new List<(float, float)>(); readonly List<Traffic.BusStop> sdrop = new List<Traffic.BusStop>();
        PlayerController pl; Transform root; Camera cam; float scan; int fr; float lx = 1e9f, lz; Pet fox; float foxT; int foxI, foxJ; float jumpT = 1;

        /// <summary>Test sayaçları.</summary>
        public static int Boarded, Alighted, FlewN; public static Life I; public int People => who.Count; public int Riders { get { int n = 0; foreach (var c in Cars.all) if (c.bike) n++; return n; } } public int Waiting { get { int n = 0; foreach (var l in stops.Values) n += l.Count; return n; } }

        void Awake() { I = this; Boarded = Alighted = FlewN = 0; root = new GameObject("Sokak yasami").transform; root.SetParent(transform, false); }
        void Start() => pl = FindAnyObjectByType<PlayerController>();

        Person Get(string role) { if (pool.TryGetValue(role, out var S) && S.Count > 0) { var p = S.Pop(); p.g.SetActive(true); return p; } return Person.Make(root, role); }
        void Put(string role, Person p) { p.Hold(null); p.g.SetActive(false); if (!pool.TryGetValue(role, out var S)) pool[role] = S = new Stack<Person>(); if (S.Count < 12) S.Push(p); else Destroy(p.g); }

        bool Seen(float x, float z, float near = 9)
        {
            float d = Hypot(x - pl.x, z - pl.z); if (d > R1 - 6) return false; if (d < near) return true; if (!cam) cam = Camera.main; if (!cam) return false;
            var v = cam.WorldToViewportPoint(Ct.W(x, 1, z)); return v.z > 0 && v.x > -.08f && v.x < 1.08f;
        }
        static bool Open(in Spot s, float h) => s.h0 <= s.h1 ? h >= s.h0 && h < s.h1 : h >= s.h0 || h < s.h1;
        /// <summary>Bu saat diliminde yer dolu mu: iki saatte bir değişir, konumdan türer.</summary>
        static bool Taken(in Spot s, float h) => Open(s, h) && Geo.TH(s.x * 3.1f + Mathf.Floor(h / 2) * 17, s.z * 3.1f, 811) < s.p;

        void Update()
        {
            if (!pl || !ChunkManager.I) return;
            using var _perf = Perf.Peds.Auto();
            float dt = Mathf.Min(.05f, Time.deltaTime), h = Clock.Minutes / 60, T = Time.time; fr++;
            bool under = pl.ms != "none" && pl.ms != "bus" && pl.ms != "boat", jump = Hypot(pl.x - lx, pl.z - lz) > 40; lx = pl.x; lz = pl.z; jumpT = jump ? .3f : jumpT - dt;
            if ((scan -= dt) <= 0 || jump) { scan = .4f; Scan(h, jump, under); }
            foreach (var w in who.Values)
            {
                if (!w.p.Rend.isVisible) continue; float d = Hypot(w.s.x - pl.x, w.s.z - pl.z); if (d > 22 && (fr + (int)(w.seed * 50)) % (d > 45 ? 4 : 2) != 0) continue; w.p.Tier(d); Pose(w, T);
            }
            Birds(dt); Stops(dt, h, T, under); Foxy(dt, h);
        }

        static void Pose(Who w, float T)
        {
            switch (w.s.act)
            {
                case Act.Sit: w.p.SitLive(T, w.seed); break; case Act.Phone: w.p.Phone(T, w.seed); break; case Act.Drink: w.p.Drink(T, w.seed); break; case Act.Talk: w.p.Talk(T, w.seed); break;
                case Act.Photo: w.p.Photo(T, w.seed); break; case Act.Work: w.p.Work(T, w.seed); break; case Act.Busk: w.p.Busk(T, w.seed); break; case Act.Ground: w.p.Ground(T, w.seed); break; default: w.p.Idle(T, w.seed); break;
            }
        }

        void Scan(float h, bool jump, bool under)
        {
            cand.Clear(); if (!under) foreach (var ch in ChunkManager.I.Chunks) { if (ch.spots.Count == 0 || Hypot((ch.i + .5f) * B - pl.x, (ch.j + .5f) * B - pl.z) > R1 + 46) continue; foreach (var s in ch.spots) { float d = Hypot(s.x - pl.x, s.z - pl.z); if (d < R1 && Taken(s, h)) cand.Add((d, s)); } }
            cand.Sort((a, b) => a.d.CompareTo(b.d));
            drop.Clear(); foreach (var kv in who) { float d = Hypot(kv.Value.s.x - pl.x, kv.Value.s.z - pl.z); if (under || jump && d > R1 || d > R2 || (!Taken(kv.Value.s, h) && !Seen(kv.Value.s.x, kv.Value.s.z))) drop.Add(kv.Key); }
            foreach (var k in drop) { Put(who[k].role, who[k].p); who.Remove(k); }
            drop.Clear(); foreach (var kv in flocks) { var f = kv.Value; float d = Hypot(f.s.x - pl.x, f.s.z - pl.z); if (under || d > R2 || f.fly > 5 && !Seen(f.s.x, f.s.z) || !Open(f.s, h) && !Seen(f.s.x, f.s.z)) drop.Add(kv.Key); }
            foreach (var k in drop) { Destroy(flocks[k].g.gameObject); flocks.Remove(k); }
            int made = 0;
            foreach (var (d, s) in cand)
            {
                var k = (s.x, s.z); if (s.act == Act.Pigeons) { if (!flocks.ContainsKey(k) && flocks.Count < 4 && (jump || !Seen(s.x, s.z, 16))) flocks[k] = Birds(s); continue; }
                if (who.Count >= MAXN || made >= (jump ? 999 : 5)) break; if (who.ContainsKey(k) || (!jump && Seen(s.x, s.z))) continue;
                var w = new Who { s = s, role = s.role, p = Get(s.role), seed = Geo.TH(s.x, s.z, 812) * 9 }; w.p.Place(s.x, s.y, s.z, s.face); w.p.Hold(s.act switch { Act.Phone => "phone", Act.Photo => "phone", Act.Drink => "glass", Act.Work => s.role == "work" ? "shovel" : null, Act.Busk => "guitar", _ => null });
                Pose(w, Time.time); who[k] = w; made++;
            }
        }

        // ---------- güvercinler ----------
        Flock Birds(Spot s)
        {
            int n = 5 + (int)(Geo.TH(s.x, s.z, 813) * 6); var f = new Flock { s = s, g = new GameObject("guvercinler").transform, b = new Transform[n], wl = new Transform[n], wr = new Transform[n], o = new Vector3[n] }; f.g.SetParent(root, false); f.g.position = Ct.W(s.x, s.y + .05f, s.z);
            for (int k = 0; k < n; k++)
            {
                float a = k * 2.4f, r = .25f + .3f * Mathf.Sqrt(k); f.o[k] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); var b = Car.Part(f.g, "kus", ChunkManager.LifeMesh("pigeon"), CityAssets.Prop); b.localPosition = f.o[k]; b.localRotation = Quaternion.Euler(0, k * 77, 0); f.b[k] = b;
                f.wr[k] = Car.Part(b, "kanat", ChunkManager.LifeMesh("wing"), CityAssets.Prop, false); f.wl[k] = Car.Part(b, "kanat", ChunkManager.LifeMesh("wing"), CityAssets.Prop, false); f.wr[k].localPosition = new Vector3(.03f, .16f, 0); f.wl[k].localPosition = new Vector3(-.03f, .16f, 0); f.wl[k].localScale = new Vector3(-1, 1, 1); f.wr[k].gameObject.SetActive(false); f.wl[k].gameObject.SetActive(false);
            }
            return f;
        }
        void Birds(float dt)
        {
            foreach (var f in flocks.Values)
            {
                float px = pl.pcar != null ? pl.pcar.x : pl.x, pz = pl.pcar != null ? pl.pcar.z : pl.z;
                if (f.fly < 0) { if (Hypot(px - f.s.x, pz - f.s.z) < (pl.pcar != null ? 9 : 3.6f)) { f.fly = 0; FlewN++; for (int k = 0; k < f.b.Length; k++) { f.wl[k].gameObject.SetActive(true); f.wr[k].gameObject.SetActive(true); } } }
                if (f.fly > 6) { if (f.g.gameObject.activeSelf) f.g.gameObject.SetActive(false); f.fly += dt; continue; }
                var away = Ct.W(f.s.x - px, 0, f.s.z - pz); away.y = 0; away = away.sqrMagnitude > .01f ? away.normalized : Vector3.forward; if (f.fly >= 0) f.fly += dt;
                for (int k = 0; k < f.b.Length; k++)
                {
                    float T = Time.time + k * 1.7f; var b = f.b[k];
                    if (f.fly < 0) { float st = Mathf.Floor(T / 1.6f), u = T / 1.6f - st, a0 = Geo.TH(k, st, 814) * 6.28f; var tgt = f.o[k] + new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * .22f; var p = Vector3.MoveTowards(b.localPosition, tgt, dt * .35f); var d = p - b.localPosition; if (d.sqrMagnitude > 1e-8f) b.localRotation = Quaternion.LookRotation(-d); b.localPosition = p; b.localRotation = Quaternion.Euler(Mathf.Max(0, Mathf.Sin(T * 5)) * -28 * (u > .5f ? 1 : 0), b.localEulerAngles.y, 0); continue; }
                    float dl = f.fly - k * .05f; if (dl < 0) continue; var dir = Quaternion.Euler(0, (k * 37 % 90) - 45, 0) * away; b.position += (dir * (4 + k * .3f) + Vector3.up * (dl < 1.5f ? 4.2f : 2.2f)) * dt; b.rotation = Quaternion.LookRotation(-dir) * Quaternion.Euler(-12, 0, 0); float w = Mathf.Sin((Time.time + k) * 34) * 55; f.wr[k].localRotation = Quaternion.Euler(0, 0, w); f.wl[k].localRotation = Quaternion.Euler(0, 0, -w);
                }
            }
        }

        // ---------- otobüs durakları ----------
        /// <summary>Durakta k. bekleme yeri: durak noktasının çevresinde, bordüre dönük.</summary>
        static Vector2 StopAt(Traffic.BusStop S, int k) { float nx = S.px - S.x, nz = S.pz - S.z, l = Mathf.Max(.1f, Hypot(nx, nz)); nx /= l; nz /= l; float u = (k % 4 - 1.2f) * .85f + (k / 4) * .4f, v = -.55f - (k / 4) * .6f; return new Vector2(S.px + S.dx * u + nx * v, S.pz + S.dz * u + nz * v); }
        void Stops(float dt, float h, float T, bool under)
        {
            sdrop.Clear(); foreach (var kv in stops) if (under || Hypot(kv.Key.px - pl.x, kv.Key.pz - pl.z) > R2) sdrop.Add(kv.Key);
            foreach (var s in sdrop) { foreach (var w in stops[s]) Put(w.role, w.p); stops.Remove(s); }
            if (under) return;
            if (fr % 20 == 0 || jumpT > 0) foreach (var S in Traffic.BSTOPS)
                {
                    if (Hypot(S.px - pl.x, S.pz - pl.z) > R1) continue; if (!stops.TryGetValue(S, out var L)) stops[S] = L = new List<Wait>();
                    int want = JsRound((1.5f + 5 * Geo.TH(S.px, S.pz, 815)) * Peds.Busy(h)), n = 0; foreach (var w in L) if (w.mode == 0 || w.mode == 3) n++;
                    if (n < want && fr % 180 == 0 && Seen(S.px, S.pz, 12)) { var tp = Peds.I.Take(S.px, S.pz, 7, out var pa, out float pf); if (tp != null) { var at = StopAt(S, n); L.Add(new Wait { role = "any", p = tp, mode = 3, x = pa.x, z = pa.y, to = at, at = at, seed = Random.value * 9, face = pf }); tp.g.transform.SetParent(root, true); n++; } }   // yanından geçen biri durur
                    while (n < want && n < 8 && (jumpT > 0 || !Seen(S.px, S.pz, 12))) { var at = StopAt(S, n); string role = Random.value < .2f ? "old" : Random.value < .25f ? "biz" : Random.value < .1f ? "kid" : "any"; var w = new Wait { role = role, p = Get(role), at = at, x = at.x, z = at.y, seed = Random.value * 9, face = Mathf.Atan2(S.x - S.px, S.z - S.pz) + (Random.value - .5f) * .9f }; if (Random.value < .45f) w.p.Hold("phone"); L.Add(w); n++; w.p.Place(w.x, Mathf.Max(.25f, GY(w.x, w.z)), w.z, w.face); }
                }
            foreach (var c in Traffic.buses)
            {
                if (c.dw <= 0 || c.li < 0) continue; var Ln = Traffic.BLINES[c.li]; var S = Traffic.BSTOPS[Ln.stopI[c.cur]]; if (!stops.TryGetValue(S, out var L) || !served.Add((c, c.cur * 1000 + (int)(T / 20)))) continue; if (c.dw < 4) continue;
                float s = Mathf.Sin(c.h), k = Mathf.Cos(c.h); Vector2 D(float dz, float o) => new Vector2(c.x + o * k + dz * s, c.z - o * s + dz * k); int q = 0;
                foreach (var w in L) if (w.mode == 0 && Random.value < .7f) { w.mode = 1; w.bus = c; w.to = D(4, 1.35f); w.delay = .5f + q++ * .7f; }
                int off = Random.Range(0, 4); for (int n = 0; n < off; n++) { var a = D(.3f, 1.5f); string role = Random.value < .2f ? "biz" : "any"; var w = new Wait { role = role, p = Get(role), mode = 2, x = a.x, z = a.y, at = a, to = D(.3f + (n - 1) * 1.1f, 3.4f), delay = .8f + n * .9f, seed = n, face = c.h + Mathf.PI / 2 }; w.p.g.SetActive(false); L.Add(w); }
            }
            foreach (var kv in stops)
            {
                var L = kv.Value;
                for (int n = L.Count - 1; n >= 0; n--)
                {
                    var w = L[n]; float d = Hypot(w.x - pl.x, w.z - pl.z); w.p.Tier(d);
                    if (w.mode == 0 || w.delay > 0) { if (w.mode > 0) { w.delay -= dt; if (w.delay <= 0) { w.p.g.SetActive(true); w.p.Hold(null); } } if (w.p.Rend.isVisible && (d < 25 || (fr + n) % 3 == 0)) { if (w.seed < 4 && w.mode == 0) w.p.Phone(T, w.seed); else w.p.Idle(T, w.seed); } if (w.mode == 0) continue; if (w.delay > 0) continue; }
                    if (w.mode == 1 && w.bus.dw <= 0) { w.mode = 0; w.at = new Vector2(w.x, w.z); continue; }   // kaçırdı
                    float dx = w.to.x - w.x, dz = w.to.y - w.z, l = Hypot(dx, dz), st = 1.5f * dt;
                    if (l <= st && w.mode == 3) { w.mode = 0; w.face = Mathf.Atan2(kv.Key.x - kv.Key.px, kv.Key.z - kv.Key.pz) + (n % 3 - 1) * .4f; w.p.Place(w.x, Mathf.Max(.25f, GY(w.x, w.z)), w.z, w.face); continue; }
                    if (l <= st) { if (w.mode == 1) { Put(w.role, w.p); Boarded++; } else { Alighted++; w.p.g.transform.SetParent(Peds.I.transform, true); Peds.I.Adopt(w.p, w.x, w.z); } L.RemoveAt(n); continue; }
                    w.x += dx / l * st; w.z += dz / l * st; w.face = Mathf.Atan2(dx, dz); w.seed += dt * 6; w.p.Animate(w.seed, .55f); w.p.Place(w.x, Hypot(w.x - w.to.x, w.z - w.to.y) < .5f && w.mode == 1 ? .4f : Mathf.Max(.25f, GY(w.x, w.z)), w.z, w.face);
                }
            }
            if (served.Count > 200) served.Clear();
        }

        // ---------- gece tilkisi ----------
        void Foxy(float dt, float h)
        {
            bool night = h > 22.5f || h < 5; if (fox == null) { if (!night || fr % 60 != 0) return; int i = Mathf.FloorToInt(pl.x / B) + Random.Range(-1, 2), j = Mathf.FloorToInt(pl.z / B) + Random.Range(-1, 2); if (!ChunkManager.Suburb(i, j) || WB(i, j) || Net.AveIn(i, j) != null || Seen(i * B + 32, j * B + 32, 20)) return; fox = new Pet(root, "dogfox"); foxI = i; foxJ = j; foxT = Random.value * 200; return; }
            float sp = 1.6f + 1.2f * Mathf.Sin(Time.time * .3f); const float E = RW + 2.3f, L = B - 2 * E; float t = Mod(foxT, L * 4); int k = Mathf.Min(3, (int)(t / L)); float f = t - k * L, x0 = foxI * B + E, z0 = foxJ * B + E; var p = k == 0 ? new Vector3(x0 + f, z0, Mathf.PI / 2) : k == 1 ? new Vector3(x0 + L, z0 + f, 0) : k == 2 ? new Vector3(x0 + L - f, z0 + L, -Mathf.PI / 2) : new Vector3(x0, z0 + L - f, Mathf.PI);
            float d = Hypot(p.x - pl.x, p.y - pl.z); if (d < 12) sp = 7; foxT += sp * dt; fox.Step(sp * dt * 6); fox.Place(p.x, .25f, p.y, p.z); if (d > 130 || (!night && !Seen(p.x, p.y))) { fox.Kill(); fox = null; }
        }
    }
}
