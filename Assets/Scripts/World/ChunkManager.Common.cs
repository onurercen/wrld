using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>
    /// Clapham Common (Unity'ye özel; sehir.html'de yok). Gerçekteki gibi kabaca dik üçgen: kuzey ve batı kenarı düz,
    /// güneydoğu kenarı (South Side) kuzeydoğudan güneybatıya çapraz. Kuzeydoğu köşesi oyundaki "Clapham" semt etiketinin
    /// hemen batısında (gerçekte Clapham Old Town ortak alanın kuzeydoğusunda). 10 blok; içinden geçen caddeler ve yaya
    /// yolları korunur, binalar kurulmaz. Gerçek yerlerine göre: KD köşede Holy Trinity kilisesi ve Cock Pond,
    /// doğu-ortada bandstand, batıda Mount Pond (adacıklı), güneyde Long Pond, güneydoğu kenarında Eagle Pond.
    /// </summary>
    public partial class ChunkManager
    {
        public static readonly (int i, int j)[] COMMON = {
            (-16, 24), (-15, 24), (-14, 24), (-13, 24),
            (-16, 25), (-15, 25), (-14, 25),
            (-16, 26), (-15, 26),
            (-16, 27) };
        static HashSet<(int, int)> commonSet;
        public static bool InCommon(int i, int j) { if (commonSet == null) commonSet = new HashSet<(int, int)>(COMMON); return commonSet.Contains((i, j)); }
        public static readonly Landmarks.Label CommonLabel = new Landmarks.Label { name = "Clapham Common", x = -930, z = 1622 };

        // yapılar: (tür, x, z, yarıçap x, yarıçap z) şehir koordinatında; ağaç ve patika bunların çevresinden kaçar
        static readonly (string k, float x, float z, float rx, float rz)[] CFEAT = {
            ("church", -797, 1562, 13, 7.5f), ("cock", -812, 1584, 4.5f, 4.5f), ("band", -864, 1568, 5.5f, 5.5f),
            ("mount", -992, 1632, 14, 9), ("long", -928, 1696, 15, 5), ("eagle", -862, 1636, 9, 7) };
        // patikalar: köşeden köşeye çapraz yürüyüş yolları (bandstand'a uğrar)
        static readonly Vector2[][] CPATH = {
            new[] { new Vector2(-778, 1547), new Vector2(-864, 1568), new Vector2(-1014, 1716) },
            new[] { new Vector2(-1014, 1547), new Vector2(-864, 1568), new Vector2(-842, 1652) },
            new[] { new Vector2(-1014, 1603), new Vector2(-930, 1652), new Vector2(-904, 1716) } };

        static void CommonBlock(Ctx x, BlockInfo info)
        {
            float x0 = x.x0, z0 = x.z0, w = x.w, ax = x.ax, az = x.az, A = x.A;
            var segs = info.kind == BlockKind.Ave ? info.ave.Keys.ToList() : new List<Net.Seg>();
            bool Road(float px, float pz, float m) => MinSegD(segs, px, pz) < m;
            Color gravel = C("#d6cbb2"), water = C("#4f8fb8"), rim = C("#9c968a"), grass = C("#5f9e48");
            if (info.kind == BlockKind.Ave)
            {   // cadde geçen blok: kaldırım caddenin kenarına kadar, çimen kaldırımın içinde
                x.S.SlabPred(x0, z0, x0 + w, z0 + w, 0, .25f, cWalk, (px, pz) => !Road(px, pz, RW));
                x.S.SlabPred(ax, az, ax + A, az + A, .245f, .295f, grass, (px, pz) => !Road(px, pz, RW + SW));
            }
            else x.S.Box(ax, .245f, az, ax + A, .295f, az + A, grass);
            bool Inside(float px, float pz, float m) => px > ax + m && px < ax + A - m && pz > az + m && pz < az + A - m && !Road(px, pz, RW + SW + m);
            float Feat(float px, float pz)
            {   // en yakın yapıya normalize uzaklık (1 = kenarı)
                float best = 9;
                foreach (var f in CFEAT) best = Mathf.Min(best, Hypot((px - f.x) / f.rx, (pz - f.z) / f.rz));
                return best;
            }
            // patikalar
            var onPath = new List<Vector2>();
            foreach (var P in CPATH)
                for (int s = 0; s + 1 < P.Length; s++)
                {
                    var a = P[s]; var b = P[s + 1]; float L = (b - a).magnitude; var d = (b - a) / L; float ang = Mathf.Atan2(-d.y, d.x);
                    for (float t = 0; t < L; t += 1.4f)
                    {
                        var p = a + d * t;
                        if (!Inside(p.x, p.y, 1.2f) || Feat(p.x, p.y) < 1.05f) continue;
                        x.S.OBox(p.x, p.y, 1.8f, 2.4f, ang, .25f, .31f, gravel); onPath.Add(p);
                    }
                }
            // yapılar (merkezi bu bloğun içindeyse)
            foreach (var f in CFEAT)
            {
                if (f.x < ax || f.x > ax + A || f.z < az || f.z > az + A) continue;
                if (Road(f.x, f.z, RW + SW + Mathf.Max(f.rx, f.rz))) { Debug.LogWarning($"[AsfaltSehir] Clapham Common: {f.k} caddeye denk geliyor, atlandı"); continue; }
                switch (f.k)
                {
                    case "church": HolyTrinity(x, f.x, f.z); break;
                    case "band": Bandstand(x, f.x, f.z); break;
                    default:
                    {   // göl: taş kenar + su, Mount Pond'da ağaçlı adacık; çarpışma: elipsin içi (kutularla)
                        float rx = f.rx, rz = f.rz;
                        x.S.Cyl(f.x, .24f, f.z, rx + .6f, .1f, rz + .6f, rim, 28);
                        x.S.Cyl(f.x, .3f, f.z, rx, .08f, rz, f.k == "cock" ? C("#7fc3e0") : water, 28);
                        for (int k = 0; k < 3; k++)
                        {   // elipsi üç yatay kutuyla örten çarpışma (yürüyerek göle girilmesin)
                            float zz = (k - 1) * rz * .62f, hw = rx * Mathf.Sqrt(Mathf.Max(0, 1 - (zz / rz) * (zz / rz)) ) * .92f;
                            x.cols.Add(Col.AABB(f.x - hw, f.z + zz - rz * .33f, f.x + hw, f.z + zz + rz * .33f, .4f));
                        }
                        if (f.k == "mount")
                        {
                            float ix = f.x + 3, iz = f.z - 1;
                            x.S.Cyl(ix, .3f, iz, 3.2f, .25f, 2.6f, C("#6f9e4a"), 14);
                            x.T.Tree(ix - .8f, .5f, iz, 1.1f, cTrunk, cLeaf); x.T.Tree(ix + 1.2f, .5f, iz + .6f, .9f, cTrunk, C("#3f7f33"));
                        }
                        if (f.k == "eagle")
                            for (int k = 0; k < 10; k++) { float a = k * .63f; x.S.Box(f.x + Mathf.Cos(a) * rx * .97f - .15f, .3f, f.z + Mathf.Sin(a) * rz * .97f - .15f, f.x + Mathf.Cos(a) * rx * .97f + .15f, 1.3f, f.z + Mathf.Sin(a) * rz * .97f + .15f, C("#7f8f3a")); }
                        break;
                    }
                }
            }
            // ağaçlar: yapılardan, patikadan ve caddeden uzak; kenarlara doğru sık (ortak alanın açık çayırı ortada)
            var tr = new List<Vector4>();
            for (int k = 0; k < 26; k++)
            {
                float px = ax + 2 + x.R() * (A - 4), pz = az + 2 + x.R() * (A - 4);
                if (!Inside(px, pz, 1.5f) || Feat(px, pz) < 1.35f) continue;
                bool nearPath = false; foreach (var p in onPath) if (Mathf.Abs(p.x - px) < 2.6f && Mathf.Abs(p.y - pz) < 2.6f) { nearPath = true; break; }
                if (nearPath) continue;
                float edge = Mathf.Min(Mathf.Min(px - ax, ax + A - px), Mathf.Min(pz - az, az + A - pz));
                if (edge > 9 && x.R() < .55f) continue;
                tr.Add(new Vector4(px, .29f, pz, .85f + x.R() * .7f));
            }
            Trees(x, tr);
            // patika kenarında banklar
            for (int k = 0; k < onPath.Count; k += 9)
            {
                var p = onPath[k]; float bx = p.x + 2, bz = p.y;
                if (!Inside(bx, bz, 1) || Feat(bx, bz) < 1.2f) continue;
                x.S.Box(bx - .3f, .3f, bz - .9f, bx + .3f, .75f, bz + .9f, C("#6b4a2e"));
            }
        }

        /// <summary>Holy Trinity Clapham (1776): sarı-kahve tuğla Gürcü kilisesi, beyaz sütunlu kuzey portiği, batıda saat kulesi ve kubbeli fener.</summary>
        static void HolyTrinity(Ctx x, float cx, float cz)
        {
            Color brick = C("#c39a68"), white = C("#efe9dc"), roof = C("#5b5f66"), clock = C("#1f2a33"), gold = C("#d8b04a");
            float x0 = cx - 9, x1 = cx + 11, z0 = cz - 6, z1 = cz + 6;   // gövde doğu-batı
            x.W.Box(x0, .25f, z0, x1, 10, z1, brick);
            x.S.Box(x0 - .2f, 9.6f, z0 - .2f, x1 + .2f, 10.3f, z1 + .2f, white);
            x.S.Gable((x0 + x1) / 2, cz, x1 - x0, z1 - z0, 0, 10.3f, 13.2f, roof, brick, true);
            // kuzey portiği (Clapham Common North Side'a bakar; şehirde kuzey = -z)
            x.S.Box(cx - 4, .25f, z0 - 4, cx + 4, .6f, z0, white);
            for (int k = 0; k < 4; k++) x.S.Cyl(cx - 3.2f + k * 2.13f, .6f, z0 - 3.4f, .35f, 6.4f, .35f, white, 10);
            x.S.Box(cx - 4.2f, 7, z0 - 4.2f, cx + 4.2f, 7.8f, z0, white);
            x.S.Gable(cx, z0 - 2.1f, 8.4f, 4.2f, Mathf.PI / 2, 7.8f, 9.6f, white, white, true);
            // batı kulesi: kare gövde, saat, sekizgen fener, kubbe, alem
            float tx = x0 - 2.6f;
            x.W.Box(tx - 2.6f, .25f, cz - 2.6f, tx + 2.6f, 16, cz + 2.6f, brick);
            x.S.Box(tx - 2.8f, 15.6f, cz - 2.8f, tx + 2.8f, 16.4f, cz + 2.8f, white);
            x.S.Box(tx - 1, 12.6f, cz - 2.72f, tx + 1, 14.6f, cz - 2.62f, clock);   // saat (kuzey yüzü)
            x.S.Box(tx - .75f, 12.85f, cz - 2.8f, tx + .75f, 14.35f, cz - 2.72f, white);
            x.S.Box(tx - .06f, 13.5f, cz - 2.86f, tx + .06f, 14.2f, cz - 2.8f, clock); x.S.Box(tx - .06f, 13.54f, cz - 2.86f, tx + .5f, 13.66f, cz - 2.8f, clock);
            x.S.Cyl(tx, 16.4f, cz, 2.1f, 3.6f, 2.1f, white, 8);
            x.S.Cyl(tx, 20, cz, 2.2f, .4f, 2.2f, white, 8);
            x.S.Cyl(tx, 20.4f, cz, 2, 1.8f, 2, C("#6f8f86"), 8, .25f);
            x.S.Cyl(tx, 22.2f, cz, .12f, 1.6f, .12f, gold, 6);
            x.cols.Add(Col.AABB(x0, z0, x1, z1, 13)); x.cols.Add(Col.AABB(tx - 2.6f, cz - 2.6f, tx + 2.6f, cz + 2.6f, 22));
            x.cols.Add(Col.AABB(cx - 4, z0 - 4, cx + 4, z0, 9));
        }

        /// <summary>Bandstand (1890, Londra'nın en büyüğü): sekizgen taş kaide, ince döküm sütunlar, yeşil çatı, yaldızlı alem.</summary>
        static void Bandstand(Ctx x, float cx, float cz)
        {
            Color stone = C("#d8d0bf"), iron = C("#2f5d4a"), roof = C("#3e6e58"), gold = C("#d8b04a"), cream = C("#efe9dc");
            x.S.Cyl(cx, .25f, cz, 5.4f, .95f, 5.4f, stone, 8);
            x.S.Cyl(cx, 1.2f, cz, 5.2f, .08f, 5.2f, C("#8a6a4a"), 8);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4 + Mathf.PI / 8, px = cx + Mathf.Cos(a) * 4.7f, pz = cz + Mathf.Sin(a) * 4.7f;
                x.S.Cyl(px, 1.2f, pz, .13f, 3.4f, .13f, iron, 6);
                float b = a + Mathf.PI / 4, qx = cx + Mathf.Cos(b) * 4.7f, qz = cz + Mathf.Sin(b) * 4.7f;
                x.S.OBox((px + qx) / 2, (pz + qz) / 2, 3.5f, .08f, Mathf.Atan2(-(qz - pz), qx - px), 1.2f, 2.1f, iron);   // korkuluk
            }
            x.S.Cyl(cx, 4.6f, cz, 5.5f, .45f, 5.5f, cream, 8);
            x.S.Cyl(cx, 5.05f, cz, 5.4f, 2.2f, 5.4f, roof, 8, .18f);
            x.S.Cyl(cx, 7.25f, cz, .55f, .9f, .55f, roof, 8, .3f);
            x.S.Cyl(cx, 8.15f, cz, .1f, 1.1f, .1f, gold, 6);
            x.cols.Add(Col.Circle(cx, cz, 5.4f, 1.2f));
        }
    }
}
