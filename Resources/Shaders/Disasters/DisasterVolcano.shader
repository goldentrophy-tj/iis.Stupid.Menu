// The cone of the volcano with its streams and pool of lava, all in one mesh.
// uv: across the stream from -1 to 1, meters along it, 0 rock 1 stream 2 pool, half its width. Color: r light from the lava, g height from 0 to 1, b how deep in a gully, a how far out
Shader "iiMenu/DisasterVolcano"
{
    Properties { _Lava ("Heat, front, flow, light", Vector) = (1,100,0,1) }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #define DIS_UNDER_VEIL
            #include "Disaster.hlsl"
            #include "DisasterVolcano.hlsl"

            float4 _Lava; // how hot, how far the streams have come, how far they have flowed, and how bright the fountain is

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; half4 color : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; half4 color : COLOR; float3 place : TEXCOORD0; float3 normal : TEXCOORD1; float3 own : TEXCOORD2; float4 uv : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.own = v.vertex.xyz;
                o.color = v.color;
                o.uv = v.uv;
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.vertex = TransformWorldToHClip(o.place);
                return o;
            }

            // Plates of crust with cracks between them: x how open, y fine detail
            float2 Crust(float2 at)
            {
                float4 wide = Noise2(at * 0.19), close = Noise2(at * 0.47 + 0.37);
                float plates = wide.g * 0.6 + close.g * 0.4;
                return float2(1.0 - smoothstep(0.16, 0.5, plates), close.b * 0.6 + wide.r * 0.4);
            }

            float3 Lava(v2f i, float3 normal)
            {
                float2 at, move;
                float heat, edge = 0.0;
                if (i.uv.z > 1.5)
                {
                    at = i.own.xz * 1.6;
                    move = normalize(i.own.xz + 0.01) * 1.1;
                    heat = 1.0;
                }
                else
                {
                    edge = i.uv.x * i.uv.x;
                    at = float2(i.uv.x * i.uv.w, i.uv.y);
                    move = float2(0.0, 1.9 * (1.0 - edge * 0.8));
                    heat = lerp(1.0, 0.62, saturate(i.uv.y / 20.0));
                    clip(_Lava.y - i.uv.y + (Noise2(at * 0.3).r - 0.5) * 1.6);
                    heat += 0.25 * saturate(1.0 - (_Lava.y - i.uv.y) * 0.8);
                }
                // The middle runs faster than the sides, so two pictures of it take turns
                float one = frac(_Lava.z), two = frac(_Lava.z + 0.5);
                float2 crust = lerp(Crust(at - move * one), Crust(at - move * two + 0.5), abs(one * 2.0 - 1.0));
                float open = saturate(crust.x * 1.25 + (crust.y - 0.45) * 0.5);
                float hot = heat * (0.15 + 0.83 * open) * (1.0 - 0.5 * smoothstep(0.35, 1.0, edge)) * _Lava.x;
                hot *= 0.94 + 0.06 * sin(_DisClock * 2.3 + i.uv.y);
                float3 dark = float3(0.03, 0.027, 0.027) * (0.5 + crust.y) * DisasterLight(i.place, normal);
                return dark + Fire(hot) * 1.25;
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 normal = normalize(i.normal), color;
                if (i.uv.z > 0.5)
                    color = Lava(i, normal);
                else
                {
                    float2 big = Noise3Both(i.own * 0.11);
                    float3 at = i.own * 0.42;
                    float mid = Noise3(at), fine = Noise3(i.own * 1.7);
                    float3 slope = float3(Noise3(at + float3(0.02, 0, 0)), Noise3(at + float3(0, 0.02, 0)), Noise3(at + float3(0, 0, 0.02))) - mid;
                    float3 slope2 = float3(Noise3(i.own * 1.7 + float3(0.03, 0, 0)), 0.5 * fine + 0.5 * Noise3(i.own * 1.7 + float3(0, 0, 0.03)), Noise3(i.own * 1.7 + float3(0, 0, 0.03))) - fine;
                    normal = normalize(normal - TransformObjectToWorldDir(slope, false) * 4.5 - TransformObjectToWorldDir(slope2, false) * 1.6);
                    // Black cinders, rusty red where the gas came out, and a dusting of ash where it is flat
                    float rust = smoothstep(0.5, 0.95, i.color.g + (big.r - 0.5) * 1.1);
                    float3 rock = lerp(float3(0.052, 0.049, 0.05), float3(0.15, 0.062, 0.042), rust * 0.75);
                    rock = lerp(rock, float3(0.17, 0.16, 0.155), saturate((normal.y - 0.72) * 2.4) * saturate(big.g * 1.5 - 0.25) * 0.7);
                    float grain = Noise2(i.own.xz * 0.9 + i.own.y * 0.31).b * 0.6 + Noise2(i.own.zx * 0.37 - i.own.y * 0.53).g * 0.4;
                    rock *= (0.35 + 0.75 * mid + 0.4 * fine) * (0.45 + 1.1 * grain) * (1.0 - 0.45 * i.color.b);
                    color = rock * DisasterLight(i.place, normal);
                    float flicker = 0.82 + 0.18 * sin(_DisClock * 7.0 + i.own.x) * sin(_DisClock * 4.3);
                    color += rock * Fire(0.62) * (i.color.r * i.color.r * 5.0 * _Lava.x * saturate((_Lava.y - i.color.a * 37.0) * 0.4 + 1.0) + (0.45 + saturate(i.color.g - 0.45) * 2.6) * _Lava.w * flicker);

                    // Clots of lava that fell back on the slope and cool there
                    float2 cells = i.own.xz * 2.6, cell = floor(cells);
                    float life = _DisClock * 0.14 + Hash(cell + 3.1), turn = floor(life);
                    float3 dice = Hash3(Hash(cell + turn * 7.7) * 100.0);
                    float chance = smoothstep(0.12, 1.0, i.color.g) * 0.75 * _Lava.w;
                    float away = length(frac(cells) - 0.25 - dice.xy * 0.5) * (0.35 + fine * 1.7);
                    float cool = frac(life), spot = step(dice.z, chance) * smoothstep(0.24, 0.08, away / (0.45 + 0.7 * dice.x));
                    color = lerp(color, Fire((0.74 - cool * 0.55) * (0.6 + 0.8 * fine)), spot * saturate(1.15 - cool) * _Lava.x);
                }
                // DisasterVeil is drawn over this and hazes and darkens it once more, except without a depth picture, where it only darkens
                color /= 1.0 - _DisLight.a * 0.72;
                return half4(InHaze(color, i.place), 1.0);
            }
            ENDHLSL
        }
    }
}
