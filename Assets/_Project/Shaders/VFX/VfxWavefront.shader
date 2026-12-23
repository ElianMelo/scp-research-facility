// A pressure front crossing the chamber: a sphere (mesh particle) growing from where it started. In the
// air it is only a bubble's edge, seen where one looks along it: the room behind bent by it and split
// into colours, a thread of light in its tint. Where it meets the floor and the walls ChamberSurface
// draws the band it sweeps along them.
//
//   fresnel      nothing in the middle, everything at the rim; more than one crest for a tone.
//   refraction   the room behind pushed outwards along the front, wavelength by wavelength.
//   noise        the front isn't even: panning noise thins it and shakes it (vertex displacement).
//   soft         fades into what it touches instead of cutting it.
//
// Particle vertex streams: Position, Normal, Color, UV, AgePercent, StableRandom.x (TEXCOORD0).
Shader "SCP/VFX/Wavefront"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Strength ("Refraction (screen UV at 1 m)", Range(0, 0.3)) = 0.08
        _Dispersion ("Spectral dispersion", Range(0, 3)) = 1.2
        _Crests ("Crests", Range(1, 8)) = 1
        _Rim ("Rim power", Range(1, 12)) = 5
        _Glow ("Glow of the rim", Range(0, 4)) = 0.8
        _Shake ("Shake (parts of its radius)", Range(0, 0.2)) = 0.02
        _SoftDistance ("Soft particle distance (m)", Float) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WavefrontForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength, _Dispersion, _Crests, _Rim, _Glow, _Shake, _SoftDistance;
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
                float4 screenPos : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                half shake = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, i.uvAgeSeed.xy * float2(1.0, 0.7) + i.uvAgeSeed.w + _Time.y * 0.3, 2).r - 0.5;
                o.positionWS += o.normalWS * shake * _Shake * (0.4 + i.uvAgeSeed.z * 3.0);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.color = i.color;
                o.uvAgeSeed = i.uvAgeSeed;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                half facing = saturate(dot(n, view));
                float2 screen = i.screenPos.xy / i.screenPos.w;
                float eye = i.screenPos.w;

                half thin = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, i.uvAgeSeed.xy * float2(1.6, 0.9) + i.uvAgeSeed.w * 7.0 + _Time.y * 0.12).r;
                // The crests of a tone, closer together towards the rim as the eye looks along them.
                half depth = sqrt(saturate(1.0 - facing * facing));
                half crest = _Crests > 1.5 ? pow(cos((1.0 - depth) * _Crests * 9.0) * 0.5 + 0.5, 2.0) : 1.0;
                half rim = pow(1.0 - facing, _Rim);
                half body = pow(1.0 - facing, _Rim * 0.4) * crest;
                half amount = saturate(rim + body * 0.35) * smoothstep(0.15, 0.6, thin) * i.color.a;
                amount *= SoftParticleFade(SceneEyeDepth(screen), eye, _SoftDistance) * NearCameraFade(eye, 0.4, 1.0);

                float2 way = mul((float3x3)UNITY_MATRIX_V, n).xy * float2(1, UNITY_UV_STARTS_AT_TOP ? 1 : 1);
                half3 behind = SpectralSceneColor(screen, -way * amount * _Strength / max(eye, 0.5) * 3.0, _Dispersion);
                half cover = saturate(amount * 2.5);
                half3 glow = i.color.rgb * (rim * 1.2 + body * 0.25) * smoothstep(0.2, 0.7, thin) * i.color.a * _Glow;
                glow *= SoftParticleFade(SceneEyeDepth(screen), eye, _SoftDistance);
                return half4(behind * cover + glow, cover);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
