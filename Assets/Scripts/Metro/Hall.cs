using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Sokaktan inilen istasyon salonu (JS: accFrame, buildHall, hallReg, stairY). Girişe göre o anda kurulur, çıkınca silinir:
    /// merdiven → bilet salonu → turnikeler → yürüyen merdiven (derin değilse) ya da asansör → koridor → peron kapısı.
    /// Yerel koordinat: u = istasyon yönü (D), v = giriş tarafı (S); orijin perondaki giriş noktası.
    /// </summary>
    public class Hall
    {
        public const float Y = Metro.HALLY, PH = 3.6f, GU = -16;

        public class Frame
        {
            public int a; public Metro.Acc A; public Metro.Stn st; public Vector2 D, S; public float ox, oz, v0, E0, Py;
            public Vector2 ToLoc(float x, float z) { float dx = x - ox, dz = z - oz; return new Vector2(dx * D.x + dz * D.y, dx * S.x + dz * S.y); }
            public Vector2 ToW(float u, float v) => new Vector2(ox + D.x * u + S.x * v, oz + D.y * u + S.y * v);
        }
        public static Frame AccFrame(int a)
        {
            var A = Metro.ACC[a]; var st = Metro.STN[A.st]; var D = new Vector2(st.dir.x, st.dir.z); var S = new Vector2(A.sv.x, A.sv.z);
            float hw = st.pc + 2.1f, v0 = A.lat - hw;
            return new Frame { a = a, A = A, st = st, D = D, S = S, ox = st.x + D.x * A.al + S.x * hw, oz = st.z + D.y * A.al + S.y * hw, v0 = v0, E0 = Mathf.Max(v0 + 1, 3.4f), Py = st.y };
        }
        /// <summary>Sokaktan inen merdivenin basamak yüksekliği. JS: stairY.</summary>
        public static float StairY(float u) => u >= 2.1f ? .25f : Y + (Mathf.Max(u, -8) + 8) / 10.1f * (.25f - Y);

        public class Reg { public string kind; public float u0, u1, v0, v1, belt; public System.Func<float, float> f; public bool lift; public int lane; }
        public class Lift { public float y, tgt, wait, top, bot; public Transform cab; public List<(GameObject m, float y)> doors = new List<(GameObject, float)>(); }
        public class Pad { public Transform m; public float c, o; public int q; }
        public class Walker { public Person p; public int side, dir; public float u, v, sp, ph; }

        public int a; public Frame F; public readonly List<Reg> R = new List<Reg>(); public GameObject g;
        public readonly List<Pad> pads = new List<Pad>(); public Lift lift; public readonly List<Walker> ppl = new List<Walker>(); public bool esc; public float uc0;
        readonly List<Object> own = new List<Object>();

        public Reg At(float u, float v, float y, bool any = false)
        {
            Reg best = null; float bd = 1e9f;
            foreach (var r in R)
            {
                if (u < r.u0 || u > r.u1 || v < r.v0 || v > r.v1) continue;
                float f = r.lift ? lift.y : r.f(u), d = Mathf.Abs(f - y);
                if ((any || (f <= y + .75f && f >= y - 1.05f)) && d < bd) { bd = d; best = r; }
            }
            return best;
        }
        public float FloorOf(Reg r, float u) => r.lift ? lift.y : r.f(u);

        public void Dispose() { foreach (var o in own) if (o) Object.Destroy(o); Object.Destroy(g); }

        static readonly string[] ADS = { "#e94e3c", "#2d7dd2", "#f4b400", "#3aa655", "#8e44ad", "#ff7f50", "#1abc9c" };
        static Material glowMat;

        public static Hall Build(int a)
        {
            var H = new Hall { a = a, F = AccFrame(a) };
            var F = H.F; var st = F.st; var A = F.A; var L = Metro.LINES[st.line]; var D = F.D; var S = F.S;
            float v0 = F.v0, E0 = F.E0, Py = F.Py, drop = Y - Py; bool esc = drop <= 28; float run = esc ? Mathf.Max(4.5f, drop * 1.6f) : 0;
            H.esc = esc;
            var g = H.g = new GameObject("Istasyon salonu " + st.name); var gt = g.transform;
            Geo U = new Geo(), Gw = new Geo(); float rot = Mathf.Atan2(-D.y, D.x);
            Color C(string h) => Ct.Hex(h);
            void bx(Geo G, float u0, float u1, float w0, float w1, float y0, float y1, string c)
            { var p = F.ToW((u0 + u1) / 2, (w0 + w1) / 2); G.OBox(p.x, p.y, u1 - u0, w1 - w0, rot, y0, y1, C(c)); }
            void reg(string kind, float u0, float u1, float w0, float w1, System.Func<float, float> f, float belt = 0, bool lf = false, int lane = 0) =>
                H.R.Add(new Reg { kind = kind, u0 = u0, u1 = u1, v0 = w0, v1 = w1, f = f, belt = belt, lift = lf, lane = lane });
            void sign(string text, string bg, string fg, float u, float v, float y, float w, float h, float nu, float nv)
            { var p = F.ToW(u, v); Sign.Make(gt, text, C(bg), C(fg), p.x, y, p.y, Mathf.Atan2(D.x * nu + S.x * nv, D.y * nu + S.y * nv), w, h, Metro.UL, true); }   // TfL tabelası: Johnston benzeri yazı
            long s0 = (long)a * 9301 + 49297; float rnd() { s0 = (s0 * 9301 + 49297) % 233280; return s0 / 233280f; }
            float H1 = Mathf.Max(v0 + 7, E0 + 4.2f);
            const string WALL = "#ece4cf", TILE = "#aaa397", CEIL = "#e6dfcf", LAMP = "#fff3d6";

            // 1) sokaktan inen merdiven
            reg("stair", -8.05f, 2.65f, v0 - 1.05f, v0 + 1.05f, StairY);
            const int N = 34;
            for (int k = 0; k < N; k++) { float ua = 2.1f - k * 10.1f / N, ub = ua - 10.1f / N, top = StairY((ua + ub) / 2) + .07f; bx(U, ub, ua, v0 - 1.2f, v0 + 1.2f, top - .45f, top, "#8b8781"); bx(Gw, ub, ub + .06f, v0 - 1.2f, v0 + 1.2f, top, top + .012f, "#e8c21a"); }
            bx(U, 2.1f, 2.6f, v0 - 1.2f, v0 + 1.2f, -.2f, .25f, "#8b8781");
            for (int k = 0; k < 10; k++)
            {
                float ua = 2.1f - k * 1.01f, ub = ua - 1.01f, yt = A.bld ? 5.6f : Mathf.Min(StairY(ua) + 3.3f, 1.25f), yb = StairY(ub) - .5f;
                foreach (int q in new[] { -1, 1 }) bx(U, ub, ua, v0 + q * 1.2f - (q < 0 ? .3f : 0), v0 + q * 1.2f + (q > 0 ? .3f : 0), yb, yt, WALL);
                float c = StairY(ub) + 3.3f; if (c < .02f && !A.bld) bx(U, ub, ua, v0 - 1.5f, v0 + 1.5f, c, c + .25f, CEIL);
            }
            {
                // tırabzanlar ve hat renginde şerit (eğik kutular)
                float sl = (.25f - Y) / 10.1f, ang = Mathf.Atan(sl), len = 10.1f / Mathf.Cos(ang);
                var rm = CityAssets.Mat(Ct.Hex(0x30343a)); var sm = Sign.Unlit(Ct.Hex(L.col)); H.own.Add(rm);
                foreach (int q in new[] { -1, 1 })
                    foreach (var (m, dy, w, sy, sz) in new[] { (rm, .9f, 1.15f, .07f, .08f), (sm, 1.3f, 1.205f, .25f, .02f) })
                    {
                        var b = Person.Bx(gt, len, sy, sz, m, 0, 0, 0); var p = F.ToW(-2.95f, v0 + q * w);
                        b.SetPositionAndRotation(Ct.W(p.x, StairY(-2.95f) + dy, p.y), Ct.Yaw(rot) * Quaternion.Euler(0, 0, ang * Mathf.Rad2Deg));
                    }
            }
            if (!A.bld) bx(U, -4.2f, -2.1f, v0 - 1.5f, v0 + 1.5f, 0, .24f, CEIL);
            bx(Gw, A.bld ? -8.4f : -2.1f, 2.7f, v0 - 1.5f, v0 + 1.5f, 6, 6.05f, "#cfe0f2"); bx(Gw, 2.6f, 2.7f, v0 - 1.2f, v0 + 1.2f, -.2f, 3.4f, "#dfe9f5");
            sign("Way out ↑ Street", "#ffd300", "#111111", -7.62f, v0 + 3.2f, Y + 2.4f, 3.2f, .55f, 1, 0);

            // 2) bilet salonu
            reg("hallA", -15.45f, -7.95f, v0 - 2, H1, _ => Y); reg("hallB", -30.05f, -16.55f, v0 - 2, H1, _ => Y);
            bx(U, -30.4f, -7.6f, v0 - 2.4f, H1 + .4f, Y - .3f, Y, TILE); bx(U, -30.4f, -7.6f, v0 - 2.4f, H1 + .4f, Y + 3.8f, Y + 4.05f, CEIL);
            for (float u = -28; u <= -10; u += 4) foreach (float w in new[] { v0 + .6f, (v0 + H1) / 2, H1 - 1.2f }) bx(Gw, u - 1.3f, u + 1.3f, w - .1f, w + .1f, Y + 3.74f, Y + 3.8f, LAMP);
            foreach (var (w0, w1) in new[] { (v0 - 2.55f, v0 - 2.35f), (H1 + .35f, H1 + .55f) }) { bx(U, -30.4f, -7.6f, w0, w1, Y - .3f, Y + 4, WALL); bx(U, -30.4f, -7.6f, w0 - .02f, w1 + .02f, Y + 1.15f, Y + 1.45f, L.css); }
            bx(U, -7.75f, -7.6f, v0 - 2.4f, v0 - 1.2f, Y - .3f, Y + 4, WALL); bx(U, -7.75f, -7.6f, v0 + 1.2f, H1 + .4f, Y - .3f, Y + 4, WALL); bx(U, -7.75f, -7.6f, v0 - 1.2f, v0 + 1.2f, StairY(-8) + 3.3f, Y + 4, WALL);
            // turnikeler
            var lanes = new List<float>();
            for (int k = 0; k < 5; k++) { float c = v0 - .5f + 1.5f * k; lanes.Add(c); reg("gate", GU - .56f, GU + .56f, c - .38f, c + .38f, _ => Y, 0, false, k); }
            bx(U, GU - .12f, GU + .12f, v0 - 2.35f, v0 - 1, Y, Y + 1.3f, "#86a9bc"); bx(U, GU - .12f, GU + .12f, v0 + 6, H1 + .35f, Y, Y + 1.3f, "#86a9bc");
            for (int k = 0; k < 4; k++) { float w0 = lanes[k] + .5f, w1 = w0 + .5f; bx(U, GU - .55f, GU + .55f, w0, w1, Y, Y + 1.05f, "#2e3238"); bx(Gw, GU - .5f, GU + .5f, w0 + .05f, w1 - .05f, Y + 1.05f, Y + 1.075f, "#3fd27f"); bx(Gw, GU + .2f, GU + .45f, w0 + .1f, w1 - .1f, Y + 1.075f, Y + 1.13f, "#ffd300"); }
            foreach (int k in new[] { 0, 4 }) { float w0 = k != 0 ? lanes[4] + .5f : lanes[0] - .85f, w1 = w0 + .35f; bx(U, GU - .55f, GU + .55f, w0, w1, Y, Y + 1.05f, "#2e3238"); }
            var padM = CityAssets.Mat(Ct.Hex(0xd8342c)); H.own.Add(padM);
            for (int k = 0; k < lanes.Count; k++) foreach (int q in new[] { -1, 1 }) { var m = Person.Bx(gt, .06f, .75f, .44f, padM, 0, 0, 0); H.pads.Add(new Pad { m = m, c = lanes[k], q = q }); }
            sign($"{L.name} line ↓  {(string.IsNullOrEmpty(A.lbl) ? "all trains" : A.lbl)}", L.css, "#ffffff", GU + .6f, v0 + 2.5f, Y + 2.75f, 7, .7f, 1, 0);
            sign("WAY OUT", "#ffd300", "#111111", GU - .6f, v0 + 2.5f, Y + 2.75f, 4, .7f, -1, 0);
            sign(st.name, "#0019a8", "#ffffff", -11.5f, H1 + .33f, Y + 2.6f, 5, .8f, 0, -1);
            sign("UNDERGROUND", "#0019a8", "#ffffff", -11.5f, v0 - 2.33f, Y + 2.3f, 2.6f, .5f, 0, 1);
            for (int k = 0; k < 3; k++) { float u = -13.8f + k * 1.6f; bx(U, u - .6f, u + .6f, H1 - .35f, H1 + .35f, Y, Y + 1.85f, "#2557a7"); bx(Gw, u - .4f, u + .4f, H1 - .37f, H1 - .35f, Y + 1.1f, Y + 1.55f, "#a9e1ff"); }
            sign("Tickets", "#2557a7", "#ffffff", -12.2f, H1 + .32f, Y + 2.05f, 2.4f, .42f, 0, -1);
            { var p = F.ToW(-23, H1 + .3f); LineBoard(gt, H.own, st, 9, p.x, Y + 2.1f, p.y, Mathf.Atan2(-S.x, -S.y)); }

            // 3) aşağı: yürüyen merdiven ya da asansör
            float uc0;
            if (esc)
            {
                float ub = -30 - run; float ey(float u) => Py + (u - ub) / run * drop; uc0 = ub - 6;
                reg("esc", ub, -29.95f, E0 + .45f, E0 + 1.55f, ey, -2.4f); reg("esc", ub, -29.95f, E0 + 2.25f, E0 + 3.35f, ey, 2.4f);
                for (float u = ub; u < -30; u += .4f) { float t = ey(u + .2f); int n = 0; foreach (var (w0, w1) in new[] { (E0 + .4f, E0 + 1.6f), (E0 + 2.2f, E0 + 3.4f) }) bx(U, u, u + .4f, w0, w1, t - .25f, t, (JsRoundI((u - ub) / .4f) + n++) % 2 != 0 ? "#55585e" : "#3c3f44"); }
                for (float u = ub; u < -30; u += 1)
                {
                    float u1 = Mathf.Min(u + 1, -30), y0 = ey(u), y1 = ey(u1);
                    foreach (var (w0, w1) in new[] { (E0, E0 + .4f), (E0 + 1.6f, E0 + 2.2f), (E0 + 3.4f, E0 + 3.8f) }) { bx(U, u, u1, w0, w1, y0 - .3f, y1 + 1, "#cfc8b8"); bx(U, u, u1, w0 + .04f, w0 + .16f, y1 + 1, y1 + 1.07f, "#1c1d20"); bx(U, u, u1, w1 - .16f, w1 - .04f, y1 + 1, y1 + 1.07f, "#1c1d20"); }
                    if (JsRoundI(u - ub) % 3 == 0) bx(Gw, u, u + .25f, E0 + 1.75f, E0 + 2.05f, y1 + 1, y1 + 1.55f, "#fff0c8");
                    foreach (var (w0, w1) in new[] { (E0 - .15f, E0), (E0 + 3.8f, E0 + 3.95f) }) bx(U, u, u1, w0, w1, y0 - .4f, y1 + PH + .3f, WALL);
                    bx(U, u, u1, E0 - .15f, E0 + 3.95f, y1 + PH, y1 + PH + .22f, CEIL);
                    if (JsRoundI(u - ub) % 4 == 1) { bx(Gw, u, u + .9f, E0 - .01f, E0 + .01f, y0 + 1.5f, y0 + 2.4f, ADS[(int)(rnd() * ADS.Length)]); bx(Gw, u, u + .9f, E0 + 3.79f, E0 + 3.81f, y0 + 1.5f, y0 + 2.4f, ADS[(int)(rnd() * ADS.Length)]); }
                }
                bx(U, -30.4f, -30.25f, v0 - 2.4f, E0, Y - .3f, Y + 4, WALL); bx(U, -30.4f, -30.25f, E0 + 3.8f, H1 + .4f, Y - .3f, Y + 4, WALL); bx(U, -30.4f, -30.25f, E0, E0 + 3.8f, Y + PH, Y + 4, WALL);
                sign("Escalators ↓ to platforms", "#0019a8", "#ffffff", -30.22f, E0 + 1.9f, Y + 3.25f, 3.6f, .5f, 1, 0);
                reg("conc", uc0, ub + .05f, .35f, E0 + 3.6f, _ => Py);
                bx(U, uc0 - .4f, ub, .2f, E0 + 3.95f, Py - .3f, Py, TILE); bx(U, uc0 - .4f, ub, .2f, E0 + 3.95f, Py + PH, Py + PH + .25f, CEIL);
                bx(U, uc0 - .55f, uc0 - .4f, .2f, E0 + 3.95f, Py - .3f, Py + PH, WALL); bx(U, uc0 - .4f, ub, E0 + 3.8f, E0 + 3.95f, Py - .3f, Py + PH, WALL);
                bx(U, ub, ub + .15f, 2.85f, E0, Py - .3f, Py + PH, WALL);
                sign("Way out ↑", "#ffd300", "#111111", uc0 - .38f, E0 + 1.9f, Py + 2.6f, 2.6f, .5f, 1, 0);
                for (float u = uc0 + 1; u < ub; u += 3) bx(Gw, u, u + 1.6f, 1.4f, 1.6f, Py + PH - .06f, Py + PH, LAMP);
            }
            else
            {
                uc0 = -30.2f; const float cu0 = -33.2f, cu1 = -30.25f;
                reg("lift", cu0, cu1 + .2f, E0 + .45f, E0 + 3.25f, null, 0, true);
                reg("conc", -30.25f, -24, .35f, E0 + 3.6f, _ => Py);
                foreach (var (w0, w1) in new[] { (E0 + .2f, E0 + .35f), (E0 + 3.35f, E0 + 3.5f) }) bx(U, cu0 - .4f, cu1, w0, w1, Py - .4f, Y + 4, "#77706a");
                bx(U, cu0 - .55f, cu0 - .4f, E0 + .2f, E0 + 3.5f, Py - .4f, Y + 4, "#77706a");
                foreach (float y in new[] { Y, Py })
                {
                    bool top = y == Y;
                    bx(U, -30.4f, -30.25f, top ? v0 - 2.4f : .2f, E0 + .35f, y - .3f, y + (top ? 4 : PH), WALL); bx(U, -30.4f, -30.25f, E0 + 3.35f, top ? H1 + .4f : E0 + 3.95f, y - .3f, y + (top ? 4 : PH), WALL); bx(U, -30.4f, -30.25f, E0 + .35f, E0 + 3.35f, y + 2.5f, y + (top ? 4 : PH), WALL);
                    sign("Lifts " + (top ? "↓ to platforms" : "↑ way out"), top ? "#0019a8" : "#ffd300", top ? "#ffffff" : "#111111", -30.22f, E0 + 1.85f, y + 2.95f, 3, .45f, 1, 0);
                }
                bx(U, -30.25f, -24, .2f, E0 + 3.95f, Py - .3f, Py, TILE); bx(U, -30.25f, -24, .2f, E0 + 3.95f, Py + PH, Py + PH + .25f, CEIL); bx(U, -30.25f, -24, E0 + 3.8f, E0 + 3.95f, Py - .3f, Py + PH, WALL); bx(U, -24, -23.85f, 2.85f, E0 + 3.95f, Py - .3f, Py + PH, WALL);
                // kabin: y=0'da kurulur, kabin nesnesi asansör yüksekliğine taşınır
                Geo Cb = new Geo(), Cg = new Geo();
                bx(Cb, cu0, cu1, E0 + .35f, E0 + 3.35f, -.2f, 0, "#6b6f76"); bx(Cb, cu0, cu1, E0 + .35f, E0 + .45f, 0, 2.7f, "#b8bec6"); bx(Cb, cu0, cu1, E0 + 3.25f, E0 + 3.35f, 0, 2.7f, "#b8bec6"); bx(Cb, cu0 - .1f, cu0, E0 + .35f, E0 + 3.35f, 0, 2.7f, "#b8bec6"); bx(Cb, cu0, cu1, E0 + .35f, E0 + 3.35f, 2.7f, 2.85f, "#9aa0a8");
                bx(Cg, cu0 + .4f, cu1 - .4f, E0 + 1.2f, E0 + 2.5f, 2.64f, 2.7f, LAMP); bx(Cg, cu0 + .5f, cu0 + 1.2f, E0 + .46f, E0 + .5f, 1, 1.6f, L.css);
                var cab = new GameObject("asansor kabini").transform; cab.SetParent(gt, false);
                H.Obj(Cb, "kabin", cab, CityAssets.Plain); H.Obj(Cg, "kabin isik", cab, Glow());
                var dM = CityAssets.Mat(Ct.Hex(0x9aa0a8)); H.own.Add(dM);
                H.lift = new Lift { y = Y, tgt = Y, cab = cab, top = Y, bot = Py };
                foreach (float y in new[] { Y, Py })
                {
                    var m = Person.Bx(gt, .08f, 2.5f, 3, dM, 0, 0, 0); var p = F.ToW(-30.32f, E0 + 1.85f);
                    m.SetPositionAndRotation(Ct.W(p.x, y + 1.25f, p.y), Ct.Yaw(rot)); H.lift.doors.Add((m.gameObject, y));
                }
            }
            H.uc0 = uc0;
            // 4) perona giden koridor
            reg("pass", uc0, 1.3f, .35f, 2.6f, _ => Py);
            bx(U, uc0, 1.7f, .2f, 2.95f, Py - .3f, Py, TILE); bx(U, uc0, 1.7f, .2f, 2.95f, Py + PH, Py + PH + .25f, CEIL); bx(U, esc ? -30 - run : -24, 1.7f, 2.8f, 2.95f, Py - .3f, Py + PH, WALL); bx(U, 1.6f, 1.75f, .2f, 2.95f, Py - .3f, Py + PH, WALL);
            bx(U, uc0, -1.2f, .05f, .2f, Py - .3f, Py + PH, WALL); bx(U, 1.2f, 1.7f, .05f, .2f, Py - .3f, Py + PH, WALL); bx(U, -1.2f, 1.2f, .05f, .2f, Py + 2.6f, Py + PH, WALL);
            bx(U, uc0, 1.7f, 2.78f, 2.8f, Py + 1.1f, Py + 1.4f, L.css); bx(Gw, -1.2f, 1.2f, .3f, .34f, Py, Py + 2.6f, "#ffe6a8");
            for (float u = uc0 + 1; u < 1; u += 3.2f) bx(Gw, u, u + 1.8f, 1.35f, 1.55f, Py + PH - .06f, Py + PH, LAMP);
            for (float u = uc0 + 3; u < -4; u += 7) bx(Gw, u, u + 1.4f, 2.77f, 2.79f, Py + 1.5f, Py + 2.7f, ADS[(int)(rnd() * ADS.Length)]);
            sign($"{L.name} line · {(string.IsNullOrEmpty(A.lbl) ? st.name : A.lbl)}  →", L.css, "#ffffff", -4.5f, 2.77f, Py + 2.75f, 5.5f, .6f, 0, -1);
            sign("Platform", "#0019a8", "#ffffff", 0, .36f, Py + 3.05f, 2.4f, .45f, 0, 1);
            H.Obj(U, "salon", gt, CityAssets.Plain); H.Obj(Gw, "salon isik", gt, Glow());

            // salonda yürüyen yolcular
            for (int k = 0; k < 9; k++)
            {
                var p = Person.Make(gt, ChunkManager.Pick(ChunkManager.SHIRT), ChunkManager.Pick(ChunkManager.PANTS), ChunkManager.Pick(ChunkManager.SKIN), ChunkManager.Pick(ChunkManager.HAIR), true);
                int side = k % 3;
                H.ppl.Add(new Walker { p = p, side = side, u = side == 0 ? -9 - rnd() * 6 : side == 1 ? -18 - rnd() * 11 : uc0 + rnd() * (-uc0 - 2), v = side == 2 ? .9f + rnd() * 1.4f : v0 - 1.5f + rnd() * (H1 - v0), sp = 1.1f + rnd() * .6f, dir = rnd() < .5f ? 1 : -1, ph = rnd() * 6 });
            }
            foreach (var o in g.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = Metro.UL;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return H;
        }

        static int JsRoundI(float v) => Mathf.FloorToInt(v + .5f);
        static Material Glow() => glowMat ? glowMat : glowMat = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { color = Color.white };
        void Obj(Geo G, string name, Transform parent, Material m)
        {
            var o = G.ToObject(name, parent, m, false); if (!o) return;
            own.Add(o.GetComponent<MeshFilter>().sharedMesh);
        }

        // ---------- hat şeması panosu (JS: lineBoard, lineDiagramMat, LDYOU) ----------
        const float LDW = 1536, LDH = 420, LDX0 = 70, LDX1 = LDW - 70, LDY = 300;
        [System.Serializable] class DiagInfo { public float[] x1; }
        static float[] diagX1;
        // Çizginin sağ ucu hatta göre değişir (son durak adları sığsın diye; bkz. Tools/bake_landmarks.js ldx1).
        static float DiagX1(int li)
        {
            if (diagX1 == null)
            {
                var ta = Resources.Load<TextAsset>("Landmarks/Diagrams");
                diagX1 = ta ? JsonUtility.FromJson<DiagInfo>(ta.text).x1 : new float[0];
            }
            return li < diagX1.Length ? diagX1[li] : LDX1;
        }
        static readonly Dictionary<int, Material> diagMats = new Dictionary<int, Material>();
        static Material diagYou, diagFrame;

        /// <summary>
        /// w genişliğinde TfL tarzı şerit harita: hattın tüm durakları, aktarmalar, mevcut durağın üstünde "BURADASINIZ".
        /// Şema dokuları sehir.html'den pişirilir (Tools/bake_landmarks.js → Resources/Landmarks/diag_N.png, diag_you.png).
        /// (x, y, z) şehir koordinatında merkez; ry panonun baktığı yön (Three rotation.y).
        /// </summary>
        static void LineBoard(Transform parent, List<Object> own, Metro.Stn st, float w, float x, float y, float z, float ry)
        {
            int li = st.line; var ids = Metro.LINES[li].ids; int n = ids.Count, k = ids.IndexOf(System.Array.IndexOf(Metro.STN, st));
            float h = w * LDH / LDW, s = w / LDW;
            if (!diagMats.TryGetValue(li, out var dm))
                diagMats[li] = dm = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { mainTexture = Resources.Load<Texture2D>("Landmarks/diag_" + li) };
            if (!diagYou) diagYou = new Material(Shader.Find("Sprites/Default")) { mainTexture = Resources.Load<Texture2D>("Landmarks/diag_you") };
            if (!diagFrame) diagFrame = new Material(Shader.Find("AsfaltSehir/CityUnlit")) { color = Ct.Hex(0x2b2f36) };
            var root = new GameObject("hat semasi " + st.name).transform; root.SetParent(parent, false);
            // Unity Quad'ı yerel -z'ye bakar (Sign.Make gibi): öndeki parçalar -z'de
            Transform Q(string nm, Material m, float qw, float qh, float lx, float ly, float lz)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(o.GetComponent<Collider>()); o.name = nm;
                o.transform.SetParent(root, false); o.transform.localPosition = new Vector3(lx, ly, lz); o.transform.localScale = new Vector3(qw, qh, 1);
                var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                return o.transform;
            }
            Q("sema", dm, w, h, 0, 0, 0);
            Q("cerceve", diagFrame, w + .16f, h + .16f, 0, 0, .01f);
            float mx = (LDX0 + (DiagX1(li) - LDX0) * (n > 1 ? (float)Mathf.Max(0, k) / (n - 1) : .5f) - LDW / 2) * s, my = (LDH / 2 - LDY) * s, ms = w * .085f, px = ms / 256;
            // "BURADASINIZ" dokusu (256 px): halka merkezi (128,170) r≈46 durağın tam üstüne; kırmızı etiket (6–250 × 40–92)
            // JS'teki gibi halkanın üstünde kalırsa durak adını örtüyor → çizginin ve aktarma renklerinin altına alındı
            // aktarma şeritleri (JS: LDY+30+j*17, 11 px) durağın altında; etiket son şeridin altına
            var xs = new HashSet<int>(); foreach (var q in Metro.STN) if (q.name == st.name && q.line != li) xs.Add(q.line);
            float lyB = (LDH / 2 - (LDY + 30 + Mathf.Max(xs.Count, 1) * 17 + 6) - 26 * ms / 256 / s / 2) * s, lxB = mx;
            if (xs.Count >= 3)
            {   // üç ve fazla şeritte alt kenardaki açıklamaya biner: şeritlerin yanına (son durakta soluna)
                float lw = 244 * ms / 256 / s;   // etiket genişliği, şema pikseli
                lxB = mx + (k == n - 1 ? -1 : 1) * (14 + 8 + lw / 2) * s; lyB = (LDH / 2 - (LDY + 30 + (xs.Count * 17 - 6) / 2f)) * s;
            }
            Part("buradasiniz halka", 78, 120, 178, 220, mx, my);
            Part("buradasiniz yazi", 6, 40, 250, 92, lxB, lyB);
            void Part(string nm, float u0, float v0, float u1, float v1, float cx, float cy)
            {
                var o = new GameObject(nm); o.transform.SetParent(root, false); o.transform.localPosition = new Vector3(cx, cy, -.02f);
                float hw = (u1 - u0) / 2 * px, hh = (v1 - v0) / 2 * px;
                var m = new Mesh
                {
                    vertices = new[] { new Vector3(-hw, -hh), new Vector3(hw, -hh), new Vector3(hw, hh), new Vector3(-hw, hh) },
                    uv = new[] { new Vector2(u0 / 256, 1 - v1 / 256), new Vector2(u1 / 256, 1 - v1 / 256), new Vector2(u1 / 256, 1 - v0 / 256), new Vector2(u0 / 256, 1 - v0 / 256) },
                    triangles = new[] { 0, 2, 1, 0, 3, 2 }
                };
                o.AddComponent<MeshFilter>().sharedMesh = m; own.Add(m);
                var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = diagYou; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            root.SetPositionAndRotation(Ct.W(x, y, z), Ct.Yaw(ry));
        }
    }
}
