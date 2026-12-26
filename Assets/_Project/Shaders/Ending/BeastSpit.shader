// The strings of spit between SCP-939's teeth (BeastMouth): a line, shaded as if it were round. There is next to nothing
// of it to be seen but the lamps in it.
Shader "SCP/Ending/BeastSpit"
{
    Properties
    {
        _Colour ("Colour", Color) = (0.72, 0.60, 0.55, 0.22)
        _Shine ("Shine", Float) = 2.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Spit"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Shine;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 alongWS : TEXCOORD2; float2 uv : TEXCOORD3; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.alongWS = TransformObjectToWorldDir(i.tangentOS.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half across = i.uv.y * 2.0 - 1.0;
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 side = normalize(cross(view, i.alongWS));
                float3 n = normalize(view * sqrt(saturate(1.0 - across * across)) + side * across);
                half3 lit = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(l.layerMask, GetMeshRenderingLayer()))
                #endif
                    {
                        // A thread of water bends the lamp behind it round to the front as well.
                        half front = pow(saturate(dot(n, normalize(l.direction + view))), 48.0);
                        half back = pow(saturate(dot(view, -l.direction)), 6.0) * 0.5;
                        lit += l.color * l.distanceAttenuation * (front * _Shine + back + 0.10);
                    }
                LIGHT_LOOP_END
            #endif
                half edge = saturate(1.0 - abs(across));
                half alpha = _Colour.a * smoothstep(0.0, 0.35, edge);
                return half4(lit * _Colour.rgb * smoothstep(0.0, 0.25, edge), alpha);
            }
            ENDHLSL
        }
    }
}
