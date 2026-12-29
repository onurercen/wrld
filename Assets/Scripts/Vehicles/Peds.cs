using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Kaldırımda yürüyen yayalar (JS: peds, PEDSEG, spawnPed, pedPos, updatePeds).
    /// İki tür: blok çevresini kaldırımdan dolaşanlar ve yaya meydanlarında (PEDH/PEDV) gidip gelenler.
    /// Oyuncunun arabası yaklaşınca kenara çekilir, çarparsa yere düşer.
    /// Unity'ye özel: saate ve semte göre kıyafet/kalabalık, çiftler, çocuklu ve köpekli yürüyenler, koşucular; köşede geçitten karşı bloğa geçerler
    /// (araba boşluğu bekler, yola inince Traffic durur: Crossers). Durakta inenler Adopt ile buraya katılır.
    /// </summary>
    [DefaultExecutionOrder(11)]
    public partial class Peds : MonoBehaviour
    {
        public const int MaxPeds = 150;
        const float PE = RW + 1.5f, PL = B - 2 * PE, XL = 2 * PE;

        class Ped
        {
            public Person p, m; public Pet dog; public float[] seg; public int i, j;
            public float lat, t, dir, sp, off, down, ph, x, z, face, y = .25f, cy = .25f, amt = .6f, ms = .62f;
            public int cr, ck, cd; public float q, cw, cx, cz; public Vector2 slide; public int lp = -1; public StreetZone.Cross zx; public bool zb;   // lp: bölge kaldırım döngüsü, zx: bölge geçişi (zb: b'den a'ya) · cr: 1 geçitte; ck kenar, cd yön; q ilerleme; slide: çizgiye kayarak katılma payı
        }

        readonly List<Ped> peds = new List<Ped>();
        static readonly List<float[]> PEDSEG = new List<float[]>();
        /// <summary>Şu an asfaltta olan yayalar (araçlar durur).</summary>
        public static readonly List<Vector2> Crossers = new List<Vector2>();
        public static Peds I; public static int CrossN;
        PlayerController pl; Transform root; float manage; int fr; bool first = true; Camera cam;

        public int Count => peds.Count;
        /// <summary>k. yayanın konumu ve yere düşmüş mü (test için).</summary>
        public Vector3 Info(int k) => new Vector3(peds[k].x, peds[k].z, peds[k].down);

        void Awake() { I = this; Crossers.Clear(); root = new GameObject("Yayalar").transform; root.SetParent(transform, false); }

        void Start()
        {
            pl = FindAnyObjectByType<PlayerController>();
            if (PEDSEG.Count == 0)
            {
                foreach (var (i, j) in Net.PEDH) PEDSEG.Add(new[] { i * B + RW, j * B, (i + 1) * B - RW, j * B });
                foreach (var (i, j) in Net.PEDV) PEDSEG.Add(new[] { i * B, j * B + RW, i * B, (j + 1) * B - RW });
                if (StreetZone.On) { StreetZone.Ready(); foreach (var p in StreetZone.Passages) PEDSEG.Add(new[] { p.x, p.y, p.z, p.w, .9f }); }   // iki cadde arası yaya geçitleri
                foreach (var c in ChunkManager.CHURCHES) if (ChunkManager.ChurchBlock(c.i, c.j))   // iki bloğa yayılan kilise: kuzey, güney ve iki uç kaldırımı
                {
                    const float o = RW + 1.5f; float x0 = c.i * B, x1 = x0 + 2 * B, z0 = c.j * B, z1 = z0 + B;
                    foreach (float z in new[] { z0 + o, z1 - o }) PEDSEG.Add(new[] { x0 + o, z, x1 - o, z, .6f }); foreach (float x in new[] { x0 + o, x1 - o }) PEDSEG.Add(new[] { x, z0 + o, x, z1 - o, .6f });
                }
                foreach (var s in SITES)   // stad çevresindeki kaldırım: blok boyu parçalar (5. sayı: dar şerit, ortadan en çok bu kadar sapar)
                {
                    const float o = RW + 2.9f; for (int a = s.i; a < s.i + s.w; a++) foreach (float z in new[] { s.Z0 + o, s.Z1 - o }) PEDSEG.Add(new[] { a * B + RW, z, (a + 1) * B - RW, z, 1.2f });
                    for (int b = s.j; b < s.j + s.h; b++) foreach (float x in new[] { s.X0 + o, s.X1 - o }) PEDSEG.Add(new[] { x, b * B + RW, x, (b + 1) * B - RW, 1.2f });
                }
            }
            lx = pl.x; lz = pl.z; Fill();
        }
        float lx, lz;
        /// <summary>Başlangıçta ve ışınlanınca çevre bir kerede dolar.</summary>
        void Fill() { first = true; float want = MaxPeds * Busy(Clock.Minutes / 60); for (int k = 0; k < MaxPeds * 2 && peds.Count < want; k++) Spawn(); first = false; }

        static T Pick<T>(IList<T> a) => a[Mathf.Min(a.Count - 1, (int)(Random.value * a.Count))];
        static bool PedH(int i, int j) => Net.PEDH.Contains((i, j)) && Net.HRem(i, j);
        static bool PedV(int i, int j) => Net.PEDV.Contains((i, j)) && Net.VRem(i, j);
        static bool BlkOk(int i, int j) => !StreetZone.Block(i, j) && InMap(i, j) && !WB(i, j) && !ShoreB(i, j) && Net.RbBlk(i, j) == null && !Net.CAMB.Contains((i, j)) && SiteAt(i, j) == null && !ChunkManager.ChurchBlock(i, j);   // stad çevresi: PEDSEG

        /// <summary>Sokağın kalabalığı: sabah ve akşam işe gidiş geliş, gece seyrek.</summary>
        public static float Busy(float h) => h < 5.5f ? .2f : h < 7 ? .5f : h < 9.5f ? 1 : h < 16 ? .85f : h < 19.5f ? 1 : h < 22 ? .7f : h < 23.5f ? .45f : .28f;

        /// <summary>Saate ve semte göre kim yürüyor.</summary>
        Ped Dress(Ped P, float dn)
        {
            float h = Clock.Minutes / 60, r = Random.value; bool rush = (h > 7 && h < 9.5f) || (h > 16.5f && h < 19), day = h > 8.5f && h < 19; string role = "any";
            if (r < (rush ? .34f : .13f) * (dn > .5f ? 1.3f : .4f)) role = "biz"; else if (r > .93f && (h < 10 || h > 16) && h > 5) { role = "jog"; P.sp = 2.7f + Random.value * .6f; P.amt = .95f; } else if (r > .84f && day && dn > .55f) role = "tour"; else if (r > .72f) role = "old"; else if (r > .7f && day) role = "work"; else if (r > .68f) role = "cour";
            P.p = Person.Make(root, role); if (role == "old") P.sp *= .8f; if (role == "jog") return P;
            float q = Random.value;
            if (role != "biz" && q < .2f) { P.m = Person.Make(root, role == "old" || role == "tour" ? role : "any"); P.sp = Mathf.Min(P.sp, 1.35f); }
            else if (role == "any" && q < .28f && h > 7 && h < 20) { P.m = Person.Make(root, "kid"); P.ms = .55f; P.sp = Mathf.Min(P.sp, 1.15f); }
            else if (role != "biz" && role != "tour" && q < .35f && dn < .75f) { P.dog = new Pet(root, Random.value < .5f ? "dogpale" : "dogdark"); P.sp = Mathf.Min(P.sp, 1.3f); }
            return P;
        }

        bool Seen(float x, float z)
        {   // ekranda beliriverme: kameranın önünde ve yakınsa orada doğmaz / kaybolmaz
            float d = Hypot(x - pl.x, z - pl.z); if (d > 110) return false; if (d < 14) return true; if (!cam) cam = Camera.main; if (!cam) return false;
            var v = cam.WorldToViewportPoint(Ct.W(x, 1, z)); return v.z > 0 && v.x > -.1f && v.x < 1.1f;
        }

        /// <summary>JS: spawnPed.</summary>
        void Spawn()
        {
            var near = new List<float[]>();
            foreach (var q in PEDSEG) if (Hypot((q[0] + q[2]) / 2 - pl.x, (q[1] + q[3]) / 2 - pl.z) < 170) near.Add(q);
            if (near.Count > 0 && Random.value < Mathf.Min(.4f, near.Count * .08f))
            {
                var q = Pick(near); bool hz = q[1] == q[3];
                if (q.Length > 4 || (hz ? PedH(Mathf.FloorToInt((q[0] + 1) / B), JsRound(q[1] / B)) : PedV(JsRound(q[0] / B), Mathf.FloorToInt((q[1] + 1) / B))))
                {   // yürüyüş şeridi: ortadaki ağaçlıklarla kenardaki bank/tezgâh arası
                    var P = new Ped { seg = q, lat = (Random.value < .5f ? -1 : 1) * (q.Length > 4 ? (.25f + Random.value * .75f) * q[4] : 1.55f + Random.value * .9f), t = Random.value * 100, dir = Random.value < .5f ? 1 : -1, sp = .8f + Random.value * .7f, ph = Random.value * 6 };
                    var v = Pos(P); P.x = v.x; P.z = v.y; if (!first && Seen(P.x, P.z)) return; Dress(P, .6f); if (P.amt > .9f) { P.sp = 1.3f; P.amt = .6f; } peds.Add(P); Put(P); return;
                }
            }
            // yakın bloklar daha sık seçilir (iki zarın toplamı); seyrek semtte ve banliyöde sokak daha sakin
            int bi = JsRound(pl.x / B - .5f + (Random.value + Random.value - 1) * 2.6f), bj = JsRound(pl.z / B - .5f + (Random.value + Random.value - 1) * 2.6f);
            if (StreetZone.Block(bi, bj)) { ZoneSpawn(bi, bj); return; }
            if (!BlkOk(bi, bj) || Random.value > (ChunkManager.Suburb(bi, bj) ? .3f : .45f + District(bi, bj))) return;
            var Q = new Ped { i = bi, j = bj, t = Random.value * PL * 4, dir = Random.value < .5f ? 1 : -1, sp = 1.1f + Random.value * .6f, ph = Random.value * 6 };
            var w = Pos(Q); Q.x = w.x; Q.z = w.y; if (!first && Seen(Q.x, Q.z)) return; Dress(Q, District(bi, bj)); Q.y = Mathf.Max(0, GY(Q.x, Q.z)); peds.Add(Q); Put(Q);
        }

        /// <summary>Otobüsten inen kişi en yakın kaldırım çizgisine kayarak katılır.</summary>
        public void Adopt(Person p, float x, float z)
        {
            int i = Mathf.FloorToInt(x / B), j = Mathf.FloorToInt(z / B); if (!BlkOk(i, j)) { Destroy(p.g); return; }
            float x0 = i * B + PE, z0 = j * B + PE, fx = Clamp(x - x0, 0, PL), fz = Clamp(z - z0, 0, PL); float[] d = { Mathf.Abs(z - z0), Mathf.Abs(x - x0 - PL), Mathf.Abs(z - z0 - PL), Mathf.Abs(x - x0) }; int k = 0; for (int q = 1; q < 4; q++) if (d[q] < d[k]) k = q;
            var P = new Ped { p = p, i = i, j = j, t = k * PL + (k == 0 ? fx : k == 1 ? fz : k == 2 ? PL - fx : PL - fz), dir = Random.value < .5f ? 1 : -1, sp = 1.2f + Random.value * .5f, x = x, z = z }; var v = Pos(P); P.slide = new Vector2(x - v.x, z - v.y); if (P.slide.magnitude > 6) { Destroy(p.g); return; } peds.Add(P);
        }

        /// <summary>Durağın yanından tek başına geçen biri beklemeye durur: yayalardan çıkarılıp verilir.</summary>
        public Person Take(float x, float z, float r, out Vector2 at, out float face)
        {
            at = default; face = 0; for (int n = 0; n < peds.Count; n++) { var P = peds[n]; if (P.m != null || P.dog != null || P.down > 0 || P.cr != 0 || P.lp >= 0 || P.seg != null || P.amt > .9f || Hypot(P.x - x, P.z - z) > r) continue; at = new Vector2(P.x, P.z); face = P.face; peds.RemoveAt(n); return P.p; }
            return null;
        }

        /// <summary>(x, z, normal x, normal z) — normal: kenara çekilme yönü. JS: pedPos.</summary>
        static Vector4 Pos(Ped p)
        {
            if (p.lp >= 0) { var q = StreetZone.LoopAt(p.lp, p.t, out var nn); return new Vector4(q.x, q.y, nn.x, nn.y); }
            if (p.seg != null)
            {
                float a = p.seg[0], b = p.seg[1], c = p.seg[2], d = p.seg[3], L = Hypot(c - a, d - b), t = Mod(p.t, 2 * L), f = t < L ? t : 2 * L - t, ux = (c - a) / L, uz = (d - b) / L;
                return new Vector4(a + ux * f - uz * p.lat, b + uz * f + ux * p.lat, -uz, ux);
            }
            float tt = Mod(p.t, PL * 4); int k = Mathf.FloorToInt(tt / PL); if (k > 3) k = 3; float ff = tt - k * PL, x0 = p.i * B + PE, z0 = p.j * B + PE, x1 = x0 + PL, z1 = z0 + PL;
            return k == 0 ? new Vector4(x0 + ff, z0, 0, 1) : k == 1 ? new Vector4(x1, z0 + ff, -1, 0) : k == 2 ? new Vector4(x1 - ff, z1, 0, -1) : new Vector4(x0, z1 - ff, 1, 0);
        }

        /// <summary>Geçit boş mu: üstünde ya da hızla yaklaşan araç yok.</summary>
        static bool Clear(Ped P, int hx, int hz, float wait)
        {
            float mx = P.cx + hx * PE, mz = P.cz + hz * PE;
            foreach (var c in Cars.all)
            {
                float a = hx != 0 ? c.x - mx : c.z - mz, r = hx != 0 ? c.z - mz : c.x - mx, half = c.bl ? 6.5f : 3.6f; if (Mathf.Abs(a) > RW + 1 || Mathf.Abs(r) > 26) continue;
                if (Mathf.Abs(r) < half + .8f) return false; float v = c.ai ? c.sp * (hx != 0 ? c.dz : c.dx) : c.v * (hx != 0 ? Mathf.Cos(c.h) : Mathf.Sin(c.h));
                if (v * r < 0 && Mathf.Abs(v) > 1.5f && Mathf.Abs(r) < half + Mathf.Abs(v) * (wait > 5 ? .8f : 1.7f)) return false;
            }
            return true;
        }
        static readonly int[] HX = { 1, 0, -1, 0 }, HZ = { 0, 1, 0, -1 };

        /// <summary>Kişileri yerleştir: çift yan yana, köpek önde; tasmayı elinde tutar.</summary>
        void Put(Ped P)
        {
            float s = Mathf.Sin(P.face), c = Mathf.Cos(P.face), l = P.m != null ? P.ms / 2 : 0;   // sağ = (c, −s)
            P.p.Place(P.x + c * l, P.y, P.z - s * l, P.face); if (P.m != null) P.m.Place(P.x - c * l, P.y, P.z + s * l, P.face);
            if (P.dog != null) P.dog.Place(P.x + s * 1.15f + c * .22f, P.y, P.z + c * 1.15f - s * .22f, P.face);
        }
        void Kill(Ped P) { Destroy(P.p.g); if (P.m != null) Destroy(P.m.g); P.dog?.Kill(); }

        void Update()
        {
            using var _perf = Perf.Peds.Auto();
            float dt = Mathf.Min(.05f, Time.deltaTime), want = MaxPeds * Busy(Clock.Minutes / 60); fr++; Crossers.Clear();
            if (Hypot(pl.x - lx, pl.z - lz) > 60) { for (int n = peds.Count - 1; n >= 0; n--) if (Hypot(peds[n].x - pl.x, peds[n].z - pl.z) > 160) { Kill(peds[n]); peds.RemoveAt(n); } Fill(); } lx = pl.x; lz = pl.z;
            var c = pl.pcar;
            for (int n = peds.Count - 1; n >= 0; n--)
            {
                var P = peds[n]; var tr = P.p.g.transform; float dist = Hypot(P.x - pl.x, P.z - pl.z);
                if (dist > 185 || (peds.Count > want + 4 && dist > 60 && (n + fr) % 97 == 0 && !Seen(P.x, P.z))) { Kill(P); peds.RemoveAt(n); continue; }
                bool far = dist > 26; P.p.Tier(dist); P.m?.Tier(dist);
                if (P.down > 0)
                {
                    // yere düşmüş: JS rotation.x = -1.45·k (Three'de x, yönelmeden sonra dünya x ekseninde)
                    P.down -= dt; float k = Mathf.Min(1, P.down * 2);
                    tr.SetPositionAndRotation(Ct.W(P.x, P.y + .3f * k, P.z), Quaternion.Euler(1.45f * k * Mathf.Rad2Deg, 0, 0) * Ct.Yaw(P.face)); P.m?.Idle(Time.time, n);
                    if (P.cr != 0) Crossers.Add(new Vector2(P.x, P.z)); continue;
                }
                float ox = P.x, oz = P.z; bool stand = false; Vector4 v;
                if (P.cr == 2 || P.lp >= 0) v = ZoneWalk(P, dt, out stand);
                else if (P.cr == 1)
                {
                    int hx = HX[P.ck] * P.cd, hz = HZ[P.ck] * P.cd; const float W0 = .95f;
                    if (P.q < W0) P.q = Mathf.Min(W0, P.q + P.sp * dt);
                    if (P.q >= W0) { if (P.q == W0) { P.cw += dt; if (Clear(P, hx, hz, P.cw)) P.q += .01f; else stand = true; } else { bool car = false; if (P.cw < 9) foreach (var o in Cars.all) { float a = (o.x - P.x) * hx + (o.z - P.z) * hz, b = (o.x - P.x) * hz - (o.z - P.z) * hx; if (a > 0 && a < 2.6f && Mathf.Abs(b) < (o.bl ? 5.8f : 2.4f)) { car = true; break; } } if (car) { P.cw += dt * 3; stand = true; } else P.q += Mathf.Max(1.45f, P.sp) * dt; } }
                    v = new Vector4(P.cx + hx * P.q, P.cz + hz * P.q, P.ck == 0 ? 0 : P.ck == 1 ? -1 : P.ck == 2 ? 0 : 1, P.ck == 0 ? 1 : P.ck == 2 ? -1 : 0);
                    if (P.q > 1.2f && P.q < XL - 1.6f) Crossers.Add(new Vector2(P.x, P.z));
                    if (P.q >= XL) { P.cr = 0; P.i += hx; P.j += hz; P.t = (P.cd > 0 ? P.ck : P.ck + 1) * PL + P.cd * (P.q - XL + .01f); CrossN++; v = Pos(P); }
                }
                else
                {
                    int k0 = Mathf.FloorToInt(Mod(P.t, PL * 4) / PL) & 3; P.t += P.dir * P.sp * dt; int k1 = Mathf.FloorToInt(Mod(P.t, PL * 4) / PL) & 3;
                    if (P.seg == null && k0 != k1 && P.slide.sqrMagnitude < .1f && Random.value < .5f)
                    {   // köşe: karşıya geç
                        float x0 = P.i * B + PE, z0 = P.j * B + PE; int cn = P.dir > 0 ? k1 : k0; float kx = cn == 1 || cn == 2 ? x0 + PL : x0, kz = cn >= 2 ? z0 + PL : z0; int d = P.dir > 0 ? 1 : -1, hx = HX[k0] * d, hz = HZ[k0] * d;
                        var zx = StreetZone.On ? StreetZone.OuterCross(P.i, P.j, k0, d) : null; if (zx != null) { ZoneCross(P, zx, true); v = Pos0(P); }
                        else if (BlkOk(P.i + hx, P.j + hz) && ChunkManager.PedCross(kx, kz, hx, hz)) { P.cr = 1; P.ck = k0; P.cd = d; P.q = 0; P.cw = 0; P.cx = kx; P.cz = kz; v = new Vector4(kx, kz, k0 == 1 ? -1 : k0 == 3 ? 1 : 0, k0 == 0 ? 1 : k0 == 2 ? -1 : 0); }
                        else v = Pos(P);
                    }
                    else v = Pos(P);
                }
                bool close = c != null && Hypot(c.x - P.x, c.z - P.z) < 9 && Mathf.Abs(c.v) > 2;
                P.off += Clamp((close && P.cr == 0 ? P.seg != null ? 1.4f : 1.1f : 0) - P.off, -dt * 3, dt * 5);
                if (P.slide != Vector2.zero) P.slide = Vector2.MoveTowards(P.slide, Vector2.zero, dt * 1.1f);
                float keep = P.seg != null ? 0 : (P.cr == 1 ? P.cd : P.dir) * .2f;   // sağdan yürü: karşılaşanlar birbirinin içinden geçmesin
                P.x = v.x + v.z * (P.off + keep) + P.slide.x; P.z = v.y + v.w * (P.off + keep) + P.slide.y;
                if (P.cr == 0 && P.lp < 0) Avoid(P, v.z, v.w);
                if (c != null && Hypot(c.x - P.x, c.z - P.z) < 1.9f && Mathf.Abs(c.v) > 3) { P.down = 3; c.v *= .75f; continue; }
                if ((fr + n) % 5 == 0 || dt > .04f) P.cy = P.seg != null ? .25f : Mathf.Max(0, GY(P.x, P.z)); P.y = Mathf.MoveTowards(P.y, P.cy, dt * 1.6f);
                float mv = Hypot(P.x - ox, P.z - oz);
                if (mv > 1e-3f && mv < 2) { float t = Mathf.Atan2(P.x - ox, P.z - oz); P.face += Mathf.Atan2(Mathf.Sin(t - P.face), Mathf.Cos(t - P.face)) * Mathf.Min(1, dt * 9); }
                if (P.p.Rend.isVisible && (!far || (fr + n) % (dist > 70 ? 3 : 2) == 0))
                {
                    if (stand) { P.p.Idle(Time.time, n); P.m?.Idle(Time.time, n + 3); } else { P.p.Animate(P.ph, P.amt); P.m?.Animate(P.ph * (P.m.scale < .8f ? 1.35f : 1.04f) + 1.3f, P.amt); if (P.dog != null) RotX(P.p.armR, -.45f); }
                }
                P.ph += dt * P.sp * 4 * (P.amt > .9f ? .72f : 1); P.dog?.Step(stand ? 0 : dt * P.sp * 7); Put(P);
            }
            if ((manage += dt) > .12f) { manage = 0; if (peds.Count < want) Spawn(); }
        }
        static void RotX(Transform t, float a) => Person.RotX(t, a);

        /// <summary>Overground merdivenleri, viyadük ayakları ve kaldırımdaki metro merdivenlerinin çevresinden dolaş.</summary>
        static void Avoid(Ped p, float nx, float nz)
        {
            foreach (var A in Metro.OVA)
            {
                if (Mathf.Abs(A.kx - p.x) > 12 || Mathf.Abs(A.kz - p.z) > 12) continue;
                var D = Metro.STN[A.st].dir; float dx = p.x - A.kx, dz = p.z - A.kz, u = dx * D.x + dz * D.z, w = dx * A.sv.x + dz * A.sv.z;
                float f = CityMath.Clamp((A.oh + 2.4f - Mathf.Abs(u + .1f)) / 1.2f, 0, 1);
                if (f > 0 && w > -2.1f) { float k = (-2.1f - w) * f; p.x += A.sv.x * k; p.z += A.sv.z * k; }
            }
            int cx = Mathf.FloorToInt(p.x / 16), cz = Mathf.FloorToInt(p.z / 16);
            for (int a = cx - 1; a <= cx + 1; a++) for (int b = cz - 1; b <= cz + 1; b++)
                    if (Metro.PIERS.TryGetValue((a, b), out var L))
                        foreach (var q in L)
                        {
                            float dx = p.x - q.x, dz = p.z - q.y, d = CityMath.Hypot(dx, dz), R = q.z + .45f;
                            if (d < R) { float ux = d > 1e-3f ? dx / d : nx, uz = d > 1e-3f ? dz / d : nz; p.x = q.x + ux * R; p.z = q.y + uz * R; }
                        }
            foreach (var A in Metro.SIDEW)
            {
                if (Mathf.Abs(A.kx - p.x) > 6 || Mathf.Abs(A.kz - p.z) > 6) continue;
                var D = Metro.STN[A.st].dir; float dx = p.x - A.kx, dz = p.z - A.kz, u = dx * D.x + dz * D.z, w = dx * A.sv.x + dz * A.sv.z;
                float f = CityMath.Clamp((3.6f - Mathf.Abs(u)) / 1.2f, 0, 1);
                if (f > 0 && w > -2.1f) { float k = (-2.1f - w) * f; p.x += A.sv.x * k; p.z += A.sv.z * k; }
            }
        }
    }

    /// <summary>Dört ayaklı (köpek, tilki): gövde + salınan bacaklar.</summary>
    public class Pet
    {
        public readonly GameObject g; readonly Transform[] leg = new Transform[4]; float ph;
        public Pet(Transform root, string kind)
        {
            string s = kind.Substring(3); g = new GameObject(kind); g.transform.SetParent(root, false); Car.Part(g.transform, "govde", ChunkManager.LifeMesh("dogbody" + s), CityAssets.Prop);
            for (int k = 0; k < 4; k++) { leg[k] = Car.Part(g.transform, "bacak", ChunkManager.LifeMesh("dogleg" + s), CityAssets.Prop, false); leg[k].localPosition = new Vector3(k % 2 == 0 ? -.07f : .07f, .36f, k < 2 ? -.2f : .2f); }
        }
        public void Step(float d) { ph += d; for (int k = 0; k < 4; k++) Person.RotX(leg[k], d == 0 ? 0 : .5f * Mathf.Sin(ph + (k == 0 || k == 3 ? 0 : Mathf.PI))); }
        public void Place(float x, float y, float z, float f) => g.transform.SetPositionAndRotation(Ct.W(x, y, z), Ct.Yaw(f));
        public void Kill() => Object.Destroy(g);
    }
}
