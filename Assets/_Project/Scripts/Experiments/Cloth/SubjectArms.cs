using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// SCP-049's arms and hands, on top of whatever clip it is in and under its cloth (SubjectCloak):
///   they stay out of its own body: a clip that was made for a thinner man puts its hands into the robe, and then the
///   whole arm goes round it, elbow first;
///   they set off and stop like arms (Ease), and never turn further than a forearm and a wrist go (Natural), whatever
///   the clip was made for: from one clip into another its hands would be thrown across in a fifth of a second;
///   its fingers are played here (HandPlay), since next to none of its clips have any;
///   hands that a clip folds really hold each other (the clasp): one lies on the back of the other, its thumb over the edge;
///   and a hand can be put out to a place (Reach). It goes there in an arc and not along a ruler, the wrist first and the
///   hand a moment after it, the collar bone goes with it, the elbow hangs to its own side, and the forearm turns over
///   along its whole length and not at the wrist.
/// </summary>
[DefaultExecutionOrder(20)]
public sealed class SubjectArms : MonoBehaviour
{
    sealed class Arm
    {
        public float side;                                    // 1 is its right
        public Transform collar, up, fore, twist, hand, knuckle, tip;
        public float upper, lower, palm;
        // As the model was bound, each against the bone that it hangs on.
        public Quaternion upFrame, foreFrame, handFrame, twistOnFore;
        public HandPlay fingers;
        // What it is told this frame.
        public int told = -9;
        public Vector3 point, along, faces;
        public float weight, out_;
        public HandPose shape;
        // Along its beak rather than to a point: how far, from 0 at the mask to 1 at the tip. Below 0: a point.
        public float strokes = -1f;
        // How its joints follow the clip, and how far its hand is being turned back.
        public Quaternion upEased, foreEased, handEased;
        public Vector3 upSpeed, foreSpeed, handSpeed;
        public float back, backSpeed, shared;
        // The hand comes round behind the wrist, and drags a little.
        public Quaternion follows;
        public Vector3 drag, before;
        public bool going;
        // How far it is being kept out of the body.
        public Vector3 aside, asideSpeed, elbowAside, elbowSpeed;
        public Vector3 at;
    }

    // The clips in which its hands are folded, before it or behind its back. How they lie is the same: the right palm on
    // the back of the left hand.
    static readonly int[] Folded = Array.ConvertAll(new[] { "StandFolded", "Stroll", "StandBehind", "Pace" }, Animator.StringToHash);
    // Those that say nothing of its fingers, and where they are nobody's concern.
    static readonly int[] Idle = Array.ConvertAll(new[] { "StandFolded", "Stroll", "StandBehind", "Pace", "Stalk", "StandStiff", "Idle", "Walking", "BackTurned", "LookAbout", "Nod", "Refuse", "Chill1", "Chill2" }, Animator.StringToHash);

    /// <summary>The clasp, from between the two hands: where the knuckles of each are, the ways of its fingers and its palm. To its right, up, ahead (metres).</summary>
    static Vector3 heldAt = new Vector3(0.030f, -0.012f, -0.016f), heldAlong = new Vector3(0.88f, -0.46f, 0.02f), heldFaces = new Vector3(0.05f, 0.14f, -1f);
    static Vector3 holdsAt = new Vector3(-0.030f, 0.004f, 0.020f), holdsAlong = new Vector3(-0.90f, -0.42f, -0.12f), holdsFaces = new Vector3(-0.1f, -0.02f, -1f);
    static HandPose Held = new HandPose(new float4(26, 34, 20, -8), new float4(30, 38, 24, 0), new float4(34, 42, 27, 15), new float4(34, 44, 28, 24), new float4(-14, 34, 42, 14), 10, 0.7f);
    static HandPose Holding = new HandPose(new float4(30, 46, 30, -7), new float4(33, 50, 33, 0), new float4(35, 52, 34, 14), new float4(33, 50, 33, 23), new float4(-2, 26, 40, 22), 20, 0.75f);

