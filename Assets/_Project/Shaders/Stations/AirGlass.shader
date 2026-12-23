// The sight glass of the thermal room's AIR BALANCE (AirBalanceStation): the duct behind it with its fan,
// a lamp behind the fan in the colour of the air's warmth, and on the glass what is wrong with the air:
//   too cold   frost ferns close in from the rim;
//   too hot    the air swims, and glows from below;
//   too damp   the glass mists over and drops run down it;
//   too dry    dust blows past, settles in the bottom, and static cracks across.
Shader "SCP/Stations/AirGlass"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Crystals", 2D) = "black" {}
        _Signs ("Cold, hot, damp, dry", Vector) = (0, 0, 0, 0)
        _Air ("Warmth, dampness", Vector) = (0.5, 0.5, 0, 0)
        _Shown ("Signs up", Float) = 0
        _Gone ("Cleared", Float) = 0
        _Draw ("The fan's turn", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Station.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Signs, _Air;
                float _Shown, _Gone, _Draw;
            CBUFFER_END

            // Drops that run: where each bends the view, and how much of one is here.
            float3 Drops(float2 p, float seed, float2 grid)
            {
                float2 g = p * grid;
                g.x += seed * 3.7;
                float column = floor(g.x);
                float pace = 0.25 + 0.7 * Hash1(column + seed);
                g.y += _Time.y * pace + Hash1(column * 1.7 + seed) * 9.0;
                float2 cell = float2(column, floor(g.y)), f = frac(g) - 0.5;
                float h = Hash2(cell + seed);
                if (h < 0.3) return 0;
                float2 c = float2((h - 0.6) * 0.7 + sin(g.y * 5.0 + h * 20.0) * 0.07, -0.25);
                float2 q = float2(f.x - c.x, (f.y - c.y) * grid.x / grid.y);
                q.y *= q.y > 0 ? 0.72 : 1.0;
                float size = 0.12 + 0.13 * h;
                float drop = smoothstep(size, size * 0.6, length(q));
                float trail = smoothstep(0.075, 0.03, abs(f.x - c.x)) * step(c.y, f.y) * smoothstep(0.5, -0.1, f.y);
                return float3(q / size * drop, max(drop, trail * 0.8));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.at;
                float r = length(p);
                clip(1.0 - r);
                half4 sign = _Signs * saturate(_Shown * 1.6);
                half cold = sign.x, hot = sign.y, damp = sign.z, dry = sign.w;
                float t = _Time.y;

                // What bends the view of the duct: hot air, and drops on the glass.
                float2 swim = DistortionVector(p, float4(0.5, 0.3, 0.03, -0.45), 1.3) * 0.26 + float2(sin(p.y * 8.0 - t * 6.0 + sin(p.x * 4.0 + t)), 0) * 0.05;
                float3 run = damp > 0.01 ? Drops(p, 1.0, float2(2.5, 1.0)) : 0, small = damp > 0.01 ? Drops(p, 5.0, float2(4.6, 1.8)) : 0;
                float2 bend = swim * hot - (run.xy * 0.5 + small.xy * 0.3) * damp;

                // The duct, 9 cm deep, and the fan in it.
                float2 deep = Look(i, 0.05) + bend, back = Look(i, 0.09) + bend;
                float rd = length(deep);
                half3 lamp = lerp(half3(0.28, 0.55, 1.0), half3(1.0, 0.42, 0.12), smoothstep(0.1, 0.9, _Air.x));
                half haze = Fbm(back * 0.35 + float2(_Draw * 0.02, 0)) * 0.6 + 0.5;
                half3 col = lamp * haze * exp(-dot(back, back) * 1.7) * 0.5;
                float a = atan2(deep.y, deep.x) + _Draw;
                float vane = abs(frac(a / 6.2831853 * 5.0 + rd * 0.22) - 0.5) * 2.0;
                half blade = smoothstep(0.34, 0.4, vane) * smoothstep(0.86, 0.83, rd);
                half shade = saturate(vane * 1.6 - 0.5);
                col = lerp(col, lamp * 0.05 * shade + 0.012, blade);
                half hub = smoothstep(0.2, 0.185, rd);
                col = lerp(col, 0.02 + 0.05 * saturate(1.0 - length(deep - float2(-0.05, 0.07)) * 6.0), hub);
                half wire = max(smoothstep(0.02, 0.008, abs(frac(rd * 4.0) - 0.5) * 0.25), smoothstep(0.018, 0.008, min(abs(deep.x), abs(deep.y))));
                col = lerp(col, 0.006, wire * 0.75 * step(rd, 0.98) * (1.0 - 0.8 * hot));
                // The wall of the duct, where the eye meets it before the fan.
                half wall = smoothstep(0.96, 1.0, rd);
                col = lerp(col, lamp * 0.035 + 0.008, wall);

                // Hot: it glows from below, in slow tongues.
                half tongue = Fbm(p * float2(0.55, 0.3) + float2(0.1 * sin(t * 0.7), -t * 0.32));
                col += half3(1.0, 0.3, 0.045) * hot * saturate(0.75 - p.y * 0.75) * (0.12 + 0.85 * smoothstep(0.42, 0.78, tongue));

                // Dry: dust going by on the draught, lying in the bottom, and static.
                if (dry > 0.01)
                {
                    float2 blow = p * 0.62 + float2(-t * 0.24, 0.02 * sin(t * 3.0));
                    half dust = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, blow).a + 0.7 * SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, blow * 1.7 + float2(-t * 0.12, 0.4)).a;
                    half veil = Fbm(p * float2(0.3, 0.6) + float2(-t * 0.13, 0));
                    col = lerp(col, half3(0.36, 0.27, 0.15) * 0.55, dry * (0.2 + 0.55 * smoothstep(0.35, 0.8, veil)));
                    col += half3(0.8, 0.62, 0.38) * dust * dry * 0.55;
                    half drift = smoothstep(0.03, -0.05, p.y + 0.52 + (Fbm(float2(p.x * 0.4, 0.3)) - 0.5) * 0.5);
                    col = lerp(col, half3(0.34, 0.25, 0.14) * (0.45 + 0.5 * Fbm(p * 2.0)), drift * dry);
                    float beat = floor(t * 11.0), luck = Hash1(beat + 2.0);
                    if (luck > 0.55)
                    {
                        float turn = Hash1(beat + 7.0) * 6.28;
                        float2 q = float2(p.x * cos(turn) + p.y * sin(turn), -p.x * sin(turn) + p.y * cos(turn));
                        float jag = (Fbm(float2(q.x * 0.9 + beat * 0.13, beat * 0.37)) - 0.5) * 0.9 + (SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(q.x * 3.0, beat * 0.21)).a - 0.5) * 0.2;
                        float off = abs(q.y - jag - (luck - 0.75) * 1.2);
                        col += half3(0.45, 0.65, 1.0) * dry * (smoothstep(0.03, 0.0, off) * 2.2 + exp(-off * 12.0) * 0.35);
                    }
                }

                // Damp: the glass mists over but for where the drops have run.
                if (damp > 0.01)
                {
                    half beads = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, p * 1.7 + 0.2).b * smoothstep(0.35, 0.7, Fbm(p * 0.8 + 0.3));
                    half wet = max(run.z, small.z);
                    half mist = damp * (0.5 + 0.25 * Fbm(p * 0.6)) * (1.0 - wet);
                    col = lerp(col, half3(0.2, 0.27, 0.3) * (0.72 + 0.3 * beads), mist);
                    float2 lit = normalize(float2(-0.5, 0.85));
                    half gleam = saturate(dot(run.xy, lit) * 1.5 - 0.25) + 0.7 * saturate(dot(small.xy, lit) * 1.5 - 0.25);
                    col += half3(0.75, 0.9, 1.0) * damp * (gleam * 0.75 + wet * 0.035);
                }

                // Cold: ferns of frost from the rim inwards.
                if (cold > 0.01)
                {
                    half fern = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, p * 0.42 + 0.5).r, fine = SAMPLE_TEXTURE2D(_CrystalTex, sampler_CrystalTex, p * 1.1 + 0.17).r;
                    float edge = r + (fern - 0.5) * 0.75 + (Fbm(p * 0.5) - 0.5) * 0.5;
                    half frost = smoothstep(1.35 - 1.0 * cold, 1.6 - 1.0 * cold, edge);
                    half3 ice = half3(0.5, 0.72, 0.95) * (0.16 + 0.75 * fern + 0.3 * fine) + half3(0.9, 0.97, 1.0) * pow(fern, 4.0) * 0.5;
                    col = lerp(col, ice * 0.85, frost * 0.93);
                }

                // Cleared: clean air, and light through it.
                half sweep = 0.75 + 0.35 * sin(p.y * 5.0 - t * 7.0);
                col = lerp(col, half3(0.42, 1.0, 0.6) * (0.75 - 0.45 * r) * sweep * lerp(1.0, 0.45, blade), _Gone * 0.85);

                col *= smoothstep(1.0, 0.9, r);
                col += Glint(p) * half3(1.0, 0.86, 0.68);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
