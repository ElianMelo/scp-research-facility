using UnityEngine;

/// <summary>
/// Thermal conditioning, on whichever subject is in the chamber. The operator picks a thermal
/// profile on the preset strip, then holds the chamber temperature inside the profile's band with
/// the cold and hot buttons while it drifts and the chamber pulls back towards room temperature.
/// Humidity and pressure sliders match the profile for full data. The lever runs the session;
/// toggles: recording, chamber lights, emergency vent. Holding the band settles any subject; what
/// the heat, cold, thin or dry air and darkness do to it is in its profile (SCP-939 hates heat).
/// </summary>
public class ThermalExperiment : ExperimentController
{
    struct ThermalProfile
    {
        public string Name;
        public float Temperature, Band, Humidity, Pressure, Value;
        public ThermalProfile(string name, float t, float band, float humidity, float pressure, float value)
        {
            Name = name; Temperature = t; Band = band; Humidity = humidity; Pressure = pressure; Value = value;
        }
    }

    public static readonly string[] ProfileNames = { "CRYOGENICS", "COLD", "NEUTRAL", "HOT", "INCINERATION", "VACUUM" };
    public static readonly string[] HumiditySteps = { "0 %", "25 %", "50 %", "75 %", "100 %" };
    public static readonly string[] PressureSteps = { "5 kPa", "25 kPa", "50 kPa", "75 kPa", "101 kPa" };
    public static readonly string[] PowerSteps = { "1", "2", "3", "4", "5" };
    static readonly float[] HumidityValues = { 0, 25, 50, 75, 100 };
    static readonly float[] PressureValues = { 5, 25, 50, 75, 101.3f };

    static readonly ThermalProfile[] Profiles =
    {
        new ThermalProfile("CRYOGENICS", -150f, 15f, 0f, 101.3f, 3.0f),
        new ThermalProfile("COLD", -20f, 8f, 25f, 101.3f, 1.5f),
        new ThermalProfile("NEUTRAL", 22f, 5f, 50f, 101.3f, 0.6f),
        new ThermalProfile("HOT", 70f, 8f, 75f, 101.3f, 1.6f),
        new ThermalProfile("INCINERATION", 300f, 30f, 0f, 101.3f, 4.0f),
        new ThermalProfile("VACUUM", 22f, 10f, 0f, 5f, 3.0f),
    };

    const float Ambient = 22f;

    public static readonly Instrument[] Instruments =
    {
        new Instrument("TEMP \u00b0C", "-200", "400", 0.83f), new Instrument("HUMIDITY %", "0", "100"),
        new Instrument("PRESSURE kPa", "0", "120"), new Instrument("ACTIVITY", "0", "10", 0.7f),
    };

    public override float Reading(int instrument) => instrument switch
    {
        0 => Mathf.InverseLerp(-200f, 400f, temperature),
        1 => humidity / 100f,
        2 => pressure / 120f,
        _ => Mood,
    };

    [Header("Controls")]
    [SerializeField] ZoneSelector profileStrip;
    [SerializeField] PushButton coldButton;
    [SerializeField] PushButton hotButton;
    [SerializeField] StepControl powerKnob;
    [SerializeField] StepControl humiditySlider;
    [SerializeField] StepControl pressureSlider;
    [SerializeField] StepControl sessionLever;
    [SerializeField] StepControl recordToggle;
    [SerializeField] StepControl lightsToggle;
    [SerializeField] StepControl ventToggle;

    [Header("Chamber")]
    [SerializeField] Light tubeLight;
    [SerializeField] Light heatLamp;
    [SerializeField] Light fillLight;

    float temperature = Ambient;
    float velocity;
    float humidity = 50f;
    float pressure = 101.3f;
    float inBandTime;
    bool wasInBand;
    float rate;
    float grace;

    // Seconds after a start or a profile change before being out of range starts to stress the subject.
    const float GraceSeconds = 10f;

