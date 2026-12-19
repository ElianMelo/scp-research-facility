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
        if (highlight == null || highlight.Length == 0)
        {
            var own = GetComponent<Renderer>();
            highlight = own != null ? new[] { own } : new Renderer[0];
        }
        block ??= new MaterialPropertyBlock();
        foreach (var r in highlight)
        {
            if (r == null) continue;
            if (!on) { r.SetPropertyBlock(null); continue; }
            var mat = r.sharedMaterial;
            var baseColor = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
            block.SetColor(BaseColorId, baseColor * 1.7f + new Color(0.05f, 0.12f, 0.05f, 0f));
            r.SetPropertyBlock(block);
        }
    }

    public void SetHighlightRenderers(params Renderer[] renderers) => highlight = renderers;
}
