/// <summary>
/// The six emotions, what they multiply, and what brings each of them on in each subject. Every desk has
/// six things to choose from (profiles, phrases and silence, emissions, agents), and each of them brings
/// out one emotion, another in every subject; what goes with what is the game's own, drawn from each file
/// (CLAUDE.md, "Emotions and the SCP file"). For a voice that is the phrase and its tone together: By is where a phrase
/// is in a plain voice, and Said the fields round it that only a tone gets to (VoiceMap). Among what a desk begins with there is always one that calms
/// the subject and one that pays: going over from one to the other in time is the game.
/// </summary>
public static class EmotionCatalog
{
    public const int Count = 6;

    /// <summary>
    /// The columns of the file's table. The usual figures, by Emotion (happiness, sadness, fear, anger,
    /// surprise, disgust): first as the subject shows them, then once the emotion is confirmed on file.
    /// </summary>
    public static readonly MetricInfo[] Metrics =
    {
        new MetricInfo
        {
            Id = EmotionMetric.Knowledge, Name = "KNOWLEDGE", Good = 1,
            Usual = new[] { (1.3f, 1.6f), (1.15f, 1.4f), (1.9f, 2.4f), (2.0f, 2.6f), (2.1f, 2.9f), (1.5f, 1.9f) },
        },
        new MetricInfo
        {
            Id = EmotionMetric.Aggression, Name = "AGGRESSION", Good = -1,
            Usual = new[] { (0.5f, 0.3f), (0.35f, 0.2f), (1.7f, 1.5f), (2.0f, 1.7f), (1.8f, 1.55f), (1.35f, 1.2f) },
        },
        new MetricInfo
        {
            Id = EmotionMetric.Power, Name = "POWER USE", Good = -1,
            Usual = new[] { (0.8f, 0.6f), (0.6f, 0.4f), (1.25f, 1.15f), (1.15f, 1.05f), (1.3f, 1.2f), (1.0f, 0.85f) },
        },
    };

    public static string Name(Emotion e) => e.ToString().ToUpperInvariant();

    /// <summary>A multiplier as it is written down: 1.5, 1.15.</summary>
    public static string Figure(float value) => value.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>How well an emotion pays, 1 to 3, and which way it takes the subject and how hard: 1 to 3 stirs it, -1 to -3 calms it. The way it is written down before its figures are known.</summary>
    public static int Pays(float knowledge) => knowledge >= 1.85f ? 3 : knowledge >= 1.4f ? 2 : 1;
    public static int Stirs(float aggression) => aggression switch { <= 0.4f => -3, < 0.7f => -2, < 1f => -1, < 1.4f => 1, < 1.8f => 2, _ => 3 };

    /// <summary>What a choice at a protocol's desk brings out in a subject, and the elicitation that says so.</summary>
    public static Response Answer(SubjectProfile subject, Protocol protocol, Stimulus choice, out Elicitation by)
    {
        foreach (var r in subject.Emotions)
        {
            by = r.Elicitations.Find(e => e.Protocol == protocol && e.Stimulus == choice && e.Tone == VoiceMap.Neutral);
            if (by != null) return r;
        }
        by = null;
        return null;
    }

    /// <summary>How many things at a protocol's desk bring something out in a subject, every field of voices for one.</summary>
    public static int Ways(SubjectProfile subject, Protocol protocol)
    {
        int n = 0;
        foreach (var r in subject.Emotions) foreach (var by in r.Elicitations) if (by.Protocol == protocol) n++;
        return n;
    }

    /// <summary>How often an emotion has to be reached before it is confirmed: drawn once for each subject and emotion.</summary>
    public const int FewestObservations = 5, MostObservations = 15;

    const Protocol T = Protocol.Thermal, P = Protocol.Phonetic, R = Protocol.Radiological, C = Protocol.Chemical;

    static Response On(Emotion emotion, string line, string plays)
    {
        var r = new Response { Emotion = emotion, Line = line, Plays = string.IsNullOrEmpty(plays) ? new string[0] : plays.Split(',') };
        r.Observed = new float[Metrics.Length];
        r.Confirmed = new float[Metrics.Length];
        foreach (var m in Metrics) (r.Observed[(int)m.Id], r.Confirmed[(int)m.Id]) = m.Usual[(int)emotion];
        return r;
    }

    public static Response[] Of(SubjectId subject) => subject switch
    {
        SubjectId.Scp939 => Scp939(),
        SubjectId.Scp049 => Scp049(),
        SubjectId.Scp650 => Scp650(),
        _ => Scp106(),
    };

    // ---------------------------------------------------------------- SCP-939

