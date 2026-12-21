using UnityEngine;

/// <summary>
/// SCP-049 phonetic experiment. The operator loads a phrase cartridge, picks an emotional
/// inflection on the equalizer and a carrier frequency on the dial, then transmits. Each trial
/// SCP-049 is receptive to one phrase, inflection and frequency; how close the transmission came
/// shows as the response match, so the operator homes in on it. Hostile inflections and shrill
/// frequencies agitate it. The upper push-to-talk button transmits, the lower ends the session.
/// </summary>
public class PhoneticExperiment : ExperimentController
{
    public static readonly string[] Phrases = { "Hello?", "How old are you?", "Please help!", "What is your name?", "What do you want?" };
    public static readonly string[] Emotions = { "NEUTRAL", "FEAR", "SADNESS", "ANGER", "JOY", "DESPERATION" };
    public static readonly string[] Frequencies = { "110 Hz", "220 Hz", "432 Hz", "880 Hz", "1760 Hz", "3520 Hz" };
    static readonly float[] Hz = { 110f, 220f, 432f, 880f, 1760f, 3520f };

    // Original lines; the subject's reply grows longer the closer the transmission came.
    static readonly string[] Replies =
    {
        "\"Who speaks? Show yourself.\"",
        "\"Your voice trembles. A symptom, perhaps.\"",
        "\"I hear no sickness in you. Not yet.\"",
        "\"Come closer. I only wish to examine you.\"",
        "\"You understand, then. The cure is all that matters.\"",
    };

    [Header("Controls")]
    [SerializeField] ZoneSelector phraseCartridges;
    [SerializeField] ZoneSelector emotionPanel;
    [SerializeField] StepControl frequencyDial;
    [SerializeField] PushButton transmitButton;
    [SerializeField] PushButton endButton;

    [Header("Chamber and desk")]
    [SerializeField] AudioSource speaker;
    [SerializeField] Light examLamp;

    // Read by the chamber effects (PhoneticChamberVfx).
    public const float TransmitSeconds = 1.6f;
    public bool Transmitting => transmitLeft > 0f;
    public float Response => response;
    public int Emotion => emotionPanel.Selected;
    public int Frequency => frequencyDial.Index;
    public static float FrequencyHz(int index) => Hz[index];
    public static int Syllables(int phrase) => Mathf.Max(2, Phrases[phrase].Split(' ').Length * 2);
    /// <summary>Playback started: phrase, inflection and carrier frequency indices.</summary>
    public event System.Action<int, int, int> Transmitted;
    /// <summary>The subject answered a transmission: how close it came (0 to 1), and whether it was hostile.</summary>
    public event System.Action<float, bool> Answered;

    int targetPhrase, targetEmotion, targetFrequency;
    int trial = 1;
    float transmitLeft;
    float lastMatch = -1f;
    float response;
    float lampBase = -1f;

    public void ConfigureControls(ZoneSelector phrases, ZoneSelector emotions, StepControl frequency, PushButton transmit, PushButton end)
    {
        phraseCartridges = phrases; emotionPanel = emotions; frequencyDial = frequency; transmitButton = transmit; endButton = end;
    }

    public void ConfigureChamber(AudioSource deskSpeaker, Light lamp)
    {
        speaker = deskSpeaker; examLamp = lamp;
    }

    float calmScale = 1f;

    protected override UpgradeStat DataStat => UpgradeStat.PhoneticData;

    /// <summary>The first run has "Hello?" and "What is your name?", a neutral voice and a 432 Hz carrier.</summary>
    protected override void ApplyResearch()
    {
        SealZones(phraseCartridges, (1, "p_cart"), (2, "p_cart"), (4, "p_cart2"));
        SealZones(emotionPanel, (1, "p_eq"), (2, "p_eq"), (4, "p_eq"), (3, "p_eq2"), (5, "p_eq2"));
        if (Seal(frequencyDial, "p_dial")) frequencyDial.SetIndex(2, false);
        calmScale = Mathf.Max(0.2f, 1f - ResearchProgress.Stat(UpgradeStat.PhoneticCalm));
    }

    protected override string StandbyHint => "Load a phrase cartridge, set inflection and frequency, then TRANSMIT.";
    protected override string RunningHint => "Try other phrases and tones. Raise MATCH; keep 049 calm.";
    protected override string ReadoutTitle => "AUDIO EMITTER";

