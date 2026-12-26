using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The test chamber's effects, driven by the experiment's state rather than on timers: each room
/// subclasses it and turns its simulation (temperature, transmissions, emissions, agents) into
/// particles, beams, distortion and an overlay on the subject. Built by ChamberVfxBuilder.
///
/// Shared here: dust motes hanging in the air, sparks during a breach, and the subject's shell
/// (a copy of its renderers drawn with a SCP/VFX/Surface material: frost, corrosion, glow).
/// Everything is seen through a 480x360 CCTV feed at 12 fps, so effects lean on big shapes,
/// value contrast and slow motion, with fast things drawn as streaks.
/// </summary>
public abstract class ChamberVfx : MonoBehaviour
{
    [SerializeField] protected ExperimentController experiment;

    [Header("Shared")]
    [Tooltip("Dust motes hanging in the chamber air.")]
    [SerializeField] protected ParticleSystem dust;
    [Tooltip("Sparks spat from a junction box while containment is breached.")]
    [SerializeField] protected ParticleSystem breachSparks;
    [Tooltip("SCP/VFX/Surface material drawn over the subject.")]
    [SerializeField] protected Material shellMaterial;
    [Tooltip("What is left on the chamber's surfaces and on the camera's lens.")]
    [SerializeField] protected ChamberSurfaces surfaces;

    protected Renderer[] shell = new Renderer[0];
    Renderer[] shellSources = new Renderer[0];
    MaterialPropertyBlock shellBlock;
    Renderer[] subjectRenderers = new Renderer[0];
    float nextSpark;

    static readonly int AmountId = Shader.PropertyToID("_Amount");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    static readonly int PatternId = Shader.PropertyToID("_PatternChannel");
    static readonly int DisplaceId = Shader.PropertyToID("_Displace");
    static readonly int CurvatureWeightId = Shader.PropertyToID("_CurvatureWeight");
    static readonly int GlossId = Shader.PropertyToID("_Gloss");
    static readonly int RunsId = Shader.PropertyToID("_Runs");

    /// <summary>How the subject's shell looks for one effect.</summary>
    protected struct ShellLook
    {
        public Color Color, Edge, Rim;
        /// <summary>x fbm, y frost ferns, z a network of veins, w rust.</summary>
        public Vector4 Pattern;
        public float Displace, Curvature;
        /// <summary>How wet it looks, and how much of it runs down the body.</summary>
        public float Gloss, Runs;
    }

    protected virtual void Start()
    {
        shellBlock = new MaterialPropertyBlock();
        if (experiment != null && experiment.Subject != null)
        {
            subjectRenderers = experiment.Subject.GetComponentsInChildren<Renderer>();
            SubjectMotion = experiment.Subject.GetComponent<SubjectMotion>();
            if (shellMaterial != null) shell = SurfaceShell.Build(experiment.Subject, shellMaterial);
        }
        // It takes the same lamps as what it covers, and is hidden with it. It is drawn even with
        // nothing on it: it keeps the subject out of what is painted on the chamber (stencil).
        shellSources = System.Array.ConvertAll(shell, r => r.transform.parent.GetComponent<Renderer>());
        for (int i = 0; i < shell.Length; i++) if (shellSources[i] != null) shell[i].renderingLayerMask = shellSources[i].renderingLayerMask;
        SetShell(0f, default);
    }

    protected virtual void Update()
    {
        if (experiment == null) return;
        if (experiment.ContainmentLost && breachSparks != null && Time.time >= nextSpark)
        {
            // Irregular bursts: a shorting box spits, pauses, spits again.
            nextSpark = Time.time + Random.Range(0.2f, 1.2f);
            breachSparks.Emit(Random.Range(6, 22));
        }
        Animate(Time.deltaTime);
    }

    /// <summary>Drives the room's effects from the experiment, every frame.</summary>
    protected abstract void Animate(float dt);

    /// <summary>A pressure front, if the room has surfaces to draw it on (ChamberSurfaces.Sweep).</summary>
    protected void Sweep(Vector3 at, Color colour, float strength, float reach, float seconds, float crests = 0f, float width = 0.22f, float bend = 0.6f)
    {
        if (surfaces != null) surfaces.Sweep(at, colour, strength, reach, seconds, crests, width, bend);
    }

    // ---------------------------------------------------------------- helpers

