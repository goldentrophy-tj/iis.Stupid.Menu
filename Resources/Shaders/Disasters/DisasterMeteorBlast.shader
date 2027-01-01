// The fire and the dust of an impact: a ball of fire that cools, rises and rolls up into a cloud of dirt. Walks along the view ray
Shader "iiMenu/DisasterMeteorBlast"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Place ("Place", Vector) = (0,0,0,0) _Look ("Look", Vector) = (1,1,1,1) _Dirt ("Dirt", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent+4" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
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
            #include "DisasterMeteor.hlsl"

            float4 _Place;  // where it hit, and the seconds since then
            float4 _Look;   // how big, steps, a random number, how much of it shows
            float4 _Dirt;   // color of the ground, and how many seconds the cloud stays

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

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float age = _Place.w, size = _Look.x;
                float burst = 1.0 - exp(-age * 7.0), slow = 1.0 - exp(-age * 0.5);
                float high = 0.3 + 0.25 * burst + 1.15 * slow, ball = (0.3 + 0.7 * burst) * (0.85 + 0.4 * slow);
                float ringAt = 0.9 * burst + 1.05 * slow, ringWide = 0.3 + 0.22 * slow;
                float left = saturate(1.0 - age / _Dirt.w);

                // Everything in units of its size from here on
                float3 eye = (GetCameraPositionWS() - _Place.xyz) / size, way = normalize(i.place - GetCameraPositionWS());
                float stop = SceneDepth(i.screen) / max(dot(way, -UNITY_MATRIX_V[2].xyz), 0.05) / size;
                float3 off = eye - float3(0.0, 0.85, 0.0);
                float b = dot(off, way), root = b * b - dot(off, off) + 2.3 * 2.3;
                if (root <= 0.0)
                    return 0;
                root = sqrt(root);
                float from = max(0.0, -b - root), to = min(stop, root - b);
                if (way.y < -0.0001)
                    to = min(to, (-0.6 - eye.y) / way.y);
                if (from >= to)
                    return 0;

                float steps = _Look.y, step = (to - from) / steps, at = from + step * Dither(i.vertex.xy), clear = 1.0;
                float3 smoke = 0.0, fire = 0.0;
                float walk = step;
                float inner = 3100.0 * exp(-age * 0.85) + 250.0, roll = 0.9 * (1.0 - exp(-age * 0.45));
                float3 within = Blackbody(inner * 0.66), shift = float3(_Look.z, _Look.z * 3.7, _Look.z * 1.9);
                [loop] for (int n = 0; n < (int)steps; n++, at += walk)
                {
                    if (clear < 0.02 || at >= to)
                        break;
                    float3 p = eye + way * at;
                    float flat = length(p.xz);
                    float3 q = (p - float3(0.0, high, 0.0)) / ball;
                    float3 r = float3(flat - ringAt, p.y - 0.1, 0.0) / ringWide;
                    float round = 1.0 - length(q * float3(1.0, 1.12, 1.0));
                    float stem = (1.0 - flat / (0.5 + 0.35 * slow + 0.25 * saturate(0.4 - p.y))) * 0.85 - saturate((p.y - high) * 3.0);
                    float skirt = (1.0 - length(r)) * 0.75 - saturate(1.5 - left * 2.0);
                    float shape = max(max(round, stem), skirt) - saturate(-0.1 - p.y) * 2.2;
                    if (shape < -0.05)
                        continue;
                    // Up in the middle, down on the outside
                    float3 look = p * (0.33 / (0.45 + 0.55 * ball)) + shift;
                    look.y -= (1.0 - 1.9 * saturate(dot(q.xz, q.xz))) * roll * 0.12;
                    look.xz *= 1.0 - 0.16 * roll;
                    float2 noise = Noise3Both(look, 1);
                    float2 fine = Noise3Both(look * 2.9 + 0.31, 2);
                    float rough = noise.g * 0.58 + fine.g * 0.3 + noise.r * 0.12;
                    float density = saturate((shape * 1.25 - (1.0 - rough) * lerp(1.7, 0.85, left) * (1.0 + 0.45 * saturate((skirt - round) * 3.0)) + 0.33) * 3.2);
                    if (density < 0.01)
                        continue;
                    float cover = 1.0 - exp(-density * walk * lerp(3.0, 7.5, left));
                    float3 facing = normalize(lerp(float3(p.x, 0.35, p.z), q, saturate(round * 3.0 + 0.8)) + (float3(noise, fine.r) - 0.5) * 1.6);
                    float fold = saturate(0.1 + rough * 1.15);
                    float3 tone = lerp(float3(0.1, 0.09, 0.085), _Dirt.rgb, saturate(0.25 + age * 0.35 + (0.5 - p.y) * 0.4));
                    float3 light = DisasterLight(_Place.xyz + p * size, facing) * (0.35 + 0.95 * fold) + within * (0.35 * fold);
                    smoke += tone * light * (cover * clear);
                    // The deeper the folds, the longer they stay hot
                    float heat = inner * (0.5 + 0.62 * saturate(round * 1.1 + 0.35)) * (1.28 - 0.85 * fine.g * saturate(age * 2.5) - 0.25 * noise.g) * lerp(1.0, 0.72, saturate(skirt - round));
                    if (heat > 600.0)
                        fire += Blackbody(heat) * (cover * clear * 1.7);
                    clear *= 1.0 - cover;
                    walk = step * (1.9 - 0.9 * clear);
                }
                float far = distance(GetCameraPositionWS(), _Place.xyz), haze = HazeAmount(far);
                float show = _Look.w * saturate(left * 4.0), full = (1.0 - clear) * show;
                return half4(lerp(smoke * show, HazeColor() * full, haze) + Shown(fire) * (show * (1.0 - haze * 0.6)), full);
            }
            ENDHLSL
        }
    }
}
