// Bütün şehir gölgelendiricilerinin ortak ışık modeli (Unity'ye özel; değerleri Atmosphere.cs her kare yazar).
// Proje Gamma uzayında kalır (arayüz, köşe renkleri); dünya burada DOĞRUSAL ve HDR hesaplanır, CityPost pozlayıp film eğrisiyle ekrana çevirir.
// Gölgelendirici: renkleri eskisi gibi gamma'da karıştırır, en sonda ToLin → CityShade (ortam + yansıma) → LightingCity (güneş, lamba).
//   Gök: _SkyLut (tek saçılma + çoklu saçılma yaklaşımı), bulutlar _CloudA/_CloudB. Sis, camdaki yansıma ve ortam ışığı aynı gökten gelir.
//   Şehir ölçeğinde dolaylı ışık: _GIH bina yükseklikleri, _GIS güneş gölgesinin yüksekliği, _GIV göğün görünen payı ve _GIB karşı
//   duvardan/zeminden seken güneş (dört yükseklikte). Yakın ölçek: _CityAO (ekran uzayı kovuk karartması).
#ifndef CITY_LIGHT_INCLUDED
#define CITY_LIGHT_INCLUDED
#include "UnityLightingCommon.cginc"

sampler2D _SkyLut, _CloudA, _CloudB, _CityAO, _GIH, _GIS, _GIV, _GIB, _CloudCov;
float4 _GIo;            // xy: haritanın sol alt köşesi (Unity x,z), z: 1/boy (m), w: texel (m)
float4 _CitySunDir;     // xyz: ana ışığın yönü (gündüz güneş, gece ay)
float4 _CitySunCol;     // rgb: ana ışığın doğrusal rengi × şiddeti
float4 _AmbCube[6];     // gökten gelen ortam: +x −x +y −y +z −z (yer altında/içeride ortamın kendisi)
float4 _HazeP;          // x: 1/görüş (1/m), y: dünyanın bittiği uzaklık, z: yüzey pusu, w: bulut geçişi
float4 _CloudP;         // xy: rüzgâr kayması (m), z: örtü eşiği, w: yer gölgesi gücü
float _CityOut;         // 1 sokak, 0 yer altı / iç mekân
float _CityExp, _CityUnl; // pozlama; ışıksız yüzeylerin (tabela, ekran, lamba) parlaklığı
float _CityAOn, _ShFar;
float4 _EmK; float _EmL;   // ışıma çarpanı − 1 (Emissive.cs): x sürekli yanan işaret, y gece levhası, z pencere, w vitrin; _EmL tabela yazısı

struct CityOut { float3 Albedo; float3 Normal; float3 Emission; half Rough; half3 F0; half Sun; half Leaf; half Thin; half2 Bump; float3 N2; fixed Alpha; };   // N2: doluysa ışığın kullanacağı dünya normali ( o.Normal yazmak teğet uzayı ister)

float3 ToLin(float3 c) { c = max(c, 0); return c * (c * (c * .305306011 + .682171111) + .012522878); }

// ---------------- gök ----------------
float2 SkyUV(float3 d) { return float2(atan2(d.x, d.z) * .15915494 + .5, sqrt(saturate(asin(clamp(d.y, 0, 1)) * .63661977))); }
float2 CloudUV(float3 d) { return d.xz / (1 + max(d.y, 0)) * .5 + .5; }
float3 SkyClear(float3 d, float mip) { return tex2Dlod(_SkyLut, float4(SkyUV(d), 0, mip)).rgb; }
float4 CloudAt(float3 d, float mip) { float4 u = float4(CloudUV(d), 0, mip); return lerp(tex2Dlod(_CloudA, u), tex2Dlod(_CloudB, u), _HazeP.w); }
float3 SkyAt(float3 d, float mip) { float3 s = SkyClear(d, mip); if (mip > 2.6) return s + _CitySunCol.rgb * .03; float4 c = CloudAt(d, mip); return s * c.a + c.rgb; }   // pürüzlü yüzey tek tek bulutu yansıtmaz

