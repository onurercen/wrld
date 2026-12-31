using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Thames'te tekneyle gidilen kısım (Unity'ye özel): altı açık köprüler, ayakları, nehir boyunca konum (s) ve su üstü çarpışmaları.
    /// Nesne kurmaz, yalnız hesap: Vehicles/BoatSim.cs ve Game/BoatRace.cs kullanır; görünen parçalar World/RiverWorld.cs'de.
    /// Tabliye ve ayaklar pişirilmiş veridedir (Landmarks.bytes); tabliyenin altı yüklenirken UNDER'a kaldırılır (Lift). Kapalı köprüler
    /// (Lambeth, Silvertown ve ötesi) blok kurulumunda eskisi gibi su altına kadar dolu.
    /// </summary>
    public static class Thames
    {
        /// <summary>Köprü: v → x = c doğrusunda, z a…b arası; değilse z = c doğrusunda, x a…b arası (LandmarkInfo.bridges ile aynı sayılar).</summary>
        public struct Span
        {
            public string name; public bool v; public float c, a, b;
            public Vector2 P(float across, float along) => v ? new Vector2(c + across, along) : new Vector2(along, c + across);
            public bool On(float x, float z, float m) { float u = (v ? x : z) - c, w = v ? z : x; return Mathf.Abs(u) < DECK + m && w > a - m && w < b + m; }
        }
        /// <summary>Tabliyenin yarı genişliği (korkuluk dahil), pişirilmiş ve kaldırılmış alt yüzü.</summary>
        public const float DECK = 10.4f, BAKED = -1.3f, UNDER = -.55f, PIERW = 3.5f, NOSE = 10.2f;
        public static readonly Span[] OPEN = {
            new Span { name = "Westminster Bridge", v = true, c = -192, a = 408.5f, b = 504.5f }, new Span { name = "Waterloo Bridge", v = true, c = 0, a = 478.5f, b = 568.5f },
            new Span { name = "Blackfriars Bridge", v = true, c = 256, a = 489.5f, b = 580.5f }, new Span { name = "Tower Bridge", v = true, c = 512, a = 526.5f, b = 615.5f },
            new Span { name = "Rotherhithe Bridge", v = false, c = 640, a = 729.5f, b = 817.5f }, new Span { name = "Greenwich Bridge", v = true, c = 1024, a = 893.5f, b = 986.5f } };
        const int TOWER = 3;
        /// <summary>Tower Bridge kulelerinin temelleri: x yarı boyu, iki temelin z aralığı.</summary>
        public const float TBX = 16.5f; public static readonly Vector2[] TBZ = { new Vector2(534.2f, 548.2f), new Vector2(593.8f, 607.8f) };

        /// <summary>Nokta altı açık bir köprünün tabliyesinde mi.</summary>
        public static bool OpenAt(float x, float z, float m = 0) { foreach (var s in OPEN) if (s.On(x, z, m)) return true; return false; }

        /// <summary>Köprünün pişirilmiş ayakları (kenarı t, genişliği PIERW). JS deck(): a+18'den 26 m arayla.</summary>
        public static IEnumerable<float> Piers(int k) { for (float t = OPEN[k].a + 18; t < OPEN[k].b - 14; t += 26) if (k != TOWER) yield return t; }

        /// <summary>Pişirilmiş köşe: tabliyenin altını kaldırır, Tower Bridge'in orta açıklığındaki ayağı suya batırır. Şehir koordinatı.</summary>
        public static float Lift(float x, float y, float z)
        {
            if (y > BAKED + .01f || y < BAKED - .01f || !OpenAt(x, z, .05f)) return y;
            var t = OPEN[TOWER]; return t.On(x, z, .05f) && z > 570 && z < 574.5f ? WY - .6f : UNDER;
        }

        // ---------- nehir boyunca konum ----------
        static float[] len;
        /// <summary>Orta çizginin i. noktasına kadar olan yol.</summary>
        static float[] Len { get { if (len == null) { var l = new float[RS.Count]; for (int k = 1; k < l.Length; k++) l[k] = l[k - 1] + (RS[k] - RS[k - 1]).magnitude; len = l; } return len; } }
        static int Seg(float s) { var L = Len; int lo = 0, hi = L.Length - 2; while (lo < hi) { int m = (lo + hi + 1) / 2; if (L[m] <= s) lo = m; else hi = m - 1; } return lo; }
        public static Vector2 At(float s) { int k = Seg(s); return Vector2.LerpUnclamped(RS[k], RS[k + 1], (s - Len[k]) / (Len[k + 1] - Len[k])); }
        /// <summary>Akış yönü (doğuya, birim).</summary>
        public static Vector2 Dir(float s) => (At(s + 5) - At(s - 5)).normalized;
        /// <summary>Orta çizgiden lat m yanda (+: güney yakası yönü).</summary>
        public static Vector2 At(float s, float lat) { var d = Dir(s); return At(s) + new Vector2(-d.y, d.x) * lat; }

        /// <summary>En yakın orta çizgi noktası. seg &lt; 0: bütün nehir taranır; değilse yalnız çevresi (S'in iki kolu karışmasın).</summary>
        public static float Project(float x, float z, ref int seg, out float lat, out Vector2 near)
        {
            int k0 = seg < 0 ? 0 : Mathf.Max(0, seg - 10), k1 = seg < 0 ? RS.Count - 2 : Mathf.Min(RS.Count - 2, seg + 10); float bd = float.MaxValue, s = 0; near = default; lat = 0; var p = new Vector2(x, z);
            for (int k = k0; k <= k1; k++)
            {
                Vector2 a = RS[k], e = RS[k + 1] - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, e) / e.sqrMagnitude); var q = a + e * t; float d = (p - q).sqrMagnitude;
                if (d < bd) { bd = d; seg = k; near = q; s = Len[k] + t * e.magnitude; lat = Mathf.Sqrt(d) * (e.x * (z - q.y) - e.y * (x - q.x) < 0 ? -1 : 1); }
            }
            return s;
        }
        public static float SAt(float x, float z) { int g = -1; return Project(x, z, ref g, out _, out _); }

        // ---------- su üstü çarpışmaları ----------
        /// <summary>Teknenin gövdesi rıhtım duvarına bu kadar yaklaşabilir.</summary>
        public const float BANK = HWR - .5f;
        static List<Col> cols;
        /// <summary>Köprü ayakları, Tower Bridge temelleri, demiryolu viyadüğünün ayakları, yarış iskelesi ve açık kısmı kapatan iki dolu köprü.</summary>
        public static List<Col> Cols
        {
            get
            {
                if (cols != null) return cols;
                var L = new List<Col>();
                for (int k = 0; k < OPEN.Length; k++) foreach (float t in Piers(k)) { var p = OPEN[k].P(-NOSE, t); var q = OPEN[k].P(NOSE, t + PIERW); L.Add(Col.AABB(p.x, p.y, q.x, q.y, UNDER)); }
                foreach (var r in TBZ) { L.Add(Col.AABB(512 - TBX, r.x, 512 + TBX, r.y, 0)); foreach (int sd in new[] { -1, 1 }) L.Add(Col.Circle(512 + sd * (TBX - 1.5f), (r.x + r.y) / 2, 6.2f, 0)); }
                foreach (float x in new[] { 568.55f, 583.45f }) foreach (float z in new[] { 534f, 598f }) L.Add(Col.AABB(x - .6f, z - .7f, x + .6f, z + .7f, 6));
                L.Add(Col.AABB(-300, 512 - DECK, -192, 512 + DECK, 1)); L.Add(Col.AABB(1095, 640 - DECK, 1195, 640 + DECK, 1));
                { var c = At(PierS, -(HWR - 3.1f)); var d = Dir(PierS); L.Add(Col.OBB(c.x, c.y, 8, 4.2f, Mathf.Atan2(-d.y, d.x), 1)); }
                return cols = L;
            }
        }
        /// <summary>Yarış iskelesi: Westminster Bridge'in hemen doğusu, kuzey (Parlamento) yakası.</summary>
        public static float PierS { get { if (float.IsNaN(pierS)) pierS = SAt(-158, 462); return pierS; } }
        static float pierS = float.NaN;
        /// <summary>Kıyıdaki kayıt noktası (yaya).</summary>
        public static Vector2 Kiosk => At(PierS, -(HWR + 2.6f));
    }
}
