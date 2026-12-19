// A shell drawn over a subject or prop (a copy of its renderer with this material): frost on
// SCP-939 in the cold, scorching in the heat, corrosion spreading over SCP-106, absorbed
// radiation glowing in SCP-650.
//   curvature mask  coverage starts where the surface curves tightly (edges, claws, folds) and
//                   spreads to flat areas as _Amount rises, the way frost and corrosion take metal.
//   fresnel         adds the silhouette, so the effect reads at the feed's resolution.
//   panning noise   object-space triplanar noise crawling over the surface (no UVs needed).
//   opacity mask    coverage eroded at 1 - _Amount, with a hot band at the erosion front.
//   vertex offset   the shell inflates and bubbles along the normal as _Amount rises.
// Premultiplied alpha: the coverage is lit by the chamber's lights, the edge band and rim glow.
Shader "SCP/VFX/Surface"
{
    Properties
    {
        _Color ("Coverage colour", Color) = (0.8, 0.9, 1, 1)
        [HDR] _EdgeColor ("Erosion front glow", Color) = (0, 0, 0, 0)
        [HDR] _RimColor ("Rim glow", Color) = (0, 0, 0, 0)
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _PatternChannel ("Pattern channel (R fbm, B cells)", Vector) = (0, 0, 1, 0)
        _NoiseA ("Pattern noise (tiling x, scroll zw)", Vector) = (2.5, 0, 0, 0)
        _NoiseB ("Crawl noise (tiling x, scroll zw)", Vector) = (5, 0, 0.02, 0.05)
        _CurvatureScale ("Curvature radius (m)", Range(0.001, 0.5)) = 0.04
        _CurvatureWeight ("Curvature weight", Range(0, 2)) = 0.6
        _FresnelPower ("Fresnel power", Range(0.5, 8)) = 3
        _FresnelWeight ("Fresnel weight", Range(0, 2)) = 0.35
        _Softness ("Coverage softness", Range(0.01, 1)) = 0.15
        _EdgeWidth ("Front band width", Range(0.01, 0.5)) = 0.08
        _Inflate ("Inflate (m)", Range(0, 0.05)) = 0.006
        _Displace ("Bubble displacement (m)", Range(0, 0.1)) = 0.01
        _LightInfluence ("Light influence", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SurfaceForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _EdgeColor, _RimColor;
                half _Amount;
                half4 _PatternChannel;
                float4 _NoiseA, _NoiseB;
                half _CurvatureScale, _CurvatureWeight, _FresnelPower, _FresnelWeight;
                half _Softness, _EdgeWidth, _Inflate, _Displace, _LightInfluence;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;  // object space, in metres
                float3 normalOS : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 n = normalize(input.normalOS);
                // Models come in at any import scale (939 is 0.02 units scaled x90): measure the
                // pattern and the displacement in metres so every subject gets the same grain.
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = max(float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)), 1e-5);
                float3 metres = input.positionOS.xyz * scale;
                half bubble = TriplanarNoiseLod(metres, n, _NoiseB, half4(0, 0, 1, 0));
                float3 pos = input.positionOS.xyz + n * (_Inflate + bubble * _Displace * _Amount) / scale;
                VertexPositionInputs p = GetVertexPositionInputs(pos);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(n);
                o.positionOS = metres;
                o.normalOS = n;
                o.screenPos = ComputeScreenPos(p.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Amount <= 0.001) discard;
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half curvature = CurvatureMask(i.normalWS, i.positionWS, _CurvatureScale);
                half rim = Fresnel(i.normalWS, viewDir, _FresnelPower);

                half pattern = TriplanarNoise(i.positionOS, i.normalOS, _NoiseA, _PatternChannel);
                half crawl = TriplanarNoise(i.positionOS, i.normalOS, _NoiseB, half4(0, 0, 0, 1));
                half coverage = saturate(pattern * 0.65 + crawl * 0.25 + (curvature * _CurvatureWeight + rim * _FresnelWeight) * 0.45);

                half threshold = 1.0 - _Amount;
                half mask = Erode(coverage, threshold, _Softness);
                half front = ErodeEdge(coverage, threshold, _EdgeWidth);

                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                half3 light = min(VolumeLighting(i.positionWS, screenUV), 3.0);
                half alpha = mask * _Color.a;
                half3 lit = _Color.rgb * lerp(half3(1, 1, 1), light, _LightInfluence);
                half3 glow = _EdgeColor.rgb * front + _RimColor.rgb * rim * _Amount;
                return half4(lit * alpha + glow, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
