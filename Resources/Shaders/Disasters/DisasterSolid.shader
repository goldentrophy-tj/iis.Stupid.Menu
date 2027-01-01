// Rocks, planks, leaves and everything else that is hard. Vertex colors, where the alpha is how much it glows.
// With _Orbit at 1 the mesh is a lot of pieces that fly around the funnel of a tornado, and uv2 says where each one is
Shader "iiMenu/DisasterSolid"
{
    Properties { _Orbit ("Orbit", Float) = 0 _Grain ("Grain", Float) = 1.5 _Heat ("Heat", Color) = (4,1.2,0.25,1) _Show ("Show", Float) = 1 }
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
            #include "Funnel.hlsl"

            float _Orbit, _Grain, _Show;
            float4 _Heat;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float4 piece : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float3 place : TEXCOORD0; float3 normal : TEXCOORD1; float3 own : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.own = v.vertex.xyz;
                o.color = half4(v.color.rgb * v.color.rgb, v.color.a);
                if (_Orbit > 0.5)
                {
                    // piece: when it starts, how far out, how fast, and how much of the funnel it climbs
                    float time = _DisClock * (0.05 + 0.07 * v.piece.z) + v.piece.x;
                    float round = frac(time);
                    float climb = round * round * (3.0 - 2.0 * round) * v.piece.w;
                    float out2 = Radius(climb) * (0.7 + v.piece.y * 1.2) + 3.0 * (1.0 - climb) * v.piece.y;
                    float angle = v.piece.x * 91.0 + _Wide.w * (0.35 + 0.5 * v.piece.z) + round * 9.0;
                    float3 middle = Middle(climb) + float3(cos(angle), 0.0, sin(angle)) * out2;
                    middle.y += 0.15 + sin(time * 40.0 + v.piece.y * 30.0) * 0.35 * v.piece.y;
                    float3 axis = normalize(Hash3(v.piece.x * 57.0) - 0.5 + 0.001);
                    float tumble = _DisClock * (2.0 + 7.0 * v.piece.z) + v.piece.x * 40.0;
                    float show = _Show * saturate(round * 12.0) * saturate((1.0 - round) * 8.0);
                    o.place = middle + Turn(v.vertex.xyz, axis, tumble) * show;
                    o.normal = Turn(v.normal, axis, tumble);
                    o.vertex = show < 0.01 ? float4(0.0, 0.0, -10.0, 1.0) : TransformWorldToHClip(o.place);
                    return o;
                }
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.vertex = TransformWorldToHClip(o.place);
                return o;
            }

            half4 frag(v2f i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normal = normalize(i.normal) * (front ? 1.0 : -1.0);
                float2 grain = Noise3Both(i.own * _Grain);
                float detail = Noise3(i.own * _Grain * 4.3 + 0.21);
                float3 color = i.color.rgb * (0.55 + 0.5 * grain.r + 0.35 * detail);
                color *= DisasterLight(i.place, normal);
                // Cracks stay hot the longest
                float hot = saturate(i.color.a * 1.5 - grain.g * 0.9 - detail * 0.25);
                color += _Heat.rgb * hot * hot;
                return half4(InHaze(color, i.place), 1.0);
            }
            ENDHLSL
        }
    }
}
