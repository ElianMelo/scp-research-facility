// The lit plastic of the desk's controls: the light is in the part itself (the plate under a key, the
// ring round a button or a knob, the slot of a slider), as if a lamp stood behind it, and it says what
// the control is doing. What it throws on the rest is SCP/Controls/Spill. ControlGlow sets it per part:
//   inactive   the plastic shows its own colour, barely lit from behind;
//   active     bright, near white over the lamp, falling off to the colour at the edges (it blooms);
//   failing    the colour drains to ash, dark veins crawl through it and it is broken up by noise. As the
//              contact comes back the colour returns in patches.
// Everything is laid out in the part's own space, in metres, so it needs no texture and no UVs.
Shader "SCP/Controls/Glow"
{
    Properties
    {
        _Glow ("Light", Color) = (1, 0.55, 0.15, 1)
        _Body ("Plastic", Color) = (0.12, 0.09, 0.06, 1)
        _Level ("Level (0.14 inactive, 1 active)", Float) = 0.14
        _Fail ("Failing", Range(0, 1)) = 0
        _Fill ("Lit up to, along the ring or bar (above 1: all of it)", Float) = 2
        _Drift ("Its light runs on (above 0) or back (below 0) from where it is lit up to", Range(-1, 1)) = 0
        _Shape ("0 pad, 1 ring, 2 bar, 3 under a cap", Float) = 0
        _Centre ("Pad: middle", Vector) = (0, 0, 0, 0)
        _Scale ("Pad: one over its half size; under: half the cap's size, and between them its corner", Vector) = (30, 0, 30, 0)
        _Arc ("Ring: first degree and span; bar: first metre and span; under: how fast it dies away from the cap (m)", Vector) = (0, 360, 0, 0)
        _Seed ("Seed", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Glow, _Body, _Centre, _Scale, _Arc;
            float _Level, _Fail, _Fill, _Shape, _Seed, _Smoothness, _Drift;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float3 positionOS : TEXCOORD2;
        };

        Varyings vert(Attributes i)
        {
            Varyings o;
            o.positionOS = i.positionOS.xyz;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            // What takes over the room (Otherworld) leaves it alone.
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS

            float Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973) + 0.137);
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 c = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(Hash(c), Hash(c + float3(1, 0, 0)), Hash(c + float3(0, 1, 0)), Hash(c + float3(1, 1, 0)));
                float4 b = float4(Hash(c + float3(0, 0, 1)), Hash(c + float3(1, 0, 1)), Hash(c + float3(0, 1, 1)), Hash(c + 1.0));
                float4 z = lerp(a, b, f.z);
                float2 y = lerp(z.xz, z.yw, f.x);
                return lerp(y.x, y.y, f.y);
            }

            float Fbm(float3 p) { return Noise(p) * 0.55 + Noise(p * 2.13 + 7.1) * 0.3 + Noise(p * 4.37 + 3.7) * 0.15; }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionOS;
                float3 normal = normalize(i.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float facing = saturate(dot(normal, view));

                // Where the lamp is behind the plastic, and how far along it is lit.
                float core, lit = 1.0, runs = 0.0;
                if (_Shape < 0.5)
                {
                    float3 q = (p - _Centre.xyz) * _Scale.xyz;
                    core = exp(-dot(q, q) * 1.35);
                }
                else if (_Shape > 2.5)
                {
                    // The lamp is under the cap: all of its light comes out from under the edge, most of it
                    // halfway along a side, and dies away over the plate.
                    float2 at = p.xz - _Centre.xz, e = abs(at) - (_Scale.xz - _Scale.y);
                    float off = length(max(e, 0.0)) + min(max(e.x, e.y), 0.0) - _Scale.y;
                    core = exp(-max(off, 0.0) / _Arc.x) * lerp(1.0, 0.5, smoothstep(0.95, 1.45, length(at / _Scale.xz)));
                }
                else
                {
                    float along = _Shape < 1.5
                        ? frac((atan2(p.x, p.z) * 57.29578 - _Arc.x) / 360.0 + 1.0) * 360.0 / _Arc.y
                        : (p.z - _Arc.x) / _Arc.y;
                    // A light guide is brightest where it is looked straight into.
                    core = pow(facing, 1.6) * 0.75;
                    if (_Fill <= 1.0) lit = max(0.03, 1.0 - smoothstep(_Fill - 0.008, _Fill + 0.012, along));
                    if (_Shape < 1.5) lit *= step(along, 1.001);
                    if (abs(_Drift) > 0.001 && _Fill <= 1.0 && along <= 1.001)
                    {
                        // Out of where the control stands, the way it has to go: a swell of light with its tail behind it.
                        float way = sign(_Drift), from = (along - _Fill) * way;
                        float swell = frac(from * 2.1 - _Time.y * 0.62);
                        runs = smoothstep(-0.012, 0.02, from) * exp(-max(from, 0.0) * 3.2) * (0.16 + swell * swell * swell) * abs(_Drift);
                        // What it draws back from goes dimmer.
                        if (way < 0.0) lit *= lerp(1.0, 0.45, abs(_Drift));
                    }
                }

                float3 cell = p * 95.0 + _Seed;
                float wear = lerp(0.78, 1.0, Fbm(cell * 0.7)) * lerp(0.86, 1.0, step(0.16, Noise(cell * 5.0)));
                // Dim is dim: an inactive one is not to be taken for a lit one.
                float level = pow(max(_Level, 0.0), 1.35) * lit + runs * 1.15;
                float spread = (_Shape > 2.5 ? 0.03 + 1.3 * core : 0.42 + 0.95 * core) * lerp(0.75, 1.0, facing);
                float3 hot = lerp(_Glow.rgb, lerp(_Glow.rgb, float3(1, 1, 1), 0.45), core * core * saturate(level * 1.1 - 0.35));
                float3 emission = hot * level * spread * wear * 1.95;
                float3 body = _Body.rgb * wear;

                // Failing: patches of ash with dark veins crawling through them, and grain.
                if (_Fail > 0.001)
                {
                    float t = _Time.y;
                    float3 crawl = cell * 0.8 + float3(0.0, t * 0.22, 0.0);
                    float warp = Noise(crawl * 0.9 + float3(t * 0.35, 0.0, -t * 0.27)) * 2.4;
                    float n = Fbm(crawl + warp);
                    float vein = 1.0 - smoothstep(0.012, 0.075, abs(n - 0.5));
                    float blotch = smoothstep(0.34, 0.62, Fbm(cell * 0.45 - float3(t * 0.4, 0.0, t * 0.31)));
                    float grain = Hash(float3(floor(i.positionCS.xy * 0.6), floor(t * 22.0)));
                    float tear = step(0.9, Hash(float3(floor(p.z * 700.0 + p.y * 700.0), floor(t * 13.0), _Seed)));
                    float3 ash = lerp(float3(0.66, 0.7, 0.64), dot(_Glow.rgb, float3(0.3, 0.5, 0.2)).xxx, 0.25);
                    float3 sick = ash * _Level * max(lit, 0.45) * spread * lerp(0.07, 1.0, blotch) * (1.0 - vein * 0.92) * lerp(0.3, 1.35, grain) * (1.0 + tear * 0.8) * 1.45;
                    float3 dead = lerp(float3(0.075, 0.077, 0.07), float3(0.012, 0.011, 0.01), max(vein, 1.0 - blotch) * 0.9);
                    // The colour comes back in patches.
                    float gone = smoothstep(n - 0.12, n + 0.12, _Fail * 1.5 - 0.25);
                    emission = lerp(emission, sick, gone);
                    body = lerp(body, dead, gone);
                }

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normal;
                input.viewDirectionWS = view;
                input.bakedGI = SampleSH(normal);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = body;
                surface.smoothness = _Smoothness * lerp(0.7, 1.0, wear);
                surface.occlusion = 1.0;
                surface.alpha = 1.0;
                surface.normalTS = half3(0, 0, 1);
                surface.emission = emission;
                return half4(UniversalFragmentPBR(input, surface).rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex shadow
            #pragma fragment none
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;

            float4 shadow(Attributes i) : SV_POSITION
            {
                float3 at = TransformObjectToWorld(i.positionOS.xyz), n = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - at);
                #else
                    float3 dir = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(at, n, dir)));
            }

            half4 none() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depth
            half4 depth(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment normals
            half4 normals(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
