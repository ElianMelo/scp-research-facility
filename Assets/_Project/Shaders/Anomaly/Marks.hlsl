// What the marks on the walls (RoomMarks), the desk and the windows (Office/OfficeGlass) share: how a
// surface breaks where something struck it, and a voice that can be seen going through the room.
#ifndef SCP_ANOMALY_MARKS_INCLUDED
#define SCP_ANOMALY_MARKS_INCLUDED

#include "../VFX/VfxCore.hlsl"

// ---------------------------------------------------------------- a blow

/// How a brittle sheet breaks round a blow: jagged cracks running out from it, no two alike, some of
/// them forking, and close to it short ones between them that not every sector has. d: metres from the
/// blow, in the plane; radius: how far it reaches (m); pixel: a pixel's size there (m).
/// x: a crack, 0 to 1; y: the number of the shard, 0 to 1; z: distance, 1 at the radius.
half3 Fracture(float2 d, float radius, half amount, float seed, float pixel)
{
    float r = length(d) / radius;
    if (r > 1.75 || amount <= 0.001) return half3(0, 0, r);
    const float spokes = 19.0;
    float2 at = d * 1.1 + seed * float2(0.37, 0.71);
    half bend = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, at, 0).g - 0.5;
    half4 grain = SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, at * 5.3, 0);
    float turn = atan2(d.y, d.x) / 6.28318 * spokes + (bend * 3.2 + (grain.a - 0.5) * 0.8) * saturate(r * 1.6);
    float metres = 6.28318 / spokes * r * radius;
    float here = round(turn), below = -9.0, sector = 0;
    half lines = 0;
    for (int k = -1; k <= 1; k++)
    {
        float n = here + k, own = frac((n + 0.5) / spokes + 2.0);
        half4 h = half4(Hash1(own * 97.0 + seed * 19.0), Hash1(own * 41.0 + seed * 7.0), Hash1(own * 63.0 + seed * 29.0), Hash1(own * 11.0 + seed * 37.0));
        float line0 = n + (h.x - 0.5) * 0.95, len = lerp(0.22, 1.6, h.y * h.y) * amount;
        if (line0 <= turn && line0 > below) { below = line0; sector = own; }
        // Past the middle of its way it may fork.
        float fork = step(0.5, h.z) * max(0.0, r - len * 0.4) * (h.w - 0.5) * 9.0;
        float off = min(abs(turn - line0), abs(turn - line0 - fork)) * metres;
        float wide = lerp(0.0042, 0.0004, saturate(r / max(len, 0.01))) * (0.45 + h.w);
        half drawn = (1.0 - smoothstep(wide * 0.5, wide + pixel * 0.8, off)) * saturate(wide * 1.4 / pixel + 0.14);
        lines = max(lines, drawn * smoothstep(len, len * 0.75, r));
    }
    // Between them, mostly near the middle, and tilted, never a ring all the way round.
    float rings = r * 5.5 + Hash1(sector * 71.0 + seed * 3.0) * 1.4 + (turn - here) * (Hash1(sector * 23.0 + seed) - 0.5) * 1.6 + bend * 1.6;
    float ring = floor(rings + 0.5);
    float offRing = abs(rings - ring) / 5.5 * radius;
    half chord = (1.0 - smoothstep(0.0005, 0.0014 + pixel * 0.8, offRing)) * saturate(0.0022 / pixel + 0.1);
    chord *= step(0.32 + r * 0.6, Hash2(float2(sector * 53.0, ring) + seed)) * step(r, amount * 0.85);
    // A crack catches the light in some places and not in others.
    half glint = 0.4 + 1.3 * grain.r * grain.r;
    return half3(saturate(max(lines, chord * 0.8) * glint), Hash2(float2(sector * 91.0, floor(rings + 0.5)) + seed), r);
}

// ---------------------------------------------------------------- a voice

#define VOICE_STEPS 24
/// Where it comes from; w: how much of all this is seen, 0 for none (set for all by VoiceWaves).
float4 _VoiceAt;
/// How loud it is now, and was at each step back in time.
float _VoiceWave[VOICE_STEPS];
/// Steps of _VoiceWave to the metre: how slowly the eye sees it travel.
#define VOICE_LAG 9.0

/// How loud it is at a distance: what was said a moment ago, on its way out.
half VoiceAt(float metres)
{
    float at = metres * VOICE_LAG;
    int i = (int)at;
    if (i >= VOICE_STEPS - 1) return 0;
    return lerp(_VoiceWave[i], _VoiceWave[i + 1], frac(at)) * _VoiceAt.w * saturate((VOICE_STEPS - 1 - at) * 0.2);
}

/// The front of it at a distance: -1 to 1, crest after crest.
half VoiceFront(float metres) { return sin(metres * 62.0 - _Time.y * 24.0) * VoiceAt(metres); }

#endif
