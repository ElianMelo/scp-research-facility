using UnityEngine;

/// <summary>
/// The operator's arms, in the sleeves of a lab coat. They hang from real shoulders, a hand's breadth
/// under the head and as long as an arm is, so what can be reached is what a person standing there and
/// leaning in could reach. The lean is the body's (OperatorInteraction.Head): the eyes don't go along, so the
/// sleeve is drawn from wherever is just out of their view, up to the elbow (Hang).
///
/// A hand goes up for the control in the middle of the view (the right hand for what is right of the body)
/// and waits just short of it with its fingers ready; when the control is grabbed it takes hold in the
/// way that control is held and rides along with it: the control says what there is to hold and how big it is
/// (PanelControl.Grasp), the hand comes to it the way that is easiest on the wrist, and the fingers close until
/// they meet it (HandSkeleton). Free hands rest out of sight.
///
/// Nothing goes through the furniture. Each frame the arm feels for what is under it (rays straight
/// down) and swings its elbow out, tips its wrist up and lifts its hand over whatever is there.
/// </summary>
[DefaultExecutionOrder(50)]
public class OperatorHands : MonoBehaviour
{
    [SerializeField] OperatorInteraction operatorView;
    [Tooltip("How far short of a control the hand waits, out from it and back towards the operator.")]
    [SerializeField] Vector2 hover = new Vector2(0.05f, 0.05f);
    [Tooltip("How thick the sleeve is: what the arm keeps clear of the desk.")]
    [SerializeField] float sleeve = 0.058f;
    [Tooltip("The bend past which a wrist doesn't go (degrees).")]
    [SerializeField] float wristLimit = 58f;
    [SerializeField] float reachTime = 0.085f;
    [Tooltip("At the desk, how far the elbow is out to its side, from hanging straight down (degrees).")]
    [SerializeField] float elbowOut = 66f;
    [Tooltip("At the desk, how far the wrist is from the shoulder: the less, the more the arm is bent (metres).")]
    [SerializeField] float bentTo = 0.45f;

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
        public Transform shoulder, upper, fore, twist, hand, indexTip;
        /// <summary>Which of the upper arm's own directions runs down it.</summary>
        public Vector3 down;
        public Joint[] joints;
        public HandSkeleton skeleton;
        public float upperLength, foreLength;
        // How each bone lay in the model: its rotation against the arm's own directions there.
        public Quaternion upperBind, foreBind, handBind, twistBind;
        /// <summary>The back of the hand as it lay in the model, seen from the forearm: there the sleeve isn't twisted.</summary>
        public Vector3 handUp;
        public readonly float[] curl = new float[HandSkeleton.Angles], wanted = new float[HandSkeleton.Angles];

        // Where it has got to, in the body's space so it comes round with the body.
        public Vector3 at, velocity;
        public Quaternion turn = Quaternion.identity;
        public float swivel, swivelVelocity, hold, raised;
        /// <summary>How far out the elbow is wanted at the desk (degrees), and when that was made out and for what.</summary>
        public float outTo, laidAt;
        public PanelControl laidFor;
        /// <summary>How far this shoulder has come forward (metres), and how the shoulder bone lies without that.</summary>
        public float forward, forwardVelocity;
        public Vector3 rest;
        public bool started;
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
    /// <summary>What a hand was last chosen for, and when.</summary>
    PanelControl chosenFor;
    float chosenAt;
    readonly RaycastHit[] hits = new RaycastHit[16];
    PanelControl touching;

    public void Configure(OperatorInteraction view) => operatorView = view;

    // Held up to be looked at: until when, how far up they are, and how they shake.
    float lookUntil, lookedAt;
    /// <summary>How badly the hands shake, 0 to 1: they do it on the way to a control, not once they have hold of it.</summary>
    public float Tremble { get; set; }
    /// <summary>How far up they are to be looked at, 0 to 1.</summary>
    public float LookedAt => lookedAt;

    /// <summary>They are held up for as long as this is set, whatever else is going on (Ending).</summary>
    public bool Shown { get; set; }

    /// <summary>The operator holds up both hands and looks at them, unless there is something for them to do.</summary>
    public void LookAtThem(float seconds) => lookUntil = Mathf.Max(lookUntil, Time.time + seconds);

