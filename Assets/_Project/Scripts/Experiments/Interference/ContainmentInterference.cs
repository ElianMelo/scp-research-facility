using System;
using UnityEngine;

/// <summary>
/// The subject fights back. While an experiment runs, what it does to the subject builds up
/// provocation (ExperimentController.Provocation, and Provoke for single events), and at a threshold
/// one of the subject's three interferences reaches into the control room (Anomaly, AnomalyInfo).
/// The operator stops the experiment, goes to the countermeasure station on the wall (behind the seat or
/// beside it, by the layout) and searches it for the setting that lets go of the room, which is hidden anew
/// every time (CountermeasureStation). Found, the subject's own countermeasure takes hold, it is cleared and
/// the experiment may resume; a handle that is forced and slips makes it worse. Ignored, it escalates
/// through three stages, faster while the experiment keeps running, and
/// then it takes the room: containment is lost, and the operator dies of it in the way the subject's file
/// has it (Ending). The control room's effects are ControlRoomAnomalyFx.
/// </summary>
public class ContainmentInterference : MonoBehaviour
{
    [SerializeField] ExperimentController experiment;
    [SerializeField] ControlRoomAnomalyFx fx;
    [Tooltip("The machine on the wall that clears an interference: the room's own.")]
    [SerializeField] CountermeasureStation station;

    [Header("Onset")]
    [Tooltip("Seconds of the run's first session before anything can happen.")]
    [SerializeField] float graceSeconds = 20f;
    [Tooltip("Provocation needed for an interference, picked between these each time.")]
    [SerializeField] Vector2 threshold = new Vector2(0.8f, 1.3f);
    [Tooltip("Provocation per second of any running session, and more at full agitation.")]
    [SerializeField] float baseRate = 0.025f;
    [SerializeField] float agitationRate = 0.05f;
    [Tooltip("Seconds of running after an interference is cleared before the next can start.")]
    [SerializeField] Vector2 cooldown = new Vector2(28f, 44f);

    [Header("Escalation")]
    [Tooltip("Seconds of each stage while the experiment runs.")]
    [SerializeField] float[] stageSeconds = { 9f, 9f, 8f };
    [Tooltip("How fast it grows while the experiment is stopped: there is a search to be made.")]
    [SerializeField, Range(0f, 1f)] float stoppedRate = 0.38f;
    [Tooltip("Seconds of escalation a handle that slipped adds.")]
    [SerializeField] float slipPenalty = 3.5f;

    Anomaly[] options = new Anomaly[0];
    float[] charge = new float[0];
    float limit;
    float graceLeft, cooldownLeft;
    Anomaly active;
    float severity;
    int stage;
    float nextLine;
    string lastLine;
    bool lost;
    float tolerance;
    RunController run;

    /// <summary>The interference in the control room now, or None.</summary>
    public Anomaly Active => active;
    /// <summary>How far it has gone, 0 when it starts to 1 when it takes the room.</summary>
    public float Severity => severity;
    /// <summary>Its stage, 1 to 3, or 0 with none.</summary>
    public int Stage => stage;
    public bool Lost => lost;
    /// <summary>An interference is active or containment is lost: experiments can't start.</summary>
    public bool Blocking => active != Anomaly.None || lost;
    /// <summary>How far the station's handle is holding it back at this moment, 0 to 1.</summary>
    public float Relief => station != null && !lost ? station.Relief : 0f;
    /// <summary>The interference analysis node names the interference on the terminal, and what woke it: where to begin looking.</summary>
    public bool Identified => ResearchProgress.Has("f_analysis");
    public Anomaly[] Options => options;
    public ExperimentController Experiment => experiment;
    public CountermeasureStation Station => station;
    public Transform Panel => station != null ? station.transform : transform;

    /// <summary>This run's interferences: how many started and how many were cleared.</summary>
    public int Started { get; private set; }
    public int Cleared { get; private set; }

    /// <summary>The subject watches the camera while its interference lasts.</summary>
    public float MoodFloor => active != Anomaly.None ? 0.25f + 0.35f * severity : 0f;
    /// <summary>How badly the CRT picture breaks up (ControlRoomAnomalyFx).</summary>
    public float Glitch => fx != null ? fx.Glitch : 0f;

