using System;
using UnityEngine;

/// <summary>
/// A control with no fixed positions: a hand wheel, a tuning knob or a shield on a slide that stops
/// wherever the hand leaves it. Made for the countermeasure stations, where the place it has to be put is
/// hidden and has to be felt for, so there are no detents and no number to remember. It has weight: it
/// follows the hand no faster than it can be turned, and ticks as it goes. The scroll wheel moves it a hair, or a good way if it is spun.
/// </summary>
public class FreeControl : PanelControl
{
    public enum Style
    {
        /// <summary>Between finger and thumb, round its middle.</summary>
        Knob,
        /// <summary>By its rim, hand over hand.</summary>
        Wheel,
        /// <summary>Along a slot.</summary>
        Slide,
    }

    [SerializeField] Style style;
    [SerializeField, Range(0f, 1f)] float value = 0.5f;
    [Tooltip("What is written at either end of its travel.")]
    [SerializeField] string low = "", high = "";
    [SerializeField] Transform moving;
    [Tooltip("Turned about this, in its own space, from the first angle to the last.")]
    [SerializeField] Vector3 axis = Vector3.up;
    [SerializeField] float first, last;
    [Tooltip("Moved by these at either end, in its parent's space.")]
    [SerializeField] Vector3 offsetFirst, offsetLast;
    [Tooltip("For a wheel: how far its rim is from its middle, and where on it the hand goes (degrees up from the operator's right).")]
    [SerializeField] float rim, rimAt = -28f;
    [Tooltip("Of its whole travel, per second.")]
    [SerializeField] float speed = 1.1f;
    [SerializeField] int ticks = 24;
    [Tooltip("How far one notch of the scroll wheel moves it.")]
    [SerializeField] float hair = 0.012f;

    /// <summary>Where it stands, 0 to 1.</summary>
    public float Value => value;
    public bool Held { get; private set; }

    Quaternion restTurn;
    Vector3 restPlace;
    bool captured;
    float asked, lastAngle, tug, tugged;
    int tick;
    Vector2 lastPointer, startPointer;
    float startValue;
    // Where the mouse has a slider, past its end or not; and when the wheel last moved it.
    float dragged, rolledAt = -10f;

    public override string Label => low.Length > 0 ? $"{label}: {low} {TerminalScreen.Meter(value, 12, TerminalScreen.White)} {high}" : label;
    public override string Gesture => style == Style.Slide ? "DRAG" : "TURN";
    public override HandShape Shape => style == Style.Wheel ? HandShape.Rim : style == Style.Knob ? HandShape.Knob : HandShape.Pinch;

    public void Configure(string text, Style how, float start, string lowEnd, string highEnd)
    {
        label = text; style = how; value = start; low = lowEnd; high = highEnd;
        ConfigureVoice(how == Style.Wheel ? ControlVoice.Wheel : how == Style.Knob ? ControlVoice.Knob : ControlVoice.Slider);
    }

    /// <summary>A knob or a wheel: turned about an axis of the part, clockwise as the operator sees it when from is the smaller.</summary>
    public void ConfigureTurn(Transform part, Vector3 about, float from, float to, float rimRadius = 0f, int clicks = 24, float quick = 1.1f)
    {
        moving = part; axis = about; first = from; last = to; rim = rimRadius; ticks = clicks; speed = quick;
    }

    public void ConfigureSlide(Transform part, Vector3 from, Vector3 to, int clicks = 14, float quick = 1.8f)
    {
        moving = part; offsetFirst = from; offsetLast = to; ticks = clicks; speed = quick;
    }

    /// <summary>How far one notch of the scroll wheel moves it.</summary>
    public void ConfigureHair(float step) => hair = step;

    void Awake()
    {
        Capture();
        asked = value;
        tick = Mathf.RoundToInt(value * ticks);
        Pose();
    }

    void Capture()
    {
        if (captured) return;
        if (moving == null) moving = transform;
        restTurn = moving.localRotation;
        restPlace = moving.localPosition;
        captured = true;
    }

    // ---------------------------------------------------------------- the hand

    public override Vector3 HandPoint
    {
        get
        {
            var part = moving != null ? moving : transform;
            if (style != Style.Wheel) return TopOf(part);
            float a = (rimAt + Turned) * Mathf.Deg2Rad;
            return part.position + (Resting(Vector3.right) * Mathf.Cos(a) + Resting(Vector3.up) * Mathf.Sin(a)) * rim;
        }
    }

    /// <summary>Hand over hand: round with the rim a little way, and back to take hold again.</summary>
    float Turned => Mathf.Repeat(-Mathf.Lerp(first, last, value) + 32f, 64f) - 32f;

    public override Grip Grasp(Vector3 eye, float side)
    {
        Capture();
        if (style == Style.Wheel) return Grip.OfRim(moving, rim, (side < 0f ? 180f - rimAt : rimAt) + Turned, Resting(Vector3.right), Resting(Vector3.up), Resting(Vector3.forward));
        if (style == Style.Knob) return Grip.OfKnob(moving);
        var along = offsetLast - offsetFirst;
        return Grip.OfPinch(moving, moving.parent != null ? moving.parent.TransformDirection(along) : along, 0.0135f, Outward(eye));
    }

