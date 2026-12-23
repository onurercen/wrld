using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Araba görevleri. Arabaya binince 1,2 sn sonra 120–300 m ötede sarı işaret belirir; yanında 4 km/h altına yavaşlayınca
    /// yolcu/paket alınır, yeşil işarete götürülür. Arabadan inersen görev iptal. Türler (Unity'ye özel; JS'de yalnız Taxi):
    /// Taxi  — JS: mission/updateMission; 200–520 m, ücret 40 + 0,35 ₺/m (kuş uçuşu), kalan her saniye +3 ₺.
    /// Place — simge yapıya yolculuk, 500–2400 m (yol boyunca), 60 + 0,4 ₺/m, kalan saniye +3 ₺.
    /// Parcel — kurye: süre dolarsa ücret yok; 50 + 0,5 ₺/m, kalan saniye +4 ₺.
    /// Vip   — süre yok, konfor var: çarpma, sert fren/viraj, 90 km/h üstü düşürür; bahşiş konfora göre ücretin %100'üne kadar,
    ///         %20'nin altında yolcu iner.
    /// Tok şoför bahşişi (+%25, Economy.full) yolculu görevlerde. Bırakma aşamasında GPS rotası çizilir (Gps.Tick).
    /// </summary>
    public static class Mission
    {
        public enum Kind { Taxi, Place, Parcel, Vip }
        public static int stage; public static float x, z, t, dist, lim, cool;
        public static Kind kind; public static float comfort;
        /// <summary>Test: sıradaki görevin türü.</summary>
        public static Kind? Force;
        static Kind lastKind; static string place; static Vector2 placeAt;
        static GameObject mkP, mkD, parcel; static Transform ringP, ringD; static Person fare, vip;

        public static float Fare => kind == Kind.Place ? 60 + dist * .4f : kind == Kind.Parcel ? 50 + dist * .5f : kind == Kind.Vip ? 90 + dist * .6f : 40 + dist * .35f;
        public static string Fmt(float n) => "₺ " + Mathf.RoundToInt(n).ToString("N0", new System.Globalization.CultureInfo("tr-TR"));
        /// <summary>Büyük haritadaki işaret yazısı.</summary>
        public static string MapLabel => stage == 1 ? (kind == Kind.Parcel ? "Paket" : kind == Kind.Vip ? "VIP yolcu" : "Yolcu") : kind == Kind.Place ? place : kind == Kind.Parcel ? "Teslimat" : "Varış";

        /// <summary>Yeni oyun/Play başında (domain reload kapalı).</summary>
        public static void Reset() { stage = 0; cool = 0; lastKind = Kind.Taxi; Force = null; skip = true; places = null; }

        /// <summary>Arabaya binince (JS: enterCar).</summary>
        public static void OnEnterCar() { if (stage == 0) cool = 1.2f; }
        /// <summary>Arabadan inince (JS: exitCar).</summary>
        public static void OnExitCar() { if (stage == 2) { Hud.Toast(kind == Kind.Parcel ? "Arabayı bıraktın, teslimat iptal" : "Yolcu indi, yolculuk iptal"); End(); } }
        /// <summary>Oyuncunun arabası çarptı (v: m/s).</summary>
        public static void OnCrash(float v) { skip = true; if (stage == 2 && kind == Kind.Vip) comfort -= Mathf.Min(35, 8 + v * .9f); }

        static void End() { stage = 0; cool = 4; Build(); mkP.SetActive(false); mkD.SetActive(false); fare.g.SetActive(false); vip.g.SetActive(false); parcel.SetActive(false); }

        /// <summary>Otobüs/tramvay vardiyası başlarken bekleyen yolcuyu kaldır.</summary>
        public static void Suspend() { if (stage != 0) End(); }

        struct Curb { public float x, z, fx, fz; }
        static readonly Vector2Int[] DIRS = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        /// <summary>(ni, nj) düğümünden d yönünde t metre ötede, sağ kaldırım kenarı.</summary>
        static Curb At(int ni, int nj, Vector2Int d, float t)
        {
            var rt = new Vector2Int(-d.y, d.x);
            return new Curb
            {
                x = ni * B + d.x * t + rt.x * (RW - 1), z = nj * B + d.y * t + rt.y * (RW - 1),
                fx = ni * B + d.x * t + rt.x * (RW + 1.2f), fz = nj * B + d.y * t + rt.y * (RW + 1.2f)
            };
        }
        /// <summary>Oyuncudan mn–mx m ötede, açık bir sokak parçasının sağ kenarı (JS: curbPoint).</summary>
        static Curb CurbPoint(float px, float pz, float mn, float mx)
        {
            int ni = 0, nj = 0; Vector2Int d = DIRS[0];
            for (int k = 0; k < 60; k++)
            {
                float a = Random.value * 6.283f, r = (mn + Random.value * (mx - mn)) * (k < 30 ? 1 : .5f);
                ni = JsRound((px + Mathf.Cos(a) * r) / B); nj = JsRound((pz + Mathf.Sin(a) * r) / B);
                d = DIRS[Mathf.Min(3, (int)(Random.value * 4))];
                if (Traffic.SegOpen(ni, nj, d)) break;
            }
            return At(ni, nj, d, 16 + Random.value * (B - 32));
        }

        // ---------- simge yapılar ----------
        static List<(string n, Vector2 p)> places;
        /// <summary>Gidilebilecek yerler: adı bölge/su/köprü olmayan etiketler, en yakın kaldırım noktasıyla.</summary>
        public static List<(string n, Vector2 p)> Places
        {
            get
            {
                if (places != null) return places;
                places = new List<(string, Vector2)>();
                foreach (var L in Landmarks.Labels)
                {
                    if (CityMap.IsArea(L.name) || L.name == "Red deer" || (L.name.EndsWith(" Bridge") && L.name != "Tower Bridge")) continue;
                    if (NearCurb(L.x, L.z, out var c)) places.Add((L.name, new Vector2(c.x, c.z)));
                }
                return places;
            }
        }
        static bool NearCurb(float lx, float lz, out Curb best)
        {
            best = default; float bd = 110;
            int I = JsRound(lx / B), J = JsRound(lz / B);
            for (int i = I - 2; i <= I + 2; i++) for (int j = J - 2; j <= J + 2; j++)
                foreach (var d in DIRS)
                {
                    if (!Traffic.SegOpen(i, j, d)) continue;
                    for (float t = 16; t < B; t += 16)
                    {
                        var c = At(i, j, d, t); float q = Hypot(c.x - lx, c.z - lz);
                        if (q < bd && !Water(c.x, c.z) && !Water(c.fx, c.fz)) { bd = q; best = c; }
                    }
                }
            return bd < 110;
        }
        /// <summary>(px,pz)'den yol boyunca 500–2400 m uzakta rastgele bir simge yapı.</summary>
        static bool PickPlace(float px, float pz)
        {
            var c = Places.FindAll(q => { float d = Hypot(q.p.x - px, q.p.y - pz); return d > 400 && d < 1700 && q.n != place; });
            for (int k = 0; k < 8 && c.Count > 0; k++)
            {
                int i = Random.Range(0, c.Count); var q = c[i]; c.RemoveAt(i);
                float r = Gps.RoadLength(px, pz, q.p.x, q.p.y);
                if (r >= 500 && r <= 2400) { place = q.n; placeAt = q.p; return true; }
            }
            return false;
        }

        // ---------- akış ----------
        static Kind Choose()
        {
            if (Force.HasValue) return Force.Value;
            if (Save.n == 0) return Kind.Taxi;   // ilk iş: sade yolculuk
            for (int k = 0; k < 4; k++)
            {
                float r = Random.value; var q = r < .34f ? Kind.Taxi : r < .58f ? Kind.Place : r < .8f ? Kind.Parcel : Kind.Vip;
                if (q == Kind.Taxi || q != lastKind) return q;   // özel görevler art arda gelmesin
            }
            return Kind.Taxi;
        }

        static void Offer(PlayerController pl)
        {
            var p = CurbPoint(pl.x, pl.z, 120, 300);
            kind = Choose(); if (kind == Kind.Place && !PickPlace(p.x, p.z)) kind = Kind.Taxi;
            lastKind = kind; stage = 1; x = p.x; z = p.z;
            mkP.transform.position = Ct.W(x, 0, z); mkP.SetActive(true);
            float gy = GY(p.fx, p.fz), face = Mathf.Atan2(p.x - p.fx, p.z - p.fz);
            if (kind == Kind.Parcel) { parcel.transform.SetPositionAndRotation(Ct.W(p.fx, gy, p.fz), Ct.Yaw(face)); parcel.SetActive(true); }
            else { var who = kind == Kind.Vip ? vip : fare; who.Place(p.fx, gy, p.fz, face); who.g.SetActive(true); }
            Hud.Toast(kind == Kind.Place ? "Yeni yolcu! Gideceği yer: " + place : kind == Kind.Parcel ? "Kurye işi! Paketi sarı işaretten al"
                    : kind == Kind.Vip ? "VIP yolcu! Yumuşak sür, bahşiş konfora bağlı" : "Yeni yolcu! Sarı işarete git");
        }

        static void PickUp(PlayerController pl)
        {
            Curb p = default;
            if (kind == Kind.Taxi) { p = CurbPoint(pl.x, pl.z, 200, 520); dist = Hypot(p.x - pl.x, p.z - pl.z); lim = JsRound(dist / 7 + 15); }
            else if (kind == Kind.Place) { p.x = placeAt.x; p.z = placeAt.y; dist = Road(pl, p); lim = JsRound(dist / 9 + 20); }
            else
            {
                for (int k = 0; k < 8; k++)
                {   // köprüsü uzakta kalan karşı kıyı gibi aşırı dolambaçlı hedefleri ele
                    p = kind == Kind.Vip ? CurbPoint(pl.x, pl.z, 350, 900) : CurbPoint(pl.x, pl.z, 300, 750);
                    dist = Road(pl, p); if (dist > 200 && dist < 1600) break;
                }
                lim = kind == Kind.Vip ? 0 : JsRound(dist / 10 + 12);
            }
            stage = 2; x = p.x; z = p.z; t = 0; comfort = 100; skip = true; aLong = aLat = 0;
            mkP.SetActive(false); fare.g.SetActive(false); vip.g.SetActive(false); parcel.SetActive(false);
            mkD.transform.position = Ct.W(x, GY(x, z), z); mkD.SetActive(true);
            Hud.Toast(kind == Kind.Place ? "Yolcu bindi! " + place : kind == Kind.Parcel ? $"Paket sende! {lim} sn içinde teslim et" : kind == Kind.Vip ? "VIP bindi. Acele yok, yumuşak sür" : "Yolcu bindi! Yeşil işarete götür");
        }
        static float Road(PlayerController pl, Curb p) { float r = Gps.RoadLength(pl.x, pl.z, p.x, p.z); return r > 0 ? r : Hypot(p.x - pl.x, p.z - pl.z) * 1.3f; }

        static void Complete()
        {
            float bas = Mathf.Round(Fare), bonus = t < lim ? Mathf.Round((lim - t) * (kind == Kind.Parcel ? 4 : 3)) : 0;
            float vt = kind == Kind.Vip ? Mathf.Round(bas * Clamp((comfort - 40) / 60, 0, 1)) : 0;
            float tip = Economy.full > 0 && kind != Kind.Parcel ? Mathf.Round((bas + bonus) * .25f) : 0, sum = bas + bonus + vt + tip;
            Save.m += sum; Save.n++;
            string head = kind == Kind.Parcel ? "Paket teslim edildi" : kind == Kind.Vip ? $"VIP yolculuk tamam, konfor %{Mathf.RoundToInt(comfort)}" : kind == Kind.Place ? place : "Yolculuk tamam";
            Hud.Toast($"{head} · {Fmt(sum)}{(bonus > 0 ? " (hız bonusu)" : "")}{(vt > 0 ? " (VIP bahşişi)" : "")}{(tip > 0 ? " (tok şoför bahşişi)" : "")}");
            Hud.Chime(); Sfx.Cash(); End();
        }

        // konfor: süzülmüş ivme (kısa fren dokunuşu değil, basılı tutmak cezalandırılsın)
        static float lastV, lastH, aLong, aLat; static bool skip = true;
        static void Comfort(Car c, float dt)
        {
            if (c == null || dt <= 0) return;
            if (!skip)
            {
                float k = 1 - Mathf.Exp(-dt / .35f), al = Clamp((c.v - lastV) / dt, -30, 30), dh = Mathf.Atan2(Mathf.Sin(c.h - lastH), Mathf.Cos(c.h - lastH));
                aLong += (al - aLong) * k; aLat += (Clamp(c.v * dh / dt, -40, 40) - aLat) * k;
                float bad = Mathf.Max(0, -aLong - 14) + Mathf.Max(0, aLong - 22) + Mathf.Max(0, Mathf.Abs(aLat) - 16);
                comfort -= (bad * 1.2f + (Mathf.Abs(c.v) > 25 ? 2.5f : 0)) * dt;
            }
            skip = false; lastV = c.v; lastH = c.h;
        }

        /// <summary>Her kare (oyun durmuyorken). JS: updateMission.</summary>
        public static void Update(PlayerController pl, float dt)
        {
            Build();
            if (Shift.On) return;   // hat şoförüyken taksi işi yok
            if (stage == 0) { if (pl.inCar && (cool -= dt) < 0) Offer(pl); return; }
            float d = Hypot(pl.x - x, pl.z - z), now = Time.time * 1000;
            (stage == 1 ? ringP : ringD).localScale = Vector3.one * (1 + Mathf.Sin(now * .005f) * .08f);
            if (stage == 1 && kind != Kind.Parcel) (kind == Kind.Vip ? vip : fare).armR.localRotation = Quaternion.Euler(0, 0, (d < 60 ? 2.6f + Mathf.Sin(now * .012f) * .4f : 0) * Mathf.Rad2Deg);
            if (stage == 2)
            {
                t += dt;
                if (kind == Kind.Parcel && t > lim) { Hud.Toast("Paket gecikti, teslimat iptal"); End(); return; }
                if (kind == Kind.Vip)
                {
                    Comfort(pl.pcar, dt);
                    if (comfort < 20) { Hud.Toast("VIP indi: \"Böyle araba kullanılmaz!\""); End(); return; }
                }
            }
            if (pl.inCar && pl.pcar != null && d < 5 && Mathf.Abs(pl.pcar.v) < 4) { if (stage == 1) PickUp(pl); else Complete(); }
        }

        /// <summary>Göstergedeki yazı (JS: #mtext). Görev yoksa null.</summary>
        public static string Text(PlayerController pl)
        {
            if (stage == 0) return null;
            float d = stage == 2 && Gps.ForMission && Gps.Path.Count > 1 ? Gps.Length : Hypot(pl.x - x, pl.z - z);
            string s = stage == 1
                ? (pl.inCar ? "" : "Bir arabaya bin · ") + (kind == Kind.Parcel ? "Paketi al" : kind == Kind.Vip ? "VIP yolcuyu al" : kind == Kind.Place ? "Yolcuyu al (" + place + ")" : "Yolcuyu al")
                : kind == Kind.Parcel ? "Paketi teslim et" : kind == Kind.Vip ? "VIP yolcuyu bırak" : kind == Kind.Place ? place : "Yolcuyu bırak";
            s += " · " + Mathf.RoundToInt(d) + " m";
            if (stage == 2) s += kind == Kind.Vip ? " · Konfor %" + Mathf.RoundToInt(comfort) : " · " + Mathf.Max(0, Mathf.CeilToInt(lim - t)) + " sn";
            return s;
        }

        /// <summary>Hedef okunun ekrandaki açısı (radyan, saat yönünde; 0 = ileri). JS: #arrow rotate.</summary>
        public static float ArrowAngle(PlayerController pl, float yaw)
        {
            float rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw), fx = -Mathf.Sin(yaw), fz = -Mathf.Cos(yaw), ex = (Shift.On ? Shift.Goal.x : x) - pl.x, ez = (Shift.On ? Shift.Goal.y : z) - pl.z;
            return Mathf.Atan2(ex * rx + ez * rz, ex * fx + ez * fz);
        }

        // ---------- işaretler ve yolcu ----------
        static void Build()
        {
            if (mkP) return;
            var root = new GameObject("Gorev").transform;
            mkP = Marker(root, Ct.Hex(0xffc928), out ringP); mkD = Marker(root, Ct.Hex(0x3ee07a), out ringD);
            fare = Person.Make(root, 0xe8a33d, 0x2d3a55, 0xd8a47f, 0x2b1d14); fare.g.SetActive(false);
            vip = Person.Make(root, 0x15171c, 0x15171c, 0xe0b08c, 0x3a2a1c); vip.g.SetActive(false);   // koyu takım, beyaz gömlek, kırmızı kravat
            Person.Bx(vip.g.transform, .22f, .5f, .02f, CityAssets.Mat(Color.white), 0, 1.38f, .205f); Person.Bx(vip.g.transform, .07f, .42f, .02f, CityAssets.Mat(Ct.Hex(0xb01c2e)), 0, 1.38f, .22f);
            Person.Bx(vip.g.transform, .5f, .1f, .04f, CityAssets.Mat(Ct.Hex(0x08090b)), 0, 1.95f, .27f);   // güneş gözlüğü
            parcel = new GameObject("Paket"); parcel.transform.SetParent(root, false); parcel.SetActive(false);
            Material card = CityAssets.Mat(Ct.Hex(0xb98a56)), tape = CityAssets.Mat(Ct.Hex(0xe6d3a8));
            Person.Bx(parcel.transform, 1.1f, .8f, .9f, card, 0, .4f, 0); Person.Bx(parcel.transform, .16f, .82f, .92f, tape, 0, .4f, 0);
            Person.Bx(parcel.transform, .6f, .45f, .5f, card, .1f, 1.03f, .05f); Person.Bx(parcel.transform, .1f, .46f, .52f, tape, .1f, 1.03f, .05f);
        }

        /// <summary>Saydam ışık sütunu + yerde halka (JS: mkMarker).</summary>
        internal static GameObject Marker(Transform root, Color col, out Transform ring)
        {
            var sh = Shader.Find("Sprites/Default");
            var g = new GameObject("Isaret"); g.transform.SetParent(root, false);
            var beam = new GameObject("Sutun"); beam.transform.SetParent(g.transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = Tube(3.2f, 60, 20);
            var br = beam.AddComponent<MeshRenderer>(); br.sharedMaterial = new Material(sh) { color = new Color(col.r, col.g, col.b, .16f), renderQueue = 3100 };
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; br.receiveShadows = false;
            var rg = new GameObject("Halka"); rg.transform.SetParent(g.transform, false); rg.transform.localPosition = new Vector3(0, .32f, 0);
            rg.AddComponent<MeshFilter>().sharedMesh = Ring(2.6f, 3.2f, 32);
            var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterial = new Material(sh) { color = new Color(col.r, col.g, col.b, .85f), renderQueue = 3050 };
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.receiveShadows = false;
            ring = rg.transform; g.SetActive(false);
            return g;
        }

        static Mesh Tube(float r, float h, int n)
        {
            var v = new Vector3[(n + 1) * 2]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; v[i * 2] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); v[i * 2 + 1] = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); }
            for (int i = 0, k = 0; i < n; i++) { int a = i * 2; tri[k++] = a; tri[k++] = a + 1; tri[k++] = a + 2; tri[k++] = a + 2; tri[k++] = a + 1; tri[k++] = a + 3; }
            var m = new Mesh { vertices = v, triangles = tri }; m.RecalculateBounds(); return m;
        }

        static Mesh Ring(float r0, float r1, int n)
        {
            var v = new Vector3[(n + 1) * 2]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n, c = Mathf.Cos(a), s = Mathf.Sin(a); v[i * 2] = new Vector3(c * r0, 0, s * r0); v[i * 2 + 1] = new Vector3(c * r1, 0, s * r1); }
            for (int i = 0, k = 0; i < n; i++) { int a = i * 2; tri[k++] = a; tri[k++] = a + 1; tri[k++] = a + 2; tri[k++] = a + 2; tri[k++] = a + 1; tri[k++] = a + 3; }
            var m = new Mesh { vertices = v, triangles = tri }; m.RecalculateBounds(); return m;
        }
    }
}
