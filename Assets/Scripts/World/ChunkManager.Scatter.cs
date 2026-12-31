using System.Collections.Generic;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: kurallı ayrıntı katmanı (GPU instancing). Hiçbir şey boşluğa serpilmez; her ayrıntının bir sebebi vardır: yaprak ağacın altında ve oluğa süpürülmüş,
    /// ot duvar dibinde ve bordür derzinde, çöp dükkân/durak/kutu çevresinde, korkuluk ışıklı kavşakta, kum kutusu banliyöde, klima ve sayaç arka cephede, flama taş cephede.
    /// Yürüyüş çizgisi (v ≈ 1,5 m) boş kalır; çarpışması olan eşya önce Free/Vacant'tan geçer. Hepsi konumdan (Geo.TH) türer, blok rastgelesini (Rng) tüketmez.
    /// </summary>
    public partial class ChunkManager
    {
        /// <summary>Test: tür başına konan ayrıntı sayısı.</summary>
        public static readonly Dictionary<string, int> ScatterN = new Dictionary<string, int>();
        sealed class Def { public int n; public float far; public System.Action<Ctx, Fr, int> mk; }
        static Dictionary<string, Def> defs;

        static void Put(Ctx x, string key, float px, float y, float pz, float vx, float vz, float s = 1, Vector4? tint = null, float sy = 0, float pitch = 0)
        {
            if (key is "yaprak" or "ot" or "cop" && Mathf.Abs(Net.GY(px, pz) - y) > .2f) return;   // kaldırım köşesinden yola taşan ya da rampanın içinde kalan
            if (Geo.Cuts != null && Geo.CutPt(px, pz, .3f)) return; defs ??= Defs(); var d = defs[key]; int vr = d.n == 1 ? 0 : (int)(Geo.TH(px, pz, 941) * d.n); string k = key + "~" + vr;
            if (!shared.TryGetValue(k, out var p)) shared[k] = p = Capture(k, vr, false, (c, F) => d.mk(c, F, vr), d.far, q => { q.detail = d.far <= Instancing.DETAIL; if (!q.detail) CapFar(q, d.far); });
            x.ins.Add(p, Mtx(px, y, pz, vx, vz, s, sy > 0 ? sy : s, pitch), Mathf.Max(s, sy), tint ?? Wear(px, pz), .62f + .38f * Geo.TH(px, pz, 942)); ScatterN[key] = ScatterN.TryGetValue(key, out int q) ? q + 1 : 1;
        }
        static void CapFar(Instancing.Proto p, float far) { for (int k = p.parts.Count - 1; k >= 0; k--) { var q = p.parts[k]; if (q.d0 >= far) p.parts.RemoveAt(k); else { q.d1 = Mathf.Min(q.d1, far); p.parts[k] = q; } } }
        static void Put(Ctx x, string key, Fr F, float u, float v, float y, float yaw = 0, float s = 1, Vector4? tint = null, float sy = 0, float pitch = 0)
        {   // yaw: duvara/yola göre dönüş; 0: modelin +v'si çerçevenin v'si
            var p = F.P(u, v); float c = Mathf.Cos(yaw), k = Mathf.Sin(yaw); Put(x, key, p.x, y, p.y, F.vx * c + F.ux * k, F.vz * c + F.uz * k, s, tint, sy, pitch);
        }
        static void Spin(Ctx x, string key, float px, float y, float pz, float s = 1, Vector4? tint = null) { float a = Geo.TH(px, pz, 943) * Mathf.PI * 2; Put(x, key, px, y, pz, Mathf.Cos(a), Mathf.Sin(a), s, tint); }
        static Vector4 Dye(int hex, float k = 1) { var c = Ct.Hex(hex); return new Vector4(c.r * k, c.g * k, c.b * k, 0); }
        static readonly int[] LEAFC = { 0xb98a3a, 0x9a6a2c, 0xc7a24a, 0x7f7a38, 0x8a5226, 0xa79a52 }, FLAGC = { 0x1f3a6b, 0xa8232c, 0x2f5a44, 0xd8d2c2, 0x5a2f4a };
        static Vector4 LeafDye(float px, float pz) => Dye(LEAFC[(int)(Geo.TH(px, pz, 944) * LEAFC.Length)], .8f + .35f * Geo.TH(px, pz, 945));

        // =====================================================================
        //  modeller (F.o yerde, +v duvara / kaldırıma doğru)
        // =====================================================================
        static Dictionary<string, Def> Defs()
        {
            var D = new Dictionary<string, Def>(); void A(string k, int n, float far, System.Action<Ctx, Fr, int> mk) => D[k] = new Def { n = n, far = far, mk = mk }; const float NEAR = Instancing.DETAIL; Color W(float a = 1) => new Color(1, 1, 1, a);
            // ---- bitki ----
            A("yaprak", 4, 34, (x, F, v) =>
            {   // dökülmüş yapraklar: ,6 m'lik gevşek öbek, her biri hafif eğik
                for (int k = 0; k < 16; k++)
                {
                    float h1 = Geo.TH(F.ox + k, 3, 1), h2 = Geo.TH(F.ox + k, 5, 2), h3 = Geo.TH(F.ox + k, 7, 3), r = .62f * Mathf.Sqrt(h1), a = h2 * 6.28f, b = h3 * 6.28f, s = .035f + .025f * h1; var o = F.P3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, .006f + .012f * h3);
                    var e = new Vector3(Mathf.Cos(b), (h1 - .5f) * .5f, Mathf.Sin(b)) * s; var f = new Vector3(-Mathf.Sin(b), (h2 - .5f) * .5f, Mathf.Cos(b)) * s * .7f; float t = .75f + .35f * h2; x.pt.QuadAuto(o - e, o - f, o + e, o + f, W() * t); if (Vector3.Cross(-f + e, e * 2).y < 0) { x.pt.QuadAuto(o + f, o + e, o - f, o - e, W() * t); }
                }
            });
            A("ot", 4, NEAR, (x, F, v) => { var c = Ct.Hex(v < 2 ? 0x5d8a3c : 0x77823f); x.T.Sprig(F.ox, .03f, F.oz, .09f + .03f * v, .06f, 4 + v, .085f, c); });
            A("hindiba", 3, NEAR, (x, F, v) => { x.T.Sprig(F.ox, .03f, F.oz, .12f, .05f, 5, .1f, Ct.Hex(0x4f7d35)); var c = Hx(v == 2 ? 0xe9e6da : 0xe8c02e); for (int k = 0; k < 3; k++) { float a = k * 2.1f + v; F.Box(x.pd, Mathf.Cos(a) * .06f - .004f, Mathf.Cos(a) * .06f + .004f, Mathf.Sin(a) * .06f - .004f, Mathf.Sin(a) * .06f + .004f, 0, .13f + .03f * k, Hx(0x6f8f45)); F.Cyl(x.pd, Mathf.Cos(a) * .06f, Mathf.Sin(a) * .06f, .13f + .03f * k, .02f, .012f, c, 6, 1.3f); } });
            int[] bl = { 0xe6e2f0, 0xd9b53a, 0x8f6fc0, 0xc9527a, 0xe8e4da }; A("kircicegi", 5, NEAR, (x, F, v) => { for (int k = 0; k < 3; k++) { float a = k * 2.2f + v; x.T.Flower(F.ox + Mathf.Cos(a) * .2f, .1f, F.oz + Mathf.Sin(a) * .2f, .13f, Ct.Hex(0x4f7f38), Ct.Hex(bl[v])); } });
            A("cali", 4, 150, (x, F, v) => { var c = Ct.Hex(v < 2 ? 0x44703a : v == 2 ? 0x5b7d3a : 0x3a5f3c); x.T.Bush(F.ox, .34f, F.oz, .55f, .42f, c); x.T.Bush(F.ox + .45f, .24f, F.oz + .2f, .4f, .3f, c); if (v % 2 == 0) x.T.Bush(F.ox - .4f, .2f, F.oz + .25f, .34f, .26f, c); });
            A("sepet", 3, 90, (x, F, v) => { F.Box(x.pd, -.012f, .012f, -.42f, 0, .5f, .525f, pBlack); foreach (int s in new[] { -1, 1 }) F.Box(x.pd, s * .13f - .004f, s * .13f + .004f, -.4f, -.39f, .06f, .5f, pBlack); F.Cyl(x.pd, 0, -.4f, -.14f, .1f, .16f, pSoil, 8, 1.8f); x.T.Sprig(F.ox, .06f, F.oz - .4f, .2f, .13f, 8, .15f, Ct.Hex(0x4c7a38)); x.T.Sprig(F.ox, .12f, F.oz - .4f, .2f, .1f, 7, .11f, Ct.Hex(v == 0 ? 0xc93f5a : v == 1 ? 0xe9e2ee : 0x8a63b8)); });
            A("kutuk", 1, 120, (x, F, v) => { var c = Hx(0x5f4c38); for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4, b = a + Mathf.PI / 4; Vector3 P(float an, float u) => F.P3(u, Mathf.Cos(an) * .2f, .18f + Mathf.Sin(an) * .2f); x.pd.QuadAuto(P(a, -.9f), P(b, -.9f), P(b, .9f), P(a, .9f), c); x.pd.QuadAuto(P(a, .9f), P(b, .9f), P(b, -.9f), P(a, -.9f), c); } foreach (int s in new[] { -1, 1 }) Disc(x.pd, F.P3(s * .9f, 0, .18f), new Vector2(s, 0), .2f, Hx(0xb59a72), 8); });
            // ---- çöp ----
            A("cop", 6, 26, (x, F, v) =>
            {
                var g = x.pd; if (v == 0) { F.Box(g, -.05f, .05f, -.035f, .035f, 0, .07f, Hx(0xd9d4c8)); F.Box(g, .05f, .056f, -.036f, .036f, 0, .072f, Hx(0x5b3b28)); }          // yan yatmış karton bardak
                else if (v == 1) { F.Cyl(g, 0, 0, 0, .033f, .045f, Hx(0xb23a34, GLOSS), 8); F.Cyl(g, 0, 0, .045f, .033f, .004f, pSteel, 8); }                                     // ezilmiş kutu
                else if (v == 2) { F.Top(g, -.11f, .1f, -.08f, .08f, .008f, Hx(0xe2ded2)); F.Top(g, .02f, .17f, .02f, .15f, .014f, Hx(0xcfcabd)); }                              // kâğıt
                else if (v == 3) { F.Box(g, -.1f, .1f, -.03f, .03f, 0, .05f, Hx(0x8fb0b8, GLASS)); F.Box(g, .1f, .125f, -.012f, .012f, .012f, .036f, Hx(0x2f6fa0)); }             // pet şişe
                else if (v == 4) { for (int k = 0; k < 6; k++) { float a = Geo.TH(k, 1, 9) * .5f - .25f, b = Geo.TH(k, 2, 9) * .4f - .2f; F.Box(g, a - .012f, a + .012f, b - .004f, b + .004f, 0, .008f, Hx(0xd8c9a8)); } }   // izmaritler
                else { F.Box(g, -.09f, .09f, -.07f, .07f, 0, .035f, Hx(0xc9a26a)); F.Top(g, -.06f, .05f, -.05f, .04f, .037f, Hx(0xb8452f)); }                                    // yemek kutusu
            });
            // ---- kaldırım ----
            A("korkuluk", 1, 260, (x, F, v) =>
            {   // yaya korkuluğu: 2 m panel, galvaniz çubuklar
                var g = x.pr; foreach (float u in new[] { -.97f, .97f }) F.Box(g, u - .025f, u + .025f, -.025f, .025f, 0, 1.05f, pGalv); F.Box(g, -1, 1, -.022f, .022f, 1.0f, 1.05f, pGalv); F.Box(g, -1, 1, -.015f, .015f, .14f, .17f, pGalv); F.Box(g, -1, 1, -.015f, .015f, .84f, .87f, pGalv);
                for (int k = 1; k < 14; k++) { float u = -.97f + k * 1.94f / 14; F.Box(g, u - .007f, u + .007f, -.007f, .007f, .17f, .84f, pGalv); }
            });
            A("kumkutusu", 1, 150, (x, F, v) => { var g = x.pd; var c = Hx(0xd9a81f, .75f); F.Box(g, -.42f, .42f, -.24f, .24f, 0, .52f, c); F.Box(g, -.46f, .46f, -.28f, .27f, .52f, .6f, Mul2(c, .9f)); F.Box(g, -.36f, .36f, -.24f, .2f, .6f, .66f, Mul2(c, .95f)); Txt(x, "GRIT", F.P3(0, -.245f, .3f), new Vector2(0, -1), .4f, .13f, Hx(0x1a1a1a)); });
            A("motosiklet", 3, 200, (x, F, v) =>
            {   // u boyunca ~1,8 m, sola yatık değil: orta ayakta
                var g = x.pr; var t = x.pt; bool sc = v != 1; float R = sc ? .23f : .3f, wb = sc ? .6f : .68f; var cs = Met(0x7d8286, GLOSS, Geo.STEEL);
                foreach (float u in new[] { -wb, wb })
                {   // tekerlek: yuvarlak kesitli lastik, jant, göbek
                    for (int k = 0; k < 16; k++) { float p0 = k * Mathf.PI / 8, p1 = p0 + Mathf.PI / 8; for (int q = 0; q < 6; q++) { float q0 = q * Mathf.PI / 3, q1 = q0 + Mathf.PI / 3; Vector3 T(float p, float w) { float rr = R - .05f + .05f * Mathf.Cos(w); return F.P3(u + Mathf.Cos(p) * rr, .05f * Mathf.Sin(w), R + Mathf.Sin(p) * rr); } Out(g, T(p0, q0), T(p1, q0), T(p1, q1), T(p0, q1), F.P3(u + Mathf.Cos(p0 + .2f) * (R - .05f), 0, R + Mathf.Sin(p0 + .2f) * (R - .05f)), pTyre); } }
                    foreach (int s in new[] { -1, 1 }) { var n = new Vector2(0, s); Disc(g, F.P3(u, s * .02f, R), n, R - .085f, Hx(0x25272a, .7f), 14); for (int k = 0; k < 5; k++) { float an = k * 1.2566f; Rod(g, F.P3(u, s * .024f, R), F.P3(u + Mathf.Cos(an) * (R - .08f), s * .024f, R + Mathf.Sin(an) * (R - .08f)), .012f, cs); } }
                }
                if (sc)
                {   // scooter: ayaklık, ön siper, kabarık arka gövde
                    Ell(t, F, -.42f, 0, .56f, .36f, .15f, .2f, W(PAINT)); Ell(t, F, -.66f, 0, .6f, .16f, .11f, .12f, W(PAINT)); F.Box(t, -.2f, .34f, -.13f, .13f, .24f, .3f, W(PAINT)); Ell(t, F, wb, 0, R + .1f, .24f, .075f, .16f, W(PAINT));
                    for (int k = 0; k < 4; k++) { float y0 = .28f + k * .16f, y1 = y0 + .16f, u0 = .34f + .13f * (1 - k / 4f), u1 = .34f + .13f * (1 - (k + 1) / 4f); foreach (int s in new[] { -1, 1 }) { Vector3 a = F.P3(u0, 0, y0), b = F.P3(u1, 0, y1), c = F.P3(u1 - .06f, s * (.17f + .01f * k), y1), d = F.P3(u0 - .06f, s * (.17f + .01f * k), y0); t.QuadAuto(a, b, c, d, W(PAINT)); t.QuadAuto(d, c, b, a, W(PAINT)); } }
                    Ell(g, F, -.36f, 0, .78f, .34f, .13f, .07f, pBlack); Rod(g, F.P3(wb, 0, R), F.P3(.36f, 0, .98f), .028f, cs); Ell(t, F, .36f, 0, .98f, .1f, .12f, .09f, W(PAINT)); Disc(g, F.P3(.455f, 0, .98f), new Vector2(1, 0), .06f, Hx(0xd6dbe0, GLASS), 12); Rod(g, F.P3(-.3f, .13f, .3f), F.P3(-.8f, .15f, .34f), .04f, pIronD);
                    if (v == 2) { F.Box(g, -.98f, -.58f, -.2f, .2f, .84f, 1.22f, Hx(0x1f8f86, .8f)); F.Box(g, -.99f, -.57f, -.21f, .21f, 1.22f, 1.25f, pBlack); }
                }
                else
                {   // çıplak motosiklet: depo, motor bloğu, şasi boruları, egzoz
                    Ell(t, F, .14f, 0, .8f, .27f, .13f, .13f, W(PAINT)); Ell(g, F, -.26f, 0, .8f, .3f, .11f, .055f, pBlack); Ell(t, F, -.58f, 0, .82f, .16f, .075f, .06f, W(PAINT)); F.Box(g, -.16f, .2f, -.13f, .13f, .28f, .5f, Hx(0x3c3f42, GLOSS)); Ell(g, F, .06f, 0, .56f, .13f, .12f, .12f, cs);
                    foreach (int s in new[] { -1, 1 }) { Rod(g, F.P3(.42f, s * .06f, .82f), F.P3(-.2f, s * .1f, .4f), .018f, pBlack); Rod(g, F.P3(-.2f, s * .1f, .4f), F.P3(-wb, s * .07f, R), .022f, cs); Rod(g, F.P3(-.5f, s * .09f, .76f), F.P3(-.52f, s * .08f, .36f), .018f, cs); Rod(g, F.P3(wb, s * .07f, R), F.P3(.4f, s * .07f, .98f), .022f, cs); }
                    Rod(g, F.P3(.16f, .12f, .36f), F.P3(-.25f, .14f, .26f), .03f, pChrome); Rod(g, F.P3(-.25f, .14f, .26f), F.P3(-.78f, .16f, .4f), .042f, pChrome); Ell(t, F, wb, 0, R + .2f, .2f, .06f, .06f, W(PAINT)); Ell(g, F, .5f, 0, .9f, .08f, .09f, .09f, pBlack); Disc(g, F.P3(.582f, 0, .9f), new Vector2(1, 0), .075f, Hx(0xd6dbe0, GLASS), 12);
                }
                Rod(g, F.P3(.36f, -.33f, 1.04f), F.P3(.4f, 0, 1.02f), .015f, pBlack); Rod(g, F.P3(.36f, .33f, 1.04f), F.P3(.4f, 0, 1.02f), .015f, pBlack); foreach (int s in new[] { -1, 1 }) { Rod(g, F.P3(.38f, s * .2f, 1.03f), F.P3(.4f, s * .25f, 1.17f), .007f, pBlack); Ell(g, F, .4f, s * .26f, 1.19f, .012f, .055f, .035f, pBlack); }
                F.Box(g, -.86f, -.82f, -.06f, .06f, .6f, .66f, Hx(0x8e1015, GLASS)); Rod(g, F.P3(-.1f, -.1f, .26f), F.P3(-.05f, -.24f, .01f), .012f, pIronD);   // yan ayak
            });
            A("kirabisiklet", 3, 130, (x, F, v) => { BikeFull(x.pd, F, Hx(v == 0 ? 0x57b947 : v == 1 ? 0xd23a34 : 0x2f6fb0, GLOSS)); F.Box(x.pd, .4f, .62f, -.14f, .14f, .74f, .92f, pBlack); });
            A("hidrant", 1, 60, (x, F, v) => { Panel(x.pd, F.P3(0, -.012f, 0), new Vector2(0, -1), .2f, .26f, Hx(0xe2b81c, .8f)); Txt(x, "H", F.P3(0, -.016f, .03f), new Vector2(0, -1), .12f, .13f, Hx(0x141414)); });
            A("flama", 1, 170, (x, F, v) => { F.Box(x.pd, -.012f, .012f, -.72f, 0, 1.28f, 1.3f, pBlack); F.Box(x.pd, -.012f, .012f, -.72f, 0, 0, .02f, pBlack); F.Box(x.pt, -.008f, .008f, -.7f, -.12f, .03f, 1.28f, W()); F.Box(x.pt, -.01f, .01f, -.7f, -.12f, .2f, .34f, W() * .72f); });
            // ---- cephe ----
            A("kamera", 1, 60, (x, F, v) => { var g = x.pd; F.Box(g, -.05f, .05f, -.03f, 0, -.05f, .05f, pWhite); F.Box(g, -.015f, .015f, -.2f, 0, -.015f, .015f, pWhite); F.Box(g, -.045f, .045f, -.42f, -.12f, -.1f, -.02f, pWhite); F.Box(g, -.035f, .035f, -.425f, -.42f, -.09f, -.03f, pGlass); });
            A("bayrak", 1, 220, (x, F, v) =>
            {   // 45° direk, sarkan bez
                Vector3 P(float t, float w) => F.P3(w, -t * .72f, t * .72f); var g = x.pd; for (int s = 0; s < 4; s++) { float a = s * Mathf.PI / 2 + .78f, b = a + Mathf.PI / 2; Vector3 O(float an) => new Vector3(Mathf.Cos(an), Mathf.Sin(an) * .7f, Mathf.Sin(an) * .7f) * .025f; g.QuadAuto(P(0, 0) + O(b), P(0, 0) + O(a), P(2.2f, 0) + O(a), P(2.2f, 0) + O(b), pWhite); g.QuadAuto(P(0, 0) + O(a), P(0, 0) + O(b), P(2.2f, 0) + O(b), P(2.2f, 0) + O(a), pWhite); }
                for (int k = 0; k < 5; k++) { float t0 = .85f + k * .25f, t1 = t0 + .25f, w0 = .05f * Mathf.Sin(k * 1.9f), w1 = .05f * Mathf.Sin((k + 1) * 1.9f); Vector3 a = P(t0, w0), b = P(t1, w1), c = b - Vector3.up * 1.05f + F.P3(w1, 0, 0) - F.P3(0, 0, 0), d = a - Vector3.up * 1.05f; var cl = W() * (.86f + .14f * Mathf.Cos(k * 1.9f)); cl.a = 1; x.pt.QuadAuto(a, b, c, d, cl); x.pt.QuadAuto(d, c, b, a, cl); }
            });
            string[] TB = { "TO LET", "FOR SALE", "SOLD", "LET BY" }; A("emlak", 4, 150, (x, F, v) =>
            {
                var c = Hx(v == 0 ? 0x1f4a7a : v == 1 ? 0xb5282e : v == 2 ? 0x2e6a45 : 0x2b2b30); F.Box(x.pd, -.02f, .02f, -.95f, 0, .3f, .34f, pWhite); F.Box(x.pd, -.02f, .02f, -.9f, -.2f, -.3f, .3f, c); F.Box(x.pd, -.022f, .022f, -.9f, -.2f, -.3f, -.12f, pWhite);
                foreach (int s in new[] { -1, 1 }) { Txt(x, TB[v], F.P3(s * .026f, -.55f, .08f), new Vector2(s, 0), .58f, .15f, Color.white); Txt(x, "Penrose & Co", F.P3(s * .028f, -.55f, -.21f), new Vector2(s, 0), .54f, .08f, Hx(0x202020)); }
            });
            A("klima", 2, 130, (x, F, v) => { var g = x.pd; var c = Hx(v == 0 ? 0xd3d2cb : 0xb9b8b0, .8f); F.Box(g, -.4f, .4f, -.42f, -.1f, 0, .56f, c); var o = F.P3(-.12f, -.424f, .28f); Disc(g, o, new Vector2(0, -1), .22f, pIronD, 14); Disc(g, Off(o, new Vector2(0, -1), .004f), new Vector2(0, -1), .06f, c, 8); for (int k = 0; k < 4; k++) F.Box(g, -.34f, .1f, -.432f, -.426f, .1f + k * .12f, .108f + k * .12f, c); foreach (float u in new[] { -.3f, .3f }) F.Box(g, u - .02f, u + .02f, -.44f, 0, -.05f, 0, pGalv); F.Box(g, .4f, .43f, -.2f, -.16f, -.6f, .3f, pWhite); });
            A("baca", 1, 50, (x, F, v) => { var g = x.pd; F.Box(g, -.09f, .09f, -.012f, 0, -.09f, .09f, pWhite); var o = F.P3(0, -.02f, 0); for (int k = 0; k < 8; k++) { float a = k * .785f, b = a + .785f; Vector3 P(float an, float w) => F.P3(Mathf.Cos(an) * .055f, w, Mathf.Sin(an) * .055f); g.QuadAuto(P(a, 0), P(a, -.16f), P(b, -.16f), P(b, 0), pWhite); g.QuadAuto(P(b, 0), P(b, -.16f), P(a, -.16f), P(a, 0), pWhite); } Disc(g, F.P3(0, -.155f, 0), new Vector2(0, -1), .055f, pIronD, 8); });   // kombi bacası
            A("menfez", 2, 50, (x, F, v) => { var g = x.pd; float w = v == 0 ? .11f : .2f; F.Front(g, -w, w, -.012f, -.08f, .08f, Hx(v == 0 ? 0x8a5a44 : 0xb9b8b0)); for (int k = 0; k < 3; k++) F.Front(g, -w + .02f, w - .02f, -.015f, -.055f + k * .045f, -.035f + k * .045f, pIronD); });
            A("sayac", 1, 70, (x, F, v) => { var g = x.pd; F.Box(g, -.2f, .2f, -.12f, 0, 0, .54f, Hx(0xe3e1d8, .8f)); F.Front(g, -.17f, .17f, -.124f, .03f, .51f, Hx(0xd2d0c6, .8f)); F.Front(g, .1f, .13f, -.128f, .24f, .29f, pIronD); });
            A("boru", 2, 160, (x, F, v) => { var g = x.pd; F.Box(g, -.05f, .05f, -.14f, -.04f, 0, 1, v == 0 ? Hx(0x26292b, .8f) : Hx(0x8b8f8c, .85f)); });
            A("canak", 1, 110, (x, F, v) => { var g = x.pd; F.Box(g, -.02f, .02f, -.28f, 0, -.02f, .02f, pSteel); var o = F.P3(.05f, -.3f, .06f); var n = new Vector2(.35f, -.937f); Disc(g, o, n, .3f, Hx(0xb9bcbe, .8f), 12); Disc(g, Off(o, n, -.02f), -n, .3f, Hx(0x8a8d90, .8f), 12); F.Box(g, .1f, .13f, -.52f, -.3f, .02f, .04f, pSteel); });
            A("aplik", 1, 120, (x, F, v) => { F.Box(x.pd, -.13f, .13f, -.09f, 0, -.07f, .07f, pBlack); F.Box(x.pd, -.1f, .1f, -.1f, -.088f, -.045f, .045f, Hx(0xfff0cf, NIGHTLIT)); });
            A("gunespaneli", 1, 220, (x, F, v) => { var g = x.pr; for (int a = 0; a < 2; a++) for (int b = 0; b < 3; b++) { float u = -1.55f + b * 1.05f, w = -1.65f + a * 1.65f; F.Box(g, u, u + 1f, w, w + 1.6f, .08f, .12f, pSteel); F.Top(g, u + .03f, u + .97f, w + .03f, w + 1.57f, .124f, Hx(0x141c2e, GLASS)); F.Top(g, u + .49f, u + .51f, w + .03f, w + 1.57f, .126f, Hx(0x3a4458, GLOSS)); } });
            return D;
        }

        // =====================================================================
        //  ağaçların çevresi
        // =====================================================================
        /// <summary>Çimenlikteki ağaç: dibinde uzun ot, tacın izdüşümünde dökülmüş yaprak; parkta seyrek çalı ve kır çiçeği.</summary>
        static void Under(Ctx x, float px, float y, float pz, float s)
        {
            float h = Geo.TH(px, pz, 946); float gy = x.green ? Mathf.Max(y, .295f) : y; int nl = h < .35f ? 1 : h < .8f ? 2 : 3; for (int k = 0; k < nl; k++) { float a = (h + k * .37f) * 6.28f, r = .8f + 1.1f * Geo.TH(px + k, pz, 947) * s, qx = px + Mathf.Cos(a) * r, qz = pz + Mathf.Sin(a) * r; if (OffPath(x, qx, qz, .7f)) Spin(x, "yaprak", qx, gy + .012f, qz, .9f + .5f * h, LeafDye(qx, qz)); }
            if (!x.green) return; for (int k = 0; k < 3; k++) { float a = (h * 3 + k * .33f) * 6.28f; Spin(x, "ot", px + Mathf.Cos(a) * .5f, gy, pz + Mathf.Sin(a) * .5f, 1.2f + h); }
            float b = Geo.TH(px, pz, 948), an = b * 40, d = 1.5f + b, bx = px + Mathf.Cos(an) * d, bz = pz + Mathf.Sin(an) * d; if (!OffPath(x, bx, bz, 1.1f)) return;
            if (b < .2f) Spin(x, "cali", bx, gy, bz, .8f + 2 * b); else if (b < .55f) for (int k = 0; k < 4; k++) Spin(x, "kircicegi", bx + (Geo.TH(bx + k, bz, 949) - .5f) * 1.8f, gy, bz + (Geo.TH(bx, bz + k, 949) - .5f) * 1.8f, .8f + .5f * Geo.TH(bx - k, bz, 950)); else if (b > .95f && x.i * x.i + x.j * x.j > 4) Spin(x, "kutuk", bx, gy, bz);
        }
        /// <summary>Küçük parkta çakıl yolların ve oyun alanının dışında mı; başka çimenlikte yalnız blok içinde.</summary>
        static bool OffPath(Ctx x, float px, float pz, float m)
        {
            if (!x.green) return true; float cx = x.ax + x.A / 2, cz = x.az + x.A / 2; if (px < x.ax + m || pz < x.az + m || px > x.ax + x.A - m || pz > x.az + x.A - m) return false; if (mkAve.Count > 0 && MinSegD(mkAve, px, pz) < RW + SW + m) return false; if (mkWater && WetD(px, pz) < 1 + m) return false;
            return Mathf.Abs(px - cx) > 1.3f + m && Mathf.Abs(pz - cz) > 1.3f + m && Hypot(px - cx, pz - cz) > 8.4f + m && (Mathf.Abs(px - x.ax - x.A * .2f) > 4.4f + m || Mathf.Abs(pz - x.az - x.A * .22f) > 3.6f + m);
        }
        /// <summary>Kaldırım ağacı: ızgarada ot, çevrede ve olukta yaprak.</summary>
        static void UnderStreet(Ctx x, Fr F, float s)
        {
            float h = Geo.TH(F.ox, F.oz, 951); if (h < .7f) Put(x, "ot", F, (h - .35f) * .7f, .3f, .255f, h * 9, .9f); if (h > .25f) { var p = F.P(h - .5f, .75f); Spin(x, "yaprak", p.x, .262f, p.y, 1, LeafDye(p.x, p.y)); }
            for (int k = 0; k < 3; k++) { float u = (k - 1) * 1.1f + h * .6f - .3f; if (Geo.TH(F.ox + k, F.oz, 952) < .6f) { var p = F.P(u, -.7f - .22f); Put(x, "yaprak", F, u, -.98f, .012f, 0, .75f, LeafDye(p.x, p.y)); } }   // olukta (ağaç v = ,7'de)
        }
        /// <summary>Lamba direği eki: merkezdeki fenerlerde asma çiçek sepeti, çarşı sokağındaki direklerde semt flaması.</summary>
        static void LampExtras(Ctx x, Fr F, float y, bool heritage)
        {
            if (x.cap) return; float h = Geo.TH(x.i * 64, x.j * 64, 953), q = Geo.TH(F.ox, F.oz, 954);   // blokça karar: bütün sokak birlikte süslenir
            if (heritage) { if (h < .55f) foreach (int s in new[] { -1, 1 }) Put(x, "sepet", F, s * .08f, 0, y + 2.55f, s * Mathf.PI / 2); }
            else if (h < .3f && !Suburb(x.i, x.j) && District(x.i, x.j) > .42f && q < .85f) Put(x, "flama", F, 0, 0, y + 3.5f, Mathf.PI, 1, Dye(FLAGC[(int)(Geo.TH(x.i * 64, x.j * 64, 955) * FLAGC.Length)]));   // flama kaldırım tarafına değil yola paralel düzlemde
        }

        // =====================================================================
        //  kaldırım ve oluk
        // =====================================================================
        /// <summary>Bir blok kenarının ayrıntıları. free: SidewalkDetail'in yer denetimi (su, cadde, durak, istasyon).</summary>
        static void KerbScatter(Ctx x, Fr F, float w, bool suburb, bool shop, bool bay, bool park, bool j0, bool j1, bool sig0, bool sig1, float dn, System.Func<float, float, float, bool> free)
        {
            float H(int k) => Geo.TH(F.ox + F.vx * 3, F.oz + F.vz * 3, 960 + k); bool tree = false; const float G = .255f;
            // ışıklı kavşak: geçidin blok tarafında yaya korkuluğu (geçit ağzı açık kalır), yalnız yoğun semtte ve cepsiz kenarda
            for (int e = 0; e < 2; e++)
                if ((e == 0 ? sig0 : sig1) && dn > .42f && !bay && H(e) < .6f)
                    for (int k = 0; k < 2; k++) { float t = CW1 - RW + 1.9f + k * 2.02f, u = e == 0 ? t : w - t; if (free(u, .3f, 1) && Vacant(x, F, u - 1, u + 1, .24f, .36f)) { Put(x, "korkuluk", F, u, .3f, .25f); x.cols.Add(F.Hit(u - 1, u + 1, .27f, .33f, 1.3f)); } }
            // kum kutusu: banliyöde, kavşak yakınında, bina/bahçe tarafında
            if (suburb && H(2) < .22f) { float u = H(3) < .5f ? 8.5f : w - 8.5f; if (free(u, 2.55f, .6f) && Vacant(x, F, u - .5f, u + .5f, 2.25f, 2.85f)) { Put(x, "kumkutusu", F, u, 2.55f, .25f); x.cols.Add(F.Hit(u - .46f, u + .46f, 2.27f, 2.82f, .9f)); } }
            // bırakılmış kiralık bisiklet: çarşı/yoğun semt, bordür şeridinde yola paralel
            if (!suburb && dn > .4f) for (int k = 0; k < 2; k++) { if (H(4 + k) > .3f) continue; float u = 9 + (w - 18) * H(6 + k); if (free(u, .62f, 1) && Vacant(x, F, u - .95f, u + .95f, .35f, .9f)) { Put(x, "kirabisiklet", F, u, .62f, .25f, (H(8 + k) - .5f) * .3f); x.cols.Add(F.Hit(u - .85f, u + .85f, .5f, .74f, 1.25f)); } }
            // oluk: yaprak ve kum rüzgârla bordüre süpürülür; bordür derzinde ot (seyrek sokakta daha çok)
            foreach (var c in x.cols) if (c.hw < .21f && c.h == 4) { tree = true; break; }
            float un = .55f + .9f * Unkempt(x.i, x.j);
            for (float t = 4; t < w - 4; t += 2.7f)
            {
                float a = Geo.TH(F.ox + F.ux * t, F.oz + F.uz * t, 970), u = t + a * 2, b = Geo.TH(F.ox + F.ux * t, F.oz + F.uz * t, 971); if (!free(u, .3f, .3f)) continue; var p = F.P(u, -.25f);
                if (b < (tree || park ? .42f : .12f) * un) Put(x, "yaprak", F, u, -.26f, .012f, 0, .55f + .35f * a, LeafDye(p.x, p.y));
                if (b > 1 - (suburb ? .28f : dn > .55f ? .05f : .16f) * un) Put(x, "ot", F, u, .235f, .25f, a * 6, .55f + .4f * a);
                if (shop && b > .5f && b < .5f + .17f * un) Put(x, "cop", F, u, a < .5f ? -.2f : .35f + a * .3f, a < .5f ? .004f : G, a * 9);
            }
        }
        /// <summary>Dörtgeni içerideki q noktasından dışa baktır.</summary>
        static void Out(Geo g, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 q, Color col) { if (Vector3.Dot(Vector3.Cross(c - a, d - b), (a + b + c + d) / 4 - q) < 0) g.QuadAuto(d, c, b, a, col); else g.QuadAuto(a, b, c, d, col); }
        static void Rod(Geo g, Vector3 a, Vector3 b, float r, Color col)
        {
            var d = (b - a).normalized; var s = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var t = Vector3.Cross(d, s);
            for (int k = 0; k < 6; k++) { float p = k * Mathf.PI / 3, w = p + Mathf.PI / 3; Vector3 u = (s * Mathf.Cos(p) + t * Mathf.Sin(p)) * r, v = (s * Mathf.Cos(w) + t * Mathf.Sin(w)) * r; Out(g, a + u, b + u, b + v, a + v, (a + b) / 2, col); }
        }
        /// <summary>Elipsoit gövde parçası.</summary>
        static void Ell(Geo g, Fr F, float u, float v, float y, float ru, float rv, float ry, Color col)
        {
            var o = F.P3(u, v, y); Vector3 P(float t, float p) => F.P3(u - Mathf.Cos(t) * ru, v + Mathf.Sin(t) * Mathf.Cos(p) * rv, y + Mathf.Sin(t) * Mathf.Sin(p) * ry);
            for (int a = 0; a < 6; a++) for (int b = 0; b < 10; b++) { float t0 = a * Mathf.PI / 6, t1 = t0 + Mathf.PI / 6, p0 = b * Mathf.PI / 5, p1 = p0 + Mathf.PI / 5; if (a == 0) Out(g, P(t0, p0), P(t1, p0), P(t1, p1), P((t0 + t1) / 2, (p0 + p1) / 2), o, col); else Out(g, P(t0, p0), P(t1, p0), P(t1, p1), P(t0, p1), o, col); }
        }
        /// <summary>Çöp kutusu, büfe, bank çevresi: ıskalanmış çöpler.</summary>
        static void Litter(Ctx x, Fr F, int n, float r) { for (int k = 0; k < n; k++) { float a = Geo.TH(F.ox + k, F.oz, 975) * 6.28f, d = r * (.6f + .8f * Geo.TH(F.ox, F.oz + k, 976)); Put(x, "cop", F, Mathf.Cos(a) * d, Mathf.Sin(a) * d * .45f, .255f, a * 3); } }
        /// <summary>Boş park cebinde yan yana motosikletler (yola dik). F.o bordürde, u cep boyunca; v = −1,05 cebin ortası.</summary>
        static void Motorbikes(Ctx x, Fr F)
        {
            int n = 2 + (int)(Geo.TH(F.ox, F.oz, 977) * 2.99f); int[] C = { 0x9a1f24, 0x1d1f22, 0x2a4a7a, 0xd8d6ce, 0x35503a, 0xc07a1f };
            for (int k = 0; k < n; k++) { float u = (k - (n - 1) / 2f) * 1.0f, h = Geo.TH(F.ox + k, F.oz, 978); Put(x, "motosiklet", F, u, -1.02f, .0f, Mathf.PI / 2 + (h - .5f) * .16f, 1, Dye(C[(int)(h * 5.99f)])); }
            var c = F.Hit(-n * .5f, n * .5f, -1.95f, -.1f, 1.1f); c.car = true; x.cols.Add(c);
        }

        // =====================================================================
        //  cepheler
        // =====================================================================
        /// <summary>Duvar dibi ve kat arası bandı: bant pencere lentosu ile üst denizlik arasındadır, hiçbir ayrıntı cama binmez.</summary>
        static void WallScatter(Ctx x, Bld b, BFace f, int q)
        {
            if (b.tower || b.plainFront || b.cw > 0 || f.len < 2.6f) return; var F = f.F; float L = f.len; float H(int k) => Geo.TH(b.cx + q * 7.3f, b.cz + L, 980 + k); bool old = b.st <= VICT || b.st == WARE; float un = .5f + Unkempt(x.i, x.j);
            if (f.kind == 1)
            {
                // duvar dibi otu ve biriken yaprak: dükkân önünde yok
                if (!f.shop) for (float t = .4f; t < L - .4f; t += 1.3f) { float a = Geo.TH(F.ox + F.ux * t, F.oz + F.uz * t, 990), r = Geo.TH(F.ox + F.ux * t, F.oz + F.uz * t, 991); if (a < (old ? .26f : .1f) * un) Put(x, a < .04f ? "hindiba" : "ot", F, t + r, -.07f, b.yb, r * 6, .6f + .7f * r); else if (a > .95f) Put(x, "yaprak", F, t + r, -.3f, b.yb + .012f, 0, .5f, LeafDye(F.ox + t, F.oz)); }
                if (old) for (float t = 1.1f; t < L - .5f; t += 2.4f) if (Geo.TH(F.ox + t, F.oz + t, 992) < .5f && !f.shop) Put(x, "menfez", F, t, 0, b.yb + .28f);   // döşeme altı havalandırma tuğlası
                float y = b.fy[1] + .12f; if (b.n < 2) return;
                if (f.main && b.st <= POST && b.st != STON && H(0) < .09f) Put(x, "emlak", F, L * (H(1) < .5f ? .3f : .7f), 0, y + .2f);
                else if (f.main && (b.st == STON || b.st == OFFI) && H(0) < .4f) { int n = L > 14 ? 3 : 1; var c = Dye(FLAGC[(int)(H(2) * FLAGC.Length)]); for (int k = 0; k < n; k++) Put(x, "bayrak", F, L * (k + 1) / (n + 1), 0, y, 0, 1, c); }
                if ((f.shop || b.st == STON || b.st == OFFI) && H(3) < .4f) Put(x, "kamera", F, H(4) < .5f ? .45f : L - .45f, 0, y + .15f);
                if (!f.shop && H(5) < .07f && b.st != STUC) Put(x, "hidrant", F, L - .28f, 0, 1.15f);
                return;
            }
            if (f.kind != 2) return;
            // avlu cephesi: tesisat burada durur. Pencere dizisi Rear ile aynı: eksenler st·(k+½), aralar boş
            int nb = Mathf.Max(1, JsRound(L / 3)); float st = L / nb;
            for (int k = 0; k <= nb; k++)
            {
                float u = Mathf.Clamp(st * k, .22f, L - .22f), h = Geo.TH(F.ox + k * 3.1f, F.oz, 995); if (h < .3f) Put(x, "boru", F, u, 0, b.yb, 0, 1, null, b.Top - b.yb); else if (h < .45f && k > 0 && k < nb && st > 2.4f) Put(x, "sayac", F, u, 0, b.yb + .35f);
                if (h > .9f && b.st != STON) Put(x, "canak", F, u, 0, b.Top - 1.1f); else if (h > .72f && h < .8f) Put(x, "aplik", F, u, 0, b.yb + 2.6f);
            }
            bool com = b.st >= STON || District(x.i, x.j) > .55f; for (int fl = 1; fl < b.n; fl++) for (int k = 0; k < nb; k++) { float h = Geo.TH(F.ox + k * 2.7f, F.oz + fl * 1.9f, 996), u = st * (k + .5f); if (h < (com ? .22f : .05f)) Put(x, "klima", F, u, 0, b.fy[fl] - .02f); else if (h > .82f) Put(x, "baca", F, u + .3f, 0, b.fy[fl] + .3f); }
        }
        /// <summary>Eğimli çatının güneye yakın yamacında güneş paneli. k: eğim, F: o yamacın saçağı.</summary>
        static void Solar(Ctx x, Bld b, float k, float top, float half)
        {
            if (half < 3.9f || b.w < 5.5f || Geo.TH(b.cx, b.cz, 998) > .14f) return; int q = b.f[0].F.vz < 0 ? 0 : 1; if (q == (b.f[0].kind == 1 ? 0 : b.f[1].kind == 1 ? 1 : -1)) return; var F = b.f[q].F;   // güneş şehrin +z yanında; sokak yamacında alınlık ve çatı pencereleri var, panel arka yamaca
            Put(x, "gunespaneli", F, b.w * .62f, half * .52f, top + half * .52f * k, 0, 1, null, 0, Mathf.Atan(k));
        }
    }
}
