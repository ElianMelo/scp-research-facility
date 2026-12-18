using System.Text;
using UnityEngine;

/// <summary>
/// One experiment on one SCP, run from the operator's desk. Shared parts: the session (standby,
/// running, breach), the subject's agitation, the research data collected while recording, the
/// terminal overlay and log, and the subject twitching on camera as it gets agitated. Each room
/// subclasses it with its controls and simulation.
/// </summary>
public abstract class ExperimentController : MonoBehaviour
{
    protected enum Phase { Standby, Running, Breach }

    [Header("Identity")]
    [SerializeField] protected string camId = "CAM 02";
    [SerializeField] protected string chamberName = "EXPERIMENT CHAMBER";
    [SerializeField] protected string subjectId = "SCP-000";
    [SerializeField] protected string nickname = "";
    [SerializeField] protected string objectClass = "EUCLID";
    [SerializeField] protected string experimentName = "EXPERIMENT";
    [SerializeField] protected string sessionPrefix = "X";
    [TextArea]
    [SerializeField] protected string description = "";

    [Header("Scene")]
    [SerializeField] protected TerminalScreen screen;
    [Tooltip("The SCP in the chamber; it twitches and turns as it gets agitated.")]
    [SerializeField] protected Transform subjectModel;
    [SerializeField] protected CctvFeedCamera feedCamera;

    [Header("Containment")]
    [Tooltip("Seconds at full agitation before containment breaks.")]
    [SerializeField] float breachAfter = 5f;
    [SerializeField] float breachLockdown = 8f;

    protected Phase phase = Phase.Standby;
    protected float elapsed;
    protected float agitation;
    protected float data;
    protected bool recording = true;
    protected string session;

    float breachTimer;
    float lockdownLeft;
    float refreshAt;
    Vector3 subjectRestPosition;
    Quaternion subjectRestRotation;

    protected bool Running => phase == Phase.Running;

    public void ConfigureIdentity(string cam, string chamber, string subject, string nick, string objClass, string experiment, string prefix, string file)
    {
        camId = cam; chamberName = chamber; subjectId = subject; nickname = nick; objectClass = objClass;
        experimentName = experiment; sessionPrefix = prefix; description = file;
    }

    public void ConfigureScene(TerminalScreen terminal, Transform subject, CctvFeedCamera feed)
    {
        screen = terminal;
        subjectModel = subject;
        feedCamera = feed;
    }

    protected virtual void Start()
    {
        session = $"#{sessionPrefix}-{Random.Range(1000, 9999)}";
        if (subjectModel != null)
        {
            subjectRestPosition = subjectModel.localPosition;
            subjectRestRotation = subjectModel.localRotation;
        }
        if (feedCamera != null) screen.FeedFps = feedCamera.FramesPerSecond;
        screen.Log($"Session {session} initialized.");
        screen.Log($"{subjectId} containment verified.");
        screen.Log(StandbyHint, TerminalScreen.Amber);
        GameManager.OnGameStateChanged += OnGameStateChanged;
        screen.SetSubject(SubjectFile());
        Refresh();
    }

    protected virtual void OnDestroy()
    {
        GameManager.OnGameStateChanged -= OnGameStateChanged;
    }

    protected virtual void Update()
    {
        float dt = Time.deltaTime;
        switch (phase)
        {
            case Phase.Running:
                elapsed += dt;
                Simulate(dt);
                if (agitation >= 0.999f)
                {
                    breachTimer += dt;
                    if (breachTimer >= breachAfter) Breach();
                }
                else breachTimer = Mathf.Max(0f, breachTimer - dt);
                break;
            case Phase.Standby:
                Idle(dt);
                agitation = Mathf.MoveTowards(agitation, 0f, dt * 0.05f);
                break;
            case Phase.Breach:
                Idle(dt);
                lockdownLeft -= dt;
                if (lockdownLeft <= 0f) EndLockdown();
                break;
        }
        agitation = Mathf.Clamp01(agitation);
        AnimateSubject();
        screen.Recording = recording && phase == Phase.Running;
        float shake = phase == Phase.Breach ? 0.9f : Mathf.Pow(agitation, 2.5f) * 0.6f;
        screen.SetGlitch(shake);

        if (Time.unscaledTime >= refreshAt)
        {
            refreshAt = Time.unscaledTime + 0.12f;
            Refresh();
        }
    }

    // ---------------------------------------------------------------- session

