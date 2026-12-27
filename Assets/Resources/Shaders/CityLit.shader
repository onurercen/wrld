// JS'deki MeshPhongMaterial({flatShading, vertexColors, shininess:0}) karşılığı:
// doku * renk * köşe rengi, fiziksel ışık (CityLight.cginc), gölge alır/verir. _Rough < .4 (araba boyası, cam) karşıdaki binaları yansıtır.
Shader "AsfaltSehir/CityLit"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
        [HDR] _Emission ("Işıma", Color) = (0,0,0,0)
        _Rough ("Pürüz", Range(0, 1)) = 0.78
        _F0 ("Yansıtma (dik)", Range(0, 1)) = 0.04
        _Metal ("Metal", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf City vertex:vert fullforwardshadows addshadow finalcolor:Fog noambient novertexlights nofog nolightmap nodynlightmap nodirlightmap noshadowmask
        #pragma multi_compile_instancing
        #pragma instancing_options procedural:InstSetup
        #pragma target 4.5
        #include "CityLight.cginc"
        #include "CityInst.cginc"
        sampler2D _MainTex;
        fixed4 _Color;
        float4 _Emission; float _Rough, _F0, _Metal;
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 worldNormal; };
        void vert (inout appdata_full v) { InstVert(v); }
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }
        void surf (Input IN, inout CityOut o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color * IN.color;
            o.Emission = ToLin(_Emission.rgb) * _CityUnl;
            CityShade(o, IN.worldPos, normalize(IN.worldNormal), c.rgb, _Rough, _F0, _Metal, _Rough < .4);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
