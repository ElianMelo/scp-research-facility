using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The real surface of a part that is held: the triangles of its models, in the part's own directions and in metres,
/// so that it stays good however the part is moved. Made once for each part, beside the game: Ready it as the room
/// starts, and there is nothing to wait for when a hand comes to it.
/// </summary>
public class GripSurface
{
    struct Facet
    {
        public Vector3 a, ab, ac, normal, middle;
        public float reach;
    }

    // The ones that can be touched; the ones of those near the hand, which are all that is looked at (Focus); and the last that was found.
    readonly List<Facet> all = new List<Facet>();
    Facet[] facets = new Facet[0];
    int count, hint;
    Vector3 middle;
    float round;

    static readonly Dictionary<Transform, GripSurface> made = new Dictionary<Transform, GripSurface>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() => made.Clear();

    /// <summary>The surface of a part, or null if its models can't be read.</summary>
    public static GripSurface Of(Transform part)
    {
        var found = Ready(part);
        if (found == null) return null;
        if (found.making != null) { found.making.Wait(); found.making = null; }
        return found.all.Count > 0 ? found : null;
    }

    /// <summary>Has the surface of a part made, without waiting for it.</summary>
    public static GripSurface Ready(Transform part)
    {
        if (part == null) return null;
        if (!made.TryGetValue(part, out var found))
        {
            // Parts of rooms that have been left.
            if (made.Count > 96) made.Clear();
            made[part] = found = new GripSurface(part);
        }
        return found;
    }

    Task making;

    GripSurface(Transform part)
    {
        var back = Quaternion.Inverse(part.rotation);
        var points = new List<Vector3>();
        var order = new List<int>();
        var solid = new List<Facet>();
        foreach (var model in part.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = model.sharedMesh;
            if (mesh == null || !mesh.isReadable || !model.TryGetComponent<MeshRenderer>(out var drawn) || !drawn.enabled) continue;
            mesh.GetVertices(points);
            var place = model.transform.localToWorldMatrix;
            for (int i = 0; i < points.Count; i++) points[i] = back * (place.MultiplyPoint3x4(points[i]) - part.position);
            bool mirrored = place.determinant < 0f;
            var paints = drawn.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                // Letters and thrown light have models too, and nobody can touch them.
                var paint = s < paints.Length ? paints[s] : null;
                if (paint == null || paint.renderQueue > 2500 || mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                mesh.GetTriangles(order, s);
                for (int i = 0; i < order.Count; i += 3)
                {
                    Vector3 a = points[order[i]], b = points[order[i + (mirrored ? 2 : 1)]], c = points[order[i + (mirrored ? 1 : 2)]];
                    var normal = Vector3.Cross(b - a, c - a);
                    // Unity's own normalized gives up on what is this small.
                    float size = normal.magnitude;
                    if (size < 1e-10f) continue;
                    var middle = (a + b + c) / 3f;
                    solid.Add(new Facet
                    {
                        a = a, ab = b - a, ac = c - a, normal = normal / size, middle = middle,
                        reach = Mathf.Sqrt(Mathf.Max((a - middle).sqrMagnitude, Mathf.Max((b - middle).sqrMagnitude, (c - middle).sqrMagnitude))),
                    });
                }
            }
        }
        // Models are solids pushed into one another. What is inside of another one is no surface at all.
        whole = solid.ToArray();
        making = Task.Run(() =>
        {
            for (int i = 0; i < 3; i++) rays[i] = new Rays(whole, Ways[i]);
            foreach (var f in whole)
                if (!Inside(f.middle + f.normal * 0.0002f)) all.Add(f);
        });
    }

    readonly Facet[] whole;
    readonly Rays[] rays = new Rays[3];
    // Any three that no model is lined up with.
    static readonly Vector3[] Ways = { new Vector3(0.137f, 0.973f, 0.186f).normalized, new Vector3(0.941f, -0.211f, 0.265f).normalized, new Vector3(-0.232f, 0.173f, 0.957f).normalized };

    /// <summary>Whether a place is inside the solid. Three rays vote on it, since some models have no bottom.</summary>
    bool Inside(Vector3 p)
    {
        int votes = 0;
        for (int i = 0; i < 3; i++) if (rays[i].Around(whole, p) > 0) votes++;
        return votes > 1;
    }

    /// <summary>The facets sorted by where they are across one direction, to count quickly how many a ray that way goes out through.</summary>
    class Rays
    {
        readonly int side;
        readonly Vector3 way, u, v;
        readonly float left, low, across, up;
        // The facets of every cell one after another, and where each cell's begin.
        readonly int[] begin, held;