    protected override void Start()
    {
        NewTrial();
        phraseCartridges.Changed += i => screen.Log($"Cartridge loaded: \"{Phrases[i]}\"");
        emotionPanel.Changed += i => screen.Log($"Inflection: {Emotions[i]}.");
        frequencyDial.Changed += i => screen.Log($"Carrier frequency: {Frequencies[i]}.");
        transmitButton.Pressed += Transmit;
        endButton.Pressed += () => StopSession("Session ended by operator.");
        if (examLamp != null) lampBase = examLamp.intensity;
        base.Start();
    }

    void NewTrial()
    {
        targetPhrase = Random.Range(0, Phrases.Length);
        targetEmotion = Random.Range(0, Emotions.Length);
        targetFrequency = Random.Range(0, 4); // the shrillest carriers are never what it wants
    }

    void Transmit()
    {
        if (phase == Phase.Breach) { screen.Log("LOCKDOWN ACTIVE. Audio link cut.", TerminalScreen.Red); return; }
        if (transmitLeft > 0f) { screen.Log("Playback in progress.", TerminalScreen.Amber); return; }
        if (!Running) StartSession();
        if (!Running) return;
        int phrase = phraseCartridges.Selected, emotion = emotionPanel.Selected, freq = frequencyDial.Index;
        screen.Log($"Playback: \"{Phrases[phrase]}\" [{Emotions[emotion]}, {Frequencies[freq]}]");
        transmitLeft = TransmitSeconds;
        Transmitted?.Invoke(phrase, emotion, freq);
        if (speaker != null)
        {
            speaker.clip = Tone(Hz[freq], emotion, Phrases[phrase].Split(' ').Length);
            speaker.Play();
        }
    }

    protected override void Simulate(float dt)
    {
        response = Mathf.MoveTowards(response, 0f, dt * 0.35f);
        agitation -= dt * 0.01f;
        if (transmitLeft > 0f)
        {
            transmitLeft -= dt;
            if (transmitLeft <= 0f) Evaluate();
        }
        UpdateLamp();
    }

    protected override void Idle(float dt)
    {
        response = Mathf.MoveTowards(response, 0f, dt * 0.35f);
        transmitLeft = 0f;
        UpdateLamp();
    }

    void Evaluate()
    {
        int phrase = phraseCartridges.Selected, emotion = emotionPanel.Selected, freq = frequencyDial.Index;
        float match = (phrase == targetPhrase ? 0.5f : 0f)
                      + (emotion == targetEmotion ? 0.3f : 0f)
                      + 0.2f * (1f - Mathf.Abs(freq - targetFrequency) / 5f);
        lastMatch = match;
        response = match;

        bool hostile = (emotion == 3 || emotion == 5) && emotion != targetEmotion;
        if (hostile) agitation += 0.22f * calmScale;
        if (freq >= 4) agitation += 0.12f * calmScale;
        if (ResearchProgress.Has("p_analyzer"))
            screen.Log($"ANALYZER: PHRASE {(phrase == targetPhrase ? "MATCH" : "--")}  INFLECTION {(emotion == targetEmotion ? "MATCH" : "--")}  CARRIER {(freq == targetFrequency ? "MATCH" : freq < targetFrequency ? "LOW" : "HIGH")}", TerminalScreen.Dim);

        if (match >= 0.95f)
        {
            screen.Log($"{subjectId}: {Replies[4]}", TerminalScreen.White);
            screen.Log($"Vocal pattern recorded. Trial {trial:00} complete.", TerminalScreen.Green);
            Collect(25f);
            agitation -= 0.15f;
            trial++;
            NewTrial();
        }
        else if (match >= 0.6f)
        {
            screen.Log($"{subjectId}: {Replies[3]}", TerminalScreen.White);
            Collect(8f * match);
        }
        else if (match >= 0.4f)
        {
            screen.Log($"{subjectId}: {Replies[hostile ? 0 : 2]}", TerminalScreen.White);
            Collect(3f);
        }
        else if (match >= 0.25f)
        {
            screen.Log(hostile ? $"{subjectId} turns towards the speaker." : "Low-frequency vocalization detected.");
            Collect(1f);
        }
        else screen.Log("No response detected.", TerminalScreen.Dim);

        if (hostile) screen.Log($"{subjectId}: {Replies[1]}", TerminalScreen.Amber);
        ProvokeFrom(phrase, emotion, freq, match, hostile);
        Answered?.Invoke(match, hostile);
    }

