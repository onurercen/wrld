// JS THREE.Sprite karşılığı: hep kameraya bakan, ışıksız, saydam dörtgen. Köşelerin hepsi merkezde durur;
// normal.xy = (genişlik, yükseklik), uv köşeyi seçer; görüş uzayında açılır.
Shader "AsfaltSehir/CitySprite"
{
    Properties { _MainTex ("Doku", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert (appdata v)
            {
                v2f o;
                float3 vp = UnityObjectToViewPos(v.vertex.xyz);
                vp.xy += (v.uv - .5) * v.normal.xy;
                o.pos = mul(UNITY_MATRIX_P, float4(vp, 1));
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                clip(c.a - .02);
                UNITY_APPLY_FOG(i.fogCoord, c); return c;
            }
            ENDCG
        }
    }
}