        public Rays(Facet[] facets, Vector3 way)
        {
            this.way = way;
            u = Vector3.Cross(way, Mathf.Abs(way.y) < 0.8f ? Vector3.up : Vector3.right).normalized;
            v = Vector3.Cross(way, u);
            Vector2 least = Vector2.one * 1e6f, most = -least;
            foreach (var f in facets) { Bounds(f, out var a, out var b); least = Vector2.Min(least, a); most = Vector2.Max(most, b); }
            left = least.x; low = least.y;
            side = Mathf.Clamp((int)Mathf.Sqrt(facets.Length), 12, 96);
            across = side / Mathf.Max(1e-4f, most.x - least.x); up = side / Mathf.Max(1e-4f, most.y - least.y);
            begin = new int[side * side + 1];
            // Counted first, then filled from the end of each cell back.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < facets.Length; i++)
                {
                    Bounds(facets[i], out var a, out var b);
                    for (int y = Cell((a.y - low) * up); y <= Cell((b.y - low) * up); y++)
                        for (int x = Cell((a.x - left) * across); x <= Cell((b.x - left) * across); x++)
                            if (pass == 0) begin[y * side + x]++; else held[--begin[y * side + x]] = i;
                }
                if (pass > 0) break;
                for (int i = 1; i <= side * side; i++) begin[i] += begin[i - 1];
                held = new int[begin[side * side]];
            }
        }

        int Cell(float x) => Mathf.Clamp((int)x, 0, side - 1);

        void Bounds(in Facet f, out Vector2 least, out Vector2 most)
        {
            Vector2 a = new Vector2(Vector3.Dot(f.a, u), Vector3.Dot(f.a, v)), b = a + new Vector2(Vector3.Dot(f.ab, u), Vector3.Dot(f.ab, v)), c = a + new Vector2(Vector3.Dot(f.ac, u), Vector3.Dot(f.ac, v));
            least = Vector2.Min(a, Vector2.Min(b, c)); most = Vector2.Max(a, Vector2.Max(b, c));
        }

        /// <summary>How many solids a place is inside of: the times a ray from it goes out, less the times it goes in.</summary>
        public int Around(Facet[] facets, Vector3 p)
        {
            float x = (Vector3.Dot(p, u) - left) * across, y = (Vector3.Dot(p, v) - low) * up;
            if (x < 0f || y < 0f || x >= side || y >= side) return 0;
            int cell = Cell(y) * side + Cell(x), times = 0;
            for (int i = begin[cell]; i < begin[cell + 1]; i++)
            {
                ref var f = ref facets[held[i]];
                var h = Vector3.Cross(way, f.ac);
                float det = Vector3.Dot(f.ab, h);
                if (Mathf.Abs(det) < 1e-14f) continue;
                var s = p - f.a;
                float k = Vector3.Dot(s, h) / det;
                if (k < 0f || k > 1f) continue;
                var q = Vector3.Cross(s, f.ab);
                float l = Vector3.Dot(way, q) / det;
                if (l < 0f || k + l > 1f || Vector3.Dot(f.ac, q) / det <= 0f) continue;
                times += Vector3.Dot(way, f.normal) > 0f ? 1 : -1;
            }
            return times;
        }
    }

    public int Count => all.Count;

    /// <summary>How far the part goes down against a direction (in its own space): what it stands on is there.</summary>
    public float Lowest(Vector3 up)
    {
        float least = float.MaxValue;
        foreach (var f in all) least = Mathf.Min(least, Vector3.Dot(f.middle, up));
        return least;
    }

    /// <summary>Looks only at what is this near to a place (in the part's space) from here on.</summary>
    public void Focus(Vector3 place, float within)
    {
        if (facets.Length > 0 && (place - middle).sqrMagnitude < 0.0001f && Mathf.Abs(round - within) < 0.001f) return;
        middle = place; round = within;
        if (facets.Length == 0) facets = new Facet[all.Count];
        count = 0; hint = 0;
        foreach (var f in all)
            if ((f.middle - place).magnitude - f.reach < within + 0.01f) facets[count++] = f;
        // One after another in a model they are side by side too: a ball round every few, and most are passed over at once.
        int balls = (count + Few - 1) / Few;
        if (bulk.Length < balls) bulk = new Vector4[balls];
        for (int b = 0; b < balls; b++)
        {
            int from = b * Few, to = Mathf.Min(count, from + Few);
            var centre = Vector3.zero;
            for (int i = from; i < to; i++) centre += facets[i].middle;
            centre /= to - from;
            float reach = 0f;
            for (int i = from; i < to; i++) reach = Mathf.Max(reach, (facets[i].middle - centre).magnitude + facets[i].reach);
            bulk[b] = new Vector4(centre.x, centre.y, centre.z, reach);
        }
    }

    const int Few = 12;
    Vector4[] bulk = new Vector4[0];

    /// <summary>
    /// The place on the surface nearest to a point (in the part's space), which way the surface faces there, and how
    /// far off the point is: less than nothing when it is inside. Looks no further than a distance.
    /// </summary>
    public float Nearest(Vector3 p, float within, out Vector3 point, out Vector3 normal)
    {
        float best = within, facing = 0f;
        point = p; normal = Vector3.zero;
        // The one found last first: it is mostly near, and rules out most of the others.
        for (int k = -1; k < count; k++)
        {
            int i = k < 0 ? hint : k;
            if (i >= count) continue;
            if (k >= 0 && k % Few == 0)
            {
                ref var ball = ref bulk[k / Few];
                float bx = p.x - ball.x, by = p.y - ball.y, bz = p.z - ball.z, reach = best + ball.w + 1e-5f;
                if (bx * bx + by * by + bz * bz > reach * reach) { k += Few - 1; continue; }
            }
            ref var f = ref facets[i];
            float x = p.x - f.middle.x, y = p.y - f.middle.y, z = p.z - f.middle.z, far = best + f.reach + 1e-5f;
            if (x * x + y * y + z * z > far * far) continue;
            var on = Closest(f, p);
            var off = p - on;
            float d = off.magnitude;
            if (d > best + 1e-5f) continue;
            // On an edge, the face that looks at the point the most squarely says which side of it the point is on.
            float looks = d > 1e-6f ? Mathf.Abs(Vector3.Dot(off, f.normal)) / d : 1f;
            if (d > best - 1e-5f && looks <= facing) continue;
            best = Mathf.Min(best, d); facing = looks; point = on; normal = f.normal; hint = i;
        }
        if (normal == Vector3.zero) return within;
        // Straight off the middle of a face there is no doubt which side of it that is; off an edge there is.
        bool inside = Vector3.Dot(p - point, normal) < 0f;
        if (best > 0.0003f && (inside || facing < 0.95f)) inside = Inside(p);
        // Round an edge the way out is straight away from it.
        if (best > 0.0008f) normal = (inside ? point - p : p - point) / Mathf.Max(best, 1e-6f);
        return inside ? -best : best;
    }

    /// <summary>Where a ball that comes from a place this way first touches the surface, and which way that faces.</summary>
    public bool Meet(Vector3 from, Vector3 way, float radius, float far, out Vector3 point, out Vector3 normal)
    {
        float gone = 0f;
        for (int i = 0; i < 24; i++)
        {
            float d = Nearest(from + way * gone, 0.06f, out point, out normal) - radius;
            if (d < 0.0001f) return i > 0 && normal != Vector3.zero;
            gone += d;
            if (gone > far) break;
        }
        point = from; normal = -way;
        return false;
    }

    static Vector3 Closest(in Facet f, Vector3 p)
    {
        var ap = p - f.a;
        float d1 = Vector3.Dot(f.ab, ap), d2 = Vector3.Dot(f.ac, ap);
        if (d1 <= 0f && d2 <= 0f) return f.a;
        var bp = ap - f.ab;
        float d3 = Vector3.Dot(f.ab, bp), d4 = Vector3.Dot(f.ac, bp);
        if (d3 >= 0f && d4 <= d3) return f.a + f.ab;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return f.a + f.ab * (d1 / (d1 - d3));
        var cp = ap - f.ac;
        float d5 = Vector3.Dot(f.ab, cp), d6 = Vector3.Dot(f.ac, cp);
        if (d6 >= 0f && d5 <= d6) return f.a + f.ac;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return f.a + f.ac * (d2 / (d2 - d6));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f) return f.a + f.ab + (f.ac - f.ab) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
        float k = 1f / (va + vb + vc);
        return f.a + f.ab * (vb * k) + f.ac * (vc * k);
    }
}

