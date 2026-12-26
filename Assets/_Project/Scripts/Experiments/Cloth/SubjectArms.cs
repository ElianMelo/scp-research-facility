using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// SCP-049's arms, on top of whatever clip it is in and under its cloth (SubjectCloak):
///   they stay out of its own body: a clip that was made for a thinner man puts its hands into the robe, and then the
///   whole arm goes round it, elbow first;
///   and a hand can be put out to a place (Reach): the collar bone goes with it, the elbow hangs to its own side, the
///   forearm turns over along its whole length and not at the wrist, the palm faces the way it is told and each finger is
///   bent as much as it is told.
/// </summary>
[DefaultExecutionOrder(20)]
public sealed class SubjectArms : MonoBehaviour
{
    /// <summary>How a hand is held: how far each finger is bent (0 straight, 1 a fist), from thumb to little finger, and how far they are spread.</summary>
    [Serializable] public struct Shape
    {
        public float thumb, index, middle, ring, little, spread;
        public Shape(float thumb, float index, float middle, float ring, float little, float spread) => (this.thumb, this.index, this.middle, this.ring, this.little, this.spread) = (thumb, index, middle, ring, little, spread);
        public static Shape Lerp(Shape a, Shape b, float t) => new Shape(Mathf.Lerp(a.thumb, b.thumb, t), Mathf.Lerp(a.index, b.index, t), Mathf.Lerp(a.middle, b.middle, t), Mathf.Lerp(a.ring, b.ring, t), Mathf.Lerp(a.little, b.little, t), Mathf.Lerp(a.spread, b.spread, t));
        /// <summary>A hand that does nothing.</summary>
        public static readonly Shape Loose = new Shape(0.2f, 0.22f, 0.3f, 0.36f, 0.4f, 0.15f);
        /// <summary>Held out to somebody, to be seen to be empty.</summary>
        public static readonly Shape Open = new Shape(0.06f, 0.07f, 0.1f, 0.15f, 0.21f, 0.28f);
        /// <summary>Two fingers that feel for a pulse.</summary>
        public static readonly Shape Feels = new Shape(0.12f, 0.12f, 0.15f, 0.5f, 0.6f, 0.05f);
        /// <summary>Finger and thumb round something thin.</summary>
        public static readonly Shape Holds = new Shape(0.42f, 0.42f, 0.5f, 0.62f, 0.68f, 0f);
    }

    sealed class Arm
    {
        public float side;                                    // 1 is its right
        public Transform collar, up, fore, twist, hand, knuckle;
        public float upper, lower, palm;
        // As the model was bound, each against the bone that it hangs on.
        public Quaternion upFrame, foreFrame, handFrame, twistOnFore;
        public Transform[][] fingers = new Transform[5][];
        public Quaternion[][] straight = new Quaternion[5][]; // on the bone before
        public Vector3[] bends = new Vector3[5], spreads = new Vector3[5];
        // What it is told this frame.
        public int told = -1;
        public Vector3 point, along, faces;
        public float weight, out_;
        public Shape shape;
        // How far it is being kept out of the body.
        public Vector3 aside, asideSpeed, elbowAside, elbowSpeed;
        public Vector3 at;
    }

    static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
    static readonly string[] Trunk = { "Pelvis", "Belly", "Chest", "Thigh.L", "Thigh.R" };
    /// <summary>What there is between the shapes of the body and the bones of a hand, a wrist and an elbow (metres): the cloth and themselves.</summary>
    const float Hand = 0.047f, Wrist = 0.055f, Elbow = 0.045f;