    /// <summary>The hand that is out, for tests: how far its contact point is from where it should be, and how deep the arm is in anything.</summary>
    public (float miss, float depth) Fit { get; private set; }

    void Awake()
    {
        if (operatorView == null) operatorView = FindFirstObjectByType<OperatorInteraction>();
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
        left = MakeArm("L", -1f);
        right = MakeArm("R", 1f);
        active = right;
        enabled = operatorView != null && left != null && right != null;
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
            side = side, shoulder = Bone("shoulder." + s), upper = Bone("upper_arm." + s), fore = Bone("forearm." + s), twist = Bone("forearm_twist." + s), hand = Bone("hand." + s),
            indexTip = Bone("f_index.tip." + s),
        };
        var index1 = Bone("f_index.01." + s);
        var middle1 = Bone("f_middle.01." + s);
        var little1 = Bone("f_pinky.01." + s);
        if (arm.shoulder == null || arm.upper == null || arm.fore == null || arm.twist == null || arm.hand == null || arm.indexTip == null || index1 == null || middle1 == null || little1 == null) return null;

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
        // The sleeve over the upper arm is drawn out to the elbow by scaling that bone, which the forearm mustn't feel.
        var runs = arm.upper.InverseTransformDirection(b - a);
        arm.down = Mathf.Abs(runs.x) > Mathf.Abs(runs.y) && Mathf.Abs(runs.x) > Mathf.Abs(runs.z) ? Vector3.right : Mathf.Abs(runs.y) > Mathf.Abs(runs.z) ? Vector3.up : Vector3.forward;
        arm.fore.SetParent(arm.shoulder.parent, true);
        arm.twistBind = arm.twist.localRotation;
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

    // ---------------------------------------------------------------- the shoulders

    /// <summary>The middle of the shoulders from the eyes, in the body's own space, and how far out each one is.</summary>
    static readonly Vector3 Shoulders = new Vector3(0f, -0.27f, -0.05f);
    const float Out = 0.19f;
    /// <summary>How far a shoulder comes forward of itself, and what an arm spans from there to a control with a bend left in it.</summary>
    const float MostForward = 0.2f;
    static float Span(HandShape shape) => shape == HandShape.Press ? 0.71f : shape == HandShape.Pinch || shape == HandShape.Knob ? 0.665f : 0.65f;

    /// <summary>Where a shoulder is under a head, having come forward by so much.</summary>
    static Vector3 Shoulder(Vector3 head, Quaternion body, float side, float forward) =>
        head + body * (Shoulders + new Vector3(side * Out, -0.25f * Mathf.Max(0f, forward), forward));

    /// <summary>
    /// Where the sleeve is drawn from. The operator never sees their own shoulder: as far as it would come up into
    /// the view, for eyes that haven't leaned in with the body, it goes down and back instead.
    /// </summary>
    Vector3 Hang(Vector3 shoulder)
    {
        float h = operatorView.HalfView * Mathf.Deg2Rad;
        var inwards = operatorView.transform.rotation * new Vector3(0f, Mathf.Cos(h), Mathf.Sin(h));
        return shoulder - inwards * Mathf.Max(0f, Vector3.Dot(shoulder - operatorView.transform.position, inwards) + 0.125f);
    }

    /// <summary>The upper arm from where it hangs to an elbow, however far that is.</summary>
    void Sleeve(Arm arm, Vector3 elbow, Vector3 bend)
    {
        var from = Hang(arm.upper.position);
        arm.shoulder.position += from - arm.upper.position;
        arm.upper.rotation = Quaternion.LookRotation(elbow - from, bend) * arm.upperBind;
        float drawn = Vector3.Distance(from, elbow) / arm.upperLength;
        arm.upper.localScale = Vector3.one + arm.down * (drawn - 1f);
    }

    /// <summary>How far forward the shoulder comes for a point: only as far as the arm is short of it.</summary>
    static float Forward(Vector3 head, Quaternion body, float side, Vector3 point, HandShape shape) =>
        Mathf.Clamp(Vector3.Distance(Shoulder(head, body, side, 0f), point) - Span(shape) + 0.04f, 0f, MostForward);

    /// <summary>How far forward a shoulder can come for the sake of a bent arm: further than it does to reach something.</summary>
    const float MostBent = 0.235f;
    /// <summary>From the wrist to what the hand has hold of.</summary>
    const float HandLength = 0.135f;

