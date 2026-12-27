using System;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// How a hand is held, in degrees. For each finger: the bend of its three joints, and how far it is turned towards the
/// middle finger (the model was bound with its fingers spread like a star, so a hand at rest needs a good deal of that).
/// For the thumb: how far it is out from the palm, across it and rolled over, the bend of its middle joint, and of its tip.
/// </summary>
[Serializable]
public struct HandPose
{
    public float4 index, middle, ring, little, thumb;
    public float tip;
    /// <summary>How much it is held that way: 0 is a hand that nobody is thinking of, which gravity bends and opens; 1 is meant.</summary>
    public float firm;

    public HandPose(float4 index, float4 middle, float4 ring, float4 little, float4 thumb, float tip, float firm) =>
        (this.index, this.middle, this.ring, this.little, this.thumb, this.tip, this.firm) = (index, middle, ring, little, thumb, tip, firm);

    public static HandPose Lerp(in HandPose a, in HandPose b, float t) => new HandPose(math.lerp(a.index, b.index, t), math.lerp(a.middle, b.middle, t), math.lerp(a.ring, b.ring, t),
        math.lerp(a.little, b.little, t), math.lerp(a.thumb, b.thumb, t), math.lerp(a.tip, b.tip, t), math.lerp(a.firm, b.firm, t));

    public float4 this[int f]
    {
        get => f switch { 0 => index, 1 => middle, 2 => ring, 3 => little, _ => thumb };
        set { switch (f) { case 0: index = value; break; case 1: middle = value; break; case 2: ring = value; break; case 3: little = value; break; default: thumb = value; break; } }
    }

    /// <summary>
    /// A hand that does nothing, as it would be without gravity. The angles are about what Neff and Seidel measured on a
    /// relaxed hand ("Modeling Relaxed Hand Shape for Character Animation", 2006); what its weight does is worked out (HandPlay).
    /// </summary>
    public static readonly HandPose Loose = new HandPose(new float4(32, 42, 27, -3), new float4(41, 48, 31, 0), new float4(43, 50, 32, 15), new float4(35, 47, 30, 25), new float4(-8, 40, 41, 23), 14, 0f);
    /// <summary>Held out to somebody, to be seen to be empty.</summary>
    public static readonly HandPose Open = new HandPose(new float4(11, 15, 9, -8), new float4(15, 21, 12, 0), new float4(21, 29, 17, 14), new float4(24, 34, 21, 24), new float4(-5, 24, 31, 11), 9, 0.75f);
    /// <summary>Laid flat on something.</summary>
    public static readonly HandPose Flat = new HandPose(new float4(8, 9, 5, -7), new float4(8, 10, 5, 0), new float4(9, 11, 6, 14), new float4(11, 15, 9, 23), new float4(-4, 24, 30, 10), 8, 0.85f);
    /// <summary>Two fingers that feel for a pulse, the others folded under the thumb.</summary>
    public static readonly HandPose Feels = new HandPose(new float4(11, 15, 9, -8), new float4(15, 18, 10, -1), new float4(50, 64, 42, 14), new float4(54, 68, 44, 22), new float4(-22, 48, 45, 28), 32, 0.9f);
    /// <summary>
    /// Something thin between the pads of finger and thumb, the others folded behind (spread, it would be another sign). Worked
    /// out on its real skin, as the fist is: the two touch and don't sink into each other (AgentScripts/ending/FingerFit.cs).
    /// </summary>
    public static readonly HandPose Holds = new HandPose(new float4(23, 46, 31, -11), new float4(56, 50, 31, 0), new float4(62, 60, 37, 14), new float4(60, 63, 39, 22), new float4(-9, 36, 56, 14), -4, 0.95f);
    /// <summary>A hand that is shut.</summary>
    public static readonly HandPose Fist = new HandPose(new float4(72, 83, 55, -3), new float4(82, 98, 63, 0), new float4(84, 98, 64, 15), new float4(80, 96, 62, 23), new float4(-30, 24, 52, 17), 42, 1f);
}

/// <summary>
/// The fingers of one hand. The body is recorded, but hardly any recording has fingers in it: the clips that SCP-049 walks
/// and stands in leave them where the rig happens to have them, all bent alike. So all of it is worked out here:
///   each joint has an angle of its own, the last one follows the one before it (two thirds, after Rijpkema and Girard);
///   a hand at rest is bent by its own weight, and differently as the arm is turned: hanging fingers come nearly straight,
///   with the palm up they lie open, with the palm down they drop;
///   they have weight and tendons, so they stay behind when the hand sets off and swing on when it stops. That stays under a
///   tenth of a second: more, and one sees that they don't belong to the arm (Joerg, Hodgins and O'Sullivan);
///   and they are never quite still.
/// </summary>
public sealed class HandPlay
{
    static readonly string[] Names = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
    /// <summary>How quickly each finger answers (per second), and how much of its swing is left after once.</summary>
    static readonly float[] Quick = { 19f, 17.5f, 16f, 15f, 16f };
    const float Damped = 0.78f;
    /// <summary>How far their weight bends the first and the second joint of a hand at rest (degrees).</summary>
    const float SagFirst = 30f, SagSecond = 32f;

