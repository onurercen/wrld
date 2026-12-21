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
        Blend [_Src] [_Dst]
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color; float _Add;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; UNITY_FOG_COORDS(0) };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color * _Color; UNITY_TRANSFER_FOG(o, o.pos); return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = i.color;
                if (_Add > .5) { c.rgb *= c.a; UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0)); }
                else { UNITY_APPLY_FOG(i.fogCoord, c); }
                return c;
            }
            ENDCG
        }
    }
}
