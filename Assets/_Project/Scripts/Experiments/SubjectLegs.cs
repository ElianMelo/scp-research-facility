using System.Collections.Generic;
using UnityEngine;
#if FIMPOSSIBLE
using FIMSpace.FProceduralAnimation;
#endif

/// <summary>
/// Feet that hold the floor, for the subjects that walk on two legs (SCP-049, SCP-106 and the cured). A foot that has
/// come down stays where it came down until it is lifted, and whoever turns on the spot steps round instead of being
/// turned like a figure on a stand. It goes over whatever clip is playing, last of all, and from the hips down only.
///
/// The work is FImpossible Creations' Legs Animator, a bought package in Assets/_Licensed, which git ignores. Without
/// it (no FIMPOSSIBLE, see FImpossibleSetup) nobody gets any: On returns null and the clips are all there is.
/// </summary>
[DefaultExecutionOrder(6)]
public sealed class SubjectLegs :
#if FIMPOSSIBLE
    LegsAnimator
#else
    MonoBehaviour
#endif
{
    /// <summary>What the body is doing with its feet.</summary>
    public enum Stance
    {
        /// <summary>They stay where they are; one that is left behind takes a step.</summary>
        Stands,
        /// <summary>They go as the clip has them, and hold for as long as it has them down.</summary>
        Steps,
        /// <summary>They are the clip's alone: it lies, hangs or goes through the floor.</summary>
        Off,
    }

    public Stance Doing { get; set; } = Stance.Stands;

    /// <summary>What it does with its feet in one of its clips.</summary>
    public static Stance In(string clip) =>
        clip.Contains("Emerge") || clip.Contains("Despawn") ? Stance.Off : clip.StartsWith("Stand") || clip.StartsWith("Idle") ? Stance.Stands : Stance.Steps;

#if FIMPOSSIBLE
    const float Fade = 0.22f;
    /// <summary>Further than that in one frame it hasn't walked (metres).</summary>
    const float Leap = 0.35f;
    /// <summary>How far its knees are bent as it is measured (degrees).</summary>
    const float Bend = 10f;

    Vector3 was, heading;
    float speed;
    bool leapt;

    /// <summary>
    /// Gives a body its legs. still: its hips stay where the clip has them, for a scene that has put its hands
    /// somewhere. null for one that has no legs of that kind (SCP-939), or is never to be seen moving (SCP-650).
    /// </summary>
    public static SubjectLegs On(Transform body, Animator animator, SubjectMotion.Style style, bool still = false)
    {
        if (style != SubjectMotion.Style.Walker && style != SubjectMotion.Style.Phaser) return null;
        // The old man drags them.
        float seconds = style == SubjectMotion.Style.Walker ? 0.4f : 0.46f;
        if (body == null || animator == null || animator.avatar == null || !animator.isHuman) return null;
        Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
        var hips = Bone(HumanBodyBones.Hips);
        if (hips == null || Bone(HumanBodyBones.LeftFoot) == null || Bone(HumanBodyBones.RightFoot) == null) return null;

        var legs = body.gameObject.AddComponent<SubjectLegs>();
        // Its base is what it is on.
        legs.Hips = hips;
        // The floor is where its own feet stand: the chambers' floors have no colliders, and the halls' are flat.
        legs.RaycastStyle = ERaycastStyle.NoRaycasting;
        // The clip writes every bone of theirs in every frame.
        legs.Calibrate = ECalibrateMode.None;
        legs.Leg(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot), ELegSide.Left, 1);
        legs.Leg(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot), ELegSide.Right, 0);

        legs.GlueMode = EGlueMode.Idle;
        legs.GlueRangeThreshold = 0.3f;
        legs.AllowGlueDrag = 0.8f;
        legs.SwingHelper = 0.3f;
        legs.UnglueOn = 24f;
        legs.LimitFeetYaw = 40f;
        legs.IsMovingFadeSpeed = 0.7f;
        var step = legs.LegAnimatingSettings;
        step.RefreshDefaultCurves();
        step.StepMoveDuration = seconds;
        step.MinFootRaise = 0.05f;
        step.MaxFootRaise = 0.2f;
        step.AllowSpeedups = 0.6f;
        // The other foot lifts as soon as this one is all but down.
        step.AllowDetachBefore = 0.85f;
        // It shifts its weight on to the foot that stands.
        legs.UseHips = !still;
        legs.StabilizeCenterOfMass = 0.35f;
        legs.StabilizeOnIsMoving = 0.1f;
        legs.PushHipsOnLegMove = 0.08f;
        legs.MotionInfluence.AxisMotionInfluence = Vector3.zero;

        legs.Measure(animator);
        legs.was = body.position;
        return legs;
    }

    void Leg(Transform thigh, Transform shin, Transform foot, ELegSide side, int other) =>
        Legs.Add(new Leg { Owner = this, BoneStart = thigh, BoneMid = shin, BoneEnd = foot, Side = side, OppositeLegIndex = other });

    /// <summary>It is measured as its avatar was made, upright with its feet flat, whatever it is doing just now.</summary>
    void Measure(Animator animator)
    {
        var bones = new Dictionary<string, Transform>();
        foreach (var t in animator.GetComponentsInChildren<Transform>(true)) if (t != animator.transform && !bones.ContainsKey(t.name)) bones[t.name] = t;
        var now = new List<(Transform bone, Vector3 at, Quaternion turn)>();
        foreach (var b in animator.avatar.humanDescription.skeleton)
        {
            if (!bones.TryGetValue(b.name, out var t)) continue;
            now.Add((t, t.localPosition, t.localRotation));
            t.localPosition = b.position;
            t.localRotation = b.rotation;
        }
        Finders_RefreshAllLegsAnkleAxes();
        // Which way its knees go is taken from this pose too, and an avatar's are straight, or a hair past it.
        foreach (var leg in Legs)
        {
            var flat = leg.BoneEnd.rotation;
            leg.BoneStart.rotation = Quaternion.AngleAxis(-Bend, BaseTransform.right) * leg.BoneStart.rotation;
            leg.BoneMid.rotation = Quaternion.AngleAxis(2f * Bend, BaseTransform.right) * leg.BoneMid.rotation;
            leg.BoneEnd.rotation = flat;
        }
        Initialize();
        foreach (var (bone, at, turn) in now) { bone.localPosition = at; bone.localRotation = turn; }
    }

    // It has been measured already, and must not be again in whatever pose it starts in.
    void Start() => _started = true;

    /// <summary>It was put somewhere else: its feet are there at once.</summary>
    public void Reset(Vector3 at)
    {
        was = at;
        speed = 0f;
        foreach (var leg in Legs)
        {
            leg.Glue_Reset(true);
            leg.G_InstantReglue = true;
        }
    }

    bool Leapt => Vector3.ProjectOnPlane(BaseTransform.position - was, Vector3.up).magnitude > Leap;

    // Whoever places it may do so after its Update: it is looked at again just before its legs are worked out.
    protected override void PreLateUpdateStack()
    {
        leapt = Leapt;
        if (leapt) Reset(BaseTransform.position);
        else base.PreLateUpdateStack();
    }

    protected override void LateUpdateStack()
    {
        // For that one frame its legs are the clip's.
        if (!leapt) base.LateUpdateStack();
    }

    protected override void PrepareValues(float delta)
    {
        // From the ground that it covers, so that nobody has to say so.
        var gone = BaseTransform.position - was;
        // Carried up or down it stands on nothing: it is going through the floor.
        bool carried = Mathf.Abs(gone.y) > 0.02f * delta;
        gone.y = 0f;
        if (Leapt) Reset(BaseTransform.position);
        else if (delta > 1e-5f)
        {
            was = BaseTransform.position;
            speed = Mathf.Lerp(speed, gone.magnitude / delta, 1f - Mathf.Exp(-14f * delta));
            if (gone.sqrMagnitude > 1e-8f) heading = gone.normalized;
        }
        bool walks = Doing == Stance.Steps || speed > 0.07f;
        GlueMode = walks ? EGlueMode.Moving : EGlueMode.Idle;
        User_SetIsMoving(walks);
        if (speed > 0.07f) User_SetDesiredMovementDirection(heading);
        else User_SetDesiredMovementDirection(Vector3.zero);
        LegsAnimatorBlend = Mathf.MoveTowards(LegsAnimatorBlend, Doing == Stance.Off || carried ? 0f : 1f, delta / Fade);
        base.PrepareValues(delta);
    }
#else
    public static SubjectLegs On(Transform body, Animator animator, SubjectMotion.Style style, bool still = false) => null;
    public void Reset(Vector3 at) { }
#endif
}
