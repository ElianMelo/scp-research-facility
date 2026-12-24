using static Element;

/// <summary>
/// The six emotions, what they multiply, and what brings each of them on in each subject. The
/// combinations are the game's own, drawn from each file (CLAUDE.md, "Emotions and the SCP file"):
/// the same chamber can please one subject and disgust another. Every emotion of every subject can
/// be reached in every chamber, a few of them with the first controls of its desk.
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
            Usual = new[] { (1.0f, 1.15f), (0.9f, 1.05f), (1.3f, 1.6f), (1.2f, 1.5f), (1.5f, 2.0f), (1.1f, 1.35f) },
        },
        new MetricInfo
        {
            Id = EmotionMetric.Aggression, Name = "AGGRESSION", Good = -1,
            Usual = new[] { (0.6f, 0.4f), (0.8f, 0.7f), (1.2f, 1.05f), (1.8f, 1.5f), (1.3f, 1.15f), (1.1f, 0.95f) },
        },
        new MetricInfo
        {
            Id = EmotionMetric.Power, Name = "POWER USE", Good = -1,
            Usual = new[] { (0.8f, 0.6f), (0.6f, 0.4f), (1.4f, 1.2f), (1.2f, 1.1f), (1.6f, 1.35f), (1.0f, 0.85f) },
        },
    };

    public static string Name(Emotion e) => e.ToString().ToUpperInvariant();

    /// <summary>A multiplier as it is written down: 1.5, 1.15.</summary>
    public static string Figure(float value) => value.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);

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
    /// At ease in what its cell gives it (cold, wet, thin air) and with a full stomach or a frightened
    /// voice to answer; it fears light and shrill sound, and air that carries its breath away. Heat it
    /// can't get out of, and being ignored, enrage it.
    /// </summary>
    static Response[] Scp939() => new[]
    {
        On(Emotion.Happiness, "{0} lowers itself to the floor. Something like a purr, in a borrowed voice.", "Scent,Listen")
            .By(T, Is(Stimulus.Damp, 0.4f), Is(Stimulus.Vacuum, 0.2f), Unless(Stimulus.Heat, 0.15f))
            .By(P, Is(Stimulus.Fear), Is(Stimulus.Contact))
            .By(R, Is(Stimulus.Heat, 0.15f), Is(Stimulus.Absorbed, 0.12f))
            .By(C, Is(Stimulus.Fluid, 0.2f), Without(Stimulus.Toxic, 0.1f), Unless(Stimulus.Fluid, 0.5f)),
        On(Emotion.Sadness, "{0} calls one name over and over. Nobody on shift has it.", "Call")
            .By(T, Is(Stimulus.Cold, 0.2f), Without(Stimulus.Strain, 0.1f), Unless(Stimulus.Cold, 0.55f))
            .By(P, Is(Stimulus.Sorrow), Is(Stimulus.Plea))
            .By(R, Is(Stimulus.Heat, 0.15f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Fluid, 0.5f)),
        On(Emotion.Fear, "{0} has its back in the corner. All of its voices have stopped.", "FlinchBack,Stagger")
            .By(T, Is(Stimulus.Vacuum, 0.5f), Is(Stimulus.Dry, 0.4f))
            .By(P, Is(Stimulus.Shrill), Without(Stimulus.Contact, 0.5f), Unless(Stimulus.Hostile))
            .By(R, Is(Stimulus.Glare, 0.3f), Without(Stimulus.Absorbed, 0.05f))
            .By(R, Is(Stimulus.Flash), Is(Stimulus.Glare, 0.2f))
            .By(C, Is(Stimulus.Corrosive, 0.25f), Is(Stimulus.Airflow)),
        On(Emotion.Anger, "{0} screams in three staff voices at once.", "Attack1,Attack2")
            .By(T, Is(Stimulus.Heat, 0.25f), Is(Stimulus.Strain, 0.2f))
            .By(P, Is(Stimulus.Silence, 0.2f))
            .By(P, Is(Stimulus.Hostile), Without(Stimulus.Contact, 0.5f))
            .By(R, Is(Stimulus.Ionizing, 0.15f), Is(Stimulus.Dose, 0.08f))
            .By(C, Is(Stimulus.Irritant, 0.2f), Without(Stimulus.Airflow, 0.5f)),
        On(Emotion.Surprise, "{0} breaks off in the middle of a word. Its head snaps round.", "FlinchHead")
            .By(T, Sudden(Stimulus.Heat, 0.15f))
            .By(T, Eased(Stimulus.Cold, 0.12f), Is(Stimulus.Heat, 0.05f))
            .By(P, Is(Stimulus.Question), Is(Stimulus.Contact, 0.95f))
            .By(R, Sudden(Stimulus.Glare, 0.2f), Eased(Stimulus.Heat, 0.15f))
            .By(C, Is(Stimulus.Purge), Eased(Stimulus.Mist, 0.15f)),
        On(Emotion.Disgust, "{0} retches and scrapes its jaw along the floor plates.", "Crumple,FlinchBody")
            .By(T, Is(Stimulus.Heat, 0.3f), Is(Stimulus.Dry, 0.4f), Unless(Stimulus.Strain, 0.2f))
            .By(P, Is(Stimulus.Joy), Without(Stimulus.Contact, 0.5f), Unless(Stimulus.Shrill))
            .By(R, Is(Stimulus.Glare, 0.2f), Is(Stimulus.Absorbed, 0.12f))
            .By(C, Is(Stimulus.Corrosive, 0.25f), Without(Stimulus.Airflow, 0.5f)),
    };

    // ---------------------------------------------------------------- SCP-049

    /// <summary>
    /// A doctor: a fever, a specimen under a good lamp or a listener who understands make it happy;
    /// silence and the dark with its dead cold round it make it sad. Foul air is the Pestilence, which is
    /// the one thing it fears. It is courteous, so a rude question angers it more than a loud one.
    /// </summary>
    static Response[] Scp049() => new[]
    {
        On(Emotion.Happiness, "{0} hums, and lays its instruments out in a row.", "Bow,Greet,Nod")
            .Worth(EmotionMetric.Knowledge, 1.2f, 1.5f)
            .By(T, Is(Stimulus.Heat, 0.2f), Is(Stimulus.Damp, 0.4f), Unless(Stimulus.Strain, 0.2f))
            .By(P, Is(Stimulus.Contact), Without(Stimulus.Hostile, 0.5f), Unless(Stimulus.Shrill))
            .By(R, Is(Stimulus.Glare, 0.3f), Is(Stimulus.Absorbed, 0.12f))
            .By(C, Is(Stimulus.Fluid, 0.2f), Without(Stimulus.Toxic, 0.1f), Unless(Stimulus.Fluid, 0.5f)),
        On(Emotion.Sadness, "{0} sits with its hands open and names its patients.", "TouchBeak,LookAbout")
            .By(T, Is(Stimulus.Cold, 0.2f), Is(Stimulus.Dark))
            .By(T, Is(Stimulus.Cold, 0.2f), Without(Stimulus.Strain, 0.1f))
            .By(P, Is(Stimulus.Silence, 0.2f))
            .By(R, Is(Stimulus.Heat, 0.15f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Fluid, 0.2f), Is(Stimulus.Toxic, 0.12f)),
        On(Emotion.Fear, "{0} backs away from the grille. \"It is in the air, doctor.\"", "Recoil")
            .By(T, Is(Stimulus.Damp, 0.4f), Is(Stimulus.Dark), Unless(Stimulus.Cold, 0.2f))
            .By(P, Is(Stimulus.Shrill), Is(Stimulus.Fear))
            .By(R, Is(Stimulus.Ionizing, 0.15f), Is(Stimulus.Dose, 0.08f))
            .By(C, Is(Stimulus.Toxic, 0.4f), Without(Stimulus.Airflow, 0.5f), Unless(Stimulus.Fluid, 0.2f)),
        On(Emotion.Anger, "{0} raises its voice. It hasn't before.", "Rebuke,Offended")
            .Worth(EmotionMetric.Knowledge, 1.0f, 1.2f)
            .By(T, Is(Stimulus.Heat, 0.25f), Is(Stimulus.Strain, 0.2f))
            .By(P, Is(Stimulus.Hostile), Is(Stimulus.Question))
            .By(R, Is(Stimulus.Flash), Is(Stimulus.Glare, 0.2f))
            .By(R, Is(Stimulus.Glare, 0.3f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Corrosive, 0.25f), Without(Stimulus.Airflow, 0.5f), Unless(Stimulus.Toxic, 0.4f)),
        On(Emotion.Surprise, "{0} drops an instrument and does not pick it up.", "Examine,LookAbout")
            .By(T, Eased(Stimulus.Dark, 0.5f), Is(Stimulus.Cold, 0.1f))
            .By(T, Sudden(Stimulus.Cold, 0.15f))
            .By(P, Is(Stimulus.Joy), Is(Stimulus.Plea))
            .By(R, Sudden(Stimulus.Heat, 0.15f), Eased(Stimulus.Glare, 0.15f))
            .By(C, Is(Stimulus.Purge), Eased(Stimulus.Mist, 0.15f)),
        On(Emotion.Disgust, "{0} holds a cloth to its mask. \"The stench of it.\"", "Refuse,Cough")
            .By(T, Is(Stimulus.Vacuum, 0.4f), Is(Stimulus.Damp, 0.4f))
            .By(P, Is(Stimulus.Question), Without(Stimulus.Contact, 0.5f), Unless(Stimulus.Hostile), Unless(Stimulus.Fear))
            .By(R, Is(Stimulus.Heat, 0.15f), Is(Stimulus.Absorbed, 0.12f))
            .By(C, Is(Stimulus.Irritant, 0.2f), Without(Stimulus.Toxic, 0.4f))
            .By(C, Is(Stimulus.Fluid, 0.5f)),
    };

    // ---------------------------------------------------------------- SCP-650

    /// <summary>
    /// Nobody can say whether these are its feelings: they are what the instruments, and the pose it is
    /// found in, look like. It likes what it can soak up, and not being watched.
    /// </summary>
    static Response[] Scp650() => new[]
    {
        On(Emotion.Happiness, "{0} surface warm and steady. The analyst wrote HAPPY, then a question mark.", "Pose14,Pose10")
            .By(T, Is(Stimulus.Heat, 0.3f), Without(Stimulus.Strain, 0.1f), Unless(Stimulus.Dark))
            .By(P, Is(Stimulus.Silence, 0.2f))
            .By(R, Is(Stimulus.Absorbed, 0.12f), Without(Stimulus.Ionizing, 0.1f))
            .By(C, Is(Stimulus.Fog, 0.3f), Without(Stimulus.Airflow, 0.5f)),
        On(Emotion.Sadness, "{0} resonance falls by a semitone every second. An observer asks to be relieved.", "Pose11,Pose10")
            .By(T, Is(Stimulus.Cold, 0.2f), Without(Stimulus.Strain, 0.1f))
            .By(P, Is(Stimulus.Sorrow), Is(Stimulus.Contact))
            .By(R, Is(Stimulus.Glare, 0.2f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Fluid, 0.2f), Without(Stimulus.Fog, 0.2f), Unless(Stimulus.Fluid, 0.5f)),
        On(Emotion.Fear, "{0} has its arms over its head. Nobody saw them go up.", "Pose05,Pose12")
            .By(T, Is(Stimulus.Vacuum, 0.4f), Is(Stimulus.Cold, 0.2f))
            .By(P, Is(Stimulus.Hostile), Is(Stimulus.Contact))
            .By(R, Is(Stimulus.Ionizing, 0.15f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Eased(Stimulus.Mist, 0.15f), Is(Stimulus.Airflow), Unless(Stimulus.Purge)),
        On(Emotion.Anger, "{0} cracks glow for one frame. The seismograph jumps.", "Pose08,Pose13")
            .By(T, Is(Stimulus.Cold, 0.2f), Is(Stimulus.Strain, 0.2f))
            .By(P, Is(Stimulus.Shrill), Without(Stimulus.Contact, 0.5f))
            .By(R, Eased(Stimulus.Absorbed, 0.1f), Without(Stimulus.Absorbed, 0.08f))
            .By(C, Is(Stimulus.Corrosive, 0.25f), Without(Stimulus.Fog, 0.2f)),
        On(Emotion.Surprise, "Every needle on the desk moved at once. {0} did not.", "Pose02,Pose04")
            .Worth(EmotionMetric.Knowledge, 1.7f, 2.3f)
            .By(T, Sudden(Stimulus.Dark, 0.5f), Is(Stimulus.Heat, 0.1f))
            .By(T, Sudden(Stimulus.Heat, 0.15f))
            .By(P, Is(Stimulus.Contact, 0.95f), Without(Stimulus.Shrill, 0.5f), Unless(Stimulus.Hostile), Unless(Stimulus.Sorrow))
            .By(R, Is(Stimulus.Flash), Is(Stimulus.Surge, 0.4f), Is(Stimulus.Absorbed, 0.1f))
            .By(R, Sudden(Stimulus.Glare, 0.2f), Eased(Stimulus.Heat, 0.15f))
            .By(C, Is(Stimulus.Purge), Eased(Stimulus.Mist, 0.15f)),
        On(Emotion.Disgust, "{0} is facing the wall in every frame.", "Pose06,Pose07")
            .By(T, Is(Stimulus.Vacuum, 0.4f), Is(Stimulus.Dry, 0.4f), Unless(Stimulus.Cold, 0.2f))
            .By(P, Is(Stimulus.Question), Without(Stimulus.Contact, 0.95f), Unless(Stimulus.Sorrow), Unless(Stimulus.Hostile), Unless(Stimulus.Shrill))
            .By(R, Is(Stimulus.Heat, 0.15f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Fluid, 0.5f), Without(Stimulus.Fog, 0.2f)),
    };

    // ---------------------------------------------------------------- SCP-106

    /// <summary>
    /// What spoils pleases it: warm darkness, acid, frightened prey. Light, a fresh wind and a voice that
    /// isn't afraid put it off. Its good moods are the ones to worry about.
    /// </summary>
    static Response[] Scp106() => new[]
    {
        On(Emotion.Happiness, "{0} is laughing. There is no sound on the channel.", "StandGrasp,LookUp")
            .Worth(EmotionMetric.Knowledge, 1.4f, 1.75f).Worth(EmotionMetric.Aggression, 1.5f, 1.3f).Worth(EmotionMetric.Power, 1.1f, 1.0f)
            .By(T, Is(Stimulus.Dark), Is(Stimulus.Heat, 0.2f))
            .By(P, Is(Stimulus.Plea), Is(Stimulus.Fear))
            .By(R, Is(Stimulus.Heat, 0.15f), Is(Stimulus.Absorbed, 0.12f))
            .By(R, Is(Stimulus.Ionizing, 0.15f), Is(Stimulus.Absorbed, 0.12f), Unless(Stimulus.Dose, 0.08f))
            .By(C, Is(Stimulus.Corrosive, 0.25f), Without(Stimulus.Airflow, 0.5f)),
        On(Emotion.Sadness, "{0} draws a door on the floor with one finger. It does not open.", "LookDown")
            .By(T, Is(Stimulus.Cold, 0.55f), Without(Stimulus.Dark, 0.5f))
            .By(P, Is(Stimulus.Sorrow), Is(Stimulus.Question))
            .By(R, Is(Stimulus.Glare, 0.3f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Fluid, 0.2f), Without(Stimulus.Toxic, 0.1f), Unless(Stimulus.Fluid, 0.5f)),
        On(Emotion.Fear, "{0} folds itself against the lead and shrinks from the lamps.", "FloorDespawn")
            .By(T, Eased(Stimulus.Dark, 0.5f), Is(Stimulus.Damp, 0.3f))
            .By(P, Is(Stimulus.Shrill), Is(Stimulus.Hostile))
            .By(R, Is(Stimulus.Flash), Is(Stimulus.Glare, 0.2f))
            .By(R, Sudden(Stimulus.Glare, 0.2f), Eased(Stimulus.Heat, 0.15f))
            .By(C, Is(Stimulus.Irritant, 0.2f), Is(Stimulus.Airflow)),
        On(Emotion.Anger, "{0} strikes the chamber wall. The print goes on eating into it.", "Attack")
            .By(T, Is(Stimulus.Heat, 0.25f), Is(Stimulus.Strain, 0.2f))
            .By(P, Is(Stimulus.Joy), Without(Stimulus.Contact, 0.5f))
            .By(R, Is(Stimulus.Ionizing, 0.15f), Is(Stimulus.Dose, 0.08f))
            .By(C, Is(Stimulus.Irritant, 0.2f), Without(Stimulus.Airflow, 0.5f)),
        On(Emotion.Surprise, "{0} has stopped. It is looking straight into the lens.", "LookUp,LookRight")
            .By(T, Sudden(Stimulus.Cold, 0.15f))
            .By(P, Is(Stimulus.Contact, 0.95f), Without(Stimulus.Question, 0.5f), Unless(Stimulus.Plea))
            .By(R, Sudden(Stimulus.Heat, 0.15f), Eased(Stimulus.Glare, 0.15f))
            .By(C, Is(Stimulus.Fluid, 0.5f)),
        On(Emotion.Disgust, "{0} coughs up something black and studies it.", "Spit")
            .By(T, Is(Stimulus.Cold, 0.2f), Without(Stimulus.Strain, 0.1f), Unless(Stimulus.Cold, 0.55f))
            .By(P, Is(Stimulus.Silence, 0.2f))
            .By(R, Is(Stimulus.Heat, 0.15f), Without(Stimulus.Absorbed, 0.05f))
            .By(C, Is(Stimulus.Fluid, 0.2f), Is(Stimulus.Toxic, 0.12f), Unless(Stimulus.Fluid, 0.5f))
            .By(C, Is(Stimulus.Purge), Eased(Stimulus.Mist, 0.15f)),
    };

    // ---------------------------------------------------------------- what an element is called

    /// <summary>What the file calls an element of a combination.</summary>
    public static string Name(Element e)
    {
        bool strong = e.Level >= (e.Stimulus == Stimulus.Contact ? 0.9f : 0.5f);
        switch (e.Kind)
        {
            case ElementKind.Sudden:
                return e.Stimulus switch
                {
                    Stimulus.Dark => "LIGHTS CUT",
                    Stimulus.Heat => "SUDDEN HEAT",
                    Stimulus.Cold => "SUDDEN COLD",
                    Stimulus.Glare => "SUDDEN LIGHT",
                    _ => "SUDDEN " + Plain(e.Stimulus, false),
                };
            case ElementKind.Eased:
                return e.Stimulus switch
                {
                    Stimulus.Dark => "LIGHTS BACK ON",
                    Stimulus.Heat => "HEAT CUT OFF",
                    Stimulus.Cold => "COLD LIFTED",
                    Stimulus.Glare => "LIGHT CUT OFF",
                    Stimulus.Absorbed => "ABSORPTION LOST",
                    Stimulus.Mist => "AIR CLEARING",
                    _ => Plain(e.Stimulus, false) + " EASED",
                };
            case ElementKind.Without:
                return e.Stimulus switch
                {
                    Stimulus.Strain => "HELD STEADY",
                    Stimulus.Airflow => "STILL AIR",
                    Stimulus.Dark => "LIGHTS ON",
                    Stimulus.Toxic => e.Level > 0.2f ? "TOLERABLE TOXICITY" : "CLEAN AIR",
                    Stimulus.Contact => e.Level >= 0.9f ? "INEXACT MATCH" : "NO MATCH",
                    Stimulus.Absorbed => "NOTHING ABSORBED",
                    Stimulus.Ionizing => "NO IONIZING SOURCE",
                    Stimulus.Hostile => "CIVIL TONE",
                    Stimulus.Shrill => "LOW CARRIER",
                    Stimulus.Question => "NOT A QUESTION",
                    _ => "NO " + Plain(e.Stimulus, false),
                };
            default:
                return Plain(e.Stimulus, strong);
        }
    }

    static string Plain(Stimulus s, bool strong) => s switch
    {
        Stimulus.Heat => "HEAT",
        Stimulus.Cold => strong ? "DEEP COLD" : "COLD",
        Stimulus.Vacuum => "LOW PRESSURE",
        Stimulus.Dry => "DRY AIR",
        Stimulus.Damp => "HUMID AIR",
        Stimulus.Airflow => "MOVING AIR",
        Stimulus.Dark => "DARKNESS",
        Stimulus.Strain => "OUT OF RANGE",
        Stimulus.Glare => "LIGHT",
        Stimulus.Ionizing => "IONIZING SOURCE",
        Stimulus.Dose => "DOSE",
        Stimulus.Absorbed => "ABSORPTION",
        Stimulus.Mist => "VAPOUR",
        Stimulus.Fog => "FOG",
        Stimulus.Corrosive => "CORROSIVE",
        Stimulus.Irritant => "PESTICIDE",
        Stimulus.Fluid => strong ? "OIL OR GLYCEROL, DENSE" : "OIL OR GLYCEROL",
        Stimulus.Toxic => strong ? "HIGH TOXICITY" : "TOXICITY",
        Stimulus.Silence => "SILENCE",
        Stimulus.Voice => "A VOICE",
        Stimulus.Question => "PERSONAL QUESTION",
        Stimulus.Plea => "PLEA FOR HELP",
        Stimulus.Hostile => "HOSTILE TONE",
        Stimulus.Fear => "FRIGHTENED TONE",
        Stimulus.Shrill => "SHRILL CARRIER",
        Stimulus.Contact => strong ? "EXACT MATCH" : "CLOSE MATCH",
        Stimulus.Flash => "BURST",
        Stimulus.Surge => "BURST ABSORBED",
        Stimulus.Purge => "PURGE",
        Stimulus.Joy => "JOYFUL TONE",
        Stimulus.Sorrow => "SORROWFUL TONE",
        _ => s.ToString().ToUpperInvariant(),
    };
}
