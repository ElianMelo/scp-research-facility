// The light under a hall lamp, caught in the damp air: a cone (or a prism under a tube) drawn
// additively, brightest at the lamp and thinning out towards the floor, soft at its silhouette,
// with slow drifting murk in it. HallLamp sets its colour and level, so it dies with the lamp.
// UV0: x round the cone, y from the lamp (0) to its foot (1).
Shader "SCP/Office/LightShaft"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _Level ("Level", Range(0, 2)) = 1
        _Strength ("Strength", Range(0, 1)) = 0.05
        _Fall ("Falloff down the shaft", Range(0.5, 4)) = 1.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LightShaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Level, _Strength, _Fall;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 view = GetWorldSpaceViewDir(i.positionWS);
                float distance = length(view);
                view /= max(distance, 1e-4);
                // Thin where the eye grazes it: no hard silhouette.
                half facing = abs(dot(normalize(i.normalWS), view));
                half edge = smoothstep(0.02, 0.85, facing);
                half along = pow(saturate(1.0 - i.uv.y), _Fall) * smoothstep(0.0, 0.03, i.uv.y);
                float2 p = float2(i.positionWS.x + i.positionWS.z, i.positionWS.y) * 0.23;
                half murk = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p + float2(0.013, -0.009) * _Time.y).r
                          * SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 1.9 + float2(-0.017, 0.006) * _Time.y).g;
                murk = 0.35 + murk * 2.2;
                // Soft where it meets the walls and the floor, and gone right in front of the eye.
                float behind = LinearEyeDepth(SampleSceneDepth(i.screenPos.xy / i.screenPos.w), _ZBufferParams);
                half soft = saturate((behind - i.screenPos.w) * 2.5);
                half near = smoothstep(0.4, 1.8, distance);
                half amount = _Strength * _Level * along * edge * murk * soft * near;
                return half4(_BaseColor.rgb * amount, 0);
            }
            ENDHLSL
        }
    }
}