    ThermalProfile Current => Profiles[profileStrip != null ? profileStrip.Selected : 2];
    bool Venting => ventToggle != null && ventToggle.Index == 1;

    // Read by the chamber effects (ThermalChamberVfx).
    public const float AmbientTemperature = Ambient;
    public float Temperature => temperature;
    public float Humidity => humidity;
    public float Pressure => pressure;
    public bool VentOpen => Venting;
    public bool InBand => Running && inBandTime > 0f;
    public float TargetTemperature => Current.Temperature;
    public bool LightsOn => lightsToggle == null || lightsToggle.Index == 1;
    /// <summary>A COLD (-1) or HEAT (+1) injection fired, with the power setting 1 to 5.</summary>
    public event System.Action<int, int> Injected;

    public void ConfigureControls(ZoneSelector strip, PushButton cold, PushButton hot, StepControl power, StepControl hum,
        StepControl press, StepControl lever, StepControl rec, StepControl lights, StepControl vent)
    {
        profileStrip = strip; coldButton = cold; hotButton = hot; powerKnob = power; humiditySlider = hum;
        pressureSlider = press; sessionLever = lever; recordToggle = rec; lightsToggle = lights; ventToggle = vent;
    }

    public void ConfigureChamber(Light tube, Light heat, Light fill)
    {
        tubeLight = tube; heatLamp = heat; fillLight = fill;
    }

    float bandScale = 1f, driftScale = 1f;

    protected override UpgradeStat DataStat => UpgradeStat.ThermalData;

    /// <summary>
    /// The first run has the lever, the COLD and HEAT injectors and the COLD and NEUTRAL profiles;
    /// the research grid fits the rest.
    /// </summary>
    protected override void ApplyResearch()
    {
        SealZones(profileStrip, (0, "t_cryo"), (3, "t_hot"), (4, "t_incin"), (5, "t_vacuum"));
        if (Seal(powerKnob, "t_power")) powerKnob.SetIndex(0, false);
        Seal(humiditySlider, "t_humid");
        Seal(pressureSlider, "t_press");
        if (Seal(ventToggle, "t_vent")) ventToggle.SetIndex(0, false);
        if (Seal(lightsToggle, "t_lights")) lightsToggle.SetIndex(1, false);
        bandScale = 1f + ResearchProgress.Stat(UpgradeStat.ThermalBand);
        driftScale = Mathf.Max(0.2f, 1f - ResearchProgress.Stat(UpgradeStat.ThermalDrift));
    }

    public override System.Collections.Generic.IEnumerable<PanelControl[]> Fallible => new[]
    {
        new PanelControl[] { coldButton }, new PanelControl[] { hotButton }, new PanelControl[] { powerKnob }, new PanelControl[] { humiditySlider },
        new PanelControl[] { pressureSlider }, new PanelControl[] { recordToggle }, new PanelControl[] { lightsToggle }, profileStrip.Zones,
    };

    float Band => Current.Band * bandScale;

    protected override string StandbyHint => "Select a profile, then push the lever forward to start.";
    protected override string RunningHint => "Hold TEMP in the band with COLD / HEAT. Match HUMID and PRESS.";
    protected override string ReadoutTitle => "THERMAL CONTROL SYSTEM";

    protected override void Start()
    {
        profileStrip.Select(2, false);
        profileStrip.Changed += i =>
        {
            var p = Profiles[i];
            screen.Log(Loc.F("Thermal profile: {0}. Target {1} °C ±{2}.", Loc.T(p.Name), $"{p.Temperature:0}", $"{p.Band:0}"));
            inBandTime = 0f;
            grace = GraceSeconds;
        };
        coldButton.Pressed += () => Nudge(-1);
        hotButton.Pressed += () => Nudge(1);
        humiditySlider.Changed += i => screen.Log(Loc.F("Humidity set to {0}.", HumiditySteps[i]));
        pressureSlider.Changed += i => screen.Log(Loc.F("Pressure set to {0}.", PressureSteps[i]));
        sessionLever.Changed += i => { if (i == 1) StartSession(); else StopSession(); };
        recordToggle.Changed += i => SetRecording(i == 1);
        lightsToggle.Changed += i => screen.Log(i == 1 ? "Chamber lights ON." : "Chamber lights OFF.");
        ventToggle.Changed += i =>
        {
            if (i == 1) Emergency();
            else screen.Log("Emergency vent closed.");
        };
        // The vent asks for a hand once the subject is about to break out.
        ventToggle.LitBy(() => ventToggle.Index > 0 ? 1.15f : Running && agitation > 0.8f ? GlowSignal.Ready : GlowSignal.Idle);
        recording = recordToggle.Index == 1;
        base.Start();
    }