    public event Action<Anomaly> Began, Ended, TookOver;
    public event Action<Anomaly, int> StageChanged;
    /// <summary>The station let go of the room: the interference's own countermeasure takes hold.</summary>
    public event Action<Anomaly> CountermeasureFired;
    /// <summary>The station's handle was forced and slipped.</summary>
    public event Action<Anomaly> Slipped;

    public void Configure(ExperimentController e, ControlRoomAnomalyFx effects, CountermeasureStation wall)
    {
        experiment = e; fx = effects; station = wall;
    }

    void Start()
    {
        if (experiment == null) experiment = GetComponent<ExperimentController>();
        if (experiment == null) { enabled = false; return; }
        options = experiment.Interferences ?? new Anomaly[0];
        charge = new float[options.Length];
        limit = UnityEngine.Random.Range(threshold.x, threshold.y);
        graceLeft = graceSeconds;
        run = FindFirstObjectByType<RunController>();
        if (station == null) return;
        station.Interlock = Interlock;
        station.Solved += OnSolved;
        station.Slipped += OnSlipped;
        station.Handle.Refused += _ => { if (fx != null) fx.Refused(); };
    }

    float TotalSeconds => stageSeconds[0] + stageSeconds[1] + stageSeconds[2];
    TerminalScreen Screen => experiment.Screen;
    bool RunOver => run != null && run.Over;

    void Update()
    {
        if (options.Length == 0) return;
        tolerance = Mathf.Clamp(ResearchProgress.Stat(UpgradeStat.InterferenceTolerance), 0f, 0.7f);
        if (lost || RunOver) return;

        float dt = Time.deltaTime;
        if (active == Anomaly.None)
        {
            // In training one comes when it is its turn (TrainingGuide).
            if (experiment.IsRunning && !TrainingRun.On)
            {
                if (graceLeft > 0f) graceLeft -= dt;
                else if (cooldownLeft > 0f) cooldownLeft -= dt;
                else Accumulate(dt);
            }
        }
        else
        {
            Escalate(dt);
            if (lost) return;
            RepeatLines();
        }
    }

    // ---------------------------------------------------------------- onset

    void Accumulate(float dt)
    {
        float scale = 1f - tolerance;
        float general = (baseRate + experiment.Agitation * agitationRate) / options.Length;
        float total = 0f;
        for (int i = 0; i < options.Length; i++)
        {
            charge[i] += dt * scale * (general + Mathf.Max(0f, experiment.Provocation(options[i])));
            total += charge[i];
        }
        if (total >= limit) Begin(Pick());
    }

    /// <summary>What the experiment just did to the subject: an amount of provocation towards one of its interferences.</summary>
    public void Provoke(Anomaly anomaly, float amount)
    {
        if (active != Anomaly.None || lost || amount <= 0f) return;
        int i = Array.IndexOf(options, anomaly);
        if (i >= 0) charge[i] += amount * (1f - tolerance);
    }

    /// <summary>The interference the experiment provoked most, more or less: drawn with its share of the provocation as the odds.</summary>
    Anomaly Pick()
    {
        float total = 0f;
        foreach (var c in charge) total += c;
        float r = UnityEngine.Random.value * total;
        for (int i = 0; i < options.Length; i++)
        {
            r -= charge[i];
            if (r <= 0f) return options[i];
        }
        return options[options.Length - 1];
    }

    /// <summary>Starts an interference now (the O5 override's test row); None picks one of the room's.</summary>
    public bool Trigger(Anomaly anomaly = Anomaly.None)
    {
        if (options.Length == 0 || active != Anomaly.None || lost || RunOver) return false;
        Begin(anomaly == Anomaly.None ? options[UnityEngine.Random.Range(0, options.Length)] : anomaly);
        return true;
    }

    void Begin(Anomaly anomaly)
    {
        active = anomaly;
        severity = 0f;
        stage = 1;
        Started++;
        for (int i = 0; i < charge.Length; i++) charge[i] *= 0.25f;
        limit = UnityEngine.Random.Range(threshold.x, threshold.y);
        var info = AnomalyInfo.Of(anomaly);
        // Hidden now, by what the chamber is doing now.
        string lean = null;
        if (station != null)
        {
            station.Arm(experiment, tolerance, Cleared);
            lean = station.Lean(experiment);
        }
        Screen.Log(Identified ? Loc.F("INTERFERENCE: {0}.", Loc.T(info.Title)) : "INTERFERENCE IN THE CONTROL ROOM. Source unidentified.", TerminalScreen.Red);
        if (Identified && lean != null) Screen.Log(Loc.F("ANALYSIS: it woke on {0}. Begin away from that.", lean), TerminalScreen.White);
        // What to do there, the first time in a run.
        if (station != null && Started == 1) Screen.Log(Loc.F("Station {0}: {1}.", Loc.T(station.Procedure), Loc.T(station.Task)), TerminalScreen.White);
        Say(info.Stages[0][0], TerminalScreen.Amber);
        nextLine = Time.time + 3.5f;
        Began?.Invoke(anomaly);
        StageChanged?.Invoke(anomaly, 1);
    }

