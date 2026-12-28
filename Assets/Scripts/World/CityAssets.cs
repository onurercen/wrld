using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>JS'de canvas ile çizilen dokular ve malzemeler (satır ~452-500).</summary>
    public static class CityAssets
    {
        static bool ready;
        public static Material Road, Marks, Ground, LmGround, Wall, Plain, River, Tree, Bulb, Prop, Facade, Rail, Letters, ShopRing;
        public static Texture2D RoadTex, WinTex;

        public static void Init()
        {
            if (ready) return;
            ready = true;
            Surface.Init(); Pbr.Apply(); RoadTex = MakeRoadTex();
            WinTex = MakeWinTex();
            Road = Mat(Color.white, RoadTex, "AsfaltSehir/CityGround");
            Road.SetFloat("_Mode", 1);   // asfalt ayrıntısı (Unity'ye özel)
            Marks = Mat(Color.white, null, "AsfaltSehir/CityGround");   // şerit işaretleri: köşe rengi; beyaz doku → shader'da "çizgi" (aşınma)
            Marks.SetFloat("_Mode", 2);
            Ground = Mat(Color.white, null, "AsfaltSehir/CityGround"); // blok zemini: metro merdiven ağızlarında delinir
            // simge yapıların düz renkli yüzeyleri: aynı zemin ayrıntısı (park çimi, meydan taşı), merdiven deliği yok
            LmGround = Mat(Color.white, null, "AsfaltSehir/CityGround"); LmGround.SetFloat("_Holes", 0); LmGround.SetFloat("_MaxY", 1.2f); LmGround.SetFloat("_Off", 2);
            Wall = Mat(Color.white, WinTex, "AsfaltSehir/CityWall");  // cam yansıması + kirlenme (Unity'ye özel)
            Plain = Mat(Color.white);   // zemin, çatı, eşyalar: renk köşe renginden gelir
            Tree = Mat(Color.white, Foliage.Atlas, "AsfaltSehir/CityTree");   // Unity'ye özel: rüzgâr, yaprak kümeleri, AO, ışık geçirgenliği
            Bulb = Mat(Color.white); Bulb.SetFloat("_EmTint", 1); DayNight.Register(Bulb, "nlamp");   // gece yanar (JS: M.lamp.emissiveIntensity = gece·1,4)
            Prop = Mat(Color.white, null, "AsfaltSehir/CityProp");   // Unity'ye özel: sokak eşyası, park etmiş arabalar, dükkân önleri (köşe alfası = yüzey türü)
PropI = new Material(Prop); PropI.SetFloat("_InstLamp", 1); TreeI = new Material(Tree); TreeI.SetFloat("_InstLamp", 1);   // Instancing.cs: lamba ışığı taban geçişinde
                        Facade = Mat(Color.white, null, "AsfaltSehir/CityFacade"); Rail = Mat(Color.white, null, "AsfaltSehir/CityRail");   // Unity'ye özel: bina cepheleri (FacGeo, ChunkManager.Arch.cs)
            Letters = new Material(Shader.Find("AsfaltSehir/SignText")) { mainTexture = SignAtlas.Texture, enableInstancing = true };   // blok başına tek yazı mesh'i
            BulbI = new Material(Bulb); DayNight.Register(BulbI, "nlamp"); LettersI = new Material(Letters);
            River = new Material(Shader.Find("AsfaltSehir/CityWater")); // Unity'ye özel: dalgalı, gökyüzünü yansıtan su
            Sky = new Material(Shader.Find("AsfaltSehir/CitySky"));
            // dükkan önü işaretleri (JS: ringM .9 opak, beamM .18 toplamalı)
            ShopRing = new Material(Shader.Find("AsfaltSehir/CityGlow")) { color = new Color(1, 1, 1, .5f) };
        }

        public static Material Sky, PropI, TreeI, BulbI, LettersI;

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
            // JS'teki renkli (mavi/mor/yeşil) benekler yakında mürekkep lekesi gibi duruyordu: nötr gri. Asıl ayrıntı CityGround'da.
            for (int i = 0; i < 2500; i++)
            {
                byte v = (byte)(rnd.Next(2) * 160);
                g.Blend(rnd.Next(512), rnd.Next(512), new Color32(v, v, v, 255), .04f);
            }
            // Unity'ye özel: çizgiler artık dokuda değil, yol ağına göre geometri olarak çiziliyor (ChunkManager.Marks.cs).
            // JS'teki doku her kavşağın dört kolunda geçit, her parçada orta/kenar çizgisi çiziyordu (kapalı kollarda ve çapraz caddelerde de).
            return g.ToTex();
        }

        /// <summary>Cephe dokusu: 8×8 hücre, hücre = 3 m × 3,4 m (bir kat, bir pencere). JS'deki 256 px düz pencere
        /// dokusunun Unity'ye özel ayrıntılı hali: 1024 px (pencere başına 128 px, ~4 cm/px). Sıva tanesi ve lekesi, profilli kat
        /// silmesi, lento taşı, eğimli denizlik, pervaz girintisi (ışık üstten-soldan: üst/sol kenar gölge, alt/sağ kenar ışık),
        /// kabartmalı çerçeve, kanatlarda kayıt çıtaları (2×2 cam), vasistas. Alfa = cam maskesi (CityWall shader'ı camı yansıtır;
        /// çıtalar alfa 0 → yansımaz). Satır 0 = hücrenin altı. Çerçeve/denizlik sıvadan açık olduğundan köşe rengiyle
        /// çarpıldığında binanın tonunda kalır. Shader hücre içindeki konuma (frac(uv·8)) bakar, piksel ölçüsüne değil.</summary>
        static Texture2D MakeWinTex()
        {
            const int N = 1024, S = 128;
            var g = new Canvas(N, N); var rnd = new System.Random(2);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // sıva: ince tane + birkaç piksellik yumuşak leke (değer gürültüsü) → yakında düz renk değil
                    float blot = Mathf.PerlinNoise(x * .045f + 3.1f, y * .045f + 7.7f) * 10 - 5;
                    int v = Mathf.RoundToInt(226 + rnd.Next(12) - 6 + blot);
                    g.px[y * N + x] = new Color32((byte)v, (byte)(v - 4), (byte)(v - 12), 0);
                }
            Color32 C(int r, int gg, int b, int a = 0) => new Color32((byte)r, (byte)gg, (byte)b, (byte)a);
            var frame = C(250, 248, 243); var frameHi = C(255, 254, 250); var frameLo = C(214, 210, 202);
            var sill = C(242, 238, 228); var sillLo = C(196, 191, 181); var stone = C(236, 230, 216); var stoneLo = C(204, 198, 186);
            var shade = C(146, 142, 134); var dark = C(112, 108, 102); var deep = C(92, 89, 84);
            for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++)
                {
                    int x = i * S, y = j * S;
                    // kat silmesi: üstte açık profil, ortada gölge çizgisi, altında damlalık gölgesi
                    g.Fill(x, y + 122, S, 6, sill); g.Fill(x, y + 124, S, 1, sillLo); g.Fill(x, y + 121, S, 1, shade); g.Fill(x, y + 119, S, 2, C(176, 172, 164));
                    // denizlik: eğimli üst yüz (açık), ön yüz, altında gölge; pencereden biraz geniş
                    g.Fill(x + 14, y + 22, 100, 2, frameHi); g.Fill(x + 14, y + 19, 100, 3, sill); g.Fill(x + 14, y + 18, 100, 1, sillLo);
                    g.Fill(x + 16, y + 14, 96, 4, dark); g.Fill(x + 18, y + 12, 92, 2, shade);
                    // lento taşı (anahtar taşlı) ve altında gölge
                    g.Fill(x + 16, y + 110, 96, 7, stone); g.Fill(x + 16, y + 110, 96, 1, stoneLo); g.Fill(x + 59, y + 108, 10, 11, stone);
                    g.Fill(x + 59, y + 108, 1, 11, stoneLo); g.Fill(x + 68, y + 108, 1, 11, stoneLo);
                    // pervaz girintisi: üst ve sol iç kenar derin gölge, alt/sağ daha açık
                    g.Fill(x + 20, y + 24, 88, 86, shade);
                    g.Fill(x + 20, y + 104, 88, 6, deep); g.Fill(x + 20, y + 24, 4, 86, dark);
                    // çerçeve (kabartma: üst/sol açık, alt/sağ koyu kenar)
                    g.Fill(x + 24, y + 26, 82, 78, frame);
                    g.Fill(x + 24, y + 102, 82, 2, frameHi); g.Fill(x + 24, y + 26, 2, 78, frameHi);
                    g.Fill(x + 24, y + 26, 82, 2, frameLo); g.Fill(x + 104, y + 26, 2, 78, frameLo);
                    // cam: iki kanat (her biri 2×2 göz, kayıt çıtalı) + üst vasistas; kanat başına hafif ton farkı
                    for (int s = 0; s < 2; s++)
                    {
                        int t = 44 + rnd.Next(18), gx = x + 29 + s * 37;
                        var gl = C(t, t + 10, t + 22, 255);
                        g.Fill(gx, y + 31, 34, 50, gl);
                        // camın üst ve sol kenarında iç gölge (girinti), alt kenarda ince ışık
                        var gIn = C((int)(t * .55f), (int)(t * .55f + 6), (int)(t * .55f + 12), 255);
                        g.Fill(gx, y + 79, 34, 2, gIn); g.Fill(gx, y + 31, 2, 50, gIn);
                        g.Fill(gx + 2, y + 31, 32, 1, C(t + 26, t + 34, t + 44, 255));
                        // kayıt çıtaları (alfa 0: çerçeve rengi, yansımaz)
                        g.Fill(gx + 16, y + 31, 2, 50, frame); g.Fill(gx, y + 55, 34, 2, frame);
                        g.Fill(gx + 18, y + 31, 1, 50, frameLo); g.Fill(gx, y + 54, 34, 1, frameLo);
                    }
                    // orta kayıt (kanatlar arası) ve vasistas altındaki yatay kayıt
                    g.Fill(x + 63, y + 28, 3, 56, frame); g.Fill(x + 66, y + 28, 1, 56, frameLo);
                    g.Fill(x + 26, y + 81, 78, 4, frame); g.Fill(x + 26, y + 81, 78, 1, frameLo);
                    {
                        int t = 48 + rnd.Next(16); var gl = C(t, t + 10, t + 22, 255);
                        g.Fill(x + 29, y + 86, 71, 14, gl);
                        g.Fill(x + 29, y + 98, 71, 2, C((int)(t * .55f), (int)(t * .55f + 6), (int)(t * .55f + 12), 255));
                    }
                }
            return g.ToTex();
        }

        static Color32 Hex32(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
