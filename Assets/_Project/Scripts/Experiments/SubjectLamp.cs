using UnityEngine;

/// <summary>
/// Two lamps that light only the subject, so it stands out from its chamber on a dim 320x240 feed: one
/// from beside the camera, one from behind it that draws its outline. They follow it about, and they
/// are as bright as the chamber's own lamp is, so they fail, flicker and go out with it.
/// </summary>
public class SubjectLamp : MonoBehaviour
{
    /// <summary>The rendering layer (one the project defines: "Light Layer 5") that only the subject is on.</summary>
    public const int Layer = 5;

    [SerializeField] ExperimentController experiment;
    [SerializeField] Transform observer;
    [Tooltip("The chamber's own lamp: these follow its brightness.")]
    [SerializeField] Light chamberLamp;
    [SerializeField] Light key, rim;

    Transform subject;
    SubjectMotion motion;
    float full, keyFull, rimFull;
    Vector3 at;

    public void Configure(ExperimentController e, Transform camera, Light lamp, Light front, Light back)
    {
        experiment = e; observer = camera; chamberLamp = lamp; key = front; rim = back;
    }

    void Start()
    {
        subject = experiment != null ? experiment.Subject : null;
        if (subject == null || observer == null) { enabled = false; return; }
        motion = subject.GetComponent<SubjectMotion>();
        Take(subject);
        full = chamberLamp != null ? Mathf.Max(0.01f, chamberLamp.intensity) : 1f;
        float lit = experiment.Profile != null ? experiment.Profile.Lamp : 1f;
        keyFull = key.intensity * lit;
        rimFull = rim.intensity * lit;
    }

    static void Take(Transform model)
    {
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= 1u << Layer;
    }

    /// <summary>Lights a subject standing still, outside play (the menu's stills).</summary>
    public void Pose(Transform model, SubjectProfile profile)
    {
        if (model == null || observer == null) return;
        Take(model);
        var m = model.GetComponent<SubjectMotion>();
        Surround(model.position + Vector3.up * (m != null ? m.Height * 0.6f : 1.1f));
        // The next model is lit from the same two lamps: scale from what they were built with.
        if (keyFull <= 0f) { keyFull = key.intensity; rimFull = rim.intensity; }
        key.intensity = keyFull * profile.Lamp;
        rim.intensity = rimFull * profile.Lamp;
    }

    void LateUpdate()
    {
        // It is followed at once: 650 is never seen on its way.
        Surround(subject.position + Vector3.up * (motion != null ? motion.Height * 0.6f : 1.1f));
        float level = chamberLamp == null ? 1f : chamberLamp.isActiveAndEnabled ? chamberLamp.intensity / full : 0f;
        key.intensity = keyFull * level;
        rim.intensity = rimFull * level;
    }

    /// <summary>Puts the lamps before and behind a point, as the camera sees it.</summary>
    void Surround(Vector3 middle)
    {
        at = middle;
        var back = at - observer.position;
        back.y = 0f;
        back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward;
        var side = Vector3.Cross(Vector3.up, back);
        Aim(key, at - back * 1.9f - side * 1.5f + Vector3.up * 0.9f);
        Aim(rim, at + back * 1.6f + side * 0.9f + Vector3.up * 1.3f);
    }

    void Aim(Light lamp, Vector3 from) => lamp.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
}
