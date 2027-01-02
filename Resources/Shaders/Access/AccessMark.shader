// A see-through color with a pattern on top of something that is drawn already. It is tested against the depth, so it never shows through walls.
// Patterns: 0 none, 1 checks, 2 diagonal stripes, 3 dots, 4 grid, 5 level bars, 6 zigzag
Shader "iiMenu/AccessMark"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,0)
        _Pattern ("Pattern", Float) = 2
        _Ink ("Pattern Strength", Float) = 0.8
        _Size ("Pattern Size", Float) = 0.08
        _Lift ("Lift", Float) = 0.001
        _Center ("Center", Vector) = (0,0,0,0)
        _Right ("Right", Vector) = (1,0,0,0)
        _Up ("Up", Vector) = (0,1,0,0)
        _World ("Laid On The World", Float) = 0
        _SteepColor ("Color Of Walls", Color) = (1,1,1,0)
        _SteepPattern ("Pattern Of Walls", Float) = -1
        _Reach ("Reach", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 3.5

            #if defined(IIMENU_STEREO_INSTANCING)
                #define STEREO_INSTANCING_ON 1
            #elif defined(IIMENU_STEREO_MULTIVIEW)
                #define STEREO_MULTIVIEW_ON 1
            #endif

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _Color, _SteepColor;
            float _Pattern, _Ink, _Size, _Lift, _World, _SteepPattern;
            float4 _Center, _Right, _Up, _Reach;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 place : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.place = TransformObjectToWorld(v.vertex.xyz);
                o.vertex = TransformWorldToHClip(o.place + (GetCameraPositionWS() - o.place) * _Lift);
                return o;
            }

            // 1 on the dark part, -1 on the light part, and a soft edge as wide as a pixel
            float Edge(float value, float width)
            {
                return clamp(value / max(width, 1e-4), -1, 1);
            }

            float Draw(float pattern, float2 at)
            {
                float2 wide = fwidth(at) * 0.75, cell = abs(frac(at) - 0.5);
                float wider = max(wide.x, wide.y);
                if (pattern < 1.5) return Edge(0.25 - cell.x, wide.x) * Edge(0.25 - cell.y, wide.y);
                if (pattern < 2.5) return Edge(0.25 - abs(frac(at.x + at.y) - 0.5), wide.x + wide.y);
                if (pattern < 3.5) return Edge(0.3 - length(frac(at * 1.25) - 0.5), wider * 1.25);
                if (pattern < 4.5) return max(Edge(0.1 - cell.x, wide.x), Edge(0.1 - cell.y, wide.y));
                if (pattern < 5.5) return Edge(0.25 - cell.y, wide.y);
                return Edge(0.25 - abs(frac(at.y + abs(frac(at.x * 0.5) - 0.5) * 2) - 0.5), wide.x + wide.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 from = i.place - _Center.xyz;
                float2 at = float2(dot(from, _Right.xyz), dot(from, _Up.xyz));
                half4 color = _Color;
                float pattern = _Pattern;

                if (_World > 0.5)
                {
                    float3 normal = cross(ddx(i.place), ddy(i.place));
                    normal = abs(normal) / max(length(normal), 1e-9);
                    bool steep = normal.y < 0.64;
                    at = !steep ? i.place.xz : normal.x > normal.z ? i.place.zy : i.place.xy;
                    if (steep && _SteepPattern >= 0)
                    {
                        color = _SteepColor;
                        pattern = _SteepPattern;
                    }
                }

                if (pattern > 0.5)
                {
                    float ink = Draw(pattern, at / _Size);
                    // Dark and light together can be seen on every fur color
                    half4 mark = ink > 0 ? half4(0, 0, 0, 1) : half4(1, 1, 1, _World > 0.5 ? 0 : 0.55);
                    mark.a *= abs(ink) * _Ink;
                    float both = mark.a + color.a * (1 - mark.a);
                    color = half4((mark.rgb * mark.a + color.rgb * color.a * (1 - mark.a)) / max(both, 1e-4), both);
                }
                if (_Reach.w > 0)
                    color.a *= saturate((_Reach.w - distance(i.place, _Reach.xyz)) / (_Reach.w * 0.3));
                return color;
            }
            ENDHLSL
        }
    }
}
