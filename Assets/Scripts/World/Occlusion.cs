using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: örtme elemesi. Şehir çalışırken kurulduğundan Unity'nin pişirilmiş occlusion verisi kullanılamaz; binalar da yerden yükselen dolu kutulardır.
    /// Bu yüzden kameranın çevresi yatay açı dilimlerine bölünür ve her dilimde "şu uzaklığa kadarki binaların kapattığı en yüksek eğim" tutulur (ufuk haritası).
    /// Bir hacim, kapladığı bütün dilimlerde önündeki ufkun altında kalıyorsa görünmez. Yan yana binalar tek perde gibi birleşir.
    /// Gölgesi görünen yere düşebilecekler ShadowsOnly olur, düşemeyecekler hiç çizilmez. Kullananlar: blok ve simge yapı mesh'leri (burada), Instancing.
    /// Bilerek düz diziler: Burst build'de devreye girmedi (6000.6.7f1) ve Burst'süz NativeArray hesabı oyunda ~5 ms'ye çıkardı.
    /// </summary>
    public static class Occlusion
    {
        /// <summary>Örten kutu, Unity düzleminde: merkez, u ekseni (c, s), yarı boylar, üst.</summary>
        public struct Box { public float cx, cz, c, s, hw, hd, top; }
        /// <summary>Elenen mesh'ler; sınırlar durağandır. st: 0 olağan, 1 yalnız gölge, 2 kapalı.</summary>
        public sealed class Group
        {
            public GameObject root; public Renderer[] r; public Bounds[] b; public ShadowCastingMode[] m; public byte[] st; public Bounds all; public bool whole, any;   // any: durumu değiştirilmiş mesh var
            public Group(GameObject go, List<Renderer> l, bool whole)
            {
                root = go; this.whole = whole; r = l.ToArray(); b = new Bounds[r.Length]; m = new ShadowCastingMode[r.Length]; st = new byte[r.Length];
                for (int k = 0; k < r.Length; k++) { b[k] = r[k].bounds; m[k] = r[k].shadowCastingMode; if (k == 0) all = b[k]; else all.Encapsulate(b[k]); }
            }
            public void Set(int k, byte s)
            {
                if (st[k] == s) return; st[k] = s; var q = r[k]; if (!q) return; bool off = s == 2 || s == 1 && m[k] == ShadowCastingMode.Off;
                q.forceRenderingOff = off; q.shadowCastingMode = s == 1 && !off ? ShadowCastingMode.ShadowsOnly : m[k];
            }
        }

        /// <summary>Varsayılan kapalı: build'de hesabı 0,7–1 ms, kazancı bundan az (oyun işlemciye bağlı; -asfaltDokum ile ölçüldü).</summary>
        public static bool On;
        /// <summary>Test: gizlenen ve gölgeye indirilen mesh sayısı, işlemci süresi.</summary>
        public static int Off, ShadowOnly, Boxes; public static double Ms;

        // Açı yerine tekdüze artan "baklava açısı" (0–4, saat yönünde; karşı yön tam +2): trigonometri gerekmez
        const int N = 2048, S = 23; const float STEP = 4f / N, NONE = -1e9f, REACH = 192, HIGH = 45;   // dilim 0,11–0,22° (ekranda ~3 piksel)
        static float Ang(float x, float z) => x >= 0 ? (z >= 0 ? x / (x + z + 1e-9f) : 1 - z / (x - z)) : z < 0 ? 2 + x / (x + z) : 3 + z / (z - x);
        static float Wrap(float a) => a > 2 ? a - 4 : a < -2 ? a + 4 : a;
        // uzaklık kademeleri: 96 m'ye kadar 6 m, sonra 16 m
        static int Up(float d) => d <= 96 ? (int)Mathf.Ceil(d / 6) : 16 + (int)Mathf.Ceil((d - 96) / 16);
        static int Down(float d) { int s = d < 96 ? (int)(d / 6) : 16 + (int)((d - 96) / 16); return s < S ? s : S - 1; }

        const int SEEN = 0, HID = 1, OUT = 2;   // görünür, binaların arkasında, görüş açısının dışında
        /// <summary>Kameranın ufku. mid: bakış yönü, [wl, wh]: görüş alanının ona göre açısı, first: ilk dilimin mutlak sırası.</summary>
        struct View
        {
            public float ex, ey, ez, mid, wl, wh; public int wn, first; public float[] H, D;   // D: dilim yönleri (x, z)

            /// <summary>Kutuyu ufka işle: dilimin orta ışını kutuya girdiği yerde üst kenara kadar kapalıdır; göz çatıdan yüksekse eğimi arka kenar belirler.</summary>
            public bool Raise(in Box b)
            {
                float x = ex - b.cx, z = ez - b.cz; if (x * x + z * z > (REACH + 30) * (REACH + 30)) return false;
                float ou = x * b.c + z * b.s, ov = x * b.s - z * b.c; if (Mathf.Abs(ou) < b.hw + .3f && Mathf.Abs(ov) < b.hd + .3f) return false;   // kamera içinde
                float ca = Ang(-x, -z), lo = 0, hi = 0;
                for (int k = 0; k < 4; k++)
                {
                    float u = k % 2 == 0 ? b.hw : -b.hw, v = k < 2 ? b.hd : -b.hd, a = Wrap(Ang(u * b.c + v * b.s - x, u * b.s - v * b.c - z) - ca); if (a < lo) lo = a; if (a > hi) hi = a;
                }
                ca = Wrap(ca - mid); float dh = b.top - ey; bool any = false; var H = this.H; var D = this.D;
                for (int q = -4; q <= 4; q += 4)
                {
                    float a0 = ca + lo + q, a1 = ca + hi + q; if (a1 < wl || a0 > wh) continue; int k0 = Mathf.Max(0, (int)((a0 - wl) / STEP)), k1 = Mathf.Min(wn - 1, (int)((a1 - wl) / STEP));
                    for (int k = k0; k <= k1; k++)
                    {
                        int w = (first + k) & (N - 1); float dx = D[2 * w], dz = D[2 * w + 1], du = dx * b.c + dz * b.s, dv = dx * b.s - dz * b.c; if (Mathf.Abs(du) < 1e-6f) du = 1e-6f; if (Mathf.Abs(dv) < 1e-6f) dv = 1e-6f;
                        float u0 = (-b.hw - ou) / du, u1 = (b.hw - ou) / du, v0 = (-b.hd - ov) / dv, v1 = (b.hd - ov) / dv; if (u0 > u1) { float t = u0; u0 = u1; u1 = t; } if (v0 > v1) { float t = v0; v0 = v1; v1 = t; }
                        float tn = u0 > v0 ? u0 : v0, tf = u1 < v1 ? u1 : v1; if (tn > tf || tn <= .01f) continue; float d = dh > 0 ? tn : tf; if (d > REACH) continue; int s = Up(d); if (s >= S) continue; float e = dh / d; if (e > H[s * wn + k]) H[s * wn + k] = e; any = true;
                    }
                }
                return any;
            }
            /// <summary>[lo, hi] açı aralığı (bakış yönüne göre), d0–d1 uzaklık, üstü y: her dilimde ufkun altında mı.</summary>
            int Below(float lo, float hi, float d0, float d1, float y)
            {
                var H = this.H; float e = y > ey ? (y - ey) / d0 : (y - ey) / d1; int s = Down(d0) * wn, res = OUT;
                for (int q = -4; q <= 4; q += 4)
                {
                    float a0 = lo + q, a1 = hi + q; if (a1 < wl || a0 > wh) continue; res = HID; int k0 = Mathf.Max(0, (int)((a0 - wl) / STEP) - 1), k1 = Mathf.Min(wn - 1, (int)((a1 - wl) / STEP) + 1);
                    for (int k = k0; k <= k1; k++) if (H[s + k] < e) return SEEN;
                }
                return res;
            }
            public int Rect(float x0, float x1, float z0, float z1, float y)
            {
                x0 -= ex; x1 -= ex; z0 -= ez; z1 -= ez; float nx = x0 > 0 ? x0 : x1 < 0 ? -x1 : 0, nz = z0 > 0 ? z0 : z1 < 0 ? -z1 : 0, d0 = Mathf.Sqrt(nx * nx + nz * nz); if (d0 < 6) return SEEN;
                float fx = Mathf.Max(-x0, x1), fz = Mathf.Max(-z0, z1), ca = Ang(x0 + x1, z0 + z1), lo = 0, hi = 0;
                for (int k = 0; k < 4; k++) { float a = Wrap(Ang(k % 2 == 0 ? x0 : x1, k < 2 ? z0 : z1) - ca); if (a < lo) lo = a; if (a > hi) hi = a; }
                ca = Wrap(ca - mid); return Below(ca + lo, ca + hi, d0, Mathf.Sqrt(fx * fx + fz * fz), y);
            }
            public int Ball(in Vector3 c, float r)
            {
                float x = c.x - ex, z = c.z - ez, d = Mathf.Sqrt(x * x + z * z); if (d - r < 6) return SEEN;
                float q = r / d, w = Mathf.Sqrt(1 - q * q), a = Ang(x, z), m = Wrap(a - mid), a0 = m + Wrap(Ang(x * w - z * q, z * w + x * q) - a), a1 = m + Wrap(Ang(x * w + z * q, z * w - x * q) - a);   // iki teğet
                return Below(Mathf.Min(a0, a1), Mathf.Max(a0, a1), d - r, d + r, c.y + r);
            }
            public int Vol(in Bounds b) { Vector3 a = b.min, c = b.max; return Rect(a.x, c.x, a.z, c.z, c.y); }
            /// <summary>Hacmin gölgesinin süpürdüğü yer. ls: 1 m yüksekliğin gölge yolu.</summary>
            public int Shade(in Bounds b, in Vector3 ls)
            {
                Vector3 a = b.min, c = b.max; float h = c.y - Mathf.Min(a.y, 0), sx = ls.x * h, sz = ls.z * h; return Rect(Mathf.Min(a.x, a.x + sx), Mathf.Max(c.x, c.x + sx), Mathf.Min(a.z, a.z + sz), Mathf.Max(c.z, c.z + sz), c.y);
            }
        }

        static View V = new View { H = new float[N * S], D = Dirs() }; static bool ready, was; static readonly List<Renderer> tmp = new List<Renderer>();
        static float[] Dirs()
        {
            var D = new float[2 * N]; for (int k = 0; k < N; k++) { float p = (k + .5f) * STEP, t = p % 1; int q = (int)p; float x = q == 0 ? t : q == 1 ? 1 - t : q == 2 ? -t : t - 1, z = q == 0 ? 1 - t : q == 1 ? -t : q == 2 ? t - 1 : t, l = Mathf.Sqrt(x * x + z * z); D[2 * k] = x / l; D[2 * k + 1] = z / l; } return D;
        }

        /// <summary>Ufku bu karenin kamerasına göre kur ve mesh'leri ele. Instancing.LateUpdate çağırır (kamera yerleştikten sonra).</summary>
        public static void Run(Camera cam, Vector3 ls, bool shadows, float sh)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Off = ShadowOnly = Boxes = 0; ready = On && cam.transform.position.y < HIGH;   // yüksekten bakınca binalar birbirini az örter
            if (!ready && !was) return; was = ready;   // kapandığı karede mesh'ler eski haline döner
            if (ready)
            {
                Look(cam); int m = V.wn * S; var H = V.H; System.Array.Fill(H, NONE, 0, m);
                foreach (var ch in ChunkManager.I.Chunks)
                {   // görüş açısı dışındaki ya da menzilden uzak bloğun binaları örtmez
                    float x0 = ch.i * City.B - 4, z0 = -(ch.j + 1) * City.B - 4; if (ch.solid.Count == 0 || V.Rect(x0, x0 + City.B + 8, z0, z0 + City.B + 8, 1e6f) == OUT) continue; foreach (var b in ch.solid) if (V.Raise(b)) Boxes++;
                }
                for (int k = V.wn, j = 0; k < m; k++, j++) if (H[k] < H[j]) H[k] = H[j];
            }
            foreach (var ch in ChunkManager.I.Chunks)
            {
                ch.occ ??= Collect(ch.go, ch.near); Cull(ch.occ, ls, shadows, sh);
                if (!ch.near) ch.occN = null; else { if (ch.occN == null || !ReferenceEquals(ch.occN.root, ch.near)) ch.occN = Collect(ch.near, null); Cull(ch.occN, ls, shadows, sh); }
            }
            if (Landmarks.I) Cull(Landmarks.I.Occ, ls, shadows, sh); Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }
        static int State(in Bounds q, in Vector3 ls, bool shadows, float sh, out bool outside)
        {
            int v = V.Vol(q); outside = v == OUT; if (v != HID) return 0; if (!shadows || q.SqrDistance(new Vector3(V.ex, V.ey, V.ez)) > sh * sh) return 2; return V.Shade(q, ls) != SEEN ? 2 : 1;
        }
        static void Cull(Group g, in Vector3 ls, bool shadows, float sh)
        {
            if (!ready && !g.any) return; int all = 0; bool zero = !ready;
            if (ready && g.whole)
            {   // görüş açısının dışındaki blok: gölge menzilindeyse olduğu gibi çizilir, değilse nasıl olduğu fark etmez
                all = State(g.all, ls, shadows, sh, out bool o); if (o) { if (!g.any || !shadows || g.all.SqrDistance(new Vector3(V.ex, V.ey, V.ez)) > sh * sh) return; zero = true; }
            }
            bool any = false; for (int k = 0; k < g.r.Length; k++) { int s = zero ? 0 : all == 2 ? 2 : State(g.b[k], ls, shadows, sh, out _); if (s == 2) Off++; else if (s == 1) ShadowOnly++; any |= s != 0; g.Set(k, (byte)s); } g.any = any;
        }
        static Group Collect(GameObject go, GameObject skip)
        {
            tmp.Clear(); go.GetComponentsInChildren(true, tmp); if (skip) { var t = skip.transform; tmp.RemoveAll(q => q.transform.IsChildOf(t)); } return new Group(go, tmp, true);
        }
        /// <summary>Görüş alanının yatay açısı; kamera dikine yakın bakıyorsa bütün çevre.</summary>
        static void Look(Camera cam)
        {
            var t = cam.transform; var o = t.position; V.ex = o.x; V.ey = o.y; V.ez = o.z; var f = t.forward;
            int c0 = (int)(Ang(f.x, f.z) / STEP) & (N - 1); V.mid = c0 * STEP; float wl = 0, wh = 0, ty = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), tx = ty * cam.aspect; bool full = f.x * f.x + f.z * f.z < .02f;
            for (int k = 0; k < 4 && !full; k++)
            {
                var d = f + t.right * (k % 2 == 0 ? tx : -tx) + t.up * (k < 2 ? ty : -ty); if (d.x * f.x + d.z * f.z < .1f) full = true; else { float a = Wrap(Ang(d.x, d.z) - V.mid); if (a < wl) wl = a; if (a > wh) wh = a; }
            }
            int i0 = full ? -N / 2 : Mathf.FloorToInt(wl / STEP) - 4; V.wn = full ? N : Mathf.Min(N, Mathf.CeilToInt(wh / STEP) + 4 - i0); V.wl = i0 * STEP; V.wh = V.wl + V.wn * STEP; V.first = c0 + i0 + N;
        }

        /// <summary>Görünmüyor: binaların arkasında ya da görüş açısının dışında.</summary>
        public static bool Hidden(in Bounds b) => ready && V.Vol(b) != SEEN;
        public static bool Hidden(in Vector3 c, float r) => ready && V.Ball(c, r) != SEEN;
        /// <summary>Gölgesinin düşebileceği yer de görünmüyor.</summary>
        public static bool HiddenShadow(in Bounds b, in Vector3 ls) => ready && V.Shade(b, ls) != SEEN;
        public static bool HiddenShadow(in Vector3 c, float r, in Vector3 ls) => ready && V.Shade(new Bounds(c, new Vector3(2 * r, 2 * r, 2 * r)), ls) != SEEN;
    }
}
