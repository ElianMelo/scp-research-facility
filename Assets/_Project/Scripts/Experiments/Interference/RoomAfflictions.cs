using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>What an interference can do to the control room itself.</summary>
public enum Affliction { None, Melt, Cold, Heat, Glass, Dark, Stitch, Breath, Record, Flood, Rise }

/// <summary>
/// What becomes of the control room during an interference, drawn from a pool each time so that no two go
/// the same way:
///   Melt   the paint runs and comes off, and something else is under it (RoomMelt);
///   Cold   the walls frost over and go under ice, with icicles from the ceiling and breath in the air (ColdWalls);
///   Heat   the walls scorch, char and glow, and the air shakes (HotWalls);
///   Glass  the walls turn to glass, and there is a space behind them with somebody in it (GlassWalls, WallFigure);
///   Dark   nine tenths of the light is gone, and only the flashlight holds the rest of it off (Darkness);
///   Stitch the walls split open and are sewn up again, with a thread that is drawn tighter and tighter (StitchedWalls);
///   Breath the walls swell and sink, with ribs under the paint (BreathingWalls);
///   Record the room is a bad recording of itself, a little behind what is there (RecordedWalls, RoomRecording);
///   Flood  black water stands on the floor, and somebody is mirrored in it who isn't in the room (Flood, RoomFlood);
///   Rise   everything falls upward: water, paper, what lay on the cabinets (Upward, RoomRise).
/// One comes with the interference. More often than not a second joins it when it gets worse, and the two have the
/// room between them, each from its own two of the four places they come in by; the dark, the water and what rises lie over all of
/// it and leave the walls to the other. What the interference is makes some of them likelier (Lean), never certain, but for the one that
/// rots the walls by name. All of it goes back the way it came once the station has been set right.
/// ControlRoomAnomalyFx makes this and drives it, and asks it what light is left.
/// </summary>
[DefaultExecutionOrder(-300)]
public class RoomAfflictions : MonoBehaviour
{
    static readonly int AmountId = Shader.PropertyToID("_Amount"), ShareId = Shader.PropertyToID("_Share"), LampId = Shader.PropertyToID("_Lamp"),
        DoorsId = Shader.PropertyToID("_RoomDoors"), DoorsOutId = Shader.PropertyToID("_RoomDoorsOut"),
        TorchAtId = Shader.PropertyToID("_TorchAt"), TorchWayId = Shader.PropertyToID("_TorchWay"), PanesId = Shader.PropertyToID("_Panes"),
        KindsId = Shader.PropertyToID("_RoomKinds"), KindShareId = Shader.PropertyToID("_RoomKindShare"), PullId = Shader.PropertyToID("_Pull"), BreathId = Shader.PropertyToID("_RoomBreath");
    internal const int AfterPanes = 3022; // OfficeGlass is Transparent+20
    static readonly Affliction[] All = { Affliction.Melt, Affliction.Cold, Affliction.Heat, Affliction.Glass, Affliction.Dark, Affliction.Stitch, Affliction.Breath, Affliction.Record, Affliction.Flood, Affliction.Rise };
    // What a claw or a footprint has to go through, as Walls.hlsl counts them.
    static readonly Affliction[] Kinds = { Affliction.Melt, Affliction.Cold, Affliction.Heat, Affliction.Glass, Affliction.Stitch, Affliction.Breath, Affliction.Record };
    /// <summary>It lies over the whole room, and shares no walls.</summary>
    static bool Over(Affliction k) => k is Affliction.Dark or Affliction.Flood or Affliction.Rise;

    /// <summary>The first to come next time, whatever is drawn: the O5 override's row. None: drawn as usual.</summary>
    public static Affliction Forced { get; set; }
    public static RoomAfflictions Current { get; private set; }

    // What came the last two times, over scene loads as well.
    static Affliction last, before;

    /// <summary>One of them, as far as it has got (the melt keeps its own account, RoomMelt).</summary>
    sealed class Spread
    {
        public Affliction kind;
        public float amount, target;
        public float reach, band;
        public Vector4 share = Vector4.one;
        public Renderer quad, windows; // the second is for the panes, which are drawn after the walls
        public Material look, glazed;
        public AudioSource bed;
        public float volume, nextSound;
    }

