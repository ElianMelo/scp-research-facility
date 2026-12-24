using System;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// A control with a fixed set of positions: a knob with detents, a lever, a toggle, a slider.
/// Each step turns and/or moves its moving part between two poses, measured from the part's
/// authored pose. It is worked by dragging: the part follows the hand continuously and clicks
/// through each detent, then settles on the nearest one when released. While its contacts fail it
/// moves but sets nothing, and springs back; dragging it back and forth clears them.
/// </summary>
public class StepControl : PanelControl
{
    /// <summary>How the hand drags it.</summary>
    public enum DragStyle
    {
        /// <summary>Along the path its handle travels on screen (sliders, levers, toggles).</summary>
        Along,
        /// <summary>Round its centre, like turning a knob or a key.</summary>
        Turn,
        /// <summary>Left to right (a tuning panel).</summary>
        Horizontal,
        /// <summary>Towards and away from the operator, up the screen (a joystick).</summary>
        Vertical,
    }

    [SerializeField] string[] steps = { "OFF", "ON" };
    [SerializeField] int index;
    [Tooltip("Stepping past the last position goes back to the first (toggles, selectors).")]
    [SerializeField] bool wrap;

    [Header("Motion (from the authored pose)")]
    [SerializeField] Transform moving;
    [Tooltip("Rotation axis in the moving part's own space.")]
    [SerializeField] Vector3 localAxis = Vector3.up;
    [SerializeField] float angleFirst;
    [SerializeField] float angleLast;
    [Tooltip("Offsets in the moving part's parent space at the first and last step.")]
    [SerializeField] Vector3 offsetFirst;
    [SerializeField] Vector3 offsetLast;

    [SerializeField] DragStyle dragStyle = DragStyle.Along;
    [Tooltip("Where the hand takes hold, in the moving part's own space, when that is not its top.")]
    [SerializeField] Vector3 grip;
    [SerializeField] bool hasGrip;

    public event Action<int> Changed;

    public int Index => index;
    public int Count => steps.Length;
    public string Value => steps.Length > 0 ? steps[Mathf.Clamp(index, 0, steps.Length - 1)] : "";
    public float Normalized => steps.Length > 1 ? index / (float)(steps.Length - 1) : 0f;
    public override string Label => $"{label}: {Value}";

    Quaternion restRotation;
    Vector3 restPosition;
    bool captured;

    // Drag state.
    DragStyle activeStyle;
    float dragT, startT;
    // Notches of the wheel not taken in yet, and how far the part still is behind them.
    int rolled;
    float behind;
    bool held;
    int rubbed;
    Vector2 startPointer, lastPointer, screenFirst, screenLast, screenCentre;
    float lastAngle;

    public override string Gesture => dragStyle == DragStyle.Turn ? "TURN" : "DRAG";

    public override HandShape Shape => Voice switch
    {
        ControlVoice.Lever or ControlVoice.Breaker => HandShape.Fist,
        ControlVoice.Wheel => HandShape.Rim,
        ControlVoice.Knob => HandShape.Knob,
        _ => HandShape.Pinch,
    };

    public override Grip Grasp(Vector3 eye, float side)
    {
        Capture();
        var outward = Outward(eye);
        switch (Voice)
        {
            case ControlVoice.Lever:
            case ControlVoice.Breaker:
                var mf = moving.GetComponent<MeshFilter>();
                return Grip.OfLever(moving, hasGrip || mf == null || mf.sharedMesh == null ? grip : TopIn(mf.sharedMesh), outward);
            case ControlVoice.Wheel when rim > 0f:
                return Grip.OfRim(moving, rim, (side < 0f ? 180f - rimAt : rimAt) + Turned, Resting(Vector3.right), Resting(Vector3.up), Resting(Vector3.forward));
            case ControlVoice.Knob:
                return Grip.OfKnob(moving);
            // A bat is taken from before and behind, the way it is thrown; a slider's cap along its slot; a key by its flat sides.
            case ControlVoice.Toggle:
                return Grip.OfPinch(moving, Vector3.Cross(moving.TransformDirection(localAxis), moving.up), 0.016f, outward);
            case ControlVoice.Slider:
                var along = offsetLast - offsetFirst;
                return Grip.OfPinch(moving, moving.parent != null ? moving.parent.TransformDirection(along) : along, 0.018f, outward);
            default:
                // By its flat sides or by its edges: whichever the arm of that side comes at the better. A key that is being turned stays as it was taken.
                bool left = side < 0f;
                if (!held && outward.y > 0.5f)
                {
                    var come = Quaternion.AngleAxis(-47f * side, Vector3.up) * Vector3.ProjectOnPlane(HandPoint - eye, Vector3.up);
                    bool edges = Mathf.Abs(Vector3.Dot(come, moving.right)) > Mathf.Abs(Vector3.Dot(come, moving.forward));
                    if (left) edgesLeft = edges; else edgesRight = edges;
                }
                return Grip.OfPinch(moving, (left ? edgesLeft : edgesRight) ? moving.right : moving.forward, 0.024f, outward);
        }
    }

