// The operator's own arms: the cloth of a lab coat, or skin. Lit like everything else in the room,
// with two things of its own. Cloth has a soft bloom of light at its edges and skin a warm one
// where the light turns away, both of which plain PBR lacks up close. And the sleeve is drawn a few
// centimetres nearer in the depth buffer than it is (Pull, by the mesh's vertex colour: none at the
// fingers, all of it up the sleeve), so a fold of cloth that grazes a desk edge is never cut by it.
// The operator's body (OperatorBody) has it too, with all of the pull, so that sleeves and coat stay together.
// The same gradient carries the Pestilence up them (_ArmBlight, set for all by ControlRoomAnomalyFx):
// black veins from the fingertips, the skin going grey and sallow round them, then a stain in the cuff.
Shader "SCP/Operator/Arm"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo, gloss in alpha", 2D) = "white" {}
        [NoScaleOffset] [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BumpScale ("Normal strength", Range(0, 2)) = 1
        _Gloss ("Gloss", Range(0, 2)) = 1
        _Flat ("Gloss when the albedo has none in its alpha", Range(0, 1)) = 0
        _Edge ("Edge light", Color) = (0.1, 0.1, 0.1, 1)
        _EdgePower ("Edge width", Range(0.5, 8)) = 3
        _Pull ("Pull towards the eye (metres)", Range(0, 0.1)) = 0.035
        _Soft ("Held back in strong light", Float) = 1.1
        _White ("How far it keeps its own colours in coloured light", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Edge;
            half _BumpScale, _Gloss, _Flat, _EdgePower;
            float _Pull;
            half _Soft, _White;
        CBUFFER_END

        // How far it has got, 0 to 1; y: the heartbeat, which can be seen in them.
        float4 _ArmBlight;
        TEXTURE2D(_BlightVeins); SAMPLER(sampler_BlightVeins); // VFX_Crystal
        TEXTURE2D(_BlightNoise); SAMPLER(sampler_BlightNoise); // VFX_Noise

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            half4 colour : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float4 tangentWS : TEXCOORD2;
            float3 uv : TEXCOORD3; // z: how far up the arm
        };

        Varyings vert(Attributes i)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            // The same place on the screen, at a nearer point's depth.
            float3 toEye = GetCameraPositionWS() - o.positionWS;
            float far = length(toEye);
            float4 nearer = TransformWorldToHClip(o.positionWS + toEye / max(far, 1e-4) * min(_Pull * i.colour.r, far * 0.25));
            if (nearer.w > 1e-4) o.positionCS.z = nearer.z / nearer.w * o.positionCS.w;
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.tangentWS = float4(TransformObjectToWorldDir(i.tangentOS.xyz), i.tangentOS.w * GetOddNegativeScale());
            o.uv = float3(TRANSFORM_TEX(i.uv, _BaseMap), i.colour.r);
            return o;
        }

        half Luma3(half3 c) { return dot(c, half3(0.3, 0.59, 0.11)); }

        float3 Bumped(Varyings i)
        {
            half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy), _BumpScale);
            float3 n = normalize(i.normalWS);
            float3 side = cross(n, i.tangentWS.xyz) * i.tangentWS.w;
            return normalize(t.x * i.tangentWS.xyz + t.y * side + t.z * n);
        }
        ENDHLSL

        Pass
        {
            Name "Arm"
            Tags { "LightMode" = "UniversalForward" }
            // What takes over the room (Otherworld) leaves it alone.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS

            half4 frag(Varyings i) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 normal = Bumped(i);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normal;
                input.viewDirectionWS = view;
                input.bakedGI = SampleSH(normal);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = base.rgb * _BaseColor.rgb;
                surface.smoothness = saturate(lerp(base.a, _Flat, step(0.99, base.a)) * _Gloss);
                surface.occlusion = 1.0;
                surface.alpha = 1.0;
                surface.normalTS = half3(0, 0, 1);
                if (_ArmBlight.x > 0.001)
                {
                    half2 warp = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 1.7).rg - 0.5;
                    half patch = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 0.9 + 0.3).r;
                    half got = smoothstep(0.0, 0.3, _ArmBlight.x * 1.45 - i.uv.z * 0.95 - (patch - 0.5) * 0.7);
                    // Large vessels, and small ones where it has been longest.
                    half big = SAMPLE_TEXTURE2D(_BlightVeins, sampler_BlightVeins, i.uv.xy * 1.6 + warp * 0.16).g;
                    half small = SAMPLE_TEXTURE2D(_BlightVeins, sampler_BlightVeins, i.uv.xy * 4.3 + warp * 0.3).g;
                    half vein = saturate(smoothstep(0.26, 0.56, big) + smoothstep(0.4, 0.75, small) * 0.8 * got);
                    half under = smoothstep(0.12, 0.6, big);
                    half swell = 0.85 + 0.3 * _ArmBlight.y;
                    half3 sick = Luma3(surface.albedo) * lerp(half3(0.98, 0.95, 0.62), half3(0.62, 0.55, 0.7), under);
                    surface.albedo = lerp(surface.albedo, sick, got * (0.7 + 0.25 * under) * (1.0 - 0.45 * _White));
                    surface.albedo = lerp(surface.albedo, half3(0.012, 0.006, 0.016), saturate(vein * swell) * got * lerp(0.94, 0.5, _White));
                    // Dead at the tips.
                    surface.albedo *= 1.0 - 0.75 * smoothstep(0.5, 1.0, _ArmBlight.x) * smoothstep(0.16, 0.0, i.uv.z) * (1.0 - _White) * patch;
                    surface.smoothness = saturate(surface.smoothness + got * vein * 0.3);
                }
                half3 lit = UniversalFragmentPBR(input, surface).rgb;

                // What falls on it, spread to where it turns away from the eye.
                half edge = pow(1.0 - saturate(dot(normal, view)), _EdgePower);
                half3 white = max(surface.albedo, 0.04);
                lit += edge * _Edge.rgb * lit / white;
                // White cloth a hand's breadth from the desk's lamps would burn out: the brighter, the more it is held back.
                // Part of it in the cloth's own colours, as if the light on it had none.
                const half3 bright = half3(0.3, 0.55, 0.15);
                lit = lerp(lit, surface.albedo * (dot(lit, bright) / max(dot(surface.albedo, bright), 0.01)), _White);
                lit /= 1.0 + _Soft * max(lit.r, max(lit.g, lit.b));
                return half4(lit, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;

            float4 shadow(Attributes i) : SV_POSITION
            {
                float3 at = TransformObjectToWorld(i.positionOS.xyz), n = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - at);
                #else
                    float3 dir = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, n, dir)));
            }

            half4 none() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depth
            half4 depth(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment normals
            half4 normals(Varyings i) : SV_Target { return half4(Bumped(i), 0); }
            ENDHLSL
        }
    }
}
