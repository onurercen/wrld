using System.Collections.Generic;
using UnityEngine;

namespace AsfaltSehir
{
    /// <summary>
    /// Unity'ye özel: düz çatılar. JS'de bina kutusunun üst yüzü düz renkti. Şimdi:
    /// parapet (kat silmesi gibi duvar renginde, 60 cm), içinde çakıl katmanı (Geo.GravelQuad → CityGround çakıl deseni) ve ekipman:
    /// merdiven çıkış kulübesi (kapılı), klima/havalandırma üniteleri (fan diskli), havalandırma boruları, alçak binalarda çatı
    /// pencereleri, yüksek binalarda ayaklı su deposu ve anten/çanak. Yerleşim konumdan türeyen hash'le (Geo.TH): blok
    /// rastgelesini (x.R) TÜKETMEZ, yani binaların yerleşimi ve renkleri değişmez. Çarpışma yok (çatılara çıkılmıyor).
    /// </summary>
    public partial class ChunkManager
    {
        static readonly Color cHvac = Ct.Hex(0xa3a8ad), cHvacD = Ct.Hex(0x3a3f44), cDuct = Ct.Hex(0xb9bdc1), cVent = Ct.Hex(0x55595e),
            cSkyGl = Ct.Hex(0x3b4b5a), cSkyFr = Ct.Hex(0xd6d8da), cTank = Ct.Hex(0x80868c), cTankLeg = Ct.Hex(0x4a4e53), cGravel = Ct.Hex(0x8c8984);