/// <summary>
/// Where each finger of a hand is on what it holds: places on the part itself, so that they go along with it when it
/// is turned or pushed. Found by HandSkeleton.Plan, and kept to by HandSkeleton.Follow.
/// </summary>
public class Fingerhold
{
    public Transform part;
    /// <summary>For each finger: whether it has hold, how far down its last bone it touches, where on the part and which way that faces (in the part's space).</summary>
    public readonly bool[] on = new bool[5];
    public readonly float[] along = new float[5];
    public readonly Vector3[] point = new Vector3[5], normal = new Vector3[5];
    /// <summary>How near each came to its place (metres), for tests.</summary>
    public readonly float[] off = new float[5];
    /// <summary>The same place in the hand when it took hold: where a finger that has been dragged too far goes back to.</summary>
    public readonly Vector3[] home = new Vector3[5], homeNormal = new Vector3[5];
    /// <summary>For a finger that is stepping to another place: how much of that is left (1 to 0), and where it lifted off, in the part's space.</summary>
    public readonly float[] step = new float[5];
    public readonly Vector3[] from = new Vector3[5];
    /// <summary>The pose that holds it, and the one that is open just wide enough to take it.</summary>
    public readonly float[] closed = new float[HandSkeleton.Angles], open = new float[HandSkeleton.Angles];
    /// <summary>How the hand lay to the part when this was found (in the part's space), and what the part was.</summary>
    public Vector3 wrist;
    public Quaternion turn = Quaternion.identity;
    public HandShape shape;
    public bool ready;
    /// <summary>Where the middle of the hold is, and which way what it stands on faces and how high that is (no way: nothing to mind). In the part's space.</summary>
    public Vector3 centre, up;
    public float floor;
    /// <summary>How far the plan has got: a finger at a time, then how it opens.</summary>
    public int next;
    public bool Planned => next > 5;
    /// <summary>For each finger, how long until it may look for a better place again (seconds).</summary>
    public readonly float[] wait = new float[5];

    public void Drop() { ready = false; part = null; Release(); }
    /// <summary>Every finger lets go of its place.</summary>
    public void Release() { for (int f = 0; f < 5; f++) { on[f] = false; step[f] = 0f; } }
}

/// <summary>
/// Inverse kinematics for the fingers. A finger is asked to bring the skin of its pad to a place on a surface, facing
/// it; it gets there with its four joints (aside, and three that close), each no further than such a joint goes, bent
/// the way fingers bend, out of the thing it is holding and off the finger beside it.
/// </summary>
public partial class HandSkeleton
{
    // What each of the last placed finger's four joints turns about, in the hand's space, and the way its pad faces.
    readonly Vector3[] about = new Vector3[4];
    Vector3 pad;

