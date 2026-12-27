using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Stadların ortak parçaları: kutu yardımcısı ve çizgili saha (gövdeler: ChunkManager.StadiumBuild.cs).</summary>
    public partial class ChunkManager
    {
        static void BoxMM(Geo g, float x0, float y0, float z0, float x1, float y1, float z1, Color c) =>
            g.Box(Mathf.Min(x0, x1), y0, Mathf.Min(z0, z1), Mathf.Max(x0, x1), y1, Mathf.Max(z0, z1), c);

        /// <summary>Çizgili çim saha + beyaz çizgiler (JS pitchM dokusunun geometri karşılığı).</summary>
        static void Pitch(Geo g, float cx, float cz, float w, float d)
        {
            Color g1 = Ct.Hex(0x3f8f3a), g2 = Ct.Hex(0x46a03f), ln = Ct.Hex(0xf4f4f4);
            int ns = w > 60 ? 18 : 8; for (int k = 0; k < ns; k++) g.Box(cx - w / 2 + k * w / ns, .26f, cz - d / 2, cx - w / 2 + (k + 1) * w / ns, .385f, cz + d / 2, k % 2 == 0 ? g2 : g1);   // şeritler yan yana: üst üste binen yüzey titrer
            float m = w > 60 ? 3.4f : w * 4 / 128, t = .18f, X0 = cx - w / 2 + m, X1 = cx + w / 2 - m, Z0 = cz - d / 2 + m, Z1 = cz + d / 2 - m, y = .42f;
            void L(float a0, float b0, float a1, float b1) => g.Box(a0, .38f, b0, a1, y, b1, ln);
            L(X0, Z0, X1, Z0 + t); L(X0, Z1 - t, X1, Z1); L(X0, Z0, X0 + t, Z1); L(X1 - t, Z0, X1, Z1);
            L(cx - t / 2, Z0, cx + t / 2, Z1);
            float bw = w > 60 ? 16.5f : w * 14 / 128, bd = w > 60 ? 40.3f : d * 32 / 80;
            foreach (int s in new[] { -1, 1 })
            {
                float xe = s < 0 ? X0 : X1, xi = xe - s * bw;
                L(Mathf.Min(xe, xi), cz - bd / 2, Mathf.Max(xe, xi), cz - bd / 2 + t); L(Mathf.Min(xe, xi), cz + bd / 2 - t, Mathf.Max(xe, xi), cz + bd / 2);
                L(xi - t / 2, cz - bd / 2, xi + t / 2, cz + bd / 2);
                if (w > 60)
                {   // altı pas çizgisi, penaltı noktası
                    float x6 = xe - s * 5.5f; L(Mathf.Min(xe, x6), cz - 9.16f, Mathf.Max(xe, x6), cz - 9.16f + t); L(Mathf.Min(xe, x6), cz + 9.16f - t, Mathf.Max(xe, x6), cz + 9.16f); L(x6 - t / 2, cz - 9.16f, x6 + t / 2, cz + 9.16f);
                    L(xe - s * 11 - .15f, cz - .15f, xe - s * 11 + .15f, cz + .15f);
                }
            }
            float cr = w > 60 ? 9.15f : d * 10 / 80; g.Ring(cx, y, cz, cr - t, cr, ln, 48);
            // kaleler (Unity'ye özel): beyaz direkler, açık gri file
            Color net = Ct.Hex(0xdfe3e6); bool big = w > 60; float gw = big ? 3.66f : 1.6f, gh = big ? 2.44f : 1.25f, gd = big ? 2 : .9f; const float p = .12f;
            foreach (int s in new[] { -1, 1 })
            {
                float xg = s < 0 ? X0 : X1, xb = xg + s * gd;
                foreach (float zz in new[] { cz - gw, cz + gw }) g.Box(Mathf.Min(xg, xg + s * p), y, zz - p / 2, Mathf.Max(xg, xg + s * p), y + gh, zz + p / 2, ln);
                g.Box(Mathf.Min(xg, xg + s * p), y + gh - p, cz - gw, Mathf.Max(xg, xg + s * p), y + gh, cz + gw, ln);
                g.Box(Mathf.Min(xb, xb + s * .03f), y, cz - gw, Mathf.Max(xb, xb + s * .03f), y + gh * .75f, cz + gw, net);
                foreach (float zz in new[] { cz - gw, cz + gw }) g.Box(Mathf.Min(xg, xb), y, zz - .015f, Mathf.Max(xg, xb), y + gh * .8f, zz + .015f, net);
                g.Box(Mathf.Min(xg, xb), y + gh - .03f, cz - gw, Mathf.Max(xg, xb), y + gh, cz + gw, net);
            }
        }
    }
}
