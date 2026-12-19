// Additive light particles: sparks, embers, ion motes, charge flares, dust caught in a beam.
// A hot core plus a soft halo (edge falloff), flicker from panning noise, a colour that cools
// over the particle's age, and an opacity mask that erodes the halo as it cools so embers break
// into specks before going out. Soft particles keep flares from cutting into walls.
// Use stretched billboards for anything fast: at the feed's 12 fps a fast dot reads as a dropped
// frame, a streak reads as speed.
//
// Particle vertex streams: Position, Color, UV, AgePercent, StableRandom.x (TEXCOORD0).
Shader "SCP/VFX/Glow"
{
    Properties
    {
        [HDR] _Color ("Hot colour", Color) = (4, 2.4, 1, 1)
        [HDR] _CoolColor ("Cool colour (end of life)", Color) = (1.2, 0.2, 0.05, 1)
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _CoreSize ("Core size", Range(0.01, 1)) = 0.25
        _HaloPower ("Halo falloff power", Range(0.5, 8)) = 2.5
        _HaloStrength ("Halo strength", Range(0, 2)) = 0.6
        _NoiseA ("Flicker noise (tiling xy, scroll zw)", Vector) = (0.3, 0.3, 0.9, 1.3)
        _Flicker ("Flicker", Range(0, 1)) = 0.4
        _ErodeOverLife ("Opacity mask over life", Range(0, 1)) = 0.6
        _SoftDistance ("Soft particle distance (m)", Float) = 0.15
        _NearFade ("Near camera fade (m)", Float) = 0.2
        _Intensity ("Intensity", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "GlowForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _CoolColor;
                float4 _NoiseA;
                half _CoreSize, _HaloPower, _HaloStrength, _Flicker, _ErodeOverLife;
                half _SoftDistance, _NearFade, _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.color = input.color;
                o.uvAgeSeed = input.uvAgeSeed;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvAgeSeed.xy;
                half age = i.uvAgeSeed.z;
                float seed = i.uvAgeSeed.w * 31.0;

                half r = length(uv * 2.0 - 1.0);
                half core = smoothstep(_CoreSize, 0.0, r);
                half halo = pow(saturate(1.0 - r), _HaloPower) * _HaloStrength;

                // Flicker: the same noise sampled at a per-particle point, scrolling in time.
                half n = NoiseLayer(float2(seed, seed * 0.61), _NoiseA, half4(1, 0, 0, 0), 0);
                half flicker = lerp(1.0, n * 2.0, _Flicker);

                // Opacity mask: the halo erodes into specks as the particle cools.
                half grain = NoiseLayer(uv * 0.6 + seed, float4(1, 1, 0, 0), half4(0, 0, 1, 0), 0);
                half mask = Erode(halo + core + grain * 0.35, age * _ErodeOverLife, 0.25);

                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float fragEye = i.screenPos.w;
                half soft = SoftParticleFade(SceneEyeDepth(screenUV), fragEye, _SoftDistance) * NearCameraFade(fragEye, _NearFade, 0.3);

                half3 col = lerp(_Color.rgb, _CoolColor.rgb, age) * i.color.rgb;
                half a = (core + halo) * mask * flicker * soft * i.color.a;
                return half4(col * a * _Intensity, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