float3 SkyCube(float3 n) { float3 q = n * n; return q.x * _AmbCube[n.x > 0 ? 0 : 1].rgb + q.y * _AmbCube[n.y > 0 ? 2 : 3].rgb + q.z * _AmbCube[n.z > 0 ? 4 : 5].rgb; }

// ---------------- şehir haritaları ----------------
float2 GIuv(float2 xz) { return (xz - _GIo.xy) * _GIo.z; }
float GIin(float2 uv) { float2 e = abs(uv - .5); return saturate((.49 - max(e.x, e.y)) * 24); }
float Slice(float4 v, float y)
{   // dilimler 1, 7, 16, 34 m; daha yukarısı açık gök
    if (y < 7) return lerp(v.x, v.y, saturate((y - 1) / 6));
    if (y < 16) return lerp(v.y, v.z, (y - 7) / 9);
    if (y < 34) return lerp(v.z, v.w, (y - 16) / 18);
    return v.w;
}
float SliceUp(float4 v, float y) { return y < 6.5 ? v.y : y < 15.5 ? v.z : v.w; }

// bulut gölgesi + gölge haritasının ötesinde bina gölgesi
float CitySun(float3 wp)
{
    if (_CityOut < .5) return 1;
    float3 L = _CitySunDir.xyz; float s = 1;
    float2 cp = wp.xz + L.xz / max(L.y, .12) * 1500 + _CloudP.xy;
    float cov = tex2Dlod(_CloudCov, float4(cp / 9000, 0, 2)).r;
    s = 1 - _CloudP.w * smoothstep(_CloudP.z, _CloudP.z + .16, cov);
    float far = saturate((distance(wp, _WorldSpaceCameraPos) - _ShFar * .8) / (_ShFar * .15 + .01));
    if (far > 0)
    {
        float2 uv = GIuv(wp.xz); float2 h = tex2Dlod(_GIS, float4(uv, 0, 0)).rg; float soft = .8 + h.y * .03;
        s *= lerp(1, smoothstep(-soft, soft, wp.y + .6 - h.x), far * GIin(uv));
    }
    return s;
}

// ışının çarptığı bina ya da gök: camlar ve boyalı saclar için (x: vurdu mu)
static float MatAO = 1;   // malzemenin kendi kovuk karartması (CityPbr): yalnız ortam ışığını ve yansımayı kısar
static float EnvGround = .13, EnvSoft = 0;   // yansıyan zeminin yansıtma payı; ufuk çizgisinin ek yumuşaklığı. Metal kendi değerlerini koyar (CityProp)
float3 CityEnv(float3 wp, float3 R, float mip, float vis, bool trace)
{
    if (_CityOut < .5) return SkyCube(R) * .55;
    float3 up = _AmbCube[2].rgb;
    float3 ground = (_CitySunCol.rgb * saturate(_CitySunDir.y) * .45 + up) * EnvGround;
    float3 sky = lerp(ground, SkyAt(normalize(float3(R.x, max(R.y, .01), R.z)), mip), smoothstep(-.06 - EnvSoft, .04 + EnvSoft, R.y));
    if (!trace) return lerp(ground * 1.2 + up * .1, sky, vis);
    float t = 2.2; float hit = 0; float3 c = 0;
    UNITY_LOOP for (int i = 0; i < 16; i++)
    {
        float3 p = wp + R * t; float2 uv = GIuv(p.xz); float h = tex2Dlod(_GIH, float4(uv, 0, 0)).r;
        if (h > p.y && p.y > 0)
        {
            float2 q = floor(p.xz / 14); float r = frac(sin(dot(q, float2(12.9898, 78.233))) * 43758.5);
            float3 w = lerp(float3(.30, .16, .11), lerp(float3(.42, .38, .31), float3(.24, .22, .2), step(.7, r)), step(.4, r));
            float2 f = frac(float2((p.x + p.z) / 2.9, p.y / 3.3)); float win = smoothstep(.25, .33, f.x) * smoothstep(.75, .67, f.x) * smoothstep(.25, .33, f.y) * smoothstep(.8, .72, f.y) * saturate(1.6 - t / 60);
            float2 sh = tex2Dlod(_GIS, float4(GIuv(p.xz - R.xz * 2.5), 0, 0)).rg; float lit = smoothstep(-1.5, 1.5, p.y - sh.x) * saturate(-dot(normalize(R.xz + 1e-4), _CitySunDir.xz)) ;
            c = w * lerp(1, .25, win) * (_CitySunCol.rgb * lit * .8 + up * .45); c = lerp(c, sky, .06 + .35 * saturate(t / 220)); hit = 1; break;
        }
        t *= 1.33;
    }
    return lerp(sky, c, hit);
}

