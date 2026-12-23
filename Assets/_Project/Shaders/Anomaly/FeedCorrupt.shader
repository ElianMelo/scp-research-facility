// The CCTV feed on the terminal, as an anomaly gets into it: a UI material for the feed's RawImage.
//   _Snow    static snow over the picture (radiation hitting the sensor, interference), in clumps and
//            streaks that hang for a few frames.
//   _Tear    horizontal bands torn sideways, their colours pulled apart, a rolling bar, and blocks of
//            it dragged along a flow map as if the recording had lost its key frames.
//   _Ghost   a second, offset copy of the picture: the eye (or the camera) seeing double.
//   _Decay   the pocket dimension: the picture sags column by column and runs down, rots to brown and
//            is eaten through in holes with a burnt rim (opacity mask).
//   _Black   the feed going dark (lost sight).
Shader "SCP/Anomaly/FeedCorrupt"
{
    Properties
    {
        [PerRendererData] _MainTex ("Feed", 2D) = "black" {}
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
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
            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);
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
            half2 Noise(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).rg; }
            half3 Feed(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb; }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                // The feed is low-res at 12 fps: noise steps per feed frame and per feed pixel.
                float tick = floor(_Time.y * 12.0);

                // Tearing: bands thrown sideways, and a bar rolling up the picture.
                float band = floor(uv.y * 48.0);
                float torn = step(1.0 - _Tear * 0.5, Hash(float2(band, tick)));
                float thrown = torn * (Hash(float2(tick, band)) - 0.5) * 0.18 * _Tear;
                float roll = frac(_Time.y * 0.35);
                float bar = smoothstep(0.05, 0.0, abs(uv.y - roll));
                uv.x += thrown + bar * 0.03 * _Tear;

                // Blocks that have lost their frame go on moving the way they were.
                if (_Tear > 0.001)
                {
                    float2 block = floor(i.uv * float2(20.0, 15.0));
                    float held = floor(_Time.y * 1.7 + Hash(block) * 3.0);
                    float lost = step(1.0 - _Tear * 0.4, Hash(block + held * 3.7));
                    float2 way = SAMPLE_TEXTURE2D_LOD(_FlowTex, sampler_FlowTex, block / 20.0 + held * 0.13, 0).rg * 2.0 - 1.0;
                    uv += way * lost * frac(_Time.y * 1.7 + Hash(block) * 3.0) * 0.12 * _Tear;
                }

                // Decay: the picture sags and runs down, column by column.
                half run = 0;
                if (_Decay > 0.001)
                {
                    half2 column = Noise(float2(i.uv.x * 0.55, 0.37 + _Time.y * 0.006));
                    half fine = Noise(float2(i.uv.x * 2.1 + 0.3, 0.61)).g;
                    run = smoothstep(0.3, 0.8, column.r * 0.7 + fine * 0.3);
                    uv.y += (0.02 + run * 0.17) * _Decay * _Decay * (0.6 + 0.4 * (1.0 - i.uv.y));
                    uv.x += (Noise(i.uv * float2(0.7, 0.35) + float2(0, _Time.y * 0.03)).g - 0.5) * 0.045 * _Decay;
                }

                float pull = (abs(thrown) * 0.35 + 0.004 * _Tear + 0.006 * _Ghost + bar * 0.012 * _Tear);
                half3 col = half3(Feed(uv + float2(pull, 0)).r, Feed(uv).g, Feed(uv - float2(pull, 0)).b);
                if (_Decay > 0.001)
                {
                    // What was bright leaves a trail below it.
                    half3 trail = max(Feed(uv + float2(0, 0.03 * _Decay)), max(Feed(uv + float2(0, 0.07 * _Decay)), Feed(uv + float2(0, 0.12 * _Decay))) * 0.8);
                    col = lerp(col, max(col, trail), 0.65 * _Decay * (0.4 + 0.6 * run));
                }

                if (_Ghost > 0.001)
                {
                    float2 o = float2(sin(_Time.y * 0.9) * 0.05, cos(_Time.y * 0.6) * 0.02) * _Ghost;
                    col = lerp(col, max(col, Feed(uv + o)), 0.55 * _Ghost);
                }

                if (_Decay > 0.001)
                {
                    half luma = dot(col, half3(0.299, 0.587, 0.114));
                    half3 rot = luma * half3(0.62, 0.45, 0.28);
                    half2 eaten = Noise(i.uv * 0.9 + float2(0.0, 0.012) * _Time.y);
                    half left = eaten.g + (eaten.r - 0.5) * 0.4 + 0.42 - _Decay * 0.5;
                    half hole = smoothstep(0.42, 0.5, left);
                    half rim = saturate(1.0 - abs(left - 0.48) / 0.05);
                    col = lerp(col, rot, _Decay) * lerp(1.0, hole, 0.92) + half3(0.3, 0.12, 0.03) * rim * _Decay * 0.7;
                }

                float2 pixel = floor(i.uv * _MainTex_TexelSize.zw);
                half snow = Hash(pixel + tick * 17.31);
                // It comes in clumps, and in streaks along the lines.
                half clump = Noise(i.uv * float2(0.6, 0.9) + Hash(float2(tick, 3.0))).r;
                half streak = step(1.0 - _Snow * 0.6, Hash(float2(band, tick + 5.0)));
                half amount = _Snow * (0.2 + 0.45 * smoothstep(0.4, 0.75, clump) + 0.55 * streak);
                half dash = step(0.985 - 0.02 * _Snow, Hash(floor(pixel * float2(0.12, 1.0)) + tick * 5.1)) * _Snow;
                col = lerp(col, snow.xxx, saturate(amount)) + dash * 0.55;
                col += bar * _Tear * 0.12 * snow;
                col *= 1.0 - _Black;
                return half4(col, 1.0) * i.color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
