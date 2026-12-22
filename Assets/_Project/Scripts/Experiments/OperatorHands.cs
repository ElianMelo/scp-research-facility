using UnityEngine;

/// <summary>
/// The operator's arms. A hand reaches for the desk control under the cursor (the right hand for
/// controls right of centre, the left hand for the rest) and hovers just short of it; when the
/// control is grabbed it takes hold (a fingertip on a button, a fist round a lever, slider or knob)
/// and rides along with it while it is dragged, then lifts off on release. With nothing under the
/// cursor, or when leaning in to the monitor, both arms drop out of view.
/// The Animator gives the hand shapes (Rest, and Open, Grip, Point for each hand: Open_R and so on) and crossfades between
/// them; a two-bone IK in LateUpdate then puts each hand where it needs to be. The body slides
/// towards far controls, staying below the bottom of the view.
/// </summary>
[RequireComponent(typeof(Animator))]
public class OperatorHands : MonoBehaviour
{
    [SerializeField] OperatorInteraction operatorView;
    [Tooltip("Where the middle of the shoulders rests, in seat space (metres from the head): low and close, out of view.")]
    [SerializeField] Vector3 chestRest = new Vector3(0f, -0.72f, 0.2f);
    [Tooltip("Where a hand waits short of the control before taking hold, in seat space, from the control.")]
    [SerializeField] Vector3 hoverOffset = new Vector3(0f, 0.04f, -0.06f);
    [Tooltip("Where a free hand drops to, in seat space, from its shoulder.")]
    [SerializeField] Vector3 dropOffset = new Vector3(0f, -0.45f, 0.1f);
    [Tooltip("How much of the arm's full length it stretches to before the body leans in.")]
    [SerializeField, Range(0.5f, 1f)] float stretch = 0.88f;
    [Tooltip("Which way the fingers point when working a control, in seat space (x is towards the middle of the desk): forward and down onto it.")]
    [SerializeField] Vector3 fingerDirection = new Vector3(0.2f, -0.45f, 0.85f);
    [Tooltip("How far the hand turns to point that way, from the way the arm brings it in.")]
    [SerializeField, Range(0f, 1f)] float fingerAim = 0.45f;
    [SerializeField] float reachSpeed = 9f;
    [SerializeField] float holdSpeed = 35f;
    [SerializeField] float bodySpeed = 6f;
    [SerializeField] float poseFade = 0.12f;

    class Arm
    {
        public string suffix;
        public float side;
        public Transform shoulder, upper, fore, hand, knuckle, middleTip, indexTip;
        public float length;
        /// <summary>In seat space, so the arms come round with the chair.</summary>
        public Vector3 target;
        public bool started;
    }

    Animator animator;
    Arm left, right;
    Arm active;
    string pose = "";
    Vector3 chest;
    bool chestStarted;

    void Awake()
    {
        animator = GetComponent<Animator>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;
        if (operatorView == null) operatorView = FindFirstObjectByType<OperatorInteraction>();
        left = MakeArm("L", -1f);
        right = MakeArm("R", 1f);
        active = right;
        enabled = operatorView != null && left != null && right != null;
    }

    public void Configure(OperatorInteraction view) => operatorView = view;

    Arm MakeArm(string suffix, float side)
    {
        var arm = new Arm
        {
            suffix = suffix,
            side = side,
            shoulder = Bone("shoulder." + suffix),
            upper = Bone("upper_arm." + suffix),
            fore = Bone("forearm." + suffix),
            hand = Bone("hand." + suffix),
            knuckle = Bone("f_middle.01." + suffix),
            middleTip = Bone("f_middle.03." + suffix + "_end"),
            indexTip = Bone("f_index.03." + suffix + "_end"),
        };
        if (arm.shoulder == null || arm.upper == null || arm.fore == null || arm.hand == null ||
            arm.knuckle == null || arm.middleTip == null || arm.indexTip == null)
        {
            Debug.LogWarning($"OperatorHands: the {suffix} arm's bones were not found.", this);
            return null;
        }
        arm.length = Vector3.Distance(arm.upper.position, arm.fore.position) + Vector3.Distance(arm.fore.position, arm.hand.position);
        return arm;
    }

    Transform Bone(string boneName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }

