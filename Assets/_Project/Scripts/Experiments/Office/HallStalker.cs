using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The subject, out in the halls. The camera may still show it in its chamber; it is at the window
/// all the same. Between interferences it pays visits: it is seen far off by the experiment room,
/// then where the halls cross, then at the glass, then in a doorway, each nearer than the last, and
/// then it is in the room. Some visits only go past. Each keeps its own manner (its file, CLAUDE.md):
///   SCP-939 runs in the dark, rears up at the glass, fogs it with its breath and scores it on the way
///           out. A shutter keeps it out.
///   SCP-049 walks up, stands and looks, knocks. It doesn't mind being seen, but it will
///           not force a door: a shutter turns it away.
///   SCP-650 never moves while it is looked straight at (at the edge of the eye it does, as the lamps
///           drop). Watching it holds it for a while, a shutter keeps it out; it ends up standing
///           behind the chair.
///   SCP-106 hangs from the ceiling and rots the frame. A shutter doesn't stop it.
/// The flashlight held on any of them takes it apart (BeamBurn), 939 and 106 the soonest, and calms the subject a little.
/// 650 and 106 leave their chamber to do it, so the camera shows it empty.
/// If it gets in, the lights go, one frame of it fills the screen, and the subject is that much
/// nearer to an interference. While an interference lasts, it stands where that interference puts it.
/// </summary>
public partial class HallStalker : MonoBehaviour
{
    [Tooltip("Seconds of being stared at that 650 can be held for.")]
    [SerializeField] float stareLimit = 16f;
    [SerializeField] ExperimentController experiment;
    [SerializeField] Office office;
    [SerializeField] OperatorInteraction view;
    [SerializeField] OperatorFlashlight flashlight;
    [SerializeField] ControlRoomAnomalyFx fx;

    [Header("Visits")]
    [Tooltip("Seconds of a run before the first one, and between them at rest: agitation, darkness and a running experiment shorten it.")]
    [SerializeField] float grace = 22f;
    [SerializeField] Vector2 between = new Vector2(34f, 58f);
    [Tooltip("Seconds it stays far off, where the halls cross, at the glass and in a doorway.")]
    [SerializeField] Vector4 stays = new Vector4(6f, 6f, 7.5f, 6f);
    [Tooltip("Seconds of light in its face before there is nothing left of it: a third more for those that light hurts, about twice for the others.")]
    [SerializeField] float burn = 0.75f;
    [Tooltip("How much nearer an interference it brings the subject to get into the room.")]
    [SerializeField] float provocation = 0.35f;

    enum State { Waiting, Visiting, Passing, Inside, Directed }

    const uint FaceLayer = 1u << 6;
    StaringFigure figure;
    BeamBurn undone;
    Light faceLight;
    SubjectMotion motion;
    Camera eye;
    ContainmentInterference director;
    State state;
    float wait, timer, seenFor, unseenFor, lit, blows, nextTouch, nextMove, stepLeft, walkSpeed;
    Office.Route route;
    int lastRoute = -1, at;
    Office.Spot spot;
    bool walking, seen, stung, hanging, prints;
    Vector3 position, goal, facing = Vector3.forward;
    string walkState;
    int stage, stepSeed;
    float nearer;
    // A lamp held out while it moves under it.
    HallLamp darkened;
    float darkUntil;
    float lift;
    float staredFor;
    bool staring;
    float jumpAt = -1f;
    Office.Spot jumpTo;
    bool leaveAfterJump;

    /// <summary>It is out in the halls, or in the room.</summary>
    public bool Out => figure != null && figure.Visible;
    /// <summary>How near it is, 0 out of sight to 1 behind the chair.</summary>
    public float Nearness { get; private set; }
    /// <summary>It can be heard breathing (650 can't).</summary>
    public bool Breathes => Out && Style != SubjectMotion.Style.Statue;
    public Vector3 HeadPoint => figure != null ? figure.HeadPoint() : transform.position;
    /// <summary>It has left the chamber to be here: the camera shows the chamber empty.</summary>
    public bool Away => Out && LeavesChamber && spot != null && spot.place != Office.Place.Far;
    public Office.Spot Spot => Out ? spot : null;

    static HallStalker current;
    /// <summary>Where it stands when it is in the control room itself: the operator goes round it.</summary>
    public static Vector3? InRoom => current != null && current.Out && !current.hanging && current.spot != null && current.spot.place == Office.Place.Behind ? current.position : (Vector3?)null;
    public bool Seen => seen;

    SubjectMotion.Style Style => figure != null ? figure.Style : SubjectMotion.Style.Walker;
    bool LeavesChamber => Style == SubjectMotion.Style.Statue || Style == SubjectMotion.Style.Phaser;
    /// <summary>
    /// 650 can't move while it is watched, and is only watched when it is looked straight at. No one can
    /// keep that up for ever: in the end the lamp over it fails for a moment, and that is enough.
    /// </summary>
    bool Held => Style == SubjectMotion.Style.Statue && staring && staredFor < stareLimit;
    bool FearsLight => Style == SubjectMotion.Style.Prowler || Style == SubjectMotion.Style.Phaser;
    float BurnFor => burn * (FearsLight ? 1.35f : 2.2f);
    bool Burnt => Out && lit >= BurnFor;
    int StepKind => Style == SubjectMotion.Style.Prowler ? 1 : Style == SubjectMotion.Style.Phaser ? 2 : 0;

