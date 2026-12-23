// The dark come into the control room (RoomAfflictions): nine tenths of all light is gone, the halls first, then the
// room, in from its corners. The lamps are turned down by the script; this takes the rest, as something
// that is there and not only a lack of light. It takes away from what has been drawn and adds nothing (the frost, the
// coals and the glass are drawn after it, by what light is left). The lights of the controls, the monitor and
// the countermeasure station burn on through it (stencil), and there is some light by the desk from the monitor.
//   the front    tongues of it feel their way along the walls ahead of it (panning noise).
//   the beam     the flashlight holds it off; it closes in again round the edge of the beam, and is never still there.
//   _Amount  0 nothing, 1 all of the room.
Shader "SCP/Anomaly/Darkness"
{
    Properties
    {
        _Amount ("Amount", Range(0, 1)) = 0
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Ferns, cracks, blisters, specks", 2D) = "black" {}
        _Reach ("Reach at full amount (m)", Float) = 8
        _Band ("From the first of it to the dark (m)", Float) = 1.6
        _Rough ("Raggedness of the front (m)", Range(0, 4)) = 1.3
        _Share ("Which of the four places it comes in by are its own", Vector) = (1, 1, 1, 1)
        _Panes ("The windows (1), or all the rest (0)", Float) = 0
        _Left ("What it leaves in the room", Range(0, 1)) = 0.3
        _LeftOut ("What it leaves in the halls", Range(0, 1)) = 0.1
        _Paint ("How bright the paint is taken to be", Range(0.02, 1)) = 0.13
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-92" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Darkness"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha, Zero One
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
                half _Amount, _Reach, _Band, _Rough, _Left, _LeftOut, _Paint;
            CBUFFER_END

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = _Amount > 0.001 ? ScreenQuad(i.uv) : float4(2, 2, 2, 1);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                float raw;
                float3 p = ScenePosition(screen, raw);
                half halls = IsSky(raw) ? 1.0 : smoothstep(0.02, 0.4, Outside(p));
                // The panes give back some of what is behind them, undarkened: over them it is done again.
                if (_Panes > 0.5 && halls < 0.99) discard;
                half dark = 0, wisps = 0;
                Surface s;
                if (halls < 0.99 && Find(i.positionCS, _Amount, _Reach, _Band, _Rough, _Share, _Paint, s))
                {
                    // It feels its way: long tongues along the walls, drawn back and put out again.
                    half feel = PanningNoise(s.uv, float4(0.35, 0.35, 0.03, 0.012), float4(1.1, 1.1, -0.05, 0.03), 0.7);
                    dark = smoothstep(-0.3, 0.85, s.age + (feel - 0.4) * 1.5);
                    // The monitor's light on the desk, and the operator's own hands.
                    dark *= 1.0 - 0.5 * s.desk;
                    dark *= lerp(0.6, 1.0, smoothstep(0.5, 1.5, s.far));
                    wisps = dark * (1.0 - dark) * feel;
                }
                dark = lerp(dark, 1.0, halls * smoothstep(0.02, 0.4, _Amount));
                if (dark < 0.002) discard;

                // The flashlight.
                half beam = 0;
                if (_TorchAt.w > 0.01 && !IsSky(raw))
                {
                    float3 to = p - _TorchAt.xyz;
                    float metres = length(to);
                    half cone = dot(to / metres, _TorchWay.xyz);
                    float2 swirl = float2(_Time.y * 0.11, -_Time.y * 0.07);
                    half stir = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, screen * float2(1.7, 1.0) + swirl, 0).g - 0.5;
                    half open_ = 1.0 - _TorchWay.w;
                    beam = smoothstep(open_ * 1.05, open_ * 0.35, 1.0 - cone + stir * open_ * 0.7) * _TorchAt.w * smoothstep(9.0, 3.0, metres);
                }
                half left = lerp(lerp(_Left, _LeftOut, halls), 1.0, beam);
                half keep = lerp(1.0, left, dark);
                return half4(half3(0.010, 0.012, 0.015) * wisps, keep);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
