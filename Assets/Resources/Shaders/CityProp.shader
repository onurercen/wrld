// Sokak eşyası, park etmiş arabalar, dükkân önleri (Unity'ye özel). Renk köşe renginden; köşe alfası yüzey türü:
//   ≥ ,95 mat (taş, ahşap, lastik) · ,3–,9 parlak: küçüldükçe daha cilalı (metal, araba boyası, cam) · ,2 dükkân vitrini (gece içi yanar)
//   ,1 gece aydınlanan levha · 0 her zaman ışıyan (trafik lambası, Belisha küresi, reklam panosu).
// Kir: zemine yakın yüzeyler koyulaşır, geniş ölçekli leke ve üst yüzlerde toz; hiçbir eşya fabrikadan yeni çıkmış durmaz.
Shader "AsfaltSehir/CityProp"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "white" {}
        _Color ("Renk", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Prop fullforwardshadows addshadow
        #pragma target 3.0
        fixed4 _Color;
        float _CityNight;   // global (DayNight)
        struct Input { float4 color : COLOR; float3 worldPos; float3 worldNormal; };

        float hash12(float2 p) { float3 p3 = frac(float3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
            return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + 1), f.x), f.y);
        }

        half4 LightingProp (SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half nl = saturate(dot(s.Normal, lightDir));
            half3 h = normalize(lightDir + viewDir);
            half nh = saturate(dot(s.Normal, h));
            half spec = (pow(nh, 160) * 1.3 + pow(nh, 22) * .16) * s.Gloss;
            half4 c; c.rgb = (s.Albedo * nl + spec) * _LightColor0.rgb * atten; c.a = 1;
            return c;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            float a = IN.color.a; float3 c = IN.color.rgb * _Color.rgb, wp = IN.worldPos;
            float3 n = normalize(IN.worldNormal), v = normalize(_WorldSpaceCameraPos - wp);
            float2 q = float2(wp.x + wp.z, wp.y);
            float blot = vnoise(q * 1.3) * .6 + vnoise(float2(wp.x - wp.z, wp.y) * 5.1) * .4;
            float low = 1 - saturate(wp.y / .9);                                   // yerden sıçrayan kir
            float3 r = reflect(-v, n);
            float3 sky = lerp(unity_FogColor.rgb, unity_FogColor.rgb * float3(.62, .78, .98), smoothstep(0, .6, r.y));
            sky = lerp(sky, unity_FogColor.rgb * .3, smoothstep(.02, -.2, r.y));
            float fr = pow(1 - saturate(dot(n, v)), 4);
            float3 em = 0; float gl = 0;
            if (a < .05) { em = c * .95; c *= .25; }
            else if (a < .15) { c *= .9 + .12 * blot; em = c * .7 * _CityNight; gl = .15; }
            else if (a < .25)
            {
                // vitrin: içeride raflar/loş hacim, camda gök yansıması; gece dükkânların çoğu aydınlık
                float2 cell = floor(float2(wp.x + wp.z, 0) / 2.3); float hs = hash12(cell + 3);
                float2 sh = float2((wp.x + wp.z) * 3.1, wp.y * 2.6);
                float goods = hash12(floor(sh * float2(1.6, 1)) + 7) * step(wp.y, 2.1);
                float3 inside = lerp(float3(.07, .075, .08), float3(.34, .3, .25), goods * .6) * (.6 + .7 * hs);
                float lit = step(hs, .78) * _CityNight;
                c = inside * (1 - lit * .7);
                em = sky * (.1 + .75 * fr) * (1 - lit * .5) + lit * lerp(float3(1, .86, .62), float3(.86, .93, 1), step(.6, hs)) * (.28 + .5 * goods + .12 * wp.y);
                gl = 1;
            }
            else
            {
                gl = saturate((.95 - a) / .6);
                c *= (.86 + .2 * blot) * lerp(1, float3(.74, .7, .64), low * (.35 + .5 * blot));
                c = lerp(c, dot(c, .333) * float3(1.02, 1, .94) + .02, saturate(n.y) * .16 * blot);   // üst yüzlerde toz
                float refl = gl * (.06 + .62 * fr) * (1 - .6 * low * blot);
                em = sky * refl; c *= 1 - refl;
                gl *= 1 - .7 * low * blot;
            }
            o.Albedo = c; o.Emission = em; o.Gloss = gl; o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
