using UnityEngine;

/// <summary>
/// The phonetic room's countermeasure: a receiver that has to be tuned to the one wave the subject can't
/// speak on. TUNE runs over a whole band of static with three carriers in it, which are found by ear: the
/// noise thins over each. Two of them are its own, with a voice under them; the handle gives some way
/// there and wears quickly, and never opens. The third is safe. On it, TRANSMIT sends the station's own
/// wave against the interference, as a radio is tuned to zero beat: the trace drifts across the tube when
/// the frequency is off, the way the knob has to go; stands still but not flat when the PHASE is; and dies
/// to a line when the two cancel. The arrows always point to the safe wave, whatever is speaking.
/// </summary>
public class SafeWaveStation : CountermeasureStation
{
    static readonly int SignsId = Shader.PropertyToID("_Signs"), ShownId = Shader.PropertyToID("_Shown"), CarrierId = Shader.PropertyToID("_Carrier"), DriftId = Shader.PropertyToID("_Drift"), GoneId = Shader.PropertyToID("_Gone"), SpeechId = Shader.PropertyToID("_Speech");

    /// <summary>How near a carrier is to be heard, and to be on it.</summary>
    const float Near = 0.05f;

    [SerializeField] FreeControl tune, phase;
    [Tooltip("The hand on the band's scale, and where it stands at both ends.")]
    [SerializeField] Transform pointer;
    [SerializeField] Vector3 bandLow, bandHigh;

    public override string Procedure => "SAFE WAVE";
    public override string Task => "pull TRANSMIT, read the wall, turn TUNE and PHASE the way their light runs, pull again";
    protected override int Axes => 2;
    protected override float Sweet(int axis) => axis == 0 ? 0.032f : 0.07f;
    protected override float Weight(int axis) => axis == 0 ? 1f : 0.7f;
    protected override float Width => 0.75f;
    protected override float Error(int axis) => axis == 0 ? tune.Value - carriers[0] : phase.Value - hiddenPhase;
    protected override float Setting(int axis) => axis == 0 ? tune.Value : phase.Value;
    protected override string Wrong(int axis, int way) => axis == 0 ? way > 0 ? "Tuned too high" : "Tuned too low" : way > 0 ? "Phase too far right" : "Phase too far left";
    public override string Fault => spoke ? $"{Loc.T("Something speaks on that wave.")} {base.Fault}" : base.Fault;

    // The three carriers: the safe one first.
    readonly float[] carriers = { 0.5f, 0.2f, 0.8f };
    float hiddenPhase = 0.5f;
    // The last test was made on one of its own carriers.
    bool spoke;
    readonly float[] signs = new float[3];
    AudioSource noise, hum, beat, voice;
    float drift, speech, nextVoice;
    int spoken;

    public void Configure(FreeControl frequency, FreeControl angle, Transform hand, Vector3 low, Vector3 high)
    {
        tune = frequency; phase = angle; pointer = hand; bandLow = low; bandHigh = high;
    }

    protected override void Awake()
    {
        base.Awake();
        noise = Loop("Audio_Static", AnomalyAudio.Hiss());
        hum = Loop("Audio_Carrier", AnomalyAudio.Cached("station_carrier", () => Tone(196f)));
        beat = Loop("Audio_Beat", hum.clip);
        voice = AudioBuses.Route(Loop("Audio_Voice", null), AudioBus.Voices);
        voice.loop = false;
    }