    public void Configure(ExperimentController e, Office o, OperatorInteraction v, OperatorFlashlight torch, ControlRoomAnomalyFx effects)
    {
        experiment = e; office = o; view = v; flashlight = torch; fx = effects;
    }

    void Start()
    {
        current = this;
        eye = view != null ? view.GetComponent<Camera>() : null;
        director = experiment != null ? experiment.Interference : null;
        if (experiment == null || experiment.Subject == null || office == null || office.Routes.Length == 0) { enabled = false; return; }
        motion = experiment.Subject.GetComponent<SubjectMotion>();
        // Lit by the halls' lamps and by whatever the operator points at it.
        figure = StaringFigure.Copy(experiment.Subject, transform, 0, 3u | FaceLayer);
        figure.Glints = true;
        figure.Walks();
        if (figure.Beast != null) figure.Beast.Stepped += (at, hand) => Tread(at, hand ? 0.5f : 0.24f, hand);
        RoomMelt.Spare(figure.Root);
        undone = BeamBurn.Of(figure.Root.gameObject, figure.Beast != null ? 2.3f : figure.Height);
        faceLight = new GameObject("FaceLight").AddComponent<Light>();
        faceLight.transform.SetParent(transform, false);
        faceLight.type = LightType.Spot;
        faceLight.spotAngle = 74f;
        faceLight.innerSpotAngle = 12f;
        faceLight.range = 3.2f;
        faceLight.shadows = LightShadows.None;
        faceLight.color = new Color(0.72f, 1f, 0.8f);
        faceLight.renderingLayerMask = (int)FaceLayer;
        faceLight.GetUniversalAdditionalLightData().renderingLayers = FaceLayer;
        faceLight.enabled = false;
        wait = grace;
        if (director != null)
        {
            director.Ended += OnEnded;
            director.StageChanged += OnStage;
            director.CountermeasureFired += OnCountermeasure;
        }
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (director == null) return;
        director.Ended -= OnEnded;
        director.StageChanged -= OnStage;
        director.CountermeasureFired -= OnCountermeasure;
    }

    bool Reflected => director != null && director.Active == Anomaly.BehindYou;

