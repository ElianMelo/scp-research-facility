// Flakes: paint that has come off the walls, ash, frost and scale. Small curled meshes that tumble
// as they drift (mesh particles), torn to a shape of their own by the flake mask, painted on one side
// and rusted on the other, lit by the room, and eaten away from the edge at the end of their life with
// a smouldering rim. They are cut out, not blended, so they sort and cover each other properly.
//
// Particle vertex streams: Position, Normal, Color, UV, AgePercent, StableRandom.x (TEXCOORD0).
Shader "SCP/VFX/Flake"
{
    Properties
    {
        _Color ("Front", Color) = (0.3, 0.32, 0.27, 1)
        _BackColor ("Back", Color) = (0.2, 0.08, 0.035, 1)
        [HDR] _EdgeGlow ("Smouldering edge", Color) = (2, 0.6, 0.12, 1)
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        _Torn ("Torn outline (0: a round drop)", Range(0, 1)) = 1
        _Fill ("Seen in the dark", Color) = (0.03, 0.025, 0.02, 1)
        _LightInfluence ("Light influence", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FlakeForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _BackColor, _EdgeGlow, _Fill;
                half _Torn, _LightInfluence;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.uvAgeSeed = i.uvAgeSeed;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 uv = i.uvAgeSeed.xy;
                half age = i.uvAgeSeed.z;
                float seed = i.uvAgeSeed.w * 23.0;

                // Its own torn outline, then eaten from the edge as it goes.
                half2 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * 0.22 + seed).rg;
                half r = length(uv * 2.0 - 1.0 + (n - 0.5) * 1.5 * _Torn);
                half shape = 1.0 - r;
                half eaten = smoothstep(0.55, 1.0, age);
                half grain = SAMPLE_TEXTURE2D(_DecayTex, sampler_DecayTex, uv * 0.12 + seed * 0.7).r;
                half keep = shape * 0.8 + grain * 0.35 * _Torn - eaten * 1.05 * _Torn - (1.0 - i.color.a) * 1.1 - 0.12;
                clip(keep);

                half3 normal = normalize(i.normalWS) * (front ? 1 : -1);
                half3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 light = Roll(PuffLighting(i.positionWS, GetNormalizedScreenSpaceUV(i.positionCS), normal, view, 0.25), 1.6);
                half3 albedo = (front ? _Color.rgb : _BackColor.rgb) * i.color.rgb * (0.55 + grain * 0.9);
                half3 colour = albedo * lerp(1.0, light, _LightInfluence) + _Fill.rgb * albedo * 6.0;
                half burn = (1.0 - smoothstep(0.0, 0.12, keep)) * smoothstep(0.4, 0.7, age) * _Torn;
                colour += _EdgeGlow.rgb * burn * smoothstep(0.4, 0.7, n.g) * (0.5 + n.r);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
