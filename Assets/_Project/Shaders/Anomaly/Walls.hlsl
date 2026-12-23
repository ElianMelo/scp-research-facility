// What the afflictions of the control room share (ColdWalls, HotWalls, GlassWalls, Darkness, StitchedWalls,
// BreathingWalls, RecordedWalls, Upward; RoomAfflictions, the script), and the traces left on top of them (Traces). Each is a full-screen quad in front of the operator's camera that finds the point of the room behind
// every pixel from the depth and changes what is there. A window writes no depth: where the eye looks through one,
// the point is brought back to the wall the window is in, so that frost or soot lies on the pane. The panes themselves
// (Office/OfficeGlass) are drawn later than the walls and over them: so each of these has a second quad, after
// the panes, that does the windows and nothing else (_Panes).
#ifndef SCP_ANOMALY_WALLS_INCLUDED
#define SCP_ANOMALY_WALLS_INCLUDED

#include "Marks.hlsl"
#include "Arrival.hlsl"

// Set for all by RoomAfflictions.
float4 _RoomDoors[2];     // the middle of the doorway on the floor, at the wall's face; w: 1 if there is one
float4 _RoomDoorsOut[2];  // into the room
float4 _TorchAt;          // the flashlight; w: how brightly it burns, 0 to 1
float4 _TorchWay;         // where it points; w: the cosine of half its angle
float4 _RoomDents[8];     // blows on the walls (RoomMarks); w: how far each has come in
float4 _RoomDentShape[8]; // out of the wall; w: radius (m)

struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
struct Varyings { float4 positionCS : SV_POSITION; };

/// A surface of the room, as far as it has been changed.
struct Surface
{
    float2 screen;
    float3 p;
    float far, pixel;         // metres from the eye, and across a pixel there
    half3 view, normal;
    float3 across, along;     // the directions its uv runs in
    float2 uv;                // metres on it
    half wall, ceiling, ground; // which way it faces
    half desk, work;
    half inside;              // it is in the room, not out in the halls
    half pane;                // a window, looked through
    float outside;            // metres beyond the walls
    float age;                // how long ago the front went over it: below 0 it is still to come
    half wide, near;          // noise, over metres and over hands' breadths
    half3 still;              // the room's own picture
    half3 light;              // how brightly it is lit there
};

static float texels;
half4 Noise(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, p * perMetre, max(0, log2(texels * perMetre * 0.5))); }
half4 Decay(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_DecayTex, sampler_DecayTex, p * perMetre, max(0, log2(texels * perMetre) - 0.3)); }
half4 Crystal(float2 p, float perMetre) { return SAMPLE_TEXTURE2D_LOD(_CrystalTex, sampler_CrystalTex, p * perMetre, max(0, log2(texels * perMetre) - 0.3)); }

/// 1 in one of the doorways (at the face of its wall).
half Doorway(float3 at)
{
    half in_ = 0;
    for (int g = 0; g < 2; g++)
    {
        float3 o = _RoomDoorsOut[g].xyz, d = at - _RoomDoors[g].xyz;
        float2 q = float2(abs(dot(d, cross(float3(0, 1, 0), o))), d.y);
        in_ = max(in_, _RoomDoors[g].w * step(abs(dot(d, o)), 0.45) * smoothstep(0.6, 0.56, q.x) * smoothstep(2.2, 2.15, q.y));
    }
    return in_;
}

/// The light on a point, from the room's own picture blurred over how bright its paint is.
half3 LightThere(float2 screen, half3 still, half paint)
{
    float2 blur = 8.0 / _ScaledScreenParams.xy;
    half3 light = (still * 2.0 + SampleSceneColor(screen + blur) + SampleSceneColor(screen - blur)
        + SampleSceneColor(screen + float2(blur.x, -blur.y)) + SampleSceneColor(screen + float2(-blur.x, blur.y))) / 6.0;
    return Roll(lerp(Luma(light).xxx, light, 0.55) / paint, 1.6);
}

