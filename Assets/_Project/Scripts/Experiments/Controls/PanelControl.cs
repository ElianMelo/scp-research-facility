using System;
using UnityEngine;

/// <summary>
/// A physical control on the operator's desk (button, knob, lever, slider, toggle). The left button
/// takes hold of it (a button goes down, a toggle is thrown) and lets go when it comes up; the mouse is free to
/// look about meanwhile. The scroll wheel works it, and so does the mouse while the right button is down
/// (a slider slides, a lever throws, a knob turns): the two add up. See OperatorInteraction.
/// The subject can spoil its contacts (Fail, see ControlFaults): it then does nothing until the
/// operator has worked it back to life by hand. Its light (ControlGlow) shows which state it is in.
/// </summary>
public abstract class PanelControl : MonoBehaviour, IClickable
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] protected string label = "CONTROL";
    [Tooltip("Renderers brightened while the operator points at this control. Defaults to this object's renderer.")]
    [SerializeField] Renderer[] highlight;
    [Tooltip("What it sounds like in the hand.")]
    [SerializeField] ControlVoice voice;

    MaterialPropertyBlock block;

    /// <summary>Told of every touch: which control, what the hand did with it, and how far along its travel it is (0 to 1). Set by OperatorInteraction.</summary>
    public static Action<PanelControl, ControlTouch, float> Feedback;

    protected void Touch(ControlTouch touch, float along = 0.5f)
    {
        if (touch != ControlTouch.Up) TouchedAt = Time.time;
        Feedback?.Invoke(this, touch, along);
    }

    /// <summary>When it was last pressed, moved a step or stopped: its light flares.</summary>
    public float TouchedAt { get; private set; } = -10f;

    /// <summary>What its light should show (ControlGlow), told by the room; without it the light goes by the control's own position.</summary>
    public Func<GlowSignal> Signal { get; private set; }

    public void LitBy(Func<GlowSignal> signal) => Signal = signal;

    public ControlVoice Voice => voice;

    public void ConfigureVoice(ControlVoice sound) => voice = sound;

    /// <summary>How the operator works this control, shown beside its name: PRESS, HOLD, WHEEL.</summary>
    public virtual string Gesture => Loc.T("PRESS");
    /// <summary>For one that is set to a place on its travel.</summary>
    protected static string ByWheel => Loc.F("WHEEL, OR {0} + MOUSE", GameKeys.Name(GameKey.ByHand));

    /// <summary>The hand took hold of the control. cam looks at it from where the operator was then, and stays there; pointer is where the hand is in that view.</summary>
    public virtual void Grab(Camera cam, Vector2 pointer) => Interact(1);

    /// <summary>It was the left button that took hold of it: what a click by itself does to it.</summary>
    public virtual void Click() { }

    /// <summary>Every frame while the left button is down and the mouse is only looking about: what holding on by itself does to it.</summary>
    public virtual void Keep(float dt) { }

    /// <summary>Every frame while the control is held; pointer (in screen pixels) moves with the mouse while the right button is down.</summary>
    public virtual void Hold(Camera cam, Vector2 pointer) { }

    /// <summary>The hand let go.</summary>
    public virtual void Release() { }

    /// <summary>Where the operator's hand takes hold of the control, in world space.</summary>
    public virtual Vector3 HandPoint => TopOf(transform);

    /// <summary>How the hand takes hold of it.</summary>
    public virtual HandShape Shape => HandShape.Press;

    /// <summary>
    /// What there is of it to take hold of, at its real size, for an operator with their eyes here and the hand of
    /// this side (-1 left, 1 right): the fingers close on that.
    /// </summary>
    public virtual Grip Grasp(Vector3 eye, float side)
    {
        var outward = Outward(eye);
        return new Grip { shape = HandShape.Press, part = Touched, centre = HandPoint, outward = outward, axis = outward, radius = 0.01f };
    }

    /// <summary>The part a fingertip goes on.</summary>
    protected virtual Transform Touched => transform;

    /// <summary>How far it has carried the hand round with it, from the middle of its travel.</summary>
    public virtual Quaternion HandTurn => Quaternion.identity;

    /// <summary>
    /// Which way its face looks, for an operator with their eyes here: up on a desk, out of a wall. A part of a
    /// larger strip may be modelled lying any way round, so one that would look away from the operator is taken
    /// to lie on the desk.
    /// </summary>
    public virtual Vector3 Outward(Vector3 eye)
    {
        var up = transform.up;
        var to = (eye - HandPoint).normalized;
        return Vector3.Dot(up, to) > 0.12f ? up : (Vector3.up + Vector3.ProjectOnPlane(to, Vector3.up) * 0.25f).normalized;
    }

    /// <summary>The top centre of a part: of its mesh, in the mesh's own up direction, or else of its collider.</summary>
    protected static Vector3 TopOf(Transform part)
    {
        var mf = part.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            var b = mf.sharedMesh.bounds;
            return part.TransformPoint(b.center + Vector3.up * b.extents.y);
        }
        var col = part.GetComponent<Collider>();
        if (col != null)
        {
            var b = col.bounds;
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }
        return part.position;
    }

    /// <summary>What the hover label shows, usually the control's name and current value.</summary>
    public virtual string Label => Name;

    /// <summary>The hover label: its name and setting, or, while its contacts fail, how far they are back.</summary>
    public string Caption => !Faulty ? Label : $"{Name}{Loc.Colon}<color={TerminalScreen.Red}>{Loc.T("NO CONTACT")}</color> {TerminalScreen.Meter(Contact, 8, TerminalScreen.Amber)}";

    /// <summary>What the hand has to do to it now.</summary>
    public string Action => Faulty ? Remedy : Gesture;

    // ---------------------------------------------------------------- faults

    /// <summary>The subject has spoiled its contacts: it does nothing until it has been worked loose.</summary>
    public bool Faulty { get; private set; }
    /// <summary>How much of the contact is back while it is faulty, 0 to 1.</summary>
    public float Contact { get; private set; } = 1f;
    /// <summary>What clears it: HIT IT, WORK IT LOOSE.</summary>
    public virtual string Remedy => Loc.T("WORK IT LOOSE");
    /// <summary>What it is called, in the player's language. The label itself is in English, and may be of two parts ("PROFILE: COLD").</summary>
    public string Name => Loc.Parts(label);

    /// <summary>Its contact went, and it came back.</summary>
    public event Action<PanelControl> Failed, Mended;
    float workedAt;

    public void Fail()
    {
        if (Faulty || Sealed) return;
        OnFail();
        Faulty = true;
        Contact = 0f;
        workedAt = Time.time;
        Failed?.Invoke(this);
    }

    /// <summary>As it fails, before it is stuck: a knob or a slider slips off its setting.</summary>
    protected virtual void OnFail() { }

    /// <summary>The operator's hand scraping the contacts clean.</summary>
    protected void Work(float amount)
    {
        if (!Faulty) return;
        workedAt = Time.time;
        Contact = Mathf.Clamp01(Contact + amount);
        if (Contact >= 1f) Mend();
    }

    public void Mend()
    {
        if (!Faulty) return;
        Faulty = false;
        Contact = 1f;
        TouchedAt = Time.time;
        Mended?.Invoke(this);
    }

    /// <summary>Left half done, it goes bad again.</summary>
    public void Neglect(float dt)
    {
        if (Faulty && Time.time - workedAt > 1.1f) Contact = Mathf.Max(0f, Contact - dt * 0.14f);
    }

    /// <summary>Twitches on its own while it is failing (0 to 1 of a small movement).</summary>
    public virtual void Twitch(float amount) { }

    /// <summary>Whether the scroll wheel works this control.</summary>
    public virtual bool AcceptsScroll => true;

    /// <summary>Whether the mouse moves it by hand, with the right button down.</summary>
    public virtual bool Drags => AcceptsScroll;

    /// <summary>
    /// How long the hand stays on it after the wheel's last notch, when only the wheel holds it (seconds): long enough
    /// to look up at the monitor, see what that did and go on turning.
    /// </summary>
    public virtual float RollHold => 3f;

    /// <summary>
    /// The scroll wheel went round so many notches (away from the operator: more) with the hand on the control. It
    /// adds to what the mouse has dragged it, and dragging goes on from there.
    /// </summary>
    public virtual void Roll(int notches)
    {
        for (int i = 0; i < Mathf.Abs(notches); i++) Interact(notches > 0 ? 1 : -1);
    }

    public void SetLabel(string text) => label = text;

    public void OnClick() => Interact(1);

    /// <summary>Interacts with the control; direction is +1 (forward) or -1 (backward).</summary>
    public abstract void Interact(int direction);

    public void SetHover(bool on)
    {
        hovering = on;
        ApplyTint();
    }

    /// <summary>The operator is pointing at it (or holding it).</summary>
    public bool Hovered => hovering;

    /// <summary>Pointed at, its lit parts brighten (ControlGlow), and the rest of it lifts a little in the same light.</summary>
    void ApplyTint()
    {
        if (highlight == null || highlight.Length == 0)
        {
            var own = GetComponent<Renderer>();
            highlight = own != null ? new[] { own } : new Renderer[0];
        }
        block ??= new MaterialPropertyBlock();
        foreach (var r in highlight)
        {
            if (r == null) continue;
            // Each of its materials keeps its own colour; lit plastic is ControlGlow's.
            var used = r.sharedMaterials;
            for (int i = 0; i < used.Length; i++)
            {
                if (used[i] == null || !used[i].HasProperty(BaseColorId)) continue;
                if (!hovering) { r.SetPropertyBlock(null, i); continue; }
                var baseColor = used[i].GetColor(BaseColorId);
                if (glow == null) TryGetComponent(out glow);
                var tint = baseColor * 1.35f + (glow != null ? glow.Colour : Color.white) * 0.022f;
                tint.a = baseColor.a;
                block.SetColor(BaseColorId, tint);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    public void SetHighlightRenderers(params Renderer[] renderers) => highlight = renderers;

    // ---------------------------------------------------------------- installation

    /// <summary>What a control is mounted on or labelled with, removed and fitted with it.</summary>
    static readonly string[] MountNames = { "TogglePlate", "SliderTrack", "DialPlate", "FreqDial", "RotaryDial", "ButtonHousing", "KeyBarrel", "VentBody" };

    [Tooltip("What the control is mounted on, when that is not to be looked for beside it.")]
    [SerializeField] Transform[] mounts;
    [SerializeField] bool knowsMounts;
    [Tooltip("The tag on the desk with its name, gone from it along with the control.")]
    [SerializeField] Transform nameTag;

    public void ConfigureTag(Transform tag) => nameTag = tag;

    /// <summary>Names what is removed and fitted along with this control (nothing, for a key that leaves its frame), instead of looking for it by MountNames.</summary>
    public void ConfigureMounts(params Transform[] parts)
    {
        mounts = parts;
        knowsMounts = true;
    }

    /// <summary>
    /// Not fitted to the desk yet: the research grid hasn't authorized it. The control, its mount and
    /// its light (ControlGlow sees to that) are gone from the desk (a zone of a larger part is cut out of that part's mesh), and
    /// nothing can touch it. Authorized during a run, it is fitted in front of the operator.
    /// </summary>
    public bool Sealed { get; private set; }

    bool hovering;
    ControlGlow glow;
    Renderer[] parts;
    Transform[] moved;
    Vector3[] restScales;
    Coroutine fitting;

    /// <summary>A zone of a larger part (a button of a strip): its own collider, no mesh of its own.</summary>
    bool IsZone => GetComponent<Renderer>() == null && GetComponent<BoxCollider>() != null &&
                   transform.parent != null && transform.parent.GetComponent<MeshFilter>() != null;

    public void SetSealed(bool on)
    {
        if (Sealed == on) return;
        Sealed = on;
        if (on && hovering) SetHover(false);
        if (on) Mend();
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = !on;

        if (IsZone)
        {
            var mask = transform.parent.GetComponent<ZoneMask>();
            if (mask == null) mask = transform.parent.gameObject.AddComponent<ZoneMask>();
            mask.SetHidden(GetComponent<BoxCollider>(), on);
            return;
        }

        if (parts == null)
        {
            var mounts = FindMounts();
            var list = new System.Collections.Generic.List<Renderer>(GetComponentsInChildren<Renderer>(true));
            foreach (var m in mounts) list.AddRange(m.GetComponentsInChildren<Renderer>(true));
            parts = list.ToArray();
            mounts.Insert(0, transform);
            moved = mounts.ToArray();
            restScales = Array.ConvertAll(moved, t => t.localScale);
        }
        foreach (var r in parts) if (r != null) r.enabled = !on;
        for (int i = 1; i < moved.Length; i++)
            foreach (var c in moved[i].GetComponentsInChildren<Collider>(true)) c.enabled = !on;

        if (fitting != null) { StopCoroutine(fitting); fitting = null; RestoreScale(); }
        // Fitted mid-run (authorized from the override panel): it drops into place.
        if (!on && isActiveAndEnabled && Time.timeSinceLevelLoad > 0.5f) fitting = StartCoroutine(Fit());
    }

    /// <summary>The control's name tag and its mount: of each kind of mount, the nearest one beside it.</summary>
    System.Collections.Generic.List<Transform> FindMounts()
    {
        var found = new System.Collections.Generic.List<Transform>();
        if (nameTag != null) found.Add(nameTag);
        if (knowsMounts)
        {
            if (mounts != null) foreach (var m in mounts) if (m != null) found.Add(m);
            return found;
        }
        var parent = transform.parent;
        if (parent == null) return found;
        foreach (var kind in MountNames)
        {
            Transform best = null;
            // The vent's pipework is far bigger than a desk part's mount.
            float bestDistance = kind == "VentBody" ? 0.4f : 0.09f;
            foreach (Transform t in parent)
            {
                if (t == transform || t.name != kind) continue;
                var r = t.GetComponent<Renderer>();
                float d = Vector3.Distance(r != null ? r.bounds.ClosestPoint(transform.position) : t.position, transform.position);
                if (d < bestDistance) { bestDistance = d; best = t; }
            }
            if (best != null) found.Add(best);
        }
        return found;
    }

    System.Collections.IEnumerator Fit()
    {
        const float duration = 0.45f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            // Ease out with a little overshoot, as if set down hard.
            float k = t / duration;
            float s = 1f + 2.2f * Mathf.Pow(k - 1f, 3) + 1.2f * Mathf.Pow(k - 1f, 2);
            for (int i = 0; i < moved.Length; i++) moved[i].localScale = restScales[i] * Mathf.Max(0.05f, s);
            yield return null;
        }
        RestoreScale();
        Touch(ControlTouch.Fitted);
        fitting = null;
    }

    void RestoreScale()
    {
        if (restScales == null) return;
        for (int i = 0; i < moved.Length; i++) moved[i].localScale = restScales[i];
    }
}
