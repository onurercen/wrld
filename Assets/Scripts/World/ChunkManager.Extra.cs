using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity sürümüne özel ek simge yapılar (sehir.html'de yok): şehrin simgesiz kalan kenar bölgelerine.
    /// Bloklar City.LM'e "x..." anahtarıyla eklenir (yalnız sıradan, dükkânsız bloksa); geometri blokla birlikte kurulur.
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>i, j tercih edilen blok; kurulumda en yakın uygun bloğa (en çok 4 blok öteye) taşınır.</summary>
        public struct Extra { public string key, name; public int i, j; public (int, int)[] alt; }
        static readonly (int, int)[] STAY = new (int, int)[0];   // yalnız kendi bloğu, taşınmaz
        public static Extra[] EXTRAS = {
            new Extra { key = "xabbeymills", name = "Abbey Mills Pumping Station", i = 20, j = 0 },
            new Extra { key = "xolympia",    name = "Olympia London",              i = -18, j = 4 },
            new Extra { key = "xhoover",     name = "Hoover Building",             i = -26, j = -12 },
            new Extra { key = "xwindmill",   name = "Wimbledon Windmill",          i = -24, j = 33 },
            new Extra { key = "xwatertower", name = "Shooters Hill Water Tower",   i = 22, j = 28 },
            new Extra { key = "xvalley",     name = "The Valley · Charlton Athletic", i = 23, j = 16 },   // ChunkManager.Stadiums.cs
            // Selhurst Park'ın (0,32) Whitehorse Lane tarafında; yalnız stada komşu bloklara konur (alt), uzağa taşınmaz
            new Extra { key = "xsainsburys", name = "Sainsbury's Selhurst", i = 0, j = 31, alt = new[] { (1, 32), (-1, 32), (0, 33), (1, 31), (-1, 31) } },
            new Extra { key = "xbrisbane",   name = "Brisbane Road · Leyton Orient",  i = 18, j = -13 },
            // ikinci tur (ChunkManager.Extra2.cs): boş bloklara, gerçekteki yerlerine yakın
            new Extra { key = "xbarbican", name = "Barbican", i = 2, j = -1, alt = STAY },
            new Extra { key = "xiwm", name = "Imperial War Museum", i = -2, j = 10, alt = STAY },
            new Extra { key = "xpeckham", name = "Peckham Library", i = 7, j = 17, alt = STAY },
            new Extra { key = "xhorniman", name = "Horniman Museum", i = 11, j = 23, alt = STAY },
            new Extra { key = "xeltham", name = "Eltham Palace", i = 22, j = 24, alt = STAY },
            new Extra { key = "xkenwood", name = "Kenwood House", i = -5, j = -16, alt = STAY },
            new Extra { key = "xwalthamstow", name = "Walthamstow Stadium", i = 13, j = -16, alt = STAY },
            new Extra { key = "xcroydonair", name = "Croydon Airport", i = -1, j = 37, alt = STAY },
            new Extra { key = "xbbc", name = "BBC Television Centre", i = -19, j = -8, alt = STAY },
            new Extra { key = "xchiswick", name = "Chiswick House", i = -22, j = 7, alt = STAY },
            new Extra { key = "xtwickenham", name = "Twickenham Stadium", i = -28, j = 15, alt = STAY },
            new Extra { key = "xhampton", name = "Hampton Court Palace", i = -27, j = 36, alt = STAY },
        };
        /// <summary>Kabul edilen ek yapıların harita etiketleri.</summary>
        public static readonly List<Landmarks.Label> ExtraLabels = new List<Landmarks.Label>();
        static bool extrasDone;

        /// <summary>Bloklar kurulmadan önce bir kez: uygun blokları simge bloğu yap.</summary>
        public static void RegisterExtras()
        {
            if (extrasDone) return; extrasDone = true;
            ExtraLabels.Add(CommonLabel);   // Clapham Common (ChunkManager.Common.cs)
            RegisterKingsCross();           // King's Cross istasyonu (ChunkManager.KingsCross.cs)
            RegisterCampus();               // University of London, Bloomsbury (ChunkManager.Campus.cs)
            RegisterImperial();             // Imperial College London, South Kensington (ChunkManager.Imperial.cs)
            bool Ok(int i, int j)
            {
                var info = GetBlockInfo(i, j);
                return info.kind == BlockKind.Normal && info.shop == null && Metro.CutsAt(i, j) == null;
            }
            // teleferik terminalleri: yerleri kablo hattına göre sabit (taşınmaz); ikisi de uygun değilse teleferik kurulmaz
            {
                var T = CableCar.BLK;
                if (Ok(T[0].i, T[0].j) && Ok(T[1].i, T[1].j))
                {
                    for (int t = 0; t < 2; t++)
                    {
                        LM[(T[t].i, T[t].j)] = "xcable" + t;
                        ExtraLabels.Add(new Landmarks.Label { name = "Cable Car · " + CableCar.NAMES[t], x = T[t].i * B + B / 2, z = T[t].j * B + B / 2 });
                    }
                    CableCar.Ready = true;
                }
                else Debug.LogWarning("[AsfaltSehir] teleferik terminal blokları uygun değil, teleferik kurulmadı");
            }
            for (int n = 0; n < EXTRAS.Length; n++)
            {
                var e = EXTRAS[n]; bool found = false;
                if (e.alt != null)
                {
                    if (!Ok(e.i, e.j)) foreach (var (ai, aj) in e.alt) if (Ok(ai, aj)) { e.i = ai; e.j = aj; break; }
                    found = Ok(e.i, e.j);
                }
                else
                for (int r = 0; r <= 4 && !found; r++)
                    for (int a = -r; a <= r && !found; a++) for (int b = -r; b <= r && !found; b++)
                            if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) == r && Ok(e.i + a, e.j + b)) { e.i += a; e.j += b; found = true; }
                if (!found) { Debug.LogWarning($"[AsfaltSehir] ek simge {e.name} atlandı: {e.i},{e.j} çevresinde uygun blok yok"); continue; }
                EXTRAS[n] = e;
                LM[(e.i, e.j)] = e.key;
                ExtraLabels.Add(new Landmarks.Label { name = e.name, x = e.i * B + B / 2, z = e.j * B + B / 2 });
            }
        }

        static bool BuildExtra(Ctx x, string key)
        {
            float cx = x.ax + x.A / 2, cz = x.az + x.A / 2; var S = x.S; var W = x.W; var cols = x.cols;
            void Bx(Geo g, float x0, float y0, float z0, float x1, float y1, float z1, Color c) => g.Box(x0, y0, z0, x1, y1, z1, c);
            void Col(float x0, float z0, float x1, float z1, float h) => cols.Add(AsfaltSehir.Col.AABB(x0, z0, x1, z1, h));
            switch (key)
            {
                case "xcable0": CableCar.BuildTerminal(0, S, x.go, cols); return true;
                case "xcable1": CableCar.BuildTerminal(1, S, x.go, cols); return true;
                case "xabbeymills":
                {
                    // haç planlı Viktorya dönemi pompa istasyonu: tuğla, beşik çatılar, sekizgen fener kubbe, iki baca
                    Color brick = C("#a8553a"), trim = C("#e6d6b8"), roof = C("#5b5f66"), lead = C("#4a6b6a");
                    Bx(W, cx - 16, .25f, cz - 6, cx + 16, 11, cz + 6, brick); Bx(W, cx - 6, .25f, cz - 16, cx + 6, 11, cz + 16, brick);
                    Bx(S, cx - 16.3f, 10.6f, cz - 6.3f, cx + 16.3f, 11.2f, cz + 6.3f, trim); Bx(S, cx - 6.3f, 10.6f, cz - 16.3f, cx + 6.3f, 11.2f, cz + 16.3f, trim);
                    S.Gable(cx, cz, 32, 12, 0, 11.2f, 16, roof, brick, true); S.Gable(cx, cz, 32, 12, Mathf.PI / 2, 11.2f, 16, roof, brick, true);
                    S.Cyl(cx, 16, cz, 4.5f, 5, 4.5f, trim, 8); S.Cyl(cx, 21, cz, 4.8f, .6f, 4.8f, lead, 8);
                    S.Cyl(cx, 21.6f, cz, 4.6f, 4.5f, 4.6f, lead, 8, .15f); S.Cyl(cx, 26, cz, .25f, 2.5f, .25f, trim, 6);
                    foreach (int sx in new[] { -1, 1 })
                    {
                        float px = cx + sx * 18, pz = cz + sx * 18;
                        S.Cyl(px, .25f, pz, 1.8f, 4, 1.8f, trim, 8); S.Cyl(px, 4.25f, pz, 1.4f, 34, 1.4f, brick, 10, .75f); S.Cyl(px, 38, pz, 1.35f, 1.2f, 1.35f, trim, 10);
                        cols.Add(AsfaltSehir.Col.Circle(px, pz, 1.9f, 38));
                    }
                    Col(cx - 16, cz - 6, cx + 16, cz + 6, 16); Col(cx - 6, cz - 16, cx + 6, cz + 16, 16);
                    return true;
                }
                case "xolympia":
                {
                    // sergi salonu: taş cephe, basamaklı cam tonoz çatı, giriş saçağı
                    Color stone = C("#d8cdb4"), glass = C("#9fc3d6"), rib = C("#5d7387");
                    float hx = 20, hz = 15;
                    Bx(W, cx - hx, .25f, cz - hz, cx + hx, 10, cz + hz, stone);
                    for (int k = 0; k < 7; k++)
                    {
                        float t0 = k / 7f, t1 = (k + 1) / 7f, w0 = hx * Mathf.Cos(t0 * Mathf.PI / 2), y0 = 10 + 9 * Mathf.Sin(t0 * Mathf.PI / 2), y1 = 10 + 9 * Mathf.Sin(t1 * Mathf.PI / 2);
                        Bx(S, cx - w0, y0, cz - hz + .3f, cx + w0, y1, cz + hz - .3f, k % 2 == 0 ? glass : Color.Lerp(glass, Color.white, .25f));
                    }
                    for (float zz = -hz + 3; zz < hz; zz += 6) Bx(S, cx - .3f, 10, cz + zz - .25f, cx + .3f, 19.2f, cz + zz + .25f, rib);
                    Bx(S, cx - 8, 4.5f, cz - hz - 4, cx + 8, 5, cz - hz, rib);
                    foreach (float px in new[] { cx - 7.5f, cx + 7.5f }) S.Cyl(px, .25f, cz - hz - 3.5f, .25f, 4.3f, .25f, rib, 8);
                    Bx(S, cx - 12, 10, cz - hz - .2f, cx + 12, 12.5f, cz - hz + .4f, stone);
                    Col(cx - hx, cz - hz, cx + hx, cz + hz, 19);
                    return true;
                }
                case "xhoover":
                {
                    // Art Deco fabrika: beyaz uzun cephe, renkli şeritli orta kule, önünde çimen ve ağaçlar
                    Color white = C("#f2efe6"), green = C("#2e8b57"), red = C("#c0392b"), blue = C("#1f4e8c");
                    float z1 = cz + 4;
                    Bx(W, cx - 21, .25f, z1 - 12, cx + 21, 9, z1, white);
                    Bx(W, cx - 6, .25f, z1 - 13, cx + 6, 14, z1 + .5f, white);
                    for (int k = 0; k < 3; k++) Bx(S, cx - 6.1f, 10.5f + k * 1.1f, z1 - 13.1f, cx + 6.1f, 11 + k * 1.1f, z1 - 12.9f, k == 1 ? red : green);
                    Bx(S, cx - 21.1f, 8.4f, z1 - 12.1f, cx + 21.1f, 9.1f, z1 - 11.9f, green);
                    foreach (int sx in new[] { -1, 1 }) Bx(S, cx + sx * 21 - 2, .25f, z1 - 12.4f, cx + sx * 21 + 2, 11, z1 - 11.8f, blue);
                    Bx(S, cx - 3, .25f, z1 - 14.5f, cx + 3, 4, z1 - 13, red);
                    Bx(S, cx - 20, .27f, x.az, cx + 20, .3f, z1 - 15, C("#5a9a45"));
                    for (int k = -2; k <= 2; k++) if (k != 0) { x.T.Tree(cx + k * 8, .3f, x.az + 4, 1, C("#6b4a2e"), C("#4d8f3a")); }
                    Col(cx - 21, z1 - 12, cx + 21, z1, 9); Col(cx - 6, z1 - 14.5f, cx + 6, z1 + .5f, 14);
                    return true;
                }
                case "xwindmill":
                {
                    // ortak alanda yel değirmeni: beyaz ahşap gövde, siyah başlık, dönen kanatlar; etrafı çayır
                    Color white = C("#f4f1ea"), black = C("#2a2a2e"), wood = C("#7a5a3a");
                    Bx(S, x.ax, .26f, x.az, x.ax + x.A, .3f, x.az + x.A, C("#7aa85a"));
                    S.Cyl(cx, .3f, cz, 6, 3, 6, C("#9a5a45"), 8);
                    S.Cyl(cx, 3.3f, cz, 4.6f, 9, 4.6f, white, 8, .62f);
                    S.Cyl(cx, 3.3f + 9, cz, 3.2f, 2.6f, 3.2f, black, 10, .2f);
                    Bx(S, cx - 6.4f, 3, cz - 6.4f, cx + 6.4f, 3.3f, cz + 6.4f, wood);
                    var piv = new GameObject("yel degirmeni kanatlari").transform; piv.SetParent(x.go, false);
                    piv.localPosition = Ct.W(cx + 3.6f, 13.2f, cz);
                    var g = new Geo();
                    g.Box(-.4f, -.4f, -.4f, .6f, .4f, .4f, black);
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * Mathf.PI / 2, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        // kanat: y-z düzleminde uzun ince çerçeve (kol + ızgara)
                        for (float r = 1; r < 9.5f; r += .5f)
                        {
                            float y = ca * r, z = sa * r, wy = Mathf.Abs(sa) * (r > 2.5f ? .9f : .12f) + .1f, wz = Mathf.Abs(ca) * (r > 2.5f ? .9f : .12f) + .1f;
                            g.Box(.3f, y - wy, z - wz, .45f, y + wy, z + wz, r > 2.5f && ((int)(r * 2) % 2 == 0) ? white : wood);
                        }
                    }
                    var so = g.ToObject("kanat", piv, CityAssets.Plain); so.AddComponent<Spin>().speed = 25;
                    cols.Add(AsfaltSehir.Col.Circle(cx, cz, 6, 12));
                    return true;
                }
                case "xwatertower":
                {
                    // tuğla sekizgen su kulesi, kemerli pencere şeritleri, üstte su deposu ve konik çatı
                    Color brick = C("#9a5a45"), dark = C("#6e3b2e"), stone = C("#d8cdb4"), roof = C("#4f6070");
                    Bx(S, x.ax, .26f, x.az, x.ax + x.A, .3f, x.az + x.A, C("#5a9a45"));
                    S.Cyl(cx, .3f, cz, 6.2f, 2, 6.2f, stone, 8);
                    S.Cyl(cx, 2.3f, cz, 5.2f, 26, 5.2f, brick, 8, .9f);
                    for (int k = 0; k < 4; k++) S.Cyl(cx, 7 + k * 6, cz, 4.95f - k * .14f, .5f, 4.95f - k * .14f, dark, 8);
                    S.Cyl(cx, 28.3f, cz, 5.8f, 5, 5.8f, stone, 8);
                    S.Cyl(cx, 33.3f, cz, 6.2f, .6f, 6.2f, dark, 8);
                    S.Cyl(cx, 33.9f, cz, 6, 5, 6, roof, 8, .05f);
                    S.Cyl(cx, 38.8f, cz, .15f, 3, .15f, dark, 6);
                    cols.Add(AsfaltSehir.Col.Circle(cx, cz, 6.2f, 34));
                    return true;
                }
            }
            return KingsCross(x, key) || StadiumExtra(x, key) || SainsburysExtra(x, key) || CampusExtra(x, key) || ImperialExtra(x, key) || LandmarksExtra(x, key);
        }
    }

    /// <summary>Yerel x ekseni etrafında sürekli döndür (yel değirmeni kanatları).</summary>
    public class Spin : MonoBehaviour
    {
        public float speed = 20;
        void Update() => transform.Rotate(speed * Time.deltaTime, 0, 0, Space.Self);
    }
}
