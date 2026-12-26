using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Araba türü (JS: KINDS).</summary>
    public class CarKind
    {
        public string id, name, desc; public int price; public float max, acc, turn; public Vector3 sc = Vector3.one;
        public int? col; public bool sp, bus;
        public static readonly Dictionary<string, CarKind> All = new Dictionary<string, CarKind> {
            {"sehir",   new CarKind{id="sehir",name="City car",price=0,max=30,acc=13,turn=1.9f}},
            {"ruzgar",  new CarKind{id="ruzgar",name="Breeze Sedan",price=900,max=38,acc=15,turn=2,sc=new Vector3(1.02f,.95f,1.1f),col=0x2e86de,desc="Comfortable, balanced saloon"}},
            {"dag",     new CarKind{id="dag",name="Highland SUV",price=1800,max=36,acc=15,turn=1.8f,sc=new Vector3(1.12f,1.3f,1.08f),col=0x3d5a3a,desc="Tall, tough, shrugs off crashes"}},
            {"kaplan",  new CarKind{id="kaplan",name="Tiger GT",price=4500,max=50,acc=21,turn=2.3f,sc=new Vector3(1.05f,.78f,1.15f),col=0xe67e22,sp=true,desc="Low, fast sports car"}},
            {"bus",     new CarKind{id="bus",name="Double-decker bus",max=20,acc=8,turn=1.4f,col=0xc8102e,bus=true}},
            {"yildirim",new CarKind{id="yildirim",name="Thunder S",price=12000,max=64,acc=27,turn=2.5f,sc=new Vector3(1.1f,.7f,1.22f),col=0xd8d8d8,sp=true,desc="Fastest in the city"}} };
    }

    /// <summary>
    /// Bir araç (JS: makeCar'ın döndürdüğü nesne). Konum/yön şehir koordinatlarında: ileri = (sin h, cos h).
    /// </summary>
    public class Car
    {
        public GameObject g; public Transform body; public readonly List<Transform> fw = new List<Transform>();
        public string kind; public CarKind st;
        public float x, z, h, sp, v, ox, oz, max;
        public bool ai = true, parked, owned, taxi;
        /// <summary>Hat otobüsü (JS: c.bl): durakta durur, binilemez, Traffic.BusStep sürer.</summary>
        public bool bl;
        /// <summary>Tramlink gövdesi (bl de true: binilemez, otobüs gibi itilir; Tramlink.cs sürer).</summary>
        public bool tram;

        // ---- trafik yapay zekâsı (JS: d, next, wait, ghost, av, rb) ----
        /// <summary>Gidiş yönü (birim). Izgarada eksene paralel.</summary>
        public float dx = 1, dz;
        public float wait, ghost;
        public Traffic.Next next;
        public Traffic.AveState av;
        public Traffic.RbState rb;
        // ---- hat otobüsü (JS: li, s, si, dw, cur) ----
        public int li, si, cur; public float s, dw;

        static readonly int[] CARC = { 0xc0392b, 0x2e86de, 0xf5f6fa, 0x22262e, 0x27ae60, 0x8e44ad, 0xe67e22, 0x7f8c8d, 0x1abc9c, 0x5b2c1f };
        static readonly Dictionary<int, Material> carMats = new Dictionary<int, Material>();
        internal static Material glass, tire, head, tail, taxiM, dark;

        internal static Material MatFor(int c)
        {
            if (!carMats.TryGetValue(c, out var m)) { carMats[c] = m = CityAssets.Mat(Ct.Hex(c)); m.SetFloat("_Rough", .2f); m.SetFloat("_F0", .05f); }   // cilalı boya: göğü ve binaları yansıtır
            return m;
        }
        internal static void InitMats()
        {
            if (glass) return;
            glass = CityAssets.Mat(Ct.Hex(0x1c2531)); tire = CityAssets.Mat(Ct.Hex(0x1a1a1a)); dark = CityAssets.Mat(Ct.Hex(0x1d1d1f)); glass.SetFloat("_Rough", .05f); glass.SetFloat("_F0", .06f); tire.SetFloat("_Rough", .92f);
            head = CityAssets.Mat(Color.white); head.SetColor("_Emission", Ct.Hex(0xfff6d8) * .3f);
            tail = CityAssets.Mat(Ct.Hex(0xaa1111)); tail.SetColor("_Emission", Ct.Hex(0xff2020) * .3f);
            DayNight.Register(head, "nhead"); DayNight.Register(tail, "ntail");   // gece daha parlak (JS: updateSky)
            taxiM = CityAssets.Mat(Ct.Hex(0xffe27a)); taxiM.SetColor("_Emission", Ct.Hex(0xffc928) * .4f);
        }

        /// <summary>JS: makeCar(kind, color, taxi).</summary>
        public static Car Make(string kind = "sehir", int? color = null, bool taxi = false)
        {
            InitMats();
            var K = CarKind.All[kind];
            int c = color ?? (taxi ? 0x1c1c1e : K.col ?? CARC[Random.Range(0, CARC.Length)]);
            var car = new Car { kind = kind, st = K, taxi = taxi, g = new GameObject(taxi ? "Taksi" : "Araba " + kind) };
            var sh = new GameObject("govde").transform; sh.SetParent(car.g.transform, false); sh.localScale = K.sc;
            if (K.bus)
            {
                car.body = Person.Bx(sh, 2.5f, 3.9f, 10, MatFor(c), 0, 2.45f, 0);
                foreach (float y in new[] { 1.75f, 3.45f }) Person.Bx(sh, 2.56f, .85f, 9.2f, glass, 0, y, 0);
                foreach (var (wx, wz) in new[] { (-1.15f, 3.3f), (1.15f, 3.3f), (-1.15f, -3.2f), (1.15f, -3.2f) }) { var w = Wheel(sh, wx, .48f, wz, 1.25f); if (wz > 0) car.fw.Add(w); }
                foreach (float lx in new[] { -.8f, .8f }) { Person.Bx(sh, .42f, .18f, .08f, head, lx, .9f, 5.02f); Person.Bx(sh, .42f, .18f, .08f, tail, lx, .9f, -5.02f); }
                car.max = 8 + Random.value * 3;
                return car;
            }
            car.body = Person.Bx(sh, 2, .7f, 4.3f, MatFor(c), 0, .68f, 0);
            Person.Bx(sh, 1.76f, .62f, 2.2f, glass, 0, 1.33f, -.25f);
            foreach (var (wx, wz) in new[] { (-1f, 1.4f), (1f, 1.4f), (-1f, -1.4f), (1f, -1.4f) }) { var w = Wheel(sh, wx, .38f, wz, 1); if (wz > 0) car.fw.Add(w); }
            foreach (float lx in new[] { -.62f, .62f }) { Person.Bx(sh, .42f, .18f, .08f, head, lx, .75f, 2.16f); Person.Bx(sh, .42f, .18f, .08f, tail, lx, .75f, -2.16f); }
            if (taxi) Person.Bx(sh, .8f, .26f, .36f, taxiM, 0, 1.77f, -.25f);
            if (K.sp) Person.Bx(sh, 1.9f, .1f, .5f, dark, 0, 1.45f, -2);
            car.max = 9 + Random.value * 5;
            return car;
        }

        /// <summary>Teker: dönme ekseni x; dış pivot direksiyon (y) dönüşü için.</summary>
        internal static Transform Wheel(Transform parent, float x, float y, float z, float s)
        {
            var pivot = new GameObject("teker").transform; pivot.SetParent(parent, false); pivot.localPosition = new Vector3(x, y, -z);
            var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(w.GetComponent<Collider>());
            w.transform.SetParent(pivot, false);
            w.transform.localRotation = Quaternion.Euler(0, 0, 90);
            w.transform.localScale = new Vector3(.76f * s, .16f * s, .76f * s); // r=.38, genişlik .32 (Unity silindiri: çap 1, boy 2)
            w.GetComponent<MeshRenderer>().sharedMaterial = tire;
            return pivot;
        }

        /// <summary>Ön tekerleri çevir (Three rotation.y = a).</summary>
        public void Steer(float a) { foreach (var w in fw) w.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0); }

        public void Sync() => g.transform.SetPositionAndRotation(Ct.W(x + ox, Net.GY(x, z), z + oz), Ct.Yaw(h));
    }

    /// <summary>Tüm araçlar (JS: cars[], myCar, placeOwned, removeCar). Trafik yapay zekâsı: Traffic.cs.</summary>
    public static class Cars
    {
        public static readonly List<Car> all = new List<Car>();
        public static Car myCar;

        public static Car Add(Car c) { all.Add(c); c.Sync(); return c; }
        public static void Remove(Car c) { Object.Destroy(c.g); all.Remove(c); if (c == myCar) myCar = null; }

        public static Car PlaceOwned(string kind, float x, float z, float h, Car pcar)
        {
            if (myCar != null && myCar != pcar) Remove(myCar);
            var c = Car.Make(kind, Save.col.TryGetValue(kind, out int cc) ? cc : (int?)null);
            c.x = x; c.z = z; c.h = h; c.ai = false; c.parked = true; c.owned = true;
            myCar = Add(c);
            return c;
        }

        /// <summary>Ekrandaki konumları güncelle (JS: updateAI'nin son döngüsü).</summary>
        public static void SyncAll(float dt)
        {
            foreach (var c in all)
            {
                if (c.ox != 0 || c.oz != 0)
                {
                    float k = Mathf.Exp(-dt * 3); c.ox *= k; c.oz *= k;
                    if (Mathf.Abs(c.ox) + Mathf.Abs(c.oz) < .02f) c.ox = c.oz = 0;
                }
                c.Sync();
            }
        }
    }
}
