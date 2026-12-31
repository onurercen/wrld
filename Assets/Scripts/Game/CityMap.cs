using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// M ile açılan şehir haritası (JS: #big, openMap/closeMap/drawBig, drawView(big=true), drawBlip, BLIP lejantı).
    /// Tekerlek ya da +/− yakınlaştırır, sürükleyince kaydırır, tıklayınca waypoint koyar/kaldırır, L lejant, M/Esc kapatır.
    /// Harita açıkken oyun durur (JS: paused()). warp() JS'te özdeşlik olduğundan dönüşüm doğrusal.
    /// Köşedeki dönen mini harita (JS: drawMini, drawView(big=false)) da burada: 2x çözünürlüklü dokuya çizilir,
    /// MiniMap shader'ıyla daire biçiminde kırpılıp sarı çerçeveyle gösterilir.
    /// </summary>
    public class CityMap : MonoBehaviour
    {
        public static bool Open;
        static bool legend = true;
        float cx, cz, s = 1;
        bool dragging; Vector2 dragLast, dragStart;
        bool relock;
        PlayerController pl;
        readonly Painter g = new Painter();
        const float HEAD = 48, FOOT = 30;

        Rect Canvas => new Rect(0, HEAD, Screen.width, Screen.height - HEAD - FOOT);
        float PX => pl.inCar && pl.pcar != null ? pl.pcar.x : pl.x;
        float PZ => pl.inCar && pl.pcar != null ? pl.pcar.z : pl.z;

        void Start() { if (!GetComponent<MapUI>()) gameObject.AddComponent<MapUI>(); }
        void Update()
        {
            if (!pl) pl = FindAnyObjectByType<PlayerController>();
            if (!pl) return;
            Waypoint.Tick(pl);
            Gps.Tick(pl);
            bool kM = Input.GetKeyDown(KeyCode.M);
            if (Open)
            {
                if (kM) { CloseMap(); return; }   // Esc: PauseMenu kapatır
                if (Input.GetKeyDown(KeyCode.L)) legend = !legend;
                if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus)) s *= 1.25f;
                if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) s /= 1.25f;
            }
            else if (kM && !Hud.Busy) OpenMap();
        }

        void LateUpdate()
        {
            using var _perf = Perf.Map.Auto();
            if (!Open && pl && (miniT += Time.unscaledDeltaTime) >= .08f) { miniT = 0; RenderMini(); }
            // kapattıktan sonra fareyi yeniden kilitle (JS: lock); CameraRig'in aynı karedeki Esc'i bırakmasından sonra
            if (relock) { relock = false; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        public void OpenMap()
        {
            Open = true; dragging = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            cx = PX; cz = PZ; s = Canvas.width / 900;
            Time.timeScale = 0;
        }

        public void CloseMap() { Open = false; dragging = false; Time.timeScale = 1; relock = true; }

        void OnDisable() { if (Open) { Open = false; Time.timeScale = 1; } }

        // ---------- mini harita ----------
        public const float MINI = 150; const int MDPR = 2;
        RenderTexture mini; static Material miniMat; float miniT, miniRot;
        /// <summary>Mini haritanın ekrandaki yeri (GUI pikseli, sol üst 0; HudUI ölçeğiyle).</summary>
        public static Rect MiniRect { get { float k = HudUI.Scale; return new Rect(Screen.width - (14 + MINI) * k, 14 * k, MINI * k, MINI * k); } }
        /// <summary>HudUI için: mini harita dokusu, çerçeve malzemesi, dönüş (K harfinin yeri).</summary>
        public Texture MiniTex => mini;
        public Material MiniMat => miniMat ? miniMat : (miniMat = new Material(Shader.Find("AsfaltSehir/MiniMap")));
        public float MiniRot => miniRot;

        void RenderMini()
        {
            int N = (int)(MINI * MDPR);
            if (!mini) { mini = new RenderTexture(N, N, 0, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "MiniHarita" }; mini.Create(); }
            var cam = Camera.main;
            if (cam)
            {   // kameranın baktığı yön yukarıda (JS: th = -π/2 - atan2(dz, dx))
                var f = cam.transform.forward; float dx = f.x, dz = -f.z;
                if (dx * dx + dz * dz > 1e-6f) miniRot = -Mathf.PI / 2 - Mathf.Atan2(dz, dx);
            }
            var prev = RenderTexture.active; RenderTexture.active = mini;
            GL.Clear(false, true, H("#222222"));
            Painter.Target = new Vector2(N, N);
            g.Reset(); g.Translate(N / 2f, N / 2f); g.Rotate(miniRot); g.Translate(-N / 2f, -N / 2f);
            Painter.BeginBatch();
            DrawView(0, 0, N, N, PX, PZ, N / 380f, false, MDPR, miniRot);
            Painter.EndBatch();
            g.Reset(); Painter.Target = null; RenderTexture.active = prev;
        }

        void OnDestroy() { if (mini) mini.Release(); }

        // ---------- çizim ----------
        // ---------- büyük harita (dokuya çizilir; MapUI gösterir, yazıları uGUI metni olarak koyar) ----------
        /// <summary>Görünümü w×h piksellik dokuya çiz; yazılar labels'a toplanır (JS: drawBig → drawView(big=true)).</summary>
        internal void RenderBig(RenderTexture rt, List<Painter.Label> labels)
        {
            if (!pl) return;
            float w = rt.width, h = rt.height;
            s = Clamp(s, w / 3500, w / 200);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            GL.Clear(false, true, H("#596069"));
            Painter.Target = new Vector2(w, h); labels.Clear(); Painter.Collect = labels; Painter.Angle = 0;
            g.Reset(); Painter.BeginBatch();
            DrawView(0, 0, w, h, cx, cz, s, true, 1, 0);
            Painter.EndBatch();
            g.Reset(); Painter.Target = null; Painter.Collect = null; RenderTexture.active = prev;
        }
        /// <summary>Lejant ikonları: 22 px genişliğinde sütun, satır başına row px (LEG sırasıyla).</summary>
        internal void RenderLegendIcons(RenderTexture rt, float row)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            GL.Clear(false, true, new Color(0, 0, 0, 0));
            Painter.Target = new Vector2(rt.width, rt.height); g.Reset(); rot = 0; rtMode = true;
            float k = rt.width / 22f; Painter.BeginBatch();
            for (int i = 0; i < LEG.Length; i++) Blip(LEG[i].k, 11 * k, (i + .5f) * row * k, 9.5f * k);
            Painter.EndBatch(); g.Reset(); Painter.Target = null; RenderTexture.active = prev;
        }
        /// <summary>Görünüm durumu (değişince yeniden çizilir).</summary>
        internal Vector4 View => new Vector4(cx, cz, s, legend ? 1 : 0);
        internal bool Legend { get => legend; set => legend = value; }
        internal void Pan(float dx, float dy) { cx -= dx / s; cz -= dy / s; }
        internal void Zoom(float k) { s *= k; }
        internal void Recenter() { cx = PX; cz = PZ; }
        /// <summary>Haritada (px, py) noktasına tıklandı (w×h piksellik görünüm): waypoint koy / kaldır.</summary>
        internal void ClickAt(float px, float py, float w, float h) => Waypoint.Set(cx + (px - w / 2) / s, cz + (py - h / 2) / s, 16 / s, PX, PZ);

        static readonly Regex WaterLab = new Regex("^(Thames|North Dock|South Dock|Regent's Canal)$");
        /// <summary>Etiket bir semt ya da su mu (binası/kapısı olan bir yer değil).</summary>
        public static bool IsArea(string n) => WaterLab.IsMatch(n) || AreaLab.IsMatch(n) || n == "Roehampton" || n == "Wimbledon";
        static readonly Regex AreaLab = new Regex("^(Chelsea|Battersea|Fulham|Putney|Barnes|Lambeth|Isle of Dogs|Greenwich|Rotherhithe|Limehouse|Greenwich Peninsula|Brixton|Stockwell|Clapham|Croydon|Streatham|Thornton Heath|Brentford|Norwood|Selhurst|Norbury|Beckenham|Wandsworth|Camberwell|Peckham|Dulwich|Lewisham|Brockley)$");
        static readonly Color OL = new Color(0, 0, 0, .72f);
        static readonly Dictionary<string, Color> HC = new Dictionary<string, Color>();
        static Color H(string s) { if (!HC.TryGetValue(s, out var c)) HC[s] = c = Ct.Hex(s); return c; }

        float ox, oy, W, Hh, qcx, qcz, qs, dpr = 1, rot; bool big = true, rtMode;
        Vector2 Q(float x, float z) => new Vector2(ox + W / 2 + (x - qcx) * qs, oy + Hh / 2 + (z - qcz) * qs);
        void R(float x0, float z0, float x1, float z1)
        {
            var a = Q(x0, z0); var b = Q(x1, z1);
            g.FillRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
        }
        bool Vis(Vector2 p) => p.x > ox - 30 && p.x < ox + W + 30 && p.y > oy - 30 && p.y < oy + Hh + 30;
        void Lab(string t, float x, float y, Color col) => Painter.TextAbs(t, x, y, 13, FontStyle.Bold, col, false, new Color(0, 0, 0, .75f));

        /// <summary>JS: drawView(g, W, H, cx, cz, s, big, dpr, rot). Mini haritada (big=false) yazı yok, ikonlar küçük, arabalar nokta.</summary>
        void DrawView(float x0, float y0, float w, float h, float cx, float cz, float s, bool bigV, float dp, float rt)
        {
            ox = x0; oy = y0; W = w; Hh = h; qcx = cx; qcz = cz; qs = s; big = bigV; dpr = dp; rot = rt; rtMode = !bigV;
            g.Fill = H("#5a606b"); g.FillRect(ox, oy, W, Hh);
            float hw = W / 2 / s + 40, hh = Hh / 2 / s + 40;
            int i0 = Mathf.FloorToInt((cx - hw) / B), i1 = Mathf.FloorToInt((cx + hw) / B), j0 = Mathf.FloorToInt((cz - hh) / B), j1 = Mathf.FloorToInt((cz + hh) / B);
            var shops = new List<(int, int, string)>();
            var WC = H("#3d6f99");
            Color pave = H("#8a8274"), green = H("#3f8a45");

            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                {
                    var f = GetBlockInfo(i, j);
                    if (f.kind == BlockKind.Out)
                    {
                        g.Fill = H("#35553a"); ChunkManager.OutRect(i, j, out float a, out float b, out float c, out float d); R(a, b, c, d); continue;
                    }
                    g.Fill = pave;
                    if (Net.HWP(i, j)) R(i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW);
                    if (Net.VWP(i, j)) R(i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW);
                    if (Net.RivN(i, j) || Net.ShoreNode(i, j)) R(i * B - RW, j * B - RW, i * B + RW, j * B + RW);
                    if (f.kind == BlockKind.Water) continue;
                    bool gp = f.lm == "cpark" || f.lm == "rpark" || f.lm == "gpark" || f.lm == "vpark";
                    Color bc = f.shop != null ? H("#3a3440") : f.park || gp ? green : f.lm != null ? H("#4a4638") : f.d > .62f ? H("#21252c") : f.d > .42f ? H("#2a2e35") : H("#33373e");
                    g.Fill = bc; R(i * B + RW, j * B + RW, (i + 1) * B - RW, (j + 1) * B - RW);
                    if (f.shop != null) shops.Add((i, j, f.shop));
                    if (Net.HRem(i, j))
                    {
                        g.Fill = Net.RailAH(i, j) ? H("#6e675d") : Net.PEDH.Contains((i, j)) ? pave : HP(i, j) && HP(i, j - 1) ? green : Net.MewsH(i, j) ? bc : H("#3b4a3e");
                        R(i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW);
                    }
                    if (Net.VRem(i, j))
                    {
                        g.Fill = Net.RailAV(i, j) ? H("#6e675d") : Net.PEDV.Contains((i, j)) ? pave : HP(i, j) && HP(i - 1, j) ? green : Net.MewsV(i, j) ? bc : H("#3b4a3e");
                        if (Net.PEDN.Contains((i, j))) R(i * B - RW, j * B - RW, i * B + RW, j * B + RW);
                        R(i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW);
                    }
                    if (Net.ParkNode(i, j)) { g.Fill = green; R(i * B - RW, j * B - RW, i * B + RW, j * B + RW); }
                    else if (Net.DeadNode(i, j)) { g.Fill = bc; R(i * B - RW, j * B - RW, i * B + RW, j * B + RW); }
                }

            if (StreetZone.On)
            {   // organik sokak bölgesi: iç zemin düz, sokaklar gerçek genişliğinde (caddeler aşağıda üstüne çizilir)
                StreetZone.Ready(); g.Fill = H("#33373e"); R(StreetZone.X0 + RW, StreetZone.Z0 + RW, StreetZone.X1 - RW, StreetZone.Z1 - RW);
                foreach (var S in StreetZone.Streets) { g.Round = true; g.Stroke = H("#5a606b"); g.LineWidth = 2 * S.hw * s; StrokePoly(S.p, S.hw); }
                foreach (var mw in StreetZone.Mews) { g.Stroke = H("#4a4b52"); g.LineWidth = 2 * mw.hw * s; StrokePoly(new[] { mw.a, mw.b }, mw.hw); }
                foreach (var q in StreetZone.Squares) { g.Fill = green; R(q.r.x, q.r.y, q.r.z, q.r.w); }
            }
            foreach (var st in SITES)   // stad alanı ve sahası
            {
                if (st.X1 < cx - hw || st.X0 > cx + hw || st.Z1 < cz - hh || st.Z0 > cz + hh) continue;
                g.Fill = H("#4a4638"); R(st.X0 + RW, st.Z0 + RW, st.X1 - RW, st.Z1 - RW); g.Fill = green; R(st.Cx - 52.5f, st.Cz - 34, st.Cx + 52.5f, st.Cz + 34);
            }

            // Thames, rıhtımlar, köprüler, Regent's Canal
            g.Round = true; g.Stroke = WC; g.LineWidth = 2 * HWR * s;
            StrokePoly(RS, HWR);
            g.Fill = WC; foreach (var d in DOCKS) R(d.xMin, d.yMin, d.xMax, d.yMax);
            g.Fill = H("#5a606b");
            foreach (var b in Landmarks.Bridges) { if (b.o == "v") R(b.c - RW, b.a, b.c + RW, b.b); else R(b.a, b.c - RW, b.b, b.c + RW); }
            g.Fill = WC; R(Net.CAM.xMin, Net.CAM.yMin, Net.CAM.xMax, Net.CAM.yMax);
            g.Fill = pave; R(-RW - 64, Net.CAM.yMin - 1, RW - 64, Net.CAM.yMax + 1);

            // çapraz caddeler ve göbekli kavşaklar
            g.Stroke = H("#5a606b"); g.LineWidth = 2 * RW * s;
            foreach (var A in Net.AVE) foreach (var run in A.roadRuns) StrokePoly(run, RW);
            g.Stroke = pave; foreach (var A in Net.AVE) foreach (var run in A.pedRuns) StrokePoly(run, RW);   // yaya caddesi (kısmı)
            foreach (var rb in Net.RBS)
            {
                var q = Q(rb.x, rb.z);
                g.Fill = H("#5a606b"); g.BeginPath(); g.Arc(q.x, q.y, Net.RO * s, 0, 7); g.FillPath();
                g.Fill = green; g.BeginPath(); g.Arc(q.x, q.y, Net.RI * s, 0, 7); g.FillPath();
            }

            // teleferik (Unity'ye özel): iki terminal arası kesikli çizgi
            if (CableCar.Ready)
            {
                CableCar.Layout(); var a = Q(CableCar.W0.x, CableCar.W0.y); var b = Q(CableCar.W1.x, CableCar.W1.y);
                g.Stroke = H("#e8f7fb"); g.LineWidth = 2.2f * dpr; g.DashLine(a.x, a.y, b.x, b.y, 5 * dpr, 3.5f * dpr);
                foreach (var q in new[] { a, b }) { g.Fill = H("#1d9bb0"); g.BeginPath(); g.Arc(q.x, q.y, 3.5f * dpr, 0, 7); g.FillPath(); }
            }

            // Tramlink (Unity'ye özel): yol ekseninde yeşil çizgi
            var TL = Tramlink.I;
            if (TL != null && TL.Ready)
            {
                g.Round = true; g.Stroke = H("#2f4a00"); g.LineWidth = Mathf.Max(3.4f * dpr, 3.2f * s); StrokePoly(TL.MapLine, 4);
                g.Stroke = H("#84bd00"); g.LineWidth = Mathf.Max(2 * dpr, 2.2f * s); StrokePoly(TL.MapLine, 4);
            }

            // yüklü bloklardaki binaların taban izleri
            if (s > .3f && ChunkManager.I)
            {
                g.Fill = H("#8e97a6");
                foreach (var ch in ChunkManager.I.Chunks)
                {
                    if (ch.park || Mathf.Abs((ch.i + .5f) * B - cx) > hw + B || Mathf.Abs((ch.j + .5f) * B - cz) > hh + B) continue;
                    foreach (var b in ch.cols)
                    {
                        if (b.h < 6 || b.round) continue;
                        g.BeginPath();
                        foreach (var (u, v) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                        {
                            float lx = u * b.hw, lz = v * b.hd; var q = Q(b.cx + lx * b.c + lz * b.s, b.cz - lx * b.s + lz * b.c);
                            g.LineTo(q.x, q.y);
                        }
                        g.FillPath();
                    }
                }
            }

            // GPS rotası (pembe; koyu kenarlı): oyuncudan waypoint'e en kısa yol
            if (Gps.Path.Count > 1)   // görev rotası yeşil
            {
                float lw = Mathf.Max(3.2f * dpr, RW * 1.1f * s);
                g.Round = true;
                g.Stroke = H(Gps.ForMission ? "#0d5a2c" : "#6b0f45"); g.LineWidth = lw + 2 * dpr; StrokePoly(Gps.Path, RW);
                g.Stroke = H(Gps.ForMission ? "#3ee07a" : "#ff4fb0"); g.LineWidth = lw; StrokePoly(Gps.Path, RW);
            }

            // tekne yarışı: kalan parkur, kapılar, rakipler
            if (BoatRace.On)
            {
                var G = Course.Gates; raceLine.Clear(); float a = BoatRace.Me.s, b = Course.FinishS; for (float q = a; q < b; q += 12) raceLine.Add(Thames.At(q)); if (a < b) raceLine.Add(Thames.At(b));
                g.Round = true; g.Stroke = H("#0d3a5a"); g.LineWidth = 5 * dpr; StrokePoly(raceLine, 4); g.Stroke = H("#bfeaff"); g.LineWidth = 2.6f * dpr; StrokePoly(raceLine, 4);
                for (int k = BoatRace.next; k < G.Length; k++) { var q = Q(G[k].p.x, G[k].p.y); g.Fill = k == BoatRace.next ? H("#ffd02e") : k == G.Length - 1 ? Color.white : H("#e4541c"); g.BeginPath(); g.Arc(q.x, q.y, (k == BoatRace.next ? 5 : 3.5f) * dpr, 0, 7); g.FillPath(); }
                for (int k = 0; k < RiverWorld.ME; k++) { var m = RiverWorld.I.boats[k].sim; var q = Q(m.x, m.z); g.Fill = H("#ff5a4d"); g.Stroke = Color.black; g.LineWidth = dpr; g.BeginPath(); g.Arc(q.x, q.y, 3.6f * dpr, 0, 7); g.FillPath(); g.StrokePath(); }
            }

            // simge yapı ve semt etiketleri
            if (big) foreach (var L in Landmarks.Labels)
            {
                var q = Q(L.x, L.z); if (!Vis(q)) continue;
                var col = WaterLab.IsMatch(L.name) ? H("#a9d3ff") : AreaLab.IsMatch(L.name) ? H("#c9d1db") : H("#ffe9b0");
                Painter.TextAbs(L.name, q.x, q.y, 12, FontStyle.BoldAndItalic, col, true, OL);
            }
            // cadde adları (yazı yolu boyunca döner)
            if (big) foreach (var A in Net.AVE)
            {
                if (A.minor && s < 1.4f) continue;
                AvePos(A, A.len * .5f, out float x, out float z, out float dx, out float dz);
                var q = Q(x, z); if (!Vis(q)) continue;
                float a = Mathf.Atan2(dz, dx); if (Mathf.Abs(a) > Mathf.PI / 2) a += Mathf.PI;
                Painter.Angle = a * Mathf.Rad2Deg;
                Painter.TextAbs(A.name, q.x, q.y, 11, FontStyle.BoldAndItalic, H("#d8dde4"), true, OL);
                Painter.Angle = 0;
            }
            if (big && s > 1.4f && StreetZone.On)
                foreach (var S in StreetZone.Streets)
                {
                    var c = StreetZone.At(S.p, S.cum, S.Len * .5f, out var u); var q = Q(c.x, c.y); if (!Vis(q)) continue; float a = Mathf.Atan2(u.y, u.x); if (Mathf.Abs(a) > Mathf.PI / 2) a += Mathf.PI;
                    Painter.Angle = a * Mathf.Rad2Deg; Painter.TextAbs(S.name, q.x, q.y, S.major ? 11 : 10, FontStyle.BoldAndItalic, H("#d8dde4"), true, OL); Painter.Angle = 0;
                }
            if (big && s > 2.2f && StreetZone.On)
            {
                foreach (var mw in StreetZone.Mews) { var q = Q((mw.a.x + mw.b.x) / 2, (mw.a.y + mw.b.y) / 2); if (Vis(q)) Painter.TextAbs(mw.name, q.x, q.y, 9, FontStyle.Italic, H("#c3c8d0"), true, OL); }
                foreach (var mw in StreetZone.Squares) { var q = Q((mw.r.x + mw.r.z) / 2, (mw.r.y + mw.r.w) / 2); if (Vis(q)) Painter.TextAbs(mw.name, q.x, q.y, 9, FontStyle.Bold, H("#cfe8c9"), true, OL); }
            }
            if (big && s > 1.2f)
                foreach (var S in Traffic.BSTOPS)
                {
                    var q = Q(S.px, S.pz); if (!Vis(q)) continue;
                    Blip("bus", q.x, q.y, 6); if (s > 2.6f) Lab(S.name, q.x + 8, q.y, H("#ffc9c9"));
                }
            if (TL != null && TL.Ready && (big || s > .5f))
                foreach (var (n, p) in TL.MapStops)
                {
                    var q = Q(p.x, p.y); if (!Vis(q)) continue;
                    Blip("tram", q.x, q.y, (big ? 7 : 5) * dpr); if (big && s > 1.1f) Lab(n, q.x + 9, q.y, H("#d9f3a6"));
                }
            foreach (var b in BarPts())
            {
                var q = Q(b.x, b.z); if (!Vis(q)) continue;
                Blip("bar", q.x, q.y, (big ? 7.5f : 5) * dpr); if (big && s > 1.6f) Lab(b.n, q.x + 10, q.y, H("#ffe0b0"));
            }
            foreach (var (i, j, k) in shops)
            {
                var p = Net.ShopSpot(i, j); var q = Q(p.x, p.y); bool eat = Net.SHOPS[k].eat;
                Blip(k, q.x, q.y, (big ? (eat ? 7.5f : 9) : (eat ? 5 : 6.5f)) * dpr);
                if (big && (!eat || s > 1.6f)) Lab(eat ? EatName(i, j, k) : Net.SHOPS[k].name, q.x + 11, q.y, eat ? H("#f3dcc4") : Color.white);
            }
            { var k = Thames.Kiosk; var q = Q(k.x, k.y); if (Vis(q)) { Blip("tekne", q.x, q.y, (big ? 9 : 6.5f) * dpr); if (big) Lab("Thames tekne yarışı", q.x + 11, q.y, H("#bfeaff")); } }
            { var q = Q(158, 1952); if (Vis(q)) { Blip("sinema", q.x, q.y, (big ? 10 : 7) * dpr); if (big) Lab("West Norwood Picturehouse", q.x + 12, q.y, H("#e2c6ff")); } }
            { var q = Q(24, 32); if (Vis(q)) { Blip("home", q.x, q.y, (big ? 10 : 7) * dpr); if (big) Lab("Unterschlupf (evin)", q.x + 12, q.y, H("#bfe0ff")); } }
            if (!big)
                foreach (var k in Cars.all)
                {
                    g.Fill = k.parked ? H("#bbbbbb") : H("#e6e6e6"); var q = Q(k.x, k.z);
                    g.FillRect(q.x - 1.5f * dpr, q.y - 1.5f * dpr, 3 * dpr, 3 * dpr);
                }
            var my = Cars.myCar;
            if (my != null && my != pl.pcar)
            {
                var q = Q(my.x, my.z);
                float u6 = 6 * dpr;
                g.Fill = H("#3bc8ff"); g.Stroke = Color.black; g.LineWidth = dpr;
                g.BeginPath(); g.MoveTo(q.x, q.y - u6); g.LineTo(q.x + u6, q.y); g.LineTo(q.x, q.y + u6); g.LineTo(q.x - u6, q.y); g.ClosePath(); g.FillPath(); g.StrokePath();
                if (big) Lab("Araban", q.x + 9, q.y, H("#bfeaff"));
            }
            if (Mission.stage != 0 || Shift.On)
            {   // görev: yolcu (sarı) / varış (yeşil); mini haritada kenara, büyükte tuvale yapışır
                var q = Shift.On ? Q(Shift.Goal.x, Shift.Goal.y) : Q(Mission.x, Mission.z);
                if (!big)
                {
                    float ddx = q.x - (ox + W / 2), ddz = q.y - (oy + Hh / 2), l = Mathf.Sqrt(ddx * ddx + ddz * ddz), lim = W / 2 - 8 * dpr;
                    if (l > lim) q = new Vector2(ox + W / 2 + ddx / l * lim, oy + Hh / 2 + ddz / l * lim);
                }
                else q = new Vector2(Clamp(q.x, ox + 10, ox + W - 10), Clamp(q.y, oy + 10, oy + Hh - 10));
                g.Fill = Mission.stage == 1 && !Shift.On ? H("#ffc928") : H("#3ee07a"); g.Stroke = Color.black; g.LineWidth = dpr;
                g.BeginPath(); g.Arc(q.x, q.y, 7 * dpr, 0, 7); g.FillPath(); g.StrokePath();
                if (big) Lab(Shift.On ? Shift.GoalName : Mission.MapLabel, q.x + 10, q.y, Color.white);
            }
            var pp = Q(PX, PZ);
            if (Waypoint.Has)
            {
                var q = Q(Waypoint.X, Waypoint.Z);
                if (!big)
                {   // mini haritada kenara yapıştır
                    float ddx = q.x - (ox + W / 2), ddz = q.y - (oy + Hh / 2), l = Mathf.Sqrt(ddx * ddx + ddz * ddz), lim = W / 2 - 8 * dpr;
                    if (l > lim) q = new Vector2(ox + W / 2 + ddx / l * lim, oy + Hh / 2 + ddz / l * lim);
                }
                else if (Gps.Path.Count < 2) { g.Stroke = new Color(1, .31f, .69f, .85f); g.LineWidth = 2.5f; g.DashLine(pp.x, pp.y, q.x, q.y, 6, 6); }   // rota yoksa kuş uçuşu
                float r = (big ? 9 : 6) * dpr;
                g.Fill = H("#ff4fb0"); g.Stroke = Color.white; g.LineWidth = 2 * dpr;
                g.BeginPath(); g.MoveTo(q.x, q.y); g.LineTo(q.x - r * .75f, q.y - r * 1.3f); g.Arc(q.x, q.y - r * 1.6f, r * .8f, Mathf.PI * .8f, Mathf.PI * .2f); g.ClosePath(); g.FillPath(); g.StrokePath();
                g.Fill = Color.white; g.BeginPath(); g.Arc(q.x, q.y - r * 1.6f, r * .3f, 0, 7); g.FillPath();
                if (big) Lab("Waypoint · " + Waypoint.DistText, q.x + 11, q.y - r * 1.6f, H("#ffc2e4"));
            }
            // oyuncu oku
            float fc = pl.inCar && pl.pcar != null ? pl.pcar.h : pl.face, sc = (big ? 1.4f : 1) * dpr;
            g.Save(); g.Translate(pp.x, pp.y); g.Rotate(Mathf.PI - fc);
            g.Fill = H("#ffc928"); g.Stroke = Color.black; g.LineWidth = dpr;
            g.BeginPath(); g.MoveTo(0, -9 * sc); g.LineTo(7 * sc, 7 * sc); g.LineTo(0, 3 * sc); g.LineTo(-7 * sc, 7 * sc); g.ClosePath(); g.FillPath(); g.StrokePath();
            g.Restore();
        }

        /// <summary>Çoklu çizgiyi yalnızca görüş alanına değen parçalarıyla çiz (pad: dünya biriminde yarı kalınlık).</summary>
        void StrokePoly(IReadOnlyList<Vector2> P, float pad)
        {
            float R = Mathf.Sqrt(W * W + Hh * Hh) / 2 / qs + pad + 2;
            float x0 = qcx - R, x1 = qcx + R, z0 = qcz - R, z1 = qcz + R;
            g.BeginPath(); bool open = false;
            for (int k = 0; k + 1 < P.Count; k++)
            {
                Vector2 a = P[k], b = P[k + 1];
                if (Mathf.Max(a.x, b.x) < x0 || Mathf.Min(a.x, b.x) > x1 || Mathf.Max(a.y, b.y) < z0 || Mathf.Min(a.y, b.y) > z1) { open = false; continue; }
                if (!open) { var qa = Q(a.x, a.y); g.MoveTo(qa.x, qa.y); open = true; }
                var qb = Q(b.x, b.y); g.LineTo(qb.x, qb.y);
            }
            g.StrokePath();
        }

        static void AvePos(Net.Ave A, float sv, out float x, out float z, out float dx, out float dz)
        {
            sv = Clamp(sv, 0, A.len); var q = A.segs[0];
            foreach (var t in A.segs) if (sv >= t.s0) q = t;
            float u = sv - q.s0; x = q.ax + q.dx * u; z = q.az + q.dz * u; dx = q.dx; dz = q.dz;
        }

        /// <summary>JS: eatInfo(i,j,t).n</summary>
        public static string EatName(int i, int j, string t)
        {
            return Economy.EatInfo(i, j, t).n;
        }

        // yan yana kemer altı barları tek ikonda topla: 45 m içindeki oturma yerleri aynı küme (JS: barPts)
        class BarPt { public float x, z; public int c; public string n; public readonly List<string> ns = new List<string>(); }
        static List<BarPt> barPts;
        static List<BarPt> BarPts()
        {
            if (barPts != null) return barPts;
            barPts = new List<BarPt>();
            if (Interiors.Bars == null) return barPts;
            foreach (var S in Interiors.Bars)
            {
                var b = barPts.Find(q => Hypot(q.x / q.c - S.x, q.z / q.c - S.z) < 45);
                if (b == null) barPts.Add(b = new BarPt());
                if (!b.ns.Contains(S.bar)) b.ns.Add(S.bar);
                b.x += S.x; b.z += S.z; b.c++;
            }
            foreach (var b in barPts) { b.x /= b.c; b.z /= b.c; b.n = b.ns.Count > 1 ? $"{b.ns[0]} +{b.ns.Count - 1} bar" : b.ns[0]; }
            return barPts;
        }

        // ---------- lejant ----------
        internal static readonly (string k, string n)[] LEG = {
            ("me","Sen"), ("home","Unterschlupf (evin)"), ("car","Araban"), ("galeri","Araba galerisi"), ("atolye","Tuning atölyesi"),
            ("butik","Butik · kıyafet"), ("emlak","Emlakçı · mülk al"), ("kafe","Kafe"), ("restoran","Restoran"), ("bar","Bar / pub · otur"),
            ("sinema","Sinema"), ("tekne","Tekne yarışı"), ("bus","Otobüs durağı (yakınlaşınca)"), ("tram","Tramvay durağı · Tramlink"), ("mis","Görev · yolcu / varış"), ("wp","Waypoint") };
        // ---------- harita ikonları (JS: drawBlip) ----------
        static readonly Dictionary<string, string> BCOL = new Dictionary<string, string> {
            {"home","#2e7fd8"},{"galeri","#d64541"},{"atolye","#3b7dd8"},{"butik","#e86a9a"},{"emlak","#2fa36b"},{"kafe","#c0793a"},
            {"restoran","#9b3b4a"},{"bar","#d98a1c"},{"sinema","#8e3fd1"},{"bus","#d6262f"},{"tram","#5f8f00"},{"tekne","#1583a8"} };
        readonly List<Vector2> raceLine = new List<Vector2>();

        void Blip(string k, float x, float y, float r)
        {
            g.Save(); g.Translate(x, y); if (rot != 0) g.Rotate(-rot); float u = r / 10; g.Round = true;
            void Poly(params float[] P) { g.BeginPath(); for (int i = 0; i < P.Length; i += 2) g.LineTo(P[i] * u, P[i + 1] * u); g.ClosePath(); }
            void Circ(float a, float b, float q) { g.BeginPath(); g.Arc(a * u, b * u, q * u, 0, 7); }
            void Ln(float a, float b, float c, float d, float w) { g.Stroke = g.Fill; g.LineWidth = w * u; g.BeginPath(); g.MoveTo(a * u, b * u); g.LineTo(c * u, d * u); g.StrokePath(); }
            void Rc(float a, float b, float w, float h) => g.FillRect(a * u, b * u, w * u, h * u);
            float lw1 = Mathf.Max(1, u);
            switch (k)
            {
                case "me":
                    g.Fill = H("#ffc928"); g.Stroke = Color.black; g.LineWidth = lw1; Poly(0, -9, 7, 7, 0, 3, -7, 7); g.FillPath(); g.StrokePath(); g.Restore(); return;
                case "car":
                    g.Fill = H("#3bc8ff"); g.Stroke = Color.black; g.LineWidth = lw1; Poly(0, -7, 7, 0, 0, 7, -7, 0); g.FillPath(); g.StrokePath(); g.Restore(); return;
                case "wp":
                    g.Fill = H("#ff4fb0"); g.Stroke = Color.white; g.LineWidth = 1.6f * u;
                    g.BeginPath(); g.MoveTo(0, 9 * u); g.LineTo(-4.4f * u, -.8f * u); g.Arc(0, -3.4f * u, 5.2f * u, Mathf.PI * .8f, Mathf.PI * .2f); g.ClosePath(); g.FillPath(); g.StrokePath();
                    g.Fill = Color.white; Circ(0, -3.4f, 1.8f); g.FillPath(); g.Restore(); return;
                case "mis":
                    g.Fill = H("#ffc928"); g.BeginPath(); g.Arc(0, 0, 7 * u, Mathf.PI / 2, Mathf.PI * 1.5f); g.FillPath();
                    g.Fill = H("#3ee07a"); g.BeginPath(); g.Arc(0, 0, 7 * u, -Mathf.PI / 2, Mathf.PI / 2); g.FillPath();
                    g.Stroke = Color.black; g.LineWidth = lw1; Circ(0, 0, 7); g.StrokePath(); g.Restore(); return;
            }
            var bg = H(BCOL[k]);
            g.Fill = bg; Circ(0, 0, 10); g.FillPath();
            g.Stroke = new Color(0, 0, 0, .75f); g.LineWidth = 3 * u; g.StrokePath();
            g.Stroke = Color.white; g.LineWidth = 1.5f * u; g.StrokePath();
            g.Fill = Color.white; g.Stroke = Color.white;
            switch (k)
            {
                case "home": Poly(0, -6.5f, 6.5f, 0, 4.3f, 0, 4.3f, 5.5f, 1.3f, 5.5f, 1.3f, 2, -1.3f, 2, -1.3f, 5.5f, -4.3f, 5.5f, -4.3f, 0, -6.5f, 0); g.FillPath(); break;
                case "galeri":
                    Poly(-7, 3, -7, .2f, -4.6f, -.6f, -2.6f, -4, 2.8f, -4, 4.8f, -.6f, 7, 0, 7, 3); g.FillPath();
                    g.Fill = bg; Poly(-2, -3, -.3f, -3, -.3f, -1, -3.2f, -1); g.FillPath(); Poly(.5f, -3, 2.4f, -3, 3.6f, -1, .5f, -1); g.FillPath();
                    foreach (float a in new[] { -4f, 4f }) { g.Fill = bg; Circ(a, 3.2f, 2.5f); g.FillPath(); g.Fill = Color.white; Circ(a, 3.2f, 1.5f); g.FillPath(); }
                    break;
                case "atolye": Ln(-5, 5, 1.6f, -1.6f, 2.8f); Circ(3.3f, -3.3f, 3.4f); g.FillPath(); g.Fill = bg; Circ(4.9f, -4.9f, 1.9f); g.FillPath(); break;
                case "butik": Poly(-2.8f, -6, -7, -3, -5, 0, -4, -.8f, -4, 6, 4, 6, 4, -.8f, 5, 0, 7, -3, 2.8f, -6, 1.4f, -4.6f, -1.4f, -4.6f); g.FillPath(); break;
                case "emlak":
                    if (!rtMode) { g.Text("£", 0, 0, Mathf.Max(8, Mathf.RoundToInt(15 * u)), FontStyle.Bold, Color.white, true); break; }
                    // dokuya çizerken IMGUI yazısı yok: £ çizgilerle
                    g.LineWidth = 1.8f * u; g.BeginPath(); g.Arc(1.2f * u, -2.6f * u, 2.6f * u, 0, -Mathf.PI, true); g.LineTo(-1.4f * u, 4.6f * u); g.StrokePath();
                    g.BeginPath(); g.MoveTo(-3.6f * u, .8f * u); g.LineTo(1.8f * u, .8f * u); g.StrokePath();
                    g.BeginPath(); g.MoveTo(-3.8f * u, 4.8f * u); g.LineTo(4.4f * u, 4.8f * u); g.StrokePath();
                    break;
                case "kafe":
                    Poly(-6, -1.8f, 3, -1.8f, 2.2f, 5, -5.2f, 5); g.FillPath();
                    g.LineWidth = 1.6f * u; g.BeginPath(); g.Arc(3.4f * u, 1.2f * u, 2.1f * u, -Mathf.PI / 2, Mathf.PI / 2); g.StrokePath();
                    foreach (float a in new[] { -3.6f, -.6f }) { g.LineWidth = 1.3f * u; g.BeginPath(); g.MoveTo(a * u, -3.4f * u); g.QuadTo((a + 1.6f) * u, -5 * u, a * u, -7 * u); g.StrokePath(); }
                    break;
                case "restoran":
                    Ln(-3.5f, -6, -3.5f, 6, 1.7f); Ln(-5.4f, -6, -5.4f, -2.6f, 1.2f); Ln(-1.6f, -6, -1.6f, -2.6f, 1.2f);
                    g.LineWidth = 1.2f * u; g.BeginPath(); g.MoveTo(-5.4f * u, -2.6f * u); g.QuadTo(-3.5f * u, .4f * u, -1.6f * u, -2.6f * u); g.StrokePath();
                    g.BeginPath(); g.MoveTo(2.6f * u, 1.2f * u); g.LineTo(2.6f * u, -6.4f * u); g.QuadTo(6.4f * u, -3.4f * u, 5.4f * u, 1.2f * u); g.ClosePath(); g.FillPath();
                    Ln(3.6f, 1, 3.6f, 6, 1.9f);
                    break;
                case "bar": Poly(-4.6f, -6.4f, 4.6f, -6.4f, 3.4f, 6, -3.4f, 6); g.FillPath(); g.Fill = bg; Rc(-4.6f, -3.6f, 9.2f, 1.1f); break;
                case "sinema":
                    Rc(-6.4f, -.8f, 12.8f, 7); Poly(-6.6f, -2.2f, 5.8f, -6, 6.4f, -4.1f, -6, -.4f); g.FillPath(); g.Fill = bg;
                    foreach (float a in new[] { -3.4f, .4f, 4.2f }) { float o = -a * .3f + .3f; Poly(a, -4.9f + o, a + 1.6f, -5.4f + o, a + 2.2f, -3.6f + o, a + .6f, -3.1f + o); g.FillPath(); }
                    Poly(-1.4f, 1.2f, 2.6f, 3.2f, -1.4f, 5.2f); g.FillPath();
                    break;
                case "tekne": Poly(-7, 1.4f, 7, 1.4f, 4.4f, 5.4f, -4.6f, 5.4f); g.FillPath(); Poly(-.9f, -6.6f, -.9f, .2f, -5.4f, .2f); g.FillPath(); Poly(.6f, -5, 5, .2f, .6f, .2f); g.FillPath(); break;
                case "tram": Rc(-5.6f, -6, 11.2f, 2.6f); Rc(-1.3f, -6, 2.6f, 12); break;
                case "bus":
                    Rc(-6, -6.6f, 12, 10.6f); g.Fill = bg; Rc(-4.6f, -5.2f, 9.2f, 4); Rc(-6, 1.6f, 12, .8f);
                    g.Fill = Color.white; Circ(-3.6f, 5.4f, 1.6f); g.FillPath(); Circ(3.6f, 5.4f, 1.6f); g.FillPath();
                    break;
            }
            g.Restore();
        }
    }
}
