using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>Mimari sayımı ve denetimi (yalnız test: MimTest != null). Giydirme cephe: bina listesi, kapsam, komşuya taşma.</summary>
    public partial class ChunkManager
    {
        public static StringBuilder MimTest; public static readonly List<string> MimErr = new List<string>();
        static string Fz(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        /// <summary>Oyuncu gibi yürür: kaldırımdan geçitten avluya (ve ara kanattan öteye); takılırsa hata. Kanat, eşya ve bina çakışması da denetlenir.</summary>
        static void CourtCensus(Ctx x, List<Bld> L)
        {
            var c = x.ct; if (c == null || c.gate == null) return; var g = c.gate; var F = g.f[g.gq].F; float D = g.f[g.gq < 2 ? 2 : 0].len; string at = $"{x.i},{x.j}"; var pc = F.P(g.gu, D + 2); var fr = F.P(g.gu, -9);
            MimTest.Append($"avlu,{x.i},{x.j},{c.q},{c.kind},{c.surf},{c.mot},{Fz(c.x1 - c.x0)},{Fz(c.H)},{g.st},{Fz(F.P(g.gu, 0).x)},{Fz(F.P(g.gu, 0).y)},{Fz(-F.vx)},{Fz(-F.vz)},{Fz(D)},{Fz(GateSpring(g) + GateRise(g) - .25f)},{Fz((c.x0 + c.x1) / 2)},{Fz((c.z0 + c.z1) / 2)},{c.wings.Count},{(c.hasLot ? 1 : 0)}\n");
            bool Walk(Fr W, float u, float v0, float v1)
            {   // düz yürüyüş + itilme; geçidin ekseninden 1,4 m'den çok sapmadan karşıya varmalı
                int open = 0; foreach (float off in new[] { .35f, -.75f, .75f }) { var p = W.P(u + off, v0); bool ok = false; float px = p.x, pz = p.y; for (int k = 0; k < 400; k++) { px += W.vx * .08f; pz += W.vz * .08f; foreach (var o in x.cols) o.PushOut(ref px, ref pz, .4f); float dv = (px - W.ox) * W.vx + (pz - W.oz) * W.vz; if (dv > v1) { ok = true; break; } } if (ok) open++; } return open >= 2;
            }
            { var yol = $"yol,{x.i},{x.j},{c.kind}"; void Pt(Vector2 p) => yol += $",{Fz(p.x)},{Fz(p.y)}"; float ln = .75f; foreach (float la in new[] { .75f, -.75f, 1, -1 }) { bool bos = true; for (float v = -2.4f; v < D; v += .2f) { var p = F.P(g.gu + la, v); foreach (var o in x.cols) if (o.lo <= 0 && o.Contains(p.x, p.y, .42f)) bos = false; } if (bos) { ln = la; break; } } Pt(F.P(g.gu + ln, -2.4f)); Pt(F.P(g.gu + ln, D / 2)); Pt(F.P(g.gu + ln, D + 1.6f)); foreach (var w in c.wings) if (w.gq >= 0) { var W = w.f[w.gq].F; float wd = w.f[w.gq < 2 ? 2 : 0].len; bool rev = W.vx * F.vx + W.vz * F.vz < 0; Pt(W.P(w.gu, rev ? wd + 1.3f : -1.3f)); Pt(W.P(w.gu, wd / 2)); Pt(W.P(w.gu, rev ? -1.5f : wd + 1.5f)); } MimTest.Append(yol + "\n"); }
            // araba (1,1 m yarıçap) sokaktan avluya giremez
            foreach (float off in new[] { 0f, -.3f, .3f, -1, 1 }) { var p = F.P(g.gu + off, -3); float px = p.x, pz = p.y; for (int k = 0; k < 400; k++) { px += F.vx * .1f; pz += F.vz * .1f; foreach (var o in x.cols) o.PushOut(ref px, ref pz, 1.1f); if ((px - F.ox) * F.vx + (pz - F.oz) * F.vz > D) { MimErr.Add($"avlu_araba_giriyor {at}"); break; } } }
            if (!Walk(F, g.gu, -2.4f, D + 1.2f)) { string e = ""; foreach (var o in x.cols) if (o.lo <= 0) for (float v = -2.4f; v < D + 1.2f; v += .2f) { bool h = false; foreach (float du in new[] { 0f, -.75f, .75f }) { var p = F.P(g.gu + du, v); if (o.Contains(p.x, p.y, .38f)) { e += $" [du {Fz(du)} v {Fz(v)} {Fz(o.hw)}x{Fz(o.hd)} h{Fz(o.h)}{(o.car ? " araba" : "")}]"; h = true; break; } } if (h) break; } MimErr.Add($"avlu_girilemiyor {at}{e}"); } foreach (var w in c.wings) if (w.gq >= 0 && !Walk(w.f[w.gq].F, w.gu, -1.2f, w.f[w.gq < 2 ? 2 : 0].len + 1.2f)) MimErr.Add($"avlu_ikinci_gecit {at}");
            foreach (var w in c.wings) foreach (var b in L) { if (b.tower) continue; if (Col.ObbHit(Col.OBB(b.cx, b.cz, b.w / 2, b.d / 2, b.a, 1), w.col, -.12f)) MimErr.Add($"avlu_kanat_binada {at}"); }
            foreach (var r in c.free) if (Mathf.Min(r.z - r.x, r.w - r.y) < CMIN - .01f && c.kind != CT_L) MimErr.Add($"avlu_dar {at} {Fz(Mathf.Min(r.z - r.x, r.w - r.y))}");
            if (GateSpring(g) - .25f < 1.95f) MimErr.Add($"avlu_gecit_alcak {at} {Fz(GateSpring(g) - .25f)}");
            // avlu göğe açık: içindeki noktaların üstünde kanattan başka kütle yok
            for (float a = c.x0 + .6f; a < c.x1; a += 1) for (float b = c.z0 + .6f; b < c.z1; b += 1) foreach (var o in x.cols) if (o.h > 5.5f && o.Contains(a, b, -.05f)) { bool wing = false; foreach (var w in c.wings) if (o == w.col || w.col.Contains(o.cx, o.cz, 0)) wing = true; if (!wing) MimErr.Add($"avlu_ustu_kapali {at}"); }
        }
        public static int OrgCount => ORG.Length; public static Vector2 OrgAt(int k) { var P = ORG[k].p; Vector2 s = default; for (int q = 0; q < P.Length; q += 2) s += new Vector2(P[q], P[q + 1]); return s / (P.Length / 2); }
        /// <summary>Organik avlunun içinden sokağa yürünebiliyor mu (oyuncu yarıçapıyla taşma araması); avlunun tamamı erişilebilir mi.</summary>
        public static string OrgWalk(int k)
        {
            var c = OrgAt(k); var P = ORG[k].p; const float S = .35f; const int M = 128; var seen = new bool[2 * M, 2 * M]; var Q = new Queue<(int, int)>(); var cols = new List<Col>(I.NearCols(c.x, c.y)); bool Free(int a, int b) { float x = c.x + a * S, z = c.y + b * S; foreach (var o in cols) if (o.lo <= 0 && !o.step && o.Contains(x, z, .4f)) return false; return true; }
            for (int r = 0; r < 12 && Q.Count == 0; r++) for (int a = -r; a <= r && Q.Count == 0; a++) for (int b = -r; b <= r; b++) if (Free(a, b)) { Q.Enqueue((a, b)); seen[a + M, b + M] = true; break; }
            bool street = false; int inn = 0, all = 0; while (Q.Count > 0) { var (a, b) = Q.Dequeue(); float x = c.x + a * S, z = c.y + b * S; if (OrgD(P, x, z) < 0) inn++; if (StreetZone.Asphalt(x, z) < 0) street = true; foreach (var (u, v) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int e = a + u, f = b + v; if (e <= -M || f <= -M || e >= M || f >= M || seen[e + M, f + M] || !Free(e, f)) continue; seen[e + M, f + M] = true; Q.Enqueue((e, f)); } }
            for (int a = -M; a < M; a++) for (int b = -M; b < M; b++) if (OrgD(P, c.x + a * S, c.y + b * S) < -.45f && Free(a, b)) all++; float yz = inn / Mathf.Max(1f, all); if (!street || yz < .97f) MimErr.Add($"organik_avlu {k} sokağa {street} erişilen {yz:F2}"); return $"organik avlu {k} ({c.x:F0},{c.y:F0}): sokağa çıkış {street}, alan {all * S * S:F0} m², erişilen %{100 * Mathf.Min(1, yz):F0}";
        }
        static void MimCensus(Ctx x, List<Bld> L, int q)
        {
            CourtCensus(x, L); if (x.ct != null && x.ct.kind == CT_ORG) MimTest.Append($"organik,{x.i},{x.j}\n");
            foreach (var b in L)
            {
                if (b.f == null) continue; var F = b.f[b.front]; var m = F.F.P(F.len / 2, 0);
                MimTest.Append($"bina,{x.i},{x.j},{q},{b.st},{b.n},{Fz(b.w)},{Fz(b.d)},{Fz(b.cx)},{Fz(b.cz)},{Fz(b.a)},{Fz(b.Top)},{b.cw},{b.cwt},{Fz(m.x)},{Fz(m.y)},{Fz(-F.F.vx)},{Fz(-F.F.vz)}\n"); if (b.goth > 0) { MimTest.Append($"gotik,{x.i},{x.j},{q},{b.goth},{b.n},{Fz(m.x)},{Fz(m.y)},{Fz(-F.F.vx)},{Fz(-F.F.vz)},{Fz(b.Top)}\n"); if (q != Q_WEST && q != Q_CITY) MimErr.Add($"gotik_semt {Fz(b.cx)},{Fz(b.cz)}"); if ((b.Top - b.yb - 1.2f) / b.n < 2.45f) MimErr.Add($"gotik_alcakkat {Fz(b.cx)},{Fz(b.cz)}"); } if (b.cw == 0) continue;
                if (b.st < CONT || b.plainFront) MimErr.Add($"cam_tarihi {Fz(b.cx)},{Fz(b.cz)} üslup {b.st}");
                foreach (var f in b.f) if (f.kind == 2) for (float u = .3f; u < f.len; u += .7f) { var p = f.F.P(u, -.08f); foreach (var o in L) { if (o == b || o.tower || b.tower) continue; float dx = p.x - o.cx, dz = p.y - o.cz, c = Mathf.Cos(o.a), s = Mathf.Sin(o.a); if (Mathf.Abs(dx * c - dz * s) < o.w / 2 - .1f && Mathf.Abs(dx * s + dz * c) < o.d / 2 - .1f && (o.st != b.st || o.yb < 1)) { MimErr.Add($"cam_komsuda {Fz(b.cx)},{Fz(b.cz)} yüz komşusu {Fz(o.cx)},{Fz(o.cz)}"); goto next; } } }
                next:;
            }
        }
    }
}
