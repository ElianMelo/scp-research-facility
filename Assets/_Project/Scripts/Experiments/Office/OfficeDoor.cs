using System;
using UnityEngine;

/// <summary>
/// One of the control room's two doors: a steel shutter that drops when its button is pressed and is
/// held down by a hydraulic charge that runs out, so it can't be kept shut. While it is down nothing
/// gets in, and whatever is outside beats on it. It takes a while to recharge. The button's own light
/// shows it, its ring filled to the charge: green open and charged, red down, amber recharging.
/// </summary>
public class OfficeDoor : MonoBehaviour
{
    [SerializeField] string doorName = "DOOR";
    [SerializeField] Transform shutter;
    [Tooltip("How far the shutter rises when open (metres).")]
    [SerializeField] float travel = 2.1f;
    [SerializeField] PushButton button;
    [Tooltip("The point of the doorway, on the hall's side.")]
    [SerializeField] Vector3 threshold;
    [Tooltip("Seconds the charge holds the shutter down, and seconds to charge it again from empty.")]
    [SerializeField] float holdSeconds = 9f;
    [SerializeField] float rechargeSeconds = 14f;

    float charge = 1f;
    float drop;          // 0 open, 1 down
    float speed;
    bool down;
    bool rising, driven;
    float shake, shakePhase, dent;
    Vector3 rest;
    AudioSource motor;

    public string DoorName => doorName;
    public Vector3 Threshold => threshold;
    public PushButton Button => button;
    /// <summary>The way through it into the room, and the place on the floor that the shutter comes down on.</summary>
    public Vector3 Inward
    {
        get
        {
            var way = Vector3.ProjectOnPlane(shutter != null ? shutter.forward : -threshold, Vector3.up).normalized;
            return Vector3.Dot(way, threshold) > 0f ? -way : way;
        }
    }
    public Vector3 Sill => shutter != null ? new Vector3(shutter.position.x, threshold.y, shutter.position.z) : threshold;
    /// <summary>The shutter is all the way down: nothing gets through.</summary>
    public bool Shut => drop > 0.93f;
    public bool Closing => down;
    public float Charge => charge;

    /// <summary>The shutter hit the floor, and lifted off it again.</summary>
    public event Action<OfficeDoor> Slammed, Opened;

    public void Configure(string label, Transform panel, float rise, Vector3 outside)
    {
        doorName = label; shutter = panel; travel = rise; threshold = outside;
    }

    public void ConfigureButton(PushButton press) => button = press;

    void Awake()
    {
        if (shutter != null) rest = shutter.localPosition;
        var go = new GameObject("Audio_Shutter");
        go.transform.SetParent(transform, false);
        go.transform.position = threshold + Vector3.up * 1.4f;
        motor = OfficeAmbience.Source(go, 1f, 10f);
        motor.loop = true;
        motor.clip = OfficeAudio.ShutterMotor();
        Pose();
    }

    void Start()
    {
        if (button == null) return;
        button.Pressed += Toggle;
        button.LitBy(ButtonLight);
    }

    void OnDestroy()
    {
        if (button != null) button.Pressed -= Toggle;
    }

    /// <summary>The operator's button: drops the shutter, or lets it up again.</summary>
    public void Toggle()
    {
        if (down) { Raise(); return; }
        if (charge < 0.25f)
        {
            OfficeAmbience.At(threshold + Vector3.up * 1.4f, AnomalyAudio.Buzzer(), 0.35f);
            return;
        }
        down = true;
        rising = false;
        speed = 0f;
        OfficeAmbience.At(threshold + Vector3.up * 2f, OfficeAudio.Latch(), 0.6f);
    }

    public void Raise()
    {
        if (!down) return;
        down = false;
        rising = true;
        OfficeAmbience.At(threshold + Vector3.up * 2f, OfficeAudio.Latch(), 0.5f);
    }

