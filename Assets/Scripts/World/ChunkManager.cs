using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Oyuncunun çevresindeki blokları (chunk = bir ızgara hücresi, B×B metre) kurar ve uzaklaşanları siler.
    /// JS: buildChunk / updateChunks / dropChunk / nearCols. Rastgele sayı tüketim sırası JS ile aynı tutulur.
    /// </summary>
    public partial class ChunkManager : MonoBehaviour
    {
        public class Chunk
        {
            public int i, j;
            public GameObject go;
            public readonly List<Col> cols = new List<Col>();
            public List<System.Action<Dt>> det; public GameObject near, far;   // cephe üreticileri, yakın/uzak hali (ChunkManager.Arch*.cs)
            public Instancing.Set ins;   // ortak modellerin yerleri (Instancing.cs)
            public readonly List<Occlusion.Box> solid = new List<Occlusion.Box>(); public Occlusion.Group occ, occN;   // örten bina kutuları; elenen mesh'ler: blok, yakın cephe (Occlusion.cs)
            public Vector2? shopSpot; public string shop; public bool park;
            public readonly List<Spot> spots = new List<Spot>();   // insanların işi olduğu yerler (ChunkManager.Life.cs → Vehicles/Life.cs)
            public readonly List<Vector3> lamps = new List<Vector3>();   // sokak lambası ampulleri (şehir koord.; DayNight nokta ışıkları)
        }

        public static ChunkManager I { get; private set; }
        readonly Dictionary<(int, int), Chunk> chunks = new Dictionary<(int, int), Chunk>();
        /// <summary>Yüklü bloklar (harita bina izleri için).</summary>
        public Dictionary<(int, int), Chunk>.ValueCollection Chunks => chunks.Values;
        readonly List<(int d, int i, int j)> need = new List<(int, int, int)>();
        static readonly List<Col> empty = new List<Col>();
        readonly List<Col> nearBuf = new List<Col>(512);
        GameObject waterPlane;
        public int budgetPerFrame = 2;
        public static bool LogSlow = false;
        /// <summary>Şerit işaretlerinin toplam kurulum süresi (ölçüm için).</summary>
        public static long MarkTicks; public static int MarkN;

        void Awake()
        {
            I = this;
            CityAssets.Init();
            Net.Warm();
            waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterPlane.name = "Thames"; waterPlane.layer = PlanarReflection.NOREFL;
            Destroy(waterPlane.GetComponent<Collider>());
            waterPlane.transform.localScale = new Vector3(120, 1, 120); // 1200 m
            var mr = waterPlane.GetComponent<MeshRenderer>();
            mr.sharedMaterial = CityAssets.River;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Konum etrafındaki eksik blokları (en yakından başlayarak) kurar, uzaktakileri siler.</summary>
        public void UpdateChunks(float px, float pz, int budget)
        {
            using var _perf = Perf.Chunks.Auto();
            int ci = Mathf.FloorToInt(px / B), cj = Mathf.FloorToInt(pz / B);
            need.Clear();
            for (int a = -CR; a <= CR; a++) for (int b = -CR; b <= CR; b++)
                {
                    if (a * a + b * b > CR * CR + 2) continue;
                    if (!chunks.ContainsKey((ci + a, cj + b))) need.Add((a * a + b * b, ci + a, cj + b));
                }
            need.Sort((p, q) => p.d.CompareTo(q.d));
            // en az bir blok; sonra kare başına ~6 ms dolana kadar (budget üst sınır)
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < Mathf.Min(budget, need.Count); k++) { Build(need[k].i, need[k].j); if (sw.ElapsedMilliseconds > 6 && budget < 50) break; }

            List<(int, int)> drop = null;
            foreach (var ch in chunks.Values)
                if (Mathf.Abs(ch.i - ci) > CR + 1 || Mathf.Abs(ch.j - cj) > CR + 1) (drop ??= new List<(int, int)>()).Add((ch.i, ch.j));
            if (drop != null) foreach (var k in drop) { DestroyChunk(chunks[k]); chunks.Remove(k); }

            UpdateDetail(px, pz, budget >= 30, need.Count > 0);
            waterPlane.transform.position = Ct.W(Mathf.Round(px / 50) * 50, WY, Mathf.Round(pz / 50) * 50);
        }

        /// <summary>Test: bloğu sil ve yeniden kur; mesh özetini döndür (kurulumun tekrarlanabilirliği için).</summary>
        public string RebuildHash(int i, int j)
        {
            if (chunks.TryGetValue((i, j), out var old)) { DestroyChunk(old); chunks.Remove((i, j)); }
            Build(i, j); var ch = chunks[(i, j)];
            double h = 0; int nv = 0, nt = 0, k = 0;
            foreach (var mf in ch.go.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (!m) continue; var v = m.vertices; var c = m.colors; var tr = m.triangles; nv += v.Length; nt += tr.Length / 3;
                for (int q = 0; q < v.Length; q++) h += (v[q].x * 1.3 + v[q].y * 2.7 + v[q].z * 3.1) * ((q + k) % 7 + 1) + (q < c.Length ? c[q].r * 5 + c[q].g * 7 + c[q].b * 11 : 0);
                for (int q = 0; q < tr.Length; q++) h += tr[q] * ((q % 5) + 1) * 1e-3; k++;
            }
            return $"{ch.go.transform.childCount} parça, {nv} köşe, {nt} üçgen, {ch.cols.Count} çarpışma, özet {h:F3}";
        }

        void DestroyChunk(Chunk ch)
        { Instancing.Dirty = true;
            foreach (var mf in ch.go.GetComponentsInChildren<MeshFilter>()) if (!Sign.Shared(mf)) Destroy(mf.sharedMesh);   // tabela dörtgeni ortak, yazıyı TextMesh siler
            Destroy(ch.go);
        }

        /// <summary>r metre içindeki dükkan girişi olan blok (JS: nearShop).</summary>
        public Chunk NearShop(float x, float z, float r)
        {
            int ci = Mathf.FloorToInt(x / B), cj = Mathf.FloorToInt(z / B);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    if (chunks.TryGetValue((ci + a, cj + b), out var ch) && ch.shop != null && ch.shopSpot.HasValue
                        && Hypot(ch.shopSpot.Value.x - x, ch.shopSpot.Value.y - z) < r) return ch;
            return null;
        }

        /// <summary>Bir noktanın çevresindeki (3×3 blok) çarpışma kutuları. JS: nearCols.</summary>
        /// <summary>Yakındaki çarpışma kutuları. Dönen liste paylaşılan tampondur: bir sonraki çağrıya kadar geçerli,
        /// saklanmaz/değiştirilmez (her kare yeni liste ayırmasın diye; tüm çağıranlar hemen tüketiyor).</summary>
        public List<Col> NearCols(float x, float z)
        {
            int ci = Mathf.FloorToInt(x / B), cj = Mathf.FloorToInt(z / B);
            var res = nearBuf; res.Clear();
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    if (chunks.TryGetValue((ci + a, cj + b), out var ch)) res.AddRange(ch.cols);
            if (Landmarks.I) Landmarks.I.AddNear(x, z, res); if (RiverWorld.I) RiverWorld.I.AddNear(x, z, res);
            return res.Count > 0 ? res : empty;
        }

        /// <summary>(x, z)'de, y'den çıkılabilen en yüksek basamağın üstü (Col.step). Basamaklar kendi bloğuna kayıtlıdır.</summary>
        public static bool StepFloor(float x, float z, float y, out float g)
        {
            g = 0; if (!I || !I.chunks.TryGetValue((Mathf.FloorToInt(x / B), Mathf.FloorToInt(z / B)), out var ch)) return false;
            bool any = false;
            foreach (var c in ch.cols) if (c.step && c.h > g && !c.Blocks(y) && c.Contains(x, z, 0)) { g = c.h; any = true; }
            return any;
        }

        // =====================================================================
        //  blok kurulumu
        // =====================================================================
        /// <summary>Bir bloğun inşa bağlamı: geometri kovaları + çarpışmalar + blok rastgelesi.</summary>
        class Ctx
        {
            public int i, j; public Rng r; public List<Col> cols;
            // blok kurulumunda yeniden kullanılan Geo'lar (Build eşzamanlı, iç içe çağrılmaz; ToObject mesh'e kopyalar)
            static readonly Geo[] pool = new Geo[9];
            internal static bool own; static Geo P(int k) => own ? new Geo() : (pool[k] ??= new Geo()).Clear();   // own: ortak model üretimi (ChunkManager.Share.cs), blok kurulurken iç içe çalışır
            public bool cap, lo, hasLo, green; public int style; public Geo pt; public Instancing.Set ins; public List<Occlusion.Box> solid;   // cap: model üretiliyor; lo: uzak hali; pt: boyanabilir yüzeyler; green: blok çimenlik
            public Geo road = P(0), S = P(1), W = P(2), T = P(3), bulb = P(4), mk = P(5), pr = P(6), tx = P(7), pd = P(8);   // pr/pd: iri/ufak sokak eşyası, tx: yazılar (ChunkManager.StreetProps.cs)
            public readonly List<Bld> blds = new List<Bld>(); public readonly List<System.Action<Dt>> det = new List<System.Action<Dt>>(); public readonly List<Vector2> shopAt = new List<Vector2>(); public System.Func<float, float, bool> nearRoad; public Court ct;   // mimari; ct: ChunkManager.Court.cs
            public float x0, z0, w, ax, az, A;
            public Transform go;
            public List<Vector3> lamps; public List<Spot> spots;
            public float R() => r.Next();
        }

        static Color C(string hex) => Ct.Hex(hex);
        /// <summary>Dükkân renginin boya hali: arayüzdeki parlak renk cephede solgun ve koyu durur.</summary>
        static Color Trade(string hex) { Color.RGBToHSV(Ct.Hex(hex), out float h, out float s, out float v); return Color.HSVToRGB(h, s * .72f, v * .5f); }
        static Color C(int hex) => Ct.Hex(hex);
        static readonly Color white = Color.white;
        static readonly Color cWalk = Ct.Hex(0xb9b5ad), cGrass = Ct.Hex(0x5a9a45), cPave = Ct.Hex(0xcfc6b4), cStone = Ct.Hex(0xc9c2b4),
            cTrunk = Ct.Hex(0x6b4a2e), cLeaf = Ct.Hex(0x4d8f3a), cHedge = Ct.Hex(0x47743a), cPole = Ct.Hex(0x3a3d42), cBallast = Ct.Hex(0x857e73), cMark = Ct.Hex(0xeeeeee),
            cWater = Ct.Hex(0x4aa3d8), cLamp = Ct.Hex(0xfff3cf), cDark = Ct.Hex(0x1d1d1f), cHdoor = Ct.Hex(0x1f4e8c), cRbRoad = Ct.Hex(0x3b3e44);
        static string[] Pal(float d) => d > .62f ? PAL_DOWN : d > .42f ? PAL_MID : PAL_RES;
        static Color Mul(Color c, float k) { var o = c * k; o.a = 1; return o; }

        static void Lay(GameObject g, int layer) { if (g) g.layer = layer; }
        /// <summary>Son blok kurulumunun süresi (test).</summary>
        public static double BuildMs;
        void Build(int i, int j)
        {
            using var _perf = Perf.Build.Auto();
            var ch = new Chunk { i = i, j = j, go = new GameObject($"Blok {i},{j}") };
            ch.go.transform.SetParent(transform, false);
            chunks[(i, j)] = ch;

            var x = new Ctx { i = i, j = j, r = new Rng(i, j), cols = ch.cols, go = ch.go.transform, lamps = ch.lamps, spots = ch.spots, ins = ch.ins = new Instancing.Set(), solid = ch.solid };
            x.r.Next();
            x.x0 = i * B + RW; x.z0 = j * B + RW; x.w = B - 2 * RW; x.ax = x.x0 + SW; x.az = x.z0 + SW; x.A = x.w - 2 * SW;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var info = GetBlockInfo(i, j);
            long t0 = sw.ElapsedMilliseconds;
            RoadLayer(x);
            long tm0 = sw.ElapsedTicks;
            RoadMarks(x);   // Unity'ye özel: yol ağına göre şerit işaretleri (ChunkManager.Marks.cs); Rng tüketmez
            RoadDetail(x);  // Unity'ye özel: rögar, yağmur ızgarası, altyapı kapakları (ChunkManager.Street.cs); Rng tüketmez
            MarkTicks += sw.ElapsedTicks - tm0; MarkN++;
            long t1 = sw.ElapsedMilliseconds;
            facS.Clear();
            bool zone = StreetZone.Block(i, j); if (zone) { StreetZone.Ready(); Geo.Zone = StreetZone.Keep; }   // organik sokaklar (ChunkManager.Zone.cs)
            Geo.Cuts = Metro.CutsAt(i, j) ?? (zone ? new List<Vector4>() : null);   // istasyon binası / Overground merdiveni alanı (JS: CUTS)
            try { BuildBlock(x, info, ch); if ((i, j) == NEASDEN) NeasdenSteps(x); if ((i, j) == BRITISH) BritishSteps(x); MuseumSigns(x); PedAveLayer(x); if (zone) ZoneBlock(x); Arch(x, ch); if (Geo.Cuts != null) ClipCols(ch.cols); }   // PedAveLayer: Unity'ye özel yaya caddeleri
            finally { Geo.Cuts = null; Geo.Zone = null; }
            ch.spots.RemoveAll(s => { if (s.act == Act.Sit || s.act == Act.Ground) return false; foreach (var c in ch.cols) if (!c.step && c.Contains(s.x, s.z, .12f)) return true; return false; });   // sonradan konan eşyanın içinde kalan yer
            long t2 = sw.ElapsedMilliseconds;
            if (LogSlow && t2 > 15) Debug.Log($"[AsfaltSehir] yavaş blok {i},{j} {info.kind}{(info.shore ? "/kıyı" : "")}: bilgi {t0} ms, yol {t1 - t0} ms, içerik {t2 - t1} ms");

            ch.ins.Prune((q, at) => { if (!q.detail || at.y > 2) return false; foreach (var c in ch.cols) if (!c.step && c.Contains(at.x, at.z, .02f)) return true; return false; }); ch.ins.Bake(i, j);
            var p = ch.go.transform;
            Lay(x.road.ToObject("yol", p, CityAssets.Road, false), PlanarReflection.NOREFL);   // yalnız yukarıdan görünür: yansımaya hiç girmez
            Lay(x.mk.ToObject("serit", p, CityAssets.Marks, false), PlanarReflection.NOREFL);
            x.S.ToObject("zemin+cati", p, CityAssets.Ground);
            x.W.ToObject("duvar", p, CityAssets.Wall);
            facS.ToObject("cephe sabit", p, CityAssets.Facade);
            if (dFar.g.Count > 0) { ch.far = new GameObject("cephe uzak"); ch.far.transform.SetParent(p, false); dFar.g.ToObject("cephe", ch.far.transform, CityAssets.Facade); dFar.r.ToObject("parmaklik", ch.far.transform, CityAssets.Rail, false); }
            x.T.ToObjectLod("agac", p, CityAssets.Tree);
            x.bulb.ToObject("lamba", p, CityAssets.Bulb, false);
            x.pr.ToObject("esya", p, CityAssets.Prop);
            Lay(x.pd.ToObjectNear("ufak esya", p, CityAssets.Prop, 125), PlanarReflection.SMALL);
            Lay(x.tx.ToObjectNear("yazi", p, CityAssets.Letters, 90, false), PlanarReflection.SMALL);
            BuildMs = sw.Elapsed.TotalMilliseconds;
            if (ch.shopSpot.HasValue) ShopMarker(p, ch.shopSpot.Value, Net.SHOPS[ch.shop]);
            if (LogSlow && sw.ElapsedMilliseconds > 8) Debug.Log($"[AsfaltSehir] blok {i},{j} {info.kind}: toplam {sw.ElapsedMilliseconds} ms (bilgi {t0}, yol {t1 - t0}, içerik {t2 - t1}, mesh {sw.ElapsedMilliseconds - t2})");
        }

        /// <summary>Dükkan girişi: yerde yalnız yakında görünen ince halka. JS'deki 14 m'lik ışık sütunu yok: sokağı oyun gibi gösteriyordu, yeri haritadaki simge ve E ipucu tutar.
        /// JS: G.ring + S.ringM.</summary>
        static void ShopMarker(Transform p, Vector2 sp, Net.ShopDef S)
        {
            var c = C(S.col);
            var ring = new Geo();
            const int N = 32;
            for (int k = 0; k < N; k++)
            {
                float a = k * Mathf.PI * 2 / N, b = (k + 1) * Mathf.PI * 2 / N;
                Vector3 V(float r, float t) => new Vector3(sp.x + Mathf.Cos(t) * r, .32f, sp.y + Mathf.Sin(t) * r);
                ring.QuadAuto(V(2.62f, a), V(2.62f, b), V(2.72f, b), V(2.72f, a), c);
            }
            Lay(ring.ToObjectNear("dukkan halkasi", p, CityAssets.ShopRing, 22, false), PlanarReflection.NOREFL);
        }

        /// <summary>JS'deki büyük yol düzlemi (y=0, ızgara dokulu) bu bloğun hücresi kadarı; suyun olduğu yerde delik + kıyı duvarı.</summary>
        static void RoadLayer(Ctx x)
        {
            float bx = x.i * B, bz = x.j * B, cx = bx + B / 2, cz = bz + B / 2;
            bool dry = RiverD(cx, cz) > HWR + B * .75f && DockD(cx, cz) > B * .75f;
            if (dry) x.road.QuadUV(new Vector3(bx, 0, bz + B), new Vector3(bx + B, 0, bz + B), new Vector3(bx + B, 0, bz), new Vector3(bx, 0, bz), Vector3.up, white, 1 / B);
            else x.road.SlabPred(bx, bz, bx + B, bz + B, WY - .4f, 0, white, (px, pz) => !Water(px, pz) && !(Thames.OpenAt(px, pz) && Wet(px, pz)), 1 / B, x.S, 2, 1);   // altı açık köprüler: tabliye Landmarks'ta
        }

        void BuildBlock(Ctx x, BlockInfo info, Chunk ch)
        {
            int i = x.i, j = x.j; float x0 = x.x0, z0 = x.z0, w = x.w, ax = x.ax, az = x.az, A = x.A; var cols = x.cols;

            if (info.kind == BlockKind.Out)
            {
                OutRect(i, j, out float a, out float b, out float c, out float e);
                bool nearR = RiverD((a + c) / 2, (b + e) / 2) < HWR + 60;
                if (nearR) x.S.SlabPred(a, b, c, e, 0, .25f, cGrass, (px, pz) => RiverD(px, pz) >= HWR);
                else x.S.Box(a, 0, b, c, .25f, e, cGrass);
                var tr = new List<Vector4>();
                for (int k = 0; k < 7; k++)
                {
                    float px = a + 3 + x.R() * (c - a - 6), pz = b + 3 + x.R() * (e - b - 6);
                    if (!nearR || RiverD(px, pz) > HWR + 3) tr.Add(new Vector4(px, .25f, pz, .8f + x.R() * .7f));
                }
                x.green = true; Trees(x, tr);
                return;
            }
            // nehre dalan köprüsüz sokak ucu: kıyıya kadar taş döşeli yaya kaldırımı
            {
                // cadde testi komşu 3×3 bloğun cadde parçalarıyla (mkAve, RoadMarks hazırlar): Net.OnAveRoad yalnız noktanın
                // düştüğü bloğa kayıtlı parçalara bakıyor, blok sınırında kenar sıçrayıp döşemede basamak bırakıyordu
                System.Func<float, float, bool> ok = (px, pz) => !Wet(px, pz) && !OnAveNear(px, pz) && !Net.OnRbRoad(px, pz);
                if (Net.HWP(i, j)) x.S.SlabPred(i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW, 0, .25f, cPave, ok, 0, null, .5f);
                if (Net.VWP(i, j)) x.S.SlabPred(i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW, 0, .25f, cPave, ok, 0, null, .5f);
                if (Net.RivN(i, j)) x.S.SlabPred(i * B - RW, j * B - RW, i * B + RW, j * B + RW, 0, .25f, cPave, ok, 0, null, .5f);   // satır ,5 m: kavisli kenar daha az köşeli
                else if (Net.ShoreNode(i, j)) { int I = i, J = j; x.S.SlabPred(i * B - RW, j * B - RW, i * B + RW, j * B + RW, 0, .25f, cPave, (px, pz) => ok(px, pz) && Net.ShorePocket(px, pz, I, J), 0, null, .5f); }
            }
            if (info.kind == BlockKind.Water) return;
            if (info.kind != BlockKind.Ave && info.kind != BlockKind.Rb) x.S.Box(x0, 0, z0, x0 + w, .25f, z0 + w, cWalk);

            var lamps = new List<Vector3>();
            foreach (var (a, b) in new[] { (1f, 1f), (1, w - 1), (w - 1, 1), (w - 1, w - 1), (w / 2, 1), (w / 2, w - 1), (1, w / 2), (w - 1, w / 2) }) lamps.Add(new Vector3(x0 + a, .25f, z0 + b));
            if (info.kind == BlockKind.Ave)
            {
                var sg = info.ave.Keys.ToList();
                lamps = lamps.Where(p => sg.All(g => Net.SegDist(p.x, p.z, g) > RW + .8f) && (!info.shore || WetD(p.x, p.z) > 1.5f)).ToList();
                aveKeep = null; aveMask = null;
                if (!InCommon(i, j)) lamps.AddRange(AveBlock(x, info.d, info.ave, info.shore));   // Clapham Common: CommonBlock
                if (aveKeep != null || aveMask != null)
                {   // kesilen sivri uçlarda / atılan adacıklarda kalan lambalar gider; iç içe ikiz lambalar teke iner
                    var keep = new List<Vector3>();
                    foreach (var p in lamps)
                        if (OnWalk(p.x, p.z, .4f) && keep.All(q => Hypot(q.x - p.x, q.z - p.z) > 3)) keep.Add(p);
                    lamps = keep; aveKeep = null; aveMask = null;
                }
            }
            if (info.kind == BlockKind.Rb)
            {
                var R = info.rb;
                lamps = lamps.Where(p => Hypot(p.x - R.x, p.z - R.z) > Net.RO + SW + 1).ToList();
                lamps.AddRange(RbBlock(x, info.d, R));
            }
            if (info.lm != null && System.Text.RegularExpressions.Regex.IsMatch(info.lm, "^[crgv]park$")) lamps.Clear();
            if (Net.CAMB.Contains((i, j))) { var cm = Net.CAM; lamps.RemoveAll(p => p.x > cm.xMin - 2 && p.x < cm.xMax + 2 && p.z > cm.yMin - 2 && p.z < cm.yMax + 2); }
            var site = SiteAt(i, j); if (site != null) lamps.RemoveAll(p => SiteIn(site, p.x, p.z, RW + SW));   // stad: yalnız çevre kaldırımında
            if (info.lm != null && ChurchOf(info.lm) is Church chu) lamps.RemoveAll(p => chu.Hit(p.x, p.z, 1) || Mathf.Abs(p.x - (chu.i + 1) * B) < RW + SW);   // kilisenin ve kapalı sokağın içinde lamba olmaz
            if (Geo.Zone != null) lamps.RemoveAll(p => { float q = StreetZone.Asphalt(p.x, p.z); return q < .4f || q > 2.6f || StreetZone.StreetD(p.x, p.z) < 1; });
            Lamps(x, lamps);
            if ((info.kind == BlockKind.Normal || info.kind == BlockKind.Park || info.kind == BlockKind.Home) && !InCommon(i, j))
                SidewalkDetail(x);   // Unity'ye özel: bordür, hissedilir zemin, sokak eşyası (ChunkManager.Street.cs); Rng tüketmez

            Streets(x);
            WaterlooTerminal(x);   // Unity'ye özel: Waterloo tren holü ve Victory Arch (ChunkManager.Waterloo.cs)

            if (site != null) StadiumBuild(x, site);   // gerçek ölçülü futbol stadı (ChunkManager.StadiumBuild.cs)
            else if (info.kind == BlockKind.Landmark)
            {
                bool stone = StoneLm(info.lm);
                x.S.Box(ax, .245f, az, ax + A, .295f, az + A, stone ? cStone : cGrass);
                bool bigPark = System.Text.RegularExpressions.Regex.IsMatch(info.lm, "^[crgv]park$");
                if (bigPark) x.S.Box(x0, .255f, z0, x0 + w, .305f, z0 + w, cGrass);
                // yapının kendisi: Landmarks.cs (pişirilmiş, sabit); "x" ile başlayanlar Unity'ye özel ek yapılar
                if (info.lm[0] == 'x') BuildExtra(x, info.lm);
                else Monument(x, info.lm);
            }
            else if (info.kind == BlockKind.Ave || info.kind == BlockKind.Rb) { if (InCommon(i, j)) { ch.park = true; CommonBlock(x, info); } }
            else if (info.kind == BlockKind.Home) Home(x);
            else if (info.shop != null && Net.SHOPS[info.shop].eat) { Eatery(x, info.shop); ch.shop = info.shop; ch.shopSpot = Net.ShopSpot(i, j); }
            else if (info.shop != null)
            {
                var S = Net.SHOPS[info.shop]; float bx0 = ax + 2, bx1 = ax + A - 2, bz0 = az + A * .45f, bz1 = az + A - 1.5f; var c = Trade(S.col);
                ShopHall(x, bx0, bz0, bx1, bz1, 9, Color.Lerp(C(S.wall), C(0xd8d0bf), .75f), c, true);
                x.S.Box(bx0 + 1, 5.3f, bz0 - 1.3f, bx1 - 1, 5.5f, bz0, c);
                // tabela (JS: G.sign 16×3 düzlem, y 7,4, S.sign = label(ad büyük harf, renk, beyaz)); arkasında ince levha
                x.S.Box((bx0 + bx1) / 2 - 8, 5.9f, bz0 - .12f, (bx0 + bx1) / 2 + 8, 8.9f, bz0, c);
                Sign.Make(x.go, S.name.ToUpperInvariant(), c, white, (bx0 + bx1) / 2, 7.4f, bz0 - .14f, Mathf.PI, 16, 3, 0);
                cols.Add(Col.AABB(bx0, bz0, bx1, bz1, 9));
                ch.shop = info.shop; ch.shopSpot = Net.ShopSpot(i, j);
            }
            else if (InCommon(i, j)) { ch.park = true; CommonBlock(x, info); }   // Unity'ye özel: ChunkManager.Common.cs
            else if (info.park) { ch.park = true; Park(x, info.hp); }
            else NormalBlock(x, info.d);
        }

        /// <summary>(px, pz) araç caddesi asfaltında mı; bloğun 3×3 komşuluğundaki tüm cadde parçalarıyla (yaya caddeleri hariç).</summary>
        static bool OnAveNear(float px, float pz)
        {
            foreach (var g in mkAve) if (!g.ped && Net.SegDist(px, pz, g) < RW) return true;
            return false;
        }

        internal static void OutRect(int i, int j, out float a, out float b, out float c, out float e)
        {
            a = i * B; c = a + B; b = j * B; e = b + B;
            bool iz = j >= ZJ0 && j < ZJ1, ix = i >= XI0 && i < XI1;
            if (iz && i == XI1) a += RW; if (iz && i == XI0 - 1) c -= RW; if (ix && j == ZJ1) b += RW; if (ix && j == ZJ0 - 1) e -= RW;
        }

        /// <summary>Kesiklere taşan çarpışma kutularını kırp; daire/döndürülmüş olanları sil. JS: clipCols.</summary>
        static void ClipCols(List<Col> cols)
        {
            for (int k = cols.Count - 1; k >= 0; k--)
            {
                var o = cols[k]; float ex = Mathf.Abs(o.c) * o.hw + Mathf.Abs(o.s) * o.hd, ez = Mathf.Abs(o.s) * o.hw + Mathf.Abs(o.c) * o.hd;
                float X0 = o.cx - ex, X1 = o.cx + ex, Z0 = o.cz - ez, Z1 = o.cz + ez;
                if (!Geo.CutHit(X0, Z0, X1, Z1, out _)) continue;
                if (o.round || (Mathf.Abs(o.s) > .01f && Mathf.Abs(o.c) > .01f))
                {   // çapraz kutu: çevreleyen dikdörtgeni değil kendisi kesiğe giriyorsa kalkar; 90° dönük olan düz kutu gibi kırpılır (kalkınca binanın içinden yürünüyordu)
                    bool hit = false; foreach (var c in Geo.Cuts) if (Col.ObbHit(o, Col.AABB(c.x, c.y, c.z, c.w, 1), 0)) { hit = true; break; }
                    if (hit) cols.RemoveAt(k); continue;
                }
                if (!Geo.ClipRect(ref X0, ref Z0, ref X1, ref Z1)) cols.RemoveAt(k);
                else { cols[k] = Col.AABB(X0, Z0, X1, Z1, o.h); cols[k].step = o.step; }
            }
        }

        // ---------- ortak parçalar ----------
        /// <summary>JS addMesh(unit…, x,y,z, sx,sy,sz): merkez + boyut ile kutu.</summary>
        static void BoxC(Geo g, float x, float y, float z, float sx, float sy, float sz, Color c) =>
            g.Box(x - sx / 2, y - sy / 2, z - sz / 2, x + sx / 2, y + sy / 2, z + sz / 2, c);
        /// <summary>JS addMesh(G.cyl…, x,y,z, rx,h,rz): merkez y, yükseklik h.</summary>
        static void CylC(Geo g, float x, float y, float z, float rx, float h, float rz, Color c, int seg = 16) => g.Cyl(x, y - h / 2, z, rx, h, rz, c, seg);

        static void Trees(Ctx x, List<Vector4> pts)
        {
            foreach (var p in pts) SolidTree(x, p.x, p.y, p.z, p.w);
        }
        /// <summary>Gövdesi çarpışmalı ağaç; blok içindeki her ağaç buradan geçmeli (x.T.Tree tek başına çarpışma eklemez). İstasyon kesiğine denk gelen dikilmez.</summary>
        static void SolidTree(Ctx x, float px, float y, float pz, float s)
        {
            if (Geo.Cuts != null && Geo.CutPt(px, pz, 1.2f)) return;
            PutTree(x, px, y, pz, s, cLeaf); Under(x, px, y, pz, s);
            x.cols.Add(Col.AABB(px - .4f, pz - .4f, px + .4f, pz + .4f, 5));
        }

        static void Lamps(Ctx x, List<Vector3> pts)
        {
            foreach (var p in pts)
            {
                if (Geo.Cuts != null && Geo.CutPt(p.x, p.z, .8f)) continue;
                LampPost(x, p, District(x.i, x.j) > .62f);   // Unity'ye özel: ChunkManager.StreetProps.cs
            }
        }

        static float Hgt(Ctx x, float d) => JsRound((d > .62f ? 20 + x.R() * x.R() * 45 : d > .42f ? 11 + x.R() * 9 : 8 + x.R() * 5) / 3.2f) * 3.2f + .25f;

        // ---------- cadde ve kıyı blokları (JS: aveBlock) ----------
        /// <summary>Noktanın segmentlere en kısa uzaklığı (LINQ All/Any yerine: sıcak yolda closure ayırmaz; sonuç aynı).</summary>
        static float MinSegD(List<Net.Seg> sg, float px, float pz)
        {
            float m = float.PositiveInfinity;
            for (int k = 0; k < sg.Count; k++) { float d = Net.SegDist(px, pz, sg[k]); if (d < m) m = d; }
            return m;
        }
        static float MinSegD(HashSet<Net.Seg> sg, float px, float pz)
        {
            float m = float.PositiveInfinity;
            foreach (var g in sg) { float d = Net.SegDist(px, pz, g); if (d < m) m = d; }
            return m;
        }

        /// <summary>Blok karesinde caddeye uzaklık (kıvrımlı caddede blok başına ~20 parça var; hepsini her örnekte gezmek kurulumu 5 kat
        /// uzatıyordu). Kare SC'lik hücrelere bölünür, hücre yalnız FAR'dan yakın olabilecek parçaları tutar: FAR'dan küçük uzaklıklar
        /// tam, gerisi FAR ya da daha büyük bir değer. Eşikler (en çok RW+SW+0,3) FAR'ın altında olduğundan sonuç değişmez.</summary>
        sealed class SegField
        {
            const float SC = 6.4f, FAR = 14; const int N = 10;   // 64 m: blok + yol
            readonly float ox, oz; readonly List<Net.Seg> all; readonly Net.Seg[][] cell = new Net.Seg[N * N][];
            static readonly List<Net.Seg> tmp = new List<Net.Seg>();
            public SegField(int i, int j, List<Net.Seg> segs) { ox = i * B; oz = j * B; all = segs; }
            public float D(float px, float pz)
            {
                int a = Mathf.FloorToInt((px - ox) / SC), b = Mathf.FloorToInt((pz - oz) / SC);
                if (a < 0 || b < 0 || a >= N || b >= N) return MinSegD(all, px, pz);
                var c = cell[b * N + a];
                if (c == null)
                {
                    tmp.Clear(); float cx = ox + (a + .5f) * SC, cz = oz + (b + .5f) * SC;
                    foreach (var g in all) if (Net.SegDist(cx, cz, g) < FAR + SC * .7072f + .01f) tmp.Add(g);
                    cell[b * N + a] = c = tmp.ToArray();
                }
                float m = 99; for (int k = 0; k < c.Length; k++) { float d = Net.SegDist(px, pz, c[k]); if (d < m) m = d; }
                return m;
            }
        }

        static List<Vector3> AveBlock(Ctx x, float d, Dictionary<Net.Seg, float> segMap, bool shore)
        {
            float x0 = x.x0, z0 = x.z0, w = x.w, ax = x.ax, az = x.az, A = x.A;
            var segs = segMap.Keys.ToList(); var cut = segs.Where(g => segMap[g] < RW).ToList();
            var pcs = new List<List<Vector2>> { new List<Vector2> { new Vector2(x0, z0), new Vector2(x0 + w, z0), new Vector2(x0 + w, z0 + w), new Vector2(x0, z0 + w) } };
            foreach (var g in cut)
            {
                float c = g.ax * g.nx + g.az * g.nz; var np = new List<List<Vector2>>();
                foreach (var p in pcs) foreach (float sg in new[] { 1f, -1f })
                    {
                        var q = Geo.ClipHalf(p, g.nx, g.nz, c + sg * RW, sg);
                        if (q.Count > 2 && Mathf.Abs(Geo.PolyArea(q)) > .3f) np.Add(q);
                    }
                pcs = np;
            }
            var placed = new List<Col>(); var pal = Pal(d);
            var field = new SegField(x.i, x.j, segs); var cutSegs = segs.Where(g => !g.ped).ToList();
            var cutField = cutSegs.Count == segs.Count ? field : new SegField(x.i, x.j, cutSegs);
            bool dry = !shore && RiverD(x0 + w / 2, z0 + w / 2) > HWR + B && DockD(x0 + w / 2, z0 + w / 2) > B;   // blokta su yok
            if (shore || cut.Any(g => Net.AVE[g.k].curvy))   // kıvrımlı cadde bloğu kesmiyorsa düz kare yeter
            {   // kavisli cadde / kıyı: koşul örneklenir; WalkMask dar kamaları ve adacıkları ayıklar (Unity'ye özel)
                System.Func<float, float, bool> walk = (px, pz) => (dry || WetD(px, pz) >= 0) && field.D(px, pz) >= RW;
                // maske yaya caddelerini kesici saymaz: promenadın yanındaki şerit ince ama boş değil (PedAveLayer döşer)
                var mask = new WalkMask(x0, z0, w, (px, pz) => (dry || WetD(px, pz) >= 0) && cutField.D(px, pz) >= RW, RoadSides(x.i, x.j)); aveMask = mask;
                // satır aralığı ,5 m (JS 1 m): kavisli kenar daha az köşeli
                x.S.SlabPred(x0, z0, x0 + w, z0 + w, 0, .25f, cWalk, (px, pz) => walk(px, pz) && mask.Edge(px, pz), 0, null, .5f);
            }
            else { pcs = TidyPieces(pcs); aveKeep = pcs; foreach (var p in pcs) x.S.Slab(p, 0, .25f, cWalk); }
            bool Clear(float px, float pz, float m) => field.D(px, pz) > m && (dry || WetD(px, pz) > 10.5f);
            bool InA(float px, float pz) => px >= ax - .01f && px <= ax + A + .01f && pz >= az - .01f && pz <= az + A + .01f;
            bool TryB(float cx, float cz, float bw, float bd, float a, float h)
            {
                var o = Col.OBB(cx, cz, bw / 2, bd / 2, a, h);
                for (int u = -1; u <= 1; u++) for (int v = -1; v <= 1; v++)
                    {
                        float lx = u * bw / 2, lz = v * bd / 2, px = cx + lx * o.c + lz * o.s, pz = cz - lx * o.s + lz * o.c;
                        if (!InA(px, pz) || !Clear(px, pz, RW + SW + .3f)) return false;
                    }
                foreach (var q in placed) if (Col.ObbHit(o, q, .15f)) return false;
                placed.Add(o); x.cols.Add(o);
                var col = C(x.r.Pick(pal));
                if (h < 16 && x.R() < .5f) x.r.Pick(ROOFS);   // Rng sırası JS ile aynı
                AddB(x, cx, cz, bw, bd, a, h, o);
                return true;
            }
            x.nearRoad = (px, pz) => field.D(px, pz) < RW + SW + 4 || (shore && WetD(px, pz) < 13);
            var lamps = new List<Vector3>(); var tr = new List<Vector4>();
            // Unity'ye özel: banliyöde (ChunkManager.Suburb.cs) cadde ve sokak sıraları yerine ikiz evler; kıyı blokları eskisi gibi
            bool semi = !shore && Suburb(x.i, x.j);
            if (semi) SemiAve(x, segs, segMap, (px, pz) => InA(px, pz) && Clear(px, pz, RW + SW + .3f), placed, tr);
            foreach (var g in segs)
            {
                if (segMap[g] > RW + SW + 6) continue;
                float ang = Mathf.Atan2(-g.dz, g.dx);
                var ts = new[] { (ax, az), (ax + A, az), (ax + A, az + A), (ax, az + A) }.Select(p => (p.Item1 - g.ax) * g.dx + (p.Item2 - g.az) * g.dz).ToArray();
                float t0 = Mathf.Max(0, ts.Min() - 2), t1 = Mathf.Min(g.len, ts.Max() + 2);
                if (!semi) foreach (float sd in new[] { -1f, 1f })
                {
                    float t = t0; bool shops = !g.ped && Geo.TH(g.k * 16, x.i * 64 + x.j * 8 + sd, 472) < (d > .42f ? .75f : .35f);   // çarşı caddesi
                    while (t < t1)
                    {
                        float f = 7 + x.R() * 6, dp = (d > .62f ? 13 : 10) + x.R() * 4, h = Hgt(x, d);
                        bool At(float ff) { float off = RW + SW + .6f + dp / 2; return TryB(g.ax + g.dx * (t + ff / 2) + g.nx * sd * off, g.az + g.dz * (t + ff / 2) + g.nz * sd * off, ff, dp, ang, h); }
                        void Shops(float ff) { if (shops) ShopRow(x, new Fr(g.ax + g.dx * t + g.nx * sd * (RW + SW + .6f), g.az + g.dz * t + g.nz * sd * (RW + SW + .6f), g.dx, g.dz, g.nx * sd, g.nz * sd), ff); }
                        if (At(f)) { Shops(f); t += f + .15f; } else if (At(f * .55f)) { Shops(f * .55f); t += f * .55f + .15f; } else t += 1.5f;
                    }
                }
                if (segMap[g] < RW)
                    for (float t = 4 + Mod(g.s0, 24); t < g.len; t += 12)
                        foreach (float sd in new[] { -1f, 1f })
                        {
                            float px = g.ax + g.dx * t + g.nx * sd * (RW + 1.2f), pz = g.az + g.dz * t + g.nz * sd * (RW + 1.2f);
                            if (px > x0 + .4f && px < x0 + w - .4f && pz > z0 + .4f && pz < z0 + w - .4f && Clear(px, pz, RW + .8f))
                            { if (JsRound(t / 12) % 2 != 0) tr.Add(new Vector4(px, .25f, pz, .7f)); else lamps.Add(new Vector3(px, .25f, pz)); }
                        }
            }
            if (shore)
            {   // nehir kıyısı: bankayı izleyen kavisli cephe sırası, kıyı yolunda ağaçlar ve lambalar
                float bx0 = x0 - 40, bx1 = x0 + w + 40, bz0 = z0 - 40, bz1 = z0 + w + 40, dp = (d > .62f ? 13 : 10) + x.R() * 3, h = Hgt(x, d); int acc = 0;
                foreach (float sd in new[] { -1f, 1f })
                {
                    float t = 0;
                    for (int k = 0; k < RS.Count - 1; k++)
                    {
                        Vector2 pa = RS[k], pb = RS[k + 1];
                        if (pa.x < bx0 || pa.x > bx1 || pa.y < bz0 || pa.y > bz1) continue;
                        float l = Hypot(pb.x - pa.x, pb.y - pa.y), tx = (pb.x - pa.x) / l, tz = (pb.y - pa.y) / l, nx = -tz * sd, nz = tx * sd;
                        for (float u = 0; u < l; u += 1)
                        {
                            t -= 1; if (t > 0) continue;
                            float px = pa.x + tx * u, pz = pa.y + tz * u, f = 7 + x.R() * 5, o = HWR + 11 + dp / 2;
                            if (TryB(px + nx * o, pz + nz * o, f, dp, Mathf.Atan2(-tz, tx), x.R() < .3f ? Hgt(x, d) : h)) t = f + .2f; else t = 1.5f;
                            float qx = px + nx * (HWR + 2), qz = pz + nz * (HWR + 2);
                            if ((acc++) % 9 == 0 && qx > x0 + .5f && qx < x0 + w - .5f && qz > z0 + .5f && qz < z0 + w - .5f && WetD(qx, qz) > 1 && MinSegD(segs, qx, qz) > RW + .8f)
                            { if (((acc >> 3) % 2) != 0) tr.Add(new Vector4(qx, .25f, qz, .7f)); else lamps.Add(new Vector3(qx, .25f, qz)); }
                        }
                    }
                }
            }
            float dep = d > .42f ? 13 : 11;
            void Row(float rx, float rz, float len, bool alongX)
            {
                float p = 0;
                while (p < len - .5f)
                {
                    float wd = Mathf.Min(len - p, 6 + x.R() * 6); if (len - p - wd < 5) wd = len - p;
                    if (alongX) TryB(rx + p + wd / 2, rz + dep / 2, wd, dep, 0, Hgt(x, d)); else TryB(rx + dep / 2, rz + p + wd / 2, wd, dep, Mathf.PI / 2, Hgt(x, d));
                    p += wd;
                }
            }
            if (!semi) { Row(ax, az, A, true); Row(ax, az + A - dep, A, true); Row(ax, az + dep, A - 2 * dep, false); Row(ax + A - dep, az + dep, A - 2 * dep, false); }
            foreach (var g in cut)
            {
                if (g.ped || Geo.Zone != null) continue;   // yaya caddesinde şerit çizgisi yok; bölgede ZoneMarks çizer
                float ang = Mathf.Atan2(-g.dz, g.dx);
                for (float t = 1.5f; t < g.len; t += 6)
                {
                    float px = g.ax + g.dx * t, pz = g.az + g.dz * t;
                    if (px > x0 + 1.6f && px < x0 + w - 1.6f && pz > z0 + 1.6f && pz < z0 + w - 1.6f) x.mk.OBox(px, pz, 3, .14f, ang, .002f, MY, cWht);   // zemin mesh'indeyken kaldırım taşı sanılıp derz çiziliyordu
                }
            }
            if (aveKeep != null || aveMask != null) tr.RemoveAll(p => !OnWalk(p.x, p.z, .6f));
            Trees(x, tr);
            AveKerb(x, segs, field, lamps, tr, placed);   // bordür, park edenler, cadde eşyası (ChunkManager.Kerb.cs); Rng tüketmez
            SidewalkDetail(x, true);
            return lamps;
        }

        // ---------- çapraz cadde kaldırımlarının toparlanması (Unity'ye özel) ----------
        // Blok karesi caddenin iki kenarından kırpılınca ızgara yolu ile cadde arasında dar açılı kamalar ve kavşağın içine düşen
        // küçük üçgenler kalıyordu (kavşak asfaltında 1–30 m²'lik kaldırım adacıkları, sivri uçta iki lamba).
        // Parçalar dışbükey (kare ∩ yarım düzlemler): dar köşe genişliğin WMIN'e indiği yerden kesilir, sonra küçük/ince parça atılır.
        // Kalan parçalar aveKeep'te: lamba ve ağaçlar bunların dışındaysa kurulmaz.
        static List<List<Vector2>> aveKeep;
        static WalkMask aveMask;   // kavisli cadde / kıyı blokları (WalkMask.cs)
        /// <summary>Bloğun dört kenarındaki ızgara sokağı araçlara açık mı (güney H(i,j), kuzey H(i,j+1), batı V(i,j), doğu V(i+1,j)).</summary>
        public static bool[] RoadSides(int i, int j) => new[] { !Net.HClosed(i, j), !Net.HClosed(i, j + 1), !Net.VClosed(i, j), !Net.VClosed(i + 1, j) };
        static bool OnWalk(float px, float pz, float m) => aveMask != null ? aveMask.Keep(px, pz, m) : OnKeep(px, pz, m);
        const float WMIN = 2.4f, SHARP = 50 * Mathf.Deg2Rad, PMIN_A = 12, PMIN_T = 1.1f;

        static List<List<Vector2>> TidyPieces(List<List<Vector2>> pcs)
        {
            var res = new List<List<Vector2>>();
            foreach (var p0 in pcs)
            {
                var p = Dedup(p0);
                for (int it = 0; it < 6 && p.Count > 2; it++)
                {
                    bool cut = false; int n = p.Count;
                    for (int k = 0; k < n && !cut; k++)
                    {
                        Vector2 v = p[k], a = (p[(k + n - 1) % n] - v).normalized, b = (p[(k + 1) % n] - v).normalized;
                        float ang = Mathf.Acos(Mathf.Clamp(Vector2.Dot(a, b), -1, 1));
                        if (ang >= SHARP || ang < 1e-4f) continue;
                        // açıortay boyunca uçtan dd uzakta genişlik WMIN: oradan dik kes, uç tarafı at
                        Vector2 bis = (a + b).normalized; float dd = WMIN / (2 * Mathf.Tan(ang / 2));
                        p = Dedup(Geo.ClipHalf(p, bis.x, bis.y, Vector2.Dot(v, bis) + dd, 1));
                        cut = true;
                    }
                    if (!cut) break;
                }
                if (p.Count < 3) continue;
                float A = Mathf.Abs(Geo.PolyArea(p)), P = 0;
                for (int k = 0; k < p.Count; k++) P += (p[(k + 1) % p.Count] - p[k]).magnitude;
                if (A < PMIN_A || 2 * A / P < PMIN_T) continue;
                res.Add(p);
            }
            return res;
        }

        static List<Vector2> Dedup(List<Vector2> p)
        {
            var o = new List<Vector2>(p.Count);
            foreach (var q in p) if (o.Count == 0 || (q - o[o.Count - 1]).sqrMagnitude > 1e-4f) o.Add(q);
            while (o.Count > 1 && (o[0] - o[o.Count - 1]).sqrMagnitude < 1e-4f) o.RemoveAt(o.Count - 1);
            return o;
        }

        /// <summary>(px, pz) kalan kaldırım parçalarından birinin içinde mi (kenarlardan en az m içeride).</summary>
        static bool OnKeep(float px, float pz, float m)
        {
            foreach (var p in aveKeep)
            {
                float sgn = Geo.PolyArea(p) >= 0 ? 1 : -1; bool inside = true;
                for (int k = 0; k < p.Count && inside; k++)
                {
                    Vector2 a = p[k], b = p[(k + 1) % p.Count], e = b - a; float l = e.magnitude; if (l < 1e-4f) continue;
                    if (sgn * (e.x * (pz - a.y) - e.y * (px - a.x)) / l < m) inside = false;
                }
                if (inside) return true;
            }
            return false;
        }

        // ---------- göbekli kavşak blokları (JS: rbBlock) ----------
        static List<Vector3> RbBlock(Ctx x, float d, Net.RB R)
        {
            int i = x.i, j = x.j; float x0 = x.x0, z0 = x.z0, w = x.w, ax = x.ax, az = x.az, A = x.A, RO = Net.RO;
            float sx = Mathf.Sign(i * B + B / 2 - R.x), sz = Mathf.Sign(j * B + B / 2 - R.z), e = Mathf.Sqrt(RO * RO - RW * RW);
            var near = new Vector2(R.x + sx * RW, R.z + sz * RW);
            var Cn = new[] { new Vector2(x0, z0), new Vector2(x0 + w, z0), new Vector2(x0 + w, z0 + w), new Vector2(x0, z0 + w) };
            int k = System.Array.FindIndex(Cn, p => Mathf.Abs(p.x - near.x) < .01f && Mathf.Abs(p.y - near.y) < .01f);
            var prev = Cn[(k + 3) % 4]; bool horiz = Mathf.Abs(prev.y - near.y) < .01f;
            var Pa = horiz ? new Vector2(R.x + sx * e, R.z + sz * RW) : new Vector2(R.x + sx * RW, R.z + sz * e);
            var Pb = horiz ? new Vector2(R.x + sx * RW, R.z + sz * e) : new Vector2(R.x + sx * e, R.z + sz * RW);
            float a1 = Mathf.Atan2(Pa.y - R.z, Pa.x - R.x), a2 = Mathf.Atan2(Pb.y - R.z, Pb.x - R.x), da = Mathf.Atan2(Mathf.Sin(a2 - a1), Mathf.Cos(a2 - a1));
            var arc = new List<Vector2>();
            for (int n = 0; n <= 12; n++) { float a = a1 + da * n / 12; arc.Add(new Vector2(R.x + Mathf.Cos(a) * RO, R.z + Mathf.Sin(a) * RO)); }
            var poly = new List<Vector2>();
            for (int q = 0; q < 4; q++) { int id = (k + 2 + q) % 4; if (id == k) poly.AddRange(arc); else poly.Add(Cn[id]); }
            if (Geo.PolyArea(poly) > 0) { var rest = poly.Skip(1).Reverse().ToList(); poly = new List<Vector2> { poly[0] }; poly.AddRange(rest); }
            x.S.Slab(poly, 0, .25f, cWalk);
            var placed = new List<Col>(); var pal = Pal(d);
            x.nearRoad = (px, pz) => Hypot(px - R.x, pz - R.z) < RO + SW + 4;
            bool InA(float px, float pz) => px >= ax - .01f && px <= ax + A + .01f && pz >= az - .01f && pz <= az + A + .01f;
            bool TryB(float cx, float cz, float bw, float bd, float a, float h)
            {
                var o = Col.OBB(cx, cz, bw / 2, bd / 2, a, h);
                for (int u = -1; u <= 1; u++) for (int v = -1; v <= 1; v++)
                    {
                        float lx = u * bw / 2, lz = v * bd / 2, px = cx + lx * o.c + lz * o.s, pz = cz - lx * o.s + lz * o.c;
                        if (!InA(px, pz) || Hypot(px - R.x, pz - R.z) < RO + SW + .5f) return false;
                    }
                foreach (var q in placed) if (Col.ObbHit(o, q, .15f)) return false;
                placed.Add(o); x.cols.Add(o);
                var col = C(x.r.Pick(pal));
                if (h < 16 && x.R() < .5f) x.r.Pick(ROOFS);   // Rng sırası JS ile aynı
                AddB(x, cx, cz, bw, bd, a, h, o);
                return true;
            }
            {
                float dp = (d > .62f ? 13 : 10) + x.R() * 3, rr = RO + SW + .7f + dp / 2, h = Suburb(i, j) ? H2 : Hgt(x, d), a = a1, sg = Mathf.Sign(da), aEnd = a1 + da;
                while (sg * (aEnd - a) > .05f)
                {
                    float f = 7 + x.R() * 4, dth = f / rr, am = a + sg * dth / 2, tx = -Mathf.Sin(am), tz = Mathf.Cos(am);
                    if (TryB(R.x + Mathf.Cos(am) * rr, R.z + Mathf.Sin(am) * rr, f, dp, Mathf.Atan2(-tz, tx), h)) a += sg * (dth + .004f); else a += sg * dth * .3f;
                }
            }
            float dep = d > .42f ? 13 : 11;
            void Row(float rx, float rz, float len, bool alongX)
            {
                float p = 0;
                while (p < len - .5f)
                {
                    float wd = Mathf.Min(len - p, 6 + x.R() * 6); if (len - p - wd < 5) wd = len - p;
                    if (alongX) TryB(rx + p + wd / 2, rz + dep / 2, wd, dep, 0, Hgt(x, d)); else TryB(rx + dep / 2, rz + p + wd / 2, wd, dep, Mathf.PI / 2, Hgt(x, d));
                    p += wd;
                }
            }
            // Unity'ye özel: banliyöde ızgara sokaklarına bakan sıralar yerine ikiz evler (ChunkManager.Suburb.cs)
            if (Suburb(i, j))
            {
                var tr = new List<Vector4>();
                SemiAve(x, null, null, (px, pz) => InA(px, pz) && Hypot(px - R.x, pz - R.z) >= RO + SW + .5f, placed, tr);
                Trees(x, tr);
            }
            else { Row(ax, az, A, true); Row(ax, az + A - dep, A, true); Row(ax, az + dep, A - 2 * dep, false); Row(ax + A - dep, az + dep, A - 2 * dep, false); }
            var lamps = new List<Vector3>();
            foreach (int n in new[] { 3, 9 }) { float a = a1 + da * n / 12; lamps.Add(new Vector3(R.x + Mathf.Cos(a) * (RO + 1.2f), .25f, R.z + Mathf.Sin(a) * (RO + 1.2f))); }
            if (i == R.i && j == R.j) Roundabout(x, R);
            return lamps;
        }

        /// <summary>Göbek: halka yol, çizgiler, ada ve anıt.</summary>
        static void Roundabout(Ctx x, Net.RB R)
        {
            float RI = Net.RI, RO = Net.RO; var g = x.S;
            g.Ring(R.x, .012f, R.z, RI, RO, cRbRoad);
            x.mk.Ring(R.x, .02f, R.z, RO - .6f, RO - .48f, cWht); x.mk.Ring(R.x, .02f, R.z, RI + .3f, RI + .42f, cWht, 48);
            float rl = (RI + RO) / 2;
            for (int n = 0; n < 28; n++) { float a = n / 28f * 6.283f; x.mk.OBox(R.x + Mathf.Cos(a) * rl, R.z + Mathf.Sin(a) * rl, 2, .2f, Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)), .005f, .03f, cWht); }
            foreach (var (ux, uz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                for (float t = -RW + .8f; t < RW - .4f; t += 1.3f) { float px = -uz, pz = ux; x.mk.OBox(R.x + ux * (RO + .4f) + px * t, R.z + uz * (RO + .4f) + pz * t, .7f, .35f, Mathf.Atan2(-pz, px), .005f, .03f, cWht); }
            g.Cyl(R.x, 0, R.z, RI, .5f, RI, cStone, 16); g.Cyl(R.x, .495f, R.z, RI - .45f, .05f, RI - .45f, cGrass, 16);
            x.cols.Add(Col.Circle(R.x, R.z, RI, .5f));
            Color stone = cStone, bronze = C(0x5a4a32), gold = C(0xd4af37), marble = C(0xf4f1ea), portland = C(0xe0d8c2), elgry = C(0x8f9196), ivory = C(0xf3ecd9),
                screen = C(0x38d6ff), flagR = C(0xc8102e), flagB = C(0x012169);
            void Bx(Color m, float a, float b, float c, float d2, float e2, float f) => g.Box(R.x + Mathf.Min(a, d2), Mathf.Min(b, e2), R.z + Mathf.Min(c, f), R.x + Mathf.Max(a, d2), Mathf.Max(b, e2), R.z + Mathf.Max(c, f), m);
            switch (R.kind)
            {
                case "elephant":
                    Bx(stone, -3.4f, .5f, -2.3f, 3.6f, 3, 2.3f);
                    foreach (var (lx, lz) in new[] { (-1.5f, -1f), (1.1f, -1f), (-1.5f, 1f), (1.1f, 1f) }) Bx(elgry, lx - .45f, 3, lz - .45f, lx + .45f, 4.8f, lz + .45f);
                    Bx(elgry, -2.4f, 4.6f, -1.5f, 2, 7.2f, 1.5f); Bx(elgry, 1.8f, 5.4f, -1.1f, 3.4f, 7.6f, 1.1f);
                    foreach (int q in new[] { -1, 1 }) Bx(elgry, 2, 5.6f, q * 1.3f - .15f + q * .2f, 2.9f, 7.6f, q * 1.3f + .15f + q * .2f);
                    Bx(elgry, 3.1f, 3.4f, -.3f, 3.7f, 6.4f, .3f);
                    foreach (int q in new[] { -1, 1 }) Bx(ivory, 3.3f, 4.8f, q * .7f - .1f, 4.3f, 5.1f, q * .7f + .1f);
                    Bx(gold, -1.9f, 7.2f, -1.2f, 1.3f, 9, 1.2f);
                    foreach (var (tx, tz) in new[] { (-1.9f, -1.2f), (1.3f, -1.2f), (-1.9f, 1.2f), (1.3f, 1.2f) }) Bx(gold, tx - .45f, 7.2f, tz - .45f, tx + .45f, 10, tz + .45f);
                    for (int n = 0; n < 4; n++) Bx(gold, -1.4f + n * .8f, 9, -1.2f, -1 + n * .8f, 9.5f, 1.2f);
                    break;
                case "wellington":
                    foreach (int q in new[] { -1, 1 }) Bx(portland, q * 2.2f - (q > 0 ? 0 : 2), .5f, -2.6f, q * 2.2f + (q > 0 ? 2 : 0), 8.5f, 2.6f);
                    Bx(portland, -4.4f, 8.5f, -2.8f, 4.4f, 11.4f, 2.8f); Bx(portland, -4.7f, 11.4f, -3, 4.7f, 11.9f, 3);
                    foreach (int q in new[] { -1, 1 }) foreach (float z in new[] { -2.7f, 2.7f }) CylC(g, R.x + q * 3.3f, 4.5f, R.z + z, .35f, 8, .35f, portland);
                    Bx(bronze, -1.2f, 11.9f, -.7f, 1.2f, 13.2f, .7f);
                    for (int n = 0; n < 4; n++) Bx(bronze, -1.8f + n * 1.2f - .25f, 11.9f, 1, -1.8f + n * 1.2f + .25f, 13.6f, 2.6f);
                    Bx(bronze, -.3f, 13.2f, -.3f, .3f, 15, .3f);
                    break;
                case "marble":
                    foreach (int q in new[] { -1, 1 })
                    {
                        Bx(marble, q > 0 ? 3.4f : -5, .5f, -2, q > 0 ? 5 : -3.4f, 10, 2); Bx(marble, q > 0 ? 1.3f : -1.9f, .5f, -2, q > 0 ? 1.9f : -1.3f, 10, 2);
                        Bx(marble, q > 0 ? 1.9f : -3.4f, 5.5f, -2, q > 0 ? 3.4f : -1.9f, 10, 2);
                    }
                    Bx(marble, -1.3f, 7.4f, -2, 1.3f, 10, 2); Bx(marble, -5.4f, 10, -2.3f, 5.4f, 10.6f, 2.3f); Bx(marble, -4.6f, 10.6f, -1.8f, 4.6f, 11.8f, 1.8f);
                    foreach (int q in new[] { -1, 1 }) foreach (float px in new[] { -4.2f, -2.6f, 2.6f, 4.2f }) CylC(g, R.x + px, 5.2f, R.z + q * 2.15f, .3f, 9.4f, .3f, marble);
                    break;
                case "parlsq":
                    Bx(stone, -1, .5f, -1, 1, 4, 1); Bx(bronze, -.55f, 4, -.4f, .55f, 5.8f, .4f); Bx(bronze, -.32f, 5.8f, -.3f, .32f, 6.4f, .3f);
                    for (int n = 0; n < 4; n++) { float a = n / 4f * 6.283f + .4f, px = Mathf.Cos(a) * 5.6f, pz = Mathf.Sin(a) * 5.6f; Bx(stone, px - .6f, .5f, pz - .6f, px + .6f, 2.8f, pz + .6f); Bx(bronze, px - .35f, 2.8f, pz - .3f, px + .35f, 4.3f, pz + .3f); }
                    foreach (int q in new[] { -1, 1 }) { CylC(g, R.x + q * 6.6f, 4.5f, R.z - 1.5f, .08f, 8, .08f, cPole, 6); Bx(flagB, q * 6.6f + .1f, 6.8f, -1.5f, q * 6.6f + 2.6f, 8.4f, -1.44f); Bx(flagR, q * 6.6f + .1f, 7.4f, -1.53f, q * 6.6f + 2.6f, 7.8f, -1.41f); }
                    break;
                case "oldst":
                    Bx(cDark, -1.3f, .5f, -1.3f, 1.3f, 16, 1.3f);
                    foreach (var (dx, dz) in new[] { (1.32f, 0f), (-1.32f, 0f), (0f, 1.32f), (0f, -1.32f) }) BoxC(x.bulb, R.x + dx, 9, R.z + dz, dx != 0 ? .04f : 2.2f, 12, dz != 0 ? .04f : 2.2f, screen);
                    for (int n = 0; n < 8; n++) { float a = n / 8f * 6.283f; CylC(g, R.x + Mathf.Cos(a) * 6, 2.5f, R.z + Mathf.Sin(a) * 6, .12f, 4, .12f, cMark, 6); BoxC(x.bulb, R.x + Mathf.Cos(a) * 6, 4.6f, R.z + Mathf.Sin(a) * 6, .4f, .4f, .4f, screen); }
                    break;
            }
        }

        // ---------- sokak şeritleri: kaldırılan sokaklar, meydanlar, mews, ray koridorları, kavşak düğümleri ----------
        static void Streets(Ctx x)
        {
            int i = x.i, j = x.j;
            if (Net.SiteH(i, j)) x.S.Box(i * B + RW, 0, j * B - RW, (i + 1) * B - RW, .25f, j * B + RW, cWalk);   // stad alanının içi: düz zemin
            else if (Net.HRem0(i, j))
            {
                if (Net.RailAH(i, j)) RailGround(x, i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW, true);
                else if (Net.RailH(i, j)) { BoxC(x.S, (i + .5f) * B, .125f, j * B, B - 2 * RW, .25f, 2 * RW, cWalk); EndBollards(x, i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW, true, NodeOpen(i, j), NodeOpen(i + 1, j)); }
                else if (Net.PEDH.Contains((i, j))) PedPlaza(x, i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW, true, !Net.PEDN.Contains((i, j)), !Net.PEDN.Contains((i + 1, j)), false);
                else if (Net.MewsH(i, j)) Mews(x, i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW, true, (i, j), (i, j - 1));
                else Plaza(x, i * B + RW, j * B - RW, (i + 1) * B - RW, j * B + RW, true, HP(i, j) && HP(i, j - 1), PKP(i, j) && PKP(i, j - 1));
            }
            if (Net.SiteV(i, j)) x.S.Box(i * B - RW, 0, j * B + RW, i * B + RW, .25f, (j + 1) * B - RW, cWalk);
            else if (ChurchV(i, j)) x.S.Box(i * B - RW, 0, j * B + RW, i * B + RW, .25f, (j + 1) * B - RW, cWalk);   // iki bloğa yayılan kilise: mews yerine düz zemin
            else if (Net.VRem0(i, j))
            {
                if (Net.RailAV(i, j)) RailGround(x, i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW, false);
                else if (Net.RailV(i, j)) { BoxC(x.S, i * B, .125f, (j + .5f) * B, 2 * RW, .25f, B - 2 * RW, cWalk); EndBollards(x, i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW, false, NodeOpen(i, j), NodeOpen(i, j + 1)); }
                else if (Net.PEDV.Contains((i, j))) PedPlaza(x, i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW, false, !Net.PEDN.Contains((i, j)), !Net.PEDN.Contains((i, j + 1)), Net.CAMB.Contains((i, j)));
                else if (Net.MewsV(i, j)) Mews(x, i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW, false, (i, j), (i - 1, j));
                else Plaza(x, i * B - RW, j * B + RW, i * B + RW, (j + 1) * B - RW, false, HP(i, j) && HP(i - 1, j), PKP(i, j) && PKP(i - 1, j));
            }
            float nx0 = i * B - RW, nz0 = j * B - RW, nx1 = i * B + RW, nz1 = j * B + RW;
            bool dead = Net.DeadNode(i, j);
            if (!Net.PEDN.Contains((i, j)) && Net.ParkNode(i, j)) x.S.Box(nx0, 0, nz0, nx1, .25f, nz1, cGrass);
            if (!dead && (Net.RailNode(i, j) || Net.RBNODE.Contains((i, j)))) x.S.Box(nx0, 0, nz0, nx1, .25f, nz1, cWalk);
            if (dead)
            {
                x.S.Box(nx0, 0, nz0, nx1, .25f, nz1, cWalk);
                if (Net.MewsH(i - 1, j) && Net.MewsH(i, j) && Net.MewsV(i, j - 1) && Net.MewsV(i, j) && Suburb(i, j))
                {   // Unity'ye özel: banliyöde mews kavşağı da iki katlı kırma çatılı ev (ChunkManager.Suburb.cs)
                    var col = C(Pal(District(i, j))[(int)(x.R() * 6)]);
                    x.W.Box(nx0 + .4f, .25f, nz0 + .4f, nx1 - .4f, H2, nz1 - .4f, col, x.S, col);
                    x.S.Hip(nx0 + .1f, nz0 + .1f, nx1 - .1f, nz1 - .1f, H2, H2 + (2 * RW - .2f) * .42f, C(x.r.Pick(SEMI_ROOF)));
                    x.cols.Add(Col.AABB(nx0 + .4f, nz0 + .4f, nx1 - .4f, nz1 - .4f, H2));
                }
                else if (Net.MewsH(i - 1, j) && Net.MewsH(i, j) && Net.MewsV(i, j - 1) && Net.MewsV(i, j))
                {
                    float dd = District(i, j), h = JsRound((dd > .62f ? 18 : dd > .42f ? 11 : 8) / 3.2f) * 3.2f + .25f + 3.2f * Mathf.Floor(x.R() * 3);
                    var col = C(Pal(dd)[(int)(x.R() * 6)]);
                    x.W.Box(nx0 + .4f, .25f, nz0 + .4f, nx1 - .4f, h, nz1 - .4f, col, x.S, Mul(col, .5f));
                    FlatRoof(x, i * B, j * B, nx1 - nx0 - .8f, nz1 - nz0 - .8f, 0, h, col, Mul(col, .5f));
                    x.cols.Add(Col.AABB(nx0 + .4f, nz0 + .4f, nx1 - .4f, nz1 - .4f, h));
                }
            }
            if (Net.PEDN.Contains((i, j)))
            {
                x.S.Box(nx0, 0, nz0, nx1, .25f, nz1, cPave);
                CylC(x.S, i * B, .55f, j * B, 3.2f, .6f, 3.2f, cStone); CylC(x.S, i * B, .8f, j * B, 2.8f, .1f, 2.8f, cWater);
                x.cols.Add(Col.Circle(i * B, j * B, 3.2f, .85f));
            }
        }

        static void RailGround(Ctx x, float x0, float z0, float x1, float z1, bool hz)
        {
            int n = Mathf.Max(1, JsRound((hz ? x1 - x0 : z1 - z0) / 2)); float st = (hz ? x1 - x0 : z1 - z0) / n; int a = -1;
            void Fl(int b)
            {
                if (a < 0) return;
                float p0 = (hz ? x0 : z0) + a * st, p1 = (hz ? x0 : z0) + b * st;
                if (hz) x.S.Box(p0, 0, z0, p1, .25f, z1, cBallast); else x.S.Box(x0, 0, p0, x1, .25f, p1, cBallast);
                a = -1;
            }
            for (int k = 0; k < n; k++)
            {
                float c = (hz ? x0 : z0) + (k + .5f) * st;
                if (Net.OnAveRoad(hz ? c : (x0 + x1) / 2, hz ? (z0 + z1) / 2 : c)) Fl(k); else if (a < 0) a = k;
            }
            Fl(n);
            // TODO(aşama 6): raylar, traversler, çitler, hemzemin geçitler
        }

        static void Plaza(Ctx x, float px0, float pz0, float px1, float pz1, bool hz, bool green, bool bare)
        {
            x.S.Box(px0, 0, pz0, px1, .25f, pz1, green ? cGrass : cWalk);
            float L = hz ? px1 - px0 : pz1 - pz0, cx = (px0 + px1) / 2, cz = (pz0 + pz1) / 2;
            if (!green) BoxC(x.S, cx, .27f, cz, hz ? L - 2 : 6, .05f, hz ? 6 : L - 2, cGrass);
            var tr = new List<Vector4>();
            for (float f = 4 + x.R() * 3; f < L - 3; f += 6 + x.R() * 4)
            {
                float o = (x.R() - .5f) * 3;
                tr.Add(new Vector4(hz ? px0 + f : cx + o, .25f, hz ? cz + o : pz0 + f, .8f + x.R() * .5f));
            }
            if (!bare) Trees(x, tr);
        }

        /// <summary>Düğümde araçlara açık en az bir kol var mı (kapalı parçanın o ucu yola bakıyor mu).</summary>
        static bool NodeOpen(int I, int J) => Net.RbAt(I, J) == null && (!Net.HClosed(I, J) || !Net.HClosed(I - 1, J) || !Net.VClosed(I, J) || !Net.VClosed(I, J - 1));

        /// <summary>Unity'ye özel: ray kümesi yüzünden kapanan, taş döşenmiş sokak parçasının yola açılan ağzına bollard sırası
        /// (PedPlaza'daki gibi). Önceden yol kavşaktan sonra işaretsiz biçimde yaya alanına akıyordu (ör. Norwood Junction viyadüğünün
        /// altı); yaya geçitleri kavşağın sonunda kalıyor gibi görünüyordu.</summary>
        static void EndBollards(Ctx x, float px0, float pz0, float px1, float pz1, bool hz, bool endA, bool endB)
        {
            float L = hz ? px1 - px0 : pz1 - pz0, cx = (px0 + px1) / 2, cz = (pz0 + pz1) / 2;
            void Bol(float f)
            {
                for (float o = -RW + .7f; o <= RW - .6f; o += 1.55f)
                {
                    float qx = hz ? px0 + f : cx + o, qz = hz ? cz + o : pz0 + f;
                    if (Net.RailD(qx, qz) < 2.5f) continue;   // rayın üstüne konmaz
                    CylC(x.S, qx, .75f, qz, .14f, 1, .14f, cPole, 8);
                    x.cols.Add(Col.AABB(qx - .15f, qz - .15f, qx + .15f, qz + .15f, 1.25f));
                }
            }
            if (endA) Bol(.4f); if (endB) Bol(L - .4f);
        }

        static void PedPlaza(Ctx x, float px0, float pz0, float px1, float pz1, bool hz, bool endA, bool endB, bool bare)
        {
            x.S.Box(px0, 0, pz0, px1, .25f, pz1, cPave);
            float L = hz ? px1 - px0 : pz1 - pz0, cx = (px0 + px1) / 2, cz = (pz0 + pz1) / 2;
            Vector2 At(float f, float o) => hz ? new Vector2(px0 + f, cz + o) : new Vector2(cx + o, pz0 + f);
            if (!bare)
            {
                // TODO(aşama 6): istasyon merdivenlerinin olduğu yerleri boş bırak (JS: stair)
                var tr = new List<Vector4>(); var lp = new List<Vector3>();
                for (float f = 5; f < L - 4; f += 9)
                {
                    var p = At(f, 0); BoxC(x.S, p.x, .55f, p.y, 2.2f, .6f, 2.2f, cStone);
                    x.cols.Add(Col.AABB(p.x - 1.1f, p.y - 1.1f, p.x + 1.1f, p.y + 1.1f, .85f)); tr.Add(new Vector4(p.x, .85f, p.y, .75f));
                }
                bool market = MarketAt(cx, cz); int mk = 0;
                for (float f = 9.5f; f < L - 4; f += 9) foreach (float o in new[] { -4.2f, 4.2f })
                    {
                        var p = At(f, o); float so = Mathf.Sign(o); var F = new Fr(p.x, p.y, hz ? 1 : 0, hz ? 0 : 1, hz ? 0 : so, hz ? so : 0);   // v dışa, −v ortadaki yürüyüşe
                        if (market) { if (Geo.Cuts == null || !Geo.CutPt(p.x, p.y, 2.2f)) Stall(x, F.At(0, .5f), mk++ + JsRound(Geo.TH(cx, cz, 789) * 6)); continue; }
                        foreach (int s in new[] { -1, 1 }) AddSpot(x, F, s * .45f, 0, -.19f, F.N(false, -1), "any", s > 0 ? Act.Sit : Act.Sit, 8, 21, .35f); if (f < 10 && o > 0) AddSpot(x, F, 3.4f, -1.5f, .25f, F.N(false, -1), "any", Act.Pigeons, 6.5f, 20, .8f);
                        BoxC(x.S, p.x, .55f, p.y, hz ? 1.8f : .55f, .12f, hz ? .55f : 1.8f, cTrunk); BoxC(x.S, p.x, .4f, p.y, hz ? 1.6f : .4f, .3f, hz ? .4f : 1.6f, cPole);
                        var q = At(f, o + (o > 0 ? .3f : -.3f)); BoxC(x.S, q.x, .85f, q.y, hz ? 1.8f : .08f, .5f, hz ? .08f : 1.8f, cTrunk);
                    }
                for (float f = 3; f < L; f += 18) { var p = At(f, ((int)(f / 18)) % 2 != 0 ? -5.6f : 5.6f); lp.Add(new Vector3(p.x, .25f, p.y)); }
                Lamps(x, lp); Trees(x, tr);
            }
            void Bol(float f)
            {
                for (float o = -RW + .7f; o <= RW - .6f; o += 1.55f)
                {
                    var p = At(f, o); CylC(x.S, p.x, .75f, p.y, .14f, 1, .14f, cPole, 8);
                    x.cols.Add(Col.AABB(p.x - .15f, p.y - .15f, p.x + .15f, p.y + .15f, 1.25f));
                }
            }
            if (endA) Bol(.4f); if (endB) Bol(L - .4f);
        }

        /// <summary>Silinen sokağın yerine iki bloğu birleştiren bina sırası. JS: mews.</summary>
        static void Mews(Ctx x, float px0, float pz0, float px1, float pz1, bool hz, (int, int) bA, (int, int) bB)
        {
            float dd = Mathf.Max(District(bA.Item1, bA.Item2), District(bB.Item1, bB.Item2)); var pal = Pal(dd);
            bool sub = Suburb(bA.Item1, bA.Item2) && Suburb(bB.Item1, bB.Item2);
            var sg = new HashSet<Net.Seg>();
            var m1 = Net.AveIn(bA.Item1, bA.Item2); if (m1 != null) sg.UnionWith(m1.Keys);
            var m2 = Net.AveIn(bB.Item1, bB.Item2); if (m2 != null) sg.UnionWith(m2.Keys);
            // yalnız şeride değebilecek parçalar (merkeze uzaklık - yarım köşegen)
            float hd = Hypot(px1 - px0, pz1 - pz0) / 2; sg.RemoveWhere(g => Net.SegDist((px0 + px1) / 2, (pz0 + pz1) / 2, g) > hd + RW + SW + 1);
            if (sg.Count > 0)
                x.S.SlabPred(px0, pz0, px1, pz1, 0, .25f, cWalk, (px, pz) => MinSegD(sg, px, pz) >= RW);
            else x.S.Box(px0, 0, pz0, px1, .25f, pz1, cWalk);
            float L = (hz ? px1 - px0 : pz1 - pz0) - 2 * SW, s0 = (hz ? px0 : pz0) + SW, c0 = (hz ? pz0 : px0) + .4f, c1 = (hz ? pz1 : px1) - .4f, p = 0;
            while (p < L - .5f)
            {
                float wd = Mathf.Min(L - p, 6 + x.R() * 7); if (L - p - wd < 5) wd = L - p;
                float a = s0 + p, b = a + wd; float bx0 = hz ? a : c0, bz0 = hz ? c0 : a, bx1 = hz ? b : c1, bz1 = hz ? c1 : b; p += wd;
                var pts = new[] { new Vector2(bx0, bz0), new Vector2(bx1, bz0), new Vector2(bx0, bz1), new Vector2(bx1, bz1), new Vector2((bx0 + bx1) / 2, (bz0 + bz1) / 2) };
                if (sg.Any(g => pts.Any(q => Net.SegDist(q.x, q.y, g) < RW + SW + .5f))) continue;
                float h = JsRound((dd > .62f ? 18 + x.R() * x.R() * 40 : dd > .42f ? 11 + x.R() * 8 : 8 + x.R() * 5) / 3.2f) * 3.2f + .25f;
                x.r.Pick(pal);
                if (sub)
                {   // Unity'ye özel: banliyöde iki katlı, kırma çatılı evler (ChunkManager.Suburb.cs)
                    x.r.Pick(SEMI_ROOF); var os = Col.AABB(bx0, bz0, bx1, bz1, H2); x.cols.Add(os); AddB(x, (bx0 + bx1) / 2, (bz0 + bz1) / 2, hz ? bx1 - bx0 : bz1 - bz0, hz ? bz1 - bz0 : bx1 - bx0, hz ? 0 : Mathf.PI / 2, 6.65f, os, false, VICT);
                    continue;
                }
                if (h < 15 && x.R() < .6f) x.r.Pick(ROOFS);   // Rng sırası JS ile aynı
                var o = Col.AABB(bx0, bz0, bx1, bz1, h); x.cols.Add(o);
                AddB(x, (bx0 + bx1) / 2, (bz0 + bz1) / 2, hz ? bx1 - bx0 : bz1 - bz0, hz ? bz1 - bz0 : bx1 - bx0, hz ? 0 : Mathf.PI / 2, h, o);
            }
        }

        // ---------- blok içerikleri ----------
        /// <summary>Oyuncunun evi (Unterschlupf) dışı. JS: info.home dalı.</summary>
        static void Home(Ctx x)
        {
            float ax = x.ax, az = x.az, A = x.A;
            x.S.Box(ax, .245f, az, ax + A, .295f, az + A, cGrass);
            var wc = C("#b9784f");
            {   // dört duvar, gerçek pencere boşluklarıyla (ChunkManager.Arch2.cs)
                var hb = Mt(C("#a5684a"), FacGeo.BRICK); var hf = C(0xe8e5dc); Op Wn(float u, float y) => OpW(u - .65f, u + .65f, y, y + 1.55f, 2);
                HWall(x, new Fr(17, 26, 0, 1, 1, 0), 12, .25f, 3.7f, hb, hf, .16f, Wn(2.2f, 1.15f), Wn(9.8f, 1.15f)); HWall(x, new Fr(17, 26, 0, 1, 1, 0), 12, 3.7f, 7.3f, hb, hf, .16f, Wn(2.2f, 4.5f), Wn(6, 4.5f), Wn(9.8f, 4.5f));
                HWall(x, new Fr(31, 26, 0, 1, -1, 0), 12, .25f, 3.7f, hb, hf, .16f, Wn(2.5f, 1.15f), OpW(5, 7, .3f, 2.6f, 6), Wn(9.5f, 1.15f)); HWall(x, new Fr(31, 26, 0, 1, -1, 0), 12, 3.7f, 7.3f, hb, hf, .16f, Wn(2.5f, 4.5f), Wn(9.5f, 4.5f));
                foreach (var (oz, vz) in new[] { (26f, 1f), (38f, -1f) }) { HWall(x, new Fr(17, oz, 1, 0, 0, vz), 14, .25f, 3.7f, hb, hf, .16f, Wn(3.5f, 1.15f), Wn(10.5f, 1.15f)); HWall(x, new Fr(17, oz, 1, 0, 0, vz), 14, 3.7f, 7.3f, hb, hf, .16f, Wn(3.5f, 4.5f), Wn(10.5f, 4.5f)); }
            }
            x.S.Gable(24, 32, 14, 12, 0, 7.3f, 10.2f, C("#5b5f66"), wc, true);
            x.S.Box(27, 8, 28, 28.2f, 11.6f, 29.2f, C("#7a3f30"));
            x.cols.Add(Col.AABB(17, 26, 31, 38, 7.3f));
            {   // kapı: beyaz kasa, vasistas, altı aynalı koyu yeşil kanat, pirinç kol, posta ağzı, numara
                var D = new Fr(17, 26, 0, 1, 1, 0); var g = x.pr; Color fr = Hx(0xe4e0d4, .35f), dr = Hx(0x1d3b33, .75f), dk = Hx(0x17302a, .7f), br = Hx(0xb08d45, .8f); const float u = 6;
                D.Bar(g, u - .66f, u + .66f, -.05f, 0, .3f, 2.95f, fr); D.Bar(g, u - .5f, u + .5f, -.09f, -.04f, .34f, 2.36f, dr); D.Bar(g, u - .5f, u + .5f, -.07f, -.04f, 2.46f, 2.84f, Hx(0x20262b, .9f)); D.Bar(g, u - .78f, u - .62f, -.13f, 0, .3f, 3f, fr); D.Bar(g, u + .62f, u + .78f, -.13f, 0, .3f, 3f, fr); D.Bar(g, u - .86f, u + .86f, -.24f, 0, 3f, 3.14f, fr);
                foreach (float s in new[] { -.24f, .24f }) foreach (var (a, b) in new[] { (.46f, .98f), (1.2f, 1.72f), (1.82f, 2.24f) }) { D.Bar(g, u + s - .17f, u + s + .17f, -.105f, -.085f, a, b, dk); D.Bar(g, u + s - .13f, u + s + .13f, -.118f, -.1f, a + .04f, b - .04f, dr); }
                D.Bar(g, u - .14f, u + .14f, -.105f, -.085f, 1.06f, 1.13f, br); D.Bar(g, u + .4f, u + .45f, -.15f, -.085f, 1.18f, 1.24f, br); D.Bar(g, u - .95f - .3f, u - .95f + .02f, -.03f, 0, 1.75f, 1.95f, br);
            }
            BoxC(x.S, 16.4f, .35f, 32, 1.2f, .2f, 2.2f, cStone); BoxC(x.S, 13, .29f, 32, 6.6f, .04f, 1.6f, cStone);
            Sign.Make(x.go, "UNTERSCHLUPF", C("#20302b"), C("#d8cba6"), 16.96f, 3.36f, 32, -Mathf.PI / 2, 1.5f, .27f, 0);   // JS: kapının üstü, batıya bakar; burada küçük ev levhası
            void Hd(float a, float b, float c, float e) { x.T.HedgeAABB(a, b, c, e, .25f, 1, cHedge); x.cols.Add(Col.AABB(a, b, c, e, 1.25f)); }
            Hd(ax, az, ax + .8f, 30.6f); Hd(ax, 33.4f, ax + .8f, az + A); Hd(ax, az, ax + A, az + .8f); Hd(ax, az + A - .8f, ax + A, az + A); Hd(ax + A - .8f, az, ax + A, az + A);
            {   // direkli posta kutusu: eğimli kapak, mektup ağzı, bayrak yerine pirinç kilit
                var g = x.pr; Color b = Hx(0x23302c, .55f), l = Hx(0x1a2421, .55f); BoxC(g, 11.6f, .62f, 34.2f, .07f, .78f, .07f, l); BoxC(g, 11.6f, 1.17f, 34.2f, .2f, .36f, .32f, b); BoxC(g, 11.6f, 1.37f, 34.2f, .25f, .04f, .37f, l); BoxC(g, 11.49f, 1.28f, 34.2f, .02f, .025f, .22f, Hx(0x0c0f0e, .2f)); BoxC(g, 11.49f, 1.1f, 34.2f, .02f, .04f, .04f, Hx(0xb08d45, .8f)); }
            Trees(x, new List<Vector4> { new Vector4(13, .25f, 16, .9f), new Vector4(13.5f, .25f, 48, .8f), new Vector4(40, .25f, 15, 1), new Vector4(45, .25f, 47, .9f), new Vector4(37, .25f, 44, .7f) });
        }

        /// <summary>Paletten rastgele (JS: pick, Math.random).</summary>
        internal static int Pick(int[] a) => a[Random.Range(0, a.Length)];
        internal static readonly int[] SKIN = { 0xf1c9a5, 0xd8a47f, 0xa86f4c, 0x6e4630 }, HAIR = { 0x2b1d14, 0x5a3a22, 0xd8b56a, 0x1a1a1a, 0x8a8a8a },
            SHIRT = { 0xd64541, 0x3b7dd8, 0x2fa36b, 0xf0f0f0, 0xe8a33d, 0x7b4fb8, 0x333a44, 0xe86a9a }, PANTS = { 0x2d3a55, 0x3a3a3a, 0x6b5a45, 0x1f2a3a };

        /// <summary>Kafe / restoran: tenteli cephe, masalar, şemsiyeler, oturan müşteriler. JS: eatery.</summary>
        static void Eatery(Ctx x, string t)
        {
            var S = Net.SHOPS[t]; bool cafe = t == "kafe"; float ax = x.ax, az = x.az, A = x.A; var c = Trade(S.col);
            float bx0 = ax + 3, bx1 = ax + A - 3, bz0 = az + A * .45f, bz1 = az + A - 1.5f, h = cafe ? 8.2f : 10.4f;
            ShopHall(x, bx0, bz0, bx1, bz1, h, C(S.wall), c, false); x.cols.Add(Col.AABB(bx0, bz0, bx1, bz1, h));
            var F = x.S;
            F.Box(bx0 + 1.5f, .9f, bz0 - .12f, bx1 - 1.5f, 3.3f, bz0, C(0x1c2531)); F.Box((bx0 + bx1) / 2 - 1, .25f, bz0 - .14f, (bx0 + bx1) / 2 + 1, 3.1f, bz0 - .02f, C(0x4a3424));
            var st = cafe ? new[] { c, C("#e6dcc8") } : new[] { c, C("#2c2f35") };
            int kk = 0; for (float px = bx0 + 1; px < bx1 - 1; px += 1.4f, kk++) F.Box(px, 3.65f, bz0 - 2.4f, Mathf.Min(px + 1.4f, bx1 - 1), 3.95f, bz0, st[kk % 2]);
            // tabela: JS G.sign ×0,8 (12,8×2,4, y 5,6), eatSign(isim, renk) — isim blok hash'inden (Economy.EatInfo)
            F.Box((bx0 + bx1) / 2 - 6.4f, 4.4f, bz0 - .12f, (bx0 + bx1) / 2 + 6.4f, 6.8f, bz0, c);
            Sign.Make(x.go, Economy.EatInfo(x.i, x.j, t).n, c, white, (bx0 + bx1) / 2, 5.6f, bz0 - .14f, Mathf.PI, 12.8f, 2.4f, 0);
            // tentenin ucunda gece yanan ışık zinciri (JS: G.fairy r .13, M.lamp; Rng tüketmez)
            for (float px = bx0 + 1.2f; px < bx1 - 1; px += 1.1f) x.bulb.Ball(px, 3.5f, bz0 - 2.45f, .13f, cLamp);
            var sp = Net.ShopSpot(x.i, x.j);
            Color wood = C(cafe ? 0x8a5a35 : 0x3b2a20), seat = C(0x2c2f35);
            var tbl = new List<Vector2>();
            foreach (float tx in new[] { ax + 6, ax + 13, ax + A - 13, ax + A - 6 }) foreach (float tz in new[] { az + 6, az + 13 }) if (Mathf.Abs(tx - sp.x) > 6 && tz < bz0 - 4) tbl.Add(new Vector2(tx, tz));
            foreach (var tt in tbl)
            {
                float tx = tt.x, tz = tt.y;
                F.Box(tx - .75f, 1.0f, tz - .75f, tx + .75f, 1.1f, tz + .75f, wood); F.Box(tx - .08f, .25f, tz - .08f, tx + .08f, 1, tz + .08f, seat);
                x.cols.Add(Col.AABB(tx - .8f, tz - .8f, tx + .8f, tz + .8f, 1.1f));
                foreach (int sd in new[] { -1, 1 })
                {
                    float cx = tx + sd * 1.25f;
                    F.Box(cx - .3f, .6f, tz - .3f, cx + .3f, .7f, tz + .3f, seat); F.Box(sd > 0 ? cx + .22f : cx - .3f, .7f, tz - .3f, sd > 0 ? cx + .3f : cx - .22f, 1.45f, tz + .3f, seat);
                    if (x.R() < .55f)
                    {
                        x.r.Pick(SHIRT); x.r.Pick(SKIN); x.r.Pick(PANTS);
                        x.r.Pick(HAIR); x.spots.Add(new Spot { x = cx, y = -.1f, z = tz, face = Mathf.Atan2(-sd, 0), role = "any", act = Act.Sit, h0 = cafe ? 7 : 11.5f, h1 = cafe ? 19 : 23, p = .85f });   // JS'deki kutu müşteri yerine gerçek kişi (Rng sırası aynı)
                        if (x.R() < .6f) F.Box(tx - sd * .35f - .09f, 1.1f, tz - .09f, tx - sd * .35f + .09f, 1.3f, tz + .09f, C(cafe ? 0xf4f1ea : 0xd8d2c4));
                    }
                }
                if (cafe || x.R() < .5f)
                {
                    F.Box(tx - .05f, 1.1f, tz - .05f, tx + .05f, 2.6f, tz + .05f, seat);
                    F.Cyl(tx, 2.35f, tz, 1.9f, .8f, 1.9f, x.R() < .5f ? c : C("#f4ead8"), 8, 0);
                }
            }
        }

        /// <summary>Simge yapı bloğunun iç zemini taş mı (değilse çimen).</summary>
        static bool StoneLm(string lm) => System.Text.RegularExpressions.Regex.IsMatch(lm, "^(trafalgar|strata|abbey|globe|cw|leicester|covent|monument|rcj|somerset|tate|stpancras|walkie|cheese|harrods|emirates|olympic|orbit|craven|stamford|spurs|brixton|selhurst|nocroydon|brentford|camden|loftus|den|cutty|ebrixton|picture|bmuseum|lloyds|wembley|abbeyrd|portobello|trellick|neasden|blib|granary|boxpark|bricklane|aquatics|lbstation|xolympia|xhoover|xabbeymills|xkx0|xkx1|xsainsburys|xbarbican|xpeckham|xwalthamstow|xbbc|xtwickenham|xwcath)$") || lm.StartsWith("xuol");

        /// <summary>Nokta taş döşeli zeminde mi (kaldırım, meydan, yaya caddesi); park çimeni ve asfalt değil. Yer üstü, adım sesi için.</summary>
        public static bool OnPavement(float x, float z)
        {
            if (Net.BrY(x, z) > .25f || Net.GY0(x, z) <= 0 || Field(x, z)) return false;
            int i = Mathf.FloorToInt(x / B), j = Mathf.FloorToInt(z / B);
            var st = SiteAt(i, j); if (st != null && SiteIn(st, x, z, RW)) return Mathf.Abs(x - st.Cx) > PLX || Mathf.Abs(z - st.Cz) > PLZ;   // stad: saha çim, gerisi taş/beton
            if (!InBlock(x, z))
            {   // kapalı sokak parçası / düğüm (Streets ile aynı ayrım)
                int I = JsRound(x / B), J = JsRound(z / B); float vx = Mathf.Abs(x - I * B), vz = Mathf.Abs(z - J * B);
                if (Net.OnPedAve(x, z)) return true;
                if (vx < RW && vz < RW) return Net.PEDN.Contains((I, J)) || !Net.ParkNode(I, J);
                if (vz < RW)
                {
                    if (!Net.HRem(i, J)) return true;
                    if (Net.RailAH(i, J)) return false;
                    if (Net.RailH(i, J) || Net.PEDH.Contains((i, J)) || Net.MewsH(i, J)) return true;
                    return !(HP(i, J) && HP(i, J - 1)) && vz > 3;   // Plaza: ortada 6 m çim şerit
                }
                if (!Net.VRem(I, j)) return true;
                if (Net.RailAV(I, j)) return false;
                if (Net.RailV(I, j) || Net.PEDV.Contains((I, j)) || Net.MewsV(I, j)) return true;
                return !(HP(I, j) && HP(I - 1, j)) && vx > 3;
            }
            var f = GetBlockInfo(i, j);
            if (f.lm != null && System.Text.RegularExpressions.Regex.IsMatch(f.lm, "^[crgv]park$")) return false;   // baştan başa çimen
            float a = x - i * B, b = z - j * B;
            if (Mathf.Min(Mathf.Min(a, B - a), Mathf.Min(b, B - b)) < RW + SW) return true;   // blok kenarındaki kaldırım
            if (f.ave != null) foreach (var g in f.ave.Keys) if (Net.SegDist(x, z, g) < RW + SW) return true;
            return f.lm != null ? StoneLm(f.lm) : !f.park && !InCommon(i, j);
        }

        static void Park(Ctx x, bool hp)
        {
            float ax = x.ax, az = x.az, A = x.A, cx = ax + A / 2, cz = az + A / 2;
            x.S.Box(ax, .245f, az, ax + A, .295f, az + A, cGrass);
            bool lake = (x.i == -10 || x.i == -9) && x.j == -2;
            if (lake) { x.S.Cyl(cx, .25f, cz, A * .42f, .1f, A * .3f, cWater, 24); x.cols.Add(Col.AABB(cx - A * .38f, cz - A * .26f, cx + A * .38f, cz + A * .26f, .5f)); }
            else if (!hp)
            {
                CylC(x.S, cx, .6f, cz, 5, .7f, 5, cStone); CylC(x.S, cx, .75f, cz, 4.4f, .6f, 4.4f, cWater); CylC(x.S, cx, 1.8f, cz, .5f, 2.6f, .5f, cStone);
                x.cols.Add(Col.AABB(cx - 5, cz - 5, cx + 5, cz + 5, 1.2f));
            }
            var tr = new List<Vector4>(); float keep = lake ? A * .45f : 8;
            for (int k = 0; k < (hp ? 22 : 16); k++)
            {
                float px = ax + 2 + x.R() * (A - 4), pz = az + 2 + x.R() * (A - 4);
                if (Hypot(px - cx, pz - cz) < keep) continue;
                tr.Add(new Vector4(px, .25f, pz, .8f + x.R() * .6f));
            }
            x.green = true; ParkDetail(x, hp, lake, tr);   // Unity'ye özel: yollar, çit, tarh, bank, oyun alanı (ChunkManager.Life.cs)
            Trees(x, tr);
        }

        /// <summary>Sıra evler (JS: terrace).</summary>
        static void Terrace(Ctx x, float ax, float az, float A, float d, string[] pal, bool low = false, int st = -1)
        {
            float dep = d > .42f ? 13 : 11, hb = low ? 6.2f : d > .42f ? 14 : 9.5f, hv = low ? 2.4f : d > .42f ? 9 : 4.5f;
            void House(float bx, float bz, float bw, float bd, bool alongX)
            {
                float h = JsRound((hb + x.R() * hv) / 3.2f) * 3.2f + .25f;
                x.r.Pick(pal);
                if (x.R() < .45f) x.r.Pick(ROOFS);   // Rng sırası JS ile aynı
                var o = Col.AABB(bx, bz, bx + bw, bz + bd, h); x.cols.Add(o);
                AddB(x, bx + bw / 2, bz + bd / 2, alongX ? bw : bd, alongX ? bd : bw, alongX ? 0 : Mathf.PI / 2, h, o, false, st);
            }
            void Row(float x0, float z0, float len, bool alongX, float bd)
            {
                float p = 0;
                while (p < len - .5f)
                {
                    float wd = Mathf.Min(len - p, 6 + x.R() * 6);
                    if (len - p - wd < 5) wd = len - p;
                    if (alongX) House(x0 + p, z0, wd, bd, true); else House(x0, z0 + p, bd, wd, false);
                    // Unity'ye özel: çarşı kenarında zemin kat dükkânı (ChunkManager.StreetProps.cs); Rng tüketmez
                    int side = alongX ? (z0 < az + 1 ? 0 : 1) : (x0 < ax + 1 ? 2 : 3);
                    if (!CourtLot(x, side, side < 2 ? p : p + dep, wd) && RoadSides(x.i, x.j)[side] && ShopSide(x, side, d))
                        ShopRow(x, side == 0 ? new Fr(x0 + p, z0, 1, 0, 0, 1) : side == 1 ? new Fr(x0 + p, z0 + bd, 1, 0, 0, -1) : side == 2 ? new Fr(x0, z0 + p, 0, 1, 1, 0) : new Fr(x0 + bd, z0 + p, 0, 1, -1, 0), wd);
                    p += wd;
                }
            }
            Row(ax, az, A, true, dep); Row(ax, az + A - dep, A, true, dep);
            Row(ax, az + dep, A - 2 * dep, false, dep); Row(ax + A - dep, az + dep, A - 2 * dep, false, dep);
        }

        /// <summary>Sıradan blok: dağınık binalar / kuleler / sıra evler (JS buildChunk'ın son dalı).</summary>
        static void NormalBlock(Ctx x, float d)
        {
            int i = x.i, j = x.j; float ax = x.ax, az = x.az, A = x.A;
            string[] pal = Pal(d);
            if (Suburb(i, j) && Geo.TH(i * 64, j * 64, 854) < .3f) { x.S.Box(ax + 11, .245f, az + 11, ax + A - 11, .295f, az + A - 11, cLawn); Terrace(x, ax, az, A, .3f, pal, true, Geo.TH(i * 64, j * 64, 855) < .8f ? VICT : MANS); return; }   // Viktorya sıra evleri
            if (Suburb(i, j)) { SemiBlock(x, d); return; }   // Unity'ye özel: banliyö ikiz evleri (ChunkManager.Suburb.cs)
            if (Irr(i, j) > .3f && Hash(i * 3 + 1, j * 5 + 7) < .45)
            {
                var placed = new List<Vector3>(); var tr = new List<Vector4>();
                // JS'de her bina rastgele açıdaydı; site gibi tek doğrultu (çoğu blokta sokağa paralel)
                float ba = Geo.TH(i * 64, j * 64, 851) < .62f ? 0 : (Geo.TH(i * 64, j * 64, 852) - .5f) * .7f;
                float big = d > .62f ? 1 : d > .42f ? .7f : .42f; int cap = d > .62f ? 4 : d > .42f ? 7 : 11;
                if (d < .5f) x.S.Box(ax, .245f, az, ax + A, .295f, az + A, cGrass);
                for (int k = 0; k < 60 && placed.Count < cap; k++)
                {
                    float sz = (8 + x.R() * 14) * big + 3, bw = sz * (.65f + x.R() * .5f), bd = sz * (.65f + x.R() * .5f), a = ba; x.R();
                    float rad = Hypot(bw, bd) / 2, span = A - 2 * rad - 2; if (span <= 0) continue;
                    float cx = ax + 1 + rad + x.R() * span, cz = az + 1 + rad + x.R() * span;
                    if (placed.Any(q => Hypot(q.x - cx, q.y - cz) < q.z + rad + 1)) continue;
                    placed.Add(new Vector3(cx, cz, rad));
                    float h = d > .62f ? 20 + x.R() * x.R() * 90 : d > .42f ? 9 + x.R() * 20 : 5 + x.R() * 6;
                    x.r.Pick(pal); if (h < 15 && x.R() < .8f) x.r.Pick(ROOFS);
                    var o = Col.OBB(cx, cz, bw / 2, bd / 2, a, h); x.cols.Add(o); float sr = Geo.TH(i * 64, j * 64, 853);   // sitenin üslubu ortak
                    AddB(x, cx, cz, bw, bd, a, h, o, true, h > 34 ? (sr < .4f ? TGLASS : sr < .7f ? TCONC : TRES) : h > 15 ? (sr < .45f ? POST : CONT) : d > .42f ? (sr < .4f ? CONT : sr < .7f ? POST : MANS) : sr < .75f ? VICT : CONT);
                }
                int nt = d < .5f ? 14 : 6;
                for (int k = 0; k < nt; k++)
                {
                    float px = ax + 2 + x.R() * (A - 4), pz = az + 2 + x.R() * (A - 4);
                    if (placed.Any(q => Hypot(q.x - px, q.y - pz) < q.z + 1.2f)) continue;
                    tr.Add(new Vector4(px, .25f, pz, .7f + x.R() * .6f));
                }
                Trees(x, tr);
            }
            else if (d > .62f) Downtown(x, d);   // Unity'ye özel: ChunkManager.Arch2.cs
            else
            {
                CourtPlan(x, d, d > .42f ? 13 : 11); Terrace(x, ax, az, A, d, pal);
                if (A - 26 > 6)
                {
                    var tr = new List<Vector4>();
                    for (int k = 0; k < 4; k++) tr.Add(new Vector4(ax + 15 + x.R() * (A - 30), .25f, az + 15 + x.R() * (A - 30), .8f + x.R() * .4f));
                    void Lawn() { BoxC(x.S, ax + A / 2, .27f, az + A / 2, A - 26, .05f, A - 26, cGrass); Trees(x, tr); }
                    if (x.ct != null) x.ct.old = Lawn; else Lawn();   // avlu kurulamazsa eski bahçe
                }
            }
        }
    }
}
