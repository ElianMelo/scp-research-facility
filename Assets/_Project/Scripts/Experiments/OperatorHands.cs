using UnityEngine;

/// <summary>
/// The operator's arms, in the sleeves of a lab coat, as they are seen from the operator's own eyes.
///
/// They hang from the shoulders of the body under those eyes (OperatorBody), and they are exactly as long as arms are:
/// an upper arm and a forearm that never stretch, with an elbow between them. So wherever the operator looks while they
/// hold something, the arm ends at a shoulder. What an arm can't get to from there can't be worked (Short): the operator
/// has to stand closer. For the last of the way the shoulder comes along, and the chest turns after it.
///
/// The elbow is out to its own side and low, so that the forearm comes to a control from the side and the hand can be
/// seen; it swings round the line from the shoulder to the hand to whatever way is clear and easy on the wrist (Lie).
///
/// A hand goes up for the control in the middle of the view (the right one, unless that arm would lie in something)
/// and waits just short of it with its fingers ready; when the control is grabbed it takes hold in the
/// way that control is held and rides along with it: the control says what there is to hold and how big it is
/// (PanelControl.Grasp), the hand comes to it the way that is easiest on the wrist, and the fingers close until
/// they meet it (HandSkeleton). A hand with nothing to do hangs at the operator's side.
///
/// Nothing goes through the furniture. The arm feels for what is under and beside it, and lies some other way or
/// higher where there is something.
/// </summary>
[DefaultExecutionOrder(50)]
public class OperatorHands : MonoBehaviour
{
    [SerializeField] OperatorInteraction operatorView;
    [Tooltip("How far short of a control the hand waits, out from it and back towards the operator.")]
    [SerializeField] Vector2 hover = new Vector2(0.05f, 0.05f);
    [Tooltip("How thick the sleeve is: what the arm keeps clear of the desk.")]
    [SerializeField] float sleeve = 0.058f;
    [SerializeField] float reachTime = 0.085f;
    [Tooltip("Which way the elbow points from the line between the shoulder and the hand, in the body's own space and for the right arm: out to its side, and down.")]
    [SerializeField] Vector3 elbowOut = new Vector3(0.8f, -0.6f, -0.05f);
    [Tooltip("How long a hand takes to come up to a control from the operator's side, and to go down again (seconds).")]
    [SerializeField] Vector2 comes = new Vector2(0.2f, 0.3f);

    // Degrees each joint is closed by, from the open hand the model is made with: thumb (across the palm at the
    // root, then the two joints), then index, middle, ring and little finger from the knuckle out.
    // Then how far the thumb has swung under the palm, and how far the fingers are spread (HandSkeleton).
    static readonly float[] RestPose = { 8, 10, 12, /**/ 14, 22, 10, /**/ 20, 27, 13, /**/ 25, 31, 15, /**/ 28, 33, 16, /**/ 0, /**/ 0, 0, 0, 0 };
    // Pointing: the thumb lies forward beside the index finger, not down under the hand, and the others are half closed, each a little more than the last.
    static readonly float[] PressPose = { -30, 33, 13, /**/ 20, 15, 8, /**/ 42, 53, 28, /**/ 49, 60, 32, /**/ 53, 63, 34, /**/ 42, /**/ 0, 0, 1, 2 };

    // A hand with nothing in it yet: half open, the thumb in front of the fingers.
    static readonly float[] LoosePose = { -12, 24, 16, /**/ 24, 28, 15, /**/ 32, 38, 20, /**/ 38, 44, 23, /**/ 42, 47, 25, /**/ 46, /**/ 0, 0, 1, 2 };

    /// <summary>How much of that there is in a hand that waits by something, ready to take it: over a ball it is open just wide enough.</summary>
    static float Loose(HandShape shape) => shape switch { HandShape.Rim => 0.6f, HandShape.Knob => 0.5f, HandShape.Pinch => 0.4f, HandShape.Fist => 0.35f, _ => 0f };

    /// <summary>How far a pointing hand is tipped down from the line of its forearm at the desk (of a right angle). The finger does the rest of the way down, from its knuckle.</summary>
    static readonly float Dips = 0.1f;
    /// <summary>The same at something upright, which a finger goes straight at.</summary>
    static readonly float Pokes = 0.72f;

    class Joint
    {
        public Transform bone;
        public Quaternion bind;
        /// <summary>What it closes about, and for a finger's root what it goes aside about, in its parent's space.</summary>
        public Vector3 axis, asideAxis;
    }

    class Arm
    {
        public float side;
        public Transform shoulder, upper, elbow, fore, hand, indexTip;
        /// <summary>The bones that share out the turn of the hand, down the forearm.</summary>
        public Transform[] twists;
        public Quaternion[] twistBinds;
        public Joint[] joints;
        public HandSkeleton skeleton;
        public float upperLength, foreLength;
        // How each bone lay in the model: its rotation against the arm's own directions there.
        public Quaternion upperBind, foreBind, handBind, elbowBind;
        /// <summary>The back of the hand as it lay in the model, seen from the forearm: there the sleeve isn't twisted.</summary>
        public Vector3 handUp;
        public readonly float[] curl = new float[HandSkeleton.Angles], wanted = new float[HandSkeleton.Angles];

        // Where it has got to, in the body's space so it comes round with the body.
        public Vector3 at, velocity;
        public Quaternion turn = Quaternion.identity;
        public float hold, raised;
        /// <summary>How far it is up: 0 hangs at the operator's side.</summary>
        public float up;
        /// <summary>How far the elbow is swung up and out from where it would like to be (degrees), how far it is wanted to be, and when that was made out and for what.</summary>
        public float swing, swingVelocity, swingTo;
        /// <summary>How far the shoulder has come after the hand, and how far it has gone with the chest when the other one has, in the body's space.</summary>
        public Vector3 shift, along;
        public float laidAt, lifted, drawnBack;
        /// <summary>How far an arm that hangs is drawn in, in front of the body, because something stands close beside it (0 to 1).</summary>
        public float tucked;
        /// <summary>From the shoulder to the wrist, as it is drawn, for tests.</summary>
        public float length;
        public PanelControl laidFor;
        public Vector3 rest;
        /// <summary>The place on the hand that goes to what it is at, from the wrist.</summary>
        public Vector3 contact;
        public bool started, fresh;
        /// <summary>Where the fingers are on what is held, how firmly they are kept there (0 to 1), and whether that has been seen to since the hand got there.</summary>
        public readonly Fingerhold grasp = new Fingerhold();
        public float stuck, planned;
        public bool taken;
        /// <summary>Letting go and taking hold again further round: how much of that is left, and from where.</summary>
        public float regrip;
        public PanelControl held;
        public Vector3 heldAt, from;
        public Quaternion heldTurn = Quaternion.identity, fromTurn = Quaternion.identity;
    }