    /// <summary>
    /// How far forward the shoulder comes for a point on the desk: until the arm has a good bend in it, with the elbow
    /// out to its side and the hand coming in from there. Then neither hides what the hand is at.
    /// </summary>
    static float Bent(Vector3 head, Quaternion body, float side, Vector3 point, float span)
    {
        var wrist = point - body * (Sideways(side) * HandLength);
        float forward = 0f;
        for (int i = 0; i < 4; i++) forward = Mathf.Clamp(forward + (Vector3.Distance(Shoulder(head, body, side, forward), wrist) - span) * 1.15f, 0f, MostBent);
        return forward;
    }

    /// <summary>About the way a forearm lies at the desk with its elbow out, in the body's own space.</summary>
    static Vector3 Sideways(float side) => new Vector3(-side * 0.72f, -0.12f, 0.68f);

    /// <summary>What a hand is still short of a point by with the shoulder brought forward: what the body has to lean in for.</summary>
    public static float Short(Vector3 head, Quaternion body, Vector3 point, HandShape shape, float side = 0f)
    {
        if (side == 0f) side = Vector3.Dot(point - head, body * Vector3.right) > -0.06f ? 1f : -1f;
        float forward = Forward(head, body, side, point, shape);
        return Mathf.Max(0f, Vector3.Distance(Shoulder(head, body, side, forward), point) - Span(shape));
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
        bool holding = control != null && operatorView.Grabbed == control;
        touching = control;

        var point = Vector3.zero;
        var grip = default(Grip);
        if (control != null)
        {
            float x = (toBody * (control.HandPoint - head)).x;
            // The right hand by choice; a dead band, so that it doesn't change hands on the spot.
            if (!holding && active.hold < 0.2f && (control != chosenFor || Time.time > chosenAt + 0.15f))
            {
                chosenFor = control;
                chosenAt = Time.time;
                var was = active;
                active = x > (active == right ? -0.09f : -0.03f) ? right : left;
                // The other one when this arm would lie across the corner of the desk, or in what stands beside the control.
                var other = active == right ? left : right;
                if (InTheWay(active, control, head, body) > InTheWay(other, control, head, body) + (other == was ? 0.003f : 0.01f)) active = other;
            }
            grip = control.Grasp(head, active.side);
            point = grip.centre;
            operatorView.HandSide = grip.outward.y > 0.5f ? active.side : 0f;
        }

        // The shoulders: under the head, the one that reaches coming forward and the other going back.
        transform.SetPositionAndRotation(head + body * Shoulders, body);
        foreach (var arm in new[] { left, right })
        {
            float want = 0f;
            if (control != null && arm == active)
            {
                want = Forward(head, body, arm.side, point, control.Shape);
                if (grip.outward.y > 0.5f) want = Mathf.Max(want, Bent(head, body, arm.side, point, bentTo));
            }
            else if (control != null) want = -0.09f;
            arm.forward = Mathf.SmoothDamp(arm.forward, want, ref arm.forwardVelocity, 0.09f, 10f, dt);
            arm.shoulder.localPosition = arm.rest;
            arm.shoulder.position += Shoulder(head, body, arm.side, arm.forward) - arm.upper.position;
        }

        bool look = Shown || Time.time < lookUntil && control == null && !operatorView.Locked;
        lookedAt = Mathf.MoveTowards(lookedAt, look ? 1f : 0f, dt * (look ? 1.5f : 2.4f));
        float depth = 0f, miss = 0f;
        foreach (var arm in new[] { left, right })
        {
            bool reaching = control != null && arm == active;
            Solve(arm, reaching, holding && reaching, control, grip, head, body, dt, ref miss, ref depth);
        }
        Fit = (miss, depth);
    }