    // How far each joint goes (degrees): aside, then the three that close.
    static readonly float[] FingerLeast = { -17f, -24f, -3f, -9f }, FingerMost = { 17f, 92f, 112f, 74f };
    static readonly float[] ThumbLeast = { -14f, -32f, -14f, -18f }, ThumbMost = { 84f, 42f, 58f, 66f };

    // The normal equations of a step: four joints.
    readonly float[] square = new float[16], right = new float[4], row = new float[4], by = new float[4], rest = new float[4];

    void Seat(int finger, float[] pose)
    {
        Place(finger, Aside(finger, pose), pose[finger * 3], pose[finger * 3 + 1], pose[finger * 3 + 2]);
        var bones = axis[finger];
        var aside = Aside(finger, pose);
        about[0] = (finger == 0 ? Vector3.forward : Vector3.up) * side;
        about[1] = aside * bones[0];
        var turn = aside * Quaternion.AngleAxis(pose[finger * 3], bones[0]);
        about[2] = turn * bones[1];
        about[3] = turn * Quaternion.AngleAxis(pose[finger * 3 + 1], bones[1]) * bones[2];
        pad = Vector3.Cross(about[3], (joint[3] - joint[2]).normalized).normalized;
    }

    /// <summary>The middle of a finger this far along its last bone. It touches a surface when that is the flesh's thickness off it.</summary>
    Vector3 Tip(float along) => Vector3.Lerp(joint[2], joint[3], along);

    // How thick the pad is (metres), a third, a half, three quarters and all of the way along the last bone.
    static readonly float[][] pads =
    {
        new[] { 0.0122f, 0.0116f, 0.0102f, 0.0049f }, new[] { 0.0100f, 0.0093f, 0.0078f, 0.0046f }, new[] { 0.0095f, 0.0090f, 0.0078f, 0.0041f },
        new[] { 0.0076f, 0.0074f, 0.0059f, 0.0028f }, new[] { 0.0065f, 0.0066f, 0.0061f, 0.0038f },
    };

    static float Thick(int finger, float along)
    {
        var t = pads[finger];
        return along < 0.5f ? Mathf.Lerp(t[0], t[1], Mathf.InverseLerp(0.33f, 0.5f, along)) : along < 0.75f ? Mathf.Lerp(t[1], t[2], (along - 0.5f) * 4f) : Mathf.Lerp(t[2], t[3], (along - 0.75f) * 4f);
    }

    /// <summary>How fast a place on the finger moves this way for each joint: only the joints before its bone move it.</summary>
    void Moves(Vector3 place, Vector3 way, int bone)
    {
        for (int j = 0; j < 4; j++)
            row[j] = j > bone + 1 ? 0f : Vector3.Dot(Vector3.Cross(about[j], place - joint[Mathf.Max(0, j - 1)]), way);
    }

    void Ask(float error, float weight)
    {
        weight *= weight;
        for (int i = 0; i < 4; i++)
        {
            float w = row[i] * weight;
            if (w == 0f) continue;
            right[i] += w * error;
            for (int j = 0; j < 4; j++) square[i * 4 + j] += w * row[j];
        }
    }

    /// <summary>What is around a finger while its place is being looked for.</summary>
    struct Around
    {
        public GripSurface surface;
        // From the hand's space to the part's.
        public Quaternion turn;
        public Vector3 at;
        /// <summary>What a knob stands on, now in the hand's space.</summary>
        public Vector3 up;
        public float floor;
        public float Nearest(Vector3 p, float within, out Vector3 point, out Vector3 normal)
        {
            float d = surface.Nearest(turn * p + at, within, out point, out normal);
            var back = Quaternion.Inverse(turn);
            point = back * (point - at);
            normal = back * normal;
            return d;
        }
    }

