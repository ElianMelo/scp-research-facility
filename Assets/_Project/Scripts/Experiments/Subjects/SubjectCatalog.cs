using System.Collections.Generic;
using UnityEngine;

/// <summary>The subjects on the facility's books, in the order the research grid clears them.</summary>
public enum SubjectId { Scp939, Scp049, Scp650, Scp106 }

/// <summary>The test protocols, one per chamber, in the order the research grid clears them.</summary>
public enum Protocol { Thermal, Phonetic, Radiological, Chemical }

/// <summary>
/// What a chamber does to whichever subject is in it, in terms each subject's file can answer. The
/// room senses the continuous ones every frame (ExperimentController.Sense, 0 to 1) and fires the
/// one-offs as they happen (ExperimentController.Jolt, 1 for a full event). The subject's profile
/// says how much each agitates it and which of its interferences each one provokes.
/// </summary>
public enum Stimulus
{
    // Thermal chamber. Heat also comes from the radiological infrared and microwave emitters.
    Heat, Cold, Vacuum, Dry, Damp, Airflow, Dark,
    /// <summary>A chamber the operator can't hold steady (thermal: out of the profile's band).</summary>
    Strain,
    // Radiological chamber.
    Glare, Ionizing, Dose, Absorbed,
    // Chemical chamber.
    Mist, Fog, Corrosive, Irritant, Fluid, Toxic,
    /// <summary>Phonetic: a session running with nothing said on the link for a while.</summary>
    Silence,
    // One-off events.
    Voice, Question, Plea, Hostile, Fear, Shrill, Contact, Flash, Surge, Purge,
    // What the operator has chosen at the desk, and how well it is held. Nothing answers these but the subject's emotions,
    // each of which has one of them in every protocol (EmotionCatalog). In the order of the controls.
    /// <summary>Thermal: how near the chamber is to its target in each of the profiles.</summary>
    Cryogenic, Chilled, Temperate, Heated, Incinerated, Evacuated,
    /// <summary>Phonetic: the phrase that the subject still has in its ear.</summary>
    SaidHello, SaidAge, SaidHelp, SaidName, SaidWant,
    /// <summary>Phonetic, for a subject that hears only the pitch: the carrier it still has in its ear.</summary>
    Hz110, Hz220, Hz432, Hz880, Hz1760, Hz3520,
    /// <summary>Radiological: how near the tuning is to where the subject takes each emission in.</summary>
    Ultraviolet, XRay, Gamma, Infrared, Microwave, Visible,
    /// <summary>Chemical: how near the vapour of each agent is to the density that the subject answers to.</summary>
    Acid, Pesticide, Glycerol, Caustic, Solvent, Oil,
}

/// <summary>A chamber and the protocol run in it.</summary>
public sealed class ProtocolInfo
{
    public Protocol Id;
    /// <summary>What the terminal and the run report call it ("THERMAL CONDITIONING").</summary>
    public string Name;
    /// <summary>A short name for lists and the cross-test record ("THERMAL").</summary>
    public string Short;
    public string Scene;
    public string Cam;
    public string Chamber;
    /// <summary>Session numbers start with it ("#T-1234").</summary>
    public string Prefix;
    /// <summary>The research-grid node that clears it, with its partner subject; empty for the first.</summary>
    public string Clearance;
    /// <summary>The subject cleared with it.</summary>
    public SubjectId Partner;
    /// <summary>Knowledge a second that comes in by itself while it runs, before any research: the later protocols are worth more.</summary>
    public float Worth = 1f;
    public string Summary;
}

/// <summary>
/// How a subject carries itself at one level of agitation (SubjectMotion): the clips it stands and
/// walks in, how fast, and what it does with itself when nothing provokes it.
/// </summary>
public sealed class Manner
{
    /// <summary>Animator states it stands in (one picked each time it stops) and the one it walks in.</summary>
    public string[] Stands;
    public string Walks;
    /// <summary>Metres a second, and degrees a second it turns by.</summary>
    public float Speed, Turn;
    /// <summary>What it does now and then while it stands, and about how many seconds apart.</summary>
    public string[] Habits;
    public float HabitEvery;
}

/// <summary>What a subject does with its body when the experiment does something to it.</summary>
public sealed class Reaction
{
    public Stimulus Stimulus;
    /// <summary>The level (or the size of the one-off) from which it shows.</summary>
    public float From;
    /// <summary>It lasts as long as the stimulus does; otherwise it answers a one-off.</summary>
    public bool Held;
    /// <summary>Animator states, one picked each time.</summary>
    public string[] Plays;
    /// <summary>The higher wins when several happen at once.</summary>
    public int Priority;
    /// <summary>Seconds before it answers (it listens to a phrase before it replies).</summary>
    public float Delay;
}

/// <summary>
/// One subject: its file, its three interferences, how it reacts to every stimulus any chamber can
/// put it through, and its tastes in the protocols that look for a particular response (the phrase
/// it answers, the wavelength it absorbs, what it does in each agent). Everything here comes from
/// its file on the SCP wiki (see CLAUDE.md, "SCP lore"). Where the file says nothing about a
/// protocol, the reaction is the game's own: CLAUDE.md lists those as game additions.
/// </summary>
public sealed class SubjectProfile
{
    public SubjectId Id;
    public string Code;
    public string Designation;
    public string Nickname;
    public string ObjectClass;
    /// <summary>The research-grid node that clears it, with its partner protocol; empty for the first.</summary>
    public string Clearance;
    /// <summary>The protocol cleared with it, whose chamber it was first contained in.</summary>
    public Protocol Partner;
    public SubjectMotion.Style Motion;
    public string File;
    /// <summary>The three ways it reaches into the control room.</summary>
    public Anomaly[] Interferences;
    /// <summary>Logged as agitation passes 50 % and 80 %; {0} is its designation.</summary>
    public string AgitatedLine, HostileLine;
    /// <summary>Logged as it spoils one of the desk's controls (ControlFaults); {0} is the control.</summary>
    public string[] FaultLines = new string[0];

