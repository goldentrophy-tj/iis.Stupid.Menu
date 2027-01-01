// The stones and broken edges along a crack. They jump out when the crack gets to them. uv2 says where each one sits and how far along the crack it is
Shader "iiMenu/DisasterRubble"
{
    Properties { _Grow ("How much of the crack is there", Float) = 1 _Show ("Size", Float) = 1 _Hop ("Meters they jump", Float) = 0.5 }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #define DIS_UNDER_VEIL
            #include "Disaster.hlsl"

            float _Grow, _Show, _Hop;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float4 piece : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float3 place : TEXCOORD0; float3 normal : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float there = saturate((_Grow * 1.25 - v.piece.w) * 4.0), number = Hash(v.piece.xz);
                float3 axis = normalize(Hash3(number * 37.0) - 0.5 + 0.001);
                float turn = (1.0 - there) * 5.0 * number;
                o.place = v.piece.xyz + Turn(v.vertex.xyz - v.piece.xyz, axis, turn) * (_Show * saturate(there * 6.0));
                o.place.y += 4.0 * there * (1.0 - there) * _Hop * number;
                o.normal = Turn(v.normal, axis, turn);
                o.color = half4(v.color.rgb * v.color.rgb, 1.0);
                o.vertex = TransformWorldToHClip(o.place);
                return o;
            }

            half4 frag(v2f i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normal = normalize(i.normal) * (front ? 1.0 : -1.0);
                float3 color = i.color.rgb * (0.45 + 0.6 * Noise3(i.place * 1.7) + 0.5 * Noise3(i.place * 7.1));
                return half4(InHaze(color * DisasterLight(i.place, normal), i.place), 1.0);
            }
            ENDHLSL
        }
    }
}