    // Whether a key is held by its edges, by either hand.
    bool edgesLeft, edgesRight;

    static Vector3 TopIn(Mesh mesh) => mesh.bounds.center + Vector3.up * mesh.bounds.extents.y;

    /// <summary>How far a hand on a wheel's rim has gone round with it: a little way, then it lets go and takes hold again where it began.</summary>
    float Turned => Mathf.Repeat(-Mathf.Lerp(angleFirst, angleLast, Travel) * Mathf.Sign(localAxis.z) + 32f, 64f) - 32f;

    float Travel => held ? Mathf.Clamp01(dragT + behind) : Normalized;

    /// <summary>
    /// A knob turns the hand that turns it: from however the hand took hold of it, so that it never begins with a bent
    /// wrist, as far as a wrist goes, and back to take hold again.
    /// </summary>
    public override Quaternion HandTurn
    {
        get
        {
            if (!held || dragStyle != DragStyle.Turn || rim > 0f || moving == null) return Quaternion.identity;
            float turned = (angleLast - angleFirst) * (Travel - startT);
            return Quaternion.AngleAxis(Mathf.Repeat(turned + 38f, 76f) - 38f, moving.TransformDirection(localAxis));
        }
    }

    public override Vector3 Outward(Vector3 eye)
    {
        // A lever or a wheel on a wall stands up straight: its front (-Z) is what looks into the room.
        if (Voice == ControlVoice.Wheel || Voice == ControlVoice.Breaker) return -Resting(Vector3.forward);
        return base.Outward(eye);
    }

    /// <summary>A direction of the moving part as it lies before it is moved, in world space.</summary>
    Vector3 Resting(Vector3 local)
    {
        Capture();
        var turn = restRotation * local;
        return moving.parent != null ? moving.parent.TransformDirection(turn) : turn;
    }

    // The moving part itself, so the hand rides along with every drag and settling tween.
    public override Vector3 HandPoint
    {
        get
        {
            var part = moving != null ? moving : transform;
            if (rim > 0f)
            {
                float a = (rimAt + Turned) * Mathf.Deg2Rad;
                return part.position + (Resting(Vector3.right) * Mathf.Cos(a) + Resting(Vector3.up) * Mathf.Sin(a)) * rim;
            }
            return hasGrip ? part.TransformPoint(grip) : TopOf(part);
        }
    }

    void Awake()
    {
        Capture();
        Apply(true);
    }

    // A tween still running when the room unloads would touch a destroyed transform.
    void OnDestroy()
    {
        if (moving != null) moving.DOKill();
    }

    void Capture()
    {
        if (captured) return;
        if (moving == null) moving = transform;
        restRotation = moving.localRotation;
        restPosition = moving.localPosition;
        captured = true;
    }

    public void Configure(string text, string[] positions, int start, bool wrapAround)
    {
        label = text;
        steps = positions;
        index = Mathf.Clamp(start, 0, positions.Length - 1);
        wrap = wrapAround;
    }

    public void ConfigureMotion(Transform part, Vector3 axis, float first, float last, Vector3 fromOffset, Vector3 toOffset)
    {
        moving = part;
        localAxis = axis;
        angleFirst = first;
        angleLast = last;
        offsetFirst = fromOffset;
        offsetLast = toOffset;
    }

