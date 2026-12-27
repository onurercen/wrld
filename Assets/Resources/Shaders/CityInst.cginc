// Ortak modellerin örnekleri (Instancing.cs). Bütün modeller 32 üçgenlik parçalara bölünüp tek köşe tamponunda durur (_InstV); çizilen "örnek" bir modelin bir parçasıdır:
// _InstC[sıra] = (hangi yerleşim, hangi parça), _Inst[yerleşim] = matris + boya. Böylece malzeme başına tek çizim çağrısı yeter, model çeşidi çağrı eklemez.
// Kullanım: #pragma multi_compile_instancing + #pragma instancing_options procedural:InstSetup; köşe işlevinin başında InstVert(v); boya: INST_TINT.
#ifndef CITY_INST_INCLUDED
#define CITY_INST_INCLUDED
float4 _Tint;
#ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
struct CityInst { float4x4 m; float4 tint; };
struct CityVert { float3 p, n; float4 c; float2 u0, u1; float dye; };
StructuredBuffer<CityInst> _Inst; StructuredBuffer<CityVert> _InstV; StructuredBuffer<uint2> _InstC; float _InstBase;
#define INST_Q _InstC[(uint)_InstBase + unity_InstanceID]
#define INST_TINT (_Inst[INST_Q.x].tint)
#else
#define INST_TINT _Tint
#endif
void InstSetup()
{
    #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
    float4x4 m = _Inst[INST_Q.x].m; unity_ObjectToWorld = m;
    float3 t = m._m03_m13_m23, a = m._m00_m10_m20, b = m._m01_m11_m21, c = m._m02_m12_m22; a /= dot(a, a); b /= dot(b, b); c /= dot(c, c);   // eksenler birbirine dik
    unity_WorldToObject = float4x4(float4(a, -dot(a, t)), float4(b, -dot(b, t)), float4(c, -dot(c, t)), float4(0, 0, 0, 1));
    #endif
}
#ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
CityVert InstFetch(float id) { return _InstV[INST_Q.y * 96 + (uint)(id + .5)]; }
#define InstVert(v) { CityVert q_ = InstFetch(v.texcoord.x); v.vertex = float4(q_.p, 1); v.normal = q_.n; v.color = q_.c; v.texcoord = float4(q_.u0, 0, 0); v.texcoord1 = float4(q_.u1, 0, 0); v.texcoord3 = float4(q_.dye, 0, 0, 0); }
#else
#define InstVert(v)
#endif
#endif
