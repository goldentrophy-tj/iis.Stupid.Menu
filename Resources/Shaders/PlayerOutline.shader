
Shader "iiMenu/PlayerOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Width ("Width", Float) = 1.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay+11"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "DisableBatching" = "True"
        }

        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask 0
                Comp NotEqual
                Pass Keep
            }

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 3.5

            #if defined(IIMENU_STEREO_INSTANCING)
                #define STEREO_INSTANCING_ON 1
            #elif defined(IIMENU_STEREO_MULTIVIEW)
                #define STEREO_MULTIVIEW_ON 1
            #endif

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _Color;
            float _Width;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;

                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 positionWS = TransformObjectToWorld(v.vertex.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normal);

                float4 clipPosition = TransformWorldToHClip(positionWS);

                float4 clipNormal = TransformWorldToHClip(
                    positionWS + normalWS
                );

                float safeW = abs(clipPosition.w) > 0.0001
                    ? clipPosition.w
                    : 0.0001;

                float safeNormalW = abs(clipNormal.w) > 0.0001
                    ? clipNormal.w
                    : 0.0001;

                float2 centerNDC = clipPosition.xy / safeW;
                float2 normalNDC = clipNormal.xy / safeNormalW;

                float2 screenDirection =
                    (normalNDC - centerNDC) * _ScaledScreenParams.xy;

                float directionLength = length(screenDirection);

                if (directionLength > 0.0001)
                {
                    screenDirection /= directionLength;

                    float2 pixelOffset =
                        screenDirection *
                        (2.0 * max(_Width, 0.0) / _ScaledScreenParams.xy);

                    clipPosition.xy += pixelOffset * clipPosition.w;
                }

                o.vertex = clipPosition;
                o.color = v.color * _Color;

                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.color;
            }

            ENDHLSL
        }
    }
}
