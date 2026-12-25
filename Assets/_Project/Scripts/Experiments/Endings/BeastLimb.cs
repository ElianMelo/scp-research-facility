using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One arm or leg of SCP-939 in its ending (EndingBeast). Its clip says how the limb swings; this says where it stands:
/// a hand or a foot that has come down stays on that spot of the floor until it is lifted, whatever the body does over
/// it, and one that is in the air goes from its last place to its next. A door frame is a place to put a hand like any
/// other (Grasp): it is taken in the middle of a step, borne on, and let go of before the arm would have to fold into
/// the chest.
///
/// The elbow and the knee are hinges. The limb is bent about the axis that it is bent about already and then swung to
/// where it is wanted, so there is nothing in it that could turn over. What is left free, the way the elbow points, is
/// looked for: easy on the wrist, clear of the walls and of its own trunk.
/// </summary>
public sealed class BeastLimb
{
    /// <summary>The edge of a door frame, and how a hand takes it: its palm on the inner side, its claws round the front.</summary>
    public sealed class Grasp
    {
        /// <summary>Where the knuckles are, how the hand is turned, and the way off the frame into the opening.</summary>
        public Vector3 knuckles, off;
        public Quaternion hand;
        /// <summary>How far along its line the body is when the hand gets there, and the part of a stride that it stays.</summary>
        public float lands, stays;
        /// <summary>How far each joint of each finger closes until it lies on the frame, in degrees.</summary>
        public float[,] bends;
        /// <summary>The part of its joints' range that the arm needs for it, at the most, and whose hand it is.</summary>
        public float strain, worth;
        public bool right;
    }

    /// <summary>A finger or a toe: its joints from the palm outwards, and where its claw ends on the last of them.</summary>
    sealed class Digit
    {
        public Transform[] joints;
        public Quaternion[] rest;
        /// <summary>How its first joint is turned when the hand is flat on the floor, from the way that the hand points.</summary>
        public Quaternion flat;
        /// <summary>Its parts as bound, from joint to joint and to the point of the claw, with the fingers ahead and the back of the hand up.</summary>
        public Vector3 from;
        public Vector3[] parts;
    }

    /// <summary>The part of a stride that a hand or a foot is on the floor (bake_939_motion.py: DUTY).</summary>
    public const float Duty = 0.69f;

    public readonly bool arm, right;
    readonly float beat;
    readonly Transform upper, lower, end, touch, palm;
    readonly Transform[] trunk;
    readonly Quaternion endRest, upperRest, palmFlat;
    readonly Vector3 along, thigh;   // the forearm in the hand's own space as bound, and the upper arm in its own
    readonly (float swing, float twist) upperGoes, endGoes;
    readonly float touchHeight, upperLong, lowerLong;
    // As bound, with the body facing ahead: the upper arm, the forearm, the axis of the elbow, and the knuckles from the wrist.
    readonly Vector3 upperBound, lowerBound, hingeBound, knuckles;
    readonly List<Digit> digits = new List<Digit>();

    /// <summary>It is on the floor, or has hold of the frame.</summary>
    public bool Down { get; private set; }
    public bool Holds { get; private set; }
    /// <summary>How far its claws are closed, 0 to 1.</summary>
    public float Clasp { get; private set; }
    /// <summary>It has come down there; true if on the frame.</summary>
    public event Action<Vector3, bool> Landed;

    Grasp grasp;
    bool fresh = true, reaching;
    float phase, stays = Duty, stoodAt, loose = 1f, swivel, swivelSpeed;
    Vector3 plant, carry;
    Quaternion carryTurn = Quaternion.identity;