    // ---------------------------------------------------------------- interference

    public override Anomaly[] Interferences => new[] { Anomaly.Diagnosis, Anomaly.Examination, Anomaly.TheCured };

    /// <summary>
    /// Every transmission is a conversation with the doctor. A strained voice or a personal question
    /// sounds to it like a symptom (the diagnosis); getting through to it makes it want to examine the
    /// speaker (the examination); a plea for help or a shrill carrier stirs up its "cured" (the 049-2).
    /// </summary>
    void ProvokeFrom(int phrase, int emotion, int freq, float match, bool hostile)
    {
        float scale = calmScale;
        float diagnosis = (hostile ? 0.3f : 0f) + (phrase == 1 || phrase == 3 ? 0.12f : 0f) + (match < 0.25f ? 0.05f : 0f);
        float examination = match >= 0.95f ? 0.4f : match >= 0.6f ? 0.25f : 0f;
        float cured = (phrase == 2 ? 0.3f : 0f) + (emotion == 1 || emotion == 5 ? 0.15f : 0f) + (freq >= 4 ? 0.2f : 0f);
        Provoke(Anomaly.Diagnosis, diagnosis * scale);
        Provoke(Anomaly.Examination, examination);
        Provoke(Anomaly.TheCured, cured * scale);
    }

    void UpdateLamp()
    {
        if (examLamp == null || lampBase < 0f) return;
        float flicker = agitation > 0.5f && Random.value < agitation * 0.15f ? Random.Range(0.1f, 0.6f) : 1f;
        examLamp.intensity = lampBase * flicker * (1f + response * 0.6f);
    }

    protected override string Readout()
    {
        string status = transmitLeft > 0f ? $"<color={TerminalScreen.Amber}>TRANSMITTING</color>"
            : Running ? $"<color={TerminalScreen.Green}>READY</color>" : $"<color={TerminalScreen.Dim}>STANDBY</color>";
        string match = lastMatch < 0f ? $"<color={TerminalScreen.Dim}>--</color>"
            : $"{TerminalScreen.Meter(lastMatch, 20, lastMatch >= 0.6f ? TerminalScreen.Green : TerminalScreen.Amber)} {lastMatch * 100f:0}%";
        int freq = frequencyDial.Index;
        return
            $"PHRASE <color={TerminalScreen.White}>\"{Phrases[phraseCartridges.Selected]}\"</color>   {status}\n" +
            $"INFLECTION {Emotions[emotionPanel.Selected]}   CARRIER {Frequencies[freq]}\n" +
            $"OUTPUT   {TerminalScreen.Wave(transmitLeft > 0f ? 0.9f : 0.08f, 0.6f + freq * 0.35f, Time.time, 56)}\n" +
            $"RESPONSE {TerminalScreen.Wave(response, 0.4f, Time.time * 0.7f, 56)}\n" +
            $"MATCH {match}   TRIAL {trial:00}\n" +
            $"{AgitationLine()}";
    }

    /// <summary>
    /// The phrase as the emitter plays it: a carrier tone gated into syllables, shaped by the
    /// inflection (fear trembles, sadness falls, anger is harsh, joy rises, desperation wavers).
    /// </summary>
    static AudioClip Tone(float frequency, int emotion, int words)
    {
        const int rate = 44100;
        const float length = 1.4f;
        var data = new float[(int)(rate * length)];
        float phase = 0f;
        int syllables = Mathf.Max(2, words * 2);
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, u = t / length;
            float f = frequency;
            switch (emotion)
            {
                case 1: f *= 1f + 0.04f * Mathf.Sin(t * 2f * Mathf.PI * 9f); break;
                case 2: f *= Mathf.Lerp(1f, 0.8f, u); break;
                case 4: f *= Mathf.Lerp(0.95f, 1.2f, u); break;
                case 5: f *= 1f + 0.12f * Mathf.Sin(t * 2f * Mathf.PI * 3f); break;
            }
            phase += 2f * Mathf.PI * f / rate;
            float s = Mathf.Sin(phase);
            if (emotion == 3) s = Mathf.Clamp(s * 3f, -1f, 1f);
            float gate = Mathf.Clamp01(Mathf.Sin(u * syllables * Mathf.PI) * 3f);
            float env = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((length - t) * 20f);
            data[i] = s * gate * env * 0.25f;
        }
        var clip = AudioClip.Create("Transmission", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
