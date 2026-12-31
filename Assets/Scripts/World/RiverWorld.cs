using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Thames'in tekneyle ilgili görünen parçaları (Unity'ye özel): Tower Bridge kule temelleri, yarış iskelesi ve kayıt kulübesi, dört yarış teknesi,
    /// köpük izleri, şamandıra kapıları. Ölçüler ve çarpışmalar Core/Thames.cs'de, yarışın akışı Game/BoatRace.cs'de.
    /// </summary>
    public class RiverWorld : MonoBehaviour
    {
        public static RiverWorld I { get; private set; }
        /// <summary>0–2 rakipler, 3 oyuncu. Yarış yokken iskelede bağlı durur.</summary>
        public readonly Boat[] boats = new Boat[4]; public const int ME = 3;
        static readonly int[] PAINT = { 0xb3261e, 0xe9e7df, 0x1d4f91, 0xffc928 }, TRIM = { 0xf2efe6, 0x1f6f54, 0xf2efe6, 0x20242a };
        static readonly Color stone = Ct.Hex(0xc9c2b4), wood = Ct.Hex(0x7d6650), steel = Ct.Hex(0x3a4046), rail = Ct.Hex(0xd8dbdc);

        /// <summary>Yayanın çarptığı kulübe ve basamaklar (ChunkManager.NearCols ekler).</summary>
        readonly List<Col> foot = new List<Col>();
        public void AddNear(float x, float z, List<Col> res) { var k = Thames.Kiosk; if (Hypot(x - k.x, z - k.y) < 60) res.AddRange(foot); }

        void Awake()
        {
            I = this; CityAssets.Init(); Car.InitMats(); Course.Init();
            Foundations(); Pier(); Buoys();
            for (int k = 0; k < boats.Length; k++) boats[k] = new Boat(transform, PAINT[k], TRIM[k], k == ME);
            Moor();
        }

        // ---------- sabit yapılar ----------
        void Foundations()
        {
            var g = new Geo();
            foreach (var r in Thames.TBZ)
            {
                float y0 = WY - 1, top = Thames.UNDER - .02f, zm = (r.x + r.y) / 2;
                g.Box(512 - Thames.TBX, y0, r.x, 512 + Thames.TBX, top, r.y, stone);
                foreach (int sd in new[] { -1, 1 })
                {
                    float a = 512 + sd * (Thames.DECK + .05f), b = 512 + sd * Thames.TBX;   // kulenin altı, tabliyenin yanı
                    g.Box(Mathf.Min(a, b), top, r.x, Mathf.Max(a, b), .02f, r.y, stone);
                    g.Cyl(512 + sd * (Thames.TBX - 1.5f), y0, zm, 6.2f, top - y0 - .02f, 6.2f, stone, 20);
                }
            }
            g.ToObject("Tower Bridge temelleri", transform, CityAssets.LmGround);   // köprünün taşıyla aynı
        }

        void Pier()
        {
            Vector2 o = Thames.At(Thames.PierS), d = Thames.Dir(Thames.PierS), n = new Vector2(-d.y, d.x); float a = Mathf.Atan2(d.x, d.y);
            Vector2 P(float u, float l) => o + d * u + n * l; var g = new Geo(); var bulb = new Geo();
            void Bx(Geo q, float u, float l, float along, float across, float y0, float y1, Color c) { var p = P(u, l); q.OBox(p.x, p.y, across, along, a, y0, y1, c); }
            Vector3 V(float u, float l, float y) { var p = P(u, l); return new Vector3(p.x, y, p.y); }
            const float W0 = WY + .1f, W1 = WY + .55f;
            // yüzer iskele, kazıklar, babalar
            Bx(g, 0, -38.3f, 16, 7.2f, W0, W1 - .08f, steel); Bx(g, 0, -38.3f, 15.8f, 7, W1 - .08f, W1, wood);
            foreach (float u in new[] { -7.4f, 7.4f }) foreach (float l in new[] { -41.3f, -35.3f }) { var p = P(u, l); g.Tube(p.x, WY - 1, p.y, .22f, 3.1f, steel, 10); g.Tube(p.x, WY + 2.1f, p.y, .26f, .12f, rail, 10); }
            foreach (float u in new[] { -5f, 0, 5f }) { var p = P(u, -35.1f); g.Tube(p.x, W1, p.y, .12f, .35f, steel, 8); }
            foreach (float u in new[] { -6.2f, 6.6f }) { var p = P(u, -36.2f); g.Tube(p.x, W1, p.y, .06f, 2.9f, steel, 8); bulb.Ball(p.x, W1 + 3, p.y, .2f, Ct.Hex(0xfff3cf)); }
            // rıhtım duvarını aşan basamaklar, sahanlık ve suya inen rampa
            for (int k = 0; k < 3; k++) Bx(g, -6, -43.75f + k * .4f, 1.8f, .4f, .2f, .5f + k * .23f, stone);
            Bx(g, -6, -41.55f, 1.8f, 2.8f, .8f, 1, wood);
            const float U0 = -5.1f, U1 = 6.2f, L0 = -41.7f, L1 = -40.3f, Y0 = 1, Y1 = W1 + .03f;
            g.QuadAuto(V(U0, L0, Y0), V(U0, L1, Y0), V(U1, L1, Y1), V(U1, L0, Y1), wood); g.QuadAuto(V(U0, L1, Y0 - .12f), V(U0, L0, Y0 - .12f), V(U1, L0, Y1 - .12f), V(U1, L1, Y1 - .12f), steel);
            foreach (float l in new[] { L0, L1 })
            {
                foreach (int s in new[] { -1, 1 }) foreach (float h in new[] { -.12f, .5f, .95f })
                    {   // yan kiriş ve iki sıra korkuluk; iki yüzü de görünür
                        float t = h < 0 ? .16f : .06f; Vector3 p0 = V(U0, l, Y0 + h), p1 = V(U1, l, Y1 + h), up = Vector3.up * t;
                        if (s > 0) g.QuadAuto(p0, p1, p1 + up, p0 + up, h < 0 ? steel : rail); else g.QuadAuto(p1, p0, p0 + up, p1 + up, h < 0 ? steel : rail);
                    }
                for (int k = 0; k <= 5; k++) { float t = k / 5f; var p = P(Mathf.Lerp(U0, U1, t), l); g.Tube(p.x, Mathf.Lerp(Y0, Y1, t), p.y, .035f, 1, rail, 6); }
            }
            // kayıt kulübesi
            const float KU = 3.4f, KL = -44.9f;
            Bx(g, KU, KL, 2.6f, 1.8f, .2f, 2.5f, Ct.Hex(0x1f3f66)); Bx(g, KU, KL, 3, 2.3f, 2.5f, 2.66f, Ct.Hex(0xe9e7df)); Bx(g, KU, KL - .93f, 1.7f, .08f, 1.2f, 2.1f, Ct.Hex(0x1c2531)); Bx(g, KU, KL - 1.05f, 1.9f, .4f, 1.08f, 1.15f, wood);
            g.ToObject("Yaris iskelesi", transform, CityAssets.Plain); bulb.ToObject("iskele lambalari", transform, CityAssets.Bulb, false);
            var sp = P(KU, KL - 1.18f); Sign.Make(transform, "THAMES BOAT RACE", Ct.Hex(0x1f3f66), Color.white, sp.x, 2.98f, sp.y, Mathf.Atan2(-n.x, -n.y), 3, .6f, 0);
            { var r = new Geo(); var k = Thames.Kiosk; r.Ring(k.x, .32f, k.y, 1.32f, 1.42f, Ct.Hex(0x3ec6ff), 32); var ro = r.ToObjectNear("kayit halkasi", transform, CityAssets.ShopRing, 40, false); if (ro) ro.layer = PlanarReflection.NOREFL; }
            float ca = Mathf.Atan2(-d.y, d.x); var kc = P(KU, KL); foot.Add(Col.OBB(kc.x, kc.y, 1.3f, .9f, ca, 2.6f)); var sc = P(-6, -43.1f); foot.Add(Col.OBB(sc.x, sc.y, .9f, .85f, ca, 1));
        }

        /// <summary>Tekneleri iskeleye bağla.</summary>
        public void Moor()
        {
            var d = Thames.Dir(Thames.PierS); float h = Mathf.Atan2(d.x, d.y);
            for (int k = 0; k < boats.Length; k++)
            {
                float u = k == 0 ? 4 : k == 1 ? 12.2f : k == 2 ? -12.2f : -4, l = k == 1 || k == 2 ? -37.6f : -33.2f;
                var p = Thames.At(Thames.PierS + u, l); boats[k].Put(p.x, p.y, h); boats[k].Crew(false);
            }
        }

        // ---------- şamandıra kapıları ----------
        class Buoy { public Transform t; public MeshRenderer body, lamp; public Vector2 home, off, vel; public float ph; }
        readonly List<Buoy[]> gates = new List<Buoy[]>(); Transform course; GameObject line; Material mIdle, mNext, mPast, lNext, lIdle; int next = -1;
        void Buoys()
        {
            course = new GameObject("Parkur").transform; course.SetParent(transform, false);
            mIdle = Car.MatFor(0xe4541c); mPast = Car.MatFor(0x8b8f92); mNext = CityAssets.Mat(Ct.Hex(0xffd02e)); mNext.SetColor("_Emission", Ct.Hex(0xffb400) * .45f);
            lIdle = CityAssets.Mat(Ct.Hex(0x9a4a2a)); lIdle.SetColor("_Emission", Ct.Hex(0xff5a1e) * .5f); lNext = CityAssets.Mat(Color.white); lNext.SetColor("_Emission", Ct.Hex(0xffe27a) * 2);
            var b = new Geo(); b.Tube(0, -.5f, 0, .62f, .95f, Color.white, 14); b.Tube(0, .45f, 0, .62f, .9f, Color.white, 14, .3f); b.Tube(0, 1.35f, 0, .06f, .4f, Color.white, 6);
            var f = new Geo(); f.Tube(0, -.5f, 0, 1, 1, Color.white, 16);
            for (int k = 0; k < 7; k++) for (int q = 0; q < 4; q++) { float x = q % 2 - .5f, z = q / 2 - .5f; f.Box(x * .7f - .35f, .5f + k * .7f, z * .7f - .35f, x * .7f + .35f, 1.2f + k * .7f, z * .7f + .35f, (k + q % 2 + q / 2) % 2 == 0 ? Color.white : Ct.Hex(0x15171a)); }
            var lamp = new Geo(); lamp.Ball(0, 0, 0, .17f, Color.white); Mesh mb = b.ToMesh(), mf = f.ToMesh(), ml = lamp.ToMesh(); var G = Course.Gates;
            for (int k = 0; k < G.Length; k++)
            {
                bool fin = k == G.Length - 1; var pair = new Buoy[2];
                for (int e = 0; e < 2; e++)
                {
                    var t = new GameObject(fin ? "bitis" : "samandira").transform; t.SetParent(course, false);
                    var B = pair[e] = new Buoy { t = t, home = Thames.At(G[k].s, G[k].lat + (e * 2 - 1) * G[k].hw), ph = k * 1.7f + e };
                    B.body = Car.Part(t, "govde", fin ? mf : mb, fin ? CityAssets.Plain : mIdle).GetComponent<MeshRenderer>();
                    B.lamp = Car.Part(t, "isik", ml, lIdle, false).GetComponent<MeshRenderer>(); B.lamp.transform.localPosition = new Vector3(0, fin ? 5.6f : 1.85f, 0);
                }
                gates.Add(pair);
            }
            line = new GameObject("kapi cizgisi", typeof(MeshFilter), typeof(MeshRenderer)) { layer = PlanarReflection.NOREFL }; line.transform.SetParent(course, false);
            var mr = line.GetComponent<MeshRenderer>(); mr.sharedMaterial = CityAssets.ShopRing; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            course.gameObject.SetActive(false);
        }

        /// <summary>Sıradaki kapıyı yak, geçilenleri söndür. k &lt; 0: parkuru kaldır.</summary>
        public void Next(int k)
        {
            next = k; course.gameObject.SetActive(k >= 0); if (k < 0) return;
            for (int q = 0; q < gates.Count; q++) foreach (var b in gates[q])
                { if (q < gates.Count - 1) b.body.sharedMaterial = q < k ? mPast : q == k ? mNext : mIdle; b.lamp.sharedMaterial = q == k ? lNext : lIdle; b.lamp.enabled = q >= k; }
            var mf = line.GetComponent<MeshFilter>(); if (mf.sharedMesh) Destroy(mf.sharedMesh); mf.sharedMesh = null; if (k >= gates.Count) return;
            var G = Course.Gates[k]; var g = new Geo(); var c = Ct.Hex(k == gates.Count - 1 ? 0xffffff : 0xffd02e);
            Vector3 V(float ds, float l) { var p = Thames.At(G.s + ds, G.lat + l); return new Vector3(p.x, WY + .1f, p.y); }
            float w = G.hw - .9f; g.QuadAuto(V(-.45f, w), V(.45f, w), V(.45f, -w), V(-.45f, -w), c); mf.sharedMesh = g.ToMesh();
        }

        // ---------- her kare ----------
        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0) return; var cam = Camera.main; if (!cam) return;
            var cp = cam.transform.position; var k0 = Thames.Kiosk; bool near = BoatRace.On || Hypot(cp.x - k0.x, -cp.z - k0.y) < 300;
            foreach (var b in boats) { if (b.g.activeSelf != near) b.g.SetActive(near); if (near) b.View(dt); }
            if (next < 0) return;
            float t = Time.time;
            foreach (var pair in gates) foreach (var b in pair)
                {
                    foreach (var q in boats)
                    {   // tekne çarpınca yana savrulur, zinciri geri çeker
                        var e = b.home + b.off - new Vector2(q.sim.x, q.sim.z); if (e.sqrMagnitude > 9) continue;
                        float fw = Clamp(e.x * Mathf.Sin(q.sim.h) + e.y * Mathf.Cos(q.sim.h), -2.2f, 2.2f); e -= new Vector2(Mathf.Sin(q.sim.h), Mathf.Cos(q.sim.h)) * fw;
                        float l = e.magnitude; if (l < 1.75f && l > .01f) { b.off += e / l * (1.75f - l); b.vel = e / l * 3; }
                    }
                    b.vel += (-b.off * 5 - b.vel * 1.6f) * dt; b.off += b.vel * dt;
                    b.t.SetPositionAndRotation(Ct.W(b.home.x + b.off.x, WY + Mathf.Sin(t * 1.5f + b.ph) * .07f, b.home.y + b.off.y), Quaternion.Euler(Mathf.Sin(t * 1.1f + b.ph) * 5 - b.off.y * 14, 0, Mathf.Cos(t * 1.3f + b.ph) * 5 - b.off.x * 14));
                }
        }
        void OnDestroy() { if (I == this) I = null; }

        // =====================================================================
        /// <summary>Sürat teknesi: gövde, kaptan, köpük izi. Boy 6,2 m, en 2,3 m; yerel y = 0 su çizgisi, ileri = şehir +z.</summary>
        public class Boat
        {
            public readonly BoatSim sim = new BoatSim(); public readonly GameObject g; Person crew; readonly bool me; readonly Wake wake;
            float pitch, roll, lastF, t0;
            // kesitler: z, küpeşte yarı en, küpeşte y, karina köşesi yarı en, y, omurga y
            static readonly float[][] SEC = {
                new[] { -3.1f, .98f, .55f, .86f, -.05f, -.28f }, new[] { -2.4f, 1.05f, .55f, .91f, -.05f, -.3f }, new[] { -1.5f, 1.12f, .56f, .95f, -.05f, -.32f }, new[] { .3f, 1.15f, .6f, .92f, -.02f, -.34f },
                new[] { 1, 1.08f, .64f, .82f, .03f, -.33f }, new[] { 1.6f, .96f, .68f, .67f, .09f, -.29f }, new[] { 2.5f, .58f, .77f, .34f, .27f, -.1f }, new[] { 3.1f, .07f, .86f, .04f, .64f, .5f } };
            static Mesh paint, trim, detail, glass, lights;

            public Boat(Transform root, int col, int stripe, bool me)
            {
                this.me = me; g = new GameObject(me ? "Tekne (oyuncu)" : "Tekne"); g.transform.SetParent(root, false); t0 = Random.value * 9; if (!paint) Build();
                Car.Part(g.transform, "boya", paint, Car.MatFor(col)); Car.Part(g.transform, "serit", trim, Car.MatFor(stripe)); Car.Part(g.transform, "ayrinti", detail, CityAssets.Plain);
                Car.Part(g.transform, "cam", glass, Car.glass); Car.Part(g.transform, "seyir isigi", lights, CityAssets.Bulb, false); wake = new Wake(root);
            }

            static void Face(Geo q, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 o, Color col)
            { var n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-9f) n = Vector3.Cross(c - a, d - a); if (Vector3.Dot(n, o) < 0) q.QuadAuto(d, c, b, a, col); else q.QuadAuto(a, b, c, d, col); }

            static void Build()
            {
                Geo p = new Geo(), t = new Geo(), q = new Geo(), gl = new Geo(), li = new Geo(); Color w = Color.white, floor = Ct.Hex(0x8c8a84), dark = Ct.Hex(0x1f2226), seat = Ct.Hex(0xd9d2c2); const float IN = .17f, FL = .1f;
                Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
                for (int k = 0; k + 1 < SEC.Length; k++)
                {
                    float[] A = SEC[k], B = SEC[k + 1]; bool well = k >= 1 && k <= 3;   // z −2,4…1: kokpit
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector3 ga = V(s * A[1], A[2], A[0]), gb = V(s * B[1], B[2], B[0]), ca = V(s * A[3], A[4], A[0]), cb = V(s * B[3], B[4], B[0]), ma = Vector3.Lerp(ga, ca, .38f), mb = Vector3.Lerp(gb, cb, .38f), o = V(s, 0, 0);
                        Face(t, ga, gb, mb, ma, o, w); Face(p, ma, mb, cb, ca, o, w); Face(p, ca, cb, V(0, B[5], B[0]), V(0, A[5], A[0]), V(s * .4f, -1, 0), w);
                        if (well)
                        {
                            Vector3 ia = V(s * (A[1] - IN), A[2], A[0]), ib = V(s * (B[1] - IN), B[2], B[0]);
                            Face(p, ga, gb, ib, ia, Vector3.up, w); Face(q, ia, ib, V(ib.x, FL, B[0]), V(ia.x, FL, A[0]), -o, seat);
                        }
                    }
                    if (well) Face(q, V(-A[1], FL, A[0]), V(A[1], FL, A[0]), V(B[1], FL, B[0]), V(-B[1], FL, B[0]), Vector3.up, floor);
                    else Face(p, V(-A[1], A[2], A[0]), V(A[1], A[2], A[0]), V(B[1], B[2], B[0]), V(-B[1], B[2], B[0]), Vector3.up, w);
                }
                { var A = SEC[0]; Face(p, V(-A[1], A[2], A[0]), V(A[1], A[2], A[0]), V(A[3], A[4], A[0]), V(-A[3], A[4], A[0]), Vector3.back, w); Face(p, V(-A[3], A[4], A[0]), V(A[3], A[4], A[0]), V(0, A[5], A[0]), V(0, A[5], A[0]), Vector3.back, w); }
                { var A = SEC[1]; float x = A[1] - IN; Face(q, V(-x, A[2], A[0]), V(x, A[2], A[0]), V(x, FL, A[0]), V(-x, FL, A[0]), Vector3.forward, seat); }
                { var A = SEC[4]; float x = A[1] - IN; Face(q, V(-x, A[2], A[0]), V(x, A[2], A[0]), V(x, FL, A[0]), V(-x, FL, A[0]), Vector3.back, dark); }
                // koltuk, arka sıra, gösterge ve dümen
                q.Box(-.3f, FL, -.75f, .3f, .24f, -.15f, dark); q.Box(-.27f, .24f, -.88f, .27f, .56f, -.76f, seat); q.Box(-.75f, FL, -2.35f, .75f, .34f, -1.75f, seat);
                q.Box(-.34f, FL, .55f, .34f, .66f, .98f, dark); q.Box(-.2f, .62f, .42f, .2f, .66f, .5f, dark); q.Box(-.2f, .8f, .4f, .2f, .84f, .48f, dark); foreach (int s in new[] { -1, 1 }) q.Box(s * .2f - .02f, .62f, .4f, s * .2f + .02f, .84f, .5f, dark);
                // dıştan takma motor
                q.Box(-.27f, .42f, -3.55f, .27f, 1.02f, -3.02f, dark); q.Box(-.28f, .7f, -3.56f, .28f, .78f, -3.01f, Ct.Hex(0xc9ccce)); q.Box(-.09f, -.5f, -3.42f, .09f, .42f, -3.16f, dark);
                // rüzgâr camı: ortada düz, yanlara kıvrık
                float[][] sc = { new[] { -.98f, .45f }, new[] { -.55f, 1.06f }, new[] { .55f, 1.06f }, new[] { .98f, .45f } };
                for (int k = 0; k < 3; k++)
                {
                    Vector3 a = V(sc[k][0], .6f, sc[k][1]), b = V(sc[k + 1][0], .6f, sc[k + 1][1]), c = V(b.x * .93f, .98f, b.z - .2f), d = V(a.x * .93f, .98f, a.z - .2f), o = V((a.x + b.x) / 2, 0, .8f);
                    Face(gl, a, b, c, d, o, w); Face(gl, a, b, c, d, -o, w); Vector3 h = Vector3.up * .035f; Face(q, d, c, c + h, d + h, o, Ct.Hex(0xc9ccce)); Face(q, d, c, c + h, d + h, -o, Ct.Hex(0xc9ccce));
                }
                // borda fenerleri: iskele kırmızı, sancak yeşil (ileri +z iken sancak −x); pupa beyaz
                li.Box(.42f, .76f, 2.42f, .52f, .84f, 2.56f, Ct.Hex(0xff2a1a)); li.Box(-.52f, .76f, 2.42f, -.42f, .84f, 2.56f, Ct.Hex(0x18e05a)); li.Box(-.85f, .56f, -2.95f, -.75f, .68f, -2.85f, Ct.Hex(0xfff3cf));
                paint = p.ToMesh(); trim = t.ToMesh(); detail = q.ToMesh(); glass = gl.ToMesh(); lights = li.ToMesh();
            }

            public void Put(float x, float z, float h) { sim.Put(x, z, h); pitch = roll = lastF = 0; wake.Clear(); }

            /// <summary>Kaptanı bindir / indir.</summary>
            public void Crew(bool on)
            {
                if (crew != null) { Object.Destroy(crew.g); crew = null; }
                if (!on) return;
                crew = me ? Person.Make(g.transform, Save.shirt, 0x26324a, 0xf1c9a5, 0x2b1d14) : Person.Make(g.transform, "any");
                crew.g.transform.localPosition = new Vector3(0, -.56f, .42f); crew.g.transform.localRotation = Quaternion.identity; crew.Sit();
                foreach (var a in new[] { crew.armL, crew.armR }) Person.RotX(a, -.95f); foreach (var a in new[] { crew.foreL, crew.foreR }) Person.RotX(a, -.35f);
            }

            public void View(float dt)
            {
                float f = sim.Fwd, v = sim.Speed, acc = (f - lastF) / dt, t = Time.time + t0; lastF = f;
                float wp = Clamp(acc * .28f, -3, 3) + 3.2f * Mathf.Clamp01(v / 14) * (1 - .45f * Mathf.Clamp01((v - 14) / 16)) + Mathf.Sin(t * (1.3f + v * .22f)) * (.9f + v * .02f);
                float wr = -sim.yr * Mathf.Min(1, v / 12) * 11 + Mathf.Sin(t * 1.1f) * 1.4f;
                pitch += (wp - pitch) * (1 - Mathf.Exp(-dt * 5)); roll += (wr - roll) * (1 - Mathf.Exp(-dt * 5));
                float y = WY + .04f + .06f * Mathf.Sin(t * 1.5f) + .1f * Mathf.Clamp01(v / 25);
                g.transform.SetPositionAndRotation(Ct.W(sim.x, y, sim.z), Ct.Yaw(sim.h) * Quaternion.Euler(pitch, 0, roll)); wake.Tick(sim, dt);
            }
        }

        /// <summary>Teknenin arkasında açılıp sönen köpük şeridi: ortada pervane suyu, iki yanda dalga kolları.</summary>
        class Wake
        {
            const int N = 56, M = 5; const float STEP = 1.5f, LIFE = 3.2f;
            struct Pt { public float x, z, nx, nz, age, a, r; }
            readonly Pt[] P = new Pt[N]; int n; readonly Mesh m = new Mesh { name = "kopuk" }; readonly GameObject go;
            readonly Vector3[] v = new Vector3[N * M]; readonly Color[] c = new Color[N * M]; readonly int[] tri = new int[(N - 1) * (M - 1) * 6];

            public Wake(Transform root)
            {
                m.MarkDynamic(); int q = 0;
                for (int i = 0; i + 1 < N; i++) for (int j = 0; j + 1 < M; j++) { int a = i * M + j, b = a + M; tri[q++] = a; tri[q++] = b; tri[q++] = a + 1; tri[q++] = a + 1; tri[q++] = b; tri[q++] = b + 1; }
                go = new GameObject("kopuk", typeof(MeshFilter), typeof(MeshRenderer)) { layer = PlanarReflection.NOREFL }; go.transform.SetParent(root, false); go.GetComponent<MeshFilter>().sharedMesh = m;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat ? mat : mat = new Material(Shader.Find("AsfaltSehir/CityFoam")); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; go.SetActive(false);
            }
            static Material mat;
            public void Clear() { n = 0; go.SetActive(false); }

            public void Tick(BoatSim b, float dt)
            {
                for (int k = 0; k < n; k++) P[k].age += dt;
                while (n > 0 && P[n - 1].age > LIFE) n--;
                float sn = Mathf.Sin(b.h), cs = Mathf.Cos(b.h), slip = Mathf.Abs(b.vx * cs - b.vz * sn);
                var h = new Pt { x = b.x - sn * 2.7f, z = b.z - cs * 2.7f, nx = cs, nz = -sn, a = Mathf.Clamp01((b.Speed - 2) / 11) * .85f + Mathf.Clamp01(slip / 6) * .15f, r = Random.value };
                // P[0] kıçla birlikte gider; STEP kadar uzaklaşınca yerinde kalır, önüne yenisi eklenir
                if (n < 2 || Hypot(h.x - P[1].x, h.z - P[1].z) > STEP) { if (n == 0 && h.a < .02f) return; if (n < N) n++; for (int k = n - 1; k > 0; k--) P[k] = P[k - 1]; }
                P[0] = h; bool on = n > 2; if (go.activeSelf != on) go.SetActive(on); if (!on) return;
                float L = .2f + .75f * DayNight.Day; var lo = new Vector3(1e9f, WY, 1e9f); var hi = new Vector3(-1e9f, WY + .1f, -1e9f);
                for (int k = 0; k < N; k++)
                {
                    var p = P[Mathf.Min(k, n - 1)]; float u = p.age / LIFE, w = .75f + p.age * 1.5f, A = k >= n - 1 ? 0 : p.a * (1 - u), mid = A * Mathf.Exp(-p.age * .55f);
                    for (int j = 0; j < M; j++)
                    {
                        float o = j == 0 ? -w - .55f : j == 1 ? -w : j == 2 ? 0 : j == 3 ? w : w + .55f, nz = .55f + .45f * Mathf.Abs(Mathf.Sin((p.r * 7 + j * 2.3f) * 3)), al = j == 0 || j == 4 ? 0 : (j == 2 ? mid : A * .85f) * nz;
                        var q = Ct.W(p.x + p.nx * o, WY + .035f, p.z + p.nz * o); v[k * M + j] = q; c[k * M + j] = new Color(L, L, L * .98f, al); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
                    }
                }
                m.vertices = v; m.colors = c; if (m.GetIndexCount(0) == 0) m.triangles = tri; m.bounds = new Bounds((lo + hi) / 2, hi - lo);
            }
        }
    }
}
