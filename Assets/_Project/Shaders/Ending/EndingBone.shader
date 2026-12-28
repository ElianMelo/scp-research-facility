// The bones of the operator's own hands, with a light behind them that goes through the rest (Ending.Marks): dark, soft at their
// edges, where there is less of them, and seen through whatever flesh is round them.
Shader "SCP/Ending/Bone"
{
    Properties { _BaseColor ("Colour, and how much of it", Color) = (0.05, 0.01, 0.01, 1) }

    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half through = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                // A bone is hard outside and spongy inside: its middle is a little lighter than its walls.
                half thick = smoothstep(0.0, 0.55, through) * lerp(1.0, 0.78, smoothstep(0.75, 1.0, through));
                return half4(_BaseColor.rgb, _BaseColor.a * thick * 0.86);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
