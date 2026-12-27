using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Chemical immersion, on whichever subject is in the chamber. The selector picks the agent, the
/// dial the injection mode, the sliders the dispersion and flow. INJECT sprays the agent into the
/// chamber: the denser the vapour, the more knowledge comes in and the more toxic the chamber gets. There is one
/// density that the subject answers to, the target, which moves on after a while. Held there each agent brings
/// out one emotion, another in every subject: some pay and stir it up, others calm it. The line changes over at
/// once, so another agent is the way to calm it. The vapour thins by itself, the faster the denser it is: with
/// INJECT alone it is held by hand, with the two sliders it can be made to settle where it is wanted. Each agent
/// and mode first seen on the subject is a new finding, its response from its profile. Ventilation clears the air
/// slowly, the purge box all at once; a chamber left too toxic agitates any subject towards a breach. The mist,
/// the fog, and how corrosive, irritant, fluid and toxic it is are the subject's stimuli too.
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
    // The density the subject answers to, how long it stays, and how near the vapour is to it, 0 to 1.
    float target = 0.45f, targetLeft, closeness, onTarget;
    static readonly Vector2 TargetStays = new Vector2(20f, 34f);
    const float TargetWorth = 0.75f, TargetFrom = 0.3f, TargetTo = 0.8f, Band = 0.07f;
    /// <summary>What an open line adds a second at full flow and middling dispersion, and the share of the vapour that is lost.</summary>
    const float Inflow = 0.27f, Loss = 0.14f;
    float sampleAt;
    bool foul;
    const float SampleEvery = 10f;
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

    float? given;

    /// <summary>Containment is lost, and somebody else is at the desk (Ending049): an agent, how it is let in, and how thick it is to get. 0 lets it settle; purge draws it off.</summary>
    public void Administer(int agent, int mode, float thick, bool purge = false)
    {
        agentSelector.Select(agent, false);
        modeDial.SetIndex(mode, false);
        given = thick;
        if (purge) { purgeLeft = 4f; PurgeStarted?.Invoke(); }
    }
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
    protected override string RunningHint => toxicity > 50f && !strip[3].Sealed ? "The air is turning foul. VENTILATION before TOXICITY reaches 70 %."
        : NeedsCalm ? "It is stirring. Change to an agent that calms it, and hold the TARGET." : "INJECT until the vapour is on the TARGET and hold it. Each agent brings out its own emotion.";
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
        // INJECT asks for a hand while the vapour is too thin.
        strip[2].LitBy(() => injecting ? GlowSignal.On : !Running ? GlowSignal.Idle : density < target - Band ? GlowSignal.Ready : 0.4f);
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

    /// <summary>Another density for the subject to answer to, a good way from the last one.</summary>
    void DrawTarget(bool tell)
    {
        float before = target;
        for (int i = 0; i < 12; i++)
        {
            target = Mathf.Round(Random.Range(TargetFrom, TargetTo) * 100f) / 100f;
            if (Mathf.Abs(target - before) > 0.16f) break;
        }
        targetLeft = Random.Range(TargetStays.x, TargetStays.y);
        onTarget = 0f;
        if (tell) UiSounds.Clunk();
        screen.Log(Loc.F(tell ? "NEW TARGET: {0} mg/m3." : "Target: {0} mg/m3.", $"{target * 100f:0}"), TerminalScreen.Amber);
    }

    protected override void OnSessionStarted() => DrawTarget(false);

    void ToggleInjection()
    {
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
        // The same air twice says nothing new.
        if (!Running || density <= 0.1f || Time.time < sampleAt) return;
        sampleAt = Time.time + SampleEvery;
        Collect(2f);
    }

    void Purge()
    {
        if (purgeLeft > 0f) return;
        purgeLeft = 4f;
        if (injecting) InjectionChanged?.Invoke(false);
        injecting = false;
        PurgeStarted?.Invoke();
        Jolt(Stimulus.Purge, 1f);
        if (Running) Study.Found("purge");
        screen.Log("PURGE CHAMBER engaged.", TerminalScreen.Red);
    }

    protected override void Simulate(float dt)
    {
        var agent = Current;
        var mode = ModeTraits[modeDial.Index];
        float flow = flowSlider.Normalized, dispersion = 0.5f + dispersionSlider.Normalized;

        if (purgeLeft > 0f) PurgeStep(dt);
        else if (injecting) density += flow * Inflow * mode.gain * dispersion * dt;
        density -= dt * (density * Loss / mode.linger + (ventilating ? 0.12f : 0f));
        density = Mathf.Clamp01(density);
        if ((targetLeft -= dt) <= 0f) DrawTarget(true);
        float off = Mathf.Abs(density - target);
        closeness = purgeLeft > 0f ? 0f : 1f - Mathf.Clamp01((off - Band) / (2f * Band));
        onTarget = off <= Band ? onTarget + dt : 0f;

        toxicity += density * agent.Toxicity * dt * 5f * toxicScale;
        toxicity -= dt * (ventilating ? 3f : 0.25f);
        toxicity = Mathf.Clamp(toxicity, 0f, 100f);

        Boost("MIST", 1f + density * (0.4f + agent.Value) * mode.value);
        Boost("TARGET", 1f + TargetWorth * closeness * closeness);
        Study.Hold("target", onTarget > 0f, 4f, dt);
        Study.Hold("toxic", toxicity > 70f, 1f, dt);
        foul |= toxicity > 30f;
        if (foul && ventilating && toxicity < 12f) { foul = false; Study.Found("air"); }

        // At its density the agent brings out its emotion: that is what stirs the subject, or calms it. Its profile answers
        // the mist itself besides, and past seal tolerance any subject is pushed towards a breach.
        Sense(Stimulus.Acid + agentSelector.Selected, closeness);
        if (toxicity > 70f) agitation += 0.06f * dt;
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
            Study.Found("first");
        }
        UpdateChamber();
    }

    protected override void Idle(float dt)
    {
        closeness = onTarget = 0f;
        if (given is float thick && purgeLeft <= 0f)
        {
            injecting = thick > density + 0.02f;
            density = Mathf.MoveTowards(density, thick, dt * 0.16f);
            UpdateChamber();
            return;
        }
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
            : !Running ? $"<color={TerminalScreen.Dim}>{Loc.T("STANDBY")}</color>"
            : onTarget > 0f ? $"<color={TerminalScreen.Green}>{Loc.T("ON TARGET")} {onTarget:0} s</color>"
            : closeness > 0f ? $"<color={TerminalScreen.Amber}>{Loc.T("NEARLY")}</color>" : $"<color={TerminalScreen.Amber}>{Loc.T("OFF TARGET")}</color>";
        string line = injecting ? $"<color={TerminalScreen.Amber}>{Loc.T("INJECTING")}</color>" : ventilating ? $"<color={TerminalScreen.Green}>{Loc.T("VENTILATION")}</color>" : "";
        return
            $"{Loc.T("AGENT")} <color={TerminalScreen.White}>{Loc.T(a.Name)} ({a.Formula})</color>   {state}   {line}\n" +
            $"{Loc.T("MODE")} {Loc.T(Modes[modeDial.Index])}   {Loc.T("DISPERSION")} {Loc.T(DispersionSteps[dispersionSlider.Index])}   {Loc.T("FLOW")} {FlowSteps[flowSlider.Index]}   {Loc.T("FINDINGS")} {findings.Count}/{Agents.Length * Modes.Length}\n" +
            $"{Loc.T("VAPOR DENSITY")} {density * 100f,3:0} mg/m3 {(Running ? TerminalScreen.Bar(density, 0f, 1f, target - Band, target + Band, 34) : TerminalScreen.Bar(density, 0f, 1f, -9f, -8f, 34))} {Loc.T("TARGET")} <color={TerminalScreen.White}>{(Running ? $"{target * 100f:0}" : "--")}</color>\n" +
            $"{AgitationLine()}   {Loc.T("TOXICITY")} {toxicity,3:0} % {TerminalScreen.Bar(toxicity, 0f, 100f, 0f, 70f, 16)}";
    }

    public override string ChoiceKind => "AGENT";
    public override string ToFindOut => "Hold an agent's vapour on the target, and the subject shows what that brings out in it.";
    public override System.Collections.Generic.IEnumerable<DeskChoice> Choices
    {
        get
        {
            for (int i = 0; i < Agents.Length; i++)
                yield return new DeskChoice(Loc.T(Agents[i].Name), Stimulus.Acid + i, !agentSelector.Zone(i).Sealed, i == agentSelector.Selected);
        }
    }
}
