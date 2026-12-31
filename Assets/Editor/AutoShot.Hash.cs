using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEngine;
namespace AsfaltSehir.EditorTools
{
    /// <summary>cati_ozet: blokların bütün mesh verisinin (köşe, normal, renk, uv, üçgen, ad, malzeme) ve çarpışma kutularının bit düzeyinde özeti. Eski ve yeni kodda aynı dosya çalışır.</summary>
    public static partial class AutoShot
    {
        static ulong hh; static void HB(byte[] b) { foreach (var q in b) { hh ^= q; hh *= 1099511628211UL; } }
        static void HA<T>(T[] a) where T : unmanaged { var s = System.Runtime.InteropServices.MemoryMarshal.AsBytes(new ReadOnlySpan<T>(a)); for (int k = 0; k + 7 < s.Length; k += 8) { hh ^= BitConverter.ToUInt64(s.Slice(k, 8)); hh *= 1099511628211UL; } for (int k = s.Length & ~7; k < s.Length; k++) { hh ^= s[k]; hh *= 1099511628211UL; } }
        static readonly List<Vector4> uvL = new List<Vector4>();
        static string BlockHash(int i, int j)
        {
            // Geo.wr bütün oyunun ortak sayacı (silindir dokusunun başlangıcı kurulma sırasına bağlı): ölçümde her bloktan önce başa alınır
            var fl = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance; var wr = typeof(Geo).GetField("wr", fl).GetValue(null); var fresh = new System.Random(7);
            foreach (var q in typeof(System.Random).GetFields(fl)) if (!q.IsStatic) { var v = q.GetValue(fresh); q.SetValue(wr, v is Array ar ? ar.Clone() : v); }
            string head = ChunkManager.I.RebuildHash(i, j); var ch = ChunkManager.I.Chunks.First(c => c.i == i && c.j == j); var sb = new StringBuilder(); const ulong Z = 14695981039346656037UL;
            var M = ch.go.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh).ToArray(); void Part(string n, Action a) { hh = Z; a(); sb.Append(n).Append('=').Append(hh.ToString("x16")).Append(' '); }
            Part("ad", () => { foreach (var m in M) HB(Encoding.UTF8.GetBytes(m.name)); }); Part("malzeme", () => { foreach (var m in M) { var r = m.GetComponent<MeshRenderer>(); if (r && r.sharedMaterial) HB(Encoding.UTF8.GetBytes(r.sharedMaterial.name)); } });
            Part("kose", () => { foreach (var m in M) HA(m.sharedMesh.vertices); }); Part("normal", () => { foreach (var m in M) HA(m.sharedMesh.normals); }); Part("renk", () => { foreach (var m in M) HA(m.sharedMesh.colors32); }); Part("ucgen", () => { foreach (var m in M) HA(m.sharedMesh.triangles); });
            foreach (var m in M) { var mm = m; Part("uv0:" + m.name.Replace(' ', '_'), () => { int dm = mm.sharedMesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0); HA(new[] { dm }); if (dm == 2) { var t = new List<Vector2>(); mm.sharedMesh.GetUVs(0, t); HA(t.ToArray()); } else if (dm == 3) { var t = new List<Vector3>(); mm.sharedMesh.GetUVs(0, t); HA(t.ToArray()); } else if (dm == 4) { mm.sharedMesh.GetUVs(0, uvL); HA(uvL.ToArray()); } }); }
            for (int u = 1; u < 2; u++) { int uu = u; Part("uv" + u, () => { foreach (var m in M) { m.sharedMesh.GetUVs(uu, uvL); HA(uvL.ToArray()); } }); }
            Part("carpisma", () => { foreach (var c in ch.cols) HA(new[] { c.cx, c.cz, c.hw, c.hd, c.c, c.s, c.h }); }); Part("lamba", () => { foreach (var l in ch.lamps) HA(new[] { l }); HA(new[] { ch.spots.Count, ch.solid.Count }); });
            Part("esyaAd", () => { foreach (var (n, m) in ch.ins.Mats().OrderBy(q => q.name, StringComparer.Ordinal)) HB(Encoding.UTF8.GetBytes(n)); });
            Part("esyaYer", () => { foreach (var t in ch.ins.Mats().Select(q => q.name + string.Join(",", Enumerable.Range(0, 16).Select(k => BitConverter.SingleToInt32Bits(q.m[k])))).OrderBy(q => q, StringComparer.Ordinal)) HB(Encoding.UTF8.GetBytes(t)); });
            typeof(ChunkManager).GetMethod("BuildDetail", fl).Invoke(null, new object[] { ch }); var Y = ch.near.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh).ToArray();   // yakın cephe
            Part("yakin", () => { foreach (var m in Y) { HB(Encoding.UTF8.GetBytes(m.name)); HA(m.sharedMesh.vertices); HA(m.sharedMesh.normals); HA(m.sharedMesh.colors32); HA(m.sharedMesh.triangles); m.sharedMesh.GetUVs(0, uvL); HA(uvL.ToArray()); m.sharedMesh.GetUVs(1, uvL); HA(uvL.ToArray()); } });
            return sb + head;
        }
        /// <summary>Taranan alan: merkez, bütün semtler, nehir ve banliyö örneği. part/parts: paralel koşular için dilim.</summary>
        static IEnumerable<(int, int)> RoofBlocks() { for (int i = -18; i <= 18; i++) for (int j = -13; j <= 16; j++) yield return (i, j); for (int i = -26; i <= -19; i++) for (int j = 4; j <= 24; j += 3) yield return (i, j); for (int i = -8; i <= 8; i += 2) for (int j = 17; j <= 30; j += 2) yield return (i, j); }
        static void HashAll()
        {
            Do(() => Teleport(0, 0, 0, .3f, 9), 2); var L = RoofBlocks().ToList(); var sb = new StringBuilder();
            for (int k = 0; k < L.Count; k += 40) { int a = k; Do(() => { for (int q = a; q < Mathf.Min(a + 40, L.Count); q++) sb.Append($"{L[q].Item1},{L[q].Item2}: {BlockHash(L[q].Item1, L[q].Item2)}\n"); Resources.UnloadUnusedAssets(); }, .05f); }
            for (int q = 0; q < 40; q++) { int a = q; Do(() => sb.Append($"tekrar {L[a].Item1},{L[a].Item2}: {BlockHash(L[a].Item1, L[a].Item2)}\n")); }
            Do(() => { File.WriteAllText(Path.Combine(dir, "ozet.txt"), sb.ToString()); Log($"ÖZET: {L.Count} blok"); }, .2f);
        }
    }
}
