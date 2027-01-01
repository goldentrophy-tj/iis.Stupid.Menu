// What the wind drives: snow or sand that lies on everything that looks up and streams over the floor, and with _Sheets at 1 the sheets of it that fly past. One pass over the whole view
Shader "iiMenu/DisasterDrift"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Drift ("Drift", Vector) = (0,0,0,0) _Amount ("Amount", Vector) = (0,0,0,0) _Tint ("Tint", Vector) = (0,0,0,0) _Sheets ("Sheets", Float) = 0 }
    SubShader
    {
        Tags { "Queue" = "Transparent-55" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            float4 _Drift;    // xz the way of the wind, y how far it went (repeats after 2000 m), w how many sheets
            float4 _Amount;   // how much lies, how much streams, how thick the sheets are, how thick what lies is for its color
            float4 _Tint;     // color, and how bright it is on the ground
            float _Sheets;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 way : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // A plane one meter ahead that is larger than any view
                o.way = mul((float3x3)UNITY_MATRIX_I_V, float3(v.vertex.xy * 10.0, -1.0));
                o.vertex = TransformWorldToHClip(GetCameraPositionWS() + o.way);
                return o;
            }

            // 1 where nothing is over it. The shelter map only reaches 24 m, further out everything counts as open. Floor is how high the map is here
            float OpenSky(float3 place, float3 eye, out float floorHeight)
            {
                float2 at = place.xz - 0.5, cell = floor(at), part = at - cell;
                float4 high = float4(ShelterHeight(cell + 0.5), ShelterHeight(cell + float2(1.5, 0.5)), ShelterHeight(cell + float2(0.5, 1.5)), ShelterHeight(cell + 1.5));
                float2 level = lerp(high.xz, high.yw, part.x);
                floorHeight = lerp(level.x, level.y, part.y);
                float4 open = saturate((place.y + 1.2 - high) * 1.6);
                float2 row = lerp(open.xz, open.yw, part.x);
                return lerp(lerp(row.x, row.y, part.y), 1.0, smoothstep(19.0, 23.0, max(abs(place.x - eye.x), abs(place.z - eye.z))));
            }

            half4 Fly(v2f i, float depth)
            {
                float3 eye = GetCameraPositionWS(), way = normalize(i.way);
                float far = depth * length(i.way), clear = 1.0, out2 = 3.5;
                for (int n = 0; n < (int)_Drift.w; n++)
                {
                    float3 at = eye + way * out2;
                    float3 look = float3((dot(at.xz, _Drift.xz) - _Drift.y * 0.8) * 0.02, at.y * 0.09 + n * 0.37, (at.x * _Drift.z - at.z * _Drift.x) * 0.06);
                    float thick = Noise3(look) * 0.65 + Noise3(look * float3(3.0, 3.1, 2.7) + 0.41) * 0.35;
                    clear *= 1.0 - smoothstep(0.42, 0.85, thick) * saturate((far - out2) / (out2 * 0.4)) * _Amount.z;
                    out2 *= 2.1;
                }
                float3 color = lerp(_Tint.rgb * (_DisLight.rgb * 1.1 + 0.05), HazeColor(), 0.45);
                return half4(color, 1.0 - clear);
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_DisHasDepth < 0.5)
                    return 0;
                float4 screen = float4(GetNormalizedScreenSpaceUV(i.vertex), 0.0, 1.0);
                float depth = SceneDepth(screen);
                if (_Sheets > 0.5)
                    return Fly(i, depth);
                float fade = saturate((130.0 - depth) / 50.0) * smoothstep(0.1, 0.25, depth);
                if (fade <= 0.0)
                    return 0;

                // Which way the map faces here, from the neighbors that are on the same surface
                float3 right = ddx(i.way), down = ddy(i.way);
                float4 wide = float4(ddx(screen.xy), 0.0, 0.0), tall = float4(ddy(screen.xy), 0.0, 0.0);
                float4 deep = float4(SceneDepth(screen + wide), SceneDepth(screen - wide), SceneDepth(screen + tall), SceneDepth(screen - tall));
                float3 here = i.way * depth;
                float3 across = abs(deep.x - depth) < abs(deep.y - depth) ? (i.way + right) * deep.x - here : here - (i.way - right) * deep.y;
                float3 along = abs(deep.z - depth) < abs(deep.w - depth) ? (i.way + down) * deep.z - here : here - (i.way - down) * deep.w;
                float3 normal = normalize(cross(across, along) + 0.0000001);
                normal *= dot(normal, i.way) > 0.0 ? -1.0 : 1.0;
                if (normal.y < 0.2)
                    return 0;

                float3 eye = GetCameraPositionWS(), place = eye + here;
                float floorHeight, open = OpenSky(place, eye, floorHeight), lod = log2(max(depth * 0.17, 1.0));
                // Your hands and what you hold stay clean
                fade *= max(smoothstep(1.0, 1.8, depth), saturate(4.0 - abs(place.y - floorHeight) * 6.0));
                float2 on = float2(dot(place.xz, _Drift.xz), place.x * _Drift.z - place.z * _Drift.x);
                float4 big = Noise2Lod(place.xz * 0.045, lod - 1.0), small = Noise2Lod(on * float2(0.26, 0.42), lod + 1.5);
                float face = saturate((normal.y - 0.35) * 2.2);
                float lies = face * (_Amount.x * 1.55 - 0.55) + (big.r - 0.5) * 0.9 + (small.a - 0.5) * 0.5;
                lies = smoothstep(0.02, 0.4, lies) * open * _Amount.w * saturate(_Amount.x * 6.0);

                // Streams run a hand over the floor, so they move against it when you do
                float streams = 0.0;
                if (_Amount.y > 0.01)
                    for (int n = 0; n < 2; n++)
                    {
                        float2 over = on + float2(dot(-here.xz, _Drift.xz), -here.x * _Drift.z + here.z * _Drift.x) * min((0.06 + 0.16 * n) / max(eye.y - place.y, 0.3), 0.5);
                        float snake = (Noise2Lod(float2((over.x - _Drift.y * 0.5) * 0.02, over.y * 0.015), 2.0).r - 0.5) * 0.8;
                        float2 run = float2((over.x - _Drift.y * (1.0 - 0.2 * n)) * 0.03, (over.y + snake) * (0.1 - 0.03 * n) + 0.3 * n);
                        float thread = Noise2Lod(run, lod * 0.5 + 2.2).a, spread = Noise2Lod(run * float2(0.5, 0.6) + 0.27, 2.0).r;
                        streams = max(streams, smoothstep(0.44, 0.74, thread) * smoothstep(0.34, 0.62, spread) * (1.0 - 0.35 * n));
                    }
                streams *= saturate((normal.y - 0.5) * 3.0) * _Amount.y * lerp(0.15, 1.0, open);

                normal = normalize(normal + float3(small.b - 0.5, 0.0, small.a - 0.5) * 0.5);
                float3 light = DisasterLight(place, normal) * (_Tint.a * (0.82 + 0.3 * small.r));
                float cover = (1.0 - (1.0 - lies) * (1.0 - streams)) * fade;
                return half4(lerp(_Tint.rgb * light, HazeColor(), HazeAmount(length(here))), cover);
            }
            ENDHLSL
        }
    }
}
