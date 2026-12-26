using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// What SCP-049's robe and shawl are cut from: the cloth's points with how each hangs on the body, the threads between
/// them, the shapes of the body that they lie on, and how the drawn mesh is laid over the points. It is worked out once
/// from the model as it was bound (its meshes Cloak and Body, from bake_subjects.py) and shared by every SubjectCloak.
///
/// The shawl is woven twice as fine as it was modelled, since it is what lies over the arms. The robe is simulated as it
/// was modelled and only drawn finer. Both are drawn with a lining and a hem, so that the inside of the hood is cloth too.
/// </summary>
public sealed class ClothPattern : IDisposable
{
    public const string ClothName = "Cloak", SkinName = "Body";

    /// <summary>What a point is part of. It decides which shapes of the body it can meet.</summary>
    [Flags] public enum Part { Skirt = 1, Hood = 2, Shawl = 4 }

    /// <summary>A shape of the body: a cone with round ends between two points of it, wider than it is deep where it is a trunk.</summary>
    public struct Limb
    {
        public string name;
        public int boneA, boneB;         // the bones that carry its ends
        public float3 a, b, side;        // as it was bound
        public float ra, rb;             // how thick it is, from front to back
        public float flat;               // its depth as a part of its width: 1 is round
        public float grip;               // how well cloth holds on to it
        public Part meets;
    }

    /// <summary>A thread: two points and how far apart they are.</summary>
    public struct Thread { public int a, b; public float length; }

    // ---------------------------------------------------------------- the points: those that are simulated first

    public int Simulated, Points;
    public NativeArray<float3> Rest, RestNormal;
    public NativeArray<int4> Bones;
    public NativeArray<float4> Weights;
    /// <summary>How far a point may be from where the body alone would carry it (metres). 0: it is sewn there.</summary>
    public NativeArray<float> Reach;
    /// <summary>How fast a point goes back to that place by itself (a second): the hood keeps its shape.</summary>
    public NativeArray<float> Memory;
    public NativeArray<int> Parts;
    /// <summary>For the points that are only drawn: the two that each lies between.</summary>
    public NativeArray<int2> Between;

    /// <summary>The points of the robe that the shawl lies on: over the shoulders, the blades and the sleeves.</summary>
    public NativeArray<int> Under;

    public NativeArray<Thread> Threads, Folds, Tethers;
    /// <summary>The triangles of the robe as it is simulated (for its normals), and of all of it as it is drawn.</summary>
    public NativeArray<int3> Coarse, Fine;

    // ---------------------------------------------------------------- the drawn mesh

    /// <summary>For each corner of the drawn mesh: its point, another point beside it, and its tangent against the way to that one.</summary>
    public NativeArray<int> CornerPoint, CornerBeside;
    public NativeArray<float3> CornerTangent;
    public int Corners;
    Vector2[] uv;
    int[] outside, inside;

    public Limb[] Limbs { get; private set; }
    /// <summary>Along the middle of its beak, from where it leaves the mask to its tip, as the model was bound.</summary>
    public float3[] Beak { get; private set; }
    public string[] BoneNames { get; private set; }
    public Matrix4x4[] BindPoses { get; private set; }
    public Mesh Source { get; private set; }
    /// <summary>The body as it was modelled, and as it is under this cloth: drawn in a little where the shawl lies close on it, or it comes through between two threads.</summary>
    public Mesh Body { get; private set; }
    public Mesh Tucked { get; private set; }

    static readonly Dictionary<Mesh, ClothPattern> cut = new Dictionary<Mesh, ClothPattern>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Begin()
    {
        Application.quitting -= Clean;
        Application.quitting += Clean;
        Clean();
    }

    static void Clean()
    {
        foreach (var p in cut.Values.Distinct().ToArray()) p.Dispose();
        cut.Clear();
    }

    /// <summary>The pattern of a model's cloth, or null if it wears none. A copy of one that is already simulated is known by its mesh.</summary>
    public static ClothPattern Of(SkinnedMeshRenderer cloth, SkinnedMeshRenderer skin)
    {
        if (cloth == null || cloth.sharedMesh == null) return null;
        if (cut.TryGetValue(cloth.sharedMesh, out var known) && known.Rest.IsCreated) return known;
        if (skin == null || !cloth.sharedMesh.isReadable || !skin.sharedMesh.isReadable || cloth.bones.Length == 0) return null;
        return cut[cloth.sharedMesh] = new ClothPattern(cloth, skin);
    }

