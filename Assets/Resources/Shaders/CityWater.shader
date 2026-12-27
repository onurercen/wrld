// Thames suyu (Unity'ye özel; JS'de düz renkli MeshPhongMaterial idi).
// Doku kullanmaz: dünya x/z'de kayan 6 katman gradyan gürültüsünden dalga normali, Fresnel ile gökyüzü yansıması
// (ufukta sis rengi, yukarıda gök mavisi), güneş parıltısı (köprü/bina gölgesinde söner), derin/sığ renk karışımı, sis.
Shader "AsfaltSehir/CityWater"
{
    Properties
    {
        _Deep ("Derin renk", Color) = (0.215, 0.235, 0.185, 1)
        _Shallow ("Sığ renk", Color) = (0.335, 0.33, 0.25, 1)
        _WaveScale ("Dalga ölçeği (m)", Float) = 6
        _WaveSpeed ("Dalga hızı", Float) = 0.6
        _Flow ("Akıntı yönü (x,z m/sn)", Vector) = (0.35, 0, 0.12, 0)
        _Choppy ("Dalga sertliği", Range(0, 3)) = 1.6
        _Calm ("Düzlemsel yansımada dalga payı", Range(0, 1)) = 0.3
        _Spec ("Parıltı gücü", Float) = 1.4
        _Gloss ("Parıltı keskinliği", Float) = 700
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        LOD 200
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "CityLight.cginc"
            #include "CityPlanar.cginc"

            fixed4 _Deep, _Shallow;
            float _WaveScale, _WaveSpeed, _Choppy, _Calm, _Spec, _Gloss;
            float4 _Flow;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
                SHADOW_COORDS(2)
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                return o;
            }

            // gradyan gürültüsü + türevleri (dalga yüksekliğinin eğimi → normal)
            float2 hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return -1 + 2 * frac(sin(p) * 43758.5453);
            }
            float3 noised(float2 p)   // x: değer, yz: türev
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * f * (f * (f * 6 - 15) + 10);
                float2 du = 30 * f * f * (f * (f - 2) + 1);
                float2 ga = hash2(i), gb = hash2(i + float2(1, 0)), gc = hash2(i + float2(0, 1)), gd = hash2(i + float2(1, 1));
                float va = dot(ga, f), vb = dot(gb, f - float2(1, 0)), vc = dot(gc, f - float2(0, 1)), vd = dot(gd, f - float2(1, 1));
                float v = va + u.x * (vb - va) + u.y * (vc - va) + u.x * u.y * (va - vb - vc + vd);
                float2 d = ga + u.x * (gb - ga) + u.y * (gc - ga) + u.x * u.y * (ga - gb - gc + gd)
                         + du * (u.yx * (va - vb - vc + vd) + float2(vb, vc) - va);
                return float3(v, d);
            }

            float4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed; float2 p = i.wp.xz - _Flow.xz * _Time.y; float dist = distance(_WorldSpaceCameraPos, i.wp);
                // altı katman dalga: her biri kendi yönünde ve hızında (kısa dalga yavaş), öncekinin eğimiyle bükülür → tekrar etmez, tepeler sivri.
                // Piksele sığmayan katman eğimden çıkıp pürüze geçer: uzakta titremez, güneş yolu genişler.
                float px = dist * .0012 / max(.12, abs(_WorldSpaceCameraPos.y - i.wp.y) / dist), len = 11, amp = .055, lost = 0; float2 g = 0; float gust = .55 + .9 * saturate(noised(p / 38 + t * .05).x * .9 + .5);
                float ang = 0;
                UNITY_LOOP for (int k = 0; k < 6; k++)
                {
                    float2x2 M = float2x2(cos(ang), -sin(ang), sin(ang), cos(ang)); float2 u = mul(M, p + g * len * .35) * float2(1, .55) / len + float2(t * .55 / sqrt(len), ang);
                    float3 d = noised(u); float vis = saturate(1.6 - px * 2.2 / len), a = amp * (k > 1 ? gust : 1); float2 s2 = d.yz * float2(1, .55) * (1 - 1.1 * d.x);
                    g += mul(s2, M) * a * vis; lost += a * a * (1 - vis * vis) * .3; len *= .5; ang += k % 2 ? 1.1 : -.75; amp *= 1.04;
                }
                float chop = _Choppy * lerp(1, _Calm, _PlanarP.x);   // yaklaşık yansımada iri dalga eksik ayrıntıyı örtüyordu; gerçek yansıma daha durgun suda okunur
                g *= chop; lost *= chop * chop; float3 n = normalize(float3(-g.x, 1, -g.y));
                float3 v = normalize(_WorldSpaceCameraPos - i.wp); float ndv = max(dot(n, v), .03), rough = sqrt(.0025 + lost);
                // dalgalı yüzeyde Fresnel: yatık bakışta görünen yüzler bize dönük olduğundan yansıma hiç tama çıkmaz
                float fres = .02 + .98 * pow(1 - ndv, 5) / (1 + 14 * rough);
                float3 r = reflect(-v, n); r.y = abs(r.y) + .02 + rough * .25; r = normalize(r);
                float3 sky = SkyAt(r, 1.2 + rough * 6), town = sky; float pw = 0; float4 pc = 0;
                UNITY_BRANCH if (_PlanarP.x > 0)
                {   // gerçek yansıma: pürüz lobu bakış düzleminde uzundur → düşey yayılan beş örnek
                    float3 vh = normalize(float3(v.x, 0, v.z) + 1e-5); float ws = 0;
                    UNITY_UNROLL for (int j = -2; j <= 2; j++)
                    {
                        float3 rj = reflect(-v, normalize(n + vh * (j * rough * .45))); rj.y = abs(rj.y) + .004; float ok, wj = j == 0 ? 1 : abs(j) == 1 ? .75 : .32;
                        float4 c = CityPlanar(i.wp, normalize(rj), 45, rough * .22 * _PlanarS[PS_WATER].z, ok); pc += c * wj * ok; pw += wj * ok; ws += wj;
                    }
                    pc /= max(pw, .001); pw = saturate(pw / ws) * _PlanarS[PS_WATER].w;
                }
                UNITY_BRANCH if (pw < .995) town = lerp(sky, CityEnv(i.wp + float3(0, .4, 0), r, 2, 1, true), .85);   // düşük kalite, dokunun dışı: yükseklik haritasından yaklaşık
                sky = lerp(town, (pc.rgb + sky * (1 - saturate(pc.a))) , pw); fres = min(fres * lerp(1, _PlanarS[PS_WATER].x, pw), max(fres, .9));
                // gövde: Thames'in bulanık, zeytin-kahve suyu; askıda kil ışığı geri verir
                float3 L = normalize(_WorldSpaceLightPos0.xyz); float sh = SHADOW_ATTENUATION(i) * CitySun(i.wp); float silt = noised(p / 23 + 7).x * .5 + .5;
                float3 body = lerp(ToLin(_Deep.rgb), ToLin(_Shallow.rgb), saturate(silt * .7 + g.x * 1.2 + .1)); body *= _LightColor0.rgb * saturate(L.y) * sh * .75 + _AmbCube[2].rgb * .9;
                float3 col = lerp(body, sky, fres);
                float f = .02 + .98 * pow(1 - saturate(dot(normalize(L + v), v)), 5); col += _LightColor0.rgb * min(CitySpec(n, L, v, clamp(sqrt(rough) * .62, .13, .5)), 40) * f * sh * saturate(dot(n, L));
                return CityFogged(i.wp, float4(col, 1));
            }
            ENDCG
        }
    }
    Fallback "VertexLit"   // ShadowCaster: derinlik dokusunda su da olsun (ekran alanı gölgeleri)
}
