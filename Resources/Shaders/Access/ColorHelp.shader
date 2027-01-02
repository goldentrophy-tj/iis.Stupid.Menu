// Multiplies the whole picture with a color matrix. The second pass is the same for single pass instanced VR.
Shader "Hidden/iiMenu/ColorHelp"
{
    SubShader
    {
        ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #pragma vertex Vert
        #pragma fragment Mix
        ENDHLSL

        Pass
        {
            Name "Mono"
            HLSLPROGRAM
            #include "ColorHelp.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "StereoInstanced"
            HLSLPROGRAM
            #define STEREO_INSTANCING_ON 1
            #include "ColorHelp.hlsl"
            ENDHLSL
        }
    }
}