    Arm left, right, active;
    PanelControl last;
    float lastAt;
    /// <summary>What a hand was last chosen for.</summary>
    PanelControl chosenFor;
    readonly RaycastHit[] hits = new RaycastHit[16];
    PanelControl touching;
    OperatorBody trunk;

    public void Configure(OperatorInteraction view) => operatorView = view;

    // Held up to be looked at: until when, how far up they are, and how they shake.
    float lookUntil, lookedAt;
    /// <summary>How badly the hands shake, 0 to 1: they do it on the way to a control, not once they have hold of it.</summary>
    public float Tremble { get; set; }
    /// <summary>How far up they are to be looked at, 0 to 1.</summary>
    public float LookedAt => lookedAt;

    /// <summary>They are held up for as long as this is set, whatever else is going on (Ending).</summary>
    public bool Shown { get; set; }
    /// <summary>
    /// With Shown: only the right one is out, somewhere in the room: where the tip of its first finger is (AtWrist: its wrist),
    /// which way its fingers go and which way its back looks. Null: both, before the face.
    /// </summary>
    public (Vector3 wrist, Vector3 fingers, Vector3 back)? Given { get; set; }
    /// <summary>And the left one, if that is out as well.</summary>
    public (Vector3 wrist, Vector3 fingers, Vector3 back)? GivenLeft { get; set; }

    /// <summary>Whether Given and GivenLeft say where the wrists are, as they have to for a hand that somebody takes hold of or that lies on something.</summary>
    public bool AtWrist { get; set; }

    /// <summary>How the fingers of a hand that is out lie, the right one's and the left one's: the angles of a pose (HandSkeleton). Null: at rest.</summary>
    public float[] Lies { get; set; }
    public float[] LiesLeft { get; set; }

    /// <summary>How far such a hand is behind where it is told to be (seconds): little for one that strikes.</summary>
    public float Lag { get; set; } = Lags;
    const float Lags = 0.16f;

    /// <summary>They are let go of again: down, and as they were before anybody told them anything.</summary>
    public void Release()
    {
        Shown = AtWrist = false;
        Given = GivenLeft = null;
        Lies = LiesLeft = null;
        Points = Tremble = 0f;
        Lag = Lags;
    }

    /// <summary>And that one points: its first finger is out, as it is for a button (0 to 1).</summary>
    public float Points { get; set; }

    /// <summary>Given's own position, for a finger that points to touch a place with its tip: just off its surface, in the way that place faces.</summary>
    public Vector3 ToTouch(Vector3 spot, Vector3 outward) => spot + outward * HandSkeleton.Fingertip;

    /// <summary>The operator holds up both hands and looks at them, unless there is something for them to do.</summary>
    public void LookAtThem(float seconds) => lookUntil = Mathf.Max(lookUntil, Time.time + seconds);

    /// <summary>How far either hand is up (0 to 1), left and right, for tests.</summary>
    public Vector2 Up => new Vector2(left.up, right.up);

    /// <summary>How long the arm that is out is drawn from the shoulder round the elbow to the wrist, for tests (metres; an arm is 0.62).</summary>
    public float Long => active.length;
    /// <summary>How far that shoulder has come after the hand, for tests (metres).</summary>
    public float Shifted => active.shift.magnitude;

    /// <summary>The hand that is out, for tests: how far its contact point is from where it should be, and how deep the arm is in anything.</summary>
    public (float miss, float depth) Fit { get; private set; }

    void Awake()
    {
        if (operatorView == null) operatorView = FindFirstObjectByType<OperatorInteraction>();
        trunk = GetComponentInChildren<OperatorBody>(true);
        skins = System.Array.FindAll(GetComponentsInChildren<SkinnedMeshRenderer>(), r => trunk == null || !r.transform.IsChildOf(trunk.transform));
        foreach (var smr in skins) smr.updateWhenOffscreen = true;
        left = MakeArm("L", -1f);
        right = MakeArm("R", 1f);
        active = right;
        enabled = operatorView != null && left != null && right != null;
        if (!enabled) return;
        if (trunk != null && !trunk.Take(operatorView.GetComponent<Camera>(), skins)) trunk = null;
    }

    SkinnedMeshRenderer[] skins;

    /// <summary>Without a body to hang from (an ending), an arm that isn't up is folded up into nothing.</summary>
    static void Fold(Arm arm, bool away)
    {
        var size = away ? Vector3.zero : Vector3.one;
        if (arm.shoulder.localScale == size) return;
        arm.shoulder.localScale = arm.elbow.localScale = arm.fore.localScale = size;
    }

    /// <summary>The surfaces of everything there is to take hold of are made while the room starts.</summary>
    void Start()
    {
        foreach (var control in FindObjectsByType<PanelControl>(FindObjectsInactive.Include, FindObjectsSortMode.None)) GripSurface.Ready(control.Grasp(operatorView.transform.position, 1f).part);
    }

    // ---------------------------------------------------------------- the model

    Transform Bone(string boneName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        Debug.LogWarning($"OperatorHands: no bone {boneName}.", this);
        return null;
    }

