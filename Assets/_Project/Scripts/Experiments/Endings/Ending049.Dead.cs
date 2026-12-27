using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-049's other patients (SCP-049-2) in its ending, and the ways that they and the operator go: round what stands in the
/// halls, never through it.
/// </summary>
public sealed partial class Ending049
{
    sealed class Dead
    {
        public CuredBody body;
        public Vector3 at, forward;
        public bool walks;
        DeadLimbs arms;
        /// <summary>His hands, where the scene puts them out.</summary>
        public DeadLimbs Arms => arms != null ? arms : arms = DeadLimbs.On(body);
    }

    readonly List<Dead> dead = new List<Dead>();

    /// <summary>One of its patients, or null without the packs: then they are only heard.</summary>
    Dead Patient(int who, Vector3 at, Vector3 forward, int layer = 0)
    {
        var body = CuredVisit.Current != null ? CuredVisit.Current.Another(who, stage, Everything, layer, 1) : null;
        if (body == null) return null;
        var one = new Dead { body = body };
        dead.Add(one);
        body.Visible = true;
        Put(one, at, forward);
        body.Stand();
        return one;
    }

    static void Put(Dead one, Vector3 at, Vector3 forward)
    {
        one.at = at;
        one.forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        one.body.transform.SetPositionAndRotation(at, Quaternion.LookRotation(one.forward));
    }

    /// <summary>A step of his way to a place. True once he is there.</summary>
    bool Drags(Dead one, Vector3 to, float speed)
    {
        if (one == null) return true;
        var d = Vector3.ProjectOnPlane(to - one.at, Vector3.up);
        if (d.magnitude < 0.05f)
        {
            if (one.walks) { one.walks = false; one.body.Stand(); }
            return true;
        }
        if (!one.walks) { one.walks = true; one.body.Walk(speed / Mathf.Max(0.1f, one.body.Stride)); }
        var turned = Vector3.RotateTowards(one.forward, d.normalized, 100f * Mathf.Deg2Rad * Time.deltaTime, 0f);
        Put(one, one.at + d.normalized * Mathf.Min(d.magnitude, speed * Mathf.Clamp01(0.25f + Vector3.Dot(turned, d.normalized)) * Time.deltaTime), turned);
        return false;
    }

    /// <summary>They look on: whoever stands turns round to them, slowly.</summary>
    void Mourners()
    {
        foreach (var one in dead)
        {
            if (!one.body.Visible) continue;
            one.body.Look(eye, 0.8f);
            if (!one.walks) Put(one, one.at, Vector3.RotateTowards(one.forward, Vector3.ProjectOnPlane(eye - one.at, Vector3.up).normalized, 55f * Mathf.Deg2Rad * Time.deltaTime, 0f));
        }
    }

    static AudioClip Moan(int n) => SoundBank.Take("CuredMoan", n) ?? EndingAudio.Breath(false, 2);

    /// <summary>
    /// A place to stand by the door, out of the way that leads through it, where there is floor and nothing before it: about
    /// so far into the room and so far aside. And which way aside that is; rather the one that is further from the desk.
    /// </summary>
    (Vector3 place, Vector3 across) Beside(float inside, float aside)
    {
        var across = Vector3.Cross(Vector3.up, way.inward);
        if (Vector3.Dot(across, ahead) > 0f) across = -across;
        var through = Vector3.ProjectOnPlane(seat - way.frame, Vector3.up).normalized;
        var best = (way.In(inside) + across * aside, across);
        float least = float.MaxValue;
        foreach (float side in new[] { 1f, -1f })
            foreach (float further in new[] { 0f, 0.25f, 0.5f, 0.75f })
                foreach (float wider in new[] { 0f, 0.2f, 0.4f, 0.6f })
                {
                    var wanted = way.In(inside + further) + across * side * (aside + wider);
                    var at = Floor(wanted, 0.5f);
                    float clear = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(at - way.frame, Vector3.up), through).magnitude;
                    float cost = (at - wanted).magnitude * 2f + further + wider * 0.8f + (side < 0f ? 0.3f : 0f) + Mathf.Max(0f, 0.68f - clear) * 8f;
                    var seen = at + Vector3.up * 0.9f - seat;
                    if (Cast(seat, seen.normalized, seen.magnitude - 0.35f, out _)) cost += 1.2f;
                    if (cost < least) (least, best) = (cost, (at, across * side));
                }
        return best;
    }

    // ---------------------------------------------------------------- the way down a hall

    const float Wide = 0.36f;

    static bool Bare(Vector3 at, float wide) => !Physics.CheckCapsule(at + Vector3.up * (wide + 0.08f), at + Vector3.up * (1.78f - wide), wide, ~0, QueryTriggerInteraction.Ignore);

    /// <summary>
    /// A way along a hall that keeps clear of everything that stands in it or hangs on its walls, as far as there is one: points
    /// on the floor, a step apart. The straightest there is.
    /// </summary>
    static Vector3[] Lane(Vector3 from, Vector3 along, float most)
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
    Vector3[] Onward(Way out_, float most)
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

    /// <summary>How long a line over the floor is.</summary>
    static float Whole(IList<Vector3> line)
    {
        float sum = 0f;
        for (int i = 1; i < line.Count; i++) sum += Vector3.ProjectOnPlane(line[i] - line[i - 1], Vector3.up).magnitude;
        return sum;
    }

    /// <summary>A place on a line over the floor, so far along it, its corners rounded off.</summary>
    static Vector3 Along(Vector3[] line, float far)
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