    /// <summary>
    /// The monitor's glow on whatever has come up close: from below, on its face alone (a rendering
    /// layer of its own), so it is a face at the glass and not only a shape. Behind the chair it has none,
    /// unless it is there to be seen in the monitor's glass.
    /// </summary>
    void Underlight()
    {
        float want = !Out || walking || jumpAt > 0f || spot == null ? 0f : spot.place switch { Office.Place.Glass => 2.6f, Office.Place.Door => 1.1f, Office.Place.Hall => 0.5f, _ => Reflected ? 1.3f : 0f };
        if (spot != null && spot.lamp >= 0) want *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(office.Lamps[spot.lamp].Level));
        faceLight.intensity = want == 0f ? 0f : Mathf.MoveTowards(faceLight.intensity, want, Time.deltaTime * 4f);
        faceLight.enabled = faceLight.intensity > 0.01f;
        if (!faceLight.enabled) return;
        var head = figure.HeadPoint();
        var from = head + Flat(eye.transform.position - head) * 0.75f + Vector3.down * 0.62f;
        faceLight.transform.SetPositionAndRotation(from, Quaternion.LookRotation(head - from));
    }

    // ---------------------------------------------------------------- running

    void Update()
    {
        float dt = Time.deltaTime, t = Time.time;
        if (darkened != null && t >= darkUntil) { darkened.Dim = 1f; darkened = null; }
        bool lost = director != null && director.Lost;
        if (lost || RunOver) { if (Out) Vanish(); Settle(0f, dt); return; }
        float others = CuredVisit.Current != null ? CuredVisit.Current.Nearness : 0f;

        if (jumpAt > 0f && t >= jumpAt) Jump();
        Look(dt);

        if (director != null && director.Active != Anomaly.None)
        {
            if (state != State.Directed) { state = State.Directed; walking = false; nextMove = 0f; stage = director.Stage; }
            Direct(director.Active, director.Stage, director.Severity, dt);
        }
        else
        {
            if (state == State.Directed) { state = State.Waiting; wait = Random.Range(between.x, between.y); if (Out) Leave(); }
            switch (state)
            {
                case State.Waiting: Wait(dt); break;
                case State.Visiting: Visit(dt); break;
                case State.Passing: Pass(dt); break;
                case State.Inside: Inside(dt); break;
            }
            Weather(Anomaly.None, 0f, dt);
        }
        Touch();
        Settle(Mathf.Max(others, !Out || spot == null ? 0f : spot.place switch
        {
            Office.Place.Far => 0.12f, Office.Place.Hall => 0.34f, Office.Place.Glass => 0.72f, Office.Place.Door => 0.88f, _ => 1f,
        }), dt);
        if (flashlight != null) flashlight.Trouble = (Out || others > 0f) && Nearness > 0.5f ? 0.45f : 0f;
        if (fx != null) fx.Away = Away;
    }

    bool RunOver => run != null && run.Over;
    RunController run;
    void OnEnable() => run = FindFirstObjectByType<RunController>();

    void Settle(float near, float dt) => Nearness = Mathf.MoveTowards(Nearness, near, dt * 0.8f);

    /// <summary>Whether the operator is looking at it now, with light enough to see it by, and whether the flashlight is on it.</summary>
    void Look(float dt)
    {
        seen = false;
        bool inBeam = false;
        // It stands right in the shutter's place while it beats on it: there is steel between.
        bool behind = Out && spot != null && spot.place == Office.Place.Door && spot.door >= 0 && spot.door < office.Doors.Length && office.Doors[spot.door].Shut && Style != SubjectMotion.Style.Phaser;
        if (Out && !behind && eye != null)
        {
            // Its head, either shoulder or its chest: neither a mullion in front of its face nor the monitor hides all of it.
            Vector3 head = figure.HeadPoint(), chest = figure.ChestPoint(), side = eye.transform.right * 0.2f, from = eye.transform.position;
            parts[0] = head;
            parts[1] = head + side;
            parts[2] = head - side;
            parts[3] = head + Vector3.up * 0.12f;
            parts[4] = chest;
            bool inSight = false;
            foreach (var part in parts)
            {
                var p = eye.WorldToViewportPoint(part);
                if (p.z <= 0f || p.x < -0.02f || p.x > 1.02f || p.y < -0.05f || p.y > 1.05f || !Clear(from, part)) continue;
                inSight = true;
                if (flashlight == null) break;
                flashlight.Meets(part);
                if (!flashlight.Lights(part, HeadSize)) continue;
                inBeam = true;
                // It burns from where the light first fell on it.
                if (lit <= 0f) burnsAt = part - head;
                break;
            }
            if (inSight)
            {
                bool light = inBeam || spot == null || spot.place == Office.Place.Behind || spot.lamp < 0 || office.Lamps[spot.lamp].Level > 0.12f;
                seen = light;
            }
        }
        // Watched is more than in view: the windows are always at the edge of the eye from the desk.
        staring = seen && Vector3.Angle(eye.transform.forward, figure.HeadPoint() - eye.transform.position) < 27f;
        // It adds up over one place, however often the operator blinks.
        if (staring) staredFor += dt;
        seenFor = seen ? seenFor + dt : 0f;
        unseenFor = seen ? 0f : unseenFor + dt;
        // Held on it, the light takes it apart; taken off too soon, it closes up again.
        lit = inBeam ? lit + dt * flashlight.Level : Mathf.Max(0f, lit - dt * 0.6f);
        if (Out) undone.Set(lit / BurnFor, figure.HeadPoint() + burnsAt, flashlight != null ? flashlight.Beam.transform.forward : Vector3.forward);
        // The first time it is seen close to, the operator's heart is heard. Nothing louder: a run has no jumpscares.
        if (seen && !stung && spot != null && spot.place >= Office.Place.Hall)
        {
            stung = true;
            bool close = spot.place >= Office.Place.Glass;
            OfficeAmbience.At(eye.transform.position, OfficeAudio.Heartbeat(), close ? 0.55f : 0.3f);
        }
    }

    /// <summary>From the middle of a head to its rim, for the flashlight (metres).</summary>
    internal const float HeadSize = 0.13f;
    readonly Vector3[] parts = new Vector3[5];
    Vector3 burnsAt;
    static readonly RaycastHit[] between5 = new RaycastHit[24];

    internal static bool Clear(Vector3 from, Vector3 to)
    {
        var d = to - from;
        int n = Physics.RaycastNonAlloc(from, d.normalized, between5, d.magnitude - 0.15f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (between5[i].distance > 0.25f) return false;
        return true;
    }

    // ---------------------------------------------------------------- visits

    void Wait(float dt)
    {
        if (Out || TrainingRun.On) return;
        float haste = (experiment.IsRunning ? 1f : 0.35f) * (0.75f + experiment.Agitation) * (office.HallsDark ? 1.5f : 1f);
        wait -= dt * haste;
        if (wait > 0f) return;
        wait = Random.Range(between.x, between.y);
        Begin(Random.value < 0.3f);
    }

    /// <summary>Starts a visit (or only a pass across the halls) by a route it did not take last time.</summary>
    public void Begin(bool passing, int by = -1)
    {
        if (figure == null || Out) return;
        int pick = by >= 0 ? by : Random.Range(0, office.Routes.Length);
        if (by < 0 && pick == lastRoute && office.Routes.Length > 1) pick = (pick + 1) % office.Routes.Length;
        lastRoute = pick;
        route = office.Routes[pick];
        at = 0;
        blows = 0f;
        stung = false;
        prints = false;
        lit = 0f;
        state = passing ? State.Passing : State.Visiting;
        Appear(route.spots[0]);
        timer = Stay(spot);
        if (WallFigure.Current != null) WallFigure.Current.Prepare();
        if (!passing && Random.value < 0.55f) experiment.Screen.Log(Loc.F("MOTION: {0}.", Loc.T(route.name)), TerminalScreen.Amber);
        if (passing && figure.Moves && route.spots.Length > 1) { at = 1; WalkTo(route.spots[1]); }
    }

    float Stay(Office.Spot s)
    {
        float seconds = s.place switch { Office.Place.Far => stays.x, Office.Place.Hall => stays.y, Office.Place.Glass => stays.z, _ => stays.w };
        // It grows bolder as the experiment goes on, and in the dark.
        return seconds * Random.Range(0.8f, 1.25f) / (1f + 0.35f * experiment.Agitation + (office.HallsDark ? 0.2f : 0f));
    }

    void Visit(float dt)
    {
        if (jumpAt > 0f) return;
        if (Burnt) { Banish(); return; }
        if (walking) { Walk(dt); return; }
        // With the light on it it does nothing but stand in it.
        if (lit > 0.2f) return;
        bool watched = Held;
        if (spot.place == Office.Place.Door) { AtDoor(dt, watched); return; }
        if (watched) return;
        timer -= dt;
        if (timer > 0f) return;
        // Some visits come to nothing: it only wanted to look.
        if (spot.place == Office.Place.Glass && Random.value < 0.25f) { Leave(); return; }
        if (at + 1 >= route.spots.Length) { Leave(); return; }
        at++;
        var next = route.spots[at];
        timer = Stay(next);
        if (figure.Moves && next.walk && !hanging && !office.HallsDark && Random.value < 0.75f) WalkTo(next);
        else Move(next);
    }

    void AtDoor(float dt, bool watched)
    {
        var door = spot.door >= 0 && spot.door < office.Doors.Length ? office.Doors[spot.door] : null;
        if (door != null && door.Closing && Style != SubjectMotion.Style.Phaser)
        {
            // Shut out: it lets the operator know, then goes.
            if (door.Shut && Time.time >= nextTouch)
            {
                nextTouch = Time.time + Random.Range(0.8f, 1.5f);
                blows++;
                if (Style == SubjectMotion.Style.Walker) OfficeAmbience.At(door.Threshold + Vector3.up * 1.4f, OfficeAudio.Knock((int)blows % 3), 0.8f);
                else if (Style == SubjectMotion.Style.Prowler)
                {
                    door.Strike(0.6f);
                    if (blows == 1f) OfficeAmbience.At(door.Threshold + Vector3.up * 1.1f, AnomalyAudio.Snarl(Random.Range(0, 7)), 0.6f, Random.Range(0.85f, 0.95f));
                }
                if (blows >= (Style == SubjectMotion.Style.Prowler ? 4 : 2)) Leave();
            }
            return;
        }
        if (watched) return;
        timer -= dt;
        if (timer <= 0f) Enter();
    }

    /// <summary>It is in the room.</summary>
    void Enter()
    {
        if (Style == SubjectMotion.Style.Statue)
        {
            // Not a sound. It is only behind the chair now.
            state = State.Inside;
            timer = 14f;
            stung = false;
            var behind = new Office.Spot { place = Office.Place.Behind, point = view.Behind };
            Move(behind);
            return;
        }
        // The halls go dark, the lamps sag, and it breathes somewhere behind: its shadow walks along the wall, and there is nobody to throw it.
        Vanish();
        office.TripHalls();
        if (fx != null) fx.Sag(2.2f);
        if (WallFigure.Current != null) WallFigure.Current.Come(WallFigure.Act.Shadow, 1f, 9f, 1.15f, true);
        OfficeAmbience.At(view.Behind + Vector3.up * 1.5f, OfficeAudio.Breathing(), 0.5f, Style == SubjectMotion.Style.Prowler ? 0.9f : 0.65f);
        Provoke(provocation);
        experiment.Screen.Log(Loc.F("MOTION: {0}.", Loc.T("CONTROL ROOM")), TerminalScreen.Red);
        state = State.Waiting;
        wait = Random.Range(between.x, between.y) * 1.3f;
    }

    /// <summary>650 behind the chair. It has got what it came for once it has been seen there.</summary>
    void Inside(float dt)
    {
        if (jumpAt > 0f) return;
        // Turned round to with the light on, it is gone before it has done anything.
        if (Burnt) { nearer = 0f; Banish(); return; }
        timer -= dt;
        if (seenFor > 0.4f) nearer = 1f;
        bool done = nearer > 0f && unseenFor > 0.25f && lit <= 0f;
        if (!done && timer > 0f) return;
        nearer = 0f;
        if (done) Provoke(provocation * 0.6f);
        else Provoke(provocation);
        if (fx != null) fx.Outage(0.35f);
        Vanish();
        state = State.Waiting;
        wait = Random.Range(between.x, between.y) * 1.2f;
    }

    void Provoke(float amount)
    {
        if (director == null || director.Options.Length == 0) return;
        director.Provoke(director.Options[Random.Range(0, director.Options.Length)], amount);
    }

    /// <summary>It only crosses the hall. 049 stops if a light is put on it, and looks round.</summary>
    void Pass(float dt)
    {
        if (jumpAt > 0f) return;
        if (Burnt) { Banish(); return; }
        if (!figure.Moves)
        {
            timer -= dt;
            if (timer <= 0f && !Held) Leave();
            return;
        }
        if (Style == SubjectMotion.Style.Walker && lit > 0.4f && timer > 0f)
        {
            if (walking) { walking = false; Stand(); }
            timer -= dt;
            if (timer <= 0f) WalkTo(route.spots[at]);
            return;
        }
        if (walking) { Walk(dt); return; }
        at++;
        if (at >= Mathf.Min(route.spots.Length, 3) || Random.value < 0.4f) Leave();
        else if (route.spots[at].walk && route.spots[at].place != Office.Place.Glass) WalkTo(route.spots[at]);
        else Leave();
    }

    // ---------------------------------------------------------------- moving about

    void Appear(Office.Spot s)
    {
        spot = s;
        staredFor = 0f;
        walking = false;
        nextTouch = Time.time + Random.Range(0.8f, 1.6f);
        hanging = Style == SubjectMotion.Style.Phaser && s.ceiling > 0.1f && (s.place == Office.Place.Glass || Random.value < 0.5f);
        position = hanging ? new Vector3(s.point.x, s.ceiling, s.point.z) : s.point;
        figure.Visible = true;
        figure.Rear = Style == SubjectMotion.Style.Prowler ? (s.place == Office.Place.Glass ? 58f : s.place == Office.Place.Behind ? 34f : 0f) : 0f;
        lift = Lift;
        if (eye != null) facing = Flat(eye.transform.position - position);
        if (figure.Beast != null) Land(s);
        else figure.Place(position + Vector3.up * lift, hanging);
    }

    /// <summary>939 comes up the wall under the window: its claws on the ledge, its face against the glass.</summary>
    float Lift => figure.Beast == null && Style == SubjectMotion.Style.Prowler && !walking && spot != null && spot.place == Office.Place.Glass ? 0.44f : 0f;

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-5f ? v.normalized : Vector3.forward; }

    /// <summary>
    /// It is somewhere else, without having gone there: the lamps over both places drop out for a
    /// moment first, or the room's own if it is in the room.
    /// </summary>
    void Move(Office.Spot to)
    {
        jumpTo = to;
        leaveAfterJump = false;
        BlinkOut(to);
    }

    void BlinkOut(Office.Spot to)
    {
        jumpAt = Time.time + 0.12f;
        Darken(spot);
        if (to != null) Darken(to);
        if ((spot != null && spot.place >= Office.Place.Glass) || (to != null && to.place == Office.Place.Behind))
            if (fx != null) fx.Outage(0.22f);
    }

    void Darken(Office.Spot s)
    {
        if (s == null || s.lamp < 0) return;
        var lamp = office.Lamps[s.lamp];
        lamp.Flicker(0.7f, 0.85f);
        if (darkened != null && darkened != lamp) darkened.Dim = 1f;
        darkened = lamp;
        lamp.Dim = 0f;
        darkUntil = Time.time + 0.32f;
    }

    void Jump()
    {
        jumpAt = -1f;
        if (leaveAfterJump) { Vanish(); return; }
        figure.Visible = false;
        Appear(jumpTo);
        if (spot.place != Office.Place.Far && Random.value < 0.5f) OfficeAmbience.At(position, OfficeAudio.Scrape(Random.Range(0, 3)), 0.3f, 0.8f);
    }

    void WalkTo(Office.Spot to)
    {
        spot = to;
        goal = to.point;
        if (hanging) { hanging = false; position = new Vector3(position.x, to.point.y, position.z); }
        figure.Rear = 0f;
        if (figure.Beast != null)
        {
            // It turns to it first, and then finds its own way there (Prowl).
            goal = Berth(to, out _);
            walking = true;
            turnsFor = 0f;
            return;
        }
        walkState = Style switch
        {
            SubjectMotion.Style.Prowler => "Walking",
            SubjectMotion.Style.Walker => Random.value < 0.5f ? "Stalk" : "Pace",
            _ => Random.value < 0.5f ? "Drag" : "Grasp",
        };
        float stride = motion != null ? motion.StrideOf(walkState) : 0f;
        if (stride < 0.05f) { walkState = "Walking"; stride = motion != null ? motion.StrideOf(walkState) : 0f; }
        float pace = Style == SubjectMotion.Style.Prowler ? 1.15f : 0.9f;
        walkSpeed = Mathf.Max(0.35f, stride) * pace;
        walking = figure.Perform(walkState, pace);
        stepLeft = 0f;
        if (!walking) { position = goal; Stand(); }
    }

    /// <summary>A foot comes down: it is heard, and a lamp right over it feels it.</summary>
    void Tread(Vector3 point, float loud, bool shakes)
    {
        if (!Out) return;
        OfficeAmbience.At(point, OfficeAudio.Step(StepKind, stepSeed++ % 4), loud, Random.Range(0.92f, 1.05f), 15f);
        if (!shakes) return;
        foreach (var lamp in office.Lamps)
            if (Vector3.ProjectOnPlane(lamp.Point - point, Vector3.up).sqrMagnitude < 1.2f) { lamp.Flicker(0.45f, 0.55f); lamp.Push(16f); }
    }

    void Walk(float dt)
    {
        if (figure.Beast != null) { Prowl(dt); return; }
        var to = goal - position;
        to.y = 0f;
        float distance = to.magnitude, step = walkSpeed * dt;
        if (distance <= step + 0.02f)
        {
            position = goal;
            walking = false;
            if (state != State.Passing) Stand();
            return;
        }
        facing = Vector3.Slerp(facing, to / distance, 1f - Mathf.Exp(-6f * dt)).normalized;
        position += to / distance * step;
        stepLeft -= step;
        if (stepLeft <= 0f)
        {
            stepLeft = Style == SubjectMotion.Style.Prowler ? 0.42f : 0.66f;
            Tread(position, 0.5f, true);
        }
    }

    void Stand()
    {
        string pose = Style switch
        {
            SubjectMotion.Style.Prowler => Random.value < 0.5f ? "Listen" : "Idle",
            SubjectMotion.Style.Walker => Random.value < 0.5f ? "StandStiff" : "StandFolded",
            _ => Random.value < 0.5f ? "StandGrasp" : "StandDrag",
        };
        figure.Rear = Style == SubjectMotion.Style.Prowler && spot.place == Office.Place.Glass ? 58f : 0f;
        figure.Perform(pose, 0.6f, 0.45f);
        nextTouch = Time.time + Random.Range(0.5f, 1.2f);
    }

    /// <summary>Gone, the next time the lamp over it stutters.</summary>
    void Leave()
    {
        if (!Out) { state = state == State.Directed ? state : State.Waiting; return; }
        if (Style == SubjectMotion.Style.Prowler && spot != null && spot.place == Office.Place.Glass && spot.pane >= 0)
        {
            office.Panes[spot.pane].Score(figure.HeadPoint() - Vector3.up * 0.2f);
            OfficeAmbience.At(position + Vector3.up * 1.3f, AnomalyAudio.Screech(), 0.25f, 1.5f, 9f);
        }
        BlinkOut(null);
        leaveAfterJump = true;
        if (state != State.Directed) state = State.Waiting;
    }

    /// <summary>The light has been held on it until there was nothing left of it, and the one in the chamber is the quieter for it.</summary>
    void Banish()
    {
        var at = figure.HeadPoint();
        if (FearsLight)
        {
            bool pack = Style == SubjectMotion.Style.Prowler;
            var cry = SoundBank.Any(pack ? "Hurt939" : "Hurt106");
            if (cry != null) OfficeAmbience.At(at, cry, 0.6f, Random.Range(0.95f, 1.06f));
            else OfficeAmbience.At(at, pack ? AnomalyAudio.Snarl(Random.Range(0, 7)) : OfficeAudio.Groan(3), 0.6f, pack ? Random.Range(0.95f, 1.1f) : 1.3f);
        }
        if (spot != null && spot.lamp >= 0) office.Lamps[spot.lamp].Flicker(0.9f, 0.8f);
        undone.Gone(at, flashlight.Beam.transform.forward);
        flashlight.Falter(0.22f);
        Vanish();
        wait = Random.Range(between.x, between.y);
        experiment.Banished(0.12f, Style switch
        {
            SubjectMotion.Style.Prowler => "The light was on its back, and it is gone.",
            SubjectMotion.Style.Walker => "It bowed to the light, and is not there.",
            SubjectMotion.Style.Statue => "The beam faltered. The statue is not there.",
            _ => "It has sunk away from the light.",
        });
    }

    void Vanish()
    {
        jumpAt = -1f;
        leaveAfterJump = false;
        walking = false;
        figure.Visible = false;
        spot = null;
        lit = 0f;
        // Gone is gone: whatever it was in the middle of ends here.
        if (state != State.Directed && state != State.Waiting) { state = State.Waiting; wait = Random.Range(between.x, between.y); }
        if (fx != null) fx.Away = false;
    }

    // ---------------------------------------------------------------- what it does to the room

    /// <summary>At the glass: breath, hands, a knock. In the hall: 106's rot, and lamps failing over it.</summary>
    void Touch()
    {
        if (!Out || walking || jumpAt > 0f || spot == null) return;
        if (spot.place == Office.Place.Glass && spot.pane >= 0)
        {
            var pane = office.Panes[spot.pane];
            var head = figure.HeadPoint();
            if (Breathes && Style != SubjectMotion.Style.Walker)
            {
                float exhale = Mathf.Max(0f, Mathf.Sin(Time.time * 2f));
                pane.Breathe(head, exhale * Time.deltaTime * 0.7f);
            }
            if (Time.time >= nextTouch)
            {
                nextTouch = Time.time + Random.Range(2.6f, 4.6f);
                switch (Style)
                {
                    case SubjectMotion.Style.Walker:
                        pane.Press(head + pane.Along * Random.Range(-0.4f, 0.4f) - Vector3.up * 0.25f, Random.Range(-14f, 14f), new Color(0.62f, 0.62f, 0.56f));
                        OfficeAmbience.At(head, OfficeAudio.Knock(Random.Range(0, 3)), 0.7f);
                        break;
                    case SubjectMotion.Style.Phaser:
                        pane.Press(head + pane.Along * Random.Range(-0.45f, 0.45f) + Vector3.up * Random.Range(-0.1f, 0.3f), Random.Range(140f, 220f), new Color(0.07f, 0.05f, 0.03f));
                        pane.Rattle(0.3f);
                        OfficeAmbience.At(head, AnomalyAudio.Sizzle(), 0.25f, 0.8f, 7f);
                        break;
                    case SubjectMotion.Style.Statue:
                        if (!prints && !seen) { prints = true; pane.Press(head - Vector3.up * 0.3f + pane.Along * 0.3f, 6f, new Color(0.03f, 0.03f, 0.03f)); }
                        break;
                    default:
                        pane.Rattle(0.45f);
                        break;
                }
            }
        }
        else if (spot.place == Office.Place.Hall && Time.time >= nextTouch && spot.lamp >= 0)
        {
            nextTouch = Time.time + Random.Range(1.5f, 3.5f);
            office.Lamps[spot.lamp].Flicker(Random.Range(0.3f, 0.9f), 0.6f);
        }
    }

    // ---------------------------------------------------------------- interferences

    void OnStage(Anomaly a, int s)
    {
        nextMove = 0f;
        if (s == 1) office.FlickerHalls(1.2f, 0.8f);
        bool dark = a == Anomaly.PackHunt || a == Anomaly.InTheWalls || a == Anomaly.PocketDimension || a == Anomaly.LostSight;
        if (s == 2 && dark) for (int i = 0; i < 2 && office.Lamps.Length > 0; i++) office.Lamps[Random.Range(0, office.Lamps.Length)].Trip();
        if (s == 3 && (dark || a == Anomaly.TheCured)) office.TripHalls();
    }

    void OnEnded(Anomaly a)
    {
        foreach (var lamp in office.Lamps) lamp.Cast = Color.clear;
    }

    void OnCountermeasure(Anomaly chosen)
    {
        switch (AnomalyInfo.Of(chosen).Countermeasure)
        {
            case "FLOODLIGHTS":
            case "EMERGENCY LIGHTS":
            case "EM SUPPORTS":
                office.RestoreHalls();
                break;
            case "SEAL CONTROL ROOM":
                foreach (var door in office.Doors) if (!door.Closing) door.Toggle();
                break;
            case "OBSERVATION SWEEP":
                if (Out) { if (fx != null) fx.Outage(0.2f); Vanish(); nextMove = Time.time + 4f; }
                break;
        }
    }

    /// <summary>Where an interference has it standing, stage by stage.</summary>
    void Direct(Anomaly a, int st, float severity, float dt)
    {
        Weather(a, severity, dt);
        if (jumpAt > 0f) return;
        // What light does to it, it does here too, but then it is only gone for a moment.
        if (Burnt) { Banish(); nextMove = Time.time + Mathf.Lerp(7f, 3.5f, severity); return; }
        if (walking) { Walk(dt); return; }
        if (Time.time < nextMove) return;
        if (Out && (Held && a != Anomaly.LostSight || lit > 0.15f)) return;

        Office.Place? want = null;
        float stay = 5f;
        switch (a)
        {
            case Anomaly.ManyVoices: want = st == 1 ? Office.Place.Far : st == 2 ? Office.Place.Hall : Office.Place.Glass; stay = 6f; break;
            case Anomaly.AmnesticBreath: want = Out || st == 1 ? (Office.Place?)null : (Office.Place)Random.Range(0, 3); stay = Random.Range(1.6f, 3.2f); break;
            case Anomaly.PackHunt: want = (Office.Place)Random.Range(st == 1 ? 0 : 1, st == 3 ? 4 : 3); stay = Mathf.Lerp(4.5f, 1.7f, severity); break;
            case Anomaly.Diagnosis: want = st == 1 ? Office.Place.Hall : Office.Place.Glass; stay = 8f; break;
            case Anomaly.Examination: want = st == 1 ? Office.Place.Door : Office.Place.Behind; stay = 9f; break;
            case Anomaly.TheCured: want = st == 3 ? Office.Place.Far : (Office.Place?)null; stay = 4f; break;
            case Anomaly.LostSight: want = st == 1 ? Office.Place.Far : st == 2 ? Office.Place.Hall : Office.Place.Glass; stay = 3.5f; break;
            case Anomaly.BehindYou: want = Office.Place.Behind; stay = Mathf.Lerp(5f, 2.2f, severity); break;
            case Anomaly.RadiantBleed: want = st == 1 ? Office.Place.Far : Office.Place.Hall; stay = 6f; break;
            case Anomaly.Corrosion: want = st == 1 ? (Office.Place?)null : st == 2 ? Office.Place.Hall : Office.Place.Glass; stay = 5f; break;
            case Anomaly.InTheWalls: want = Random.value < 0.35f ? (Office.Place?)null : st == 1 ? Office.Place.Hall : Office.Place.Glass; stay = Mathf.Lerp(4f, 2f, severity); break;
            case Anomaly.PocketDimension: want = st == 1 ? Office.Place.Far : st == 2 ? Office.Place.Hall : Office.Place.Glass; stay = 6f; break;
        }
        nextMove = Time.time + stay * Random.Range(0.8f, 1.2f);
        if (a == Anomaly.TheCured || a == Anomaly.ManyVoices) Smear(a, severity);
        if (want == null) { if (Out) Leave(); return; }
        if (want == Office.Place.Behind)
        {
            // Nearer their back each time.
            var behind = view.Behind;
            var floor = new Vector3(view.Feet.x, behind.y, view.Feet.z);
            var away = behind - floor;
            // A tall one stops where its face still fits the view.
            float d = Mathf.Lerp(away.magnitude, Style == SubjectMotion.Style.Statue ? 0.76f : 0.98f, Mathf.InverseLerp(0.2f, 0.95f, severity));
            stung = stung && seenFor <= 0f && unseenFor < 1.5f;
            var point = floor + away.normalized * d;
            // Over their shoulder rather than behind their head, or it couldn't be seen in the monitor's glass.
            if (a == Anomaly.BehindYou)
            {
                var back = view.AtDesk ? -Flat(view.HomeRotation * Vector3.forward) : away.normalized;
                var side = Vector3.Cross(Vector3.up, back);
                if (Vector3.Dot(away, side) < 0f) side = -side;
                for (int i = 0; i < 2; i++, side = -side)
                {
                    var beside = floor + back * d + side * 0.42f;
                    if (!Office.Current.Inside(new Vector2(beside.x, beside.z)) || !WayClear(point, beside)) continue;
                    point = beside;
                    break;
                }
            }
            Move(new Office.Spot { place = Office.Place.Behind, point = point });
            return;
        }
        var next = Find(want.Value);
        if (next == null || (Out && next == spot)) return;
        stung = false;
        if (!Out) { Appear(next); Darken(next); }
        else if (figure.Moves && next.walk && !hanging && !office.HallsDark && a != Anomaly.PackHunt && Vector3.Distance(position, next.point) < 3.5f && WayClear(position, next.point)) WalkTo(next);
        else Move(next);
    }

    internal static bool WayClear(Vector3 a, Vector3 b)
    {
        var d = b - a;
        return d.magnitude < 0.05f || !Physics.Raycast(a + Vector3.up * 0.7f, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
    }

    /// <summary>One of the places of a kind, on a route picked at random.</summary>
    Office.Spot Find(Office.Place place)
    {
        int from = Random.Range(0, office.Routes.Length);
        for (int i = 0; i < office.Routes.Length; i++)
        {
            var r = office.Routes[(from + i) % office.Routes.Length];
            foreach (var s in r.spots) if (s.place == place) return s;
        }
        return null;
    }

    /// <summary>Hands on the windows, of whoever is out there with it.</summary>
    void Smear(Anomaly a, float severity)
    {
        // Where its cured can be seen, the hands on the glass are theirs, when they land.
        if (a == Anomaly.TheCured && CuredVisit.Current != null && CuredVisit.Current.HasBodies) return;
        if (office.Panes.Length == 0 || Random.value > 0.4f + severity) return;
        var pane = office.Panes[Random.Range(0, office.Panes.Length)];
        var p = pane.Centre + pane.Along * Random.Range(-0.45f, 0.45f) * pane.Size.x + Vector3.up * Random.Range(-0.3f, 0.35f);
        pane.Press(p, Random.Range(-35f, 35f), a == Anomaly.TheCured ? new Color(0.55f, 0.035f, 0.025f) : new Color(0.7f, 0.72f, 0.68f));
        OfficeAmbience.At(p, AnomalyAudio.Thud(Random.Range(0, 5)), 0.45f, 1.5f, 9f);
    }

    /// <summary>What an interference does to the windows and the hall lamps.</summary>
    void Weather(Anomaly a, float s, float dt)
    {
        float creep = 0f;
        var colour = new Color(0.6f, 0.62f, 0.55f);
        switch (a)
        {
            case Anomaly.AmnesticBreath: creep = 0.25f + 0.6f * s; colour = new Color(0.72f, 0.78f, 0.72f); break;
            case Anomaly.Corrosion: creep = 0.25f + 0.65f * s; colour = new Color(0.05f, 0.032f, 0.018f); break;
            case Anomaly.InTheWalls: creep = 0.2f + 0.25f * s; colour = new Color(0.05f, 0.032f, 0.018f); break;
            case Anomaly.PocketDimension: creep = 0.3f + 0.5f * s; colour = new Color(0.1f, 0.075f, 0.04f); break;
            case Anomaly.Diagnosis: creep = 0.15f + 0.25f * s; break;
        }
        // 106 at the glass rots the frame even on an ordinary visit.
        if (a == Anomaly.None && Out && Style == SubjectMotion.Style.Phaser && spot != null && spot.place == Office.Place.Glass) { creep = 0.42f; colour = new Color(0.05f, 0.032f, 0.018f); }
        foreach (var pane in office.Panes)
        {
            pane.Creep = creep;
            if (creep > 0f) pane.CreepColor = colour;
        }
        if (a == Anomaly.RadiantBleed && experiment is RadiologicalExperiment r)
        {
            var beam = r.BeamColor;
            foreach (var lamp in office.Lamps) lamp.Cast = new Color(beam.r, beam.g, beam.b, Mathf.Clamp01(0.3f + s));
        }
    }

    // ---------------------------------------------------------------- posing

    void LateUpdate()
    {
        if (!Out || eye == null) return;
        if (figure.Beast != null)
        {
            Bearing(Time.deltaTime);
        }
        else
        {
            lift = Mathf.MoveTowards(lift, Lift, Time.deltaTime * 0.9f);
            figure.Place(position + Vector3.up * lift, hanging);
        }
        var lens = eye.transform.position;
        if (walking)
        {
            // It goes where it is going, but its head comes round to the window as it passes.
            float watch = Mathf.InverseLerp(9f, 3f, Vector3.Distance(position, lens));
            figure.Stare(lens, watch, 0f, facing);
        }
        Underlight();
        if (!walking) figure.Stare(lens, 1f, spot != null && spot.place >= Office.Place.Glass ? 0.6f + 0.4f * Mathf.Sin(Time.time * 1.7f) : 0f, figure.Beast != null ? front : (Vector3?)null);
    }
}
