using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Yayalaştırılmış caddeler (Unity'ye özel; Net.PEDAVE — şimdilik Tooley Street, London Bridge'in nehir tarafı).
    /// Cadde koridoru (eksenden RW) taş döşemeyle kaplanır (araç yolu kalan ızgara kavşakları hariç), uçlara araç bariyeri
    /// (bollard) dizilir; boyunca nehre bakan banklar, kara tarafında saksılı ağaçlar ve gölgelikli bekleme yerleri
    /// (bank + çöp kutusu) konur. Yerler caddenin yay uzunluğuna göre sabit: hangi bloğun içine düşüyorsa o blok kurar.
    /// Rng tüketmez (JS bina yerleşimi aynı kalır).
    /// </summary>
    public partial class ChunkManager
    {
        static readonly Color cPromen = Ct.Hex(0xc9c0ad), cPromenB = Ct.Hex(0xb3a993), cBenchW = Ct.Hex(0x8a5a35), cMetal = Ct.Hex(0x2f3338),
            cPlanter = Ct.Hex(0x9a9286), cCanopy = Ct.Hex(0x6f8fa6), cBin = Ct.Hex(0x23402e), cBollard = Ct.Hex(0x26292e);

        static void PedAveLayer(Ctx x)
        {
            if (Net.PedK.Length == 0) return;
            int i = x.i, j = x.j; float bx = i * B, bz = j * B;
            // bu hücreye bir yaya caddesi değiyor mu
            bool any = false;
            for (int a = -1; a <= 1 && !any; a++) for (int b = -1; b <= 1 && !any; b++)
                {
                    var m = Net.AveIn(i + a, j + b); if (m == null) continue;
                    foreach (var g in m.Keys) if (g.ped) { any = true; break; }
                }
            if (!any) return;

            // ---- zemin: koridor taş döşeme (kaldırımdan 1 cm yüksek), ortada açık renkli şerit ----
            x.S.SlabPred(bx, bz, bx + B, bz + B, 0, .26f, cPromen,
                (px, pz) => Net.OnPedAve(px, pz, .3f) && !Net.OnOpenGrid(px, pz) && WetD(px, pz) >= 0, 0, null, 1, .5f);

            for (int k = 0; k < Net.AVE.Count; k++)
            {
                if (!Net.PedK[k]) continue;
                var A = Net.AVE[k];
                // orta şerit (desen): 2 m genişliğinde koyu taş bant
                for (float s = A.pedS0; s < A.pedS1; s += 2)
                {
                    var p = AvP(A, s + 1); if (!Mine(x, p.x, p.y) || Net.OnOpenGrid(p.x, p.y) || Wet(p.x, p.y)) continue;
                    x.S.OBox(p.x, p.y, 2.02f, 2f, Mathf.Atan2(-p.w, p.z), .26f, .265f, cPromenB);
                }
                // ---- uçlarda bollard dizisi: araç yolunun bittiği yerden 1 m içeride ----
                foreach (bool start in new[] { true, false })
                {
                    float s = start ? A.pedS0 : A.pedS1, ds = start ? .5f : -.5f;
                    for (int q = 0; q < 200 && Net.OnOpenGrid(AvP(A, s).x, AvP(A, s).y); q++) s += ds;
                    s += ds * 2;   // caddenin araç yoluna açılan kısmında da (Tooley doğu) yaya kısmının 1 m içi
                    var p = AvP(A, s); if (!Mine(x, p.x, p.y)) continue;
                    float nx = -p.w, nz = p.z;
                    for (float o = -RW + 1; o <= RW - 1 + .01f; o += 1.5f)
                    {
                        float qx = p.x + nx * o, qz = p.y + nz * o; if (Wet(qx, qz)) continue;
                        CylC(x.S, qx, .26f + .45f, qz, .12f, .9f, .12f, cBollard, 8);
                        CylC(x.S, qx, 1.17f, qz, .14f, .04f, .14f, Ct.Hex(0xc9a227), 8);   // sarı bant
                        x.cols.Add(Col.Circle(qx, qz, .15f, 1.2f));
                    }
                }
                // ---- banklar, ağaçlar, bekleme yerleri ----
                for (float s = A.pedS0 + 8; s < A.pedS1 - 8; s += 12)
                {
                    var p = AvP(A, s); float nx = -p.w, nz = p.z;
                    // nehir hangi tarafta
                    float side = WetD(p.x + nx * 25, p.y + nz * 25) < WetD(p.x - nx * 25, p.y - nz * 25) ? 1 : -1;
                    float ang = Mathf.Atan2(-p.w, p.z);
                    bool shelter = Mathf.Repeat(s - 8, 60) < 1;
                    // nehir tarafı: nehre bakan bank
                    { float qx = p.x + nx * side * 4.6f, qz = p.y + nz * side * 4.6f; if (Ok(x, qx, qz, 2)) Bench(x, qx, qz, ang, side * 1f, nx, nz); }
                    // kara tarafı: bekleme yeri ya da saksılı ağaç
                    float lx = p.x - nx * side * 4.2f, lz = p.y - nz * side * 4.2f;
                    if (!Ok(x, lx, lz, 3)) continue;
                    if (shelter) Shelter(x, lx, lz, ang, -side, nx, nz, p.z, p.w);
                    else
                    {
                        CylC(x.S, lx, .26f + .3f, lz, 1.1f, .6f, 1.1f, cPlanter, 12);
                        CylC(x.S, lx, .87f, lz, .95f, .04f, .95f, Ct.Hex(0x4a3b2a), 12);
                        x.T.Tree(lx, .87f, lz, 1.05f, cTrunk, cLeaf);
                        x.cols.Add(Col.Circle(lx, lz, 1.15f, .9f));
                    }
                }
            }
        }

        static Vector4 AvP(Net.Ave A, float s)
        {
            s = Mathf.Clamp(s, 0, A.len); var g = A.segs[0];
            foreach (var q in A.segs) if (s >= q.s0) g = q;
            float t = s - g.s0; return new Vector4(g.ax + g.dx * t, g.az + g.dz * t, g.dx, g.dz);
        }
        static bool Mine(Ctx x, float px, float pz) => Mathf.FloorToInt(px / B) == x.i && Mathf.FloorToInt(pz / B) == x.j;
        static bool Ok(Ctx x, float px, float pz, float wet) =>
            Mine(x, px, pz) && WetD(px, pz) > wet && !Net.OnOpenGrid(px, pz) && (Geo.Cuts == null || !Geo.CutPt(px, pz, 1.5f));

        /// <summary>Bank: oturak + sırtlık + iki ayak; (fx,fz)·face yönüne bakar (oturan kişi o yöne bakar).</summary>
        static void Bench(Ctx x, float cx, float cz, float ang, float face, float nx, float nz)
        {
            float fx = nx * face, fz = nz * face;
            x.S.OBox(cx, cz, 1.8f, .5f, ang, .26f + .42f, .26f + .48f, cBenchW);                                   // oturak
            x.S.OBox(cx - fx * .27f, cz - fz * .27f, 1.8f, .08f, ang, .26f + .55f, .26f + .95f, cBenchW);           // sırtlık
            foreach (float u in new[] { -.75f, .75f })
            {
                float ux = Mathf.Cos(ang) * u, uz = -Mathf.Sin(ang) * u;
                x.S.OBox(cx + ux, cz + uz, .08f, .55f, ang, .26f, .26f + .42f, cMetal);
                x.S.OBox(cx + ux - fx * .27f, cz + uz - fz * .27f, .08f, .08f, ang, .26f, .26f + .95f, cMetal);
            }
            x.cols.Add(Col.OBB(cx, cz, .9f, .3f, ang, .7f));
        }

        /// <summary>Gölgelikli bekleme yeri: 4 direk, hafif eğimli cam-mavi çatı, arka cam panel, altında bank ve çöp kutusu.</summary>
        static void Shelter(Ctx x, float cx, float cz, float ang, float face, float nx, float nz, float dx, float dz)
        {
            float fx = nx * face, fz = nz * face; const float W = 4.6f, D = 2f, H = 2.6f;
            foreach (float u in new[] { -W / 2 + .1f, W / 2 - .1f })
                foreach (float v in new[] { -D / 2 + .1f, D / 2 - .1f })
                {
                    float px = cx + dx * u + fx * v, pz = cz + dz * u + fz * v;
                    x.S.OBox(px, pz, .1f, .1f, ang, .26f, .26f + H, cMetal);
                    x.cols.Add(Col.Circle(px, pz, .1f, H));
                }
            x.S.OBox(cx, cz, W + .3f, D + .4f, ang, .26f + H, .26f + H + .1f, cCanopy);                           // çatı
            x.S.OBox(cx, cz, W + .4f, D + .5f, ang, .26f + H + .1f, .26f + H + .14f, cMetal);                     // çatı kenarı
            float bx = cx - fx * (D / 2 - .1f), bz = cz - fz * (D / 2 - .1f);
            x.S.OBox(bx, bz, W - .3f, .04f, ang, .26f + .3f, .26f + 2.1f, Ct.Hex(0x9fb8c8));                      // arka panel
            x.cols.Add(Col.OBB(bx, bz, W / 2, .1f, ang, 2.2f));
            Bench(x, cx - fx * .35f, cz - fz * .35f, ang, face, nx, nz);
            float tx = cx + dx * (W / 2 + .6f), tz = cz + dz * (W / 2 + .6f);
            CylC(x.S, tx, .26f + .45f, tz, .28f, .9f, .28f, cBin, 10);                                             // çöp kutusu
            x.cols.Add(Col.Circle(tx, tz, .3f, .9f));
        }
    }
}
