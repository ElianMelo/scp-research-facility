// The control room freezing (RoomAfflictions): ferns of frost run out over the walls from where the cold comes in,
// edges first, then the wall goes under ice, thick enough to look into, and icicles come down from the ceiling. The windows ice over from
// their corners. Read as a stack:
//   ferns        VFX_Crystal, opened from its brightest lines outwards as the front goes by (opacity mask).
//   edges        curvature of the scene: whatever sticks out goes white before the rest.
//   ice          the room's own picture bent by the swell of the surface (refraction), darkened to blue by its thickness,
//                with cloud, cracks and bubbles lying at depths of their own in it (parallax) and the lamps on its face.
//   icicles      cones in columns, a hand's breadth out from the wall, each a lens: bright at the rims.
//   blows        crack it where something strikes the wall from behind (Marks.hlsl).
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/ColdWalls"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 6.5
        _Band ("From frost to ice (m)", Float) = 1.35
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.6
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Frost ("Frost", Color) = (0.84, 0.95, 1.0, 1)
        _Shade ("Frost in the hollows", Color) = (0.36, 0.55, 0.74, 1)
        _Deep ("What the ice takes out of the light", Color) = (0.2, 0.5, 0.68, 1)
        _Body ("The ice itself", Color) = (0.05, 0.14, 0.2, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-88" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ColdWalls"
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
                half4 _Frost, _Shade, _Deep, _Body;
                half _Amount, _Reach, _Band, _Rough, _Paint;
            CBUFFER_END

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            /// How thick the ice stands: it ran before it froze.
            half Swell(float2 uv) { return Noise(uv * float2(1.0, 0.36), 0.8).r * 0.62 + Noise(uv * float2(1.0, 0.3) + 0.4, 2.7).g * 0.38; }

            /// Icicles of a width, in columns along the wall, hanging from the ceiling. x: 1 on one of them, y: across it, -1 to 1, z: how near its point.
            half3 Hanging(float2 uv, float width, half grown, float seed)
            {
                float x = uv.x / width, n = floor(x);
                half own = Hash1(n * 1.37 + seed * 17.0), other = Hash1(n * 2.9 + seed * 5.0);
                float metres = width * lerp(1.2, 7.5, own * own) * grown * step(0.28, other);
                float down = (_RoomTop - uv.y) / max(metres, 1e-3);
                if (metres < 0.01 || down > 1.0 || down < -0.05) return 0;
                // Knots, where drops froze one over the other.
                half wide = 0.48 * pow(saturate(1.0 - down), 0.72) * (0.9 + 0.1 * sin(down * metres * 85.0 + own * 9.0));
                float side = frac(x) - 0.5 - (other - 0.5) * 0.12 - sin(down * 2.0 + own * 6.0) * 0.03;
                float across_ = side / max(wide, 1e-3);
                return half3(smoothstep(1.0, 0.88, abs(across_)), across_, down);
            }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s) || abs(s.pane - _Panes) > 0.5) discard;
                half4 broad = Noise(s.uv + 0.37, 0.5), rough = Noise(s.uv, 1.9);
                half solid = s.wall * (1.0 - s.pane);
                half ahead = smoothstep(-0.45, 0.35, s.age);
                half closes = smoothstep(0.1, 1.0, s.age + (rough.g - 0.5) * 0.5);
                half thick = smoothstep(0.45, 1.5, s.age + (broad.r - 0.5) * 0.7) * (1.0 - s.work) * lerp(1.0, 0.45, s.ground);
                half3 light = s.pane > 0.5 ? s.light * 0.7 + 0.16 : s.light;
                colour = s.still;
                cover = 0;

                // ------------------------------------------------ the air of it: the colour goes out of the room
                Lay(s.still * half3(0.66, 0.86, 1.04), ahead * 0.6 * (1.0 - s.pane));

                float2 lean = float2(dot(s.view, s.across), dot(s.view, s.along)) / max(0.35, dot(s.view, s.normal));
                half2 broken = thick > 0.05 ? Broken(s) : 0;

                // ------------------------------------------------ ice
                if (thick > 0.01)
                {
                    const float e = 0.012;
                    half high = Swell(s.uv);
                    float2 slope = float2(Swell(s.uv + float2(e, 0)) - high, Swell(s.uv + float2(0, e)) - high) / e;
                    half3 face = normalize(s.normal - (s.across * slope.x + s.along * slope.y) * 0.085 * thick);
                    // What is under it, bent, split a little into its colours.
                    float2 bend = WorldToScreen(s.p - (s.across * slope.x + s.along * slope.y) * 0.018 * thick) - s.screen;
                    half3 under = SpectralSceneColor(s.screen, clamp(bend, -0.03, 0.03), 0.7);
                    float metres = thick * (0.04 + high * 0.07);
                    half3 ice = under * lerp(1.0, _Deep.rgb, saturate(metres * 11.0));
                    // In it, each at its own depth.
                    half cloud = smoothstep(0.42, 0.8, Noise(s.uv - lean * metres * 0.55, 0.9).g * 0.6 + Noise(s.uv - lean * metres * 0.7 + 0.2, 2.3).a * 0.45);
                    float2 at = s.uv - lean * metres * 0.5, below = s.uv - lean * metres;
                    half flaw = smoothstep(0.55, 0.9, Crystal(at + 0.2, 0.42).g) * smoothstep(0.45, 0.68, Noise(at, 0.36).r);
                    half deeper = smoothstep(0.6, 0.95, Crystal(below + 0.6, 0.7).g) * smoothstep(0.42, 0.62, Noise(below + 0.7, 0.4).g) * 0.45;
                    half bubbles = smoothstep(0.55, 0.9, Crystal(at + 0.33, 2.4).b) * smoothstep(0.5, 0.7, Noise(at + 0.11, 0.9).r);
                    ice += _Body.rgb * (light * (0.55 + 1.3 * cloud) + 0.05);
                    ice += _Frost.rgb * light * (flaw * 0.5 + deeper * 0.3 + bubbles * 0.26);
                    // It is whitest where it is struck.
                    ice = lerp(ice, _Frost.rgb * light * 1.05, saturate(broken.x + smoothstep(0.72, 1.0, broken.y) * 0.8));
                    half graze = pow(1.0 - saturate(dot(face, s.view)), 4.0);
                    ice += _Frost.rgb * light * graze * 0.5 + Glints(s, face, 420.0) * 0.85;
                    Lay(ice, smoothstep(0.0, 0.45, thick) * lerp(1.0, 0.5, s.pane));
                }

                // ------------------------------------------------ frost
                half4 fine = Crystal(s.uv, 2.1), big = Crystal(s.uv + 0.37, 0.8);
                half fern = max(big.r, fine.r * 0.85);
                half white = smoothstep(0.76 - 0.62 * ahead, 0.95 - 0.42 * ahead, fern + ahead * 0.1) * ahead;
                // Where the ice is thick it lies on it only in drifts.
                white = saturate(white + closes * 0.62) * lerp(1.0, smoothstep(0.44, 0.7, broad.g * 0.65 + rough.r * 0.4), smoothstep(0.1, 0.8, thick));
                // The middle of a pane stays clear longest.
                white *= lerp(1.0, smoothstep(0.36, 0.66, broad.r * 0.7 + rough.g * 0.35 + s.age * 0.06), s.pane);
                half edge = saturate(SceneCurvature(s.screen, 2.5) * 3.2) * (1.0 - s.pane) * (1.0 - 0.6 * s.work);
                white = max(white, edge * smoothstep(-0.35, 0.3, s.age));
                half lift = Crystal(s.uv + float2(0.0, 0.006), 2.1).r - fine.r;
                half3 rime = lerp(_Shade.rgb, _Frost.rgb, saturate(fern * 0.85 + closes * 0.25 + edge * 0.4)) * (light * (0.6 + lift) + 0.035);
                half sparkle = fine.a * step(0.92, Hash2(floor(s.uv * 80.0) + floor(dot(s.view, float3(37, 51, 29)) * 4.0)));
                Lay(rime + sparkle * light * 1.6, white * 0.94);

                // ------------------------------------------------ icicles
                if (s.wall > 0.5 && s.outside > -0.12 && s.p.y > _RoomTop - 1.1)
                {
                    half grown = smoothstep(0.15, 1.9, s.age);
                    [unroll] for (int k = 0; k < 2; k++)
                    {
                        // The nearer row stands further out from the wall.
                        float width = k == 0 ? 0.062 : 0.115, out_ = k == 0 ? 0.03 : 0.1;
                        half3 shade = Hanging(s.uv - lean * out_ + float2(0.012, 0.03), width, grown, k * 0.41 + 0.13);
                        Lay(colour * 0.45, shade.x * 0.55 * (1.0 - s.pane));
                        half3 h = Hanging(s.uv - lean * out_, width, grown, k * 0.41 + 0.13);
                        if (h.x < 0.01) continue;
                        half rim = h.y * h.y;
                        half streak = smoothstep(0.35, 0.05, abs(h.y + 0.42)), core = smoothstep(0.5, 0.1, abs(h.y - 0.12));
                        half3 icicle = SampleSceneColor(s.screen + float2(h.y * -0.012, 0.004)) * lerp(half3(0.9, 1.0, 1.05), half3(0.5, 0.75, 0.9), core);
                        icicle += _Frost.rgb * light * (streak * 0.75 + pow(rim, 3.0) * 0.4 + 0.07 + smoothstep(0.8, 1.0, h.z) * 0.3);
                        Lay(icicle, h.x * 0.96);
                    }
                }

                half alpha = cover * smoothstep(-0.45, -0.2, s.age) * lerp(Unlit(s.still), 1.0, s.pane);
                alpha *= lerp(0.85, 1.0, s.inside) * (1.0 - smoothstep(10.0, 16.0, s.far));
                return half4(max(colour, 0.0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
