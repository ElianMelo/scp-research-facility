// What a wrong setting does to the wall round a countermeasure station (StationClimate): the operator
// sees it in the room, not on a scale. It is painted by projection, from the depth of what is behind each
// pixel, inside a box round the station: it lies on the real wall and creeps in over the rim of the plate,
// never over the controls. Everything is measured in metres from the middle of the plate.
//   _Kind 0  air        x cold: ferns of frost closing over  y hot: scorched, blistered, the rim glowing
//                       z damp: beads and runs, the wall dark with it  w dry: the paint curling off in dust
//   _Kind 1  chemicals  x acid: eaten away, fizzing at the edge  y caustic: a white crust  z oil: runs with its colours
//   _Kind 2  sound      x too low (-) or too high (+): the wall ripples, inwards or outwards, wide or tight
//                       y phase: two of them across each other, standing still
//   _Kind 3  rays       x alpha, y beta, z gamma: what gets through a shield that is too thin (-) lights the
//                       wall its own way; from one too thick (+) only the rim of the plate is hot
// Each value is how strongly the last test found it, 0 to 1.
Shader "SCP/Stations/Climate"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Kind ("Kind", Float) = 0
        _Signs ("What is wrong", Vector) = (0, 0, 0, 0)
        _Half ("Half the plate (m)", Vector) = (0.49, 0.245, 0, 0)
        _Reach ("How far it spreads (m)", Float) = 0.8
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-70" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "Climate"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Signs, _Half;
                float _Kind, _Reach;
                half _Paint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = dot(abs(_Signs), 1.0) > 0.01 ? TransformObjectToHClip(i.positionOS.xyz) : float4(2, 2, 2, 1);
                return o;
            }

            static float texels;
            half4 Noise(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p * perMetre, max(0, log2(texels * perMetre * 0.5))); }
            half4 Decay(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, p * perMetre, max(0, log2(texels * perMetre) - 0.3)); }
            half4 Crystal(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p * perMetre, max(0, log2(texels * perMetre) - 0.3)); }

            static half3 light;      // on the wall here
            static half3 colour;     // of the wall, with what is on it
            static half cover;       // how much of it is changed

            void Lay(half3 over, half much)
            {
                much = saturate(much);
                colour = lerp(colour, over, much);
                cover = 1.0 - (1.0 - cover) * (1.0 - much);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw);
                if (IsSky(raw)) discard;
                float3 size = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                float3 l = mul(unity_WorldToObject, float4(p, 1)).xyz;
                if (any(abs(l) > 0.5)) discard;
                l *= size;
                // On the wall, or on the face of the plate: not on what stands out of it, nor on an arm in front of it.
                if (l.z < -0.027 || l.z > 0.05) discard;
                float2 q = l.xy;
                half4 rough = Noise(q, 1.9), broad = Noise(q + 0.37, 0.62), small = Noise(q + 0.11, 5.3);
                float2 beyond = abs(q) - _Half.xy;
                float off = length(max(beyond, 0.0)) + min(max(beyond.x, beyond.y), 0.0);
                half on = smoothstep(-0.03, -0.006, off + (rough.g - 0.5) * 0.03 + (small.r - 0.5) * 0.012);
                if (on <= 0.003) discard;
                // It gives out before the box does.
                on *= smoothstep(0.5, 0.42, max(abs(l.x / size.x), abs(l.y / size.y)));

                float3 toEye = _WorldSpaceCameraPos - p;
                float far = length(toEye);
                half3 view = toEye / far;
                texels = far * 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y) * 512.0;
                half3 normal = SceneNormal(screen, p);
                half facing = saturate(dot(normal, view));
                float t = _Time.y;
                float out_ = max(off, 0.0);

                half3 still = SampleSceneColor(screen);
                float2 blur = 9.0 / _ScaledScreenParams.xy;
                light = (still * 2.0 + SampleSceneColor(screen + blur) + SampleSceneColor(screen - blur) + SampleSceneColor(screen + float2(blur.x, -blur.y)) + SampleSceneColor(screen + float2(-blur.x, blur.y))) / 6.0;
                light = Roll(lerp(Luma(light).xxx, light, 0.5) / _Paint, 1.5) + 0.05;
                colour = still;
                cover = 0;

                if (_Kind < 0.5)
                {
                    // ------------------------------------------------ dry: it lets go of the wall
                    if (_Signs.w > 0.01)
                    {
                        half gain = _Signs.w * _Reach * 1.15 - out_ * 1.25 + (broad.r - 0.5) * 0.9 + (rough.r - 0.5) * 0.25;
                        half4 flake = Decay(q, 1.7);
                        // Whole flakes, one after another: gone, or curled up at the edge.
                        half gone = smoothstep(0.0, 0.03, gain * 1.1 - 0.12 - flake.b * 0.62) * smoothstep(0.015, 0.05, flake.a);
                        half curled = smoothstep(0.0, 0.05, gain * 1.1 + 0.06 - flake.b * 0.62) * (1.0 - gone);
                        half lip = curled * smoothstep(0.1, 0.02, flake.a) * smoothstep(0.35, 0.7, rough.a + small.r * 0.3);
                        Lay(colour * lerp(1.0, 1.16, curled) * half3(1.04, 1.0, 0.92), curled * 0.8);
                        Lay(half3(0.5, 0.45, 0.36) * light * (0.55 + 0.5 * rough.a) * lerp(0.42, 1.0, smoothstep(0.02, 0.16, flake.a)), gone * 0.95);
                        Lay(half3(0.72, 0.67, 0.57) * light, lip * 0.6);
                        half dust = smoothstep(0.2, 0.75, gain) * smoothstep(0.3, 0.75, small.a * 0.6 + rough.g * 0.55);
                        Lay(half3(0.72, 0.66, 0.54) * light * (0.8 + 0.4 * small.r), dust * 0.26);
                    }
                    // ------------------------------------------------ damp: it stands on it and runs
                    if (_Signs.z > 0.01)
                    {
                        // Further down than up.
                        half gain = _Signs.z * _Reach * 1.25 - out_ * lerp(1.7, 0.95, smoothstep(0.1, -0.35, q.y)) + (broad.g - 0.5) * 0.7;
                        half wet = smoothstep(0.0, 0.3, gain);
                        // Sweat: drops of every size, gathered where it is wettest, none of them round for long.
                        float2 sagging = q + float2((small.g - 0.5) * 0.006, (rough.g - 0.5) * 0.01);
                        half gathered = smoothstep(0.38, 0.62, broad.r * 0.5 + rough.r * 0.5);
                        half tiny = Crystal(sagging + 0.2, 4.7).b, some = Crystal(sagging * float2(1.0, 0.8) + 0.51, 2.6).b;
                        half beads = max(smoothstep(0.62, 0.86, tiny) * 0.42, smoothstep(0.78, 0.95, some) * gathered) * smoothstep(0.05, 0.3, gain);
                        half2 a = Runs(q, 0.045, 0.62, 0.075, 0.1), b = Runs(q + 0.3, 0.021, 0.44, 0.11, 0.6);
                        half runs = max(a.x, b.x * 0.8) * smoothstep(0.02, 0.2, gain);
                        half stands = max(beads, runs);
                        Lay(colour * lerp(0.62, 0.44, wet) * half3(0.9, 0.97, 1.04), wet * 0.85);
                        // A drop is a lens: bright below, dark above.
                        half2 slope = half2(Crystal(sagging + 0.2 + float2(0.0, 0.0022), 4.7).b - tiny + Crystal((sagging + float2(0.0, 0.003)) * float2(1.0, 0.8) + 0.51, 2.6).b - some, Runs(q + float2(0.003, 0.0), 0.045, 0.62, 0.075, 0.1).x - a.x);
                        half shine = pow(saturate(0.42 - slope.x * 1.9 + slope.y * 0.6), 4.0);
                        Lay(colour * lerp(0.7, 1.35, saturate(0.5 - slope.x * 2.0)) + half3(0.72, 0.86, 0.95) * light * (shine * 1.3 + runs * runs * 0.28), stands * 0.85);
                        Lay(half3(0.6, 0.72, 0.8) * light, wet * pow(1.0 - facing, 3.0) * 0.5);
                    }
                    // ------------------------------------------------ cold: it grows over it
                    if (_Signs.x > 0.01)
                    {
                        half gain = _Signs.x * _Reach * 1.3 - out_ * 1.2 + (broad.r - 0.5) * 0.7 + (rough.g - 0.5) * 0.2;
                        half4 fine = Crystal(q, 2.1), big = Crystal(q + 0.37, 0.9);
                        half fern = max(big.r, fine.r * 0.85);
                        half ahead = smoothstep(-0.12, 0.4, gain), closes = smoothstep(0.15, 0.95, gain + rough.r * 0.3 - 0.15);
                        half ice = saturate(smoothstep(0.72 - 0.6 * ahead, 0.92 - 0.42 * ahead, fern + ahead * 0.1) * ahead + closes * 0.75);
                        half lift = Crystal(q + float2(0.0, 0.006), 2.1).r - fine.r;
                        half3 white = lerp(half3(0.36, 0.55, 0.74), half3(0.84, 0.95, 1.0), saturate(fern * 0.85 + closes * 0.3));
                        half3 frosted = white * (light * (0.62 + lift * 1.0) + 0.05);
                        frosted += fine.a * step(0.9, Hash2(floor(q * 70.0) + floor(dot(view, float3(37, 51, 29)) * 4.0))) * light * 1.7;
                        Lay(frosted, ice * 0.95);
                    }
                    // ------------------------------------------------ hot: it chars, and the rim of the plate glows
                    if (_Signs.y > 0.01)
                    {
                        // Further up than down.
                        half gain = _Signs.y * _Reach * 1.2 - out_ * lerp(1.7, 1.0, smoothstep(-0.15, 0.4, q.y)) + (broad.g - 0.5) * 0.75 + (rough.r - 0.5) * 0.25;
                        half browned = smoothstep(-0.02, 0.35, gain), charred = smoothstep(0.3, 0.72, gain);
                        half blister = Crystal(q + 0.6, 1.2).b, vein = Crystal(q + 0.1, 0.8).g;
                        half swells = smoothstep(0.45, 0.85, blister);
                        Lay(colour * lerp(half3(0.86, 0.62, 0.4), half3(0.42, 0.24, 0.15), browned) * (1.0 + swells * 0.35), browned * 0.92);
                        Lay(half3(0.035, 0.028, 0.024) * (light + 0.1) * (0.6 + rough.a), charred * (0.55 + 0.4 * rough.r));
                        half crawl = PanningNoise(q, float4(1.7, 1.7, 0.03, 0.09), float4(3.9, 3.9, -0.05, 0.07), 0.3);
                        half breath = 0.82 + 0.18 * sin(t * 2.1) * sin(t * 0.83);
                        half rim = exp(-out_ * 42.0) * _Signs.y;
                        // Embers only here and there, never a net of them.
                        half coal = smoothstep(0.5, 0.85, vein * 0.42 + crawl * 0.75) * smoothstep(0.46, 0.66, rough.r * 0.5 + broad.r * 0.55) * smoothstep(0.1, 0.55, gain) * exp(-out_ * 6.0);
                        half hot = saturate(rim * (0.4 + 0.45 * crawl) + coal * 0.55 * _Signs.y) * breath;
                        // Red light over the wall from all of it.
                        colour += half3(1.0, 0.26, 0.05) * exp(-out_ * 5.5) * _Signs.y * breath * 0.09;
                        colour += Blackbody(hot * 0.66) * 1.25;
                        cover = max(cover, saturate(exp(-out_ * 5.0) * _Signs.y * 1.5 + hot * 3.0));
                    }
                }
                else if (_Kind < 1.5)
                {
                    // ------------------------------------------------ oil: it creeps down with its colours
                    if (_Signs.z > 0.01)
                    {
                        half gain = _Signs.z * _Reach * 1.35 - out_ * lerp(2.6, 0.85, smoothstep(0.1, -0.3, q.y)) + (broad.r - 0.5) * 0.7;
                        half runs = Runs(q + 0.13, 0.085, 0.9, 0.02, 0.3).x * smoothstep(0.0, 0.2, gain);
                        half film = max(smoothstep(0.22, 0.36, gain + (rough.r - 0.5) * 0.3), runs);
                        float3 flow = FlowVectorLod(q * 0.4 + float2(0.0, 0.006) * t);
                        half swirl = FlowNoiseLod(q * 0.9, flow.xy, flow.z, 0.06, 0.4).r;
                        half3 sheen = lerp(half3(0.5, 0.42, 0.3), ThinFilm(swirl * 1.4 + broad.g * 0.6, facing), 0.55) * smoothstep(0.5, 0.78, swirl * 0.5 + rough.g * 0.35 + broad.r * 0.25);
                        half graze = pow(1.0 - facing, 2.0);
                        Lay(half3(0.028, 0.016, 0.008) * (light + 0.05) + sheen * sheen * light * (0.16 + 0.5 * graze) + light * pow(saturate(runs + swirl - 0.62), 4.0) * 1.4, film * 0.93);
                    }
                    // ------------------------------------------------ caustic: it blooms white
                    if (_Signs.y > 0.01)
                    {
                        half gain = _Signs.y * _Reach * 1.15 - out_ * 1.35 + (broad.g - 0.5) * 0.75;
                        half4 c = Crystal(q + 0.6, 1.3);
                        half heap = c.r * 0.45 + small.r * 0.45 + rough.g * 0.4 + (Noise(q, 11.0).r - 0.5) * 0.35;
                        half lies = smoothstep(0.0, 0.16, gain - (1.0 - heap) * 0.55);
                        half edge = lies * (1.0 - smoothstep(0.0, 0.16, gain - (1.0 - heap) * 0.55 - 0.14));
                        Lay(colour * half3(0.8, 0.86, 0.84), smoothstep(-0.1, 0.2, gain) * 0.6);
                        Lay(lerp(half3(0.62, 0.7, 0.68), half3(0.9, 0.93, 0.88), heap) * light * (0.55 + 0.6 * heap - edge * 0.3), lies * 0.92);
                    }
                    // ------------------------------------------------ acid: it eats down to the brick, fizzing
                    if (_Signs.x > 0.01)
                    {
                        half gain = _Signs.x * _Reach * 1.2 - out_ * lerp(1.9, 1.0, smoothstep(0.1, -0.3, q.y)) + (broad.r - 0.5) * 0.8 + (rough.r - 0.5) * 0.3;
                        gain += Runs(q + 0.23, 0.07, 0.8, 0.03, 0.2).x * 0.22;
                        half4 r = Decay(q, 1.6);
                        half stained = smoothstep(-0.12, 0.2, gain), eaten = smoothstep(0.2, 0.27, gain);
                        half rim = saturate(1.0 - abs(gain - 0.23) / 0.055);
                        Lay(colour * half3(0.95, 0.92, 0.3), stained * 0.75);
                        Lay(half3(0.095, 0.068, 0.034) * (0.25 + r.r * 0.55 + small.r * 0.7 + rough.a * 0.8) * light, eaten * 0.94);
                        float beat = floor(t * 7.0);
                        half fizz = Crystal(q + float2(Hash1(beat), Hash1(beat + 3.1)), 3.1).b;
                        colour += half3(0.72, 0.95, 0.12) * rim * (0.1 + 0.75 * fizz * fizz) * (0.25 + 0.75 * Luma(light));
                        cover = max(cover, rim);
                    }
                }
                else if (_Kind < 2.5)
                {
                    // ------------------------------------------------ sound: the wall gives like a drum
                    float2 from = q - float2(-0.325, 0.012);
                    float r = length(from);
                    half2 way = from / max(r, 0.01);
                    half high = step(0.0, _Signs.x), much = abs(_Signs.x);
                    float close = lerp(26.0, 74.0, high);
                    half dies = smoothstep(_Reach * 1.7, 0.1, r) * on;
                    float wave = r * close - t * (high * 2.0 - 1.0) * 9.0 + (broad.r - 0.5) * 2.2;
                    half2 slope = way * cos(wave) * much * 0.6;
                    // Out of phase: a second one from the other end of the plate, and neither gets anywhere.
                    float2 other = q - float2(0.325, 0.012);
                    float r2 = length(other);
                    half stand = _Signs.y * (0.65 + 0.35 * sin(t * 5.0));
                    slope += way * cos(r * 46.0) * stand * 0.75 - other / max(r2, 0.01) * cos(r2 * 46.0) * stand * 0.75;
                    slope *= dies;
                    // Lit from above and a little to one side, as the lamps are.
                    half relit = clamp(1.0 + slope.y * 1.15 + slope.x * 0.5, 0.25, 2.1);
                    Lay(colour * relit, saturate(length(slope) * 3.5));
                    // The dust is shaken into the hollows.
                    half hollow = smoothstep(0.35, 0.95, -sin(wave)) * much + smoothstep(0.3, 0.9, -sin(r * 46.0) * sin(r2 * 46.0)) * _Signs.y * 1.4;
                    half grain = step(0.55, Hash2(floor(q * 420.0) + floor(t * 12.0)));
                    Lay(half3(0.72, 0.74, 0.66) * light, hollow * dies * (0.25 + 0.5 * grain) * smoothstep(0.35, 0.7, rough.g + small.a * 0.4) * 0.8);
                }
                else
                {
                    // ------------------------------------------------ rays: what comes through lights the paint
                    half3 thin = saturate(-_Signs.xyz), thick = saturate(_Signs.xyz);
                    float2 way = q / max(length(q), 0.01);
                    float turn = atan2(q.y, q.x);
                    half dim = 0.5 + 0.5 * Luma(light);
                    half3 shine = 0;
                    // Alpha: a hand's breadth, thick and soft, sparkling.
                    half near = exp(-out_ * 9.0);
                    shine += half3(1.0, 0.56, 0.12) * thin.x * (near * 0.24 + near * smoothstep(0.55, 0.95, Crystal(q + float2(Hash1(floor(t * 9.0)), 0.3), 2.6).a) * 2.2);
                    // Beta: threads that curl, blue-green.
                    float2 bent = q + (DistortionVectorLod(q, float4(1.3, 1.3, 0.02, 0.015), 0.4)) * 0.16;
                    half thread = pow(saturate(1.0 - abs(frac(atan2(bent.y, bent.x) * 7.3 + length(bent) * 1.9) - 0.5) * 2.0 / (0.05 + 0.1 * out_)), 1.5);
                    half pulse = pow(saturate(sin(length(q) * 9.0 - t * 5.0 + floor(atan2(bent.y, bent.x) * 7.3) * 2.4) * 0.5 + 0.5), 3.0);
                    shine += half3(0.2, 1.0, 0.72) * thin.y * exp(-out_ * 3.4) * (0.06 + thread * pulse * 1.3 * smoothstep(0.3, 0.7, rough.r + 0.15));
                    // Gamma: straight through, as far as the wall goes, burning it white where it leaves.
                    float beam = turn * 9.0 / 6.28318 * 3.0;
                    float n = floor(beam), own = Hash1(n * 3.7 + floor(t * 2.3 + Hash1(n) * 5.0));
                    half streak = pow(saturate(1.0 - abs(frac(beam) - 0.5) * 2.0 / (0.05 + 0.25 * own)), 2.0) * step(0.6, own) * (1.0 - frac(t * 2.3 + Hash1(n) * 5.0));
                    shine += half3(0.62, 0.36, 1.0) * thin.z * (streak * 0.9 * exp(-out_ * 1.6) + 0.1 * exp(-out_ * 2.2));
                    // Thrown back into the plate, it heats it.
                    half back = max(thick.x, max(thick.y, thick.z));
                    half rim = exp(-out_ * 48.0) * back, breath = 0.8 + 0.2 * sin(t * 2.7);
                    shine += Blackbody(rim * breath * (0.4 + 0.3 * rough.r)) * 1.1 + half3(1.0, 0.3, 0.06) * exp(-out_ * 7.0) * back * 0.1;
                    // The paint yellows and crazes where it has been through it.
                    half dose = max(thin.x * near, max(thin.y * exp(-out_ * 4.0), thin.z * exp(-out_ * 2.6)));
                    Lay(colour * half3(0.78, 0.7, 0.5), dose * smoothstep(0.35, 0.65, rough.r) * 0.7);
                    colour += shine * dim;
                    cover = max(cover, saturate(Luma(shine) * 6.0));
                }

                return half4(max(colour, 0.0), saturate(cover) * on);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
