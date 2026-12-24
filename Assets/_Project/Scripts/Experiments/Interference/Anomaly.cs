/// <summary>
/// The ways a subject fights back against the experiment: interference it sends into the control
/// room. Each SCP has three, drawn from its file (see CLAUDE.md, "SCP lore") and provoked by what
/// its experiment does to it. Each is cleared at the room's countermeasure station (CountermeasureStation),
/// whatever its kind; what takes hold then is the countermeasure its file points to.
/// </summary>
public enum Anomaly
{
    None,
    // SCP-939: mimics the voices of its victims, breathes an amnestic aerosol, hunts in the dark.
    ManyVoices, AmnesticBreath, PackHunt,
    // SCP-049: talks to staff as their doctor, wants to examine them, makes "cured" 049-2 instances.
    Diagnosis, Examination, TheCured,
    // SCP-650: moves when unobserved, appears behind whoever watches it; absorbs radiant energy.
    LostSight, BehindYou, RadiantBleed,
    // SCP-106: corrodes all matter, passes through walls, drags prey into its pocket dimension.
    Corrosion, InTheWalls, PocketDimension,
}

/// <summary>What the operator sees of an interference: its name, the countermeasure that takes hold when it is cleared, and the log lines for each stage.</summary>
public sealed class AnomalyInfo
{
    public string Title;
    public string Countermeasure;
    /// <summary>What the terminal reports as it begins and at each stage (1 to 3), and lines repeated while it lasts.</summary>
    public string[][] Stages;
    /// <summary>The Foundation file's line behind that countermeasure, shown when it has taken hold.</summary>
    public string Hint;

    static readonly System.Collections.Generic.Dictionary<Anomaly, AnomalyInfo> cache = new System.Collections.Generic.Dictionary<Anomaly, AnomalyInfo>();

    public static AnomalyInfo Of(Anomaly a)
    {
        if (!cache.TryGetValue(a, out var info)) cache[a] = info = Build(a);
        return info;
    }

