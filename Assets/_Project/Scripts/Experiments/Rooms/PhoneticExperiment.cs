using UnityEngine;

/// <summary>
/// Phonetic response trials, on whichever subject is in the chamber. The operator loads a phrase
/// cartridge, picks an emotional inflection on the equalizer and a carrier frequency on the dial,
/// then transmits. What is said is still heard for a while, and for that long the phrase brings out its
/// emotion, another in every subject: some pay and stir it up, others calm it. Nothing said brings one out too.
/// Besides, each trial the subject is waiting for one phrase, inflection and frequency among those fitted to
/// the desk, drawn by its tastes; how close the transmission came shows as the response match, so the operator
/// homes in on it. A good match is heard for longer and opens a rapport, and while that lasts more knowledge
/// comes in; it fades, and has to be won again. How much each part counts, how it answers, and what a hostile
/// tone, a plea or a shrill carrier does to it, is in its profile (SCP-049 listens to the words, SCP-939 to the
/// tone, SCP-650 only to the carrier, which brings its emotions out as well). The upper push-to-talk button
/// transmits, the lower ends the session.
/// </summary>
public class PhoneticExperiment : ExperimentController
{
    public static readonly string[] Phrases = { "Hello?", "How old are you?", "Please help!", "What is your name?", "What do you want?" };
    public static new readonly string[] Emotions = { "NEUTRAL", "FEAR", "SADNESS", "ANGER", "JOY", "DESPERATION" };
    public static readonly string[] Frequencies = { "110 Hz", "220 Hz", "432 Hz", "880 Hz", "1760 Hz", "3520 Hz" };
    static readonly float[] Hz = { 110f, 220f, 432f, 880f, 1760f, 3520f };

    [Header("Controls")]
    [SerializeField] ZoneSelector phraseCartridges;
    [SerializeField] ZoneSelector emotionPanel;
    [SerializeField] StepControl frequencyDial;
    [SerializeField] PushButton transmitButton;
    [SerializeField] PushButton endButton;

    [Header("Chamber and desk")]
    [SerializeField] AudioSource speaker;
    [SerializeField] Light examLamp;

    public static readonly Instrument[] Instruments =
    {
        new Instrument("OUTPUT dB", "-40", "+3", 0.8f), new Instrument("CARRIER Hz", "110", "3.5k"),
        new Instrument("RESPONSE", "0", "10"), new Instrument("ACTIVITY", "0", "10", 0.7f),
    };

