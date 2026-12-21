using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-106 chemical experiment. The selector picks the agent, the dial the injection mode, the
/// sliders the dispersion and flow. INJECT sprays the agent into the chamber: the denser the mist,
/// the more data and the more toxic the chamber gets. Each agent and mode first seen on SCP-106 is
/// a new finding. Ventilation clears the air slowly, the purge box all at once; a chamber left
/// too toxic agitates the subject towards a breach.
/// </summary>
public class ChemicalExperiment : ExperimentController
{
    struct Agent
    {
        public string Name, Formula, Response;
        public Color Color;
        public float Toxicity, Value, Aggression;
        public Agent(string name, string formula, Color color, float toxicity, float value, float aggression, string response)
        {
            Name = name; Formula = formula; Color = color; Toxicity = toxicity; Value = value; Aggression = aggression; Response = response;
        }
    }

    static readonly Agent[] Agents =
    {
        new Agent("SULFURIC ACID", "H2SO4", new Color(0.85f, 0.95f, 0.45f), 1.0f, 1.6f, 0.5f, "Tissue corrosion observed."),
        new Agent("PESTICIDE", "ORG-PST", new Color(0.45f, 0.9f, 0.35f), 0.8f, 1.2f, 0.8f, "Increased aggression."),
        new Agent("GLYCEROL", "C3H8O3", new Color(0.95f, 0.95f, 0.95f), 0.1f, 0.4f, 0.0f, "No significant change."),
        new Agent("CAUSTIC SODA", "NaOH", new Color(0.75f, 0.85f, 1f), 0.9f, 1.4f, 0.4f, "Surface tissue sloughing."),
        new Agent("SOLVENT", "ORG-SLV", new Color(1f, 0.75f, 0.35f), 0.7f, 1.8f, 0.3f, "Skin dissolution."),
        new Agent("MINERAL OIL", "MO-15", new Color(0.55f, 0.4f, 0.2f), 0.2f, 0.8f, -0.3f, "Mobility reduction."),
    };

    public static readonly string[] AgentNames = { "SULFURIC ACID", "PESTICIDE", "GLYCEROL", "CAUSTIC SODA", "SOLVENT", "MINERAL OIL" };
    public static readonly string[] Modes = { "GAS", "NEBULIZER", "FOG" };
    public static readonly string[] DispersionSteps = { "MIN", "LOW", "MEDIUM", "HIGH", "MAX" };
    public static readonly string[] FlowSteps = { "0 %", "25 %", "50 %", "75 %", "100 %" };
    public static readonly string[] StripButtons = { "SAMPLE AIR", "START", "INJECT", "VENTILATION", "STOP", "RECORD" };

    // Per mode: how fast the mist builds, how long it lingers, how much it is worth.
    static readonly (float gain, float linger, float value)[] ModeTraits = { (1.0f, 1.0f, 1.0f), (0.7f, 1.5f, 1.3f), (0.5f, 3f, 1.0f) };

    [Header("Controls")]
    [SerializeField] ZoneSelector agentSelector;
    [SerializeField] StepControl modeDial;
    [SerializeField] StepControl dispersionSlider;
    [SerializeField] StepControl flowSlider;
    [SerializeField] PushButton[] strip;
    [SerializeField] PushButton purgeButton;

    [Header("Chamber")]
    [SerializeField] Light gasLight;

    bool injecting, ventilating;
    float density, toxicity, purgeLeft;
    readonly HashSet<int> findings = new HashSet<int>();

    public void ConfigureControls(ZoneSelector agents, StepControl mode, StepControl dispersion, StepControl flow, PushButton[] buttons, PushButton purge)
    {
        agentSelector = agents; modeDial = mode; dispersionSlider = dispersion; flowSlider = flow; strip = buttons; purgeButton = purge;
    }

    public void ConfigureChamber(Light light)
    {
        gasLight = light;
    }

    // Read by the chamber effects (ChemicalChamberVfx).
    public float Density => density;
    public float Toxicity => toxicity;
    public bool Injecting => injecting;
    public bool Ventilating => ventilating;
    public bool Purging => purgeLeft > 0f;
    public int Mode => modeDial.Index;
    public float Flow => flowSlider.Normalized;
    public float Dispersion => dispersionSlider.Normalized;
    public Color AgentColor => Current.Color;
    public float AgentToxicity => Current.Toxicity;
    /// <summary>Injection switched on (true) or off.</summary>
    public event System.Action<bool> InjectionChanged;
    public event System.Action PurgeStarted;

