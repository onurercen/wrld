// Atmosphere.cs'nin arka plan haritaları (ekrana çizilmez): 0 gök tablosu, 1 bulut kubbesi (karo karo), 2 bulut örtüsü gürültüsü (döşenir),
// 3 güneş gölgesinin yüksekliği, 4 göğün görünen payı, 5 karşı duvar/zeminden seken güneş, 6 bulutun 3B gürültüsü. 3-5 bina yükseklik haritasından (_GIH).
// Gök formülü Atmosphere.Sky (C#) ile birebir aynı olmalı: ortam ışığı ve pozlama oradan hesaplanır.
Shader "Hidden/AsfaltSehir/CityAtmo"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "CityLight.cginc"
        #pragma target 3.5
        float4 _AtSun;      // xyz güneş yönü (ufkun altında da), w: güneş gücü
        float4 _AtNight;    // rgb gece göğü, w: şehir ışığı kirliliği
        float4 _Tile;       // bulut karosu (uv ofset xy, boy zw)
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
        static const float3 BR = float3(5.8, 13.5, 33.1) * 1e-3, BO = float3(.65, 1.88, .085) * 1e-3; static const float BM = 9e-3, RG = 6360, RT = 6440;   // 1/km
        float3 Ext(float h) { return BR * exp(-h / 8) + BM * 1.1 * exp(-h / 1.2) + BO * max(0, 1 - abs(h - 25) / 15); }
        float Top(float r, float mu) { return -r * mu + sqrt(max(r * r * (mu * mu - 1) + RT * RT, 0)); }
        float3 Trans(float h, float mu)
        {
            float r = RG + h; if (mu < -.02 - sqrt(max(h, 0)) * .02) return 0;
            float L = Top(r, mu), d = L / 8; float3 od = 0;
            for (int i = 0; i < 8; i++) { float a = i / 8., b = (i + 1) / 8.; float t0 = a * a * L, t1 = b * b * L, t = (t0 + t1) * .5; float hh = max(sqrt(r * r + t * t + 2 * r * t * mu) - RG, 0); od += Ext(hh) * (t1 - t0); }
            return exp(-od);
        }
        float3 Sky(float3 d)
        {
            float3 S = _AtSun.xyz; float c = dot(d, S), pr = .0596831 * (1 + c * c), g = .76, pm = .0795775 * (1 - g * g) / pow(1 + g * g - 2 * g * c, 1.5);
            float mu = max(d.y, .012), r = RG + .2, L = Top(r, mu); float3 T = 1, sum = 0;
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16., b = (i + 1) / 16.; float t0 = a * a * L, t1 = b * b * L, t = (t0 + t1) * .5, dt = t1 - t0;
                float rr = sqrt(r * r + t * t + 2 * r * t * mu), h = rr - RG; float mus = (r * S.y + t * c) / rr;
                float3 e = Ext(h), st = exp(-e * dt), sr = BR * exp(-h / 8); float sm = BM * exp(-h / 1.2);
                float3 Li = Trans(h, mus) * (sr * pr + sm * pm) + Trans(h, max(mus, 0) + .12) * smoothstep(-.18, .12, mus) * (sr + sm) * .036;   // ikinci terim: çoklu saçılma
                sum += T * Li * (1 - st) / max(e, 1e-6); T *= st;
            }
            float3 n = _AtNight.rgb * (.6 + .5 * exp(-d.y * 3)) + float3(1, .62, .34) * _AtNight.w * exp(-max(d.y, 0) * 5.5);
            return sum * float3(1.04, .955, 1) * _AtSun.w * 3.14159 + n;
        }
        // ---- döşenebilir gürültü ----
        float2 h22(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
        float gn(float2 p, float P)
        {
            float2 i = floor(p), f = p - i, u = f * f * f * (f * (f * 6 - 15) + 10);
            #define G(o) dot(h22(fmod(i + o, P)) * 2 - 1, f - o)
            return lerp(lerp(G(float2(0, 0)), G(float2(1, 0)), u.x), lerp(G(float2(0, 1)), G(float2(1, 1)), u.x), u.y);
        }
        float wl(float2 p, float P) { float2 i = floor(p), f = p - i; float m = 1; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { float2 g = float2(a, b), o = h22(fmod(i + g + P, P)); m = min(m, length(g + o - f)); } return 1 - m; }
        // ---- bulut ----
        #define CB 1500.
        #define CT 2600.
        sampler3D _Cloud3; float _Slice;
        float Cloud(float3 p, bool fine)
        {
            float h = (p.y - CB) / (CT - CB); if (h < 0 || h > 1) return 0;
            float3 q = float3(p.x + _CloudP.x, p.y, p.z + _CloudP.y); float b = saturate((tex2Dlod(_CloudCov, float4(q.xz / 9000, 0, 3.5)).r - _CloudP.z + .035) / .2); if (b <= 0) return 0;
            float d = b * smoothstep(0, .1, h) * smoothstep(1, .25, h * lerp(1.7, .8, b));                 // düz taban, kümbet tepe
            d -= (1 - tex3Dlod(_Cloud3, float4(q / 1900, 0)).r) * .62; if (d <= 0) return 0;
            if (fine) d -= (1 - tex3Dlod(_Cloud3, float4(q / 520 + .3, 0)).r) * .2;                        // karnabahar kenar
            return saturate(d * 3.2);
        }
        float3 h33(float3 p) { p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6))); return frac(sin(p) * 43758.5453); }
        float w3(float3 p, float P) { float3 i = floor(p), f = p - i; float m = 1; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++) { float3 g = float3(a, b, c), v = g + h33(fmod(i + g + P, P)) - f; m = min(m, dot(v, v)); } return 1 - sqrt(m); }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target { float a = (i.uv.x - .5) * 6.2831853, e = i.uv.y * i.uv.y * 1.5707963; return float4(Sky(float3(sin(a) * cos(e), sin(e), cos(a) * cos(e))), 1); }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {
                float2 q = (_Tile.xy + i.uv * _Tile.zw) * 2 - 1; float r2 = dot(q, q); if (r2 > 1.02) return float4(0, 0, 0, 1);
                float3 d = float3(2 * q.x, 1 - r2, 2 * q.y) / (1 + r2); if (d.y < .004) return float4(0, 0, 0, 1);
                float R = 6.36e6, m = d.y; float t0 = -R * m + sqrt(R * R * m * m + 2 * R * CB + CB * CB), t1 = -R * m + sqrt(R * R * m * m + 2 * R * CT + CT * CT);
                t1 = min(t1, t0 + 7000); const int N = 56; float dt = (t1 - t0) / N; float j = frac(52.9829189 * frac(dot(floor(q * 512), float2(.06711056, .00583715))));
                float3 L = _CitySunDir.xyz; float c = dot(d, L), ph = lerp(.0795775 * (1 - .64) / pow(1.64 - 1.6 * c, 1.5), .0795775 * .84 / pow(1.16 + .8 * c, 1.5), .35) + .03;
                float3 sun = _CitySunCol.rgb * 3.14159, amb = (_AmbCube[2].rgb * .9 + _CitySunCol.rgb * saturate(L.y) * .06); float T = 1; float3 S = 0;
                for (int k = 0; k < N; k++)
                {
                    float t = t0 + (k + .3 + j * .4) * dt; float3 p = d * t; p.y = sqrt(p.x * p.x + p.z * p.z + (p.y + R) * (p.y + R)) - R;   // yer eğriliği
                    float den = Cloud(p, true); if (den < .003) continue;
                    float od = 0; for (int l = 1; l <= 5; l++) od += Cloud(p + L * (l * l * 26.), l < 3) * (l * 52. - 26);
                    float s = .02, h = saturate((p.y - CB) / (CT - CB));
                    float3 Ls = sun * (exp(-od * s) * ph + exp(-od * s * .22) * .034) * (1 - .55 * exp(-den * dt * s * 1.5)) * 1.25 + amb * (.45 + .55 * h);
                    float st = exp(-den * s * dt); S += T * Ls * (1 - st); T *= st; if (T < .01) break;
                }
                float hz = exp(-t0 / 26000) * smoothstep(.004, .09, d.y); return float4(S * hz, lerp(1, T, hz));   // uzak bulut pusun içinde erir
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {
                float2 u = i.uv; float r = 0, a = .5; for (int k = 0; k < 5; k++) { float P = 5 * pow(2, k); r += gn(u * P + .01, P) * a; a *= .52; }
                float w = wl(u * 9, 9) * .6 + wl(u * 18, 18) * .27 + wl(u * 36, 36) * .13, x = wl(u * 14, 14) * .55 + wl(u * 28, 28) * .3 + wl(u * 56, 56) * .15;
                return float4(saturate(.5 + r * .95 + (w - .55) * .18), saturate(w * 1.15), saturate(x * 1.15), 1);
            }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target
            {   // güneşe doğru yürü: bu yükseklikten aşağısı gölgede; y: engelin uzaklığı (yarı gölge genişliği)
                float2 S = _CitySunDir.xz; float l = max(length(S), .001); S /= l; float tn = _CitySunDir.y / l; float t = 1.2, mx = -50, md = 0;
                for (int k = 0; k < 72 && t < 330; k++)
                {
                    float h = tex2Dlod(_GIH, float4(i.uv + S * t * _GIo.z, 0, 0)).r - t * tn; if (h > mx) { mx = h; md = t; }
                    if (150 - t * tn < mx) break; t += max(1.2, t * .035);
                }
                return float4(mx, md, 0, 1);
            }
        ENDCG }
        CGINCLUDE
        static const float4 HZ = float4(1, 7, 16, 34);
        // 16 yön: v göğün payı, b seken güneş (karşı duvar + zemin), dört yükseklikte aynı anda
        void Gather(float2 uv, out float4 v, out float4 b)
        {
            float h0 = tex2Dlod(_GIH, float4(uv, 0, 0)).r; float4 z = max(HZ, h0 + .5), in_ = step(HZ, h0 - .5); v = 0; b = 0; float2 S = _CitySunDir.xz; float sy = saturate(_CitySunDir.y);
            for (int a = 0; a < 16; a++)
            {
                float an = (a + .5) * .3926991; float2 d = float2(cos(an), sin(an)); float t = 1.5; float4 hor = 0, open = 1; float g = 0, gw = 0; float prevS = tex2Dlod(_GIS, float4(uv, 0, 0)).r;
                for (int k = 0; k < 14; k++)
                {
                    float2 u = uv + d * t * _GIo.z; float h = tex2Dlod(_GIH, float4(u, 0, 0)).r; float4 e = h - z; hor = max(hor, e / t);
                    float4 hit = open * step(.5, e); b += hit * saturate(-dot(d, S)) * smoothstep(-2, 2, z - prevS) * .3 * saturate(1.15 - t / 140); open *= 1 - hit;
                    float s = tex2Dlod(_GIS, float4(u, 0, 0)).r; if (h < 1) { g += step(s, .6) * open.x / t; } gw += 1 / t; prevS = s; t *= 1.33;
                }
                v += 1 / (1 + hor * hor); b += sy * .2 * (g / gw) * exp(-z * .035);
            }
            v /= 16; b /= 16; v = lerp(v, min(v, .3), in_); b *= lerp(1, .5, in_);
        }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target { float4 v, b; Gather(i.uv, v, b); return v; }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target { float4 v, b; Gather(i.uv, v, b); return b; }
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f (v2f i) : SV_Target { float3 p = float3(i.uv, _Slice); return saturate((w3(p * 5, 5) * .58 + w3(p * 10, 10) * .28 + w3(p * 20, 20) * .14) * 1.25 - .05); }
        ENDCG }
    }
    Fallback Off
}
