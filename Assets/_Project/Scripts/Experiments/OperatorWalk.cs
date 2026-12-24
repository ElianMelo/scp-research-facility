using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The operator on their feet: they walk where the keys say (Step), and slide along what is in their way,
/// which is the walls of the room's floor plan and the footprints of what stands on it (both laid out by the
/// scene builder), the chair, and whatever has come into the room. OperatorInteraction reads the keys and
/// puts the camera at Eye. It also knows the open floor, for anything else that walks or stands in the room.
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

        /// <summary>Moves somebody of this girth out of it, the shortest way; false if they aren't in it.</summary>
        public bool Clear(ref Vector2 p, float girth)
        {
            var across = new Vector2(-along.y, along.x);
            var d = p - centre;
            var q = new Vector2(Vector2.Dot(d, along), Vector2.Dot(d, across));
            var near = new Vector2(Mathf.Clamp(q.x, -half.x, half.x), Mathf.Clamp(q.y, -half.y, half.y));
            var off = q - near;
            float gap = off.magnitude;
            if (gap >= girth - 1e-4f) return false;
            if (gap > 1e-5f) q = near + off * (girth / gap);
            // Right inside it: out by the nearest side.
            else if (half.x - Mathf.Abs(q.x) < half.y - Mathf.Abs(q.y)) q.x = (half.x + girth) * (q.x < 0f ? -1f : 1f);
            else q.y = (half.y + girth) * (q.y < 0f ? -1f : 1f);
            p = centre + along * q.x + across * q.y;
            return true;
        }
    }

    [SerializeField] Office office;
    [SerializeField] Footprint[] furniture = new Footprint[0];
    [Tooltip("The operator's chair: it stands to one side while they are up, and isn't drawn when they are in it (an ending).")]
    [SerializeField] Transform chair;
    [Tooltip("Metres per second.")]
    [SerializeField] float speed = 2.15f;
    [Tooltip("How quickly they get up to that, and come to a stand (metres per second, per second).")]
    [SerializeField] Vector2 quick = new Vector2(12f, 16f);
    [Tooltip("The height of the eyes standing up.")]
    [SerializeField] float eyes = 1.52f;
    [Tooltip("How much room they need round them.")]
    [SerializeField] float girth = 0.2f;

    const float Cell = 0.08f;
    /// <summary>How near the middle of the chair they get, and how near something that is in the room with them.</summary>
    const float ChairRoom = 0.42f, OtherRoom = 0.42f;

    Vector3 seat;
    Vector2 feet, velocity;

    bool[] open;
    int wide, deep;
    Vector2 corner;

    Vector3 chairRest, chairAt;
    Renderer[] chairLook;
    bool parked;

    /// <summary>Steps taken, and how fast they are going, 0 to 1.</summary>
    public float Stride { get; private set; }
    public float Pace { get; private set; }

    /// <summary>Where the eyes are, with a very little rise and fall in walking.</summary>
    public Vector3 Eye => new Vector3(feet.x, eyes + Mathf.Abs(Mathf.Sin(Stride * Mathf.PI)) * 0.009f * Pace, feet.y);

    public Vector3 Feet => new Vector3(feet.x, 0f, feet.y);

    public void Configure(Office plan, Footprint[] things, Transform seatChair)
    {
        office = plan; furniture = things; chair = seatChair;
    }

    /// <summary>
    /// Told by OperatorInteraction where the eyes are in the chair and which way it faces: a run begins on their feet,
    /// up against the desk, where an arm gets to everything on it, with the chair pushed aside.
    /// </summary>
    public void Settle(Vector3 seatedEye, Vector3 facing)
    {
        seat = seatedEye;
        feet = Flat(seat);
        if (Near(new Vector3(feet.x, 0f, feet.y)) is Vector3 clear) feet = Flat(clear);
        var ahead = Flat(facing).normalized * 0.02f;
        for (int i = 0; i < 40; i++)
        {
            // Straight at it, not sliding off along anything.
            var next = Slide(feet, feet + ahead);
            if ((next - feet - ahead).sqrMagnitude > 1e-6f) break;
            feet = next;
        }
        if (chair == null) return;
        chairRest = new Vector3(seat.x, chair.position.y, seat.z - 0.06f);
        chairLook = chair.GetComponentsInChildren<Renderer>();
        Park();
    }

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    // ---------------------------------------------------------------- walking

    /// <summary>One frame of walking: which way, over the floor, and how fast of a full pace (0 to 1).</summary>
    public void Step(Vector2 way, float dt)
    {
        if (dt <= 0f) return;
        // A long frame must not carry them through anything.
        dt = Mathf.Min(dt, 0.05f);
        way = Vector2.ClampMagnitude(way, 1f);
        velocity = Vector2.MoveTowards(velocity, way * speed, (way.sqrMagnitude > 0.01f ? quick.x : quick.y) * dt);
        var next = Slide(feet, feet + velocity * dt);
        float moved = (next - feet).magnitude;
        // Up against something, they don't go on pushing at it.
        velocity = Vector2.ClampMagnitude((next - feet) / dt, speed);
        feet = next;

        Pace = Mathf.Lerp(Pace, Mathf.Clamp01(moved / dt / speed), 1f - Mathf.Exp(-10f * dt));
        float stepped = Stride;
        Stride += moved / 0.62f;
        if (Mathf.Floor(Stride + 0.5f) > Mathf.Floor(stepped + 0.5f))
        {
            int foot = Mathf.FloorToInt(Stride + 0.5f);
            OfficeAmbience.At(Feet + Vector3.up * 0.05f, OfficeAudio.Step(0, foot % 5), 0.3f * Mathf.Lerp(0.5f, 1f, Pace), UnityEngine.Random.Range(1.02f, 1.14f), 7f);
        }
    }

    /// <summary>As far on from one place towards another as what stands about lets them, sliding along it.</summary>
    Vector2 Slide(Vector2 from, Vector2 to)
    {
        for (int i = 0; i < 6; i++)
        {
            bool clear = true;
            foreach (var f in furniture) clear &= !f.Clear(ref to, girth);
            clear &= !OffWalls(ref to, girth + 0.05f);
            if (parked) clear &= !Round(ref to, from, Flat(chairAt), ChairRoom);
            if (HallStalker.InRoom is Vector3 other) clear &= !Round(ref to, from, Flat(other), OtherRoom);
            if (clear) return to;
        }
        // Wedged between two things: no further.
        return from;
    }

    /// <summary>Back from the walls of the room.</summary>
    bool OffWalls(ref Vector2 p, float margin)
    {
        var plan = office != null ? office.Floor : null;
        if (plan == null || plan.Length < 3) return false;
        bool moved = false;
        for (int i = 0, j = plan.Length - 1; i < plan.Length; j = i++)
        {
            var ab = plan[i] - plan[j];
            var on = plan[j] + ab * Mathf.Clamp01(Vector2.Dot(p - plan[j], ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            var off = p - on;
            float gap = off.magnitude;
            if (gap >= margin - 1e-4f || gap < 1e-5f) continue;
            p = on + off * ((office.Inside(p) ? margin : -margin) / gap);
            moved = true;
        }
        return moved;
    }

    /// <summary>Round something that may have come up to them by itself: it stops them, but it doesn't shove them.</summary>
    static bool Round(ref Vector2 p, Vector2 from, Vector2 middle, float room)
    {
        room = Mathf.Min(room, (from - middle).magnitude);
        var off = p - middle;
        float gap = off.magnitude;
        if (gap >= room - 1e-4f || gap < 1e-5f) return false;
        p = middle + off * (room / gap);
        return true;
    }

    /// <summary>Puts them on their feet somewhere at once (tests).</summary>
    public void Stand(Vector3 place)
    {
        feet = Flat(Near(place, 1f) ?? place);
        velocity = Vector2.zero;
    }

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
        if (parked && (p - Flat(chairAt)).sqrMagnitude < ChairRoom * ChairRoom) return false;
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

    // ---------------------------------------------------------------- the chair

    /// <summary>The operator's chair, and where it stands when they are in it.</summary>
    public Transform Chair => chair;
    public Vector3 ChairRest => chairRest;

    /// <summary>In the chair at the desk, at once (an ending): it is under the view, so it isn't drawn.</summary>
    public void TakeSeat()
    {
        feet = Flat(seat);
        velocity = Vector2.zero;
        Pace = 0f;
        ShowChair(false);
    }

    /// <summary>The chair without anybody in it (an ending shows the room from outside): where on the floor, and how far it has been turned.</summary>
    public void LeaveChair(bool shown, Vector3 at, float turned)
    {
        if (chair == null) return;
        if (shown) chair.SetPositionAndRotation(new Vector3(at.x, chairRest.y, at.z), Quaternion.Euler(0f, 180f + turned, 0f));
        ShowChair(shown);
    }

    void ShowChair(bool on)
    {
        parked = false;
        if (chair == null) return;
        foreach (var r in chairLook) r.enabled = on;
    }

    /// <summary>
    /// Out of the way for the run: beside the operator rather than right at their back, away from the controls and off
    /// the ways to them, and never where it would cut a part of the floor off.
    /// </summary>
    void Park()
    {
        Map();
        var hands = Array.ConvertAll(FindObjectsByType<PanelControl>(FindObjectsInactive.Include, FindObjectsSortMode.None), c => Flat(c.HandPoint));
        var from = Flat(seat);
        var places = new List<(float score, Vector2 at)>();
        for (float out_ = 0.8f; out_ < 2.3f && open.Length > 0; out_ += 0.15f)
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f;
                var p = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * out_;
                // Its own width clear of everything.
                bool fits = Free(p, false);
                for (int k = 0; k < 8 && fits; k++) fits = Free(p + new Vector2(Mathf.Cos(k * Mathf.PI / 4f), Mathf.Sin(k * Mathf.PI / 4f)) * 0.14f, false);
                if (!fits) continue;
                float room = 1.1f, way = 0.55f;
                foreach (var h in hands)
                {
                    room = Mathf.Min(room, (h - p).magnitude);
                    var to = h - from;
                    float along = Mathf.Clamp01(Vector2.Dot(p - from, to) / Mathf.Max(0.01f, to.sqrMagnitude));
                    way = Mathf.Min(way, (from + to * along - p).magnitude);
                }
                float beside = Mathf.Min(Mathf.Abs(p.x - from.x), 1f);
                places.Add((room * 2f + way * 3f + beside * 2.5f - out_ * 0.4f - Mathf.Max(0f, p.y - from.y), p));
            }
        places.Sort((a, b) => b.score.CompareTo(a.score));
        foreach (var (_, at) in places)
        {
            if (CutOff(from, at) > 0.05f) continue;
            chairAt = new Vector3(at.x, chairRest.y, at.y);
            chair.SetPositionAndRotation(chairAt, Quaternion.Euler(0f, 180f + UnityEngine.Random.Range(25f, 55f) * Mathf.Sign(at.x - from.x), 0f));
            ShowChair(true);
            parked = true;
            return;
        }
        // No room for it anywhere: better no chair than one in the way.
        parked = false;
        ShowChair(false);
    }

    /// <summary>How much of the floor (square metres) can't be walked to any more with the chair in a place.</summary>
    float CutOff(Vector2 from, Vector2 chairPlace)
    {
        int start = Index(from);
        if (start < 0) return 0f;
        int Walked(bool minding)
        {
            bool Taken(int cell) => !open[cell] || minding && (At(cell % wide, cell / wide) - chairPlace).sqrMagnitude < ChairRoom * ChairRoom;
            var been = new bool[open.Length];
            var edge = new Stack<int>();
            edge.Push(start);
            been[start] = true;
            int count = 0;
            while (edge.Count > 0)
            {
                int here = edge.Pop(), x = here % wide, y = here / wide;
                count++;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0), next = ny * wide + nx;
                    if (nx < 0 || ny < 0 || nx >= wide || ny >= deep || been[next] || Taken(next)) continue;
                    been[next] = true;
                    edge.Push(next);
                }
            }
            return count;
        }
        int under = 0;
        for (int i = 0; i < open.Length; i++) if (open[i] && (At(i % wide, i / wide) - chairPlace).sqrMagnitude < ChairRoom * ChairRoom) under++;
        return (Walked(false) - Walked(true) - under) * Cell * Cell;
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
