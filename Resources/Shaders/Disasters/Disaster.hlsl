// Shared by every disaster shader. Include it after the pragmas below, they are what makes both VR eyes draw:
// #pragma multi_compile_instancing
// #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
// #pragma target 4.5
#ifndef DISASTER_INCLUDED
#define DISASTER_INCLUDED

#if defined(IIMENU_STEREO_INSTANCING)
    #define STEREO_INSTANCING_ON 1
#elif defined(IIMENU_STEREO_MULTIVIEW)
    #define STEREO_MULTIVIEW_ON 1
#endif

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D_X_FLOAT(_CameraDepthTexture);
TEXTURE3D(_DisNoise3); SAMPLER(sampler_DisNoise3);   // r soft noise, g billows, both repeat
TEXTURE2D(_DisNoise2); SAMPLER(sampler_DisNoise2);   // r soft, g billows, b fine, a wisps, repeats
TEXTURE2D(_DisShelter);                              // height of the highest thing at every meter, repeats
SAMPLER(sampler_point_repeat);
SAMPLER(sampler_linear_clamp);
SAMPLER(sampler_point_clamp);

float4 _DisHaze;      // color, and how thick it is for each meter
float4 _DisLight;     // color of the light from the sky, and how dark it is from 0 to 1
float4 _DisSun;       // the way to the brightest part of the sky
float4 _DisFlash;     // where the lightning is, and how bright
float4 _DisShelterMap; // one over its size in meters
float _DisClock;      // seconds, repeats after an hour
float _DisHasDepth;   // 0 for cameras without a depth picture
float4 _DisSmall;     // half a pixel of the view while clouds are drawn at half the size, so they look at one depth and not between four

// Meters along the view axis to what the map has at this pixel
float SceneDepth(float4 screen)
{
    if (_DisHasDepth < 0.5)
        return 100000.0;
    float2 at = UnityStereoTransformScreenSpaceTex(screen.xy / screen.w);
    return LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_point_clamp, at + _DisSmall.xy, 0).r, _ZBufferParams);
}

float Noise3(float3 at) { return SAMPLE_TEXTURE3D_LOD(_DisNoise3, sampler_DisNoise3, at, 0).r; }
float2 Noise3Both(float3 at, float lod = 0) { return SAMPLE_TEXTURE3D_LOD(_DisNoise3, sampler_DisNoise3, at, lod).rg; }
float4 Noise2(float2 at) { return SAMPLE_TEXTURE2D(_DisNoise2, sampler_DisNoise2, at); }
float4 Noise2Lod(float2 at, float lod) { return SAMPLE_TEXTURE2D_LOD(_DisNoise2, sampler_DisNoise2, at, lod); }

float ShelterHeight(float2 at) { return SAMPLE_TEXTURE2D_LOD(_DisShelter, sampler_point_repeat, at * _DisShelterMap.x, 0).r; }

// How much light falls on something that faces this way
float3 DisasterLight(float3 place, float3 normal)
{
    float wrap = saturate(dot(normal, _DisSun.xyz) * 0.5 + 0.5);
    float3 light = _DisLight.rgb * (0.32 + 0.68 * wrap * wrap);
    if (_DisFlash.w > 0.0)
    {
        float3 away = _DisFlash.xyz - place;
        float near = 1.0 / (1.0 + dot(away, away) * 0.0004);
        light += float3(0.75, 0.84, 1.0) * (_DisFlash.w * near * (0.35 + 0.65 * saturate(dot(normal, normalize(away + 0.001)))));
    }
    return light;
}

float HazeAmount(float distance) { return 1.0 - exp(-_DisHaze.a * max(distance - 1.0, 0.0)); }
float3 HazeColor() { return _DisHaze.rgb * (1.0 + _DisFlash.w * 0.8); }

// For solid things. What is drawn before the veil gets its haze from there when there is a depth picture
float3 InHaze(float3 color, float3 place)
{
#ifdef DIS_UNDER_VEIL
    if (_DisHasDepth > 0.5)
        return color;
#endif
    return lerp(color, HazeColor(), HazeAmount(distance(place, GetCameraPositionWS())));
}

float Hash(float2 at) { return frac(sin(dot(at, float2(12.9898, 78.233))) * 43758.5453); }
float3 Hash3(float number) { return frac(sin(number * float3(127.1, 311.7, 74.7) + float3(1.3, 4.7, 9.1)) * 43758.5453); }
float Dither(float2 pixel) { return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))); }

float3 Turn(float3 at, float3 axis, float angle)
{
    float s = sin(angle), c = cos(angle);
    return at * c + cross(axis, at) * s + axis * dot(axis, at) * (1.0 - c);
}

#endif
