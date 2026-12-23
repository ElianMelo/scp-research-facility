// The oscilloscope of the phonetic room's SAFE WAVE (SafeWaveStation). At rest, the noise of the band, which
// thins into a carrier as the needle comes on to one. While TRANSMIT is pulled, the two waves against each
// other: it drifts the way the knob has to go; stands still but not flat; lies down flat when
// they cancel. On one of the subject's own waves it opens like a mouth.
Shader "SCP/Stations/Scope"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Signs ("Drifts, stands, speaks", Vector) = (0, 0, 0, 0)
        _Carrier ("On the safe wave, on one of its own, the needle, awake", Vector) = (0, 0, 0.5, 0)
        _Shown ("Testing", Float) = 0
        _Drift ("Drift", Float) = 0
        _Speech ("Speech", Float) = 0
        _Gone ("Cleared", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Station.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Signs, _Carrier;
                float _Shown, _Drift, _Speech, _Gone;
            CBUFFER_END

            float Grain(float x, float frame) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(x, frame * 0.137), 0).a - 0.5; }

            float Trace(float x)
            {
                float t = _Time.y, frame = floor(t * 24.0);
                float on = max(_Carrier.x, _Carrier.y), awake = _Carrier.w;
                float noise = Grain(x * 1.1 + frame * 0.31, frame) * 1.5 + Grain(x * 2.6, frame + 3.0) * 0.6;
                float carrier = sin(x * 12.0 + t * 2.2) * (0.26 + 0.1 * sin(t * 1.3));
                // One of its own is not a clean wave.
                carrier *= 1.0 + _Carrier.y * (0.7 * sin(x * 3.0 - t * 9.0) * _Speech - 0.25);
                float rest = lerp(0.02 * sin(x * 9.0 + t), noise * lerp(0.55, 0.05, on) + carrier * on, awake);
                float test = _Signs.x * 0.46 * sin(x * 9.5 + _Drift * 5.5) + _Signs.y * (0.3 * sin(x * 9.5 + 0.9) + 0.09 * sin(x * 19.0 + 0.4)) + Grain(x * 3.0, frame) * 0.025;
                return lerp(rest, test, saturate(_Shown * 1.4)) * (1.0 - _Gone);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.at;
                float r = length(p);
                clip(1.0 - r);
                // The curve of the tube.
                float2 q = Look(i, 0.012) * (0.92 + 0.1 * r * r);
                float t = _Time.y;
                half3 phosphor = lerp(half3(0.16, 1.0, 0.36), half3(0.75, 1.0, 0.6), _Signs.z * 0.6);

                half2 rule = abs(frac(q * 4.0 + 0.5) - 0.5);
                half grid = smoothstep(0.02, 0.0, min(rule.x, rule.y)) * 0.5 + smoothstep(0.012, 0.0, min(abs(q.x), abs(q.y)));
                half3 col = half3(0.004, 0.016, 0.009) + half3(0.02, 0.07, 0.035) * grid * 0.7 + half3(0.006, 0.03, 0.014) * (1.0 - r);

                // The beam, brightest where it has just been.
                float sweep = frac(t * 1.6 - (q.x * 0.5 + 0.5));
                half beam = 0.6 + 0.7 * exp(-sweep * 4.0);
                float y = Trace(q.x), slope = (Trace(q.x + 0.012) - Trace(q.x - 0.012)) / 0.024;
                float d = abs(q.y - y) / sqrt(1.0 + slope * slope);
                half mouth = _Signs.z * saturate(_Shown * 1.4);
                if (mouth > 0.01)
                {
                    // Two lips, and something between them.
                    float open = saturate(1.0 - q.x * q.x * 1.35), wide = 0.05 + _Speech * 0.52;
                    float lip = pow(open, 0.65) * wide * (0.82 + 0.3 * SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(q.x * 0.35, t * 0.35)).r);
                    float upper = lip * (0.85 - 0.22 * exp(-q.x * q.x * 30.0)), lower = -lip * 1.05;
                    float lips = min(abs(q.y - upper), abs(q.y - lower)) + step(1.0, abs(q.x) * 1.16);
                    float inside = step(lower, q.y) * step(q.y, upper);
                    float tooth = abs(frac(q.x * 6.5) - 0.5) * 2.0;
                    half teeth = inside * smoothstep(0.0, 0.5, tooth) * smoothstep(0.13, 0.06, min(upper - q.y, q.y - lower) + 0.03 * tooth) * smoothstep(0.12, 0.3, wide);
                    d = lerp(d, lips, mouth);
                    col += phosphor * mouth * teeth * 0.8;
                }
                half on = max(max(_Carrier.w * 0.9, _Shown), 0.35);
                half3 light = phosphor * (exp(-d * 85.0) * 1.7 + exp(-d * 16.0) * 0.3 + exp(-d * 4.5) * 0.05);
                col += light * beam * on;
                col += half3(0.8, 1.0, 0.85) * exp(-d * 170.0) * 0.6 * on;
                col += half3(0.1, 0.6, 0.25) * _Gone * (0.25 + 0.2 * sin(q.y * 6.0 - t * 8.0)) * (1.0 - r);

                col *= 0.93 + 0.07 * sin(i.positionCS.y * 2.1);
                col *= smoothstep(1.0, 0.86, r);
                col += Glint(p) * half3(1.0, 0.86, 0.68);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
