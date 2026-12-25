// A figure in the halls that the flashlight is held on (BeamBurn): the project's Lit as it was, coming apart from
// where the beam falls. It chars, goes to holes with a line of embers round them, and through the holes there is nothing in it.
Shader "SCP/Anomaly/Undone"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Cutoff ("Cutoff", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _SmoothnessTextureChannel ("Smoothness channel", Float) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        [NoScaleOffset] _MetallicGlossMap ("Metallic", 2D) = "white" {}
        _SpecColor ("Specular", Color) = (0.2, 0.2, 0.2)
        _BumpScale ("Normal strength", Float) = 1
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _OcclusionStrength ("Occlusion", Range(0, 1)) = 1
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0)
        [NoScaleOffset] _EmissionMap ("Emission", 2D) = "white" {}
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [HDR] _Ember ("The line round a hole", Color) = (2.6, 1.5, 0.62, 1)
        _Undone ("How much of it is gone", Range(0, 1)) = 0
        _Hit ("Where the light falls, and how tall it is", Vector) = (0, 1.6, 0, 1.8)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
        half4 _Ember;
        float _Undone;
        float4 _Hit;

        /// How far a point is from being gone: below nothing it is.
        float Left(float3 p)
        {
            float3 q = p - _Hit.xyz;
            half big = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q.xy * 1.2 + q.z * float2(0.82, 0.55), 0).r;
            half mid = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q.zy * 3.4 + q.x * float2(2.5, 1.6), 0).r;
            half fine = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q.xy * 9.0 + q.z * float2(6.1, 7.4), 0).g;
            half torn = smoothstep(0.22, 0.78, big * 0.46 + mid * 0.32 + fine * 0.22);
            // Slowly at first, and then all of it.
            return torn * 0.6 + 0.4 * saturate(length(q) / _Hit.w) - pow(_Undone, 1.45) * 0.92 + 0.015;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            // What is left of it isn't painted over by what happens to the room.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex LitPassVertex
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP
            #pragma multi_compile_local_fragment _ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #define _NORMALMAP 1
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #ifndef REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
                #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half4 frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                float left = Left(input.positionWS);
                clip(left);
                half begun = smoothstep(0.0, 0.08, _Undone);
                half ember = smoothstep(0.013, 0.002, left) * begun;
                half4 lit = half4(0, 0, 0, 1);
                // The far side of its skin, from within: black.
                if (front) LitPassFragment(input, lit);
                half charred = smoothstep(0.24, 0.05, left) * begun, ash = smoothstep(0.075, 0.02, left) * begun;
                half3 grey = dot(lit.rgb, half3(0.3, 0.59, 0.11)).xxx;
                lit.rgb = lerp(lit.rgb * lerp(1.0, 0.12, charred), grey * 1.1 + 0.012, ash * 0.75);
                half flicker = 0.55 + 0.45 * sin(_Time.y * 31.0 + dot(input.positionWS, float3(37, 53, 29)));
                lit.rgb += _Ember.rgb * ember * flicker;
                return lit;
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings shadow(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - o.positionWS);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, n, dir)));
                return o;
            }

            half4 none(Varyings i) : SV_Target { clip(Left(i.positionWS)); return 0; }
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
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION) { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half4 depth(Varyings i) : SV_Target { clip(Left(i.positionWS)); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment normals
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            Varyings vert(Attributes i) { Varyings o; o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 normals(Varyings i) : SV_Target { clip(Left(i.positionWS)); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
