using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The operator's body under their own eyes: a lab coat with its shoulders, legs and shoes, seen when they look down.
/// It is what the sleeves end at, so an arm is always the length of an arm (OperatorHands says where the shoulders
/// are, since that is what an arm reaches from, and this follows).
///
/// It never moves the eyes. It hangs from them: the neck is under and a little behind them, the hips are between that
/// and the feet, and the feet stand on the floor and step after it. When a hand reaches out, that shoulder comes
/// forward and the chest turns with it.
///
/// Only the operator's own eyes see it. It has no head, so mirrors and other cameras are shown none of it.
/// </summary>
public class OperatorBody : MonoBehaviour
{
    [Tooltip("How far ahead of the middle of the body the eyes are, and how high above the floor when it stands straight (metres): as it was modelled.")]
    [SerializeField] Vector2 eyes = new Vector2(0.125f, 1.52f);
    [Tooltip("How far the feet stand ahead of where they were modelled, so that the shoes can be seen past the coat.")]
    [SerializeField] float feetAhead = 0.06f;
    [Tooltip("How far the back bends in a crouch (degrees).")]
    [SerializeField] float stoop = 34f;
    [Tooltip("The length of a step, how high the foot comes up in it (metres), and how long one takes on the spot (seconds).")]
    [SerializeField] Vector3 step = new Vector3(0.62f, 0.06f, 0.26f);
    [Tooltip("How far the shirt's collar is out from the middle of the neck, and how far it is under the eyes (metres).")]
    [SerializeField] Vector2 collar = new Vector2(0.07f, 0.2f);

    /// <summary>A bone, and where it was in the model.</summary>
    struct Part
    {
        public Transform bone;
        public Vector3 at;
        public Quaternion turn;

        /// <summary>Puts it somewhere, turned from how it was modelled.</summary>
        public void Put(Vector3 to, Quaternion by) => bone.SetPositionAndRotation(to, by * turn);
    }

    class Leg
    {
        public float side;
        public Part thigh, shin, foot;
        public float upper, lower;
        /// <summary>Where the ankle is over the floor, which way the foot points, and how far it is through a step (1: it stands).</summary>
        public Vector3 at, from;
        public float yaw, fromYaw, through = 1f;
    }

    Part pelvis, chest, jointL, jointR;
    Leg left, right;
    Renderer[] skins, arms;
    Camera eye;
    Vector3 neck;
    bool shown, standing, ready;
    Vector3 lastFeet, velocity;
    float stride, back;
    int swinging;

    /// <summary>Whether it is there to be seen: not in an ending, where the operator sits, or lies, or is dead.</summary>
    public bool Shown => shown;

    /// <summary>How far one foot is ahead of the other, for the arms to swing against: 1 a whole step, more than nothing with the left one ahead.</summary>
    public float Striding { get; private set; }

    /// <summary>Finds its bones, while it still stands as it was modelled. The arms are hidden from the same cameras as the rest of it.</summary>
    public bool Take(Camera operatorEye, Renderer[] itsArms)
    {
        eye = operatorEye;
        arms = itsArms;
        skins = GetComponentsInChildren<Renderer>(true);
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        ready = Find("pelvis", out pelvis) & Find("chest", out chest) & Find("joint.L", out jointL) & Find("joint.R", out jointR);
        left = MakeLeg("L", -1f);
        right = MakeLeg("R", 1f);
        ready &= left != null && right != null;
        neck = new Vector3(0f, 1.3f, 0f);
        Show(false);
        return ready;
    }