    public override Quaternion HandTurn
    {
        get
        {
            if (style != Style.Knob || moving == null) return Quaternion.identity;
            // As far as a wrist goes, and back to take hold again.
            float turned = Mathf.Repeat(Mathf.Lerp(first, last, value) + 45f, 90f) - 45f;
            return Quaternion.AngleAxis(turned, moving.TransformDirection(axis));
        }
    }

    public override Vector3 Outward(Vector3 eye) => style == Style.Wheel ? -Resting(Vector3.forward) : base.Outward(eye);

    Vector3 Resting(Vector3 local)
    {
        Capture();
        var turn = restTurn * local;
        return moving.parent != null ? moving.parent.TransformDirection(turn) : turn;
    }

    public override void Grab(Camera cam, Vector2 pointer)
    {
        if (Sealed) return;
        Capture();
        Held = true;
        asked = startValue = dragged = value;
        lastPointer = startPointer = pointer;
        lastAngle = Angle(cam, pointer, out _);
        Touch(ControlTouch.Down, value);
    }

    public override void Hold(Camera cam, Vector2 pointer)
    {
        if (!Held) return;
        if (style == Style.Slide)
        {
            var path = At(cam, 1f) - At(cam, 0f);
            if (path.sqrMagnitude > 1f) asked = dragged = startValue + Vector2.Dot(pointer - startPointer, path) / path.sqrMagnitude;
        }
        else
        {
            float angle = Angle(cam, pointer, out float away);
            // Only with the mouse, and not while it is on the hub, where the least twitch is half a turn.
            if (pointer != lastPointer && away > 8f) asked -= Mathf.DeltaAngle(lastAngle, angle) / Mathf.Abs(last - first);
            lastAngle = angle;
        }
        lastPointer = pointer;
        asked = Mathf.Clamp01(asked);
    }

    public override void Release()
    {
        if (!Held) return;
        Held = false;
        // It stays where the hand leaves it, but for what the wheel has only just asked of it.
        if (Time.time - rolledAt > 0.25f) asked = value;
        Touch(ControlTouch.Up, value);
    }

    public override void Interact(int direction) => Roll(direction);

    /// <summary>A notch at a time moves it a hair, to set it exactly; spun quickly the wheel takes it a good way.</summary>
    public override void Roll(int notches)
    {
        if (Sealed || notches == 0) return;
        float gap = (Time.time - rolledAt) / Mathf.Abs(notches);
        rolledAt = Time.time;
        float to = Mathf.Clamp01(asked + notches * Mathf.Lerp(Mathf.Max(hair, 0.032f), hair, Mathf.InverseLerp(0.05f, 0.24f, gap)));
        if (Held && style == Style.Slide) { startValue += to - dragged; dragged = to; }
        asked = to;
    }

    /// <summary>Puts it somewhere at once (tests).</summary>
    public void Set(float to)
    {
        Capture();
        value = asked = Mathf.Clamp01(to);
        tick = Mathf.RoundToInt(value * ticks);
        Pose();
    }

    /// <summary>It twitches a little one way (1 for more, -1 for less) and settles back: something behind the plate pulls at it.</summary>
    public void Tug(float way)
    {
        tug = way;
        tugged = 0f;
    }

    void Update()
    {
        if (tug != 0f)
        {
            tugged += Time.deltaTime;
            if (Held || tugged > 0.75f) tug = 0f;
            if (Mathf.Approximately(value, asked)) Pose();
        }
        if (Mathf.Approximately(value, asked)) return;
        value = Mathf.MoveTowards(value, asked, speed * Time.deltaTime);
        Pose();
        int now = Mathf.RoundToInt(value * ticks);
        if (now == tick) return;
        tick = now;
        Touch(now == 0 || now == ticks ? ControlTouch.Stop : ControlTouch.Step, value);
    }

    void Pose()
    {
        // Quickly out, slowly back.
        float strain = tug == 0f ? 0f : tug * Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01(tugged / 0.75f), 0.45f));
        if (style == Style.Slide) moving.localPosition = restPlace + Vector3.Lerp(offsetFirst, offsetLast, value) + (offsetLast - offsetFirst).normalized * (0.0035f * strain);
        else moving.localRotation = restTurn * Quaternion.AngleAxis(Mathf.Lerp(first, last, value) + Mathf.Sign(last - first) * 6f * strain, axis);
    }

    Vector2 At(Camera cam, float t)
    {
        var p = restPlace + Vector3.Lerp(offsetFirst, offsetLast, t);
        return cam.WorldToScreenPoint(moving.parent != null ? moving.parent.TransformPoint(p) : p);
    }

    float Angle(Camera cam, Vector2 pointer, out float away)
    {
        var d = pointer - (Vector2)cam.WorldToScreenPoint(moving.position);
        away = d.magnitude;
        return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
    }
}
