// What comes down over the windows (and the walls between them) as the room melts: thick liquid
// hanging from the top in uneven folds, running down the glass in long drips, with skin stretched
// between them. A grid laid over the path of the walls round the desk; UV0 is metres along it and
// up it. The Otherworld shader does the solid walls; glass has no depth to paint on, so this hangs
// in front of it, and it is drawn after the glass.
//
//   curtain        how far down it hangs, column by column: two sizes of panning noise, and longer
//                  round the places it comes in at (_Seed0-2). It leaves the middle of the glass clear.
//   runs           drips that stick and slip on their way down (Runs).
//   skin           a web of membrane between the folds (VFX_Noise's cells, bent by a flow map).
//   surface        the height of all that; its slope is the normal, and it bulges off the wall and
//                  sways (vertex displacement).
//   see through    where it is thin the hall shows through it, bent (UV distortion of the opaque
//                  texture, split into colours) and stained by how thick it is; lamps behind it
//                  glow in it (subsurface); the room's lamps shine on it.
//
//   _Amount  0 nothing, 1 as far down as it goes.
Shader "SCP/Anomaly/WallMelt"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        _Seed0 ("Seed 0 (xy metres, z radius)", Vector) = (-1.2, 2.2, 1.6, 0)
        _Seed1 ("Seed 1", Vector) = (1.2, 2.3, 1.3, 0)
        _Seed2 ("Seed 2", Vector) = (0, 2.5, 1.0, 0)
        _Top ("Top (m)", Float) = 2.6
        _Hang ("How far down it hangs (m)", Range(0, 3)) = 1.15
        _Color ("Thick", Color) = (0.018, 0.012, 0.008, 1)
        _ThinColor ("Thin, lit from behind", Color) = (0.55, 0.2, 0.06, 1)
        _Absorb ("How fast it darkens", Range(0.5, 12)) = 4.5
        _Gloss ("Gloss", Range(4, 512)) = 160
        _Specular ("Specular", Range(0, 4)) = 1.3
        _Fill ("Seen in the dark", Color) = (0.03, 0.018, 0.012, 1)
        _Bulge ("Bulge (m)", Range(0, 0.12)) = 0.05
        _FlowSpeed ("Flow speed", Range(0, 0.2)) = 0.035
        _Refract ("Refraction", Range(0, 0.1)) = 0.035
        _Skin ("Skin between the folds", Range(0, 1)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+25" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "WallMelt"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Amount;
                float4 _Seed0, _Seed1, _Seed2;
                half4 _Color, _ThinColor, _Fill;
                half _Top, _Hang, _Absorb, _Gloss, _Specular, _Bulge, _FlowSpeed, _Refract, _Skin;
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
                float2 wall : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 alongWS : TEXCOORD3;
            };

            half2 Noise2(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).rg; }

            /// How much nearer the source a column is: 1 under a seed, 0 beyond its reach.
            half Under(float x, float4 seed) { return saturate(1.0 - abs(x - seed.x) / max(seed.z, 0.01)); }

            /// How far down it hangs at a column, in metres.
            float Curtain(float x)
            {
                half2 wide = Noise2(float2(x * 0.16 + 0.2, 0.43));
                half2 fine = Noise2(float2(x * 0.75, 0.13 + _Time.y * 0.0035));
                half strands = Noise2(float2(x * 1.35 + 0.6, 0.71 + _Time.y * 0.002)).g;
                half source = max(Under(x, _Seed0), max(Under(x, _Seed1), Under(x, _Seed2)));
                float far = 0.12 + wide.r * 0.3 + source * 0.8;
                // Few and heavy tongues, not a fringe.
                far *= 0.3 + smoothstep(0.35, 0.75, fine.r) * 0.95 + smoothstep(0.55, 0.8, strands) * 0.55;
                return far * _Hang * smoothstep(0.0, 0.9, _Amount + source * 0.12 * _Amount);
            }

            /// Thickness at a point: above 0 is liquid. trail: how far up a drip's trail it is.
            half Height(float2 p, out half body)
            {
                float bent = p.x + (Noise2(p * float2(0.35, 0.5) + 0.1).g - 0.5) * 0.16;
                float hang = Curtain(bent);
                float down = _Top - p.y;
                // The curtain, rounded and heavy along its lower edge.
                float edge = hang - down;
                body = saturate(edge / 0.05);
                half bead = saturate(1.0 - abs(edge - 0.035) / 0.045) * 0.55;
                float slide = _Time.y * _FlowSpeed;
                float3 flow = FlowVectorLod(p * 0.4 + float2(0, slide * 0.3));
                half folds = FlowNoiseLod(p * float2(0.62, 0.17) + float2(0, slide), flow.xy, flow.z, 0.05, 0.12).r;
                half lumps = Noise2(p * float2(1.25, 0.42) + float2(0.4, slide * 1.8)).g;
                half h = body * (0.18 + folds * 0.75 + (lumps - 0.5) * 0.5) + bead * step(0.0, edge);

                // Drips let go of the edge and run on down.
                half reach = saturate(1.0 - (down - hang) / (0.25 + 1.5 * _Amount));
                half drips = max(Runs(p, 0.085, 1.5, _FlowSpeed * 1.9, 0.2).x, Runs(p + 0.19, 0.04, 0.9, _FlowSpeed * 2.6, 0.7).x * 0.65);
                h = max(h, drips * reach * step(0.01, _Amount) * smoothstep(0.02, 0.2, _Amount) * 0.62);

                // Skin: a web below the edge, torn where it is stretched furthest.
                float2 w = p * float2(0.75, 0.5) + flow.xy * 0.05;
                half web = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, w, 0).b;
                half stretch = saturate(1.0 - (down - hang) / (0.12 + 0.5 * _Amount)) * (1.0 - body);
                h = max(h, smoothstep(0.75 - 0.45 * stretch, 1.0, web) * stretch * _Skin * 0.4);
                return saturate(h);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                float2 p = input.metres;
                half body, h = _Amount > 0.001 ? Height(p, body) : 0;
                // It bulges off the wall, and what hangs lowest sways.
                float sway = sin(_Time.y * 0.9 + p.x * 3.1) * 0.006 * saturate((_Top - p.y) * 0.8);
                float3 pos = input.positionOS.xyz + input.normalOS * (h * _Bulge + sway * h);
                VertexPositionInputs v = GetVertexPositionInputs(pos);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.wall = p;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.alongWS = TransformObjectToWorldDir(input.tangentOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_Amount <= 0.001) discard;
                float2 p = i.wall;
                half body, unused;
                half h = Height(p, body);
                if (h <= 0.015) discard;

                const float e = 0.006;
                half hx = Height(p + float2(e, 0), unused), hy = Height(p + float2(0, e), unused);
                half3 flat = normalize(i.normalWS);
                half3 n = normalize(flat - normalize(i.alongWS) * ((hx - h) / e * 0.045) - half3(0, 1, 0) * ((hy - h) / e * 0.045));
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                half mask = smoothstep(0.015, 0.09, h);

                // What is behind it, bent and stained.
                float2 bend = mul((float3x3)UNITY_MATRIX_V, n - flat).xy * float2(1, UNITY_UV_STARTS_AT_TOP ? -1 : 1);
                half3 behind = SpectralSceneColor(screen, -bend * _Refract, 0.8);
                half thick = h * _Absorb;
                half3 through = exp(-thick * (1.05 - _ThinColor.rgb));
                half3 colour = behind * through;

                half3 light = SampleSH(n);
                half3 glow = 0, shine = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    half3 reach = l.color * l.distanceAttenuation * OnLayer(l);
                    half side = dot(n, l.direction);
                    light += reach * saturate(side * 0.75 + 0.25);
                    // From behind it, or grazing: it glows with it where it is thin.
                    glow += reach * (saturate(-dot(flat, l.direction)) * 0.8 + pow(saturate(dot(-l.direction, view)), 6.0) * 1.5);
                    half aligned = saturate(dot(n, normalize(l.direction + view)));
                    shine += reach * step(0, dot(flat, l.direction)) * (pow(aligned, _Gloss) + 0.045 * pow(aligned, _Gloss * 0.14));
                LIGHT_LOOP_END
            #endif
                light = Roll(light, 1.5);
                half solid = 1.0 - exp(-thick * 1.4);
                half grain = SAMPLE_TEXTURE2D(_DecayTex, sampler_DecayTex, p * float2(0.4, 0.22) + float2(0, _Time.y * _FlowSpeed * 0.4)).g;
                colour += _Color.rgb * (0.8 + grain * 0.5) * light * solid;
                colour += _ThinColor.rgb * (Roll(glow, 0.8) * 0.34 + _Fill.rgb * 2.5) * exp(-thick * 0.9) * (0.4 + 0.6 * mask);
                colour += _Fill.rgb * (0.5 + 0.5 * n.y + grain * 0.3);

                half rim = pow(1.0 - saturate(dot(n, view)), 3.0);
                colour += Roll(shine, 0.8) * _Specular + light * rim * 0.1 * _Specular;
                return half4(max(colour, 0.0) * mask, mask);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
