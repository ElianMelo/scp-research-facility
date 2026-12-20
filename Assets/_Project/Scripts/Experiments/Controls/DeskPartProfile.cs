using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The shape of a desk part whose buttons or channels are all one mesh (a strip of presets, an
/// equalizer, a selector panel): where its raised columns are, and the level of the face they
/// stand on. The part's front is its local -Z. Its triangles are drawn into a depth map seen from
/// the front (cells across its width and up its height, each keeping the front-most surface), so
/// large flat triangles count as much as dense detail. Used to fit push zones to the real buttons
/// (ExperimentSceneBuilder) and to take unfitted ones off the part (ZoneMask).
/// </summary>
public sealed class DeskPartProfile
{
    const int Slices = 240, Bands = 64;
    static readonly Dictionary<Mesh, DeskPartProfile> cache = new Dictionary<Mesh, DeskPartProfile>();

    /// <summary>The raised columns' extents across the part (mesh x), left to right.</summary>
    public readonly List<Vector2> Columns = new List<Vector2>();
    /// <summary>The z of the face between the columns, and of the front-most geometry.</summary>
    public readonly float Face, Front;
    /// <summary>A texture coordinate on the face, to colour patches of it.</summary>
    public readonly Vector2 FaceUv;

    readonly float[] faceBands = new float[Bands];
    readonly float[,] depth;
    readonly float minX, width, minY, height;

    public static DeskPartProfile Of(Mesh mesh)
    {
        if (mesh == null || !mesh.isReadable) return null;
        if (!cache.TryGetValue(mesh, out var profile)) cache[mesh] = profile = new DeskPartProfile(mesh);
        return profile;
    }

    /// <summary>
    /// The face's z at a height on the part, measured band by band in the gaps between the columns,
    /// so it follows a face that leans or slopes back (a selector panel's front and top).
    /// </summary>
    public float FaceAt(float y)
    {
        float t = Mathf.Clamp((y - minY) / height * Bands - 0.5f, 0f, Bands - 1f);
        int i = Mathf.Min((int)t, Bands - 2);
        return Mathf.Lerp(faceBands[i], faceBands[i + 1], t - i);
    }

    /// <summary>
    /// The heights between which something stands proud of the face by more than sliver, across
    /// the given width: the longest run of such bands (a stray bevel elsewhere doesn't count);
    /// empty (x above y) when nothing does.
    /// </summary>
    public Vector2 RaisedSpan(float x0, float x1, float sliver)
    {
        int i0 = Mathf.Clamp(Mathf.CeilToInt((x0 - minX) / width * Slices - 0.5f), 0, Slices - 1);
        int i1 = Mathf.Clamp(Mathf.FloorToInt((x1 - minX) / width * Slices - 0.5f), 0, Slices - 1);
        var proud = new bool[Bands];
        for (int k = 0; k < Bands; k++)
            for (int i = i0; i <= i1 && !proud[k]; i++)
                proud[k] = depth[k, i] < faceBands[k] - sliver;

        // Runs of proud bands, bridging gaps of up to three bands (between a knob and its lamp).
        int bestStart = -1, bestEnd = -1, start = -1, last = -10;
        for (int k = 0; k <= Bands; k++)
        {
            bool up = k < Bands && proud[k];
            if (up)
            {
                if (start < 0 || k - last > 4) start = k;
                last = k;
                if (last - start > bestEnd - bestStart) { bestStart = start; bestEnd = last; }
            }
        }
        if (bestStart < 0) return new Vector2(float.MaxValue, float.MinValue);
        return new Vector2(minY + height * bestStart / Bands, minY + height * (bestEnd + 1) / Bands);
    }

    /// <summary>Band boundaries between two heights, for patches that follow the face.</summary>
    public IEnumerable<float> BandEdges(float from, float to)
    {
        yield return from;
        for (int k = 1; k < Bands; k++)
        {
            float y = minY + height * k / Bands;
            if (y > from && y < to) yield return y;
        }
        yield return to;
    }

    DeskPartProfile(Mesh mesh)
    {
        var b = mesh.bounds;
        minX = b.min.x;
        minY = b.min.y;
        height = Mathf.Max(1e-5f, b.size.y);
        width = Mathf.Max(1e-5f, b.size.x);
        var vertices = mesh.vertices;
        var triangles = mesh.triangles;

        // The depth map: the front-most surface at each cell's centre.
        depth = new float[Bands, Slices];
        for (int k = 0; k < Bands; k++) for (int i = 0; i < Slices; i++) depth[k, i] = float.MaxValue;
        float w = width, h = height, x0 = minX, y0 = minY;
        float CellX(int i) => x0 + w * (i + 0.5f) / Slices;
        float CellY(int k) => y0 + h * (k + 0.5f) / Bands;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 p0 = vertices[triangles[t]], p1 = vertices[triangles[t + 1]], p2 = vertices[triangles[t + 2]];
            float area = (p1.x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (p1.y - p0.y);
            if (Mathf.Abs(area) < 1e-12f) continue;
            int i0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) - b.min.x) / width * Slices - 0.5f));
            int i1 = Mathf.Min(Slices - 1, Mathf.FloorToInt((Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) - b.min.x) / width * Slices - 0.5f));
            int k0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)) - minY) / height * Bands - 0.5f));
            int k1 = Mathf.Min(Bands - 1, Mathf.FloorToInt((Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) - minY) / height * Bands - 0.5f));
            for (int k = k0; k <= k1; k++)
            {
                float y = CellY(k);
                for (int i = i0; i <= i1; i++)
                {
                    float x = CellX(i);
                    float w1 = ((x - p0.x) * (p2.y - p0.y) - (p2.x - p0.x) * (y - p0.y)) / area;
                    float w2 = ((p1.x - p0.x) * (y - p0.y) - (x - p0.x) * (p1.y - p0.y)) / area;
                    float w0 = 1f - w1 - w2;
                    if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                    float z = w0 * p0.z + w1 * p1.z + w2 * p2.z;
                    if (z < depth[k, i]) depth[k, i] = z;
                }
            }
        }

        // Each slice's front-most point, leaving out the top and bottom tenth (bevels and lips).
        var front = new float[Slices];
        for (int i = 0; i < Slices; i++)
        {
            front[i] = b.max.z;
            for (int k = Bands / 10; k < Bands - Bands / 10; k++) front[i] = Mathf.Min(front[i], depth[k, i]);
        }

        // Raised columns: runs of slices standing well in front of the rest.
        var sorted = front.OrderBy(z => z).ToArray();
        float lo = sorted[Slices / 20], hi = sorted[Slices * 19 / 20];
        float cut = lo + (hi - lo) * 0.4f;
        var raised = new bool[Slices];
        int start = -1;
        for (int i = 0; i <= Slices; i++)
        {
            bool up = i < Slices && front[i] < cut;
            if (up && start < 0) start = i;
            if (!up && start >= 0)
            {
                if (i - start >= 3)
                {
                    Columns.Add(new Vector2(b.min.x + width * start / Slices, b.min.x + width * i / Slices));
                    for (int k = start; k < i; k++) raised[k] = true;
                }
                start = -1;
            }
        }

        // The gaps between the first and last columns show the bare face.
        var gapSlices = new List<int>();
        int Slice(float x) => Mathf.Clamp((int)((x - b.min.x) / width * Slices), 0, Slices - 1);
        if (Columns.Count > 1)
            for (int i = Slice(Columns[0].y) + 1; i < Slice(Columns[Columns.Count - 1].x); i++)
                if (!raised[i]) gapSlices.Add(i);
        var levels = gapSlices.Select(i => front[i]).OrderBy(z => z).ToList();
        Face = levels.Count > 0 ? levels[levels.Count / 2] : hi;
        Front = lo;

        // The face band by band: the median of the gaps' surface at that height.
        var row = new List<float>();
        for (int k = 0; k < Bands; k++)
        {
            row.Clear();
            foreach (int i in gapSlices) if (depth[k, i] < float.MaxValue) row.Add(depth[k, i]);
            row.Sort();
            faceBands[k] = row.Count > 0 ? row[row.Count / 2] : float.NaN;
        }
        var measured = (float[])faceBands.Clone();
        for (int k = 0; k < Bands; k++)
        {
            if (!float.IsNaN(measured[k])) continue;
            faceBands[k] = Face;
            for (int d = 1; d < Bands; d++)
            {
                if (k - d >= 0 && !float.IsNaN(measured[k - d])) { faceBands[k] = measured[k - d]; break; }
                if (k + d < Bands && !float.IsNaN(measured[k + d])) { faceBands[k] = measured[k + d]; break; }
            }
        }

        // A point on the face for its colour: front-facing, at the face's level, in a gap.
        var normals = mesh.normals;
        var uvs = mesh.uv;
        float best = float.MaxValue;
        for (int i = 0; i < vertices.Length && uvs.Length == vertices.Length; i++)
        {
            var p = vertices[i];
            if (raised[Slice(p.x)] || (normals.Length == vertices.Length && normals[i].z > -0.8f)) continue;
            float d = Mathf.Abs(p.z - FaceAt(p.y)) + Mathf.Abs(p.y - b.center.y) * 0.1f;
            if (d < best) { best = d; FaceUv = uvs[i]; }
        }
    }
}
