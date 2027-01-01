// The ash column of the volcano. Walks along each view ray like DisasterFunnel, but the folds are big, round and dense, and get bigger on the way up
Shader "iiMenu/DisasterPlume"
{
    Properties { _Base ("Base", Vector) = (0,0,0,60) _Lean ("Lean", Vector) = (0,0,0,0) _Wide ("Wide", Vector) = (2,0.2,0,0) _Look ("Look", Vector) = (1,30,1,1) _Tone ("Tone", Vector) = (0.1,0.1,0.1,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent-41" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            // Drawn at half the size, DisasterMix puts it in the picture
            Tags { "LightMode" = "DisasterSmall" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterVolcano.hlsl"

            float4 _Base;  // the crater, and how high the column gets
            float4 _Lean;  // how far the wind has pushed the top
            float4 _Wide;  // radius at the crater, more of it for each meter, how far the smoke has risen
            float4 _Look;  // strength, steps, how far up it is by now from 0 to 1, light of the lava
            float4 _Tone;  // color of the ash

            float3 Middle(float h) { return _Base.xyz + float3(0, _Base.w * h, 0) + _Lean.xyz * (h * h); }
            float Radius(float h)
            {
                float head = (h - _Look.z * 0.86) * 7.0, cap = h * h * h * h;
                return (_Wide.x + _Wide.y * _Base.w * h) * (1.0 + 0.45 * exp(-head * head)) + _Base.w * 0.14 * cap;
            }

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 place : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = Middle(v.vertex.y) + float3(v.vertex.x, 0.0, v.vertex.z) * (Radius(v.vertex.y) * 1.5);
                o.vertex = TransformWorldToHClip(o.place);
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            float Puffs(float3 look, float lod = 1) { return Noise3Both(look, lod).g; }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 eye = GetCameraPositionWS(), way = i.place - eye;
                way /= length(way);
                float stop = SceneDepth(i.screen) / max(dot(way, -UNITY_MATRIX_V[2].xyz), 0.05);

                float2 span = float2(_Base.y - eye.y, _Base.y + _Base.w * min(1.0, _Look.z * 1.05) - eye.y) / (abs(way.y) < 0.0001 ? 0.0001 : way.y);
                float from = max(0.0, min(span.x, span.y)), to = min(stop, max(span.x, span.y));
                float most = (_Wide.x + _Wide.y * _Base.w) * 1.45 + _Base.w * 0.14 + length(_Lean.xz) * 0.6;
                float2 off = eye.xz - _Base.xz - _Lean.xz * 0.5;
                float a = max(dot(way.xz, way.xz), 0.00001), b = dot(off, way.xz), root = b * b - a * (dot(off, off) - most * most);
                if (root <= 0.0)
                    return 0;
                root = sqrt(root);
                from = max(from, (-b - root) / a);
                to = min(to, (-b + root) / a);
                if (from >= to)
                    return 0;

                float at = from, clear = 1.0, shake = Dither(i.vertex.xy);
                float3 glow = 0.0;
                bool first = true;
                int steps = (int)_Look.y;
                [loop] for (int n = 0; n < steps; n++)
                {
                    if (at >= to || clear < 0.02)
                        break;
                    float3 place = eye + way * at;
                    float h = saturate((place.y - _Base.y) / _Base.w);
                    float wide = Radius(h);
                    float2 out2 = (place - Middle(h)).xz;
                    float away = length(out2), gap = (away - wide * 1.35) * 0.8;
                    if (gap > 0.0)
                    {
                        at += max(gap, 0.15 + at * 0.004);
                        continue;
                    }
                    float step = (wide * 0.115 + at * 0.002) * (1.8 - 0.8 * clear) * lerp(1.0, 50.0 / _Look.y, 0.6);
                    if (first)
                    {
                        first = false;
                        at += step * shake;
                        continue;
                    }

                    // Measured in widths of the column, so the puffs grow as they rise. The edge lags behind and rolls over
                    float near = away / wide;
                    float rise = log(1.0 + _Wide.y * h * _Base.w / _Wide.x) / _Wide.y;
                    float3 look = float3(out2.x / wide, rise * 0.9 - _Wide.z + near * near * 0.4, out2.y / wide) * 0.3;
                    float2 big = Noise3Both(look, 1);
                    float puff = big.g, small = Puffs(look * 2.7 + 0.31, 2);
                    float body = puff * 0.62 + small * 0.3 + big.r * 0.12;
                    float density = saturate((0.98 - near + (body - 0.5) * 1.5 - (1.0 - _Look.x) * 1.3) * 6.0) * saturate((1.35 - near) * 6.0);
                    density *= saturate((_Look.z - h) * 9.0) * smoothstep(1.0, 0.8, h) * saturate(at * 0.4 - 0.2);
                    if (density > 0.004)
                    {
                        float3 facing = normalize(float3(out2.x, wide * 0.3, out2.y));
                        // How much thinner it gets towards the light is how much this side of the fold is lit
                        float top = puff - Puffs(look + normalize(_DisSun.xyz + facing * 0.6) * 0.055);
                        float fold = saturate(0.3 + top * 3.6 + (small - 0.45) * 0.9);
                        float3 light = DisasterLight(place, facing) * (0.22 + 1.15 * fold);
                        float3 color = lerp(_Tone.rgb * light, HazeColor(), HazeAmount(at) * 0.8);
                        float low = place.y - _Base.y;
                        float fire = exp(-low / (wide * 1.1 + 4.5)) * _Look.w;
                        if (fire > 0.02)
                            color += Fire(0.66 + 0.1 * fire) * (fire * (0.08 + saturate((puff - Puffs(look - float3(0, 0.05, 0))) * 3.4 + 0.08)) * 0.5);
                        float cover = 1.0 - exp(-density * step * 7.0 / wide);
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