    /// <summary>How deep the sleeve of this arm would be in what it passes over with its hand on a control, at the best its elbow can do.</summary>
    float InTheWay(Arm arm, PanelControl control, Vector3 head, Quaternion body)
    {
        var grip = control.Grasp(head, arm.side);
        if (grip.outward.y > 0.5f)
        {
            float forward = Mathf.Max(Forward(head, body, arm.side, grip.centre, control.Shape), Bent(head, body, arm.side, grip.centre, bentTo));
            var from = Shoulder(head, body, arm.side, forward);
            // As it will be when the body has leaned in for it.
            from += Vector3.ProjectOnPlane(grip.centre - from, Vector3.up).normalized * Mathf.Clamp(Vector3.Distance(from, grip.centre) - 0.62f, 0f, 0.44f);
            float degrees = Lie(arm, grip, grip.centre, from, body, out float deep, out float bent);
            // An arm that has to straighten or can't get there is the worse one too, and so is a hand that has to bend round to it.
            return deep + Raised(degrees) * 0.0003f + Mathf.Max(0f, Vector3.Distance(from, grip.centre) - 0.66f) * 1.5f + Mathf.Max(0f, bent - 12f) * 0.002f;
        }
        var shoulder = Shoulder(head, body, arm.side, Forward(head, body, arm.side, grip.centre, control.Shape));
        var wrist = grip.centre + grip.outward * 0.15f;
        if (grip.shape != HandShape.Press) wrist = grip.centre - arm.skeleton.Turn(grip, (grip.centre - Elbowish(arm, shoulder, body)).normalized, body) * arm.skeleton.Contact(grip);
        var swing = Swings(arm, shoulder, ref wrist, body);
        float least = float.MaxValue;
        for (int i = 0; i <= 8 && least > 0f; i++) least = Mathf.Min(least, Depth(shoulder, swing.At(i * 13f), wrist));
        return least;
    }

    /// <summary>About where an elbow is before it is known: what a hand comes from.</summary>
    static Vector3 Elbowish(Arm arm, Vector3 shoulder, Quaternion body) => shoulder + body * new Vector3(arm.side * 0.07f, -0.24f, 0.06f);

