using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Phonetic response trials, on whichever subject is in the chamber. The operator loads a phrase
/// cartridge, mixes the tone of the voice on the board's faders, sets a carrier frequency on the dial,
/// then transmits. What is said is still heard for a while, and for that long it brings out an emotion: the phrase and
/// its tone together say which (VoiceMap), and it is another in every subject. The faders are heard too: the reader of
/// the phrases is frightened, sad, furious, glad or desperate by as much as they are up (VoiceActor). Some pay and stir it up, others calm it.
/// Nothing said brings one out too. The louder the mix, the longer it is heard.
/// Besides, each trial the subject is waiting for one phrase, inflection and frequency among those fitted to
/// the desk, drawn by its tastes; how close the transmission came shows as the response match, so the operator
/// homes in on it. A good match is heard for longer and opens a rapport, and while that lasts more knowledge
/// comes in; it fades, and has to be won again. How much each part counts, how it answers, and what a hostile
/// tone, a plea or a shrill carrier does to it, is in its profile (SCP-049 listens to the words, SCP-939 to the
/// tone, SCP-650 only to the pitch: the carrier, as the tone bends it, brings its emotions out). The upper push-to-talk button
/// transmits, the lower ends the session.
/// </summary>
public class PhoneticExperiment : ExperimentController
{
    public static readonly string[] Phrases = { "Hello?", "How old are you?", "Please help!", "What is your name?", "What do you want?" };
    public static readonly string[] Frequencies = { "110 Hz", "220 Hz", "432 Hz", "880 Hz", "1760 Hz", "3520 Hz" };
    static readonly float[] Hz = { 110f, 220f, 432f, 880f, 1760f, 3520f };

    [Header("Controls")]
    [SerializeField] ZoneSelector phraseCartridges;
    [Tooltip("One for each tone, in the order of VoiceMap.ToneNames.")]
    [SerializeField] StepControl[] toneFaders;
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
    /// <summary>How much of each tone is in the voice that the faders are set to, and in the one that was played last (VoiceMap.Shares).</summary>
    public float[] Voice => VoiceMap.Shares(Faders);
    public float[] Said => said;
    /// <summary>The phrase that is loaded, and what the subject still has in its ear: null for nothing, or nothing but a pitch.</summary>
    public int Phrase => phraseCartridges.Selected;
    public Elicitation Heard => hearing > 0f ? field : null;
    public Vector2 HeardAt => VoiceMap.At(saidPhrase, said);
    /// <summary>How much of what it heard is left, 0 to 1.</summary>
    public float StillHears => hearing > 0f ? hearing / hearingAll : 0f;
    public bool Quiet => Silent;
    /// <summary>The words count, and how they are said: the subject's sheet has a chart of voices, and not a list.</summary>
    public bool Charted => !Profile.HearsPitch;
    public int Frequency => frequencyDial.Index;
    public static float FrequencyHz(int index) => Hz[index];
    public static int Syllables(int phrase) => Mathf.Max(2, Phrases[phrase].Split(' ').Length * 2);
    /// <summary>Playback started: the phrase, how much of each tone is in it (VoiceMap.Shares), and the carrier's step.</summary>
    public event System.Action<int, float[], int> Transmitted;
    /// <summary>The subject answered a transmission: how close it came (0 to 1), and whether it was hostile.</summary>
    public event System.Action<float, bool> Answered;

