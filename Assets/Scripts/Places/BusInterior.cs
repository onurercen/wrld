using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// İki katlı otobüsün içi (JS: busInterior): alt kat, merdiven, üst kat, koltuklar, sarı tutunma direkleri, lambalar, oturan yolcular.
    /// Tek kopya kurulur, binilen otobüse takılır; o sırada otobüsün dış gövdesi gizlenir. Yerel koordinat JS'deki gibi (z ileri).
    /// </summary>
    public static class BusInterior
    {
        public class BSeat { public float x, z, y; public int deck; }
        public const float F1 = .45f, F2 = 2.45f, X = 1.25f;
        static GameObject g; public static readonly List<BSeat> seats = new List<BSeat>();

        public static GameObject Get()
        {
            if (g) return g;
            g = new GameObject("otobus ici"); var gt = g.transform;
            var U = new Geo(); const string W = "#ddd5c4";
            bool door(float z) => (z > 3.4f && z < 4.6f) || (z > -.3f && z < .9f);
            void bx(float x0, float y0, float z0, float x1, float y1, float z1, string c, string tc = null) =>
                U.Box(x0, y0, z0, x1, y1, z1, Ct.Hex(c), tc != null ? U : null, tc != null ? Ct.Hex(tc) : (Color?)null);
            // tavanlar: JS'de kutuların alt yüzü yok ve malzeme tek yüzlü, alt kattan bakınca gökyüzü görünüyordu; aşağı bakan krem yüzler ekle
            void ceil(float x0, float z0, float x1, float z1, float y) =>
                U.Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.down, 0, 0, Ct.Hex("#ece7dc"));
            ceil(-X, -5.4f, 0, 5.4f, 2.3f); ceil(0, -3, X, 5.4f, 2.3f); ceil(0, -5.4f, X, -5.3f, 2.3f); ceil(-X, -5.4f, X, 5.4f, 4.2f);
            bx(-X, .3f, -5.4f, X, F1, 5.4f, "#3c3f46"); bx(-X, 2.3f, -5.4f, 0, F2, 5.4f, "#ece7dc", "#3c3f46"); bx(0, 2.3f, -3, X, F2, 5.4f, "#ece7dc", "#3c3f46"); bx(0, 2.3f, -5.4f, X, F2, -5.3f, "#ece7dc", "#3c3f46"); bx(-X, 4.2f, -5.4f, X, 4.32f, 5.4f, "#f1ede4");
            foreach (int s in new[] { -1, 1 })
            {
                float a = s > 0 ? X - .08f : -X, b = s > 0 ? X : -X + .08f; int k = 0;
                for (float z = -5.4f; z < 5.39f; z += .3f, k++)
                {
                    float z1 = z + .3f;
                    if (!(s > 0 && door(z + .15f))) bx(a, F1, z, b, 1.3f, z1, W);
                    bx(a, 2.2f, z, b, 2.3f, z1, W); bx(a, F2, z, b, 2.9f, z1, W); bx(a, 3.9f, z, b, 4.2f, z1, W);
                    if (k % 4 == 0) { if (!(s > 0 && door(z + .15f))) bx(a, 1.3f, z, b, 2.2f, z + .07f, "#bdb5a4"); bx(a, 2.9f, z, b, 3.9f, z + .07f, "#bdb5a4"); }
                }
            }
            bx(-X, F1, 5.1f, X, 1.15f, 5.4f, "#2a2c30"); bx(-X, F2, 5.32f, X, 2.9f, 5.4f, W); bx(-X, 3.95f, 5.32f, X, 4.2f, 5.4f, W);
            bx(-X, F1, -5.4f, X, 1.5f, -5.32f, W); bx(-X, 2.2f, -5.4f, X, 2.3f, -5.32f, W); bx(-X, F2, -5.4f, X, 3, -5.32f, W); bx(-X, 3.8f, -5.4f, X, 4.2f, -5.32f, W);
            bx(-X, F1, 3.1f, -.35f, 1.3f, 3.16f, "#8a8f98"); bx(-1.1f, F1, 4.2f, -.45f, .95f, 4.8f, "#333");
            for (int k = 0; k < 7; k++) { float z1 = -3 - k * .32f, z0 = z1 - .32f, t = F1 + (k + 1) * (F2 - F1) / 7.4f; bx(.05f, F1, z0, X - .08f, t, z1, "#4a4d55"); bx(.05f, t, z1 - .05f, X - .08f, t + .01f, z1, "#e8c21a"); }
            bx(-.03f, F2, -5.3f, .03f, F2 + 1, -3, "#e8c21a"); bx(0, F2 + .94f, -3.03f, X, F2 + 1, -2.97f, "#e8c21a"); bx(.02f, F1, -3, .06f, 2.2f, -2.96f, "#e8c21a");
            var all = new List<BSeat>();
            void seat(int sx, float z, int dk)
            {
                float y = dk == 1 ? F2 : F1, x0 = sx > 0 ? .48f : -1.17f, x1 = sx > 0 ? 1.17f : -.48f;
                bx(x0, y + .38f, z - .24f, x1, y + .52f, z + .22f, "#8a2440"); bx(x0, y + .52f, z - .32f, x1, y + 1.2f, z - .22f, "#8a2440"); bx(x0 + .1f, y, z - .12f, x1 - .1f, y + .38f, z + .06f, "#55585f");
                all.Add(new BSeat { x = sx * .82f, z = z, deck = dk, y = y + .52f });
            }
            for (float z = -4.8f; z < 2.5f; z += .9f) seat(-1, z, 0);
            foreach (float z in new[] { -2.1f, -1.2f, 1.5f, 2.4f }) seat(1, z, 0);
            for (float z = -4.8f; z < 4.3f; z += .9f) seat(-1, z, 1);
            for (float z = -2.1f; z < 4.3f; z += .9f) seat(1, z, 1);
            var mat = new Material(CityAssets.Plain); mat.SetColor("_Emission", Ct.Hex(0x3a3630));
            U.ToObject("ic", gt, mat, false);
            // sarı direkler ve tavan tutamakları
            var ym = CityAssets.Mat(Ct.Hex(0xf2c200));
            foreach (var (x, z) in new[] { (.5f, 3.3f), (.5f, -.4f), (.5f, 1f), (.5f, 4.7f), (-.5f, -.4f), (-.5f, 1.6f) }) Pole(gt, ym, x, (2.2f + F1) / 2, z, 2.2f - F1, false);
            foreach (float x in new[] { -.5f, .5f }) Pole(gt, ym, x, 2.05f, -.6f, 8, true);
            var lm = Sign.Unlit(Ct.Hex(0xfff6dc));
            foreach (float y in new[] { 2.27f, 4.18f }) Person.Bx(gt, .25f, .03f, 9.6f, lm, 0, y, 0);
            // oturan yolcular: sürücü + koltukların üçte biri
            void sit(float x, float y, float z, float s = .92f)
            {
                var p = Person.Make(gt, ChunkManager.Pick(ChunkManager.SHIRT), ChunkManager.Pick(ChunkManager.PANTS), ChunkManager.Pick(ChunkManager.SKIN), ChunkManager.Pick(ChunkManager.HAIR), true);
                p.g.transform.localScale = Vector3.one * s; p.g.transform.localPosition = new Vector3(x, y - .8f * s, -z);
                Person.RotX(p.legL, -1.45f); Person.RotX(p.legR, -1.45f); Person.RotX(p.armL, -.5f); Person.RotX(p.armR, -.5f);
            }
            sit(-.78f, F1 + .5f, 4.45f, .95f);
            seats.Clear();
            for (int k = 0; k < all.Count; k++) { var s = all[k]; if (CityMath.Hash(k * 7 + 1, k * 3 - 2) < .33) sit(s.x, s.y, s.z + .05f); else seats.Add(s); }
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            return g;
        }

        static void Pole(Transform gt, Material m, float x, float y, float z, float len, bool horiz)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(o.GetComponent<Collider>()); o.GetComponent<MeshRenderer>().sharedMaterial = m;
            o.transform.SetParent(gt, false); o.transform.localPosition = new Vector3(x, y, -z); o.transform.localScale = new Vector3(.06f, len / 2, .06f);
            if (horiz) o.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }

        /// <summary>İçi otobüse tak, dış gövdeyi gizle (JS: c.g.add(bi); c.ext.visible=false).</summary>
        public static void Attach(Car c)
        {
            var bi = Get();
            foreach (Transform ch in c.g.transform) ch.gameObject.SetActive(false);
            bi.transform.SetParent(c.g.transform, false); bi.transform.localPosition = Vector3.zero; bi.transform.localRotation = Quaternion.identity; bi.SetActive(true);
        }
        public static void Detach(Car c)
        {
            if (!g) return;
            g.transform.SetParent(null, false); g.SetActive(false);
            foreach (Transform ch in c.g.transform) ch.gameObject.SetActive(true);
        }
    }
}