    public void ConfigureDrag(DragStyle style) => dragStyle = style;

    /// <summary>Where the hand takes hold (the handle of a lever that hangs down), in the moving part's own space.</summary>
    public void ConfigureGrip(Vector3 local)
    {
        grip = local;
        hasGrip = true;
    }

    [Tooltip("For a wheel held by its rim: how far that is from its middle (metres), and where on it the hand goes (degrees up from the operator's right).")]
    [SerializeField] float rim;
    [SerializeField] float rimAt = -28f;

    public void ConfigureRim(float radius, float at)
    {
        rim = radius;
        rimAt = at;
    }

    public override void Grab(Camera cam, Vector2 pointer)
    {
        if (Sealed) return;
        Capture();
        moving.DOKill();
        held = true;
        dragT = startT = Normalized;
        rubbed = index;
        rolled = 0;
        behind = 0f;
        startPointer = lastPointer = pointer;
        activeStyle = dragStyle;
        Sight(cam);
        // A part that barely moves on screen is dragged up and down instead.
        if (activeStyle == DragStyle.Along && (screenLast - screenFirst).magnitude < 24f) activeStyle = DragStyle.Vertical;
        lastAngle = AngleAround(pointer);
        Touch(ControlTouch.Down, Normalized);
    }

    /// <summary>Where its path and its middle are on the screen now: the operator leans in while holding it.</summary>
    void Sight(Camera cam)
    {
        if (activeStyle == DragStyle.Along)
        {
            screenFirst = cam.WorldToScreenPoint(HandleAt(0f));
            screenLast = cam.WorldToScreenPoint(HandleAt(1f));
        }
        screenCentre = cam.WorldToScreenPoint(moving.position);
    }

