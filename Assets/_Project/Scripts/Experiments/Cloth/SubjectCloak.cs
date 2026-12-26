using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

/// <summary>
/// SCP-049's robe, hood and shawl as cloth: they hang from its shoulders, lie over its arms and are lifted by them, swing
/// after it as it turns, and are pushed out by its knees. It goes over whatever moves the body, last of all, so clips,
/// SubjectRig, SubjectLegs and a scene's own hands are all felt by it.
///
/// The way it is worked out is published: extended position based dynamics in small steps (Macklin, Müller, Chentanez 2016;
/// Macklin and others 2019) with long range attachments (Kim, Chentanez, Müller 2012). Points of cloth are moved by
/// their weight and the air, then put back to where the threads between them, the seams and the body allow, some hundreds of
/// times a second. It is a Burst job (Drape), a wearer at a time.
///
/// On gives it to any model with a mesh called Cloak: the subject in its chamber, and every copy of it (StaringFigure).
/// The renderer stays the model's own, so whatever lights, hides or burns the model does the same with its clothes.
/// </summary>
[DefaultExecutionOrder(50)]
public sealed class SubjectCloak : MonoBehaviour
{
    /// <summary>Steps a second: seen from close by, and on the feed or down a hall. And the most of them in one frame.</summary>
    const float Fine = 480f, Coarse = 240f;
    const int MostSteps = 16;
    /// <summary>The steps that it takes to dress it, from how it was bound to how the body stands now.</summary>
    const int Dressing = 170;
    /// <summary>Further than that in one frame it was put there, and didn't go: metres, and metres a second in a slow frame.</summary>
    const float Leap = 0.3f, Fastest = 14f;

    ClothPattern pattern;
    SkinnedMeshRenderer worn;
    readonly List<SkinnedMeshRenderer> laidOver = new List<SkinnedMeshRenderer>();
    readonly List<Renderer> hidden = new List<Renderer>();
    Mesh mesh;
    Material lining;
    Transform[] bones;
    Transform root;
    Matrix4x4 chestWas;
    int chest;
    Vector3 chestRest;
    float scale = 1f;
    bool fresh = true, dressed, busy, aside;
    JobHandle work;

    NativeArray<float3> now, before, speed, normal, sewnFrom, sewnTo;
    NativeArray<float4x4> carry;
    NativeArray<Shape> shapeFrom, shapeTo;
    NativeArray<Corner> corners;
    NativeArray<float3> size;
    NativeArray<int> lies, near;
    NativeArray<float3> air;
    NativeArray<int2> pairs;
    Vector3[] ends;
    static readonly Unity.Profiling.ProfilerMarker drape = new Unity.Profiling.ProfilerMarker(Unity.Profiling.ProfilerCategory.Scripts, "SubjectCloak.Drape");

    /// <summary>The air round it, in metres a second: a draught, a fan, a front that goes by.</summary>
    public Vector3 Wind { get; set; }
    /// <summary>How uneasy that air is, 0 to 1.</summary>
    public float Gusts { get; set; } = 0.15f;
    /// <summary>It is looked at from close by (an ending).</summary>
    public bool Close { get; set; }
    /// <summary>The floor it can lie on, in the world. It is taken from where the model stands unless it is set.</summary>
    public float? Ground { get; set; }
    public ClothPattern Pattern => pattern;
    /// <summary>The bones of this body, in the pattern's order.</summary>
    public Transform[] Bones => bones;
    /// <summary>Where its points are, for whoever measures it.</summary>
    public NativeArray<float3> Threads { get { Complete(); return now; } }

    /// <summary>
    /// Dresses a model in simulated cloth, whatever it was dressed in. Null if it has none (the other subjects), or its
    /// model wasn't imported to be read: it stays skinned to its bones then.
    /// </summary>
    public static SubjectCloak On(Transform body)
    {
        if (!Application.isPlaying || body == null) return null;
        var (cloth, pattern) = Undress(body);
        if (pattern == null) return null;
        var cloak = body.gameObject.AddComponent<SubjectCloak>();
        cloak.Dress(pattern, cloth);
        return cloak;
    }

