#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

float4 _MixRed, _MixGreen, _MixBlue;

float4 Mix(Varyings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    float4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, input.texcoord, 0);
    color.rgb = max(0, float3(dot(color.rgb, _MixRed.rgb), dot(color.rgb, _MixGreen.rgb), dot(color.rgb, _MixBlue.rgb)));
    return color;
}
