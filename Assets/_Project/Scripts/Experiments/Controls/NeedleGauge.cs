using UnityEngine;

/// <summary>What one of the desk's dials reads: its name, what is printed at both ends of its scale, and where its red begins (1: nowhere).</summary>
public readonly struct Instrument
{
    public readonly string Name, Low, High;
    public readonly float Red;

    public Instrument(string name, string low, string high, float red = 1f)
    {
        Name = name; Low = low; High = high; Red = red;
    }
}

/// <summary>
/// A dial in the face of the desk, reading one of the experiment's instruments
/// (ExperimentController.Reading). The needle has weight: it swings past and settles, trembles a
/// little when it reads high, and jumps about while the subject is interfering.
/// </summary>
public class NeedleGauge : MonoBehaviour
{
    /// <summary>Degrees the needle sweeps from one end of its scale to the other.</summary>
    public const float Sweep = 240f;

    [SerializeField] ExperimentController experiment;
    [SerializeField] int instrument;
    [Tooltip("Turned about its own up; it points at the middle of the scale as authored.")]
    [SerializeField] Transform needle;
    [SerializeField] float stiffness = 60f, damping = 7f;

    Quaternion rest;
    float value, velocity, kick, nextKick;

    public void Configure(ExperimentController source, int index, Transform hand)
    {
        experiment = source; instrument = index; needle = hand;
    }

    void Awake()
    {
        rest = needle.localRotation;
        Turn();
    }

    void Update()
    {
        // Long frames would make the spring overshoot for ever.
        float dt = Mathf.Min(Time.deltaTime, 0.04f);
        float target = Mathf.Clamp01(experiment.Reading(instrument));
        var interference = experiment.Interference;
        int stage = interference != null && interference.Active != Anomaly.None ? interference.Stage : 0;
        if (stage > 0 && Time.time >= nextKick)
        {
            kick = Random.value < 0.4f ? 0f : Random.Range(-0.5f, 0.6f) * stage / 3f;
            nextKick = Time.time + Random.Range(0.08f, 0.9f) / stage;
        }
        else if (stage == 0) kick = 0f;
        target += kick + (Mathf.PerlinNoise(Time.time * 9f, instrument * 7.3f) - 0.5f) * 0.035f * target;
        velocity += ((target - value) * stiffness - velocity * damping) * dt;
        value += velocity * dt;
        // It knocks against its stops.
        if (value < 0f || value > 1f)
        {
            value = Mathf.Clamp01(value);
            velocity *= -0.25f;
        }
        Turn();
    }

    void Turn() => needle.localRotation = rest * Quaternion.Euler(0f, (value - 0.5f) * Sweep, 0f);
}
