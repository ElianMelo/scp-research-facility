// Marks what an effect on the whole view must leave alone (SCP_SPARED in VfxCore): drawn over a copy
// of whoever stands in the halls or the room, it writes the stencil bit and nothing that is seen.
Shader "SCP/Anomaly/Spare"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Spare"
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
