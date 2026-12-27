// Düzlemsel yansımanın okunması (PlanarReflection.cs). Dokular, düzleme göre aynalanmış gözden çizilmiş doğrusal HDR sahnedir; gök boştur (alfa 0).
// _PlanarTex/_PlanarP: su (y = WY). _PlanarTexG/_PlanarPG: zemin (müze, ıslak sokak, gölet).
#ifndef CITY_PLANAR_INCLUDED
#define CITY_PLANAR_INCLUDED
sampler2D _PlanarTex, _PlanarTexG; float4x4 _PlanarM, _PlanarMG;   // M: dokunun çizildiği andaki ana kamera (dünya → doku konumu)
 float4 _PlanarP, _PlanarPG;   // x: güç (0 kapalı), y: düzlem yüksekliği, z: doku boyu (piksel), w: izdüşüm m11 (1 / tan(yarım açı))
float4 _PlanarS[8]; float _CityWet;   // S — x: yansıma gücü, y: pürüz, z: bulanıklık, w: karışım (PlanarReflection.Surfaces)
#define PS_WATER 0
#define PS_POND 1
#define PS_PUDDLE 2
#define PS_ROAD 3
#define PS_PAVE 4
#define PS_METAL 5

/// wp: yüzey noktası, r: yansıyan yön (r.y > 0), D: yansıyan cismin varsayılan uzaklığı, blur: yansıma lobunun yarı açısı (radyan).
/// Işın D metre izlenir, uç nokta düzleme göre aynalanıp ana kameranın (dokunun çizildiği andaki) ekranına düşürülür: düz yüzeyde tam olarak bu pikselin kendisi çıkar, eğim ise
/// cismin gerçekten kayacağı kadar kaydırır; yüzey düzlemden biraz yüksekteyse (kaldırım 25 cm) kayma da aynı hesapla düzelir.
/// Dönen: rgb (alfa ile çarpılmış), a; ok: kullanılabilirlik (ekran dışına kayınca 0).
float4 PlanarTap(sampler2D tex, float4x4 M, float4 P, float tol, float3 wp, float3 r, float D, float blur, out float ok)
{
    float3 q = wp + r * D; q.y = 2 * P.y - q.y; float4 s = mul(M, float4(q, 1)); float2 uv = s.xy / max(s.w, .001);
    float2 e = min(uv, 1 - uv); ok = P.x * step(.001, s.w) * smoothstep(-.02, .015, min(e.x, e.y)) * step(abs(wp.y - P.y), tol);
    return tex2Dlod(tex, float4(saturate(uv), 0, max(0, log2(blur * P.z * P.w * .5 + 1e-4))));
}
float4 CityPlanar(float3 wp, float3 r, float D, float blur, out float ok) { return PlanarTap(_PlanarTex, _PlanarM, _PlanarP, .2, wp, r, D, blur, ok); }

#ifdef CITY_LIGHT_INCLUDED
/// Zemin yüzeyi: sonucu CityLight'taki PlC/PlW'ye yazar, CityShade onu ayna teriminin çevresi olarak kullanır (F0, pürüz ve kovuk karartması malzemenin kendisinindir).
/// n: yüzey normali, rough: pürüz, S: yüzey ayarı. Pürüz arttıkça yansıma bulanır (GGX lobu ≈ pürüz²), bakış düzleminde uzar ve mat yüzeyde bütünüyle söner.
void PlanarGround(float3 wp, float3 n, float rough, float4 S)
{
    PlW = 0; UNITY_BRANCH if (_PlanarPG.x > 0 && n.y > .8 && rough < .62 && abs(wp.y - _PlanarPG.y) < .6)
    {
        float3 V = normalize(_WorldSpaceCameraPos - wp), vh = normalize(float3(V.x, 0, V.z) + 1e-5); float a = rough * rough, ws = 0; PlC = 0;
        UNITY_UNROLL for (int j = -2; j <= 2; j++)
        {
            float3 r = reflect(-V, normalize(n + vh * (j * a * .3))); r.y = abs(r.y) + .002; float ok, w = j == 0 ? 1 : abs(j) == 1 ? .7 : .25;
            float4 c = PlanarTap(_PlanarTexG, _PlanarMG, _PlanarPG, .6, wp, normalize(r), 10, a * .55 * S.z, ok); PlC += c * w * ok; PlW += w * ok; ws += w;
        }
        PlC /= max(PlW, .001); PlW = saturate(PlW / ws) * S.w * smoothstep(.62, .5, rough); PlK = lerp(1, S.x, PlW);
    }
}
#endif
#endif
