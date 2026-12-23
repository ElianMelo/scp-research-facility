// What is behind a door that isn't there (ExtraDoor, the script): a corridor worked out from the eye's ray on a flat
// sheet in the frame, seven metres of it, with one bad lamp near its end and somebody standing in front of that.
// In a ceiling it is a shaft, with somebody leaning over its far edge (_Shaft: how wide the hatch is).
// Metres from the foot of the doorway: x along the wall, y up, z in.
Shader "SCP/Anomaly/ExtraDoorway"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _DecayTex ("Rust, sinew, flakes", 2D) = "gray" {}
        _Foot ("The foot of the doorway", Vector) = (0, 0, 0, 0)
        _In ("Into the wall", Vector) = (0, 0, 1, 0)
        _Up ("Up, in the doorway", Vector) = (0, 1, 0, 0)
        _Shaft ("A hatch this wide (m), 0 for a door", Float) = 0
        _Skew ("How far aside it runs for each metre in", Float) = 0
        _Wall ("Its walls", Color) = (0.2, 0.22, 0.17, 1)
        _Dado ("And lower down", Color) = (0.07, 0.085, 0.07, 1)
        _Lamp ("The lamp", Color) = (1.0, 0.78, 0.45, 1)
        _Burns ("How brightly it burns", Range(0, 2)) = 1
        _Stands ("How far off somebody stands (m)", Float) = 5.2
        _Tall ("How tall", Float) = 1.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "../VFX/VfxCore.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Foot, _In, _Up;
            half4 _Wall, _Dado, _Lamp;
            half _Burns;
            float _Stands, _Tall, _Shaft, _Skew;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

        Varyings vert(Attributes i)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ExtraDoorway"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            // Nothing that is done to the room's walls is done to this (RoomMelt.Spare).
            Stencil { Ref 64 WriteMask 64 Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #define WIDE 0.66
            #define HIGH 2.35
            #define DEEP 7.0

            half Shape(float2 q)
            {
                // Head, neck, shoulders and what hangs from them.
                float k = _Tall / 1.8;
                q /= k;
                half head = smoothstep(1.05, 0.95, length((q - float2(0.015, 1.66)) / float2(0.095, 0.13)));
                half neck = smoothstep(0.075, 0.06, abs(q.x)) * step(1.4, q.y) * step(q.y, 1.62);
                float wide = lerp(0.24, 0.17, smoothstep(1.4, 0.9, q.y)) * sqrt(saturate((1.52 - q.y) * 9.0));
                half body = smoothstep(wide + 0.012, wide - 0.012, abs(q.x)) * step(0.0, q.y);
                // Two legs: all there is of them in a low door.
                body *= 1.0 - smoothstep(0.012, 0.03, 0.045 * saturate((0.84 - q.y) * 6.0) - abs(q.x));
                return max(head, max(neck, body));
            }

            float Oval(float2 q, float2 at, float2 size) { q = (q - at) / size; float l = length(q); return (l - 1.0) * min(size.x, size.y); }

            // Whoever leans over the edge of a hatch: bent shoulders, the head to one side, fingers round the rim (at y 0).
            half Leaning(float2 q, float2 rim)
            {
                float2 h = q - float2(0.03, 0.3);
                h = float2(h.x * 0.95 + h.y * 0.31, h.y * 0.95 - h.x * 0.31);
                float d = Oval(h, 0.0, float2(0.08, 0.118));
                d = min(d, Oval(h, float2(0.004, -0.06), float2(0.056, 0.08)));
                float s = Oval(float2(q.x, max(q.y, 0.04)), float2(-0.02, 0.04), float2(0.235, 0.15));
                s = min(s, Oval(q, float2(0.01, 0.18), float2(0.075, 0.07)));
                float k = saturate(0.5 + 0.5 * (s - d) / 0.07);
                d = lerp(s, d, k) - 0.07 * k * (1.0 - k);
                [unroll] for (int n = 0; n < 4; n++)
                    d = min(d, Oval(rim, float2(0.17 + n * 0.024 + rim.y * 0.12 * (n - 1.5), 0.0), float2(0.0105, 0.058 + 0.012 * (n == 1 || n == 2))));
                return smoothstep(0.006, -0.004, d);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 in_ = _In.xyz, up = _Up.xyz, across = cross(up, in_), way = normalize(i.positionWS - _WorldSpaceCameraPos), d = i.positionWS - _Foot.xyz;
                float3 o = float3(dot(d, across), dot(d, up) + (_Shaft > 0.0 ? (HIGH - _Shaft) * 0.5 : 0.0), dot(d, in_)), r = float3(dot(way, across), dot(way, up), max(dot(way, in_), 1e-3));
                r.x -= _Skew * r.z;
                float tx = ((r.x > 0.0 ? WIDE : -WIDE) - o.x) / (abs(r.x) < 1e-4 ? 1e-4 : r.x);
                float ty = ((r.y > 0.0 ? HIGH : 0.0) - o.y) / (abs(r.y) < 1e-4 ? 1e-4 : r.y);
                float tz = (DEEP - o.z) / r.z;
                float t = min(tx, min(ty, tz));
                float3 p = o + r * t;
                float2 uv = t == tx ? p.zy : t == ty ? p.xz : p.xy;
                float3 n = t == tx ? float3(-sign(r.x), 0, 0) : t == ty ? float3(0, -sign(r.y), 0) : float3(0, 0, -1);

                half4 grain = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv * 0.7, 0), rust = SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, uv * 0.55 + 0.2, 0);
                half3 paint = lerp(_Dado.rgb, _Wall.rgb, smoothstep(1.03, 1.05, p.y));
                paint = lerp(paint, half3(0.1, 0.045, 0.02), smoothstep(0.45, 0.8, rust.r * 0.7 + grain.r * 0.4) * 0.7) * (0.55 + 0.7 * grain.g);
                bool shaft = _Shaft > 0.0;
                // Rungs up one side of a shaft; a door has a floor and a ceiling.
                if (shaft) paint = lerp(paint, half3(0.16, 0.1, 0.06), step(abs(frac(p.z / 0.3) - 0.5), 0.05) * step(t, tx) * step(abs(p.x), 0.22) * step(r.y, 0.0));
                else if (t == ty) paint = r.y < 0.0 ? half3(0.05, 0.05, 0.045) * (0.6 + 0.8 * grain.r) : half3(0.09, 0.09, 0.08) * (0.6 + 0.6 * grain.r);

                float3 lamp = shaft ? float3(-0.3, HIGH * 0.62, 1.5) : float3(0, HIGH - 0.12, 5.7), to = lamp - p;
                float away = dot(to, to);
                half3 light = _Lamp.rgb * _Burns * (saturate(dot(n, to / sqrt(away))) * 0.85 + 0.15) * (shaft ? 3.2 : 2.6) / (away + 0.5);
                // A wet floor.
                if (!shaft && t == ty && r.y < 0.0)
                {
                    float3 h = normalize(to / sqrt(away) - r);
                    light += _Lamp.rgb * _Burns * pow(saturate(h.y + (grain.a - 0.5) * 0.02), 260.0) * 3.0;
                }
                half3 colour = paint * light + paint * _Lamp.rgb * (0.012 + 0.03 * _Burns);
                // The lamp itself.
                float3 l = lamp - o;
                float off = length(l - r * dot(l, r));
                half past = step(dot(l, r), t + 0.05);
                colour += _Lamp.rgb * _Burns * (exp(-off * off * 900.0) * 3.0 + exp(-off * 9.0) * 0.05) * past;

                // Somebody.
                float ts = (_Stands - o.z) / r.z;
                float3 f = o + r * ts;
                // Over the far edge of a hatch: head and shoulders, towards whoever looks up.
                half who = shaft ? Leaning(float2(f.y - HIGH * 0.5, f.x + _Shaft * 0.5 + 0.03), float2(o.y - HIGH * 0.5, o.x + _Shaft * 0.5)) : Shape(f.xy);
                colour *= 1.0 - 0.97 * who * step(ts, t + 0.02);
                // The dust in the air between.
                colour = lerp(_Lamp.rgb * _Burns * (shaft ? 0.03 : 0.004), colour, exp(-t * 0.09));
                return half4(Roll(colour, 1.2), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment depth
            half4 depth(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