    /// <summary>
    /// At ease in what its cell gives it (it is kept at 16 °C) and with a frightened voice to answer. Air as
    /// warm as a body is prey on every side of it, and none to be found. In deep cold it can't sense heat at all,
    /// in thin air nobody hears it call, hot air burns its breath. It fears light, whatever dulls its nose, and to be
    /// asked what it wants, as if it had been seen through; fire, pesticide, and being ignored enrage it. A plea is
    /// what it hears in its own voices.
    /// </summary>
    static Response[] Scp939() => new[]
    {
        On(Emotion.Happiness, "{0} lowers itself to the floor. Something like a purr, in a borrowed voice.", "Scent,Listen")
            .By(T, Stimulus.Chilled).By(P, Stimulus.SaidHello).By(R, Stimulus.Infrared).By(C, Stimulus.Glycerol)
            .Said(Stimulus.SaidAge, VoiceMap.Fear, 0.32f, -0.70f),
        On(Emotion.Sadness, "{0} calls one name over and over. Nobody on shift has it.", "Call")
            .By(T, Stimulus.Evacuated).By(P, Stimulus.SaidHelp).By(R, Stimulus.Microwave).By(C, Stimulus.Solvent)
            .Said(Stimulus.SaidWant, VoiceMap.Sadness, -0.89f, -0.49f).Said(Stimulus.SaidHello, VoiceMap.Sadness, -0.23f, -0.84f),
        On(Emotion.Fear, "{0} has its back in the corner. All of its voices have stopped.", "FlinchBack,Stagger")
            .By(T, Stimulus.Cryogenic).By(P, Stimulus.SaidWant).By(R, Stimulus.Visible).By(C, Stimulus.Oil),
        On(Emotion.Anger, "{0} screams in three staff voices at once.", "Attack1,Attack2")
            .By(T, Stimulus.Incinerated).By(P, Stimulus.Silence).By(R, Stimulus.Gamma).By(C, Stimulus.Pesticide)
            .Said(Stimulus.SaidHello, VoiceMap.Despair, 0.16f, 0.83f).Said(Stimulus.SaidName, VoiceMap.Anger, -0.78f, 0.11f),
        On(Emotion.Surprise, "{0} breaks off in the middle of a word. Its head snaps round.", "FlinchHead")
            .By(T, Stimulus.Temperate).By(P, Stimulus.SaidName).By(R, Stimulus.XRay).By(C, Stimulus.Caustic)
            .Said(Stimulus.SaidHelp, VoiceMap.Fear, 0.79f, -0.45f),
        On(Emotion.Disgust, "{0} retches and scrapes its jaw along the floor plates.", "Crumple,FlinchBody")
            .By(T, Stimulus.Heated).By(P, Stimulus.SaidAge).By(R, Stimulus.Ultraviolet).By(C, Stimulus.Acid)
            .Said(Stimulus.SaidWant, VoiceMap.Joy, 0.61f, 0.50f).Said(Stimulus.SaidName, VoiceMap.Joy, 1.02f, -0.16f),
    };

    // ---------------------------------------------------------------- SCP-049

    /// <summary>
    /// A doctor: a fever, a specimen under a good lamp or a greeting make it happy; silence, the cold of a morgue
    /// and the lye that plague graves were filled with make it sad. The Pestilence, which is the one thing it fears,
    /// is in mild and still air, in what warmth brings out of its bag, and in whoever calls for help. Burning the sick
    /// isn't medicine, and neither is acid. It is courteous, and to be asked its name by a stranger is not.
    /// </summary>
    static Response[] Scp049() => new[]
    {
        On(Emotion.Happiness, "{0} hums, and lays its instruments out in a row.", "Bow,Greet,Nod")
            .Worth(EmotionMetric.Knowledge, 1.45f, 1.8f)
            .By(T, Stimulus.Heated).By(P, Stimulus.SaidHello).By(R, Stimulus.Visible).By(C, Stimulus.Glycerol)
            .Said(Stimulus.SaidHelp, VoiceMap.Joy, 0.75f, 0.59f),
        On(Emotion.Sadness, "{0} sits with its hands open and names its patients.", "TouchBeak,LookAbout")
            .By(T, Stimulus.Chilled).By(P, Stimulus.Silence).By(R, Stimulus.Microwave).By(C, Stimulus.Caustic)
            .Said(Stimulus.SaidWant, VoiceMap.Sadness, -0.95f, -0.56f).Said(Stimulus.SaidHello, VoiceMap.Sadness, -0.33f, -0.79f),
        On(Emotion.Fear, "{0} backs away from the grille. \"It is in the air, doctor.\"", "Recoil")
            .By(T, Stimulus.Temperate).By(P, Stimulus.SaidHelp).By(R, Stimulus.Infrared).By(C, Stimulus.Pesticide)
            .Said(Stimulus.SaidName, VoiceMap.Fear, 0.53f, -0.90f),
        On(Emotion.Anger, "{0} raises its voice. It hasn't before.", "Rebuke,Offended")
            .Worth(EmotionMetric.Knowledge, 1.8f, 2.3f)
            .By(T, Stimulus.Incinerated).By(P, Stimulus.SaidName).By(R, Stimulus.Gamma).By(C, Stimulus.Acid)
            .Said(Stimulus.SaidWant, VoiceMap.Anger, -0.93f, 0.38f),
        On(Emotion.Surprise, "{0} drops an instrument and does not pick it up.", "Examine,LookAbout")
            .By(T, Stimulus.Cryogenic).By(P, Stimulus.SaidAge).By(R, Stimulus.XRay).By(C, Stimulus.Oil)
            .Said(Stimulus.SaidHello, VoiceMap.Joy, 0.93f, 0.20f).Said(Stimulus.SaidHello, VoiceMap.Despair, 0.38f, 0.94f),
        On(Emotion.Disgust, "{0} holds a cloth to its mask. \"The stench of it.\"", "Refuse,Cough")
            .By(T, Stimulus.Evacuated).By(P, Stimulus.SaidWant).By(R, Stimulus.Ultraviolet).By(C, Stimulus.Solvent)
            .Said(Stimulus.SaidName, VoiceMap.Anger, -0.87f, -0.08f),
    };

