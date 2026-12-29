using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Trafik (JS: planNext, rbEnter/rbMove, aveEnter/aveMove, spawnCar, updateAI) ve iki katlı hat otobüsleri
    /// (JS: BLINES, busPos, busModel, busStep, busPush). Otobüs güzergahları ve durakları Tools/bake_landmarks.js ile
    /// Resources/Landmarks/BusData.json'a pişirilir; durak sundurmaları simge yapı geometrisinin içinde.
    /// Araçlar ızgarada sağdan gider (laneOf), kavşakta düz/sağa/sola rastgele döner, göbekte döner, caddelere girer.
    /// </summary>
    [DefaultExecutionOrder(10)] // oyuncudan sonra (JS frame: updateCar/updateFoot → updateAI → updatePeds)
    public partial class Traffic : MonoBehaviour
    {
        public static Traffic I { get; private set; }
        public const int MaxCars = 26;
        static readonly float RE = Mathf.Sqrt(Net.RC * Net.RC - LANE * LANE);

        public class Next { public float at; public Vector2Int nd; public int aveK = -1, aveDn; public float aveS = -1; public Net.RB rbR; public Vector2Int rbOd; public int zd = -1; }
        public class AveState { public int k, dn; public float s; }
        public class RbState { public Net.RB R; public Vector2Int od; public float a, aE, ex, ez; }

        [System.Serializable] public class BusLine { public string no, dest; public bool ok; public float[] pts, cum, sl, slow, stopS, busS; public int[] stopI, busSi; public float L; }
        [System.Serializable] public class BusStop { public float x, z, dx, dz, px, pz; public string name; public int[] li; public float[] s; }
        [System.Serializable] class BusData { public BusLine[] lines; public BusStop[] stops; }
        public static BusLine[] BLINES = new BusLine[0];
        public static BusStop[] BSTOPS = new BusStop[0];
        public static readonly List<Car> buses = new List<Car>();

        /// <summary>Test sayaçları: göbeğe / caddeye giriş, caddeden ızgaraya çıkış.</summary>
        public static int nRb, nAve, nAveOut, nLinkIn, nLinkOut;

        PlayerController pl;
        Transform root;
        float manage;

        void Awake() { I = this; root = new GameObject("Trafik").transform; root.SetParent(transform, false); }

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            LoadBuses(); MakeLinks();
            for (int k = 0; k < MaxCars; k++) SpawnCar(true); for (int k = 0; k < 5; k++) SpawnCar(true, true);
        }

        void Update()
        {
            using var _perf = Perf.Traffic.Auto();
            float dt = Mathf.Min(.05f, Time.deltaTime);
            UpdateAI(dt);
            if ((manage += dt) > .5f)
            {
                manage = 0;
                for (int n = Cars.all.Count - 1; n >= 0; n--) { var c = Cars.all[n]; if (c != pl.pcar && !c.bl && Hypot(c.x - pl.x, c.z - pl.z) > 290) Cars.Remove(c); }
                int ai = 0, bk = 0; foreach (var c in Cars.all) if (c.ai && !c.bl) { if (c.bike) bk++; else ai++; }
                if (bk < JsRound(6 * Peds.Busy(Clock.Minutes / 60))) SpawnCar(false, true);
                if (ai < MaxCars) SpawnCar(false);
            }
            Cars.SyncAll(dt);
        }

        // =====================================================================
        //  ızgara yardımcıları
        // =====================================================================
        static Vector2Int RightOf(Vector2Int d) => new Vector2Int(-d.y, d.x);   // (x, z) → (-z, x)
        static Vector2Int LaneOf(Vector2Int d) => new Vector2Int(d.y, -d.x);    // sağ şerit yönü
        public static bool SegOpen(int I, int J, Vector2Int d) =>
            d.x > 0 ? !Net.HClosed(I, J) : d.x < 0 ? !Net.HClosed(I - 1, J) : d.y > 0 ? !Net.VClosed(I, J) : !Net.VClosed(I, J - 1);
        static readonly Vector2Int[] DIRS = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        static Vector2Int Dir(Car c) => new Vector2Int(Mathf.RoundToInt(c.dx), Mathf.RoundToInt(c.dz));
        static void SetDir(Car c, Vector2Int d) { c.dx = d.x; c.dz = d.y; }
        static T Pick<T>(IList<T> a) => a[Mathf.Min(a.Count - 1, (int)(Random.value * a.Count))];

        /// <summary>JS: avePos(A, s) → (x, z, dx, dz).</summary>
        public static Vector4 AvePos(Net.Ave A, float s)
        {
            s = Clamp(s, 0, A.len); var g = A.segs[0];
            foreach (var q in A.segs) if (s >= q.s0) g = q;
            float t = s - g.s0; return new Vector4(g.ax + g.dx * t, g.az + g.dz * t, g.dx, g.dz);
        }

        // =====================================================================
        //  rota planı
        // =====================================================================
        struct Opt { public Vector2Int d; public float w; public int aveK, aveDn; public float aveS, at; }

        // ---------- köprü–cadde bağlantıları (Unity'ye özel) ----------
        /// <summary>Izgara düğümünden d yönünde düz gidip caddeye ortasından katılma. Tower Bridge: ızgarada köprü (8,8) parçasında
        /// biter, (8,9) ray geçişi yüzünden kapalı; oysa tabliye güneyde Tooley Street'e (z≈621) iner. Araç (8,9) düğümünü geçip
        /// at'ta caddeye s noktasından girer; caddede o noktadan geçen araç da köprüye (−d yönünde) dönebilir.</summary>
        public class Link { public int I, J; public Vector2Int d; public int k, dn; public float s, at; }   // dn: katılım yönü (0: iki yön; dar açılı katılımda yalnız akış yönü)
        public static readonly List<Link> LINKS = new List<Link>();
        static void MakeLinks()
        {
            LINKS.Clear(); ZoneJoins();
            int k = Net.AVE.FindIndex(A => A.name == "Tooley Street"); if (k < 0) return;
            var T = Net.AVE[k]; float bx = 8 * B, best = 1e9f, bs = 0;
            for (float q = 0; q <= T.len; q += .25f) { var pp = AvePos(T, q); if (Mathf.Abs(pp.x - bx) < best) { best = Mathf.Abs(pp.x - bx); bs = q; } }
            if (best < 1) LINKS.Add(new Link { I = 8, J = 9, d = new Vector2Int(0, 1), k = k, s = bs, at = AvePos(T, bs).y });
        }
        static Link LinkAt(int I, int J, Vector2Int d) { foreach (var L in LINKS) if (L.I == I && L.J == J && L.d == d) return L; return null; }
        /// <summary>Bağlantı koridorunda mı (düğümden caddeye; ızgarada kapalı parça sayıldığı için OnPlaza doğru döner).</summary>
        public static bool OnLinkRoad(float x, float z) => OnLink(x, z);
        static bool OnLink(float x, float z)
        {
            foreach (var L in LINKS)
            {
                float a0 = L.d.x != 0 ? L.I * B : L.J * B, u = L.d.x != 0 ? x : z, v = L.d.x != 0 ? z - L.J * B : x - L.I * B;
                if (Mathf.Abs(v) < RW && (u - a0) * (u - L.at) <= 0) return true;
            }
            return false;
        }

        /// <summary>Sonraki dönüş noktasını seç. JS: planNext.</summary>
        static void PlanNext(Car c, bool noZone = false)
        {
            var d = Dir(c);
            bool ax = d.x != 0; float p = ax ? c.x : c.z; int s = ax ? d.x : d.y; var rt = RightOf(d);
            if (StreetZone.On && !noZone && !c.bike && ZonePlan(c, d, p, s)) return;   // organik sokak kapısı
            int road = JsRound((ax ? c.z : c.x) / B);
            float n = s > 0 ? (Mathf.Floor(p / B) + 1) * B : (Mathf.Ceil(p / B) - 1) * B;
            var opts = new List<Opt>(6);
            for (int k = 0; k < 2; k++)
            {
                int nI = Mathf.RoundToInt(n / B), I = ax ? nI : road, J = ax ? road : nI;
                opts.Clear();
                foreach (var (o, w) in new[] { (d, .5f), (rt, .25f), (-rt, .25f) }) if (SegOpen(I, J, o)) opts.Add(new Opt { d = o, w = w, aveK = -1 });
                var lk = LinkAt(I, J, d);
                if (lk != null)
                    foreach (var (dn, w) in new[] { (1, .7f), (-1, .3f) })
                    {
                        var A = Net.AVE[lk.k]; if (lk.dn != 0 && dn != lk.dn || A.PedS(lk.s + dn * 8)) continue;
                        opts.Add(new Opt { w = w, aveK = lk.k, aveDn = dn, aveS = lk.s, at = lk.at });
                    }
                if (opts.Count == 0) opts.Add(new Opt { d = -d, w = 1, aveK = -1 });
                var rbn = Net.RbAt(I, J);
                if (rbn != null)
                {
                    var od = Weighted(opts).d;
                    float at = n - s * RE; if ((at - p) * s <= .05f) at = p + s * .06f;
                    c.next = new Next { at = at, rbR = rbn, rbOd = od }; return;
                }
                if (Net.AVN.TryGetValue((I, J), out var av) && (n - p) * s > .05f)
                    foreach (var e in av) if (!Net.AVE[e.k].PedS(e.dn > 0 ? 0 : Net.AVE[e.k].len)) opts.Add(new Opt { w = .35f, aveK = e.k, aveDn = e.dn });   // yaya ucundan girilmez
                var nd = Weighted(opts);
                if (nd.aveK >= 0 && nd.aveS > 0) { nLinkIn++; c.next = new Next { at = nd.at, aveK = nd.aveK, aveDn = nd.aveDn, aveS = nd.aveS }; return; }   // köprüden caddeye
                if (nd.aveK >= 0) { c.next = new Next { at = n, aveK = nd.aveK, aveDn = nd.aveDn }; return; }
                var nr = LaneOf(nd.d); float at2 = n + (ax ? nr.x : nr.y) * LANE;
                if ((at2 - p) * s > .05f) { c.next = new Next { at = at2, nd = nd.d }; return; }
                n += s * B;
            }
            c.next = new Next { at = n, nd = d };
        }

        static Opt Weighted(List<Opt> opts)
        {
            float tot = 0; foreach (var o in opts) tot += o.w;
            float q = Random.value * tot;
            foreach (var o in opts) if ((q -= o.w) < 0) return o;
            return opts[0];
        }

        // ---------- göbek ----------
        static void RbEnter(Car c, Net.RB R, Vector2Int od)
        {
            nRb++;
            var ln = LaneOf(od);
            float ex = R.x + od.x * RE + ln.x * LANE, ez = R.z + od.y * RE + ln.y * LANE, a0 = Mathf.Atan2(c.z - R.z, c.x - R.x);
            float aE = Mathf.Atan2(ez - R.z, ex - R.x);
            while (aE < a0 + .35f) aE += 6.2832f;
            float ox = c.x, oz = c.z;
            c.rb = new RbState { R = R, od = od, a = a0, aE = aE, ex = ex, ez = ez }; c.next = null;
            c.x = R.x + Mathf.Cos(a0) * Net.RC; c.z = R.z + Mathf.Sin(a0) * Net.RC; c.ox += ox - c.x; c.oz += oz - c.z;
            c.dx = -Mathf.Sin(a0); c.dz = Mathf.Cos(a0);
        }

        static void RbMove(Car c, float dt)
        {
            var q = c.rb; q.a += c.sp * dt / Net.RC;
            if (q.a >= q.aE)
            {
                float ox = c.x, oz = c.z; c.rb = null; SetDir(c, q.od); c.x = q.ex; c.z = q.ez; c.ox += ox - c.x; c.oz += oz - c.z;
                PlanNext(c); return;
            }
            c.x = q.R.x + Mathf.Cos(q.a) * Net.RC; c.z = q.R.z + Mathf.Sin(q.a) * Net.RC; c.dx = -Mathf.Sin(q.a); c.dz = Mathf.Cos(q.a);
        }

        // ---------- cadde ----------
        static Vector4 AveLane(Car c)
        {
            var A = Net.AVE[c.av.k]; var p = AvePos(A, c.av.s);
            float dx = p.z * c.av.dn, dz = p.w * c.av.dn;   // ln = laneOf(d) = (dz, -dx)
            return new Vector4(p.x + dz * LANE, p.y - dx * LANE, dx, dz);
        }

        static void AveEnter(Car c, int k, int dn, float s0)
        {
            nAve++;
            float ox = c.x, oz = c.z; c.av = new AveState { k = k, dn = dn, s = s0 };
            var l = AveLane(c); c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w; c.next = null; c.ox += ox - c.x; c.oz += oz - c.z;
        }

        static void AveMove(Car c, float dt)
        {
            var A = Net.AVE[c.av.k]; float s0 = c.av.s; c.av.s += c.av.dn * c.sp * dt;
            if (StreetZone.On && ZoneFromAve(c, s0)) return;   // organik sokağa dönüş
            // bağlantı noktasından geçerken köprüye dön (%40)
            foreach (var L in LINKS)
                if (L.k == c.av.k && (L.dn == 0 || c.av.dn == -L.dn) && (s0 - L.s) * (c.av.s - L.s) < 0 && Random.value < .4f)
                {
                    var bd = -L.d; var bl = LaneOf(bd); float ox = c.x, oz = c.z;
                    nLinkOut++; c.av = null; SetDir(c, bd);
                    if (bd.x != 0) { c.x = L.at; c.z = L.J * B + bl.y * LANE; } else { c.x = L.I * B + bl.x * LANE; c.z = L.at; }
                    c.ox += ox - c.x; c.oz += oz - c.z; PlanNext(c); return;
                }
            // yaya kısmına (Tooley batısı) girmez: bollard sırasından önce geri döner (çıkmaz uçtaki gibi)
            if (A.PedS(c.av.s)) { c.av.s -= c.av.dn * c.sp * dt; c.av.dn = -c.av.dn; var lt = AveLane(c); c.x = lt.x; c.z = lt.y; c.dx = lt.z; c.dz = lt.w; return; }
            if (c.av.s < 0 || c.av.s > A.len)
            {
                var p = A.pts[c.av.dn > 0 ? A.pts.Length - 1 : 0];
                int I = JsRound(p.x / B), J = JsRound(p.y / B); float ox = c.x, oz = c.z, bx = c.dx, bz = c.dz;
                var ds = new List<Vector2Int>();
                foreach (var d0 in DIRS) if (SegOpen(I, J, d0) && d0.x * bx + d0.y * bz > -.6f) ds.Add(d0);
                if (ds.Count == 0) { c.av.dn = -c.av.dn; c.av.s = Clamp(c.av.s, 0, A.len); return; }
                var d = Pick(ds); var ln = LaneOf(d);
                nAveOut++; c.av = null; SetDir(c, d); c.x = I * B + ln.x * LANE; c.z = J * B + ln.y * LANE; c.ox += ox - c.x; c.oz += oz - c.z;
                PlanNext(c); return;
            }
            var l = AveLane(c); c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w;
        }

        // =====================================================================
        //  doğma / güncelleme
        // =====================================================================
        /// <summary>Oyuncunun 70–260 m çevresinde (near: 20 m'den) yeni bir araba. JS: spawnCar.</summary>
        public Car SpawnCar(bool near, bool bike = false)
        {
            float px0 = pl.x, pz0 = pl.z;
            if (!bike && StreetZone.On) { var zc = ZoneSpawn(px0, pz0, near); if (zc != null) return zc; }
            if (!bike && Random.value < .3f)
                for (int tries = 0; tries < 8; tries++)
                {
                    int k = (int)(Random.value * Net.AVE.Count); var A = Net.AVE[k];
                    float s0 = 10 + Random.value * (A.len - 20); int dn = Random.value < .5f ? 1 : -1;
                    if (A.PedS(s0)) continue;
                    var pp = AvePos(A, s0); float dist = Hypot(pp.x - px0, pp.y - pz0);
                    if (dist < (near ? 20 : 70) || dist > 260) continue;
                    if (Crowded(pp.x, pp.y)) continue;
                    var c = Car.Make("sehir", null, Random.value < .2f); c.g.transform.SetParent(root, false);
                    c.av = new AveState { k = k, dn = dn, s = s0 };
                    var l = AveLane(c); c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w; c.h = Mathf.Atan2(c.dx, c.dz); c.sp = c.max;
                    return Cars.Add(c);
                }
            for (int tries = 0; tries < 10; tries++)
            {
                int ni = Mathf.FloorToInt(px0 / B) + (int)(Random.value * 9) - 4, nj = Mathf.FloorToInt(pz0 / B) + (int)(Random.value * 9) - 4;
                var d = Pick(DIRS); float t = 12 + Random.value * (B - 24);
                if (!SegOpen(ni, nj, d)) continue;
                var ln = LaneOf(d); float x = ni * B + d.x * t + ln.x * LANE, z = nj * B + d.y * t + ln.y * LANE, dist = Hypot(x - px0, z - pz0);
                if (dist < (near ? 20 : 70) || dist > 260) continue;
                if (Crowded(x, z)) continue;
                var c = bike ? Car.MakeBike() : Car.Make("sehir", null, Random.value < .2f); c.g.transform.SetParent(root, false);
                c.x = x; c.z = z; SetDir(c, d); c.h = Mathf.Atan2(d.x, d.y); c.sp = c.max;
                PlanNext(c);
                return Cars.Add(c);
            }
            return null;
        }

        /// <summary>Test için: ızgarada (x, z) noktasına d yönünde araba koy (şerit konumu çağıran verir).</summary>
        public Car SpawnOnGrid(float x, float z, Vector2Int d)
        {
            var c = Car.Make("sehir", null, false); c.g.transform.SetParent(root, false);
            c.x = x; c.z = z; SetDir(c, d); c.h = Mathf.Atan2(d.x, d.y); c.sp = c.max; PlanNext(c);
            return Cars.Add(c);
        }

        /// <summary>Test için: k. caddenin s noktasına dn yönünde araba koy.</summary>
        public Car SpawnOnAve(int k, float s0, int dn)
        {
            var c = Car.Make("sehir", null, false); c.g.transform.SetParent(root, false);
            c.av = new AveState { k = k, dn = dn, s = s0 };
            var l = AveLane(c); c.x = l.x; c.z = l.y; c.dx = l.z; c.dz = l.w; c.h = Mathf.Atan2(c.dx, c.dz); c.sp = c.max;
            return Cars.Add(c);
        }

        static bool Crowded(float x, float z) { foreach (var o in Cars.all) if (Hypot(o.x - x, o.z - z) < 14) return true; return false; }

        /// <summary>JS: updateAI (son konumlandırma döngüsü Cars.SyncAll'da).</summary>
        void UpdateAI(float dt)
        {
            for (int n = Cars.all.Count - 1; n >= 0; n--)
            {
                var c = Cars.all[n];
                if (c.ai && !c.bl && c.av == null && c.rb == null && c.zs == null && !c.parked && (Net.OnPlaza(c.x, c.z) || Water(c.x, c.z)) && !OnLink(c.x, c.z)) Cars.Remove(c);
            }
            foreach (var c in Cars.all)
            {
                if (!c.ai) continue;
                if (c.bl) { if (!c.tram) BusStep(c, dt); continue; }   // tramvayları Tramlink sürer
                if (c.Down) { c.sp = 0; continue; }   // yere düşmüş bisikletli (BikeFall.cs)
                if (c.zs != null) { ZoneStep(c, dt); continue; }
                bool blocked = false, fallen = FallenAhead(c, 10);
                if (c.ghost > 0) c.ghost -= dt;
                else
                {
                    foreach (var o in Cars.all) if (o != c && !o.bike && Ahead(c, o.x, o.z, 10)) { blocked = true; break; }
                    if (!pl.inCar && pl.ms == "none" && Ahead(c, pl.x, pl.z, 10)) blocked = true;
                }
                float rl = c.ghost > 0 ? 99 : RiderAhead(c);   // bisikletlinin arkasında yavaşlar, ~3,5 sn sonra sollar
                if (fallen) { blocked = true; c.wait = 0; }   // düşenin üstünden geçmez, kalkmasını bekler
                else if (blocked || rl < c.max && !c.bike) { if ((c.wait += dt) > 3.5f) { c.ghost = 2.5f; c.wait = 0; } } else c.wait = 0;
                float tgt = blocked || PedAhead(c, 10) || StreetZone.On && ZoneHold(c) ? 0 : Mathf.Min(c.max, rl); c.sp += Clamp(tgt - c.sp, -22 * dt, 7 * dt);   // Unity'ye özel: geçitteki yayaya yol ver, bisikletlinin arkasında yavaşla
                if (c.av != null) AveMove(c, dt);
                else if (c.rb != null) RbMove(c, dt);
                else
                {
                    var d = Dir(c); bool ax = d.x != 0; int s = ax ? d.x : d.y; float np = (ax ? c.x : c.z) + s * c.sp * dt;
                    if ((np - c.next.at) * s >= 0)
                    {
                        if (ax) c.x = c.next.at; else c.z = c.next.at;
                        var nx = c.next;
                        if (nx.zd >= 0) { if (!ZoneFromGrid(c, nx.zd)) PlanNext(c, true); }
                        else if (nx.aveK >= 0) AveEnter(c, nx.aveK, nx.aveDn, nx.aveS >= 0 ? nx.aveS : nx.aveDn > 0 ? 0 : Net.AVE[nx.aveK].len);
                        else if (nx.rbR != null) RbEnter(c, nx.rbR, nx.rbOd);
                        else { SetDir(c, nx.nd); PlanNext(c); }
                    }
                    else if (ax) c.x = np; else c.z = np;
                }
                float th = Mathf.Atan2(c.dx, c.dz);
                c.h += Mathf.Atan2(Mathf.Sin(th - c.h), Mathf.Cos(th - c.h)) * Mathf.Min(1, dt * 7);
            }
        }

        /// <summary>Önde yola inmiş yaya var mı (Peds.Crossers); bekleme sayacına girmez, araç yayanın içinden geçmez.</summary>
        static bool PedAhead(Car c, float len) { foreach (var q in Peds.Crossers) if (Ahead(c, q.x, q.y, len)) return true; return false; }
        static bool FallenAhead(Car c, float len) { foreach (var o in Cars.all) if (o.bike && o != c && o.Down) { var p = o.BikeAt; if (Ahead(c, p.x, p.y, len)) return true; } return false; }
        /// <summary>Önde bisikletli varsa hız sınırı; yoksa 99.</summary>
        static float RiderAhead(Car c)
        {
            float m = 99; foreach (var r in Cars.all) if (r.bike && !r.Down && r != c && r.dx * c.dx + r.dz * c.dz > -.3f && Ahead(c, r.x, r.z, c.bl ? 15 : 11)) m = Mathf.Min(m, Mathf.Max(1.5f, r.sp * .9f)); return m;
        }
        /// <summary>(x, z) aracın önünde mi: ileri 0..len, yanal 2.2 m içinde.</summary>
        static bool Ahead(Car c, float x, float z, float len)
        {
            float rx = x - c.x, rz = z - c.z, al = rx * c.dx + rz * c.dz;
            return al > 0 && al < len && Mathf.Abs(rx * c.dz - rz * c.dx) < 2.2f;
        }

        // =====================================================================
        //  hat otobüsleri
        // =====================================================================
        static (Mesh paint, Mesh detail, Mesh glass, Mesh text) busM; static Material busGlass;

        // ---------- otobüs şeritleri (Unity'ye özel) ----------
        static HashSet<(bool, int, int, int)> busLanes;
        /// <summary>Izgara parçasının bir yanı otobüs hattı güzergahında mı: alongX → H(I,J) (x boyunca), değilse V(I,J);
        /// side = yol ekseninden şeridin yanı (±1, z ya da x yönünde). Yol işaretleri (ChunkManager.Marks) kırmızı şerit çizer.</summary>
        public static bool BusLane(bool alongX, int I, int J, int side)
        {
            if (busLanes == null)
            {
                busLanes = new HashSet<(bool, int, int, int)>();
                var data = JsonUtility.FromJson<BusData>(Resources.Load<TextAsset>("Landmarks/BusData").text);
                foreach (var R in data.lines)
                {
                    if (!R.ok || R.pts == null) continue;
                    int m = R.pts.Length / 2;
                    for (int k = 0; k < m; k++)
                    {
                        float ax = R.pts[k * 2], az = R.pts[k * 2 + 1], bx = R.pts[(k + 1) % m * 2], bz = R.pts[(k + 1) % m * 2 + 1];
                        float ex = bx - ax, ez = bz - az, l = Hypot(ex, ez);
                        bool hx = Mathf.Abs(ez) < .05f, hz = Mathf.Abs(ex) < .05f;
                        if (l < 2 || !(hx || hz)) continue;   // viraj ve U dönüşü eğrileri
                        // güzergah noktası şerit ortasında: eksenden ±LANE
                        float rc = hx ? az : ax; int road = JsRound(rc / B); float v = rc - road * B;
                        if (Mathf.Abs(Mathf.Abs(v) - LANE) > .3f) continue;
                        int sd = v > 0 ? 1 : -1;
                        for (float t = .5f; t < l - .5f; t += 2)
                        {
                            float u = (hx ? ax + ex / l * t : az + ez / l * t);
                            int seg = Mathf.FloorToInt(u / B);
                            busLanes.Add(hx ? (true, seg, road, sd) : (false, road, seg, sd));
                        }
                    }
                }
            }
            return busLanes.Contains((alongX, I, J, side));
        }

        /// <summary>Çalışan hatların güzergah noktaları (x, z çiftleri, kapalı). Park cepleri bunlardan uzak durur (ChunkManager.Kerb).</summary>
        public static IEnumerable<float[]> RoutePts()
        {
            foreach (var R in JsonUtility.FromJson<BusData>(Resources.Load<TextAsset>("Landmarks/BusData").text).lines) if (R.ok && R.pts != null) yield return R.pts;
        }

        static Vector2[] stopPts;
        /// <summary>Otobüs duraklarının yol ve sundurma noktaları (sokak eşyası bunlardan uzak durur). Veri yüklenmeden de çalışır:
        /// bloklar Traffic.Start'tan önce kurulabiliyor.</summary>
        public static Vector2[] StopPts()
        {
            if (stopPts == null)
            {
                var data = JsonUtility.FromJson<BusData>(Resources.Load<TextAsset>("Landmarks/BusData").text);
                var l = new List<Vector2>();
                foreach (var s in data.stops) { l.Add(new Vector2(s.x, s.z)); l.Add(new Vector2(s.px, s.pz)); }
                stopPts = l.ToArray();
            }
            return stopPts;
        }

        void LoadBuses()
        {
            var data = JsonUtility.FromJson<BusData>(Resources.Load<TextAsset>("Landmarks/BusData").text);
            BLINES = data.lines; BSTOPS = data.stops; buses.Clear();
            for (int li = 0; li < BLINES.Length; li++)
            {
                var Ln = BLINES[li]; if (!Ln.ok) continue;
                for (int k = 0; k < Ln.busS.Length; k++)
                {
                    var c = BusModel(li);
                    c.s = Ln.busS[k]; c.si = Ln.busSi[k];
                    BusStep(c, 0);
                    Cars.Add(c); buses.Add(c);
                }
            }
            Debug.Log($"[AsfaltSehir] otobüs: {buses.Count} otobüs, {BSTOPS.Length} durak");
        }

        /// <summary>JS: busModel — kırmızı iki katlı gövde, camlar, kapılar, hat tabelaları.</summary>
        Car BusModel(int li)
        {
            Car.InitMats();
            var Ln = BLINES[li];
            var c = new Car { kind = "bus", st = CarKind.All["bus"], bl = true, li = li, max = 10, g = new GameObject("Otobüs " + Ln.no) };
            c.g.transform.SetParent(root, false);
            if (!busGlass)
            {   // Unity'ye özel: ayrıntılı gövde (ChunkManager.CarModel.cs), gece içi aydınlık camlar
                busM = ChunkManager.BusMesh(); busGlass = CityAssets.Mat(Ct.Hex(0x1a2128)); busGlass.SetFloat("_Rough", .05f); busGlass.SetFloat("_F0", .06f); DayNight.Register(busGlass, "nbus");
            }
            c.body = Car.Part(c.g.transform, "govde", busM.paint, Car.MatFor(0xb5121f)); Car.Part(c.g.transform, "ayrinti", busM.detail, CityAssets.Prop); Car.Part(c.g.transform, "cam", busM.glass, busGlass, false); Car.Part(c.g.transform, "yazi", busM.text, CityAssets.Letters, false);
            var dm = SignMat(li);
            foreach (var (x, z, ry, w) in new[] { (0f, 5.46f, 0f, 2f), (0f, -5.46f, Mathf.PI, 2f), (1.32f, 2.6f, Mathf.PI / 2, 1.7f) })
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(c.g.transform, false);
                float y = Mathf.Abs(z) < 5 ? 4.1f : 2.62f;
                p.transform.localPosition = new Vector3(x, y, -z); p.transform.localRotation = Ct.Yaw(ry); p.transform.localScale = new Vector3(w, .34f, 1);
                var mr = p.GetComponent<MeshRenderer>(); mr.sharedMaterial = dm; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            c.Wheels(.48f, (-1.12f, 3.6f), (1.12f, 3.6f), (-1.12f, -3.3f), (1.12f, -3.3f));
            foreach (float x in new[] { -.8f, .8f }) { Person.Bx(c.g.transform, .42f, .18f, .08f, Car.head, x, 1, 5.47f); Person.Bx(c.g.transform, .42f, .18f, .08f, Car.tail, x, 1, -5.47f); }
            return c;
        }

        static readonly Dictionary<int, Material> signMats = new Dictionary<int, Material>();
        static Material SignMat(int li)
        {
            if (signMats.TryGetValue(li, out var m)) return m;
            m = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { mainTexture = Resources.Load<Texture2D>("Landmarks/bus_" + li) };
            return signMats[li] = m;
        }

        /// <summary>Güzergah üzerinde s'deki nokta. JS: busPos.</summary>
        public static Vector2 BusPos(BusLine R, float s)
        {
            s = Mod(s, R.L); int lo = 0, hi = R.cum.Length - 1;
            while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (R.cum[mid] <= s) lo = mid; else hi = mid - 1; }
            int m = R.pts.Length / 2, b = (lo + 1) % m;
            float l = R.sl[lo] > 0 ? R.sl[lo] : 1, t = (s - R.cum[lo]) / l;
            return new Vector2(R.pts[lo * 2] + (R.pts[b * 2] - R.pts[lo * 2]) * t, R.pts[lo * 2 + 1] + (R.pts[b * 2 + 1] - R.pts[lo * 2 + 1]) * t);
        }

        /// <summary>Durağa yavaşla, 8 sn bekle, virajlarda yavaşla, öndekine dur; içindeysen durak anonsu. JS: busStep.</summary>
        void BusStep(Car c, float dt)
        {
            var R = BLINES[c.li]; int ns = R.stopS.Length; bool me = pl && pl.ms == "bus" && pl.bus == c;
            if (c.dw > 0) { c.dw -= dt; c.sp = 0; if (c.dw <= 0) { c.si = (c.si + 1) % ns; if (me) Hud.Toast(R.no + " · Sonraki durak: " + PlayerController.StopName(R, c.si)); } }
            else if (dt > 0)
            {
                float stS = R.stopS[c.si], ds = Mod(stS - c.s, R.L);
                float v = Mathf.Min(10, Mathf.Sqrt(2 * 2.2f * Mathf.Max(0, ds - .3f)));
                for (int k = 0; k < R.slow.Length; k += 2) { float dq = Mod(R.slow[k] - c.s, R.L); if (dq < 35) v = Mathf.Min(v, Mathf.Sqrt(R.slow[k + 1] * R.slow[k + 1] + 4.4f * dq)); }
                bool bl = false;
                foreach (var o in Cars.all) if (o != c && !o.bike && Ahead(c, o.x, o.z, 13)) { bl = true; break; }
                if (!bl && pl && !pl.inCar && pl.ms == "none" && Ahead(c, pl.x, pl.z, 13)) bl = true;
                if (c.ghost > 0) { c.ghost -= dt; bl = false; } else if (bl) { if ((c.wait += dt) > 4) { c.ghost = 2.5f; c.wait = 0; } } else c.wait = 0;
                if (bl || PedAhead(c, 13) || FallenAhead(c, 15)) v = 0; if (c.ghost <= 0) v = Mathf.Min(v, RiderAhead(c));
                c.sp += Clamp(v - c.sp, -5 * dt, 2.5f * dt); c.s = Mod(c.s + c.sp * dt, R.L);
                float d2 = Mod(stS - c.s, R.L);
                if ((d2 < .6f || d2 > R.L - 3) && c.sp < 1) { c.s = stS; c.sp = 0; c.dw = 8; c.cur = c.si; if (me) { Hud.Chime(); Hud.Toast(R.no + " · " + PlayerController.StopName(R, c.si) + " · inmek için kapıya yürü"); } }
            }
            Vector2 p = BusPos(R, c.s), a = BusPos(R, c.s + 2.5f), b = BusPos(R, c.s - 2.5f);
            float l = Hypot(a.x - b.x, a.y - b.y); if (l == 0) l = 1;
            c.x = p.x; c.z = p.y; c.dx = (a.x - b.x) / l; c.dz = (a.y - b.y) / l; c.h = Mathf.Atan2(c.dx, c.dz);
        }

        /// <summary>Otobüsün dikdörtgen gövdesinden r yarıçaplı daireyi it. JS: busPush.</summary>
        public static bool BusPush(Car c, ref float x, ref float z, float r)
        {
            float s = Mathf.Sin(c.h), k = Mathf.Cos(c.h), dx = x - c.x, dz = z - c.z, u = dx * s + dz * k, v = dx * k - dz * s, U = 5.5f + r, V = 1.3f + r;
            if (Mathf.Abs(u) >= U || Mathf.Abs(v) >= V) return false;
            if (U - Mathf.Abs(u) < V - Mathf.Abs(v)) { float nu = (u < 0 ? -1 : 1) * U; x = c.x + nu * s + v * k; z = c.z + nu * k - v * s; return true; }
            float nv = (v < 0 ? -1 : 1) * V; x = c.x + u * s + nv * k; z = c.z + u * k - nv * s; return true;
        }
    }
}
