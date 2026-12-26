// Dövme demir / çelik parmaklık (Unity'ye özel; FacGeo mesh'i): tek dörtgende düşey çubuklar, üst/alt lama; arası kesilir (clip).
// uv0 = (metre, metre (alttan), üst yükseklik, tip): 0 düz çubuk, 1 mızrak uçlu avlu parmaklığı, 2 süslü (halkalı) balkon demiri, 3 cam/dolu panel.
Shader "AsfaltSehir/CityRail"
{
    Properties { _Color ("Renk", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        CGPROGRAM
        #pragma surface surf City addshadow vertex:vert finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma target 3.0
        #include "CityLight.cginc"
        fixed4 _Color;
        struct Input { float4 q0; float4 color : COLOR; float3 worldPos; float3 worldNormal; };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }
        void vert (inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT(Input, o); o.q0 = v.texcoord; }
        void surf (Input IN, inout CityOut o)
        {
            float2 m = IN.q0.xy; float H = IN.q0.z, ty = IN.q0.w, fx = fwidth(m.x);
            float gap = ty > .5 && ty < 1.5 ? .13 : .115, bw = max(.018, fx * .9);
            float d = abs(frac(m.x / gap) - .5) * gap, k = 0; k = d < bw * .5 ? 1 : 0;
            if (fx > gap * .55) k = frac(dot(floor(m * 40), float2(.37, .71))) < .22 ? 1 : 0;       // çok uzakta seyrek örtü
            float top = H - .02;
            if (ty > .5 && ty < 1.5) { float tip = saturate((m.y - (H - .16)) / .16); if (m.y > H - .16) k = d < .024 * (1 - tip) + .004 ? 1 : 0; top = H - .2; }
            if (ty > 1.5 && ty < 2.5) { float2 c = float2((frac(m.x / (gap * 2)) - .5) * gap * 2, m.y - H * .55); float r = length(c); if (abs(r - gap * .82) < .013) k = 1; }
            if (ty > 2.5) k = 1;
            if (abs(m.y - top) < .022 || abs(m.y - .07) < .016) k = 1;
            clip(k - .5);
            CityShade(o, IN.worldPos, normalize(IN.worldNormal), IN.color.rgb * _Color.rgb * (.85 + .3 * frac(sin(floor(m.x / gap) * 12.9) * 43.7)), .5, .04, 0, false);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
