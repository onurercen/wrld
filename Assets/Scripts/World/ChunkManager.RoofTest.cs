using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using static AsfaltSehir.City;
using static AsfaltSehir.CityMath;

namespace AsfaltSehir
{
    /// <summary>Çatı sayımı ve geometri denetimi (yalnız test; RoofTest boşken hiçbir şey yapmaz). Denetim, kurulan üçgenlerin kendisine bakar.</summary>
    public partial class ChunkManager
    {
        public class RoofReport { public StringBuilder bld = new StringBuilder("i,j,q,st,n,w,d,top,ridge,tip,mahya,kirma,egim,sira,sirano,cx,cz,hata\n"), pair = new StringBuilder("i,j,q,tipA,tipB,sacak,mahya,stA,stB,katA,katB,ayniSira\n"); public Dictionary<string, int> err = new Dictionary<string, int>(); public List<string> samples = new List<string>(); }
        public static RoofReport RoofTest;
        static int tS, tF; static readonly Dictionary<Bld, string> tErr = new Dictionary<Bld, string>(); static readonly Dictionary<Bld, float> tRidge = new Dictionary<Bld, float>();
        static readonly List<(Fr F, float u, float v0, float y, float h, float dep, bool gab)> tDorm = new List<(Fr, float, float, float, float, float, bool)>();
        static string Fx(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static void RoofMark(Ctx x) { tS = x.S.TestT.Count; tF = facS.TestT.Count; tDorm.Clear(); }

        /// <summary>(px, pz) üstündeki en yüksek yüzey; steepOk: dike yakın yüzler de. roof: yalnız eğimli çatı yüzleri (x.S).</summary>
        static float TopAt(List<Vector3> tri, float px, float pz, float max)
        {
            float best = -99; for (int k = 0; k < tri.Count; k += 3)
            {
                Vector3 a = tri[k], b = tri[k + 1], c = tri[k + 2]; float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(den) < 1e-5f) continue;
                float u = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / den, v = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / den, w = 1 - u - v; if (u < -1e-3f || v < -1e-3f || w < -1e-3f) continue; float y = u * a.y + v * b.y + w * c.y; if (y > best && y < max) best = y;
            }
            return best;
        }
        static void RoofDone(Ctx x, Bld b, float top, float ridge)
        {
            if (RoofTest == null) return; tRidge[b] = ridge; var e = new HashSet<string>(); var info = new Dictionary<string, string>(); void Er(string n, string d = "") { if (e.Add(n)) info[n] = d; } var S = new List<Vector3>(); var A = new List<Vector3>();
            for (int k = tS; k < x.S.TestT.Count; k++) { var p = x.S.TestP[x.S.TestT[k]]; S.Add(p); A.Add(p); } for (int k = tF; k < facS.TestT.Count; k++) A.Add(facS.TestP[facS.TestT[k]]);
            // 1) taşma: hiçbir köşe örtülü yüzden dışarı, açık yüzden saçak payından fazla çıkmasın; komşu arsaya girmesin
            foreach (var p in A)
            {
                if (float.IsNaN(p.x + p.y + p.z)) { e.Add("nan"); continue; } if (p.y > ridge + 2.3f) continue;   // anten
                for (int q = 0; q < 4; q++) { var F = b.f[q].F; float v = (p.x - F.ox) * F.vx + (p.z - F.oz) * F.vz; float lim = (b.cov >> q & 1) != 0 ? .07f : .43f; if (v < -lim) Er((b.cov >> q & 1) != 0 ? "komsuya_tasma" : "sacak_tasma", $"yuz {q} v {Fx(v)} y-ust {Fx(p.y - top)}"); }
                if (p.y < top - .62f) e.Add("asagi_sarkma");
                foreach (var o in x.blds) { if (o == b) continue; float dx = p.x - o.cx, dz = p.z - o.cz, c = Mathf.Cos(o.a), s = Mathf.Sin(o.a); if (Mathf.Abs(dx * c - dz * s) < o.w / 2 - .09f && Mathf.Abs(dx * s + dz * c) < o.d / 2 - .09f) Er("komsu_icinde", $"y-ust {Fx(p.y - top)} o.ust-ust {Fx(o.Top - top)} pay {Fx(o.w / 2 - Mathf.Abs(dx * c - dz * s))},{Fx(o.d / 2 - Mathf.Abs(dx * s + dz * c))} o {Fx(o.cx)},{Fx(o.cz)}"); }
            }
            // 2) boşluk: tabanın her noktasının üstünde, bina tepesinden aşağıda olmayan bir yüzey bulunsun
            for (float u = -b.w / 2 + .06f; u < b.w / 2; u += .37f) for (float v = -b.d / 2 + .06f; v < b.d / 2; v += .37f) { var p = b.P(u, v); if (TopAt(A, p.x, p.y, 999) < top - .06f) { Er("bosluk", $"u {Fx(u)} v {Fx(v)}"); goto done; } }
            done:
            // 3) çatı pencereleri: önü yamaca otursun, arkası yamacın içinde bitsin, yan duvarı çatı kenarını aşmasın
            foreach (var d in tDorm)
            {
                foreach (float s in new[] { -.6f, .6f })
                {
                    var f = d.F.P(d.u + s, d.v0 + .02f); float yf = TopAt(S, f.x, f.y, ridge + .1f); if (yf < -50) { e.Add("pencere_disarida"); continue; } if (d.y - yf > .12f) Er("pencere_havada", Fx(d.y - yf));
                    var g = d.F.P(d.u + s * (d.gab ? .1f : 1), d.v0 + d.dep - .02f); float yb = TopAt(S, g.x, g.y, ridge + .1f), yt = d.y + d.h + (d.gab ? .45f : .1f); if (yb < -50 || yt - yb > .08f) Er("pencere_arkasi_acik", $"cati {Fx(yb - top)} pencere {Fx(yt - top)} dep {Fx(d.dep)}");
                }
            }
            // 4) eğimler: beşik 28–40°, mansart alt 66–72° / üst 15–21°
            if (b.row.type != R_FLAT) for (int k = 0; k < S.Count; k += 3) { var n = Vector3.Cross(S[k + 1] - S[k], S[k + 2] - S[k]); if (n.magnitude < 3) continue; { var G = b.f[b.row.count == 1 && LoneAcross(b) ? 2 : 0].F; if (b.row.type == R_GABLE && !b.row.hip && Mathf.Abs(n.x * G.ux + n.z * G.uz) > Mathf.Abs(n.x * G.vx + n.z * G.vz)) { float g = Mathf.Acos(Mathf.Clamp01(Mathf.Abs(n.y) / n.magnitude)) * Mathf.Rad2Deg; if (g > 36 && g < 53) continue; } }   // sokak alınlığının dik küçük çatısı
                float a = Mathf.Acos(Mathf.Clamp01(Mathf.Abs(n.y) / n.magnitude)) * Mathf.Rad2Deg; bool ok = b.row.type == R_GABLE ? a > (b.row.count > 1 ? 21 : 28) && a < 40 : a > 14.5f && a < 24.5f || a > 66 && a < 72; if (!ok && S[k].y < ridge + .1f && S[k + 1].y < ridge + .1f && S[k + 2].y < ridge + .1f) e.Add("egim_" + Mathf.RoundToInt(a / 5) * 5); }
            if (b.st > STON || b.tower) e.Add("modern_yapi"); tErr[b] = string.Join("+", e);
            foreach (var q in e) { RoofTest.err.TryGetValue(q, out int c); RoofTest.err[q] = c + 1; if (c < 12) RoofTest.samples.Add($"{q}: ({Fx(b.cx)},{Fx(b.cz)}) {Fx(b.w)}x{Fx(b.d)} tip {b.row.type} mahya {b.row.piles} usl {b.st} kat {b.n} ort {b.cov} | {(info.TryGetValue(q, out var dd) ? dd : "")}"); }
        }
        /// <summary>Baca: komşu binanın içine girmesin; ağzı bitişik mahyanın altında kalanlar ayrıca sayılır.</summary>
        static void StackDone(Ctx x, Bld b, bool sw, float up, float miss)
        {
            void N(string n, string d) { RoofTest.err.TryGetValue(n, out int c); RoofTest.err[n] = c + 1; if (c < 12) RoofTest.samples.Add($"{n}: ({Fx(b.cx)},{Fx(b.cz)}) {d}"); }
            N("bilgi_baca", ""); if (sw) N("bilgi_baca_taraf_degisti", ""); if (up > 0) N("bilgi_baca_yukseldi", Fx(up)); if (miss > .01f) N("bilgi_baca_alcak", Fx(miss)); bool bad = false;
            void P(Vector3 p) { if (p.y > b.ridge + up + 2.3f) return; foreach (var o in x.blds) { if (o == b) continue; float dx = p.x - o.cx, dz = p.z - o.cz, c = Mathf.Cos(o.a), s = Mathf.Sin(o.a); if (Mathf.Abs(dx * c - dz * s) < o.w / 2 - .09f && Mathf.Abs(dx * s + dz * c) < o.d / 2 - .09f) bad = true; } }
            for (int k = tS; k < x.S.TestT.Count; k++) P(x.S.TestP[x.S.TestT[k]]); for (int k = tF; k < facS.TestT.Count; k++) P(facS.TestP[facS.TestT[k]]); if (bad) N("baca_komsuda", "");
        }
        /// <summary>Eski Roof()'un vereceği çatı (aynı koşullar).</summary>
        static string OldRoof(Bld b)
        {
            float r = Geo.TH(b.cx, b.cz, 870); bool small = b.w < 4 || b.d < 5; if (b.tower) return "kule"; if (b.step > 0) return "kademeli"; if (b.st == VICT && !small) return b.free && r < .5f ? "kirma" : "besik";
            if (!small && !b.plainFront && b.n > 1 && (b.st == GEOR && r < .35f * b.mansK || b.st == STUC && r < .5f * b.mansK || b.st == MANS && r < .8f * b.mansK || b.st == STON && r < .6f * b.mansK)) return "mansart"; return b.st == GEOR && !small && !b.plainFront ? "gizli_besik" : "duz";
        }
        static string RoofKind(Bld b) => b.row == null ? OldRoof(b) : b.row.type == R_MANS ? "mansart" : b.row.type == R_FLAT ? "duz" : b.row.hip ? "kirma" : b.st == VICT ? "besik" : "besik_parapetli";
        static void RoofCensus(Ctx x, List<Bld> L, int q)
        {
            var id = new Dictionary<RoofRow, int>(); foreach (var b in L) { if (b.f == null) continue; if (b.row != null && !id.ContainsKey(b.row)) id[b.row] = id.Count + 1; tErr.TryGetValue(b, out var er); tRidge.TryGetValue(b, out float rd); RoofTest.bld.Append($"{x.i},{x.j},{q},{b.st},{b.n},{Fx(b.w)},{Fx(b.d)},{Fx(b.Top)},{Fx(rd)},{RoofKind(b)},{b.row?.piles ?? 0},{(b.row != null && b.row.hip ? 1 : 0)},{Fx(b.row != null ? Mathf.Atan(b.row.k) * Mathf.Rad2Deg : 0)},{b.row?.count ?? 0},{(b.row != null ? id[b.row] : 0)},{Fx(b.cx)},{Fx(b.cz)},{er}\n"); }
            var E = L.FindAll(RoofFit); for (int a = 0; a < E.Count; a++) for (int b = a + 1; b < E.Count; b++) { var A = E[a]; var Q = E[b]; if (!Abut(A, Q, A.face >= 0 && Q.face >= 0 ? .95f : .3f, out _, out _) || !RowMate(A, Q)) continue; tRidge.TryGetValue(A, out float ra); tRidge.TryGetValue(Q, out float rb); RoofTest.pair.Append($"{x.i},{x.j},{q},{RoofKind(A)},{RoofKind(Q)},{Fx(Mathf.Abs(A.Top - Q.Top))},{Fx(Mathf.Abs(ra - rb))},{A.st},{Q.st},{A.n},{Q.n},{(A.row != null && A.row == Q.row ? 1 : 0)}\n"); }
            tErr.Clear(); tRidge.Clear();
        }
    }
}
