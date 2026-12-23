// The control room as a furnace (RoomAfflictions): the paint browns, blisters and chars outwards from where the
// heat comes through, what is under the char glows, plate by plate, and the air shakes in front of all of it.
// Read as a stack:
//   shimmer      the room's own picture bent by noise that rises (UV distortion).
//   scorch       browned, then blistered (VFX_Crystal), then black, an ash of grey on it here and there.
//   coals        VFX_Decay's flakes are plates of crust, each with a temperature of its own that drifts; the seams
//                between them are hotter, in patches and never as one net. Blackbody gives the colour of it.
//   incandescent close to where it comes in the wall itself is at red heat, with the crust thin on it.
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/HotWalls"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 6.5
        _Band ("From brown to black (m)", Float) = 1.5
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.9
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Glow ("How hot it gets", Range(0, 2)) = 1
        _Shimmer ("How far the air bends what is behind it (m)", Range(0, 0.05)) = 0.012
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-87" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HotWalls"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Walls.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Share;
                float _Panes;
                half _Amount, _Reach, _Band, _Rough, _Glow, _Shimmer, _Paint;
            CBUFFER_END

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s) || abs(s.pane - _Panes) > 0.5) discard;
                float t = _Time.y;
                half4 broad = Noise(s.uv + 0.37, 0.5), rough = Noise(s.uv, 1.9), small = Noise(s.uv + 0.11, 5.3);
                half warm = smoothstep(-0.45, 0.5, s.age), open_ = 1.0 - s.pane;

                // ------------------------------------------------ the air shakes, upwards
                float2 rise = float2(0.0, -t * 0.42);
                float2 wave = float2(Noise(s.uv * float2(1.5, 0.7) + rise, 1.0).r, Noise(s.uv * float2(1.2, 0.8) + rise * 1.3 + 0.4, 1.0).g) - 0.5;
                wave += (float2(Noise(s.uv * float2(1.5, 0.7) + rise * 2.1, 3.7).g, Noise(s.uv + rise * 1.7 + 0.2, 3.1).r) - 0.5) * 0.45;
                float2 bent = WorldToScreen(s.p + (s.across * wave.x + s.along * wave.y * 0.6) * _Shimmer * 2.0 * warm * (0.6 + 0.25 * s.far));
                half3 seen = SampleSceneColor(lerp(s.screen, saturate(bent), 1.0 - 0.8 * s.work));
                colour = seen;
                cover = warm * 0.9 * open_;

                // ------------------------------------------------ scorched
                half facingUp = lerp(1.0, 0.55, s.ground);
                half browned = smoothstep(-0.3, 0.35, s.age) * facingUp, charred = smoothstep(0.45, 1.35, s.age + (rough.r - 0.5) * 0.9 + (broad.g - 0.5) * 0.9) * (1.0 - s.work) * lerp(1.0, 0.8, s.ground);
                half blister = Crystal(s.uv + 0.6, 1.2).b, blisterUp = Crystal(s.uv + float2(0.6, 0.61), 1.2).b;
                half swells = smoothstep(0.42, 0.85, blister) * smoothstep(-0.15, 0.25, s.age) * (1.0 - charred);
                half3 burnt = seen * lerp(half3(0.92, 0.72, 0.5), half3(0.4, 0.23, 0.14), browned * (0.7 + 0.5 * rough.g));
                burnt *= 1.0 + clamp((blister - blisterUp) * 6.0, -0.55, 1.1) * swells;
                Lay(burnt, browned * 0.95 * open_);

                // ------------------------------------------------ crust, and what glows under it
                half4 plate = Decay(s.uv + (wave * 0.004), 0.62);
                half slope = Decay(s.uv + float2(0, 0.012), 0.62).a - plate.a;
                half grain = small.r * 0.5 + rough.a * 0.6;
                half3 crust = half3(0.045, 0.036, 0.031) * (0.45 + 1.1 * grain) * (1.0 + clamp(slope * 9.0, -0.6, 1.3));
                half ash = smoothstep(0.52, 0.78, broad.g * 0.5 + grain * 0.6) * (0.35 + 0.65 * s.ground);
                crust = lerp(crust, half3(0.33, 0.3, 0.27) * (0.6 + 0.6 * small.r), ash * 0.5);
                Lay(crust * (s.light + 0.06), charred * open_);

                half heat = smoothstep(0.5, 2.9, s.age) * _Glow * facingUp * open_ * (1.0 - s.work) * (1.0 - 0.85 * s.desk);
                if (heat > 0.004)
                {
                    // Slow waves of it come through the wall, as over a bed of coals.
                    half drift = PanningNoise(s.uv, float4(0.42, 0.42, 0.012, 0.04), float4(0.95, 0.95, -0.02, 0.05), 0.3);
                    half breath = 0.86 + 0.14 * sin(t * 1.3 + s.wide * 9.0);
                    half own = plate.b, alight = smoothstep(0.4, 0.68, broad.r * 0.55 + drift * 0.6);
                    half seam = exp(-plate.a * 26.0) * smoothstep(0.3, 0.55, broad.g * 0.5 + rough.r * 0.45 + heat * 0.2);
                    half inner = smoothstep(0.72, 1.15, own + alight * 0.4) * alight;
                    half core = smoothstep(2.4, 4.2, s.age) * s.wall * smoothstep(0.42, 0.66, broad.r);
                    half temper = heat * breath * max(seam * (0.36 + 0.36 * alight), inner * 0.4) * (0.72 + 0.45 * grain);
                    temper = max(temper, core * breath * (0.27 + 0.2 * drift - 0.2 * smoothstep(0.4, 0.7, grain)) * _Glow);
                    // Red first, and never white: it is a wall, not a lamp.
                    colour += Blackbody(min(temper, 0.5)) * 1.35;
                    // It lights what is beside it.
                    colour += half3(1.0, 0.24, 0.05) * heat * (0.02 + 0.05 * alight) * breath;
                }

                // ------------------------------------------------ the windows soot over from the top
                half soot = s.pane * smoothstep(0.1, 1.2, s.age + (s.p.y - 1.5) * 0.5 + (broad.r - 0.5) * 1.6);
                Lay(half3(0.03, 0.022, 0.018) * (0.5 + rough.r) + half3(0.35, 0.08, 0.015) * warm * smoothstep(0.35, 0.8, rough.g) * 0.14, soot * 0.72);

                half alpha = cover * smoothstep(-0.45, -0.2, s.age) * lerp(Unlit(s.still), 1.0, s.pane);
                alpha *= lerp(0.8, 1.0, s.inside) * (1.0 - smoothstep(10.0, 16.0, s.far));
                return half4(max(colour, 0.0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