    /// <summary>
    /// One step of a finger towards touching a place on a surface that faces this way. Damped least squares: where it
    /// is comes first by far, then which way the pad faces, then being bent as fingers are. how: only as near to the surface as
    /// that, wherever on it (Near), or on that very place (On), or neither (Off); clear: out of the surface with the rest of itself;
    /// beside: the finger it keeps off, or -1.
    /// </summary>
    void Step(int finger, float along, Vector3 target, Vector3 normal, Aim how, float[] pose, bool clear, in Around around, int beside)
    {
        System.Array.Clear(square, 0, 16);
        System.Array.Clear(right, 0, 4);
        if (how != Aim.Off)
        {
            var tip = Tip(along);
            var off = target + normal * Thick(finger, along) - tip;
            if (how == Aim.Near)
            {
                Moves(tip, normal, 2);
                Ask(Vector3.Dot(off, normal), 1f);
            }
            else
                for (int k = 0; k < 3; k++)
                {
                    Moves(tip, k == 0 ? Vector3.right : k == 1 ? Vector3.up : Vector3.forward, 2);
                    Ask(off[k], 1f);
                }
            // The pad needn't be square to it: a quarter of a right angle either way is as good.
            var twist = Vector3.Cross(pad, -normal);
            float angle = Vector3.Angle(pad, -normal);
            if (angle > 20f)
            {
                twist = twist.normalized * ((angle - 20f) * Mathf.Deg2Rad);
                for (int k = 0; k < 3; k++)
                {
                    for (int j = 0; j < 4; j++) row[j] = Vector3.ProjectOnPlane(about[j], pad)[k];
                    Ask(twist[k], 0.0022f);
                }
            }
        }
        if (clear)
            for (int bone = 0; bone < 3; bone++)
                for (int i = 1; i <= 2; i++)
                {
                    var p = Vector3.Lerp(joint[bone], joint[bone + 1], i * 0.5f - (bone == 2 ? 0.1f : 0f));
                    float thick = bone == 2 ? Thick(finger, i * 0.5f - 0.1f) : flesh[finger][bone];
                    float d = around.Nearest(p, thick, out _, out var out_) - thick, over_ = around.up == Vector3.zero ? 1f : Vector3.Dot(p, around.up) - around.floor - thick;
                    if (over_ < Mathf.Min(d, 0f)) { d = over_; out_ = around.up; }
                    if (d > -0.0003f) continue;
                    Moves(p, out_, bone);
                    Ask(-d, 0.8f);
                }
        if (beside >= 0)
            for (int bone = 1; bone < 3; bone++)
                for (int i = 1; i <= 2; i++)
                {
                    var p = Vector3.Lerp(joint[bone], joint[bone + 1], i * 0.5f);
                    float least = float.MaxValue;
                    var away = Vector3.zero;
                    for (int other = 0; other < 3; other++)
                    {
                        Vector3 a = placed[beside * 4 + other], ab = placed[beside * 4 + other + 1] - a;
                        var gap = p - a - ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                        if (gap.sqrMagnitude < least) { least = gap.sqrMagnitude; away = gap; }
                    }
                    least = Mathf.Sqrt(least);
                    const float Wide = 0.0158f;
                    if (least > Wide) continue;
                    // Fingers lie side by side: it goes to its own side, not over.
                    var out_ = (away / Mathf.Max(least, 1e-5f) + Vector3.right * (side * (finger == 0 ? -0.2f : 0.8f))).normalized;
                    Moves(p, out_, bone);
                    Ask(Wide - least, 0.6f);
                }
        // Bent as it was to begin with, and the last joint about half as far as the one before it.
        for (int j = 0; j < 4; j++)
        {
            System.Array.Clear(row, 0, 4);
            row[j] = 1f;
            Ask((rest[j] - Joint(finger, j, pose)) * Mathf.Deg2Rad, j == 0 ? 0.0005f : 0.0003f);
        }
        if (finger > 0)
        {
            row[0] = row[1] = 0f; row[2] = -0.55f; row[3] = 1f;
            Ask((0.55f * pose[finger * 3 + 1] - pose[finger * 3 + 2]) * Mathf.Deg2Rad, 0.0007f);
        }
        for (int j = 0; j < 4; j++) square[j * 5] += 4e-6f;

        // A joint that would go past its end stops there, and the others are asked again to make up for it.
        float[] low = finger == 0 ? ThumbLeast : FingerLeast, high = finger == 0 ? ThumbMost : FingerMost;
        for (int again = 0; again < 4; again++)
        {
            Solve();
            int worst = -1;
            float past = 1e-4f;
            for (int j = 0; j < 4; j++)
            {
                float to = Joint(finger, j, pose) + by[j] * Mathf.Rad2Deg, beyond = Mathf.Max(low[j] - to, to - high[j]);
                if (beyond > past) { past = beyond; worst = j; }
            }
            if (worst < 0) break;
            float stop = (Mathf.Clamp(Joint(finger, worst, pose) + by[worst] * Mathf.Rad2Deg, low[worst], high[worst]) - Joint(finger, worst, pose)) * Mathf.Deg2Rad;
            for (int i = 0; i < 4; i++)
            {
                right[i] -= square[i * 4 + worst] * stop;
                square[i * 4 + worst] = square[worst * 4 + i] = 0f;
            }
            square[worst * 5] = 1f;
            right[worst] = stop;
        }
        float largest = 0f;
        for (int j = 0; j < 4; j++) largest = Mathf.Max(largest, Mathf.Abs(by[j]));
        float all = Mathf.Rad2Deg * (largest > 0.3f ? 0.3f / largest : 1f);
        for (int j = 0; j < 4; j++)
        {
            int k = j == 0 ? Swing + finger : finger * 3 + j - 1;
            pose[k] = Mathf.Clamp(pose[k] + by[j] * all, low[j], high[j]);
        }
    }

    readonly float[] left = new float[16], over = new float[4];

    /// <summary>Four equations: straight through.</summary>
    void Solve()
    {
        System.Array.Copy(square, left, 16);
        System.Array.Copy(right, over, 4);
        for (int i = 0; i < 4; i++)
            for (int k = i + 1; k < 4; k++)
            {
                float m = left[k * 4 + i] / left[i * 5];
                for (int j = i; j < 4; j++) left[k * 4 + j] -= m * left[i * 4 + j];
                over[k] -= m * over[i];
            }
        for (int i = 3; i >= 0; i--)
        {
            float v = over[i];
            for (int j = i + 1; j < 4; j++) v -= left[i * 4 + j] * by[j];
            by[i] = v / left[i * 5];
        }
    }

