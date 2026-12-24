using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// One protocol run from the operator's desk on whichever subject the scheduler put in the chamber
/// (Loadout): every subject's model stands in the chamber and the chosen one is switched on. Shared
/// parts: the session (standby, running, breach), the subject's agitation, the research data
/// collected while recording, the terminal overlay and log, and the subject twitching on camera as it
/// gets agitated. Each room subclasses it with its controls and simulation, and reports what it does
/// to the subject as stimuli (Sense, Jolt); the subject's profile (SubjectCatalog) turns them into
/// agitation and into provocation of its interferences, and combinations of them into what it feels
/// (SubjectEmotions).
/// </summary>
public abstract class ExperimentController : MonoBehaviour
{
    /// <summary>Lost: an interference took the control room (ContainmentInterference); nothing runs again this run.</summary>
    protected enum Phase { Standby, Running, Breach, Lost }

    [Header("Protocol")]
    [SerializeField] protected Protocol protocol;
    [Tooltip("Every subject's model in the chamber, by SubjectId; the one in the loadout is switched on, the rest off.")]
    [SerializeField] Transform[] subjectModels = new Transform[0];

    [Header("Identity (set from the catalog when the room loads)")]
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
    bool subjectMotion;

    ContainmentInterference interference;
    ControlFaults faults;
    SubjectEmotions emotions;
    SubjectProfile profile;
    // This frame's continuous stimuli (Sense), and agitation from one-offs (Jolt) not yet applied.
    readonly float[] levels = new float[SubjectCatalog.StimulusCount];
    float pendingAgitation;
    bool newPairing;

    protected bool Running => phase == Phase.Running;
    /// <summary>
    /// How stirred up the subject is, 0 to 1: its agitation, or 1 in a breach. While its interference
    /// lasts it is at least alert, watching the camera. SubjectMotion moves it by this.
    /// </summary>
    public float Mood => phase == Phase.Breach || phase == Phase.Lost ? 1f : Mathf.Max(agitation, interference != null ? interference.MoodFloor : 0f);
    public float Agitation => agitation;
    public bool IsRunning => phase == Phase.Running;
    public bool InBreach => phase == Phase.Breach;
    public bool ContainmentLost => phase == Phase.Lost;
    public Transform Subject => subjectModel;
    public TerminalScreen Screen => screen;
    public CctvFeedCamera FeedCamera => feedCamera;
    public ContainmentInterference Interference => interference;
    /// <summary>The desk's controls failing under the subject.</summary>
    public ControlFaults Faults => faults;
    /// <summary>What the subject feels, and what that does to the run.</summary>
    public SubjectEmotions Emotions => emotions;
    /// <summary>
    /// The controls the subject can spoil, a row of keys together: never what stops the experiment,
    /// makes the chamber safe or answers an interference.
    /// </summary>
    public virtual System.Collections.Generic.IEnumerable<PanelControl[]> Fallible { get { yield break; } }
    public string CamId => camId;
    /// <summary>The chamber's name, in English as in the tables: show it through Loc.T.</summary>
    public string ChamberName => chamberName;
    public string SubjectId => subjectId;
    public string SessionId => session;
    public Protocol Protocol => protocol;
    /// <summary>The protocol's name, in English as in the tables: show it through Loc.T.</summary>
    public string ProtocolName => experimentName;
    /// <summary>The subject in the chamber: the loadout's once the room has loaded, else the protocol's partner.</summary>
    public SubjectProfile Profile => profile ?? SubjectCatalog.Of(Loadout.For(protocol));
    /// <summary>Every subject's model in the chamber, by SubjectId.</summary>
    public System.Collections.Generic.IReadOnlyList<Transform> SubjectModels => subjectModels;
    /// <summary>This run archived the pairing's first session: its data counted double.</summary>
    public bool NewPairingThisRun { get; private set; }
    /// <summary>Data collected in the running session (or kept through a lockdown), not yet archived.</summary>
    public float UnarchivedData => phase == Phase.Standby ? 0f : data;