    public override void Hold(Camera cam, Vector2 pointer)
    {
        if (Sealed) return;
        Sight(cam);
        float before = dragT;
        switch (activeStyle)
        {
            case DragStyle.Along:
                var path = screenLast - screenFirst;
                dragT = startT + Vector2.Dot(pointer - startPointer, path) / path.sqrMagnitude;
                break;
            case DragStyle.Turn:
                float angle = AngleAround(pointer);
                // Clockwise on screen (angle falling) turns it clockwise seen from above (positive).
                float range = Mathf.Abs(angleLast - angleFirst) > 1f ? angleLast - angleFirst : 180f;
                // Only with the mouse: held still to watch the monitor, it doesn't turn because the view has settled round it.
                if (pointer != lastPointer) dragT -= Mathf.DeltaAngle(lastAngle, angle) / range;
                lastAngle = angle;
                break;
            case DragStyle.Horizontal:
                dragT += (pointer.x - lastPointer.x) / (Screen.width * 0.12f);
                break;
            case DragStyle.Vertical:
                dragT += (pointer.y - lastPointer.y) / (Screen.height * 0.12f);
                break;
        }
        lastPointer = pointer;
        if (rolled != 0 && steps.Length > 1)
        {
            // From the position it is nearest to, one for each notch, wherever along its path the mouse has it.
            // It stops at its ends as it does when it is dragged: a toggle isn't off again at the second notch, nor a lever back at nothing past full.
            int last = steps.Length - 1;
            float t = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(dragT) * last) + rolled, 0, last) / (float)last;
            behind = Mathf.Clamp01(dragT + behind) - t;
            if (activeStyle == DragStyle.Along) startT += t - dragT;
            dragT = t;
            rolled = 0;
        }
        behind *= Mathf.Exp(-20f * Time.deltaTime);
        dragT = Mathf.Clamp01(dragT);
        // On bad contacts it grates and sticks under the hand.
        float grate = Faulty ? (Mathf.PerlinNoise(dragT * 23f, Time.time * 5f) - 0.5f) * 0.05f : 0f;
        Pose(Mathf.Clamp01(dragT + behind + grate), out var rot, out var pos);
        moving.localRotation = rot;
        moving.localPosition = pos;

        int detent = steps.Length > 1 ? Mathf.RoundToInt(dragT * (steps.Length - 1)) : 0;
        if (Faulty)
        {
            if (detent != rubbed)
            {
                rubbed = detent;
                Touch(detent == 0 || detent == steps.Length - 1 ? ControlTouch.Stop : ControlTouch.Step, dragT);
            }
            // About three full travels.
            Work(Mathf.Abs(dragT - before) / 2.8f);
            return;
        }
        if (detent != index)
        {
            index = detent;
            Clack();
            Changed?.Invoke(index);
        }
    }

    public override void Release()
    {
        held = false;
        Apply(false);
        Touch(ControlTouch.Up, Normalized);
    }

    /// <summary>Through a detent, or up against the stop at the end of its travel.</summary>
    void Clack() => Touch(index == 0 || index == steps.Length - 1 ? ControlTouch.Stop : ControlTouch.Step, Normalized);

    float AngleAround(Vector2 pointer) => Mathf.Atan2(pointer.y - screenCentre.y, pointer.x - screenCentre.x) * Mathf.Rad2Deg;

    void Pose(float t, out Quaternion rot, out Vector3 pos)
    {
        rot = restRotation * Quaternion.AngleAxis(Mathf.Lerp(angleFirst, angleLast, t), localAxis);
        pos = restPosition + Vector3.Lerp(offsetFirst, offsetLast, t);
    }

    /// <summary>Where the top of the moving part (a lever's knob, a slider's cap) is at pose t, in world space.</summary>
    Vector3 HandleAt(float t)
    {
        Pose(t, out var rot, out var pos);
        var mf = moving.GetComponent<MeshFilter>();
        var top = hasGrip ? grip : mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center + Vector3.up * mf.sharedMesh.bounds.extents.y : Vector3.zero;
        var local = pos + rot * Vector3.Scale(moving.localScale, top);
        return moving.parent != null ? moving.parent.TransformPoint(local) : local;
    }

    public override void Roll(int notches)
    {
        if (held) rolled += notches;
        else base.Roll(notches);
    }

    public override void Interact(int direction)
    {
        if (Sealed) return;
        if (Faulty)
        {
            // It gives a little under the wheel, and springs back.
            Capture();
            moving.DOKill();
            Pose(Mathf.Clamp01(Normalized + direction * 0.12f), out var rot, out var pos);
            moving.localRotation = rot;
            moving.localPosition = pos;
            Touch(ControlTouch.Step, Normalized);
            Work(0.06f);
            Apply(false);
            return;
        }
        int next = index + direction;
        if (wrap) next = (next % steps.Length + steps.Length) % steps.Length;
        else next = Mathf.Clamp(next, 0, steps.Length - 1);
        if (next == index) return;
        index = next;
        Clack();
        Apply(false);
        Changed?.Invoke(index);
    }

    /// <summary>A knob or a slider slips one step off its setting as its contacts go.</summary>
    protected override void OnFail()
    {
        if (steps.Length < 3) return;
        int way = index == 0 ? 1 : index == steps.Length - 1 ? -1 : UnityEngine.Random.value < 0.5f ? -1 : 1;
        SetIndex(index + way, true);
        Clack();
    }

    public override void Twitch(float amount)
    {
        if (held || Sealed || moving == null || DOTween.IsTweening(moving)) return;
        Pose(Mathf.Clamp01(Normalized + (Normalized > 0.5f ? -1f : 1f) * amount * 0.045f), out var rot, out var pos);
        moving.localRotation = rot;
        moving.localPosition = pos;
    }

    public void SetIndex(int value, bool notify)
    {
        value = Mathf.Clamp(value, 0, steps.Length - 1);
        bool changed = value != index;
        index = value;
        Apply(false);
        if (changed && notify) Changed?.Invoke(index);
    }

    void Apply(bool instant)
    {
        Capture();
        Pose(Normalized, out var rot, out var pos);
        if (instant || !Application.isPlaying)
        {
            moving.localRotation = rot;
            moving.localPosition = pos;
            return;
        }
        moving.DOKill();
        moving.DOLocalRotateQuaternion(rot, 0.14f).SetEase(Ease.OutBack);
        moving.DOLocalMove(pos, 0.14f).SetEase(Ease.OutQuad);
    }
}
