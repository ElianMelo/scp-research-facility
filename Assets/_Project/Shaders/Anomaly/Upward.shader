// Everything in the control room falls upward (RoomAfflictions, RoomRise): water runs up its walls and stands on its
// ceiling as if that were the floor. Read as a stack:
//   beads      on the floor and whatever is low it gathers into drops, that swell and let go (RoomRise makes the drops).
//   runs       two sizes of them, climbing, each with its heavy head uppermost.
//   the pool   black and still on the ceiling, spreading from where it comes in, with the room in it (a short march
//              through the depth) and a ring for every drop that has fallen into it (_RiseRings).
// The windows' runs are done by a second quad after their panes (_Panes).
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/Upward"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 7
        _Band ("From the first damp to a pool (m)", Float) = 1.9
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 2.1
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Water ("Water", Color) = (0.028, 0.026, 0.021, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-83" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Upward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "Walls.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Share;
                float _Panes;
                half4 _Water;
                half _Amount, _Reach, _Band, _Rough, _Paint;
            CBUFFER_END

            #define RINGS 10
            float4 _RiseRings[RINGS]; // set for all by RoomRise: x, z, when it began (_Time.y), how strong

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            /// How thick water stands on a wall there: it runs up.
            half Climb(float2 uv, half much)
            {
                float2 down = float2(uv.x, -uv.y);
                half big = Runs(down, 0.115, 1.25, 0.16, 0.13).x, small = Runs(down + 0.31, 0.05, 0.7, 0.11, 0.57).x;
                return max(big, small * 0.7) * much;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s) || abs(s.pane - _Panes) > 0.5) discard;
                half4 rough = Noise(s.uv, 1.7), broad = Noise(s.uv + 0.21, 0.42);
                float3 slope = 0;
                half water = 0, damp = 0;

                // ------------------------------------------------ up the walls
                half much = smoothstep(-0.2, 0.6, s.age + (broad.r - 0.45) * 1.2) * s.wall * (1.0 - s.work);
                if (much > 0.01)
                {
                    const float e = 0.003;
                    half h = Climb(s.uv, much);
                    slope += (s.across * (Climb(s.uv + float2(e, 0), much) - h) + s.along * (Climb(s.uv + float2(0, e), much) - h)) * (0.006 / e);
                    water = max(water, smoothstep(0.06, 0.3, h));
                    damp = max(damp, much * smoothstep(0.35, 0.75, rough.r * 0.6 + broad.g * 0.5));
                }

                // ------------------------------------------------ on the ceiling
                half pool = smoothstep(0.0, 0.55, s.age + (broad.r - 0.5) * 1.6) * s.ceiling * s.inside;
                half rim = pool * (1.0 - pool) * 4.0;
                if (pool > 0.01)
                {
                    const float e = 0.03;
                    float2 q = s.p.xz;
                    float2 flow = _Time.y * float2(0.02, 0.013);
                    half h = Noise(q + flow, 0.5).g;
                    float2 g = float2(Noise(q + flow + float2(e, 0), 0.5).g - h, Noise(q + flow + float2(0, e), 0.5).g - h) / e * 0.05;
                    [loop] for (int k = 0; k < RINGS; k++)
                    {
                        float age = _Time.y - _RiseRings[k].z;
                        if (_RiseRings[k].w <= 0.0 || age < 0.0 || age > 5.0) continue;
                        float2 d = q - _RiseRings[k].xy;
                        float r = length(d), off = r - 0.02 - age * 0.34;
                        g += d / max(r, 1e-3) * cos(off * 80.0) * exp(-max(off, 0.0) * 60.0) * exp(min(off, 0.0) * 9.0) * exp(-age * 1.1) / (1.0 + r * 3.0) * _RiseRings[k].w * 0.42;
                    }
                    slope += float3(g.x, 0, g.y) * pool;
                    water = max(water, smoothstep(0.35, 0.6, pool));
                    damp = max(damp, pool);
                    slope += (s.across * (rough.r - 0.5) + s.along * (rough.g - 0.5)) * rim * 0.5; // its edge stands up from the paint
                }

                // ------------------------------------------------ and what is still below
                half4 blister = Crystal(s.uv, 2.6);
                half low = smoothstep(-0.1, 0.7, s.age) * s.ground * (1.0 - s.work) * smoothstep(0.42, 0.62, broad.g);
                half bead = smoothstep(0.35, 0.8, blister.b) * low;
                if (bead > 0.01) slope += (s.across * (Crystal(s.uv + float2(0.002, 0), 2.6).b - blister.b) + s.along * (Crystal(s.uv + float2(0, 0.002), 2.6).b - blister.b)) * 2.2 * low;
                water = max(water, bead * 0.8);
                damp = max(damp, low * 0.75);
                if (max(water, damp) < 0.01) discard;

                float3 n = normalize(s.normal - slope);
                half3 glint;
                Relit(s, n, 380.0, glint);
                half fresnel = 0.05 + 0.95 * pow(1.0 - saturate(dot(n, s.view)), 4.0);
                half found = 0;
                half3 room = 0;
                if (pool > 0.3) room = Reflected(s.p + s.normal * 0.02, reflect(-s.view, n), found);
                half3 mirrored = lerp(s.light * 0.05, room, found);

                colour = s.still;
                cover = 0;
                if (s.pane < 0.5) Lay(s.still * half3(0.5, 0.47, 0.42), damp * 0.8);
                half mirror = lerp(fresnel, max(fresnel, 0.42), pool);
                half3 wet = lerp(s.still * 0.22 + _Water.rgb * s.light, mirrored, mirror) + glint * 1.3;
                Lay(wet, water * lerp(0.92, 0.55, s.pane));
                // The light caught in the edges of it.
                colour += s.light * 0.1 * (saturate(rim) * 0.4 + saturate(length(slope) * 1.5) * water * 0.5) * saturate(dot(slope, float3(0, 1, 0)) + 0.4);

                half alpha = cover * smoothstep(-0.45, -0.2, s.age) * lerp(Unlit(s.still), 1.0, s.pane) * lerp(0.7, 1.0, s.inside) * (1.0 - smoothstep(10.0, 16.0, s.far));
                return half4(max(colour, 0.0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
