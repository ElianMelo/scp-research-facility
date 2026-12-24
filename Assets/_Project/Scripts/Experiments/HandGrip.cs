using System.Collections.Generic;
using UnityEngine;

/// <summary>How a hand takes hold of a control.</summary>
public enum HandShape
{
    /// <summary>The tip of the index finger on it.</summary>
    Press,
    /// <summary>Between finger and thumb.</summary>
    Pinch,
    /// <summary>A fist round a bar.</summary>
    Fist,
    /// <summary>A fist over the rim of a wheel, thumb on its face.</summary>
    Rim,
    /// <summary>The palm on a ball, the fingers down round it.</summary>
    Ball,
    /// <summary>The fingertips all round a knob.</summary>
    Knob,
}

/// <summary>
/// What a control has for the hand to close on: the shape and the real size of the part that is held, in
/// world space. OperatorHands brings the hand to it the easiest way for the arm, and HandSkeleton closes the
/// fingers until they meet it, so a new control only has to say what is held (PanelControl.Hold).
/// </summary>
public struct Grip
{
    public HandShape shape;
    /// <summary>The part itself, for the fingers to find its real surface; and whether it turns round inside the hand, as a ball does, and doesn't carry the fingers with it.</summary>
    public Transform part;
    public bool slips;
    /// <summary>The middle of what is held: of a ball, a bar, the rim's tube, what is pinched, a knob (at the height the fingertips go).</summary>
    public Vector3 centre;
    /// <summary>Which way its face looks: where the hand comes from.</summary>
    public Vector3 outward;
    /// <summary>
    /// Ball: out along the stem it stands on. Bar: along it. Rim: along the tube there. Pinch: from one of the pinched
    /// faces to the other. Knob: what it turns about, out of the desk.
    /// </summary>
    public Vector3 axis;
    /// <summary>Of the ball, the bar, the rim's tube or the knob; half the thickness of what is pinched.</summary>
    public float radius;
    /// <summary>Rim: from the wheel's middle to the tube.</summary>
    public Vector3 spoke;
    /// <summary>What it stands on, for the fingers to keep off: from the middle of it to there, and how thick that is.</summary>
    public Vector3 stem;
    public float stemRadius;
    /// <summary>Knob: how far its top is above the middle of where it is held.</summary>
    public float top;

    // ---------------------------------------------------------------- measuring what is held

    static readonly Dictionary<(Mesh, Vector3), Bounds> ends = new Dictionary<(Mesh, Vector3), Bounds>();
    static readonly Dictionary<Mesh, float> widths = new Dictionary<Mesh, float>();