    /// <summary>From now on this mesh is known as made from the pattern.</summary>
    public void Knows(Mesh made) => cut[made] = this;
    public static void Forget(Mesh made) => cut.Remove(made);

    public void Dispose()
    {
        if (!Rest.IsCreated) return;
        if (Tucked != null) UnityEngine.Object.DestroyImmediate(Tucked);
        Rest.Dispose(); RestNormal.Dispose(); Bones.Dispose(); Weights.Dispose(); Reach.Dispose(); Memory.Dispose(); Parts.Dispose(); Between.Dispose();
        Under.Dispose(); Threads.Dispose(); Folds.Dispose(); Tethers.Dispose(); Coarse.Dispose(); Fine.Dispose();
        CornerPoint.Dispose(); CornerBeside.Dispose(); CornerTangent.Dispose();
    }

    // ---------------------------------------------------------------- cutting it

    sealed class Weave
    {
        public readonly List<float3> at = new List<float3>();
        public readonly List<(int4 bones, float4 weights)> hung = new List<(int4, float4)>();
        public readonly List<int> piece = new List<int>();
        public readonly List<int2> between = new List<int2>();
        // The corners of the drawn mesh, split where its texture is.
        public readonly List<int> corner = new List<int>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public List<int3> triangles = new List<int3>();     // of corners

        public int3 PointsOf(int3 t) => new int3(corner[t.x], corner[t.y], corner[t.z]);
    }

