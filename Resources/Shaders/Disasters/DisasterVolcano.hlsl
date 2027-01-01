#ifndef DISASTER_VOLCANO_INCLUDED
#define DISASTER_VOLCANO_INCLUDED

// Color of something this hot: 0 is black, then dark red, orange, yellow, and nearly white at 1
float3 Fire(float heat)
{
    heat = saturate(heat);
    return float3(saturate(heat * heat * 4.2), 0.9 * pow(saturate(heat * 1.18 - 0.2), 2.1), 0.75 * pow(saturate(heat * 1.9 - 0.95), 2.4)) * (0.6 + 0.7 * heat);
}

#endif
