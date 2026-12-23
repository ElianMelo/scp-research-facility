// The control room under black water (RoomAfflictions, RoomFlood): it comes up through the floor in puddles, joins, and
// stands round the desk, out into the halls as well. Nothing is modelled: where the eye's ray goes through the water's
// level before it meets the room, there is water. Read as a stack:
//   depth      what is under it is lost in it by how much water lies in front of it.
//   ripples    slow swell from two panning noises, and rings where somebody steps who is not to be seen (_FloodRings).
//   mirror     the room in it, filmed from under the floor through the water's own level (RoomFlood), which is drawn
//              with whoever stands in the room there and not above it.
//   edges      a bright line where it meets something, that something wet a little way up, and the lamps dancing on it.
//   _Amount  0 nothing, 1 as deep as it gets. No stencil: whatever stands in it has its feet under water.
Shader "SCP/Anomaly/Flood"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("As deep as it gets (m)", Float) = 0.46
        _Band ("Unused", Float) = 1
        _Share ("Unused", Vector) = (1, 1, 1, 1)
        _Murk ("What a metre of it takes", Float) = 7.5
        _Body ("Its own colour", Color) = (0.03, 0.028, 0.02, 1)
        _Swell ("Swell", Range(0, 0.3)) = 0.1
        _Mirror ("How much it mirrors looked straight into", Range(0, 1)) = 0.42
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-58" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Flood"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha, Zero One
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

            #include "Walls.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Share;
                half4 _Body;
                half _Amount, _Reach, _Band, _Murk, _Swell, _Mirror, _Paint;
            CBUFFER_END

            #define RINGS 10
            // Set for all by RoomFlood.
            float _FloodLevel;                                        // where it stands (m)
            float4 _FloodRings[RINGS];                                // x, z of each, when it began (_Time.y), how strong
            TEXTURE2D(_FloodTex); SAMPLER(sampler_FloodTex);
            float4x4 _FloodView;
            float4 _FloodState;                                       // x: how much the mirror shows, y: 1 once it has filmed anything

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            // From a blurred picture of the noise: its grain would tear what is mirrored to shreds instead of bending it.
            half4 Slow(float2 q, float level) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q, level); }

            float Height(float2 q)
            {
                return Slow((q + float2(0.031, 0.019) * _Time.y) * 0.32, 4.5).g * 0.62 + Slow((q - float2(0.043, 0.027) * _Time.y + 0.37) * 0.83, 5.0).r * 0.28;
            }

            /// The slope of the water there: the swell, and the rings.
            float2 Slope(float2 q)
            {
                const float e = 0.07;
                float h = Height(q);
                float2 slope = float2(Height(q + float2(e, 0)) - h, Height(q + float2(0, e)) - h) / e * _Swell;
                [loop] for (int k = 0; k < RINGS; k++)
                {
                    float age = _Time.y - _FloodRings[k].z;
                    if (_FloodRings[k].w <= 0.0 || age < 0.0 || age > 6.0) continue;
                    float2 d = q - _FloodRings[k].xy;
                    float r = length(d), front = 0.05 + age * 0.42, off = r - front;
                    // A train of them behind the first, dying as it widens.
                    float wave = cos(off * 58.0) * exp(-max(off, 0.0) * 42.0) * exp(min(off, 0.0) * 5.0) * exp(-age * 0.75) / (1.0 + r * 1.6);
                    slope += d / max(r, 1e-3) * wave * _FloodRings[k].w * 0.13;
                }
                return slope;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw), eye = _WorldSpaceCameraPos, to = p - eye;
                float metres = length(to);
                float3 way = to / metres;
                bool open_ = IsSky(raw);
                if (open_) metres = 1e3;
                float t = way.y < -1e-3 ? (_FloodLevel - eye.y) / way.y : 1e4;
                float up = p.y - _FloodLevel;
                float pixel = 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y);

                if (t >= metres || t <= 0.0)
                {
                    // ------------------------------------------------ above it: wet, and the lamps thrown up off it
                    if (open_ || up > 1.1 || _FloodLevel < 0.03) discard;
                    texels = metres * pixel * 512.0;
                    half away = 1.0 - Box(p, _WorkCentre.xyz, _WorkHalf.xyz, 0.12);
                    float3 n = SceneNormal(screen, p), across, along;
                    float2 uv = PlanarMetres(p, n, across, along);
                    half wet = smoothstep(0.03 + 0.07 * Noise(uv, 1.3).g, 0.0, up) * away;
                    float2 drift = Noise(uv + _Time.y * float2(0.05, 0.03), 0.7).rg - 0.5;
                    half ridge = 1.0 - abs(Noise(uv * float2(1.0, 0.6) + drift * 0.35 - _Time.y * float2(0.02, 0.05), 1.15).r - 0.5) * 2.0;
                    half dance = pow(saturate(ridge), 14.0) * exp(-up * 3.4) * away * saturate(_FloodLevel * 6.0) * step(n.y, 0.7) * smoothstep(9.0, 5.0, metres);
                    half3 still = SampleSceneColor(screen);
                    return half4(still * dance * 0.85 * Unlit(still), 1.0 - 0.5 * wet);
                }

                float3 q = eye + way * t;
                texels = t * pixel * 512.0 / max(0.25, -way.y);
                // The floor isn't level: it stands in the low places first.
                half4 broad = Noise(q.xz, 0.34);
                float deep = _FloodLevel - (broad.r * 0.7 + Noise(q.xz + 0.3, 1.1).g * 0.3) * 0.055;
                half cover_ = smoothstep(0.0, 0.006, deep);
                if (cover_ < 0.004) discard;

                float2 slope = Slope(q.xz) * saturate(deep * 24.0);
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                half facing = saturate(dot(n, -way));
                half mirrors = lerp(_Mirror, 1.0, pow(1.0 - facing, 3.0));

                // ------------------------------------------------ in it
                float through = metres - t;
                half3 passes = exp(-through * _Murk * half3(1.0, 1.04, 1.2));
                half3 still = SampleSceneColor(screen);
                half3 light = LightThere(screen, still, _Paint);
                half3 body = _Body.rgb * (light * 0.6 + 0.02) * (1.0 - passes);

                // ------------------------------------------------ on it
                float3 at = q + float3(-slope.x, 0, -slope.y) * 0.55;
                float4 clip = mul(_FloodView, float4(at, 1));
                float2 seen = clip.xy / max(clip.w, 1e-3) * 0.5 + 0.5;
                half2 inside = smoothstep(0.0, 0.05, seen) * smoothstep(0.0, 0.05, 1.0 - seen);
                half3 room = SAMPLE_TEXTURE2D_LOD(_FloodTex, sampler_FloodTex, saturate(seen), 0).rgb;
                room = lerp(light * 0.02, room, inside.x * inside.y * step(0.05, clip.w) * _FloodState.y) * _FloodState.x;

                half3 glint = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = q;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, q);
                    glint += l.color * l.distanceAttenuation * OnLayer(l) * pow(saturate(dot(n, normalize(l.direction - way))), 3500.0) * 5.0;
                LIGHT_LOOP_END
                glint = Roll(glint, 0.8);
            #endif

                // Dust and flakes of paint that drift on it, and a skin of something.
                half speck = smoothstep(0.62, 0.9, Crystal(q.xz + float2(0.011, 0.007) * _Time.y, 0.9).a) * smoothstep(0.35, 0.65, broad.g);
                half skin = smoothstep(0.5, 0.75, Noise(q.xz + slope * 0.4 + float2(0.006, -0.009) * _Time.y, 0.6).r) * 0.12;
                // Where it meets a wall, a leg of the desk.
                half edge = exp(-through * 46.0) * (0.35 + 0.65 * saturate(1.0 - abs(slope.x + slope.y) * 3.0));

                half3 colour = (room * mirrors * (1.0 - speck) + glint + body) * cover_;
                colour += (speck * 0.32 + skin * 0.12 + edge * 0.16) * light * cover_;
                half keep = Luma(passes) * (1.0 - mirrors * 0.9) * (1.0 - speck * 0.6) * (1.0 - 0.3 * edge);
                return half4(max(colour, 0.0), lerp(1.0, keep, cover_));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
