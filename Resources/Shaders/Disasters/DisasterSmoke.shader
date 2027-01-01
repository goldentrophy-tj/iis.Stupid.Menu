// Soft round clouds for particle systems: dust, smoke, steam and spray. They take the light, the haze and the color of the particle
Shader "iiMenu/DisasterSmoke"
{
    Properties
    {
        [NoScaleOffset] _Puffs ("Puffs, 2 by 2. Normal in rg, thickness in b and a", 2D) = "gray" {}
        _Soft ("Meters to fade at the map", Float) = 1
        _Glow ("How much of it shines by itself", Float) = 0
        _Spray ("1 for water that is torn into drops", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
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

            TEXTURE2D(_Puffs); SAMPLER(sampler_Puffs);
            float _Soft, _Glow, _Spray;

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 place : TEXCOORD1; float4 screen : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.place);
                o.screen = ComputeScreenPos(o.vertex);
                o.screen.z = -TransformWorldToView(o.place).z;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 puff = SAMPLE_TEXTURE2D(_Puffs, sampler_Puffs, i.uv);
                // It wears away from the thin parts as it fades
                float cover = saturate((puff.a - (1.0 - i.color.a) * 0.55) * 1.6) * i.color.a;
                if (_Spray > 0.5)
                {
                    float torn = Noise2(i.uv * 1.9 + i.place.xz * 0.06 + i.place.y * 0.05).b * 0.55 + Noise2(i.uv * float2(0.9, 0.5) + i.place.zx * 0.03).a * 0.45;
                    cover = saturate((puff.a * 0.8 + torn * 1.5 - 1.25 - (1.0 - i.color.a) * 0.4) * 2.2) * i.color.a * 0.75;
                    puff.rgb = lerp(half3(0.5, 0.5, 0.8), puff.rgb, 0.3);
                }
                cover *= saturate((SceneDepth(i.screen) - i.screen.z) / max(_Soft, 0.01)) * saturate(i.screen.z * 0.8 - 0.25);
                float3 bump = float3(puff.rg * 2.0 - 1.0, 0.0);
                bump.z = sqrt(saturate(1.0 - dot(bump.xy, bump.xy)));
                float3 normal = UNITY_MATRIX_I_V._m00_m10_m20 * bump.x + UNITY_MATRIX_I_V._m01_m11_m21 * bump.y + UNITY_MATRIX_I_V._m02_m12_m22 * bump.z;
                float3 color = i.color.rgb * lerp(DisasterLight(i.place, normal) * (0.55 + 0.6 * puff.b), 0.6 + 1.2 * puff.b, _Glow);
                color = lerp(color, HazeColor(), HazeAmount(distance(i.place, GetCameraPositionWS())) * (1.0 - _Glow));
                return half4(color * cover, cover);
            }
            ENDHLSL
        }
    }
}