    void Nudge(int direction)
    {
        if (!Running)
        {
            screen.Log("Thermal systems on standby. Start the experiment first.", TerminalScreen.Amber);
            return;
        }
        // Each press is sized to the profile's distance from room temperature, so extreme
        // profiles take a few presses to reach and holding them is a steady job.
        float span = Mathf.Max(20f, Mathf.Abs(Current.Temperature - Ambient)) / 40f;
        velocity += direction * (powerKnob.Index + 1) * 3f * span;
        Injected?.Invoke(direction, powerKnob.Index + 1);
    }

    protected override void Simulate(float dt)
    {
        var p = Current;
        if (Venting)
        {
            Settle(dt, 3f);
            rate = 0f;
            agitation -= dt * 0.08f;
            SenseChamber(0f);
            UpdateChamber();
            return;
        }

        float distance = Mathf.Abs(p.Temperature - Ambient);
        velocity += (Mathf.PerlinNoise(Time.time * 0.35f, 4.2f) - 0.5f) * (2f + distance * 0.04f) * dt * 2.5f * driftScale;
        velocity += (Ambient - temperature) * 0.02f * dt;
        velocity *= Mathf.Exp(-0.8f * dt);
        temperature = Mathf.Clamp(temperature + velocity * dt, -200f, 400f);
        humidity = Mathf.MoveTowards(humidity, HumidityValues[humiditySlider.Index], 8f * dt);
        pressure = Mathf.MoveTowards(pressure, PressureValues[pressureSlider.Index], 15f * dt);

        float tempError = Mathf.Abs(temperature - p.Temperature) / Band;
        bool inBand = tempError <= 1f;
        float humError = Mathf.Clamp01(Mathf.Abs(humidity - p.Humidity) / 25f);
        float presError = Mathf.Clamp01(Mathf.Abs(pressure - p.Pressure) / 30f);
        rate = inBand ? p.Value * (1f - 0.35f * humError - 0.35f * presError) : 0f;
        Collect(rate * dt);
        inBandTime = inBand ? inBandTime + dt : 0f;

        // Logged with a little hysteresis, so a reading wobbling on the edge doesn't flood the log.
        if (inBand && !wasInBand || !inBand && wasInBand && tempError > 1.15f)
        {
            if (inBand) screen.Log(Loc.F("Temperature stabilized at {0} °C.", $"{temperature:0}"), TerminalScreen.Green);
            else screen.Log(Loc.F("Temperature out of range ({0} °C).", $"{temperature:0}"), TerminalScreen.Amber);
            wasInBand = inBand;
        }

        // Held in the band, any subject settles; a chamber swinging out of it stresses it.
        grace = Mathf.Max(0f, grace - dt);
        float strain = inBand || grace > 0f ? 0f : Mathf.Clamp01((tempError - 1f) / 3f);
        agitation += (inBand ? -0.03f : 0.036f * strain) * dt;
        SenseChamber(strain);
        UpdateChamber();
    }