float2 CityScreen(float3 wp) { float4 s = ComputeScreenPos(mul(UNITY_MATRIX_VP, float4(wp, 1))); return s.xy / s.w; }
float CityAOAt(float3 wp) { return _CityAOn > .5 ? tex2Dlod(_CityAO, float4(CityScreen(wp), 0, 0)).r : 1; }

static float4 PlC = 0; static float PlW = 0, PlK = 1;   // düzlemsel yansıma (CityPlanar.cginc): renk (alfa ile çarpılmış), pay, güç. Pay 0 iken her şey eskisi gibi
// Ortam: gök (kapanma payıyla) + karşı duvardan ve zeminden seken ışık; ayna: gök/bina yansıması. n dünya normali.
void CityIndirect(float3 wp, float3 n, float3 V, float3 alb, float rough, float3 f0, bool trace, out float3 diff, out float3 spec)
{
    float ao = CityAOAt(wp) * MatAO; float vis = 1; float3 amb;
    if (_CityOut > .5)
    {
        float2 uv = GIuv(wp.xz + n.xz * 2.6); float in_ = GIin(uv); float4 v4 = tex2Dlod(_GIV, float4(uv, 0, 0)), b4 = tex2Dlod(_GIB, float4(uv, 0, 0));
        bool roof = n.y > .4 && wp.y > 3; vis = roof ? SliceUp(v4, wp.y) : Slice(v4, wp.y); float bn = roof ? SliceUp(b4, wp.y) : Slice(b4, wp.y);
        vis = lerp(.8, vis, in_); bn = lerp(.06, bn, in_);
        float3 up = _AmbCube[2].rgb, warm = float3(1.06, .97, .84);
        // güneş gören zeminin yansıttığı ışık (aşağı bakan yüzler en çok alır) + kapanan göğün yerine karşı duvarların sönük aydınlığı
        float3 gnd = (_CitySunCol.rgb * saturate(_CitySunDir.y) * lerp(.35, 1, vis) * .55 + up * vis) * .2 * warm * saturate(.55 - n.y * .5) * exp(-max(wp.y, 0) * .03);
        amb = SkyCube(n) * vis + _CitySunCol.rgb * warm * bn * (.75 - .35 * n.y) + up * warm * (1 - vis) * .2 + gnd;
    }
    else amb = SkyCube(n);
    float3 mao = max(ao, ((ao * 2.04 * alb - .33) * ao + (-4.8 * alb + .64) * ao + (2.75 * alb + .69)) * ao);   // renkli kovuk: açık yüzey kendi ışığını seker
    diff = alb * amb * saturate(mao);
    float nv = saturate(dot(n, V)); float4 r = rough * float4(-1, -.0275, -.572, .022) + float4(1, .0425, 1.04, -.04);
    float a004 = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y; float2 ab = float2(-1.04, 1.04) * a004 + r.zw;
    float so = saturate(pow(nv + ao, exp2(-16 * rough - 1)) - 1 + ao);
    float3 R = reflect(-V, n);
    float3 env; UNITY_BRANCH if (PlW < .995) env = CityEnv(wp + n * .3, R, rough * 5, vis, trace); else env = 0;
    UNITY_BRANCH if (PlW > 0) { float3 Rs = normalize(float3(R.x, max(R.y, .01), R.z)), back; if (_CityOut > .5) back = lerp(SkyAt(Rs, min(rough * 9, 2.5)), SkyAt(Rs, 3.5), smoothstep(.12, .36, rough)); else back = SkyCube(R) * .55; env = lerp(env, PlC.rgb + back * (1 - saturate(PlC.a)), PlW); }
    float3 br = f0 * ab.x + ab.y; br = min(br * PlK, max(br, .9));   // güç ayarı yansımayı kaynağından parlak yapamaz
    spec = env * br * so;
}