    int targetPhrase, targetFrequency;
    float[] targetVoice = { 1f, 0f, 0f, 0f, 0f, 0f };
    int trial = 1;
    float transmitLeft;
    float lastMatch = -1f;
    float response;
    // How open the link to the subject is after its last answer, 0 to 1. What that is worth at most grows with what
    // there is to get right: the carrier, and the inflection.
    float rapport, rapportWorth = 0.7f;
    // What a voice of nothing but anger and despair brings in on top, with HOSTILE INFLECTIONS.
    const float HostileWorth = 0.5f;
    const float RapportSeconds = 16f, RapportStir = 0.012f;
    // What it still has in its ear, and for how long: from a bad match to an exact one. After that, silence.
    static readonly Vector2 HeardFor = new Vector2(6f, 12f);
    const float SilenceSeconds = 4f;
    Stimulus heard;
    Elicitation field;
    float hearing, hearingAll = 1f, quiet;
    // What was played last: the desk may be set to something else by the time it is over.
    float[] said = { 1f, 0f, 0f, 0f, 0f, 0f };
    int saidPhrase, saidCarrier;
    float loud = 1f;
    AudioClip made;
    // The voice is made beside the game as the desk is set, so that it is there when TRANSMIT is pressed.
    static readonly Task<VoiceActor.Reading>[] Readings = new Task<VoiceActor.Reading>[Phrases.Length];
    Task<float[]> making;
    // Which one is being made or was made last, which one was transmitted, and whether that is still to be heard.
    long ordered = -1, wanted = -1;
    bool owed;
    readonly float[] faders = new float[VoiceMap.Tones];
    string called;
    float mixedAt = -1f;
    // With the INFLECTION EQUALIZER: which way the last answer wanted each fader (1 up, -1 down), and when that was.
    readonly int[] leans = new int[VoiceMap.Tones];
    float leansAt;
    bool toldOfLeans;
    float[] Faders { get { for (int i = 0; i < faders.Length; i++) faders[i] = toneFaders[i].Normalized; return faders; } }

    /// <summary>What the desk is set to bring out: the phrase, or for one that hears only the pitch the carrier.</summary>
    Stimulus Chosen => Profile.HearsPitch ? Stimulus.Hz110 + frequencyDial.Index : Stimulus.SaidHello + phraseCartridges.Selected;
    /// <summary>The step of the carrier that a voice is heard at, bent as it is by its tone.</summary>
    static int Pitch(int carrier, float[] voice) => Mathf.Clamp(Mathf.RoundToInt(carrier + VoiceMap.Bend(voice)), 0, Frequencies.Length - 1);
    bool Silent => Running && hearing <= 0f && transmitLeft <= 0f && quiet >= SilenceSeconds * EmotionSense.Enough;
    float lampBase = -1f;

    public void ConfigureControls(ZoneSelector phrases, StepControl[] tones, StepControl frequency, PushButton transmit, PushButton end)
    {
        phraseCartridges = phrases; toneFaders = tones; frequencyDial = frequency; transmitButton = transmit; endButton = end;
    }

    public void ConfigureChamber(AudioSource deskSpeaker, Light lamp)
    {
        speaker = deskSpeaker; examLamp = lamp;
    }

    float calmScale = 1f;

    protected override UpgradeStat DataStat => UpgradeStat.PhoneticData;

    /// <summary>The first run has "Hello?" and "What is your name?", every tone, and a 432 Hz carrier.</summary>
    protected override void ApplyResearch()
    {
        SealZones(phraseCartridges, (1, "p_cart"), (2, "p_cart"), (4, "p_cart2"));
        if (Seal(frequencyDial, "p_dial")) frequencyDial.SetIndex(2, false);
        calmScale = Mathf.Max(0.2f, 1f - ResearchProgress.Stat(UpgradeStat.PhoneticCalm));
        rapportWorth = 0.7f + (frequencyDial.Sealed ? 0f : 0.8f) + (ResearchProgress.Has("p_eq") ? 0.8f : 0f);
    }

    public override System.Collections.Generic.IEnumerable<PanelControl[]> Fallible => new[]
    {
        new PanelControl[] { transmitButton }, new PanelControl[] { frequencyDial }, phraseCartridges.Zones, toneFaders,
    };

    protected override string StandbyHint => "Load a phrase cartridge, mix its inflection on the faders, then TRANSMIT.";
    protected override string RunningHint => Profile.HearsPitch
        ? NeedsCalm ? "It is stirring. Some carriers calm it, and so may silence." : "Each carrier brings out its own emotion. A good MATCH pays more until it fades."
        : NeedsCalm ? "It is stirring. Some voices calm it, and so may silence." : "Phrase and tone bring out an emotion together. A good MATCH pays more until it fades.";
    protected override string ReadoutTitle => "AUDIO EMITTER";

