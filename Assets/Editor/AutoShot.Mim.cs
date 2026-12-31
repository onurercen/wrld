using System.IO; using System.Linq; using System.Text; using UnityEngine;
namespace AsfaltSehir.EditorTools
{
    /// <summary>mim_sayim: bütün blokları kurup mimari özelliklerin (giydirme cephe, avlu, Gotik) listesini ve hatalarını yazar.</summary>
    public static partial class AutoShot
    {
        /// <summary>Gerçek oyuncu geçitlerden yürür. yol.txt (çıktı klasöründe): sayım satırları "yol,i,j,plan,x,z,...".</summary>
        static void MimGate()
        {
            StartAp(); int ok = 0, n = 0;
            foreach (var s in File.ReadAllLines(Path.Combine(dir, "yol.txt")))
            {
                var p = s.Split(','); var v = new System.Collections.Generic.List<Vector2>(); for (int k = 4; k + 1 < p.Length; k += 2) v.Add(new Vector2(float.Parse(p[k], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[k + 1], System.Globalization.CultureInfo.InvariantCulture))); string ad = p[1] + "_" + p[2]; n++;
                Do(() => { Clock.tod = .32f; Teleport(v[0].x, v[0].y, 0, .2f, 6); }, .6f); Walk(v[1]); float t0 = 0; Do(() => t0 = Time.time); Until("tünel " + ad, () => ap.Done || Time.time - t0 > 6, 8); if (n <= 3) Shot("gecit_" + ad, .3f); Do(() => Log($"ÖZET {ad} tünelde kamera uzaklığı {Vector3.Distance(Camera.main.transform.position, Ct.W(Pl.x, Pl.y + 1.6f, Pl.z)):F2}"));
                Walk(v.Skip(2).ToArray()); Until("avlu " + ad, () => ap.Done || Time.time - t0 > 22, 24); Do(() => { var e = v[v.Count - 1]; float d = Mathf.Sqrt((Pl.x - e.x) * (Pl.x - e.x) + (Pl.z - e.y) * (Pl.z - e.y)); bool g = d < .8f; if (g) ok++; Log($"ÖZET {ad} plan {p[3]} sona uzaklık {d:F2} {(g ? "GEÇTİ" : "TAKILDI")}"); ap.pts.Clear(); });
            }
            Do(() => Log($"ÖZET geçit yürüyüşü {ok}/{n}"));
        }
        static void MimScan()
        {
            Do(() => Teleport(0, 0, 0, .3f, 9), 2); var L = RoofBlocks().ToList(); Do(() => { ChunkManager.MimTest = new StringBuilder(); ChunkManager.MimErr.Clear(); });
            for (int k = 0; k < L.Count; k += 40) { int a = k; Do(() => { for (int q = a; q < Mathf.Min(a + 40, L.Count); q++) ChunkManager.I.RebuildHash(L[q].Item1, L[q].Item2); Resources.UnloadUnusedAssets(); }, .05f); }
            for (int k = 0; k < ChunkManager.OrgCount; k++) { int o = k; Do(() => { var c = ChunkManager.OrgAt(o); ChunkManager.I.UpdateChunks(c.x, c.y, 200); Log("ÖZET " + ChunkManager.OrgWalk(o)); }, .05f); }
            Do(() => { File.WriteAllText(Path.Combine(dir, "mim.csv"), ChunkManager.MimTest.ToString()); File.WriteAllLines(Path.Combine(dir, "mimhata.txt"), ChunkManager.MimErr.Distinct()); Log($"ÖZET: {L.Count} blok, mimari hata {ChunkManager.MimErr.Distinct().Count()}"); }, .2f);
        }
    }
}
