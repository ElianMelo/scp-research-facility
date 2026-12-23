using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The operator on their feet. A control that can't be reached from the chair is walked to: they get up,
/// the chair rolls back, they go round the furniture (a path over the room's floor plan and the footprints
/// of what stands on it, both laid out by the scene builder) and stop an arm's length in front of the
/// control, where the hand can work it. Sit() takes them back. OperatorInteraction decides when, turns the
/// head, and puts the camera at Eye.
/// </summary>
public class OperatorWalk : MonoBehaviour
{
    /// <summary>What a piece of furniture covers of the floor.</summary>
    [Serializable]
    public struct Footprint
    {
        public Vector2 centre, half, along;

        public bool Covers(Vector2 p, float margin)
        {
            var d = p - centre;
            return Mathf.Abs(Vector2.Dot(d, along)) < half.x + margin && Mathf.Abs(Vector2.Dot(d, new Vector2(-along.y, along.x))) < half.y + margin;
        }
    }

    [SerializeField] Office office;
    [SerializeField] Footprint[] furniture = new Footprint[0];
    [Tooltip("The operator's chair: under them while they sit (and not drawn), pushed back while they are up.")]
    [SerializeField] Transform chair;
    [SerializeField] float speed = 2.15f;
    [Tooltip("The height of the eyes standing up, and the lowest they stoop to for something low.")]
    [SerializeField] Vector2 eyes = new Vector2(1.66f, 1.2f);
    [Tooltip("How far in front of a control they stand, and how much room they need round them.")]
    [SerializeField] float armsLength = 0.6f;
    [SerializeField] float girth = 0.2f;

    const float Cell = 0.08f;
    const float RiseTime = 0.38f;

    Vector3 seat;
    Vector2 feet, feetVelocity, from;
    float height, heightGoal, heightVelocity, up, rate, gone, length, dropped = -1f;
    Vector3 dropFrom;
    readonly List<Vector2> path = new List<Vector2>();
    bool toSeat;

    bool[] open;
    int wide, deep;
    Vector2 corner;

    Vector3 chairRest, chairAt;
    float chairTurn, chairOut;
    Renderer[] chairLook;
    Collider[] chairBody;

    /// <summary>In the chair, at the desk. Not while getting up or walking back to it.</summary>
    public bool Seated { get; private set; } = true;
    public bool Walking => path.Count > 1 || dropped >= 0f;
    /// <summary>On the way back to the chair.</summary>
    public bool Returning => toSeat && !Seated;
    /// <summary>How far out of the chair, 0 to 1.</summary>
    public float Up => Mathf.SmoothStep(0f, 1f, up);
    /// <summary>What is left of the walk (metres).</summary>
    public float Left => path.Count > 1 ? Mathf.Max(0f, length - gone) : 0f;
    /// <summary>Steps taken, and how fast they are going, 0 to 1: the arms swing with it.</summary>
    public float Stride { get; private set; }
    public float Pace { get; private set; }

    /// <summary>Where the eyes are, with the little rise and fall of walking.</summary>
    public Vector3 Eye
    {
        get
        {
            if (dropped >= 0f) return Vector3.Lerp(dropFrom, seat, Mathf.SmoothStep(0f, 1f, dropped));
            if (Seated) return seat;
            float bob = Mathf.Abs(Mathf.Sin(Stride * Mathf.PI)) * 0.024f * Pace;
            return new Vector3(feet.x, Mathf.Lerp(seat.y, height, Up) + bob, feet.y);
        }
    }

    public Vector3 Feet => new Vector3(feet.x, 0f, feet.y);

    public void Configure(Office plan, Footprint[] things, Transform seatChair)
    {
        office = plan; furniture = things; chair = seatChair;
    }

