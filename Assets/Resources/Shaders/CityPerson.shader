// İnsanlar, güvercinler (Unity'ye özel). Tek SkinnedMesh; renk köşe renginden, köşe alfası yüzey türü:
//   ≥ ,9 kumaş · ,7 örgü/yün · ,5 kot · ,3 deri/parlak (ayakkabı, çanta) · ,15 ten · 0 saç
// uv = çevre ve boy (metre): dokuma, örgü ve saç teli buradan (dünya konumundan değil, yürürken yüzmesin). uv2.x desen
//   (1 enine çizgi, 2 ekose, 3 ince dikey çizgi, 4 şişme mont dikişi), uv2.y = _Color ile boyanır mı (oyuncunun tişörtü).
Shader "AsfaltSehir/CityPerson"
{
    Properties { _Color ("Gömlek", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf City fullforwardshadows addshadow vertex:vert finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma target 3.0
        #include "CityLight.cginc"
        fixed4 _Color;
        struct Input { float4 color : COLOR; float4 tuv; float3 worldPos; float3 worldNormal; };
        void vert(inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.tuv = float4(v.texcoord.xy, v.texcoord1.xy); }
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }
        float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1), f.x), f.y);
        }
        void surf (Input IN, inout CityOut o)
        {
            float a = IN.color.a, pat = IN.tuv.z; float3 c = IN.color.rgb; c = lerp(c, c * _Color.rgb, IN.tuv.w); float2 t = IN.tuv.xy;
            float near = saturate(1.4 - distance(_WorldSpaceCameraPos, IN.worldPos) / 14); float rough = .86, f0 = .035;
            if (a > .4)
            {   // kumaş: iri kırışıklık + yakında dokuma
                float fold = vnoise(float2(t.x * 9 + t.y * 3, t.y * 11)); c *= .91 + .15 * fold;
                if (pat > .5 && pat < 1.5) c *= lerp(1, .42, step(.5, frac(t.y * 14)));
                else if (pat > 1.5 && pat < 2.5) c *= lerp(1, .62, step(.6, frac(t.y * 9))) * lerp(1, .62, step(.6, frac(t.x * 9)));
                else if (pat > 2.5 && pat < 3.5) c *= 1 + .5 * step(.9, frac(t.x * 34)) * near;
                else if (pat > 3.5) c *= .62 + .38 * smoothstep(0, .3, sin(frac(t.y * 9) * 3.1416));
                if (a < .6) { c *= .9 + .28 * vnoise(t * float2(6, 4) + 9); c = lerp(c, c * (.75 + .5 * frac((t.x + t.y) * 230)), near * .5); }
                else if (a < .8) c *= lerp(1, .8 + .3 * abs(sin(t.x * 420)) * (.6 + .4 * abs(sin(t.y * 300))), near);
                else c *= lerp(1, .93 + .14 * hash12(floor(t * 420)), near);
            }
            else if (a > .22) { rough = .38; f0 = .045; c *= .85 + .3 * vnoise(t * 30); }
            else if (a > .08) { rough = .52; f0 = .032; c *= .95 + .1 * vnoise(t * 26); }
            else { rough = .55; f0 = .045; c *= .72 + .5 * vnoise(float2(t.x * 190, t.y * 9)); }
            CityShade(o, IN.worldPos, normalize(IN.worldNormal), c, rough, f0, 0, false);
            if (a > .08 && a < .22) o.Emission += o.Albedo * float3(.5, .16, .09) * _AmbCube[2].rgb * .12;   // ten altı saçılma
        }
        ENDCG
    }
    Fallback "Diffuse"
}
