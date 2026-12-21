using UnityEngine;

/// <summary>
/// The end of a lost containment, on the CCTV feed. The picture drops out, and when it comes back
/// the subject is standing right in front of the camera, looking up into it; the camera closes in on
/// its face until the signal dies. Each subject in its own way: 939's head swings up to the lens and
/// its jaw opens, 049 tilts its head as if examining whoever is watching, 650 is simply nearer each
/// time the picture drops, 106 rises out of the floor and leans in. The operator is pulled in to the
/// monitor and can't let go of it.
/// </summary>
public class CloseUpStare : MonoBehaviour
{
    public static CloseUpStare Current { get; private set; }

    ExperimentController experiment;
    Camera feed;
    CctvFeedCamera cctv;
    Transform subject;
    SubjectMotion motion;
    SubjectMotion.Style style;
    Animator animator;
    Renderer[] renderers;
    float duration, t;
    float yawOffset, groundY, height;
    Quaternion tilt = Quaternion.identity;
    Vector3 forward;
    float distance;
    /// <summary>650 only: how far above the floor it stands, higher at each jump until its face is at the lens.</summary>
    float lift;
    int jumps;
    float cutUntil;

    // SCP-939: neck to head, and the jaw.
    Transform[] chain;
    Transform jaw;
    Quaternion jawRest;
    // SCP-049: the head's parts, posed round the head's centre.
    Transform[] headParts;
    Vector3[] headRestPos;
    Quaternion[] headRestRot;
    Vector3 headPivot;

    float baseFov;
    Quaternion baseRotation;

    /// <summary>0 to 1 through the close-up.</summary>
    public float Progress => duration > 0f ? Mathf.Clamp01(t / duration) : 1f;
    /// <summary>The picture is cut (black) now: at the start, between 650's moves and once the signal is lost.</summary>
    public bool Cut => t < 0.45f || Time.time < cutUntil || t > duration - 0.5f;
    /// <summary>How badly the picture breaks up, 0 to 1.</summary>
    public float Noise => t > duration - 1.4f ? 1f : Mathf.Lerp(0.12f, 0.55f, Progress);

