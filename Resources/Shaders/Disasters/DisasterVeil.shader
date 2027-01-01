// The darkness and the haze over the map, in one pass over the whole view. Without a depth picture it only darkens
Shader "iiMenu/DisasterVeil"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-60" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One SrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            float _DisGround;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float4 screen : TEXCOORD0; float3 way : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // A wide plane a meter ahead, because the inverse projection is upside down for some targets
                o.way = mul((float3x3)UNITY_MATRIX_I_V, float3(v.vertex.xy * 24.0, -1.0));
                o.vertex = TransformWorldToHClip(GetCameraPositionWS() + o.way);
                o.vertex.z = UNITY_NEAR_CLIP_VALUE * o.vertex.w;
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float depth = SceneDepth(i.screen);
                float away = min(depth, 400.0) * length(i.way);
                float haze = _DisHasDepth < 0.5 ? 0.0 : HazeAmount(away);
                // Wisps in thick haze, close enough to see them move
                float3 place = GetCameraPositionWS() + normalize(i.way) * min(away, 14.0);
                float wisp = Noise3(place * 0.045 + float3(_DisClock * 0.11, 0.0, _DisClock * 0.05));
                haze = saturate(haze * (0.82 + 0.36 * wisp));
                float keep = lerp(1.0, 1.0 - _DisLight.a * 0.72, saturate(1.0 - _DisFlash.w * 0.8));
                return half4(HazeColor() * haze, keep * (1.0 - haze));
            }
            ENDHLSL
        }
    }
}