    /// <summary>
    /// The part of a lever that is made to be held, in the mesh's own space: its grip has a material of its own
    /// (ControlKit), so of all its materials the one lying nearest to where the hand goes; or the last of a lever all in one.
    /// </summary>
    public static Bounds End(Mesh mesh, Vector3 near)
    {
        if (ends.TryGetValue((mesh, near), out var found)) return found;
        var whole = mesh.bounds;
        if (mesh.subMeshCount > 1)
        {
            float least = float.MaxValue;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                var b = mesh.GetSubMesh(i).bounds;
                // Of two in the same place, the bigger.
                float cost = Vector3.Distance(b.center, near) - b.size.magnitude * 0.05f;
                if (cost < least) { least = cost; found = b; }
            }
        }
        else
        {
            float wide = Mathf.Min(whole.size.x, whole.size.z);
            found = new Bounds(new Vector3(whole.center.x, whole.max.y - wide * 0.5f, whole.center.z), Vector3.one * wide);
        }
        return ends[(mesh, near)] = found;
    }

    /// <summary>How far a turned part stands out from its axis (its own Y) in its upper half, which is what the fingers go round.</summary>
    public static float Width(Mesh mesh)
    {
        if (widths.TryGetValue(mesh, out float wide)) return wide;
        var b = mesh.bounds;
        if (mesh.isReadable)
        {
            var around = new Vector2(b.center.x, b.center.z);
            foreach (var v in mesh.vertices)
                if (v.y > b.center.y) wide = Mathf.Max(wide, (new Vector2(v.x, v.z) - around).magnitude);
        }
        if (wide <= 0f) wide = Mathf.Min(b.extents.x, b.extents.z);
        return widths[mesh] = wide;
    }

    static readonly Dictionary<Mesh, Vector2> tubes = new Dictionary<Mesh, Vector2>();

    /// <summary>A wheel's rim: how far its middle lies along the wheel's own Z, and how thick the tube is (its radius), in metres.</summary>
    public static Vector2 Tube(Transform hub, float rim)
    {
        var part = hub.GetComponentInChildren<MeshFilter>();
        if (part == null || part.sharedMesh == null) return new Vector2(0f, 0.008f);
        if (tubes.TryGetValue(part.sharedMesh, out var tube)) return tube;
        float most = 0f, low = float.MaxValue, high = float.MinValue;
        if (part.sharedMesh.isReadable)
        {
            var turn = Quaternion.Inverse(hub.rotation);
            foreach (var v in part.sharedMesh.vertices)
            {
                var p = turn * (part.transform.TransformPoint(v) - hub.position);
                float out_ = new Vector2(p.x, p.y).magnitude;
                most = Mathf.Max(most, out_);
                if (out_ < rim) continue;
                low = Mathf.Min(low, p.z);
                high = Mathf.Max(high, p.z);
            }
        }
        tube = most > rim ? new Vector2((low + high) * 0.5f, Mathf.Clamp(Mathf.Min(most - rim, (high - low) * 0.5f), 0.004f, 0.026f)) : new Vector2(0f, 0.008f);
        return tubes[part.sharedMesh] = tube;
    }

    static readonly Dictionary<(Mesh, Vector3), (Vector3 middle, float half)> slabs = new Dictionary<(Mesh, Vector3), (Vector3, float)>();

    /// <summary>The top of a part (its own Y), this much of it (metres), between finger and thumb: from one side of it to the other this way.</summary>
    public static Grip OfPinch(Transform part, Vector3 across, float top, Vector3 outward)
    {
        var grip = new Grip { shape = HandShape.Pinch, part = part, centre = part.position, outward = outward, axis = across.normalized, radius = 0.008f };
        var mf = part.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return grip;
        var mesh = mf.sharedMesh;
        float scale = part.lossyScale.x;
        var way = part.InverseTransformDirection(grip.axis);
        // To the nearest few degrees, so that a part that turns isn't measured again each frame.
        way = new Vector3(Mathf.Round(way.x * 8f), Mathf.Round(way.y * 8f), Mathf.Round(way.z * 8f)).normalized;
        if (!slabs.TryGetValue((mesh, way), out var slab))
        {
            var b = mesh.bounds;
            float from = b.max.y - top / scale, low = float.MaxValue, high = float.MinValue;
            if (mesh.isReadable)
                foreach (var v in mesh.vertices)
                    if (v.y >= from)
                    {
                        float d = Vector3.Dot(v - b.center, way);
                        low = Mathf.Min(low, d);
                        high = Mathf.Max(high, d);
                    }
            if (low > high) { high = Mathf.Abs(way.x) * b.extents.x + Mathf.Abs(way.z) * b.extents.z; low = -high; }
            slab = (new Vector3(b.center.x, b.max.y - top * 0.55f / scale, b.center.z) + way * ((low + high) * 0.5f), (high - low) * 0.5f);
            slabs[(mesh, way)] = slab;
        }
        grip.centre = part.TransformPoint(slab.middle);
        grip.radius = slab.half * scale;
        return grip;
    }

    /// <summary>A knob by its side, just under its top.</summary>
    public static Grip OfKnob(Transform part)
    {
        var grip = new Grip { shape = HandShape.Knob, part = part, centre = part.position, outward = part.up, axis = part.up, radius = 0.03f };
        var mf = part.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return grip;
        var b = mf.sharedMesh.bounds;
        float scale = part.lossyScale.x;
        // The fingers go into its flutes a little.
        grip.radius = Width(mf.sharedMesh) * scale * 0.96f;
        grip.top = Mathf.Min(0.013f, b.size.y * 0.4f * scale);
        grip.centre = part.TransformPoint(new Vector3(b.center.x, b.max.y - grip.top / scale, b.center.z));
        return grip;
    }

    /// <summary>A wheel by its rim, at an angle (degrees up from the operator's right). right, up and forward are the wheel's own directions before it is turned, its face to its -Z.</summary>
    public static Grip OfRim(Transform hub, float rim, float at, Vector3 right, Vector3 up, Vector3 forward)
    {
        var tube = Tube(hub, rim);
        float a = at * Mathf.Deg2Rad;
        var out_ = right * Mathf.Cos(a) + up * Mathf.Sin(a);
        var along = up * Mathf.Cos(a) - right * Mathf.Sin(a);
        return new Grip
        {
            // The thumb goes to whichever end of it is up.
            shape = HandShape.Rim, part = hub, centre = hub.position + out_ * rim + forward * tube.x, outward = -forward, axis = Vector3.Dot(along, up) < 0f ? -along : along, radius = tube.y, spoke = out_ * rim,
        };
    }

    /// <summary>The grip on the end of a lever: a ball, or a bar if it is longer than it is thick.</summary>
    public static Grip OfLever(Transform part, Vector3 near, Vector3 outward)
    {
        var grip = new Grip { shape = HandShape.Fist, part = part, centre = part.TransformPoint(near), outward = outward, axis = part.up, radius = 0.014f };
        var mf = part.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return grip;
        var b = End(mf.sharedMesh, near);
        float scale = part.lossyScale.x;
        int longest = b.size.x > b.size.y && b.size.x > b.size.z ? 0 : b.size.y > b.size.z ? 1 : 2;
        float thick = (b.extents.x + b.extents.y + b.extents.z - b.extents[longest]) * 0.5f;
        var centre = b.center;
        if (b.extents[longest] < thick * 1.35f)
        {
            grip.shape = HandShape.Ball;
            grip.axis = (part.TransformPoint(centre) - part.position).normalized;
        }
        else
        {
            var along = Vector3.zero;
            along[longest] = 1f;
            // A long one is held near where the hand was sent, with all of the hand on it.
            float spare = Mathf.Max(0f, b.extents[longest] - 0.043f / scale);
            centre[longest] += Mathf.Clamp(near[longest] - centre[longest], -spare, spare);
            grip.axis = part.TransformDirection(along);
        }
        grip.centre = part.TransformPoint(centre);
        grip.radius = thick * scale;
        grip.stem = part.position - grip.centre;
        grip.stemRadius = 0.007f;
        return grip;
    }
}