    enum Aim { Off, Near, On }

    static float Joint(int finger, int j, float[] pose) => pose[j == 0 ? Swing + finger : finger * 3 + j - 1];

    // Where the joints of every finger ended up, for the ones beside them.
    readonly Vector3[] placed = new Vector3[20];

    /// <summary>What is round a hand that lies like this to the part it holds (in the part's space).</summary>
    static Around Round(Fingerhold hold, Quaternion turn, Vector3 at)
    {
        var around = new Around { surface = GripSurface.Of(hold.part), turn = turn, at = at, up = Quaternion.Inverse(turn) * hold.up, floor = hold.floor - Vector3.Dot(at, hold.up) };
        around.surface?.Focus(hold.centre, 0.085f);
        return around;
    }

    /// <summary>
    /// Begins to find a place for every finger on what is held, for a hand that lies like this: closes on it roughly. More
    /// then does the rest, a finger at each call, so that no frame has to wait for all of it.
    /// </summary>
    public void Begin(in Grip grip, Vector3 wrist, Quaternion turn, Fingerhold hold)
    {
        var part = grip.part;
        var back = Quaternion.Inverse(part.rotation);
        var surface = GripSurface.Of(part);
        // Fingers that have hold of the same thing keep it until it is their turn.
        if (hold.part != part) hold.Release();
        hold.part = part; hold.shape = grip.shape; hold.turn = back * turn; hold.wrist = back * (wrist - part.position);
        hold.centre = back * (grip.centre - part.position);
        hold.ready = surface != null;
        hold.up = hold.ready && grip.shape == HandShape.Knob ? back * grip.outward : Vector3.zero;
        hold.floor = hold.up == Vector3.zero ? 0f : surface.Lowest(hold.up) + 0.002f;
        Close(grip, wrist, turn, false, hold.open);
        Close(grip, wrist, turn, true, hold.closed);
        hold.next = hold.ready ? 0 : 6;
    }

    static bool Tips(Fingerhold hold) => hold.shape == HandShape.Pinch || hold.shape == HandShape.Knob;
    static int Beside(int finger, bool tips) => finger == 0 ? (tips ? -1 : 1) : finger == 1 ? -1 : finger - 1;

    /// <summary>
    /// The next finger of a plan that was begun: walks its pad over the real surface to the nearest place it can be put.
    /// </summary>
    public void More(Fingerhold hold)
    {
        if (hold.Planned || !hold.ready) return;
        var around = Round(hold, hold.turn, hold.wrist);
        bool tips = Tips(hold);
        if (hold.next < 5)
        {
            // The thumb last: it goes where the others leave it room.
            int f = (hold.next + 1) % 5;
            Seek(f, Beside(f, tips), tips, around, hold);
            Lay(f, hold.closed);
            hold.next++;
            return;
        }
        hold.next = 6;
        if (!tips) return;
        // Open: each pad straight off from its own place.
        for (int f = 0; f < 5; f++)
        {
            Copy(f, hold.closed, hold.open);
            Recall(f, hold.closed);
            if (hold.on[f])
                for (int i = 0; i < 7; i++)
                {
                    Seat(f, hold.open);
                    Step(f, hold.along[f], hold.home[f] + hold.homeNormal[f] * 0.013f, hold.homeNormal[f], Aim.On, hold.open, false, around, -1);
                }
            else
                for (int j = 0; j < 3; j++) hold.open[f * 3 + j] -= 5f;
        }
    }

    void Lay(int finger, float[] pose)
    {
        Seat(finger, pose);
        for (int j = 0; j < 4; j++) placed[finger * 4 + j] = joint[j];
    }

    static void Copy(int finger, float[] a, float[] b)
    {
        for (int j = 0; j < 3; j++) b[finger * 3 + j] = a[finger * 3 + j];
        b[Swing + finger] = a[Swing + finger];
    }

    void Recall(int finger, float[] pose)
    {
        for (int j = 0; j < 4; j++) rest[j] = Joint(finger, j, pose);
    }

    readonly float[] before = new float[Angles];

    /// <summary>Finds a finger's place: from how it closed by itself first, and if that leads nowhere from wider open, then from further shut.</summary>
    void Seek(int f, int beside, bool tips, in Around around, Fingerhold hold)
    {
        var pose = hold.closed;
        hold.on[f] = false;
        Copy(f, pose, before);
        bool stray = false;
        for (int again = 0; again < 3; again++)
        {
            float open = again == 0 ? 0f : again == 1 ? 0.45f : -0.18f;
            for (int j = 0; j < 3; j++) pose[f * 3 + j] = Mathf.LerpUnclamped(before[f * 3 + j], hold.open[f * 3 + j], open);
            pose[Swing + f] = before[Swing + f];
            if (Reach(f, beside, tips, around, hold))
            {
                if (tips || !Strays(f, pose)) return;
                hold.on[f] = false;
                stray = true;
                continue;
            }
            // Too far off altogether.
            if (hold.off[f] > 0.015f) break;
        }
        // Nothing for it to do: as it was, or beside a knob as the finger next to it, a little more bent; only out of the way.
        Copy(f, before, pose);
        if (hold.shape == HandShape.Knob && f > 2)
        {
            float[] more = { 7f, 12f, 7f };
            for (int j = 0; j < 3; j++) pose[f * 3 + j] = pose[f * 3 - 3 + j] + more[j];
            pose[Swing + f] = pose[Swing + f - 1] + 3f;
        }
        else if (stray) CurlAlong(f, pose, around);
        Recall(f, pose);
        for (int i = 0; i < 6; i++)
        {
            Seat(f, pose);
            Step(f, Pad, Vector3.zero, Vector3.up, Aim.Off, pose, true, around, beside);
        }
    }