    readonly Transform hand;
    readonly Transform[,] bones = new Transform[5, 3];
    readonly Quaternion[,] straight = new Quaternion[5, 3];   // on the bone before, as it was bound
    readonly Vector3[] ways = new Vector3[5], axes = new Vector3[5];
    readonly Vector3 along, palm;
    readonly float side, seed;

    // How it is now: the first two joints of each finger, and the thumb (out, across, roll, bend).
    readonly float2[] now = new float2[4], speed = new float2[4];
    readonly float[] turned = new float[4], last = new float[4];
    float4 thumb, thumbSpeed;
    float tip;
    Vector3 at, was, moved;
    bool fresh = true;

    /// <summary>The way the fingers go and the way the palm faces, in the room.</summary>
    public Vector3 Along => hand.rotation * along;
    public Vector3 Palm => hand.rotation * palm;

    public HandPlay(float side, Transform hand, Func<string, Transform> bone, Func<string, Matrix4x4> bound)
    {
        (this.side, this.hand) = (side, hand);
        seed = side * 7.3f + 11f;
        Vector3 P(string n) => bound(n).GetColumn(3);
        Quaternion Q(string n) => bound(n).rotation;
        var to = Quaternion.Inverse(Q("Hand"));
        Vector3 a = (P("Middle1") - P("Hand")).normalized, across = (P("Index1") - P("Pinky1")).normalized;
        var p = Vector3.Cross(a, across).normalized * side;
        across = Vector3.Cross(p, a).normalized * side;
        (along, palm) = (to * a, to * p);
        for (int f = 0; f < 5; f++)
        {
            string n = Names[f];
            for (int k = 0; k < 3; k++)
            {
                bones[f, k] = bone(n + (k + 1));
                straight[f, k] = Quaternion.Inverse(Q(k == 0 ? "Hand" : n + k)) * Q(n + (k + 1));
            }
            var way = (P(n + "3") - P(n + "1")).normalized;
            ways[f] = to * way;
            // Towards the palm; the thumb across it.
            axes[f] = to * Vector3.Cross(way, f == 4 ? (p * 0.6f - across).normalized : p).normalized;
        }
    }

    public bool Whole => hand != null && bones[0, 2] != null && bones[4, 2] != null;

    /// <summary>Put somewhere else at once: nothing swings on from there.</summary>
    public void Reset() => fresh = true;

    /// <summary>
    /// How the clip has them, read off the bones: how far each is bent. How they are spread, and the thumb, follow from
    /// that, as they do in a hand (the bends of all fingers together are most of what a hand does: Santello and others).
    /// </summary>
    public HandPose Read()
    {
        var s = HandPose.Loose;
        float shut = 0f;
        var on = hand.rotation;
        for (int f = 0; f < 4; f++)
        {
            Vector3 way = on * ways[f], up = on * palm;
            var d = bones[f, 0].rotation * Quaternion.Inverse(on * straight[f, 0]) * way;
            float first = Mathf.Atan2(Vector3.Dot(d, up), Vector3.Dot(d, way)) * Mathf.Rad2Deg;
            float second = Mathf.Clamp(Mathf.DeltaAngle(0f, Quaternion.Angle(bones[f, 1].rotation, bones[f, 0].rotation * straight[f, 1])), 0f, 105f);
            first = Mathf.Clamp(first, -8f, 88f);
            shut += Mathf.InverseLerp(10f, 165f, first + second) * 0.25f;
            s[f] = new float4(first, second, second * 0.66f, 0f);
        }
        // Halfway to a hand at rest: no two fingers in a clip should be bent quite alike.
        for (int f = 0; f < 4; f++)
        {
            var v = s[f];
            v.x += (f - 1.2f) * 3f;
            v.y += (f - 1.2f) * 3.5f;
            v.w = Mathf.Lerp(HandPose.Open[f].w, HandPose.Fist[f].w, Mathf.Clamp01(shut * 2.2f));
            s[f] = v;
        }
        bool open = shut < 0.36f;
        var (a, b, t) = open ? (HandPose.Open, HandPose.Loose, shut / 0.36f) : (HandPose.Loose, HandPose.Fist, (shut - 0.36f) / 0.64f);
        s.thumb = math.lerp(a.thumb, b.thumb, t);
        s.tip = math.lerp(a.tip, b.tip, t);
        s.firm = 0.6f;
        return s;
    }

