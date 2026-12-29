// Hacimsel ışık (Volumetric.cs). 0 ışın yürütme (düşük çözünürlük; rgb saçılan ışık, a derinlik), 1 gürültü deseninin tam periyodunda, derinliğe duyarlı bulanıklık.
// Saçılan ışık = pus yoğunluğu × ışığın o noktadaki şiddeti × yön dağılımı; gölgedeki nokta saçmaz. Büyütme ve ekleme CityPost geçiş 5'te.
Shader "Hidden/AsfaltSehir/CityVol"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "CityLight.cginc"
        #pragma target 3.5
        sampler2D _MainTex; float4 _MainTex_TexelSize; UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _VolP;     // x: pus (1/m), y: yere yatan sis (1/m), z: güneşin yürüdüğü uzaklık, w: ışık başına adım
            float4 _VolRay, _VolSun, _VolN, _VolLampC, _VolSpotC; float4x4 _VolCam;
            float4 _VolLampP[16], _VolSpotP[8], _VolSpotD[8];   // w: yuvanın açılma payı
            float Den(float y) { return _VolP.x * exp(-max(y, 0) * .022) + _VolP.y * exp(-max(y + 2, 0) * .11); }
            float HG(float c, float g) { float k = 1 + g * g - 2 * g * c; return (1 - g * g) / (k * sqrt(k)); }   // eşyönlü saçılmaya oranla
            // ışıktan noktaya giden yol bir binanın içinden geçiyor mu
            float Open(float3 a, float3 b) { float s = 1; for (int k = 1; k < 3; k++) { float3 p = lerp(a, b, k / 3.0); s *= saturate((p.y - tex2Dlod(_GIH, float4(GIuv(p.xz), 0, 0)).r) * 2 + 1); } return s; }
            float4 frag (v2f i) : SV_Target
            {
                float z = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(i.uv, 0, 0)));
                float3 o = _WorldSpaceCameraPos, d = mul((float3x3)_VolCam, float3((i.uv * 2 - 1) * _VolRay.xy, -1)); float k = length(d), L = z * k; d /= k;
                float2 q = fmod(floor(i.pos.xy), 4); float j = (fmod(q.x * 4 + q.y * 7 + fmod(q.y, 2) * 2, 16) + .5) / 16;   // 4×4 desen: 1. geçiş tam periyodunu düzler
                float3 sum = 0;
                int ns = (int)_VolN.x;
                UNITY_BRANCH if (ns > 0)
                {   // güneş: adımlar yakında sık
                    float T = min(L, _VolP.z), a = 0; float c = dot(d, _CitySunDir.xyz), ph = lerp(.7, HG(c, .55), .5); float acc = 0;
                    UNITY_LOOP for (int s = 0; s < ns; s++)
                    {
                        float b = (s + 1.0) / ns; b = T * b * (b * .6 + .4); float dt = b - a; float3 p = o + d * (a + dt * j); a = b;
                        float2 uv = GIuv(p.xz); float2 h = tex2Dlod(_GIS, float4(uv, 0, 0)).rg; float soft = .35 + h.y * .012;
                        acc += Den(p.y) * dt * (lerp(1, smoothstep(-soft, soft, p.y - h.x), GIin(uv)) - .8);   // hava perspektifi (CityHaze) güneşi gölgesiz saydı: burada yalnız fark, gölgeli hava eksi
                    }
                    float2 cp = (o + d * T * .5).xz + _CitySunDir.xz / max(_CitySunDir.y, .12) * 1500 + _CloudP.xy;
                    acc *= 1 - _CloudP.w * smoothstep(_CloudP.z, _CloudP.z + .16, tex2Dlod(_CloudCov, float4(cp / 9000, 0, 2)).r);
                    sum += _VolSun.rgb * acc * ph * .25;
                }
                int nk = (int)_VolP.w;
                UNITY_LOOP for (int l = 0; l < (int)_VolN.y; l++)
                {   // sokak lambası: menzil küresiyle kesişen parça, ışığa göre eşit açılı adımlar
                    float3 P = _VolLampP[l].xyz, e = P - o; float tc = dot(e, d), h2 = max(dot(e, e) - tc * tc, 0); if (h2 > 288) continue;
                    float hw = sqrt(289 - h2), t0 = max(tc - hw, 0), t1 = min(tc + hw, L); if (t1 <= t0) continue;
                    float D = sqrt(h2) + .25, a0 = atan((t0 - tc) / D), a1 = atan((t1 - tc) / D); float acc = 0;
                    UNITY_LOOP for (int s = 0; s < nk; s++)
                    {
                        float x = D * tan(lerp(a0, a1, (s + j) / nk)); float3 p = o + d * (tc + x), m = p - P; float r2 = dot(m, m), r = sqrt(r2 + 1e-4);
                        float cone = .04 + .96 * smoothstep(.42, .86, -m.y / r);   // ışık aşağı vurur, camın kendisi çevreye az saçar
                        acc += Den(p.y) * CityFall(r2 / 289) * cone * (D * D + x * x) / D * lerp(.8, HG(dot(d, -m) / r, .4), .5);
                    }
                    sum += _VolLampC.rgb * acc * (a1 - a0) / nk * .25 * _VolLampP[l].w * Open(P - float3(0, 1.5, 0), o + d * clamp(tc, t0, t1));
                }
                UNITY_LOOP for (int c0 = 0; c0 < (int)_VolN.z; c0++)
                {   // far
                    float3 P = _VolSpotP[c0].xyz, F = _VolSpotD[c0].xyz, e = P - o; float tc = dot(e, d), h2 = max(dot(e, e) - tc * tc, 0); if (h2 > 2024) continue;
                    float hw = sqrt(2025 - h2), t0 = max(tc - hw, 0), t1 = min(tc + hw, L); if (t1 <= t0) continue;
                    float D = sqrt(h2) + .6, a0 = atan((t0 - tc) / D), a1 = atan((t1 - tc) / D); float acc = 0;
                    UNITY_LOOP for (int s = 0; s < nk * 2; s++)
                    {
                        float x = D * tan(lerp(a0, a1, (s + j) / (nk * 2))); float3 p = o + d * (tc + x), m = p - P; float r2 = dot(m, m), r = sqrt(r2 + 1e-4), cs = dot(m, F) / r; if (cs < .86) continue;
                        float up = m.y / r; float cone = smoothstep(.86, .985, cs) * (1 - smoothstep(-.02, .14, up) * .75);   // kısa far: ufkun üstü söner
                        acc += Den(p.y) * CityFall(r2 / 2025) * cone * (D * D + x * x) / D * lerp(.7, HG(dot(d, -m) / r, .45), .3) * Open(P, p);
                    }
                    sum += _VolSpotC.rgb * acc * (a1 - a0) / (nk * 2) * .25 * _VolSpotP[c0].w;
                }
                return float4(min(sum, 4), min(z, 6e4));
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag (v2f i) : SV_Target
            {
                float z = tex2Dlod(_MainTex, float4(i.uv, 0, 0)).a; float3 s = 0; float w = 0; float2 t = _MainTex_TexelSize.xy;
                for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) { float4 c = tex2Dlod(_MainTex, float4(i.uv + (float2(a, b) - 1.5) * t + t * .01, 0, 0)); float g = saturate(1.2 - abs(c.a - z) / (.08 * z + .3)) + 1e-3; s += c.rgb * g; w += g; }
                return float4(s / w, z);
            }
        ENDCG }
    }
    Fallback Off
}