        /// <summary>Düz çatı: (cx, cz) merkez, w yerel u boyunca, d yerel v boyunca, a açı (OBox kuralı), y çatı yüksekliği.
        /// parapet: kenarlara alçak duvar (sıra evlerde zaten var); equip: ekipman (üstünde kule olan alt kat halkasında yok);
        /// keepR: merkezde boş bırakılacak yarıçap (anten direği gibi var olan bir şey için).</summary>
        static void FlatRoof(Ctx x, float cx, float cz, float w, float d, float a, float y, Color wall, Color roofC,
            bool parapet = true, bool equip = true, float keepR = 0)
        {
            var g = x.S; float c_ = Mathf.Cos(a), s = Mathf.Sin(a), hw = w / 2, hd = d / 2;
            Vector2 P(float u, float v) => new Vector2(cx + u * c_ + v * s, cz - u * s + v * c_);
            Vector3 P3(float u, float v, float yy) { var p = P(u, v); return new Vector3(p.x, yy, p.y); }
            int seed = 0; float H() => Geo.TH(cx, cz + y, 61 + seed++);
            void Bx(float u, float v, float bw, float bd, float y0, float y1, Color col) { var p = P(u, v); g.OBox(p.x, p.y, bw, bd, a, y0, y1, col); }

            const float T = .3f, PH = .6f;
            bool par = parapet && y > 5 && w > 3 && d > 3;
            float gi = par ? T : .05f, y0 = y + .03f;
            // çakıl: çatı renginin griye çekilmiş hali (desen shader'da)
            var gc = Color.Lerp(roofC, cGravel, .6f); gc.a = 1;
            g.GravelQuad(P3(-hw + gi, hd - gi, y0), P3(hw - gi, hd - gi, y0), P3(hw - gi, -hd + gi, y0), P3(-hw + gi, -hd + gi, y0), gc);
            if (par)
            {
                var pc = Color.Lerp(wall, Color.white, .12f); pc.a = 1;   // denizlik taşı gibi biraz açık
                Bx(0, hd - T / 2, w, T, y, y + PH, pc); Bx(0, -hd + T / 2, w, T, y, y + PH, pc);
                Bx(hw - T / 2, 0, T, d - 2 * T, y, y + PH, pc); Bx(-hw + T / 2, 0, T, d - 2 * T, y, y + PH, pc);
            }
            if (!equip || w < 5 || d < 5) return;

            float iu = hw - gi - .6f, iv = hd - gi - .6f;
            var taken = new List<Vector4>();   // yerel (u, v, yarı genişlik, yarı derinlik)
            if (keepR > 0) taken.Add(new Vector4(0, 0, keepR, keepR));
            bool Place(float bw, float bd, out float u, out float v)
            {
                u = v = 0;
                if (bw / 2 > iu || bd / 2 > iv) return false;
                for (int tr = 0; tr < 8; tr++)
                {
                    u = (H() * 2 - 1) * (iu - bw / 2); v = (H() * 2 - 1) * (iv - bd / 2);
                    bool ok = true;
                    foreach (var q in taken) if (Mathf.Abs(u - q.x) < bw / 2 + q.z + .5f && Mathf.Abs(v - q.y) < bd / 2 + q.w + .5f) { ok = false; break; }
                    if (ok) { taken.Add(new Vector4(u, v, bw / 2, bd / 2)); return true; }
                }
                return false;
            }
            float area = w * d;

            // merdiven çıkış kulübesi: çok katlı binalarda; duvar renginde, koyu çatı, bir yüzünde kapı
            if (y > 9 && Place(2.6f, 3.2f, out float su, out float sv))
            {
                Bx(su, sv, 2.6f, 3.2f, y0, y0 + 2.7f, wall);
                Bx(su, sv, 2.9f, 3.5f, y0 + 2.7f, y0 + 2.9f, Color.Lerp(roofC, cHvacD, .5f));
                Bx(su, sv - 1.6f - .02f, 1f, .06f, y0, y0 + 2.1f, Ct.Hex(0x2e3236));   // kapı
            }
            // klima / havalandırma üniteleri: gövde, üst ızgara, fan diski
            int nh = 1 + Mathf.Min(4, (int)(H() * Mathf.Min(5, area / 120f)));
            for (int k = 0; k < nh; k++)
            {
                bool big = H() < .35f; float bw = big ? 2.6f : 1.6f, bd = big ? 1.6f : 1.1f, bh = big ? 1.4f : 1f;
                if (!Place(bw, bd, out float u, out float v)) continue;
                Bx(u, v, bw, bd, y0, y0 + bh, cHvac);
                Bx(u, v, bw - .1f, bd - .1f, y0 + bh, y0 + bh + .05f, cHvacD);
                int nf = big ? 2 : 1;
                for (int f = 0; f < nf; f++)
                {
                    var p = P(u + (nf == 1 ? 0 : (f - .5f) * bw * .5f), v);
                    g.Cyl(p.x, y0 + bh + .05f, p.y, bd * .3f, .08f, bd * .3f, cHvacD, 10);
                }
                // yatay kanal: ünite yanından çatı kenarına doğru kısa bir kutu
                if (H() < .4f) Bx(u + bw / 2 + .7f, v, 1.4f, .45f, y0 + .15f, y0 + .6f, cDuct);
            }
            // havalandırma boruları: ince, başlıklı
            int nv = 2 + (int)(H() * 3);
            for (int k = 0; k < nv; k++)
            {
                if (!Place(.3f, .3f, out float u, out float v)) continue;
                float ph = .6f + H() * .7f; var p = P(u, v);
                g.Cyl(p.x, y0, p.y, .1f, ph, .1f, cVent, 8);
                g.Cyl(p.x, y0 + ph, p.y, .18f, .1f, .18f, cVent, 8);
            }
            // alçak binalarda çatı pencereleri
            if (y < 24 && area > 90)
            {
                int ns = 1 + (int)(H() * 2);
                for (int k = 0; k < ns; k++)
                {
                    if (!Place(2.2f, 1.6f, out float u, out float v)) continue;
                    Bx(u, v, 2.2f, 1.6f, y0, y0 + .35f, cSkyFr);
                    Bx(u, v, 1.9f, 1.3f, y0 + .35f, y0 + .4f, cSkyGl);
                }
            }
            // yüksek binalarda ayaklı su deposu
            if (y > 28 && H() < .55f && Place(3, 3, out float tu, out float tv))
            {
                foreach (var (du, dv) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }) Bx(tu + du * 1.05f, tv + dv * 1.05f, .15f, .15f, y0, y0 + 1.3f, cTankLeg);
                var p = P(tu, tv);
                g.Cyl(p.x, y0 + 1.3f, p.y, 1.35f, 2.4f, 1.35f, cTank, 14);
                g.Cyl(p.x, y0 + 3.7f, p.y, 1.35f, .5f, 1.35f, cTankLeg, 14, .15f);
            }
            // anten / çanak
            if (y > 20 && H() < .5f && Place(.8f, .8f, out float au, out float av))
            {
                var p = P(au, av); float ah = 3 + H() * 4;
                g.Cyl(p.x, y0, p.y, .06f, ah, .06f, cVent, 6);
                Bx(au, av, 1.4f, .05f, y0 + ah * .7f, y0 + ah * .7f + .05f, cVent);
                if (H() < .6f) g.Cyl(p.x, y0 + 1.2f, p.y, .45f, .12f, .45f, cDuct, 12);
            }
        }
    }
}