    /// <summary>Agitation per second at a full continuous level, or per full one-off, for each stimulus.</summary>
    public readonly float[] Agitation = new float[SubjectCatalog.StimulusCount];
    /// <summary>Provocation towards an interference: per second at a full level, or per full one-off.</summary>
    public readonly List<(Anomaly anomaly, Stimulus stimulus, float weight)> Provocations = new List<(Anomaly, Stimulus, float)>();
    /// <summary>What the file says to expect of it in each protocol's chamber, shown once a session is on file.</summary>
    public string[] Notes = new string[SubjectCatalog.ProtocolCount];

    // Phonetic: which transmission it answers each trial, and how it weighs the parts.
    public float[] PhraseOdds = { 1, 1, 1, 1, 1 };
    public float[] EmotionOdds = { 1, 1, 1, 1, 1, 1 };
    /// <summary>Words are nothing to it: the carrier brings its emotions out, not the phrase.</summary>
    public bool HearsPitch;
    /// <summary>The highest carrier it ever wants (index into the dial).</summary>
    public int MaxCarrier = 3;
    /// <summary>How much of the match the phrase, the inflection and the carrier make up.</summary>
    public Vector3 MatchWeights = new Vector3(0.5f, 0.3f, 0.2f);
    /// <summary>
    /// Its answers, by how close the transmission came: 0 curt (a hostile tone), 1 what it says to a
    /// hostile tone, 2 a weak match, 3 a close one, 4 the one it wanted. {0} its designation, {1} the phrase.
    /// </summary>
    public string[] Replies;

    // Radiological: the emissions it can take in, and how much of the beam at most.
    public int[] Resonances;
    public float AbsorptionCap = 1f;

    // Chemical: what it does in each agent (RadiologicalExperiment.Emissions order for the emitters,
    // ChemicalExperiment.AgentNames for these).
    public string[] AgentResponses;

    // How it moves (SubjectMotion): by agitation, calm to hostile, and by what is done to it.
    public readonly Manner[] Manners = new Manner[4];
    public readonly List<Reaction> Reactions = new List<Reaction>();
    /// <summary>How much each stimulus hurries it (or, below zero, slows it) at a full level.</summary>
    public readonly float[] Pace = new float[SubjectCatalog.StimulusCount];
    /// <summary>How much each stimulus draws it to the camera, or drives it away from it.</summary>
    public readonly float[] Draw = new float[SubjectCatalog.StimulusCount];
    /// <summary>What it does in the chamber while one of its interferences lasts.</summary>
    public readonly Dictionary<Anomaly, string[]> Meanwhile = new Dictionary<Anomaly, string[]>();
    /// <summary>What it can be brought to feel, by Emotion: what brings each on, and what that does to the run (EmotionCatalog).</summary>
    public Response[] Emotions = new Response[0];
    /// <summary>How hard the cold shakes it.</summary>
    public float Shivers;
    /// <summary>How brightly its own lamps have to light it to be made out on the feed (SubjectLamp): 650 is black.</summary>
    public float Lamp = 1f;

    static string[] States(string list) => string.IsNullOrEmpty(list) ? new string[0] : list.Split(',');

    /// <summary>How it carries itself at one level of agitation (0 calm, 1 alert, 2 agitated, 3 hostile).</summary>
    public SubjectProfile Carries(int level, string stands, string walks, float speed, float turn, string habits, float every)
    {
        Manners[level] = new Manner { Stands = States(stands), Walks = walks, Speed = speed, Turn = turn, Habits = States(habits), HabitEvery = every };
        return this;
    }

    /// <summary>What it does when a one-off hits it.</summary>
    public SubjectProfile Answers(Stimulus stimulus, string plays, int priority, float delay = 0f, float from = 0.5f)
    {
        Reactions.Add(new Reaction { Stimulus = stimulus, From = from, Plays = States(plays), Priority = priority, Delay = delay });
        return this;
    }

    /// <summary>What it does for as long as a stimulus stays above a level.</summary>
    public SubjectProfile Endures(Stimulus stimulus, float from, string plays)
    {
        Reactions.Add(new Reaction { Stimulus = stimulus, From = from, Held = true, Plays = States(plays) });
        return this;
    }

    public SubjectProfile Hurries(Stimulus stimulus, float weight)
    {
        Pace[(int)stimulus] = weight;
        return this;
    }

    public SubjectProfile Drawn(Stimulus stimulus, float weight)
    {
        Draw[(int)stimulus] = weight;
        return this;
    }

    public SubjectProfile During(Anomaly anomaly, string plays)
    {
        Meanwhile[anomaly] = States(plays);
        return this;
    }

    public SubjectProfile Feels(Stimulus stimulus, float weight)
    {
        Agitation[(int)stimulus] = weight;
        return this;
    }

    public SubjectProfile Provokes(Anomaly anomaly, Stimulus stimulus, float weight)
    {
        Provocations.Add((anomaly, stimulus, weight));
        return this;
    }
}

/// <summary>
/// The subjects and protocols, and which go together. Any subject can be put through any protocol
/// whose chamber is cleared: the research grid clears a subject and a protocol together (its
/// keystones), and the scheduler pairs them as the operator likes.
/// </summary>
public static class SubjectCatalog
{
    public static readonly int StimulusCount = System.Enum.GetValues(typeof(Stimulus)).Length;
    public const int SubjectCount = 4;
    public const int ProtocolCount = 4;

    static ProtocolInfo[] protocols;
    static SubjectProfile[] subjects;

    public static IReadOnlyList<ProtocolInfo> Protocols { get { Build(); return protocols; } }
    public static IReadOnlyList<SubjectProfile> Subjects { get { Build(); return subjects; } }

    public static ProtocolInfo Of(Protocol p) { Build(); return protocols[(int)p]; }
    public static SubjectProfile Of(SubjectId s) { Build(); return subjects[(int)s]; }

    public static bool Cleared(Protocol p) => ResearchProgress.Has(Of(p).Clearance);
    public static bool Cleared(SubjectId s) => ResearchProgress.Has(Of(s).Clearance);

