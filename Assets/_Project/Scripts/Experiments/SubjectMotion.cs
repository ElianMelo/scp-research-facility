using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Moves an SCP around its chamber and plays its animations. How it carries itself comes from its
/// profile (SubjectCatalog): for each level of agitation, how it stands, walks and turns and what it
/// does with itself; for each stimulus the room puts it through, what its body does about it, whether
/// it hurries or slows it, and whether it is drawn to the camera or driven off. So the motion always
/// answers the experiment:
///   one-offs   (a phrase, a flash, a purge) are answered once, a phrase after it has been heard out;
///   conditions (heat, foul air, glare) are answered again and again for as long as they last;
///   otherwise  it does what it does at its present level of agitation.
/// The steps match the ground: a walk plays at the rate its stride needs for the speed, and it steps
/// round when it turns on the spot. On top of the clips it breathes, shivers, shakes when it is
/// agitated and follows the camera with its head (SubjectRig).
/// Free spots and clear paths come from the chamber's colliders, so it never walks through equipment.
/// SCP-939 has a body of its own (EndingBeast): here it is only told what to do and where to go, and it finds
/// its way there in curves, on feet that stay where they are put.
/// </summary>
public class SubjectMotion : MonoBehaviour
{
    public enum Style
    {
        /// <summary>SCP-939: a pack predator on all fours. Sleeps, prowls, runs, attacks.</summary>
        Prowler,
        /// <summary>SCP-049: a doctor in robes. Paces, gestures, studies the camera.</summary>
        Walker,
        /// <summary>SCP-650: a statue. Never seen moving: between frames it is somewhere else, in another pose.</summary>
        Statue,
        /// <summary>SCP-106: shuffles; sinks into the floor and comes back out of it, or out of a wall.</summary>
        Phaser,
    }

    /// <summary>One animator state, as the scene builder measured its clip.</summary>
    [System.Serializable]
    public struct ClipInfo
    {
        public string State;
        public float Length;
        public bool Loops;
        /// <summary>Metres a second its planted feet pass under it: the speed it walks at when played at its own rate.</summary>
        public float Stride;
    }

    [SerializeField] Style style;
    [SerializeField] ExperimentController experiment;
    [Tooltip("The camera watching the chamber: alert subjects face it, hostile ones come at it.")]
    [SerializeField] Transform observer;
    [SerializeField] Vector3 areaCentre;
    [SerializeField] Vector2 areaHalfSize = new Vector2(2f, 2f);
    [Tooltip("How much room the subject takes up, for free spots and clear paths.")]
    [SerializeField] float radius = 0.45f;
    [Tooltip("Degrees from the transform's yaw to the way the model faces.")]
    [SerializeField] float yawOffset;
    [SerializeField] float height = 2f;
    [SerializeField] Animator animator;
    [SerializeField] ClipInfo[] clips = new ClipInfo[0];

    const float Calm = 0.2f, Alert = 0.5f, Agitated = 0.8f;
    /// <summary>Seconds an act may last: some takes run far longer than anyone would stand there.</summary>
    const float LongestAct = 6.5f;

    Collider[] own;
    Camera view;
    SubjectProfile profile;
    SubjectRig rig;
    SubjectLegs legs;
    SubjectCloak cloak;
    SubjectArms arms;
    EndingBeast beast;
    readonly Dictionary<string, ClipInfo> states = new Dictionary<string, ClipInfo>();
    float groundY;
    Vector3 basePosition;
    float yaw;           // the transform's heading
    Quaternion tilt;     // the rest rotation without its heading (an imported model's own axes)
    bool started;

    // Mood and what the experiment is doing to it.
    int level;           // 0 calm, 1 alert, 2 agitated, 3 hostile
    float pace = 1f;     // hurried above 1, slowed below
    float pull;          // towards the camera above 0, away from it below; one-offs fade
    float cold;
    Reaction held;
    float heardAt = -99f;

    // Going somewhere.
    Vector3 target;
    bool moving;
    float speed, turning;
    float wait = 2f;
    float idleTime;
    bool squaring;       // turning on the spot to face the camera

    // Doing something.
    string playing, stand;
    string acting;
    int actPriority, actLevel;
    bool stirred;
    float actUntil, nextHabit = 3f;
    string lastHabit;
    Reaction pending;
    float pendingAt;

    // SCP-106 going through the floor.
    enum Passage { Here, Sinking, Under, Rising }
    Passage passage;
    float passageEnds, underFor;

    // On top of the clips.
    float gaze, tremble, breath, jaw, seed;
    Vector3 gazeAt, wander;
    float nextWander;
    float lead, bend, sideways;       // its shoulders in a turn, its lean into a walk, the leg its weight is on
    Vector3 blast;                    // what is left of a blow of air on its clothes

    public Style MotionStyle => style;
    public float YawOffset => yawOffset;
    public float Height => height;
    /// <summary>The ground speed a walk's feet hold at, at its natural pace (metres per second); 0 for anything else.</summary>
    public float StrideOf(string state)
    {
        if (clips != null)
            foreach (var c in clips) if (c.State == state) return c.Stride;
        return 0f;
    }
    public Animator Animator => animator;
    /// <summary>The floor it stands on (its height when the room loaded).</summary>
    public float GroundY => started ? groundY : transform.position.y;
    /// <summary>The middle of the floor it moves about on.</summary>
    public Vector3 AreaCentre => areaCentre;
    /// <summary>Its rest rotation without the heading: an imported model's own axes.</summary>
    public Quaternion RestTilt => started ? tilt : Quaternion.Inverse(Quaternion.Euler(0f, transform.eulerAngles.y, 0f)) * transform.rotation;
    /// <summary>The animator state it is in, and its level of agitation (0 to 3).</summary>
    public string Playing => playing;
    public int Level => level;
    /// <summary>Whether its body is passing through the floor, and where (SCP-106 leaves ooze there).</summary>
    public bool InFloor { get; private set; }
    public Vector3 FloorSpot => rig != null && rig.Hips != null ? new Vector3(rig.Hips.position.x, groundY, rig.Hips.position.z) : new Vector3(basePosition.x, groundY, basePosition.z);

    public void Configure(Style s, ExperimentController e, Transform watcher, Bounds area, float r, float faceOffset, float h, Animator a, ClipInfo[] measured)
    {
        style = s; experiment = e; observer = watcher;
        areaCentre = area.center; areaHalfSize = new Vector2(area.extents.x, area.extents.z);
        radius = r; yawOffset = faceOffset; height = h; animator = a; clips = measured;
    }

