using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What more than one subject's ending needs of the room (Ending): the chamber and its camera, a camera over the desk, a way down
/// a hall that goes through nothing, and how a hand goes from one place to another.
/// </summary>
public abstract partial class Ending
{
    /// <summary>The chamber: where it was kept, the camera that looks at it, and the way from the one to the other over the floor.</summary>
    protected (Vector3 spot, Vector3 lens, Vector3 to, Transform watches) Chamber()
    {
        var watches = experiment.FeedCamera != null ? experiment.FeedCamera.transform : null;
        var spot = experiment.Subject.position;
        // The floor itself, not the height that it is kept at.
        if (Cast(spot + Vector3.up * 0.7f, Vector3.down, 2f, out var floor)) spot.y = floor.point.y;
        else if (motion != null) spot.y = motion.GroundY;
        var lens = watches != null ? watches.position : spot + ahead * 3f + Vector3.up * 2f;
        return (spot, lens, Vector3.ProjectOnPlane(lens - spot, Vector3.up).normalized, watches);
    }

    /// <summary>The desk's camera, up in the corner, with a lamp of its own.</summary>
    protected (Vector3 at, Light lamp) DeskCamera(Vector3 a, Vector3 b)
    {
        var hung = Corner(a, b);
        return (hung, Lamp("Camera", hung, Color.white, 9f, 3f, Everything, a, 100f, true));
    }

    /// <summary>The way a hand goes from one place to another (0 to 1): off quickly and to rest slowly, fastest a little before the middle (Flash and Hogan's smoothest way, leaning forward as a reach does).</summary>
    protected static float Goes(float from, float to, float t)
    {
        float u = 1f - Mathf.Pow(1f - Mathf.Clamp01((t - from) / (to - from)), 1.25f);
        return u * u * u * (u * (6f * u - 15f) + 10f);
    }

