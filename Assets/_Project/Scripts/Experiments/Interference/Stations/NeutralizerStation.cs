using UnityEngine;

/// <summary>
/// The chemical room's countermeasure: a neutralizer for what the subject has left on the room, mixed by
/// hand out of acid, caustic and oil. What counts is the proportion of the three, not how much there is.
/// Nothing that has been poured can be taken out again: too much of one is only put right with more of the
/// others, until the column is full and has to be drained. APPLY sprays a little of the mixture on a dish
/// of the residue, which dissolves as far as the mixture is good and creeps back when the handle is let
/// go: it fizzes when there is too much acid, curdles when there is too much caustic, and an oily film
/// lies on it when there is too much oil, and an arrow lights under whatever there is too little of. A quick touch on a tap lets a few drops through, for the end.
/// </summary>
public class NeutralizerStation : CountermeasureStation
{
    static readonly int LevelsId = Shader.PropertyToID("_Levels"), StirId = Shader.PropertyToID("_Stir"), PourId = Shader.PropertyToID("_Pour"),
        SignsId = Shader.PropertyToID("_Signs"), ShownId = Shader.PropertyToID("_Shown"), EatenId = Shader.PropertyToID("_Eaten"), GoneId = Shader.PropertyToID("_Gone"), SprayId = Shader.PropertyToID("_Spray");

    /// <summary>Of the column, per second, from a tap that is all the way open.</summary>
    const float Pour = 0.22f;
    /// <summary>What a test uses of what is in the column.</summary>
    const float Used = 0.12f;
    const float Enough = 0.1f;

    static readonly string[] Names = { "acid", "caustic", "oil" };

    [SerializeField] SpringTap[] taps;
    [SerializeField] SpringTap drain;
    [Tooltip("The liquid in the glass column.")]
    [SerializeField] Renderer column;

    public override string Procedure => "NEUTRALIZER";
    public override string Task => "mix a little of each, pull APPLY, read what it does to the wall, add more where a tap's light swells, pull again";
    protected override int Axes => 3;
    protected override float Sweet(int axis) => 0.055f;
    protected override float Width => 0.62f;
    protected override float Error(int axis) => Share[axis] - target[axis];
    protected override float Setting(int axis) => Share[axis];
    // With nothing in the column there is nothing to be near to.
    protected override bool Hopeless => Total < Enough * 0.5f;
    protected override string Wrong(int axis, int way) => $"Too {(way > 0 ? "much" : "little")} {Names[axis]}";

    readonly float[] poured = new float[3], signs = new float[3];
    Vector3 target = Vector3.one / 3f;
    Material liquid;
    AudioSource running, reacting;
    float stir, eaten, use, spray;
    float nextGlug;

    public void Configure(SpringTap[] sources, SpringTap dump, Renderer mixture)
    {
        taps = sources; drain = dump; column = mixture;
    }

    protected override void Awake()
    {
        base.Awake();
        liquid = column.material;
        running = Loop("Audio_Pour", AnomalyAudio.Hiss());
        reacting = Loop("Audio_Reaction", AnomalyAudio.Sizzle());
    }

    float Total => poured[0] + poured[1] + poured[2];
    Vector3 Share => new Vector3(poured[0], poured[1], poured[2]) / Mathf.Max(1e-4f, Total);

    protected override string Unready => Total < Enough ? "NOT ENOUGH IN THE COLUMN" : null;

    protected override void Hide(ExperimentController experiment, bool leaning)
    {
        for (int i = 0; i < 60; i++)
        {
            // Every proportion as likely as any other, but never one that hardly needs one of them.
            float a = -Mathf.Log(Mathf.Max(1e-4f, Random.value)), b = -Mathf.Log(Mathf.Max(1e-4f, Random.value)), c = -Mathf.Log(Mathf.Max(1e-4f, Random.value));
            target = new Vector3(a, b, c) / (a + b + c);
            if (Mathf.Min(target.x, Mathf.Min(target.y, target.z)) < 0.12f) continue;
            int fed = leaning ? Fed(experiment) : -1;
            // What it was given is already in the residue: little of it is needed.
            if (fed < 0 || target[fed] < 0.3f) return;
        }
    }

    static int Fed(ExperimentController experiment) => experiment is not ChemicalExperiment room ? -1 : room.AgentName switch
    {
        "SULFURIC ACID" or "PESTICIDE" => 0,
        "CAUSTIC SODA" or "SOLVENT" => 1,
        _ => 2,
    };

    public override string Lean(ExperimentController experiment) => experiment is ChemicalExperiment room ? room.AgentName.ToLowerInvariant() : null;

    protected override void Tell()
    {
        base.Tell();
        bool over = false, short_ = false;
        for (int i = 0; i < 3; i++) { over |= Way(i) > 0; short_ |= Way(i) < 0; }
        // Nothing can be taken out again, so too much of one is put right with the others, though each of those
        // may be near enough by itself. There is always something to add.
        if (over && !short_) for (int i = 0; i < 3; i++) if (Error(i) < 0f) found[i] = Error(i);
    }

    protected override Vector4 Around => new Vector4(Way(0) > 0 ? Strength(0) : 0f, Way(1) > 0 ? Strength(1) : 0f, Way(2) > 0 ? Strength(2) : 0f, 0f);

