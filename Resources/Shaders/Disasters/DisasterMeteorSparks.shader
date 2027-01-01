// Glowing bits that fly out of an impact in arcs, each one a streak. Uses the quads of DisasterFx.Quads
Shader "iiMenu/DisasterMeteorSparks"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Place ("Place", Vector) = (0,0,0,0) _Way ("Way", Vector) = (0,1,0,1) _Look ("Look", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent+8" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterMeteor.hlsl"

            float4 _Place;  // where it hit, and the seconds since then
            float4 _Way;    // away from the ground, and how fast
            float4 _Look;   // how wide they are, a random number, how much of them shows

            struct appdata { float4 vertex : POSITION; float4 seed : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float3 light : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            // Falls with a drag of 0.7
            float3 Flown(float3 go, float time)
            {
                float slowed = (1.0 - exp(-time * 0.7)) / 0.7;
                return _Place.xyz + go * slowed - float3(0.0, 14.0 * (time - slowed), 0.0);
            }

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 seed = frac(v.seed + _Look.y);
                float3 more = Hash3(seed.w * 71.0);
                float last = 0.7 + 2.3 * seed.z * seed.z, time = _Place.w, left = 1.0 - time / last;
                float turn = seed.x * 6.2832, lift = 0.15 + 0.85 * seed.y, out2 = sqrt(1.0 - lift * lift);
                float3 up = _Way.xyz, right = normalize(cross(up, float3(0.13, 0.2, 1.0))), ahead = cross(right, up);
                float3 go = (up * lift + (right * cos(turn) + ahead * sin(turn)) * out2) * (_Way.w * (0.25 + 0.75 * more.x));
                float3 head = Flown(go, time), tail = Flown(go, max(time - 0.045, 0.0));
                float3 place = lerp(tail, head, v.vertex.y * 0.5 + 0.5), to = place - GetCameraPositionWS();
                float away = length(to), wide = _Look.x * (0.4 + more.y), least = away * 1.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float shown = saturate(wide / least);
                place += normalize(cross(head - tail + 0.0001, to)) * (v.vertex.x * max(wide, least));
                o.vertex = left <= 0.0 || time <= 0.0 ? float4(0.0, 0.0, -10.0, 1.0) : TransformWorldToHClip(place);
                o.uv = v.vertex.xy;
                o.light = Blackbody(lerp(1150.0, 2900.0, left * left)) * (shown * saturate(left * 3.0) * _Look.z * 3.0 * exp(-_DisHaze.a * away * 0.5));
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float side = 1.0 - i.uv.x * i.uv.x;
                return half4(Shown(i.light) * (side * side * saturate(i.uv.y * 0.6 + 0.7)), 0.0);
            }
            ENDHLSL
        }
    }
}
