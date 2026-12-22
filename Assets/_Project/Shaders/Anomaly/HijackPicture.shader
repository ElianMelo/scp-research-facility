// The hijacked picture that covers the whole screen when a subject takes the cameras (HijackFeed):
// a clean, high-resolution image with crushed blacks, so the subject stands in nothing at all.
// Unlike FeedCorrupt it is not a 320x240 feed: its grain and lines follow the screen's own pixels.
//   _Level   the picture's exposure (0 is black).
//   _Break   how badly it breaks up: torn bands, colour split and snow, for cuts and hits.
Shader "SCP/Anomaly/HijackPicture"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "black" {}
        _Color ("Tint", Color) = (0.93, 1, 0.98, 1)
        _Level ("Level", Range(0, 2)) = 1
        _Break ("Break-up", Range(0, 1)) = 0
        _Crush ("Black Crush", Range(0, 0.2)) = 0.012
        _Contrast ("Contrast", Range(0.5, 2)) = 1.15
        _Saturation ("Saturation", Range(0, 1)) = 0.5
        _Grain ("Grain", Range(0, 0.3)) = 0.05
        _Vignette ("Vignette", Range(0, 2)) = 0.85
        _Split ("Colour Split", Range(0, 0.01)) = 0.0009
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
            half4 _Color;
            half _Level, _Break, _Crush, _Contrast, _Saturation, _Grain, _Vignette;
            float _Split;

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float tick = floor(_Time.y * 24.0);

                // Torn: whole bands thrown sideways, thick and thin.
                float band = floor(uv.y * 18.0 + Hash(float2(tick, 1.7)) * 9.0);
                float thin = floor(uv.y * 130.0);
                float torn = step(1.0 - _Break * 0.55, Hash(float2(band, tick)));
                float hair = step(1.0 - _Break * 0.25, Hash(float2(thin, tick + 3.0)));
                uv.x += torn * (Hash(float2(tick, band)) - 0.5) * 0.22 * _Break;
                uv.x += hair * (Hash(float2(tick, thin)) - 0.5) * 0.08 * _Break;
                // The tape never quite holds still.
                uv.x += (Hash(float2(thin, tick)) - 0.5) * 0.0006;

                float split = _Split + 0.012 * _Break * torn;
                half3 col;
                col.r = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(split, 0)).r;
                col.g = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).g;
                col.b = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(split, 0)).b;
                if (uv.x < 0.0 || uv.x > 1.0) col = 0;

                // Crushed blacks, hard contrast, most of the colour gone.
                col = max(col * _Level - _Crush, 0.0);
                half luma = dot(col, half3(0.299, 0.587, 0.114));
                col = lerp(luma.xxx, col, _Saturation);
                col = pow(max(col, 1e-5), _Contrast);
                col = col / (1.0 + max(luma - 0.55, 0.0));

                float2 c = i.uv * 2.0 - 1.0;
                col *= saturate(1.0 - dot(c * 0.7, c * 0.7) * _Vignette);

                // Grain, thinner in the black than on it, and snow as the picture breaks.
                float2 pixel = floor(i.positionCS.xy / 1.5);
                half grain = Hash(pixel * 0.731 + frac(tick * 0.137) * 91.0) - 0.5;
                col += grain * _Grain * (0.12 + sqrt(saturate(luma)));
                // Tape dropouts: thin broken streaks, a few lines at a time.
                float row = floor(i.uv.y * 260.0);
                half streak = step(1.0 - _Break * 0.14, Hash(float2(row, tick + 7.0)));
                streak *= step(0.55, Hash(float2(floor(i.uv.x * 11.0 + Hash(float2(row, 2.0)) * 7.0), row + tick)));
                half snow = Hash(floor(i.positionCS.xy / 2.0) * 0.317 + frac(tick * 0.311) * 57.0);
                col += streak * snow * 0.35 + (snow - 0.4) * 0.03 * _Break;
                col *= 1.0 - 0.1 * step(0.5, frac(i.positionCS.y / 4.0));

                return half4(max(col, 0.0) * i.color.rgb, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
