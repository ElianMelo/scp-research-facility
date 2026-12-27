using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
#if FIMPOSSIBLE
using FIMSpace.FLook;
using FIMSpace.FSpine;
#endif

/// <summary>
/// SCP-939: in its ending (Ending939), in the chamber (SubjectMotion) and in the halls (HallStalker), where it finds its
/// own way (EndingBeast.Roams). It walks along a line (Rail) and its whole body lies on that line, link by link,
/// so it bends round a door jamb instead of being pushed through it. Its walk is played by the way it has covered, never
/// by time, so its feet keep to the floor at any speed. On top of its clips, in this order:
///
///     its weight: it goes on for a moment when it stops, leans into a turn and sinks on to a hand that comes down
///     the neck comes after the shoulders (Spine Animator) and the head turns to what it feels (Look Animator)
///     each arm and leg stands where it came down (BeastLimb)
///     its mouth works: its jaw, its lips and each of its long teeth (BeastMouth)
///     the sixteen spines on its back lie down and rise (it feels the air with them), on springs
///     and last, no joint is ever turned further from the way it was bound than such a joint goes (Joints)
///
/// The two animators are FImpossible Creations' packages, in Assets/_Licensed, which git ignores. FIMPOSSIBLE is defined
/// where they are (FImpossibleSetup). Without them its neck is moved by SubjectRig; all the rest is the same.
/// </summary>
[DefaultExecutionOrder(-12)]
public sealed partial class EndingBeast : MonoBehaviour
{
    /// <summary>One of its clips. stride: the metres that a walk covers in one round of it. free: its feet are where the clip has them, not held to the floor.</summary>
    [Serializable]
    public struct Take
    {
        public string name;
        public AnimationClip clip;
        public bool loops;
        public float stride;
        public bool free;
    }

    [SerializeField] Take[] takes;
    [Tooltip("The spit between its teeth.")]
    [SerializeField] Material spit;

    /// <summary>All that it can do.</summary>
    public IReadOnlyList<Take> Takes => takes;

    public void Configure(Take[] clips, Material strands)
    {
        takes = clips;
        spit = strands;
    }

    // ---------------------------------------------------------------- what the scene asks of it

    /// <summary>The line it goes along, and how far along it the middle of its body is.</summary>
    public Rail Rail { get; private set; }
    public float Along { get; private set; }
    public float Speed { get; private set; }
    /// <summary>The speed it is getting to, and how quickly it does (metres a second, each second). Below 0 it goes backwards, hauling at something.</summary>
    public float Pace, Haste = 0.9f;
    /// <summary>In how many seconds its hands and feet let go of the floor when an act begins that has them somewhere else.</summary>
    public float Loosens = 0.6f;
    /// <summary>Its spines: 0 flat along its back, 1 standing.</summary>
    public float Bristle = 1f;
    public BeastMouth Mouth { get; private set; }
    /// <summary>How deep it breathes, in degrees of its ribs.</summary>
    public float Breath = 1.6f;
    /// <summary>How much it shivers, in degrees.</summary>
    public float Shiver;
    /// <summary>How far its neck is up from the clip's, in degrees: it walks with its head low, and lifts it to listen.</summary>
    public float Rear;
    /// <summary>Its head on one side, in degrees, as a dog's is that doesn't understand (to its right).</summary>
    public float Tilt;
    /// <summary>What its head is turned to, and how much.</summary>
    public Vector3 Heed;
    public float Heeding;

    /// <summary>A hand or a foot came down there (true for a hand).</summary>
    public event Action<Vector3, bool> Stepped;

    // Where they were last drawn: before it has moved in a frame, its neck may be back as it was bound.
    public Vector3 Head { get; private set; }
    public Vector3 Chest { get; private set; }
    public Vector3 Forward => transform.forward;
    public Transform Bone(string name) => bones.TryGetValue(name, out var t) ? t : null;
    public SkinnedMeshRenderer Skin { get; private set; }


