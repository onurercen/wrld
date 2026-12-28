// JS'deki MeshPhongMaterial({flatShading, vertexColors, shininess:0}) karşılığı:
// doku * renk * köşe rengi, fiziksel ışık (CityLight.cginc), gölge alır/verir. _Rough < .4 (araba boyası, cam) karşıdaki binaları yansıtır.
Shader "AsfaltSehir/CityLit"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
        [HDR] _Emission ("Işıma", Color) = (0,0,0,0)
        _EmGain ("Işıma çarpanı", Range(0, 10)) = 1
        [Toggle] _EmTint ("Doygun köşe rengi ışımanın rengi olsun (neon)", Float) = 0
        _Rough ("Pürüz", Range(0, 1)) = 0.78
        _F0 ("Yansıtma (dik)", Range(0, 1)) = 0.04
        _Metal ("Metal", Range(0, 1)) = 0
        [Enum(Yok, 0, Mermer, 6, Ahsap, 7)] _Planar ("Düzlemsel yansıma (cilalı zemin)", Float) = 0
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
        #include "CityPlanar.cginc"
        sampler2D _MainTex;
        fixed4 _Color;
        float4 _Emission; float _EmGain, _EmTint, _Rough, _F0, _Metal, _Planar;
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 worldNormal; };
        void vert (inout appdata_full v) { InstVert(v); }
        void Fog (Input IN, CityOut o, inout fixed4 color) { CITY_FOG(IN, color) }
        void surf (Input IN, inout CityOut o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color * IN.color;
            float3 em = ToLin(_Emission.rgb), vc = IN.color.rgb;
            em = lerp(em, ToLin(vc) * max(em.r, max(em.g, em.b)) * .22, _EmTint * smoothstep(.4, .6, max(vc.r, max(vc.g, vc.b)) - min(vc.r, min(vc.g, vc.b))));   // lamba camı soluk kalır, neon kendi renginde yanar
            o.Emission = em * _EmGain * _CityUnl;
            float3 n = normalize(IN.worldNormal); float r = _Rough;
            UNITY_BRANCH if (_Planar > .5 && _PlanarPG.x > 0) { float4 S = _PlanarS[(uint)_Planar]; r = lerp(r, S.y, _PlanarPG.x); PlanarGround(IN.worldPos, n, r, S); }   // cilalı müze zemini; yansıma kapalıyken eski mat görünüş
            CityShade(o, IN.worldPos, n, c.rgb, r, _F0, _Metal, _Rough < .4);
        }
        ENDCG
    }
    Fallback "Diffuse"
}
