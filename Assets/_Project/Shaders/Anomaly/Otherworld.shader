// The control room turning into something else, the way Silent Hill does it: the paint cracks, sags
// and runs down the walls, comes away in flakes, and what was always under it shows through, rust and
// sinew and grating over a glowing dark, wet and breathing. It takes the whole room (walls, ceiling,
// floor, furniture, and in the end the desk), starting from the corners it comes in at.
//
// It is a full-screen quad in front of the operator's camera (projection): each pixel's point of the
// room is found from the depth texture, so it lies on the real surfaces and no mesh has to be made for
// it. The glass has no depth: WallMelt hangs over the windows and does those.
//
//   arrival         how far a point is from where it came in (_RoomSeeds), bent by panning noise. Behind
//                   the front a point ages: cracks and veins, then the paint runs, then it falls.
//   the paint runs  the room's own picture (opaque texture) read from further up the wall, column by
//                   column, so its real tiles and stripes smear down it (UV distortion by a flow map).
//   flakes          VFX_Decay: every flake has its number, the order it falls in, and shrinks from its
//                   edge (opacity mask), curling (a slope, lit) and throwing a shadow on what is under it.
//   underneath      rust or sinew at a depth (parallax), its light taken from the room's own picture,
//                   so lamps, shadows and dark corners stay where they were.
//   wet             liquid running down all of it (Runs), pools on the floor, the room's lamps in it.
//   edge glow       the rim of what is still coming off, smouldering or shining.
//
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/Otherworld"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}

        [Header(Where it has got to)]
        _Reach ("Reach at full amount (m)", Float) = 6.5
        _Band ("From crack to bare (m)", Float) = 1.5
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.8

        [Header(The paint)]
        _Stain ("Stain ahead of it", Color) = (0.62, 0.5, 0.36, 1)
        _VeinColor ("Veins", Color) = (0.05, 0.02, 0.015, 1)
        _Veins ("Vein strength", Range(0, 1)) = 0.8
        _Smear ("How far it runs (m)", Range(0, 1)) = 0.62
        _Flakes ("Flakes per metre", Float) = 0.75
        [HDR] _EdgeGlow ("Edge glow", Color) = (0.5, 0.16, 0.04, 1)
        _EdgeWidth ("Edge glow width", Range(0.01, 0.4)) = 0.1
        [HDR] _VeinGlow ("Vein glow", Color) = (0, 0, 0, 1)

        [Header(Underneath)]
        _Deep ("Deep", Color) = (0.03, 0.012, 0.008, 1)
        _Mid ("Middle", Color) = (0.2, 0.075, 0.03, 1)
        _High ("High", Color) = (0.42, 0.2, 0.09, 1)
        _Sinew ("Sinew instead of rust", Range(0, 1)) = 0.3
        _Tiling ("Per metre", Float) = 0.85
        _Relief ("Depth (m)", Range(0, 0.12)) = 0.045
        _Breathe ("Breathing", Range(0, 1)) = 0.35
        _Grate ("Eaten to a grating", Range(0, 1)) = 0.6
        [HDR] _GrateGlow ("Glow under the grating", Color) = (0.7, 0.2, 0.05, 1)

        [Header(Wet)]
        _Wet ("Liquid", Color) = (0.025, 0.012, 0.008, 1)
        _Wetness ("Wetness", Range(0, 1)) = 0.7
        _RunSpeed ("Runs down (m per second)", Range(0, 0.3)) = 0.055
        _Gloss ("Gloss", Range(4, 512)) = 110

        [Header(Light)]
        _Fill ("Seen in the dark", Color) = (0.05, 0.03, 0.022, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-90" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Otherworld"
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

            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Amount, _Reach, _Band, _Rough;
                half4 _Stain, _VeinColor, _EdgeGlow, _VeinGlow, _Deep, _Mid, _High, _GrateGlow, _Wet, _Fill;
                half _Veins, _Smear, _Flakes, _EdgeWidth, _Sinew, _Tiling, _Relief, _Breathe, _Grate;
                half _Wetness, _RunSpeed, _Gloss, _Paint;
            CBUFFER_END

            // Of the room it is in, set for all by RoomMelt.
            float4 _RoomSeeds[4];    // where it comes in; w: metres it is held back there
            float4 _RoomWalls[10];   // the room's walls as planes facing out (xyz normal, w distance)
            float _RoomWallCount;
            float4 _DeskCentre, _DeskHalf;   // the desk and monitor, reached late (w metres)
            float4 _WorkCentre, _WorkHalf;   // the desktop with its controls, never bared

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            half Fbm(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).r; }
            half Soft(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).g; }

            // The mip by the pixel's own size on the surface: derivatives break where one surface ends
            // and another begins, and would draw a line round everything.
            static float texels;
            half4 Decay(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, p, max(0, log2(texels * perMetre))); }
            half4 Crystal(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p, max(0, log2(texels * perMetre))); }

            /// 1 inside a box, falling to 0 over soft metres outside it.
            half Box(float3 p, float3 centre, float3 extent, half soft)
            {
                float3 d = max(abs(p - centre) - extent, 0);
                return 1.0 - smoothstep(0.0, soft, length(d));
            }

            /// Metres outside the room's walls (below 0: in the room).
            float Outside(float3 p)
            {
                float d = -10;
                for (int i = 0; i < (int)_RoomWallCount; i++) d = max(d, dot(p, _RoomWalls[i].xyz) - _RoomWalls[i].w);
                return d;
            }

            /// Height of what is underneath: rust, or sinew where there is more of that, breathing.
            half Under(float2 uv, half sinew, half breath)
            {
                half4 d = Decay(uv, _Tiling);
                return lerp(d.r, saturate(d.g * (1.0 + breath)), sinew);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw);
                if (IsSky(raw)) discard;
                float3 toEye = _WorldSpaceCameraPos - p;
                float far = length(toEye);
                if (far > 16.0) discard;
                half3 view = toEye / far;
                float pixel = far * 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y);
                texels = pixel * 512.0;
                half3 normal = SceneNormal(screen, p);
                float3 across, along;
                float2 uv = PlanarMetres(p, normal, across, along);
                half wall = 1.0 - smoothstep(0.5, 0.8, abs(normal.y));
                half ceiling = smoothstep(0.5, 0.8, -normal.y);
                half ground = smoothstep(0.5, 0.8, normal.y);

                // ------------------------------------------------ where it has got to
                float arrive = 100;
                for (int k = 0; k < 4; k++)
                {
                    float3 d = (p - _RoomSeeds[k].xyz) * float3(1, 0.75, 1); // quicker down than along
                    arrive = min(arrive, length(d) + _RoomSeeds[k].w);
                }
                half wide = Fbm(uv * 0.13 + 0.17), near = Soft(uv * 0.46 + float2(0.003, -0.006) * _Time.y);
                arrive += (wide - 0.5) * _Rough * 1.6 + (near - 0.5) * _Rough;
                half desk = Box(p, _DeskCentre.xyz, _DeskHalf.xyz, 0.12);
                arrive += desk * _DeskCentre.w;
                half work = Box(p, _WorkCentre.xyz, _WorkHalf.xyz, 0.16);
                float age = (_Amount * _Reach - arrive) / _Band;
                age = min(age, lerp(3.0, -0.12, work));
                if (age < -0.45) discard;
                half inside = 1.0 - smoothstep(0.04, 0.35, Outside(p));

                half creep = smoothstep(-0.45, 0.02, age);  // cracks and veins run ahead
                half run = smoothstep(-0.32, 0.6, age);    // the paint sags
                half peel = saturate(age * 0.95);           // and comes off

                // ------------------------------------------------ the room's own picture, running
                half3 flow = FlowVectorLod(uv * 0.55 + float2(0, _Time.y * 0.012));
                half column = Fbm(float2(uv.x * 0.62 + 0.4, 0.31)) * 0.65 + Soft(float2(uv.x * 2.3, 0.77)) * 0.35;
                column = smoothstep(0.28, 0.78, column);
                float sag = _Smear * run * (0.12 + column * 1.25) * wall * (0.94 + 0.06 * sin(_Time.y * 0.7 + column * 12.0));
                float2 swim = flow.xy * 0.035 * run;
                float3 from = p + along * (sag + swim.y) + across * swim.x;
                float2 above = WorldToScreen(from);
                float rawAbove;
                float3 found = ScenePosition(saturate(above), rawAbove);
                // Something else is in front of what is up there, or it is out of the picture: stay put.
                half holds = saturate(1.0 - (length(found - from) - 0.1) / 0.18) * step(abs(above.y - 0.5), 0.5) * step(abs(above.x - 0.5), 0.5);
                half3 still = SampleSceneColor(screen);
                half3 paint = lerp(still, SampleSceneColor(lerp(screen, above, holds)), step(0.01, run));

                // The light here: the room's picture, blurred, over how bright its paint is.
                float2 blur = 7.0 / _ScaledScreenParams.xy;
                half3 light = (still * 2.0 + SampleSceneColor(screen + float2(blur.x, blur.y)) + SampleSceneColor(screen + float2(-blur.x, blur.y))
                    + SampleSceneColor(screen + float2(blur.x, -blur.y)) + SampleSceneColor(screen - float2(blur.x, blur.y))) / 6.0;
                light = light / _Paint;
                light = Roll(lerp(Luma(light).xxx, light, 0.55), 1.6);

                // ------------------------------------------------ flakes
                float2 fuv = (uv + swim * 0.6 + float2(0, sag * 0.45)) * _Flakes;
                half4 flake = Decay(fuv, _Flakes);
                half gone = saturate((peel * 1.55 - flake.b) * 1.9);
                half whole = smoothstep(gone - 0.03, gone + 0.03, flake.a + 0.025) * step(gone, 0.985);
                whole = lerp(1.0, whole, smoothstep(-0.04, 0.12, age));
                // Curling: the slope of the edge's distance, lit from above; more the nearer its end.
                half slope = Decay(fuv + float2(0, 0.012), _Flakes).a - flake.a;
                half rim = saturate(1.0 - (flake.a - gone) / 0.3) * whole * saturate(gone * 4.0);
                half curl = 1.0 + clamp(slope * 7.0, -0.75, 1.1) * rim;
                // Its shadow on what is under it falls down the wall, longer the further it has lifted.
                half4 over = Decay(fuv + float2(0.006, 0.02 + 0.02 * peel), _Flakes);
                half overGone = saturate((peel * 1.55 - over.b) * 1.9);
                half shadow = smoothstep(overGone - 0.08, overGone + 0.1, over.a) * step(overGone, 0.985);

                // ------------------------------------------------ underneath
                half sinew = saturate(_Sinew * 1.6 + (Fbm(uv * 0.21 + 0.63) - 0.5) * 2.2 * step(0.01, _Sinew) - 0.3 + _Sinew * 0.3);
                half breath = _Breathe * sin(_Time.y * 1.7 + uv.y * 2.3 + wide * 9.0) * 0.3;
                float2 lean = float2(dot(view, across), dot(view, along)) / max(0.3, dot(view, normal));
                float2 at = uv;
                half high = 0;
                [unroll] for (int s = 0; s < 6; s++)
                {
                    float depth = s / 6.0;
                    at = uv - lean * depth * _Relief;
                    high = Under(at * _Tiling, sinew, breath);
                    if (1.0 - high <= depth) break;
                }
                const float e = 0.006;
                half dx = Under((at + float2(e, 0)) * _Tiling, sinew, breath) - high;
                half dy = Under((at + float2(0, e)) * _Tiling, sinew, breath) - high;
                half3 bump = normalize(normal - (across * dx + along * dy) * (_Relief / e) * 0.75);
                half3 under = lerp(lerp(_Deep.rgb, _Mid.rgb, smoothstep(0.05, 0.55, high)), _High.rgb, smoothstep(0.5, 0.95, high));
                under *= 0.65 + 0.75 * Soft(at * 0.7 + 0.2);
                half facing = 0.45 + 0.8 * saturate(dot(bump, normalize(view + float3(0, 1.1, 0))));

                // Eaten right through in places, floor and ceiling first: a grating over a glow.
                half holes = _Grate * smoothstep(0.52, 0.6, Fbm(uv * 0.27 + 0.41) + (1.0 - wall) * 0.16) * smoothstep(0.55, 0.95, age) * (1.0 - desk);
                half glowing = 0;
                if (holes > 0.01)
                {
                    float2 g = uv * float2(21.0, 10.5);
                    float2 mesh = abs(frac(float2(g.x + g.y, g.x - g.y)) - 0.5);
                    float thin = pixel * 25.0;
                    half bar = 1.0 - smoothstep(0.075, 0.075 + 0.05 + thin, min(mesh.x, mesh.y));
                    half lit = smoothstep(0.02, 0.075, min(mesh.x, mesh.y));
                    float2 below = uv - lean * 0.45;
                    half fire = PanningNoise(below, float4(0.35, 0.35, 0.02, 0.03), float4(0.8, 0.8, -0.03, 0.045), 0.3);
                    under = lerp(under, under * (0.7 + lit * 0.9), holes * bar);
                    under *= lerp(1.0, 0.06, holes * (1.0 - bar));
                    glowing = holes * (1.0 - bar) * fire * fire * 1.5 * smoothstep(0.35, 0.75, Fbm(below * 0.5 + 0.9));
                }

                half3 bare = under * (light * facing + _Fill.rgb) * (1.0 - 0.72 * shadow * (1.0 - whole));
                bare += _GrateGlow.rgb * glowing;

                // ------------------------------------------------ what is left of the paint
                float2 cuv = uv * 0.62 + flow.xy * 0.02;
                half crack = Crystal(cuv, 0.62).g;
                half blister = Crystal(uv * 0.9 + 0.3, 0.9).b;
                half blisterUp = Crystal(uv * 0.9 + 0.3 + float2(0, 0.012), 0.9).b;
                half vein = smoothstep(1.02 - creep * 0.92, 1.12 - creep * 0.7, crack) * creep;
                half ahead = 1.0 - smoothstep(0.2, 1.1, age);
                half3 left = paint * lerp(half3(1, 1, 1), _Stain.rgb * (0.75 + 0.5 * wide), creep * (0.35 + 0.45 * run));
                left *= 1.0 + clamp((blister - blisterUp) * 5.0, -0.5, 0.9) * creep * 0.8 * (1.0 - 0.85 * work) * smoothstep(0.5, 0.68, Fbm(uv * 0.3 + 0.55)); // it bubbles in places
                left *= curl;
                left = lerp(left, _VeinColor.rgb * (light + 0.15), vein * _Veins);
                // A beat runs outwards along the veins.
                half beat = pow(saturate(sin(arrive * 2.4 - _Time.y * 3.1) * 0.5 + 0.5), 6.0);
                // Alight in stretches, never all of the net at once.
                half alight = 0.05 + 0.95 * smoothstep(0.5, 0.7, Fbm(uv * 0.42 + float2(0.13, _Time.y * 0.012)));
                left += _VeinGlow.rgb * vein * smoothstep(0.35, 1.0, crack) * (0.4 + beat * 1.6) * (0.5 + ahead) * alight;

                half3 colour = lerp(bare, left, whole);

                // The rim still coming off.
                half burn = saturate(1.0 - abs(flake.a - gone) / _EdgeWidth) * smoothstep(0.02, 0.1, gone) * step(gone, 0.99) * smoothstep(0.02, 0.2, age);
                half flicker = PanningNoise(uv, float4(1.3, 1.3, 0.11, 0.17), float4(2.9, 2.9, -0.2, 0.13), 1.1);
                flicker *= smoothstep(0.42, 0.66, Soft(uv * 0.8 + _Time.y * 0.03)) * 1.7; // here and there, like embers
                colour += _EdgeGlow.rgb * burn * burn * flicker * 2.2 * (0.35 + 0.65 * ahead) * (1.0 - smoothstep(3.5, 7.0, far));

                // ------------------------------------------------ wet
                half wet = 0;
                half3 shine = bump;
                half soaked = _Wetness * smoothstep(0.05, 0.7, age);
                if (soaked > 0.01)
                {
                    float2 ruv = uv + float2(0, sag * 0.25);
                    if (wall > 0.3)
                    {
                        half2 a = Runs(ruv, 0.075, 1.3, _RunSpeed, 0.0), b = Runs(ruv + 0.37, 0.034, 0.8, _RunSpeed * 1.4, 0.5);
                        half h = max(a.x, b.x * 0.7);
                        half hx = max(Runs(ruv + float2(0.004, 0), 0.075, 1.3, _RunSpeed, 0.0).x, Runs(ruv + float2(0.374, 0.37), 0.034, 0.8, _RunSpeed * 1.4, 0.5).x * 0.7);
                        wet = h * soaked * wall;
                        shine = normalize(lerp(bump, normal, 0.5) - across * (hx - h) * 1.6);
                    }
                    half pool = smoothstep(0.5, 0.56, Fbm(uv * 0.33 + 0.77) + (age - 0.8) * 0.12) * ground;
                    half ripple = Soft(uv * 1.6 + float2(0.02, 0.013) * _Time.y) - Soft(uv * 1.6 + float2(0.03, 0.013) * _Time.y + 0.01);
                    wet = max(wet, pool * soaked);
                    shine = normalize(lerp(shine, normal + float3(ripple, 0, ripple) * 0.35, pool));
                    // Everything bare is damp.
                    wet = max(wet, (1.0 - whole) * soaked * (0.16 + 0.3 * smoothstep(0.55, 0.2, high)));
                }
                colour = lerp(colour, _Wet.rgb * (light * 0.9 + 0.12) + colour * 0.12, smoothstep(0.12, 0.55, wet));

                half3 glint = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                if (wet > 0.02 && inside > 0.01)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = p;
                    inputData.normalizedScreenSpaceUV = screen;
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, p);
                        half3 reach = l.color * l.distanceAttenuation * OnLayer(l) * step(0, dot(normal, l.direction));
                        half aligned = saturate(dot(shine, normalize(l.direction + view)));
                        glint += reach * (pow(aligned, _Gloss) + 0.022 * pow(aligned, _Gloss * 0.12));
                    LIGHT_LOOP_END
                }
            #endif
                half graze = pow(1.0 - saturate(dot(shine, view)), 4.0);
                glint = Roll(glint, 0.7) * inside + light * graze * 0.07;
                colour += glint * smoothstep(0.02, 0.4, wet) * 0.9;

                half alpha = smoothstep(-0.45, -0.2, age);
                // Lamps and lit screens burn on through it.
                alpha *= 1.0 - smoothstep(0.9, 2.2, Luma(still));
                alpha *= lerp(0.9, 1.0, inside) * (1.0 - smoothstep(10.0, 16.0, far));
                return half4(max(colour, 0.0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
