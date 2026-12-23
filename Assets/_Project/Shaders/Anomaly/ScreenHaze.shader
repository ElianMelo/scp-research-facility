// What an anomaly does to the operator's own eyes: the finished view, with everything in it, passed
// through this on its way to the lens effects (OperatorSight). Layers:
//   swim      the picture pushed about by a flow map, more towards the edges (UV distortion).
//   double    the eyes drift apart: two more copies of it, and its edges split into colours
//             (spectral dispersion) the further they are from where one looks.
//   haze      vapour between the eye and the room, marched through the world so that it stays where
//             it is when the head turns: panning noise in three planes, thicker with distance (depth
//             gradient) and up by the ducts, lit by the light that is behind it.
//   blood     the capillaries of the eye standing out from the edges, with the pulse.
//   specks    hard flashes where a ray goes through the retina.
//   tunnel    the heart beating in the ears: sight closing in to what is in front, the rest dragged
//             outwards (radial blur), sallow, veined with black, and all of it with each beat.
//   burn      what was looked at when the light went, left on the eye (AfterImages): the shape of the
//             thing, first pale, then in the colours that are left, breaking up as it fades.
//   dark      a vignette with a ragged, breathing edge that closes in, and a full blackout.
Shader "SCP/Anomaly/ScreenHaze"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Haze ("Haze", Range(0, 1)) = 0
        _HazeColor ("Haze colour", Color) = (0.62, 0.68, 0.64, 1)
        _Double ("Double vision", Range(0, 1)) = 0
        _Swim ("Swimming", Range(0, 1)) = 0
        _Blood ("Capillaries", Range(0, 1)) = 0
        _Specks ("Specks", Range(0, 1)) = 0
        _SpeckColor ("Speck colour", Color) = (0.8, 1, 0.85, 1)
        _Tunnel ("Tunnel", Range(0, 1)) = 0
        _Beat ("Heartbeat", Range(0, 1)) = 0
        _Dark ("Vignette", Range(0, 1)) = 0
        _Black ("Blackout", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ScreenHaze"
            Blend Off
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag

            #include "../VFX/VfxCore.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half _Haze, _Double, _Swim, _Blood, _Specks, _Dark, _Black, _Tunnel, _Beat;
            #define BURNS 3
            float4 _Burns[BURNS];    // its middle on the screen, its height (of the screen's), how strong
            float4 _BurnAges[BURNS]; // x: 0 fresh, 1 gone
            float _BurnCount;
            TEXTURE2D(_Burn0); SAMPLER(sampler_Burn0);
            TEXTURE2D(_Burn1);
            TEXTURE2D(_Burn2);
            half4 _HazeColor, _SpeckColor;

            half3 Seen(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }

            half Vapour(float3 p)
            {
                float t = _Time.y;
                half2 a = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p.xz * 0.19 + float2(0.011, 0.017) * t + p.y * 0.07, 0).rg;
                half2 b = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(p.x + p.z * 0.6, p.y) * float2(0.31, 0.4) + float2(-0.016, 0.03) * t + a.g * 0.08, 0).gr;
                half2 c = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(p.z - p.x * 0.4, p.y * 1.2) * 0.83 + float2(0.03, 0.02) * t + b.g * 0.1, 0).rg;
                return smoothstep(0.34, 0.8, a.r * 0.45 + b.r * 0.35 + c.r * 0.2);
            }

            /// The shape itself: 1 where it stood dark against the light.
            half Shape(int k, float2 at, float lod)
            {
                if (any(at < 0.0) || any(at > 1.0)) return 0;
                half seen = k == 0 ? SAMPLE_TEXTURE2D_LOD(_Burn0, sampler_Burn0, at, lod).g : k == 1 ? SAMPLE_TEXTURE2D_LOD(_Burn1, sampler_Burn0, at, lod).g : SAMPLE_TEXTURE2D_LOD(_Burn2, sampler_Burn0, at, lod).g;
                return 1.0 - seen;
            }

            half3 Burnt(half3 seen, float2 uv, float aspect)
            {
                for (int k = 0; k < BURNS; k++)
                {
                    half strong = _Burns[k].w, age = _BurnAges[k].x;
                    if (strong <= 0.002) continue;
                    float2 q = (uv - _Burns[k].xy) * float2(aspect, 1.0) / _Burns[k].z;
                    q += DistortionVectorLod(uv, float4(1.3, 1.3, 0.02, 0.05), k) * (0.004 + 0.02 * age);
                    float2 at = float2(q.x * 2.0 + 0.5, q.y + 0.5);
                    // Never sharp, and less so as it goes; the eye was moving, and drew it out to one side.
                    float2 drawn = float2(k == 1 ? -0.06 : 0.06, 0.012 * (k - 1));
                    half shape = Shape(k, at, 2.0 + 2.6 * age), wide = Shape(k, at, 4.2), glow = Shape(k, at, 5.6);
                    half trail = (Shape(k, at + drawn * 0.45, 3.4) + Shape(k, at + drawn, 4.0)) * 0.5;
                    // It comes apart from its edges in, and is patchy where it is still there.
                    half4 mottle = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q * 0.9 + k * 0.3 + age * 0.05, 0);
                    half kept = smoothstep(age * 1.05 - 0.3, age * 1.05 - 0.05, mottle.r * 0.7 + glow * 0.35);
                    shape *= kept; trail *= kept * (1.0 - shape);
                    // Burnt deepest along the outline, where the light came past it.
                    half limb = shape * saturate(1.35 - wide * 1.1);
                    half3 tone = lerp(half3(0.86, 1.0, 0.9), half3(0.72, 0.26, 0.46), smoothstep(0.02, 0.22, age));
                    tone = lerp(tone, half3(0.1, 0.2, 0.42), smoothstep(0.25, 0.8, age));
                    half rim = saturate((glow - 0.12) * 2.0) * saturate(1.0 - shape);
                    half dim = lerp(0.36, 0.13, smoothstep(0.0, 0.35, age));
                    seen *= 1.0 - strong * (0.62 * shape * (0.7 + 0.5 * mottle.g) + 0.3 * trail + 0.42 * rim);
                    seen += tone * strong * dim * (limb * 1.15 + shape * (0.12 + 0.35 * mottle.g) + trail * 0.35);
                }
                return seen;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float2 centred = uv * 2.0 - 1.0;
                half out01 = saturate(dot(centred, centred) * 0.6);
                float t = _Time.y;
                float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;

                // ---- the picture itself
                float2 at = uv;
                if (_Swim > 0.001)
                {
                    float2 flow = FlowVectorLod(uv * float2(0.13 * aspect, 0.13) + float2(0.004, 0.007) * t).xy;
                    at += flow * (0.003 + 0.016 * out01) * _Swim;
                    at = 0.5 + (at - 0.5) * (1.0 - 0.012 * _Swim * (1.0 + sin(t * 1.3)));
                }
                half3 seen = Seen(at);
                if (_Tunnel > 0.001) at = 0.5 + (at - 0.5) * (1.0 - 0.016 * _Beat * _Tunnel);
                half split = max(max(_Double, _Swim * 0.6), _Tunnel * (0.4 + 0.5 * _Beat));
                if (split > 0.001)
                {
                    // Each wavelength a little further out: only where one isn't looking.
                    float2 pull = centred * (0.0015 + 0.007 * out01) * split;
                    half3 sum = 0, weight = 0;
                    [unroll] for (int k = 0; k < 5; k++)
                    {
                        half w = k / 4.0;
                        half3 c = SpectrumColor(w) + 0.05;
                        sum += Seen(at + pull * (w * 2.0 - 1.0)) * c;
                        weight += c;
                    }
                    seen = sum / weight;
                }
                if (_Double > 0.001)
                {
                    float2 drift = float2(sin(t * 0.71) + sin(t * 1.93) * 0.35, cos(t * 0.53) * 0.6) * 0.017 * _Double;
                    half3 left = Seen(at + drift), right = Seen(at - drift * 0.8);
                    seen = lerp(seen, (left + right) * 0.5, 0.52 * _Double);
                }

                // ---- vapour
                if (_Haze > 0.001)
                {
                    float raw;
                    float3 far = ScenePosition(uv, raw);
                    float3 to = far - _WorldSpaceCameraPos;
                    float reach = min(length(to), 6.0);
                    float3 dir = normalize(to);
                    half thick = 0;
                    float jitter = Hash2(i.positionCS.xy + frac(t) * 61.0);
                    [unroll] for (int s = 0; s < 6; s++)
                    {
                        float d = (s + jitter) / 6.0 * reach;
                        float3 p = _WorldSpaceCameraPos + dir * d;
                        thick += Vapour(p) * (0.55 + 0.3 * saturate(p.y - 1.2)) * smoothstep(0.15, 0.9, d);
                    }
                    thick *= reach / 6.0;
                    half veil = 1.0 - exp(-thick * _Haze * 1.15);
                    // What light there is comes from behind it: the picture, very blurred.
                    half3 behind = 0;
                    [unroll] for (int b = 0; b < 8; b++)
                    {
                        float angle = (b + jitter) * 0.7854, r = 0.03 + 0.1 * frac(b * 0.618 + jitter);
                        behind += Seen(saturate(uv + float2(cos(angle), sin(angle) * aspect) * r));
                    }
                    behind = min(behind / 8.0, 1.0);
                    half3 vapour = _HazeColor.rgb * (0.05 + 1.15 * Luma(behind)) + behind * 0.35;
                    seen = lerp(seen, vapour, min(veil, 0.8));
                }

                // ---- blood
                half pulse = pow(saturate(sin(t * 6.6) * 0.5 + 0.5), 6.0) + 0.6 * pow(saturate(sin(t * 6.6 - 1.15) * 0.5 + 0.5), 8.0);
                if (_Blood > 0.001)
                {
                    // Branching inwards from the rim.
                    float2 polar = float2(atan2(centred.y, centred.x) * 0.55, length(centred) * 0.42);
                    polar += DistortionVectorLod(polar, float4(0.9, 0.9, 0, 0), 0.4) * 0.035;
                    half vessel = SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, polar * float2(1.0, 0.8), 1).g;
                    half rim = smoothstep(1.25 - 0.55 * _Blood, 1.6 - 0.2 * _Blood, length(centred));
                    half shows = smoothstep(0.3, 0.75, vessel) * rim * _Blood;
                    seen = lerp(seen, seen * half3(0.75, 0.16, 0.13) + half3(0.09, 0.004, 0.003), shows * (0.55 + 0.35 * pulse));
                    seen = lerp(seen, seen * half3(1.0, 0.5, 0.46), rim * _Blood * (0.3 + 0.25 * pulse));
                }

                // ---- the tunnel
                if (_Tunnel > 0.001)
                {
                    half rim = smoothstep(0.3, 1.25, length(centred * float2(0.9, 1.0))) * _Tunnel;
                    half3 sum = seen;
                    float jump = Hash2(i.positionCS.xy);
                    [unroll] for (int r = 1; r < 8; r++) sum += Seen(at + (0.5 - at) * ((r - jump) / 7.0) * 0.2 * rim * (0.65 + 0.5 * _Beat));
                    seen = lerp(seen, sum / 8.0, saturate(rim * 3.0));
                    seen = lerp(seen, Luma(seen) * half3(0.96, 1.0, 0.74), rim * 0.8);
                    // Black veins from the rim, creeping in.
                    float2 polar = float2(atan2(centred.y, centred.x) * 0.55, length(centred) * 0.36);
                    polar += DistortionVectorLod(polar, float4(0.8, 0.8, 0, 0), 0.7) * 0.05;
                    half vessel = SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, polar * float2(1.0, 0.7) + 0.2, 1).g;
                    half reach = smoothstep(1.35 - 0.6 * _Tunnel, 1.6 - 0.35 * _Tunnel, length(centred) + 0.03 * _Beat);
                    seen = lerp(seen, half3(0.012, 0.006, 0.014), smoothstep(0.25, 0.7, vessel) * reach * 0.85);
                }

                // ---- what is burnt into them
                if (_BurnCount > 0.5) seen = Burnt(seen, uv, aspect);

                // ---- specks
                if (_Specks > 0.001)
                {
                    float beat = floor(t * 14.0);
                    float2 cell = uv * float2(aspect, 1.0) * 1.1 + float2(Hash1(beat), Hash1(beat + 7.7));
                    half4 hit = SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, cell, 0);
                    half lot = step(1.0 - 0.045 * _Specks, Hash2(floor(cell * 40.0) + beat));
                    seen += _SpeckColor.rgb * hit.a * lot * 1.6;
                }

                // ---- dark
                half2 ragged = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, centred * 0.21 + float2(0.01, -0.013) * t, 0).rg;
                half closing = length(centred * float2(0.85, 1.0)) * 1.1 + (ragged.r - 0.5) * 0.55 - (1.0 - _Dark) * 0.95 - 0.22 + pulse * 0.035 * _Blood;
                half da = saturate(closing * _Dark * 1.35);
                if (_Tunnel > 0.001)
                {
                    half shut = length(centred * float2(0.82, 1.0)) + (ragged.r - 0.5) * 0.34 - lerp(1.75, 0.72, _Tunnel) + 0.13 * _Beat * _Tunnel;
                    da = max(da, smoothstep(0.0, 0.62, shut) * 0.97);
                }
                seen *= (1.0 - da) * (1.0 - da * 0.35) * (1.0 - _Black);
                return half4(max(seen, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
