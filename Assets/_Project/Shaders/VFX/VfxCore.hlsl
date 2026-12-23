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
//                      spectral colour, instead of a three-tap RGB split; and thin film, the bands of
//                      colour a layer of oil or solvent gives off as it changes thickness.
//   projection         a full-screen quad that finds, from the depth texture, the point of the room
//                      behind each pixel, and paints on it. What it paints lies on the real walls and
//                      furniture, whatever their meshes and UVs (Otherworld, ChamberSurface).
//   puff lighting      each particle lit as a ball of vapour, not a card: lamps wrap round a normal
//                      made from its UVs, and shine through it when they are behind it.
//
// The chamber is seen through a 480x360 CCTV feed at 12 fps: everything drawn in it favours big,
// slow shapes and value contrast over fine detail. The control room is seen at full resolution.
//
// Lights have rendering layers here (the subject has lamps of its own, the halls have theirs), so
// every shader that loops over lights needs  #pragma multi_compile_fragment _ _LIGHT_LAYERS  or it
// takes light that was never meant for it.

#ifndef SCP_VFX_CORE_INCLUDED
#define SCP_VFX_CORE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

TEXTURE2D(_NoiseTex);   SAMPLER(sampler_NoiseTex);   // R, G: decorrelated fbm  B: cellular  A: fine wisps
TEXTURE2D(_FlowTex);    SAMPLER(sampler_FlowTex);    // RG: curl-noise flow vectors (0.5 = still)  B: phase noise
TEXTURE2D(_DecayTex);   SAMPLER(sampler_DecayTex);   // R: rust  G: sinew  B: number of each flake  A: distance from its edge
TEXTURE2D(_CrystalTex); SAMPLER(sampler_CrystalTex); // R: frost ferns  G: cracks  B: blisters  A: specks

/// The stencil bit of what an effect on the whole view must leave alone: the operator's arms, the
/// monitor's glass, the lights of the controls, a subject that has its own shell.
#define SCP_SPARED 64

float Hash1(float p)
{
    p = frac(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return frac(p);
}

float Hash2(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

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

/// The same two at the finest level, for the vertex stage and for heights whose slope is taken.
float3 FlowVectorLod(float2 uv)
{
    half3 f = SAMPLE_TEXTURE2D_LOD(_FlowTex, sampler_FlowTex, uv, 0).rgb;
    return float3(f.rg * 2.0 - 1.0, f.b);
}

half4 FlowNoiseLod(float2 uv, float2 flow, float phaseOffset, float speed, float strength)
{
    float t = _Time.y * speed + phaseOffset;
    float p0 = frac(t);
    float p1 = frac(t + 0.5);
    half w = abs(p0 - 0.5) * 2.0;
    half4 a = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv - flow * p0 * strength, 0);
    half4 b = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, uv - flow * p1 * strength + 0.5, 0);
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

// ---------------------------------------------------------------- projection

/// The point of the scene behind a pixel.
float3 ScenePosition(float2 screenUV, out float rawDepth)
{
    rawDepth = SampleSceneDepth(screenUV);
#if !UNITY_REVERSED_Z
    rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1, rawDepth);
#endif
    return ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
}

bool IsSky(float rawDepth)
{
#if UNITY_REVERSED_Z
    return rawDepth <= 1e-6;
#else
    return rawDepth >= 1.0 - 1e-6;
#endif
}

/// Its normal, bumps and all, from the normals drawn for the ambient occlusion; from the slope of the
/// depth where a shader didn't draw one.
half3 SceneNormal(float2 screenUV, float3 positionWS)
{
    half3 n = SampleSceneNormals(screenUV);
    if (dot(n, n) > 0.25) return normalize(n);
    float3 slope = cross(ddy(positionWS), ddx(positionWS));
    return normalize(slope * (dot(slope, _WorldSpaceCameraPos - positionWS) < 0 ? -1.0 : 1.0) + 1e-6);
}

/// Curvature mask of the scene itself: above 0 on edges that stick out, below 0 in corners and
/// folds, read from how the normals open or close across a few pixels.
half SceneCurvature(float2 screenUV, half pixels)
{
    float2 t = pixels / _ScaledScreenParams.xy;
    float3x3 v = (float3x3)UNITY_MATRIX_V;
    half right = mul(v, SampleSceneNormals(screenUV + float2(t.x, 0))).x - mul(v, SampleSceneNormals(screenUV - float2(t.x, 0))).x;
    half up = mul(v, SampleSceneNormals(screenUV + float2(0, t.y))).y - mul(v, SampleSceneNormals(screenUV - float2(0, t.y))).y;
#if UNITY_UV_STARTS_AT_TOP
    up = -up;
#endif
    return clamp((right + up) * 0.5, -1.0, 1.0);
}

float2 WorldToScreen(float3 positionWS) { return ComputeNormalizedDeviceCoordinates(positionWS, UNITY_MATRIX_VP); }

/// Metres on whichever of the world's planes a surface faces most, up the wall being up in them, and
/// the two directions they run in, laid on the surface.
float2 PlanarMetres(float3 positionWS, half3 normalWS, out float3 across, out float3 along)
{
    float3 a = abs(normalWS);
    float2 uv;
    if (a.y > 0.66) { across = float3(1, 0, 0); along = float3(0, 0, 1); uv = positionWS.xz; }
    else if (a.x > a.z) { across = float3(0, 0, 1); along = float3(0, 1, 0); uv = positionWS.zy; }
    else { across = float3(1, 0, 0); along = float3(0, 1, 0); uv = positionWS.xy; }
    across = normalize(across - normalWS * dot(across, normalWS));
    along = normalize(along - normalWS * dot(along, normalWS));
    return uv;
}

