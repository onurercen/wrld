using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Waterloo terminali (Unity'ye özel; South Western Railway, hat 17, Tools/unity_patches.js). Hat z=768 sokağının üstünde
    /// viyadükle x=128'de biter; çevredeki bloklar dolu (kuzeyde Old Kent Road çapraz geçer, güneyde St George's göbeği, kuzeyde
    /// Underground girişleri). Terminal bu yüzden sokak koridorunun içine oturur, araçlar altından geçer:
    ///  • tren holü: peronların ve rayların üstünde ~92 m'lik dişli (ridge-and-furrow) cam çatı, kaldırım kenarındaki çelik kolonlar,
    ///    kafes makaslar, altında ışık şeritleri,
    ///  • baş bina: peronların bittiği yerde sokağın üstüne köprü gibi oturan Portland taşı bina (x 115–140, y 9,5'ten yukarı),
    ///    doğu cephesinde Victory Arch: büyük kemer, camlı yelpaze pencere, çift sütunlar, attika, WATERLOO STATION yazısı ve
    ///    tepesinde Britannia heykeli; perona bakan batı yüzünde kalkış panosu.
    /// Geometri (1,12) bloğuyla kurulur (hattın geçtiği sokak parçası o bloğun); istasyon kesikleri elle gözetilir (merdiven
    /// x 83–101, güney kaldırımı).
    /// </summary>
    public partial class ChunkManager
    {
        const float WZ = 768, WSX0 = 22, WSX1 = 115, WHX0 = 115, WHX1 = 140;
        static readonly Color cWStone = Ct.Hex(0xe4dac4), cWStone2 = Ct.Hex(0xcfc4ab), cWSteel = Ct.Hex(0x56636b), cWSteel2 = Ct.Hex(0x3e4950),
            cWBronze = Ct.Hex(0x6f5a3a), cWSlate = Ct.Hex(0x4c535a);
        static Material wlGlassMat;

        static void WaterlooTerminal(Ctx x)
        {
            if (x.i != 1 || x.j != 12) return;
            var keep = Geo.Cuts; Geo.Cuts = null;
            var G = new Geo();
            try { WlShed(x, G); WlHead(x, G); }
            finally
            {
                Geo.Cuts = keep;
                if (!wlGlassMat) wlGlassMat = new Material(Shader.Find("Sprites/Default"));
                G.ToObject("waterloo cam", x.go, wlGlassMat, false);
            }
        }

        // ---------- tren holü ----------
        static void WlShed(Ctx x, Geo G)
        {
            var S = x.S; const float ye = 16, yr = 18.4f, hw = 11.2f; const int NB = 4; float bw = 2 * hw / NB;
            // kolonlar: kaldırımın dış kenarında (z ±9,4), 12 m arayla; güney kaldırımındaki perona çıkış merdiveninden kaçınır
            for (float cx = 26; cx < WSX1 - 2; cx += 12)
                foreach (int sd in new[] { -1, 1 })
                {
                    if (sd > 0 && cx > 80 && cx < 104) continue;
                    float cz = WZ + sd * 9.4f;
                    S.Box(cx - .45f, .25f, cz - .45f, cx + .45f, 1.1f, cz + .45f, cWSteel2);
                    S.Cyl(cx, 1.1f, cz, .28f, ye - 1.1f, .28f, cWSteel, 8);
                    S.Box(cx - .35f, ye - .9f, cz - .35f, cx + .35f, ye - .5f, cz + .35f, cWSteel2);
                    // konsol (makasa uzanan eğik destek, basamaklı)
                    for (int q = 0; q < 4; q++) S.Box(cx - .1f, ye - 1.9f + q * .35f, cz - sd * (.3f + q * .35f) - .1f, cx + .1f, ye - 1.7f + q * .35f, cz - sd * (.3f + q * .35f) + .1f, cWSteel);
                    x.cols.Add(Col.Circle(cx, cz, .45f, ye));
                }
            // boyuna kirişler (saçak hizasında) ve enine kafes makaslar
            foreach (int sd in new[] { -1, 1 }) S.Box(WSX0, ye - .5f, WZ + sd * hw - .25f, WSX1, ye + .1f, WZ + sd * hw + .25f, cWSteel2);
            for (float cx = 26; cx < WSX1 - 2; cx += 6)
            {
                bool main = Mathf.Abs((cx - 26) % 12) < .1f;
                S.Box(cx - .12f, ye - .35f, WZ - hw, cx + .12f, ye - .1f, WZ + hw, cWSteel);
                if (!main) continue;
                for (int b = 0; b < NB; b++)
                {
                    float z0 = WZ - hw + b * bw, zm = z0 + bw / 2;
                    S.Box(cx - .1f, ye - .1f, zm - .08f, cx + .1f, yr, zm + .08f, cWSteel);
                    for (int q = 1; q < 4; q++)
                        foreach (int e in new[] { -1, 1 }) { float t = q / 4f, zz = zm + e * t * bw / 2, yy = yr - t * (yr - ye); S.Box(cx - .08f, ye - .1f, zz - .06f, cx + .08f, yy, zz + .06f, cWSteel); }
                }
            }
            // dişli cam çatı: her açıklıkta iki eğimli cam yüz, sırtta ve derede opak şerit
            for (int b = 0; b < NB; b++)
            {
                float z0 = WZ - hw + b * bw, zm = z0 + bw / 2, z1 = z0 + bw;
                Color g1 = GA(0x9fc0cc), g2 = GA(0xbdd4dc);
                Quad2(G, new Vector3(WSX0, ye, z0), new Vector3(WSX1, ye, z0), new Vector3(WSX1, yr, zm), new Vector3(WSX0, yr, zm), g1, g2);
                Quad2(G, new Vector3(WSX0, yr, zm), new Vector3(WSX1, yr, zm), new Vector3(WSX1, ye, z1), new Vector3(WSX0, ye, z1), g1, g2);
                S.Box(WSX0, yr - .05f, zm - .22f, WSX1, yr + .18f, zm + .22f, Ct.Hex(0x8a959c));
                S.Box(WSX0, ye - .1f, z0 - .2f, WSX1, ye + .08f, z0 + .2f, cWSteel2);
                // cam çıtaları: eğim boyunca, 3 m'de bir (basamaklı ince kutular)
                for (float cx = WSX0 + 1.5f; cx < WSX1; cx += 3)
                    for (int q = 0; q < 6; q++)
                        foreach (int e in new[] { -1, 1 }) { float t = (q + .5f) / 6, zz = zm + e * t * bw / 2, yy = yr - t * (yr - ye); S.Box(cx - .05f, yy - .06f, zz - bw / 12, cx + .05f, yy + .02f, zz + bw / 12, cWSteel); }
                // uçlarda alın camları (üçgen) ve batı ucunda saçak tahtası
                foreach (float ex in new[] { WSX0 })
                {
                    Quad2(G, new Vector3(ex, ye, z0), new Vector3(ex, ye, z1), new Vector3(ex, yr, zm), new Vector3(ex, yr, zm), g1, g2);
                    S.Box(ex - .15f, ye - 1.3f, z0, ex + .15f, ye, z1, Ct.Hex(0xe9e4d6));
                    for (int q = 0; q < 5; q++) { float zz = z0 + (q + .5f) * bw / 5; S.Box(ex - .16f, ye - 1.55f, zz - .22f, ex + .16f, ye - 1.3f, zz + .22f, Ct.Hex(0xe9e4d6)); }
                }
                // ışık şeridi (gece parlar)
                x.bulb.Box(WSX0 + 2, ye - .55f, zm - .08f, WSX1 - 2, ye - .45f, zm + .08f, Ct.Hex(0xfff1d0));
            }
        }

        // ---------- baş bina ve Victory Arch ----------
        static void WlHead(Ctx x, Geo G)
        {
            var S = x.S; var W = x.W; const float yb = 9.5f, yt = 24, hz = 10;
            // taşıyıcı kolonlar: kaldırım köşelerinde (yaya geçitlerinin dışında)
            foreach (float cx in new[] { 115.2f, 139.6f })
                foreach (int sd in new[] { -1, 1 })
                {
                    float cz = WZ + sd * 9.1f;
                    S.Box(cx - .7f, .25f, cz - .7f, cx + .7f, yb, cz + .7f, cWStone2);
                    S.Box(cx - .85f, .25f, cz - .85f, cx + .85f, 1.2f, cz + .85f, cWStone);
                    S.Box(cx - .85f, yb - .8f, cz - .85f, cx + .85f, yb, cz + .85f, cWStone);
                    x.cols.Add(Col.AABB(cx - .85f, cz - .85f, cx + .85f, cz + .85f, yb));
                }
            // gövde: alt yüzü koyu taş bant, pencereli taş kütle, korniş ve mansard çatı
            S.Box(WHX0, yb - .6f, WZ - hz, WHX1, yb, WZ + hz, Ct.Hex(0x9e937c));
            W.Box(WHX0, yb, WZ - hz, WHX1, yt, WZ + hz, cWStone, S, cWSlate);
            foreach (float yy in new[] { yb + 4.6f, yt - .6f }) S.Box(WHX0 - .25f, yy, WZ - hz - .25f, WHX1 + .25f, yy + .6f, WZ + hz + .25f, cWStone2);
            S.Gable((WHX0 + WHX1) / 2, WZ, WHX1 - WHX0, 2 * hz, 0, yt, yt + 4.5f, cWSlate, cWStone);
            // köşe kuleleri (kubbeli küçük pavyonlar)
            foreach (float cx in new[] { WHX0 + 2.2f, WHX1 - 2.2f })
                foreach (int sd in new[] { -1, 1 })
                {
                    float cz = WZ + sd * (hz - 2.2f);
                    S.Box(cx - 2.4f, yt, cz - 2.4f, cx + 2.4f, yt + 3.2f, cz + 2.4f, cWStone);
                    S.Cyl(cx, yt + 3.2f, cz, 2.1f, 2.4f, 2.1f, cWSlate, 8, .35f);
                    S.Cyl(cx, yt + 5.6f, cz, .18f, 1.4f, .18f, cWBronze, 6);
                }
            // ---- doğu cephesi: Victory Arch ----
            float fx = WHX1, ac = WZ, ay = yb + 6.8f, r0 = 5, r1 = 6.3f;
            S.Box(fx, yb, ac - 8.2f, fx + 1.3f, yt + 3.5f, ac + 8.2f, cWStone);                     // öne çıkan orta pavyon
            for (float yy = yb + .8f; yy < yb + 6; yy += 1.1f) S.Box(fx + 1.3f, yy, ac - 8.2f, fx + 1.45f, yy + .12f, ac + 8.2f, cWStone2);   // rustik bantlar
            // kemer açıklığı: dikdörtgen alt kısım + yarım daire yelpaze, koyu cam ve kayıtlar
            float px = fx + 1.32f;
            Color dg = Ct.Hex(0x1f2a33), mul = Ct.Hex(0xd8cfba);
            S.QuadAuto(new Vector3(px, yb, ac + r0), new Vector3(px, yb, ac - r0), new Vector3(px, ay, ac - r0), new Vector3(px, ay, ac + r0), dg);
            const int AS = 16;
            for (int k = 0; k < AS; k++)
            {
                float a0 = k * Mathf.PI / AS, a1 = (k + 1) * Mathf.PI / AS;
                Vector3 P(float a, float r, float dx = 0) => new Vector3(px + dx, ay + r * Mathf.Sin(a), ac + r * Mathf.Cos(a));
                S.QuadAuto(P(a0, 0), P(a1, r0), P(a0, r0), P(a0, r0), dg);
                // kemer taşı halkası (öne taşar), kilit taşı daha büyük
                float rr = k == AS / 2 || k == AS / 2 - 1 ? r1 + .5f : r1;
                S.QuadAuto(P(a0, r0, .2f), P(a1, r0, .2f), P(a1, rr, .2f), P(a0, rr, .2f), k % 2 == 0 ? cWStone2 : cWStone);
                if (k % 2 == 0) S.QuadAuto(P(a0, .4f, .05f), P(a0 + .02f, .4f, .05f), P(a0 + .02f, r0, .05f), P(a0, r0, .05f), mul);
            }
            for (float zz = ac - r0 + 1.25f; zz < ac + r0 - .5f; zz += 2.5f) S.Box(px, yb, zz - .08f, px + .06f, ay, zz + .08f, mul);
            S.Box(px, ay - .1f, ac - r0, px + .06f, ay + .1f, ac + r0, mul);
            // çift sütunlar, saçaklık, attika ve yazı
            foreach (int sd in new[] { -1, 1 })
                foreach (float dz in new[] { 6.9f, 7.8f })
                {
                    float cz = ac + sd * dz;
                    S.Box(fx + 1.3f, yb, cz - .55f, fx + 2.4f, yb + 1.2f, cz + .55f, cWStone2);
                    S.Cyl(fx + 1.85f, yb + 1.2f, cz, .42f, 9.2f, .42f, cWStone, 10);
                    S.Box(fx + 1.3f, yb + 10.4f, cz - .55f, fx + 2.4f, yb + 10.9f, cz + .55f, cWStone2);
                }
            S.Box(fx + 1.3f, yb + 10.9f, ac - 8.4f, fx + 2.6f, yb + 12.1f, ac + 8.4f, cWStone2);
            S.Box(fx + 1.3f, yb + 12.1f, ac - 7.6f, fx + 2.1f, yt + 3.5f, ac + 7.6f, cWStone);
            Sign.Make(x.go, "WATERLOO STATION", cWStone, Ct.Hex(0x2a2620), fx + 2.13f, yb + 14, ac, Mathf.PI / 2, 12, 1.5f, 0);
            Sign.Make(x.go, "1914 · VICTORY ARCH · 1918", cWStone, Ct.Hex(0x4a4236), fx + 2.13f, yb + 12.7f, ac, Mathf.PI / 2, 8, .55f, 0);
            // Britannia: kaide, oturan figür, kalkan ve mızrak
            float bx = fx + 1.2f, by = yt + 3.5f;
            S.Box(bx - 1.2f, by, ac - 1.8f, bx + 1.2f, by + 1.4f, ac + 1.8f, cWStone2);
            S.Box(bx - .8f, by + 1.4f, ac - 1.1f, bx + .8f, by + 2.2f, ac + 1.1f, cWBronze);
            S.Cyl(bx, by + 2.2f, ac, .55f, 1.6f, .45f, cWBronze, 8, .7f);
            S.Ball(bx, by + 4.1f, ac, .32f, cWBronze);
            S.Cyl(bx, by + 4.25f, ac, .3f, .35f, .3f, cWBronze, 6, .6f);
            S.Box(bx - .05f, by + 1.6f, ac + .9f, bx + .25f, by + 3.2f, ac + 1.6f, cWBronze);
            S.Cyl(bx, by + 1.4f, ac - 1.1f, .06f, 4.2f, .06f, cWBronze, 4);
            // ---- batı yüzü (perona bakan): kalkış panosu ----
            S.Box(WHX0 - .3f, yb + 3.2f, WZ - 5.2f, WHX0, yb + 5.6f, WZ + 5.2f, Ct.Hex(0x15181c));
            Sign.Make(x.go, "DEPARTURES · CLAPHAM JUNCTION · VAUXHALL", Ct.Hex(0x15181c), Ct.Hex(0xffb300), WHX0 - .32f, yb + 4.4f, WZ, -Mathf.PI / 2, 10, 1.1f, 0);
        }
    }
}