/// <summary>
/// The bones of one hand in the hand's own space: z along the fingers from the wrist, y out of its back, x to
/// the operator's right. It knows how the hand opens and closes, and closes it on a Grip: a fist joint by joint, each
/// going on until the finger meets what is held; a pinch with the thumb brought round to face the fingers, as far
/// apart as the thing is thick. Works in metres; a pose is 20 angles (see Pose).
/// </summary>
public partial class HandSkeleton
{
    // Pose: how far each joint is closed (thumb, index, middle, ring, little; three each from the root out), then how
    // far the thumb has swung round under the palm, then how far the four fingers are spread towards the little finger's side.
    public const int Angles = 20;
    const int Swing = 15, Spread = 16;

    public readonly float side;
    readonly Vector3[][] at = new Vector3[5][];
    readonly Vector3[][] axis = new Vector3[5][];
    readonly Vector3[] joint = new Vector3[4];
    Quaternion last;

    // How thick the flesh is under each bone.
    static readonly float[][] flesh =
    {
        new[] { 0.0110f, 0.0125f, 0.0102f }, new[] { 0.0122f, 0.0112f, 0.0090f }, new[] { 0.0125f, 0.0112f, 0.0090f },
        new[] { 0.0122f, 0.0098f, 0.0078f }, new[] { 0.0115f, 0.0088f, 0.0068f },
    };

    /// <summary>at: for each finger its three joints and its tip; axis: what each joint closes about. All as the hand was modelled.</summary>
    public HandSkeleton(float side, Vector3[][] at, Vector3[][] axis)
    {
        this.side = side;
        this.at = at;
        this.axis = axis;
    }

    /// <summary>The turn of a finger's root bone besides its closing: the thumb round under the palm, a finger out to its side.</summary>
    public Quaternion Aside(int finger, float[] pose) =>
        finger == 0 ? Quaternion.AngleAxis(pose[Swing] * side, Vector3.forward) : Quaternion.AngleAxis(pose[Spread + finger - 1] * side, Vector3.up);

    /// <summary>Where a finger's joints and tip are; also leaves the way its last bone lies in last.</summary>
    void Place(int finger, Quaternion aside, float a, float b, float c)
    {
        var bones = at[finger];
        var about = axis[finger];
        joint[0] = bones[0];
        var turn = aside * Quaternion.AngleAxis(a, about[0]);
        joint[1] = joint[0] + turn * (bones[1] - bones[0]);
        turn *= Quaternion.AngleAxis(b, about[1]);
        joint[2] = joint[1] + turn * (bones[2] - bones[1]);
        turn *= Quaternion.AngleAxis(c, about[2]);
        joint[3] = joint[2] + turn * (bones[3] - bones[2]);
        last = turn;
    }

    // ---------------------------------------------------------------- pinching

    // For things this far apart between the bones of thumb and finger (metres): the finger's three joints, the thumb's
    // swing and three joints, and how far it is the middle finger rather than the index that faces the thumb.
    static readonly float[][] openings =
    {
        new[] { 0.018f, 45f, 29f, 7f, 69f, -18f, -5f, -14f, 0f },
        new[] { 0.034f, 35f, 28f, 8f, 71f, -21f, -9f, -14f, 0.1f },
        new[] { 0.060f, 20f, 26f, 12f, 75f, -25f, -10f, -14f, 0.5f },
        new[] { 0.090f, 3f, 22f, 15f, 75f, -25f, -10f, -14f, 0.9f },
        new[] { 0.106f, -7f, 18f, 17f, 74f, -26f, -11f, -14f, 1f },
    };
    readonly float[] opening = new float[9];

    /// <summary>The flesh of both pads: how much further apart the bones are than the faces they are on.</summary>
    const float Pads = 0.0178f;
    /// <summary>How far down its last bone a finger touches what it holds.</summary>
    const float Pad = 0.72f;

    void Opening(float apart)
    {
        int i = 0;
        while (i < openings.Length - 2 && apart > openings[i + 1][0]) i++;
        float t = Mathf.Clamp01((apart - openings[i][0]) / (openings[i + 1][0] - openings[i][0]));
        for (int k = 0; k < 9; k++) opening[k] = Mathf.Lerp(openings[i][k], openings[i + 1][k], t);
    }

    /// <summary>The pose for a thing of this radius between the fingertips; around: they go all round it.</summary>
    void Pinched(float radius, bool around, float[] pose)
    {
        Opening(radius * 2f + Pads);
        float round = around ? Mathf.InverseLerp(0.012f, 0.032f, radius) : 0f;
        pose[0] = opening[5]; pose[1] = opening[6]; pose[2] = opening[7];
        for (int f = 1; f < 5; f++)
        {
            // The fingers that have nothing to do lie a little more closed, each more than the last.
            float idle = (f - 1) * Mathf.Lerp(9f, 0f, round);
            pose[f * 3] = opening[1] + idle; pose[f * 3 + 1] = opening[2] + idle * 1.4f; pose[f * 3 + 2] = opening[3] + idle * 0.6f;
        }
        pose[Swing] = opening[4];
        pose[Spread] = Mathf.Lerp(0f, -9f, round);
        pose[Spread + 1] = Mathf.Lerp(-2f, -2f, round);
        pose[Spread + 2] = Mathf.Lerp(-5f, 6f, round);
        pose[Spread + 3] = Mathf.Lerp(-10f, 13f, round);
    }