    /// <summary>Told by OperatorInteraction where the eyes are in the chair.</summary>
    public void Settle(Vector3 seatedEye)
    {
        seat = seatedEye;
        feet = Flat(seat);
        height = heightGoal = eyes.x;
        if (chair == null) return;
        chairRest = new Vector3(seat.x, chair.position.y, seat.z - 0.06f);
        chairLook = chair.GetComponentsInChildren<Renderer>();
        chairBody = chair.GetComponentsInChildren<Collider>();
        ShowChair(false);
    }

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    // ---------------------------------------------------------------- the floor

    void Map()
    {
        if (open != null) return;
        var plan = office != null ? office.Floor : null;
        if (plan == null || plan.Length < 3) { open = new bool[0]; return; }
        Vector2 min = plan[0], max = plan[0];
        foreach (var p in plan) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        corner = min;
        wide = Mathf.CeilToInt((max.x - min.x) / Cell) + 1;
        deep = Mathf.CeilToInt((max.y - min.y) / Cell) + 1;
        open = new bool[wide * deep];
        for (int y = 0; y < deep; y++)
            for (int x = 0; x < wide; x++)
                open[y * wide + x] = Clear(At(x, y));
    }

    Vector2 At(int x, int y) => corner + new Vector2(x, y) * Cell;

    bool Clear(Vector2 p)
    {
        if (office == null || !office.Inside(p, girth + 0.05f)) return false;
        foreach (var f in furniture) if (f.Covers(p, girth)) return false;
        return true;
    }

    /// <summary>Nothing stands there, nor the chair they left, nor whatever has come into the room.</summary>
    bool Free(Vector2 p, bool minding)
    {
        int x = Mathf.RoundToInt((p.x - corner.x) / Cell), y = Mathf.RoundToInt((p.y - corner.y) / Cell);
        if (x < 0 || y < 0 || x >= wide || y >= deep || !open[y * wide + x]) return false;
        if (!minding) return true;
        if (!Seated && !toSeat && chairOut > 0.5f && (p - Flat(chairAt)).sqrMagnitude < 0.16f) return false;
        var other = HallStalker.InRoom;
        return other == null || (p - Flat(other.Value)).sqrMagnitude > 0.2f;
    }

    /// <summary>A free place near a point, for something that wants to stand there; null if there is none.</summary>
    public Vector3? Near(Vector3 point, float within = 0.6f)
    {
        Map();
        var p = Flat(point);
        for (float r = 0f; r <= within; r += 0.1f)
            for (int i = 0; i < (r == 0f ? 1 : 12); i++)
            {
                float a = i * Mathf.PI / 6f;
                var q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (open.Length > 0 && Free(q, false)) return new Vector3(q.x, point.y, q.y);
            }
        return null;
    }

    /// <summary>
    /// Where to stand to work something at a point whose face looks that way, and how high the eyes are there:
    /// square in front of it, a little to its left for the right hand, or as near to that as the furniture lets.
    /// </summary>
    public (Vector2 feet, float eye) Place(Vector3 point, Vector3 outward)
    {
        Map();
        var o = new Vector2(outward.x, outward.z);
        if (o.magnitude < 0.2f) o = Flat(seat) - Flat(point);
        o.Normalize();
        var best = feet;
        float least = float.MaxValue;
        foreach (float d in new[] { 0f, -0.06f, 0.08f, 0.16f })
            for (int i = 0; i < 9; i++)
            {
                float a = (i + 1) / 2 * (i % 2 == 0 ? 1f : -1f) * 17f;
                var way = Turn(o, a);
                // To the left of it as they face it.
                var p = Flat(point) + way * (armsLength + d) + new Vector2(way.y, -way.x) * 0.13f;
                if (open.Length > 0 && !Free(p, true)) continue;
                float cost = Mathf.Abs(d) * 4f + Mathf.Abs(a) * 0.012f + (p - feet).magnitude * 0.12f;
                if (cost < least) { least = cost; best = p; }
            }
        // Everything in front of it is taken: the nearest there is.
        if (least == float.MaxValue && Near(new Vector3(point.x, 0f, point.z) + new Vector3(o.x, 0f, o.y) * armsLength, 1.2f) is Vector3 near) best = Flat(near);
        return (best, Mathf.Clamp(point.y + 0.5f, eyes.y, eyes.x));
    }

