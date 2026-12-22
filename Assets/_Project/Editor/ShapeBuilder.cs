using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Models one hard-surface part out of simple solids (rounded plates, turned shapes, profiles pulled
/// across the desk) and pieces taken from other models, gathered in one mesh with a submesh per
/// material. Texture coordinates are in metres, projected along each face's main axis, so any worn
/// surface tiles over any part at its real size. Used by ControlKit.
/// </summary>
internal sealed class ShapeBuilder
{
    sealed class Part
    {
        public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        /// <summary>The piece's own texture coordinates, when it keeps its own material.</summary>
        public List<Vector2> uv;
    }

    readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
    readonly List<Material> order = new List<Material>();

    /// <summary>Where the next solids go: they are given in this frame.</summary>
    public Matrix4x4 at = Matrix4x4.identity;

    public ShapeBuilder At(Vector3 position, Quaternion rotation, float scale = 1f)
    {
        at = Matrix4x4.TRS(position, rotation, Vector3.one * scale);
        return this;
    }

    public ShapeBuilder At(float x, float y, float z) => At(new Vector3(x, y, z), Quaternion.identity);

    Part Of(Material m, bool ownUv = false)
    {
        if (!parts.TryGetValue(m, out var p))
        {
            parts[m] = p = new Part { uv = ownUv ? new List<Vector2>() : null };
            order.Add(m);
        }
        return p;
    }

    // ---------------------------------------------------------------- triangles

    /// <summary>A triangle, turned to face the way its normals point.</summary>
    void Tri(Part p, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc)
    {
        a = at.MultiplyPoint3x4(a); b = at.MultiplyPoint3x4(b); c = at.MultiplyPoint3x4(c);
        na = at.MultiplyVector(na).normalized; nb = at.MultiplyVector(nb).normalized; nc = at.MultiplyVector(nc).normalized;
        var face = Vector3.Cross(b - a, c - a);
        if (face.sqrMagnitude < 1e-18f) return;
        if (Vector3.Dot(face, na + nb + nc) < 0f) { (b, c) = (c, b); (nb, nc) = (nc, nb); }
        p.v.Add(a); p.v.Add(b); p.v.Add(c);
        p.n.Add(na); p.n.Add(nb); p.n.Add(nc);
    }

    /// <summary>A flat four-sided face, its corners in order round it, facing along normal.</summary>
    public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        var p = Of(m);
        Tri(p, a, b, c, normal, normal, normal);
        Tri(p, a, c, d, normal, normal, normal);
    }

    // ---------------------------------------------------------------- solids

    /// <summary>
    /// Pulls an outline up through a profile: each profile point is (how far out of the outline, how
    /// high). Edges sharper than 40 degrees stay hard. A profile that begins or ends inside is closed.
    /// </summary>
    void Loft(Material m, List<(Vector2 at, Vector2 n)> outline, IList<Vector2> profile, bool closeBottom, bool closeTop)
    {
        var p = Of(m);
        int count = profile.Count - 1;
        var slope = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            var d = profile[i + 1] - profile[i];
            slope[i] = new Vector2(d.y, -d.x).normalized;
        }
        Vector2 Shade(int segment, int end)
        {
            int other = end == 0 ? segment - 1 : segment + 1;
            if (other < 0 || other >= count || slope[other] == Vector2.zero || Vector2.Dot(slope[segment], slope[other]) < 0.77f) return slope[segment];
            return (slope[segment] + slope[other]).normalized;
        }
        Vector3 Point(int k, Vector2 q) { var o = outline[k % outline.Count]; var xz = o.at + o.n * q.x; return new Vector3(xz.x, q.y, xz.y); }
        Vector3 Normal(int k, Vector2 s) { var o = outline[k % outline.Count]; return new Vector3(o.n.x * s.x, s.y, o.n.y * s.x); }
        for (int i = 0; i < count; i++)
        {
            if (slope[i] == Vector2.zero) continue;
            Vector2 s0 = Shade(i, 0), s1 = Shade(i, 1);
            for (int k = 0; k < outline.Count; k++)
            {
                Vector3 a = Point(k, profile[i]), b = Point(k + 1, profile[i]), c = Point(k + 1, profile[i + 1]), d = Point(k, profile[i + 1]);
                Tri(p, a, b, c, Normal(k, s0), Normal(k + 1, s0), Normal(k + 1, s1));
                Tri(p, a, c, d, Normal(k, s0), Normal(k + 1, s1), Normal(k, s1));
            }
        }
        void Close(Vector2 q, Vector3 way)
        {
            var middle = Vector3.zero;
            for (int k = 0; k < outline.Count; k++) middle += Point(k, q) / outline.Count;
            for (int k = 0; k < outline.Count; k++) Tri(p, middle, Point(k, q), Point(k + 1, q), way, way, way);
        }
        if (closeBottom) Close(profile[0], Vector3.down);
        if (closeTop) Close(profile[profile.Count - 1], Vector3.up);
    }

    static List<(Vector2, Vector2)> Round(int sides)
    {
        var o = new List<(Vector2, Vector2)>();
        for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2f / sides; o.Add((Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)))); }
        return o;
    }

    static List<(Vector2, Vector2)> RoundedRectangle(float width, float length, float corner, int steps = 6)
    {
        var o = new List<(Vector2, Vector2)>();
        corner = Mathf.Min(corner, Mathf.Min(width, length) * 0.499f);
        for (int q = 0; q < 4; q++)
        {
            var centre = new Vector2((q == 0 || q == 3 ? 1 : -1) * (width * 0.5f - corner), (q < 2 ? 1 : -1) * (length * 0.5f - corner));
            for (int i = 0; i <= steps; i++)
            {
                float a = (q + i / (float)steps) * Mathf.PI * 0.5f;
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                o.Add((centre + n * corner, n));
            }
        }
        return o;
    }

    /// <summary>A shape turned on a lathe about Y: points of (radius, height) from the bottom up.</summary>
    public void Turn(Material m, int sides, params Vector2[] profile) =>
        Loft(m, Round(sides), profile, profile[0].x > 1e-4f, profile[profile.Length - 1].x > 1e-4f);

    /// <summary>A turned shape open at both ends (a ring, a tube): the profile goes all the way round it.</summary>
    public void Ring(Material m, int sides, params Vector2[] profile) => Loft(m, Round(sides), profile.Append(profile[0]).ToArray(), false, false);

    /// <summary>
    /// A plate lying flat, its foot at y: rounded corners, and its upper edge rounded off by bevel.
    /// taper draws the top in, as a key's cap is; dish sinks the middle of the top a little.
    /// </summary>
    public void Plate(Material m, float width, float length, float thickness, float corner, float bevel, float taper = 0f, float y = 0f)
    {
        var profile = new List<Vector2> { new Vector2(0f, y) };
        const int steps = 4;
        for (int i = 0; i <= steps; i++)
        {
            float a = i / (float)steps * Mathf.PI * 0.5f;
            profile.Add(new Vector2(-taper - bevel * (1f - Mathf.Cos(a)), y + thickness - bevel * (1f - Mathf.Sin(a))));
        }
        Loft(m, RoundedRectangle(width, length, Mathf.Max(corner, bevel + taper + 0.0002f)), profile, true, true);
    }

    /// <summary>A rectangular frame lying flat round an opening.</summary>
    public void Frame(Material m, float width, float length, float thickness, float corner, float rim, float bevel, float y = 0f)
    {
        Loft(m, RoundedRectangle(width, length, corner), new[]
        {
            new Vector2(0f, y), new Vector2(0f, y + thickness - bevel), new Vector2(-bevel, y + thickness),
            new Vector2(-rim + bevel * 0.5f, y + thickness), new Vector2(-rim, y + thickness - bevel * 0.5f), new Vector2(-rim, y),
        }, false, false);
    }

    /// <summary>A round-headed bar from one point to another.</summary>
    public void Rod(Material m, Vector3 from, Vector3 to, float radius, int sides = 12, bool rounded = true)
    {
        var keep = at;
        at = at * Matrix4x4.TRS(from, Quaternion.FromToRotation(Vector3.up, to - from), Vector3.one);
        float length = Vector3.Distance(from, to), r = rounded ? radius * 0.35f : 0f;
        if (rounded) Turn(m, sides, new Vector2(radius - r, 0f), new Vector2(radius, r), new Vector2(radius, length - r), new Vector2(radius - r, length));
        else Turn(m, sides, new Vector2(radius, 0f), new Vector2(radius, length));
        at = keep;
    }

    /// <summary>A bar bent round a circle in the XZ plane.</summary>
    public void Hoop(Material m, float radius, float thickness, float y, int sides = 40)
    {
        const int around = 10;
        var profile = new Vector2[around];
        for (int i = 0; i < around; i++) { float a = i * Mathf.PI * 2f / around; profile[i] = new Vector2(radius + Mathf.Cos(a) * thickness, y + Mathf.Sin(a) * thickness); }
        Ring(m, sides, profile);
    }

    /// <summary>A block, its edges cut off by bevel in another material (bare metal where the paint has gone), or square.</summary>
    public void Block(Material m, Vector3 centre, Vector3 size, float bevel = 0f, Material edge = null)
    {
        var h = size * 0.5f;
        var e = edge != null ? edge : m;
        for (int axis = 0; axis < 3; axis++)
        {
            int u = (axis + 1) % 3, w = (axis + 2) % 3;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 Corner(int su, int sw) { var q = Vector3.zero; q[axis] = s * h[axis]; q[u] = su * (h[u] - bevel); q[w] = sw * (h[w] - bevel); return centre + q; }
                var n = Vector3.zero; n[axis] = s;
                Quad(m, Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), n);
                if (bevel <= 0f) continue;
                // The bevel between this face and the next axis' face, on both its sides.
                for (int t = -1; t <= 1; t += 2)
                {
                    Vector3 Edge(bool here, int sw) { var q = Vector3.zero; q[axis] = s * (h[axis] - (here ? 0f : bevel)); q[u] = t * (h[u] - (here ? bevel : 0f)); q[w] = sw * (h[w] - bevel); return centre + q; }
                    var en = Vector3.zero; en[axis] = s; en[u] = t;
                    Quad(e, Edge(true, -1), Edge(true, 1), Edge(false, 1), Edge(false, -1), en.normalized);
                }
            }
        }
        if (bevel <= 0f) return;
        for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
        {
            var n = new Vector3(x, y, z).normalized;
            Vector3 P(float bx, float by, float bz) => centre + new Vector3(x * (h.x - bx), y * (h.y - by), z * (h.z - bz));
            Tri(Of(e), P(0f, bevel, bevel), P(bevel, 0f, bevel), P(bevel, bevel, 0f), n, n, n);
        }
    }

    /// <summary>A line of (z, y) points pulled across x: the skin of a console. It faces to the left of the line's direction.</summary>
    public void Sheet(Material m, float x0, float x1, params Vector2[] line)
    {
        var p = Of(m);
        int count = line.Length - 1;
        var slope = new Vector2[count];
        for (int i = 0; i < count; i++) { var d = (line[i + 1] - line[i]).normalized; slope[i] = new Vector2(-d.y, d.x); }
        for (int i = 0; i < count; i++)
        {
            Vector2 a = slope[i], b = slope[i];
            if (i > 0 && Vector2.Dot(slope[i - 1], a) > 0.77f) a = (a + slope[i - 1]).normalized;
            if (i < count - 1 && Vector2.Dot(slope[i + 1], b) > 0.77f) b = (b + slope[i + 1]).normalized;
            Vector3 V(float x, Vector2 q) => new Vector3(x, q.y, q.x);
            Vector3 na = V(0f, a), nb = V(0f, b);
            Vector3 p0 = V(x0, line[i]), p1 = V(x1, line[i]), p2 = V(x1, line[i + 1]), p3 = V(x0, line[i + 1]);
            Tri(p, p0, p1, p2, na, na, nb);
            Tri(p, p0, p2, p3, na, nb, nb);
        }
    }

    /// <summary>
    /// A panel standing across x with the outline (z, y) given anticlockwise, seen from +X with +Z to
    /// the right: two faces, and an edge cut back by bevel in its own material.
    /// </summary>
    public void Cheek(Material m, Material edge, float x0, float x1, float bevel, params Vector2[] outline)
    {
        int n = outline.Length;
        var inner = new Vector2[n];
        var outward = new Vector2[n];
        for (int i = 0; i < n; i++) { var d = (outline[(i + 1) % n] - outline[i]).normalized; outward[i] = new Vector2(d.y, -d.x); }
        for (int i = 0; i < n; i++)
        {
            Vector2 a = outward[(i + n - 1) % n], b = outward[i], mid = (a + b).normalized;
            inner[i] = outline[i] - mid * (bevel / Mathf.Max(0.35f, Vector2.Dot(mid, b)));
        }
        Vector3 V(float x, Vector2 q) => new Vector3(x, q.y, q.x);
        var faces = Ears(inner);
        for (int t = 0; t < faces.Count; t += 3)
        {
            Tri(Of(m), V(x0, inner[faces[t]]), V(x0, inner[faces[t + 1]]), V(x0, inner[faces[t + 2]]), Vector3.left, Vector3.left, Vector3.left);
            Tri(Of(m), V(x1, inner[faces[t]]), V(x1, inner[faces[t + 1]]), V(x1, inner[faces[t + 2]]), Vector3.right, Vector3.right, Vector3.right);
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            var o = V(0f, outward[i]);
            Quad(m, V(x0 + bevel, outline[i]), V(x0 + bevel, outline[j]), V(x1 - bevel, outline[j]), V(x1 - bevel, outline[i]), o);
            Quad(edge, V(x0, inner[i]), V(x0, inner[j]), V(x0 + bevel, outline[j]), V(x0 + bevel, outline[i]), (o + Vector3.left).normalized);
            Quad(edge, V(x1, inner[i]), V(x1, inner[j]), V(x1 - bevel, outline[j]), V(x1 - bevel, outline[i]), (o + Vector3.right).normalized);
        }
    }

    /// <summary>Triangles of a simple anticlockwise polygon, cut off ear by ear.</summary>
    static List<int> Ears(Vector2[] q)
    {
        var left = Enumerable.Range(0, q.Length).ToList();
        var tri = new List<int>();
        float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        for (int guard = 0; left.Count > 3 && guard < 1000; guard++)
        {
            bool cut = false;
            for (int i = 0; i < left.Count && !cut; i++)
            {
                int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                if (Cross(q[a], q[b], q[c]) <= 1e-9f) continue;
                if (left.Any(k => k != a && k != b && k != c && Cross(q[a], q[b], q[k]) >= 0f && Cross(q[b], q[c], q[k]) >= 0f && Cross(q[c], q[a], q[k]) >= 0f)) continue;
                tri.AddRange(new[] { a, b, c });
                left.RemoveAt(i);
                cut = true;
            }
            if (!cut) break;
        }
        tri.AddRange(left.Take(3));
        return tri;
    }

    /// <summary>A small screw head standing on y, its slot turned any way.</summary>
    public void Screw(Material head, Material slot, float x, float y, float z, float radius, float turn)
    {
        var keep = at;
        at = at * Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, turn, 0f), Vector3.one);
        float t = radius * 0.45f;
        Turn(head, 16, new Vector2(radius, 0f), new Vector2(radius * 0.96f, t * 0.55f), new Vector2(radius * 0.72f, t));
        Plate(slot, radius * 1.35f, radius * 0.24f, 0.0002f, radius * 0.05f, 0.00005f, 0f, t);
        at = keep;
    }

    // ---------------------------------------------------------------- pieces of other models

    /// <summary>A loose piece of a model's mesh, the prefab standing as it was saved, set square.</summary>
    internal sealed class Piece
    {
        public string node;
        public int triangles;
        public Bounds bounds;
        public Color colour;
        public Material material;
        internal readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        internal readonly List<Vector2> uv = new List<Vector2>();
    }

    /// <summary>
    /// The loose pieces of the named nodes of a prefab, each with the average colour its texture gives
    /// it: what a pack models as one object is often several parts that need materials of their own.
    /// </summary>
    internal static List<Piece> Pieces(string prefabPath, params string[] nodes)
    {
        var found = new List<Piece>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) return found;
        // Some packs save their models a degree or two off square.
        var tilt = prefab.transform.eulerAngles / 5f;
        var stand = Matrix4x4.Rotate(Quaternion.Euler(Mathf.Round(tilt.x) * 5f, Mathf.Round(tilt.y) * 5f, Mathf.Round(tilt.z) * 5f)) * Matrix4x4.Scale(prefab.transform.localScale) * prefab.transform.worldToLocalMatrix;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true).Where(f => nodes.Contains(f.name) && f.sharedMesh != null).OrderBy(f => System.Array.IndexOf(nodes, f.name)))
        {
            var mesh = filter.sharedMesh;
            var world = stand * filter.transform.localToWorldMatrix;
            var turn = world.inverse.transpose;
            bool mirrored = world.determinant < 0f;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var uv = mesh.uv;
            if (uv.Length != v.Length) uv = new Vector2[v.Length];
            var materials = filter.GetComponent<Renderer>().sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tri = mesh.GetTriangles(s);
                var material = materials[Mathf.Min(s, materials.Length - 1)];
                var texture = material != null && material.HasProperty("_BaseMap") ? Readable(material.GetTexture("_BaseMap")) : null;
                foreach (var island in Islands(v, tri))
                {
                    var piece = new Piece { node = filter.name, triangles = island.Count / 3, material = material, colour = Color.clear };
                    for (int i = 0; i < island.Count; i += 3)
                    {
                        int a = island[i], b = island[mirrored ? i + 2 : i + 1], c = island[mirrored ? i + 1 : i + 2];
                        foreach (int k in new[] { a, b, c })
                        {
                            piece.v.Add(world.MultiplyPoint3x4(v[k]));
                            piece.n.Add(turn.MultiplyVector(n[k]).normalized);
                            piece.uv.Add(uv[k]);
                        }
                        var q = (uv[a] + uv[b] + uv[c]) / 3f;
                        if (texture != null) piece.colour += texture.GetPixelBilinear(q.x, q.y) / piece.triangles;
                    }
                    piece.bounds = new Bounds(piece.v[0], Vector3.zero);
                    foreach (var q in piece.v) piece.bounds.Encapsulate(q);
                    found.Add(piece);
                }
            }
        }
        return found;
    }

    static readonly Dictionary<Texture, Texture2D> readable = new Dictionary<Texture, Texture2D>();

    static Texture2D Readable(Texture source)
    {
        if (source == null) return null;
        if (readable.TryGetValue(source, out var copy) && copy != null) return copy;
        var rt = RenderTexture.GetTemporary(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        var active = RenderTexture.active;
        RenderTexture.active = rt;
        copy = new Texture2D(512, 512) { hideFlags = HideFlags.HideAndDontSave };
        copy.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
        copy.Apply();
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(rt);
        return readable[source] = copy;
    }

    /// <summary>The mesh's triangles, split where nothing joins them (vertices in the same place count as joined), largest first.</summary>
    static IEnumerable<List<int>> Islands(Vector3[] v, int[] tri)
    {
        var same = new Dictionary<Vector3Int, int>();
        var root = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3Int.RoundToInt(v[i] * 1e5f);
            if (same.TryGetValue(key, out int first)) root[i] = first; else { same[key] = i; root[i] = i; }
        }
        int Find(int a) { while (root[a] != a) a = root[a] = root[root[a]]; return a; }
        for (int t = 0; t < tri.Length; t += 3) { root[Find(tri[t + 1])] = Find(tri[t]); root[Find(tri[t + 2])] = Find(tri[t]); }
        var groups = new Dictionary<int, List<int>>();
        for (int t = 0; t < tri.Length; t += 3)
        {
            int k = Find(tri[t]);
            if (!groups.TryGetValue(k, out var list)) groups[k] = list = new List<int>();
            list.Add(tri[t]); list.Add(tri[t + 1]); list.Add(tri[t + 2]);
        }
        return groups.Values.OrderByDescending(g => g.Count);
    }

    /// <summary>Adds a piece in a new material, with fresh texture coordinates; or in its own, with its own.</summary>
    public void Add(Piece piece, Material m = null)
    {
        var p = Of(m != null ? m : piece.material, m == null);
        for (int i = 0; i < piece.v.Count; i += 3)
        {
            int before = p.v.Count;
            Tri(p, piece.v[i], piece.v[i + 1], piece.v[i + 2], piece.n[i], piece.n[i + 1], piece.n[i + 2]);
            if (p.uv == null || p.v.Count == before) continue;
            // Tri may have turned the triangle round: find each corner's coordinate by its place.
            for (int k = 0; k < 3; k++)
                for (int j = 0; j < 3; j++)
                    if ((at.MultiplyPoint3x4(piece.v[i + j]) - p.v[before + k]).sqrMagnitude < 1e-14f) { p.uv.Add(piece.uv[i + j]); break; }
        }
    }

    // ---------------------------------------------------------------- the mesh

    public Mesh ToMesh(string name, out Material[] materials)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var index = new Dictionary<(Vector3Int, Vector3Int, Vector2Int), int>();
        var groups = new List<List<int>>();
        foreach (var m in order)
        {
            var part = parts[m];
            var tri = new List<int>();
            index.Clear();
            for (int i = 0; i < part.v.Count; i += 3)
            {
                var face = Vector3.Cross(part.v[i + 1] - part.v[i], part.v[i + 2] - part.v[i]);
                Vector3 f = new Vector3(Mathf.Abs(face.x), Mathf.Abs(face.y), Mathf.Abs(face.z));
                for (int k = 0; k < 3; k++)
                {
                    Vector3 v = part.v[i + k], n = part.n[i + k];
                    var uv = part.uv != null ? part.uv[i + k] : f.y >= f.x && f.y >= f.z ? new Vector2(v.x, v.z) : f.x >= f.z ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y);
                    var key = (Vector3Int.RoundToInt(v * 2e5f), Vector3Int.RoundToInt(n * 500f), Vector2Int.RoundToInt(uv * 1e5f));
                    if (!index.TryGetValue(key, out int at))
                    {
                        index[key] = at = vertices.Count;
                        vertices.Add(v); normals.Add(n); uvs.Add(uv);
                    }
                    tri.Add(at);
                }
            }
            groups.Add(tri);
        }
        var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = groups.Count };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        for (int i = 0; i < groups.Count; i++) mesh.SetTriangles(groups[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        MeshUtility.Optimize(mesh);
        materials = order.ToArray();
        return mesh;
    }
}