    readonly float[] trial = new float[Angles];

    /// <summary>
    /// Where a pinched thing is in the hand: its middle, the way from the thumb to the finger, and the way the
    /// tips point, which is how the hand comes at it.
    /// </summary>
    void Between(float radius, bool around, out Vector3 middle, out Vector3 across, out Vector3 into)
    {
        Pinched(radius, around, trial);
        float faces = opening[8];
        Place(0, Aside(0, trial), trial[0], trial[1], trial[2]);
        var thumb = Vector3.Lerp(joint[2], joint[3], Pad);
        var points = (joint[3] - joint[2]).normalized;
        var finger = Vector3.zero;
        for (int f = 1; f < 3; f++)
        {
            float much = f == 1 ? 1f - faces : faces;
            Place(f, Aside(f, trial), trial[f * 3], trial[f * 3 + 1], trial[f * 3 + 2]);
            finger += Vector3.Lerp(joint[2], joint[3], Pad) * much;
            points += (joint[3] - joint[2]).normalized * much;
        }
        middle = (thumb + finger) * 0.5f;
        across = (finger - thumb).normalized;
        into = Vector3.ProjectOnPlane(points, across).normalized;
    }

    // ---------------------------------------------------------------- bringing the hand to it

    /// <summary>From a ball for two fingers and the thumb (0) to one that fills the hand (1).</summary>
    static float Big(float radius) => Mathf.InverseLerp(0.024f, 0.037f, radius);

    /// <summary>Where the middle of what is held lies in a hand that holds it.</summary>
    public Vector3 Contact(in Grip grip)
    {
        switch (grip.shape)
        {
            case HandShape.Pinch:
            case HandShape.Knob:
                Between(grip.radius, grip.shape == HandShape.Knob, out var middle, out _, out _);
                return middle;
            // A thin rim lies in the crook of the fingers, a thick one in the palm.
            case HandShape.Rim:
                float thick = Mathf.InverseLerp(0.007f, 0.022f, grip.radius);
                return new Vector3(0.004f * side, -Mathf.Lerp(0.0135f, 0.021f, thick) - grip.radius, Mathf.Lerp(0.1125f, 0.104f, thick));
            // The stem of a small ball goes out between the first two fingers.
            case HandShape.Ball: return Vector3.Lerp(new Vector3(-0.012f * side, -0.0205f - grip.radius, 0.098f), new Vector3(0.004f * side, -0.0205f - grip.radius, 0.092f), Big(grip.radius));
            default: return new Vector3(0.004f * side, -0.0225f - grip.radius, 0.1f);
        }
    }