    /// <summary>Made with the model standing as it was bound, at the root's own place.</summary>
    public BeastLimb(Transform root, Func<string, Transform> bone, bool arm, bool right, float beat, Transform[] trunk, EndingBeast.Claw[] claws)
    {
        this.arm = arm;
        this.right = right;
        this.beat = beat;
        this.trunk = trunk;
        string side = right ? ".R" : ".L";
        upper = bone((arm ? "UpArm" : "Thigh") + side);
        lower = bone((arm ? "DownArm" : "Shin") + side);
        end = bone((arm ? "Hand" : "Foot") + side);
        palm = arm ? end : bone("FootPad" + side);
        touch = bone((arm ? "Middle1" : "Toe2_1") + side);
        endRest = end.localRotation;
        along = Quaternion.Inverse(endRest) * end.localPosition.normalized;
        upperRest = upper.localRotation;
        thigh = lower.localPosition.normalized;
        upperGoes = EndingBeast.Joint.Reach(upper.name);
        endGoes = EndingBeast.Joint.Reach(end.name);
        upperLong = Vector3.Distance(upper.position, lower.position);
        lowerLong = Vector3.Distance(lower.position, end.position);
        upperBound = root.InverseTransformDirection(lower.position - upper.position).normalized;
        lowerBound = root.InverseTransformDirection(end.position - lower.position).normalized;
        hingeBound = Vector3.Cross(upperBound, lowerBound).normalized;
        knuckles = root.InverseTransformDirection(touch.position - end.position);
        palmFlat = Quaternion.Inverse(root.rotation) * palm.rotation;
        touchHeight = root.InverseTransformPoint(touch.position).y;
        foreach (string name in arm ? new[] { "Index", "Middle", "Ring", "Thumb" } : new[] { "Toe1_", "Toe2_", "Toe3_", "Toe4_" })
        {
            var joints = new List<Transform>();
            for (int i = 1; bone(name + i + side) is Transform t; i++) joints.Add(t);
            if (joints.Count == 0) continue;
            var d = new Digit { joints = joints.ToArray(), rest = new Quaternion[joints.Count], parts = new Vector3[joints.Count] };
            for (int i = 0; i < joints.Count; i++)
            {
                d.rest[i] = joints[i].localRotation;
                var next = joints[i].position + (joints[i].position - joints[Mathf.Max(0, i - 1)].position);
                if (i + 1 < joints.Count) next = joints[i + 1].position;
                else foreach (var c in claws) if (c.last == joints[i]) next = c.last.TransformPoint(c.point);
                d.parts[i] = root.InverseTransformDirection(next - joints[i].position);
            }
            d.flat = Quaternion.Inverse(root.rotation) * joints[0].rotation;
            d.from = root.InverseTransformDirection(joints[0].position - touch.position);
            digits.Add(d);
        }
    }

    /// <summary>The length of it, stretched out.</summary>
    public float Long => upperLong + lowerLong;

    /// <summary>It is to take hold of that when it gets there. Null: it only walks.</summary>
    public void Take(Grasp what) { grasp = what; }

