// The control room cut open and sewn up again (RoomAfflictions): the paint pales to something like hide, splits down
// long wandering cuts, and a thread as thick as a finger draws them shut, stitch by stitch, from the bottom to the top.
// Read as a stack:
//   hide       the paint gone sallow, veined (VFX_Crystal), pored, bruised round every cut.
//   the cut    wide open where the needle hasn't been, pinched at each stitch where it has; deep and wet inside.
//   puckers    the skin gathered towards the stitches, lit by the room's own lamps.
//   thread     round, twisted, casting a shadow, with a hole at each end that has bled.
//   the pull   now and then all of it is drawn tighter (_Pull, from the script).
// The windows crack along the same cuts and are sewn too, by a second quad after their panes (_Panes).
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/StitchedWalls"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 7
        _Band ("From the first pallor to sewn (m)", Float) = 1.5
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.6
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Pull ("How hard the thread is drawn now", Range(0, 1)) = 0
        _Hide ("Hide", Color) = (0.5, 0.4, 0.31, 1)
        _Bruise ("Bruises", Color) = (0.2, 0.075, 0.12, 1)
        _Raw ("In the cuts", Color) = (0.27, 0.018, 0.014, 1)
        _Thread ("Thread", Color) = (0.44, 0.38, 0.28, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-89" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "StitchedWalls"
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
                half4 _Hide, _Bruise, _Raw, _Thread;
                half _Amount, _Reach, _Band, _Rough, _Pull, _Paint;
            CBUFFER_END

            #define PITCH 0.092

            struct Wound
            {
                half inside, deep;   // in the cut, and how far in
                half lip;            // on the swelling beside it
                half near;           // how near a point is to it at all
                half thread, round_; // on a thread, and across it from -1 to 1
                half twist, shade;   // its fibres; its shadow on the skin
                half hole;
                float2 slope;        // up across the cut, up along it
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            /// The cuts of one family: they run along q.y, one every so many metres of q.x, some of them missing.
            void Cut(float2 q, float every, float lengthways, float present, float seed, float age, float pixel, inout Wound w)
            {
                float cell = floor(q.x / every), own = Hash1(cell * 1.37 + seed);
                float row = q.y / lengthways + own * 3.0, lot = Hash2(float2(cell, floor(row)) + seed * 7.0);
                if (lot > present) return;
                float a = Hash1(lot * 91.0), b = Hash1(lot * 57.0), c = Hash1(lot * 23.0);
                float len = lengthways * lerp(0.6, 0.95, a), y = frac(row) * lengthways - (lengthways - len) * b, v = y / len;
                if (v < 0.0 || v > 1.0) return;
                half taper = sqrt(saturate(v * 5.0)) * sqrt(saturate((1.0 - v) * 5.0));
                float middle = (cell + 0.5 + (b - 0.5) * 0.3) * every
                    + (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(q.y * 0.19 + lot * 3.0, seed * 0.71), 0).r - 0.5) * 0.5
                    + (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(q.y * 1.1, lot * 5.0), 0).g - 0.5) * 0.06;
                float d = q.x - middle, far = abs(d);
                if (far > 0.3) return;
                age -= c * 0.5;
                half grown = smoothstep(0.0, 0.9, age) * taper;
                if (grown < 0.002) return;

                // The needle climbs; below it the cut is drawn shut.
                float needle = saturate((age - 0.55) / 1.3) * len * 1.15;
                half sewn = smoothstep(needle, needle - 0.16, y);
                float at = y / PITCH, stitch = floor(at) + 0.5, off = (at - stitch) * PITCH; // metres along from the nearest stitch
                half belly = pow(saturate(abs(off) / (PITCH * 0.5)), 0.7);
                half gape = 0.056 + 0.03 * SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(q.y * 0.9, lot), 0).g;
                float wide = grown * lerp(gape, lerp(0.006, 0.026, belly) * (1.0 - 0.45 * _Pull), sewn);
                wide *= 1.0 + 0.1 * sin(_Time.y * 1.7 + lot * 20.0) * (1.0 - sewn);

                half inside = smoothstep(wide + pixel * 0.7, wide - pixel * 0.7, far);
                half swell = exp(-max(far - wide, 0.0) / 0.022) * grown, gather = exp(-max(far - wide, 0.0) / 0.05) * grown * sewn;
                w.inside = max(w.inside, inside);
                w.deep = max(w.deep, saturate(1.0 - far / max(wide, 1e-4)) * inside);
                w.lip = max(w.lip, swell * (1.0 - inside));
                w.near = max(w.near, (1.0 - smoothstep(0.0, 0.24, far)) * grown);
                w.slope += float2(-sign(d) * swell * 1.25 * (1.0 - inside) + (inside > 0.5 ? d / max(wide, 1e-4) * 1.6 : 0.0), sin(off / PITCH * 6.2832) * gather * (0.75 + 0.6 * _Pull));

                // One stitch: slanting now this way, now that, through a hole on each side.
                float sewnThis = step(stitch * PITCH, needle) * step(PITCH, stitch * PITCH) * step(stitch * PITCH, len - PITCH);
                if (sewnThis < 0.5) return;
                float h = Hash1(stitch * 3.3 + lot * 40.0), reach = 0.036 + 0.016 * h, thick = 0.0062;
                float t = off - d * (h - 0.5) * 0.9;
                half on = smoothstep(thick + pixel * 0.7, thick - pixel * 0.7, abs(t)) * smoothstep(reach + 0.003, reach - 0.003, far);
                // A knot at one end, with its two ends left on.
                float2 knot = float2(d - (h > 0.5 ? reach : -reach), t);
                on = max(on, smoothstep(0.0095 + pixel, 0.0085 - pixel, length(knot)));
                on = max(on, smoothstep(0.0022 + pixel * 0.6, 0.0008, abs(knot.x * 0.5 - sign(h - 0.5) * abs(knot.y) * 0.8 + 0.004)) * step(length(knot), 0.034) * step(0.35, frac(h * 7.0)));
                if (on > w.thread) { w.thread = on; w.round_ = clamp(t / thick, -1.0, 1.0); w.twist = 0.5 + 0.5 * sin((d + t * 0.9) * 900.0); }
                float low = off + 0.009 - d * (h - 0.5) * 0.9;
                w.shade = max(w.shade, smoothstep(thick * 2.2, thick * 0.6, abs(low)) * smoothstep(reach + 0.008, reach - 0.008, far));
                w.hole = max(w.hole, smoothstep(0.0085, 0.005, length(float2(far - reach, t))));
                // What has run out of it.
                float below = -t, run = 0.02 + 0.2 * h * h * saturate(age - 1.0);
                w.hole = max(w.hole, 0.7 * smoothstep(0.0032, 0.001, abs(far - reach + (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q * 1.7, 0).g - 0.5) * 0.012)) * step(0.0, below) * step(below, run) * step(0.35, h));
            }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s) || abs(s.pane - _Panes) > 0.5) discard;
                half flat_ = saturate(s.wall + s.ceiling) * (1.0 - smoothstep(0.02, 0.1, abs(s.outside)) * s.wall) * (1.0 - Doorway(s.p));
                float age = s.age * _Band;

                Wound w = (Wound)0;
                Cut(s.uv, 1.15, 2.5, 0.88, 0.31, age, s.pixel, w);
                float2 turned = float2(s.uv.x * 0.42 + s.uv.y * 0.907, s.uv.y * 0.42 - s.uv.x * 0.907);
                float2 before = w.slope;
                Cut(turned, 1.7, 1.9, 0.5, 0.77, age - 0.25, s.pixel, w);
                float2 second = w.slope - before;
                float3 slope = s.across * before.x + s.along * before.y
                    + (s.across * 0.42 + s.along * 0.907) * second.x + (s.along * 0.42 - s.across * 0.907) * second.y;

                half4 rough = Noise(s.uv, 1.9), broad = Noise(s.uv + 0.37, 0.5), small = Noise(s.uv + 0.11, 5.3);
                colour = s.still;
                cover = 0;

                if (s.pane > 0.5)
                {
                    // The pane has gone along the cut; the thread holds it together.
                    half crack = smoothstep(0.3, 1.0, w.lip) * 0.6 + w.inside;
                    Lay(half3(0.75, 0.83, 0.8) * (s.light * 0.7 + 0.03), saturate(crack) * 0.75);
                    Lay(_Raw.rgb * (s.light * 0.7 + 0.04), max(w.hole, w.inside * w.deep) * 0.9);
                }
                else
                {
                    // ------------------------------------------------ hide
                    half pale = smoothstep(-0.3, 0.75, s.age) * (1.0 - 0.75 * s.work);
                    half vein = smoothstep(0.55, 0.95, Crystal(s.uv + (broad.rg - 0.5) * 0.25, 0.42).g) * smoothstep(0.35, 0.7, broad.g);
                    half pores = smoothstep(0.62, 0.8, Noise(s.uv, 14.0).a);
                    half3 hide = _Hide.rgb * (0.62 + 0.5 * broad.r + 0.3 * rough.a);
                    hide = lerp(hide, hide * half3(0.55, 0.5, 0.75), vein * 0.75);
                    hide *= 1.0 - 0.3 * pores;
                    // Bruised round the cuts, purple and then yellow, and in patches where there is none.
                    half hurt = saturate(w.near * 1.15 - 0.1 + (rough.g - 0.5) * 0.7);
                    hide = lerp(hide, half3(0.42, 0.33, 0.1) * (0.6 + 0.6 * rough.a), smoothstep(0.05, 0.4, hurt) * 0.5);
                    hide = lerp(hide, _Bruise.rgb * (0.7 + 0.8 * rough.a), smoothstep(0.25, 0.85, hurt) * 0.72);
                    hide = lerp(hide, half3(0.5, 0.13, 0.09), w.lip * 0.55);
                    slope += (s.across * (small.r - 0.5) + s.along * (small.g - 0.5)) * 0.35;

                    half3 bumped = normalize(s.normal - slope * flat_), glint;
                    half relit = Relit(s, bumped, 60.0, glint);
                    // What was painted there is still made out under it.
                    half3 seen = lerp(hide, hide * clamp(s.still / max(s.light * _Paint, 0.004), 0.35, 1.7), 0.5);
                    Lay(seen * s.light * relit * (1.0 - 0.55 * w.shade * flat_), pale * lerp(0.62, 0.94, saturate(s.wall + s.ceiling)) * lerp(0.5, 1.0, flat_));
                    colour += glint * w.lip * 0.35 * flat_;

                    // ------------------------------------------------ and what is in it
                    half4 sinew = Decay(s.uv * float2(1.0, 0.6) + 0.3, 2.3);
                    half3 raw = lerp(_Raw.rgb * (0.6 + 0.8 * sinew.g), half3(0.012, 0.002, 0.003), smoothstep(0.15, 0.8, w.deep));
                    half3 shine;
                    Relit(s, normalize(s.normal - slope + (s.across * (rough.r - 0.5) + s.along * (small.a - 0.5)) * 0.9), 160.0, shine);
                    Lay(raw * (s.light * relit + 0.05) + shine * 0.5 * (1.0 - w.deep), w.inside * flat_);
                    Lay(half3(0.07, 0.004, 0.004) * (s.light + 0.05), w.hole * flat_);
                }

                // ------------------------------------------------ the thread, over all of it
                half3 lit = _Thread.rgb * (0.45 + 0.7 * w.twist) * (s.light * 1.1 + 0.03);
                half high = sqrt(saturate(1.0 - w.round_ * w.round_));
                lit = lit * (0.35 + 0.9 * high) + s.light * 0.12 * pow(saturate(high - max(0.0, w.round_) * 0.5), 6.0);
                Lay(lit, w.thread * lerp(flat_, 1.0, s.pane));

                half alpha = cover * smoothstep(-0.45, -0.2, s.age) * lerp(Unlit(s.still), 1.0, s.pane);
                alpha *= lerp(0.6, 1.0, s.inside) * (1.0 - smoothstep(10.0, 16.0, s.far));
                return half4(max(colour, 0.0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