    static void Build()
    {
        if (protocols != null) return;

        protocols = new[]
        {
            new ProtocolInfo
            {
                Id = Protocol.Thermal, Name = "THERMAL CONDITIONING", Short = "THERMAL", Scene = "Experiment_939_Thermal",
                Cam = "CAM 02", Chamber = "THERMAL EXPERIMENT CHAMBER", Prefix = "T", Clearance = "", Partner = SubjectId.Scp939, Worth = 1f,
                Summary = "Hold a target temperature that never stays, from cryogenics to incineration. Each profile brings out another emotion of the subject: some pay, others calm it.",
            },
            new ProtocolInfo
            {
                Id = Protocol.Phonetic, Name = "PHONETIC RESPONSE", Short = "PHONETIC", Scene = "Experiment_049_Phonetic",
                Cam = "CAM 04", Chamber = "PHONETIC TEST CHAMBER", Prefix = "PH", Clearance = "k_049", Partner = SubjectId.Scp049, Worth = 3.2f,
                Summary = "Broadcast phrases and mix the tone they are said in. Phrase and tone together, and silence too, bring out an emotion of the subject: some pay, others calm it.",
            },
            new ProtocolInfo
            {
                Id = Protocol.Radiological, Name = "RADIOLOGICAL EXPOSURE", Short = "RADIO", Scene = "Experiment_650_Radiological",
                Cam = "CAM 06", Chamber = "RADIATION CHAMBER", Prefix = "RAD", Clearance = "k_650", Partner = SubjectId.Scp650, Worth = 5f,
                Summary = "Tune visible, ultraviolet, X-ray, gamma, infrared and microwave emissions to where the subject absorbs them. Each brings out another emotion: some pay, others calm it.",
            },
            new ProtocolInfo
            {
                Id = Protocol.Chemical, Name = "CHEMICAL IMMERSION", Short = "CHEMICAL", Scene = "Experiment_106_Chemical",
                Cam = "CAM 07", Chamber = "CHEMICAL EXPERIMENT CHAMBER", Prefix = "CHM", Clearance = "k_106", Partner = SubjectId.Scp106, Worth = 4f,
                Summary = "Inject acids, solvents and oils, and hold the vapour at the density the subject answers to. Each agent brings out another emotion: some pay, others calm it.",
            },
        };

        subjects = new[] { Scp939(), Scp049(), Scp650(), Scp106() };
        foreach (var s in subjects) s.Emotions = EmotionCatalog.Of(s.Id);
    }

    // ---------------------------------------------------------------- SCP-939