    static float Bent(int finger, float[] pose) => pose[finger * 3] + pose[finger * 3 + 1] + pose[finger * 3 + 2];

    /// <summary>
    /// Whether a finger of a fist lies as no hand would have it: stuck out straight, or back from its knuckle, to touch
    /// something while the finger beside it is curled.
    /// </summary>
    static bool Strays(int finger, float[] pose) =>
        finger > 1 && (Bent(finger, pose) < Bent(finger - 1, pose) - 55f || pose[finger * 3] < pose[finger * 3 - 3] - 16f);

    /// <summary>Curls a finger with nothing to hold along with the one beside it, as nearly as there is room for it.</summary>
    void CurlAlong(int finger, float[] pose, in Around around)
    {
        float least = float.MaxValue, best = 0f;
        for (int i = 0; i < 9; i++)
        {
            // As much as the other, then a little more, a little less, and so on.
            float more = (i + 1) / 2 * 14f * (i % 2 == 0 ? -1f : 1f);
            Curl(finger, more, pose);
            Seat(finger, pose);
            float cost = Mathf.Max(0f, Sunk(finger, around) - 0.0008f) * 1000f + i * 0.12f;
            if (cost < least) { least = cost; best = more; }
        }
        Curl(finger, best, pose);
    }

    static void Curl(int finger, float more, float[] pose)
    {
        int k = finger * 3;
        pose[k] = Mathf.Max(pose[k - 3], 4f) + 4f + more * 0.35f;
        pose[k + 1] = Mathf.Clamp(pose[k - 2] + 3f + more, 4f, 108f);
        pose[k + 2] = Mathf.Clamp(pose[k - 1] + more * 0.5f, 2f, 70f);
        pose[Swing + finger] = pose[Swing + finger - 1];
    }

    /// <summary>How deep a finger is in what is round it, but for its pad (metres).</summary>
    float Sunk(int finger, in Around around)
    {
        float worst = 0f;
        for (int bone = 0; bone < 3; bone++)
            for (int i = 1; i <= 2; i++)
            {
                float u = i * 0.5f - (bone == 2 ? 0.1f : 0f), thick = bone == 2 ? Thick(finger, u) : flesh[finger][bone];
                worst = Mathf.Max(worst, thick - around.Nearest(Vector3.Lerp(joint[bone], joint[bone + 1], u), thick, out _, out _));
            }
        return worst;
    }

