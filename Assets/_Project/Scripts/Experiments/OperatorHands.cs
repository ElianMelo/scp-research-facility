using UnityEngine;

/// <summary>
/// The operator's arms, in the sleeves of a lab coat. They hang from real shoulders, a hand's breadth
/// under the eyes and as long as an arm is, so what can be reached is what a person sitting or standing
/// there could reach: for anything further OperatorInteraction leans the body in or walks it over.
///
/// A hand goes up for the control under the cursor (the right hand for what is right of the middle)
/// and waits just short of it with its fingers ready; when the control is grabbed it takes hold in the
/// way that control is held (HandShape: a fingertip on a button, finger and thumb on a knob, a fist
/// round a lever, a wheel's rim) and rides along with it. Free hands rest out of sight.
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

    // Degrees each joint is closed by, from the open hand the model is made with: thumb (across the palm at the
    // root, then the two joints), then index, middle, ring and little finger from the knuckle out.
    static readonly float[] RestPose = { 8, 10, 12, /**/ 14, 22, 10, /**/ 20, 27, 13, /**/ 25, 31, 15, /**/ 28, 33, 16 };
    static readonly float[] PressPose = { 30, 24, 30, /**/ 12, 14, 8, /**/ 52, 70, 38, /**/ 62, 78, 42, /**/ 66, 80, 44 };
    static readonly float[] PinchPose = { 34, 14, 22, /**/ 46, 38, 20, /**/ 50, 42, 22, /**/ 56, 50, 26, /**/ 58, 52, 28 };
    static readonly float[] FistPose = { 42, 26, 34, /**/ 62, 72, 38, /**/ 66, 76, 40, /**/ 70, 78, 42, /**/ 72, 78, 42 };
    static readonly float[] RimPose = { 40, 24, 36, /**/ 58, 66, 40, /**/ 60, 68, 42, /**/ 62, 70, 42, /**/ 64, 70, 42 };

    class Joint
    {
        public Transform bone;
        public Quaternion bind;
        /// <summary>What it closes about, in its parent's space.</summary>
        public Vector3 axis;
    }

    class Arm
    {
        public float side;
        public Transform shoulder, upper, fore, twist, hand, indexTip, thumbTip, middle1, middle2, middle3, middleTip;
        public Joint[] joints;
        public float upperLength, foreLength;
        // How each bone lay in the model: its rotation against the arm's own directions there.
        public Quaternion upperBind, foreBind, handBind, twistBind;
        /// <summary>The back of the hand as it lay in the model, seen from the forearm: there the sleeve isn't twisted.</summary>
        public Vector3 handUp;
        public readonly float[] curl = new float[15];

        // Where it has got to, in the body's space so it comes round with the body.
        public Vector3 at, velocity;
        public Quaternion turn = Quaternion.identity;
        public float swivel, swivelVelocity, hold, raised;
        /// <summary>How far this shoulder has come forward (metres), and how the shoulder bone lies without that.</summary>
        public float forward, forwardVelocity;
        public Vector3 rest;
        public bool started;
    }

    Arm left, right, active;
    PanelControl last;
    float lastAt, hang;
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
            indexTip = Bone("f_index.tip." + s), thumbTip = Bone("thumb.tip." + s), middle1 = Bone("f_middle.01." + s), middle2 = Bone("f_middle.02." + s), middle3 = Bone("f_middle.03." + s), middleTip = Bone("f_middle.tip." + s),
        };
        var index1 = Bone("f_index.01." + s);
        var little1 = Bone("f_pinky.01." + s);
        if (arm.shoulder == null || arm.upper == null || arm.fore == null || arm.twist == null || arm.hand == null || arm.indexTip == null || arm.thumbTip == null ||
            arm.middle1 == null || arm.middle2 == null || arm.middle3 == null || arm.middleTip == null || index1 == null || little1 == null) return null;

        Vector3 a = arm.upper.position, b = arm.fore.position, c = arm.hand.position;
        arm.upperLength = Vector3.Distance(a, b);
        arm.foreLength = Vector3.Distance(b, c);
        // The hand's own directions: along the fingers, and out of its back.
        var fingers = (arm.middle1.position - c).normalized;
        var across = (little1.position - index1.position).normalized;
        var back = Vector3.Cross(fingers, across).normalized * side;
        back = Vector3.ProjectOnPlane(back, fingers).normalized;
        var bend = Bend(a, b, c);
        arm.upperBind = Quaternion.Inverse(Quaternion.LookRotation(b - a, bend)) * arm.upper.rotation;
        arm.foreBind = Quaternion.Inverse(Quaternion.LookRotation(c - b, bend)) * arm.fore.rotation;
        arm.handBind = Quaternion.Inverse(Quaternion.LookRotation(fingers, back)) * arm.hand.rotation;
        arm.rest = arm.shoulder.localPosition;
        arm.twistBind = arm.twist.localRotation;
        arm.handUp = Quaternion.Inverse(arm.fore.rotation) * back;

        arm.joints = new Joint[15];
        string[] names = { "thumb", "f_index", "f_middle", "f_ring", "f_pinky" };
        for (int f = 0; f < 5; f++)
            for (int k = 0; k < 3; k++)
            {
                var bone = Bone($"{names[f]}.0{k + 1}.{s}");
                var next = Bone(k < 2 ? $"{names[f]}.0{k + 2}.{s}" : $"{names[f]}.tip.{s}");
                if (bone == null || next == null) return null;
                var along = (next.position - bone.position).normalized;
                // Fingers close towards the palm; the thumb goes under it at its root and closes across it.
                var towards = f > 0 ? -back : (across * (k == 0 ? 0.55f : 1f) - back * (k == 0 ? 1f : 0.35f)).normalized;
                var axis = Vector3.Cross(along, towards).normalized;
                arm.joints[f * 3 + k] = new Joint { bone = bone, bind = bone.localRotation, axis = Quaternion.Inverse(bone.parent.rotation) * axis };
            }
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
    static float Span(HandShape shape) => shape == HandShape.Press ? 0.71f : shape == HandShape.Pinch ? 0.665f : 0.65f;

    /// <summary>
    /// Where a shoulder is, having come forward by so much. The operator never sees their own shoulder: as far as
    /// it would come up into the view it goes down and back instead.
    /// </summary>
    static Vector3 Shoulder(Vector3 eyes, Quaternion body, Quaternion view, float halfView, float side, float forward)
    {
        var p = eyes + body * (Shoulders + new Vector3(side * Out, -0.25f * Mathf.Max(0f, forward), forward));
        float h = halfView * Mathf.Deg2Rad;
        var inwards = view * new Vector3(0f, Mathf.Cos(h), Mathf.Sin(h));
        float into = Vector3.Dot(p - eyes, inwards) + 0.125f;
        return into > 0f ? p - inwards * Mathf.Min(into, 0.3f) : p;
    }

    /// <summary>How far forward the shoulder comes for a point: only as far as the arm is short of it.</summary>
    static float Forward(Vector3 eyes, Quaternion body, Quaternion view, float halfView, float side, Vector3 point, HandShape shape) =>
        Mathf.Clamp(Vector3.Distance(Shoulder(eyes, body, view, halfView, side, 0f), point) - Span(shape) + 0.04f, 0f, MostForward);

    /// <summary>What a hand is still short of a point by with the shoulder brought forward: what the body has to lean in for.</summary>
    public static float Short(Vector3 eyes, Quaternion body, Quaternion view, float halfView, Vector3 point, HandShape shape)
    {
        float side = Vector3.Dot(point - eyes, body * Vector3.right) > -0.06f ? 1f : -1f;
        float forward = Forward(eyes, body, view, halfView, side, point, shape);
        return Mathf.Max(0f, Vector3.Distance(Shoulder(eyes, body, view, halfView, side, forward), point) - Span(shape));
    }

    // ---------------------------------------------------------------- running

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var head = operatorView.Head;
        var body = operatorView.Body;
        var toBody = Quaternion.Inverse(body);

        // What a hand is wanted for. It stays up a moment after the cursor has left, so it doesn't bob between two keys.
        var control = operatorView.Leaning || operatorView.Locked ? null : operatorView.Grabbed != null ? operatorView.Grabbed : operatorView.Reaching != null ? operatorView.Reaching : operatorView.Hovered;
        if (control != null && operatorView.Grabbed != control && !operatorView.HandFor(control)) control = null;
        if (control != null) { last = control; lastAt = Time.time; }
        else if (last != null && last.isActiveAndEnabled && !last.Sealed && !operatorView.Leaning && !operatorView.Locked && !operatorView.Walking && Time.time - lastAt < 0.22f && operatorView.HandFor(last)) control = last;
        bool holding = control != null && operatorView.Grabbed == control;
        touching = control;

        Vector3 point = Vector3.zero, outward = Vector3.up;
        if (control != null)
        {
            point = control.HandPoint;
            outward = control.Outward(head);
            float x = (toBody * (point - head)).x;
            // The right hand by choice; a dead band, so that it doesn't change hands on the spot.
            if (!holding && active.hold < 0.2f) active = x > (active == right ? -0.09f : -0.03f) ? right : left;
        }

        // The shoulders: under the head, the one that reaches coming forward and the other going back.
        transform.SetPositionAndRotation(head + body * Shoulders, body);
        foreach (var arm in new[] { left, right })
        {
            float want = 0f;
            if (control != null && arm == active) want = Forward(head, body, operatorView.transform.rotation, operatorView.HalfView, arm.side, point, control.Shape);
            else if (control != null) want = -0.09f;
            arm.forward = Mathf.SmoothDamp(arm.forward, want, ref arm.forwardVelocity, 0.09f, 10f, dt);
            arm.shoulder.localPosition = arm.rest;
            arm.shoulder.position += Shoulder(head, body, operatorView.transform.rotation, operatorView.HalfView, arm.side, arm.forward) - arm.upper.position;
        }

        hang = Mathf.MoveTowards(hang, operatorView.Seated ? 0f : 1f, dt * 4f);
        bool look = Shown || Time.time < lookUntil && control == null && !operatorView.Leaning && !operatorView.Locked && !operatorView.Walking;
        lookedAt = Mathf.MoveTowards(lookedAt, look ? 1f : 0f, dt * (look ? 1.5f : 2.4f));
        float depth = 0f, miss = 0f;
        foreach (var arm in new[] { left, right })
        {
            bool reaching = control != null && arm == active;
            Solve(arm, reaching, holding && reaching, control, point, outward, head, body, dt, ref miss, ref depth);
        }
        Fit = (miss, depth);
    }

    void Solve(Arm arm, bool reaching, bool holding, PanelControl control, Vector3 point, Vector3 outward, Vector3 head, Quaternion body, float dt, ref float miss, ref float depth)
    {
        var toBody = Quaternion.Inverse(body);
        var shape = reaching ? control.Shape : HandShape.Press;
        Fingers(arm, reaching, holding, shape, dt);

        var shoulder = arm.upper.position;
        Vector3 goal, fingers, back;
        if (reaching)
        {
            // From the elbow's side of things: how an arm would come at it.
            var elbowish = shoulder + body * new Vector3(arm.side * 0.07f, -0.24f, 0.06f);
            var come = (point - elbowish).normalized;
            bool flat = outward.y > 0.5f;
            var aside = (flat ? Vector3.ProjectOnPlane(come, Vector3.up).normalized : Vector3.up);
            (fingers, back) = shape switch
            {
                HandShape.Press => (Vector3.Slerp(come, -outward, flat ? 0.2f : 0.72f), flat ? outward : Vector3.up),
                HandShape.Pinch => (Vector3.Slerp(come, -outward, flat ? 0.26f : 0.78f), flat ? outward + aside * 0.4f : Vector3.up),
                HandShape.Rim => (Vector3.Slerp(come, Vector3.up, 0.62f), outward),
                _ => (flat ? Vector3.Slerp(come, aside, 0.5f) : Vector3.Slerp(come, -outward, 0.6f), Vector3.up),
            };
            if (holding || arm.hold > 0.5f) back = control.HandTurn * back;
            var home = Vector3.ProjectOnPlane(shoulder - point, outward).normalized;
            goal = point + (holding ? Vector3.zero : outward * hover.x + home * hover.y);
            // No further than the arm goes with a bend still in it.
            float most = (arm.upperLength + arm.foreLength) * 0.93f + 0.13f;
            if (!holding && (goal - shoulder).magnitude > most) goal = shoulder + (goal - shoulder).normalized * most;
        }
        else
        {
            // In the lap, or at the sides when standing; let down out of sight when the head looks down for them.
            float down = Mathf.InverseLerp(4f, 26f, operatorView.LookingDown);
            float swing = Mathf.Sin(operatorView.Stride * Mathf.PI) * arm.side * 0.13f * operatorView.Pace;
            var lap = Vector3.Lerp(new Vector3(arm.side * 0.17f, -0.65f, 0.27f), new Vector3(arm.side * 0.25f, -0.82f, 0f), down);
            var hung = new Vector3(arm.side * 0.24f, -0.86f, 0.03f + swing);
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
        if (reaching) at = Vector3.Lerp(at, point, arm.hold);

        // Turned to it, with the wrist tipped up as far as it needs to be to clear the desk.
        arm.turn = Quaternion.Slerp(arm.turn, toBody * Quaternion.LookRotation(fingers, back), 1f - Mathf.Exp(-(reaching ? 15f : 9f) * dt));
        var turn = body * arm.turn;
        var contact = Quaternion.Inverse(arm.hand.rotation * Quaternion.Inverse(arm.handBind)) * (Contact(arm, shape) - arm.hand.position);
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
            var elbow = Elbow(arm, shoulder, ref wrist, body, reaching, pass == 0, dt, out float deep);
            if (reaching) depth = Mathf.Max(depth, deep);
            var bend = Bend(shoulder, elbow, wrist);
            // The same way round as in the model, whichever way the elbow has swung.
            arm.upper.rotation = Quaternion.LookRotation(elbow - shoulder, bend) * arm.upperBind;
            arm.fore.rotation = Quaternion.LookRotation(wrist - elbow, bend) * arm.foreBind;
            var straight = (wrist - elbow).normalized;
            float off = Vector3.Angle(straight, turn * Vector3.forward);
            if (off > wristLimit && pass < 2) turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(turn * Vector3.forward, straight), 1f - wristLimit / off) * turn;
        }
        arm.hand.rotation = turn * arm.handBind;

        // The cuff goes round with the hand, the rest of the sleeve less and less.
        arm.twist.localRotation = arm.twistBind;
        var axis = (arm.hand.position - arm.fore.position).normalized;
        var thumbward = Vector3.ProjectOnPlane(arm.hand.rotation * Quaternion.Inverse(arm.handBind) * Vector3.up, axis);
        var bound = Vector3.ProjectOnPlane(arm.fore.rotation * arm.handUp, axis);
        if (thumbward.sqrMagnitude > 0.01f && bound.sqrMagnitude > 0.01f)
            arm.twist.rotation = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(bound, thumbward, axis), -110f, 110f) * 0.9f, axis) * arm.twist.rotation;
        if (reaching && holding) miss = Vector3.Distance(Contact(arm, shape), point);
    }

    /// <summary>The part of the hand that goes on the control.</summary>
    static Vector3 Contact(Arm arm, HandShape shape) => shape switch
    {
        HandShape.Press => arm.indexTip.position,
        HandShape.Pinch => Vector3.Lerp(arm.indexTip.position, arm.thumbTip.position, 0.45f),
        _ => (arm.middle1.position + arm.middle2.position + arm.middle3.position + arm.middleTip.position) * 0.25f,
    };

    void Fingers(Arm arm, bool reaching, bool holding, HandShape shape, float dt)
    {
        var closed = shape switch { HandShape.Press => PressPose, HandShape.Pinch => PinchPose, HandShape.Rim => RimPose, _ => FistPose };
        // Half made on the way there; a pointing finger is out before it arrives.
        float ready = !reaching ? 0f : holding ? 1f : shape == HandShape.Press ? 0.9f : 0.42f;
        float k = 1f - Mathf.Exp(-(holding ? 26f : 12f) * dt);
        for (int i = 0; i < 15; i++)
        {
            arm.curl[i] = Mathf.Lerp(arm.curl[i], Mathf.Lerp(RestPose[i], closed[i], ready), k);
            var j = arm.joints[i];
            j.bone.localRotation = Quaternion.AngleAxis(arm.curl[i], j.axis) * j.bind;
        }
    }

    // ---------------------------------------------------------------- keeping clear

    /// <summary>
    /// Where the elbow goes for a wrist at a point: down and a little out as an arm hangs, swung further out and up
    /// for as long as the sleeve would be in the desk or something on it. Brings the wrist in if it is out of reach.
    /// </summary>
    Vector3 Elbow(Arm arm, Vector3 shoulder, ref Vector3 wrist, Quaternion body, bool reaching, bool settle, float dt, out float deep)
    {
        float a = arm.upperLength, b = arm.foreLength;
        var to = wrist - shoulder;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.05f, (a + b) * 0.995f);
        var way = to.normalized;
        wrist = shoulder + way * d;
        float along = (a * a - b * b + d * d) / (2f * d), out_ = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        var hangs = Vector3.ProjectOnPlane(body * new Vector3(arm.side * 0.34f, -1f, -0.25f), way).normalized;
        var outwards = Vector3.Cross(hangs, way) * arm.side;
        if (Vector3.Dot(outwards, body * new Vector3(arm.side, 0.6f, 0f)) < 0f) outwards = -outwards;
        var middle = shoulder + way * along;
        Vector3 At(float degrees) => middle + (hangs * Mathf.Cos(degrees * Mathf.Deg2Rad) + outwards * Mathf.Sin(degrees * Mathf.Deg2Rad)) * out_;

        deep = 0f;
        if (settle)
        {
            float best = 0f;
            if (reaching)
            {
                float least = float.MaxValue;
                for (int i = 0; i <= 8; i++)
                {
                    float degrees = i * 13f;
                    float cost = Depth(shoulder, At(degrees), wrist) * 60f + degrees * 0.004f + Mathf.Abs(degrees - arm.swivel) * 0.002f;
                    if (cost < least) { least = cost; best = degrees; }
                }
            }
            arm.swivel = Mathf.SmoothDamp(arm.swivel, best, ref arm.swivelVelocity, 0.09f, 900f, dt);
        }
        else if (reaching) deep = Depth(shoulder, At(arm.swivel), wrist);
        return At(arm.swivel);
    }

    /// <summary>How far the sleeve is into what is under it, at the worst place along it.</summary>
    float Depth(Vector3 shoulder, Vector3 elbow, Vector3 wrist)
    {
        float worst = 0f;
        for (int i = 0; i < 7; i++)
        {
            var p = i < 2 ? Vector3.Lerp(shoulder, elbow, 0.6f + 0.4f * i) : Vector3.Lerp(elbow, wrist, 0.2f * (i - 1) - 0.03f);
            worst = Mathf.Max(worst, Ground(p) + sleeve * (i < 5 ? 1f : 0.82f) - p.y);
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

/// <summary>How a hand takes hold of a control.</summary>
public enum HandShape
{
    /// <summary>The tip of the index finger on it.</summary>
    Press,
    /// <summary>Between finger and thumb.</summary>
    Pinch,
    /// <summary>A fist round it.</summary>
    Fist,
    /// <summary>A fist over the rim of a wheel, palm to its face.</summary>
    Rim,
}
