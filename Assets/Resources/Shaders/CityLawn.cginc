// Çimin geniş ölçekli tonu: zemin (CityGround) ve dikili çim öbekleri (CityTree) aynı rengi versin.
#ifndef CITY_LAWN_INCLUDED
#define CITY_LAWN_INCLUDED
float lwh(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
float lwn(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(lwh(i), lwh(i + float2(1, 0)), f.x), lerp(lwh(i + float2(0, 1)), lwh(i + 1), f.x), f.y); }
float lwf(float2 p) { return lwn(p) * .5 + lwn(p * 2.03 + 17) * .3 + lwn(p * 4.1 + 31) * .2; }
float3 LawnTone(float3 c, float2 w, out float dry)
{
    float m = lwf(w * .22); dry = smoothstep(.55, .8, lwf(w * .06 + 9)); float hueZ = lwf(w * .035 + 40);
    c = lerp(c * float3(.86, .95, 1.02), c * float3(1.06, 1, .78), hueZ) * .92; c = lerp(c, dot(c, .333), .3) * float3(1, .92, .86); c *= .82 + .3 * m;
    c = lerp(c, c * float3(1.25, 1.05, .65), dry * .45); return lerp(c, c * float3(.78, .92, .8), smoothstep(.62, .72, lwn(w * .9 + 23)) * .6);
}
#endif
