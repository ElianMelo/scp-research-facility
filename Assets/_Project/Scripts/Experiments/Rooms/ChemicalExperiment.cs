using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chemical immersion, on whichever subject is in the chamber. The selector picks the agent, the
/// dial the injection mode, the sliders the dispersion and flow. INJECT sprays the agent into the
/// chamber: the denser the mist, the more data and the more toxic the chamber gets. Each agent and
/// mode first seen on the subject is a new finding, its response from its profile. Ventilation
/// clears the air slowly, the purge box all at once; a chamber left too toxic agitates any subject
/// towards a breach. The mist, the fog, and how corrosive, irritant, fluid and toxic it is are the
/// subject's stimuli (SCP-106 answers corrosives in kind, and fluids confuse it).
/// </summary>
public class ChemicalExperiment : ExperimentController
{
    struct Agent
    {
        public string Name, Formula;
        public Color Color;
        public float Toxicity, Value;
        /// <summary>What it is to the subject, 0 to 1 per unit of density.</summary>
        public float Corrosive, Irritant, Fluid;
        public Agent(string name, string formula, Color color, float toxicity, float value, float corrosive, float irritant, float fluid)
        {
            Name = name; Formula = formula; Color = color; Toxicity = toxicity; Value = value;
            Corrosive = corrosive; Irritant = irritant; Fluid = fluid;
        }
    }