    static Vector2 Turn(Vector2 v, float degrees)
    {
        float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // ---------------------------------------------------------------- going somewhere

    /// <summary>Gets up, if need be, and walks to a place on the floor.</summary>
    public void GoTo(Vector2 place, float eye)
    {
        if (dropped >= 0f) return;
        Map();
        bool rising = Seated;
        toSeat = false;
        heightGoal = eye;
        if (rising) height = eye;
        Find(place);
        if (rising) PushChair();
        Seated = false;
    }

    /// <summary>Back to the chair.</summary>
    public void Sit()
    {
        if (Seated || toSeat || dropped >= 0f) return;
        Map();
        toSeat = true;
        heightGoal = eyes.x;
        Find(Flat(seat));
    }

    /// <summary>Dragged back into the chair, in a moment (containment lost); in none at all, atOnce.</summary>
    public void Drop(bool atOnce = false)
    {
        if (atOnce) { if (!Seated) TakeSeat(); return; }
        if (Seated || dropped >= 0f) return;
        dropFrom = Eye;
        dropped = 0f;
        path.Clear();
    }

    /// <summary>The operator's chair, and where it stands when they are in it.</summary>
    public Transform Chair => chair;
    public Vector3 ChairRest => chairRest;

    /// <summary>Whether a piece of furniture stands on a point of the floor, or so near to it.</summary>
    public bool Blocked(Vector3 p, float margin)
    {
        foreach (var f in furniture) if (f.Covers(Flat(p), margin)) return true;
        return false;
    }

    /// <summary>The way over the open floor between two places, corner by corner, for something else that walks it; null if there is none.</summary>
    public List<Vector3> Way(Vector3 a, Vector3 b)
    {
        Map();
        var way = open.Length > 0 && Nearest(Flat(a), out var from) && Nearest(Flat(b), out var to) ? Search(from, to) : null;
        if (way == null) return null;
        var pulled = new List<Vector3>();
        foreach (var p in Tight(way)) pulled.Add(new Vector3(p.x, 0f, p.y));
        return pulled;
    }

    /// <summary>The open floor nearest to a place, if there is any within a long step of it.</summary>
    bool Nearest(Vector2 p, out Vector2 at)
    {
        at = p;
        if (Free(p, false)) return true;
        for (float r = Cell; r < 1.3f; r += Cell)
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8f;
                at = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (Free(at, false)) return true;
            }
        return false;
    }

    /// <summary>Pulled tight: each leg as long as nothing is in it.</summary>
    List<Vector2> Tight(List<Vector2> way)
    {
        var legs = new List<Vector2> { way[0] };
        int at = 0;
        while (at < way.Count - 1)
        {
            int next = way.Count - 1;
            while (next > at + 1 && !Straight(way[at], way[next])) next--;
            legs.Add(way[next]);
            at = next;
        }
        return legs;
    }

    /// <summary>The shortest way over the open floor, pulled straight; straight there when there is none.</summary>
    void Find(Vector2 to)
    {
        from = feet;
        path.Clear();
        gone = 0f;
        var way = open.Length > 0 ? Search(from, to) : null;
        if (way != null) path.AddRange(Tight(way));
        else { path.Add(from); path.Add(to); }
        length = 0f;
        for (int i = 1; i < path.Count; i++) length += (path[i] - path[i - 1]).magnitude;
        if (length < 0.02f && !toSeat) path.Clear();
    }

    bool Straight(Vector2 a, Vector2 b)
    {
        int n = Mathf.CeilToInt((b - a).magnitude / (Cell * 0.6f));
        for (int i = 1; i < n; i++) if (!Free(Vector2.Lerp(a, b, i / (float)n), true)) return false;
        return true;
    }

