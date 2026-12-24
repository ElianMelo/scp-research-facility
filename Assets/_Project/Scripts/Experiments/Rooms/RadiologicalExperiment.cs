using UnityEngine;

/// <summary>
/// Radiological exposure, on whichever subject is in the chamber. The key switch arms the emitters
/// (runs the session). The strip picks the emission type, the dial tunes it (wavelength, energy or
/// band) and the joystick sets the intensity. Each session the subject absorbs one emission at one
/// tuning, among those its profile can take in (SCP-650 takes any, and all of it): the absorption
/// gauge shows how close the operator is, and absorbed energy is the data. Glare, ionizing sources,
/// the dose building up and what it absorbs are its stimuli. The guarded switch fires a burst: a lot
/// of data, and a flash.
/// </summary>
public class RadiologicalExperiment : ExperimentController
{
    public static readonly string[] Emissions = { "ULTRAVIOLET", "X-RAY", "GAMMA", "INFRARED", "MICROWAVE", "VISIBLE" };
    public static readonly string[] Intensities = { "LOW", "MEDIUM", "HIGH" };
    public static readonly string[] KeyPositions = { "SAFE", "ARMED" };
    public const int TuningSteps = 21;

    // Per emission: tuning range, unit, dose rate (mSv/h at low intensity), and what it is to the
    // subject at full intensity: glare (visible, ultraviolet), heat (infrared, microwave), ionizing.
    static readonly (float from, float to, string unit, string format, float dose, float glare, float heat, float ionizing)[] Bands =
    {
        (200f, 380f, "nm", "0", 8f, 0.7f, 0f, 0f),
        (10f, 150f, "keV", "0", 40f, 0f, 0f, 0.6f),
        (0.1f, 2.5f, "MeV", "0.00", 90f, 0f, 0f, 1f),
        (750f, 1400f, "nm", "0", 2f, 0f, 0.6f, 0f),
        (1f, 300f, "GHz", "0", 4f, 0f, 0.8f, 0f),
        (380f, 750f, "nm", "0", 1f, 1f, 0f, 0f),
    };

    [Header("Controls")]
    [SerializeField] ZoneSelector emissionStrip;
    [SerializeField] StepControl tuningDial;
    [SerializeField] StepControl intensityStick;
    [SerializeField] StepControl armKey;
    [SerializeField] PushButton burstSwitch;

    [Header("Chamber")]
    [SerializeField] Light beamLight;
    [SerializeField] Light infraredLight;
    [SerializeField] Light beacon;

    // Read by the chamber effects (RadiologicalChamberVfx).
    /// <summary>Seconds from pressing BURST to the discharge: the capacitors' wind-up.</summary>
    public const float BurstWindup = 0.35f;
    public const float BurstRecharge = 8f;
    public int Emission => emissionStrip.Selected;
    public int TuningStep => tuningDial.Index;
    public float Intensity => Level;
    public float Absorbed => absorption;
    public float Dose => dose;
    public bool Emitting => Running;
    public float BurstReadiness => Mathf.Clamp01(1f - (burstReadyAt - Time.time) / Recharge);
    float Recharge => BurstRecharge * Mathf.Max(0.3f, 1f - ResearchProgress.Stat(UpgradeStat.RadioRecharge));

    // How much data a unit of each emission is worth when the subject takes it: ionizing sources most.
    static readonly float[] EmissionValue = { 1.0f, 1.6f, 2.2f, 0.8f, 1.0f, 0.6f };
    float doseScale = 1f;
    bool reportedNear;
    public static readonly Instrument[] Instruments =
    {
        new Instrument("DOSE mSv", "0", "20", 0.6f), new Instrument("ABSORBED %", "0", "100", 0.85f),
        new Instrument("BURST CHARGE", "0", "FULL"), new Instrument("ACTIVITY", "0", "10", 0.7f),
    };

    public override float Reading(int instrument) => instrument switch
    {
        0 => dose / 20f,
        1 => absorption,
        2 => BurstReadiness,
        _ => Mood,
    };