    void Start()
    {
        own = GetComponentsInChildren<Collider>();
        view = observer != null ? observer.GetComponent<Camera>() : null;
        profile = experiment != null ? experiment.Profile : null;
        foreach (var c in clips) states[c.State] = c;
        groundY = transform.position.y;
        basePosition = transform.position;
        yaw = transform.eulerAngles.y;
        tilt = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * transform.rotation;
        target = basePosition;
        seed = Random.value * 50f;
        beast = GetComponent<EndingBeast>();
        // As it stands on all fours; it is measured as it was bound.
        if (beast != null) height = EndingBeast.Tall;
        rig = SubjectRig.Of(transform, Facing);
        if (beast != null)
        {
            basePosition = target = Berth(basePosition);
            beast.Roam(basePosition, Facing);
        }
        gazeAt = wander = transform.position + Facing * 3f + Vector3.up * height * 0.8f;
        if (animator != null) animator.applyRootMotion = false;
        if (experiment != null) experiment.Jolted += OnJolt;
        stand = Pick(Manner.Stands);
        if (style == Style.Statue) Freeze(stand);
        else Play(stand, 0f);
        if (style == Style.Statue) wait = Manner.HabitEvery * 0.6f;
        if (beast == null) legs = SubjectLegs.On(transform, animator, style);
        cloak = SubjectCloak.On(transform);
        arms = SubjectArms.On(cloak);
        started = true;
    }

    void OnDestroy()
    {
        if (experiment != null) experiment.Jolted -= OnJolt;
    }

    static readonly Manner Nothing = new Manner { Stands = new[] { "Idle" }, Walks = "Walking", Speed = 0.4f, Turn = 60f, Habits = new string[0], HabitEvery = 10f };

    Manner Manner => profile != null && profile.Manners[level] != null ? profile.Manners[level] : Nothing;

    /// <summary>The way the model faces.</summary>
    Vector3 Facing => Quaternion.Euler(0f, yaw - yawOffset, 0f) * Vector3.forward;

    float Mood => experiment != null ? experiment.Mood : 0f;

    /// <summary>
    /// Between two frames it is somewhere nearer the camera, turned to face it (SCP-650 while the
    /// chamber lights are out). Returns whether it found a spot.
    /// </summary>
    public bool JumpCloser()
    {
        if (!started || observer == null || !TryPick(1f, out var spot, false)) return false;
        var now = basePosition - observer.position; now.y = 0f;
        var next = spot - observer.position; next.y = 0f;
        if (next.magnitude > now.magnitude && !TryPick(1f, out spot, false)) return false;
        Appear(spot, observer.position, 0f);
        wait = Mathf.Max(wait, 2f);
        return true;
    }

    void Appear(Vector3 spot, Vector3? face, float astray)
    {
        basePosition = spot;
        if (face.HasValue)
        {
            var d = face.Value - spot;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset + Random.Range(-astray, astray);
        }
        moving = false;
        speed = turning = 0f;
        if (style == Style.Statue) Freeze(nextPose ?? Another(Manner.Stands, playing));
        nextPose = null;
        Stay();
    }

    void Update()
    {
        float mood = Mood, dt = Time.deltaTime;
        Feel(mood, dt);
        InFloor = false;
        if (style == Style.Statue) { UpdateStatue(mood, dt); return; }
        if (passage != Passage.Here) UpdatePassage(mood);
        else UpdateBody(mood, dt);
        Stay();
        // An act has its feet where it wants them; going through the floor, it has none on it.
        if (legs != null) legs.Doing = passage != Passage.Here ? SubjectLegs.Stance.Off : acting != null ? SubjectLegs.Stance.Steps : SubjectLegs.Stance.Stands;
    }

    /// <summary>Reads its mood and what the experiment is putting it through.</summary>
    void Feel(float mood, float dt)
    {
        // A little sticky, so it doesn't flicker between two manners at a threshold.
        int now = mood < Calm ? 0 : mood < Alert ? 1 : mood < Agitated ? 2 : 3;
        if (now > level || now < level && mood < (level == 1 ? Calm : level == 2 ? Alert : Agitated) - 0.03f)
        {
            level = now;
            stand = Pick(Manner.Stands);
            nextHabit = Mathf.Min(nextHabit, Manner.HabitEvery * 0.5f);
        }
        float hurry = 1f, draw = 0f;
        var enduring = held;
        held = null;
        cold = 0f;
        if (experiment != null && profile != null)
        {
            for (int i = 0; i < profile.Pace.Length; i++)
            {
                if (profile.Pace[i] == 0f && profile.Draw[i] == 0f) continue;
                float l = Mathf.Clamp01(experiment.LevelOf((Stimulus)i));
                hurry += profile.Pace[i] * l;
                draw += profile.Draw[i] * l;
            }
            cold = Mathf.Clamp01(experiment.LevelOf(Stimulus.Cold)) * profile.Shivers;
            // The worst of what it is going through.
            float worst = 0f;
            foreach (var r in profile.Reactions)
            {
                if (!r.Held) continue;
                float over = experiment.LevelOf(r.Stimulus) - r.From;
                if (over < 0f || over + 0.01f <= worst) continue;
                worst = over + 0.01f;
                held = r;
            }
        }
        // It shows soon after it starts, then again and again.
        if (held != null && held != enduring && style != Style.Statue)
        {
            nextHabit = Mathf.Min(nextHabit, Random.Range(0.3f, 0.9f));
            // What it was idly doing is dropped for it.
            if (enduring == null && acting != null && actPriority == 0 && System.Array.IndexOf(held.Plays, acting) < 0)
            {
                actUntil = Mathf.Min(actUntil, Time.time + 0.4f);
                stirred = true;
            }
        }
        pace = Mathf.MoveTowards(pace, Mathf.Clamp(hurry, 0.3f, 1.8f), dt * 0.8f);
        pull = Mathf.MoveTowards(pull, Mathf.Clamp(draw, -1f, 1f), dt * 0.12f);
    }

    /// <summary>The experiment just did something to it: the strongest of the answers it has is played.</summary>
    void OnJolt(Stimulus stimulus, float amount)
    {
        if (!started || profile == null) return;
        Blow(stimulus, amount);
        pull = Mathf.Clamp(pull + profile.Draw[(int)stimulus] * amount, -1f, 1f);
        if (stimulus == Stimulus.Voice || stimulus == Stimulus.Shrill || stimulus == Stimulus.Hostile) heardAt = Time.time;
        foreach (var r in profile.Reactions)
        {
            if (r.Held || r.Stimulus != stimulus || amount < r.From) continue;
            if (style == Style.Statue)
            {
                // Nobody saw it move. It has.
                wait = Mathf.Min(wait, r.Delay);
                continue;
            }
            // Under the floor nothing reaches it. Climbing out, it answers once it is up.
            if (passage == Passage.Sinking || passage == Passage.Under) continue;
            if (acting != null && actPriority >= r.Priority) continue;
            if (pending != null && pending.Priority >= r.Priority) continue;
            pending = r;
            pendingAt = Time.time + r.Delay * Random.Range(0.85f, 1.2f);
        }
    }

