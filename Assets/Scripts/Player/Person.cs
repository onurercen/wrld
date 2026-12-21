using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Kutulardan insan modeli (JS: makePerson + animLimbs). Yüzü Unity yerel -z'ye bakar (şehir +z'si).</summary>
    public class Person
    {
        public GameObject g;
        public Transform legL, legR, armL, armR;
        public Material shirtMat;
        public Transform hair, hat, glasses;   // kasket/gözlük yalnız oyuncuda (ShopMenus.Dress)

        static readonly System.Collections.Generic.Dictionary<int, Material> shared = new System.Collections.Generic.Dictionary<int, Material>();
        static Material Shared(int hex) { if (!shared.TryGetValue(hex, out var m)) shared[hex] = m = CityAssets.Mat(Ct.Hex(hex)); return m; }

        /// <summary>sharedMats: yayalar için renk başına ortak malzeme (gömlek rengi sonradan değiştirilemez).</summary>
        public static Person Make(Transform parent, int shirt, int pants, int skin, int hair, bool sharedMats = false)
        {
            var p = new Person { g = new GameObject("Kisi") };
            p.g.transform.SetParent(parent, false);
            System.Func<int, Material> M = sharedMats ? (System.Func<int, Material>)Shared : h => CityAssets.Mat(Ct.Hex(h));
            p.shirtMat = M(shirt);
            Material pm = M(pants), km = M(skin), hm = M(hair), em = M(0x222222);
            var t = p.g.transform;
            Bx(t, .7f, .85f, .4f, p.shirtMat, 0, 1.22f, 0);
            Bx(t, .48f, .5f, .48f, km, 0, 1.9f, 0);
            p.hair = Bx(t, .52f, .16f, .52f, hm, 0, 2.2f, 0);
            Bx(t, .07f, .07f, .04f, em, -.11f, 1.94f, .25f);
            Bx(t, .07f, .07f, .04f, em, .11f, 1.94f, .25f);
            p.legL = Limb(t, -.18f, .8f, pm, .8f); p.legR = Limb(t, .18f, .8f, pm, .8f);
            p.armL = Limb(t, -.47f, 1.6f, p.shirtMat, .72f); p.armR = Limb(t, .47f, 1.6f, p.shirtMat, .72f);
            return p;
        }

        /// <summary>Kutu; konum şehir-yerel (z ileri), Unity'de z çevrilir.</summary>
        public static Transform Bx(Transform parent, float w, float h, float d, Material m, float x, float y, float z)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(o.GetComponent<Collider>());
            o.transform.SetParent(parent, false);
            o.transform.localPosition = new Vector3(x, y, -z);
            o.transform.localScale = new Vector3(w, h, d);
            o.GetComponent<MeshRenderer>().sharedMaterial = m;
            return o.transform;
        }

        static Transform Limb(Transform parent, float x, float y, Material m, float l)
        {
            var p = new GameObject("uzuv").transform;
            p.SetParent(parent, false);
            p.localPosition = new Vector3(x, y, 0);
            Bx(p, .22f, l, .22f, m, 0, -l / 2, 0);
            return p;
        }

        /// <summary>Three'deki rotation.x = a karşılığı (ayna nedeniyle işaret ters).</summary>
        public static void RotX(Transform t, float a) => t.localRotation = Quaternion.Euler(-a * Mathf.Rad2Deg, 0, 0);

        public void Animate(float ph, float amt)
        {
            float s = Mathf.Sin(ph) * amt;
            RotX(legL, s); RotX(legR, -s); RotX(armL, -s); RotX(armR, s);
        }

        public void Place(float x, float y, float z, float face)
        {
            g.transform.SetPositionAndRotation(Ct.W(x, y, z), Ct.Yaw(face));
        }
    }
}
