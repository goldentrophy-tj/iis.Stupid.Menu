// What the meteor shaders share. Include it after Disaster.hlsl
#ifndef DISASTER_METEOR_INCLUDED
#define DISASTER_METEOR_INCLUDED

// The color of something this hot, in kelvin, and how bright it is next to something of 2000
float3 Blackbody(float heat)
{
    float t = max(heat, 400.0) * 0.01;
    float3 color = saturate(float3(1.0, 0.39008 * log(t) - 0.63184, t <= 19.5 ? 0.0 : 0.54321 * log(t - 10.0) - 1.19625));
    float bright = heat / 2000.0;
    bright *= bright;
    return color * color * (bright * bright);
}

// For the screen. What is much too bright goes to white
float3 Shown(float3 light) { return 1.0 - exp(-light - max(light.r - 1.2, 0.0) * float3(0.0, 0.05, 0.14)); }

// Where the map is at this pixel, and false where there is only sky
bool MapPlace(float4 screen, float3 place, out float3 found)
{
    float3 eye = GetCameraPositionWS(), way = normalize(place - eye);
    float depth = SceneDepth(screen);
    found = eye + way * (depth / max(dot(way, -UNITY_MATRIX_V[2].xyz), 0.05));
    return depth < 400.0;
}

float3 MapNormal(float3 place, float3 eye)
{
    float3 normal = normalize(cross(ddy(place), ddx(place)) + 0.0000001);
    return dot(normal, eye - place) < 0.0 ? -normal : normal;
}

#endif