    /// <summary>What the chamber's air is doing to the subject; its profile says how it takes each.</summary>
    void SenseChamber(float strain)
    {
        Sense(Stimulus.Heat, Mathf.Clamp01((temperature - 30f) / 120f));
        Sense(Stimulus.Cold, Mathf.Clamp01((Ambient - temperature) / 170f));
        Sense(Stimulus.Vacuum, Mathf.Clamp01((101.3f - pressure) / 96f));
        Sense(Stimulus.Dry, Mathf.Clamp01((50f - humidity) / 50f));
        Sense(Stimulus.Damp, Mathf.Clamp01((humidity - 50f) / 50f));
        Sense(Stimulus.Airflow, Venting ? 1f : 0f);
        Sense(Stimulus.Dark, LightsOn ? 0f : 1f);
        Sense(Stimulus.Strain, strain);
    }

    protected override void Idle(float dt)
    {
        Settle(dt, 0.3f);
        rate = 0f;
        UpdateChamber();
    }

    void Settle(float dt, float speed)
    {
        velocity = Mathf.Lerp(velocity, 0f, dt * 2f);
        temperature = Mathf.Lerp(temperature, Ambient, dt * speed);
        humidity = Mathf.MoveTowards(humidity, 50f, 10f * dt * speed);
        pressure = Mathf.MoveTowards(pressure, 101.3f, 20f * dt * speed);
    }

    protected override void ResetEnvironment()
    {
        velocity = 0f;
        if (sessionLever != null) sessionLever.SetIndex(0, false);
    }

    protected override void OnSessionStarted() => grace = GraceSeconds;

    protected override void OnSessionStopped()
    {
        if (sessionLever != null) sessionLever.SetIndex(0, false);
    }

    protected override void OnStartRefused()
    {
        if (sessionLever != null) sessionLever.SetIndex(0, false);
    }

    void UpdateChamber()
    {
        float cold = Mathf.Clamp01((Ambient - temperature) / 170f);
        float hot = Mathf.Clamp01((temperature - Ambient) / 280f);
        if (tubeLight != null)
        {
            var neutral = new Color(0.85f, 0.9f, 1f);
            tubeLight.color = cold > 0 ? Color.Lerp(neutral, new Color(0.35f, 0.65f, 1f), cold) : Color.Lerp(neutral, new Color(1f, 0.4f, 0.12f), hot);
            tubeLight.intensity = 5f + hot * 6f + cold * 2f;
        }
        if (heatLamp != null) heatLamp.intensity = Mathf.Clamp01((temperature - 30f) / 150f) * 5f;
        if (fillLight != null) fillLight.enabled = LightsOn;
    }

    protected override string Readout()
    {
        var p = Current;
        string state = Running
            ? (inBandTime > 0 ? $"<color={TerminalScreen.Green}>{Loc.T("IN RANGE")} {FormatTime(inBandTime)}</color>" : $"<color={TerminalScreen.Amber}>{Loc.T("OUT OF RANGE")}</color>")
            : $"<color={TerminalScreen.Dim}>{Loc.T("STANDBY")}</color>";
        if (Venting) state = $"<color={TerminalScreen.Red}>{Loc.T("VENTING")}</color>";
        var name = TerminalScreen.Column(6, "TEMP", "HUMID", "PRESS");
        return
            $"{Loc.T("PROFILE")} <color={TerminalScreen.White}>{Loc.T(p.Name),-12}</color> {Loc.T("TARGET")} {p.Temperature,4:0} °C ±{Band:0}  {Loc.Desk("POWER")} {powerKnob.Index + 1}/5  {state}\n" +
            $"{name[0]}{temperature,6:0.0} °C  {TerminalScreen.Bar(temperature, -200f, 400f, p.Temperature - Band, p.Temperature + Band, 44)}\n" +
            $"{name[1]}{humidity,6:0} %   {TerminalScreen.Bar(humidity, 0f, 100f, p.Humidity - 12.5f, p.Humidity + 12.5f, 44)}\n" +
            $"{name[2]}{pressure,6:0.0} kPa {TerminalScreen.Bar(pressure, 0f, 110f, p.Pressure - 12f, p.Pressure + 12f, 44)}\n" +
            $"{AgitationLine()}   {Loc.T("DATA RATE")} {rate:0.0}/s";
    }
}