    static readonly string[] Trunk = { "Pelvis", "Belly", "Chest", "Thigh.L", "Thigh.R" };
    /// <summary>What there is between the shapes of the body and the bones of a hand, a wrist and an elbow (metres): the cloth and themselves.</summary>
    const float Hand = 0.047f, Wrist = 0.055f, Elbow = 0.045f;

    readonly Arm[] arms = new Arm[2];
    readonly List<ClothPattern.Limb> trunk = new List<ClothPattern.Limb>();
    ClothPattern pattern;
    Transform[] bones;
    float scale;
    Animator animator;

    /// <summary>Whether they are kept out of the body.</summary>
    public bool Clears { get; set; } = true;

    /// <summary>Gives arms to a model in simulated cloth: they need to know the shape of its body.</summary>
    public static SubjectArms On(SubjectCloak cloak)
    {
        if (cloak == null) return null;
        var arms = cloak.GetComponent<SubjectArms>();
        if (arms == null) arms = cloak.gameObject.AddComponent<SubjectArms>();
        arms.Take(cloak);
        return arms;
    }

    void Take(SubjectCloak cloak)
    {
        pattern = cloak.Pattern;
        bones = cloak.Bones;
        foreach (var l in pattern.Limbs) if (Array.IndexOf(Trunk, l.name) >= 0) trunk.Add(l);
        arms[0] = Of(1f, ".R");
        arms[1] = Of(-1f, ".L");
        animator = cloak.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = cloak.GetComponentInParent<Animator>(true);
    }

    Arm Of(float side, string end)
    {
        int Index(string n) => Array.IndexOf(pattern.BoneNames, n + end);
        Matrix4x4 Bound(int i) => pattern.BindPoses[i].inverse;
        Vector3 Place(string n) => Bound(Index(n)).GetColumn(3);
        Quaternion Way(string n) => Bound(Index(n)).rotation;
        Transform Bone(string n) => Index(n) >= 0 ? bones[Index(n)] : null;
        var a = new Arm { side = side, collar = Bone("Shoulder"), up = Bone("UpArm"), fore = Bone("DownArm"), twist = Bone("ArmRotation"), hand = Bone("Hand"), knuckle = Bone("Middle1"), tip = Bone("Middle3") };
        Vector3 shoulder = Place("UpArm"), elbow = Place("DownArm"), wrist = Place("Hand"), knuckle = Place("Middle1");
        (a.upper, a.lower, a.palm) = ((elbow - shoulder).magnitude, (wrist - elbow).magnitude, (knuckle - wrist).magnitude);
        // It was bound with the elbow a little behind the line from shoulder to wrist: that is the way it folds.
        var back = Vector3.ProjectOnPlane(elbow - (shoulder + wrist) * 0.5f, wrist - shoulder).normalized;
        a.upFrame = Quaternion.Inverse(Quaternion.LookRotation(elbow - shoulder, back)) * Way("UpArm");
        a.foreFrame = Quaternion.Inverse(Quaternion.LookRotation(wrist - elbow, back)) * Way("DownArm");
        a.twistOnFore = a.twist != null ? Quaternion.Inverse(Way("DownArm")) * Way("ArmRotation") : Quaternion.identity;
        var along = (knuckle - wrist).normalized;
        var palm = Vector3.Cross(along, Place("Index1") - Place("Pinky1")).normalized * side;
        a.handFrame = Quaternion.Inverse(Quaternion.LookRotation(along, palm)) * Way("Hand");
        a.fingers = new HandPlay(side, a.hand, Bone, n => Bound(Index(n)));
        a.at = wrist;
        return a;
    }

