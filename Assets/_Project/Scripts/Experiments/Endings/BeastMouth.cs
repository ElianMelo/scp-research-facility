using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The mouth of SCP-939 (EndingBeast). It never speaks with its lips: the words are somebody else's and
/// come up out of its throat, and its jaw only gives way to them (Speak). So:
///
///     the jaw hangs on a spring. Shut, its long teeth stand between each other like the bars of a cage
///     its lips and cheeks draw back off the gums
///     each long tooth has a joint of its own in the gum: they lie in as it shuts and spread as it gapes, one after the
///     other, and give a little when the jaw is thrown open or snaps
///     spit hangs in strings from the upper teeth to the lower, is drawn thin, and parts
///
/// Everything here works on the jaw, the lips and the teeth only, after all else has been posed.
/// </summary>
public sealed class BeastMouth
{
    /// <summary>How far it is open: 0 shut, 1 as far as it goes. It gets there in its own time.</summary>
    public float Open = 0.2f;
    /// <summary>How far its lips are drawn off its teeth, 0 to 1.</summary>
    public float Snarl = 0.1f;
    /// <summary>It tastes the air: small quick openings, 0 to 1.</summary>
    public float Taste;
    /// <summary>How much of what its clip does with its jaw it does as well: a bite is in the clip.</summary>
    public float Clip;

    // Degrees of the jaw from the way it was bound, which is wide open.
    const float Shut = -33f, Wide = 3f;

    /// <summary>A long tooth: where it stands in the gum, which way it points and which way is out of the mouth, in the space of what it stands in.</summary>
    sealed class Fang
    {
        public Transform bone;
        public Quaternion rest;
        public Vector3 axis, points;
        public float length, late, angle, speed, seed;
        public bool upper;
        public Vector3 On(float part) => bone.position + bone.rotation * points * (length * part);
    }

    readonly Transform root, head, jaw;
    readonly Quaternion jawRest;
    readonly Vector3 hinge, upward, onward;     // across its head, up through it and out of its mouth, in the head's space
    readonly List<Fang> fangs = new List<Fang>();
    readonly List<(Transform bone, Vector3 off)> lips = new List<(Transform, Vector3)>();
    readonly List<Strand> strands = new List<Strand>();
    float angle = Shut + 8f, speed, lip, clock;
    bool fresh = true;

    AudioSource voice;
    AudioClip said;
    (float[] loud, float[] hiss) words;

    /// <summary>Made with the model standing as it was bound.</summary>
    public BeastMouth(Transform root, Dictionary<string, Transform> bones, Material spit)
    {
        this.root = root;
        head = bones["Head"];
        jaw = bones["Jaw"];
        jawRest = Quaternion.Inverse(head.rotation) * jaw.rotation;
        Vector3 InHead(Vector3 way) => Quaternion.Inverse(head.rotation) * (root.rotation * way);
        hinge = InHead(Vector3.right);
        upward = InHead(Vector3.up);
        onward = InHead(Vector3.forward);

        // What a snarl does to its lips and cheeks, in metres: up, out to the side, and back.
        foreach (var (name, x, y, z) in new[]
        {
            ("TopLip", 0f, 0.020f, -0.008f), ("TopLip2", 0.004f, 0.022f, -0.004f), ("SneerController", 0.004f, 0.024f, -0.008f), ("Zygo", 0.012f, 0.018f, 0f),
            ("Cheek", 0.014f, 0f, -0.018f), ("Riso", 0.010f, 0f, -0.018f), ("BotLip", 0f, -0.018f, -0.008f), ("BotLip2", 0.006f, -0.022f, -0.004f), ("DLI", 0.008f, -0.022f, 0f),
        })
            foreach (string side in new[] { ".L", ".R" })
                if (bones.TryGetValue(name + side, out var t)) lips.Add((t, Quaternion.Inverse(t.parent.rotation) * (root.rotation * new Vector3(side == ".R" ? x : -x, y, z))));

        var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var reach = Lengths(skin);
        var middle = new Dictionary<Transform, (Vector3 sum, int n)>();
        foreach (var t in bones)
            if (t.Key.StartsWith("Fang_")) { middle.TryGetValue(t.Value.parent, out var m); middle[t.Value.parent] = (m.sum + t.Value.position, m.n + 1); }
        foreach (var t in bones)
        {
            if (!t.Key.StartsWith("Fang_")) continue;
            var bone = t.Value;
            var (tip, long_) = reach.TryGetValue(bone, out var r) ? r : (Vector3.up, 0.1f);
            var points = bone.rotation * tip;
            var (sum, n) = middle[bone.parent];
            // Out of the middle of its row, which is a horseshoe.
            var out_ = Vector3.ProjectOnPlane(bone.position - (sum / n - root.forward * 0.05f), root.up);
            out_ = Vector3.ProjectOnPlane(out_, points).normalized;
            bool upper = t.Key[5] == 'U';
            fangs.Add(new Fang
            {
                bone = bone, rest = Quaternion.Inverse(bone.parent.rotation) * bone.rotation, points = tip, length = long_, upper = upper,
                axis = Quaternion.Inverse(bone.parent.rotation) * Vector3.Cross(points, out_).normalized,
                // From the front of the mouth backwards.
                late = Mathf.Clamp01((t.Key[6] - '1') / 4f), seed = fangs.Count * 3.7f,
            });
        }
        if (spit == null) return;
        // Between each upper tooth and the lower one that it stands beside when the mouth is shut.
        var closed = Quaternion.AngleAxis(Shut, root.right);
        int made = 0;
        foreach (var u in fangs)
        {
            if (!u.upper) continue;
            Fang best = null;
            float near = 0.09f;
            foreach (var d in fangs)
            {
                if (d.upper) continue;
                float off = Vector3.Distance(jaw.position + closed * (d.On(0.5f) - jaw.position), u.On(0.6f));
                if (off < near) { near = off; best = d; }
            }
            if (best != null) strands.Add(new Strand(root, spit, u, best, made++));
        }
    }

