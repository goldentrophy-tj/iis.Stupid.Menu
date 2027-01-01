// A storm sky on the inside of a dome that stands around the camera
Shader "iiMenu/DisasterSky"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _SkyDark ("SkyDark", Vector) = (0,0,0,0) _SkyLight ("SkyLight", Vector) = (0,0,0,0) _SkyMove ("SkyMove", Vector) = (0,0,0,0) _SkySpot ("SkySpot", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            float4 _SkyDark, _SkyLight;   // the alpha of the first is how much of the sky is covered
            float4 _SkyMove;              // xy how far the clouds went, z rain far away, w how much they turn
            float4 _SkySpot;              // the middle of the turning

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 place : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.place);
                return o;
            }

            // How low the clouds hang at a point of the flat layer they are in, in units of their height
            float Hang(float2 at, float lod)
            {
                float4 big = Noise2Lod(at * 0.045 + _SkyMove.xy, lod), small = Noise2Lod(at * 0.17 + _SkyMove.xy * 2.1 + big.rg * 0.06, lod);
                return big.r * 0.5 + big.g * 0.28 + small.g * 0.16 + small.b * 0.06;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 eye = GetCameraPositionWS();
                float3 way = normalize(i.place - eye);
                float up = way.y + 0.07;
                float2 at = way.xz / max(up, 0.035);
                if (_SkyMove.w > 0.01)
                {
                    float2 middle = at - (_SkySpot.xz - eye.xz) / 60.0;
                    float turn = _SkyMove.w * 1.5 / (0.6 + dot(middle, middle) * 0.9);
                    float s = sin(turn), c = cos(turn);
                    at = at + float2(middle.x * c - middle.y * s, middle.x * s + middle.y * c) - middle;
                }
                float lod = clamp(log2(0.45 / max(up, 0.03)), 0.0, 5.0);
                float low = Hang(at, lod);
                float2 toward = normalize(_DisSun.xz + 0.0001) * 0.55;
                float side = low - Hang(at + toward, lod);
                float lit = saturate(0.42 + (0.5 - low) * 1.9 + side * 2.6);
                float3 color = lerp(_SkyDark.rgb, _SkyLight.rgb, lit * lit * 0.85 + 0.05) * lerp(1.0, 0.6, smoothstep(0.05, 0.75, way.y));

                // It is brighter low over the horizon, where the storm ends
                float horizon = exp(-max(way.y, 0.0) * 9.0);
                float slot = saturate(dot(normalize(way.xz + 0.0001), normalize(_DisSun.xz + 0.0001)) * 0.5 + 0.5);
                color = lerp(color, _SkyLight.rgb * (1.05 + 0.5 * slot), horizon * (0.35 + 0.5 * slot));
                float fall = Noise2Lod(float2(atan2(way.x, way.z) * 1.9 + _SkyMove.x, way.y * 0.3 + 0.4), 1.0).r;
                float streaks = saturate((fall - 0.42) * 3.2) * exp(-max(way.y - 0.02, 0.0) * 5.5) * _SkyMove.z;
                color = lerp(color, _SkyDark.rgb * 1.25, streaks * 0.75);

                float3 bolt = normalize(_DisFlash.xyz - eye);
                float glow = pow(saturate(dot(way, bolt) * 0.5 + 0.5), 14.0) * 0.9 + 0.18;
                color += float3(0.62, 0.72, 1.0) * (_DisFlash.w * glow * (0.25 + 1.1 * (1.0 - low)));
                color = lerp(color, HazeColor(), saturate(HazeAmount(140.0) * (0.25 + 0.75 * horizon)));
                return half4(color, _SkyDark.a);
            }
            ENDHLSL
        }
    }
}
