// The light that a lit part of a control (SCP/Controls/Glow) throws on what is round it, worked out from
// the shape and the height of that part and not from a lamp: a point light in a key makes a spot on the
// desk beside it, where a backlit keyboard has light that comes out from under the cap on every side.
//
// It is a box round the lit part. Each pixel's point and normal are found from the depth and normals of
// what is drawn there (projection, VfxCore), so the light lies on the real surfaces: the floor and the
// inner walls of a key frame, the sides of the keys next to it, the panel, the operator's fingers.
//   nearest point   of the edge of a cap (pad), of a ring or of a bar as far as it is lit: a source as
//                   long as the part itself, so there is no hot spot anywhere;
//   facing          a surface has to look at it. Light from below reaches no top;
//   own cap         what stands inside the lit part gets none of it;
//   rim             what lies outside the frame it stands in gets none either.
Shader "SCP/Controls/Spill"
{
    Properties
    {
        _Glow ("Light", Color) = (1, 0.55, 0.15, 1)
        _Level ("Level", Float) = 0
        _Fail ("Failing", Range(0, 1)) = 0
        _Fill ("Lit up to, along the ring or bar (above 1: all of it)", Float) = 2
        _Shape ("0 pad, 1 ring, 2 bar", Float) = 0
        _Spill ("Half its size or its radius, its height, its reach (metres)", Vector) = (0.02, 0.02, 0.003, 0.05)
        _Rim ("The rim round it: middle and half its size", Vector) = (0, 0, 0, 0)
        _Arc ("Ring: first degree and span; bar: first metre and span", Vector) = (0, 360, 0, 0)
        _Seed ("Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Spill"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            // Its far sides, wherever something stands in front of them: it is drawn with the camera inside it too.
            Cull Front
            ZTest GEqual

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "../VFX/VfxCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Glow, _Spill, _Rim, _Arc;
                float _Level, _Fail, _Fill, _Shape, _Seed;
            CBUFFER_END

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return _Level > 0.002 ? TransformObjectToHClip(positionOS.xyz) : float4(2, 2, 2, 1);
            }

            half4 frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(positionCS);
                float raw;
                float3 at = ScenePosition(screen, raw);
                float3 p = TransformWorldToObject(at);
                float3 n = TransformWorldToObjectNormal(SceneNormal(screen, at));

                float3 q = float3(0, _Spill.z, 0);
                float lit = 1.0;
                if (_Shape < 0.5)
                {
                    // The edge of a cap with rounded corners, a lamp under its middle.
                    const float corner = 0.006;
                    float2 inner = _Spill.xy - corner, side = float2(p.x < 0 ? -1 : 1, p.z < 0 ? -1 : 1), e = abs(p.xz) - inner;
                    float2 out2 = max(e, 0.0);
                    float off = length(out2) + min(max(e.x, e.y), 0.0) - corner;
                    q.xz = side * (min(abs(p.xz), inner) + out2 / max(length(out2), 1e-5) * corner);
                    lit = smoothstep(-0.0008, 0.0006, off) * lerp(1.0, 0.55, smoothstep(0.95, 1.4, length(q.xz / _Spill.xy)));
                }
                else if (_Shape < 1.5)
                {
                    float r = length(p.xz);
                    q.xz = p.xz / max(r, 1e-5) * _Spill.x;
                    lit = smoothstep(_Spill.x - 0.003, _Spill.x, r);
                    float along = frac((atan2(p.x, p.z) * 57.29578 - _Arc.x) / 360.0 + 1.0) * 360.0 / _Arc.y;
                    // The farther from the ring, the softer the end of the lit part.
                    float soft = 0.015 + saturate((r - _Spill.x) / _Spill.w) * 0.09;
                    if (_Fill <= 1.0) lit *= max(0.04, 1.0 - smoothstep(_Fill - soft, _Fill + soft, along));
                    // Past both ends of an arc it dies away.
                    if (_Arc.y < 359.0) lit *= along <= 1.0 ? 1.0 : saturate(1.0 - min(along - 1.0, 360.0 / _Arc.y - along) / soft);
                }
                else
                {
                    float2 ends = _Fill <= 1.0 ? float2(_Arc.x, _Arc.x + _Arc.y * saturate(_Fill)) : float2(-_Spill.y, _Spill.y);
                    q.x = clamp(p.x, -_Spill.x, _Spill.x);
                    q.z = clamp(p.z, ends.x, ends.y);
                }
                if (_Rim.z > 0.0)
                {
                    float2 past = abs(p.xz - _Rim.xy) - _Rim.zw;
                    lit *= 1.0 - smoothstep(0.0, 0.0015, max(past.x, past.y));
                }

                float3 to = q - p;
                float d = length(to);
                // The plastic is thick: its light comes round a corner a little.
                float facing = saturate((dot(n, to) / max(d, 1e-5) + 0.2) / 1.2);
                float near = _Spill.w * 0.2, window = saturate(1.0 - d / _Spill.w);
                float light = window * window * near / (near + d) * facing * lit;

                float grain = frac(sin(dot(floor(positionCS.xy), float2(12.9898, 78.233)) + floor(_Time.y * 22.0) * 3.7) * 43758.5453);
                float3 colour = lerp(_Glow.rgb, float3(0.5, 0.55, 0.48) * lerp(0.5, 1.2, grain), _Fail);
                return half4(colour * light * _Level, 0);
            }
            ENDHLSL
        }
    }
}
