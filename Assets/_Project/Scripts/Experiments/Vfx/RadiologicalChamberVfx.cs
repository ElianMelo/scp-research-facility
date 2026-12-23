using UnityEngine;

/// <summary>
/// SCP-650's radiation chamber. Each emission looks like what it is:
///   ultraviolet  a violet flood; the statue fluoresces at its rim.
///   X-ray, gamma barely-visible shafts; their ionization shows as cloud-chamber tracks, short
///                streaks that flash and break into droplets around the statue.
///   infrared,    almost no light: the air along the beam shimmers with heat (refraction);
///   microwave    microwaves pulse.
///   visible      a laser in the tuned wavelength's colour whose edges split into a spectrum
///                (spectral dispersion), with a hot spot where it strikes.
/// Absorbed energy runs into the statue as converging motes and lights veins over its surface,
/// spreading from its edges (curvature mask). A BURST charges (motes rush into the emitter, the
/// beam gathers: anticipation), discharges (beam flash, shock ring, a spray of ion tracks: climax)
/// and leaves an ionized haze that fades (dissipation); dose keeps that haze in the air.
/// The room answers too (ChamberSurfaces): under ultraviolet the stains on it glow, infrared heats
/// what is round the statue to a dull red, the laser throws a spectrum on the wall behind it, the
/// discharge sweeps over the floor, and ionizing rays leave hits on the camera's sensor.
/// The beams track the statue; when it relocates between frames, a puff of displaced dust is
/// left where it stood.
/// </summary>
public class RadiologicalChamberVfx : ChamberVfx
{
    [Header("Emitters")]
    [Tooltip("Beam cones, by emitter: UV flood, irradiator, IR panel, laser.")]
    [SerializeField] Renderer[] beams;
    [Tooltip("Beam radius at the statue, per emitter.")]
    [SerializeField] float[] beamRadius = { 0.9f, 0.35f, 0.8f, 0.05f };
    [SerializeField] ParticleSystem heatHaze;
    [SerializeField] ParticleSystem ionTracks;
    [SerializeField] ParticleSystem chargeMotes;

    [Header("Subject")]
    [SerializeField] ParticleSystem absorbMotes;
    [SerializeField] ParticleSystem shockwave;
    [SerializeField] ParticleSystem ionHaze;
    [SerializeField] ParticleSystem afterimage;

    // Which emitter fires each emission: UV, X-RAY, GAMMA, IR, MICROWAVE, VISIBLE.
    static readonly int[] BeamFor = { 0, 1, 1, 2, 2, 3 };
    // Per emission: beam brightness, volume edge power, dispersion, stream noise, pulse, ionizing.
    static readonly (float bright, float edge, float dispersion, float noise, float pulse, float ionizing)[] Looks =
    {
        (1.3f, 1.6f, 0.3f, 0.6f, 0f, 0.1f),
        (0.35f, 2.6f, 0f, 0.9f, 0.01f, 0.8f),
        (0.25f, 3f, 0f, 1f, 0.02f, 1.3f),
        (0.45f, 1.8f, 0f, 0.5f, 0f, 0f),
        (0.15f, 1.2f, 0f, 0.4f, 0.07f, 0f),
        (2.6f, 4f, 2.2f, 0.3f, 0f, 0f),
    };

    RadiologicalExperiment radiation;
    readonly VfxBeat burst = new VfxBeat(RadiologicalExperiment.BurstWindup, 0.25f, 1.6f);
    MaterialPropertyBlock block;
    float[] beamLevel;
    float glow, fluor, prism, warm;
    Vector3 lastStatue;
    bool haveLast;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int HitColorId = Shader.PropertyToID("_HitColor");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    static readonly int EdgePowerId = Shader.PropertyToID("_EdgePower");
    static readonly int DispersionId = Shader.PropertyToID("_Dispersion");
    static readonly int NoiseAmountId = Shader.PropertyToID("_NoiseAmount");
    static readonly int PulseId = Shader.PropertyToID("_PulseAmount");

    protected override void Start()
    {
        base.Start();
        radiation = experiment as RadiologicalExperiment;
        if (radiation != null) radiation.BurstFired += OnBurst;
        block = new MaterialPropertyBlock();
        beamLevel = new float[beams.Length];
    }

    void OnDestroy()
    {
        if (radiation != null) radiation.BurstFired -= OnBurst;
    }

    Renderer ActiveBeam => beams[BeamFor[radiation.Emission]];

    void OnBurst(float absorbed)
    {
        burst.Fire(0.6f + absorbed * 0.6f);
        // The capacitors draw: motes rush into the emitter during the wind-up.
        if (chargeMotes != null)
        {
            chargeMotes.transform.position = ActiveBeam.transform.position;
            var main = chargeMotes.main;
            main.startColor = radiation.BeamColor;
            chargeMotes.Emit(30);
        }
    }