/// Gamma renkleri alıp o'yu doldurur. em doğrusal ek ışıma.
void CityShade(inout CityOut o, float3 wp, float3 n, float3 albGamma, float rough, float f0, float metal, bool trace)
{
    float yg = max(albGamma.g - max(albGamma.r, albGamma.b), 0); albGamma += yg * float3(.16, -.36, .02);   // bitki yeşili: boya değil, donuk
    float3 alb = ToLin(albGamma), F = lerp(f0.xxx, alb, metal); alb *= 1 - metal;
    float3 V = normalize(_WorldSpaceCameraPos - wp), d, s;
    CityIndirect(wp, n, V, alb, rough, F, trace, d, s);
    o.Albedo = alb; o.Emission += d + s; o.Rough = rough; o.F0 = F; o.Sun = CitySun(wp); o.Alpha = 1;
}

float CitySpec(float3 N, float3 l, float3 v, float rough)
{
    float3 h = normalize(l + v); float nh = saturate(dot(N, h)), lh = saturate(dot(l, h)); float a = max(rough * rough, .003), a2 = a * a;
    float d = nh * nh * (a2 - 1) + 1.00001; return min(a2 / (d * d * max(.1, lh * lh) * (rough + .5) * 4), 40);
}
// Metalin çevresindeki yüzeyler de aynı lambayla aydınlanır; yansıma haritası bunu bilmez. İlk sekme: aydınlanan yer zemindir, aşağı
// yansıtan yüz parlak, göğe yansıtan koyu kalır. Metal olmayanda (F0 ≤ ,08) 0.
float3 LampEnv(float3 f0, float3 N, float3 v) { return max(f0 - .08, 0) * lerp(.02, .2, smoothstep(.35, -.75, reflect(-v, N).y)); }
half4 LightingCity (CityOut s, half3 l, half3 v, half atten)
{
    #ifdef UNITY_PASS_FORWARDBASE
    atten *= s.Sun;
    #endif
    float3 N = dot(s.N2, s.N2) > .1 ? normalize(s.N2) : normalize(s.Normal + half3(s.Bump.x, 0, s.Bump.y)); float nl = saturate(dot(N, l));
    float3 h = normalize(l + v); float3 f = s.F0 + (1 - s.F0) * pow(1 - saturate(dot(l, h)), 5);   // renkli F0: altın güneşte de sarı parlar
    float4 c; c.rgb = (s.Albedo + CitySpec(N, l, v, s.Rough) * f) * nl * _LightColor0.rgb * atten;
    #ifdef UNITY_PASS_FORWARDADD
    c.rgb += LampEnv(s.F0, N, v) * _LightColor0.rgb * atten;
    #endif
    c.a = s.Alpha; return c;
}

