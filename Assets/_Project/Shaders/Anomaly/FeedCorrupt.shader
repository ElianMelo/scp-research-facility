// The CCTV feed on the terminal, as an anomaly gets into it: a UI material for the feed's RawImage.
//   _Snow    static snow over the picture (radiation hitting the sensor, interference).
//   _Tear    horizontal bands torn sideways, a rolling bar.
//   _Ghost   a second, offset copy of the picture: the eye (or the camera) seeing double.
//   _Decay   the pocket dimension: the picture rots to brown, smears downwards and darkens in blotches.
//   _Black   the feed going dark (lost sight).
Shader "SCP/Anomaly/FeedCorrupt"
{
    Properties
    {
        [PerRendererData] _MainTex ("Feed", 2D) = "black" {}
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Snow ("Snow", Range(0, 1)) = 0
        _Tear ("Tear", Range(0, 1)) = 0
        _Ghost ("Ghost", Range(0, 1)) = 0
        _Decay ("Decay", Range(0, 1)) = 0
        _Black ("Black", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            half4 _Color;
            float4 _MainTex_TexelSize;
            half _Snow, _Tear, _Ghost, _Decay, _Black;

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

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                // The feed is low-res at 12 fps: noise steps per feed frame and per feed pixel.
                float tick = floor(_Time.y * 12.0);

                // Tearing: bands thrown sideways, and a bar rolling up the picture.
                float band = floor(uv.y * 48.0);
                float torn = step(1.0 - _Tear * 0.5, Hash(float2(band, tick)));
                uv.x += torn * (Hash(float2(tick, band)) - 0.5) * 0.18 * _Tear;
                float roll = frac(_Time.y * 0.35);
                uv.x += smoothstep(0.04, 0.0, abs(uv.y - roll)) * 0.03 * _Tear;

                // Decay: the picture sags and smears downwards in slow waves.
                float sag = (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(uv.x * 0.6, _Time.y * 0.02)).r - 0.5);
                uv.y += sag * 0.05 * _Decay;
                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                if (_Decay > 0.001)
                {
                    half3 smear = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, 0.02 + 0.03 * _Decay)).rgb;
                    col = lerp(col, max(col, smear), 0.5 * _Decay);
                }

                if (_Ghost > 0.001)
                {
                    float2 o = float2(sin(_Time.y * 0.9) * 0.05, cos(_Time.y * 0.6) * 0.02) * _Ghost;
                    half3 ghost = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + o).rgb;
                    col = lerp(col, max(col, ghost), 0.55 * _Ghost);
                }

                if (_Decay > 0.001)
                {
                    half luma = dot(col, half3(0.299, 0.587, 0.114));
                    half3 rot = luma * half3(0.62, 0.45, 0.28);
                    half blotch = smoothstep(0.45, 0.75, SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * 1.3 + _Time.y * 0.01).g);
                    col = lerp(col, rot, _Decay) * (1.0 - blotch * 0.7 * _Decay);
                }

                float2 pixel = floor(i.uv * _MainTex_TexelSize.zw);
                half snow = Hash(pixel + tick * 17.31);
                col = lerp(col, snow.xxx, _Snow * (0.35 + 0.65 * step(1.0 - _Snow * 0.6, Hash(float2(band, tick + 5.0)))));
                col *= 1.0 - _Black;
                return half4(col, 1.0) * i.color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
