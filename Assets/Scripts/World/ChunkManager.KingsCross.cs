using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity sürümüne özel King's Cross istasyonu (sehir.html'de yok; yalnız St Pancras ve Granary Square var).
    /// LNER · East Coast hattının (Tools/unity_patches.js, hat 14) terminali x=192 sokağındaki raylarda; bina iki bloğa yayılır:
    ///  (2,-8) "xkx0": ikiz kemerli tren hangarı (iki tonoz, 64 m), sarı tuğla güney cephe, saat kulesi, yarım daire Western Concourse
    ///          (ortada huni sütunlu diagrid çatı), kalkış panosu, Platform 9¾, St Pancras'a giden kapalı geçit
    ///  (3,-8) "xkx1": doğu bina sırası, hangarın doğu yarısında ada peron ve bekleyen iki tren (dekor)
    /// Gerçek perona (oyuncunun binebildiği) bake'teki ground istasyonunun merdiveninden çıkılır: hangarın içinde, rayların batısında.
    /// Güneydeki Piccadilly girişi (bake'te sabit, Leslie Green binası) King's Cross Square'de kalır; cephe onun kuzeyindedir.
    /// </summary>
    public partial class ChunkManager
    {
        public static readonly (int i, int j)[] KXBLK = { (2, -8), (3, -8) };
        const float KXW = 160, KXE = 224, KXS = -470.6f, KXN = -504, KXYS = 8, KXR = 16, KXK = .9f;   // hangar: batı/doğu x, güney/kuzey z, kemer başlangıcı, açıklık yarısı, basıklık
        const float WCX = 160, WCZ = -487.5f, WCR = 17;                                           // Western Concourse yarım dairesi (merkez hangarın batı duvarında)
        static readonly Color kxBrick = Ct.Hex(0xd2b57c), kxBrickD = Ct.Hex(0xb8975f), kxGlass = Ct.Hex(0x3e4d5a), kxSteel = Ct.Hex(0xe8ebec), kxRoof = Ct.Hex(0x5d666e),
            kxRoofGl = Ct.Hex(0xa9c3cc), kxRoofIn = Ct.Hex(0xe4e8ea), kxFloor = Ct.Hex(0xd8d2c4), kxWhite = Ct.Hex(0xf4f4f2), kxIron = Ct.Hex(0x2f3a36);

        /// <summary>RegisterExtras'tan: iki bloğu King's Cross yap (bloklar gerçekte park/sıradan; hat ve istasyon girişi burada).</summary>
        static void RegisterKingsCross()
        {
            foreach (var (i, j) in KXBLK)
            {
                var f = GetBlockInfo(i, j);
                if (f.kind == BlockKind.Water || f.kind == BlockKind.Out || f.kind == BlockKind.Landmark) { Debug.LogWarning($"[AsfaltSehir] King's Cross: blok {i},{j} uygun değil ({f.kind})"); return; }
            }
            LM[KXBLK[0]] = "xkx0"; LM[KXBLK[1]] = "xkx1";
            ExtraLabels.Add(new Landmarks.Label { name = "King's Cross", x = 192, z = -487 });
        }

        static float KxArc(float dx) => KXYS + KXK * Mathf.Sqrt(Mathf.Max(0, KXR * KXR - dx * dx));

        /// <summary>Çift yüzlü dörtgen (içi ve dışı ayrı renk).</summary>
        static void Quad2(Geo g, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color o, Color i) { g.QuadAuto(a, b, c, d, o); g.QuadAuto(d, c, b, a, i); }

        static bool KingsCross(Ctx x, string key)
        {
            if (key != "xkx0" && key != "xkx1") return false;
            // bina iki bloğa ve aradaki ray sokağına taşar; istasyon kesiklerini elle gözetiyoruz (çatılar kırpılmasın)
            var keep = Geo.Cuts; Geo.Cuts = null;
            try { if (key == "xkx0") KxWest(x); else KxEast(x); }
            finally { Geo.Cuts = keep; }
            return true;
        }

        static void KxCol(Ctx x, float x0, float z0, float x1, float z1, float h) =>
            x.cols.Add(Col.AABB(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1), h));

        static Material kxGlassMat;
        static Color GA(int h) { var c = Ct.Hex(h); c.a = .32f; return c; }

        static void KxWest(Ctx x)
        {
            var S = x.S; var W = x.W; var G = new Geo();   // G: yarı saydam camlar (concourse duvarı, kuzey perdeleri, geçit saçağı)
            try { KxWestBody(x, S, W, G); }
            finally
            {
                if (!kxGlassMat) kxGlassMat = new Material(Shader.Find("Sprites/Default"));
                G.ToObject("cam", x.go, kxGlassMat, false);
            }
        }

        static void KxWestBody(Ctx x, Geo S, Geo W, Geo G)
        {
            // ---- zemin: King's Cross Square (cephenin önü, ray sokağının güney ucu dahil) ve concourse döşemesi ----
            S.Box(173, .25f, -455.2f, 199, .31f, KXS + .7f, Ct.Hex(0xcfc6b4));
            S.Box(WCX - WCR - .5f, .296f, KXN - .4f, 185, .312f, KXS - .7f, kxFloor);
            for (float z = KXS - 3; z > KXN; z -= 4) S.Box(WCX - WCR, .313f, z - .06f, 185, .316f, z + .06f, Ct.Hex(0xc4bdae));

            // ---- tren hangarı: iki basık tonoz (batı x 160..192, doğu 192..224), içte beyaz kemer kirişleri ----
            foreach (float cx in new[] { KXW + KXR, KXE - KXR })
            {
                const int N = 16;
                for (int k = 0; k < N; k++)
                {
                    float a0 = Mathf.PI * k / N, a1 = Mathf.PI * (k + 1) / N;
                    float xa = cx - KXR * Mathf.Cos(a0), ya = KXYS + KXK * KXR * Mathf.Sin(a0), xb = cx - KXR * Mathf.Cos(a1), yb = KXYS + KXK * KXR * Mathf.Sin(a1);
                    var col = k >= 5 && k < 11 ? kxRoofGl : kxRoof;   // tepede cam şerit
                    Quad2(S, new Vector3(xa, ya, KXS), new Vector3(xb, yb, KXS), new Vector3(xb, yb, KXN), new Vector3(xa, ya, KXN), col, k >= 5 && k < 11 ? Ct.Hex(0xe6f0f3) : kxRoofIn);
                    // kemer kirişleri (içte, 4,25 m arayla)
                    float ri = .55f, xai = cx - (KXR - ri) * Mathf.Cos(a0), yai = KXYS + KXK * (KXR - ri) * Mathf.Sin(a0), xbi = cx - (KXR - ri) * Mathf.Cos(a1), ybi = KXYS + KXK * (KXR - ri) * Mathf.Sin(a1);
                    for (float z = KXS - 4.2f; z > KXN + 1; z -= 4.25f)
                        Quad2(S, new Vector3(xai, yai, z + .18f), new Vector3(xbi, ybi, z + .18f), new Vector3(xbi, ybi, z - .18f), new Vector3(xai, yai, z - .18f), kxWhite, kxWhite);
                }
                // kuzey ucu: kemerin üst kısmında camlı perde (trenler altından çıkar)
                for (float dx = -KXR + .5f; dx < KXR - .4f; dx += 1)
                {
                    float y0 = 7.2f, y1 = KxArc(Mathf.Abs(dx) + .5f) - .1f; if (y1 <= y0) continue;
                    Quad2(G, new Vector3(cx + dx, y0, KXN), new Vector3(cx + dx + 1, y0, KXN), new Vector3(cx + dx + 1, y1, KXN), new Vector3(cx + dx, y1, KXN), GA(0x8fb0bd), GA(0xb9d0d8));
                }
                S.Box(cx - KXR, 6.6f, KXN - .2f, cx + KXR, 7.2f, KXN + .2f, kxIron);
                for (float dx = -KXR + 2; dx < KXR - 1; dx += 2.5f) S.Box(cx + dx - .06f, 7.2f, KXN - .1f, cx + dx + .06f, KxArc(Mathf.Abs(dx)), KXN + .1f, kxIron);
            }
            // iki tonozun arasındaki oluk kirişi (orta sütun yok: raylar altında) ve iki yan kemer başlangıç kirişleri
            S.Box(191.4f, KXYS - 1.2f, KXN, 192.6f, KXYS + .3f, KXS, kxIron);
            // ---- batı cephe: concourse'a açılan dökme demir sütun dizisi, üstte tuğla batı sırası ----
            S.Box(KXW - 1.4f, KXYS - 1, KXN, KXW, KXYS + 7, KXS, kxBrick);
            S.Box(KXW - 1.5f, KXYS - 1.3f, KXN, KXW + .1f, KXYS - 1, KXS, kxBrickD);
            for (float z = KXS - 1.5f; z > KXN; z -= 5.6f) { S.Cyl(KXW - .7f, .3f, z, .38f, KXYS - 1.3f, .38f, kxIron, 8); S.Box(KXW - 1.1f, KXYS - 1.9f, z - .5f, KXW - .3f, KXYS - 1.3f, z + .5f, kxIron); KxCol(x, KXW - 1.1f, z - .4f, KXW - .3f, z + .4f, 7); }
            // ---- güney cephe: sarı tuğla, iki büyük yarım ay pencere, ortada saat kulesi ----
            float fz0 = KXS + .7f, fz1 = KXS - .7f;
            foreach (float cx in new[] { KXW + KXR, KXE - KXR })
            {
                for (float dx = -KXR - 1.5f; dx < KXR + 1.5f; dx += 1)
                {
                    float xm = cx + dx + .5f, top = KxArc(Mathf.Min(KXR - .01f, Mathf.Abs(dx + .5f))) + 1.4f; if (Mathf.Abs(dx + .5f) > KXR) top = KXYS + 2;
                    bool win = Mathf.Abs(dx + .5f) < 12.5f; float wy0 = 7.5f, wy1 = KxArc(Mathf.Abs(dx + .5f)) - 1.8f;
                    bool door = cx < 192 && xm > 175 && xm < 183;   // batı tonozun altında giriş (Piccadilly binasının doğusu)
                    if (!door) S.Box(cx + dx, .25f, fz1, cx + dx + 1, win ? wy0 : top, fz0, kxBrick);
                    else S.Box(cx + dx, 5, fz1, cx + dx + 1, win ? wy0 : top, fz0, kxBrick);
                    if (win && wy1 > wy0)
                    {
                        S.Box(cx + dx, wy0, fz1 + .35f, cx + dx + 1, wy1, fz0 - .35f, kxGlass);
                        if (Mathf.RoundToInt(dx) % 2 == 0) S.Box(cx + dx - .07f, wy0, fz0 - .4f, cx + dx + .07f, wy1, fz0 - .2f, kxWhite);
                        S.Box(cx + dx, wy1, fz1, cx + dx + 1, top, fz0, kxBrick);
                    }
                    else if (win) S.Box(cx + dx, wy0, fz1, cx + dx + 1, top, fz0, kxBrick);
                }
                // pencere kemerinin koyu tuğla çerçevesi ve yatay kayıtlar
                for (float dx = -12.5f; dx < 12.5f; dx += 1) { float yy = KxArc(Mathf.Abs(dx + .5f)) - 1.8f; S.Box(cx + dx, yy, fz0 - .05f, cx + dx + 1, yy + .6f, fz0 + .12f, kxBrickD); }
                foreach (float yy in new[] { 11f, 15f }) S.Box(cx - 12.5f, yy - .08f, fz0 - .4f, cx + 12.5f, yy + .08f, fz0 - .2f, kxWhite);
                S.Box(cx - 13, 7.3f, fz0 - .1f, cx + 13, 7.6f, fz0 + .15f, kxBrickD);
            }
            // giriş: üstte tabela ve saçak; giriş açıklığının iki yanı ve cephe çarpışmaları
            S.Box(174.6f, 4.8f, fz0, 183.4f, 5.1f, fz0 + 2.2f, kxIron);
            Sign.Make(x.go, "KING'S CROSS", Ct.Hex(0x1b2a4a), Color.white, 179, 6.3f, fz0 + .06f, 0, 8.2f, 1.1f, 0);
            KxCol(x, KXW - 2, fz1, 175, fz0, 20); KxCol(x, 183, fz1, KXE + 2, fz0, 20);
            // saat kulesi (iki tonozun arasında, rayların son duvarının üstünde)
            {
                float tx0 = 188.6f, tx1 = 195.4f, tz0 = KXS - 1.6f, tz1 = KXS + 1.5f;
                S.Box(tx0, .25f, tz0, tx1, 28, tz1, kxBrick);
                for (float yy = 6; yy < 28; yy += 5.5f) S.Box(tx0 - .15f, yy, tz0 - .15f, tx1 + .15f, yy + .35f, tz1 + .15f, kxBrickD);
                S.Box(tx0 - .4f, 28, tz0 - .4f, tx1 + .4f, 28.8f, tz1 + .4f, kxBrickD);
                foreach (float s in new[] { 1f, -1f })
                {
                    float fz = s > 0 ? tz1 + .02f : tz0 - .02f, fzz = s > 0 ? tz1 + .12f : tz0 - .12f;
                    S.Box(189.6f, 22.3f, Mathf.Min(fz, fzz), 194.4f, 27.1f, Mathf.Max(fz, fzz), kxWhite);
                    S.Box(191.85f, 24.6f, Mathf.Min(fzz, fzz + s * .08f), 192.15f, 26.6f, Mathf.Max(fzz, fzz + s * .08f), Ct.Hex(0x111111));
                    S.Box(192, 24.55f, Mathf.Min(fzz, fzz + s * .08f), 193.6f, 24.85f, Mathf.Max(fzz, fzz + s * .08f), Ct.Hex(0x111111));
                }
                S.Box(189.4f, 28.8f, tz0 + .4f, 194.6f, 31.5f, tz1 - .4f, kxBrick);
                for (float xx = 190; xx < 194.5f; xx += 1.5f) S.Box(xx, 29.3f, tz0 + .3f, xx + .8f, 31, tz1 - .3f, Ct.Hex(0x2b2f36));
                S.Cyl(192, 31.5f, KXS, 2.9f, 2.6f, 1.9f, kxRoof, 4, .05f);
                S.Cyl(192, 34, KXS, .1f, 2.2f, .1f, Ct.Hex(0xc9a227), 6);
            }
            // ---- rayların batı kenarında alçak korkuluk (perona yalnız merdivenle çıkılır; merdivenin girişi kuzey ucunda) ----
            Sign.Make(x.go, "Platforms 1 · 2  ↑ stairs", Ct.Hex(0x1b2a4a), Color.white, 180.2f, 3.4f, -497.2f, 0, 4.4f, .6f, 0);
            Sign.Make(x.go, "Platforms 1 · 2  ↑ stairs", Ct.Hex(0x1b2a4a), Color.white, 179, 6.3f, KXS - .75f, Mathf.PI, 6, .8f, 0);
            S.Box(185.1f, .25f, KXN, 185.3f, 1.2f, fz1, kxIron);
            KxCol(x, 185.1f, KXN, 185.5f, fz1, 1.2f);

            // ---- Western Concourse: yarım daire, cam çevre duvarı, huni sütundan yükselen diagrid çatı ----
            float H(float r) => 5 + 9 * Mathf.Pow(Mathf.Max(0, 1 - r / WCR), .8f);
            Vector3 PP(float r, float f, float dy = 0) => new Vector3(WCX - r * Mathf.Sin(f), H(r) + dy, WCZ + r * Mathf.Cos(f));
            {
                const int NR = 6, NA = 16;
                for (int a = 0; a < NA; a++)
                    for (int i = 0; i < NR; i++)
                    {
                        float r0 = WCR * i / NR, r1 = WCR * (i + 1) / NR, f0 = Mathf.PI * a / NA, f1 = Mathf.PI * (a + 1) / NA;
                        Quad2(S, PP(r0, f0), PP(r1, f0), PP(r1, f1), PP(r0, f1), Ct.Hex(0xe6e9e8), Ct.Hex(0xc3c9c8));
                        // diagrid: hücrenin iki köşegeni boyunca beyaz kiriş (çatının altında)
                        foreach (var (p, q) in new[] { (PP(r0, f0, -.25f), PP(r1, f1, -.25f)), (PP(r0, f1, -.25f), PP(r1, f0, -.25f)) })
                        {
                            var e = q - p; var nrm = new Vector3(-e.z, 0, e.x).normalized * .16f;
                            Quad2(S, p - nrm, q - nrm, q + nrm, p + nrm, kxWhite, kxWhite);
                        }
                    }
                // çatı kenarı bandı
                for (int a = 0; a < NA; a++) { var p = PP(WCR, Mathf.PI * a / NA); var q = PP(WCR, Mathf.PI * (a + 1) / NA); Quad2(S, p, q, q + Vector3.down * .7f, p + Vector3.down * .7f, kxWhite, kxWhite); }
                // huni sütun
                S.Cyl(WCX - 5.5f, .3f, WCZ, .9f, H(5.5f) - .5f, .9f, kxWhite, 16, 3.6f);
                KxCol(x, WCX - 6.5f, WCZ - 1, WCX - 4.5f, WCZ + 1, 6);
                // cam çevre duvarı (kapılar: güneybatı, batı, kuzeybatı)
                const int NG = 24; float[] doors = { .42f, Mathf.PI / 2, Mathf.PI - .42f };
                for (int k = 0; k < NG; k++)
                {
                    float f0 = Mathf.PI * k / NG, f1 = Mathf.PI * (k + 1) / NG, fm = (f0 + f1) / 2;
                    var p = new Vector3(WCX - WCR * Mathf.Sin(f0), 0, WCZ + WCR * Mathf.Cos(f0)); var q = new Vector3(WCX - WCR * Mathf.Sin(f1), 0, WCZ + WCR * Mathf.Cos(f1));
                    bool door = System.Array.Exists(doors, d => Mathf.Abs(d - fm) < .1f);
                    float yt = H(WCR) - .7f;
                    S.Box(p.x - .1f, .3f, p.z - .1f, p.x + .1f, yt, p.z + .1f, kxIron);
                    if (door)
                    {
                        Quad2(G, new Vector3(p.x, 3.4f, p.z), new Vector3(q.x, 3.4f, q.z), new Vector3(q.x, yt, q.z), new Vector3(p.x, yt, p.z), GA(0x9fc7d8), GA(0xb5d3df));
                        S.Box(Mathf.Min(p.x, q.x), 3.25f, Mathf.Min(p.z, q.z), Mathf.Max(p.x, q.x), 3.45f, Mathf.Max(p.z, q.z), kxIron);
                        continue;
                    }
                    Quad2(G, new Vector3(p.x, .3f, p.z), new Vector3(q.x, .3f, q.z), new Vector3(q.x, yt, q.z), new Vector3(p.x, yt, p.z), GA(0x9fc7d8), GA(0xb5d3df));
                    KxCol(x, p.x, p.z, q.x, q.z, 4);
                }
            }
            // ---- concourse içi: kalkış panosu, Platform 9¾, kafe ve gazete büfesi, banklar ----
            {
                float bz = -486, by = 5.4f, bx = 171;
                S.Box(bx - 8.4f, by - 3.6f, bz - .25f, bx + 8.4f, by + .9f, bz + .25f, Ct.Hex(0x111418));
                foreach (float xx in new[] { bx - 6, bx + 6 }) S.Box(xx - .06f, by + .9f, bz - .06f, xx + .06f, KxArc(Mathf.Abs(xx - (KXW + KXR))) - .6f, bz + .06f, kxIron);
                string[] rows = { "DEPARTURES", "10:30  Edinburgh             1", "10:35  Leeds                 2", "10:48  York                  1", "11:00  Newcastle             2", "11:06  Cambridge             1" };
                for (int s = 0; s < 2; s++)
                    for (int r = 0; r < rows.Length; r++)
                        Sign.Make(x.go, rows[r], Ct.Hex(0x111418), r == 0 ? Ct.Hex(0xffd24a) : Ct.Hex(0xffb000), bx, by + .4f - r * .7f, s == 0 ? bz + .27f : bz - .27f, s == 0 ? 0 : Mathf.PI, 15.6f, .62f, 0);
                // Platform 9¾: tuğla duvar parçası, tabela, duvara yarı girmiş bagaj arabası
                float px = 150, pz = KXS - 3.2f;
                S.Box(px - 3, .3f, pz - .5f, px + 3, 3.4f, pz + .3f, Ct.Hex(0x8a4a36));
                for (float yy = .8f; yy < 3.4f; yy += .5f) S.Box(px - 3.02f, yy, pz + .3f, px + 3.02f, yy + .05f, pz + .33f, Ct.Hex(0xb9b0a0));
                Sign.Make(x.go, "PLATFORM 9 ¾", Ct.Hex(0x1b2a4a), Color.white, px, 2.9f, pz + .36f, 0, 3.6f, .55f, 0);
                S.Box(px - .5f, .9f, pz + .3f, px + .5f, 1.0f, pz + 1.3f, kxIron); S.Box(px - .5f, .3f, pz + 1.2f, px - .42f, 1.6f, pz + 1.3f, kxIron); S.Box(px + .42f, .3f, pz + 1.2f, px + .5f, 1.6f, pz + 1.3f, kxIron);
                S.Box(px - .45f, 1f, pz + .3f, px + .45f, 1.55f, pz + 1.15f, Ct.Hex(0x6b3a22)); S.Box(px - .35f, 1.55f, pz + .3f, px + .35f, 1.9f, pz + .9f, Ct.Hex(0x3a2a1a));
                S.Box(px - .12f, 1.9f, pz + .5f, px + .12f, 2.3f, pz + .7f, Ct.Hex(0xf4f4f2));   // kafes (baykuş)
                KxCol(x, px - 3, pz - .5f, px + 3, pz + 1.3f, 3.4f);
                // büfeler
                foreach (var (kx, kz, t, c) in new[] { (166f, KXN + 4f, "COFFEE", Ct.Hex(0x2e5e4e)), (176f, KXN + 4f, "NEWS & BOOKS", Ct.Hex(0x7a1e2c)) })
                {
                    S.Box(kx - 3.2f, .3f, kz - 1.6f, kx + 3.2f, 2.9f, kz + 1.6f, c); S.Box(kx - 3.4f, 2.9f, kz - 1.8f, kx + 3.4f, 3.15f, kz + 1.8f, kxWhite);
                    S.Box(kx - 2.6f, 1.05f, kz + 1.6f, kx + 2.6f, 2.5f, kz + 1.65f, Ct.Hex(0xfff0c8));
                    Sign.Make(x.go, t, c, Color.white, kx, 3.6f, kz + 1.7f, 0, 5, .7f, 0);
                    KxCol(x, kx - 3.2f, kz - 1.6f, kx + 3.2f, kz + 1.6f, 3);
                }
                foreach (float bzz in new[] { -478f, -495f }) foreach (float bxx in new[] { 146f, 152f })
                    { S.Box(bxx - 1.2f, .55f, bzz - .3f, bxx + 1.2f, .65f, bzz + .3f, Ct.Hex(0x6b4a2e)); S.Box(bxx - 1.1f, .3f, bzz - .2f, bxx - .9f, .55f, bzz + .2f, kxIron); S.Box(bxx + .9f, .3f, bzz - .2f, bxx + 1.1f, .55f, bzz + .2f, kxIron); }
                // ışıklar
                for (float z = KXS - 6; z > KXN + 2; z -= 8) x.bulb.Box(178 - .3f, KXYS + 2.5f, z - .3f, 178 + .3f, KXYS + 2.8f, z + .3f, Ct.Hex(0xfff3d0));
            }
            // ---- St Pancras'a kapalı geçit: Pancras Road'un (x=128) üstünde cam saçak ----
            {
                float z0 = -484, z1 = -491, y0 = 6.2f;
                S.Box(113, y0, z0, WCX - WCR + .5f, y0 + .35f, z1, kxSteel);
                Quad2(G, new Vector3(113, y0 + .35f, z0), new Vector3(WCX - WCR + .5f, y0 + .35f, z0), new Vector3(WCX - WCR + .5f, y0 + 1.4f, (z0 + z1) / 2), new Vector3(113, y0 + 1.4f, (z0 + z1) / 2), GA(0x9fc7d8), GA(0xb5d3df));
                Quad2(G, new Vector3(113, y0 + 1.4f, (z0 + z1) / 2), new Vector3(WCX - WCR + .5f, y0 + 1.4f, (z0 + z1) / 2), new Vector3(WCX - WCR + .5f, y0 + .35f, z1), new Vector3(113, y0 + .35f, z1), GA(0x9fc7d8), GA(0xb5d3df));
                foreach (float px in new[] { 119.6f, 136.4f }) foreach (float pz in new[] { z0 - .4f, z1 + .4f })
                    { S.Box(px - .15f, 0, pz - .15f, px + .15f, y0, pz + .15f, kxIron); KxCol(x, px - .2f, pz - .2f, px + .2f, pz + .2f, y0); }
                Sign.Make(x.go, "St Pancras International ←", Ct.Hex(0x1b2a4a), Color.white, 128, y0 - .5f, z0 + .02f, 0, 6.5f, .7f, 0);
                Sign.Make(x.go, "King's Cross →", Ct.Hex(0x1b2a4a), Color.white, 128, y0 - .5f, z1 - .02f, Mathf.PI, 5, .7f, 0);
            }
        }

        static void KxEast(Ctx x)
        {
            var S = x.S; var W = x.W;
            S.Box(199, .25f, -455.2f, 249, .31f, KXS + .7f, Ct.Hex(0xcfc6b4));
            // doğu bina sırası (ofisler): pencereli sarı tuğla, düz çatı
            W.Box(KXE, .25f, KXN + .5f, KXE + 16, 14, KXS - .5f, kxBrick, S, Ct.Hex(0x6d6a64));
            S.Box(KXE - .2f, 14, KXN + .3f, KXE + 16.2f, 14.6f, KXS - .3f, kxBrickD);
            KxCol(x, KXE, KXN + .5f, KXE + 16, KXS - .5f, 14);
            // hangarın doğu yarısı: ada peron, iki hat, bekleyen iki tren (dekor; oyuncu girmez)
            S.Box(199.2f, .25f, KXN, KXE, .3f, KXS - .7f, Ct.Hex(0x857e73));
            float pz0 = KXS - 2.5f, pz1 = KXN + 1;
            S.Box(208.6f, .3f, pz1, 215.4f, 1.15f, pz0, Ct.Hex(0xb9b3a7));
            S.Box(208.6f, 1.15f, pz1, 208.95f, 1.17f, pz0, Ct.Hex(0xf2c200)); S.Box(215.05f, 1.15f, pz1, 215.4f, 1.17f, pz0, Ct.Hex(0xf2c200));
            for (float z = pz0 - 4; z > pz1 + 2; z -= 9) { S.Box(211.8f, 1.15f, z - .12f, 212.2f, 5, z + .12f, kxIron); S.Box(210.4f, 4, z - .05f, 213.6f, 4.9f, z + .05f, Ct.Hex(0x111418)); }
            Sign.Make(x.go, "Platforms 3 · 4", Ct.Hex(0x1b2a4a), Color.white, 212, 4.45f, pz0 - .1f, 0, 3, .7f, 0);
            foreach (float tx in new[] { 206.6f, 217.4f })
            {
                foreach (float o in new[] { -.72f, .72f }) S.Box(tx + o - .06f, .3f, KXN, tx + o + .06f, .45f, KXS - 2.8f, Ct.Hex(0x9aa0a8));
                for (float z = KXS - 3.2f; z > KXN; z -= .9f) S.Box(tx - 1.2f, .3f, z - .12f, tx + 1.2f, .36f, z + .12f, Ct.Hex(0x4e4238));
                S.Box(tx - 1.2f, .3f, KXS - 3.4f, tx + 1.2f, 1.4f, KXS - 2.8f, Ct.Hex(0xc8262c));
                // tren: beyaz gövde, koyu pencere bandı, kırmızı alt şerit, kuzeyde sivri burun
                float t0 = KXS - 5, t1 = KXN + 5, hw = 1.45f;
                S.Box(tx - hw, .7f, t1, tx + hw, 3.9f, t0, Ct.Hex(0xeef0f2));
                S.Box(tx - hw - .02f, 2.3f, t1 + .3f, tx + hw + .02f, 3.15f, t0 - .3f, Ct.Hex(0x23272c));
                S.Box(tx - hw - .03f, 1.0f, t1, tx + hw + .03f, 1.45f, t0, Ct.Hex(0xce0e2d));
                S.Box(tx - hw + .1f, 3.9f, t1 + .5f, tx + hw - .1f, 4.15f, t0 - .5f, Ct.Hex(0x9aa0a8));
                for (float z = t0 - 13.5f; z > t1 + 1; z -= 13.5f) S.Box(tx - hw - .04f, .8f, z - .12f, tx + hw + .04f, 3.8f, z + .12f, Ct.Hex(0x2b2f36));
                for (float z = t0 - 1.5f; z > t1; z -= 3.4f) S.Box(tx - 1.1f, .3f, z - .9f, tx + 1.1f, .75f, z + .9f, Ct.Hex(0x2b2f36));
                for (int k = 0; k < 4; k++) { float w2 = hw * (1 - k * .22f), zz = t1 - k * .9f; S.Box(tx - w2, .7f, zz - .9f, tx + w2, 3.6f - k * .55f, zz, Ct.Hex(0xeef0f2)); }
                S.Box(tx - 1, 2.6f, t1 - 1.5f, tx + 1, 3.0f, t1 - .5f, Ct.Hex(0x23272c));
                S.Box(tx - .9f, 1.0f, t1 - 3.5f, tx + .9f, 1.3f, t1 - 2.6f, Ct.Hex(0xce0e2d));
            }
            KxCol(x, 199.2f, KXN - .5f, KXE, KXS - .7f, 6);
        }
    }
}
