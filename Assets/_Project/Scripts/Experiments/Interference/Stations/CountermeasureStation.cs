using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// What gets an interference out of the control room: a machine on the wall that belongs to the
/// experiment, worked like picking a lock. Every interference hides a new setting in it; no answer is
/// written anywhere or carried over from the last one. The operator
///   tests    the setting by pulling its heavy handle (ReleaseHandle), which goes round only as far as
///            the setting is good, and all the way when it is right; then
///   sets     the station's own controls (as often as they like), and tests again.
/// A test always says which way to go, and says it in the thing itself: the light in a control runs on out of
/// where it stands, or back from there, the way it has to be turned; now and then the control strains that way
/// by itself; and the wall round the station takes up what is wrong (StationClimate). A control that is right
/// turns green and is left alone. All of it stays until the next test, so nothing has to be remembered. What it
/// doesn't say outright is how far. The handle gives how good it all is, and the glass and the wall show each
/// fault the stronger the further off it is, for whoever looks closely.
/// (The first version gave no direction at all, and nobody could tell what to do next; the second had arrows
/// beside the controls, which was plain enough but too blunt.)
/// Forced against its stop the handle slips. That costs time and worsens the interference, but the hidden
/// setting stays where it is, so nothing learnt is lost. While the handle is over, the interference
/// draws back from the whole room by as much, and it doesn't grow: a test is also a breath of air.
/// Where the hidden setting is likely to be follows from what the chamber was doing when the interference
/// came (Lean): it is what the subject was not given. That is a place to begin, not an answer.
/// </summary>
public abstract class CountermeasureStation : MonoBehaviour
{
    [SerializeField] protected ReleaseHandle handle;
    [Tooltip("The glass that shows what is wrong with a setting.")]
    [SerializeField] protected Renderer glass;
    [SerializeField] protected Light glassLight;
    [Tooltip("Its other controls, lit while there is something to clear.")]
    [SerializeField] protected PanelControl[] settings = new PanelControl[0];
    [Tooltip("The wall round it, which shows what is wrong as well.")]
    [SerializeField] StationClimate climate;

    /// <summary>How likely the hidden setting is to be where Lean points.</summary>
    protected const float Leaning = 0.75f;
    const float Top = 0.9f, Least = 0.06f;

    /// <summary>What the procedure is called on the terminal, and what its handle does.</summary>
    public abstract string Procedure { get; }
    public ReleaseHandle Handle => handle;
    public Renderer Glass => glass;
    /// <summary>An interference has been hidden in it and is still there.</summary>
    public bool Armed { get; private set; }
    /// <summary>Tests made since it was armed.</summary>
    public int Tests { get; private set; }

    /// <summary>How much of the interference the handle is holding back right now, 0 to 1.</summary>
    public float Relief => Armed && handle.Pulling ? handle.Turn : solved > 0f ? 1f : 0f;
    public bool Testing => Armed && handle.Pulling;

    /// <summary>For the training: how many of its settings have a right place, and each one's control.</summary>
    public int Settings => Axes;
    public PanelControl SettingOf(int axis) => settings[axis];
    /// <summary>A test has said which way to go, and it still stands.</summary>
    public bool Answered => Armed && told;
    /// <summary>What the last test wanted of a setting: 1 more, -1 less, 0 nothing.</summary>
    public int Wanted(int axis) => Answered ? -Way(axis) : 0;
    /// <summary>How far the interference is kept from growing: by a handle that gives, for the first moments of a pull. It can't be held off by just hanging on.</summary>
    public float Breather => Testing ? Mathf.Clamp01(handle.Turn * 2.2f) * Mathf.Clamp01(2.8f - pulling) : 0f;

    /// <summary>The handle went all the way over.</summary>
    public event Action Solved;
    /// <summary>It was forced and slipped; with what the glass had been showing.</summary>
    public event Action<string> Slipped;

