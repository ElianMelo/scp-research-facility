using UnityEngine;

/// <summary>
/// The terminal's sounds, recorded, or without the recordings synthesised once: a tick for moving over things, a chime
/// for an authorization, a low buzz for a refusal, a dull clunk for something already done or sealed.
/// Played through one persistent audio source, unaffected by the time scale.
/// </summary>
public static class UiSounds
{
    static AudioSource source, sample;
    static AudioClip tick, chime, pack, buzz, clunk, open, stamp, page;
    static readonly AudioClip[] keys = new AudioClip[4];
    static AudioClip teletype;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => source = sample = null;

    public static void Tick() => Play("UiTick", ref tick, () => Tone(new[] { (1800f, 0.025f) }, 0.12f, false));
    public static void Chime() => Play("UiChime", ref chime, () => Tone(new[] { (660f, 0.07f), (990f, 0.07f), (1320f, 0.16f) }, 0.22f, false));
    /// <summary>A pack of knowledge: soft, and going up.</summary>
    public static void Pack() => Play("UiPack", ref pack, () => Tone(new[] { (392f, 0.09f), (523.25f, 0.09f), (659.25f, 0.09f), (783.99f, 0.34f) }, 0.2f, false));
    public static void Buzz() => Play("UiBuzz", ref buzz, () => Tone(new[] { (110f, 0.09f), (0f, 0.03f), (110f, 0.16f) }, 0.3f, true));
    public static void Clunk() => Play("UiClunk", ref clunk, () => Tone(new[] { (220f, 0.06f), (165f, 0.08f) }, 0.22f, false));
    public static void Open() => Play("UiOpen", ref open, () => Tone(new[] { (440f, 0.04f), (880f, 0.06f) }, 0.15f, false));

    /// <summary>Something to set a volume by: a sound of that kind (none: any), heard while the game is paused too.</summary>
    public static void Try(AudioBus? bus)
    {
        var (clip, loud) = bus switch
        {
            AudioBus.Ambience => (OfficeAudio.Pipe(1), 0.6f),
            AudioBus.Voices => (AnomalyAudio.Voice(3, AnomalyAudio.VoiceStyle.Mimic), 0.45f),
            AudioBus.Interface => (SoundBank.Any("UiChime") is AudioClip recorded ? recorded : chime != null ? chime : chime = Tone(new[] { (660f, 0.07f), (990f, 0.07f), (1320f, 0.16f) }, 0.22f, false), 1f),
            _ => (OfficeAudio.Latch(), 0.6f),
        };
        if (sample == null)
        {
            sample = new GameObject("UiSample").AddComponent<AudioSource>();
            Object.DontDestroyOnLoad(sample.gameObject);
            sample.playOnAwake = false;
            sample.ignoreListenerPause = true;
        }
        AudioBuses.Route(sample, bus ?? AudioBus.Effects);
        sample.Stop();
        sample.clip = clip;
        sample.volume = loud;
        sample.Play();
    }

    /// <summary>A rubber stamp coming down on a desk.</summary>
    public static void Stamp() => Play("UiStamp", ref stamp, () => Paper(0.32f, (t, n) => n * Mathf.Exp(-t * 55f) * 0.5f + Mathf.Sin(2f * Mathf.PI * 78f * t) * Mathf.Exp(-t * 24f) * 0.8f, 0.5f));
    /// <summary>A sheet turned over.</summary>
    public static void Page() => Play("UiPage", ref page, () => Paper(0.42f, (t, n) => n * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.42f)), 1.5f) * (0.55f + 0.45f * Mathf.Sin(t * 95f)), 0.16f));
    /// <summary>One key of a typewriter, never quite the same twice.</summary>
    public static void Key()
    {
        int i = Random.Range(0, keys.Length);
        Play("UiKey", ref keys[i], () => Paper(0.07f, (t, n) => n * Mathf.Exp(-t * 130f) + Mathf.Sin(2f * Mathf.PI * (620f + 90f * i) * t) * Mathf.Exp(-t * 85f) * 0.45f, 0.14f));
    }
    /// <summary>The records printer in the control room typing out a line.</summary>
    public static void Teletype() => Play("UiTeletype", ref teletype, () => Paper(0.62f, (t, n) =>
    {
        float k = Mathf.Repeat(t, 0.062f);
        return (n * Mathf.Exp(-k * 160f) + Mathf.Sin(2f * Mathf.PI * 900f * t) * Mathf.Exp(-k * 110f) * 0.3f) * (Mathf.Floor(t / 0.062f) % 4f == 3f ? 0.35f : 1f);
    }, 0.07f));

    /// <summary>A sound shaped from noise: given the time and a noise value, one sample.</summary>
    static AudioClip Paper(float seconds, System.Func<float, float, float> shape, float volume)
    {
        const int rate = 44100;
        var data = new float[(int)(seconds * rate)];
        var random = new System.Random(data.Length);
        float soft = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            soft = Mathf.Lerp(soft, (float)random.NextDouble() * 2f - 1f, 0.45f);
            data[i] = Mathf.Clamp(shape(t, soft) * Mathf.Clamp01((seconds - t) * 80f), -1f, 1f) * volume;
        }
        var clip = AudioClip.Create("UiPaper", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>The recording of that name, or without one the clip made here.</summary>
    static void Play(string key, ref AudioClip clip, System.Func<AudioClip> make)
    {
        var recorded = SoundBank.Any(key);
        if (recorded == null && clip == null) clip = make();
        if (source == null)
        {
            var go = new GameObject("UiSounds");
            Object.DontDestroyOnLoad(go);
            source = AudioBuses.Route(go.AddComponent<AudioSource>(), AudioBus.Interface);
            source.playOnAwake = false;
            source.ignoreListenerPause = true;
            source.spatialBlend = 0f;
        }
        source.PlayOneShot(recorded != null ? recorded : clip);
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
