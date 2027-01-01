// Rain, snow, hail, sand and ash around the camera. Every quad finds its own place from its number, so nothing is moved on the processor
Shader "iiMenu/DisasterFall"
{
    // Without these the SRP batcher gives two materials the same values
    Properties { _Box ("Box", Vector) = (0,0,0,0) _Center ("Center", Vector) = (0,0,0,0) _Went ("Went", Vector) = (0,0,0,0) _Speed ("Speed", Vector) = (0,0,0,0) _Shape ("Shape", Vector) = (0,0,0,0) _Tint ("Tint", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"

            float4 _Box;      // how big the box around the camera is, and 1 for splashes on the ground
            float4 _Center;   // the middle of the box, and how many of the quads are used from 0 to 1
            float4 _Went;     // how far everything fell and drifted so far
            float4 _Speed;    // how fast it does that now, for the way the streaks point
            float4 _Shape;    // width, length in seconds of falling or 0 for round, sway, how much bigger the biggest are
            float4 _Tint;     // color and strength

            struct appdata { float4 vertex : POSITION; float4 seed : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : TEXCOORD1; float2 kind : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float2 corner = v.vertex.xy;
                float4 seed = v.seed;
                o.uv = corner;
                if (seed.w > _Center.w)
                {
                    o.vertex = float4(0.0, 0.0, -10.0, 1.0);
                    return o;
                }

                float3 eye = GetCameraPositionWS(), place;
                float alpha = 1.0, size = _Shape.x * lerp(1.0, _Shape.w, seed.w * frac(seed.x * 17.0));
                if (_Box.w > 0.5)
                {
                    // A splash stays where it is for a moment, then it is another one somewhere else
                    float age = _DisClock * 3.3 + seed.w * 7.0, turn = floor(age);
                    age -= turn;
                    float3 roll = Hash3(turn * 0.37 + seed.w * 91.0 + seed.x * 13.0);
                    place.xz = _Center.xz + (frac((roll.xz * _Box.xz - _Center.xz) / _Box.xz) - 0.5) * _Box.xz;
                    place.y = ShelterHeight(place.xz) + 0.012;
                    float grow = size * (0.35 + 0.9 * age);
                    float3 flat = float3(corner.x, 0.0, corner.y) * grow;
                    // Half of them stand up like a little crown
                    if (seed.y > 0.5)
                        flat = (UNITY_MATRIX_I_V._m00_m10_m20 * corner.x + float3(0.0, 1.0, 0.0) * (corner.y * 0.5 + 0.5) * 1.4) * grow * 0.8;
                    o.kind = float2(seed.y > 0.5 ? 2.0 : 1.0, age);
                    alpha = (1.0 - age) * saturate((1.0 - distance(place.xz, eye.xz) / (_Box.x * 0.5)) * 3.0);
                    if (abs(place.y - eye.y) > 30.0)
                        alpha = 0.0;
                    place += flat;
                }
                else
                {
                    place = _Center.xyz + (frac((seed.xyz * _Box.xyz + _Went.xyz * (0.8 + 0.4 * seed.w) - _Center.xyz) / _Box.xyz) - 0.5) * _Box.xyz;
                    float3 sway = sin(_DisClock * (1.1 + seed.w * 1.7) + seed.xyz * 40.0) * _Shape.z;
                    place += sway;
                    if (place.y < ShelterHeight(place.xz))
                        alpha = 0.0;
                    float3 edge = abs(place - _Center.xyz) / (_Box.xyz * 0.5);
                    alpha *= saturate((1.0 - max(edge.x, max(edge.y, edge.z))) * 4.0);

                    float3 to = place - eye;
                    float away = max(length(to), 0.01);
                    alpha *= _Shape.y > 0.0 ? saturate(away * 0.6 - 0.4) : saturate(away * 1.6 - 0.5);
                    // Thinner than a pixel would flicker, so it gets wider and fainter instead
                    float pixel = away * 1.4 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float wide = max(size, pixel);
                    alpha *= size / wide;
                    if (_Shape.y > 0.0)
                    {
                        float3 along = _Speed.xyz * (0.8 + 0.4 * seed.w) * _Shape.y;
                        float3 across = normalize(cross(along, to) + 0.00001) * wide;
                        place += across * corner.x + along * (corner.y * 0.5);
                    }
                    else
                        place += (UNITY_MATRIX_I_V._m00_m10_m20 * corner.x + UNITY_MATRIX_I_V._m01_m11_m21 * corner.y) * wide;
                }

                if (alpha < 0.004)
                {
                    o.vertex = float4(0.0, 0.0, -10.0, 1.0);
                    return o;
                }
                float3 light = DisasterLight(place, float3(0.0, 1.0, 0.0));
                if (_Shape.y > 0.0 && _Box.w < 0.5)
                    light = light * 1.5 + 0.1;   // drops gather the light of the whole sky
                else if (_Box.w < 0.5)
                    light *= lerp(1.0, 1.6, _Tint.b);   // white flakes shine through
                o.color = half4(lerp(_Tint.rgb * light, HazeColor(), HazeAmount(distance(place, eye)) * 0.7), _Tint.a * alpha);
                o.vertex = TransformWorldToHClip(place);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 color = i.color;
                float away = length(i.uv);
                if (i.kind.x > 1.5)
                {
                    // Drops that jump up and apart
                    float2 at = float2(abs(i.uv.x), i.uv.y * 0.5 + 0.5);
                    float arch = abs(at.y - (at.x * 1.7 - at.x * at.x * 1.2) * (1.0 - i.kind.y * 0.4));
                    color.a *= saturate(1.0 - arch * 7.0) * saturate((1.0 - at.x) * 4.0);
                }
                else if (i.kind.x > 0.5)
                    color.a *= saturate(1.0 - abs(away - 0.75) * 6.0) * 0.8;
                else if (_Shape.y > 0.0)
                    color.a *= (1.0 - i.uv.x * i.uv.x) * (1.0 - i.uv.y * i.uv.y * i.uv.y * i.uv.y);
                else
                    color.a *= saturate((1.0 - away) * 2.2);
                return color;
            }
            ENDHLSL
        }
    }
}