    // How far the signs in the glass are up: they come with a test and stay until a control is moved.
    protected float Shown { get; private set; }
    // How far they are heard: while it is tested, and a little after.
    protected float Heard { get; private set; }
    protected Material picture;
    protected float wide = 1f;
    float solved, linger, pulling, reached, reachedAt = -10f;
    bool tested, told, moved, answered;
    readonly float[] tugAt = new float[4];
    /// <summary>From this many tests on, the handle says what is wrong in words.</summary>
    const int Patient = 5;
    // What the last test found of each setting, and where the setting stood then.
    protected float[] found = new float[0];
    float[] stood = new float[0];
    AudioSource creak;

    public void ConfigureStation(ReleaseHandle release, Renderer porthole, Light lamp, PanelControl[] controls)
    {
        handle = release; glass = porthole; glassLight = lamp; settings = controls;
    }

    public void ConfigureClimate(StationClimate around) => climate = around;

    // ---------------------------------------------------------------- the hidden setting

    /// <summary>How many of its settings (the first ones) have a right place.</summary>
    protected abstract int Axes { get; }
    /// <summary>How far a setting is from its right place now: below zero for too little, above for too much.</summary>
    protected abstract float Error(int axis);
    /// <summary>How far off it may be and still be right.</summary>
    protected abstract float Sweet(int axis);
    /// <summary>Where it stands, for telling whether it has been moved since a test.</summary>
    protected abstract float Setting(int axis);
    /// <summary>What a fault is worth beside the others, for the handle.</summary>
    protected virtual float Weight(int axis) => 1f;
    /// <summary>How far off a setting may be for the handle to give at all.</summary>
    protected abstract float Width { get; }
    /// <summary>Nothing to be near to: the handle hardly moves.</summary>
    protected virtual bool Hopeless => false;

    /// <summary>How far a setting is past what would do, with its sign.</summary>
    float Beyond(int axis)
    {
        float e = Error(axis), s = Sweet(axis) * wide;
        return Mathf.Abs(e) <= s ? 0f : e - Mathf.Sign(e) * s;
    }

    /// <summary>How far the present settings are from the hidden ones, all together; 0 when every one of them would do.</summary>
    protected float Distance
    {
        get
        {
            if (Hopeless) return 10f;
            float sum = 0f;
            for (int i = 0; i < Axes; i++) { float b = Beyond(i) * Weight(i); sum += b * b; }
            return Mathf.Sqrt(sum);
        }
    }

    /// <summary>Hides a new setting. with: where to look first is given by what the chamber was doing.</summary>
    protected abstract void Hide(ExperimentController experiment, bool leaning);
    /// <summary>What is wrong with a setting, in plain words (in English). way: 1 for too much of it, -1 for too little.</summary>
    protected abstract string Wrong(int axis, int way);
    /// <summary>What the last test found, in words.</summary>
    public virtual string Fault
    {
        get
        {
            string all = "";
            for (int i = 0; i < Axes; i++) if (Way(i) != 0) all += (all.Length > 0 ? ". " : "") + Loc.T(Wrong(i, Way(i)));
            return all;
        }
    }
    /// <summary>What woke it, for the terminal: where to begin, never where it is.</summary>
    public abstract string Lean(ExperimentController experiment);
    /// <summary>What the operator does here, in a few words.</summary>
    public abstract string Task { get; }

    /// <summary>It can be tested as it stands; or why not.</summary>
    protected virtual string Unready => null;
    /// <summary>For a setting that is a trap: the furthest the handle goes there. 1 where there is none.</summary>
    protected virtual float Trap => 1f;

    /// <summary>How far the handle goes with the present setting.</summary>
    protected float Ceiling
    {
        get
        {
            float d = Distance, trap = Trap;
            if (trap < 1f) return Mathf.Max(Least, trap);
            return d <= 0f ? 1f : Mathf.Max(Least, Top * (1f - d / Width));
        }
    }

