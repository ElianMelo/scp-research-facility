// An old CRT showing the control terminal: barrel curvature, scanlines, a rolling bar, grain,
// flicker, vignette and partial desaturation, plus a glitch that tears lines sideways when the
// subject is agitated (set _Glitch per renderer from TerminalScreen).
// The glass itself is a dark mirror: when something is behind the operator (MonitorReflection) the room
// is seen in it over the picture, from where the eye is, with their own head and shoulders in the way;
// when the picture drops out (_Power) there is nothing else in it.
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
        _Power ("Picture (0: the tube is dark)", Range(0, 1)) = 1
        _Mirror ("Reflection", Range(0, 1)) = 0
        _MirrorGain ("Reflection brightness", Float) = 1.25
        [NoScaleOffset] _MirrorTex ("The room behind the operator", 2D) = "black" {}
        _MirrorHead ("Where the operator's own face is on the glass", Vector) = (0, 0, 0, 0)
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
                half _Power, _Mirror, _MirrorGain;
                float4 _MirrorHead;
            CBUFFER_END

            TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex);
            float4x4 _MirrorView; // from the world to the reflection's picture, for all

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            /// The operator's own shape against the room: 1 where there is only them.
            half Self(float3 at)
            {
                // At arm's length in a mirror everything on it is half the size of what it shows.
                float2 q = (at.xy - _MirrorHead.xy) * 2.0;
                half head = 1.0 - smoothstep(0.92, 1.08, length(q / float2(0.083, 0.118) + float2(0, 0.1)));
                float slope = 0.19 + 0.1 * smoothstep(0.05, 0.24, abs(q.x));
                half body = smoothstep(slope + 0.012, slope - 0.012, q.y + slope * 2.0) * (1.0 - smoothstep(0.235, 0.25, abs(q.x)));
                half neck = (1.0 - smoothstep(0.052, 0.06, abs(q.x))) * step(q.y, 0.0) * step(-0.3, q.y);
                return saturate(max(head, max(body, neck)));
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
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

                col = max(col, 0) * _Tint.rgb * _Brightness * _Power;
                if (_Mirror > 0.001)
                {
                    // Drawn larger than life, about where the operator's own face is.
                    float3 on = _MirrorHead.xyz + (input.positionWS - _MirrorHead.xyz) / max(abs(_MirrorHead.w), 1.0);
                    float4 at = mul(_MirrorView, float4(on, 1));
                    float2 m = at.xy / at.w * 0.5 + 0.5;
                    // The faceplate is thick: a second, fainter image beside the first.
                    half3 room = SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, m).rgb * 0.8 + SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, m + float2(0.006, 0.004)).rgb * 0.2;
                    // Glass gives back little of it, and greener: the lit parts, out of a black that swallows the rest.
                    room = room * lerp(1.0, saturate(dot(room, half3(0.3, 0.5, 0.2)) * 5.0), 0.7) * half3(0.8, 1.0, 0.9) * _MirrorGain;
                    room /= 1.0 + max(room.r, max(room.g, room.b)) * 0.8;
                    // Below zero: somebody else stands for them in the glass.
                    room *= 1.0 - 0.96 * Self(on) * step(0.0, _MirrorHead.w);
                    // Only the dark parts of a bright picture let it be seen.
                    half bright = max(col.r, max(col.g, col.b));
                    col += room * _Mirror * lerp(1.0, saturate(1.0 - bright * 1.6) * 0.2, _Power) * smoothstep(1.0, 0.94, max(abs(c.x), abs(c.y)));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