    /// <summary>Session events, for the chamber effects (ChamberVfx).</summary>
    public event System.Action SessionStarted, SessionStopped, Breached, LockdownLifted;
    /// <summary>Something was just done to the subject, and how much of it: SubjectMotion answers with its body.</summary>
    public event System.Action<Stimulus, float> Jolted;
    /// <summary>Archived data was credited: the raw data and the knowledge it became after bonuses.</summary>
    public event System.Action<int, int> Credited;

    // Research-grid figures, refreshed whenever the grid changes.
    float dataMultiplier = 1f;
    float agitationScale = 1f;

    /// <summary>The room's protocol and every subject's model in its chamber (by SubjectId).</summary>
    public void ConfigureProtocol(Protocol p, Transform[] models)
    {
        protocol = p;
        subjectModels = models;
        ApplyIdentity(SubjectCatalog.Of(p).Partner);
    }

    public void ConfigureScene(TerminalScreen terminal, Transform subject, CctvFeedCamera feed)
    {
        screen = terminal;
        subjectModel = subject;
        feedCamera = feed;
    }

    protected virtual void Awake()
    {
        interference = GetComponent<ContainmentInterference>();
        faults = gameObject.AddComponent<ControlFaults>();
        faults.Configure(this);
        PlaceSubject(Loadout.For(protocol));
        gameObject.AddComponent<PrintedLetters>();
        emotions = gameObject.AddComponent<SubjectEmotions>();
        emotions.Configure(this);
    }

    /// <summary>
    /// Switches on the chosen subject's model in the chamber and the rest off, and takes its file.
    /// Runs before anything else starts, so the chamber effects, the interference rig and the
    /// close-up all find the subject actually in the room.
    /// </summary>
    void PlaceSubject(SubjectId id)
    {
        if ((int)id >= subjectModels.Length || subjectModels[(int)id] == null)
        {
            // A scene built before every subject stood in it: it holds its partner only.
            if (subjectModels.Length > 0) Debug.LogWarning($"No {SubjectCatalog.Of(id).Designation} model in this chamber; rebuild the experiment scenes.");
            id = SubjectCatalog.Of(protocol).Partner;
        }
        for (int i = 0; i < subjectModels.Length; i++)
            if (subjectModels[i] != null) subjectModels[i].gameObject.SetActive(i == (int)id);
        if ((int)id < subjectModels.Length && subjectModels[(int)id] != null) subjectModel = subjectModels[(int)id];
        ApplyIdentity(id);
        profile = SubjectCatalog.Of(id);
        newPairing = ResearchProgress.Sessions(id, protocol) == 0;
    }

    void ApplyIdentity(SubjectId id)
    {
        var p = SubjectCatalog.Of(protocol);
        var s = SubjectCatalog.Of(id);
        camId = p.Cam; chamberName = p.Chamber; experimentName = p.Name; sessionPrefix = p.Prefix;
        subjectId = s.Designation; nickname = s.Nickname; objectClass = s.ObjectClass; description = s.File;
    }

    protected virtual void Start()
    {
        session = $"#{sessionPrefix}-{Random.Range(1000, 9999)}";
        if (subjectModel != null)
        {
            subjectRestPosition = subjectModel.localPosition;
            subjectRestRotation = subjectModel.localRotation;
            subjectMotion = subjectModel.GetComponent<SubjectMotion>() != null;
        }
        if (feedCamera != null) screen.FeedFps = feedCamera.FramesPerSecond;
        screen.Log(Loc.F("Session {0} initialized.", session));
        screen.Log(Loc.F("{0} containment verified. Protocol: {1}.", subjectId, Loc.T(experimentName)));
        if (newPairing) screen.Log(Loc.F("No session of {0} in {1} on file. The first one archived counts double.", subjectId, Loc.T(experimentName)), TerminalScreen.Amber);
        GameManager.OnGameStateChanged += OnGameStateChanged;
        ResearchProgress.Changed += OnResearchChanged;
        ApplyResearchGrid();
        int unfitted = FindObjectsByType<PanelControl>(FindObjectsSortMode.None).Count(c => c.Sealed);
        if (unfitted > 0) screen.Log(Loc.F("Desk controls not fitted: {0}. The research grid authorizes them.", unfitted), TerminalScreen.Dim);
        screen.Log(StandbyHint, TerminalScreen.Amber);
        Refresh();
    }

