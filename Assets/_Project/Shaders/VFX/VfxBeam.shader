// Volumetric beam on an open cone mesh (u around, v from the emitter, 0, to the far end, 1):
// 650's radiation emitters, 049's exam lamp shaft, 106's nozzle sprays.
//   fake volume     brightness by how squarely the view crosses the cone (facing^power), so the
//                   core glows and the rim fades as a real shaft of lit dust does.
//   dispersion      that rim mask computed per wavelength with a slightly different power, so the
//                   edges of the visible-light beam split into a spectrum.
//   panning noise   two layers streaming down the beam: dust, or energy moving to the target.
//   vertex offset   a pulse travelling down the cone and a noise wobble growing with distance.
//   depth           soft fade where the cone enters geometry, a hot contact band where it hits.
//   rays            the light comes in shafts: noise round the cone that hardly changes along it.
//   specks          dust lit as it drifts through.
//   length falloff  fades in from the emitter and out towards the end.
// Additive; drive _Color and _Intensity per renderer.
Shader "SCP/VFX/Beam"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        [HDR] _HitColor ("Contact colour", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _NoiseA ("Stream noise A (tiling xy, scroll zw)", Vector) = (3, 1.5, 0, -0.6)
        _NoiseB ("Stream noise B (tiling xy, scroll zw)", Vector) = (5, 3, 0.05, -1.1)
        _NoiseAmount ("Stream noise amount", Range(0, 1)) = 0.6
        _EdgePower ("Volume edge power", Range(0.2, 8)) = 2
        _Dispersion ("Spectral dispersion", Range(0, 3)) = 0
        _LengthFalloff ("Length falloff", Range(0.1, 6)) = 1.5
        _SourceFade ("Fade in from source", Range(0.001, 0.5)) = 0.05
        _PulseAmount ("Pulse (m)", Range(0, 0.3)) = 0
        _PulseFrequency ("Pulse frequency along beam", Float) = 12
        _PulseSpeed ("Pulse speed", Float) = 10
        _Wobble ("Wobble (m)", Range(0, 0.3)) = 0.02
        _SoftDistance ("Soft intersection (m)", Float) = 0.25
        _HitWidth ("Contact band width (m)", Float) = 0.08
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Rays ("Shafts of light", Range(0, 1)) = 0.5
        _Specks ("Lit dust", Range(0, 4)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BeamForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HitColor;
                half _Intensity;
                float4 _NoiseA, _NoiseB;
                half _NoiseAmount, _EdgePower, _Dispersion, _LengthFalloff, _SourceFade;
                half _PulseAmount, _PulseFrequency, _PulseSpeed, _Wobble, _SoftDistance, _HitWidth, _Rays, _Specks;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float v = input.uv.y;
                // Vertex displacement: a pulse running down the beam and a wobble, both growing
                // away from the emitter, which stays put.
                half pulse = sin(v * _PulseFrequency - _Time.y * _PulseSpeed) * 0.5 + 0.5;
                half wobble = DistortionVectorLod(float2(input.uv.x, v * 0.5), float4(1, 1, 0.1, -0.4), 0).x;
                float3 pos = input.positionOS.xyz + input.normalOS * (pulse * _PulseAmount + wobble * _Wobble) * v;

                VertexPositionInputs p = GetVertexPositionInputs(pos);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half facing = saturate(abs(dot(normalize(i.normalWS), viewDir)));

                // Volume mask per wavelength: spectral dispersion of the rim.
                half3 volume = 0;
                half3 weight = 0;
                [unroll] for (int k = 0; k < 5; k++)
                {
                    half t = k / 4.0;
                    half3 w = SpectrumColor(t);
                    volume += w * pow(facing, _EdgePower * (1.0 + (t - 0.5) * _Dispersion));
                    weight += w;
                }
                volume /= weight;

                half v = i.uv.y;
                half lengthMask = pow(saturate(1.0 - v), _LengthFalloff) * smoothstep(0.0, _SourceFade, v);

                half stream = PanningNoise(i.uv, _NoiseA, _NoiseB, 0);
                half grain = lerp(1.0, stream * 1.8, _NoiseAmount);
                float turn = _Time.y * 0.018;
                half shaft = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(i.uv.x * 2.0 + turn, v * 0.05 + turn)).g
                    * SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(i.uv.x * 5.0 - turn * 1.7, 0.4 + v * 0.03)).r * 4.0;
                grain *= lerp(1.0, 0.25 + shaft * shaft, _Rays);
                half lit = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, float2(i.uv.x * 2.0 + turn * 0.7, v * 1.3 - _Time.y * 0.025)).a;
                grain += lit * _Specks;

                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float fragEye = i.screenPos.w;
                float sceneEye = SceneEyeDepth(screenUV);
                half soft = SoftParticleFade(sceneEye, fragEye, _SoftDistance) * NearCameraFade(fragEye, 0.3, 0.8);
                half contact = DepthContact(sceneEye, fragEye, _HitWidth) * smoothstep(0.15, 0.4, v);

                half3 col = _Color.rgb * volume * grain * soft + _HitColor.rgb * contact * stream;
                return half4(col * lengthMask * _Intensity, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