    /// <summary>
    /// The turn of the hand for a grip: of all the ways it can be held, the one that is easiest on the wrist of a
    /// forearm coming this way, in a body facing this way. z of the turn is along the fingers, y out of the back.
    /// rough: to within a few degrees, for trying out many ways to lie an arm.
    /// </summary>
    public Quaternion Turn(in Grip grip, Vector3 forearm, Quaternion body, bool rough = false)
    {
        // The turn before anything is chosen, what may be chosen (turned about, by how much either way), and what is rather had.
        Quaternion basis;
        Vector3 aboutA, aboutB;
        float rangeA, rangeB, middleB = 0f, freeA = 1000f, freeB = 200f;
        bool either = false;
        switch (grip.shape)
        {
            case HandShape.Pinch:
            case HandShape.Knob:
            {
                bool knob = grip.shape == HandShape.Knob;
                Between(grip.radius, knob, out _, out var across, out var into);
                var from = Quaternion.Inverse(Quaternion.LookRotation(into, across));
                var axis = knob ? Vector3.ProjectOnPlane(body * Vector3.right, grip.axis).normalized : grip.axis;
                var way = knob ? -grip.axis : Vector3.ProjectOnPlane(-grip.outward, axis).normalized;
                if (way.sqrMagnitude < 0.5f) way = Vector3.ProjectOnPlane(forearm, axis).normalized;
                basis = Quaternion.LookRotation(way, axis) * from;
                aboutA = grip.axis;
                // On the desk a pinch may be a little askew, for an arm that comes in from the side.
                rangeA = knob ? 180f : grip.outward.y > 0.5f ? 22f : 0f;
                if (!knob) freeA = 34f;
                aboutB = axis;
                // A knob has to be come at straight, or the tips aren't level on it.
                rangeB = knob ? 0f : 40f;
                freeB = 34f;
                either = !knob;
                break;
            }
            case HandShape.Ball:
            {
                // The palm on the end of the stem, tipped over it so that the fingers go down its far side.
                var fingers = Vector3.ProjectOnPlane(forearm, grip.axis).normalized;
                if (fingers.sqrMagnitude < 0.5f) fingers = Vector3.ProjectOnPlane(body * Vector3.up, grip.axis).normalized;
                basis = Quaternion.LookRotation(fingers, grip.axis);
                aboutA = grip.axis;
                rangeA = 40f;
                aboutB = Vector3.Cross(grip.axis, fingers).normalized;
                rangeB = 30f;
                middleB = 26f;
                freeB = 40f;
                break;
            }
            default:
            {
                // Round a bar or a rim, the thumb to one end of it.
                bool rim = grip.shape == HandShape.Rim;
                var thumb = grip.axis;
                var fingers = rim ? Vector3.ProjectOnPlane(-grip.outward, thumb).normalized : Vector3.ProjectOnPlane(forearm, thumb).normalized;
                if (fingers.sqrMagnitude < 0.5f) fingers = Vector3.ProjectOnPlane(-grip.outward, thumb).normalized;
                basis = Quaternion.LookRotation(fingers, Vector3.Cross(fingers, -side * thumb));
                aboutA = thumb;
                // Tilted on a small wheel, the rim would bend away from the thumb.
                rangeA = rim ? Mathf.Lerp(5f, 24f, Mathf.InverseLerp(0.05f, 0.14f, grip.spoke.magnitude)) : 70f;
                aboutB = fingers;
                rangeB = 0f;
                either = !rim;
                break;
            }
        }
        // How the forearm would have the back of the hand: up, and a little out to its own side.
        var rest = Vector3.ProjectOnPlane(body * new Vector3(side * 0.55f, 1f, 0f), forearm).normalized;
        var best = basis;
        float least = float.MaxValue;
        for (int flip = 0; flip < (either ? 2 : 1); flip++)
        {
            // The same thing held with the thumb to its other end: the hand half a turn about the way it comes.
            var start = flip == 0 ? basis : Quaternion.AngleAxis(180f, grip.shape == HandShape.Pinch ? Vector3.ProjectOnPlane(-grip.outward, grip.axis).normalized : basis * Vector3.forward) * basis;
            float centreA = 0f, centreB = middleB;
            // Coarsely, then closer in on the best of those.
            bool quick = rough && rangeB > 0f;
            for (int pass = 0; pass < (quick ? 2 : 3); pass++)
            {
                float shrink = pass == 0 ? 1f : pass == 1 ? 0.17f : 0.03f, bestA = centreA, bestB = centreB;
                bool found = false;
                int na = rangeA > 0f ? pass == 0 ? quick ? 3 : 8 : quick ? 1 : 4 : 0, nb = rangeB > 0f ? quick ? pass == 0 ? 3 : 1 : 4 : 0;
                for (int i = -na; i <= na; i++)
                    for (int j = -nb; j <= nb; j++)
                    {
                        float a = centreA + (na > 0 ? rangeA * shrink * i / na : 0f), b = centreB + (nb > 0 ? rangeB * shrink * j / nb : 0f);
                        if (Mathf.Abs(a) > rangeA + 0.01f || Mathf.Abs(b - middleB) > rangeB + 0.01f) continue;
                        var turn = Quaternion.AngleAxis(a, aboutA) * Quaternion.AngleAxis(b, aboutB) * start;
                        float cost = Strain(turn, forearm, rest) + Sq((b - middleB) / freeB) + Sq(a / freeA);
                        if (cost >= least) continue;
                        least = cost;
                        best = turn;
                        bestA = a; bestB = b;
                        found = true;
                    }
                if (!found) break;
                centreA = bestA; centreB = bestB;
            }
        }
        return best;
    }

    static float Sq(float v) => v * v;

    /// <summary>How hard a turn of the hand is on the wrist: bent, bent sideways, and the forearm rolled away from how it hangs.</summary>
    float Strain(Quaternion turn, Vector3 forearm, Vector3 rest)
    {
        var along = Quaternion.Inverse(turn) * forearm;
        float bend = Mathf.Atan2(along.y, along.z) * Mathf.Rad2Deg, aside = Mathf.Atan2(along.x, new Vector2(along.y, along.z).magnitude) * Mathf.Rad2Deg;
        float roll = Vector3.Angle(Vector3.ProjectOnPlane(Quaternion.FromToRotation(turn * Vector3.forward, forearm) * (turn * Vector3.up), forearm), rest);
        return Sq(bend / 46f) + Sq(aside / 27f) + Sq(roll / 80f);
    }

    // ---------------------------------------------------------------- closing it

    // A fist from open to shut, for each finger.
    static readonly float[] FistOpen = { -8f, 0f, 0f };
    static readonly float[] FistShut = { 88f, 108f, 72f };
    // How the fingers are spread on a ball.
    static readonly float[] SmallBall = { -3f, 5f, -1f, -5f };
    static readonly float[] BigBall = { -9f, -2f, 7f, 14f };

    struct Held
    {
        public HandShape shape;
        public Vector3 centre, axis, spoke, stem;
        public float radius, stemRadius, half, top;
    }