    protected virtual void OnDestroy()
    {
        GameManager.OnGameStateChanged -= OnGameStateChanged;
        ResearchProgress.Changed -= OnResearchChanged;
    }

    // ---------------------------------------------------------------- research grid

    void OnResearchChanged() => ApplyResearchGrid();

    /// <summary>Reads the research grid: seals the controls not yet authorized and sets the bonuses.</summary>
    void ApplyResearchGrid()
    {
        dataMultiplier = 1f + ResearchProgress.Stat(UpgradeStat.DataRate) + ResearchProgress.Stat(DataStat);
        agitationScale = Mathf.Max(0.3f, 1f - ResearchProgress.Stat(UpgradeStat.AgitationReduction));
        fittedNow = 0;
        ApplyResearch();
        if (fittedNow > 0) screen.Log(Loc.F("New controls fitted to the desk: {0}.", fittedNow), TerminalScreen.Green);
    }

    int fittedNow;

    /// <summary>
    /// Keeps a control off the desk until a node is authorized; returns whether it is missing.
    /// Authorized mid-run, it is fitted there and then.
    /// </summary>
    protected bool Seal(PanelControl control, string node)
    {
        bool locked = !ResearchProgress.Has(node);
        if (control != null)
        {
            if (control.Sealed && !locked) fittedNow++;
            control.SetSealed(locked);
        }
        return locked;
    }

    /// <summary>Keeps zones of a selector off the desk until their node is authorized, and moves the selection off a missing zone.</summary>
    protected void SealZones(ZoneSelector selector, params (int zone, string node)[] zones)
    {
        if (selector == null) return;
        foreach (var (zone, node) in zones) Seal(selector.Zone(zone), node);
        if (!selector.Zone(selector.Selected).Sealed)
            return;
        for (int i = 0; i < selector.Count; i++)
            if (!selector.Zone(i).Sealed) { selector.Select(i, true); break; }
    }

    /// <summary>The room's own data bonus in the research grid.</summary>
    protected virtual UpgradeStat DataStat => UpgradeStat.None;

    /// <summary>Seals the room's controls by the research grid and reads its room-specific upgrades.</summary>
    protected virtual void ApplyResearch() { }

    protected virtual void Update()
    {
        float dt = Time.deltaTime;
        switch (phase)
        {
            case Phase.Running:
                elapsed += dt;
                float calm = agitation;
                System.Array.Clear(levels, 0, levels.Length);
                Simulate(dt);
                emotions.Tick(dt, levels, recording);
                React(dt);
                agitation += pendingAgitation;
                pendingAgitation = 0f;
                // Sedatives slow every rise in agitation; what it feels makes it quicker or slower to rise, and stirs or calms it by itself.
                if (agitation > calm) agitation = calm + (agitation - calm) * agitationScale * emotions.Scale(EmotionMetric.Aggression);
                agitation += emotions.Stirring * dt;
                Remark(calm);
                if (agitation >= 0.999f)
                {
                    breachTimer += dt;
                    if (breachTimer >= breachAfter + ResearchProgress.Stat(UpgradeStat.BreachTolerance)) Breach();
                }
                else breachTimer = Mathf.Max(0f, breachTimer - dt);
                break;
            case Phase.Standby:
                pendingAgitation = 0f;
                Idle(dt);
                agitation = Mathf.MoveTowards(agitation, 0f, dt * 0.05f);
                break;
            case Phase.Breach:
                Idle(dt);
                lockdownLeft -= dt;
                if (lockdownLeft <= 0f) EndLockdown();
                break;
            case Phase.Lost:
                Idle(dt);
                break;
        }
        agitation = Mathf.Clamp01(agitation);
        AnimateSubject();
        screen.Recording = recording && phase == Phase.Running;
        float shake = phase == Phase.Breach ? 0.9f : Mathf.Pow(agitation, 2.5f) * 0.6f;
        if (interference != null) shake = Mathf.Max(shake, interference.Glitch);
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
        if (phase != Phase.Standby)
        {
            if (phase == Phase.Breach) screen.Log("LOCKDOWN ACTIVE. Controls refused.", TerminalScreen.Red);
            if (phase != Phase.Running) OnStartRefused();
            return;
        }
        // The control room has to be cleared before the chamber is worked again.
        if (interference != null && interference.Blocking)
        {
            screen.Log("INTERFERENCE IN THE CONTROL ROOM. Clear it at the countermeasure station first.", TerminalScreen.Red);
            OnStartRefused();
            return;
        }
        phase = Phase.Running;
        PowerOn();
        elapsed = 0f;
        data = 0f;
        pendingAgitation = 0f;
        System.Array.Clear(levels, 0, levels.Length);
        screen.Log(Loc.F("Experiment started: {0}.", Loc.T(experimentName)), TerminalScreen.Green);
        OnSessionStarted();
        SessionStarted?.Invoke();
    }

