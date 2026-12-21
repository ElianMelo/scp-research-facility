using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A copy of the subject that can be stood anywhere and turned to stare into one camera. The hijacked
/// feed (HijackFeed) shows one in each of its views, each looking into its own lens. Each subject is
/// posed the way it moves: 939 swings its neck round to the lens and opens its jaw, 049 tilts its head
/// as if examining whoever is watching, 106 leans back to look up (or hangs upside down from the
/// ceiling, as it does), and 650 simply stands facing it.
/// </summary>
public class StaringFigure
{
    public Transform Root { get; private set; }
    public SubjectMotion.Style Style { get; private set; }
    public float Height { get; private set; }
    /// <summary>How far its body reaches behind its root, in metres (939's tail end).</summary>
    public float ReachBack { get; private set; }

    readonly float yawOffset;
    readonly Quaternion tilt;
    readonly Renderer[] renderers;
    readonly Animator animator;
    bool hanging;
    float jaw01;

    // SCP-939: neck to head, and the jaw.
    Transform[] chain;
    Transform jaw;
    Quaternion jawRest;
    // SCP-049: the head's parts, posed round the head's centre.
    Transform[] headParts;
    Vector3[] headRestPos;
    Quaternion[] headRestRot;
    Vector3 headPivot;

    StaringFigure(Transform root, SubjectMotion motion, float height)
    {
        Root = root;
        Style = motion != null ? motion.MotionStyle : SubjectMotion.Style.Walker;
        yawOffset = motion != null ? motion.YawOffset : 0f;
        tilt = motion != null ? motion.RestTilt : Quaternion.identity;
        Height = height;
        renderers = root.GetComponentsInChildren<Renderer>(true);
        animator = root.GetComponentInChildren<Animator>(true);
    }

    /// <summary>
    /// Copies the subject's model, without its behaviour, onto a layer of its own (so only one camera
    /// sees it), adding renderingLayers to its renderers (so one lamp lights only it).
    /// </summary>
    public static StaringFigure Copy(Transform subject, Transform parent, int layer, uint renderingLayers)
    {
        var motion = subject.GetComponent<SubjectMotion>();
        float height = motion != null ? motion.Height : 2f;
        // Built under an inactive holder, so none of the subject's scripts wake up in the copy.
        var holder = new GameObject("FigureHolder");
        holder.SetActive(false);
        holder.transform.SetParent(parent, false);
        var clone = Object.Instantiate(subject.gameObject, subject.position, subject.rotation, holder.transform);
        clone.name = subject.name + "_Stare";
        Strip(clone);
        foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            r.renderingLayerMask |= renderingLayers;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }
        var figure = new StaringFigure(clone.transform, motion, height);
        figure.Measure(subject);
        if (figure.Style == SubjectMotion.Style.Prowler)
        {
            var neck1 = Find(clone.transform, "Neck1");
            var neck2 = Find(clone.transform, "Neck2");
            var head = Find(clone.transform, "Head");
            figure.chain = neck1 != null && neck2 != null && head != null ? new[] { neck1, neck2, head } : null;
            figure.jaw = Find(clone.transform, "Jaw");
            if (figure.jaw != null) figure.jawRest = figure.jaw.localRotation;
        }
        if (figure.Style == SubjectMotion.Style.Walker) figure.CaptureHead();

