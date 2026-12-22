// CityLit + metro merdiven ağızları: zemin ve yol bu dikdörtgenlerde delinir (JS: HOLE uniform'ları, onBeforeCompile).
// _HoleA[k] = (kx, kz, Dx, Dz) şehir koordinatı; _HoleB[k] = (yarı uzunluk, yarı genişlik, kayma). Unity z = -şehir z.
// Unity'ye özel ayrıntı (dünya x/z'de, doku gerektirmez):
//   _Mode 1 (yol): asfalt tanesi, büyük ölçekli yama/onarım lekeleri, tekerlek izlerinde koyulaşma, aşınmış çizgiler.
//   _Mode 0 (zemin): yukarı bakan alçak yüzeylerde — gri/bej (kaldırım, meydan) → taş plaka ızgarası;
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
        _Mode ("Tür (0 zemin, 1 yol)", Float) = 0
        _Detail ("Ayrıntı gücü", Range(0, 1)) = 1
        _Holes ("Merdiven delikleri", Float) = 1
        _MaxY ("Zemin ayrıntısı üst sınırı", Float) = .4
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
        float _Mode, _Detail, _Holes, _MaxY;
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
        half4 LightingGround (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half nl = saturate(dot(s.Normal, lightDir));
            half3 h = normalize(lightDir + viewDir);
            half spec = pow(saturate(dot(s.Normal, h)), 24) * s.Gloss;
            half4 c; c.rgb = (s.Albedo * nl + spec * .25) * _LightColor0.rgb * atten; c.a = 1;
            return c;
        }

        void surf (Input IN, inout SurfaceOutput o)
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

            if (_Mode < .5 && IN.uv_MainTex.y > 1999)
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
                float lum = dot(tx.rgb, float3(.3, .59, .11));
                float mark = saturate((lum - .32) * 4);                  // sarı/beyaz çizgiler
                float big = fbm(w * .045);                                // geniş ton farkı
                float patch = smoothstep(.62, .66, vnoise(w * .09 + 5)); // onarım yamaları (keskin kenarlı)
                float grain = hash12(floor(w * 22)) * .5 + hash12(floor(w * 7.3)) * .5;
                float asph = (.86 + .22 * big) * lerp(1, .78, patch) * lerp(1, .9 + .2 * grain, near);
                // tekerlek izleri: yol ekseni ızgara çizgisinde (doku 64 m = B, yarı genişlik RW = 7, şerit 3,5 m);
                // şerit ortasının ±0,8 m'sinde koyu bantlar
                float2 q = frac(IN.uv_MainTex) * 64;
                float2 dc = min(q, 64 - q);                               // iki yöndeki yol eksenine uzaklık
                float rutV = smoothstep(.45, .1, abs(abs(dc.x - 3.5) - .8)) * step(dc.x, 7) * step(7, dc.y);
                float rutH = smoothstep(.45, .1, abs(abs(dc.y - 3.5) - .8)) * step(dc.y, 7) * step(7, dc.x);
                asph *= 1 - (rutV + rutH) * .08 * (.6 + .4 * fbm(w * .5)) * saturate(1 - dist / 220);
                float wear = smoothstep(.25, .75, fbm(w * 1.6 + 3));     // çizgiler yer yer silinmiş
                fixed3 base = c * asph;
                fixed3 worn = lerp(c, fixed3(.24, .25, .27), .55 * wear * mark);
                c = lerp(base, worn * (.92 + .08 * grain), mark);
                gloss = .35 + .4 * (1 - big);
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
                    // ---- taş plaka kaldırım: 0,9 m kare, derz çizgileri, plaka başına ton ----
                    float2 g = w / .9;
                    float2 f = abs(frac(g) - .5);
                    float2 fw = fwidth(g) * 1.5;
                    float line_ = max(smoothstep(.5 - .035 - fw.x, .5 - .02, f.x), smoothstep(.5 - .035 - fw.y, .5 - .02, f.y));
                    float slab = hash12(floor(g));
                    float stain = fbm(w * .3);
                    c *= (.93 + .1 * slab) * (.9 + .14 * stain);
                    c *= 1 - line_ * .22 * saturate(1 - dist / 90);
                    gloss = .15;
                }
                else if (sat < .2 && mx < .32)
                {
                    // ---- koyu gri: caddeler/göbekler (zemin geometrisinde çizilen asfalt) ----
                    float big = fbm(w * .045), grain = hash12(floor(w * 22)) * .5 + hash12(floor(w * 7.3)) * .5;
                    c *= (.86 + .22 * big) * lerp(1, .78, smoothstep(.62, .66, vnoise(w * .09 + 5))) * lerp(1, .9 + .2 * grain, near);
                    gloss = .35 + .4 * (1 - big);
                }
            }
            o.Albedo = c;
            o.Emission = _Emission.rgb;
            o.Gloss = gloss;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
