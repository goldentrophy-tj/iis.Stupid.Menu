// A lightning bolt. Every quad is one piece of it that turns to the camera: uv is how far along and across, uv2 the way it goes and how wide it is
Shader "iiMenu/DisasterBolt"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Bolt ("Bolt", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            float4 _Bolt; // brightness, how far it has grown, how much wider than real

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 way : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 place = TransformObjectToWorld(v.vertex.xyz), to = place - GetCameraPositionWS();
                float away = length(to);
                // The glow is much wider than the channel, and both get at least a few pixels
                float wide = max(v.way.w * _Bolt.z, away * 4.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y)) * 5.0;
                place += normalize(cross(v.way.xyz, to) + 0.00001) * (v.uv.y * wide);
                o.vertex = TransformWorldToHClip(place);
                o.uv = float3(v.uv, saturate(v.way.w * 9.0 + 0.25) * exp(-_DisHaze.a * away * 0.5));
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (i.uv.x > _Bolt.y)
                    return 0;
                float away = abs(i.uv.y);
                float core = saturate((0.2 - away) * 14.0), glow = (1.0 - away) * (1.0 - away) * (1.0 - away);
                float3 color = float3(1.0, 1.0, 1.0) * core * 3.0 + float3(0.42, 0.5, 1.0) * glow * 0.7;
                return half4(color * (_Bolt.x * i.uv.z), 1.0);
            }
            ENDHLSL
        }
    }
}
