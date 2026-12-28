using UnityEngine;

/// <summary>
/// What the clips of SCP-049-2 don't have (Ending049): hands that arrive where they are sent, and the operator's own body as it
/// was found, sitting at the desk with its head on it or on its knees (Ending650). Put on last of all, on top of whatever clip is playing.
/// </summary>
[DefaultExecutionOrder(55)]
public sealed class DeadLimbs : MonoBehaviour
{
    sealed class Arm
    {
        public Transform upper, fore, hand, middle, index, little;
        public Vector3 point, along, palm;
        public float weight, side;
    }

    Animator animator;
    Arm left, right;
    bool sits, kneels;
    Vector3 hips, ahead, head;
    float turned;

    public static DeadLimbs On(CuredBody body)
    {
        var limbs = body.gameObject.AddComponent<DeadLimbs>();
        limbs.animator = body.GetComponentInChildren<Animator>();
        Transform Bone(HumanBodyBones b) => limbs.animator.GetBoneTransform(b);
        limbs.left = new Arm { side = -1f, upper = Bone(HumanBodyBones.LeftUpperArm), fore = Bone(HumanBodyBones.LeftLowerArm), hand = Bone(HumanBodyBones.LeftHand), middle = Bone(HumanBodyBones.LeftMiddleProximal), index = Bone(HumanBodyBones.LeftIndexProximal), little = Bone(HumanBodyBones.LeftLittleProximal) };
        limbs.right = new Arm { side = 1f, upper = Bone(HumanBodyBones.RightUpperArm), fore = Bone(HumanBodyBones.RightLowerArm), hand = Bone(HumanBodyBones.RightHand), middle = Bone(HumanBodyBones.RightMiddleProximal), index = Bone(HumanBodyBones.RightIndexProximal), little = Bone(HumanBodyBones.RightLittleProximal) };
        return limbs;
    }

    /// <summary>Puts a hand out: where its palm is to lie, which way the fingers go, and what it lies on (palm: the way it faces).</summary>
    public void Reach(bool withRight, Vector3 point, Vector3 along, Vector3 palm, float weight)
    {
        var arm = withRight ? right : left;
        (arm.point, arm.along, arm.palm, arm.weight) = (point, along.normalized, palm.normalized, Mathf.Clamp01(weight));
    }

    /// <summary>How far the hand that would be put there is from it (metres): beyond an arm's length it doesn't get there.</summary>
    public float Short(bool withRight, Vector3 point)
    {
        var arm = withRight ? right : left;
        if (arm.upper == null || arm.hand == null) return 9f;
        return Mathf.Max(0f, Vector3.Distance(arm.upper.position, point) - Vector3.Distance(arm.upper.position, arm.fore.position) - Vector3.Distance(arm.fore.position, arm.hand.position) - 0.07f);
    }

    /// <summary>Sitting, with the head laid on a desk. hips: where they are on the chair; head: where it lies; turned: which cheek (1 its left, -1 its right).</summary>
    public void Sits(Vector3 on, Vector3 towards, Vector3 rests, float cheek)
    {
        (sits, hips, ahead, head, turned) = (true, on, Vector3.ProjectOnPlane(towards, Vector3.up).normalized, rests, cheek);
        if (GetComponent<SubjectLegs>() is SubjectLegs legs) legs.enabled = false;
    }

    /// <summary>On its knees, upright, with one cheek laid against something before it. on: where its hips are; the rest as in Sits.</summary>
    public void Kneels(Vector3 on, Vector3 towards, Vector3 rests, float cheek)
    {
        Sits(on, towards, rests, cheek);
        (sits, kneels) = (false, true);
    }

    static void Aim(Transform bone, Transform child, Vector3 way)
    {
        if (bone == null || child == null) return;
        bone.rotation = Quaternion.FromToRotation(child.position - bone.position, way) * bone.rotation;
    }

    void LateUpdate()
    {
        if (animator == null) return;
        if (sits) Sit();
        if (kneels) Kneel();
        Put(left);
        Put(right);
    }

