using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// sehir.html'deki deterministik matematik (hash, noise, rng) — JS ile bit düzeyinde aynı sonuçları verir,
    /// böylece şehir yerleşimi tarayıcı sürümüyle aynı kalır.
    ///
    /// KOORDİNAT KURALI: Oyun mantığı JS'deki "şehir koordinatlarında" (x, z) çalışır.
    /// Three.js sağ elli, Unity sol elli olduğu için Unity'ye geçerken z işaret değiştirir:
    ///   Unity konum = (x, y, -z),  Unity eulerY (derece) = -yaw (radyan) * Rad2Deg
    /// Bu dönüşüm yalnızca Ct.* yardımcılarında ve Geo.ToMesh'te yapılır.
    /// </summary>
    public static class CityMath
    {
        public static float Mod(float a, float n) => ((a % n) + n) % n;
        public static double Mod(double a, double n) => ((a % n) + n) % n;
        public static float Clamp(float v, float a, float b) => Mathf.Max(a, Mathf.Min(b, v));
        public static float Hypot(float x, float z) => Mathf.Sqrt(x * x + z * z);
        /// <summary>JS Math.round (0.5 yukarı yuvarlar; C#'taki banker yuvarlamasından farklı).</summary>
        public static int JsRound(float v) => Mathf.FloorToInt(v + 0.5f);
        public static int JsRound(double v) => (int)System.Math.Floor(v + 0.5);

        public static double Hash(int i, int j)
        {
            unchecked
            {
                int h = i * 374761393 + j * 668265263;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                uint r = (uint)(h ^ (int)((uint)h >> 16));
                return r / 4294967296.0;
            }
        }

        public static double Noise(double x, double z)
        {
            int i = (int)System.Math.Floor(x), j = (int)System.Math.Floor(z);
            double fx = x - i, fz = z - j, u = fx * fx * (3 - 2 * fx), v = fz * fz * (3 - 2 * fz);
            double a = Hash(i, j), b = Hash(i + 1, j), c = Hash(i, j + 1), d = Hash(i + 1, j + 1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }
    }

    /// <summary>JS'deki rng(seed) (mulberry32). Seed JS'deki gibi hash*4294967296 olarak verilir.</summary>
    public class Rng
    {
        int a;
        public Rng(double seed) { unchecked { a = (int)(uint)(long)seed; } }
        public Rng(int i, int j) : this(CityMath.Hash(i, j) * 4294967296.0) { }

        public double NextD()
        {
            unchecked
            {
                a = a + 0x6D2B79F5;
                int t = (a ^ (int)((uint)a >> 15)) * (1 | a);
                t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        }
        public float Next() => (float)NextD();
        public T Pick<T>(T[] arr) => arr[Mathf.Min(arr.Length - 1, (int)(NextD() * arr.Length))];
    }

    /// <summary>Şehir koordinatı ↔ Unity dönüşümleri.</summary>
    public static class Ct
    {
        public static Vector3 W(float x, float y, float z) => new Vector3(x, y, -z);
        public static Quaternion Yaw(float rad) => Quaternion.Euler(0, -rad * Mathf.Rad2Deg, 0);
        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1);
        public static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }
    }
}
