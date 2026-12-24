using UnityEngine;

/// <summary>
/// A tap on a spring: it runs for as long as its lever is held down and shuts when it is let go. A quick
/// touch lets a few drops through, which is how the last of a mixture is put in.
/// </summary>
public class SpringTap : PanelControl
{
    [SerializeField] Transform lever;
    [SerializeField] Vector3 axis = Vector3.right;
    [SerializeField] float down = -38f;
    [Tooltip("Seconds to open all the way.")]
    [SerializeField] float opening = 0.22f;
    [Tooltip("However short the touch, it is open this long.")]
    [SerializeField] float least = 0.09f;

    /// <summary>How far open it is, 0 to 1.</summary>
    public float Open { get; private set; }
    public bool Held { get; private set; }

    Quaternion rest;
    float heldUntil;
    bool captured;

    /// <summary>Under the wheel it runs for as long as that is turned, and a notch lets a little through.</summary>
    public override float RollHold => 0.16f;
    public override void Roll(int notches) { }
    public override string Gesture => Loc.T("HOLD");
    public override bool Drags => false;
    public override HandShape Shape => HandShape.Pinch;
    public override Vector3 HandPoint => TopOf(lever != null ? lever : transform);

    // The ball on its lever, between thumb and finger from under and over: that is the way it is pulled.
    public override Grip Grasp(Vector3 eye, float side) => Grip.OfPinch(lever != null ? lever : transform, transform.up, 0.0256f, Outward(eye));

    public void Configure(string text, Transform handle, Vector3 about, float angle)
    {
        label = text; lever = handle; axis = about; down = angle;
        ConfigureVoice(ControlVoice.Tap);
    }

    void Awake()
    {
        rest = lever.localRotation;
        captured = true;
    }

    public override Vector3 Outward(Vector3 eye)
    {
        // Its lever stands out of the wall.
        var out_ = transform.parent != null ? -transform.parent.forward : -transform.forward;
        return out_;
    }

    public override void Grab(Camera cam, Vector2 pointer)
    {
        if (Sealed) return;
        Held = true;
        heldUntil = Time.time + least;
        Touch(ControlTouch.Down, 0f);
    }

    public override void Release()
    {
        if (!Held) return;
        Held = false;
        Touch(ControlTouch.Up, 0f);
    }

    public override void Interact(int direction)
    {
        if (!Sealed && direction > 0) heldUntil = Time.time + least;
    }

    void Update()
    {
        bool on = Held || Time.time < heldUntil;
        Open = Mathf.MoveTowards(Open, on ? 1f : 0f, Time.deltaTime / (on ? opening : 0.08f));
        if (captured) lever.localRotation = rest * Quaternion.AngleAxis(down * Mathf.SmoothStep(0f, 1f, Open), axis);
    }
}
