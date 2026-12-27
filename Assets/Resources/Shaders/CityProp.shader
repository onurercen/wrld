// Sokak eşyası, park etmiş arabalar, dükkân önleri (Unity'ye özel). Renk köşe renginden; köşe alfası yüzey türü:
//   ≥ ,95 mat (taş, ahşap, lastik) · ,3–,9 parlak: küçüldükçe daha cilalı (metal, araba boyası, cam) · ,2 dükkân vitrini (gece içi yanar)
//   ,1 gece aydınlanan levha · 0 her zaman ışıyan (trafik lambası, Belisha küresi, reklam panosu).
// Kir: zemine yakın yüzeyler koyulaşır, geniş ölçekli leke ve üst yüzlerde toz; hiçbir eşya fabrikadan yeni çıkmış durmaz.
Shader "AsfaltSehir/CityProp"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
        _InstLamp ("Lambayı tabanda hesapla", Float) = 0
        _Tint ("Örnek boyası", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma multi_compile_instancing
        #pragma instancing_options procedural:InstSetup
        #pragma surface surf City vertex:vert fullforwardshadows addshadow finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma target 4.5
        #include "CityLight.cginc"
        fixed4 _Color;
        #include "CityInst.cginc"   // _Tint: örnek boyası (rgb) ve cila farkı (a)
        float _InstLamp, _CityNight;   // global (DayNight)
        struct Input { float4 color : COLOR; float3 worldPos; float3 worldNormal; float dye; };
        void vert (inout appdata_full v, out Input o) { InstVert(v); UNITY_INITIALIZE_OUTPUT(Input, o); o.dye = v.texcoord3.x; }
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }

        float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1), f.x), f.y);
        }

        void surf (Input IN, inout CityOut o)
        {
            float4 dye = INST_TINT - float4(1, 1, 1, 0); float a = IN.color.a + dye.a * IN.dye; float3 c = IN.color.rgb * _Color.rgb * (1 + dye.rgb * IN.dye), wp = IN.worldPos;
            float3 n = normalize(IN.worldNormal), v = normalize(_WorldSpaceCameraPos - wp);
            float3 op = mul(unity_WorldToObject, float4(wp, 1)).xyz;               // bloklarda dünya ile aynı; giden arabada leke yüzmesin
            op.xz += frac(dot(dye, float4(127.1, 311.7, 74.7, 269.5))) * 40;                // aynı modelin kopyaları aynı yerinden kirlenmesin
            float2 q = float2(op.x + op.z, op.y);
            float blot = vnoise(q * 1.3) * .6 + vnoise(float2(op.x - op.z, op.y) * 5.1) * .4;
            float worn = frac(dot(dye, float4(17.3, 41.7, 9.1, 0)));                          // örnek başına yıpranma
            float low = 1 - saturate(wp.y / .9);                                   // yerden sıçrayan kir
            float3 em = 0; float rough = .82, f0 = .04, met = 0; bool tr = false;
            if (a < .05) { em = ToLin(c) * _CityUnl; c *= .25; }
            else if (a < .15) { c *= .9 + .12 * blot; em = ToLin(c * .8) * _CityNight * _CityUnl; rough = .45; }
            else if (a < .25)
            {
                // vitrin: içeride raflar/loş hacim, camda karşı kaldırımın ve göğün yansıması; gece dükkânların çoğu aydınlık
                float2 cell = floor(float2(wp.x + wp.z, 0) / 2.3); float hs = hash12(cell + 3);
                float2 sh = float2((wp.x + wp.z) * 3.1, wp.y * 2.6);
                float goods = hash12(floor(sh * float2(1.6, 1)) + 7) * step(wp.y, 2.1);
                float3 inside = lerp(float3(.09, .095, .1), float3(.42, .38, .32), goods * .6) * (.6 + .7 * hs);
                float lit = step(hs, .78) * _CityNight, shop = step(hs, .78);
                em = ToLin(inside) * (_AmbCube[2].rgb * .35 + shop * float3(.05, .042, .03) * (1 - _CityNight))
                   + lit * ToLin(lerp(float3(1, .86, .62), float3(.86, .93, 1), step(.6, hs))) * (.1 + .4 * goods * goods + .05 * wp.y) * _CityUnl;
                c = 0; rough = .06; f0 = .05; tr = true;
            }
            else
            {
                float gl = saturate((.95 - a) / .6);
                c *= (.86 + .2 * blot) * lerp(1, float3(.74, .7, .64), low * (.35 + .5 * blot) * (.6 + .8 * worn)); c = lerp(c, dot(c, .333), worn * .14) * (1.05 - .1 * worn);
                c = lerp(c, dot(c, .333) * float3(1.02, 1, .94) + .02, saturate(n.y) * .16 * blot);   // üst yüzlerde toz
                rough = lerp(.82, .16, gl) + .35 * low * blot * gl; tr = gl > .5;
            }
            o.Emission = em;
            CityShade(o, wp, n, c, rough, f0, met, tr);
            #ifdef UNITY_PASS_FORWARDBASE
            if (_InstLamp > .5) o.Emission += CityLamps(wp, n, o.Albedo, rough, f0, 0);
            #endif
        }
        ENDCG
    }
    Fallback "Diffuse"
}
