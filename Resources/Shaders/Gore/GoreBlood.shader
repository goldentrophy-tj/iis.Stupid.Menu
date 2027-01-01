Shader "iiMenu/GoreBlood"
{
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        _Drop ("Drop", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 10
        _ZWrite ("Write depth", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_GORE_STEREO
            #include "GoreCommon.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _MainTex_TexelSize;
                float _Drop, _SrcBlend, _DstBlend, _ZWrite;
            CBUFFER_END

            struct Input
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 level : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                float level : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Input i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(i.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.color = i.color;
                o.uv = i.uv;
                o.level = i.level.x;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 view = normalize(GetCameraPositionWS() - i.world);
                if (_Drop > 0.5)
                {
                    float2 p = i.uv * 2.0 - 1.0;
                    clip(1.0 - dot(p, p));
                    float3 color = i.color.rgb * (0.75 + 0.35 * p.y);
                    color += smoothstep(0.35, 0.05, length(p - float2(-0.3, 0.4))) * 0.22 * max(i.color.r, 0.15);
                    return half4(color, 1);
                }

                float4 shape = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float alpha = shape.a * i.color.a;
                clip(alpha - 0.01);
                float2 slope = ddx(shape.a) * ddx(i.world).xz + ddy(shape.a) * ddy(i.world).xz;
                float3 normal = normalize(normalize(i.normal) + float3(slope.x, 0, slope.y) * 20.0);
                float3 color = i.color.rgb * shape.r * i.level * 1.5;
                color += Shine(normal, view, 80.0) * 0.2 * i.level * smoothstep(0.5, 1.0, shape.a);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