    /// <summary>
    /// The pose of a hand at a place and turn that holds a grip there (closed), or is open just wide enough to take it.
    /// </summary>
    public void Close(in Grip grip, Vector3 wrist, Quaternion turn, bool closed, float[] pose)
    {
        if (grip.shape == HandShape.Pinch || grip.shape == HandShape.Knob)
        {
            bool knob = grip.shape == HandShape.Knob;
            Pinched(grip.radius + (closed ? 0f : 0.011f), knob, pose);
            if (!closed) return;
            var small = Seen(grip, wrist, turn);
            // Every finger that can reach a knob is on it.
            for (int f = 0; f < 5; f++)
                if (knob || f < 2) Settle(f, small, pose);
            return;
        }
        var held = Seen(grip, wrist, turn);
        for (int f = 1; f < 5; f++) pose[Spread + f - 1] = grip.shape != HandShape.Ball ? 0f : Mathf.Lerp(SmallBall[f - 1], BigBall[f - 1], Big(grip.radius));
        var thumb = Thumb(grip);
        // Before it closes, bent as if round something a good deal bigger.
        float k = Mathf.Lerp(0.36f, 0.16f, Mathf.InverseLerp(0.007f, 0.04f, grip.radius));
        for (int f = 1; f < 5; f++)
        {
            if (closed)
            {
                // One that finds nothing to hold lies along the finger beside it.
                if (!Wrap(f, held, pose) && f > 1)
                    for (int j = 0; j < 3; j++) pose[f * 3 + j] = pose[f * 3 + j - 3] + 5f;
                continue;
            }
            for (int j = 0; j < 3; j++) pose[f * 3 + j] = Mathf.Lerp(FistOpen[j], FistShut[j], k);
        }
        for (int j = 0; j < 3; j++) pose[j] = thumb[j + 1] + (closed ? 0f : -9f);
        pose[Swing] = thumb[0] - (closed ? 0f : 12f);
        if (closed) Lay(held, pose);
    }

    /// <summary>
    /// Brings the thumb the last of the way: the thing never lies in the hand quite as it was looked for. A few small
    /// steps down the slope of how far it is off, each joint for as much as it does.
    /// </summary>
    void Lay(in Held held, float[] pose)
    {
        for (int pass = 0; pass < 7; pass++)
        {
            float off = ThumbOff(held, pose);
            if (Mathf.Abs(off) < 0.0004f) return;
            float all = 0f;
            for (int j = 0; j < 4; j++)
            {
                int k = j == 0 ? Swing : j - 1;
                pose[k] += 1f;
                slope[j] = ThumbOff(held, pose) - off;
                pose[k] -= 1f;
                all += slope[j] * slope[j];
            }
            if (all < 1e-9f) return;
            float by = Mathf.Clamp(off / all, -9f / Mathf.Sqrt(all), 9f / Mathf.Sqrt(all));
            for (int j = 0; j < 4; j++) pose[j == 0 ? Swing : j - 1] -= by * slope[j];
        }
    }
    readonly float[] slope = new float[4];

    float ThumbOff(in Held held, float[] pose)
    {
        Place(0, Aside(0, pose), pose[0], pose[1], pose[2]);
        return Mathf.Min(Gap(0, 1, held), Gap(0, 2, held));
    }

    // ---------------------------------------------------------------- the thumb of a fist

    readonly Dictionary<(HandShape, int, int), float[]> thumbs = new Dictionary<(HandShape, int, int), float[]>();
    readonly Vector3[] others = new Vector3[8];

    /// <summary>
    /// How the thumb lies on something in the fist (its swing and three joints): along a rim's face, round a
    /// bar, against a ball, clear of the first two fingers, its pad to it, and bent no more than it has to be. Looked for once for each
    /// shape and size, on the thing lying in the hand as it should, and kept.
    /// </summary>
    float[] Thumb(in Grip grip)
    {
        var key = (grip.shape, Mathf.RoundToInt(grip.radius * 2000f), Mathf.RoundToInt(grip.spoke.magnitude * 200f));
        if (thumbs.TryGetValue(key, out var found)) return found;
        var held = new Held { shape = grip.shape, centre = Contact(grip), axis = Vector3.left * side, spoke = Vector3.up * grip.spoke.magnitude, radius = grip.radius };
        // The fingers it has to keep off.
        var pose = new float[Angles];
        for (int f = 1; f < 3; f++)
        {
            Wrap(f, held, pose);
            Place(f, Aside(f, pose), pose[f * 3], pose[f * 3 + 1], pose[f * 3 + 2]);
            for (int j = 0; j < 4; j++) others[(f - 1) * 4 + j] = joint[j];
        }
        // Where on it the pad is wanted, from its middle.
        var place = (grip.shape == HandShape.Rim ? new Vector3(-0.25f * side, -0.25f, -1f) : grip.shape == HandShape.Ball ? new Vector3(-0.85f * side, -0.35f, -0.4f) : new Vector3(-0.1f * side, -0.75f, -0.65f)).normalized;
        var random = new System.Random(7);
        float Kick(float step) => ((float)random.NextDouble() * 2f - 1f) * step;
        found = new[] { 30f, 0f, 10f, 10f };
        float least = Clumsy(found, held, place);
        var trying = new float[4];
        for (int start = 0; start < 3; start++)
        {
            var now = start == 0 ? new[] { 30f, 0f, 10f, 10f } : start == 1 ? new[] { 5f, -10f, 30f, 15f } : new[] { 60f, 5f, 15f, 20f };
            float cost = Clumsy(now, held, place), step = 16f;
            for (int i = 0; i < 420; i++)
            {
                for (int j = 0; j < 4; j++) trying[j] = now[j] + (random.Next(2) == 0 ? Kick(step) : 0f);
                float c = Clumsy(trying, held, place);
                if (c < cost) { cost = c; trying.CopyTo(now, 0); }
                else if (i % 24 == 23) step = Mathf.Max(0.5f, step * 0.78f);
            }
            if (cost < least) { least = cost; found = now; }
        }
        return thumbs[key] = found;
    }

