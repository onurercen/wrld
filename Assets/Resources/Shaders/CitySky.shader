// Gökyüzü (Unity'ye özel; JS'de düz scene.background rengi + sunDisc/moonDisc küreleri + yıldız noktaları idi).
// Ufukta sis rengi (DayNight gün saatine göre sky rengini sis rengine yazar), yukarı doğru _Zenith, güneş diski ve halesi,
// karşısında ay diski, gece yıldızlar. _SunDir: güneşin Unity dünya yönü (gece ufkun altında; ay = -_SunDir).
Shader "AsfaltSehir/CitySky"
{
    Properties
    {
        _Zenith ("Tepe", Color) = (0.36, 0.58, 0.82, 1)
        _SunCol ("Güneş", Color) = (1, 0.96, 0.86, 1)
        _SunDir ("Güneş yönü", Vector) = (0.3, 0.7, 0.5, 0)
        _SunSize ("Güneş boyu", Float) = 0.9994
        _Haze ("Hale", Float) = 0.35
        _Stars ("Yıldızlar", Range(0, 1)) = 0
        _Moon ("Ay", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Zenith, _SunCol; float4 _SunDir; float _SunSize, _Haze, _Stars, _Moon;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }

            // yıldızlar: yönü küp yüzüne izdüşür, hücre başına seyrek nokta (kutuplarda sıkışma yok)
            float stars(float3 d)
            {
                float3 a = abs(d); float2 uv = a.x > a.y && a.x > a.z ? d.yz / a.x + float2(0, 3 * sign(d.x)) : a.y > a.z ? d.xz / a.y + float2(7 * sign(d.y), 0) : d.xy / a.z + float2(13 * sign(d.z), 5);
                float2 g = uv * 140, c = floor(g), f = frac(g) - .5;
                float h = hash12(c);
                if (h < .965) return 0;
                float2 o = (float2(hash12(c + 7), hash12(c + 13)) - .5) * .6;
                float b = (h - .965) / .035;
                float tw = .75 + .25 * sin(_Time.y * (2 + 3 * hash12(c + 5)) + h * 40);   // hafif titreşim
                return smoothstep(.13, 0, length(f - o)) * (.35 + .65 * b * b) * tw;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 hor = unity_FogColor.rgb;
                float t = saturate(d.y);
                float3 col = lerp(hor, _Zenith.rgb, pow(t, .55));
                col += hor * .06 * exp(-t * 18);                                   // ufkun üstünde puslu bant
                float3 L = normalize(_SunDir.xyz);
                float up = smoothstep(-.12, .05, L.y);                             // güneş ufkun altına inince söner
                float sd = dot(d, L);
                col += _SunCol.rgb * _Haze * pow(saturate(sd), 12) * .5 * up;     // geniş hale
                col += _SunCol.rgb * .25 * pow(saturate(sd), 200) * up;           // yakın hale
                col = lerp(col, _SunCol.rgb * 1.6, smoothstep(_SunSize - .0004, _SunSize, sd) * up);
                // yıldızlar (ufka doğru sisle söner)
                col += _Stars * stars(d) * smoothstep(0, .25, d.y) * float3(.95, .97, 1);
                // ay: güneşin tam karşısı, küçük disk + soluk hale; üzerinde hafif lekeler
                float md = dot(d, -L);
                float mUp = _Moon * smoothstep(-.05, .05, -L.y);
                col += float3(.75, .82, 1) * .12 * pow(saturate(md), 60) * mUp;
                float disk = smoothstep(.99955, .99975, md);
                float2 mp = float2(dot(d, normalize(cross(-L, float3(0, 1, 0)))), d.y) * 900;
                float spots = .85 + .15 * hash12(floor(mp * .25));
                col = lerp(col, float3(.87, .91, 1) * spots, disk * mUp);
                col = lerp(col, hor, smoothstep(0, -.06, d.y));                    // ufuk altı
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