    // ---------------------------------------------------------------- escalation

    void Escalate(float dt)
    {
        float rate = (experiment.IsRunning ? 1f : stoppedRate) * (1f - tolerance * 0.7f) / TotalSeconds;
        // It can't grow against a handle that is giving.
        if (station != null) rate *= 1f - station.Breather;
        severity = Mathf.Min(Furthest, severity + dt * rate);
        int next = StageAt(severity);
        if (next != stage)
        {
            stage = next;
            var lines = AnomalyInfo.Of(active).Stages[stage - 1];
            Say(lines[0], stage == 3 ? TerminalScreen.Red : TerminalScreen.Amber);
            nextLine = Time.time + 3f;
            if (stage == 3) Screen.Log(experiment.IsRunning ? "Interference critical. STOP THE EXPERIMENT." : "Interference critical.", TerminalScreen.Red);
            StageChanged?.Invoke(active, stage);
        }
        if (severity >= 1f) TakeOver();
    }

    /// <summary>In training it stops short of its last stage, and never takes the room.</summary>
    static float Furthest => TrainingRun.On ? 0.6f : 1f;

    int StageAt(float s)
    {
        float total = TotalSeconds;
        return s < stageSeconds[0] / total ? 1 : s < (stageSeconds[0] + stageSeconds[1]) / total ? 2 : 3;
    }

    /// <summary>The stage's lines come back to the log every few seconds, more often as it worsens.</summary>
    void RepeatLines()
    {
        if (Time.time < nextLine) return;
        var lines = AnomalyInfo.Of(active).Stages[stage - 1];
        string line = lines[UnityEngine.Random.Range(0, lines.Length)];
        if (line == lastLine && lines.Length > 1) line = lines[(Array.IndexOf(lines, line) + 1) % lines.Length];
        Say(line, stage == 3 ? TerminalScreen.Red : TerminalScreen.Amber);
        nextLine = Time.time + (stage == 1 ? UnityEngine.Random.Range(5f, 7f) : stage == 2 ? UnityEngine.Random.Range(3.5f, 5f) : UnityEngine.Random.Range(2f, 3f));
    }

    void Say(string line, string color)
    {
        lastLine = line;
        Screen.Log(line, color);
    }

    // ---------------------------------------------------------------- countermeasure

    /// <summary>Why the station's handle won't be pulled, or null.</summary>
    string Interlock()
    {
        if (lost || RunOver) return Loc.T("NO POWER");
        if (experiment.IsRunning)
        {
            Screen.Log("INTERLOCK: stop the experiment before using the countermeasure station.", TerminalScreen.Amber);
            return Loc.T("INTERLOCK. STOP THE EXPERIMENT");
        }
        return active == Anomaly.None ? Loc.T("NOTHING TO CLEAR") : null;
    }

    void OnSolved()
    {
        if (active == Anomaly.None || lost) return;
        CountermeasureFired?.Invoke(active);
        Clear();
    }

    /// <summary>Clears it without the station: somebody has given up on that step of the training.</summary>
    public void Dismiss()
    {
        if (active != Anomaly.None && !lost) Clear();
    }

    /// <summary>Forced against its stop: it costs time, and the room gets it back. What was learnt still holds.</summary>
    void OnSlipped(string fault)
    {
        if (active == Anomaly.None || lost) return;
        Screen.Log($"{Loc.F("{0}: the handle slipped.", Loc.T(station.Procedure))} {fault}", TerminalScreen.Red);
        severity = Mathf.Min(Furthest, severity + slipPenalty / TotalSeconds);
        Slipped?.Invoke(active);
    }