/// A full-screen quad's vertex, from its uv. Only for the camera it hangs in front of (offset is the
/// quad's own distance from it): any other camera that happens to see it draws nothing.
float4 ScreenQuad(float2 uv)
{
    float3 at = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    if (distance(at, _WorldSpaceCameraPos) > 1.0) return float4(2, 2, 2, 1);
    return float4(uv.x * 2.0 - 1.0, (uv.y * 2.0 - 1.0) * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1.0);
}

// ---------------------------------------------------------------- liquid

/// Liquid running down a wall (uv in metres, up is up): columns of a width, each with a heavy round
/// head that sticks and slips on its way down and a thinning trail above it. x: how thick it stands,
/// 0 to 1; y: how far up its trail a point is, 0 at the head.
half2 Runs(float2 uv, float width, float stretch, float speed, float seed)
{
    float wander = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2(uv.x * 0.31 + seed, uv.y * 0.42), 0).r - 0.5;
    float x = uv.x / width + wander * 1.1;
    float column = floor(x);
    float own = Hash1(column * 1.73 + seed * 31.7);
    float side = (frac(x) - 0.5 - (own - 0.5) * 0.45) * width;
    float t = _Time.y * speed * (0.45 + own) / stretch;
    t += sin(t * 6.2832 + own * 20.0) * 0.13; // it sticks, then lets go
    float y = uv.y / stretch + t + own * 7.0;
    float up = frac(y);
    float lot = Hash2(float2(column, floor(y)) + seed);
    float size = width * lerp(0.13, 0.3, lot);
    half head = saturate(1.0 - length(float2(side, (up * stretch - size * 1.2) * 0.62)) / size);
    float reach = lerp(0.35, 0.95, lot);
    float thin = size * 0.62 * saturate(1.0 - up / reach);
    half trail = saturate(1.0 - abs(side) / max(thin, 1e-4)) * step(size / stretch, up) * saturate((reach - up) * 6.0);
    return half2(max(sqrt(head), sqrt(trail) * 0.62) * step(0.22, lot), up);
}

// ---------------------------------------------------------------- colour

/// The colour of something glowing with heat: t = 0 cold, through red and orange, to 1 white.
half3 Blackbody(half t)
{
    half3 c = saturate(half3(t * 2.6, t * 2.1 - 0.42, t * 2.4 - 1.35));
    return c * c * (0.4 + t * 1.6);
}

/// Thin film: what a layer some hundreds of nanometres thick sends back, wavelength by wavelength.
/// thickness 0 to 1 runs through about three orders of colour.
half3 ThinFilm(half thickness, half facing)
{
    half path = (0.25 + thickness * 1.6) * (0.6 + 0.4 * facing);
    return 0.5 - 0.5 * cos(6.2832 * path * half3(1.0 / 0.65, 1.0 / 0.54, 1.0 / 0.44));
}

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

/// Whether a lamp is on this renderer's rendering layers.
half OnLayer(Light l)
{
#ifdef _LIGHT_LAYERS
    return IsMatchingLightLayer(l.layerMask, GetMeshRenderingLayer()) ? 1.0 : 0.0;
#else
    return 1.0;
#endif
}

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
        light += l.color * l.distanceAttenuation * OnLayer(l);
    LIGHT_LOOP_END
#endif
    return light;
}

/// A normal for a particle's card, as if it were a ball of vapour: round at the rim, facing the eye in
/// the middle, and dented by its own density.
half3 PuffNormal(float2 uv, float2 dent, half strength)
{
    float2 c = uv * 2.0 - 1.0 + dent * strength;
    float z = sqrt(saturate(1.0 - dot(c, c))) + 0.25;
    float3 n = UNITY_MATRIX_V[0].xyz * c.x + UNITY_MATRIX_V[1].xyz * c.y + UNITY_MATRIX_V[2].xyz * z;
    return normalize(n);
}

/// Light on a puff: wrapped round its normal, and shining through it (thin is how little of it there
/// is to get through) when the lamp is behind.
half3 PuffLighting(float3 positionWS, float2 screenUV, half3 normalWS, half3 viewWS, half thin)
{
    half3 light = SampleSH(normalWS);
    Light mainLight = GetMainLight();
    light += mainLight.color * mainLight.distanceAttenuation * OnLayer(mainLight) * (dot(normalWS, mainLight.direction) * 0.45 + 0.55);

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        Light l = GetAdditionalLight(lightIndex, positionWS);
        half wrap = dot(normalWS, l.direction) * 0.5 + 0.5;
        half behind = saturate(dot(-l.direction, viewWS));
        half through = behind * behind * behind * thin * 1.6;
        light += l.color * l.distanceAttenuation * OnLayer(l) * (wrap * wrap * 1.25 + 0.08 + through);
    LIGHT_LOOP_END
#endif
    return light;
}

/// Brings light down as it gets strong, so that nothing near a lamp whites out, and keeps its hue.
half3 Roll(half3 light, half limit)
{
    half most = max(light.r, max(light.g, light.b));
    return light / (1.0 + most / limit);
}

#endif
