using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>İnsan (JS: makePerson + animLimbs; JS'de kutulardandı, Unity'de PersonMesh'in kemikli modeli). Yüzü Unity yerel -z'ye bakar (şehir +z'si).
    /// Bağlanma pozunda bütün kemiklerin dönüşü birimdir: legL/armR gibi uzuvları döndüren eski kod aynen çalışır; dizi ve dirseği poz fonksiyonları büker.</summary>
    public class Person
    {
        public GameObject g;
        public Transform legL, legR, armL, armR, shinL, shinR, foreL, foreR, pelvis, chest, head;
        public Material shirtMat;
        public Transform hair, hat, glasses;   // kasket/gözlük yalnız oyuncuda (ShopMenus.Dress)
        public PersonMesh pm; public float scale = 1;
        SkinnedMeshRenderer smr; bool far;

        static Material shared;
        static Material NewMat() => new Material(Shader.Find("AsfaltSehir/CityPerson"));

        /// <summary>sharedMats: şehir halkı (renkler yok sayılır, görünüş havuzundan rastgele). Değilse verilen renklerle tek kişi (oyuncu, taksi yolcusu).</summary>
        public static Person Make(Transform parent, int shirt, int pants, int skin, int hair, bool sharedMats = false)
        {
            if (sharedMats) return Make(parent, "any");
            var p = Of(parent, PersonMesh.Build(Look.Fixed(shirt, pants, skin, hair)), NewMat()); p.shirtMat.color = Ct.Hex(shirt); return p;
        }
        /// <summary>Rolüne uygun giyinmiş kişi: any, biz, work, cour, keep, tour, kid, jog, old.</summary>
        public static Person Make(Transform parent, string role) => Of(parent, Look.Get(role), shared ? shared : shared = NewMat());
        public static Person Make(Transform parent, Look look) => Of(parent, PersonMesh.Build(look), shared ? shared : shared = NewMat());

        static Person Of(Transform parent, PersonMesh pm, Material m)
        {
            var p = new Person { g = new GameObject("Kisi"), pm = pm, shirtMat = m }; p.g.transform.SetParent(parent, false);
            var b = new Transform[PersonMesh.NB]; var rt = new GameObject("iskelet").transform; rt.SetParent(p.g.transform, false); p.scale = pm.look.h * (pm.look.kid ? .66f : 1); rt.localScale = Vector3.one * p.scale;
            for (int k = 0; k < b.Length; k++)
            {
                b[k] = new GameObject("k" + k).transform; int q = PersonMesh.PARENT[k]; b[k].SetParent(q < 0 ? rt : b[q], false);
                var d = PersonMesh.BIND[k] - (q < 0 ? Vector3.zero : PersonMesh.BIND[q]); b[k].localPosition = new Vector3(d.x, d.y, -d.z);
            }
            p.pelvis = b[0]; p.chest = b[1]; p.head = b[2]; p.legL = b[3]; p.shinL = b[4]; p.legR = b[5]; p.shinR = b[6]; p.armL = b[7]; p.foreL = b[8]; p.armR = b[9]; p.foreR = b[10];
            var o = new GameObject("beden") { layer = PlanarReflection.SMALL }; o.transform.SetParent(p.g.transform, false); p.smr = o.AddComponent<SkinnedMeshRenderer>();
            p.smr.sharedMesh = pm.hi; p.smr.bones = b; p.smr.rootBone = b[0]; p.smr.sharedMaterial = m; p.smr.quality = SkinQuality.Bone4; p.smr.localBounds = new Bounds(new Vector3(0, -.02f, 0), new Vector3(1.9f, 2.1f, 1.9f)); p.smr.updateWhenOffscreen = false; p.smr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            p.Rest(); return p;
        }
        /// <summary>Uzak ayrıntı düzeyi ve gölge.</summary>
        public void Lod(bool f) { if (f == far) return; far = f; smr.sharedMesh = f ? pm.lo : pm.hi; }
        int tier = -1;
        /// <summary>Uzaklığa göre: 26 m'den sonra sade mesh, 42 m'den sonra gölgesiz ve tek kemikli deri, 135 m'den sonra çizilmez.</summary>
        public void Tier(float d)
        {
            int t = d < 26 ? 0 : d < 42 ? 1 : d < 135 ? 2 : 3; if (t == tier) return; tier = t; Lod(t > 0); smr.enabled = t < 3;
            smr.shadowCastingMode = t < 2 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; smr.quality = t < 1 ? SkinQuality.Bone4 : t < 2 ? SkinQuality.Bone2 : SkinQuality.Bone1;
        }
        public Renderer Rend => smr;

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

        /// <summary>Three'deki rotation.x = a karşılığı (ayna nedeniyle işaret ters).</summary>
        public static void RotX(Transform t, float a) => t.localRotation = Quaternion.Euler(-a * Mathf.Rad2Deg, 0, 0);

        /// <summary>Yürüyüş: ph adım fazı (her π'de bir adım), amt adım açıklığı (0 durur).</summary>
        public void Animate(float ph, float amt)
        {
            if (amt <= 0) { Rest(); return; }
            float s = Mathf.Sin(ph) * amt, c = Mathf.Cos(ph), kl = .1f + amt * 1.5f * Mathf.Max(0, -c) * (.55f + .45f * Mathf.Sin(ph)), kr = .1f + amt * 1.5f * Mathf.Max(0, c) * (.55f - .45f * Mathf.Sin(ph));
            RotX(legL, s - .06f); RotX(legR, -s - .06f); RotX(shinL, kl); RotX(shinR, kr);
            float run = Mathf.Clamp01((amt - .6f) * 5); int load = pm.look.hand; float ar = load > 0 && load < 4 ? .25f : 1;
            armL.localRotation = Quaternion.Euler(s * .8f * Mathf.Rad2Deg, 0, -4); armR.localRotation = Quaternion.Euler(-s * .8f * ar * Mathf.Rad2Deg, 0, 4);
            RotX(foreL, -.22f - run * 1.1f - Mathf.Max(0, s) * .4f); RotX(foreR, load == 4 ? -1.35f : (-.22f - run * 1.1f - Mathf.Max(0, -s) * .4f) * ar);
            pelvis.localPosition = new Vector3(0, PersonMesh.BIND[0].y - .012f - amt * .05f * (s / amt) * (s / amt), 0); pelvis.localRotation = Quaternion.Euler(0, s * 9, 0);
            chest.localRotation = Quaternion.Euler(-(1.5f + run * 7), -s * 16, 0); head.localRotation = Quaternion.Euler(0, s * 7, 0);
        }
        /// <summary>Ayakta, uzuvlar serbest.</summary>
        public void Rest()
        {
            pelvis.localPosition = new Vector3(0, PersonMesh.BIND[0].y, 0); pelvis.localRotation = chest.localRotation = head.localRotation = legL.localRotation = legR.localRotation = shinL.localRotation = shinR.localRotation = Quaternion.identity;
            armL.localRotation = Quaternion.Euler(0, 0, -5); armR.localRotation = Quaternion.Euler(0, 0, 5); RotX(foreL, -.2f); RotX(foreR, pm.look.hand == 4 ? -1.35f : -.2f);
        }
        /// <summary>Duran kişi: ağırlık bir bacaktan ötekine geçer, nefes, arada etrafa bakış.</summary>
        public void Idle(float t, float seed)
        {
            Rest(); float s = Mathf.Sin(t * .37f + seed * 2.1f), look = Mathf.Sin(t * .23f + seed * 5) + Mathf.Sin(t * .61f + seed); s = Mathf.Clamp(s * 2.2f, -1, 1);
            pelvis.localPosition += new Vector3(s * .022f, -.006f, 0); pelvis.localRotation = Quaternion.Euler(0, s * 4, s * 1.8f); chest.localRotation = Quaternion.Euler(-1 - Mathf.Sin(t * 1.7f + seed), 0, -s * 2.4f);
            float a = Mathf.Max(0, s), b = Mathf.Max(0, -s); legL.localRotation = Quaternion.Euler(a * 9, 0, -s * 1.8f - 1.5f); legR.localRotation = Quaternion.Euler(b * 9, 0, -s * 1.8f + 1.5f); RotX(shinL, a * .22f); RotX(shinR, b * .22f); head.localRotation = Quaternion.Euler(0, look * 17, 0);
        }
        /// <summary>Oturuş: kalça yerel ,8 m'de kalır (koltuk kodları kişiyi oturma yüzeyinin ,8 m altına koyar), dizler kırık, eller kucakta.</summary>
        public void Sit()
        {
            pelvis.localPosition = new Vector3(0, .9f / scale, 0); pelvis.localRotation = chest.localRotation = head.localRotation = Quaternion.identity;
            legL.localRotation = Quaternion.Euler(1.5f * Mathf.Rad2Deg, 0, -3); legR.localRotation = Quaternion.Euler(1.5f * Mathf.Rad2Deg, 0, 3); RotX(shinL, 1.5f); RotX(shinR, 1.42f); RotX(armL, -.5f); RotX(armR, -.5f); RotX(foreL, -.75f); RotX(foreR, -.75f);
        }

        Transform item; string itemK;
        /// <summary>Elde (sağ önkol) ya da göğüste taşınan eşya; null bırakır.</summary>
        public void Hold(string k)
        {
            if (itemK == k) return; if (item) Object.Destroy(item.gameObject); item = null; itemK = k; if (k == null) return;
            item = Vehicles_Part(k == "guitar" ? chest : foreR, k); if (k == "guitar") item.localPosition = new Vector3(0, -.12f, -.02f);
        }
        static Transform Vehicles_Part(Transform p, string k) => Car.Part(p, "esya", ChunkManager.LifeMesh(k), CityAssets.Prop);
        /// <summary>Telefona bakan: sağ el göğüs önünde, baş eğik.</summary>
        public void Phone(float t, float seed) { Idle(t, seed); RotX(armR, -.55f); RotX(foreR, -1.45f); RotX(head, .38f + .05f * Mathf.Sin(t * .7f + seed)); }
        public void Drink(float t, float seed) { Idle(t, seed); float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Sin(t * .45f + seed * 3) * 4 - 2.6f)); RotX(armR, -.35f - .75f * k); RotX(foreR, -1.3f - .75f * k); RotX(head, -.15f * k); }
        public void Talk(float t, float seed) { Idle(t, seed); float k = Mathf.Clamp01(Mathf.Sin(t * .5f + seed * 3) * 2); RotX(armR, -.3f * k); RotX(foreR, -.3f - k * (.9f + .25f * Mathf.Sin(t * 5 + seed))); RotX(armL, -.2f * k); RotX(foreL, -.3f - k * (.6f + .2f * Mathf.Sin(t * 4.1f + seed))); head.localRotation = Quaternion.Euler(4 * Mathf.Sin(t * 1.9f + seed), 6 * Mathf.Sin(t * .8f + seed), 0); }
        public void Photo(float t, float seed) { Idle(t * .5f, seed); RotX(armR, -1.15f); RotX(foreR, -.75f); RotX(armL, -1.15f); RotX(foreL, -.75f); RotX(head, -.08f); }
        /// <summary>Kürek / kaldırma işi: gövde eğilip doğrulur.</summary>
        public void Work(float t, float seed) { Rest(); float k = .5f + .5f * Mathf.Sin(t * 1.8f + seed); RotX(chest, .25f + .4f * k); RotX(head, .2f); RotX(armR, -.75f + .3f * k); RotX(armL, -.95f + .35f * k); RotX(foreR, -.5f - .3f * (1 - k)); RotX(foreL, -.35f); RotX(legL, -.28f); RotX(shinL, .35f); RotX(legR, .12f); RotX(shinR, .15f); pelvis.localPosition += new Vector3(0, -.035f, 0); }
        public void Busk(float t, float seed) { Idle(t, seed); RotX(armR, -.35f); foreR.localRotation = Quaternion.Euler((1.35f + .12f * Mathf.Sin(t * 9)) * Mathf.Rad2Deg, 0, -38); armL.localRotation = Quaternion.Euler(30, 0, -28); RotX(foreL, -1.5f); RotX(head, .15f + .08f * Mathf.Sin(t * 4.5f)); }
        /// <summary>Yerde oturan: bacaklar önde, eller arkada destek.</summary>
        public void Ground(float t, float seed) { Rest(); pelvis.localPosition = new Vector3(0, .13f, 0); RotX(chest, -.16f); RotX(legL, -1.75f); RotX(shinL, .75f); RotX(legR, -1.5f); RotX(shinR, .2f); RotX(armL, .5f); RotX(foreL, -.1f); float k = Mathf.Clamp01(Mathf.Sin(t * .5f + seed) * 3); RotX(armR, .4f - .9f * k); RotX(foreR, -.1f - 1.1f * k); head.localRotation = Quaternion.Euler(0, 12 * Mathf.Sin(t * .4f + seed), 0); }
        /// <summary>Oturan kişi canlı: çevreye bakar, arada içeceğini kaldırır.</summary>
        public void SitLive(float t, float seed) { Sit(); head.localRotation = Quaternion.Euler(-4, 16 * Mathf.Sin(t * .37f + seed * 3), 0); RotX(chest, .03f + .015f * Mathf.Sin(t * 1.6f + seed)); float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Sin(t * .33f + seed * 5) * 4 - 2.7f)); if (k > 0) { RotX(armR, -.5f - .5f * k); RotX(foreR, -.75f - 1.1f * k); } }
        /// <summary>Bisiklet üstünde: ph pedal açısı.</summary>
        public void Ride(float ph)
        {
            Rest(); pelvis.localPosition = new Vector3(0, 1.03f / scale, .22f); RotX(chest, .42f); RotX(head, -.3f); RotX(armL, -1.25f); RotX(armR, -1.25f); RotX(foreL, -.12f); RotX(foreR, -.12f);
            float a = -1.05f + .36f * Mathf.Sin(ph), b = -1.05f - .36f * Mathf.Sin(ph); RotX(legL, a); RotX(legR, b); RotX(shinL, 1.1f + .38f * Mathf.Cos(ph)); RotX(shinR, 1.1f - .38f * Mathf.Cos(ph));
        }

        /// <summary>Kalçanın köke göre yeri (m).</summary>
        public Vector3 Hip => pelvis.localPosition * scale;
        /// <summary>Sırtüstü serilmiş: kollar açık, bir diz kırık, baş yavaşça döner.</summary>
        void Lie(float t, float seed)
        {
            Rest(); armL.localRotation = Quaternion.Euler(12, 0, -62); armR.localRotation = Quaternion.Euler(20, 0, 38); RotX(foreR, -.9f); RotX(foreL, -.25f); legL.localRotation = Quaternion.Euler(38, 0, -9); RotX(shinL, 1.1f); legR.localRotation = Quaternion.Euler(4, 0, 9); RotX(shinR, .15f);
            head.localRotation = Quaternion.Euler(6, 24 * Mathf.Sin(t * .9f + seed), 0);
        }
        /// <summary>Şimdiki pozdan hedefe k kadar yaklaşır: 0 serilmiş, 1 yerde oturan, 2 ayakta, 3 bisiklette.</summary>
        public void Toward(float k, int pose, float t, float seed)
        {
            var b = smr.bones; var r = new Quaternion[b.Length]; for (int n = 0; n < b.Length; n++) r[n] = b[n].localRotation; var o = pelvis.localPosition;
            if (pose == 0) Lie(t, seed); else if (pose == 1) Ground(t, seed); else if (pose == 2) Idle(t, seed); else Ride(0);
            for (int n = 0; n < b.Length; n++) b[n].localRotation = Quaternion.Slerp(r[n], b[n].localRotation, k); pelvis.localPosition = Vector3.Lerp(o, pelvis.localPosition, k);
        }

        public void Place(float x, float y, float z, float face)
        {
            g.transform.SetPositionAndRotation(Ct.W(x, y, z), Ct.Yaw(face));
        }
    }
}