    protected override void Start()
    {
        phraseCartridges.Changed += i => screen.Log(Loc.F("Cartridge loaded: \"{0}\"", Loc.T(Phrases[i])));
        phraseCartridges.Changed += i => Cut();
        called = VoiceMap.Called(Voice);
        for (int i = 0; i < toneFaders.Length; i++)
        {
            var fader = toneFaders[i];
            int tone = i;
            fader.Reads = Level;
            fader.Changed += _ => mixedAt = Time.time;
            // Its slot is lit up to the cap, and beats with the voice as it is played.
            // After an answer the light runs out of it for more of that tone, or back for less, fainter once it has been moved.
            fader.LitBy(() =>
            {
                float lean = Transmitting ? 0f : leans[tone] * (fader.TouchedAt > leansAt ? 0.35f : 1f);
                float level = fader.Index == 0 ? GlowSignal.Idle : Transmitting ? 0.7f + 0.5f * Mathf.PerlinNoise(Time.time * 9f, 2f) : lean != 0f ? 0.6f : Running ? GlowSignal.On : 0.7f;
                return new GlowSignal(level, Mathf.Max(GlowSignal.Least, fader.Normalized), null, lean);
            });
        }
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
        ReadPhrases();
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
        targetPhrase = Pick(i => !phraseCartridges.Zone(i).Sealed, phraseCartridges.Count, p.PhraseOdds);
        // One tone all through, and as often as not something of a second one in it.
        var wanted = new float[VoiceMap.Tones];
        int tone = Pick(i => true, VoiceMap.Tones, p.EmotionOdds);
        if (tone != VoiceMap.Neutral)
        {
            int second = Random.value < 0.5f ? Pick(i => i != tone, VoiceMap.Tones, p.EmotionOdds) : tone;
            wanted[second] = 0.5f;
            wanted[tone] = 1f;
        }
        targetVoice = VoiceMap.Shares(wanted);
        targetFrequency = frequencyDial.Sealed ? 2 : Random.Range(0, Mathf.Min(p.MaxCarrier, Frequencies.Length - 1) + 1);
    }

    /// <summary>One of those there are, drawn by its odds.</summary>
    static int Pick(System.Func<int, bool> there, int count, float[] odds)
    {
        float total = 0f;
        int last = 0;
        for (int i = 0; i < count; i++) if (there(i)) total += Odds(odds, i);
        float r = Random.value * total;
        for (int i = 0; i < count; i++)
        {
            if (!there(i)) continue;
            last = i;
            r -= Odds(odds, i);
            if (r <= 0f) break;
        }
        return last;
    }

    static float Odds(float[] odds, int i) => i < odds.Length ? Mathf.Max(0f, odds[i]) : 1f;

    void Transmit()
    {
        if (transmitLeft > 0f) { screen.Log("Playback in progress.", TerminalScreen.Amber); return; }
        if (VoiceMap.Loudness(Faders) < 0.05f) { screen.Log("Every fader is down. Nothing goes out.", TerminalScreen.Amber); return; }
        if (!Running) StartSession();
        if (!Running) return;
        saidPhrase = phraseCartridges.Selected; saidCarrier = frequencyDial.Index; said = Voice; loud = VoiceMap.Loudness(Faders);
        Name();
        screen.Log(Loc.F("Playback: \"{0}\" [{1}, {2}]", Loc.T(Phrases[saidPhrase]), Loc.T(called), Frequencies[saidCarrier]));
        transmitLeft = TransmitSeconds;
        quiet = 0f;
        Transmitted?.Invoke(saidPhrase, said, saidCarrier);
        wanted = Take(saidPhrase, saidCarrier, said);
        owed = speaker != null;
        Rehearse();
    }

    /// <summary>One number for a phrase on a carrier in a mix of tones: two that sound alike have the same.</summary>
    static long Take(int phrase, int carrier, float[] voice)
    {
        long take = phrase * 8 + carrier;
        foreach (float share in voice) take = take * 256 + Mathf.RoundToInt(share * 200f);
        return take;
    }

