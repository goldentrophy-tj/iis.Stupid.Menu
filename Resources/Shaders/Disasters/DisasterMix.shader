// Puts the clouds that were drawn at half the size into the picture. Of the four nearest pixels those count that are as far away as this one, so edges stay sharp
Shader "iiMenu/DisasterMix"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-40" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            TEXTURE2D_X(_DisSmallMap);

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float4 screen : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = TransformWorldToHClip(GetCameraPositionWS() + mul((float3x3)UNITY_MATRIX_I_V, float3(v.vertex.xy * 24.0, -1.0)));
                o.vertex.z = UNITY_NEAR_CLIP_VALUE * o.vertex.w;
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_DisHasDepth < 0.5)
                    return 0;
                float2 full = _ScaledScreenParams.xy, size = ceil(full * 0.5), spot = i.vertex.xy * size / full - 0.5, low = floor(spot), part = spot - low;
                float4 colors[4];
                float any = 0.0;
                int n;
                [unroll] for (n = 0; n < 4; n++)
                {
                    colors[n] = LOAD_TEXTURE2D_X(_DisSmallMap, (int2)clamp(low + float2(n & 1, n >> 1), 0.0, size - 1.0));
                    any += colors[n].a;
                }
                if (any <= 0.0)
                    return 0;
                float here = SceneDepth(i.screen), all = 0.0;
                float2 uv = i.screen.xy / i.screen.w;
                float4 sum = 0.0;
                [unroll] for (n = 0; n < 4; n++)
                {
                    float2 corner = float2(n & 1, n >> 1);
                    float2 off = (clamp(low + corner, 0.0, size - 1.0) + 0.5) * full / size - i.vertex.xy;
                    float there = SceneDepth(float4(uv + (off * float2(1.0, -_ProjectionParams.x) + 0.5) / full, 0.0, 1.0));
                    float2 near = lerp(1.0 - part, part, corner);
                    float weight = (near.x * near.y + 0.001) / (0.02 + abs(there - here) / here);
                    sum += colors[n] * weight;
                    all += weight;
                }
                return sum / all;
            }
            ENDHLSL
        }
    }
}
