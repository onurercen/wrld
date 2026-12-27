using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Sokak yaşamının yerleri (Unity'ye özel). Blok kurulurken insanların bir işi olduğu noktalar (Spot) ve o işin eşyası birlikte konur:
    /// dükkânın türüne göre önündeki mal, kafe masası, pazar tezgâhı, cepteki yol çalışması, nakliye kamyonu… Kişileri Vehicles/Life.cs saate göre doldurur.
    /// Yerler Geo.TH ile konumdan türer; blok Rng'si tüketilmez. Yürüyüş çizgisi (bordürden 1,5 m) boş kalır.
    /// </summary>
    public enum Act { Stand, Sit, Phone, Drink, Talk, Photo, Work, Busk, Ground, Pigeons }
    public struct Spot { public float x, y, z, face, h0, h1, p; public string role; public Act act; }

    public partial class ChunkManager
    {
        /// <summary>Test sayaçları.</summary>
        public static int GoodsN, SceneN;

        static float YawOf(Vector2 n) => Mathf.Atan2(n.x, n.y);
        static void AddSpot(Ctx x, Fr F, float u, float v, float y, Vector2 n, string role, Act act, float h0, float h1, float p)
        {
            var q = F.P(u, v); if (Geo.Cuts != null && Geo.CutPt(q.x, q.y, .8f)) return;
            x.spots.Add(new Spot { x = q.x, y = y, z = q.y, face = YawOf(n), role = role, act = act, h0 = h0, h1 = h1, p = p });
        }
        /// <summary>Dikdörtgen boş mu: konmuş eşya, istasyon kesiği ve suyla çakışmıyor.</summary>
        static bool Vacant(Ctx x, Fr F, float u0, float u1, float v0, float v1)
        {
            var h = F.Hit(u0, u1, v0, v1, 1); float r = Mathf.Max(u1 - u0, v1 - v0) / 2;
            if (Geo.Cuts != null && Geo.CutPt(h.cx, h.cz, r + .5f)) return false; if (mkWater && WetD(h.cx, h.cz) < r + 1) return false;
            foreach (var s in Traffic.StopPts()) if (Hypot(s.x - h.cx, s.y - h.cz) < 5) return false;
            foreach (var c in x.cols) if (Hypot(c.cx - h.cx, c.cz - h.cz) < c.hw + c.hd + r + 1 && Col.ObbHit(c, h, .03f)) return false;
            return true;
        }

        // =====================================================================
        //  küçük üreticiler
        // =====================================================================
        static void Crate(Geo g, Fr F, float u, float v, float y, Color fruit, int seed)
        {   // eğik meyve kasası: tahta kenar, içinde toplar
            F.Box(g, u - .24f, u + .24f, v - .16f, v + .16f, y, y + .14f, pWood); F.Box(g, u - .22f, u + .22f, v - .14f, v + .14f, y + .1f, y + .15f, Mul2(fruit, .7f));
            for (int a = 0; a < 4; a++) for (int b = 0; b < 2; b++) { var p = F.P(u - .165f + a * .11f, v - .065f + b * .13f); float k = .85f + .3f * Geo.TH(p.x, p.y, seed + a); g.Tube(p.x, y + .13f, p.y, .055f, .07f, Mul2(fruit, k), 6, .55f); }
        }
        static readonly int[] FRUIT = { 0xc9382c, 0xe28a1e, 0x7fae3a, 0xe3c52e, 0x7a2f55, 0x4f8a3a, 0xd9643a, 0x8a5a34 }, BLOOM = { 0xd84a6a, 0xe9c23a, 0xf0ece4, 0x8a5ab0, 0xe07a3a, 0xc92f3a };
        static void Bucket(Geo g, Fr F, float u, float v, float y, int col)
        {
            F.Cyl(g, u, v, y, .13f, .28f, Hx(0x5a6166, .6f), 8, 1.2f); F.Cyl(g, u, v, y + .26f, .14f, .2f, Hx(0x3f6b34), 7, 1.35f);
            for (int k = 0; k < 6; k++) { float a = k * 1.05f; F.Cyl(g, u + Mathf.Cos(a) * .11f, v + Mathf.Sin(a) * .11f, y + .43f + .05f * (k % 2), .06f, .07f, Hx(BLOOM[col % BLOOM.Length]), 6, .5f); }
        }
        static void BistroTable(Ctx x, Fr F, float u, float v, bool drinks)
        {   // yuvarlak mermer masa ve iki sandalye (u ekseninde karşılıklı)
            var g = x.pd; F.Cyl(g, u, v, .25f, .2f, .03f, pBlack, 10); F.Cyl(g, u, v, .28f, .03f, .68f, pBlack, 6); F.Cyl(g, u, v, .95f, .31f, .035f, Hx(0xdad7ce, .5f), 14);
            foreach (int s in new[] { -1, 1 })
            {
                float c = u + s * .66f; F.Box(g, c - .2f, c + .2f, v - .2f, v + .2f, .69f, .725f, pWood); foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) F.Box(g, c + a * .17f - .015f, c + a * .17f + .015f, v + b * .17f - .015f, v + b * .17f + .015f, .25f, a == s ? 1.15f : .69f, pBlack);
                F.Box(g, c + s * .17f - .015f, c + s * .17f + .015f, v - .18f, v + .18f, .95f, 1.14f, pWood);
                if (drinks) { F.Cyl(g, u + s * .14f, v + s * .07f, .985f, .05f, .008f, pWhite, 8); F.Cyl(g, u + s * .14f, v + s * .07f, .99f, .03f, .06f, pWhite, 8, 1.25f); }
                AddSpot(x, F, c, v, -.08f, F.N(true, -s), "any", Act.Sit, 8, 21, .5f);
            }
            x.cols.Add(F.Hit(u - .33f, u + .33f, v - .33f, v + .33f, .98f));
        }
        static void Hanging(Geo g, Fr F, float u, float v, float y, int seed)
        {   // asma çiçek sepeti
            F.Box(g, u - .012f, u + .012f, v, 0, y + .55f, y + .58f, pBlack); F.Box(g, u - .008f, u + .008f, v - .008f, v + .008f, y + .2f, y + .56f, pBlack); F.Cyl(g, u, v, y - .1f, .1f, .2f, Hx(0x4a3a28), 8, 2f); F.Cyl(g, u, v, y + .08f, .26f, .16f, Hx(0x47763a), 9, .7f);
            for (int k = 0; k < 7; k++) { float a = k * .9f; F.Cyl(g, u + Mathf.Cos(a) * .21f, v + Mathf.Sin(a) * .21f, y + .02f + .05f * (k % 3), .055f, .07f, Hx(BLOOM[(seed + k % 2) % BLOOM.Length]), 5, .5f); }
        }
        static void Carton(Geo g, Fr F, float u, float v, float y, float s) { F.Box(g, u - s, u + s, v - s * .8f, v + s * .8f, y, y + s * 1.3f, Hx(0xb08a5a)); F.Box(g, u - .03f, u + .03f, v - s * .81f, v + s * .81f, y, y + s * 1.31f, Hx(0xcdb48a, .6f)); }

        /// <summary>Gerçek boyda bisiklet: F.o orta, u ekseni ileri. rider: gidon yüksekliği 1,02, sele 1,0.</summary>
        static void BikeFull(Geo g, Fr F, Color c, bool wheels = true)
        {
            if (wheels) foreach (float u in new[] { -.52f, .52f }) WheelRing(g, F, u);
            void Rod(Vector3 a, Vector3 b, float r, Color k) { var d = (b - a).normalized; var s = new Vector3(F.vx, 0, F.vz) * r; var t = Vector3.Cross(d, s).normalized * r; for (int q = 0; q < 4; q++) { var o0 = q == 0 ? s : q == 1 ? t : q == 2 ? -s : -t; var o1 = q == 0 ? t : q == 1 ? -s : q == 2 ? -t : s; var n = o0 + o1; if (Vector3.Dot(Vector3.Cross(b + o0 - a - o0, b + o1 - a - o0), n) > 0) g.QuadAuto(a + o0, b + o0, b + o1, a + o1, k); else g.QuadAuto(a + o1, b + o1, b + o0, a + o0, k); } }
            Vector3 P(float u, float y) => F.P3(u, 0, y); Vector3 bb = P(-.08f, .3f), seat = P(-.24f, .82f), hd = P(.36f, .8f), rw = P(-.52f, .33f), fw = P(.52f, .33f);
            Rod(bb, seat, .018f, c); Rod(bb, hd, .02f, c); Rod(seat, hd, .018f, c); Rod(rw, bb, .014f, c); Rod(rw, seat, .012f, c); Rod(hd, fw, .016f, c); Rod(seat, P(-.27f, .95f), .013f, pSteel); Rod(hd, P(.34f, 1.02f), .014f, pBlack);
            F.Box(g, -.4f, -.15f, -.06f, .06f, .95f, 1f, pBlack); F.Box(g, .33f, .37f, -.27f, .27f, 1.01f, 1.045f, pBlack); F.Cyl(g, -.08f, 0, .29f, .07f, .03f, pSteel, 8);
        }
        static void WheelRing(Geo g, Fr F, float u)
        {
            var o = F.P3(u, 0, .33f); var e = new Vector3(F.ux, 0, F.uz); var n = new Vector3(F.vx, 0, F.vz);
            for (int k = 0; k < 14; k++)
            {
                float a = k * Mathf.PI / 7, b = a + Mathf.PI / 7; Vector3 Q(float t, float r, float s) => o + (e * Mathf.Cos(t) + Vector3.up * Mathf.Sin(t)) * r + n * s;
                foreach (int s in new[] { -1, 1 }) { Vector3 p = Q(a, .285f, s * .018f), q = Q(b, .285f, s * .018f), r = Q(b, .33f, s * .012f), t = Q(a, .33f, s * .012f); if (Vector3.Dot(Vector3.Cross(q - p, r - p), n * s) > 0) g.QuadAuto(p, q, r, t, pTyre); else g.QuadAuto(t, r, q, p, pTyre); }
                if (k % 2 == 0) foreach (int s in new[] { -1, 1 }) { Vector3 p = Q(a, .02f, s * .003f), q = Q(a + .02f, .285f, s * .003f), r = Q(a - .02f, .285f, s * .003f); if (Vector3.Dot(Vector3.Cross(q - p, r - p), n * s) > 0) g.Tri(p, q, r, pSteel); else g.Tri(p, r, q, pSteel); }
            }
        }

        // =====================================================================
        //  dükkân önleri: adın söylediği mal
        // =====================================================================
        static readonly string[] PUBN = { "The Crown Tavern", "The Old Ferryman", "The Brass Heron", "The Lamb & Lantern", "The Two Bridges" };
        static string lastShop;
        static string ShopName(float h) { int k = (int)(h * SHOPN.Length); if (SHOPN[k] == lastShop) k = (k + 7) % SHOPN.Length; return lastShop = SHOPN[k]; }

        /// <summary>Vitrin önü (F: dükkân çerçevesi, v = 0 duvar, −v yol). du kapının ortası. En fazla 1,1 m öne çıkar.</summary>
        static void ShopGoods(Ctx x, Fr F, float w, float du, string name, int seed)
        {
            float H(int k) => Geo.TH(F.ox, F.oz, 900 + seed * 11 + k); var g = x.pd; const float V = -.38f; var road = F.N(false, -1);
            bool left = du > w / 2; float a = left ? .3f : du + .7f, b = left ? du - .7f : w - .3f; if (b - a < .9f) return;   // kapının geniş yanı
            float len = b - a; bool Is(string s) => name.Contains(s);
            bool Room(float u0, float u1, float d) => Vacant(x, F, u0, u1, V - d, V);
            void Hit(float u0, float u1, float d, float h) { x.cols.Add(F.Hit(u0, u1, V - d, V, h)); GoodsN++; }
            void Queue(int n, float h0, float h1, float p) { for (int k = 0; k < n; k++) AddSpot(x, F, du + (left ? -1 : 1) * (.2f + k * .75f), -.78f, .25f, k == 0 ? F.N(false, 1) : F.N(true, left ? 1 : -1), "any", k % 3 == 1 ? Act.Phone : Act.Stand, h0, h1, p); }
            if (Is("Café") || Is("Coffee") || Is("Bread") || Is("Deli") || Is("Pizza"))
            {
                int n = Mathf.Min(2, (int)(len / 1.95f)); for (int k = 0; k < n; k++) { float u = a + (k + .5f) * len / n; if (Room(u - .95f, u + .95f, .62f)) { BistroTable(x, F, u, V - .32f, true); GoodsN++; } }
                if (H(0) < .5f) Queue(2, 7.5f, 10, .6f);
            }
            else if (Is("Grocers") || Is("Fruit") || Is("Market"))
            {
                float l = Mathf.Min(len, 3.2f); if (!Room(a, a + l, .62f)) return; int n = (int)(l / .5f);
                F.Box(g, a, a + n * .5f, V - .6f, V, .25f, .62f, Hx(0x3f6b4a, .7f)); F.Box(g, a, a + n * .5f, V - .28f, V, .62f, .86f, Hx(0x3f6b4a, .7f));
                for (int k = 0; k < n; k++) { Crate(g, F, a + .25f + k * .5f, V - .44f, .62f, Hx(FRUIT[(int)(H(20 + k) * 8)]), 910); Crate(g, F, a + .25f + k * .5f, V - .14f, .86f, Hx(FRUIT[(int)(H(40 + k) * 8)]), 920); if (k % 2 == 0) Panel(g, F.P3(a + .25f + k * .5f, V - .615f, .72f), road, .2f, .12f, pWhite); }
                Hit(a, a + n * .5f, .62f, 1.05f); AddSpot(x, F, a + l * .3f, V - 1.0f, .25f, F.N(false, 1), "any", Act.Stand, 8, 19, .55f); AddSpot(x, F, du, -.55f, .25f, road, "keep", Act.Stand, 8, 19, .45f);
            }
            else if (Is("Florist"))
            {
                float l = Mathf.Min(len, 2.8f); if (!Room(a, a + l, .6f)) return; int n = (int)(l / .38f); F.Box(g, a, a + n * .38f, V - .28f, V, .25f, .6f, pWood);
                for (int k = 0; k < n; k++) { Bucket(g, F, a + .19f + k * .38f, V - .44f, .25f, (int)(H(20 + k) * 6)); Bucket(g, F, a + .19f + k * .38f, V - .14f, .6f, (int)(H(40 + k) * 6)); }
                Hit(a, a + n * .38f, .6f, 1.2f); AddSpot(x, F, a + l * .5f, V - 1, .25f, F.N(false, 1), "any", Act.Stand, 9, 18, .4f); AddSpot(x, F, du, -.55f, .25f, road, "keep", Act.Stand, 9, 18, .5f);
            }
            else if (Is("Books") || Is("Record") || Is("Ink"))
            {   // tezgâhta ikinci el kitap/plak: sırtları görünen sıra
                float l = Mathf.Min(len, 2.2f); if (!Room(a, a + l, .5f)) return; F.Box(g, a, a + l, V - .48f, V, .78f, .84f, pWood); foreach (float u in new[] { a + .05f, a + l - .05f }) F.Box(g, u - .03f, u + .03f, V - .45f, V - .05f, .25f, .78f, pWood);
                for (int q = 0; q < 2; q++) for (float u = a + .05f; u < a + l - .08f; u += .055f) { float h = Geo.TH(u * 9 + F.ox, F.oz + q, 930); F.Box(g, u, u + .045f, V - .44f + q * .22f, V - .28f + q * .22f, .84f, .98f + h * .07f, Hx(new[] { 0x7a2f2a, 0x2f4a6a, 0xc9b28a, 0x3f5a3a, 0x1f2226, 0xb8772f }[(int)(h * 6)])); }
                Hit(a, a + l, .5f, 1f); AddSpot(x, F, a + l * .4f, V - .92f, .25f, F.N(false, 1), "any", Act.Phone, 10, 19, .5f);
            }
            else if (Is("Vintage") || Is("Thread"))
            {   // askılı ray
                float l = Mathf.Min(len, 1.8f); if (!Room(a, a + l, .5f)) return; foreach (float u in new[] { a + .04f, a + l - .04f }) { F.Box(g, u - .02f, u + .02f, V - .27f, V - .23f, .25f, 1.65f, pSteel); F.Box(g, u - .02f, u + .02f, V - .45f, V - .05f, .25f, .28f, pSteel); }
                F.Box(g, a, a + l, V - .265f, V - .235f, 1.63f, 1.66f, pSteel); for (float u = a + .12f; u < a + l - .1f; u += .075f) { float h = Geo.TH(u * 7 + F.ox, F.oz, 931); F.Box(g, u, u + .04f, V - .43f, V - .07f, 1.6f - .6f - h * .3f, 1.56f, Hx(new[] { 0x7a4a3a, 0x3a4a5f, 0xb09a6a, 0x4f5a45, 0x8a3a3a, 0x2a2c30, 0xc7bba5 }[(int)(h * 7)])); }
                Hit(a, a + l, .5f, 1.66f); AddSpot(x, F, a + l * .5f, V - .95f, .25f, F.N(false, 1), "any", Act.Stand, 10, 19, .4f);
            }
            else if (Is("Hardware"))
            {
                float l = Mathf.Min(len, 2.4f); if (!Room(a, a + l, .55f)) return; for (int k = 0; k < 3; k++) { F.Cyl(g, a + .2f + k * .1f, V - .25f, .25f, .13f, .34f + k * .1f, Hx(0x8a9095, .6f), 9, 1.2f); }
                F.Cyl(g, a + .75f, V - .25f, .25f, .17f, .5f, Hx(0x2f3a3f, .7f), 9); for (int k = 0; k < 6; k++) { float q = k * 1.05f; F.Box(g, a + .75f + Mathf.Cos(q) * .1f - .012f, a + .75f + Mathf.Cos(q) * .1f + .012f, V - .25f + Mathf.Sin(q) * .1f - .012f, V - .25f + Mathf.Sin(q) * .1f + .012f, .4f, 1.6f, pWood); F.Box(g, a + .75f + Mathf.Cos(q) * .1f - .1f, a + .75f + Mathf.Cos(q) * .1f + .1f, V - .28f + Mathf.Sin(q) * .1f, V - .22f + Mathf.Sin(q) * .1f, 1.52f, 1.62f, Hx(k % 2 == 0 ? 0xb04a2a : 0x3a6a8a)); }
                if (l > 1.7f) for (int k = 0; k < 4; k++) F.Box(g, a + 1.15f, a + 1.95f, V - .5f, V - .05f, .25f + k * .15f, .38f + k * .15f, Hx(k % 2 == 0 ? 0x4a3a2c : 0x6a7a4a, .7f)); Hit(a, a + l, .55f, 1.2f); AddSpot(x, F, du, -.55f, .25f, road, "keep", Act.Stand, 8, 17, .35f);
            }
            else if (Is("Cycle"))
            {
                if (!Room(a, a + 1.9f, .55f) || len < 1.9f) return; BikeFull(g, F.At(a + .9f, V - .15f).Up(), Hx(0x2f6a7a, GLOSS)); BikeFull(g, F.At(a + 1.0f, V - .42f).Up(), Hx(0xb8452f, GLOSS)); Hit(a, a + 1.9f, .55f, 1.2f);
            }
            else if (Is("Fish") || Is("Wok") || Is("Spice") || Is("Lamb &")) Queue(Is("Fish") ? 4 : 3, Is("Lamb") ? 9 : 17.5f, Is("Lamb") ? 13 : 22, .7f);
            else if (Is("Barbers"))
            {   // berber direği
                F.Box(g, w - .16f, w - .08f, V - .22f, V + .1f, 2.5f, 2.54f, pSteel); for (int k = 0; k < 8; k++) F.Cyl(g, w - .12f, V - .16f, 1.9f + k * .075f, .06f, .075f, Hx(k % 3 == 0 ? 0xb8262c : k % 3 == 1 ? 0xeceae4 : 0x24408a, GLOSS), 8);
                AddSpot(x, F, du + (left ? -.7f : .7f), -.62f, .25f, road, "any", Act.Phone, 10, 19, .35f);
            }
            else if (Is("Pharmacy"))
            {   // yeşil haç
                foreach (int s in new[] { -1, 1 }) { Panel(g, F.P3(w - .12f + s * .045f, V - .42f, 2.62f), F.N(true, s), .5f, .17f, Hx(0x25a55a, NIGHTLIT)); Panel(g, F.P3(w - .12f + s * .046f, V - .42f, 2.62f), F.N(true, s), .17f, .5f, Hx(0x25a55a, NIGHTLIT)); }
                F.Box(g, w - .14f, w - .1f, V - .2f, V, 2.6f, 2.64f, pBlack);
            }
            else if (Is("Bank"))
            {   // para çekme makinesi
                float u = left ? .8f : w - .8f; F.Box(g, u - .42f, u + .42f, V - .04f, V + .1f, .95f, 1.95f, Hx(0x1f4a7a, .6f)); Panel(g, F.P3(u, V - .046f, 1.56f), road, .34f, .26f, Hx(0x9fc4d8, NIGHTLIT)); Panel(g, F.P3(u, V - .046f, 1.24f), road, .3f, .16f, pSteel); Txt(x, "CASH", F.P3(u, V - .05f, 1.83f), road, .5f, .11f, Color.white);
                AddSpot(x, F, u, V - .5f, .25f, F.N(false, 1), "any", Act.Phone, 7, 23, .6f); AddSpot(x, F, u + .1f, V - 1.3f + .25f, .25f, F.N(false, 1), "any", Act.Stand, 11, 19, .3f);
            }
            else if (Is("The "))
            {   // meyhane: fıçı masalar, asma sepetler, akşam ayakta içenler
                for (float u = .6f; u < w - .3f; u += 1.6f) Hanging(g, F, u, -.55f, 2.35f, seed + (int)u);
                int n = Mathf.Min(2, (int)(len / 1.5f)); for (int k = 0; k < n; k++)
                {
                    float u = a + (k + .5f) * len / n; if (!Room(u - .35f, u + .35f, .7f)) continue; F.Cyl(g, u, V - .36f, .25f, .24f, .45f, pWood, 10, 1.2f); F.Cyl(g, u, V - .36f, .7f, .288f, .42f, pWood, 10, .82f); foreach (float y in new[] { .4f, .68f, .98f }) F.Cyl(g, u, V - .36f, y, .3f, .04f, pBlack, 10);
                    for (int q = 0; q < 2; q++) F.Cyl(g, u - .1f + q * .18f, V - .4f + q * .1f, 1.12f, .035f, .14f, Hx(0xc98a2a, GLASS), 7, 1.2f); Hit(u - .3f, u + .3f, .66f, 1.15f);
                    foreach (int s in new[] { -1, 1 }) AddSpot(x, F, u + s * .62f, V - .4f, .25f, F.N(true, -s), "any", Act.Drink, 16.5f, 23.5f, .75f);
                }
            }
        }

        // =====================================================================
        //  sokak ağacı, çim, çiçek
        // =====================================================================
        /// <summary>Bu sokak parçası ağaçlı mı: aynı sokağın iki kaldırımı ve komşu blokları aynı kararı verir.</summary>
        static bool TreeStreet(bool alongX, int I, int J) => Geo.TH(alongX ? J * 64 : I * 64, alongX ? 7 + Mathf.FloorToInt(I / 4f) * 256 : 11 + Mathf.FloorToInt(J / 4f) * 256, 771) < (Suburb(I, J) ? .55f : .42f);
        static void Grate(Geo g, Fr F)
        {
            F.Top(g, -.55f, .55f, -.45f, .45f, .256f, pIronD); F.Top(g, -.49f, .49f, -.39f, .39f, .258f, pSoil);
            for (int k = 0; k < 5; k++) { F.Top(g, -.49f, -.2f, -.36f + k * .16f, -.29f + k * .16f, .262f, pIron); F.Top(g, .2f, .49f, -.36f + k * .16f, -.29f + k * .16f, .262f, pIron); }
        }
        static void StreetTree(Ctx x, Fr F)
        {
            Share(x, "agac izgara", 0, F, (c, G) => Grate(c.pd, G));
            float s = .85f + .3f * Geo.TH(F.ox, F.oz, 772); PutTree(x, F.ox, .25f, F.oz, s, Color.Lerp(cLeaf, Ct.Hex(0x6f9a3e), Geo.TH(F.ox, F.oz, 773) * .6f), true); UnderStreet(x, F, s); x.cols.Add(Col.AABB(F.ox - .2f, F.oz - .2f, F.ox + .2f, F.oz + .2f, 4));
        }
        /// <summary>Çiçek tarhı: toprak zemin, sıralı çiçek öbekleri.</summary>
        static void Bed(Ctx x, float cx, float cz, float a, float w, float d, int col)
        {
            col = Mathf.Abs(col); var F = new Fr(cx, cz, Mathf.Cos(a), -Mathf.Sin(a), Mathf.Sin(a), Mathf.Cos(a)); var g = x.pd; F.Box(g, -w / 2 - .08f, w / 2 + .08f, -d / 2 - .08f, d / 2 + .08f, .25f, .36f, Hx(0x8d8578)); F.Box(g, -w / 2, w / 2, -d / 2, d / 2, .25f, .39f, pSoil);
            for (float u = -w / 2 + .2f; u < w / 2 - .1f; u += .34f) for (float v = -d / 2 + .2f; v < d / 2 - .1f; v += .34f) { float h = Geo.TH(cx + u, cz + v, 774); var q = F.P(u + (h - .5f) * .1f, v); x.T.Flower(q.x, .47f, q.y, .19f, Ct.Hex(0x4a7a3a), Ct.Hex(BLOOM[(col + (Mathf.Abs(v) > d * .25f ? 1 : 0)) % BLOOM.Length])); }
        }
        static void Hedge(Ctx x, float x0, float z0, float x1, float z1, float h)
        {
            x.T.HedgeAABB(x0, z0, x1, z1, .25f, h, Ct.Hex(0x426e37)); x.cols.Add(Col.AABB(x0, z0, x1, z1, .25f + h)); bool hz = x1 - x0 > z1 - z0; float L = hz ? x1 - x0 : z1 - z0;   // üstü tümsekli: düz kutu gibi durmasın
            for (float t = .4f; t < L; t += .8f) { float px = hz ? x0 + t : (x0 + x1) / 2, pz = hz ? (z0 + z1) / 2 : z0 + t; x.T.Bush(px, .25f + h * .55f, pz, .55f, h * .62f, Color.Lerp(cLeaf, Ct.Hex(0x3a6a34), .6f)); }
        }

        /// <summary>Küçük park: kapıdan çeşmeye çakıl yollar, çevre çiti, tarhlar, banklar; bir köşesi oyun alanı ya da piknik çayırı.</summary>
        static void ParkDetail(Ctx x, bool hp, bool lake, List<Vector4> tr)
        {
            float ax = x.ax, az = x.az, A = x.A, cx = ax + A / 2, cz = az + A / 2; var gr = Ct.Hex(0xcfc3a6); int kind = (int)(Geo.TH(cx, cz, 780) * 4); float ro = lake ? 0 : 8.4f;
            var S = RoadSides(x.i, x.j);   // -z, +z, -x, +x
            if (!lake)
            {
                x.S.Cyl(cx, .245f, cz, ro, .062f, ro, gr, 28);   // çeşme çevresi halka yol (çeşme üstünde kalır)
                x.S.Box(cx - 1.3f, .25f, az, cx + 1.3f, .306f, cz - ro + .4f, gr); x.S.Box(cx - 1.3f, .25f, cz + ro - .4f, cx + 1.3f, .306f, az + A, gr); x.S.Box(ax, .25f, cz - 1.3f, cx - ro + .4f, .306f, cz + 1.3f, gr); x.S.Box(cx + ro - .4f, .25f, cz - 1.3f, ax + A, .306f, cz + 1.3f, gr);
                tr.RemoveAll(t => Mathf.Abs(t.x - cx) < 2.1f || Mathf.Abs(t.z - cz) < 2.1f || Hypot(t.x - cx, t.z - cz) < ro + 1);
                for (int k = 0; k < 4; k++)
                {   // köşegenlerde: halkaya bakan bank, iki yanında tarh
                    float a = Mathf.PI / 4 + k * Mathf.PI / 2, dx = Mathf.Cos(a), dz = Mathf.Sin(a); var F = new Fr(cx + dx * (ro - .7f), cz + dz * (ro - .7f), -dz, dx, dx, dz); if (Geo.Cuts != null && Geo.CutPt(F.ox, F.oz, 2)) continue;
                    if (!hp || k % 2 == 0) Bench2(x, F); foreach (int s in new[] { -1, 1 }) { float b = a + s * .42f; Bed(x, cx + Mathf.Cos(b) * (ro + 1), cz + Mathf.Sin(b) * (ro + 1), Mathf.Atan2(Mathf.Cos(b), -Mathf.Sin(b)) + Mathf.PI, 2f, 1, k + x.i); }
                    if (k == 1) Bin(x, F.At(1.6f, 0), false);
                }
                AddSpot(x, new Fr(cx, cz, 1, 0, 0, 1), 0, -6.4f, .25f, Vector2.up, "tour", Act.Photo, 9, 18, .5f); AddSpot(x, new Fr(cx, cz, 1, 0, 0, 1), -6.2f, 0, .25f, Vector2.right, "any", Act.Pigeons, 7, 20, .8f);
            }
            if (!hp)
            {   // çit: yalnız sokağa bakan kenarlarda, ortada kapı boşluğu
                void E(float a0, float a1, bool hz, float c) { if (hz) Hedge(x, a0, c - .3f, a1, c + .3f, .8f); else Hedge(x, c - .3f, a0, c + .3f, a1, .8f); }
                for (int s = 0; s < 4; s++) { if (!S[s] || Geo.Cuts != null) continue; bool hz = s < 2; float c = s == 0 ? az + .35f : s == 1 ? az + A - .35f : s == 2 ? ax + .35f : ax + A - .35f, o = hz ? ax : az; float m = hz ? cx : cz; E(o + .8f, m - 1.9f, hz, c); E(m + 1.9f, o + A - .8f, hz, c); tr.RemoveAll(t => Mathf.Abs((hz ? t.z : t.x) - c) < 1); }
            }
            if (lake || Geo.Cuts != null) return;
            var Q = new Fr(ax + A * .2f, az + A * .22f, 1, 0, 0, 1); var g = x.pd; tr.RemoveAll(t => Hypot(t.x - Q.ox, t.z - Q.oz) < 5.6f);
            if (kind < 2 && !hp)
            {   // oyun alanı: kauçuk zemin, salıncak, kaydırak, veliler
                x.S.Box(Q.ox - 4.4f, .25f, Q.oz - 3.6f, Q.ox + 4.4f, .309f, Q.oz + 3.6f, Ct.Hex(0xa8573a)); var m = Hx(0x2f6f8f, .6f); var ye = Hx(0xe0b030, .6f);
                foreach (float u in new[] { -3.4f, -.4f }) foreach (float v in new[] { 1.2f, 2.4f }) Q.Box(g, u - .04f, u + .04f, v - .04f, v + .04f, .3f, 2.5f, m); Q.Box(g, -3.4f, -.4f, 1.76f, 1.84f, 2.44f, 2.52f, m); foreach (float u in new[] { -3.4f, -.4f }) Q.Box(g, u - .04f, u + .04f, 1.2f, 2.4f, 2.42f, 2.5f, m);
                foreach (float u in new[] { -2.6f, -1.2f }) { foreach (float d in new[] { -.2f, .2f }) Q.Box(g, u + d - .01f, u + d + .01f, 1.79f, 1.81f, .72f, 2.45f, pSteel); Q.Box(g, u - .24f, u + .24f, 1.7f, 1.9f, .68f, .73f, pBlack); }
                x.cols.Add(Q.Hit(-3.5f, -.3f, 1.6f, 2, 2.4f)); AddSpot(x, Q, -2.6f, 1.8f, .12f, Vector2.down, "kid", Act.Sit, 9, 19, .7f); AddSpot(x, Q, -1.2f, 1.8f, .12f, Vector2.down, "kid", Act.Sit, 9, 19, .5f);
                foreach (float u in new[] { 1.6f, 2.3f }) foreach (float v in new[] { 1.4f, 2.1f }) Q.Box(g, u - .04f, u + .04f, v - .04f, v + .04f, .3f, 2.4f, ye); Q.Box(g, 1.56f, 2.34f, 1.36f, 2.14f, 1.5f, 1.58f, ye); for (int k = 0; k < 8; k++) { float v0 = 1.36f - k * .33f, y = 1.55f - k * .155f; Q.Box(g, 1.65f, 2.25f, v0 - .33f, v0, y - .14f, y - .08f, m); foreach (float u in new[] { 1.62f, 2.25f }) Q.Box(g, u, u + .04f, v0 - .33f, v0, y - .14f, y + .1f, ye); } x.cols.Add(Q.Hit(1.5f, 2.4f, -1.3f, 2.2f, 2));
                AddSpot(x, Q, 3.6f, -.6f, .3f, Vector2.left, "any", Act.Talk, 9, 19, .6f); AddSpot(x, Q, 2.9f, -.7f, .3f, Vector2.right, "any", Act.Phone, 9, 19, .6f); AddSpot(x, Q, -2.6f, -.2f, .3f, Vector2.up, "any", Act.Talk, 9, 19, .5f); AddSpot(x, Q, .4f, .2f, .3f, Vector2.left, "kid", Act.Talk, 9, 19, .6f);
            }
            else
            {   // piknik: örtü, sepet, dört kişi
                foreach (var (u, v, c) in new[] { (-1.8f, -1, 0xb8423a), (2.2f, 1.6f, 0x3f6a8a) }) { for (int a = 0; a < 6; a++) for (int b = 0; b < 5; b++) Q.Top(g, u - .9f + a * .3f, u - .6f + a * .3f, v - .75f + b * .3f, v - .45f + b * .3f, .312f, Hx((a + b) % 2 == 0 ? c : 0xe9e4d6)); Q.Box(g, u - .2f, u + .15f, v - .12f, v + .12f, .31f, .52f, Hx(0xa07a45)); Q.Cyl(g, u + .4f, v + .1f, .31f, .035f, .24f, Hx(0x2f5a3a, GLASS), 7, .5f); foreach (int s in new[] { -1, 1 }) AddSpot(x, Q, u + s * .75f, v - .1f, .3f, new Vector2(-s, 0), "any", Act.Ground, 11, 19, .6f); }
            }
        }

        // =====================================================================
        //  pazar yeri (yaya sokağı)
        // =====================================================================
        static bool MarketAt(float cx, float cz) => Geo.TH(cx, cz, 790) < .55f;
        /// <summary>Tezgâh: çizgili tente, tür tür mal; satıcı arkada, müşteri önde. F.o ortası, v ekseni arkaya (satıcıya) doğru.</summary>
        static void Stall(Ctx x, Fr F, int seed)
        {
            float H(int k) => Geo.TH(F.ox, F.oz, 791 + k); var g = x.pd; int t = seed % 6; var c = Hx(new[] { 0x2f6a4a, 0xb0392f, 0x2f4f7a, 0xc98a2a, 0x7a3a5a, 0x3a3d42 }[(int)(H(0) * 6)]); var c2 = Hx(0xeae5d6); const float W = 1.25f, D = .7f;
            foreach (float u in new[] { -W, W }) foreach (float v in new[] { -D, D }) F.Box(g, u - .025f, u + .025f, v - .025f, v + .025f, .25f, v < 0 ? 2.3f : 2.6f, pGalv);
            for (int k = 0; k < 8; k++) { float u0 = -W - .1f + k * .3375f, u1 = u0 + .3375f; Vector3 a = F.P3(u0, -D - .35f, 2.22f), b = F.P3(u1, -D - .35f, 2.22f), d = F.P3(u1, D + .1f, 2.66f), e = F.P3(u0, D + .1f, 2.66f); var q = k % 2 == 0 ? c : c2; if (Vector3.Cross(b - a, d - a).y > 0) { g.QuadAuto(a, b, d, e, q); g.QuadAuto(e, d, b, a, Mul2(q, .6f)); } else { g.QuadAuto(e, d, b, a, q); g.QuadAuto(a, b, d, e, Mul2(q, .6f)); } Panel(g, F.P3((u0 + u1) / 2, -D - .35f, 2.13f), F.N(false, -1), .3375f, .2f, q); }
            F.Box(g, -W, W, -D, .15f, .95f, 1f, pWood); F.Front(g, -W, W, -D - .005f, .35f, .97f, Mul2(c, .9f)); F.Box(g, -W, W, -D, .15f, .3f, .34f, pWood);
            string name;
            if (t == 0) { name = "FRUIT & VEG"; for (int a = 0; a < 5; a++) for (int b = 0; b < 2; b++) Crate(g, F, -1 + a * .5f, -.5f + b * .36f, 1 + b * .1f, Hx(FRUIT[(int)(H(5 + a * 2 + b) * 8)]), 795); }
            else if (t == 1) { name = "FLOWERS"; for (int a = 0; a < 6; a++) { Bucket(g, F, -1 + a * .4f, -.4f, 1f, a + seed); if (a < 5) Bucket(g, F, -.8f + a * .4f, -.95f, .25f, a + 2); } }
            else if (t == 2) { name = "FRESH BREAD"; for (int a = 0; a < 7; a++) for (int b = 0; b < 2; b++) { var p = F.P(-1.05f + a * .35f, -.45f + b * .36f); g.Tube(p.x, 1, p.y, .13f, .1f, Hx(b == 0 ? 0xb8772f : 0xc9954a), 8, .7f); } }
            else if (t == 3) { name = "VINTAGE"; F.Box(g, -W, W, .3f, .33f, 1.75f, 1.78f, pSteel); for (float u = -1.1f; u < 1.1f; u += .09f) { float h = Geo.TH(u * 9 + F.ox, F.oz, 796); F.Box(g, u, u + .05f, .15f, .48f, 1.05f - h * .2f, 1.72f, Hx(new[] { 0x7a4a3a, 0x3a4a5f, 0xb09a6a, 0x4f5a45, 0x8a3a3a, 0xc7bba5 }[(int)(h * 6)])); } for (int a = 0; a < 6; a++) F.Box(g, -1.1f + a * .38f, -.8f + a * .38f, -.55f, -.2f, 1, 1.06f + H(8 + a) * .1f, Hx(BLOOM[a])); }
            else if (t == 4) { name = "HOT FOOD"; F.Cyl(g, -.5f, -.25f, 1, .32f, .08f, pBlack, 12, 1.15f); F.Cyl(g, -.5f, -.25f, 1.06f, .31f, .03f, Hx(0xc98a2f), 12); F.Box(g, .2f, .9f, -.5f, 0, 1, 1.3f, pSteel); for (int a = 0; a < 3; a++) F.Cyl(g, 0, -.5f + a * .12f, 1, .04f, .16f, Hx(a == 0 ? 0xb8262c : a == 1 ? 0xe0b030 : 0x3a2a20), 6); }
            else { name = "BOOKS & PRINTS"; for (int q = 0; q < 3; q++) for (float u = -1.15f; u < 1.12f; u += .06f) { float h = Geo.TH(u * 9 + F.ox, F.oz + q, 797); F.Box(g, u, u + .05f, -.62f + q * .24f, -.46f + q * .24f, 1, 1.13f + h * .07f, Hx(new[] { 0x7a2f2a, 0x2f4a6a, 0xc9b28a, 0x3f5a3a, 0x1f2226, 0xb8772f }[(int)(h * 6)])); } }
            Txt(x, name, F.P3(0, -D - .01f, .72f), F.N(false, -1), 1.6f, .19f, c2); if (t != 1) for (int a = 0; a < 2; a++) Carton(g, F, -.9f + a * 1.7f, .55f, .25f, .2f);
            x.cols.Add(F.Hit(-W, W, -D, .2f, 1.4f)); SceneN++;
            AddSpot(x, F, .1f, .55f, .25f, F.N(false, -1), "keep", Act.Talk, 7.5f, 18, .95f); AddSpot(x, F, -.55f + H(1) * .5f, -D - .55f, .25f, F.N(false, 1), "any", Act.Stand, 8.5f, 17.5f, .75f); AddSpot(x, F, .65f, -D - .6f, .25f, F.N(false, 1), "any", t == 4 ? Act.Phone : Act.Stand, 8.5f, 17.5f, .5f);
        }

        // =====================================================================
        //  park cebi sahneleri: F.o yuvanın ortası bordür çizgisinde, v < 0 cep
        // =====================================================================
        /// <summary>Cepteki k. yuva özel mi. dir: gidiş yönü (u ekseninde). true: buraya araba konmaz.</summary>
        static bool BayScene(Ctx x, Fr F, int k, float mx, float mz, bool suburb, float dn, int dir)
        {
            float h = Geo.TH(mx, mz, 761); var g = x.pd; const float M = -1.05f; float fx = F.ux * dir, fz = F.uz * dir;
            if (h < .07f && k == 2)
            {   // yol çalışması: bariyerle çevrili kazı, toprak yığını, iki işçi
                F.Top(x.pr, -1.3f, 1.1f, -1.55f, -.45f, .02f, Hx(0x2b241d)); F.Cyl(x.pr, 1.9f, M, 0, .75f, .5f, pSoil, 9, .25f); F.Box(g, -1.2f, 1, -1.05f, -.93f, .03f, .1f, Hx(0x2f5f8f, .6f));
                void Bar(float u0, float u1, float v0, float v1) { F.Box(g, u0, u1, v0, v1, .72f, 1, Hx(0xe9e6de, .7f)); int n = 5; for (int q = 0; q < n; q += 2) { float a = Mathf.Lerp(u0, u1, q / (float)n), b = Mathf.Lerp(u0, u1, (q + 1f) / n), c = Mathf.Lerp(v0, v1, q / (float)n), d = Mathf.Lerp(v0, v1, (q + 1f) / n); if (u1 - u0 > v1 - v0) F.Box(g, a, b, v0 - .006f, v1 + .006f, .715f, 1.005f, pRed); else F.Box(g, u0 - .006f, u1 + .006f, c, d, .715f, 1.005f, pRed); } F.Box(g, u0, u0 + .05f, v0, v0 + .05f, .02f, 1, pBlack); F.Box(g, u1 - .05f, u1, v1 - .05f, v1, .02f, 1, pBlack); x.cols.Add(F.Hit(u0, u1, v0, v1, 1)); }
                Bar(-2.7f, -.1f, -2.05f, -2f); Bar(.1f, 2.7f, -2.05f, -2f); Bar(-2.75f, -2.7f, -2f, -.1f); Bar(2.7f, 2.75f, -2f, -.1f); foreach (float u in new[] { -2.9f, 0, 2.9f }) Cone(g, F, u, -2.2f);
                AddSpot(x, F, -1.75f, M, .02f, F.N(true, 1), "work", Act.Work, 7.5f, 17, .95f); AddSpot(x, F, 1.3f, -.35f, .02f, F.N(true, -1), "work", Act.Stand, 7.5f, 17, .9f); SceneN++; return true;
            }
            if (h >= .07f && h < .2f && !suburb && dn > .36f && (k == 1 || k == 2))
            {   // kiralık bisiklet istasyonu: yuvalar bordürde, bazıları boş; ucunda terminal
                F.Box(x.pr, -3, 3, -.32f, -.2f, .02f, .07f, pSteel); for (int q = 0; q < 6; q++) { float u = -2.5f + q; F.Box(g, u - .09f, u + .09f, -.34f, -.18f, .02f, .78f, Hx(0x3a4046, .6f)); F.Box(g, u - .07f, u + .07f, -.36f, -.345f, .62f, .72f, Hx(0x2f9a5a, NIGHTLIT)); if (Geo.TH(F.ox + u, F.oz, 762) < .68f) { var B2 = new Fr(F.P(u, -1.15f).x, F.P(u, -1.15f).y, F.vx, F.vz, F.ux, F.uz); BikeFull(g, B2, Hx(0xb8252c, GLOSS)); B2.Box(g, .5f, .72f, -.13f, .13f, .82f, 1f, Hx(0xb8252c, .6f)); B2.Box(g, -.8f, -.3f, -.05f, .05f, .64f, .68f, Hx(0xb8252c, .6f)); x.cols.Add(B2.Hit(-.85f, .85f, -.2f, .2f, 1)); } }
                if (k == 1) { F.Box(g, -3.0f, -2.75f, .3f, .55f, .25f, 2.1f, Hx(0x2a3036, .6f)); Panel(g, F.P3(-2.875f, .29f, 1.5f), F.N(false, -1), .18f, .3f, Hx(0x8fc0d8, NIGHTLIT)); Txt(x, "CYCLE HIRE", F.P3(-2.875f, .29f, 1.95f), F.N(false, -1), .22f, .05f, Color.white); x.cols.Add(F.Hit(-3, -2.75f, .3f, .55f, 2)); AddSpot(x, F, -2.87f, -.25f, .02f, F.N(false, 1), "any", Act.Phone, 7, 21, .5f); SceneN++; }
                return true;
            }
            if (h >= .2f && h < .3f && k == 0)
            {   // motosiklet cebi
                for (int q = 0; q < 4; q++) if (Geo.TH(F.ox + q, F.oz, 763) < .8f) Moto(x, new Fr(F.P(-2.2f + q * 1.35f, M).x, F.P(-2.2f + q * 1.35f, M).y, F.vx, F.vz, F.ux, F.uz), q); SceneN++; return true;
            }
            if (h >= .3f && h < .38f && k == 4)
            {   // moloz konteyneri: yanında söküp taşıyan işçi
                var y = Hx(0xd9a21e, .7f); for (int q = 0; q < 4; q++) { float e = 1.3f + q * .16f; F.Box(x.pr, -e, e, M - .8f, M + .8f, .06f + q * .3f, .36f + q * .3f, y); } F.Box(x.pr, -1.72f, 1.72f, M - .72f, M + .72f, 1.2f, 1.27f, Hx(0x6a6258)); for (int q = 0; q < 9; q++) { float a = Geo.TH(F.ox + q, F.oz, 764), b = Geo.TH(F.ox + q, F.oz, 765); F.Box(g, -1.5f + a * 2.6f, -1.2f + a * 2.6f + b * .5f, M - .6f + b, M - .45f + b, 1.25f, 1.32f + a * .3f, q % 3 == 0 ? pWood : q % 3 == 1 ? Hx(0x9a5a42) : pConc); }
                x.cols.Add(F.Hit(-1.8f, 1.8f, M - .8f, M + .8f, 1.4f)); AddSpot(x, F, -2.3f, M + .2f, .02f, F.N(true, 1), "work", Act.Work, 8, 17, .8f); SceneN++; return true;
            }
            if (suburb && h >= .38f && h < .52f && (k == 2 || k == 3))
            {   // taşınma günü: kamyon ve arkasında inen eşya
                int kt = dir > 0 ? 3 : 2; if (k == kt) { var q = F.P(0, M + .05f); System.Func<float, float> hs = n => 0; float Hs(int n) => Geo.TH(F.ox, F.oz, 700 + n); var S = CARS[TRUCK]; CarGeo(x.pr, x.pr, null, null, x.tx, q.x, q.y, fx, fz, S, Hx(FIRM[5].bg, PAINT), 5, Hs, true); var c = Col.OBB(q.x, q.y, 1.08f, S.L, Mathf.Atan2(fx, fz), 3); c.car = true; x.cols.Add(c); SceneN++; return true; }
                var G = dir > 0 ? F : new Fr(F.ox, F.oz, -F.ux, -F.uz, F.vx, F.vz); var so = Hx(0x5a6f6a); G.Box(g, .3f, 1.1f, M - .75f, M + .75f, .02f, .45f, so); G.Box(g, .3f, .5f, M - .75f, M + .75f, .45f, .85f, so); foreach (float v in new[] { -.75f, .6f }) G.Box(g, .3f, 1.1f, M + v, M + v + .15f, .45f, .62f, so); x.cols.Add(G.Hit(.3f, 1.1f, M - .75f, M + .75f, .85f));
                Carton(g, G, 1.7f, M - .3f, .02f, .24f); Carton(g, G, 1.72f, M - .3f, .33f, .2f); Carton(g, G, 1.75f, M + .35f, .02f, .22f); G.Cyl(g, -.3f, M + .4f, .02f, .14f, .03f, pBlack, 8); G.Cyl(g, -.3f, M + .4f, .05f, .015f, 1.35f, pBlack, 5); G.Cyl(g, -.3f, M + .4f, 1.35f, .2f, .28f, Hx(0xe6d8b0), 10, .6f); x.cols.Add(G.Hit(1.45f, 2, M - .55f, M + .6f, .6f));
                AddSpot(x, G, 2.4f, M, .02f, G.N(true, -1), "any", Act.Work, 9, 17, .9f); AddSpot(x, G, -.9f, M, .02f, G.N(true, 1), "any", Act.Talk, 9, 17, .8f); return true;
            }
            if (!suburb && h >= .5f && h < .72f && k == 3)
            {   // teslimat: minibüs, arkasında el arabası ve koliler
                var q = F.P(dir * .45f, M + .05f); ParkedCar(x, q.x, q.y, fx, fz, 91, VAN); var G = dir > 0 ? F : new Fr(F.ox, F.oz, -F.ux, -F.uz, F.vx, F.vz); G.Box(g, -2.5f, -2.46f, M - .2f, M + .2f, .1f, 1.2f, pRed); G.Box(g, -2.78f, -2.46f, M - .22f, M + .22f, .08f, .11f, pRed); Carton(g, G, -2.64f, M, .11f, .17f); Carton(g, G, -2.64f, M, .33f, .16f);
                AddSpot(x, G, -2.62f, M + .55f, .02f, G.N(false, -1), "cour", Act.Phone, 7, 19, .85f); SceneN++; return true;
            }
            return false;
        }
        static void Cone(Geo g, Fr F, float u, float v) { F.Box(g, u - .19f, u + .19f, v - .19f, v + .19f, .01f, .05f, pBlack); F.Cyl(g, u, v, .05f, .14f, .25f, Hx(0xe8541c, .7f), 8, .62f); F.Cyl(g, u, v, .3f, .087f, .14f, pWhite, 8, .65f); F.Cyl(g, u, v, .44f, .056f, .16f, Hx(0xe8541c, .7f), 8, .4f); }
        static void Moto(Ctx x, Fr F, int q)
        {   // F: u ileri
            var g = x.pd; var c = Hx(new[] { 0x1f2226, 0xa8262a, 0x2f4f7a, 0xd8d6d0 }[q % 4], GLOSS); foreach (float u in new[] { -.62f, .62f }) { var o = F.P3(u, 0, .3f); foreach (int s in new[] { -1, 1 }) { var n = new Vector3(F.vx, 0, F.vz) * s; g.Fan(o + n * .055f, Vector3.Cross(Vector3.up, n), Vector3.up, .3f, 12, n, pTyre); g.Fan(o + n * .058f, Vector3.Cross(Vector3.up, n), Vector3.up, .19f, 10, n, pRim); } F.Cyl(g, u, 0, .0f, .05f, .6f, pTyre, 6); }
            F.Box(g, -.45f, .35f, -.13f, .13f, .3f, .62f, pIronD); F.Box(g, -.1f, .42f, -.15f, .15f, .6f, .88f, c); F.Box(g, -.85f, -.08f, -.13f, .13f, .72f, .84f, pBlack); F.Box(g, .4f, .5f, -.36f, .36f, 1f, 1.05f, pBlack); F.Box(g, .5f, .62f, -.1f, .1f, .8f, 1f, Hx(0xd6dbe0, GLASS)); F.Box(g, .5f, .6f, -.07f, .07f, .3f, .85f, pSteel); F.Box(g, -.9f, -.3f, .13f, .2f, .3f, .38f, pChrome); if (q % 2 == 0) F.Box(g, -1f, -.6f, -.2f, .2f, .84f, 1.16f, pBlack);
            x.cols.Add(F.Hit(-.95f, .92f, -.3f, .3f, 1.1f));
        }
        static void EvCharger(Ctx x, Fr F)
        {
            if (Share(x, "sarj", 0, F, EvCharger)) return;
            var g = x.pd; F.Box(g, -.12f, .12f, -.1f, .1f, .25f, 1.35f, Hx(0xe9e8e4, .5f)); F.Box(g, -.13f, .13f, -.11f, .11f, 1.35f, 1.4f, Hx(0x2f9a5a, .5f)); Panel(g, F.P3(0, -.104f, 1.2f), F.N(false, -1), .16f, .1f, Hx(0x5fd08a, NIGHTLIT)); F.Box(g, -.02f, .02f, -.14f, -.1f, .5f, 1f, pBlack); Txt(x, "EV", F.P3(0, -.106f, .85f), F.N(false, -1), .14f, .1f, Hx(0x1f6a3a)); x.cols.Add(F.Hit(-.13f, .13f, -.14f, .11f, 1.4f));
        }

        // =====================================================================
        //  küçük hikâyeler (kaldırım kenarı; Side: SidewalkDetail sonrası)
        // =====================================================================
        static void Stories(Ctx x, Fr F, float w, bool suburb, bool shop, System.Func<float, float, float, bool> free)
        {
            float h = Geo.TH(F.ox + F.vx * 3, F.oz + F.vz * 3, 801); var g = x.pd; float t = 14 + 20 * Geo.TH(F.ox, F.oz, 802);
            if (suburb && h < .22f && free(t, 1.5f, .8f))
            {   // tebeşirle seksek, yanında tebeşir kutusu
                var c = Hx(0xe4d9c8); for (int k = 0; k < 7; k++) { bool two = k == 2 || k == 5; for (int s = two ? -1 : 0; s <= (two ? 0 : 0); s++) { float v0 = two ? 1.5f + s * .42f : 1.29f, u0 = t + k * .42f; F.Top(g, u0, u0 + .42f, v0, v0 + .02f, .256f, c); F.Top(g, u0, u0 + .42f, v0 + .4f, v0 + .42f, .256f, c); F.Top(g, u0, u0 + .02f, v0, v0 + .42f, .256f, c); F.Top(g, u0 + .4f, u0 + .42f, v0, v0 + .42f, .256f, c); F.Top(g, u0 + .17f, u0 + .25f, v0 + .14f, v0 + .28f, .256f, Hx(k % 2 == 0 ? 0xd98aa0 : 0x8ab4d0)); } }
                AddSpot(x, F, t - .5f, 1.6f, .25f, F.N(true, 1), "kid", Act.Talk, 15.5f, 19, .7f); AddSpot(x, F, t + 1.6f, 2.35f, .25f, F.N(false, -1), "kid", Act.Stand, 15.5f, 19, .6f); SceneN++;
            }
            else if (h < .3f && free(w / 2, 1, .3f))
            {   // lamba direğinde kayıp kedi ilanı ve kurumuş bir demet çiçek
                foreach (int s in new[] { -1, 1 }) { Panel(g, F.P3(w / 2 + s * .125f, 1, 1.75f), F.N(true, s), .22f, .3f, pWhite); Panel(g, F.P3(w / 2 + s * .127f, 1, 1.74f), F.N(true, s), .14f, .12f, Hx(0x8a6a45)); Txt(x, "LOST CAT", F.P3(w / 2 + s * .128f, 1, 1.855f), F.N(true, s), .18f, .035f, Hx(0xa02020)); }
                SceneN++;
            }
            if (!suburb)
            {   // ayaküstü sohbet, sigara molası, telefonla konuşan: bina dibinde
                for (int k = 0; k < 3; k++)
                {
                    float u = 11 + k * 14 + Geo.TH(F.ox + k, F.oz, 803) * 6, q = Geo.TH(F.ox + k, F.oz, 804); if (!free(u, 2.35f, .7f) || !Vacant(x, F, u - .6f, u + .6f, 2.1f, 2.5f)) continue;
                    if (q < .25f) foreach (int s in new[] { -1, 1 }) AddSpot(x, F, u + s * .42f, 2.3f, .25f, F.N(true, -s), "any", Act.Talk, 9, 22, .55f);
                    else if (q < .4f) AddSpot(x, F, u, 2.42f, .25f, F.N(false, -1), "biz", Act.Phone, 9, 19, .6f);
                    else if (q < .48f && shop) { AddSpot(x, F, u, 2.42f, .25f, F.N(false, -1), "any", Act.Busk, 11, 21, .7f); F.Box(g, u + .4f, u + 1.1f, 2.0f, 2.3f, .25f, .33f, Hx(0x3a2a22)); F.Top(g, u + .44f, u + 1.06f, 2.04f, 2.26f, .335f, Hx(0x7a2f35)); SceneN++; }
                }
                if (h > .8f && free(t, 1.8f, 1.2f)) AddSpot(x, F, t, 1.8f, .25f, F.N(false, -1), "any", Act.Pigeons, 6.5f, 20, .7f);
            }
        }

        /// <summary>Yaya için geçit: heading yönünde (x,z) köşesinden karşı kaldırıma geçilebilir mi (kavşakta çizili zebra/ışıklı geçit).</summary>
        public static bool PedCross(float px, float pz, int hx, int hz)
        {
            const float PE = RW + 1.5f, MID = (CW0 + CW1) / 2; bool ax = hx != 0; int I = JsRound((px + hx * PE) / B), J = JsRound((pz + hz * PE) / B); var key = (I, J, ax ? 0 : 1, (ax ? pz - J * B : px - I * B) > 0 ? 1 : -1);
            if (crossC.TryGetValue(key, out bool r)) return r; int eu = key.Item4;
            if (KindOf(I, J, out _, out _, out _, out _) != NodeKind.Junction || (ax ? Net.VClosed(I, eu > 0 ? J : J - 1) : Net.HClosed(eu > 0 ? I : I - 1, J))) return crossC[key] = false;
            PrepMarks(ax ? I : eu > 0 ? I : I - 1, ax ? eu > 0 ? J : J - 1 : J);
            return crossC[key] = ax ? CrossOk(false, J * B + eu * MID, I * B) : CrossOk(true, I * B + eu * MID, J * B);
        }
        static readonly Dictionary<(int, int, int, int), bool> crossC = new Dictionary<(int, int, int, int), bool>();

        // =====================================================================
        //  hareketli yaşamın mesh'leri (yerel, ileri +z şehir)
        // =====================================================================
        static readonly Dictionary<string, Mesh> lifeM = new Dictionary<string, Mesh>();
        public static Mesh LifeMesh(string k)
        {
            if (lifeM.TryGetValue(k, out var m)) return m; var g = new Geo(); var F = new Fr(0, 0, 0, 1, 1, 0);   // u ileri, v sağ
            var dog = Hx(k.EndsWith("fox") ? 0xb5622c : k.EndsWith("dark") ? 0x2b2522 : 0xb08a5c); var pale = Hx(k.EndsWith("dark") ? 0x4a3a30 : 0xe6ddcc);
            void Ell(float u, float v, float y, float ru, float rv, float ry, Color c) { for (int a = 0; a < 5; a++) { float t0 = -Mathf.PI / 2 + a * Mathf.PI / 5, t1 = t0 + Mathf.PI / 5; for (int b = 0; b < 8; b++) { float p0 = b * Mathf.PI / 4, p1 = p0 + Mathf.PI / 4; Vector3 P(float t, float p) => F.P3(u + Mathf.Sin(t) * ru, v + Mathf.Cos(t) * Mathf.Cos(p) * rv, y + Mathf.Cos(t) * Mathf.Sin(p) * ry); Vector3 q0 = P(t0, p0), q1 = P(t0, p1), q2 = P(t1, p1), q3 = P(t1, p0), o = F.P3(u, v, y); var n = Vector3.Cross(q1 - q0, q2 - q0); if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(q2 - q0, q3 - q0); if (Vector3.Dot(n, (q0 + q2) / 2 - o) > 0) g.QuadAuto(q0, q1, q2, q3, c); else g.QuadAuto(q3, q2, q1, q0, c); } } }
            if (k.StartsWith("dogbody")) { Ell(0, 0, .42f, .3f, .1f, .12f, dog); Ell(.2f, 0, .43f, .14f, .115f, .14f, dog); Ell(.3f, 0, .54f, .1f, .06f, .13f, dog); Ell(.4f, 0, .66f, .1f, .075f, .08f, dog); Ell(.5f, 0, .635f, .09f, .04f, .04f, pale); foreach (int s in new[] { -1, 1 }) F.Box(g, .33f, .38f, s * .055f - .02f, s * .055f + .02f, .7f, k.EndsWith("fox") ? .82f : .77f, dog); Ell(k.EndsWith("fox") ? -.48f : -.38f, 0, k.EndsWith("fox") ? .38f : .54f, k.EndsWith("fox") ? .22f : .12f, k.EndsWith("fox") ? .06f : .025f, k.EndsWith("fox") ? .06f : .03f, dog); F.Box(g, .585f, .6f, -.015f, .015f, .64f, .66f, pBlack); if (!k.EndsWith("fox")) F.Box(g, .27f, .31f, -.075f, .075f, .5f, .6f, pRed); }
            else if (k.StartsWith("dogleg")) F.Box(g, -.028f, .028f, -.025f, .025f, -.36f, .04f, k.EndsWith("fox") ? Hx(0x2b2320) : dog);
            else if (k == "pigeon") { Ell(0, 0, .13f, .12f, .055f, .06f, Hx(0x7d858f)); Ell(.09f, 0, .2f, .04f, .035f, .06f, Hx(0x4a5a5f)); Ell(.11f, 0, .25f, .035f, .026f, .028f, Hx(0x5f6872)); F.Box(g, .14f, .165f, -.006f, .006f, .243f, .253f, pBlack); F.Box(g, -.2f, -.08f, -.035f, .035f, .115f, .13f, Hx(0x5a626b)); foreach (int s in new[] { -1, 1 }) F.Box(g, 0, .012f, s * .025f - .005f, s * .025f + .005f, 0, .09f, Hx(0xb5564a)); }
            else if (k == "wing") { foreach (int s in new[] { -1, 1 }) { Vector3 a = F.P3(.07f, 0, s * .002f), b = F.P3(-.09f, 0, s * .002f), c = F.P3(-.1f, .24f, s * .002f), d = F.P3(.02f, .26f, s * .002f); if (Vector3.Cross(b - a, c - a).y * s > 0) g.QuadAuto(a, b, c, d, Hx(0x8a929b)); else g.QuadAuto(d, c, b, a, Hx(0x8a929b)); } }
            else if (k == "phone") { F.Box(g, .02f, .035f, -.036f, .036f, -.36f, -.22f, pBlack); F.Box(g, .014f, .02f, -.032f, .032f, -.355f, -.225f, Hx(0x8fb4d0, NIGHTLIT)); }
            else if (k == "glass") F.Cyl(g, .05f, 0, -.34f, .035f, .13f, Hx(0xc98a2a, GLASS), 8, 1.2f);
            else if (k == "shovel") { F.Box(g, .04f, .07f, -.015f, .015f, -1.0f, .35f, pWood); F.Box(g, .035f, .075f, -.1f, .1f, -1.28f, -1.0f, pSteel); }
            else if (k == "guitar") { Ell(.17f, 0, 0, .06f, .2f, .17f, Hx(0xa8662f, GLOSS)); Ell(.17f, .22f, .06f, .055f, .15f, .13f, Hx(0xa8662f, GLOSS)); F.Box(g, .17f, .21f, -.75f, -.1f, -.02f, .03f, Hx(0x3a2a20)); }
            else if (k.StartsWith("bike")) BikeFull(g, new Fr(0, 0, 0, 1, 1, 0), Hx(k == "bike0" ? 0x2a2c30 : k == "bike1" ? 0x2f6a7a : 0xb8452f, GLOSS));
            return lifeM[k] = g.ToMesh();
        }
    }
}
