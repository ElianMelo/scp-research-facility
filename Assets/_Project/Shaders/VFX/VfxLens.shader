// What gets onto the CCTV camera's own glass: a quad in front of the lens, over everything else, but
// only ever round its edges, so that the experiment stays in clear view in the middle.
//   ice       frost ferns growing in from the rim.
//   mist      condensation, wiped by drops that have run through it.
//   drops     the agent, spattered and running.
//   hits      single pixels and short tracks burnt white by radiation going through the sensor.
Shader "SCP/VFX/Lens"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+80" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Lens"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "VfxCore.hlsl"

            half _Ice, _Mist, _Drops, _Hits;
            half4 _DropColor;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Ice + _Mist + _Drops + _Hits > 0.004 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;
                float2 at = uv * float2(aspect, 1.0);
                half2 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, at * 0.6 + 0.2).rg;
                float2 c = uv * 2.0 - 1.0;
                half out01 = max(abs(c.x), abs(c.y)) * 0.65 + length(c) * 0.3 + (n.r - 0.5) * 0.35;
                half3 behind = SampleSceneColor(uv * float2(1, 1));
                half light = 0.12 + Luma(min(behind, 1.0)) * 0.9;

                half3 colour = 0;
                half cover = 0;

                half fern = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, at * 0.62 + 0.1).r;
                half ice = smoothstep(1.22 - 0.42 * _Ice, 1.34 - 0.2 * _Ice, out01 + fern * 0.22) * smoothstep(0.02, 0.15, _Ice);
                ice = saturate(ice * (0.35 + fern * 1.1));
                colour = half3(0.72, 0.86, 1.0) * light * ice;
                cover = ice * 0.85;

                half2 run = Runs(at + 0.13, 0.09, 1.1, 0.05, 0.3);
                half mist = smoothstep(0.95 - 0.55 * _Mist, 1.45 - 0.55 * _Mist, out01 + (n.g - 0.5) * 0.3) * _Mist * 0.6 * (1.0 - saturate(run.x * 2.0));
                colour = lerp(colour, half3(0.72, 0.76, 0.74) * light, mist * (1.0 - cover));
                cover += mist * (1.0 - cover);

                if (_Drops > 0.004)
                {
                    // Clear in the middle, dark round the rim, a spark of light on the upper side.
                    float2 where = at * 1.25 + (n - 0.5) * 0.06 + float2(0.3, 0.05 * _Drops);
                    half blot = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, where).b;
                    half lean = blot - SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, where + float2(-0.006, 0.012)).b;
                    half high = max(smoothstep(0.55, 0.95, blot) * step(0.52, n.g), run.x);
                    half drop = smoothstep(0.1, 0.35, high) * smoothstep(1.08 - 0.4 * _Drops, 1.25 - 0.3 * _Drops, out01) * _Drops;
                    half rim = saturate(1.0 - abs(high - 0.3) / 0.3);
                    half spark = smoothstep(0.12, 0.35, lean);
                    colour = lerp(colour, _DropColor.rgb * light * (0.28 + 0.2 * high) + spark * light * 0.5, drop * 0.5);
                    cover += drop * (0.14 + 0.4 * rim + 0.3 * spark) * (1.0 - cover);
                }

                if (_Hits > 0.004)
                {
                    float beat = floor(_Time.y * 12.0);
                    float2 pixel = floor(uv * _ScaledScreenParams.xy);
                    half dot1 = step(1.0 - 0.0007 * _Hits, Hash2(pixel + beat * 7.3)) * (0.4 + 0.6 * Hash1(pixel.x));
                    // Tracks: one short scratch, at any angle, in a few of the cells the picture is cut into.
                    float2 cell = floor(pixel / 24.0), in01 = pixel - cell * 24.0 - 12.0;
                    float a = Hash2(cell + beat * 3.1) * 6.2832;
                    float2 dir = float2(cos(a), sin(a));
                    float reach = 3.0 + 8.0 * Hash2(cell + beat * 5.7);
                    half track = step(1.0 - 0.02 * _Hits, Hash2(cell + beat * 13.7)) * step(abs(dot(in01, float2(-dir.y, dir.x))), 0.6) * saturate(1.0 - abs(dot(in01, dir)) / reach);
                    colour += (track + dot1) * half3(0.8, 0.95, 0.9);
                }
                return half4(colour, saturate(cover));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
