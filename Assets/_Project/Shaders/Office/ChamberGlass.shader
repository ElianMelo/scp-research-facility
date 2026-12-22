// The experiment room's window, seen from the control room far down the hall: thick frosted glass
// with whatever is going on inside glowing through it. It shows the security camera's own picture
// of the chamber, blurred past recognition, so a flash, a fire or a dead lamp in there is seen here
// at the same moment. When the subject comes up to the glass (ChamberWindow), its shape darkens it.
Shader "SCP/Office/ChamberGlass"
{
    Properties
    {
        _FeedTex ("Chamber camera", 2D) = "black" {}
        [NoScaleOffset] _MaskTex ("Film, runs, scratches, dust", 2D) = "gray" {}
        _Tint ("Glass tint", Color) = (0.85, 1, 0.9, 1)
        _Intensity ("Intensity", Range(0, 24)) = 13
        _Blur ("Blur", Range(0, 0.3)) = 0.09
        _Figure ("Shape at the glass (x, width, height, amount)", Vector) = (0.5, 0.16, 0.8, 0)
        _Aspect ("Width over height", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ChamberGlass"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_FeedTex); SAMPLER(sampler_LinearClamp_FeedTex);
            TEXTURE2D(_MaskTex); SAMPLER(sampler_MaskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FeedTex_ST;
                half4 _Tint;
                half _Intensity, _Blur, _Aspect;
                float4 _Figure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, i.uv * float2(1.1 * _Aspect, 1.1));
                // Frosted: each point of the glass gathers light from a wide patch of the room behind it.
                half3 glow = 0;
                const float golden = 2.39996;
                [unroll] for (int k = 0; k < 20; k++)
                {
                    float r = sqrt((k + 0.5) / 20.0), a = k * golden + mask.a * 0.8;
                    glow += SAMPLE_TEXTURE2D_LOD(_FeedTex, sampler_LinearClamp_FeedTex, i.uv + float2(cos(a), sin(a)) * r * _Blur, 0).rgb;
                }
                glow /= 20.0;
                glow = glow * glow * 1.6 + glow * 0.5;

                // Someone standing right behind it: head, neck and shoulders, soft at the edges.
                if (_Figure.w > 0.001)
                {
                    float2 p = float2((i.uv.x - _Figure.x) * _Aspect, i.uv.y);
                    float w = _Figure.y, top = _Figure.z;
                    float head = length((p - float2(0, top - w * 0.55)) * float2(1.0, 0.78)) - w * 0.42;
                    float2 q = abs(p - float2(0, (top - w * 1.25) * 0.5)) - float2(w * 0.72, (top - w * 1.25) * 0.5) + w * 0.3;
                    float body = length(max(q, 0)) + min(max(q.x, q.y), 0) - w * 0.3;
                    float neck = max(abs(p.x) - w * 0.2, abs(p.y - (top - w * 1.05)) - w * 0.25);
                    float d = min(min(head, body), neck);
                    half shape = smoothstep(0.045, -0.03, d + (mask.r - 0.5) * 0.03);
                    glow *= 1.0 - shape * _Figure.w * 0.94;
                }

                half dirt = 1.0 - saturate(mask.r * 0.35 + mask.g * 0.5 + mask.a * 0.2);
                half2 e = min(i.uv, 1.0 - i.uv);
                half vignette = smoothstep(0.0, 0.12, min(e.x * _Aspect, e.y)) * 0.8 + 0.2;
                return half4(glow * _Tint.rgb * _Intensity * dirt * vignette, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
