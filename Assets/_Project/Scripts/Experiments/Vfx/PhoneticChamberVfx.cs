using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-049's phonetic chamber: sound made visible.
///   transmit  dust shaken off the speaker grilles as the cones kick (anticipation), then a
///             pressure front from every speaker on each syllable (Wavefront: a sphere that bends the
///             room behind it and splits its colours), sweeping a band over the floor and the walls
///             where it meets them (ChamberSurfaces): the carrier frequency sets how many crests each ring carries and how
///             fast it travels; the inflection shapes it (fear trembles, sadness sinks, anger is
///             harsh and red-fringed, joy rises, desperation wavers). Dust in the exam lamp's beam
///             is stirred while the sound passes.
///   answer    049 replies with a ring of its own. A close match draws the dust towards it, a full
///             match swirls golden motes around it; a hostile tone repels the dust and darkens the
///             air with miasma, which also gathers at its feet as it gets agitated.
/// The lamp's beam follows the lamp, flicker and all.
/// </summary>
public class PhoneticChamberVfx : ChamberVfx
{
    [Header("Sound")]
    [Tooltip("Speaker mouths, facing into the chamber: where the rings start.")]
    [SerializeField] Transform[] speakers;
    [SerializeField] ParticleSystem soundRings;
    [SerializeField] ParticleSystem grilleDust;

    [Header("Lamp")]
    [SerializeField] Light examLamp;
    [SerializeField] Renderer lampBeam;
    [SerializeField] ParticleSystem motes;

    [Header("Subject")]
    [SerializeField] ParticleSystem miasma;
    [SerializeField] ParticleSystem answerRing;
    [SerializeField] ParticleSystem resonance;
    [SerializeField] ParticleSystemForceField subjectField;

    PhoneticExperiment phonetic;
    readonly List<float> syllables = new List<float>();
    readonly VfxBeat answer = new VfxBeat(0.1f, 0.5f, 2.2f);
    int emotion, frequency;
    float stir, pull, swirl, sick;
    int voice;
    float lampBase = 1f;
    Color beamBase;
    MaterialPropertyBlock beamBlock, ringBlock;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    static readonly int CrestsId = Shader.PropertyToID("_Crests");
    static readonly int StrengthId = Shader.PropertyToID("_Strength");
    static readonly int DispersionId = Shader.PropertyToID("_Dispersion");

    // Crest tint per inflection: NEUTRAL, FEAR, SADNESS, ANGER, JOY, DESPERATION.
    static readonly Color[] Tints =
    {
        new Color(0.45f, 0.8f, 0.6f, 0.75f),
        new Color(0.5f, 0.65f, 0.85f, 0.65f),
        new Color(0.3f, 0.45f, 0.9f, 0.7f),
        new Color(1f, 0.22f, 0.12f, 1f),
        new Color(1f, 0.8f, 0.35f, 0.8f),
        new Color(0.8f, 0.5f, 0.85f, 0.85f),
    };

    static readonly ShellLook Pestilence = new ShellLook
    {
        Color = new Color(0.03f, 0.028f, 0.02f, 0.8f),
        Edge = new Color(0.14f, 0.15f, 0.04f, 0f),
        Rim = new Color(0.03f, 0.03f, 0.01f, 0f),
        Pattern = new Vector4(0.5f, 0, 0.6f, 0),
        Displace = 0.003f,
        Curvature = 0.6f,
        Gloss = 0.5f,
        Runs = 0.4f,
    };

    protected override void Start()
    {
        base.Start();
        phonetic = experiment as PhoneticExperiment;
        if (phonetic != null)
        {
            phonetic.Transmitted += OnTransmitted;
            phonetic.Answered += OnAnswered;
        }
        beamBlock = new MaterialPropertyBlock();
        ringBlock = new MaterialPropertyBlock();
        if (examLamp != null) lampBase = Mathf.Max(0.01f, examLamp.intensity);
        if (lampBeam != null) beamBase = lampBeam.sharedMaterial.GetColor(ColorId);
    }

    void OnDestroy()
    {
        if (phonetic == null) return;
        phonetic.Transmitted -= OnTransmitted;
        phonetic.Answered -= OnAnswered;
    }

    void OnTransmitted(int phrase, int inflection, int carrier)
    {
        emotion = inflection;
        frequency = carrier;
        float f = carrier / 5f;
        // Each syllable peaks at (k + 0.5) / n of the playback, as the emitter gates it.
        int n = PhoneticExperiment.Syllables(phrase);
        syllables.Clear();
        const float windup = 0.12f;
        for (int k = 0; k < n; k++) syllables.Add(Time.time + windup + (k + 0.5f) / n * PhoneticExperiment.TransmitSeconds);

        foreach (var s in speakers) EmitAt(grilleDust, s.position, 4, s.forward * 0.5f, spread: 0.08f);

        if (soundRings != null)
        {
            var r = soundRings.GetComponent<ParticleSystemRenderer>();
            r.GetPropertyBlock(ringBlock);
            ringBlock.SetFloat(CrestsId, Mathf.Lerp(1f, 5f, f));
            ringBlock.SetFloat(StrengthId, inflection == 3 ? 0.17f : 0.1f);
            ringBlock.SetFloat(DispersionId, inflection == 3 ? 2.4f : 1.3f);
            r.SetPropertyBlock(ringBlock);
            var main = soundRings.main;
            main.gravityModifier = inflection == 2 ? 0.08f : inflection == 4 ? -0.06f : 0f;
        }
    }

