using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>Chelsea'nin organik avluları (Unity'ye özel): kıvrımlı sokakların arasında evlerin gerçekten çevirdiği boşluklar. Sınır ölçülmüş boşluğun
    /// kendisi: her biri ayrı biçimde. Evler ve sokaklar değişmez; evlerin arasındaki açıklıklar bahçe duvarıyla kapanır, girişler açık kalır. Kapatma: -eskiavlu.</summary>
    public partial class ChunkManager
    {
        /// <summary>sınır noktaları; duvar parçaları (x0,z0,x1,z1); girişler (x0,z0,x1,z1).</summary>
        static readonly (float[] p, float[] w, float[] g)[] ORG = {
            (new[] { -911.15f, 405.62f, -911.62f, 408.41f, -912.65f, 409.04f, -918.64f, 409.68f, -918.71f, 418.08f, -919.58f, 419.60f, -921.39f, 420.60f, -924.51f, 419.60f, -924.71f, 406.09f, -933.25f, 405.62f, -934.74f, 405.06f, -935.74f, 403.20f, -935.20f, 400.83f, -934.10f, 400.00f, -931.75f, 399.44f, -931.25f, 398.56f, -928.86f, 397.50f, -924.99f, 398.50f, -919.79f, 398.46f, -918.73f, 396.50f, -916.78f, 395.50f, -914.14f, 396.99f, -914.16f, 398.39f, -912.61f, 400.17f },
                new[] { -911.40f, 407.14f, -911.62f, 408.41f, -924.52f, 418.85f, -924.55f, 417.35f, -934.74f, 405.06f, -935.27f, 404.07f, -935.45f, 401.92f, -935.20f, 400.83f },
                new[] { -935.27f, 404.07f, -935.45f, 401.92f }),
            (new[] { -922.17f, 480.55f, -922.19f, 482.36f, -924.14f, 485.44f, -923.64f, 486.29f, -924.86f, 489.07f, -928.17f, 490.70f, -928.17f, 491.69f, -929.46f, 493.05f, -931.25f, 493.51f, -933.30f, 492.55f, -934.91f, 488.58f, -945.47f, 488.52f, -947.07f, 489.07f, -948.53f, 488.55f, -949.73f, 486.25f, -949.77f, 480.55f, -949.74f, 474.12f, -948.17f, 472.00f, -937.56f, 471.49f, -936.45f, 469.46f, -934.96f, 468.99f, -932.69f, 470.15f, -932.65f, 471.43f, -924.78f, 471.96f, -922.20f, 477.49f },
                new[] { -924.24f, 473.12f, -922.68f, 476.47f, -922.19f, 478.66f, -922.17f, 480.55f, -922.17f, 480.55f, -922.19f, 482.36f, -947.32f, 488.98f, -948.53f, 488.55f, -948.53f, 488.55f, -949.73f, 486.25f, -949.73f, 486.25f, -949.75f, 482.49f, -949.77f, 480.19f, -949.74f, 474.12f, -949.74f, 474.12f, -948.80f, 472.85f },
                new[] { -922.68f, 476.47f, -922.19f, 478.66f, -949.75f, 482.49f, -949.77f, 480.19f }),
            (new[] { -916.63f, 348.60f, -918.62f, 353.97f, -921.72f, 357.02f, -924.68f, 359.07f, -930.13f, 360.60f, -933.89f, 360.52f, -936.80f, 359.06f, -938.17f, 359.07f, -939.25f, 357.72f, -939.73f, 355.97f, -939.23f, 348.60f, -939.20f, 347.81f, -945.70f, 346.55f, -946.75f, 344.15f, -946.12f, 341.98f, -942.11f, 340.97f, -940.24f, 338.49f, -937.93f, 338.45f, -935.47f, 340.98f, -928.44f, 340.99f, -926.44f, 338.45f, -924.31f, 337.43f, -922.33f, 337.46f, -921.02f, 340.95f, -919.24f, 340.97f, -916.63f, 342.31f, -916.11f, 344.18f },
                new[] { -918.81f, 354.15f, -921.72f, 357.02f, -921.72f, 357.02f, -924.68f, 359.07f, -924.68f, 359.07f, -928.34f, 360.10f, -930.57f, 360.59f, -933.89f, 360.52f, -933.89f, 360.52f, -936.80f, 359.06f, -936.80f, 359.06f, -938.17f, 359.07f, -938.17f, 359.07f, -939.25f, 357.72f, -939.25f, 357.72f, -939.73f, 355.97f, -946.01f, 345.83f, -946.27f, 345.24f, -946.44f, 343.08f, -946.26f, 342.46f, -939.99f, 338.49f, -939.48f, 338.48f, -937.40f, 338.99f, -937.05f, 339.35f, -927.11f, 339.30f, -926.44f, 338.45f, -926.44f, 338.45f, -926.13f, 338.31f, -924.03f, 337.43f, -922.62f, 337.46f, -916.56f, 342.57f, -916.19f, 343.91f, -916.35f, 346.19f, -916.51f, 347.56f },
                new[] { -928.34f, 360.10f, -930.57f, 360.59f, -946.27f, 345.24f, -946.44f, 343.08f, -939.48f, 338.48f, -937.40f, 338.99f, -926.13f, 338.31f, -924.03f, 337.43f, -916.19f, 343.91f, -916.35f, 346.19f }),
            (new[] { -725.62f, 335.82f, -725.65f, 338.83f, -726.65f, 341.02f, -730.12f, 342.19f, -730.64f, 343.02f, -734.27f, 343.58f, -737.28f, 343.06f, -738.99f, 341.01f, -743.95f, 340.56f, -745.28f, 339.32f, -745.33f, 338.04f, -753.79f, 337.74f, -755.26f, 337.22f, -755.72f, 335.82f, -756.20f, 335.08f, -755.25f, 331.52f, -754.48f, 331.01f, -739.22f, 330.42f, -727.58f, 331.00f, -726.18f, 332.33f },
                new[] { -756.13f, 334.82f, -755.25f, 331.52f, -755.25f, 331.52f, -754.48f, 331.01f, -754.48f, 331.01f, -739.22f, 330.42f, -739.22f, 330.42f, -737.34f, 330.51f, -735.04f, 330.63f, -727.58f, 331.00f, -727.58f, 331.00f, -726.18f, 332.33f, -726.18f, 332.33f, -725.62f, 335.82f, -725.62f, 335.82f, -725.65f, 338.83f, -725.65f, 338.83f, -726.65f, 341.02f, -726.65f, 341.02f, -729.63f, 342.02f, -735.77f, 343.32f, -737.28f, 343.06f },
                new[] { -737.34f, 330.51f, -735.04f, 330.63f }),
            (new[] { -806.62f, 553.47f, -806.67f, 560.67f, -805.17f, 564.81f, -807.17f, 565.96f, -809.49f, 566.07f, -818.97f, 566.02f, -821.23f, 564.80f, -821.77f, 555.69f, -821.28f, 554.30f, -819.22f, 553.47f, -817.23f, 547.95f, -816.23f, 542.56f, -814.59f, 540.48f, -812.90f, 539.92f, -809.94f, 539.98f, -804.77f, 541.43f, -800.17f, 545.38f, -799.65f, 547.19f, -800.17f, 548.68f, -803.60f, 551.29f, -806.69f, 552.58f },
                new[] { -805.96f, 562.62f, -805.17f, 564.81f, -805.17f, 564.81f, -807.17f, 565.96f, -807.17f, 565.96f, -809.49f, 566.07f, -809.49f, 566.07f, -811.39f, 566.06f, -813.69f, 566.05f, -818.97f, 566.02f, -818.97f, 566.02f, -821.23f, 564.80f, -821.23f, 564.80f, -821.29f, 563.79f, -814.59f, 540.48f, -812.90f, 539.92f, -812.90f, 539.92f, -809.94f, 539.98f, -809.94f, 539.98f, -804.77f, 541.43f, -804.77f, 541.43f, -804.32f, 541.81f, -802.58f, 543.31f, -800.17f, 545.38f, -800.17f, 545.38f, -799.65f, 547.19f, -799.65f, 547.19f, -800.17f, 548.68f, -800.17f, 548.68f, -803.40f, 551.14f },
                new[] { -811.39f, 566.06f, -813.69f, 566.05f, -804.32f, 541.81f, -802.58f, 543.31f }),
            (new[] { -727.15f, 544.79f, -727.19f, 547.48f, -729.11f, 552.49f, -730.81f, 554.56f, -736.55f, 555.01f, -736.74f, 557.03f, -737.94f, 559.10f, -739.76f, 560.06f, -742.45f, 560.09f, -744.46f, 560.06f, -746.28f, 559.09f, -747.10f, 557.57f, -747.23f, 555.03f, -751.84f, 555.04f, -755.27f, 552.96f, -757.23f, 548.75f, -757.75f, 544.79f, -757.23f, 540.83f, -754.17f, 534.96f, -752.72f, 533.59f, -749.97f, 532.99f, -747.65f, 530.51f, -745.07f, 529.92f, -742.45f, 531.49f, -741.94f, 533.00f, -734.19f, 533.00f, -731.63f, 533.97f, -729.11f, 537.09f, -727.19f, 542.10f },
                new[] { -734.19f, 533.00f, -731.63f, 533.97f, -731.63f, 533.97f, -729.11f, 537.09f, -729.11f, 537.09f, -727.60f, 541.02f, -727.17f, 543.24f, -727.15f, 544.79f, -727.15f, 544.79f, -727.19f, 547.48f, -727.19f, 547.48f, -729.11f, 552.49f, -729.11f, 552.49f, -729.96f, 553.53f, -737.94f, 559.10f, -739.76f, 560.06f, -739.76f, 560.06f, -740.71f, 560.07f, -743.00f, 560.08f, -744.46f, 560.06f, -744.46f, 560.06f, -745.83f, 559.33f, -754.41f, 553.48f, -755.27f, 552.96f, -755.27f, 552.96f, -757.23f, 548.75f, -757.23f, 548.75f, -757.72f, 545.02f, -757.48f, 542.74f, -757.23f, 540.83f, -757.23f, 540.83f, -754.17f, 534.96f, -754.17f, 534.96f, -753.55f, 534.37f, -748.18f, 531.08f, -747.65f, 530.51f, -747.65f, 530.51f, -746.75f, 530.30f, -744.57f, 530.22f, -743.11f, 531.10f },
                new[] { -727.60f, 541.02f, -727.17f, 543.24f, -740.71f, 560.07f, -743.00f, 560.08f, -757.72f, 545.02f, -757.48f, 542.74f, -746.75f, 530.30f, -744.57f, 530.22f }),
            (new[] { -729.15f, 615.92f, -728.61f, 617.39f, -729.14f, 619.53f, -730.86f, 620.52f, -736.90f, 619.03f, -742.06f, 619.02f, -742.32f, 627.60f, -743.65f, 629.60f, -744.83f, 630.10f, -747.86f, 629.60f, -749.12f, 627.55f, -749.20f, 619.06f, -755.27f, 619.01f, -755.20f, 618.53f, -757.27f, 618.00f, -757.75f, 615.92f, -757.24f, 607.66f, -755.24f, 605.22f, -753.48f, 604.45f, -747.11f, 606.46f, -745.82f, 607.42f, -745.16f, 609.42f, -742.66f, 609.93f, -741.67f, 611.00f, -737.13f, 612.47f, -732.27f, 612.99f, -729.31f, 614.50f },
                new[] { -729.15f, 615.92f, -728.61f, 617.39f, -730.86f, 620.52f, -731.50f, 620.36f, -733.73f, 619.81f, -734.38f, 619.65f, -743.88f, 629.70f, -744.71f, 630.05f, -746.97f, 629.75f, -747.86f, 629.60f, -757.39f, 617.48f, -757.75f, 615.92f, -757.75f, 615.92f, -757.52f, 612.16f, -757.38f, 609.87f, -757.24f, 607.66f, -757.24f, 607.66f, -755.24f, 605.22f },
                new[] { -731.50f, 620.36f, -733.73f, 619.81f, -744.71f, 630.05f, -746.97f, 629.75f, -757.52f, 612.16f, -757.38f, 609.87f }) };
        static float OrgD(float[] P, float x, float z)
        {   // çokgene işaretli uzaklık, içeride eksi
            float d = 1e9f; bool inn = false; int n = P.Length; for (int k = 0, m = n - 2; k < n; m = k, k += 2)
            {
                float ax = P[m], az = P[m + 1], bx = P[k], bz = P[k + 1], ex = bx - ax, ez = bz - az, t = Mathf.Clamp01(((x - ax) * ex + (z - az) * ez) / (ex * ex + ez * ez)), px = x - ax - ex * t, pz = z - az - ez * t; d = Mathf.Min(d, px * px + pz * pz);
                if (az > z != bz > z && x < ex * (z - az) / ez + ax) inn = !inn;
            }
            d = Mathf.Sqrt(d); return inn ? -d : d;
        }
        static bool OrgNear(Ctx x, float[] P) { float bx = x.i * B, bz = x.j * B; for (int k = 0; k < P.Length; k += 2) if (P[k] > bx - 3 && P[k] < bx + B + 3 && P[k + 1] > bz - 3 && P[k + 1] < bz + B + 3) return true; return false; }
        static bool InOrg(float x, float z, float m) { if (CourtsOn) foreach (var o in ORG) if (Mathf.Abs(o.p[0] - x) < 45 && Mathf.Abs(o.p[1] - z) < 45 && OrgD(o.p, x, z) < m) return true; return false; }

        /// <summary>Avluya bakan arka yüzler avlu cephesi olur (gerçek pencere girintisi, kapı).</summary>
        static void OrgMark(Ctx x, List<Bld> L)
        {
            foreach (var o in ORG) if (OrgNear(x, o.p)) foreach (var b in L) foreach (var f in b.f) { if (f.kind != 2 || b.tower) continue; var m = f.F.P(f.len / 2, -1.2f); if (OrgD(o.p, m.x, m.y) < .4f) { b.ct = true; x.ct ??= new Court { i = x.i, j = x.j, q = Q_CHEL, kind = CT_ORG }; } }
        }
        static void OrgBuild(Ctx x, System.Func<Vector2, bool> mine, float X0, float Z0, float X1, float Z1)
        {
            if (!CourtsOn) return; float bx = x.i * B, bz = x.j * B; int no = -1;
            foreach (var o in ORG)
            {
                no++; if (!OrgNear(x, o.p)) continue; var P = o.p; float D(float a, float b) => OrgD(P, a, b); float h = Geo.TH(P[0], P[1], 1440), RG = 2.5f + .5f * h; var pave = no % 3 == 0 ? cYork : no % 3 == 1 ? Mul(cPave, .93f) : Ct.Hex(0xb9aa94);
                x.S.ZoneGround(bx, bz, (int)B, X0, Z0, X1, Z1, .3f, .05f, pave, (a, b) => -D(a, b), (a, b) => -D(a, b) - RG); x.S.ZoneGround(bx, bz, (int)B, X0, Z0, X1, Z1, .325f, .08f, Mul(cStone, .9f), (a, b) => -D(a, b) - RG, (a, b) => -D(a, b) - RG - .16f); x.S.ZoneGround(bx, bz, (int)B, X0, Z0, X1, Z1, .345f, .06f, cLawn, (a, b) => -D(a, b) - RG - .16f);
                for (int k = 0; k < o.w.Length; k += 4)
                {
                    var a = new Vector2(o.w[k], o.w[k + 1]); var b = new Vector2(o.w[k + 2], o.w[k + 3]); var m = (a + b) / 2; if (!mine(m)) continue; var e = b - a; float len = e.magnitude; e /= len; var F = new Fr(a.x, a.y, e.x, e.y, -e.y, e.x); bool hit = false;
                    for (float u = .2f; u < len && !hit; u += .4f) { var p = F.P(u, 0); if (StreetZone.Asphalt(p.x, p.y) < 2.4f) hit = true; } if (hit) continue; float H = 1.75f + .35f * h; var bc = Mt(Ct.Hex(WALLC[GEOR][(int)(h * 6.99f)]), FacGeo.BRICK);
                    foreach (float s in new[] { 1f, -1f }) { var G = new Fr(a.x + F.vx * -.12f * s, a.y + F.vz * -.12f * s, F.ux, F.uz, F.vx * s, F.vz * s); FW(facS, G, -.05f, len + .05f, 0, .25f, .25f + H, bc, h); }
                    FB(facS, F, -.08f, len + .08f, -.17f, .17f, .25f + H, .33f + H, Mt(Mul(cStone, .85f), FacGeo.STONE), h, 31); FB(facS, new Fr(b.x, b.y, -e.x, -e.y, e.y, -e.x), -.08f, len + .08f, -.17f, .17f, .25f + H, .33f + H, Mt(Mul(cStone, .85f), FacGeo.STONE), h, 1); x.cols.Add(F.Hit(-.05f, len + .05f, -.12f, .12f, H + .3f));
                }
                for (int k = 0; k < o.g.Length; k += 2) { var a = new Vector2(o.g[k], o.g[k + 1]); if (!mine(a)) continue; var F = new Fr(a.x, a.y, 1, 0, 0, 1); var s = Mul(cStone, .96f); F.Box(x.pr, -.2f, .2f, -.2f, .2f, .25f, 2.35f, s); F.Box(x.pr, -.27f, .27f, -.27f, .27f, 2.35f, 2.46f, s); F.Cyl(x.pr, 0, 0, 2.46f, .17f, .3f, s, 10, .5f); x.cols.Add(F.Hit(-.2f, .2f, -.2f, .2f, 2.6f)); }
                // ağaçlar çimde, banklar yol boyunca: yerler sınırın kendisinden
                float cx = 0, cz = 0; for (int k = 0; k < P.Length; k += 2) { cx += P[k]; cz += P[k + 1]; } cx /= P.Length / 2; cz /= P.Length / 2; bool Free(Vector2 p, float m) { foreach (var c in x.cols) if (c.Contains(p.x, p.y, m)) return false; return true; }
                int nt = 0; for (int k = 0; k < 24 && nt < 4; k++) { var p = new Vector2(cx + (Geo.TH(cx, k, 1441) - .5f) * 22, cz + (Geo.TH(cz, k, 1442) - .5f) * 22); if (D(p.x, p.y) > -RG - 1.3f || !Free(p, 3.4f)) continue; nt++; if (mine(p)) SolidTree(x, p.x, .33f, p.y, .7f + .3f * Geo.TH(p.x, p.y, 1443)); else x.cols.Add(Col.AABB(p.x - .01f, p.y - .01f, p.x + .01f, p.y + .01f, .01f)); }
                int nb = 0, nl = 0; for (int k = 0; k < P.Length; k += 2)
                {
                    int q = (k + 2) % P.Length; var m = new Vector2((P[k] + P[q]) / 2, (P[k + 1] + P[q + 1]) / 2); var n = new Vector2(cx - m.x, cz - m.y).normalized; var p = m; for (int s = 0; s < 40 && D(p.x, p.y) > -RG + .55f; s++) p += n * .15f; if (!mine(p) || D(p.x, p.y) > -RG + .6f || StreetZone.Asphalt(p.x, p.y) < 4) continue;
                    if (nl < 1 && k > 4 && Free(p, .5f)) { nl++; LampPost(x, new Vector3(p.x, .29f, p.y), true); continue; } if (nb < 3 && Free(p, 1.6f) && (k / 2) % 3 == 0) { nb++; Bench2(x, new Fr(p.x, p.y, -n.y, n.x, -n.x, -n.y)); }
                }
                for (float a = 0; a < 6.28f; a += .5f) { var p = new Vector2(cx, cz); var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); for (int s = 0; s < 120 && D(p.x, p.y) < -RG - .7f; s++) p += n * .15f; if (mine(p) && Geo.TH(p.x, p.y, 1444) < .45f && Free(p, .6f)) x.T.Bush(p.x, .52f, p.y, .45f, .35f, Geo.TH(p.x, p.y, 1445) < .5f ? Ct.Hex(0x4d7d3c) : Ct.Hex(0x5f8a48)); }
            }
        }
    }
}
