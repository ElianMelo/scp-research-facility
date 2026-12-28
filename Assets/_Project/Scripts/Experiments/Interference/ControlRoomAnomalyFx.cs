using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What an interference does to the control room, read every frame from the room's
/// ContainmentInterference: its anomaly, how far it has gone, and whether it has taken the room.
/// Channels: the operator's view shakes, rolls and sways; the room's lights flicker, dim, fail or
/// surge; the chamber's lights fail; a shadow of the subject is cast on the wall the layout keeps
/// for it (Office) by an emergency lamp (an invisible, shadow-only copy of its model); the room melts, freezes,
/// burns, turns to glass or goes dark, one or two of those drawn anew each time (RoomAfflictions);
/// the operator's sight hazes, doubles and darkens; the CCTV feed snows, tears, ghosts and decays;
/// the terminal's log garbles, loses entries and its clock jumps or runs backwards; the desk glows
/// with re-emitted radiation; and the room is full of sound: voices on the intercom, impacts on the
/// walls and the door, rumble, drone, corrosion, Geiger ticks. Some have a sight of their own as well:
/// a voice that is seen crossing the room and mouths in the breath on the glass (VoiceWaves), walls that
/// swell, tear and break round the doors with blood coming in under them (RoomMarks), the operator's
/// sight closing in on their heartbeat and black veins climbing their own hands, the statue burnt onto the
/// walls or standing in the monitor's dark glass (MonitorReflection). Each anomaly picks its own mix (Profile),
/// all of it drawn from the subject's file (see CLAUDE.md, "SCP lore"), borrows something small from another
/// (Borrow), and between them odd things happen beside the operator, wherever they are (Oddities). As much of
/// it as can be is in the room, on its real surfaces; what is done to the operator's eyes is kept faint (Eyes).
/// </summary>
public class ControlRoomAnomalyFx : MonoBehaviour
{
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int HazeId = Shader.PropertyToID("_Haze");
    static readonly int HazeColorId = Shader.PropertyToID("_HazeColor");
    static readonly int DoubleId = Shader.PropertyToID("_Double");
    static readonly int DarkId = Shader.PropertyToID("_Dark");
    static readonly int BlackId = Shader.PropertyToID("_Black");
    static readonly int SwimId = Shader.PropertyToID("_Swim");
    static readonly int BloodId = Shader.PropertyToID("_Blood");
    static readonly int SpecksId = Shader.PropertyToID("_Specks");
    static readonly int SpeckColorId = Shader.PropertyToID("_SpeckColor");
    static readonly int SnowId = Shader.PropertyToID("_Snow");
    static readonly int TearId = Shader.PropertyToID("_Tear");
    static readonly int GhostId = Shader.PropertyToID("_Ghost");
    static readonly int DecayId = Shader.PropertyToID("_Decay");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static readonly int TunnelId = Shader.PropertyToID("_Tunnel");
    static readonly int BeatId = Shader.PropertyToID("_Beat");
    static readonly int BlightId = Shader.PropertyToID("_ArmBlight");

    [SerializeField] ContainmentInterference director;
    [SerializeField] OperatorInteraction operatorView;
    [SerializeField] TerminalScreen screen;

    [Header("Lights")]
    [Tooltip("The control room's ceiling lights: they flicker, fail and surge. Without a shadow light, the first casts the subject's shadow.")]
    [SerializeField] Light[] roomLights;
    [Tooltip("The monitor's glow on the desk: it stays on, dimmer, when the room goes dark.")]
    [SerializeField] Light crtGlow;
    [Tooltip("The ceiling fixtures' glowing tubes, dimmed with the lights.")]
    [SerializeField] Renderer[] fixtures;
    [SerializeField] Light[] chamberLights;

    [Header("Shadow on the back wall")]
    [Tooltip("A shadow-only copy of the subject's model.")]
    [SerializeField] Transform shadowCaster;
    [Tooltip("The emergency lamp behind the operator that throws the shadow forward onto the back wall: off until " +
             "a shadow shows, then up to the intensity it is set to here. Without one the first room light throws it.")]
    [SerializeField] Light shadowLight;
    [Tooltip("The wall it falls on, and the walls that can be struck.")]
    [SerializeField] Office office;

    [Header("Surfaces")]
    [Tooltip("The room turning into something else.")]
    [SerializeField] RoomMelt roomMelt;
    RoomAfflictions afflictions;
    RoomTraces traces;
    ExtraDoor extraDoor;
    WrongWindow wrongWindow;
    [Tooltip("What is done to its walls, its doorways and the dust on its desk.")]
    [SerializeField] RoomMarks marks;
    [SerializeField] OperatorSight sight;
    [SerializeField] RawImage feed;
    [SerializeField] ParticleSystem dust;
    ParticleSystem veils;

    public void Configure(ContainmentInterference interference, OperatorInteraction view, TerminalScreen terminal,
        Light[] room, Light glow, Renderer[] tubes, Light[] chamber, Transform caster, Office layout,
        RoomMelt melt, RoomMarks wallMarks, OperatorSight eyes, RawImage feedImage, ParticleSystem ceilingDust)
    {
        director = interference; operatorView = view; screen = terminal; roomLights = room; crtGlow = glow; fixtures = tubes;
        chamberLights = chamber; shadowCaster = caster; office = layout; roomMelt = melt; marks = wallMarks; sight = eyes;
        feed = feedImage; dust = ceilingDust;
    }

    public void ConfigureShadowLight(Light light) => shadowLight = light;

    /// <summary>How badly the CRT picture breaks up, for the experiment's terminal.</summary>
    public float Glitch { get; private set; }

    /// <summary>The subject has left the chamber for the halls (HallStalker): the feed shows the chamber empty.</summary>
    public bool Away { get; set; }

    /// <summary>The control room's lights drop out for a moment, all of them.</summary>
    public void Outage(float seconds)
    {
        Pulse(0f, seconds);
        // It has come nearer: the picture goes with the lights, and is longer coming back.
        if (showing == Anomaly.BehindYou && mirror != null) mirror.Blackout(seconds + Mathf.Lerp(0.35f, 0.8f, severity));
    }

    Vector4 wallArea;
    Vector3 OnWall(float x, float y) => office.WallFoot + office.WallAlong * x + Vector3.up * y;
    Vector3 Strike() => office.Strikes.Length > 0 ? office.Strikes[Random.Range(0, office.Strikes.Length)] : OnWall(wallArea.x, 1.5f);

    // ---------------------------------------------------------------- state

    enum Impact { None, Wall, Door, Roaming, Creak }

    struct Channels
    {
        public float room, crt, chamber, flicker, surge, chamberOutages;
        public float tremor, roll, sway;
        public float shadow, walls, hideSubject;
        public float haze, doubled, dark, black, swim, blood, specks;
        public Color hazeColor;
        public float snow, tear, ghost, decay;
        public float corrupt, amnesia;
        public TerminalScreen.ClockMode clock;
        public float glow;
        public Color glowColor;
        public float glitch;
        public float voiceRate, voicePitch, voiceVolume;
        public AnomalyAudio.VoiceStyle voiceStyle;
        public bool voiceBehind;
        public float impactRate;
        public Impact impact;
        public AudioClip bed;
        public float bedVolume, drone, ticks;
        public float waves, dust, claws, seep, tunnel, blight, reflect;
        public int mouths;
    }

    sealed class Dimmer
    {
        readonly Light light;
        float baseIntensity, lastSet;

        public Dimmer(Light l)
        {
            light = l;
            baseIntensity = lastSet = l != null ? l.intensity : 0f;
        }

        /// <summary>Scales the light; if something else set its intensity since, that becomes its own level.</summary>
        public void Apply(float mult)
        {
            if (light == null) return;
            if (Mathf.Abs(light.intensity - lastSet) > 1e-4f) baseIntensity = light.intensity;
            lastSet = baseIntensity * Mathf.Max(0f, mult);
            light.intensity = lastSet;
        }
    }

    Dimmer[] room, chamber;
    Dimmer glowDimmer;
    Color[] fixtureEmission;
    MaterialPropertyBlock block;
    Material hazeMat, feedMat;
    Light radiance;
    Renderer[] subjectRenderers;
    SubjectMotion subjectMotion;
    bool subjectHidden;

    Anomaly showing;
    float presence, severity;
    float relief;
    int stage;

    // Lights.
    float calmed = 1f;
    float dropUntil, dropLevel = 1f, flashUntil, flashLevel = 1f;
    float chamberOutUntil, nextChamberOut;
    bool chamberOut;
    float blinkAt;

    // View.
    float impulse;

    // Shadow.
    Renderer[] casterRenderers;
    Animator casterAnimator;
    Vector3 casterScale;
    Quaternion casterTilt = Quaternion.identity;
    float casterYawOffset;
    float casterHeight = 1.8f;
    Vector3 casterCentre;
    float shadowX, shadowDir = 1f, shadowGrowth;
    Vector2 shadowSpot;
    bool shadowShown;
    float shadowLightLevel, shadowFade;