    /// <summary>Ends the session and archives its data. The reason is for the log, in English.</summary>
    protected void StopSession(string reason = "Experiment stopped.")
    {
        if (phase != Phase.Running) return;
        phase = Phase.Standby;
        PowerOff();
        screen.Log(reason);
        int earned = Mathf.FloorToInt(data);
        screen.Log(Loc.F("Data archived: {0} units.", earned), TerminalScreen.Green);
        AwardKnowledge(earned);
        OnSessionStopped();
        SessionStopped?.Invoke();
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
        float drills = ResearchProgress.Stat(UpgradeStat.LockdownReduction);
        lockdownLeft = Mathf.Max(2f, breachLockdown - drills);
        breachTimer = 0f;
        float kept = Mathf.Min(0.9f, 0.5f + drills * 0.05f);
        data *= kept;
        screen.Alert("CONTAINMENT BREACH");
        screen.Log(Loc.F("{0} CONTAINMENT BREACH.", subjectId), TerminalScreen.Red);
        screen.Log(Loc.F("Lockdown engaged. {0}% of the session data lost.", $"{(1f - kept) * 100f:0}"), TerminalScreen.Red);
        ResetEnvironment();
        OnSessionStopped();
        Breached?.Invoke();
    }

    /// <summary>
    /// An interference took the control room (ContainmentInterference): the session is cut off with
    /// half its data, the power goes, and nothing runs again this run.
    /// </summary>
    public void LoseContainment(string cause)
    {
        if (phase == Phase.Lost) return;
        bool wasRunning = phase == Phase.Running;
        phase = Phase.Lost;
        PowerOff();
        screen.Alert("CONTAINMENT LOST");
        screen.Log($"{Loc.Parts(cause)}.", TerminalScreen.Red);
        if (wasRunning || data > 0f)
        {
            data *= 0.5f;
            screen.Log("Session cut off. Half of its data recovered.", TerminalScreen.Red);
            AwardKnowledge(Mathf.FloorToInt(data));
        }
        data = 0f;
        ResetEnvironment();
        OnSessionStopped();
        if (wasRunning) SessionStopped?.Invoke();
    }

    /// <summary>Calms the subject (a countermeasure that worked).</summary>
    public void Soothe(float amount) => agitation = Mathf.Max(0f, agitation - amount);

