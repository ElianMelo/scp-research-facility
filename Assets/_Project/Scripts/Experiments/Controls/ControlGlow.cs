using System;
using UnityEngine;

/// <summary>What a control's light should show: how bright, how much of a ring or bar, and in what colour.</summary>
public struct GlowSignal
{
    /// <summary>Inactive: off, not selected, or of no use just now.</summary>
    public const float Idle = 0.14f;
    /// <summary>It would do something if it were worked now.</summary>
    public const float Ready = 0.55f;
    /// <summary>Active: on, selected, at work.</summary>
    public const float On = 1f;

    /// <summary>How much of a ring or slot is lit at the first setting: it is set to something, not off.</summary>
    public const float Least = 0.07f;

    public float Level;
    /// <summary>How far along its ring or slot it is lit, 0 to 1, or below zero for all of it.</summary>
    public float Fill;
    /// <summary>In place of the control's own colour.</summary>
    public Color? Colour;

    /// <summary>Which way it wants to be turned, -1 to 1: its light runs out of where it stands, on for more or back for less.</summary>
    public float Drift;

    public GlowSignal(float level, float fill = -1f, Color? colour = null, float drift = 0f)
    {
        Level = level; Fill = fill; Colour = colour; Drift = drift;
    }

    public static implicit operator GlowSignal(float level) => new GlowSignal(level);
}

/// <summary>
/// The light in a control: a part of it (the plate under a key and its legend, a ring round a cap or a knob, a
/// slider's slot) is lit plastic (SCP/Controls/Glow, SCP/Controls/Legend), and what it throws on the things round it is
/// worked out from the shape of that part (SCP/Controls/Spill), with no lamp anywhere. Three states can be told apart at a glance: inactive is its own colour, dim; active is
/// bright; failing (PanelControl.Faulty, see ControlFaults) is ash grey, stuttering and full of noise.
/// What is active is told by the room (PanelControl.LitBy), or else read off the control: a switch
/// that is on, a knob or slider filled up to its setting, a button while a session runs.
/// </summary>
[ExecuteAlways, DefaultExecutionOrder(60)]
public class ControlGlow : MonoBehaviour
{
    public enum Shape { Pad, Ring, Bar, Under }

    /// <summary>One lit part: a material slot of a renderer, and how the light lies in it (metres, in its own space).</summary>
    [Serializable]
    public class Lens
    {
        public Renderer renderer;
        public int slot;
        public Shape shape;
        [Tooltip("Pad: its middle, and one over its half size. Under a cap: half the cap's size, and between them its corner.")]
        public Vector3 centre, scale;
        [Tooltip("Ring: its first degree (0 is up the desk) and its span. Bar: its first metre and its span. Under a cap: how fast it dies away from it.")]
        public Vector2 arc = new Vector2(0f, 360f);
        [Tooltip("It is lit only up to the control's setting.")]
        public bool fills;
        [Tooltip("How bright it is beside the control's other parts.")]
        public float share = 1f;
        [Tooltip("The plastic's own colour.")]
        public Color body = new Color(0.1f, 0.1f, 0.1f);
        [Tooltip("Made for the light alone: it goes with the control when that is not fitted.")]
        public bool own;
        [Tooltip("The light it throws, not the part itself: half the part's size (or its radius), its height, and how far it reaches.")]
        public Vector4 spill;
        [Tooltip("The rim that light stays inside: its middle and half its size. None when zero.")]
        public Vector4 rim;
    }

    static readonly int GlowId = Shader.PropertyToID("_Glow"), BodyId = Shader.PropertyToID("_Body"), LevelId = Shader.PropertyToID("_Level"), FailId = Shader.PropertyToID("_Fail"),
        FillId = Shader.PropertyToID("_Fill"), ShapeId = Shader.PropertyToID("_Shape"), CentreId = Shader.PropertyToID("_Centre"), ScaleId = Shader.PropertyToID("_Scale"),
        ArcId = Shader.PropertyToID("_Arc"), SeedId = Shader.PropertyToID("_Seed"), DriftId = Shader.PropertyToID("_Drift"),
        SpillId = Shader.PropertyToID("_Spill"), RimId = Shader.PropertyToID("_Rim");

    [SerializeField] Color colour = Color.white;
    [SerializeField] Lens[] lenses = new Lens[0];

    PanelControl control;
    ExperimentController experiment;
    MaterialPropertyBlock block;
    float level, fill = 1f, fail, seed, drift, shownDrift;
    Color hue;
    float shownLevel = -1f, shownFill, shownFail;
    Color shownHue;
    bool hidden;

    /// <summary>Tells what to show, for a light that has no control of its own.</summary>
    public Func<GlowSignal> Source { get; set; }
    /// <summary>How bright a scene that has the room (Ending) wants it, whatever its control is doing. Null: as usual.</summary>
    public float? Held { get; set; }
    /// <summary>It goes on working after containment is lost, for a scene that has a use for it.</summary>
    public bool Spared { get; set; }
    public Color Colour => colour;
    /// <summary>How bright it is right now, flicker and all.</summary>
    public float Shown => shownLevel;

    public void Configure(Color light, Lens[] parts)
    {
        colour = light; lenses = parts;
        Preview();
    }

    void OnEnable()
    {
        if (!Application.isPlaying) Preview();
    }

    /// <summary>In the editor every part shows its own colour, inactive.</summary>
    void Preview() => Show(GlowSignal.Idle, 1f, 0f, colour);

