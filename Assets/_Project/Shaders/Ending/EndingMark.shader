// A mark on whatever real surface there is (Ending.Marks): a thin box laid through a wall, a floor or somebody's back, which finds
// the surface in it from the depth and prints its picture there. So it follows skirting, pipes and shoulders, and never floats.
//   _Kind 0  burnt   a flash has been at it: bleached where the light came through (G), and as it was, only sooty, where somebody stood (R).
//         1  warm    for the camera that sees heat: what gives off some of its own.
//         2  oil     a thin film: it catches the lamps, with a little colour in it, and stands up at its edges.
//         3  rime    frost lying on it, lit like everything else.
// How it goes onto the picture (_Src, _Dst) is set with the kind.
Shader "SCP/Ending/Mark"
{
    Properties
    {
        [NoScaleOffset] _Mask ("What it shows (R), and what lies round that (G)", 2D) = "black" {}
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        [HDR] _Color ("Itself", Color) = (1, 1, 1, 1)
        [HDR] _Round ("Round it", Color) = (0, 0, 0, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _Kind ("Kind", Float) = 0
        _Seed ("Seed", Float) = 0
        _Src ("Src", Float) = 1
        _Dst ("Dst", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-70" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Mark"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst], Zero One
            ZWrite Off
            ZTest Always
            Cull Front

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

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_CrystalTex); SAMPLER(sampler_CrystalTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Mask_TexelSize;
                half4 _Color, _Round;
                half _Strength;
                float _Kind, _Seed, _Src, _Dst;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw = SampleSceneDepth(screen);
            #if !UNITY_REVERSED_Z
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                float3 p = ComputeWorldSpacePosition(screen, raw, UNITY_MATRIX_I_VP);
                float3 at = TransformWorldToObject(p);
                // Derivatives before anything is thrown away.
                float3 n = normalize(cross(ddy(p), ddx(p)) * _ProjectionParams.x);
                float3 view = normalize(_WorldSpaceCameraPos - p);
                n *= sign(dot(n, view) + 1e-5);
                float2 uv = at.xy + 0.5;
                float2 dx = ddx(uv), dy = ddy(uv);
                // An edge in the depth is no slope of the picture.
                float steep = max(dot(dx, dx), dot(dy, dy));
                if (steep > 0.01) { dx = dy = 0.002; }
                clip(0.5 - max(abs(at.x), max(abs(at.y), abs(at.z))));
                float3 out_ = -normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                // Only what looks the way it was laid on from.
                half faces = smoothstep(0.12, 0.45, dot(n, out_));
                half4 m = SAMPLE_TEXTURE2D_GRAD(_Mask, sampler_Mask, uv, dx, dy);
                float3 size = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), 1);
                float2 metres = at.xy * size.xy;
                half4 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, metres * 1.7 + _Seed);
                half4 fine = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, metres * 6.3 + _Seed * 0.7);
                half much = _Strength * faces;

                if (_Kind < 0.5)
                {
                    // Twice what is there times this: a half leaves it as it was.
                    half soot = saturate(m.r * (0.90 + 0.22 * (noise.r - 0.5)) );
                    half3 scorched = lerp(half3(1, 1, 1), _Round.rgb * (0.90 + 0.22 * noise.g), m.g * (1.0 - soot));
                    half3 stood = lerp(half3(1, 1, 1), _Color.rgb * (0.85 + 0.4 * fine.r), soot);
                    return half4(0.5 * lerp(half3(1, 1, 1), scorched * stood, much), 1);
                }
                if (_Kind < 1.5)
                    return half4((_Color.rgb * m.r * (0.85 + 0.3 * noise.r) + _Round.rgb * m.g * (0.7 + 0.6 * noise.g)) * much, 0);

                half3 light = SampleSH(n), shine = 0;
                half cover, gloss;
                half3 bent = n;
                if (_Kind < 2.5)
                {
                    float2 e = 2.0 * _Mask_TexelSize.xy;
                    half2 slope = half2(SAMPLE_TEXTURE2D_LOD(_Mask, sampler_Mask, uv + float2(e.x, 0), 0).r - SAMPLE_TEXTURE2D_LOD(_Mask, sampler_Mask, uv - float2(e.x, 0), 0).r,
                                        SAMPLE_TEXTURE2D_LOD(_Mask, sampler_Mask, uv + float2(0, e.y), 0).r - SAMPLE_TEXTURE2D_LOD(_Mask, sampler_Mask, uv - float2(0, e.y), 0).r);
                    float3 x = normalize(TransformObjectToWorldDir(float3(1, 0, 0))), y = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                    bent = normalize(n - (x * slope.x + y * slope.y) * 0.9 + (x * (fine.r - 0.5) + y * (fine.g - 0.5)) * 0.30);
                    cover = m.r;
                    gloss = 26.0;
                }
                else
                {
                    half fern = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, metres * 1.9 + _Seed).r;
                    cover = saturate(smoothstep(0.55, 0.05, 1.0 - m.g) * (0.35 + 0.9 * fern + 0.5 * (noise.r - 0.5))) * smoothstep(0.02, 0.35, m.g);
                    gloss = 14.0;
                }
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, p);
                    half3 reach = l.color * min(l.distanceAttenuation, 4.0);
                    light += reach * saturate(dot(bent, l.direction));
                    shine += reach * pow(saturate(dot(bent, normalize(l.direction + view))), gloss) * step(0, dot(n, l.direction));
                LIGHT_LOOP_END
            #endif
                light /= 1.0 + 0.5 * max(light.r, max(light.g, light.b));
                shine /= 1.0 + 0.4 * max(shine.r, max(shine.g, shine.b));
                if (_Kind < 2.5)
                {
                    // As thin as that, it has a little of every colour in it.
                    half3 film = 0.5 + 0.5 * cos(6.2832 * (noise.r * 1.6 + dot(bent, view) * 1.3 + half3(0.0, 0.33, 0.67)));
                    half3 col = (light * 0.11 + shine * 0.95) * _Color.rgb * lerp(half3(1, 1, 1), film * 1.5, 0.38);
                    return half4(col * cover * much, 0);
                }
                return half4((_Color.rgb * light + shine * 0.25) * cover * much, cover * much * _Color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