    // Sound.
    AudioSource voice, impactSource, bed, drone, panel, ticker;
    float nextVoice, nextImpact, tickCharge;
    int voiceSeed, impactSeed;

    // Sights of their own.
    VoiceWaves waves;
    MonitorReflection mirror;
    WallFigure figure;
    float nextOdd;
    Odd lastOdd;
    Loan loan;
    OperatorHands hands;
    float nextClaws, heart, beat, feedFlash;

    // ---------------------------------------------------------------- setup

    void Awake()
    {
        if (office == null) office = FindFirstObjectByType<Office>();
        if (office == null) { Debug.LogWarning("No office layout for the interferences", this); enabled = false; return; }
        wallArea = office.WallArea;
        block = new MaterialPropertyBlock();
        room = Dimmers(roomLights);
        chamber = Dimmers(chamberLights);
        glowDimmer = crtGlow != null ? new Dimmer(crtGlow) : null;
        if (fixtures != null)
        {
            fixtureEmission = new Color[fixtures.Length];
            for (int i = 0; i < fixtures.Length; i++)
            {
                var m = fixtures[i] != null ? fixtures[i].sharedMaterial : null;
                fixtureEmission[i] = m != null && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black;
            }
        }
        if (sight != null) hazeMat = sight.Look;
        if (feed != null && feed.material != null && feed.material.shader.name == "SCP/Anomaly/FeedCorrupt") feedMat = feed.material = new Material(feed.material);

        var view = operatorView != null ? operatorView.transform.position : new Vector3(0f, 1.4f, -0.4f);
        if (shadowLight != null)
        {
            shadowLightLevel = shadowLight.intensity;
            shadowLight.intensity = 0f;
            shadowLight.enabled = false;
        }

        radiance = new GameObject("Light_Radiance").AddComponent<Light>();
        radiance.transform.SetParent(transform, false);
        radiance.transform.position = new Vector3(view.x, view.y + 0.2f, view.z + 1.2f);
        radiance.type = LightType.Point;
        radiance.range = 3.5f;
        radiance.intensity = 0f;
        radiance.shadows = LightShadows.None;
        radiance.enabled = false;

        voice = Source("Audio_Intercom", new Vector3(view.x - 0.75f, view.y - 0.25f, view.z + 1.1f), 0.75f, false);
        impactSource = Source("Audio_Impact", OnWall(wallArea.x, 1.4f), 0.85f, false);
        bed = Source("Audio_Bed", view + Vector3.forward, 0.3f, true);
        drone = Source("Audio_Drone", view + Vector3.forward, 0.1f, true);
        drone.clip = AnomalyAudio.Drone();
        var panelPoint = director != null ? director.Panel.position : view + Vector3.right;
        panel = Source("Audio_Panel", panelPoint, 0.7f, false);
        ticker = Source("Audio_Geiger", new Vector3(view.x + 0.4f, view.y - 0.35f, view.z + 0.8f), 0.6f, false);

        waves = gameObject.AddComponent<VoiceWaves>();
        waves.Configure(voice, dust, office, operatorView);
        mirror = gameObject.AddComponent<MonitorReflection>();
        figure = gameObject.AddComponent<WallFigure>();
        afflictions = gameObject.AddComponent<RoomAfflictions>();
        afflictions.Configure(director, roomMelt, office, operatorView != null ? operatorView.transform : null, dust);
        if (operatorView != null)
        {
            var sees = operatorView.GetComponent<Camera>();
            var room = director != null ? director.Experiment : null;
            traces = gameObject.AddComponent<RoomTraces>();
            traces.Configure(room, office, marks, sees);
            extraDoor = gameObject.AddComponent<ExtraDoor>();
            extraDoor.Configure(room, office, marks, sees);
            wrongWindow = gameObject.AddComponent<WrongWindow>();
            wrongWindow.Configure(office, sees, afflictions.Guest);
        }
        if (screen != null && operatorView != null) mirror.Configure(screen.Glass, operatorView.GetComponent<Camera>());
        // The operator's arms are drawn with the same veins and noise as everything else.
        Shader.SetGlobalVector(BlightId, Vector4.zero);
        if (hazeMat != null)
        {
            Shader.SetGlobalTexture("_BlightVeins", hazeMat.GetTexture("_CrystalTex"));
            Shader.SetGlobalTexture("_BlightNoise", hazeMat.GetTexture("_NoiseTex"));
        }
    }

    /// <summary>
    /// The subject in the room and the copy of it that throws the shadow. Not in Awake: the experiment
    /// puts the loaded subject in the chamber in its own.
    /// </summary>
    /// <summary>They sink and come back, without going out.</summary>
    public void Sag(float seconds) => Pulse(0.35f, seconds);

