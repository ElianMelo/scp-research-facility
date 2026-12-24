using System;
using UnityEngine;

/// <summary>
/// The heavy handle of a countermeasure station: the cylinder of a lock that is being picked. It is pulled
/// round against whatever the station is holding back, and goes only as far as the setting is good
/// (Ceiling): a little when it is far off, nearly all the way when it is close, right over when it is
/// right. Against its stop it shudders under the hand; forced there it slips, is thrown back and costs
/// time. Let go of, it springs back. A thin red hand stays at the furthest it has been, so that this pull
/// can be told from the best one. It never says how far off a setting is in any other way.
/// </summary>
public class ReleaseHandle : PanelControl
{
    [Tooltip("The arm, turned about its own Z: clockwise as the operator sees it.")]
    [SerializeField] Transform arm;
    [SerializeField] Transform rider;
    [Tooltip("Degrees clockwise from straight up, at rest and right over.")]
    [SerializeField] float rest = -14f, over = 86f;
    [Tooltip("Where the hand takes hold, in the arm's space.")]
    [SerializeField] Vector3 grip = new Vector3(0f, 0.15f, -0.07f);
    [Tooltip("The ball on it, and the stub that stands on: how thick each is (radius).")]
    [SerializeField] float ball = 0.0225f, stub = 0.0085f;
    [Tooltip("Of the whole turn, per second, when it is only held and not dragged round.")]
    [SerializeField] float pull = 0.85f;
    [Tooltip("Seconds for the whole turn, and against its stop before it slips.")]
    [SerializeField] float stroke = 0.75f, patience = 1.8f;

    /// <summary>How far it would go now, 0 to 1; told by the station.</summary>
    public Func<float> Ceiling { get; set; }
    /// <summary>Why it won't be pulled at all, or null.</summary>
    public Func<string> Refusal { get; set; }
    /// <summary>What is said beside it, for a while.</summary>
    public string Note { get; private set; }

    /// <summary>How far round it is, 0 to 1.</summary>
    public float Turn { get; private set; }
    /// <summary>The furthest it has been since Clear.</summary>
    public float Best { get; private set; }
    /// <summary>How near it is to slipping, 0 to 1.</summary>
    public float Strain { get; private set; }
    /// <summary>It is being pulled, and hasn't slipped or been refused.</summary>
    public bool Pulling => held && !spent && refused == null;
    /// <summary>It has come up against its stop.</summary>
    public bool Stopped { get; private set; }

    /// <summary>More or less patience before it slips (research), and how much faster it wears just here.</summary>
    public float Patience { get; set; } = 1f;
    public float Hard { get; set; } = 1f;

    public event Action Pulled, Slipped, Opened, LetGo;
    public event Action<string> Refused;

    bool held, spent;
    string refused;
    float asked, shownBest, noteUntil, shake;
    // How far round the mouse has it and what the wheel adds to that; and which way the wheel pulls.
    float dragged, rolled;
    int way;
    int notch;
    Vector2 startPointer;
    Quaternion restTurn, riderTurn;

    public override float RollHold => 0.7f;
    public override string Gesture => Loc.T("HOLD TO PULL");
    public override HandShape Shape => HandShape.Ball;
    public override string Label => Strain > 0.45f && Pulling ? $"{Name}{Loc.Colon}<color={TerminalScreen.Red}>{Loc.T("STRAINING. LET GO")}</color>" : Time.time < noteUntil ? $"{Name}{Loc.Colon}{Note}" : Name;

    public void Configure(string text, Transform turning, Transform hand, float from, float to, Vector3 hold)
    {
        label = text; arm = turning; rider = hand; rest = from; over = to; grip = hold;
        ConfigureVoice(ControlVoice.Handle);
    }

    void Awake()
    {
        restTurn = arm.localRotation;
        riderTurn = rider.localRotation;
        Pose();
    }

    public override Vector3 HandPoint => arm.TransformPoint(grip);
    public override Vector3 Outward(Vector3 eye) => -transform.forward;
    public override Grip Grasp(Vector3 eye, float side) => new Grip
    {
        shape = HandShape.Ball, part = arm, slips = true, centre = HandPoint, outward = -transform.forward, axis = -transform.forward, radius = ball, stem = transform.forward * 0.045f, stemRadius = stub,
    };
    // The grip is a ball: it turns in the hand, and takes the wrist only a little way with it.
    public override Quaternion HandTurn => Quaternion.AngleAxis((Turn - 0.4f) * 42f, -transform.forward);

    /// <summary>A few words beside the handle.</summary>
    public void Say(string words, float seconds = 3.5f)
    {
        Note = words;
        noteUntil = Time.time + seconds;
    }

    /// <summary>A new search: the red hand goes back to the start.</summary>
    public void Clear() => Best = 0f;

