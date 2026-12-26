using UnityEngine;
using static AsfaltSehir.City;

namespace AsfaltSehir
{
    /// <summary>
    /// Dükkan menüleri (JS: renderMenu + #mb tıklamaları): galeri (Car Dealer), atölye (Tuning Garage), butik (Boutique),
    /// emlak (Estate Agent), kafe/restoran (Economy.EatInfo). Yükseltmelerin sürüşe etkisi PlayerController.UpdateCar'da (Save.Up);
    /// yemek etkileri ve kira Economy'de; kıyafet oyuncu modelinde (Dress).
    /// </summary>
    public static class ShopMenus
    {
        public static readonly int[] MOTOR = { 700, 1800, 4000 };
        public const int NITRO = 2500, GRIP = 900, PAINT = 150, SHIRTP = 80, HATP = 250, GLP = 200;
        public static readonly int[] PAINTS = { 0xd64541, 0xe67e22, 0xffc928, 0x27ae60, 0x1abc9c, 0x2e86de, 0x8e44ad, 0xe86a9a, 0xf5f6fa, 0x7f8c8d, 0x22262e, 0x5b2c1f };

        static ChunkManager.Chunk shop;   // menünün açıldığı dükkan bloğu

        public static bool Has(string t) => t == "galeri" || t == "atolye" || t == "butik" || t == "emlak" || t == "kafe" || t == "restoran";
        static Economy.Eatery eat;   // açık kafe/restoran menüsü (JS: menuArg)

        public static void Open(ChunkManager.Chunk sh)
        {
            shop = sh;
            eat = Net.SHOPS[sh.shop].eat ? Economy.EatInfo(sh.i, sh.j, sh.shop) : null;
            Hud.OpenMenu(sh.shop);
        }

        /// <summary>Dükkan önündeki E istemi (JS: interaction → nearShop).</summary>
        public static string Prompt(ChunkManager.Chunk sh)
        {
            if (!Net.SHOPS[sh.shop].eat) return Net.SHOPS[sh.shop].name;
            return Economy.EatInfo(sh.i, sh.j, sh.shop).n + " · " + (sh.shop == "kafe" ? "kahve ve atıştırmalık" : "yemek ye");
        }

        // ---------- kıyafet (JS: dressHero + hat/glasses) ----------
        /// <summary>Oyuncunun tişört rengi, kasket (saçı gizler) ve gözlük. Kasket/gözlük ilk çağrıda kurulur.</summary>
        public static void Dress(Person hero)
        {
            if (hero == null) return;
            if (hero.hat == null)
            {
                var t = hero.head; var hc = Ct.Hex(0x1f2a3a); var g = new Geo();   // başa bağlı: baş dönünce kasket de döner
                g.Cyl(0, .168f, -.004f, .1f, .05f, .122f, hc, 14, .93f); g.Cyl(0, .218f, -.006f, .093f, .035f, .113f, hc, 14, .55f); g.Box(-.07f, .166f, .08f, .07f, .178f, .185f, hc);
                hero.hat = g.ToObject("kasket", t, CityAssets.Plain).transform;
                var q = new Geo(); var gc = Ct.Hex(0x101113); foreach (int sd in new[] { -1, 1 }) { q.Box(sd * .03f - .025f, .135f, .094f, sd * .03f + .025f, .168f, .104f, gc); q.Box(sd * .077f - .003f, .155f, -.01f, sd * .077f + .003f, .165f, .098f, gc); } q.Box(-.01f, .155f, .098f, .01f, .162f, .106f, gc);
                hero.glasses = q.ToObject("gozluk", t, CityAssets.Plain).transform;
                foreach (var o in hero.hat.GetComponentsInChildren<Transform>(true)) o.gameObject.layer = hero.g.layer;
                hero.glasses.gameObject.layer = hero.g.layer;
            }
            hero.shirtMat.color = Ct.Hex(Save.shirt);
            bool hat = Save.hat != 0 && Save.hatOn != 0;
            hero.hat.gameObject.SetActive(hat); if (hero.hair) hero.hair.gameObject.SetActive(!hat);
            hero.glasses.gameObject.SetActive(Save.gl != 0 && Save.glOn != 0);
        }

