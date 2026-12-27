// What the operator sees as they die (Ending): the control room through their own eyes, or a security
// camera's picture of it, drawn over the whole screen. Nothing here is a decoration of the picture: each
// level is something that is happening to the eyes behind it.
//   _Lids     the eyelids: 0 open, 1 shut.            _Dry    eyes kept open too long: red, stinging, wet.
//   _Tunnel   sight closing in from the edges.        _Fade   the colour going out of it.
//   _Blur     out of focus.                           _Double the two eyes no longer agreeing.
//   _Rise     black fluid coming up over the lens (0 at the bottom of the view, 1 at the top).
//   _Rot      corrosion eating in from _RotAt.        _Veil   everything warm and sick (049-2's eyes).
//   _Cctv     an infrared security camera instead of an eye.  _Break  its picture tearing.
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
            float4 _MainTex_TexelSize;
            float4 _RotAt;
            float _Level, _Lids, _Dry, _Tunnel, _Fade, _Blur, _Double, _Rise, _Rot, _Veil, _Cctv, _Break, _Heat;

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
                    col += (Hash(floor(uv * grid) + tick * 7.0) - 0.5) * ((0.012 + 0.07 * l) + 0.4 * _Break) * saturate(_Level * 4.0);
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

                float grain = Hash(floor(i.positionCS.xy / 1.5) * 0.731 + frac(floor(t * 24.0) * 0.137) * 91.0) - 0.5;
                col += grain * 0.006 * (0.1 + sqrt(saturate(luma))) * _Level;
                col *= saturate(1.12 - 0.22 * r2);
                return half4(max(col, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
