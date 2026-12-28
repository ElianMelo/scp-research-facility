// What the operator sees as they die (Ending): the control room through their own eyes, or a security
// camera's picture of it, drawn over the whole screen. Nothing here is a decoration of the picture: each
// level is something that is happening to the eyes behind it.
//   _Lids     the eyelids: 0 open, 1 shut.            _Dry    eyes kept open too long: red, stinging, wet.
//   _Tunnel   sight closing in from the edges.        _Fade   the colour going out of it.
//   _Blur     out of focus.                           _Double the two eyes no longer agreeing.
//   _Rise     black fluid coming up over the lens (0 at the bottom of the view, 1 at the top).
//   _Rot      corrosion eating in from _RotAt.        _Veil   everything warm and sick (049-2's eyes).
//   _Cctv     an infrared security camera instead of an eye.  _Break  its picture tearing.
//   _White    a flash too bright to be seen by.      _Blind  what it leaves: nothing, and least of all where one looks.
//             _Through: how much of what moves out there gets through that all the same (_LingerTex: the last moments of it, one over the other).
//   _Cut      claws that have gone across the face (Ending.Claw), up to six blows of four: open, wet, and running.  _Blood  what runs into the eyes.
//   _After    what stood there as it went off (_AfterTex), printed on the eye: it goes wherever that looks. _Age: 0 fresh, 1 old.
//   _Grain    the noise over all of it: left out of what is kept on the tape, where it would take more room than the picture (EndingTape puts it back).
//   _Heat     that camera shows how warm things are, not how bright: black and blue is cold, white is a living body.
Shader "SCP/Ending/Sight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "black" {}
        _Level ("Level", Range(0, 2)) = 1
        _Lids ("Eyelids", Range(0, 1)) = 0
        _Dry ("Dry Eyes", Range(0, 1)) = 0
        _Tunnel ("Tunnel", Range(0, 1)) = 0
        _Fade ("Colour Gone", Range(0, 1)) = 0
        _Blur ("Blur", Range(0, 1)) = 0
        _Double ("Double Sight", Range(0, 1)) = 0
        _Rise ("Fluid Level", Range(-0.3, 1.3)) = -0.3
        _Rot ("Corrosion", Range(0, 1)) = 0
        _RotAt ("Corrosion From", Vector) = (0.5, 0.5, 0, 0)
        _Veil ("Sick Veil", Range(0, 1)) = 0
        _Cctv ("Security Camera", Range(0, 1)) = 0
        _Break ("Break-up", Range(0, 1)) = 0
        _Heat ("Thermal Picture", Range(0, 1)) = 0
        _White ("Flash", Range(0, 1)) = 0
        _Blind ("Flash Blindness", Range(0, 1)) = 0
        _Through ("Seen Through the Blindness", Range(0, 2)) = 0
        [NoScaleOffset] _LingerTex ("Last Moments", 2D) = "black" {}
        _Blood ("Blood in the Eyes", Range(0, 1)) = 0
        [NoScaleOffset] _AfterTex ("After-image", 2D) = "black" {}
        _After ("After-image Strength", Range(0, 1)) = 0
        _Age ("After-image Age", Range(0, 1)) = 0
        _Grain ("Grain", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One Zero

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_AfterTex); SAMPLER(sampler_AfterTex);
            TEXTURE2D(_LingerTex); SAMPLER(sampler_LingerTex);
            float4 _MainTex_TexelSize;
            float4 _RotAt;
            float _Level, _Lids, _Dry, _Tunnel, _Fade, _Blur, _Double, _Rise, _Rot, _Veil, _Cctv, _Break, _Heat, _White, _Blind, _After, _Age, _Through, _Blood, _Grain;
            #define CUTS 6
            // Where the middle of a blow is (in heights of the picture, from its middle), its way in radians and how long it is; then how long ago it was, its seed and how deep.
            float4 _Cut[CUTS], _CutAge[CUTS];
            float _Cuts;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float Hash(float2 p)
            {
                // Holds for whole numbers too: a simpler one draws stripes over a grid of pixels.
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float s = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { s += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return s;
            }

            half3 Look(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv)).rgb; }

            static const float2 Disc[12] =
            {
                float2(-0.326, -0.406), float2(-0.840, -0.074), float2(-0.696, 0.457), float2(-0.203, 0.621), float2(0.962, -0.195), float2(0.473, -0.480),
                float2(0.519, 0.767), float2(0.185, -0.893), float2(0.507, 0.064), float2(0.896, 0.412), float2(-0.322, -0.933), float2(-0.792, -0.598)
            };

            half3 Soft(float2 uv, float amount, float aspect)
            {
                half3 sum = Look(uv);
                if (amount < 0.0008) return sum;
                float turn = Hash(uv * 731.0) * 6.283;
                float2x2 r = float2x2(cos(turn), -sin(turn), sin(turn), cos(turn));
                for (int k = 0; k < 12; k++) sum += Look(uv + mul(r, Disc[k]) * amount * float2(1.0 / aspect, 1.0));
                return sum / 13.0;
            }

            // One hand of it across the face: three long tears and a short one. Each opens from where the claw went in, is dark inside
            // and wet along its edges, drags what it has opened after it, and then it runs.
            half3 Clawed(half3 col, float2 p, float4 at, float4 how)
            {
                float2 along = float2(cos(at.z), sin(at.z)), across = float2(-along.y, along.x);
                // Down the picture is down for what runs, whichever way the claws went.
                if (across.y < 0.0) across = -across;
                float2 q = p - at.xy;
                half3 was = col;
                float x = dot(q, along) / at.w, y = dot(q, across);
                float gone = saturate(how.x / 0.12);
                for (int k = 0; k < 4; k++)
                {
                    float seed = how.y + k * 7.31;
                    float from = -0.5 + 0.13 * Hash(float2(seed, 1.7)) + (k == 3 ? 0.24 : 0.0), to = 0.5 - 0.22 * Hash(float2(seed, 5.1)) - (k == 3 ? 0.12 : 0.0);
                    float deep = how.z * (k == 1 ? 1.25 : k == 3 ? 0.55 : 0.8 + 0.35 * Hash(float2(seed, 2.9)));
                    float off = ((k - 1.5) * 0.105 + 0.03 * (Hash(float2(seed, 9.3)) - 0.5)) * (1.0 + 0.45 * x);
                    float u = (x - from) / (to - from), mid = saturate(4.0 * u * (1.0 - u));
                    // The hand turns as it comes down, and skin gives way as it likes.
                    #define PATH(X, U) (off + 0.085 * (1.0 - 4.0 * (X) * (X)) + 0.026 * (Noise(float2((U) * 3.3, seed + 3.0)) - 0.5))
                    float side = y - PATH(x, u);
                    float reach = saturate((gone * 1.2 - u) * 7.0) * step(0.0, u) * step(u, 1.0);
                    float wide = deep * 0.0205 * pow(mid, 0.75) * (0.45 + 1.0 * Noise(float2(u * 5.0, seed + 11.0))) * reach;
                    float torn = 0.0050 * (Noise(float2(u * 42.0, seed + (side > 0.0 ? 1.0 : 5.0))) - 0.5) + 0.0025 * (Noise(float2(u * 130.0, seed + (side > 0.0 ? 2.0 : 6.0))) - 0.5);
                    float d = abs(side) - wide + torn * saturate(wide * 160.0);
                    if (wide > 0.0003)
                    {
                        // Smeared along the way that the claw went, on the side that it came out at.
                        float drag = Noise(float2(u * 5.0, side * 95.0 + seed)) * 0.65 + Noise(float2(u * 13.0, side * 260.0)) * 0.35;
                        float soak = exp(-max(d, 0.0) * 30.0) * smoothstep(0.30, 0.75, drag + 0.45 * exp(-max(d, 0.0) * 80.0)) * saturate(wide * 120.0);
                        col = lerp(col, col * half3(0.40, 0.03, 0.025) + half3(0.013, 0.0004, 0.0004), soak * 0.92);
                        float inside = smoothstep(0.0010, -0.0010, d), depth = saturate(-d / max(wide, 1e-4));
                        half3 flesh = lerp(half3(0.105, 0.0045, 0.0035), half3(0.0040, 0.0002, 0.0002), smoothstep(0.02, 0.55, depth));
                        flesh *= 0.45 + 1.1 * Noise(float2(u * 24.0, side * 420.0));
                        // The light on the wet of its lower lip.
                        flesh += half3(0.20, 0.085, 0.07) * smoothstep(0.62, 0.95, Noise(float2(u * 20.0, seed + 21.0))) * exp(-pow((side + wide * 0.80) * 520.0, 2.0));
                        col = lerp(col, flesh, inside);
                    }
                    // It runs: straight down the picture, from the lowest of it, slower and slower.
                    if (abs(along.x) > 0.15)
                    for (int j = 0; j < 2; j++)
                    {
                        float own = seed + 31.0 + j * 13.7, much = Hash(float2(own, 2.2));
                        if (much < 0.35) continue;
                        float du = 0.16 + 0.36 * j + 0.30 * Hash(float2(own, 4.4)), dx = lerp(from, to, du);
                        float2 root = at.xy + along * (dx * at.w) + across * (PATH(dx, du) - deep * 0.006);
                        float age = max(0.0, how.x - 0.10 - 0.55 * Hash(float2(own, 6.1)));
                        float run = how.z * (0.05 + 0.50 * much * much) * (1.0 - exp(-age * (0.30 + 0.7 * much)));
                        float down = root.y - p.y, bend = 0.012 * (Noise(float2(p.y * 7.0, own)) - 0.5) - 0.012 * (Noise(float2(root.y * 7.0, own)) - 0.5);
                        float aside = p.x - root.x - bend;
                        float thick = 0.0030 + 0.0045 * much * exp(-down * 9.0) + 0.0036 * exp(-pow((down - run) / 0.013, 2.0)) * saturate(run * 10.0);
                        float drop = smoothstep(thick, thick * 0.6, abs(aside)) * smoothstep(-0.004, 0.002, down) * smoothstep(run + 0.007, run + 0.001, down) * step(0.004, run);
                        half3 wet = half3(0.030, 0.0010, 0.0008) + half3(0.11, 0.030, 0.024) * smoothstep(0.45, 0.0, abs(aside / thick + 0.38));
                        col = lerp(col, wet, drop * 0.95);
                    }
                    #undef PATH
                }
                return lerp(col, was, how.w);
            }

            // Down over the brow and in from the sides, thin at its edge, where light still comes through it.
            half3 Bloody(half3 col, float2 uv, float aspect, float t)
            {
                float2 c = uv * 2.0 - 1.0, p = c * float2(aspect, 1.0);
                float n = Fbm(p * 1.3 + 5.0) - 0.47, fine = Fbm(p * float2(7.0, 2.6) + 2.0) - 0.47;
                // In runs from above, no two of them as far.
                float lane = uv.x * aspect * 11.0, a = Hash(float2(floor(lane), 8.0)), b = Hash(float2(floor(lane) + 1.0, 8.0));
                float run = lerp(a, b, smoothstep(0.25, 0.75, frac(lane)));
                float edge = max(length(c * float2(0.84, 0.92)), 0.70 + 0.55 * c.y + 0.62 * run * run * _Blood);
                float m = _Blood * 1.70 - 1.62 + edge + n * 0.62 + fine * 0.14;
                float thin = smoothstep(0.0, 0.42, m), thick = smoothstep(0.25, 0.80, m);
                col = lerp(col, col * half3(0.55, 0.030, 0.022) + half3(0.0065, 0.0002, 0.0002), thin);
                return lerp(col, half3(0.0120, 0.0004, 0.0003) * (0.5 + 1.0 * saturate(fine + 0.5)), thick * 0.95);
            }

            // The colours that a thermal camera gives to heat.
            half3 Warm(half h)
            {
                half3 c = lerp(half3(0.004, 0.005, 0.022), half3(0.022, 0.012, 0.13), smoothstep(0.0, 0.22, h));
                c = lerp(c, half3(0.26, 0.012, 0.24), smoothstep(0.18, 0.45, h));
                c = lerp(c, half3(0.90, 0.13, 0.02), smoothstep(0.42, 0.68, h));
                c = lerp(c, half3(1.0, 0.62, 0.07), smoothstep(0.66, 0.86, h));
                return lerp(c, half3(1.0, 0.96, 0.78), smoothstep(0.85, 1.0, h));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float aspect = _MainTex_TexelSize.z / max(1.0, _MainTex_TexelSize.w);
                float2 c = uv * 2.0 - 1.0;
                float t = _Time.y;
                float tick = floor(t * 15.0);

                // ---- a security camera: a bulging lens, a few hundred lines, torn bands
                if (_Cctv > 0.5)
                {
                    float2 p = c * (1.0 + 0.07 * dot(c, c));
                    uv = p * 0.5 + 0.5;
                    float band = floor(uv.y * 16.0 + Hash(float2(tick, 1.7)) * 9.0);
                    uv.x += step(1.0 - _Break * 0.6, Hash(float2(band, tick))) * (Hash(float2(tick, band)) - 0.5) * 0.25 * _Break;
                    float2 grid = float2(360.0 * aspect, 360.0);
                    uv = (floor(uv * grid) + 0.5) / grid;
                    half3 s = Look(uv) * _Level;
                    half l = dot(s, half3(0.45, 0.35, 0.2));
                    l = pow(saturate(l * 1.7), 0.8);
                    // Infrared: it sees by its own lamp, brightest in the middle.
                    half3 col = l * half3(0.78, 0.92, 0.84);
                    if (_Heat > 0.5)
                    {
                        // Coarser still, and soft: heat has no edges.
                        float2 cell = float2(200.0 * aspect, 200.0);
                        float2 at = (floor(uv * cell) + 0.5) / cell;
                        half h = 0.0;
                        for (int k = 0; k < 12; k++) { half3 q = Look(at + Disc[k] * 0.006 * float2(1.0 / aspect, 1.0)); h += dot(q, half3(0.3, 0.4, 0.3)); }
                        col = Warm(saturate(pow(saturate(h / 12.0 * _Level * 1.5), 0.62) + 0.03 * (Fbm(uv * 14.0) - 0.5)));
                    }
                    col += (Hash(floor(uv * grid) + tick * 7.0) - 0.5) * ((0.012 + 0.07 * l) * _Grain + 0.4 * _Break) * saturate(_Level * 4.0);
                    col *= 0.93 + 0.07 * sin(i.uv.y * grid.y * 3.14159);
                    col *= 0.93 + 0.07 * smoothstep(0.0, 0.06, abs(frac(i.uv.y - t * 0.07) - 0.5));
                    col *= saturate(1.15 - 0.55 * dot(c, c));
                    float edge = step(max(abs(p.x), abs(p.y)), 1.0);
                    return half4(max(col, 0.0) * edge, 1.0);
                }

                // ---- an eye
                float r2 = dot(c, c);
                float dry = _Dry;
                // Tears stand along the lower lid and swim.
                float tears = dry * smoothstep(0.42, 0.0, uv.y + 0.05 * sin(uv.x * 9.0 + t));
                uv += tears * 0.02 * float2(sin(uv.y * 38.0 + t * 1.7), cos(uv.x * 27.0 - t * 1.3));
                // Under the fluid's surface nothing keeps its shape.
                float level = _Rise + 0.018 * sin(uv.x * 7.0 + t * 1.9) + 0.03 * (Fbm(float2(uv.x * 5.0, t * 0.35)) - 0.5);
                float under = smoothstep(0.012, -0.012, uv.y - level);
                float lip = exp(-abs(uv.y - level) * 42.0) * step(-0.25, _Rise);
                uv.y += lip * 0.045;

                float soft = 0.028 * _Blur + 0.012 * dry * saturate(r2 * 0.8) + 0.012 * tears;
                half3 col = Soft(uv, soft, aspect);
                if (_Double > 0.001)
                {
                    float2 apart = float2(0.045 + 0.012 * sin(t * 0.9), 0.012 * sin(t * 0.7)) * _Double;
                    col = lerp(col, 0.5 * (Soft(uv + apart, soft, aspect) + Soft(uv - apart, soft, aspect)), saturate(_Double * 3.0));
                }
                col *= _Level;

                half luma = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(col, luma * half3(0.94, 1.0, 1.03), _Fade);
                col = lerp(col, (luma * 0.85 + 0.012) * half3(1.12, 1.0, 0.62), _Veil * 0.85);

                // Veins come up red from the corners of the eyes.
                if (dry > 0.001)
                {
                    float2 polar = float2(atan2(c.y, c.x) * 5.0, length(c) * 2.2);
                    float vein = abs(Fbm(polar + float2(0.0, 3.0)) - 0.47);
                    vein = smoothstep(0.05, 0.0, vein) * smoothstep(0.75, 1.45, length(c));
                    float rim = smoothstep(0.55, 1.6, length(c));
                    col = lerp(col, col * half3(1.0, 0.45, 0.4) + half3(0.05, 0.003, 0.002) * rim, saturate(dry * rim * 1.1));
                    col += half3(0.13, 0.008, 0.006) * vein * dry;
                }

                // Sight going, from the outside in, in slow waves.
                float hole = lerp(2.3, -0.25, _Tunnel) + 0.06 * sin(t * 2.1) * _Tunnel;
                col *= smoothstep(hole + 0.75, hole - 0.15, length(c * float2(1.0, 0.92)) + 0.12 * (Fbm(c * 2.0 + t * 0.2) - 0.5) * _Tunnel);

                // Corrosion: it eats outwards from where the hand is, brown at its edge, then there is nothing.
                if (_Rot > 0.001)
                {
                    float2 from = (i.uv - _RotAt.xy) * float2(aspect, 1.0);
                    float n = Fbm(i.uv * float2(aspect, 1.0) * 6.0 + 4.0) - 0.47 + 0.45 * (Fbm(i.uv * float2(aspect, 1.0) * 23.0) - 0.47);
                    float d = _Rot * 2.1 - length(from) + n * 0.75;
                    half3 rust = lerp(half3(0.10, 0.052, 0.018), half3(0.018, 0.012, 0.008), saturate(d * 7.0));
                    col = lerp(col, col * half3(0.62, 0.46, 0.27), smoothstep(-0.34, -0.02, d));
                    col = lerp(col, rust * (0.5 + 1.2 * Noise(i.uv * 210.0)), smoothstep(-0.05, 0.02, d));
                    col *= 1.0 - smoothstep(0.05, 0.3, d);
                }

                // The fluid: black, brown where it is thin, a wet line along its surface.
                float murk = saturate((level - uv.y) * 5.0);
                half3 fluid = lerp(half3(0.032, 0.021, 0.010) + col * 0.22, half3(0.004, 0.003, 0.002), murk);
                fluid *= 0.7 + 0.6 * Fbm(uv * float2(4.0, 7.0) + float2(0.0, -t * 0.5));
                col = lerp(col, fluid, under);
                col += half3(0.10, 0.085, 0.055) * exp(-abs(uv.y - level) * 160.0) * step(-0.25, _Rise) * (0.35 + luma * 3.0);

                // The lids: dark skin with a little light coming through, soft where they are near the eye.
                if (_Lids > 0.001)
                {
                    float arch = 1.0 - 0.30 * c.x * c.x;
                    float top = 0.43 + lerp(0.95, -0.02, _Lids) * arch;
                    float bottom = 0.43 - lerp(0.72, 0.02, smoothstep(0.0, 1.0, _Lids)) * arch;
                    float blurred = lerp(0.13, 0.02, _Lids);
                    float open = smoothstep(top + blurred * 0.4, top - blurred, i.uv.y) * smoothstep(bottom - blurred * 0.4, bottom + blurred, i.uv.y);
                    open *= 1.0 - smoothstep(0.93, 1.0, _Lids);
                    half3 skin = half3(0.020, 0.0035, 0.002) * (1.0 - _Lids * 0.8) * (0.6 + 0.5 * Fbm(i.uv * 9.0));
                    // Lashes, out of focus, hanging into it from above.
                    float lash = smoothstep(0.55, 1.0, Noise(float2(i.uv.x * 46.0 + c.x * 5.0, 2.0))) * smoothstep(top - 0.10, top, i.uv.y) * saturate(_Lids * 3.0);
                    col = lerp(skin, col * (1.0 - 0.7 * lash), open);
                }

                // Burnt out: it comes back from the edges, in patches, and last of all where one looks. What is seen until then is the
                // eye's own light.
                if (_Blind > 0.001)
                {
                    float n = Fbm(c * float2(aspect, 1.0) * 1.3 + float2(3.0, t * 0.05)) - 0.47;
                    float gone = smoothstep(0.0, 0.55, _Blind * 1.75 - 0.72 * smoothstep(0.15, 1.25, length(c * float2(1.0, 0.9))) + n * 1.1 * (1.0 - _Blind) - 0.12);
                    col *= 1.0 - 0.992 * gone;
                    float2 drift = c * float2(aspect, 1.0);
                    float swim = Fbm(drift * 1.6 + float2(Fbm(drift * 1.1 + t * 0.13), Fbm(drift * 1.1 - t * 0.11 + 7.0)) * 2.2);
                    half3 own = lerp(half3(0.030, 0.012, 0.050), half3(0.010, 0.036, 0.026), smoothstep(0.35, 0.62, Fbm(drift * 0.8 + 11.0 + t * 0.09)));
                    // What moves, if it is black against something: without an edge to it, late, and only where the eye has something left.
                    if (_Through > 0.001)
                    {
                        half3 s = 0.0;
                        for (int k = 0; k < 12; k++) s += SAMPLE_TEXTURE2D(_LingerTex, sampler_LingerTex, saturate(i.uv + 0.010 * (float2(swim, 1.0 - swim) - 0.5) + Disc[k] * 0.012 * float2(1.0 / aspect, 1.0))).rgb;
                        half seen = dot(s / 12.0, half3(0.3, 0.55, 0.15));
                        seen = pow(saturate(seen * 2.2), 1.35);
                        half left = 0.45 + 0.55 * smoothstep(0.30, 0.62, Fbm(drift * 1.4 + float2(t * 0.10, 4.0)));
                        col += half3(0.62, 0.37, 0.30) * seen * left * _Through * gone;
                    }
                    col += own * smoothstep(0.40, 0.75, swim) * gone * (_Through > 0.001 ? 0.30 : 0.55);
                }
                // The print. It doesn't belong to the room: it lies on the eye, open or shut.
                if (_After > 0.001)
                {
                    float2 at = i.uv + 0.004 * float2(sin(t * 0.7), cos(t * 0.53));
                    half a = 0.0;
                    for (int m = 0; m < 12; m++) a += dot(SAMPLE_TEXTURE2D(_AfterTex, sampler_AfterTex, saturate(at + Disc[m] * (0.0012 + 0.008 * _Age) * float2(1.0 / aspect, 1.0))).rgb, half3(0.3, 0.59, 0.11));
                    a = smoothstep(0.10, 0.62, a / 12.0) * (0.88 + 0.12 * Fbm(at * 9.0 + t * 0.3));
                    half3 tint = lerp(half3(1.0, 0.93, 0.62), half3(0.30, 0.95, 0.42), smoothstep(0.0, 0.18, _Age));
                    tint = lerp(tint, half3(0.72, 0.10, 0.58), smoothstep(0.25, 0.55, _Age));
                    tint = lerp(tint, half3(0.13, 0.13, 0.52), smoothstep(0.62, 1.0, _Age));
                    // Over something bright it is a shadow, over the dark a light.
                    col *= 1.0 - 0.75 * a * saturate(_After * 1.6);
                    col += tint * a * _After * lerp(0.75, 0.32, smoothstep(0.0, 0.3, _Age));
                }
                // Torn, and wet: on the face itself, over everything that the eye sees or thinks it does. Shut lids hide it.
                if (_Blood > 0.001) col = lerp(col, Bloody(col, i.uv, aspect, t), 1.0 - smoothstep(0.5, 1.0, _Lids));
                if (_Cuts > 0.5)
                {
                    half3 torn = col;
                    float2 p = (i.uv - 0.5) * float2(aspect, 1.0);
                    for (int g = 0; g < min(CUTS, (int)_Cuts); g++) torn = Clawed(torn, p, _Cut[g], _CutAge[g]);
                    col = lerp(torn, col, smoothstep(0.5, 1.0, _Lids));
                }
                col = lerp(col, half3(1.0, 0.985, 0.94), _White);

                float grain = Hash(floor(i.positionCS.xy / 1.5) * 0.731 + frac(floor(t * 24.0) * 0.137) * 91.0) - 0.5;
                col += _Grain * grain * 0.006 * (0.1 + sqrt(saturate(luma))) * _Level;
                col *= saturate(1.12 - 0.22 * r2);
                return half4(max(col, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
