using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Kafe/restoran etkileri, kira geliri ve dükkan verileri (JS: buff, updBuffs, rent, rentT, PROPS, CAFE_MENU, RESTOS, eatInfo).
    /// buff JS'teki gibi kaydedilmez; mülkler Save.props'ta.
    /// </summary>
    public static class Economy
    {
        // ---------- tokluk / kafein (sn) ----------
        public static float full, caf;
        public const float FULLMAX = 900, CAFMAX = 300;
        /// <summary>Tok: taksi ücretine +%25 bahşiş (Mission). Kafein: yürüme/koşma +%35 (PlayerController).</summary>
        public static float RunMul => caf > 0 ? 1.35f : 1;

        public static void Eat(string name, float price, float f, float c)
        {
            if (!Save.Spend(price)) return;
            full = Mathf.Min(FULLMAX, full + f); caf = Mathf.Min(CAFMAX, caf + c);
            Hud.Toast(name + " · enjoy!"); Hud.Chime();
        }

        public static string Clk(float v) => Mathf.FloorToInt(v / 60) + ":" + Mathf.FloorToInt(v % 60).ToString("00");
        public static string Mm(float v) => v >= 60 ? Mathf.RoundToInt(v / 60) + " min" : v + " s";
        public static string Fx(float f, float c)
        {
            if (f > 0 && c > 0) return $"+{Mm(f)} full · +{Mm(c)} caffeine";
            return f > 0 ? $"+{Mm(f)} full" : c > 0 ? $"+{Mm(c)} caffeine" : "";
        }
        /// <summary>HUD'daki küçük gösterge (JS: #buffs "☕ m:ss · 🍽 m:ss"; IMGUI yazı tipinde emoji yok).</summary>
        public static string BuffText()
        {
            if (caf <= 0 && full <= 0) return null;
            string s = caf > 0 ? "Kafein " + Clk(caf) : "";
            if (full > 0) s += (s.Length > 0 ? " · " : "") + "Tok " + Clk(full);
            return s;
        }

        // ---------- emlak ----------
        public class Prop { public string id, name; public int price, inc; }
        public static readonly Prop[] PROPS = {
            new Prop { id = "studyo", name = "Studio flat", price = 1500, inc = 25 },
            new Prop { id = "dukkan", name = "Corner shop", price = 4000, inc = 75 },
            new Prop { id = "ofis", name = "Office floor", price = 10000, inc = 200 },
            new Prop { id = "kule", name = "Skyscraper penthouse", price = 30000, inc = 650 } };
        public static int Rent() { int r = 0; foreach (var p in PROPS) if (Save.props.Contains(p.id)) r += p.inc; return r; }
        static float rentT;

        /// <summary>Oyun dururken (menü, film) çağrılmaz — JS: paused() iken döngü ilerlemez.</summary>
        public static void Tick(float dt)
        {
            full = Mathf.Max(0, full - dt); caf = Mathf.Max(0, caf - dt);
            if ((rentT += dt) >= 60)
            {
                rentT = 0; int r = Rent();
                if (r > 0) { Save.m += r; Hud.Toast("Kira geliri · " + Mission.Fmt(r)); }
            }
        }

        /// <summary>Yeni oyun/Play başında (domain reload kapalı).</summary>
        public static void Reset() { full = caf = 0; rentT = 0; }

        // ---------- kafe / restoran ----------
        public class Item { public string n; public int price; public float full, caf; public Item(string n, int p, float f, float c) { this.n = n; price = p; full = f; caf = c; } }
        public class Eatery { public string n, c; public Item[] m; }
        static readonly string[] CAFES = { "Bean & Bramble", "The Corner Café", "Kettle & Crumb", "Flat White Co.", "Lark Coffee", "Morning Glory", "The Daily Grind", "Copper Pot Café", "Tea & Toast", "Little Sparrow" };
        static readonly Item[] CAFE_MENU = { new Item("Espresso", 6, 0, 60), new Item("Flat white", 9, 0, 120), new Item("Almond croissant", 8, 120, 0), new Item("Full English breakfast", 24, 300, 60) };
        static readonly Eatery[] RESTOS = {
            new Eatery { n = "The Golden Plaice", c = "Fish & chips", m = new[] { new Item("Cod & chips", 18, 300, 0), new Item("Mushy peas", 5, 60, 0), new Item("Large haddock & chips", 28, 480, 0), new Item("Mug of tea", 3, 0, 60) } },
            new Eatery { n = "Kennington Pie & Mash", c = "Pie & mash", m = new[] { new Item("Pie & mash with liquor", 14, 300, 0), new Item("Jellied eels", 10, 180, 0), new Item("Double pie & mash", 22, 480, 0) } },
            new Eatery { n = "Spice Route", c = "Curry house", m = new[] { new Item("Chicken tikka masala", 22, 420, 0), new Item("Lamb rogan josh", 26, 480, 0), new Item("Garlic naan", 5, 60, 0), new Item("Masala chai", 4, 0, 90) } },
            new Eatery { n = "Trattoria Nonna", c = "Italian", m = new[] { new Item("Margherita pizza", 16, 300, 0), new Item("Spaghetti carbonara", 19, 360, 0), new Item("Tiramisù", 8, 120, 0), new Item("Espresso", 5, 0, 60) } },
            new Eatery { n = "The Red Lion", c = "Pub kitchen", m = new[] { new Item("Sunday roast", 28, 540, 0), new Item("Bangers & mash", 17, 360, 0), new Item("Scotch egg", 6, 90, 0) } },
            new Eatery { n = "Golden Dragon", c = "Chinese", m = new[] { new Item("Sweet & sour chicken", 18, 360, 0), new Item("Crispy duck pancakes", 24, 420, 0), new Item("Jasmine tea", 3, 0, 60) } },
            new Eatery { n = "Jerk Shack", c = "Caribbean", m = new[] { new Item("Jerk chicken, rice & peas", 19, 420, 0), new Item("Curry goat", 23, 480, 0), new Item("Fried plantain", 5, 60, 0) } },
            new Eatery { n = "Le Petit Bistro", c = "French", m = new[] { new Item("Steak frites", 32, 600, 0), new Item("Croque monsieur", 14, 240, 0), new Item("Café au lait", 5, 0, 90) } } };

        /// <summary>JS: eatInfo(i,j,t) — blok hash'iyle isim ve menü.</summary>
        public static Eatery EatInfo(int i, int j, string t)
        {
            double h = CityMath.Hash(i * 5 + 1, j * 3 - 7);
            return t == "kafe" ? new Eatery { n = CAFES[(int)(h * CAFES.Length)], c = "Café", m = CAFE_MENU } : RESTOS[(int)(h * RESTOS.Length)];
        }
    }
}
