using System.Linq;
using UnityEngine;

/// <summary>
/// Thermal conditioning, on whichever subject is in the chamber. Two things are worked: the TEMPERATURE lever,
/// which reads the temperature it is set to (upright where the profile rests, to the left colder, to the right hotter;
/// the chamber follows it by itself, slowly), and the profiles. A target temperature is drawn within the profile's
/// range and drawn again now and then; the nearer the chamber is to it the more knowledge comes in. Held on it, each
/// profile brings out one emotion of the subject, another in every subject (EmotionCatalog), for as long as it is
/// held: some pay a great deal and stir the subject up in a quarter of a minute, others pay little and calm it.
/// Going from one to the other in time is the game: nothing else calms the subject, stopping least of all. The
/// profile also says which way pays: HOT is worth more the hotter it gets, COLD the colder. A temperature that
/// swings stirs the subject by itself. Air that matches the profile is worth a quarter more for its humidity and a quarter for its pressure,
/// once there are sliders to set them by. The other lever
/// runs the session; toggles: recording, chamber lights, emergency vent. What the heat, cold, thin or dry air
/// and darkness do to a subject besides is in its profile (SCP-939 hates heat).
/// </summary>
public class ThermalExperiment : ExperimentController
{
    struct ThermalProfile
    {
        public string Name;
        /// <summary>Where the lever sends the chamber: all the way to the left, upright, and all the way to the right.</summary>
        public float Coldest, Rest, Hottest;
        /// <summary>Targets are drawn between these; within Band of one it counts as reached.</summary>
        public float Low, High, Band;
        /// <summary>Which way pays: 1 the hotter the better, -1 the colder, 0 neither. And how much more at the end of it.</summary>
        public int Toward;
        public float Worth;
        public float Humidity, Pressure;

        public ThermalProfile(string name, float coldest, float rest, float hottest, float low, float high, float band, int toward, float worth, float humidity, float pressure)
        {
            Name = name; Coldest = coldest; Rest = rest; Hottest = hottest; Low = low; High = high; Band = band; Toward = toward; Worth = worth; Humidity = humidity; Pressure = pressure;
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
        new ThermalProfile("CRYOGENICS", -195f, -120f, -45f, -175f, -65f, 11f, -1, 0.7f, 0f, 50f),
        new ThermalProfile("COLD", -75f, -20f, 35f, -60f, 20f, 7f, -1, 0.25f, 25f, 75f),
        new ThermalProfile("NEUTRAL", -8f, 22f, 52f, 0f, 44f, 4f, 0, 0f, 50f, 101.3f),
        new ThermalProfile("HOT", 20f, 80f, 140f, 34f, 126f, 8f, 1, 0.4f, 75f, 101.3f),
        new ThermalProfile("INCINERATION", 60f, 230f, 400f, 90f, 370f, 24f, 1, 1.1f, 0f, 101.3f),
        new ThermalProfile("VACUUM", -38f, 22f, 82f, -24f, 68f, 7f, 0, 0.6f, 0f, 5f),
    };

    /// <summary>The TEMPERATURE lever's positions: so many to either side of upright, which is where the profile rests. What each reads is the profile's (SetAt).</summary>
    public const int LeverSide = 8;
    public static readonly string[] LeverLabels = System.Linq.Enumerable.Range(-LeverSide, LeverSide * 2 + 1).Select(i => i.ToString("+0;-0;0")).ToArray();

    /// <summary>What being right on the target adds to the rate, and what the profile's own humidity and its pressure each add.</summary>
    const float TargetWorth = 0.75f, AirWorth = 0.25f;
    /// <summary>
    /// Agitation: what a swinging temperature costs a second at its worst, and what each turn of a swing adds. All the
    /// rest is the emotion's (Temper).
    /// </summary>
    const float SwingStir = 0.03f, TurnStir = 0.035f;
    protected override float Touchiness => 0.5f;
    /// <summary>Seconds a target stays.</summary>
    static readonly Vector2 TargetStays = new Vector2(20f, 34f);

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
    [SerializeField] StepControl temperatureLever;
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
    // What the lever has the burners and the coolant at, -1 to 1: they take a moment to follow it.
    float drive;
    float humidity = 50f;
    float pressure = 101.3f;
    float target = Ambient;
    float targetLeft;
    float closeness, along, swing;
    // How fast the temperature moves, smoothed, against how fast this profile's can; and which way it last went in earnest.
    float pace, lastWay;
    float inBandTime;
    bool wasInBand;
    float grace;
    float swingLogged = -99f;
    int leverWas;
    float moved, movedAt;