    /// <summary>
    /// Pack predator with no eyes. Kept at 16 °C, saturated air and negative pressure; senses heat,
    /// airflow and pressure; light-sensitive spots on its back keep it from bright light; hunts in
    /// the dark; lures prey with stolen voices; its breath carries the amnestic AMN-C227.
    /// </summary>
    static SubjectProfile Scp939()
    {
        var s = new SubjectProfile
        {
            Id = SubjectId.Scp939, Code = "939", Designation = "SCP-939", Nickname = "With Many Voices", ObjectClass = "KETER",
            Clearance = "", Partner = Protocol.Thermal, Motion = SubjectMotion.Style.Prowler, Shivers = 0.6f,
            File = "Pack predators with no eyes. They lure prey with the voices of people they have taken. Their breath carries an amnestic. Kept cold, saturated and under negative pressure.",
            Interferences = new[] { Anomaly.ManyVoices, Anomaly.AmnesticBreath, Anomaly.PackHunt },
            AgitatedLine = "{0} vocalizing. Signs of agitation.",
            HostileLine = "{0} attacking the chamber walls.",
            FaultLines = new[]
            {
                "Warm breath from the duct. Condensation in the {0} contacts.",
                "Someone on the intercom says {0} is fine. Nobody is on the intercom.",
                "Claw marks on the conduit behind {0}.",
            },
            Notes = new[]
            {
                "Air as cool as its cell keeps it at ease; air as warm as a body it takes for prey. Fire enrages it. Thin or dry air sends its breath up the ducts. Deep cold wakes the hunter.",
                "It answers in borrowed voices and keeps every one it hears. Frightened tones carry furthest.",
                "Bright light on its back drives it off; it senses heat. Light makes it call out; ionizing sources wake the pack.",
                "Aerosols mix with its breath in the ducts. Pesticide enrages it.",
            },
            // Game's own: it answers the tones a lure needs, in voices that are not its own.
            PhraseOdds = new[] { 2f, 0.5f, 3f, 1f, 1f },
            EmotionOdds = new[] { 1f, 3f, 1f, 0.5f, 0.5f, 2.5f },
            MaxCarrier = 3,
            MatchWeights = new Vector3(0.3f, 0.5f, 0.2f),
            Replies = new[]
            {
                "A man's voice from the chamber, not one on the roster: \"Who's there?\"",
                "It plays your tone back at you, slightly wrong.",
                "A woman's voice from the chamber: \"Hello? Is someone there?\"",
                "Your own voice, from inside the chamber: \"{1}\"",
                "Many voices at once, all of them staff: \"{1}\"",
            },
            // Game's own: the heat it senses, and the light its back reacts to.
            Resonances = new[] { 3, 4, 5 },
            AbsorptionCap = 0.75f,
            AgentResponses = new[]
            {
                "Translucent skin blistering.",
                "Thrashing; voices in several registers at once.",
                "Its breath condenses in the mist.",
                "Skin clouding where the mist settles.",
                "Mimicry breaks down into noise.",
                "Movements slowed, slick with oil.",
            },
        };
        return s
            .Feels(Stimulus.Heat, 0.042f).Feels(Stimulus.Cold, 0.02f).Feels(Stimulus.Vacuum, 0.014f)
            .Feels(Stimulus.Dry, 0.006f).Feels(Stimulus.Damp, -0.006f).Feels(Stimulus.Airflow, 0.01f).Feels(Stimulus.Dark, -0.012f)
            .Feels(Stimulus.Glare, 0.03f).Feels(Stimulus.Ionizing, 0.02f).Feels(Stimulus.Dose, 0.03f).Feels(Stimulus.Absorbed, 0.01f)
            .Feels(Stimulus.Mist, 0.01f).Feels(Stimulus.Corrosive, 0.03f).Feels(Stimulus.Irritant, 0.05f).Feels(Stimulus.Fluid, -0.005f).Feels(Stimulus.Toxic, 0.02f)
            .Feels(Stimulus.Hostile, 0.15f).Feels(Stimulus.Fear, 0.06f).Feels(Stimulus.Plea, 0.04f).Feels(Stimulus.Shrill, 0.18f)
            .Feels(Stimulus.Flash, 0.3f).Feels(Stimulus.Surge, 0.05f).Feels(Stimulus.Purge, 0.05f)
            // Distressed, it calls out in its victims' voices; every voice it hears is one more it can use.
            .Provokes(Anomaly.ManyVoices, Stimulus.Heat, 0.05f).Provokes(Anomaly.ManyVoices, Stimulus.Glare, 0.025f)
            .Provokes(Anomaly.ManyVoices, Stimulus.Toxic, 0.02f).Provokes(Anomaly.ManyVoices, Stimulus.Irritant, 0.02f)
            .Provokes(Anomaly.ManyVoices, Stimulus.Voice, 0.12f).Provokes(Anomaly.ManyVoices, Stimulus.Plea, 0.2f)
            .Provokes(Anomaly.ManyVoices, Stimulus.Question, 0.1f).Provokes(Anomaly.ManyVoices, Stimulus.Contact, 0.25f)
            .Provokes(Anomaly.ManyVoices, Stimulus.Flash, 0.2f)
            // The cell's negative pressure holds its breath in: thin, dry or moving air lets it out.
            .Provokes(Anomaly.AmnesticBreath, Stimulus.Vacuum, 0.05f).Provokes(Anomaly.AmnesticBreath, Stimulus.Dry, 0.015f)
            .Provokes(Anomaly.AmnesticBreath, Stimulus.Damp, -0.01f).Provokes(Anomaly.AmnesticBreath, Stimulus.Airflow, 0.02f)
            .Provokes(Anomaly.AmnesticBreath, Stimulus.Mist, 0.04f).Provokes(Anomaly.AmnesticBreath, Stimulus.Fog, 0.02f)
            .Provokes(Anomaly.AmnesticBreath, Stimulus.Purge, 0.2f)
            // It hunts in the dark, in packs, after frightened prey; light keeps it in its cell.
            .Provokes(Anomaly.PackHunt, Stimulus.Cold, 0.04f).Provokes(Anomaly.PackHunt, Stimulus.Dark, 0.03f)
            .Provokes(Anomaly.PackHunt, Stimulus.Strain, 0.01f).Provokes(Anomaly.PackHunt, Stimulus.Glare, -0.015f)
            .Provokes(Anomaly.PackHunt, Stimulus.Ionizing, 0.03f).Provokes(Anomaly.PackHunt, Stimulus.Dose, 0.03f)
            .Provokes(Anomaly.PackHunt, Stimulus.Irritant, 0.03f)
            .Provokes(Anomaly.PackHunt, Stimulus.Fear, 0.2f).Provokes(Anomaly.PackHunt, Stimulus.Shrill, 0.1f)
            // It sleeps, scents and listens; stirred, it calls out in its voices, then it hunts.
            .Carries(0, "Idle", "Walking", 0.45f, 60f, "Scent,Listen", 7f)
            .Carries(1, "Idle", "Walking", 0.6f, 85f, "Listen,Call,Scent", 5f)
            .Carries(2, "Idle", "Walking", 1f, 130f, "Call,Attack3,FlinchHead", 3.5f)
            .Carries(3, "Idle", "Running", 3f, 230f, "Attack1,Attack2,Attack3", 1.2f)
            // A flash on the light-sensitive spots of its back staggers it and drives it off.
            .Answers(Stimulus.Flash, "Stagger", 6).Answers(Stimulus.Shrill, "FlinchHead", 5).Answers(Stimulus.Purge, "FlinchBody,FlinchHead", 4)
            .Answers(Stimulus.Surge, "FlinchBack", 3, 0f, 0.3f).Answers(Stimulus.Hostile, "Attack3", 4, 0.3f)
            // It lifts its head to every voice, and answers the ones a lure should.
            .Answers(Stimulus.Voice, "Listen", 1).Answers(Stimulus.Fear, "Call", 3, 1.1f).Answers(Stimulus.Plea, "Call", 2, 1.1f)
            .Answers(Stimulus.Contact, "Call", 3, 1.1f, 0.5f)
            .Endures(Stimulus.Irritant, 0.3f, "Attack3,Crumple,FlinchHead").Endures(Stimulus.Corrosive, 0.35f, "FlinchBody,Crumple,FlinchBack")
            .Endures(Stimulus.Glare, 0.5f, "FlinchBack,Call").Endures(Stimulus.Heat, 0.5f, "Pant,Call,Pant,FlinchBack,Scent")
            // Shivering, pulled together, with its nose in under itself.
            .Endures(Stimulus.Cold, 0.5f, "Huddle,Listen,Huddle")
            .Endures(Stimulus.Vacuum, 0.65f, "Crumple,FlinchBody").Endures(Stimulus.Ionizing, 0.6f, "FlinchHead,Listen")
            .Hurries(Stimulus.Dark, 0.35f).Hurries(Stimulus.Heat, 0.25f).Hurries(Stimulus.Fluid, -0.5f).Hurries(Stimulus.Damp, -0.1f)
            .Drawn(Stimulus.Glare, -0.9f).Drawn(Stimulus.Flash, -1f).Drawn(Stimulus.Fear, 0.8f).Drawn(Stimulus.Plea, 0.4f).Drawn(Stimulus.Dark, 0.3f)
            .During(Anomaly.ManyVoices, "Call,Listen").During(Anomaly.AmnesticBreath, "Scent,Call").During(Anomaly.PackHunt, "Attack3,Listen");
    }

    // ---------------------------------------------------------------- SCP-049