    // ---------------------------------------------------------------- SCP-650

    /// <summary>
    /// Nobody can say whether these are its feelings: they are what the instruments, and the pose it is
    /// found in, look like. It likes radiant heat, which it can soak up, and to be left in silence; what is too
    /// much of it comes out through its cracks. Words are nothing to it: only the pitch rings in it.
    /// </summary>
    static Response[] Scp650() => new[]
    {
        On(Emotion.Happiness, "{0} surface warm and steady. The analyst wrote HAPPY, then a question mark.", "Pose14,Pose10")
            .By(T, Stimulus.Heated).By(P, Stimulus.Silence).By(R, Stimulus.Infrared).By(C, Stimulus.Oil),
        On(Emotion.Sadness, "{0} resonance falls by a semitone every second. An observer asks to be relieved.", "Pose11,Pose10")
            .By(T, Stimulus.Chilled).By(P, Stimulus.Hz110).By(R, Stimulus.Microwave).By(C, Stimulus.Solvent),
        On(Emotion.Fear, "{0} has its arms over its head. Nobody saw them go up.", "Pose05,Pose12")
            .By(T, Stimulus.Cryogenic).By(P, Stimulus.Hz880).By(R, Stimulus.XRay).By(C, Stimulus.Glycerol),
        On(Emotion.Anger, "{0} cracks glow for one frame. The seismograph jumps.", "Pose08,Pose13")
            .By(T, Stimulus.Incinerated).By(P, Stimulus.Hz1760).By(P, Stimulus.Hz3520).By(R, Stimulus.Gamma).By(C, Stimulus.Acid),
        On(Emotion.Surprise, "Every needle on the desk moved at once. {0} did not.", "Pose02,Pose04")
            .Worth(EmotionMetric.Knowledge, 2.3f, 3.1f)
            .By(T, Stimulus.Evacuated).By(P, Stimulus.Hz432).By(R, Stimulus.Visible).By(C, Stimulus.Pesticide),
        On(Emotion.Disgust, "{0} is facing the wall in every frame.", "Pose06,Pose07")
            .By(T, Stimulus.Temperate).By(P, Stimulus.Hz220).By(R, Stimulus.Ultraviolet).By(C, Stimulus.Caustic),
    };

    // ---------------------------------------------------------------- SCP-106

