// The control room breathing (RoomAfflictions): each stretch of wall swells into the room and sinks back, with ribs and
// a breastbone standing out through the paint when it is full. Nothing is moved: the height of the wall is known at every
// point, so the picture of the paint is shifted by it (parallax), stretched over it, and lit again by the room's lamps
// from its slope. Read as a stack:
//   swell      a slow bulge between one post and the next, each a little later than the one before it.
//   ribs       ridges that curve down and away from the breastbone, sharp only when the wall is full.
//   skin       where it is stretched thinnest the paint lets a light through that is red, with veins across it.
//   cracks     the paint gives over the ribs, and is damp.
//   _RoomBreath x: how full it is, -1 to 1; y: seconds it has been breathing (the script's, which makes the sound of it).
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/BreathingWalls"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 7
        _Band ("From still to breathing (m)", Float) = 1.6
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.2
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Swell ("How far it comes into the room (m)", Range(0, 0.3)) = 0.17
        _Ribs ("How far the ribs stand out (m)", Range(0, 0.1)) = 0.04
        _Skin ("Through it, where it is thin", Color) = (0.5, 0.25, 0.18, 1)
        _Vein ("Veins", Color) = (0.13, 0.014, 0.03, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-91" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BreathingWalls"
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "Walls.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Share;
                half4 _Skin, _Vein;
                half _Amount, _Reach, _Band, _Rough, _Swell, _Ribs, _Paint;
            CBUFFER_END

            float4 _RoomBreath;
            #define PANEL 1.55

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            /// How full a stretch of wall is now, 0 to 1: in quickly, held, and slowly out.
            half Full(float n)
            {
                float t = _RoomBreath.y - Hash1(n * 2.3) * 0.9;
                half b = 0.5 - 0.5 * cos(t);
                return lerp(b * b, sqrt(b), 0.55);
            }

            /// The height of the wall at a point (m), and how much of it is rib.
            float Height(float2 q, half full, float ceiling, out half rib)
            {
                float x = q.x, y = q.y / max(_RoomTop, 1.0);
                half held = saturate(1.0 - pow(abs(x) / (PANEL * 0.5), 2.6)) * saturate(1.0 - pow(abs(y * 2.0 - 1.0), 5.0));
                // Ribs on both sides of a breastbone, the lower ones shorter.
                float ax = abs(x), along = q.y + 0.62 * pow(ax, 1.35);
                half wave = 0.5 + 0.5 * cos(along / 0.205 * 6.2832);
                half cage = smoothstep(0.62, 0.5, ax + 0.22 * smoothstep(1.35, 0.75, q.y)) * smoothstep(0.62, 0.8, q.y) * smoothstep(2.2, 2.02, q.y);
                rib = pow(wave, 1.7) * cage * smoothstep(0.02, 0.07, ax);
                half bone = exp(-ax * ax / 0.0011) * (0.75 + 0.25 * cos(q.y / 0.205 * 6.2832 + 1.0)) * smoothstep(0.75, 0.95, q.y) * smoothstep(2.15, 1.95, q.y);
                rib = max(rib, bone * 0.9);
                // The skin sinks between them as it is drawn tight.
                return held * (_Swell * (full - 0.18) + _Ribs * rib * (0.25 + 0.75 * full) - 0.012 * cage * full);
            }

            half4 frag(Varyings i) : SV_Target
            {
                Surface s;
                if (!Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s) || s.pane > 0.5) discard;
                // The walls and nothing that hangs or stands on them.
                half face = s.wall * smoothstep(0.26, 0.2, s.outside) * smoothstep(-0.07, -0.04, s.outside) * (1.0 - Doorway(s.p)) * (1.0 - smoothstep(_RoomTop - 0.03, _RoomTop, s.p.y));
                half grown = smoothstep(-0.35, 0.9, s.age);
                if (face * grown < 0.004) discard;

                float n = floor(s.uv.x / PANEL), h0 = 0;
                float2 q = float2((frac(s.uv.x / PANEL) - 0.5) * PANEL, s.p.y);
                half full = Full(n), rib, ignored;
                h0 = Height(q, full, _RoomTop, rib);
                // Seen from the side it covers more of what is behind it: two steps towards the eye along the wall.
                float3 lean = s.view - s.normal * dot(s.view, s.normal);
                float2 step_ = float2(dot(lean, s.across), dot(lean, s.along)) / max(dot(s.view, s.normal), 0.35);
                float2 at = q - step_ * h0 * grown;
                h0 = Height(at, full, _RoomTop, rib);
                at = q - step_ * h0 * grown;
                h0 = Height(at, full, _RoomTop, rib);
                const float e = 0.012;
                float2 up = float2(Height(at + float2(e, 0), full, _RoomTop, ignored) - Height(at - float2(e, 0), full, _RoomTop, ignored),
                    Height(at + float2(0, e), full, _RoomTop, ignored) - Height(at - float2(0, e), full, _RoomTop, ignored)) / (2.0 * e) * grown * face;

                // ------------------------------------------------ the paint, over it
                float2 shift = (at - q) + up * -0.02;
                float3 source = s.p + s.across * shift.x + s.along * shift.y;
                float2 from = WorldToScreen(source);
                half3 paint = s.still;
                if (all(from > 0.001) && all(from < 0.999))
                {
                    float raw;
                    float3 there = ScenePosition(from, raw);
                    if (distance(there, source) < 0.1) paint = SampleSceneColor(from);
                }
                half4 rough = Noise(s.uv + shift, 1.9), broad = Noise(s.uv + 0.37, 0.5), small = Noise(s.uv + shift, 6.1);
                float3 slope = s.across * up.x + s.along * up.y + (s.across * (small.r - 0.5) + s.along * (small.g - 0.5)) * 0.22 * grown;
                half3 glint;
                half3 bumped = normalize(s.normal - slope * 1.25);
                half relit = Relit(s, bumped, 70.0, glint);
                // Most of the light in here comes down: what faces the floor is dark, whichever lamps are left.
                relit *= clamp(1.0 + bumped.y * 1.7, 0.22, 2.1);
                colour = lerp(s.still, paint, grown) * lerp(1.0, relit, grown);
                cover = 1.0;

                // ------------------------------------------------ thin
                half tight = saturate(rib * (0.35 + 0.75 * full) + 0.28 * full) * grown;
                half vein = smoothstep(0.5, 0.95, Crystal(s.uv + shift + (rough.rg - 0.5) * 0.05, 0.5).g) * smoothstep(0.3, 0.65, broad.g);
                half thick = 1.0 - 0.8 * rib;
                half3 through = lerp(_Skin.rgb, _Vein.rgb, saturate(vein * 0.85 + thick * 0.35)) * (0.75 + 0.5 * rough.a);
                Lay(through * s.light * relit, saturate(tight * 0.5 + 0.3 * grown * smoothstep(0.42, 0.68, broad.r)) * 0.7);
                // It isn't lit from the room only: something warm is behind it when it is full.
                colour += _Skin.rgb * tight * (1.0 - vein * 0.7) * 0.016 * (0.3 + full);
                half split = smoothstep(0.88, 1.05, Crystal(s.uv + shift, 1.15).g * 0.75 + tight * 0.42) * tight;
                Lay(half3(0.05, 0.006, 0.006) * (s.light + 0.04), split * 0.85);
                colour += glint * (0.12 + 0.4 * tight) * smoothstep(0.35, 0.6, rough.g) * grown;
                // Dark where it goes back from the posts.
                colour *= 1.0 - 0.35 * grown * smoothstep(PANEL * 0.42, PANEL * 0.5, abs(q.x)) * (0.4 + 0.6 * full);

                return half4(max(colour, 0.0), face * smoothstep(-0.45, -0.2, s.age) * Unlit(s.still));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