    readonly Arm[] arms = new Arm[2];
    readonly List<ClothPattern.Limb> trunk = new List<ClothPattern.Limb>();
    ClothPattern pattern;
    Transform[] bones;
    float scale;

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
    }

    Arm Of(float side, string end)
    {
        int Index(string n) => Array.IndexOf(pattern.BoneNames, n + end);
        Matrix4x4 Bound(int i) => pattern.BindPoses[i].inverse;
        Vector3 Place(string n) => Bound(Index(n)).GetColumn(3);
        Quaternion Way(string n) => Bound(Index(n)).rotation;
        Transform Bone(string n) => Index(n) >= 0 ? bones[Index(n)] : null;
        var a = new Arm { side = side, collar = Bone("Shoulder"), up = Bone("UpArm"), fore = Bone("DownArm"), twist = Bone("ArmRotation"), hand = Bone("Hand"), knuckle = Bone("Middle1") };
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
        for (int f = 0; f < 5; f++)
        {
            a.fingers[f] = new Transform[3];
            a.straight[f] = new Quaternion[3];
            for (int k = 0; k < 3; k++)
            {
                string name = Fingers[f] + (k + 1), before = k == 0 ? "Hand" : Fingers[f] + k;
                a.fingers[f][k] = Bone(name);
                if (Index(name) >= 0) a.straight[f][k] = Quaternion.Inverse(Way(before)) * Way(name);
            }
            // Bent towards the palm, the thumb across it. In the space of the hand as it was bound.
            var way = (Place(Fingers[f] + "3") - Place(Fingers[f] + "1")).normalized;
            var over = f == 0 ? (Place("Pinky1") - Place("Index1")).normalized + palm * 0.6f : palm;
            a.bends[f] = Quaternion.Inverse(Way("Hand")) * Vector3.Cross(way, over).normalized;
            a.spreads[f] = Quaternion.Inverse(Way("Hand")) * palm * side;
        }
        a.at = wrist;
        return a;
    }

    /// <summary>
    /// For this frame: puts the middle of a hand (its knuckles) at a point, the fingers along a way and the palm facing
    /// another. weight goes from the clip to that; elbow swings it out to its own side (0 hangs straight down, 1 level).
    /// </summary>
    public void Reach(bool right, Vector3 point, Vector3 along, Vector3 faces, Shape shape, float weight = 1f, float elbow = 0.35f)
    {
        var a = arms[right ? 0 : 1];
        (a.told, a.point, a.along, a.faces, a.shape, a.weight, a.out_) = (Time.frameCount, point, along, faces, shape, Mathf.Clamp01(weight), elbow);
    }

    /// <summary>Where the middle of a hand is.</summary>
    public Vector3 At(bool right) => arms[right ? 0 : 1].at;
    /// <summary>How far a hand is from where it was sent, when it is out of its reach.</summary>
    public float Short { get; private set; }

    void LateUpdate()
    {
        if (pattern == null || arms[0] == null || arms[0].up == null) return;
        scale = Mathf.Abs(transform.lossyScale.y);
        Short = 0f;
        foreach (var a in arms)
        {
            bool told = a.told == Time.frameCount && a.weight > 0.001f;
            if (told) Put(a);
            Clear(a, told ? 1f - a.weight : 1f);
            a.at = a.knuckle.position;
        }
    }

    // ---------------------------------------------------------------- a hand put out

    void Put(Arm a)
    {
        float w = a.weight;
        var body = transform.rotation;
        Vector3 ahead = body * Vector3.forward, outward = body * Vector3.right * a.side;
        // Where the clip has it, and where it is wanted.
        Vector3 along = Vector3.Slerp((a.knuckle.position - a.hand.position).normalized, a.along.normalized, w).normalized;
        var handNow = a.hand.rotation;
        var handGoal = Quaternion.LookRotation(a.along, a.faces) * a.handFrame;
        var hand = Quaternion.Slerp(handNow, handGoal, w);
        var wrist = Vector3.Lerp(a.hand.position, a.point - a.along.normalized * a.palm * scale, w);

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
        var clip = Vector3.ProjectOnPlane(a.fore.position - a.up.position, wrist - a.up.position).normalized;
        var pole = Vector3.Slerp(clip, (Vector3.down * (1f - a.out_ * 0.6f) + outward * a.out_ - ahead * 0.25f).normalized, w);
        Bend(a, wrist, pole, w);
        Short = Mathf.Max(Short, Vector3.Distance(a.hand.position, wrist));

        // A wrist gives about 50 degrees. What is more, the hand gives up.
        var forearm = (a.hand.position - a.fore.position).normalized;
        float bent = Vector3.Angle(forearm, along);
        if (bent > 50f) hand = Quaternion.FromToRotation(along, Vector3.RotateTowards(along, forearm, (bent - 50f) * Mathf.Deg2Rad, 0f)) * hand;
        Turn(a, hand, w);
        Close(a, w);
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

    void Close(Arm a, float w)
    {
        for (int f = 0; f < 5; f++)
        {
            float bend = f switch { 0 => a.shape.thumb, 1 => a.shape.index, 2 => a.shape.middle, 3 => a.shape.ring, _ => a.shape.little };
            float spread = f == 0 ? 0f : (2.3f - f) * a.shape.spread * 9f;
            var on = a.hand.rotation;
            for (int k = 0; k < 3; k++)
            {
                var bone = a.fingers[f][k];
                if (bone == null) continue;
                // As it was bound, on the hand as it is now, and bent there.
                on = on * a.straight[f][k];
                float most = f == 0 ? (k == 0 ? 35f : 50f) : k == 0 ? 75f : k == 1 ? 95f : 60f;
                var turn = Quaternion.AngleAxis(bend * most, a.hand.rotation * a.bends[f]);
                if (k == 0) turn = turn * Quaternion.AngleAxis(spread, a.hand.rotation * a.spreads[f]);
                on = turn * on;
                bone.rotation = Quaternion.Slerp(bone.rotation, on, w);
            }
        }
    }

    // ---------------------------------------------------------------- out of its own body

    void Clear(Arm a, float much)
    {
        float dt = Time.deltaTime;
        Vector3 hand = Vector3.zero, elbow = Vector3.zero;
        if (Clears && much > 0.01f)
        {
            // Of the wrist, the knuckles and the finger tips, the one that is deepest in moves all of the hand.
            var inWrist = Out(a.hand.position, Wrist);
            var inHand = Out(a.knuckle.position, Hand);
            var middle = a.fingers[2][2];
            var inTip = middle != null ? Out(middle.position, Hand * 0.75f) : Vector3.zero;
            hand = Most(inWrist, Most(inHand, inTip)) * much;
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
