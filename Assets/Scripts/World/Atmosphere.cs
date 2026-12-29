using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Işık ve atmosfer (Unity'ye özel; kamerada durur, saatini DayNight verir). Dünya doğrusal HDR çizilir (CityLight.cginc), burada:
    ///  · gök: Rayleigh/Mie saçılması. Aynı formül GPU'da tabloya (CityAtmo 0), burada altı yönlü ortam ışığına ve güneş rengine döner;
    ///  · hacimsel bulut kubbesi: 1024², karede bir karo, bitince öncekiyle çapraz geçiş; bulutların yer gölgesi;
    ///  · şehir ölçeğinde dolaylı ışık: blokların çarpışma kutularından 640 m'lik yükseklik haritası → güneş gölgesi, göğün görünen payı,
    ///    karşı duvardan seken güneş; camların ve arabaların yansıttığı binalar da bu haritadan;
    ///  · uzaklıkla yumuşayan gölge (CityShadow), kovuk karartması, parlama, pozlama + AgX film eğrisi (CityPost).
    /// Düşük kalitede yalnız gök, dolaylı ışık ve film eğrisi çalışır.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class Atmosphere : MonoBehaviour
    {
        public static Atmosphere I { get; private set; }
        /// <summary>Şu anki pozlama. Lamba/far şiddetleri buna bölünür: gece kamera ne kadar açılırsa açılsın ekrandaki parlaklıkları sabittir.</summary>
        public static float Exposure = 1;
        public static Color SunTint = Color.white;

        const int GN = 512, CN = 1024, TILES = 32; const float GW = 640;
        Camera cam; Material atmo, post; RenderTexture sky, cloudA, cloudB, cloudT, cloud3, cov, gis, giv, gib; Texture2D gih; NativeArray<float> hgt;
        CommandBuffer aoCb, shCb; Light shLight; bool hooked, customSh; Shader shader;
        Vector3 skySun = Vector3.down * 9, giSun = Vector3.down * 9, cloudSun = Vector3.down * 9; int tile, giKey; float giT, cloudF = 1, wind; Vector2 giC = new Vector2(1e9f, 0);
        readonly Vector4[] cube = new Vector4[6]; readonly List<Col> lm = new List<Col>();

        public static Color Lin(Color c) => new Color(L1(c.r), L1(c.g), L1(c.b), c.a);
        static float L1(float c) => c * (c * (c * .305306011f + .682171111f) + .012522878f);

        void Awake()
        {
            I = this; cam = GetComponent<Camera>(); cam.allowHDR = true;
            atmo = new Material(Shader.Find("Hidden/AsfaltSehir/CityAtmo")); post = new Material(Shader.Find("Hidden/AsfaltSehir/CityPost")); shader = Shader.Find("Hidden/AsfaltSehir/CityShadow");
            RenderTexture R(int w, int h, RenderTextureFormat f, bool mip, TextureWrapMode wr) { var t = new RenderTexture(w, h, 0, f, RenderTextureReadWrite.Linear) { useMipMap = mip, autoGenerateMips = false, wrapMode = wr, filterMode = mip ? FilterMode.Trilinear : FilterMode.Bilinear }; t.Create(); return t; }
            sky = R(256, 128, RenderTextureFormat.ARGBHalf, true, TextureWrapMode.Clamp); sky.wrapModeU = TextureWrapMode.Repeat;
            cloudA = R(CN, CN, RenderTextureFormat.ARGBHalf, true, TextureWrapMode.Clamp); cloudB = R(CN, CN, RenderTextureFormat.ARGBHalf, true, TextureWrapMode.Clamp); cloudT = R(CN, CN, RenderTextureFormat.ARGBHalf, true, TextureWrapMode.Clamp);
            cov = R(1024, 1024, RenderTextureFormat.ARGB32, true, TextureWrapMode.Repeat); Graphics.Blit(null, cov, atmo, 2); cov.GenerateMips(); Shader.SetGlobalTexture("_CloudCov", cov);
            cloud3 = new RenderTexture(96, 96, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { dimension = TextureDimension.Tex3D, volumeDepth = 96, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; cloud3.Create();
            for (int k = 0; k < 96; k++) { atmo.SetFloat("_Slice", (k + .5f) / 96); Graphics.Blit(null, cloud3, atmo, 6, k); } atmo.SetTexture("_Cloud3", cloud3);
            gih = new Texture2D(GN, GN, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; hgt = new NativeArray<float>(GN * GN, Allocator.Persistent);
            gih.SetPixelData(hgt, 0); gih.Apply(false);
            gis = R(GN, GN, RenderTextureFormat.RGHalf, false, TextureWrapMode.Clamp); giv = R(GN / 2, GN / 2, RenderTextureFormat.ARGBHalf, false, TextureWrapMode.Clamp); gib = R(GN / 2, GN / 2, RenderTextureFormat.ARGBHalf, false, TextureWrapMode.Clamp);
            Shader.SetGlobalTexture("_SkyLut", sky); Shader.SetGlobalTexture("_GIH", gih); Shader.SetGlobalTexture("_GIS", gis); Shader.SetGlobalTexture("_GIV", giv); Shader.SetGlobalTexture("_GIB", gib); Shader.SetGlobalTexture("_CityAO", Texture2D.whiteTexture);
            Shader.SetGlobalVector("_GIo", new Vector4(1e6f, 1e6f, 1 / GW, GW / GN)); Table();
        }
        void OnDestroy()
        {
            Unhook(); if (customSh) GraphicsSettings.SetShaderMode(BuiltinShaderType.ScreenSpaceShadows, BuiltinShaderMode.UseBuiltin);   // editörde proje ayarı değişik kalmasın
            if (hgt.IsCreated) hgt.Dispose(); foreach (var t in new[] { sky, cloudA, cloudB, cloudT, cloud3, cov, gis, giv, gib }) if (t) t.Release();
            if (I == this) I = null;
        }

        // =============== gök formülü (CityAtmo.shader ile aynı) ===============
        static readonly Vector3 BR = new Vector3(5.8f, 13.5f, 33.1f) * 1e-3f, BO = new Vector3(.65f, 1.88f, .085f) * 1e-3f; const float BM = 9e-3f, RG = 6360, RT = 6440; const int TH = 32, TM = 96;
        static Vector3[] tab;
        static Vector3 Mul(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        static Vector3 Ex(Vector3 a) => new Vector3(Mathf.Exp(-a.x), Mathf.Exp(-a.y), Mathf.Exp(-a.z));
        static Vector3 Ext(float h) { float m = BM * 1.1f * Mathf.Exp(-h / 1.2f); return BR * Mathf.Exp(-h / 8) + new Vector3(m, m, m) + BO * Mathf.Max(0, 1 - Mathf.Abs(h - 25) / 15); }
        static float Top(float r, float mu) => -r * mu + Mathf.Sqrt(Mathf.Max(r * r * (mu * mu - 1) + RT * RT, 0));
        static Vector3 TransRaw(float h, float mu)
        {
            float r = RG + h; if (mu < -.02f - Mathf.Sqrt(Mathf.Max(h, 0)) * .02f) return Vector3.zero;
            float L = Top(r, mu); var od = Vector3.zero;
            for (int i = 0; i < 8; i++) { float a = i / 8f, b = (i + 1) / 8f, t0 = a * a * L, t1 = b * b * L, t = (t0 + t1) * .5f; od += Ext(Mathf.Max(Mathf.Sqrt(r * r + t * t + 2 * r * t * mu) - RG, 0)) * (t1 - t0); }
            return Ex(od);
        }
        static void Table() { if (tab != null) return; tab = new Vector3[TH * TM]; for (int a = 0; a < TH; a++) for (int b = 0; b < TM; b++) { float v = b / (TM - 1f); tab[a * TM + b] = TransRaw(80f * a * a / ((TH - 1) * (TH - 1)), -.22f + 1.22f * v * v); } }
        static Vector3 Trans(float h, float mu)
        {
            float y = Mathf.Sqrt(Mathf.Clamp01(h / 80)) * (TH - 1), x = Mathf.Sqrt(Mathf.Clamp01((mu + .22f) / 1.22f)) * (TM - 1); int a = Mathf.Min((int)y, TH - 2), b = Mathf.Min((int)x, TM - 2); y -= a; x -= b;
            return Vector3.Lerp(Vector3.Lerp(tab[a * TM + b], tab[a * TM + b + 1], x), Vector3.Lerp(tab[(a + 1) * TM + b], tab[(a + 1) * TM + b + 1], x), y);
        }
        static Vector3 SkyRad(Vector3 d, Vector3 S)
        {
            float c = Vector3.Dot(d, S), pr = .0596831f * (1 + c * c), g = .76f, pm = .0795775f * (1 - g * g) / Mathf.Pow(1 + g * g - 2 * g * c, 1.5f), mu = Mathf.Max(d.y, .012f), r = RG + .2f, L = Top(r, mu); Vector3 T = Vector3.one, sum = Vector3.zero;
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f, b = (i + 1) / 16f, t0 = a * a * L, t1 = b * b * L, t = (t0 + t1) * .5f, dt = t1 - t0, rr = Mathf.Sqrt(r * r + t * t + 2 * r * t * mu), h = rr - RG, mus = (r * S.y + t * c) / rr;
                Vector3 e = Ext(h), st = Ex(e * dt), sr = BR * Mathf.Exp(-h / 8); float sm = BM * Mathf.Exp(-h / 1.2f); var smv = new Vector3(sm, sm, sm);
                var Li = Mul(Trans(h, mus), sr * pr + smv * pm) + Mul(Trans(h, Mathf.Max(mus, 0) + .12f), sr + smv) * (Mathf.SmoothStep(0, 1, (mus + .18f) / .3f) * .036f);
                sum += new Vector3(T.x * Li.x * (1 - st.x) / Mathf.Max(e.x, 1e-6f), T.y * Li.y * (1 - st.y) / Mathf.Max(e.y, 1e-6f), T.z * Li.z * (1 - st.z) / Mathf.Max(e.z, 1e-6f)); T = Mul(T, st);
            }
            return new Vector3(sum.x * 1.04f, sum.y * .955f, sum.z) * Mathf.PI;
        }

        // =============== her kare ===============
        static readonly Vector3 NIGHT = new Vector3(.0019f, .0027f, .0052f); const float GLOW = .0052f; const float SUN = 1.12f, COVER = .55f;
        static float Lum(Vector3 v) => v.x * .2126f + v.y * .7152f + v.z * .0722f;

        /// <summary>Sokak: S güneşin yönü (Unity), light sahnenin yönlü ışığı. Işığın rengini/şiddetini, ortamı ve pozlamayı kurar.</summary>
        public void Street(Vector3 S, Light light, float night)
        {
            Hook(light); Shader.SetGlobalFloat("_CityOut", 1); bloomNight = night;
            bool day = S.y > -.012f; var L = day ? S : -S; var T = Trans(.05f, Mathf.Max(S.y, 0)) * SUN;
            var sc = day ? T * 1.22f * Mathf.SmoothStep(0, 1, (S.y + .012f) / .05f) : new Vector3(.42f, .56f, 1) * (.0085f * Mathf.SmoothStep(0, 1, (-S.y - .012f) / .15f));
            SunTint = new Color(T.x, T.y, T.z);
            light.color = Color.white; float mx = Mathf.Max(sc.x, Mathf.Max(sc.y, sc.z), 1e-5f); light.color = new Color(sc.x / mx, sc.y / mx, sc.z / mx); light.intensity = mx;
            Shader.SetGlobalVector("_CitySunDir", L); Shader.SetGlobalVector("_CitySunCol", sc);
            bool jump = Vector3.Angle(S, cloudSun) > 4;
            if (Vector3.Angle(S, skySun) > .12f)
            {
                skySun = S; atmo.SetVector("_AtSun", new Vector4(S.x, S.y, S.z, SUN)); float n = night; atmo.SetVector("_AtNight", new Vector4(NIGHT.x * n, NIGHT.y * n, NIGHT.z * n, GLOW * n));
                Graphics.Blit(null, sky, atmo, 0); sky.GenerateMips();
                for (int k = 0; k < 6; k++) cube[k] = Vector4.zero; const int M = 48;
                for (int k = 0; k < M; k++)
                {   // üst yarım küre, eşit alanlı noktalar; bulutlar göğün bir kısmını beyazlatır
                    float y = (k + .5f) / M, a = k * 2.3999632f, q = Mathf.Sqrt(1 - y * y); var d = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); var v = SkyRad(d, S) * SUN + NIGHT * n + new Vector3(1, .62f, .34f) * (GLOW * n * Mathf.Exp(-y * 5.5f)); v += Vector3.one * (Lum(sc) * Mathf.Max(L.y, 0) * .12f);
                    float w = 2f / M; for (int j = 0; j < 3; j++) { float p = d[j]; if (p > 0) cube[j * 2] += (Vector4)(v * (p * w)); else cube[j * 2 + 1] += (Vector4)(v * (-p * w)); }
                }
                for (int k = 0; k < 6; k++) { float g = Lum(cube[k]); cube[k] = Vector4.Lerp(cube[k], new Vector4(g, g, g, 0), .3f); }   // çevredeki yüzeyler arası sekme göğün mavisini kırar
                Shader.SetGlobalVectorArray("_AmbCube", cube);
            }
            float avg = Lum(sc) * Mathf.Max(L.y, 0) * .55f + Lum(cube[2]) * .8f; float ex = Mathf.Clamp(Mathf.Lerp(1.78f, 1.42f, night) / Mathf.Pow(avg + 1e-5f, .6f), 1.1f, 9);
            Exposure = jump || Time.unscaledDeltaTime <= 0 ? ex : Mathf.Lerp(Exposure, ex, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f));
            Globals(Mathf.Lerp(.72f, .85f, night) / Exposure);
            float low = 1 - Mathf.Clamp01(Mathf.Abs(S.y) * 4); wind += Time.deltaTime * 7;
            Shader.SetGlobalVector("_CloudP", new Vector4(wind + 2600, wind * .35f + 900, COVER, day ? .62f * Mathf.Clamp01(S.y * 6) : 0));
            Shader.SetGlobalFloat("_ShFar", light.shadows == LightShadows.None ? 1e5f : QualitySettings.shadowDistance);
            GI(L, jump); Clouds(S, jump);
            Shader.SetGlobalVector("_HazeP", new Vector4(1 / Mathf.Lerp(820, 420, Mathf.Max(low, night * .6f)), B * CR * .98f, 0, cloudF));
            post.SetVector("_Grade", new Vector4(1.24f, 1.12f, Mathf.Lerp(.008f, .022f, low * (1 - night)), Mathf.Lerp(.35f, 1, night)));
            grading.Push(post, S.y, Gfx.WetK, false, jump); volOn = true; volSun = sc; volSunY = S.y;
        }

        /// <summary>Yer altı / iç mekân: ortam Metro.ApplyEnv'in yazdığı üç renkten; pozlama sabit.</summary>
        public void Indoor()
        {
            Shader.SetGlobalFloat("_CityOut", 0); bloomNight = 0; Exposure = 1.3f; Vector4 u = Lin(RenderSettings.ambientSkyColor), e = Lin(RenderSettings.ambientEquatorColor), g = Lin(RenderSettings.ambientGroundColor);
            cube[0] = cube[1] = cube[4] = cube[5] = e; cube[2] = u; cube[3] = g; Shader.SetGlobalVectorArray("_AmbCube", cube); skySun = Vector3.down * 9;
            Shader.SetGlobalVector("_CitySunCol", Vector4.zero); cam.backgroundColor = Lin(RenderSettings.fogColor); Globals(.85f); post.SetVector("_Grade", new Vector4(1.1f, 1.16f, .006f, 0)); grading.Push(post, 0, 0, true, false); volOn = false;
        }
        void Globals(float unl) { Shader.SetGlobalFloat("_CityExp", Exposure); Shader.SetGlobalFloat("_CityUnl", unl); }

        // =============== şehir ölçeğinde dolaylı ışık ===============
        void GI(Vector3 L, bool now)
        {
            if (!ChunkManager.I) return; var cp = cam.transform.position; int ci = Mathf.FloorToInt(cp.x / B), cj = Mathf.FloorToInt(-cp.z / B), key = ci * 73856093 ^ cj * 19349663;
            foreach (var ch in ChunkManager.I.Chunks) key += (ch.i * 911 + ch.j) * 31 + 7;
            bool hc = key != giKey && ((giT -= Time.unscaledDeltaTime) <= 0 || now); if (hc) { giT = .4f; giKey = key; Heights(new Vector2((ci + .5f) * B, (cj + .5f) * B)); }
            if (!hc && Vector3.Angle(L, giSun) < .5f) return; giSun = L;
            Graphics.Blit(null, gis, atmo, 3); Graphics.Blit(null, giv, atmo, 4); Graphics.Blit(null, gib, atmo, 5);
        }
        void Heights(Vector2 c)
        {
            float x0 = c.x - GW / 2, z0 = -c.y - GW / 2; for (int k = 0; k < hgt.Length; k++) hgt[k] = 0;
            foreach (var ch in ChunkManager.I.Chunks) foreach (var o in ch.cols) Raster(o, x0, z0);
            lm.Clear(); if (Landmarks.I) Landmarks.I.AddRange(c.x, c.y, GW / 2 + 40, lm); foreach (var o in lm) Raster(o, x0, z0);
            gih.SetPixelData(hgt, 0); gih.Apply(false); Shader.SetGlobalVector("_GIo", new Vector4(x0, z0, 1 / GW, GW / GN));
        }
        /// <summary>a ile b (Unity konumu) arasındaki doğru bir binanın içinden geçiyor mu (şehir yükseklik haritası).</summary>
        public static bool Blocked(Vector3 a, Vector3 b)
        {
            if (!I) return false; var o = Shader.GetGlobalVector("_GIo"); var d = b - a; int n = Mathf.CeilToInt(new Vector2(d.x, d.z).magnitude / 2.5f); const float px = GN / GW;
            for (int k = 1; k < n; k++)
            {
                var p = a + d * (k / (float)n); int x = (int)((p.x - o.x) * px), z = (int)((p.z - o.y) * px); if (x < 0 || z < 0 || x >= GN || z >= GN) continue;
                if (I.hgt[z * GN + x] > p.y + .3f && p.y > 0) return true;
            }
            return false;
        }
        void Raster(Col o, float x0, float z0)
        {
            if (o.car || o.step || o.h < 2.6f || Mathf.Min(o.hw, o.hd) < .7f || o.h > 320) return; const float px = GN / GW;
            float ex = Mathf.Abs(o.c) * o.hw + Mathf.Abs(o.s) * o.hd, ez = Mathf.Abs(o.s) * o.hw + Mathf.Abs(o.c) * o.hd, uz = -o.cz;
            int a0 = Mathf.Max(0, Mathf.CeilToInt((o.cx - ex - x0) * px - .5f)), a1 = Mathf.Min(GN - 1, Mathf.FloorToInt((o.cx + ex - x0) * px - .5f)), b0 = Mathf.Max(0, Mathf.CeilToInt((uz - ez - z0) * px - .5f)), b1 = Mathf.Min(GN - 1, Mathf.FloorToInt((uz + ez - z0) * px - .5f));
            for (int b = b0; b <= b1; b++) for (int a = a0; a <= a1; a++)
                {
                    float dx = x0 + (a + .5f) / px - o.cx, dz = -(z0 + (b + .5f) / px) - o.cz; if (Mathf.Abs(dx * o.c - dz * o.s) > o.hw || Mathf.Abs(dx * o.s + dz * o.c) > o.hd) continue; if (o.round && dx * dx + dz * dz > o.hw * o.hw) continue;
                    int k = b * GN + a; if (hgt[k] < o.h) hgt[k] = o.h;
                }
        }

        // =============== bulutlar ===============
        void Clouds(Vector3 S, bool now)
        {
            if (now) { cloudSun = S; tile = 0; for (int k = 0; k < TILES; k++) Tile(cloudT, k); cloudT.GenerateMips(); Graphics.CopyTexture(cloudT, cloudA); Graphics.CopyTexture(cloudT, cloudB); cloudF = 1; }
            else
            {
                cloudF = Mathf.Min(1, cloudF + 1f / TILES);
                if (tile < TILES) Tile(cloudT, tile++);
                else if (cloudF >= 1) { cloudT.GenerateMips(); (cloudA, cloudB, cloudT) = (cloudB, cloudT, cloudA); cloudF = 0; tile = 0; cloudSun = S; }
            }
            Shader.SetGlobalTexture("_CloudA", cloudA); Shader.SetGlobalTexture("_CloudB", cloudB);
        }
        void Tile(RenderTexture t, int k)
        {
            const int W = 8, H = TILES / W; int x = k % W, y = k / W; var old = RenderTexture.active; atmo.SetVector("_Tile", new Vector4(x / (float)W, y / (float)H, 1f / W, 1f / H));
            Graphics.SetRenderTarget(t); GL.PushMatrix(); GL.LoadOrtho(); GL.Viewport(new Rect(x * CN / W, y * CN / H, CN / W, CN / H)); atmo.SetPass(1);
            GL.Begin(GL.QUADS); GL.TexCoord2(0, 0); GL.Vertex3(0, 0, 0); GL.TexCoord2(0, 1); GL.Vertex3(0, 1, 0); GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0); GL.TexCoord2(1, 0); GL.Vertex3(1, 0, 0); GL.End(); GL.PopMatrix(); RenderTexture.active = old;
        }

        // =============== kamera geçişleri ===============
        int hookQ = -1; Vector2Int hookS;
        void Hook(Light light)
        {
            int q = Gfx.Q; var sz = new Vector2Int(cam.pixelWidth, cam.pixelHeight); if (hooked && q == hookQ && sz == hookS && light == shLight) return; Unhook(); hooked = true; hookQ = q; hookS = sz; shLight = light;
            cam.depthTextureMode |= DepthTextureMode.Depth; Shader.SetGlobalFloat("_CityAOn", q > 0 ? 1 : 0); Shader.SetGlobalInt("_ShTaps", q == 0 ? 0 : q == 1 ? 10 : q == 2 ? 16 : 24);   // 0: tek örnekli ucuz yol
            if (!customSh) { GraphicsSettings.SetCustomShader(BuiltinShaderType.ScreenSpaceShadows, shader); GraphicsSettings.SetShaderMode(BuiltinShaderType.ScreenSpaceShadows, BuiltinShaderMode.UseCustom); customSh = true; }
            if (q == 0) return;
            int w = sz.x / 2, h = sz.y / 2, a = Shader.PropertyToID("_AoA"), b = Shader.PropertyToID("_CityAO"), dir = Shader.PropertyToID("_Dir");
            aoCb = new CommandBuffer { name = "Kovuk karartması" };
            aoCb.GetTemporaryRT(a, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.R8); aoCb.GetTemporaryRT(b, sz.x, sz.y, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
            aoCb.Blit(BuiltinRenderTextureType.None, a, post, 0); aoCb.SetGlobalVector(dir, new Vector2(1f / w, 0)); int c = Shader.PropertyToID("_AoC"); aoCb.GetTemporaryRT(c, sz.x, sz.y, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
            aoCb.Blit(a, c, post, 1); aoCb.SetGlobalVector(dir, new Vector2(0, 1f / h)); aoCb.Blit(c, b, post, 1); aoCb.ReleaseTemporaryRT(a); aoCb.ReleaseTemporaryRT(c); aoCb.SetGlobalTexture(b, b);
            aoCb.SetRenderTarget(BuiltinRenderTextureType.CameraTarget); cam.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, aoCb);
            // yarı gölgeli toplama geçişi + serpintiyi düzleyen kenar korumalı bulanıklık
            // kopya CopyTexture ile: Blit etkin hedefi değiştirir, ikinci adım maskeye geri yazamazdı
            int s = Shader.PropertyToID("_ShTmp"); shCb = new CommandBuffer { name = "Gölge yumuşatma" }; shCb.GetTemporaryRT(s, -1, -1, 0, FilterMode.Point, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            shCb.CopyTexture(BuiltinRenderTextureType.CurrentActive, s); shCb.Blit(s, BuiltinRenderTextureType.CurrentActive, post, 2); shCb.ReleaseTemporaryRT(s); light.AddCommandBuffer(LightEvent.AfterScreenspaceMask, shCb);
        }
        void Unhook()
        {
            if (aoCb != null) { if (cam) cam.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, aoCb); aoCb.Release(); aoCb = null; }
            if (shCb != null) { if (shLight) shLight.RemoveCommandBuffer(LightEvent.AfterScreenspaceMask, shCb); shCb.Release(); shCb = null; }
            hooked = false;
        }

        public Bloom bloom = new Bloom(); public Grading grading = new Grading(); public Volumetric vol = new Volumetric(); float bloomNight, volSunY; bool volOn; Vector4 volSun; PlayerController pl;
        readonly RenderTexture[] mip = new RenderTexture[6];
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!pl) pl = FindAnyObjectByType<PlayerController>();
            vol.Render(volOn ? cam : null, pl, post, volSun, bloomNight, volSunY); Glow(src, dst); vol.Done();
        }
        void Glow(RenderTexture src, RenderTexture dst)
        {
            if (Bloom.On) { bloom.Render(src, dst, post, bloomNight, Gfx.Q); return; }
            int w = src.width, h = src.height, n = Gfx.Q == 0 ? 3 : 6; var s = src;   // eski yol
            for (int k = 0; k < n; k++) { w = Mathf.Max(2, w / 2); h = Mathf.Max(2, h / 2); mip[k] = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf); mip[k].filterMode = FilterMode.Bilinear; mip[k].wrapMode = TextureWrapMode.Clamp; Graphics.Blit(s, mip[k], post, 3); s = mip[k]; }
            for (int k = n - 1; k > 0; k--) Graphics.Blit(mip[k], mip[k - 1], post, 4);
            post.SetTexture("_Bloom", mip[0]); post.SetFloat("_BloomK", .035f / n * 2); post.SetFloat("_BloomA", 1 - .035f / n * 2); Graphics.Blit(src, dst, post, 5);   // parlama: mercek saçılması kadar, eşiksiz
            for (int k = 0; k < n; k++) RenderTexture.ReleaseTemporary(mip[k]);
        }
    }
}
