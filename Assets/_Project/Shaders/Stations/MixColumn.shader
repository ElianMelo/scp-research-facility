// The glass column of the NEUTRALIZER: what has been poured, in layers by weight, acid under caustic under
// oil, which swirl together while something runs in or is drawn off and settle again. It shows the
// operator their own mixture, never the one that is wanted. The part stands on its own origin, Y up.
Shader "SCP/Stations/MixColumn"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex ("Noise", 2D) = "gray" {}
        _Height ("Height", Float) = 0.26
        _Levels ("Acid, caustic, oil, all", Vector) = (0, 0, 0, 0)
        _Pour ("Taps open: acid, caustic, oil, drain", Vector) = (0, 0, 0, 0)
        _Stir ("Stirred", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vertColumn
            #pragma fragment frag
            #pragma target 3.5
            #include "Station.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Levels, _Pour;
                float _Height, _Stir;
            CBUFFER_END

            struct Skin { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Seen { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float y : TEXCOORD2; };

            Seen vertColumn(Skin i)
            {
                Seen o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.y = i.positionOS.y / _Height;
                return o;
            }

            static const half3 Acid = half3(0.78, 0.8, 0.07), Caustic = half3(0.62, 0.76, 0.86), Oil = half3(0.72, 0.27, 0.03);

            half4 frag(Seen i) : SV_Target
            {
                float t = _Time.y;
                half3 n = normalize(i.normalWS), v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half facing = saturate(dot(n, v));
                // Across the tube as the eye has it, -1 to 1.
                float3 side = normalize(cross(float3(0, 1, 0), v));
                float x = dot(n, side);
                float y = i.y;

                // Boundaries that slop and run into each other as it is stirred.
                float slop = _Stir * (0.02 * sin(x * 3.0 + t * 7.0) + 0.012 * sin(x * 7.0 - t * 11.0));
                float swirl = (Fbm(float2(x * 0.22 + t * 0.12, y * 0.9 - t * 0.22)) - 0.5) * _Stir * 0.55;
                float top = _Levels.w + slop, one = _Levels.x, two = _Levels.x + _Levels.y;
                float blur = 0.007 + _Stir * 0.09, at = y + swirl * smoothstep(0.0, 0.2, _Levels.w);
                half a = 1.0 - smoothstep(one - blur, one + blur, at), ab = 1.0 - smoothstep(two - blur, two + blur, at);
                a *= step(0.0005, _Levels.x);
                half3 mix = Acid * a + Caustic * saturate(ab - a) + Oil * (1.0 - max(ab, a));
                // With no oil on top the last of it is what is there.
                if (_Levels.z < 0.0005) mix = Acid * a + Caustic * (1.0 - a);
                if (_Levels.y + _Levels.z < 0.0005) mix = Acid;

                half milk = saturate(ab - a);
                half depth = facing * 0.75 + 0.18;
                half cloud = Fbm(float2(x * 0.3, y * 1.4 - t * 0.02) + swirl) * 0.5 + 0.6;
                half3 body = mix * depth * lerp(0.62, 0.5 * cloud + 0.12, milk);
                // The line between two layers, and bubbles that come up through them.
                half seam = smoothstep(0.012, 0.0, abs(at - one)) * step(0.004, _Levels.x) * step(0.004, _Levels.y + _Levels.z) + smoothstep(0.012, 0.0, abs(at - two)) * step(0.004, _Levels.z) * step(0.004, two);
                body *= 1.0 - 0.45 * saturate(seam) * (1.0 - _Stir);
                float2 cell = float2(x * 2.6, y * 9.0 - t * 1.6);
                float2 f = frac(cell) - 0.5;
                half bubble = smoothstep(0.2, 0.1, length(f)) * step(0.62, Hash2(floor(cell)));
                body += bubble * _Stir * 0.35 * mix;

                half wet = smoothstep(0.004, -0.004, y - top) * step(0.002, _Levels.w);
                // Over it: dark glass, and whatever is running in.
                half3 empty = half3(0.014, 0.02, 0.018) * (1.2 - facing);
                half run = max(_Pour.x, max(_Pour.y, _Pour.z));
                half3 stream = _Pour.x >= run ? Acid : _Pour.y >= run ? Caustic : Oil;
                half thread = smoothstep(0.17, 0.1, abs(x + 0.03 * sin(y * 40.0 - t * 24.0))) * run * step(0.0, facing - 0.2);
                empty = lerp(empty, stream * (0.55 + 0.3 * sin(y * 60.0 + t * 40.0)), thread);
                half3 col = lerp(empty, body, wet);
                // The skin of it, seen from a little over.
                col += smoothstep(0.012, 0.0, abs(y - top)) * step(0.002, _Levels.w) * (mix * 0.6 + 0.12);
                // The glass.
                col += smoothstep(0.1, 0.0, abs(x + 0.62)) * 0.22 * half3(1, 0.88, 0.72) + smoothstep(0.05, 0.0, abs(x - 0.75)) * 0.07 + pow(1.0 - facing, 3.0) * 0.05;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
