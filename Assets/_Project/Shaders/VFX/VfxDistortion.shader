// Refraction of the scene behind a particle: heat haze over the burner, the shimmer of sound waves
// from 049's speakers, the shock of a radiation burst. Reads the camera's opaque texture at an
// offset and splits that offset across wavelengths (spectral dispersion), so strong refraction
// fringes red to violet.
//
// Two offsets, blended by _Polar:
//   0  heat: flow-mapped noise, its vector panning upwards like rising air.
//   1  ring: a radial wave packet whose radius is the particle's age (polar distortion); several
//      crests give the interference rings of a sound wave or a shock front.
// Edge falloff, the particle's alpha and soft particles scale the offset, so the effect has no
// visible border. The offset shrinks with distance so it stays the same size in the world.
// Drawn before the smoke (Transparent-50): the opaque texture holds no transparents, so smoke
// drawn after it stays visible through the distortion.
//
// Particle vertex streams: Position, Color, UV, AgePercent, StableRandom.x (TEXCOORD0).
Shader "SCP/VFX/Distortion"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        _Strength ("Strength (screen UV at 1 m)", Range(0, 0.2)) = 0.03
        _Polar ("Mode: 0 heat, 1 ring", Range(0, 1)) = 0
        _NoiseA ("Heat noise (tiling xy, scroll zw)", Vector) = (1.2, 1.2, 0, -0.35)
        _FlowSpeed ("Heat flow cycles per second", Float) = 0.6
        _FlowStrength ("Heat flow strength", Range(0, 1)) = 0.35
        _RingFrequency ("Ring crests", Float) = 3
        _RingWidth ("Ring packet width", Range(0.02, 1)) = 0.18
        _EdgePower ("Edge falloff power", Range(0.2, 4)) = 1.2
        _Dispersion ("Spectral dispersion", Range(0, 2)) = 0.6
        [HDR] _Tint ("Crest tint", Color) = (0, 0, 0, 0)
        _SoftDistance ("Soft particle distance (m)", Float) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "DistortionForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength, _Polar;
                float4 _NoiseA;
                half _FlowSpeed, _FlowStrength, _RingFrequency, _RingWidth, _EdgePower, _Dispersion;
                half4 _Tint;
                half _SoftDistance;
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
                float seed = i.uvAgeSeed.w * 13.0;
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float fragEye = i.screenPos.w;

                // Heat: flow-mapped noise as a vector, rising.
                float3 flow = FlowVector(uv * 0.5 + seed * 0.1);
                float2 heatUV = uv * _NoiseA.xy + _NoiseA.zw * _Time.y + seed;
                float2 heat = FlowNoise(heatUV, flow.xy, flow.z, _FlowSpeed, _FlowStrength).rg * 2.0 - 1.0;

                // Ring: polar distortion, a wave packet travelling outwards with age.
                float2 c = uv * 2.0 - 1.0;
                half r = length(c);
                float2 dir = c / max(r, 1e-3);
                half d = r - age;
                half envelope = exp(-(d * d) / (_RingWidth * _RingWidth));
                half wave = sin(d * _RingFrequency * 6.2832 / max(_RingWidth * 2.0, 1e-3)) * envelope;
                float2 ring = dir * wave;

                half falloff = EdgeFalloffRadial(uv, 0, _EdgePower);
                half soft = SoftParticleFade(SceneEyeDepth(screenUV), fragEye, _SoftDistance);
                half amount = falloff * soft * i.color.a;

                float2 offset = lerp(heat, ring, _Polar) * amount * _Strength / max(fragEye, 0.5);
                half3 scene = SpectralSceneColor(screenUV, offset, _Dispersion);

                half crest = lerp(saturate(Luma(half3(heat * 0.5 + 0.5, 0))) * 0.5, abs(wave), _Polar);
                scene += _Tint.rgb * crest * amount * i.color.rgb;
                return half4(scene, saturate(amount * 3.0));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
