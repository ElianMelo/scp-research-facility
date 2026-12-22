using System;
using UnityEngine;

/// <summary>
/// The subject fights back. While an experiment runs, what it does to the subject builds up
/// provocation (ExperimentController.Provocation, and Provoke for single events), and at a threshold
/// one of the subject's three interferences reaches into the control room (Anomaly, AnomalyInfo).
/// The operator stops the experiment, turns to the COUNTERMEASURE panel (behind the seat or beside it, by the layout), sets its dial and holds
/// ENGAGE; the right countermeasure clears it and the experiment may resume, a wrong one makes it
/// worse. Ignored, it escalates through three stages, faster while the experiment keeps running, and
/// then it takes the room: containment is lost, the run ends, and it takes over the whole screen: one
/// or two impossible cameras at a time, in the dark, with it staring into the lens, ending on its face
/// (HijackFeed). A glimpse of one of those shots flashes up at each worse stage. The control room's
/// effects are ControlRoomAnomalyFx.
/// </summary>
public class ContainmentInterference : MonoBehaviour
{
    [SerializeField] ExperimentController experiment;
    [SerializeField] ControlRoomAnomalyFx fx;
    [Tooltip("The countermeasure selector: one position per interference, in the room's order.")]
    [SerializeField] StepControl dial;
    [SerializeField] PushButton engage;
    [SerializeField] Light panelLamp;

    [Header("Onset")]
    [Tooltip("Seconds of the run's first session before anything can happen.")]
    [SerializeField] float graceSeconds = 8f;
    [Tooltip("Provocation needed for an interference, picked between these each time.")]
    [SerializeField] Vector2 threshold = new Vector2(0.8f, 1.3f);
    [Tooltip("Provocation per second of any running session, and more at full agitation.")]
    [SerializeField] float baseRate = 0.025f;
    [SerializeField] float agitationRate = 0.05f;
    [Tooltip("Seconds of running after an interference is cleared before the next can start.")]
    [SerializeField] Vector2 cooldown = new Vector2(15f, 25f);

    [Header("Escalation")]
    [Tooltip("Seconds of each stage while the experiment runs; twice as long while it is stopped.")]
    [SerializeField] float[] stageSeconds = { 9f, 9f, 8f };
    [Tooltip("Seconds ENGAGE is held for the countermeasure to fire.")]
    [SerializeField] float holdSeconds = 2.2f;
    [Tooltip("Seconds of escalation a wrong countermeasure adds.")]
    [SerializeField] float wrongPenalty = 6f;
    [Tooltip("Seconds from losing containment to the run report.")]
    [SerializeField] float takeoverSeconds = 11f;

    Anomaly[] options = new Anomaly[0];
    float[] charge = new float[0];
    float limit;
    float graceLeft, cooldownLeft;
    Anomaly active;
    float severity;
    int stage;
    float nextLine;
    string lastLine;
    bool engaging, wasHeld;
    float hold;
    bool lost;
    float tolerance;
    RunController run;
    HijackFeed hijack;

    /// <summary>The interference in the control room now, or None.</summary>
    public Anomaly Active => active;
    /// <summary>How far it has gone, 0 when it starts to 1 when it takes the room.</summary>
    public float Severity => severity;
    /// <summary>Its stage, 1 to 3, or 0 with none.</summary>
    public int Stage => stage;
    public bool Lost => lost;
    /// <summary>An interference is active or containment is lost: experiments can't start.</summary>
    public bool Blocking => active != Anomaly.None || lost;
    /// <summary>How far ENGAGE has been held, 0 to 1, while a countermeasure charges.</summary>
    public float Charging => engaging ? hold : 0f;
    public bool Engaging => engaging;
    /// <summary>The interference analysis node names the interference and its countermeasure on the terminal.</summary>
    public bool Identified => ResearchProgress.Has("f_analysis");
    public Anomaly[] Options => options;
    public Anomaly Selected => options.Length > 0 && dial != null ? options[Mathf.Clamp(dial.Index, 0, options.Length - 1)] : Anomaly.None;
    public ExperimentController Experiment => experiment;
    public Transform Panel => dial != null ? dial.transform : transform;

    /// <summary>This run's interferences: how many started and how many were cleared.</summary>
    public int Started { get; private set; }
    public int Cleared { get; private set; }

    /// <summary>The subject watches the camera while its interference lasts.</summary>
    public float MoodFloor => active != Anomaly.None ? 0.25f + 0.35f * severity : 0f;
    /// <summary>How badly the CRT picture breaks up (ControlRoomAnomalyFx).</summary>
    public float Glitch => fx != null ? fx.Glitch : 0f;

