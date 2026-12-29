// Kamera sonrası geçişler (Atmosphere.cs). 0 ekran uzayı kovuk karartması (yarım çözünürlük; ışıklandırmadan ÖNCE çalışır, yalnız dolaylı ışığı kısar),
// 1 kenar korumalı bulanıklık, 2 gölge yumuşatma, 3-4 eski parlama zinciri (Bloom.On = false; yenisi CityBloom.shader), 5 pozlama + film eğrisi (AgX) + renk düzeni + ince gren.
Shader "Hidden/AsfaltSehir/CityPost"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #pragma target 3.5
        sampler2D _MainTex, _Bloom; float4 _MainTex_TexelSize; UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture); float4 _CameraDepthTexture_TexelSize;
        float _CityExp, _BloomK, _BloomA; float4 _Grade, _GrA, _GrB; float2 _Dir;
        sampler2D _Vol; float4 _VolTx;   // hacimsel ışık (CityVol): rgb, a derinlik; _VolTx.x 0 ise yok
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
        float Eye(float2 uv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0))); }
        float3 VPos(float2 uv) { float2 s = (uv * 2 - 1) / float2(unity_CameraProjection._m00, unity_CameraProjection._m11); float z = Eye(uv); return float3(s * z, z); }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {
                float2 tx = _CameraDepthTexture_TexelSize.xy; float3 p = VPos(i.uv); if (p.z > 160) return 1;
                float3 l = VPos(i.uv - float2(tx.x, 0)), r = VPos(i.uv + float2(tx.x, 0)), b = VPos(i.uv - float2(0, tx.y)), t = VPos(i.uv + float2(0, tx.y));
                float3 dx = abs(l.z - p.z) < abs(r.z - p.z) ? p - l : r - p, dy = abs(b.z - p.z) < abs(t.z - p.z) ? p - b : t - p; float3 N = normalize(cross(dy, dx)); if (dot(N, p) > 0) N = -N;
                float ig = frac(52.9829189 * frac(dot(floor(i.pos.xy), float2(.06711056, .00583715)))); float occ = 0;
                float R = 1.5, pr = min(R * unity_CameraProjection._m11 * .5 / p.z, .22);        // 1,5 m yarıçap
                for (int a = 0; a < 4; a++)
                {
                    float th = (a + ig) * 1.5707963; float2 d = float2(cos(th) / (_ScreenParams.x / _ScreenParams.y), sin(th)); float top = .12;
                    for (int k = 0; k < 5; k++)
                    {
                        float s = (k + frac(ig * 7.3 + a * .37) * .8 + .25) / 5; float3 q = VPos(i.uv + d * pr * s * s) - p; float L = length(q);
                        float c = dot(q, N) / max(L, .001); c = lerp(c, 0, saturate(L / R - .3)); if (c > top) { occ += (c - top) ; top = c; }
                    }
                }
                return saturate(1 - occ / 4 * 1.25) ;
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {
                float z = Eye(i.uv), w = 0, s = 0;
                for (int k = -3; k <= 3; k++) { float2 u = i.uv + _Dir * k; float g = exp(-k * k * .16) * saturate(1 - abs(Eye(u) - z) / (.02 * z + .05)) + 1e-4; s += tex2Dlod(_MainTex, float4(u, 0, 0)).r * g; w += g; }
                return s / w;
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {   // 4×4 kare gürültü deseninin tam periyodu: gölge kenarındaki serpinti düzleşir, derinlik kenarı korunur
                float z = Eye(i.uv), w = 0, s = 0; float2 tx = _MainTex_TexelSize.xy;
                for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) { float2 u = i.uv + (float2(a, b) - 1.5) * tx; float g = saturate(1 - abs(Eye(u) - z) / (.012 * z + .03)) + 1e-4; s += tex2Dlod(_MainTex, float4(u, 0, 0)).r * g; w += g; }
                return s / w;
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {
                float4 o = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1); float3 s = 0; float w = 0; float3 c;
                #define T(u) c = min(tex2D(_MainTex, u).rgb, 60); { float k = 1 / (1 + max(c.r, max(c.g, c.b)) * _CityExp * .5); s += c * k; w += k; }
                T(i.uv + o.xy) T(i.uv + o.zy) T(i.uv + o.xw) T(i.uv + o.zw) T(i.uv)
                return float4(s / w, 1);
            }
        ENDCG }
        Pass { Blend One One CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target { float4 o = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1); return (tex2D(_MainTex, i.uv + o.xy) + tex2D(_MainTex, i.uv + o.zy) + tex2D(_MainTex, i.uv + o.xw) + tex2D(_MainTex, i.uv + o.zw)) * .25; }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float3 AgX(float3 c)
            {
                c = float3(dot(c, float3(.842479062, .0784336, .0792237451)), dot(c, float3(.0423282422, .878468636, .0791661274)), dot(c, float3(.0423756549, .0784336, .879142974)));
                c = saturate((log2(max(c, 1e-10)) + 12.47393) / 16.5); float3 x2 = c * c, x4 = x2 * x2;
                return 15.5 * x4 * x2 - 40.14 * x4 * c + 31.96 * x4 - 6.868 * x2 * c + .4298 * x2 + .1191 * c - .00232;
            }
            float3 AgXOut(float3 c) { return float3(dot(c, float3(1.19687900512, -.0980208811, -.0990297441)), dot(c, float3(-.0528968518, 1.15190312990, -.0989611768)), dot(c, float3(-.0529716355, -.0980434501, 1.15107367264))); }
            // düşük çözünürlüklü saçılmayı büyütür: komşu dört örnekten derinliği bu piksele yakın olanlar sayılır, bina kenarından ışık taşmaz
            float3 Vol(float2 uv)
            {
                float z = Eye(uv); float2 p = uv * _VolTx.zw - .5, b = floor(p), k = p - b; float3 s = 0; float w = 0;
                for (int n = 0; n < 4; n++) { float2 e = float2(n & 1, n >> 1); float4 c = tex2Dlod(_Vol, float4((b + e + .5) * _VolTx.xy, 0, 0)); float2 m = lerp(1 - k, k, e); float g = (m.x * m.y + .001) * (saturate(1.2 - abs(c.a - z) / (.08 * z + .3)) + 1e-3); s += c.rgb * g; w += g; }
                return s / w;
            }
            // sinema renk düzeni (Grading.cs): _GrA x karanlık ayrıntı, y S eğrisi, z beyaz omuzu; _GrB x canlılık, y soğuk gölge, z sıcak ışık
            float3 Look(float3 c)
            {
                const float3 LM = float3(.2126, .7152, .0722); c = max(c, 0); float y = dot(c, LM), v = min(y, 1), u = 1 - v, u2 = u * u;
                v += _GrA.x * v * u2 * u2 * 2;                                   // siyah siyah kalır, hemen üstü açılır
                v = lerp(v, v * v * (3 - 2 * v), _GrA.y * smoothstep(0, .35, v));  // eğri karanlıkta devreye girmez: ayrıntı ezilmez
                float t = saturate((v - .7) / .3); v -= _GrA.z * t * t * .1;
                c *= v / max(y, 1e-4); float mx = max(c.r, max(c.g, c.b)); c = lerp(c, v, saturate((mx - 1) / max(mx - v, 1e-4)));   // kanal taşarsa renk değil doygunluk azalır
                float sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b)); c = lerp(v, c, 1 + _GrB.x * (1 - saturate(sat * 1.5)));
                float sh = 1 - smoothstep(0, .5, v), hi = smoothstep(.45, 1, v); return c * (1 + float3(-.6, .02, 1.6) * _GrB.y * sh + float3(1, .02, -1.6) * _GrB.z * hi);
            }
            float4 f (v2f i) : SV_Target
            {
                float3 c = max(tex2D(_MainTex, i.uv).rgb, 0); c = c * _BloomA + tex2D(_Bloom, i.uv).rgb * _BloomK;
                // eksi pay: gölgede kalan havanın saçmadığı güneş; rengi kaydırmadan yalnız parlaklığı kısar
                UNITY_BRANCH if (_VolTx.x > 0) { float3 v = Vol(i.uv); float lv = dot(v, float3(.2126, .7152, .0722)); c = lv < 0 ? c * max(.8, 1 + lv / max(dot(c, float3(.2126, .7152, .0722)), 1e-5)) : c + max(v, 0); } c *= _CityExp;
                float2 q = (i.uv - .5) * float2(_ScreenParams.x / _ScreenParams.y, 1); c *= 1 - .16 * saturate(dot(q, q) * 1.1);   // mercek kenarı
                c = AgX(c); float l = dot(c, float3(.2126, .7152, .0722)); c = pow(max(c, 0), _Grade.x); c = l * 0 + lerp(dot(c, float3(.2126, .7152, .0722)), c, _Grade.y);
                c = AgXOut(c); c *= lerp(float3(1, 1, 1), float3(1 + _Grade.z, 1, 1 - _Grade.z), saturate(l * 1.4 - .2)); c += float3(-.004, 0, .008) * _Grade.w * (1 - saturate(l * 2));
                UNITY_BRANCH if (_GrA.w > 0) c = Look(c);
                float n = frac(sin(dot(i.pos.xy + frac(_Time.y * 7) * 91, float2(12.9898, 78.233))) * 43758.5) - .5; return float4(c + n * .011, 1);
            }
        ENDCG }
        Pass { CGPROGRAM   // 6: yansıma dokusu aktarımı. Her ek ışık geçişi alfaya 1 ekler; 1'i aşan alfa bulanık yansımada göğün payını siler
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target { float4 c = tex2D(_MainTex, i.uv); c.a = saturate(c.a); return c; }
        ENDCG }
    }
    Fallback Off
}
