// What is done to the control room itself from the other side, painted on its real surfaces from their
// depth (projection, as Otherworld does it): a full-screen quad in front of the operator's camera.
//
//   dents     something throws itself at the wall: it swells into the room, the picture of the paint
//             stretched over it (UV distortion), its slope relit by the room's own lamps, cracks running
//             out from the blow and the plaster gone in the middle of it.
//   claws     four gouges torn along the wall as they are watched, their lips turned up, wet inside.
//   doorway   the wall round a door breaking up outwards from the frame, and falling off it in pieces.
//   blood     coming in under the door and over the floor: a thick edge, the room mirrored in it.
//   dust      on the desk, gathered by a voice into the figure it makes (Chladni), and jumping.
//
// All of it is set by RoomMarks (the script), in metres in the world. What is spared by the melt is
// spared here too.
Shader "SCP/Anomaly/RoomMarks"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Deep ("Deep in it", Color) = (0.016, 0.012, 0.01, 1)
        _Rubble ("What is under the paint", Color) = (0.34, 0.3, 0.25, 1)
        _Lip ("Fresh edge", Color) = (0.62, 0.59, 0.52, 1)
        _Flesh ("In the gouges", Color) = (0.2, 0.012, 0.01, 1)
        _Blood ("Blood, thick", Color) = (0.15, 0.004, 0.003, 1)
        _Thin ("Blood, thin", Color) = (0.42, 0.014, 0.008, 1)
        _Dust ("Dust", Color) = (0.74, 0.78, 0.7, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-95" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RoomMarks"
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

            #include "Marks.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Rubble, _Lip, _Flesh, _Blood, _Thin, _Dust;
                half _Paint;
            CBUFFER_END

            #define DENTS 8
            #define CLAWS 8
            #define DOORS 2
            float4 _Dents[DENTS];     // where; w: how far it has come in, 0 to 1
            float4 _DentShape[DENTS]; // out of the wall; w: radius (m)
            float4 _Claws[CLAWS];     // where they went in; w: how much of the stroke is made, 0 to 1
            float4 _ClawWay[CLAWS];   // all of the stroke (m); w: how wet
            float4 _ClawSide[CLAWS];  // across it, as wide as the paw (m); w: a number of its own
            float4 _DoorAt[DOORS];    // the middle of the doorway on the floor, at the wall's face; w: how broken
            float4 _DoorOut[DOORS];   // into the room; w: how far the blood has come (m)
            float4 _DustMode;         // the figure (n, m), the one it was before (n, m)
            float4 _DustState;        // x: how much dust shows, y: from the one before to this one, z: how sharp it is
            // Of the room it is in, set for all by RoomMelt.
            float4 _WorkCentre, _WorkHalf;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = ScreenQuad(i.uv);
                return o;
            }

            static float texels;
            half Fbm(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).r; }
            half Soft(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).g; }
            half4 Decay(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, p, max(0, log2(texels * perMetre))); }
            half4 Crystal(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p, max(0, log2(texels * perMetre))); }

            half Chladni(float2 q, float2 mode)
            {
                float2 a = cos(q.x * 3.14159 * mode), b = cos(q.y * 3.14159 * mode);
                return abs(a.x * b.y - a.y * b.x);
            }

            /// What the plaster was on: courses of brick. x: how bright, y: the mortar between them.
            half2 Bricks(float2 uv)
            {
                float2 at = uv / float2(0.23, 0.076);
                at.x += frac(floor(at.y) * 0.5);
                at += (float2(Soft(uv * 2.1), Soft(uv * 2.1 + 0.4)) - 0.5) * float2(0.1, 0.24);
                float2 in_ = min(frac(at), 1.0 - frac(at)) * float2(0.23, 0.076);
                half mortar = smoothstep(0.009, 0.003, min(in_.x, in_.y) + (Soft(uv * 9.0) - 0.5) * 0.006);
                return half2(0.55 + 0.75 * Hash2(floor(at)), mortar);
            }

            /// The room in something wet: a short march through the depth.
            half3 Mirrored(float3 from, float3 way, out half found)
            {
                found = 0;
                float t = 0.05;
                [loop] for (int i = 0; i < 14; i++)
                {
                    float3 q = from + way * t;
                    float4 clip = TransformWorldToHClip(q);
                    if (clip.w < 0.05) return 0;
                    float2 s = WorldToScreen(q);
                    if (any(s < 0.0) || any(s > 1.0)) return 0;
                    float behind = clip.w - SceneEyeDepth(s);
                    if (behind > 0.0 && behind < 0.12 + t * 0.35)
                    {
                        half2 edge = smoothstep(0.0, 0.12, s) * smoothstep(0.0, 0.12, 1.0 - s);
                        found = edge.x * edge.y;
                        return SampleSceneColor(s);
                    }
                    t *= 1.36;
                }
                return 0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw);
                if (IsSky(raw)) discard;
                float3 toEye = _WorldSpaceCameraPos - p;
                float far = length(toEye);
                if (far > 9.0) discard;
                half3 view = toEye / far;
                float pixel = far * 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y);
                texels = pixel * 512.0;
                half3 normal = SceneNormal(screen, p);
                float3 across, along;
                float2 uv = PlanarMetres(p, normal, across, along);

                float3 slope = 0;   // of the surface now: metres up per metre along it
                float3 pull = 0;    // to where the paint here came from (m)
                half crack = 0, gone = 0, cut = 0, lip = 0, wet = 0, dust = 0;

                // ------------------------------------------------ what throws itself at the wall
                [loop] for (int k = 0; k < DENTS; k++)
                {
                    half amount = _Dents[k].w;
                    float3 d = p - _Dents[k].xyz, n = _DentShape[k].xyz;
                    float radius = _DentShape[k].w, proud = dot(d, n);
                    if (amount <= 0.001 || abs(proud) > 0.07 || dot(d, d) > radius * radius * 3.2 || dot(normal, n) < 0.35) continue;
                    float3 lying = d - n * proud;
                    float r = length(lying) / radius;
                    float3 ray = lying / max(r * radius, 1e-3);
                    half inside = saturate(1.0 - r * r);
                    slope -= ray * (amount * 1.9 * r * inside);
                    pull -= ray * (amount * radius * 0.3 * r * inside);
                    float3 side = normalize(cross(n, abs(n.y) > 0.7 ? float3(1, 0, 0) : float3(0, 1, 0)));
                    float2 flat = float2(dot(lying, side), dot(lying, cross(side, n)));
                    half3 broke = Fracture(flat, radius, amount, k * 0.37 + frac(_Dents[k].x * 3.1 + _Dents[k].z * 1.7), pixel);
                    crack = max(crack, broke.x * saturate(amount * 2.0));
                    // Every shard has tipped its own way.
                    float2 tip = float2(broke.y - 0.5, frac(broke.y * 7.3) - 0.5) * smoothstep(1.0, 0.4, r) * amount * 0.7;
                    slope += side * tip.x + cross(side, n) * tip.y;
                    half4 flake = Decay(uv * 1.9 + k * 0.21, 1.9);
                    gone = max(gone, smoothstep(0.0, 0.03, amount * 0.52 - r - (flake.b - 0.5) * 0.42));
                }

                // ------------------------------------------------ claws
                [loop] for (int c = 0; c < CLAWS; c++)
                {
                    half made = _Claws[c].w;
                    if (made <= 0.001) continue;
                    float len = length(_ClawWay[c].xyz), span = length(_ClawSide[c].xyz);
                    float3 dir = _ClawWay[c].xyz / len, side = _ClawSide[c].xyz / span, n = cross(dir, side);
                    float3 d = p - _Claws[c].xyz;
                    if (abs(dot(d, n)) > 0.07 || abs(dot(normal, n)) < 0.4) continue;
                    float s = dot(d, dir) / len, t = dot(d, side) / span, own = _ClawSide[c].w;
                    if (s < -0.02 || s > 1.02 || abs(t) > 0.85) continue;
                    t += sin(s * 2.6 + own * 6.0) * 0.08 + (Soft(float2(s * 0.5, own)) - 0.5) * 0.16;
                    [unroll] for (int f = 0; f < 4; f++)
                    {
                        float h = Hash1(f * 3.1 + own * 17.0), e = Hash1(f * 5.7 + own * 9.0);
                        float begin = h * 0.13, end = made * (1.0 - 0.24 * e);
                        half taper = sqrt(saturate((s - begin) * 7.0)) * sqrt(saturate((end - s) * 4.5));
                        if (taper <= 0.001) continue;
                        float ragged = Soft(uv * 7.0 + f * 0.31) - 0.5, tooth = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 5.0 + f * 0.17, 0).a - 0.5;
                        float wide = span * (0.05 + 0.03 * e) * taper * (1.0 + ragged * 0.9 + tooth * 0.7);
                        float x = (t - (f - 1.5) * 0.27 - (h - 0.5) * 0.09) * span, a = abs(x);
                        half deep = saturate(1.0 - a / max(wide, 1e-4));
                        half edge = smoothstep(wide * (2.1 + ragged * 1.6), wide, a) * (1.0 - step(a, wide * 0.92)) * taper;
                        cut = max(cut, smoothstep(0.0, 0.25, deep));
                        lip = max(lip, edge);
                        slope += side * (sign(x) * (deep > 0.0 ? a / max(wide, 1e-4) * 2.0 : -edge * 1.1));
                        wet = max(wet, smoothstep(0.15, 0.8, deep) * _ClawWay[c].w);
                    }
                }

                // ------------------------------------------------ the doorway
                half blood = 0, thick = 0;
                [loop] for (int g = 0; g < DOORS; g++)
                {
                    float3 o = _DoorOut[g].xyz, al = cross(float3(0, 1, 0), o), d = p - _DoorAt[g].xyz;
                    float u = dot(d, al), w = dot(d, o);
                    half broken = _DoorAt[g].w;
                    if (broken > 0.001 && abs(w) < 0.16 && dot(normal, o) > 0.3 && abs(u) < 2.4)
                    {
                        float2 q = float2(abs(u) - 0.58, d.y - 2.16);
                        float off = length(max(q, 0.0));
                        // Further in some places than in others, and furthest from the corners of the frame.
                        float reach = broken * (0.3 + 1.1 * Fbm(uv * 0.55 + g * 0.3));
                        half near = max(q.x, q.y) > -0.03 ? saturate(1.0 - off / max(reach, 0.01)) : 0.0;
                        float2 warp = (float2(Soft(uv * 1.7), Soft(uv * 1.7 + 0.4)) - 0.5) * 0.12;
                        half net = Crystal(uv * 0.85 + warp, 0.85).g;
                        crack = max(crack, smoothstep(0.98 - near * 0.95, 1.1 - near * 0.75, net) * step(0.001, near));
                        half4 flake = Decay(uv * 1.15 + g * 0.4, 1.15);
                        half fell = near * (0.45 + 1.1 * broken) - 0.32 - flake.b * 0.72;
                        gone = max(gone, smoothstep(0.0, 0.03, fell) * smoothstep(0.02, 0.06, flake.a + saturate(fell) * 0.3));
                        slope += (al * (flake.b - 0.5) + float3(0, frac(flake.b * 7.7) - 0.5, 0)) * near * broken * 0.9;
                    }
                    float come = _DoorOut[g].w;
                    if (come > 0.001 && normal.y > 0.6 && abs(d.y) < 0.045 && w > -1.4)
                    {
                        float lobes = (Fbm(float2(u * 0.42 + g * 0.37, 0.21)) - 0.5) * 1.5;
                        float2 from = float2(max(abs(u) - 0.36, 0.0) * 1.2, max(w, 0.0));
                        float m = come * (1.0 + lobes) - length(from) + (Soft(uv * 1.7) - 0.5) * 0.2 + (Soft(uv * 6.0) - 0.5) * 0.03;
                        blood = max(blood, smoothstep(0.0, 0.012 + pixel, m));
                        thick = max(thick, saturate(m / 0.14));
                        // It stands up at its edge.
                        float m2 = smoothstep(0.05, 0.0, m) * step(0.0, m);
                        slope += normalize(al * u * 0.7 + o * max(w, 0.05)) * m2 * -1.3;
                    }
                }

                // ------------------------------------------------ dust on the desk
                half gather = _DustState.x * step(0.001, _VoiceAt.w);
                if (gather > 0.001 && normal.y > 0.55)
                {
                    float3 b = (p - _WorkCentre.xyz) / max(_WorkHalf.xyz, 0.01);
                    half on = smoothstep(1.06, 0.92, max(abs(b.x), abs(b.z))) * step(abs(p.y - _WorkCentre.y), _WorkHalf.y + 0.15);
                    if (on > 0.0)
                    {
                        float2 q = b.xz * float2(_WorkHalf.x / max(_WorkHalf.z, 0.01), 1.0);
                        half figure = lerp(Chladni(q, _DustMode.zw), Chladni(q, _DustMode.xy), _DustState.y);
                        half loud = VoiceAt(distance(p, _VoiceAt.xyz));
                        // Shaken, the grains leave the line for a moment.
                        half band = lerp(0.62, 0.2, _DustState.z) + loud * 0.12;
                        half heap = smoothstep(band, 0.0, figure + (Soft(uv * 3.1) - 0.5) * 0.24);
                        float2 cell = p.xz * 460.0;
                        float hop = floor(_Time.y * 24.0) * step(0.12, loud);
                        half grain = step(1.0 - heap * 0.75 - 0.04, Hash2(floor(cell) + hop * 3.7));
                        dust = lerp(grain, heap * 0.72, saturate(pixel * 460.0 - 0.6)) * on * gather;
                    }
                }

                half all = max(max(max(crack, gone), max(cut, lip)), max(blood, dust));
                if (all + dot(slope, slope) * 20.0 < 0.004) discard;

                // ------------------------------------------------ light
                // Blood lies level over whatever the floor is like.
                half3 bumped = normalize(lerp(normal, half3(0, 1, 0), blood * saturate(0.35 + thick * 1.2)) - slope);
                // The paint, stretched over what has swollen under it.
                half3 still = SampleSceneColor(screen), paint = still;
                if (dot(pull, pull) > 1e-7)
                {
                    float3 source = p + pull;
                    float2 at = WorldToScreen(source);
                    float rawThere;
                    float3 there = ScenePosition(saturate(at), rawThere);
                    if (distance(there, source) < 0.16) paint = SampleSceneColor(at);
                }
                float2 blur = 7.0 / _ScaledScreenParams.xy;
                half3 light = (still * 2.0 + SampleSceneColor(screen + blur) + SampleSceneColor(screen - blur) + SampleSceneColor(screen + float2(blur.x, -blur.y)) + SampleSceneColor(screen + float2(-blur.x, blur.y))) / 6.0;
                light = Roll(lerp(Luma(light).xxx, light, 0.55) / _Paint, 1.6);

                half before = 0.05, after = 0.05;
                half3 glint = 0;
                half shiny = max(blood, wet);
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, p);
                    half3 reach = l.color * l.distanceAttenuation * OnLayer(l);
                    half much = Luma(reach);
                    before += much * saturate(dot(normal, l.direction));
                    after += much * saturate(dot(bumped, l.direction));
                    if (shiny > 0.01) glint += reach * pow(saturate(dot(bumped, normalize(l.direction + view))), lerp(90.0, 900.0, blood)) * step(0.0, dot(normal, l.direction));
                LIGHT_LOOP_END
            #endif
                half relit = clamp(after / before, 0.14, 2.7);

                // ------------------------------------------------ together
                half3 colour = paint * relit;
                // Bare: plaster and rubble, deep under its upper edge.
                half rough = saturate(0.5 * Soft(uv * 2.7) + 0.7 * SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 6.1, 0).a);
                half2 course = Bricks(uv);
                half3 rubble = lerp(_Deep.rgb, _Rubble.rgb * lerp(course.x, 0.38, course.y), smoothstep(0.05, 0.75, rough));
                colour = lerp(colour, rubble * light * lerp(1.0, relit, 0.7), gone);
                colour = lerp(colour, _Lip.rgb * light * relit * (0.6 + 0.6 * rough), lip * (1.0 - cut) * 0.85);
                half3 gouged = lerp(_Deep.rgb, _Flesh.rgb, wet) * (light * relit + 0.05);
                colour = lerp(colour, gouged, cut);
                colour = lerp(colour, _Deep.rgb * light * 0.5, crack * (1.0 - gone * 0.6));
                if (blood > 0.001)
                {
                    half3 body = lerp(_Thin.rgb, _Blood.rgb, thick) * (light * 0.9 + 0.06);
                    half2 stir = half2(Soft(uv * 1.3 + _Time.y * float2(0.012, 0.007)), Soft(uv * 1.3 + 0.37 - _Time.y * float2(0.009, 0.011))) - 0.5;
                    half3 face = normalize(bumped + float3(stir.x, 0, stir.y) * 0.07);
                    half found;
                    half3 room = Mirrored(p + normal * 0.01, reflect(-view, face), found);
                    half graze = 0.06 + 0.94 * pow(1.0 - saturate(dot(face, view)), 5.0);
                    // Dark and red itself, it gives the room back darker and redder.
                    room = Roll(room, 0.5) * half3(0.75, 0.3, 0.27);
                    body = lerp(body, body * 0.5 + room, saturate(graze * 1.5 + 0.04) * found);
                    colour = lerp(colour, body, blood);
                }
                colour += Roll(glint, lerp(0.8, 0.35, blood)) * shiny * lerp(0.8, 0.5, blood);
                colour = lerp(colour, _Dust.rgb * (light * 0.85 + 0.03), dust * 0.85);

                return half4(max(colour, 0.0), smoothstep(9.0, 7.5, far));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
