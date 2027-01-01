// A tornado you can look through and stand in. Walks along each view ray in steps that fit the distance to the funnel
Shader "iiMenu/DisasterFunnel"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Base ("Base", Vector) = (0,0,0,0) _Bend1 ("Bend1", Vector) = (0,0,0,0) _Bend2 ("Bend2", Vector) = (0,0,0,0) _Bend3 ("Bend3", Vector) = (0,0,0,0) _Wide ("Wide", Vector) = (0,0,0,0) _Dust ("Dust", Vector) = (0,0,0,0) _Look ("Look", Vector) = (0,0,0,0) _Tone ("Tone", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent-40" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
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
            #include "Funnel.hlsl"

            float4 _Look;      // strength from 0 to 1, steps, how ragged, how wide the dust is
            float4 _Tone;      // color of the cloud

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 place : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // The mesh is a tube of rings with the height in y, and is laid around the funnel here
                float h = v.vertex.y;
                float around = max(Radius(h) * 1.25, lerp(_Look.w * 1.3, 0.0, saturate(h * 2.4)));
                o.place = Middle(h) + float3(v.vertex.x, 0.0, v.vertex.z) * around;
                if (h <= 0.0)
                    o.place.y -= 1.5;
                o.vertex = TransformWorldToHClip(o.place);
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 eye = GetCameraPositionWS();
                float3 way = i.place - eye;
                float end = length(way);
                way /= end;
                float ahead = dot(way, -UNITY_MATRIX_V[2].xyz);
                float stop = SceneDepth(i.screen) / max(ahead, 0.05);

                // Everything is between the ground and the top, so the ray only has to be walked there
                float low = _Base.y - 1.5, high = _Base.y + _Base.w;
                float2 span = float2(low - eye.y, high - eye.y) / (abs(way.y) < 0.0001 ? 0.0001 : way.y);
                float from = max(0.0, min(span.x, span.y));
                float to = min(stop, max(span.x, span.y));
                // And no further out than its widest part
                float most = max(_Look.w * 1.3, Radius(1.0) * 1.25) + length(_Bend1.xz) + length(_Bend2.xz) + length(_Bend3.xz);
                float2 off = eye.xz - _Base.xz;
                float a = max(dot(way.xz, way.xz), 0.00001), b = dot(off, way.xz), c = dot(off, off) - most * most, root = b * b - a * c;
                if (root <= 0.0)
                    return 0;
                root = sqrt(root);
                from = max(from, (-b - root) / a);
                to = min(to, (-b + root) / a);
                if (from >= to)
                    return 0;

                float turned = _Wide.w, height = _Base.w;
                float at = from, clear = 1.0;
                float3 glow = 0.0;
                float shake = Dither(i.vertex.xy);
                bool first = true;
                // Fewer steps are also longer ones
                float coarse = lerp(1.0, 56.0 / _Look.y, 0.6);
                int steps = (int)_Look.y;
                float2 sun = normalize(_DisSun.xz + 0.0001);
                [loop] for (int n = 0; n < steps; n++)
                {
                    if (at >= to || clear < 0.02)
                        break;
                    float3 place = eye + way * at;
                    float h = saturate((place.y - _Base.y) / height);
                    float3 middle = Middle(h);
                    float2 out2 = place.xz - middle.xz;
                    float away = length(out2);
                    float wide = Radius(h);
                    float up = pow(h, 6.0);
                    float slope = (1.5 * _Wide.y * sqrt(h) + 7.0 * _Wide.z * up) / height;
                    float flat = 1.0 / sqrt(1.0 + slope * slope);
                    float dustTop = height * 0.24;
                    float dustWide = _Look.w * (0.72 + 0.28 * sqrt(saturate((place.y - _Base.y) / dustTop)));
                    float gap = min((away - wide * 1.12) * flat, max(away - dustWide * 1.15, place.y - _Base.y - dustTop));
                    if (gap > 0.0)
                    {
                        at += max(gap * 0.85, 0.12 + at * 0.004);
                        continue;
                    }
                    float near = away / wide;
                    float step = max(wide * 0.17, 0.16) + at * 0.003;
                    if (away > wide * 1.3)
                        step = max(step, dustWide * 0.1);
                    step *= (1.8 - 0.8 * clear) * coarse;
                    if (first)
                    {
                        first = false;
                        at += step * shake;
                        continue;
                    }

                    // The picture of the noise turns with the wind, faster further in
                    float s, c2;
                    sincos(turned + h * 5.0, s, c2);
                    float2 spun = float2(out2.x * c2 + out2.y * s, out2.y * c2 - out2.x * s);
                    float3 look = float3(spun / (wide + 1.2) * 0.33, place.y * 0.035 - turned * 0.05);
                    float2 noise = Noise3Both(look.xzy, 1);
                    float fine = clear > 0.3 ? Noise3Both(look.xzy * 3.1 + 0.37, 2).r : 0.5;
                    float rough = (noise.r * 0.55 + noise.g * 0.25 + fine * 0.2);

                    // A wall around a clearer middle
                    float cloud = saturate((1.05 - near - (rough - 0.36) * _Look.z * (0.55 + 0.9 * h)) * 4.5) * (0.35 + 0.65 * smoothstep(0.15, 0.75, near));
                    cloud *= smoothstep(1.0, 0.94, h) * (0.5 + 0.5 * smoothstep(0.0, 0.18, h + _Look.x * 0.18 - 0.05));
                    cloud *= 1.0 - up * saturate((near - 0.35) * 1.5);
                    float dusty = place.y - _Base.y, dustNear = away / dustWide;
                    float dirtTop = saturate(1.0 - dusty / dustTop + (rough - 0.5) * 0.9);
                    float dirt = saturate((1.15 - dustNear - (1.0 - rough) * 1.25) * 1.7) * dirtTop * dirtTop * _Dust.a * saturate(dusty * 0.8 + 1.0);
                    float density = (cloud * 2.6 + dirt * 1.3) * _Look.x;
                    if (density > 0.003)
                    {
                        float3 facing = normalize(float3(out2.x, 0.25 * wide, out2.y) + 0.001);
                        // Folds catch the light, the gaps between them are dark
                        float fold = saturate(0.35 + (noise.g - 0.4) * 1.3 + (fine - 0.5) * 0.7);
                        float3 tone = lerp(_Tone.rgb, _Dust.rgb, saturate(dirt * 1.4 / (cloud + dirt + 0.001) + saturate(1.0 - h * 4.5) * 0.5 * _Dust.a));
                        float3 light = DisasterLight(place, facing) * (0.42 + 0.85 * fold) * lerp(1.0, 0.55, smoothstep(0.55, 1.0, h));
                        float3 color = lerp(tone * light, HazeColor(), HazeAmount(at));
                        float cover = 1.0 - exp(-density * step * (5.0 / (wide + 2.0)));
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
