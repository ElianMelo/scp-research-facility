// The cloud chamber of the radiological room's RAY SHIELDING (RayShieldStation): mist in a cold box, in which
// whatever gets through the shields draws its track. Only the worst of the three rays is drawn:
//   alpha   short, thick and straight;
//   beta    long, thin and curling;
//   gamma   faint, and broken along its length.
// Out of the source, on the left, it leaks; from the far wall back at the source it is scattered by a
// shield that is too thick. The source and the operator's own three shields stand in the left of the box.
Shader "SCP/Stations/CloudChamber"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _FlowTex ("Flow", 2D) = "gray" {}
        _Rays ("Alpha, beta, gamma", Vector) = (0, 0, 0, 0)
        _Plates ("The shields", Vector) = (0.5, 0.5, 0.5, 0)
        _Side ("Each: 1 from the source, -1 back at it", Vector) = (1, 1, 1, 1)
        _Shown ("Signs up", Float) = 0
        _Source ("Source open", Float) = 0
        _Gone ("Cleared", Float) = 0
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
                float4 _Rays, _Plates, _Side;
                float _Shown, _Source, _Gone;
            CBUFFER_END

            // The tracks of one kind of ray through a place in the box (its left at x = from, its right at x = to).
            half Tracks(float2 q, float from, float to, int count, float seed, float len, float width, float curl, half broken, float pace, float side, half much)
            {
                half sum = 0;
                // The further off its shield is, the more of them there are.
                count = max(2, (int)round(count * much));
                for (int k = 0; k < count; k++)
                {
                    float s = seed + k * 7.31, life = _Time.y * pace * (0.75 + 0.5 * Hash1(s)) + Hash1(s + 1.7) * 13.0;
                    float turn = floor(life), age = frac(life), h = Hash2(float2(s, turn)), h2 = Hash2(float2(turn, s + 3.0)), h3 = Hash2(float2(s + turn, 9.0));
                    float2 start = float2(side > 0 ? from + 0.04 * h3 : to, (h - 0.5) * 1.5);
                    // Out of the source they fan; thrown back they come in from all along the far wall.
                    float slant = (side > 0 ? start.y * 0.4 : -start.y * 0.35) + (h2 - 0.5) * 0.7;
                    // Alpha, which goes no way at all, has to be seen over the box: it starts anywhere near its side.
                    if (len < 0.7) start.x += side * h2 * 0.75;
                    float2 way = normalize(float2(side, slant));
                    float2 d = q - start;
                    float along = dot(d, way), off = dot(d, float2(-way.y, way.x));
                    float reach = len * (0.65 + 0.5 * h3);
                    if (curl > 0.0) off += curl * pow(saturate(along / reach), 1.25) * ((SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(along * 0.33 + h * 5.0, h2 * 3.0), 0).r - 0.5) * 2.2 + (h3 - 0.5) * 1.1);
                    float w = width * (1.0 + age * 2.2), head = reach * saturate(age * 3.4);
                    // A short one is drawn to a point at its end.
                    if (len < 0.7) w *= sqrt(saturate(1.04 - along / reach)) * sqrt(saturate(along * 14.0 + 0.15));
                    half mark = exp(-off * off / (w * w)) * step(0.0, along) * smoothstep(head, head - 0.05, along);
                    // It is seen to come: a bright front runs along it.
                    mark *= 1.0 + 1.6 * exp(-abs(along - head) * 14.0) * step(age, 0.3);
                    half4 puff = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, q * 0.9 + h * 3.0, 0);
                    mark *= lerp(0.65 + 0.7 * puff.r, smoothstep(0.42, 0.58, SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(along * 1.15 + h * 7.0, h3), 0).r), broken);
                    sum += mark * pow(1.0 - age, 1.4) * smoothstep(0.0, 0.03, age);
                }
                return sum;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float aspect = i.shape.x / i.shape.y, t = _Time.y;
                float2 q = Look(i, 0.03) * float2(aspect, 1.0), far_ = Look(i, 0.07) * float2(aspect, 1.0);
                // The mist, lit from the side, thickest at the bottom.
                float3 flow = FlowVector(q * 0.17);
                half mist = FlowNoise(q * 0.22 + float2(t * 0.006, 0), flow.xy, flow.z, 0.09, 0.14).r;
                half low = smoothstep(0.7, -1.0, q.y);
                half3 col = half3(0.01, 0.017, 0.025) + half3(0.055, 0.09, 0.125) * mist * (0.25 + 0.75 * low) * (1.0 - 0.6 * _Gone);
                // The black bed of it.
                col *= 0.55 + 0.45 * smoothstep(-1.02, -0.7, far_.y);

                float left = -aspect, from = left + 0.78;
                half shown = saturate(_Shown * 1.6);
                // What a shield throws back is not the ray itself any more: it burns redder.
                const half3 out_ = half3(0.74, 0.9, 1.0), back = half3(1.0, 0.5, 0.2);
                half3 mark = 0;
                if (_Rays.x * shown > 0.01) mark += (_Side.x > 0 ? out_ : back) * 1.15 * Tracks(q, from, aspect, 12, 11.0, 0.46, 0.036, 0.0, 0.0, 0.8, _Side.x, _Rays.x);
                if (_Rays.y * shown > 0.01) mark += (_Side.y > 0 ? out_ : back) * 0.95 * Tracks(q, from, aspect, 10, 37.0, 1.75, 0.0115, 0.62, 0.0, 0.75, _Side.y, _Rays.y);
                if (_Rays.z * shown > 0.01) mark += (_Side.z > 0 ? out_ : back) * 0.5 * Tracks(q, from, aspect, 13, 71.0, 2.6, 0.012, 0.0, 1.0, 1.1, _Side.z, _Rays.z);
                col += mark * shown * (0.75 + 0.4 * mist);

                // The source, in its holder.
                float2 s = q - float2(left + 0.2, 0);
                half open = _Source;
                half holder = smoothstep(0.02, 0.0, max(abs(s.x) - 0.085, abs(s.y) - 0.24));
                col = lerp(col, half3(0.035, 0.035, 0.032) * (1.0 + s.x * 5.0), holder);
                half pip = smoothstep(0.055, 0.03, length(s - float2(0.05, 0)));
                col = lerp(col, lerp(half3(0.1, 0.05, 0.03), half3(1.6, 1.25, 0.6), open), pip);
                col += half3(1.0, 0.62, 0.22) * open * exp(-length(s) * 6.5) * 0.7;

                // The three shields in front of it, as thick as they are set: paper, aluminium, lead.
                const half3 stuff[3] = { half3(0.42, 0.36, 0.24), half3(0.3, 0.33, 0.36), half3(0.07, 0.08, 0.1) };
                float at = left + 0.37;
                for (int k = 0; k < 3; k++)
                {
                    float thick = 0.012 + 0.085 * (k == 0 ? _Plates.x : k == 1 ? _Plates.y : _Plates.z);
                    float across = (q.x - at) / thick;
                    half plate = smoothstep(1.02, 0.98, abs(across - 0.5) * 2.0) * smoothstep(0.72, 0.7, abs(q.y));
                    half round_ = 0.55 + 0.6 * saturate(1.0 - across);
                    half3 face = stuff[k] * round_ * (0.75 + 0.35 * Fbm(q * float2(0.4, 1.6) + k));
                    // It glows where its ray strikes it.
                    face += half3(1.0, 0.45, 0.15) * (k == 0 ? _Rays.x : k == 1 ? _Rays.y : _Rays.z) * shown * exp(-q.y * q.y * 9.0) * (0.3 + 0.15 * sin(t * 31.0)) * ((k == 0 ? _Side.x : k == 1 ? _Side.y : _Side.z) > 0 ? 0.6 : 2.4);
                    col = lerp(col, face, plate);
                    at += 0.128;
                }

                col = lerp(col, half3(0.4, 1.0, 0.62) * (0.4 + 0.2 * sin(q.x * 3.0 - t * 6.0)), _Gone * 0.4 * (1.0 - holder));
                // The frame's shadow on the pane, and the lamp in it.
                float2 e = 1.0 - abs(i.at);
                col *= smoothstep(0.0, 0.09, e.x * aspect) * smoothstep(0.0, 0.09, e.y);
                col += smoothstep(0.05, 0.0, abs(i.at.x * 0.8 + i.at.y * 0.45 + 0.86)) * 0.035 * half3(1.0, 0.86, 0.68);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