    RoomMelt melt;
    Office office;
    Transform eye;
    ContainmentInterference director;
    OperatorFlashlight torch;
    Spread[] spreads = new Spread[0];
    ParticleSystem veils, embers;
    /// <summary>What hangs in the air of the room: for whoever else wants some.</summary>
    public ParticleSystem Veils => veils;
    readonly Light[] fires = new Light[2], chills = new Light[2];
    float surge, fogCharge, smokeCharge, emberCharge, nextBreath, joinAt;
    int joinStage;
    bool pending;
    RoomFlood flood;
    RoomRise rise;
    RoomRecording recording;
    readonly Vector4[] kinds = new Vector4[8], kindShare = new Vector4[8];
    float breathing, pull, nextPull;

    /// <summary>Who is only to be seen in the water, and in a window that is wrong.</summary>
    public UnseenGuest Guest { get; private set; }

    /// <summary>What came with the interference, and what joins it (None until it has).</summary>
    public Affliction Main { get; private set; }
    public Affliction Second { get; private set; }
    Affliction partner;

    public void Configure(ContainmentInterference interference, RoomMelt roomMelt, Office layout, Transform eyes, ParticleSystem dust)
    {
        director = interference; melt = roomMelt; office = layout; eye = eyes;
        veils = dust != null && dust.transform.childCount > 0 ? dust.transform.GetChild(0).GetComponent<ParticleSystem>() : null;
        Current = this;
        if (melt == null || eye == null) { enabled = false; return; }

        spreads = new[] { Make(Affliction.Cold, "ColdWalls"), Make(Affliction.Heat, "HotWalls"), Make(Affliction.Glass, "GlassWalls"), Make(Affliction.Dark, "Darkness"),
            Make(Affliction.Stitch, "StitchedWalls"), Make(Affliction.Breath, "BreathingWalls"), Make(Affliction.Record, "RecordedWalls"), Make(Affliction.Flood, "Flood"), Make(Affliction.Rise, "Upward") };
        spreads = Array.FindAll(spreads, s => s != null);
        var sees = eye.GetComponent<Camera>();
        Guest = gameObject.AddComponent<UnseenGuest>();
        Guest.Configure(director != null ? director.Experiment : null, office, sees);
        if (Of_(Affliction.Flood) is Spread water) { flood = gameObject.AddComponent<RoomFlood>(); flood.Configure(office, sees, Guest, water.reach); }
        if (Of_(Affliction.Record) != null) { recording = gameObject.AddComponent<RoomRecording>(); recording.Configure(sees); }
        if (Of_(Affliction.Rise) != null) { rise = gameObject.AddComponent<RoomRise>(); rise.Configure(office, melt, sees); }
        Shader.SetGlobalVectorArray(KindsId, kinds);
        Shader.SetGlobalVectorArray(KindShareId, kindShare);
        Shader.SetGlobalVector(BreathId, Vector4.zero);
        embers = melt.Shedding(Resources.Load<Material>("RoomEmber"), transform);
        for (int i = 0; i < 2; i++)
        {
            fires[i] = Lamp("Light_Furnace" + i, i, new Color(1f, 0.36f, 0.08f), 4.6f);
            chills[i] = Lamp("Light_Cold" + i, i, new Color(0.55f, 0.82f, 1f), 3.6f);
        }

        var at = new Vector4[2];
        var ways = new Vector4[2];
        for (int i = 0; i < 2 && office != null && i < office.Doors.Length; i++)
        {
            var door = office.Doors[i].transform;
            at[i] = new Vector4(door.position.x, door.position.y, door.position.z, 1f);
            ways[i] = -door.forward;
        }
        Shader.SetGlobalVectorArray(DoorsId, at);
        Shader.SetGlobalVectorArray(DoorsOutId, ways);
        Shader.SetGlobalVector(TorchAtId, Vector4.zero);
        HallLamp.AllDim = 1f;
    }

    void Start()
    {
        // Whose lamps they are, behind the glass. Not before Start: the room puts the loaded subject in the chamber in its own Awake.
        var glass = Of_(Affliction.Glass);
        if (glass == null || director == null || director.Experiment == null) return;
        glass.look.SetColor(LampId, director.Experiment.Profile.Id switch
        {
            SubjectId.Scp939 => new Color(1f, 0.4f, 0.27f),
            SubjectId.Scp049 => new Color(0.95f, 0.88f, 0.45f),
            SubjectId.Scp650 => new Color(0.72f, 0.95f, 1.05f),
            _ => new Color(0.86f, 0.62f, 0.34f),
        });
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        HallLamp.AllDim = 1f;
        Shader.SetGlobalVector(TorchAtId, Vector4.zero);
        foreach (var s in spreads)
        {
            if (s.quad != null) Destroy(s.quad.gameObject);
            if (s.windows != null) Destroy(s.windows.gameObject);
            if (s.look != null) Destroy(s.look);
            if (s.glazed != null) Destroy(s.glazed);
        }
    }