    ClothPattern(SkinnedMeshRenderer cloth, SkinnedMeshRenderer skin)
    {
        var mesh = Source = cloth.sharedMesh;
        BoneNames = cloth.bones.Select(b => b.name).ToArray();
        // The importer leaves the meshes lying down in a turned object. Everything here is upright, feet on the floor.
        var stands = Stands(cloth);
        BindPoses = mesh.bindposes.Select(b => b * stands.inverse).ToArray();

        // The points: corners that lie in one place are one.
        var weave = new Weave();
        var vertices = mesh.vertices.Select(stands.MultiplyPoint3x4).ToArray();
        var hung = mesh.boneWeights;
        var there = new Dictionary<Vector3Int, int>();
        foreach (var v in vertices)
        {
            int i = weave.corner.Count;
            var key = Vector3Int.RoundToInt(v * 20000f);
            if (!there.TryGetValue(key, out int point))
            {
                there[key] = point = weave.at.Count;
                weave.at.Add(v);
                var w = hung[i];
                weave.hung.Add((new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3), new float4(w.weight0, w.weight1, w.weight2, w.weight3)));
                weave.between.Add(new int2(-1, -1));
            }
            weave.corner.Add(point);
        }
        weave.uv.AddRange(mesh.uv);
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            var t = new int3(triangles[i], triangles[i + 1], triangles[i + 2]);
            var p = weave.PointsOf(t);
            if (p.x != p.y && p.y != p.z && p.z != p.x) weave.triangles.Add(t);
        }

        // Its loose pieces: the shawl is the one that hangs on the shawl's bones.
        var leader = Enumerable.Range(0, weave.at.Count).ToArray();
        int Lead(int i) { while (leader[i] != i) i = leader[i] = leader[leader[i]]; return i; }
        foreach (var t in weave.triangles) { var p = weave.PointsOf(t); leader[Lead(p.x)] = Lead(p.y); leader[Lead(p.y)] = Lead(p.z); }
        var shawlish = new Dictionary<int, float>();
        for (int i = 0; i < weave.at.Count; i++)
            for (int k = 0; k < 4; k++)
                if (BoneNames[weave.hung[i].bones[k]].StartsWith("Shawl")) shawlish[Lead(i)] = (shawlish.TryGetValue(Lead(i), out var s) ? s : 0f) + weave.hung[i].weights[k];
        int shawl = shawlish.OrderByDescending(p => p.Value).First().Key;
        for (int i = 0; i < weave.at.Count; i++) weave.piece.Add(Lead(i) == shawl ? 1 : 0);

        var coarse = weave.triangles.ToList();
        int modelled = weave.at.Count;
        Refine(weave);

        // Those that are simulated come first: all that was modelled, and what is new in the shawl.
        var order = Enumerable.Range(0, weave.at.Count).OrderBy(i => i < modelled ? 0 : weave.piece[i] == 1 ? 1 : 2).ToArray();
        var place = new int[order.Length];
        for (int i = 0; i < order.Length; i++) place[order[i]] = i;
        Points = order.Length;
        Simulated = order.Count(i => i < modelled || weave.piece[i] == 1);
        float3[] at = order.Select(i => weave.at[i]).ToArray();
        var hang = order.Select(i => weave.hung[i]).ToArray();
        var pieces = order.Select(i => weave.piece[i]).ToArray();
        Rest = Native(at);
        Bones = Native(hang.Select(h => h.bones).ToArray());
        Weights = Native(hang.Select(h => h.weights).ToArray());
        Between = Native(order.Skip(Simulated).Select(i => new int2(place[weave.between[i].x], place[weave.between[i].y])).ToArray());
        int3 Placed(int3 t) { var p = weave.PointsOf(t); return new int3(place[p.x], place[p.y], place[p.z]); }
        var fine = weave.triangles.Select(Placed).ToArray();
        var robe = coarse.Where(t => weave.piece[weave.corner[t.x]] == 0).Select(Placed).ToArray();
        var simulated = robe.Concat(fine.Where(t => pieces[t.x] == 1)).ToArray();
        Fine = Native(fine);
        Coarse = Native(simulated);
        var normals = Normals(at, fine);
        RestNormal = Native(normals);

        Sew(at, pieces, simulated);
        Measure(cloth, skin, at, pieces);
        Tuck(skin, at, normals, pieces);
        Draw(weave, place, at, normals, fine);
    }

    /// <summary>From a mesh of the model to the model.</summary>
    static Matrix4x4 Stands(SkinnedMeshRenderer r) => Matrix4x4.TRS(r.transform.localPosition, r.transform.localRotation, r.transform.localScale);

    static NativeArray<T> Native<T>(T[] of) where T : struct => new NativeArray<T>(of, Allocator.Persistent);

    static float3[] Normals(float3[] at, IEnumerable<int3> triangles)
    {
        var n = new float3[at.Length];
        foreach (var t in triangles)
        {
            var c = math.cross(at[t.y] - at[t.x], at[t.z] - at[t.x]);
            n[t.x] += c; n[t.y] += c; n[t.z] += c;
        }
        for (int i = 0; i < n.Length; i++) n[i] = math.normalizesafe(n[i], new float3(0f, 1f, 0f));
        return n;
    }

    /// <summary>Half way along an edge, on the round of the surface and not on the straight line (Phong tessellation).</summary>
    public static float3 Midway(float3 a, float3 b, float3 na, float3 nb)
    {
        var m = (a + b) * 0.5f;
        return m - (na * math.dot(m - a, na) + nb * math.dot(m - b, nb)) * 0.5f * 0.75f;
    }

    /// <summary>Every triangle becomes four.</summary>
    static void Refine(Weave w)
    {
        var normals = Normals(w.at.ToArray(), w.triangles.Select(w.PointsOf));
        var points = new Dictionary<(int, int), int>();
        var corners = new Dictionary<(int, int), int>();
        int Middle(int u, int v)
        {
            var key = u < v ? (u, v) : (v, u);
            if (corners.TryGetValue(key, out int c)) return c;
            int p = w.corner[u], q = w.corner[v];
            var pair = p < q ? (p, q) : (q, p);
            if (!points.TryGetValue(pair, out int m))
            {
                points[pair] = m = w.at.Count;
                w.at.Add(Midway(w.at[p], w.at[q], normals[p], normals[q]));
                w.hung.Add(Shared(w.hung[p], w.hung[q]));
                w.piece.Add(w.piece[p]);
                w.between.Add(new int2(p, q));
            }
            corners[key] = c = w.corner.Count;
            w.corner.Add(m);
            w.uv.Add((w.uv[u] + w.uv[v]) * 0.5f);
            return c;
        }
        var finer = new List<int3>(w.triangles.Count * 4);
        foreach (var t in w.triangles)
        {
            int x = Middle(t.x, t.y), y = Middle(t.y, t.z), z = Middle(t.z, t.x);
            finer.Add(new int3(t.x, x, z)); finer.Add(new int3(x, t.y, y)); finer.Add(new int3(z, y, t.z)); finer.Add(new int3(x, y, z));
        }
        w.triangles = finer;
    }

    static (int4, float4) Shared((int4 bones, float4 weights) a, (int4 bones, float4 weights) b)
    {
        var sum = new Dictionary<int, float>();
        for (int k = 0; k < 4; k++)
        {
            sum[a.bones[k]] = (sum.TryGetValue(a.bones[k], out var x) ? x : 0f) + a.weights[k] * 0.5f;
            sum[b.bones[k]] = (sum.TryGetValue(b.bones[k], out var y) ? y : 0f) + b.weights[k] * 0.5f;
        }
        var best = sum.OrderByDescending(p => p.Value).Take(4).ToArray();
        var (bones, weights) = (new int4(best[0].Key), new float4(0f));
        for (int k = 0; k < best.Length; k++) { bones[k] = best[k].Key; weights[k] = best[k].Value; }
        return (bones, weights / math.csum(weights));
    }

    float3 Joint(string bone) => ((float4x4)BindPoses[Array.IndexOf(BoneNames, bone)].inverse).c3.xyz;

    // ---------------------------------------------------------------- how it hangs

    /// <summary>Where it is sewn to the body and where it hangs free, and the threads that hold it together.</summary>
    void Sew(float3[] at, int[] pieces, int3[] triangles)
    {
        var edges = new Dictionary<(int, int), List<int>>();
        void Edge(int a, int b, int opposite)
        {
            var key = a < b ? (a, b) : (b, a);
            if (!edges.TryGetValue(key, out var list)) edges[key] = list = new List<int>();
            list.Add(opposite);
        }
        foreach (var t in triangles) { Edge(t.x, t.y, t.z); Edge(t.y, t.z, t.x); Edge(t.z, t.x, t.y); }
        var beside = Enumerable.Range(0, Simulated).Select(_ => new List<(int to, float far)>()).ToArray();
        foreach (var (a, b) in edges.Keys) { float l = math.distance(at[a], at[b]); beside[a].Add((b, l)); beside[b].Add((a, l)); }

        // The shawl's collar: the higher of its two rims.
        var rim = edges.Where(e => e.Value.Count == 1 && pieces[e.Key.Item1] == 1).SelectMany(e => new[] { e.Key.Item1, e.Key.Item2 }).Distinct().ToHashSet();
        var collar = new HashSet<int>();
        float best = float.MinValue;
        var left = new HashSet<int>(rim);
        while (left.Count > 0)
        {
            var loop = new List<int>();
            var open = new Stack<int>();
            open.Push(left.First());
            left.Remove(open.Peek());
            while (open.Count > 0)
            {
                int i = open.Pop();
                loop.Add(i);
                foreach (var (to, _) in beside[i]) if (left.Contains(to) && edges[i < to ? (i, to) : (to, i)].Count == 1) { left.Remove(to); open.Push(to); }
            }
            float high = loop.Average(i => at[i].y);
            if (loop.Count > 6 && high > best) { best = high; collar = loop.ToHashSet(); }
        }
        var fromCollar = Along(beside, collar, out _);

        float hips = Joint("Hips").y, neck = Joint("Neck").y, head = Joint("Head").y;
        var reach = new float[Simulated];
        var memory = new float[Simulated];
        var parts = new int[Simulated];
        for (int i = 0; i < Simulated; i++)
        {
            if (pieces[i] == 1)
            {
                parts[i] = (int)Part.Shawl;
                float g = fromCollar[i];
                reach[i] = g < 0.025f ? 0f : g > 0.13f ? 9f : (g - 0.025f) * 1.4f;
                memory[i] = 0f;
                continue;
            }
            float y = at[i].y;
            if (y > neck - 0.05f)
            {
                // The hood goes with the head at the crown and is loose at the sides and at the nape.
                parts[i] = (int)Part.Hood;
                float up = math.smoothstep(head - 0.02f, head + 0.17f, y), low = math.smoothstep(neck - 0.05f, neck + 0.02f, y);
                reach[i] = math.lerp(0.05f, 0.012f, up) * low;
                memory[i] = math.lerp(5f, 16f, up);
                if (reach[i] < 0.004f) reach[i] = 0f;
            }
            else
            {
                parts[i] = (int)Part.Skirt;
                float down = hips + 0.03f - y;
                reach[i] = down < 0.03f ? 0f : down > 0.32f ? 9f : (down - 0.03f) * 0.9f;
                memory[i] = 0f;
            }
        }
        Reach = Native(reach);
        Memory = Native(memory);
        Parts = Native(parts);
        Under = Native(Enumerable.Range(0, Simulated).Where(i => pieces[i] == 0 && at[i].y > hips + 0.06f && at[i].y < neck + 0.03f).ToArray());

        bool Free(int a, int b) => reach[a] > 0f || reach[b] > 0f;
        Threads = Native(edges.Keys.Where(e => Free(e.Item1, e.Item2)).Select(e => new Thread { a = e.Item1, b = e.Item2, length = math.distance(at[e.Item1], at[e.Item2]) }).ToArray());
        Folds = Native(edges.Values.Where(o => o.Count == 2 && o[0] != o[1] && Free(o[0], o[1])).Select(o => new Thread { a = o[0], b = o[1], length = math.distance(at[o[0]], at[o[1]]) }).ToArray());
        // However hard it is pulled, nothing gets further from its seam than there is cloth between.
        var sewn = Enumerable.Range(0, Simulated).Where(i => reach[i] <= 0f).ToHashSet();
        var far = Along(beside, sewn, out var seam);
        Tethers = Native(Enumerable.Range(0, Simulated).Where(i => reach[i] > 0f && seam[i] >= 0).Select(i => new Thread { a = seam[i], b = i, length = far[i] * 1.02f }).ToArray());
    }

    /// <summary>How far every point is from a set of them along the cloth, and from which of them.</summary>
    static float[] Along(List<(int to, float far)>[] beside, HashSet<int> from, out int[] nearest)
    {
        var far = Enumerable.Repeat(1e6f, beside.Length).ToArray();
        nearest = Enumerable.Repeat(-1, beside.Length).ToArray();
        var open = new SortedSet<(float, int)>();
        foreach (int i in from) { far[i] = 0f; nearest[i] = i; open.Add((0f, i)); }
        while (open.Count > 0)
        {
            var (d, i) = open.Min;
            open.Remove((d, i));
            foreach (var (to, l) in beside[i])
            {
                if (d + l >= far[to]) continue;
                open.Remove((far[to], to));
                far[to] = d + l;
                nearest[to] = nearest[i];
                open.Add((far[to], to));
            }
        }
        return far;
    }

    // ---------------------------------------------------------------- what it lies on

    /// <summary>The shapes of the body, as thick as the model is there: its skin, and for the shawl the robe over it.</summary>
    void Measure(SkinnedMeshRenderer cloth, SkinnedMeshRenderer skin, float3[] at, int[] pieces)
    {
        var points = new List<(float3 at, string bone, bool robe)>();
        var mesh = skin.sharedMesh;
        var names = skin.bones.Select(b => b.name).ToArray();
        var hung = mesh.boneWeights;
        var stands = Stands(skin);
        var vertices = mesh.vertices.Select(stands.MultiplyPoint3x4).ToArray();
        for (int i = 0; i < vertices.Length; i++) points.Add((vertices[i], names[hung[i].boneIndex0], false));
        for (int i = 0; i < Simulated; i++)
            if (pieces[i] == 0 && Reach[i] <= 0f)
            {
                int k = 0;
                for (int j = 1; j < 4; j++) if (Weights[i][j] > Weights[i][k]) k = j;
                points.Add((at[i], BoneNames[Bones[i][k]], true));
            }

        var limbs = new List<Limb>();
        // How thick it is at each end, by the points round it that hang on those bones.
        void Round(string name, string from, string to, Part meets, float grip, string[] of, bool dressed = false, float beyond = 0f, float most = 1f)
        {
            float3 a = Joint(from), b = Joint(to);
            var axis = math.normalizesafe(b - a);
            b += axis * beyond;
            float length = math.distance(a, b);
            var ends = new[] { new List<float>(), new List<float>() };
            foreach (var p in points)
            {
                if (p.robe && !dressed || !of.Contains(p.bone)) continue;
                float t = math.dot(p.at - a, axis) / length;
                float r = math.length(p.at - a - axis * t * length);
                if (t < -0.1f || t > 1.1f || r > most) continue;
                ends[t < 0.5f ? 0 : 1].Add(r);
            }
            float Thick(List<float> l, float or) { if (l.Count < 4) return or; l.Sort(); return l[(int)(l.Count * 0.82f)]; }
            float ra = Thick(ends[0], 0.04f), rb = Thick(ends[1], ra);
            limbs.Add(new Limb { name = name, boneA = Array.IndexOf(BoneNames, from), boneB = Array.IndexOf(BoneNames, to), a = a, b = b, side = new float3(1f, 0f, 0f), ra = ra, rb = rb, flat = 1f, grip = grip, meets = meets });
        }
        // A length of the trunk, wider than it is deep, all on one bone.
        void Trunk(string name, string bone, float low, float high, Part meets, bool dressed)
        {
            var ring = points.Where(p => p.at.y > low - 0.03f && p.at.y < high + 0.03f && (dressed || !p.robe)
                && !p.bone.StartsWith("UpArm") && !p.bone.StartsWith("DownArm") && !p.bone.StartsWith("Hand") && !p.bone.StartsWith("Shin") && math.abs(p.at.x) < 0.24f).ToArray();
            if (ring.Length < 8) return;
            float Part01(IEnumerable<float> v, float u) { var l = v.OrderBy(x => x).ToArray(); return l[(int)((l.Length - 1) * u)]; }
            float front = Part01(ring.Select(p => p.at.z), 0.95f), back = Part01(ring.Select(p => p.at.z), 0.05f), wide = Part01(ring.Select(p => math.abs(p.at.x)), 0.93f);
            float deep = (front - back) * 0.5f, middle = (front + back) * 0.5f;
            limbs.Add(new Limb { name = name, boneA = Array.IndexOf(BoneNames, bone), boneB = Array.IndexOf(BoneNames, bone), a = new float3(0f, low, middle), b = new float3(0f, high, middle),
                side = new float3(1f, 0f, 0f), ra = deep, rb = deep, flat = math.min(1f, deep / math.max(0.01f, wide)), grip = 0.35f, meets = meets });
        }

        const Part Below = Part.Skirt, Over = Part.Shawl;
        float hips = Joint("Hips").y, waist = Joint("Spine1").y, chest = Joint("Spine2").y, neck = Joint("Neck").y;
        Trunk("Pelvis", "Hips", hips - 0.06f, waist - 0.04f, Below | Over, false);
        Trunk("Belly", "Spine1", waist - 0.02f, chest - 0.04f, Over, true);
        Trunk("Chest", "Spine2", chest, neck - 0.13f, Over, true);
        foreach (var s in new[] { ".L", ".R" })
        {
            Round("Shoulder" + s, "Shoulder" + s, "UpArm" + s, Over, 0.7f, new[] { "Shoulder" + s, "Spine2" }, true, 0f, 0.13f);
            Round("UpArm" + s, "UpArm" + s, "DownArm" + s, Over, 0.45f, new[] { "UpArm" + s }, true);
            Round("DownArm" + s, "DownArm" + s, "Hand" + s, Over, 0.3f, new[] { "DownArm" + s, "ArmRotation" + s });
            Round("Hand" + s, "Hand" + s, "Middle2" + s, Over, 0.3f, new[] { "Hand" + s, "Middle1" + s }, false, 0.02f, 0.05f);
            Round("Thigh" + s, "Thigh" + s, "Shin" + s, Below, 0.25f, new[] { "Thigh" + s });
            Round("Shin" + s, "Shin" + s, "Foot" + s, Below, 0.2f, new[] { "Shin" + s });
            Round("Foot" + s, "Foot" + s, "Toe" + s, Below, 0.2f, new[] { "Foot" + s, "Toe" + s }, false, 0.05f, 0.09f);
        }
        Round("Neck", "Neck", "Head", Part.Hood | Over, 0.3f, new[] { "Neck", "Head" }, false, 0f, 0.09f);
        // The skull without its beak.
        float3 skull = Joint("Head");
        var bald = points.Where(p => !p.robe && p.bone == "Head" && p.at.z < skull.z + 0.07f && p.at.y > skull.y).ToArray();
        float crown = bald.Max(p => p.at.y), nape = bald.Min(p => p.at.z), broad = bald.Max(p => math.abs(p.at.x));
        var beak = points.Where(p => !p.robe && p.bone == "Head" && p.at.z >= skull.z + 0.07f && math.abs(p.at.x) < 0.045f).Select(p => p.at).ToArray();
        if (beak.Length > 8)
        {
            float tip = beak.Max(p => p.z), root = math.lerp(skull.z + 0.07f, tip, 0.3f);
            Beak = new float3[6];
            for (int k = 0; k < Beak.Length; k++)
            {
                float z = math.lerp(root, tip, k / (Beak.Length - 1f));
                var ring = beak.OrderBy(p => math.abs(p.z - z)).Take(8).ToArray();
                Beak[k] = new float3(0f, (ring.Max(p => p.y) + ring.Min(p => p.y)) * 0.5f, z);
            }
        }
        limbs.Add(new Limb { name = "Skull", boneA = Array.IndexOf(BoneNames, "Head"), boneB = Array.IndexOf(BoneNames, "Head"), a = new float3(0f, skull.y + 0.03f, nape + broad), b = new float3(0f, crown - broad, nape + broad),
            side = new float3(1f, 0f, 0f), ra = broad, rb = broad, flat = 1f, grip = 0.3f, meets = Part.Hood });
        // None is so thick that the cloth, as it was modelled, would lie in it.
        for (int k = 0; k < limbs.Count; k++)
        {
            var l = limbs[k];
            var room = new List<float>();
            for (int i = 0; i < Simulated; i++)
            {
                if ((Parts[i] & (int)l.meets) == 0 || Reach[i] <= 0f) continue;
                var axis = l.b - l.a;
                float t = math.saturate(math.dot(at[i] - l.a, axis) / math.max(1e-8f, math.lengthsq(axis)));
                var d = at[i] - l.a - axis * t;
                d -= l.side * math.dot(d, l.side) * (1f - l.flat);
                float far = math.length(d) - 0.008f, thick = math.lerp(l.ra, l.rb, t);
                if (far < thick * 1.5f) room.Add(far / thick);
            }
            if (room.Count < 8) continue;
            room.Sort();
            // Its legs keep nearly all of their width: what is under the robe there would come through it.
            float s = math.clamp(room[room.Count / 25], l.meets == Part.Skirt ? 0.88f : 0.5f, 1f);
            l.ra *= s;
            l.rb *= s;
            limbs[k] = l;
        }
        Limbs = limbs.ToArray();
    }

    void Tuck(SkinnedMeshRenderer skin, float3[] at, float3[] normals, int[] pieces)
    {
        const float room = 0.022f, most = 0.012f, near = 0.035f;
        Body = skin.sharedMesh;
        Tucked = UnityEngine.Object.Instantiate(Body);
        Tucked.name = Body.name + " (tucked)";
        Tucked.hideFlags = HideFlags.DontSave;
        var shawl = Enumerable.Range(0, Simulated).Where(i => pieces[i] == 1).ToArray();
        float low = shawl.Min(i => at[i].y), high = shawl.Max(i => at[i].y);
        var stands = Stands(skin);
        var back = stands.inverse;
        var vertices = Body.vertices;
        for (int k = 0; k < vertices.Length; k++)
        {
            float3 v = stands.MultiplyPoint3x4(vertices[k]);
            if (v.y < low || v.y > high) continue;
            float best = near * near;
            int over = -1;
            foreach (int i in shawl)
            {
                float d = math.distancesq(at[i], v);
                if (d < best) { best = d; over = i; }
            }
            if (over < 0) continue;
            // Every corner of one place goes the same way, or the skin would come open at its seams.
            float clear = math.dot(at[over] - v, normals[over]);
            if (clear > room) continue;
            vertices[k] = back.MultiplyPoint3x4(v - normals[over] * math.min(most, room - clear));
        }
        Tucked.vertices = vertices;

        // Some of the tunic's shoulder was hung on the shawl's own bones. They go where that was once meant to be, and it with them.
        var names = skin.bones.Select(b => b.name).ToArray();
        var instead = names.Select((n, i) => n.StartsWith("Shawl") ? Array.IndexOf(names, "Shoulder" + n.Substring(n.Length - 2)) : i).Select((to, i) => to < 0 ? i : to).ToArray();
        var hung = Body.boneWeights;
        for (int i = 0; i < hung.Length; i++)
        {
            var w = hung[i];
            (w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3) = (instead[w.boneIndex0], instead[w.boneIndex1], instead[w.boneIndex2], instead[w.boneIndex3]);
            hung[i] = w;
        }
        Tucked.boneWeights = hung;
    }

    // ---------------------------------------------------------------- how it is drawn

    void Draw(Weave weave, int[] place, float3[] at, float3[] normals, int3[] fine)
    {
        Corners = weave.corner.Count;
        uv = weave.uv.ToArray();
        var point = weave.corner.Select(p => place[p]).ToArray();
        // The tangents of the texture, worked out as the mesh was bound and kept against the way to a point beside each.
        var along = new float3[Corners];
        var beside = Enumerable.Repeat(-1, Corners).ToArray();
        foreach (var t in weave.triangles)
        {
            float3 a = at[point[t.x]], e1 = at[point[t.y]] - a, e2 = at[point[t.z]] - a;
            Vector2 u1 = uv[t.y] - uv[t.x], u2 = uv[t.z] - uv[t.x];
            float det = u1.x * u2.y - u2.x * u1.y;
            var way = math.abs(det) > 1e-12f ? (e1 * u2.y - e2 * u1.y) / det : float3.zero;
            way = math.normalizesafe(way) * math.length(math.cross(e1, e2));
            along[t.x] += way; along[t.y] += way; along[t.z] += way;
            if (beside[t.x] < 0) beside[t.x] = point[t.y];
            if (beside[t.y] < 0) beside[t.y] = point[t.z];
            if (beside[t.z] < 0) beside[t.z] = point[t.x];
        }
        var tangent = new float3[Corners];
        var turned = new float[Corners];
        foreach (var t in weave.triangles)
        {
            Vector2 u1 = uv[t.y] - uv[t.x], u2 = uv[t.z] - uv[t.x];
            float s = Mathf.Sign(u1.x * u2.y - u2.x * u1.y);
            turned[t.x] += s; turned[t.y] += s; turned[t.z] += s;
        }
        for (int i = 0; i < Corners; i++)
        {
            if (beside[i] < 0) beside[i] = point[i] == 0 ? 1 : 0;
            var n = normals[point[i]];
            var e = at[beside[i]] - at[point[i]];
            e = math.normalizesafe(e - n * math.dot(e, n), new float3(1f, 0f, 0f));
            var way = math.normalizesafe(along[i] - n * math.dot(along[i], n), e);
            // Which side of it the texture's other way is on: its w.
            tangent[i] = new float3(math.dot(way, e), math.dot(way, math.cross(n, e)), turned[i] >= 0f ? -1f : 1f);
        }
        CornerPoint = Native(point);
        CornerBeside = Native(beside);
        CornerTangent = Native(tangent);

        // The outside with the hem, and the lining: the same corners again, turned inside out.
        var outer = new List<int>(weave.triangles.Count * 3);
        var inner = new List<int>(weave.triangles.Count * 3);
        var once = new Dictionary<(int, int), (int u, int v, int count)>();
        foreach (var t in weave.triangles)
        {
            outer.Add(t.x); outer.Add(t.y); outer.Add(t.z);
            inner.Add(t.x + Corners); inner.Add(t.z + Corners); inner.Add(t.y + Corners);
            foreach (var (u, v) in new[] { (t.x, t.y), (t.y, t.z), (t.z, t.x) })
            {
                int p = point[u], q = point[v];
                var key = p < q ? (p, q) : (q, p);
                once[key] = once.TryGetValue(key, out var e) ? (e.u, e.v, e.count + 1) : (u, v, 1);
            }
        }
        foreach (var (u, v, count) in once.Values)
        {
            if (count != 1) continue;
            outer.Add(v); outer.Add(u); outer.Add(u + Corners);
            outer.Add(v); outer.Add(u + Corners); outer.Add(v + Corners);
        }
        outside = outer.ToArray();
        inside = inner.ToArray();
    }

    /// <summary>A mesh for one wearer, whose points SubjectCloak writes.</summary>
    public Mesh Make()
    {
        var mesh = new Mesh { name = "Cloak (worn)", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.SetVertexBufferParams(Corners * 2,
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Position),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Normal),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Tangent, UnityEngine.Rendering.VertexAttributeFormat.Float32, 4),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.TexCoord0, UnityEngine.Rendering.VertexAttributeFormat.Float32, 2, 1));
        mesh.SetVertexBufferData(new float[Corners * 2 * 10], 0, 0, Corners * 2 * 10);
        mesh.SetVertexBufferData(uv.Concat(uv).ToArray(), 0, 0, Corners * 2, 1);
        mesh.indexFormat = Corners * 2 > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.subMeshCount = 2;
        mesh.SetIndices(outside, MeshTopology.Triangles, 0, false);
        mesh.SetIndices(inside, MeshTopology.Triangles, 1, false);
        Knows(mesh);
        return mesh;
    }
}
