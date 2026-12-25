using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// One protocol run from the operator's desk on whichever subject the scheduler put in the chamber
/// (Loadout): every subject's model stands in the chamber and the chosen one is switched on. Shared
/// parts: the session (standby, running, breach), the subject's agitation, the knowledge the run gathers
/// (RunLedger), the terminal overlay and log, and the subject twitching on camera as it gets agitated.
/// Knowledge comes in by itself for every second an experiment runs and records; each room subclasses this
/// with its controls and simulation and says what its work multiplies that by (Boost) and what it finds
/// besides (Collect). It reports what it does to the subject as stimuli (Sense, Jolt); the subject's profile
/// (SubjectCatalog) turns them into agitation and into provocation of its interferences, and combinations of
/// them into what it feels (SubjectEmotions). What a run has gathered is filed when it ends (Bank), and is
/// lost to the last bit if containment breaks before that.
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
    /// <summary>Whether the recorders are on: what isn't recorded is worth nothing.</summary>
    public bool IsRecording => recording;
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
    /// <summary>No run of this pairing of subject and protocol was on file when the room loaded: all this one gathers counts double.</summary>
    public bool NewPairing => newPairing;
    /// <summary>What this run has gathered, what comes in a second, and what makes it that much.</summary>
    public RunLedger Ledger { get; } = new RunLedger();
    /// <summary>What has been found out about the protocol (its sheet), and what this run added to it.</summary>
    public ProtocolStudy Study { get; private set; }

    /// <summary>Session events, for the chamber effects (ChamberVfx).</summary>
    public event System.Action SessionStarted, SessionStopped, Breached, LockdownLifted;
    /// <summary>Something was just done to the subject, and how much of it: SubjectMotion answers with its body.</summary>
    public event System.Action<Stimulus, float> Jolted;

    /// <summary>Knowledge a second that comes in by itself, before any research, in the first protocol (ProtocolInfo.Worth is what the others are worth beside it).</summary>
    public const float PassiveRate = 1.5f;

    // Research-grid figures, refreshed whenever the grid changes.
    float dataMultiplier = 1f;
    float passive = PassiveRate;
    float knowledgeScale = 1f;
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
        Study = new ProtocolStudy(this);
        if (TrainingRun.On) gameObject.AddComponent<TrainingGuide>();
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
        if (newPairing) screen.Log(Loc.F("No run of {0} in {1} on file. All that this one gathers counts double.", subjectId, Loc.T(experimentName)), TerminalScreen.Amber);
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
        dataMultiplier = (1f + ResearchProgress.Stat(UpgradeStat.DataRate)) * (1f + ResearchProgress.Stat(DataStat));
        passive = PassiveRate + ResearchProgress.Stat(UpgradeStat.PassiveGain);
        knowledgeScale = 1f + ResearchProgress.Stat(UpgradeStat.KnowledgeBonus);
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
                boosts.Clear();
                Simulate(dt);
                emotions.Tick(dt, levels, recording);
                Gather(dt);
                Study.Tick(dt);
                React(dt);
                agitation += pendingAgitation;
                pendingAgitation = 0f;
                // Sedatives slow every rise in agitation; what it feels makes it quicker or slower to rise, and stirs or calms it by itself.
                if (agitation > calm) agitation = calm + (agitation - calm) * agitationScale * emotions.Scale(EmotionMetric.Aggression);
                float mood = emotions.Stirring;
                agitation += (emotions.Felt == null ? -Settling : mood > 0f ? mood * agitationScale : mood) * dt;
                Remark(calm);
                // In training it stays at the brink, where the guide says what would come next.
                if (agitation >= 0.999f && !TrainingRun.On)
                {
                    breachTimer += dt;
                    if (breachTimer >= breachAfter + ResearchProgress.Stat(UpgradeStat.BreachTolerance) + ResearchProgress.Stat(UpgradeStat.LockdownReduction)) Breach();
                }
                else breachTimer = Mathf.Max(0f, breachTimer - dt);
                break;
            case Phase.Standby:
                pendingAgitation = 0f;
                // It stays as stirred as it was left: only the experiment can calm it, by what it does to it.
                Idle(dt);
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
        pendingAgitation = 0f;
        System.Array.Clear(levels, 0, levels.Length);
        screen.Log(Loc.F("Experiment started: {0}.", Loc.T(experimentName)), TerminalScreen.Green);
        sessionsRun++;
        OnSessionStarted();
        SessionStarted?.Invoke();
    }

    /// <summary>Ends the session; what the run has gathered stays on its count. The reason is for the log, in English.</summary>
    protected void StopSession(string reason = "Experiment stopped.")
    {
        if (phase != Phase.Running) return;
        phase = Phase.Standby;
        PowerOff();
        Ledger.Pause();
        screen.Log(reason);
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
        int gone = Ledger.Forfeit();
        screen.Alert("CONTAINMENT BREACH");
        screen.Log(Loc.F("{0} CONTAINMENT BREACH.", subjectId), TerminalScreen.Red);
        screen.Log(Loc.F("Lockdown engaged. All that this run gathered is lost: {0} KNOWLEDGE.", FacilityUi.Num(gone)), TerminalScreen.Red);
        ResetEnvironment();
        OnSessionStopped();
        Breached?.Invoke();
    }

    /// <summary>
    /// An interference took the control room (ContainmentInterference): the session is cut off, all that
    /// the run gathered is lost, the power goes, and nothing runs again this run.
    /// </summary>
    public void LoseContainment(string cause)
    {
        if (phase == Phase.Lost) return;
        bool wasRunning = phase == Phase.Running;
        phase = Phase.Lost;
        PowerOff();
        screen.Alert("CONTAINMENT LOST");
        screen.Log($"{Loc.Parts(cause)}.", TerminalScreen.Red);
        int gone = Ledger.Forfeit();
        if (gone > 0) screen.Log(Loc.F("Session cut off. All that this run gathered is lost: {0} KNOWLEDGE.", FacilityUi.Num(gone)), TerminalScreen.Red);
        ResetEnvironment();
        OnSessionStopped();
        if (wasRunning) SessionStopped?.Invoke();
    }

    /// <summary>
    /// The operator held the light on something of the subject's until it was gone, and the subject itself quiets a
    /// little: less, the sooner it comes after the last time, or it would do in place of a voice, a profile or a gas that calms.
    /// </summary>
    public void Banished(float calm, string line)
    {
        float before = agitation;
        Soothe(calm * Mathf.Clamp01((Time.time - banishedAt) / 10f));
        banishedAt = Time.time;
        int fell = Mathf.RoundToInt((before - agitation) * 100f);
        screen.Log(Loc.T(line) + (fell > 0 ? " " + Loc.F("Agitation -{0} %.", fell) : ""), TerminalScreen.Green);
    }
    float banishedAt = -100f;

    /// <summary>Calms the subject (a countermeasure that worked).</summary>
    public void Soothe(float amount) => agitation = Mathf.Max(0f, agitation - amount);

    void EndLockdown()
    {
        phase = Phase.Standby;
        agitation = 0.35f;
        screen.Alert(null);
        screen.Log(Loc.F("Lockdown lifted. {0} recontained.", subjectId), TerminalScreen.Amber);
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
        // Nobody learns by the clock: in training the power holds.
        game.DrainPaused = TrainingRun.On;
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

    /// <summary>What the room's work multiplies the passive rate by, this frame.</summary>
    readonly System.Collections.Generic.List<(string name, float by)> boosts = new System.Collections.Generic.List<(string, float)>();

    /// <summary>What the operator's work is worth now: the knowledge that comes in anyway, times this. Said from Simulate, every frame that it lasts.</summary>
    protected void Boost(string what, float by) => boosts.Add((what, by));

    /// <summary>The knowledge that comes in every second whatever is done, as the grid and the pairing have it: nothing of the operator's work in it.</summary>
    float Standing => passive * SubjectCatalog.Of(protocol).Worth * dataMultiplier * knowledgeScale * (newPairing ? 2f : 1f);

    /// <summary>One frame's knowledge: the passive rate, times all that makes it more or less just now. The run's card shows each (KnowledgeCard).</summary>
    void Gather(float dt)
    {
        var factors = Ledger.Factors;
        factors.Clear();
        if (!recording)
        {
            Ledger.Pause();
            return;
        }
        float rate = Standing;
        foreach (var (name, by) in boosts)
        {
            rate *= by;
            factors.Add(new RunLedger.Factor(name, by));
        }
        if (emotions.Felt != null)
        {
            float mood = emotions.Scale(EmotionMetric.Knowledge);
            rate *= mood;
            factors.Add(new RunLedger.Factor("EMOTION", mood, !ScpArchive.Confirmed(profile.Id, emotions.Felt.Emotion)));
        }
        if (faults.Count > 0)
        {
            rate *= faults.DataScale;
            factors.Add(new RunLedger.Factor("FAULT", faults.DataScale));
        }
        if (newPairing) factors.Add(new RunLedger.Factor("NEW PAIRING", 2f));
        Ledger.Earn(rate, dt);
    }

    /// <summary>
    /// Something found, on top of what comes in by itself: worth so many seconds of it. Only while the
    /// session is running and recorded; less while controls are out, and by what the subject feels.
    /// </summary>
    public void Collect(float seconds)
    {
        if (phase == Phase.Running && recording) Ledger.Find(seconds * Standing * faults.DataScale * emotions.Scale(EmotionMetric.Knowledge));
    }

    // ---------------------------------------------------------------- packs

    /// <summary>
    /// A pack of knowledge is worth this much of a full battery, in the knowledge that comes in anyway: the first of a
    /// pairing, and how much more each next one, so that trying everything on the desk pays better than staying with two.
    /// </summary>
    const float FirstPack = 0.45f, PackStep = 0.07f;

    /// <summary>How many of the pairing's packs have been found, those in this run's pocket with them.</summary>
    public int PacksFound => ScpArchive.PacksFiled(profile.Id, protocol) + Ledger.Packs.Count;

    /// <summary>
    /// What the next one is worth, whatever the subject feels and whichever controls are out. Voices have many of them, so that
    /// one that only a tone gets to is worth less, and brings the next ones on by less (Elicitation.Worth).
    /// </summary>
    public float PackWorth
    {
        get
        {
            var values = GlobalValuesManager.Instance;
            float had = 0f;
            foreach (var r in profile.Emotions)
                foreach (var by in r.Elicitations)
                    if (by.Protocol == protocol && Had(ScpArchive.Key(r.Emotion, by))) had += by.Worth;
            return (values != null ? values.MaxBattery : GlobalValuesManager.BasePower) * (FirstPack + PackStep * had) * Standing;
        }
    }

    bool Had(string key) => ScpArchive.PackFiled(profile.Id, key) || Ledger.Packs.Exists(p => p.Key == key);

    /// <summary>
    /// Something at the desk has brought an emotion on: the first time it does, that is worth a pack of knowledge at once.
    /// Returns how much, or 0 if this one has been had, or nothing is being recorded. One that a breach takes can be had again.
    /// </summary>
    public float Discover(Emotion emotion, Elicitation by)
    {
        string key = ScpArchive.Key(emotion, by);
        if (phase != Phase.Running || !recording || Had(key)) return 0f;
        float amount = Mathf.Max(1f, Mathf.Round(PackWorth * by.Worth));
        Ledger.Find(new RunLedger.Pack(key, emotion, amount, PacksFound + 1, EmotionCatalog.Ways(profile, protocol)));
        return amount;
    }

    /// <summary>
    /// The run is over, or the room is about to be unloaded: what it gathered is filed as the facility's
    /// knowledge, and the pairing goes on record. Returns how much that was.
    /// </summary>
    public int Bank()
    {
        if (phase == Phase.Running) StopSession("Session closed.");
        ScpArchive.FilePacks(profile.Id, Ledger.Packs.ConvertAll(p => p.Key));
        int earned = Ledger.File();
        if (earned <= 0) return 0;
        if (newPairing) screen.Log(Loc.F("NEW PAIRING ON FILE: {0} / {1}. Knowledge counted double.", subjectId, Loc.T(experimentName)), TerminalScreen.Amber);
        ResearchProgress.RecordSession(profile.Id, protocol, Mathf.Max(1, sessionsRun));
        ResearchProgress.AddKnowledge(earned);
        screen.Log(Loc.F("+{0} KNOWLEDGE filed.", FacilityUi.Num(earned)), TerminalScreen.Green);
        sessionsRun = 0;
        return earned;
    }

    int sessionsRun;

    /// <summary>The game is closed in the middle of a run: it counts as ended by the operator, unless something has already got hold of the room.</summary>
    void OnApplicationQuit()
    {
        if (phase != Phase.Lost && (interference == null || interference.Active == Anomaly.None)) Bank();
    }

    // ---------------------------------------------------------------- overlay

    /// <summary>
    /// Fills the terminal: the feed overlay (camera, subject and what it is doing), the status
    /// panel (the subject and the session), the readout and the operator's next step. Knowledge and power
    /// are on the run's card, all in one corner of the view (KnowledgeCard), and nowhere here.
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
        sb.AppendLine($"<color={dim}>{Loc.T("EMOTION")}</color><pos=44%>{emotions.StatusWord()}");
        sb.AppendLine($"<color={dim}>{Loc.T("FILE")}</color><pos=44%>{emotions.FileWord()}");
        sb.Append($"<color={dim}>{Loc.T("PROTOCOL")}</color><pos=44%>{Study.Word()}");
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

    /// <summary>Something that can be chosen at the desk to bring an emotion out: a profile, a phrase, an emission, an agent.</summary>
    public readonly struct DeskChoice
    {
        /// <summary>What it is called, in the player's language.</summary>
        public readonly string Name;
        public readonly Stimulus Stimulus;
        /// <summary>The desk has it, and it is the one chosen now.</summary>
        public readonly bool Fitted, Now;
        public DeskChoice(string name, Stimulus stimulus, bool fitted, bool now) { Name = name; Stimulus = stimulus; Fitted = fitted; Now = now; }
    }

    /// <summary>What one of them is, and what has to be done to see what it brings out (both in English). The subject's sheet says so, not the terminal (PaperSheet).</summary>
    public abstract string ChoiceKind { get; }
    public abstract string ToFindOut { get; }
    /// <summary>All of them, fitted or not, in the order that they have on the desk.</summary>
    public abstract System.Collections.Generic.IEnumerable<DeskChoice> Choices { get; }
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

    /// <summary>How much of the subject's own agitation by each lasting stimulus counts here: a part only, because its emotions do most of it.</summary>
    protected virtual float Touchiness => 0.25f;

    /// <summary>
    /// Agitation a second from an emotion while it lasts, for each whole point its aggression is above 1 (x), and
    /// what it gives back for each point below (y): whoever stays with one that pays has a breach in 20 to 35 s, and
    /// one that calms takes about 8 s to bring the subject down again.
    /// </summary>
    public virtual Vector2 Temper => new Vector2(0.066f, 0.16f);
    /// <summary>What a subject that feels nothing gives back a second, which is next to nothing.</summary>
    const float Settling = 0.008f;
    /// <summary>It is stirred up and nothing at the desk is bringing it down: time for something that does.</summary>
    protected bool NeedsCalm => agitation > 0.55f && emotions.Scale(EmotionMetric.Aggression) >= 1f;

    /// <summary>The subject reacts to what it is going through: agitation per second from every stimulus sensed.</summary>
    void React(float dt)
    {
        var weights = Profile.Agitation;
        float rate = 0f;
        for (int i = 0; i < levels.Length; i++)
            if (levels[i] > 0f) rate += weights[i] * levels[i];
        agitation += rate * Touchiness * dt;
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
