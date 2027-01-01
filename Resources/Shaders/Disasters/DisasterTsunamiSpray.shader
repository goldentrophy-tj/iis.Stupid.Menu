// White water that is thrown off the front: blown off the top, thrown ahead at the foot and falling down the face. Each quad finds its own place from its number
Shader "iiMenu/DisasterTsunamiSpray"
{
    Properties
    {
        [NoScaleOffset] _Puffs ("Puffs", 2D) = "gray" {}
        _Spot ("Spot", Vector) = (0,0,0,130) _Way ("Way", Vector) = (0,1,0,0) _Front ("Front", Vector) = (0,0,1,0) _Level ("Level", Vector) = (0,0,0,0) _Foam ("Foam", Vector) = (0,0,0,0) _Share ("Share", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+4" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterTsunami.hlsl"

            TEXTURE2D(_Puffs); SAMPLER(sampler_Puffs);
            float4 _Foam;
            float _Share;

            struct appdata { float4 vertex : POSITION; float4 seed : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float4 screen : TEXCOORD1; float2 turn : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = float4(0.0, 0.0, -10.0, 1.0);
                float size = _Front.z, wave = saturate(_Front.y / (4.0 * size) - 0.25);
                if (v.seed.w > _Share || wave <= 0.0)
                    return o;
                float life = lerp(0.9, 1.9, v.seed.z), time = _Front.w / life + v.seed.w * 37.0, age = frac(time);
                float3 roll = Hash3(floor(time) * 0.317 + v.seed.w * 173.0 + v.seed.x * 11.0);
                const float wide = 110.0;
                float middle = ToWave(GetCameraPositionWS()).x;
                float side = middle + (frac(roll.x + v.seed.x - middle / wide) - 0.5) * wide;
                // Not everywhere the same, it comes in bursts
                float burst = saturate(Noise2Lod(float2(side * 0.02, _Front.w * 0.05), 0.0).r * 2.6 - 0.6);
                float t = age * life, behind, lift, big, cover = burst;
                float top = Water(side, 5.6 * size).x;
                if (v.seed.y < 0.55)
                {
                    behind = (3.6 + roll.y * 2.5 + t * (1.0 + 5.0 * roll.z)) * size;
                    lift = top + (roll.z * 0.9 - 0.3 + t * (1.5 + 6.5 * roll.y * burst) - 2.9 * t * t) * size;
                    big = lerp(0.3, 1.7, roll.y * roll.z) * (1.0 + age * 0.8);
                }
                else if (v.seed.y < 0.75)
                {
                    behind = (1.4 - t * (1.5 + 3.0 * roll.y)) * size;
                    lift = (0.4 + roll.z * 1.6 + t * (1.5 + 4.0 * roll.y) - 3.6 * t * t) * size;
                    big = lerp(0.18, 0.7, roll.z) * (1.0 + age * 0.6);
                    cover = 0.4 + 0.6 * burst;
                }
                else
                {
                    behind = lerp(4.6, 0.4, age * (0.6 + 0.4 * roll.y)) * size;
                    lift = Water(side, behind).x + 0.2 * size;
                    behind -= 0.9 * size;
                    big = lerp(0.35, 1.3, roll.z * roll.y);
                    cover = 0.8;
                }
                side += (roll.y - 0.5) * 2.0 * t;
                float3 place = FromWave(float3(side, lift, FrontLine(side) - behind));
                float away = distance(place, GetCameraPositionWS());
                big *= size;
                cover *= wave * _Level.z * smoothstep(0.0, 0.12, age) * (1.0 - age * age) * saturate(away * 0.7 - 0.6) * saturate((0.5 - abs(side - middle) / wide) * 8.0) * saturate((_Spot.w - max(abs(side), abs(FrontLine(side)))) * 0.06);
                if (cover < 0.01)
                    return o;
                float s, c;
                sincos(roll.x * 6.28 + age * (roll.z - 0.5) * 3.0, s, c);
                float2 corner = v.vertex.xy;
                float2 spun = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c) * big;
                float3 normal = normalize(Forward() * 0.5 + float3(0.0, 0.8, 0.0));
                o.color = half4(_Foam.rgb * lerp(0.72, 1.0, roll.y) * DisasterLight(place, normal), cover);
                o.color.rgb = lerp(o.color.rgb, HazeColor(), HazeAmount(away));
                place += UNITY_MATRIX_I_V._m00_m10_m20 * spun.x + UNITY_MATRIX_I_V._m01_m11_m21 * spun.y;
                o.vertex = TransformWorldToHClip(place);
                o.screen = ComputeScreenPos(o.vertex);
                o.screen.z = -TransformWorldToView(place).z;
                o.uv = (corner * 0.5 + 0.5 + floor(float2(frac(roll.y * 7.0), frac(roll.z * 7.0)) * 2.0)) * 0.5;
                o.turn = corner * big * 0.35 + roll.xy;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 puff = SAMPLE_TEXTURE2D(_Puffs, sampler_Puffs, i.uv);
                // Torn into drops and strings
                float torn = Noise2(i.turn * 2.2).b * 0.55 + Noise2(i.turn * 0.8).g * 0.45;
                float cover = saturate((saturate(puff.a * 1.3) * 0.75 + torn - 1.47 + i.color.a * 0.35) * 6.0) * i.color.a;
                cover *= saturate((SceneDepth(i.screen) - i.screen.z) * 2.0);
                return half4(i.color.rgb * (0.55 + 0.5 * puff.b + 0.7 * torn) * cover, cover);
            }
            ENDHLSL
        }
    }
}