    // ---------------------------------------------------------------- made of

    /// <summary>Where in its stride the body is when each hand and foot comes down (bake_939_motion.py: BEATS).</summary>
    static readonly float[] Beats = { 0.23f, 0.73f, 0f, 0.5f };
    static readonly string[] Links = { "Hips", "Spine1", "Spine2", "Spine3", "Neck1", "Neck2", "Head" };
    readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    readonly Transform[] chain = new Transform[7];
    readonly float[] ahead = new float[8];       // how far in front of its middle each link is
    readonly float[] headings = new float[7];    // the way each link goes, in degrees
    readonly BeastLimb[] limbs = new BeastLimb[4];
    readonly List<Quill> quills = new List<Quill>();
    readonly List<Joint> joints = new List<Joint>();
    SubjectRig rig;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] clips;
    float[] weights, times;
    int now = -1;
    float fade = 0.3f, tempo = 1f, round, bristled = 1f, reared, wind, tilted, tilts;

    /// <summary>One of them, on the scene's stage and lit by those lamps only. Null if it hasn't been built (BeastBuilder).</summary>
    public static EndingBeast Make(Transform stage, uint layers)
    {
        var made = Resources.Load<EndingBeast>("EndingBeast");
        if (made == null) { Debug.LogError("Resources/EndingBeast is missing: Tools -> Experiments -> Build Ending Beast."); return null; }
        var beast = Instantiate(made, stage);
        beast.name = "SCP-939";
        foreach (var r in beast.GetComponentsInChildren<Renderer>(true))
        {
            r.renderingLayerMask = layers;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        StaringFigure.Darken(beast.GetComponentsInChildren<Renderer>(true));
        beast.gameObject.SetActive(false);
        return beast;
    }

    void Awake()
    {
        takes = Array.FindAll(takes, t => t.clip != null);
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
        for (int i = 0; i < Links.Length; i++)
        {
            chain[i] = bones[Links[i]];
            ahead[i] = transform.InverseTransformPoint(chain[i].position).z;
        }
        ahead[7] = ahead[6] + 0.25f;
        foreach (var t in bones.Values) if (t != transform && t.parent != null) joints.Add(new Joint(t));
        var trunk = new[] { chain[0], chain[1], chain[2], chain[3], chain[4] };
        for (int i = 0; i < 4; i++)
        {
            bool arm = i < 2, right = (i & 1) == 1;
            limbs[i] = new BeastLimb(transform, Bone, arm, right, Beats[i], trunk);
            limbs[i].Landed += at =>
            {
                Stepped?.Invoke(at, arm);
                // Its weight comes on to it.
                sinks.y -= arm ? 0.10f : 0.07f;
            };
        }
        for (int i = 1; i <= 16; i++) if (bones.TryGetValue($"Spine_{i:00}", out var s)) quills.Add(new Quill(s, transform));
        Skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
        Skin.updateWhenOffscreen = true;
        rig = SubjectRig.Of(transform, transform.forward);
        Mouth = new BeastMouth(transform, bones, spit);

        var animator = GetComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        graph = PlayableGraph.Create("Beast");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationMixerPlayable.Create(graph, takes.Length);
        clips = new AnimationClipPlayable[takes.Length];
        weights = new float[takes.Length];
        times = new float[takes.Length];
        for (int i = 0; i < takes.Length; i++)
        {
            clips[i] = AnimationClipPlayable.Create(graph, takes[i].clip);
            clips[i].SetApplyFootIK(false);
            graph.Connect(clips[i], 0, mixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Beast", animator).SetSourcePlayable(mixer);
        graph.Play();
        gameObject.AddComponent<Limbs>().beast = this;
        Outfit();
        Animate();
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    // ---------------------------------------------------------------- acting

    int Find(string name)
    {
        for (int i = 0; i < takes.Length; i++) if (takes[i].name == name) return i;
        // A copy of the project without the licensed files has the older walk, which is its own.
        return name == "Stalk" ? Find("Walking") : -1;
    }

    /// <summary>Goes over into one of its clips. Its walk is "Stalk".</summary>
    public void Act(string take, float into = 0.35f, float from = 0f, float speed = 1f)
    {
        int i = Find(take);
        if (i < 0) return;
        gameObject.SetActive(true);
        if (now != i || !takes[i].loops) times[i] = from;
        now = i;
        tempo = speed;
        fade = into;
        if (into > 0f) return;
        for (int k = 0; k < weights.Length; k++) weights[k] = k == i ? 1f : 0f;
    }

    /// <summary>Which way it turns when it goes over from its walk into one of its acts. Zero: the way it was going.</summary>
    public Vector3 Faces { get; set; }

    /// <summary>Puts it on a line, its middle that far along it, in its walk. phase: where in the stride that is.</summary>
    public void Follow(Rail line, float from, float phase = 0f)
    {
        Rail = line;
        Along = from;
        Speed = Pace = 0f;
        Act("Stalk", 0f);
        round = phase;
        Place(true);
    }

    /// <summary>Stands it somewhere, off any line, facing that way.</summary>
    public void Stand(Vector3 point, Vector3 facing)
    {
        Rail = null;
        Speed = Pace = 0f;
        gameObject.SetActive(true);
        transform.SetPositionAndRotation(point, Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, Vector3.up)));
        Place(true);
    }

    /// <summary>How fast the act it is in is played.</summary>
    public float Tempo { get => tempo; set => tempo = value; }

    public bool Shown { get => gameObject.activeSelf; set => gameObject.SetActive(value); }

    /// <summary>The metres that one round of its walk covers.</summary>
    public float Stride
    {
        get
        {
            float sum = 0f, metres = 0f;
            if (Roams) for (int i = 0; i < weights.Length; i++) if (takes[i].stride > 0f) { sum += Ease(weights[i]); metres += Ease(weights[i]) * takes[i].stride; }
            return Mathf.Max(0.1f, sum > 0.01f ? metres / sum : takes[Mathf.Max(0, Find("Stalk"))].stride);
        }
    }
    /// <summary>The speed of its walk as it was made (m/s).</summary>
    public float Gait { get { var walk = takes[Mathf.Max(0, Find("Stalk"))]; return walk.stride / walk.clip.length; } }
    /// <summary>How far ahead of its middle its nose is.</summary>
    public float Nose => ahead[7];
    /// <summary>How far its hips are behind the place on its line that it is at.</summary>
    public float Rump => -ahead[0];
    /// <summary>Where in its stride it is (0 to 1). A quarter of the way on, the next foot comes down.</summary>
    public float Round => round;

    /// <summary>How far ahead the next place is at which it is in that part of its stride: where to stop with a hand off the floor.</summary>
    public float Until(float phase) => Mathf.Repeat(phase - round, 1f) * Stride;

    // ---------------------------------------------------------------- each frame

    // After the scene has said what it wants (Ending, -40), before what works on top of it (Spine Animator, -11).
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Speed = Mathf.MoveTowards(Speed, Pace, Haste * dt);
        float step = Speed * dt;
        if (Rail != null && step != 0f)
        {
            Along += step;
            round = Mathf.Repeat(round + step / Stride, 1f);
        }
        // Where somebody else moves it (StaringFigure), it walks by time.
        else if (Rail == null && !Roams && now >= 0 && takes[now].stride > 0f) round = Mathf.Repeat(round + dt * tempo / takes[now].clip.length, 1f);
        for (int i = 0; i < weights.Length; i++)
        {
            weights[i] = fade <= 0f ? (i == now ? 1f : 0f) : Mathf.MoveTowards(weights[i], i == now ? 1f : 0f, dt / fade);
            if (weights[i] > 0f && takes[i].stride <= 0f) times[i] += dt * (i == now ? tempo : 1f);
        }
        // What it does ends in the way that it stands.
        if (now >= 0 && !takes[now].loops && !takes[now].free && takes[now].stride <= 0f && times[now] > takes[now].clip.length - 0.25f) Act("Idle", 0.35f);
        Animate();
        if (Roams) Bear(dt);
        else Lie();
        Weigh(dt);
        reared = Mathf.Lerp(reared, Rear, 1f - Mathf.Exp(-2.6f * dt));
        // Up out of the shoulders, and the head level again on top of it.
        for (int i = 4; i < 7; i++) chain[i].rotation = Quaternion.AngleAxis(-reared * (i == 4 ? 0.7f : i == 5 ? 0.3f : -0.75f), transform.right) * chain[i].rotation;
        tilted = Mathf.SmoothDamp(tilted, Tilt, ref tilts, 0.22f, 200f, Mathf.Max(1e-4f, dt));
        if (Mathf.Abs(tilted) > 0.05f)
        {
            var nose = (chain[6].position - chain[5].position).normalized;
            chain[5].rotation = Quaternion.AngleAxis(-tilted * 0.3f, nose) * chain[5].rotation;
            chain[6].rotation = Quaternion.AngleAxis(-tilted * 0.7f, nose) * chain[6].rotation;
        }
        if (rig == null) return;
        wind += dt;
        rig.Breathe(Breath * Mathf.Sin(wind * 2.3f));
        if (Shiver > 0.01f) rig.Tremble(Shiver, 15f, 3.7f);
        Heads(dt);
    }

    /// <summary>The pose its clips have at this moment.</summary>
    void Animate()
    {
        // From the way it was bound: a bone that a clip has nothing for would keep what was added to it a frame ago, and turn for ever.
        foreach (var j in joints) j.Rest();
        float sum = 0f;
        foreach (float w in weights) sum += Ease(w);
        for (int i = 0; i < clips.Length; i++)
        {
            float length = takes[i].clip.length;
            float t = takes[i].stride > 0f ? round * length : takes[i].loops ? Mathf.Repeat(times[i], length) : Mathf.Min(times[i], length);
            clips[i].SetTime(t);
            mixer.SetInputWeight(i, sum > 0f ? Ease(weights[i]) / sum : i == 0 ? 1f : 0f);
        }
        graph.Evaluate(0f);
    }

    static float Ease(float w) => w * w * (3f - 2f * w);

    /// <summary>
    /// Lays the body on its line: the hips on it and along it, then each link of the back and the neck turned so that it
    /// goes from its own place on the line to that of the next. The clip's own sway is kept on top. Only as far as it
    /// walks: once it gets up on its hind legs, its back has nothing to do with a line on the floor.
    /// </summary>
    void Lie()
    {
        if (Rail == null) return;
        float sum = 0f, walks = 0f;
        for (int i = 0; i < weights.Length; i++) { sum += Ease(weights[i]); if (takes[i].stride > 0f) walks += Ease(weights[i]); }
        walks = sum > 0f ? walks / sum : 1f;
        var way = Rail.Way(Along + ahead[0] - 0.12f, Along + ahead[1]);
        var facing = Quaternion.LookRotation(way);
        // Getting up, it turns to what it gets up for, over its hind feet.
        if (Faces.sqrMagnitude > 0.01f) facing = Quaternion.Slerp(Quaternion.LookRotation(Vector3.ProjectOnPlane(Faces, Vector3.up)), facing, walks);
        transform.SetPositionAndRotation(Rail.At(Along + ahead[0]) - facing * new Vector3(0f, 0f, ahead[0]), facing);
        for (int i = 1; i < chain.Length; i++)
        {
            var next = Rail.Way(Along + ahead[i], Along + ahead[i + 1]);
            chain[i].rotation = Quaternion.AngleAxis(Vector3.SignedAngle(way, next, Vector3.up) * walks, Vector3.up) * chain[i].rotation;
            headings[i - 1] = Yaw(way);
            way = next;
        }
        headings[6] = Yaw(way);
    }

    static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

    Vector3 sunk, sinks;
    float leant, went, headed;

    /// <summary>
    /// 250 kg of it over four legs that stand still: it goes on for a hand's breadth when it stops and comes back, hangs
    /// back when it sets off, leans into a turn, and gives under each hand that comes down.
    /// </summary>
    void Weigh(float dt)
    {
        if (Rail == null && !Roams || dt <= 0f) { sunk = sinks = Vector3.zero; leant = 0f; went = Speed; headed = headings[1]; return; }
        float goes = Rail == null ? coasts : Speed;
        var pull = new Vector3(0f, 0f, -(goes - went) / dt * 0.9f);
        float turning = Mathf.DeltaAngle(headed, headings[1]) / dt;
        went = goes;
        headed = headings[1];
        sinks += (pull - sunk * 34f - sinks * 6.5f) * dt;
        sunk += sinks * dt;
        sunk = new Vector3(0f, Mathf.Clamp(sunk.y, -0.03f, 0.02f), Mathf.Clamp(sunk.z, -0.06f, 0.06f));
        leant = Mathf.Lerp(leant, Mathf.Clamp(-turning * goes * 0.09f, -5f, 5f), 1f - Mathf.Exp(-3f * dt));
        chain[0].position += transform.rotation * sunk;
        chain[0].rotation = Quaternion.AngleAxis(leant, transform.forward) * chain[0].rotation;
        // The shoulders and the head keep their level.
        chain[3].rotation = Quaternion.AngleAxis(-leant * 0.6f, transform.forward) * chain[3].rotation;
    }

    void Place(bool cut)
    {
        Animate();
        if (Roams) Bear(0f);
        else Lie();
        if (!cut) return;
        foreach (var l in limbs) l.Lose();
        foreach (var q in quills) q.Lose();
        Mouth.Lose();
        sunk = sinks = Vector3.zero;
        leant = 0f;
        went = 0f;
        headed = headings[1];
        if (Heeding <= 0f) Heed = transform.position + transform.forward * 3f + Vector3.up * 0.6f;
        Settle();
        Seen();
    }

    // ---------------------------------------------------------------- limbs, spines and joints

    /// <summary>What comes after everything that moves its body: where it stands, what shakes on it, and how far a joint goes.</summary>
    [DefaultExecutionOrder(5)]
    sealed class Limbs : MonoBehaviour
    {
        public EndingBeast beast;
        void LateUpdate() => beast.Finish(Time.deltaTime);
    }

    /// <summary>For whoever measures it: a joint that had to be held back, and by how many degrees.</summary>
    public static Action<string, float> Strained;

    void Finish(float dt)
    {
        // Backwards its feet are the clip's, played the other way round: that has them on the floor as well.
        bool walks = Rail != null && now >= 0 && takes[now].stride > 0f && Speed >= 0f && (Roams || !takes[now].free);
        if (Roams)
        {
            // At a gallop, lying down or up on its hind legs its feet are the clip's.
            bool free = now >= 0 && takes[now].free;
            if (Rail == null && !free) Stance(dt);
            else for (int i = 0; i < 4; i++) limbs[i].Move(round, headings[i < 2 ? 3 : 0], transform.position.y, walks && !free, dt, 0.3f);
        }
        // Hung from a ceiling, all its limbs are where the clip has them.
        else if (Rail != null) for (int i = 0; i < 4; i++) limbs[i].Move(round, headings[i < 2 ? 3 : 0], transform.position.y, walks, dt, Loosens);
        bristled = Mathf.MoveTowards(bristled, Bristle, dt * 1.1f);
        foreach (var q in quills) q.Move(bristled, Bristle > 0.5f, wind, dt);
        foreach (var j in joints) j.Hold();
        if (Roams) Feel(dt);
        // What it does with its mouth in an act of its own is in the clip.
        float acts = 0f;
        for (int i = 0; i < weights.Length; i++) if (!takes[i].loops && !takes[i].free) acts += Ease(weights[i]);
        Mouth.Clip = acts;
        Mouth.Move(dt);
        Seen();
    }

    void Seen()
    {
        Head = rig != null ? rig.Face : transform.position + Vector3.up;
        Chest = chain[3].position;
    }

    /// <summary>
    /// One of the spines on its back: fixed at its root, it lies down towards the tail and stands up again, from the neck
    /// backwards, and its point comes after the body on a spring.
    /// </summary>
    sealed class Quill
    {
        const float Most = 15f;
        readonly Transform bone;
        readonly Vector3 across, points;
        readonly float at, stiff;
        Vector3 tip, speed;
        bool fresh = true;

        public Quill(Transform bone, Transform root)
        {
            this.bone = bone;
            across = bone.parent.InverseTransformDirection(root.right);
            points = bone.InverseTransformDirection(bone.childCount > 0 ? (bone.GetChild(0).position - bone.position).normalized : (root.up - root.forward * 0.5f).normalized);
            at = root.InverseTransformPoint(bone.position).z;
            // No two of them alike.
            stiff = 21f + 7f * Mathf.PerlinNoise(at * 7f, 0.4f);
        }

        public void Lose() => fresh = true;

        public void Move(float raised, bool rising, float wind, float dt)
        {
            float late = Mathf.Clamp01((1f - at) * 0.35f);
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rising ? raised * (1f + late) - late : raised * (1f + late)));
            float stir = (Mathf.PerlinNoise(wind * 1.3f + at * 9f, at * 5f) - 0.5f) * 7f * up;
            bone.rotation = Quaternion.AngleAxis(-(1f - up) * 40f + stir, bone.parent.rotation * across) * bone.rotation;
            var way = bone.rotation * points;
            var goal = bone.position + way * 0.3f;
            // After a long frame it has come to rest: the spring would fly off, in steps that large.
            // (Asked so that a place that is none doesn't stay with it.)
            if (fresh || dt <= 0f || dt > 0.25f || !((goal - tip).sqrMagnitude <= 0.09f)) { tip = goal; speed = Vector3.zero; fresh = false; return; }
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 8);
            for (int i = 0; i < steps; i++)
            {
                speed += ((goal - tip) * (stiff * stiff) - speed * (0.5f * stiff)) * (dt / steps);
                tip += speed * (dt / steps);
            }
            var bent = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(way, tip - bone.position), Most);
            bone.rotation = bent * bone.rotation;
            tip = bone.position + bent * way * 0.3f;
        }
    }

    /// <summary>
    /// How far a joint goes from the way it was bound, as a swing and as a turn about its own length, in degrees. What
    /// moves it keeps well inside of that; this is what makes sure that no bone is ever seen where none could be.
    /// </summary>
    public sealed class Joint
    {
        static readonly (string name, float swing, float twist)[] Goes =
        {
            ("Spine_", 62f, 20f), ("Spine", 40f, 16f), ("Neck", 48f, 22f), ("Head", 55f, 30f), ("Shoulder", 15f, 10f),
            ("UpArm", 95f, 55f), ("DownArm", 85f, 58f), ("Hand", 68f, 45f), ("Thumb", 50f, 20f), ("Index", 82f, 14f), ("Middle", 82f, 14f), ("Ring", 82f, 14f),
            ("Thigh", 78f, 35f), ("Shin", 80f, 22f), ("FootPad", 60f, 22f), ("Foot", 70f, 28f), ("Toe", 62f, 14f),
        };

        readonly Transform bone;
        readonly Vector3 place, axis;
        readonly Quaternion rest;
        readonly float swing = 180f, twist = 180f;

        public Joint(Transform bone)
        {
            this.bone = bone;
            place = bone.localPosition;
            rest = bone.localRotation;
            axis = Vector3.up;
            foreach (Transform c in bone) if (c.localPosition.sqrMagnitude > 1e-5f) { axis = c.localPosition.normalized; break; }
            (swing, twist) = Reach(bone.name);
        }

        /// <summary>How far a joint of that name goes: swung, and turned about its own length.</summary>
        public static (float swing, float twist) Reach(string name)
        {
            foreach (var g in Goes) if (name.StartsWith(g.name)) return (g.swing, g.twist);
            return (180f, 180f);
        }

        public void Rest() { bone.localPosition = place; bone.localRotation = rest; }

        public void Hold()
        {
            if (swing >= 180f) return;
            var turn = Quaternion.Inverse(rest) * bone.localRotation;
            BeastLimb.Split(turn, axis, out float swung, out float turned);
            if (swung <= swing && Mathf.Abs(turned) <= twist) return;
            Strained?.Invoke(bone.name, Mathf.Max(swung - swing, Mathf.Abs(turned) - twist));
            var about = Quaternion.AngleAxis(turned, axis);
            var swings = turn * Quaternion.Inverse(about);
            bone.localRotation = rest * Quaternion.RotateTowards(Quaternion.identity, swings, swing) * Quaternion.AngleAxis(Mathf.Clamp(turned, -twist, twist), axis);
        }
    }

    // ---------------------------------------------------------------- the packages

