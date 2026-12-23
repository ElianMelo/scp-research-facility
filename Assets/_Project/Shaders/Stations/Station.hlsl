// Shared by the glasses of the countermeasure stations (CountermeasureStation): a flat pane set into a
// plate on the wall, behind which there is a little room. at is the place on the pane from -1 to 1; Look
// gives the same place on something that lies deeper, so that it slides behind the rim as the head moves.
// A pane never shows an amount, only what kind of thing is wrong: how far off it is belongs to the hand.

#ifndef SCP_STATION_INCLUDED
#define SCP_STATION_INCLUDED

#include "../VFX/VfxCore.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 at : TEXCOORD0;
    float3 ray : TEXCOORD1;
    float2 shape : TEXCOORD2;
};

Varyings vert(Attributes i)
{
    Varyings o;
    float3 ws = TransformObjectToWorld(i.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(ws);
    o.at = i.uv * 2.0 - 1.0;
    float3 x = mul((float3x3)UNITY_MATRIX_M, float3(1, 0, 0)), y = mul((float3x3)UNITY_MATRIX_M, float3(0, 1, 0)), z = mul((float3x3)UNITY_MATRIX_M, float3(0, 0, 1));
    float3 v = ws - _WorldSpaceCameraPos;
    // In half widths and half heights of the pane.
    o.ray = float3(dot(v, x) / dot(x, x) * 2.0, dot(v, y) / dot(y, y) * 2.0, dot(v, normalize(z)));
    o.shape = float2(length(x), length(y));
    return o;
}

/// The same line of sight, metres further in.
float2 Look(Varyings i, float metres) { return i.at + i.ray.xy / max(i.ray.z, 0.05) * metres; }

/// The lamp of the room in the curve of the glass.
half Glint(float2 p)
{
    half r = length(p);
    half2 way = p / max(r, 1e-3);
    return smoothstep(0.05, 0.0, abs(r - 0.84)) * smoothstep(0.55, 1.0, dot(way, normalize(half2(-0.55, 0.83)))) * 0.16
        + smoothstep(0.03, 0.0, abs(r - 0.88)) * smoothstep(0.8, 1.0, dot(way, normalize(half2(0.6, -0.8)))) * 0.06;
}

half Fbm(float2 p) { return SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p).r; }

#endif
