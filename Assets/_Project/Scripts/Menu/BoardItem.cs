using TMPro;
using UnityEngine;

/// <summary>
/// Something pinned to the case board that can be picked: a photograph of a subject, a protocol's card, the work order,
/// a note that leads elsewhere. It hangs from its pin (its own place is the pin's), swings a little when it is
/// touched, and comes away from the board while the pointer is on it. CaseBoard says what is on it.
/// </summary>
public class BoardItem : MonoBehaviour
{
    public enum Kind { Subject, Protocol, Order, Upgrades, Files, Back, Training }

    static readonly int ColorId = Shader.PropertyToID("_BaseColor"), MapId = Shader.PropertyToID("_BaseMap");

    [SerializeField] Kind kind;
    [SerializeField] int index;
    [Tooltip("What can be read on it, in the order the board fills it in.")]
    [SerializeField] TMP_Text[] lines;
    [Tooltip("The photograph on it, if it has one.")]
    [SerializeField] Renderer photo;
    [Tooltip("What lies over it while it is classified.")]
    [SerializeField] GameObject bars;
    [Tooltip("The paper itself, which is lit up under the pointer.")]
    [SerializeField] Renderer paper;

    Vector3 home;
    Quaternion turned;
    float lift, angle, spin;
    Color tone = Color.white;
    MaterialPropertyBlock block;

    public Kind What => kind;
    public int Index => index;
    public Vector3 Pin => transform.parent.TransformPoint(home);
    /// <summary>The pointer or the keys are on it; it is the one that was picked.</summary>
    public bool Hovered { get; private set; }
    public bool Picked { get; set; }

    public void Configure(Kind what, int which, TMP_Text[] texts, Renderer picture, GameObject over, Renderer sheet)
    {
        kind = what; index = which; lines = texts; photo = picture; bars = over; paper = sheet;
    }

    void Awake()
    {
        home = transform.localPosition;
        turned = transform.localRotation;
        block = new MaterialPropertyBlock();
        if (paper != null) tone = paper.sharedMaterial.GetColor(ColorId);
    }

    public void Hover(bool on)
    {
        if (on == Hovered) return;
        Hovered = on;
        if (on) Nudge(kind == Kind.Order ? 14f : 34f);
    }

    /// <summary>A touch sets it swinging.</summary>
    public void Nudge(float speed) => spin += (Random.value < 0.5f ? -1f : 1f) * speed;

    public void Write(int line, string text)
    {
        if (line < lines.Length && lines[line] != null && lines[line].text != text) lines[line].text = text;
    }

    /// <summary>Its photograph (none: black), and whether what is on it is barred.</summary>
    public void Show(Texture picture, bool barred)
    {
        if (bars != null) bars.SetActive(barred);
        if (photo == null) return;
        photo.GetPropertyBlock(block);
        block.SetTexture(MapId, picture != null ? picture : Texture2D.blackTexture);
        block.SetColor(ColorId, picture != null ? photo.sharedMaterial.GetColor(ColorId) : new Color(0.05f, 0.05f, 0.05f));
        photo.SetPropertyBlock(block);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);
        lift = Mathf.Lerp(lift, Hovered ? 1f : Picked ? 0.35f : 0f, 1f - Mathf.Exp(-12f * dt));
        // A pendulum with a lot of air about it.
        spin += (-angle * 90f - spin * 5.5f) * dt;
        angle += spin * dt;
        transform.localPosition = home + new Vector3(0f, 0.006f * lift, -0.026f * lift);
        transform.localRotation = Quaternion.Slerp(turned, Quaternion.identity, lift * 0.7f) * Quaternion.Euler(2.5f * lift, 0f, angle);
        transform.localScale = Vector3.one * (1f + 0.035f * lift);
        if (paper == null) return;
        paper.GetPropertyBlock(block);
        block.SetColor(ColorId, tone * (0.9f + 0.3f * lift));
        paper.SetPropertyBlock(block);
    }
}