        if (figure.animator != null)
        {
            figure.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            figure.animator.applyRootMotion = false;
        }
        clone.SetActive(false);
        clone.transform.SetParent(parent, true);
        Object.Destroy(holder);
        return figure;
    }

    /// <summary>Removes everything but the model: its scripts, colliders, sounds, lights and effects.</summary>
    static void Strip(GameObject go)
    {
        // Last added first: a component is usually added after the ones it depends on.
        var scripts = go.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = scripts.Length - 1; i >= 0; i--) Object.DestroyImmediate(scripts[i]);
        foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(p);
        var rest = go.GetComponentsInChildren<Component>(true);
        for (int i = rest.Length - 1; i >= 0; i--)
        {
            var c = rest[i];
            if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer || c is Animator) continue;
            Object.DestroyImmediate(c);
        }
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    /// <summary>How far its body reaches behind its root, from the subject's bounds.</summary>
    void Measure(Transform subject)
    {
        float back = 0.3f;
        var behind = -(subject.rotation * Quaternion.Inverse(tilt) * Quaternion.Euler(0f, -yawOffset, 0f) * Vector3.forward);
        behind.y = 0f;
        behind = behind.sqrMagnitude > 1e-4f ? behind.normalized : Vector3.back;
        foreach (var r in subject.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, b.center.y, (i & 2) == 0 ? b.min.z : b.max.z);
                back = Mathf.Max(back, Vector3.Dot(corner - subject.position, behind));
            }
        }
        ReachBack = Mathf.Min(back, 3f);
    }

    /// <summary>049's head and eyes, and the centre of the head, in the copy's own space.</summary>
    void CaptureHead()
    {
        var parts = new List<Transform>();
        var bounds = new Bounds();
        bool any = false;
        foreach (var r in renderers)
        {
            string n = r.name.ToLowerInvariant();
            if (!n.Contains("head") && !n.Contains("eye")) continue;
            parts.Add(r.transform);
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!any) return;
        headParts = parts.ToArray();
        headPivot = Root.InverseTransformPoint(bounds.center);
        headRestPos = new Vector3[headParts.Length];
        headRestRot = new Quaternion[headParts.Length];
        for (int i = 0; i < headParts.Length; i++)
        {
            headRestPos[i] = Root.InverseTransformPoint(headParts[i].position);
            headRestRot[i] = Quaternion.Inverse(Root.rotation) * headParts[i].rotation;
        }
    }

    public bool Visible
    {
        get => Root.gameObject.activeSelf;
        set
        {
            if (Root.gameObject.activeSelf == value) return;
            Root.gameObject.SetActive(value);
            if (!value || animator == null || animator.runtimeAnimatorController == null) return;
            // Its own idle, out of step with the other copies.
            int idle = Animator.StringToHash("Idle");
            if (animator.HasState(0, idle)) animator.Play(idle, 0, Random.value);
        }
    }

    /// <summary>Stands it on the floor at a point, or (hanging) upside down from the ceiling there.</summary>
    public void Place(Vector3 point, bool hang = false)
    {
        hanging = hang;
        Root.position = point;
    }

    /// <summary>Turns it to face a point (or away from it), leaning towards it (positive) or back.</summary>
    public void Face(Vector3 target, float lean = 0f, bool away = false)
    {
        var d = target - Root.position;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) d = Root.rotation * Vector3.forward;
        if (away) d = -d;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
        var leanAxis = Quaternion.Euler(0f, -yawOffset, 0f) * Vector3.right;
        var rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(lean, leanAxis) * tilt;
        if (hanging) rotation = Quaternion.AngleAxis(180f, d.normalized) * rotation;
        Root.rotation = rotation;
    }

    /// <summary>
    /// Turns it to stare into a camera, posed its own way. weight eases the pose in; jaw opens 939's
    /// jaw (0 to 1). Call it after the animation, every frame it is shown.
    /// </summary>
    public void Stare(Vector3 lens, float weight, float jaw = 0f)
    {
        var head = HeadPoint();
        var to = lens - head;
        float elevation = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        switch (Style)
        {
            case SubjectMotion.Style.Prowler:
                Face(lens);
                AimChain(lens, 0.85f * weight);
                jaw01 = Mathf.MoveTowards(jaw01, jaw, Time.deltaTime * 2f);
                if (this.jaw != null) this.jaw.localRotation = jawRest * Quaternion.Euler(28f * jaw01, 0f, 0f);
                break;
            case SubjectMotion.Style.Walker:
                Face(lens, 9f * weight);
                PoseHead(lens, weight);
                break;
            case SubjectMotion.Style.Phaser:
                Face(lens, hanging ? 0f : -Mathf.Clamp(elevation * 0.6f, -12f, 24f) * weight);
                break;
            default:
                Face(lens);
                break;
        }
    }

    /// <summary>Swings 939's neck and head round so its head points at the target.</summary>
    void AimChain(Vector3 target, float weight)
    {
        if (chain == null || weight <= 0f) return;
        float[] share = { 0.4f, 0.5f, 1f };
        var head = chain[chain.Length - 1];
        for (int i = 0; i < chain.Length; i++)
        {
            var tip = head.position + (head.position - chain[Mathf.Max(0, chain.Length - 2)].position).normalized * 0.3f;
            var from = tip - chain[i].position;
            var to = target - chain[i].position;
            if (from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f) continue;
            var q = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), share[i] * weight);
            chain[i].rotation = q * chain[i].rotation;
        }
    }

    /// <summary>Tilts 049's head to one side and towards the target, as if examining whoever is there.</summary>
    void PoseHead(Vector3 target, float weight)
    {
        if (headParts == null) return;
        var pivot = Root.TransformPoint(headPivot);
        var face = target - pivot;
        float elevation = Mathf.Atan2(face.y, new Vector2(face.x, face.z).magnitude) * Mathf.Rad2Deg;
        face.y = 0f;
        face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
        var side = Vector3.Cross(Vector3.up, face);
        var r = Quaternion.AngleAxis(24f * weight, face) * Quaternion.AngleAxis(-Mathf.Clamp(elevation * 0.6f, -30f, 35f) * weight, side);
        for (int i = 0; i < headParts.Length; i++)
        {
            var rest = Root.TransformPoint(headRestPos[i]);
            headParts[i].position = pivot + r * (rest - pivot);
            headParts[i].rotation = r * Root.rotation * headRestRot[i];
        }
    }

    /// <summary>Where its face is, for a camera to aim at.</summary>
    public Vector3 HeadPoint()
    {
        if (chain != null)
        {
            // 939's head bone sits at the back of its skull; its jaws reach on past it.
            var head = chain[chain.Length - 1].position;
            return head + (head - chain[chain.Length - 2].position).normalized * 0.22f;
        }
        if (headParts != null) return Root.TransformPoint(headPivot);
        var b = new Bounds(Root.position, Vector3.zero);
        bool any = false;
        foreach (var r in renderers)
        {
            if (r == null || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) return Root.position + Vector3.up * (hanging ? -Height * 0.9f : Height * 0.9f);
        return hanging
            ? new Vector3(b.center.x, b.min.y + b.size.y * 0.12f, b.center.z)
            : new Vector3(b.center.x, b.max.y - b.size.y * 0.12f, b.center.z);
    }
}
