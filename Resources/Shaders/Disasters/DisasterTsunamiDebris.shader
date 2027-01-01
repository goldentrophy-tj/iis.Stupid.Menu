// Planks, branches and crates that float on the flood. uv2 says where each one is, how fast it goes and how deep it lies
Shader "iiMenu/DisasterTsunamiDebris"
{
    Properties { _Spot ("Spot", Vector) = (0,0,0,130) _Way ("Way", Vector) = (0,1,0,0) _Front ("Front", Vector) = (0,0,1,0) _Level ("Level", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent-55" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterTsunami.hlsl"

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float4 piece : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half3 color : COLOR; float3 place : TEXCOORD0; float3 normal : TEXCOORD1; float3 own : TEXCOORD2; float wet : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = float4(0.0, 0.0, -10.0, 1.0);
                const float tile = 90.0;
                float time = _Front.w, own = v.piece.x * 40.0;
                float3 eye = ToWave(GetCameraPositionWS());
                float2 at = v.piece.xy * tile + float2(sin(time * 0.11 + own) * 3.0 + sin(time * 0.037 + own * 3.0) * 6.0, time * (0.9 + 0.9 * v.piece.z) + sin(time * 0.09 + own * 2.0) * 3.0);
                at = eye.xz + (frac((at - eye.xz) / tile) - 0.5) * tile;
                float behind = FrontLine(at.x) - at.y;
                float3 water = Water(at.x, behind);
                float wild = water.z * saturate(behind), show = saturate((behind - 1.5) * 0.7) * _Level.z * saturate((0.5 - max(abs(at.x - eye.x), abs(at.y - eye.z)) / tile) * 10.0) * (water.x > -0.5);
                if (show < 0.02)
                    return o;
                float yaw = own * 7.0 + time * (v.piece.z - 0.5) * 0.5;
                float2 rock = float2(sin(time * 1.3 + own), sin(time * 1.1 + own * 2.0)) * (0.09 + 0.9 * wild);
                float3 up = normalize(float3(rock.x, 1.0, rock.y)), axis = normalize(float3(rock.y, 0.0, -rock.x) + 0.0001);
                float3 turned = Turn(Turn(v.vertex.xyz, float3(0.0, 1.0, 0.0), yaw), axis, length(rock));
                float3 middle = FromWave(float3(at.x, water.x + (Noise3(float3(at.x * 0.05, time * 0.045, at.y * 0.05 - time * 0.06)) - 0.5) * 1.1 * (1.0 - wild) - v.piece.w + sin(time * 1.7 + own * 5.0) * 0.04, at.y));
                o.own = v.vertex.xyz;
                o.place = middle + turned * show;
                o.normal = Turn(Turn(v.normal, float3(0.0, 1.0, 0.0), yaw), axis, length(rock));
                o.color = v.color.rgb * v.color.rgb;
                o.wet = saturate(0.5 + turned.y * 4.0);
                o.vertex = TransformWorldToHClip(o.place);
                return o;
            }

            half4 frag(v2f i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normal = normalize(i.normal) * (front ? 1.0 : -1.0);
                float3 color = i.color * (0.5 + 0.5 * Noise3(i.own * 1.5) + 0.4 * Noise3(i.own * float3(6.0, 6.0, 1.3))) * lerp(0.5, 0.85, i.wet);
                return half4(InHaze(color * DisasterLight(i.place, normal), i.place), 1.0);
            }
            ENDHLSL
        }
    }
}
