using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One arm or leg of SCP-939 (EndingBeast). Its clip says how the limb swings; this says where it stands: a hand or a
/// foot that has come down stays on that spot of the floor until it is lifted, whatever the body does over it, and one
/// that is in the air goes from its last place to its next. In a walk (Move) the stride says when each is lifted. When
/// it stands, turns on the spot or does something (Stand), one that the body has left behind takes a step of its own.
///
/// The elbow and the knee are hinges. The limb is bent about the axis that it is bent about already and then swung to
/// where it is wanted, so there is nothing in it that could turn over. What is left free, the way the elbow points, is
/// looked for: clear of the walls and of its own trunk.
/// </summary>
public sealed class BeastLimb
{
    /// <summary>The part of a stride that a hand or a foot is on the floor (bake_939_motion.py: DUTY).</summary>
    public const float Duty = 0.69f;

    readonly bool arm;
    readonly float beat;
    readonly Transform upper, lower, end, touch, palm;
    readonly Transform[] trunk;
    readonly Quaternion endRest, upperRest, palmFlat;
    readonly Vector3 along, thigh;   // the forearm in the hand's own space as bound, and the upper arm in its own
    readonly (float swing, float twist) upperGoes;
    readonly float touchHeight, upperLong, lowerLong;
    // Its fingers or toes, and how each is turned when the hand is flat on the floor, from the way that the hand points.
    readonly List<(Transform joint, Quaternion flat)> digits = new List<(Transform, Quaternion)>();

    /// <summary>It has come down there.</summary>
    public event Action<Vector3> Landed;

    bool fresh = true, down;
    float phase, stoodAt, loose = 1f, swivel, swivelSpeed, sought;
    /// <summary>In how many frames it feels once for what is in its elbow's way.</summary>
    public int Every = 1;
    Vector3 plant, carry;
    Quaternion carryTurn = Quaternion.identity;

    /// <summary>Made with the model standing as it was bound, at the root's own place.</summary>
    public BeastLimb(Transform root, Func<string, Transform> bone, bool arm, bool right, float beat, Transform[] trunk)
    {
        this.arm = arm;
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
        upperLong = Vector3.Distance(upper.position, lower.position);
        lowerLong = Vector3.Distance(lower.position, end.position);
        palmFlat = Quaternion.Inverse(root.rotation) * palm.rotation;
        touchHeight = root.InverseTransformPoint(touch.position).y;
        // Not its thumb: that is behind the palm, and comes up with it.
        foreach (string name in arm ? new[] { "Index1", "Middle1", "Ring1" } : new[] { "Toe1_1", "Toe2_1", "Toe3_1", "Toe4_1" })
            if (bone(name + side) is Transform t) digits.Add((t, Quaternion.Inverse(root.rotation) * t.rotation));
    }

