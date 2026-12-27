using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The subject, playing its part in an ending (Ending): a copy of its model that stands, walks and works where the
/// scene puts it, in its own clips, with its head, jaw and arms moved on top of them. Its feet hold the floor it
/// walks on, and a hand it puts out really arrives where it is wanted.
/// </summary>
public sealed class EndingActor
{
    readonly StaringFigure figure;
    readonly SubjectMotion motion;
    readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
    Vector3 forward = Vector3.forward, at, headAim, aimSpeed;
    float lean, headWeight, pace;
    bool hanging, frozen, aimed;
    string playing;

    public EndingActor(Transform subject, Transform stage, uint layers)
    {
        motion = subject.GetComponent<SubjectMotion>();
        figure = StaringFigure.Copy(subject, stage, 0, layers);
        figure.Glints = false;
        // The scene puts its hands and its head where they have to be: its hips are not moved again after that.
        figure.Walks(true);
        if (figure.Cloak != null) figure.Cloak.Close = true;
        foreach (var t in figure.Root.GetComponentsInChildren<Transform>(true))
        {
            string name = t.name;
            int colon = name.LastIndexOf(':');
            if (colon >= 0) name = name.Substring(colon + 1);
            if (!bones.ContainsKey(name)) bones[name] = t;
        }
    }

    public StaringFigure Figure => figure;
    public Transform Root => figure.Root;
    public SubjectRig Rig => figure.Rig;
    /// <summary>The arms of SCP-049, which has real ones (SubjectArms). Null for the others: Reach does for them.</summary>
    public SubjectArms Arms => figure.Arms;
    public Vector3 Head => figure.HeadPoint();
    public Vector3 At => at;
    public Vector3 Forward => forward;
    public float Height => figure.Height;

    public bool Shown
    {
        get => figure.Visible;
        set
        {
            if (figure.Visible == value) return;
            figure.Visible = value;
            playing = null;
            aimed = false;
            headWeight = 0f;
        }
    }

    /// <summary>The points of light in the eyes of those that have eyes.</summary>
    public bool Eyes { set => figure.Glints = value; }
    /// <summary>How large those points are: 1 across a room, a glint in a real eye from close by.</summary>
    public float EyeLight { set => figure.GlintSize = value; }

    /// <summary>Plays one of its clips from a point in it (0 to 1). fade 0 cuts to it.</summary>
    public void Act(string state, float from = 0f, float speed = 1f, float fade = 0.3f)
    {
        Shown = true;
        frozen = speed <= 0f;
        var animator = figure.Animator;
        if (animator == null) return;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return;
        animator.speed = frozen ? 0f : speed;
        if (fade <= 0f || playing == null || frozen)
        {
            animator.Play(hash, 0, from);
            animator.Update(0f);
            // Its clothes with it, before it is seen.
            if (figure.Cloak != null) figure.Cloak.Settle();
        }
        else if (playing != state) animator.CrossFadeInFixedTime(hash, fade);
        playing = state;
        if (figure.Legs != null) figure.Legs.Doing = hanging ? SubjectLegs.Stance.Off : SubjectLegs.In(state);
    }

    /// <summary>Stopped dead in a moment of a clip.</summary>
    public void Hold(string state, float moment = 0f) => Act(state, moment, 0f, 0f);

    /// <summary>Puts it on the floor there, facing that way.</summary>
    public void Stand(Vector3 point, Vector3 facing, float leaning = 0f)
    {
        hanging = false;
        at = point;
        facing.y = 0f;
        if (facing.sqrMagnitude > 1e-5f) forward = facing.normalized;
        lean = leaning;
        Set();
    }

    /// <summary>Hangs it by its feet from a height, facing that way.</summary>
    public void Hang(Vector3 feet, Vector3 facing)
    {
        Stand(feet, facing);
        hanging = true;
        Set();
    }

    public void Lean(float degrees) { lean = degrees; Set(); }

    void Set()
    {
        figure.Place(at, hanging);
        figure.Face(at + forward * 5f, lean);
    }

    /// <summary>
    /// One step of a walk to a place, turning into it, in a clip whose feet hold the floor at that speed. True once it
    /// is there. It goes on facing where it went.
    /// </summary>
    public bool Walk(Vector3 to, string gait, float speed, float turnRate = 150f, bool eased = false)
    {
        var d = to - at;
        d.y = 0f;
        if (d.magnitude < (eased ? 0.025f : 0.06f)) { pace = 0f; return true; }
        if (eased)
        {
            // Nobody is at full stride at once, or stops dead.
            pace = Mathf.Min(Mathf.MoveTowards(pace, speed, Time.deltaTime * 0.8f), Mathf.Sqrt(2f * 0.45f * d.magnitude) + 0.03f);
            speed = pace;
        }
        float stride = motion != null ? motion.StrideOf(gait) : 0f;
        float rate = stride > 0.05f ? Mathf.Max(eased ? 0.3f : 0f, speed / stride) : 1f;
        if (playing != gait) Act(gait, 0f, rate, eased ? 0.5f : 0.35f);
        else if (figure.Animator != null) figure.Animator.speed = rate;
        forward = Vector3.RotateTowards(forward, d.normalized, turnRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
        // It walks where it faces: it swings round into its way instead of sliding along it.
        float along = Mathf.Clamp01(Vector3.Dot(forward, d.normalized));
        at += d.normalized * Mathf.Min(d.magnitude, speed * along * Time.deltaTime);
        Set();
        return false;
    }

    /// <summary>Turns on the spot.</summary>
    public void Turn(Vector3 to, float rate = 120f)
    {
        var d = to - at;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-5f) return;
        forward = Vector3.RotateTowards(forward, d.normalized, rate * Mathf.Deg2Rad * Time.deltaTime, 0f);
        Set();
    }