    void Solve(Arm arm, bool reaching, bool holding, PanelControl control, in Grip grip, Vector3 head, Quaternion body, float dt, ref float miss, ref float depth)
    {
        var toBody = Quaternion.Inverse(body);
        Vector3 point = grip.centre, outward = grip.outward;
        // A fingertip is brought to where it goes; anything else is taken hold of, once the hand is there.
        bool grips = reaching && grip.shape != HandShape.Press;
        // On the desk the elbow goes out to its side and the hand comes in from there.
        bool flat = reaching && outward.y > 0.5f;
        if (!grips)
        {
            // A pointing finger is out before it arrives.
            for (int i = 0; i < HandSkeleton.Angles; i++) arm.wanted[i] = reaching ? Mathf.Lerp(RestPose[i], PressPose[i], holding ? 1f : 0.9f) : RestPose[i];
            if (!reaching || !holding) Fingers(arm, 12f, dt);
            arm.grasp.Drop();
        }

        var shoulder = arm.upper.position;
        Vector3 goal, fingers, back;
        if (reaching)
        {
            // From the elbow's side of things: how an arm would come at it.
            // While it waits short of something further off, it is the arm's lie there that counts.
            float waits = bentTo + 0.06f + HandLength;
            var there = !holding && (point - shoulder).magnitude > waits ? shoulder + (point - shoulder).normalized * waits : point;
            // Tried out a few times a second: it is a good many ways to lie an arm.
            if (flat && (arm.laidFor != control || Time.time > arm.laidAt + 0.1f))
            {
                arm.laidFor = control;
                arm.laidAt = Time.time;
                arm.outTo = Lie(arm, grip, there, shoulder, body, out _, out _);
            }
            var come = flat ? Coming(arm, grip, there, shoulder, body, arm.swivel, out _) : (point - Elbowish(arm, shoulder, body)).normalized;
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
                fingers = Vector3.Slerp(come, -outward, flat ? Dips : 0.72f);
                back = flat ? outward : Vector3.up;
            }
            // It waits off to where it comes from: over a ball or a bar with the palm, outside a wheel's rim, before anything else.
            var home = Vector3.ProjectOnPlane(shoulder - point, outward).normalized;
            var off = grip.shape switch
            {
                HandShape.Rim => outward * hover.x + grip.spoke.normalized * (hover.y + grip.radius),
                HandShape.Ball or HandShape.Fist => back.normalized * (hover.x + 0.01f) + home * (hover.y * 0.4f),
                _ => outward * hover.x + home * hover.y,
            };
            goal = point + (holding ? Vector3.zero : off);
            // No further than the arm goes with a bend still in it.
            float most = flat ? waits : (arm.upperLength + arm.foreLength) * 0.93f + 0.13f;
            if (!holding && (goal - shoulder).magnitude > most) goal = shoulder + (goal - shoulder).normalized * most;
        }
        else
        {
            // At the sides, or in the lap in the chair (an ending); let down out of sight when the head looks down for them, and back when it looks at the feet.
            float down = Mathf.InverseLerp(4f, 26f, operatorView.LookingDown), hang = operatorView.Locked ? 0f : 1f;
            float swing = Mathf.Sin(operatorView.Stride * Mathf.PI) * arm.side * 0.13f * operatorView.Pace;
            var lap = Vector3.Lerp(new Vector3(arm.side * 0.17f, -0.65f, 0.27f), new Vector3(arm.side * 0.25f, -0.82f, 0f), down);
            var hung = new Vector3(arm.side * 0.24f, -0.86f, 0.03f + swing - 0.4f * Mathf.InverseLerp(38f, 66f, operatorView.LookingDown));
            goal = head + body * Vector3.Lerp(lap, hung, hang);
            fingers = body * Vector3.Slerp(new Vector3(-arm.side * 0.25f, -0.3f, 0.9f), new Vector3(0f, -1f, 0.15f), Mathf.Max(hang, down));
            back = body * Vector3.Slerp(new Vector3(arm.side * 0.5f, 0.85f, 0f), new Vector3(arm.side, 0f, 0.1f), Mathf.Max(hang, down));
            if (lookedAt > 0.001f)
            {
                // Up in front of the face, below what is on the monitor, and turned over slowly.
                var view = operatorView.transform.rotation;
                float k = Mathf.SmoothStep(0f, 1f, lookedAt), over = Mathf.Sin(Time.time * 0.9f + arm.side * 0.4f) * 24f;
                goal = Vector3.Lerp(goal, operatorView.transform.position + view * new Vector3(arm.side * 0.135f, -0.15f + 0.012f * Mathf.Sin(Time.time * 1.3f + arm.side), 0.43f), k);
                fingers = Vector3.Slerp(fingers, view * new Vector3(-arm.side * 0.3f, 0.75f, 0.6f), k);
                back = Vector3.Slerp(back, view * Quaternion.AngleAxis(over * arm.side, Vector3.up) * new Vector3(arm.side * 0.25f, 0.5f, -0.85f), k);
            }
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
        if (!arm.started) { arm.at = local; arm.started = true; arm.turn = toBody * Quaternion.LookRotation(fingers, back); }
        arm.at = Vector3.SmoothDamp(arm.at, local, ref arm.velocity, reaching ? reachTime : 0.16f, 12f, dt);
        arm.hold = Mathf.MoveTowards(arm.hold, holding ? 1f : 0f, dt / (holding ? 0.07f : 0.12f));
        var at = head + body * arm.at;
        if (reaching || arm.at.z > 0.4f)
        {
            // Higher the further it still has to go, and never lower than what is under it or just ahead.
            float left = Vector3.ProjectOnPlane(goal - at, Vector3.up).magnitude;
            float over = Mathf.Max(Ground(at), Ground(Vector3.MoveTowards(at, goal, 0.11f))) + 0.035f;
            float lift = Mathf.Max(0f, over - at.y) * Mathf.InverseLerp(0.01f, 0.06f, left + (reaching && !holding ? 0.05f : 0f));
            arm.raised = Mathf.Max(lift, Mathf.MoveTowards(arm.raised, Mathf.Min(0.07f, left * 0.28f), dt * 0.9f));
        }
        else arm.raised = Mathf.MoveTowards(arm.raised, 0f, dt * 0.6f);
        at += Vector3.up * (arm.raised * (1f - arm.hold));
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

        // The arm, and again for where a wrist that won't bend that far leaves the hand.
        for (int pass = 0; pass < 3; pass++)
        {
            var wrist = at - turn * contact;
            var elbow = Elbow(arm, shoulder, ref wrist, body, reaching, flat, flat ? arm.outTo : 0f, pass == 0, dt, out float deep);
            if (reaching) depth = Mathf.Max(depth, deep);
            var bend = Bend(shoulder, elbow, wrist);
            // The same way round as in the model, whichever way the elbow has swung.
            Sleeve(arm, elbow, bend);
            arm.fore.SetPositionAndRotation(elbow, Quaternion.LookRotation(wrist - elbow, bend) * arm.foreBind);
            var straight = (wrist - elbow).normalized;
            float off = Vector3.Angle(straight, turn * Vector3.forward);
            // What is held stays in the hand as it was taken for a little longer than a wrist is comfortable.
            float limit = wristLimit + (grips ? 10f : 0f);
            if (off > limit && pass < 2) turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(turn * Vector3.forward, straight), 1f - limit / off) * turn;
        }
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

