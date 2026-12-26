using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The bones of a subject's model that are moved on top of its animation clips: it turns its head to
/// something, breathes, shakes and opens its jaw. SubjectMotion uses it in the chamber and
/// StaringFigure in the halls and the endings, always after the animator has written the frame's pose.
/// It finds the bones by name, so it works for any of the rigs: 939's long neck, the baked humanoids
/// of 049 and 106, and 650's.
/// </summary>
public sealed class SubjectRig
{
    public Transform Head { get; }
    public Transform Hips { get; }

    readonly Transform root;
    readonly Transform[] chain;      // chest to head, each taking a share of a turn
    readonly float[] share;
    readonly Transform[] spine;
    readonly Transform[] arms;
    readonly Transform jaw, leftEye, rightEye;
    readonly Vector3 ahead;          // the way the face points, in the head bone's space
    readonly Vector3 crown;          // up through the head, in the head bone's space
    readonly Vector3 forward, up;    // the model's own, in the root's space
    readonly bool beast;
    float scale = 1f;

    /// <summary>The rig of a model standing upright and facing a direction, or null if it has no head bone.</summary>
    public static SubjectRig Of(Transform root, Vector3 facing)
    {
        var bones = new Dictionary<string, Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            var name = t.name;
            int colon = name.LastIndexOf(':');
            if (colon >= 0) name = name.Substring(colon + 1);
            if (!bones.ContainsKey(name)) bones[name] = t;
        }
        return bones.ContainsKey("Head") ? new SubjectRig(root, bones, facing) : null;
    }

    SubjectRig(Transform model, Dictionary<string, Transform> bones, Vector3 facing)
    {
        Transform Bone(params string[] names)
        {
            foreach (var n in names) if (bones.TryGetValue(n, out var t)) return t;
            return null;
        }
        root = model;
        Head = Bone("Head");
        Hips = Bone("Hips");
        jaw = Bone("Jaw");
        leftEye = Bone("Eye.L");
        rightEye = Bone("Eye.R");
        beast = bones.ContainsKey("Neck2");
        var links = new List<Transform>();
        var shares = new List<float>();
        void Link(Transform t, float s) { if (t != null) { links.Add(t); shares.Add(s); } }
        if (beast) { Link(Bone("Neck1"), 0.4f); Link(Bone("Neck2"), 0.5f); Link(Head, 1f); }
        else { Link(Bone("Spine2"), 0.16f); Link(Bone("Neck"), 0.34f); Link(Head, 0.5f); }
        chain = links.ToArray();
        share = shares.ToArray();
        spine = Some(Bone("Spine1"), Bone("Spine2"), beast ? Bone("Spine3") : null);
        arms = Some(Bone("UpArm.L", "LeftArm"), Bone("UpArm.R", "RightArm"));

        facing.y = 0f;
        facing = facing.sqrMagnitude > 1e-6f ? facing.normalized : root.forward;
        forward = root.InverseTransformDirection(facing);
        up = root.InverseTransformDirection(Vector3.up);
        scale = Mathf.Abs(root.lossyScale.y);
        // As the mesh was bound, whatever the animator has done with the bones since.
        var rest = BindRotation(Head) ?? Head.rotation;
        ahead = Quaternion.Inverse(rest) * facing;
        crown = Quaternion.Inverse(rest) * Vector3.up;
    }

    static Transform[] Some(params Transform[] bones)
    {
        var found = new List<Transform>();
        foreach (var b in bones) if (b != null) found.Add(b);
        return found.ToArray();
    }

    /// <summary>A bone's rotation in the world when the mesh was bound to it, for the model as it stands now.</summary>
    Quaternion? BindRotation(Transform bone)
    {
        foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null) continue;
            var bones = skin.bones;
            var poses = skin.sharedMesh.bindposes;
            for (int i = 0; i < bones.Length && i < poses.Length; i++)
                if (bones[i] == bone) return skin.transform.rotation * poses[i].inverse.rotation;
        }
        return null;
    }

    /// <summary>The way the body faces and the way up through it, as the model stands now.</summary>
    public Vector3 Forward => root.TransformDirection(forward);
    public Vector3 Up => root.TransformDirection(up);

    /// <summary>The middle of its face: between its eyes, where it has them.</summary>
    public Vector3 Face
    {
        get
        {
            if (beast) return Head.position + (Head.position - chain[1].position).normalized * 0.22f;
            if (leftEye != null && rightEye != null) return (leftEye.position + rightEye.position) * 0.5f;
            return Head.position + Head.rotation * (crown * 0.1f + ahead * 0.05f) * scale;
        }
    }

    /// <summary>The bones its eyes are on, if it has any.</summary>
    public (Transform left, Transform right) Eyes => (leftEye, rightEye);
    /// <summary>The way its face points now.</summary>
    public Vector3 Gaze => Head.rotation * ahead;

    /// <summary>
    /// Turns the head to a point, the neck and chest going with it: as far as limit degrees from the way
    /// the body faces, by weight, tilted to one side by roll.
    /// </summary>
    public void Look(Vector3 target, float weight, float limit, float roll = 0f)
    {
        if (weight <= 0.001f || chain.Length == 0) return;
        var body = Forward;
        var upward = Up;
        var to = target - Face;
        if (to.sqrMagnitude < 1e-6f) return;
        // No further round than a neck goes.
        var allowed = Vector3.RotateTowards(body, to.normalized, limit * Mathf.Deg2Rad, 0f);
        if (beast) { Swing(chain[0].position + allowed * Mathf.Max(1f, to.magnitude), weight); return; }

        var now = Gaze;
        if (Vector3.Cross(now, upward).sqrMagnitude < 1e-4f || Vector3.Cross(allowed, upward).sqrMagnitude < 1e-4f) return;
        var turn = Quaternion.LookRotation(allowed, upward) * Quaternion.Inverse(Quaternion.LookRotation(now, upward));
        for (int i = 0; i < chain.Length; i++)
            chain[i].rotation = Quaternion.Slerp(Quaternion.identity, turn, share[i] * weight) * chain[i].rotation;
        if (Mathf.Abs(roll) > 0.01f) Head.rotation = Quaternion.AngleAxis(roll * weight, Gaze) * Head.rotation;
    }

    /// <summary>Swings a long neck round link by link, so the head at its end points at the target.</summary>
    public void Swing(Vector3 target, float weight)
    {
        for (int i = 0; i < chain.Length; i++)
        {
            var tip = Head.position + (Head.position - chain[Mathf.Max(0, chain.Length - 2)].position).normalized * 0.3f;
            var from = tip - chain[i].position;
            var to = target - chain[i].position;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) continue;
            chain[i].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), share[i] * weight) * chain[i].rotation;
        }
    }

    /// <summary>
    /// How it carries itself, on top of the clip and before it looks at anything: bent forward, over to its left, and
    /// turned to its left at the shoulders, each in degrees. The hips and the feet stay where they are.
    /// </summary>
    public void Bear(float bent, float over, float round)
    {
        if (spine.Length == 0) return;
        Vector3 fore = Forward, upward = Up, side = Vector3.Cross(upward, fore);
        var part = Quaternion.Slerp(Quaternion.identity,
            Quaternion.AngleAxis(-round, upward) * Quaternion.AngleAxis(over, fore) * Quaternion.AngleAxis(bent, side), 1f / spine.Length);
        foreach (var bone in spine) bone.rotation = part * bone.rotation;
    }

    /// <summary>The chest rising and falling: degrees the back opens by (negative as it breathes out).</summary>
    public void Breathe(float degrees)
    {
        if (spine.Length == 0) return;
        var side = Vector3.Cross(Up, Forward);
        var lift = Quaternion.AngleAxis(-degrees, side);
        spine[spine.Length - 1].rotation = lift * spine[spine.Length - 1].rotation;
        // The head stays level: a breath is in the ribs.
        Head.rotation = Quaternion.Inverse(lift) * Head.rotation;
    }

    /// <summary>A shudder through the back, arms and head, amount degrees at most.</summary>
    public void Tremble(float amount, float rate, float seed)
    {
        if (amount <= 0.01f) return;
        float t = Time.time * rate;
        Quaternion Shake(float s, float size) => Quaternion.Euler(
            (Mathf.PerlinNoise(t, seed + s) - 0.5f) * 2f * size, (Mathf.PerlinNoise(seed + s, t) - 0.5f) * 2f * size, (Mathf.PerlinNoise(t + 9f, seed + s) - 0.5f) * 2f * size);
        for (int i = 0; i < spine.Length; i++) spine[i].rotation = Shake(i, amount * 0.5f) * spine[i].rotation;
        for (int i = 0; i < arms.Length; i++) arms[i].rotation = Shake(7f + i, amount) * arms[i].rotation;
        Head.rotation = Shake(13f, amount * 0.8f) * Head.rotation;
    }

    /// <summary>Drops the jaw by some degrees from where the clip has it.</summary>
    public void Open(float degrees)
    {
        if (jaw == null || degrees <= 0.01f) return;
        var side = Vector3.Cross(Head.rotation * crown, Gaze);
        jaw.rotation = Quaternion.AngleAxis(degrees, side) * jaw.rotation;
    }
}