    void Sit()
    {
        Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
        var hip = Bone(HumanBodyBones.Hips);
        var aside = Vector3.Cross(Vector3.up, ahead);
        // The clip stands: all of it is turned at the hips, and the legs are put back under it.
        hip.position = hips;
        var back = (head - hips).normalized;
        Transform spine = Bone(HumanBodyBones.Spine), chest = Bone(HumanBodyBones.Chest), neck = Bone(HumanBodyBones.Neck), skull = Bone(HumanBodyBones.Head);
        // Bowed: steeper out of the hips than it is at the neck.
        Aim(hip, spine, Vector3.Slerp(Vector3.up, back, 0.55f));
        Aim(spine, chest != null ? chest : neck, Vector3.Slerp(Vector3.up, back, 0.9f));
        if (chest != null) Aim(chest, neck, Vector3.Slerp(back, ahead, 0.25f));
        Aim(neck, skull, (ahead * 0.9f + Vector3.down * 0.5f).normalized);
        // Down on the desk, on one cheek.
        hip.position += head - skull.position;
        skull.rotation = Quaternion.AngleAxis(74f * turned, ahead) * Quaternion.AngleAxis(28f, aside) * skull.rotation;
        foreach (float side in new[] { -1f, 1f })
        {
            bool r = side > 0f;
            Transform thigh = Bone(r ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg), shin = Bone(r ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg), foot = Bone(r ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot), toes = Bone(r ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            Aim(thigh, shin, ahead + aside * side * 0.22f + Vector3.down * 0.06f);
            Aim(shin, foot, Vector3.down - ahead * (r ? 0.05f : 0.22f));
            if (toes != null) Aim(foot, toes, ahead + aside * side * 0.25f + Vector3.down * 0.35f);
        }
    }

    void Kneel()
    {
        Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
        var hip = Bone(HumanBodyBones.Hips);
        var aside = Vector3.Cross(Vector3.up, ahead);
        hip.position = hips;
        var back = (head - hips).normalized;
        Transform spine = Bone(HumanBodyBones.Spine), chest = Bone(HumanBodyBones.Chest), neck = Bone(HumanBodyBones.Neck), skull = Bone(HumanBodyBones.Head);
        Aim(hip, spine, Vector3.Slerp(Vector3.up, back, 0.7f));
        Aim(spine, chest != null ? chest : neck, back);
        if (chest != null) Aim(chest, neck, Vector3.Slerp(back, ahead, 0.08f));
        Aim(neck, skull, (Vector3.up * 0.85f + ahead * 0.45f).normalized);
        // Against whatever is there, on the height that its knees leave it.
        hip.position += Vector3.ProjectOnPlane(head - skull.position, Vector3.up);
        skull.rotation = Quaternion.AngleAxis(76f * turned, Vector3.up) * Quaternion.AngleAxis(10f, aside) * skull.rotation;
        foreach (float side in new[] { -1f, 1f })
        {
            bool r = side > 0f;
            Transform thigh = Bone(r ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg), shin = Bone(r ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg), foot = Bone(r ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot), toes = Bone(r ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            Aim(thigh, shin, Vector3.down + aside * side * 0.13f + ahead * 0.06f);
            Aim(shin, foot, -ahead + Vector3.down * 0.05f + aside * side * 0.05f);
            if (toes != null) Aim(foot, toes, -ahead + Vector3.down * 0.45f);
        }
    }

    void Put(Arm arm)
    {
        if (arm.weight <= 0.001f || arm.upper == null || arm.fore == null || arm.hand == null) return;
        float a = Vector3.Distance(arm.upper.position, arm.fore.position), b = Vector3.Distance(arm.fore.position, arm.hand.position);
        var wrist = arm.point - arm.along * 0.085f;
        var to = wrist - arm.upper.position;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * 0.995f);
        var way = to.normalized;
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        // The elbow hangs, and goes out to its own side.
        var bend = Vector3.ProjectOnPlane(Vector3.down + transform.right * arm.side * 0.7f, way).normalized;
        var elbow = arm.upper.position + way * (cos * a) + bend * (Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos)) * a);
        wrist = arm.upper.position + way * d;
        Quaternion Part(Quaternion q) => Quaternion.Slerp(Quaternion.identity, q, arm.weight);
        arm.upper.rotation = Part(Quaternion.FromToRotation(arm.fore.position - arm.upper.position, elbow - arm.upper.position)) * arm.upper.rotation;
        arm.fore.rotation = Part(Quaternion.FromToRotation(arm.hand.position - arm.fore.position, wrist - arm.fore.position)) * arm.fore.rotation;
        if (arm.middle == null) return;
        var fingers = (arm.middle.position - arm.hand.position).normalized;
        var turn = Quaternion.FromToRotation(fingers, arm.along);
        if (arm.index != null && arm.little != null)
        {
            // Out of the palm, the way it faces: across from the little finger to the first, and along them.
            var faces = turn * (Vector3.Cross(arm.index.position - arm.little.position, fingers) * -arm.side);
            turn = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(faces, arm.along), Vector3.ProjectOnPlane(arm.palm, arm.along), arm.along), arm.along) * turn;
        }
        arm.hand.rotation = Part(turn) * arm.hand.rotation;
    }
}