    Spread Make(Affliction kind, string material)
    {
        var source = Resources.Load<Material>(material);
        if (source == null) { Debug.LogWarning($"No material {material} (Tools > Experiments > Build Room Affliction Materials)", this); return null; }
        var s = new Spread { kind = kind, look = new Material(source) };
        s.reach = s.look.GetFloat("_Reach");
        s.band = s.look.GetFloat("_Band");
        s.quad = Quad(eye.GetComponent<Camera>(), material, s.look);
        if (kind is not (Affliction.Glass or Affliction.Breath or Affliction.Flood))
        {
            s.glazed = new Material(source) { renderQueue = AfterPanes };
            s.glazed.SetFloat(PanesId, 1f);
            s.windows = Quad(eye.GetComponent<Camera>(), material + "Windows", s.glazed);
        }

        s.bed = AudioBuses.Route(new GameObject("Audio_" + material).AddComponent<AudioSource>(), AudioBus.Ambience);
        s.bed.transform.SetParent(transform, false);
        s.bed.transform.position = melt.Seeds[0];
        s.bed.playOnAwake = false;
        s.bed.loop = true;
        s.bed.spatialBlend = 0.4f;
        s.bed.dopplerLevel = 0f;
        (s.bed.clip, s.bed.pitch, s.volume) = kind switch
        {
            Affliction.Cold => (OfficeAudio.HallWind(), 1.25f, 0.4f),
            Affliction.Heat => (AnomalyAudio.Rumble(), 1.35f, 0.42f),
            Affliction.Glass => (AnomalyAudio.Hum(), 1.7f, 0.14f),
            Affliction.Stitch => (AnomalyAudio.Drone(), 1.3f, 0.16f),
            Affliction.Breath => (OfficeAudio.Breathing(), 0.55f, 0.5f),
            Affliction.Record => (AnomalyAudio.Static(), 0.75f, 0.09f),
            Affliction.Flood => (AnomalyAudio.Rumble(), 0.6f, 0.2f),
            Affliction.Rise => (OfficeAudio.HallWind(), 0.65f, 0.34f),
            _ => (OfficeAudio.Breathing(), 0.45f, 0.3f),
        };
        return s;
    }

