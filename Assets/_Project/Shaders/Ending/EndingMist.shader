// Fog that has come into a scene (Ending.Mist): a quad over the whole picture that walks from the eye to whatever is behind each
// pixel, through drifting noise, and takes up the light of the lamps on its way. So a lamp has a glow round it, whoever stands in it
// is a shape before he is anybody, and it can open round the eye and close again (_Clear, in metres).
Shader "SCP/Ending/Mist"
{
    Properties
    {
        _Color ("What it makes of the light", Color) = (0.8, 0.85, 0.7, 1)
        _Own ("What it has of its own", Color) = (0.03, 0.035, 0.02, 1)
        _Density ("How thick, per metre", Range(0, 6)) = 0
        _Clear ("How far it is open round the eye (m)", Float) = 0
        _Floor ("The floor (y), and how fast it thins out above that", Vector) = (0, 0.25, 0, 0)
        _Drift ("How it drifts (m/s)", Vector) = (0.12, 0.03, 0.07, 0)
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-60" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Own;
                float _Density, _Clear;
                float4 _Floor, _Drift;
            CBUFFER_END

            struct Attributes { float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.uv * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                if (_Density < 0.004) o.positionCS = float4(2, 2, 2, 1);
                return o;
            }

            half Thick(float3 q)
            {
                float3 d = q - _Drift.xyz * _Time.y;
                half a = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, d.xz * 0.19 + d.y * 0.11, 0).r;
                half b = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, d.xy * 0.33 + d.z * 0.21 + 0.4, 0).g;
                half c = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, d.zy * 0.71 + d.x * 0.37 + 0.7, 0).r;
                half n = a * 0.5 + b * 0.32 + c * 0.18;
                return saturate((n - 0.30) * 2.9) * 1.25 + 0.10;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(screen);
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                float3 p = ComputeWorldSpacePosition(screen, raw, UNITY_MATRIX_I_VP), eye = _WorldSpaceCameraPos;
                float3 way = p - eye;
                float len = length(way);
                way /= max(len, 1e-4);
                len = min(len, 13.0);
                const int STEPS = 14;
                float jitter = InterleavedGradientNoise(i.positionCS.xy, 0);
                half3 col = 0;
                half through = 1;
                float before = 0;
                for (int k = 0; k < STEPS; k++)
                {
                    // Short steps near the eye, long ones far off.
                    float u = (k + jitter) / STEPS, s = len * u * u, ds = len * ((k + 1.0) * (k + 1.0) - k * (float)k) / (STEPS * STEPS);
                    float3 q = eye + way * s;
                    half dens = _Density * Thick(q) * exp(-max(0.0, q.y - _Floor.x) * _Floor.y) * smoothstep(_Clear * 0.55, _Clear * 1.15 + 0.02, s);
                    half3 light = _Own.rgb;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = q;
                    inputData.normalizedScreenSpaceUV = screen;
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, q);
                    #if defined(_LIGHT_LAYERS)
                        if (IsMatchingLightLayer(l.layerMask, GetMeshRenderingLayer()))
                    #endif
                        light += l.color * min(l.distanceAttenuation, 1.5) * 0.075;
                    LIGHT_LOOP_END
                #endif
                    light /= 1.0 + 0.9 * max(light.r, max(light.g, light.b));
                    half takes = 1.0 - exp(-dens * ds);
                    col += through * takes * light * _Color.rgb;
                    through *= 1.0 - takes;
                }
                return half4(col, 1.0 - through);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
