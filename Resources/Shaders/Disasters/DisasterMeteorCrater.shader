// A glowing crater on whatever the map has there. The ray goes on below the ground to the floor of a bowl, so it looks deep in both eyes
Shader "iiMenu/DisasterMeteorCrater"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Crater ("Crater", Vector) = (0,0,0,0) _Dirt ("Dirt", Vector) = (0,0,0,0) _ZTest ("ZTest", Float) = 8 _Cull ("Cull", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent-46" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest [_ZTest] Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterMeteor.hlsl"

            float4 _Crater; // seconds since the hit, a random number, how much of it shows
            float4 _Dirt;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 place : TEXCOORD0; float4 screen : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.place);
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            // How deep it is at a point, where 1 is the top of the rim
            float Deep(float2 at)
            {
                float far = length(at) * (0.9 + 0.28 * Noise2Lod(at * 0.13 + _Crater.y, 1.0).r);
                float bowl = saturate(1.0 - far * far * 1.25);
                return bowl * 0.52 * (0.75 + 0.5 * Noise2Lod(at * 0.3 + _Crater.y * 2.0, 1.0).g);
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 eye = GetCameraPositionWS(), place;
                bool found = MapPlace(i.screen, i.place, place);
                float3 facing = MapNormal(place, eye);
                // The box is 4 rims wide, so 2 in here is its edge
                float3 at = TransformWorldToObject(place) * 4.0, way = normalize(TransformWorldToObjectDir(place - eye, false));
                float3 top = normalize(TransformObjectToWorldNormal(float3(0.0, 1.0, 0.0)));
                float far = length(at.xz);
                if (!found || far > 1.98 || abs(at.y) > 0.7)
                    return 0;
                float shape = smoothstep(0.7, 0.35, abs(at.y)) * smoothstep(0.25, 0.55, dot(facing, top));

                float2 down = at.xz;
                if (way.y < -0.02)
                {
                    float3 walk = way / max(-way.y, 0.25) * 0.06;
                    float3 p = float3(at.x, 0.0, at.z);
                    [loop] for (int n = 0; n < 10; n++)
                    {
                        if (-p.y >= Deep(p.xz))
                            break;
                        p += walk;
                    }
                    down = p.xz;
                }
                float deep = Deep(down);
                float2 slope = float2(Deep(down + float2(0.05, 0.0)) - deep, Deep(down + float2(0.0, 0.05)) - deep) / 0.05;
                float4 grit = Noise2(down * 0.42 + _Crater.y), fine = Noise2(down * 1.3 + _Crater.y * 3.0);
                float rim = smoothstep(0.62, 0.9, far) * smoothstep(1.35, 0.95, far);
                float3 normal = normalize(TransformObjectToWorldNormal(normalize(float3(slope.x * 0.9 + (grit.g - 0.5) * 0.7, 1.0, slope.y * 0.9 + (fine.g - 0.5) * 0.7))));

                // Thrown out dirt lies around it in rays
                float turn = atan2(at.z, at.x);
                float ray = Noise2Lod(float2(turn * 0.95 + (grit.r - 0.5) * 0.12, _Crater.y + far * 0.05), 0.0).g * (0.45 + 1.1 * Noise2Lod(float2(turn * 0.318, _Crater.y * 1.7), 0.0).r);
                float cover = max(smoothstep(1.12, 0.86, far + (grit.g - 0.5) * 0.3), saturate((ray * 1.5 - 0.12 - (far - 0.8) * 1.05) * 1.7) * smoothstep(1.95, 1.3, far) * 0.85);
                float3 color = lerp(_Dirt.rgb * 0.16, _Dirt.rgb * 0.75, saturate(rim * 1.1 * grit.g + 0.12)) * (0.45 + 0.85 * fine.g);
                color *= DisasterLight(place, normal) * (1.0 - 0.55 * saturate(deep * 1.9));

                float age = _Crater.x;
                float cracks = saturate(1.25 - abs(grit.r - 0.5) * 7.0 - fine.g * 0.5);
                float heat = 1900.0 * exp(-age / 9.0) * saturate(0.32 + deep * 1.35) * (0.68 + 0.42 * cracks + 0.15 * (1.0 - grit.g));
                color = InHaze(color, place) + Shown(Blackbody(heat) * 2.6) * smoothstep(1.25, 0.8, far);
                cover *= shape * _Crater.z;
                return half4(color * cover, cover);
            }
            ENDHLSL
        }
    }
}