        // The cuff goes round with the hand, the rest of the sleeve less and less.
        arm.twist.localRotation = arm.twistBind;
        var axis = (arm.hand.position - arm.fore.position).normalized;
        var thumbward = Vector3.ProjectOnPlane(arm.hand.rotation * Quaternion.Inverse(arm.handBind) * Vector3.up, axis);
        var bound = Vector3.ProjectOnPlane(arm.fore.rotation * arm.handUp, axis);
        if (thumbward.sqrMagnitude > 0.01f && bound.sqrMagnitude > 0.01f)
            arm.twist.rotation = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(bound, thumbward, axis), -110f, 110f) * 0.9f, axis) * arm.twist.rotation;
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

    /// <summary>
    /// The way the forearm comes at something on the desk with the elbow this far out: the hand goes on in the same
    /// line, so it is the arm that bends round what the hand is at and not the wrist.
    /// </summary>
    static Vector3 Coming(Arm arm, in Grip grip, Vector3 point, Vector3 shoulder, Quaternion body, float degrees, out Vector3 wrist)
    {
        // How much the hand is tipped down to it, for its shape: a finger a little, a pinch from well above.
        float tipped = grip.shape == HandShape.Press ? Dips : grip.shape == HandShape.Pinch || grip.shape == HandShape.Knob ? 0.45f : 0.1f;
        var come = body * Sideways(arm.side);
        for (int i = 0; ; i++)
        {
            wrist = point - Vector3.Slerp(come, -grip.outward, tipped) * HandLength;
            if (i == 3) return come;
            come = (wrist - Swings(arm, shoulder, ref wrist, body).At(degrees)).normalized;
        }
    }

    /// <summary>How far an elbow is from where it would like to be at the desk: worse when it is up, where it comes before the eyes.</summary>
    float Raised(float degrees) => degrees > elbowOut ? (degrees - elbowOut) * 3f : elbowOut - degrees;

    /// <summary>How the hand lies on something on the desk for a forearm that comes this way: z along the fingers, y out of its back.</summary>
    static Quaternion Laid(Arm arm, in Grip grip, Vector3 come, Quaternion body) =>
        grip.shape == HandShape.Press ? Quaternion.LookRotation(Vector3.Slerp(come, -grip.outward, Dips), grip.outward) : arm.skeleton.Turn(grip, come, body, true);

    /// <summary>
    /// How far out the elbow goes for something on the desk (degrees from hanging down): as far as it would like to
    /// be, or whatever is nearest to that with the sleeve clear of what stands about and the wrist not bent. Tries the arm
    /// as it would really lie. deep: how far the sleeve still is in something; bent: how far the wrist is bent (degrees).
    /// </summary>
    float Lie(Arm arm, in Grip grip, Vector3 point, Vector3 shoulder, Quaternion body, out float deep, out float bent)
    {
        float least = float.MaxValue, best = elbowOut;
        deep = bent = 0f;
        var contact = grip.shape == HandShape.Press ? arm.skeleton.Pointing(PressPose) : arm.skeleton.Contact(grip);
        // From tucked in to raised over something tall.
        for (int i = -8; i <= 5; i++)
        {
            float degrees = elbowOut + i * 12f;
            var turn = Laid(arm, grip, Coming(arm, grip, point, shoulder, body, degrees, out _), body);
            var wrist = point - turn * contact;
            var elbow = Swings(arm, shoulder, ref wrist, body).At(degrees);
            float into = Depth(shoulder, elbow, wrist, true), wrung = Vector3.Angle(turn * Vector3.forward, wrist - elbow);
            float cost = into * 60f + Raised(degrees) * 0.004f + Mathf.Abs(degrees - arm.swivel) * 0.002f + Mathf.Max(0f, wrung - 12f) * 0.012f;
            if (cost >= least) continue;
            least = cost;
            best = degrees;
            deep = into;
            bent = wrung;
        }
        return best;
    }

    /// <summary>
    /// Where the elbow goes for a wrist at a point: at the desk as far out as was made out for it (Lie); else down and a
    /// little out as an arm hangs, swung further out and up for as long as the sleeve would be in something. Brings the
    /// wrist in if it is out of reach.
    /// </summary>
    Vector3 Elbow(Arm arm, Vector3 shoulder, ref Vector3 wrist, Quaternion body, bool reaching, bool flat, float outTo, bool settle, float dt, out float deep)
    {
        var swing = Swings(arm, shoulder, ref wrist, body);
        deep = 0f;
        if (settle)
        {
            float best = outTo;
            if (reaching && !flat)
            {
                float least = float.MaxValue;
                for (int i = 0; i <= 8; i++)
                {
                    float degrees = i * 13f;
                    float cost = Depth(shoulder, swing.At(degrees), wrist) * 60f + degrees * 0.004f + Mathf.Abs(degrees - arm.swivel) * 0.002f;
                    if (cost < least) { least = cost; best = degrees; }
                }
            }
            float now = arm.swivel;
            arm.swivel = Mathf.SmoothDamp(arm.swivel, best, ref arm.swivelVelocity, 0.09f, 900f, dt);
            // On the way from one thing to the next the elbow gives way to what the sleeve would brush against.
            if (flat && Depth(shoulder, swing.At(arm.swivel), wrist, true) > 0f)
                for (int i = 1; i <= 14; i++)
                {
                    float off = (i + 1) / 2 * 8f * (i % 2 == 0 ? 1f : -1f);
                    if (Depth(shoulder, swing.At(now + off), wrist, true) > 0f) continue;
                    arm.swivel = Mathf.MoveTowards(now, now + off, 700f * dt);
                    arm.swivelVelocity = 0f;
                    break;
                }
        }
        else if (reaching) deep = Depth(shoulder, swing.At(arm.swivel), wrist);
        return swing.At(arm.swivel);
    }

    /// <summary>The circle an elbow can swing round between a shoulder and a wrist.</summary>
    struct Swing
    {
        public Vector3 middle, hangs, outwards;
        public Vector3 At(float degrees) => middle + hangs * Mathf.Cos(degrees * Mathf.Deg2Rad) + outwards * Mathf.Sin(degrees * Mathf.Deg2Rad);
    }

    static Swing Swings(Arm arm, Vector3 shoulder, ref Vector3 wrist, Quaternion body)
    {
        float a = arm.upperLength, b = arm.foreLength;
        var to = wrist - shoulder;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.05f, (a + b) * 0.995f);
        var way = to.normalized;
        wrist = shoulder + way * d;
        float along = (a * a - b * b + d * d) / (2f * d), wide = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        var hangs = Vector3.ProjectOnPlane(body * new Vector3(arm.side * 0.34f, -1f, -0.25f), way).normalized;
        var outwards = Vector3.Cross(hangs, way) * arm.side;
        if (Vector3.Dot(outwards, body * new Vector3(arm.side, 0.6f, 0f)) < 0f) outwards = -outwards;
        return new Swing { middle = shoulder + way * along, hangs = hangs * wide, outwards = outwards * wide };
    }

    /// <summary>How far the sleeve is into what is under it, at the worst place along it. sides: also under both edges of the forearm, which lies across the desk when the elbow is out.</summary>
    float Depth(Vector3 shoulder, Vector3 elbow, Vector3 wrist, bool sides = false)
    {
        float worst = 0f;
        for (int i = 0; i < 7; i++)
        {
            var p = i < 2 ? Vector3.Lerp(shoulder, elbow, 0.6f + 0.4f * i) : Vector3.Lerp(elbow, wrist, 0.2f * (i - 1) - 0.03f);
            worst = Mathf.Max(worst, Ground(p) + sleeve * (i < 5 ? 1f : 0.82f) - p.y);
        }
        if (sides)
        {
            // Rounder there, so it reaches less far down.
            var aside = Vector3.Cross(Vector3.up, wrist - elbow).normalized * (sleeve * 0.95f);
            for (int i = 0; i < 6; i++)
            {
                var p = Vector3.Lerp(elbow, wrist, 0.05f + 0.35f * (i / 2)) + (i % 2 == 0 ? aside : -aside);
                worst = Mathf.Max(worst, Ground(p) + sleeve * 0.3f - p.y);
            }
        }
        return Mathf.Max(0f, worst);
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