    /// <summary>It has been put somewhere else: nothing it stood on counts any more.</summary>
    public void Lose()
    {
        fresh = true;
        stands = hurries = false;
        swivel = swivelSpeed = sought = 0f;
        carry = Vector3.zero;
        carryTurn = Quaternion.identity;
    }

    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (6f * x - 15f) + 10f); }

    /// <summary>
    /// Puts it where it belongs, after all that moves the body has moved it. round: where in its stride the body is;
    /// heading: which way the part that the limb hangs from goes, in degrees; walks: whether this is a walk at all, or
    /// one of its acts.
    /// </summary>
    public void Move(float round, float heading, float floor, bool walks, float dt, float letsGo = 0.6f)
    {
        float was = phase;
        phase = Mathf.Repeat(round - beat, 1f);
        var clip = touch.position;
        var turned = end.rotation;
        if (stands) Leave(clip, turned);
        // Put somewhere, or out of an act and into the walk: it stands where it is.
        if (fresh || walks && loose >= 1f)
        {
            if (fresh) loose = walks ? 0f : 1f;
            fresh = false;
            down = phase < Duty;
            plant = clip;
            stoodAt = heading;
        }
        loose = Mathf.MoveTowards(loose, walks ? 0f : 1f, dt / letsGo);
        // It was in the air when the walk began, at no matter what part of the stride: it catches up with its clip first.
        if (hurries)
        {
            carry *= Mathf.Exp(-14f * dt);
            carryTurn = Quaternion.Slerp(Quaternion.identity, carryTurn, Mathf.Exp(-14f * dt));
        }
        bool late = hurries && carry.sqrMagnitude >= 4e-4f;
        if (walks && !down && !late && (hurries ? phase < Duty : phase < was - 0.5f))
        {
            down = true;
            hurries = false;
            plant = clip;
            stoodAt = heading;
            Landed?.Invoke(plant);
        }

        // Where it stands, if it does.
        float turn = Mathf.DeltaAngle(heading, stoodAt);
        // More than that no wrist gives: it turns on its claws.
        if (Mathf.Abs(turn) > 32f) { stoodAt = heading + Mathf.Sign(turn) * 32f; turn = Mathf.Sign(turn) * 32f; }
        var at = new Vector3(plant.x, floor + touchHeight, plant.z);
        var rot = Quaternion.AngleAxis(turn, Vector3.up) * turned;
        if (down && walks && phase >= Duty && was < Duty)
        {
            down = false;
            carry = at - clip;
            carryTurn = rot * Quaternion.Inverse(turned);
        }
        float flat = 1f;
        if (!down)
        {
            float u = Mathf.InverseLerp(Duty, 1f, phase), left = hurries ? 1f : 1f - Ease(u / 0.94f);
            at = clip + carry * left;
            rot = Quaternion.Slerp(Quaternion.identity, carryTurn, left) * turned;
            // One that is held up is never quite still.
            float t = Time.time * 0.9f + beat * 40f;
            at += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 0.6f, Mathf.PerlinNoise(t, t) - 0.5f) * (0.022f * Mathf.Sin(u * Mathf.PI));
            at.y = Mathf.Max(at.y, floor + touchHeight);
            flat = Mathf.Max(1f - Ease(u / 0.35f), Ease((u - 0.82f) / 0.18f));
        }
        float free = Ease(loose);
        at = Vector3.Lerp(at, clip, free);
        rot = Quaternion.Slerp(rot, turned, free);

        Put(at, rot, clip, turned, flat, free, dt);
    }

    /// <summary>The whole hand goes there as it is, the arm after it.</summary>
    void Put(Vector3 at, Quaternion rot, Vector3 clip, Quaternion turned, float flat, float free, float dt)
    {
        last = at;
        lastTurn = rot;
        Reach(at - rot * (Quaternion.Inverse(turned) * (clip - end.position)));
        Lie(free, dt);
        if (arm) Pronate(rot);
        end.rotation = rot;
        Close(flat * (1f - free));
    }

    // ---------------------------------------------------------------- standing

    enum Foot { Down, Steps, Clip }
    Foot foot;
    bool stands, hurries;
    float stepped, takes, lift, slack = 0.1f;
    Vector3 last, stepsFrom;
    Quaternion lastTurn = Quaternion.identity, stepsTurn = Quaternion.identity;

    /// <summary>It is on its way to another place on the floor, and bears nothing.</summary>
    public bool Airborne => stands ? foot != Foot.Down : !down;
    /// <summary>How far it stands from where the body would have it (m, and what it is turned by counts as well).</summary>
    public float Astray { get; private set; }

    /// <summary>
    /// Puts it where it belongs while the body stands, turns on the spot or does something. A foot that the clip has on
    /// the floor is held there; one that the clip lifts goes with the clip. When the body has turned away from over it
    /// it takes a step, if it may: not while another one is in the air. turning: degrees a second that the body turns
    /// by, about pivot.
    /// </summary>
    public void Stand(float heading, float floor, float turning, Vector3 pivot, bool may, float dt)
    {
        var clip = touch.position;
        var turned = end.rotation;
        float ground = floor + touchHeight;
        bool low = clip.y < ground + 0.05f;
        if (fresh || !stands)
        {
            if (fresh || loose >= 1f)
            {
                last = clip;
                lastTurn = turned;
                plant = clip;
                stoodAt = heading;
                foot = low ? Foot.Down : Foot.Clip;
                carry = Vector3.zero;
                carryTurn = Quaternion.identity;
            }
            else if (down && loose < 0.05f) foot = Foot.Down;
            else Step(0.28f);
            hurries = false;
            fresh = false;
            stands = true;
        }
        loose = 0f;
        var home = new Vector3(clip.x, ground, clip.z);
        float turn = Mathf.DeltaAngle(heading, stoodAt), flat = 1f;
        Vector3 at;
        Quaternion rot;
        if (foot == Foot.Down)
        {
            at = new Vector3(plant.x, ground, plant.z);
            rot = Quaternion.AngleAxis(Mathf.Clamp(turn, -32f, 32f), Vector3.up) * turned;
            Astray = Vector3.Distance(home, at) + Mathf.Abs(turn) * 0.0035f;
            if (!low)
            {
                foot = Foot.Clip;
                carry = at - clip;
                carryTurn = rot * Quaternion.Inverse(turned);
            }
            else if (may && Astray > slack) Step(Mathf.Lerp(0.36f, 0.2f, Mathf.InverseLerp(0.1f, 0.45f, Astray)));
        }
        else if (foot == Foot.Steps)
        {
            stepped += dt / takes;
            float u = Mathf.Clamp01(stepped), on = Ease(u);
            // To where it will be wanted: the body goes on turning under way, and for a while after that.
            float ahead = Mathf.Clamp(turning * (takes * (1f - u) + 0.14f), -28f, 28f);
            var goal = Quaternion.AngleAxis(ahead, Vector3.up) * (home - pivot) + pivot;
            goal.y = ground;
            at = Vector3.Lerp(stepsFrom, goal, on);
            at.y = Mathf.Lerp(stepsFrom.y, ground, on) + lift * Mathf.Sin(u * Mathf.PI);
            rot = Quaternion.Slerp(stepsTurn, Quaternion.AngleAxis(ahead * 0.5f, Vector3.up) * turned, on);
            flat = Mathf.Max(1f - Ease(u / 0.35f), Ease((u - 0.8f) / 0.2f));
            Astray = 0f;
            if (!low)
            {
                foot = Foot.Clip;
                carry = at - clip;
                carryTurn = rot * Quaternion.Inverse(turned);
            }
            else if (u >= 1f)
            {
                foot = Foot.Down;
                plant = goal;
                stoodAt = heading + ahead * 0.5f;
                Landed?.Invoke(plant);
            }
        }
        else
        {
            // Up with its clip, and what it stood away from it by is lost on the way.
            float keeps = Mathf.Exp(-8f * dt);
            carry *= keeps;
            carryTurn = Quaternion.Slerp(Quaternion.identity, carryTurn, keeps);
            at = clip + carry;
            at.y = Mathf.Max(at.y, ground);
            rot = carryTurn * turned;
            flat = 1f - Mathf.InverseLerp(ground + 0.01f, ground + 0.09f, at.y);
            Astray = 0f;
            if (low && carry.sqrMagnitude < 1.6e-3f)
            {
                foot = Foot.Down;
                plant = at;
                stoodAt = heading;
                Landed?.Invoke(plant);
            }
            else if (low) { last = at; lastTurn = rot; Step(0.2f); }
        }
        Put(at, rot, clip, turned, flat, 0f, dt);
    }

    void Step(float seconds)
    {
        foot = Foot.Steps;
        stepped = 0f;
        takes = seconds;
        stepsFrom = last;
        stepsTurn = lastTurn;
        lift = arm ? 0.085f : 0.06f;
        // It is never drawn away by quite as much before it steps.
        slack = UnityEngine.Random.Range(0.085f, 0.125f);
    }

    /// <summary>Out of a stand and into a stride: what is on the floor stays there until its turn comes.</summary>
    void Leave(Vector3 clip, Quaternion turned)
    {
        stands = false;
        down = foot == Foot.Down;
        hurries = !down;
        if (down) return;
        carry = last - clip;
        carryTurn = lastTurn * Quaternion.Inverse(turned);
    }

    /// <summary>Two bones to a point: bent about their own hinge until they are as long as the way there, then swung to it.</summary>
    void Reach(Vector3 goal)
    {
        Vector3 a = upper.position, b = lower.position, c = end.position;
        var to = goal - a;
        float far = Mathf.Clamp(to.magnitude, Mathf.Abs(upperLong - lowerLong) + 0.04f, (upperLong + lowerLong) * 0.992f);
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
    /// something stands there.
    /// </summary>
    void Lie(float free, float dt)
    {
        Vector3 a = upper.position, c = end.position, b = lower.position;
        var axis = (c - a).normalized;
        var ahead = Vector3.ProjectOnPlane(trunk[trunk.Length - 1].position - trunk[0].position, Vector3.up).normalized * 0.10f;
        float best = 0f, least = float.MaxValue, widest = arm ? 96f : 48f;
        // It is felt for now and then only: the elbow takes a sixth of a second to get anywhere.
        bool feels = Every <= 1 || (Time.frameCount + (int)(beat * 100f)) % Every == 0;
        if (!feels) best = sought;
        for (int i = -10; i <= 10 && free < 1f && feels; i++)
        {
            float by = widest * i / 10f;
            var way = Quaternion.AngleAxis(by, axis);
            var elbow = a + way * (b - a);
            var half = (elbow + c) * 0.5f;
            float cost = Sq(by / 60f) + Sq((by - swivel) / 70f);
            // A frame is hollow: from the inside of it nothing is felt, so what stands between is asked for as well.
            if (Physics.CheckSphere(elbow, 0.075f, ~0, QueryTriggerInteraction.Ignore) || Physics.Linecast(a, elbow, ~0, QueryTriggerInteraction.Ignore)) cost += 5f;
            if (Physics.CheckSphere(elbow + ahead, 0.075f, ~0, QueryTriggerInteraction.Ignore) || Physics.Linecast(a, elbow + ahead * 2f, ~0, QueryTriggerInteraction.Ignore)) cost += 2.5f;
            if (Physics.CheckSphere(half, 0.05f, ~0, QueryTriggerInteraction.Ignore)) cost += 3f;
            Split(Quaternion.Inverse(upperRest) * (Quaternion.Inverse(upper.parent.rotation) * (way * upper.rotation)), thigh, out float raised, out float rolled);
            cost += Over(raised, upperGoes.swing) + Over(rolled, upperGoes.twist);
            // Clear of its own ribs, which are about as thick as that.
            if (arm) foreach (var p in new[] { elbow, half, Vector3.Lerp(half, c, 0.6f) }) cost += Sq(Mathf.Max(0f, 0.27f - ToTrunk(p)) / 0.06f);
            if (cost < least) { least = cost; best = by; }
        }
        sought = best;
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

    /// <summary>On the floor its fingers and toes lie flat while the palm peels off over them.</summary>
    void Close(float flat)
    {
        if (flat <= 0.001f) return;
        var points = Vector3.ProjectOnPlane(palm.rotation * Quaternion.Inverse(palmFlat) * Vector3.forward, Vector3.up);
        var level = points.sqrMagnitude > 0.01f ? Quaternion.LookRotation(points) : Quaternion.identity;
        foreach (var (joint, lies) in digits) joint.rotation = Quaternion.Slerp(joint.rotation, level * lies, flat);
    }
}
