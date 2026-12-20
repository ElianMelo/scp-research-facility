using UnityEngine;

/// <summary>
/// The terminal's beeps, synthesised once: a tick for moving over things, a rising two-tone chime
/// for an authorization, a low buzz for a refusal, a dull clunk for something already done or sealed.
/// Played through one persistent audio source, unaffected by the time scale.
/// </summary>
public static class UiSounds
{
    static AudioSource source;
    static AudioClip tick, chime, buzz, clunk, open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => source = null;

    public static void Tick() => Play(ref tick, () => Tone(new[] { (1800f, 0.025f) }, 0.12f, false));
    public static void Chime() => Play(ref chime, () => Tone(new[] { (660f, 0.07f), (990f, 0.07f), (1320f, 0.16f) }, 0.22f, false));
    public static void Buzz() => Play(ref buzz, () => Tone(new[] { (110f, 0.09f), (0f, 0.03f), (110f, 0.16f) }, 0.3f, true));
    public static void Clunk() => Play(ref clunk, () => Tone(new[] { (220f, 0.06f), (165f, 0.08f) }, 0.22f, false));
    public static void Open() => Play(ref open, () => Tone(new[] { (440f, 0.04f), (880f, 0.06f) }, 0.15f, false));

    static void Play(ref AudioClip clip, System.Func<AudioClip> make)
    {
        if (clip == null) clip = make();
        if (source == null)
        {
            var go = new GameObject("UiSounds");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.ignoreListenerPause = true;
            source.spatialBlend = 0f;
        }
        source.PlayOneShot(clip);
    }

    /// <summary>A run of tones (frequency 0 is a rest), square-ish for a buzz, sine otherwise.</summary>
    static AudioClip Tone((float hz, float seconds)[] notes, float volume, bool square)
    {
        const int rate = 44100;
        int total = 0;
        foreach (var n in notes) total += (int)(n.seconds * rate);
        var data = new float[total];
        int i = 0;
        float phase = 0f;
        foreach (var n in notes)
        {
            int count = (int)(n.seconds * rate);
            for (int k = 0; k < count; k++, i++)
            {
                float t = k / (float)rate;
                float env = Mathf.Clamp01(t * 400f) * Mathf.Clamp01((n.seconds - t) * 60f);
                if (n.hz <= 0f) { data[i] = 0f; continue; }
                phase += 2f * Mathf.PI * n.hz / rate;
                float s = Mathf.Sin(phase);
                if (square) s = Mathf.Clamp(s * 4f, -1f, 1f) * 0.7f + Mathf.Sin(phase * 3f) * 0.2f;
                data[i] = s * env * volume;
            }
        }
        var clip = AudioClip.Create("UiTone", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