#if FIMPOSSIBLE
    FSpineAnimator neck;
    FLookAnimator look;
    Transform heeded;

    void Settle()
    {
        // Hung from the ceiling its neck is all the clip's.
        neck.enabled = Rail != null || Roams;
    }

    // As it was bound, standing on the floor: that is what they measure it by.
    void Outfit()
    {
        neck = gameObject.AddComponent<FSpineAnimator>();
        neck.BaseTransform = transform;
        neck.CreateSpineChain(chain[3], chain[6]);
        // The shoulders lead, the head comes after them.
        neck.LastBoneLeading = false;
        neck.StartAfterTPose = false;
        neck.SpineAnimatorAmount = 0.4f;
        neck.Springiness = 0.35f;
        neck.MotionInfluence = 0.5f;
        neck.MaxStretching = 0f;
        neck.AngleLimit = 18f;
        neck.PivotOffsetOnStart = false;

        heeded = new GameObject("Heeded").transform;
        heeded.SetParent(transform.parent, false);
        look = gameObject.AddComponent<FLookAnimator>();
        look.BaseTransform = transform;
        look.LeadBone = chain[6];
        look.LookBones = new List<FLookAnimator.LookBone> { new FLookAnimator.LookBone(chain[6]), new FLookAnimator.LookBone(chain[5]), new FLookAnimator.LookBone(chain[4]) };
        look.BackBonesCount = look._preBackBonesCount = 2;
        look.ObjectToFollow = heeded;
        look.StartAfterTPose = false;
        look.RotationSpeed = 0.32f;
        look.XRotationLimits = new Vector2(-85f, 85f);
        look.YRotationLimits = new Vector2(-45f, 45f);
        look.LookAnimatorAmount = 0f;
        neck.enabled = false;
    }

    void Heads(float dt)
    {
        if (look == null) return;
        heeded.position = Heed;
        look.LookAnimatorAmount = Mathf.MoveTowards(look.LookAnimatorAmount, Heeding * Mathf.Clamp01(1f - Mathf.Abs(shy) / 45f), dt * 1.6f);
    }
#else
    Vector3 heed, heedSpeed;
    float heeds;

    void Outfit() { }
    void Settle() { heed = Heed; }

    void Heads(float dt)
    {
        heed = Vector3.SmoothDamp(heed, Heed, ref heedSpeed, 0.25f);
        heeds = Mathf.MoveTowards(heeds, Heeding * Mathf.Clamp01(1f - Mathf.Abs(shy) / 45f), dt * 1.6f);
        rig.Swing(heed, heeds);
    }
#endif
}