    Arm MakeArm(string s, float side)
    {
        var arm = new Arm
        {
            side = side, shoulder = Bone("shoulder." + s), upper = Bone("upper_arm." + s), elbow = Bone("elbow." + s), fore = Bone("forearm." + s), hand = Bone("hand." + s),
            indexTip = Bone("f_index.tip." + s),
        };
        var index1 = Bone("f_index.01." + s);
        var middle1 = Bone("f_middle.01." + s);
        var little1 = Bone("f_pinky.01." + s);
        if (arm.shoulder == null || arm.upper == null || arm.elbow == null || arm.fore == null || arm.hand == null || arm.indexTip == null || index1 == null || middle1 == null || little1 == null) return null;

        Vector3 a = arm.upper.position, b = arm.fore.position, c = arm.hand.position;
        arm.upperLength = Vector3.Distance(a, b);
        arm.foreLength = Vector3.Distance(b, c);
        // The hand's own directions: along the fingers, and out of its back.
        var fingers = (middle1.position - c).normalized;
        var across = (little1.position - index1.position).normalized;
        var back = Vector3.Cross(fingers, across).normalized * side;
        back = Vector3.ProjectOnPlane(back, fingers).normalized;
        var bend = Bend(a, b, c);
        arm.upperBind = Quaternion.Inverse(Quaternion.LookRotation(b - a, bend)) * arm.upper.rotation;
        arm.foreBind = Quaternion.Inverse(Quaternion.LookRotation(c - b, bend)) * arm.fore.rotation;
        var lay = Quaternion.LookRotation(fingers, back);
        var toHand = Quaternion.Inverse(lay);
        arm.handBind = toHand * arm.hand.rotation;
        arm.rest = arm.shoulder.localPosition;
        arm.fore.SetParent(arm.shoulder.parent, true);
        arm.elbowBind = Quaternion.Inverse(Quaternion.Slerp(Quaternion.LookRotation(b - a, bend), Quaternion.LookRotation(c - b, bend), 0.5f)) * arm.elbow.rotation;
        arm.twists = new Transform[4];
        arm.twistBinds = new Quaternion[4];
        for (int i = 0; i < 4; i++)
        {
            arm.twists[i] = Bone($"twist.0{i + 1}.{s}");
            if (arm.twists[i] == null) return null;
            arm.twistBinds[i] = arm.twists[i].localRotation;
        }
        arm.handUp = Quaternion.Inverse(arm.fore.rotation) * back;

        arm.joints = new Joint[15];
        string[] names = { "thumb", "f_index", "f_middle", "f_ring", "f_pinky" };
        var places = new Vector3[5][];
        var axes = new Vector3[5][];
        for (int f = 0; f < 5; f++)
        {
            places[f] = new Vector3[4];
            axes[f] = new Vector3[3];
            for (int k = 0; k < 3; k++)
            {
                var bone = Bone($"{names[f]}.0{k + 1}.{s}");
                var next = Bone(k < 2 ? $"{names[f]}.0{k + 2}.{s}" : $"{names[f]}.tip.{s}");
                if (bone == null || next == null) return null;
                var along = (next.position - bone.position).normalized;
                // Fingers close towards the palm; the thumb goes under it at its root and closes across it.
                var towards = f > 0 ? -back : (across * (k == 0 ? 0.55f : 1f) - back * (k == 0 ? 1f : 0.35f)).normalized;
                var axis = Vector3.Cross(along, towards).normalized;
                var toParent = Quaternion.Inverse(bone.parent.rotation);
                arm.joints[f * 3 + k] = new Joint { bone = bone, bind = bone.localRotation, axis = toParent * axis, asideAxis = toParent * (lay * (f == 0 ? Vector3.forward : Vector3.up)) };
                places[f][k] = toHand * (bone.position - c);
                places[f][k + 1] = toHand * (next.position - c);
                axes[f][k] = toHand * axis;
            }
        }
        arm.skeleton = new HandSkeleton(side, places, axes);
        RestPose.CopyTo(arm.curl, 0);
        return arm;
    }