    void TakeSubject()
    {
        var subject = director != null && director.Experiment != null ? director.Experiment.Subject : null;
        if (subject != null)
        {
            subjectRenderers = subject.GetComponentsInChildren<Renderer>();
            subjectMotion = subject.GetComponent<SubjectMotion>();
            // The scene's caster copies the chamber's partner; the room may hold another subject (Loadout).
            shadowCaster = SubjectShadow.Match(shadowCaster, subject, transform);
        }
        if (shadowCaster != null)
        {
            casterRenderers = shadowCaster.GetComponentsInChildren<Renderer>(true);
            casterAnimator = shadowCaster.GetComponentInChildren<Animator>();
            if (casterAnimator != null) casterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            casterScale = shadowCaster.localScale;
            casterYawOffset = subjectMotion != null ? subjectMotion.YawOffset : 0f;
            casterTilt = subjectMotion != null ? subjectMotion.RestTilt : shadowCaster.rotation;
            if (casterRenderers.Length > 0)
            {
                // Measured standing at rest scale, before it is turned and scaled for the wall
                // (the scene keeps its renderers off: a disabled renderer has no bounds).
                foreach (var r in casterRenderers) r.enabled = true;
                shadowCaster.rotation = casterTilt;
                var b = casterRenderers[0].bounds;
                foreach (var r in casterRenderers) b.Encapsulate(r.bounds);
                casterHeight = Mathf.Max(0.2f, b.size.y);
                casterCentre = shadowCaster.InverseTransformPoint(b.center);
                // 939 is not on all fours yet, as it is bound.
                if (shadowCaster.GetComponent<EndingBeast>() != null) { casterHeight = EndingBeast.Tall; casterCentre = new Vector3(0f, EndingBeast.Tall * 0.5f, 0.25f); }
            }
            foreach (var r in casterRenderers)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                r.renderingLayerMask = 3u; // the room's lamps and the halls': it may fall on a wall beyond the glass
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
                r.enabled = false;
            }
        }
    }

    void Start()
    {
        TakeSubject();
        if (director != null && operatorView != null)
            figure.Configure(director.Experiment, operatorView.GetComponent<Camera>());
        if (director != null && office != null)
        {
            director.Began += OnBegan;
            director.StageChanged += OnStage;
            director.CountermeasureFired += OnCountermeasure;
            director.Slipped += OnSlipped;
            director.TookOver += OnTookOver;
        }
        shadowX = Mathf.Lerp(wallArea.x, wallArea.y, 0.3f);
    }

    void OnDestroy()
    {
        Shader.SetGlobalVector(BlightId, Vector4.zero);
        if (director == null) return;
        director.Began -= OnBegan;
        director.StageChanged -= OnStage;
        director.CountermeasureFired -= OnCountermeasure;
        director.Slipped -= OnSlipped;
        director.TookOver -= OnTookOver;
    }

    static Dimmer[] Dimmers(Light[] lights)
    {
        if (lights == null) return new Dimmer[0];
        var d = new Dimmer[lights.Length];
        for (int i = 0; i < lights.Length; i++) d[i] = new Dimmer(lights[i]);
        return d;
    }

    AudioSource Source(string name, Vector3 position, float spatial, bool loop)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = position;
        var a = AudioBuses.Route(go.AddComponent<AudioSource>(), name == "Audio_Intercom" ? AudioBus.Voices : loop ? AudioBus.Ambience : AudioBus.Effects);
        a.playOnAwake = false;
        a.loop = loop;
        a.spatialBlend = spatial;
        a.dopplerLevel = 0f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 1f;
        a.maxDistance = 14f;
        a.volume = loop ? 0f : 1f;
        return a;
    }

    // ---------------------------------------------------------------- events

    void OnBegan(Anomaly a)
    {
        showing = a;
        nextVoice = Time.time + Random.Range(0.6f, 1.8f);
        nextImpact = Time.time + Random.Range(0.8f, 2f);
        blinkAt = Time.time + Random.Range(1f, 2.5f);
        nextChamberOut = Time.time + Random.Range(0.5f, 1.5f);
        shadowGrowth = 0f;
        shadowSpot = RandomWallSpot();
        nextClaws = Time.time + Random.Range(1.5f, 3f);
        nextOdd = Time.time + Random.Range(4f, 6f);
        figure.Prepare();
        afflictions.Begin(a);
        Borrow(a);
        heart = 0f;
        if (a == Anomaly.ManyVoices) waves.Place();
        Pulse(0.7f, 0.25f);
        impactSource.PlayOneShot(AnomalyAudio.Static(), 0.25f);
    }

    void OnStage(Anomaly a, int s)
    {
        if (s <= 1) return;
        // Each stage is felt to come: the lights sag, the building groans, and somebody is on the walls.
        // Nothing jumps out while the run is on.
        Pulse(0.4f, 0.5f);
        impulse = Mathf.Max(impulse, 0.22f);
        nextOdd = Time.time + Random.Range(0.7f, 1.6f);
        afflictions.Stage(s);
        impactSource.transform.position = Strike();
        impactSource.PlayOneShot(OfficeAudio.Groan(s % 2), 0.5f);
        // Something is wrong with the operator's hands.
        if (a != Anomaly.Examination) return;
        if (hands == null) hands = FindFirstObjectByType<OperatorHands>();
        if (hands != null) hands.LookAtThem(s == 2 ? 3.2f : 2.6f);
    }

    void OnCountermeasure(Anomaly chosen)
    {
        string name = AnomalyInfo.Of(chosen).Countermeasure;
        panel.PlayOneShot(AnomalyAudio.Clunk(), 0.9f);
        switch (name)
        {
            case "FLOODLIGHTS":
            case "EMERGENCY LIGHTS":
                flashUntil = Time.time + 0.7f;
                flashLevel = 2.6f;
                figure.Wash();
                break;
            case "SEVER INTERCOM":
            case "SEVER AUDIO LINK":
                voice.Stop();
                voice.PlayOneShot(AnomalyAudio.Static(), 0.6f);
                break;
            case "SEAL CONTROL ROOM":
                impactSource.transform.position = BehindOperator();
                impactSource.PlayOneShot(AnomalyAudio.Bang(3), 0.8f);
                impulse = Mathf.Max(impulse, 0.6f);
                break;
            case "LEAD SHUTTERS":
                flashUntil = Time.time + 0.45f;
                flashLevel = 0.25f;
                impulse = Mathf.Max(impulse, 0.35f);
                break;
            case "OBSERVATION SWEEP":
                voice.PlayOneShot(AnomalyAudio.Static(), 0.4f);
                break;
            case "EM SUPPORTS":
                panel.PlayOneShot(AnomalyAudio.Hum(), 0.5f);
                Pulse(0.3f, 0.4f);
                break;
        }
    }

    /// <summary>The station's handle slipped: all that was held back comes in at once.</summary>
    void OnSlipped(Anomaly a)
    {
        impulse = Mathf.Max(impulse, 0.4f);
        afflictions.Surge(1f);
        Pulse(0.3f, 0.5f);
        impactSource.transform.position = Strike();
        impactSource.PlayOneShot(AnomalyAudio.Thud(11), 0.4f);
    }

    void OnTookOver(Anomaly a)
    {
        showing = a;
        voice.Stop();
    }

    /// <summary>The panel refused: a buzzer.</summary>
    public void Refused() => panel.PlayOneShot(AnomalyAudio.Buzzer(), 0.6f);

    // ---------------------------------------------------------------- update

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool active = director != null && director.Active != Anomaly.None;
        bool lost = director != null && director.Lost;
        if (active) { showing = director.Active; stage = director.Stage; }
        presence = Mathf.MoveTowards(presence, active || lost ? 1f : 0f, dt * (active || lost ? 1.2f : 0.55f));
        severity = lost ? 1f : active ? Mathf.Lerp(severity, director.Severity, 1f - Mathf.Exp(-3f * dt)) : severity;
        if (presence <= 0f && !lost) showing = Anomaly.None;

        var c = Default();
        if (showing != Anomaly.None) Profile(showing, severity, Mathf.Max(1, stage), ref c);
        // The station's handle draws it out of the room by as much as it gives, and it comes back as the handle does.
        float held = director != null ? director.Relief : 0f;
        relief = Mathf.Lerp(relief, held, 1f - Mathf.Exp(-dt * (held > relief ? 9f : 4f)));
        Lend(severity, Mathf.Max(1, stage), ref c);
        Scale(ref c, presence * (1f - relief * 0.9f));
        // Lost, it lets go of the room all at once, and the room is the ending's.
        var ending = Ending.Current;
        if (ending != null) c = Handed(ending);
        else if (!lost) Eyes(ref c);

        ApplySights(c, active || lost && ending == null, dt);
        Oddities(active && !lost);
        ApplyView(c, dt);
        ApplyLights(c, dt);
        ApplyShadow(c, dt);
        ApplySurfaces(c);
        ApplySound(c, dt);
        ApplySubject(c);
        if (screen != null)
        {
            screen.Corruption = c.corrupt;
            screen.Amnesia = c.amnesia;
            screen.Clock = c.clock;
        }
        Glitch = c.glitch;
    }

    /// <summary>
    /// What is wrong should be seen in the room, not on the screen: of what is done to the operator's own sight only
    /// enough is left to feel it. The haze stays, which hangs in the air of the room.
    /// </summary>
    static void Eyes(ref Channels c)
    {
        c.doubled *= 0.25f; c.swim *= 0.3f; c.blood *= 0.15f; c.dark *= 0.4f; c.specks *= 0.3f; c.tunnel *= 0.4f;
    }

    // ---------------------------------------------------------------- odd things beside the operator

    /// <summary>What can happen beside them; the O5 override can ask for one of them.</summary>
    public enum Odd { None, Shadow, Body, Walls, Claws, Lean, Sag, Footprints, Writing, Door, Window }
    const int Odds = 11;
    public static Odd ForcedOdd { get; set; }
    static readonly Odd[][] Suits =
    {
        new[] { Odd.Claws, Odd.Footprints, Odd.Writing }, // 939
        new[] { Odd.Writing, Odd.Door, Odd.Footprints },  // 049
        new[] { Odd.Window, Odd.Footprints, Odd.Door },   // 650
        new[] { Odd.Door, Odd.Footprints, Odd.Writing },  // 106
    };

    /// <summary>
    /// Between everything else, something happens beside whatever the operator is looking at, at the desk or at the
    /// station: a shadow walks in along the wall, a body presses through it (or stands behind it, where it is glass),
    /// whatever has the walls gives a start, something is dragged along the wall or leans on it from the other side, wet feet cross the
    /// floor, words are scratched in the paint, there is a door where there was none, a window looks into the wrong room. Never the same twice running, never in the
    /// middle of the view, never at once. The worse it gets, the more often; held back by the station's handle, never.
    /// </summary>
    void Oddities(bool wanted)
    {
        figure.Held = relief;
        if (!wanted) { if (director != null && director.Lost) figure.Away(); return; }
        if (Time.time < nextOdd || relief > 0.25f) return;
        bool did = false;
        // Somebody on the wall first of all, where there is wall enough in view and it wasn't that the last time.
        bool figureLast = lastOdd is Odd.Shadow or Odd.Body;
        for (int k = 0; k < 9 && !did; k++)
        {
            var odd = k == 0 && !figureLast && Random.value < 0.55f ? stage > 1 && Random.value < 0.4f ? Odd.Body : Odd.Shadow : (Odd)Random.Range(1, Odds);
            if (k == 1 && Random.value < 0.6f && director != null) { var own = Suits[(int)director.Experiment.Profile.Id]; odd = own[Random.Range(0, own.Length)]; }
            if (ForcedOdd != Odd.None && k < 2) odd = ForcedOdd;
            else if (odd == lastOdd) continue;
            did = Happen(odd);
            if (did) lastOdd = odd;
        }
        nextOdd = Time.time + (did ? stage switch { 1 => Random.Range(5f, 8f), 2 => Random.Range(4f, 6.5f), _ => Random.Range(3f, 5f) } : 1.2f);
    }

    bool Happen(Odd odd)
    {
        var style = subjectMotion != null ? subjectMotion.MotionStyle : SubjectMotion.Style.Walker;
        switch (odd)
        {
            case Odd.Shadow:
                if (afflictions.Of(Affliction.Glass) > 0.15f && figure.Come(WallFigure.Act.Beyond, 1f, Random.Range(9f, 13f))) return true;
                // Its shadow is on the layout's own wall already, or it leaves prints instead (Burn).
                if (shadowShown && operatorView != null && operatorView.AtDesk || showing == Anomaly.LostSight) return false;
                return figure.Come(WallFigure.Act.Shadow, stage switch { 1 => 0.75f, 2 => 0.88f, _ => 0.96f }, Random.Range(6f, 9f), 0.9f + 0.12f * stage);
            case Odd.Body:
                if (afflictions.Of(Affliction.Glass) > 0.15f && figure.Come(WallFigure.Act.Beyond, 1f, Random.Range(9f, 13f))) return true;
                if (stage < 2 || !figure.Come(WallFigure.Act.Body, stage == 2 ? 0.8f : 1f, Random.Range(4.5f, 7f))) return false;
                OfficeAmbience.At(figure.Place + Vector3.up * 0.2f, OfficeAudio.Groan(Random.Range(0, 2)), 0.35f, 1.25f);
                return true;
            case Odd.Walls:
                return afflictions.Stir(marks != null ? marks.InSight() : null);
            case Odd.Claws:
                // 049 has no claws, and the statue doesn't move while it is watched.
                if (stage < 2 && style != SubjectMotion.Style.Prowler || marks == null || style == SubjectMotion.Style.Walker || style == SubjectMotion.Style.Statue) return false;
                var torn = marks.Tear(0.6f);
                if (torn.HasValue) OfficeAmbience.At(torn.Value, AnomalyAudio.Screech(), 0.2f, Random.Range(0.8f, 1f), 9f);
                return torn.HasValue;
            case Odd.Lean:
                // Something heavy rests against the wall over there, and it gives a little.
                if (marks == null) return false;
                var at = marks.InSight();
                if (!at.HasValue) return false;
                marks.Strike(at.Value, 0.12f);
                OfficeAmbience.At(at.Value, AnomalyAudio.Thud(20 + Random.Range(0, 3)), 0.3f, 0.75f);
                return true;
            case Odd.Footprints: return traces != null && traces.Walk();
            case Odd.Writing: return traces != null && traces.Write();
            case Odd.Door: return extraDoor != null && extraDoor.Come();
            case Odd.Window: return wrongWindow != null && wrongWindow.Come();
            default:
                // The lamps sink and come back; the statue is somewhere else when they do.
                Pulse(0.45f, 0.7f);
                return true;
        }
    }

    /// <summary>What an interference has from another one, on top of its own.</summary>
    enum Loan { None, Blood, Claws, Blows, Voices, Hands }

    /// <summary>Something small of another's: no two of the same interference are quite alike.</summary>
    void Borrow(Anomaly a)
    {
        var style = subjectMotion != null ? subjectMotion.MotionStyle : SubjectMotion.Style.Walker;
        var from = style switch
        {
            SubjectMotion.Style.Prowler => new[] { Loan.Blood, Loan.Claws, Loan.Blows, Loan.Voices },
            SubjectMotion.Style.Walker => new[] { Loan.Blood, Loan.Hands, Loan.Blows, Loan.Voices },
            SubjectMotion.Style.Statue => new[] { Loan.Blows, Loan.Hands, Loan.None },
            _ => new[] { Loan.Blood, Loan.Claws, Loan.Hands, Loan.Blows },
        };
        var was = loan;
        for (int i = 0; i < 6 && (loan == was || i == 0); i++) loan = from[Random.Range(0, from.Length)];
        if (loan == Loan.Voices) waves.Place();
    }

    void Lend(float s, int st, ref Channels c)
    {
        if (showing == Anomaly.None) return;
        // Whatever it is, something happens to the room, from the corners and from round the station. What: RoomAfflictions.
        c.walls = Mathf.Max(c.walls, 0.2f + 0.5f * s);
        if (st < 2) return;
        switch (loan)
        {
            case Loan.Blood: c.seep = Mathf.Max(c.seep, 0.15f + 0.7f * s); break;
            case Loan.Claws: c.claws = Mathf.Max(c.claws, 1f / 9f); break;
            case Loan.Blows: if (c.impactRate <= 0f) { c.impactRate = 1f / 7f; c.impact = Impact.Wall; } break;
            case Loan.Voices: c.waves = Mathf.Max(c.waves, 0.5f); c.dust = Mathf.Max(c.dust, 0.5f); c.mouths = Mathf.Max(c.mouths, st); if (c.voiceRate <= 0f) { c.voiceRate = 1f / 6f; c.voiceStyle = AnomalyAudio.VoiceStyle.Whisper; c.voiceVolume = 0.35f; } break;
            case Loan.Hands: c.blight = Mathf.Max(c.blight, 0.1f + 0.45f * s); break;
        }
    }

    static Channels Default() => new Channels
    {
        room = 1f, crt = 1f, chamber = 1f, hazeColor = new Color(0.62f, 0.68f, 0.64f), glowColor = Color.white,
        voicePitch = 1f, voiceVolume = 0.8f, clock = TerminalScreen.ClockMode.Normal,
    };

    /// <summary>Each anomaly's mix of effects at severity s (0 to 1) and stage st (1 to 3).</summary>
    void Profile(Anomaly a, float s, int st, ref Channels c)
    {
        float late = Mathf.InverseLerp(0.35f, 1f, s); // 0 through stage 1, then up to 1
        switch (a)
        {
            // ------------------------------------------------------ SCP-939
            case Anomaly.ManyVoices:
                // Voices of people it has taken, on an intercom channel nobody uses. They couple into the lights.
                c.voiceRate = Mathf.Lerp(1f / 7f, 1f / 2f, s);
                c.voiceStyle = AnomalyAudio.VoiceStyle.Mimic;
                c.voiceVolume = 0.65f + 0.35f * s;
                c.flicker = st >= 2 ? 0.1f + 0.3f * s : 0f;
                c.snow = 0.05f + 0.12f * s;
                c.shadow = st >= 3 ? 1f : 0f;
                c.bed = AnomalyAudio.Hiss();
                c.bedVolume = 0.12f + 0.15f * s;
                c.drone = st >= 3 ? 0.35f : 0f;
                c.glitch = 0.08f + 0.2f * s;
                // They can be seen: in the glass, in the dust, and in mouths that nobody is behind.
                c.waves = 0.55f + 0.45f * s;
                c.dust = 0.65f + 0.35f * s;
                c.mouths = st == 1 ? 1 : st == 2 ? 3 : 5;
                c.claws = Mathf.Lerp(1f / 10f, 1f / 4.5f, s);
                c.dark = 0.1f + 0.2f * s;
                break;
            case Anomaly.AmnesticBreath:
                // AMN-C227 in the duct: the operator's sight swims, minutes go missing (whatever becomes of the walls is worse than it is).
                c.haze = 0.15f + 0.5f * s;
                c.hazeColor = new Color(0.6f, 0.68f, 0.6f);
                c.doubled = 0.15f + 0.85f * late;
                c.dark = 0.1f + 0.35f * s;
                c.sway = 0.4f + 1.8f * s;
                c.swim = 0.25f + 0.75f * s;
                c.blood = 0.35f * late;
                c.amnesia = st >= 2 ? 0.25f + 0.5f * late : 0.08f;
                c.claws = Mathf.Lerp(1f / 12f, 1f / 5f, s);
                c.clock = st >= 2 ? TerminalScreen.ClockMode.Jumping : TerminalScreen.ClockMode.Normal;
                c.walls = 0.12f + 0.3f * s + 0.45f * late;
                c.room = 1f - 0.25f * s;
                c.voiceRate = Mathf.Lerp(1f / 9f, 1f / 4f, s);
                c.voiceStyle = AnomalyAudio.VoiceStyle.Whisper;
                c.voicePitch = 0.85f;
                c.voiceVolume = 0.5f;
                c.bed = AnomalyAudio.Hiss();
                c.bedVolume = 0.25f + 0.3f * s;
                c.drone = 0.3f * s;
                c.glitch = 0.1f * s;
                break;
            case Anomaly.PackHunt:
                // It hammers the wall and the lights fail: it hunts in the dark. Its shadow prowls the wall.
                c.impactRate = Mathf.Lerp(1f / 6f, 1f / 1.8f, s);
                c.impact = Impact.Wall;
                c.room = Mathf.Lerp(0.9f, 0.12f, s);
                c.flicker = 0.15f + 0.5f * s;
                c.shadow = st >= 2 ? 1f : 0f;
                c.tremor = 0.15f * s;
                c.bed = AnomalyAudio.Rumble();
                c.bedVolume = 0.2f + 0.4f * s;
                c.drone = st >= 3 ? 0.5f : 0f;
                c.voiceRate = st >= 3 ? 1f / 6f : 0f;
                c.voiceStyle = AnomalyAudio.VoiceStyle.Mimic;
                c.voiceVolume = 0.5f;
                c.dark = 0.25f * s;
                c.glitch = 0.1f * s;
                // It goes round the room with its claws in the wall.
                c.claws = Mathf.Lerp(1f / 6f, 1f / 2.4f, s);
                break;

            // ------------------------------------------------------ SCP-049
            case Anomaly.Diagnosis:
                // The doctor talks to the operator over the audio link, and the operator starts to feel unwell.
                c.voiceRate = Mathf.Lerp(1f / 8f, 1f / 2.8f, s);
                c.voiceStyle = AnomalyAudio.VoiceStyle.Doctor;
                c.voiceVolume = 0.7f + 0.3f * s;
                c.haze = 0.1f + 0.35f * s;
                c.hazeColor = new Color(0.78f, 0.5f, 0.45f);
                c.doubled = st >= 3 ? 0.5f : 0f;
                c.walls = 0.1f * s + 0.5f * late;
                c.dark = 0.15f + 0.3f * s;
                c.sway = st >= 2 ? 0.7f * s : 0f;
                c.blood = 0.2f + 0.8f * s;
                c.swim = 0.5f * late;
                c.bed = AnomalyAudio.Hiss();
                c.bedVolume = 0.1f + 0.1f * s;
                c.drone = st >= 3 ? 0.35f : 0f;
                c.snow = 0.04f + 0.08f * s;
                c.glitch = 0.05f + 0.15f * s;
                break;
            case Anomaly.Examination:
                // Its shadow on the wall behind the desk, nearer and larger each stage, leaning over the operator.
                c.shadow = 1f;
                c.room = 1f - 0.45f * s;
                c.flicker = 0.08f + 0.25f * s;
                c.voiceRate = Mathf.Lerp(1f / 10f, 1f / 4f, s);
                c.voiceStyle = AnomalyAudio.VoiceStyle.Doctor;
                c.voicePitch = 0.92f;
                c.voiceVolume = 0.45f + 0.35f * s;
                c.voiceBehind = st >= 2;
                c.dark = 0.1f + 0.45f * s;
                c.drone = 0.2f + 0.4f * s;
                c.glitch = 0.06f * s;
                // The operator is the patient: their heart, their sight closing in, their own hands.
                c.tunnel = 0.06f + 0.84f * s;
                c.blight = 0.12f + 0.88f * s;
                break;
            case Anomaly.TheCured:
                // Its 049-2 instances at the control room door: blows, groans, the frame giving.
                c.impactRate = Mathf.Lerp(1f / 5f, 1f / 1.2f, s);
                c.impact = Impact.Door;
                c.voiceRate = Mathf.Lerp(1f / 6f, 1f / 3f, s);
                // Seen in the halls, they moan for themselves.
                if (CuredVisit.Current != null && CuredVisit.Current.Out) c.voiceRate = 0f;
                c.voiceStyle = AnomalyAudio.VoiceStyle.Whisper;
                c.voicePitch = 0.55f;
                c.voiceVolume = 0.55f;
                c.voiceBehind = true;
                c.flicker = 0.12f + 0.4f * s;
                c.room = 1f - 0.3f * s;
                c.tremor = 0.1f * s;
                c.bed = AnomalyAudio.Rumble();
                c.bedVolume = 0.3f * s;
                c.drone = st >= 3 ? 0.4f : 0f;
                c.glitch = 0.06f * s;
                // What is out there is bleeding, and the wall round the door won't last.
                c.seep = 0.2f + 1.35f * s;
                break;

            // ------------------------------------------------------ SCP-650
            case Anomaly.LostSight:
                // The chamber's lights trip; every time they go, the statue is nearer the camera.
                c.chamberOutages = 0.25f + 0.6f * s;
                c.flicker = st >= 2 ? 0.1f + 0.25f * s : 0f;
                c.snow = 0.08f + 0.2f * s;
                c.drone = 0.25f + 0.4f * s;
                c.dark = 0.2f * s;
                c.glitch = 0.1f + 0.25f * s;
                break;
            case Anomaly.BehindYou:
                // Gone from the frame. Its shape is on the control room wall instead, nearer each time the lights blink.
                c.hideSubject = 1f;
                c.shadow = 1f;
                c.room = 1f - 0.3f * s;
                c.tear = 0.08f + 0.3f * s;
                c.drone = 0.2f + 0.5f * s;
                c.dark = 0.2f + 0.25f * s;
                c.glitch = 0.08f + 0.2f * s;
                // The dark glass of the monitor shows what is there.
                c.reflect = 1f;
                break;
            case Anomaly.RadiantBleed:
                // It gives back what it absorbed: the desk glows, the dosimeter clicks, the electronics saturate.
                c.glow = 0.4f + 2.8f * s;
                c.glowColor = director != null && director.Experiment is RadiologicalExperiment r ? r.BeamColor : new Color(0.6f, 1f, 0.6f);
                c.snow = 0.15f + 0.6f * s;
                c.haze = 0.08f + 0.2f * s;
                c.hazeColor = new Color(0.92f, 0.96f, 0.88f);
                c.walls = 0.14f + 0.6f * s;
                c.specks = 0.15f + 0.85f * s;
                c.swim = 0.35f * late;
                c.ticks = Mathf.Lerp(2f, 40f, s);
                c.bed = AnomalyAudio.Hum();
                c.bedVolume = 0.12f + 0.35f * s;
                c.corrupt = st >= 2 ? 0.1f + 0.4f * late : 0f;
                c.surge = 0.1f + 0.3f * s;
                c.tremor = 0.05f * s;
                c.glitch = 0.15f + 0.5f * s;
                break;

            // ------------------------------------------------------ SCP-106
            case Anomaly.Corrosion:
                // The walls rot through: black residue seeps out and runs down them.
                c.walls = 0.28f + 0.72f * s;
                c.bed = AnomalyAudio.Sizzle();
                c.bedVolume = 0.25f + 0.5f * s;
                c.dark = 0.1f + 0.3f * s;
                c.corrupt = st >= 3 ? 0.3f : 0f;
                c.room = 1f - 0.25f * s;
                c.flicker = st >= 2 ? 0.15f : 0f;
                c.impactRate = st >= 3 ? 1f / 4f : 0f;
                c.impact = Impact.Creak;
                c.drone = st >= 3 ? 0.4f : 0f;
                c.decay = 0.1f * s;
                c.glitch = 0.05f + 0.15f * s;
                break;
            case Anomaly.InTheWalls:
                // Gone from the chamber, moving through the structure round the control room; it climbs upside down.
                c.hideSubject = 1f;
                c.impactRate = Mathf.Lerp(1f / 6f, 1f / 1.6f, s);
                c.impact = Impact.Roaming;
                c.shadow = st >= 2 ? 1f : 0f;
                c.walls = 0.14f + 0.42f * s;
                c.room = Mathf.Lerp(0.9f, 0.3f, s);
                c.flicker = 0.2f + 0.4f * s;
                c.tremor = 0.12f * s;
                c.bed = AnomalyAudio.Rumble();
                c.bedVolume = 0.2f + 0.3f * s;
                c.drone = st >= 3 ? 0.5f : 0f;
                c.glitch = 0.08f + 0.15f * s;
                break;
            case Anomaly.PocketDimension:
                // The control room slides into its pocket dimension: the view tilts, time runs wrong, recordings rot.
                c.roll = 2f + 8f * s;
                c.sway = 0.5f + 1f * s;
                c.decay = 0.3f + 0.7f * s;
                c.tear = 0.1f + 0.4f * s;
                c.ghost = 0.2f + 0.6f * s;
                c.clock = st >= 2 ? TerminalScreen.ClockMode.Backwards : TerminalScreen.ClockMode.Jumping;
                c.haze = 0.1f + 0.3f * s;
                c.hazeColor = new Color(0.36f, 0.42f, 0.3f);
                c.doubled = 0.15f + 0.3f * s;
                c.swim = 0.3f + 0.7f * s;
                c.dark = 0.2f + 0.5f * s;
                c.room = 1f - 0.4f * s;
                c.walls = 0.12f + 0.68f * s;
                c.bed = AnomalyAudio.Rumble();
                c.bedVolume = 0.15f * s;
                c.drone = 0.3f + 0.5f * s;
                c.glitch = 0.2f + 0.4f * s;
                break;
        }
    }

    /// <summary>Fades every effect in as the interference arrives and out once it is cleared.</summary>
    static void Scale(ref Channels c, float k)
    {
        c.room = Mathf.Lerp(1f, c.room, k);
        c.crt = Mathf.Lerp(1f, c.crt, k);
        c.chamber = Mathf.Lerp(1f, c.chamber, k);
        c.flicker *= k; c.surge *= k; c.chamberOutages *= k;
        c.tremor *= k; c.roll *= k; c.sway *= k;
        c.shadow = k > 0.5f ? c.shadow : 0f;
        c.hideSubject = k > 0.5f ? c.hideSubject : 0f;
        c.walls *= k;
        c.haze *= k; c.doubled *= k; c.dark *= k; c.swim *= k; c.blood *= k; c.specks *= k;
        c.snow *= k; c.tear *= k; c.ghost *= k; c.decay *= k;
        c.corrupt *= k; c.amnesia *= k;
        c.glow *= k; c.glitch *= k;
        c.waves *= k; c.dust *= k; c.seep *= k; c.tunnel *= k; c.blight *= k; c.reflect *= k;
        if (k < 0.5f) c.mouths = 0;
        c.bedVolume *= k; c.drone *= k; c.ticks *= k;
        if (k < 0.95f) { c.voiceRate = 0f; c.impactRate = 0f; c.claws = 0f; }
        if (k < 0.5f) c.clock = TerminalScreen.ClockMode.Normal;
    }

    /// <summary>
    /// The room while an ending plays (Ending): nothing of the interference is left in it, the chamber on the monitor
    /// is empty, and its lamps are as bright as the scene wants them.
    /// </summary>
    static Channels Handed(Ending ending)
    {
        var c = Default();
        c.room = ending.RoomLight;
        c.crt = ending.ScreenLight;
        c.flicker = ending.Flicker;
        c.blight = ending.Veins;
        c.reflect = ending.Reflect;
        c.hideSubject = ending.InChamber ? 0f : 1f;
        return c;
    }

    // ---------------------------------------------------------------- channels

    void ApplyView(in Channels c, float dt)
    {
        if (operatorView == null) return;
        impulse = Mathf.MoveTowards(impulse * Mathf.Exp(-4f * dt), 0f, dt * 0.05f);
        float t = Time.time;
        float shake = c.tremor * 0.35f + impulse;
        // Slight, all of it: the view is the operator's own, and they have to be able to aim.
        var offset = new Vector3(Noise(t * 23f, 1f), Noise(t * 21f, 2f), Noise(t * 19f, 3f)) * (0.008f * shake);
        var euler = new Vector3(Noise(t * 17f, 4f), Noise(t * 15f, 5f), Noise(t * 13f, 6f)) * (0.7f * shake);
        euler += new Vector3(Noise(t * 0.35f, 7f), Noise(t * 0.3f, 8f), 0f) * (0.7f * c.sway);
        euler.z += (Mathf.Sin(t * 0.45f) + Noise(t * 0.25f, 9f) * 0.4f) * 0.5f * c.roll;
        operatorView.SetShake(offset, euler);
    }

    static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed * 13.7f) * 2f - 1f;

    void ApplyLights(in Channels c, float dt)
    {
        float t = Time.time;
        // Dropouts: a flickering tube stutters off for a moment at random.
        bool calm = GameSettings.CalmLights.On;
        if (t >= dropUntil && Random.value < c.flicker * dt * (calm ? 1f : 6f))
        {
            dropUntil = t + Random.Range(0.04f, 0.22f) * (calm ? 4f : 1f);
            dropLevel = calm ? 0.65f : Random.Range(0.02f, 0.45f);
        }
        float mult = c.room * afflictions.Light * (t < dropUntil ? dropLevel : 1f);
        if (c.surge > 0f) mult *= 1f + c.surge * Mathf.Max(0f, Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 2.1f)) * 1.5f;

        // 650 behind you: the room's lights blink, and its shape has moved when they come back.
        if (showing == Anomaly.BehindYou && c.shadow > 0f && t >= blinkAt)
        {
            blinkAt = t + Mathf.Lerp(5f, 1.6f, severity) * Random.Range(0.7f, 1.3f);
            dropUntil = t + Random.Range(0.12f, 0.22f);
            dropLevel = 0f;
            shadowSpot = RandomWallSpot();
            shadowGrowth = Mathf.Min(1f, shadowGrowth + 0.2f);
            PoseShadow();
            mirror.Blackout(Mathf.Lerp(0.5f, 0.95f, severity));
            impactSource.transform.position = BehindOperator();
            impactSource.PlayOneShot(AnomalyAudio.Static(), 0.12f);
        }
        if (t < flashUntil) mult = calm ? Mathf.Min(flashLevel, 1.3f) : flashLevel;
        // For eyes that can't bear it they sink and rise, and never snap.
        mult = calmed = calm ? Mathf.MoveTowards(calmed, mult, dt * 1.6f) : mult;

        // The emergency lamp behind the seat comes on as the shadow shows, and the room lights sink
        // under it so the shape stands out; it drops out with them.
        shadowFade = Mathf.MoveTowards(shadowFade, shadowShown ? 1f : 0f, dt * (shadowShown ? 1.2f : 2.5f));
        if (shadowLight != null)
        {
            shadowLight.enabled = shadowFade > 0.001f;
            shadowLight.intensity = shadowLightLevel * shadowFade * (t < dropUntil ? dropLevel : 1f) * (t < flashUntil ? 0.2f : 1f);
            if (t >= flashUntil) mult *= 1f - 0.6f * shadowFade;
        }
        foreach (var d in room) d.Apply(mult);
        office.RoomIs(mult, presence > 0.01f || director != null && director.Lost || Ending.Current != null);
        if (glowDimmer != null) glowDimmer.Apply(Mathf.Max(c.crt, Mathf.Min(1f, mult)) * (t < dropUntil ? 0.85f : 1f));
        if (fixtures != null)
            for (int i = 0; i < fixtures.Length; i++)
            {
                if (fixtures[i] == null) continue;
                fixtures[i].GetPropertyBlock(block);
                block.SetColor(EmissionId, fixtureEmission[i] * Mathf.Clamp(mult, 0f, 2f));
                fixtures[i].SetPropertyBlock(block);
            }

        // 650 lost sight: the chamber's lights trip, and between outages it has come closer.
        float chamberMult = c.chamber;
        if (c.chamberOutages > 0f)
        {
            if (!chamberOut && t >= nextChamberOut)
            {
                chamberOut = true;
                chamberOutUntil = t + Random.Range(0.35f, 0.9f) * (0.6f + severity);
                if (stage >= 2 || severity > 0.25f) subjectMotion?.JumpCloser();
                Burn();
                voice.PlayOneShot(AnomalyAudio.Static(), 0.25f);
            }
            else if (chamberOut && t >= chamberOutUntil)
            {
                chamberOut = false;
                nextChamberOut = t + Mathf.Lerp(5f, 1.4f, c.chamberOutages) * Random.Range(0.7f, 1.3f);
            }
        }
        else chamberOut = false;
        if (chamberOut) chamberMult *= 0.03f;
        if (t < flashUntil && flashLevel > 1f) chamberMult *= 1.8f;
        foreach (var d in chamber) d.Apply(chamberMult);

        // Re-emitted radiation: the desk lit in the beam's colour, pulsing.
        if (radiance != null)
        {
            radiance.enabled = c.glow > 0.01f;
            radiance.color = c.glowColor;
            radiance.intensity = c.glow * (0.75f + 0.25f * Mathf.Sin(t * 9f) + 0.15f * Noise(t * 6f, 11f));
        }
    }

    // ---------------------------------------------------------------- shadow

    void ApplyShadow(in Channels c, float dt)
    {
        if (shadowCaster == null || casterRenderers == null) return;
        bool show = c.shadow > 0f;
        if (show != shadowShown)
        {
            shadowShown = show;
            foreach (var r in casterRenderers) r.enabled = show;
            if (show)
            {
                shadowSpot = RandomWallSpot();
                PoseShadow();
            }
        }
        if (!show) return;

        float s = severity;
        var style = subjectMotion != null ? subjectMotion.MotionStyle : SubjectMotion.Style.Walker;
        float midY = (wallArea.z + wallArea.w) * 0.5f;
        switch (showing)
        {
            case Anomaly.Examination:
            {
                // Standing at the wall, facing the desk; nearer the light (larger, leaning over) as it escalates.
                float grow = Mathf.SmoothStep(0f, 1f, s);
                float sway = Mathf.Sin(Time.time * 0.8f) * 2f;
                Place(new Vector2(Mathf.Lerp(wallArea.x + 0.45f, wallArea.y, grow * 0.5f), midY + 0.15f), Mathf.Lerp(1.2f, 2.1f, grow),
                    Mathf.Lerp(1.25f, 2.5f, grow), office.WallAlong, false, Mathf.Lerp(4f, 24f, grow) + sway);
                break;
            }
            case Anomaly.BehindYou:
            {
                // Frozen, moved only while the lights are out, bigger (closer) each time.
                float grow = Mathf.Max(shadowGrowth, s);
                Place(shadowSpot, Mathf.Lerp(0.9f, 1.9f, grow), Mathf.Lerp(1.2f, 2.4f, grow), office.WallOut, false, 0f);
                break;
            }
            case Anomaly.InTheWalls:
            {
                // Hanging upside down from the top of the wall, crawling.
                Crawl(dt, 0.12f);
                float h = Mathf.Lerp(1.0f, 1.7f, s);
                float m = Mathf.Lerp(1.3f, 2f, s);
                float bob = Mathf.Sin(Time.time * 3.1f) * 0.03f;
                Place(new Vector2(shadowX, wallArea.w - h * 0.5f + bob), h, m, office.WallAlong * shadowDir, true, 0f);
                break;
            }
            default:
            {
                // A prowl along the wall, back and forth, its gait animated. A long body (939) is
                // kept small enough to pass whole across the strip of wall it is thrown on.
                bool prowler = style == SubjectMotion.Style.Prowler;
                Crawl(dt, prowler ? 0.28f : 0.18f);
                float h = prowler ? Mathf.Min(Mathf.Lerp(0.9f, 1.2f, s), (wallArea.y - wallArea.x) * 0.42f) : Mathf.Lerp(0.85f, 1.5f, s);
                float m = prowler ? Mathf.Lerp(1.2f, 1.6f, s) : Mathf.Lerp(1.3f, 2.1f, s);
                Place(new Vector2(shadowX, wallArea.z + 0.1f + h * 0.5f), h, m, office.WallAlong * shadowDir, false, 0f);
                break;
            }
        }
    }

    /// <summary>
    /// What the shadow is doing: 049 bends over the desk to examine it, 106 creeps along the inside of
    /// the wall, 650 stands in another of its poses, and the rest walk.
    /// </summary>
    void PoseShadow()
    {
        if (shadowCaster.TryGetComponent<EndingBeast>(out var beast)) { beast.Act("Stalk", 0f, 0f, 0.8f); beast.Bristle = 1f; return; }
        if (casterAnimator == null) return;
        var style = subjectMotion != null ? subjectMotion.MotionStyle : SubjectMotion.Style.Walker;
        if (style == SubjectMotion.Style.Statue)
        {
            casterAnimator.speed = 0f;
            casterAnimator.Play(ShadowPoses[Random.Range(0, ShadowPoses.Length)], 0, 0f);
            return;
        }
        string state = showing switch
        {
            Anomaly.Examination => "Beckon",
            Anomaly.InTheWalls => "Creep",
            Anomaly.Corrosion => "Drag",
            _ => "Walking",
        };
        casterAnimator.speed = showing == Anomaly.Examination ? 0.45f : 0.8f;
        casterAnimator.CrossFadeInFixedTime(state, 0.1f);
    }

    static readonly string[] ShadowPoses = { "Pose01", "Pose02", "Pose03", "Pose06", "Pose07", "Pose08", "Pose13" };

    void Crawl(float dt, float speed)
    {
        shadowX += shadowDir * speed * dt;
        if (shadowX > wallArea.y - 0.1f) shadowDir = -1f;
        if (shadowX < wallArea.x + 0.25f) shadowDir = 1f;
    }

    Vector2 RandomWallSpot() => new Vector2(Random.Range(wallArea.x + 0.3f, wallArea.y - 0.1f), Random.Range(wallArea.z + 0.6f, wallArea.w - 0.5f));

    /// <summary>
    /// Puts the caster between the shadow light and the wall so its shadow lands centred on a wall
    /// point, a given height on the wall, magnified m times (1 at the wall; larger is nearer the light,
    /// softer and bigger), facing along the wall or out of it, upright or hanging upside down.
    /// </summary>
    void Place(Vector2 wallPoint, float shadowHeight, float m, Vector3 face, bool upsideDown, float lean)
    {
        var light = shadowLight != null ? shadowLight.transform.position
            : roomLights != null && roomLights.Length > 0 && roomLights[0] != null ? roomLights[0].transform.position : new Vector3(0f, 2.2f, -0.2f);
        var w = OnWall(wallPoint.x, wallPoint.y);
        var centre = light + (w - light) / Mathf.Max(1.05f, m);
        float scale = shadowHeight / (casterHeight * m);
        float yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg + casterYawOffset;
        var leanAxis = Quaternion.Euler(0f, -casterYawOffset, 0f) * Vector3.right;
        var rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(lean, leanAxis) * casterTilt;
        if (upsideDown) rotation = Quaternion.AngleAxis(180f, face) * rotation;
        shadowCaster.rotation = rotation;
        shadowCaster.localScale = casterScale * scale;
        shadowCaster.position += centre - shadowCaster.TransformPoint(casterCentre);
    }

    // ---------------------------------------------------------------- surfaces

    void ApplySurfaces(in Channels c)
    {
        if (roomMelt != null)
        {
            // Lost, whatever had the walls is gone from them in a moment: what is left to happen is the ending's.
            afflictions.Drive(c.walls, director != null && director.Lost, c.walls > 0f && c.glow > 0f ? c.glowColor : (Color?)null);
        }
        if (hazeMat != null)
        {
            bool on = c.haze + c.doubled + c.dark + c.black + c.swim + c.blood + c.specks + c.tunnel > 0.002f;
            sight.Troubled = on;
            if (on)
            {
                hazeMat.SetFloat(HazeId, c.haze);
                hazeMat.SetColor(HazeColorId, c.hazeColor);
                hazeMat.SetFloat(DoubleId, c.doubled);
                hazeMat.SetFloat(DarkId, c.dark);
                hazeMat.SetFloat(BlackId, c.black);
                hazeMat.SetFloat(SwimId, c.swim);
                hazeMat.SetFloat(BloodId, c.blood);
                // While they look at their hands, those are clear.
                hazeMat.SetFloat(TunnelId, c.tunnel * (hands != null ? 1f - 0.6f * hands.LookedAt : 1f));
                hazeMat.SetFloat(BeatId, beat);
                hazeMat.SetFloat(SpecksId, c.specks);
                hazeMat.SetColor(SpeckColorId, Color.Lerp(c.glowColor, Color.white, 0.45f));
            }
        }
        if (feedMat != null)
        {
            float black = chamberOut ? 0.6f : 0f;
            feedMat.SetFloat(SnowId, c.snow);
            feedMat.SetFloat(TearId, c.tear);
            feedMat.SetFloat(GhostId, c.ghost);
            feedMat.SetFloat(DecayId, c.decay);
            feedMat.SetFloat(BlackId, black);
            feedMat.SetColor(ColorId, Color.white * (Time.time < feedFlash ? 4f : 1f));
        }
    }

    void ApplySubject(in Channels c)
    {
        bool hide = c.hideSubject > 0f || Away;
        if (hide == subjectHidden || subjectRenderers == null) return;
        subjectHidden = hide;
        foreach (var r in subjectRenderers) if (r != null) r.enabled = !hide;
    }

    // ---------------------------------------------------------------- sound

    void ApplySound(in Channels c, float dt)
    {
        float t = Time.time;
        if (c.voiceRate > 0f && t >= nextVoice)
        {
            nextVoice = t + 1f / c.voiceRate * Random.Range(0.7f, 1.3f);
            voice.transform.position = c.voiceBehind ? BehindOperator() + Vector3.up * 0.3f : IntercomPoint();
            voice.pitch = c.voicePitch * Random.Range(0.95f, 1.05f);
            voice.PlayOneShot(AnomalyAudio.Voice(voiceSeed++ % 7, c.voiceStyle), c.voiceVolume);
            waves.Said();
            // The voice couples into the lights.
            if (stage >= 2 && c.voiceStyle != AnomalyAudio.VoiceStyle.Whisper) Pulse(0.35f, 0.25f);
        }
        if (c.impactRate > 0f && t >= nextImpact)
        {
            nextImpact = t + 1f / c.impactRate * Random.Range(0.6f, 1.4f);
            Hit(c.impact);
        }
        if (c.ticks > 0f)
        {
            tickCharge += c.ticks * dt;
            if (tickCharge >= 1f && Random.value < 0.6f)
            {
                tickCharge = 0f;
                ticker.pitch = Random.Range(0.85f, 1.2f);
                ticker.PlayOneShot(AnomalyAudio.Tick(), 0.45f);
            }
        }
        Loop(bed, c.bed, c.bedVolume, dt);
        Loop(drone, drone.clip, c.drone * 0.6f, dt);
    }

    static void Loop(AudioSource source, AudioClip clip, float volume, float dt)
    {
        if (clip != null && source.clip != clip)
        {
            if (source.volume > 0.02f) { source.volume = Mathf.MoveTowards(source.volume, 0f, dt * 1.5f); return; }
            source.clip = clip;
        }
        source.volume = Mathf.MoveTowards(source.volume, volume, dt * 0.6f);
        if (source.volume > 0.001f && source.clip != null && !source.isPlaying) source.Play();
        else if (source.volume <= 0.001f && source.isPlaying) source.Stop();
    }

    /// <summary>A blow that somebody in the halls was seen to strike (CuredVisit) reaches the room.</summary>
    public void Struck(Vector3 at, float strength, bool door)
    {
        foreach (var pane in office.Panes) pane.Rattle(0.5f * strength);
        impactSource.transform.position = at;
        impactSource.pitch = Random.Range(0.85f, 1.1f);
        impactSource.PlayOneShot(door ? AnomalyAudio.Bang(impactSeed++ % 4) : AnomalyAudio.Thud(impactSeed++ % 5), Mathf.Clamp01((door ? 0.55f : 0.35f) + 0.45f * severity));
        impulse = Mathf.Max(impulse, strength * (door ? 1f : 0.8f));
        Pulse(Random.Range(0.05f, 0.4f), 0.12f + 0.1f * severity);
        Shed(at, strength);
        if (door && marks != null) marks.Batter(at, strength);
    }

    void Hit(Impact kind)
    {
        if (kind == Impact.Door && CuredVisit.Current != null && CuredVisit.Current.Blow(0.45f + 0.55f * severity)) return;
        var view = operatorView != null ? operatorView.transform.position : new Vector3(0f, 1.4f, -0.4f);
        Vector3 at;
        AudioClip clip;
        float strength = 0.45f + 0.55f * severity;
        switch (kind)
        {
            case Impact.Door:
                // On whichever door it is at: the shutter jumps if it is down.
                if (office.Doors.Length > 0)
                {
                    var door = office.Doors[impactSeed % office.Doors.Length];
                    at = door.Threshold + Vector3.up * 1.2f;
                    door.Strike(strength);
                }
                else at = BehindOperator();
                clip = AnomalyAudio.Bang(impactSeed++ % 4);
                if (marks != null) marks.Batter(at, strength);
                break;
            case Impact.Roaming:
                // Under the floor, inside the walls, above the ceiling.
                at = (impactSeed++ % 4) switch
                {
                    0 => view + new Vector3(Random.Range(-0.6f, 0.6f), -1.4f, 0.6f),
                    1 => view + new Vector3(Random.Range(-1f, 1f), 1.2f, Random.Range(-1f, 1f)),
                    _ => Strike(),
                };
                clip = AnomalyAudio.Thud(impactSeed % 5);
                break;
            case Impact.Creak:
                at = Strike();
                clip = AnomalyAudio.Thud(20 + impactSeed++ % 3);
                strength *= 0.5f;
                break;
            default:
                at = Strike();
                clip = AnomalyAudio.Thud(impactSeed++ % 5);
                if (kind != Impact.Wall || marks == null) break;
                var pane = stage >= 2 && Random.value < 0.4f ? PaneInSight(out var on) : PaneInSight(out on, false);
                if (pane != null)
                {
                    // Against the window this time.
                    at = on;
                    pane.Star(at, strength);
                    clip = SoundBank.Any("GlassBlow") ?? clip;
                }
                else
                {
                    if (Random.value < 0.65f) at = marks.InSight() ?? at;
                    marks.Strike(at, strength);
                }
                break;
        }
        foreach (var pane in office.Panes) pane.Rattle(0.5f * strength);
        impactSource.transform.position = at;
        impactSource.pitch = Random.Range(0.85f, 1.1f);
        impactSource.PlayOneShot(clip, Mathf.Clamp01(0.55f + 0.45f * severity));
        impulse = Mathf.Max(impulse, strength);
        Pulse(Random.Range(0.05f, 0.4f), 0.12f + 0.1f * severity);
        if (kind != Impact.Creak) Shed(at, strength);
    }

    /// <summary>
    /// What a blow shakes loose: grit and slow veils of dust off the ceiling, and a cloud of it from
    /// where it struck. The veils are the dust's child (soft, lit by whatever lamps still burn).
    /// </summary>
    void Shed(Vector3 at, float strength)
    {
        if (dust == null) return;
        dust.Emit(Mathf.RoundToInt(16 + 44 * severity));
        if (veils == null) veils = dust.transform.childCount > 0 ? dust.transform.GetChild(0).GetComponent<ParticleSystem>() : null;
        if (veils == null) return;
        veils.Emit(Mathf.RoundToInt(3 + 6 * strength));
        var view = operatorView != null ? operatorView.transform.position : at + Vector3.back;
        var way = view - at; way.y = 0f;
        if (way.sqrMagnitude < 0.5f) return; // under the feet or right behind: it would only fill the view
        way.Normalize();
        var puff = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = Mathf.RoundToInt(5 + 9 * strength); i > 0; i--)
        {
            var side = Random.insideUnitSphere;
            puff.position = at + way * 0.12f + new Vector3(side.x * 0.45f, side.y * 0.6f, side.z * 0.45f);
            puff.velocity = way * Random.Range(0.2f, 1.1f) * strength + side * 0.35f;
            puff.startSize = Random.Range(0.18f, 0.5f);
            puff.startLifetime = Random.Range(1.2f, 2.8f);
            veils.Emit(puff, 1);
        }
    }

    // ---------------------------------------------------------------- sights

    /// <summary>What some of them have that the others don't: see the class's own summary.</summary>
    void ApplySights(in Channels c, bool holding, float dt)
    {
        float t = Time.time;
        waves.Amount = c.waves;
        waves.Speaking = c.mouths;
        mirror.Amount = Mathf.Max(c.reflect, HallStalker.InRoom.HasValue ? 0.6f : 0f);

        if (traces != null) traces.Holding = holding;
        if (extraDoor != null) extraDoor.Holding = holding;
        if (wrongWindow != null) wrongWindow.Holding = holding;
        if (marks != null)
        {
            if (marks.Holding && !holding) foreach (var pane in office.Panes) pane.Mend();
            marks.Holding = holding;
            marks.Seep = c.seep;
            marks.Dust = c.dust;
            if (c.claws > 0f && t >= nextClaws)
            {
                nextClaws = t + 1f / c.claws * Random.Range(0.6f, 1.4f);
                // Along the wall, or down a window on the way past.
                var pane = Random.value < 0.35f ? PaneInSight(out var on) : PaneInSight(out on, false);
                Vector3? at = on;
                if (pane != null) pane.Score(on);
                else at = marks.Tear(severity);
                if (at.HasValue) OfficeAmbience.At(at.Value, AnomalyAudio.Screech(), 0.3f + 0.25f * severity, Random.Range(1.15f, 1.5f), 11f);
            }
        }

        // The heart, faster as it goes on: seen in their sight and in their veins.
        beat = 0f;
        if (c.tunnel > 0.01f)
        {
            float before = heart;
            heart = (heart + dt * Mathf.Lerp(68f, 142f, severity) / 60f) % 1f;
            if (heart < before) OfficeAmbience.At(operatorView != null ? operatorView.transform.position : transform.position, OfficeAudio.Heartbeat(), 0.35f + 0.5f * severity);
            beat = Mathf.Exp(-heart * 8f) + (heart > 0.24f ? 0.6f * Mathf.Exp(-(heart - 0.24f) * 9f) : 0f);
            beat = Mathf.Clamp01(beat);
        }
        Shader.SetGlobalVector(BlightId, new Vector4(c.blight, beat, 0f, 0f));
        float shaking = Ending.Current != null ? Ending.Current.Shaking : c.blight;
        if (hands == null && shaking > 0f) hands = FindFirstObjectByType<OperatorHands>();
        if (hands != null) hands.Tremble = shaking;
        // With the power gone the monitor is dark glass.
        if (Ending.Current != null && mirror != null)
        {
            mirror.Stood = Ending.Current.Stood;
            if (Ending.Current.ScreenOut) mirror.Blackout(0.1f);
        }
    }

    /// <summary>The lights have gone with the statue in front of them: the flash has left it on the wall, somewhere it isn't, larger each time.</summary>
    void Burn()
    {
        feedFlash = Time.time + 0.08f;
        OfficeAmbience.At(IntercomPoint() + Vector3.right * 0.75f, OfficeAudio.LampPop(), 0.35f);
        if (figure.Come(WallFigure.Act.Print, 0.95f, 5.5f, stage switch { 1 => 0.75f, 2 => 1f, _ => 1.3f }))
            OfficeAmbience.At(figure.Place, AnomalyAudio.Sizzle(), 0.22f, 1.3f);
    }

    /// <summary>A window the operator has in view, and a place on it: none if it isn't wanted.</summary>
    OfficeGlass PaneInSight(out Vector3 at, bool wanted = true)
    {
        at = Vector3.zero;
        if (!wanted || operatorView == null) return null;
        var eye = operatorView.transform;
        OfficeGlass best = null;
        float most = 0.35f;
        foreach (var pane in office.Panes)
            for (int k = 0; k < 4; k++)
            {
                var p = pane.Centre + pane.Along * (Random.Range(-0.38f, 0.38f) * pane.Size.x) + Vector3.up * (Random.Range(-0.2f, 0.3f) * pane.Size.y);
                float ahead = Vector3.Dot((p - eye.position).normalized, eye.forward) + Random.value * 0.25f;
                if (ahead <= most || !HallStalker.Clear(eye.position, p + pane.Inward * 0.1f)) continue;
                most = ahead; best = pane; at = p;
            }
        return best;
    }

    /// <summary>The lights stutter once: down to a level for a moment.</summary>
    void Pulse(float level, float seconds)
    {
        dropLevel = Mathf.Min(level, Time.time < dropUntil ? dropLevel : 1f);
        dropUntil = Mathf.Max(dropUntil, Time.time + seconds);
    }

    Vector3 IntercomPoint()
    {
        var view = operatorView != null ? operatorView.HomePosition : new Vector3(0f, 1.4f, -0.4f);
        return new Vector3(view.x - 0.75f, view.y - 0.25f, view.z + 1.1f);
    }

    Vector3 BehindOperator()
    {
        return (operatorView != null ? operatorView.Behind : office.Behind) + Vector3.up * 1.2f;
    }
}