    protected override void Vapour(StationClimate wall, float dt)
    {
        var on = wall.Now;
        if (on.x > 0.05f && on.x >= on.y) wall.Breathe(on.x * 7f, new Color(0.78f, 0.82f, 0.38f, 0.42f * on.x), 0.2f, 0.12f, 1.8f, dt);
        else if (on.y > 0.05f) wall.Breathe(on.y * 4f, new Color(0.82f, 0.88f, 0.86f, 0.4f * on.y), -0.08f, 0.13f, 2.4f, dt);
    }

    protected override void OnTest()
    {
        use = Used * Total;
        spray = 1f;
    }

    protected override void OnSolved() => use = Total;

    protected override void Run(float dt)
    {
        float flow = 0f;
        for (int i = 0; i < taps.Length; i++)
        {
            float more = Mathf.Min(taps[i].Open * Pour * dt, Mathf.Max(0f, 1f - Total));
            poured[i] += more;
            flow = Mathf.Max(flow, more > 0f ? taps[i].Open : 0f);
            if (taps[i].Held && Total >= 0.999f) taps[i].SetLabel(Names[i].ToUpperInvariant() + ": THE COLUMN IS FULL");
            else taps[i].SetLabel(Names[i].ToUpperInvariant());
        }
        // A test sprays some of it away, and the drain lets it all out: either leaves the proportions as they are.
        float out_ = Mathf.Min(use, dt * Mathf.Max(0.18f, use * 1.2f));
        use -= out_;
        out_ += drain.Open * 0.55f * dt;
        if (out_ > 0f && Total > 0f)
        {
            float keep = Mathf.Max(0f, 1f - out_ / Total);
            for (int i = 0; i < 3; i++) poured[i] = Total * keep < 0.004f ? 0f : poured[i] * keep;
        }
        stir = Mathf.MoveTowards(stir, handle.Pulling ? 1f : flow * 0.55f, dt * (handle.Pulling ? 2.5f : 0.8f));
        spray = Mathf.MoveTowards(spray, 0f, dt * (handle.Pulling && handle.Turn > 0.03f ? 0f : 2.4f));
        if ((flow > 0.3f || drain.Open > 0.3f && Total > 0.01f) && Time.time > nextGlug)
        {
            nextGlug = Time.time + Random.Range(0.12f, 0.3f);
            OfficeAmbience.At(column.transform.position, OfficeAudio.Drip(Random.Range(0, 9)), 0.35f, (drain.Open > 0.3f ? 0.55f : 0.8f) + Total * 0.5f, 8f);
        }
        Sound(running, flow * 0.16f + (Total > 0.01f ? drain.Open * 0.22f : 0f), dt, drain.Open > 0.1f ? 0.6f : 1.35f);
    }

    protected override void Picture(float dt, float shown, float gone)
    {
        // Whatever there is too much of, each as strongly as it is over.
        for (int i = 0; i < 3; i++) Sign(ref signs[i], shown > 0.01f && Way(i) > 0 ? Strength(i) : 0f, dt);
        // It is eaten as far as the handle goes, and creeps back.
        eaten = Mathf.MoveTowards(eaten, gone > 0f ? 1f : Armed ? handle.Turn * 0.94f : 1f, dt * (handle.Pulling || gone > 0f || !Armed ? 3f : 0.5f));
        liquid.SetVector(LevelsId, new Vector4(poured[0], poured[1], poured[2], Total));
        liquid.SetFloat(StirId, stir);
        liquid.SetVector(PourId, new Vector4(taps[0].Open, taps[1].Open, taps[2].Open, drain.Open));
        picture.SetVector(SignsId, new Vector4(signs[0], signs[1], signs[2], 0f));
        picture.SetFloat(ShownId, shown);
        picture.SetFloat(EatenId, eaten);
        picture.SetFloat(GoneId, gone);
        picture.SetFloat(SprayId, spray * (handle.Pulling ? 1f : 0f));
        if (glassLight != null)
        {
            glassLight.color = signs[0] > 0.4f ? new Color(0.85f, 1f, 0.3f) : signs[2] > 0.4f ? new Color(1f, 0.7f, 0.35f) : new Color(0.8f, 0.95f, 1f);
            glassLight.intensity = 0.025f + 0.04f * shown + 0.12f * gone;
        }
        Sound(reacting, Heard * (signs[0] * 0.55f + signs[1] * 0.14f + signs[2] * 0.08f) + (handle.Pulling ? 0.12f : 0f), dt, signs[1] > 0.5f ? 0.55f : signs[2] > 0.5f ? 0.4f : 1.1f);
    }

    protected override GlowSignal SettingLight(PanelControl control)
    {
        if (!Armed) return GlowSignal.Idle;
        if (control is SpringTap tap && tap.Open > 0.02f) return 1.25f;
        if (control == drain) return 0.45f + 0.5f * Mathf.InverseLerp(0.8f, 1f, Total);
        if (Settled(control)) return new GlowSignal(1f, -1f, RightGreen);
        // It swells and sinks where more is wanted, like something breathing in.
        float drift = Drift(control);
        return drift > 0f ? 0.3f + drift * 0.95f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f), 2f) : drift < 0f ? 0.22f : 0.6f;
    }
}
