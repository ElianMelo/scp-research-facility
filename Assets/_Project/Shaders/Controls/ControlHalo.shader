// The light a lit ring (SCP/Controls/Glow) throws on the panel it is set in: a flat skirt round the
// ring, brightest against it and gone at its edge, lit only as far round as the ring is. A point light
// in the middle of a knob would make a spot under it instead of a glow round it.
Shader "SCP/Controls/Halo"
{
    Properties
    {
        _Glow ("Light", Color) = (1, 0.55, 0.15, 1)
        _Level ("Level", Float) = 0
        _Fail ("Failing", Range(0, 1)) = 0
        _Fill ("Lit up to, round the ring (above 1: all of it)", Float) = 2
        _Scale ("From radius, to radius (metres)", Vector) = (0.07, 0.1, 0, 0)
        _Arc ("First degree and span", Vector) = (0, 360, 0, 0)
        _Seed ("Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Halo"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Glow, _Scale, _Arc;
                float _Level, _Fail, _Fill, _Seed;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
            };

            Varyings vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionOS = positionOS.xyz;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionOS.xz;
                float r = length(p);
                float out01 = saturate((r - _Scale.x) / (_Scale.y - _Scale.x));
                float fall = pow(1.0 - out01, 2.4);
                float along = frac((atan2(p.x, p.y) * 57.29578 - _Arc.x) / 360.0 + 1.0) * 360.0 / _Arc.y;
                // The farther from the ring, the softer the end of the lit part.
                float soft = 0.015 + out01 * 0.09;
                float lit = 1.0;
                if (_Fill <= 1.0) lit = max(0.04, 1.0 - smoothstep(_Fill - soft, _Fill + soft, along));
                if (_Arc.y < 359.0)
                {
                    // Past both ends of an arc it dies away.
                    float whole = 360.0 / _Arc.y, before = whole - along;
                    lit *= along <= 1.0 ? 1.0 : saturate(1.0 - min(along - 1.0, before) / soft);
                }
                float grain = frac(sin(dot(floor(i.positionCS.xy), float2(12.9898, 78.233)) + floor(_Time.y * 22.0) * 3.7) * 43758.5453);
                float3 light = lerp(_Glow.rgb, float3(0.5, 0.55, 0.48) * lerp(0.5, 1.2, grain), _Fail);
                return half4(light * max(0.0, _Level - 0.1) * fall * lit * 0.34, 0);
            }
            ENDHLSL
        }
    }
}