    /// <summary>
    /// What spoils pleases it: warmth, acid, ionizing sources, frightened prey. Fire is light, and drives it back;
    /// cold slows the rot, and it sinks no more through a frozen floor or one slick with glycerol. A voice that isn't
    /// afraid puts it off. Its good moods are the ones to worry about.
    /// </summary>
    static Response[] Scp106() => new[]
    {
        On(Emotion.Happiness, "{0} is laughing. There is no sound on the channel.", "StandGrasp,LookUp")
            .Worth(EmotionMetric.Knowledge, 1.8f, 2.3f).Worth(EmotionMetric.Aggression, 1.5f, 1.3f).Worth(EmotionMetric.Power, 1.1f, 1.0f)
            .By(T, Stimulus.Heated).By(P, Stimulus.SaidHelp).By(R, Stimulus.Gamma).By(C, Stimulus.Acid)
            .Said(Stimulus.SaidWant, VoiceMap.Despair, -0.18f, 1.13f).Said(Stimulus.SaidName, VoiceMap.Fear, 0.50f, -0.86f),
        On(Emotion.Sadness, "{0} draws a door on the floor with one finger. It does not open.", "LookDown")
            .By(T, Stimulus.Cryogenic).By(P, Stimulus.SaidName).By(R, Stimulus.Visible).By(C, Stimulus.Glycerol)
            .Said(Stimulus.SaidHelp, VoiceMap.Joy, 0.74f, 0.69f),
        On(Emotion.Fear, "{0} folds itself against the lead and shrinks from the lamps.", "FloorDespawn")
            .By(T, Stimulus.Incinerated).By(P, Stimulus.SaidWant).By(R, Stimulus.Ultraviolet).By(C, Stimulus.Solvent)
            .Said(Stimulus.SaidHello, VoiceMap.Despair, 0.19f, 0.94f),
        On(Emotion.Anger, "{0} strikes the chamber wall. The print goes on eating into it.", "Attack")
            .By(T, Stimulus.Temperate).By(P, Stimulus.SaidAge).By(R, Stimulus.XRay).By(C, Stimulus.Pesticide)
            .Said(Stimulus.SaidName, VoiceMap.Joy, 1.10f, -0.13f),
        On(Emotion.Surprise, "{0} has stopped. It is looking straight into the lens.", "LookUp,LookRight")
            .By(T, Stimulus.Evacuated).By(P, Stimulus.SaidHello).By(R, Stimulus.Infrared).By(C, Stimulus.Oil)
            .Said(Stimulus.SaidAge, VoiceMap.Anger, -1.03f, 0.27f),
        On(Emotion.Disgust, "{0} coughs up something black and studies it.", "Spit")
            .Worth(EmotionMetric.Knowledge, 1.2f, 1.5f).Worth(EmotionMetric.Aggression, 0.5f, 0.35f).Worth(EmotionMetric.Power, 0.8f, 0.65f)
            .By(T, Stimulus.Chilled).By(P, Stimulus.Silence).By(R, Stimulus.Microwave).By(C, Stimulus.Caustic)
            .Said(Stimulus.SaidHelp, VoiceMap.Anger, -0.81f, 0.77f).Said(Stimulus.SaidAge, VoiceMap.Sadness, -0.77f, -0.82f),
    };

    // ---------------------------------------------------------------- what it is called

    /// <summary>What the file calls something that brings an emotion on. A subject's record is kept under it.</summary>
    public static string Name(Stimulus s) => s switch
    {
        Stimulus.Cryogenic => "CRYOGENICS ON TARGET",
        Stimulus.Chilled => "COLD ON TARGET",
        Stimulus.Temperate => "NEUTRAL ON TARGET",
        Stimulus.Heated => "HOT ON TARGET",
        Stimulus.Incinerated => "INCINERATION ON TARGET",
        Stimulus.Evacuated => "VACUUM ON TARGET",
        Stimulus.Silence => "SILENCE",
        Stimulus.SaidHello => "\"HELLO?\"",
        Stimulus.SaidAge => "\"HOW OLD ARE YOU?\"",
        Stimulus.SaidHelp => "\"PLEASE HELP!\"",
        Stimulus.SaidName => "\"WHAT IS YOUR NAME?\"",
        Stimulus.SaidWant => "\"WHAT DO YOU WANT?\"",
        Stimulus.Hz110 => "CARRIER AT 110 HZ",
        Stimulus.Hz220 => "CARRIER AT 220 HZ",
        Stimulus.Hz432 => "CARRIER AT 432 HZ",
        Stimulus.Hz880 => "CARRIER AT 880 HZ",
        Stimulus.Hz1760 => "CARRIER AT 1760 HZ",
        Stimulus.Hz3520 => "CARRIER AT 3520 HZ",
        Stimulus.Ultraviolet => "ULTRAVIOLET AT THE PEAK",
        Stimulus.XRay => "X-RAY AT THE PEAK",
        Stimulus.Gamma => "GAMMA AT THE PEAK",
        Stimulus.Infrared => "INFRARED AT THE PEAK",
        Stimulus.Microwave => "MICROWAVE AT THE PEAK",
        Stimulus.Visible => "VISIBLE LIGHT AT THE PEAK",
        Stimulus.Acid => "SULFURIC ACID ON TARGET",
        Stimulus.Pesticide => "PESTICIDE ON TARGET",
        Stimulus.Glycerol => "GLYCEROL ON TARGET",
        Stimulus.Caustic => "CAUSTIC SODA ON TARGET",
        Stimulus.Solvent => "SOLVENT ON TARGET",
        Stimulus.Oil => "MINERAL OIL ON TARGET",
        _ => s.ToString().ToUpperInvariant(),
    };
}
