using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// GPS (Unity'ye özel): waypoint konunca araç yolu ağında en kısa rotayı bulur; haritalar onu pembe çizer.
    /// Graf trafiğin kullandığı ağla aynı: açık ızgara parçaları (Traffic.SegOpen ≡ !HClosed/!VClosed), açılı caddeler
    /// (uçları ızgara düğümüne bağlı, yaya kısmı hariç), Tower Bridge → Tooley Street bağlantısı (Traffic.LINKS). Göbekler ızgara düğümü.
    /// Arama kenar tabanlı Dijkstra: her dönüşe TURN metre ceza (ızgarada eşit uzunluktaki rotalar arasında az dönüşlüsü seçilir,
    /// yeniden hesaplamada rota titremez), U dönüşü yok (çıkmaz uçta ağır cezayla izinli). Arabadayken ilk kenarda arkaya gitmek cezalı.
    /// Oyuncu rotadan OFF metreden fazla saparsa yeniden hesaplanır; geçilen kısım çizilmez.
    /// </summary>
    public static class Gps
    {
        const float TURN = 24, UTURN = 400, BACK = 90, OFF = 22, SNAP = 400;

        /// <summary>Rota çizgisi (şehir x,z), oyuncunun izdüşümünden waypoint'e. Boşsa rota yok.</summary>
        public static readonly List<Vector2> Path = new List<Vector2>();
        /// <summary>Kalan rota uzunluğu (m).</summary>
        public static float Length;
        /// <summary>Rota her değiştiğinde artar (büyük harita yeniden çizilsin diye).</summary>
        public static int Version;
        /// <summary>Rota waypoint'e değil görevin varış noktasına mı (waypoint önceliklidir).</summary>
        public static bool ForMission;

        // ---------- graf ----------
        class Edge { public int a, b; public float len; public Vector2[] poly; public Vector2 d0, d1; }   // d0: a'dan çıkış yönü, d1: b'ye varış yönü
        static readonly List<Edge> E = new List<Edge>();            // yönlü; 2k ve 2k+1 aynı yolun iki yönü
        static readonly List<List<int>> OUT = new List<List<int>>();
        static readonly List<Vector2> NP = new List<Vector2>();      // düğüm konumları
        static int nGrid, builtLinks = -1, NJ;

        static int GridId(int I, int J) => (I - XI0) * NJ + (J - ZJ0);
        static int AddNode(Vector2 p) { NP.Add(p); OUT.Add(new List<int>()); return NP.Count - 1; }

        static void AddRoad(int a, int b, Vector2[] poly)
        {
            float len = 0; for (int q = 0; q + 1 < poly.Length; q++) len += (poly[q + 1] - poly[q]).magnitude;
            if (len < .01f) return;
            var rev = (Vector2[])poly.Clone(); System.Array.Reverse(rev);
            foreach (var (u, v, P) in new[] { (a, b, poly), (b, a, rev) })
            {
                var e = new Edge { a = u, b = v, len = len, poly = P, d0 = Dir(P, true), d1 = Dir(P, false) };
                OUT[u].Add(E.Count); E.Add(e);
            }
        }
        static Vector2 Dir(Vector2[] P, bool start)
        {
            if (start) { for (int q = 1; q < P.Length; q++) { var d = P[q] - P[0]; if (d.sqrMagnitude > 1e-4f) return d.normalized; } }
            else { int n = P.Length - 1; for (int q = n - 1; q >= 0; q--) { var d = P[n] - P[q]; if (d.sqrMagnitude > 1e-4f) return d.normalized; } }
            return Vector2.right;
        }

        static Vector2 AvePt(Net.Ave A, float s) { var p = Traffic.AvePos(A, s); return new Vector2(p.x, p.y); }
        /// <summary>Caddenin [s0, s1] aralığı çizgi olarak (köşeleri dahil).</summary>
        static Vector2[] AveRun(Net.Ave A, float s0, float s1)
        {
            var l = new List<Vector2> { AvePt(A, s0) };
            foreach (var g in A.segs) if (g.s0 > s0 + .01f && g.s0 < s1 - .01f) l.Add(new Vector2(g.ax, g.az));
            l.Add(AvePt(A, s1)); return l.ToArray();
        }

        static void Build()
        {
            E.Clear(); OUT.Clear(); NP.Clear(); zone.Clear();
            NJ = ZJ1 - ZJ0 + 1;
            for (int I = XI0; I <= XI1; I++) for (int J = ZJ0; J <= ZJ1; J++) AddNode(new Vector2(I * B, J * B));
            nGrid = NP.Count;
            for (int I = XI0; I <= XI1; I++)
                for (int J = ZJ0; J <= ZJ1; J++)
                {
                    var p = new Vector2(I * B, J * B);
                    if (I < XI1 && !Net.HClosed(I, J)) AddRoad(GridId(I, J), GridId(I + 1, J), new[] { p, p + new Vector2(B, 0) });
                    if (J < ZJ1 && !Net.VClosed(I, J))
                    {
                        StreetZone.Node mid = null; foreach (var n in StreetZone.On ? ZNodes() : NOZ) if (n.mid && n.I == I && n.J == J) mid = n;   // parça ortasındaki kapı
                        if (mid == null) AddRoad(GridId(I, J), GridId(I, J + 1), new[] { p, p + new Vector2(0, B) });
                        else { int m = zone[mid] = AddNode(mid.p); AddRoad(GridId(I, J), m, new[] { p, mid.p }); AddRoad(m, GridId(I, J + 1), new[] { mid.p, p + new Vector2(0, B) }); }
                    }
                }
            // caddeler: uçlar ızgara düğümü, bağlantı noktaları ara düğüm; yaya kısmı (trafik gibi ±6 m payla) atlanır
            for (int k = 0; k < Net.AVE.Count; k++)
            {
                var A = Net.AVE[k];
                var cut = new List<(float s, int node)>();
                foreach (var (p, s) in new[] { (A.pts[0], 0f), (A.pts[A.pts.Length - 1], A.len) })
                {
                    int I = JsRound(p.x / B), J = JsRound(p.y / B);
                    cut.Add((s, I >= XI0 && I <= XI1 && J >= ZJ0 && J <= ZJ1 ? GridId(I, J) : AddNode(p)));
                }
                foreach (var zn in StreetZone.On ? ZNodes() : NOZ) if (zn.k == k) { int m = AddNode(AvePt(A, zn.s)); zone[zn] = m; cut.Add((zn.s, m)); }
                foreach (var L in Traffic.LINKS)
                    if (L.k == k)
                    {
                        int m = AddNode(AvePt(A, L.s)); cut.Add((L.s, m));
                        // köprüden caddeye: düğümden d yönünde düz, at'ta caddeye
                        var n0 = new Vector2(L.I * B, L.J * B); var mid = L.d.x != 0 ? new Vector2(L.at, L.J * B) : new Vector2(L.I * B, L.at);
                        AddRoad(GridId(L.I, L.J), m, new[] { n0, mid, NP[m] });
                    }
                cut.Sort((x, y) => x.s.CompareTo(y.s));
                bool ped = A.pedS1 > A.pedS0; float p0 = A.pedS0 - 6, p1 = A.pedS1 + 6;
                for (int q = 0; q + 1 < cut.Count; q++)
                {
                    float s0 = cut[q].s, s1 = cut[q + 1].s;
                    if (s1 - s0 < .5f || (ped && s0 < p1 && s1 > p0)) continue;
                    var run = AveRun(A, s0, s1); run[0] = NP[cut[q].node]; run[run.Length - 1] = NP[cut[q + 1].node];
                    AddRoad(cut[q].node, cut[q + 1].node, run);
                }
            }
            // organik sokak bölgesi (StreetZone): düğümler ızgara kapısı, cadde kavşağı ya da iç kavşak
            if (StreetZone.On)
            {
                foreach (var n in ZNodes()) if (n.grid) zone[n] = GridId(n.I, n.J); else if (n.k < 0 && !n.mid) zone[n] = AddNode(n.p);
                for (int q = 0; q < StreetZone.Dirs.Count; q += 2)
                { var d = StreetZone.Dirs[q]; var P = (Vector2[])d.c.Clone(); int a = zone[StreetZone.Nodes[d.a]], b = zone[StreetZone.Nodes[d.b]]; P[0] = NP[a]; P[P.Length - 1] = NP[b]; AddRoad(a, b, P); }
            }
            builtLinks = Traffic.LINKS.Count;
        }
        static readonly Dictionary<StreetZone.Node, int> zone = new Dictionary<StreetZone.Node, int>();
        static readonly List<StreetZone.Node> NOZ = new List<StreetZone.Node>();
        static List<StreetZone.Node> ZNodes() { StreetZone.Ready(); return StreetZone.Nodes; }

        // ---------- yola oturtma ----------
        struct Snap { public int e; public float t; public Vector2 p; public float d; }   // e: çift (yol) indeksi 2k, t: a'dan uzaklık
        static Snap Nearest(Vector2 x)
        {
            var best = new Snap { e = -1, d = 1e9f };
            for (int k = 0; k < E.Count; k += 2)
            {
                var P = E[k].poly; float acc = 0;
                for (int q = 0; q + 1 < P.Length; q++)
                {
                    Vector2 a = P[q], b = P[q + 1], ab = b - a; float l = ab.magnitude;
                    if (l < 1e-4f) continue;
                    float u = Clamp(Vector2.Dot(x - a, ab) / l, 0, l); var p = a + ab * (u / l); float d = (x - p).magnitude;
                    if (d < best.d) best = new Snap { e = k, t = acc + u, p = p, d = d };
                    acc += l;
                }
            }
            return best;
        }
        /// <summary>Çizginin t uzunluğundan önceki (before) ya da sonraki parçası.</summary>
        static List<Vector2> Part(Vector2[] P, float t, bool before)
        {
            var o = new List<Vector2>(); float acc = 0; Vector2 cut = P[P.Length - 1];
            for (int q = 0; q + 1 < P.Length; q++)
            {
                float l = (P[q + 1] - P[q]).magnitude;
                if (acc + l >= t) { cut = P[q] + (P[q + 1] - P[q]) * (l > 0 ? (t - acc) / l : 0); if (before) { o.Add(cut); for (int r = q; r >= 0; r--) o.Add(P[r]); o.Reverse(); return o; } o.Add(cut); for (int r = q + 1; r < P.Length; r++) o.Add(P[r]); return o; }
                acc += l;
            }
            o.Add(cut); return o;
        }

        // ---------- arama ----------
        static float[] dist; static int[] prev; static readonly List<(float c, int e)> heap = new List<(float, int)>();
        static void Push(float c, int e)
        {
            heap.Add((c, e)); int i = heap.Count - 1;
            while (i > 0) { int p = (i - 1) / 2; if (heap[p].c <= c) break; heap[i] = heap[p]; i = p; }
            heap[i] = (c, e);
        }
        static (float c, int e) Pop()
        {
            var top = heap[0]; var last = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
            if (heap.Count > 0)
            {
                int i = 0, n = heap.Count;
                while (true) { int l = 2 * i + 1; if (l >= n) break; int r = l + 1, m = r < n && heap[r].c < heap[l].c ? r : l; if (heap[m].c >= last.c) break; heap[i] = heap[m]; i = m; }
                heap[i] = last;
            }
            return top;
        }
        static float TurnCost(Vector2 din, Edge e)
        {
            float c = Vector2.Dot(din, e.d0);
            if (c < -.7f) return OUT[e.a].Count <= 2 ? UTURN : -1;   // çıkmazda dönülebilir, kavşakta U dönüşü yok
            return c < .7f ? TURN : 0;
        }

        /// <summary>(sx, sz)'den waypoint'e rota; head: arabanın yönü (yoksa sıfır vektör).</summary>
        static void Compute(Vector2 s, Vector2 head, Vector2 goal)
        {
            Path.Clear(); Length = 0; Version++;
            if (builtLinks != Traffic.LINKS.Count) Build();
            var S = Nearest(s); var T = Nearest(goal);
            if (S.e < 0 || T.e < 0 || S.d > SNAP || T.d > SNAP) return;
            Edge es = E[S.e], et = E[T.e];
            // aynı yol üstündeyse doğrudan
            if (S.e == T.e)
            {
                float a = Mathf.Min(S.t, T.t), b = Mathf.Max(S.t, T.t); var P = Part(Part(es.poly, b, true).ToArray(), a, false);
                if (S.t > T.t) P.Reverse();
                Finish(s, P, goal); return;
            }
            if (dist == null || dist.Length < E.Count) { dist = new float[E.Count]; prev = new int[E.Count]; }
            for (int i = 0; i < E.Count; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            heap.Clear();
            // başlangıç: yolun iki ucuna (yön: o yöne gidiş)
            float[] startCost = new float[2]; Vector2[] startDir = new Vector2[2];
            for (int w = 0; w < 2; w++)
            {
                var half = E[S.e + w];   // w=0: a→b yönünde (b'ye), w=1: ters yönde (a'ya)
                float rest = w == 0 ? half.len - S.t : S.t;
                Vector2 dd = Dir(w == 0 ? Part(es.poly, S.t, false).ToArray() : Part(E[S.e + 1].poly, half.len - S.t, false).ToArray(), true);
                if (head.sqrMagnitude > .01f && Vector2.Dot(head, dd) < -.3f) rest += BACK;
                startCost[w] = rest; startDir[w] = half.d1;
                foreach (int o in OUT[half.b])
                {
                    if ((o ^ 1) == S.e + w) { if (OUT[half.b].Count > 1) continue; }   // geldiği yoldan geri dönme
                    float tc = TurnCost(half.d1, E[o]); if (tc < 0) continue;
                    float c = rest + tc + E[o].len;
                    if (c < dist[o]) { dist[o] = c; prev[o] = -2 - w; Push(c, o); }
                }
            }
            // hedef: yolun a ucundan (a→b yönünde T.t) ya da b ucundan (ters yönde len-T.t) girilir
            float bestC = float.MaxValue; int bestE = -1; bool bestFromA = true;
            void TryGoal(int e, float c)
            {
                var x = E[e];
                foreach (var (node, fromA) in new[] { (et.a, true), (et.b, false) })
                {
                    if (x.b != node || (e ^ 1) == T.e + (fromA ? 0 : 1)) continue;
                    var into = E[T.e + (fromA ? 0 : 1)]; float tc = TurnCost(x.d1, into); if (tc < 0) continue;
                    float tot = c + tc + (fromA ? T.t : et.len - T.t);
                    if (tot < bestC) { bestC = tot; bestE = e; bestFromA = fromA; }
                }
            }
            // başlangıç yolundan doğrudan hedef yoluna (aynı düğümde birleşiyorlarsa) — sahte kenarlar yerine elle
            for (int w = 0; w < 2; w++)
            {
                var half = E[S.e + w];
                foreach (var (node, fromA) in new[] { (et.a, true), (et.b, false) })
                {
                    if (half.b != node) continue;
                    var into = E[T.e + (fromA ? 0 : 1)]; float tc = TurnCost(half.d1, into); if (tc < 0) continue;
                    float tot = startCost[w] + tc + (fromA ? T.t : et.len - T.t);
                    if (tot < bestC) { bestC = tot; bestE = -2 - w; bestFromA = fromA; }
                }
            }
            while (heap.Count > 0)
            {
                var (c, e) = Pop();
                if (c > dist[e]) continue;
                if (c >= bestC) break;
                TryGoal(e, c);
                var x = E[e];
                foreach (int o in OUT[x.b])
                {
                    if (o == (e ^ 1) && OUT[x.b].Count > 1) continue;
                    float tc = TurnCost(x.d1, E[o]); if (tc < 0) continue;
                    float nc = c + tc + E[o].len;
                    if (nc < dist[o]) { dist[o] = nc; prev[o] = e; Push(nc, o); }
                }
            }
            if (bestE == -1) return;
            // geri izle
            var chain = new List<int>(); int cur = bestE;
            while (cur >= 0) { chain.Add(cur); cur = prev[cur]; }
            int w0 = -2 - cur; chain.Reverse();
            var pts = new List<Vector2>();
            pts.AddRange(w0 == 0 ? Part(es.poly, S.t, false) : Part(E[S.e + 1].poly, es.len - S.t, false));
            foreach (int e in chain) Append(pts, E[e].poly);
            Append(pts, (bestFromA ? Part(et.poly, T.t, true) : Part(E[T.e + 1].poly, et.len - T.t, true)).ToArray());
            Finish(s, pts, goal);
        }
        static void Append(List<Vector2> pts, IReadOnlyList<Vector2> P)
        {
            for (int q = 0; q < P.Count; q++) if (pts.Count == 0 || (pts[pts.Count - 1] - P[q]).sqrMagnitude > .01f) pts.Add(P[q]);
        }
        static void Finish(Vector2 s, List<Vector2> pts, Vector2 goal)
        {
            Path.Clear(); Path.Add(s); Append(Path, pts);
            if ((Path[Path.Count - 1] - goal).sqrMagnitude > 4) Path.Add(goal);
            Length = 0; for (int q = 0; q + 1 < Path.Count; q++) Length += (Path[q + 1] - Path[q]).magnitude;
            prog = 0;
        }

        // ---------- takip ----------
        static Vector2 lastGoal = new Vector2(float.NaN, 0); static float checkT, lastCompute = -9; static int prog;

        /// <summary>Her kare (CityMap.Update): waypoint değişince ya da rotadan sapınca yeniden hesapla, geçilen kısmı at.</summary>
        public static void Tick(PlayerController pl)
        {
            if (!Waypoint.Has && Shift.On)
            {   // vardiya: hat güzergahı boyunca durağa
                if (Shift.RoutePath(Path, !ForMission || Path.Count == 0)) { Length = Shift.Remaining; prog = 0; Version++; }
                ForMission = true; lastGoal.x = float.NaN; return;
            }
            ForMission = !Waypoint.Has && Mission.stage == 2;
            if ((!Waypoint.Has && !ForMission) || !pl) { if (Path.Count > 0) { Path.Clear(); Length = 0; Version++; } lastGoal.x = float.NaN; return; }
            bool car = pl.inCar && pl.pcar != null;
            var me = car ? new Vector2(pl.pcar.x, pl.pcar.z) : new Vector2(pl.x, pl.z);
            var head = car ? new Vector2(Mathf.Sin(pl.pcar.h), Mathf.Cos(pl.pcar.h)) : Vector2.zero;
            var goal = ForMission ? new Vector2(Mission.x, Mission.z) : new Vector2(Waypoint.X, Waypoint.Z);
            float now = Time.unscaledTime;
            if (goal != lastGoal) { lastGoal = goal; lastCompute = now; Compute(me, head, goal); return; }
            if ((checkT += Time.unscaledDeltaTime) < .2f || Path.Count < 2) return;
            checkT = 0;
            // izdüşüm: son ilerlemeden itibaren en yakın parça
            float bd = 1e9f; int bq = prog; Vector2 bp = Path[0];
            for (int q = Mathf.Max(0, prog - 1); q + 1 < Path.Count && q < prog + 40; q++)
            {
                Vector2 a = Path[q], b = Path[q + 1], ab = b - a; float l2 = ab.sqrMagnitude;
                var p = l2 > 1e-4f ? a + ab * Mathf.Clamp01(Vector2.Dot(me - a, ab) / l2) : a; float d = (me - p).magnitude;
                if (d < bd) { bd = d; bq = q; bp = p; }
            }
            if (bd > OFF) { if (now - lastCompute > .6f) { lastCompute = now; Compute(me, head, goal); } return; }
            if (bq > 0 || (Path[0] - bp).sqrMagnitude > 1)
            {
                Path.RemoveRange(0, bq); Path[0] = bp; prog = 0;
                Length = 0; for (int q = 0; q + 1 < Path.Count; q++) Length += (Path[q + 1] - Path[q]).magnitude;
                Version++;
            }
        }

        /// <summary>İki nokta arası yol uzunluğu (yoksa 0). Çizilen rota sonraki Tick'te yeniden hesaplanır.</summary>
        public static float RoadLength(float sx, float sz, float gx, float gz)
        {
            Compute(new Vector2(sx, sz), Vector2.zero, new Vector2(gx, gz)); float l = Length;
            Path.Clear(); Length = 0; lastGoal.x = float.NaN; return l;
        }

        /// <summary>Test için: (sx,sz) → (gx,gz) rotası (Path/Length'e yazar).</summary>
        public static void ComputeForTest(float sx, float sz, float gx, float gz) => Compute(new Vector2(sx, sz), Vector2.zero, new Vector2(gx, gz));
        public static int EdgeCount { get { if (builtLinks != Traffic.LINKS.Count) Build(); return E.Count; } }
    }
}