    // Seconds after a start or a profile change in which the change of temperature isn't held against the operator.
    const float GraceSeconds = 8f;

    ThermalProfile Current => Profiles[profileStrip != null ? profileStrip.Selected : 2];
    bool Venting => ventToggle != null && ventToggle.Index == 1;

    // Read by the chamber effects (ThermalChamberVfx).
    public const float AmbientTemperature = Ambient;
    public float Temperature => temperature;
    public float Humidity => humidity;
    public float Pressure => pressure;
    public bool VentOpen => Venting;
    public bool InBand => Running && inBandTime > 0f;
    public float TargetTemperature => target;
    /// <summary>How near the temperature is to its target: 1 within the band, 0 far off.</summary>
    public float Closeness => Running ? closeness : 0f;
    /// <summary>How far off it may be and still be on it.</summary>
    public float TargetBand => Band;
    /// <summary>What the lever has it make for.</summary>
    public float LeverTemperature => Set;
    public ZoneSelector ProfileKeys => profileStrip;
    public StepControl TemperatureLever => temperatureLever;
    public StepControl SessionLever => sessionLever;
    public StepControl RecordToggle => recordToggle;
    /// <summary>For the training: says where a profile's next target is, which then stays there until another is asked for (Retarget). Null draws them as usual.</summary>
    public System.Func<int, float> Aims { get; set; }
    /// <summary>A new target, now.</summary>
    public void Retarget() { if (Running) Draw(true); }
    public bool LightsOn => lightsToggle == null || lightsToggle.Index == 1;
    /// <summary>The lever was thrown to the hot side (+1, the burners flare) or to the cold one (-1, coolant is let in), and how far: 1 to 5.</summary>
    public event System.Action<int, int> Injected;

    public void ConfigureControls(ZoneSelector strip, StepControl heating, StepControl power, StepControl hum,
        StepControl press, StepControl lever, StepControl rec, StepControl lights, StepControl vent)
    {
        profileStrip = strip; temperatureLever = heating; powerKnob = power; humiditySlider = hum;
        pressureSlider = press; sessionLever = lever; recordToggle = rec; lightsToggle = lights; ventToggle = vent;
    }

    public void ConfigureChamber(Light tube, Light heat, Light fill)
    {
        tubeLight = tube; heatLamp = heat; fillLight = fill;
    }

    float bandScale = 1f, driftScale = 1f;

    protected override UpgradeStat DataStat => UpgradeStat.ThermalData;

    /// <summary>
    /// The first run has the two levers and the COLD and NEUTRAL profiles;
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
        new PanelControl[] { temperatureLever }, new PanelControl[] { powerKnob }, new PanelControl[] { humiditySlider },
        new PanelControl[] { pressureSlider }, new PanelControl[] { recordToggle }, new PanelControl[] { lightsToggle }, profileStrip.Zones,
    };

    float Band => Current.Band * bandScale;

    protected override string StandbyHint => "Select a profile, then push the EXPERIMENT lever forward to start.";
    protected override string RunningHint => NeedsCalm
        ? "It is stirring. Change to a profile that calms it, and hold its TARGET." : "Hold the TEMPERATURE lever on the TARGET. Each profile brings out its own emotion.";
    protected override string ReadoutTitle => "THERMAL CONTROL SYSTEM";

