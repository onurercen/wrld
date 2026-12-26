// Güneş gölgesi toplama geçişi (Unity'nin yerleşik ScreenSpaceShadows'unun yerine; Atmosphere.cs takar). Uzaklığa göre yumuşayan yarı gölge
// (PCSS): engel yakınsa kenar keskin, bina tepesinden düşen gölge yumuşak. Üstüne kısa mesafeli temas gölgesi (derinlikte ışın yürütme).
Shader "Hidden/AsfaltSehir/CityShadow"
{
    Properties { _ShadowMapTexture ("", any) = "" {} }
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcollector
            #pragma target 4.5
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            Texture2D _ShadowMapTexture; SamplerComparisonState sampler_ShadowMapTexture; SamplerState sampler_point_clamp;
            float4 _CameraDepthTexture_TexelSize, _ShadowMapTexture_TexelSize; int _ShTaps;
            struct a2v { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 ray : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 ray : TEXCOORD1; };
            v2f vert (a2v v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.ray = v.ray; return o; }
            float Raw(float2 uv) { return SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(uv, 0, 0)); }
            // görüş uzayı: z ileri artı (yerleşik geçişin ışınlarıyla aynı)
            float3 VPos(float2 uv) { float2 s = (uv * 2 - 1) / float2(unity_CameraProjection._m00, unity_CameraProjection._m11); float z = LinearEyeDepth(Raw(uv)); return float3(s * z, z); }

            float4 frag (v2f i) : SV_Target
            {
                float raw = Raw(i.uv); float3 vp = i.ray * Linear01Depth(raw); if (vp.z > _ProjectionParams.z * .99) return 1;
                float3 wp = mul(unity_CameraToWorld, float4(vp, 1)).xyz;
                int c = 0;
                #if !defined(SHADOWS_SINGLE_CASCADE)
                    #if defined(SHADOWS_SPLIT_SPHERES)
                    float4 d2; [unroll] for (int k = 0; k < 4; k++) { float3 q = wp - unity_ShadowSplitSpheres[k].xyz; d2[k] = dot(q, q); }
                    float4 w = float4(d2 < unity_ShadowSplitSqRadii); w.yzw = saturate(w.yzw - w.xyz); if (dot(w, 1) < .5) return 1; c = (int)dot(w, float4(0, 1, 2, 3));
                    #else
                    float4 w = float4(vp.zzzz >= _LightSplitsNear) * float4(vp.zzzz < _LightSplitsFar); if (dot(w, 1) < .5) return 1; c = (int)dot(w, float4(0, 1, 2, 3));
                    #endif
                #endif
                float4x4 M = unity_WorldToShadow[c]; float3 sc = mul(M, float4(wp, 1)).xyz;
                // yüzey normali: komşu derinliklerden, kenarda yakın olan komşu
                float2 tx = _CameraDepthTexture_TexelSize.xy; float3 p0 = VPos(i.uv), l = VPos(i.uv - float2(tx.x, 0)), r = VPos(i.uv + float2(tx.x, 0)), b = VPos(i.uv - float2(0, tx.y)), t = VPos(i.uv + float2(0, tx.y));
                float3 dx = abs(l.z - p0.z) < abs(r.z - p0.z) ? p0 - l : r - p0, dy = abs(b.z - p0.z) < abs(t.z - p0.z) ? p0 - b : t - p0;
                float3 N = normalize(cross(dy, dx)); if (dot(N, p0) > 0) N = -N; N = mul((float3x3)unity_CameraToWorld, N);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                // ışık eksenleri ve metre başına ölçek doğrudan matristen: kademe ne olursa olsun yarı gölge metre cinsinden doğru
                float sx = length(M[0].xyz), sy = length(M[1].xyz); float3 X = M[0].xyz / sx, Y = M[1].xyz / sy; float zl = dot(M[2].xyz, L);
                float nl = max(dot(N, L), .12), tw = _ShadowMapTexture_TexelSize.x / sx; float2 pl = -float2(dot(N, X), dot(N, Y)) / nl; pl *= min(1, 3 / max(length(pl), .001));
                float ig = frac(52.9829189 * frac(dot(i.pos.xy, float2(.06711056, .00583715)))) * 6.2831853, bias = (.02 + tw * .6) * zl;
                #if defined(UNITY_REVERSED_Z)
                #define CLOSER(m, z) ((m) > (z))
                #else
                #define CLOSER(m, z) ((m) < (z))
                #endif
                if (_ShTaps == 0) return lerp(_LightShadowData.r, 1, _ShadowMapTexture.SampleCmpLevelZero(sampler_ShadowMapTexture, sc.xy, sc.z + bias));
                // 1) engel ara
                float R = min(1.1, 90 * tw), bl = 0, bn = 0; int NB = 10;
                for (int a = 0; a < NB; a++)
                {
                    float rr = sqrt((a + .5) / NB) * R, th = a * 2.3999632 + ig; float2 o = float2(cos(th), sin(th)) * rr;
                    float z = sc.z + dot(o, pl) * zl + bias * (1 + rr * 2), m = _ShadowMapTexture.SampleLevel(sampler_point_clamp, sc.xy + o * float2(sx, sy), 0).r;
                    if (CLOSER(m, z)) { bl += abs(m - z); bn++; }
                }
                float s = 1;
                if (bn > 0)
                {
                    // 2) güneş diski + ince pus: 10 m yukarıdaki kenar ≈ 28 cm yarı gölge
                    float dist = bl / bn / abs(zl), pr = clamp(dist * .014, tw * 1.1, R); s = 0;
                    for (int a2 = 0; a2 < _ShTaps; a2++)
                    {
                        float rr = sqrt((a2 + .5) / _ShTaps) * pr, th = a2 * 2.3999632 + ig; float2 o = float2(cos(th), sin(th)) * rr;
                        s += _ShadowMapTexture.SampleCmpLevelZero(sampler_ShadowMapTexture, sc.xy + o * float2(sx, sy), sc.z + dot(o, pl) * zl + bias * (1 + rr * 2));
                    }
                    s /= _ShTaps;
                }
                // 3) temas gölgesi: gölge haritasının çözemediği küçük boşluklar (teker altı, bordür, söve dibi)
                if (s > .01 && vp.z < 45 && dot(N, L) > .05)
                {
                    float len = .22 + vp.z * .012; float3 vl = mul((float3x3)unity_WorldToCamera, L), v0 = p0 + mul((float3x3)unity_WorldToCamera, N) * (.018 + vp.z * .0035); float j = ig / 6.2831853, oc = 0;
                    for (int k2 = 0; k2 < 9; k2++)
                    {
                        float3 q = v0 + vl * len * ((k2 + j) / 9); float2 u = q.xy / q.z * float2(unity_CameraProjection._m00, unity_CameraProjection._m11) * .5 + .5;
                        float dz = q.z - LinearEyeDepth(Raw(u)); if (dz > .014 + vp.z * .0035 && dz < .18 + vp.z * .01) { oc = 1 - .5 * (k2 / 9.); break; }
                    }
                    s *= 1 - oc * .75 * saturate((45 - vp.z) / 15);
                }
                return lerp(_LightShadowData.r, 1, s);
            }
            ENDCG
        }
    }
    Fallback Off
}