    public Color BeamColor => EmissionColor(emissionStrip.Selected, tuningDial.Index);
    /// <summary>BURST pressed (the discharge follows BurstWindup later): the fraction the subject absorbs.</summary>
    public event System.Action<float> BurstFired;

    int resonantEmission, resonantTuning;
    float absorptionCap = 1f;
    float burstFlashAt = -1f;
    float absorption;
    float dose;
    float burstReadyAt;
    float burstFlash;
    bool reportedLock;

    public void ConfigureControls(ZoneSelector emission, StepControl tuning, StepControl intensity, StepControl key, PushButton burst)
    {
        emissionStrip = emission; tuningDial = tuning; intensityStick = intensity; armKey = key; burstSwitch = burst;
    }

    public void ConfigureChamber(Light beam, Light infrared, Light warningBeacon)
    {
        beamLight = beam; infraredLight = infrared; beacon = warningBeacon;
    }

    protected override UpgradeStat DataStat => UpgradeStat.RadioData;

    /// <summary>The first run has visible and infrared emitters, the tuning panel and the key, at low intensity.</summary>
    protected override void ApplyResearch()
    {
        SealZones(emissionStrip, (0, "r_uv"), (4, "r_uv"), (1, "r_ion"), (2, "r_ion"));
        if (Seal(intensityStick, "r_stick")) intensityStick.SetIndex(0, false);
        Seal(burstSwitch, "r_burst");
        doseScale = Mathf.Max(0.2f, 1f - ResearchProgress.Stat(UpgradeStat.RadioDose));
    }

    /// <summary>
    /// Each session the subject takes one of the emissions the desk can produce, among those its
    /// profile can absorb; if the desk can make none of those yet, it takes half as much of another.
    /// </summary>
    void PickResonance()
    {
        var fitted = new System.Collections.Generic.List<int> { 5, 3 };
        if (ResearchProgress.Has("r_uv")) { fitted.Add(0); fitted.Add(4); }
        if (ResearchProgress.Has("r_ion")) { fitted.Add(1); fitted.Add(2); }
        var p = Profile;
        var open = fitted.FindAll(e => p.Resonances == null || System.Array.IndexOf(p.Resonances, e) >= 0);
        absorptionCap = p.AbsorptionCap * (open.Count > 0 ? 1f : 0.5f);
        if (open.Count == 0) open = fitted;
        resonantEmission = open[Random.Range(0, open.Count)];
        resonantTuning = Random.Range(2, TuningSteps - 2);
    }

    public override System.Collections.Generic.IEnumerable<PanelControl[]> Fallible => new[]
    {
        new PanelControl[] { tuningDial }, new PanelControl[] { intensityStick }, new PanelControl[] { burstSwitch }, emissionStrip.Zones,
    };

    protected override string StandbyHint => "Pick an emission, tune it, then turn the key to ARMED.";
    protected override string RunningHint => "Tune for highest ABSORPTION. BURST when READY. Watch DOSE.";
    protected override string ReadoutTitle => "RADIATION CONTROL";

    protected override void Start()
    {
        PickResonance();
        emissionStrip.Select(5, false);
        tuningDial.SetIndex(TuningSteps / 2, false);
        emissionStrip.Changed += i => { screen.Log(Loc.F("Emission type: {0}.", Loc.T(Emissions[i]))); reportedLock = reportedNear = false; };
        tuningDial.Changed += i => reportedLock = reportedNear = false;
        intensityStick.Changed += i => screen.Log(Loc.F("Output intensity: {0}.", Loc.T(Intensities[i])));
        armKey.Changed += i => { if (i == 1) StartSession(); else StopSession("Emitters disarmed."); };
        burstSwitch.Pressed += Burst;
        // The burst's ring fills as its capacitors charge.
        burstSwitch.LitBy(() => !Running ? GlowSignal.Idle : BurstReadiness < 1f ? new GlowSignal(0.45f, BurstReadiness) : 0.95f);
        base.Start();
    }

