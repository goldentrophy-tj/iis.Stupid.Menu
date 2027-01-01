// The whole water of a tsunami in one layer: the breaking front, the swell behind it and the flood. It works from above and from below
Shader "iiMenu/DisasterTsunami"
{
    Properties
    {
        _Spot ("Spot", Vector) = (0,0,0,130) _Way ("Way", Vector) = (0,1,0,0) _Front ("Front", Vector) = (0,0,1,0) _Level ("Level", Vector) = (0,0,0,0)
        _SkyUp ("Sky", Vector) = (0,0,0,0) _SkyLow ("Sky low", Vector) = (0,0,0,0) _Water ("Water", Vector) = (0,0,0,0) _Foam ("Foam", Vector) = (0,0,0,0) _Detail ("Detail", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-45" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ IIMENU_STEREO_INSTANCING IIMENU_STEREO_MULTIVIEW
            #pragma target 4.5
            #include "Disaster.hlsl"
            #include "DisasterTsunami.hlsl"

            float4 _SkyUp, _SkyLow, _Water, _Foam;
            float _Detail;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 place : TEXCOORD0; float3 normal : TEXCOORD1; float4 wave : TEXCOORD2; float4 screen : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };

            // In wave space, with the bumps
            float3 Bumps(float side, float behind, out float3 water)
            {
                water = Water(side, behind);
                float along = FrontLine(side) - behind, size = _Front.z;
                float3 at = float3(side, water.x, along);
                float wild = water.y * water.z * water.z;
                // The top falls over the face
                at.z += size * 0.8 * wild * smoothstep(0.55, 1.0, water.y) * (1.0 - smoothstep(5.5 * size, 9.0 * size, behind));
                float3 own = float3(side, water.x * 0.8 + _Front.w * 2.2, -behind) / size;
                float big = Noise3(own * 0.085 + 0.13), small = Noise3(own.zxy * 0.15 + _Front.w * 0.02);
                float bump = (big - 0.5) * 1.5 + (small - 0.5) * 0.2;
                wild = max(wild, 0.45 * smoothstep(-1.2 * size, 0.3 * size, behind) * water.z);
                at += lerp(float3(0.0, 0.2, 0.95), float3(0.0, 0.7, 0.45), water.y) * (bump * wild * size * 0.7);
                float near = saturate(1.4 - abs(behind) / (60.0 * size));
                at.y += (Noise3(float3(side * 0.05, _Front.w * 0.045, along * 0.05 - _Front.w * 0.06)) - 0.5) * 1.1 * near * saturate(_Level.w * 0.5) * (1.0 - wild) * (water.y > 0.0 || _Level.y > 0.0);
                return at;
            }

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float side = v.vertex.x, edgeAt = FrontLine(side);
                float behind = edgeAt - clamp(edgeAt - v.vertex.z * lerp(_Front.z, max(_Front.z, 1.0), saturate(abs(v.vertex.z) / 30.0 - 0.5)), -_Spot.w, _Spot.w);
                float3 water, skip, at = Bumps(side, behind, water);
                float gap = 0.45 * _Front.z;
                float3 right = Bumps(side + gap, behind + FrontLine(side + gap) - edgeAt, skip) - at, back = Bumps(side, behind + gap, skip) - at;
                o.normal = normalize(cross(right, back));
                o.normal = Side() * o.normal.x + float3(0.0, o.normal.y, 0.0) + Forward() * o.normal.z;
                // The rim hangs down, so there is no gap at the horizon from below
                at.y -= 80.0 * (max(abs(side), abs(edgeAt - behind)) > _Spot.w - 0.01);
                o.place = FromWave(at);
                o.wave = float4(behind, water.y, water.z, at.x);
                o.vertex = TransformWorldToHClip(o.place);
                o.screen = ComputeScreenPos(o.vertex);
                o.screen.z = -TransformWorldToView(o.place).z;
                return o;
            }

            // Height and the two slopes
            float3 Slopes(float2 at, float scale)
            {
                const float e = 1.0 / 220.0;
                at *= scale;
                float here = Noise2(at).r;
                return float3(here, Noise2(at + float2(e, 0.0)).r - here, Noise2(at + float2(0.0, e)).r - here);
            }

            half4 frag(v2f i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 wave = ToWave(i.place);
                float size = _Front.z, behind = i.wave.x, time = _Front.w;
                // No water on dry land before the front
                clip(_Level.y < 0.0 && behind < -1.2 * size ? -1.0 : 1.0);
                float edge = (front ? saturate((_Spot.w - max(abs(wave.x), abs(wave.z))) * 0.06) : 1.0) * _Level.z;
                float3 eye = GetCameraPositionWS() - i.place;
                float away = length(eye);
                eye /= away;
                float3 normal = normalize(i.normal);
                bool above = front;
                // From below only the swell shows, not every fold
                if (!above)
                    normal = normalize(normal + float3(0.0, 1.5, 0.0));
                float wild = saturate(i.wave.y * 1.2) * i.wave.z;

                // The flood turns as it flows, in two phases that take turns
                float2 flat = wave.xz / size;
                float2 turn = Noise2(flat * 0.011 + float2(0.0, -time * 0.003)).rg * 2.0 - 1.0;
                float2 flow = float2(turn.x, 0.8 + turn.y) * _Level.w * 0.5;
                float phase = frac(time * 0.14), phase2 = frac(time * 0.14 + 0.5), swap = abs(phase * 2.0 - 1.0);
                float2 one = flat - flow * (phase - 0.5) * 5.0, two = flat - flow * (phase2 - 0.5) * 5.0 + 31.7;
                float4 deep1 = Noise2(one * 0.045), deep2 = Noise2(two * 0.045);
                float4 wide = lerp(deep1, deep2, swap);
                float4 thin = lerp(Noise2(one * 0.21), Noise2(two * 0.21), swap);
                float3 ripple = Slopes(flat + turn * 1.5 - float2(0.1, 0.55) * time, 0.07) + Slopes(flat.yx * float2(1.0, -1.0) + turn.yx - float2(0.35, 0.2) * time + 9.0, 0.19) * 0.6;
                // Foam lies in bands and lace, more of it close behind the wave
                float trail = exp(-max(behind, 0.0) / (34.0 * size)) * saturate(_Front.y);
                float patch = saturate((wide.r * 0.7 + wide.g * 0.5 - 0.5 + trail * 0.25) * 2.0);
                float lace = smoothstep(0.52, 0.8, 1.0 - thin.g + patch * 0.08 + (thin.b - 0.5) * 0.35);
                float calm = patch * (0.12 + 0.88 * lace) * lerp(0.75, 1.0, trail);
                float steep = saturate(max(wild * 2.0, 2.5 - abs(normal.y) * 3.0));
                // The front goes with the wave and rolls down its face
                // Without the bumps, or the pattern would fold where they are steep
                float up = Water(wave.x, behind).x;
                float3 roll = float3(wave.x, up * 0.62 + time * 3.4, -behind * 0.8) / size;
                roll += (Noise3(roll * 0.09 + 0.37) - 0.5) * 0.8;
                float2 lump = Noise3Both(roll * 0.13), froth = Noise3Both(roll.zxy * float3(0.4, 0.4, 0.5) + 0.3);
                float grain = Noise2(float2(wave.x, up * 0.8 - behind * 0.7 + time * 2.6) / size * 0.33).b;
                float strand = _Detail > 0.5 ? Noise2(float2(up * 0.9 - behind * 0.6 + time * 4.2, wave.x + lump.r * 1.2) / size * 0.12).a : 0.5;
                float lip = smoothstep(0.72, 1.0, i.wave.y), foot = smoothstep(2.8 * size, 0.2 * size, behind) * saturate(_Front.y);
                float height = lump.g * 0.34 + froth.g * 0.2 + grain * 0.16 + strand * 0.46 - 0.07 + 0.12 * steep * (1.0 - smoothstep(0.1, 0.45, i.wave.y));
                // Some of the top is still a clean dark wall
                float clean = 0.6 * smoothstep(0.55, 0.75, Noise2(float2(wave.x * 0.011, time * 0.012)).r) * smoothstep(0.45, 0.8, i.wave.y);
                // Muddy water shows in the middle of the face, between the foam of the top and of the foot
                clean = max(clean, 1.1 * smoothstep(0.1, 0.3, i.wave.y) * (1.0 - smoothstep(0.7, 0.95, i.wave.y)));
                float broken = smoothstep(0.42 + clean * 0.25, 0.68 + clean * 0.17, height + (froth.r - 0.5) * 0.2) * smoothstep(0.02, 0.3, wild);
                broken = max(broken, smoothstep(2.6 * size, 0.0, behind) * smoothstep(0.4, 0.64, height) * saturate(_Front.y));

                // Where the water meets things
                float thick = SceneDepth(i.screen) - i.screen.z, deep = max(thick, 0.0) * lerp(1.0, abs(eye.y), 0.5);
                float shore = above ? smoothstep(0.75, 0.0, thick - (thin.g - 0.5) * 0.9) * smoothstep(0.25, 0.6, thin.b * 0.6 + thin.g * 0.5) * saturate(_Level.w) : 0.0;
                float foam = saturate(max(max(calm, broken), shore * 0.9));

                float rough = lerp(1.0, 0.35, saturate(away / 70.0));
                float3 across = Side(), ahead = Forward();
                float3 wet = normalize(normal - (across * ripple.y + ahead * ripple.z) * ((above ? 2.2 : 1.4) * rough));
                float3 light = DisasterLight(i.place, wet), color;
                float3 body = _Water.rgb * (0.75 + 0.5 * wide.r);
                float cover;
                if (above)
                {
                    float look = saturate(dot(wet, eye));
                    float mirror = (0.03 + 0.9 * pow(1.0 - look, 5.0)) * (1.0 - 0.3 * saturate(wild * 2.0));
                    float3 off = reflect(-eye, wet);
                    float3 sky = lerp(_SkyLow.rgb, _SkyUp.rgb, saturate(off.y * 1.2)) * (_DisLight.rgb * 1.25);
                    // Light comes through the thin top of the wave
                    body = lerp(body, _Water.rgb * float3(1.7, 2.6, 2.3) + 0.02, smoothstep(0.45, 1.0, i.wave.y) * i.wave.z * 0.8);
                    color = body * light;
                    cover = 1.0 - exp(-deep * 1.5);
                    cover = lerp(cover, lerp(1.0, 0.86, lip), saturate(wild * 1.5));
                    cover = max(cover, mirror * 0.9);
                    color = lerp(color * cover, sky, mirror);
                    color += _DisLight.rgb * pow(saturate(dot(off, _DisSun.xyz)), 60.0) * 1.1 * (1.0 - foam);
                }
                else
                {
                    // From below only a round window of the sky is left
                    float window = smoothstep(0.2, 1.0, abs(dot(wet, eye)));
                    cover = lerp(0.96, 0.62, window);
                    color = lerp(_Water.rgb * 0.55, _SkyLow.rgb * float3(0.7, 0.95, 0.88), window * window) * _DisLight.rgb * cover;
                    foam *= 0.3;
                    float murk = HazeAmount(away);
                    color = lerp(color, color / cover, murk);
                    cover = lerp(cover, 1.0, murk);
                }

                // The bumps of the foam, from how its height changes over the screen
                float crown = lerp(thin.b * 0.012, (lump.g * 0.4 + froth.g * 0.2 + grain * 0.05) * size, steep);
                float3 px = ddx(i.place), py = ddy(i.place), r1 = cross(py, normal), r2 = cross(normal, px);
                float area = dot(px, r1);
                float3 puffy = normalize(abs(area) * normal - sign(area) * (ddx(crown) * r1 + ddy(crown) * r2) * rough);
                puffy = lerp(puffy, -eye, above ? 0.0 : 1.0);
                float hollow = lerp(0.45 + 0.5 * lace, smoothstep(0.38, 0.8, height + (grain - 0.5) * 0.25), steep);
                float3 white = lerp(lerp(_Water.rgb * 1.6, _Foam.rgb, 0.45), _Foam.rgb, hollow) * lerp(DisasterLight(i.place, puffy), _DisLight.rgb * 0.85, lerp(0.45, 0.7, steep)) * (above ? 1.45 : 0.35);
                color = lerp(color, white, foam);
                cover = lerp(cover, 1.0, foam);
                // Spray hangs in front of it
                float spray = steep * saturate(_Front.y / (4.0 * size)) * (0.03 + 0.4 * max(lip, foot) * smoothstep(0.4, 0.75, Noise3(float3(wave.x * 0.045, wave.y * 0.07 - time * 0.1, time * 0.13)))) * above;
                color = lerp(color, _Foam.rgb * _DisLight.rgb * 1.05, spray);

                float soft = saturate(thick * 9.0) * edge;
                color = lerp(color, HazeColor() * cover, HazeAmount(away));
                return half4(color, cover) * soft;
            }
            ENDHLSL
        }
    }
}