    void LateUpdate()
    {
        var seatPos = operatorView.SeatPosition;
        var seatRot = operatorView.SeatRotation;
        float dt = Time.deltaTime;

        var toSeat = Quaternion.Inverse(seatRot);
        var control = operatorView.Leaning ? null : operatorView.Grabbed != null ? operatorView.Grabbed : operatorView.Stretching != null ? operatorView.Stretching : operatorView.Hovered;
        // A hand only goes up for something it could touch.
        if (control != null && operatorView.Grabbed == null && operatorView.Stretching == null && Vector3.Distance(operatorView.transform.position, control.HandPoint) > 1.35f) control = null;
        bool holding = control != null && operatorView.Grabbed == control;

        // Which hand: by the side of the desk, with a dead band in the middle so it doesn't flicker.
        Vector3 point = control != null ? control.HandPoint : Vector3.zero;
        if (control != null && !holding)
        {
            float x = (Quaternion.Inverse(seatRot) * (point - seatPos)).x;
            if (Mathf.Abs(x) > 0.05f) active = x < 0f ? left : right;
        }

        string shape = control == null ? "Rest" : (control.Gripped ? (holding ? "Grip" : "Open") : "Point") + "_" + active.suffix;
        if (shape != pose)
        {
            animator.CrossFadeInFixedTime(shape, poseFade);
            pose = shape;
        }

        // Face the desk with the seat, then move the body so the shoulders are where they should be.
        transform.rotation = seatRot;
        var mid = (left.shoulder.position + right.shoulder.position) * 0.5f;
        var bodyGoal = seatPos + seatRot * chestRest;
        Vector3 goal = Vector3.zero;
        if (control != null)
        {
            goal = point + (holding ? Vector3.zero : seatRot * hoverOffset);
            // Lean towards a control out of reach, keeping the arm a little bent.
            var shoulderOffset = active.shoulder.position - mid;
            var shoulderRest = bodyGoal + shoulderOffset;
            float reach = active.length * stretch + Vector3.Distance(Effector(active, false), active.hand.position) * 0.8f;
            var fromGoal = shoulderRest - goal;
            if (fromGoal.magnitude > reach) bodyGoal = goal + fromGoal.normalized * reach - shoulderOffset;
        }
        if (!chestStarted) { chest = chestRest; chestStarted = true; }
        chest = Vector3.Lerp(chest, toSeat * (bodyGoal - seatPos), 1f - Mathf.Exp(-bodySpeed * dt));
        transform.position += seatPos + seatRot * chest - mid;

        foreach (var arm in new[] { left, right })
        {
            bool reaching = control != null && arm == active;
            var drop = arm.shoulder.position + seatRot * new Vector3(dropOffset.x * arm.side, dropOffset.y, dropOffset.z);
            var want = reaching ? goal : drop;
            var local = toSeat * (want - seatPos);
            if (!arm.started) { arm.target = local; arm.started = true; }
            float speed = reaching && holding ? holdSpeed : reachSpeed;
            arm.target = Vector3.Lerp(arm.target, local, 1f - Mathf.Exp(-speed * dt));
            var goTo = seatPos + seatRot * arm.target;
            bool pointing = reaching && !control.Gripped;
            var pole = seatRot * new Vector3(arm.side * 1f, -1f, -0.4f);
            var aim = seatRot * new Vector3(-fingerDirection.x * arm.side, fingerDirection.y, fingerDirection.z);
            // On a wall or overhead the fingers point at it, not down as on the desk.
            if (reaching)
            {
                var toControl = (point - arm.shoulder.position).normalized;
                aim = Vector3.Slerp(aim.normalized, toControl, Mathf.InverseLerp(0.95f, 1.3f, point.y));
            }
            // Two passes: place the wrist and turn the hand, then correct for where the fingertip or fist ended up.
            for (int pass = 0; pass < 2; pass++)
            {
                var offset = Effector(arm, pointing) - arm.hand.position;
                TwoBone(arm, goTo - offset, pole);
                if (reaching)
                {
                    var turn = Quaternion.FromToRotation(Effector(arm, pointing) - arm.hand.position, aim);
                    arm.hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, fingerAim) * arm.hand.rotation;
                }
            }
        }
    }

    /// <summary>The part of the hand that goes on the control: the index fingertip, or the middle of the fist.</summary>
    static Vector3 Effector(Arm arm, bool pointing) =>
        pointing ? arm.indexTip.position : Vector3.Lerp(arm.knuckle.position, arm.middleTip.position, 0.5f);

    static void TwoBone(Arm arm, Vector3 target, Vector3 pole)
    {
        var a = arm.upper.position;
        var b = arm.fore.position;
        var c = arm.hand.position;
        float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
        var toTarget = target - a;
        float d = Mathf.Clamp(toTarget.magnitude, 0.01f, (ab + bc) * 0.999f);
        var dir = toTarget.normalized;
        // Law of cosines: how far along the reach the elbow sits, and how far it bends out towards the pole.
        float along = (ab * ab - bc * bc + d * d) / (2f * d);
        float bendOut = Mathf.Sqrt(Mathf.Max(0f, ab * ab - along * along));
        var bend = Vector3.ProjectOnPlane(pole, dir).normalized;
        var elbow = a + dir * along + bend * bendOut;
        arm.upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * arm.upper.rotation;
        b = arm.fore.position;
        c = arm.hand.position;
        arm.fore.rotation = Quaternion.FromToRotation(c - b, a + dir * d - b) * arm.fore.rotation;
    }
}