    /// <summary>
    /// For this frame: puts the middle of a hand (its knuckles) at a point, the fingers along a way and the palm facing
    /// another. weight goes from the clip to that; elbow swings it out to its own side (0 hangs straight down, 1 level).
    /// </summary>
    public void Reach(bool right, Vector3 point, Vector3 along, Vector3 faces, in HandPose shape, float weight = 1f, float elbow = 0.35f)
    {
        var a = arms[right ? 0 : 1];
        a.going = Time.frameCount - a.told <= 1 && a.weight > 0.001f;
        (a.told, a.point, a.along, a.faces, a.shape, a.weight, a.out_) = (Time.frameCount, point, along, faces, shape, Mathf.Clamp01(weight), elbow);
        a.strokes = -1f;
    }

    /// <summary>Whether it has a beak that a hand could be put to.</summary>
    public bool HasBeak => pattern != null && pattern.Beak != null;

    /// <summary>
    /// For this frame: a hand at its beak, as a man strokes his beard: from below, the thumb on one side and the fingers on
    /// the other, at a place along it (0 at the mask, 1 at the tip). Where that is, is made out when its head is where it will be.
    /// </summary>
    public void Stroke(bool right, float along, float weight)
    {
        if (!HasBeak) return;
        Reach(right, transform.position, Vector3.up, Vector3.forward, Strokes, weight, 0.42f);
        arms[right ? 0 : 1].strokes = Mathf.Clamp01(along);
    }

    /// <summary>The hand on the beak: the fingers a little bent round one side of it, the thumb on the other.</summary>
    static HandPose Strokes = new HandPose(new float4(24, 30, 16, -7), new float4(28, 36, 20, 0), new float4(36, 46, 27, 14), new float4(42, 52, 32, 23), new float4(-6, 34, 36, 16), 12, 0.85f);
    /// <summary>That hand against the beak: its fingers, its palm, and the beak from its knuckles. To its own side, up, along the beak.</summary>
    static Vector3 strokeAlong = new Vector3(-0.62f, 0.72f, 0.12f), strokeFaces = new Vector3(-0.35f, 0.42f, -0.84f), strokeFrom = new Vector3(0.026f, -0.052f, 0.030f);

    void Find(Arm a)
    {
        var line = pattern.Beak;
        int head = Array.IndexOf(pattern.BoneNames, "Head");
        float at = a.strokes * (line.Length - 1);
        int k = Mathf.Min((int)at, line.Length - 2);
        Vector3 from = Carried(head, line[k]), to = Carried(head, line[k + 1]);
        var ahead = (Carried(head, line[line.Length - 1]) - Carried(head, line[0])).normalized;
        var outward = Vector3.ProjectOnPlane((arms[0].up.position - arms[1].up.position) * a.side, ahead).normalized;
        var over = Vector3.Cross(ahead, outward) * a.side;
        Vector3 To(Vector3 v) => outward * v.x + over * v.y + ahead * v.z;
        a.point = Vector3.Lerp(from, to, at - k) + To(strokeFrom) * scale;
        a.along = To(strokeAlong).normalized;
        a.faces = Vector3.ProjectOnPlane(To(strokeFaces), a.along).normalized;
    }

    /// <summary>The tip of its beak, in the room.</summary>
    public Vector3 BeakTip => HasBeak ? Carried(Array.IndexOf(pattern.BoneNames, "Head"), pattern.Beak[pattern.Beak.Length - 1]) : transform.position + Vector3.up * 1.6f;
    /// <summary>Where the middle of a hand is.</summary>
    public Vector3 At(bool right) => arms[right ? 0 : 1].at;
    /// <summary>How far a hand is from where it was sent, when it is out of its reach.</summary>
    public float Short { get; private set; }

