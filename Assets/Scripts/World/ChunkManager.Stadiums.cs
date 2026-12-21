using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity sürümüne özel futbol stadları (sehir.html'de yok): The Valley (Charlton Athletic) ve Brisbane Road (Leyton Orient).
    /// sehir.html'deki rectStad kalıbının C# karşılığı; her tribünün yüksekliği ayrı verilebilir.
    /// Bloklar EXTRAS listesinde ("xvalley", "xbrisbane"); BuildExtra buraya düşer.
    /// </summary>
    public partial class ChunkManager
    {
        static void BoxMM(Geo g, float x0, float y0, float z0, float x1, float y1, float z1, Color c) =>
            g.Box(Mathf.Min(x0, x1), y0, Mathf.Min(z0, z1), Mathf.Max(x0, x1), y1, Mathf.Max(z0, z1), c);

        /// <summary>Çizgili çim saha + beyaz çizgiler (JS pitchM dokusunun geometri karşılığı).</summary>
        static void Pitch(Geo g, float cx, float cz, float w, float d)
        {
            Color g1 = Ct.Hex(0x3f8f3a), g2 = Ct.Hex(0x46a03f), ln = Ct.Hex(0xf4f4f4);
            g.Box(cx - w / 2, .26f, cz - d / 2, cx + w / 2, .4f, cz + d / 2, g1);
            for (int k = 0; k < 8; k += 2) g.Box(cx - w / 2 + k * w / 8, .4f, cz - d / 2, cx - w / 2 + (k + 1) * w / 8, .41f, cz + d / 2, g2);
            float m = w * 4 / 128, t = .18f, X0 = cx - w / 2 + m, X1 = cx + w / 2 - m, Z0 = cz - d / 2 + m, Z1 = cz + d / 2 - m, y = .42f;
            void L(float a0, float b0, float a1, float b1) => g.Box(a0, .41f, b0, a1, y, b1, ln);
            L(X0, Z0, X1, Z0 + t); L(X0, Z1 - t, X1, Z1); L(X0, Z0, X0 + t, Z1); L(X1 - t, Z0, X1, Z1);
            L(cx - t / 2, Z0, cx + t / 2, Z1);
            float bw = w * 14 / 128, bd = d * 32 / 80;
            foreach (int s in new[] { -1, 1 })
            {
                float xe = s < 0 ? X0 : X1, xi = xe - s * bw;
                L(Mathf.Min(xe, xi), cz - bd / 2, Mathf.Max(xe, xi), cz - bd / 2 + t); L(Mathf.Min(xe, xi), cz + bd / 2 - t, Mathf.Max(xe, xi), cz + bd / 2);
                L(xi - t / 2, cz - bd / 2, xi + t / 2, cz + bd / 2);
            }
            g.Ring(cx, y, cz, d * 10 / 80 - t, d * 10 / 80, ln, 32);
        }

        /// <summary>
        /// Dört tribünlü dikdörtgen stad. H = {kuzey, güney, batı, doğu} tribün yükseklikleri, wall aynı sırada arka duvarlar.
        /// corner = false olan köşe dolgusu kurulmaz (sıra: KB, KD, GB, GD). Saha ve çarpışma kutusu da eklenir.
        /// </summary>
        static void RectStad(Ctx x, float cx, float cz, float lx, float lz, float dx, float dz, float[] H, int T, Color seat, Color seat2, Color[] wall, Color roof, Color cwall, bool[] corner = null)
        {
            var S = x.S;
            void Stand(int nx, int nz, float r0, float D, float L, float h, Color wm)
            {
                for (int t = 0; t < T; t++)
                {
                    float d0 = r0 + t * D / T, d1 = r0 + (t + 1) * D / T, y1 = .9f + (t + 1) * h / T; var m = t % 2 == 1 ? seat2 : seat;
                    if (nx != 0) BoxMM(S, cx + nx * d0, .25f, cz - L / 2, cx + nx * d1, y1, cz + L / 2, m);
                    else BoxMM(S, cx - L / 2, .25f, cz + nz * d0, cx + L / 2, y1, cz + nz * d1, m);
                }
                float e = r0 + D, a = r0 + D * .25f;
                if (nx != 0) { BoxMM(S, cx + nx * e, .25f, cz - L / 2, cx + nx * (e + .6f), h + 4, cz + L / 2, wm); BoxMM(S, cx + nx * a, h + 4, cz - L / 2, cx + nx * (e + .6f), h + 4.5f, cz + L / 2, roof); }
                else { BoxMM(S, cx - L / 2, .25f, cz + nz * e, cx + L / 2, h + 4, cz + nz * (e + .6f), wm); BoxMM(S, cx - L / 2, h + 4, cz + nz * a, cx + L / 2, h + 4.5f, cz + nz * (e + .6f), roof); }
                // çatı ön saçağının altında koyu kiriş
                if (nx != 0) BoxMM(S, cx + nx * a, h + 3.6f, cz - L / 2, cx + nx * (a + .5f), h + 4, cz + L / 2, Ct.Hex(0x2b2f36));
                else BoxMM(S, cx - L / 2, h + 3.6f, cz + nz * a, cx + L / 2, h + 4, cz + nz * (a + .5f), Ct.Hex(0x2b2f36));
            }
            Stand(0, -1, lz, dz, 2 * lx, H[0], wall[0]); Stand(0, 1, lz, dz, 2 * lx, H[1], wall[1]);
            Stand(-1, 0, lx, dx, 2 * lz, H[2], wall[2]); Stand(1, 0, lx, dx, 2 * lz, H[3], wall[3]);
            int n = 0;
            foreach (int sz in new[] { -1, 1 })
                foreach (int sx in new[] { -1, 1 })
                {
                    if (corner == null || corner[n]) BoxMM(S, cx + sx * lx, .25f, cz + sz * lz, cx + sx * (lx + dx + .6f), Mathf.Min(H[sz < 0 ? 0 : 1], H[sx < 0 ? 2 : 3]) + 2, cz + sz * (lz + dz + .6f), cwall);
                    n++;
                }
            Pitch(S, cx, cz, 2 * lx - 1, 2 * lz - 1);
            float hm = Mathf.Max(Mathf.Max(H[0], H[1]), Mathf.Max(H[2], H[3]));
            x.cols.Add(Col.AABB(cx - lx - dx - .6f, cz - lz - dz - .6f, cx + lx + dx + .6f, cz + lz + dz + .6f, hm + 4));
        }

        /// <summary>Çatı saçağı altında sahaya bakan yazı (tribün koltuk yazısı yerine).</summary>
        static void PitchSign(Ctx x, string t, Color bg, Color fg, float px, float y, float pz, float ry, float w, float h) =>
            Sign.Make(x.go, t, bg, fg, px, y, pz, ry, w, h, 0);

        static bool StadiumExtra(Ctx x, string key)
        {
            float cx = x.ax + x.A / 2, cz = x.az + x.A / 2; var S = x.S; var W = x.W;
            Color dk = Ct.Hex(0x2b2f36), wt = Ct.Hex(0xf4f4f4);
            switch (key)
            {
                case "xvalley":
                {
                    // The Valley · Charlton Athletic: kırmızı koltuklar; iki katlı yüksek Doğu ve Batı tribünleri, alçak tek katlı Jimmy Seed (güney) tribünü,
                    // Kuzey tribünü; beyaz çatılar, kırmızı-beyaz kaplama, sahaya bakan "CHARLTON" yazısı
                    Color rd = Ct.Hex(0xd4021d), rd2 = Ct.Hex(0xb00018), cl = Ct.Hex(0xe9e6e1), rf = Ct.Hex(0xf2f4f6);
                    float lx = 15.5f, lz = 11, dx = 5.5f, dz = 8, E = lx + dx + .6f, F = lz + dz + .6f;
                    float[] H = { 11, 7, 13, 13 };
                    RectStad(x, cx, cz, lx, lz, dx, dz, H, 6, rd, rd2, new[] { cl, cl, cl, cl }, rf, cl, new[] { true, true, false, false });
                    // güney köşeleri açık: Jimmy Seed tribünü yanlarda kısa beton basamaklar
                    foreach (int sx in new[] { -1, 1 })
                        for (int t = 0; t < 3; t++) BoxMM(S, cx + sx * lx, .25f, cz + lz + t * 2.2f, cx + sx * (lx + dx - t * 1.5f), 1.2f + t * 1.4f, cz + lz + (t + 1) * 2.2f, Ct.Hex(0xb9b5ad));
                    // Doğu ve Batı tribünlerinde orta kat ayrımı (iki kat görünümü) ve dış cephede kırmızı dikey şeritler
                    foreach (int sx in new[] { -1, 1 })
                    {
                        BoxMM(S, cx + sx * (lx + dx * .5f), 7, cz - lz, cx + sx * (lx + dx * .5f + .4f), 7.8f, cz + lz, cl);
                        for (float z = -lz + 1.5f; z <= lz - 1.5f; z += 3.2f) BoxMM(S, cx + sx * E, .25f, cz + z - .4f, cx + sx * (E + .12f), H[2] + 4, cz + z + .4f, rd);
                    }
                    for (float xx = -lx + 1.5f; xx <= lx - 1.5f; xx += 3.2f) BoxMM(S, cx + xx - .4f, .25f, cz - F - .12f, cx + xx + .4f, H[0] + 4, cz - F, rd);
                    // çatıdaki projektör şeritleri
                    foreach (int sx in new[] { -1, 1 }) BoxMM(S, cx + sx * (lx + dx * .25f + .5f), H[2] + 3.2f, cz - lz + 2, cx + sx * (lx + dx * .25f + 1.1f), H[2] + 3.6f, cz + lz - 2, Ct.Hex(0xfffbe8));
                    // tabelalar ve arma (batı ana tribün ana giriş, doğu cephesi sokağa)
                    Sign.Make(x.go, "THE VALLEY", Ct.Hex(0xd4021d), Color.white, cx - E - .2f, 12, cz, -Mathf.PI / 2, 14, 2, 0);
                    Sign.Make(x.go, "CHARLTON ATHLETIC", Ct.Hex(0xd4021d), Color.white, cx + E + .2f, 12, cz, Mathf.PI / 2, 18, 2, 0);
                    Sign.Make(x.go, "CHARLTON ATHLETIC FC", Color.white, Ct.Hex(0xd4021d), cx, 10, cz - F - .2f, Mathf.PI, 16, 1.6f, 0);
                    Sign.Make(x.go, "CAFC", Color.white, Ct.Hex(0xd4021d), cx - E - .22f, 12, cz - 10, -Mathf.PI / 2, 2.6f, 2.6f, 0);
                    Sign.Make(x.go, "CAFC", Color.white, Ct.Hex(0xd4021d), cx + E + .22f, 12, cz + 11, Mathf.PI / 2, 2.6f, 2.6f, 0);
                    // sahaya bakan yazılar (doğu tribünü koltuklarındaki "CHARLTON" yazısı yerine çatı altı bant)
                    PitchSign(x, "CHARLTON", rd, Color.white, cx + lx + dx * .25f - .05f, H[3] + 2.6f, cz, -Mathf.PI / 2, 12, 1.4f);
                    PitchSign(x, "ADDICKS", rd, Color.white, cx - lx - dx * .25f + .05f, H[2] + 2.6f, cz, Mathf.PI / 2, 10, 1.4f);
                    // ana girişte bilet gişeleri
                    foreach (float z in new[] { -6f, 0f, 6f }) { BoxMM(S, cx - E - .25f, .25f, cz + z - 1.4f, cx - E, 3, cz + z + 1.4f, dk); BoxMM(S, cx - E - .5f, 3, cz + z - 1.6f, cx - E, 3.25f, cz + z + 1.6f, wt); }
                    return true;
                }
                case "xbrisbane":
                {
                    // Brisbane Road · Leyton Orient: küçük, kırmızı koltuklu dört ayrı tribün; dört köşesinde apartman blokları (stadın simgesi),
                    // eski Doğu tribünü alçak, yeni Batı (ana) tribünü yüksek; köşelerdeki konutların balkonları sahaya bakar
                    Color rd = Ct.Hex(0xd9001b), rd2 = Ct.Hex(0xf2f2f2), wl = Ct.Hex(0x8f1d24), gy = Ct.Hex(0xc9ced3), rf = Ct.Hex(0xdfe3e7);
                    float lx = 14, lz = 9.5f, dx = 5, dz = 6, E = lx + dx + .6f, F = lz + dz + .6f;
                    float[] H = { 8, 8, 10, 6.5f };
                    RectStad(x, cx, cz, lx, lz, dx, dz, H, 5, rd, rd, new[] { gy, gy, wl, gy }, rf, gy, new[] { false, false, false, false });
                    // beyaz koltuk sırası (orta şerit)
                    for (int s = -1; s <= 1; s += 2)
                        BoxMM(S, cx - lx, .25f, cz + s * (lz + dz * .45f), cx + lx, .9f + 3 * H[s < 0 ? 0 : 1] / 5 + .02f, cz + s * (lz + dz * .6f), rd2);
                    // köşe apartmanları: tuğla/krem, pencereli (W), düz çatı, sahaya bakan balkon şeritleri
                    Color[] fl = { Ct.Hex(0xb5654a), Ct.Hex(0xd9cdb4), Ct.Hex(0xd9cdb4), Ct.Hex(0xb5654a) };
                    int n = 0;
                    foreach (int sz in new[] { -1, 1 })
                        foreach (int sx in new[] { -1, 1 })
                        {
                            float fh = 17 + (n % 2) * 3, xa = cx + sx * (lx - .2f), xb = cx + sx * E, za = cz + sz * (lz - .2f), zb = cz + sz * F;
                            BoxMM(W, xa, .25f, za, xb, fh, zb, fl[n]);
                            BoxMM(S, xa - sx * .2f, fh, za - sz * .2f, xb + sx * .2f, fh + .6f, zb + sz * .2f, dk);
                            // balkonlar yalnız tribün çatılarının üstünde (sahaya bakan iki yüz)
                            for (float y = 14; y < fh - 1.5f; y += 3)
                            {
                                BoxMM(S, xa, y, za, xa - sx * 1f, y + .15f, zb, Ct.Hex(0xe8e8e8));
                                BoxMM(S, xa - sx * .92f, y + .15f, za, xa - sx * 1f, y + 1.1f, zb, Ct.Hex(0x9aa3ab));
                                BoxMM(S, xa, y, za, xb, y + .15f, za - sz * 1f, Ct.Hex(0xe8e8e8));
                                BoxMM(S, xa, y + .15f, za - sz * .92f, xb, y + 1.1f, za - sz * 1f, Ct.Hex(0x9aa3ab));
                            }
                            BoxMM(S, xb - sx * 2.5f, fh + .6f, zb - sz * 2.5f, xb - sx * 4.5f, fh + 2.2f, zb - sz * 4.5f, gy);
                            x.cols.Add(Col.AABB(Mathf.Min(xa, xb), Mathf.Min(za, zb), Mathf.Max(xa, xb), Mathf.Max(za, zb), fh + 2.2f));
                            n++;
                        }
                    // Batı tribünü cephesi: kırmızı bant; çatı projektörleri
                    BoxMM(S, cx - E - .12f, 6, cz - lz, cx - E, 7.2f, cz + lz, rd);
                    foreach (int sx in new[] { -1, 1 }) BoxMM(S, cx + sx * (lx + dx * .25f + .5f), H[sx < 0 ? 2 : 3] + 3.2f, cz - lz + 2, cx + sx * (lx + dx * .25f + 1.1f), H[sx < 0 ? 2 : 3] + 3.6f, cz + lz - 2, Ct.Hex(0xfffbe8));
                    Sign.Make(x.go, "BRISBANE ROAD", Ct.Hex(0xd9001b), Color.white, cx - E - .2f, 9, cz, -Mathf.PI / 2, 13, 1.8f, 0);
                    Sign.Make(x.go, "LEYTON ORIENT FC", Color.white, Ct.Hex(0xd9001b), cx + E + .2f, 8, cz, Mathf.PI / 2, 13, 1.6f, 0);
                    Sign.Make(x.go, "LOFC", Ct.Hex(0xd9001b), Color.white, cx - E - .22f, 9, cz + 9, -Mathf.PI / 2, 2.4f, 2.4f, 0);
                    PitchSign(x, "ORIENT", rd, Color.white, cx - lx - dx * .25f + .05f, H[2] + 2.6f, cz, Mathf.PI / 2, 9, 1.3f);
                    PitchSign(x, "THE O's", rd, Color.white, cx + lx + dx * .25f - .05f, H[3] + 2.6f, cz, -Mathf.PI / 2, 7, 1.3f);
                    foreach (float z in new[] { -5f, 5f }) { BoxMM(S, cx - E - .25f, .25f, cz + z - 1.4f, cx - E, 3, cz + z + 1.4f, dk); BoxMM(S, cx - E - .5f, 3, cz + z - 1.6f, cx - E, 3.25f, cz + z + 1.6f, wt); }
                    return true;
                }
            }
            return false;
        }
    }
}
