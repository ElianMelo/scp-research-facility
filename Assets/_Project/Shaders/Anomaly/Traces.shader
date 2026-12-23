// What is cut into the control room's surfaces and left on them during an interference, over whatever else has become
// of the walls (RoomTraces, the script; RoomMarks puts the claws in). Everything is painted on the real surfaces:
//
//   claws       four gouges torn along a wall or down a window as they are watched, their lips turned up.
//   words       scratched into the paint stroke by stroke: the script draws the strokes, this gouges them (the slope
//               comes from the drawing's own gradient).
//   footprints  wet, one after another, over the floor, up a wall or along the ceiling: a boot, a paw, a bare foot
//               running with mucus, or the dust off a pair of feet that never take a step.
//
// A cut shows what the wall is by now: plaster, crushed ice, a crust with the heat under it, scored glass, flesh, or a
// recording that has torn. The windows are done by a second quad, after their panes (_Panes).
Shader "SCP/Anomaly/Traces"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Deep ("Deep in it", Color) = (0.016, 0.012, 0.01, 1)
        _Lip ("Fresh edge", Color) = (0.7, 0.66, 0.58, 1)
        _Flesh ("In the gouges", Color) = (0.24, 0.012, 0.01, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-84" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Traces"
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
                float _Panes;
                half4 _Deep, _Lip, _Flesh;
                half _Paint;
            CBUFFER_END

            #define CLAWS 8
            #define PRINTS 24
            #define WORDS 2
            // Set for all: the claws by RoomMarks, the rest by RoomTraces.
            float4 _Claws[CLAWS];     // where they went in; w: how much of the stroke is made, 0 to 1
            float4 _ClawWay[CLAWS];   // all of the stroke (m); w: how wet
            float4 _ClawSide[CLAWS];  // across it, as wide as the paw (m); w: a number of its own
            float4 _Prints[PRINTS];   // where; w: how fresh, 0 for none
            float4 _PrintWay[PRINTS]; // which way it points; w: -1 a left foot, 1 a right one
            float4 _PrintUp[PRINTS];  // out of the surface; w: a number of its own
            float _PrintKind;         // 0 a boot, 1 a paw, 2 a bare foot, 3 a statue's
            TEXTURE2D(_WordsTex); SAMPLER(sampler_WordsTex); float4 _WordsTex_TexelSize;
            float4 _WordsAt[WORDS];    // the middle of them; w: how much of them there is
            float4 _WordsRight[WORDS]; // the way they are read; w: half their width (m)
            float4 _WordsUp[WORDS];    // up the wall; w: half their height (m)

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = ScreenQuad(i.uv);
                return o;
            }

            half Oval(float2 q, float2 at, float2 radii, float soft) { return smoothstep(1.0 + soft, 1.0 - soft, length((q - at) / radii)); }

            /// A foot, from above: x to the right, y ahead (m). side: -1 left, 1 right.
            half Foot(float2 q, float side, float soft)
            {
                q.x *= side;
                half on;
                if (_PrintKind < 0.5)
                {
                    // A boot: sole and heel, with the tread worn on one side.
                    half sole = max(Oval(q, float2(0.004, 0.052), float2(0.047, 0.088), soft), Oval(q, float2(-0.002, -0.01), float2(0.036, 0.06), soft));
                    half heel = Oval(q, float2(-0.004, -0.108), float2(0.037, 0.042), soft);
                    half tread = smoothstep(-0.4, 0.2, sin((q.y + abs(q.x) * 0.7) * 310.0));
                    on = max(sole * lerp(tread, 1.0, 0.35), heel * lerp(smoothstep(-0.3, 0.3, sin(q.y * 380.0)), 1.0, 0.4));
                }
                else if (_PrintKind < 1.5)
                {
                    // A paw as wide as two hands, with the claws ahead of it.
                    on = max(Oval(q, float2(0, -0.035), float2(0.062, 0.048), soft), Oval(q, float2(0, -0.07), float2(0.045, 0.035), soft));
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k - 1.5) * 0.42;
                        float2 way = float2(sin(a), cos(a));
                        on = max(on, Oval(q, way * 0.068 - float2(0, 0.012), float2(0.021, 0.03), soft * 1.5));
                        float2 tip = q - way * 0.106;
                        float along = dot(tip, way), off = abs(dot(tip, float2(way.y, -way.x)));
                        on = max(on, smoothstep(0.006 * saturate(1.0 - along / 0.035) + 0.0015, 0.0, off) * step(-0.004, along) * step(along, 0.035));
                    }
                }
                else
                {
                    // Bare: heel, the outer side, the ball and five toes.
                    on = max(Oval(q, float2(0.004, -0.092), float2(0.03, 0.036), soft), Oval(q, float2(0.0, 0.052), float2(0.044, 0.036), soft));
                    on = max(on, Oval(q, float2(0.02, -0.02), float2(0.02, 0.075), soft));
                    for (int k = 0; k < 5; k++)
                        on = max(on, Oval(q, float2(-0.033 + k * 0.0165, 0.108 - k * k * 0.0026), float2(k == 0 ? 0.0125 : 0.0075, k == 0 ? 0.017 : 0.011), soft * 2.0));
                }
                return on;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Meet(i.positionCS, _Paint, s) || abs(s.pane - _Panes) > 0.5 || s.far > 9.0) discard;
                float3 slope = 0;
                half cut = 0, lip = 0, wet = 0, deepest = 0;
                float grain = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 5.0, 0).a;

                // ------------------------------------------------ claws
                [loop] for (int c = 0; c < CLAWS; c++)
                {
                    half made = _Claws[c].w;
                    if (made <= 0.001) continue;
                    float len = length(_ClawWay[c].xyz), span = length(_ClawSide[c].xyz);
                    float3 dir = _ClawWay[c].xyz / len, side = _ClawSide[c].xyz / span, n = cross(dir, side);
                    float3 d = s.p - _Claws[c].xyz;
                    if (abs(dot(d, n)) > 0.09 || abs(dot(s.normal, n)) < 0.4) continue;
                    float u = dot(d, dir) / len, t = dot(d, side) / span, own = _ClawSide[c].w;
                    if (u < -0.02 || u > 1.02 || abs(t) > 0.85) continue;
                    t += sin(u * 2.6 + own * 6.0) * 0.08 + (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(u * 0.5, own), 0).g - 0.5) * 0.16;
                    [unroll] for (int f = 0; f < 4; f++)
                    {
                        float h = Hash1(f * 3.1 + own * 17.0), e = Hash1(f * 5.7 + own * 9.0);
                        float begin = h * 0.13, end = made * (1.0 - 0.24 * e);
                        half taper = sqrt(saturate((u - begin) * 7.0)) * sqrt(saturate((end - u) * 4.5));
                        if (taper <= 0.001) continue;
                        float ragged = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 7.0 + f * 0.31, 0).g - 0.5;
                        float wide = span * (0.055 + 0.035 * e) * taper * (1.0 + ragged * 0.9 + (grain - 0.5) * 0.7);
                        float x = (t - (f - 1.5) * 0.27 - (h - 0.5) * 0.09) * span, a = abs(x);
                        half deep = saturate(1.0 - a / max(wide, 1e-4));
                        half edge = smoothstep(wide * (2.2 + ragged * 1.6), wide, a) * (1.0 - step(a, wide * 0.92)) * taper;
                        cut = max(cut, smoothstep(0.0, 0.25, deep));
                        deepest = max(deepest, deep);
                        lip = max(lip, edge);
                        slope += side * (sign(x) * (deep > 0.0 ? a / max(wide, 1e-4) * 2.0 : -edge * 1.1));
                        wet = max(wet, smoothstep(0.15, 0.8, deep) * _ClawWay[c].w);
                    }
                }

                // ------------------------------------------------ words
                [loop] for (int w = 0; w < WORDS; w++)
                {
                    half there = _WordsAt[w].w;
                    if (there <= 0.001) continue;
                    float3 d = s.p - _WordsAt[w].xyz, n = cross(_WordsUp[w].xyz, _WordsRight[w].xyz);
                    if (abs(dot(d, n)) > 0.09 || abs(dot(s.normal, n)) < 0.4) continue;
                    float2 q = float2(dot(d, _WordsRight[w].xyz) / _WordsRight[w].w, dot(d, _WordsUp[w].xyz) / _WordsUp[w].w);
                    if (any(abs(q) > 0.995)) continue;
                    // One above the other in the drawing.
                    float2 at = float2(q.x * 0.5 + 0.5, (q.y * 0.5 + 0.5 + w) / WORDS);
                    at += (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 3.0, 0).rg - 0.5) * float2(0.006, 0.006);
                    float2 e = _WordsTex_TexelSize.xy * 1.5;
                    half here = SAMPLE_TEXTURE2D_LOD(_WordsTex, sampler_WordsTex, at, 0).r;
                    half right = SAMPLE_TEXTURE2D_LOD(_WordsTex, sampler_WordsTex, at + float2(e.x, 0), 0).r - SAMPLE_TEXTURE2D_LOD(_WordsTex, sampler_WordsTex, at - float2(e.x, 0), 0).r;
                    half up = SAMPLE_TEXTURE2D_LOD(_WordsTex, sampler_WordsTex, at + float2(0, e.y), 0).r - SAMPLE_TEXTURE2D_LOD(_WordsTex, sampler_WordsTex, at - float2(0, e.y), 0).r;
                    here = (here + (grain - 0.5) * 0.35 * step(0.02, here)) * there;
                    half gouge = smoothstep(0.4, 0.62, here);
                    cut = max(cut, gouge);
                    deepest = max(deepest, saturate(here * 1.4 - 0.5));
                    lip = max(lip, smoothstep(0.03, 0.3, here) * (1.0 - gouge));
                    slope += (_WordsRight[w].xyz * right + _WordsUp[w].xyz * up) * -1.5 * there;
                    wet = max(wet, gouge * 0.35);
                }

                // ------------------------------------------------ footprints
                half print = 0, fresh = 0;
                [loop] for (int k = 0; k < PRINTS; k++)
                {
                    half age = _Prints[k].w;
                    if (age <= 0.001) continue;
                    float3 d = s.p - _Prints[k].xyz, n = _PrintUp[k].xyz;
                    if (dot(d, d) > 0.09 || abs(dot(d, n)) > 0.07 || dot(s.normal, n) < 0.5) continue;
                    float3 ahead = _PrintWay[k].xyz;
                    float2 q = float2(dot(d, cross(n, ahead)), dot(d, ahead));
                    float own = _PrintUp[k].w;
                    q += (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 2.4 + own, 0).rg - 0.5) * 0.016;
                    if (abs(_PrintKind - 1.0) < 0.5) q /= 1.4;
                    half foot = Foot(q, _PrintWay[k].w, 0.06 + s.pixel * 12.0);
                    // Not all of it took, and what runs off it on a wall runs down.
                    half4 worn = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 3.7 + own, 0);
                    foot *= smoothstep(0.16, 0.42, worn.r * 0.55 + worn.a * 0.5 + (_PrintKind > 1.5 && _PrintKind < 2.5 ? 0.15 : 0.0));
                    if (s.wall > 0.5 && _PrintKind < 2.5)
                    {
                        float3 low = d - n * dot(d, n);
                        float x = dot(low, cross(float3(0, 1, 0), n)), y = -low.y;
                        float column = floor(x / 0.021), lot = Hash1(column * 1.7 + own * 31.0), len = lot * lot * 0.24 * (1.2 - age);
                        half run = smoothstep(0.0035, 0.001, abs(x - (column + 0.5) * 0.021 + (worn.g - 0.5) * 0.01)) * step(0.02, y) * step(y, 0.03 + len) * step(0.45, lot);
                        foot = max(foot, run * 0.9);
                    }
                    if (foot * age > print) { print = foot * saturate(age * 3.0); fresh = age; }
                }

                half all = max(max(cut, lip), print);
                if (all < 0.01) discard;

                // ------------------------------------------------ what the wall is by now
                half melt = Covered(s.p, KIND_MELT), cold = Covered(s.p, KIND_COLD), heat = Covered(s.p, KIND_HEAT), glass = max(Covered(s.p, KIND_GLASS), s.pane * 0.8);
                half flesh = max(Covered(s.p, KIND_STITCH), Covered(s.p, KIND_BREATH)), film = Covered(s.p, KIND_RECORD);
                half3 bumped = normalize(s.normal - slope), glint;
                half relit = Relit(s, bumped, lerp(90.0, 420.0, max(cold, glass)), glint);
                half3 light = s.light + 0.03;
                half stripe = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * float2(9.0, 9.0), 0).r;

                half3 inside = lerp(_Deep.rgb, _Flesh.rgb, wet) * (light * relit + 0.05);
                half3 edgeColour = _Lip.rgb * light * relit * (0.65 + 0.6 * grain);
                // Under the melt and under skin it is raw.
                half raw = max(melt, flesh);
                inside = lerp(inside, lerp(half3(0.2, 0.008, 0.007), half3(0.045, 0.002, 0.003), deepest) * (light * relit + 0.08), raw);
                edgeColour = lerp(edgeColour, half3(0.5, 0.16, 0.12) * light * relit, raw);
                // Ice is crushed white and blue in the middle; a trail through frost on a window is clear again.
                inside = lerp(inside, lerp(half3(0.62, 0.8, 0.92), half3(0.05, 0.13, 0.2), smoothstep(0.35, 0.9, deepest)) * (light * relit * 1.1 + 0.05), cold);
                edgeColour = lerp(edgeColour, half3(0.86, 0.95, 1.0) * (light * relit * 1.2 + 0.05), cold);
                // The crust is broken through to the heat.
                inside = lerp(inside, Blackbody(0.24 + 0.24 * deepest * (0.7 + 0.5 * stripe)) * 1.7, heat);
                edgeColour = lerp(edgeColour, half3(0.03, 0.022, 0.018) * light + half3(0.5, 0.11, 0.02) * 0.25, heat);
                // Glass is only scored: white, and catching the lamps.
                inside = lerp(inside, half3(0.8, 0.9, 0.88) * (light * 0.75 + 0.05) * (0.55 + 0.7 * stripe), glass * (1.0 - cold) * (1.0 - heat));
                edgeColour = lerp(edgeColour, half3(0.6, 0.7, 0.68) * light * 0.5, glass * (1.0 - cold) * (1.0 - heat));
                // The recording has nothing there: snow, and black.
                half snow = Hash2(floor(s.uv * 90.0) + floor(_Time.y * 12.0) * 7.1);
                inside = lerp(inside, step(0.55, snow).xxx * 0.5 * (1.0 - deepest * 0.6), film);
                edgeColour = lerp(edgeColour, half3(0.5, 0.6, 0.54) * snow * 0.4, film);

                colour = lerp(edgeColour, inside, cut);
                colour += glint * max(max(wet, cold * 0.7), glass * 0.5) * cut * 0.7;
                cover = max(cut, lip * lerp(0.85, 0.45, glass));

                if (print > 0.01)
                {
                    half3 of = _PrintKind < 0.5 ? half3(0.018, 0.015, 0.014) : _PrintKind < 1.5 ? half3(0.16, 0.012, 0.01) : _PrintKind < 2.5 ? half3(0.012, 0.011, 0.007) : half3(0.62, 0.6, 0.54);
                    half3 foot = of * (light + 0.05);
                    half damp = _PrintKind < 2.5 ? smoothstep(0.35, 1.0, fresh) : 0.0;
                    half3 shine;
                    Relit(s, normalize(s.normal + (s.across * (grain - 0.5) + s.along * (stripe - 0.5)) * 0.25), 260.0, shine);
                    foot += (shine * 0.8 + s.light * 0.05 * pow(1.0 - saturate(dot(s.normal, s.view)), 3.0)) * damp;
                    // Through frost it is melted in, on the crust it steams.
                    foot = lerp(foot, foot * 0.6 + half3(0.02, 0.05, 0.08) * light, cold);
                    half opaque = print * (_PrintKind < 2.5 ? 0.92 : 0.6);
                    colour = lerp(colour, foot, opaque * (1.0 - cut));
                    cover = max(cover, opaque);
                }
                return half4(max(colour, 0.0), cover * Unlit(s.still) * smoothstep(9.0, 7.5, s.far));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
