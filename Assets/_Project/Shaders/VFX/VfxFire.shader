// Fire, for the burner, the grate and what a HEAT injection throws. Two uses:
//
//   particles (_Card 0)  tongues and rolling balls of flame.
//   a card    (_Card 1)  one tall flame standing on the burner: a quad turned to the camera, _Power high.
//
//   tongues    panning noise drawn upwards, bent by a second noise (UV distortion), the more the higher.
//   opacity    the flame's shape is eaten away towards its tip and with age (alpha erosion).
//   heat       density minus age is a temperature, and the temperature a colour (black body): white at
//              the root, orange, then dark red; past that it is soot, which covers instead of glowing.
//   depth      soft where it touches things.
//
// Particle vertex streams: Position, Color, UV, AgePercent, StableRandom.x (TEXCOORD0).
Shader "SCP/VFX/Fire"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        [HDR] _Boost ("Brightness", Color) = (1.25, 1.15, 1.05, 1)
        _Card ("Card instead of particles", Range(0, 1)) = 0
        _Power ("Power (card)", Range(0, 1)) = 1
        _Rise ("Rise", Float) = 0.9
        _Tongues ("Tongues (tiling xy)", Vector) = (0.42, 0.3, 0, 0)
        _Bend ("UV distortion", Range(0, 0.6)) = 0.22
        _Soot ("Soot", Range(0, 1)) = 0.5
        _SoftDistance ("Soft particle distance (m)", Float) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+3" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "FireForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Boost;
                half _Card, _Power, _Rise, _Bend, _Soot, _SoftDistance;
                float4 _Tongues;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 uvAgeSeed : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                if (_Card > 0.5)
                {
                    // Standing on its foot, turned to the camera round the upright.
                    float3 foot = TransformObjectToWorld(float3(0, 0, 0));
                    float2 size = float2(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21));
                    float3 to = _WorldSpaceCameraPos - foot;
                    float3 side = normalize(cross(float3(0, 1, 0), float3(to.x, 0, to.z)));
                    float high = i.uvAgeSeed.y;
                    float sway = (SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(0.13, _Time.y * 0.21 - high * 0.2), 0).r - 0.5) * 0.5 * high * high;
                    float3 ws = foot + side * (((i.uvAgeSeed.x - 0.5) + sway) * size.x) + float3(0, 1, 0) * high * size.y * (0.35 + 0.65 * _Power);
                    o.positionCS = _Power > 0.004 ? TransformWorldToHClip(ws) : float4(2, 2, 2, 1);
                    o.color = half4(1, 1, 1, 1);
                    o.uvAgeSeed = float4(i.uvAgeSeed.xy, 0, 0.37);
                }
                else
                {
                    o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                    o.color = i.color;
                    o.uvAgeSeed = i.uvAgeSeed;
                }
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uvAgeSeed.xy;
                half age = i.uvAgeSeed.z;
                float seed = i.uvAgeSeed.w * 19.0;
                float t = _Time.y * _Rise;

                float2 bend = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv * float2(0.35, 0.28) + float2(seed, -t * 0.55)).rg - 0.5;
                float2 at = uv + bend * _Bend * lerp(1.0, uv.y * 1.6 + 0.15, _Card);
                half big = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, at * _Tongues.xy + float2(seed * 1.3, -t * 0.62)).r;
                half small = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, at * _Tongues.xy * 2.3 + float2(-seed, -t * 1.15)).g;
                half fuel = big * 0.68 + small * 0.42;

                half shape, eaten;
                if (_Card > 0.5)
                {
                    // Wide at the foot, drawn to nothing at the tip.
                    half x = abs(at.x - 0.5) * 2.0;
                    half width = lerp(0.6, 0.2, pow(saturate(uv.y), 0.8)) * smoothstep(-0.03, 0.1, uv.y);
                    shape = smoothstep(0.0, 0.75, 1.0 - x / max(width, 0.01));
                    eaten = saturate(uv.y * 0.62 + 0.24);
                }
                else
                {
                    shape = saturate(1.0 - length(at * 2.0 - 1.0));
                    shape = smoothstep(0.0, 0.75, shape);
                    eaten = 0.3 + age * 0.5 + (1.0 - i.color.a) * 0.25;
                }
                // Thin sheets of flame with dark between them: the noise is sharpened before it burns.
                fuel = smoothstep(0.22, 0.82, fuel);
                half burn = shape * (fuel * 1.3 + 0.12) - eaten;
                half mask = smoothstep(0.0, 0.2, burn);
                half heat = saturate(0.3 + burn * 0.62 - age * 0.22 * (1.0 - _Card));
                half3 colour = Blackbody(heat) * _Boost.rgb;

                // What has stopped burning is smoke.
                half soot = saturate(shape * (fuel + 0.25) - eaten * 0.55 + 0.05) * _Soot * smoothstep(0.35, 0.8, lerp(age, uv.y, _Card)) * (1.0 - mask);

                float eye = i.screenPos.w;
                half soft = SoftParticleFade(SceneEyeDepth(i.screenPos.xy / i.screenPos.w), eye, _SoftDistance) * NearCameraFade(eye, 0.3, 0.5);
                half alpha = (mask * 0.72 + soot * 0.6) * soft;
                half level = lerp(1.0, _Power, _Card) * lerp(i.color.a, 1.0, _Card * 0.5);
                return half4(colour * mask * soft * (0.4 + 0.6 * level) + half3(0.02, 0.014, 0.01) * soot * soft, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