        static void Shirt(int c, PlayerController pl) { if (Save.shirt != c && Save.Spend(SHIRTP)) { Save.shirt = c; Dress(pl.hero); } }
        static void BuyProp(Economy.Prop p) { if (Save.Spend(p.price)) { Save.props.Add(p.id); Hud.Toast(p.name + " is yours! Rent: " + Fmt(p.inc) + "/min"); } }

        // ---------- işlemler (JS: data-a) ----------
        static void Buy(string k)
        {
            var K = CarKind.All[k];
            if (Save.Spend(K.price)) { Save.cars.Add(k); Save.sel = k; Hud.Toast(K.name + " is yours!"); }
        }

        /// <summary>Arabayı galerinin önüne getir ve bin (JS: 'take').</summary>
        static void Take(string k, PlayerController pl)
        {
            Save.sel = k;
            bool here = shop != null && shop.shopSpot.HasValue && CityMath.Hypot(shop.shopSpot.Value.x - pl.x, shop.shopSpot.Value.y - pl.z) < 8;
            float sx = here ? shop.shopSpot.Value.x : pl.x, sz = here ? shop.j * B + RW - 1.1f : pl.z;
            if (pl.inCar) pl.ExitCar();
            var c = Cars.PlaceOwned(k, sx, sz, Mathf.PI / 2, pl.pcar);
            Hud.CloseMenu(); pl.EnterCar(c);
        }

        static void Paint(int col, PlayerController pl)
        {
            if (!pl.inCar || pl.pcar == null || !Save.Spend(PAINT)) return;
            var c = pl.pcar; c.body.GetComponent<MeshRenderer>().sharedMaterial = Car.MatFor(col);
            if (c.owned) Save.col[c.kind] = col;
            Hud.Toast("Fresh paint job");
        }

        // ---------- pencere (uGUI; MenuUI kurar, her işlemden sonra yeniden) ----------
        static string Fmt(float n) => Mission.Fmt(n);
        public static string Title(string t) => eat != null && Net.SHOPS[t].eat ? eat.n : Net.SHOPS[t].name;
        /// <summary>İşlem + pencereyi yeniden kur (JS: data-a tıklaması → renderMenu).</summary>
        static System.Action Do(System.Action a) => () => { a(); MenuUI.Dirty(); };