    public static CloseUpStare Begin(ExperimentController e, float seconds)
    {
        if (Current != null) return Current;
        var go = new GameObject("CloseUpStare");
        Current = go.AddComponent<CloseUpStare>();
        Current.Setup(e, seconds);
        return Current;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void Setup(ExperimentController e, float seconds)
    {
        experiment = e;
        duration = seconds;
        cctv = e.FeedCamera;
        feed = cctv != null ? cctv.GetComponent<Camera>() : null;
        subject = e.Subject;
        var op = FindFirstObjectByType<OperatorInteraction>();
        if (op != null) op.Lock(true);
        if (feed == null || subject == null) { enabled = false; return; }

        baseFov = feed.fieldOfView;
        baseRotation = feed.transform.rotation;
        motion = subject.GetComponent<SubjectMotion>();
        style = motion != null ? motion.MotionStyle : SubjectMotion.Style.Walker;
        groundY = motion != null ? motion.GroundY : subject.position.y;
        yawOffset = motion != null ? motion.YawOffset : 0f;
        tilt = motion != null ? motion.RestTilt : Quaternion.identity;
        height = motion != null ? motion.Height : 2f;
        animator = motion != null ? motion.Animator : subject.GetComponentInChildren<Animator>();
        if (motion != null) motion.enabled = false;
        renderers = subject.GetComponentsInChildren<Renderer>();
        foreach (var r in renderers) r.enabled = true;

        forward = feed.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        distance = style switch
        {
            SubjectMotion.Style.Prowler => 1.35f,
            SubjectMotion.Style.Statue => 1.7f,
            SubjectMotion.Style.Phaser => 1.4f,
            _ => 1.5f,
        };

        if (style == SubjectMotion.Style.Prowler)
        {
            var neck1 = Find(subject, "Neck1");
            var neck2 = Find(subject, "Neck2");
            var head = Find(subject, "Head");
            chain = neck1 != null && neck2 != null && head != null ? new[] { neck1, neck2, head } : null;
            jaw = Find(subject, "Jaw");
            if (jaw != null) jawRest = jaw.localRotation;
            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime("Idle", 0.1f);
            }
        }
        if (style == SubjectMotion.Style.Walker) CaptureHead();
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    /// <summary>049's head and eyes, and the centre of the head, in the subject's own space.</summary>
    void CaptureHead()
    {
        var parts = new System.Collections.Generic.List<Transform>();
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
        headPivot = subject.InverseTransformPoint(bounds.center);
        headRestPos = new Vector3[headParts.Length];
        headRestRot = new Quaternion[headParts.Length];
        for (int i = 0; i < headParts.Length; i++)
        {
            headRestPos[i] = subject.InverseTransformPoint(headParts[i].position);
            headRestRot[i] = Quaternion.Inverse(subject.rotation) * headParts[i].rotation;
        }
    }

    void Update()
    {
        t += Time.deltaTime;
        if (cctv != null)
        {
            // Every frame shown while it closes in, then the signal breaks up and dies.
            bool dying = t > duration - 1.4f;
            cctv.DropChance = dying ? 0.35f : 0f;
            cctv.FramesPerSecond = dying ? 6f : 12f;
            if (experiment.Screen != null) experiment.Screen.FeedFps = cctv.FramesPerSecond;
        }

        // It is there when the picture comes back.
        if (t >= 0.2f && t - Time.deltaTime < 0.2f) Place();
        // 650 is never seen moving: it is nearer each time the picture drops, and higher, until its
        // face is level with the lens (the camera hangs high in the corner; its eyes are not).
        if (style == SubjectMotion.Style.Statue && jumps < 2 && t > 0.45f + (jumps + 1) * (duration - 2f) / 3.2f)
        {
            jumps++;
            distance -= 0.42f;
            float faceLevel = Mathf.Max(0f, feed.transform.position.y - 0.12f - (groundY + height * 0.92f));
            lift = faceLevel * (jumps == 1 ? 0.45f : 1f);
            cutUntil = Time.time + 0.14f;
            Place();
        }
    }

    void Place()
    {
        var cam = feed.transform.position;
        var spot = cam + forward * distance;
        spot.y = groundY + lift;
        subject.position = spot;
        Face();
    }

    void Face(float lean = 0f)
    {
        var d = feed.transform.position - subject.position;
        d.y = 0f;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
        var leanAxis = Quaternion.Euler(0f, -yawOffset, 0f) * Vector3.right;
        subject.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(lean, leanAxis) * tilt;
    }

    void LateUpdate()
    {
        if (t < 0.2f) return;
        float u = t - 0.2f;
        switch (style)
        {
            case SubjectMotion.Style.Phaser:
            {
                // Rises out of the floor, then on up towards the lens the way it climbs walls, leaning
                // back so its face is turned up to the camera hung high in the corner.
                float rise = Mathf.Clamp01(u / 2.2f);
                rise = 1f - (1f - rise) * (1f - rise);
                float climb = Mathf.SmoothStep(0f, 1f, (u - 2.2f) / Mathf.Max(1f, duration - 3.6f));
                float faceLevel = Mathf.Max(0f, feed.transform.position.y - 0.3f - (groundY + height * 0.92f));
                var p = subject.position;
                subject.position = new Vector3(p.x, groundY - (1f - rise) * (height + 0.1f) + climb * faceLevel, p.z);
                Face(-Mathf.SmoothStep(0f, 20f, (u - 1.6f) / 2.5f));
                break;
            }
            case SubjectMotion.Style.Walker:
                Face(Mathf.SmoothStep(0f, 9f, (u - 1f) / 4f));
                PoseHead(Mathf.SmoothStep(0f, 1f, (u - 0.8f) / 3f));
                break;
            case SubjectMotion.Style.Prowler:
                Face();
                AimChain(Mathf.SmoothStep(0f, 0.85f, u / 1.2f));
                if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(Mathf.SmoothStep(0f, 28f, (u - 2.5f) / 2f), 0f, 0f);
                break;
            default:
                Face();
                break;
        }
        Zoom(u);
    }

    /// <summary>Swings 939's neck and head round so its head points at the camera.</summary>
    void AimChain(float weight)
    {
        if (chain == null || weight <= 0f) return;
        var target = feed.transform.position;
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

    /// <summary>Tilts 049's head to one side and up towards the lens, as if examining whoever watches.</summary>
    void PoseHead(float weight)
    {
        if (headParts == null) return;
        var pivot = subject.TransformPoint(headPivot);
        var face = feed.transform.position - pivot;
        float elevation = Mathf.Atan2(face.y, new Vector2(face.x, face.z).magnitude) * Mathf.Rad2Deg;
        face.y = 0f;
        face = face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward;
        var side = Vector3.Cross(Vector3.up, face);
        var r = Quaternion.AngleAxis(24f * weight, face) * Quaternion.AngleAxis(-Mathf.Min(35f, elevation * 0.6f) * weight, side);
        for (int i = 0; i < headParts.Length; i++)
        {
            var rest = subject.TransformPoint(headRestPos[i]);
            headParts[i].position = pivot + r * (rest - pivot);
            headParts[i].rotation = r * subject.rotation * headRestRot[i];
        }
    }

    /// <summary>The camera turns to the face and closes in on it.</summary>
    void Zoom(float u)
    {
        var headPoint = HeadPoint();
        var cam = feed.transform.position;
        float d = Vector3.Distance(cam, headPoint);
        float targetFov = Mathf.Clamp(2f * Mathf.Atan(0.42f / Mathf.Max(0.3f, d)) * Mathf.Rad2Deg, 12f, 32f);
        float k = Mathf.SmoothStep(0f, 1f, u / Mathf.Max(1f, duration - 1.6f));
        feed.fieldOfView = Mathf.Lerp(baseFov, targetFov, k * k);
        var look = Quaternion.LookRotation(headPoint - cam, Vector3.up);
        feed.transform.rotation = Quaternion.Slerp(baseRotation, look, Mathf.SmoothStep(0f, 1f, u / 1.4f));
    }

    Vector3 HeadPoint()
    {
        if (chain != null) return chain[chain.Length - 1].position;
        if (headParts != null) return subject.TransformPoint(headPivot);
        var b = new Bounds(subject.position, Vector3.zero);
        bool any = false;
        foreach (var r in renderers)
        {
            if (r == null || !r.enabled) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return new Vector3(b.center.x, b.max.y - b.size.y * 0.12f, b.center.z);
    }
}