    /// <summary>It shows what it has just come to feel, unless something stronger has hold of it (SubjectEmotions).</summary>
    public void Emote(string[] plays)
    {
        if (!started || plays == null || plays.Length == 0) return;
        if (style == Style.Statue)
        {
            // Nobody saw it take the pose.
            nextPose = Pick(plays);
            wait = 0f;
            return;
        }
        const int Priority = 3;
        if (passage != Passage.Here || acting != null && actPriority > Priority || pending != null && pending.Priority > Priority) return;
        pending = new Reaction { Plays = plays, Priority = Priority };
        pendingAt = Time.time + Random.Range(0.1f, 0.4f);
    }

    /// <summary>The pose it is to be found in next, or null for any.</summary>
    string nextPose;

    bool Experiment() => experiment != null && experiment.Mood > 0.01f;

    // ---------------------------------------------------------------- walking subjects

    void UpdateBody(float mood, float dt)
    {
        var manner = Manner;
        if (pending != null && Time.time >= pendingAt)
        {
            var r = pending;
            pending = null;
            Perform(Pick(r.Plays), r.Priority);
            return;
        }
        if (acting != null)
        {
            speed = 0f;
            // What it was idly doing is dropped when it is stirred.
            if (actPriority == 0 && level > actLevel) actUntil = Mathf.Min(actUntil, Time.time + 0.4f);
            if (Time.time < actUntil) return;
            acting = null;
            actPriority = 0;
            nextHabit = stirred && held != null ? Random.Range(0.1f, 0.5f) : HabitWait();
            if (beast != null) Play(stand, 0.45f);
            stirred = false;
            // Driven off or drawn in, it goes at once.
            if (Mathf.Abs(pull) > 0.4f) wait = 0f;
        }
        if (pending != null)
        {
            // It stops, turns to the voice and hears it out.
            moving = false;
            Halt(dt);
            Square(manner, dt, 8f);
            return;
        }

        // What it does about its condition, or with itself, when it is due.
        nextHabit = Mathf.Min(nextHabit, LongestHabitWait()) - dt;
        if (nextHabit <= 0f && (!moving || held != null))
        {
            var state = Another(Habits(), lastHabit);
            nextHabit = HabitWait();
            // 939 goes for the camera from where there is room for it to.
            if (beast != null && state != null && state.StartsWith("Attack") && !Fits(beast.Spot + beast.Forward * (beast.Nose + 0.3f)))
            {
                wait = 0f;
                nextHabit = 0.6f;
                state = null;
            }
            // And with its face to it.
            else if (beast != null && state != null && state.StartsWith("Attack") && observer != null && Time.time > squareAgain
                && Vector3.Angle(beast.Forward, Vector3.ProjectOnPlane(observer.position - beast.Spot, Vector3.up)) > 45f)
            {
                nextHabit = 0.15f;
                squaring = true;
                wait = Mathf.Max(wait, 1.5f);
                state = null;
            }
            if (state != null && (Experiment() || Random.value < 0.6f))
            {
                lastHabit = state;
                Perform(state, 0);
                return;
            }
        }

        if (moving)
        {
            Walk(manner, dt);
            return;
        }

        idleTime += dt;
        wait = Mathf.Min(wait, LongestWait()) - dt * (Experiment() ? 1f : 0.5f);
        if (wait <= 0f)
        {
            // SCP-106, once it is stirred, mostly leaves through the floor.
            if (style == Style.Phaser && level > 0 && Random.value < 0.6f) { Sink("FloorDespawn", mood); return; }
            if (TryPick(mood, out target)) { moving = true; idleTime = 0f; }
            else wait = 0.5f;
            if (moving && beast != null) return;
        }
        Halt(dt);
        // Alert and above, it turns to the camera while it stands; calm, it looks where it likes.
        if (level > 0 && Square(manner, dt, 28f)) return;
        // Left alone for a while, 939 lies down to sleep.
        bool asleep = style == Style.Prowler && level == 0 && held == null && idleTime > 6f && states.ContainsKey("Sleeping");
        if (asleep && playing != "Sleeping") { wait = Random.Range(12f, 25f); nextHabit = wait; }
        Play(asleep ? "Sleeping" : stand, asleep || playing == "Sleeping" ? 1.1f : Back);
        Rate(Mathf.Lerp(0.9f, 1.35f, mood) * Mathf.Clamp(pace, 0.5f, 1.3f) * Stutter());
    }

    void Halt(float dt)
    {
        speed = Mathf.MoveTowards(speed, 0f, dt * 3f);
        if (beast != null) beast.Halt();
    }

