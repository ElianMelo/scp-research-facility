// Particle volume: mist, steam, cryo fog, chemical gas, dust. A stack of the VfxCore techniques:
// UV-distorted, flow-mapped noise times a second panning layer gives the density; a radial edge
// falloff bent by the same distortion gives a billowing silhouette; the particle's alpha erodes
// that shape (alpha erosion) instead of fading it; soft particles and a depth gradient thin it
// where it meets the floor and walls; the chamber's lights colour it (volume lighting).
//
// Particle vertex streams (set by ChamberVfxBuilder): Position, Color, UV, AgePercent, StableRandom.x
// packed as TEXCOORD0 = (u, v, age, random).
Shader "SCP/VFX/Smoke"
{
    Properties
    {
        [HDR] _Color ("Thick colour", Color) = (1, 1, 1, 1)
        _EdgeColor ("Thin colour (depth gradient)", Color) = (0.8, 0.85, 0.9, 1)
        _ShadowColor ("Core self-shadow", Color) = (0.4, 0.42, 0.46, 1)
        [HDR] _Emission ("Emission", Color) = (0, 0, 0, 0)
        [NoScaleOffset] _NoiseTex ("Noise (R,G fbm  B cells  A wisps)", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map (RG flow  B phase)", 2D) = "gray" {}
        _NoiseA ("Flow noise (tiling xy)", Vector) = (0.9, 0.9, 0, 0)
        _NoiseB ("Panning noise (tiling xy, scroll zw)", Vector) = (1.7, 1.7, 0.03, -0.06)
        _PanChannel ("Panning noise channel (G soft fbm, A ridged wisps)", Vector) = (0, 1, 0, 0)
        _DistortNoise ("Distortion noise (tiling xy, scroll zw)", Vector) = (0.6, 0.6, 0.02, 0.04)
        _Distort ("UV distortion", Range(0, 0.5)) = 0.14
        _FlowTiling ("Flow map tiling", Float) = 0.45
        _FlowStrength ("Flow strength", Range(0, 1)) = 0.3
        _FlowSpeed ("Flow cycles per second", Float) = 0.12
        _EdgeBend ("Edge falloff bend", Range(0, 1)) = 0.35
        _EdgePower ("Edge falloff power", Range(0.2, 4)) = 1.1
        _Density ("Density", Range(0, 4)) = 1.6
        _ErosionMix ("Opacity mask: 0 fade, 1 alpha erosion", Range(0, 1)) = 0.7
        _ErosionSoft ("Erosion softness", Range(0.01, 1)) = 0.35
        _SoftDistance ("Soft particle distance (m)", Float) = 0.5
        _NearFade ("Near camera fade (m)", Float) = 0.25
        _DepthRange ("Depth gradient range (m)", Float) = 1.5
        _DepthGradient ("Depth gradient strength", Range(0, 1)) = 0.55
        _LightInfluence ("Light influence", Range(0, 2)) = 1
        _SelfShadow ("Self shadow", Range(0, 1)) = 0.45
        _Round ("Roundness of a puff", Range(0, 2)) = 0.9
        _Through ("Light through it", Range(0, 2)) = 0.8
        _Sheen ("Oil film colours", Range(0, 2)) = 0
        _Limit ("Brightest it gets", Range(0.3, 4)) = 1.4
        _Additive ("Blend: 0 alpha, 1 additive", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "SmokeForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _EdgeColor, _ShadowColor, _Emission;
                float4 _NoiseA, _NoiseB, _DistortNoise;
                half4 _PanChannel;
                half _Distort, _FlowTiling, _FlowStrength, _FlowSpeed;
                half _EdgeBend, _EdgePower, _Density, _ErosionMix, _ErosionSoft;
                half _SoftDistance, _NearFade, _DepthRange, _DepthGradient;
                half _LightInfluence, _SelfShadow, _Additive;
                half _Round, _Through, _Sheen, _Limit;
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
                float3 positionWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.color = input.color;
                o.uvAgeSeed = input.uvAgeSeed;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvAgeSeed.xy;
                float seed = i.uvAgeSeed.w * 17.0;
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float fragEye = i.screenPos.w;

                // UV distortion bends both the noise and the silhouette.
                float2 bend = DistortionVector(uv, _DistortNoise, seed);
                float2 nuv = uv + bend * _Distort;

                // Flow-mapped noise times a panning layer: the density.
                float3 flow = FlowVector(uv * _FlowTiling + seed * 0.13);
                half flowNoise = FlowNoise(nuv * _NoiseA.xy + seed, flow.xy, flow.z, _FlowSpeed, _FlowStrength).r;
                half pan = NoiseLayer(nuv, _NoiseB, _PanChannel, seed);
                half density = saturate(flowNoise * (0.6 + pan * 0.8));

                half falloff = EdgeFalloffRadial(uv, bend * _EdgeBend, _EdgePower);
                // Never a hard rim, however dense it is.
                falloff *= smoothstep(1.0, 0.62, length(uv * 2.0 - 1.0));
                half shape = saturate(density * falloff * _Density);

                // Opacity mask: the particle's alpha is the erosion threshold.
                half eroded = Erode(shape, 1.0 - i.color.a, _ErosionSoft) * saturate(shape * 1.6);
                half alpha = lerp(shape * i.color.a, eroded, _ErosionMix);

                float sceneEye = SceneEyeDepth(screenUV);
                alpha *= SoftParticleFade(sceneEye, fragEye, _SoftDistance) * NearCameraFade(fragEye, _NearFade, 0.4);
                half thick = DepthGradient(sceneEye, fragEye, _DepthRange);
                alpha *= lerp(1.0 - _DepthGradient, 1.0, thick);

                half3 albedo = i.color.rgb * lerp(_EdgeColor.rgb, _Color.rgb, thick);
                half3 shade = lerp(half3(1, 1, 1), _ShadowColor.rgb, shape * _SelfShadow);
                // Lit as a round thing with its own dents, and shining through where it is thin.
                half3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 normal = PuffNormal(uv, bend + (density - 0.5) * (uv * 2.0 - 1.0), 0.55 * _Round);
                normal = normalize(lerp(viewDir, normal, saturate(_Round)));
                half3 light = Roll(PuffLighting(i.positionWS, screenUV, normal, viewDir, (1.0 - shape) * _Through), _Limit);
                half3 rgb = albedo * shade * lerp(half3(1, 1, 1), light, _LightInfluence) + _Emission.rgb * shape;
                if (_Sheen > 0.001)
                {
                    half3 film = ThinFilm(density * 1.3 + flow.z * 0.6 + uv.y * 0.3, saturate(dot(normal, viewDir)));
                    rgb += film * film * light * _Sheen * shape * 0.6;
                }

                alpha = saturate(alpha);
                return half4(rgb * alpha, alpha * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