    void Start()
    {
        if (!Application.isPlaying) return;
        control = GetComponent<PanelControl>();
        experiment = FindFirstObjectByType<ExperimentController>();
        seed = Mathf.Repeat(transform.position.x * 71.3f + transform.position.z * 39.7f + transform.position.y * 17.1f, 50f);
        hue = colour;
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        bool away = control != null && control.Sealed;
        if (away != hidden)
        {
            hidden = away;
            foreach (var lens in lenses) if (lens.own && lens.renderer != null) lens.renderer.enabled = !away;
            level = 0f;
        }
        if (away) return;

        float dt = Time.deltaTime, time = Time.time;
        if (Held.HasValue)
        {
            level = Mathf.MoveTowards(level, Held.Value, dt * 5f);
            fail = 0f;
            Show(level, 2f, 0f, colour);
            return;
        }
        var signal = Source != null ? Source() : control != null && control.Signal != null ? control.Signal() : Unprompted();
        float goal = signal.Level;
        if (control != null)
        {
            if (control.Hovered) goal += 0.16f + goal * 0.15f;
            // It flares as it is worked, and dies away.
            float since = time - control.TouchedAt;
            if (since < 1.5f) goal += 0.75f * Mathf.Exp(-since * 5.5f);
        }
        // A lamp comes on quicker than it dies down.
        level = Mathf.Lerp(level, goal, 1f - Mathf.Exp(-dt * (goal > level ? 26f : 13f)));
        fill = Mathf.Lerp(fill, signal.Fill < 0f ? 1f : signal.Fill, 1f - Mathf.Exp(-dt * 18f));
        // It dies down before it runs the other way.
        drift = Mathf.MoveTowards(drift, signal.Drift * drift < 0f ? 0f : signal.Drift, dt * 2.5f);
        hue = Color.Lerp(hue, signal.Colour ?? colour, 1f - Mathf.Exp(-dt * 16f));

        bool lost = !Spared && experiment != null && experiment.ContainmentLost;
        float broken = lost ? 1f : control != null && control.Faulty ? 1f - control.Contact * 0.8f : 0f;
        fail = Mathf.MoveTowards(fail, broken, dt * (broken > fail ? 5f : 2.5f));

        float shown = level * Sag(time);
        if (fail > 0f) shown = Mathf.Lerp(shown, Stutter(time) + (level - signal.Level) * 0.4f, fail);
        Show(shown, signal.Fill < 0f && fill > 0.995f ? 2f : fill, fail, hue);
    }

    GlowSignal Unprompted()
    {
        bool live = experiment != null && experiment.IsRunning;
        if (control is StepControl step)
            return step.Count == 2 ? (step.Index > 0 ? GlowSignal.On : GlowSignal.Idle) : new GlowSignal(live ? GlowSignal.On : 0.45f, Mathf.Max(GlowSignal.Least, step.Normalized));
        return live ? GlowSignal.Ready : GlowSignal.Idle;
    }

    /// <summary>A bad contact: it buzzes, goes out, catches again too bright.</summary>
    float Stutter(float t)
    {
        float slow = Mathf.PerlinNoise(t * 1.7f, seed), fast = Mathf.PerlinNoise(t * 13f, seed + 9f);
        if (slow < 0.34f) return 0.05f + 0.1f * fast;
        if (fast > 0.78f) return 1.15f;
        return 0.3f + 0.5f * fast;
    }

    /// <summary>The desk's supply sags, all of it at once, while an interference is far gone.</summary>
    float Sag(float t)
    {
        var interference = experiment != null ? experiment.Interference : null;
        if (interference == null || interference.Stage < 2) return 1f;
        float dip = Mathf.InverseLerp(interference.Stage == 2 ? 0.6f : 0.5f, 0.78f, Mathf.PerlinNoise(t * 6.5f, 0.37f));
        return 1f - 0.65f * dip;
    }

    void Show(float bright, float upTo, float failing, Color light)
    {
        // A failing one moves all the time; the rest are only touched when something changes.
        bool same = drift == shownDrift && Mathf.Abs(bright - shownLevel) < 0.002f && Mathf.Abs(upTo - shownFill) < 0.001f && failing <= 0f && shownFail <= 0f && light == shownHue;
        if (same && Application.isPlaying) return;
        shownDrift = drift; shownLevel = bright; shownFill = upTo; shownFail = failing; shownHue = light;
        block ??= new MaterialPropertyBlock();
        foreach (var lens in lenses)
        {
            if (lens.renderer == null) continue;
            block.Clear();
            block.SetColor(GlowId, light);
            block.SetColor(BodyId, lens.body);
            // However faint a part is, a failing one has to be noticed. A dim one throws next to nothing.
            bool thrown = lens.spill.w > 0f;
            block.SetFloat(LevelId, thrown ? Mathf.Max(0f, bright - 0.1f) * lens.share : bright * Mathf.Lerp(lens.share, Mathf.Max(lens.share, 1.5f), failing));
            if (thrown)
            {
                block.SetVector(SpillId, lens.spill);
                block.SetVector(RimId, lens.rim);
            }
            block.SetFloat(FailId, failing);
            block.SetFloat(FillId, lens.fills ? upTo : 2f);
            block.SetFloat(DriftId, lens.fills ? drift : 0f);
            block.SetFloat(ShapeId, (float)lens.shape);
            block.SetVector(CentreId, lens.centre);
            block.SetVector(ScaleId, lens.scale);
            block.SetVector(ArcId, lens.arc);
            block.SetFloat(SeedId, seed);
            lens.renderer.SetPropertyBlock(block, lens.slot);
        }
    }
}