    public static string TuningLabel(int emission, int step)
    {
        var b = Bands[emission];
        return Mathf.Lerp(b.from, b.to, step / (float)(TuningSteps - 1)).ToString(b.format) + " " + b.unit;
    }

    float Absorption()
    {
        int e = emissionStrip.Selected;
        float tuning = Mathf.Exp(-Mathf.Pow((tuningDial.Index - resonantTuning) / 3f, 2f));
        if (e == resonantEmission) return tuning * absorptionCap;
        // Neighbouring parts of the spectrum leak a little.
        bool spectral(int k) => k == 0 || k == 3 || k == 5;
        return (spectral(e) && spectral(resonantEmission) ? 0.12f * tuning : 0.03f) * absorptionCap;
    }

    float Level => intensityStick.Index + 1f;

    protected override void Simulate(float dt)
    {
        var band = Bands[emissionStrip.Selected];
        absorption = Mathf.MoveTowards(absorption, Absorption(), dt * 1.5f);
        float doseRate = band.dose * Level * doseScale;
        dose += doseRate * dt / 60f;
        dose = Mathf.Max(0f, dose - dt * 0.4f);
        Collect(absorption * Level * dt * 1.4f * EmissionValue[emissionStrip.Selected]);
        if (!reportedNear && ResearchProgress.Has("r_scope") && emissionStrip.Selected == resonantEmission
            && Mathf.Abs(tuningDial.Index - resonantTuning) <= 3 && absorption < 0.85f * absorptionCap)
        {
            screen.Log(Loc.F("SCOPE: absorption peak near {0}.", TuningLabel(resonantEmission, resonantTuning)), TerminalScreen.Dim);
            reportedNear = true;
        }

        // The beam on the subject: its profile says what glare, heat, ionizing sources, the dose and
        // the energy it takes in do to it. Left alone, it settles.
        float level = Level / 3f;
        agitation -= dt * 0.035f;
        Sense(Stimulus.Glare, band.glare * level);
        Sense(Stimulus.Heat, band.heat * level);
        Sense(Stimulus.Ionizing, band.ionizing * level);
        Sense(Stimulus.Dose, Mathf.Clamp01(dose / 60f));
        Sense(Stimulus.Absorbed, absorption * level);
        if (!reportedLock && absorption > 0.85f * absorptionCap)
        {
            screen.Log(Loc.F("Strong absorption at {0}.", TuningLabel(emissionStrip.Selected, tuningDial.Index)), TerminalScreen.Green);
            reportedLock = true;
        }
        UpdateChamber(dt, true);
    }

    protected override void Idle(float dt)
    {
        absorption = Mathf.MoveTowards(absorption, 0f, dt);
        dose = Mathf.Max(0f, dose - dt * 0.8f);
        UpdateChamber(dt, false);
    }

    void Burst()
    {
        if (!Running) { screen.Log("Emitters not armed.", TerminalScreen.Amber); return; }
        if (Time.time < burstReadyAt) { screen.Log("Burst capacitors charging.", TerminalScreen.Amber); return; }
        burstReadyAt = Time.time + Recharge;
        burstFlashAt = Time.time + BurstWindup;
        float a = Absorption();
        BurstFired?.Invoke(a);
        Collect((18f * a + 2f) * EmissionValue[emissionStrip.Selected]);
        // A gamma burst is a lot of energy into anything; the flash and what it took in are the subject's to answer.
        if (emissionStrip.Selected == 2) Stir(0.15f);
        dose += Bands[emissionStrip.Selected].dose * 0.4f;
        screen.Log(Loc.F("Burst fired: {0} at {1}.", Loc.T(Emissions[emissionStrip.Selected]), TuningLabel(emissionStrip.Selected, tuningDial.Index)), TerminalScreen.Amber);
        screen.Log(a > 0.6f ? "Subject absorbed the burst." : "Burst scattered. Little absorbed.");
        Jolt(Stimulus.Flash, 1f);
        Jolt(Stimulus.Surge, a);
    }

    protected override void ResetEnvironment()
    {
        if (armKey != null) armKey.SetIndex(0, false);
    }