    float toxicScale = 1f;

    protected override UpgradeStat DataStat => UpgradeStat.ChemData;

    /// <summary>The first run has glycerol and mineral oil as gas, at medium dispersion and flow, without ventilation.</summary>
    protected override void ApplyResearch()
    {
        SealZones(agentSelector, (0, "c_acid"), (3, "c_acid"), (1, "c_organic"), (4, "c_organic"));
        if (Seal(modeDial, "c_mode")) modeDial.SetIndex(0, false);
        Seal(dispersionSlider, "c_sliders");
        Seal(flowSlider, "c_sliders");
        if (Seal(strip[3], "c_vent")) ventilating = false;
        Seal(purgeButton, "c_purge");
        toxicScale = Mathf.Max(0.2f, 1f - ResearchProgress.Stat(UpgradeStat.ChemToxicity));
    }

    protected override string StandbyHint => "Choose an agent and mode, press START, then INJECT.";
    protected override string RunningHint => "INJECT and watch the subject. VENTILATION before TOXICITY hits 70 %.";
    protected override string ReadoutTitle => "CHEMICAL INJECTION SYSTEM";

    Agent Current => Agents[agentSelector.Selected];

    protected override void Start()
    {
        agentSelector.Changed += i =>
        {
            screen.Log($"Agent selected: {Agents[i].Name} ({Agents[i].Formula}).");
            if (injecting) screen.Log("Injection line switched.", TerminalScreen.Amber);
        };
        modeDial.Changed += i => screen.Log($"Injection mode: {Modes[i]}.");
        dispersionSlider.Changed += i => screen.Log($"Dispersion: {DispersionSteps[i]}.");
        flowSlider.Changed += i => screen.Log($"Flow: {FlowSteps[i]}.");
        strip[0].Pressed += SampleAir;
        strip[1].Pressed += StartSession;
        strip[2].Pressed += ToggleInjection;
        strip[3].Pressed += () =>
        {
            ventilating = !ventilating;
            screen.Log(ventilating ? "Ventilation ACTIVE." : "Ventilation off.");
        };
        strip[4].Pressed += () => StopSession();
        strip[5].Pressed += () => SetRecording(!recording);
        purgeButton.Pressed += Purge;
        base.Start();
    }

    void ToggleInjection()
    {
        if (phase == Phase.Breach) { screen.Log("LOCKDOWN ACTIVE. Dispensers locked.", TerminalScreen.Red); return; }
        if (!Running) StartSession();
        if (!Running) return;
        if (purgeLeft > 0f) { screen.Log("Purge in progress.", TerminalScreen.Amber); return; }
        injecting = !injecting;
        InjectionChanged?.Invoke(injecting);
        screen.Log(injecting ? $"Injection: {Current.Name} {Modes[modeDial.Index]}." : "Injection stopped.",
            injecting ? TerminalScreen.Amber : null);
    }

    void SampleAir()
    {
        screen.Log($"Air sample: density {density * 100f:0.0} mg/m3, toxicity {toxicity:0}%.");
        if (Running && density > 0.1f) Collect(1f);
    }

    void Purge()
    {
        if (purgeLeft > 0f) return;
        purgeLeft = 4f;
        if (injecting) InjectionChanged?.Invoke(false);
        injecting = false;
        PurgeStarted?.Invoke();
        screen.Log("PURGE CHAMBER engaged.", TerminalScreen.Red);
    }

    protected override void Simulate(float dt)
    {
        var agent = Current;
        var mode = ModeTraits[modeDial.Index];
        float flow = flowSlider.Normalized, dispersion = 0.5f + dispersionSlider.Normalized;

        if (purgeLeft > 0f) PurgeStep(dt);
        else if (injecting) density += flow * 0.1f * mode.gain * dispersion * dt;
        density -= dt * (ventilating ? 0.12f : 0.012f / mode.linger);
        density = Mathf.Clamp01(density);

        toxicity += density * agent.Toxicity * dt * 5f * toxicScale;
        toxicity -= dt * (ventilating ? 3f : 0.25f);
        toxicity = Mathf.Clamp(toxicity, 0f, 100f);

        Collect(density * agent.Value * mode.value * dt * 2f);

        float before = agitation;
        agitation += dt * (density * agent.Aggression * 0.08f + (toxicity > 70f ? 0.06f : 0f) - 0.02f);
        if (before < 0.5f && agitation >= 0.5f) screen.Log($"{subjectId} is pressing against the chamber walls.", TerminalScreen.Amber);
        if (before < 0.8f && agitation >= 0.8f) screen.Log("Corrosion spreading across the chamber seal.", TerminalScreen.Red);

        int key = agentSelector.Selected * Modes.Length + modeDial.Index;
        if (density > 0.3f && findings.Add(key))
        {
            screen.Log($"Response to {agent.Formula} {Modes[modeDial.Index]}: {agent.Response}", TerminalScreen.White);
            screen.Log("New finding recorded.", TerminalScreen.Green);
            Collect(10f);
        }
        UpdateChamber();
    }