    bool Find(string boneName, out Part part)
    {
        part = default;
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == boneName)
            {
                part = new Part { bone = t, at = t.position, turn = t.rotation };
                return true;
            }
        Debug.LogWarning($"OperatorBody: no bone {boneName}.", this);
        return false;
    }

    Leg MakeLeg(string s, float side)
    {
        var leg = new Leg { side = side };
        if (!(Find("thigh." + s, out leg.thigh) & Find("shin." + s, out leg.shin) & Find("foot." + s, out leg.foot))) return null;
        leg.upper = Vector3.Distance(leg.thigh.at, leg.shin.at);
        leg.lower = Vector3.Distance(leg.shin.at, leg.foot.at);
        return leg;
    }

    void OnEnable() => RenderPipelineManager.beginCameraRendering += Before;

    void OnDisable() => RenderPipelineManager.beginCameraRendering -= Before;

    void Before(ScriptableRenderContext context, Camera camera)
    {
        if (!shown || camera.cameraType is not (CameraType.Game or CameraType.Reflection)) return;
        // Whatever looks out from where the eyes are sees it; mirrors, windows and recordings stand somewhere else.
        Hide(camera.cameraType == CameraType.Reflection || (camera.transform.position - eye.transform.position).sqrMagnitude > 0.0025f);
    }

    void Hide(bool hidden)
    {
        foreach (var skin in skins) if (skin != null) skin.forceRenderingOff = hidden;
        foreach (var arm in arms) if (arm != null) arm.forceRenderingOff = hidden;
    }

    public void Show(bool on)
    {
        shown = on && ready;
        foreach (var skin in skins) if (skin != null) skin.enabled = shown;
        if (shown) return;
        Hide(false);
        standing = false;
        Striding = 0f;
    }

    /// <summary>
    /// Puts the body under the eyes. head and body: where the eyes are, and which way the body faces; feet: the floor
    /// under it; the shoulders are where the arms begin; turned and leant: how far the chest is turned after one
    /// that reaches (degrees) and has come forward with it (metres).
    /// </summary>
    public void Pose(Vector3 head, Quaternion body, Vector3 feet, Vector3 shoulderL, Vector3 shoulderR, float turned, float leant, float dt)
    {
        if (!shown) return;
        // From the neck to the hips: over the feet, and bent forward in a crouch.
        var top = head + body * (neck - new Vector3(0f, eyes.y, eyes.x));
        float sunk = Mathf.Clamp01((feet.y + eyes.y - head.y) / 0.5f);
        var ground = feet - body * new Vector3(0f, 0f, eyes.x);
        var aside = Vector3.ProjectOnPlane(top - ground, Vector3.up);
        var spine = (Vector3.up * neck.y + aside).normalized;
        var bent = Quaternion.AngleAxis(stoop * Mathf.SmoothStep(0f, 1f, sunk), body * Vector3.right);
        var trunk = bent * Quaternion.FromToRotation(Vector3.up, spine) * body;
        var hips = top - trunk * (neck - pelvis.at);
        // The hips stay nearly level whatever the back does.
        var level = Quaternion.Slerp(body, trunk, 0.35f);
        pelvis.Put(hips, level);

        // The chest turns after the shoulder that reaches, and leans into it.
        // Bent at the hips for it: the head stays where it is, the neck goes forward under it.
        top += body * new Vector3(0f, 0f, leant);
        top -= Behind(top - head, dt);
        trunk = Quaternion.FromToRotation(trunk * Vector3.up, top - hips) * trunk;
        var bust = trunk * Quaternion.Euler(Mathf.Abs(turned) * 0.1f, turned, 0f);
        chest.Put(top - bust * (neck - chest.at), bust);
        jointL.Put(shoulderL, bust);
        jointR.Put(shoulderR, bust);

        Walk(feet, body, dt);
        Stand(left, hips, level, body);
        Stand(right, hips, level, body);
        Striding = Mathf.Lerp(Striding, Mathf.Clamp(Vector3.Dot(left.at - right.at, body * Vector3.forward) / step.x, -1f, 1f), 1f - Mathf.Exp(-10f * dt));
    }

    /// <summary>
    /// How far the neck has to go back so that nobody looks into their own collar: with the view far down, or turned to
    /// the side, its lower edge would come to it (a chin is in the way there, and there is none). Only the coat moves,
    /// not the shoulders that the arms reach from.
    /// </summary>
    Vector3 Behind(Vector3 fromEyes, float dt)
    {
        var view = eye.transform;
        var ahead = Vector3.ProjectOnPlane(view.forward + view.up, Vector3.up).normalized;
        // Where the lower edge of the view is at the collar's height, from right under the eyes.
        float edge = Mathf.Asin(Mathf.Clamp(-view.forward.y, -1f, 1f)) * Mathf.Rad2Deg + eye.fieldOfView * 0.5f - 90f;
        float seen = Vector3.Dot(fromEyes, ahead) + collar.x + collar.y * Mathf.Tan(Mathf.Clamp(edge, -60f, 40f) * Mathf.Deg2Rad);
        back = Mathf.Lerp(back, Mathf.Clamp(seen, 0f, 0.08f), 1f - Mathf.Exp(-16f * dt));
        return ahead * back;
    }

    // ---------------------------------------------------------------- the legs

    /// <summary>Where a foot belongs under a body that stands there.</summary>
    Vector3 Home(Leg leg, Vector3 feet, Quaternion body) => feet + body * (leg.foot.at + new Vector3(0f, 0f, feetAhead - eyes.x));

    /// <summary>The feet: one after the other with the body while it walks, and a small step after it when it has turned or moved off them.</summary>
    void Walk(Vector3 feet, Quaternion body, float dt)
    {
        float yaw = body.eulerAngles.y;
        if (!standing || Vector3.Distance(feet, lastFeet) > 0.7f)
        {
            standing = true;
            velocity = Vector3.zero;
            foreach (var leg in new[] { left, right })
            {
                leg.at = leg.from = Home(leg, feet, body);
                leg.yaw = leg.fromYaw = yaw;
                leg.through = 1f;
            }
        }
        var moved = Vector3.ProjectOnPlane(feet - lastFeet, Vector3.up);
        lastFeet = feet;
        velocity = Vector3.Lerp(velocity, moved / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-14f * dt));
        bool walking = velocity.magnitude > 0.35f;
        if (walking)
        {
            stride += moved.magnitude / step.x;
            if (left.through >= 1f && right.through >= 1f)
            {
                // The foot that is further behind goes first; then they take turns.
                var way = velocity.normalized;
                var next = Vector3.Dot(left.at - Home(left, feet, body), way) < Vector3.Dot(right.at - Home(right, feet, body), way) ? left : right;
                Lift(next);
                stride = 0f;
            }
        }
        foreach (var leg in new[] { left, right })
        {
            if (leg.through >= 1f) continue;
            // As far on as the body has gone since it was lifted, or by itself once that has stopped.
            leg.through = walking ? Mathf.Max(leg.through, Mathf.Clamp01(stride)) : Mathf.Min(1f, leg.through + dt / step.z);
            var to = Home(leg, feet, body);
            if (walking) to += velocity.normalized * (step.x * (1f - leg.through + 0.42f));
            float k = Mathf.SmoothStep(0f, 1f, leg.through);
            leg.at = Vector3.Lerp(leg.from, to, k) + Vector3.up * (Mathf.Sin(leg.through * Mathf.PI) * step.y);
            leg.yaw = Mathf.LerpAngle(leg.fromYaw, yaw, k);
        }
        if (walking || left.through < 1f || right.through < 1f) return;
        // Standing: one foot at a time comes after a body that has shifted, or turned.
        var worst = Astray(left, feet, body, yaw) > Astray(right, feet, body, yaw) ? left : right;
        if (Astray(worst, feet, body, yaw) > 1f) Lift(worst);
    }

    static void Lift(Leg leg)
    {
        leg.from = leg.at;
        leg.fromYaw = leg.yaw;
        leg.through = 0f;
    }

    /// <summary>How badly a foot stands: over 1 it has to be moved.</summary>
    float Astray(Leg leg, Vector3 feet, Quaternion body, float yaw) => Vector3.Distance(leg.at, Home(leg, feet, body)) / 0.10f + Mathf.Abs(Mathf.DeltaAngle(leg.yaw, yaw)) / 32f;

    /// <summary>A leg from the hip to a foot that is where it is, the knee forward.</summary>
    void Stand(Leg leg, Vector3 hips, Quaternion level, Quaternion body)
    {
        var hip = hips + level * (leg.thigh.at - pelvis.at);
        var turn = Quaternion.Euler(0f, leg.yaw, 0f);
        // Off the ground the toes hang, and the heel comes up first.
        float swing = leg.through < 1f ? Mathf.Sin(leg.through * Mathf.PI * 2f) * 16f + Mathf.Sin(leg.through * Mathf.PI) * 8f : 0f;
        var way = leg.at - hip;
        float far = Mathf.Min(way.magnitude, (leg.upper + leg.lower) * 0.9995f), along = (far * far + leg.upper * leg.upper - leg.lower * leg.lower) / (2f * far);
        way = way.normalized;
        var ankle = hip + way * far;
        var forward = Vector3.ProjectOnPlane(Quaternion.Slerp(body, turn, 0.5f) * new Vector3(leg.side * 0.12f, 0f, 1f), way).normalized;
        var knee = hip + way * along + forward * Mathf.Sqrt(Mathf.Max(0f, leg.upper * leg.upper - along * along));
        leg.thigh.Put(hip, Along(leg.thigh.at, leg.shin.at, hip, knee, forward));
        leg.shin.Put(knee, Along(leg.shin.at, leg.foot.at, knee, ankle, forward));
        leg.foot.Put(ankle, turn * Quaternion.Euler(swing, 0f, 0f));
    }

    /// <summary>What turns a limb that was modelled from a to b, facing forward, so that it runs from one place to another.</summary>
    static Quaternion Along(Vector3 a, Vector3 b, Vector3 from, Vector3 to, Vector3 forward) =>
        Quaternion.LookRotation(to - from, forward) * Quaternion.Inverse(Quaternion.LookRotation(b - a, Vector3.forward));
}