    protected override void Start()
    {
        profileStrip.Select(2, false);
        profileStrip.Changed += i =>
        {
            var p = Profiles[i];
            screen.Log(Loc.F("Thermal profile: {0}. It rests at {1} °C.", Loc.T(p.Name), $"{p.Rest:0}"));
            Draw(false);
            // The chamber makes for where the lever stands in the new one, with a flare or a jet of coolant.
            float way = Set - temperature;
            if (Running) rush = RushSeconds;
            if (Running && Mathf.Abs(way) > 12f) Injected?.Invoke(way > 0f ? 1 : -1, Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(way) / 45f), 1, 5));
        };
        temperatureLever.Changed += Throw;
        temperatureLever.Reads = i => $"{SetAt(Current, i / (float)LeverSide - 1f):0} \u00b0C";
        // It is as blue as it is cold, and as red as it is hot.
        temperatureLever.LitBy(() =>
        {
            float side = temperatureLever.Index / (float)LeverSide - 1f;
            return new GlowSignal(Running ? GlowSignal.On : GlowSignal.Ready, -1f, Color.Lerp(LeverRest, side < 0f ? LeverCold : LeverHot, Mathf.Sqrt(Mathf.Abs(side))));
        });
        leverWas = temperatureLever.Index;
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

    static readonly Color LeverRest = new Color(0.9f, 0.86f, 0.74f), LeverCold = new Color(0.1f, 0.42f, 1f), LeverHot = new Color(1f, 0.13f, 0.03f);

    /// <summary>The temperature the lever stands for in a profile, from all the way to the left (-1) to all the way to the right (1).</summary>
    static float SetAt(ThermalProfile p, float side) => Mathf.Lerp(p.Rest, side < 0f ? p.Coldest : p.Hottest, Mathf.Abs(side));
    float Set => SetAt(Current, temperatureLever.Index / (float)LeverSide - 1f);

    /// <summary>The lever moved: the burners flare, or coolant hisses in, by how far it went in one throw.</summary>
    void Throw(int to)
    {
        int by = to - leverWas;
        leverWas = to;
        // Set beforehand, it is simply where the chamber goes once the session starts.
        if (!Running) return;
        if (Mathf.Sign(moved) != Mathf.Sign(by)) moved = 0f;
        moved += by;
        movedAt = Time.time;
    }

    /// <summary>Told once the hand has been still for a moment, so that a throw is one flare and not ten.</summary>
    void TellThrow()
    {
        if (moved == 0f || Time.time - movedAt < 0.12f) return;
        Injected?.Invoke(moved > 0f ? 1 : -1, Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(moved) * 0.4f), 1, 5));
        moved = 0f;
    }

    /// <summary>Another target within the profile's range, a good way from the last one.</summary>
    void Draw(bool tell)
    {
        var p = Current;
        float before = target, span = p.High - p.Low;
        for (int i = 0; i < 12; i++)
        {
            target = Mathf.Round(Random.Range(p.Low, p.High));
            if (Mathf.Abs(target - before) > span * 0.28f) break;
        }
        if (Aims != null) target = Aims(profileStrip.Selected);
        targetLeft = Random.Range(TargetStays.x, TargetStays.y);
        inBandTime = 0f;
        wasInBand = false;
        if (!Running) return;
        if (!tell) { grace = GraceSeconds; screen.Log(Loc.F("Target: {0} °C.", $"{target:0}"), TerminalScreen.Amber); return; }
        UiSounds.Clunk();
        screen.Log(Loc.F("NEW TARGET: {0} °C.", $"{target:0}"), TerminalScreen.Amber);
        followed = true;
    }

    bool followed;

    /// <summary>Seconds the chamber takes for two thirds of the way to where the lever sends it: THERMAL POWER shortens it.</summary>
    float Sluggishness => rush > 0f ? 1.3f : Mathf.Lerp(4.4f, 2.2f, powerKnob.Index / 4f);

    /// <summary>What is left of a changeover: for a few seconds after a new profile is chosen the burners and the coolant are wide open, so that there is time to calm a subject.</summary>
    float rush;
    const float RushSeconds = 3.6f;

    protected override void Simulate(float dt)
    {
        var p = Current;
        TellThrow();
        if (Venting)
        {
            Settle(dt, 3f);
            closeness = along = swing = pace = 0f;
            agitation -= dt * 0.08f;
            SenseChamber(0f);
            UpdateChamber();
            return;
        }

        if (Aims == null && (targetLeft -= dt) <= 0f) Draw(true);

        // The lever sets where the chamber would end up; it gets there by itself, and never quite stands still there.
        drive = Mathf.MoveTowards(drive, temperatureLever.Index / (float)LeverSide - 1f, dt * 2f);
        float reach = p.Hottest - p.Coldest;
        float wander = (Mathf.PerlinNoise(Time.time * 0.09f, 4.2f) - 0.5f) * 0.12f * driftScale;
        float before = temperature;
        temperature += (SetAt(p, Mathf.Clamp(drive, -1f, 1f)) + reach * 0.5f * wander - temperature) * (1f - Mathf.Exp(-dt / Sluggishness));
        temperature = Mathf.Clamp(temperature, -200f, 400f);
        humidity = Mathf.MoveTowards(humidity, HumidityValues[humiditySlider.Index], 8f * dt);
        pressure = Mathf.MoveTowards(pressure, PressureValues[pressureSlider.Index], 15f * dt);

        float off = Mathf.Abs(temperature - target);
        bool inBand = off <= Band;
        closeness = 1f - Mathf.Clamp01((off - Band) / (2f * Band));
        float near = closeness * closeness;
        inBandTime = inBand ? inBandTime + dt : 0f;
        float moist = 1f - Mathf.Clamp01((Mathf.Abs(humidity - p.Humidity) - 3f) / 25f), thick = 1f - Mathf.Clamp01((Mathf.Abs(pressure - p.Pressure) - 2f) / 30f);
        // Thin air is a vacuum's own direction; the others have theirs on the scale.
        along = p.Toward > 0 ? Mathf.InverseLerp(p.Rest, p.High, temperature) : p.Toward < 0 ? Mathf.InverseLerp(p.Hottest, p.Low, temperature) : p.Worth > 0f ? thick : 0f;

        Boost("TARGET", 1f + TargetWorth * near);
        if (p.Worth > 0f) Boost("PROFILE", 1f + p.Worth * along);
        if (!humiditySlider.Sealed || !pressureSlider.Sealed)
            Boost("AIR", (humiditySlider.Sealed ? 1f : 1f + AirWorth * moist) * (pressureSlider.Sealed ? 1f : 1f + AirWorth * thick));

        // Logged with a little hysteresis, so a reading wobbling on the edge doesn't flood the log.
        if (inBand && !wasInBand || !inBand && wasInBand && off > Band * 1.3f)
        {
            if (inBand) screen.Log(Loc.F("On the target, at {0} °C.", $"{temperature:0}"), TerminalScreen.Green);
            else screen.Log(Loc.F("Off the target, at {0} °C.", $"{temperature:0}"), TerminalScreen.Amber);
            wasInBand = inBand;
        }

        // How hard the temperature is being thrown about, against what the profile's own slow way there would be.
        rush = Mathf.Max(0f, rush - dt);
        grace = Mathf.Max(0f, grace - dt);
        pace = Mathf.Lerp(pace, (temperature - before) / Mathf.Max(dt, 1e-4f) / (reach / 5f), 1f - Mathf.Exp(-dt / 0.8f));
        swing = grace > 0f ? 0f : Mathf.Clamp01((Mathf.Abs(pace) - 0.2f) / 0.8f);
        if (Mathf.Abs(pace) > 0.14f && Mathf.Sign(pace) != lastWay)
        {
            // It has turned round: that is what the subject feels most.
            if (lastWay != 0f && grace <= 0f) Turned();
            lastWay = Mathf.Sign(pace);
        }

        // Held on its target, the profile brings out its emotion: that is what stirs the subject, or calms it.
        Sense(Stimulus.Cryogenic + profileStrip.Selected, closeness);
        agitation += SwingStir * swing * dt;
        SenseChamber(swing);

        Study.Hold("target", inBand, 6f, dt);
        if (followed && inBand) Study.Found("moves");
        Study.Hold("direction", along > 0.85f && p.Worth > 0f, 5f, dt);
        Study.Hold("air", moist > 0.9f && thick > 0.9f && !humiditySlider.Sealed && p.Humidity != 50f, 6f, dt);
        UpdateChamber();
    }

    /// <summary>The temperature was going one way and now goes the other.</summary>
    void Turned()
    {
        float gap = Time.time - turnedAt;
        turnedAt = Time.time;
        // Once is steering; again within a few seconds is swinging.
        if (gap > 9f) return;
        Stir(TurnStir);
        Study.Found("swing");
        if (Time.time - swingLogged < 7f) return;
        swingLogged = Time.time;
        screen.Log(Loc.F("The temperature is swinging. {0} feels every turn of it.", subjectId), TerminalScreen.Amber);
    }

    float turnedAt = -99f;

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
        closeness = along = swing = pace = 0f;
        moved = 0f;
        UpdateChamber();
    }

    void Settle(float dt, float speed)
    {
        drive = Mathf.MoveTowards(drive, 0f, dt);
        temperature = Mathf.Lerp(temperature, Ambient, dt * speed);
        humidity = Mathf.MoveTowards(humidity, 50f, 10f * dt * speed);
        pressure = Mathf.MoveTowards(pressure, 101.3f, 20f * dt * speed);
    }

    protected override void ResetEnvironment()
    {
        drive = 0f;
        if (sessionLever != null) sessionLever.SetIndex(0, false);
        if (temperatureLever != null) { temperatureLever.SetIndex(LeverSide, false); leverWas = LeverSide; }
    }

    protected override void OnSessionStarted()
    {
        lastWay = 0f;
        followed = false;
        Draw(false);
    }

    protected override void OnSessionStopped()
    {
        if (sessionLever != null) sessionLever.SetIndex(0, false);
    }

    protected override void OnStartRefused()
    {
        if (sessionLever != null) sessionLever.SetIndex(0, false);
    }

    Color fillColor = Color.clear;

    void UpdateChamber()
    {
        // The lamps go with it: blue as it freezes, red as it heats.
        float cold = Mathf.Clamp01((Ambient - temperature) / 110f), hot = Mathf.Clamp01((temperature - 30f) / 110f);
        if (tubeLight != null)
        {
            var neutral = new Color(0.85f, 0.9f, 1f);
            tubeLight.color = cold > 0 ? Color.Lerp(neutral, new Color(0.35f, 0.65f, 1f), cold) : Color.Lerp(neutral, new Color(1f, 0.27f, 0.09f), hot);
            tubeLight.intensity = 5f + hot * 6f + cold * 2f;
        }
        if (heatLamp != null) heatLamp.intensity = Mathf.Clamp01((temperature - 30f) / 150f) * 5f;
        if (fillLight == null) return;
        if (fillColor.a == 0f) fillColor = fillLight.color;
        fillLight.enabled = LightsOn;
        fillLight.color = cold > 0f ? Color.Lerp(fillColor, new Color(0.45f, 0.72f, 1f), cold * 0.85f) : Color.Lerp(fillColor, new Color(1f, 0.33f, 0.18f), hot * 0.85f);
    }

    protected override string Readout()
    {
        var p = Current;
        string state = Venting ? $"<color={TerminalScreen.Red}>{Loc.T("VENTING")}</color>"
            : !Running ? $"<color={TerminalScreen.Dim}>{Loc.T("STANDBY")}</color>"
            : inBandTime > 0f ? $"<color={TerminalScreen.Green}>{Loc.T("ON TARGET")} {inBandTime:0} s</color>"
            : closeness > 0f ? $"<color={TerminalScreen.Amber}>{Loc.T("NEARLY")}</color>" : $"<color={TerminalScreen.Amber}>{Loc.T("OFF TARGET")}</color>";
        // Only as much of the scale as this profile uses, so that the target and the needle are easy to tell apart.
        float from = p.Coldest - 4f, to = p.Hottest + 4f;
        string aim = Running ? $"{target:0} °C ±{Band:0}" : "--";
        string pays = p.Toward == 0 ? "" : $" <color={(along > 0.5f ? TerminalScreen.Green : TerminalScreen.Dim)}>{(p.Toward > 0 ? ">>" : "<<")} x{1f + p.Worth * along:0.0}</color>";
        var name = TerminalScreen.Column(6, "TEMP", "HUMID", "PRESS");
        return
            $"{Loc.T("PROFILE")} <color={TerminalScreen.White}>{Loc.T(p.Name),-12}</color> {Loc.T("TARGET")} <color={TerminalScreen.White}>{aim}</color>  {Loc.T("LEVER")} {temperatureLever.Value}  {state}\n" +
            $"{name[0]}{temperature,6:0.0} °C  {(Running ? TerminalScreen.Bar(temperature, from, to, target - Band, target + Band, 44) : TerminalScreen.Bar(temperature, from, to, from - 9f, from - 8f, 44))}{pays}\n" +
            $"{name[1]}{humidity,6:0} %   {TerminalScreen.Bar(humidity, 0f, 100f, p.Humidity - 12.5f, p.Humidity + 12.5f, 14)}  {name[2].TrimEnd()}{pressure,6:0.0} kPa {TerminalScreen.Bar(pressure, 0f, 110f, p.Pressure - 12f, p.Pressure + 12f, 14)}\n" +
            $"{AgitationLine()}   {Loc.T("SWING")} {TerminalScreen.Meter(swing, 10, swing > 0.5f ? TerminalScreen.Red : TerminalScreen.Amber)}";
    }

    public override string ChoiceKind => "PROFILE";
    public override string ToFindOut => "Hold a profile on its target, and the subject shows what that brings out in it.";
    public override System.Collections.Generic.IEnumerable<DeskChoice> Choices
    {
        get
        {
            for (int i = 0; i < Profiles.Length; i++)
                yield return new DeskChoice(Loc.T(Profiles[i].Name), Stimulus.Cryogenic + i, !profileStrip.Zone(i).Sealed, i == profileStrip.Selected);
        }
    }
}