/// The surface behind a pixel, whatever has or hasn't come over it; false if there is none.
bool Meet(float4 positionCS, half paint, out Surface s)
{
    bool found = true;
    s = (Surface)0;
    s.screen = GetNormalizedScreenSpaceUV(positionCS);
    float raw;
    s.p = ScenePosition(s.screen, raw);
    float3 eye = _WorldSpaceCameraPos, way = normalize(s.p - eye);
    s.outside = Outside(s.p);
    s.normal = 0;
    if (IsSky(raw) || s.outside > 0.3)
    {
        // Out of the room: through a window, or an open door.
        float t = 1e4;
        half3 n = 0;
        for (int i = 0; i < (int)_RoomWallCount; i++)
        {
            float toward = dot(way, _RoomWalls[i].xyz);
            if (toward < 1e-3) continue;
            float at = (_RoomWalls[i].w - dot(eye, _RoomWalls[i].xyz)) / toward;
            if (at > 0.0 && at < t) { t = at; n = -_RoomWalls[i].xyz; }
        }
        float3 q = eye + way * t;
        if (t < 100.0 && Doorway(q) < 0.5) { s.pane = 1; s.p = q; s.normal = n; s.outside = 0; }
        else if (IsSky(raw)) found = false;
    }
    s.far = length(s.p - eye);
    s.view = -way;
    s.pixel = s.far * 2.0 / (abs(UNITY_MATRIX_P[1][1]) * _ScaledScreenParams.y);
    texels = s.pixel * 512.0;
    if (s.pane < 0.5) s.normal = SceneNormal(s.screen, s.p);
    s.uv = PlanarMetres(s.p, s.normal, s.across, s.along);
    s.wall = 1.0 - smoothstep(0.5, 0.8, abs(s.normal.y));
    s.ceiling = smoothstep(0.5, 0.8, -s.normal.y);
    s.ground = smoothstep(0.5, 0.8, s.normal.y);
    s.inside = 1.0 - smoothstep(0.04, 0.35, s.outside);
    s.wide = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 0.13 + 0.17, 0).r;
    s.near = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, s.uv * 0.46 + float2(0.003, -0.006) * _Time.y, 0).g;
    s.desk = Box(s.p, _DeskCentre.xyz, _DeskHalf.xyz, 0.12);
    s.work = Box(s.p, _WorkCentre.xyz, _WorkHalf.xyz, 0.16);
    s.still = SampleSceneColor(s.screen);
    s.light = LightThere(s.screen, s.still, paint);
    return found && s.far < 16.0;
}

/// The surface behind a pixel; false if there is none, or nothing has come near it yet.
bool Find(float4 positionCS, half amount, half reach, half band, half rough, float4 share, half paint, out Surface s)
{
    bool found = Meet(positionCS, paint, s);
    float arrive = Arrive(s.p, share, (s.near - 0.5) * 1.4) + (s.wide - 0.5) * rough * 1.6 + (s.near - 0.5) * rough + s.desk * _DeskCentre.w;
    s.age = (amount * reach - arrive) / band;
    // The controls are worked and have to be read: it gets no further there than its first signs.
    s.age = min(s.age, lerp(6.0, -0.05, s.work));
    return found && s.age > -0.45;
}

/// How much brighter a surface is lit once it has been bent (1: as before), and the lamps in it where it is wet.
half Relit(Surface s, half3 bumped, half gloss, out half3 glint)
{
    half before = 0.05, after = 0.05;
    glint = 0;
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = s.p;
    inputData.normalizedScreenSpaceUV = s.screen;
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, s.p);
        half3 reach = l.color * l.distanceAttenuation * OnLayer(l);
        half much = Luma(reach);
        before += much * saturate(dot(s.normal, l.direction));
        after += much * saturate(dot(bumped, l.direction));
        glint += reach * pow(saturate(dot(bumped, normalize(l.direction + s.view))), gloss) * step(0.0, dot(s.normal, l.direction));
    LIGHT_LOOP_END
