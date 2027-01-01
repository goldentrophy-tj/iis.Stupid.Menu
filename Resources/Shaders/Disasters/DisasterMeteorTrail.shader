// A falling meteor: a white hot head, a burning tail, and the smoke that stays where it flew. One strip along the way, and a quad for the glow of the head
Shader "iiMenu/DisasterMeteorTrail"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _From ("From", Vector) = (0,0,0,0) _To ("To", Vector) = (0,0,0,1) _Look ("Look", Vector) = (0,0,0,0) _Tail ("Tail", Vector) = (0,0,0,0) _Drift ("Drift", Vector) = (0,0,0,0) }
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
            #include "DisasterMeteor.hlsl"

            float4 _From;   // where it starts, and the seconds since then
            float4 _To;     // where it ends, and the seconds to get there
            float4 _Look;   // how wide, how much smoke, a random number, how much of it shows
            float4 _Tail;   // how long it burns behind the head, how hot it is, how green, the seconds the smoke stays
            float4 _Drift;  // how the smoke moves

            // x is how far along, 0 at the head, and below 0 for the glow. y is across
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float4 at : TEXCOORD0; float3 place : TEXCOORD1; float4 screen : TEXCOORD2; float2 more : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 path = _To.xyz - _From.xyz, eye = GetCameraPositionWS();
                float far = length(path), speed = far / _To.w;
                float3 way = path / far;
                float head = min(_From.w / _To.w, 1.0) * far, since = max(_From.w - _To.w, 0.0);
                float pixel = 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                float3 place;
                if (v.vertex.z > 0.5)
                {
                    place = _From.xyz + way * head;
                    float3 to = normalize(place - eye);
                    float wide = max(_Look.x * 9.0, distance(place, eye) * pixel * 7.0);
                    float3 right = normalize(cross(to, float3(0.0, 1.0, 0.001))), up = cross(right, to);
                    // A little to you, so the ground does not cut it in half
                    place += (right * v.vertex.x + up * v.vertex.y) * wide - to * _Look.x;
                    o.at = float4(v.vertex.xy, 0.0, 0.0);
                    o.more = float2(1.0, since);
                }
                else
                {
                    float along = head * (1.0 - v.vertex.x * v.vertex.x);
                    float behind = head - along, old = behind / speed + since;
                    place = _From.xyz + way * along;
                    float smoke = _Look.x * (0.8 + 1.9 * sqrt(old) + 0.25 * old);
                    float3 shake = Noise3Both(float3(along * 0.021, _Look.z * 7.0, _Look.z * 3.0)).xyx - 0.5;
                    place += (_Drift.xyz * old + float3(shake.x, shake.y * 0.5, -shake.x) * (old * 0.9)) * _Look.y;
                    float3 to = place - eye;
                    float wide = max(lerp(_Look.x * 1.6, max(smoke, _Look.x * 1.6), _Look.y), length(to) * pixel * 3.0);
                    place += normalize(cross(way, to) + 0.00001) * (v.vertex.y * wide);
                    o.at = float4(behind, v.vertex.y * wide, along / far, old);
                    o.more = float2(0.0, wide);
                }
                o.place = place;
                o.vertex = TransformWorldToHClip(place);
                o.screen = ComputeScreenPos(o.vertex);
                o.screen.z = -TransformWorldToView(place).z;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float away = distance(i.place, GetCameraPositionWS()), clear = exp(-_DisHaze.a * away * 0.5);
                float soft = saturate((SceneDepth(i.screen) - i.screen.z) / (_Look.x + 0.2)) * saturate(i.screen.z * 0.7 - 0.2);
                float3 green = lerp(1.0, float3(0.55, 1.15, 1.1), _Tail.z);
                float begin = saturate(_From.w / _To.w * 5.0);
                if (i.more.x > 0.5)
                {
                    float far = length(i.at.xy);
                    float ring = saturate(1.0 - far);
                    float light = exp(-far * far * 90.0) * 9.0 + pow(ring, 4.0) * 0.55 + pow(ring, 2.0) * 0.07;
                    float gone = i.more.y > 0.0 ? 0.0 : 1.0;
                    return half4(Shown(Blackbody(_Tail.y * (0.72 + 0.28 * exp(-far * 7.0))) * green * (light * gone * begin * clear * _Look.w * 0.35)) * soft, 0.0);
                }

                float behind = i.at.x, across = i.at.y, old = i.at.w;
                float burn = saturate(1.0 - behind / _Tail.x);
                float4 rip = Noise2(float2(behind * 0.035 / _Look.x + _Look.z, across * 0.22 / _Look.x + _From.w * 0.6));
                // Drawn out to a point, and torn at the edge
                float thick = _Look.x * (0.25 + 0.95 * pow(burn, 1.6)) * saturate(behind / _Look.x + 0.35) * (0.72 + 0.7 * rip.b * (1.0 - burn * 0.5));
                thick = max(thick, away * 1.3 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y));
                float core = exp(-across * across / (thick * thick) * 2.2);
                float heat = lerp(1250.0, _Tail.y, burn * burn) * (0.8 + 0.2 * core) * (0.9 + 0.2 * rip.g);
                float alive = exp(-max(_From.w - _To.w, 0.0) * 5.0);
                float3 fire = Blackbody(heat) * green * (core * burn * begin * alive * 2.2);

                float cover = 0.0;
                float3 smoke = 0.0;
                if (_Look.y > 0.01)
                {
                    float side = across / i.more.y;
                    float along = i.at.z * _To.w * 11.0;
                    float2 at = float2(along * 0.032 + _Look.z * 5.0, side * 0.16 / (1.0 + old * 0.04) + _Look.z * 3.0);
                    float4 big = Noise2(at + old * 0.004), small = Noise2(at * 3.3 + 0.4);
                    float puff = big.g * 0.55 + small.g * 0.3 + small.b * 0.15;
                    float left = saturate(1.0 - old / _Tail.w);
                    cover = saturate((1.0 - side * side - (1.0 - puff) * lerp(1.45, 0.75, left)) * 2.1) * saturate(old * 5.0) * left;
                    cover *= smoothstep(0.05, 0.45, i.at.z) * 0.85 * _Look.y;
                    float3 up = normalize(cross(normalize(_To.xyz - _From.xyz), i.place - GetCameraPositionWS()));
                    float3 bump = normalize(up * (side * 1.1 + (small.g - 0.45) * 1.4) + UNITY_MATRIX_V[2].xyz * 0.7);
                    smoke = float3(0.34, 0.31, 0.29) * DisasterLight(i.place, bump) * (0.6 + 0.9 * puff);
                    smoke += Blackbody(1900.0 * exp(-old * 0.75)) * (0.35 + puff) * 0.8;
                    smoke = lerp(smoke, HazeColor(), HazeAmount(away) * 0.7);
                }
                cover *= soft * _Look.w;
                return half4(smoke * cover + Shown(fire * clear) * (soft * _Look.w), cover);
            }
            ENDHLSL
        }
    }
}
