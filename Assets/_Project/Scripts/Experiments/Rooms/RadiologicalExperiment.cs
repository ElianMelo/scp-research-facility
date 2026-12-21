using UnityEngine;

/// <summary>
/// SCP-650 radiological experiment. The key switch arms the emitters (runs the session). The
/// strip picks the emission type, the dial tunes it (wavelength, energy or band) and the joystick
/// sets the intensity. Each session SCP-650 absorbs one emission at one tuning: the absorption
/// gauge shows how close the operator is, and absorbed energy is the data. Dose builds up and
/// agitates it, ionizing radiation most. The guarded switch fires a burst: a lot of data and a
/// lot of agitation.
/// </summary>
public class RadiologicalExperiment : ExperimentController
{
    public static readonly string[] Emissions = { "ULTRAVIOLET", "X-RAY", "GAMMA", "INFRARED", "MICROWAVE", "VISIBLE" };
    public static readonly string[] Intensities = { "LOW", "MEDIUM", "HIGH" };
    public static readonly string[] KeyPositions = { "SAFE", "ARMED" };
    public const int TuningSteps = 21;

    // Per emission: tuning range, unit, dose rate (mSv/h at low intensity), how much it agitates.
    static readonly (float from, float to, string unit, string format, float dose, float harm)[] Bands =
    {
        (200f, 380f, "nm", "0", 8f, 0.3f),
        (10f, 150f, "keV", "0", 40f, 1.0f),
        (0.1f, 2.5f, "MeV", "0.00", 90f, 1.6f),
        (750f, 1400f, "nm", "0", 2f, 0.1f),
        (1f, 300f, "GHz", "0", 4f, 0.3f),
        (380f, 750f, "nm", "0", 1f, 0.05f),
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

    // How much data a unit of each emission is worth when the statue takes it: ionizing sources most.
    static readonly float[] EmissionValue = { 1.0f, 1.6f, 2.2f, 0.8f, 1.0f, 0.6f };
    float doseScale = 1f;
    bool reportedNear;
    public Color BeamColor => EmissionColor(emissionStrip.Selected, tuningDial.Index);
    /// <summary>BURST pressed (the discharge follows BurstWindup later): the fraction the subject absorbs.</summary>
    public event System.Action<float> BurstFired;

    int resonantEmission, resonantTuning;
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

    /// <summary>Each session the statue takes one of the emissions the desk can produce.</summary>
    static int PickResonantEmission()
    {
        var open = new System.Collections.Generic.List<int> { 5, 3 };
        if (ResearchProgress.Has("r_uv")) { open.Add(0); open.Add(4); }
        if (ResearchProgress.Has("r_ion")) { open.Add(1); open.Add(2); }
        return open[Random.Range(0, open.Count)];
    }

    protected override string StandbyHint => "Pick an emission, tune it, then turn the key to ARMED.";
    protected override string RunningHint => "Tune for highest ABSORPTION. BURST when READY. Watch DOSE.";
    protected override string ReadoutTitle => "RADIATION CONTROL";

    protected override void Start()
    {
        resonantEmission = PickResonantEmission();
        resonantTuning = Random.Range(2, TuningSteps - 2);
        emissionStrip.Select(5, false);
        tuningDial.SetIndex(TuningSteps / 2, false);
        emissionStrip.Changed += i => { screen.Log($"Emission type: {Emissions[i]}."); reportedLock = reportedNear = false; };
        tuningDial.Changed += i => reportedLock = reportedNear = false;
        intensityStick.Changed += i => screen.Log($"Output intensity: {Intensities[i]}.");
        armKey.Changed += i => { if (i == 1) StartSession(); else StopSession("Emitters disarmed."); };
        burstSwitch.Pressed += Burst;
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
        if (e == resonantEmission) return tuning;
        // Neighbouring parts of the spectrum leak a little.
        bool spectral(int k) => k == 0 || k == 3 || k == 5;
        return spectral(e) && spectral(resonantEmission) ? 0.12f * tuning : 0.03f;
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
            && Mathf.Abs(tuningDial.Index - resonantTuning) <= 3 && absorption < 0.85f)
        {
            screen.Log($"SCOPE: absorption peak near {TuningLabel(resonantEmission, resonantTuning)}.", TerminalScreen.Dim);
            reportedNear = true;
        }

        float before = agitation;
        agitation += dt * (absorption * 0.02f * Level + band.harm * 0.01f * Level + Mathf.Clamp01(dose / 60f) * 0.05f - 0.035f);
        if (before < 0.5f && agitation >= 0.5f) screen.Log($"{subjectId}: mass fluctuation detected.", TerminalScreen.Amber);
        if (before < 0.8f && agitation >= 0.8f) screen.Log($"{subjectId} has moved. Observation compromised.", TerminalScreen.Red);
        if (!reportedLock && absorption > 0.85f)
        {
            screen.Log($"Strong absorption at {TuningLabel(emissionStrip.Selected, tuningDial.Index)}.", TerminalScreen.Green);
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
        agitation += 0.25f + (emissionStrip.Selected == 2 ? 0.15f : 0f);
        dose += Bands[emissionStrip.Selected].dose * 0.4f;
        screen.Log($"Burst fired: {Emissions[emissionStrip.Selected]} at {TuningLabel(emissionStrip.Selected, tuningDial.Index)}.", TerminalScreen.Amber);
        screen.Log(a > 0.6f ? "Subject absorbed the burst." : "Burst scattered. Little absorbed.");
        // The flash blinds the camera and trips the chamber lights; what it soaks up, it can give back.
        Provoke(Anomaly.LostSight, 0.35f);
        Provoke(Anomaly.RadiantBleed, 0.15f + 0.2f * a);
    }

    protected override void ResetEnvironment()
    {
        if (armKey != null) armKey.SetIndex(0, false);
    }

    protected override void OnStartRefused()
    {
        if (armKey != null) armKey.SetIndex(0, false);
    }

    // ---------------------------------------------------------------- interference

    public override Anomaly[] Interferences => new[] { Anomaly.LostSight, Anomaly.BehindYou, Anomaly.RadiantBleed };

    /// <summary>
    /// Light in the visible and ultraviolet glares on the camera and loads the lighting circuits
    /// (650 moves when it is not seen); what it absorbs drives it to move towards whoever watches it;
    /// the dose it soaks up, ionizing sources most, it gives back to the control room.
    /// </summary>
    public override float Provocation(Anomaly anomaly)
    {
        if (!Running) return 0f;
        int e = emissionStrip.Selected;
        switch (anomaly)
        {
            case Anomaly.LostSight:
                return (e == 5 || e == 0 ? 0.012f * Level : 0.002f);
            case Anomaly.BehindYou:
                return absorption * 0.04f * Level;
            case Anomaly.RadiantBleed:
                return Mathf.Clamp01(dose / 60f) * 0.06f + (e == 1 || e == 2 ? 0.015f * Level : 0f);
        }
        return 0f;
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
        string burst = Time.time >= burstReadyAt ? $"<color={TerminalScreen.Green}>READY</color>" : $"<color={TerminalScreen.Amber}>CHARGING</color>";
        string key = Running ? $"<color={TerminalScreen.Red}>ARMED</color>" : $"<color={TerminalScreen.Dim}>SAFE</color>";
        return
            $"EMISSION <color={TerminalScreen.White}>{Emissions[e],-11}</color> TUNING {TuningLabel(e, tuningDial.Index),-9} INTENSITY {Intensities[intensityStick.Index]}\n" +
            $"KEY {key}   BURST {burst}   DOSE {dose:0.0} mSv\n" +
            $"OUTPUT     {doseRate,6:0.0} mSv/h {TerminalScreen.Meter(doseRate / 270f, 30, doseRate > 120f ? TerminalScreen.Red : TerminalScreen.Amber)}\n" +
            $"ABSORPTION {absorption * 100f,6:0} %     {TerminalScreen.Meter(absorption, 30)}\n" +
            $"MASS FLUCT {TerminalScreen.Wave(0.1f + agitation * 0.9f, 1.2f + agitation * 3f, Time.time, 44)}\n" +
            $"{AgitationLine()}";
    }
}
