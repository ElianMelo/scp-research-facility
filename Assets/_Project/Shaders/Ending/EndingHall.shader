// The inside of SCP-106's pocket dimension (Ending106): a hall that has rotted and gone on rotting, with a
// lit doorway at both ends that never gets nearer. It is lit by itself: a few dying lamps down the ceiling
// and the light of the doorways, which lies along the wet floor. The hall leans and swims the further off it
// is. Vertex colour: r = the black of a side door, g = the glowing doorway at an end, b = a lamp.
Shader "SCP/Ending/Hall"
{
    Properties
    {
        _Warp ("Warp", Range(0, 2)) = 0.4
        _Spacing ("Metres Between Lamps", Float) = 6
        _Half ("Half Length", Float) = 30
        _Dying ("Lamps Dying", Range(0, 1)) = 0
        _Gleam ("Doorway Light", Range(0, 4)) = 1
        _Haze ("Haze", Range(0, 0.3)) = 0.055
    }

    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Warp, _Spacing, _Half, _Dying, _Gleam, _Haze;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 ws : TEXCOORD2; half4 color : COLOR; };

            float Hash3(float3 p) { p = frac(p * float3(123.34, 456.21, 219.7)); p += dot(p, p.yzx + 45.32); return frac(p.x * p.y * p.z * 7.13); }
            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 a = float4(Hash3(i), Hash3(i + float3(1, 0, 0)), Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)));
                float4 b = float4(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), Hash3(i + float3(0, 1, 1)), Hash3(i + 1.0));
                float4 z = lerp(a, b, f.z);
                float2 y = lerp(z.xz, z.yw, f.x);
                return lerp(y.x, y.y, f.y);
            }
            float Fbm(float3 p) { float s = 0.0, a = 0.5; for (int k = 0; k < 4; k++) { s += a * Noise(p); p = p * 2.03 + 11.7; a *= 0.5; } return s; }

            // The same sum is done in Ending106 for whoever stands in the hall.
            float2 Sway(float z, float eyeZ)
            {
                float d = z - eyeZ;
                float far = d * d * 0.0035 * _Warp;
                return float2(sin(z * 0.21 + _Time.y * 0.33), 0.35 * sin(z * 0.17 - _Time.y * 0.27)) * far;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.p = v.positionOS.xyz;
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 q = v.positionOS.xyz;
                q.xy += Sway(q.z, eye.z);
                o.ws = TransformObjectToWorld(q);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = v.normalOS;
                o.color = v.color;
                return o;
            }

            float Lamp(float index)
            {
                float t = _Time.y;
                float worn = frac(sin(index * 91.7) * 437.5);
                float stutter = step(0.35 + 0.4 * worn, Hash3(float3(floor(t * 11.0), index, 3.0))) ;
                float alive = lerp(1.0, lerp(0.25, 1.0, stutter), 0.35 + 0.65 * worn);
                return alive * saturate(1.0 - _Dying * 1.3 * (0.3 + worn)) * lerp(0.45, 1.0, worn);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.p, n = normalize(i.n);
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 view = normalize(eye - p);

                // Plaster over brick, eaten away from the floor and the ceiling.
                float3 q = p * float3(1.0, 1.0, 0.75);
                float big = Fbm(q * 0.9), fine = Fbm(q * 5.5);
                float low = smoothstep(1.5, 0.0, p.y) + smoothstep(1.9, 2.6, p.y);
                float gone = smoothstep(0.44, 0.60, big + 0.20 * low + 0.12 * (fine - 0.5));
                float2 wall = abs(n.x) > 0.5 ? p.zy : p.zx;
                float2 b = wall * float2(4.2, 12.0);
                b.x += 0.5 * step(1.0, frac(b.y * 0.5) * 2.0);
                float2 fb = abs(frac(b) - 0.5);
                float mortar = smoothstep(0.40, 0.47, max(fb.x, fb.y * 0.92));
                half3 plaster = lerp(half3(0.30, 0.27, 0.19), half3(0.17, 0.16, 0.11), fine);
                half3 brick = lerp(half3(0.17, 0.082, 0.045), half3(0.05, 0.036, 0.026), mortar) * (0.55 + 0.8 * fine);
                half3 albedo = lerp(plaster, brick, gone);
                // Black runs down the walls and lies over the floor.
                float run = Fbm(float3(p.x * 2.5, p.y * 0.28 + _Time.y * 0.02, p.z * 3.1));
                float black = smoothstep(0.53, 0.60, run + 0.10 * low);
                bool isFloor = n.y > 0.5;
                if (isFloor) { albedo = lerp(half3(0.075, 0.062, 0.043), half3(0.015, 0.012, 0.009), smoothstep(0.35, 0.6, big)); black = smoothstep(0.40, 0.58, big); }
                albedo = lerp(albedo, half3(0.008, 0.006, 0.004), black);

                float e = 0.03;
                float3 bump = float3(Fbm((q + float3(e, 0, 0)) * 5.5), Fbm((q + float3(0, e, 0)) * 5.5), Fbm((q + float3(0, 0, e)) * 5.5)) - fine;
                float3 nb = normalize(n - bump * (isFloor ? 0.9 : 2.6) * (1.0 - 0.6 * black));

                // The lamps, the two nearest.
                half3 light = 0.0, spec = 0.0;
                float at = p.z / _Spacing;
                for (int k = 0; k < 2; k++)
                {
                    float index = floor(at) + k;
                    float3 lamp = float3(0.0, 2.38, index * _Spacing);
                    float3 to = lamp - p;
                    float d2 = dot(to, to);
                    to /= sqrt(d2);
                    float on = Lamp(index) / (0.6 + d2);
                    half3 warm = half3(1.0, 0.80, 0.42) * 3.1;
                    light += warm * on * saturate(dot(nb, to) * 0.8 + 0.2);
                    spec += warm * on * pow(saturate(dot(reflect(-view, nb), to)), 30.0) * (0.15 + 0.9 * black);
                }
                // The doorways at the ends.
                for (int s = -1; s <= 1; s += 2)
                {
                    float3 door = float3(0.0, 1.1, s * _Half);
                    float3 to = door - p;
                    float d2 = dot(to, to);
                    to /= sqrt(d2);
                    float reach = _Gleam * 9.0 / (8.0 + d2);
                    half3 cold = half3(0.62, 0.95, 0.72);
                    light += cold * reach * saturate(dot(nb, to) * 0.7 + 0.12);
                    // Lying along the wet floor as far as the eye.
                    float3 r = reflect(-view, normalize(n - bump * (isFloor ? 0.35 : 1.2)));
                    if (r.z * s > 0.02)
                    {
                        float3 hit = p + r * ((s * _Half - p.z) / r.z);
                        float inside = smoothstep(1.0, 0.35, abs(hit.x)) * smoothstep(3.4, 1.6, hit.y) * smoothstep(-0.5, 0.2, hit.y);
                        spec += cold * inside * _Gleam * (isFloor ? 0.55 : 0.12 * black) * (0.25 + 0.75 * black);
                    }
                }
                half3 col = albedo * light * 1.6 + spec * 0.8;

                col *= 1.0 - i.color.r;
                col = lerp(col, half3(0.70, 1.0, 0.80) * (1.1 + 0.25 * sin(_Time.y * 31.0) * step(0.8, Noise(float3(_Time.y * 7.0, 0, 0)))) * _Gleam, i.color.g);
                col = lerp(col, half3(1.0, 0.82, 0.45) * 2.2 * Lamp(round(at)), i.color.b);

                // Brown air.
                float d = length(eye - p);
                float haze = 1.0 - exp(-d * _Haze);
                half3 air = half3(0.030, 0.028, 0.014) * (0.6 + 0.8 * Fbm(float3(p.xy * 0.6, p.z * 0.3 - _Time.y * 0.15)));
                col = lerp(col, air + half3(0.05, 0.075, 0.05) * _Gleam * smoothstep(_Half * 0.4, _Half, abs(p.z)), haze * (1.0 - 0.75 * i.color.g));
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Warp, _Spacing, _Half, _Dying, _Gleam, _Haze;
            CBUFFER_END
            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                float3 eye = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 q = positionOS.xyz;
                float d = q.z - eye.z;
                q.xy += float2(sin(q.z * 0.21 + _Time.y * 0.33), 0.35 * sin(q.z * 0.17 - _Time.y * 0.27)) * d * d * 0.0035 * _Warp;
                return TransformObjectToHClip(q);
            }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
