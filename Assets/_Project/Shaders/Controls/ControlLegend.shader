// The legend of a backlit key: letters of clear plastic moulded through the cap, with the key's own light
// under them. Inactive they are plain letters in their own colour; active the light comes through them,
// inside a dark seam, so that they can be read on a pale key as well as on a dark one; failing they go to ash and
// stutter. ControlGlow sets it, as it does SCP/Controls/Glow. The letters are TextMeshPro's (distance
// field), whose own properties keep the names it looks for.
Shader "SCP/Controls/Legend"
{
    Properties
    {
        _Glow ("Light", Color) = (1, 0.55, 0.15, 1)
        _Level ("Level (0.14 inactive, 1 active)", Float) = 0.14
        _Fail ("Failing", Range(0, 1)) = 0
        _Seed ("Seed", Float) = 0

        [Header(TextMeshPro)]
        [NoScaleOffset] _MainTex ("Font atlas", 2D) = "white" {}
        _TextureWidth ("Atlas width", Float) = 1024
        _TextureHeight ("Atlas height", Float) = 1024
        _GradientScale ("Gradient scale", Float) = 10
        _WeightNormal ("Weight normal", Float) = 0
        _WeightBold ("Weight bold", Float) = 0.75
        _FaceDilate ("Face dilate", Range(-1, 1)) = 0
        _OutlineWidth ("Seam", Range(0, 1)) = 0.55
        _OutlineSoftness ("Outline softness", Range(0, 1)) = 0
        _ScaleRatioA ("Scale ratio A", Float) = 1
        _ScaleX ("Scale X", Float) = 1
        _ScaleY ("Scale Y", Float) = 1
        _PerspectiveFilter ("Perspective correction", Range(0, 1)) = 0.875
        _Sharpness ("Sharpness", Range(-1, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Legend"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Glow;
                float _Level, _Fail, _Seed;
                float _TextureWidth, _TextureHeight, _GradientScale, _WeightNormal, _WeightBold, _FaceDilate, _OutlineWidth, _OutlineSoftness, _ScaleRatioA, _ScaleX, _ScaleY, _PerspectiveFilter, _Sharpness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                // Atlas, and in w the size of the letters, below zero for bold ones.
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 uv : TEXCOORD0;
                float2 positionOS : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                float weight = (lerp(_WeightNormal, _WeightBold, step(i.uv.w, 0.0)) * 0.25 + _FaceDilate) * _ScaleRatioA * 0.5;
                o.uv = float3(i.uv.xy, 0.5 - weight);
                o.positionOS = i.positionOS.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 texel = i.uv.xy * float2(_TextureWidth, _TextureHeight);
                float perPixel = sqrt(0.5 * (dot(ddx(texel), ddx(texel)) + dot(ddy(texel), ddy(texel))));
                float sharp = 1.5 * _GradientScale / max(perPixel, 1e-4);
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).a;
                float face = saturate((a - i.uv.z) * sharp + 0.5);
                float seam = saturate((a - i.uv.z + _OutlineWidth * _ScaleRatioA * 0.5) * sharp + 0.5);

                // Letters have to be read before anything else. Pale ones are lit through sooner than the plate under
                // the key; dark ones, on a pale cap, stay dark until it is all but on, because halfway up they would
                // be as bright as the cap and be lost in it.
                float ink = 1.0 - smoothstep(0.15, 0.3, dot(i.color.rgb, float3(0.3, 0.6, 0.1)));
                float level = max(_Level, 0.0), on = saturate((level - lerp(0.2, 0.66, ink)) / 0.16);
                // The lamp stands under the middle of the key.
                float lamp = lerp(1.0, 0.72, saturate(abs(i.positionOS.x) * 55.0));
                float3 body = i.color.rgb;
                float3 light = lerp(_Glow.rgb, float3(1, 1, 1), 0.22 * on) * pow(level, 0.6) * 2.4 * lamp * on;
                if (_Fail > 0.001)
                {
                    float2 cell = floor(i.positionCS.xy * 0.6);
                    float grain = frac(sin(dot(cell, float2(12.9898, 78.233)) + floor(_Time.y * 22.0) * 3.7 + _Seed) * 43758.5453);
                    light = lerp(light, float3(0.62, 0.66, 0.6) * level * lerp(0.15, 1.2, grain), _Fail);
                    body = lerp(body, float3(0.06, 0.06, 0.055), _Fail);
                    on = max(on, _Fail);
                }
                float3 colour = body * (1.0 - on) + light;
                float dark = seam * on * 0.94;
                float alpha = face + (1.0 - face) * dark;
                return half4(colour * face, alpha) * i.color.a;
            }
            ENDHLSL
        }
    }
}
