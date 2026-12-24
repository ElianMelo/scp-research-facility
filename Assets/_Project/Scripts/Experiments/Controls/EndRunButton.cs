using System;
using UnityEngine;

/// <summary>
/// The red button in its yellow box on the desk's right wing that ends the run and files the report. A run can't
/// be taken up again, so it has to be held down: the ring round it fills as the cap goes in, and it comes back up
/// when it is let go of too soon. Once it is right in, it stays in.
/// </summary>
public class EndRunButton : PanelControl
{
    [Tooltip("How far the cap goes in, in its parent's space.")]
    [SerializeField] Vector3 travel;
    [Tooltip("Seconds it has to be held down.")]
    [SerializeField] float seconds = 0.9f;

    /// <summary>It is right in: the run is over.</summary>
    public event Action Ended;

    /// <summary>How far it has been held down, 0 to 1.</summary>
    public float Pushed { get; private set; }
    /// <summary>It has gone right in, and stays there.</summary>
    public bool Spent { get; private set; }

    Vector3 rest;
    float sunk, hintUntil;
    bool held;

    public override bool AcceptsScroll => false;
    public override string Gesture => Time.time < hintUntil ? "" : Loc.T("HOLD DOWN");
    public override string Label => held && !Spent ? $"{Name} {TerminalScreen.Meter(Pushed, 10, TerminalScreen.Red)}" : Time.time < hintUntil ? $"{Name}{Loc.Colon}{Loc.T("HOLD IT DOWN")}" : Name;

    public void Configure(string text, Vector3 goesIn)
    {
        label = text;
        travel = goesIn;
        ConfigureVoice(ControlVoice.Stop);
    }

    void Awake()
    {
        rest = transform.localPosition;
        LitBy(() => Spent ? GlowSignal.On : held ? new GlowSignal(GlowSignal.On, Pushed) : GlowSignal.Ready);
    }

    /// <summary>A mushroom that size is pushed with the palm, the fingers over its far side: held as a ball a little wider than it, its top where the cap's is, with the box for the fingers to keep off.</summary>
    public override HandShape Shape => HandShape.Ball;

    public override Grip Grasp(Vector3 eye, float side)
    {
        const float round = 0.042f;
        var up = transform.up;
        return new Grip
        {
            shape = HandShape.Ball, part = transform, centre = HandPoint - up * round, outward = up, axis = up, radius = round, stem = up * -0.02f, stemRadius = 0.04f,
        };
    }

    public override void Grab(Camera cam, Vector2 pointer)
    {
        if (Spent) return;
        held = true;
        Pushed = 0f;
        hintUntil = 0f;
        Touch(ControlTouch.Down);
    }

    public override void Release()
    {
        if (!held) return;
        held = false;
        if (Spent) return;
        Pushed = 0f;
        hintUntil = Time.time + 1.6f;
        Touch(ControlTouch.Up);
    }

    public override void Interact(int direction) { }

    void Update()
    {
        float dt = Time.deltaTime;
        if (held && !Spent)
        {
            Pushed = Mathf.Min(1f, Pushed + dt / seconds);
            if (Pushed >= 1f)
            {
                Spent = true;
                Touch(ControlTouch.Stop, 1f);
                Ended?.Invoke();
            }
        }
        // It gives a little at once, then goes in against its spring, and drops the last of the way.
        float goal = Spent ? 1f : held ? Mathf.Lerp(0.3f, 0.72f, Pushed) : 0f;
        sunk = Mathf.MoveTowards(sunk, goal, dt * 9f);
        transform.localPosition = rest + travel * sunk;
    }
}
