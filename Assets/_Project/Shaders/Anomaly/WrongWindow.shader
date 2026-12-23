// A window that looks into this same room from behind (WrongWindow, the script, which films it): lies in the frame just
// beyond the pane, so that the pane's own dirt, breath and cracks stay in front of it (OfficeGlass is drawn later).
// It comes up as if the glass had been fogged and were clearing, and goes the same way.
//   _Shown  0 the hall that is really there, 1 the room.
Shader "SCP/Anomaly/WrongWindow"
{
    Properties
    {
        _Shown ("Shown", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Tone ("Its colour", Color) = (1.15, 1.34, 1.24, 1)
        _Fog ("The fog it clears out of", Color) = (0.05, 0.06, 0.055, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WrongWindow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tone, _Fog;
                half _Shown;
            CBUFFER_END

            TEXTURE2D(_WrongTex); SAMPLER(sampler_WrongTex);
            float4x4 _WrongView; // from the pane to the picture

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float4 clip = mul(_WrongView, float4(i.positionWS, 1));
                float2 at = clip.xy / max(clip.w, 1e-3) * 0.5 + 0.5;
                half3 room = SAMPLE_TEXTURE2D_LOD(_WrongTex, sampler_WrongTex, saturate(at), 0).rgb;
                room = lerp(Luma(room).xxx, room, 0.7) * _Tone.rgb;
                half noise = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, i.positionWS.xz * 0.3 + i.positionWS.y * float2(0.21, 0.37), 0).r;
                float2 edge = min(i.uv, 1.0 - i.uv);
                half in_ = smoothstep(0.0, 0.14, min(edge.x, edge.y));
                // Fogged first, then clear from the middle out.
                half fogged = smoothstep(0.0, 0.35, _Shown + (noise - 0.5) * 0.2);
                half clear_ = smoothstep(0.0, 0.3, _Shown * 1.75 - 0.55 - (1.0 - in_) * 0.35 - (noise - 0.4) * 0.5);
                return half4(lerp(_Fog.rgb * (0.5 + noise), room * lerp(0.45, 1.0, in_), clear_), fogged * lerp(0.8, 1.0, clear_));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