    /// <summary>From now on a scene has it (Ending): where its shutter is, 0 up to 1 down, and what is left of its charge, whatever its button and its hydraulics say. It is heard by what the scene plays.</summary>
    public void Drive(float dropped, float charged)
    {
        driven = true;
        rising = false;
        (drop, charge, down) = (Mathf.Clamp01(dropped), Mathf.Clamp01(charged), dropped > 0.5f);
    }

    /// <summary>It rattles in its frame.</summary>
    public void Shake(float much) => shake = Mathf.Max(shake, much);

    /// <summary>Something strikes the shutter (or, with it up, the frame) from the hall.</summary>
    public void Strike(float force)
    {
        shake = Mathf.Max(shake, force);
        if (Shut) dent = Mathf.Min(1f, dent + force * 0.25f);
        OfficeAmbience.At(threshold + Vector3.up * UnityEngine.Random.Range(0.8f, 1.7f), Shut ? AnomalyAudio.Bang(UnityEngine.Random.Range(0, 4)) : AnomalyAudio.Thud(UnityEngine.Random.Range(0, 5)), Mathf.Clamp01(0.4f + force * 0.6f), 0.9f);
        // The blows wear the hydraulics down.
        if (Shut) charge -= force * 0.05f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (driven) { motor.volume = 0f; shake = Mathf.MoveTowards(shake * Mathf.Exp(-5f * dt), 0f, dt * 0.05f); Pose(); return; }
        if (down)
        {
            // It falls under its own weight, and bounces once.
            speed += 14f * dt;
            float before = drop;
            drop = Mathf.Min(1f, drop + speed * dt);
            if (drop >= 1f && before < 1f)
            {
                if (speed > 1.5f)
                {
                    drop = 0.985f;
                    if (!Shut || speed > 2f) { OfficeAmbience.At(threshold + Vector3.up * 0.3f, OfficeAudio.ShutterSlam(), 1f); shake = 0.6f; Slammed?.Invoke(this); }
                    speed *= -0.12f;
                }
                else speed = 0f;
            }
            if (Shut) charge -= dt / holdSeconds;
            if (charge <= 0f) { charge = 0f; Raise(); }
        }
        else
        {
            charge = Mathf.Min(1f, charge + dt / rechargeSeconds);
            if (drop > 0f)
            {
                bool wasShut = Shut;
                drop = Mathf.Max(0f, drop - dt / 1.3f);
                if (wasShut && !Shut) Opened?.Invoke(this);
            }
            else rising = false;
        }
        bool running = rising && drop > 0f;
        motor.volume = Mathf.MoveTowards(motor.volume, running ? 0.5f : 0f, dt * 4f);
        if (running && !motor.isPlaying) motor.Play();
        else if (!running && motor.volume <= 0f && motor.isPlaying) motor.Stop();
        shake = Mathf.MoveTowards(shake * Mathf.Exp(-5f * dt), 0f, dt * 0.05f);
        Pose();
    }

    GlowSignal ButtonLight()
    {
        var colour = down ? new Color(1f, 0.1f, 0.05f) : charge < 0.25f ? new Color(1f, 0.5f, 0.06f) : new Color(0.2f, 1f, 0.3f);
        // Down, it blinks faster as the charge runs out.
        bool lit = !down || charge > 0.4f || Time.time * (charge > 0.18f ? 3f : 7f) % 1f < 0.55f;
        return new GlowSignal(!lit ? 0.1f : down ? 1.1f : 0.7f, charge < 1f ? charge : -1f, colour);
    }

    void Pose()
    {
        if (shutter == null) return;
        shakePhase += Time.deltaTime * 70f;
        var jolt = new Vector3(Mathf.Sin(shakePhase * 1.3f) * 0.006f, Mathf.Sin(shakePhase) * 0.004f, Mathf.Sin(shakePhase * 0.8f) * 0.022f) * shake;
        shutter.localPosition = rest + Vector3.up * (travel * (1f - drop)) + jolt;
        // Beaten often enough, it never hangs quite straight again.
        shutter.localRotation = Quaternion.Euler(0f, 0f, dent * 0.8f * drop + Mathf.Sin(shakePhase * 0.6f) * shake * 0.5f);
    }
}
