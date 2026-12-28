// Bina cephesi (Unity'ye özel iyileştirme; JS: M.wall = MeshPhongMaterial(winTex)).
// Doku: CityAssets.MakeWinTex — RGB sıva/çerçeve/denizlik, A = cam maskesi. Hücre 1/8 doku = 3 m × 3,4 m (bir kat).
// Cam: içerisi pencere başına değişen karanlık/perde/jaluzi, Fresnel ile gökyüzü yansıması (ufukta sis rengi),
// güneş parıltısı. Duvar: köşe rengiyle çarpılır, zemine yakın kirlenme, büyük ölçekli leke/yıpranma.
// Gece (_CityNight, DayNight'tan global 0..1; JS: wallMat.emissiveIntensity = night*.95, litTex %42 yanan pencere):
// pencerelerin ~%42'si sıcak/soğuk ışıkla yanar; her pencere farklı anda yanar, perdeliler loş ve sıcak.
Shader "AsfaltSehir/CityWall"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
        [HDR] _Emission ("Işıma", Color) = (0,0,0,0)
        _Refl ("Cam yansıması", Range(0, 1)) = 0.75
        _Grime ("Kirlenme", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf City fullforwardshadows addshadow finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma multi_compile_instancing
        #pragma target 3.0
        #include "CityLight.cginc"
        sampler2D _MainTex;
        fixed4 _Color, _Emission;
        half _Refl, _Grime;
        float _CityNight;   // global

        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 worldNormal; };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }

        float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1), f.x), f.y);
        }

        void surf (Input IN, inout CityOut o)
        {
            fixed4 tx = tex2D(_MainTex, IN.uv_MainTex);
            float glass = tx.a;
            float2 cell = floor(IN.uv_MainTex * 8);
            // bina başına tohum: köşe rengi (her bina kendi paletinden renk alır) + hücre
            // (renk 0–255 tamsayıya yuvarlanır: interpolasyondaki küçük farklar hash'i piksel piksel değiştirip karıncalanma yapıyordu)
            float3 ci = floor(IN.color.rgb * 255 + .5);
            float seed = dot(ci, float3(1, 7, 13)) * .37;
            float hw = hash12(cell + seed * 13.7);
            float hb = hash12(float2(seed, seed * 3.1));

            // ---- duvar ----
            float hgt = IN.uv_MainTex.y * 8 * 3.4;                 // tabandan metre
            float3 wpN = IN.worldPos;
            float blot = vnoise(float2(wpN.x + wpN.z, wpN.y) * .35) * .6 + vnoise(float2(wpN.x - wpN.z, wpN.y) * 1.7) * .4;
            float streak = vnoise(float2((wpN.x + wpN.z) * 2.3, wpN.y * .15));    // yağmur izleri (dikey uzamış)
            float grime = lerp(1, .86 + .14 * blot, _Grime) * lerp(1, .93 + .07 * streak, _Grime);
            grime *= lerp(.72, 1, saturate(hgt / 1.6));            // zemine yakın koyu şerit
            float3 wall = tx.rgb * IN.color.rgb * _Color.rgb * grime;

            // ---- tuğla (kırmızı/kahve tonlu binalar) ----
            // Hücre = 3 m × 3,4 m: 13 tuğla (23 cm) × 45 sıra (7,6 cm), şaşırtmalı örgü; derz ~1 cm. Yalnız düz duvarda
            // (pencere, denizlik, lento, kat silmesi dışı: doku yerleşimi CityAssets.MakeWinTex). Uzakta (sıra piksel altına
            // inince) desen, derzli ortalama tona yumuşakça döner: karıncalanmaz.
            float3 bc = IN.color.rgb;
            float brickness = smoothstep(.27, .33, bc.r - bc.b);
            float2 bq = float2(IN.uv_MainTex.x * 8 * 13, IN.uv_MainTex.y * 8 * 45);
            float2 fw = fwidth(bq);                                         // türev dal dışında
            if (brickness > 0)
            {
                float2 f = frac(IN.uv_MainTex * 8);
                float win = step(.105, f.x) * step(f.x, .895) * step(.085, f.y) * step(f.y, .92);
                float plain = (1 - win) * step(f.y, .925);
                float row = floor(bq.y);
                bq.x += frac(row * .5);                                     // şaşırtma: tek sıralar yarım tuğla kayık
                float2 bid = float2(floor(bq.x), row), bf = frac(bq);
                // derz: yatay ~%13, dikey ~%4,5 (aa: piksel genişliği kadar yumuşak kenar)
                float mh = 1 - smoothstep(.13 - fw.y, .13 + fw.y, bf.y);
                float mv = 1 - smoothstep(.045 - fw.x, .045 + fw.x, bf.x);
                float mortar = max(mh, mv);
                float var_ = hash12(bid + seed * 3.7);
                float3 brick = wall * (.84 + .3 * var_) * lerp(1, float3(1.04, .97, .93), step(.8, hash12(bid + 11)));
                float3 mcol = lerp(wall, float3(.62, .59, .55) * grime, .75);
                float3 patt = lerp(brick, mcol, mortar);
                float3 avg = lerp(wall, mcol, .17);                       // uzaktaki ortalama (derz payı)
                float far_ = saturate(max(fw.x * 3, fw.y) * 1.6 - .5);   // sıra ~1 pikselden ince → ortalama
                wall = lerp(wall, lerp(patt, avg, far_), brickness * plain);
            }

            // ---- cam ----
            float3 inside = float3(.05, .06, .075) * (.6 + .9 * hw);
            if (hw > .78) inside = lerp(float3(.55, .5, .42), float3(.75, .72, .66), hash12(cell + 7)) * .55;        // perde
            else if (hw > .64)
            {
                // yarıya kadar inmiş stor perde: üst kısım açık gri, yumuşak kenarlı (ince çizgi yok → uzakta karıncalanmaz)
                float fy = frac(IN.uv_MainTex.y * 8), cut = .55 + .25 * hash12(cell + 3);
                inside = lerp(inside, float3(.46, .46, .45), smoothstep(cut - .02, cut + .02, fy));
            }
            float3 tint = lerp(float3(1, 1, 1), lerp(float3(.75, .9, 1), float3(.8, 1, .92), hash12(seed.xx + 2)), step(.7, hb)); // bazı binalar renkli cam

            float3 n = normalize(IN.worldNormal);
            float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float fres = .05 + .95 * pow(1 - saturate(dot(n, v)), 5);
            // pencere camı tam düz değil: hücre başına küçük eğim farkı → yansımalar pencereden pencereye değişir
            float refl = saturate(fres * _Refl * (.75 + .5 * hw));

            // ---- gece ışıkları ----
            float hl = hash12(cell + seed * 5.3 + 41);
            float on = step(hl, .42) * smoothstep(hl / .42 * .7, hl / .42 * .7 + .12, _CityNight);   // pencere pencere yanar
            float pick = hash12(cell + seed * 2.1 + 9);
            float3 lit = pick < .25 ? float3(1, .84, .54) : pick < .5 ? float3(1, .95, .79) : pick < .75 ? float3(1, .91, .66) : float3(.81, .89, 1);
            if (hw > .78) lit *= float3(1, .8, .55) * .7;                                     // perde arkası: loş, sıcak
            float glow = on * .95 * (.75 + .25 * hash12(cell + 77));
            // cam: içerisi loş (gök ışığı alır), yüzeyde göğün ve karşı binaların yansıması; duvar mat
            o.Emission = ToLin(_Emission.rgb) * _CityUnl + glass * (ToLin(inside * tint) * _AmbCube[2].rgb * .8 * (1 - on) + ToLin(lit * glow) * .55 * _CityUnl * (1 + _EmK.z)) * (1 - refl);
            float3 rn = normalize(n + (float3(hash12(cell + 21), hash12(cell + 22), hash12(cell + 23)) - .5) * .05 * glass);
            bool g = glass > .5;
            CityShade(o, IN.worldPos, rn, wall * (1 - glass), g ? .05 : .88, g ? .06 : .035, 0, g);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
