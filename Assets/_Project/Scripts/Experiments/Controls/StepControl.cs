using System;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// A control with a fixed set of positions: a knob with detents, a lever, a toggle, a slider.
/// Each step turns and/or moves its moving part between two poses, measured from the part's
/// authored pose. An optional lamp lights up when the control is past its first step.
/// </summary>
public class StepControl : PanelControl
{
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

    [Header("Lamp")]
    [SerializeField] Light lamp;
    [SerializeField] float lampIntensity = 0.6f;

    public event Action<int> Changed;

    public int Index => index;
    public int Count => steps.Length;
    public string Value => steps.Length > 0 ? steps[Mathf.Clamp(index, 0, steps.Length - 1)] : "";
    public float Normalized => steps.Length > 1 ? index / (float)(steps.Length - 1) : 0f;
    public override string Label => $"{label}: {Value}";

    Quaternion restRotation;
    Vector3 restPosition;
    bool captured;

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

    public void ConfigureLamp(Light light, float intensity)
    {
        lamp = light;
        lampIntensity = intensity;
    }

    public override void Interact(int direction)
    {
        int next = index + direction;
        if (wrap) next = (next % steps.Length + steps.Length) % steps.Length;
        else next = Mathf.Clamp(next, 0, steps.Length - 1);
        SetIndex(next, true);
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
        if (lamp != null) lamp.intensity = index > 0 ? lampIntensity : 0f;
        float t = Normalized;
        var rot = restRotation * Quaternion.AngleAxis(Mathf.Lerp(angleFirst, angleLast, t), localAxis);
        var pos = restPosition + Vector3.Lerp(offsetFirst, offsetLast, t);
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
