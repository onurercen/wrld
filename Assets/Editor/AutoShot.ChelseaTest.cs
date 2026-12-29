using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AsfaltSehir.EditorTools
{
    /// <summary>Organik sokak bölgesinin çalışan oyundaki testleri (sonuçlar CHT satırları). ch_geo: genişlik/bordür/çarpışma/kaldırım/GPS · ch_trafik: araç ve yaya izleme (eski ızgarada da çalışır) · ch_harita.</summary>
    public static partial class AutoShot
    {
        static void T(string s) => Log("CHT;" + s);
        static string F2(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static bool Hit(Car a, Car b, float m)
        { Col B1(Car c) => Col.OBB(c.x, c.z, (c.bl ? 1.25f : .9f) - m, (c.bl ? 5.3f : 2.1f) - m, c.h, 1); return Col.ObbHit(B1(a), B1(b), 0); }

        static partial void ChelseaTests()
        {
            if (scen == "ch_harita")
            {
                Do(() => { Clock.tod = .3f; Teleport(-780, 330, 0, .3f, 9); }, 2); Shot("mini", .4f);
                Do(() => { var m = Object.FindAnyObjectByType<CityMap>(); m.OpenMap(); m.SendMessage("Zoom", 2.2f); }, .6f); Shot("harita", .6f);
                Do(() => { var m = Object.FindAnyObjectByType<CityMap>(); m.CloseMap(); Waypoint.Set(-745, 545, 1, -900, 300); Teleport(-930, 330, 0, .3f, 9); }, 1.2f); Do(() => { var m = Object.FindAnyObjectByType<CityMap>(); m.OpenMap(); m.SendMessage("Zoom", 1.8f); }, .6f); Shot("harita_gps", .6f); return;
            }
            if (scen == "ch_geo") { Do(() => { Clock.tod = .3f; Teleport(-800, 480, 0, .3f, 9); ChunkManager.I.UpdateChunks(-800, 480, 400); }, 2); Do(Geo_, 1); return; }
            if (scen == "ch_yakin")
            {   // kavşakların kuşbakışı yakın çekimi
                foreach (var (n, x, z) in new[] { ("viraj_-640_576", -640f, 576f), ("kings_bati_-950_512", -950f, 512f), ("A2_-768_576", -768f, 576f), ("fulham_oakley", -770f, 480f), ("kapi_-832_320", -832f, 320f), ("A1_-832_384", -832f, 384f), ("kings_sydney", -825f, 455f), ("flood_greek", -699f, 600f), ("gecit_-776_460", -776f, 460f) })
                { Do(() => { Clock.tod = .3f; Rig.enabled = true; Teleport(Mathf.Clamp(x + 14, -940, -660), Mathf.Clamp(z, 330, 630), 0, .3f, 9); FreeCam(x, 46, z + 26, x, 0, z); }, 2f); Do(() => Clock.tod = .3f, .2f); Shot(n, .4f); }
                return;
            }
            if (scen == "ch_surus") { Drive_(); return; }
            if (scen == "ch_gpu") { Gpu_(); return; } if (scen == "ch_tikan") { Jam_(); return; }
            if (scen == "ch_gps") { Do(Gps_, 1); return; }
            if (scen == "ch_trafik") { Watch(); return; }
        }

        /// iki düzende de var olan yerler arasında rota uzunlukları (eski/yeni karşılaştırması)
        static void Gps_()
        {
            var P = new (string n, float x, float z)[] { ("K", -832, 256), ("KB", -1000, 320), ("B", -1090, 384), ("D", -560, 448), ("G", -768, 704), ("GB", -960, 640), ("Kings-orta", -825, 455), ("Kings-dogu", -720, 425), ("Kings-bati", -930, 511), ("Fulham-orta", -826, 502), ("Fulham-dogu", -720, 461), ("Fulham-bati", -901, 543) };
            // bölge kenarındaki ve içindeki ızgara düğümleri: açık kollar, cadde uçları, yeni sokak ağızları
            for (int J = StreetZone.J0; J <= StreetZone.J1 + 1; J++) for (int I = StreetZone.I0; I <= StreetZone.I1 + 1; I++)
            {
                string arm = (Net.HClosed(I, J) ? "" : "D") + (Net.HClosed(I - 1, J) ? "" : "B") + (Net.VClosed(I, J) ? "" : "z+") + (Net.VClosed(I, J - 1) ? "" : "z-"); string av = Net.AVN.TryGetValue((I, J), out var L) ? string.Join(",", L.Select(e => $"{e.k}/{e.dn}")) : "";
                string st = string.Join(",", StreetZone.Nodes.Where(q => q.grid && q.I == I && q.J == J).Select(q => $"{q.id}:{q.outs.Count}")); T($"düğüm;{I},{J};{I * 64},{J * 64};kol;{arm};cadde;{av};sokak;{st}");
            }
            float sum = 0; int n = 0, none = 0; foreach (var a in P) foreach (var b in P) { if (a.n == b.n) continue; Gps.ComputeForTest(a.x, a.z, b.x, b.z); float d = Hyp(a.x - b.x, a.z - b.z); if (Gps.Path.Count < 2) { none++; T($"rota;{a.n};{b.n};YOK"); continue; } sum += Gps.Length; n++; T($"rota;{a.n};{b.n};{F2(Gps.Length)};{F2(d)}"); }
            T($"rota toplam;{(StreetZone.On ? "yeni" : "eski")};{n};bulunamayan;{none};ortalama;{F2(sum / Mathf.Max(1, n))}");
        }

        static void Geo_()
        {
            StreetZone.Ready(); var cs = ChunkManager.I.Chunks.Where(q => StreetZone.Block(q.i, q.j)).ToList(); T($"blok;{cs.Count}/25;yeni ev;{ChunkManager.ZoneHouses};atlanan;{ChunkManager.ZoneSkipped};kalkan;{StreetZone.RemovedCount}");
            // --- genişlik: gerçek mesh'e yukarıdan ışın (zemin) ve asfalt alanı ---
            var mcs = new List<MeshCollider>(); foreach (var ch in cs) foreach (var mf in ch.go.GetComponentsInChildren<MeshFilter>()) if (mf.name == "zemin+cati") { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mcs.Add(mc); } Physics.SyncTransforms();
            float Top(Vector2 p) { float y = 0; foreach (var h in Physics.RaycastAll(new Vector3(p.x, 3, -p.y), Vector3.down, 4)) y = Mathf.Max(y, h.point.y); return y; }
            foreach (var S in StreetZone.Streets)
            {
                var where = new List<string>(); var wa = new List<float>(); var wm = new List<float>(); int bad = 0;
                for (float s = 4; s < S.Len - 3; s += 3)
                {
                    bool nr = false; foreach (var n in StreetZone.Nodes) if ((n.p - StreetZone.At(S.p, S.cum, s, out _)).magnitude < 21) nr = true; if (nr) continue;
                    var c = StreetZone.At(S.p, S.cum, s, out var u); var nn = new Vector2(-u.y, u.x); float a = 0, b = 0;
                    foreach (int k in new[] { -1, 1 }) { float v = 0; while (v < 12 && StreetZone.Asphalt(c.x + nn.x * k * v, c.y + nn.y * k * v) < 0) v += .02f; a += v; v = 2; while (v < 12 && Top(c + nn * k * v) < .2f) v += .05f; b += v; if (Top(c + nn * k * (S.hw - .5f)) > .1f || Mathf.Abs(Top(c + nn * k * (S.hw + 1.5f)) - .25f) > .06f) { bad++; if (a > 2 * S.hw + 1 || k == 1) where.Add($"{F2(c.x)},{F2(c.y)}/{k}"); } }
                    wa.Add(a); wm.Add(b);
                }
                if (wa.Count > 0) T($"genişlik;{S.name};beklenen;{F2(2 * S.hw)};alan;{F2(wa.Min())}-{F2(wa.Max())};mesh;{F2(wm.Min())}-{F2(wm.Max())};hatalı nokta;{bad}/{wa.Count * 2};{string.Join(" ", where)}");
            }
            // asfaltta zemin parçası / kaldırımda delik
            int hole = 0, bump = 0, tot = 0; var ex = new List<string>();
            for (float x = StreetZone.X0 + 7.6f; x < StreetZone.X1 - 7; x += 1.7f) for (float z = StreetZone.Z0 + 7.6f; z < StreetZone.Z1 - 7; z += 1.7f)
                { float d = StreetZone.Asphalt(x, z); if (Mathf.Abs(d) < .35f) continue; tot++; float y = Top(new Vector2(x, z)); if (d > 0 && y < .2f) { hole++; if (ex.Count < 8) ex.Add($"delik {F2(x)},{F2(z)}"); } if (d < 0 && y > .1f) { bump++; if (ex.Count < 8) ex.Add($"tümsek {F2(x)},{F2(z)} y{F2(y)}"); } }
            T($"zemin taraması;{tot} nokta;kaldırımda delik;{hole};asfaltta tümsek;{bump};{string.Join(" ", ex)}"); foreach (var m in mcs) Object.DestroyImmediate(m);
            // --- çarpışma kutuları asfaltta mı ---
            int nb = 0, nc = 0; ex.Clear(); var all = new List<Col>(); foreach (var ch in ChunkManager.I.Chunks) if (ch.i >= -16 && ch.i <= -10 && ch.j >= 4 && ch.j <= 10) all.AddRange(ch.cols); float minB = 99;
            foreach (var o in all)
            {
                if (!StreetZone.In(o.cx, o.cz)) continue; float m = 99; for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++) { float u = a / 4f * o.hw, v = b / 4f * o.hd; m = Mathf.Min(m, StreetZone.Asphalt(o.cx + u * o.c + v * o.s, o.cz - u * o.s + v * o.c)); }
                bool body = o.h > 4 && o.hw > 1.5f && o.hd > 1.5f && !o.car; if (body) { minB = Mathf.Min(minB, m); if (m < 0) { nb++; ex.Add($"BİNA {F2(o.cx)},{F2(o.cz)} {F2(m)}"); } } else if (!o.car && m < -.02f) { nc++; if (ex.Count < 12) ex.Add($"eşya {F2(o.cx)},{F2(o.cz)} h{F2(o.h)} {F2(m)}"); }
            }
            T($"çarpışma;yolda bina;{nb};yolda eşya;{nc};binanın yola en kısa uzaklığı;{F2(minB)};{string.Join(" | ", ex)}");
            int bb = 0; ex.Clear(); var bs = all.Where(o => o.h > 4 && o.hw > 1.5f && o.hd > 1.5f && !o.car && StreetZone.In(o.cx, o.cz)).ToList(); for (int a = 0; a < bs.Count; a++) for (int b = 0; b < a; b++) if (Col.ObbHit(bs[a], bs[b], -.3f)) { bool neu = StreetZone.Houses.Any(h => Mathf.Abs(h.o.cx - bs[a].cx) + Mathf.Abs(h.o.cz - bs[a].cz) < .1f || Mathf.Abs(h.o.cx - bs[b].cx) + Mathf.Abs(h.o.cz - bs[b].cz) < .1f); if (neu) { bb++; if (ex.Count < 8) ex.Add($"{F2(bs[a].cx)},{F2(bs[a].cz)}~{F2(bs[b].cx)},{F2(bs[b].cz)}"); } }
            T($"bina;toplam;{bs.Count};yeni evle iç içe;{bb};{string.Join(" ", ex)}");
            // park eden araba şeride taşıyor mu
            int pk = 0; foreach (var o in all.Where(o => o.car && StreetZone.In(o.cx, o.cz) && StreetZone.Inner(o.cx, o.cz) > 1)) foreach (var d in StreetZone.Dirs) foreach (var p in d.lane) if (StreetZone.ColD(o, p.x, p.y) < .97f) { pk++; goto next; } next: T($"park eden şeritte;{pk}");
            // --- yürüyüş çizgisi ---
            int wb = 0, wt = 0; ex.Clear(); foreach (var L in StreetZone.Loops) foreach (var p in L.p) { wt++; foreach (var o in all) if (Mathf.Abs(o.cx - p.x) < 16 && Mathf.Abs(o.cz - p.y) < 16 && o.Contains(p.x, p.y, .22f)) { wb++; if (ex.Count < 14) ex.Add($"{F2(p.x)},{F2(p.y)}(h{F2(o.h)})"); break; } }
            T($"yürüyüş çizgisi;{wt} nokta;tıkalı;{wb};{string.Join(" ", ex)}");
            var uf = Enumerable.Range(0, StreetZone.Loops.Count).ToArray(); int Fd(int k) { while (uf[k] != k) k = uf[k]; return k; } foreach (var c in StreetZone.Crosses) if (c.lb >= 0) uf[Fd(c.la)] = Fd(c.lb); var outer = new HashSet<int>(StreetZone.Crosses.Where(c => c.lb < 0).Select(c => Fd(c.la)));
            T($"kaldırım bağlantısı;döngü;{uf.Length};bağlı grup;{Enumerable.Range(0, uf.Length).Select(Fd).Distinct().Count()};iç geçiş;{StreetZone.Crosses.Count(c => c.lb >= 0)};zebra;{StreetZone.Crosses.Count(c => c.zebra)};dış bloklara;{StreetZone.Crosses.Count(c => c.lb < 0)};dışa bağlı olmayan döngü;{string.Join(",", Enumerable.Range(0, uf.Length).Where(k => !outer.Contains(Fd(k))).Select(k => $"{k}:{F2(StreetZone.Loops[k].Len)}m@{F2(StreetZone.Loops[k].p[0].x)},{F2(StreetZone.Loops[k].p[0].y)}"))}");
            // --- araç ağı: her yönlü parça her girişten ulaşılabilir, çıkışa ulaşır ---
            var E = StreetZone.Dirs; var nx = new List<int>[E.Count]; for (int k = 0; k < E.Count; k++) nx[k] = StreetZone.Nodes[E[k].b].outs.Where(o => (o ^ 1) != k).ToList();
            HashSet<int> Reach(IEnumerable<int> s, Func<int, IEnumerable<int>> f) { var h = new HashSet<int>(s); var st = new Stack<int>(h); while (st.Count > 0) foreach (int o in f(st.Pop())) if (h.Add(o)) st.Push(o); return h; }
            var inn = Reach(Enumerable.Range(0, E.Count).Where(k => StreetZone.Nodes[E[k].a].Main || StreetZone.Nodes[E[k].a].end >= 0), k => nx[k]); var rev = new List<int>[E.Count]; for (int k = 0; k < E.Count; k++) rev[k] = new List<int>(); for (int k = 0; k < E.Count; k++) foreach (int o in nx[k]) rev[o].Add(k);
            var ou = Reach(Enumerable.Range(0, E.Count).Where(k => StreetZone.Nodes[E[k].b].Main || StreetZone.Nodes[E[k].b].end >= 0), k => rev[k]);
            T($"araç ağı;yönlü parça;{E.Count};girişten ulaşılmayan;{E.Count - inn.Count};çıkışa varmayan;{E.Count - ou.Count};çıkmaz düğüm;{StreetZone.Nodes.Count(n => n.outs.Count < 2 && !n.Main && n.end < 0)};kısa şerit(<8m);{E.Count(d => d.Len < 8) / 2}");
            foreach (var n in StreetZone.Nodes) if (n.outs.Count > 1 || n.Main) { }   // ağızlar
            // --- GPS ---
            int gn = 0, gf = 0, off = 0; float worst = 0; ex.Clear();
            foreach (var st in new[] { new Vector2(-1090, 384), new Vector2(-832, 256), new Vector2(-560, 448), new Vector2(-768, 704), new Vector2(-400, 100) })
                foreach (var S in StreetZone.Streets)
                {
                    var g = StreetZone.At(S.p, S.cum, S.Len / 2, out _); Gps.ComputeForTest(st.x, st.y, g.x, g.y); gn++; if (Gps.Path.Count < 2) { gf++; ex.Add(S.name); continue; } worst = Mathf.Max(worst, Gps.Length / ((g - st).magnitude + 1)); if (Gps.Length > 2 * (g - st).magnitude) ex.Add($"[{F2(st.x)},{F2(st.y)}→{S.name}: {F2(Gps.Length)} m / kuş uçuşu {F2((g - st).magnitude)} ızgara {F2(Mathf.Abs(g.x - st.x) + Mathf.Abs(g.y - st.y))}: {string.Join(" ", Gps.Path.Select(q => $"{q.x:0},{q.y:0}"))}]");
                    for (int q = 0; q + 1 < Gps.Path.Count; q++) { Vector2 a = Gps.Path[q], b = Gps.Path[q + 1]; int m = Mathf.CeilToInt((b - a).magnitude); if (q == 0) continue; for (int k = 0; k <= m; k++) { var p = Vector2.Lerp(a, b, k / (float)Mathf.Max(1, m)); if (StreetZone.In(p.x, p.y) && StreetZone.Asphalt(p.x, p.y) > .1f) { off++; if (ex.Count < 6) ex.Add($"{F2(p.x)},{F2(p.y)}"); } } }
                }
            T($"GPS;rota;{gn};bulunamayan;{gf};yol dışı nokta;{off};en dolambaçlı oran;{F2(worst)};{string.Join(" ", ex)}"); Gps.RoadLength(0, 0, 64, 0);
            // --- arabayı çağır ---
            int pn = 0, pb = 0; for (int k = 0; k < 300; k++) { float x = Mathf.Lerp(-945, -655, Geo.TH(k, 1, 5)), z = Mathf.Lerp(335, 625, Geo.TH(k, 2, 5)); pn++; if (!StreetZone.Park(x, z, out float cx, out float cz, out _) || StreetZone.Asphalt(cx, cz) > -.8f || Hyp(cx - x, cz - z) > 90) pb++; } T($"araba çağırma;{pn};hatalı;{pb}");
        }
        static float Hyp(float a, float b) => Mathf.Sqrt(a * a + b * b);

        /// <summary>Oyun akarken her karede izler. Sayılar bölge içindeki araçlar için; eski ızgarada (StreetZone kapalı) aynı ölçü alınır.</summary>
        static void Watch()
        {
            var last = new Dictionary<Car, (float x, float z, float dx, float dz, float h, bool zs)>(); var over = new Dictionary<(Car, Car), float>(); var ghostT = 0f; var stuck = new Dictionary<Car, float>(); float worstStuck = 0;
            int fr = 0, jumps = 0, turns = 0, off = 0, seen = 0; float maxJump = 0, maxTurn = 0, tm = 0, ovT = 0, carT = 0, zcarT = 0; int maxOv = 0, ovPairs = 0; var ex = new List<string>(); int pOn = 0, pN = 0, pY = 0, pB = 0; bool on = false;
            var jx = new List<string>(); int stuckN = 0, zTurns = 0;
            void Tick()
            {
                if (!on) return; float dt = Mathf.Min(.05f, Time.deltaTime); if (dt <= 0) return; tm += dt; fr++; var L = Cars.all.Where(c => c.ai && !c.bike && c.x > CX0 - 14 && c.x < CX1 + 14 && c.z > CZ0 - 14 && c.z < CZ1 + 14).ToList(); carT += L.Count * dt; int ov = 0;
                foreach (var c in L)
                {
                    seen++; bool z = c.zs != null; if (z) zcarT += dt;
                    if (last.TryGetValue(c, out var p))
                    {
                        float d = Hyp(c.x + c.ox - p.x, c.z + c.oz - p.z), th = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(p.dx, p.dz) * 57.3f, Mathf.Atan2(c.dx, c.dz) * 57.3f)); float ex_ = d - c.sp * dt; if (ex_ > .35f) { jumps++; if (jx.Count < 8) jx.Add($"{F2(c.x)},{F2(c.z)} {F2(ex_)}m zs{(z ? 1 : 0)}"); } maxJump = Mathf.Max(maxJump, ex_); if (th > 25) { turns++; if (z || p.zs) zTurns++; } maxTurn = Mathf.Max(maxTurn, th);
                        if (c.sp < .15f) { stuck.TryGetValue(c, out float st); stuck[c] = st + dt; if (st + dt > worstStuck) worstStuck = st + dt; if (st <= 20 && st + dt > 20) { stuckN++; T($"DURUM;{F2(c.x)},{F2(c.z)};{ZSt_(c)}{Wait_(c)}"); ex.Add($"bekleyen {F2(c.x)},{F2(c.z)} zs{(z ? 1 : 0)}"); } } else stuck[c] = 0;
                    }
                    last[c] = (c.x + c.ox, c.z + c.oz, c.dx, c.dz, c.h, z);
                    if (StreetZone.On && z && StreetZone.In(c.x, c.z) && StreetZone.Asphalt(c.x, c.z) > -.8f) { off++; if (ex.Count < 10) ex.Add($"yol dışı {F2(c.x)},{F2(c.z)}"); }
                }
                for (int a = 0; a < L.Count; a++) for (int b = 0; b < a; b++) if (Mathf.Abs(L[a].x - L[b].x) < 12 && Mathf.Abs(L[a].z - L[b].z) < 12 && Hit(L[a], L[b], .12f)) { ov++; ovT += dt; if (over.TryAdd((L[a], L[b]), tm)) { ovPairs++; if (ex.Count < 16) ex.Add($"üst üste {F2(L[a].x)},{F2(L[a].z)} zs{(L[a].zs != null ? 1 : 0)}{(L[b].zs != null ? 1 : 0)} hayalet{(L[a].ghost > 0 || L[b].ghost > 0 ? 1 : 0)}"); } }
                maxOv = Mathf.Max(maxOv, ov);
                if (StreetZone.On && fr % 12 == 0) for (int k = 0; k < Peds.I.Count; k++) { var q = Peds.I.ZoneInfo(k); if (q.lp < 0 || q.cr != 0) continue; var w = Peds.I.Info(k); pN++; float d = StreetZone.Asphalt(w.x, w.y); if (d < .15f) pOn++; if (Mathf.Abs(q.y - .25f) > .1f) pY++; }
            }
            foreach (var (x, z, sec) in new[] { (-812f, 404f, 38f), (-740f, 520f, 38f) })
            {
                Do(() => { UnityEngine.Random.InitState(11); Clock.tod = .35f; Teleport(x, z, 0, .3f, 9); }, 2);
                Do(() => { var pl = Object.FindAnyObjectByType<PlayerController>(); pl.y = 60; Clock.tod = .35f; }, .5f);
                Do(() => { if (!on) { Application.onBeforeRender += Tick; on = true; } Time.timeScale = 2; }, sec);
                Do(() => { Time.timeScale = 1; on = false; Application.onBeforeRender -= Tick; last.Clear(); stuck.Clear(); }, .1f);
            }
            Do(() =>
            {
                if (StreetZone.On) T($"gözlemci yoldan uzaklığı;{F2(StreetZone.Asphalt(-812, 404))};{F2(StreetZone.Asphalt(-740, 520))}"); T($"trafik;düzen;{(StreetZone.On ? "yeni" : "eski")};süre;{F2(tm)};kare;{fr};araç-sn;{F2(carT)};bölge sokağında araç-sn;{F2(zcarT)}"); T($"trafik;konum sıçraması;{jumps};en büyük;{F2(maxJump)};25°+ ani yön;{turns};yeni sokakta/giriş-çıkışta;{zTurns};en büyük;{F2(maxTurn)};{string.Join(" | ", jx)}");
                T($"trafik;üst üste çift;{ovPairs};süre;{F2(ovT)};araç-sn başına;{(ovT / Mathf.Max(1, carT)).ToString("0.0000", CultureInfo.InvariantCulture)};aynı anda en çok;{maxOv};yol dışı;{off};20 sn+ bekleyen;{stuckN};en uzun bekleme;{F2(worstStuck)}");
                T("trafik;örnek;" + string.Join(" | ", ex));
                if (StreetZone.On) { T($"trafik;giriş;{Traffic.nZoneIn};çıkış;{Traffic.nZoneOut};dönüş;{Traffic.nZoneTurn};kullanılan yönlü parça;{Traffic.ZoneUse.Count}/{StreetZone.Dirs.Count}"); T($"yaya;ölçüm;{pN};asfaltta yürüyen;{pOn};yanlış yükseklik;{pY};karşıya geçen;{Peds.ZoneCrossN};bölgeye giren;{Peds.ZoneInN};çıkan;{Peds.ZoneOutN}"); }
            });
        }
    }
}
