// The light of fire on the map: what is there gets brighter and warmer. One pass makes what is there up to twice as bright, and one adds a little, so that black walls light up too
Shader "iiMenu/DisasterMeteorLight"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Place ("Place", Vector) = (0,0,0,1) _Glow ("Glow", Vector) = (0,0,0,0) _ZTest ("ZTest", Float) = 8 _Cull ("Cull", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent-45" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        ZWrite Off ZTest [_ZTest] Cull [_Cull]

        HLSLINCLUDE
        #pragma vertex vert
        #pragma multi_compile_instancing
        #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
        #pragma target 4.5
        #include "Disaster.hlsl"
        #include "DisasterMeteor.hlsl"

        float4 _Place;  // where the light is, and how far it goes
        float4 _Glow;   // color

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

        float3 Lit(v2f i)
        {
            float3 eye = GetCameraPositionWS(), place;
            bool found = MapPlace(i.screen, i.place, place);
            float3 normal = MapNormal(place, eye), to = _Place.xyz - place;
            float far = length(to) / _Place.w;
            if (!found || far >= 1.0)
                return 0;
            float near = (1.0 - far * far);
            near *= near / (1.0 + far * far * 14.0);
            return _Glow.rgb * (near * (0.45 + 0.55 * saturate(dot(normal, to) / max(length(to), 0.01))) * exp(-_DisHaze.a * distance(eye, place)));
        }

        half4 frag(v2f i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            return half4(Lit(i), 0.0);
        }

        half4 fragAdd(v2f i) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            return half4(Shown(Lit(i) * float3(0.022, 0.011, 0.005)), 0.0);
        }
        ENDHLSL

        Pass
        {
            Blend DstColor One
            HLSLPROGRAM
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            HLSLPROGRAM
            #pragma fragment fragAdd
            ENDHLSL
        }
    }
}
