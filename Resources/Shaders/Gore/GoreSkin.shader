Shader "iiMenu/GoreSkin"
{
    Properties
    {
        _StainTex ("Stain, red amount and green wetness", 2D) = "black" {}
        _Fresh ("Fresh", Color) = (0.42, 0.03, 0.035, 1)
        _Soaked ("Soaked", Color) = (0.16, 0.01, 0.012, 1)
        _Meat ("Meat", Color) = (0.30, 0.03, 0.025, 1)
        _Clot ("Clot", Color) = (0.16, 0.012, 0.01, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_GORE_STEREO
            #include "GoreCommon.hlsl"

            TEXTURE2D(_StainTex);
            SAMPLER(sampler_StainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _StainTex_ST, _Fresh, _Soaked, _Meat, _Clot;
            CBUFFER_END

            float4 _WoundPos[8], _WoundAxis[8], _WoundSide[8];
            float _WoundCount;

            struct Input
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float3 normal : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Input i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.world = TransformObjectToWorld(i.position.xyz) + o.normal * 0.0006;
                o.position = TransformWorldToHClip(o.world);
                o.uv = TRANSFORM_TEX(i.uv, _StainTex);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normal = normalize(i.normal), view = normalize(GetCameraPositionWS() - i.world);
                float2 stain = SAMPLE_TEXTURE2D(_StainTex, sampler_StainTex, i.uv).rg;
                float3 color = lerp(_Fresh.rgb, _Soaked.rgb, stain.r);
                float alpha = smoothstep(0.06, 0.3, stain.r) * 0.96, wet = stain.g * smoothstep(0.25, 0.7, stain.r);

                for (int w = 0; w < (int)_WoundCount; w++)
                {
                    float3 axis = _WoundAxis[w].xyz, side = _WoundSide[w].xyz, d = i.world - _WoundPos[w].xyz;
                    float radius = max(_WoundPos[w].w, 1e-4), seed = _WoundSide[w].w;
                    float2 disc = float2(dot(d, side), dot(d, cross(axis, side))) / radius;
                    float away = length(d) / radius;
                    if (away > 1.5) continue;

                    float3 spot = float3(disc * 3.0, seed);
                    float ragged = away + (Noise(spot) - 0.5) * 0.55 + (Noise(spot * 2.7) - 0.5) * 0.2;
                    float open = 1.0 - smoothstep(0.62, 0.72, ragged), bruise = (1.0 - smoothstep(0.7, 1.15, ragged)) * 0.75;
                    float lumps = Noise(float3(disc * 7.0, seed + 3.0));
                    float3 inside = lerp(_Clot.rgb * 0.35, lerp(_Clot.rgb, _Meat.rgb * 1.3, lumps), smoothstep(0.1, 0.65, ragged));
                    color = lerp(color, lerp(_Soaked.rgb, inside, open), max(open, bruise));
                    alpha = max(alpha, max(open, bruise));
                    wet = max(wet, open * (0.5 + 0.5 * lumps));
                    normal = normalize(normal - (side * disc.x + cross(axis, side) * disc.y) * open * 0.9);
                }

                clip(alpha - 0.01);
                color *= Light(normal) * 1.3;
                color += Shine(normal, view, 60.0) * wet * 0.3;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