    /// <summary>
    /// Polite, talkative, sure it cures "the Pestilence" only it can see. Asks staff whether they feel
    /// well; its touch kills and the dead rise as its "cured". Lavender calms it. The game reads the
    /// plague doctor's old fear of foul air (miasma) into its reactions to mist, damp and heat.
    /// </summary>
    static SubjectProfile Scp049()
    {
        var s = new SubjectProfile
        {
            Id = SubjectId.Scp049, Code = "049", Designation = "SCP-049", Nickname = "The Plague Doctor", ObjectClass = "EUCLID",
            Clearance = "k_049", Partner = Protocol.Phonetic, Motion = SubjectMotion.Style.Walker, Shivers = 0.5f,
            File = "Humanoid in a plague doctor's robes and mask. Polite and conversational; believes it cures a \"Pestilence\" only it perceives. Its touch is lethal.",
            Interferences = new[] { Anomaly.Diagnosis, Anomaly.Examination, Anomaly.TheCured },
            AgitatedLine = "{0} pacing the chamber, muttering in French.",
            HostileLine = "{0} at the glass, demanding to see its patients.",
            FaultLines = new[]
            {
                "SCP-049: \"Your instrument is unwell, doctor. {0}. I can hear it.\"",
                "Something has been at the wiring of {0}. Neat stitches.",
                "SCP-049 is taking the pulse of the chamber wall. {0} skips a beat.",
            },
            Notes = new[]
            {
                "It takes heat for fever, and is glad of a patient. In mild, still air it smells the Pestilence; fire it takes for plague pyres. Cold stirs the bodies it has cured.",
                "It answers words more than tone. Personal questions and hostile tones it hears as symptoms.",
                "A lit subject is a patient to it, and it returns the examination. Dose sickens the wing; it offers cures.",
                "Foul air is the Pestilence to it. Medical agents interest it; acid it takes for an insult.",
            },
            PhraseOdds = new[] { 1f, 2f, 1f, 2f, 1.5f },
            EmotionOdds = new[] { 2f, 1f, 1.5f, 0.5f, 1f, 0.5f },
            MaxCarrier = 3,
            MatchWeights = new Vector3(0.5f, 0.3f, 0.2f),
            Replies = new[]
            {
                "{0}: \"Who speaks? Show yourself.\"",
                "{0}: \"Your voice trembles. A symptom, perhaps.\"",
                "{0}: \"I hear no sickness in you. Not yet.\"",
                "{0}: \"Come closer. I only wish to examine you.\"",
                "{0}: \"You understand, then. The cure is all that matters.\"",
            },
            // Game's own.
            Resonances = new[] { 0, 4, 5 },
            AbsorptionCap = 0.65f,
            AgentResponses = new[]
            {
                "It covers its mask and steps back from the mist.",
                "It names the agent aloud and calls it poison.",
                "It takes a sample into a vial from its bag.",
                "Robes scorched. It is offended.",
                "It complains of the smell, at length.",
                "It anoints its instruments with the oil.",
            },
        };
        return s
            .Feels(Stimulus.Heat, 0.03f).Feels(Stimulus.Cold, 0.012f).Feels(Stimulus.Vacuum, 0.02f).Feels(Stimulus.Dry, 0.004f)
            .Feels(Stimulus.Damp, 0.006f).Feels(Stimulus.Dark, 0.004f)
            .Feels(Stimulus.Glare, 0.008f).Feels(Stimulus.Ionizing, 0.03f).Feels(Stimulus.Dose, 0.03f).Feels(Stimulus.Absorbed, 0.005f)
            .Feels(Stimulus.Mist, 0.02f).Feels(Stimulus.Fog, 0.01f).Feels(Stimulus.Corrosive, 0.04f).Feels(Stimulus.Irritant, 0.03f)
            .Feels(Stimulus.Fluid, -0.01f).Feels(Stimulus.Toxic, 0.03f).Feels(Stimulus.Silence, 0.006f)
            // It likes to talk: being spoken to settles it.
            .Feels(Stimulus.Voice, -0.02f).Feels(Stimulus.Hostile, 0.22f).Feels(Stimulus.Shrill, 0.12f).Feels(Stimulus.Plea, 0.03f)
            .Feels(Stimulus.Flash, 0.15f).Feels(Stimulus.Purge, 0.04f)
            // It hears symptoms everywhere, and speaks to the operator about them.
            .Provokes(Anomaly.Diagnosis, Stimulus.Hostile, 0.3f).Provokes(Anomaly.Diagnosis, Stimulus.Question, 0.12f)
            .Provokes(Anomaly.Diagnosis, Stimulus.Silence, 0.03f).Provokes(Anomaly.Diagnosis, Stimulus.Heat, 0.03f)
            .Provokes(Anomaly.Diagnosis, Stimulus.Damp, 0.015f).Provokes(Anomaly.Diagnosis, Stimulus.Mist, 0.03f)
            .Provokes(Anomaly.Diagnosis, Stimulus.Toxic, 0.03f).Provokes(Anomaly.Diagnosis, Stimulus.Dose, 0.03f)
            // Whoever gets through to it, or treats it as a specimen, it wants to examine in turn.
            .Provokes(Anomaly.Examination, Stimulus.Contact, 0.4f).Provokes(Anomaly.Examination, Stimulus.Glare, 0.025f)
            .Provokes(Anomaly.Examination, Stimulus.Absorbed, 0.02f).Provokes(Anomaly.Examination, Stimulus.Fluid, 0.035f)
            // Pleas, fear and shocks stir its "cured" in the wing outside.
            .Provokes(Anomaly.TheCured, Stimulus.Plea, 0.3f).Provokes(Anomaly.TheCured, Stimulus.Fear, 0.15f)
            .Provokes(Anomaly.TheCured, Stimulus.Shrill, 0.2f).Provokes(Anomaly.TheCured, Stimulus.Cold, 0.03f)
            .Provokes(Anomaly.TheCured, Stimulus.Ionizing, 0.03f).Provokes(Anomaly.TheCured, Stimulus.Corrosive, 0.03f)
            .Provokes(Anomaly.TheCured, Stimulus.Irritant, 0.03f).Provokes(Anomaly.TheCured, Stimulus.Flash, 0.15f)
            .Provokes(Anomaly.TheCured, Stimulus.Purge, 0.1f)
            // A doctor on his rounds: hands folded, unhurried, courteous; hands behind his back once something
            // interests him; stiff when he is crossed; and in the end coming with one hand held out, to cure you (SubjectMotion).
            .Carries(0, "StandFolded,Idle", "Stroll", 0.5f, 45f, "TouchBeak,Nod,LookAbout", 9f)
            .Carries(1, "StandBehind,StandFolded", "Pace", 0.8f, 60f, "Talk2,Ask1,TouchBeak,LookAbout", 7f)
            .Carries(2, "StandStiff,StandBehind", "Stalk", 0.85f, 90f, "Talk3,Refuse,Ask2,Offended", 4f)
            .Carries(3, "StandStiff", "Stalk", 0.7f, 130f, "Rebuke,Offended,Beckon", 1.6f)
            // It hears a phrase out, then answers it.
            .Answers(Stimulus.Voice, "Talk1,Talk2,Talk3,Nod", 1, 1f).Answers(Stimulus.Question, "Ask1,Ask2", 2, 1f)
            .Answers(Stimulus.Plea, "Beckon", 3, 0.9f).Answers(Stimulus.Fear, "Beckon", 2, 0.9f)
            .Answers(Stimulus.Hostile, "Rebuke,Offended", 5, 0.6f).Answers(Stimulus.Contact, "Bow,Greet", 4, 1.2f, 0.9f)
            .Answers(Stimulus.Shrill, "Recoil", 6).Answers(Stimulus.Flash, "Recoil", 7).Answers(Stimulus.Purge, "Recoil", 6)
            // It covers its mask against foul air, returns an examination, and asks after a fever.
            .Endures(Stimulus.Corrosive, 0.3f, "Recoil,Refuse,Cough").Endures(Stimulus.Irritant, 0.3f, "Recoil,Cough")
            .Endures(Stimulus.Toxic, 0.75f, "Ail,Refuse,Cough").Endures(Stimulus.Cold, 0.45f, "Chill1,Chill2").Endures(Stimulus.Glare, 0.35f, "Ask2,TouchBeak")
            .Endures(Stimulus.Fluid, 0.3f, "TouchBeak,Talk2").Endures(Stimulus.Dose, 0.5f, "Beckon,Talk3")
            .Endures(Stimulus.Heat, 0.45f, "Ask1,TouchBeak,Talk1").Endures(Stimulus.Silence, 0.4f, "Ask2,TouchBeak")
            .Hurries(Stimulus.Cold, -0.3f).Hurries(Stimulus.Hostile, 0.3f)
            .Drawn(Stimulus.Corrosive, -0.9f).Drawn(Stimulus.Irritant, -0.9f).Drawn(Stimulus.Flash, -0.6f).Drawn(Stimulus.Purge, -0.5f)
            .Drawn(Stimulus.Contact, 0.9f).Drawn(Stimulus.Plea, 0.6f).Drawn(Stimulus.Voice, 0.25f)
            .During(Anomaly.Diagnosis, "Ask1,Talk1,Ask2,Talk3").During(Anomaly.Examination, "TouchBeak,Ask2,Nod").During(Anomaly.TheCured, "Beckon");
    }