    /// <summary>The setting would open it.</summary>
    protected bool Right => Trap >= 1f && Distance <= 0f;

    // ---------------------------------------------------------------- what a test tells

    /// <summary>What the last test found of a setting: 1 too much, -1 too little, 0 right.</summary>
    protected int Way(int axis) => axis >= found.Length || found[axis] == 0f ? 0 : found[axis] > 0f ? 1 : -1;
    /// <summary>How strongly its fault shows in the glass, 0 to 1: more the further off it was.</summary>
    protected float Strength(int axis) => Way(axis) == 0 ? 0f : Mathf.Lerp(0.4f, 1f, Mathf.Abs(found[axis]) / 0.42f);

    /// <summary>What it is like now is what the operator is told. It stands until they test again.</summary>
    protected virtual void Tell()
    {
        if (found.Length != Axes) { found = new float[Axes]; stood = new float[Axes]; }
        for (int i = 0; i < Axes; i++) { found[i] = Beyond(i); stood[i] = Setting(i); }
        told = true;
        moved = false;
    }

    /// <summary>What the last test found, for the wall round the station (StationClimate, the Climate shader).</summary>
    protected abstract Vector4 Around { get; }
    /// <summary>What comes off that wall.</summary>
    protected virtual void Vapour(StationClimate wall, float dt) { }

    /// <summary>The control has been moved since it was tested: what is told of it is only what was so.</summary>
    bool Stale(int axis) => Mathf.Abs(Setting(axis) - stood[axis]) > 0.012f;

    /// <summary>
    /// An interference has come: a new setting is hidden, well away from where the controls stand. tolerance
    /// is what the operator's drills are worth; cleared, how many they have already cleared this run.
    /// </summary>
    public void Arm(ExperimentController experiment, float tolerance, int cleared)
    {
        wide = (1f + tolerance * 0.9f) * Mathf.Max(0.76f, 1f - 0.06f * cleared);
        // The first one ever is easier to hit.
        if (TrainingRun.On) wide *= 1.6f;
        for (int i = 0; i < 40; i++)
        {
            Hide(experiment, Random.value < Leaning);
            if (Distance > Width * 0.3f && Trap >= 1f) break;
        }
        Armed = true;
        told = false;
        Tests = 0;
        solved = 0f;
        handle.Patience = 1f + tolerance;
        handle.Clear();
    }

    /// <summary>It is over, one way or the other.</summary>
    public void Disarm()
    {
        Armed = false;
        told = false;
        handle.Clear();
    }

    // ---------------------------------------------------------------- running

    protected virtual void Awake()
    {
        if (glass != null) picture = glass.material;
        handle.Ceiling = () => Armed ? Ceiling : 0f;
        handle.Pulled += () => { Tests++; tested = true; answered = false; pulling = 0f; OnTest(); };
        handle.Opened += Open;
        handle.Slipped += Slip;
        handle.LetGo += () => { linger = Time.time + 2.2f; Reach(); if (Armed && !answered && reached > 0.025f) Answer(); };
        creak = Loop("Audio_Strain", SoundBank.Any("Groan") ?? AnomalyAudio.Rumble());
    }

    protected virtual void Start()
    {
        handle.LitBy(HandleLight);
        foreach (var control in settings) if (control != null) control.LitBy(() => SettingLight(control));
        // The paint may run off the frame, but not off what has to be read.
        RoomMelt.Spare(transform);
    }

    /// <summary>Why the handle won't move, asked as it is taken hold of; the director adds its own reasons.</summary>
    public Func<string> Interlock
    {
        set => handle.Refusal = () => value() ?? Unready;
    }

    void Open()
    {
        solved = 2.6f;
        linger = 0f;
        OfficeAmbience.At(transform.position, AnomalyAudio.Clunk(), 0.9f, 0.92f);
        OfficeAmbience.At(transform.position, SoundBank.Any("LeverStop"), 0.8f, 0.7f);
        OnSolved();
        Solved?.Invoke();
    }