    static AnomalyInfo Build(Anomaly a) => a switch
    {
        // ------------------------------------------------------------ SCP-939
        Anomaly.ManyVoices => new AnomalyInfo
        {
            Title = "MANY VOICES",
            Countermeasure = "SEVER INTERCOM",
            Hint = "FILE 939: it imitates the voices of people it has taken. Staff are to disregard them.",
            Stages = new[]
            {
                new[] { "INTERCOM CH-2 open. No staff assigned to channel 2.", "INTERCOM CH-2: \"Hello? Is someone on the desk?\"" },
                new[] { "INTERCOM CH-2: \"It's too hot in here. Open the door.\"", "INTERCOM CH-2: \"Please. I can hear you breathing.\"", "INTERCOM CH-2: \"It's me. Let me in.\"" },
                new[] { "INTERCOM CH-2: \"Why won't you answer me?\"", "INTERCOM CH-2: \"Help me. HELP ME.\"", "INTERCOM CH-2: \"I'm right behind you.\"" },
            },
        },
        Anomaly.AmnesticBreath => new AnomalyInfo
        {
            Title = "AMNESTIC BREATH",
            Countermeasure = "PURGE DUCTS",
            Hint = "FILE 939: its breath carries AMN-C227. The cells are kept at negative pressure to hold it in.",
            Stages = new[]
            {
                new[] { "Pressure differential reversed. Chamber air entering the control room duct.", "Air monitor: trace aerosol, no odour. AMN-C227 suspected." },
                new[] { "Log entries missing.", "Operator reaction time degraded.", "You do not remember setting the profile." },
                new[] { "Log entries missing. Log entries missing.", "How long have you been at the desk?", "Air monitor: AMN-C227 saturation." },
            },
        },
        Anomaly.PackHunt => new AnomalyInfo
        {
            Title = "PACK HUNT",
            Countermeasure = "FLOODLIGHTS",
            Hint = "FILE 939: blind, but its back senses light. Bright light keeps it in its cell.",
            Stages = new[]
            {
                new[] { "Impact on the control room wall.", "Thermal pits tracking the desk through the wall." },
                new[] { "Control room lighting failing. It hunts in the dark.", "Impact on the control room wall.", "Something is moving behind the wall panels." },
                new[] { "It knows where you are.", "Wall panel buckling.", "Lights out. It hunts in the dark." },
            },
        },

        // ------------------------------------------------------------ SCP-049
        Anomaly.Diagnosis => new AnomalyInfo
        {
            Title = "THE DIAGNOSIS",
            Countermeasure = "SEVER AUDIO LINK",
            Hint = "FILE 049: it asks staff whether they feel well before it touches them. Do not converse.",
            Stages = new[]
            {
                new[] { "Audio link open. No transmission queued.", "SCP-049: \"Doctor? Is that you at the desk?\"" },
                new[] { "SCP-049: \"You sound unwell, doctor.\"", "SCP-049: \"I can hear it in your breathing. The Pestilence.\"", "SCP-049: \"Vous êtes malade, docteur.\"" },
                new[] { "SCP-049: \"Do you feel well?\"", "SCP-049: \"Come down to me. I can cure you.\"", "SCP-049: \"Do you feel well, doctor?\"" },
            },
        },
        Anomaly.Examination => new AnomalyInfo
        {
            Title = "THE EXAMINATION",
            Countermeasure = "LAVENDER",
            Hint = "FILE 049: lavender calms it.",
            Stages = new[]
            {
                new[] { "Motion sensor: control room.", "A shadow on the wall behind the desk." },
                new[] { "SCP-049: \"Hold still. This will not hurt.\"", "Something is standing behind the operator's chair.", "Control room lights dimming." },
                new[] { "SCP-049: \"Let me examine you.\"", "It is leaning over you.", "SCP-049: \"There. I can see it now.\"" },
            },
        },
        Anomaly.TheCured => new AnomalyInfo
        {
            Title = "THE CURED",
            Countermeasure = "SEAL CONTROL ROOM",
            Hint = "FILE 049: its \"cured\" (SCP-049-2) are mindless and violent. Lock them out.",
            Stages = new[]
            {
                new[] { "Control room door: forced entry attempt.", "Badge reader: DR. M. CALDER. STATUS: DECEASED." },
                new[] { "Something is beating on the control room door.", "Badge reader: DR. M. CALDER. STATUS: DECEASED.", "SCP-049: \"He is cured now. He wishes to thank you.\"" },
                new[] { "Door frame failing.", "There are more of them.", "SCP-049: \"Let them in, doctor.\"" },
            },
        },

        // ------------------------------------------------------------ SCP-650
        Anomaly.LostSight => new AnomalyInfo
        {
            Title = "LOST SIGHT",
            Countermeasure = "EMERGENCY LIGHTS",
            Hint = "FILE 650: it only moves while nobody is watching. Keep it in sight.",
            Stages = new[]
            {
                new[] { "Chamber lighting failure.", "Visual contact lost. Visual contact regained." },
                new[] { "SCP-650 has moved closer to the camera.", "Visual contact lost.", "Lighting circuit tripped." },
                new[] { "SCP-650 is at the camera.", "Visual contact lost. Visual contact lost.", "It moves every time the lights go." },
            },
        },
        Anomaly.BehindYou => new AnomalyInfo
        {
            Title = "BEHIND YOU",
            Countermeasure = "OBSERVATION SWEEP",
            Hint = "FILE 650: it appears behind whoever is watching it. Find it with the camera again.",
            Stages = new[]
            {
                new[] { "SCP-650 not in frame.", "Chamber motion sensors: no movement." },
                new[] { "Motion sensor: control room.", "A shape on the wall behind the desk.", "SCP-650 not in frame." },
                new[] { "Do not turn around.", "It is directly behind you.", "Do not turn around." },
            },
        },
        Anomaly.RadiantBleed => new AnomalyInfo
        {
            Title = "RADIANT BLEED",
            Countermeasure = "LEAD SHUTTERS",
            Hint = "FILE 650: it absorbs radiant energy. What it takes in, it can give back.",
            Stages = new[]
            {
                new[] { "Control room dosimeter: 0.4 mSv/h and rising.", "SCP-650 is re-emitting absorbed energy." },
                new[] { "Control room dosimeter: 6 mSv/h.", "Desk electronics saturating.", "Dosimeter alarm." },
                new[] { "Control room dosimeter: 90 mSv/h.", "Dosimeter alarm. Dosimeter alarm.", "The statue is giving it all back." },
            },
        },

        // ------------------------------------------------------------ SCP-106
        Anomaly.Corrosion => new AnomalyInfo
        {
            Title = "CORROSION",
            Countermeasure = "LEAD SEALANT",
            Hint = "FILE 106: lead slows its passage through solid matter. The cell is lined with it.",
            Stages = new[]
            {
                new[] { "Corrosion on the control room's north wall.", "Wall panels rusting." },
                new[] { "Black residue seeping through the wall.", "The wall is rotting.", "Corrosion spreading towards the ceiling." },
                new[] { "It is coming through the wall.", "Wall integrity failing.", "It is coming through." },
            },
        },
        Anomaly.InTheWalls => new AnomalyInfo
        {
            Title = "IN THE WALLS",
            Countermeasure = "FLOODLIGHTS",
            Hint = "FILE 106: sudden bright light drives it back into its pocket dimension.",
            Stages = new[]
            {
                new[] { "SCP-106 has left the frame.", "Seismic: impact under the control room floor." },
                new[] { "Something is climbing inside the walls.", "Impact under the control room floor.", "Lights failing." },
                new[] { "It is above you.", "It is in the walls.", "It is playing with you." },
            },
        },
        Anomaly.PocketDimension => new AnomalyInfo
        {
            Title = "POCKET DIMENSION",
            Countermeasure = "EM SUPPORTS",
            Hint = "FILE 106: the cell is held by electromagnetic supports. Recordings decay where it takes them.",
            Stages = new[]
            {
                new[] { "Feed timebase unstable.", "Recording degraded: signal passing through an unknown space." },
                new[] { "Clock drift: the terminal is running backwards.", "The control room is not where it was.", "Recording degraded." },
                new[] { "The corridor outside is gone.", "There are no doors.", "Recording degraded. Recording degraded." },
            },
        },
        _ => new AnomalyInfo { Title = "--", Countermeasure = "--", Hint = "", Stages = new[] { new string[0], new string[0], new string[0] } },
    };
}