    // ---------------------------------------------------------------- the hand

    public override void Grab(Camera cam, Vector2 pointer)
    {
        if (Sealed) return;
        held = true;
        spent = false;
        asked = dragged = rolled = 0f;
        way = 0;
        Strain = 0f;
        startPointer = pointer;
        notch = 0;
        noteUntil = 0f;
        Touch(ControlTouch.Down, 0f);
        refused = Refusal?.Invoke();
        if (refused != null) { Say(refused, 2.5f); Refused?.Invoke(refused); }
        else Pulled?.Invoke();
    }

    public override void Hold(Camera cam, Vector2 pointer)
    {
        if (!held) return;
        // Along the line its grip travels: down, across, or round with it all do.
        var path = At(cam, 1f) - At(cam, 0f);
        if (path.sqrMagnitude > 1f) dragged = Vector2.Dot(pointer - startPointer, path) / path.sqrMagnitude;
        asked = Mathf.Clamp01(dragged + rolled);
    }

    /// <summary>Held on to, it is pulled round steadily, until it is let go of.</summary>
    public override void Keep(float dt)
    {
        if (!held) return;
        asked = Mathf.Clamp01(asked + pull * dt);
        rolled = asked - dragged;
    }

    /// <summary>The wheel pulls it round as well, whichever way it is turned first; turned back, it eases off.</summary>
    public override void Roll(int notches)
    {
        if (!held || notches == 0) return;
        if (way == 0) way = notches > 0 ? 1 : -1;
        asked = Mathf.Clamp01(asked + notches * way * 0.09f);
        rolled = asked - dragged;
    }

    public override void Release()
    {
        if (!held) return;
        bool pulled = Pulling;
        held = false;
        Touch(ControlTouch.Up, Turn);
        if (pulled) LetGo?.Invoke();
    }

    public override void Interact(int direction) { }

    Vector2 At(Camera cam, float t) =>
        cam.WorldToScreenPoint((arm.parent != null ? arm.parent.rotation : Quaternion.identity) * restTurn * Quaternion.AngleAxis(Mathf.Lerp(rest, over, t), Vector3.back) * grip + arm.position);

    // ---------------------------------------------------------------- the mechanism

    void Update()
    {
        // A long frame must not carry it past its stop or wear it out at once.
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (held && !spent)
        {
            float ceiling = refused != null ? 0.03f : Mathf.Clamp01(Ceiling != null ? Ceiling() : 0f);
            // Heavier the further it is round.
            Turn = Mathf.MoveTowards(Turn, Mathf.Min(asked, ceiling), dt / stroke * Mathf.Lerp(1.25f, 0.8f, Turn));
            bool against = asked > Turn + 0.03f && Turn >= ceiling - 0.004f && ceiling < 0.999f;
            if (against && !Stopped) Touch(ControlTouch.Stop, Turn);
            Stopped = against;
            if (refused == null)
            {
                Strain = against ? Strain + dt * Hard / (patience * Mathf.Max(0.2f, Patience)) : Mathf.MoveTowards(Strain, 0f, dt * 0.9f);
                if (Turn > Best) Best = Turn;
                if (Turn >= 0.995f) { spent = true; Strain = 0f; Stopped = false; Opened?.Invoke(); }
                else if (Strain >= 1f) { spent = true; Strain = 0f; Stopped = false; Slipped?.Invoke(); }
            }
        }
        else
        {
            Stopped = false;
            Strain = Mathf.MoveTowards(Strain, 0f, dt * 3f);
            // It stays over for a moment when it has opened, with the hand on it.
            if (!(held && Turn >= 0.995f)) Turn = Mathf.MoveTowards(Turn, 0f, dt * (spent ? 6f : 3.6f));
        }
        int now = Mathf.FloorToInt(Turn * 20f);
        if (now > notch && Pulling) Touch(ControlTouch.Step, Turn);
        notch = now;
        shake = Mathf.Lerp(shake, Stopped ? 0.35f + Strain * 1.9f : 0f, 1f - Mathf.Exp(-dt * 24f));
        shownBest = Mathf.MoveTowards(shownBest, Best, dt * (Best > shownBest ? 20f : 1.6f));
        Pose();
    }

    void Pose()
    {
        float t = Time.time * 17f;
        float judder = shake * ((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2.2f + (Mathf.PerlinNoise(t * 2.7f, 5.1f) - 0.5f) * 1.2f);
        arm.localRotation = restTurn * Quaternion.AngleAxis(Mathf.Lerp(rest, over, Turn) + judder, Vector3.back);
        rider.localRotation = riderTurn * Quaternion.AngleAxis(Mathf.Lerp(rest, over, shownBest), Vector3.back);
    }
}