    /// <summary>One step of its walk: it turns as it goes, gathers speed and slows before it stops.</summary>
    void Walk(Manner manner, float dt)
    {
        if (beast != null) { Prowl(manner, dt); return; }
        var to = target - basePosition;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance < 0.05f) { Arrive(manner); return; }
        float off = Face(target, manner.Turn, dt);
        // It steps off once it is nearly round: a body doesn't slide sideways.
        float want = manner.Speed * pace * Mathf.InverseLerp(65f, 20f, off);
        float gather = style == Style.Prowler ? 3.2f : 1.1f + 1.5f * manner.Speed;
        want = Mathf.Min(want, Mathf.Sqrt(2f * gather * distance) + 0.05f);
        speed = Mathf.MoveTowards(speed, want, gather * dt);
        float stutter = Stutter();
        basePosition += to / distance * Mathf.Min(speed * stutter * dt, distance);
        Stride(manner.Walks, stutter);
    }

    void Arrive(Manner manner)
    {
        moving = false;
        stand = Pick(manner.Stands);
        wait = Wait();
        idleTime = 0f;
        // Hostile and at the camera: it goes for it.
        if (level == 3 && observer != null && Near(observer.position, 3f)) nextHabit = 0f;
    }

    float turnsSince, squareAgain;

    /// <summary>939's way of going: round in a curve, or, where there is no room for one, a turn on the spot first. It gallops when it is hostile and has the room.</summary>
    void Prowl(Manner manner, float dt)
    {
        if (!beast.Going)
        {
            // Turning to where it is going, until there is a way from there.
            turnsSince += dt;
            var to = target - beast.Spot;
            float off = beast.Turn(to, TurnRate(manner), dt);
            Play(stand, 0.35f);
            if (off < 45f && beast.Go(target, Fits)) return;
            if (off > 4f && turnsSince < 5f) return;
            moving = false;
            wait = 0.4f;
            return;
        }
        float want = manner.Speed * pace;
        bool runs = manner.Walks == "Running" && want > 1.4f && beast.Left > (playing == "Running" ? 0.7f : 1.4f);
        if (!runs) want = Mathf.Min(want, 1.5f);
        beast.Haste = runs ? 3.4f : 0.9f + 1.1f * manner.Speed;
        beast.Pace = Mathf.Min(want, Mathf.Sqrt(1.7f * beast.Haste * beast.Left) + 0.06f);
        Play(runs ? "Running" : "Walking", 0.45f);
        speed = beast.Speed;
        if (beast.Left > 0.03f) return;
        beast.Halt();
        Arrive(manner);
        Play(stand, 0.5f);
    }

    /// <summary>Four feet have to be put down for every turn: no quicker than they can.</summary>
    float TurnRate(Manner manner) => Mathf.Min(135f, manner.Turn * Mathf.Clamp(pace, 0.6f, 1.2f));

    /// <summary>Whether its head can go round on the spot until it looks that way, without going through anything on its way.</summary>
    bool Sweeps(Vector3 way)
    {
        float turn = Vector3.SignedAngle(beast.Forward, Vector3.ProjectOnPlane(way, Vector3.up), Vector3.up);
        for (float a = 20f; a < Mathf.Abs(turn); a += 20f)
            if (!Fits(beast.Spot + Quaternion.AngleAxis(Mathf.Sign(turn) * a, Vector3.up) * beast.Forward * beast.Nose)) return false;
        return true;
    }

    /// <summary>Whether 939's body could be over that point of the floor: clear of what stands there, and inside the walls.</summary>
    bool Fits(Vector3 p)
    {
        if (Mathf.Abs(p.x - areaCentre.x) > areaHalfSize.x + 0.35f || Mathf.Abs(p.z - areaCentre.z) > areaHalfSize.y + 0.35f) return false;
        int n = Physics.OverlapCapsuleNonAlloc(new Vector3(p.x, groundY + 0.55f, p.z), new Vector3(p.x, groundY + 0.95f, p.z), 0.28f, touching, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!Own(touching[i])) return false;
        return true;
    }

    /// <summary>The nearest place to that one where it can stand as it is turned, with no part of it in what is there already.</summary>
    Vector3 Berth(Vector3 from)
    {
        for (float away = 0f; away < 1.8f; away += 0.15f)
            for (int i = 0; i < (away > 0f ? 12 : 1); i++)
            {
                var p = from + Quaternion.Euler(0f, yaw + i * 30f, 0f) * Vector3.forward * away;
                bool free = true;
                foreach (float z in new[] { -0.6f, -0.2f, 0.3f, 0.8f, 1.2f }) free &= Fits(p + Facing * z);
                if (free) return p;
            }
        return from;
    }

    static readonly Collider[] touching = new Collider[16];

    /// <summary>
    /// Turns on the spot to face the camera, stepping round, once it is slack degrees off. Returns
    /// whether it is turning.
    /// </summary>
    bool Square(Manner manner, float dt, float slack)
    {
        if (observer == null) return false;
        if (beast != null)
        {
            var way = observer.position - beast.Spot;
            float left = Vector3.Angle(Vector3.ProjectOnPlane(way, Vector3.up), beast.Forward);
            if (Time.time < squareAgain) return false;
            if (left > slack) squaring = true;
            if (!squaring) return false;
            // Its neck is a metre long: it doesn't turn it into what stands beside it.
            float side = Mathf.Sign(Vector3.SignedAngle(beast.Forward, way, Vector3.up));
            bool blocked = !Fits(beast.Spot + Quaternion.AngleAxis(side * Mathf.Min(left, 24f), Vector3.up) * beast.Forward * beast.Nose) && Fits(beast.Spot + beast.Forward * beast.Nose);
            if (blocked) squareAgain = Time.time + 5f;
            else left = beast.Turn(way, TurnRate(manner), dt);
            if (blocked || left < 5f) { squaring = false; return false; }
            Play(stand, 0.35f);
            return true;
        }
        var d = observer.position - basePosition;
        float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
        float off = Mathf.Abs(Mathf.DeltaAngle(yaw, want));
        if (off > slack) squaring = true;
        if (!squaring) return false;
        if (Face(observer.position, manner.Turn, dt) < 3f) { squaring = false; turning = 0f; return false; }
        Stride(style == Style.Prowler ? "Walking" : manner.Walks, 1f);
        return true;
    }

    /// <summary>Plays a walk at the rate that keeps its feet on the ground, going forwards or round.</summary>
    void Stride(string state, float stutter)
    {
        if (legs != null && speed < 0.05f)
        {
            // It stands, and its own feet step round.
            Play(stand, Steps);
            Rate(Mathf.Clamp(pace, 0.6f, 1.2f));
            return;
        }
        Play(state, Steps);
        float reach = style == Style.Prowler ? 0.5f : 0.22f;
        float ground = Mathf.Max(speed, Mathf.Abs(turning) * Mathf.Deg2Rad * reach);
        float stride = states.TryGetValue(state, out var c) && c.Stride > 0.05f ? c.Stride : 0.6f;
        Rate(Mathf.Clamp(ground / stride, 0.35f, 2.2f) * stutter);
    }

    /// <summary>Turns towards a point, easing in and out of the turn. Returns the angle still to go.</summary>
    float Face(Vector3 point, float rate, float dt)
    {
        var d = point - basePosition;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) return 0f;
        float off = Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset);
        float want = Mathf.Sign(off) * Mathf.Min(rate * Mathf.Clamp(pace, 0.5f, 1.4f), Mathf.Abs(off) * 5f + 4f);
        turning = Mathf.MoveTowards(turning, want, rate * 4f * dt);
        yaw = Mathf.MoveTowardsAngle(yaw, yaw + off, Mathf.Abs(turning) * dt);
        return Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset));
    }

    bool Near(Vector3 point, float distance)
    {
        var d = point - basePosition; d.y = 0f;
        return d.magnitude < distance;
    }

    /// <summary>The longest wait for its level: one picked while calm is cut short when it stirs.</summary>
    float LongestWait() => (level == 0 ? 25f : level == 1 ? 5f : level == 2 ? 1.6f : 0.5f) / Mathf.Clamp(pace, 0.6f, 1.6f);

    float Wait() => level switch
    {
        0 => Random.Range(4f, 10f),
        1 => Random.Range(2f, 5f),
        2 => Random.Range(0.4f, 1.6f),
        _ => Random.Range(0f, 0.5f),
    };

    // ---------------------------------------------------------------- acts

    /// <summary>What it is given to do now: about its condition, for its interference, or of its own accord.</summary>
    string[] Habits()
    {
        if (held != null && held.Plays.Length > 0) return held.Plays;
        return Meanwhile ?? Manner.Habits;
    }

    /// <summary>What it does in the chamber while it is reaching into the control room, or null.</summary>
    string[] Meanwhile
    {
        get
        {
            var interference = experiment != null ? experiment.Interference : null;
            return interference != null && profile != null && profile.Meanwhile.TryGetValue(interference.Active, out var acts) ? acts : null;
        }
    }

    /// <summary>Seconds between the things it does: often while something is done to it, or it is up to something.</summary>
    float HabitPause() => held != null ? Mathf.Lerp(2.6f, 0.8f, Mood) : Meanwhile != null ? Mathf.Min(3f, Manner.HabitEvery) : Manner.HabitEvery;

    float LongestHabitWait() => HabitPause() * 1.4f;

    float HabitWait() => HabitPause() * Random.Range(0.6f, 1.4f);

    /// <summary>Plays an act through once (a looping one for a couple of seconds), standing where it is.</summary>
    void Perform(string state, int priority)
    {
        if (state == null || !states.TryGetValue(state, out var clip)) return;
        if (state.EndsWith("Despawn")) { Sink(state, Mood); return; }
        moving = false;
        squaring = false;
        speed = turning = 0f;
        acting = state;
        actPriority = priority;
        actLevel = level;
        float rate = Mathf.Lerp(1f, 1.3f, Mood) * Mathf.Clamp(pace, 0.6f, 1.2f);
        // Its hands come from wherever they were, and that takes an arm its time: only a fright is quicker.
        var (from, tempo, fade) = style == Style.Walker && Joined.TryGetValue(state, out var own) ? own : (0f, 1f, style == Style.Walker ? 0.5f : 0.28f);
        rate *= tempo;
        // A still pose is held for a moment; a short loop goes round a few times.
        // A long captured one is a stretch of somebody waiting: joined anywhere, and stayed with for a while.
        bool stretch = clip.Loops && clip.Length > 6f;
        float length = stretch ? Random.Range(4f, 6.5f) : clip.Loops ? Random.Range(1.5f, 2.6f) : (clip.Length - from) / rate - Back;
        if (state == Beak && Strokes) length = StrokeLasts;
        actUntil = Time.time + Mathf.Clamp(length, 0.3f, LongestAct);
        bool folded = playing == Folded;
        playing = state;
        if (state == Beak && Strokes)
        {
            // It stands with its hands folded, and one of them goes up.
            if (!folded) animator.CrossFadeInFixedTime(Folded, 0.6f, 0, Random.value * states[Folded].Length);
            Rate(1f);
            strokesFrom = Time.time;
            return;
        }
        if (beast != null)
        {
            beast.Halt();
            beast.Act(state, clip.Loops ? 0.5f : 0.24f, 0f, rate);
        }
        else if (animator != null)
        {
            animator.CrossFadeInFixedTime(state, stretch ? 0.6f : fade, 0, stretch ? Random.value * clip.Length : from);
            Rate(rate);
        }
    }

    /// <summary>Seconds from an act back to how it stands.</summary>
    float Back => style == Style.Walker ? 0.55f : 0.35f;
    /// <summary>And between standing and walking.</summary>
    float Steps => style == Style.Walker ? 0.45f : 0.3f;

    /// <summary>SCP-049's acts that aren't played as they were taken: where they are joined (in seconds: Rebuke begins with both arms thrown up), how fast they go, and how long it takes to get into them.</summary>
    static readonly Dictionary<string, (float from, float tempo, float fade)> Joined = new Dictionary<string, (float, float, float)>
    {
        ["Recoil"] = (0f, 0.9f, 0.24f), ["Rebuke"] = (0.75f, 0.8f, 0.5f), ["Offended"] = (0f, 0.62f, 0.5f), ["Bow"] = (0f, 0.8f, 0.5f), ["Ail"] = (0f, 0.9f, 0.45f),
    };

    // ---------------------------------------------------------------- SCP-049's hands

    const string Beak = "TouchBeak", Folded = "StandFolded";
    const float StrokeLasts = 5.2f;
    float strokesFrom = -99f, stroke, offer;

    /// <summary>Whether it can really stroke its beak (it takes the arms that come with its cloth); without them it plays a clip that never touches it.</summary>
    bool Strokes => arms != null && arms.HasBeak && states.ContainsKey(Folded);

    /// <summary>
    /// What no clip has: a hand that really strokes its beak, twice, down to the tip; and the hand that it holds out as it
    /// comes, once it is past talking to. Its touch is what kills, and it means it well: one open hand, not two hands that grope.
    /// </summary>
    void Gesture(float dt)
    {
        if (arms == null) return;
        float t = Time.time - strokesFrom;
        bool strokes = acting == Beak && Strokes && t < StrokeLasts - 0.7f;
        stroke = Mathf.MoveTowards(stroke, strokes ? 1f : 0f, dt / (strokes ? 1.05f : 0.95f));
        // Only to somebody: not to a wall that it happens to walk to.
        bool before = observer != null && Vector3.Angle(Facing, Vector3.ProjectOnPlane(observer.position - transform.position, Vector3.up)) < (offer > 0.5f ? 95f : 75f);
        bool offers = level == 3 && before && acting == null && pending == null && passage == Passage.Here && stroke <= 0f && (moving || offer > 0.6f && wait < 0.4f);
        offer = Mathf.MoveTowards(offer, offers ? 1f : 0f, dt / (offers ? 1.1f : 0.8f));
        if (stroke > 0f)
        {
            // Down along it, off the tip, and once more.
            const float once = 1.75f;
            float at = Mathf.Repeat(Mathf.Max(0f, t - 0.7f), once) / once;
            float along = at < 0.7f ? Mathf.SmoothStep(0.34f, 1f, at / 0.7f) : Mathf.SmoothStep(1f, 0.34f, (at - 0.7f) / 0.3f);
            arms.Stroke(true, along, Eased(stroke));
        }
        else if (offer > 0f)
        {
            Vector3 ahead = Facing, up = Vector3.up, right = Vector3.Cross(up, ahead);
            // To whoever it is coming for, as far round as an arm goes.
            if (observer != null)
            {
                var to = Vector3.ProjectOnPlane(observer.position - transform.position, up).normalized;
                ahead = Vector3.Slerp(ahead, to, Mathf.InverseLerp(95f, 25f, Vector3.Angle(ahead, to)) * 0.7f);
            }
            float sway = Mathf.Sin(Time.time * 1.7f + seed);
            var point = transform.position + up * (height * (0.655f + 0.006f * sway)) + ahead * height * 0.265f + right * height * 0.085f;
            arms.Reach(true, point, (ahead * 0.9f + up * (0.24f + 0.03f * sway) - right * 0.16f).normalized, (up * 0.72f - right * 0.66f - ahead * 0.1f).normalized, HandPose.Open, Eased(offer), 0.3f);
        }
    }

    static float Eased(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

    string Pick(string[] list) => list == null || list.Length == 0 ? null : list[Random.Range(0, list.Length)];

    /// <summary>One of the list that is not the last one, if there is another.</summary>
    string Another(string[] list, string last)
    {
        var s = Pick(list);
        for (int i = 0; i < 4 && s == last && list != null && list.Length > 1; i++) s = Pick(list);
        return s;
    }

    void Play(string state, float fade)
    {
        if (beast != null)
        {
            if (state == null || playing == state || !states.ContainsKey(state)) return;
            playing = state;
            beast.Act(state == "Walking" ? "Stalk" : state, fade, state == stand ? Random.value * states[state].Length : 0f);
            return;
        }
        if (animator == null || state == null || playing == state || !states.ContainsKey(state)) return;
        playing = state;
        if (fade <= 0f) animator.Play(state, 0, 0f);
        // Out of step with itself, so a stance doesn't always start on the same breath.
        else animator.CrossFadeInFixedTime(state, fade, 0, state == stand ? Random.value * states[state].Length : 0f);
    }

    void Rate(float rate)
    {
        if (beast != null) beast.Tempo = rate;
        else if (animator != null) animator.speed = rate;
    }

    /// <summary>SCP-106 moves in fits and starts once it is stirred: it hangs, then is a step further on.</summary>
    float Stutter()
    {
        if (style != Style.Phaser || level == 0) return 1f;
        float n = Mathf.PerlinNoise(seed, Time.time * 2.6f);
        return n < 0.3f ? 0.25f : n > 0.68f ? 1.4f : 1f;
    }

    /// <summary>Puts the transform where it stands, facing its heading.</summary>
    void Stay()
    {
        // 939 puts itself there.
        if (beast != null) { basePosition = beast.Spot; yaw = beast.Heading; return; }
        transform.SetPositionAndRotation(new Vector3(basePosition.x, groundY, basePosition.z), Quaternion.Euler(0f, yaw, 0f) * tilt);
    }

    // ---------------------------------------------------------------- on top of the clips

    static readonly HashSet<string> HeadBusy = new HashSet<string>
    {
        "Bow", "Nod", "Greet", "Cough", "Chill1", "Chill2", "LookAbout", "Recoil", "Ail", "LookLeft", "LookRight", "LookUp", "LookDown", "Crumple", "Stagger", "Spit", "SpitLong", "Sleeping", "Operate",
    };

    void LateUpdate()
    {
        if (rig == null || !started || style == Style.Statue) return;
        float dt = Time.deltaTime, mood = Mood;
        bool here = passage == Passage.Here;
        bool attentive = level > 0 || pending != null || Time.time - heardAt < 4f;

        // Its head: on the camera once it is alert or spoken to, else wherever it likes.
        if (Time.time >= nextWander)
        {
            nextWander = Time.time + Random.Range(1.8f, 5f);
            var side = Vector3.Cross(Vector3.up, Facing);
            wander = transform.position + Facing * 3f + side * Random.Range(-2.4f, 2.4f) + Vector3.up * height * Random.Range(0.35f, 1f);
        }
        float want = !here ? 0f : attentive ? 1f : moving ? 0.3f : 0.6f;
        if (HeadBusy.Contains(playing)) want *= 0.1f;
        else if (acting != null) want *= 0.75f;
        if (style == Style.Prowler) want *= 0.7f;
        // Walking off, it looks where it is going first, and its body comes round after its head.
        bool going = moving && beast == null && !attentive;
        if (going) want = 0.7f;
        var towards = attentive && observer != null ? observer.position : going ? new Vector3(target.x, groundY + height * 0.72f, target.z) : wander;
        gaze = Mathf.MoveTowards(gaze, want, dt * 2.2f);
        gazeAt = Vector3.Lerp(gazeAt, towards, 1f - Mathf.Exp(-dt * (3f + 6f * mood)));
        float limit = style == Style.Prowler ? 65f : style == Style.Phaser ? 80f : 62f;
        // 049 puts its head on one side to listen, and to look a patient over.
        float roll = 0f;
        if (style == Style.Walker && attentive) roll = (pending != null ? 15f : 8f) * Mathf.Sin(Time.time * 0.35f + seed);
        if (style == Style.Phaser && attentive) roll = 22f * (Mathf.PerlinNoise(Time.time * 0.6f, seed) - 0.5f);
        if (beast != null) { Mind(mood, attentive); return; }
        Bear(dt, here);
        Gesture(dt);
        rig.Look(gazeAt, Mathf.SmoothStep(0f, 1f, gaze), limit, roll);

        // Its breath, faster the more it is stirred.
        breath += dt * Mathf.Lerp(0.24f, 0.7f, mood) * Mathf.PI * 2f;
        rig.Breathe(Mathf.Sin(breath) * Mathf.Lerp(0.7f, 2f, mood));

        // Shivering in the cold; shaking with rage.
        float rage = Mathf.Max(0f, mood - 0.45f) * (style == Style.Phaser ? 7f : style == Style.Prowler ? 4.5f : 3f);
        tremble = Mathf.MoveTowards(tremble, here ? Mathf.Max(cold * 5f, rage) : 0f, dt * 6f);
        rig.Tremble(tremble, cold * 5f > rage ? 15f : 8f, seed);

        // 939's stolen voices: its jaw works round words that are not its own.
        float open = playing == "Call" ? 9f + 20f * Mathf.Abs(Mathf.Sin(Time.time * 7.3f)) * Mathf.PerlinNoise(Time.time * 3.1f, seed) : 0f;
        jaw = Mathf.MoveTowards(jaw, open, dt * 160f);
        rig.Open(jaw);
        Weather(dt);
    }

    /// <summary>
    /// Somebody of flesh on two legs: the shoulders go into a turn before the hips do, the back leans into a walk and out
    /// of a stop, and standing, the weight goes over from one leg to the other now and then.
    /// </summary>
    void Bear(float dt, bool here)
    {
        // An act has its back where it wants it.
        float free = here && acting == null ? 1f : 0f;
        float round = Mathf.Abs(turning) < 1f || !moving && !squaring ? 0f : Mathf.Clamp(Mathf.DeltaAngle(yaw, Heading()) * 0.3f, -13f, 13f);
        lead = Mathf.Lerp(lead, round * free, 1f - Mathf.Exp(-dt * 4f));
        float gathers = dt > 1e-5f ? Mathf.Clamp((speed - lastSpeed) / dt, -1.5f, 1.5f) : 0f;
        lastSpeed = speed;
        bend = Mathf.Lerp(bend, (speed * 3.2f + gathers * 2.2f) * free, 1f - Mathf.Exp(-dt * 3.5f));
        float leg = speed > 0.05f ? 0f : Mathf.Clamp((Mathf.PerlinNoise(Time.time * 0.13f, seed + 21f) - 0.5f) * 5f, -1f, 1f) * 2.4f;
        sideways = Mathf.Lerp(sideways, leg * free, 1f - Mathf.Exp(-dt * 1.3f));
        rig.Bear(bend, sideways, -lead);
    }

    float lastSpeed;

    /// <summary>The yaw at which it would face what it is turning to.</summary>
    float Heading()
    {
        var d = (moving || observer == null ? target : observer.position) - basePosition;
        return d.x * d.x + d.z * d.z < 1e-4f ? yaw : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
    }

    /// <summary>The air on its clothes: only what the experiment does to it, and nothing while there is none in the chamber.</summary>
    void Weather(float dt)
    {
        if (cloak == null) return;
        blast = Vector3.Lerp(blast, Vector3.zero, 1f - Mathf.Exp(-dt * 1.7f));
        float draught = 0f, heat = 0f, thin = 0f;
        if (experiment != null)
        {
            draught = Mathf.Clamp01(experiment.LevelOf(Stimulus.Airflow));
            heat = Mathf.Clamp01(experiment.LevelOf(Stimulus.Heat));
            thin = Mathf.Clamp01(experiment.LevelOf(Stimulus.Vacuum));
        }
        // The extraction pulls across the picture and up to the hood; hot air only rises.
        var across = observer != null ? observer.right : Vector3.right;
        var air = (across * 2.2f + Vector3.up * 1.1f) * draught + Vector3.up * 0.7f * heat + blast;
        breeze = Vector3.Lerp(breeze, air * (1f - 0.9f * thin), 1f - Mathf.Exp(-dt * 5f));
        cloak.Wind = breeze;
        cloak.Gusts = (0.15f + 1.5f * draught + 0.45f * heat + 0.35f * blast.magnitude) * (1f - 0.9f * thin);
    }

    Vector3 breeze;

    /// <summary>What a sudden event does to the air: a purge pulls at everything, a burst and a voice push from the emitters' side.</summary>
    void Blow(Stimulus stimulus, float amount)
    {
        if (cloak == null || observer == null) return;
        var away = Vector3.ProjectOnPlane(transform.position - observer.position, Vector3.up).normalized;
        if (stimulus == Stimulus.Purge) blast += (observer.right * 3.6f + Vector3.up * 2.4f) * amount;
        else if (stimulus == Stimulus.Surge) blast += (away * 3f + Vector3.up * 0.5f) * amount;
        else if (stimulus == Stimulus.Shrill || stimulus == Stimulus.Voice) blast += away * 0.9f * amount;
    }

    /// <summary>What 939 does with its head, its breath, its mouth and its spines besides.</summary>
    void Mind(float mood, bool attentive)
    {
        beast.Heed = gazeAt;
        beast.Heeding = Mathf.SmoothStep(0f, 1f, gaze) * (acting != null ? 0.35f : 0.8f);
        beast.Breath = Mathf.Lerp(0.9f, 2.4f, mood);
        // It feels the air with its spines when it attends to something, and they stand when it is angry.
        beast.Bristle = playing == "Sleeping" ? 0f : attentive || playing == "Scent" || playing == "Listen" || playing == "Call" ? 1f : 0.3f;
        beast.Mouth.Open = playing == "Sleeping" ? 0.05f : Mathf.Lerp(0.14f, 0.42f, mood);
        beast.Mouth.Snarl = Mathf.Clamp01(mood * 1.2f - 0.2f);
        beast.Mouth.Taste = playing == "Scent" ? 1f : attentive ? 0.3f : 0.15f;
        float rage = Mathf.Max(0f, mood - 0.6f) * 2.2f;
        tremble = Mathf.MoveTowards(tremble, Mathf.Max(cold * 3f, rage), Time.deltaTime * 6f);
        rig.Tremble(tremble, cold * 3f > rage ? 15f : 8f, seed);
    }

    // ---------------------------------------------------------------- SCP-650

    void UpdateStatue(float mood, float dt)
    {
        // It is never seen to move. Between camera frames it is suddenly elsewhere, in another pose and
        // turned to the camera, and the angrier it gets the more often it moves and the nearer it comes.
        float every = Manner.HabitEvery / Mathf.Max(0.4f, pace);
        if (held != null)
        {
            // Wet with oil or glycerol it stays where it is, but its pose is not the one it had.
            nextHabit -= dt;
            if (nextHabit <= 0f) { nextHabit = Random.Range(3f, 6f); Freeze(Another(Manner.Stands, playing)); }
        }
        wait = Mathf.Min(wait, every * 1.3f) - dt;
        if (wait > 0f) return;
        wait = every * Random.Range(0.7f, 1.3f);
        if (!Experiment() && level == 0) return;
        if (!TryPick(mood, out var spot, false)) return;
        if (level > 0 && observer != null) Appear(spot, observer.position, 12f * (1f - mood));
        else { yaw = Random.Range(0f, 360f); Appear(spot, null, 0f); }
    }

    /// <summary>Stands it in a pose at once, and stops it there.</summary>
    void Freeze(string pose)
    {
        if (animator == null || pose == null || !states.ContainsKey(pose)) return;
        playing = pose;
        animator.speed = 0f;
        animator.Play(pose, 0, 0f);
        animator.Update(0f);
    }

    // ---------------------------------------------------------------- SCP-106

    /// <summary>It goes down through the floor: walking down into it, or driven into it by the light.</summary>
    void Sink(string state, float mood)
    {
        if (!states.TryGetValue(state, out var clip)) return;
        bool driven = state == "ShockDespawn";
        moving = false;
        acting = null;
        pending = null;
        speed = turning = 0f;
        passage = Passage.Sinking;
        float rate = driven ? 1.25f : Mathf.Lerp(0.95f, 1.7f, mood) * Mathf.Clamp(pace, 0.6f, 1.3f);
        passageEnds = Time.time + clip.Length / rate - 0.03f;
        underFor = driven ? Random.Range(3f, 5.5f) : Mathf.Lerp(1.8f, 0.3f, mood) * Random.Range(0.7f, 1.3f);
        playing = state;
        animator.CrossFadeInFixedTime(state, 0.2f, 0, 0f);
        Rate(rate);
    }

    void UpdatePassage(float mood)
    {
        InFloor = passage != Passage.Under && playing != "WallEmerge" && rig != null && rig.Hips != null
            && Mathf.Abs(rig.Hips.position.y - groundY - 0.1f) < 0.45f * height * 0.5f;
        if (Time.time < passageEnds) return;
        switch (passage)
        {
            case Passage.Sinking:
                passage = Passage.Under;
                passageEnds = Time.time + underFor;
                break;
            case Passage.Under:
                Rise(mood);
                break;
            case Passage.Rising:
                passage = Passage.Here;
                stand = Pick(Manner.Stands);
                wait = Wait() + (level < 2 ? 3f : 1f);
                nextHabit = level == 3 ? 0.2f : HabitWait();
                Play(stand, 0.4f);
                break;
        }
    }

    /// <summary>It comes back somewhere else: climbing out of the floor, or stepping out of a wall.</summary>
    void Rise(float mood)
    {
        string state;
        if (level > 0 && Random.value < 0.4f && TryWall(out var spot, out var inward))
        {
            state = "WallEmerge";
            basePosition = spot;
            yaw = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg + yawOffset;
        }
        else
        {
            if (TryPick(mood, out spot, false)) basePosition = spot;
            if (observer != null)
            {
                var d = observer.position - basePosition;
                yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
            }
            state = level >= 2 && states.ContainsKey("FloorEmerge") ? "FloorEmerge" : "FloorEmergeSlow";
        }
        if (!states.TryGetValue(state, out var clip)) { passage = Passage.Here; Play(stand, 0f); return; }
        passage = Passage.Rising;
        float rate = Mathf.Lerp(0.85f, 1.5f, mood) * Mathf.Clamp(pace, 0.6f, 1.3f);
        passageEnds = Time.time + clip.Length / rate - 0.15f;
        playing = state;
        animator.Play(state, 0, 0f);
        Rate(rate);
    }

    /// <summary>A free spot in the camera's view with a wall close behind it, and the way out of that wall.</summary>
    bool TryWall(out Vector3 spot, out Vector3 inward)
    {
        for (int i = 0; i < 16; i++)
        {
            int side = Random.Range(0, 4);
            inward = side switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.forward, _ => Vector3.back };
            var p = areaCentre - Vector3.Scale(inward, new Vector3(areaHalfSize.x, 0f, areaHalfSize.y));
            p += Vector3.Cross(Vector3.up, inward) * Random.Range(-1f, 1f) * (side < 2 ? areaHalfSize.y : areaHalfSize.x) * 0.85f;
            p.y = groundY;
            // Not out of the wall the camera is on: it would be seen from behind.
            if (observer != null && Vector3.Dot(observer.position - p, inward) < 1.2f) continue;
            if (!InView(p) || !Free(p) || Hidden(p)) continue;
            spot = p;
            return true;
        }
        spot = basePosition;
        inward = Vector3.forward;
        return false;
    }

    // ---------------------------------------------------------------- picking spots

    /// <summary>
    /// A free spot it can walk to in a straight line. The angrier it is, the more it heads for
    /// the camera's side of the chamber; what the experiment does to it draws it there or drives it away.
    /// </summary>
    bool TryPick(float mood, out Vector3 spot, bool needPath = true)
    {
        var from = basePosition;
        for (int i = 0; i < 40; i++)
        {
            var p = areaCentre + new Vector3(Random.Range(-areaHalfSize.x, areaHalfSize.x), 0f, Random.Range(-areaHalfSize.y, areaHalfSize.y));
            if (observer != null)
            {
                var o = new Vector3(observer.position.x, p.y, observer.position.z);
                float near = Mathf.InverseLerp(Alert, 1f, mood) * Random.Range(0.3f, 0.8f) + Mathf.Max(0f, pull) * Random.Range(0.2f, 0.6f);
                // Driven off, it makes for the far side of the chamber instead.
                if (pull < -0.3f)
                {
                    var away = areaCentre - o;
                    away.y = 0f;
                    o = areaCentre + away.normalized * areaHalfSize.magnitude;
                    near = -pull * Random.Range(0.4f, 0.8f);
                }
                p = Clamp(Vector3.Lerp(p, o, Mathf.Clamp01(near)));
            }
            p.y = groundY;
            var step = p - from; step.y = 0f;
            if (style != Style.Statue && style != Style.Phaser && step.magnitude < 0.6f) continue;
            if (!InView(p) || !Free(p)) continue;
            // Behind equipment is not where the operator can watch it, unless there is nowhere else.
            if (i < 32 && (Hidden(p) || TooFar(p))) continue;
            // 939 goes round to it, or has to turn on the spot first.
            if (needPath && !(beast != null ? beast.Go(p, Fits) || i > 10 && Clear(from, p) && (i > 20 || Sweeps(p - from)) : Clear(from, p))) continue;
            turnsSince = 0f;
            spot = p;
            return true;
        }
        spot = from;
        return false;
    }

    /// <summary>SCP-650 is thin, black and still: across the room it is lost among the equipment on the feed.</summary>
    bool TooFar(Vector3 p)
    {
        if (style != Style.Statue || observer == null) return false;
        var d = observer.position - p; d.y = 0f;
        return d.magnitude > 4f;
    }

    /// <summary>
    /// Whether a spot is in the camera's shot, feet to head, and not right under it: the subject
    /// stays where the operator can watch it.
    /// </summary>
    bool InView(Vector3 p)
    {
        if (view == null) return true;
        var flat = view.transform.position - p; flat.y = 0f;
        if (flat.magnitude < 1.9f) return false;
        foreach (var h in new[] { 0.1f, height * 0.85f })
        {
            var v = view.WorldToViewportPoint(p + Vector3.up * h);
            if (v.z <= 0f || v.x < 0.1f || v.x > 0.9f || v.y < 0.04f || v.y > 0.96f) return false;
        }
        return true;
    }

    /// <summary>Whether something stands between the camera and its chest, or its hips.</summary>
    bool Hidden(Vector3 p)
    {
        if (view == null) return false;
        var eye = view.transform.position;
        foreach (var h in new[] { 0.45f, 0.75f })
        {
            var to = p + Vector3.up * height * h - eye;
            foreach (var hit in Physics.RaycastAll(eye, to.normalized, to.magnitude - radius, ~0, QueryTriggerInteraction.Ignore))
                if (!Own(hit.collider) && hit.distance > 0.3f) return true;
        }
        return false;
    }

    Vector3 Clamp(Vector3 p) => new Vector3(
        Mathf.Clamp(p.x, areaCentre.x - areaHalfSize.x, areaCentre.x + areaHalfSize.x), p.y,
        Mathf.Clamp(p.z, areaCentre.z - areaHalfSize.y, areaCentre.z + areaHalfSize.y));

    bool Own(Collider c)
    {
        foreach (var o in own) if (o == c) return true;
        return false;
    }

    // Checked from knee height up, so floor plates and drains don't count.
    bool Free(Vector3 p)
    {
        var centre = new Vector3(p.x, groundY + 0.35f + radius, p.z);
        foreach (var c in Physics.OverlapCapsule(centre, centre + Vector3.up * Mathf.Max(0f, height - 0.8f - radius * 2f), radius * 0.85f, ~0, QueryTriggerInteraction.Ignore))
            if (!Own(c)) return false;
        return true;
    }

    bool Clear(Vector3 a, Vector3 b)
    {
        var start = new Vector3(a.x, groundY + 0.35f + radius, a.z);
        var d = b - a; d.y = 0f;
        // Something it already stands in (distance 0: a prop's box reaching over its spot) doesn't
        // hold it in; it may walk out of it.
        foreach (var h in Physics.SphereCastAll(start, radius * 0.8f, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (!Own(h.collider) && h.distance > 0f) return false;
        return true;
    }
}