    bool Reach(int f, int beside, bool tips, in Around around, Fingerhold hold)
    {
        var pose = hold.closed;
        Recall(f, pose);
        Seat(f, pose);
        // A fingertip hold is on the pads. In a fist, whatever part of the last bone is nearest already.
        float along = Pad;
        if (!tips)
        {
            float least = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                float u = 0.4f + i * 0.16f, d = Mathf.Abs(around.Nearest(Vector3.Lerp(joint[2], joint[3], u), 0.05f, out _, out _) - Thick(f, u));
                if (d < least - 0.0004f) { least = d; along = u; }
            }
        }
        // How far it goes to find a place: to a fingertip hold a good way, but a fist is a fist.
        float far = tips ? 0.055f : 0.024f, miss = 1f;
        Vector3 on = Vector3.zero, out_ = Vector3.up;
        for (int i = 0; i < 14; i++)
        {
            float d = around.Nearest(Tip(along), far + 0.01f, out on, out out_);
            miss = Mathf.Abs(d - Thick(f, along));
            if (d > far || miss < 0.0002f && i > 5) break;
            Step(f, along, on, out_, Aim.Near, pose, i > 3, around, beside);
            Seat(f, pose);
        }
        // The last of the way with nothing else to think of.
        for (int i = 0; i < 8 && miss < 0.012f; i++)
        {
            float d = around.Nearest(Tip(along), far + 0.01f, out on, out out_);
            miss = Mathf.Abs(d - Thick(f, along));
            if (i == 7) break;
            Step(f, along, on, out_, Aim.Near, pose, true, around, -1);
            Seat(f, pose);
        }
        hold.off[f] = miss;
        if (miss < 0.0012f && Vector3.Dot(pad, -out_) > 0.15f && Sunk(f, around) < 0.0022f)
        {
            hold.on[f] = true;
            hold.along[f] = along;
            hold.home[f] = on; hold.homeNormal[f] = out_;
            hold.point[f] = around.turn * on + around.at;
            hold.normal[f] = around.turn * out_;
            hold.step[f] = 0f;
            return true;
        }
        return false;
    }

    /// <summary>How far the part may carry a finger from where it took hold before the finger lifts and goes back there (metres).</summary>
    const float Drag = 0.013f;

    /// <summary>
    /// Keeps every finger that has hold where it is on the part, wherever the hand and the part have got to since. A finger
    /// that has been carried too far steps back to where it was in the hand, one or two at a time; one that can't be
    /// there any more without going into the part looks for a better place. pose is where the fingers are, and is
    /// changed. settled: the hand has had hold for a while, and nothing jumps.
    /// </summary>
    public void Follow(Fingerhold hold, bool slips, bool settled, Vector3 wrist, Quaternion turn, float dt, float[] pose)
    {
        var part = hold.part;
        var back = Quaternion.Inverse(part.rotation);
        var around = Round(hold, back * turn, back * (wrist - part.position));
        bool tips = Tips(hold), sought = !settled;
        var home = Quaternion.Inverse(around.turn);
        int lifted = 0;
        for (int f = 0; f < 5; f++) if (hold.on[f] && hold.step[f] > 0f) lifted++;
        float ease = settled ? 1f - Mathf.Exp(-18f * dt) : 1f;
        for (int f = 0; f < 5; f++)
        {
            if (!hold.on[f])
            {
                for (int j = 0; j < 3; j++) pose[f * 3 + j] = Mathf.Lerp(pose[f * 3 + j], hold.closed[f * 3 + j], ease);
                pose[Swing + f] = Mathf.Lerp(pose[Swing + f], hold.closed[Swing + f], ease);
                continue;
            }
            var on = home * (hold.point[f] - around.at);
            var out_ = home * hold.normal[f];
            // What turns round in the hand slides under the fingers.
            if (slips) { on = hold.home[f]; out_ = hold.homeNormal[f]; }
            else if (hold.step[f] <= 0f)
            {
                float gone = (on - hold.home[f]).magnitude;
                // Not all of them at the same moment.
                if (gone > Drag * (1f + 0.22f * ((f * 2) % 5)) && lifted < 2 || gone > Drag * 2.4f)
                {
                    float d = around.Nearest(hold.home[f] + hold.homeNormal[f] * 0.004f, 0.03f, out var there, out var faces);
                    if (d < 0.03f)
                    {
                        hold.from[f] = hold.point[f];
                        hold.point[f] = around.turn * there + around.at;
                        hold.normal[f] = around.turn * faces;
                        hold.step[f] = 1f;
                        on = there; out_ = faces;
                        lifted++;
                    }
                }
            }
            if (hold.step[f] > 0f)
            {
                hold.step[f] = Mathf.Max(0f, hold.step[f] - dt / 0.13f);
                float k = Mathf.SmoothStep(1f, 0f, hold.step[f]);
                on = Vector3.Lerp(home * (hold.from[f] - around.at), on, k) + out_ * (0.009f * Mathf.Sin(k * Mathf.PI));
            }
            Recall(f, hold.closed);
            Seat(f, pose);
            float off = 1f;
            for (int i = 0; i < 5; i++)
            {
                Step(f, hold.along[f], on, out_, Aim.On, pose, i > 0, around, -1);
                Seat(f, pose);
                off = (on + out_ * Thick(f, hold.along[f]) - Tip(hold.along[f])).magnitude;
                if (off < 0.0001f && i > 1) break;
            }
            hold.wait[f] -= dt;
            if (sought || hold.step[f] > 0f || hold.wait[f] > 0f || lifted > 1 || off < 0.0025f && Sunk(f, around) < 0.003f) continue;
            // One of them in a frame.
            sought = true;
            hold.wait[f] = 0.3f;
            int beside = Beside(f, tips);
            if (beside >= 0) Lay(beside, pose);
            var was = hold.point[f];
            Seek(f, beside, tips, around, hold);
            if (!hold.on[f]) continue;
            hold.from[f] = was;
            hold.step[f] = 1f;
            lifted++;
        }
    }

    /// <summary>For tests: the two ends of a finger's bone in a pose, and the way its underside faces, in the hand's space.</summary>
    public (Vector3 a, Vector3 b, Vector3 under) Bone(int finger, int bone, float[] pose)
    {
        Seat(finger, pose);
        var along = (joint[bone + 1] - joint[bone]).normalized;
        return (joint[bone], joint[bone + 1], Vector3.Cross(about[bone + 1], along).normalized);
    }

    /// <summary>The middle of the tip of a pointing index finger in a pose, in the hand's space; Fingertip of it is flesh.</summary>
    public Vector3 Pointing(float[] pose)
    {
        Seat(1, pose);
        return Tip(Pointed);
    }
    public static float Fingertip => Thick(1, Pointed);
    const float Pointed = 0.88f;

    /// <summary>Puts the pad of the index finger on a place, facing it. Returns how far it is from it.</summary>
    public float Point(Vector3 place, Vector3 normal, Vector3 wrist, Quaternion turn, float[] pose, float[] like)
    {
        var back = Quaternion.Inverse(turn);
        var on = back * (place - wrist);
        var out_ = back * normal;
        Recall(1, like);
        Seat(1, pose);
        for (int i = 0; i < 4; i++)
        {
            Step(1, Pointed, on, out_, Aim.On, pose, false, default, -1);
            Seat(1, pose);
        }
        return (on + out_ * Thick(1, Pointed) - Tip(Pointed)).magnitude;
    }
}
