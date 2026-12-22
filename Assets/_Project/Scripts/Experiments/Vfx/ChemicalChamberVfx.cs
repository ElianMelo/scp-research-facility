using UnityEngine;

/// <summary>
/// SCP-106's chemical chamber. Each injection mode comes out of its own hardware:
///   GAS        horizontal jets from the wall inlets, billowing as drag catches them.
///   NEBULIZER  a fine spray and a rain of droplets from the ceiling nozzle ring.
///   FOG        heavy fog poured from the fog machine, hugging the floor.
/// Starting an injection sputters at the outlet before the flow comes up (anticipation, then
/// climax); stopping it tails off with a last sputter (dissipation). The agent's colour tints all
/// of it, and the chamber's gas light colours it further. The cloud thickens with vapour density;
/// heavy agents and fog pool on the floor. Ventilation draws it into the extraction hood (a force
/// field); the purge is a pressure thump and a vortex up into the hood.
/// SCP-106 corrodes: tar spreads over it from its edges (curvature mask) with a burning front in
/// the agent's colour, bubbling (vertex displacement), and fumes rise off it. When it sinks
/// through the floor it leaves a spreading pool of black ooze. A pipe drips tar the whole time.
/// </summary>
public class ChemicalChamberVfx : ChamberVfx
{
    [Header("Hardware, by mode")]
    [SerializeField] ParticleSystem[] inletJets;
    [SerializeField] ParticleSystem nozzleSpray;
    [SerializeField] ParticleSystem droplets;
    [SerializeField] ParticleSystem fogMachine;
    [SerializeField] ParticleSystem hiss;

    [Header("Chamber air")]
    [SerializeField] ParticleSystem gasCloud;
    [SerializeField] ParticleSystem floorFog;
    [SerializeField] ParticleSystemForceField hoodField;
    [SerializeField] ParticleSystem purgeThump;
    [SerializeField] Vector3 chamberCentre;

    [Header("Subject")]
    [SerializeField] ParticleSystem fumes;
    [SerializeField] ParticleSystem ooze;
    [SerializeField] float floorY;

    ChemicalExperiment chemical;
    readonly VfxBeat purge = new VfxBeat(0.25f, 1.5f, 2.5f);
    bool wasInjecting, wasSunk;
    float flow, sputter, hood, corrosion, nextOoze;
    int lastMode = -1;

    protected override void Start()
    {
        base.Start();
        chemical = experiment as ChemicalExperiment;
        if (chemical != null) chemical.PurgeStarted += OnPurge;
    }

    void OnDestroy()
    {
        if (chemical != null) chemical.PurgeStarted -= OnPurge;
    }

    void OnPurge()
    {
        purge.Fire(1f);
        EmitAt(purgeThump, chamberCentre + Vector3.up * 1.2f, 1, null, 6f, new Color(0.4f, 0.4f, 0.4f, 1f), 1f);
    }

    /// <summary>Where the selected mode's agent comes out.</summary>
    Vector3 Outlet(int mode)
    {
        ParticleSystem ps = mode == 0 && inletJets.Length > 0 ? inletJets[Random.Range(0, inletJets.Length)] : mode == 1 ? nozzleSpray : fogMachine;
        return ps != null ? ps.transform.position : chamberCentre;
    }

    void Sputter(int mode, int count, Color c)
    {
        var at = Outlet(mode);
        var dir = (chamberCentre + Vector3.up - at).normalized;
        EmitAt(hiss, at, count, dir * 1.2f, color: new Color(c.r, c.g, c.b, 0.7f), spread: 0.05f);
    }

    protected override void Animate(float dt)
    {
        if (chemical == null) return;
        purge.Tick(dt);
        int mode = chemical.Mode;
        var agent = chemical.AgentColor;
        bool injecting = chemical.Injecting;

        // Flow: a sputter before it comes up, a sputter as it dies away.
        if (injecting && !wasInjecting) { sputter = 0.3f; Sputter(mode, 4, agent); }
        if (!injecting && wasInjecting) Sputter(lastMode < 0 ? mode : lastMode, 2, agent);
        wasInjecting = injecting;
        lastMode = mode;
        sputter -= dt;
        float target = injecting ? (sputter > 0f ? 0.12f : 1f) : 0f;
        flow = Ease(flow, target, injecting ? 9f : 2.5f, dt);
        float f = flow * Mathf.Lerp(0.25f, 1f, chemical.Flow) * Mathf.Lerp(0.7f, 1.3f, chemical.Dispersion);

        var tint = new Color(agent.r, agent.g, agent.b, 1f);
        foreach (var jet in inletJets) { Rate(jet, mode == 0 ? f * 40f : 0f); Tint(jet, tint); }
        Rate(nozzleSpray, mode == 1 ? f * 45f : 0f); Tint(nozzleSpray, tint);
        Rate(droplets, mode == 1 ? f * 110f : 0f); Tint(droplets, tint);
        Rate(fogMachine, mode == 2 ? f * 26f : 0f); Tint(fogMachine, tint);

        float density = chemical.Density;
        Rate(gasCloud, density * 40f);
        Tint(gasCloud, tint);
        if (gasCloud != null)
        {
            var main = gasCloud.main;
            main.gravityModifier = mode == 2 ? 0.02f : mode == 1 ? 0.006f : -0.003f;
        }
        Rate(floorFog, density * (mode == 2 ? 32f : 10f));
        Tint(floorFog, tint);

        // Ventilation draws the gas to the hood; the purge pulls hard and spins it.
        hood = Ease(hood, chemical.Ventilating ? 1f : 0f, 1.5f, dt);
        if (hoodField != null)
        {
            float p = chemical.Purging ? 1f : purge.Value;
            hoodField.gravity = hood * 1.6f + p * 4.5f;
            hoodField.rotationSpeed = p * 2.6f;
            hoodField.drag = p * 0.5f;
        }

        // Corrosion over 106, fumes off it.
        float bite = chemical.AgentToxicity;
        corrosion = Ease(corrosion, Mathf.Clamp01(chemical.Toxicity / 100f * 0.7f + density * bite * 0.2f), 0.6f, dt);
        SetShell(corrosion, new ShellLook
        {
            Color = new Color(0.05f, 0.04f, 0.03f, 0.85f),
            Edge = agent * (0.45f + bite * 0.9f),
            Rim = agent * 0.35f,
            Pattern = new Vector4(1, 0, 0, 0),
            Displace = 0.025f,
            Curvature = 0.8f,
        });
        var centre = SubjectCentre();
        if (fumes != null) fumes.transform.position = centre;
        Rate(fumes, density * bite * 18f + chemical.Toxicity / 100f * 6f);
        Tint(fumes, Color.Lerp(new Color(0.55f, 0.55f, 0.5f, 1f), tint, 0.4f));

        // Through the floor: a pool of ooze spreads where it went down or comes up.
        var feet = SubjectMotion != null ? SubjectMotion.FloorSpot : SubjectFeet();
        bool sunk = SubjectMotion != null && SubjectMotion.InFloor;
        if (sunk && (!wasSunk || Time.time >= nextOoze))
        {
            nextOoze = Time.time + 0.5f;
            for (int i = wasSunk ? 1 : 3; i > 0; i--)
            {
                var offset = Random.insideUnitCircle * 0.3f;
                EmitAt(ooze, new Vector3(feet.x + offset.x, floorY + 0.015f, feet.z + offset.y), 1, Vector3.zero);
            }
        }
        wasSunk = sunk;
    }
}