    void Clear()
    {
        var anomaly = active;
        var info = AnomalyInfo.Of(anomaly);
        active = Anomaly.None;
        severity = 0f;
        stage = 0;
        Cleared++;
        cooldownLeft = UnityEngine.Random.Range(cooldown.x, cooldown.y) * (1f + tolerance);
        string found = station == null ? "" : Loc.F("{0} FOUND. Pulls: {1}.", Loc.T(station.Procedure), station.Tests) + " ";
        if (station != null) station.Disarm();
        experiment.Soothe(0.15f);
        Screen.Log(found + Loc.F("{0} holding. {1} cleared.", Loc.T(info.Countermeasure), Loc.T(Identified ? info.Title : "INTERFERENCE")), TerminalScreen.Green);
        if (Identified) Screen.Log(info.Hint, TerminalScreen.White);
        Screen.Log("Control room nominal. The experiment may resume.", TerminalScreen.Green);
        Ended?.Invoke(anomaly);
    }

    // ---------------------------------------------------------------- takeover

    void TakeOver()
    {
        if (lost) return;
        lost = true;
        if (station != null) station.Disarm();
        Lose(active, $"CONTAINMENT LOST: {AnomalyInfo.Of(active).Title}");
    }

    /// <summary>What a run was lost to when no interference took it: its subject was left to go all the way up.</summary>
    public const string OutOfHand = "CONTAINMENT LOST: AGITATION AT 100%";

    /// <summary>
    /// The subject's agitation is at 100 % (ExperimentController): it breaks out there and then, whatever else it was up to in
    /// the control room. A run that is already ending is left to end.
    /// </summary>
    public void Overrun()
    {
        if (lost || RunOver) return;
        lost = true;
        if (station != null) station.Disarm();
        Screen.Log(Loc.F("{0} CONTAINMENT BREACH.", experiment.SubjectId), TerminalScreen.Red);
        Lose(active, OutOfHand);
    }

    void Lose(Anomaly anomaly, string cause)
    {
        experiment.LoseContainment(cause);
        TookOver?.Invoke(anomaly);
        // The ending says when it is over; without one the report comes by itself.
        bool shown = Ending.Begin(experiment, run, cause);
        if (run != null) run.BeginEnding(cause, shown ? 600f : 1.5f);
    }

    /// <summary>Containment is lost now, to this interference or to one of the subject's own (the O5 override's cutscene button).</summary>
    public bool LoseNow(Anomaly anomaly = Anomaly.None)
    {
        if (options.Length == 0 || lost || RunOver) return false;
        if (active == Anomaly.None) Begin(anomaly == Anomaly.None ? options[UnityEngine.Random.Range(0, options.Length)] : anomaly);
        severity = 1f;
        TakeOver();
        return true;
    }

    // ---------------------------------------------------------------- terminal

    /// <summary>The operator's next step while an interference lasts, for the terminal; null with none.</summary>
    public string Objective()
    {
        if (lost) return Ending.Forgotten ? null : Ending.Relief ? $"<color={TerminalScreen.Green}>> {Loc.T("Stay in your seat. Relief is on its way.")}</color>" : $"<color={TerminalScreen.Red}>{Loc.T("CONTAINMENT LOST")}.</color>";
        if (active == Anomaly.None) return null;
        string what = Loc.T(Identified ? AnomalyInfo.Of(active).Title : "INTERFERENCE");
        if (experiment.IsRunning) return $"<color={TerminalScreen.Red}>> {what}. {Loc.T("STOP THE EXPERIMENT.")}</color>";
        if (station == null) return $"<color={TerminalScreen.Amber}>> {what}.</color>";
        string place = Office.Current != null ? Office.Current.PanelPlace : "on the wall";
        return $"<color={TerminalScreen.Amber}>> {what}. {Loc.F("Station {0}, {1}.", Loc.T(station.Procedure), Loc.T(place))}</color>";
    }

    /// <summary>The status panel's word for the interference, or null with none.</summary>
    public string StatusWord()
    {
        if (lost) return Ending.Relief || Ending.Forgotten ? $"<color={TerminalScreen.Green}>{Loc.T("CONTAINED")}</color>" : $"<color={TerminalScreen.Red}>{Loc.Desk("CONTAINMENT LOST")}</color>";
        if (active == Anomaly.None) return null;
        return $"<color={(stage >= 3 ? TerminalScreen.Red : TerminalScreen.Amber)}>{Loc.T("INTERFERENCE")} {new string('!', stage)}</color>";
    }
}
