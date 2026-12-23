// The control room's walls turned to glass (RoomAfflictions): the paint goes milky, thins and is gone, and there is a
// space behind it that is on no plan of the facility, dark, wet, with a few lamps in it, and somebody there. There
// is no mesh of it: each pixel's ray goes on from the wall into it and meets it a layer at a time (interior mapping):
//   studs        close behind the glass, lit from the room: with the pipes they are what makes it deep when the head moves.
//   pipes        an arm's length in, dark against the haze.
//   somebody     the subject's film (WallFigure), standing on a plane of its own: only ever a shape against the haze.
//   columns      then the back wall, the floor and the lamps, each lamp's light in the haze by how near the ray
//                goes by it, and once more off the wet floor.
//   the pane     the room's lamps in it, grease, joints between the sheets, and stars where it is struck (Marks.hlsl).
//   the front    the last of the paint, bending what is behind it into its colours (spectral dispersion).
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/GlassWalls"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 7
        _Band ("From paint to glass (m)", Float) = 0.8
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.5
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        [HDR] _Lamp ("The lamps behind it", Color) = (0.75, 1.0, 0.8, 1)
        _Haze ("The haze there", Color) = (0.02, 0.03, 0.027, 1)
        _Rubble ("What its walls are", Color) = (0.2, 0.19, 0.16, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-86" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "GlassWalls"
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
                half4 _Lamp, _Haze, _Rubble;
                half _Amount, _Reach, _Band, _Rough, _Paint;
            CBUFFER_END

            // Who is there: set for all by WallFigure.
            TEXTURE2D(_WallFilm); SAMPLER(sampler_WallFilm);
            float4x4 _BeyondTo;    // from the world to the film
            float4 _BeyondPlane;   // the plane they stand on: xyz normal, w distance
            float4 _BeyondShade;   // x: how plainly they show, y: how far the lamps there have gone out, 0 to 1

            #define BACK 3.7       // metres from the glass to the back wall
            #define LAMPS 3.3      // metres from one lamp to the next

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            /// A lamp's level: some are out, some can't hold.
            half Burning(float n)
            {
                half own = Hash1(n * 3.17 + 5.3);
                half stutter = step(0.22, Hash1(floor(_Time.y * 11.0) * 0.37 + n * 7.1)) * step(0.3, frac(_Time.y * 0.07 + own * 5.0) + step(own, 0.7));
                return step(0.18, own) * (0.55 + 0.45 * own) * lerp(0.18, 1.0, stutter) * (1.0 - _BeyondShade.y);
            }

            /// The light of the lamps in the haze along a ray (u along the wall, y up, z away from it), up to a distance.
            half Scatter(float3 from, float3 way, float reach, out half bulb)
            {
                half sum = 0;
                bulb = 0;
                float mid = (from.x + way.x * max(0.0, (2.3 - from.z) / max(way.z, 0.05))) / LAMPS;
                for (int k = -1; k <= 1; k++)
                {
                    float n = floor(mid) + k;
                    float3 lamp = float3((n + 0.5 + (Hash1(n * 1.9) - 0.5) * 0.5) * LAMPS, 2.22, 2.3 + (Hash1(n * 4.1) - 0.5) * 0.9);
                    float t = clamp(dot(lamp - from, way), 0.0, reach);
                    float d = length(from + way * t - lamp);
                    half lit = Burning(n);
                    sum += lit * (0.085 / (d * d + 0.05) + 0.16 * exp(-d * 1.5));
                    bulb = max(bulb, lit * smoothstep(0.075, 0.04, d));
                }
                return sum;
            }

            /// The light of them on a point there.
            half Lit(float3 at)
            {
                half sum = 0;
                for (int k = -1; k <= 1; k++)
                {
                    float n = floor(at.x / LAMPS) + k;
                    float3 lamp = float3((n + 0.5 + (Hash1(n * 1.9) - 0.5) * 0.5) * LAMPS, 2.22, 2.3 + (Hash1(n * 4.1) - 0.5) * 0.9);
                    float d = length(at - lamp);
                    sum += Burning(n) * 0.75 / (0.35 + d * d);
                }
                return sum;
            }

            /// A round pipe across the ray. x: 1 on it, y: across it, -1 to 1.
            half2 Pipe(float off, float radius, float pixel) { return half2(smoothstep(radius + pixel, radius - pixel, abs(off)), clamp(off / radius, -1, 1)); }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s)) discard;
                // The face of a wall and nothing else: not what hangs or stands on it, not a window, not a door.
                if (s.pane > 0.5 || s.outside < -0.055 || s.outside > 0.26 || s.p.y > _RoomTop - 0.02) discard;
                half3 n = 0;
                float most = -10;
                for (int k = 0; k < (int)_RoomWallCount; k++)
                {
                    float d = dot(s.p, _RoomWalls[k].xyz) - _RoomWalls[k].w;
                    if (d > most && dot(s.normal, -_RoomWalls[k].xyz) > 0.5) { most = d; n = -_RoomWalls[k].xyz; }
                }
                half face = smoothstep(0.55, 0.85, dot(s.normal, n)) * smoothstep(-0.055, -0.03, most) * (1.0 - Doorway(s.p));
                if (face < 0.01) discard;

                half4 rough = Noise(s.uv, 1.9), broad = Noise(s.uv + 0.37, 0.5);
                float age = s.age + (rough.g - 0.5) * 0.5;
                half milk = smoothstep(-0.4, 0.25, age), clear_ = smoothstep(0.15, 0.85, age);
                colour = s.still;
                cover = 0;

                // ------------------------------------------------ behind it
                float3 o = -n, al = normalize(cross(float3(0, 1, 0), o)), way3 = -s.view;
                float3 from = float3(dot(s.p, al), s.p.y, 0.0), way = float3(dot(way3, al), way3.y, max(dot(way3, o), 0.04));
                way = normalize(way);
                // Old glass: it isn't quite flat.
                way.xy += (Noise(s.uv + 0.6, 0.42).rg - 0.5) * 0.05;
                half3 lampColour = _Lamp.rgb;
                float tBack = BACK / way.z, tFloor = way.y < -1e-3 ? -from.y / way.y : 1e4, tTop = way.y > 1e-3 ? (_RoomTop + 0.35 - from.y) / way.y : 1e4;
                float t = min(tBack, min(tFloor, tTop));
                float3 hit = from + way * t;
                float spread = s.pixel * (1.0 + t / max(s.far, 0.3)) * 512.0;
                half3 there;
                half bulb, ignored;
                half glow = Scatter(from, way, t, bulb);
                if (tFloor <= min(tBack, tTop))
                {
                    half4 g = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, hit.xz * 0.35, max(0, log2(spread * 0.18)));
                    half wet = smoothstep(0.44, 0.52, g.r);
                    there = _Rubble.rgb * (0.35 + 0.7 * g.a) * lerp(1.0, 0.35, wet) * Lit(hit);
                    float3 down = float3(way.x, -way.y, way.z);
                    down.xz += (g.rg - 0.5) * 0.05;
                    half mirrored = Scatter(hit, normalize(down), (BACK - hit.z) / way.z, ignored);
                    there += lampColour * (mirrored + ignored * 2.0) * (0.12 + 0.5 * wet);
                }
                else
                {
                    float2 flat_ = tTop < tBack ? hit.xz : hit.xy;
                    half4 g = SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, flat_ * 0.32, max(0, log2(spread * 0.32)));
                    half4 damp = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, flat_ * float2(0.33, 0.12), 0);
                    there = _Rubble.rgb * (0.35 + 0.75 * g.r) * lerp(0.35, 1.0, smoothstep(0.35, 0.62, damp.r)) * Lit(hit) * (tTop < tBack ? 0.5 : 1.0);
                    there *= smoothstep(0.012, 0.03, min(frac(hit.y / 0.42), 1.0 - frac(hit.y / 0.42)) * 0.42) * 0.4 + 0.6;
                }
                there *= lampColour;
                half3 haze = _Haze.rgb * (1.0 - _BeyondShade.y) + lampColour * min(glow, 1.7) * 0.42;
                there = lerp(there, haze, 0.3) * 1.25 + haze * 0.7 + lampColour * bulb * 2.2;

                // Columns, two thirds of the way in.
                float tc = 2.55 / way.z;
                float3 at = from + way * tc;
                if (tc < t)
                {
                    float x = (frac(at.x / 2.6 + 0.2) - 0.5) * 2.6;
                    half on = smoothstep(0.13, 0.125, abs(x));
                    half edge = pow(saturate(abs(x) / 0.125), 6.0);
                    half3 stands = _Rubble.rgb * 0.05 + haze * (0.12 + 0.6 * edge);
                    there = lerp(there, stands, on);
                }

                // Somebody.
                if (_BeyondShade.x > 0.004)
                {
                    float toward = dot(way3, _BeyondPlane.xyz);
                    float ts = (_BeyondPlane.w - dot(s.p, _BeyondPlane.xyz)) / (abs(toward) > 1e-3 ? toward : 1e-3);
                    if (ts > 0.0 && dot(o, -_BeyondPlane.xyz) > 0.8)
                    {
                        float4 clip = mul(_BeyondTo, float4(s.p + way3 * ts, 1));
                        float2 ndc = clip.xy / max(clip.w, 1e-3);
                        if (dot(ndc, ndc) < 1.0)
                        {
                            float2 fuv = ndc * 0.5 + 0.5;
                            half shape = 1.0 - SAMPLE_TEXTURE2D_LOD(_WallFilm, sampler_WallFilm, fuv, 0.6).g;
                            half halo = 1.0 - SAMPLE_TEXTURE2D_LOD(_WallFilm, sampler_WallFilm, fuv + float2(0.004, 0.008), 2.4).g;
                            half much = smoothstep(0.25, 0.7, shape) * _BeyondShade.x;
                            // The haze is lit behind them, and creeps round their edges.
                            there += lampColour * halo * (1.0 - shape) * _BeyondShade.x * 0.1;
                            half rim = saturate(shape - halo) * 1.6;
                            there = lerp(there, half3(0.004, 0.005, 0.005) + haze * (0.05 + 0.75 * rim), much * 0.96);
                        }
                    }
                }

                // Pipes, an arm's length in: two overhead, one along the floor, one going down now and then.
                {
                    float3 q = from + way * (0.85 / way.z);
                    float px = s.pixel * 1.6;
                    float sag = (Noise(float2(q.x * 0.21, 0.4), 1.0).r - 0.5) * 0.05;
                    half2 a = Pipe(q.y - 2.16 + sag, 0.062, px), b = Pipe(q.y - 1.98 + sag * 1.6, 0.03, px), c = Pipe(q.y - 0.24, 0.085, px);
                    half2 v = Pipe((frac(q.x / 3.1 + 0.37) - 0.5) * 3.1, 0.048, px);
                    half2 pipe = a.x > b.x ? a : b;
                    pipe = c.x > pipe.x ? c : pipe;
                    pipe = v.x > pipe.x ? v : pipe;
                    half collar = step(0.94, frac(q.x / 0.9));
                    half rim = pow(abs(pipe.y), 3.0);
                    half3 metal = _Rubble.rgb * s.light * (0.05 + 0.12 * saturate(0.4 - pipe.y)) * (1.0 + 0.7 * collar) + haze * rim * 0.55 + 0.002;
                    there = lerp(there, metal, pipe.x);
                }

                // Studs, right behind it, lit from the room.
                {
                    float3 q = from + way * (0.11 / way.z);
                    float cell = q.x / 0.61, x = (frac(cell) - 0.5) * 0.61, px = s.pixel;
                    half stud = smoothstep(0.024 + px, 0.024 - px, abs(x));
                    float brace = 1.18 + 0.16 * (Hash1(floor(cell + 0.5) * 1.3) - 0.5);
                    half nog = smoothstep(0.02 + px, 0.02 - px, abs(q.y - brace)) * step(0.25, Hash1(floor(cell + 0.5) * 2.3));
                    // A cable, looped from one to the next.
                    float hang_ = 1.66 - 0.13 * (1.0 - pow(2.0 * abs(x) / 0.61, 2.0)) * (0.4 + Hash1(floor(cell + 0.5) * 5.1));
                    half cable = smoothstep(0.008 + px, 0.008 - px, abs(q.y - hang_));
                    half4 rust = Decay(q.xy, 0.9);
                    half3 steel = lerp(half3(0.32, 0.31, 0.28), half3(0.3, 0.15, 0.07), smoothstep(0.35, 0.75, rust.r)) * (s.light + 0.05) * (0.2 + 0.4 * smoothstep(-0.024, 0.024, x)) + haze * 0.3 * smoothstep(0.012, 0.024, abs(x));
                    there = lerp(there, half3(0.012, 0.012, 0.012) + s.light * 0.02, cable);
                    there = lerp(there, steel, max(stud, nog * 0.9));
                }

                // ------------------------------------------------ the pane
                half2 broken = Broken(s);
                float joint = abs(frac(from.x / 1.22 + 0.31) - 0.5) * 1.22;
                joint = 0.61 - joint;
                half seam = smoothstep(0.006 + s.pixel, 0.002, joint);
                half3 bump = normalize(n + (s.across * (Noise(s.uv + 0.6, 0.42).r - 0.5) + s.along * (Noise(s.uv + 0.6, 0.42).g - 0.5)) * 0.06);
                half graze = pow(1.0 - saturate(dot(bump, s.view)), 4.0);
                there *= lerp(1.0, half3(0.86, 0.95, 0.92), 0.8);
                there += s.light * (0.012 + graze * 0.22);
                there += Glints(s, bump, 700.0) * 1.2;
                // Grease, and hands that have been on it, where a lamp catches it.
                half grease = smoothstep(0.5, 0.85, rough.r * 0.55 + Noise(s.uv * float2(1.0, 0.35), 3.3).a * 0.5);
                there += s.light * grease * 0.035;
                there = lerp(there, there * 0.25 + s.light * 0.22, seam);
                there = lerp(there, half3(0.82, 0.92, 0.9) * (s.light * 0.8 + 0.05), saturate(broken.x * 1.1));
                there += s.light * smoothstep(0.7, 1.0, broken.y) * 0.4;

                // ------------------------------------------------ what is left of the paint
                half band = saturate(milk * (1.0 - clear_) * 2.0);
                float2 slope = (Noise(s.uv, 3.1).rg - 0.5) + (rough.rg - 0.5);
                half3 split = SpectralSceneColor(s.screen, slope * 0.022 * band, 0.9);
                Lay(split * lerp(half3(1, 1, 1), half3(1.12, 1.2, 1.18), band) + s.light * band * 0.05, milk);
                // It goes in specks first, then all of it.
                half gone = smoothstep(0.5 - 0.5 * clear_, 0.62 - 0.5 * clear_, Crystal(s.uv, 1.4).a * 0.35 + rough.a * 0.4 + clear_ * 0.45) * smoothstep(0.02, 0.2, clear_);
                Lay(there, max(gone, smoothstep(0.7, 1.0, clear_)));

                half alpha = cover * face * smoothstep(-0.45, -0.2, s.age) * Unlit(s.still);
                return half4(max(colour, 0.0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
