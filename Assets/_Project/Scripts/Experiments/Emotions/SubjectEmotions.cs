using UnityEngine;

/// <summary>
/// What the subject in the chamber feels while a session runs. The room's stimuli go through
/// EmotionSense; an emotion that takes hold is logged, acted out by the subject and counted in its
/// file, and for as long as it lasts it multiplies what EmotionCatalog.Metrics lists: the data
/// gathered, how fast the subject stirs, how fast the desk's power drains. The time run also
/// declassifies the subject's file, a fragment at a time (ScpArchive).
/// </summary>
public class SubjectEmotions : MonoBehaviour
{
    ExperimentController experiment;
    SubjectProfile profile;
    EmotionSense sense;
    SubjectMotion motion;
    bool explained, exhausted;
    readonly int[] reached = new int[EmotionCatalog.Count];
    string said;

    /// <summary>What it feels now, or null; and what is building up in it, and how far (0 to 1).</summary>
    public Response Felt => sense?.Felt;
    public Response Rising => sense?.Rising;
    public float RisingBy => sense != null ? sense.RisingBy : 0f;

    /// <summary>An emotion took hold, and what was made of it.</summary>
    public event System.Action<Response, ScpArchive.Observation> Reached;

    /// <summary>
    /// What the subject has in its ear just now, by the field that the voice falls in, and what was said (VoiceMap.Note); null for
    /// nothing. Told by the room for every frame.
    /// </summary>
    public void Hears(Elicitation voice, string note = null)
    {
        sense.Voice = voice;
        if (voice != null) said = note;
    }

    // This run's, for the report.
    public int FragmentsThisRun { get; private set; }
    public int PercentAtStart { get; private set; }
    public int ReachedThisRun(Emotion e) => reached[(int)e];

    public void Configure(ExperimentController room)
    {
        experiment = room;
        profile = room.Profile;
        motion = room.Subject != null ? room.Subject.GetComponent<SubjectMotion>() : null;
        sense = new EmotionSense(profile.Emotions, room.Protocol);
        sense.Reached += OnReached;
        sense.Shifted += (r, by) => Discover(r, by, ScpArchive.Note(profile.Id, r.Emotion, by, by.At.HasValue ? said : null));
        sense.Faded += r => Log(Loc.F("{0} subsiding.", Loc.T(EmotionCatalog.Name(r.Emotion))), TerminalScreen.Dim);
        PercentAtStart = ScpArchive.Percent(profile.Id);
        room.SessionStarted += Begin;
        room.SessionStopped += End;
        room.Breached += End;
    }

    void OnDestroy()
    {
        Drain(1f);
        if (experiment == null) return;
        experiment.SessionStarted -= Begin;
        experiment.SessionStopped -= End;
        experiment.Breached -= End;
    }

    void Begin()
    {
        sense.Clear();
        exhausted = ScpArchive.Exhausted(profile.Id, experiment.Protocol);
    }

    void End()
    {
        sense.Clear();
        Drain(1f);
    }

    /// <summary>What the emotion it feels multiplies a metric by: 1 when it feels nothing.</summary>
    public float Scale(EmotionMetric metric) => Felt == null ? 1f : Felt.Of(metric, ScpArchive.Confirmed(profile.Id, Felt.Emotion));

    /// <summary>What the mood itself does to its agitation, a second: it stirs the subject, or calms it.</summary>
    public float Stirring
    {
        get
        {
            float by = Scale(EmotionMetric.Aggression) - 1f;
            return by * (by > 0f ? experiment.Temper.x : experiment.Temper.y);
        }
    }

    static void Drain(float scale)
    {
        if (GameManager.Instance != null) GameManager.Instance.DrainScale = scale;
    }

    /// <summary>One frame of a running session, with the levels of everything the chamber is doing.</summary>
    public void Tick(float dt, float[] levels, bool recording)
    {
        sense.Step(dt, levels);
        Drain(Scale(EmotionMetric.Power));
        // What isn't recorded teaches nobody anything.
        if (!recording || exhausted) return;
        var fragment = ScpArchive.Study(profile.Id, experiment.Protocol, dt * (Felt != null ? ScpArchive.StirredStudy : 1f));
        if (fragment != null) Announce(fragment);
    }

    void Announce(Fragment fragment)
    {
        FragmentsThisRun++;
        UiSounds.Teletype();
        Log(Loc.F("DECLASSIFIED: \"{0}\"", fragment.Text), TerminalScreen.White);
        int percent = ScpArchive.Percent(profile.Id);
        Log(Loc.F("{0}: {1}% of the file open.", profile.Designation, percent), TerminalScreen.Dim);
        if (percent >= 100) Log($"{profile.Designation}: {Loc.T("FULLY RESEARCHED")}.", TerminalScreen.Green);
        exhausted = ScpArchive.Exhausted(profile.Id, experiment.Protocol);
        if (exhausted && percent < 100) Log(Loc.F("{0} has nothing more to add to the file. Other protocols do.", Loc.T(experiment.ProtocolName)), TerminalScreen.Amber);
    }

