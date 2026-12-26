using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Döşenen yüzey dokuları (Unity'ye özel; açılışta bir kez hesaplanır, dış dosya yok). Eskiden ince ayrıntı gölgelendiricide piksel piksel
    /// gürültüydü: yakında kare kare, uzakta titrek. Dokuda boylar (mip) ve eğik süzme olduğu için ikisi de biter.
    /// _DetTex: R taş yüksekliği (Voronoi agrega), G ince tane, B taş başına rastgele parlaklık, A yumuşak orta ölçek gürültü.
    /// _DetN:   RG agrega normali, BA ince tane normali (0,5 = düz).
    /// </summary>
    public static class Surface
    {
        const int N = 512, C = 96;
        public static void Init()
        {
            var r = new System.Random(11); var cx = new float[C * C]; var cy = new float[C * C]; var cb = new float[C * C]; var cr = new float[C * C];
            for (int k = 0; k < C * C; k++) { cx[k] = (float)r.NextDouble(); cy[k] = (float)r.NextDouble(); cb[k] = (float)r.NextDouble(); cr[k] = .72f + .5f * (float)r.NextDouble(); }
            var h = new float[N * N]; var g = new float[N * N]; var px = new Color32[N * N]; var a = new float[N * N];
            float[] Lat(int c) { var q = new float[c * c]; for (int k = 0; k < q.Length; k++) q[k] = (float)r.NextDouble(); return q; }
            float Val(float[] q, int c, float x, float y) { int i = (int)x, j = (int)y; float f = x - i, e = y - j; f = f * f * (3 - 2 * f); e = e * e * (3 - 2 * e); int i1 = (i + 1) % c, j1 = (j + 1) % c; i %= c; j %= c; return Mathf.Lerp(Mathf.Lerp(q[j * c + i], q[j * c + i1], f), Mathf.Lerp(q[j1 * c + i], q[j1 * c + i1], f), e); }
            var l0 = Lat(128); var l1 = Lat(256); var m0 = Lat(8); var m1 = Lat(16); var m2 = Lat(32);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = x * C / (float)N, v = y * C / (float)N; int i = (int)u, j = (int)v; float best = 9, sec = 9; int id = 0;
                    for (int b = -1; b <= 1; b++) for (int q = -1; q <= 1; q++) { int ii = (i + q + C) % C, jj = (j + b + C) % C, k = jj * C + ii; float dx = i + q + cx[k] - u, dy = j + b + cy[k] - v, d = Mathf.Sqrt(dx * dx + dy * dy) / cr[k]; if (d < best) { sec = best; best = d; id = k; } else if (d < sec) sec = d; }
                    int o = y * N + x; float e = Mathf.Clamp01((sec - best) * 2.4f); h[o] = Mathf.Sqrt(e) * (.55f + .45f * cb[id]); g[o] = Val(l0, 128, x / 4f, y / 4f) * .55f + Val(l1, 256, x / 2f, y / 2f) * .45f;
                    a[o] = Val(m0, 8, x / 64f, y / 64f) * .5f + Val(m1, 16, x / 32f, y / 32f) * .3f + Val(m2, 32, x / 16f, y / 16f) * .2f; px[o] = new Color32((byte)(h[o] * 255), (byte)(g[o] * 255), (byte)(cb[id] * 255), (byte)(a[o] * 255));
                }
            var nx = new Color32[N * N]; byte B(float v) => (byte)Mathf.Clamp(127.5f + v * 127.5f, 0, 255);
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { int l = y * N + (x + N - 1) % N, q = y * N + (x + 1) % N, d = (y + N - 1) % N * N + x, t = (y + 1) % N * N + x; nx[y * N + x] = new Color32(B((h[l] - h[q]) * 1.3f), B((h[d] - h[t]) * 1.3f), B((g[l] - g[q]) * 1.6f), B((g[d] - g[t]) * 1.6f)); }
            Texture2D T(Color32[] p, string n) { var t = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = n, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; t.SetPixels32(p); t.Apply(true, true); return t; }
            Shader.SetGlobalTexture("_DetTex", T(px, "yüzey")); Shader.SetGlobalTexture("_DetN", T(nx, "yüzey normali"));
        }
    }
}
