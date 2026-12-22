using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A copy of the subject that can be stood anywhere and turned to stare into one camera. The hijack
/// (HijackFeed) shows one in each of its views, each looking into its own lens. Each subject is posed
/// the way it moves: 939 swings its neck round to the lens and opens its jaw, 049 turns and tilts its
/// head as if examining whoever is watching, 106 leans back to look up (or hangs upside down, as it
/// does), and 650 simply stands facing it. It is lit only by lights on the hijack's own rendering
/// layer, so with none of them on it is a hole in the dark; where a subject has eyes, two points of
/// light stay in the sockets.
/// </summary>
public class StaringFigure
{
    public Transform Root { get; private set; }
    public SubjectMotion.Style Style { get; private set; }
    public float Height { get; private set; }
    /// <summary>How big its face is, against a human head: lenses stand off in proportion.</summary>
    public float FaceScale { get; private set; } = 1f;
    /// <summary>How brightly it has to be lit, against the others (939's skin is dark, 049's mask is pale).</summary>
    public float Exposure { get; private set; } = 1f;
    /// <summary>Whether it moves while it is watched (650 never does).</summary>
    public bool Moves => Style != SubjectMotion.Style.Statue;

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
    // SCP-106 and SCP-650, whose models are one mesh: the middle of the head in the model's space.
    Vector3? face;
    readonly List<Renderer> glints = new List<Renderer>();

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
            // Only the hijack's lights reach it: not the room's lamps, its ambient light or its sky.
            r.renderingLayerMask = renderingLayers;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }
        var figure = new StaringFigure(clone.transform, motion, height);
        figure.Darken();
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
        if (figure.Style == SubjectMotion.Style.Phaser) figure.face = new Vector3(0.004f, 0.89f, -0.1f);
        if (figure.Style == SubjectMotion.Style.Statue) figure.face = new Vector3(0.01f, 0.925f, -0.01f);
        figure.FaceScale = figure.Style == SubjectMotion.Style.Prowler ? 1.35f : 1f;
        figure.AddGlints(layer);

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

    /// <summary>
    /// Shuts out the scene's ambient light and reflections, so its unlit side is black, and gives 049's
    /// plain model the dark cloth and pale mask it has no textures for.
    /// </summary>
    void Darken()
    {
        var none = new MaterialPropertyBlock();
        none.CopySHCoefficientArraysFrom(new[] { new UnityEngine.Rendering.SphericalHarmonicsL2() });
        foreach (var r in renderers)
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.CustomProvided;
            r.SetPropertyBlock(none);
            foreach (var m in r.materials)
            {
                if (m == null) continue;
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                if (Style != SubjectMotion.Style.Walker || !m.HasProperty("_BaseColor")) continue;
                bool mask = r.name.ToLowerInvariant().Contains("head");
                m.SetColor("_BaseColor", mask ? new Color(0.62f, 0.56f, 0.46f) : new Color(0.1f, 0.1f, 0.11f));
                m.SetFloat("_Smoothness", mask ? 0.45f : 0.3f);
            }
        }
        Exposure = Style switch
        {
            SubjectMotion.Style.Statue => 0.5f,
            SubjectMotion.Style.Phaser => 1f,
            SubjectMotion.Style.Walker => 0.75f,
            _ => 1.5f,
        };
    }

    /// <summary>
    /// Two points of light deep in the sockets of the subjects that have eyes: 049 behind its mask and
    /// 106. 939 is eyeless and 650 has no face at all, so they have none.
    /// </summary>
    void AddGlints(int layer)
    {
        Vector3[] at;
        Transform parent = Root;
        if (Style == SubjectMotion.Style.Walker)
        {
            at = new[] { new Vector3(-0.027f, 1.806f, 0.086f), new Vector3(0.027f, 1.806f, 0.086f) };
            if (headParts != null) parent = headParts[0];
        }
        else if (Style == SubjectMotion.Style.Phaser) at = new[] { new Vector3(-0.017f, 0.897f, -0.13f), new Vector3(0.027f, 0.897f, -0.125f) };
        else return;
        var material = Resources.Load<Material>("HijackGlint");
        if (material == null) return;
        foreach (var p in at)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Glint";
            go.layer = layer;
            go.transform.position = Root.TransformPoint(p);
            go.transform.localScale = Vector3.one * 0.0065f;
            go.transform.SetParent(parent, true);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glints.Add(r);
        }
    }

    /// <summary>Whether the points of light in its eyes show.</summary>
    public bool Glints
    {
        set { foreach (var g in glints) if (g != null) g.enabled = value; }
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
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
            jaw01 = 0f;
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
    /// jaw (0 to 1). Its body faces the lens, or the way it is told to while its head, if its model
    /// can turn it, stays on the lens. Call it after the animation, every frame it is shown.
    /// </summary>
    public void Stare(Vector3 lens, float weight, float jaw = 0f, Vector3? facing = null)
    {
        var eye = lens;
        float turn = 0f;
        if (facing.HasValue)
        {
            lens = Root.position + facing.Value * 5f;
            var flat = eye - Root.position;
            flat.y = 0f;
            turn = Vector3.SignedAngle(facing.Value, flat, Vector3.up);
        }
        var head = HeadPoint();
        var to = lens - head;
        float elevation = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        switch (Style)
        {
            case SubjectMotion.Style.Prowler:
                Face(lens);
                AimChain(eye, 0.85f * weight);
                jaw01 = Mathf.MoveTowards(jaw01, jaw, Time.deltaTime * 4f);
                if (this.jaw != null) this.jaw.localRotation = jawRest * Quaternion.Euler(28f * jaw01, 0f, 0f);
                break;
            case SubjectMotion.Style.Walker:
                Face(lens, 9f * weight);
                PoseHead(eye, weight, turn);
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
    void PoseHead(Vector3 target, float weight, float turn)
    {
        if (headParts == null) return;
        var pivot = Root.TransformPoint(headPivot);
        var face = target - pivot;
        float elevation = Mathf.Atan2(face.y, new Vector2(face.x, face.z).magnitude) * Mathf.Rad2Deg;
        face.y = 0f;
        face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
        var side = Vector3.Cross(Vector3.up, face);
        // As far round as a neck goes under the hood.
        float yaw = Mathf.Clamp(turn, -50f, 50f) * weight;
        var r = Quaternion.AngleAxis(24f * weight, face) * Quaternion.AngleAxis(-Mathf.Clamp(elevation * 0.6f, -30f, 35f) * weight, side)
            * Quaternion.AngleAxis(yaw, Vector3.up);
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
        if (face.HasValue) return Root.TransformPoint(face.Value);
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
