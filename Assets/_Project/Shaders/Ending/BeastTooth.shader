// The long teeth of SCP-939 up close: brown where they come out of the gum, the yellow of old bone, and at the tip so
// thin that light from behind comes through, with grooves along it that hold what it last bit. They are always wet.
// The mesh's vertex colours say how far along its tooth a point is (red), which tooth it is (green) and how far round it
// (blue); bake_subjects.py paints them. Lit by the ending's own lamps only.
Shader "SCP/Ending/BeastTooth"
{
    Properties
    {
        _Gum ("At the gum", Color) = (0.16, 0.035, 0.025, 1)
        _Stain ("Old stains", Color) = (0.17, 0.085, 0.04, 1)
        _Bone ("Tooth", Color) = (0.50, 0.43, 0.31, 1)
        _Tip ("Tip", Color) = (0.80, 0.76, 0.66, 1)
        _Through ("Light that comes through", Color) = (0.95, 0.55, 0.32, 1)
        _Wet ("Smoothness", Range(0, 1)) = 0.82
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        // In an ending the subject has no sky to reflect.
        #define _ENVIRONMENTREFLECTIONS_OFF
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Gum, _Stain, _Bone, _Tip, _Through;
            half _Wet;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 colour : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half3 tooth : TEXCOORD2; };

        Varyings vert(Attributes i)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.tooth = i.colour.rgb;
            return o;
        }

        half Hash(half n) { return frac(sin(n * 91.7) * 437.5); }
        // Rings of growth and of stain, no two teeth alike.
        half Rings(half x, half seed) { half c = floor(x), f = x - c; f = f * f * (3 - 2 * f); return lerp(Hash(c + seed * 57.0), Hash(c + 1 + seed * 57.0), f); }
        ENDHLSL

        Pass
        {
            Name "Tooth"
            Tags { "LightMode" = "UniversalForward" }
            // What takes over the room leaves it alone.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            half4 frag(Varyings i) : SV_Target
            {
                half along = i.tooth.x, seed = i.tooth.y;
                half ring = Rings(along * 13.0, seed) * 0.65 + Rings(along * 37.0, seed + 0.3) * 0.35;
                // Grooves that run its length and wander a little, finer towards the tip.
                half across = i.tooth.z + (Rings(along * 6.0, seed + 0.5) - 0.5) * 0.10;
                half groove = Rings(across * 11.0, seed + 0.7) * 0.55 + Rings(across * 29.0, seed + 0.9) * 0.45;
                half deep = smoothstep(0.56, 0.18, groove) * smoothstep(1.02, 0.55, along);
                half blot = Rings(along * 4.0 + across * 2.0, seed + 0.2) * 0.6 + groove * 0.4;

                half3 colour = lerp(_Bone.rgb, _Tip.rgb, smoothstep(0.35, 0.95, along));
                colour *= lerp(0.70, 1.06, ring) * lerp(0.80, 1.08, Hash(seed));
                colour = lerp(colour, _Stain.rgb, saturate(deep * 0.75 + smoothstep(0.62, 0.05, along + (blot - 0.5) * 0.5) * 0.85));
                colour = lerp(_Gum.rgb, colour, smoothstep(0.03, 0.26, along + (groove - 0.5) * 0.16));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = normalize(i.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = colour;
                surface.smoothness = _Wet * lerp(0.80, 1.0, ring) * (1.0 - 0.45 * deep);
                surface.occlusion = lerp(0.35, 1.0, smoothstep(0.0, 0.35, along)) * (1.0 - 0.4 * deep);
                surface.alpha = 1.0;
                surface.normalTS = half3(0, 0, 1);
                half3 lit = UniversalFragmentPBR(inputData, surface).rgb;

            #if defined(_ADDITIONAL_LIGHTS)
                half thin = lerp(0.12, 1.0, along * along);
                half3 through = 0;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(l.layerMask, GetMeshRenderingLayer()))
                #endif
                    {
                        half behind = saturate(dot(inputData.viewDirectionWS, -normalize(l.direction + inputData.normalWS * 0.35)));
                        half round = saturate(0.35 - 0.65 * dot(inputData.normalWS, l.direction));
                        through += l.color * l.distanceAttenuation * (behind * behind * behind * 0.8 + round * 0.22);
                    }
                LIGHT_LOOP_END
                lit += through * thin * _Through.rgb * colour;
            #endif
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
            half4 normals(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
