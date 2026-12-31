using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using UnityEngine;
namespace AsfaltSehir.EditorTools
{
    /// <summary>cati_sayim: bütün blokları kurup çatı sayımı + geometri denetimi (-eskicati ile eski sistem).</summary>
    public static partial class AutoShot
    {
        static void RoofScan()
        {
            Do(() => Teleport(0, 0, 0, .3f, 9), 2); var L = RoofBlocks().ToList(); Do(() => ChunkManager.RoofTest = new ChunkManager.RoofReport());
            var ms = new List<double>(); var tri = new long[1];
            for (int k = 0; k < L.Count; k += 40) { int a = k; Do(() => { for (int q = a; q < Mathf.Min(a + 40, L.Count); q++) { var h = ChunkManager.I.RebuildHash(L[q].Item1, L[q].Item2); ms.Add(ChunkManager.BuildMs); tri[0] += long.Parse(h.Split(',')[2].Trim().Split(' ')[0]); } Resources.UnloadUnusedAssets(); }, .05f); }
            Do(() => { var R = ChunkManager.RoofTest; File.WriteAllText(Path.Combine(dir, "bina.csv"), R.bld.ToString()); File.WriteAllText(Path.Combine(dir, "cift.csv"), R.pair.ToString()); File.WriteAllLines(Path.Combine(dir, "hata.txt"), R.err.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value}").Concat(R.samples)); Log($"ÇATI: {L.Count} blok, yeni sistem {ChunkManager.RoofsOn}, hatalı {R.err.Values.Sum()}, üçgen {tri[0]}"); }, .2f);
        }
    }
}
