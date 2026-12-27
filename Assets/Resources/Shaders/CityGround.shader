// CityLit + metro merdiven ağızları: zemin ve yol bu dikdörtgenlerde delinir (JS: HOLE uniform'ları, onBeforeCompile).
// _HoleA[k] = (kx, kz, Dx, Dz) şehir koordinatı; _HoleB[k] = (yarı uzunluk, yarı genişlik, kayma). Unity z = -şehir z.
// Unity'ye özel ayrıntı (dünya x/z'de, doku gerektirmez):
//   _Mode 1 (yol): agregalı asfalt (tane kabartması, pürüz farkı, sıyırma açısında gök yansıması), dikdörtgen kazı yamaları ve
//   zift derzleri, çatlaklar, yağ lekeleri, tekerlek izleri, kirli/yapraklı oluk. _Mode 2 (serit): aynı asfalt + aşınmış, çatlamış boya.
//   _Mode 0 (zemin): yukarı bakan alçak yüzeylerde — gri/bej (kaldırım, meydan) → şaşırtmalı 60×90 cm Londra kaldırım taşı
//   (derz, ton farkı, değiştirilmiş/kırık taş, sakız lekesi, kir); uv.y ≥ 3000 granit bordür, ≥ 4000 hissedilir zemin (Geo.KerbQuad);
//   yeşil (çim) → alacalı ton, sarı-yeşil / mavi-yeşil bölgeler, kuru lekeler, yonca kümeleri, ot dokusu,
//   biçme şeritleri (bakış yönüne göre açık/koyu), yakında papatyalar, yatık bakışta ot uçlarının parlaması.
//   Yan yüzler dokunulmaz. Eğimli çatılar (uv.y ≥ 1000, Geo.RoofQuad): kil kiremit / arduvaz deseni;
//   düz çatı çakılı (uv.y ≥ 2000, Geo.GravelQuad): tane, yama, su birikintisi izi.
// _Holes 0: delik yok (simge yapılar); _MaxY: ayrıntının uygulandığı en yüksek zemin (blok 0,4; simge yapılar daha yüksek).
Shader "AsfaltSehir/CityGround"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
        [HDR] _Emission ("Işıma", Color) = (0,0,0,0)
        _Mode ("Tür (0 zemin, 1 yol, 2 işaret)", Float) = 0
        _Detail ("Ayrıntı gücü", Range(0, 1)) = 1
        _Holes ("Merdiven delikleri", Float) = 1
        _MaxY ("Zemin ayrıntısı üst sınırı", Float) = .4
        _Off ("Derinlik itmesi", Float) = 0
        _Lanes ("Izgara yolu şerit izleri", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        Offset [_Off], [_Off]   // simge yapı zemini blok kaldırımıyla aynı düzlemde: arkaya itilir, titreşmez
        CGPROGRAM
        #pragma surface surf City fullforwardshadows addshadow finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "CityLight.cginc"
        #include "CityLawn.cginc"
        #include "CityPbr.cginc"
        #include "CityPlanar.cginc"
        sampler2D _MainTex; static float Pk = 0; static float2 Pdx, Pdy;   // taranmış malzemenin payı ve dünya xz türevleri
        fixed4 _Color;
        fixed4 _Emission;
        float _Mode, _Detail, _Holes, _MaxY, _Lanes;
        float4 _HoleA[12];
        float4 _HoleB[12];
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 worldNormal; };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }

        float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1), f.x), f.y);
        }
        float fbm(float2 p) { return vnoise(p) * .5 + vnoise(p * 2.03 + 17) * .3 + vnoise(p * 4.1 + 31) * .2; }

        // döndürülmemiş dikdörtgene işaretli uzaklık (içeride eksi)
        float boxd(float2 p, float2 b) { float2 q = abs(p) - b; return length(max(q, 0)) + min(max(q.x, q.y), 0); }

        /// Asfalt çarpanı (rgb), kabartma ve parlaklık. px = pikselin dünyadaki boyu (m): her ayrıntı kendi boyuna göre söner.
        float3 Asphalt(float2 w, float px, float near, float4 dt, float4 dn, out float2 bump, out float gloss)
        {
            float big = fbm(w * .045), mid = vnoise(w * .55 + 3);
            float3 m = (.9 + .16 * big) * (.95 + .1 * mid);
            m *= lerp(float3(1.03, 1, .96), float3(.97, 1, 1.03), vnoise(w * .02 + 60));      // döküm döküm sıcak/soğuk ton
            // agrega: ~2 cm taneler, açık renkli taşlar; kabartma komşu örnek farkından
            float fa = saturate(1.6 - px * 60) * near * (1 - Pk);
            bump = 0;
            float rough = .5;
            UNITY_BRANCH if (fa > .01)
            {
                // agrega taşları: dokudan (Surface.cs) → yakında yuvarlak taş, uzakta süzülmüş ortalama
                bump = (dn.rg * 2 - 1) * .42 * fa + (dn.ba * 2 - 1) * .12 * fa;
                m *= lerp(1, (.72 + .42 * dt.r) * (.86 + .28 * dt.b), fa); m += smoothstep(.93, .97, dt.b) * dt.r * .22 * fa;
                rough = lerp(.5, dt.r, fa);
            }
            UNITY_BRANCH if (Pk > .003)
            {   // taranmış asfalt: temiz; yorgun bölgelerde (aşağıdaki çatlaklarla aynı gürültü) çatlaklı ve aşınmış
                float v = vnoise(w * .31 + 23), ty = smoothstep(.5, .72, vnoise(w * .09 + 77)); Pbr s = PbrFree(P_ASPH, w, Pdx, Pdy, v);
                UNITY_BRANCH if (ty > .01) s = PbrLerp(s, PbrFree(P_ASPHW, w, Pdx, Pdy, v), ty);
                m *= lerp(1, s.k, Pk); bump += s.n * Pk; PbrR = s.r * Pk; MatAO = lerp(1, s.ao, Pk);
            }
            gloss = .28 + .3 * (1 - big) + .15 * (rough - .5);
            // kazı yamaları: 13 m hücrede en çok bir dikdörtgen (kısa yama ya da uzun boru hendeği); çevresi ziftle kapatılmış
            float2 pc = floor(w / 13), pf = (frac(w / 13) - .5) * 13;
            float ph = hash12(pc + 5.3);
            float2 hs = ph < .16 ? float2(.35, 3.6) : ph < .28 ? float2(3.6, .35) : float2(.7 + 1.1 * hash12(pc + 9), .6 + 1.3 * hash12(pc + 11));
            float2 off = (float2(hash12(pc + 2), hash12(pc + 4)) - .5) * 5;
            float pd = boxd(pf - off, hs) + (vnoise(w * 5) - .5) * .03;
            float pin = step(ph, .46) * (1 - smoothstep(-px, px, pd));
            float tone = hash12(pc + 21);
            m *= lerp(1, tone < .6 ? .66 : 1.2, pin);
            // yeniden serilmiş boylar: 23-31 m'lik parçalar arasında keskin ton sınırı ve zift dikişi
            float2 rs = w / float2(31, 23) + .37, rf = abs(frac(rs) - .5); m *= .9 + .2 * hash12(floor(rs) + 41); float js = (.5 - max(rf.x, rf.y)) * 25; m *= 1 - .3 * (1 - smoothstep(.02, .05 + px, js + (vnoise(w * 3) - .5) * .03)) * saturate(1.3 - px * 8);                                         // yeni (koyu) / eski (açık) dolgu
            float seam = step(ph, .46) * (1 - smoothstep(.02 + px * .5, .045 + px, abs(pd))) * saturate(1.3 - px * 12);
            m *= 1 - .42 * seam; gloss += .25 * seam;
            // çatlaklar: bükülmüş gürültünün eş yükselti çizgisi, yalnız yorgun bölgelerde
            float tired = smoothstep(.62, .8, vnoise(w * .09 + 77));
            float cf = saturate(1.4 - px * 30) * tired * (1 - pin) * (1 - Pk);   // taranmış asfaltın kendi çatlağı var
            UNITY_BRANCH if (cf > .01)
            {
                // Voronoi hücre sınırı (timsah sırtı), kenarları titretilmiş: köşeli ve ince
                float2 cw = w * 1.15 + (float2(vnoise(w * 5), vnoise(w * 5 + 9)) - .5) * .3, ci = floor(cw), cq = cw - ci; float d1 = 9, d2 = 9;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                {
                    float2 g = float2(a, b), o = float2(hash12(ci + g + 3), hash12(ci + g + 8)); float d = length(g + o - cq);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                m *= 1 - .34 * cf * (1 - smoothstep(.006, .022 + px * .8, d2 - d1)) * smoothstep(.3, .6, vnoise(w * .8 + 4));
            }
            // yağ/sıvı lekeleri
            float2 oc = floor(w / 2.7), of = frac(w / 2.7) - .5;
            float oh = hash12(oc + 31);
            float od = length((of - (float2(hash12(oc + 6), hash12(oc + 8)) - .5) * .5) * float2(1, 1.25)) + (vnoise(w * 7) - .5) * .06;
            float oil = step(oh, .11) * (1 - smoothstep(.01 + .04 * hash12(oc + 3), .04 + .09 * hash12(oc + 3), od));
            m *= 1 - .4 * oil; gloss += .3 * oil;
            return m;
        }

        void surf (Input IN, inout CityOut o)
        {
            if (_Holes > .5 && IN.worldPos.y < .33)
            {
                float2 p = float2(IN.worldPos.x, -IN.worldPos.z);
                for (int k = 0; k < 12; k++)
                {
                    float4 a = _HoleA[k]; float4 b = _HoleB[k];
                    float2 d = p - a.xy;
                    float u = dot(d, a.zw) - b.z, v = dot(d, float2(-a.w, a.z));
                    if (abs(u) < b.x && abs(v) < b.y) discard;
                }
            }
            fixed4 tx = tex2D(_MainTex, IN.uv_MainTex);
            fixed3 c = tx.rgb * _Color.rgb * IN.color.rgb;
            float2 w = IN.worldPos.xz;
            float dist = distance(_WorldSpaceCameraPos, IN.worldPos);
            float near = saturate(1 - dist / 160) * _Detail;   // ince ayrıntı uzakta söner (titreşim olmasın)
            float gloss = 0;
            float2 fwUV = fwidth(IN.uv_MainTex);   // türev dal dışında (çatı deseni kullanır)
            float fwW = length(fwidth(w));          // dünya xz'nin piksel başı değişimi (çakıl)
            float4 dtA = DET(w * 1.9), dnA = DETN(w * 1.9), dtF = DET(w * 1.55), dnF = DETN(w * 1.55); float vOff = 0;
            float2 kuv = IN.worldNormal.y > .5 ? w : float2(IN.uv_MainTex.x, IN.worldPos.y); float4 dtK = DET(kuv * 1.9);
            Pk = _Mode > .5 || IN.worldPos.y < 40 ? PbrAmt(IN.worldPos, dist) * _Detail : 0; Pdx = ddx(w); Pdy = ddy(w); float2 kdx = ddx(kuv), kdy = ddy(kuv);
            float2 bump = 0; float sky = 0;         // sky: sıyırma açısında gök/sis yansıması gücü

            if (_Mode < .5 && IN.uv_MainTex.y > 2999)
            {
                float along = IN.uv_MainTex.x, px = fwUV.x;
                if (IN.uv_MainTex.y > 3999)
                {
                    // ---- hissedilir zemin: 40 cm karolar, 6,7 cm aralıklı kabarcıklar ----
                    float2 tq = w / .4, tf = abs(frac(tq) - .5);
                    float2 bq = frac(w / .0667) - .5; float bl = length(bq);
                    float fb = saturate(1.5 - fwW * 25);
                    c *= (.9 + .12 * hash12(floor(tq))) * (.85 + .2 * fbm(w * 1.3));
                    c *= 1 - .3 * step(.485 - fwW, max(tf.x, tf.y)) * saturate(1.2 - fwW * 12);
                    c *= lerp(1, 1.06 - .3 * smoothstep(.24, .38, bl) * (1 - smoothstep(.38, .5, bl)), fb);
                    bump = bq * smoothstep(.12, .3, bl) * (1 - smoothstep(.3, .42, bl)) * 1.6 * fb;
                }
                else
                {
                    // ---- granit bordür: 91 cm taşlar, benekli, derzli, tekerlek sürtmesi ve kir ----
                    float id = floor(along / .915), f = frac(along / .915);
                    float spk = dtK.b * .65 + dtK.g * .35;   // granit: dokudan, süzülmüş benek
                    c *= .8 + .2 * hash12(float2(id, 3.7));
                    c *= lerp(float3(1.02, 1, .97), float3(.96, .99, 1.03), hash12(float2(id, 9.1)));
                    float3 gk = .74 + .5 * spk; if (IN.worldNormal.y > .5) bump = (dnF.ba * 2 - 1) * .22 * near * (1 - Pk);
                    UNITY_BRANCH if (Pk > .003) { Pbr s = PbrTap(P_GRAN, kuv + float2(hash12(float2(id, 5.5)), hash12(float2(id, 8.8))), kdx, kdy); gk = lerp(gk, s.k, Pk); if (IN.worldNormal.y > .5) bump += s.n * Pk; PbrR = s.r * Pk; }
                    c *= gk;
                    float dirt = fbm(float2(along * .8, IN.worldPos.y * 6) + 5);
                    c *= .78 + .3 * dirt;
                    float jw = min(f, 1 - f) * .915;
                    c *= 1 - .55 * (1 - smoothstep(.004, .012 + px, jw)) * saturate(1.3 - px * 14);
                    if (IN.worldNormal.y < .5) c *= lerp(.58, .95, saturate(IN.worldPos.y * 4.5));     // ön yüz: olukta kir
                    gloss = .12;
                }
            }
            else if (_Mode < .5 && IN.uv_MainTex.y > 1999)
            {
                // ---- düz çatı çakılı (Geo.GravelQuad, ChunkManager.Roof.cs): ~11 cm ve ~5 cm iki tane katmanı, geniş ölçekli
                // yamalar (yeni serilmiş / eski), su birikintisi izleri (koyu, hafif parlak). Tane, piksel ondan küçülünce söner.
                float2 gq = w * 9;
                float peb = hash12(floor(gq)), peb2 = hash12(floor(gq * 2.3 + 5.7));
                float2 fp = frac(gq) - .5;
                float round_ = 1 - smoothstep(.2, .5, length(fp));            // tanenin ortası açık, araları gölgeli
                float fadeG = saturate(1.6 - fwW * 9);
                float grain = lerp(.55, peb * .45 + peb2 * .25 + round_ * .3, fadeG);
                float patch = fbm(w * .22 + 7);
                float pond = smoothstep(.62, .78, fbm(w * .09 + 21));
                c *= (.78 + .42 * grain) * (.86 + .24 * patch);
                c = lerp(c, c * fixed3(.72, .74, .78), pond * .6);
                gloss = .05 + pond * .35;
            }
            else if (_Mode < .5 && IN.uv_MainTex.y > 999)
            {
                // ---- eğimli çatı (Geo.RoofQuad/RoofTri: uv = saçak boyunca m, 1000 + saçaktan yukarı m) ----
                // sıcak renk (kırmızı/kahve) → kil kiremit: 28 cm × 32 cm sıra, yuvarlak profil; gri → arduvaz: 32 × 23 cm, düz levha.
                // Her sıranın üst kısmı bir üst sıranın alt kenarının gölgesinde, alt kenar ışık alır; tane başına ton farkı,
                // geniş ölçekli yosun/kir. Çok açık (beyaz) çatılar düz kalır. Uzakta desen ortalama tona döner (karıncalanmasın).
                float mx = max(c.r, max(c.g, c.b));
                if (mx < .85)
                {
                    float2 rq = float2(IN.uv_MainTex.x, IN.uv_MainTex.y - 1000);
                    bool clay = c.r - c.b > .1;
                    float2 sz = clay ? float2(.28, .32) : float2(.32, .23);
                    float2 g = rq / sz, fw = fwUV / sz;
                    float row = floor(g.y);
                    g.x += frac(row * .5);                                      // sıralar yarım tane kayık
                    float2 id = float2(floor(g.x), row), f = frac(g);
                    float v1 = hash12(id + 7.3), v2 = hash12(id + 3.1);
                    float shadow = smoothstep(.7, 1, f.y);                      // üst sıranın gölgesi
                    float edge = 1 - smoothstep(0, .07 + fw.y, f.y);            // alt kenar ışığı
                    float joint = 1 - smoothstep(0, .045 + fw.x, min(f.x, 1 - f.x));
                    fixed3 t;
                    if (clay)
                    {
                        float prof = sin(f.x * 3.14159);
                        t = c * (.8 + .28 * v1) * (.84 + .22 * prof);
                        t *= lerp(1, fixed3(1.08, .96, .86), step(.86, v2));      // ara ara daha açık/turuncu kiremit
                        t *= 1 - .38 * shadow;
                        t = lerp(t, t * 1.14, edge * .6);
                        t *= 1 - .3 * joint;
                    }
                    else
                    {
                        t = c * (.85 + .22 * v1) * lerp(1, fixed3(.95, .98, 1.06), step(.7, v2));
                        t *= 1 - .3 * shadow;
                        t = lerp(t, t * 1.1, edge * .5);
                        t *= 1 - .5 * joint;
                        gloss = .3;
                    }
                    float moss = smoothstep(.58, .8, fbm(IN.worldPos.xz * .35 + rq * .15));
                    t = lerp(t, t * fixed3(.84, .95, .72), moss * (clay ? .35 : .2));
                    float soot = fbm(float2(rq.x * .6, rq.y * .08) + 11);       // yağmur izi: eğim boyunca uzamış
                    t *= .92 + .1 * soot;
                    float far_ = saturate(max(fw.x, fw.y) * 1.6 - .5);
                    c = lerp(t, c * (clay ? .8 : .83) * (.92 + .1 * soot), far_);
                }
            }
            else if (_Mode > .5)
            {
                // ---- asfalt ----
                float ag; float3 am = Asphalt(w, fwW, near, dtA, dnA, bump, ag);
                // tekerlek izleri: yol ekseni ızgara çizgisinde (doku 64 m = B, yarı genişlik RW = 7, şerit 3,5 m);
                // şerit ortasının ±0,8 m'sinde cilalanmış koyu bantlar, ortada yağ damlama şeridi, kenarda kirli oluk
                float2 q = frac(w / 64) * 64;
                float2 dc = min(q, 64 - q);                               // iki yöndeki yol eksenine uzaklık
                float inV = step(dc.x, 7) * step(7, dc.y), inH = step(dc.y, 7) * step(7, dc.x);
                float lat = inV > .5 ? dc.x : dc.y, onSt = (inV + inH) * _Lanes;
                float fadeL = saturate(1 - dist / 220) * onSt;
                float rut = smoothstep(.5, .08, abs(abs(lat - 3.5) - .8)) * fadeL * (.5 + .5 * fbm(w * .35));
                am *= 1 - rut * .2; ag += rut * .22; bump *= 1 - rut * .55;
                am *= 1 - smoothstep(.45, .05, abs(lat - 3.5)) * .2 * fadeL * vnoise(w * .8 + 50);
                // oluk kiri yalnız bordür dibindeki şeritte (Geo.GUTV; ChunkManager.KerbPiece çizer) → çapraz caddenin ortasından geçmez
                float gv = IN.uv_MainTex.y - 5000;
                float gut = gv < -1 ? 0 : smoothstep(.08, .95, gv + (vnoise(w * 1.1) - .5) * .5 * saturate(gv * 4));
                am *= lerp(1, float3(.74, .7, .63), gut * .75);
                if (_Mode < 1.5 || gv > -1)
                {
                    c *= am;
                    // oluktaki yaprak/çöp kırıntıları
                    float2 lc = floor(w * 7), lf = frac(w * 7) - .5; float lh = hash12(lc + 19);
                    float leaf = step(lh, .1 * gut) * (1 - smoothstep(.14, .3, length(lf * float2(1, 1.7)))) * saturate(1.3 - fwW * 14);
                    c = lerp(c, hash12(lc + 2) < .75 ? fixed3(.34, .24, .12) : fixed3(.5, .48, .43), leaf * .85);
                    gloss = ag;
                }
                else
                {
                    // boya: üstü kirlenmiş; agrega taneleri ve çatlaklar boyunca dökülmüş, altından asfalt görünür
                    float paint = step(.4, c.g);               // kırmızı otobüs şeridi boya değil, renkli asfalt
                    float wear = smoothstep(.48, .74, fbm(w * 1.3 + 3)), fch = saturate((1 - dtA.r) * .7 + dtF.a * .55 - .12), fa = saturate(1.5 - fwW * 22);
                    float thr = .93 - wear * .52, gone = lerp(wear * .4, smoothstep(thr - .07, thr + .07, fch), fa) * paint;
                    float3 asp = fixed3(.231, .243, .267) * am;
                    float3 pt = c * lerp(1, am, .55) * (.86 + .14 * vnoise(w * .7 + 8));
                    c = paint > .5 ? lerp(pt, asp, saturate(gone + rut * .3)) : lerp(c * am * .8, float3(.27, .265, .27) * am, smoothstep(.42, .72, rut * .28 + fbm(w * .55 + 13) * .55 + (dtF.a - .5) * .7 + (.5 - dtA.r) * .3 * fa) * .62);   // kırmızı şerit: tekerlek izinde ve yamalarda asfalta aşınmış
                    gloss = lerp(ag, .3, paint * (1 - gone)); bump *= lerp(1, .5, paint);
                }
                sky = .16;
            }
            else if (IN.worldNormal.y > .9 && IN.worldPos.y < _MaxY)
            {
                float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
                float sat = (mx - mn) / max(mx, .001);
                float green = step(c.r, c.g) * step(.18, sat);
                if (green > .5)
                {
                    // ---- çim ----
                    float pitch = step(c.r * 2.1, c.g); fixed3 c0 = c;   // futbol sahası (doygun yeşil): kuru leke, çiçek ve park şeridi yok
                    float dry; c = LawnTone(c, w, dry); c = lerp(c, c0, pitch); dry *= 1 - pitch;   // geniş ton: CityLawn.cginc (dikili öbeklerle ortak)
                    // biçme şeritleri: 4 m genişlik, ot yatışı şerit başına ters → bakış yönüne göre açık/koyu
                    float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                    float stripe = (step(.5, frac(w.x / 8)) * 2 - 1) * (1 - pitch);
                    float far = saturate(dist / 200);
                    c *= 1 + stripe * V.x * .09 * (1 - far) * (1 - dry);
                    // ot dokusu: çok ince taneli, mesafeyle sönen (fwidth ile titreşimsiz)
                    float2 gq = w * 14;
                    float fwq = saturate(1 - length(fwidth(gq)) * .5);
                    float blade = vnoise(float2(w.x * 26, w.y * 7)) * .5 + vnoise(float2(w.x * 8, w.y * 31) + 7) * .5;   // iki yöne uzamış yumuşak lifler
                    c *= lerp(1, .82 + .34 * blade, fwq * near);
                    c *= lerp(1, .93 + .14 * vnoise(w * 3.1), near);
                    // papatyalar ve sarı düğün çiçekleri: 25 cm hücrede seyrek nokta, yalnız yakında
                    float2 fc = floor(w * 4), ff = frac(w * 4) - .5;
                    float fh = hash12(fc + 91);
                    float fl = step(fh, .012 * (1 - dry)) * (1 - pitch) * smoothstep(.16, .08, length(ff - (float2(hash12(fc + 3), hash12(fc + 5)) - .5) * .6));
                    fixed3 flc = hash12(fc + 17) < .7 ? fixed3(.95, .95, .9) : fixed3(.95, .82, .2);
                    c = lerp(c, flc, fl * saturate(1 - dist / 30) * fwq);
                    // yatık bakışta ot uçları açık ve soluk görünür
                    float fres = pow(1 - saturate(V.y), 4);
                    c = lerp(c, dot(c, float3(.3, .59, .11)) * fixed3(1, 1.08, .88), fres * .3);
                }
                else if (sat < .2 && mx > .45)
                {
                    // ---- Londra kaldırım taşı: 90×60 cm, sıralar şaşırtmalı ----
                    float2 g = w / float2(.9, .6);
                    float row = floor(g.y); g.x += .5 * frac(row * .5) * 2;
                    float2 id = float2(floor(g.x), row), f = (abs(frac(g) - .5)) * float2(.9, .6);
                    float jd = min(.45 - f.x, .3 - f.y);                         // en yakın derze uzaklık (m)
                    float s1 = hash12(id), s2 = hash12(id + 7.7);
                    float fj = saturate(1.4 - fwW * 9);
                    float stain = fbm(w * .3), st2 = fbm(w * 1.4 + 12);
                    c *= .76;                                                    // öğle ışığında beyaza patlamasın
                    c *= lerp(1, .93 + .11 * s1, saturate(1.6 - fwW * 2));
                    c *= lerp(float3(1.02, 1, .97), float3(.97, 1, 1.02), s2);
                    c *= s2 > .965 ? 1.13 : s2 < .03 ? .83 : 1;                  // sonradan değiştirilmiş taş
                    c *= (.84 + .22 * stain) * (.92 + .13 * st2);
                    float joint = 1 - smoothstep(.003, .009 + fwW, jd);
                    c *= 1 - .42 * joint * fj;
                    c *= 1 - .1 * (1 - smoothstep(0, .07, jd)) * fj * st2 * 2;    // derz çevresinde birikmiş kir
                    c = lerp(c, c * fixed3(.72, .82, .56), joint * fj * smoothstep(.55, .75, vnoise(w * .4 + 90)));   // yosunlu derz
                    float ff = saturate(1.5 - fwW * 26) * near; float2 sb = 0;
                    UNITY_BRANCH if (Pk > .003) { Pbr s = PbrTap(P_SLAB, w + float2(hash12(id + 41), hash12(id + 53)) * 9, Pdx, Pdy); c *= lerp(1, s.k, Pk); sb = s.n * Pk; PbrR = s.r * Pk; MatAO = lerp(1, s.ao, Pk); }   // her plaka taramanın başka yerinden
                    UNITY_BRANCH if (ff > .01)
                    {
                        float2 ed = smoothstep(float2(.41, .26), float2(.448, .298), f) * sign(frac(g) - .5);          // pahlı kenar ışık yakalar
                        bump = (dnF.ba * 2 - 1) * .3 * ff * (1 - Pk) + ed * .3 * ff * fj + (float2(hash12(id + 1), hash12(id + 2)) - .5) * .045;   // taş taş hafif eğim
                        c *= lerp(1, (.86 + .28 * dtF.g) * (.93 + .14 * dtF.a), ff * (1 - Pk));
                        // çatlak taş: köşeden köşeye kırık
                        float2 lp = (frac(g) - .5) * float2(.9, .6);
                        float ck = abs(dot(lp, normalize(float2(.6, s1 - .5))) + (vnoise(w * 6) - .5) * .12);
                        c *= 1 - .45 * step(.93, hash12(id + 15)) * (1 - smoothstep(.002, .006 + fwW, ck)) * ff;
                        // sakız lekeleri
                        float2 gc = floor(w * 2.6), gf = frac(w * 2.6) - .5; float gh = hash12(gc + 33);
                        float gum = step(gh, .3) * (1 - smoothstep(.03, .055, length(gf - (float2(hash12(gc + 1), hash12(gc + 2)) - .5) * .7) + (vnoise(w * 40) - .5) * .02));
                        c = lerp(c, c * (gh < .2 ? .62 : 1.18), gum * ff * .8);
                    }
                    bump += sb;
                    // bordür dibi ve bina dibi (blok kenarından 0–3 m) daha kirli
                    float2 bq2 = frac(w / 64) * 64; bq2 = min(bq2, 64 - bq2);
                    float ed = min(max(bq2.x, 0), max(bq2.y, 0)) - 7;
                    c *= 1 - .13 * (smoothstep(2.3, 3, ed) * (1 - smoothstep(3, 3.4, ed)) + (1 - smoothstep(.2, .7, ed)) * step(0, ed)) * (.5 + st2);
                    gloss = .1 + .12 * stain; sky = .05;
                }
                else if (sat < .2 && mx < .32)
                {
                    // ---- koyu gri: göbekler ve simge yapıların asfaltı ----
                    float ag; c *= Asphalt(w, fwW, near, dtA, dnA, bump, ag); gloss = ag; sky = .16;
                }
            }
            float3 gn = normalize(IN.worldNormal), wallN = 0; float lmRough = -1; bool lmTrace = false;
            bool lm = _Holes < .5; if (!lm && _Mode < .5 && abs(gn.y) < .5 && IN.worldPos.y < .02 && min(tx.r * IN.color.r, IN.color.b) > .93) { lm = true; c = float3(.63, .57, .47); }   // köprü ve rıhtımın suya inen beyaz yan yüzü (ChunkManager yol levhası)
            if (lm && IN.worldPos.y < -.6)
            {   // nehir kıyısı: gelgitin yıkadığı taş; su çizgisine doğru yosunlu, ıslak, koyu
                float hy = IN.worldPos.y + (dtA.a - .5) * .7 + (vnoise(w * .5) - .5) * .5, wet = smoothstep(-1.3, -2.3, hy); float3 mud = lerp(float3(.40, .37, .31), float3(.17, .19, .12), smoothstep(-1.5, -2.2, hy)); c = lerp(c * float3(.72, .69, .62), mud, smoothstep(-.8, -1.6, hy)) * (.72 + .5 * dtA.r) * (.8 + .35 * dtF.g);
                wallN = float3(dnA.r * 2 - 1, 0, dnA.g * 2 - 1) * .35 * near; lmRough = lerp(.9, .35, wet);
            }
            else if (lm && abs(gn.y) < .5)
            {
                // ---- simge yapıların duvarı: açık/ılık renk kesme taş, kırmızı-kahve tuğla, mavi-gri camlı cephe, kalanı boyalı metal/beton ----
                float3 T = normalize(float3(-gn.z, 1e-4, gn.x)); float2 u = float2(dot(IN.worldPos, float3(T.x, 0, T.z)), IN.worldPos.y), fu = max(fwidth(u), 1e-5); float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b)), sat = (mx - mn) / max(mx, .001);
                float4 dt = DET(u * .9), dn = DETN(u * .9); float blot = fbm(u * .21 + 3), streak = vnoise(float2(u.x * 1.9, u.y * .13)); float3 b0 = c; float2 udx = ddx(u), udy = ddy(u);
                if (c.b > c.r * 1.06 && c.b >= c.g * .97 && sat < .62 && u.y > 2)
                {   // giydirme cam: 1,5 × 3,6 m gözler, alüminyum kayıtlar, kat bandı; gökyüzünü ve karşı binaları yansıtır
                    float2 g = u / float2(1.5, 3.6), fg = fu / float2(1.5, 3.6), id = floor(g), f = abs(frac(g) - .5); float fr = max(smoothstep(.5 - .035 - fg.x, .5 - .035 + fg.x, f.x), smoothstep(.5 - .02 - fg.y, .5 - .02 + fg.y, f.y)) * saturate(1.5 - max(fg.x, fg.y) * 1.6); float band = smoothstep(.2, .16, frac(g.y)); float r = hash12(id);
                    c = lerp(ToLin(b0) * .1 * (.6 + .8 * r), b0 * .32, band); c = lerp(c, float3(.52, .55, .58), fr); lmRough = lerp(.05, .45, fr); lmTrace = true; wallN = (T * (r - .5) + float3(0, hash12(id + 9) - .5, 0)) * .03 * (1 - fr); sky = 1;
                }
                else if (c.r - c.b > .22 && c.r > c.g * 1.35 && mx < .8)
                {   // tuğla: 22,5 × 7,5 cm şaşırtmalı
                    float2 g = u / float2(.225, .075), fg = fu / float2(.225, .075); float row = floor(g.y); g.x += frac(row * .5); float2 id = float2(floor(g.x), row), f = abs(frac(g) - .5); float far = saturate(max(fg.x * 2.2, fg.y) * 1.5 - .45);
                    float mo = max(smoothstep(.435 - fg.y, .435 + fg.y, f.y), smoothstep(.475 - fg.x, .475 + fg.x, f.x)); float3 br = c * (.8 + .36 * hash12(id)) * (.85 + .3 * dt.g); c = lerp(lerp(br, lerp(c, float3(.6, .57, .52), .65), mo), lerp(c, float3(.6, .57, .52), .1), far);
                    wallN = (T * (dn.b * 2 - 1) + float3(0, dn.a * 2 - 1, 0)) * .25 * (1 - far) * near; lmRough = .9;
                    UNITY_BRANCH if (Pk > .003) { Pbr s = PbrBrick(P_OLD, u, udx, udy, .37); c = lerp(c, lerp(b0, float3(.6, .57, .52), .1) * s.k, Pk); wallN = lerp(wallN, T * s.n.x + float3(0, s.n.y, 0), Pk); PbrR = s.r * Pk; MatAO = lerp(1, s.ao, Pk); }
                }
                else if (mx > .42 && sat < .5)
                {   // kesme taş: 1,2 × 0,5 m blok, ince derz, blok blok ton
                    float2 g = u / float2(1.2, .5), fg = fu / float2(1.2, .5); float row = floor(g.y); g.x += frac(row * .5); float2 id = float2(floor(g.x), row), f = abs(frac(g) - .5); float fade = saturate(1.4 - max(fg.x, fg.y) * 1.8);
                    float jt = max(smoothstep(.5 - .012 - fg.y, .5 - .012 + fg.y, f.y), smoothstep(.5 - .006 - fg.x, .5 - .006 + fg.x, f.x)) * fade; c *= lerp(1, .88 + .2 * hash12(id), fade); c *= (.9 + .2 * dt.g) * (.94 + .12 * dt.a); c *= 1 - .5 * jt;
                    float2 e = smoothstep(float2(.48, .455), .5, f) * sign(frac(g) - .5); wallN = ((T * (dn.b * 2 - 1) + float3(0, dn.a * 2 - 1, 0)) * .22 + (T * e.x + float3(0, e.y, 0)) * .5 * fade) * near; lmRough = .88;
                    UNITY_BRANCH if (Pk > .003) { Pbr s = PbrTap(P_STONE, u + float2(hash12(id + 5), hash12(id + 19)) * 9, udx, udy); c *= lerp(1, s.k, Pk); wallN += (T * s.n.x + float3(0, s.n.y, 0)) * Pk; PbrR = s.r * Pk; MatAO = lerp(1, s.ao, Pk); }
                }
                else { c *= .9 + .2 * dt.a; lmRough = .6; wallN = (T * (dn.b * 2 - 1) + float3(0, dn.a * 2 - 1, 0)) * .06 * near;
                    UNITY_BRANCH if (Pk > .003 && sat < .16 && mx > .2) { Pbr s = PbrFree(P_CONC, u, udx, udy, vnoise(u * .35 + 5)); c *= lerp(1, s.k, Pk); wallN += (T * s.n.x + float3(0, s.n.y, 0)) * Pk; PbrR = s.r * Pk; MatAO = lerp(1, s.ao, Pk); } }   // beton
                if (!lmTrace) { c *= (.84 + .26 * blot) * (.9 + .16 * streak); c *= lerp(float3(.7, .67, .62), 1, saturate(u.y / (1.2 + 1.4 * blot))); }
            }
            // pürüz: gloss (cilalı tekerlek izi, yağ, taş) düştükçe mat; sıyırma açısında gök yansıması ışık modelinden kendiliğinden gelir
            o.Bump = bump * saturate(IN.worldNormal.y > .5 ? 1 : 0); if (lmRough > 0) { gn = normalize(gn + wallN); o.N2 = gn; } else o.N2 = normalize(normalize(IN.worldNormal) + float3(o.Bump.x, 0, o.Bump.y));
            o.Emission = ToLin(_Emission.rgb) * _CityUnl;
            float3 sn = lmRough > 0 ? gn : normalize(normalize(IN.worldNormal) + float3(o.Bump.x, 0, o.Bump.y) * .5);
            float fr = clamp((lmRough > 0 ? lmRough : lerp(.94, .5, saturate(gloss))) + PbrR, .04, 1), ff0 = lmTrace ? .06 : sky > 0 ? .04 : .03;
            // ---- su: göletler ve ıslak zemin (CityPlanar.cginc). Kuru havada ve gölet dışında hiçbir şey değişmez ----
            float3 vc = IN.color.rgb; float2 wp2 = w;
            UNITY_BRANCH if (IN.worldNormal.y > .8 && _CityOut > .5)
            {
                UNITY_BRANCH if (_Mode < .5 && IN.worldPos.y < .95 && vc.b > vc.g * 1.08 && vc.b > vc.r * 1.3 && vc.g > vc.r * 1.1 && vc.b > .35)
                {   // gölet: durgun, hafif kırışık; yansıma açıkken boya mavisi yerine koyu su
                    float k = _PlanarPG.x * step(abs(IN.worldPos.y - _PlanarPG.y), .6); float2 e = float2(.05, 0), p1 = w * 1.7 + _Time.y * .35, p2 = w * 4.3 - _Time.y * .5;
                    float2 g = float2(vnoise(p1 + e) - vnoise(p1 - e), vnoise(p1 + e.yx) - vnoise(p1 - e.yx)) * .16 + float2(vnoise(p2 + e) - vnoise(p2 - e), vnoise(p2 + e.yx) - vnoise(p2 - e.yx)) * .07;
                    float4 S = _PlanarS[PS_POND]; sn = normalize(float3(g.x, 1, g.y)); o.N2 = lerp(o.N2, sn, k); c = lerp(c, c * float3(.5, .5, .36), k); fr = lerp(fr, S.y, k); ff0 = lerp(ff0, .02, k); PlanarGround(IN.worldPos, sn, S.y, S);
                }
                else UNITY_BRANCH if (_CityWet > 0 && (_Mode > .5 || IN.worldPos.y < _MaxY + .05 || IN.uv_MainTex.y > 1999))
                {
                    float mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b)), grass = step(c.r, c.g) * step(.18, (mx - mn) / max(mx, .001)) * step(_Mode, .5); bool road = _Mode > .5 || mx < .3;
                    float damp = saturate(_CityWet * 1.5) * (1 - grass); c *= lerp(1, road ? .6 : .7, damp) * (1 - .15 * grass * _CityWet);   // gözenekli yüzey ıslanınca koyulaşır
                    // birikinti: çukurlar geniş gürültü, kenarı ince gürültüyle girintili; ne kadar ıslaksa o kadar geniş
                    float hgt = fbm(w * .23 + 40) * .8 + vnoise(w * 1.9) * .2, lim = lerp(.18, road ? .43 : .36, _CityWet), pud = smoothstep(lim + .035, lim - .01, hgt) * damp * step(IN.worldPos.y, .45);
                    float4 Sf = road ? _PlanarS[PS_ROAD] : _PlanarS[PS_PAVE], S = lerp(Sf, _PlanarS[PS_PUDDLE], pud);
                    S.y += (dtA.r - .5) * .16 * near * (1 - pud); if (_PlanarPG.x <= 0) S.y = max(S.y, .54 * (1 - pud));   // film: agrega taneleri; yansıma çizilmiyorsa daha mat
                    fr = lerp(fr, min(fr, S.y), damp); ff0 = lerp(ff0, lerp(.028, .02, pud), damp); c *= 1 - .25 * pud;
                    sn = normalize(lerp(sn, float3(0, 1, 0), max(damp * .55, pud))); o.N2 = normalize(lerp(o.N2, float3(0, 1, 0), max(damp * .55, pud))); MatAO = lerp(MatAO, 1, pud);
                    UNITY_BRANCH if (damp > .01) PlanarGround(IN.worldPos, sn, fr, S); lmTrace = fr < .2 && _PlanarPG.x > 0;
                }
            }
            else UNITY_BRANCH if (_PlanarPG.x > 0 && _Mode < .5 && IN.worldPos.y < .95 && vc.b > vc.g * 1.08 && vc.b > vc.r * 1.3 && vc.g > vc.r * 1.1 && vc.b > .35) c = lerp(c, c * float3(.34, .32, .2), _PlanarPG.x);   // göletin ince yan yüzü
            CityShade(o, IN.worldPos, sn, c, fr, ff0, 0, lmTrace);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
