#if defined(IIMENU_GORE_STEREO)
    #define STEREO_INSTANCING_ON 1
#endif
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

float Hash(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.x + p.y) * p.z);
}

float Noise(float3 p)
{
    float3 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

float3 Light(float3 normal)
{
    float3 probe = max(float3(dot(unity_SHAr, float4(normal, 1)), dot(unity_SHAg, float4(normal, 1)), dot(unity_SHAb, float4(normal, 1))), 0.0);
    return clamp(probe, 0.12, 1.0) * (0.72 + 0.28 * normal.y);
}

float Shine(float3 normal, float3 view, float sharp)
{
    return pow(saturate(dot(normal, normalize(view + float3(0.25, 0.9, 0.2)))), sharp);
}
