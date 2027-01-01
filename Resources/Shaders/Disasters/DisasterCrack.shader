// A crack in the ground. The mesh is a flat strip that lies on the map, and the depth inside is traced for each pixel. Around it the ground itself breaks into plates
Shader "iiMenu/DisasterCrack"
{
    Properties
    {
        _Crack ("Half width, depth, how far it is open, seed", Vector) = (0.3,0.9,1,0)
        _Grow ("How much of its length is there", Float) = 1
        _Steps ("Steps into the depth", Float) = 16
        _Soil ("Soil", Color) = (0.13,0.085,0.05,1)
        _Crust ("Crust", Color) = (0.2,0.19,0.17,1)
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest+40" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #define DIS_UNDER_VEIL
            #include "Disaster.hlsl"

            float4 _Crack, _Soil, _Crust;
            float _Grow, _Steps;

            // uv: meters along and across, and how close to its end from 0 to 1
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float3 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 uv : TEXCOORD0; float3 place : TEXCOORD1; float3 normal : TEXCOORD2; float3 along : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.place);
                // A bit nearer for the depth test only, the map can be higher between two points of the strip
                float4 nearer = TransformWorldToHClip(o.place + normalize(GetCameraPositionWS() - o.place) * 0.05);
                o.vertex.z = nearer.z / max(nearer.w, 0.01) * o.vertex.w;
                o.normal = v.normal;
                o.along = v.tangent.xyz;
                o.uv = v.uv;
                return o;
            }

            // The same numbers as Earthquake.Jag, so the stones lie on the edge
            float Chance(float n) { n = frac(n * 0.1031); n *= n + 33.33; n *= n + n; return frac(n); }
            float Jag(float at) { float n = floor(at); return lerp(Chance(n), Chance(n + 1.0), at - n) - 0.5; }

            float Width(float end)
            {
                float there = saturate((_Grow * 1.25 - end) * 4.0);
                return _Crack.x * _Crack.z * there * sqrt(saturate(1.0 - end * end));
            }

            // Left and right edge
            float2 Edges(float u, float width)
            {
                float at = u + _Crack.w;
                float middle = Jag(at * 0.9) * 0.55 + Jag(at * 3.1) * 0.16;
                float wide = width * (0.95 + Jag(at * 1.3 + 40.0) * 0.9);
                float fine = min(width * 2.0, 0.12);
                return middle + float2(-wide + Jag(at * 6.0 + 80.0) * fine, wide + Jag(at * 6.7 + 130.0) * fine);
            }

            float Depth(float2 at, float width)
            {
                float2 edge = Edges(at.x, width);
                float inside = min(at.y - edge.x, edge.y - at.y);
                float2 rough = Noise2Lod(float2(at.x, at.y * 1.6) * 0.33 + _Crack.w * 0.07, 0.0).xy;
                float deep = 0.05 + inside * (5.0 + 5.0 * rough.y);
                return inside <= 0.0 ? 0.0 : min(deep, _Crack.y * (0.5 + width) * (0.75 + 0.5 * rough.x));
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float width = Width(i.uv.z);
                clip(width - 0.004);
                float3 normal = normalize(i.normal), along = normalize(i.along - normal * dot(i.along, normal)), across = cross(normal, along);
                float2 at = i.uv.xy, edge = Edges(at.x, width);
                float inside = min(at.y - edge.x, edge.y - at.y), pixel = fwidth(at.y) + 0.001;
                float hole = saturate(inside / pixel + 0.5), outside = max(-inside, 0.0);

                // Plates: every cell leans its own way, so the ground keeps its own color and only its light changes
                float2 bend = float2(Jag(at.y * 1.7 + _Crack.w), Jag(at.x * 1.1 + 200.0));
                float2 wall = at * float2(1.5, 2.6) + bend * 1.3 + _Crack.w, cell = floor(wall);
                float near = 9.0, second = 9.0;
                float2 mine = 0.0, off = 0.0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 id = cell + float2(x, y), gap = id + float2(Hash(id), Hash(id + 7.3)) - wall;
                        float away = dot(gap, gap);
                        if (away < near) { second = near; near = away; mine = id; off = gap; }
                        else if (away < second) second = away;
                    }
                float border = (sqrt(second) - sqrt(near)) / 2.6, reach = 0.22 + width * 1.9, lean = Hash(mine + 3.1);
                float broken = saturate(1.25 - outside / reach) * saturate(width * 9.0) * step(outside / reach, 0.2 + lean * 0.95);
                float2 way = float2(Hash(mine + 11.0), Hash(mine + 17.0)) * 2.0 - 1.0;
                float light = (way.x * 0.18 + dot(off, way) * 0.3) * broken;
                float crackLine = (1.0 - smoothstep(0.002, 0.005 + 0.026 * broken * broken + pixel * 0.5, border)) * broken;
                crackLine *= smoothstep(0.2, 0.45, Hash(mine + 23.0) + 0.4 * exp(-outside * 6.0));
                float4 noise = Noise2(at * 1.7 + _Crack.w * 0.13);
                // Dirt that came out, thick at the edge and only crumbs further out
                float dirt = saturate((noise.b * 0.6 + noise.g * 0.75 - 0.35 - outside / (0.12 + width * 0.9)) * 5.0) * saturate(width * 9.0);
                float shade = saturate(saturate(-light) + crackLine * 0.85 + 0.35 * exp(-outside * 22.0));
                float3 color = saturate(light) * 0.3 * _DisLight.rgb * (1.0 - shade);
                float cover = shade;
                float3 ground = _Soil.rgb * (0.7 + 0.9 * noise.b) * DisasterLight(i.place, normalize(normal + along * (noise.r - 0.5) + across * (noise.b - 0.5)));
                color = lerp(color, InHaze(ground * (1.0 - crackLine * 0.6), i.place), dirt * 0.85);
                cover = lerp(cover, 1.0, dirt * 0.85);

                if (hole > 0.0)
                {
                    float3 view = i.place - GetCameraPositionWS();
                    float2 slide = float2(dot(view, along), dot(view, across)) / max(-dot(view, normal), 0.02 * length(view));
                    float deepest = _Crack.y * (0.5 + width) * 1.25, stepSize = deepest / _Steps, depth = 0.0, last = Depth(at, width), now = last;
                    for (int s = 0; s < (int)_Steps; s++)
                    {
                        depth += stepSize;
                        now = Depth(at + slide * depth, width);
                        if (now <= depth)
                            break;
                        last = now;
                    }
                    // Halfway back to where the ray really went in
                    float low = depth - stepSize, high = depth;
                    for (int r = 0; r < 4; r++)
                    {
                        float half_ = (low + high) * 0.5;
                        if (Depth(at + slide * half_, width) <= half_) high = half_; else low = half_;
                    }
                    depth = high;
                    float2 hit = at + slide * depth, walls = Edges(hit.x, width);
                    float side = hit.y - walls.x < walls.y - hit.y ? 1.0 : -1.0;
                    float4 rock = Noise2Lod(float2(hit.x * 0.9, depth * 1.4 + hit.y * 0.5) + _Crack.w * 0.11, 0.0);
                    float floorPart = smoothstep(0.55, 1.0, depth / deepest * 1.25);
                    float3 face = normalize(across * side * (1.0 - floorPart * 0.7) + normal * (0.35 + floorPart) + along * (rock.b - 0.5) * 1.6 + normal * (rock.g - 0.5) * 1.2);
                    float crust = 1.0 - smoothstep(0.05, 0.075, depth + (rock.b - 0.5) * 0.05);
                    float layers = 0.75 + 0.5 * Noise2Lod(float2(hit.x * 0.12, depth * 2.3), 0.0).b;
                    float3 stone = lerp(_Soil.rgb * layers, _Crust.rgb, crust) * (0.45 + 1.1 * rock.b);
                    float3 deep = stone * DisasterLight(i.place, face) * 2.0 * exp(-depth * 3.4);
                    color = lerp(color, InHaze(deep, i.place), hole);
                    cover = lerp(cover, 1.0, hole);
                }
                // The strip ends here
                float end = saturate((1.0 - i.uv.z) * 12.0);
                return half4(color, cover) * end;
            }
            ENDHLSL
        }
    }
}