    /// <summary>
    /// Has the voice made that the desk is set to, one at a time and always the newest, and plays the one that was
    /// transmitted: at once if it is there, or as soon as it is.
    /// </summary>
    void Rehearse()
    {
        // Too late, or the session was ended over it.
        if (!Transmitting) owed = false;
        if (making != null && making.IsCompleted && owed && ordered == wanted)
        {
            owed = false;
            Play();
        }
        if (making != null && !making.IsCompleted) return;
        bool sending = owed && ordered != wanted;
        int phrase = sending ? saidPhrase : phraseCartridges.Selected, carrier = sending ? saidCarrier : frequencyDial.Index;
        var voice = sending ? said : Voice;
        long take = Take(phrase, carrier, voice);
        if (take == ordered) return;
        var reading = Readings[phrase];
        if (reading == null || !reading.IsCompleted) return;
        ordered = take;
        making = Task.Run(() => reading.Result == null ? null : VoiceActor.Say(reading.Result, voice, Hz[carrier]));
    }

    void Play()
    {
        if (making.IsFaulted) Debug.LogException(making.Exception);
        var voice = making.IsFaulted ? null : making.Result;
        // Every mix is another recording: only the last one is kept.
        speaker.Stop();
        if (made != null) Destroy(made);
        if (voice == null) made = Tone(Hz[saidCarrier], said, Phrases[saidPhrase].Split(' ').Length);
        else
        {
            made = AudioClip.Create("Transmission", voice.Length, 1, Readings[saidPhrase].Result.Rate, false);
            made.SetData(voice, 0);
        }
        speaker.clip = made;
        speaker.PlayOneShot(made, Mathf.Lerp(0.3f, 1f, loud));
    }

    /// <summary>Takes the recordings of the phrases apart, once for as long as the game runs, one after the other beside it.</summary>
    static void ReadPhrases()
    {
        Task before = Task.CompletedTask;
        for (int i = 0; i < Readings.Length; i++)
        {
            if (Readings[i] != null && !Readings[i].IsFaulted) continue;
            var read = SoundBank.Take("Phrase", i);
            float[] samples = null;
            int rate = 0;
            if (read != null && read.LoadAudioData())
            {
                samples = new float[read.samples * read.channels];
                rate = read.frequency;
                if (!read.GetData(samples, 0)) samples = null;
            }
            before = Readings[i] = before.ContinueWith(_ => samples == null ? null : VoiceActor.Study(samples, rate), TaskScheduler.Default);
        }
    }

    /// <summary>What the operator sent last in this run, as it sounded, and its words: SCP-939 keeps every voice that it hears. Null if nothing was.</summary>
    public AudioClip LastSaid(out string words)
    {
        words = Phrases[saidPhrase];
        return made;
    }

    /// <summary>The phrase of the last transmission (0 to 4), or -1 if there was none, and whether it was said in anger or despair.</summary>
    public (int phrase, bool harsh) LastWords => made == null ? (-1, false) : (saidPhrase, Harsh(said) >= 0.45f);

