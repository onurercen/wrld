// Taranmış malzeme kütüphanesi (Pbr.cs doldurur; kaynaklar Resources/Pbr/LISANS.txt, hepsi CC0). Üç Texture2DArray: renk, normal, maske (R pürüz, G AO, B yükseklik, A 1−metallik).
// Renk çarpandır: doku kendi ortalamasına bölünür, bina ve yol renkleri aynı kalır; pürüz de ortalamadan sapma olarak eklenir.
// Örnekleyici: diziler ve _DetTex/_DetN tek örnekleyiciyi paylaşır (D3D11 sınırı 16; ek ışık geçişi sınıra yakın). Örnekleme SampleGrad: dal içinde türev alınamaz.
#ifndef CITY_PBR_INCLUDED
#define CITY_PBR_INCLUDED
UNITY_DECLARE_TEX2D(_DetTex); UNITY_DECLARE_TEX2D_NOSAMPLER(_DetN);
UNITY_DECLARE_TEX2DARRAY_NOSAMPLER(_PbrC); UNITY_DECLARE_TEX2DARRAY_NOSAMPLER(_PbrN); UNITY_DECLARE_TEX2DARRAY_NOSAMPLER(_PbrM);
#define DET(uv) UNITY_SAMPLE_TEX2D(_DetTex, uv)
#define DETN(uv) UNITY_SAMPLE_TEX2D_SAMPLER(_DetN, _DetTex, uv)
float4 _PbrA[16], _PbrB[16];   // A: ortalama renk, renk gücü · B: 1/boy (1/m), ortalama pürüz, normal gücü, ortalama AO
float4 _PbrZ;                  // uygulandığı bölge: merkez (Unity x, z), yarıçap (bütün şehir: çok büyük; 0: kapalı), ayrıntının bittiği uzaklık
// katman sırası = kutuphane.json'da dizi=1 olanların sırası (Pbr.cs denetler)
#define P_RED 0
#define P_OLD 1
#define P_LONDON 2
#define P_DARK 3
#define P_CONC 4
#define P_CONCW 5
#define P_PLAS 6
#define P_PLASW 7
#define P_STONE 8
#define P_ASPH 9
#define P_ASPHW 10
#define P_SLAB 11
#define P_GRAN 12

struct Pbr { float3 k; float2 n; float r, ao; };   // renk çarpanı, teğet normal, pürüz sapması, kovuk
static float PbrR = 0;
float PbrAmt(float3 wp, float dist) { return saturate((_PbrZ.z - distance(wp.xz, _PbrZ.xy)) / 30) * saturate((_PbrZ.w - dist) / (_PbrZ.w * .4 + .01)); }
Pbr PbrMk(float3 c, float4 n, float4 m, int L)
{
    Pbr o; c /= _PbrA[L].rgb; o.k = max(1 + (lerp(dot(c, .3333).xxx, c, .6) - 1) * _PbrA[L].w, .08);
    n.x *= n.w; o.n = (n.xy * 2 - 1) * _PbrB[L].z; o.r = m.r - _PbrB[L].y; o.ao = min(1, m.g / _PbrB[L].w); return o;
}
Pbr PbrTap(int L, float2 uv, float2 dx, float2 dy)
{
    float s = _PbrB[L].x; float3 q = float3(uv * s, L); dx *= s; dy *= s;
#ifdef SHADER_TARGET_SURFACE_ANALYSIS   // Unity'nin ön çözümleyicisi SampleGrad'i tanımaz; bu yol hiç çizilmez
    return PbrMk(UNITY_SAMPLE_TEX2DARRAY_SAMPLER(_PbrC, _DetTex, q).rgb + dx.x + dy.x, UNITY_SAMPLE_TEX2DARRAY_SAMPLER(_PbrN, _DetTex, q), UNITY_SAMPLE_TEX2DARRAY_SAMPLER(_PbrM, _DetTex, q), L);
#else
    #ifdef UNITY_PASS_FORWARDADD   // ek ışık (gece lambaları) ortam ışığı taşımaz: AO gereksiz, pürüz sapması mat yüzeyde görünmez
    float4 mk = float4(_PbrB[L].y, 1, 0, 1);
    #else
    float4 mk = _PbrM.SampleGrad(sampler_DetTex, q, dx, dy);
    #endif
    return PbrMk(_PbrC.SampleGrad(sampler_DetTex, q, dx, dy).rgb, _PbrN.SampleGrad(sampler_DetTex, q, dx, dy), mk, L);
#endif
}
Pbr PbrLerp(Pbr a, Pbr b, float t) { a.k = lerp(a.k, b.k, t); a.n = lerp(a.n, b.n, t); a.r = lerp(a.r, b.r, t); a.ao = lerp(a.ao, b.ao, t); return a; }
/// Tuğla: her 8 sıra taramanın başka yerinden (tam sıra ve tam tuğla kayar, geçiş yatay derzde kalır): geniş duvarda döşeme tekrarı görünmez. uv metre, y=0 derz.
Pbr PbrBrick(int L, float2 uv, float2 dx, float2 dy, float seed)
{
    float b = floor(uv.y / .6) + floor(seed * 511) * 7; float2 h = frac(sin(b * float2(127.1, 269.5)) * 437.585); return PbrTap(L, uv + floor(h * float2(48, 24)) * float2(.225, .075), dx, dy);
}
/// Desensiz yüzey (sıva, beton, asfalt): v (yumuşak gürültü 0..1) değiştikçe dokunun başka yerine geçer; döşeme tekrarı görünmez. Geçiş dışında tek örnek.
Pbr PbrFree(int L, float2 uv, float2 dx, float2 dy, float v)
{
    v *= 7; float i = floor(v), t = smoothstep(.35, .65, v - i); float2 o1 = frac(sin(i * float2(127.1, 311.7)) * 437.585) / _PbrB[L].x, o2 = frac(sin((i + 1) * float2(127.1, 311.7)) * 437.585) / _PbrB[L].x;
    Pbr a = PbrTap(L, uv + (t < .999 ? o1 : o2), dx, dy);
    UNITY_BRANCH if (t > .001 && t < .999) a = PbrLerp(a, PbrTap(L, uv + o2, dx, dy), t);
    return a;
}
#endif