    /// <summary>How long each bone's part of the skin is, and which way, in the bone's own space: the teeth are nothing else.</summary>
    static Dictionary<Transform, (Vector3 way, float metres)> Lengths(SkinnedMeshRenderer skin)
    {
        var found = new Dictionary<Transform, (Vector3, float)>();
        var points = skin.sharedMesh.vertices;
        var weights = skin.sharedMesh.boneWeights;
        var bind = skin.sharedMesh.bindposes;
        var bones = skin.bones;
        for (int i = 0; i < points.Length; i++)
        {
            int b = weights[i].boneIndex0;
            if (!bones[b].name.StartsWith("Fang_")) continue;
            var p = bind[b].MultiplyPoint3x4(points[i]);
            if (!found.TryGetValue(bones[b], out var f) || p.magnitude > f.Item2) found[bones[b]] = (p.normalized, p.magnitude);
        }
        return found;
    }

    // ---------------------------------------------------------------- the words

    /// <summary>What is heard from there comes out of it: its jaw gives way to each syllable.</summary>
    public void Speak(AudioSource source)
    {
        voice = source;
        said = source != null ? source.clip : null;
        words = Heard(said);
    }

    const float Grain = 1f / 60f;
    static readonly Dictionary<AudioClip, (float[], float[])> known = new Dictionary<AudioClip, (float[], float[])>();

    /// <summary>How loud a recording is, and how much of that is hiss, at every sixtieth of a second.</summary>
    static (float[] loud, float[] hiss) Heard(AudioClip clip)
    {
        if (clip == null) return default;
        if (known.TryGetValue(clip, out var was)) return was;
        var all = new float[clip.samples * clip.channels];
        if (!clip.GetData(all, 0)) return default;
        int step = Mathf.Max(1, Mathf.RoundToInt(clip.frequency * Grain)) * clip.channels, count = all.Length / step;
        float[] loud = new float[count], hiss = new float[count];
        for (int i = 0; i < count; i++)
        {
            float sum = 0f, rough = 0f;
            for (int k = i * step + clip.channels; k < (i + 1) * step; k++) { float d = all[k] - all[k - clip.channels]; sum += all[k] * all[k]; rough += d * d; }
            loud[i] = Mathf.Sqrt(sum / step);
            hiss[i] = Mathf.Clamp01(Mathf.Sqrt(rough / Mathf.Max(1e-9f, sum)) - 0.35f);
        }
        var sorted = (float[])loud.Clone();
        System.Array.Sort(sorted);
        float most = Mathf.Max(1e-4f, count > 0 ? sorted[(int)((count - 1) * 0.94f)] : 1f), least = count > 0 ? sorted[(int)((count - 1) * 0.12f)] : 0f;
        for (int i = 0; i < count; i++) loud[i] = Mathf.Clamp01((loud[i] - least) / Mathf.Max(1e-4f, most - least));
        return known[clip] = (loud, hiss);
    }

