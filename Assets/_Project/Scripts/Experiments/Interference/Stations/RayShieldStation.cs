using UnityEngine;

/// <summary>
/// The radiological room's countermeasure: what comes off the subject is stopped with three shields on
/// slides, each for one kind of ray: paper for alpha, aluminium for beta, lead for gamma. Too thin a
/// shield lets its ray through; too thick a one throws it back as scatter (as lead in front of a beta
/// source makes X-rays of its own), so more isn't better, and each has one right thickness. EXPOSE opens the
/// source on a cloud chamber, where each that isn't stopped draws its tracks, the more of them the further
/// off its shield is: alpha short and thick, beta long, thin and curling, gamma faint and broken. They come
/// from the source when they leak, and from the far side when they are thrown back. The counter ticks for each in its own voice, and falls silent when
/// nothing gets through.
/// </summary>
public class RayShieldStation : CountermeasureStation
{
    static readonly int RaysId = Shader.PropertyToID("_Rays"), SideId = Shader.PropertyToID("_Side"), ShownId = Shader.PropertyToID("_Shown"), PlatesId = Shader.PropertyToID("_Plates"), GoneId = Shader.PropertyToID("_Gone"), SourceId = Shader.PropertyToID("_Source");

    static readonly string[] Rays = { "Alpha", "Beta", "Gamma" };
    static readonly float[] Voices = { 0.5f, 0.95f, 1.9f };

    [SerializeField] FreeControl[] shields;

    public override string Procedure => "RAY SHIELDING";
    public override string Task => "pull EXPOSE, read the wall, slide the shields the way their light runs, pull again";
    protected override int Axes => 3;
    protected override float Sweet(int axis) => 0.075f;
    protected override float Error(int axis) => shields[axis].Value - target[axis];
    protected override float Setting(int axis) => shields[axis].Value;
    protected override string Wrong(int axis, int way) => $"{Rays[axis]} shield too {(way > 0 ? "thick" : "thin")}";
    protected override float Width => 0.95f;

    Vector3 target = Vector3.one * 0.5f;
    readonly float[] signs = new float[3];
    Vector4 sides = Vector4.one;
    float nextTick;
    AudioSource counter;

    public void Configure(FreeControl[] slides) => shields = slides;

    protected override void Awake()
    {
        base.Awake();
        counter = Loop("Audio_Counter", null);
        counter.loop = false;
        counter.volume = 1f;
    }

    protected override void Hide(ExperimentController experiment, bool leaning)
    {
        for (int i = 0; i < 3; i++) target[i] = Random.Range(0.08f, 0.92f);
        int fed = leaning ? Fed(experiment) : -1;
        // It took that in and gives it back: it needs the more in front of it.
        if (fed >= 0) target[fed] = Random.Range(0.55f, 0.92f);
    }

    static int Fed(ExperimentController experiment) => experiment is not RadiologicalExperiment room ? -1 : RadiologicalExperiment.Emissions[room.Emission] switch
    {
        "GAMMA" or "X-RAY" => 2,
        "ULTRAVIOLET" or "VISIBLE" => 1,
        _ => 0,
    };

    public override string Lean(ExperimentController experiment) => experiment is RadiologicalExperiment room ? RadiologicalExperiment.Emissions[room.Emission].ToLowerInvariant() : null;

    protected override Vector4 Around => new Vector4(Way(0) * Strength(0), Way(1) * Strength(1), Way(2) * Strength(2), 0f);

    protected override void Run(float dt)
    {
        if (Heard < 0.15f || Time.time < nextTick) return;
        // The worst of them is the loudest.
        int worst = -1;
        for (int i = 0; i < 3; i++) if (Strength(i) > (worst < 0 ? 0f : Strength(worst))) worst = i;
        if (worst < 0) return;
        nextTick = Time.time + (worst == 0 ? Random.Range(0.07f, 0.2f) : worst == 1 ? Random.Range(0.04f, 0.12f) : Random.Range(0.02f, 0.3f));
        counter.pitch = Voices[worst] * Random.Range(0.94f, 1.06f);
        counter.PlayOneShot(AnomalyAudio.Tick(), 0.5f * Heard);
    }

    protected override void Picture(float dt, float shown, float gone)
    {
        float most = 0f;
        for (int i = 0; i < 3; i++)
        {
            int way = Way(i);
            Sign(ref signs[i], shown > 0.01f ? Strength(i) : 0f, dt);
            if (way != 0) sides[i] = -way;
            most = Mathf.Max(most, signs[i]);
        }
        picture.SetVector(RaysId, new Vector4(signs[0], signs[1], signs[2], 0f));
        picture.SetVector(SideId, sides);
        picture.SetFloat(ShownId, shown);
        picture.SetVector(PlatesId, new Vector4(shields[0].Value, shields[1].Value, shields[2].Value, 0f));
        picture.SetFloat(GoneId, gone);
        picture.SetFloat(SourceId, Mathf.Max(handle.Pulling ? 0.35f + 0.65f * handle.Turn : 0f, gone));
        if (glassLight != null)
        {
            glassLight.color = new Color(0.6f, 0.85f, 1f);
            glassLight.intensity = 0.02f + 0.05f * shown * (most > 0.1f ? 0.7f + 0.6f * Mathf.PerlinNoise(Time.time * 23f, 1f) : 1f) + 0.12f * gone;
        }
    }
}
