// GL ile 2B çizim (Painter: harita, mini harita, görev oku): köşe rengi, alfa karışımı, derinlik ve yüz ayıklama yok.
// Yerleşik Hidden/Internal-Colored'ın yerine; o shader 6000.6'da "her zaman dahil" listesine eklenince build bozuluyordu.
Shader "AsfaltSehir/GLColored"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; return o; }
            fixed4 frag (v2f i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
