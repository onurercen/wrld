// Unity'ye özel ağaç malzemesi (JS: M.leaf / M.trunk düz Phong). Geo.Tree köşe verisi:
//   renk = ağaç başına ton, uv.x = AO (yaprak 0..1; gövde 2 + AO), uv.y = rüzgâr ağırlığı (gövde dibi 0 → tepe 1).
// Yaprak: dünya konumunda 3B gürültüyle yaprak kümeleri, tepede güneşte sararan / altta serin ton, sarmalı (wrap) ışık,
// güneşe karşı bakınca yapraktan sızan ışık (translucency). Gövde: dikey kabuk çizgileri.
// Rüzgâr: köşe gölgelendiricide yavaş salınım + hamle + yaprak titremesi; konumun sürekli fonksiyonu → topaklar arası çatlak yok.
// addshadow: gölge de aynı salınımla düşer.
Shader "AsfaltSehir/CityTree"
{
    Properties
    {
        _Color ("Renk", Color) = (1,1,1,1)
        _Wind ("Rüzgâr", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Tree vertex:vert finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask fullforwardshadows addshadow exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.0
        #include "CityLight.cginc"
        fixed4 _Color;
        float _Wind;

        struct Input { float4 color : COLOR; float2 tuv; float3 worldPos; float3 worldNormal; };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }

        float hash13(float3 p) { p = frac(p * .1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
        float vnoise3(float3 p)
        {
            float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash13(i), hash13(i + float3(1, 0, 0)), f.x), lerp(hash13(i + float3(0, 1, 0)), hash13(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(hash13(i + float3(0, 0, 1)), hash13(i + float3(1, 0, 1)), f.x), lerp(hash13(i + float3(0, 1, 1)), hash13(i + 1), f.x), f.y), f.z);
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float w = v.texcoord.y * _Wind, t = _Time.y;
            float ph = dot(wp.xz, float2(.043, .061));                       // komşu ağaçlar biraz farklı fazda
            float gust = .55 + .45 * sin(t * .27 + wp.x * .011 + wp.z * .007); // geniş ölçekli hamle
            float2 sway = float2(sin(t * 1.05 + ph * 6.2832), cos(t * .81 + ph * 5.3)) * .11 * gust;
            float leaf = step(v.texcoord.x, 1.5);
            float fl = sin(t * 6.3 + dot(wp, float3(3.1, 2.3, 2.7))) * .03 * leaf * (.5 + gust);
            wp.xz += sway * w + fl * w * .6;
            wp.y += fl * w;
            v.vertex.xyz = mul(unity_WorldToObject, float4(wp, 1)).xyz;
            o.tuv = v.texcoord.xy;
        }

        half4 LightingTree(CityOut s, half3 lightDir, half3 viewDir, half atten)
        {
            #ifdef UNITY_PASS_FORWARDBASE
            atten *= s.Sun;
            #endif
            half nl = dot(s.Normal, lightDir);
            half diff = lerp(saturate(nl), saturate(nl * .7 + .3), s.Leaf);   // yaprak: sarmalı ışık, sert kenar yok
            half back = pow(saturate(dot(viewDir, -lightDir)), 3) * s.Leaf * (.35 + .65 * s.Thin);
            #ifdef UNITY_PASS_FORWARDADD
            back *= .25;   // sokak lambası yaprağı içinden yakmasın
            #endif
            half3 trans = s.Albedo * half3(1.5, 1.9, .5) * back * 1.3;          // arkadan aydınlanan yaprak sarı-yeşil parlar
            // güneşe bakmayan yüz tacın kendi gölgesinde (atten≈0) — geçirgenlik gölgeyle tümden sönmesin
            half4 c; c.rgb = (s.Albedo * diff * atten + trans * lerp(.3, 1, atten)) * _LightColor0.rgb; c.a = 1;
            return c;
        }

        void surf(Input IN, inout CityOut o)
        {
            float bark = step(1.5, IN.tuv.x);
            float ao = IN.tuv.x - 2 * bark;
            fixed3 c = IN.color.rgb * _Color.rgb;
            float3 p = IN.worldPos;
            float near = saturate(1 - distance(_WorldSpaceCameraPos, p) / 110);   // ince ayrıntı uzakta söner
            if (bark < .5)
            {
                float big = vnoise3(p * .9), fine = vnoise3(p * 5.3 + 11), leafs = vnoise3(p * 13 + 3);
                c *= .86 + .26 * big;                                         // geniş ton
                c *= lerp(1, .82 + .36 * fine, near);                         // yaprak kümeleri
                c *= lerp(1, .9 + .2 * leafs, near * near);                   // tek tek yaprak pırıltısı (yalnız yakında)
                float top = saturate(IN.worldNormal.y * .5 + .5);
                c = lerp(c * fixed3(.86, .95, 1.06), c * fixed3(1.12, 1.07, .84), top);
                c *= ao;
                o.Leaf = 1; o.Thin = saturate(ao);
            }
            else
            {
                float streak = vnoise3(float3(p.x * 9, p.y * 1.1, p.z * 9));
                float moss = smoothstep(.55, .8, vnoise3(p * 2.3 + 5)) * saturate(1.2 - (p.y) * .4);
                c *= (.78 + .34 * streak) * ao;
                c = lerp(c, fixed3(.26, .32, .16), moss * .35);
                o.Leaf = 0; o.Thin = 0;
            }
            half lf = o.Leaf, th = o.Thin;
            CityShade(o, p, normalize(IN.worldNormal), c, lf > .5 ? .62 : .9, .035, 0, false);
            o.Emission += lf * o.Albedo * _AmbCube[2].rgb * half3(.9, 1.1, .4) * .18 * th;   // taç içinden süzülen gök ışığı
        }
        ENDCG
    }
    Fallback "Diffuse"
}
