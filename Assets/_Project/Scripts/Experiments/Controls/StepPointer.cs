using UnityEngine;

/// <summary>A marker that runs along a scale as a control is worked, as the pointer behind a radio's glass follows its tuning knob.</summary>
public class StepPointer : MonoBehaviour
{
    [SerializeField] StepControl control;
    [SerializeField] Vector3 first, last;

    /// <summary>first and last: where it stands at the control's first and last step, in its parent's space.</summary>
    public void Configure(StepControl source, Vector3 from, Vector3 to)
    {
        control = source; first = from; last = to;
        transform.localPosition = Vector3.Lerp(first, last, control.Normalized);
    }

    void Update() =>
        transform.localPosition = Vector3.Lerp(transform.localPosition, Vector3.Lerp(first, last, control.Normalized), 1f - Mathf.Exp(-14f * Time.deltaTime));
}
