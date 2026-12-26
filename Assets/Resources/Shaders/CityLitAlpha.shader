// CityLit'in yarı saydam hali: JS'deki transparent/opacity'li MeshPhongMaterial (cam, su, gölgelik).
Shader "AsfaltSehir/CityLitAlpha"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        ZWrite Off
        CGPROGRAM
        #pragma surface surf City alpha:fade finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma target 3.0
        #include "CityLight.cginc"
        sampler2D _MainTex;
        fixed4 _Color;
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 worldNormal; };
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }
        void surf (Input IN, inout CityOut o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color * IN.color;
            CityShade(o, IN.worldPos, normalize(IN.worldNormal), c.rgb, .12, .04, 0, false);
            float fr = pow(1 - saturate(dot(normalize(_WorldSpaceCameraPos - IN.worldPos), normalize(IN.worldNormal))), 5);
            o.Alpha = lerp(_Color.a, 1, fr * .6);
        }
        ENDCG
    }
    Fallback "Transparent/Diffuse"
}