    // ---------------------------------------------------------------- SCP-650

    /// <summary>
    /// A black statue that moves only while unobserved and turns up behind whoever watches it. The
    /// game has it absorb radiant energy and give it back; it never answers, so its phonetic response
    /// is the carrier ringing in its surface (the game's own).
    /// </summary>
    static SubjectProfile Scp650()
    {
        var s = new SubjectProfile
        {
            Id = SubjectId.Scp650, Code = "650", Designation = "SCP-650", Nickname = "Startling Statue", ObjectClass = "EUCLID",
            Clearance = "k_650", Partner = Protocol.Radiological, Motion = SubjectMotion.Style.Statue, Lamp = 2.6f,
            File = "Black humanoid statue that relocates behind observers when unwatched. Absorbs radiant energy at unknown frequencies. Keep the camera on it.",
            Interferences = new[] { Anomaly.LostSight, Anomaly.BehindYou, Anomaly.RadiantBleed },
            AgitatedLine = "{0}: mass fluctuation detected.",
            HostileLine = "{0} has moved. Observation compromised.",
            FaultLines = new[]
            {
                "Nobody was looking at {0}. It has been moved.",
                "{0} is ringing at the carrier of SCP-650's surface.",
                "Fingerprints on {0}. They have no lines.",
            },
            Notes = new[]
            {
                "It soaks up radiant heat and gives it back, and seems to like it. Deep cold makes it cower. In the dark nobody is watching it, and it moves.",
                "It never answers. Contact microphones read the carrier ringing in its surface: only the frequency matters.",
                "It absorbs at every wavelength. What it takes in, it gives back.",
                "Fog hides it from the camera, and unseen it moves. The agents barely mark it.",
            },
            HearsPitch = true,
            MaxCarrier = 5,
            MatchWeights = new Vector3(0.1f, 0.1f, 0.8f),
            Replies = new[]
            {
                "No response. The statue has not moved.",
                "Contact microphone: a dull knock inside the statue.",
                "Contact microphone: faint ringing in the statue's surface.",
                "The statue's surface rings with the carrier.",
                "The statue rings like a bell. On the recording it is a little nearer.",
            },
            Resonances = new[] { 0, 1, 2, 3, 4, 5 },
            AbsorptionCap = 1f,
            AgentResponses = new[]
            {
                "Surface etched where the mist settles.",
                "No reaction.",
                "A film on the surface. Between two frames, its pose has changed.",
                "Surface dulled.",
                "No reaction.",
                "Oil beads on the surface and runs off.",
            },
        };
        return s
            .Feels(Stimulus.Heat, 0.012f).Feels(Stimulus.Cold, 0.004f).Feels(Stimulus.Vacuum, 0.004f).Feels(Stimulus.Dark, 0.03f)
            .Feels(Stimulus.Glare, 0.003f).Feels(Stimulus.Ionizing, 0.048f).Feels(Stimulus.Dose, 0.05f).Feels(Stimulus.Absorbed, 0.06f)
            .Feels(Stimulus.Mist, 0.008f).Feels(Stimulus.Fog, 0.04f).Feels(Stimulus.Corrosive, 0.01f)
            .Feels(Stimulus.Shrill, 0.06f).Feels(Stimulus.Hostile, 0.02f).Feels(Stimulus.Flash, 0.25f).Feels(Stimulus.Surge, 0.05f)
            .Feels(Stimulus.Purge, 0.03f)
            // Anything that takes it out of sight lets it move: glare on the lens, darkness, fog.
            .Provokes(Anomaly.LostSight, Stimulus.Glare, 0.036f).Provokes(Anomaly.LostSight, Stimulus.Dark, 0.04f)
            .Provokes(Anomaly.LostSight, Stimulus.Fog, 0.05f).Provokes(Anomaly.LostSight, Stimulus.Mist, 0.01f)
            .Provokes(Anomaly.LostSight, Stimulus.Flash, 0.35f).Provokes(Anomaly.LostSight, Stimulus.Shrill, 0.05f)
            .Provokes(Anomaly.LostSight, Stimulus.Purge, 0.1f)
            // What it takes in drives it towards whoever is watching; so does being spoken to.
            .Provokes(Anomaly.BehindYou, Stimulus.Absorbed, 0.12f).Provokes(Anomaly.BehindYou, Stimulus.Heat, 0.02f)
            .Provokes(Anomaly.BehindYou, Stimulus.Dark, 0.015f).Provokes(Anomaly.BehindYou, Stimulus.Voice, 0.05f)
            .Provokes(Anomaly.BehindYou, Stimulus.Question, 0.1f).Provokes(Anomaly.BehindYou, Stimulus.Contact, 0.2f)
            // The energy it soaked up comes back to the control room.
            .Provokes(Anomaly.RadiantBleed, Stimulus.Dose, 0.06f).Provokes(Anomaly.RadiantBleed, Stimulus.Ionizing, 0.045f)
            .Provokes(Anomaly.RadiantBleed, Stimulus.Heat, 0.04f).Provokes(Anomaly.RadiantBleed, Stimulus.Surge, 0.2f)
            .Provokes(Anomaly.RadiantBleed, Stimulus.Flash, 0.15f)
            // Never seen to move: it is found in another pose, somewhere else. The stirrier, the nearer to a lunge.
            .Carries(0, "Pose10,Pose14,Pose11", null, 0f, 0f, null, 15f)
            .Carries(1, "Pose12,Pose05,Pose14,Pose06", null, 0f, 0f, null, 8f)
            .Carries(2, "Pose01,Pose03,Pose07,Pose08", null, 0f, 0f, null, 4.5f)
            .Carries(3, "Pose13,Pose08,Pose09,Pose02,Pose04", null, 0f, 0f, null, 2.5f)
            // Whatever takes it out of sight for a moment, it uses. Oil and glycerol: only its pose has changed.
            .Answers(Stimulus.Flash, "", 5).Answers(Stimulus.Purge, "", 3).Answers(Stimulus.Contact, "", 4, 0.5f, 0.9f)
            .Endures(Stimulus.Fluid, 0.3f, "")
            .Hurries(Stimulus.Dark, 1.6f).Hurries(Stimulus.Fog, 1.4f).Hurries(Stimulus.Glare, 0.6f).Hurries(Stimulus.Absorbed, 0.5f).Hurries(Stimulus.Cold, -0.3f)
            .Drawn(Stimulus.Absorbed, 0.6f).Drawn(Stimulus.Contact, 0.8f).Drawn(Stimulus.Flash, 0.5f);
    }

