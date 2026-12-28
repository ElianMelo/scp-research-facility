// The operator's own arms: the cloth of a lab coat, or skin. Lit like everything else in the room,
// with two things of its own. Cloth has a soft bloom of light at its edges and skin a warm one
// where the light turns away, both of which plain PBR lacks up close. And the sleeve is drawn a few
// centimetres nearer in the depth buffer than it is (Pull, by the mesh's vertex colour: none at the
// fingers, all of it up the sleeve), so a fold of cloth that grazes a desk edge is never cut by it.
// The operator's body (OperatorBody) has it too, with all of the pull, so that sleeves and coat stay together.
// The same gradient carries the Pestilence up them (_ArmBlight, set for all by ControlRoomAnomalyFx):
// black veins from the fingertips, the skin going grey and sallow round them, then a stain in the cuff.
// And what an ending does to them (Ending): _ArmFrost, x how much rime there is on them and y how far up it has thawed again;
// _ArmBurn, red, then blistered, then dark and peeling; _ArmLit, a light so strong that it comes through the flesh.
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
        float _ArmStain, _ArmTorn, _ArmBurn, _ArmLit;
        float4 _ArmFrost;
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
                // How far from the hand it is, in lengths of the sleeve: the cloth is laid out from the shoulder to the hem.
                half upArm = _White > 0.1 ? 0.10 + saturate(0.90 - i.uv.y) : 0.0, soaked = 0.0;
                // Something wet that isn't theirs, or is: from the hand up, in runs, darker where it has soaked in.
                if (_ArmStain > 0.001)
                {
                    half n = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 1.3 + 0.17).r, fine = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 5.1).g;
                    half runs = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * half2(4.0, 0.6) + 0.41).r;
                    half reach = _ArmStain * 0.62 - upArm * 1.25 - (n - 0.5) * (_White > 0.1 ? 1.5 : 0.55) - (runs - 0.5) * 1.3 * saturate(upArm * 5.0) + (fine - 0.5) * 0.16 - (_White > 0.1 ? 0.10 : 0.0);
                    soaked = smoothstep(0.0, 0.08, reach);
                    half rim = soaked * (1.0 - smoothstep(0.05, 0.24, reach));
                    // Thin enough in places for the skin to be seen in it.
                    half thin = smoothstep(0.52, 0.72, fine) * (1.0 - _White);
                    half3 wet = lerp(half3(0.150, 0.008, 0.006), half3(0.055, 0.004, 0.003), saturate(n * 1.5 - 0.25)) * (1.0 - 0.30 * rim) * (_White > 0.1 ? half3(0.42, 0.55, 0.50) : 1.0);
                    surface.albedo = lerp(surface.albedo, wet + surface.albedo * half3(0.30, 0.05, 0.04) * thin, soaked * 0.96);
                    surface.smoothness = lerp(surface.smoothness, lerp(0.70, 0.34, saturate(_White * 2.0)), soaked * 0.85);
                }
                // Claws have been through the sleeve: three slits across it, dark inside, and what is under them wet.
                if (_ArmTorn > 0.001 && _White > 0.1)
                {
                    half rough = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 6.3).g - 0.5, slow = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 1.1).r - 0.5;
                    for (int k = 0; k < 3; k++)
                    {
                        half ends = saturate(1.35 - abs(frac(i.uv.x * 2.0 + k * 0.07) - 0.5) * 3.0);
                        half gap = abs(upArm - 0.24 - k * 0.075 - 0.10 * (frac(i.uv.x * 2.0) - 0.5) - slow * 0.05 - rough * 0.016) - 0.017 * _ArmTorn * ends;
                        half open = smoothstep(0.003, -0.003, gap) * step(0.02, ends), wetter = smoothstep(0.060, 0.0, gap + rough * 0.05) * saturate(ends * 2.0);
                        surface.albedo = lerp(surface.albedo, half3(0.050, 0.003, 0.002), wetter * 0.90 * _ArmTorn);
                        surface.albedo = lerp(surface.albedo, lerp(half3(0.012, 0.001, 0.001), half3(0.11, 0.006, 0.005), smoothstep(-0.006, -0.016, gap) * saturate(rough * 3.0 + 0.5)), open);
                        surface.smoothness = lerp(surface.smoothness, 0.25, max(open, wetter));
                        soaked = max(soaked, max(open, wetter));
                    }
                }
                half cloth = step(0.1, _White);
                // Radiation: a sunburn that goes on by itself. Red in patches, then blisters that stand up, then it is dead and comes off.
                if (_ArmBurn > 0.001)
                {
                    half wide = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 1.1 + 0.23).r, fine = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 4.7).g;
                    float2 e = float2(0.0035, 0);
                    #define BLISTER(q) max(SAMPLE_TEXTURE2D(_BlightVeins, sampler_BlightVeins, (q) * 5.2 + 0.11).b * 0.85, SAMPLE_TEXTURE2D(_BlightVeins, sampler_BlightVeins, (q).yx * 9.4 + 0.37).b * 0.6)
                    half high = BLISTER(i.uv.xy);
                    half2 slope = half2(BLISTER(i.uv.xy + e.xy) - high, BLISTER(i.uv.xy + e.yx) - high);
                    // The fingers first: they were nearest to it.
                    half got = saturate(_ArmBurn * 1.7 - i.uv.z * 0.55 - (wide - 0.5) * 0.9);
                    half red = smoothstep(0.02, 0.45, got) * (1.0 - cloth);
                    surface.albedo = lerp(surface.albedo, surface.albedo * half3(1.05, 0.40, 0.34) + half3(0.030, 0.0, 0.0), red * 0.85);
                    // Here and there, as they come: never all over it.
                    half stands = smoothstep(0.45, 0.95, got) * smoothstep(0.25, 0.60, high) * smoothstep(0.44, 0.60, fine * 0.6 + wide * 0.5) * (1.0 - cloth);
                    surface.albedo = lerp(surface.albedo, half3(0.40, 0.15, 0.09), stands * 0.62);
                    surface.smoothness = lerp(surface.smoothness, 0.72, stands);
                    float3 side = cross(input.normalWS, i.tangentWS.xyz);
                    input.normalWS = normal = normalize(input.normalWS - (i.tangentWS.xyz * slope.x + side * slope.y) * 1.7 * stands);
                    // What was skin there: black at the edges, raw and wet under it.
                    half dead = smoothstep(1.02, 1.45, got + (fine - 0.5) * 0.35) * (1.0 - cloth), crack = smoothstep(0.30, 0.62, SAMPLE_TEXTURE2D(_BlightVeins, sampler_BlightVeins, i.uv.xy * 2.1).g);
                    half open = dead * smoothstep(0.42, 0.62, wide + (fine - 0.5) * 0.5);
                    surface.albedo = lerp(surface.albedo, half3(0.050, 0.020, 0.014), dead * 0.86);
                    surface.albedo = lerp(surface.albedo, half3(0.200, 0.014, 0.010), saturate(open + crack * dead));
                    surface.smoothness = lerp(surface.smoothness, 0.62, saturate(open + crack * dead));
                    // The cuff has browned like paper in an oven.
                    half brown = saturate(_ArmBurn * 1.3 - 0.25 - upArm * 2.4 - (wide - 0.5) * 0.8) * cloth;
                    surface.albedo = lerp(surface.albedo, surface.albedo * half3(0.62, 0.42, 0.24), brown);
                }
                // Cold: the blood leaves the skin, blue at the tips; then rime, first on whatever stands up.
                if (_ArmFrost.x > 0.001)
                {
                    half fern = SAMPLE_TEXTURE2D(_BlightVeins, sampler_BlightVeins, i.uv.xy * lerp(2.7, 1.8, cloth)).r, fine = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 6.1).g, wide = SAMPLE_TEXTURE2D(_BlightNoise, sampler_BlightNoise, i.uv.xy * 1.2 + 0.6).r;
                    // From the fingertips up it has melted again.
                    half thawed = smoothstep(0.10, -0.06, i.uv.z + cloth * upArm - _ArmFrost.y * 0.9 + (wide - 0.5) * 0.12) * step(0.001, _ArmFrost.y);
                    half cold = saturate(_ArmFrost.x * 1.5 - i.uv.z * 0.35) * (1.0 - cloth);
                    half3 bloodless = Luma3(surface.albedo) * lerp(half3(0.92, 1.00, 1.12), half3(0.62, 0.62, 0.96), smoothstep(0.22, 0.02, i.uv.z) * 0.8);
                    // Where it has thawed the blood comes back into it, and that is red.
                    surface.albedo = lerp(surface.albedo, lerp(bloodless, surface.albedo * half3(1.10, 0.62, 0.56), thawed), cold * 0.82);
                    half rime = _ArmFrost.x * 1.25 - 0.62 + fern * 0.55 + (fine - 0.5) * 0.5 + (wide - 0.5) * 0.5 + 0.22 * normal.y;
                    rime = smoothstep(0.10, 0.62, rime) * smoothstep(0.0, 0.35, _ArmFrost.x) * (1.0 - thawed);
                    surface.albedo = lerp(surface.albedo, half3(0.78, 0.87, 0.95) * lerp(1.0, 0.62, cloth), rime * 0.90);
                    surface.smoothness = lerp(surface.smoothness, 0.30 + 0.4 * step(0.72, fine), rime);
                    surface.smoothness = lerp(surface.smoothness, 0.86, thawed * (1.0 - cloth) * 0.7);
                }
                half3 lit = UniversalFragmentPBR(input, surface).rgb;

                // What falls on it, spread to where it turns away from the eye.
                half edge = pow(1.0 - saturate(dot(normal, view)), _EdgePower);
                half3 white = max(surface.albedo, 0.04);
                lit += edge * _Edge.rgb * lit / white * (1.0 - 0.92 * soaked);
                // White cloth a hand's breadth from the desk's lamps would burn out: the brighter, the more it is held back.
                // Part of it in the cloth's own colours, as if the light on it had none.
                const half3 bright = half3(0.3, 0.55, 0.15);
                lit = lerp(lit, surface.albedo * (dot(lit, bright) / max(dot(surface.albedo, bright), 0.01)), _White * (1.0 - soaked));
                lit /= 1.0 + _Soft * max(lit.r, max(lit.g, lit.b));
                // More light behind it than flesh can stop: red, brightest where there is least of it. The bones are drawn over that (Ending.Marks).
                if (_ArmLit > 0.001)
                {
                    half thin = pow(1.0 - saturate(dot(normalize(i.normalWS), view)), 1.4);
                    half3 flesh = lerp(half3(0.62, 0.060, 0.022), half3(1.00, 0.36, 0.13), thin);
                    lit = lerp(lit, lerp(flesh, half3(1.0, 0.72, 0.42), _White * 0.8), _ArmLit);
                }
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
