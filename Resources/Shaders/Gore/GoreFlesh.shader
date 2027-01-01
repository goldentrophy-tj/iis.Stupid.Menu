Shader "iiMenu/GoreFlesh"
{
    Properties
    {
        _FurColor ("Fur", Color) = (0.36, 0.23, 0.13, 1)
        _Meat ("Meat", Color) = (0.30, 0.03, 0.025, 1)
        _Clot ("Clot", Color) = (0.16, 0.012, 0.01, 1)
        _Wet ("Wet", Range(0, 1)) = 0.6
        _Scale ("Lumps per meter", Float) = 110
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma multi_compile _ IIMENU_GORE_STEREO
        #include "GoreCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _FurColor, _Meat, _Clot;
            float _Wet, _Scale;
        CBUFFER_END

        struct Input
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            float2 flesh : TEXCOORD1;
            float3 spot : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 normal : TEXCOORD1;
            float2 flesh : TEXCOORD2;
            float3 spot : TEXCOORD3;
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
            o.flesh = i.flesh;
            o.spot = i.spot;
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 view = normalize(GetCameraPositionWS() - i.world);
                float3 p = i.spot * _Scale;
                float lumps = Noise(p * 0.55), fibers = Noise(p * float3(1.0, 3.2, 1.0) + lumps * 2.0);
                float3 bump = float3(Noise(p + 7.1), Noise(p + 19.7), Noise(p + 41.3)) - 0.5;
                float3 normal = normalize(normalize(i.normal) + bump * 1.1);
                if (dot(normal, view) < 0.0) normal = reflect(normal, view);

                float3 color = lerp(_Clot.rgb, _Meat.rgb, saturate(lumps * 0.75 + fibers * 0.55));
                color = lerp(color, _Meat.rgb * 1.7 + float3(0.05, 0.03, 0.02), smoothstep(0.72, 0.86, fibers) * 0.45);
                float flesh = smoothstep(0.38, 0.72, i.flesh.x + (lumps - 0.5) * 0.3);
                color = lerp(lerp(_FurColor.rgb * 0.35, _Clot.rgb * 1.3, 0.65), color, flesh);
                color *= Light(normal) * i.flesh.y * 1.5;
                color += Shine(normal, view, 48.0) * _Wet * 0.35 * flesh;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings i) : SV_Target { return i.position.z; }
            ENDHLSL
        }
    }
}
