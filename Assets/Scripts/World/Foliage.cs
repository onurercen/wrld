using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Yaprak ve çim (Unity'ye özel; dış varlık gerektirmez). Atlas açılışta çizilir: 2×2 göz (0 geniş yapraklı dal, 1 sık çit yaprağı,
    /// 2 çim öbeği, 3 seyrek uç dalı). Kanallar: R parlaklık, G ve B yaprağın eğimi (±), A örtü. Küçük boylarda örtü oranı korunur:
    /// yoksa ağaç uzaklaştıkça seyrelir. CityTree gölgelendiricisi uv1 ile okur.
    /// Çim: oyuncunun çevresindeki blokların en üst yüzeyi yeşilse 16 m'lik karolar halinde öbek dikilir (yolun, bankın, yapının altına değil).
    /// </summary>
    [DefaultExecutionOrder(40)]
    public class Foliage : MonoBehaviour
    {
        // ---------------------------------------------------------------- atlas
        const int N = 512; static Texture2D atlas;
        public static Texture2D Atlas => atlas ? atlas : atlas = Paint();

        static Texture2D Paint()
        {
            int W = N * 2; var px = new Vector4[W * W]; for (int k = 0; k < px.Length; k++) px[k] = new Vector4(.6f, .5f, .5f, 0);
            var r = new System.Random(5); float R() => (float)r.NextDouble();
            // yaprak: (x, y) sap, a yön, L boy, w en oranı; göz içi piksel
            void Leaf(int cx, int cy, float x, float y, float a, float L, float w, float br, bool blade)
            {
                float dx = Mathf.Cos(a), dy = Mathf.Sin(a), hw = L * w, tiltA = R() * 6.28f, tl = .22f + .2f * R(), curve = blade ? (R() - .5f) * .5f : (R() - .5f) * .2f;
                int m = Mathf.CeilToInt(L + hw + 2), x0 = Mathf.Max(3, (int)(x - m)), x1 = Mathf.Min(N - 4, (int)(x + m)), y0 = Mathf.Max(blade ? 0 : 3, (int)(y - m)), y1 = Mathf.Min(N - 4, (int)(y + m));
                for (int j = y0; j <= y1; j++) for (int i = x0; i <= x1; i++)
                    {
                        float qx = i - x, qy = j - y, t = (qx * dx + qy * dy) / L; if (t < 0 || t > 1) continue; float s = -qx * dy + qy * dx - curve * L * t * t;
                        float half = blade ? hw * (1 - t * t) : hw * Mathf.Sin(Mathf.PI * Mathf.Pow(t, .78f)) * (1 + .1f * Mathf.Sin(t * 40)); float d = half - Mathf.Abs(s); if (d < -.7f) continue;
                        float cov = Mathf.Clamp01(d + .7f), vein = blade ? 0 : Mathf.Clamp01(1 - Mathf.Abs(s) / 1.3f) * .18f + (Mathf.Abs(Mathf.Repeat(t * 7 + Mathf.Abs(s) / hw * .8f, 1) - .5f) < .07f ? .07f : 0);
                        float side = Mathf.Sign(s) * .16f, b = br * (blade ? .55f + .6f * t : .88f + .2f * t) + vein; var o = px[(cy * N + j) * W + cx * N + i];
                        var c = new Vector4(b, .5f + Mathf.Cos(tiltA) * tl - dy * side, .5f + Mathf.Sin(tiltA) * tl + dx * side, 1); float k = cov; var q = Vector4.Lerp(o, c, k); q.w = Mathf.Max(o.w, cov); px[(cy * N + j) * W + cx * N + i] = q;
                    }
            }
            void Twig(int cx, int cy, float x, float y, float a, float L, float th) { for (float t = 0; t < L; t += .6f) { float qx = x + Mathf.Cos(a) * t, qy = y + Mathf.Sin(a) * t; int h = Mathf.CeilToInt(th); for (int i = -h; i <= h; i++) for (int j = -h; j <= h; j++) { int ix = (int)qx + i, iy = (int)qy + j; if (ix < 3 || iy < 3 || ix > N - 4 || iy > N - 4 || i * i + j * j > th * th) continue; px[(cy * N + iy) * W + cx * N + ix] = new Vector4(.16f, .5f, .5f, 1); } } }
            // dal: merkezden dışa sürgünler, sürgün boyunca karşılıklı yapraklar; önce arkadakiler (koyu), sonra öndekiler (açık)
            void Spray(int cx, int cy, int shoots, float reach, float leaf, float w, int fill)
            {
                float C = N * .5f; for (int lay = 0; lay < 3; lay++)
                {
                    float br = .42f + .24f * lay; for (int k = 0; k < shoots; k++)
                    {
                        float a = (k + lay * .37f + R() * .5f) * 6.2832f / shoots, L = N * reach * (.72f + .28f * R()); if (lay == 0) Twig(cx, cy, C, C, a, L * .92f, 1.7f);
                        for (float t = .12f; t < 1; t += .062f) foreach (int s in new[] { -1, 1 }) { if (R() < .2f) continue; float x = C + Mathf.Cos(a) * L * t, y = C + Mathf.Sin(a) * L * t; Leaf(cx, cy, x, y, a + s * (.55f + .55f * R()), N * leaf * (.7f + .5f * R()), w, br * (.85f + .3f * R()), false); }
                        Leaf(cx, cy, C + Mathf.Cos(a) * L * .95f, C + Mathf.Sin(a) * L * .95f, a, N * leaf, w, br * 1.1f, false);
                    }
                    for (int k = 0; k < fill; k++) { float a = R() * 6.2832f, q = Mathf.Sqrt(R()) * N * reach * .85f; Leaf(cx, cy, C + Mathf.Cos(a) * q, C + Mathf.Sin(a) * q, R() * 6.2832f, N * leaf * (.7f + .5f * R()), w, br * (.85f + .3f * R()), false); }
                }
            }
            Spray(0, 0, 13, .43f, .046f, .32f, 110); Spray(1, 0, 14, .45f, .036f, .36f, 300); Spray(1, 1, 10, .43f, .046f, .3f, 24);
            for (int k = 0; k < 120; k++) { float x = N * (.06f + .88f * R()), c = 1 - Mathf.Abs(x / N - .5f) * 1.1f; Leaf(0, 1, x, 0, Mathf.PI / 2 + (R() - .5f) * .8f, N * (.35f + .6f * R()) * c, .016f + .01f * R(), .5f + .6f * k / 120f * (.7f + .5f * R()), true); }

            // boylar: renk örtüyle ağırlıklı küçülür, örtü oranı göz göz korunur
            var tex = new Texture2D(W, W, TextureFormat.RGBA32, true, true) { name = "Yaprak", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var want = new float[4]; int sz = W; var cur = px;
            for (int mip = 0; mip < tex.mipmapCount; mip++)
            {
                int h = Mathf.Max(1, sz / 2); var o = new Color32[sz * sz]; var scale = new float[4];
                for (int c = 0; c < 4; c++)
                {
                    if (sz < 8) { scale[c] = scale[c] == 0 ? 1.4f : scale[c]; continue; }
                    var hist = new int[256]; int cx = c % 2 * h, cy = c / 2 * h; for (int j = 0; j < h; j++) for (int i = 0; i < h; i++) hist[(int)(Mathf.Clamp01(cur[(cy + j) * sz + cx + i].w) * 255)]++;
                    if (mip == 0) { int q = 0; for (int k = 128; k < 256; k++) q += hist[k]; want[c] = q / (float)(h * h); scale[c] = 1; }
                    else { float need = want[c] * h * h, q = 0; int k = 255; for (; k > 1; k--) { q += hist[k]; if (q >= need) break; } scale[c] = Mathf.Clamp(128f / k, 1, 4); }
                }
                for (int j = 0; j < sz; j++) for (int i = 0; i < sz; i++) { var v = cur[j * sz + i]; float a = Mathf.Clamp01(v.w * scale[(j >= h && sz > 1 ? 2 : 0) + (i >= h && sz > 1 ? 1 : 0)]); o[j * sz + i] = new Color32((byte)(Mathf.Clamp01(v.x) * 255), (byte)(Mathf.Clamp01(v.y) * 255), (byte)(Mathf.Clamp01(v.z) * 255), (byte)(a * 255)); }
                tex.SetPixels32(o, mip); if (sz == 1) break; var nx = new Vector4[h * h];
                for (int j = 0; j < h; j++) for (int i = 0; i < h; i++) { Vector4 s = Vector4.zero; float w = 0; for (int q = 0; q < 4; q++) { var v = cur[(j * 2 + q / 2) * sz + i * 2 + q % 2]; float k = v.w + .002f; s += new Vector4(v.x * k, v.y * k, v.z * k, v.w); w += k; } nx[j * h + i] = new Vector4(s.x / w, s.y / w, s.z / w, s.w / 4); }
                cur = nx; sz = h;
            }
            tex.Apply(false, true); return tex;
        }

        // ---------------------------------------------------------------- çim
        const int M = 256; const float CS = B / M, TILE = 16, FAR = 46, DENS = 9;   // örtü haritası 25 cm
        class Lawn { public GameObject go; public Mesh[] tile = new Mesh[16]; public bool[] made = new bool[16]; public float[] h; public Color32[] c; public bool any; }
        readonly Dictionary<GameObject, Lawn> lawns = new Dictionary<GameObject, Lawn>(); readonly List<GameObject> dead = new List<GameObject>();
        static readonly List<Vector3> V = new List<Vector3>(), Nn = new List<Vector3>(); static readonly List<Vector2> U0 = new List<Vector2>(), U1 = new List<Vector2>(); static readonly List<Color32> Cc = new List<Color32>(); static readonly List<int> T = new List<int>();
        static readonly List<Vector3> mv = new List<Vector3>(); static readonly List<Color32> mc = new List<Color32>(); static readonly List<int> mt = new List<int>();
        MaterialPropertyBlock mpb; Camera cam;
        /// <summary>Test: dikili öbek sayısı ve son kurulum süresi.</summary>
        public static int Tufts; public static double MaskMs, TileMs;

        void LateUpdate()
        {
            if (Gfx.Q == 0 || !ChunkManager.I) return; if (!cam) cam = Camera.main; if (!cam) return; mpb ??= new MaterialPropertyBlock();
            var p = cam.transform.position; float px = p.x, pz = -p.z; if (p.y > 60 || p.y < -2) return; bool built = false; float far = Gfx.Q == 1 ? 26 : FAR; Shader.SetGlobalFloat("_GrassFar", far);
            foreach (var kv in lawns) if (!kv.Key) dead.Add(kv.Key); foreach (var d in dead) { foreach (var m in lawns[d].tile) if (m) Destroy(m); lawns.Remove(d); } dead.Clear();
            foreach (var ch in ChunkManager.I.Chunks)
            {
                float x0 = ch.i * B, z0 = ch.j * B, dx = Mathf.Max(x0 - px, px - x0 - B, 0), dz = Mathf.Max(z0 - pz, pz - z0 - B, 0); if (dx * dx + dz * dz > far * far) continue;
                if (!lawns.TryGetValue(ch.go, out var L)) { if (built) continue; var sw = System.Diagnostics.Stopwatch.StartNew(); lawns[ch.go] = L = Mask(ch, x0, z0); MaskMs = sw.Elapsed.TotalMilliseconds; built = true; }
                if (!L.any) continue;
                for (int k = 0; k < 16; k++)
                {
                    float tx = x0 + k % 4 * TILE, tz = z0 + k / 4 * TILE, ex = Mathf.Max(tx - px, px - tx - TILE, 0), ez = Mathf.Max(tz - pz, pz - tz - TILE, 0); if (ex * ex + ez * ez > far * far) continue;
                    if (!L.made[k]) { if (built) continue; var sw = System.Diagnostics.Stopwatch.StartNew(); L.tile[k] = Tile(L, x0, z0, k); L.made[k] = built = true; TileMs = sw.Elapsed.TotalMilliseconds; }
                    if (L.tile[k]) Graphics.DrawMesh(L.tile[k], Matrix4x4.identity, CityAssets.Tree, PlanarReflection.NOREFL, null, 0, mpb, false, true);
                }
            }
        }

        /// <summary>Bloğun yukarıdan görünen en üst yüzeyi: yükseklik ve renk. Yalnız yeşil hücrelere çim dikilir.</summary>
        static Lawn Mask(ChunkManager.Chunk ch, float x0, float z0)
        {
            var L = new Lawn { go = ch.go }; float[] h = null; Color32[] col = null;
            foreach (Transform t in ch.go.transform)
            {
                if (t.name != "zemin+cati") continue; var m = t.GetComponent<MeshFilter>().sharedMesh; m.GetColors(mc); bool g = false; foreach (var c in mc) if (Green(c)) { g = true; break; }
                if (!g && !Landmarks.HasLow(ch.i, ch.j)) return L; h = new float[M * M]; col = new Color32[M * M]; for (int k = 0; k < h.Length; k++) h[k] = -9;
            }
            if (h == null) return L;
            foreach (var mf in ch.go.GetComponentsInChildren<MeshFilter>())
            {
                string n = mf.name; if (n != "zemin+cati" && n != "esya" && n != "ufak esya" && n != "duvar") continue; var m = mf.sharedMesh; m.GetVertices(mv); m.GetColors(mc); m.GetTriangles(mt, 0);
                for (int k = 0; k < mt.Count; k += 3) Ras(mv[mt[k]], mv[mt[k + 1]], mv[mt[k + 2]], mc[mt[k]]);
            }
            var low = Landmarks.Low(ch.i, ch.j); if (low != null) foreach (var q in low) Ras(q.a, q.b, q.c, q.col);
            void Ras(Vector3 a, Vector3 b, Vector3 c, Color32 cl)
            {
                var nn = Vector3.Cross(b - a, c - a); if (nn.y < .6f * nn.magnitude) return; float ax = (a.x - x0) / CS, az = (-a.z - z0) / CS, bx = (b.x - x0) / CS, bz = (-b.z - z0) / CS, cx = (c.x - x0) / CS, cz = (-c.z - z0) / CS;
                int i0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(ax, bx, cx) - .5f)), i1 = Mathf.Min(M - 1, Mathf.FloorToInt(Mathf.Max(ax, bx, cx) - .5f)), j0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(az, bz, cz) - .5f)), j1 = Mathf.Min(M - 1, Mathf.FloorToInt(Mathf.Max(az, bz, cz) - .5f)); if (i1 < i0 || j1 < j0) return;
                float D = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz); if (Mathf.Abs(D) < 1e-6f) return;
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { float u = ((bz - cz) * (i + .5f - cx) + (cx - bx) * (j + .5f - cz)) / D, v = ((cz - az) * (i + .5f - cx) + (ax - cx) * (j + .5f - cz)) / D, w = 1 - u - v; if (u < -.001f || v < -.001f || w < -.001f) continue; float y = a.y * u + b.y * v + c.y * w; int k = j * M + i; if (y > h[k]) { h[k] = y; col[k] = cl; } }
            }
            var cols = new List<Col>(ch.cols); if (Landmarks.I) Landmarks.I.AddRange(x0 + B / 2, z0 + B / 2, B * .75f, cols);
            foreach (var o in cols) { if (o.step) continue; float ex = Mathf.Abs(o.c) * o.hw + Mathf.Abs(o.s) * o.hd, ez = Mathf.Abs(o.s) * o.hw + Mathf.Abs(o.c) * o.hd; for (int j = Mathf.Max(0, (int)((o.cz - ez - z0) / CS)); j <= Mathf.Min(M - 1, (o.cz + ez - z0) / CS); j++) for (int i = Mathf.Max(0, (int)((o.cx - ex - x0) / CS)); i <= Mathf.Min(M - 1, (o.cx + ex - x0) / CS); i++) if (o.Contains(x0 + (i + .5f) * CS, z0 + (j + .5f) * CS, 0)) h[j * M + i] = 99; }
            for (int k = 0; k < h.Length; k++) if (h[k] < 0 || h[k] > 6 || !Green(col[k])) h[k] = -9; else L.any = true;
            if (L.any) { L.h = h; L.c = col; } return L;
        }
        static bool Green(Color32 c) => c.g > c.r * 1.15f && c.g > c.b * 1.25f && c.g > 90 && c.g < 190 && c.g < c.r * 2.1f;   // daha doygun yeşil: biçilmiş futbol sahası

        static Mesh Tile(Lawn L, float x0, float z0, int id)
        {
            V.Clear(); Nn.Clear(); U0.Clear(); U1.Clear(); Cc.Clear(); T.Clear(); const int S = M / 4; int i0 = id % 4 * S, j0 = id / 4 * S; int count = (int)(TILE * TILE * DENS); int q = 0;
            for (int k = 0; k < count; k++)
            {
                float hx = Geo.TH(x0 + k * .13f, z0 + id, 901), hz = Geo.TH(x0 + id, z0 + k * .17f, 902), r = Geo.TH(x0 + k, z0 - k, 903 + id); float fx = i0 + hx * S, fz = j0 + hz * S; int i = (int)fx, j = (int)fz; float y = Ht(L, i, j); if (y < 0) continue;
                // öbeğin ayağı yola taşmasın: çevresindeki dört hücre de aynı çim olmalı
                if (Mathf.Abs(Ht(L, i - 1, j) - y) > .12f || Mathf.Abs(Ht(L, i + 1, j) - y) > .12f || Mathf.Abs(Ht(L, i, j - 1) - y) > .12f || Mathf.Abs(Ht(L, i, j + 1) - y) > .12f) continue;
                float X = x0 + fx * CS, Z = z0 + fz * CS, a = r * 6.2832f, w = .22f + .1f * hx, h = .085f + .07f * r * r + (r > .985f ? .1f : 0); var c = L.c[j * M + i]; float ph = Geo.TH(X, Z, 904);
                for (int s = 0; s < 2; s++)
                {
                    float b = a + s * 1.6f, dx = Mathf.Cos(b) * w, dz = Mathf.Sin(b) * w, lx = -Mathf.Sin(b) * h * .35f * (ph - .5f), lz = Mathf.Cos(b) * h * .35f * (ph - .5f); int v0 = V.Count; float m = s == 0 ? 0 : .5f;
                    V.Add(new Vector3(X - dx, y - .012f, -(Z - dz))); V.Add(new Vector3(X + dx, y - .012f, -(Z + dz))); V.Add(new Vector3(X + dx + lx, y + h, -(Z + dz + lz))); V.Add(new Vector3(X - dx + lx, y + h, -(Z - dz + lz)));
                    for (int e = 0; e < 4; e++) { Nn.Add(Vector3.up); Cc.Add(c); U0.Add(new Vector2(-1, e > 1 ? 1 : 0)); }   // uv0.x < 0: çim
                    U1.Add(new Vector2(.005f, .5f)); U1.Add(new Vector2(.495f, .5f)); U1.Add(new Vector2(.495f, .985f)); U1.Add(new Vector2(.005f, .985f)); T.Add(v0); T.Add(v0 + 1); T.Add(v0 + 2); T.Add(v0); T.Add(v0 + 2); T.Add(v0 + 3);
                }
                q++;
            }
            if (V.Count == 0) return null; Tufts += q; var mesh = new Mesh { name = "çim", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(V); mesh.SetNormals(Nn); mesh.SetUVs(0, U0); mesh.SetUVs(1, U1); mesh.SetColors(Cc); mesh.SetTriangles(T, 0); mesh.UploadMeshData(true); return mesh;
        }
        static float Ht(Lawn L, int i, int j) => i < 0 || j < 0 || i >= M || j >= M ? -9 : L.h[j * M + i];
        void OnDestroy() { foreach (var L in lawns.Values) foreach (var m in L.tile) if (m) Destroy(m); }
    }
}
