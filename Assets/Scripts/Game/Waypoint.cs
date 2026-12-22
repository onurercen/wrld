using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Haritadan konan hedef işareti (JS: wp, wpG, setWaypoint, updWaypoint): pembe ışık sütunu + dönen halka,
    /// göstergede kalan mesafe, 14 m'ye gelince kalkar.
    /// </summary>
    public static class Waypoint
    {
        public static bool Has; public static float X, Z, Dist;
        static GameObject g; static Transform ring; static Material beamM;

        public static void Set(float x, float z, float tol, float px, float pz)
        {
            if (Has && Hypot(X - x, Z - z) < tol) { Clear(); Hud.Toast("Waypoint kaldırıldı"); return; }
            X = Clamp(x, XI0 * B, XI1 * B); Z = Clamp(z, ZJ0 * B, ZJ1 * B); Has = true;
            Build(); g.transform.position = Ct.W(X, 0, Z);
            Hud.Toast("Waypoint kondu · " + Mathf.RoundToInt(Hypot(X - px, Z - pz)) + " m");
        }

        public static void Clear() { Has = false; if (g) g.SetActive(false); }

        public static void Tick(PlayerController pl)
        {
            if (!Has || !pl) { if (g) g.SetActive(false); return; }
            float px = pl.inCar && pl.pcar != null ? pl.pcar.x : pl.x, pz = pl.inCar && pl.pcar != null ? pl.pcar.z : pl.z;
            Dist = Hypot(X - px, Z - pz);
            bool street = pl.ms == "none";
            if (Dist < 14 && street) { Clear(); Hud.Toast("Waypoint'e vardın"); Hud.Chime(); return; }
            g.SetActive(street);
            float t = Time.time;
            ring.localRotation = Quaternion.Euler(0, -t * 1.5f * Mathf.Rad2Deg, 0);
            var c = beamM.color; c.a = .5f + .12f * Mathf.Sin(t * 3); beamM.color = c;
        }

        /// <summary>Kalan mesafe: GPS rotası varsa yol boyunca, yoksa kuş uçuşu.</summary>
        public static string DistText => Fmt(Gps.Path.Count > 1 ? Gps.Length : Dist);
        static string Fmt(float Dist) => Dist >= 1000 ? (Dist / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km" : Mathf.RoundToInt(Dist) + " m";

        static void Build()
        {
            if (g) { g.SetActive(true); return; }
            var sh = Shader.Find("Sprites/Default");   // ışıksız, saydam, sissiz, iki yüzlü (JS: MeshBasicMaterial fog:false, DoubleSide)
            beamM = new Material(sh) { color = new Color(1, .247f, .659f, .6f), renderQueue = 3100 };
            var ringM = new Material(sh) { color = Ct.Hex(0xff4fb0), renderQueue = 3000 };
            g = new GameObject("Waypoint");
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(g.transform, false);
            beam.transform.localPosition = new Vector3(0, 160, 0); beam.transform.localScale = new Vector3(7, 160, 7);
            var br = beam.GetComponent<MeshRenderer>(); br.sharedMaterial = beamM; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; br.receiveShadows = false;
            var rg = new GameObject("Halka"); rg.transform.SetParent(g.transform, false); rg.transform.localPosition = new Vector3(0, .4f, 0);
            rg.AddComponent<MeshFilter>().sharedMesh = Torus(4, .35f, 32, 6);
            var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterial = ringM; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring = rg.transform;
        }

        /// <summary>Yatay halka (THREE.TorusGeometry, x ekseninde 90° döndürülmüş).</summary>
        static Mesh Torus(float R, float r, int seg, int tube)
        {
            var v = new Vector3[(seg + 1) * (tube + 1)]; var tri = new int[seg * tube * 6]; int n = 0;
            for (int i = 0; i <= seg; i++)
                for (int j = 0; j <= tube; j++)
                {
                    float u = i * Mathf.PI * 2 / seg, w = j * Mathf.PI * 2 / tube, d = R + r * Mathf.Cos(w);
                    v[i * (tube + 1) + j] = new Vector3(d * Mathf.Cos(u), r * Mathf.Sin(w), d * Mathf.Sin(u));
                }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < tube; j++)
                {
                    int a = i * (tube + 1) + j, b = a + tube + 1;
                    tri[n++] = a; tri[n++] = a + 1; tri[n++] = b; tri[n++] = b; tri[n++] = a + 1; tri[n++] = b + 1;
                }
            var m = new Mesh { vertices = v, triangles = tri }; m.RecalculateNormals(); return m;
        }
    }
}