    /// <summary>Moves it over the floor until its face is over a point (only sideways: its feet stay down).</summary>
    public void HeadOver(Vector3 point)
    {
        var d = point - Head;
        d.y = 0f;
        at += d;
        Set();
    }

    // ---------------------------------------------------------------- on top of the clip: after the animation, every frame

    /// <summary>Its head follows a point, turning to it in its own time. roll tips it to one side.</summary>
    public void Watch(Vector3 point, float weight, float time = 0.35f, float roll = 0f, float limit = 75f)
    {
        if (!aimed) { headAim = Head + forward; aimed = true; aimSpeed = Vector3.zero; }
        headAim = Vector3.SmoothDamp(headAim, point, ref aimSpeed, time * 0.5f);
        headWeight = Mathf.MoveTowards(headWeight, weight, Time.deltaTime / Mathf.Max(0.05f, time));
        Rewrite();
        if (Rig == null) return;
        if (figure.Style == SubjectMotion.Style.Prowler) Rig.Swing(headAim, headWeight);
        else Rig.Look(headAim, headWeight, limit, roll);
    }

    /// <summary>
    /// Bends it forward from the hips, the back following and the legs staying where they stand. Before anything else that
    /// is put on top of a clip in the frame.
    /// </summary>
    public void Stoop(float degrees, float sideways = 0f)
    {
        if (Mathf.Abs(degrees) < 0.01f && Mathf.Abs(sideways) < 0.01f) return;
        Rewrite();
        var axis = Vector3.Cross(Vector3.up, forward);
        Transform left = Bone("Thigh.L"), right = Bone("Thigh.R");
        var (l, r) = (left != null ? left.rotation : default, right != null ? right.rotation : default);
        void Bend(string bone, float share)
        {
            if (Bone(bone) is Transform t) t.rotation = Quaternion.AngleAxis(degrees * share, axis) * Quaternion.AngleAxis(-sideways * share, forward) * t.rotation;
        }
        Bend("Hips", 0.5f);
        if (left != null) left.rotation = l;
        if (right != null) right.rotation = r;
        Bend("Spine1", 0.24f);
        Bend("Spine2", 0.16f);
        Bend("Neck", 0.1f);
    }

    /// <summary>The middle of its chest, and the way up through it and out of it, as its back is bent now.</summary>
    public (Vector3 at, Vector3 up, Vector3 ahead) Chest
    {
        get
        {
            Transform low = Bone("Spine2"), high = Bone("Neck");
            if (low == null || high == null) return (at + Vector3.up * Height * 0.72f, Vector3.up, forward);
            var up = (high.position - low.position).normalized;
            return (Vector3.Lerp(low.position, high.position, 0.45f), up, Vector3.ProjectOnPlane(forward, up).normalized);
        }
    }

    /// <summary>
    /// It is alive: the breath in its back, and its weight going slowly from one foot to the other. much: 1 for one who
    /// stands and waits.
    /// </summary>
    public void Live(float much = 1f)
    {
        float t = Time.time;
        Stoop(0.7f * much * Mathf.Sin(t * 0.9f), 1.3f * much * Mathf.Sin(t * 0.47f + 1f));
        Rig?.Breathe(1.5f * much * Mathf.Sin(t * 1.35f));
    }

    public void Jaw(float degrees) => Rig?.Open(degrees);
    public void Tremble(float amount) => Rig?.Tremble(amount, 9f, 3.1f);

    /// <summary>A stopped animator writes nothing: its pose is put back before the bones are turned again.</summary>
    void Rewrite()
    {
        if (frozen && figure.Animator != null) figure.Animator.Update(0f);
    }

    public Transform Bone(string name) => bones.TryGetValue(name, out var t) ? t : null;

    public Vector3 Hand(bool right) => Bone(right ? "Hand.R" : "Hand.L") is Transform t ? t.position : Head;

    /// <summary>Puts a hand out to a point: the elbow drops, the wrist goes there, the fingers point the way they are told.</summary>
    public void Reach(bool right, Vector3 point, float weight, Vector3 fingers)
    {
        string side = right ? ".R" : ".L";
        var up = Bone("UpArm" + side);
        var fore = Bone("DownArm" + side);
        var hand = Bone("Hand" + side);
        if (up == null || fore == null || hand == null || weight <= 0.001f) return;
        float a = Vector3.Distance(up.position, fore.position), b = Vector3.Distance(fore.position, hand.position);
        var to = point - up.position;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.995f);
        var dir = to.normalized;
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        var pole = Vector3.down + Vector3.Cross(Vector3.up, forward) * (right ? 0.45f : -0.45f);
        var bend = Vector3.ProjectOnPlane(pole, dir).normalized;
        var elbow = up.position + dir * (cos * a) + bend * (Mathf.Sqrt(1f - cos * cos) * a);
        var wrist = up.position + dir * d;
        up.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fore.position - up.position, elbow - up.position), weight) * up.rotation;
        fore.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(hand.position - fore.position, wrist - fore.position), weight) * fore.rotation;
        var middle = Bone("Middle1" + side);
        if (middle != null) hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(middle.position - hand.position, fingers), weight) * hand.rotation;
    }
}
