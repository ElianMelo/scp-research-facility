// The control rooms' windows onto the halls: dirty safety glass. A film of grime, dried runs and
// scratches scatters whatever light falls on the pane from either side, so a lamp stuttering in the
// hall or the operator's flashlight shows up on the glass itself, and lamps leave glossy highlights.
// Things happen to a pane (OfficeGlass sets these per renderer): breath fogs it from outside, hands
// press on it, claws score it, frost or damp creeps in from its edges, blows star it (every shard
// refracts the hall its own way), a voice in the room runs over it in rings that bend and split what
// is behind it, and mouths open in the breath on it.
// UV0 is metres on the pane (u along it, v up from its lower edge); UV1 is 0..1 over the pane.
Shader "SCP/Office/Glass"
{
    Properties
    {
        [NoScaleOffset] _MaskTex ("Film, runs, scratches, dust", 2D) = "gray" {}
        [NoScaleOffset] _PrintTex ("Hand, claws", 2D) = "black" {}
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Tint ("Glass tint", Color) = (0.55, 0.68, 0.6, 1)
        _Absorb ("Absorption", Range(0, 1)) = 0.16
        _Grime ("Grime", Range(0, 2)) = 0.8
        _Reflect ("Room reflected at grazing angles", Color) = (0.03, 0.05, 0.04, 1)
        _Gloss ("Gloss", Range(8, 4096)) = 2200
        _Edge ("Creep from the edges (frost, damp)", Range(0, 1)) = 0.12
        _EdgeColor ("Edge creep colour", Color) = (0.6, 0.62, 0.55, 1)
        _Breath ("Breath (u, v, radius, amount)", Vector) = (0, 0, 0.3, 0)
        _Hand0 ("Hand 0 (u, v, angle, amount)", Vector) = (0, 0, 0, 0)
        _Hand1 ("Hand 1", Vector) = (0, 0, 0, 0)
        _Hand2 ("Hand 2", Vector) = (0, 0, 0, 0)
        _Hand3 ("Hand 3", Vector) = (0, 0, 0, 0)
        _Claw ("Claw marks (u, v, angle, amount)", Vector) = (0, 0, 0, 0)
        _PrintColor ("Print colour", Color) = (0.75, 0.78, 0.72, 1)
        _Star0 ("Broken here (u, v, radius, amount)", Vector) = (0, 0, 0.4, 0)
        _Star1 ("And here", Vector) = (0, 0, 0.4, 0)
        _Mouth0 ("Mouth (u, v, half its width, how open)", Vector) = (0, 0, 0.1, 0)
        _Mouth1 ("Mouth 1", Vector) = (0, 0, 0.1, 0)
        _Mouth2 ("Mouth 2", Vector) = (0, 0, 0.1, 0)
        _Mouths ("How much of each shows", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_LAYERS

            #include "../Anomaly/Marks.hlsl"

            TEXTURE2D(_MaskTex);  SAMPLER(sampler_MaskTex);
            TEXTURE2D(_PrintTex); SAMPLER(sampler_PrintTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Reflect, _EdgeColor, _PrintColor;
                half _Absorb, _Grime, _Gloss, _Edge;
                float4 _Breath, _Hand0, _Hand1, _Hand2, _Hand3, _Claw;
                float4 _Star0, _Star1, _Mouth0, _Mouth1, _Mouth2, _Mouths;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 metres : TEXCOORD0;
                float2 unit : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs v = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = v.positionCS;
                o.positionWS = v.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = float4(i.metres, i.unit);
                o.screenPos = ComputeScreenPos(v.positionCS);
                return o;
            }

            /// One print: channel mask at a point on the pane, turned, size metres tall.
            /// What is wet runs: below its middle the print is drawn out down the pane, in streaks.
            half Print(float2 p, float4 mark, half2 channel, float size, half wet)
            {
                if (mark.w <= 0.001) return 0;
                float2 d = (p - mark.xy) / size;
                if (abs(d.x) > 0.75 || d.y > 0.75 || d.y < -2.2) return 0;
                half run = wet * saturate(-d.y * 3.0);
                half streak = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(p.x * 5.3, p.y * 0.22 + mark.x), 0).r;
                d.y /= 1.0 + run * 1.5;
                float s, c;
                sincos(mark.z, s, c);
                float2 uv = float2(d.x * c - d.y * s, d.x * s + d.y * c) + 0.5;
                if (any(uv < 0) || any(uv > 1)) return 0;
                return dot(SAMPLE_TEXTURE2D_LOD(_PrintTex, sampler_PrintTex, uv, 0).rg, channel) * mark.w * lerp(1.0, smoothstep(0.38, 0.62, streak), run);
            }

            /// A mouth in the breath of whoever isn't there. x: fog, y: the dark of it open, z: lips and teeth.
            half3 Mouth(float2 p, float4 mouth, half shows, half n)
            {
                float2 q = (p - mouth.xy) / max(mouth.z, 0.01);
                if (shows <= 0.001 || dot(q, q) > 9.0) return 0;
                half open = mouth.w;
                q += (float2(n, frac(n * 7.1)) - 0.5) * 0.1;
                // Drawn in as it opens, as a mouth is.
                q.x /= 1.0 - 0.24 * open;
                float across = saturate(1.0 - q.x * q.x);
                float bow = 0.1 * (1.0 - open) * (abs(q.x) * 1.7 - q.x * q.x * 1.7) + 0.05 * (abs(q.x) - 0.5);
                float gapeUp = across * (0.035 + 0.5 * open), gapeDown = across * (0.035 + 0.95 * open);
                float y = q.y + 0.14 * q.x * q.x * (1.0 - open * 0.6);
                float inUpper = gapeUp - bow - y, inLower = y + gapeDown;
                half within = smoothstep(0.0, 0.07, min(inUpper, inLower)) * step(abs(q.x), 1.0);
                // Lips: a roll of thicker fog round it.
                float outside = max(-inUpper, -inLower);
                half lips = smoothstep(0.26, 0.05, outside) * smoothstep(1.22, 0.9, abs(q.x)) * (1.0 - within);
                // Teeth, long ones at the top and less at the bottom, each its own length, in the shade of the lip.
                float a = q.x * 4.4 + 0.5, b = q.x * 5.0;
                float ta = abs(frac(a) - 0.5), tb = abs(frac(b) - 0.5);
                float la = 0.16 + 0.07 * Hash1(floor(a) + mouth.x * 3.0) - ta * ta * 0.3, lb = 0.1 + 0.05 * Hash1(floor(b) + mouth.y * 5.0) - tb * tb * 0.25;
                half teeth = smoothstep(la, la - 0.045, inUpper) * smoothstep(0.02, 0.12, inUpper) * smoothstep(0.49, 0.4, ta);
                teeth = max(teeth, 0.55 * smoothstep(lb, lb - 0.04, inLower) * smoothstep(0.02, 0.09, inLower) * smoothstep(0.49, 0.4, tb));
                teeth *= within * smoothstep(0.1, 0.35, open) * smoothstep(0.9, 0.5, abs(q.x));
                // The breath it is in: spread below it, where it falls, and sunk at the cheeks.
                float2 o = (q + float2(0, 0.35)) * float2(0.42, 0.44 - 0.12 * saturate(-q.y));
                half fog = smoothstep(1.0, 0.25, length(o) + (n - 0.5) * 0.7);
                fog *= 1.0 - 0.35 * smoothstep(0.35, 0.1, length(q - float2(1.25 * sign(q.x), 0.1)));
                return half3(saturate(fog * (0.42 + 0.1 * open) + lips * (0.2 + 0.18 * n)) * (1.0 - within), within, teeth) * shows;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy;
                half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, p * 0.42);
                half fine = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, p * 1.7 + 0.31).a;
                half2 border = min(i.uv.zw, 1.0 - i.uv.zw);
                half cornered = 1.0 - smoothstep(0.0, 0.32, min(border.x * 1.4, border.y * 1.1));

                // Film: thin in the middle where it was once wiped, thick in the corners.
                half film = _Grime * (mask.r * 0.05 + mask.g * 0.055 + mask.b * 0.1 + fine * 0.02);
                film *= 0.3 + cornered * 1.9;

                // Creep from the edges, its front broken by noise.
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 0.9).r * 0.6 + SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p * 3.1).a * 0.4;
                half reach = min(border.x, border.y) * 2.0;
                half creep = smoothstep(_Edge * 1.25, _Edge * 1.25 - 0.22, reach + (n - 0.5) * 0.35) * saturate(_Edge * 8.0);

                // Breath: a soft patch, densest where it was exhaled, beading as it clears.
                half breath = 0;
                if (_Breath.w > 0.001)
                {
                    float d = length((p - _Breath.xy) * float2(1.0, 1.25)) / max(_Breath.z, 0.01);
                    breath = smoothstep(1.0, 0.15, d + (n - 0.5) * 0.55) * _Breath.w;
                    breath *= 0.75 + 0.25 * fine;
                }

                half blood = saturate((_PrintColor.r - _PrintColor.g) * 4.0);
                half prints = max(max(Print(p, _Hand0, half2(1, 0), 0.34, blood), Print(p, _Hand1, half2(1, 0), 0.34, blood)),
                                  max(Print(p, _Hand2, half2(1, 0), 0.34, blood), Print(p, _Hand3, half2(1, 0), 0.34, blood)));
                half claws = Print(p, _Claw, half2(0, 1), 0.75, 0);
                // Grease is a film; blood and rot are thick enough to hide what is behind them.
                half thick = lerp(1.0, 0.4, saturate(dot(_PrintColor.rgb, half3(0.4, 0.4, 0.4)) * 1.6));
                // A hand in the fog wipes it clear and leaves its grease.
                breath *= 1.0 - prints * 0.7;

                // Mouths, all saying the same thing not quite together.
                half dark = 0, teeth = 0;
                if (dot(_Mouths, 1.0) > 0.001)
                {
                    half beads = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p * 1.3 + float2(0, _Time.y * 0.004), 0).r;
                    half3 m = max(max(Mouth(p, _Mouth0, _Mouths.x, beads), Mouth(p, _Mouth1, _Mouths.y, beads)), Mouth(p, _Mouth2, _Mouths.z, beads));
                    breath = max(breath, m.x * (0.78 + 0.4 * fine) * 1.3);
                    dark = m.y;
                    teeth = m.z;
                }

                half scatter = saturate(film + creep * 0.55 + breath * 0.62 + prints * thick + claws * 0.6);

                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 normal = normalize(i.normalWS);
                normal *= dot(normal, view) < 0 ? -1 : 1;
                float2 screenUV = i.screenPos.xy / i.screenPos.w;

                // What bends the light through it: the rings of a voice, and shards that have come loose.
                float3 lean = 0;
                half broken = 0, starred = 0;
                float pixel = max(length(ddx(i.positionWS)), length(ddy(i.positionWS)));
                if (_VoiceAt.w > 0.001)
                {
                    float3 from = i.positionWS - _VoiceAt.xyz;
                    float far = length(from);
                    lean = (from - normal * dot(from, normal)) / max(far, 0.05) * VoiceFront(far) * 0.6;
                }
                if (_Star0.w + _Star1.w > 0.001)
                {
                    half3 a = Fracture(p - _Star0.xy, max(_Star0.z, 0.01), _Star0.w, 0.13, pixel), b = Fracture(p - _Star1.xy, max(_Star1.z, 0.01), _Star1.w, 0.58, pixel);
                    broken = max(a.x, b.x);
                    half loose = max(_Star0.w * smoothstep(1.0, 0.5, a.z / max(_Star0.w, 0.05)), _Star1.w * smoothstep(1.0, 0.5, b.z / max(_Star1.w, 0.05)));
                    half shard = a.z / max(_Star0.w, 0.01) < b.z / max(_Star1.w, 0.01) ? a.y : b.y;
                    lean += (float3(frac(shard * 5.1), frac(shard * 11.7), frac(shard * 17.3)) - 0.5) * loose * 0.5;
                    // Crushed white where it was struck.
                    half2 crush = half2(smoothstep(0.2, 0.0, a.z), smoothstep(0.2, 0.0, b.z));
                    crush = smoothstep(1.0 - crush, 1.25 - crush, frac(shard * 7.3) * 0.5 + fine * 0.65);
                    starred = max(crush.x * _Star0.w, crush.y * _Star1.w);
                }
                half bends = saturate(length(lean) * 14.0);
                normal = normalize(normal + lean * 0.5);
                half fresnel = pow(1.0 - saturate(dot(normal, view)), 4.0);

                half3 lit = SampleSH(normal) * 0.6;
                half3 shine = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screenUV;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                #ifdef _LIGHT_LAYERS
                    // The light on the face of whoever is out there is on his face alone, not in the pane.
                    if (!IsMatchingLightLayer(l.layerMask, GetMeshRenderingLayer())) l.color = 0;
                #endif
                    half3 radiance = l.color * l.distanceAttenuation * l.shadowAttenuation;
                    // Lit from either side: light coming through the pane glows in the dirt more than light on its face.
                    half facing = dot(normal, l.direction);
                    half toward = saturate(dot(-l.direction, view));
                    half through = pow(toward, 40.0) * 1.3 + pow(toward, 5.0) * 0.35;
                    lit += radiance * (saturate(abs(facing)) * 0.7 + 0.12 + through);
                    shine += radiance * pow(saturate(dot(normal, normalize(l.direction + view))), _Gloss) * step(0, facing);
                LIGHT_LOOP_END
            #endif

                // The dirt glows in the light but never whites out: what is behind it must still be seen.
                half bright = max(lit.r, max(lit.g, lit.b));
                lit *= 1.0 / (1.0 + bright * 0.55);

                half3 dirt = lerp(half3(0.6, 0.62, 0.54), _EdgeColor.rgb, saturate(creep * 5.0));
                dirt = lerp(dirt, half3(0.8, 0.86, 0.86), breath);
                dirt = lerp(dirt, _PrintColor.rgb, saturate(prints * lerp(1.0, 5.0, blood) + claws));
                // A lamp mirrored in the pane is a glint, not a second lamp.
                shine /= 1.0 + max(shine.r, max(shine.g, shine.b)) * 6.0;
                half3 colour = dirt * lit * scatter + shine * (1.1 - scatter) + _Reflect.rgb * fresnel;
                half alpha = saturate(_Absorb + scatter * 0.85 + fresnel * 0.35);
                // Behind the mouth there is nothing.
                alpha = lerp(alpha, 1.0, dark * 0.93);
                colour = lerp(colour, half3(0.004, 0.002, 0.002) + half3(0.012, 0.0012, 0.001) * lit * (0.4 + mask.r), dark * 0.96);
                colour += teeth * half3(0.2, 0.18, 0.13) * (lit * 0.7 + 0.04) * (0.6 + 0.8 * mask.r);
                // The pane's own tint darkens and greens what is behind it.
                colour += _Tint.rgb * lit * _Absorb * 0.05;
                if (bends > 0.001)
                {
                    // The hall, bent, each colour by its own amount.
                    float2 offset = WorldToScreen(i.positionWS + lean * 0.11) - screenUV;
                    half3 hall = SpectralSceneColor(screenUV, offset, 1.3);
                    colour += hall * (1.0 - alpha) * bends;
                    alpha = lerp(alpha, 1.0, bends);
                    colour += (0.02 + 0.25 * lit) * saturate(dot(lean, lean) * 5.0) * step(broken, 0.5);
                }
                half white = max(broken, starred * (0.5 + 0.5 * fine));
                colour = lerp(colour, (0.05 + 0.75 * lit) * half3(0.86, 0.95, 0.92), white * 0.8);
                alpha = lerp(alpha, 1.0, white * 0.8);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
