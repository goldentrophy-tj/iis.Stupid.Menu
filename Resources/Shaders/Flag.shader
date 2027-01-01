Shader "iiMenu/Flag"
{
    Properties
    {
        [NoScaleOffset] _Flags ("Flags", 2DArray) = "" {}
        _Slice ("Slice", Float) = -1
        _Color ("Color", Color) = (1,1,1,1)
        _Size ("Size", Vector) = (0.6,0.45,0,0)
        _Near ("Direction At The Pole", Vector) = (1,0,0,0)
        _Far ("Direction At The End", Vector) = (1,0,0,0)
        _Wave ("Wave Height, Phase, Ripples, Flat", Vector) = (0.1,0,7,0)
        _Ground ("Ground", Vector) = (0,1,0,-100000)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "DisableBatching" = "True"
        }

        Pass
        {
            Cull Off

            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 3.5

            #if defined(IIMENU_STEREO_INSTANCING)
                #define STEREO_INSTANCING_ON 1
            #elif defined(IIMENU_STEREO_MULTIVIEW)
                #define STEREO_MULTIVIEW_ON 1
            #endif

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_ARRAY(_Flags);
            SAMPLER(sampler_Flags);
            half4 _Color;
            float _Slice;
            float4 _Size, _Near, _Far, _Wave, _Ground;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // x runs from the pole to the loose end, y from the top of the cloth to the bottom
            float3 Cloth(float2 at, float3 top, float3 pole, float3 side)
            {
                float along = at.x * _Size.x;
                float3 middle = top - pole * (at.y * _Size.y) + (_Near.xyz + (_Far.xyz - _Near.xyz) * (at.x * 0.5)) * along;
                float ripple = at.x * _Wave.z;
                float wave = sin(ripple - _Wave.y + at.y * 1.3) * 0.62 + sin(ripple * 1.9 - _Wave.y * 1.43 - at.y * 2.6 + 1.7) * 0.27 + sin(ripple * 3.3 - _Wave.y * 1.9 + at.y * 4.7 + 4.1) * 0.11;
                float3 place = middle + side * (wave * _Wave.x * _Size.y * at.x * (1.6 - 0.6 * at.x));
                return place + _Ground.xyz * max(0.0, _Ground.w - dot(place, _Ground.xyz) + 0.01 + 0.012 * (wave + 1.0) * at.x);
            }

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float2 at = float2(v.vertex.x, -v.vertex.y);
                o.uv = float2(at.x, 1.0 - at.y);
                if (_Wave.w > 0.5)
                {
                    o.vertex = TransformObjectToHClip(v.vertex.xyz);
                    return o;
                }

                float3 top = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 pole = SafeNormalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0)));
                float3 side = SafeNormalize(cross(_Near.xyz + _Far.xyz, pole));
                float3 place = Cloth(at, top, pole, side);
                o.normal = cross(Cloth(at + float2(0.02, 0.0), top, pole, side) - place, place - Cloth(at + float2(0.0, 0.02), top, pole, side));
                o.vertex = TransformWorldToHClip(place);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 color = _Color;
                if (_Slice > -0.5)
                    color *= SAMPLE_TEXTURE2D_ARRAY(_Flags, sampler_Flags, i.uv, _Slice);
                clip(color.a - 0.5);
                if (_Wave.w < 0.5)
                {
                    half light = dot(SafeNormalize(i.normal), half3(0.62, 0.35, -0.7));
                    half hem = step(0.008, i.uv.x) * step(i.uv.x, 0.992) * step(0.01, i.uv.y) * step(i.uv.y, 0.99);
                    color.rgb *= min(1.0, 0.86 + 0.2 * light) * lerp(0.82, 1.0, hem);
                }
                return half4(color.rgb, 1.0);
            }

            ENDHLSL
        }
    }
}