    /// <summary>Where a finger goes on TRANSMIT.</summary>
    public Vector3 TransmitAt => transmitButton != null ? transmitButton.HandPoint : transform.position;

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (made != null) Destroy(made);
    }

    static string Level(int step) => (step / (VoiceSteps - 1f)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>The positions of a fader: from 0 to 1 by tenths.</summary>
    public const int VoiceSteps = 11;

    /// <summary>What the mix is called, logged once the hand has come to rest.</summary>
    void Name()
    {
        mixedAt = -1f;
        string now = VoiceMap.Called(Voice);
        if (now == called) return;
        called = now;
        screen.Log(Loc.F("Inflection: {0}.", Loc.T(called)));
    }

    protected override void Simulate(float dt)
    {
        if (mixedAt >= 0f && Time.time > mixedAt + 0.7f) Name();
        Rehearse();
        response = Mathf.MoveTowards(response, 0f, dt * 0.35f);
        rapport = Mathf.MoveTowards(rapport, 0f, dt / RapportSeconds);
        Boost("RAPPORT", 1f + rapportWorth * rapport);
        if (hearing > 0f && Harsh(said) > 0.05f && ResearchProgress.Has("p_eq2")) Boost("HOSTILE VOICE", 1f + HostileWorth * Harsh(said));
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
        Emotions.Hears(Heard, VoiceMap.Note(saidPhrase, said));
        if (hearing > 0f) Sense(heard, 1f);
        else Sense(Stimulus.Silence, Mathf.Clamp01(quiet / SilenceSeconds));
        Study.Hold("silence", Silent, EmotionSense.Rise, dt);
        UpdateLamp();
    }

    /// <summary>Another cartridge goes in, or for one that hears only the pitch another carrier: the last phrase breaks off, so that there is time to calm a subject.</summary>
    void Cut()
    {
        if (hearing <= 0f || (Profile.HearsPitch ? saidCarrier == frequencyDial.Index : heard == Chosen)) return;
        hearing = quiet = 0f;
    }

    protected override void Idle(float dt)
    {
        if (mixedAt >= 0f && Time.time > mixedAt + 0.7f) Name();
        response = Mathf.MoveTowards(response, 0f, dt * 0.35f);
        rapport = 0f;
        transmitLeft = hearing = quiet = 0f;
        Rehearse();
        System.Array.Clear(leans, 0, leans.Length);
        UpdateLamp();
    }

    void Evaluate()
    {
        var p = Profile;
        int phrase = saidPhrase, freq = saidCarrier;
        var weights = p.MatchWeights / Mathf.Max(0.01f, p.MatchWeights.x + p.MatchWeights.y + p.MatchWeights.z);
        // The nearer the tone, the better: a fader a step off is as good as right.
        float near = 1f - Mathf.InverseLerp(0.1f, 0.8f, Vector2.Distance(VoiceMap.Tone(said), VoiceMap.Tone(targetVoice)));
        float match = (phrase == targetPhrase ? weights.x : 0f)
                      + near * weights.y
                      + weights.z * (1f - Mathf.Abs(freq - targetFrequency) / 5f);
        lastMatch = match;
        response = match;
        rapport = Mathf.Max(rapport, Mathf.InverseLerp(0.2f, 1f, match));
        heard = p.HearsPitch ? Stimulus.Hz110 + Pitch(freq, said) : Stimulus.SaidHello + phrase;
        field = p.HearsPitch ? null : VoiceMap.Field(p, VoiceMap.At(phrase, said));
        hearing = hearingAll = Mathf.Lerp(HeardFor.x, HeardFor.y, match) * Mathf.Lerp(0.55f, 1f, loud);

        // How much anger and despair there is in it that nobody asked for.
        float harsh = Harsh(said);
        bool hostile = harsh >= 0.45f && Harsh(targetVoice) < 0.3f;
        if (match >= 0.6f) Study.Found("match");
        if (match >= 0.95f) Study.Found("trial");
        if (hostile) Study.Found("hostile");
        if (freq >= 4) Study.Found("shrill");
        if (ResearchProgress.Has("p_analyzer"))
            screen.Log(Loc.F("ANALYZER: PHRASE {0}  INFLECTION {1}  CARRIER {2}", Loc.T(phrase == targetPhrase ? "MATCHES" : "--"), near >= 0.8f ? Loc.T("MATCHES") : Wanting(),
                Loc.T(freq == targetFrequency ? "MATCHES" : freq < targetFrequency ? "TOO LOW" : "TOO HIGH")), TerminalScreen.Dim);

        Lean(near);

        if (match >= 0.95f)
        {
            screen.Log(Reply(4, phrase), TerminalScreen.White);
            screen.Log(Loc.F("Vocal pattern recorded. Trial {0} complete.", $"{trial:00}"), TerminalScreen.Green);
            Collect(6f);
            trial++;
            NewTrial();
            System.Array.Clear(leans, 0, leans.Length);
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
        JoltFrom(phrase, freq, match, hostile ? harsh : 0f);
        Answered?.Invoke(match, hostile);
    }

    /// <summary>
    /// The equalizer: which way each fader has to go from the voice that was just answered to the one that is waited for.
    /// Never how far, and as long as the tone isn't right there is always one that moves. Nothing for a subject that hears
    /// only the pitch: the tone is as good as nothing to it, but for what it does to the carrier.
    /// </summary>
    void Lean(float near)
    {
        System.Array.Clear(leans, 0, leans.Length);
        leansAt = Time.time;
        if (near >= 0.97f || Profile.HearsPitch || !ResearchProgress.Has("p_eq")) return;
        int most = -1;
        float widest = 0f;
        for (int i = 0; i < leans.Length; i++)
        {
            float off = targetVoice[i] - said[i];
            // At its end already: the others have to make room for it.
            if (off > 0f ? toneFaders[i].Normalized >= 1f : toneFaders[i].Normalized <= 0f) continue;
            if (Mathf.Abs(off) >= 0.08f) leans[i] = off > 0f ? 1 : -1;
            if (Mathf.Abs(off) > widest) { widest = Mathf.Abs(off); most = i; }
        }
        if (most >= 0) leans[most] = targetVoice[most] > said[most] ? 1 : -1;
        if (toldOfLeans) return;
        toldOfLeans = true;
        screen.Log("EQUALIZER: the light in a fader runs the way its tone is wanted.", TerminalScreen.Dim);
    }

    static float Harsh(float[] voice) => voice[VoiceMap.Anger] + voice[VoiceMap.Despair];

    /// <summary>What the subject misses most in the tone of the last transmission, or has too much of: MORE JOY.</summary>
    string Wanting()
    {
        int most = 1;
        for (int i = 2; i < VoiceMap.Tones; i++) if (Mathf.Abs(targetVoice[i] - said[i]) > Mathf.Abs(targetVoice[most] - said[most])) most = i;
        return Loc.F(targetVoice[most] > said[most] ? "MORE {0}" : "LESS {0}", Loc.T(VoiceMap.ToneNames[most]));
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
    void JoltFrom(int phrase, int freq, float match, float hostile)
    {
        float scale = calmScale;
        Jolt(Stimulus.Voice, 1f);
        if (phrase == 1 || phrase == 3) Jolt(Stimulus.Question, 1f, scale);
        if (phrase == 2) Jolt(Stimulus.Plea, 1f, scale);
        if (hostile > 0f) Jolt(Stimulus.Hostile, hostile, scale);
        float afraid = said[VoiceMap.Fear] + said[VoiceMap.Despair];
        if (afraid > 0.2f) Jolt(Stimulus.Fear, afraid, scale);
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
        // The voice as it is mixed just now: what it is called, and how much of what is in it.
        var voice = Voice;
        var mix = new System.Text.StringBuilder($"{Loc.T("INFLECTION")} <color={TerminalScreen.White}>{Loc.T(VoiceMap.Called(voice))}</color>");
        var tones = VoiceMap.Heard(voice);
        for (int i = 0; i < Mathf.Min(tones.Count, 3); i++) mix.Append($"   {Loc.T(VoiceMap.ToneNames[tones[i]])} {voice[tones[i]] * 100f:0}%");
        // One that hears only the pitch: what the tone makes of the carrier.
        string bent = Profile.HearsPitch && Pitch(freq, voice) != freq ? $"<color={TerminalScreen.Amber}>{Loc.F("HEARD AT {0}", Frequencies[Pitch(freq, voice)])}</color>  " : "";
        return
            $"{Loc.T("PHRASE")} <color={TerminalScreen.White}>\"{Loc.T(Phrases[phraseCartridges.Selected])}\"</color>   {status}\n{mix}\n" +
            $"{Loc.T("CARRIER")} {Frequencies[freq]}  {bent}{TerminalScreen.Wave(transmitLeft > 0f ? 0.9f : Mathf.Max(0.08f, response * 0.6f), 0.6f + freq * 0.35f, Time.time, bent != "" ? 26 : 48)}\n" +
            $"{Loc.T("MATCH")} {match}   {Loc.T("RAPPORT")} {TerminalScreen.Meter(rapport, 12, TerminalScreen.Amber)}   {Loc.T("TRIAL")} {trial:00}\n" +
            $"{AgitationLine()}   {Loc.T("STILL HEARS")} {ear}";
    }

    public override string ChoiceKind => Profile.HearsPitch ? "PITCH" : "PHRASE";
    public override string ToFindOut => Profile.HearsPitch ? "It hears only the pitch: the carrier, and how far the tone of the voice bends it up or down. Or say nothing at all."
        : "The phrase says where a voice begins, and each fader draws it towards its tone. Where it ends up is what the subject hears.";
    public override System.Collections.Generic.IEnumerable<DeskChoice> Choices
    {
        get
        {
            bool pitch = Profile.HearsPitch;
            for (int i = 0; i < (pitch ? Frequencies.Length : Phrases.Length); i++)
            {
                var said = (pitch ? Stimulus.Hz110 : Stimulus.SaidHello) + i;
                bool fitted = pitch ? !frequencyDial.Sealed || Reached(i - frequencyDial.Index) : !phraseCartridges.Zone(i).Sealed;
                yield return new DeskChoice(pitch ? Frequencies[i] : $"\"{Loc.T(Phrases[i])}\"", said, fitted, hearing > 0f && heard == said);
            }
            yield return new DeskChoice(Loc.T("SILENCE"), Stimulus.Silence, true, Silent);
        }
    }

    /// <summary>Whether a tone can bend the voice by so many steps of the carrier.</summary>
    static bool Reached(int steps)
    {
        if (steps == 0) return true;
        for (int i = 1; i < VoiceMap.Tones; i++)
        {
            var alone = new float[VoiceMap.Tones];
            alone[i] = 1f;
            float bend = VoiceMap.Bend(alone);
            if (bend * steps > 0f && Mathf.Abs(bend) >= Mathf.Abs(steps)) return true;
        }
        return false;
    }

    /// <summary>
    /// How a mix of tones bends that tone at a moment of it (seconds, and from 0 at its start to 1 at its end): faster is
    /// higher. Fright trembles, sorrow sinks, anger is deep, joy rises, despair wavers, and each does as much as there is of it.
    /// </summary>
    static float Bent(float[] voice, float t, float u)
    {
        float bend = 1f - 0.06f * voice[VoiceMap.Anger] + (Mathf.Lerp(0.95f, 0.78f, u) - 1f) * voice[VoiceMap.Sadness] + (Mathf.Lerp(1.02f, 1.2f, u) - 1f) * voice[VoiceMap.Joy];
        if (voice[VoiceMap.Fear] > 0f) bend += (0.07f + 0.055f * Mathf.Sin(t * 2f * Mathf.PI * 9f)) * voice[VoiceMap.Fear];
        if (voice[VoiceMap.Despair] > 0f) bend += (0.1f + 0.09f * Mathf.Sin(t * 2f * Mathf.PI * 3f)) * voice[VoiceMap.Despair];
        return bend;
    }

    /// <summary>
    /// The phrase without its recording: a carrier tone gated into syllables, shaped by the
    /// inflection (fear trembles, sadness falls, anger is harsh, joy rises, desperation wavers).
    /// </summary>
    static AudioClip Tone(float frequency, float[] tones, int words)
    {
        const int rate = 44100;
        const float length = 1.4f;
        var data = new float[(int)(rate * length)];
        float phase = 0f;
        int syllables = Mathf.Max(2, words * 2);
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate, u = t / length;
            phase += 2f * Mathf.PI * frequency * Bent(tones, t, u) / rate;
            float s = Mathf.Sin(phase);
            s = Mathf.Lerp(s, Mathf.Clamp(s * 3f, -1f, 1f), tones[VoiceMap.Anger]);
            float gate = Mathf.Clamp01(Mathf.Sin(u * syllables * Mathf.PI) * 3f);
            float env = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((length - t) * 20f);
            data[i] = s * gate * env * 0.25f;
        }
        var clip = AudioClip.Create("Transmission", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
