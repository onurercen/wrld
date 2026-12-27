// JS MeshBasicMaterial({transparent, depthWrite:false[, AdditiveBlending]}) karşılığı: dükkan önü halkası ve ışık sütunu.
// renk = köşe rengi * _Color (alfa dahil). _Add 1: toplamalı karışım (sis siyaha doğru söner), 0: normal saydamlık.
Shader "AsfaltSehir/CityGlow"
{
    Properties
    {
        _Color ("Renk", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Kaynak", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Hedef", Float) = 10
        _Add ("Toplamalı", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_Src] [_Dst], Zero One   // alfa ayrı: yansıma dokusunda alfa "gök buradan görünmez" demektir
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CityLight.cginc"
            fixed4 _Color; float _Add;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float3 wp : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color * _Color; o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            float4 frag (v2f i) : SV_Target
            {
                float4 c = i.color; c.rgb = ToLin(c.rgb) * _CityUnl; float3 f; float k = CityHaze(i.wp, f);
                if (_Add > .5) { c.rgb *= c.a * (1 - k); }
                else { c.rgb = lerp(c.rgb, f, k); }
                return c;
            }
            ENDCG
        }
    }
}
