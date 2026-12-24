using UnityEngine;

/// <summary>
/// The thermal room's countermeasure: the air of the control room is brought to a balance in which
/// whatever is in it can't stay. Two hand wheels, heat and steam, each with a dial without numbers over it
/// and an arrow on either side, and each only ever does its own work. CIRCULATE draws the air past the
/// sight glass: frost grows in from the rim when it is too cold, it swims and glows when it is too hot,
/// drops run when it is too damp, dust and static when it is too dry; the more of it, the further off.
/// </summary>
public class AirBalanceStation : CountermeasureStation
{
    static readonly int SignsId = Shader.PropertyToID("_Signs"), ShownId = Shader.PropertyToID("_Shown"), AirId = Shader.PropertyToID("_Air"), GoneId = Shader.PropertyToID("_Gone"), DrawId = Shader.PropertyToID("_Draw");

    [SerializeField] FreeControl heat, steam;
    [SerializeField] Transform heatNeedle, dampNeedle;

    public override string Procedure => "AIR BALANCE";
    public override string Task => "pull CIRCULATE, read the wall, turn HEAT and STEAM the way their light runs, pull again";
    protected override int Axes => 2;
    protected override float Sweet(int axis) => 0.065f;
    protected override float Width => 0.75f;
    protected override float Error(int axis) => air[axis] - target[axis];
    protected override float Setting(int axis) => axis == 0 ? heat.Value : steam.Value;
    protected override string Wrong(int axis, int way) => axis == 0 ? way > 0 ? "Too hot" : "Too cold" : way > 0 ? "Too damp" : "Too dry";

    // The air as it is and as it has to be: warmth and dampness, 0 to 1.
    Vector2 air, target;
    readonly float[] signs = new float[4];
    Swing heatSwing, dampSwing;
    Quaternion heatRest, dampRest;
    AudioSource fan, crackle;
    float draw;

    public void Configure(FreeControl warm, FreeControl wet, Transform warmNeedle, Transform wetNeedle)
    {
        heat = warm; steam = wet; heatNeedle = warmNeedle; dampNeedle = wetNeedle;
    }

    protected override void Awake()
    {
        base.Awake();
        heatRest = heatNeedle.localRotation;
        dampRest = dampNeedle.localRotation;
        fan = Loop("Audio_Circulate", OfficeAudio.Fan());
        crackle = Loop("Audio_Glass", AnomalyAudio.Hiss());
    }

    protected override void Start()
    {
        base.Start();
        air = new Vector2(heat.Value, steam.Value);
        heatSwing.at = air.x;
        dampSwing.at = air.y;
    }

    protected override void Hide(ExperimentController experiment, bool leaning)
    {
        float warm = Random.Range(0.08f, 0.92f), wet = Random.Range(0.08f, 0.92f);
        if (leaning && experiment is ThermalExperiment room)
        {
            // What the subject was given is what the balance is not.
            if (room.Temperature > 60f) warm = Random.Range(0.08f, 0.45f);
            else if (room.Temperature < 0f) warm = Random.Range(0.55f, 0.92f);
            if (room.Humidity > 60f) wet = Random.Range(0.08f, 0.45f);
            else if (room.Humidity < 40f) wet = Random.Range(0.55f, 0.92f);
        }
        target = new Vector2(warm, wet);
        // Where the wheels stand, not where the air still is.
        air = new Vector2(heat.Value, steam.Value);
    }

    public override string Lean(ExperimentController experiment)
    {
        if (experiment is not ThermalExperiment room) return null;
        string warm = room.Temperature > 60f ? "heat" : room.Temperature < 0f ? "cold" : null, wet = room.Humidity > 60f ? "damp" : room.Humidity < 40f ? "dry air" : null;
        return warm != null && wet != null ? $"{Loc.T(warm)}, {Loc.T(wet)}" : Loc.T(warm ?? wet);
    }

    protected override Vector4 Around => new Vector4(Way(0) < 0 ? Strength(0) : 0f, Way(0) > 0 ? Strength(0) : 0f, Way(1) > 0 ? Strength(1) : 0f, Way(1) < 0 ? Strength(1) : 0f);

    protected override void Vapour(StationClimate wall, float dt)
    {
        // Cold air falls off it, hot air rises, steam when it is damp as well, and dust when it is dry.
        var on = wall.Now;
        if (on.x > on.y) wall.Breathe(on.x * 9f, new Color(0.72f, 0.86f, 1f, 0.5f * on.x), -0.16f, 0.17f, 2.4f, dt);
        else if (on.y > 0.05f) wall.Breathe(on.y * 7f, Color.Lerp(new Color(0.34f, 0.29f, 0.26f, 0.42f * on.y), new Color(0.9f, 0.88f, 0.84f, 0.5f * on.y), on.z), 0.26f, 0.14f, 2f, dt);
        else if (on.w > 0.05f) wall.Breathe(on.w * 4f, new Color(0.7f, 0.62f, 0.48f, 0.4f * on.w), -0.09f, 0.12f, 2.6f, dt);
    }

    protected override void Run(float dt)
    {
        air = Vector2.Lerp(air, new Vector2(heat.Value, steam.Value), 1f - Mathf.Exp(-dt / 0.16f));
        heatNeedle.localRotation = heatRest * Quaternion.Euler(0f, (Mathf.Clamp01(heatSwing.To(air.x, dt)) - 0.5f) * NeedleGauge.Sweep, 0f);
        dampNeedle.localRotation = dampRest * Quaternion.Euler(0f, (Mathf.Clamp01(dampSwing.To(air.y, dt)) - 0.5f) * NeedleGauge.Sweep, 0f);
    }

    protected override void Picture(float dt, float shown, float gone)
    {
        // Cold or hot, and damp or dry: both that are so, each as strongly as it is off.
        for (int i = 0; i < 4; i++)
        {
            int axis = i / 2, way = i is 0 or 3 ? -1 : 1;
            Sign(ref signs[i], shown > 0.01f && Way(axis) == way ? Strength(axis) : 0f, dt);
        }
        float over = Mathf.Max(handle.Turn, gone);
        draw += dt * (0.25f + over * 7f);
        picture.SetVector(SignsId, new Vector4(signs[0], signs[1], signs[2], signs[3]));
        picture.SetFloat(ShownId, shown);
        picture.SetVector(AirId, new Vector4(air.x, air.y, 0f, 0f));
        picture.SetFloat(GoneId, gone);
        picture.SetFloat(DrawId, draw);
        if (glassLight != null)
        {
            glassLight.color = Color.Lerp(new Color(0.55f, 0.8f, 1f), new Color(1f, 0.55f, 0.25f), air.x);
            glassLight.intensity = 0.02f + 0.05f * shown + 0.12f * gone;
            // The rim of the plate glows, or the frost gives back what light there is.
            glassLight.color = Color.Lerp(glassLight.color, signs[1] > signs[0] ? new Color(1f, 0.4f, 0.12f) : new Color(0.55f, 0.8f, 1f), Mathf.Max(signs[0], signs[1]) * 0.7f);
            glassLight.intensity += 0.05f * signs[1];
        }
        Sound(fan, over > 0.02f ? 0.18f + 0.5f * over : 0f, dt, 0.7f + 0.7f * over);
        Sound(crackle, Heard * (signs[3] * 0.3f + signs[1] * 0.16f + signs[2] * 0.12f), dt, signs[3] > 0.5f ? 1.7f : 0.8f);
    }
}