    static readonly Agent[] Agents =
    {
        new Agent("SULFURIC ACID", "H2SO4", new Color(0.85f, 0.95f, 0.45f), 1.0f, 1.6f, 1f, 0f, 0f),
        new Agent("PESTICIDE", "ORG-PST", new Color(0.45f, 0.9f, 0.35f), 0.8f, 1.2f, 0f, 1f, 0f),
        new Agent("GLYCEROL", "C3H8O3", new Color(0.95f, 0.95f, 0.95f), 0.1f, 0.4f, 0f, 0f, 1f),
        new Agent("CAUSTIC SODA", "NaOH", new Color(0.75f, 0.85f, 1f), 0.9f, 1.4f, 0.8f, 0f, 0f),
        new Agent("SOLVENT", "ORG-SLV", new Color(1f, 0.75f, 0.35f), 0.7f, 1.8f, 0.6f, 0f, 0f),
        new Agent("MINERAL OIL", "MO-15", new Color(0.55f, 0.4f, 0.2f), 0.2f, 0.8f, 0f, 0f, 1f),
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
    public static readonly Instrument[] Instruments =
    {
        new Instrument("DENSITY %", "0", "100"), new Instrument("TOXICITY %", "0", "100", 0.65f),
        new Instrument("FLOW", "0", "MAX"), new Instrument("ACTIVITY", "0", "10", 0.7f),
    };

    public override float Reading(int instrument) => instrument switch
    {
        0 => density,
        1 => toxicity,
        2 => injecting ? Flow : 0f,
        _ => Mood,
    };

    public float Density => density;
    public float Toxicity => toxicity;
    public bool Injecting => injecting;
    public bool Ventilating => ventilating;
    public bool Purging => purgeLeft > 0f;
    public int Mode => modeDial.Index;
    public float Flow => flowSlider.Normalized;
    public float Dispersion => dispersionSlider.Normalized;
    public Color AgentColor => Current.Color;
    public string AgentName => Current.Name;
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

    public override System.Collections.Generic.IEnumerable<PanelControl[]> Fallible => new[]
    {
        new PanelControl[] { modeDial }, new PanelControl[] { dispersionSlider }, new PanelControl[] { flowSlider },
        new PanelControl[] { strip[0] }, new PanelControl[] { strip[2] }, new PanelControl[] { strip[5] }, agentSelector.Zones,
    };

    protected override string StandbyHint => "Choose an agent and mode, press START, then INJECT.";
    protected override string RunningHint => "INJECT and watch the subject. VENTILATION before TOXICITY hits 70 %.";
    protected override string ReadoutTitle => "CHEMICAL INJECTION SYSTEM";

    Agent Current => Agents[agentSelector.Selected];

    protected override void Start()
    {
        agentSelector.Changed += i =>
        {
            screen.Log(Loc.F("Agent selected: {0} ({1}).", Loc.T(Agents[i].Name), Agents[i].Formula));
            if (injecting) screen.Log("Injection line switched.", TerminalScreen.Amber);
        };
        modeDial.Changed += i => screen.Log(Loc.F("Injection mode: {0}.", Loc.T(Modes[i])));
        dispersionSlider.Changed += i => screen.Log(Loc.F("Dispersion: {0}.", Loc.T(DispersionSteps[i])));
        flowSlider.Changed += i => screen.Log(Loc.F("Flow: {0}.", FlowSteps[i]));
        // What is on is lit; what would work now is half lit.
        strip[0].LitBy(() => Running ? GlowSignal.Ready : GlowSignal.Idle);
        strip[1].LitBy(() => Running ? GlowSignal.On : phase == Phase.Standby ? 0.36f : GlowSignal.Idle);
        strip[2].LitBy(() => injecting ? GlowSignal.On : Running ? 0.4f : GlowSignal.Idle);
        strip[3].LitBy(() => ventilating ? GlowSignal.On : GlowSignal.Idle);
        strip[4].LitBy(() => Running ? GlowSignal.Ready : GlowSignal.Idle);
        strip[5].LitBy(() => recording ? GlowSignal.On : GlowSignal.Idle);
        purgeButton.LitBy(() => Purging ? (Mathf.Repeat(Time.time * 3f, 1f) < 0.55f ? 1.2f : 0.2f) : toxicity > 0.7f ? GlowSignal.On : Running ? 0.4f : GlowSignal.Idle);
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
        screen.Log(injecting ? Loc.F("Injection: {0}, {1}.", Loc.T(Current.Name), Loc.T(Modes[modeDial.Index])) : "Injection stopped.",
            injecting ? TerminalScreen.Amber : null);
    }

    void SampleAir()
    {
        screen.Log(Loc.F("Air sample: density {0} mg/m3, toxicity {1}%.", $"{density * 100f:0.0}", $"{toxicity:0}"));
        if (Running && density > 0.1f) Collect(1f);
    }

    void Purge()
    {
        if (purgeLeft > 0f) return;
        purgeLeft = 4f;
        if (injecting) InjectionChanged?.Invoke(false);
        injecting = false;
        PurgeStarted?.Invoke();
        Jolt(Stimulus.Purge, 1f);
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

        // Past seal tolerance any subject is pushed towards a breach; otherwise it settles, and its
        // profile answers the mist itself.
        agitation += dt * ((toxicity > 70f ? 0.06f : 0f) - 0.02f);
        Sense(Stimulus.Mist, density);
        Sense(Stimulus.Fog, modeDial.Index == 2 ? density : 0f);
        Sense(Stimulus.Corrosive, density * agent.Corrosive);
        Sense(Stimulus.Irritant, density * agent.Irritant);
        Sense(Stimulus.Fluid, density * agent.Fluid);
        Sense(Stimulus.Toxic, toxicity / 100f);
        Sense(Stimulus.Airflow, ventilating || purgeLeft > 0f ? 1f : 0f);

        int key = agentSelector.Selected * Modes.Length + modeDial.Index;
        if (density > 0.3f && findings.Add(key))
        {
            var responses = Profile.AgentResponses;
            string response = responses != null && agentSelector.Selected < responses.Length ? responses[agentSelector.Selected] : "Response recorded.";
            screen.Log(Loc.F("Response to {0} {1}: {2}", agent.Formula, Loc.T(Modes[modeDial.Index]), Loc.T(response)), TerminalScreen.White);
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
        string state = purgeLeft > 0f ? $"<color={TerminalScreen.Red}>{Loc.T("PURGING")}</color>"
            : injecting ? $"<color={TerminalScreen.Amber}>{Loc.T("INJECTING")}</color>"
            : Running ? $"<color={TerminalScreen.Green}>{Loc.T("READY")}</color>" : $"<color={TerminalScreen.Dim}>{Loc.T("STANDBY")}</color>";
        var name = TerminalScreen.Column(15, "VAPOR DENSITY", "TOXICITY INDEX");
        return
            $"{Loc.T("AGENT")} <color={TerminalScreen.White}>{Loc.T(a.Name)} ({a.Formula})</color>   {state}\n" +
            $"{Loc.T("MODE")} {Loc.T(Modes[modeDial.Index])}   {Loc.T("DISPERSION")} {Loc.T(DispersionSteps[dispersionSlider.Index])}   {Loc.T("FLOW")} {FlowSteps[flowSlider.Index]}\n" +
            $"{name[0]}{density * 100f,5:0.0} mg/m3 {TerminalScreen.Meter(density, 32, TerminalScreen.Amber)}\n" +
            $"{name[1]}{toxicity,5:0.0} %     {TerminalScreen.Bar(toxicity, 0f, 100f, 0f, 70f, 34)}\n" +
            $"{Loc.T("VENTILATION")}: {(ventilating ? $"<color={TerminalScreen.Green}>{Loc.T("ACTIVE")}</color>" : Loc.Desk("OFF"))}   {Loc.T("FINDINGS")}: {findings.Count}/{Agents.Length * Modes.Length}   {Loc.T("REC")}: {Loc.Desk(recording ? "ON" : "OFF")}\n" +
            $"{AgitationLine()}";
    }
}
