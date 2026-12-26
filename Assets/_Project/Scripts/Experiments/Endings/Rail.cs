using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A smooth way over the floor through a few places (a centripetal Catmull-Rom spline), measured in metres along it.
/// EndingBeast lays its whole body on one, so that its hips go through a doorway where its head did.
/// </summary>
public sealed class Rail
{
    const float Grain = 0.02f;
    readonly List<Vector3> points = new List<Vector3>();

    /// <summary>How long it is. Past its ends it goes straight on.</summary>
    public float Length => (points.Count - 1) * Grain;

    public Rail(params Vector3[] knots)
    {
        var fine = new List<Vector3>();
        for (int i = 0; i < knots.Length - 1; i++)
        {
            Vector3 b = knots[i], c = knots[i + 1];
            Vector3 a = i > 0 ? knots[i - 1] : b + (b - c), d = i + 2 < knots.Length ? knots[i + 2] : c + (c - b);
            float ab = Mathf.Sqrt(Mathf.Max(1e-4f, (b - a).magnitude)), bc = Mathf.Sqrt(Mathf.Max(1e-4f, (c - b).magnitude)), cd = Mathf.Sqrt(Mathf.Max(1e-4f, (d - c).magnitude));
            // The way it leaves b and the way it comes to c, whatever the distances between the places are.
            var from = (c - b) + bc * ((b - a) / ab - (c - a) / (ab + bc));
            var to = (c - b) + bc * ((d - c) / cd - (d - b) / (bc + cd));
            for (int k = 0; k < 40; k++)
            {
                float t = k / 40f, t2 = t * t, t3 = t2 * t;
                fine.Add(b * (2f * t3 - 3f * t2 + 1f) + from * (t3 - 2f * t2 + t) + c * (3f * t2 - 2f * t3) + to * (t3 - t2));
            }
        }
        fine.Add(knots[knots.Length - 1]);
        Lay(fine);
    }

    Rail() { }

    /// <summary>The line through points that lie as close together as it bends.</summary>
    public static Rail Along(List<Vector3> path)
    {
        var rail = new Rail();
        rail.Lay(path);
        return rail;
    }

    /// <summary>The same line, with its points all as far apart.</summary>
    void Lay(List<Vector3> fine)
    {
        points.Add(fine[0]);
        float left = Grain;
        for (int i = 1; i < fine.Count; i++)
        {
            var from = fine[i - 1];
            float d = (fine[i] - from).magnitude;
            while (d >= left && d > 1e-6f)
            {
                from = Vector3.Lerp(from, fine[i], left / d);
                points.Add(from);
                d -= left;
                left = Grain;
            }
            left -= d;
        }
        if (points.Count < 2) points.Add(fine[fine.Count - 1]);
    }

    /// <summary>The place that many metres along it.</summary>
    public Vector3 At(float metres)
    {
        int last = points.Count - 1;
        float f = metres / Grain;
        if (f <= 0f) return points[0] + (points[1] - points[0]) * f;
        if (f >= last) return points[last] + (points[last] - points[last - 1]) * (f - last);
        int i = (int)f;
        return Vector3.Lerp(points[i], points[i + 1], f - i);
    }

    /// <summary>The way from one place on it to another, level.</summary>
    public Vector3 Way(float from, float to)
    {
        var d = At(to) - At(from);
        d.y = 0f;
        return d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
    }

    /// <summary>How far along it the nearest place to a point is.</summary>
    public float Nearest(Vector3 point)
    {
        int best = 0;
        for (int i = 1; i < points.Count; i++) if ((points[i] - point).sqrMagnitude < (points[best] - point).sqrMagnitude) best = i;
        return best * Grain;
    }
}
