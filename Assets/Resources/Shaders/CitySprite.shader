// JS THREE.Sprite karşılığı: hep kameraya bakan, ışıksız, saydam dörtgen. Köşelerin hepsi merkezde durur;
// normal.xy = (genişlik, yükseklik), uv köşeyi seçer; görüş uzayında açılır.
Shader "AsfaltSehir/CitySprite"
{
    Properties { _MainTex ("Doku", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha   // alfa ayrı: yansıma dokusunda alfa "gök buradan görünmez" demektir
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CityLight.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                float3 vp = UnityObjectToViewPos(v.vertex.xyz);
                vp.xy += (v.uv - .5) * v.normal.xy;
                o.pos = mul(UNITY_MATRIX_P, float4(vp, 1));
                o.uv = v.uv;
                o.wp = mul(UNITY_MATRIX_I_V, float4(vp, 1)).xyz; return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                clip(c.a - .02);
                return CityFogged(i.wp, float4(ToLin(c.rgb) * _CityUnl, c.a));
            }
            ENDCG
        }
    }
}