    static SkinnedMeshRenderer Find(Transform body, string name)
    {
        foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == name) return r;
        return null;
    }

    /// <summary>
    /// Gives a model its own cloth back, skinned to its bones: a copy of one that is wearing the simulated one has that one's mesh.
    /// </summary>
    public static (SkinnedMeshRenderer cloth, ClothPattern pattern) Undress(Transform body)
    {
        var cloth = Find(body, ClothPattern.ClothName);
        if (cloth == null) return (null, null);
        foreach (var old in body.GetComponents<SubjectArms>()) DestroyImmediate(old);
        foreach (var old in body.GetComponents<SubjectCloakLaid>()) DestroyImmediate(old);
        foreach (var old in body.GetComponents<SubjectCloak>()) DestroyImmediate(old);
        var pattern = ClothPattern.Of(cloth, Find(body, ClothPattern.SkinName));
        if (pattern == null || cloth.sharedMesh == pattern.Source) return (cloth, pattern);
        foreach (var r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.sharedMesh == cloth.sharedMesh && r != cloth) Skin(r, pattern, body);
        Skin(cloth, pattern, body);
        return (cloth, pattern);
    }

    static void Skin(SkinnedMeshRenderer r, ClothPattern pattern, Transform body)
    {
        r.sharedMesh = pattern.Source;
        r.bones = BonesOf(body, pattern);
        r.sharedMaterials = new[] { r.sharedMaterials[0] };
        r.localBounds = pattern.Source.bounds;
    }

    static Transform[] BonesOf(Transform body, ClothPattern pattern)
    {
        var named = new Dictionary<string, Transform>();
        foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (!named.ContainsKey(t.name)) named[t.name] = t;
        return System.Array.ConvertAll(pattern.BoneNames, n => named.TryGetValue(n, out var t) ? t : body);
    }

    void Dress(ClothPattern cut, SkinnedMeshRenderer cloth)
    {
        pattern = cut;
        worn = cloth;
        root = transform;
        bones = BonesOf(root, cut);
        mesh = cut.Make();
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.sharedMesh == cut.Source && r != cloth) laidOver.Add(r);
            if (r.sharedMesh == cut.Body) r.sharedMesh = cut.Tucked;
        }
        laidOver.Add(cloth);
        foreach (var r in laidOver)
        {
            // Its points are put where they belong by the cloth itself.
            r.bones = new Transform[0];
            r.rootBone = null;
            r.sharedMesh = mesh;
            // Without it Unity goes on drawing the cloth of some frames ago, and the arms come out of it.
            r.updateWhenOffscreen = true;
            var own = r.sharedMaterials[0];
            r.sharedMaterials = r == cloth ? new[] { own, Lining(own) } : new[] { own, own };
        }

        NativeArray<T> Room<T>(int n) where T : struct => new NativeArray<T>(n, Allocator.Persistent);
        (now, before, speed, normal) = (Room<float3>(cut.Points), Room<float3>(cut.Simulated), Room<float3>(cut.Simulated), Room<float3>(cut.Points));
        (sewnFrom, sewnTo) = (Room<float3>(cut.Simulated), Room<float3>(cut.Simulated));
        carry = Room<float4x4>(bones.Length);
        (shapeFrom, shapeTo) = (Room<Shape>(cut.Limbs.Length), Room<Shape>(cut.Limbs.Length));
        corners = Room<Corner>(cut.Corners * 2);
        size = Room<float3>(2);
        (lies, near, air) = (Room<int>(cut.Simulated), Room<int>(cut.Simulated), Room<float3>(cut.Simulated));
        pairs = Room<int2>(Drape.MostPairs);
        ends = new Vector3[cut.Limbs.Length * 2];
        chest = Mathf.Max(0, System.Array.IndexOf(cut.BoneNames, "Spine2"));
        chestRest = cut.BindPoses[chest].inverse.GetColumn(3);
        fresh = true;
        gameObject.AddComponent<SubjectCloakLaid>().Of = this;
    }

    /// <summary>The inside of the cloth: the same leather, darker and without its shine.</summary>
    Material Lining(Material outside)
    {
        if (outside == null) return null;
        var made = new Material(outside) { name = outside.name + " (lining)" };
        if (made.HasProperty("_BaseColor")) made.SetColor("_BaseColor", outside.GetColor("_BaseColor") * new Color(0.62f, 0.58f, 0.56f, 1f));
        if (made.HasProperty("_Smoothness")) made.SetFloat("_Smoothness", outside.GetFloat("_Smoothness") * 0.5f);
        return lining = made;
    }

    void OnDestroy()
    {
        work.Complete();
        if (lining != null) Destroy(lining);
        if (mesh != null) { ClothPattern.Forget(mesh); Destroy(mesh); }
        if (!now.IsCreated) return;
        now.Dispose(); before.Dispose(); speed.Dispose(); normal.Dispose(); sewnFrom.Dispose(); sewnTo.Dispose();
        carry.Dispose(); shapeFrom.Dispose(); shapeTo.Dispose(); corners.Dispose(); size.Dispose(); lies.Dispose(); near.Dispose(); air.Dispose(); pairs.Dispose();
    }

    void OnEnable() => fresh = true;
    void OnDisable() => Complete();

    /// <summary>It was put into another pose at once: it is dressed anew, from how it was bound, which is right in any pose.</summary>
    public void Settle() => fresh = true;

    // ---------------------------------------------------------------- each frame, after everything that moves the body

    void LateUpdate()
    {
        if (pattern == null || worn == null || !pattern.Rest.IsCreated) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        // It is still being dressed: it comes along as it hung until then.
        if (Dressed()) Complete();
        else return;
        for (int i = 0; i < bones.Length; i++) carry[i] = (float4x4)(bones[i].localToWorldMatrix * pattern.BindPoses[i]);
        scale = math.length(carry[0].c0.xyz);
        if (scale < 1e-3f) return;

        // Put somewhere else, the cloth comes along with the chest that it hangs from. When the body is suddenly in another pose
        // as well, it is dressed anew: what it wore before would be wound round it.
        var here = Chest();
        var back = here.inverse;
        float far = 0f;
        if (dressed)
        {
            // How far it is from where it was, in the room and seen from its chest. It has leapt only if both are far: somebody who
            // is moved keeps their pose, and the way that a chest faces means nothing while it is bent down to the floor.
            float room = 0f;
            for (int i = 0; i < ends.Length; i++)
            {
                var l = pattern.Limbs[i / 2];
                var p = i % 2 == 0 ? At(l.boneA, l.a) : At(l.boneB, l.b);
                far = Mathf.Max(far, (back.MultiplyPoint3x4(p) - ends[i]).magnitude);
                room = Mathf.Max(room, (p - chestWas.MultiplyPoint3x4(ends[i])).magnitude);
            }
            float leap = Mathf.Max(Leap, Fastest * Time.deltaTime);
            bool moved = room > far && (aside || room > leap);
            if (!moved) far = room;
            // One that has just been dressed goes after its body, however far that has gone on: dressed again and again, it
            // would never be seen.
            fresh |= far > leap && !aside;
            if (moved && !fresh) Carry(here * chestWas.inverse);
        }
        chestWas = here;

        float floor = Ground ?? root.position.y;
        if (fresh)
        {
            Skinned(floor);
            dressed = true;
            // From how it was bound, upright where the body is and turned as its chest is, to how it is now.
            var bound = (float4x4)(here * Matrix4x4.Scale(Vector3.one * scale) * Matrix4x4.Translate(new Vector3(-chestRest.x, 0f, -chestRest.z)));
            for (int i = 0; i < pattern.Simulated; i++)
            {
                now[i] = before[i] = math.transform(bound, pattern.Rest[i]);
                speed[i] = float3.zero;
                normal[i] = math.rotate(bound, pattern.RestNormal[i]);
            }
            Shapes(shapeFrom, bound);
            Shapes(shapeTo, null);
            Work(Dressing, 1f / 160f, floor, true);
            if (aside) Unseen(true);
        }
        else if (aside && far > 0.04f)
        {
            // While it was dressed the body went on, and an arm that caught up at once would go through the cloth.
            Shapes(shapeTo, null);
            // This one is waited for: beside the game, it would go on being behind for as long as the body moves.
            Work(Mathf.Clamp(Mathf.RoundToInt(far / 0.005f), 12, 40), 1f / 160f, floor, true);
            aside = false;
        }
        else if (dt > 1e-5f)
        {
            Shapes(shapeTo, null);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * (Close ? Fine : Coarse)), 3, MostSteps);
            Work(steps, dt / steps, floor, false);
        }
        else return;
        Done();
    }

    /// <summary>
    /// The cloth as its bones alone would have it, at once: what is seen while it is dressed. A mesh must have its points
    /// before it is drawn, too, or Unity drops all that it holds.
    /// </summary>
    void Skinned(float floor)
    {
        for (int i = 0; i < pattern.Simulated; i++)
        {
            float3 p = float3.zero, n = float3.zero;
            for (int k = 0; k < 4; k++)
            {
                var m = carry[pattern.Bones[i][k]];
                p += math.transform(m, pattern.Rest[i]) * pattern.Weights[i][k];
                n += math.rotate(m, pattern.RestNormal[i]) * pattern.Weights[i][k];
            }
            (now[i], before[i], speed[i], normal[i]) = (p, p, float3.zero, math.normalizesafe(n));
        }
        Shapes(shapeTo, null);
        shapeFrom.CopyFrom(shapeTo);
        Work(0, 1f / 160f, floor, true);
        Complete();
    }

    /// <summary>What the next frame has to know of this one.</summary>
    void Done()
    {
        var back = chestWas.inverse;
        for (int i = 0; i < pattern.Limbs.Length; i++)
        {
            var l = pattern.Limbs[i];
            ends[i * 2] = back.MultiplyPoint3x4(At(l.boneA, l.a));
            ends[i * 2 + 1] = back.MultiplyPoint3x4(At(l.boneB, l.b));
        }
        (shapeFrom, shapeTo) = (shapeTo, shapeFrom);
        (sewnFrom, sewnTo) = (sewnTo, sewnFrom);
        fresh = false;
    }

    /// <summary>
    /// Dressing takes up to a tenth of a second. In an ending that is spent in the black; anywhere else it is done beside the
    /// game, and nobody waits for it.
    /// </summary>
    internal bool Dressed() => !busy || !aside || work.IsCompleted;

    /// <summary>Waits for the cloth and puts it into the mesh. SubjectCloakLaid asks for it when everything else of the frame is done.</summary>
    internal void Complete()
    {
        if (!busy) return;
        busy = false;
        using (drape.Auto()) work.Complete();
        Unseen(false);
        mesh.SetVertexBufferData(corners, 0, 0, corners.Length, 0, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
        var bounds = new Bounds((size[0] + size[1]) * 0.5f, size[1] - size[0]);
        mesh.bounds = bounds;
        foreach (var r in laidOver) if (r != null) r.localBounds = bounds;
    }

    /// <summary>Nobody sees it half dressed: until its cloth hangs, which is a few frames, it isn't there yet.</summary>
    void Unseen(bool yet)
    {
        foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
        hidden.Clear();
        if (!yet) return;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
    }

    Vector3 At(int bone, float3 point) => math.transform(carry[bone], point);

    /// <summary>
    /// Where its chest is over the floor and which way that is turned, whatever way it leans. Not the model's own root: there are
    /// clips in which the body stands with its back to where the model faces.
    /// </summary>
    Matrix4x4 Chest()
    {
        var at = At(chest, chestRest);
        var ahead = Vector3.ProjectOnPlane(math.rotate(carry[chest], new float3(0f, 0f, 1f)), Vector3.up);
        if (ahead.sqrMagnitude < 0.02f * scale * scale) ahead = Vector3.ProjectOnPlane(root.forward, Vector3.up);
        return Matrix4x4.TRS(new Vector3(at.x, root.position.y, at.z), ahead.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(ahead) : Quaternion.identity, Vector3.one);
    }

    void Carry(Matrix4x4 by)
    {
        var m = (float4x4)by;
        for (int i = 0; i < pattern.Simulated; i++)
        {
            now[i] = math.transform(m, now[i]);
            speed[i] = math.rotate(m, speed[i]);
            normal[i] = math.rotate(m, normal[i]);
            sewnFrom[i] = math.transform(m, sewnFrom[i]);
        }
        for (int i = 0; i < shapeFrom.Length; i++)
        {
            var s = shapeFrom[i];
            (s.a, s.b, s.side) = (math.transform(m, s.a), math.transform(m, s.b), math.rotate(m, s.side));
            shapeFrom[i] = s;
        }
    }

    /// <summary>The shapes of the body where they are now, or where one matrix puts all of them.</summary>
    void Shapes(NativeArray<Shape> into, float4x4? all)
    {
        for (int i = 0; i < pattern.Limbs.Length; i++)
        {
            var l = pattern.Limbs[i];
            var (ma, mb) = (all ?? carry[l.boneA], all ?? carry[l.boneB]);
            into[i] = new Shape { a = math.transform(ma, l.a), b = math.transform(mb, l.b), side = math.normalizesafe(math.rotate(ma, l.side)), ra = l.ra * scale, rb = l.rb * scale, flat = l.flat, grip = l.grip, meets = (int)l.meets };
        }
    }

    void Work(int steps, float step, float floor, bool settling)
    {
        busy = true;
        aside = settling && !Close;
        work = new Drape
        {
            rest = pattern.Rest, bones = pattern.Bones, weights = pattern.Weights, reach = pattern.Reach, memory = pattern.Memory, parts = pattern.Parts, between = pattern.Between,
            threads = pattern.Threads, folds = pattern.Folds, tethers = pattern.Tethers, coarse = pattern.Coarse, fine = pattern.Fine,
            cornerPoint = pattern.CornerPoint, cornerBeside = pattern.CornerBeside, under = pattern.Under, lies = lies, near = near, air = air, pairs = pairs, turn = Time.frameCount & 3, cornerTangent = pattern.CornerTangent,
            carry = carry, now = now, before = before, speed = speed, normal = normal, sewnFrom = sewnFrom, sewnTo = sewnTo, shapeFrom = shapeFrom, shapeTo = shapeTo,
            corners = corners, size = size, home = (float4x4)worn.transform.worldToLocalMatrix,
            simulated = pattern.Simulated, points = pattern.Points, cornerCount = pattern.Corners,
            upperRight = Limb("UpArm.R"), lowerRight = Limb("DownArm.R"), upperLeft = Limb("UpArm.L"), lowerLeft = Limb("DownArm.L"),
            steps = steps, step = step, floor = floor, scale = scale, settling = settling, rounds = Close || settling ? 2 : 1, wind = Wind, gusts = Gusts, time = Time.time,
        }.Schedule();
        JobHandle.ScheduleBatchedJobs();
    }

    int Limb(string name) => System.Array.FindIndex(pattern.Limbs, l => l.name == name);

    // ---------------------------------------------------------------- the work

    struct Shape { public float3 a, b, side; public float ra, rb, flat, grip; public int meets; }

    [StructLayout(LayoutKind.Sequential)]
    struct Corner { public float3 at, normal; public float4 tangent; }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Fast, DisableSafetyChecks = true)]
    struct Drape : IJob
    {
        [ReadOnly] public NativeArray<float3> rest, cornerTangent;
        [ReadOnly] public NativeArray<int4> bones;
        [ReadOnly] public NativeArray<float4> weights;
        [ReadOnly] public NativeArray<float> reach, memory;
        [ReadOnly] public NativeArray<int> parts, cornerPoint, cornerBeside, under;
        [ReadOnly] public NativeArray<int2> between;
        [ReadOnly] public NativeArray<ClothPattern.Thread> threads, folds, tethers;
        [ReadOnly] public NativeArray<int3> coarse, fine;
        [ReadOnly] public NativeArray<float4x4> carry;
        [ReadOnly] public NativeArray<Shape> shapeFrom, shapeTo;
        public NativeArray<float3> now, before, speed, normal, sewnFrom, sewnTo, size;
        public NativeArray<Corner> corners;
        /// <summary>The point of the robe that each point of the shawl is over.</summary>
        public NativeArray<int> lies;
        /// <summary>For this frame: the shapes of the body that each point can meet (a bit for each), and the air that it is in.</summary>
        public NativeArray<int> near;
        public NativeArray<float3> air;
        /// <summary>The points of the shawl that may meet.</summary>
        public NativeArray<int2> pairs;
        public float4x4 home;
        public int simulated, points, cornerCount, steps, turn, rounds;
        public int upperRight, lowerRight, upperLeft, lowerLeft;
        public float step, floor, scale, gusts, time;
        public float3 wind;
        public bool settling;

        const float Weight = 9.81f;
        /// <summary>How the air slows it: all of it, and what of it goes flat against the air (a second).</summary>
        const float Drag = 0.9f, Sail = 5f;
        /// <summary>How easily it bends: heavy oiled cloth.</summary>
        const float Bends = 1.6e-5f;
        /// <summary>How far it stays off what it lies on (metres), and the shawl, which lies over the robe.</summary>
        const float Off = 0.011f, OffOver = 0.014f;
        /// <summary>How thick it is.</summary>
        const float Thick = 0.006f;
        /// <summary>How soon a shawl that has been thrown up is down again (a second).</summary>
        const float Down = 14f;
        /// <summary>No faster than that (metres a second).</summary>
        const float Fastest = 7f;
        /// <summary>
        /// How far two folds of the shawl stay from each other (metres), and how far from each other they are in the cloth
        /// itself for that to be two folds: what is nearer is held by its threads.
        /// </summary>
        const float Apart = 0.018f, Folds = 0.05f;
        public const int MostPairs = 12000;

        // How many may meet in this frame, and how far each arm is up (0 hangs, 1 is out or higher).
        int paired;
        float right, left;

        public void Execute()
        {
            for (int i = 0; i < simulated; i++)
            {
                if (reach[i] >= 5f && !settling && parts[i] != (int)ClothPattern.Part.Shawl) continue;
                float3 p = float3.zero, r = rest[i];
                for (int k = 0; k < 4; k++) p += math.transform(carry[bones[i][k]], r) * weights[i][k];
                sewnTo[i] = p;
            }
            // Dressed anew: from where it was bound.
            if (settling) for (int i = 0; i < simulated; i++) sewnFrom[i] = now[i];

            right = Up(upperRight, lowerRight);
            left = Up(upperLeft, lowerLeft);
            Begin();
            if (!settling) { Lie(turn, 4); Meet(); }
            for (int s = 0; s < steps; s++)
            {
                if (settling && s % 15 == 0) { Normals(coarse, simulated); Lie(0, 1); Meet(); }
                Step((s + 1f) / steps, s / (float)steps);
            }
            Finish();
        }

        void Begin()
        {
            float ahead = 0.06f * scale + steps * step * 1.5f;
            for (int i = 0; i < simulated; i++)
            {
                float t = time + (i & 7) * 0.03f;
                var p = now[i];
                air[i] = wind + gusts * new float3(noise.snoise(new float2(t * 0.7f, p.y * 0.9f)), 0f, noise.snoise(new float2(p.x * 0.9f, t * 0.8f + 7f)));
                int meets = 0;
                for (int k = 0; k < shapeTo.Length; k++)
                {
                    if ((shapeTo[k].meets & parts[i]) == 0) continue;
                    if (settling || Far(shapeTo[k], p) < ahead || Far(shapeFrom[k], p) < ahead) meets |= 1 << k;
                }
                near[i] = meets;
            }
        }

        static float Far(Shape s, float3 p)
        {
            var axis = s.b - s.a;
            float along = math.saturate(math.dot(p - s.a, axis) / math.max(1e-8f, math.lengthsq(axis)));
            return math.length(p - s.a - axis * along) - math.max(s.ra, s.rb) / math.max(0.3f, s.flat);
        }

        /// <summary>How far an arm is lifted: the upper arm away from the side, or the hand well over the elbow.</summary>
        float Up(int upper, int lower)
        {
            if (upper < 0 || lower < 0) return 0f;
            float Climbs(Shape s) => math.normalizesafe(s.b - s.a).y;
            return math.max(math.smoothstep(-0.86f, -0.5f, Climbs(shapeTo[upper])), 0.8f * math.smoothstep(0.1f, 0.5f, Climbs(shapeTo[lower])));
        }

        /// <summary>Which points of the shawl are near each other without being so in the cloth: folds that lie on each other.</summary>
        void Meet()
        {
            paired = 0;
            const int Cells = 4096;
            float near = (Apart + 0.022f) * scale, cell = 1f / near;
            var starts = new NativeArray<int>(Cells + 1, Allocator.Temp);
            var inside = new NativeArray<int>(simulated, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            static int Of(int3 c) => (int)(((uint)c.x * 73856093u ^ (uint)c.y * 19349663u ^ (uint)c.z * 83492791u) & (Cells - 1));
            for (int i = 0; i < simulated; i++) if (parts[i] == (int)ClothPattern.Part.Shawl) starts[Of((int3)math.floor(now[i] * cell))]++;
            for (int c = 1; c <= Cells; c++) starts[c] += starts[c - 1];
            for (int i = 0; i < simulated; i++) if (parts[i] == (int)ClothPattern.Part.Shawl) { int c = Of((int3)math.floor(now[i] * cell)); inside[--starts[c]] = i; }
            for (int i = 0; i < simulated && paired < MostPairs; i++)
            {
                if (parts[i] != (int)ClothPattern.Part.Shawl) continue;
                var at = (int3)math.floor(now[i] * cell);
                for (int k = 0; k < 27; k++)
                {
                    int c = Of(at + new int3(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1));
                    for (int e = starts[c]; e < starts[c + 1]; e++)
                    {
                        int j = inside[e];
                        if (j <= i || math.distancesq(now[i], now[j]) > near * near || math.distancesq(rest[i], rest[j]) < Folds * Folds) continue;
                        if (paired < MostPairs) pairs[paired++] = new int2(i, j);
                    }
                }
            }
            starts.Dispose();
            inside.Dispose();
        }

        /// <summary>Folds that meet push each other off, and drag on each other a little.</summary>
        void Part()
        {
            float apart = Apart * scale;
            for (int k = 0; k < paired; k++)
            {
                var (a, b) = (pairs[k].x, pairs[k].y);
                var d = now[b] - now[a];
                float l = math.lengthsq(d);
                if (l >= apart * apart || l < 1e-10f) continue;
                l = math.sqrt(l);
                d /= l;
                float wa = reach[a] > 0f ? 1f : 0f, wb = reach[b] > 0f ? 1f : 0f;
                if (wa + wb == 0f) continue;
                var off = d * ((apart - l) * 0.7f / (wa + wb));
                var slid = (now[a] - before[a]) - (now[b] - before[b]);
                slid = (slid - d * math.dot(slid, d)) * 0.12f;
                now[a] -= (off + slid) * wa;
                now[b] += (off + slid) * wb;
            }
        }

        /// <summary>Finds what the shawl lies on, some of its points at a time.</summary>
        void Lie(int first, int every)
        {
            for (int i = first; i < simulated; i += every)
            {
                if (parts[i] != (int)ClothPattern.Part.Shawl) continue;
                float least = float.MaxValue;
                var p = now[i];
                for (int k = 0; k < under.Length; k++)
                {
                    float d = math.distancesq(now[under[k]], p);
                    if (d < least) { least = d; lies[i] = under[k]; }
                }
            }
        }

        void Step(float u, float was)
        {
            // Being dressed, the body is in its pose by two thirds of the way, and the cloth comes to rest.
            if (settling) { u = math.smoothstep(0f, 0.66f, u); was = math.smoothstep(0f, 0.66f, was); }
            float slow = math.exp(-(settling ? 7f : Drag) * step), sail = 1f - math.exp(-Sail * step);
            for (int i = 0; i < simulated; i++)
            {
                before[i] = now[i];
                if (reach[i] <= 0f) { now[i] = math.lerp(sewnFrom[i], sewnTo[i], u); continue; }
                var v = speed[i];
                v.y -= Weight * step;
                var a = air[i];
                v = a + (v - a) * slow;
                v -= normal[i] * math.dot(v - a, normal[i]) * sail;
                now[i] += v * step;
            }
            // The threads don't give. The second time round, for what is seen from close by, catches what the first has pulled out of place.
            for (int round = 0; round < rounds; round++)
            {
                for (int i = 0; i < threads.Length; i++) Pull(threads[i], 0f, 1f);
                if (round == 0) for (int i = 0; i < folds.Length; i++) Pull(folds[i], Bends / (step * step), 1f);
            }
            Part();
            for (int i = 0; i < tethers.Length; i++)
            {
                var t = tethers[i];
                var d = now[t.b] - now[t.a];
                float l = math.length(d), most = t.length * scale;
                if (l > most) now[t.b] = now[t.a] + d * (most / l);
            }
            for (int i = 0; i < simulated; i++)
            {
                if (reach[i] <= 0f) continue;
                var p = now[i];
                if (reach[i] < 5f)
                {
                    // Near its seam, or a hood that keeps its shape: never far from where the body has it.
                    var sewn = math.lerp(sewnFrom[i], sewnTo[i], u);
                    if (memory[i] > 0f) p = math.lerp(p, sewn, 1f - math.exp(-memory[i] * step));
                    var d = p - sewn;
                    float l = math.length(d), most = reach[i] * scale;
                    if (l > most) p = sewn + d * (most / l);
                }
                else if (parts[i] == (int)ClothPattern.Part.Shawl)
                {
                    // It is heavy, and may be thrown up but not stay round the neck: the higher it is over where it belongs, the
                    // more it wants down. But not where an arm is up under it: it lies on that arm, and would be pulled through it.
                    float side = math.smoothstep(-0.08f, 0.08f, rest[i].x), lifted = math.max(right * side, left * (1f - side));
                    var hangs = math.lerp(sewnFrom[i], sewnTo[i], u);
                    float up = math.smoothstep(0.06f * scale, 0.3f * scale, p.y - hangs.y) * (1f - lifted);
                    if (up > 0f) p = math.lerp(p, hangs, 1f - math.exp(-Down * up * step));
                }
                now[i] = Clear(i, p, u, was);
            }
            for (int i = 0; i < simulated; i++)
            {
                var v = (now[i] - before[i]) / step;
                float l = math.length(v);
                speed[i] = l > Fastest ? v * (Fastest / l) : v;
            }
        }

        void Pull(ClothPattern.Thread t, float gives, float much)
        {
            float wa = reach[t.a] > 0f ? 1f : 0f, wb = reach[t.b] > 0f ? 1f : 0f;
            var d = now[t.b] - now[t.a];
            float l = math.length(d);
            if (l < 1e-6f) return;
            d *= (l - t.length * scale) / (l * (wa + wb + gives)) * much;
            now[t.a] += d * wa;
            now[t.b] -= d * wb;
        }

        /// <summary>Out of the body and off the floor, and held by what it lies on.</summary>
        float3 Clear(int i, float3 p, float u, float was)
        {
            float off = (parts[i] == (int)ClothPattern.Part.Shawl ? OffOver : Off) * scale;
            for (int meets = near[i]; meets != 0; meets &= meets - 1)
            {
                int k = math.tzcnt(meets);
                var to = shapeTo[k];
                var from = shapeFrom[k];
                float3 a = math.lerp(from.a, to.a, u), b = math.lerp(from.b, to.b, u), axis = b - a;
                float along = math.saturate(math.dot(p - a, axis) / math.max(1e-8f, math.lengthsq(axis)));
                var middle = a + axis * along;
                float r = math.lerp(to.ra, to.rb, along) + off;
                var d = p - middle;
                if (to.flat < 0.999f)
                {
                    var side = math.normalizesafe(math.lerp(from.side, to.side, u));
                    float across = math.dot(d, side);
                    // Measured as if it were round.
                    var round = d - side * across * (1f - to.flat);
                    float l = math.length(round);
                    if (l >= r || l < 1e-6f) continue;
                    p = middle + d * (r / l);
                }
                else
                {
                    float l = math.length(d);
                    if (l >= r) continue;
                    d = l > 1e-5f ? d / l : normal[i];
                    p = middle + d * r;
                }
                // It is carried along by what it touches.
                float3 a0 = math.lerp(from.a, to.a, was), b0 = math.lerp(from.b, to.b, was);
                var gone = middle - (a0 + (b0 - a0) * along);
                var slid = p - before[i] - gone;
                var away = math.normalizesafe(p - middle);
                slid -= away * math.dot(slid, away);
                p -= slid * to.grip;
            }
            if (parts[i] == (int)ClothPattern.Part.Shawl)
            {
                // The robe under it, as it really is there.
                int q = lies[i];
                var d = p - now[q];
                float up = math.dot(d, normal[q]), over = 0.007f * scale;
                if (up < over && up > -0.07f * scale && math.lengthsq(d - normal[q] * up) < 0.0036f * scale * scale)
                {
                    p += normal[q] * (over - up);
                    var slid = p - before[i] - (now[q] - before[q]);
                    p -= (slid - normal[q] * math.dot(slid, normal[q])) * 0.4f;
                }
            }
            if (p.y < floor + Thick) { p.y = floor + Thick; p.xz = math.lerp(p.xz, before[i].xz, 0.5f); }
            return p;
        }

        // ------------------------------------------------------------ the mesh

        void Finish()
        {
            Normals(coarse, simulated);
            for (int i = simulated; i < points; i++)
            {
                var m = between[i - simulated];
                now[i] = ClothPattern.Midway(now[m.x], now[m.y], normal[m.x], normal[m.y]);
            }
            Normals(fine, points);

            var turn = new float3x3(home);
            float3 least = float.MaxValue, most = float.MinValue;
            for (int c = 0; c < cornerCount; c++)
            {
                int p = cornerPoint[c];
                float3 n = normal[p], e = now[cornerBeside[c]] - now[p], k = cornerTangent[c];
                e = math.normalizesafe(e - n * math.dot(e, n), new float3(1f, 0f, 0f));
                var t = e * k.x + math.cross(n, e) * k.y;
                var at = math.transform(home, now[p]);
                var under = math.transform(home, now[p] - n * Thick * scale);
                n = math.normalizesafe(math.mul(turn, n));
                t = math.normalizesafe(math.mul(turn, t));
                corners[c] = new Corner { at = at, normal = n, tangent = new float4(t, k.z) };
                corners[c + cornerCount] = new Corner { at = under, normal = -n, tangent = new float4(t, -k.z) };
                least = math.min(least, math.min(at, under));
                most = math.max(most, math.max(at, under));
            }
            size[0] = least;
            size[1] = most;
        }

        void Normals(NativeArray<int3> of, int count)
        {
            for (int i = 0; i < count; i++) normal[i] = float3.zero;
            for (int i = 0; i < of.Length; i++)
            {
                var t = of[i];
                var c = math.cross(now[t.y] - now[t.x], now[t.z] - now[t.x]);
                normal[t.x] += c; normal[t.y] += c; normal[t.z] += c;
            }
            for (int i = 0; i < count; i++) normal[i] = math.normalizesafe(normal[i], new float3(0f, 1f, 0f));
        }
    }
}

/// <summary>The end of the frame for a SubjectCloak: its cloth was worked out beside everything else until now.</summary>
[DefaultExecutionOrder(30000)]
sealed class SubjectCloakLaid : MonoBehaviour
{
    public SubjectCloak Of;
    void LateUpdate() { if (Of != null && Of.Dressed()) Of.Complete(); }
}
