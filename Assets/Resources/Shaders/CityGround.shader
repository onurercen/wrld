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
        _Lanes ("Izgara yolu şerit izleri", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Ground fullforwardshadows addshadow
        #pragma multi_compile_instancing
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _Emission;
        float _Mode, _Detail, _Holes, _MaxY, _Lanes;
        float4 _HoleA[12];
        float4 _HoleB[12];
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 worldNormal; };

        float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1), f.x), f.y);
        }
        float fbm(float2 p) { return vnoise(p) * .5 + vnoise(p * 2.03 + 17) * .3 + vnoise(p * 4.1 + 31) * .2; }

        // ıslaklık/aşınma için hafif parlaklık: asfalt ve taşta çok az, sadece güneşe karşı bakınca
        // Bump: dünya xz'de eğim (mesh'lerde teğet yok; o.Normal yazılamadığından kabartma ışık hesabına buradan girer)
        struct GOut { fixed3 Albedo; fixed3 Normal; fixed3 Emission; half Specular; fixed Gloss; fixed Alpha; half2 Bump; };
        half4 LightingGround (GOut s, half3 lightDir, half3 viewDir, half atten)
        {
            half3 N = normalize(s.Normal + half3(s.Bump.x, 0, s.Bump.y));
            half nl = saturate(dot(N, lightDir));
            half3 h = normalize(lightDir + viewDir);
            half spec = pow(saturate(dot(N, h)), 24) * s.Gloss;
            half4 c; c.rgb = (s.Albedo * nl + spec * .25) * _LightColor0.rgb * atten; c.a = 1;
            return c;
        }

        // döndürülmemiş dikdörtgene işaretli uzaklık (içeride eksi)
        float boxd(float2 p, float2 b) { float2 q = abs(p) - b; return length(max(q, 0)) + min(max(q.x, q.y), 0); }

        /// Asfalt çarpanı (rgb), kabartma ve parlaklık. px = pikselin dünyadaki boyu (m): her ayrıntı kendi boyuna göre söner.
        float3 Asphalt(float2 w, float px, float near, out float2 bump, out float gloss)
        {
            float big = fbm(w * .045), mid = vnoise(w * .55 + 3);
            float3 m = (.9 + .16 * big) * (.95 + .1 * mid);
            m *= lerp(float3(1.03, 1, .96), float3(.97, 1, 1.03), vnoise(w * .02 + 60));      // döküm döküm sıcak/soğuk ton
            // agrega: ~2 cm taneler, açık renkli taşlar; kabartma komşu örnek farkından
            float fa = saturate(1.5 - px * 60) * near;
            bump = 0;
            float rough = .5;
            UNITY_BRANCH if (fa > .01)
            {
                float2 a = w * 46;
                float n0 = vnoise(a), nx = vnoise(a + float2(.6, 0)), ny = vnoise(a + float2(0, .6));
                bump = float2(n0 - nx, n0 - ny) * .55 * fa;
                float chip = hash12(floor(w * 62));
                m *= lerp(1, .84 + .3 * n0, fa);
                m += (step(.955, chip) * .28 - step(chip, .05) * .14) * fa;
                rough = lerp(.5, n0, fa);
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
            m *= lerp(1, tone < .6 ? .76 : 1.13, pin);                                         // yeni (koyu) / eski (açık) dolgu
            float seam = step(ph, .46) * (1 - smoothstep(.02 + px * .5, .045 + px, abs(pd))) * saturate(1.3 - px * 12);
            m *= 1 - .42 * seam; gloss += .25 * seam;
            // çatlaklar: bükülmüş gürültünün eş yükselti çizgisi, yalnız yorgun bölgelerde
            float tired = smoothstep(.62, .8, vnoise(w * .09 + 77));
            float cf = saturate(1.4 - px * 30) * tired * (1 - pin);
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
            m *= 1 - .24 * oil; gloss += .3 * oil;
            return m;
        }

        void surf (Input IN, inout GOut o)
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
                    float spk = hash12(floor((IN.worldNormal.y > .5 ? w : float2(along, IN.worldPos.y)) * 85));
                    c *= .8 + .2 * hash12(float2(id, 3.7));
                    c *= lerp(float3(1.02, 1, .97), float3(.96, .99, 1.03), hash12(float2(id, 9.1)));
                    c *= lerp(1, .84 + .32 * spk, saturate(1.4 - px * 60));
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
                float ag; float3 am = Asphalt(w, fwW, near, bump, ag);
                // tekerlek izleri: yol ekseni ızgara çizgisinde (doku 64 m = B, yarı genişlik RW = 7, şerit 3,5 m);
                // şerit ortasının ±0,8 m'sinde cilalanmış koyu bantlar, ortada yağ damlama şeridi, kenarda kirli oluk
                float2 q = frac(w / 64) * 64;
                float2 dc = min(q, 64 - q);                               // iki yöndeki yol eksenine uzaklık
                float inV = step(dc.x, 7) * step(7, dc.y), inH = step(dc.y, 7) * step(7, dc.x);
                float lat = inV > .5 ? dc.x : dc.y, onSt = (inV + inH) * _Lanes;
                float fadeL = saturate(1 - dist / 220) * onSt;
                float rut = smoothstep(.5, .08, abs(abs(lat - 3.5) - .8)) * fadeL * (.5 + .5 * fbm(w * .35));
                am *= 1 - rut * .13; ag += rut * .22; bump *= 1 - rut * .55;
                am *= 1 - smoothstep(.45, .05, abs(lat - 3.5)) * .09 * fadeL * vnoise(w * .8 + 50);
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
                    float wear = smoothstep(.48, .74, fbm(w * 1.3 + 3)), fch = vnoise(w * 34), fa = saturate(1.5 - fwW * 40);
                    float gone = lerp(wear * .45, step(.99 - wear * .62, fch), fa) * paint;
                    float3 asp = fixed3(.231, .243, .267) * am;
                    float3 pt = c * lerp(1, am, .55) * (.86 + .14 * vnoise(w * .7 + 8));
                    c = paint > .5 ? lerp(pt, asp, saturate(gone + rut * .3)) : c * am * .72;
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
                    float m = fbm(w * .22), dry = smoothstep(.55, .8, fbm(w * .06 + 9));
                    float hueZ = fbm(w * .035 + 40);                                  // geniş bölgeler: sarı-yeşil ↔ mavi-yeşil
                    c = lerp(c * fixed3(.86, .95, 1.02), c * fixed3(1.06, 1, .78), hueZ) * .92;   // JS'in limon yeşilinden biraz zeytine
                    c *= .82 + .3 * m;
                    c = lerp(c, c * fixed3(1.25, 1.05, .65), dry * .45);
                    // yonca / gür ot kümeleri: koyu, doygun yuvarlak lekeler
                    float clover = smoothstep(.62, .72, vnoise(w * .9 + 23));
                    c = lerp(c, c * fixed3(.78, .92, .8), clover * .6);
                    // biçme şeritleri: 4 m genişlik, ot yatışı şerit başına ters → bakış yönüne göre açık/koyu
                    float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                    float stripe = step(.5, frac(w.x / 8)) * 2 - 1;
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
                    float fl = step(fh, .012 * (1 - dry)) * smoothstep(.16, .08, length(ff - (float2(hash12(fc + 3), hash12(fc + 5)) - .5) * .6));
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
                    float ff = saturate(1.5 - fwW * 40) * near;
                    UNITY_BRANCH if (ff > .01)
                    {
                        float n0 = vnoise(w * 60), nx = vnoise(w * 60 + float2(.6, 0)), ny = vnoise(w * 60 + float2(0, .6));
                        bump = float2(n0 - nx, n0 - ny) * .28 * ff + (float2(hash12(id + 1), hash12(id + 2)) - .5) * .035;   // taş taş hafif eğim
                        c *= lerp(1, .91 + .18 * n0, ff);
                        // çatlak taş: köşeden köşeye kırık
                        float2 lp = (frac(g) - .5) * float2(.9, .6);
                        float ck = abs(dot(lp, normalize(float2(.6, s1 - .5))) + (vnoise(w * 6) - .5) * .12);
                        c *= 1 - .45 * step(.93, hash12(id + 15)) * (1 - smoothstep(.002, .006 + fwW, ck)) * ff;
                        // sakız lekeleri
                        float2 gc = floor(w * 2.6), gf = frac(w * 2.6) - .5; float gh = hash12(gc + 33);
                        float gum = step(gh, .3) * (1 - smoothstep(.03, .055, length(gf - (float2(hash12(gc + 1), hash12(gc + 2)) - .5) * .7) + (vnoise(w * 40) - .5) * .02));
                        c = lerp(c, c * (gh < .2 ? .62 : 1.18), gum * ff * .8);
                    }
                    // bordür dibi ve bina dibi (blok kenarından 0–3 m) daha kirli
                    float2 bq2 = frac(w / 64) * 64; bq2 = min(bq2, 64 - bq2);
                    float ed = min(max(bq2.x, 0), max(bq2.y, 0)) - 7;
                    c *= 1 - .13 * (smoothstep(2.3, 3, ed) * (1 - smoothstep(3, 3.4, ed)) + (1 - smoothstep(.2, .7, ed)) * step(0, ed)) * (.5 + st2);
                    gloss = .1 + .12 * stain; sky = .05;
                }
                else if (sat < .2 && mx < .32)
                {
                    // ---- koyu gri: göbekler ve simge yapıların asfaltı ----
                    float ag; c *= Asphalt(w, fwW, near, bump, ag); gloss = ag; sky = .16;
                }
            }
            o.Albedo = c;
            o.Emission = _Emission.rgb;
            if (sky > 0)
            {   // pürüzlü yüzeyde Fresnel: ufka doğru bakınca zemin gök/sis renginde ağarır (gece sis koyu olduğundan kendiliğinden söner)
                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                float fr = pow(1 - saturate(V.y), 5) * step(.9, IN.worldNormal.y);
                o.Emission += unity_FogColor.rgb * fr * sky * (.4 + gloss);
            }
            o.Bump = bump * saturate(IN.worldNormal.y > .5 ? 1 : 0);
            o.Gloss = saturate(gloss);
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
