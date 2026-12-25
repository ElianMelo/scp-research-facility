using UnityEngine;

/// <summary>
/// The sounds only an ending has, recorded, or without the recording made in code: a frightened person's breath, a bite, a joint giving way, a knife at
/// work, the ringing of a silence. Everything else is the room's own (OfficeAudio, AnomalyAudio, SoundBank).
/// </summary>
public static class EndingAudio
{
    const int Rate = AnomalyAudio.Rate;

    static AudioClip Make(string name, float seconds, int seed, float peak, System.Func<float, System.Random, float> sample, float loop = 0f) => AnomalyAudio.Cached("ending_" + name, () =>
    {
        var random = new System.Random(seed);
        var d = new float[Mathf.CeilToInt(seconds * Rate)];
        for (int i = 0; i < d.Length; i++) d[i] = sample(i / (float)Rate, random);
        if (loop > 0f) d = AnomalyAudio.Loop(d, loop);
        else for (int i = 0, n = Mathf.Min(220, d.Length); i < n; i++) d[d.Length - 1 - i] *= i / (float)n;
        AnomalyAudio.Normalize(d, peak);
        return AnomalyAudio.Clip(name, d);
    });

    static float White(System.Random r) => (float)r.NextDouble() * 2f - 1f;

    /// <summary>The operator's own breath, in or out, through a dry mouth, with a catch in it.</summary>
    public static AudioClip Breath(bool inward, int seed)
    {
        if (SoundBank.Take(inward ? "BreathIn" : "BreathOut", seed) is AudioClip recorded) return recorded;
        var a = new AnomalyAudio.Resonator(); var b = new AnomalyAudio.Resonator(); var c = new AnomalyAudio.Resonator();
        int n = 0;
        float seconds = inward ? 0.78f : 1.02f;
        return Make($"Breath{inward}{seed}", seconds, 401 + seed * 13 + (inward ? 7 : 0), 0.75f, (t, r) =>
        {
            float u = t / seconds;
            float env = inward ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)), 1.4f) : Mathf.Pow(Mathf.Clamp01(u * 9f), 1.2f) * Mathf.Exp(-u * 3.2f) * (1f - u);
            // It doesn't go smoothly.
            env *= 0.78f + 0.22f * Mathf.Sin(t * (47f + seed * 9f) + 2f * Mathf.Sin(t * 13f));
            if ((n++ & 31) == 0) { a.Tune(inward ? 700f + 350f * u : 560f - 130f * u, 3f); b.Tune(inward ? 1750f + 300f * u : 1350f, 4.5f); c.Tune(3100f, 3f); }
            float x = White(r);
            return (a.Step(x) * 0.7f + b.Step(x) * 0.8f + c.Step(x) * (inward ? 0.55f : 0.3f)) * env;
        });
    }

    /// <summary>One bite: teeth meeting through bone.</summary>
    public static AudioClip Bite()
    {
        if (SoundBank.Take("Bite") is AudioClip recorded) return recorded;
        float low = 0f;
        var hollow = new AnomalyAudio.Resonator(); hollow.Tune(230f, 3f);
        var cracks = new float[26];
        var set = new System.Random(77);
        for (int i = 0; i < cracks.Length; i++) cracks[i] = 0.012f + Mathf.Pow((float)set.NextDouble(), 1.8f) * 0.34f;
        return Make("Bite", 0.95f, 433, 0.97f, (t, r) =>
        {
            float n = White(r), s = 0f;
            foreach (float at in cracks) if (t > at) s += n * Mathf.Exp(-(t - at) * 420f) * (1f - at * 1.8f);
            low += (n - low) * 0.09f;
            float thump = Mathf.Sin(2f * Mathf.PI * (52f + 60f * Mathf.Exp(-t * 30f)) * t) * Mathf.Exp(-t * 11f);
            float wet = low * Mathf.Exp(-Mathf.Abs(t - 0.24f) * 11f) * (0.5f + 0.5f * Mathf.Sin(t * 130f + 5f * Mathf.Sin(t * 37f)));
            return hollow.Step(s) * 1.6f + s * 0.5f + thump * 1.5f + wet * 2.2f;
        });
    }

    /// <summary>A joint, or a tendon, giving way.</summary>
    public static AudioClip Crack(int seed)
    {
        if (SoundBank.Take("Crack", seed) is AudioClip recorded) return recorded;
        var bone = new AnomalyAudio.Resonator(); bone.Tune(900f + 170f * seed, 5f);
        float low = 0f;
        return Make("Crack" + seed, 0.5f, 443 + seed, 0.9f, (t, r) =>
        {
            float n = White(r), s = 0f;
            foreach (float at in new[] { 0f, 0.021f + 0.004f * seed, 0.052f, 0.061f }) if (t >= at) s += n * Mathf.Exp(-(t - at) * 600f);
            low += (n - low) * 0.12f;
            return s * 0.8f + bone.Step(s) * 1.5f + low * Mathf.Exp(-t * 16f) * 0.9f;
        });
    }

    /// <summary>Something wet being opened, or closed.</summary>
    public static AudioClip Wet(int seed)
    {
        if (SoundBank.Take("Wet", seed) is AudioClip recorded) return recorded;
        var a = new AnomalyAudio.Resonator(); var b = new AnomalyAudio.Resonator();
        int n = 0;
        float seconds = 0.8f + 0.2f * seed;
        return Make("Wet" + seed, seconds, 457 + seed, 0.7f, (t, r) =>
        {
            float u = t / seconds;
            if ((n++ & 63) == 0)
            {
                float mouth = Mathf.PerlinNoise(t * 13f, seed * 3.1f);
                a.Tune(260f + 900f * mouth, 5f);
                b.Tune(900f + 1500f * mouth, 7f);
            }
            float pops = Mathf.Pow(Mathf.PerlinNoise(t * 34f, seed * 7.7f), 3f) * 3f;
            float x = White(r) * pops;
            return (a.Step(x) + b.Step(x) * 0.5f) * Mathf.Sin(Mathf.PI * u);
        });
    }

    /// <summary>What is left when every sound has gone: the ears themselves.</summary>
    public static AudioClip Ring() => SoundBank.Take("Ring") ?? Make("Ring", 6f, 463, 0.4f, (t, r) =>
        Mathf.Sin(2f * Mathf.PI * 5230f * t) * (0.7f + 0.3f * Mathf.Sin(t * 1.7f)) * 0.5f + Mathf.Sin(2f * Mathf.PI * 3911f * t) * 0.3f + White(r) * 0.05f, 0.5f);

    /// <summary>The power of a building running down.</summary>
    public static AudioClip PowerDown()
    {
        if (SoundBank.Take("PowerDown") is AudioClip recorded) return recorded;
        float phase = 0f;
        return Make("PowerDown", 2.6f, 467, 0.75f, (t, r) =>
        {
            float f = 118f * Mathf.Exp(-t * 1.15f) + 14f;
            phase += f / Rate;
            float saw = 2f * (phase % 1f) - 1f;
            return ((float)System.Math.Tanh(saw * 1.5f) * 0.4f + Mathf.Sin(2f * Mathf.PI * phase) * 0.8f) * Mathf.Exp(-t * 1.0f) + White(r) * Mathf.Exp(-t * 60f) * 0.7f;
        });
    }

    /// <summary>A heavy body meeting a concrete floor.</summary>
    public static AudioClip Fall()
    {
        if (SoundBank.Take("Fall") is AudioClip recorded) return recorded;
        float low = 0f;
        return Make("Fall", 0.9f, 479, 0.95f, (t, r) =>
        {
            low += (White(r) - low) * 0.07f;
            float Blow(float at, float k) => t < at ? 0f : (Mathf.Sin(2f * Mathf.PI * (46f + 40f * Mathf.Exp(-(t - at) * 28f)) * (t - at)) + low * 1.4f) * Mathf.Exp(-(t - at) * 13f) * k;
            return Blow(0f, 0.7f) + Blow(0.16f, 1f) + Blow(0.31f, 0.4f);
        });
    }

    /// <summary>Thick fluid closing over something.</summary>
    public static AudioClip Swallow()
    {
        if (SoundBank.Take("Swallow") is AudioClip recorded) return recorded;
        var a = new AnomalyAudio.Resonator();
        int n = 0;
        return Make("Swallow", 1.9f, 487, 0.9f, (t, r) =>
        {
            if ((n++ & 63) == 0) a.Tune(150f + 260f * Mathf.PerlinNoise(t * 9f, 1.3f) + 200f * Mathf.Exp(-t * 3f), 4f);
            float bubbles = 0f;
            for (int k = 0; k < 7; k++)
            {
                float at = 0.35f + k * 0.17f + 0.05f * Mathf.Sin(k * 5f), u = t - at;
                if (u > 0f) bubbles += Mathf.Sin(2f * Mathf.PI * (170f + 40f * (k % 3) + 900f * u) * u) * Mathf.Exp(-u * 26f);
            }
            return a.Step(White(r)) * Mathf.Exp(-t * 1.8f) * 1.3f + bubbles * 0.55f;
        });
    }
}