    void Ring(Transform speaker)
    {
        float f = frequency / 5f;
        float size = 5.6f, life = Mathf.Lerp(1.5f, 0.75f, f);
        Vector3 velocity = speaker.forward * Mathf.Lerp(0.3f, 0.6f, f);
        int rings = 1;
        switch (emotion)
        {
            case 1: rings = 2; break; // fear: a doubled, trembling front
            case 3: size *= 1.2f; break;
            case 5: size *= Random.Range(0.6f, 1.25f); break;
        }
        for (int i = 0; i < rings; i++)
            EmitAt(soundRings, speaker.position, 1, velocity, size * (i == 0 ? 1f : Random.Range(0.85f, 0.95f)), Tints[emotion], life);
    }

    void OnAnswered(float match, bool hostile)
    {
        var at = SubjectCentre();
        if (match >= 0.95f)
        {
            answer.Fire(1f);
            EmitAt(answerRing, at, 1, null, 6f, new Color(1f, 0.8f, 0.35f, 1f), 1.6f);
            Sweep(at, new Color(1f, 0.72f, 0.28f), 0.9f, 6f, 1.9f, 2f, 0.4f, 0.8f);
            Emit(resonance, 45);
            pull = 0.5f; swirl = 2.2f;
        }
        else if (match >= 0.6f)
        {
            answer.Fire(0.7f);
            EmitAt(answerRing, at, 1, null, 4.6f, new Color(0.9f, 0.75f, 0.4f, 0.6f), 1.4f);
            Sweep(at, new Color(0.9f, 0.7f, 0.35f), 0.5f, 4.5f, 1.6f, 1f, 0.32f, 0.5f);
            pull = 0.45f; swirl = 0.4f;
        }
        else if (match >= 0.25f)
        {
            answer.Fire(0.4f);
            EmitAt(answerRing, at, 1, null, 3.2f, new Color(0.4f, 0.5f, 0.45f, 0.35f), 1.2f);
            pull = 0.2f; swirl = 0f;
        }
        if (hostile)
        {
            answer.Fire(1f);
            EmitAt(answerRing, at, 1, null, 7f, new Color(1f, 0.08f, 0.05f, 1f), 1.1f);
            Sweep(at, new Color(1f, 0.1f, 0.06f), 1.1f, 7f, 1.2f, 1.5f, 0.45f, 1.6f);
            Emit(miasma, 14);
            pull = -1.4f; swirl = 0f;
        }
    }

    protected override void Animate(float dt)
    {
        if (phonetic == null) return;
        answer.Tick(dt);

        for (int i = syllables.Count - 1; i >= 0; i--)
        {
            if (Time.time < syllables[i]) continue;
            syllables.RemoveAt(i);
            foreach (var s in speakers) Ring(s);
            // One of them is seen going over the floor and the walls, each in turn.
            if (speakers.Length > 0)
            {
                float f = frequency / 5f;
                var tint = Tints[emotion];
                Sweep(speakers[voice++ % speakers.Length].position, tint, (emotion == 3 ? 0.75f : 0.5f) * tint.a, 6.5f, Mathf.Lerp(1.5f, 0.85f, f),
                    Mathf.Lerp(0.8f, 3f, f), Mathf.Lerp(0.3f, 0.2f, f), emotion == 3 ? 1.1f : 0.6f);
            }
        }

        // The sound stirs the dust while it passes and for a moment after.
        stir = Ease(stir, phonetic.Transmitting ? 1f : 0f, phonetic.Transmitting ? 6f : 1.2f, dt);
        if (motes != null)
        {
            var noise = motes.noise;
            noise.strengthMultiplier = 0.04f + stir * (emotion == 3 ? 0.9f : 0.5f);
        }

        var feet = SubjectFeet();
        if (miasma != null) miasma.transform.position = feet + Vector3.up * 0.35f;
        Rate(miasma, Mathf.Pow(experiment.Mood, 1.8f) * 18f);
        if (resonance != null) resonance.transform.position = SubjectCentre();
        if (subjectField != null)
        {
            subjectField.transform.position = SubjectCentre();
            subjectField.gravity = pull * answer.Value / Mathf.Max(answer.Strength, 0.01f);
            subjectField.rotationSpeed = swirl * answer.Value;
        }

        // The Pestilence it talks about, showing on it as it loses its patience.
        sick = Ease(sick, Mathf.Clamp01((experiment.Mood - 0.45f) * 0.8f), 0.4f, dt);
        SetShell(sick, Pestilence);
        if (surfaces != null)
        {
            surfaces.Etch = sick * 0.4f;
            surfaces.AgentColor = new Color(0.3f, 0.32f, 0.08f);
        }

        if (lampBeam != null && examLamp != null)
        {
            lampBeam.GetPropertyBlock(beamBlock);
            beamBlock.SetColor(ColorId, beamBase);
            beamBlock.SetFloat(IntensityId, examLamp.enabled ? examLamp.intensity / lampBase : 0f);
            lampBeam.SetPropertyBlock(beamBlock);
        }
    }
}
