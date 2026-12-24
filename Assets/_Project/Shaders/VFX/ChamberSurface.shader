// What the experiment leaves on the chamber itself: a full-screen quad in front of the CCTV camera
// that paints on whatever it sees (projection: each pixel's point of the room is found from the depth
// texture), so frost really climbs the tank and oil really pools under the table. Every layer has its
// own level, set by the room's ChamberVfx from what the experiment is doing:
//
//   frost    grows out from where the cold comes from as ferns of ice, edges first (curvature mask),
//            then closes over and glints. Where it has lain longest it is ice (as on the control room's walls
//            in Anomaly/ColdWalls): the picture bent and blued by its thickness, cloud and cracks in it, and
//            icicles from the ceiling. The colour goes out of a cold room.
//   warmth   the air shakes as it rises, everything turns red, and metal near the source is at red heat.
//   dry      the colour bleached out of it, dust on what faces up, paint lifting in flakes, cracks in patches.
//   heat     char spreading from the burner with a glowing front (opacity mask), embers crawling in its
//            cracks, and metal near the source heated to its colour (black body).
//   film     liquid: beads, runs down the walls, pools on the floor. With oil in it the pools carry the
//            colours of a thin film (dispersion by thickness), swirled by a flow map.
//   etch     acid eating in: pits and cracks with a fizzing edge in the agent's colour.
//   crust    powder and crystal settling on what faces up.
//   fluor    ultraviolet: what is on the surfaces glows, stains nobody had seen among it.
//   prism    the laser's light, split by the subject into a spectrum across the wall behind it.
//   waves    pressure fronts sweeping through the room (sound, a burst, a purge): bright bands where
//            each sphere meets a surface, the picture bent under them, split into colours.
//   pull     the pump drawing dust along the floor.
//
// The subject has a shell of its own (VfxSurface), which marks it in the stencil.
Shader "SCP/VFX/ChamberSurface"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("How far it spreads (m)", Float) = 6
        _Ceiling ("How high its ceiling is (m, in the world)", Float) = 1000
        _Paint ("How bright the chamber's paint is taken to be", Range(0.02, 1)) = 0.16
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-95" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ChamberSurface"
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

            #include "VfxCore.hlsl"

            half _Reach, _Paint;

            // Levels, 0 to 1.
            half _Frost, _Warm, _Dry, _Heat, _Hot, _Film, _Oil, _Etch, _Crust, _Fluor, _Prism, _Pull;
            half4 _FilmColor, _AgentColor, _CrustColor, _FluorColor;
            float4 _ColdSeeds[3], _HeatSeeds[3];   // xyz, w: metres it is held back
            float4 _PullTo;                        // xyz
            float _Ceiling;                        // its height
            float4 _PrismFrom, _PrismDir;          // the subject, and the way the beam goes on
            #define WAVES 8
            float4 _Waves[WAVES];                  // xyz centre, w radius
            float4 _WaveColors[WAVES];             // rgb, a strength
            float4 _WaveShapes[WAVES];             // x crests, y width, z refraction

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = ScreenQuad(i.uv);
                return o;
            }

            static float texels;
            half4 Noise(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, max(0, log2(texels * perMetre * 0.5))); }
            half4 Decay(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, p, max(0, log2(texels * perMetre) - 0.5)); }
            half4 Crystal(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p, max(0, log2(texels * perMetre) - 0.5)); }

            float Nearest(float3 p, float4 seeds[3])
            {
                float d = 100;
                for (int k = 0; k < 3; k++) d = min(d, distance(p, seeds[k].xyz) + seeds[k].w);
                return d;
            }

            /// How thick the ice stands: it ran before it froze.
            half Swell(float2 uv) { return Noise(uv * float2(0.5, 0.18), 0.5).r * 0.65 + Noise(uv * float2(1.4, 0.45) + 0.4, 1.4).g * 0.35; }

            /// Icicles of a width, in columns along a wall, hanging from the ceiling. x: 1 on one of them, y: across it, -1 to 1, z: how near its point.
            half3 Hanging(float2 uv, float width, half grown, float seed)
            {
                float x = uv.x / width, n = floor(x);
                half own = Hash1(n * 1.37 + seed * 17.0), other = Hash1(n * 2.9 + seed * 5.0);
                float metres = width * lerp(1.0, 7.0, own * own) * grown * step(0.3, other);
                float down = (_Ceiling - uv.y) / max(metres, 1e-3);
                if (metres < 0.02 || down > 1.0 || down < -0.05) return 0;
                half thick = 0.48 * pow(saturate(1.0 - down), 0.72);
                float side = frac(x) - 0.5 - (other - 0.5) * 0.12;
                float across = side / max(thick, 1e-3);
                return half3(smoothstep(1.0, 0.8, abs(across)), across, down);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw);
                if (IsSky(raw)) discard;
                float3 toEye = _WorldSpaceCameraPos - p;
                float far = length(toEye);
                half3 view = toEye / far;
                texels = far * 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y) * 512.0;
                half3 normal = SceneNormal(screen, p);
                float3 across, along;
                float2 uv = PlanarMetres(p, normal, across, along);
                half up = smoothstep(0.45, 0.85, normal.y);
                half wall = 1.0 - smoothstep(0.5, 0.8, abs(normal.y));
                half facing = saturate(dot(normal, view));
                half wide = Noise(uv * 0.17 + 0.3, 0.17).r;
                half mid = Noise(uv * 0.6 + 0.1, 0.6).g;
                // Only real edges: the props' small dents would crawl as dots on a picture this small.
                half edge = SceneCurvature(screen, 2.0);
                edge = sign(edge) * smoothstep(0.18, 0.75, abs(edge)) * saturate(1.6 - texels * 0.12);

                // ------------------------------------------------ waves bend the picture first
                float2 bend = 0;
                half3 sweep = 0;
                for (int k = 0; k < WAVES; k++)
                {
                    half strength = _WaveColors[k].a;
                    if (strength <= 0.002) continue;
                    float3 from = p - _Waves[k].xyz;
                    float d = length(from) - _Waves[k].w + (mid - 0.5) * 0.12;
                    float width = _WaveShapes[k].y;
                    half packet = exp(-(d * d) / (width * width));
                    if (packet < 0.004) continue;
                    // Several crests in a packet, and only the front one of a shock.
                    half crest = cos(d / width * 3.1416 * _WaveShapes[k].x) * 0.5 + 0.5;
                    crest = lerp(1.0, crest * crest, saturate(_WaveShapes[k].x)) * packet * strength;
                    // Surfaces it strikes squarely send more of it back.
                    half square = 0.4 + 0.6 * abs(dot(normal, normalize(from)));
                    sweep += _WaveColors[k].rgb * crest * square;
                    float2 way = WorldToScreen(p + normalize(from) * 0.1) - screen;
                    bend += way * crest * _WaveShapes[k].z;
                }
                // Hot air shakes what is seen through it, upwards.
                if (_Warm > 0.003)
                {
                    float2 rise = float2(0.0, -0.32 * _Time.y);
                    half2 shake = half2(Noise(uv * float2(0.7, 0.32) + rise, 0.7).r, Noise(uv * float2(0.6, 0.36) + rise * 1.3 + 0.4, 0.6).g) - 0.5;
                    bend += shake * float2(0.024, 0.014) * _Warm * saturate(far * 0.25) * (1.0 + 1.6 * exp(-min(distance(p, _HeatSeeds[0].xyz), distance(p, _HeatSeeds[2].xyz)) * 1.1));
                }
                half3 still = SampleSceneColor(screen);
                half3 base = dot(bend, bend) > 1e-9 ? SpectralSceneColor(screen, bend, 1.4) : still;

                // The light here, from the picture itself.
                float2 blur = 3.0 / _ScaledScreenParams.xy;
                half3 light = (still * 2.0 + SampleSceneColor(screen + blur) + SampleSceneColor(screen - blur)
                    + SampleSceneColor(screen + float2(blur.x, -blur.y)) + SampleSceneColor(screen + float2(-blur.x, blur.y))) / 6.0;
                light = Roll(light / _Paint, 1.8);
                half3 colour = base;

                // ------------------------------------------------ dry
                if (_Dry > 0.003)
                {
                    half4 c = Crystal(uv * 0.5 + 0.15, 0.5);
                    half scale = Decay(uv * 0.5 + 0.6, 0.5).a, below = Decay(uv * 0.5 + float2(0.6, 0.622), 0.5).a;
                    // The colour has gone out of it, and the light on it is harder.
                    half grey = Luma(colour);
                    colour = lerp(colour, (grey * (0.95 + 0.6 * saturate(grey * 5.0)) + 0.006) * half3(1.35, 1.02, 0.64), 0.8 * _Dry);
                    // Only here and there, or it all turns into one net.
                    half here = smoothstep(0.62 - 0.3 * _Dry, 0.78 - 0.26 * _Dry, wide * 0.75 + mid * 0.3);
                    half lift = clamp((scale - below) * 7.0, -0.65, 0.9);
                    colour *= 1.0 + lift * here * wall * 0.75;
                    colour *= 1.0 - 0.8 * smoothstep(0.3, 0.7, c.g) * max(here, 0.75 * up) * saturate(1.9 - texels * 0.1);
                    // Dust: drifts of it on the floor, a film on whatever sticks out.
                    half drift = smoothstep(0.72 - 0.5 * _Dry, 0.95 - 0.36 * _Dry, Noise(uv * float2(0.28, 0.5) + 0.21, 0.4).g * 0.6 + wide * 0.45) * up;
                    half dust = saturate(drift + saturate(normal.y) * 0.22 + saturate(edge) * 0.25 * up);
                    colour = lerp(colour, half3(0.62, 0.47, 0.29) * (light * (0.55 + 0.4 * mid) + 0.02), dust * 0.8 * _Dry);
                }

                // ------------------------------------------------ char and heat
                if (_Heat > 0.003 || _Hot > 0.003)
                {
                    float d = Nearest(p, _HeatSeeds) + (wide - 0.5) * 2.2 + (mid - 0.5) * 0.9;
                    half reach = _Heat * _Reach * 0.5 - d;
                    half charred = smoothstep(-0.05, 0.6, reach);
                    half4 c = Crystal(uv * 0.7, 0.7);
                    half scale = Decay(uv * 0.8, 0.8).r;
                    half3 soot = half3(0.022, 0.018, 0.016) * (0.5 + scale) * (light + 0.05);
                    colour = lerp(colour, soot, charred * 0.88);
                    // What is near the source glows; cracks and edges hold it longest.
                    half source = saturate(1.0 - d / (0.5 + 3.1 * _Hot * _Hot)) * _Hot;
                    half crawl = PanningNoise(uv, float4(0.5, 0.5, 0.03, 0.05), float4(1.3, 1.3, -0.06, 0.04), 0.7);
                    // Coals: only here and there, breathing as the draught crosses them, never a net.
                    half coals = smoothstep(0.5, 0.78, mid * 0.6 + crawl * 0.55) * smoothstep(0.3, 0.75, scale + c.g * 0.35);
                    half vein = c.g * c.g * smoothstep(0.52, 0.8, mid * 0.5 + crawl * 0.6);
                    half ember = max(coals * 0.8, vein) * charred * _Hot;
                    half front = saturate(1.0 - abs(reach - 0.06) / 0.09) * _Heat * smoothstep(0.42, 0.7, crawl);
                    half t = saturate(source * (0.22 + scale * 0.22 + saturate(edge) * 0.3) + ember * 0.36 + front * 0.42 * _Hot);
                    colour += Blackbody(t) * 1.1;
                }
                // Red: the light of it on everything, deeper away from the source than in front of it.
                if (_Warm > 0.003)
                {
                    half grey = Luma(colour);
                    half3 red = colour * half3(1.15, 0.3, 0.17) + grey * half3(0.6, 0.02, 0.0);
                    colour = lerp(colour, red, 0.9 * _Warm);
                    // Panels at a dull red heat, in slow waves, the higher up the wall the hotter.
                    half climb = saturate(p.y / max(_Ceiling, 1.0) - (_Ceiling > 100.0 ? 1.0 : 0.0));
                    half wave = PanningNoise(uv, float4(0.24, 0.24, 0.01, 0.03), float4(0.6, 0.6, -0.015, 0.05), 0.4);
                    half dull = smoothstep(0.4, 0.85, wave * 0.75 + wide * 0.4 + climb * 0.12);
                    colour += half3(0.24, 0.009, 0.001) * smoothstep(0.35, 1.0, _Warm) * wall * dull * dull * (0.3 + saturate(grey * 6.0)) * (0.55 + 0.45 * _Hot);
                }

                // ------------------------------------------------ liquid
                half pooled = 0;
                if (_Film > 0.003)
                {
                    float3 flow = FlowVectorLod(uv * 0.16 + float2(0.003, 0.005) * _Time.y);
                    // Puddles find each other as there is more of it, and leave islands of dry floor.
                    half pool = smoothstep(0.88 - 0.42 * _Film, 0.93 - 0.4 * _Film, wide * 0.8 + mid * 0.2) * up;
                    pooled = pool;
                    // Beads, where there are enough pixels to show one.
                    half bead = smoothstep(0.95 - 0.5 * _Film, 1.15 - 0.4 * _Film, Crystal(uv * 0.7 + 0.2, 0.7).b)
                        * (1.0 - pool) * saturate(1.5 - texels * 0.16) * smoothstep(0.45, 0.7, wide) * step(-0.5, normal.y);
                    half runs = 0;
                    if (wall > 0.3) runs = max(Runs(uv, 0.11, 1.4, 0.08, 0.1).x, Runs(uv + 0.4, 0.05, 0.9, 0.13, 0.6).x * 0.7) * wall * smoothstep(0.05, 0.5, _Film);
                    half wet = saturate(max(pool, max(bead, runs)));
                    // Depth of the liquid's stain, and its shine at a glance.
                    half3 stain = lerp(half3(1, 1, 1), _FilmColor.rgb, 0.35 + 0.5 * pool);
                    half3 liquid = colour * stain * lerp(0.78, 0.42, pool * _FilmColor.a) + _FilmColor.rgb * light * 0.05 * pool;
                    half graze = pow(1.0 - facing, 3.0);
                    half ripple = FlowNoiseLod(uv * 0.5, flow.xy, flow.z, 0.12, 0.25).g;
                    half glint = pow(saturate(ripple * 0.75 + runs * 0.3), 6.0);
                    liquid += light * (graze * 0.32 + glint * 1.1);
                    if (_Oil > 0.003)
                    {
                        half swirl = FlowNoiseLod(uv * 0.32, flow.xy, flow.z, 0.05, 0.5).r;
                        half thickness = swirl * 1.5 + wide * 0.7 + pool * 0.2;
                        half3 sheen = ThinFilm(thickness, facing);
                        liquid += sheen * sheen * light * _Oil * (0.16 + 0.5 * graze) * max(pool, runs * 0.6);
                    }
                    colour = lerp(colour, liquid, saturate(wet * 1.3));
                }

                // ------------------------------------------------ acid
                if (_Etch > 0.003)
                {
                    half4 c = Crystal(uv * 0.55 + 0.4, 0.55);
                    half4 r = Decay(uv * 0.7, 0.7);
                    // In patches: pooled on the floor, running down the walls, never the whole room.
                    half trail = Runs(uv + 0.23, 0.16, 1.7, 0.02, 0.2).x * wall;
                    half bite = wide * 0.72 + mid * 0.24 + r.r * 0.07 + c.b * 0.03 + saturate(edge) * 0.15 + up * 0.07 + trail * 0.24 - saturate(-normal.y) * 0.25;
                    half eaten = smoothstep(1.0 - 0.44 * _Etch, 1.06 - 0.44 * _Etch, bite);
                    half rim = saturate(1.0 - abs(bite - (0.985 - 0.44 * _Etch)) / 0.03) * step(0.03, _Etch);
                    colour = lerp(colour, half3(0.05, 0.04, 0.025) * (0.4 + r.r * 1.4) * (light + 0.05), eaten * 0.85);
                    // It fizzes: bubbles that come and go along the edge.
                    float beat = floor(_Time.y * 5.0);
                    half fizz = Crystal(uv * 2.2 + float2(Hash1(beat), Hash1(beat + 3.1)), 2.2).b;
                    colour += _AgentColor.rgb * rim * (0.08 + 0.55 * fizz) * (0.2 + 0.8 * Luma(light));
                }

                // ------------------------------------------------ powder and crystal
                if (_Crust > 0.003)
                {
                    half settled = saturate(up + saturate(normal.y) * 0.4 + saturate(-edge) * 0.4 * (1.0 - up));
                    half grain = Noise(uv * 2.1, 2.1).a * 0.5 + Crystal(uv * 0.8 + 0.6, 0.8).r * 0.6 + mid * 0.5;
                    half lies = smoothstep(1.0 - 0.95 * _Crust, 1.35 - 0.8 * _Crust, grain * 0.6 + wide * 0.6) * settled * (1.0 - pooled * 0.9);
                    colour = lerp(colour, _CrustColor.rgb * (light * 0.55 + 0.02) * (0.7 + 0.5 * grain), lies * 0.85);
                }

                // ------------------------------------------------ frost
                if (_Frost > 0.003)
                {
                    float d = Nearest(p, _ColdSeeds) + (wide - 0.5) * 2.4 + (mid - 0.5) * 0.7;
                    half gain = _Frost * _Reach - d;
                    half4 fine = Crystal(uv * 0.95, 0.95);
                    half4 big = Crystal(uv * 0.42 + 0.37, 0.42);
                    half fern = max(big.r, fine.r * 0.85);
                    // A cold room is a blue one, before anything grows in it.
                    colour = lerp(colour, colour * half3(0.45, 0.8, 1.15), 0.85 * saturate(_Frost * 1.6));
                    // Ice, where the frost has been longest.
                    half thick = smoothstep(1.0, 3.8, gain + (wide - 0.5) * 1.6 + saturate(-edge) * 0.8);
                    if (thick > 0.01)
                    {
                        const float e = 0.035;
                        half high = Swell(uv);
                        float2 slope = float2(Swell(uv + float2(e, 0)) - high, Swell(uv + float2(0, e)) - high) / e;
                        float2 lean = float2(dot(view, across), dot(view, along)) / max(0.35, facing);
                        float2 off = WorldToScreen(p - (across * slope.x + along * slope.y) * 0.07 * thick) - screen;
                        half3 under = SpectralSceneColor(screen, clamp(off, -0.03, 0.03), 0.7);
                        float metres = thick * (0.05 + high * 0.13);
                        half3 ice = under * lerp(1.0, half3(0.24, 0.55, 0.74), saturate(metres * 6.5));
                        half cloud = smoothstep(0.4, 0.75, Noise(uv * 0.45 - lean * metres * 0.3, 0.45).g * 0.65 + Noise(uv * 1.1 - lean * metres * 0.6 + 0.2, 1.1).a * 0.4);
                        half flaw = smoothstep(0.5, 0.85, Crystal(uv * 0.34 - lean * metres * 0.25 + 0.2, 0.34).g) * smoothstep(0.45, 0.65, mid);
                        half3 face = normalize(normal - (across * slope.x + along * slope.y) * 0.3);
                        half shine = pow(1.0 - saturate(dot(face, view)), 3.0);
                        ice += half3(0.07, 0.17, 0.24) * (light * (0.5 + 1.1 * cloud) + 0.03);
                        ice += half3(0.8, 0.93, 1.0) * light * (flaw * 0.4 + shine * 0.5 + pow(saturate(face.y * 0.5 + 0.5), 14.0) * 0.25 * wall);
                        colour = lerp(colour, ice, thick * 0.92);
                    }
                    // Ferns run ahead; behind them it closes over, edges and corners first.
                    half ahead = smoothstep(-0.7, 0.5, gain);
                    half closes = smoothstep(0.3, 2.6, gain + saturate(edge) * 1.4 + up * 0.5 - mid * 1.1);
                    half ice = saturate(smoothstep(0.75 - 0.6 * ahead, 0.95 - 0.4 * ahead, fern + ahead * 0.12) * ahead + closes * 0.72);
                    half relief = Crystal(uv * 0.95 + float2(0, 0.012), 0.95).r - fine.r;
                    half3 white = lerp(half3(0.42, 0.58, 0.72), half3(0.86, 0.95, 1.0), saturate(fern * 0.8 + closes * 0.35));
                    half3 frosted = white * (light * (0.42 + relief * 0.7) + 0.035);
                    // Crystals that catch the light as they are looked past.
                    half spark = fine.a * step(0.93, Hash2(floor(uv * 40.0) + floor(dot(view, float3(37, 51, 29)) * 3.0 + _Time.y * 1.5)));
                    frosted += spark * light * 1.6;
                    // On the ice it lies only in drifts.
                    ice *= lerp(1.0, smoothstep(0.42, 0.66, wide * 0.5 + mid * 0.55), thick * 0.85);
                    colour = lerp(colour, frosted, ice * 0.92);
                    // Icicles, two rows of them, the nearer one further out from the wall.
                    if (wall > 0.5 && _Ceiling - p.y < 1.7)
                    {
                        half grown = smoothstep(0.2, 3.4, gain + 0.8);
                        for (int row = 0; row < 2; row++)
                        {
                            half3 h = Hanging(uv + float2(row * 0.07, 0.0), row == 0 ? 0.13 : 0.24, grown, row * 0.41 + 0.13);
                            if (h.x < 0.01) continue;
                            half streak = smoothstep(0.5, 0.1, abs(h.y + 0.35)), core = smoothstep(0.6, 0.1, abs(h.y - 0.15));
                            half3 icicle = SampleSceneColor(screen + float2(h.y * -0.012, 0.004)) * lerp(half3(0.95, 1.05, 1.1), half3(0.4, 0.68, 0.86), core);
                            icicle += half3(0.8, 0.93, 1.0) * (light + 0.05) * (streak * 0.75 + h.y * h.y * 0.3 + smoothstep(0.75, 1.0, h.z) * 0.4);
                            colour = lerp(colour, icicle, h.x * 0.95);
                        }
                    }
                }

                // ------------------------------------------------ ultraviolet
                if (_Fluor > 0.003)
                {
                    half4 c = Crystal(uv * 0.5 + 0.7, 0.5);
                    half4 r = Decay(uv * 0.38 + 0.2, 0.38);
                    half smear = smoothstep(0.66, 0.86, r.g * 0.5 + wide * 0.62) * smoothstep(0.42, 0.66, mid);
                    // Spatter only round the smears.
                    half splash = smoothstep(0.75, 0.95, c.b) * smoothstep(0.6, 0.74, r.g * 0.35 + wide * 0.62);
                    half specks = c.a * smoothstep(0.5, 0.75, mid) * saturate(1.5 - texels * 0.16);
                    half3 lit = _FluorColor.rgb * (specks * 0.9 + saturate(edge) * 0.4)
                        + lerp(half3(0.2, 0.8, 0.45), half3(0.5, 0.9, 0.3), mid) * (smear * 0.6 + splash * 0.35);
                    colour = lerp(colour, colour * half3(0.55, 0.45, 1.0), 0.5 * _Fluor) + lit * _Fluor * 0.55;
                }

                // ------------------------------------------------ the spectrum
                if (_Prism > 0.003)
                {
                    float3 from = p - _PrismFrom.xyz;
                    float ahead = dot(from, _PrismDir.xyz);
                    if (ahead > 0.15)
                    {
                        float3 side = normalize(cross(float3(0, 1, 0), _PrismDir.xyz));
                        float high = dot(from, cross(_PrismDir.xyz, side)) / ahead, turn = dot(from, side) / ahead;
                        // Two fans, either side of the beam.
                        half t = (abs(turn) - 0.16) / 0.42;
                        half fan = smoothstep(0.0, 0.08, t) * smoothstep(1.0, 0.9, t) * exp(-high * high * 26.0);
                        half shimmer = 0.6 + 0.8 * Noise(uv * 0.9 + float2(0, 0.06) * _Time.y, 0.9).r;
                        colour += SpectrumColor(t) * fan * shimmer * _Prism * saturate(dot(normal, -normalize(from)) + 0.35) * (0.9 / (1.0 + ahead * 0.25));
                    }
                }

                // ------------------------------------------------ dust drawn along the floor
                if (_Pull > 0.003 && up > 0.1)
                {
                    float2 to = _PullTo.xz - p.xz;
                    float away = length(to);
                    float2 polar = float2(atan2(to.y, to.x) * 2.2, log(max(away, 0.1)) * 0.9 + _Time.y * 0.55);
                    half streak = Noise(polar * float2(1.0, 0.16) + wide * 0.06, 1.0).a * Noise(polar * float2(0.55, 0.3), 1.0).r;
                    colour += light * smoothstep(0.2, 0.55, streak) * _Pull * up * smoothstep(4.5, 0.6, away) * 0.3;
                }

                colour += sweep * (0.25 + light * 0.75);
                return half4(max(colour, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