    protected override void Animate(float dt)
    {
        if (radiation == null) return;
        burst.Tick(dt);
        var statue = SubjectCentre();
        var color = radiation.BeamColor;
        int e = radiation.Emission;
        var look = Looks[e];
        float level = 0.5f + 0.25f * (radiation.Intensity - 1f);
        float absorbed = radiation.Absorbed;

        if (burst.ClimaxNow)
        {
            EmitAt(shockwave, statue, 1, null, 9f, Color.Lerp(color, Color.white, 0.35f), 1.1f);
            Sweep(statue, Color.Lerp(color, Color.white, 0.2f), 1.4f * burst.Strength, 7.5f, 1.2f, 0f, 0.5f, 1.8f);
            Sweep(statue, color, 0.5f * burst.Strength, 6f, 2f, 0f, 0.25f, 0.5f);
            if (ionTracks != null)
            {
                ionTracks.transform.position = statue;
                ionTracks.Emit(Mathf.RoundToInt(40 * burst.Strength));
            }
            Emit(ionHaze, 6);
        }

        // Beams: aimed at the statue wherever it stands; only the selected emitter fires.
        for (int i = 0; i < beams.Length; i++)
        {
            var beam = beams[i];
            if (beam == null) continue;
            bool active = i == BeamFor[e] && radiation.Emitting;
            float extra = i == BeamFor[e] ? (burst.Anticipating ? burst.Value * 1.2f : burst.Value * 1.6f) : 0f;
            beamLevel[i] = Ease(beamLevel[i], active ? level : 0f, active ? 8f : 3f, dt);
            float intensity = beamLevel[i] * look.bright + extra * Mathf.Max(look.bright, 0.6f);
            beam.enabled = intensity > 0.002f;
            if (!beam.enabled) continue;

            var t = beam.transform;
            var to = statue - t.position;
            t.rotation = Quaternion.LookRotation(to);
            float radius = beamRadius[Mathf.Min(i, beamRadius.Length - 1)] * (1f + burst.Value * 0.2f);
            t.localScale = new Vector3(radius, radius, to.magnitude * 1.08f);

            beam.GetPropertyBlock(block);
            block.SetColor(ColorId, color);
            block.SetColor(HitColorId, color * (0.4f + absorbed * 2.5f + burst.Value * 3f));
            block.SetFloat(IntensityId, intensity);
            block.SetFloat(EdgePowerId, look.edge);
            block.SetFloat(DispersionId, look.dispersion);
            block.SetFloat(NoiseAmountId, look.noise);
            block.SetFloat(PulseId, look.pulse + burst.Value * 0.1f);
            beam.SetPropertyBlock(block);
        }

        // Invisible heat (IR, microwave): the air along the beam shimmers.
        if (heatHaze != null)
        {
            var beam = beams[BeamFor[e]].transform;
            var to = statue - beam.position;
            heatHaze.transform.SetPositionAndRotation(beam.position + to * 0.5f, Quaternion.LookRotation(to));
            var shape = heatHaze.shape;
            shape.scale = new Vector3(0.35f, 0.35f, to.magnitude * 0.8f);
            Rate(heatHaze, (e == 3 || e == 4) && radiation.Emitting ? 5f + radiation.Intensity * 4f : 0f);
        }

        // Ionizing radiation: cloud-chamber tracks around the statue.
        if (ionTracks != null) ionTracks.transform.position = statue;
        float dose = Mathf.Clamp01(radiation.Dose / 50f);
        Rate(ionTracks, (radiation.Emitting ? look.ionizing * radiation.Intensity * 9f : 0f) + dose * 4f);
        Rate(ionHaze, dose * 9f);

        // Absorbed energy converges on the statue and lights it from the edges in.
        if (absorbMotes != null)
        {
            absorbMotes.transform.position = statue;
            Tint(absorbMotes, color);
        }
        Rate(absorbMotes, radiation.Emitting ? absorbed * radiation.Intensity * 22f : 0f);
        glow = Ease(glow, (radiation.Emitting ? absorbed * 0.85f : 0f) + burst.Value * 0.4f, 2f, dt);
        bool uv = e == 0 && radiation.Emitting;
        SetShell(Mathf.Max(glow, uv ? 0.35f * level : 0f), new ShellLook
        {
            Color = new Color(0f, 0f, 0f, 0f),
            Edge = color * 2.2f,
            Rim = color * (uv ? 1.6f : 0.8f),
            Pattern = new Vector4(0.25f, 0, 0.9f, 0),
            Displace = 0.002f,
            Curvature = 0.6f,
        });

        if (surfaces != null)
        {
            bool on = radiation.Emitting;
            fluor = Ease(fluor, on && e == 0 ? 0.35f + 0.65f * level : 0f, on ? 3f : 0.9f, dt); // it glows on for a while
            prism = Ease(prism, on && e == 5 ? Mathf.Clamp01(0.3f + 0.5f * level) + burst.Value * 0.3f : 0f, 4f, dt);
            warm = Ease(warm, on && (e == 3 || e == 4) ? 0.25f + 0.35f * level : 0f, 0.6f, dt);
            surfaces.Fluor = fluor;
            surfaces.FluorColor = new Color(0.4f, 0.25f, 1f);
            surfaces.Prism = prism;
            surfaces.PrismFrom = statue;
            surfaces.PrismDirection = statue - ActiveBeam.transform.position;
            var floor = SubjectFeet();
            surfaces.HeatFrom(new Vector4(floor.x, floor.y, floor.z, 0.15f));
            surfaces.Hot = warm;
            surfaces.LensHits = (on ? look.ionizing * radiation.Intensity : 0f) + dose * 1.5f + burst.Value * 2f * look.ionizing;
        }

        // Relocated between frames: displaced dust where it stood.
        var feet = SubjectFeet();
        if (haveLast && (feet - lastStatue).sqrMagnitude > 0.16f)
        {
            EmitAt(afterimage, lastStatue + Vector3.up * 0.9f, 16, null, spread: 0.45f);
            EmitAt(shockwave, lastStatue + Vector3.up * 1f, 1, null, 3.6f, new Color(0.3f, 0.3f, 0.3f, 0.4f), 0.9f);
        }
        lastStatue = feet;
        haveLast = true;
    }
}
