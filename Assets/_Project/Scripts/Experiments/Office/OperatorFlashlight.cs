using UnityEngine;

/// <summary>
/// The operator's flashlight: held on with F, it swings a little behind the head and runs down
/// quickly, browning out before it dies, and charges again slowly in its cradle. It is the only
/// light the operator can point: held on a figure in the halls, on a shadow on the wall or on somebody at the
/// end of a corridor that isn't there, it makes them go (BeamBurn), and the subject quiets a little.
/// </summary>
public class OperatorFlashlight : MonoBehaviour
{
    [SerializeField] Light beam;
    [SerializeField] OperatorInteraction view;
    [Tooltip("Seconds it burns on a full charge, and seconds to charge again from empty.")]
    [SerializeField] float burnSeconds = 13f;
    [SerializeField] float chargeSeconds = 22f;

    float charge = 1f, full, level;
    float failUntil, failLevel;
    bool on, spent, lit;
    Quaternion aim;

    public bool On => on && level > 0.15f;
    public float Charge => charge;
    /// <summary>How brightly it burns now, 0 to 1, and the lamp itself.</summary>
    public float Level => level;
    public Light Beam => beam;
    /// <summary>Something near it makes it fail: 0 to 1.</summary>
    public float Trouble { get; set; }
    /// <summary>Holds it on without the key, for tests.</summary>
    public bool Forced { get; set; }

    public void Configure(Light spot, OperatorInteraction head) { beam = spot; view = head; }

    void Awake()
    {
        if (beam == null) { enabled = false; return; }
        full = beam.intensity;
        beam.intensity = 0f;
        beam.enabled = false;
        aim = view != null ? view.transform.rotation : Quaternion.identity;
    }

    /// <summary>It drops out for a moment.</summary>
    public void Falter(float seconds) { failUntil = Time.time + seconds; failLevel = 0f; }

    /// <summary>Whether the beam falls on a point (within its bright middle).</summary>
    public bool Lights(Vector3 point)
    {
        if (!On) return false;
        var to = point - beam.transform.position;
        return to.magnitude < beam.range * 0.95f && Vector3.Angle(beam.transform.forward, to) < beam.spotAngle * 0.42f;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime, t = Time.time;
        if (!GameSettings.LightToggles.On) lit = GameKeys.Held(GameKey.Flashlight);
        else if (spent) lit = false;
        else if (GameKeys.Pressed(GameKey.Flashlight) && !FacilityUi.ModalOpen) lit = !lit;
        bool held = Forced || lit;
        bool want = held && !spent && view != null && !view.Locked && !FacilityUi.ModalOpen;
        if (want != on)
        {
            on = want;
            OfficeAmbience.At(transform.position + transform.right * 0.2f, OfficeAudio.Switch(), 0.5f);
        }
        if (!held) spent = false;
        if (on)
        {
            charge -= dt / burnSeconds;
            if (charge <= 0f) { charge = 0f; spent = true; }
        }
        else charge = Mathf.Min(1f, charge + dt / chargeSeconds);

        // It browns out as it runs down, and stutters near things that shouldn't be there.
        float strain = Mathf.Max(Mathf.InverseLerp(0.3f, 0f, charge) * 0.8f, Trouble);
        if (t >= failUntil && Random.value < strain * dt * 7f) { failUntil = t + Random.Range(0.03f, 0.16f); failLevel = Random.Range(0f, 0.35f); }
        float goal = on ? Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0f, 0.35f, charge)) * (t < failUntil ? failLevel : 1f) : 0f;
        level = Mathf.MoveTowards(level, goal, dt * (goal > level ? 14f : 22f));
        beam.enabled = level > 0.005f;
        beam.intensity = full * level;

        // In the right hand, a moment behind the eyes.
        var head = transform.rotation * Quaternion.Euler(0.6f, -1.2f, 0f);
        aim = Quaternion.Slerp(aim, head, 1f - Mathf.Exp(-11f * dt));
        beam.transform.rotation = aim * Quaternion.Euler(Mathf.Sin(t * 1.9f) * 0.35f, Mathf.Sin(t * 1.3f + 1f) * 0.45f, 0f);
        beam.transform.position = transform.position + transform.rotation * new Vector3(0.17f, -0.2f, 0.12f);
    }
}
