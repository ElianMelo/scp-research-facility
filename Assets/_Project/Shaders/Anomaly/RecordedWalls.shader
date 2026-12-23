// The control room as a recording of itself (RoomAfflictions): block by block its surfaces turn into a bad picture of
// what they were a moment ago. The picture is a real one (RoomRecording films the room from the operator's eyes a few
// times a second, sticks, and skips) laid back on the surfaces it was taken of, in squares that stay on the wall when
// the head turns. Read as a stack:
//   cells      a hand's breadth is a dozen of them; each has one brightness, in steps, held for a twelfth of a second.
//   the tape   lines, noise, a bright bar that rolls down the room, bursts in which whole rows are dragged sideways.
//   dropouts   blocks with nothing on them: black, and snow.
//   the front  it comes in blocks as well, some of them early.
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/RecordedWalls"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 7
        _Band ("From the first blocks to all of them (m)", Float) = 1.3
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.6
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Cell ("One square of it (m)", Range(0.005, 0.05)) = 0.0165
        _Tone ("Its colour", Color) = (0.72, 1.0, 0.8, 1)
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-85" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RecordedWalls"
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
                half4 _Tone;
                half _Amount, _Reach, _Band, _Rough, _Cell, _Paint;
            CBUFFER_END

            // What was filmed, and from where (set for all by RoomRecording). x of the state: how badly it is tracking now.
            TEXTURE2D(_RecordTex); SAMPLER(sampler_RecordTex);
            float4x4 _RecordView;
            float4 _RecordState;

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
                float tick = floor(_Time.y * 12.0);

                // Squares on the surface, never so small that they shimmer.
                float cell = _Cell * exp2(max(0.0, ceil(log2(s.pixel * 2.6 / _Cell))));
                float2 at = floor(s.uv / cell);
                // It comes in blocks.
                float2 block = floor(s.uv / float2(0.4, 0.2)), piece = floor(s.uv / float2(0.1, 0.066));
                half early = Hash2(block * 1.3 + 3.1) * 0.7 + Hash2(piece + 7.7) * 0.3;
                half on = step(early * 0.8, s.age) * (1.0 - step(0.5, s.work));
                // On its edge it is not sure of itself yet.
                on *= step(smoothstep(0.35, -0.1, s.age - early * 0.8) * 0.5, Hash2(piece + tick * 3.7));
                if (on < 0.5) discard;

                // ------------------------------------------------ the tape drags
                float row = at.y;
                half burst = step(0.8 - 0.55 * _RecordState.x, SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(row * 0.0085, tick * 0.137), 0).r);
                float drag = burst * (Hash2(float2(floor(row / 3.0), tick)) - 0.35) * (0.1 + 0.3 * _RecordState.x);
                float2 centre = (at + 0.5) * cell;
                float3 p = s.p + s.across * (centre.x - s.uv.x + drag) + s.along * (centre.y - s.uv.y);

                float4 clip = mul(_RecordView, float4(p, 1));
                float2 seen = clip.xy / max(clip.w, 1e-3) * 0.5 + 0.5;
                half filmed = step(0.05, clip.w) * step(0.0, min(min(seen.x, seen.y), min(1.0 - seen.x, 1.0 - seen.y)));
                half3 then_ = SAMPLE_TEXTURE2D_LOD(_RecordTex, sampler_RecordTex, saturate(seen), 0).rgb;
                half3 now_ = SampleSceneColor(saturate(WorldToScreen(p)));
                half bright = Luma(Roll(lerp(now_, then_, filmed), 0.9));

                // ------------------------------------------------ and is a bad one
                half hiss = Hash2(at + tick * float2(5.3, 9.1));
                bright = pow(max(bright, 0.0), 0.72) * 1.05 + 0.018;
                bright += (hiss - 0.5) * (0.07 + 0.12 * (1.0 - filmed) + 0.1 * burst);
                bright = floor(max(bright, 0.0) * 14.0 + 0.5) / 14.0;
                half lines = fmod(abs(row), 2.0) < 0.5 ? 1.0 : 0.66;
                half bar = exp(-abs(frac(s.p.y * 0.36 + _Time.y * 0.11) - 0.5) * 22.0);
                bright = bright * lines + bar * (0.03 + 0.05 * hiss);
                half3 picture = bright * bright * _Tone.rgb * lerp(half3(1, 1, 1), half3(1.15, 1, 0.82), burst);

                // Blocks where there is nothing on the tape at all.
                float hold = floor(_Time.y * (0.7 + Hash2(block) * 1.6) + Hash2(block + 1.9) * 9.0);
                half lost = step(1.0 - 0.07 - 0.13 * saturate(s.age * 0.4) - 0.2 * _RecordState.x, Hash2(block * 2.1 + hold));
                half snow = step(0.86, hiss) * (0.12 + 0.3 * Hash2(at * 1.7 + tick));
                picture = lerp(picture, snow * _Tone.rgb + half3(0.002, 0.003, 0.003), lost);
                // Its own light, as a screen has.
                picture += _Tone.rgb * 0.006;

                half alpha = smoothstep(-0.45, -0.2, s.age) * lerp(Unlit(s.still), 1.0, s.pane) * lerp(0.75, 1.0, s.inside) * (1.0 - smoothstep(10.0, 16.0, s.far));
                return half4(picture, alpha * lerp(1.0, 0.8, s.pane));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