    /// <summary>Square to the plane the arm bends in.</summary>
    static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c)
    {
        var n = Vector3.Cross(b - a, c - b);
        return n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
    }

    // ---------------------------------------------------------------- how far they reach

    /// <summary>The middle of the shoulders from the eyes, in the body's own space, and how far out each one is: the coat's, too (bake_operator_body.py).</summary>
    static readonly Vector3 Shoulders = new Vector3(0f, -0.31f, -0.095f);
    const float Out = 0.18f;
    /// <summary>How far a shoulder comes after a hand, with the chest turning: for a stretch, and at the most.</summary>
    const float Comes = 0.205f, MostComes = 0.27f;
    /// <summary>What an arm spans from the shoulder to a control, all but straight.</summary>
    static float Span(HandShape shape) => shape == HandShape.Press ? 0.755f : shape == HandShape.Pinch || shape == HandShape.Knob ? 0.715f : 0.7f;

    /// <summary>Where a shoulder is under a head, at rest.</summary>
    static Vector3 Shoulder(Vector3 head, Quaternion body, float side) => head + body * (Shoulders + new Vector3(side * Out, 0f, 0f));

    /// <summary>What a hand is still short of a point by, with the shoulder brought to it as far as it easily comes.</summary>
    public static float Short(Vector3 head, Quaternion body, Vector3 point, HandShape shape)
    {
        float side = Vector3.Dot(point - head, body * Vector3.right) > -0.06f ? 1f : -1f;
        return Mathf.Max(0f, Vector3.Distance(Shoulder(head, body, side), point) - Span(shape) - Comes);
    }

    /// <summary>How far a shoulder has to come for its hand to get to a place: only for what the arm falls short of.</summary>
    static Vector3 Shift(Arm arm, Vector3 shoulder, Vector3 wrist)
    {
        var way = wrist - shoulder;
        float reach = (arm.upperLength + arm.foreLength) * 0.985f, over = way.sqrMagnitude - reach * reach;
        if (over <= 0f) return Vector3.zero;
        // Forward sooner than down.
        var to = new Vector3(way.x, way.y < 0f ? way.y * 0.5f : way.y, way.z).normalized;
        float along = Vector3.Dot(way, to);
        return to * Mathf.Min(along - Mathf.Sqrt(Mathf.Max(0f, along * along - over)), MostComes);
    }

    /// <summary>What the body does for a shoulder that has come forward: how far the chest turns with it (degrees), and how far the trunk leans, under a head that stays where it is (metres): hardly, or the operator would see their own neck.</summary>
    static float Turned(Vector3 shift) => Mathf.Asin(Mathf.Clamp(shift.z * 0.6f / Out, 0f, 0.6f)) * Mathf.Rad2Deg;
    static float Leant(Vector3 shift) => Mathf.Clamp(shift.z * 0.1f, 0f, 0.018f);

    /// <summary>Where the other shoulder goes with the chest that turns and leans, from where it is at rest.</summary>
    static Vector3 Along(float side, float turned, float leant)
    {
        var out_ = new Vector3(side * Out, 0f, 0f);
        return Quaternion.Euler(0f, turned, 0f) * out_ - out_ + new Vector3(0f, 0f, leant);
    }

    // ---------------------------------------------------------------- how they bend

    /// <summary>
    /// Where the elbow is between a shoulder and a wrist, with both halves of the arm as long as they are. aside: which way
    /// it points, swing: how far it is turned up from there about the line between the two (degrees), lifted: how much
    /// higher it has to be (metres).
    /// </summary>
    static Vector3 Elbow(Arm arm, Vector3 shoulder, Vector3 wrist, Vector3 aside, float swing, float lifted)
    {
        var way = wrist - shoulder;
        float a = arm.upperLength, b = arm.foreLength, far = Mathf.Clamp(way.magnitude, 0.08f, (a + b) * 0.9995f);
        way = way.normalized;
        float along = (far * far + a * a - b * b) / (2f * far), off = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        var pole = Quaternion.AngleAxis(swing * arm.side, way) * Vector3.ProjectOnPlane(aside, way).normalized;
        if (lifted > 0.0005f) pole = (pole * Mathf.Max(off, 0.01f) + Vector3.ProjectOnPlane(Vector3.up, way) * lifted).normalized;
        return shoulder + way * along + pole * off;
    }

    /// <summary>Which way an elbow points: out to its side and low, or behind an arm that hangs.</summary>
    Vector3 ElbowOut(Arm arm, Quaternion body, float up) =>
        body * Vector3.Slerp(new Vector3(arm.side * 0.45f, 0f, -1f), new Vector3(arm.side * elbowOut.x, elbowOut.y, elbowOut.z), up);

    /// <summary>
    /// Which way the forearm comes to a control with the elbow swung so far: the hand turns with the forearm, which puts the
    /// wrist somewhere else, which moves the elbow, so it is gone round a few times.
    /// </summary>
    Vector3 Come(Arm arm, in Grip grip, Vector3 point, Vector3 eyes, Quaternion body, float swing, out Vector3 shoulder, out Vector3 elbow, out Vector3 wrist, out Quaternion turn)
    {
        var rest = Shoulder(eyes, body, arm.side);
        var aside = ElbowOut(arm, body, 1f);
        var contact = grip.shape == HandShape.Press ? arm.skeleton.Pointing(PressPose) : arm.skeleton.Contact(grip);
        var come = (point - Elbow(arm, rest, point, aside, swing, 0f)).normalized;
        for (int i = 0; ; i++)
        {
            turn = Laid(arm, grip, come, body);
            wrist = point - turn * contact;
            shoulder = rest + Shift(arm, rest, wrist);
            elbow = Elbow(arm, shoulder, wrist, aside, swing, 0f);
            if (i == 3) return come;
            come = Vector3.Slerp(come, (wrist - elbow).normalized, 0.75f);
        }
    }

    /// <summary>The bones of an arm from the shoulder to the wrist.</summary>
    static void Sleeve(Arm arm, Vector3 from, Vector3 elbow, Vector3 wrist, Quaternion body)
    {
        // The way round it is in the model, whichever way it bends; and still so when it is as good as straight.
        var way = (wrist - from).normalized;
        var bent = Vector3.ProjectOnPlane(elbow - from, way) + body * new Vector3(arm.side * 0.03f, -0.02f, 0f);
        var bend = Vector3.Cross(bent, way).normalized;
        arm.shoulder.localPosition = arm.rest;
        arm.shoulder.position += from - arm.upper.position;
        Quaternion upper = Quaternion.LookRotation(elbow - from, bend), fore = Quaternion.LookRotation(wrist - elbow, bend);
        arm.upper.rotation = upper * arm.upperBind;
        arm.fore.SetPositionAndRotation(elbow, fore * arm.foreBind);
        // The cloth over the elbow bends half as far as the arm, so that it stays round.
        arm.elbow.SetPositionAndRotation(elbow, Quaternion.Slerp(upper, fore, 0.5f) * arm.elbowBind);
        arm.length = Vector3.Distance(from, elbow) + Vector3.Distance(elbow, wrist);
    }

    /// <summary>Where the wrist of an arm that hangs is, and how its hand is turned; the arms swing a little against the legs.</summary>
    (Vector3 wrist, Quaternion turn) Hanging(Arm arm, Vector3 head, Quaternion body)
    {
        float swung = trunk != null && trunk.Shown ? trunk.Striding * arm.side * 0.09f : 0f;
        return (Shoulder(head, body, arm.side) + body * (arm.along * 0.6f + new Vector3(arm.side * Mathf.Lerp(0.085f, -0.07f, arm.tucked), -0.585f + Mathf.Abs(swung) * 0.3f + arm.tucked * 0.04f, Mathf.Lerp(0.07f + swung, 0.24f, arm.tucked))),
            body * Quaternion.LookRotation(new Vector3(arm.side * -0.06f, -1f, 0.18f + swung), new Vector3(arm.side, 0f, 0.12f)));
    }

    /// <summary>Whether there is room for an arm to hang at the operator's side: a wall or a cabinet close by, and it is held in front instead.</summary>
    void Tuck(Arm arm, Vector3 head, Quaternion body, float dt)
    {
        var from = head + body * new Vector3(0f, -0.8f, Shoulders.z);
        const float needs = 0.34f;
        float free = Physics.SphereCast(from, 0.06f, body * new Vector3(arm.side, 0f, 0.1f), out var hit, needs - 0.06f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance + 0.06f : needs;
        arm.tucked = Mathf.MoveTowards(arm.tucked, Mathf.InverseLerp(needs, 0.22f, free), dt * 4f);
    }

    /// <summary>On its way up from the operator's side, or back down: close to the body first, then out over what is in front of it.</summary>
    Vector3 Rising(Vector3 low, Vector3 high, float k)
    {
        if (k >= 1f) return high;
        var over = Vector3.Lerp(low, high, 0.25f);
        over.y = Mathf.Max(low.y, high.y) + 0.06f;
        var at = Vector3.Lerp(Vector3.Lerp(low, over, k), Vector3.Lerp(over, high, k), k);
        if (k > 0.35f) at.y = Mathf.Max(at.y, Ground(at) + 0.05f);
        return at;
    }

    // ---------------------------------------------------------------- running

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var head = operatorView.Head;
        var body = operatorView.Body;
        var toBody = Quaternion.Inverse(body);

        // What a hand is wanted for. It stays up a moment after the eyes have left it, so it doesn't bob between two keys.
        var control = operatorView.Locked ? null : operatorView.HandOn;
        if (control != null) { last = control; lastAt = Time.time; }
        else if (last != null && last.isActiveAndEnabled && !last.Sealed && !operatorView.Locked && Time.time - lastAt < 0.22f && operatorView.HandFor(last)) control = last;
        if (control == null) chosenFor = null;
        bool holding = control != null && operatorView.Grabbed == control;
        touching = control;

        var grip = default(Grip);
        if (control != null)
        {
            // Made out once for each thing, for the body as it will be when it has turned to that, so that the hands don't change over on the way.
            if (control != chosenFor && (!holding || active.up <= 0f || active.held == null))
            {
                chosenFor = control;
                var to = Vector3.ProjectOnPlane(control.HandPoint - head, Vector3.up);
                var facing = to.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(to) : body;
                // The right hand by choice; the other one where that arm would lie in what stands beside the control, or over at
                // the left of the desk, where it would lie across everything in between, the control itself first of all.
                var off = head - operatorView.HomePosition;
                bool across = off.x * off.x + off.z * off.z < 0.36f && Vector3.Dot(to, operatorView.HomeRotation * Vector3.right) < -0.22f;
                active = InTheWay(right, control, head, facing) + (across ? 0.03f : 0f) > InTheWay(left, control, head, facing) + (active == left ? 0.004f : 0.01f) ? left : right;
            }
            grip = control.Grasp(head, active.side);
        }

        transform.SetPositionAndRotation(head + body * Shoulders, body);

        bool look = Shown || Time.time < lookUntil && control == null && !operatorView.Locked;
        lookedAt = Mathf.MoveTowards(lookedAt, look ? 1f : 0f, dt * (look ? 1.5f : 2.4f));
        bool bodied = trunk != null && !operatorView.Locked;
        if (trunk != null && trunk.Shown != bodied) trunk.Show(bodied);
        float depth = 0f, miss = 0f;
        // The chest turns with a shoulder that comes forward, and the other shoulder goes back.
        left.along = Along(-1f, -Turned(right.shift), Leant(right.shift));
        right.along = Along(1f, Turned(left.shift), Leant(left.shift));
        foreach (var arm in new[] { left, right })
        {
            bool reaching = control != null && arm == active;
            bool lookedUpon = look && (Given == null && GivenLeft == null || (arm == right ? Given : GivenLeft) != null);
            // Quick to a control; slow when they are only held up to be looked at.
            float takes = reaching ? comes.x : lookedUpon ? 0.67f : lookedAt > 0f ? 0.42f : comes.y;
            arm.up = Mathf.MoveTowards(arm.up, reaching || lookedUpon ? 1f : 0f, dt / takes);
            Fold(arm, arm.up <= 0f && !bodied);
            Tuck(arm, head, body, dt);
            if (arm.up > 0f) { Solve(arm, reaching, holding && reaching, control, grip, head, body, dt, ref miss, ref depth); continue; }
            // It hangs, and begins afresh from there the next time.
            arm.shift = Vector3.zero;
            if (bodied) Hang(arm, head, body, dt);
            arm.started = false;
            arm.hold = arm.raised = arm.lifted = arm.drawnBack = arm.regrip = arm.stuck = 0f;
            arm.held = null;
            arm.laidFor = null;
            arm.grasp.Drop();
        }
        bool drawn = bodied || left.up > 0f || right.up > 0f;
        foreach (var smr in skins) smr.enabled = drawn;
        if (bodied) trunk.Pose(head, body, operatorView.Feet, Shoulder(head, body, -1f) + body * (left.along + left.shift), Shoulder(head, body, 1f) + body * (right.along + right.shift), Turned(left.shift) - Turned(right.shift), Mathf.Max(Leant(left.shift), Leant(right.shift)), dt);
        Fit = (miss, depth);
    }

    /// <summary>An arm with nothing to do.</summary>
    void Hang(Arm arm, Vector3 head, Quaternion body, float dt)
    {
        var (wrist, turn) = Hanging(arm, head, body);
        var shoulder = Shoulder(head, body, arm.side) + body * arm.along;
        Sleeve(arm, shoulder, Elbow(arm, shoulder, wrist, ElbowOut(arm, body, 0f), 0f, 0f), wrist, body);
        arm.hand.rotation = turn * arm.handBind;
        Twist(arm);
        RestPose.CopyTo(arm.wanted, 0);
        Fingers(arm, 12f, dt);
    }

    /// <summary>The sleeve goes round with the hand at the cuff, and less and less up to the elbow, each bone a little more than the last: one alone would wring it narrow.</summary>
    static void Twist(Arm arm)
    {
        for (int i = 0; i < arm.twists.Length; i++) arm.twists[i].localRotation = arm.twistBinds[i];
        var axis = (arm.hand.position - arm.fore.position).normalized;
        var thumbward = Vector3.ProjectOnPlane(arm.hand.rotation * Quaternion.Inverse(arm.handBind) * Vector3.up, axis);
        var bound = Vector3.ProjectOnPlane(arm.fore.rotation * arm.handUp, axis);
        if (thumbward.sqrMagnitude < 0.01f || bound.sqrMagnitude < 0.01f) return;
        float round = Mathf.Clamp(Vector3.SignedAngle(bound, thumbward, axis), -120f, 120f) * 0.95f;
        for (int i = 0; i < arm.twists.Length; i++) arm.twists[i].rotation = Quaternion.AngleAxis(round * (i + 1f) / arm.twists.Length, axis) * arm.twists[i].rotation;
    }

    /// <summary>How badly this arm would lie with its hand on a control, at the best it can do.</summary>
    float InTheWay(Arm arm, PanelControl control, Vector3 eyes, Quaternion body)
    {
        var grip = control.Grasp(eyes, arm.side);
        Lie(arm, grip, grip.centre, eyes, body, out float deep, out float bent);
        // A hand that has to bend round to it is the worse one too.
        return deep + Mathf.Max(0f, bent - 14f) * 0.002f;
    }

    void Solve(Arm arm, bool reaching, bool holding, PanelControl control, in Grip grip, Vector3 head, Quaternion body, float dt, ref float miss, ref float depth)
    {
        var toBody = Quaternion.Inverse(body);
        Vector3 point = grip.centre, outward = grip.outward;
        // A fingertip is brought to where it goes; anything else is taken hold of, once the hand is there.
        bool grips = reaching && grip.shape != HandShape.Press;
        bool flat = reaching && outward.y > 0.5f;
        if (!grips)
        {
            // A pointing finger is out before it arrives.
            var rests = !reaching && lookedAt > 0f ? (arm == right ? Lies : LiesLeft) ?? RestPose : RestPose;
            for (int i = 0; i < HandSkeleton.Angles; i++) arm.wanted[i] = Mathf.Lerp(rests[i], PressPose[i], reaching ? holding ? 1f : 0.9f : lookedAt > 0f ? Points : 0f);
            if (!reaching || !holding) Fingers(arm, 12f, dt);
            arm.grasp.Drop();
        }

        Vector3 goal, fingers, back;
        if (reaching)
        {
            // Tried out a few times a second: it is a good many ways to lie an arm.
            if (arm.laidFor != control || Time.time > arm.laidAt + 0.1f)
            {
                arm.laidFor = control;
                arm.laidAt = Time.time;
                arm.swingTo = Lie(arm, grip, point, head, body, out _, out _);
                if (!arm.started) { arm.swing = arm.swingTo; arm.swingVelocity = 0f; }
            }
            arm.swing = Mathf.SmoothDamp(arm.swing, arm.swingTo, ref arm.swingVelocity, 0.09f, 900f, dt);
            var come = Come(arm, grip, point, head, body, arm.swing, out _, out _, out _, out _);
            if (grips)
            {
                var easiest = arm.skeleton.Turn(grip, come, body);
                // What is pinched brings the hand round by itself.
                if (grip.shape != HandShape.Pinch && (holding || arm.hold > 0.5f)) easiest = control.HandTurn * easiest;
                fingers = easiest * Vector3.forward;
                back = easiest * Vector3.up;
            }
            else
            {
                fingers = Vector3.Slerp(come, -outward, flat ? Dips : Pokes);
                back = Back(outward, body);
            }
            // It waits off to where it comes from: over a ball or a bar with the palm, outside a wheel's rim, before anything else.
            var home = Vector3.ProjectOnPlane(-come, outward).normalized;
            var off = grip.shape switch
            {
                HandShape.Rim => outward * hover.x + grip.spoke.normalized * (hover.y + grip.radius),
                HandShape.Ball or HandShape.Fist => back.normalized * (hover.x + 0.01f) + home * (hover.y * 0.4f),
                _ => outward * hover.x + home * hover.y,
            };
            goal = point + (holding ? Vector3.zero : off);
        }
        else
        {
            // Let down: from wherever it was.
            goal = arm.started ? head + body * arm.at : Hanging(arm, head, body).wrist;
            fingers = body * arm.turn * Vector3.forward;
            back = body * arm.turn * Vector3.up;
            if (lookedAt > 0.001f)
            {
                // Up in front of the face, below what is on the monitor, and turned over slowly.
                var view = operatorView.transform.rotation;
                float over = Mathf.Sin(Time.time * 0.9f + arm.side * 0.4f) * 24f;
                goal = operatorView.transform.position + view * new Vector3(arm.side * 0.135f, -0.15f + 0.012f * Mathf.Sin(Time.time * 1.3f + arm.side), 0.43f);
                fingers = view * new Vector3(-arm.side * 0.3f, 0.75f, 0.6f);
                back = view * Quaternion.AngleAxis(over * arm.side, Vector3.up) * new Vector3(arm.side * 0.25f, 0.5f, -0.85f);
                if ((arm == right ? Given : GivenLeft) is var (held, way, up))
                {
                    goal = held;
                    fingers = way;
                    back = up;
                }
                arm.swingTo = 0f;
            }
            arm.swing = Mathf.SmoothDamp(arm.swing, arm.swingTo, ref arm.swingVelocity, 0.09f, 900f, dt);
        }

        // Hand over hand: where a wheel or a knob would have it somewhere else at once, it lets go, goes there and takes hold again.
        var goalTurn = Quaternion.LookRotation(fingers, back);
        if (grips && holding && arm.held == control && arm.hold >= 1f)
        {
            bool round = grip.shape == HandShape.Rim && Vector3.Distance(point, arm.heldAt) > grip.spoke.magnitude * 0.45f, back_ = grip.shape == HandShape.Knob && Quaternion.Angle(goalTurn, arm.heldTurn) > 30f;
            if (round || back_)
            {
                arm.regrip = 1f;
                arm.from = toBody * (arm.heldAt - head);
                arm.fromTurn = arm.turn;
            }
        }
        else arm.regrip = 0f;
        arm.held = holding ? control : null;
        arm.heldAt = point;
        arm.heldTurn = goalTurn;

        // The hand travels in the body's space, up and over what is in its way.
        var local = toBody * (goal - head);
        if (!arm.started) { arm.at = local; arm.velocity = Vector3.zero; arm.started = arm.fresh = true; arm.turn = toBody * Quaternion.LookRotation(fingers, back); }
        arm.at = Vector3.SmoothDamp(arm.at, local, ref arm.velocity, reaching ? reachTime : Lag, 12f, dt);
        arm.hold = Mathf.MoveTowards(arm.hold, holding ? 1f : 0f, dt / (holding ? 0.07f : 0.12f));
        var at = head + body * arm.at;
        if (reaching)
        {
            // Higher the further it still has to go, and never lower than what is under it or just ahead.
            float left = Vector3.ProjectOnPlane(goal - at, Vector3.up).magnitude;
            float over = Mathf.Max(Ground(at), Ground(Vector3.MoveTowards(at, goal, 0.11f))) + 0.035f;
            float lift = Mathf.Max(0f, over - at.y) * Mathf.InverseLerp(0.01f, 0.06f, left + (reaching && !holding ? 0.05f : 0f));
            arm.raised = Mathf.Max(lift, Mathf.MoveTowards(arm.raised, Mathf.Min(0.07f, left * 0.28f), dt * 0.9f));
        }
        else arm.raised = Mathf.MoveTowards(arm.raised, 0f, dt * 0.6f);
        at += Vector3.up * (arm.raised * (1f - arm.hold));
        // On its way from one thing to the next, never on the far side of what stands between: it is drawn back towards the eyes, past the front of it.
        float before = reaching && arm.hold < 1f ? Before(head, at) : 0f;
        arm.drawnBack = Mathf.MoveTowards(arm.drawnBack, before, dt * (before > arm.drawnBack ? 9f : 1.2f));
        at -= (at - head).normalized * (arm.drawnBack * (1f - arm.hold));
        if (Tremble > 0.001f)
        {
            float t = Time.time * 11f + arm.side * 31f, much = 0.0055f * Tremble * (1f - arm.hold);
            at += new Vector3(Mathf.PerlinNoise(t, 1.3f) - 0.5f, Mathf.PerlinNoise(t, 7.9f) - 0.5f, Mathf.PerlinNoise(t, 13.1f) - 0.5f) * (2f * much);
        }
        // A button is pressed where its cap really is, which isn't quite where it was aimed at.
        var spot = point;
        var face = outward;
        if (reaching && !grips)
        {
            var skin = GripSurface.Of(grip.part);
            if (skin != null)
            {
                var part = grip.part;
                var back_ = Quaternion.Inverse(part.rotation);
                skin.Focus(back_ * (point - part.position), 0.04f);
                if (skin.Meet(back_ * (point + outward * 0.025f - part.position), back_ * -outward, HandSkeleton.Fingertip, 0.045f, out var on, out var out_))
                {
                    spot = part.position + part.rotation * on;
                    face = part.rotation * out_;
                }
            }
        }
        if (reaching) at = Vector3.Lerp(at, spot, arm.hold);
        if (reaching && !grips) at += face * HandSkeleton.Fingertip;

        // Turned to it, with the wrist tipped up as far as it needs to be to clear the desk.
        arm.turn = Quaternion.Slerp(arm.turn, toBody * goalTurn, 1f - Mathf.Exp(-(reaching ? 15f : 9f) * dt));
        if (arm.regrip > 0f)
        {
            arm.regrip = Mathf.Max(0f, arm.regrip - dt / 0.26f);
            float k = Mathf.SmoothStep(1f, 0f, arm.regrip);
            var clear = grip.shape == HandShape.Rim ? (outward * 0.5f + grip.spoke.normalized).normalized * 0.03f : outward * 0.012f;
            at = Vector3.Lerp(head + body * arm.from, point, k) + clear * Mathf.Sin(k * Mathf.PI);
            arm.turn = Quaternion.Slerp(arm.fromTurn, toBody * goalTurn, k);
        }
        var turn = body * arm.turn;
        var contact = grips ? arm.skeleton.Contact(grip) : reaching ? arm.skeleton.Pointing(PressPose) : Quaternion.Inverse(arm.hand.rotation * Quaternion.Inverse(arm.handBind)) * (arm.indexTip.position - arm.hand.position);
        if (reaching && outward.y > 0.5f)
            for (int i = 0; i < 4; i++)
            {
                var root = at - turn * contact;
                float under = Mathf.Max(Ground(root), Ground(root + turn * Vector3.forward * 0.05f));
                if (root.y > under + 0.036f) break;
                turn = Quaternion.AngleAxis(9f, turn * Vector3.right) * turn;
            }

        if (!reaching && AtWrist && (arm == right ? Given : GivenLeft) != null) contact = Vector3.zero;
        // Where on the hand that is changes with what it is at: not all at once, unless it has hold of it.
        arm.contact = arm.fresh ? contact : Vector3.Lerp(arm.contact, contact, 1f - Mathf.Exp(-14f * dt));
        arm.fresh = false;

        var wrist = at - turn * Vector3.Lerp(arm.contact, contact, arm.hold);
        // Up from the operator's side, and back down to it.
        if (arm.up < 1f)
        {
            float k = Mathf.SmoothStep(0f, 1f, arm.up);
            var (low, lowTurn) = Hanging(arm, head, body);
            wrist = Rising(low, wrist, k);
            turn = Quaternion.Slerp(lowTurn, turn, Mathf.Clamp01(k * 1.4f));
        }
        // The shoulder comes with a hand that goes further than the arm is long, and the elbow is where it has to be between the two, up over what it would be in.
        var rest = Shoulder(head, body, arm.side) + body * arm.along;
        var shift = toBody * Shift(arm, rest, wrist);
        arm.shift = arm.hold >= 1f || shift.sqrMagnitude > arm.shift.sqrMagnitude ? shift : Vector3.Lerp(arm.shift, shift, 1f - Mathf.Exp(-14f * dt));
        var shoulder = rest + body * arm.shift;
        var aside = ElbowOut(arm, body, Mathf.SmoothStep(0f, 1f, arm.up));
        var elbow = Elbow(arm, shoulder, wrist, aside, arm.swing * arm.up, 0f);
        float deep = reaching ? Depth(shoulder, elbow, wrist) : 0f;
        arm.lifted = Mathf.MoveTowards(arm.lifted, deep, dt * (deep > arm.lifted ? 5f : 0.4f));
        if (arm.lifted > 0.0005f)
        {
            elbow = Elbow(arm, shoulder, wrist, aside, arm.swing * arm.up, arm.lifted);
            if (reaching) depth = Mathf.Max(depth, Depth(shoulder, elbow, wrist));
        }
        Sleeve(arm, shoulder, elbow, wrist, body);
        arm.hand.rotation = turn * arm.handBind;
        float pressed = 0f;
        if (grips) Grasp(arm, grip, turn, contact, Quaternion.Angle(arm.turn, toBody * goalTurn), holding, dt);
        else if (reaching && holding)
        {
            // The pad flat on the button, wherever that has gone.
            pressed = arm.skeleton.Point(spot, face, arm.hand.position, turn, arm.wanted, PressPose);
            arm.stuck = arm.hold < 1f ? 0f : Mathf.MoveTowards(arm.stuck, 1f, dt / 0.08f);
            Fingers(arm, 26f, dt, arm.stuck);
        }

        Twist(arm);
        if (reaching && holding)
        {
            miss = grips ? Vector3.Distance(arm.hand.position + turn * contact, point) : pressed;
            inHand = grip;
            inHandTurn = turn;
        }
    }

    /// <summary>
    /// The fingers on what the hand is at: open round it while it waits, each just off its own place; on their places when it
    /// has hold; and from then on wherever those places go, however the hand and the control move against each other.
    /// </summary>
    void Grasp(Arm arm, in Grip grip, Quaternion turn, Vector3 contact, float turning, bool holding, float dt)
    {
        var grasp = arm.grasp;
        var wrist = arm.hand.position;
        if (grip.part == null || GripSurface.Of(grip.part) == null)
        {
            // A model that can't be read: on its shape and size.
            arm.skeleton.Close(grip, wrist, turn, holding, arm.wanted);
            Fingers(arm, holding ? 26f : 14f, dt);
            return;
        }
        bool ready = grasp.ready && grasp.part == grip.part && grasp.shape == grip.shape;
        if (!holding)
        {
            // Planned for the hand as it will lie, as soon as it has about turned to it.
            if ((!ready || Time.time > arm.planned + 0.25f && Apart(grasp, grip.part, grip.centre - turn * contact, turn) > 1.6f) && turning < 12f && arm.hold <= 0f) Planned(arm, grip, grip.centre - turn * contact, turn);
            else if (ready) Planned(arm);
            else arm.skeleton.Close(grip, wrist, turn, false, arm.wanted);
            if (grasp.ready && grasp.part == grip.part) grasp.open.CopyTo(arm.wanted, 0);
            float loose = Loose(grip.shape);
            for (int i = 0; i < HandSkeleton.Angles; i++) arm.wanted[i] = Mathf.Lerp(arm.wanted[i], LoosePose[i], loose);
            arm.stuck = 0f;
            arm.taken = false;
            Fingers(arm, 14f, dt);
            return;
        }
        if (!ready) Planned(arm, grip, grip.centre - turn * contact, turn);
        if (arm.regrip > 0f)
        {
            float open = Mathf.Clamp01(1.7f * Mathf.Sin(Mathf.SmoothStep(1f, 0f, arm.regrip) * Mathf.PI));
            for (int i = 0; i < HandSkeleton.Angles; i++) arm.wanted[i] = Mathf.Lerp(grasp.closed[i], grasp.open[i], open);
            arm.stuck = 0f;
            arm.taken = false;
            grasp.Release();
            Fingers(arm, 40f, dt);
            return;
        }
        if (!arm.taken && arm.hold >= 1f && turning < 2f)
        {
            // Now it is there: seen to once more, for how the hand really came to lie.
            arm.taken = true;
            if (Apart(grasp, grip.part, wrist, turn) > 0.35f) Planned(arm, grip, wrist, turn);
        }
        Planned(arm);
        arm.skeleton.Follow(grasp, grip.slips, arm.stuck >= 1f, wrist, turn, dt, arm.wanted);
        arm.stuck = arm.taken && grasp.Planned ? Mathf.MoveTowards(arm.stuck, 1f, dt / 0.12f) : 0f;
        Fingers(arm, 26f, dt, arm.stuck);
    }

    /// <summary>For tests: whether the hand is on its way to where it takes hold, for the first time or again.</summary>
    public bool Taking => active.regrip > 0f || active.stuck < 1f;
    /// <summary>The longest that a frame of the last plan took, for tests (milliseconds).</summary>
    public float PlanTook { get; private set; }
    public Fingerhold Holds => active.grasp;
    /// <summary>The hand that is out, for tests: its bones, its pose, and where it is (z along the fingers, y out of its back).</summary>
    public (HandSkeleton bones, float[] pose, Vector3 wrist, Quaternion turn) Hand => (active.skeleton, active.curl, active.hand.position, active.hand.rotation * Quaternion.Inverse(active.handBind));

    void Planned(Arm arm, in Grip grip, Vector3 wrist, Quaternion turn)
    {
        float t = Time.realtimeSinceStartup;
        arm.skeleton.Begin(grip, wrist, turn, arm.grasp);
        arm.planned = Time.time;
        PlanTook = (Time.realtimeSinceStartup - t) * 1000f;
    }

    /// <summary>The next bit of a plan: one finger in a frame.</summary>
    void Planned(Arm arm)
    {
        if (arm.grasp.Planned) return;
        float t = Time.realtimeSinceStartup;
        arm.skeleton.More(arm.grasp);
        PlanTook = Mathf.Max(PlanTook, (Time.realtimeSinceStartup - t) * 1000f);
    }

    /// <summary>How differently the hand lies to a part from when its hold was planned: 1 for a centimetre, or for ten degrees.</summary>
    static float Apart(Fingerhold grasp, Transform part, Vector3 wrist, Quaternion turn)
    {
        var back = Quaternion.Inverse(part.rotation);
        return Vector3.Distance(back * (wrist - part.position), grasp.wrist) * 100f + Quaternion.Angle(back * turn, grasp.turn) * 0.1f;
    }

    /// <summary>For tests: how far each finger of the hand that holds something is from it, thumb first (metres; less than nothing: in it).</summary>
    public float[] Fingertips => inHand.shape == HandShape.Press ? null : active.skeleton.Gaps(inHand, active.hand.position, inHandTurn, active.curl);
    Grip inHand;
    Quaternion inHandTurn = Quaternion.identity;

    /// <summary>Moves the fingers on towards the pose that is wanted of them.</summary>
    static void Fingers(Arm arm, float quick, float dt, float stuck = 0f)
    {
        float k = Mathf.Max(1f - Mathf.Exp(-quick * dt), stuck);
        for (int i = 0; i < HandSkeleton.Angles; i++) arm.curl[i] = Mathf.Lerp(arm.curl[i], arm.wanted[i], k);
        for (int i = 0; i < 15; i++)
        {
            var j = arm.joints[i];
            var closing = Quaternion.AngleAxis(arm.curl[i], j.axis);
            if (i % 3 == 0) closing = Quaternion.AngleAxis(arm.curl[15 + i / 3] * arm.side, j.asideAxis) * closing;
            j.bone.localRotation = closing * j.bind;
        }
    }

    // ---------------------------------------------------------------- keeping clear

    /// <summary>Where the back of a pointing hand is: up, but at something overhead towards the face.</summary>
    static Vector3 Back(Vector3 outward, Quaternion body) => outward.y > 0.5f ? outward : outward.y < -0.5f ? body * Vector3.back : Vector3.up;

    /// <summary>How the hand lies on something for a forearm that comes this way: z along the fingers, y out of its back.</summary>
    static Quaternion Laid(Arm arm, in Grip grip, Vector3 come, Quaternion body)
    {
        if (grip.shape != HandShape.Press) return arm.skeleton.Turn(grip, come, body, true);
        bool flat = grip.outward.y > 0.5f;
        return Quaternion.LookRotation(Vector3.Slerp(come, -grip.outward, flat ? Dips : Pokes), Back(grip.outward, body));
    }

    /// <summary>
    /// How far the elbow is swung for something the hand is at (degrees): not at all, or whatever is nearest to that with the
    /// sleeve clear of what stands about and the wrist not bent. Tries the arm as it would really lie.
    /// deep: how far the sleeve still is in something; bent: how far the wrist is bent (degrees).
    /// </summary>
    float Lie(Arm arm, in Grip grip, Vector3 point, Vector3 eyes, Quaternion body, out float deep, out float bent)
    {
        float least = float.MaxValue, best = 0f;
        deep = bent = 0f;
        for (int i = -5; i <= 5; i++)
        {
            float swing = i * 14f;
            Come(arm, grip, point, eyes, body, swing, out var shoulder, out var elbow, out var wrist, out var turn);
            float into = Depth(shoulder, elbow, wrist) + Beside(elbow, wrist), wrung = Vector3.Angle(turn * Vector3.forward, wrist - elbow);
            float cost = into * 60f + Mathf.Abs(i) * 0.05f + Mathf.Abs(swing - arm.swing) * (arm.started ? 0.002f : 0f) + Mathf.Max(0f, wrung - 12f) * 0.012f;
            if (cost >= least) continue;
            least = cost;
            best = swing;
            deep = into;
            bent = wrung;
        }
        return best;
    }

    readonly Collider[] beside = new Collider[8];

    /// <summary>Whether the upper half of a forearm would be in something that stands there: a post, a cabinet, a wall.</summary>
    float Beside(Vector3 elbow, Vector3 wrist)
    {
        int n = Physics.OverlapCapsuleNonAlloc(elbow, Vector3.Lerp(elbow, wrist, 0.5f), sleeve * 0.8f, beside, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (touching == null || !beside[i].transform.IsChildOf(touching.transform)) return 0.03f;
        return 0f;
    }

    /// <summary>How far the sleeve is into what is under it, at the worst place along it: from a little above the elbow to the wrist, and under both edges of the forearm.</summary>
    float Depth(Vector3 shoulder, Vector3 elbow, Vector3 wrist)
    {
        float worst = 0f;
        for (int i = 0; i < 7; i++)
        {
            var p = i < 2 ? Vector3.Lerp(elbow, shoulder, 0.14f * (i + 1)) : Vector3.Lerp(elbow, wrist, 0.2f * (i - 1) - 0.03f);
            worst = Mathf.Max(worst, Ground(p) + sleeve * (i < 5 ? 1f : 0.82f) - p.y);
        }
        // Rounder there, so it reaches less far down.
        var aside = Vector3.Cross(Vector3.up, wrist - elbow).normalized * (sleeve * 0.95f);
        for (int i = 0; i < 6; i++)
        {
            var p = Vector3.Lerp(elbow, wrist, 0.05f + 0.35f * (i / 2)) + (i % 2 == 0 ? aside : -aside);
            worst = Mathf.Max(worst, Ground(p) + sleeve * 0.3f - p.y);
        }
        return Mathf.Max(0f, worst);
    }

    /// <summary>How far a hand has to come back towards the eyes to be on this side of whatever is between them (metres).</summary>
    float Before(Vector3 eyes, Vector3 at)
    {
        var to = at - eyes;
        float far = to.magnitude, nearest = far + 0.03f;
        int n = Physics.RaycastNonAlloc(eyes, to / far, hits, nearest, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (hits[i].distance < nearest && (touching == null || !hits[i].collider.transform.IsChildOf(touching.transform))) nearest = hits[i].distance;
        return nearest > far ? 0f : Mathf.Min(far - nearest + 0.09f, far - 0.2f);
    }

    /// <summary>The height of whatever is under a point, or that it is a little way into; the control the hand is for doesn't count.</summary>
    float Ground(Vector3 p)
    {
        // Overhead, what is above the arm isn't under it.
        float above = p.y > 1.35f ? 0.08f : 0.3f;
        int n = Physics.RaycastNonAlloc(p + Vector3.up * above, Vector3.down, hits, above + 0.3f, ~0, QueryTriggerInteraction.Ignore);
        float top = -10f;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].point.y <= top) continue;
            if (touching != null && hits[i].collider.transform.IsChildOf(touching.transform)) continue;
            top = hits[i].point.y;
        }
        return top;
    }
}
