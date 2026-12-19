// Shared building blocks for the chamber effects. Each function is one of the standard real-time
// VFX techniques, written so the effect shaders read as a stack of them:
//
//   panning noise      two noise layers scrolling at different scales and directions, multiplied,
//                      so the motion never looks like one texture sliding (Real Time VFX forum).
//   UV distortion      a low-frequency noise vector, remapped to -1..1 and scaled small, added to
//                      the UVs of the detail noise so it wobbles organically.
//   flow map           Valve's two-phase flow (Vlachos, "Water Flow in Portal 2", SIGGRAPH 2010):
//                      the texture is pushed along a per-pixel vector field in two copies half a
//                      cycle apart, each faded out as it resets, with a noise phase offset to hide
//                      the pulse.
//   edge falloff       a radial (particles) or rectangular (meshes) fade, its border bent by noise
//                      so silhouettes billow instead of reading as circles or quads.
//   opacity mask       alpha erosion: the particle's alpha is the threshold a noise mask is cut at,
//                      so smoke breaks apart as it dies instead of fading uniformly.
//   soft particles     depth fade against the camera depth texture where a sprite meets geometry.
//   depth gradient     the scene depth behind a fragment minus its own: how much volume the eye
//                      looks through (thickness), and a contact band where a volume meets a surface.
//   curvature mask     |dN|/|dP| from screen derivatives: 1/radius of the surface, high on tight
//                      edges, so frost and corrosion start on edges first, as they do on real metal.
//   vertex displacement sampled in the vertex stage (LOD 0) and pushed along the normal.
//   spectral dispersion refraction split across seven wavelengths, each with its own offset and
//                      spectral colour, instead of a three-tap RGB split.
//
// The chamber is seen through a 320x240 CCTV feed at 12 fps: everything here favours big, slow
// shapes and value contrast over fine detail.

#ifndef SCP_VFX_CORE_INCLUDED
#define SCP_VFX_CORE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

TEXTURE2D(_NoiseTex);   SAMPLER(sampler_NoiseTex);   // R, G: decorrelated fbm  B: cellular  A: fine wisps
TEXTURE2D(_FlowTex);    SAMPLER(sampler_FlowTex);    // RG: curl-noise flow vectors (0.5 = still)  B: phase noise

// ---------------------------------------------------------------- noise

/// One scrolling noise layer. scaleSpeed: xy = tiling, zw = scroll in tiles per second.
half NoiseLayer(float2 uv, float4 scaleSpeed, half4 channel, float seed)
{
    float2 p = uv * scaleSpeed.xy + scaleSpeed.zw * _Time.y + seed * float2(0.37, 0.71);
    return dot(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p), channel);
}

/// Panning noise: two layers at different scales moving in different directions, multiplied and
/// renormalised, so the pattern evolves rather than slides.
half PanningNoise(float2 uv, float4 layerA, float4 layerB, float seed)
{
    half a = NoiseLayer(uv, layerA, half4(1, 0, 0, 0), seed);
    half b = NoiseLayer(uv, layerB, half4(0, 0, 0, 1), seed * 1.7);
    return saturate(a * (0.45 + b * 1.1));
}

/// UV distortion vector in -1..1 from the two fbm channels, scrolled.
float2 DistortionVector(float2 uv, float4 scaleSpeed, float seed)
{
    float2 p = uv * scaleSpeed.xy + scaleSpeed.zw * _Time.y + seed * float2(0.53, 0.29);
    return SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p).rg * 2.0 - 1.0;
}

float2 DistortionVectorLod(float2 uv, float4 scaleSpeed, float seed)
{
    float2 p = uv * scaleSpeed.xy + scaleSpeed.zw * _Time.y + seed * float2(0.53, 0.29);
    return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p, 0).rg * 2.0 - 1.0;
}

// ---------------------------------------------------------------- flow map

/// Flow vector in -1..1 and the per-pixel phase offset that hides the two-phase pulse.
float3 FlowVector(float2 uv)
{
    half3 f = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, uv).rgb;
    return float3(f.rg * 2.0 - 1.0, f.b);
}

/// Two-phase flow sample of the noise texture: uv pushed along flow, speed in cycles per second,
/// strength in UV units travelled per cycle.
half4 FlowNoise(float2 uv, float2 flow, float phaseOffset, float speed, float strength)
{
    float t = _Time.y * speed + phaseOffset;
    float p0 = frac(t);
    float p1 = frac(t + 0.5);
    half w = abs(p0 - 0.5) * 2.0; // 1 while layer A resets: show layer B
    half4 a = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv - flow * p0 * strength);
    half4 b = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv - flow * p1 * strength + 0.5);
    return lerp(a, b, w);
}

// ---------------------------------------------------------------- masks

/// Radial edge falloff for a particle quad: 1 at the centre, 0 at the rim. bend distorts the
/// radius by a noise vector so the silhouette billows; power shapes the profile.
half EdgeFalloffRadial(float2 uv, float2 bend, half power)
{
    float2 c = uv * 2.0 - 1.0 + bend;
    half r = saturate(1.0 - length(c));
    return pow(r, power);
}

/// Rectangular edge falloff for a mesh strip: fades within width of every UV border.
half EdgeFalloffRect(float2 uv, half2 width)
{
    half2 e = smoothstep(0, width, uv) * smoothstep(0, width, 1.0 - uv);
    return e.x * e.y;
}

