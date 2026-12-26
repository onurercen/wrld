using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Bir insanın görünüşü (Unity'ye özel): boy, yapı, yaş, saç, kıyafet, taşıdıkları. PersonMesh bundan mesh kurar.
    /// Kıyafetler kombin olarak seçilir (renkler birbirine uyar); roller (işçi, kurye, iş insanı, turist) kendi kıyafetini giyer.
    /// </summary>
    public class Look
    {
        public enum Top { Tee, Shirt, Knit, Hoodie, Jacket, Coat, Puffer, Suit, Vest, Dress }
        public enum Leg { Jeans, Trousers, Shorts, Skirt, Leggings, Bare }
        public enum Hair { Bald, Short, Side, Bob, Long, Bun, Tail, Afro, Hijab, Beanie, Cap, Helmet, Bike }
        public float h = 1, w = 1; public bool fem, kid, tie, scarf, glasses, beard, apron, pack, satchel, headset, parcelPack; public int age;   // age: 0 genç, 1 orta, 2 yaşlı
        public Color skin, hairC, top, under, leg, shoe, extra; public Top t; public Leg l; public Hair hr; public int pat; public bool tintTop;
        public int hand;   // 0 boş, 1 bez çanta, 2 kâğıt alışveriş torbası, 3 evrak çantası, 4 kahve

        static readonly int[] SKN = { 0xf0c8a6, 0xe6b48e, 0xd9a07a, 0xc68a62, 0xa86f4c, 0x8a5a3c, 0x6b4430, 0x50321f }, HRC = { 0x1a1512, 0x2b1d14, 0x3e2a1c, 0x5c3f27, 0x8a6238, 0xc09a5c, 0x7a3b22, 0x16161a };
        static readonly int[] COATC = { 0x23262b, 0x2c3444, 0x6b5a45, 0xa88b62, 0x3c4238, 0x55514b, 0x7d2f2f, 0x8b8f94, 0x1d2a26, 0xc7b697 }, TEEC = { 0xe7e4dc, 0x2a2c30, 0x8c99a5, 0x44566b, 0x7f3a35, 0x5f6f55, 0xc9b28a, 0xb7c3cb, 0x9a6b5a, 0xd8cfc0 },
            KNITC = { 0x8d8578, 0x4d5a4a, 0x6f3d3a, 0x35435a, 0xb9a88a, 0xa0604a, 0x56585c, 0xd6cdbd }, LEGC = { 0x23262b, 0x33353a, 0x5a5248, 0x7b6d58, 0x2a3140, 0x4a4d50 }, JEANC = { 0x2b3a52, 0x3b4f6b, 0x59708c, 0x1f2836, 0x262a30 },
            SHOEC = { 0x1c1a19, 0x3a2a20, 0x5b4130, 0xd9d6cf, 0x2b2d31, 0xb9b4aa }, PUFC = { 0x1f2226, 0x2f4058, 0x7a2f2a, 0x4a5a3c, 0xb98a3a, 0x3d3a4e, 0xa8adb2 };

        static float R => Random.value;
        static Color P(int[] a, float al) { var c = Ct.Hex(a[Random.Range(0, a.Length)]); c.a = al; return c; }
        static Color H(int hex, float al = 1) { var c = Ct.Hex(hex); c.a = al; return c; }

        public static Look Any() => Any(R < .5f, R < .32f ? 0 : R < .72f ? 1 : 2);
        public static Look Any(bool fem, int age)
        {
            var o = Base(fem, age); float r = R;
            if (r < .16f) { o.t = Top.Coat; o.top = P(COATC, .7f); o.pat = R < .15f ? 2 : 0; }
            else if (r < .34f) { o.t = Top.Jacket; o.top = R < .3f ? P(JEANC, .5f) : R < .5f ? H(0x231f1d, .3f) : P(COATC, 1); }
            else if (r < .46f) { o.t = Top.Puffer; o.top = P(PUFC, .3f); o.pat = 4; }
            else if (r < .6f && age < 2) { o.t = Top.Hoodie; o.top = P(TEEC, 1); }
            else if (r < .74f) { o.t = Top.Knit; o.top = P(KNITC, .7f); o.pat = R < .18f ? 1 : 0; }
            else if (r < .84f) { o.t = Top.Shirt; o.top = P(TEEC, 1); o.pat = R < .3f ? 2 : R < .5f ? 3 : 0; }
            else if (fem && r < .94f) { o.t = Top.Dress; o.top = P(KNITC, 1); o.pat = R < .25f ? 1 : 0; }
            else { o.t = Top.Tee; o.top = P(TEEC, 1); o.pat = R < .25f ? 1 : 0; }
            o.under = P(TEEC, 1); r = R;
            if (o.t == Top.Dress) { o.l = R < .5f ? Leg.Leggings : Leg.Bare; o.leg = H(0x1d1e22); }
            else if (fem && r < .18f) { o.l = Leg.Skirt; o.leg = P(LEGC, 1); o.pat = o.pat == 2 ? 0 : o.pat; }
            else if (fem && r < .36f && age < 2) { o.l = Leg.Leggings; o.leg = H(0x1b1c20); }
            else if (r < .66f && age < 2) { o.l = Leg.Jeans; o.leg = P(JEANC, .5f); }
            else if (r > .95f && age == 0 && (o.t == Top.Tee || o.t == Top.Hoodie)) { o.l = Leg.Shorts; o.leg = P(LEGC, 1); }
            else { o.l = Leg.Trousers; o.leg = P(LEGC, 1); }
            o.scarf = (o.t == Top.Coat || o.t == Top.Jacket) && R < .35f; o.extra = P(KNITC, .7f);
            r = R; if (r < .16f && age < 2) o.pack = true; else if (r < .34f) o.satchel = true;
            r = R; if (r < .09f) o.hand = 1; else if (r < .2f) o.hand = 2; else if (r < .28f) o.hand = 4;
            if (age == 0 && R < .2f && o.hr != Hair.Hijab) o.headset = true;
            return o;
        }
        static Look Base(bool fem, int age)
        {
            int sk = Random.Range(0, SKN.Length); var o = new Look { fem = fem, age = age, skin = H(SKN[sk], .15f), hairC = P(sk > 4 ? new[] { 0x14110f, 0x1d1714 } : HRC, 0), shoe = P(SHOEC, .3f) };
            if (age == 2 || (age == 1 && R < .18f)) o.hairC = H(R < .5f ? 0xb9b6b0 : 0x86837e, 0);
            o.h = (fem ? .945f : 1.01f) + (R - .5f) * .1f - (age == 2 ? .025f : 0); o.w = .93f + R * R * .34f + (age > 0 ? .04f : 0); o.glasses = R < (age == 2 ? .55f : .2f);
            float r = R;
            if (fem) o.hr = r < .12f && sk > 1 ? Hair.Hijab : r < .3f ? Hair.Bob : r < .55f ? Hair.Long : r < .72f ? Hair.Bun : r < .86f ? Hair.Tail : r < .92f && sk > 4 ? Hair.Afro : Hair.Beanie;
            else { o.hr = r < .12f + .16f * age ? Hair.Bald : r < .62f ? Hair.Short : r < .8f ? Hair.Side : r < .86f && sk > 4 ? Hair.Afro : r < .93f ? Hair.Beanie : Hair.Cap; o.beard = R < .3f; }
            if (age == 2 && o.hr == Hair.Long) o.hr = Hair.Bob;
            return o;
        }
        public static Look Business() { var o = Base(R < .42f, R < .6f ? 1 : 0); o.t = Top.Suit; o.top = H(new[] { 0x23272f, 0x2b3345, 0x4b4e54, 0x1c1d20, 0x5d564c }[Random.Range(0, 5)]); o.pat = R < .3f ? 3 : 0; o.under = H(R < .7f ? 0xe9e8e4 : 0xb9c9da); o.tie = !o.fem && R < .6f; o.extra = H(new[] { 0x6b1f26, 0x26395a, 0x3f5a44 }[Random.Range(0, 3)]); o.l = o.fem && R < .4f ? Leg.Skirt : Leg.Trousers; o.leg = o.top; o.shoe = H(0x1c1816, .3f); o.hand = R < .3f ? 3 : R < .5f ? 4 : 0; o.satchel = o.hand == 0 && R < .4f; if (o.hr == Hair.Beanie || o.hr == Hair.Cap) o.hr = Hair.Short; return o; }
        public static Look Worker() { var o = Base(R < .15f, 1); o.t = Top.Vest; o.top = H(R < .7f ? 0xd8e02a : 0xf07a1c); o.under = H(0x2c3440); o.l = Leg.Trousers; o.leg = H(0x2f3540); o.shoe = H(0x5b4530, .3f); o.hr = Hair.Helmet; o.extra = H(R < .5f ? 0xe9e7e0 : 0xe8b82a, .3f); return o; }
        public static Look Courier() { var o = Base(R < .2f, 0); o.t = Top.Jacket; o.top = H(0x2a2d31); o.under = H(0x2a2d31); o.l = Leg.Leggings; o.leg = H(0x1b1c20); o.hr = Hair.Bike; o.extra = H(new[] { 0xe9e7e0, 0x2f6f8f, 0xc4452f, 0x202226 }[Random.Range(0, 4)], .3f); o.parcelPack = R < .65f; o.pack = !o.parcelPack && R < .6f; return o; }
        public static Look Keeper() { var o = Base(R < .5f, 1); o.t = Top.Shirt; o.top = P(TEEC, 1); o.l = Leg.Trousers; o.leg = H(0x2a2c30); o.apron = true; o.extra = H(new[] { 0x2f4a3a, 0x26303f, 0x6b2f2a, 0x3a332c }[Random.Range(0, 4)]); return o; }
        public static Look Tourist() { var o = Any(R < .5f, R < .6f ? 0 : 1); o.pack = R < .6f; o.satchel = !o.pack; o.hand = 0; if (R < .35f) o.hr = Hair.Cap; return o; }
        public static Look Kid() { var o = Any(R < .5f, 0); o.kid = true; o.h = .9f + R * .2f; o.w = 1; o.beard = o.satchel = o.scarf = o.headset = o.glasses = false; o.hand = 0; o.pack = R < .5f; if (o.t == Top.Coat || o.t == Top.Shirt) { o.t = Top.Puffer; o.top = P(PUFC, .3f); o.pat = 4; } if (o.hr == Hair.Bald || o.hr == Hair.Hijab) o.hr = Hair.Short; return o; }
        public static Look Jogger() { var o = Base(R < .5f, R < .7f ? 0 : 1); o.t = Top.Tee; o.top = P(PUFC, 1); o.l = R < .5f ? Leg.Leggings : Leg.Shorts; o.leg = H(0x1b1c20); o.shoe = H(0xd9d6cf, .3f); o.headset = R < .5f; if (o.hr == Hair.Long || o.hr == Hair.Bob) o.hr = Hair.Tail; return o; }

        /// <summary>Oyunun renk vererek kurduğu kişi (oyuncu, taksi yolcusu): düz tişört/kapüşonlu, gömlek rengi malzemeden boyanır.</summary>
        public static Look Fixed(int shirt, int pants, int skin, int hair) => new Look { skin = H(skin, .15f), hairC = H(hair, 0), t = Top.Hoodie, top = H(0xffffff), under = H(0xe9e6de), tintTop = true, l = Leg.Jeans, leg = H(pants, .5f), shoe = H(0xd9d6cf, .3f), hr = Hair.Short, h = 1.02f, w = 1.03f };
        public static Look Vip() => new Look { skin = H(0xe0b08c, .15f), hairC = H(0x3a2a1c, 0), t = Top.Suit, top = H(0x1b1e25), under = H(0xecebe6), tie = true, extra = H(0xa01c2c), l = Leg.Trousers, leg = H(0x1b1e25), shoe = H(0x14110f, .3f), hr = Hair.Side, glasses = true, h = 1.03f, w = 1.04f };

        // ---------- ortak görünüş havuzu: mesh sayısı sınırlı kalsın ----------
        static readonly Dictionary<string, List<PersonMesh>> pool = new Dictionary<string, List<PersonMesh>>();
        static readonly Dictionary<string, int> SIZE = new Dictionary<string, int> { { "any", 64 }, { "biz", 14 }, { "work", 6 }, { "cour", 6 }, { "keep", 8 }, { "tour", 12 }, { "kid", 10 }, { "jog", 6 }, { "old", 10 } };
        /// <summary>Role uygun hazır mesh; havuz dolana kadar yenisini üretir.</summary>
        public static PersonMesh Get(string role)
        {
            if (!pool.TryGetValue(role, out var L)) pool[role] = L = new List<PersonMesh>();
            if (L.Count >= SIZE[role]) return L[Random.Range(0, L.Count)];
            var k = role switch { "biz" => Business(), "work" => Worker(), "cour" => Courier(), "keep" => Keeper(), "tour" => Tourist(), "kid" => Kid(), "jog" => Jogger(), "old" => Any(R < .5f, 2), _ => Any() };
            var m = PersonMesh.Build(k); L.Add(m); return m;
        }
    }
}
