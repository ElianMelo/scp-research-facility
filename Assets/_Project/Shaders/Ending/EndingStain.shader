// SCP-106's corrosion coming through a surface (Ending106): a flat patch laid on the ceiling, the desk or
// the floor. Black and wet in the middle, veined and ragged at the edge, with a ring of rot round it that
// darkens whatever is there. _Grow is how far it has spread, _Boil how much it moves.
Shader "SCP/Ending/Stain"
{
    Properties
    {
        _Grow ("Spread", Range(0, 1)) = 0
        _Boil ("Movement", Range(0, 1)) = 0
        _Sheen ("Sheen", Range(0, 2)) = 0.6
        _Seed ("Seed", Float) = 0
        _Detail ("Detail", Float) = 3
        [HDR] _SheenColor ("Sheen Colour", Color) = (0.32, 0.38, 0.33, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Offset -2, -2
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Grow, _Boil, _Sheen, _Seed, _Detail;
            half4 _SheenColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }
            float Fbm(float2 p) { float s = 0.0, a = 0.5; for (int k = 0; k < 5; k++) { s += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }

            float Height(float2 p)
            {
                // Slow, heavy folds: anything finer breaks the light up into glitter.
                float t = _Time.y;
                float2 q = p * 0.8 + float2(t * 0.12, -t * 0.09) * (0.25 + _Boil * 2.0);
                q += 0.7 * float2(Noise(q * 0.9 + 3.7), Noise(q * 0.9 + 8.1));
                return Noise(q) + (0.18 + 0.22 * _Boil) * Noise(q * 2.3 + float2(-t, t * 1.3) * _Boil);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 c = i.uv * 2.0 - 1.0;
                float2 p = c * _Detail + _Seed * 7.31;
                float ragged = (Fbm(p) - 0.47) * 0.75 + (Fbm(p * 4.3) - 0.47) * 0.32;
                // Fingers of it run out along cracks ahead of the rest.
                float crack = smoothstep(0.045, 0.0, abs(Fbm(p * 1.7 + 9.0) - 0.47)) * 0.24;
                float d = _Grow * 1.05 - length(c) + (ragged + crack) * saturate(_Grow * 3.0) * 0.62;
                d = min(d, (1.0 - length(c)) * 2.5);
                float wet = smoothstep(0.0, 0.05, d);
                float rot = smoothstep(-0.26, 0.02, d) * saturate(_Grow * 6.0);

                float h = Height(p), e = 0.05;
                float2 slope = float2(Height(p + float2(e, 0)) - h, Height(p + float2(0, e)) - h) / e;
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                n *= sign(dot(n, v) + 1e-4);
                float3 tangent = normalize(cross(n, abs(n.y) > 0.9 ? float3(1, 0, 0) : float3(0, 1, 0)));
                float3 bent = normalize(n + (tangent * slope.x + cross(n, tangent) * slope.y) * 0.55);
                float3 r = reflect(-v, bent);
                // It mirrors a lamp that is not quite anywhere.
                float shine = pow(saturate(dot(r, normalize(n * 0.75 + tangent * 0.5 + float3(0.2, 0.3, 0.4)))), 60.0) * 0.25;
                shine += 0.10 * pow(1.0 - saturate(dot(bent, v)), 3.0);
                // It stands up at its edge, and the light catches there.
                shine += 0.35 * smoothstep(0.0, 0.03, d) * smoothstep(0.10, 0.03, d) * pow(saturate(dot(c / max(length(c), 1e-3), float2(0.5, 0.85)) * 0.5 + 0.5), 3.0);

                half3 col = half3(0.0045, 0.0035, 0.0025) + _SheenColor.rgb * shine * _Sheen * wet;
                half3 rust = half3(0.018, 0.010, 0.004) * (0.5 + Noise(p * 14.0));
                float alpha = max(wet * 0.985, rot * (0.55 + 0.35 * Noise(p * 6.0)));
                return half4(lerp(rust * alpha, col * alpha, wet), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
