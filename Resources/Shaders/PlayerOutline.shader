Shader "iiMenu/PlayerOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Width ("Width", Float) = 1.5
    }
    SubShader
    {
        Tags { "Queue" = "Overlay+11" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 1 ReadMask 1 WriteMask 0 Comp NotEqual Pass Keep }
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
                o.vertex = TransformWorldToHClip(positionWS);
                float4 displaced = TransformWorldToHClip(positionWS + normalWS);
                float2 direction = displaced.xy * o.vertex.w - o.vertex.xy * displaced.w;
                direction *= _ScaledScreenParams.xy;
                direction /= max(length(direction), 0.0001);
                o.vertex.xy += direction * (2.0 * _Width / _ScaledScreenParams.xy) * o.vertex.w;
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
