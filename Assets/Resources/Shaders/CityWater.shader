// Thames suyu (Unity'ye özel; JS'de düz renkli MeshPhongMaterial idi).
// Doku kullanmaz: dünya x/z'de kayan 3 katman gradyan gürültüsünden dalga normali, Fresnel ile gökyüzü yansıması
// (ufukta sis rengi, yukarıda gök mavisi), güneş parıltısı (köprü/bina gölgesinde söner), derin/sığ renk karışımı, sis.
Shader "AsfaltSehir/CityWater"
{
    Properties
    {
        _Deep ("Derin renk", Color) = (0.17, 0.29, 0.32, 1)
        _Shallow ("Sığ renk", Color) = (0.30, 0.42, 0.41, 1)
        _Zenith ("Gök (tepe)", Color) = (0.36, 0.58, 0.82, 1)
        _WaveScale ("Dalga ölçeği (m)", Float) = 6
        _WaveSpeed ("Dalga hızı", Float) = 0.6
        _Flow ("Akıntı yönü (x,z m/sn)", Vector) = (0.35, 0, 0.12, 0)
        _Choppy ("Dalga sertliği", Range(0, 2)) = 0.4
        _Spec ("Parıltı gücü", Float) = 1.4
        _Gloss ("Parıltı keskinliği", Float) = 700
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        LOD 200
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _Deep, _Shallow, _Zenith;
            float _WaveScale, _WaveSpeed, _Choppy, _Spec, _Gloss;
            float4 _Flow;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                SHADOW_COORDS(2)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            // gradyan gürültüsü + türevleri (dalga yüksekliğinin eğimi → normal)
            float2 hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return -1 + 2 * frac(sin(p) * 43758.5453);
            }
            float3 noised(float2 p)   // x: değer, yz: türev
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * f * (f * (f * 6 - 15) + 10);
                float2 du = 30 * f * f * (f * (f - 2) + 1);
                float2 ga = hash2(i), gb = hash2(i + float2(1, 0)), gc = hash2(i + float2(0, 1)), gd = hash2(i + float2(1, 1));
                float va = dot(ga, f), vb = dot(gb, f - float2(1, 0)), vc = dot(gc, f - float2(0, 1)), vd = dot(gd, f - float2(1, 1));
                float v = va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * (va - vb - vc + vd);
                float2 d = ga + u.x * (gb - ga) + u.y * (gc - ga) + u.x * u.y * (ga - gb - gc + gd)
                         + du * (u.yx * (va - vb - vc + vd) + float2(vb, vc) - va);
                return float3(v, d);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 p = i.wp.xz - _Flow.xz * _Time.y;
                float dist = distance(_WorldSpaceCameraPos.xz, i.wp.xz);

                // üç katman: büyük salınım, orta dalga, ince kırışıklık (uzakta incesi söner → titreşim yok)
                float2 g = 0;
                g += noised(p / (_WaveScale * 2.7) + float2(t * .11, t * .05)).yz / (_WaveScale * 2.7) * .55;
                g += noised(mul(float2x2(.8, -.6, .6, .8), p) / _WaveScale + float2(-t * .17, t * .13)).yz / _WaveScale * .6;
                float fine = saturate(1 - dist / 220);
                g += noised(mul(float2x2(.6, .8, -.8, .6), p) / (_WaveScale * .28) + float2(t * .31, -t * .27)).yz / (_WaveScale * .28) * .3 * fine;
                float3 n = normalize(float3(-g.x * _WaveScale * _Choppy, 1, -g.y * _WaveScale * _Choppy));
                // uzakta normali düzleştir (tek piksele birçok dalga düşer)
                n = normalize(lerp(n, float3(0, 1, 0), saturate(dist / 900)));

                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float3 r = reflect(-v, n);
                float ndv = saturate(dot(n, v));
                float fres = (.02 + .98 * pow(1 - ndv, 5)) * .8;

                // gökyüzü: ufuk = sis rengi (şehir sise karışır), yukarı doğru gök mavisi
                float3 horizon = unity_FogColor.rgb;
                float3 sky = lerp(horizon * .9, _Zenith.rgb * .85, smoothstep(0, .55, r.y));

                // su rengi: dik bakınca derin, yatık bakınca biraz daha açık; ortam ışığı ile
                float3 body = lerp(_Deep.rgb, _Shallow.rgb, saturate(1 - ndv) * .6 + .15);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float sh = SHADOW_ATTENUATION(i);
                float diff = saturate(dot(n, L)) * .35 + .65;
                body *= diff * lerp(.55, 1, sh) * (_LightColor0.rgb * .5 + ShadeSH9(float4(n, 1)) * .8);

                float3 col = lerp(body, sky, fres);

                // güneş parıltısı (Blinn); gölgede söner
                float3 h = normalize(L + v);
                float spec = pow(saturate(dot(n, h)), _Gloss) * _Spec;
                spec += pow(saturate(dot(n, h)), _Gloss * .08) * .12;   // geniş hale
                col += _LightColor0.rgb * spec * sh * saturate(L.y * 4);

                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback "VertexLit"   // ShadowCaster: derinlik dokusunda su da olsun (ekran alanı gölgeleri)
}