    List<Vector2> Search(Vector2 a, Vector2 b)
    {
        int start = Index(a), goal = Index(b);
        if (start < 0 || goal < 0) return null;
        var cost = new Dictionary<int, float> { [start] = 0f };
        var came = new Dictionary<int, int>();
        var edge = new SortedSet<(float, int)> { (0f, start) };
        while (edge.Count > 0)
        {
            var first = edge.Min;
            edge.Remove(first);
            int here = first.Item2;
            if (here == goal)
            {
                var way = new List<Vector2> { b };
                while (came.TryGetValue(here, out int before)) { here = before; if (here != start) way.Add(At(here % wide, here / wide)); }
                way.Add(a);
                way.Reverse();
                return way;
            }
            int x = here % wide, y = here / wide;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx, ny = y + dy, next = ny * wide + nx;
                    if (nx < 0 || ny < 0 || nx >= wide || ny >= deep) continue;
                    // The two ends may be tight; everything between them is open floor.
                    if (next != goal && !Free(At(nx, ny), true)) continue;
                    float c = cost[here] + (dx != 0 && dy != 0 ? 1.414f : 1f);
                    if (cost.TryGetValue(next, out float known) && known <= c + 1e-4f) continue;
                    if (cost.ContainsKey(next)) edge.Remove((known + Guess(next, goal), next));
                    cost[next] = c;
                    came[next] = here;
                    edge.Add((c + Guess(next, goal), next));
                }
        }
        return null;
    }

    float Guess(int a, int b) => Vector2.Distance(new Vector2(a % wide, a / wide), new Vector2(b % wide, b / wide));

    int Index(Vector2 p)
    {
        int x = Mathf.RoundToInt((p.x - corner.x) / Cell), y = Mathf.RoundToInt((p.y - corner.y) / Cell);
        return x < 0 || y < 0 || x >= wide || y >= deep ? -1 : y * wide + x;
    }

    /// <summary>One frame of it, before the camera is placed.</summary>
    public void Tick(float dt)
    {
        if (dt <= 0f) return;
        if (dropped >= 0f)
        {
            dropped += dt / 0.28f;
            if (dropped >= 1f) TakeSeat();
            return;
        }
        if (Seated) { Pace = 0f; return; }

        bool going = path.Count > 1;
        float left = Left;
        // Up first, then off; at the chair, down once they are over it.
        bool down = toSeat && left < 0.12f;
        up = Mathf.MoveTowards(up, down ? 0f : 1f, dt / RiseTime);
        float want = !going ? 0f : Mathf.Min(speed, Mathf.Sqrt(2f * 6.5f * left) + 0.08f);
        rate = Mathf.MoveTowards(rate, want, 9f * dt);
        gone = Mathf.Min(length, gone + rate * Mathf.InverseLerp(0.15f, 0.7f, toSeat ? 1f : up) * dt);
        var before = feet;
        if (going) feet = Vector2.SmoothDamp(feet, Along(gone), ref feetVelocity, 0.07f, 10f, dt);
        height = Mathf.SmoothDamp(height, heightGoal, ref heightVelocity, 0.18f, 6f, dt);

        float moved = (feet - before).magnitude;
        Pace = Mathf.Lerp(Pace, Mathf.Clamp01(moved / dt / speed), 1f - Mathf.Exp(-10f * dt));
        float stepped = Stride;
        Stride += moved / 0.62f;
        if (Mathf.Floor(Stride + 0.5f) > Mathf.Floor(stepped + 0.5f))
        {
            int foot = Mathf.FloorToInt(Stride + 0.5f);
            OfficeAmbience.At(Feet + Vector3.up * 0.05f, OfficeAudio.Step(0, foot % 5), 0.3f * Mathf.Lerp(0.5f, 1f, Pace), UnityEngine.Random.Range(1.02f, 1.14f), 7f);
        }

        if (going && left <= 0.002f && (feet - path[path.Count - 1]).magnitude < 0.012f && !toSeat) { path.Clear(); rate = 0f; }
        if (down && up <= 0f) { TakeSeat(); return; }
        MoveChair(dt, left);
    }

    void TakeSeat()
    {
        Seated = true;
        toSeat = false;
        dropped = -1f;
        up = rate = Pace = 0f;
        path.Clear();
        feet = Flat(seat);
        feetVelocity = Vector2.zero;
        chairOut = 0f;
        ShowChair(false);
    }

    Vector2 Along(float distance)
    {
        if (path.Count == 0) return feet;
        for (int i = 1; i < path.Count; i++)
        {
            float leg = (path[i] - path[i - 1]).magnitude;
            if (distance <= leg || i == path.Count - 1) return Vector2.Lerp(path[i - 1], path[i], leg > 1e-4f ? distance / leg : 1f);
            distance -= leg;
        }
        return path[path.Count - 1];
    }

    // ---------------------------------------------------------------- the chair

    /// <summary>The chair without anybody in it (an ending shows the room from outside): where on the floor, and how far it has been turned.</summary>
    public void LeaveChair(bool shown, Vector3 at, float turned)
    {
        if (chair == null) return;
        if (shown) chair.SetPositionAndRotation(new Vector3(at.x, chairRest.y, at.z), Quaternion.Euler(0f, 180f + turned, 0f));
        ShowChair(shown);
    }

    void ShowChair(bool on)
    {
        if (chair == null) return;
        foreach (var r in chairLook) r.enabled = on;
        foreach (var c in chairBody) c.enabled = on;
    }

    /// <summary>It rolls off behind them, to the side they don't go.</summary>
    void PushChair()
    {
        if (chair == null) return;
        float most = -1f;
        chairAt = chairRest + new Vector3(0.45f, 0f, -0.3f);
        foreach (var by in new[] { new Vector2(0.5f, -0.2f), new Vector2(-0.5f, -0.2f), new Vector2(0.42f, -0.5f), new Vector2(-0.42f, -0.5f) })
        {
            var p = Flat(chairRest) + by;
            if (open.Length > 0 && !Free(p, false)) continue;
            float near = 10f;
            for (float s = 0f; s <= length; s += 0.08f) near = Mathf.Min(near, (Along(s) - p).magnitude - (s < 0.4f ? -0.3f : 0f));
            if (path.Count > 0) near = Mathf.Min(near, (path[path.Count - 1] - p).magnitude);
            if (near > most) { most = near; chairAt = new Vector3(p.x, chairRest.y, p.y); }
        }
        chairTurn = UnityEngine.Random.Range(25f, 55f) * Mathf.Sign(chairAt.x - chairRest.x);
        chairOut = 0f;
        ShowChair(true);
        OfficeAmbience.At(chairRest + Vector3.up * 0.3f, OfficeAudio.Latch(), 0.22f, 0.7f, 6f);
    }

    void MoveChair(float dt, float left)
    {
        if (chair == null) return;
        // Back under them as they come up to it.
        chairOut = Mathf.MoveTowards(chairOut, toSeat && left < 0.75f ? 0f : 1f, dt / (toSeat ? 0.3f : 0.55f));
        float k = 1f - (1f - chairOut) * (1f - chairOut);
        chair.SetPositionAndRotation(Vector3.Lerp(chairRest, chairAt, k), Quaternion.Euler(0f, 180f + chairTurn * k, 0f));
        // They lower themselves into it: from there it is under the view.
        if (toSeat && Up < 0.5f) ShowChair(false);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        foreach (var f in furniture)
            Gizmos.DrawWireCube(new Vector3(f.centre.x, 0.1f, f.centre.y), new Vector3(f.half.x * 2f, 0.1f, f.half.y * 2f));
    }
#endif
}
