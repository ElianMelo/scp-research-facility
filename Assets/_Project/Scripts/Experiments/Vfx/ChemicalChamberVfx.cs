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
///
/// Each agent leaves its own mark on the room (AgentLook, ChamberSurfaces) that builds up as it is
/// used and is slow to go: acid eats pits with a fizzing edge, pesticide settles as a powder,
/// glycerol stands in clear beads, caustic soda foams and dries to white crystal, solvent runs and
/// evaporates, mineral oil pools with an oil film's colours on it.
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

    /// <summary>What an agent does to surfaces, how its vapour looks, and how fast its traces dry (per second).</summary>
    struct AgentLook
    {
        public float film, oil, etch, crust, sheen, body, dry;
        public Color stain, powder;
    }

    // In the order of the agent selector.
    static readonly AgentLook[] Looks =
    {
        new AgentLook { film = 0.35f, etch = 1f, body = 1f, dry = 0.03f, stain = new Color(0.62f, 0.66f, 0.2f, 0.7f) },
        new AgentLook { crust = 1f, body = 1.25f, dry = 0.02f, stain = Color.white, powder = new Color(0.42f, 0.62f, 0.26f) },
        new AgentLook { film = 0.85f, body = 0.75f, sheen = 0.06f, dry = 0.03f, stain = new Color(0.86f, 0.88f, 0.86f, 0.35f) },
        new AgentLook { film = 0.25f, etch = 0.45f, crust = 0.9f, body = 1.1f, dry = 0.02f, stain = new Color(0.75f, 0.82f, 0.9f, 0.4f), powder = new Color(0.86f, 0.9f, 0.95f) },
        new AgentLook { film = 0.7f, oil = 0.35f, etch = 0.25f, body = 0.7f, sheen = 0.12f, dry = 0.16f, stain = new Color(0.9f, 0.62f, 0.3f, 0.5f) },
        new AgentLook { film = 1f, oil = 1f, body = 1.1f, sheen = 0.2f, dry = 0.012f, stain = new Color(0.24f, 0.14f, 0.05f, 1f) },
    };

    float film, oil, etch, crust, lensDrops;
    Color stain = Color.white, powder = Color.white, bite = Color.white;
    MaterialPropertyBlock vapour;
    ParticleSystem.Particle[] caught;
    static readonly int SheenId = Shader.PropertyToID("_Sheen"), DensityId = Shader.PropertyToID("_Density");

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
        EmitAt(purgeThump, chamberCentre + Vector3.up * 1.2f, 1, null, 9f, new Color(0.5f, 0.52f, 0.5f, 0.9f), 1f);
        Sweep(hoodField != null ? hoodField.transform.position : chamberCentre, new Color(0.8f, 0.85f, 0.8f), 0.8f, 8f, 1.1f, 0f, 0.6f, 1.6f);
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

    static void Lay(ref float level, float to, float gone, float dt)
    {
        if (to > level) level = Ease(level, to, 0.45f, dt);
        else level = Mathf.MoveTowards(level, to, gone * dt);
    }

    void Vapour(ParticleSystem ps, in AgentLook look, float density)
    {
        if (ps == null) return;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.GetPropertyBlock(vapour);
        vapour.SetFloat(SheenId, look.sheen);
        vapour.SetFloat(DensityId, density * look.body);
        r.SetPropertyBlock(vapour);
    }

    /// <summary>What reaches the hood goes up it, instead of balling under it.</summary>
    void Swallow(ParticleSystem ps)
    {
        if (ps == null) return;
        if (caught == null || caught.Length < ps.main.maxParticles) caught = new ParticleSystem.Particle[ps.main.maxParticles];
        int n = ps.GetParticles(caught);
        var mouth = hoodField.transform.position;
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            float d = (caught[i].position - mouth).sqrMagnitude;
            if (d > 1.1f || caught[i].remainingLifetime < 0.35f) continue;
            // Near the end of its life its own fade takes it out.
            caught[i].remainingLifetime = 0.35f;
            any = true;
        }
        if (any) ps.SetParticles(caught, n);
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

        // The lamps take the agent's colour too, so its vapour only needs a part of it.
        float grey = agent.grayscale;
        var tint = Color.Lerp(new Color(grey, grey, grey, 1f), agent, 0.55f);
        tint.a = 1f;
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
            if (hood > 0.05f || p > 0.05f) { Swallow(gasCloud); Swallow(floorFog); }
        }

        var look = Looks[Mathf.Clamp(System.Array.IndexOf(ChemicalExperiment.AgentNames, chemical.AgentName), 0, Looks.Length - 1)];
        if (vapour == null) vapour = new MaterialPropertyBlock();
        Vapour(gasCloud, look, 1.1f);
        Vapour(floorFog, look, 1.3f);
        foreach (var jet in inletJets) Vapour(jet, look, 1.3f);

        // What it leaves behind: laid down while it is in the air, washed off by a purge, and otherwise slow to dry.
        if (surfaces != null)
        {
            float laid = Mathf.Clamp01(density * 1.5f + f * 0.4f);
            float gone = look.dry * (1f + hood * 3f) + (chemical.Purging ? 0.35f : 0f);
            Lay(ref film, look.film * laid, gone, dt);
            Lay(ref oil, look.oil * laid, gone, dt);
            Lay(ref etch, look.etch * laid * 0.85f, chemical.Purging ? 0.1f : 0.01f, dt); // that doesn't wash off
            Lay(ref crust, look.crust * laid, gone, dt);
            if (laid > 0.05f)
            {
                float k = 1f - Mathf.Exp(-0.7f * laid * dt);
                stain = Color.Lerp(stain, look.stain, look.film > 0.05f ? k : 0f);
                powder = Color.Lerp(powder, look.powder, look.crust > 0.05f ? k : 0f);
                bite = Color.Lerp(bite, agent, k);
            }
            surfaces.Film = film; surfaces.Oil = oil; surfaces.Etch = etch; surfaces.Crust = crust;
            surfaces.FilmColor = stain; surfaces.CrustColor = powder; surfaces.AgentColor = bite;
            lensDrops = Ease(lensDrops, Mathf.Clamp01(density * 1.2f - 0.3f) * (mode == 1 ? 1f : 0.6f), 0.4f, dt);
            surfaces.LensDrops = lensDrops;
            surfaces.LensDropColor = look.film > 0.2f ? look.stain : agent;
        }

        // Corrosion over 106, fumes off it.
        float poison = chemical.AgentToxicity;
        corrosion = Ease(corrosion, Mathf.Clamp01(chemical.Toxicity / 100f * 0.7f + density * poison * 0.2f), 0.6f, dt);
        SetShell(corrosion, new ShellLook
        {
            Color = new Color(0.05f, 0.04f, 0.03f, 0.85f),
            Edge = agent * (0.3f + poison * 0.6f),
            Rim = agent * 0.12f,
            Pattern = new Vector4(0.45f, 0, 0, 0.65f),
            Displace = 0.022f,
            Curvature = 0.8f,
            Gloss = 1.1f,
            Runs = 1f,
        });
        var centre = SubjectCentre();
        if (fumes != null) fumes.transform.position = centre;
        Rate(fumes, density * poison * 18f + chemical.Toxicity / 100f * 6f);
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