    /// <summary>How bad a way for the thumb to lie this is.</summary>
    float Clumsy(float[] t, in Held held, Vector3 place)
    {
        Place(0, Quaternion.AngleAxis(t[0] * side, Vector3.forward), t[1], t[2], t[3]);
        float off = Gap(0, 2, held) * 100f, cost = off * off * 8f;
        for (int bone = 0; bone < 2; bone++) cost += 20f * Sq(Mathf.Min(0f, Gap(0, bone, held)) * 100f);
        var along = (joint[3] - joint[2]).normalized;
        var pad = Vector3.Cross(last * axis[0][2], along).normalized;
        var touch = Vector3.Lerp(joint[2], joint[3], Pad);
        // What it touches: the nearest point of the middle line of what is held.
        var core = held.centre;
        if (held.shape == HandShape.Rim)
        {
            var hub = held.centre - held.spoke;
            core = hub + Vector3.ProjectOnPlane(touch - hub, Vector3.Cross(held.spoke, held.axis).normalized).normalized * held.spoke.magnitude;
        }
        else if (held.shape == HandShape.Fist) core += held.axis * Vector3.Dot(touch - core, held.axis);
        cost += 1.6f * (1f - Vector3.Dot(pad, (core - touch).normalized));
        cost += 1.5f * (1f - Vector3.Dot((touch - (held.shape == HandShape.Rim ? core : held.centre)).normalized, place));
        for (int bone = 1; bone < 3; bone++)
            for (int i = 1; i <= 3; i++)
            {
                var p = Vector3.Lerp(joint[bone], joint[bone + 1], i / 3f);
                for (int j = 0; j < 8; j++)
                {
                    if (j % 4 == 3) continue;
                    Vector3 a = others[j], ab = others[j + 1] - a;
                    float near = (p - a - ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude;
                    cost += 9f * Sq(Mathf.Max(0f, 0.0185f - near) * 100f);
                }
            }
        cost += 0.35f * (Sq((t[0] - 28f) / 45f) + Sq(t[1] / 24f) + Sq((t[2] - 12f) / 28f) + Sq((t[3] - 14f) / 32f));
        // As far as a thumb goes.
        cost += 0.05f * (Sq(Mathf.Max(0f, -14f - t[0])) + Sq(Mathf.Max(0f, t[0] - 82f)) + Sq(Mathf.Max(0f, -28f - t[1])) + Sq(Mathf.Max(0f, t[1] - 42f)) + Sq(Mathf.Max(0f, -14f - t[2])) + Sq(Mathf.Max(0f, t[2] - 58f)) + Sq(Mathf.Max(0f, -16f - t[3])) + Sq(Mathf.Max(0f, t[3] - 70f)));
        return cost;
    }

    Held Seen(in Grip grip, Vector3 wrist, Quaternion turn)
    {
        var back = Quaternion.Inverse(turn);
        return new Held
        {
            shape = grip.shape, centre = back * (grip.centre - wrist), axis = back * grip.axis, spoke = back * grip.spoke, stem = back * grip.stem,
            radius = grip.radius, stemRadius = grip.stemRadius, half = 0.013f, top = grip.top,
        };
    }

    /// <summary>How far a point is from the surface of what is held (less than nothing: inside it).</summary>
    static float Off(in Held held, Vector3 p)
    {
        var d = p - held.centre;
        float off;
        switch (held.shape)
        {
            case HandShape.Ball:
                off = d.magnitude - held.radius;
                break;
            case HandShape.Rim:
            {
                // The wheel's own circle, seen from its middle.
                float reach = held.spoke.magnitude;
                var face = Vector3.Cross(held.spoke / reach, held.axis);
                var from = p - (held.centre - held.spoke);
                float high = Vector3.Dot(from, face);
                off = new Vector2((from - face * high).magnitude - reach, high).magnitude - held.radius;
                break;
            }
            case HandShape.Pinch:
            {
                // Two faces, and nothing beside them.
                float across = Mathf.Abs(Vector3.Dot(d, held.axis)), beside = (d - held.axis * Vector3.Dot(d, held.axis)).magnitude;
                off = beside < held.half ? across - held.radius : new Vector2(Mathf.Max(0f, across - held.radius), beside - held.half).magnitude;
                break;
            }
            default:
            {
                float high = Vector3.Dot(d, held.axis);
                off = (d - held.axis * high).magnitude - held.radius;
                // Over the top of a knob a finger is clear of it.
                if (held.shape == HandShape.Knob && high > held.top) off = new Vector2(Mathf.Max(0f, off), high - held.top).magnitude;
                break;
            }
        }
        return off;
    }

    /// <summary>How deep a finger's last two bones are in what the thing stands on (less than nothing: clear of it).</summary>
    float InStem(int finger, in Held held)
    {
        float worst = -1f, length = held.stem.sqrMagnitude;
        for (int bone = 1; bone < 3; bone++)
            for (int i = 1; i <= 4; i++)
            {
                var d = Vector3.Lerp(joint[bone], joint[bone + 1], i * 0.25f) - held.centre;
                worst = Mathf.Max(worst, held.stemRadius + flesh[finger][bone] * 0.85f - (d - held.stem * Mathf.Clamp01(Vector3.Dot(d, held.stem) / length)).magnitude);
            }
        return worst;
    }

    /// <summary>How far a finger's bone is from being on it, over the whole of its length.</summary>
    float Gap(int finger, int bone, in Held held)
    {
        float least = float.MaxValue, thick = flesh[finger][bone];
        for (int i = 1; i <= 4; i++) least = Mathf.Min(least, Off(held, Vector3.Lerp(joint[bone], joint[bone + 1], i * 0.25f)) - thick);
        return least;
    }

    /// <summary>Closes a finger joint by joint: each goes on until the finger past it has met what is held, and stops there while the next closes further.</summary>
    bool Wrap(int finger, in Held held, float[] pose)
    {
        float[] open = FistOpen, shut = FistShut;
        const int Steps = 26;
        var aside = Aside(finger, pose);
        float t0 = 0f, t1 = 0f, t2 = 0f;
        int free = 0;
        float was0 = 1f, was1 = 1f, was2 = 1f;
        for (int i = 0; i <= Steps && free < 3; i++)
        {
            float t = i / (float)Steps, before = Mathf.Max(0f, (i - 1f) / Steps);
            float a = free > 0 ? t0 : t, b = free > 1 ? t1 : t, c = t;
            Place(finger, aside, Mathf.Lerp(open[0], shut[0], a), Mathf.Lerp(open[1], shut[1], b), Mathf.Lerp(open[2], shut[2], c));
            float now0 = Gap(finger, 0, held), now1 = Gap(finger, 1, held), now2 = Gap(finger, 2, held);
            // The outermost bone that has met it holds back every joint before it.
            float stop = -1f;
            int upTo = free;
            if (now2 <= 0f) { stop = Mathf.Lerp(before, t, was2 / Mathf.Max(1e-5f, was2 - now2)); upTo = 3; }
            else if (free < 2 && now1 <= 0f) { stop = Mathf.Lerp(before, t, was1 / Mathf.Max(1e-5f, was1 - now1)); upTo = 2; }
            else if (free < 1 && now0 <= 0f) { stop = Mathf.Lerp(before, t, was0 / Mathf.Max(1e-5f, was0 - now0)); upTo = 1; }
            if (upTo > free)
            {
                stop = i == 0 ? 0f : Mathf.Clamp(stop, before, t);
                if (free < 1) t0 = stop;
                if (free < 2 && upTo > 1) t1 = stop;
                if (upTo > 2) t2 = stop;
                free = upTo;
            }
            else { was0 = Mathf.Max(1e-4f, now0); was1 = Mathf.Max(1e-4f, now1); was2 = Mathf.Max(1e-4f, now2); }
        }
        if (free < 1) t0 = 1f; // It closed on nothing.
        if (free < 2) t1 = 1f;
        if (free < 3) t2 = 1f;
        float knuckle = Mathf.Lerp(open[0], shut[0], t0), middle = Mathf.Lerp(open[1], shut[1], t1), end = Mathf.Lerp(open[2], shut[2], t2);
        if (held.stemRadius > 0f)
        {
            // Round the ball and up against its stem: opened again as far as that is in the way.
            const float Back = 0.06f;
            float keep = 1f, was = 0f;
            for (float back = 0f; back <= 0.72f; back += Back)
            {
                Place(finger, aside, knuckle, middle * (1f - back), end * (1f - back));
                float deep = InStem(finger, held);
                keep = 1f - back;
                if (deep <= 0f) { if (back > 0f) keep += Back * -deep / Mathf.Max(1e-5f, was - deep); break; }
                was = deep;
            }
            middle *= keep;
            end *= keep;
        }
        pose[finger * 3] = knuckle;
        pose[finger * 3 + 1] = middle;
        pose[finger * 3 + 2] = end;
        return free > 0;
    }

    /// <summary>Opens or closes a finger that is about right until its tip is just on what is pinched; leaves it if it doesn't come near.</summary>
    void Settle(int finger, in Held held, float[] pose)
    {
        var aside = Aside(finger, pose);
        float a = pose[finger * 3], b = pose[finger * 3 + 1], c = pose[finger * 3 + 2], was = 0f;
        const float From = -26f, To = 40f, Step = 3f;
        for (float by = From; by <= To; by += Step)
        {
            // Mostly at the knuckle; the thumb at its joints, as its root has swung it round.
            Place(finger, aside, a + by * (finger == 0 ? 0.5f : 0.8f), b + by * (finger == 0 ? 0.7f : 0.45f), c + by * 0.25f);
            float now = Gap(finger, 2, held);
            if (now <= 0f)
            {
                if (by == From) return;
                float at = by - Step + Step * was / Mathf.Max(1e-5f, was - now);
                pose[finger * 3] = a + at * (finger == 0 ? 0.5f : 0.8f);
                pose[finger * 3 + 1] = b + at * (finger == 0 ? 0.7f : 0.45f);
                pose[finger * 3 + 2] = c + at * 0.25f;
                return;
            }
            was = now;
        }
    }

    /// <summary>For tests: how far each finger is from what is held (metres; less than nothing: inside it), thumb first.</summary>
    public float[] Gaps(in Grip grip, Vector3 wrist, Quaternion turn, float[] pose)
    {
        var held = Seen(grip, wrist, turn);
        var gaps = new float[5];
        for (int f = 0; f < 5; f++)
        {
            Place(f, Aside(f, pose), pose[f * 3], pose[f * 3 + 1], pose[f * 3 + 2]);
            gaps[f] = Mathf.Min(Gap(f, 0, held), Mathf.Min(Gap(f, 1, held), Gap(f, 2, held)));
        }
        return gaps;
    }
}