// ---------------- örneklenen eşyada sokak lambası ----------------
// Unity ek ışık geçişini (ForwardAdd) RenderMeshInstanced çizimlerine uygulamaz: gece yanan lambalar ve oyuncunun farı taban geçişinde toplanır (DayNight).
float4 _LampP[8], _LampC, _SpotP, _SpotD, _SpotC; float _LampN;   // P: yer + 1/menzil²; D: yön + cos(dış yarım açı)
float CityFall(float r2) { return r2 < 1 ? saturate((1 - r2) * 5) / (1 + 25 * r2) : 0; }
// fr 1: Fresnel (metal); 0: dik F0 (metal olmayanların görünüşü eskisiyle aynı kalsın)
float3 LampF(float3 f0, float3 l, float3 v, float fr) { return f0 + (1 - f0) * pow(1 - saturate(dot(l, normalize(l + v))), 5) * fr; }
float3 CityLamps(float3 wp, float3 N, float3 alb, float rough, float3 f0, float wrap, float fr)
{
    float3 v = normalize(_WorldSpaceCameraPos - wp), sum = 0;
    for (int k = 0; k < (int)_LampN; k++)
    {
        float3 d = _LampP[k].xyz - wp; float r2 = dot(d, d), a = CityFall(r2 * _LampP[k].w); if (a <= 0) continue; float3 l = d / sqrt(max(r2, 1e-4)); float nl = saturate(dot(N, l) * (1 - wrap) + wrap);
        sum += (alb + CitySpec(N, l, v, rough) * LampF(f0, l, v, fr)) * nl * a * _LampC.rgb + LampEnv(f0, N, v) * a * _LampC.rgb;
    }
    if (_SpotC.w > 0) { float3 d = _SpotP.xyz - wp; float r2 = dot(d, d), a = CityFall(r2 * _SpotP.w); float3 l = d / sqrt(max(r2, 1e-4)); a *= smoothstep(_SpotD.w, lerp(_SpotD.w, 1, .6), dot(-l, _SpotD.xyz)); sum += (alb + CitySpec(N, l, v, rough) * LampF(f0, l, v, fr)) * saturate(dot(N, l) * (1 - wrap) + wrap) * a * _SpotC.rgb + LampEnv(f0, N, v) * a * _SpotC.rgb; }
    return sum;
}
float3 CityLamps(float3 wp, float3 N, float3 alb, float rough, float f0, float wrap) { return CityLamps(wp, N, alb, rough, f0.xxx, wrap, 0); }

// ---------------- hava perspektifi ----------------
float2 _PlanarMir;   // yansıma çizilirken x: 1, y: düzlem yüksekliği (PlanarReflection)
float CityHaze(float3 wp, out float3 col)
{
    float3 d = wp - _WorldSpaceCameraPos; float L = length(d), ey = _WorldSpaceCameraPos.y; d /= max(L, .001);
    // yansımada göz düzlemin altındadır: göz–yüzey arasının pusunu yansıtan yüzey kendisi ekler, burada yalnız yüzey–cisim arası sayılır
    if (_PlanarMir.x > 0) { L *= saturate((wp.y - _PlanarMir.y) / max(wp.y - ey, .01)); ey = _PlanarMir.y; }
    if (_CityOut < .5) { col = ToLin(unity_FogColor.rgb); return 1 - saturate(L * unity_FogParams.z + unity_FogParams.w); }
    // yere yakın pus daha yoğun; yükseldikçe hava temizlenir. Dünyanın bittiği yerde (blok sınırı) gökle kaynaşır.
    float hy = max(.5 * (wp.y + ey), 0); float k = 1 - exp(-L * _HazeP.x * lerp(.45, 1, exp(-hy * .02)));
    float e = smoothstep(.66, 1, length(wp.xz - _WorldSpaceCameraPos.xz) / _HazeP.y);
    col = SkyClear(normalize(float3(d.x, max(d.y * .5, 0) + .03, d.z)), 1.5);
    return 1 - (1 - k) * (1 - e);
}
float4 CityFogged(float3 wp, float4 c) { float3 f; float k = CityHaze(wp, f); c.rgb = lerp(c.rgb, f, k); return c; }
#ifdef UNITY_PASS_FORWARDADD
#define CITY_FOG(IN, color) { float3 f_; float k_ = CityHaze(IN.worldPos, f_); color.rgb *= 1 - k_; }
#else
#define CITY_FOG(IN, color) color = CityFogged(IN.worldPos, color);
#endif
#endif
