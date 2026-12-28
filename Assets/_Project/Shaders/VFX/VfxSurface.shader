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
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _PatternScale ("How fine that is", Float) = 1
        _PatternChannel ("Pattern (x fbm, y ferns, z veins, w rust)", Vector) = (0, 0, 1, 0)
        _Gloss ("Wet shine", Range(0, 2)) = 0
        _Runs ("Runs down it", Range(0, 1)) = 0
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
            // Nothing painted on the chamber (ChamberSurface) goes over the subject.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _EdgeColor, _RimColor;
                half _Amount;
                half4 _PatternChannel;
                float4 _NoiseA, _NoiseB;
                half _CurvatureScale, _CurvatureWeight, _FresnelPower, _FresnelWeight;
                float _PatternScale;
                half _Softness, _EdgeWidth, _Inflate, _Displace, _LightInfluence, _Gloss, _Runs;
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

            /// The pattern asked for, laid on from three sides, and how it slopes.
            half Pattern(float2 p, float lod)
            {
                half h = 0;
                p *= _PatternScale;
                lod += log2(max(_PatternScale, 0.01));
                if (_PatternChannel.x > 0.01) h += _PatternChannel.x * SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p * _NoiseA.x * 0.4, lod).r;
                if (_PatternChannel.y > 0.01) h += _PatternChannel.y * SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p * 1.7, lod).r;
                if (_PatternChannel.z > 0.01) h += _PatternChannel.z * SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p * 1.15, lod).g;
                if (_PatternChannel.w > 0.01) h += _PatternChannel.w * SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, p * 1.4, lod).r;
                return h;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Nothing on it yet: it is only there for the stencil.
                if (_Amount <= 0.003) return 0;
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 flat = normalize(i.normalWS);
                half curvature = CurvatureMask(flat, i.positionWS, _CurvatureScale);
                half rim = Fresnel(flat, viewDir, _FresnelPower);

                float3 w = pow(abs(i.normalOS), 4.0);
                w /= dot(w, 1.0);
                // As sharp as the pixel can show and no sharper: the feed is small, and fine lines crawl on it.
                float lod = max(0.0, log2(length(fwidth(i.positionOS)) * 512.0 * 1.4));
                const float e = 0.012;
                half3 at = half3(Pattern(i.positionOS.zy, lod), Pattern(i.positionOS.xz, lod), Pattern(i.positionOS.xy, lod));
                half pattern = dot(at, w);
                half3 beside = half3(Pattern(i.positionOS.zy + e, lod), Pattern(i.positionOS.xz + e, lod), Pattern(i.positionOS.xy + e, lod));
                half slope = dot(beside, w) - pattern;
                half crawl = TriplanarNoise(i.positionOS, i.normalOS, _NoiseB, half4(0, 0, 0, 1));
                half broad = TriplanarNoise(i.positionOS, i.normalOS, float4(0.8, 0, 0, 0), half4(1, 0, 0, 0));
                half coverage = saturate(pattern * 0.55 + broad * 0.3 + crawl * 0.12 + (curvature * _CurvatureWeight + rim * _FresnelWeight) * 0.4);

                half threshold = 1.0 - _Amount;
                half mask = Erode(coverage, threshold, _Softness);
                half front = ErodeEdge(coverage, threshold, _EdgeWidth);

                // Liquid finds its way down it.
                half runs = 0;
                if (_Runs > 0.01)
                {
                    float round = atan2(i.normalOS.x, i.normalOS.z) * 0.12 + dot(i.positionWS.xz, float2(0.7, 0.7));
                    runs = Runs(float2(round, i.positionWS.y), 0.06, 0.8, 0.07, 0.4).x * _Runs * smoothstep(0.05, 0.4, _Amount);
                    mask = max(mask, runs);
                }

                half3 n = normalize(flat + (i.normalWS.zxy * slope + flat * 0.0) * 2.2 + (runs > 0.01 ? viewDir * runs * 0.3 : 0));
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                half3 light = SampleSH(n);
                half3 shine = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    half3 reach = l.color * l.distanceAttenuation * OnLayer(l);
                    light += reach * (saturate(dot(n, l.direction)) * 0.85 + 0.08);
                    shine += reach * step(0, dot(flat, l.direction)) * pow(saturate(dot(n, normalize(l.direction + viewDir))), 38.0);
                LIGHT_LOOP_END
            #endif
                light = Roll(light, 1.6);
                half alpha = mask * _Color.a;
                half3 lit = _Color.rgb * (0.72 + pattern * 0.55) * lerp(half3(1, 1, 1), light, _LightInfluence);
                half3 glow = _EdgeColor.rgb * front + _RimColor.rgb * rim * _Amount + Roll(shine, 1.0) * _Gloss * mask;
                return half4(lit * alpha + glow, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
