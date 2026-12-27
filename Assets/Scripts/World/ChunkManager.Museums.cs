using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Girilebilen müze ve köşkler (Unity'ye özel). Kapıda E ile girilir (PlayerController ms = "mus"); iç mekân binanın altında, y = MUS_Y'de,
    /// girişte kurulur, çıkışta yok edilir. Yerel çerçeve R4: u sağa, v kapıya doğru (kapı +V duvarında); yükseklikler yerel, zemin .25.
    /// Çarpışma: Mus.cols (yükseklikleri yerel; Col.step basamakları çalışır), oda sınırı U×V.
    /// </summary>
    public partial class ChunkManager
    {
        public const float MUS_Y = -170, MF = .25f;

        /// <summary>Dış kapı: blok anahtarı (null: at verilir), kapı önü (u, v), yükseklik, kapı yüzeyi wv, levhanın kapı eşiğinden yüksekliği sy.</summary>
        public class MusDoor
        {
            public string id, name, key; public float cx, cz, u, v, y, wv, sy; public int fx, fz;
            public Vector2 At => new Vector2(cx + u * fz + v * fx, cz - u * fx + v * fz);
        }
        public class Exhibit { public Vector2 at; public float r; public string name, info; }
        public class Walker { public Person p; public Vector2[] path; public int k; public float x, z, ph, sp, face; }
        public class Museum
        {
            public MusDoor door; public GameObject go; public float U, V, H, cx, cz; public int fx, fz;
            public readonly List<Col> cols = new List<Col>(); public readonly List<Exhibit> ex = new List<Exhibit>(); public readonly List<Walker> walk = new List<Walker>();
            public Vector2 P(float u, float v) => new Vector2(cx + u * fz + v * fx, cz - u * fx + v * fz);
            public Vector2 L(float x, float z) => new Vector2((x - cx) * fz - (z - cz) * fx, (x - cx) * fx + (z - cz) * fz);
            public void Clamp(ref float x, ref float z, float m)
            { var l = L(x, z); var p = P(Mathf.Clamp(l.x, -U + m, U - m), Mathf.Clamp(l.y, -V + m, V - m)); x = p.x; z = p.y; }
            /// <summary>y (dünya) yüksekliğindeki kişinin altındaki zemin (dünya).</summary>
            public float Floor(float x, float z, float y)
            { float g = MF; foreach (var c in cols) if (c.step && c.h > g && !c.Blocks(y - MUS_Y) && c.Contains(x, z, 0)) g = c.h; return g + MUS_Y; }
            public Exhibit Near(float x, float z)
            { Exhibit b = null; float bd = 0; foreach (var e in ex) { float d = Hypot(e.at.x - x, e.at.y - z) - e.r; if (d < bd) { bd = d; b = e; } } return b; }
            public bool AtExit(float x, float z) { var l = L(x, z); return Mathf.Abs(l.x) < 1.8f && l.y > V - 2.2f; }
            public void Tick(float dt, float px, float pz)
            {
                foreach (var w in walk)
                {
                    var t = w.path[w.k]; float dx = t.x - w.x, dz = t.y - w.z, d = Hypot(dx, dz);
                    if (d < .15f) { w.k = (w.k + 1) % w.path.Length; continue; }
                    dx /= d; dz /= d; float ax = px - w.x, az = pz - w.z; w.face = Mathf.Atan2(dx, dz);
                    if (Hypot(ax, az) < 1.2f && ax * dx + az * dz > 0) { w.p.Animate(0, 0); w.p.Place(w.x, MF + MUS_Y, w.z, w.face); continue; }   // önünde oyuncu varsa bekle
                    float s = Mathf.Min(d, w.sp * dt); w.x += dx * s; w.z += dz * s; w.ph += dt * w.sp * 4; w.p.Animate(w.ph, .5f); w.p.Place(w.x, MF + MUS_Y, w.z, w.face);
                }
            }
        }

        // ---------- kapılar ----------
        static List<MusDoor> musDoors;
        public static List<MusDoor> MusDoors
        {
            get
            {
                if (musDoors != null) return musDoors;
                musDoors = new List<MusDoor> {
                    new MusDoor { id = "british", name = "British Museum", cx = 32, cz = -352, fz = 1, v = 12.9f, y = 1.5f, wv = 12.1f, sy = 2.8f },
                    new MusDoor { id = "nhm", name = "Natural History Museum", cx = -544, cz = 160, fz = -1, v = 14.1f, y = .25f, wv = 13.2f, sy = 2.8f },
                    new MusDoor { id = "iwm", name = "Imperial War Museum", key = "xiwm", v = -3.7f, y = 1.75f, wv = -4.42f, sy = 2.8f },
                    new MusDoor { id = "horniman", name = "Horniman Museum", key = "xhorniman", u = -8, v = 8.8f, y = .25f, wv = 7.95f, sy = 3.75f },
                    new MusDoor { id = "kenwood", name = "Kenwood House", key = "xkenwood", v = -7.1f, y = 1.15f, wv = -7.92f, sy = 2.8f },
                    new MusDoor { id = "chiswick", name = "Chiswick House", key = "xchiswick", v = .5f, y = 4, wv = -.42f, sy = 2.8f },
                    new MusDoor { id = "ucl", name = "UCL · Wilkins Building", key = "xuol_ucl", v = -5.1f, y = 2.6f, wv = -5.95f, sy = 2.8f } };
                for (int k = musDoors.Count - 1; k >= 0; k--)
                {
                    var d = musDoors[k]; if (d.key == null) continue; bool ok = false;
                    foreach (var kv in LM) if (kv.Value == d.key)
                        {
                            ok = true; d.cx = kv.Key.Item1 * B + B / 2; d.cz = kv.Key.Item2 * B + B / 2; int c = System.Array.FindIndex(CAMPUS, q => q.key == d.key);
                            (d.fx, d.fz) = c >= 0 ? (CAMPUS[c].fx, CAMPUS[c].fz) : LandmarkFront(kv.Key.Item1, kv.Key.Item2);
                        }
                    if (!ok) musDoors.RemoveAt(k);
                }
                return musDoors;
            }
        }
        public static MusDoor NearMuseum(float x, float y, float z)
        {
            foreach (var d in MusDoors) { var p = d.At; if (Mathf.Abs(y - d.y) < .8f && Hypot(p.x - x, p.y - z) < 2.2f) return d; }
            return null;
        }
        /// <summary>Bloğa düşen müze kapılarının levhası.</summary>
        static void MuseumSigns(Ctx x)
        {
            foreach (var d in MusDoors)
            {
                if (Mathf.FloorToInt(d.cx / B) != x.i || Mathf.FloorToInt(d.cz / B) != x.j) continue;
                var R = new R4 { cx = d.cx, cz = d.cz, fx = d.fx, fz = d.fz };
                R.Sign(x, "OPEN · FREE ENTRY", C("#1f6b45"), Color.white, d.u, d.y + d.sy, d.wv + .08f, 1.7f, .38f);
            }
        }

        // ---------- kurulum ----------
        class Mu
        {
            public Museum M; public R4 R; public Ctx x; public Geo S = new Geo(), glass = new Geo(), glow = new Geo(), floor = new Geo();
            public float U => M.U; public float V => M.V; public float H => M.H;
            public Vector3 W(Vector3 q) { var p = R.P(q.x, q.z); return new Vector3(p.x, q.y, p.y); }
            const float UNDER = 1.4f;   // Geo.Box / Cyl alt yüz çizmez; bundan yüksekte duranlara alttan bakılabildiği için alt yüz eklenir
            public void Box(float u0, float y0, float v0, float u1, float y1, float v1, Color c) => Box(S, u0, y0, v0, u1, y1, v1, c);
            public void Box(Geo g, float u0, float y0, float v0, float u1, float y1, float v1, Color c)
            { R.Box(g, u0, y0, v0, u1, y1, v1, c); if (y0 > UNDER) Quad(W(new Vector3(u0, y0, v0)), W(new Vector3(u1, y0, v0)), W(new Vector3(u1, y0, v1)), W(new Vector3(u0, y0, v1)), Vector3.down, c, g); }
            public void BoxC(float u, float y0, float v, float w, float h, float d, Color c) => Box(S, u - w / 2, y0, v - d / 2, u + w / 2, y0 + h, v + d / 2, c);
            public void Cyl(float u, float y0, float v, float r, float h, Color c, int seg = 14, float top = -1) => Cyl(S, u, y0, v, r, h, c, seg, top);
            public void Cyl(Geo g, float u, float y0, float v, float r, float h, Color c, int seg = 14, float top = -1)
            {
                R.Cyl(g, u, y0, v, r, h, c, seg, top); if (y0 <= UNDER) return;
                Vector3 P(int k) { float t = k * 2 * Mathf.PI / seg; return W(new Vector3(u + Mathf.Cos(t) * r, y0, v + Mathf.Sin(t) * r)); }
                for (int k = 1; k < seg - 1; k++) Tri(P(0), P(k), P(k + 1), Vector3.down, c, g);
            }
            public void Ball(float u, float y, float v, float r, Color c)
            {
                var o = W(new Vector3(u, y, v)); int n = r < .1f ? 6 : 12, q = r < .1f ? 4 : 7;
                Vector3 N(float a, float t) => new Vector3(Mathf.Cos(a) * Mathf.Cos(t), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(t));
                for (int i = 0; i < q; i++) for (int k = 0; k < n; k++)
                    {
                        float a0 = (i / (float)q - .5f) * Mathf.PI, a1 = ((i + 1) / (float)q - .5f) * Mathf.PI, t0 = k * 2 * Mathf.PI / n, t1 = (k + 1) * 2 * Mathf.PI / n; var m = N((a0 + a1) / 2, (t0 + t1) / 2);
                        if (i == 0) Tri(o + N(a0, t0) * r, o + N(a1, t0) * r, o + N(a1, t1) * r, m, c); else if (i == q - 1) Tri(o + N(a0, t0) * r, o + N(a0, t1) * r, o + N(a1, t0) * r, m, c);
                        else Quad(o + N(a0, t0) * r, o + N(a0, t1) * r, o + N(a1, t1) * r, o + N(a1, t0) * r, m, c);
                    }
            }
            /// <summary>İki uç arasında konik boru (yerel u, y, v); seg = 4 çubuk.</summary>
            public void Tube(float u0, float y0, float v0, float u1, float y1, float v1, float r0, float r1, Color c, int seg = 8)
            {
                Vector3 a = W(new Vector3(u0, y0, v0)), b = W(new Vector3(u1, y1, v1)), d = (b - a).normalized, p = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized, q = Vector3.Cross(p, d);
                Vector3 N(int k) { float t = (k + .5f) * 2 * Mathf.PI / seg; return p * Mathf.Cos(t) + q * Mathf.Sin(t); }
                for (int k = 0; k < seg; k++)
                {
                    Vector3 n0 = N(k), n1 = N(k + 1); Quad(a + n0 * r0, b + n0 * r1, b + n1 * r1, a + n1 * r0, (n0 + n1).normalized, c);
                    if (r0 > .12f) Tri(a, a + n0 * r0, a + n1 * r0, -d, c); if (r1 > .12f) Tri(b, b + n0 * r1, b + n1 * r1, d, c);
                }
            }
            /// <summary>Yönü n'ye bakan dörtgen (dünya koordinatı; sıra kendiliğinden düzeltilir).</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col, Geo g = null)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) (b, d) = (d, b);
                (g ?? S).Quad(a, b, c, d, n, 0, 0, col);
            }
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Color col, Geo g = null) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) (b, c) = (c, b); (g ?? S).Tri(a, b, c, col); }
            /// <summary>Duvar yüzeyinde kutu. side 0 arka (-V), 1 sol (-U), 2 sağ (+U), 3 kapı duvarı (+V); a duvar boyunca, d duvardan içeri.</summary>
            public void Wall(int side, float a0, float y0, float a1, float y1, float d0, float d1, Color c, Geo g = null)
            {
                g ??= S;
                if (side == 0) Box(g, a0, y0, -V + d0, a1, y1, -V + d1, c); else if (side == 3) Box(g, a0, y0, V - d1, a1, y1, V - d0, c);
                else if (side == 1) Box(g, -U + d0, y0, a0, -U + d1, y1, a1, c); else Box(g, U - d1, y0, a0, U - d0, y1, a1, c);
            }
            public void Sign(string t, Color bg, Color fg, float u, float y, float v, float w, float h, int side = 0)
            {   // side: hangi duvardaysa oradan içeri bakar
                var p = R.P(u, v); var n = side == 0 ? new Vector2(R.fx, R.fz) : side == 3 ? new Vector2(-R.fx, -R.fz) : side == 1 ? new Vector2(R.fz, -R.fx) : new Vector2(-R.fz, R.fx);
                AsfaltSehir.Sign.Make(x.go, t, bg, fg, p.x, y + MUS_Y, p.y, Mathf.Atan2(n.x, n.y), w, h, Metro.UL);
            }
            public void Ex(float u, float v, float r, string name, string info) => M.ex.Add(new Exhibit { at = R.P(u, v), r = r, name = name, info = info });
            public void Solid(float u, float v, float w, float d, float h) => R.Col(x, u - w / 2, v - d / 2, u + w / 2, v + d / 2, h);

            /// <summary>Oda kabuğu: iki renkli döşeme, duvarlar, süpürgelik, korniş, tavan, kapı.</summary>
            public void Room(float u, float v, float h, Color f1, Color f2, Color wall, Color trim, Color ceil, bool roof = true, float tile = 2)
            {
                M.U = u; M.V = v; M.H = h;
                int nu = Mathf.CeilToInt(2 * u / tile), nv = Mathf.CeilToInt(2 * v / tile); float tu = 2 * u / nu, tv = 2 * v / nv;
                for (int a = 0; a < nu; a++) for (int b = 0; b < nv; b++)
                    { float u0 = -u + a * tu, v0 = -v + b * tv; Quad(W(new Vector3(u0, MF, v0)), W(new Vector3(u0 + tu, MF, v0)), W(new Vector3(u0 + tu, MF, v0 + tv)), W(new Vector3(u0, MF, v0 + tv)), Vector3.up, (a + b) % 2 == 0 ? f1 : f2, floor); }
                for (int s = 0; s < 4; s++)
                {
                    float L = s == 0 || s == 3 ? u + .4f : v + .4f;
                    Wall(s, -L, 0, L, h, -.4f, 0, wall); Wall(s, -L, MF, L, MF + .35f, 0, .08f, trim); Wall(s, -L, h - .5f, L, h, 0, .18f, trim); Wall(s, -L, h - .8f, L, h - .65f, 0, .1f, trim);
                }
                if (roof) Box(-u, h, -v, u, h + .3f, v, ceil);
                // kapı: söve, iki kanat, çıkış tabelası
                Color wood = C("#5a3a22"); Wall(3, -1.6f, MF, 1.6f, 4, 0, .16f, trim); foreach (int k in new[] { -1, 1 }) { Wall(3, k > 0 ? .04f : -1.3f, MF, k > 0 ? 1.3f : -.04f, 3.7f, .16f, .22f, wood); Wall(3, k * .3f - .05f, 1.3f, k * .3f + .05f, 1.7f, .22f, .3f, C("#c9a227")); }
                Sign("WAY OUT", C("#1f6b45"), Color.white, 0, 4.4f, V - .2f, 1.8f, .5f, 3);
            }
            public void Pilasters(int side, float a0, float a1, int n, float w, float d, Color c, Color cap)
            {
                for (int k = 0; k < n; k++)
                {
                    float a = a0 + (a1 - a0) * k / Mathf.Max(1, n - 1); Wall(side, a - w / 2, MF, a + w / 2, H - .8f, 0, d, c); Wall(side, a - w / 2 - .1f, MF, a + w / 2 + .1f, MF + .6f, 0, d + .1f, cap); Wall(side, a - w / 2 - .12f, H - 1.3f, a + w / 2 + .12f, H - .8f, 0, d + .12f, cap);
                }
            }
            /// <summary>u ekseninde kemerli, v boyunca uzanan tonoz; y0 başlangıç, r yarıçap (= U), ribs: kuşak rengi.</summary>
            public void Vault(float y0, float rise, Color c, Color rib, int n = 12, float every = 3)
            {
                for (int k = 0; k < n; k++)
                {
                    float a = Mathf.PI * k / n, b = Mathf.PI * (k + 1) / n, m = (a + b) / 2; Vector3 Pt(float t, float v, float q = 0) => W(new Vector3(-Mathf.Cos(t) * (U - q), y0 + Mathf.Sin(t) * (rise - q), v));
                    var nn = W(new Vector3(0, 0, 0)) - W(new Vector3(-Mathf.Cos(m), Mathf.Sin(m), 0)); nn = nn.normalized;
                    Quad(Pt(a, -V), Pt(b, -V), Pt(b, V), Pt(a, V), nn, c);
                    for (float v = -V + every; v < V - .5f; v += every) Quad(Pt(a, v - .2f, .12f), Pt(b, v - .2f, .12f), Pt(b, v + .2f, .12f), Pt(a, v + .2f, .12f), nn, rib);
                    foreach (int s in new[] { -1, 1 }) Tri(W(new Vector3(0, y0, s * V)), Pt(a, s * V), Pt(b, s * V), W(new Vector3(0, 0, -s)) - W(Vector3.zero), Color.Lerp(c, rib, .3f));
                }
            }
            /// <summary>İçten görünen kubbe.</summary>
            public void InDome(float u, float v, float y0, float r, float rise, Color c1, Color c2, int seg = 16, int rings = 6)
            {
                for (int k = 0; k < rings; k++) for (int s = 0; s < seg; s++)
                    {
                        float a0 = k * Mathf.PI / 2 / rings, a1 = (k + 1) * Mathf.PI / 2 / rings, t0 = s * 2 * Mathf.PI / seg, t1 = (s + 1) * 2 * Mathf.PI / seg, tm = (t0 + t1) / 2, am = (a0 + a1) / 2;
                        Vector3 Pt(float a, float t) => W(new Vector3(u + Mathf.Cos(t) * r * Mathf.Cos(a), y0 + rise * Mathf.Sin(a), v + Mathf.Sin(t) * r * Mathf.Cos(a)));
                        var n = W(Vector3.zero) - W(new Vector3(Mathf.Cos(tm) * Mathf.Cos(am), Mathf.Sin(am), Mathf.Sin(tm) * Mathf.Cos(am)));
                        Quad(Pt(a0, t0), Pt(a0, t1), Pt(a1, t1), Pt(a1, t0), n.normalized, (k + s) % 2 == 0 ? c1 : c2);
                    }
            }
            /// <summary>Camlı vitrin; içine konacakların taban yüksekliğini döndürür.</summary>
            public float Case(float u, float v, float w, float d, float h, Color c, float b = .9f)
            {
                BoxC(u, MF, v, w, b, d, c); BoxC(u, MF + b, v, w - .1f, .04f, d - .1f, C("#e9e4d6")); R.Box(glass, u - w / 2 + .04f, MF + b, v - d / 2 + .04f, u + w / 2 - .04f, MF + h, v + d / 2 - .04f, Color.white);
                foreach (int a in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) BoxC(u + a * (w / 2 - .04f), MF + b, v + e * (d / 2 - .04f), .06f, h - b, .06f, C("#3a3530"));
                BoxC(u, MF + h, v, w, .08f, d, C("#3a3530")); Solid(u, v, w, d, MF + h); return MF + b + .04f;
            }
            public void Plinth(float u, float v, float w, float h, Color c) { BoxC(u, MF, v, w, h, w, c); BoxC(u, MF + h - .12f, v, w + .14f, .12f, w + .14f, c); BoxC(u, MF, v, w + .14f, .18f, w + .14f, c); Solid(u, v, w + .14f, w + .14f, 4); }
            /// <summary>Ayakta mermer heykel (kaidesiz), y0 taban, s ölçek.</summary>
            public void Statue(float u, float y0, float v, float s, Color c, int pose = 0)
            {
                Cyl(u, y0, v, .34f * s, 1.05f * s, c, 10, .7f); Cyl(u, y0 + 1.05f * s, v, .25f * s, .55f * s, c, 10, 1.25f); Tube(u - .3f * s, y0 + 1.6f * s, v, u + .3f * s, y0 + 1.6f * s, v, .1f * s, .1f * s, c);
                Cyl(u, y0 + 1.62f * s, v, .08f * s, .14f * s, c, 8); Ball(u, y0 + 1.9f * s, v, .17f * s, c);
                if (pose == 1) { Tube(u + .3f * s, y0 + 1.58f * s, v, u + .55f * s, y0 + 2.15f * s, v + .1f * s, .07f * s, .05f * s, c); Tube(u + .55f * s, y0 + 1.4f * s, v + .1f * s, u + .55f * s, y0 + 2.9f * s, v + .1f * s, .025f * s, .02f * s, c, 5); }
                else Tube(u + .3f * s, y0 + 1.58f * s, v, u + .36f * s, y0 + .95f * s, v + .12f * s, .07f * s, .05f * s, c);
                Tube(u - .3f * s, y0 + 1.58f * s, v, u - .2f * s, y0 + 1.15f * s, v + .3f * s, .07f * s, .05f * s, c);
            }
            public void Bust(float u, float v, float h, Color c, Color pl) { Plinth(u, v, .55f, h, pl); float y = MF + h; Cyl(u, y, v, .14f, .14f, c, 8); Cyl(u, y + .12f, v, .3f, .3f, c, 10, .5f); Ball(u, y + .62f, v, .19f, c); Tube(u, y + .6f, v + .17f, u, y + .55f, v + .23f, .035f, .03f, c, 5); }
            /// <summary>Duvarda çerçeveli resim. kind 0 portre, 1 manzara, 2 gemi, 3 iç mekânda gitarcı.</summary>
            public void Paint(int side, float a, float y, float w, float h, int kind, int seed)
            {
                float T(int k) { float q = Mathf.Sin(seed * 12.99f + k * 78.23f) * 43758.55f; return q - Mathf.Floor(q); }
                Color gold = C("#b8923a"), gold2 = C("#8d6c24"); Wall(side, a - w / 2 - .22f, y - .22f, a + w / 2 + .22f, y + h + .22f, 0, .1f, gold2); Wall(side, a - w / 2 - .16f, y - .16f, a + w / 2 + .16f, y + h + .16f, .1f, .16f, gold);
                float d = .165f; void B(float x0, float y0, float x1, float y1, Color c) { Wall(side, a - w / 2 + x0 * w, y + y0 * h, a - w / 2 + x1 * w, y + y1 * h, .1f, d, c); d += .003f; }
                if (kind == 0 || kind == 3)
                {
                    Color bg = Color.HSVToRGB(.07f + .06f * T(1), .45f, .16f + .12f * T(2)), coat = Color.HSVToRGB(T(3), .5f, .3f + .3f * T(4)), skin = C("#d9a981");
                    B(0, 0, 1, 1, bg); B(.55f, .1f, 1, 1, bg * 1.25f); if (kind == 3) { B(.62f, .5f, .92f, .88f, C("#8fa8a0")); B(.65f, .53f, .89f, .7f, C("#6b7d4a")); }
                    B(.22f, 0, .78f, .36f, coat); B(.3f, .3f, .7f, .46f, coat); B(.38f, .4f, .62f, .5f, C("#efe6d2")); B(.4f, .47f, .6f, .74f, skin); B(.36f, .68f, .64f, .82f, T(5) > .5f ? C("#e8e0cc") : C("#4a2f1c")); B(.36f, .52f, .41f, .72f, C("#4a2f1c")); B(.59f, .52f, .64f, .72f, C("#4a2f1c"));
                    B(.44f, .62f, .48f, .645f, C("#2a1a10")); B(.52f, .62f, .56f, .645f, C("#2a1a10")); B(.46f, .53f, .54f, .55f, C("#a5523c"));
                    if (kind == 3) { B(.2f, .16f, .52f, .34f, C("#c98a3a")); B(.5f, .22f, .9f, .28f, C("#6b4422")); B(.31f, .22f, .39f, .28f, C("#2a1a10")); }
                }
                else
                {
                    Color sky = Color.Lerp(C("#9fbccb"), C("#d9b98a"), T(1)); B(0, 0, 1, 1, sky); B(.1f + .3f * T(2), .72f, .5f + .3f * T(2), .84f, Color.Lerp(sky, Color.white, .55f)); B(.55f, .6f, .95f, .7f, Color.Lerp(sky, Color.white, .4f));
                    if (kind == 1) { B(0, 0, 1, .42f, C("#5d6f3a")); B(.4f, .36f, 1, .5f, C("#6f8a5a")); B(0, .1f, .26f, .75f, C("#3a4a24")); B(.08f, 0, .13f, .3f, C("#3a2a1a")); B(.3f, .12f, .8f, .2f, C("#8fb0b8")); B(.55f, .22f, .63f, .29f, C("#8a5a3a")); B(.72f, .4f, .8f, .52f, C("#cbbd9f")); }
                    else { B(0, 0, 1, .36f, C("#4d6b74")); for (int k = 0; k < 4; k++) B(.1f + k * .22f, .08f + .06f * (k % 2), .24f + k * .22f, .1f + .06f * (k % 2), C("#9fb9bd")); B(.3f, .28f, .7f, .38f, C("#3a2618")); foreach (float m in new[] { .38f, .5f, .62f }) { B(m - .005f, .36f, m + .005f, .84f, C("#3a2618")); B(m - .05f, .44f, m + .04f, .58f, C("#efe6d2")); B(m - .04f, .61f, m + .03f, .74f, C("#efe6d2")); } }
                }
            }
            public void Books(int side, float a0, float a1, float y0, float y1, Color wood)
            {
                Wall(side, a0, y0, a1, y1, 0, .08f, wood); Color[] bc = { C("#7a2f2a"), C("#2f4a3a"), C("#3a3f63"), C("#8a6a35"), C("#5a3a22"), C("#a08a5a") }; int k = 0;
                for (float y = y0; y < y1 - .5f; y += .62f)
                {
                    Wall(side, a0, y, a1, y + .07f, .08f, .5f, wood);
                    for (float a = a0 + .1f; a < a1 - .34f; a += .32f) { k++; float h = .36f + (k * 7 % 5) * .03f; Wall(side, a, y + .07f, a + .29f, y + .07f + h, .08f, .4f, bc[(k * 5 + (int)(y * 3)) % 6]); }
                }
                for (float a = a0; a <= a1 + .01f; a += (a1 - a0) / Mathf.Max(1, Mathf.Round((a1 - a0) / 2.6f))) Wall(side, a - .06f, y0, a + .06f, y1, 0, .54f, wood); Wall(side, a0 - .1f, y1, a1 + .1f, y1 + .2f, 0, .6f, wood);
                float L = (a0 + a1) / 2, len = a1 - a0 + .2f; if (side == 0) Solid(L, -V + .3f, len, .6f, 6); else if (side == 1) Solid(-U + .3f, L, .6f, len, 6); else if (side == 2) Solid(U - .3f, L, .6f, len, 6); else Solid(L, V - .3f, len, .6f, 6);
            }
            public void Bench(float u, float v, bool alongV) { float w = alongV ? .6f : 2, d = alongV ? 2 : .6f; BoxC(u, MF + .35f, v, w, .12f, d, C("#6b4a2e")); BoxC(u, MF, v, w * .8f, .35f, d * .8f, C("#2f2a26")); Solid(u, v, w, d, MF + .47f); }
            public void Chandelier(float u, float y, float v, float r)
            {
                Tube(u, y, v, u, H, v, .03f, .03f, C("#b8923a"), 5); Cyl(u, y - .3f, v, .12f, .5f, C("#b8923a"), 8);
                for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4, cu = u + Mathf.Cos(a) * r, cv = v + Mathf.Sin(a) * r; Tube(u, y - .1f, v, cu, y - .25f, cv, .03f, .025f, C("#b8923a"), 5); Cyl(glow, cu, y - .22f, cv, .06f, .26f, C("#fff0c4"), 6, .3f); }
            }
            static readonly int[] SH = { 0x3b6ea5, 0xb5483a, 0x4b8b5a, 0xd9a441, 0x6b5a8e, 0xe8e2d4, 0x2f3a44 }, SK = { 0xe0ac7e, 0x8d5a3a, 0xf0c8a0, 0x5c3a26 }, HR = { 0x2a1a10, 0x6b4422, 0xc9a25a, 0x111111, 0x8a8a8a };
            int np;
            Person Man() { int k = np++ + M.door.name.Length; var p = Person.Make(x.go, SH[k % 7], 0x2f3440 + (k % 3) * 0x101008, SK[k * 3 % 4], HR[k * 2 % 5], true); return p; }
            /// <summary>Duran ziyaretçi; (tu, tv)'ye bakar.</summary>
            public void Guest(float u, float v, float tu, float tv) { var p = Man(); var a = R.P(u, v); var b = R.P(tu, tv); p.Place(a.x, MF + MUS_Y, a.y, Mathf.Atan2(b.x - a.x, b.y - a.y)); Person.RotX(p.armL, -.15f); R.Post(x, u, v, .32f, 2.2f); }
            public void Loop(int start, float sp, params (float u, float v)[] pts)
            {
                var w = new Walker { p = Man(), sp = sp, path = new Vector2[pts.Length], k = (start + 1) % pts.Length }; for (int k = 0; k < pts.Length; k++) w.path[k] = R.P(pts[k].u, pts[k].v);
                w.x = w.path[start].x; w.z = w.path[start].y; M.walk.Add(w);
            }
            public void Lamp(float u, float y, float v, float range, float k, string col)
            {
                var o = new GameObject("lamba"); o.transform.SetParent(x.go, false); var p = R.P(u, v); o.transform.localPosition = Ct.W(p.x, y, p.y); var l = o.AddComponent<Light>();
                l.type = LightType.Point; l.range = range; l.intensity = k; l.color = Ct.Hex(col); l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.cullingMask = (1 << Metro.UL) | (1 << Metro.BOTH);
            }
        }

        /// <summary>İç mekânı kur (girişte çağrılır).</summary>
        public static Museum BuildMuseum(MusDoor d)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var M = new Museum { door = d, go = new GameObject("Müze içi: " + d.name), cx = d.cx, cz = d.cz, fx = d.fx, fz = d.fz };
            M.go.transform.position = new Vector3(0, MUS_Y, 0);
            var m = new Mu { M = M, R = new R4 { cx = d.cx, cz = d.cz, fx = d.fx, fz = d.fz } }; m.x = new Ctx { cols = M.cols, go = M.go.transform, S = m.S };
            switch (d.id)
            {
                case "british": InBritish(m); break; case "nhm": InNhm(m); break; case "iwm": InIwm(m); break; case "horniman": InHorniman(m); break;
                case "kenwood": InKenwood(m); break; case "chiswick": InChiswick(m); break; default: InUcl(m); break;
            }
            var t = M.go.transform; m.S.ToObject("ic", t, CityAssets.Plain, false); m.glow.ToObject("isik", t, musGlow ??= new Material(Shader.Find("AsfaltSehir/CityUnlit")), false);
            m.glass.ToObject("cam", t, musGlass ??= new Material(Shader.Find("AsfaltSehir/CityLitAlpha")) { color = new Color(.8f, .93f, 1, .16f) }, false);
            // yumuşak tek yönlü ışık: yüzeyler birbirinden ayrılsın (gölgesiz)
            var lo = new GameObject("dolgu"); lo.transform.SetParent(t, false); lo.transform.rotation = Quaternion.Euler(52, 35 + Mathf.Atan2(d.fx, d.fz) * Mathf.Rad2Deg, 0); var li = lo.AddComponent<Light>();
            li.type = LightType.Directional; li.intensity = .36f; li.color = Ct.Hex(0xfff4e2); li.shadows = LightShadows.None; li.cullingMask = (1 << Metro.UL) | (1 << Metro.BOTH);
            // cilalı zemin: mermer/taş ya da parke; düzlemsel yansıma (PlanarReflection) bu yükseklikte çizilir
            bool parke = d.id == "horniman" || d.id == "kenwood"; ref var fm = ref (parke ? ref musWood : ref musStone); if (!fm) { fm = CityAssets.Mat(Color.white); fm.SetFloat("_Planar", parke ? PlanarReflection.WOOD : PlanarReflection.MARBLE); }
            m.floor.ToObject("zemin", t, fm, false); PlanarReflection.Room(MUS_Y + MF);
            foreach (var o in M.go.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = Metro.UL;
            Debug.Log($"[AsfaltSehir] müze: {d.name} kuruldu, {M.cols.Count} çarpışma, {M.ex.Count} eser, {sw.ElapsedMilliseconds} ms");
            return M;
        }
        static Material musGlow, musGlass, musStone, musWood;
        /// <summary>Yok et (mesh'ler dahil).</summary>
        public static void DropMuseum(Museum M)
        {
            PlanarReflection.Room(float.NaN); if (M == null || !M.go) return;
            foreach (string n in new[] { "ic", "isik", "cam", "zemin" }) { var c = M.go.transform.Find(n); if (c) Destroy(c.GetComponent<MeshFilter>().sharedMesh); }
            Destroy(M.go);
        }

        // ---------- British Museum: Great Court ----------
        static void InBritish(Mu m)
        {
            Color st = C("#e9e4d6"), st2 = C("#cfc7b2"), dk = C("#3a3a3c"), gran = C("#6b625c"), gold = C("#d0a43a"), basalt = C("#4a4744");
            m.Room(20, 17, 12, C("#ece7da"), C("#ddd6c4"), st, st2, st, false);
            // cam çatı: gökyüzü panosu ve üçgen kafes
            m.Box(m.glow, -20.4f, 12.1f, -17.4f, 20.4f, 12.3f, 17.4f, C("#cfe6f5"));
            for (float u = -20; u <= 20; u += 2.5f) { m.Tube(u, 12, -17, u, 12, 17, .07f, .07f, Color.white, 4); m.Tube(u, 12, -17, u + 2.5f, 12, -8.5f, .05f, .05f, Color.white, 4); m.Tube(u + 2.5f, 12, -8.5f, u, 12, 0, .05f, .05f, Color.white, 4); m.Tube(u, 12, 0, u + 2.5f, 12, 8.5f, .05f, .05f, Color.white, 4); m.Tube(u + 2.5f, 12, 8.5f, u, 12, 17, .05f, .05f, Color.white, 4); }
            for (float v = -14; v < 17; v += 3.5f) m.Tube(-20, 12, v, 20, 12, v, .06f, .06f, Color.white, 4);
            // yuvarlak okuma salonu
            m.Cyl(0, MF, -3, 6.6f, 9.6f, st, 28); m.Cyl(0, MF, -3, 6.8f, .6f, st2, 28); m.Cyl(0, 8.6f, -3, 6.9f, .5f, st2, 28); m.Cyl(0, 9.85f, -3, 7, .4f, st2, 28); m.Cyl(0, 10.2f, -3, 6.2f, 1.7f, st, 28, .8f); m.R.Post(m.x, 0, -3, 6.8f, 12);
            for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6 + .26f, cu = Mathf.Cos(a) * 6.56f, cv = -3 + Mathf.Sin(a) * 6.56f; m.Tube(cu, 5.2f, cv, cu, 7.8f, cv, .5f, .5f, dk, 6); }
            m.Sign("THE GREAT COURT", st2, C("#3a342a"), 0, 3.3f, 3.85f, 5, .7f); m.Ex(0, 3.6f, 2.2f, "Okuma Salonu", "Yuvarlak Okuma Salonu 1857'de açıldı. Karl Marx, Kapital'in büyük bölümünü burada araştırdı.");
            for (int s = 1; s <= 2; s++) m.Pilasters(s, -14, 14, 6, 1.1f, .4f, st, st2); m.Pilasters(0, -17, 17, 6, 1.1f, .4f, st, st2);
            // Rosetta Taşı
            { float y = m.Case(-7.5f, 10, 1.9f, 1.2f, 2.8f, dk, .5f); m.BoxC(-7.5f, y, 10, 1.1f, 1.45f, .34f, basalt); m.BoxC(-7.7f, y + 1.45f, 10, .7f, .16f, .34f, basalt); for (int k = 0; k < 13; k++) m.BoxC(-7.5f + (k % 3) * .02f, y + .12f + k * .1f, 10.18f, .95f - (k % 4) * .06f, .03f, .012f, k < 5 ? C("#8d8678") : k < 9 ? C("#a39b8a") : C("#b8b09c")); m.Ex(-7.5f, 10, 2.5f, "Rosetta Taşı", "MÖ 196. Aynı metin üç yazıyla kazınmış: hiyeroglif, demotik, Yunanca. Champollion hiyeroglifi bununla çözdü."); }
            // II. Ramses büstü
            m.Plinth(7.5f, 10, 1.9f, 1.1f, st2); { float y = MF + 1.1f; m.BoxC(7.5f, y, 10, 1.9f, .9f, 1, gran); m.Cyl(7.5f, y + .85f, 10, .62f, .5f, gran, 10, .7f); m.Cyl(7.5f, y + 1.25f, 9.9f, .75f, .95f, gran, 10, .75f); m.Ball(7.5f, y + 1.75f, 10.15f, .5f, C("#a08474")); m.Cyl(7.5f, y + 2.15f, 10, .5f, .5f, gran, 10, .85f); m.Tube(7.5f, y + 1.35f, 10.5f, 7.5f, y + 1, 10.5f, .1f, .13f, gran, 6); m.Ex(7.5f, 10, 2.6f, "II. Ramses", "MÖ 1250 civarı, 7 ton granit. Shelley'nin 'Ozymandias' şiirine ilham verdi."); }
            // Hoa Hakananai'a
            m.Plinth(-14, 2, 1.6f, .5f, dk); { float y = MF + .5f; m.BoxC(-14, y, 2, 1.1f, 1.4f, .7f, basalt); m.BoxC(-14, y + 1.35f, 2, .85f, 1.25f, .75f, basalt); m.BoxC(-14, y + 2.1f, 2.35f, .95f, .2f, .25f, basalt); m.BoxC(-14, y + 1.75f, 2.42f, .24f, .5f, .2f, basalt); m.BoxC(-14, y + 1.52f, 2.4f, .45f, .09f, .1f, C("#33302e")); m.Ex(-14, 2, 2.3f, "Hoa Hakananai'a", "Paskalya Adası'ndan bir moai heykeli, 1000-1200 arası. Adı 'kayıp dost' demek."); }
            // mumya
            { float y = m.Case(14, 2, 1.5f, 2.9f, 2, dk, .7f); m.BoxC(14, y, 2, .75f, .35f, 1.7f, gold); m.BoxC(14, y, .95f, .55f, .3f, .5f, gold); m.Ball(14, y + .3f, 3.05f, .3f, gold); for (int k = 0; k < 6; k++) m.BoxC(14, y + .35f, 1.2f + k * .28f, .76f, .02f, .1f, k % 2 == 0 ? C("#2a5c8a") : C("#a5382e")); m.Ex(14, 2, 2.6f, "Mısır mumyası", "Altın kaplı tabut. Müzede 120'den fazla insan mumyası var."); }
            // Knidos aslanı
            m.BoxC(-13, MF, -10, 3.4f, .9f, 1.7f, st2); m.Solid(-13, -10, 3.4f, 1.7f, 3); m.Tube(-14.1f, 1.8f, -10, -12.1f, 1.95f, -10, .55f, .62f, st, 10); m.Ball(-11.7f, 2.5f, -10, .6f, st); m.Tube(-11.4f, 2.4f, -10, -11, 2.3f, -10, .32f, .25f, st, 8); foreach (int s in new[] { -1, 1 }) { m.Tube(-12.2f, 1.4f, -10 + s * .45f, -11, 1.3f, -10 + s * .45f, .2f, .17f, st); m.Tube(-14, 1.5f, -10 + s * .5f, -13.2f, 1.3f, -10 + s * .6f, .32f, .18f, st); }
            m.Ex(-13, -10, 2.9f, "Knidos Aslanı", "Bugünkü Datça'daki Knidos'tan, 6 tonluk mermer aslan. MÖ 2. yüzyıl.");
            // Parthenon frizi: arka duvarda atlılar
            for (int k = 0; k < 5; k++)
            {
                float a = -13.6f + k * 6.8f; m.Wall(0, a - 2.4f, 2, a + 2.4f, 3.9f, 0, .12f, st2);
                for (int q = 0; q < 2; q++) { float b = a - 1.3f + q * 2.3f; m.Wall(0, b - .65f, 2.6f, b + .55f, 3.05f, .12f, .26f, st); m.Wall(0, b + .4f, 2.9f, b + .7f, 3.5f, .12f, .26f, st); m.Wall(0, b + .6f, 3.3f, b + .95f, 3.5f, .12f, .26f, st); foreach (float l in new[] { -.6f, -.35f, .2f, .42f }) m.Wall(0, b + l, 2.1f, b + l + .1f, 2.65f, .12f, .22f, st); m.Wall(0, b - .2f, 3.05f, b + .1f, 3.55f, .12f, .28f, st); m.Wall(0, b - .15f, 3.55f, b + .07f, 3.78f, .12f, .28f, st); }
            }
            m.Ex(0, -16, 3.2f, "Parthenon heykelleri", "MÖ 5. yüzyıl, Atina. Yunanistan geri istiyor; tartışma 200 yıldır sürüyor.");
            // kanatlı boğalar
            foreach (int s in new[] { -1, 1 }) { float u = 13 + (s > 0 ? 3.2f : -1.2f), v = -11; m.BoxC(u, MF, v, 1.3f, .4f, 2.6f, dk); m.BoxC(u, 1.7f, v, .9f, 1.3f, 2.2f, C("#c9b48c")); foreach (float q in new[] { -.9f, -.3f, .4f, .9f }) m.BoxC(u, .65f, v + q, .7f, 1.1f, .3f, C("#c9b48c")); m.BoxC(u + s * .1f, 2.4f, v - .2f, 1.05f, 1.3f, 1.4f, C("#b8a27a")); m.BoxC(u, 2.9f, v + .95f, .75f, 1.1f, .7f, C("#c9b48c")); m.BoxC(u, 2.7f, v + 1.3f, .5f, .7f, .25f, C("#a08a62")); m.Cyl(u, 4, v + .95f, .4f, .5f, C("#c9b48c"), 8); m.Solid(u, v, 1.3f, 2.9f, 5); }
            m.Ex(14, -10, 3, "Asur kanatlı boğaları", "Lamassu: insan başlı koruyucu ruhlar. Kral II. Sargon'un sarayından, MÖ 710.");
            m.Bench(-3, 13, false); m.Bench(3, 13, false);
            m.Guest(-7.2f, 12.2f, -7.5f, 10); m.Guest(6.6f, 12.4f, 7.5f, 10); m.Guest(12.4f, 4.2f, 14, 2); m.Guest(2, -14.2f, 2, -17);
            var lp = new[] { (-10.5f, 6.5f), (10.5f, 6.5f), (9.5f, -7.5f), (6, -12.6f), (-6, -12.6f), (-9.6f, -7.5f) }; m.Loop(0, 1.2f, lp); m.Loop(2, 1, lp); m.Loop(4, 1.35f, lp);
            m.Lamp(0, 9, 11, 22, .5f, "#fff6e6");
        }

        // ---------- Natural History Museum: Hintze Hall ----------
        static void InNhm(Mu m)
        {
            Color tc = C("#c9a57e"), bl = C("#8b96a3"), tc2 = C("#b08a62"), bone = C("#ece3cc"), dk = C("#3a2e26"), wood = C("#6b4a2e");
            m.Room(14, 20, 11, C("#cbb999"), C("#b9a581"), tc, tc2, tc, false); m.Vault(11, 6, C("#d9c49a"), tc2, 14, 4);
            for (int s = 1; s <= 2; s++)
            {
                m.Pilasters(s, -16, 16, 9, .9f, .6f, tc2, bl);
                for (int k = 0; k < 8; k++) { float a = -14 + k * 4; m.Wall(s, a - 1.3f, MF, a + 1.3f, 3.6f, 0, .1f, dk); m.Wall(s, a - .9f, 3.6f, a + .9f, 4.3f, 0, .1f, dk); m.Wall(s, a - 1.5f, 5.3f, a + 1.5f, 5.6f, 0, .5f, bl); m.Wall(s, a - 1.1f, 6.2f, a + 1.1f, 8.6f, 0, .1f, C("#6f8290")); m.Wall(s, a - .06f, 6.2f, a + .06f, 8.6f, .1f, .16f, tc2); }
                m.Wall(s, -20, 5, 20, 5.2f, 0, .7f, tc2);
            }
            // tonozda bitki panoları
            for (int k = 0; k < 9; k++) foreach (int s in new[] { -1, 1 }) for (int q = 0; q < 3; q++) { float a = Mathf.PI * (.18f + q * .11f), u = s * Mathf.Cos(a) * 13.6f, y = 11 + Mathf.Sin(a) * 5.7f; m.BoxC(u, y - .1f, -16 + k * 4, .9f, .08f, 1.3f, (k + q) % 2 == 0 ? C("#4f7a4a") : C("#a5382e")); }
            // Hope: mavi balina iskeleti
            float yy = 8.6f; Vector3 Sp(float t) => new Vector3(0, yy + Mathf.Sin(t * Mathf.PI) * 1.1f - t * 1.2f, -10 + t * 20);
            for (int k = 0; k < 40; k++) { float t = k / 40f; var a = Sp(t); var b = Sp((k + .8f) / 40f); float r = .3f - Mathf.Abs(t - .62f) * .3f; m.Tube(a.x, a.y, a.z, b.x, b.y, b.z, r, r, bone, 6); m.Tube(a.x, a.y, a.z, a.x, a.y + r + .45f * (1 - Mathf.Abs(t - .5f)), a.z - .1f, .06f, .04f, bone, 4); if (t < .5f) foreach (int s in new[] { -1, 1 }) m.Tube(0, a.y, a.z, s * (.35f + t), a.y, a.z, .06f, .04f, bone, 4); }
            for (int k = 0; k < 14; k++) { float t = .52f + k * .022f; var a = Sp(t); float w = 1.75f - Mathf.Abs(k - 5) * .1f, h = 2.7f - Mathf.Abs(k - 5) * .14f; foreach (int s in new[] { -1, 1 }) for (int q = 0; q < 6; q++) { float p0 = q * .42f, p1 = (q + 1) * .42f; m.Tube(s * Mathf.Sin(p0) * w, a.y - (1 - Mathf.Cos(p0)) * h * .55f, a.z - q * .06f, s * Mathf.Sin(p1) * w, a.y - (1 - Mathf.Cos(p1)) * h * .55f, a.z - (q + 1) * .06f, .07f, .06f, bone, 4); } }
            { var h0 = Sp(.84f); foreach (int s in new[] { -1, 1 }) { for (int q = 0; q < 8; q++) { float p0 = q / 8f, p1 = (q + 1) / 8f; m.Tube(s * (.5f + 1.05f * Mathf.Sin(p0 * 2.7f)), h0.y - 1.5f + p0 * .3f, h0.z - .2f + p0 * 5.6f, s * (.5f + 1.05f * Mathf.Sin(p1 * 2.7f)), h0.y - 1.5f + p1 * .3f, h0.z - .2f + p1 * 5.6f, .15f, .13f, bone, 6); } m.Tube(s * .75f, h0.y - .1f, h0.z, s * .12f, h0.y - .75f, h0.z + 5.2f, .32f, .08f, bone, 6); m.Tube(s * 1.5f, h0.y - .7f, h0.z - 1, s * 2.7f, h0.y - 2, h0.z - 2.6f, .17f, .09f, bone, 6); m.Tube(s * 2.7f, h0.y - 2, h0.z - 2.6f, s * 3.2f, h0.y - 2.7f, h0.z - 4, .1f, .05f, bone, 5); } m.Tube(0, h0.y, h0.z - .4f, 0, h0.y - .1f, h0.z + 1.2f, .8f, .55f, bone, 8); }
            foreach (float t in new[] { .15f, .5f, .8f }) { var a = Sp(t); m.Tube(-.2f, a.y, a.z, -1.5f, 16, a.z, .02f, .02f, dk, 4); m.Tube(.2f, a.y, a.z, 1.5f, 16, a.z, .02f, .02f, dk, 4); }
            m.Ex(0, 6, 3.4f, "Hope · mavi balina", "25 metrelik gerçek iskelet. 1891'de İrlanda'da karaya vurdu, 2017'den beri salonun tavanında.");
            // büyük merdiven ve Darwin
            for (int k = 0; k < 10; k++) m.R.Step(m.x, -4, -14, 4, -13.4f + (9 - k) * .6f, MF + (k + 1) * .3f, k % 2 == 0 ? C("#d8c8a8") : C("#cdbb98"));
            m.R.Step(m.x, -14, -20, 14, -14, MF + 3, C("#d8c8a8")); m.Wall(0, -14, 3.25f, 14, 3.27f, 0, 6, C("#cbb999"));
            foreach (int s in new[] { -1, 1 })
            {
                for (int k = 0; k < 10; k++) { float v = -8.3f - k * .6f, y = MF + (k + 1) * .3f; m.BoxC(s * 4.15f, MF, v, .3f, y + .8f, .6f, tc2); } m.R.Col(m.x, s * 4.15f - .15f, -14, s * 4.15f + .15f, -8, 4.4f);
                m.Box(s > 0 ? 4.3f : -14, 3.25f, -14.2f, s > 0 ? 14 : -4.3f, 4.2f, -14, tc2); m.R.Col(m.x, s > 0 ? 4 : -14, -14.2f, s > 0 ? 14 : -4, -14, 4.3f); for (int k = 0; k < 5; k++) m.BoxC(s * (5.6f + k * 1.9f), .7f, -13.95f, 1.2f, 2, .1f, dk);
            }
            m.BoxC(0, 3.25f, -18, 1.8f, 1.1f, 1.8f, tc2); m.Solid(0, -18, 1.9f, 1.9f, 8); { Color mb = C("#f2eee4"); float y = 4.35f; m.BoxC(0, y, -18.2f, 1.1f, .75f, .9f, mb); m.BoxC(0, y + .7f, -18.55f, 1.1f, 1, .2f, mb); m.Cyl(0, y + .7f, -18.2f, .38f, .8f, mb, 10, .8f); m.Ball(0, y + 1.8f, -18.15f, .26f, mb); m.Cyl(0, y + 1.3f, -17.95f, .08f, .35f, mb, 6, 2); foreach (int s in new[] { -1, 1 }) { m.Tube(s * .22f, y + .75f, -18.1f, s * .24f, y + .75f, -17.5f, .15f, .13f, mb); m.Tube(s * .24f, y + .75f, -17.5f, s * .24f, y, -17.4f, .13f, .1f, mb); m.Tube(s * .4f, y + 1.4f, -18.2f, s * .3f, y + .9f, -17.75f, .1f, .08f, mb); } }
            m.Ex(0, -17, 2.7f, "Charles Darwin", "Evrim kuramının sahibi. Heykel 1885'ten beri merdivenin başında oturuyor.");
            // yan sergiler
            { float u = -9.5f, v = 8; Color g = C("#d9a04a"), sp = C("#8a5a2a"); m.BoxC(u, MF, v, 2.4f, .3f, 3.2f, dk); m.Solid(u, v, 2.4f, 3.2f, 5); foreach (float a in new[] { -.35f, .35f }) foreach (float b in new[] { -.8f, .7f }) m.Tube(u + a, .55f, v + b, u + a * .8f, 2.4f, v + b, .09f, .14f, g, 6); m.Tube(u, 2.6f, v - .95f, u, 2.85f, v + .85f, .45f, .55f, g, 10); m.Tube(u, 2.95f, v + .8f, u, 5, v + 1.5f, .3f, .16f, g, 8); m.Tube(u, 5.05f, v + 1.35f, u, 4.85f, v + 2, .2f, .11f, g, 8); foreach (int s in new[] { -1, 1 }) m.Tube(u + s * .1f, 5.15f, v + 1.4f, u + s * .12f, 5.5f, v + 1.35f, .03f, .045f, sp, 5); for (int k = 0; k < 14; k++) { float q = k * .37f % 1.6f - .8f; m.BoxC(u + (k % 2 == 0 ? .42f : -.42f), 2.4f + k % 4 * .17f, v + q, .2f, .14f, .17f, sp); } m.Ex(u, v, 2.8f, "Zürafa", "Boyu 5 metreyi geçer ama boynunda bizim gibi yalnız yedi omur vardır."); }
            { float u = 9.5f, v = 8; m.BoxC(u, MF, v, 2.6f, .3f, 4.4f, dk); m.Solid(u, v, 2.6f, 4.4f, 4); foreach (float a in new[] { -.6f, .6f }) foreach (float b in new[] { -1.2f, .9f }) m.Tube(u + a, .55f, v + b, u + a * .8f, 2.3f, v + b, .14f, .11f, bone, 6); m.Tube(u, 2.5f, v - 1.5f, u, 2.8f, v + 1.1f, .16f, .18f, bone, 6); for (int k = 0; k < 9; k++) foreach (int s in new[] { -1, 1 }) for (int q = 0; q < 4; q++) { float p0 = q * .55f, p1 = p0 + .55f, z = v - 1 + k * .22f; m.Tube(u + s * Mathf.Sin(p0) * .75f, 2.65f - (1 - Mathf.Cos(p0)) * .8f, z, u + s * Mathf.Sin(p1) * .75f, 2.65f - (1 - Mathf.Cos(p1)) * .8f, z, .045f, .04f, bone, 4); } m.Ball(u, 2.9f, v + 1.6f, .55f, bone); foreach (int s in new[] { -1, 1 }) { m.Tube(u + s * .28f, 2.5f, v + 1.9f, u + s * .5f, 1.6f, v + 2.5f, .11f, .09f, bone, 6); m.Tube(u + s * .5f, 1.6f, v + 2.5f, u + s * .3f, 1.7f, v + 3.2f, .09f, .03f, bone, 6); } m.Ex(u, v, 3.2f, "Mastodon iskeleti", "Fillerin Buz Çağı'ndaki kuzeni. Yaklaşık 13 bin yıl önce yok oldu."); }
            { float u = -9.5f, v = -3; m.Plinth(u, v, 1.7f, .7f, tc2); m.Ball(u, 1.6f, v, .75f, C("#4a4038")); m.Ball(u + .45f, 1.45f, v + .2f, .5f, C("#5a4c40")); m.Ball(u - .4f, 1.8f, v - .1f, .45f, C("#3a322c")); m.Ex(u, v, 2.4f, "Imilac göktaşı", "Güneş Sistemi kadar yaşlı: 4,5 milyar yıl. Dokunabileceğin en eski şeylerden."); }
            { float u = 9.5f, v = -3, y = m.Case(u, v, 2.2f, 1.4f, 2.3f, wood); Color[] gm = { C("#7a3fb0"), C("#2fa36b"), C("#d64541"), C("#3b7dd8"), C("#e8c13a") }; for (int k = 0; k < 5; k++) { float a = u - .8f + k * .4f; m.Cyl(a, y, v, .15f, .45f + k % 3 * .12f, gm[k], 6, .15f); m.Cyl(a + .12f, y, v + .2f, .1f, .3f, gm[k], 6, .1f); } m.Ex(u, v, 2.4f, "Mineraller", "Koleksiyonda 180 bin mineral var; ametist, zümrüt, yakut."); }
            m.Bench(-3.2f, 13, true); m.Bench(3.2f, 13, true);
            m.Guest(-7.2f, 9.4f, -9.5f, 8); m.Guest(7, 7.2f, 9.5f, 8); m.Guest(1.8f, 3, 0, 8); m.Guest(-8, -1.2f, -9.5f, -3);
            var lp = new[] { (-5.5f, 10.8f), (5.5f, 10.8f), (5.8f, -5.5f), (-5.8f, -5.5f) }; m.Loop(0, 1.1f, lp); m.Loop(1, 1.3f, lp); m.Loop(2, 1, lp);
            m.Lamp(0, 9, 14, 18, .6f, "#ffe9c4"); m.Lamp(0, 8, -15, 16, .7f, "#ffe9c4");
        }

        // ---------- Imperial War Museum: atrium ----------
        static void InIwm(Mu m)
        {
            Color wh = C("#e6e6e2"), gr = C("#9a9c9e"), dk = C("#3a3d42"), olive = C("#5a6038"), ol2 = C("#474c2c"), steel = C("#7b838a"), red = C("#b3262e");
            m.Room(16, 18, 13, C("#a9abab"), C("#a1a3a3"), wh, gr, C("#cfd2d3"), true, 4);
            for (int k = 0; k < 6; k++) { m.Box(m.glow, -13, 12.86f, -15.4f + k * 6, 13, 12.98f, -14 + k * 6, C("#f4f8ff")); m.Box(-16, 12.3f, -12.6f + k * 6, 16, 13, -12.2f + k * 6, gr); }
            for (int s = 1; s <= 2; s++) for (int f = 0; f < 2; f++) { m.Wall(s, -18, 5 + f * 3.8f, 18, 5.3f + f * 3.8f, 0, .9f, gr); m.Wall(s, -18, 5.3f + f * 3.8f, 18, 6.2f + f * 3.8f, .8f, .86f, C("#b9c6cc")); for (int k = 0; k < 6; k++) m.Wall(s, -14.5f + k * 5.6f, 5.4f + f * 3.8f, -11.9f + k * 5.6f, 7.9f + f * 3.8f, 0, .06f, dk); }
            // Spitfire (tavanda asılı)
            {
                Color br = C("#6b5a3a"), gn = C("#4a5a34"), sky = C("#a9c0b4"); float y = 8.4f, v = 4, u = 0; m.Tube(u, y, v + 1.2f, u, y + .15f, v - 2, .55f, .5f, br, 12); m.Tube(u, y + .15f, v - 2, u, y + .35f, v - 5.2f, .5f, .14f, gn, 12); m.Tube(u, y, v + 1.2f, u, y - .02f, v + 3.2f, .55f, .42f, gn, 12); m.Tube(u, y - .02f, v + 3.2f, u, y - .02f, v + 3.8f, .32f, .05f, C("#1d1d1f"), 10);
                m.Tube(u, y + .5f, v - .9f, u, y + .55f, v + .3f, .3f, .3f, C("#a9c6d6"), 8);
                foreach (int s in new[] { -1, 1 })
                {
                    for (int q = 0; q < 6; q++) { float a0 = q * .9f, w0 = 1.15f * Mathf.Sqrt(1 - a0 * a0 / 31f), yb = y - .3f + a0 * .07f; m.Box(s > 0 ? a0 : -a0 - .9f, yb, v - w0 + .2f, s > 0 ? a0 + .9f : -a0, yb + .1f, v + w0 * .75f + .2f, q % 2 == 0 ? br : gn); m.Box(s > 0 ? a0 : -a0 - .9f, yb - .03f, v - w0 + .2f, s > 0 ? a0 + .9f : -a0, yb, v + w0 * .75f + .2f, sky); }
                    m.Cyl(m.S, s * 3.9f, y + .08f, v + .1f, .5f, .02f, C("#24408e"), 16); m.Cyl(m.S, s * 3.9f, y + .1f, v + .1f, .22f, .02f, red, 12); m.Cyl(m.S, s * 3.9f, y - .1f, v + .1f, .5f, .04f, C("#24408e"), 16); m.Cyl(m.S, s * 3.9f, y - .12f, v + .1f, .34f, .04f, wh, 14); m.Cyl(m.S, s * 3.9f, y - .14f, v + .1f, .18f, .04f, red, 12);
                    m.Box(s > 0 ? 0 : -1.5f, y + .32f, v - 5.2f, s > 0 ? 1.5f : 0, y + .4f, v - 4.4f, gn); m.Tube(s * 1.2f, y - .3f, v + .2f, s * 1.5f, 13, v, .015f, .015f, dk, 4);
                }
                m.Box(-.05f, y + .3f, v - 5.4f, .05f, y + 1.5f, v - 4.5f, br); for (int k = 0; k < 3; k++) { float a = k * 2.094f + .4f; m.Tube(0, y, v + 3.5f, Mathf.Cos(a) * 1.6f, y + Mathf.Sin(a) * 1.6f, v + 3.5f, .1f, .05f, C("#1d1d1f"), 4); }
                m.Ex(0, 6, 2.6f, "Supermarine Spitfire", "Tavandaki uçak 1940'ta Britanya Savaşı'nda 57 görev uçtu.");
            }
            // V-2
            { float u = -8.5f, v = -4; Color w = C("#e8e8e4"), b = C("#2a2c2e"); m.BoxC(u, MF, v, 3, .25f, 3, dk); m.Solid(u, v, 3, 3, 12); for (int k = 0; k < 4; k++) m.Cyl(u, 1.2f + k * 1.7f, v, k == 0 ? .75f : .85f, 1.7f, k % 2 == 0 ? w : b, 16, k == 0 ? 1.13f : 1); m.Cyl(u, 8, v, .85f, 3.6f, w, 16, .06f); for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2 + .78f; m.Tube(u + Mathf.Cos(a) * .7f, 3, v + Mathf.Sin(a) * .7f, u + Mathf.Cos(a) * 1.35f, .5f, v + Mathf.Sin(a) * 1.35f, .1f, .28f, k % 2 == 0 ? b : w, 4); } m.Ex(u, v, 3.1f, "V-2 roketi", "Uzaya ulaşan ilk insan yapımı cisim. 1944-45'te Londra'ya 1.300'den fazlası atıldı."); }
            // T-34
            {
                float u = 8, v = 5; m.Solid(u, v, 3.4f, 6.2f, 3); foreach (int s in new[] { -1, 1 }) { m.BoxC(u + s * 1.35f, MF, v, .6f, .95f, 5.6f, C("#2a2c26")); for (int k = 0; k < 5; k++) m.Tube(u + s * 1.62f, .72f, v - 2.1f + k * 1.05f, u + s * 1.7f, .72f, v - 2.1f + k * 1.05f, .42f, .42f, ol2, 12); m.BoxC(u + s * 1.35f, 1.2f, v, .72f, .08f, 5.8f, olive); }
                m.BoxC(u, .7f, v, 2.1f, .8f, 5.6f, olive); m.BoxC(u, 1.4f, v - .2f, 2.5f, .35f, 4.4f, olive); m.Cyl(u, 1.75f, v + .4f, 1.2f, .75f, olive, 10, .78f); m.Tube(u, 2.15f, v + 1.3f, u, 2.3f, v + 4, .12f, .09f, ol2, 8); m.Cyl(u - .4f, 2.5f, v + .2f, .35f, .12f, ol2, 10); m.Cyl(m.S, u, 2.5f, v + .9f, .1f, .1f, ol2, 6); m.BoxC(u + 1, 2, v + .4f, .02f, .3f, .3f, red); m.Ex(u, v, 4, "T-34 tankı", "Savaşın en çok üretilen tanklarından; 80 binden fazla yapıldı.");
            }
            // arkada galeri ve merdiven
            m.R.Step(m.x, -16, -18, 16, -12, MF + 3, C("#c4c6c6")); m.Wall(0, -16, 3.25f, 16, 3.27f, 0, 6, C("#8d8f90"));
            for (int k = 0; k < 10; k++) m.R.Step(m.x, 9, -12, 13, -11.4f + (9 - k) * .6f, MF + (k + 1) * .3f, k % 2 == 0 ? C("#d0d2d2") : C("#bfc1c1"));
            foreach (var (a, b) in new[] { (-16f, 9f), (13f, 16f) }) { m.Box(a, 4.2f, -12.1f, b, 4.3f, -12, dk); for (float q = a + .2f; q < b; q += 1.2f) m.Box(q - .03f, 3.25f, -12.08f, q + .03f, 4.2f, -12.02f, dk); m.R.Box(m.glass, a, 3.3f, -12.07f, b, 4.2f, -12.03f, Color.white); m.R.Col(m.x, a, -12.12f, b, -12, 4.4f); }
            foreach (float u in new[] { 8.95f, 13.05f }) { for (int k = 0; k < 10; k++) m.BoxC(u, MF, -6.3f - k * .6f, .1f, (k + 1) * .3f + .9f, .6f, steel); m.R.Col(m.x, u - .06f, -12, u + .06f, -6, 4.3f); }
            string[] post = { "KEEP CALM\nAND CARRY ON", "DIG FOR\nVICTORY", "CARELESS TALK\nCOSTS LIVES", "YOUR COUNTRY\nNEEDS YOU" }; Color[] pc = { red, C("#3f7a35"), C("#24408e"), C("#c98a2a") }; for (int k = 0; k < 4; k++) m.Sign(post[k], pc[k], Color.white, -13.4f + k * 5, 1.75f, -11.94f, 2.6f, 2.2f);
            m.Ex(-6, -11, 3.4f, "Savaş afişleri", "'Keep Calm and Carry On' 1939'da basıldı ama savaşta neredeyse hiç asılmadı; 2000'de bir kitapçıda bulundu.");
            { float u = -10, v = -15, y = 3.25f; m.BoxC(u, y, v, 1.8f, .9f, 1.2f, dk); m.BoxC(u, y + .9f, v, .75f, .28f, .6f, C("#5a3a22")); for (int r = 0; r < 3; r++) for (int k = 0; k < 8; k++) m.Cyl(u - .28f + k * .08f, y + 1.18f, v + .2f - r * .1f, .025f, .03f, wh, 6); m.BoxC(u, y + 1.18f, v - .22f, .6f, .1f, .12f, C("#1d1d1f")); m.R.Box(m.glass, u - .85f, y + .9f, v - .55f, u + .85f, y + 1.9f, v + .55f, Color.white); m.Solid(u, v, 1.8f, 1.2f, 6); m.Ex(u, v, 2.4f, "Enigma", "Alman şifre makinesi. Bletchley Park'ta Turing ve ekibi kırdı."); }
            { float u = 0, v = -15, y = 3.25f; m.BoxC(u, y, v, 2.2f, .9f, 1.2f, dk); for (int k = 0; k < 6; k++) { float a = u - .85f + k * .34f; m.BoxC(a, y + 1.12f, v, .14f, .2f, .03f, C("#7a1f3a")); m.BoxC(a, y + .94f, v, .2f, .06f, .03f, C("#8a6a35")); m.BoxC(a, y + .9f, v, .06f, .22f, .03f, C("#8a6a35")); } m.R.Box(m.glass, u - 1.05f, y + .9f, v - .55f, u + 1.05f, y + 1.7f, v + .55f, Color.white); m.Solid(u, v, 2.2f, 1.2f, 6); m.Ex(u, v, 2.5f, "Victoria Haçları", "Britanya'nın en yüksek cesaret nişanı. Üzerinde yalnız 'For Valour' yazar."); }
            m.Sign("LORD ASHCROFT GALLERY", dk, wh, 0, 6.3f, -17.9f, 8, .8f); m.Sign("SECOND WORLD WAR", dk, wh, 15.9f, 4, 5, 6, .8f, 2); m.Sign("FIRST WORLD WAR", dk, wh, -15.9f, 4, 5, 6, .8f, 1);
            { float u = -9, v = 7; m.Solid(u, v, 2.4f, 4.4f, 2.4f); foreach (int s in new[] { -1, 1 }) { m.Tube(u + s * .85f, .95f, v, u + s * 1, .95f, v, .7f, .7f, ol2, 14); m.Tube(u + s * 1, .95f, v, u + s * 1.04f, .95f, v, .16f, .16f, steel, 8); } m.Tube(u, .95f, v, u, .4f, v - 2, .14f, .1f, olive, 6); m.BoxC(u, .9f, v + .15f, 1.5f, 1.1f, .08f, olive); m.Tube(u, 1.3f, v - .7f, u, 1.6f, v + 2, .13f, .1f, ol2, 8); m.Ex(u, v, 3, "25 pounder top", "İngiliz ordusunun ana sahra topu; El Alameyn'de 900'e yakını birden ateşledi."); }
            m.Bench(0, 12, false); m.Guest(-5.8f, -3.2f, -8.5f, -4); m.Guest(5, 6.6f, 8, 5); m.Guest(-4.4f, -9.6f, -5, -12); m.Guest(1.4f, 9.4f, 0, 4);
            var lp = new[] { (-4.5f, 11f), (4, 11f), (4, -6.5f), (-4.5f, -6.5f) }; m.Loop(0, 1.2f, lp); m.Loop(1, 1, lp); m.Loop(2, 1.35f, lp);
        }

        // ---------- Horniman: doğa tarihi salonu ----------
        static void InHorniman(Mu m)
        {
            Color wh = C("#efe9da"), gn = C("#7f9a86"), wood = C("#6b4326"), wd2 = C("#54331c"), ice = C("#e6eef0"), wal = C("#8a5f45");
            m.Room(12, 18, 7.5f, C("#b98a58"), C("#ad7f4e"), wh, gn, wh, false, 1.5f); m.Vault(7.5f, 4.5f, C("#f2ede0"), gn, 14, 3);
            for (float v = -16.5f; v < 17; v += 3) foreach (float u in new[] { -2.4f, 2.4f }) m.Box(m.glow, u - .8f, 11.4f, v - .9f, u + .8f, 11.5f, v + .9f, C("#e2f0f7"));
            for (int s = 1; s <= 2; s++)
            {   // balkon
                m.Wall(s, -18, 4.2f, 18, 4.5f, 0, 2, wh); m.Wall(s, -18, 5.3f, 18, 5.4f, 1.9f, 2, wd2); for (float a = -17.8f; a < 18; a += .6f) m.Wall(s, a - .025f, 4.5f, a + .025f, 5.3f, 1.93f, 1.97f, C("#2f3a34")); for (float a = -15; a <= 15; a += 6) { float u = (s == 1 ? -1 : 1) * 10.2f; m.Cyl(u, MF, a, .16f, 3.95f, gn, 10); m.R.Post(m.x, u, a, .16f, 4); }
            }
            // mors
            {
                m.BoxC(0, MF, 0, 5, .5f, 3.6f, wood); m.Solid(0, 0, 5, 3.6f, 4); m.BoxC(0, .75f, 0, 4.7f, .35f, 3.3f, ice); m.BoxC(-.4f, 1.1f, 0, 3.4f, .3f, 2.4f, ice); float y = 2.1f;
                m.Tube(-1.9f, y - .35f, 0, -.6f, y, 0, .45f, 1, wal, 14); m.Tube(-.6f, y, 0, .7f, y + .35f, 0, 1, .95f, wal, 14); m.Tube(.7f, y + .35f, 0, 1.35f, y + 1.1f, 0, .95f, .55f, wal, 14); m.Ball(1.45f, y + 1.35f, 0, .55f, wal); m.Ball(1.85f, y + 1.15f, 0, .34f, C("#a5785a"));
                foreach (int s in new[] { -1, 1 }) { m.Tube(1.95f, y + .95f, s * .16f, 2.05f, y + .05f, s * .2f, .07f, .03f, C("#f4ecd4"), 6); m.Ball(1.75f, y + 1.6f, s * .3f, .06f, C("#1d1512")); m.Tube(.7f, y - .2f, s * .8f, 1.3f, y - .75f, s * 1.3f, .28f, .14f, wal, 8); m.Tube(-1.9f, y - .5f, s * .15f, -2.4f, y - .75f, s * .5f, .22f, .1f, wal, 8); }
                m.Ex(0, 0, 3.7f, "Horniman morsu", "1886'da dolduran usta hiç mors görmemişti: derideki kırışıkları düzleyip fazla şişirdi. Müzenin yıldızı.");
            }
            void Bird(float u, float y, float v, Color b, Color w, float s) { m.Tube(u, y, v, u, y + .18f * s, v, .015f, .015f, C("#3a2a1a"), 4); m.Tube(u - .16f * s, y + .2f * s, v, u + .1f * s, y + .32f * s, v, .05f * s, .12f * s, b, 8); m.Ball(u + .17f * s, y + .45f * s, v, .09f * s, b); m.Tube(u + .24f * s, y + .45f * s, v, u + .35f * s, y + .42f * s, v, .03f * s, .008f, C("#d9a03a"), 4); m.Tube(u - .16f * s, y + .2f * s, v, u - .42f * s, y + .12f * s, v, .045f * s, .02f * s, w, 4); }
            Color[] bc = { C("#d64541"), C("#3b7dd8"), C("#2fa36b"), C("#e8c13a"), C("#8a5a3a"), C("#e8e2d4") };
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k < 4; k++)
                {
                    float v = -13 + k * 7.6f, u = s * 7.2f; float y = m.Case(u, v, 1.4f, 3, 2.7f, wood);
                    if (s < 0) for (int q = 0; q < 6; q++) Bird(u - .3f + q % 2 * .5f, y + (q % 3) * .1f, v - 1.1f + q * .43f, bc[(q + k) % 6], bc[(q + k + 2) % 6], 1.15f);
                    else if (k == 0) { for (int q = 0; q < 5; q++) { m.Ball(u, y + .22f + q % 2 * .1f, v - 1.1f + q * .55f, .19f, C("#ece3cc")); m.BoxC(u - .17f, y + .1f, v - 1.1f + q * .55f, .16f, .12f, .15f, C("#ece3cc")); } }
                    else if (k == 1) { Color f = C("#c4642a"); m.Tube(u, y + .5f, v - .6f, u, y + .55f, v + .4f, .2f, .22f, f, 8); m.Ball(u, y + .75f, v + .65f, .19f, f); m.Tube(u, y + .72f, v + .8f, u, y + .68f, v + 1.05f, .09f, .03f, wh, 6); m.Tube(u, y + .5f, v - .6f, u, y + .3f, v - 1.25f, .13f, .06f, f, 6); foreach (float a in new[] { -.1f, .1f }) foreach (float b in new[] { -.45f, .35f }) m.Tube(u + a, y, v + b, u + a, y + .45f, v + b, .035f, .05f, C("#3a2418"), 5); foreach (int q in new[] { -1, 1 }) m.Tube(u + q * .1f, y + .88f, v + .6f, u + q * .12f, y + 1.05f, v + .6f, .05f, .01f, f, 4); }
                    else if (k == 2) { for (int q = 0; q < 5; q++) for (int r = 0; r < 3; r++) { Color w = bc[(q * 2 + r) % 6]; float a = v - 1.1f + q * .55f, h = y + .3f + r * .45f; m.BoxC(u - .5f, h, a - .11f, .02f, .2f, .16f, w); m.BoxC(u - .5f, h, a + .11f, .02f, .2f, .16f, w); m.BoxC(u - .5f, h, a, .03f, .22f, .03f, wd2); } }
                    else { m.Cyl(u, y, v, .45f, .9f, C("#e0b54a"), 10, .5f); for (int q = 0; q < 12; q++) m.Ball(u + Mathf.Sin(q * 2.4f) * .5f, y + .2f + q * .1f, v + Mathf.Cos(q * 2.4f) * .8f, .035f, C("#3a2a10")); }
                    string[] nm = s < 0 ? new[] { "Tropik kuşlar", "Papağanlar", "İngiliz kuşları", "Cennet kuşları" } : new[] { "Kafatasları", "Kızıl tilki", "Kelebekler", "Arı kovanı" };
                    string[] inf = s < 0 ? new[] { "Frederick Horniman çay ticaretinden kazandığıyla bu koleksiyonu kurdu.", "Bazı türler 60 yıldan uzun yaşar.", "Vitrinler 1901'den beri neredeyse aynı düzende.", "Erkekler gösterişli tüylerini kur dansında açar." } : new[] { "Primat kafatasları yan yana: farkları kendin bul.", "Londra'da yaklaşık 10 bin tilki yaşıyor; gece sokakta rastlayabilirsin.", "Kanat renklerinin çoğu boya değil, ışığın kırılması.", "Müzede gerçek, yaşayan bir arı kovanı var." };
                    m.Ex(u, v, 2.6f, nm[k], inf[k]);
                }
            // havariler saati
            m.Wall(0, -1.4f, MF, 1.4f, 4.6f, 0, .8f, wood); m.Wall(0, -1.7f, 4.6f, 1.7f, 4.9f, 0, .95f, wd2); m.Wall(0, -.9f, 2.7f, .9f, 4.3f, .8f, .86f, C("#f4f0e0")); m.Wall(0, -.04f, 3.5f, .04f, 4.1f, .86f, .9f, C("#1d1d1f")); m.Wall(0, 0, 3.46f, .45f, 3.54f, .86f, .9f, C("#1d1d1f")); for (int k = 0; k < 5; k++) m.Wall(0, -1.1f + k * .5f, 1.4f, -.9f + k * .5f, 2.1f, .8f, .95f, C("#c9a227")); m.Solid(0, -17.5f, 3, 1, 6);
            m.Ex(0, -16.6f, 2.4f, "Havariler Saati", "Saat dörtte on iki havari çıkıp geçit yapar; yalnız Yahuda başını çevirir.");
            m.Bench(0, 5, false); m.Bench(0, -6, false); m.Guest(3.4f, 2.4f, 0, 0); m.Guest(-5.4f, 2, -7.2f, 2.2f); m.Guest(5.4f, -5, 7.2f, -5.4f); m.Guest(-1.6f, 3.1f, 0, 0);
            var lp = new[] { (-4.6f, 12f), (4.6f, 12f), (4.6f, -13f), (-4.6f, -13f) }; m.Loop(0, 1.1f, lp); m.Loop(2, 1, lp);
        }

        // ---------- Kenwood: Adam kütüphanesi ve resim koleksiyonu ----------
        static void InKenwood(Mu m)
        {
            Color blue = C("#a9c3cf"), pink = C("#e3b9b0"), wh = C("#f7f3e8"), gold = C("#c9a24a"), wood = C("#6b4326"), red = C("#8a2f35");
            m.Room(17, 9, 6, C("#a9794a"), C("#9c6d40"), blue, wh, wh, false, 1); m.Vault(6, 2.2f, pink, gold, 12, 3);
            m.Box(-9, MF, -4.5f, 9, MF + .03f, 4.5f, red); m.Box(-8.5f, MF, -4, 8.5f, MF + .04f, 4, C("#a5484a")); for (int k = 0; k < 5; k++) m.Box(-6.7f + k * 3.2f, MF, -.8f, -5.9f + k * 3.2f, MF + .05f, .8f, gold);
            // iki uçta sütunlu apsis ve kitaplıklar
            foreach (int s in new[] { -1, 1 }) { int sd = s < 0 ? 1 : 2; m.Books(sd, -7.6f, -2, MF, 4.3f, wh); m.Books(sd, 2, 7.6f, MF, 4.3f, wh); foreach (float v in new[] { -3.4f, 3.4f }) { m.Cyl(s * 12, MF, v, .42f, 5.4f, wh, 14, .85f); m.Cyl(s * 12, 5.3f, v, .5f, .4f, gold, 12, 1.2f); m.Cyl(s * 12, MF, v, .55f, .3f, wh, 12); m.R.Post(m.x, s * 12, v, .55f, 6); } m.Box(s * 12 - .5f, 5.7f, -9, s * 12 + .5f, 6.4f, 9, wh); }
            m.Bust(-15.9f, 0, 1.3f, wh, C("#8d8a86")); m.Bust(15.9f, 0, 1.3f, wh, C("#8d8a86")); m.Ex(-15.5f, 0, 2.2f, "Homeros büstü", "Robert Adam kütüphaneyi 1767-70'te tasarladı: hem kitaplık hem konuk ağırlama salonu.");
            // şömine
            m.Wall(0, -1.8f, MF, 1.8f, 2.2f, 0, .6f, wh); m.Wall(0, -1, MF, 1, 1.6f, .6f, .62f, C("#1d1815")); m.Wall(0, -2.1f, 2.2f, 2.1f, 2.4f, 0, .8f, wh); m.Wall(0, -.5f, .35f, .5f, .6f, .62f, .75f, C("#3a2418")); m.Wall(0, -.35f, .55f, .35f, .95f, .63f, .72f, C("#ff9a3a"), m.glow); m.Solid(0, -8.6f, 4.2f, .9f, 3);
            m.Paint(0, 0, 2.8f, 1.7f, 2.1f, 0, 3); m.Ex(0, -7.8f, 2.3f, "Rembrandt · Otoportre", "1665 civarı, yaşlılık otoportresi. Arkadaki iki çemberin anlamı hâlâ bilinmiyor.");
            m.Paint(0, -6.4f, 1.9f, 1.5f, 1.8f, 3, 5); m.Ex(-6.4f, -8, 2, "Vermeer · Gitar Çalan Kız", "1672 civarı. 1974'te buradan çalındı, on hafta sonra bir mezarlıkta bulundu.");
            m.Paint(0, 6.4f, 1.8f, 1.7f, 2.3f, 0, 11); m.Ex(6.4f, -8, 2, "Gainsborough · Kontes Howe", "Pembe ipek elbisesiyle 18. yüzyıl modasının simgesi.");
            m.Paint(3, -6.4f, 1.9f, 2.8f, 1.8f, 2, 7); m.Ex(-6.4f, 8, 2.1f, "Turner · Balıkçı tekneleri", "Dalgalı denizde tekneler; Turner'ın erken deniz resimlerinden.");
            m.Paint(3, 6.4f, 1.9f, 2.8f, 1.8f, 1, 9); m.Ex(6.4f, 8, 2.1f, "Constable · Hampstead Heath", "Kenwood'un hemen dışındaki kırlar. Pencereden bak, hâlâ aynı.");
            foreach (float a in new[] { -9.8f, -3.4f, 3.4f, 9.8f }) m.Wall(0, a - .15f, MF, a + .15f, 5.2f, 0, .12f, gold); foreach (float a in new[] { -9.8f, -3.2f, 3.2f, 9.8f }) m.Wall(3, a - .15f, MF, a + .15f, 5.2f, 0, .12f, gold);
            void Chair(float u, float v, int s) { m.BoxC(u, MF + .4f, v, .7f, .14f, .65f, red); m.BoxC(u, MF + .5f, v - s * .3f, .7f, .7f, .08f, red); foreach (float a in new[] { -.3f, .3f }) foreach (float b in new[] { -.27f, .27f }) m.BoxC(u + a, MF, v + b, .06f, .4f, .06f, gold); m.Solid(u, v, .7f, .7f, 1.3f); }
            Chair(-3.4f, -5.6f, -1); Chair(3.4f, -5.6f, -1); m.Cyl(6, MF, 0, .1f, .8f, wood, 8); m.Cyl(6, 1, 0, .9f, .08f, wood, 18); m.Cyl(6, MF, 0, .45f, .1f, wood, 10); m.R.Post(m.x, 6, 0, .9f, 1.1f); m.BoxC(5.8f, 1.08f, .1f, .5f, .06f, .35f, C("#7a2f2a")); m.BoxC(6.3f, 1.08f, -.2f, .4f, .05f, .3f, C("#efe6d2"));
            m.Cyl(-6, MF, 0, .5f, .7f, wood, 8, .5f); m.Ball(-6, 1.55f, 0, .62f, C("#c9b27a")); m.Tube(-6, .85f, 0, -6, 2.25f, 0, .03f, .03f, gold, 5); foreach (var (a, b) in new[] { (.35f, .2f), (-.3f, .4f), (.1f, .55f) }) m.Ball(-6 + a, 1.65f, b, .22f, C("#7a8a4a")); m.R.Post(m.x, -6, 0, .65f, 2.3f); m.Ex(-6, 0, 2, "Yerküre", "18. yüzyıl haritası: Avustralya'nın doğusu henüz boş.");
            m.Chandelier(-4, 5, 0, .9f); m.Chandelier(4, 5, 0, .9f); m.Guest(1.2f, -5.8f, 0, -9); m.Guest(-6.8f, 6.3f, -6.4f, 9); m.Guest(7, -6.2f, 6.4f, -9);
            var lp = new[] { (-9.8f, 5.2f), (9.8f, 5.2f), (9.8f, -4.4f), (-9.8f, -4.4f) }; m.Loop(0, .9f, lp); m.Loop(2, 1.1f, lp);
            m.Lamp(-4, 4.4f, 0, 14, .5f, "#ffdca0"); m.Lamp(4, 4.4f, 0, 14, .5f, "#ffdca0");
        }

        // ---------- Chiswick House: sekizgen kubbeli salon ----------
        static void InChiswick(Mu m)
        {
            Color wh = C("#f3eee0"), cr = C("#e0d6bd"), gold = C("#c9a24a"), red = C("#8f2b30"), mb = C("#ece8dd");
            m.Room(10, 10, 7, wh, C("#8a8680"), cr, wh, wh, false, 1.25f);
            // köşeleri kes: sekizgen
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                {
                    var p = m.R.P(a * 8.6f, b * 8.6f); float ang = Mathf.PI / 4 * (a * b) * 1; float an = ang; m.S.OBox(p.x, p.y, 8.4f, 1.6f, an, 0, 7, cr); m.S.OBox(p.x, p.y, 8.4f, 1.8f, an, 6.4f, 7, wh); m.S.OBox(p.x, p.y, 8.4f, 1.75f, an, MF, MF + .35f, wh);
                    m.x.cols.Add(AsfaltSehir.Col.OBB(p.x, p.y, 4.2f, .8f, an, 7)); float k = 8.6f - .8f * .7071f; m.Bust(a * (k - .42f), b * (k - .42f), 1.5f, mb, C("#9a8f7a"));
                }
            // tavan ve kasetli kubbe
            for (int s = 0; s < 32; s++) { float t0 = s * Mathf.PI / 16, t1 = (s + 1) * Mathf.PI / 16; Vector3 E(float t) { float c = Mathf.Cos(t), q = Mathf.Sin(t), k = 10.2f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(q)); return m.W(new Vector3(c * k, 7, q * k)); } Vector3 I(float t) => m.W(new Vector3(Mathf.Cos(t) * 6.6f, 7, Mathf.Sin(t) * 6.6f)); m.Quad(I(t0), E(t0), E(t1), I(t1), Vector3.down, wh); }
            for (int s = 0; s < 32; s++) { float t0 = s * Mathf.PI / 16, t1 = (s + 1) * Mathf.PI / 16, tm = (t0 + t1) / 2; Vector3 Q(float t, float y) => m.W(new Vector3(Mathf.Cos(t) * 6.6f, y, Mathf.Sin(t) * 6.6f)); var n = m.W(Vector3.zero) - m.W(new Vector3(Mathf.Cos(tm), 0, Mathf.Sin(tm))); m.Quad(Q(t0, 7), Q(t1, 7), Q(t1, 9), Q(t0, 9), n, s % 4 == 0 ? C("#cfe6f5") : cr, s % 4 == 0 ? m.glow : null); }
            m.InDome(0, 0, 9, 6.6f, 4.6f, wh, C("#d9cba6"), 24, 7); for (int s = 0; s < 24; s++) { float t = s * Mathf.PI / 12; m.Tube(Mathf.Cos(t) * 6.5f, 9, Mathf.Sin(t) * 6.5f, Mathf.Cos(t + .262f) * 6.5f, 9, Mathf.Sin(t + .262f) * 6.5f, .12f, .12f, gold, 4); }
            // yıldız döşeme
            for (int s = 0; s < 8; s++) { float t = s * Mathf.PI / 4, k = .39f; m.Tri(m.W(new Vector3(0, MF + .02f, 0)), m.W(new Vector3(Mathf.Cos(t - k) * 1.5f, MF + .02f, Mathf.Sin(t - k) * 1.5f)), m.W(new Vector3(Mathf.Cos(t) * 3.6f, MF + .02f, Mathf.Sin(t) * 3.6f)), Vector3.up, red); m.Tri(m.W(new Vector3(0, MF + .02f, 0)), m.W(new Vector3(Mathf.Cos(t) * 3.6f, MF + .02f, Mathf.Sin(t) * 3.6f)), m.W(new Vector3(Mathf.Cos(t + k) * 1.5f, MF + .02f, Mathf.Sin(t + k) * 1.5f)), Vector3.up, C("#3a3530")); }
            // üç duvarda büyük tablolar ve kapı çerçeveleri
            m.Paint(0, 0, 3.3f, 3.4f, 2.3f, 0, 21); m.Paint(1, 0, 3.3f, 3.4f, 2.3f, 1, 22); m.Paint(2, 0, 3.3f, 3.4f, 2.3f, 1, 27);
            for (int s = 0; s < 3; s++) { m.Wall(s, -1.2f, MF, 1.2f, 2.9f, 0, .12f, wh); m.Wall(s, -.95f, MF, .95f, 2.7f, .12f, .16f, red); m.Wall(s, -.04f, MF, .04f, 2.7f, .16f, .18f, gold); }
            m.Ex(0, -9, 2.2f, "I. Charles ve ailesi", "Van Dyck'ın ünlü tablosunun kopyası. Salonun duvarları için sipariş edildi."); m.Ex(-9, 0, 2.2f, "Roma manzarası", "Lord Burlington İtalya'dan Palladio'nun çizimleriyle döndü ve bu villayı kendi tasarladı."); m.Ex(9, 0, 2.2f, "Thames kıyısı", "Beatles 1966'da 'Paperback Writer' klibini bu bahçede çekti.");
            m.Ex(-7.2f, -7.2f, 1.9f, "Antik büstler", "Roma imparatorları ve filozofları; kubbenin altında sekizgenin köşelerinde."); m.Ex(0, 0, 1.7f, "Sekizgen salon", "Tam kubbenin altındasın. Roma'daki Pantheon'dan esinlenen kasetler 1729'dan kalma.");
            m.Guest(1.6f, -6.9f, 0, -10); m.Guest(-6.6f, 1.6f, -10, 0); var lp = new[] { (-4.5f, 4.5f), (4.5f, 4.5f), (4.5f, -4.5f), (-4.5f, -4.5f) }; m.Loop(0, .9f, lp); m.Loop(2, 1.05f, lp); m.Lamp(0, 7.5f, 0, 17, .6f, "#fff0d0");
        }

        // ---------- UCL: Flaxman galerisi, Bentham, okuma masaları ----------
        static void InUcl(Mu m)
        {
            Color wh = C("#efeadc"), gr = C("#cfc8b4"), wood = C("#6b4326"), wd2 = C("#8a5a34"), mb = C("#f4f1e8"), dk = C("#2f2a26");
            m.Room(13, 13, 8, C("#dcd5c2"), C("#6f6b66"), wh, gr, wh, false, 1.6f);
            // galerili ışıklık
            for (int s = 0; s < 32; s++) { float t0 = s * Mathf.PI / 16, t1 = (s + 1) * Mathf.PI / 16, tm = (t0 + t1) / 2; Vector3 E(float t) { float c = Mathf.Cos(t), q = Mathf.Sin(t), k = 13.2f / Mathf.Max(Mathf.Abs(c), Mathf.Abs(q)); return m.W(new Vector3(c * k, 8, q * k)); } Vector3 I(float t, float y) => m.W(new Vector3(Mathf.Cos(t) * 6, y, Mathf.Sin(t) * 6)); m.Quad(I(t0, 8), E(t0), E(t1), I(t1, 8), Vector3.down, wh); var n = m.W(Vector3.zero) - m.W(new Vector3(Mathf.Cos(tm), 0, Mathf.Sin(tm))); m.Quad(I(t0, 8), I(t1, 8), I(t1, 10.5f), I(t0, 10.5f), n, s % 2 == 0 ? wh : gr); }
            m.InDome(0, 0, 10.5f, 6, 3.6f, wh, gr, 20, 6); m.Cyl(m.glow, 0, 13.7f, 0, 1.6f, .1f, C("#e2f2fb"), 16); for (int s = 0; s < 20; s++) { float t = s * Mathf.PI / 10; m.Tube(Mathf.Cos(t) * 5.9f, 8.9f, Mathf.Sin(t) * 5.9f, Mathf.Cos(t + .314f) * 5.9f, 8.9f, Mathf.Sin(t + .314f) * 5.9f, .06f, .06f, dk, 4); m.Tube(Mathf.Cos(t) * 5.9f, 8, Mathf.Sin(t) * 5.9f, Mathf.Cos(t) * 5.9f, 8.9f, Mathf.Sin(t) * 5.9f, .03f, .03f, dk, 4); }
            // Flaxman: Aziz Mikail şeytanı yenerken
            m.Plinth(0, 0, 2.2f, 1.3f, gr); m.Statue(0, 1.75f, 0, 1.55f, mb, 1); m.Tube(-.7f, 1.7f, .2f, .7f, 1.75f, .3f, .28f, .2f, gr, 8); m.Ball(.85f, 1.85f, .35f, .22f, gr); foreach (int s in new[] { -1, 1 }) { m.Tube(s * .2f, 4, -.25f, s * 1.3f, 5.1f, -.55f, .2f, .06f, mb, 4); m.Tube(s * .2f, 3.8f, -.25f, s * 1.1f, 4.3f, -.5f, .16f, .05f, mb, 4); }
            m.Ex(0, 0, 2.9f, "Flaxman · Aziz Mikail", "John Flaxman'ın alçı modeli. Heykeltıraşın atölyesinden kalanlar 1851'de buraya getirildi.");
            // Jeremy Bentham
            { float u = -9.5f, v = 4; m.BoxC(u, MF, v, 2, .3f, 2, wood); m.R.Box(m.glass, u - .95f, .55f, v - .95f, u + .95f, 3, v + .95f, Color.white); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) m.BoxC(u + a * .95f, .55f, v + b * .95f, .1f, 2.5f, .1f, wood); m.BoxC(u, 3, v, 2.1f, .2f, 2.1f, wood); m.Solid(u, v, 2.1f, 2.1f, 3.2f);
                Color co = C("#4a3a2a"); m.BoxC(u - .2f, .55f, v, .8f, .5f, .8f, wd2); m.BoxC(u - .55f, 1, v, .12f, 1, .8f, wd2); m.BoxC(u - .2f, 1.05f, v, .4f, .8f, .65f, co); m.Ball(u - .2f, 2.1f, v, .2f, C("#e0b48c")); m.Cyl(u - .2f, 2.2f, v, .38f, .05f, C("#e0cf9a"), 14); m.Cyl(u - .2f, 2.24f, v, .21f, .2f, C("#e0cf9a"), 12); foreach (int s in new[] { -1, 1 }) { m.Tube(u - .1f, 1.1f, v + s * .2f, u + .45f, 1.1f, v + s * .2f, .13f, .12f, C("#b8a888"), 6); m.Tube(u + .45f, 1.1f, v + s * .2f, u + .48f, .6f, v + s * .2f, .1f, .08f, C("#e8e2d4"), 6); m.Tube(u - .2f, 1.75f, v + s * .38f, u + .2f, 1.3f, v + s * .35f, .09f, .08f, co, 6); } m.Tube(u + .6f, .6f, v + .55f, u + .1f, 1.55f, v + .45f, .025f, .025f, wood, 5);
                m.Ex(u, v, 2.5f, "Jeremy Bentham", "Faydacı filozof, 1832'de öldü. Vasiyetiyle iskeleti kendi giysileri içinde sergileniyor; başı mumdan."); }
            // Petrie vitrini
            { float u = 9.5f, v = 4, y = m.Case(u, v, 1.6f, 3.2f, 2.3f, wood); Color[] pc = { C("#b5653a"), C("#3aa3a0"), C("#d9b97a"), C("#8a3f2a"), C("#e0cfa0") }; for (int k = 0; k < 6; k++) { float b = v - 1.25f + k * .5f; m.Cyl(u, y, b, .1f, .25f, pc[k % 5], 10, 1.7f); m.Cyl(u, y + .25f, b, .17f, .2f, pc[k % 5], 10, .45f); m.Cyl(u, y + .45f, b, .08f, .1f, pc[k % 5], 10, 1.4f); } m.Ex(u, v, 2.7f, "Petrie Mısır koleksiyonu", "80 bin parça. Dünyanın bilinen en eski dokuma elbisesi, 5 bin yıllık Tarkhan elbisesi de burada."); }
            m.Books(0, -11.5f, -3, MF, 5.2f, wood); m.Books(0, 3, 11.5f, MF, 5.2f, wood); m.Paint(0, 0, 2.2f, 1.9f, 2.4f, 0, 31); m.Ex(0, -12, 2.4f, "Kuruluş", "1826: İngiltere'de dine bakmadan öğrenci alan ilk üniversite. 1878'de kadınlara eşit diploma verdi.");
            // okuma masaları
            foreach (int s in new[] { -1, 1 }) { float u = s * 8, v = -6; m.BoxC(u, .95f, v, 4.4f, .1f, 1.6f, wd2); foreach (float a in new[] { -2f, 2 }) m.BoxC(u + a, MF, v, .12f, .7f, 1.3f, wood); m.Solid(u, v, 4.4f, 1.6f, 1.6f); foreach (float a in new[] { -1.2f, 1.2f }) { m.Cyl(u + a, 1.05f, v, .1f, .06f, C("#c9a24a"), 8); m.Cyl(u + a, 1.1f, v, .02f, .35f, C("#c9a24a"), 5); m.BoxC(u + a, 1.42f, v, .5f, .1f, .2f, C("#2f7a4a")); m.Box(m.glow, u + a - .22f, 1.4f, v - .08f, u + a + .22f, 1.42f, v + .08f, C("#fff0c4")); m.BoxC(u + a, 1.05f, v + .5f, .5f, .04f, .32f, C("#f4f1e8")); m.BoxC(u + a * .4f, 1.05f, v - .45f, .42f, .03f, .3f, C("#8a8f94")); m.BoxC(u + a * .4f, 1.05f, v - .3f, .42f, .28f, .03f, C("#3a3f44")); } }
            for (int s = 1; s <= 2; s++) { m.Pilasters(s, -11, 11, 5, .8f, .3f, wh, gr); foreach (float a in new[] { -8.2f, -2.8f, 8.3f }) { m.Wall(s, a - 1.1f, 2.4f, a + 1.1f, 4.4f, 0, .12f, gr); m.Wall(s, a - .55f, 2.7f, a - .2f, 3.9f, .12f, .24f, mb); m.Wall(s, a + .15f, 2.6f, a + .55f, 4.1f, .12f, .26f, mb); } }
            m.Bench(-4, 10.5f, false); m.Bench(4, 10.5f, false); m.Guest(-7.4f, 5, -9.5f, 4); m.Guest(2.6f, 2, 0, 0); m.Guest(7.4f, 3, 9.5f, 4);
            var lp = new[] { (-5, 8f), (5, 8f), (4.6f, -4.4f), (4, -8.6f), (-4, -8.6f), (-4.6f, -4.4f) }; m.Loop(0, 1.2f, lp); m.Loop(2, 1, lp); m.Loop(4, 1.3f, lp); m.Lamp(0, 8, 0, 18, .5f, "#fff6e6");
        }
    }
}
