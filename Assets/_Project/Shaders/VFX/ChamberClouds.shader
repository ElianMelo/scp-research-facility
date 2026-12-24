// Clouds in a chamber's air: a full-screen quad in front of the CCTV camera that walks along each pixel's ray
// through the room (as far as the depth lets it) and gathers what vapour it meets.
//
//   shape      the noise as a volume (slices of it one over the other, each from another place of the texture):
//              billows with depth to them, cut out by an opacity mask that opens as the air gets wetter,
//              frayed by a finer layer.
//   where      in cold air it lies on the floor, in hot air it hangs under the ceiling, in between some of both.
//   light      the chamber's own lamps, and a look a step towards the nearest of them: a billow is bright
//              on that side and dark on the other.
//   the subject keeps a clear way to the camera: what drifts in front of it thins out.
Shader "SCP/VFX/ChamberClouds"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [HideInInspector][NoScaleOffset] _FlowTex ("Flow map", 2D) = "gray" {}
        [HideInInspector][NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [HideInInspector][NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Color ("Vapour", Color) = (0.9, 0.94, 0.97, 1)
        _Shade ("Its own shadow", Color) = (0.34, 0.4, 0.47, 1)
        _Thick ("How thick it is (1/m)", Range(0, 8)) = 1.7
        _Most ("The most it ever hides", Range(0, 1)) = 0.8
        _Amount ("Amount", Range(0, 1)) = 0
        _Low ("On the floor (1) or under the ceiling (0)", Range(0, 1)) = 0.5
        [HideInInspector] _RoomFrom ("Chamber, from", Vector) = (-3.5, 0, -3.5, 0)
        [HideInInspector] _RoomTo ("Chamber, to", Vector) = (3.5, 3.6, 3.5, 0)
        [HideInInspector] _Lamp ("Lamp", Vector) = (0, 3, 0, 0)
        [HideInInspector] _Clear ("Subject", Vector) = (0, 0.7, 0, 1.25)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-90" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ChamberClouds"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "VfxCore.hlsl"

            half4 _Color, _Shade;
            half _Thick, _Most, _Amount, _Low;
            float4 _RoomFrom, _RoomTo;   // the chamber's corners
            float4 _Lamp;                // the lamp that shapes them
            float4 _Clear;               // the subject; w: how wide its clear way is

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.002 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            half4 At(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv, 1.0); }

            /// The noise at a point of space: scale is how many times it repeats in a metre, slices how many layers a metre has.
            half Volume(float3 p, float scale, float slices)
            {
                float y = p.y * slices, n = floor(y), f = y - n;
                f = f * f * (3.0 - 2.0 * f);
                const float2 step_ = float2(0.379, 0.617);
                return lerp(At(p.xz * scale + n * step_).r, At(p.xz * scale + (n + 1.0) * step_).r, f);
            }

            /// How much vapour hangs at a point.
            half Vapour(float3 p, bool frayed)
            {
                float t = _Time.y;
                float3 q = p + float3(t * 0.07, t * lerp(0.05, -0.02, _Low), t * 0.045);
                half big = (Volume(q, 0.13, 1.1) - 0.5) * 1.75 + 0.5;
                if (frayed) big += (Volume(q.yzx + t * 0.03, 0.36, 2.9) - 0.5) * 0.6;
                float h = saturate((p.y - _RoomFrom.y) / (_RoomTo.y - _RoomFrom.y));
                // Two banks, one under the ceiling and one on the floor, with the room between them to be seen.
                half deck = max(smoothstep(0.4, 0.9, h) * saturate((1.0 - _Low) * 2.0), smoothstep(0.45, 0.05, h) * saturate(_Low * 2.0));
                half open_ = lerp(1.0, 0.47, _Amount);
                return smoothstep(open_, open_ + 0.32, big + (deck - 0.55) * 0.42) * (0.3 + 0.7 * deck);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 to = ScenePosition(screen, raw), eye = _WorldSpaceCameraPos;
                float3 way = to - eye;
                float far = IsSky(raw) ? 30.0 : length(way);
                way = normalize(way);
                // Only inside the room.
                float3 a = (_RoomFrom.xyz - eye) / way, b = (_RoomTo.xyz - eye) / way;
                float3 near3 = min(a, b), far3 = max(a, b);
                float from = max(max(near3.x, near3.y), max(near3.z, 0.35)), upTo = min(min(far3.x, far3.y), min(far3.z, far));
                if (upTo <= from) discard;

                const int Steps = 26;
                float step_ = (upTo - from) / Steps;
                float jitter = frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(0.06711056, 0.00583715)))) * step_;
                float3 toSubject = _Clear.xyz - eye;
                float subjectFar = length(toSubject);
                toSubject /= max(subjectFar, 1e-3);
                half3 gathered = 0;
                half through = 1;
                [loop] for (int k = 0; k < Steps; k++)
                {
                    float d = from + jitter + step_ * k;
                    float3 p = eye + way * d;
                    half much = Vapour(p, true);
                    // A clear way to the subject.
                    float along = dot(p - eye, toSubject);
                    float aside = length(p - eye - toSubject * along);
                    much *= lerp(0.16, 1.0, max(smoothstep(0.35, 1.0, aside / max(_Clear.w, 0.05)), step(subjectFar + 0.6, along)));
                    // Nothing right before the lens.
                    much *= smoothstep(0.35, 1.6, d);
                    if (much < 0.004) continue;
                    half ahead = Vapour(p + normalize(_Lamp.xyz - p) * 0.42, false);
                    half lit = saturate(0.5 + (much - ahead) * 1.5);
                    half3 light = Roll(VolumeLighting(p, screen) * 1.7 + 0.05, 1.3);
                    half3 c = lerp(_Shade.rgb, _Color.rgb, lit) * light;
                    half stop = 1.0 - exp(-much * _Thick * step_);
                    gathered += c * stop * through;
                    through *= 1.0 - stop;
                    if (through < 0.02) break;
                }
                half hidden = 1.0 - through;
                half keep = min(hidden, _Most) / max(hidden, 1e-3);
                return half4(gathered * keep, hidden * keep);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