    /// <summary>One frame: towards that shape, with their own weight and what the hand does.</summary>
    public void Play(in HandPose to, float dt)
    {
        var place = hand.position;
        if (fresh || (place - at).magnitude > 0.35f || dt <= 0f)
        {
            if (fresh || dt > 0f)
            {
                for (int f = 0; f < 4; f++) (now[f], speed[f], turned[f], last[f]) = (Rest(to, f), float2.zero, to[f].w, to[f].z);
                (thumb, thumbSpeed, tip) = (to.thumb, float4.zero, to.tip);
                (was, moved) = (Vector3.zero, Vector3.zero);
            }
            at = place;
            fresh = false;
            Write();
            return;
        }
        // What the hand does to them: they feel its setting off and its stopping as if they weighed more, or less.
        var going = (place - at) / dt;
        at = place;
        var pushed = Vector3.ClampMagnitude((going - was) / Mathf.Max(dt, 1f / 120f), 14f);
        was = going;
        moved = Vector3.Lerp(moved, pushed, 1f - Mathf.Exp(-22f * dt));
        weight = (Vector3.down * 9.81f - moved) / 9.81f;

        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 90f), 1, 4);
        float h = Mathf.Min(dt, 0.06f) / steps, t = Time.time;
        for (int i = 0; i < steps; i++)
        {
            for (int f = 0; f < 4; f++)
            {
                float w = Quick[f];
                var goal = Rest(to, f);
                // They shift a little, each by itself.
                float idle = Mathf.Lerp(3.2f, 1.1f, to.firm);
                goal.x += idle * (Mathf.PerlinNoise(t * 0.33f + f * 3.7f, seed) - 0.5f) * 2f;
                goal.y += idle * 1.2f * (Mathf.PerlinNoise(t * 0.27f + f * 5.1f, seed + 9f) - 0.5f) * 2f;
                speed[f] += (w * w * (goal - now[f]) - 2f * Damped * w * speed[f]) * h;
                now[f] += speed[f] * h;
                // A joint has an end.
                if (now[f].x < -12f) { now[f].x = -12f; speed[f].x = math.max(0f, speed[f].x); }
                if (now[f].y < 0f) { now[f].y = 0f; speed[f].y = math.max(0f, speed[f].y); }
            }
            float q = Quick[4];
            var there = to.thumb;
            there.y += Mathf.Lerp(3f, 0.8f, to.firm) * (Mathf.PerlinNoise(t * 0.21f, seed + 21f) - 0.5f) * 2f;
            thumbSpeed += (q * q * (there - thumb) - 2f * 0.9f * q * thumbSpeed) * h;
            thumb += thumbSpeed * h;
        }
        float k = 1f - Mathf.Exp(-15f * dt);
        for (int f = 0; f < 4; f++)
        {
            turned[f] = Mathf.Lerp(turned[f], to[f].w, k);
            // The last joint has no will of its own: it goes with the one before.
            last[f] = Mathf.Clamp(to[f].z + (now[f].y - to[f].y) * 0.66f, 0f, 72f);
        }
        tip = Mathf.Lerp(tip, to.tip, k);
        Write();
    }

    Vector3 weight = Vector3.down;

    /// <summary>Where its weight and its tendons balance: a finger of a hand that isn't held bends as far as it hangs.</summary>
    float2 Rest(in HandPose to, int f)
    {
        var s = to[f];
        float slack = 1f - to.firm;
        if (slack < 0.02f) return s.xy;
        var on = hand.rotation;
        var axis = on * axes[f];
        // From how it is bent now: the way its first and its middle part go, and the way that bending takes them.
        float2 bent = fresh ? s.xy : now[f];
        var first = Quaternion.AngleAxis(bent.x, axis) * (on * ways[f]);
        var second = Quaternion.AngleAxis(bent.x + bent.y + bent.y * 0.3f, axis) * (on * ways[f]);
        float a = Vector3.Dot(weight, Vector3.Cross(axis, first)), b = Vector3.Dot(weight, Vector3.Cross(axis, second));
        return new float2(math.clamp(s.x + slack * SagFirst * (a * 0.45f + b * 0.55f), 2f, 74f), math.clamp(s.y + slack * SagSecond * b, 6f, 88f));
    }

    void Write()
    {
        var on = hand.rotation;
        Vector3 up = on * palm;
        for (int f = 0; f < 4; f++)
        {
            var axis = on * axes[f];
            var turn = Quaternion.AngleAxis(turned[f] * side, up);
            var r = turn * Quaternion.AngleAxis(now[f].x, axis) * (on * straight[f, 0]);
            bones[f, 0].rotation = r;
            axis = turn * axis;
            r = Quaternion.AngleAxis(now[f].y, axis) * (r * straight[f, 1]);
            bones[f, 1].rotation = r;
            bones[f, 2].rotation = Quaternion.AngleAxis(last[f], axis) * (r * straight[f, 2]);
        }
        Vector3 way = on * ways[4], bend = on * axes[4];
        var lies = Quaternion.AngleAxis(-thumb.y * side, up) * Quaternion.AngleAxis(thumb.x, Vector3.Cross(way, up).normalized);
        lies = Quaternion.AngleAxis(thumb.z * side, lies * way) * lies;
        bend = lies * bend;
        var b = lies * (on * straight[4, 0]);
        bones[4, 0].rotation = b;
        b = Quaternion.AngleAxis(thumb.w, bend) * (b * straight[4, 1]);
        bones[4, 1].rotation = b;
        bones[4, 2].rotation = Quaternion.AngleAxis(tip, bend) * (b * straight[4, 2]);
    }
}
