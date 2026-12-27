using UnityEngine;

/// <summary>
/// One of SCP-049's "cured" (SCP-049-2): a dead man who walks, stands and beats on whatever is in his
/// way. He is only the body; CuredVisit decides where he goes. He shambles on motion capture matched to
/// the ground, his head hangs until there is somebody to look at, and his jaw never quite closes.
/// The prefab is made by CuredBuilder.
/// </summary>
public class CuredBody : MonoBehaviour
{
    /// <summary>A way of walking, how fast the feet pass under him in it, and the stance that goes with it.</summary>
    [System.Serializable]
    public struct Gait
    {
        public string walk, stand;
        public float stride;
        [Tooltip("How far in front of him his hands are as he stands (metres).")]
        public float reach;
    }

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] Animator animator;
    [SerializeField] Gait[] gaits = new Gait[0];
    [Tooltip("What only the first of them wears: he was staff.")]
    [SerializeField] GameObject[] uniform = new GameObject[0];
    [SerializeField] Renderer[] skin = new Renderer[0];
    [SerializeField] Transform jaw;
    [Tooltip("The way the face looks, and its right, in the head bone's own axes.")]
    [SerializeField] Vector3 faceForward = Vector3.forward;
    [SerializeField] Vector3 faceRight = Vector3.right;
    [Tooltip("Of the blow: how long it lasts, when the hand lands (seconds), and which hand.")]
    [SerializeField] float swingSeconds = 1.3f;
    [SerializeField] float contactSeconds = 0.5f;
    [SerializeField] bool rightHand = true;

    Transform head, neck, left, right;
    SubjectLegs legs;
    Gait gait;
    float watching, watch, gape, gapeTo, seed, tilt, stoop, rising = -1f, rises;
    Transform spine, chest;
    Vector3 lens, glass, inward, toFeet;

    public float Reach => gait.reach;
    public float Stride => gait.stride;
    public float SwingSeconds => swingSeconds;
    public float ContactSeconds => contactSeconds;
    public Vector3 Mouth => head != null ? head.position + head.rotation * faceForward * 0.1f : transform.position + Vector3.up * 1.6f;
    /// <summary>The hand that lands the blow.</summary>
    public Vector3 Fist => rightHand ? (right != null ? right.position : Mouth) : left != null ? left.position : Mouth;

    public bool Visible
    {
        get => gameObject.activeSelf;
        set { if (gameObject.activeSelf != value) gameObject.SetActive(value); }
    }

    public void Configure(Animator a, Gait[] ways, GameObject[] worn, Renderer[] bare, Transform jawBone, Vector3 forward, Vector3 side, float swing, float contact, bool withRight)
    {
        animator = a; gaits = ways; uniform = worn; skin = bare; jaw = jawBone; faceForward = forward; faceRight = side;
        swingSeconds = swing; contactSeconds = contact; rightHand = withRight;
    }

    /// <summary>Which of them this is: the first is the doctor whose badge was read, the others were patients.</summary>
    public void Become(int who, int walks = -1)
    {
        gait = gaits[(walks < 0 ? who : walks) % gaits.Length];
        seed = who * 17.3f + 3f;
        tilt = who % 2 == 0 ? 11f : -16f;
        foreach (var part in uniform) if (part != null) part.SetActive(who == 0);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        right = animator.GetBoneTransform(HumanBodyBones.RightHand);
        // He walks on dead feet, and drags them.
        if (legs == null) legs = SubjectLegs.On(transform, animator, SubjectMotion.Style.Phaser);
        // Nothing lights him but the lamps: not the scene's ambient light. A patient has been dead longer.
        var block = new MaterialPropertyBlock();
        block.CopySHCoefficientArraysFrom(new[] { new UnityEngine.Rendering.SphericalHarmonicsL2() });
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.CustomProvided;
            r.SetPropertyBlock(block);
        }
        if (who == 0) return;
        foreach (var r in skin)
        {
            if (r == null) continue;
            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                var m = r.sharedMaterials[i];
                if (m == null || !m.HasProperty(BaseColorId)) continue;
                var one = new MaterialPropertyBlock();
                r.GetPropertyBlock(one);
                one.SetColor(BaseColorId, m.GetColor(BaseColorId) * new Color(0.8f, 0.92f, 0.86f));
                r.SetPropertyBlock(one, i);
            }
        }
    }

    public void Walk(float pace) => Play(gait.walk, pace, 0.35f);
    public void Stand() => Play(gait.stand, 0.8f, 0.5f);
    public void Twitch() => Play("Twitch", 0.9f, 0.3f);
    public void Flinch() => Strike("Flinch", 0.06f);
    public void Swing(float pace) { animator.speed = pace; Strike("Beat", 0.12f); }

    /// <summary>He lies where he fell.</summary>
    public void Lie() => Lying(1f);

    /// <summary>
    /// He sits up from where he lies, in so many seconds: from the hips, as if somebody had him by the collar, with his
    /// head hanging back until the last of it. His legs stay on the floor. There is no clip for it; none is needed.
    /// </summary>
    public void Rise(float seconds) { rising = 0f; rises = Mathf.Max(0.1f, seconds); }

    void SitsUp(float dt)
    {
        Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
        Transform hips = Bone(HumanBodyBones.Hips), thigh = Bone(HumanBodyBones.LeftUpperLeg), other = Bone(HumanBodyBones.RightUpperLeg), foot = Bone(HumanBodyBones.LeftFoot), otherFoot = Bone(HumanBodyBones.RightFoot);
        if (hips == null || thigh == null || other == null || foot == null || otherFoot == null) return;
        rising = Mathf.Min(1f, rising + dt / rises);
        float far = Mathf.SmoothStep(0f, 1f, rising);
        toFeet = Vector3.ProjectOnPlane((foot.position + otherFoot.position) * 0.5f - hips.position, Vector3.up).normalized;
        var axis = Vector3.Cross(-toFeet, Vector3.up);
        var (a, b) = (thigh.rotation, other.rotation);
        void Bends(Transform bone, float degrees) { if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation; }
        Bends(hips, 50f * far);
        thigh.rotation = a;
        other.rotation = b;
        Bends(spine, 22f * far);
        Bends(chest, 16f * far);
        // His arms come along like wet sleeves, and end up in his lap.
        void Hangs(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, Vector3 out_)
        {
            Transform u = Bone(upper), l = Bone(lower), h = Bone(hand);
            if (u == null || l == null || h == null) return;
            u.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(l.position - u.position, Vector3.down * 0.9f + toFeet * 0.35f + out_ * 0.12f), far) * u.rotation;
            l.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(h.position - l.position, Vector3.down * 0.42f + toFeet * 0.85f - out_ * 0.15f), far) * l.rotation;
        }
        var side = Vector3.Cross(Vector3.up, toFeet);
        Hangs(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -side);
        Hangs(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, side);
        float back = Mathf.Sin(Mathf.Clamp01(rising * 1.05f) * Mathf.PI);
        Bends(neck, -20f * back);
        Bends(head, -22f * back);
    }

    void Lying(float far)
    {
        int hash = Animator.StringToHash("Fall");
        if (animator == null || !isActiveAndEnabled || !animator.HasState(0, hash)) return;
        if (legs != null) legs.enabled = false;
        rising = -1f;
        // Not quite stopped: an animator that is writes nothing, and what is turned on top of it would add up.
        animator.speed = 0.0001f;
        animator.Play(hash, 0, Mathf.Clamp(far, 0f, 0.999f));
    }

    /// <summary>He bends over something, from the hips (degrees).</summary>
    public void Stoop(float degrees) => stoop = degrees;

    void Play(string state, float speed, float fade)
    {
        int hash = Animator.StringToHash(state);
        if (animator == null || !isActiveAndEnabled || !animator.HasState(0, hash)) return;
        animator.speed = speed;
        animator.CrossFadeInFixedTime(hash, fade, 0, state == gait.walk || state == gait.stand ? Random.value * 3f : 0f);
    }

    /// <summary>Something done from the waist up, over whatever the legs are doing.</summary>
    void Strike(string state, float fade)
    {
        int hash = Animator.StringToHash(state);
        if (animator != null && isActiveAndEnabled && animator.HasState(1, hash)) animator.CrossFadeInFixedTime(hash, fade, 1, 0f);
    }

    /// <summary>He stands against a pane: nothing of him goes through it. A zero normal is open air.</summary>
    public void Against(Vector3 point, Vector3 intoRoom)
    {
        glass = point;
        inward = intoRoom;
    }

    /// <summary>His head comes up and round to a point, as far as a neck goes. 0 lets it hang.</summary>
    public void Look(Vector3 at, float weight)
    {
        lens = at;
        watching = weight;
    }

    /// <summary>His jaw drops for a moan.</summary>
    public void Gape() => gapeTo = 1f;

    void LateUpdate()
    {
        if (head == null) return;
        float dt = Time.deltaTime, t = Time.time + seed;
        if (inward != Vector3.zero)
        {
            // The fingers go on from the wrist, the face from the head.
            float past = Mathf.Max(Past(left, 0.1f), Past(right, 0.1f), Past(head, 0.16f));
            if (past > 0f) transform.position -= inward * past;
        }
        // Turned on top of the clip: with none playing it would add up.
        if (animator.runtimeAnimatorController == null) return;
        if (Mathf.Abs(stoop) > 0.01f)
        {
            if (spine != null) spine.rotation = Quaternion.AngleAxis(stoop * 0.6f, transform.right) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(stoop * 0.4f, transform.right) * chest.rotation;
        }
        if (rising >= 0f) SitsUp(dt);
        watch = Mathf.MoveTowards(watch, watching, dt * 0.9f);
        if (watch > 0f)
        {
            var body = rising >= 0f ? toFeet : transform.forward;
            var want = (lens - head.position).normalized;
            float off = Vector3.Angle(body, want);
            if (off > 62f) want = Vector3.Slerp(body, want, 62f / off);
            Turn(neck, want, 0.35f * watch);
            Turn(head, want, 0.9f * watch);
            // On one side, and never quite still.
            float loll = tilt + 5f * Mathf.Sin(t * 0.7f) + (Mathf.PerlinNoise(t * 5f, seed) > 0.72f ? 7f * Mathf.Sin(t * 41f) : 0f);
            head.rotation = Quaternion.AngleAxis(loll * watch, want) * head.rotation;
        }
        gapeTo = Mathf.MoveTowards(gapeTo, 0f, dt * 0.55f);
        gape = Mathf.MoveTowards(gape, gapeTo, dt * 3f);
        if (jaw != null) jaw.rotation = Quaternion.AngleAxis(5f + 3f * Mathf.Sin(t * 1.3f) + 17f * gape, head.rotation * faceRight) * jaw.rotation;
    }

    float Past(Transform bone, float more) => bone != null ? Vector3.Dot(bone.position - glass, inward) + more : 0f;

    void Turn(Transform bone, Vector3 want, float weight)
    {
        if (bone == null) return;
        var now = head.rotation * faceForward;
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), weight) * bone.rotation;
    }
}