    /// <summary>A hand that is on its way: through a, b and c in one curve, and never quite steady, because somebody holds it up.</summary>
    protected static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float u, float t) =>
        Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(b, c, u), u) + new Vector3(Mathf.Sin(t * 1.3f + 1f), Mathf.Sin(t * 1.9f), 0f) * 0.003f * (1f - u);

    // ---------------------------------------------------------------- the way down a hall

    protected const float Wide = 0.36f;

    protected static bool Bare(Vector3 at, float wide) => !Physics.CheckCapsule(at + Vector3.up * (wide + 0.08f), at + Vector3.up * (1.78f - wide), wide, ~0, QueryTriggerInteraction.Ignore);

    /// <summary>
    /// A way along a hall that keeps clear of everything that stands in it or hangs on its walls, as far as there is one: points
    /// on the floor, a step apart. The straightest there is.
    /// </summary>
    protected static Vector3[] Lane(Vector3 from, Vector3 along, float most)
    {
        along = Vector3.ProjectOnPlane(along, Vector3.up).normalized;
        var across = Vector3.Cross(Vector3.up, along);
        const float step = 0.2f, shift = 0.08f;
        const int half = 10, lanes = 2 * half + 1;
        int n = Mathf.Max(1, Mathf.FloorToInt(most / step)), last = 0;
        var cost = new float[n + 1, lanes];
        var before = new int[n + 1, lanes];
        Vector3 On(int i, int j) => from + along * (i * step) + across * ((j - half) * shift);
        for (int i = 0; i <= n; i++)
        {
            bool any = false;
            for (int j = 0; j < lanes; j++)
            {
                cost[i, j] = float.MaxValue;
                var at = On(i, j);
                if (!Bare(at, Wide)) continue;
                // Rather the middle than along the wall, and rather with an arm's room.
                float here = Mathf.Abs(j - half) * 0.02f + (Bare(at, Wide + 0.14f) ? 0f : 0.35f);
                if (i == 0) { cost[i, j] = here + Mathf.Abs(j - half) * 0.2f; any = true; continue; }
                for (int k = Mathf.Max(0, j - 2); k <= Mathf.Min(lanes - 1, j + 2); k++)
                {
                    if (cost[i - 1, k] >= float.MaxValue) continue;
                    float c = cost[i - 1, k] + here + Mathf.Abs(j - k) * 0.12f;
                    if (c < cost[i, j]) { cost[i, j] = c; before[i, j] = k; any = true; }
                }
            }
            if (!any) break;
            last = i;
        }
        var way = new Vector3[last + 1];
        int lane = half;
        for (int j = 0; j < lanes; j++) if (cost[last, j] < cost[last, lane]) lane = j;
        for (int i = last; i >= 0; i--) { way[i] = On(i, lane); lane = before[i, lane]; }
        return way;
    }

    /// <summary>Out of a door and down the hall, whichever way one gets further.</summary>
    protected Vector3[] Onward(Way out_, float most)
    {
        var across = Vector3.Cross(Vector3.up, out_.inward);
        Vector3[] best = null;
        foreach (var along in new[] { across, -across, -out_.inward })
        {
            var lane = Lane(out_.hall, along, most);
            if (best == null || Whole(lane) > Whole(best) + 0.4f) best = lane;
        }
        return best;
    }

    List<Vector2[]> boards;

    /// <summary>
    /// Whether there is a floor under a place and for so far round it. A catwalk's boards have no collider, so a ray goes
    /// through them into the pit: those are looked for in what is drawn.
    /// </summary>
    protected bool Carries(Vector3 at, float round)
    {
        if (boards == null)
        {
            boards = new List<Vector2[]>();
            foreach (var filter in office.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || !mesh.isReadable || filter.TryGetComponent<Collider>(out _) || !filter.TryGetComponent<Renderer>(out var drawn)) continue;
                if (drawn.bounds.size.x + drawn.bounds.size.z < 4f || drawn.bounds.min.y > floorY + 0.03f || drawn.bounds.max.y < floorY - 0.03f) continue;
                var points = mesh.vertices;
                for (int i = 0; i < points.Length; i++) points[i] = filter.transform.TransformPoint(points[i]);
                var corners = mesh.triangles;
                for (int i = 0; i < corners.Length; i += 3)
                {
                    Vector3 a = points[corners[i]], b = points[corners[i + 1]], c = points[corners[i + 2]], up = Vector3.Cross(b - a, c - a);
                    // Large, level, and facing up: a floor, and not one of its strips.
                    if (up.y < 0.6f || up.y < up.magnitude * 0.98f || Mathf.Abs(a.y - floorY) > 0.03f) continue;
                    boards.Add(new[] { new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z) });
                }
            }
        }
        bool Under(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, floorY + 0.3f, p.z), Vector3.down, 0.4f, ~0, QueryTriggerInteraction.Ignore)) return true;
            var q = new Vector2(p.x, p.z);
            foreach (var t in boards)
            {
                float Side(Vector2 a, Vector2 b) => (b.x - a.x) * (q.y - a.y) - (b.y - a.y) * (q.x - a.x);
                float u = Side(t[0], t[1]), v = Side(t[1], t[2]), w = Side(t[2], t[0]);
                if ((u >= 0f && v >= 0f && w >= 0f) || (u <= 0f && v <= 0f && w <= 0f)) return true;
            }
            return false;
        }
        return Under(at) && Under(at + Vector3.right * round) && Under(at + Vector3.left * round) && Under(at + Vector3.forward * round) && Under(at + Vector3.back * round);
    }

    /// <summary>How long a line over the floor is.</summary>
    protected static float Whole(IList<Vector3> line)
    {
        float sum = 0f;
        for (int i = 1; i < line.Count; i++) sum += Vector3.ProjectOnPlane(line[i] - line[i - 1], Vector3.up).magnitude;
        return sum;
    }

    /// <summary>A place on a line over the floor, so far along it, its corners rounded off.</summary>
    protected static Vector3 Along(Vector3[] line, float far)
    {
        Vector3 On(float s)
        {
            for (int i = 1; i < line.Length; i++)
            {
                Vector3 a = line[i - 1], b = line[i];
                a.y = b.y = 0f;
                float d = (b - a).magnitude;
                if (s <= d || i == line.Length - 1) return Vector3.Lerp(a, b, s / Mathf.Max(0.01f, d));
                s -= d;
            }
            return line[0];
        }
        var sum = Vector3.zero;
        for (int k = -2; k <= 2; k++) sum += On(Mathf.Max(0f, far + k * 0.14f));
        return sum / 5f;
    }
}