    /// <summary>It has been put somewhere else: nothing it stood on counts any more.</summary>
    public void Lose()
    {
        fresh = true;
        Holds = reaching = false;
        Clasp = swivel = swivelSpeed = 0f;
        carry = Vector3.zero;
        carryTurn = Quaternion.identity;
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (6f * x - 15f) + 10f); }

    /// <summary>
    /// Puts it where it belongs, after all that moves the body has moved it. round: where in its stride the body is;
    /// heading: which way the part that the limb hangs from goes, in degrees; metres and stride: how far along its line
    /// it is and how far a stride takes it; walks: whether this is a walk at all, or one of its acts.
    /// </summary>
    public void Move(float round, float heading, float metres, float stride, float floor, bool walks, float dt)
    {
        float was = phase;
        phase = Mathf.Repeat(round - beat, 1f);
        var clip = touch.position;
        var turned = end.rotation;
        if (fresh)
        {
            fresh = false;
            loose = walks ? 0f : 1f;
            Down = phase < Duty;
            stays = Duty;
            plant = clip;
            stoodAt = heading;
        }
        else if (walks && loose >= 1f)
        {
            // Out of an act and into the walk: it stands where the act has left it.
            plant = clip;
            stoodAt = heading;
            Down = phase < Duty;
        }
        loose = Mathf.MoveTowards(loose, walks ? 0f : 1f, dt / 0.6f);
        if (walks && !Down && phase < was - 0.5f)
        {
            Down = true;
            Holds = reaching;
            reaching = false;
            stays = Holds ? grasp.stays : Duty;
            plant = clip + carry * 0f;
            stoodAt = heading;
            Landed?.Invoke(Holds ? grasp.knuckles : plant, Holds);
        }

        // Where it stands, if it does.
        float turn = Mathf.DeltaAngle(heading, stoodAt);
        // More than that no wrist gives: it turns on its claws.
        if (Mathf.Abs(turn) > 32f) { stoodAt = heading + Mathf.Sign(turn) * 32f; turn = Mathf.Sign(turn) * 32f; }
        var at = Holds ? grasp.knuckles : new Vector3(plant.x, floor + touchHeight, plant.z);
        var rot = Holds ? grasp.hand : Quaternion.AngleAxis(turn, Vector3.up) * turned;
        if (Down && walks && phase >= stays && phase - was < 0.5f)
        {
            Down = Holds = false;
            carry = at - clip;
            carryTurn = rot * Quaternion.Inverse(turned);
            // The step that ends on the frame is the one that would come down nearest to where it is to be taken.
            reaching = grasp != null && Mathf.Abs(metres + (1f - phase) * stride - grasp.lands) < stride * 0.5f;
        }
        float flat = 1f, held = Holds ? 1f : 0f;
        if (!Down)
        {
            float u = Mathf.InverseLerp(stays, 1f, phase), left = 1f - Ease(u / 0.94f);
            at = clip + carry * left;
            rot = Quaternion.Slerp(Quaternion.identity, carryTurn, left) * turned;
            // One that is held up is never quite still.
            float t = Time.time * 0.9f + beat * 40f;
            at += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 0.6f, Mathf.PerlinNoise(t, t) - 0.5f) * (0.022f * Mathf.Sin(u * Mathf.PI));
            at.y = Mathf.Max(at.y, floor + touchHeight);
            flat = Mathf.Max(1f - Ease(u / 0.35f), Ease((u - 0.82f) / 0.18f));
            if (reaching)
            {
                // From the opening's side on to it.
                held = Ease(u / 0.86f);
                at = Vector3.Lerp(at, grasp.knuckles + grasp.off * (0.09f * (1f - Ease((u - 0.55f) / 0.42f))), held);
                rot = Quaternion.Slerp(rot, grasp.hand, held);
                flat *= 1f - held;
            }
        }
        if (Holds) flat = 0f;
        float free = Ease(loose);
        at = Vector3.Lerp(at, clip, free);
        rot = Quaternion.Slerp(rot, turned, free);
        flat *= 1f - free;
        Clasp = Mathf.MoveTowards(Clasp, Holds && walks ? 1f : 0f, dt / (Holds ? 0.9f : 0.3f));

        // The whole hand goes there as it is, the arm after it.
        var wrist = at - rot * (Quaternion.Inverse(turned) * (clip - end.position));
        Reach(wrist);
        Lie(rot, held, free, dt);
        if (arm) Pronate(rot);
        end.rotation = rot;
        Close(flat);
    }

    /// <summary>Two bones to a point: bent about their own hinge until they are as long as the way there, then swung to it.</summary>
    void Reach(Vector3 goal)
    {
        Vector3 a = upper.position, b = lower.position, c = end.position;
        var to = goal - a;
        float far = Mathf.Clamp(to.magnitude, Mathf.Abs(upperLong - lowerLong) + 0.04f, Long * 0.992f);
        var hinge = Vector3.Cross(b - a, c - b);
        if (hinge.sqrMagnitude < 1e-8f) return;
        hinge.Normalize();
        float Corner(float x, float y, float opposite) => Mathf.Acos(Mathf.Clamp((x * x + y * y - opposite * opposite) / (2f * x * y), -1f, 1f)) * Mathf.Rad2Deg;
        float near = (c - a).magnitude;
        float bent = Corner(upperLong, near, lowerLong), bends = Corner(upperLong, far, lowerLong);
        float open = Corner(upperLong, lowerLong, near), opens = Corner(upperLong, lowerLong, far);
        upper.rotation = Quaternion.AngleAxis(bent - bends, hinge) * upper.rotation;
        lower.rotation = Quaternion.AngleAxis(open - opens, hinge) * lower.rotation;
        upper.rotation = Quaternion.FromToRotation(end.position - a, to) * upper.rotation;
    }

    /// <summary>
    /// Which way the elbow points, about the line from the shoulder to the hand. It is left where the clip has it unless
    /// something stands there, or the hand has hold of something and the wrist would be wrung.
    /// </summary>
    void Lie(Quaternion hand, float held, float free, float dt)
    {
        Vector3 a = upper.position, c = end.position, b = lower.position;
        var axis = (c - a).normalized;
        var ahead = Vector3.ProjectOnPlane(trunk[trunk.Length - 1].position - trunk[0].position, Vector3.up).normalized * 0.10f;
        float best = 0f, least = float.MaxValue;
        float widest = Mathf.Lerp(arm ? 96f : 48f, 150f, held);
        for (int i = -10; i <= 10 && free < 1f; i++)
        {
            float by = widest * i / 10f;
            var way = Quaternion.AngleAxis(by, axis);
            var elbow = a + way * (b - a);
            var half = (elbow + c) * 0.5f;
            float cost = Sq(by / 60f) * Mathf.Lerp(1f, 0.05f, held) + Sq((by - swivel) / 70f);
            // A frame is hollow: from the inside of it nothing is felt, so what stands between is asked for as well.
            if (Physics.CheckSphere(elbow, 0.075f, ~0, QueryTriggerInteraction.Ignore) || Physics.Linecast(a, elbow, ~0, QueryTriggerInteraction.Ignore)) cost += 5f;
            if (Physics.CheckSphere(elbow + ahead, 0.075f, ~0, QueryTriggerInteraction.Ignore) || Physics.Linecast(a, elbow + ahead * 2f, ~0, QueryTriggerInteraction.Ignore)) cost += 2.5f;
            if (Physics.CheckSphere(half, 0.05f, ~0, QueryTriggerInteraction.Ignore)) cost += 3f;
            Split(Quaternion.Inverse(upperRest) * (Quaternion.Inverse(upper.parent.rotation) * (way * upper.rotation)), thigh, out float raised, out float rolled);
            cost += Over(raised, upperGoes.swing) + Over(rolled, upperGoes.twist);
            if (arm)
            {
                // Clear of its own ribs, which are about as thick as that.
                foreach (var p in new[] { elbow, half, Vector3.Lerp(half, c, 0.6f) }) cost += Sq(Mathf.Max(0f, 0.27f - ToTrunk(p)) / 0.06f);
                if (held > 0f)
                {
                    Split(Quaternion.Inverse(endRest) * (Quaternion.Inverse(way * lower.rotation) * hand), along, out float swing, out float twist);
                    // Half of the turn is the forearm's.
                    cost += held * (Over(swing, endGoes.swing) + Over(twist * 0.5f, endGoes.twist));
                }
            }
            if (cost < least) { least = cost; best = by; }
        }
        swivel = Mathf.SmoothDamp(swivel, best * (1f - free), ref swivelSpeed, 0.16f, 260f, Mathf.Max(dt, 1e-4f));
        upper.rotation = Quaternion.AngleAxis(swivel, axis) * upper.rotation;
    }

    static float Sq(float x) => x * x;
    /// <summary>What it costs to bring a joint near to where it stops: nothing until two thirds of the way.</summary>
    static float Over(float angle, float most) => Sq(Mathf.Max(0f, Mathf.Abs(angle) / most - 0.62f) / 0.16f);

    float ToTrunk(Vector3 p)
    {
        float near = float.MaxValue;
        for (int i = 0; i + 1 < trunk.Length; i++)
        {
            Vector3 a = trunk[i].position, d = trunk[i + 1].position - a;
            near = Mathf.Min(near, (p - a - d * Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude)).magnitude);
        }
        return near;
    }

    /// <summary>How far a turn swings an axis, and how far it turns about it.</summary>
    public static void Split(Quaternion turn, Vector3 axis, out float swing, out float twist)
    {
        if (turn.w < 0f) turn = new Quaternion(-turn.x, -turn.y, -turn.z, -turn.w);
        twist = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis), turn.w) * Mathf.Rad2Deg;
        twist = Mathf.DeltaAngle(0f, twist);
        swing = Vector3.Angle(axis, turn * axis);
    }

    /// <summary>Half of what the hand is turned over by is turned in the forearm, as in any arm, and not wrung out of the wrist.</summary>
    void Pronate(Quaternion hand)
    {
        Split(Quaternion.Inverse(endRest) * (Quaternion.Inverse(lower.rotation) * hand), along, out _, out float twist);
        lower.rotation = Quaternion.AngleAxis(twist * 0.5f, (end.position - lower.position).normalized) * lower.rotation;
    }

    /// <summary>
    /// The digits. On the floor they lie flat while the palm peels off over them. On a frame they close one after the
    /// other, each joint until it lies on it.
    /// </summary>
    void Close(float flat)
    {
        var points = Vector3.ProjectOnPlane(palm.rotation * Quaternion.Inverse(palmFlat) * Vector3.forward, Vector3.up);
        var level = points.sqrMagnitude > 0.01f ? Quaternion.LookRotation(points) : Quaternion.identity;
        var across = arm ? end.rotation * Quaternion.Inverse(palmFlat) * Vector3.right : Vector3.zero;
        for (int i = 0; i < digits.Count; i++)
        {
            var d = digits[i];
            // The thumb is behind the palm, and comes up with it.
            if (flat > 0.001f && !(arm && i == 3)) d.joints[0].rotation = Quaternion.Slerp(d.joints[0].rotation, level * d.flat, flat);
            if (Clasp <= 0f || grasp?.bends == null) continue;
            float close = Ease((Clasp - 0.16f * i) / 0.45f);
            for (int j = 0; j < d.joints.Length && j < 3; j++) d.joints[j].localRotation = Quaternion.Slerp(d.joints[j].localRotation, d.rest[j], Ease(Clasp / 0.3f));
            for (int j = 0; j < d.joints.Length && j < 3; j++) d.joints[j].rotation = Quaternion.AngleAxis(Mathf.Lerp(j == 0 ? -12f : 0f, grasp.bends[i, j], close), across) * d.joints[j].rotation;
        }
    }

    // ---------------------------------------------------------------- a frame to take hold of

    /// <summary>One side of a doorway: the front edge of its inner face, on the floor, and the ways into the room and into the frame.</summary>
    public struct Side { public Vector3 edge, inward, into; }

    /// <summary>How thick the hand is under its knuckles, and how deep the frame's inner face goes.</summary>
    const float Thick = 0.05f, Deep = 0.24f;

    /// <summary>
    /// The part of its joints' range that this arm needs to hold its hand somewhere, with the elbow where that is easiest.
    /// Nothing is moved: it is worked out from how it was bound. More than 1 can't be done. body: which way the chest goes.
    /// </summary>
    float Strain(Vector3 shoulder, Quaternion body, Vector3 wrist, Quaternion hand, in Side one, in Side two)
    {
        var to = wrist - shoulder;
        float d = to.magnitude, least = 9f;
        if (d > Long * 0.96f || d < 0.42f) return least;
        var axis = to / d;
        float cos = (upperLong * upperLong + d * d - lowerLong * lowerLong) / (2f * upperLong * d);
        var off = Vector3.Cross(axis, Vector3.up).normalized * (Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos)) * upperLong);
        var bound = Quaternion.LookRotation(upperBound, hingeBound);
        var boundLow = Quaternion.LookRotation(lowerBound, hingeBound);
        var back = Quaternion.Inverse(body);
        for (int i = 0; i < 15; i++)
        {
            var elbow = shoulder + axis * (cos * upperLong) + Quaternion.AngleAxis(i * 24f, axis) * off;
            Vector3 up = elbow - shoulder, low = wrist - elbow, hinge = Vector3.Cross(up, low);
            var turnedLow = Quaternion.LookRotation(low, hinge) * Quaternion.Inverse(boundLow);
            Split(back * (Quaternion.LookRotation(up, hinge) * Quaternion.Inverse(bound)), upperBound, out float raised, out float rolled);
            float need = Mathf.Max(raised / upperGoes.swing, Mathf.Abs(rolled) / upperGoes.twist);
            if (need >= least) continue;
            Split(Quaternion.Inverse(turnedLow) * hand, lowerBound, out float bent, out float turned);
            need = Mathf.Max(need, Mathf.Max(bent / endGoes.swing, Mathf.Abs(turned) * 0.5f / endGoes.twist));
            if (need >= least || Blocked(elbow, low, one) || Blocked(elbow, low, two)) continue;
            // Not through its own chest and neck.
            var ahead = body * Vector3.forward;
            var chest = shoulder - body * new Vector3(right ? 0.2f : -0.2f, 0f, 0.2f);
            bool through = false;
            for (int k = 0; k < 5 && !through; k++)
            {
                var p = elbow + low * (k * 0.24f) - chest;
                through = Vector3.ProjectOnPlane(p, ahead).magnitude < 0.21f && Vector3.Dot(p, ahead) > -0.7f;
            }
            if (!through) least = need;
        }
        return least;
    }

    static bool Blocked(Vector3 elbow, Vector3 low, in Side s)
    {
        for (int k = 0; k < 5; k++)
        {
            var p = elbow + low * (k * 0.235f) - s.edge;
            float x = Vector3.Dot(p, s.into), z = Vector3.Dot(p, s.inward);
            if (x > -0.035f && z > -Deep - 0.05f && z < 0.03f) return true;
        }
        return false;
    }

    /// <summary>
    /// How this hand best takes one side of a doorway as the body goes along a line, or null if its joints don't go there:
    /// every height, slant and turn of the hand is tried, and the one is taken that is easy for the longest way. body: where
    /// the shoulder is, and which way the chest goes, when the body is that far along. shown: how well a hand there is seen
    /// at that moment, from 0 to 1.
    /// </summary>
    public Grasp Plan(Side side, Side other, Func<float, (Vector3 shoulder, Quaternion chest)> body, Func<Vector3, Vector3, float, float> shown, float from, float to, float stride)
    {
        const float Grain = 0.05f, Easy = 0.84f;
        int many = Mathf.CeilToInt((to - from) / Grain);
        var at = new (Vector3 shoulder, Quaternion chest)[many];
        for (int i = 0; i < many; i++) at[i] = body(from + i * Grain);
        Grasp best = null;
        float most = 0f;
        for (float height = 0.42f; height < 0.95f; height += 0.13f)
            for (float slant = 0f; slant <= 90f; slant += 18f)
                for (float round = -20f; round <= 20f; round += 20f)
                {
                    var off = -side.into;
                    var points = Quaternion.AngleAxis(slant, Vector3.Cross(side.inward, Vector3.up)) * side.inward;
                    var turned = Quaternion.AngleAxis(round, Vector3.up) * Quaternion.LookRotation(points, off);
                    // Slanted, its fingers go round the edge; upright, all of it lies on the inner face.
                    float before = Mathf.Lerp(0.035f, 0.09f, slant / 90f);
                    var knuckle = side.edge + Vector3.up * height + off * Thick - side.inward * before;
                    var wrist = knuckle - turned * knuckles;
                    float sum = 0f;
                    int begins = -1;
                    for (int i = 0; i <= many; i++)
                    {
                        float need = i < many ? Strain(at[i].shoulder, at[i].chest, wrist, turned, side, other) : 9f;
                        if (need < Easy) { if (begins < 0) { begins = i; sum = 0f; } sum += need; }
                        if (begins < 0 || need < Easy && (i - begins) * Grain < 0.56f * stride) continue;
                        float way = (i - begins) * Grain, mean = sum / Mathf.Max(1, i - begins);
                        // A hand by the edge, with its claws round it, is worth having.
                        float worth = Mathf.Min(way, 0.56f * stride) * (1.2f - mean) * (1f + 0.35f * Mathf.Cos(slant * Mathf.Deg2Rad)) * (1f + 0.6f * (height - 0.4f));
                        if (way >= 0.24f) worth *= 0.15f + shown(knuckle, off, from + begins * Grain);
                        if (way >= 0.24f && worth > most)
                        {
                            most = worth;
                            best = new Grasp { knuckles = knuckle, off = off, hand = turned * palmFlat, lands = from + begins * Grain, stays = Mathf.Min(0.56f, way / stride), strain = mean, worth = worth, right = right };
                            pose = turned;
                        }
                        begins = -1;
                    }
                }
        if (best != null) Bend(best, side);
        return best;
    }

    Quaternion pose;

    void Bend(Grasp g, Side side)
    {
        // Each joint closes until its part of the finger touches the frame, or as far as it goes.
        var axis = pose * Vector3.right;
        bool Solid(Vector3 p, float skin) => Vector3.Dot(p - side.edge, side.into) > -skin && Vector3.Dot(p - side.edge, side.inward) < skin
            || Physics.CheckSphere(p, skin, ~0, QueryTriggerInteraction.Ignore);
        g.bends = new float[digits.Count, 3];
        for (int i = 0; i < digits.Count; i++)
        {
            var d = digits[i];
            var at = g.knuckles + pose * d.from;
            float sum = 0f;
            for (int j = 0; j < 3 && j < d.parts.Length; j++)
            {
                // Its claws are arched as they grow: laid on something flat they open first. The last part is a claw, and goes in a little.
                float most = i == 3 ? 24f : j == 0 ? 58f : j == 1 ? 74f : 52f, bend = j == 0 ? -34f : -42f, skin = j == 0 ? 0.020f : j == 1 ? 0.014f : 0.006f;
                var part = pose * d.parts[j];
                bool Touches(float by)
                {
                    var p = Quaternion.AngleAxis(sum + by, axis) * part;
                    return Solid(at + p, skin) || Solid(at + p * 0.75f, skin) || Solid(at + p * 0.5f, skin);
                }
                while (bend + 2f <= most && !Touches(bend + 2f)) bend += 2f;
                g.bends[i, j] = bend;
                sum += bend;
                at += Quaternion.AngleAxis(sum, axis) * part;
            }
        }
    }
}