    /// <summary>In front of the operator's eyes; the shader finds the room behind it.</summary>
    internal static Renderer Quad(Camera eye, string name, Material look)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Destroy(quad.GetComponent<Collider>());
        quad.layer = eye.gameObject.layer;
        quad.transform.SetParent(eye.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(eye.nearClipPlane * 3f, 0.06f));
        quad.transform.localScale = Vector3.one * 0.05f;
        var r = quad.GetComponent<Renderer>();
        r.sharedMaterial = look;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.renderingLayerMask = 3u; // the room's lamps and the halls'
        r.enabled = false;
        return r;
    }

    Light Lamp(string name, int seed, Color colour, float range)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(transform, false);
        Vector3 at = melt.Seeds[seed], home = new Vector3(eye.position.x, at.y, eye.position.z);
        l.transform.position = at + (home - at).normalized * 0.55f + Vector3.down * 0.7f;
        l.type = LightType.Point;
        l.color = colour;
        l.range = range;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.renderingLayerMask = 3;
        l.enabled = false;
        return l;
    }

    Spread Of_(Affliction kind) => Array.Find(spreads, s => s.kind == kind);

    /// <summary>How far one of them has got, 0 to 1.</summary>
    public float Of(Affliction kind) => kind == Affliction.Melt ? melt != null ? melt.Amount : 0f : Of_(kind)?.amount ?? 0f;

    /// <summary>What is left of the light of the room's lamps, and of the monitor's glow.</summary>
    public float Light => Mathf.Lerp(1f, 0.16f, Mathf.SmoothStep(0f, 1f, Of(Affliction.Dark) * 1.6f)) * Mathf.Lerp(1f, 0.8f, Of(Affliction.Cold)) * Mathf.Lerp(1f, 0.62f, Of(Affliction.Heat)) * Mathf.Lerp(1f, 0.72f, Of(Affliction.Glass));

    /// <summary>Whether a point of a wall can be seen through by now.</summary>
    public bool Open(Vector3 at)
    {
        var s = Of_(Affliction.Glass);
        return s != null && s.amount > 0.05f && (s.amount * s.reach - melt.Arrive(at, s.share)) / s.band > 1.6f;
    }

    // ---------------------------------------------------------------- what comes

    /// <summary>What suits an interference: how much likelier than the rest.</summary>
    static float Lean(Anomaly a, Affliction kind) => (a, kind) switch
    {
        (Anomaly.ManyVoices, Affliction.Glass) => 1.6f,
        (Anomaly.ManyVoices, Affliction.Breath) => 1.8f,
        (Anomaly.AmnesticBreath, Affliction.Breath) => 2.2f,
        (Anomaly.AmnesticBreath, Affliction.Record) => 1.5f,
        (Anomaly.PackHunt, Affliction.Breath) => 1.4f,
        (Anomaly.Diagnosis, Affliction.Stitch) => 1.8f,
        (Anomaly.Examination, Affliction.Stitch) => 2.2f,
        (Anomaly.TheCured, Affliction.Stitch) => 2f,
        (Anomaly.TheCured, Affliction.Flood) => 1.4f,
        (Anomaly.LostSight, Affliction.Record) => 1.8f,
        (Anomaly.BehindYou, Affliction.Flood) => 2f,       // it is behind them, and mirrored
        (Anomaly.BehindYou, Affliction.Record) => 1.5f,
        (Anomaly.RadiantBleed, Affliction.Record) => 1.8f, // film that has been in the beam
        (Anomaly.RadiantBleed, Affliction.Rise) => 1.4f,
        (Anomaly.InTheWalls, Affliction.Breath) => 1.5f,
        (Anomaly.PocketDimension, Affliction.Rise) => 2.4f,
        (Anomaly.PocketDimension, Affliction.Flood) => 1.8f,
        (Anomaly.PocketDimension, Affliction.Record) => 1.8f, // recordings decay there
        (Anomaly.AmnesticBreath, Affliction.Melt) => 1.8f,
        (Anomaly.PackHunt, Affliction.Dark) => 2f,
        (Anomaly.PackHunt, Affliction.Cold) => 1.4f,
        (Anomaly.Diagnosis, Affliction.Heat) => 1.8f,      // a fever
        (Anomaly.Examination, Affliction.Glass) => 1.6f,
        (Anomaly.TheCured, Affliction.Cold) => 1.8f,       // a morgue
        (Anomaly.LostSight, Affliction.Dark) => 2f,
        (Anomaly.BehindYou, Affliction.Glass) => 1.6f,
        (Anomaly.RadiantBleed, Affliction.Heat) => 1.8f,
        (Anomaly.InTheWalls, Affliction.Glass) => 2f,
        (Anomaly.PocketDimension, Affliction.Dark) => 1.6f,
        _ => 1f,
    };

    static Affliction Draw(Anomaly a, Affliction not)
    {
        float Odds(Affliction k) => k == not ? 0f : Lean(a, k) * (k == last ? 0.12f : k == before ? 0.5f : 1f);
        float total = 0f;
        foreach (var k in All) total += Odds(k);
        float r = Random.value * total;
        foreach (var k in All)
        {
            r -= Odds(k);
            if (r <= 0f && k != not) return k;
        }
        return All[0] != not ? All[0] : All[1];
    }

    /// <summary>An interference begins: what it does to the room this time.</summary>
    public void Begin(Anomaly a)
    {
        if (!enabled) return;
        // Corrosion is the walls rotting, by its name and its lines on the terminal.
        Main = Forced != Affliction.None ? Forced : a == Anomaly.Corrosion ? Affliction.Melt : Draw(a, Affliction.None);
        Second = Affliction.None;
        // Two of them in two out of three: the other at the second stage, or not before the third.
        float r = Random.value;
        joinStage = TrainingRun.On ? 0 : r < 0.38f ? 2 : r < 0.68f ? 3 : 0;
        partner = joinStage > 0 ? Draw(a, Main) : Affliction.None;
        before = last;
        last = Main;

        var own = Vector4.one;
        if (partner != Affliction.None && !Over(Main) && !Over(partner))
            own = Random.value < 0.5f ? new Vector4(1f, 0f, 1f, 0f) : new Vector4(0f, 1f, 1f, 0f);
        if (Random.value < 0.5f && own != Vector4.one) own = Vector4.one - own;
        Share(Main, own);
        if (partner != Affliction.None) Share(partner, own == Vector4.one ? own : Vector4.one - own);
        pending = true;
        joinAt = Time.time + 2.2f;
    }

    void Share(Affliction kind, Vector4 own)
    {
        if (kind == Affliction.Melt) { melt.Share(own); return; }
        var s = Of_(kind);
        if (s == null) return;
        s.share = own;
        s.look.SetVector(ShareId, own);
        if (s.glazed != null) s.glazed.SetVector(ShareId, own);
    }

    /// <summary>It is worse: what was held back may join.</summary>
    public void Stage(int stage)
    {
        if (!enabled) return;
        if (joinStage > 0 && stage >= joinStage && Second == Affliction.None && partner != Affliction.None)
        {
            Second = partner;
            Report(Second);
        }
        Surge(1f);
    }

    /// <summary>What the instruments make of it, on the terminal.</summary>
    void Report(Affliction kind)
    {
        var screen = director != null && director.Experiment != null ? director.Experiment.Screen : null;
        if (screen == null) return;
        screen.Log(kind switch
        {
            Affliction.Cold => Loc.F("Control room temperature: {0} °C. The heating is on.", -Random.Range(24, 47)),
            Affliction.Heat => Loc.F("Wall surface temperature: {0} °C. No fire detected.", Random.Range(410, 690)),
            Affliction.Glass => "Structural survey: the control room has no walls. There is somebody behind them.",
            Affliction.Dark => Loc.F("Light level: 10 %. All lamps report ON. Flashlight: {0}.", GameKeys.Name(GameKey.Flashlight)),
            Affliction.Stitch => Loc.F("Wall inspection: {0} sutures. Still being sewn from the other side.", Random.Range(140, 420)),
            Affliction.Breath => Loc.F("Ventilation is off. The walls breathe {0} times a minute.", Random.Range(9, 15)),
            Affliction.Record => "CAM 00: playback of the control room. The recording is of now.",
            Affliction.Flood => "Water in the control room, rising. The drains report dry. Occupants reflected: 2.",
            Affliction.Rise => "Gravity sensor: -9.81 m/s2. Secure all loose objects.",
            _ => "Paint sensor: the walls are liquid.",
        }, TerminalScreen.Amber);
    }

    /// <summary>
    /// How far it should get now (0 to 1), whichever it is. ended: it is over, and all of it draws back; lost: it takes the room at once.
    /// </summary>
    public void Drive(float strength, bool lost, Color? tint)
    {
        if (!enabled) { if (melt != null) melt.Drive(strength, lost); return; }
        if (pending && Time.time >= joinAt) { pending = false; if (strength > 0f) Report(Main); }
        float Want(Affliction k)
        {
            if (strength <= 0f || k != Main && k != Second) return 0f;
            if (lost) return 1f;
            // The dark is soon all over the room; there is nothing to watch for in half of it.
            float want = k == Affliction.Dark ? Mathf.Clamp01(0.25f + strength * 1.5f) : strength;
            return k == Second ? want * 0.92f : want;
        }
        melt.Drive(Want(Affliction.Melt), lost);
        if (tint.HasValue && melt.Amount > 0f) melt.Tint(tint.Value);
        float dt = Time.deltaTime;
        surge = Mathf.MoveTowards(surge, 0f, dt * 1.1f);
        foreach (var s in spreads)
        {
            // An ending has the room's cold to itself, and says from one moment to the next how far it has got (Ending.Frost).
            bool staged = s.kind == Affliction.Cold && Ending.Current != null;
            s.target = staged ? Ending.Current.Frost : Want(s.kind);
            if (staged) s.amount = s.target;
            if (s.target > 0f || s.amount > 0f)
            {
                // In fits, as the melt goes.
                float gait = 0.5f + 1.1f * Mathf.PerlinNoise(Time.time * 0.6f, 3.1f + (int)s.kind * 7f) + surge * 5f;
                s.amount = Mathf.MoveTowards(s.amount, s.target, dt * (lost ? 1.4f : s.target > s.amount ? 0.12f * gait : 0.3f));
            }
            bool on = s.amount > 0.002f;
            s.quad.enabled = on;
            if (s.windows != null) s.windows.enabled = on;
            if (on) s.look.SetFloat(AmountId, s.amount);
            if (on && s.glazed != null) s.glazed.SetFloat(AmountId, s.amount);
            Sound(s, dt, lost);
        }
        Shades(dt, lost);
        Torch();
        HallLamp.AllDim = Mathf.Lerp(1f, 0.14f, Mathf.Clamp01(Of(Affliction.Dark) * 1.8f));
        Lights();
        if (!lost) Air(dt);
    }

    /// <summary>What some of them have besides a shader: the water, the tape, what rises, the breath, the thread; and what a claw goes through by now.</summary>
    void Shades(float dt, bool lost)
    {
        float t = Time.time;
        float water = Of(Affliction.Flood);
        if (flood != null)
        {
            flood.Amount = water;
            flood.Dim = Mathf.Lerp(1.35f, 0.4f, Of(Affliction.Dark));
        }
        if (Guest != null) Guest.InWater = !lost && water > 0.3f;
        if (recording != null) recording.On = Of(Affliction.Record) > 0.002f;
        if (rise != null) { rise.Amount = Of(Affliction.Rise); rise.Lost = lost; }

        var breath = Of_(Affliction.Breath);
        if (breath != null && breath.amount > 0f)
        {
            // Quicker as it takes hold of the room.
            float before = breathing;
            breathing += dt * 6.2832f / Mathf.Lerp(6.2f, 3.8f, breath.amount);
            float full = 0.5f - 0.5f * Mathf.Cos(breathing);
            Shader.SetGlobalVector(BreathId, new Vector4(full, breathing, 0f, 0f));
            breath.bed.volume *= Mathf.Lerp(0.86f, 1f, Mathf.Abs(Mathf.Sin(breathing)));
            // The studs, when it is full.
            if (Mathf.Floor(before / 6.2832f + 0.5f) != Mathf.Floor(breathing / 6.2832f + 0.5f) && breath.amount > 0.15f && melt.Front(breath.amount * breath.reach, breath.band * 2f, breath.share, out var stud, out _))
                OfficeAmbience.At(stud, OfficeAudio.Groan(Random.Range(0, 4)), 0.16f, Random.Range(0.75f, 0.95f), 9f);
        }
        var thread = Of_(Affliction.Stitch);
        if (thread != null && thread.amount > 0f)
        {
            // Drawn in, held, and let go a little.
            if (t >= nextPull)
            {
                nextPull = t + Mathf.Lerp(4.5f, 2.2f, thread.amount) * Random.Range(0.8f, 1.3f);
                pull = 1.6f;
                if (melt.Front(thread.amount * thread.reach, thread.band * 2f, thread.share, out var knot, out _))
                    OfficeAmbience.At(knot, OfficeAudio.Scrape(Random.Range(0, 3)), 0.22f, Random.Range(0.42f, 0.55f), 9f);
            }
            pull = Mathf.MoveTowards(pull, 0f, dt * 0.75f);
            float drawn = Mathf.MoveTowards(thread.look.GetFloat(PullId), Mathf.Clamp01(pull), dt * (pull > 0.9f ? 3.5f : 0.8f));
            thread.look.SetFloat(PullId, drawn);
            thread.glazed.SetFloat(PullId, drawn);
        }

        for (int i = 0; i < Kinds.Length; i++)
        {
            if (Kinds[i] == Affliction.Melt) { kinds[i] = new Vector4(melt.Got, melt.Band, i, melt.Amount > 0.002f ? 1f : 0f); kindShare[i] = melt.Owned; continue; }
            var s = Of_(Kinds[i]);
            kinds[i] = s == null ? Vector4.zero : new Vector4(s.amount * s.reach, s.band, i, s.amount > 0.002f ? 1f : 0f);
            if (s != null) kindShare[i] = s.share;
        }
        Shader.SetGlobalVectorArray(KindsId, kinds);
        Shader.SetGlobalVectorArray(KindShareId, kindShare);
    }

    /// <summary>It jumps ahead: a stage begun, a blow landed, the station's handle slipped.</summary>
    public void Surge(float strength)
    {
        surge = Mathf.Max(surge, strength);
        if (melt != null) melt.Surge(strength);
    }

    /// <summary>It gives another start, somewhere in view, and is heard to. False if there is nothing in the room to do it.</summary>
    public bool Stir(Vector3? at)
    {
        var kind = Second != Affliction.None && Random.value < 0.5f ? Second : Main;
        if (Of(kind) < 0.05f) return false;
        Surge(1f);
        if (at.HasValue) Crack(kind, at.Value, 0.45f);
        return true;
    }

    // ---------------------------------------------------------------- the light

    void Torch()
    {
        if (torch == null) torch = FindFirstObjectByType<OperatorFlashlight>();
        var beam = torch != null ? torch.Beam : null;
        if (beam == null) return;
        Vector3 p = beam.transform.position, f = beam.transform.forward;
        Shader.SetGlobalVector(TorchAtId, new Vector4(p.x, p.y, p.z, torch.Level));
        Shader.SetGlobalVector(TorchWayId, new Vector4(f.x, f.y, f.z, Mathf.Cos(beam.spotAngle * 0.5f * Mathf.Deg2Rad)));
    }

    void Lights()
    {
        float t = Time.time;
        for (int i = 0; i < 2; i++)
        {
            Burn(fires[i], Affliction.Heat, i, 2.1f * (0.75f + 0.35f * Mathf.PerlinNoise(t * 3.1f, i * 9f) + 0.1f * Mathf.Sin(t * 1.3f + i * 2f)));
            Burn(chills[i], Affliction.Cold, i, 0.7f);
        }
    }

    void Burn(Light lamp, Affliction kind, int seed, float full)
    {
        var s = Of_(kind);
        // Only at a place that is its own.
        float level = s == null || s.share[seed] < 0.5f ? 0f : Mathf.SmoothStep(0f, 1f, s.amount * 1.9f - 0.1f - melt.Seeds[seed].w * 0.1f);
        lamp.enabled = level > 0.01f;
        lamp.intensity = full * level;
    }

    // ---------------------------------------------------------------- the air

    /// <summary>What falls, rises and hangs in it.</summary>
    void Air(float dt)
    {
        float cold = Of(Affliction.Cold), heat = Of(Affliction.Heat);
        if (veils != null && cold > 0.08f)
        {
            var s = Of_(Affliction.Cold);
            fogCharge += dt * 5.5f * cold;
            for (; fogCharge >= 1f; fogCharge -= 1f)
                // It pours off the walls and lies on the floor.
                if (melt.Front(s.amount * s.reach, s.band * 2.4f, s.share, out var at, out var n) && !melt.InTheWay(at))
                    Puff(at + n * 0.12f, n * 0.12f + Vector3.down * Random.Range(0.25f, 0.6f), Random.Range(0.25f, 0.55f), Random.Range(2.2f, 4f), new Color(0.72f, 0.86f, 1f, 0.34f));
            if (cold > 0.2f && Time.time >= nextBreath)
            {
                // The operator's own breath.
                nextBreath = Time.time + Random.Range(3.2f, 4.4f);
                var mouth = eye.position + eye.forward * 0.3f - eye.up * 0.13f;
                for (int i = 0; i < 4; i++)
                    Puff(mouth + eye.forward * 0.03f * i, eye.forward * Random.Range(0.18f, 0.34f) + Vector3.up * Random.Range(0.02f, 0.08f) + eye.right * Random.Range(-0.04f, 0.04f), Random.Range(0.05f, 0.1f), Random.Range(1f, 1.7f), new Color(0.8f, 0.9f, 1f, 0.2f));
            }
        }
        if (heat <= 0.08f) return;
        var h = Of_(Affliction.Heat);
        if (veils != null)
        {
            smokeCharge += dt * 3.2f * heat;
            for (; smokeCharge >= 1f; smokeCharge -= 1f)
                if (melt.Front(h.amount * h.reach, h.band * 1.6f, h.share, out var at, out var n) && !melt.InTheWay(at))
                {
                    at.y = Mathf.Max(at.y, melt.Ceiling - 0.5f);
                    Puff(at + n * 0.1f, n * 0.1f + Vector3.up * 0.25f, Random.Range(0.3f, 0.6f), Random.Range(2.5f, 4.2f), new Color(0.13f, 0.11f, 0.1f, 0.6f));
                }
        }
        if (embers == null) return;
        emberCharge += dt * (14f * heat + 60f * surge * heat);
        for (; emberCharge >= 1f; emberCharge -= 1f)
        {
            if (!melt.Front(h.amount * h.reach, h.band * 2.2f, h.share, out var at, out var n) || melt.InTheWay(at)) continue;
            embers.Emit(new ParticleSystem.EmitParams
            {
                position = at + n * 0.03f,
                velocity = n * Random.Range(0.05f, 0.4f) + Vector3.up * Random.Range(0.15f, 0.6f) + Random.insideUnitSphere * 0.1f,
                startSize = Mathf.Lerp(0.003f, 0.013f, Mathf.Pow(Random.value, 2.5f)),
                startLifetime = Random.Range(1.2f, 3.4f),
                startColor = Color.Lerp(new Color(1f, 0.5f, 0.35f), Color.white, Random.value),
                rotation3D = Random.insideUnitSphere * 360f,
                angularVelocity3D = Random.insideUnitSphere * 300f,
            }, 1);
        }
    }

    void Puff(Vector3 at, Vector3 way, float size, float seconds, Color colour)
    {
        veils.Emit(new ParticleSystem.EmitParams
        {
            applyShapeToPosition = false, position = at, velocity = way, startSize = size, startLifetime = seconds, startColor = colour, rotation = Random.Range(0f, 360f),
        }, 1);
    }

    // ---------------------------------------------------------------- the sound

    void Sound(Spread s, float dt, bool lost)
    {
        float want = lost ? 0f : s.volume * Mathf.SmoothStep(0f, 1f, s.amount * 1.8f);
        s.bed.volume = Mathf.MoveTowards(s.bed.volume, want, dt * 0.4f);
        if (s.bed.volume > 0.002f && !s.bed.isPlaying) s.bed.Play();
        else if (s.bed.volume <= 0.002f && s.bed.isPlaying) s.bed.Stop();
        if (lost || s.amount < 0.12f || Time.time < s.nextSound || s.kind == Affliction.Dark) return;
        s.nextSound = Time.time + Mathf.Lerp(5f, 1.8f, s.amount) * Random.Range(0.6f, 1.5f);
        if (melt.Front(s.amount * s.reach, s.band * 1.8f, s.share, out var at, out _)) Crack(s.kind, at, 0.28f);
    }

    /// <summary>What it sounds like where it is at work.</summary>
    static void Crack(Affliction kind, Vector3 at, float volume)
    {
        switch (kind)
        {
            // Ice taking up the strain.
            case Affliction.Cold: OfficeAmbience.At(at, OfficeAudio.Groan(Random.Range(0, 4)), volume, Random.Range(1.7f, 2.3f), 9f); break;
            case Affliction.Heat: OfficeAmbience.At(at, Random.value < 0.6f ? AnomalyAudio.Sizzle() : AnomalyAudio.Thud(20 + Random.Range(0, 3)), volume, Random.Range(1.2f, 1.7f), 9f); break;
            // Somebody tries the glass.
            case Affliction.Glass: OfficeAmbience.At(at, OfficeAudio.Knock(Random.Range(0, 3)), volume * 0.8f, Random.Range(1.3f, 1.6f), 9f); break;
            // Something tears, and is sewn.
            case Affliction.Stitch: OfficeAmbience.At(at, OfficeAudio.Scrape(Random.Range(0, 3)), volume * 0.8f, Random.Range(0.8f, 1.05f), 9f); break;
            case Affliction.Breath: OfficeAmbience.At(at, OfficeAudio.Groan(Random.Range(0, 4)), volume * 0.8f, Random.Range(0.7f, 0.9f), 9f); break;
            case Affliction.Record: OfficeAmbience.At(at, AnomalyAudio.Click(), volume, Random.Range(0.5f, 0.8f), 9f); break;
            case Affliction.Flood: OfficeAmbience.At(at, OfficeAudio.Drip(Random.Range(0, 9)), volume, 0.55f, 9f); break;
            case Affliction.Rise: OfficeAmbience.At(at, OfficeAudio.Drip(Random.Range(0, 9)), volume, 1.35f, 9f); break;
            case Affliction.Dark: OfficeAmbience.At(at, OfficeAudio.Scrape(Random.Range(0, 2)), volume, 0.7f, 9f); break;
            default: OfficeAmbience.At(at, OfficeAudio.Drip(Random.Range(0, 9)), volume, 0.7f); break;
        }
    }
}
