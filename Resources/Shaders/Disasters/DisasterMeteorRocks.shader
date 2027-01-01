// The hot rocks that an impact throws out. The script says how each of them flies and where it comes down
Shader "iiMenu/DisasterMeteorRocks"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Place ("Place", Vector) = (0,0,0,0) _Look ("Look", Vector) = (0,0,0,0) }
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
            #include "DisasterMeteor.hlsl"

            float4 _Place;      // where it hit, and the seconds since then
            float4 _Look;       // how much of them shows
            float4 _Fly[16];    // velocity, and the seconds until it lands
            float4 _Land[16];   // where it lands, and how big it is

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float4 piece : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half3 color : COLOR; float3 place : TEXCOORD0; float3 normal : TEXCOORD1; float4 own : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                int which = (int)(v.piece.x + 0.5);
                float4 fly = _Fly[which], land = _Land[which];
                float time = min(_Place.w, fly.w);
                float3 middle = _Place.w < fly.w ? _Place.xyz + fly.xyz * time + float3(0.0, -4.9 * time * time, 0.0) : land.xyz;
                float3 axis = normalize(Hash3(which + 3.0) - 0.5 + 0.001);
                float spin = time * 9.0 + which;
                float scale = land.w * _Look.x;
                o.place = middle + Turn(v.vertex.xyz * scale, axis, spin);
                o.normal = Turn(v.normal, axis, spin);
                o.own = float4(v.vertex.xyz + which * 3.1, 1.0 - 0.45 * frac(which * 0.618));
                o.color = v.color.rgb * v.color.rgb;
                o.vertex = scale < 0.001 ? float4(0.0, 0.0, -10.0, 1.0) : TransformWorldToHClip(o.place);
                return o;
            }

            half4 frag(v2f i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normal = normalize(i.normal) * (front ? 1.0 : -1.0);
                float2 grain = Noise3Both(i.own.xyz * 0.5);
                float detail = Noise3(i.own.xyz * 2.1 + 0.21);
                float3 color = i.color * (0.55 + 0.5 * grain.r + 0.35 * detail) * DisasterLight(i.place, normal);
                float heat = 2150.0 * exp(-_Place.w / (8.0 * i.own.w)) * (1.45 - 1.15 * grain.g - 0.25 * detail);
                return half4(InHaze(color, i.place) + Shown(Blackbody(heat) * 3.0), 1.0);
            }
            ENDHLSL
        }
    }
}
