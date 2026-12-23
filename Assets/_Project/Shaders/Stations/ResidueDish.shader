// The dish under the spray of the chemical room's NEUTRALIZER (NeutralizerStation): what the subject has left
// on the room, black and thick, over a lit glass. As much of it dissolves as the handle gives, and it creeps
// back. On it, what there is too much of: acid fizzes and fumes, caustic curdles, oil lies in a film.
Shader "SCP/Stations/ResidueDish"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _CrystalTex ("Crystals", 2D) = "black" {}
        _Signs ("Acid, caustic, oil", Vector) = (0, 0, 0, 0)
        _Shown ("Signs up", Float) = 0
        _Eaten ("Dissolved", Float) = 0
        _Gone ("Cleared", Float) = 0
        _Spray ("Spraying", Float) = 0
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
                float4 _Signs;
                float _Shown, _Eaten, _Gone, _Spray;
            CBUFFER_END

            // Bubbles that swell and burst: how much of one's skin is here, and where on it.
            half3 Fizz(float2 p, float scale, float pace, float seed)
            {
                float2 g = p * scale + seed * 7.3, cell = floor(g);
                half3 most = 0;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 c = cell + float2(x, y);
                    float h = Hash2(c + seed), life = _Time.y * pace * (0.6 + 0.8 * h) + h * 11.0, turn = floor(life), age = frac(life);
                    float2 at = c + 0.5 + (float2(Hash2(c + turn * 3.1), Hash2(c.yx + turn * 5.7)) - 0.5) * 0.7;
                    float size = 0.42 * sqrt(age) * (0.5 + 0.5 * h), d = length(g - at);
                    half skin = smoothstep(size, size - 0.05, d) * smoothstep(1.0, 0.92, age);
                    half rim = skin * smoothstep(size * 0.55, size, d);
                    half gleam = skin * smoothstep(size * 0.35, 0.0, length(g - at - float2(-0.3, 0.35) * size));
                    if (skin > most.x) most = half3(skin, rim, gleam);
                }
                return most;
            }

            float Tar(float2 p)
            {
                return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p * 0.42 + float2(0.31, 0.12 + _Time.y * 0.004), 0).r * 0.75
                     + SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p * 1.1 + float2(0.7, _Time.y * -0.007), 0).g * 0.3;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.at;
                float r = length(p);
                clip(1.0 - r);
                half3 sign = _Signs.xyz * saturate(_Shown * 1.6);
                half acid = sign.x, curd = sign.y, oil = sign.z;
                float t = _Time.y;
                float2 q = Look(i, 0.018), floor_ = Look(i, 0.03);
                float rq = length(q);

                // The lit glass under it, ruled for counting.
                float2 rule = abs(frac(floor_ * 2.5) - 0.5);
                half3 glass = half3(0.62, 0.8, 0.72) * (0.62 - 0.3 * dot(floor_, floor_));
                glass *= 1.0 - 0.35 * smoothstep(0.465, 0.49, max(rule.x, rule.y));

                // The residue: the height of it, and the light on its skin.
                const float e = 0.03;
                float h = Tar(q), hx = Tar(q + float2(e, 0)), hy = Tar(q + float2(0, e));
                float field = h + (1.0 - rq) * 0.22;
                float cut = lerp(0.12, 1.12, _Eaten);
                half tar = smoothstep(cut, cut + 0.07, field), thick = saturate((field - cut) * 3.2);
                float3 n = normalize(float3((h - hx) * 8.5, (h - hy) * 8.5, 1.0));
                half gloss = pow(saturate(dot(n, normalize(float3(-0.35, 0.6, 0.62)))), 26.0);
                half3 black = lerp(half3(0.16, 0.05, 0.02), half3(0.012, 0.009, 0.008), thick) + gloss * half3(0.6, 0.5, 0.4);
                half3 col = lerp(glass, black, tar);
                // Its edge, being eaten.
                half bite = smoothstep(0.0, 0.03, field - cut) * smoothstep(0.1, 0.03, field - cut);
                col += half3(1.0, 0.5, 0.12) * bite * 0.4 * saturate(_Shown + _Gone);

                // Too much acid: it fizzes, and yellow fumes come off it.
                if (acid > 0.01)
                {
                    half3 big = Fizz(q, 3.2, 1.5, 1.0), fine = Fizz(q, 7.5, 2.4, 4.0);
                    half3 yellow = half3(0.74, 0.8, 0.1);
                    col = lerp(col, yellow * 0.32, acid * (0.35 + 0.45 * big.x));
                    col += yellow * acid * (big.y * 0.5 + fine.y * 0.4) + half3(1.0, 1.0, 0.75) * acid * (big.z * 0.7 + fine.z * 0.5);
                    half fume = PanningNoise(p, float4(0.5, 0.36, 0.05, -0.3), float4(0.8, 0.5, -0.06, -0.42), 2.0);
                    col = lerp(col, yellow * 0.62, acid * smoothstep(0.32, 0.75, fume) * 0.7);
                }
                // Too much caustic: it curdles into pale clots.
                if (curd > 0.01)
                {
                    // Round lumps of several sizes that hang together, lit from above, in thin grey whey.
                    float2 c = q + DistortionVector(q, float4(0.35, 0.35, 0.006, 0.009), 3.0) * 0.16;
                    float heap = 0, up = 0;
                    for (int k = 0; k < 2; k++)
                    {
                        float scale = k == 0 ? 2.3 : 4.6;
                        float2 g = c * scale + k * 3.7, cell = floor(g);
                        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                        {
                            float2 at = cell + float2(x, y);
                            float luck = Hash2(at + k * 9.0);
                            float2 d = g - at - 0.5 - (float2(luck, Hash2(at.yx + 4.0)) - 0.5) * 0.8;
                            float lump = saturate(1.0 - dot(d, d) / (0.18 + 0.5 * luck));
                            lump *= lump;
                            heap += lump * (k == 0 ? 1.0 : 0.5);
                            up += lump * d.y * (k == 0 ? 1.0 : 0.5);
                        }
                    }
                    half clot = smoothstep(0.62 - 0.45 * curd, 0.8 - 0.45 * curd, heap);
                    half light = saturate(0.55 + 0.9 * up / max(heap, 0.05) + 0.12 * heap);
                    col = lerp(col, half3(0.4, 0.46, 0.45) * 0.45, curd * 0.7);
                    col = lerp(col, half3(0.82, 0.8, 0.68) * (0.28 + 0.62 * light), clot * curd * 0.97);
                }
                // Too much oil: a film in slow colours.
                if (oil > 0.01)
                {
                    float3 flow = FlowVector(q * 0.35);
                    half swirl = FlowNoise(q * 0.3, flow.xy, flow.z, 0.12, 0.22).r;
                    half3 film = ThinFilm(0.2 + swirl * 1.35 + rq * 0.12, 0.92);
                    col = lerp(col, half3(0.34, 0.16, 0.025) * (0.25 + 0.75 * swirl), oil * 0.86);
                    // Colours only where it is thinnest, in bands; the rest is brown and heavy.
                    half band = smoothstep(0.42, 0.56, swirl) * smoothstep(0.78, 0.6, swirl);
                    col += lerp(dot(film, 0.333), film, 0.75) * oil * 0.3 * band;
                    half sheen = smoothstep(0.03, 0.0, abs(frac(swirl * 5.0) - 0.5) - 0.02);
                    col += half3(1.0, 0.7, 0.35) * oil * sheen * 0.05;
                }

                // The spray coming down on it.
                if (_Spray > 0.01)
                {
                    float2 from = p - float2(0, 1.25);
                    float way = atan2(from.x, -from.y), out_ = length(from);
                    half jet = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(way * 1.9, out_ * 0.22 - t * 1.7)).a;
                    half cone = smoothstep(0.75, 0.35, abs(way));
                    col += half3(0.75, 0.88, 0.9) * _Spray * cone * (0.05 + 0.4 * smoothstep(0.5, 0.85, jet)) * smoothstep(2.3, 0.6, out_);
                }

                col = lerp(col, half3(0.5, 1.0, 0.68) * (0.95 - 0.4 * r), _Gone * 0.6);
                // The rim of the dish.
                col *= smoothstep(1.0, 0.93, rq) * 0.92 + 0.08;
                col += smoothstep(0.03, 0.0, abs(rq - 0.95)) * 0.14 * half3(0.8, 0.95, 0.9);
                col *= smoothstep(1.0, 0.94, r);
                col += Glint(p) * half3(1.0, 0.86, 0.68);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
