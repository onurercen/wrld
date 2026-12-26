// JS'deki MeshBasicMaterial karşılığı: ışıktan etkilenmez (tabelalar, ekranlar, ışıklar). doku * renk * köşe rengi, sisli.
Shader "AsfaltSehir/CityUnlit"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CityLight.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 wp : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.color = v.color * _Color;
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; return o;
            }
            float4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color; c.a = 1;
                return CityFogged(i.wp, float4(ToLin(c.rgb) * _CityUnl, 1));
            }
            ENDCG
        }
    }
}
