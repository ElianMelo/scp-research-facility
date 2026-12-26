using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A copy of the subject that can be stood anywhere: in the halls (HallStalker), on the walls (WallFigure)
/// and in the endings (EndingActor). Each subject is posed the way it moves, in one of its own clips with
/// its bones turned on top (SubjectRig): 939 swings its neck round and opens its jaw, 049 turns and tilts
/// its head as if examining whoever is watching, 106 lolls its head (or hangs upside down, as it does),
/// and 650 is in another pose each time it is seen. It is lit only by lights on the rendering layers it is
/// given, so with none of them on it is a hole in the dark; where a subject has eyes, two points of light
/// stay in the sockets.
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
    /// <summary>Degrees 939 rears up by on its hind legs (its body is too long to stand level in a small room).</summary>
    public float Rear { get; set; }
    /// <summary>Whether it moves while it is watched (650 never does).</summary>
    public bool Moves => Style != SubjectMotion.Style.Statue;

    public Animator Animator => animator;
    public SubjectRig Rig => rig;
    /// <summary>939's own body, which moves itself (EndingBeast). Null for the others.</summary>
    public EndingBeast Beast { get; private set; }
    /// <summary>Its clothes, where they are cloth (SCP-049). Null for the others.</summary>
    public SubjectCloak Cloak { get; private set; }
    /// <summary>The arms of whoever wears such clothes: they stay out of its body, and go where a scene puts them.</summary>
    public SubjectArms Arms { get; private set; }
    /// <summary>Feet that hold the floor, once it has been given them.</summary>
    public SubjectLegs Legs { get; private set; }

    readonly float yawOffset;
    readonly Quaternion tilt;
    readonly Renderer[] renderers;
    readonly Animator animator;
    readonly SubjectRig rig;
    readonly List<Renderer> glints = new List<Renderer>();
    bool hanging;
    float jaw01, lolling;

    // What it is found doing (one picked each time it is shown), and what it does as it comes at the lens.
    static readonly string[] Stands939 = { "Idle", "Listen" };
    static readonly string[] Stands049 = { "Idle", "StandFolded", "StandStiff", "BackTurned" };
    static readonly string[] Stands106 = { "StandOld", "StandDrag", "StandGrasp", "Creep" };
    static readonly string[] Stands650 = { "Pose01", "Pose02", "Pose03", "Pose05", "Pose06", "Pose07", "Pose08", "Pose09", "Pose10", "Pose12", "Pose13", "Pose14" };
    string last;

    StaringFigure(Transform root, SubjectMotion motion, float height)
    {
        Root = root;
        Style = motion != null ? motion.MotionStyle : SubjectMotion.Style.Walker;
        yawOffset = motion != null ? motion.YawOffset : 0f;
        tilt = motion != null ? motion.RestTilt : Quaternion.identity;
        Height = height;
        renderers = root.GetComponentsInChildren<Renderer>(true);
        animator = root.GetComponentInChildren<Animator>(true);
        rig = SubjectRig.Of(root, Quaternion.Euler(0f, root.eulerAngles.y - yawOffset, 0f) * Vector3.forward);
    }

    /// <summary>
    /// Copies the subject's model, without its behaviour, onto a layer of its own (so only one camera
    /// sees it), adding renderingLayers to its renderers (so one lamp lights only it).
    /// </summary>
    public static StaringFigure Copy(Transform subject, Transform parent, int layer, uint renderingLayers)
    {
        var motion = subject.GetComponent<SubjectMotion>();
        float height = motion != null ? motion.Height : 2f;
        if (subject.GetComponent<EndingBeast>() != null) return Of(motion, height, parent, layer, renderingLayers);
        // Built under an inactive holder, so none of the subject's scripts wake up in the copy.
        var holder = new GameObject("FigureHolder");
        holder.SetActive(false);
        holder.transform.SetParent(parent, false);
        var clone = Object.Instantiate(subject.gameObject, subject.position, subject.rotation, holder.transform);
        clone.name = subject.name + "_Stare";
        Strip(clone);
        // It is copied in the clothes of the one that wears them, and gets its own.
        SubjectCloak.Undress(clone.transform);
        foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in clone.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            // Only the lights it is meant for reach it: not the room's lamps, its ambient light or its sky.
            r.renderingLayerMask = renderingLayers;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }
        var figure = new StaringFigure(clone.transform, motion, height);
        figure.Darken();
        figure.FaceScale = figure.Style == SubjectMotion.Style.Prowler ? 1.35f : figure.Style == SubjectMotion.Style.Walker ? 1.1f : 1f;
        figure.AddGlints(layer);

        if (figure.animator != null)
        {
            figure.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            figure.animator.applyRootMotion = false;
        }
        clone.SetActive(false);
        clone.transform.SetParent(parent, true);
        Object.Destroy(holder);
        figure.Cloak = SubjectCloak.On(clone.transform);
        figure.Arms = SubjectArms.On(figure.Cloak);
        return figure;
    }

    /// <summary>Another of 939's bodies, made anew: one that is in the middle of something can't be copied.</summary>
    static StaringFigure Of(SubjectMotion motion, float height, Transform parent, int layer, uint renderingLayers)
    {
        var beast = EndingBeast.Make(parent, renderingLayers);
        foreach (var t in beast.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        return new StaringFigure(beast.transform, motion, height)
        {
            Beast = beast, Exposure = 1.5f, FaceScale = 1.35f,
        };
    }

    /// <summary>
    /// For one that is seen walking on a real floor: its feet hold it (SubjectLegs), and 939's neck swings. still: its
    /// hips stay where the clip has them.
    /// </summary>
    public void Walks(bool still = false)
    {
        if (Beast != null) { roams = true; return; }
        Legs = SubjectLegs.On(Root, animator, Style, still);
    }

    // 939 on its own feet, where it is seen on a real floor.
    bool roams, reared;

    /// <summary>What its feet do in what it is doing now.</summary>
    void Tread(string state)
    {
        doing = state;
        if (Legs != null) Legs.Doing = hanging ? SubjectLegs.Stance.Off : SubjectLegs.In(state);
    }

    string doing = "Idle";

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

    void Darken()
    {
        Darken(renderers);
        Exposure = Style switch
        {
            SubjectMotion.Style.Statue => 0.5f,
            SubjectMotion.Style.Phaser => 1f,
            SubjectMotion.Style.Walker => 0.55f,
            _ => 1.5f,
        };
    }

    /// <summary>Shuts out the scene's ambient light and reflections, so the unlit side of a model is black.</summary>
    public static void Darken(Renderer[] renderers)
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
            }
        }
    }

    /// <summary>
    /// Two points of light deep in the sockets of the subjects that have eyes: 049 behind its mask and
    /// 106. 939 is eyeless and 650 has no face at all, so they have none.
    /// </summary>
    void AddGlints(int layer)
    {
        if (rig == null || (Style != SubjectMotion.Style.Walker && Style != SubjectMotion.Style.Phaser)) return;
        var material = Resources.Load<Material>("HijackGlint");
        if (material == null) return;
        var (left, right) = rig.Eyes;
        foreach (var eye in new[] { left, right })
        {
            if (eye == null) continue;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Glint";
            go.layer = layer;
            // On the front of the eye, and carried round with it.
            go.transform.position = eye.position + rig.Gaze * EyeDepth;
            go.transform.localScale = Vector3.one * 0.0065f;
            go.transform.SetParent(eye, true);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glints.Add(r);
        }
    }

    /// <summary>Metres from the eye bone to the front of the eye.</summary>
    float EyeDepth => Style == SubjectMotion.Style.Walker ? 0.02f : 0.016f;

    /// <summary>Whether the points of light in its eyes show.</summary>
    public bool Glints
    {
        set { foreach (var g in glints) if (g != null) g.enabled = value; }
    }

    /// <summary>How large those points are, against what is seen from across a room. Small, they are a lamp's glint, high on the eye.</summary>
    public float GlintSize
    {
        set
        {
            foreach (var g in glints)
            {
                if (g == null) continue;
                var t = g.transform;
                float whole = 0.0065f / Mathf.Max(1e-4f, Mathf.Abs(t.parent.lossyScale.x));
                t.localScale = Vector3.one * whole * value;
                t.position = t.parent.position + rig.Gaze * EyeDepth + Vector3.up * (0.0045f * (1f - Mathf.Clamp01(value)));
            }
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
            lolling = Random.value < 0.5f ? -1f : 1f;
            if (Beast != null)
            {
                reared = false;
                if (!value) return;
                if (roams) Beast.Roam(Root.position, Root.forward);
                else Beast.Act(Stands939[Random.Range(0, Stands939.Length)], 0f, Random.value, 0.8f);
                return;
            }
            if (!value || animator == null || animator.runtimeAnimatorController == null) return;
            var stands = Style switch
            {
                SubjectMotion.Style.Prowler => Stands939,
                SubjectMotion.Style.Walker => Stands049,
                SubjectMotion.Style.Statue => Stands650,
                _ => Stands106,
            };
            string state = stands[Random.Range(0, stands.Length)];
            for (int i = 0; i < 4 && Style == SubjectMotion.Style.Statue && state == last; i++) state = stands[Random.Range(0, stands.Length)];
            last = state;
            // Slower than life, and out of step with the other copies. The statue is stopped dead.
            Play(state, Random.value, Moves ? 0.55f : 0f);
        }
    }

    bool Play(string state, float at, float speed)
    {
        if (Beast != null) { Beast.Act(state, 0f, at, speed); return true; }
        int hash = Animator.StringToHash(state);
        if (animator == null || !animator.HasState(0, hash)) return false;
        animator.speed = speed;
        animator.Play(hash, 0, at);
        animator.Update(0f);
        Tread(state);
        return true;
    }

    /// <summary>
    /// Has it do something of its own (walk, listen, reach) instead of how it was found standing.
    /// False if it has no such clip.
    /// </summary>
    public bool Perform(string state, float speed, float fade = 0.25f)
    {
        if (Beast != null)
        {
            if (!Beast.Shown) return false;
            Beast.Act(state == "Walking" ? "Stalk" : state, fade, 0f, speed);
            return true;
        }
        int hash = Animator.StringToHash(state);
        if (animator == null || !Root.gameObject.activeInHierarchy || !animator.HasState(0, hash)) return false;
        animator.speed = speed;
        if (fade > 0f) animator.CrossFadeInFixedTime(hash, fade);
        else { animator.Play(hash, 0, Random.value); animator.Update(0f); }
        Tread(state);
        return true;
    }

    /// <summary>It comes at the lens: arms out, or jaws first. The statue is only suddenly in another pose.</summary>
    public void Reach()
    {
        switch (Style)
        {
            case SubjectMotion.Style.Prowler: Play("Attack2", 0.12f, 1.6f); break;
            case SubjectMotion.Style.Walker: Play("Beckon", 0.1f, 1.7f); break;
            case SubjectMotion.Style.Phaser: Play("Attack", 0.12f, 1.5f); break;
            default: Play(Random.value < 0.5f ? "Pose13" : "Pose08", 0f, 0f); break;
        }
    }

    /// <summary>939 on its own feet, at a point and facing that way. Afterwards it is where it has gone to.</summary>
    public void Land(Vector3 point, Vector3 facing)
    {
        reared = false;
        Beast.Roam(point, facing);
    }

    /// <summary>939 is up on its hind legs.</summary>
    public bool Reared => reared;

    /// <summary>Stands it on the floor at a point, or (hanging) upside down from the ceiling there.</summary>
    public void Place(Vector3 point, bool hang = false)
    {
        if (roams)
        {
            if ((point - Beast.Spot).sqrMagnitude > 1e-4f) Land(point, Root.forward);
            return;
        }
        if (hanging != hang) { hanging = hang; Tread(doing); }
        Root.position = point;
    }

    /// <summary>Turns it to face a point (or away from it), leaning towards it (positive) or back.</summary>
    public void Face(Vector3 target, float lean = 0f, bool away = false)
    {
        var d = target - Root.position;
        d.y = 0f;
        if (Beast != null) { Bear(d); return; }
        if (d.sqrMagnitude < 1e-4f) d = Root.rotation * Vector3.forward;
        if (away) d = -d;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + yawOffset;
        var leanAxis = Quaternion.Euler(0f, -yawOffset, 0f) * Vector3.right;
        var rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(lean, leanAxis) * tilt;
        if (hanging) rotation = Quaternion.AngleAxis(180f, d.normalized) * rotation;
        Root.rotation = rotation;
    }

    /// <summary>939 turned to something, and up on its hind legs if it is to be reared (Rear).</summary>
    void Bear(Vector3 way)
    {
        bool up = Rear > 20f;
        if (roams)
        {
            // It steps round first, and gets up once it stands square to it.
            float off = Beast.Going || reared ? 0f : Beast.Turn(way, 95f, Time.deltaTime);
            if (Beast.Going) return;
            if (up && !reared && off < 9f) { reared = true; Beast.Act("Loom", 0.4f); }
            else if (!up && reared) { reared = false; Beast.Act("Idle", 0.6f); }
            return;
        }
        if (way.sqrMagnitude > 1e-4f) Root.rotation = Quaternion.LookRotation(way);
        if (up == reared) return;
        reared = up;
        // What is only ever seen reared is found so.
        Beast.Act(up ? "Loom" : "Idle", Rear > 60f ? 0f : 0.5f, up && Rear > 60f ? 2.6f : 0f);
    }

    /// <summary>
    /// Turns it to stare into a camera, posed its own way. weight eases the pose in; jaw opens 939's
    /// jaw (0 to 1). Its body faces the lens, or the way it is told to while its head, if its model
    /// can turn it, stays on the lens. Call it after the animation, every frame it is shown.
    /// </summary>
    public void Stare(Vector3 lens, float weight, float jaw = 0f, Vector3? facing = null)
    {
        var eye = lens;
        if (facing.HasValue) lens = Root.position + facing.Value * 5f;
        if (Beast != null)
        {
            Face(lens);
            Beast.Heed = eye;
            Beast.Heeding = 0.85f * weight;
            Beast.Bristle = 1f;
            Beast.Mouth.Open = Mathf.Lerp(0.16f, 0.62f, jaw);
            Beast.Mouth.Snarl = 0.2f + 0.6f * jaw;
            Beast.Mouth.Taste = 0.5f;
            return;
        }
        switch (Style)
        {
            case SubjectMotion.Style.Prowler:
                Face(lens, -Rear);
                rig?.Swing(eye, 0.85f * weight);
                jaw01 = Mathf.MoveTowards(jaw01, jaw, Time.deltaTime * 4f);
                rig?.Open(28f * jaw01);
                break;
            case SubjectMotion.Style.Walker:
                // It leans in with its head on one side, as if examining whoever is there.
                Face(lens, 9f * weight);
                rig?.Look(eye, weight, 68f, 22f * lolling);
                break;
            case SubjectMotion.Style.Phaser:
                Face(lens, hanging ? 0f : 6f * weight);
                rig?.Look(eye, weight, 85f, 14f * lolling);
                jaw01 = Mathf.MoveTowards(jaw01, jaw, Time.deltaTime * 3f);
                rig?.Open(24f * jaw01);
                break;
            default:
                Face(lens);
                rig?.Look(eye, weight, 75f);
                break;
        }
    }

    /// <summary>The middle of its trunk, which is often to be seen where its face isn't.</summary>
    public Vector3 ChestPoint()
    {
        if (Beast != null) return Beast.Chest;
        var bone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine) : null;
        return bone != null ? bone.position : Vector3.Lerp(HeadPoint(), Root.position, 0.3f);
    }

    /// <summary>Where its face is, for a camera to aim at.</summary>
    public Vector3 HeadPoint()
    {
        if (rig != null) return rig.Face;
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
