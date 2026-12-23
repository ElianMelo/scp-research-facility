// An old CRT showing the control terminal: barrel curvature, scanlines, a rolling bar, grain,
// flicker, vignette and partial desaturation, plus a glitch that tears lines sideways when the
// subject is agitated (set _Glitch per renderer from TerminalScreen).
Shader "SCP/CrtScreen"
{
    Properties
    {
        _BaseMap ("Screen", 2D) = "black" {}
        _Tint ("Tint", Color) = (0.86, 1, 0.9, 1)
        _Brightness ("Brightness", Float) = 1.35
        _Saturation ("Saturation", Range(0, 1)) = 0.55
        _Gamma ("Gamma (below 1 lifts dark tones)", Range(0.3, 1.5)) = 1
        _ScanlineCount ("Scanlines", Float) = 300
        _ScanlineStrength ("Scanline Strength", Range(0, 1)) = 0.3
        _Noise ("Grain", Range(0, 1)) = 0.03
        _Vignette ("Vignette", Range(0, 2)) = 0.55
        _Curvature ("Curvature", Range(0, 0.3)) = 0.035
        _Flicker ("Flicker", Range(0, 0.2)) = 0.025
        _RollSpeed ("Rolling Bar Speed", Float) = 0.12
        _Glitch ("Glitch", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "CrtUnlit"
            Tags { "LightMode" = "UniversalForward" }
            // What takes over the room (Otherworld) leaves it alone.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                half _Brightness;
                half _Saturation;
                half _Gamma;
                float _ScanlineCount;
                half _ScanlineStrength;
                half _Noise;
                half _Vignette;
                half _Curvature;
                half _Flicker;
                float _RollSpeed;
                half _Glitch;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;

                // Barrel curvature; outside the tube is black.
                float2 c = input.uv * 2.0 - 1.0;
                c *= 1.0 + dot(c, c) * _Curvature;
                float2 uv = c * 0.5 + 0.5;
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return half4(0, 0, 0, 1);

                // Glitch: some horizontal bands tear sideways, more of them as _Glitch rises.
                float band = floor(uv.y * 48.0);
                float tick = floor(t * 14.0);
                float tear = Hash(float2(band, tick));
                float torn = step(1.0 - _Glitch * 0.45, tear);
                uv.x += torn * (Hash(float2(tick, band)) - 0.5) * 0.12 * _Glitch;
                uv.x += sin(uv.y * 300.0 + t * 40.0) * 0.0015 * _Glitch;

                half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                // Chromatic split when glitching.
                col.r = lerp(col.r, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(0.004 * _Glitch, 0)).r, _Glitch);

                // Lift the camera feed's dark tones so the chamber reads; bright text barely moves.
                col = pow(max(col, 0.0), _Gamma);
                half luma = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(luma.xxx, col, _Saturation);

                // Scanlines and a slow rolling bright bar.
                half scan = 1.0 - _ScanlineStrength * (0.5 + 0.5 * sin(uv.y * _ScanlineCount * 3.14159));
                half roll = 1.0 + 0.06 * smoothstep(0.0, 0.08, 0.08 - abs(frac(uv.y - t * _RollSpeed) - 0.5));
                col *= scan * roll;

                // Grain and flicker.
                half grain = Hash(uv * 517.0 + frac(t * 13.7)) - 0.5;
                col += grain * (_Noise + _Glitch * 0.15);
                col *= 1.0 - _Flicker * Hash(float2(floor(t * 24.0), 3.1));

                // Vignette.
                half v = saturate(1.0 - dot(c * 0.62, c * 0.62) * _Vignette);
                col *= v;

                return half4(max(col, 0) * _Tint.rgb * _Brightness, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
