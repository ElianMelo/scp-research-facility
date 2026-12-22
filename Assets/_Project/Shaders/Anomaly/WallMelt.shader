// SCP-106's corrosion coming through the control room walls: a grid laid over the walls and windows
// round the desk (it follows their corners; UV0 is metres along them and up). Black mucus spreads from a few seed points (_Seeds), further downward than
// up, with drips running down out of each patch; a rusted, rotting halo runs ahead of it, the way
// matter breaks down a few seconds before the ooze reaches it. The mucus is wet: its normal comes
// from the coverage height field and it takes the room's lamps as a glossy highlight. The quad
// bulges out of the wall where the ooze is thick.
//   _Amount  0 nothing, 1 the patches have spread across the wall.
Shader "SCP/Anomaly/WallMelt"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Seed0 ("Seed 0 (xy metres, z radius)", Vector) = (-1.2, 2.2, 1.6, 0)
        _Seed1 ("Seed 1", Vector) = (1.2, 2.3, 1.3, 0)
        _Seed2 ("Seed 2", Vector) = (0, 2.5, 1.0, 0)
        _Color ("Mucus", Color) = (0.018, 0.014, 0.01, 1)
        _RotColor ("Rot halo", Color) = (0.16, 0.08, 0.03, 1)
        _Gloss ("Gloss", Range(1, 256)) = 90
        _Specular ("Specular", Range(0, 4)) = 1.4
        _Bulge ("Bulge (m)", Range(0, 0.08)) = 0.03
        _DripLength ("Drip length (m)", Range(0, 3)) = 1.4
        _FlowSpeed ("Flow speed", Range(0, 0.2)) = 0.035
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WallMelt"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Amount;
                float4 _Seed0, _Seed1, _Seed2;
                half4 _Color, _RotColor;
                half _Gloss, _Specular, _Bulge, _DripLength, _FlowSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;      // into the room
                float4 tangentOS : TANGENT;    // along the wall
                float2 metres : TEXCOORD0;     // along the wall and up it
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 wall : TEXCOORD1;   // metres on the wall
                float4 screenPos : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float3 tangentOS : TEXCOORD4;
            };

            half Noise(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).r; }

            /// One patch spreading from a seed: 1 at the seed, 0 at its edge, reaching further down.
            float Patch(float2 p, float4 seed)
            {
                float2 d = p - seed.xy;
                // It hangs from where it came in: its drips go down the glass, its body leaves the middle clear.
                d.y *= d.y < 0 ? 1.15 : 1.5;
                float r = max(seed.z * _Amount, 1e-3);
                return 1.0 - length(d) / r;
            }

            /// Drips: thin columns running down out of a patch, longer as it grows.
            float Drips(float2 p, float4 seed)
            {
                float r = seed.z * _Amount;
                float across = abs(p.x - seed.x);
                if (across > r * 0.9) return -1;
                float column = Noise(float2(p.x * 2.3 + seed.x, 0.37));
                float thin = smoothstep(0.58, 0.72, column);
                float below = seed.y - r * 0.35 - p.y;              // distance under the patch's belly
                float reach = _DripLength * _Amount * (0.35 + Noise(float2(p.x * 0.9, 0.81 + seed.y)));
                float run = 1.0 - saturate(below / max(reach, 1e-3));
                return below > -0.2 ? thin * run * 1.2 - 0.25 : -1;
            }

            /// Coverage: above 0 is mucus, a little below 0 is the rotting halo.
            float Coverage(float2 p)
            {
                float f = max(max(Patch(p, _Seed0), Patch(p, _Seed1)), Patch(p, _Seed2));
                float n = Noise(p * 0.45) * 0.65 + Noise(p * 1.4 + 3.1) * 0.35;
                f += (n - 0.5) * 0.7;
                float d = max(max(Drips(p, _Seed0), Drips(p, _Seed1)), Drips(p, _Seed2));
                return max(f, d);
            }

            /// Height of the wet surface: the coverage, with slow lumps sliding down it.
            float Height(float2 p)
            {
                float c = Coverage(p);
                // Thick folds sagging down the wall, long rather than round.
                float slide = _Time.y * _FlowSpeed;
                float lumps = Noise(p * float2(0.62, 0.3) + float2(0, slide * 0.6)) * 0.62 + Noise(p * float2(1.5, 0.75) + float2(0.4, slide)) * 0.38;
                return saturate(c * 2.6) * (0.55 + lumps * 0.9);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float2 p = input.metres;
                float h = _Amount > 0.001 ? Height(p) : 0;
                float3 pos = input.positionOS.xyz + input.normalOS * h * _Bulge * _Amount;
                VertexPositionInputs v = GetVertexPositionInputs(pos);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.wall = p;
                o.normalOS = input.normalOS;
                o.tangentOS = input.tangentOS.xyz;
                o.screenPos = ComputeScreenPos(v.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Amount <= 0.001) discard;
                float2 p = i.wall;
                float c = Coverage(p);
                half mucus = smoothstep(0.0, 0.06, c);
                half halo = smoothstep(-0.28, -0.02, c) * (1.0 - mucus);
                half alpha = saturate(mucus + halo * 0.75);
                if (alpha <= 0.002) discard;

                // Normal from the height field (wall metres), turned into world space.
                const float e = 0.02;
                float h0 = Height(p);
                float hx = Height(p + float2(e, 0));
                float hy = Height(p + float2(0, e));
                float3 nObj = normalize(i.normalOS - i.tangentOS * ((hx - h0) / e * 0.11) - float3(0, (hy - h0) / e * 0.11, 0));
                float3 n = normalize(TransformObjectToWorldDir(nObj));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                half3 diffuse = SampleSH(n) * 0.5;
                half3 spec = 0;
                Light mainLight = GetMainLight();
                diffuse += mainLight.color * saturate(dot(n, mainLight.direction)) * mainLight.distanceAttenuation;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half3 radiance = l.color * l.distanceAttenuation * l.shadowAttenuation;
                    diffuse += radiance * saturate(dot(n, l.direction) * 0.8 + 0.2);
                    float3 hv = normalize(l.direction + v);
                    spec += radiance * pow(saturate(dot(n, hv)), _Gloss);
                LIGHT_LOOP_END
            #endif

                // Many lamps shine on it; together they stay a sheen.
                spec /= 1.0 + max(spec.r, max(spec.g, spec.b)) * 2.0;

                // The rot is rusted, cracked wall: brown, darker in the cracks.
                half cracks = smoothstep(0.55, 0.75, Noise(p * 6.0 + 1.7));
                half3 rot = _RotColor.rgb * (1.0 - cracks * 0.6) * diffuse;
                half3 ooze = _Color.rgb * diffuse + spec * _Specular * (0.4 + h0 * 0.6);
                half3 col = lerp(rot, ooze, mucus);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