    void LateUpdate()
    {
        if (pattern == null || arms[0] == null || arms[0].up == null) return;
        scale = Mathf.Abs(transform.lossyScale.y);
        Short = 0f;
        float folded = In(Folded), idle = In(Idle);
        foreach (var a in arms) Ease(a);
        // Both hands go together, before either is sent anywhere.
        if (folded > 0.001f) Clasp(folded);
        foreach (var a in arms)
        {
            bool told = a.told == Time.frameCount && a.weight > 0.001f;
            // What its fingers are doing, before anything is moved: the clip, nothing, the other hand, or what they were told.
            var shape = idle >= 0.999f ? HandPose.Loose : HandPose.Lerp(a.fingers.Read(), HandPose.Loose, idle);
            shape = HandPose.Lerp(shape, a.side > 0f ? Holding : Held, folded);
            Natural(a, (told ? 1f - a.weight : 1f) * (1f - folded));
            if (told)
            {
                if (a.strokes >= 0f) Find(a);
                Send(a);
                shape = HandPose.Lerp(shape, a.shape, a.weight);
            }
            else a.going = false;
            Clear(a, told ? 1f - a.weight : 1f, folded);
            Share(a);
            if (a.fingers.Whole) a.fingers.Play(shape, Time.deltaTime);
            a.at = a.knuckle.position;
        }
    }

