Shader "iiMenu/Cape"
{
    Properties
    {
        [NoScaleOffset] _Flags ("Flags", 2DArray) = "" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "DisableBatching" = "True"
        }

        Pass
        {
            Cull Off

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

            TEXTURE2D_ARRAY(_Flags);
            SAMPLER(sampler_Flags);

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.uv = v.uv;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                return o;
            }

            half4 frag(v2f i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 color = SAMPLE_TEXTURE2D_ARRAY(_Flags, sampler_Flags, i.uv, 0);
                clip(color.a - 0.5);
                half3 normal = SafeNormalize(i.normal) * (front ? 1.0 : -1.0);
                half light = 0.74 + 0.3 * dot(normal, half3(0.49, 0.57, -0.66));
                half hem = step(0.008, i.uv.x) * step(i.uv.x, 0.992) * step(0.006, i.uv.y) * step(i.uv.y, 0.994);
                color.rgb *= min(1.0, light) * lerp(0.82, 1.0, hem) * (front ? 1.0 : 0.62);
                return half4(color.rgb, 1.0);
            }

            ENDHLSL
        }
    }
}