        public static void Build(UiKit.Window W, string t, PlayerController pl)
        {
            if (!pl) return;
            var p = W.content;
            if (t == "galeri")
            {
                UiKit.Sec_(p, "Cars for sale");
                foreach (var kv in CarKind.All)
                {
                    var K = kv.Value; string k = kv.Key;
                    if (k == "sehir" || K.bus) continue;
                    bool own = Save.cars.Contains(k);
                    string sub = $"{K.desc} · {Mathf.RoundToInt(K.max * 3.6f)} km/h";
                    if (own)
                    {
                        string lb = Save.sel == k && Cars.myCar != null && Cars.myCar.kind == k ? "Bring it here" : "Collect";
                        UiKit.Row(p, K.name + " · yours", sub, K.max / 64, lb, true, () => Take(k, pl));
                    }
                    else UiKit.Row(p, K.name, sub, K.max / 64, Fmt(K.price), Save.m >= K.price, Do(() => Buy(k)));
                }
                UiKit.Sec_(p, $"Press C anywhere to have your selected car delivered for {Fmt(25)}.");
            }
            else if (t == "butik")
            {
                UiKit.Sec_(p, $"T-shirt colour · {Fmt(SHIRTP)}");
                UiKit.Swatches(p, PAINTS, Save.shirt, true, c => { Shirt(c, pl); MenuUI.Dirty(); });
                UiKit.Gap(p, 6);
                UiKit.Sec_(p, "Accessories");
                if (Save.hat != 0) UiKit.Row(p, "Flat cap", "Navy, with a peak", -1, Save.hatOn != 0 ? "Take off" : "Wear", true, Do(() => { Save.hatOn = Save.hatOn != 0 ? 0 : 1; Dress(pl.hero); }));
                else UiKit.Row(p, "Flat cap", "Navy, with a peak", -1, Fmt(HATP), Save.m >= HATP, Do(() => { if (Save.Spend(HATP)) { Save.hat = 1; Save.hatOn = 1; Dress(pl.hero); } }));
                if (Save.gl != 0) UiKit.Row(p, "Sunglasses", "Black, glossy", -1, Save.glOn != 0 ? "Take off" : "Wear", true, Do(() => { Save.glOn = Save.glOn != 0 ? 0 : 1; Dress(pl.hero); }));
                else UiKit.Row(p, "Sunglasses", "Black, glossy", -1, Fmt(GLP), Save.m >= GLP, Do(() => { if (Save.Spend(GLP)) { Save.gl = 1; Save.glOn = 1; Dress(pl.hero); } }));
            }
            else if (t == "emlak")
            {
                UiKit.Sec_(p, $"Rent is paid into your account every minute · now {Fmt(Economy.Rent())}/min");
                foreach (var pr in Economy.PROPS)
                {
                    var pp = pr;
                    if (Save.props.Contains(pr.id)) UiKit.Row(p, pr.name, $"{Fmt(pr.inc)} rent per minute", -1, "Yours", false, null);
                    else UiKit.Row(p, pr.name, $"{Fmt(pr.inc)} rent per minute", -1, Fmt(pr.price), Save.m >= pr.price, Do(() => BuyProp(pp)));
                }
            }
            else if (eat != null)
            {
                UiKit.Sec_(p, $"{eat.c} · Full: taxi fares +25% · Caffeine: you run 35% faster on foot");
                foreach (var it in eat.m) { var ii = it; UiKit.Row(p, it.n, Economy.Fx(it.full, it.caf), -1, Fmt(it.price), Save.m >= it.price, Do(() => Economy.Eat(ii.n, ii.price, ii.full, ii.caf))); }
                UiKit.Sec_(p, $"Now: full {(Economy.full > 0 ? Economy.Clk(Economy.full) + " left" : "—")} · caffeine {(Economy.caf > 0 ? Economy.Clk(Economy.caf) + " left" : "—")} (max 15 min / 5 min)");
            }
            else
            {
                UiKit.Sec_(p, "Upgrades · apply to every car you drive");
                int m = Save.Up.motor;
                if (m < 3) UiKit.Row(p, $"Engine level {m}/3", "Each level: +10% top speed, +15% acceleration", m / 3f, Fmt(MOTOR[m]), Save.m >= MOTOR[m], Do(() => { if (Save.Spend(MOTOR[Save.Up.motor])) { Save.Up.motor++; Hud.Toast("Engine upgraded!"); } }));
                else UiKit.Row(p, $"Engine level {m}/3", "Each level: +10% top speed, +15% acceleration", 1, "Maxed out", false, null);
                if (Save.Up.nitro > 0) UiKit.Row(p, "Nitro", "Short burst of speed with Shift while driving", -1, "Fitted", false, null);
                else UiKit.Row(p, "Nitro", "Short burst of speed with Shift while driving", -1, Fmt(NITRO), Save.m >= NITRO, Do(() => { if (Save.Spend(NITRO)) { Save.Up.nitro = 1; Hud.Toast("Nitro fitted · Shift"); } }));
                if (Save.Up.grip > 0) UiKit.Row(p, "Racing tyres", "18% more grip in corners", -1, "Fitted", false, null);
                else UiKit.Row(p, "Racing tyres", "18% more grip in corners", -1, Fmt(GRIP), Save.m >= GRIP, Do(() => { if (Save.Spend(GRIP)) { Save.Up.grip = 1; Hud.Toast("Racing tyres fitted"); } }));
                UiKit.Gap(p, 6);
                UiKit.Sec_(p, $"Paint job · {Fmt(PAINT)}{(pl.inCar ? "" : " · come back in a car to paint it")}");
                UiKit.Swatches(p, PAINTS, -1, pl.inCar, c => { Paint(c, pl); MenuUI.Dirty(); });
            }
        }
    }
}