    public override float Reading(int instrument) => instrument switch
    {
        // It follows the syllables of what is playing.
        0 => Transmitting ? 0.35f + 0.55f * Mathf.PerlinNoise(Time.time * 7f, 3f) : 0.04f,
        1 => frequencyDial.Normalized,
        2 => response,
        _ => Mood,
    };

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
    // How open the link to the subject is after its last answer, 0 to 1. What that is worth at most grows with what
    // there is to get right: the carrier, and the inflection.
    float rapport, rapportWorth = 0.7f;
    const float RapportSeconds = 16f, RapportStir = 0.012f;
    // What it still has in its ear, and for how long: from a bad match to an exact one. After that, silence.
    static readonly Vector2 HeardFor = new Vector2(6f, 12f);
    const float SilenceSeconds = 4f;
    Stimulus heard;
    float hearing, hearingAll = 1f, quiet;
    /// <summary>What the desk is set to bring out: the phrase, or for one that hears only the pitch the carrier.</summary>
    Stimulus Chosen => Profile.HearsPitch ? Stimulus.Hz110 + frequencyDial.Index : Stimulus.SaidHello + phraseCartridges.Selected;
    bool Silent => Running && hearing <= 0f && transmitLeft <= 0f && quiet >= SilenceSeconds * EmotionSense.Enough;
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
        rapportWorth = 0.7f + (frequencyDial.Sealed ? 0f : 0.8f) + (emotionPanel.Zone(1).Sealed ? 0f : 0.8f);
    }

    public override System.Collections.Generic.IEnumerable<PanelControl[]> Fallible => new[]
    {
        new PanelControl[] { transmitButton }, new PanelControl[] { frequencyDial }, phraseCartridges.Zones, emotionPanel.Zones,
    };

    protected override string StandbyHint => "Load a phrase cartridge, set inflection and frequency, then TRANSMIT.";
    protected override string RunningHint => Profile.HearsPitch
        ? NeedsCalm ? "It is stirring. Some carriers calm it, and so may silence." : "Each carrier brings out its own emotion. A good MATCH pays more until it fades."
        : NeedsCalm ? "It is stirring. Some phrases calm it, and so may silence." : "Each phrase brings out its own emotion. A good MATCH pays more until it fades.";
    protected override string ReadoutTitle => "AUDIO EMITTER";

    protected override void Start()
    {
        phraseCartridges.Changed += i => screen.Log(Loc.F("Cartridge loaded: \"{0}\"", Loc.T(Phrases[i])));
        phraseCartridges.Changed += i => Cut();
        emotionPanel.Changed += i => screen.Log(Loc.F("Inflection: {0}.", Loc.T(Emotions[i])));
        frequencyDial.Changed += i => screen.Log(Loc.F("Carrier frequency: {0}.", Frequencies[i]));
        frequencyDial.Changed += i => { if (Profile.HearsPitch) Cut(); };
        transmitButton.Pressed += Transmit;
        endButton.Pressed += () => StopSession("Session ended by operator.");
        // TRANSMIT fills up as the phrase plays, louder with the voice, and runs down for as long as it is still heard; it also opens the session.
        transmitButton.LitBy(() => Transmitting
            ? new GlowSignal(0.75f + 0.45f * Mathf.PerlinNoise(Time.time * 9f, 2f), 1f - transmitLeft / TransmitSeconds)
            : Running && hearing > 0f ? new GlowSignal(GlowSignal.Ready, hearing / hearingAll)
            : phase == Phase.Standby || Running ? GlowSignal.Ready : GlowSignal.Idle);
        endButton.LitBy(() => Running ? GlowSignal.Ready : GlowSignal.Idle);
        if (examLamp != null) lampBase = examLamp.intensity;
        base.Start();
        // After the research grid has fitted the desk: the first trial is drawn from what is fitted.
        NewTrial();
    }

    /// <summary>
    /// What the subject will answer this trial: a phrase and an inflection fitted to the desk, drawn by
    /// its tastes, and a carrier up to the highest it wants (432 Hz while the dial is not fitted).
    /// </summary>
    void NewTrial()
    {
        var p = Profile;
        targetPhrase = Pick(phraseCartridges, p.PhraseOdds);
        targetEmotion = Pick(emotionPanel, p.EmotionOdds);
        targetFrequency = frequencyDial.Sealed ? 2 : Random.Range(0, Mathf.Min(p.MaxCarrier, Frequencies.Length - 1) + 1);
    }

    static int Pick(ZoneSelector selector, float[] odds)
    {
        float total = 0f;
        for (int i = 0; i < selector.Count; i++)
            if (!selector.Zone(i).Sealed) total += Odds(odds, i);
        if (total <= 0f) return selector.Selected;
        float r = Random.value * total;
        for (int i = 0; i < selector.Count; i++)
        {
            if (selector.Zone(i).Sealed) continue;
            r -= Odds(odds, i);
            if (r <= 0f) return i;
        }
        return selector.Selected;
    }

    static float Odds(float[] odds, int i) => i < odds.Length ? Mathf.Max(0f, odds[i]) : 1f;

    void Transmit()
    {
        if (phase == Phase.Breach) { screen.Log("LOCKDOWN ACTIVE. Audio link cut.", TerminalScreen.Red); return; }
        if (transmitLeft > 0f) { screen.Log("Playback in progress.", TerminalScreen.Amber); return; }
        if (!Running) StartSession();
        if (!Running) return;
        int phrase = phraseCartridges.Selected, emotion = emotionPanel.Selected, freq = frequencyDial.Index;
        screen.Log(Loc.F("Playback: \"{0}\" [{1}, {2}]", Loc.T(Phrases[phrase]), Loc.T(Emotions[emotion]), Frequencies[freq]));
        transmitLeft = TransmitSeconds;
        quiet = 0f;
        Transmitted?.Invoke(phrase, emotion, freq);
        if (speaker != null)
        {
            speaker.clip = Transmission(phrase, emotion, freq);
            speaker.Play();
        }
    }

    protected override void Simulate(float dt)
    {
        response = Mathf.MoveTowards(response, 0f, dt * 0.35f);
        rapport = Mathf.MoveTowards(rapport, 0f, dt / RapportSeconds);
        Boost("RAPPORT", 1f + rapportWorth * rapport);
        // The closer it is listening, the less it takes.
        agitation += RapportStir * rapport * dt;
        if (transmitLeft > 0f)
        {
            transmitLeft -= dt;
            if (transmitLeft <= 0f) Evaluate();
        }
        else if (hearing > 0f) hearing -= dt;
        else quiet += dt;
        // The last phrase is in its ear until it fades; then the link is open with nothing said on it, which it hears as well.
        if (hearing > 0f) Sense(heard, 1f);
        else Sense(Stimulus.Silence, Mathf.Clamp01(quiet / SilenceSeconds));
        Study.Hold("silence", Silent, EmotionSense.Rise, dt);
        UpdateLamp();
    }

    /// <summary>Another cartridge goes in, or for one that hears only the pitch another carrier: the last phrase breaks off, so that there is time to calm a subject.</summary>
    void Cut()
    {
        if (hearing <= 0f || heard == Chosen) return;
        hearing = quiet = 0f;
    }

    protected override void Idle(float dt)
    {
        response = Mathf.MoveTowards(response, 0f, dt * 0.35f);
        rapport = 0f;
        transmitLeft = hearing = quiet = 0f;
        UpdateLamp();
    }

    void Evaluate()
    {
        var p = Profile;
        int phrase = phraseCartridges.Selected, emotion = emotionPanel.Selected, freq = frequencyDial.Index;
        var weights = p.MatchWeights / Mathf.Max(0.01f, p.MatchWeights.x + p.MatchWeights.y + p.MatchWeights.z);
        float match = (phrase == targetPhrase ? weights.x : 0f)
                      + (emotion == targetEmotion ? weights.y : 0f)
                      + weights.z * (1f - Mathf.Abs(freq - targetFrequency) / 5f);
        lastMatch = match;
        response = match;
        rapport = Mathf.Max(rapport, Mathf.InverseLerp(0.2f, 1f, match));
        heard = Chosen;
        hearing = hearingAll = Mathf.Lerp(HeardFor.x, HeardFor.y, match);

        bool hostile = (emotion == 3 || emotion == 5) && emotion != targetEmotion;
        if (match >= 0.6f) Study.Found("match");
        if (match >= 0.95f) Study.Found("trial");
        if (hostile) Study.Found("hostile");
        if (freq >= 4) Study.Found("shrill");
        if (ResearchProgress.Has("p_analyzer"))
            screen.Log(Loc.F("ANALYZER: PHRASE {0}  INFLECTION {1}  CARRIER {2}", Loc.T(phrase == targetPhrase ? "MATCHES" : "--"), Loc.T(emotion == targetEmotion ? "MATCHES" : "--"),
                Loc.T(freq == targetFrequency ? "MATCHES" : freq < targetFrequency ? "TOO LOW" : "TOO HIGH")), TerminalScreen.Dim);

        if (match >= 0.95f)
        {
            screen.Log(Reply(4, phrase), TerminalScreen.White);
            screen.Log(Loc.F("Vocal pattern recorded. Trial {0} complete.", $"{trial:00}"), TerminalScreen.Green);
            Collect(6f);
            trial++;
            NewTrial();
        }
        else if (match >= 0.6f)
        {
            screen.Log(Reply(3, phrase), TerminalScreen.White);
            Collect(2f * match);
        }
        else if (match >= 0.4f)
        {
            screen.Log(Reply(hostile ? 0 : 2, phrase), TerminalScreen.White);
            Collect(1f);
        }
        else if (match >= 0.25f)
        {
            screen.Log(hostile ? Loc.F("{0} turns towards the speaker.", subjectId) : "Faint response detected.");
            Collect(0.5f);
        }
        else screen.Log("No response detected.", TerminalScreen.Dim);

        if (hostile) screen.Log(Reply(1, phrase), TerminalScreen.Amber);
        JoltFrom(phrase, emotion, freq, match, hostile);
        Answered?.Invoke(match, hostile);
    }

    string Reply(int tier, int phrase)
    {
        var replies = Profile.Replies;
        string line = replies != null && tier < replies.Length ? replies[tier] : "Response recorded.";
        return Loc.F(line, subjectId, Loc.T(Phrases[phrase]));
    }

    // ---------------------------------------------------------------- what it heard

    /// <summary>
    /// Every transmission is a conversation with the subject: what it hears (a voice, a personal
    /// question, a plea, a hostile or frightened tone, a shrill carrier) and how far it got through.
    /// Its profile says what each does to it. The dampening research softens all but the voice and
    /// the contact.
    /// </summary>
    void JoltFrom(int phrase, int emotion, int freq, float match, bool hostile)
    {
        float scale = calmScale;
        Jolt(Stimulus.Voice, 1f);
        if (phrase == 1 || phrase == 3) Jolt(Stimulus.Question, 1f, scale);
        if (phrase == 2) Jolt(Stimulus.Plea, 1f, scale);
        if (hostile) Jolt(Stimulus.Hostile, 1f, scale);
        if (emotion == 1 || emotion == 5) Jolt(Stimulus.Fear, 1f, scale);
        if (freq >= 4) Jolt(Stimulus.Shrill, 1f, scale);
        Jolt(Stimulus.Contact, match >= 0.95f ? 1f : match >= 0.6f ? 0.6f : 0f);
    }

    void UpdateLamp()
    {
        if (examLamp == null || lampBase < 0f) return;
        float flicker = agitation > 0.5f && Random.value < agitation * 0.15f ? Random.Range(0.1f, 0.6f) : 1f;
        examLamp.intensity = lampBase * flicker * (1f + response * 0.6f);
    }

    protected override string Readout()
    {
        string status = transmitLeft > 0f ? $"<color={TerminalScreen.Amber}>{Loc.T("TRANSMITTING")}</color>"
            : Running ? $"<color={TerminalScreen.Green}>{Loc.T("READY")}</color>" : $"<color={TerminalScreen.Dim}>{Loc.T("STANDBY")}</color>";
        string match = lastMatch < 0f ? $"<color={TerminalScreen.Dim}>--</color>"
            : $"{TerminalScreen.Meter(lastMatch, 20, lastMatch >= 0.6f ? TerminalScreen.Green : TerminalScreen.Amber)} {lastMatch * 100f:0}%";
        int freq = frequencyDial.Index;
        string ear = hearing > 0f ? $"{TerminalScreen.Meter(hearing / hearingAll, 10)} {Mathf.CeilToInt(hearing)} s" : $"<color={TerminalScreen.Dim}>{Loc.T(Silent ? "SILENCE" : "--")}</color>";
        return
            $"{Loc.T("PHRASE")} <color={TerminalScreen.White}>\"{Loc.T(Phrases[phraseCartridges.Selected])}\"</color>   {Loc.T("INFLECTION")} {Loc.T(Emotions[emotionPanel.Selected])}   {status}\n" +
            $"{Loc.T("CARRIER")} {Frequencies[freq]}  {TerminalScreen.Wave(transmitLeft > 0f ? 0.9f : Mathf.Max(0.08f, response * 0.6f), 0.6f + freq * 0.35f, Time.time, 48)}\n" +
            $"{Loc.T("MATCH")} {match}   {Loc.T("RAPPORT")} {TerminalScreen.Meter(rapport, 12, TerminalScreen.Amber)}   {Loc.T("TRIAL")} {trial:00}\n" +
            $"{AgitationLine()}   {Loc.T("STILL HEARS")} {ear}";
    }

    public override string ChoiceKind => Profile.HearsPitch ? "CARRIER" : "PHRASE";
    public override string ToFindOut => Profile.HearsPitch ? "Transmit on a carrier, or say nothing at all. For as long as it is still heard, the subject shows what that brings out in it."
        : "Play a phrase, or say nothing at all. For as long as it is still heard, the subject shows what that brings out in it.";
    public override System.Collections.Generic.IEnumerable<DeskChoice> Choices
    {
        get
        {
            bool pitch = Profile.HearsPitch;
            for (int i = 0; i < (pitch ? Frequencies.Length : Phrases.Length); i++)
            {
                var said = (pitch ? Stimulus.Hz110 : Stimulus.SaidHello) + i;
                bool fitted = pitch ? !frequencyDial.Sealed || i == frequencyDial.Index : !phraseCartridges.Zone(i).Sealed;
                yield return new DeskChoice(pitch ? Frequencies[i] : $"\"{Loc.T(Phrases[i])}\"", said, fitted, hearing > 0f && heard == said);
            }
            yield return new DeskChoice(Loc.T("SILENCE"), Stimulus.Silence, true, Silent);
        }
    }

    /// <summary>
    /// The phrase as the emitter plays it: somebody reading it out (Phrase in the SoundBank), on the carrier. The inflection
    /// bends the voice and the carrier buzzes through every syllable, so that the dial is always heard. Each is made once and kept.
    /// </summary>
    static AudioClip Transmission(int phrase, int emotion, int freq)
    {
        var said = SoundBank.Take("Phrase", phrase);
        if (said == null) return Tone(Hz[freq], emotion, Phrases[phrase].Split(' ').Length);
        return AnomalyAudio.Cached($"phrase{phrase}{emotion}{freq}", () =>
        {
            var voice = new float[said.samples * said.channels];
            if (!said.LoadAudioData() || !said.GetData(voice, 0)) return Tone(Hz[freq], emotion, Phrases[phrase].Split(' ').Length);
            int rate = said.frequency;
            var data = new System.Collections.Generic.List<float>(voice.Length * 2);
            float at = 0f, phase = 0f, loud = 0f;
            while (at < voice.Length - 1)
            {
                float t = data.Count / (float)rate, u = at / voice.Length;
                // Faster is higher: how the voice is bent, and the carrier with it.
                float bend = emotion switch
                {
                    1 => 1.07f + 0.055f * Mathf.Sin(t * 2f * Mathf.PI * 9f),
                    2 => Mathf.Lerp(0.95f, 0.78f, u),
                    3 => 0.94f,
                    4 => Mathf.Lerp(1.02f, 1.2f, u),
                    5 => 1.1f + 0.09f * Mathf.Sin(t * 2f * Mathf.PI * 3f),
                    _ => 1f,
                };
                int i = (int)at;
                float s = Mathf.Lerp(voice[i], voice[i + 1], at - i);
                at += bend;
                if (emotion == 3) s = (float)System.Math.Tanh(s * 4f) * 0.6f;
                loud = Mathf.Max(Mathf.Abs(s), loud - loud * 40f / rate);
                phase = (phase + Hz[freq] * bend / rate) % 1f;
                float carrier = Mathf.Sin(2f * Mathf.PI * phase);
                data.Add(s * (0.62f + 0.38f * carrier) + carrier * loud * 0.22f);
            }
            var made = data.ToArray();
            AnomalyAudio.Normalize(made, 0.8f);
            var clip = AudioClip.Create("Transmission", made.Length, 1, rate, false);
            clip.SetData(made, 0);
            return clip;
        });
    }

    /// <summary>
    /// The phrase without its recording: a carrier tone gated into syllables, shaped by the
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