    void EndLockdown()
    {
        phase = Phase.Standby;
        agitation = 0.35f;
        screen.Alert(null);
        screen.Log(Loc.F("Lockdown lifted. {0} recontained.", subjectId), TerminalScreen.Amber);
        AwardKnowledge(Mathf.FloorToInt(data));
        data = 0f;
        LockdownLifted?.Invoke();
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

    string PowerValue()
    {
        var values = GlobalValuesManager.Instance;
        if (values == null || values.MaxBattery <= 0) return $"<color={TerminalScreen.Dim}>--</color>";
        float t = values.Battery / values.MaxBattery;
        string color = t <= 0.25f ? TerminalScreen.Red : t <= 0.5f ? TerminalScreen.Amber : TerminalScreen.Green;
        return $"{TerminalScreen.Meter(t, 6, color)} {values.Battery:0}/{values.MaxBattery:0}";
    }

    /// <summary>Adds research data, if the session is running and recording: less while controls are out, and by what the subject feels.</summary>
    protected void Collect(float amount)
    {
        if (phase == Phase.Running && recording) data += amount * dataMultiplier * faults.DataScale * emotions.Scale(EmotionMetric.Knowledge);
    }

    /// <summary>
    /// Turns archived data into facility knowledge (the System prefab's GlobalValuesManager). The first
    /// session of a pairing of subject and protocol to go on file counts double.
    /// </summary>
    void AwardKnowledge(int amount)
    {
        if (amount <= 0) return;
        var p = Profile;
        float pairing = 0f;
        if (ResearchProgress.Sessions(p.Id, protocol) == 0)
        {
            pairing = 1f;
            NewPairingThisRun = true;
            screen.Log(Loc.F("NEW PAIRING ON FILE: {0} / {1}. Data counted double.", subjectId, Loc.T(experimentName)), TerminalScreen.Amber);
        }
        ResearchProgress.RecordSession(p.Id, protocol);
        int credited = Mathf.RoundToInt(amount * (1f + pairing + ResearchProgress.Stat(UpgradeStat.KnowledgeBonus)));
        ResearchProgress.AddKnowledge(credited);
        screen.Log(credited > amount ? Loc.F("+{0} KNOWLEDGE credited ({1} data, +{2} bonus).", credited, amount, credited - amount) : Loc.F("+{0} KNOWLEDGE credited.", credited), TerminalScreen.Green);
        Credited?.Invoke(amount, credited);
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

    /// <summary>
    /// Fills the terminal: the feed overlay (camera, subject and what it is doing), the status
    /// panel (session, data, power, knowledge), the readout and the operator's next step.
    /// </summary>
    void Refresh()
    {
        screen.SetHeader($"{camId} - {Loc.T(chamberName)}\n<size=80%><color={TerminalScreen.Dim}>{Loc.T("EXPERIMENT")}</color> {Loc.T(experimentName)}</size>");
        screen.SetFooter($"{subjectId}  {BehaviourWord()}");

        const string dim = TerminalScreen.Dim;
        string lockdown = phase == Phase.Breach ? $"  <color={TerminalScreen.Red}>{Mathf.CeilToInt(lockdownLeft)}s</color>" : "";
        var sb = new StringBuilder();
        sb.AppendLine($"<color={ClassColor()}>{subjectId} // {Loc.T(objectClass)}</color>");
        sb.AppendLine($"<color={dim}>{Loc.T("STATUS")}</color><pos=44%>{StatusWord()}{lockdown}");
        sb.AppendLine($"<color={dim}>{Loc.T("ELAPSED")}</color><pos=44%>{FormatTime(elapsed)}");
        sb.AppendLine($"<color={dim}>{Loc.T("DATA")}</color><pos=44%><color={TerminalScreen.White}>{data:0.0}</color>{(phase == Phase.Running && !recording ? $" <color={TerminalScreen.Amber}>{Loc.T("NOT REC")}</color>" : "")}{(faults.Count > 0 ? $" <color={TerminalScreen.Red}>x{faults.DataScale:0.0} {Loc.T("FAULT")}</color>" : "")}");
        sb.AppendLine($"<color={dim}>{Loc.T("POWER")}</color><pos=44%>{PowerValue()}");
        sb.AppendLine($"<color={dim}>{Loc.T("KNOWLEDGE")}</color><pos=44%>{GlobalValuesManager.TotalKnowledge:0}");
        sb.AppendLine($"<color={dim}>{Loc.T("EMOTION")}</color><pos=44%>{emotions.StatusWord()}");
        sb.Append($"<color={dim}>{Loc.T("FILE")}</color><pos=44%>{emotions.FileWord()}");
        screen.SetStatus(sb.ToString());

        string objective = (interference != null ? interference.Objective() : null) ?? (phase == Phase.Breach || phase == Phase.Lost ? null : faults.Objective()) ?? phase switch
        {
            Phase.Breach => $"<color={TerminalScreen.Red}>{Loc.F("LOCKDOWN. Controls refused until {0} is recontained.", subjectId)}</color>",
            Phase.Lost => $"<color={TerminalScreen.Red}>{Loc.T("CONTAINMENT LOST")}.</color>",
            Phase.Running => $"<color={TerminalScreen.Green}>> {Loc.T(RunningHint)}</color>",
            _ => $"<color={TerminalScreen.Amber}>> {Loc.T(StandbyHint)}</color>",
        };
        screen.SetReadout(Loc.T(ReadoutTitle), Readout(), objective);
    }

    string ClassColor() => objectClass switch
    {
        "KETER" => TerminalScreen.Red,
        "EUCLID" => TerminalScreen.Amber,
        _ => TerminalScreen.Green,
    };

    string StatusWord() => (interference != null ? interference.StatusWord() : null) ?? phase switch
    {
        Phase.Breach => $"<color={TerminalScreen.Red}>{Loc.T("BREACH")}</color>",
        Phase.Lost => $"<color={TerminalScreen.Red}>{Loc.Desk("CONTAINMENT LOST")}</color>",
        Phase.Running => $"<color={TerminalScreen.Green}>{Loc.T("UNDER TEST")}</color>",
        _ => $"<color={TerminalScreen.Green}>{Loc.T("CONTAINED")}</color>",
    };

    protected string BehaviourWord()
    {
        if (Ending.Relief) return $"<color={TerminalScreen.Green}>{Loc.T("DOCILE")}</color>";
        if (phase == Phase.Breach || phase == Phase.Lost) return $"<color={TerminalScreen.Red}>{Loc.T("HOSTILE")}</color>";
        if (interference != null && interference.Active != Anomaly.None) return $"<color={TerminalScreen.Red}>{Loc.T("WATCHING")}</color>";
        if (agitation > 0.8f) return $"<color={TerminalScreen.Red}>{Loc.T("AGGRESSIVE")}</color>";
        if (agitation > 0.5f) return $"<color={TerminalScreen.Amber}>{Loc.T("AGITATED")}</color>";
        if (agitation > 0.2f) return Loc.T("ALERT");
        return Loc.T("DORMANT");
    }

    protected string AgitationLine() =>
        $"{Loc.T("AGITATION")} {TerminalScreen.Meter(agitation, 16, agitation > 0.8f ? TerminalScreen.Red : agitation > 0.5f ? TerminalScreen.Amber : TerminalScreen.Green)} {agitation * 100f:0}%";

    protected static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
    }

    /// <summary>A subject without its own SubjectMotion twitches in place as it gets agitated.</summary>
    void AnimateSubject()
    {
        if (subjectModel == null || subjectMotion) return;
        float a = phase == Phase.Breach ? 1f : agitation;
        float t = Time.time;
        float yaw = (Mathf.PerlinNoise(t * (0.4f + a * 2f), 1.3f) - 0.5f) * 50f * a;
        float jitter = a > 0.6f ? (Mathf.PerlinNoise(t * 18f, 7.7f) - 0.5f) * 0.05f * a : 0f;
        subjectModel.localRotation = subjectRestRotation * Quaternion.Euler(0f, yaw, 0f);
        subjectModel.localPosition = subjectRestPosition + new Vector3(jitter, 0f, jitter * 0.5f);
    }

    // ---------------------------------------------------------------- per experiment

    /// <summary>What to do to start: shown under the readout while on standby, and in the log at the start. All three are given in English.</summary>
    protected abstract string StandbyHint { get; }
    /// <summary>What to do while the session runs, shown under the readout.</summary>
    protected abstract string RunningHint { get; }
    protected abstract string ReadoutTitle { get; }
    /// <summary>What a dial of the desk shows, from 0 to 1 along its scale (each room lists its dials in Instruments).</summary>
    public virtual float Reading(int instrument) => 0f;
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
    /// <summary>A start was refused (lockdown, or an interference in the control room): put the start control back.</summary>
    protected virtual void OnStartRefused() { }

    // ---------------------------------------------------------------- the subject's reactions

    /// <summary>
    /// What the running experiment is doing to the subject this frame, 0 to 1 (call it from Simulate
    /// every frame the stimulus lasts). The subject's profile turns it into agitation and provocation.
    /// </summary>
    protected void Sense(Stimulus stimulus, float level) => levels[(int)stimulus] = Mathf.Max(0f, level);

    /// <summary>
    /// Something the experiment just did to the subject (a transmission, a burst, a purge): its
    /// agitation and provocation at once, amount 1 for a full event, scaled by a room's dampening.
    /// </summary>
    protected void Jolt(Stimulus stimulus, float amount, float scale = 1f)
    {
        if (phase != Phase.Running || amount <= 0f) return;
        var p = Profile;
        pendingAgitation += p.Agitation[(int)stimulus] * amount * scale;
        Jolted?.Invoke(stimulus, amount);
        emotions.Hit(stimulus, amount);
        if (interference == null) return;
        float temper = emotions.Scale(EmotionMetric.Aggression);
        foreach (var (anomaly, s, weight) in p.Provocations)
            if (s == stimulus && weight > 0f) interference.Provoke(anomaly, weight * amount * scale * temper);
    }

    /// <summary>Agitation from something the operator did outside the simulation (a button), applied with the next frame's.</summary>
    protected void Stir(float amount) => pendingAgitation += amount;

    /// <summary>The level a stimulus was sensed at this frame (for a room's readout or effects).</summary>
    protected float Sensed(Stimulus stimulus) => levels[(int)stimulus];

    /// <summary>What the subject is going through now, 0 to 1 (nothing unless a session runs): SubjectMotion moves it by this.</summary>
    public float LevelOf(Stimulus stimulus) => phase == Phase.Running ? levels[(int)stimulus] : 0f;

    /// <summary>The subject reacts to what it is going through: agitation per second from every stimulus sensed.</summary>
    void React(float dt)
    {
        var weights = Profile.Agitation;
        float rate = 0f;
        for (int i = 0; i < levels.Length; i++)
            if (levels[i] > 0f) rate += weights[i] * levels[i];
        agitation += rate * dt;
    }

    /// <summary>The log notes the subject passing half and four fifths agitation, in its own way.</summary>
    void Remark(float before)
    {
        var p = Profile;
        if (before < 0.5f && agitation >= 0.5f) screen.Log(Loc.F(p.AgitatedLine, subjectId), TerminalScreen.Amber);
        if (before < 0.8f && agitation >= 0.8f) screen.Log(Loc.F(p.HostileLine, subjectId), TerminalScreen.Red);
    }

    // ---------------------------------------------------------------- interference

    /// <summary>The subject's three interferences (see Anomaly).</summary>
    public Anomaly[] Interferences => Profile.Interferences;

    /// <summary>
    /// How hard the running experiment is pushing the subject towards one of its interferences,
    /// per second (on top of a little from any session and from its agitation): its profile's
    /// provocation by every stimulus sensed this frame.
    /// </summary>
    public float Provocation(Anomaly anomaly)
    {
        if (phase != Phase.Running) return 0f;
        float total = 0f;
        foreach (var (a, s, weight) in Profile.Provocations)
            if (a == anomaly) total += weight * levels[(int)s];
        return total * emotions.Scale(EmotionMetric.Aggression);
    }
}