    public event Action<Anomaly> Began, Ended, TookOver;
    public event Action<Anomaly, int> StageChanged;
    /// <summary>A countermeasure fired: which, and whether it was the right one.</summary>
    public event Action<Anomaly, bool> CountermeasureFired;

    public void Configure(ExperimentController e, ControlRoomAnomalyFx effects, StepControl selector, PushButton button, Light lamp)
    {
        experiment = e; fx = effects; dial = selector; engage = button; panelLamp = lamp;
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
        hijack = GetComponent<HijackFeed>();
        if (hijack == null) hijack = gameObject.AddComponent<HijackFeed>();
        if (dial != null)
        {
            var names = new string[options.Length];
            for (int i = 0; i < options.Length; i++) names[i] = AnomalyInfo.Of(options[i]).Countermeasure;
            dial.Configure("COUNTERMEASURE", names, Mathf.Clamp(dial.Index, 0, Mathf.Max(0, names.Length - 1)), false);
        }
        if (panelLamp != null)
        {
            lampBead = panelLamp.GetComponentInChildren<Renderer>();
            SetLamp(Color.red, 0f);
        }
    }

    float TotalSeconds => stageSeconds[0] + stageSeconds[1] + stageSeconds[2];
    float HoldTime => holdSeconds * Mathf.Max(0.3f, 1f - tolerance);
    TerminalScreen Screen => experiment.Screen;
    bool RunOver => run != null && run.Over;