    /// <summary>A plain tone, two seconds of it and whole waves only, so that it runs without a seam.</summary>
    static AudioClip Tone(float hz)
    {
        var d = new float[AnomalyAudio.Rate * 2];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)AnomalyAudio.Rate;
            d[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * 0.6f + Mathf.Sin(4f * Mathf.PI * hz * t) * 0.12f;
        }
        return AnomalyAudio.Clip("Carrier", d);
    }

    // ---------------------------------------------------------------- the hidden wave

    /// <summary>On one of its own carriers the handle gives a little over half way.</summary>
    protected override float Trap
    {
        get
        {
            float on = Mathf.Max(On(1), On(2));
            return on > 0.02f ? 0.1f + 0.46f * on : 1f;
        }
    }

    float On(int carrier) => Mathf.Clamp01(1.35f - Mathf.Abs(tune.Value - carriers[carrier]) / Near);

    protected override void Hide(ExperimentController experiment, bool leaning)
    {
        int step = leaning && experiment is PhoneticExperiment room ? room.Frequency : -1;
        for (int i = 0; i < 200; i++)
        {
            for (int k = 0; k < 3; k++) carriers[k] = Random.Range(0.06f, 0.94f);
            if (Mathf.Abs(carriers[0] - carriers[1]) < 0.17f || Mathf.Abs(carriers[0] - carriers[2]) < 0.17f || Mathf.Abs(carriers[1] - carriers[2]) < 0.17f) continue;
            // It listens where it was spoken to: the safe wave is at the other end of the band.
            if (step >= 0 && (step < 3 ? carriers[0] < 0.5f : carriers[0] > 0.5f)) continue;
            break;
        }
        hiddenPhase = Random.Range(0.08f, 0.92f);
        spoken = Random.Range(0, 1000);
    }

    public override string Lean(ExperimentController experiment) => experiment is PhoneticExperiment room ? Loc.T(room.Frequency < 3 ? "a low carrier" : "a high carrier") : null;

    /// <summary>What the trace does, by the last test: 0 drifts, 1 stands but not flat, 2 it speaks; -1 flat.</summary>
    int Trace => spoke ? 2 : Way(0) != 0 ? 0 : Way(1) != 0 ? 1 : -1;

    protected override void Tell()
    {
        base.Tell();
        spoke = Trap < 1f;
    }

    protected override void OnTest()
    {
        if (Trap < 1f) nextVoice = 0f;
    }

    protected override Vector4 Around => new Vector4(Way(0) * Strength(0), Way(1) != 0 ? Strength(1) * (Way(0) != 0 ? 0.35f : 1f) : 0f, 0f, 0f);

    protected override void Run(float dt)
    {
        pointer.localPosition = Vector3.Lerp(bandLow, bandHigh, tune.Value);
        // Its own carriers wear the handle.
        handle.Hard = Trap < 1f ? 1.7f : 1f;
        float own = Mathf.Max(On(1), On(2)), safe = On(0), on = Armed ? Mathf.Max(own, safe) : 0f;
        Sound(noise, Armed ? (0.2f - 0.15f * on) * (tune.Held || handle.Pulling ? 1f : 0.45f) : 0f, dt, 0.9f + 0.25f * tune.Value);
        // Off by however much, the beat is the same flutter; with only the phase to go, a slow throb; and then silence.
        bool testing = Heard > 0.3f && Trace >= 0;
        float level = on * 0.1f + (Heard > 0.05f && Armed ? (Trace < 0 ? 0f : 0.22f) : 0f), pitch = 0.75f + 0.6f * tune.Value;
        Sound(hum, Armed ? level : 0f, dt, pitch);
        Sound(beat, testing ? level * 0.9f : 0f, dt, pitch * (Trace == 0 ? 1.032f : 1.007f));

        // A voice under its own carriers: heard as the needle passes over, clearer the nearer it is.
        voice.volume = Mathf.MoveTowards(voice.volume, Armed ? own * (handle.Pulling ? 0.85f : 0.4f) : 0f, dt * 4f);
        if (Armed && own > 0.25f && !voice.isPlaying && Time.time >= nextVoice)
        {
            var who = FindVoice();
            voice.clip = AnomalyAudio.Voice(spoken++, who);
            voice.pitch = who == AnomalyAudio.VoiceStyle.Whisper ? 0.8f : 0.95f;
            voice.Play();
            nextVoice = Time.time + voice.clip.length + Random.Range(0.2f, 0.9f);
        }
        else if (own < 0.02f && voice.isPlaying) voice.Stop();
        speech = Mathf.MoveTowards(speech, voice.isPlaying && own > 0.1f ? 0.45f + 0.55f * Mathf.PerlinNoise(Time.time * 7f, 3.3f) : 0f, dt * 7f);
    }

    ExperimentController experimentNow;

    AnomalyAudio.VoiceStyle FindVoice()
    {
        if (experimentNow == null) experimentNow = FindFirstObjectByType<ExperimentController>();
        return experimentNow == null ? AnomalyAudio.VoiceStyle.Whisper : experimentNow.Profile.Id switch
        {
            SubjectId.Scp939 => AnomalyAudio.VoiceStyle.Mimic,
            SubjectId.Scp049 => AnomalyAudio.VoiceStyle.Doctor,
            _ => AnomalyAudio.VoiceStyle.Whisper,
        };
    }

    protected override void Picture(float dt, float shown, float gone)
    {
        int trace = shown > 0.01f ? Trace : -1;
        for (int i = 0; i < 3; i++) Sign(ref signs[i], i == trace ? 1f : 0f, dt);
        // It runs the way the knob has to go.
        if (trace == 0) drift += dt * (Way(0) > 0 ? 1f : -1f) * (0.5f + Strength(0));
        picture.SetVector(SignsId, new Vector4(signs[0], signs[1], signs[2], 0f));
        picture.SetFloat(ShownId, Mathf.Max(shown, gone));
        picture.SetVector(CarrierId, new Vector4(Armed ? On(0) : 0f, Armed ? Mathf.Max(On(1), On(2)) : 0f, tune.Value, Armed ? 1f : 0f));
        picture.SetFloat(DriftId, drift);
        picture.SetFloat(GoneId, gone);
        picture.SetFloat(SpeechId, speech);
        if (glassLight != null)
        {
            glassLight.color = new Color(0.35f, 1f, 0.5f);
            glassLight.intensity = 0.03f + 0.03f * shown + 0.1f * gone;
        }
    }
}