/// Opacity mask (alpha erosion): the mask is cut at threshold with a soft edge. Threshold 0 shows
/// the whole mask, 1 erodes it away.
half Erode(half mask, half threshold, half softness)
{
    return smoothstep(threshold, threshold + softness, mask);
}

/// The band just inside an erosion edge, for a hot rim on dissolving material.
half ErodeEdge(half mask, half threshold, half width)
{
    half d = mask - threshold;
    return saturate(1.0 - abs(d - width * 0.5) / max(width * 0.5, 1e-4)) * step(0, d);
}

half Fresnel(float3 normalWS, float3 viewDirWS, half power)
{
    return pow(1.0 - saturate(abs(dot(normalize(normalWS), viewDirWS))), power);
}

/// Curvature mask from screen-space derivatives: |dN| / |dP| is 1/radius of the surface under the
/// pixel. scale is the radius in metres that counts as fully curved (0.05 = 5 cm edges).
half CurvatureMask(float3 normalWS, float3 positionWS, half scale)
{
    float dn = length(fwidth(normalWS));
    float dp = length(fwidth(positionWS));
    return saturate(dn / max(dp, 1e-5) * scale);
}

/// Object-space triplanar sample of one noise channel, for meshes whose UVs can't be trusted.
half TriplanarNoise(float3 p, float3 n, float4 scaleSpeed, half4 channel)
{
    float3 w = pow(abs(n), 4.0);
    w /= dot(w, 1.0);
    float2 drift = scaleSpeed.zw * _Time.y;
    half x = dot(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.zy * scaleSpeed.x + drift), channel);
    half y = dot(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xz * scaleSpeed.x + drift), channel);
    half z = dot(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xy * scaleSpeed.x + drift), channel);
    return x * w.x + y * w.y + z * w.z;
}

half TriplanarNoiseLod(float3 p, float3 n, float4 scaleSpeed, half4 channel)
{
    float3 w = pow(abs(n), 4.0);
    w /= dot(w, 1.0);
    float2 drift = scaleSpeed.zw * _Time.y;
    half x = dot(SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p.zy * scaleSpeed.x + drift, 0), channel);
    half y = dot(SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p.xz * scaleSpeed.x + drift, 0), channel);
    half z = dot(SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p.xy * scaleSpeed.x + drift, 0), channel);
    return x * w.x + y * w.y + z * w.z;
}

// ---------------------------------------------------------------- depth

float SceneEyeDepth(float2 screenUV)
{
    return LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
}

/// Soft particles: 0 where the fragment touches the scene, 1 once it is distance in front of it.
half SoftParticleFade(float sceneEye, float fragEye, half distance)
{
    return saturate((sceneEye - fragEye) / max(distance, 1e-4));
}

/// Fades sprites that come too close to the camera, so they never fill the lens.
half NearCameraFade(float fragEye, half nearDistance, half range)
{
    return saturate((fragEye - nearDistance) / max(range, 1e-4));
}

/// Depth gradient: how much of the scene lies behind the fragment, 0 at contact, 1 at range.
/// Read as the volume's thickness along the view ray.
half DepthGradient(float sceneEye, float fragEye, half range)
{
    return saturate((sceneEye - fragEye) / max(range, 1e-4));
}

/// The band where a volume or beam meets a surface (1 at contact, 0 beyond width).
half DepthContact(float sceneEye, float fragEye, half width)
{
    return 1.0 - saturate(abs(sceneEye - fragEye) / max(width, 1e-4));
}

// ---------------------------------------------------------------- colour

/// Approximate colour of light across the visible spectrum: t = 0 red (long), 1 violet (short).
half3 SpectrumColor(half t)
{
    half h = t * 0.76;
    half3 c = saturate(abs(frac(h + half3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
    return c * c;
}

/// Spectral dispersion of the scene behind a refracting volume: the offset is spread across seven
/// wavelengths (short ones bend most, like a prism) and recombined weighted by each one's colour,
/// so a white edge splits into a continuous red-to-violet fringe.
half3 SpectralSceneColor(float2 screenUV, float2 offset, half spread)
{
    half3 sum = 0;
    half3 weight = 0;
    [unroll] for (int i = 0; i < 7; i++)
    {
        half t = i / 6.0;
        half3 w = SpectrumColor(t);
        float2 o = offset * (1.0 + (t - 0.5) * spread);
        sum += SampleSceneColor(screenUV + o) * w;
        weight += w;
    }
    return sum / max(weight, 1e-4);
}

half Luma(half3 c) { return dot(c, half3(0.299, 0.587, 0.114)); }

// ---------------------------------------------------------------- lighting

/// Light reaching a point inside a volume (no surface normal): ambient plus every light's colour
/// times its distance and spot attenuation. Smoke and gas take on the chamber's lamps this way.
half3 VolumeLighting(float3 positionWS, float2 screenUV)
{
    half3 light = SampleSH(half3(0, 1, 0));
    Light mainLight = GetMainLight();
    light += mainLight.color * mainLight.distanceAttenuation;

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light l = GetAdditionalLight(lightIndex, positionWS);
        light += l.color * l.distanceAttenuation;
    LIGHT_LOOP_END
#endif
    return light;
}

#endif
