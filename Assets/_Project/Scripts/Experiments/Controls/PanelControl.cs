using UnityEngine;

/// <summary>
/// A physical control on the operator's desk (button, knob, lever, slider, toggle). The operator
/// points at it with the mouse: left click interacts forward (+1), right click backward (-1), and
/// the scroll wheel steps controls that accept it. See OperatorInteraction.
/// </summary>
public abstract class PanelControl : MonoBehaviour, IClickable
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] protected string label = "CONTROL";
    [Tooltip("Renderers brightened while the operator points at this control. Defaults to this object's renderer.")]
    [SerializeField] Renderer[] highlight;

    MaterialPropertyBlock block;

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
