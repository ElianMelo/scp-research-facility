using UnityEngine;

/// <summary>
/// One beat of an effect, in the three stages every effect is given (League of Legends VFX style
/// guide; VFX Apprentice on timing): anticipation, a low wind-up that tells the eye where to
/// look; climax, a snap to full intensity (non-linear, never a linear ramp); dissipation, a long,
/// soft tail at lower intensity that fades fast at first and lingers at the end.
/// Value is the intensity over time; ClimaxNow is true on the one frame the climax starts, for
/// firing bursts on it.
/// </summary>
public sealed class VfxBeat
{
    public readonly float Anticipation, Climax, Dissipation;
    float time = -1f;
    bool climaxFired;

    public VfxBeat(float anticipation, float climax, float dissipation)
    {
        Anticipation = Mathf.Max(0f, anticipation);
        Climax = Mathf.Max(0.01f, climax);
        Dissipation = Mathf.Max(0.01f, dissipation);
    }

    public float Total => Anticipation + Climax + Dissipation;
    public bool Active => time >= 0f;
    public bool Anticipating => Active && time < Anticipation;
    /// <summary>The strength this beat was fired with, 0 to 1 or more.</summary>
    public float Strength { get; private set; } = 1f;
    /// <summary>Intensity now, scaled by Strength.</summary>
    public float Value { get; private set; }
    public bool ClimaxNow { get; private set; }

    public void Fire(float strength = 1f)
    {
        time = 0f;
        climaxFired = false;
        Strength = strength;
    }

    public void Tick(float dt)
    {
        ClimaxNow = false;
        if (time < 0f) { Value = 0f; return; }
        time += dt;
        if (!climaxFired && time >= Anticipation) { climaxFired = true; ClimaxNow = true; }

        float v;
        if (time < Anticipation)
        {
            float u = time / Anticipation;
            v = 0.3f * u * u; // ease in: the wind-up gathers
        }
        else if (time < Anticipation + Climax)
        {
            float u = (time - Anticipation) / Climax;
            v = 1f - 0.2f * u * u; // full at once, settling a little
        }
        else if (time < Total)
        {
            float u = (time - Anticipation - Climax) / Dissipation;
            float rest = 1f - u;
            v = 0.8f * rest * rest * rest; // ease out: drops fast, lingers
        }
        else
        {
            time = -1f;
            v = 0f;
        }
        Value = v * Strength;
    }
}