    // ---------------------------------------------------------------- SCP-106

    /// <summary>
    /// A rotting old man: what it touches corrodes, it passes through walls and hangs from ceilings,
    /// and it drags prey into its pocket dimension. Sudden bright light drives it back there; lead
    /// slows it. That it is drawn to frightened prey, and that heat and damp speed its rot, is the game's own.
    /// </summary>
    static SubjectProfile Scp106()
    {
        var s = new SubjectProfile
        {
            Id = SubjectId.Scp106, Code = "106", Designation = "SCP-106", Nickname = "The Old Man", ObjectClass = "KETER",
            Clearance = "k_106", Partner = Protocol.Chemical, Motion = SubjectMotion.Style.Phaser, Lamp = 1.3f,
            File = "Elderly humanoid that corrodes all matter it touches and passes through solid walls. Sudden bright light drives it into its pocket dimension. Lead slows it.",
            Interferences = new[] { Anomaly.Corrosion, Anomaly.InTheWalls, Anomaly.PocketDimension },
            AgitatedLine = "{0} is pressing against the chamber walls.",
            HostileLine = "Corrosion spreading across the chamber seal.",
            FaultLines = new[]
            {
                "Black residue under {0}. The contacts are corroding.",
                "{0} is wet. The desk is not.",
                "The terminals of {0} have aged thirty years.",
            },
            Notes = new[]
            {
                "Heat and damp speed its rot, and that pleases it. Cold slows it down, and it is easier to live with; fire is light, and drives it back. Darkness lets it roam the walls.",
                "It is drawn to fear. Pleas and frightened voices bring it closer.",
                "Sudden bright light drives it into its pocket dimension, and the room goes with it. Light keeps it out of the walls.",
                "Corrosives answer in kind; pesticide enrages it; fluids confuse it.",
            },
            PhraseOdds = new[] { 1f, 0.5f, 3f, 0.5f, 1.5f },
            EmotionOdds = new[] { 0.5f, 3f, 1f, 1f, 0.3f, 3f },
            MaxCarrier = 2,
            MatchWeights = new Vector3(0.2f, 0.5f, 0.3f),
            Replies = new[]
            {
                "A wet rattle from the chamber.",
                "{0} grins at the speaker.",
                "{0} turns its head towards the speaker.",
                "{0} drifts towards the speaker, leaving black prints.",
                "{0} presses its face to the speaker grille. The grille corrodes.",
            },
            // Game's own: its rot takes in ionizing radiation, and heat.
            Resonances = new[] { 1, 2, 3 },
            AbsorptionCap = 0.8f,
            AgentResponses = new[]
            {
                "Tissue corrosion observed.",
                "Increased aggression.",
                "No significant change.",
                "Surface tissue sloughing.",
                "Skin dissolution.",
                "Mobility reduction.",
            },
        };
        return s
            .Feels(Stimulus.Heat, 0.03f).Feels(Stimulus.Cold, -0.006f).Feels(Stimulus.Vacuum, 0.01f).Feels(Stimulus.Damp, 0.008f)
            .Feels(Stimulus.Dark, 0.02f)
            .Feels(Stimulus.Glare, 0.03f).Feels(Stimulus.Ionizing, 0.015f).Feels(Stimulus.Dose, 0.02f).Feels(Stimulus.Absorbed, 0.01f)
            .Feels(Stimulus.Mist, 0.005f).Feels(Stimulus.Corrosive, 0.04f).Feels(Stimulus.Irritant, 0.064f).Feels(Stimulus.Fluid, -0.012f)
            .Feels(Stimulus.Toxic, 0.02f)
            .Feels(Stimulus.Voice, 0.01f).Feels(Stimulus.Fear, 0.12f).Feels(Stimulus.Plea, 0.08f).Feels(Stimulus.Hostile, 0.05f)
            .Feels(Stimulus.Shrill, 0.06f).Feels(Stimulus.Flash, 0.3f).Feels(Stimulus.Purge, 0.04f)
            // Corrosives answer in kind, and its rot runs faster in heat and damp.
            .Provokes(Anomaly.Corrosion, Stimulus.Corrosive, 0.06f).Provokes(Anomaly.Corrosion, Stimulus.Toxic, 0.03f)
            .Provokes(Anomaly.Corrosion, Stimulus.Heat, 0.03f).Provokes(Anomaly.Corrosion, Stimulus.Damp, 0.025f)
            .Provokes(Anomaly.Corrosion, Stimulus.Ionizing, 0.015f)
            // Enraged or hunting, it leaves the chamber through the structure; light keeps it back.
            .Provokes(Anomaly.InTheWalls, Stimulus.Irritant, 0.048f).Provokes(Anomaly.InTheWalls, Stimulus.Corrosive, 0.03f)
            .Provokes(Anomaly.InTheWalls, Stimulus.Toxic, 0.02f).Provokes(Anomaly.InTheWalls, Stimulus.Dark, 0.04f)
            .Provokes(Anomaly.InTheWalls, Stimulus.Vacuum, 0.015f).Provokes(Anomaly.InTheWalls, Stimulus.Glare, -0.02f)
            .Provokes(Anomaly.InTheWalls, Stimulus.Fear, 0.25f).Provokes(Anomaly.InTheWalls, Stimulus.Plea, 0.15f)
            .Provokes(Anomaly.InTheWalls, Stimulus.Hostile, 0.08f)
            // Fluids confuse it and a flash drives it home: either way it pulls the room into its pocket dimension.
            .Provokes(Anomaly.PocketDimension, Stimulus.Fluid, 0.07f).Provokes(Anomaly.PocketDimension, Stimulus.Glare, 0.02f)
            .Provokes(Anomaly.PocketDimension, Stimulus.Cold, 0.015f).Provokes(Anomaly.PocketDimension, Stimulus.Vacuum, 0.02f)
            .Provokes(Anomaly.PocketDimension, Stimulus.Silence, 0.02f).Provokes(Anomaly.PocketDimension, Stimulus.Flash, 0.4f)
            // It totters like the old man it looks while it is calm; stirred, it drags a leg, goes through the
            // floor and comes out of the walls; and at the last it comes with its arms out.
            .Carries(0, "StandOld,IdleOld", "Totter", 0.25f, 40f, "LookLeft,LookRight,LookUp", 8f)
            .Carries(1, "StandDrag,StandOld", "Drag", 0.45f, 70f, "LookUp,LookLeft,LookRight", 6f)
            .Carries(2, "StandDrag,Idle", "Drag", 0.58f, 110f, "Attack,LookUp", 4f)
            .Carries(3, "StandGrasp,Idle", "Grasp", 0.65f, 170f, "Attack,Spit", 1.2f)
            // Sudden light drives it down into its pocket dimension (it comes back up later).
            .Answers(Stimulus.Flash, "ShockDespawn", 9).Answers(Stimulus.Purge, "FloorDespawn", 4)
            .Answers(Stimulus.Hostile, "Attack", 3, 0.4f).Answers(Stimulus.Shrill, "Attack", 3)
            .Answers(Stimulus.Voice, "LookUp", 1, 0.2f).Answers(Stimulus.Contact, "LookUp", 2, 0.4f)
            // Corrosives answered in kind; pesticide enrages it; fluids leave it confused, looking about.
            .Endures(Stimulus.Irritant, 0.3f, "Attack").Endures(Stimulus.Corrosive, 0.35f, "Spit,SpitLong")
            .Endures(Stimulus.Fluid, 0.3f, "LookLeft,LookRight,LookDown")
            .Hurries(Stimulus.Cold, -0.6f).Hurries(Stimulus.Fluid, -0.45f).Hurries(Stimulus.Heat, 0.3f).Hurries(Stimulus.Damp, 0.15f)
            .Hurries(Stimulus.Dark, 0.5f).Hurries(Stimulus.Irritant, 0.4f)
            .Drawn(Stimulus.Fear, 1f).Drawn(Stimulus.Plea, 0.9f).Drawn(Stimulus.Voice, 0.2f).Drawn(Stimulus.Dark, 0.3f).Drawn(Stimulus.Glare, -0.7f)
            .During(Anomaly.Corrosion, "Spit,SpitLong").During(Anomaly.PocketDimension, "LookUp,Attack");
    }
}

/// <summary>
/// The pairing the operator picked in the scheduler, carried into the room it loads. A room opened
/// without one (straight from the editor) holds its protocol's partner subject.
/// </summary>
public static class Loadout
{
    static SubjectId? chosen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => chosen = null;

    /// <summary>The subject picked for the next room, or none yet.</summary>
    public static SubjectId? Chosen { get => chosen; set => chosen = value; }

    /// <summary>The subject a room of this protocol holds.</summary>
    public static SubjectId For(Protocol protocol) => chosen ?? SubjectCatalog.Of(protocol).Partner;
}