    void Update()
    {
        if (options.Length == 0) return;
        tolerance = Mathf.Clamp(ResearchProgress.Stat(UpgradeStat.InterferenceTolerance), 0f, 0.7f);
        UpdateLamp();
        if (lost || RunOver) { if (engaging) Abort(null); return; }

        float dt = Time.deltaTime;
        if (active == Anomaly.None)
        {
            if (experiment.IsRunning)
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
        UpdatePanel(dt);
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
        Screen.Log(Identified ? $"INTERFERENCE: {info.Title}. Countermeasure: {info.Countermeasure}." : "INTERFERENCE IN THE CONTROL ROOM. Source unidentified.", TerminalScreen.Red);
        Say(info.Stages[0][0], TerminalScreen.Amber);
        nextLine = Time.time + 3.5f;
        if (hijack != null) hijack.Warm();
        Began?.Invoke(anomaly);
        StageChanged?.Invoke(anomaly, 1);
    }

    // ---------------------------------------------------------------- escalation

    void Escalate(float dt)
    {
        float rate = (experiment.IsRunning ? 1f : 0.5f) * (1f - tolerance * 0.7f) / TotalSeconds;
        severity += dt * rate;
        int next = StageAt(severity);
        if (next != stage)
        {
            stage = next;
            var lines = AnomalyInfo.Of(active).Stages[stage - 1];
            Say(lines[0], stage == 3 ? TerminalScreen.Red : TerminalScreen.Amber);
            nextLine = Time.time + 3f;
            if (stage == 3) Screen.Log(experiment.IsRunning ? "Interference critical. STOP THE EXPERIMENT." : "Interference critical.", TerminalScreen.Red);
            StageChanged?.Invoke(active, stage);
            if (stage >= 2 && hijack != null) hijack.Glimpse(stage);
        }
        if (severity >= 1f) TakeOver();
    }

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

    void UpdatePanel(float dt)
    {
        bool held = engage != null && engage.Held && !engage.Sealed;
        if (held && !wasHeld) Press();
        wasHeld = held;
        if (!engaging) return;
        if (!held) { Abort("Countermeasure aborted. Hold ENGAGE until it fires."); return; }
        if (experiment.IsRunning) { Abort("INTERLOCK: the experiment was started."); return; }
        hold += dt / HoldTime;
        if (hold >= 1f) Fire();
    }

    void Press()
    {
        if (experiment.IsRunning)
        {
            Screen.Log("INTERLOCK: stop the experiment before engaging a countermeasure.", TerminalScreen.Amber);
            if (fx != null) fx.Refused();
            return;
        }
        if (active == Anomaly.None)
        {
            Screen.Log("No interference detected. Countermeasure not engaged.", TerminalScreen.Dim);
            if (fx != null) fx.Refused();
            return;
        }
        engaging = true;
        hold = 0f;
        Screen.Log($"Engaging {AnomalyInfo.Of(Selected).Countermeasure}. Hold.", TerminalScreen.Amber);
        if (fx != null) fx.Charge(true, HoldTime);
    }

    void Abort(string message)
    {
        engaging = false;
        hold = 0f;
        if (message != null) Screen.Log(message, TerminalScreen.Amber);
        if (fx != null) fx.Charge(false, 0f);
    }

    void Fire()
    {
        engaging = false;
        hold = 0f;
        if (fx != null) fx.Charge(false, 0f);
        var chosen = Selected;
        bool right = chosen == active;
        CountermeasureFired?.Invoke(chosen, right);
        var info = AnomalyInfo.Of(chosen);
        if (right) { Clear(); return; }

        Screen.Log($"{info.Countermeasure}: COUNTERMEASURE INEFFECTIVE.", TerminalScreen.Red);
        Screen.Log(AnomalyInfo.Of(active).Hint, TerminalScreen.White);
        severity = Mathf.Min(1f, severity + wrongPenalty / TotalSeconds);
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
        experiment.Soothe(0.15f);
        Screen.Log($"{info.Countermeasure}: {(Identified ? info.Title : "interference")} cleared.", TerminalScreen.Green);
        Screen.Log("Control room nominal. The experiment may resume.", TerminalScreen.Green);
        Ended?.Invoke(anomaly);
    }

    // ---------------------------------------------------------------- takeover

    void TakeOver()
    {
        if (lost) return;
        lost = true;
        engaging = false;
        var anomaly = active;
        string cause = $"CONTAINMENT LOST: {AnomalyInfo.Of(anomaly).Title}";
        experiment.LoseContainment(cause);
        if (run != null) run.BeginEnding(cause, takeoverSeconds);
        if (hijack != null) hijack.BeginTakeover(takeoverSeconds);
        TookOver?.Invoke(anomaly);
    }

    // ---------------------------------------------------------------- panel and terminal

    void UpdateLamp()
    {
        if (panelLamp == null) return;
        if (engaging) SetLamp(new Color(1f, 0.6f, 0.15f), 0.3f + hold * 1.2f);
        else if (active != Anomaly.None || lost)
        {
            float rate = stage >= 3 || lost ? 5f : stage == 2 ? 3f : 1.6f;
            SetLamp(new Color(1f, 0.12f, 0.06f), Time.time * rate % 1f < 0.5f ? 0.9f : 0f);
        }
        else SetLamp(new Color(1f, 0.12f, 0.06f), 0f);
    }

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    Renderer lampBead;
    MaterialPropertyBlock lampBlock;

    /// <summary>The lamp's light, and its glass bead (if it has one) lit to match: dull red glass when off.</summary>
    void SetLamp(Color color, float intensity)
    {
        panelLamp.color = color;
        panelLamp.intensity = intensity;
        if (lampBead == null) return;
        lampBlock ??= new MaterialPropertyBlock();
        float glow = Mathf.Clamp01(intensity / 0.9f);
        lampBlock.SetColor(BaseColorId, Color.Lerp(new Color(0.16f, 0.03f, 0.02f), color * 2f, glow));
        lampBead.SetPropertyBlock(lampBlock);
    }

    /// <summary>The operator's next step while an interference lasts, for the terminal; null with none.</summary>
    public string Objective()
    {
        if (lost) return $"<color={TerminalScreen.Red}>CONTAINMENT LOST.</color>";
        if (active == Anomaly.None) return null;
        var info = AnomalyInfo.Of(active);
        string what = Identified ? info.Title : "INTERFERENCE";
        if (experiment.IsRunning) return $"<color={TerminalScreen.Red}>> {what}. STOP THE EXPERIMENT.</color>";
        if (engaging) return $"<color={TerminalScreen.Amber}>> ENGAGING {AnomalyInfo.Of(Selected).Countermeasure} {TerminalScreen.Meter(hold, 12, TerminalScreen.Amber)}</color>";
        return Identified
            ? $"<color={TerminalScreen.Amber}>> {what}: set COUNTERMEASURE to {info.Countermeasure}, hold ENGAGE.</color>"
            : $"<color={TerminalScreen.Amber}>> {what}: pick a COUNTERMEASURE {(Office.Current != null ? Office.Current.PanelPlace : "on the panel")}, hold ENGAGE.</color>";
    }

    /// <summary>The status panel's word for the interference, or null with none.</summary>
    public string StatusWord()
    {
        if (lost) return $"<color={TerminalScreen.Red}>CONTAINMENT LOST</color>";
        if (active == Anomaly.None) return null;
        return $"<color={(stage >= 3 ? TerminalScreen.Red : TerminalScreen.Amber)}>INTERFERENCE {new string('!', stage)}</color>";
    }
}