    /// <summary>How far the words open its mouth just now, and how sharp they are.</summary>
    (float open, float sharp) Words()
    {
        if (voice == null || said == null || voice.clip != said || !voice.isPlaying || words.loud == null) return (0f, 0f);
        // A little before it is heard: a mouth has to be open for a sound to come out.
        int i = Mathf.Clamp(Mathf.RoundToInt((voice.time + 0.05f * voice.pitch) / Grain), 0, words.loud.Length - 1);
        return (Mathf.Pow(words.loud[i], 0.7f) * (1f - 0.5f * words.hiss[i]), words.hiss[i] * words.loud[i]);
    }

    // ---------------------------------------------------------------- each frame

    /// <summary>It has been put somewhere else.</summary>
    public void Lose() => fresh = true;

    public void Move(float dt)
    {
        clock += dt;
        // After a frame that long a spring would only fly off.
        if (dt > 0.25f) fresh = true;
        var (word, sharp) = Words();
        float open = Open + (1f - Open) * 0.62f * word;
        // Never quite still: its breath goes through it, and it tastes what is in the air.
        open += 0.025f * Mathf.Sin(clock * 2.1f) + 0.02f * (Mathf.PerlinNoise(clock * 1.7f, 4.2f) - 0.5f);
        open += Taste * 0.14f * Mathf.Max(0f, Mathf.Sin(clock * 15f)) * Mathf.SmoothStep(0f, 1f, Mathf.PerlinNoise(clock * 1.1f, 8.8f) * 2f - 0.5f);
        if (Clip > 0f)
        {
            BeastLimb.Split(Quaternion.Inverse(head.rotation) * jaw.rotation * Quaternion.Inverse(jawRest), hinge, out _, out float posed);
            open = Mathf.Max(open, Mathf.InverseLerp(Shut, Wide, posed) * Clip);
        }
        float goal = Mathf.LerpUnclamped(Shut, Wide, Mathf.Clamp(open, 0f, 1.15f));
        if (fresh) { angle = goal; speed = 0f; }
        int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 180f), 1, 12);
        float d = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            speed += ((goal - angle) * (27f * 27f) - speed * (2f * 0.62f * 27f)) * d;
            angle += speed * d;
            // The gums meet.
            if (angle < Shut - 3f) { angle = Shut - 3f; speed = Mathf.Max(0f, -speed * 0.2f); }
        }
        float gapes = Mathf.InverseLerp(Shut, Wide, angle);
        // It isn't hung quite straight, and works to the sides.
        float aside = (Mathf.PerlinNoise(clock * 0.8f, 1.3f) - 0.5f) * (3f + 5f * word);
        jaw.rotation = head.rotation * Quaternion.AngleAxis(aside * 0.6f, onward) * Quaternion.AngleAxis(aside, upward) * Quaternion.AngleAxis(angle, hinge) * jawRest;

        // Skin that is drawn off a gum trembles.
        float wants = Mathf.Clamp01(Snarl + 0.45f * sharp + 0.25f * gapes);
        lip = fresh ? wants : Mathf.Lerp(lip, wants, 1f - Mathf.Exp(-11f * dt));
        for (int i = 0; i < lips.Count; i++)
        {
            float shake = (Mathf.PerlinNoise(clock * 9f, i * 5.1f) - 0.5f) * 0.35f * Snarl;
            lips[i].bone.position += lips[i].bone.parent.rotation * lips[i].off * (lip + shake);
        }

        foreach (var f in fangs)
        {
            // The lower ones are carried down by the jaw as it is: they would lie flat.
            float spread = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(gapes * 1.35f - f.late * 0.3f));
            float to = Mathf.Lerp(f.upper ? -5f : 2f, f.upper ? 13f : 4f, spread) + 2f * lip;
            // They come after the jaw that throws them.
            to -= Mathf.Clamp(speed * (f.upper ? 0.006f : 0.018f), -7f, 7f);
            to += (Mathf.PerlinNoise(clock * 5f, f.seed) - 0.5f) * (1.5f + 4f * word);
            if (fresh) { f.angle = to; f.speed = 0f; }
            for (int i = 0; i < steps; i++)
            {
                f.speed += ((to - f.angle) * (34f * 34f) - f.speed * (2f * 0.4f * 34f)) * d;
                f.angle += f.speed * d;
            }
            f.bone.localRotation = Quaternion.AngleAxis(f.angle, f.axis) * f.rest;
        }
        foreach (var s in strands) s.Move(gapes, fresh, dt);
        fresh = false;
    }

    // ---------------------------------------------------------------- what hangs between them

    /// <summary>A string of spit: it clings from a lower tooth to an upper one where they have touched, is drawn out as they part, and hangs from the upper one once it has.</summary>
    sealed class Strand
    {
        const int Points = 9;
        readonly Fang above, below;
        readonly LineRenderer line;
        readonly Vector3[] at = new Vector3[Points], was = new Vector3[Points];
        readonly float high, low, thick;
        bool clings;
        float drawn, first, snaps, dries, rests;

        public Strand(Transform root, Material material, Fang above, Fang below, int number)
        {
            this.above = above;
            this.below = below;
            high = Random.Range(0.45f, 0.95f);
            low = Random.Range(0.25f, 0.85f);
            thick = Random.Range(0.0016f, 0.0032f);
            line = new GameObject("Spit" + number).AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.sharedMaterial = material;
            line.positionCount = Points;
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
        }

        void Cling(Vector3 a, Vector3 b)
        {
            clings = true;
            drawn = first = Vector3.Distance(a, b);
            snaps = Random.Range(0.05f, 0.17f);
            dries = 1f;
            for (int i = 0; i < Points; i++) at[i] = was[i] = Vector3.Lerp(a, b, i / (Points - 1f));
        }

        public void Move(float gapes, bool fresh, float dt)
        {
            Vector3 a = above.On(high), b = below.On(low);
            float apart = Vector3.Distance(a, b);
            if (fresh) { Cling(a, b); snaps = Random.Range(0.02f, 0.2f); }
            else if (!clings && dries <= 0f && (rests -= dt) <= 0f && gapes < 0.24f) Cling(a, b);
            if (clings && apart > first + snaps) clings = false;
            // Drawn out it gets thinner and hardly shorter again. Parted, it runs back up into a drop and dries.
            if (clings) drawn = Mathf.Max(apart * 1.03f, Mathf.MoveTowards(drawn, apart * 1.03f, 0.05f * dt));
            else
            {
                drawn = Mathf.MoveTowards(drawn, 0.035f, 0.11f * dt);
                dries -= dt / 3.5f;
                if (dries <= 0f && dries + dt / 3.5f > 0f) rests = Random.Range(0.3f, 2f);
            }
            line.enabled = dries > 0f;
            if (dries <= 0f) return;

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 6);
            float d = dt / steps, link = drawn / (Points - 1f);
            for (int s = 0; s < steps; s++)
            {
                for (int i = 1; i < Points; i++)
                {
                    var now = at[i];
                    at[i] += (now - was[i]) * 0.975f + Vector3.down * (9.8f * d * d);
                    was[i] = now;
                }
                for (int k = 0; k < 6; k++)
                {
                    at[0] = a;
                    if (clings) at[Points - 1] = b;
                    for (int i = 0; i < Points - 1; i++)
                    {
                        var way = at[i + 1] - at[i];
                        float far = way.magnitude;
                        if (far < 1e-6f) continue;
                        var fix = way * ((far - link) / far * 0.5f);
                        if (i > 0) at[i] += fix;
                        at[i + 1] -= i > 0 ? fix : fix * 2f;
                    }
                }
                at[0] = a;
                if (clings) at[Points - 1] = b;
            }
            line.SetPositions(at);
            // Thick at the teeth, thin between them; what hangs has a drop at its end.
            float wide = thick * Mathf.Sqrt(Mathf.Clamp(first / Mathf.Max(0.01f, drawn), 0.12f, 1f)) * Mathf.Clamp01(dries * 3f);
            line.startWidth = Mathf.Lerp(wide, thick, 0.4f);
            line.endWidth = clings ? Mathf.Lerp(wide, thick, 0.4f) : thick * 1.5f * Mathf.Clamp01(dries * 3f);
        }
    }
}
