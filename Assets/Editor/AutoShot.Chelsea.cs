using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AsfaltSehir.EditorTools
{
    /// <summary>
    /// Chelsea sokak ağı pilotunun testleri. Aynı senaryolar eski ızgarayla (-eskiizgara) ve yeni ağla çalışır; kameralar sabittir.
    /// ch_dokum: bina çarpışmaları (CSV) + blok özetleri · ch_foto: sabit kameralar · ch_perf: ölçüm.
    /// </summary>
    public static partial class AutoShot
    {
        const float CX0 = -960, CZ0 = 320, CX1 = -640, CZ1 = 640;
        static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Önce/sonra karşılaştırmasının sabit kameraları: (ad, kamera, hedef). Göz hizasındakiler iki düzende de asfaltta kalan noktalarda.</summary>
        static readonly (string n, float x, float y, float z, float tx, float ty, float tz)[] CAMS = {
            ("k01_kus_guney", -800, 210, 800, -800, 0, 500), ("k02_kus_bati", -1090, 170, 480, -830, 0, 480), ("k03_kus_kuzey", -790, 130, 235, -800, 0, 430),
            ("k04_egik_kuzeybati", -965, 55, 325, -850, 0, 430), ("k05_egik_guneydogu", -640, 60, 660, -760, 0, 540),
            ("k06_kings_dogu", -690, 1.8f, 419, -790, 3, 441), ("k07_kings_bati", -880, 1.8f, 487, -800, 3, 445), ("k08_fulham_guney", -752, 1.8f, 473, -768, 3, 600),
            ("k09_fulham_bati", -880, 1.8f, 531, -790, 3, 488), ("k10_kapi_kuzey", -832, 1.8f, 314, -822, 3, 420), ("k11_kapi_guney", -768, 1.8f, 646, -768, 3, 520),
            ("k12_kapi_bati", -966, 1.8f, 384, -860, 3, 400), ("k13_kapi_kuzeydogu", -704, 1.8f, 314, -716, 3, 400) };

        static readonly (string n, float x, float y, float z, float tx, float ty, float tz)[] SOKAK = {
            ("s01_pelham_mews", -774, 1.8f, 351.6f, -800, 2.2f, 351.9f), ("s02_beaufort_mews", -713, 1.8f, 381.5f, -740, 2.2f, 381.5f), ("s03_rossetti_mews", -699, 1.8f, 543.5f, -670, 2.2f, 543.5f),
            ("s04_paultons_square", -848, 1.8f, 588, -872, 2.5f, 571), ("s05_paultons_kus", -838, 28, 604, -872, 0, 572), ("s06_chelsea_square", -853, 1.8f, 426, -874, 2.5f, 412), ("s07_chelsea_kus", -848, 26, 440, -872, 0, 412),
            ("s08_manor", -836, 1.8f, 520, -838, 3, 580), ("s09_dovehouse", -950, 1.8f, 444, -900, 3, 440), ("s10_flood", -700, 1.8f, 505, -700, 3, 575), ("s11_cale", -950, 1.8f, 383, -890, 3, 382), ("s12_kings_magaza", -770, 1.8f, 436, -720, 3, 424),
            ("s13_fulham_magaza", -800, 1.8f, 491, -850, 3, 512), ("s14_britten", -768, 1.8f, 330, -757, 2.5f, 353), ("s15_terrace", -930, 1.8f, 609, -860, 3, 607), ("s16_mews_kus", -790, 24, 376, -795, 0, 350), ("s17_mews_dip", -815, 1.8f, 352, -780, 2.2f, 351.7f) };

        static void Chelsea()
        {
            if (scen == "ch_dokum")
            {
                Do(() => { Clock.tod = .3f; Teleport(-800, 480, 0, .3f, 9); }, 2);
                Do(() =>
                {
                    var sb = new StringBuilder("i,j,cx,cz,hw,hd,c,s,h\n"); int n = 0;
                    foreach (var ch in ChunkManager.I.Chunks.OrderBy(q => q.i * 100 + q.j))
                    {
                        if (ch.i < -16 || ch.i > -10 || ch.j < 4 || ch.j > 10) continue;
                        foreach (var c in ch.cols) { if (c.h < 5 || c.round || c.step || c.hw < 1.5f || c.hd < 1.5f) continue; n++; sb.Append($"{ch.i},{ch.j},{N(c.cx)},{N(c.cz)},{N(c.hw)},{N(c.hd)},{N(c.c)},{N(c.s)},{N(c.h)}\n"); }
                    }
                    File.WriteAllText(Path.Combine(dir, "binalar.csv"), sb.ToString()); Log($"DÖKÜM: {n} bina kutusu");
                    var s2 = new StringBuilder("i,j,cx,cz,hw,hd,c,s,h,yuvarlak\n");
                    foreach (var ch in ChunkManager.I.Chunks) { if (ch.i < -16 || ch.i > -10 || ch.j < 4 || ch.j > 10) continue; foreach (var c in ch.cols) s2.Append($"{ch.i},{ch.j},{N(c.cx)},{N(c.cz)},{N(c.hw)},{N(c.hd)},{N(c.c)},{N(c.s)},{N(c.h)},{(c.round ? 1 : 0)}\n"); }
                    File.WriteAllText(Path.Combine(dir, "tumcarpisma.csv"), s2.ToString());
                }, .5f);
                Do(() =>
                {   // blok özetleri: pilot çevresi + şehrin başka köşeleri
                    var L = new List<(int, int)>(); for (int i = -18; i <= -8; i++) for (int j = 2; j <= 12; j++) L.Add((i, j));
                    foreach (var q in new[] { (0, 0), (-3, 8), (2, 3), (-2, 2), (8, 9), (5, 28), (-14, 25), (1, 13), (-1, -13), (3, -8), (20, 9), (-24, 6), (12, 25), (-7, 2) }) L.Add(q);
                    var sb = new StringBuilder(); foreach (var (i, j) in L) sb.Append($"{i},{j}: {ChunkManager.I.RebuildHash(i, j)} kurulum {ChunkManager.BuildMs.ToString("F1", CultureInfo.InvariantCulture)}\n");
                    File.WriteAllText(Path.Combine(dir, "ozet.txt"), sb.ToString()); Log($"ÖZET: {L.Count} blok");
                }, 1);
                return;
            }
            if (scen == "ch_foto")
            {
                foreach (var c in CAMS)
                {
                    Do(() => { Clock.tod = .3f; Rig.enabled = true; Teleport(Mathf.Clamp(c.x, -940, -660), Mathf.Clamp(c.z, 330, 630), 0, .3f, 9); FreeCam(c.x, c.y, c.z, c.tx, c.ty, c.tz); }, 2.2f);
                    Do(() => Clock.tod = .3f, .2f); Shot(c.n, .5f);
                }
                return;
            }
            if (scen == "ch_sokak")
            {   // göz hizası + alçak kuşbakışı; -saat ve -islak ile gece/ıslak
                var ar = Environment.GetCommandLineArgs(); float Arg(string n, float v) { int k = Array.IndexOf(ar, n); return k < 0 ? v : float.Parse(ar[k + 1], CultureInfo.InvariantCulture); } float tod = Arg("-saat", .3f); int wet = (int)Arg("-islak", 0); string only = Array.IndexOf(ar, "-kam") < 0 ? "" : ar[Array.IndexOf(ar, "-kam") + 1];
                Do(() => Save.wet = wet);
                foreach (var c in SOKAK)
                {
                    if (only != "" && !only.Split(',').Any(q => c.n.StartsWith(q))) continue;
                    Do(() => { Clock.tod = tod; Rig.enabled = true; { var bk = new Vector2(c.x - c.tx, c.z - c.tz).normalized * 14; Teleport(c.x + bk.x, c.z + bk.y, 0, .3f, 9); } FreeCam(c.x, c.y, c.z, c.tx, c.ty, c.tz); }, 2);
                    Do(() => Clock.tod = tod, .2f); Shot(c.n, .4f);
                }
                return;
            }
            if (scen == "ch_perf")
            {
                var recs = new List<(string n, Unity.Profiling.ProfilerRecorder r)>();
                void Start()
                {
                    void R(Unity.Profiling.ProfilerCategory c, string n) => recs.Add((n, Unity.Profiling.ProfilerRecorder.StartNew(c, n, 400)));
                    R(Unity.Profiling.ProfilerCategory.Internal, "PlayerLoop"); R(Unity.Profiling.ProfilerCategory.Render, "Camera.Render"); R(Unity.Profiling.ProfilerCategory.Render, "Batches Count");
                    R(Unity.Profiling.ProfilerCategory.Render, "Triangles Count"); R(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame"); foreach (var n in Perf.Names) R(Unity.Profiling.ProfilerCategory.Scripts, n);
                }
                void Stop(string tag)
                {
                    foreach (var (n, r) in recs)
                    {
                        if (!r.Valid || r.Capacity < 1) { r.Dispose(); continue; }
                        bool t = r.UnitType == Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds; var v = new List<double>(); for (int i = 0; i < r.Count; i++) v.Add(r.GetSample(i).Value); r.Dispose(); if (v.Count == 0) continue; v.Sort(); double k = n == "PlayerLoop" || n == "Camera.Render" || t ? 1e6 : 1;
                        Log(string.Format(CultureInfo.InvariantCulture, "CHPERF;{0};{1};ort;{2:F3};medyan;{3:F3};p95;{4:F3};n;{5};p10;{6:F3}", tag, n, v.Average() / k, v[v.Count / 2] / k, v[(int)(v.Count * .95)] / k, v.Count, v[v.Count / 10] / k));
                    }
                    recs.Clear();
                }
                foreach (var c in CAMS.Where(q => q.n.StartsWith("k01") || q.n.StartsWith("k05") || q.n.StartsWith("k07") || q.n.StartsWith("k08") || q.n.StartsWith("k11")))
                {
                    Do(() => { UnityEngine.Random.InitState(7); Clock.tod = .3f; Rig.enabled = true; Teleport(Mathf.Clamp(c.x, -940, -660), Mathf.Clamp(c.z, 330, 630), 0, .3f, 9); FreeCam(c.x, c.y, c.z, c.tx, c.ty, c.tz); }, 3);
                    Do(Start, 4); Do(() => Stop(c.n));
                }
                return;
            }
            ChelseaTests();
        }
        static partial void ChelseaTests();
    }
}