    protected override void Idle(float dt)
    {
        injecting = false;
        if (purgeLeft > 0f) PurgeStep(dt);
        density = Mathf.MoveTowards(density, 0f, dt * (ventilating ? 0.12f : 0.03f));
        toxicity = Mathf.MoveTowards(toxicity, 0f, dt * (ventilating ? 3f : 0.8f));
        UpdateChamber();
    }

    void PurgeStep(float dt)
    {
        purgeLeft -= dt;
        density = Mathf.MoveTowards(density, 0f, dt * 0.4f);
        toxicity = Mathf.MoveTowards(toxicity, 0f, dt * 30f);
        if (purgeLeft <= 0f) screen.Log("Purge complete. Chamber air nominal.", TerminalScreen.Green);
    }

    protected override void ResetEnvironment()
    {
        injecting = false;
        Purge();
    }

    protected override void OnSessionStopped() => injecting = false;

    // ---------------------------------------------------------------- interference

    public override Anomaly[] Interferences => new[] { Anomaly.Corrosion, Anomaly.InTheWalls, Anomaly.PocketDimension };

    /// <summary>
    /// Corrosive agents and a toxic chamber answer in kind: its corrosion comes through the control
    /// room wall. Agents that enrage it drive it out into the structure round the control room. Fluids
    /// confuse it (glycerol, mineral oil), and it pulls the room into its pocket dimension.
    /// </summary>
    public override float Provocation(Anomaly anomaly)
    {
        if (!Running) return 0f;
        int a = agentSelector.Selected;
        var agent = Current;
        switch (anomaly)
        {
            case Anomaly.Corrosion:
                return (a == 0 || a == 3 || a == 4 ? density * 0.06f : 0f) + (toxicity > 40f ? 0.02f : 0f);
            case Anomaly.InTheWalls:
                return density * Mathf.Max(0f, agent.Aggression) * 0.06f + (toxicity > 70f ? 0.02f : 0f);
            case Anomaly.PocketDimension:
                return a == 2 || a == 5 ? density * 0.07f : 0f;
        }
        return 0f;
    }

    void UpdateChamber()
    {
        var c = Current.Color;
        if (gasLight != null)
        {
            gasLight.color = Color.Lerp(new Color(0.55f, 1f, 0.35f), c, density);
            gasLight.intensity = 1.5f + density * 5f;
        }
    }

    protected override string Readout()
    {
        var a = Current;
        string state = purgeLeft > 0f ? $"<color={TerminalScreen.Red}>PURGING</color>"
            : injecting ? $"<color={TerminalScreen.Amber}>INJECTING</color>"
            : Running ? $"<color={TerminalScreen.Green}>READY</color>" : $"<color={TerminalScreen.Dim}>STANDBY</color>";
        return
            $"AGENT <color={TerminalScreen.White}>{a.Name} ({a.Formula})</color>   {state}\n" +
            $"MODE {Modes[modeDial.Index]}   DISPERSION {DispersionSteps[dispersionSlider.Index]}   FLOW {FlowSteps[flowSlider.Index]}\n" +
            $"VAPOR DENSITY  {density * 100f,5:0.0} mg/m3 {TerminalScreen.Meter(density, 32, TerminalScreen.Amber)}\n" +
            $"TOXICITY INDEX {toxicity,5:0.0} %     {TerminalScreen.Bar(toxicity, 0f, 100f, 0f, 70f, 34)}\n" +
            $"VENTILATION: {(ventilating ? $"<color={TerminalScreen.Green}>ACTIVE</color>" : "OFF   ")}   FINDINGS: {findings.Count}/{Agents.Length * Modes.Length}   REC: {(recording ? "ON" : "OFF")}\n" +
            $"{AgitationLine()}";
    }
}