    /// <summary>How far this pull went stays lit for a moment: the arm was in front of it.</summary>
    void Reach()
    {
        reached = handle.Turn;
        reachedAt = Time.time;
    }

    /// <summary>
    /// The controls that are wrong begin to lean the way they have to go, those that are right turn green, with a relay
    /// behind each, and the wall round the station takes it up. Only to somebody who gets nowhere is it said in words.
    /// </summary>
    void Answer()
    {
        answered = true;
        Tell();
        for (int i = 0; i < Axes; i++) OfficeAmbience.At(settings[i].transform.position, AnomalyAudio.Click(), 0.5f, Way(i) == 0 ? 1.5f : 0.75f);
        string fault = Fault;
        if (fault.Length == 0) handle.Say(Loc.T("THAT IS RIGHT. PULL IT ALL THE WAY"), 6f);
        else if (Tests >= Patient) handle.Say(fault.ToUpperInvariant(), 6f);
        for (int i = 0; i < Axes; i++) tugAt[i % tugAt.Length] = Time.time + 0.5f + 0.35f * i;
    }

    void Slip()
    {
        Reach();
        Tell();
        string fault = Fault;
        linger = Time.time + 3f;
        handle.Say($"<color={TerminalScreen.Red}>{Loc.T("SLIPPED")}</color>  {fault}", 4f);
        OfficeAmbience.At(transform.position, SoundBank.Any("Breaker") ?? AnomalyAudio.Clunk(), 0.9f, 1.25f);
        OfficeAmbience.At(transform.position, AnomalyAudio.Screech(), 0.22f, 1.5f);
        Slipped?.Invoke(fault);
    }

    protected virtual void OnTest() { }
    protected virtual void OnSolved() { }
    /// <summary>The station's own mechanism: air that takes time to change, taps that run.</summary>
    protected abstract void Run(float dt);
    /// <summary>What the glass and the instruments show. signs: how far the faults are up; gone: 1 once it has been cleared, fading.</summary>
    protected abstract void Picture(float dt, float signs, float gone);

