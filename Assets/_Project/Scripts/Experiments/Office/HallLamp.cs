using UnityEngine;

/// <summary>
/// A lamp in the halls outside the control room. Old ones stutter; all of them can be made to
/// flicker, dip or trip. A tripped lamp stays dark until the hall breaker is thrown (HallBreaker) or
/// its circuit resets itself, and the halls are where things stand when the lamps are out
/// (HallStalker). Its tube, its shaft of light in the damp air and its light follow one level.
/// </summary>
public class HallLamp : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int LevelId = Shader.PropertyToID("_Level");

    [SerializeField] Light source;
    [Tooltip("The glowing tube or bulb: an unlit surface whose colour follows the lamp.")]
    [SerializeField] Renderer tube;
    [Tooltip("The shaft of light under it (the LightShaft shader).")]
    [SerializeField] Renderer shaft;
    [Tooltip("How worn it is: 0 burns steadily, 1 hardly stays on.")]
    [SerializeField, Range(0f, 1f)] float wear = 0.1f;
    [SerializeField] Color glow = Color.white;
    [Tooltip("A lamp on its hanging cord: it swings.")]
    [SerializeField] Transform swinging;

    float full, level, target = 1f;
    float stutterUntil, stutterLevel, nextStutter;
    float flickerUntil, flickerStrength;
    float restrike = -1f;
    float swing, swingSpeed, phase;
    Quaternion hang;
    MaterialPropertyBlock block;

    /// <summary>Its circuit is out.</summary>
    public bool Tripped { get; private set; }
    /// <summary>How bright it is now, 0 to 1 and over when it surges.</summary>
    public float Level => level;
    public Vector3 Point => source != null ? source.transform.position : transform.position;
    /// <summary>Dims it from outside (the subject passing, an interference): 1 leaves it alone.</summary>
    public float Dim { get; set; } = 1f;
    /// <summary>Dims every lamp in the halls: the dark has come into them (RoomAfflictions).</summary>
    public static float AllDim { get; set; } = 1f;
    /// <summary>Turns its light towards another colour (radiation bleeding out, an alarm); alpha is how much.</summary>
    public Color Cast { get; set; }

    public void Configure(Light l, Renderer bulb, Renderer beam, float worn, Color colour, Transform cord)
    {
        source = l; tube = bulb; shaft = beam; wear = worn; glow = colour; swinging = cord;
    }

    void Awake()
    {
        block = new MaterialPropertyBlock();
        if (source != null) full = source.intensity;
        if (swinging != null) hang = swinging.localRotation;
        phase = Random.value * 10f;
        nextStutter = Time.time + Random.Range(2f, 12f);
        level = 1f;
    }

    /// <summary>The lamp goes out with a pop and stays out.</summary>
    public void Trip()
    {
        if (Tripped) return;
        Tripped = true;
        restrike = -1f;
        flickerUntil = Time.time + 0.18f;
        flickerStrength = 1f;
        OfficeAmbience.At(Point, OfficeAudio.LampPop(), 0.5f);
    }

    /// <summary>Power is back: after a delay the tube strikes a few times, then holds.</summary>
    public void Restore(float delay = 0f)
    {
        if (!Tripped) return;
        restrike = Time.time + delay;
    }

    /// <summary>It stutters for a while, as something passes under it.</summary>
    public void Flicker(float seconds, float strength = 0.7f)
    {
        flickerUntil = Mathf.Max(flickerUntil, Time.time + seconds);
        flickerStrength = Mathf.Max(strength, Time.time < flickerUntil ? flickerStrength : 0f);
    }

    /// <summary>Sets a hanging lamp swinging.</summary>
    public void Push(float degreesPerSecond) => swingSpeed += degreesPerSecond;

    void Update()
    {
        float t = Time.time, dt = Time.deltaTime;
        if (restrike > 0f && t >= restrike)
        {
            restrike = -1f;
            Tripped = false;
            flickerUntil = t + Random.Range(0.6f, 1.3f);
            flickerStrength = 1f;
            OfficeAmbience.At(Point, OfficeAudio.LampStrike(), 0.35f);
        }

        // A worn tube drops out now and then on its own, in short bursts.
        if (t >= nextStutter)
        {
            nextStutter = t + Mathf.Lerp(26f, 1.6f, wear) * Random.Range(0.3f, 1.5f);
            if (wear > 0.02f) Flicker(Random.Range(0.1f, 0.35f + wear * 1.4f), 0.35f + wear * 0.6f);
        }
        target = Tripped ? 0f : 1f;
        bool flickering = t < flickerUntil;
        if (flickering && t >= stutterUntil)
        {
            bool dark = Random.value < flickerStrength;
            stutterLevel = dark ? Random.Range(0f, 0.25f) : Random.Range(0.7f, 1.25f);
            stutterUntil = t + Random.Range(0.025f, dark ? 0.16f : 0.09f);
            // Slowly, and never right out, for eyes that can't bear it.
            if (GameSettings.CalmLights.On) { stutterLevel = Mathf.Lerp(0.6f, 0.95f, stutterLevel); stutterUntil = t + Random.Range(0.5f, 0.9f); }
        }
        float want = target * Dim * AllDim;
        if (flickering) want = Tripped ? stutterLevel * 0.6f : want * stutterLevel;
        // Mains ripple on a worn tube.
        want *= 1f - 0.08f * wear * (0.5f + 0.5f * Mathf.Sin(t * 61f + phase));
        level = flickering && !GameSettings.CalmLights.On ? want : Mathf.MoveTowards(level, want, dt * (want > level ? 5f : 9f));

        var colour = Color.Lerp(glow, new Color(Cast.r, Cast.g, Cast.b), Cast.a);
        if (source != null)
        {
            source.intensity = full * level;
            source.color = colour;
            source.enabled = level > 0.004f;
        }
        if (tube != null)
        {
            // Never quite black: the glass catches what light there is.
            block.SetColor(BaseColorId, colour * (0.02f + level * 3.2f));
            tube.SetPropertyBlock(block);
        }
        if (shaft != null)
        {
            shaft.enabled = level > 0.01f;
            block.Clear();
            block.SetColor(BaseColorId, colour);
            block.SetFloat(LevelId, level);
            shaft.SetPropertyBlock(block);
            block.Clear();
        }
        if (swinging != null)
        {
            // A pendulum, never still: there is a draught.
            swingSpeed += (-swing * 11f - swingSpeed * 0.22f + (Mathf.PerlinNoise(t * 0.35f, phase) - 0.5f) * 9f) * dt;
            swing += swingSpeed * dt;
            swinging.localRotation = Quaternion.AngleAxis(swing, Quaternion.Euler(0f, phase * 36f, 0f) * Vector3.right) * hang;
        }
    }
}
