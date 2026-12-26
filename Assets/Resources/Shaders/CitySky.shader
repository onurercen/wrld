// Gökyüzü (Unity'ye özel; JS'de düz scene.background rengi + sunDisc/moonDisc küreleri + yıldız noktaları idi).
// Fiziksel gök: Rayleigh/Mie saçılması ve hacimsel bulut kubbesi hazır tablolardan (CityAtmo, Atmosphere.cs) okunur; burada güneş diski,
// ay ve yıldızlar eklenir. _SunDir: güneşin Unity dünya yönü (gece ufkun altında; ay = -_SunDir). Çıktı doğrusal HDR (CityPost pozlar).
Shader "AsfaltSehir/CitySky"
{
    Properties
    {
        _SunCol ("Güneş", Color) = (1, 0.96, 0.86, 1)
        _SunDir ("Güneş yönü", Vector) = (0.3, 0.7, 0.5, 0)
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
            #include "CityLight.cginc"
            float4 _SunCol, _SunDir; float _Stars, _Moon;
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

            float4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir), L = normalize(_SunDir.xyz);
                float3 col = SkyClear(d, 0); float4 cl = d.y > .005 ? CloudAt(d, 0) : float4(0, 0, 0, 1);
                float sd = dot(d, L), up = smoothstep(-.03, .02, L.y);
                float r2 = saturate((sd - .999945) / .000055);                      // 0,6° disk, kenarı kararmış (limb darkening)
                col += _SunCol.rgb * (smoothstep(0, .12, r2) * (.45 + .55 * sqrt(r2)) * 28 + .35 * pow(saturate(sd), 2500)) * up;
                col += _Stars * stars(d) * smoothstep(0, .25, d.y) * float3(.95, .97, 1) * .1;
                // ay: güneşin tam karşısı, lekeli disk + soluk hale
                float md = dot(d, -L), mUp = _Moon * smoothstep(-.05, .05, -L.y);
                float2 mp = float2(dot(d, normalize(cross(-L, float3(0, 1, 0)))), d.y) * 260;
                float spots = .72 + .28 * smoothstep(.25, .7, hash12(floor(mp)) * .3 + .5 * sin(mp.x * 1.7 + 1) * cos(mp.y * 1.3) + .4);
                col += float3(.75, .82, 1) * (.012 * pow(saturate(md), 90) + .5 * smoothstep(.99994, .99996, md) * spots) * mUp;
                col = lerp(col, col * cl.a + cl.rgb, 1);
                float3 hz = SkyClear(normalize(float3(d.x, .02, d.z)), 1.5);
                return float4(lerp(col, hz, smoothstep(.012, -.01, d.y)), 1);        // ufuk altı: pus
            }
            ENDCG
        }
    }
    Fallback Off
}
