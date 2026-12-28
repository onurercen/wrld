// Tabela yazısı (TextMesh): font dokusunun alfası * köşe rengi. Derinlik testli, tek yüzlü (arkadan ters görünmez), sisli.
Shader "AsfaltSehir/SignText"
{
    Properties { _MainTex ("Font", 2D) = "white" {} [Toggle] _Lit ("Gece aydınlatmalı", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha   // alfa ayrı: yansıma dokusunda alfa "gök buradan görünmez" demektir
        ZWrite Off
        Cull Back
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options procedural:InstSetup
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "CityLight.cginc"
            #include "CityInst.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float _Lit;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 wp : TEXCOORD1; };
            v2f vert (appdata v) {
                UNITY_SETUP_INSTANCE_ID(v); v2f o;
                #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
                CityVert q = InstFetch(v.uv.x); v.vertex = float4(q.p, 1); v.uv = q.u0; v.color = q.c;
                #endif
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.color = v.color; o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            float4 frag (v2f i) : SV_Target { fixed4 c = i.color; c.a *= tex2D(_MainTex, i.uv).a; return CityFogged(i.wp, float4(ToLin(c.rgb) * _CityUnl * (1 + _Lit * _EmL), c.a)); }
            ENDCG
        }
    }
}
