using UnityEngine;

/// <summary>
/// Radiological exposure, on whichever subject is in the chamber. The key switch arms the emitters
/// (runs the session). The strip picks the emission type, the dial tunes it (wavelength, energy or
/// band) and the joystick sets the intensity. The subject takes each emission in at one place on the dial, its
/// peak, which the absorption gauge gives away: what it absorbs multiplies the knowledge that comes in, more with
/// the emissions its profile takes in well (SCP-650 takes any, and all of it). On its peak each emission brings
/// out one emotion, another in every subject: some pay and stir it up, others calm it, so it pays to have found
/// the peak of a calm one before it is needed. A peak that is held for a while moves on; the others stay. Glare,
/// ionizing sources, the dose building up and what it absorbs are the subject's stimuli too. The guarded switch
/// fires a burst: a lot of knowledge at once, and a flash.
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

    // How much each emission is worth when the subject takes it: ionizing sources most.
    static readonly float[] EmissionValue = { 1.0f, 1.6f, 2.2f, 0.8f, 1.0f, 0.6f };
    float doseScale = 1f;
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

    /// <summary>Where on the dial the subject takes each emission in, which of them have been found this run, and how long the one in use stays.</summary>
    readonly int[] peaks = new int[Emissions.Length];
    readonly bool[] found = new bool[Emissions.Length];
    float peakLeft, onPeak;
    /// <summary>Seconds a peak stays while it is held.</summary>
    static readonly Vector2 PeakStays = new Vector2(20f, 34f);
    // How near the tuning is to the peak, 0 to 1, as the gauge follows it.
    float near;
    float burstFlashAt = -1f;
    float absorption;
    float dose;
    float burstReadyAt;
    float burstFlash;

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

    void PickPeaks()
    {
        for (int e = 0; e < peaks.Length; e++) peaks[e] = Random.Range(2, TuningSteps - 2);
        peakLeft = Random.Range(PeakStays.x, PeakStays.y);
    }

    /// <summary>The subject has had enough of it there: the peak goes a good way along the dial, and has to be found again.</summary>
    void MovePeak(int e)
    {
        int was = peaks[e];
        for (int i = 0; i < 20 && Mathf.Abs(peaks[e] - was) < 5; i++) peaks[e] = Mathf.Clamp(was + Random.Range(5, 10) * (Random.value < 0.5f ? -1 : 1), 2, TuningSteps - 3);
        found[e] = false;
        peakLeft = Random.Range(PeakStays.x, PeakStays.y);
        UiSounds.Clunk();
        screen.Log(Loc.F("THE PEAK HAS MOVED. {0} takes nothing in at {1} any more.", subjectId, TuningLabel(e, was)), TerminalScreen.Amber);
        Study.Found("moves");
    }

    /// <summary>How much of an emission the subject takes in at most: all it can of those its profile is open to, less of the rest.</summary>
    float Cap(int e) => Profile.AbsorptionCap * (Profile.Resonances == null || System.Array.IndexOf(Profile.Resonances, e) >= 0 ? 1f : 0.65f);
    /// <summary>How near the dial is to an emission's peak, 0 to 1.</summary>
    float Nearness(int e) => Mathf.Exp(-Mathf.Pow((tuningDial.Index - peaks[e]) / 3f, 2f));

    public override System.Collections.Generic.IEnumerable<PanelControl[]> Fallible => new[]
    {
        new PanelControl[] { tuningDial }, new PanelControl[] { intensityStick }, new PanelControl[] { burstSwitch }, emissionStrip.Zones,
    };

    protected override string StandbyHint => "Pick an emission, tune it, then turn the key to ARMED.";
    protected override string RunningHint => NeedsCalm ? "It is stirring. Change to an emission that calms it, and find its peak."
        : "Tune until ABSORPTION peaks, and stay there. Each emission brings out its own emotion.";
    /// <summary>The harder the beam, the harder the subject feels whatever it feels.</summary>
    public override Vector2 Temper => base.Temper * (1f + 0.12f * (Level - 1f));
    protected override string ReadoutTitle => "RADIATION CONTROL";

    protected override void Start()
    {
        PickPeaks();
        emissionStrip.Select(5, false);
        tuningDial.SetIndex(TuningSteps / 2, false);
        emissionStrip.Changed += i => { screen.Log(Loc.F("Emission type: {0}.", Loc.T(Emissions[i]))); near = onPeak = 0f; };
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

    float Level => intensityStick.Index + 1f;

    protected override void Simulate(float dt)
    {
        int e = emissionStrip.Selected;
        var band = Bands[e];
        near = Mathf.MoveTowards(near, Nearness(e), dt * 1.5f);
        absorption = near * Cap(e);
        float doseRate = band.dose * Level * doseScale;
        dose += doseRate * dt / 60f;
        dose = Mathf.Max(0f, dose - dt * 0.4f);
        Boost("ABSORPTION", 1f + absorption * (0.6f + 0.4f * Level) * (0.3f + 0.6f * EmissionValue[e]));
        onPeak = near > 0.6f ? onPeak + dt : 0f;
        Study.Hold("near", near > 0.6f, 2f, dt);
        Study.Hold("dose", dose > 1.5f, 20f, dt);
        Study.Hold("output", Level > 2.5f && near > 0.5f, 6f, dt);
        // Found once it has been on it; with the scope, as soon as it is near.
        bool seen = near > 0.85f, scoped = !seen && Mathf.Abs(tuningDial.Index - peaks[e]) <= 5 && ResearchProgress.Has("r_scope");
        if (!found[e] && (seen || scoped))
        {
            found[e] = true;
            screen.Log(Loc.F(seen ? "Strong absorption at {0}." : "SCOPE: absorption peak near {0}.", TuningLabel(e, seen ? tuningDial.Index : peaks[e])), TerminalScreen.Green);
        }
        if (near > 0.5f && (peakLeft -= dt) <= 0f) MovePeak(e);

        // On its peak the emission brings out its emotion: that is what stirs the subject, or calms it. Its profile says
        // what glare, heat, ionizing sources, the dose and the energy it takes in do to it besides.
        float level = Level / 3f;
        Sense(Stimulus.Ultraviolet + e, near);
        Sense(Stimulus.Glare, band.glare * level);
        Sense(Stimulus.Heat, band.heat * level);
        Sense(Stimulus.Ionizing, band.ionizing * level);
        Sense(Stimulus.Dose, Mathf.Clamp01(dose / 60f));
        Sense(Stimulus.Absorbed, absorption * level);
        UpdateChamber(dt, true);
    }

    protected override void Idle(float dt)
    {
        absorption = Mathf.MoveTowards(absorption, 0f, dt);
        near = onPeak = 0f;
        dose = Mathf.Max(0f, dose - dt * 0.8f);
        UpdateChamber(dt, false);
    }

    void Burst()
    {
        if (!Running) { screen.Log("Emitters not armed.", TerminalScreen.Amber); return; }
        if (Time.time < burstReadyAt) { screen.Log("Burst capacitors charging.", TerminalScreen.Amber); return; }
        burstReadyAt = Time.time + Recharge;
        burstFlashAt = Time.time + BurstWindup;
        float a = Nearness(emissionStrip.Selected) * Cap(emissionStrip.Selected);
        BurstFired?.Invoke(a);
        Collect((4f * a + 0.5f) * (0.5f + 0.5f * EmissionValue[emissionStrip.Selected]));
        if (a > 0.5f) Study.Found("burst");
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
        int at = tuningDial.Index, peak = peaks[e];
        // The dial, with the peak on it once it has been found.
        string dial = TerminalScreen.Bar(at, 0f, TuningSteps - 1f, found[e] ? peak - 2f : -9f, found[e] ? peak + 2f : -8f, TuningSteps);
        string where = onPeak > 0f ? $"<color={TerminalScreen.Green}>{Loc.T("ON THE PEAK")} {onPeak:0} s</color>"
            : found[e] ? $"<color={TerminalScreen.Amber}>{TuningLabel(e, peak)}</color>" : $"<color={TerminalScreen.Dim}>???</color>";
        return
            $"{Loc.T("EMISSION")} <color={TerminalScreen.White}>{Loc.T(Emissions[e]),-11}</color> {Loc.T("TUNING")} {TuningLabel(e, tuningDial.Index),-9} {Loc.T("INTENSITY")} {Loc.T(Intensities[intensityStick.Index])}\n" +
            $"{Loc.T("KEY")} {key}   {Loc.Desk("BURST")} {burst}   {Loc.T("DOSE")} {dose:0.0} mSv  <color={(doseRate > 120f ? TerminalScreen.Red : TerminalScreen.Dim)}>+{doseRate:0} mSv/h</color>\n" +
            $"{Loc.T("ABSORPTION")} {absorption * 100f,3:0} % {TerminalScreen.Meter(absorption, 16, near > 0.6f ? TerminalScreen.Green : TerminalScreen.Amber)}  {Loc.T("PEAK")} {dial} {where}\n" +
            $"{Brought(Stimulus.Ultraviolet + e, "HOLD THE PEAK TO FIND OUT")}\n{Moods(Choices())}\n" +
            $"{AgitationLine()}";
    }

    /// <summary>What the keys of the emission strip have printed on them.</summary>
    static readonly string[] KeyNames = { "UV", "X-RAY", "GAMMA", "INFRA", "MICRO", "VISIBLE" };

    System.Collections.Generic.IEnumerable<(string, Stimulus, bool)> Choices()
    {
        for (int i = 0; i < KeyNames.Length; i++)
            if (!emissionStrip.Zone(i).Sealed) yield return (KeyNames[i], Stimulus.Ultraviolet + i, i == emissionStrip.Selected);
    }
}