    protected void StartSession()
    {
        if (phase != Phase.Standby) { if (phase == Phase.Breach) screen.Log("LOCKDOWN ACTIVE. Controls refused.", TerminalScreen.Red); return; }
        phase = Phase.Running;
        PowerOn();
        elapsed = 0f;
        data = 0f;
        screen.Log($"Experiment started: {experimentName}.", TerminalScreen.Green);
        OnSessionStarted();
    }

    protected void StopSession(string reason = "Experiment stopped.")
    {
        if (phase != Phase.Running) return;
        phase = Phase.Standby;
        PowerOff();
        screen.Log(reason);
        int earned = Mathf.FloorToInt(data);
        screen.Log($"Data archived: {earned} units.", TerminalScreen.Green);
        AwardKnowledge(earned);
        OnSessionStopped();
    }

    protected void ToggleSession()
    {
        if (phase == Phase.Running) StopSession();
        else StartSession();
    }

    protected void SetRecording(bool on)
    {
        recording = on;
        screen.Log(on ? "Data recording ON." : "Data recording OFF.", on ? null : TerminalScreen.Amber);
    }

    /// <summary>Emergency protocol: stop, reset the chamber, calm the subject.</summary>
    protected void Emergency()
    {
        screen.Log("EMERGENCY PROTOCOL ENGAGED.", TerminalScreen.Red);
        if (phase == Phase.Running) StopSession("Experiment aborted.");
        ResetEnvironment();
        agitation *= 0.4f;
    }

    void Breach()
    {
        phase = Phase.Breach;
        PowerOff();
        lockdownLeft = breachLockdown;
        breachTimer = 0f;
        data *= 0.5f;
        screen.Alert("CONTAINMENT BREACH");
        screen.Log($"{subjectId} CONTAINMENT BREACH.", TerminalScreen.Red);
        screen.Log("Lockdown engaged. Half the session data lost.", TerminalScreen.Red);
        ResetEnvironment();
        OnSessionStopped();
    }

    void EndLockdown()
    {
        phase = Phase.Standby;
        agitation = 0.35f;
        screen.Alert(null);
        screen.Log($"Lockdown lifted. {subjectId} recontained.", TerminalScreen.Amber);
        AwardKnowledge(Mathf.FloorToInt(data));
        data = 0f;
    }

    // ---------------------------------------------------------------- power

    /// <summary>
    /// Running a session draws on the battery: the first session starts the facility's research
    /// phase (GameManager), and the battery only drains while a session runs.
    /// </summary>
    void PowerOn()
    {
        var game = GameManager.Instance;
        if (game == null) return;
        game.DrainPaused = false;
        if (game.CurrentState != GameState.Research) game.TriggerResearchPhase();
    }

    void PowerOff()
    {
        if (GameManager.Instance != null) GameManager.Instance.DrainPaused = true;
    }

    /// <summary>The research phase ends when the battery is flat: close the session on it.</summary>
    void OnGameStateChanged(GameState state)
    {
        if (state == GameState.Research || phase != Phase.Running) return;
        screen.Log("BATTERY DEPLETED. Emitters offline.", TerminalScreen.Red);
        StopSession("Session closed on power loss.");
    }

    string PowerLine()
    {
        var values = GlobalValuesManager.Instance;
        if (values == null || values.MaxBattery <= 0) return "";
        float t = values.Battery / values.MaxBattery;
        string color = t <= 0.25f ? TerminalScreen.Red : t <= 0.5f ? TerminalScreen.Amber : TerminalScreen.Green;
        return $"\nPOWER: {TerminalScreen.Meter(t, 10, color)} {values.Battery:0}/{values.MaxBattery:0}";
    }

    /// <summary>Adds research data, if the session is running and recording.</summary>
    protected void Collect(float amount)
    {
        if (phase == Phase.Running && recording) data += amount;
    }

    /// <summary>Turns archived data into facility knowledge (the System prefab's GlobalValuesManager).</summary>
    void AwardKnowledge(int amount)
    {
        if (amount <= 0) return;
        if (GlobalValuesManager.Instance == null || InterfaceManager.Instance == null)
        {
            screen.Log("No link to facility records. Data not credited.", TerminalScreen.Amber);
            return;
        }
        GlobalValuesManager.Instance.AddKnowledge(amount);
        screen.Log($"+{amount} KNOWLEDGE credited.", TerminalScreen.Green);
    }