    protected static void Rate(ParticleSystem ps, float perSecond)
    {
        if (ps == null) return;
        var emission = ps.emission;
        emission.rateOverTime = Mathf.Max(0f, perSecond);
    }

    protected static void Emit(ParticleSystem ps, int count)
    {
        if (ps != null && count > 0) ps.Emit(count);
    }

    /// <summary>Emits count particles at a point (and an optional velocity, size, colour, lifetime).</summary>
    protected static void EmitAt(ParticleSystem ps, Vector3 position, int count, Vector3? velocity = null,
        float size = -1f, Color? color = null, float lifetime = -1f, float spread = 0f)
    {
        if (ps == null) return;
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            p.position = position + Random.insideUnitSphere * spread;
            if (velocity.HasValue) p.velocity = velocity.Value;
            if (size > 0f) p.startSize = size;
            if (color.HasValue) p.startColor = color.Value;
            if (lifetime > 0f) p.startLifetime = lifetime;
            ps.Emit(p, 1);
        }
    }

    protected static void Tint(ParticleSystem ps, Color color)
    {
        if (ps == null) return;
        var main = ps.main;
        main.startColor = color;
    }

    /// <summary>Frame-rate independent approach of current to target (speed per second).</summary>
    protected static float Ease(float current, float target, float speed, float dt) =>
        Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));

    /// <summary>Centre of the subject's visible body (it moves: the statue teleports, 106 sinks).</summary>
    protected Vector3 SubjectCentre()
    {
        if (subjectRenderers.Length == 0) return experiment != null && experiment.Subject != null ? experiment.Subject.position : transform.position;
        var b = subjectRenderers[0].bounds;
        foreach (var r in subjectRenderers) if (r != null && r.enabled) b.Encapsulate(r.bounds);
        return b.center;
    }

    /// <summary>How the subject is moving, or null.</summary>
    protected SubjectMotion SubjectMotion { get; private set; }

    protected Vector3 SubjectFeet() => experiment != null && experiment.Subject != null ? experiment.Subject.position : transform.position;

    protected void SetShell(float amount, in ShellLook look)
    {
        if (shell.Length == 0) return;
        shellBlock.SetFloat(AmountId, Mathf.Clamp01(amount));
        shellBlock.SetColor(ColorId, look.Color);
        shellBlock.SetColor(EdgeColorId, look.Edge);
        shellBlock.SetColor(RimColorId, look.Rim);
        shellBlock.SetVector(PatternId, look.Pattern);
        shellBlock.SetFloat(DisplaceId, look.Displace);
        shellBlock.SetFloat(CurvatureWeightId, look.Curvature);
        shellBlock.SetFloat(GlossId, look.Gloss);
        shellBlock.SetFloat(RunsId, look.Runs);
        for (int i = 0; i < shell.Length; i++)
        {
            if (shell[i] == null) continue;
            shell[i].enabled = shellSources[i] == null || shellSources[i].enabled;
            shell[i].SetPropertyBlock(shellBlock);
        }
    }
}

/// <summary>
/// Copies of a model's renderers with an overlay material on every submesh, drawn over the
/// original: skinned meshes share its bones, so the overlay follows the animation.
/// </summary>
public static class SurfaceShell
{
    public static Renderer[] Build(Transform subject, Material material, bool hidden = false)
    {
        var shells = new List<Renderer>();
        foreach (var source in subject.GetComponentsInChildren<Renderer>(hidden))
        {
            if (!source.enabled || source is ParticleSystemRenderer || source is LineRenderer || source.name.EndsWith("_Shell")) continue;
            Mesh mesh = source is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                : source.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;

            var go = new GameObject(source.name + "_Shell");
            go.transform.SetParent(source.transform, false);
            Renderer copy;
            if (source is SkinnedMeshRenderer s)
            {
                var sk = go.AddComponent<SkinnedMeshRenderer>();
                sk.sharedMesh = mesh;
                sk.bones = s.bones;
                sk.rootBone = s.rootBone;
                sk.localBounds = s.localBounds;
                sk.quality = s.quality;
                sk.updateWhenOffscreen = true;
                copy = sk;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                copy = go.AddComponent<MeshRenderer>();
            }
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            copy.sharedMaterials = materials;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.receiveShadows = false;
            copy.lightProbeUsage = LightProbeUsage.Off;
            copy.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shells.Add(copy);
        }
        return shells.ToArray();
    }
}