    protected virtual void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        pulling += dt;
        Run(dt);
        solved = Mathf.MoveTowards(solved, 0f, dt);
        if (!Armed) tested = false;
        // Against its stop it is told while the hand is still on it.
        bool pulled = Armed && tested && handle.Pulling && handle.Turn > 0.025f;
        if (pulled && handle.Stopped && !answered) Answer();
        if (told) for (int i = 0; i < Axes; i++) moved |= Stale(i);
        bool up = pulled || Armed && told && !moved;
        Shown = Mathf.MoveTowards(Shown, up ? 1f : 0f, dt * (up ? 4.5f : 1.1f));
        bool loud = pulled || Armed && Time.time < linger;
        Heard = Mathf.MoveTowards(Heard, loud ? 1f : 0f, dt * (loud ? 4.5f : 1.3f));
        // The metal is heard to give before it does.
        Sound(creak, handle.Pulling && handle.Stopped ? 0.18f + 0.7f * handle.Strain : 0f, dt * 2f, 0.85f + 0.75f * handle.Strain);
        Picture(dt, Shown, Mathf.Clamp01(solved));
        Strain();
        if (climate == null) return;
        climate.Show(Armed && told ? Around : Vector4.zero, solved > 0f, dt);
        Vapour(climate, dt);
    }

    /// <summary>A setting that is wrong strains a little the way it has to go, now and then, as if something behind the plate pulled at it.</summary>
    void Strain()
    {
        if (!Armed || !told || handle.Pulling) return;
        for (int i = 0; i < Axes && i < tugAt.Length; i++)
        {
            if (Time.time < tugAt[i]) continue;
            tugAt[i] = Time.time + Random.Range(1.9f, 2.6f);
            if (Way(i) == 0 || Stale(i) || settings[i] is not FreeControl free || free.Held) continue;
            free.Tug(-Way(i));
            OfficeAmbience.At(free.transform.position, AnomalyAudio.Click(), 0.12f, 0.6f);
        }
    }

    // ---------------------------------------------------------------- lights

    /// <summary>It beats red while there is something to clear; pulled, its ring fills as far as the handle goes and whitens under strain.</summary>
    GlowSignal HandleLight()
    {
        if (solved > 0f) return new GlowSignal(1.3f, 1f, new Color(0.35f, 1f, 0.45f));
        if (!Armed) return GlowSignal.Idle;
        if (handle.Pulling)
        {
            var hue = Color.Lerp(new Color(1f, 0.56f, 0.12f), new Color(1f, 0.05f, 0.03f), handle.Strain * 1.4f);
            float beat = handle.Stopped ? 0.75f + 0.45f * Mathf.PerlinNoise(Time.time * 19f, 2f) : 1f;
            return new GlowSignal(beat, Mathf.Max(GlowSignal.Least, handle.Turn), hue);
        }
        float since = Time.time - reachedAt;
        if (since < 2.4f) return new GlowSignal(Mathf.Lerp(1f, 0.4f, since / 2.4f), Mathf.Max(GlowSignal.Least, reached), new Color(1f, 0.56f, 0.12f));
        return new GlowSignal(Time.time * 1.7f % 1f < 0.5f ? 1.2f : 0.1f);
    }

    protected static readonly Color RightGreen = new Color(0.2f, 1f, 0.32f);

    /// <summary>
    /// Which way the light in a control runs: on out of where it stands for more of it, back from there for less (ControlGlow).
    /// Once the control has been moved it only runs faintly, as a reminder.
    /// </summary>
    protected float Drift(PanelControl control)
    {
        int axis = Array.IndexOf(settings, control);
        if (!Armed || !told || axis < 0 || axis >= Axes) return 0f;
        return -Way(axis) * (Stale(axis) ? 0.35f : 1f);
    }

    /// <summary>The last test found it right, and it hasn't been touched.</summary>
    protected bool Settled(PanelControl control)
    {
        int axis = Array.IndexOf(settings, control);
        return Armed && told && axis >= 0 && axis < Axes && Way(axis) == 0 && !Stale(axis);
    }

    protected virtual GlowSignal SettingLight(PanelControl control)
    {
        float level = Armed ? 0.7f : GlowSignal.Idle;
        Color? hue = null;
        float drift = Drift(control);
        if (Settled(control)) { level = 1f; hue = RightGreen; }
        else if (drift != 0f) level = 0.5f;
        return new GlowSignal(level, control is FreeControl free ? Mathf.Max(GlowSignal.Least, free.Value) : -1f, hue, drift);
    }

    // ---------------------------------------------------------------- shared by the stations

    /// <summary>A weight on a pointer: it swings past where it is going and settles.</summary>
    protected struct Swing
    {
        public float at, speed;
        public float To(float target, float dt, float stiffness = 70f, float damping = 9f)
        {
            speed += ((target - at) * stiffness - speed * damping) * dt;
            at += speed * dt;
            return at;
        }
    }

    /// <summary>A sign in the glass comes up to a strength, or goes.</summary>
    protected static void Sign(ref float sign, float strength, float dt) => sign = Mathf.MoveTowards(sign, strength, dt * 5f);

    protected AudioSource Loop(string name, AudioClip clip)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var a = OfficeAmbience.Source(go, 0.8f, 7f);
        a.clip = clip;
        a.loop = true;
        return a;
    }

    /// <summary>A loop at a loudness: it only runs while it can be heard.</summary>
    protected static void Sound(AudioSource a, float volume, float dt, float pitch = 1f)
    {
        a.volume = Mathf.MoveTowards(a.volume, volume, dt * 3f);
        a.pitch = pitch;
        if (a.volume > 0.004f) { if (!a.isPlaying) a.Play(); }
        else if (a.isPlaying) a.Stop();
    }
}
