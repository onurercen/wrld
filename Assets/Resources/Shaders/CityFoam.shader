// Tekne köpüğü (Unity'ye özel): köşe alfası örtme oranıdır; dünyaya sabit gürültü bu orana göre eşiklenir → iz soldukça köpük parçalanıp incelir.
Shader "AsfaltSehir/CityFoam"
{
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha, Zero One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "CityLight.cginc"
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float3 wp : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.wp = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            float FoamH (float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float FoamN (float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(FoamH(i), FoamH(i + float2(1, 0)), f.x), lerp(FoamH(i + float2(0, 1)), FoamH(i + 1), f.x), f.y);
            }
            float4 frag (v2f i) : SV_Target
            {
                float2 p = i.wp.xz + 500; p += .35 * float2(FoamN(p * .9 + _Time.y * .3), FoamN(p.yx * .9 - _Time.y * .25));
                float n = FoamN(p * 1.7) * .42 + FoamN(p * 4.3) * .33 + FoamN(p * 10.7) * .25, a = saturate(i.color.a);
                n = lerp(n, .5, saturate(distance(_WorldSpaceCameraPos, i.wp) / 90 - .15));   // uzakta titremesin
                float cov = smoothstep(1 - a * 1.05, 1.22 - a * 1.05, n + .12);
                float3 c = ToLin(i.color.rgb) * (.75 + .5 * n) * _CityUnl; float3 f; float k = CityHaze(i.wp, f);
                return float4(lerp(c, f, k), cov * .9 + a * .12);
            }
            ENDCG
        }
    }
}