#endif
    glint = Roll(glint, 0.7);
    return clamp(after / before, 0.14, 2.7);
}

/// The room in something wet: a short march through the depth. found: how surely it met something.
half3 Reflected(float3 from, float3 way, out half found)
{
    found = 0;
    float t = 0.06;
    [loop] for (int i = 0; i < 16; i++)
    {
        float3 q = from + way * t;
        float4 clip = TransformWorldToHClip(q);
        if (clip.w < 0.05) return 0;
        float2 at = WorldToScreen(q);
        if (any(at < 0.0) || any(at > 1.0)) return 0;
        float behind = clip.w - LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, at, 0).r, _ZBufferParams);
        if (behind > 0.0 && behind < 0.12 + t * 0.35)
        {
            half2 edge = smoothstep(0.0, 0.12, at) * smoothstep(0.0, 0.12, 1.0 - at);
            found = edge.x * edge.y;
            return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture, sampler_LinearClamp, at, 0).rgb;
        }
        t *= 1.33;
    }
    return 0;
}

// What is on the walls now, for what goes through it (set for all by RoomAfflictions). x: how far it has got from its
// places (m), y: metres from its first signs to all of it, z: which it is, w: 1 if it is there at all.
float4 _RoomKinds[8];
float4 _RoomKindShare[8];
#define KIND_MELT 0
#define KIND_COLD 1
#define KIND_HEAT 2
#define KIND_GLASS 3
#define KIND_STITCH 4
#define KIND_BREATH 5
#define KIND_RECORD 6

/// How much of a point one of them has covered.
half Covered(float3 p, int kind)
{
    if (_RoomKinds[kind].w < 0.5) return 0;
    return smoothstep(0.1, 0.9, (_RoomKinds[kind].x - Arrive(p, _RoomKindShare[kind], 0)) / max(_RoomKinds[kind].y, 0.05));
}

/// Where something struck a wall that breaks and doesn't dent. x: a crack, y: how near a blow it is.
half2 Broken(Surface s)
{
    half2 broken = 0;
    [loop] for (int k = 0; k < 8; k++)
    {
        half amount = _RoomDents[k].w;
        float3 d = s.p - _RoomDents[k].xyz, n = _RoomDentShape[k].xyz;
        float radius = _RoomDentShape[k].w * 1.35, proud = dot(d, n);
        if (amount <= 0.001 || abs(proud) > 0.09 || dot(d, d) > radius * radius * 3.2) continue;
        float3 lying = d - n * proud, side = normalize(cross(n, float3(0, 1, 0)));
        half3 f = Fracture(float2(dot(lying, side), lying.y), radius, amount, k * 0.37 + frac(_RoomDents[k].x * 3.1 + _RoomDents[k].z * 1.7), s.pixel);
        broken = max(broken, half2(f.x * saturate(amount * 2.0), saturate(1.0 - f.z) * amount));
    }
    return broken;
}

/// The room's lamps in something that shines, facing a way.
half3 Glints(Surface s, half3 face, half gloss)
{
    half3 glint = 0;
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = s.p;
    inputData.normalizedScreenSpaceUV = s.screen;
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, s.p);
        half aligned = saturate(dot(face, normalize(l.direction + s.view)));
        glint += l.color * l.distanceAttenuation * OnLayer(l) * step(0.0, dot(s.normal, l.direction)) * (pow(aligned, gloss) + 0.03 * pow(aligned, gloss * 0.1));
    LIGHT_LOOP_END
#endif
    return Roll(glint, 0.7);
}

/// Lamps and lit screens burn on through whatever it is.
half Unlit(half3 still) { return 1.0 - smoothstep(0.9, 2.2, Luma(still)); }

static half3 colour;  // of the surface, with what is on it
static half cover;    // how much of it is changed

void Lay(half3 over, half much)
{
    much = saturate(much);
    colour = lerp(colour, over, much);
    cover = 1.0 - (1.0 - cover) * (1.0 - much);
}

#endif