    /// <summary>How much of what it is playing is one of those clips (0 to 1).</summary>
    float In(int[] clips)
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return 0f;
        float now = Array.IndexOf(clips, animator.GetCurrentAnimatorStateInfo(0).shortNameHash) >= 0 ? 1f : 0f;
        if (!animator.IsInTransition(0)) return now;
        float next = Array.IndexOf(clips, animator.GetNextAnimatorStateInfo(0).shortNameHash) >= 0 ? 1f : 0f;
        float t = Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime);
        return Mathf.Lerp(now, next, t * t * (3f - 2f * t));
    }

    // ---------------------------------------------------------------- the clip's own arms

    /// <summary>Seconds that a shoulder, an elbow and a wrist are behind the clip: they gather speed and lose it, one after the other.</summary>
    static float upperLags = 0.055f, lowerLags = 0.065f, handLags = 0.075f;

    void Ease(Arm a)
    {
        float dt = Time.deltaTime;
        // It was somewhere else, or has just been put into another pose altogether: that is not a movement.
        bool afresh = Time.frameCount - easedAt[a.side > 0f ? 0 : 1] > 1 || dt < 0.05f && Quaternion.Angle(a.upEased, a.up.localRotation) + Quaternion.Angle(a.foreEased, a.fore.localRotation) > 150f;
        easedAt[a.side > 0f ? 0 : 1] = Time.frameCount;
        if (afresh)
        {
            (a.upEased, a.foreEased, a.handEased) = (a.up.localRotation, a.fore.localRotation, a.hand.localRotation);
            a.upSpeed = a.foreSpeed = a.handSpeed = Vector3.zero;
            return;
        }
        a.up.localRotation = a.upEased = Follow(a.upEased, a.up.localRotation, ref a.upSpeed, upperLags, dt);
        a.fore.localRotation = a.foreEased = Follow(a.foreEased, a.fore.localRotation, ref a.foreSpeed, lowerLags, dt);
        a.hand.localRotation = a.handEased = Follow(a.handEased, a.hand.localRotation, ref a.handSpeed, handLags, dt);
    }

    readonly int[] easedAt = { -9, -9 };

    /// <summary>A turn that goes after another like something on a damper: what SmoothDamp does to a number.</summary>
    static Quaternion Follow(Quaternion now, Quaternion to, ref Vector3 speed, float time, float dt)
    {
        if (dt <= 0f) return now;
        var off = now * Quaternion.Inverse(to);
        if (off.w < 0f) off = new Quaternion(-off.x, -off.y, -off.z, -off.w);
        off.ToAngleAxis(out float angle, out var axis);
        var x = angle < 1e-4f || float.IsInfinity(axis.x) ? Vector3.zero : axis * angle;
        float rate = 2f / time, left = Mathf.Exp(-rate * dt);
        var step = (speed + x * rate) * dt;
        speed = (speed - step * rate) * left;
        x = (x + step) * left;
        return Quaternion.AngleAxis(x.magnitude, x.sqrMagnitude > 1e-10f ? x.normalized : Vector3.up) * to;
    }

    /// <summary>The furthest that a palm turns against the fold of its elbow: down (0) nearly, and up (-180). A hand that hangs has it inwards (-90).</summary>
    const float PalmDown = -8f, PalmUp = -176f;

    /// <summary>
    /// The clips were made on other bodies, and on this one some of their hands come out turned further over than a forearm
    /// goes, or bent further back than a wrist does. The hand gives that up, softly.
    /// </summary>
    void Natural(Arm a, float much)
    {
        Vector3 shoulder = a.up.position, elbow = a.fore.position, wrist = a.hand.position;
        var axis = (wrist - elbow).normalized;
        float wants = 0f;
        // A straight arm has no fold to measure by.
        float sure = Mathf.InverseLerp(18f, 40f, Vector3.Angle(elbow - shoulder, wrist - elbow)) * much;
        if (sure > 0f)
        {
            var fold = Vector3.ProjectOnPlane(elbow - (shoulder + wrist) * 0.5f, axis);
            var palm = Vector3.ProjectOnPlane(a.hand.rotation * Quaternion.Inverse(a.handFrame) * Vector3.up, axis);
            if (fold.sqrMagnitude > 1e-6f && palm.sqrMagnitude > 0.02f)
            {
                float over = Vector3.SignedAngle(fold, palm, axis) * a.side;
                if (over > 90f) over -= 360f;
                wants = (-Within(-over, -PalmDown, -PalmUp) - over) * a.side * sure;
            }
        }
        a.back = Time.deltaTime > 0f ? Mathf.SmoothDamp(a.back, wants, ref a.backSpeed, 0.06f) : a.back;
        if (Mathf.Abs(a.back) > 0.05f) a.hand.rotation = Quaternion.AngleAxis(a.back, axis) * a.hand.rotation;
        if (much > 0.001f) a.hand.rotation = Limited(a, a.hand.rotation, much);
    }

    /// <summary>Held between two bounds that give a little before they stop it.</summary>
    static float Within(float v, float least, float most)
    {
        const float gives = 14f;
        if (v > most - gives) return most - gives * Mathf.Exp(-(v - most + gives) / gives);
        if (v < least + gives) return least + gives * Mathf.Exp((v - least - gives) / gives);
        return v;
    }

    /// <summary>The turn that there is between the elbow and the hand is shared out along the forearm, or the sleeve is wrung at the wrist.</summary>
    void Share(Arm a)
    {
        if (a.twist == null) return;
        var axis = (a.hand.position - a.fore.position).normalized;
        var palmNow = Vector3.ProjectOnPlane(a.hand.rotation * Quaternion.Inverse(a.handFrame) * Vector3.up, axis);
        var palmRest = Vector3.ProjectOnPlane(a.fore.rotation * Quaternion.Inverse(a.foreFrame) * RestPalm(a), axis);
        if (palmNow.sqrMagnitude < 0.01f || palmRest.sqrMagnitude < 0.01f) return;
        // Past half a turn it goes on the way that it went.
        a.shared += Mathf.DeltaAngle(a.shared, Vector3.SignedAngle(palmRest, palmNow, axis));
        if (Mathf.Abs(a.shared) > 230f) a.shared -= Mathf.Sign(a.shared) * 360f;
        a.twist.rotation = Quaternion.AngleAxis(a.shared * 0.52f, axis) * (a.fore.rotation * a.twistOnFore);
    }

    // ---------------------------------------------------------------- one hand in the other

    Vector3 clasped, claspedSpeed;

    void Clasp(float w)
    {
        Arm r = arms[0], l = arms[1];
        // It goes with its shoulders, wherever the clip carries the two hands.
        var across = Vector3.Slerp(transform.right, (r.up.position - l.up.position).normalized, 0.7f);
        var ahead = Vector3.Cross(across, transform.up).normalized;
        var up = Vector3.Cross(ahead, across).normalized;
        Vector3 To(Vector3 v) => across * v.x + up * v.y + ahead * v.z;
        var middle = (r.knuckle.position + l.knuckle.position) * 0.5f;
        middle -= across * Vector3.Dot(middle - transform.position, across) * 0.8f;
        // Out of the robe, the two of them together.
        var clear = Vector3.zero;
        if (Clears)
            foreach (var a in arms)
            {
                var (at, along) = a.side > 0f ? (holdsAt, holdsAlong) : (heldAt, heldAlong);
                var knuckles = middle + To(at) * scale;
                var wrist = knuckles - To(along).normalized * a.palm * scale;
                clear = Most(clear, Most(Out(wrist, Wrist), Out(knuckles, Hand)));
            }
        clear = transform.InverseTransformVector(clear);
        clasped = (clear - clasped).magnitude > 0.5f || Time.deltaTime <= 0f ? clear : Vector3.SmoothDamp(clasped, clear, ref claspedSpeed, 0.08f, 100f, Mathf.Max(1e-4f, Time.deltaTime));
        middle += transform.TransformVector(clasped);
        Put(l, middle + To(heldAt) * scale, To(heldAlong).normalized, To(heldFaces).normalized, w, -1f);
        Put(r, middle + To(holdsAt) * scale, To(holdsAlong).normalized, To(holdsFaces).normalized, w, -1f);
    }

    // ---------------------------------------------------------------- a hand put out

    /// <summary>To where it was told: in an arc, the wrist first, and the hand a moment behind it.</summary>
    void Send(Arm a)
    {
        float dt = Time.deltaTime, w = a.weight;
        var body = transform.rotation;
        // Out and round, not through its own chest.
        float bow = Mathf.Sin(w * Mathf.PI) * Mathf.Min(0.09f, Vector3.Distance(a.knuckle.position, a.point) * 0.22f);
        var point = a.point + (body * Vector3.forward * 0.8f + body * Vector3.right * a.side * 0.45f) * bow;
        var goal = Quaternion.LookRotation(a.along, a.faces);
        if (!a.going || dt <= 0f)
        {
            if (!a.going) (a.follows, a.drag, a.before) = (goal, Vector3.zero, a.point);
        }
        else
        {
            a.follows = Quaternion.Slerp(a.follows, goal, 1f - Mathf.Exp(-15f * dt));
            // It trails: the hand hangs back a little from where the wrist is going.
            a.drag = Vector3.Lerp(a.drag, Vector3.ClampMagnitude((a.point - a.before) / dt, 1.2f), 1f - Mathf.Exp(-9f * dt));
            a.before = a.point;
        }
        Vector3 along = a.follows * Vector3.forward, faces = a.follows * Vector3.up;
        var trails = Vector3.ProjectOnPlane(-a.drag, along) * 0.3f;
        along = (along + trails).normalized;
        Put(a, point, along, faces, w, a.out_);
    }

    /// <summary>elbow below 0: where the clip has it.</summary>
    void Put(Arm a, Vector3 point, Vector3 fingers, Vector3 faces, float w, float elbow)
    {
        var body = transform.rotation;
        Vector3 ahead = body * Vector3.forward, outward = body * Vector3.right * a.side;
        // Where it is, and where it is wanted.
        var hand = Quaternion.Slerp(a.hand.rotation, Quaternion.LookRotation(fingers, faces) * a.handFrame, w);
        var wrist = Vector3.Lerp(a.hand.position, point - fingers * a.palm * scale, w);

        // The collar bone comes with an arm that is put out far or high.
        var reach = wrist - a.up.position;
        float length = (a.upper + a.lower) * scale;
        float comes = Mathf.Clamp01((reach.magnitude / length - 0.75f) / 0.3f) * w;
        if (a.collar != null && comes > 0f)
        {
            var turn = Quaternion.FromToRotation(a.up.position - a.collar.position, wrist - a.collar.position);
            turn.ToAngleAxis(out float angle, out var axis);
            if (angle > 180f) angle -= 360f;
            a.collar.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -9f, 9f) * comes, axis) * a.collar.rotation;
        }
        var pole = Vector3.ProjectOnPlane(a.fore.position - a.up.position, wrist - a.up.position).normalized;
        if (elbow >= 0f) pole = Vector3.Slerp(pole, (Vector3.down * (1f - elbow * 0.6f) + outward * elbow - ahead * 0.25f).normalized, w);
        Bend(a, wrist, pole, w);
        Short = Mathf.Max(Short, Vector3.Distance(a.hand.position, wrist));
        Turn(a, Limited(a, hand, w), w);
    }

    /// <summary>A wrist gives a good way up and down, and hardly any to its sides. What is more, the hand gives up.</summary>
    Quaternion Limited(Arm a, Quaternion hand, float w)
    {
        var frame = hand * Quaternion.Inverse(a.handFrame);
        var arm = Quaternion.Inverse(frame) * (a.hand.position - a.fore.position).normalized;
        float flat = Mathf.Atan2(arm.y, arm.z) * Mathf.Rad2Deg, aside = Mathf.Asin(Mathf.Clamp(arm.x, -1f, 1f)) * Mathf.Rad2Deg;
        float f = Mathf.Clamp(flat, -58f, 58f), s = Mathf.Clamp(aside, -26f, 26f);
        if (f == flat && s == aside) return hand;
        float c = Mathf.Cos(s * Mathf.Deg2Rad);
        var allowed = new Vector3(Mathf.Sin(s * Mathf.Deg2Rad), Mathf.Sin(f * Mathf.Deg2Rad) * c, Mathf.Cos(f * Mathf.Deg2Rad) * c);
        return Quaternion.Slerp(hand, frame * Quaternion.FromToRotation(allowed, arm) * a.handFrame, w);
    }

    /// <summary>Folds an arm so that its wrist is at a point, or as near as it goes. The rolls of its bones are the clip's at weight 0.</summary>
    void Bend(Arm a, Vector3 wrist, Vector3 pole, float w)
    {
        float u = a.upper * scale, l = a.lower * scale;
        var from = a.up.position;
        var to = wrist - from;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(u - l) + 0.03f, (u + l) * 0.992f);
        var dir = to.normalized;
        float cos = Mathf.Clamp((u * u + d * d - l * l) / (2f * u * d), -1f, 1f);
        var fold = Vector3.ProjectOnPlane(pole, dir).normalized;
        var elbow = from + dir * (cos * u) + fold * (Mathf.Sqrt(1f - cos * cos) * u);
        var end = from + dir * d;
        var up = Quaternion.LookRotation(elbow - from, fold) * a.upFrame;
        var kept = Quaternion.FromToRotation(a.fore.position - from, elbow - from) * a.up.rotation;
        a.up.rotation = Quaternion.Slerp(kept, up, w);
        var fore = Quaternion.LookRotation(end - elbow, fold) * a.foreFrame;
        kept = Quaternion.FromToRotation(a.hand.position - a.fore.position, end - a.fore.position) * a.fore.rotation;
        a.fore.rotation = Quaternion.Slerp(kept, fore, w);
    }

    /// <summary>Turns the hand, and shares the turn out along the forearm.</summary>
    void Turn(Arm a, Quaternion hand, float w)
    {
        var axis = (a.hand.position - a.fore.position).normalized;
        // How far the hand is turned over against the forearm, as they were bound.
        var level = a.fore.rotation * Quaternion.Inverse(a.foreFrame);
        var palmNow = Vector3.ProjectOnPlane(hand * Quaternion.Inverse(a.handFrame) * Vector3.up, axis);
        var palmRest = Vector3.ProjectOnPlane(level * RestPalm(a), axis);
        float over = palmNow.sqrMagnitude > 1e-4f && palmRest.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(palmRest, palmNow, axis) : 0f;
        a.fore.rotation = Quaternion.AngleAxis(over * 0.22f * w, axis) * a.fore.rotation;
        if (a.twist != null) a.twist.rotation = Quaternion.AngleAxis(over * 0.4f * w, axis) * (a.fore.rotation * a.twistOnFore);
        a.hand.rotation = hand;
    }

    /// <summary>The way the palm faced as it was bound, in the frame of the forearm.</summary>
    Vector3 RestPalm(Arm a)
    {
        int fore = Array.IndexOf(bones, a.fore), hand = Array.IndexOf(bones, a.hand);
        var f = pattern.BindPoses[fore].inverse.rotation * Quaternion.Inverse(a.foreFrame);
        var h = pattern.BindPoses[hand].inverse.rotation * Quaternion.Inverse(a.handFrame);
        return Quaternion.Inverse(f) * (h * Vector3.up);
    }

    // ---------------------------------------------------------------- out of its own body

    /// <summary>Out of its own trunk. Two hands that hold each other went out of it together already, and stay so.</summary>
    void Clear(Arm a, float much, float folded)
    {
        float dt = Time.deltaTime;
        Vector3 hand = Vector3.zero, elbow = Vector3.zero;
        if (Clears && much > 0.01f)
        {
            // Of the wrist, the knuckles and the finger tips, the one that is deepest in moves all of the hand.
            var inWrist = Out(a.hand.position, Wrist);
            var inHand = Out(a.knuckle.position, Hand);
            var inTip = a.tip != null ? Out(a.tip.position, Hand * 0.75f) : Vector3.zero;
            hand = Most(inWrist, Most(inHand, inTip)) * much * (1f - folded);
            elbow = Out(a.fore.position, Elbow) * much;
        }
        a.aside = Vector3.SmoothDamp(a.aside, transform.InverseTransformVector(hand), ref a.asideSpeed, 0.07f, 100f, Mathf.Max(1e-4f, dt));
        a.elbowAside = Vector3.SmoothDamp(a.elbowAside, transform.InverseTransformVector(elbow), ref a.elbowSpeed, 0.07f, 100f, Mathf.Max(1e-4f, dt));
        if (a.aside.sqrMagnitude < 1e-6f && a.elbowAside.sqrMagnitude < 1e-6f) return;
        var turn = a.hand.rotation;
        var wrist = a.hand.position + transform.TransformVector(a.aside);
        var pole = a.fore.position + transform.TransformVector(a.elbowAside) * 1.5f - (a.up.position + wrist) * 0.5f;
        Bend(a, wrist, pole, 0f);
        a.hand.rotation = turn;
    }

    static Vector3 Most(Vector3 a, Vector3 b) => a.sqrMagnitude > b.sqrMagnitude ? a : b;

    /// <summary>The shortest way out of the trunk and the thighs for something that thick at a point. Zero where it is clear.</summary>
    Vector3 Out(Vector3 point, float thick)
    {
        thick *= scale;
        var start = point;
        for (int round = 0; round < 2; round++)
            foreach (var l in trunk)
            {
                Vector3 a = Carried(l.boneA, l.a), b = Carried(l.boneB, l.b), axis = b - a;
                float along = Mathf.Clamp01(Vector3.Dot(point - a, axis) / Mathf.Max(1e-8f, axis.sqrMagnitude));
                var middle = a + axis * along;
                float r = Mathf.Lerp(l.ra, l.rb, along) * scale + thick;
                var d = point - middle;
                var side = (bones[l.boneA].localToWorldMatrix * pattern.BindPoses[l.boneA]).MultiplyVector(l.side).normalized;
                // Wider than it is deep: as wide as it is, and the same thickness round all of it.
                float wide = (r - thick) / Mathf.Max(0.3f, l.flat) + thick;
                var round_ = d - side * Vector3.Dot(d, side) * (1f - r / wide);
                float off = round_.magnitude;
                if (off < r && off > 1e-5f) point = middle + d * (r / off);
            }
        return point - start;
    }

    Vector3 Carried(int bone, float3 p) => (bones[bone].localToWorldMatrix * pattern.BindPoses[bone]).MultiplyPoint3x4(p);
}
