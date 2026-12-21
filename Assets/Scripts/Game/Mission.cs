using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Taksi görevleri (JS: mission, mkMarker/mkP/mkD, fare, curbPoint, endMission, updateMission).
    /// Arabaya binince 1,2 sn sonra 120–300 m ötede kaldırım kenarında el sallayan bir yolcu belirir (sarı işaret);
    /// yanında 4 km/h altına yavaşlayınca biner, 200–520 m ötedeki yeşil işarete götürülür.
    /// Ücret 40 + 0,35 ₺/m; süre sınırının altında kalan her saniye +3 ₺. Arabadan inersen yolculuk iptal.
    /// TODO(aşama 7): tok şoför bahşişi (+%25, kafe/restoran "full" etkisi) yemek menüleriyle gelecek.
    /// </summary>
    public static class Mission
    {
        public static int stage; public static float x, z, t, dist, lim, cool;
        static GameObject mkP, mkD; static Transform ringP, ringD; static Person fare;

        public static float Fare => 40 + dist * .35f;
        public static string Fmt(float n) => "₺ " + Mathf.RoundToInt(n).ToString("N0", new System.Globalization.CultureInfo("tr-TR"));

        /// <summary>Arabaya binince (JS: enterCar).</summary>
        public static void OnEnterCar() { if (stage == 0) cool = 1.2f; }
        /// <summary>Arabadan inince (JS: exitCar).</summary>
        public static void OnExitCar() { if (stage == 2) { Hud.Toast("Yolcu indi, yolculuk iptal"); End(); } }

        static void End() { stage = 0; cool = 4; Build(); mkP.SetActive(false); mkD.SetActive(false); fare.g.SetActive(false); }

        struct Curb { public float x, z, fx, fz; }
        static readonly Vector2Int[] DIRS = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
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
            var rt = new Vector2Int(-d.y, d.x); float t = 16 + Random.value * (B - 32);
            return new Curb
            {
                x = ni * B + d.x * t + rt.x * (RW - 1), z = nj * B + d.y * t + rt.y * (RW - 1),
                fx = ni * B + d.x * t + rt.x * (RW + 1.2f), fz = nj * B + d.y * t + rt.y * (RW + 1.2f)
            };
        }

        /// <summary>Her kare (oyun durmuyorken). JS: updateMission.</summary>
        public static void Update(PlayerController pl, float dt)
        {
            Build();
            if (stage == 0)
            {
                if (pl.inCar && (cool -= dt) < 0)
                {
                    var p = CurbPoint(pl.x, pl.z, 120, 300);
                    stage = 1; x = p.x; z = p.z;
                    mkP.transform.position = Ct.W(x, 0, z); mkP.SetActive(true);
                    fare.Place(p.fx, GY(p.fx, p.fz), p.fz, Mathf.Atan2(p.x - p.fx, p.z - p.fz)); fare.g.SetActive(true);
                    Hud.Toast("Yeni yolcu! Sarı işarete git");
                }
                return;
            }
            float d = Hypot(pl.x - x, pl.z - z), now = Time.time * 1000;
            (stage == 1 ? ringP : ringD).localScale = Vector3.one * (1 + Mathf.Sin(now * .005f) * .08f);
            if (stage == 1) fare.armR.localRotation = Quaternion.Euler(0, 0, (d < 60 ? 2.6f + Mathf.Sin(now * .012f) * .4f : 0) * Mathf.Rad2Deg);
            if (stage == 2) t += dt;
            if (pl.inCar && pl.pcar != null && d < 5 && Mathf.Abs(pl.pcar.v) < 4)
            {
                if (stage == 1)
                {
                    var p = CurbPoint(pl.x, pl.z, 200, 520);
                    dist = Hypot(p.x - pl.x, p.z - pl.z); stage = 2; x = p.x; z = p.z; t = 0; lim = JsRound(dist / 7 + 15);
                    mkP.SetActive(false); fare.g.SetActive(false);
                    mkD.transform.position = Ct.W(x, 0, z); mkD.SetActive(true);
                    Hud.Toast("Yolcu bindi! Yeşil işarete götür");
                }
                else
                {
                    float bas = Mathf.Round(Fare), bonus = t < lim ? Mathf.Round((lim - t) * 3) : 0, tip = Economy.full > 0 ? Mathf.Round((bas + bonus) * .25f) : 0;
                    Save.m += bas + bonus + tip; Save.n++;
                    Hud.Toast($"Yolculuk tamam · {Fmt(bas + bonus + tip)}{(bonus > 0 ? " (hız bonusu)" : "")}{(tip > 0 ? " (tok şoför bahşişi)" : "")}");
                    Hud.Chime(); Sfx.Cash(); End();
                }
            }
        }

        /// <summary>Göstergedeki yazı (JS: #mtext). Görev yoksa null.</summary>
        public static string Text(PlayerController pl)
        {
            if (stage == 0) return null;
            float d = Hypot(pl.x - x, pl.z - z);
            return (stage == 1 ? (pl.inCar ? "Yolcuyu al" : "Bir arabaya bin, yolcuyu al") : "Yolcuyu bırak") + " · " + Mathf.RoundToInt(d) + " m"
                 + (stage == 2 ? " · " + Mathf.Max(0, Mathf.CeilToInt(lim - t)) + " sn" : "");
        }

        /// <summary>Hedef okunun ekrandaki açısı (radyan, saat yönünde; 0 = ileri). JS: #arrow rotate.</summary>
        public static float ArrowAngle(PlayerController pl, float yaw)
        {
            float rx = Mathf.Cos(yaw), rz = -Mathf.Sin(yaw), fx = -Mathf.Sin(yaw), fz = -Mathf.Cos(yaw), ex = x - pl.x, ez = z - pl.z;
            return Mathf.Atan2(ex * rx + ez * rz, ex * fx + ez * fz);
        }

        // ---------- işaretler ve yolcu ----------
        static void Build()
        {
            if (mkP) return;
            var root = new GameObject("Gorev").transform;
            mkP = Marker(root, Ct.Hex(0xffc928), out ringP); mkD = Marker(root, Ct.Hex(0x3ee07a), out ringD);
            fare = Person.Make(root, 0xe8a33d, 0x2d3a55, 0xd8a47f, 0x2b1d14); fare.g.SetActive(false);
        }

        /// <summary>Saydam ışık sütunu + yerde halka (JS: mkMarker).</summary>
        static GameObject Marker(Transform root, Color col, out Transform ring)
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