    /// <summary>
    /// Closes the session before the room is unloaded, so data from a run in progress (or from a
    /// lockdown still running) is credited rather than lost.
    /// </summary>
    public void ArchiveBeforeLeaving()
    {
        if (phase == Phase.Running) StopSession("Session closed: operator left the room.");
        else if (phase == Phase.Breach) { AwardKnowledge(Mathf.FloorToInt(data)); data = 0f; }
    }

    // ---------------------------------------------------------------- overlay

    void Refresh()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"<size=108%>{camId} - {chamberName}</size>");
        sb.AppendLine($"SUBJECT: {subjectId}");
        sb.AppendLine($"STATUS: {StatusWord()}");
        sb.AppendLine($"EXPERIMENT: {experimentName}");
        sb.AppendLine($"SESSION: {session}");
        sb.AppendLine($"TIME ELAPSED: {FormatTime(elapsed)}");
        sb.Append($"SYSTEM STATUS: {(phase == Phase.Breach ? $"<color={TerminalScreen.Red}>LOCKDOWN</color>" : $"<color={TerminalScreen.Green}>OPERATIONAL</color>")}");
        screen.SetHeader(sb.ToString());
        screen.SetFooter($"{subjectId}\nBEHAVIOUR: {BehaviourWord()}\nDATA: <color={TerminalScreen.Green}>{data:0.0}</color>{PowerLine()}");
        screen.SetReadout(ReadoutTitle, Readout());
    }

    string StatusWord() => phase switch
    {
        Phase.Breach => $"<color={TerminalScreen.Red}>BREACH</color>",
        Phase.Running => $"<color={TerminalScreen.Green}>UNDER TEST</color>",
        _ => $"<color={TerminalScreen.Green}>CONTAINED</color>",
    };

    protected string BehaviourWord()
    {
        if (phase == Phase.Breach) return $"<color={TerminalScreen.Red}>HOSTILE</color>";
        if (agitation > 0.8f) return $"<color={TerminalScreen.Red}>AGGRESSIVE</color>";
        if (agitation > 0.5f) return $"<color={TerminalScreen.Amber}>AGITATED</color>";
        if (agitation > 0.2f) return "ALERT";
        return "DORMANT";
    }

    protected string AgitationLine() =>
        $"AGITATION {TerminalScreen.Meter(agitation, 16, agitation > 0.8f ? TerminalScreen.Red : agitation > 0.5f ? TerminalScreen.Amber : TerminalScreen.Green)} {agitation * 100f:0}%";

    string SubjectFile()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"SUBJECT: {subjectId}");
        if (!string.IsNullOrEmpty(nickname)) sb.AppendLine($"NICKNAME: {nickname}");
        sb.AppendLine($"OBJECT CLASS: {objectClass}");
        sb.AppendLine();
        sb.Append($"<color={TerminalScreen.Dim}>{description}</color>");
        return sb.ToString();
    }

    protected static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
    }

    void AnimateSubject()
    {
        if (subjectModel == null) return;
        float a = phase == Phase.Breach ? 1f : agitation;
        float t = Time.time;
        float yaw = (Mathf.PerlinNoise(t * (0.4f + a * 2f), 1.3f) - 0.5f) * 50f * a;
        float jitter = a > 0.6f ? (Mathf.PerlinNoise(t * 18f, 7.7f) - 0.5f) * 0.05f * a : 0f;
        subjectModel.localRotation = subjectRestRotation * Quaternion.Euler(0f, yaw, 0f);
        subjectModel.localPosition = subjectRestPosition + new Vector3(jitter, 0f, jitter * 0.5f);
    }

    // ---------------------------------------------------------------- per experiment

    /// <summary>What to do to start, shown in the log at the start of the session.</summary>
    protected abstract string StandbyHint { get; }
    protected abstract string ReadoutTitle { get; }
    /// <summary>The experiment's readout panel (rich text, several lines).</summary>
    protected abstract string Readout();
    /// <summary>Advances the experiment while it runs.</summary>
    protected abstract void Simulate(float dt);
    /// <summary>The chamber settling back while nothing runs.</summary>
    protected virtual void Idle(float dt) { }
    /// <summary>Returns the chamber to safe conditions.</summary>
    protected virtual void ResetEnvironment() { }
    protected virtual void OnSessionStarted() { }
    protected virtual void OnSessionStopped() { }
}
