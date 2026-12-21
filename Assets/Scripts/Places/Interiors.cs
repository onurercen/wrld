using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Ev (Unterschlupf), West Norwood Picturehouse ve kemer altı barları (JS: HY/HR/HDO/HDI/HBED/homeCols,
    /// CY/CBX/CFX/CFY/CDI/CDESK/CTX/CTW/CTN/cineCols/cineWalls/CSEATS, BARSEATS/BARIN, FILMS, SNACKS).
    /// Geometri Tools/bake_landmarks.js ile Underground.bytes'a (ev, sinema içi) ve Landmarks.bytes'a (barda oturanlar) pişirilir;
    /// koltuklar, çarpışmalar ve filmler Resources/Landmarks/Interiors.json'da.
    /// </summary>
    public static class Interiors
    {
        [System.Serializable] public class R { public float x0, x1, z0, z1, h; }
        [System.Serializable] public class P { public float x, z; }
        [System.Serializable] public class Seat { public float x, z, y, face; public string bar; public bool taken, cine; }
        [System.Serializable] public class Film { public string name, genre, bg, fg; public float price, min; }
        [System.Serializable] public class Snack { public string name; public float price, full, caf; }
        [System.Serializable] public class Scr { public float x, y, z, w, h; }
        [System.Serializable] public class HomeD { public float y; public R r; public P door, din, bed; public R[] cols; }
        [System.Serializable] public class CineD { public float y, fx, fy, tx, tw; public int tn; public R box; public P din, desk, door; public R[] cols, walls; public Scr screen; public Seat[] seats; public Film[] films; public Snack[] snacks; }
        [System.Serializable] class Data { public HomeD home; public CineD cine; public Seat[] bars; public R[] barIn; }

        public static HomeD Home; public static CineD Cine; public static Seat[] Bars; public static R[] BarIn;
        public static readonly List<Col> homeCols = new List<Col>(), cineCols = new List<Col>(), cineWalls = new List<Col>();

        static bool loaded;
        public static void Load()
        {
            if (loaded) return; loaded = true;
            var d = JsonUtility.FromJson<Data>(Resources.Load<TextAsset>("Landmarks/Interiors").text);
            Home = d.home; Cine = d.cine; Bars = d.bars; BarIn = d.barIn;
            foreach (var c in Home.cols) homeCols.Add(Col.AABB(c.x0, c.z0, c.x1, c.z1, c.h));
            foreach (var c in Cine.cols) cineCols.Add(Col.AABB(c.x0, c.z0, c.x1, c.z1, c.h));
            foreach (var c in Cine.walls) cineWalls.Add(Col.AABB(c.x0, c.z0, c.x1, c.z1, c.h));
        }

        /// <summary>Sinemada zemin: önde sahne, perdeye doğru inen 7 basamak, arkada fuaye. JS: cineY.</summary>
        public static float CineY(float x, float z)
        {
            var C = Cine; float CY = C.y;
            if (x >= C.fx - .4f) return C.fy;
            if (x < 143) return CY + .6f;
            if (x < C.tx) return CY;
            return CY + (Mathf.Min(C.tn - 1, Mathf.FloorToInt((x - C.tx) / C.tw)) + 1) * .4f;
        }

        /// <summary>Barda en yakın boş tabure/sandalye (1.2 m). JS: nearBarSeat.</summary>
        public static Seat NearBarSeat(float x, float z)
        {
            Seat b = null; float bd = 1.2f;
            foreach (var S in Bars) { if (S.taken) continue; float d = Hypot(S.x - x, S.z - z); if (d < bd) { bd = d; b = S; } }
            return b;
        }
        /// <summary>Sinemada aynı sırada en yakın boş koltuk. JS: nearCineSeat.</summary>
        public static Seat NearCineSeat(float x, float z)
        {
            Seat b = null; float bd = 1.25f;
            foreach (var S in Cine.seats) { if (S.taken || Mathf.Abs(S.z - z) > .6f) continue; float d = Hypot(S.x - x, S.z - z); if (d < bd) { bd = d; b = S; } }
            return b;
        }
        public static bool InBar(float x, float z) { foreach (var r in BarIn) if (x > r.x0 && x < r.x1 && z > r.z0 && z < r.z1) return true; return false; }
    }

    /// <summary>
    /// Sinema: bilet, seans, perdede oynayan film (JS: cineTicket, cineShow, drawScreen, updCine, nextShow, watchFilm, hhmm).
    /// Perde 512×214 dokuya her 0.066 sn'de bir çizilir; yazılar dokunun önünde TextMesh.
    /// </summary>
    public static class Cinema
    {
        public static int ticket = -1;                    // JS: cineTicket (yoksa -1)
        public static int showK = -1; public static float showT;   // JS: cineShow {k, t}
        public static bool Showing => showK >= 0;

        const int W = 512, H = 214;
        static Texture2D tex; static Color32[] px; static float scrT;
        static TextMesh tBig, tSmall, tMsg;

        public static string Hhmm(float m) { int v = Mathf.RoundToInt(Mod(Mathf.Round(m), 1440)); return (v / 60).ToString("00") + ":" + (v % 60).ToString("00"); }
        /// <summary>Her film 2 saatte bir, kendi kaydırmasıyla; en az 5 dk sonraki seans. JS: nextShow.</summary>
        public static float NextShow(int k, float now) { const float per = 120; float off = (k * 35 + 10) % per, st = now + Mod(off - now, per); if (st - now < 5) st += per; return st; }

        /// <summary>Perdeyi sinema salonuna kur (yer altı geometrisi yüklenirken). JS: perde düzlemi + drawScreen(0).</summary>
        public static void Build(Transform parent)
        {
            if (tex) return;
            var s = Interiors.Cine.screen;
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            px = new Color32[W * H];
            var root = new GameObject("sinema perdesi").transform; root.SetParent(parent, false);
            root.SetPositionAndRotation(Ct.W(s.x, s.y, s.z), Ct.Yaw(Mathf.PI / 2));
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(root, false); q.transform.localScale = new Vector3(s.w, s.h, 1);
            var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { mainTexture = tex, color = Color.white };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            tBig = Text(root, s, 256, 98, 40); tSmall = Text(root, s, 256, 58, 15); tMsg = Text(root, s, 256, 140, 18);
            foreach (var o in root.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = Metro.UL;
            Draw(0);
        }
        static TextMesh Text(Transform root, Interiors.Scr s, float cx, float cy, float pxH)
        {
            var tm = Sign.Text(root, "", Color.white, new Vector3((cx / W - .5f) * s.w, (.5f - cy / H) * s.h, -.02f), pxH * .72f / H * s.h);   // tuval yazı boyu em; büyük harf ≈ .72 em
            return tm;
        }

        public static void Update(float dt, PlayerController pl)
        {
            if (ticket >= 0 && !Showing && pl.sit != null && pl.sit.cine) { showK = ticket; showT = 0; }
            if (Showing) showT += dt;
            if ((scrT += dt) > .066f) { scrT = 0; Draw(Time.time); }
        }

        // ---------- perdeyi çiz (JS: drawScreen; tuval y aşağı, doku y yukarı) ----------
        static void Rect(float x, float y, float w, float h, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.RoundToInt(x)), x1 = Mathf.Min(W, Mathf.RoundToInt(x + w)), y0 = Mathf.Max(0, Mathf.RoundToInt(y)), y1 = Mathf.Min(H, Mathf.RoundToInt(y + h));
            for (int yy = y0; yy < y1; yy++) { int row = (H - 1 - yy) * W; for (int xx = x0; xx < x1; xx++) Blend(row + xx, c); }
        }
        static void Circle(float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(cx + r)), y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(cy + r));
            for (int yy = y0; yy <= y1; yy++) for (int xx = x0; xx <= x1; xx++) if ((xx + .5f - cx) * (xx + .5f - cx) + (yy + .5f - cy) * (yy + .5f - cy) <= r * r) Blend((H - 1 - yy) * W + xx, c);
        }
        static void Blend(int i, Color c)
        {
            if (c.a >= 1) { px[i] = c; return; }
            Color o = px[i]; px[i] = new Color(o.r + (c.r - o.r) * c.a, o.g + (c.g - o.g) * c.a, o.b + (c.b - o.b) * c.a, 1);
        }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color A(Color c, float a) { c.a = a; return c; }

        static void Draw(float t)
        {
            var films = Interiors.Cine.films;
            if (Showing)
            {
                var F = films[showK]; float tt = showT; Color top = Hex(F.bg), bot = Hex("#05060a");
                for (int yy = 0; yy < H; yy++) { Color c = Color.Lerp(top, bot, yy / (float)(H - 1)); c.a = 1; Color32 c32 = c; int row = (H - 1 - yy) * W; for (int xx = 0; xx < W; xx++) px[row + xx] = c32; }
                Circle(256 + Mathf.Sin(tt * .21f) * 150, 70 + Mathf.Cos(tt * .13f) * 18, 30, A(Hex(F.fg), .9f));
                for (int L = 0; L < 2; L++)
                {
                    Color fill = L == 1 ? Hex("#07080b") : new Color(10 / 255f, 12 / 255f, 18 / 255f, .75f); float sp = L == 1 ? 46 : 20, by = L == 1 ? H : H - 26;
                    for (int i = 0; i < 14; i++)
                    {
                        float w = 26 + (i * 29) % 34, h = (L == 1 ? 50 : 70) + (i * 53) % (L == 1 ? 50 : 60), x = Mod(i * 47 - tt * sp, 620) - 60;
                        Rect(x, by - h, w, h, fill);
                        if (L == 1) for (int a = 0; a < 3; a++) for (int b = 0; b < 4; b++) if ((i + a * 3 + b) % 3 != 0) Rect(x + 4 + a * 8, by - h + 6 + b * 11, 4, 5, new Color(1, 210 / 255f, 120 / 255f, .55f));
                    }
                }
                { float cx = Mod(tt * 90, 700) - 90; Color red = Hex("#e94b3c"); Rect(cx, H - 24, 46, 14, red); Rect(cx + 8, H - 33, 28, 10, red); Circle(cx + 10, H - 9, 5, Hex("#111111")); Circle(cx + 36, H - 9, 5, Hex("#111111")); }
                if (tt < 6)
                {
                    Rect(0, 0, W, H, new Color(0, 0, 0, Mathf.Clamp01(1.6f - tt / 4)));
                    float al = Mathf.Max(0, Mathf.Min(1, Mathf.Min(tt * .8f, (6 - tt) * .8f)));
                    Set(tBig, F.name.ToUpperInvariant(), al); Set(tSmall, "WEST NORWOOD PICTUREHOUSE PRESENTS", al); Set(tMsg, "", 0);
                }
                else { Set(tBig, "", 0); Set(tSmall, "", 0); Set(tMsg, "", 0); }
            }
            else
            {
                Color32 bg = Hex("#0c0b12"); for (int i = 0; i < px.Length; i++) px[i] = bg;
                int k = Mathf.FloorToInt(t / 5);
                string[] m = { "Bilet & büfe fuayede · keyifli seyirler", "Lütfen telefonlarınızı sessize alın", "Sıradaki film: " + films[k % films.Length].name };
                Set(tBig, "PICTUREHOUSE", 1, 34f / 40); Set(tSmall, "WEST NORWOOD", .6f); Set(tMsg, m[k % 3], .85f);
            }
            tex.SetPixels32(px); tex.Apply(false);
        }
        static readonly Dictionary<TextMesh, Vector3> baseScale = new Dictionary<TextMesh, Vector3>();
        static void Set(TextMesh tm, string s, float a, float sc = 1)
        {
            if (!baseScale.TryGetValue(tm, out var b)) baseScale[tm] = b = tm.transform.localScale;
            tm.transform.localScale = b * sc;
            if (tm.text != s) tm.text = s; var c = tm.color; c.a = a; tm.color = c;
        }

        /// <summary>Bileti al (JS: menü 'film'). Salon 1'e geçip boş koltuğa oturunca film başlar.</summary>
        public static bool Buy(int k)
        {
            var F = Interiors.Cine.films[k];
            if (!Save.Spend(F.price)) return false;
            ticket = k; showK = -1; Hud.Toast($"Bilet: {F.name} · Salon 1'e geç, bir koltuğa otur"); Hud.Chime(); return true;
        }

        /// <summary>Filmi sonuna kadar izle: 4.2 sn perde, sonra saat ilerler, bilet biter. JS: watchFilm.</summary>
        public static void Watch(int k)
        {
            var F = Interiors.Cine.films[k]; float now = Clock.Minutes, st = NextShow(k, now);
            Hud.CloseMenu();
            Hud.Overlay(F.name, $"West Norwood Picturehouse · Salon {k + 1} · {Hhmm(st)}", 4.2f, () =>
            {
                Clock.tod = Mod(Clock.tod + (st - now + F.min) / 1440, 1); ticket = -1; showK = -1;
                Hud.Toast($"{F.name} bitti · saat {Hhmm(st + F.min)}"); Hud.Chime();
            });
        }
    }

    /// <summary>Günün saati (JS: tod, DAY=480 sn). Işık/gök: DayNight.</summary>
    public static class Clock
    {
        public const float DAY = 480;
        public static float tod = 11f / 24;
        /// <summary>Gece yarısından beri dakika (JS: ((6+tod*24)%24)*60).</summary>
        public static float Minutes => Mod(6 + tod * 24, 24) * 60;
        public static string Text { get { float hr = Mod(6 + tod * 24, 24); return Mathf.FloorToInt(hr).ToString("00") + ":" + (Mathf.FloorToInt(hr % 1 * 6) * 10).ToString("00"); } }
        public static void Tick(float dt) => tod = (tod + dt / DAY) % 1;
    }
}
