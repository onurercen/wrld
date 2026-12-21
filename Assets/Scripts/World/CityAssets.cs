using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>JS'de canvas ile çizilen dokular ve malzemeler (satır ~452-500).</summary>
    public static class CityAssets
    {
        static bool ready;
        public static Material Road, Marks, Ground, LmGround, Wall, Plain, River, Tree, Bulb, ShopRing, ShopBeam;
        public static Texture2D RoadTex, WinTex;

        public static void Init()
        {
            if (ready) return;
            ready = true;
            RoadTex = MakeRoadTex();
            WinTex = MakeWinTex();
            Road = Mat(Color.white, RoadTex, "AsfaltSehir/CityGround");
            Road.SetFloat("_Mode", 1);   // asfalt ayrıntısı (Unity'ye özel)
            Marks = Mat(Color.white, null, "AsfaltSehir/CityGround");   // şerit işaretleri: köşe rengi; beyaz doku → shader'da "çizgi" (aşınma)
            Marks.SetFloat("_Mode", 1);
            Ground = Mat(Color.white, null, "AsfaltSehir/CityGround"); // blok zemini: metro merdiven ağızlarında delinir
            // simge yapıların düz renkli yüzeyleri: aynı zemin ayrıntısı (park çimi, meydan taşı), merdiven deliği yok
            LmGround = Mat(Color.white, null, "AsfaltSehir/CityGround"); LmGround.SetFloat("_Holes", 0); LmGround.SetFloat("_MaxY", 1.2f);
            Wall = Mat(Color.white, WinTex, "AsfaltSehir/CityWall");  // cam yansıması + kirlenme (Unity'ye özel)
            Plain = Mat(Color.white);   // zemin, çatı, eşyalar: renk köşe renginden gelir
            Tree = Mat(Color.white, null, "AsfaltSehir/CityTree");   // Unity'ye özel: rüzgâr, yaprak kümeleri, AO, ışık geçirgenliği
            Bulb = Mat(Color.white); DayNight.Register(Bulb, "nlamp");   // gece yanar (JS: M.lamp.emissiveIntensity = gece·1,4)
            River = new Material(Shader.Find("AsfaltSehir/CityWater")); // Unity'ye özel: dalgalı, gökyüzünü yansıtan su
            Sky = new Material(Shader.Find("AsfaltSehir/CitySky"));
            // dükkan önü işaretleri (JS: ringM .9 opak, beamM .18 toplamalı)
            ShopRing = new Material(Shader.Find("AsfaltSehir/CityGlow")) { color = new Color(1, 1, 1, .9f) };
            ShopBeam = new Material(Shader.Find("AsfaltSehir/CityGlow")) { color = new Color(1, 1, 1, .18f) };
            ShopBeam.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.One); ShopBeam.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.One); ShopBeam.SetFloat("_Add", 1);
        }

        public static Material Sky;

        public static Material Mat(Color c, Texture tex = null, string shader = "AsfaltSehir/CityLit")
        {
            var m = new Material(Shader.Find(shader)) { color = c, enableInstancing = true };
            if (tex) m.mainTexture = tex;
            return m;
        }

        // ---------- dokular ----------
        class Canvas
        {
            public readonly int w, h; public readonly Color32[] px;
            public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color32[w * h]; }
            public void Fill(float x, float y, float rw, float rh, Color32 c)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(x)), y0 = Mathf.Max(0, Mathf.FloorToInt(y));
                int x1 = Mathf.Min(w, Mathf.CeilToInt(x + rw)), y1 = Mathf.Min(h, Mathf.CeilToInt(y + rh));
                for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) px[j * w + i] = c;
            }
            public void Blend(int x, int y, Color32 c, float a)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                var o = px[y * w + x];
                px[y * w + x] = Color32.Lerp(o, c, a);
            }
            public Texture2D ToTex(bool repeat = true)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
                t.SetPixels32(px); t.Apply(true);
                t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8;
                return t;
            }
        }

        static Texture2D MakeRoadTex()
        {
            var g = new Canvas(512, 512); var rnd = new System.Random(1);
            g.Fill(0, 0, 512, 512, Hex32(0x3b3e44));
            for (int i = 0; i < 2500; i++)
            {
                var c = new Color32((byte)(rnd.Next(2) * 255), (byte)(rnd.Next(2) * 255), 255, 255);
                int x = rnd.Next(512), y = rnd.Next(512);
                for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++) g.Blend(x + a, y + b, c, .04f);
            }
            // Unity'ye özel: çizgiler artık dokuda değil, yol ağına göre geometri olarak çiziliyor (ChunkManager.Marks.cs).
            // JS'teki doku her kavşağın dört kolunda geçit, her parçada orta/kenar çizgisi çiziyordu (kapalı kollarda ve çapraz caddelerde de).
            return g.ToTex();
        }

        /// <summary>Cephe dokusu: 8×8 hücre, hücre = 3 m × 3,4 m (bir kat, bir pencere). JS'deki 256 px düz pencere
        /// dokusunun Unity'ye özel ayrıntılı hali (512 px): sıva tanesi, kat silmesi, lento gölgesi, denizlik, çerçeve,
        /// orta kayıt ve vasistas. Alfa = cam maskesi (CityWall shader'ı camı yansıtır). Satır 0 = hücrenin altı.
        /// Çerçeve/denizlik sıvadan açık olduğundan köşe rengiyle çarpıldığında binanın tonunda kalır.</summary>
        static Texture2D MakeWinTex()
        {
            const int N = 512, S = 64;
            var g = new Canvas(N, N); var rnd = new System.Random(2);
            for (int k = 0; k < g.px.Length; k++)
            {
                int v = 226 + rnd.Next(14) - 7;   // sıva tanesi
                g.px[k] = new Color32((byte)v, (byte)(v - 4), (byte)(v - 12), 0);
            }
            var frame = new Color32(248, 246, 240, 0); var sill = new Color32(240, 236, 226, 0);
            var shade = new Color32(150, 146, 138, 0); var dark = new Color32(120, 116, 110, 0);
            for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++)
                {
                    int x = i * S, y = j * S;
                    // kat silmesi (üstte açık bant, altında ince gölge)
                    g.Fill(x, y + 61, S, 3, sill); g.Fill(x, y + 60, S, 1, shade);
                    // denizlik ve altındaki gölge
                    g.Fill(x + 8, y + 10, 48, 3, sill); g.Fill(x + 9, y + 8, 46, 2, dark);
                    // pencere boşluğu: lento gölgesi + yan pervaz gölgesi
                    g.Fill(x + 10, y + 13, 44, 43, shade);
                    // çerçeve
                    g.Fill(x + 11, y + 13, 42, 41, frame);
                    // cam: iki kanat + üst vasistas (alfa 255); kanat/hücreye göre hafif ton
                    int t = 44 + rnd.Next(18);
                    var gl = new Color32((byte)t, (byte)(t + 10), (byte)(t + 22), 255);
                    g.Fill(x + 13, y + 15, 18, 26, gl); g.Fill(x + 33, y + 15, 18, 26, gl);
                    g.Fill(x + 13, y + 43, 38, 9, gl);
                    // camın üst kenarında iç gölge (girinti hissi)
                    g.Fill(x + 13, y + 51, 38, 1, new Color32((byte)(t * .6f), (byte)(t * .6f + 6), (byte)(t * .6f + 12), 255));
                }
            return g.ToTex();
        }

        static Color32 Hex32(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
