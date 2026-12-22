using System;
using UnityEngine;

/// <summary>
/// A physical control on the operator's desk (button, knob, lever, slider, toggle). The operator
/// works it by hand with the mouse: holding the left button grabs it (a button goes down while
/// held), moving the mouse drags it (a slider slides, a lever throws, a knob turns), releasing
/// lets go. The scroll wheel steps controls that accept it. See OperatorInteraction.
/// </summary>
public abstract class PanelControl : MonoBehaviour, IClickable
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] protected string label = "CONTROL";
    [Tooltip("Renderers brightened while the operator points at this control. Defaults to this object's renderer.")]
    [SerializeField] Renderer[] highlight;

    MaterialPropertyBlock block;

    /// <summary>Played on each detent, press and release (pitch); set by OperatorInteraction.</summary>
    public static Action<float> Feedback;

    protected static void Click(float pitch = 1f) => Feedback?.Invoke(pitch);

    /// <summary>The hand movement this control takes, shown beside its name: PRESS, DRAG, TURN.</summary>
    public virtual string Gesture => "PRESS";

    /// <summary>The left button went down on the control.</summary>
    public virtual void Grab(Camera cam, Vector2 pointer) => Interact(1);

    /// <summary>The mouse moved while the control is held (pointer in screen pixels).</summary>
    public virtual void Hold(Camera cam, Vector2 pointer) { }

    /// <summary>The left button was released.</summary>
    public virtual void Release() { }

    /// <summary>Where the operator's hand takes hold of the control, in world space.</summary>
    public virtual Vector3 HandPoint => TopOf(transform);

    /// <summary>Whether the hand closes round the control (lever, slider, knob) rather than pressing it with a finger.</summary>
    public virtual bool Gripped => false;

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
    public virtual string Label => label;

    /// <summary>Whether the scroll wheel steps this control.</summary>
    public virtual bool AcceptsScroll => true;

    public void SetLabel(string text) => label = text;

    public void OnClick() => Interact(1);

    /// <summary>Interacts with the control; direction is +1 (forward) or -1 (backward).</summary>
    public abstract void Interact(int direction);

    public void SetHover(bool on)
    {
        hovering = on;
        ApplyTint();
    }

    /// <summary>Brightened while pointed at.</summary>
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
            if (!hovering) { r.SetPropertyBlock(null); continue; }
            var mat = r.sharedMaterial;
            var baseColor = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
            var tint = baseColor * 1.7f + new Color(0.05f, 0.12f, 0.05f, 0f);
            tint.a = baseColor.a;
            block.SetColor(BaseColorId, tint);
            r.SetPropertyBlock(block);
        }
    }

    public void SetHighlightRenderers(params Renderer[] renderers) => highlight = renderers;

    // ---------------------------------------------------------------- installation

    /// <summary>What a control is mounted on or labelled with, removed and fitted with it.</summary>
    static readonly string[] MountNames = { "TogglePlate", "SliderTrack", "FreqDial", "RotaryDial", "ButtonHousing", "Label", "VentBody" };

    /// <summary>
    /// Not fitted to the desk yet: the research grid hasn't authorized it. The control, its mount and
    /// its lamp are gone from the desk (a zone of a larger part is cut out of that part's mesh), and
    /// nothing can touch it. Authorized during a run, it is fitted in front of the operator.
    /// </summary>
    public bool Sealed { get; private set; }

    bool hovering;
    Renderer[] parts;
    Transform[] moved;
    Vector3[] restScales;
    Coroutine fitting;

    /// <summary>The lamp beside the control that lights when it is on, if it has one.</summary>
    protected virtual Light IndicatorLamp => null;

    /// <summary>A zone of a larger part (a button of a strip): its own collider, no mesh of its own.</summary>
    bool IsZone => GetComponent<Renderer>() == null && GetComponent<BoxCollider>() != null &&
                   transform.parent != null && transform.parent.GetComponent<MeshFilter>() != null;

    public void SetSealed(bool on)
    {
        if (Sealed == on) return;
        Sealed = on;
        if (on && hovering) SetHover(false);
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
        var lamp = IndicatorLamp;
        if (lamp != null) lamp.enabled = !on;

        if (fitting != null) { StopCoroutine(fitting); fitting = null; RestoreScale(); }
        // Fitted mid-run (authorized from the override panel): it drops into place.
        if (!on && isActiveAndEnabled && Time.timeSinceLevelLoad > 0.5f) fitting = StartCoroutine(Fit());
    }

    /// <summary>The control's mount and label: of each kind, the nearest one beside it.</summary>
    System.Collections.Generic.List<Transform> FindMounts()
    {
        var found = new System.Collections.Generic.List<Transform>();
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
        Click(1.25f);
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
        Click(0.8f);
        fitting = null;
    }

    void RestoreScale()
    {
        if (restScales == null) return;
        for (int i = 0; i < moved.Length; i++) moved[i].localScale = restScales[i];
    }
}
