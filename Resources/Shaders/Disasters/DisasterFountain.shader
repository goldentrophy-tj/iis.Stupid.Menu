// The lava fountain. Every quad is a clot of lava on its own arc, worked out from the time of the last two bursts, so nothing has to be sent each frame.
// The first few quads are the glow around it
Shader "iiMenu/DisasterFountain"
{
    Properties { _Vent ("Vent", Vector) = (0,0,0,1) _Bursts ("Bursts", Vector) = (99,0,99,0) _Power ("Power", Vector) = (1,1,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent+2" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterVolcano.hlsl"

            float4 _Vent;   // where it comes out, and the size
            float4 _Bursts; // seconds since the last even and odd burst, and how strong each was
            float4 _Power;  // how much there is between bursts, glow, and the wind in xz

            struct appdata { float4 vertex : POSITION; float4 seed : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 look : TEXCOORD1; float3 place : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 eye = GetCameraPositionWS(), dice = Hash3(v.seed.w * 913.0);
                float size = _Vent.w, root = sqrt(size);
                o.uv = v.vertex.xy;
                if (v.seed.w < 0.002)
                {
                    float3 back = eye - _Vent.xyz;
                    float far = length(back);
                    back /= max(far, 0.01);
                    float3 side = normalize(cross(float3(0, 1, 0), back) + float3(0.0001, 0, 0));
                    float wide = 15.0 * size;
                    o.place = _Vent.xyz + float3(0, 2.0 * size, 0) + back * min(5.0 * size, far * 0.6) + (side * v.vertex.x + cross(back, side) * v.vertex.y) * wide;
                    o.look = float4(0.62, _Power.y * 0.3 * smoothstep(3.0, 24.0, far / size), 2.0, 0.0);
                    o.vertex = TransformWorldToHClip(o.place);
                    return o;
                }

                bool gas = dice.x < 0.1, calm = dice.x < 0.45;
                float time, power;
                if (calm)
                {
                    float period = 1.3 + dice.y, at = _DisClock / period + v.seed.x;
                    time = frac(at) * period;
                    dice = Hash3(v.seed.w * 913.0 + floor(at) * 1.37);
                    power = _Power.x * 0.5 * (0.5 + 0.7 * dice.y);
                }
                else
                {
                    bool odd = dice.y > 0.5;
                    time = (odd ? _Bursts.y : _Bursts.x) - v.seed.x * v.seed.x * 1.7;
                    power = (odd ? _Bursts.w : _Bursts.z) * (0.5 + 0.55 * v.seed.y);
                }
                float angle = v.seed.z * 6.2832 + dice.z * 3.0, lean = sqrt(frac(dice.z * 7.3)) * (calm ? 0.3 : 0.24);
                float3 speed = float3(cos(angle) * lean, 1.0, sin(angle) * lean) * (20.0 * power * root);
                float last = speed.y / 4.9 * 1.15 + 0.5;
                if (gas)
                {
                    speed *= 0.55;
                    last = 1.1;
                }
                float old = time / last;
                if (time < 0.0 || old > 1.0 || power < 0.03)
                {
                    o.vertex = float4(0, 0, -10, 1);
                    return o;
                }
                float3 start = _Vent.xyz + float3(cos(angle * 3.0), 0, sin(angle * 3.0)) * (0.7 * size * frac(dice.z * 3.1));
                float3 way = speed + float3(_Power.z, gas ? 0.0 : -9.8 * time, _Power.w);
                o.place = start + speed * time + float3(_Power.z * time, gas ? 0.0 : -4.9 * time * time, _Power.w * time);
                float distance = length(eye - o.place);
                float3 back = (eye - o.place) / max(distance, 0.01);
                if (gas)
                {
                    float3 side = normalize(cross(float3(0, 1, 0), back) + float3(0.0001, 0, 0));
                    o.place += (side * v.vertex.x + cross(back, side) * v.vertex.y) * (0.7 + 1.5 * old) * size;
                    o.look = float4(0.78 - 0.4 * old, 0.42 * sin(saturate(old) * 3.14) * saturate(power * 2.0), 1.0, v.seed.x * 9.0);
                }
                else
                {
                    float clot = (0.02 + 0.07 * v.seed.y * v.seed.y * v.seed.y) * root, thin = clot;
                    clot = max(clot, distance * 0.0011);
                    float3 along = way - back * dot(way, back);
                    float fast = length(along);
                    along = fast > 0.1 ? along / fast : float3(0, 1, 0);
                    o.place += cross(along, back) * (v.vertex.x * clot) + along * (v.vertex.y * (clot + fast * 0.03));
                    // Small ones cool first
                    float cool = old * lerp(0.85, 0.5, v.seed.y);
                    o.look = float4(0.88 - cool * 0.85, saturate((1.0 - old) * 5.0) * saturate(thin / clot * 1.6), 0.0, v.seed.x * 31.0);
                }
                o.vertex = TransformWorldToHClip(o.place);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float away = dot(i.uv, i.uv);
                float3 color;
                float cover = 0.0;
                if (i.look.z > 1.5)
                {
                    float glow = exp(-away * 5.0) * saturate(1.0 - away);
                    color = float3(1.0, 0.27, 0.05) * (glow * glow * i.look.y);
                }
                else if (i.look.z > 0.5)
                {
                    float soft = saturate(1.0 - away) * saturate(Noise2(i.uv * 0.23 + i.look.w).g * 2.2 - 0.25);
                    color = Fire(i.look.x * (0.75 + 0.25 * soft)) * (soft * i.look.y);
                }
                else
                {
                    float shape = 1.0 - smoothstep(0.45, 1.0, away + (Noise2(i.uv * 0.16 + i.look.w).g - 0.4) * 1.6);
                    cover = shape * i.look.y;
                    color = Fire(i.look.x) * (cover * 1.25);
                }
                return half4(color * (1.0 - 0.6 * HazeAmount(distance(i.place, GetCameraPositionWS()))), cover * 0.8);
            }
            ENDHLSL
        }
    }
}