    protected override void OnStartRefused()
    {
        if (armKey != null) armKey.SetIndex(0, false);
    }

    protected override void OnSessionStopped()
    {
        if (armKey != null) armKey.SetIndex(0, false);
    }

    void UpdateChamber(float dt, bool emitting)
    {
        if (burstFlashAt >= 0f && Time.time >= burstFlashAt) { burstFlash = 1f; burstFlashAt = -1f; }
        burstFlash = Mathf.MoveTowards(burstFlash, 0f, dt * 2f);
        int e = emissionStrip.Selected;
        float power = emitting ? 1.5f + Level * 1.5f : 0f;
        if (beamLight != null)
        {
            beamLight.color = EmissionColor(e, tuningDial.Index);
            beamLight.intensity = (e == 3 || e == 4 ? power * 0.2f : power) + burstFlash * 12f;
        }
        if (infraredLight != null) infraredLight.intensity = e == 3 || e == 4 ? power : 0f;
        if (beacon != null) beacon.intensity = emitting ? (Mathf.Sin(Time.time * 6f) > 0f ? 1.4f : 0.1f) : 0.15f;
    }

    static Color EmissionColor(int emission, int step)
    {
        switch (emission)
        {
            case 0: return new Color(0.55f, 0.25f, 1f);
            case 1: return new Color(0.75f, 0.9f, 1f);
            case 2: return new Color(0.45f, 1f, 0.45f);
            case 3: return new Color(1f, 0.12f, 0.05f);
            case 4: return new Color(1f, 0.6f, 0.3f);
            default: return WavelengthToColor(Mathf.Lerp(380f, 750f, step / (float)(TuningSteps - 1)));
        }
    }

    /// <summary>Approximate colour of visible light of the given wavelength.</summary>
    static Color WavelengthToColor(float nm)
    {
        float r = 0, g = 0, b = 0;
        if (nm < 440) { r = -(nm - 440) / 60f; b = 1; }
        else if (nm < 490) { g = (nm - 440) / 50f; b = 1; }
        else if (nm < 510) { g = 1; b = -(nm - 510) / 20f; }
        else if (nm < 580) { r = (nm - 510) / 70f; g = 1; }
        else if (nm < 645) { r = 1; g = -(nm - 645) / 65f; }
        else r = 1;
        return new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b));
    }

    protected override string Readout()
    {
        int e = emissionStrip.Selected;
        float doseRate = Running ? Bands[e].dose * Level * doseScale : 0f;
        string burst = Time.time >= burstReadyAt ? $"<color={TerminalScreen.Green}>{Loc.T("READY")}</color>" : $"<color={TerminalScreen.Amber}>{Loc.T("CHARGING")}</color>";
        string key = Running ? $"<color={TerminalScreen.Red}>{Loc.T("ARMED")}</color>" : $"<color={TerminalScreen.Dim}>{Loc.T("SAFE")}</color>";
        var name = TerminalScreen.Column(11, "OUTPUT", "ABSORPTION", "MASS FLUCT");
        return
            $"{Loc.T("EMISSION")} <color={TerminalScreen.White}>{Loc.T(Emissions[e]),-11}</color> {Loc.T("TUNING")} {TuningLabel(e, tuningDial.Index),-9} {Loc.T("INTENSITY")} {Loc.T(Intensities[intensityStick.Index])}\n" +
            $"{Loc.T("KEY")} {key}   {Loc.Desk("BURST")} {burst}   {Loc.T("DOSE")} {dose:0.0} mSv\n" +
            $"{name[0]}{doseRate,6:0.0} mSv/h {TerminalScreen.Meter(doseRate / 270f, 30, doseRate > 120f ? TerminalScreen.Red : TerminalScreen.Amber)}\n" +
            $"{name[1]}{absorption * 100f,6:0} %     {TerminalScreen.Meter(absorption, 30)}\n" +
            $"{name[2]}{TerminalScreen.Wave(0.1f + agitation * 0.9f, 1.2f + agitation * 3f, Time.time, 44)}\n" +
            $"{AgitationLine()}";
    }
}
