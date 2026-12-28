// Parlama zinciri (Bloom.cs). 0 süzme + ilk küçültme, 1 küçültme, 2 büyütme (toplamalı). Ekrana CityPost'un son geçişi ekler: ayrı tam ekran geçişi yoktur.
// Eşik pozlanmış değerde ölçülür (renk × _CityExp): gece kamera açıldıkça eşik kaymaz. 1 ≈ tam aydınlık beyaz yüzey; ışık kaynakları bunun üstündedir (Emissive.cs).
Shader "Hidden/AsfaltSehir/CityBloom"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #pragma target 3.5
        sampler2D _MainTex; float4 _MainTex_TexelSize;
        float _CityExp;
        float4 _BlP;    // x: eşik, y: diz (yumuşak geçişin yarı genişliği), z: eşik altının payı, w: tavan
        float _BlTap;   // örnek aralığı: ilk adım çeyrek çözünürlüğe iniyorsa 2
        float _BlUp;    // bir alt kademenin payı (yayılma)
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
        float Max3(float3 c) { return max(c.r, max(c.g, c.b)); }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 P(float2 uv)
            {   // tavan rengi bozmaz: güneş ve tek piksellik patlamalar bütün ekranı yıkamasın
                float3 c = min(max(tex2D(_MainTex, uv).rgb, 0), 1000); float e = Max3(c) * _CityExp; c *= min(1, _BlP.w / max(e, 1e-4)); e = min(e, _BlP.w);
                float s = clamp(e - _BlP.x + _BlP.y, 0, 2 * _BlP.y); s = s * s / (4 * _BlP.y + 1e-4);
                return c * lerp(_BlP.z, 1, max(s, e - _BlP.x) / max(e, 1e-4));
            }
            // yalnız bu adımda parlaklığa göre ağırlık: uzak lamba piksel altına inince titremesin
            void Add(inout float3 s, inout float w, float3 c, float k) { k /= 1 + Max3(c) * _CityExp * .25; s += c * k; w += k; }
            float4 frag (v2f i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy * _BlTap, u = i.uv;
                float3 a = P(u + t * float2(-2, 2)), b = P(u + t * float2(0, 2)), c = P(u + t * float2(2, 2)), d = P(u + t * float2(-2, 0)), e = P(u), f = P(u + t * float2(2, 0)),
                    g = P(u + t * float2(-2, -2)), h = P(u + t * float2(0, -2)), j = P(u + t * float2(2, -2)),
                    k = P(u + t * float2(-1, 1)), l = P(u + t * float2(1, 1)), m = P(u + t * float2(-1, -1)), n = P(u + t * float2(1, -1));
                float3 s = 0; float w = 0;
                Add(s, w, (k + l + m + n) * .25, .5); Add(s, w, (a + b + d + e) * .25, .125); Add(s, w, (b + c + e + f) * .25, .125); Add(s, w, (d + e + g + h) * .25, .125); Add(s, w, (e + f + h + j) * .25, .125);
                return float4(s / w, 1);
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #define S(x, y) tex2D(_MainTex, i.uv + _MainTex_TexelSize.xy * float2(x, y)).rgb
            float4 frag (v2f i) : SV_Target
            {   // 13 örnek: kutu süzgecinin kare izini ve titremesini bırakmaz
                float3 c = S(0, 0) * .125 + (S(-1, 1) + S(1, 1) + S(-1, -1) + S(1, -1)) * .125 + (S(0, 2) + S(-2, 0) + S(2, 0) + S(0, -2)) * .0625 + (S(-2, 2) + S(2, 2) + S(-2, -2) + S(2, -2)) * .03125;
                return float4(c, 1);
            }
        ENDCG }
        Pass { Blend One One CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #define S(x, y) tex2D(_MainTex, i.uv + _MainTex_TexelSize.xy * float2(x, y)).rgb
            float4 frag (v2f i) : SV_Target
            {   // 3×3 çadır
                float3 c = S(0, 0) * 4 + (S(0, 1) + S(-1, 0) + S(1, 0) + S(0, -1)) * 2 + S(-1, 1) + S(1, 1) + S(-1, -1) + S(1, -1);
                return float4(c * (_BlUp / 16), 1);
            }
        ENDCG }
    }
    Fallback Off
}