    void OnReached(Response response, Elicitation by)
    {
        reached[(int)response.Emotion]++;
        var seen = ScpArchive.Observe(profile.Id, response.Emotion, by, by != null && by.At.HasValue ? said : null);
        string name = Loc.T(EmotionCatalog.Name(response.Emotion));
        Log(Loc.F(response.Line, profile.Designation), TerminalScreen.White);
        if (seen.ConfirmedNow)
        {
            UiSounds.Stamp();
            Log($"{Loc.F("{0} CONFIRMED after {1} observations.", name, seen.Times)} {Figures(response, true)}", TerminalScreen.Green);
            if (ScpArchive.Percent(profile.Id) >= 100) Log($"{profile.Designation}: {Loc.T("FULLY RESEARCHED")}.", TerminalScreen.Green);
        }
        else if (ScpArchive.Confirmed(profile.Id, response.Emotion)) Log($"{name}. {Figures(response, true)}", TerminalScreen.Green);
        else Log(Loc.F("{0}. Observed {1}x. Its effect is not on file yet.", name, seen.Times), TerminalScreen.Amber);
        Discover(response, by, seen.NewCombination);
        if (!explained && !seen.ConfirmedNow && seen.Times == 1)
        {
            explained = true;
            Log("Reach an emotion often enough and the file will show what it is worth.", TerminalScreen.Dim);
        }
        if (motion != null) motion.Emote(response.Plays);
        Reached?.Invoke(response, seen);
    }

    /// <summary>The first time that anything brings an emotion on is worth a pack of knowledge; the subject's sheet has what was seen.</summary>
    void Discover(Response response, Elicitation by, bool isNew)
    {
        float pack = by != null ? experiment.Discover(response.Emotion, by) : 0f;
        // As it was brought on just now, whatever the file calls it.
        string how = by == null ? "" : by.At.HasValue ? VoiceMap.Written(said) ?? by.Written : by.Written;
        if (pack > 0f)
        {
            UiSounds.Pack();
            Log(Loc.F("DISCOVERY: {0} by {1}. +{2} KNOWLEDGE.", Loc.T(EmotionCatalog.Name(response.Emotion)), how, FacilityUi.Num(pack)), TerminalScreen.White);
        }
        else if (isNew) Log(Loc.F("Elicited by: {0}. Noted.", how), TerminalScreen.Dim);
    }

    /// <summary>Its multipliers in a line: "KNOWLEDGE x1.5  AGGRESSION x1.5  POWER USE x1.1".</summary>
    static string Figures(Response r, bool confirmed)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var m in EmotionCatalog.Metrics) sb.Append(sb.Length > 0 ? "  " : "").Append(Loc.T(m.Name)).Append(" x").Append(EmotionCatalog.Figure(r.Of(m.Id, confirmed)));
        return sb.ToString();
    }

    void Log(string line, string color) { if (experiment.Screen != null) experiment.Screen.Log(line, color); }

    // ---------------------------------------------------------------- the terminal

    /// <summary>The status panel's word for it: the emotion and what it does to the data, or what is building up.</summary>
    public string StatusWord()
    {
        if (Felt != null)
        {
            string color = Scale(EmotionMetric.Aggression) switch { > 1.4f => TerminalScreen.Red, > 1f => TerminalScreen.Amber, _ => TerminalScreen.Green };
            string figure = ScpArchive.Confirmed(profile.Id, Felt.Emotion) ? "x" + EmotionCatalog.Figure(Scale(EmotionMetric.Knowledge)) : "x?";
            return $"<color={color}>{Loc.T(EmotionCatalog.Name(Felt.Emotion))}</color> {figure}";
        }
        if (Rising != null) return TerminalScreen.Meter(RisingBy, 8, TerminalScreen.Amber);
        return $"<color={TerminalScreen.Dim}>{Loc.Desk("NONE")}</color>";
    }

    /// <summary>How much of the subject's file is open, and how near the next fragment is.</summary>
    public string FileWord()
    {
        int percent = ScpArchive.Percent(profile.Id);
        if (percent >= 100) return $"<color={TerminalScreen.Green}>100%</color>";
        if (ScpArchive.Exhausted(profile.Id, experiment.Protocol)) return $"{percent}% <color={TerminalScreen.Dim}>{Loc.T("NO MORE HERE")}</color>";
        return $"{percent}% {TerminalScreen.Meter(ScpArchive.NextFragment(profile.Id, experiment.Protocol), 6)}";
    }

    // ---------------------------------------------------------------- the override panel

    /// <summary>Brings an emotion on at once; false unless a session runs.</summary>
    public bool Force(Emotion emotion)
    {
        if (!experiment.IsRunning) return false;
        var response = System.Array.Find(profile.Emotions, r => r.Emotion == emotion);
        if (response != null) sense.Force(response);
        return response != null;
    }
}
