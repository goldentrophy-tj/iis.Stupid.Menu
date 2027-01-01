// The front of a dust storm, a rolling wall that is as wide as the map. Drawn over the whole view, each ray walks along it in steps that fit the distance
Shader "iiMenu/DisasterWall"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Wall ("Wall", Vector) = (0,0,0,0) _Roll ("Roll", Vector) = (0,0,0,0) _Look ("Look", Vector) = (0,0,0,0) _Lit ("Lit", Vector) = (0,0,0,0) _Shade ("Shade", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent-45" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            // Drawn at half the size, DisasterMix puts it in the picture
            Tags { "LightMode" = "DisasterSmall" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            float4 _Wall;     // the spot, and how high the wall is
            float4 _Roll;     // xy the way it moves, z how far past the spot its front is, w how far its end is
            float4 _Look;     // strength from 0 to 1, steps, seconds it has been rolling
            float4 _Lit, _Shade;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 way : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // A plane one meter ahead that is larger than any view
                o.way = mul((float3x3)UNITY_MATRIX_I_V, float3(v.vertex.xy * 10.0, -1.0));
                o.vertex = TransformWorldToHClip(GetCameraPositionWS() + o.way);
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            // Meters to the wall without its folds. At: along, height, across
            float Smooth(float3 at)
            {
                float2 out2 = float2(max(at.x - _Roll.z + _Wall.w * 0.45, 0.0) / (_Wall.w * 0.45), max(at.y, 0.0) / _Wall.w);
                float2 twice = out2 * out2;
                float front = (sqrt(sqrt(dot(twice, twice))) - 1.0) * _Wall.w * 0.45;
                return max(front, _Roll.w - at.x);
            }

            // How far the biggest folds stick out. All of them boil up as they come closer
            float Folds(float3 look, out float2 big)
            {
                big = Noise3Both(look * 0.0075);
                return (big.g - 0.45) * 1.15 + (big.r - 0.5) * 0.5;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_DisHasDepth < 0.5)
                    return 0;
                float3 eye = GetCameraPositionWS();
                float stretch = length(i.way), stop = min(SceneDepth(i.screen) * stretch, 430.0);
                float3 way = i.way / stretch;
                // Turned so that x is the way it moves and the spot is at 0
                float3 from = eye - _Wall.xyz, sun = _DisSun.xyz;
                from = float3(dot(from.xz, _Roll.xy), from.y, from.x * _Roll.y - from.z * _Roll.x);
                way = float3(dot(way.xz, _Roll.xy), way.y, way.x * _Roll.y - way.z * _Roll.x);
                sun = float3(dot(sun.xz, _Roll.xy), sun.y, sun.x * _Roll.y - sun.z * _Roll.x);

                float most = _Wall.w * 0.28, at = 0.0, clear = 1.0, shake = Dither(i.vertex.xy);
                float3 glow = 0.0;
                float seen = 3.5 / max(_DisHaze.a, 0.0001);
                // Fewer steps are also longer ones
                float coarse = lerp(1.0, 64.0 / _Look.y, 0.6);
                int steps = (int)_Look.y;
                [loop] for (int n = 0; n < steps; n++)
                {
                    // What is further away than the haze lets you see has its color already
                    if (at >= stop || clear < 0.02 || at > seen)
                        break;
                    float3 place = from + way * at;
                    if (place.y > _Wall.w * 1.3 && way.y > 0.0)
                        break;
                    float gap = Smooth(place);
                    if (gap > most)
                    {
                        at += max((gap - most) * 0.9, 1.0);
                        continue;
                    }
                    float2 big;
                    float3 look = float3(place.x - _Roll.z, place.y - _Look.z * 1.6, place.z);
                    float high = saturate(place.y / _Wall.w), rough = Folds(look, big);
                    // The foot is a low skirt that runs ahead, the top is torn
                    float reach = most * (0.75 + 0.35 * high), small = (0.6 + at * 0.007) * coarse;
                    gap -= rough * reach;
                    // The small folds stick out no more than this, so there is nothing to look up yet
                    if (gap > reach * 0.43)
                    {
                        at += max((gap - reach * 0.43) * 0.8, small) * (0.75 + 0.5 * shake);
                        continue;
                    }
                    float crease = Noise3Both(look * 0.023 + float3(0.0, _Look.z * 0.006, big.r * 0.12), 1).g - 0.45;
                    float fine = clear > 0.3 ? Noise3Both(look * 0.068 + big.g * 0.2, 2).g - 0.45 : 0.0;
                    gap -= (crease * 0.62 + fine * 0.17) * reach;
                    if (gap > 0.0)
                    {
                        at += max(gap * 0.55, small) * (0.75 + 0.5 * shake);
                        continue;
                    }
                    float step = small * (3.0 - 1.4 * clear) * (0.6 + 0.8 * shake);
                    float density = saturate(-gap / lerp(2.5, 7.0, high * high)) * lerp(0.1, 0.55, saturate(at / 40.0)) * _Look.x;
                    if (density > 0.002)
                    {
                        float2 other;
                        float folds = rough + crease * 0.62 + fine * 0.17;
                        float side = saturate(0.5 + (rough - Folds(look + sun * _Wall.w * 0.07, other)) * 1.25 + crease * 0.45 + fine * 0.3);
                        float round = saturate(0.5 + 0.5 * sun.x) * 0.55 + 0.25 + 0.35 * high;
                        float hollow = saturate(0.55 + folds * 0.9 + fine * 0.7);
                        float lit = saturate(side * round * 1.15 * (0.45 + 0.75 * hollow)) * smoothstep(0.0, 0.55, high + 0.06);
                        float3 color = lerp(_Shade.rgb * (0.5 + 0.7 * hollow) * lerp(0.42, 1.0, smoothstep(0.0, 0.32, high)), _Lit.rgb, lit) * (_DisLight.rgb * 1.15 + _DisFlash.w * 0.2);
                        color = lerp(color, HazeColor(), HazeAmount(at));
                        float cover = (1.0 - exp(-density * step)) * saturate((stop - at) * 0.5) * smoothstep(430.0, 300.0, at);
                        glow += color * (cover * clear);
                        clear *= 1.0 - cover;
                    }
                    at += step;
                }
                return half4(glow, 1.0 - clear);
            }
            ENDHLSL
        }
    }
}
