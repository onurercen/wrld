// Ağaç, çalı, çit ve çim (Unity'ye özel). Köşe verisi (Geo.Card/Lump/Trunk, Foliage.Tile):
//   renk = ton, uv0.x = AO (yaprak 0..1; gövde 2 + AO; çim −1), uv0.y = rüzgâr ağırlığı, uv1 = atlas konumu (x < −.5: dolu iç kütle; gövdede metre).
// Yaprak kartları Foliage.Atlas'tan: örtü MSAA'ya bağlanır (AlphaToMask), kenar titremez; yaprak başına eğim ışıkta parıldar.
// Işık: tacın küresel normali + yaprak eğimi, arkadan gelen güneş yapraktan sızar. Gölge ve derinlik geçişinde yalnız örtü hesaplanır.
Shader "AsfaltSehir/CityTree"
{
    Properties
    {
        _Color ("Renk", Color) = (1,1,1,1)
        _InstLamp ("Lambayı tabanda hesapla", Float) = 0
        _Tint ("Örnek tonu", Vector) = (1,1,1,0)
        _Wind ("Rüzgâr", Range(0, 2)) = 1
        _MainTex ("Yaprak atlası", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        Cull Off
        AlphaToMask On
        CGPROGRAM
        #pragma surface surf Tree vertex:vert finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask fullforwardshadows addshadow keepalpha exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma instancing_options procedural:InstSetup
        #pragma target 4.5
        #include "CityLight.cginc"
        #include "CityLawn.cginc"
        sampler2D _MainTex; float4 _MainTex_TexelSize; float _GrassFar;
        fixed4 _Color;
        #include "CityInst.cginc"   // _Tint: örnek boyası (rgb) ve cila farkı (a)
        float _Wind, _InstLamp;

        struct Input { float4 color : COLOR; float2 tuv; float2 luv; float3 worldPos; float3 worldNormal; };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) if (_PlanarMir.x > 0) color.rgb *= color.a; }   // yansımada yaprak kenarı: renk alfayla çarpılı, yoksa gök kenara bir kez daha eklenir

        float hash13(float3 p) { p = frac(p * .1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
        float vnoise3(float3 p)
        {
            float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(hash13(i), hash13(i + float3(1, 0, 0)), f.x), lerp(hash13(i + float3(0, 1, 0)), hash13(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(hash13(i + float3(0, 0, 1)), hash13(i + float3(1, 0, 1)), f.x), lerp(hash13(i + float3(0, 1, 1)), hash13(i + 1), f.x), f.y), f.z);
        }

        void vert(inout appdata_full v, out Input o)
        {
            InstVert(v); UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float w = v.texcoord.y * _Wind, t = _Time.y;
            float ph = dot(wp.xz, float2(.043, .061));                       // komşu ağaçlar biraz farklı fazda
            float gust = .55 + .45 * sin(t * .27 + wp.x * .011 + wp.z * .007); // geniş ölçekli hamle
            float2 sway = float2(sin(t * 1.05 + ph * 6.2832), cos(t * .81 + ph * 5.3)) * .11 * gust;
            float leaf = step(v.texcoord.x, 1.5); o.luv = v.texcoord1.xy;
            if (v.texcoord.x < -.5)
            {   // çim: uzakta yere gömülerek biter; rüzgâr hafif dalga olarak geçer
                float k = saturate((_GrassFar - distance(wp, _WorldSpaceCameraPos)) / (_GrassFar * .35)); wp.y -= (1 - k) * .2;
                wp.xz += v.texcoord.y * float2(.035, .02) * (sin(t * 1.9 + wp.x * .7 + wp.z * .5) + .5 * sin(t * 4.3 + wp.x * 2.1)) * gust; v.vertex.xyz = mul(unity_WorldToObject, float4(wp, 1)).xyz; o.tuv = v.texcoord.xy; return;
            }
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
            atten = lerp(atten, 1, .14 * s.Leaf);   // yaprak aralarından sızan güneş: taç içi gölge delik deşik
            half nl = dot(s.N2, lightDir);
            half diff = lerp(saturate(nl), saturate(nl * .7 + .3), s.Leaf);   // yaprak: sarmalı ışık, sert kenar yok
            half back = pow(saturate(dot(viewDir, -lightDir)), 3) * s.Leaf * (.35 + .65 * s.Thin);
            #ifdef UNITY_PASS_FORWARDADD
            back *= .25;   // sokak lambası yaprağı içinden yakmasın
            #endif
            half3 trans = s.Albedo * half3(1.15, 1.3, .55) * back;          // arkadan aydınlanan yaprak sarı-yeşil parlar
            // güneşe bakmayan yüz tacın kendi gölgesinde (atten≈0) — geçirgenlik gölgeyle tümden sönmesin
            half4 c; float sp = CitySpec(s.N2, lightDir, viewDir, .5) * .035 * saturate(nl) * s.Leaf;   // mumsu yaprak yüzü
            c.rgb = ((s.Albedo * diff + sp) * atten + trans * lerp(.3, 1, atten)) * _LightColor0.rgb; c.a = s.Alpha;
            return c;
        }

        void surf(Input IN, inout CityOut o)
        {
            float bark = step(1.5, IN.tuv.x), grass = step(IN.tuv.x, -.5), card = (1 - bark) * step(-.5, IN.luv.x); float3 p = IN.worldPos; float2 tw = 0; float lum = 1; o.Alpha = 1;
            float2 dx = ddx(IN.luv), dy = ddy(IN.luv);
            if (card > .5)
            {
                float4 t = tex2Dgrad(_MainTex, IN.luv, dx, dy); float2 q = IN.luv * _MainTex_TexelSize.zw;
                float3 fn = normalize(cross(ddy(p), ddx(p))); float ed = grass > .5 ? 1 : smoothstep(.06, .3, abs(dot(fn, normalize(_WorldSpaceCameraPos - p))));   // yandan bakılan kart çizgiye dönmeden erir
                float a = saturate((t.a * ed - .5) / max(fwidth(t.a), 1e-3) + .5); clip(a - .06); o.Alpha = a; lum = t.r; tw = t.gb * 2 - 1;
            }
            #ifdef UNITY_PASS_SHADOWCASTER
            return;
            #endif
            float4 tn = INST_TINT; float ao = IN.tuv.x - 2 * bark; float3 c = IN.color.rgb * _Color.rgb * lerp(tn.a > 0 ? (.86 + .24 * tn.r) * float3(1 + .14 * (tn.g - .5), 1, 1 - .14 * (tn.g - .5)) : tn.rgb, 1, bark);   /* a > 0: yalnız örnek tohumu (ChunkManager.Wear) */ float dist = distance(_WorldSpaceCameraPos, p), near = saturate(1 - dist / 110); float3 n = normalize(IN.worldNormal), V = normalize(_WorldSpaceCameraPos - p); float rough = .55, fl = 0;
            if (bark > .5)
            {   // kabuk: dikey yarıklar, levha levha soyulmuş açık lekeler (Londra çınarı), dipte yosun
                float2 b = IN.luv; float cr = vnoise3(float3(b.x * 13, b.y * 2.2, 3)), fine = vnoise3(float3(b.x * 40, b.y * 9, 7)), pl = smoothstep(.55, .62, vnoise3(float3(b.x * 3.1, b.y * 1.7, 21)));
                c = lerp(c, c * 1.5 + .06, pl * .6); c *= (.62 + .5 * cr) * (.86 + .28 * fine) * ao; float moss = smoothstep(.5, .8, vnoise3(p * 2.3 + 5)) * saturate(1.2 - p.y * .5); c = lerp(c, fixed3(.24, .29, .14), moss * .4);
                float3 T = normalize(float3(-n.z, 1e-4, n.x)); n = normalize(n + (T * (cr - .5) * .9 + float3(0, fine - .5, 0) * .4) * near); rough = .92; o.Leaf = 0; o.Thin = 0;
            }
            else if (grass > .5)
            {
                float dry; c = LawnTone(c, p.xz, dry); c *= (.5 + .75 * lum) * lerp(.7, 1.12, IN.tuv.y); n = normalize(float3(tw.x * .35, 1, tw.y * .35)); o.Leaf = .8; o.Thin = IN.tuv.y * .7; rough = .6; ao = lerp(.55, 1, IN.tuv.y);
            }
            else
            {
                float big = vnoise3(p * .9), fine = vnoise3(p * 5.3 + 11); c *= .84 + .3 * big; float top = saturate(n.y * .5 + .5);
                c = lerp(c * fixed3(.95, .98, .92), c * fixed3(1.02, 1, .9), saturate(top * .7 + (fine - .5) * .5));
                if (card > .5) { c *= .45 + .78 * lum; n = normalize(n + float3(tw.x, tw.x * tw.y * 1.5, tw.y) * .75); if (dot(n, V) < 0) n = normalize(n - V * dot(n, V) * 1.1); o.Thin = saturate(ao) * lum; }
                else
                {   // içteki dolu kütle: aynı atlasın çit gözü üç düzlemden biriyle döşenir, aralar koyu
                    float3 an = abs(n); float2 q = (an.y > max(an.x, an.z) ? p.xz : an.x > an.z ? p.zy : p.xy) / .95; float2 e = abs(frac(q * .5) * 2 - 1); float4 t = tex2Dlod(_MainTex, float4(.56 + e.x * .38, .06 + e.y * .38, 0, clamp(log2(max(length(fwidth(q)), 1e-4) * 200), 0, 6)));
                    c *= lerp(.2, .4 + .7 * t.r, saturate(t.a * 1.3)); n = normalize(n + float3(t.g - .5, 0, t.b - .5) * 1.2); o.Thin = 0;
                }                           // içteki dolu kütle: gölgeli yaprak yığını
                c *= ao; o.Leaf = 1;
            }
            half lf = o.Leaf, th = o.Thin, al = o.Alpha; o.N2 = n;
            CityShade(o, p, n, c, rough, .035, 0, false); o.Alpha = al;
            #ifdef UNITY_PASS_FORWARDBASE
            if (_InstLamp > .5) o.Emission += CityLamps(p, n, o.Albedo, .7, .02, .3 * lf);
            #endif
            o.Emission += lf * o.Albedo * _AmbCube[2].rgb * half3(.9, 1.1, .4) * .22 * th;   // taç içinden süzülen gök ışığı
        }
        ENDCG
    }
    Fallback "Diffuse"
}
