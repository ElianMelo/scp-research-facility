using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds each test chamber's effects rig for ExperimentSceneBuilder: the particle systems, beams,
/// force fields and materials, anchored to the chamber's own hardware (the dewar, burner and
/// vacuum pump; the horn speakers and exam lamp; the emitters; the nozzle ring, gas inlets, fog
/// machine and extraction hood), and the room's ChamberVfx that drives them from the experiment.
///
/// Particle setup follows the usual principles: every system has a shape that matches where the
/// stuff physically comes from; size and alpha curves give each particle its own anticipation
/// (grow in), body and dissipation (alpha erodes it away); drag (limit velocity) makes jets billow
/// instead of flying; gravity sinks cold and heavy gases and lifts hot ones; curl-noise turbulence
/// breaks up straight paths; force fields stand in for pumps, fans and hoods; fast particles are
/// stretched billboards; and a minimum screen size keeps motes from vanishing at the feed's low
/// resolution. Pressure fronts are spheres (Wavefront), fire has its own shader (Fire), and two quads
/// in front of the feed camera paint what the experiment leaves on the chamber (ChamberSurface) and
/// on the lens (Lens). Custom vertex streams send each particle's age and a stable random number to the
/// shaders for erosion and per-particle variation.
/// </summary>
public static class ChamberVfxBuilder
{
    const string MaterialDir = "Assets/_Project/Materials/VFX";
    const string ConePath = MaterialDir + "/VFX_BeamCone.asset";

    const string SpherePath = MaterialDir + "/VFX_WaveSphere.asset";
    const string FlamePath = MaterialDir + "/VFX_FlameCard.asset";

    static Texture2D noiseTex, flowTex, decayTex, crystalTex;

    static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
        ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
    };
    /// <summary>The same for a mesh particle, which bends the picture along its normals.</summary>
    static readonly List<ParticleSystemVertexStream> MeshStreams = new List<ParticleSystemVertexStream>
    {
        ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
        ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
    };

    // ---------------------------------------------------------------- cameras

    /// <summary>
    /// The chamber is only ever seen through the CCTV feed: give its camera the depth texture
    /// (soft particles, depth gradients, beam contact) and opaque texture (refraction), at full
    /// resolution, since the feed is small to begin with.
    /// </summary>
    public static void PrepareFeedCamera(Camera feed)
    {
        var data = feed.GetUniversalAdditionalCameraData();
        data.requiresDepthOption = CameraOverrideOption.On;
        data.requiresColorOption = CameraOverrideOption.On;
        EditorUtility.SetDirty(data);

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            var so = new SerializedObject(urp);
            var downsampling = so.FindProperty("m_OpaqueDownsampling");
            if (downsampling != null && downsampling.intValue != (int)Downsampling.None)
            {
                downsampling.intValue = (int)Downsampling.None;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    // ---------------------------------------------------------------- rooms

    public static void Thermal(Transform chamber, Camera feed, ThermalExperiment experiment)
    {
        var rig = Begin<ThermalChamberVfx>(chamber, feed, experiment, new Vector3(7f, 3.6f, 7f), "VFX_Shell_939");
        var root = rig.transform;
        var o = chamber.position;
        var floor = FloorPlane(root, o.y);
        var ceiling = CeilingPlane(root, o.y + 3.6f);
        rig.GetComponent<ChamberSurfaces>().ConfigureClouds(FeedQuad(feed, "ChamberClouds", Mat("VFX_ChamberClouds", "SCP/VFX/ChamberClouds", null)),
            new Bounds(o + Vector3.up * 1.8f, new Vector3(7f, 3.6f, 7f)));
        var centre = o + new Vector3(0f, 0.4f, 0.4f);

        // Cold: fog pooling over the floor; the dewar's jet with its hiss.
        var cryoFog = new Fx(root, "CryoFog", o + new Vector3(0f, 0.3f, 0.3f), Quaternion.identity, Smoke("VFX_CryoFog", m =>
            {
                m.SetColor("_Color", new Color(0.86f, 0.94f, 1f));
                m.SetColor("_EdgeColor", new Color(0.62f, 0.76f, 0.92f));
                m.SetColor("_ShadowColor", new Color(0.5f, 0.6f, 0.72f));
                m.SetFloat("_Density", 1.5f);
                m.SetFloat("_DepthRange", 1.1f);
                m.SetFloat("_DepthGradient", 0.7f);
                m.SetFloat("_FlowSpeed", 0.07f);
                m.SetFloat("_FlowStrength", 0.4f);
            }), 500)
            .Box(new Vector3(5.8f, 0.35f, 5.8f)).Life(6f, 9f).Speed(0.02f, 0.12f).Size(1.4f, 2.6f).Spin(12f)
            .Fade(0.25f, 0.55f, 0.55f).Grow(0.6f, 1.35f).Gravity(0.015f).Drag(0.3f).Turbulence(0.12f, 0.25f)
            .Collide(floor, 0f, 0f).External().Ps;

        var dewar = PropBounds(chamber, "Dewar");
        var jetFrom = dewar.HasValue
            ? new Vector3(dewar.Value.max.x, dewar.Value.min.y + dewar.Value.size.y * 0.75f, dewar.Value.center.z)
            : o + new Vector3(-3.2f, 1.2f, 2.6f);
        var jetAim = Quaternion.LookRotation(centre - jetFrom);
        var jetMat = Smoke("VFX_CryoJet", m =>
        {
            m.SetColor("_Color", new Color(0.92f, 0.97f, 1f));
            m.SetColor("_EdgeColor", new Color(0.7f, 0.84f, 1f));
            m.SetFloat("_Density", 2.1f);
            m.SetFloat("_Distort", 0.2f);
            m.SetFloat("_ErosionMix", 0.85f);
            m.SetFloat("_FlowSpeed", 0.35f);
        });
        var cryoJet = new Fx(root, "CryoJet", jetFrom, jetAim, jetMat, 200)
            .Cone(9f, 0.05f).Life(1.6f, 2.6f).Speed(3.5f, 5.5f).Size(0.22f, 0.45f).Spin(40f)
            .Grow(0.5f, 4f, 3f).Drag(0.6f).Gravity(0.12f).Turbulence(0.35f, 0.7f)
            .Fade(0.04f, 0.4f, 0.85f).Collide(floor, 0f, 0f).External().Ps;
        var cryoHiss = new Fx(root, "CryoHiss", jetFrom, jetAim, jetMat, 40)
            .Cone(20f, 0.03f).Life(0.3f, 0.5f).Speed(1f, 2f).Size(0.08f, 0.16f).Grow(0.5f, 2.2f)
            .Fade(0.05f, 0.3f, 0.6f).Ps;

        // Heat: steam off the grate, refraction over the burner and lamp, the burner's flame.
        var grate = PropBounds(chamber, "FloorGrate");
        var steamAt = grate.HasValue ? new Vector3(grate.Value.center.x, o.y + 0.05f, grate.Value.center.z) : o + new Vector3(0f, 0.05f, -1f);
        var steam = new Fx(root, "Steam", steamAt, Up, Smoke("VFX_Steam", m =>
            {
                m.SetColor("_Color", new Color(1f, 0.98f, 0.95f));
                m.SetColor("_EdgeColor", new Color(0.88f, 0.88f, 0.9f));
                m.SetFloat("_Density", 1.1f);
                m.SetFloat("_ErosionMix", 0.75f);
                m.SetFloat("_LightInfluence", 0.75f);
                m.SetFloat("_FlowSpeed", 0.22f);
                m.SetVector("_NoiseB", new Vector4(1.7f, 1.7f, 0f, -0.12f));
            }), 300)
            .Box(new Vector3(1.2f, 1.2f, 0.05f)).Life(3.5f, 5f).Speed(0.3f, 0.55f).Size(0.35f, 0.65f).Spin(25f)
            .Grow(0.6f, 3.4f).Gravity(-0.025f).Drag(0.4f).Turbulence(0.3f, 0.5f).Collide(ceiling, 0f, 0f)
            .Fade(0.15f, 0.45f, 0.4f).External().Ps;

        var burner = PropBounds(chamber, "Burner");
        var burnerTop = burner.HasValue ? new Vector3(burner.Value.center.x, burner.Value.max.y, burner.Value.center.z) : o + new Vector3(-1.4f, 1f, 1.4f);
        var lamp = PropBounds(chamber, "HeatLamp");
        var lampHead = lamp.HasValue ? new Vector3(lamp.Value.center.x, lamp.Value.max.y - 0.1f, lamp.Value.center.z) : o + new Vector3(1.5f, 1.6f, 1.5f);
        var hazeMat = HeatHazeMaterial();
        var heatHaze = new[] { burnerTop, lampHead }.Select((at, i) =>
            new Fx(root, "HeatHaze_" + i, at, Up, hazeMat, 40)
                .Cone(15f, 0.15f).Life(1.4f, 2f).Speed(0.35f, 0.6f).Size(0.5f, 0.8f).Grow(0.8f, 1.7f)
                .Fade(0.2f, 0.6f, 1f).Turbulence(0.2f, 0.8f).Ps).ToArray();

        // Fire: a tall flame on the burner with tongues breaking off it, what an injection throws
        // over the room, and the grate burning once the chamber is an incinerator.
        var fireMat = Fire("VFX_Flame", m =>
        {
            m.SetFloat("_Card", 0f);
            m.SetFloat("_Soot", 0.55f);
        });
        var flameCard = FlameCard(root, "FlameCard", burnerTop - Vector3.up * 0.06f, 0.95f, 2f, Fire("VFX_FlameCard", m =>
        {
            m.SetFloat("_Card", 1f);
            m.SetFloat("_Power", 0f);
            m.SetFloat("_Soot", 0.4f);
            m.SetVector("_Tongues", new Vector4(0.34f, 0.24f, 0f, 0f));
        }));
        var flame = new Fx(root, "Flame", burnerTop, Up, fireMat, 200)
            .Cone(10f, 0.12f).Life(0.45f, 0.8f).Speed(1f, 1.9f).Tall(0.4f, 0.65f, 1.9f)
            .Grow(0.7f, 1.3f).Gravity(-0.25f).Turbulence(0.4f, 1.6f, 0.6f).Fade(0.08f, 0.5f, 1f).Ps;
        var fireJet = new Fx(root, "FireJet", burnerTop + Vector3.up * 0.1f, Quaternion.LookRotation(centre + Vector3.up * 0.7f - burnerTop), fireMat, 260)
            .Cone(13f, 0.08f).Life(0.6f, 1.15f).Speed(3.2f, 5.2f).Size(0.4f, 0.7f).Spin(80f)
            .Grow(0.5f, 3f, 2.5f).Drag(0.55f).Gravity(-0.14f).Turbulence(0.6f, 0.9f, 0.5f).Fade(0.04f, 0.5f, 1f).External().Ps;
        var grateFire = new Fx(root, "GrateFire", steamAt, Up, fireMat, 200)
            .Box(new Vector3(1.1f, 1.1f, 0.03f)).Life(0.5f, 0.95f).Speed(0.8f, 1.8f).Tall(0.5f, 0.9f, 1.35f)
            .Grow(1f, 0.7f).Gravity(-0.2f).Turbulence(0.35f, 1.4f, 0.6f).Fade(0.08f, 0.45f, 1f).External().Ps;
        var glowGo = new GameObject("FireLight");
        glowGo.transform.SetParent(root, false);
        glowGo.transform.position = burnerTop + Vector3.up * 0.7f;
        var fireLight = glowGo.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = new Color(1f, 0.46f, 0.14f);
        fireLight.range = 7f;
        fireLight.intensity = 0f;
        fireLight.enabled = false;
        var embers = new Fx(root, "Embers", burnerTop, Up, Glow("VFX_Embers", m =>
            {
                m.SetColor("_Color", new Color(6f, 3f, 1.2f));
                m.SetColor("_CoolColor", new Color(1.5f, 0.25f, 0.05f));
                m.SetFloat("_CoreSize", 0.35f);
                m.SetFloat("_HaloStrength", 0.5f);
                m.SetFloat("_Flicker", 0.5f);
                m.SetFloat("_ErodeOverLife", 0.7f);
            }), 300)
            .Cone(25f, 0.08f).Life(1f, 2.4f).Speed(1.2f, 2.8f).Size(0.025f, 0.05f).Gravity(-0.08f)
            .Turbulence(0.6f, 1.2f).Stretch(0.06f).Fade(0.02f, 0.6f, 1f).MinSize(0.004f).External().Ps;

        // Air: dust streaks into the vacuum pump; the vent fan's pull.
        var pump = PropBounds(chamber, "VacuumPump");
        var inlet = pump.HasValue ? new Vector3(pump.Value.min.x, pump.Value.center.y, pump.Value.center.z) : o + new Vector3(3.2f, 0.6f, 2.6f);
        var pumpField = ForceField(root, "PumpField", inlet, 3f);
        var vacuumDust = new Fx(root, "VacuumDust", inlet, Quaternion.identity, DustMaterial(), 600)
            .Sphere(3.2f, false).Life(1.2f, 2f).Speed(0f, 0f).Size(0.022f, 0.045f).Stretch(0.09f)
            .Fade(0.15f, 0.8f, 1f).MinSize(0.004f).External().Ps;
        // Wisps of what moisture is left, drawn out long as they go in.
        var vacuumMist = new Fx(root, "VacuumMist", inlet, Quaternion.identity, Smoke("VFX_VacuumMist", m =>
            {
                m.SetColor("_Color", new Color(0.8f, 0.86f, 0.9f));
                m.SetColor("_EdgeColor", new Color(0.6f, 0.68f, 0.76f));
                m.SetFloat("_Density", 1.1f);
                m.SetFloat("_ErosionMix", 0.8f);
                m.SetFloat("_FlowSpeed", 0.5f);
                m.SetFloat("_Distort", 0.24f);
            }), 160)
            .Sphere(2.8f, false).Life(1.2f, 1.9f).Speed(0f, 0f).Size(0.22f, 0.42f).Stretch(0.28f, 1.4f)
            .Fade(0.25f, 0.7f, 0.5f).External().Ps;
        // Air that thins in a hurry chills, and what damp it held turns to fog everywhere at once.
        var flashFog = new Fx(root, "FlashFog", o + new Vector3(0f, 1.3f, 0.3f), Quaternion.identity, Smoke("VFX_FlashFog", m =>
            {
                m.SetColor("_Color", new Color(0.88f, 0.92f, 0.95f));
                m.SetColor("_EdgeColor", new Color(0.7f, 0.76f, 0.82f));
                m.SetFloat("_Density", 0.9f);
                m.SetFloat("_ErosionMix", 0.6f);
                m.SetFloat("_FlowSpeed", 0.35f);
                m.SetFloat("_FlowStrength", 0.5f);
            }), 160)
            .Box(new Vector3(5.6f, 2.2f, 5.6f)).Life(1f, 1.9f).Speed(0f, 0.2f).Size(0.9f, 1.8f).Spin(30f)
            .Fade(0.2f, 0.4f, 0.7f).Turbulence(0.3f, 0.5f).External().Ps;
        var fan = PropBounds(chamber, "FanWall");
        var fanAt = fan.HasValue ? new Vector3(fan.Value.max.x, 1.6f + o.y, fan.Value.center.z) : o + new Vector3(-3.3f, 1.6f, 1.6f);
        var ventField = ForceField(root, "VentField", fanAt, 7f);

        Set(rig, "cryoFog", cryoFog);
        Set(rig, "cryoJet", cryoJet);
        Set(rig, "cryoHiss", cryoHiss);
        Set(rig, "steam", steam);
        SetArray(rig, "heatHaze", heatHaze);
        Set(rig, "flame", flame);
        Set(rig, "embers", embers);
        Set(rig, "flameCard", flameCard);
        Set(rig, "fireJet", fireJet);
        Set(rig, "grateFire", grateFire);
        Set(rig, "fireLight", fireLight);
        Set(rig, "vacuumDust", vacuumDust);
        Set(rig, "vacuumMist", vacuumMist);
        Set(rig, "flashFog", flashFog);
        Set(rig, "pumpField", pumpField);
        Set(rig, "ventField", ventField);
    }

    public static void Phonetic(Transform chamber, Camera feed, PhoneticExperiment experiment)
    {
        var rig = Begin<PhoneticChamberVfx>(chamber, feed, experiment, new Vector3(6f, 3.4f, 6f), "VFX_Shell_049");
        var root = rig.transform;
        var o = chamber.position;
        var centre = o + new Vector3(0f, 1.4f, 0.3f);

        // Speaker mouths: the front of each horn and the cabinet, facing into the room.
        var mouths = new List<Transform>();
        foreach (var name in new[] { "HornSpeaker", "SpeakerCabinet" })
            foreach (var part in chamber.Cast<Transform>().Where(t => t.name == name))
            {
                var b = Bounds(part.gameObject);
                var inward = new Vector3(centre.x - b.center.x, 0f, centre.z - b.center.z);
                inward = Mathf.Abs(inward.x) > Mathf.Abs(inward.z) ? new Vector3(Mathf.Sign(inward.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(inward.z));
                var mouth = new GameObject("SpeakerMouth_" + mouths.Count).transform;
                mouth.SetParent(root, false);
                float height = name == "SpeakerCabinet" ? b.min.y + b.size.y * 0.65f : b.center.y;
                mouth.position = new Vector3(b.center.x, height, b.center.z) + Vector3.Scale(inward, b.extents);
                mouth.rotation = Quaternion.LookRotation((centre - mouth.position).normalized);
                mouths.Add(mouth);
            }

        // A syllable leaving a speaker, and an answer leaving the subject.
        var soundRings = new Fx(root, "SoundRings", centre, Quaternion.identity, Wavefront("VFX_SoundRing", 0.1f, 1.3f, 2f, 5f, 0.55f), 40)
            .Sphere(WaveSphere()).Life(1.2f, 1.2f).Size(5.6f, 5.6f).Grow(0.02f, 1f).Fade(0.03f, 0.25f, 0.9f).Ps;
        var grilleDust = new Fx(root, "GrilleDust", centre, Quaternion.identity, Smoke("VFX_Dust_Puff", m =>
            {
                m.SetColor("_Color", new Color(0.72f, 0.7f, 0.64f));
                m.SetColor("_EdgeColor", new Color(0.6f, 0.58f, 0.54f));
                m.SetFloat("_Density", 1.2f);
            }), 60)
            .Life(0.8f, 1.4f).Size(0.12f, 0.25f).Grow(0.5f, 2.2f).Gravity(0.05f).Drag(2f)
            .Fade(0.05f, 0.3f, 0.5f).External().Ps;

        // The exam lamp's shaft of light and the dust drifting through it.
        var lampLight = Light(chamber, "Light_ExamLamp");
        Renderer beam = null;
        ParticleSystem motes = null;
        if (lampLight != null)
        {
            float length = Mathf.Min(lampLight.range, (lampLight.transform.position.y - o.y) / Mathf.Max(0.3f, Vector3.Dot(lampLight.transform.forward, Vector3.down)));
            float radius = Mathf.Tan(lampLight.spotAngle * 0.5f * Mathf.Deg2Rad) * length * 0.8f;
            beam = Beam(root, "LampBeam", lampLight.transform.position, lampLight.transform.rotation, radius, length, BeamMaterial("VFX_LampBeam", m =>
            {
                m.SetColor("_Color", new Color(1f, 0.94f, 0.8f) * 0.5f);
                m.SetColor("_HitColor", new Color(0.3f, 0.28f, 0.22f));
                m.SetFloat("_EdgePower", 1.2f);
                m.SetFloat("_NoiseAmount", 0.5f);
                m.SetVector("_NoiseA", new Vector4(2f, 1f, 0.01f, -0.05f));
                m.SetVector("_NoiseB", new Vector4(4f, 2.5f, -0.02f, -0.08f));
                m.SetFloat("_LengthFalloff", 1.1f);
                m.SetFloat("_SoftDistance", 0.4f);
                m.SetFloat("_HitWidth", 0.06f);
                m.SetFloat("_Wobble", 0f);
                m.SetFloat("_Rays", 0.55f);
                m.SetFloat("_Specks", 0.6f);
            }));
            motes = new Fx(root, "LampMotes", lampLight.transform.position, lampLight.transform.rotation, DustMaterial(), 200)
                .ConeVolume(lampLight.spotAngle * 0.4f, 0.05f, length * 0.9f).Life(6f, 10f).Speed(0.01f, 0.04f)
                .Size(0.012f, 0.022f).Rate(14f).Turbulence(0.04f, 0.4f, 0.1f).Fade(0.2f, 0.8f, 0.9f)
                .MinSize(0.004f).External().Prewarm().Ps;
        }

        // SCP-049: miasma at its feet, its answers, the dust it draws or drives off.
        var subject = Find(chamber, "SCP-049");
        var subjectAt = subject != null ? subject.position : o;
        var miasma = new Fx(root, "Miasma", subjectAt, Up, Smoke("VFX_Miasma", m =>
            {
                m.SetColor("_Color", new Color(0.075f, 0.068f, 0.045f));
                m.SetColor("_EdgeColor", new Color(0.12f, 0.115f, 0.06f));
                m.SetFloat("_Limit", 0.9f);
                m.SetColor("_ShadowColor", new Color(0.5f, 0.45f, 0.4f));
                m.SetFloat("_Density", 1.7f);
                m.SetFloat("_ErosionMix", 0.5f);
                m.SetFloat("_ErosionSoft", 0.5f);
                // It pools around 049's ankles: thin the floor contact only a little.
                m.SetFloat("_SoftDistance", 0.15f);
                m.SetFloat("_DepthGradient", 0.2f);
            }), 200)
            .Box(new Vector3(0.9f, 0.9f, 0.1f)).Life(3f, 5f).Speed(0.05f, 0.15f).Size(0.5f, 1f).Spin(15f)
            .Grow(0.6f, 2.3f).Gravity(-0.01f).Turbulence(0.2f, 0.4f).Fade(0.2f, 0.75f, 0.5f).External().Ps;
        var answerRing = new Fx(root, "AnswerRing", subjectAt + Vector3.up, Quaternion.identity, Wavefront("VFX_AnswerRing", 0.15f, 1.8f, 1.6f, 4f, 0.9f), 10)
            .Sphere(WaveSphere()).Life(1.4f, 1.4f).Size(6f, 6f).Grow(0.05f, 1f).Fade(0.03f, 0.25f, 1f).Ps;
        var resonance = new Fx(root, "Resonance", subjectAt + Vector3.up, Quaternion.identity, Glow("VFX_Resonance", m =>
            {
                m.SetColor("_Color", new Color(3f, 2.3f, 1f));
                m.SetColor("_CoolColor", new Color(1f, 0.55f, 0.15f));
                m.SetFloat("_CoreSize", 0.4f);
                m.SetFloat("_HaloStrength", 0.7f);
                m.SetFloat("_Flicker", 0.3f);
                m.SetFloat("_ErodeOverLife", 0.4f);
            }), 120)
            .Sphere(0.9f, true).Life(1.5f, 2.5f).Speed(0f, 0.1f).Size(0.03f, 0.055f).Stretch(0.05f)
            .Fade(0.1f, 0.7f, 1f).MinSize(0.004f).External().Ps;
        var subjectField = ForceField(root, "SubjectField", subjectAt + Vector3.up, 2.6f);

        SetArray(rig, "speakers", mouths.ToArray());
        Set(rig, "soundRings", soundRings);
        Set(rig, "grilleDust", grilleDust);
        Set(rig, "examLamp", lampLight);
        Set(rig, "lampBeam", beam);
        Set(rig, "motes", motes);
        Set(rig, "miasma", miasma);
        Set(rig, "answerRing", answerRing);
        Set(rig, "resonance", resonance);
        Set(rig, "subjectField", subjectField);
    }

    public static void Radiological(Transform chamber, Camera feed, RadiologicalExperiment experiment)
    {
        var rig = Begin<RadiologicalChamberVfx>(chamber, feed, experiment, new Vector3(6f, 3.4f, 6f), "VFX_Shell_650");
        var root = rig.transform;
        var o = chamber.position;
        var aim = o + new Vector3(0f, 1.1f, 0.5f);

        // One beam per emitter, starting where its light or its head is.
        Vector3 Head(string prop, Vector3 fallback)
        {
            var b = PropBounds(chamber, prop);
            if (!b.HasValue) return fallback;
            var at = new Vector3(b.Value.center.x, Mathf.Lerp(b.Value.center.y, b.Value.max.y, 0.6f), b.Value.center.z);
            var flat = new Vector3(aim.x - at.x, 0f, aim.z - at.z).normalized;
            return at + flat * Mathf.Min(b.Value.extents.x, b.Value.extents.z);
        }
        var uvLight = Light(chamber, "Light_Uv");
        var irLight = Light(chamber, "Light_Ir");
        var origins = new[]
        {
            uvLight != null ? uvLight.transform.position : Head("UvFlood", o + new Vector3(-1.6f, 1.5f, -0.15f)),
            Head("Irradiator", o + new Vector3(-1.1f, 1.4f, 1.6f)),
            irLight != null ? irLight.transform.position : Head("IrPanel", o + new Vector3(1.3f, 1.2f, 1.55f)),
            Head("Laser", o + new Vector3(-1f, 1.2f, -1.5f)),
        };
        var radii = new[] { 0.9f, 0.35f, 0.8f, 0.05f };
        var beamMat = BeamMaterial("VFX_RadBeam", m =>
        {
            m.SetFloat("_LengthFalloff", 0.6f);
            m.SetFloat("_SourceFade", 0.04f);
            m.SetFloat("_SoftDistance", 0.2f);
            m.SetFloat("_HitWidth", 0.1f);
            m.SetFloat("_Wobble", 0.01f);
            m.SetVector("_NoiseA", new Vector4(3f, 1.5f, 0f, -0.8f));
            m.SetVector("_NoiseB", new Vector4(6f, 3f, 0.05f, -1.4f));
            m.SetFloat("_Rays", 0.7f);
            m.SetFloat("_Specks", 1.4f);
        });
        var names = new[] { "Beam_UV", "Beam_Irradiator", "Beam_IR", "Beam_Laser" };
        var beams = origins.Select((at, i) => Beam(root, names[i], at, Quaternion.LookRotation(aim - at), radii[i], Vector3.Distance(at, aim), beamMat)).ToArray();

        var hazeMat = HeatHazeMaterial();
        var heatHaze = new Fx(root, "BeamHeatHaze", aim, Quaternion.identity, hazeMat, 60)
            .Box(new Vector3(0.35f, 0.35f, 2f)).Life(1f, 1.6f).Speed(0.05f, 0.15f).Size(0.45f, 0.7f).Grow(0.8f, 1.5f)
            .Fade(0.2f, 0.6f, 1f).Turbulence(0.15f, 0.8f).Ps;
        var ionTracks = new Fx(root, "IonTracks", aim, Quaternion.identity, Glow("VFX_IonTrack", m =>
            {
                m.SetColor("_Color", new Color(1.3f, 1.6f, 1.7f));
                m.SetColor("_CoolColor", new Color(0.3f, 0.5f, 0.6f));
                m.SetFloat("_CoreSize", 0.6f);
                m.SetFloat("_HaloStrength", 0.25f);
                m.SetFloat("_Flicker", 0.1f);
                m.SetFloat("_ErodeOverLife", 0.9f);
            }), 300)
            .Sphere(1.3f, false).Life(0.25f, 0.5f).Speed(2f, 4f).Size(0.02f, 0.035f).Stretch(0.12f)
            .Fade(0f, 0.3f, 1f).MinSize(0.004f).Ps;
        var moteMat = Glow("VFX_AbsorbMote", m =>
        {
            m.SetColor("_Color", new Color(2.2f, 2.2f, 2.2f));
            m.SetColor("_CoolColor", new Color(0.6f, 0.6f, 0.6f));
            m.SetFloat("_CoreSize", 0.45f);
            m.SetFloat("_HaloStrength", 0.6f);
            m.SetFloat("_Flicker", 0.2f);
            m.SetFloat("_ErodeOverLife", 0.2f);
        });
        var chargeMotes = new Fx(root, "ChargeMotes", origins[0], Quaternion.identity, moteMat, 80)
            .Sphere(0.7f, true).Life(RadiologicalExperiment.BurstWindup, RadiologicalExperiment.BurstWindup)
            .Speed(0f, 0f).Radial(-1.9f).Size(0.03f, 0.05f).Stretch(0.08f).Fade(0.1f, 0.85f, 1f).MinSize(0.004f).Ps;
        var absorbMotes = new Fx(root, "AbsorbMotes", aim, Quaternion.identity, moteMat, 200)
            .Sphere(1.6f, true).Life(0.65f, 0.8f).Speed(0f, 0f).Radial(-2.2f).Size(0.025f, 0.045f).Stretch(0.08f)
            .Fade(0.15f, 0.8f, 1f).MinSize(0.004f).Ps;
        var shockwave = new Fx(root, "Shockwave", aim, Quaternion.identity, ShockwaveMaterial(), 10)
            .Sphere(WaveSphere()).Life(1.2f, 1.2f).Size(9f, 9f).Grow(0.03f, 1f, 3f).Fade(0.02f, 0.25f, 1f).Ps;
        var ionHaze = new Fx(root, "IonHaze", o + new Vector3(0f, 1.2f, 0.3f), Quaternion.identity, Smoke("VFX_IonHaze", m =>
            {
                m.SetColor("_Color", new Color(0.3f, 0.6f, 0.45f));
                m.SetColor("_EdgeColor", new Color(0.2f, 0.4f, 0.35f));
                m.SetColor("_Emission", new Color(0.05f, 0.12f, 0.08f));
                m.SetFloat("_Additive", 1f);
                m.SetFloat("_LightInfluence", 0.6f);
                m.SetFloat("_Density", 0.8f);
                m.SetFloat("_ErosionMix", 0.5f);
            }), 150)
            .Box(new Vector3(4f, 2f, 4f)).Life(4f, 6f).Speed(0f, 0.05f).Size(1.2f, 2.2f).Spin(8f)
            .Fade(0.3f, 0.6f, 0.35f).Turbulence(0.1f, 0.2f).External().Ps;
        var afterimage = new Fx(root, "Afterimage", aim, Quaternion.identity, Smoke("VFX_Afterimage", m =>
            {
                m.SetColor("_Color", new Color(0.1f, 0.1f, 0.11f));
                m.SetColor("_EdgeColor", new Color(0.2f, 0.2f, 0.21f));
                m.SetFloat("_Density", 1.8f);
                m.SetFloat("_ErosionMix", 0.9f);
                m.SetFloat("_LightInfluence", 0.6f);
            }), 80)
            .Life(1.6f, 2.6f).Size(0.4f, 0.8f).Grow(0.6f, 2.3f).Gravity(-0.02f).Spin(30f)
            .Turbulence(0.3f, 0.6f).Fade(0f, 0.3f, 0.7f).External().Ps;

        SetArray(rig, "beams", beams);
        SetFloats(rig, "beamRadius", radii);
        Set(rig, "heatHaze", heatHaze);
        Set(rig, "ionTracks", ionTracks);
        Set(rig, "chargeMotes", chargeMotes);
        Set(rig, "absorbMotes", absorbMotes);
        Set(rig, "shockwave", shockwave);
        Set(rig, "ionHaze", ionHaze);
        Set(rig, "afterimage", afterimage);
    }

    public static void Chemical(Transform chamber, Camera feed, ChemicalExperiment experiment)
    {
        var rig = Begin<ChemicalChamberVfx>(chamber, feed, experiment, new Vector3(6f, 3.4f, 6f), "VFX_Shell_106");
        var root = rig.transform;
        var o = chamber.position;
        var floor = FloorPlane(root, o.y);
        var centre = o + new Vector3(0f, 0f, 0.5f);

        var jetMat = Smoke("VFX_ChemJet", m =>
        {
            m.SetColor("_Color", Color.white);
            m.SetColor("_EdgeColor", new Color(0.85f, 0.85f, 0.85f));
            m.SetFloat("_Density", 1.3f);
            m.SetFloat("_Distort", 0.2f);
            m.SetFloat("_ErosionMix", 0.6f);
            m.SetFloat("_ErosionSoft", 0.5f);
            m.SetFloat("_FlowSpeed", 0.5f);
            m.SetFloat("_Limit", 0.95f);
        });

        // GAS: the wall inlets.
        var inlets = chamber.Cast<Transform>().Where(t => t.name == "GasInlet").Select((t, i) =>
        {
            var b = Bounds(t.gameObject);
            var at = new Vector3(b.max.x, b.center.y, b.center.z);
            var aimAt = new Vector3(centre.x, at.y - 0.2f, at.z);
            return new Fx(root, "InletJet_" + i, at, Quaternion.LookRotation(aimAt - at), jetMat, 200)
                .Cone(9f, 0.04f).Life(0.9f, 1.4f).Speed(3f, 4.5f).Size(0.12f, 0.25f).Spin(40f)
                .Grow(0.6f, 4.2f, 3f).Drag(0.7f).Turbulence(0.3f, 0.8f).Fade(0.05f, 0.35f, 0.55f).External().Ps;
        }).ToArray();

        // NEBULIZER: the ceiling nozzle ring, spraying down from its rim.
        var ring = PropBounds(chamber, "NozzleRing");
        var ringAt = ring.HasValue ? new Vector3(ring.Value.center.x, ring.Value.min.y, ring.Value.center.z) : centre + Vector3.up * 3f;
        float ringRadius = ring.HasValue ? Mathf.Max(0.15f, Mathf.Min(ring.Value.extents.x, ring.Value.extents.z) * 0.85f) : 0.5f;
        var down = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        var nozzleSpray = new Fx(root, "NozzleSpray", ringAt, down, jetMat, 250)
            .ConeRim(12f, ringRadius).Life(0.8f, 1.4f).Speed(1.5f, 2.5f).Size(0.15f, 0.3f).Spin(30f)
            .Grow(0.6f, 3.6f).Drag(0.9f).Fade(0.08f, 0.35f, 0.42f).External().Ps;
        var droplets = new Fx(root, "Droplets", ringAt, down, Smoke("VFX_Droplet", m =>
            {
                m.SetColor("_Color", Color.white);
                m.SetFloat("_Density", 3f);
                m.SetFloat("_EdgePower", 2.5f);
                m.SetFloat("_ErosionMix", 0f);
                m.SetFloat("_LightInfluence", 1.2f);
                m.SetFloat("_SoftDistance", 0.05f);
                m.SetFloat("_DepthGradient", 0f);
            }), 400)
            .ConeRim(8f, ringRadius).Life(0.8f, 1.2f).Speed(1f, 2f).Gravity(1f).Size(0.02f, 0.035f)
            .Stretch(0.05f).Collide(floor, 0f, 1f).MinSize(0.004f).Ps;

        // FOG: the fog machine, pouring towards the middle.
        var machine = PropBounds(chamber, "FogMachine");
        var fogFrom = machine.HasValue ? machine.Value.center : o + new Vector3(-2.45f, 0.3f, 0.9f);
        if (machine.HasValue)
        {
            var toCentre = new Vector3(centre.x - fogFrom.x, 0f, centre.z - fogFrom.z).normalized;
            fogFrom = new Vector3(fogFrom.x, machine.Value.min.y + Mathf.Min(0.35f, machine.Value.size.y * 0.6f), fogFrom.z) + toCentre * Mathf.Min(machine.Value.extents.x, machine.Value.extents.z);
        }
        var fogAim = new Vector3(centre.x, o.y + 0.25f, centre.z);
        var fogMachine = new Fx(root, "FogMachine", fogFrom, Quaternion.LookRotation(fogAim - fogFrom), Smoke("VFX_ChemFog", m =>
            {
                m.SetColor("_Color", Color.white);
                m.SetColor("_EdgeColor", new Color(0.8f, 0.8f, 0.8f));
                m.SetFloat("_Density", 1.8f);
                m.SetFloat("_ErosionMix", 0.45f);
                m.SetFloat("_ErosionSoft", 0.5f);
                m.SetFloat("_DepthRange", 1.2f);
                m.SetFloat("_DepthGradient", 0.7f);
                m.SetFloat("_FlowSpeed", 0.12f);
            }), 300)
            .Cone(20f, 0.1f).Life(4f, 6f).Speed(0.8f, 1.4f).Size(0.4f, 0.7f).Spin(15f).Grow(0.6f, 3.6f)
            .Drag(0.6f).Gravity(0.03f).Turbulence(0.15f, 0.3f).Collide(floor, 0f, 0f)
            .Fade(0.1f, 0.5f, 0.6f).External().Ps;
        var hiss = new Fx(root, "Hiss", centre, Quaternion.identity, jetMat, 40)
            .Life(0.25f, 0.45f).Size(0.06f, 0.14f).Grow(0.5f, 2.2f).Drag(2.5f).Fade(0.05f, 0.3f, 0.7f).Ps;

        // The chamber's air.
        var gasMat = Smoke("VFX_ChemGas", m =>
        {
            m.SetColor("_Color", Color.white);
            m.SetColor("_EdgeColor", new Color(0.85f, 0.85f, 0.85f));
            m.SetColor("_ShadowColor", new Color(0.5f, 0.5f, 0.46f));
            // Ambient volume: fade more than erode, or the cloud tears into scraps.
            m.SetFloat("_Density", 1.6f);
            m.SetFloat("_ErosionMix", 0.25f);
            m.SetFloat("_ErosionSoft", 0.6f);
            m.SetFloat("_DepthRange", 2f);
            m.SetFloat("_DepthGradient", 0.65f);
            m.SetFloat("_LightInfluence", 1.1f);
            m.SetFloat("_FlowSpeed", 0.1f);
            m.SetFloat("_Limit", 0.9f);
        });
        var gasCloud = new Fx(root, "GasCloud", centre + Vector3.up * 1.3f, Quaternion.identity, gasMat, 500)
            .Box(new Vector3(4.6f, 2.4f, 4.6f)).Life(6f, 10f).Speed(0.02f, 0.1f).Size(1.4f, 2.6f).Spin(10f)
            .Fade(0.3f, 0.6f, 0.34f).Turbulence(0.1f, 0.2f).External().Ps;
        var floorFog = new Fx(root, "FloorFog", o + new Vector3(0f, 0.22f, 0.4f), Quaternion.identity, gasMat, 300)
            .Box(new Vector3(5f, 0.25f, 5f)).Life(7f, 10f).Speed(0.02f, 0.08f).Size(1.3f, 2.4f).Spin(8f)
            .Gravity(0.01f).Collide(floor, 0f, 0f).Fade(0.3f, 0.6f, 0.5f).External().Ps;
        var hoodBounds = PropBounds(chamber, "ExtractionHood");
        var hoodAt = hoodBounds.HasValue ? new Vector3(hoodBounds.Value.center.x, hoodBounds.Value.min.y, hoodBounds.Value.center.z) : o + new Vector3(1.5f, 2.8f, 1.9f);
        var hoodField = ForceField(root, "HoodField", hoodAt, 5.5f);
        var purgeThump = new Fx(root, "PurgeThump", centre + Vector3.up * 1.2f, Quaternion.identity, ShockwaveMaterial(), 6)
            .Sphere(WaveSphere()).Life(1f, 1f).Size(9f, 9f).Grow(0.05f, 1f, 3f).Fade(0.02f, 0.25f, 1f).Ps;

        // SCP-106: fumes off it, ooze where it goes through the floor, the tar drip.
        var subject = Find(chamber, "Scp106");
        var subjectAt = subject != null ? subject.position : centre;
        var fumes = new Fx(root, "Fumes", subjectAt + Vector3.up, Up, Smoke("VFX_Fumes", m =>
            {
                m.SetColor("_Color", new Color(0.62f, 0.62f, 0.56f));
                m.SetColor("_EdgeColor", new Color(0.5f, 0.5f, 0.45f));
                m.SetFloat("_Density", 1.2f);
                m.SetFloat("_ErosionMix", 0.85f);
                m.SetFloat("_FlowSpeed", 0.3f);
            }), 200)
            .Sphere(0.45f, false).Life(1.5f, 2.5f).Speed(0.2f, 0.5f).Size(0.15f, 0.35f).Spin(30f)
            .Grow(0.5f, 3f).Gravity(-0.05f).Turbulence(0.3f, 0.8f).Fade(0.1f, 0.5f, 0.6f).External().Ps;
        var tarMat = Smoke("VFX_Tar", m =>
        {
            m.SetColor("_Color", new Color(0.035f, 0.03f, 0.025f));
            m.SetColor("_EdgeColor", new Color(0.05f, 0.04f, 0.03f));
            m.SetColor("_ShadowColor", Color.white);
            m.SetFloat("_Density", 3f);
            m.SetFloat("_EdgeBend", 0.5f);
            m.SetFloat("_ErosionMix", 0.5f);
            m.SetFloat("_LightInfluence", 0.6f);
            m.SetFloat("_FlowStrength", 0.5f);
            m.SetFloat("_FlowSpeed", 0.04f);
            m.SetFloat("_SoftDistance", 0.01f);
            m.SetFloat("_DepthGradient", 0f);
        });
        var ooze = new Fx(root, "Ooze", subjectAt, Quaternion.identity, tarMat, 60)
            .Horizontal().Life(6f, 9f).Size(0.5f, 0.9f).Grow(0.4f, 2.2f, 4f).Spin(5f).Fade(0.05f, 0.75f, 0.95f).Ps;
        var pipe = PropBounds(chamber, "DripPipe");
        if (pipe.HasValue)
        {
            var dripAt = new Vector3(pipe.Value.center.x, pipe.Value.min.y, pipe.Value.center.z - pipe.Value.extents.z * 0.5f);
            var drips = new Fx(root, "TarDrips", dripAt, Quaternion.identity, tarMat, 20)
                .Point().Rate(0.7f).Life(1.5f, 1.5f).Speed(0f, 0f).Gravity(1f).Size(0.03f, 0.045f).Stretch(0.04f, 1.5f)
                .Collide(floor, 0f, 1f).MinSize(0.004f).Ps;
            var splash = new Fx(drips.transform, "Splash", dripAt, Up, tarMat, 40)
                .Cone(60f, 0.01f).Life(0.25f, 0.4f).Speed(0.3f, 0.8f).Gravity(1f).Size(0.012f, 0.02f).MinSize(0.003f).Ps;
            var splashBursts = splash.emission;
            splashBursts.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 4) });
            var sub = drips.subEmitters;
            sub.enabled = true;
            sub.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
        }

        SetArray(rig, "inletJets", inlets);
        Set(rig, "nozzleSpray", nozzleSpray);
        Set(rig, "droplets", droplets);
        Set(rig, "fogMachine", fogMachine);
        Set(rig, "hiss", hiss);
        Set(rig, "gasCloud", gasCloud);
        Set(rig, "floorFog", floorFog);
        Set(rig, "hoodField", hoodField);
        Set(rig, "purgeThump", purgeThump);
        SetVector(rig, "chamberCentre", centre);
        Set(rig, "fumes", fumes);
        Set(rig, "ooze", ooze);
        SetFloat(rig, "floorY", o.y);
    }

    // ---------------------------------------------------------------- shared rig parts

    static readonly Quaternion Up = Quaternion.LookRotation(Vector3.up, Vector3.forward);

    /// <summary>The rig's root, its driver, and what every chamber has: dust in the air, sparks for a breach, the subject's shell.</summary>
    static T Begin<T>(Transform chamber, Camera feed, ExperimentController experiment, Vector3 size, string shell) where T : ChamberVfx
    {
        var textures = VfxTextureBuilder.Generate();
        noiseTex = textures.noise;
        flowTex = textures.flow;
        decayTex = textures.decay;
        crystalTex = textures.crystal;
        if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "VFX");
        var old = chamber.Find("ChamberVfx");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var go = new GameObject("ChamberVfx");
        go.transform.SetParent(chamber, false);
        go.transform.position = chamber.position;
        var rig = go.AddComponent<T>();
        Set(rig, "experiment", experiment);
        var o = chamber.position;

        var dust = new Fx(go.transform, "Dust", o + new Vector3(0f, size.y * 0.45f, 0f), Quaternion.identity, DustMaterial(), 150)
            .Box(new Vector3(size.x * 0.9f, size.y * 0.8f, size.z * 0.9f)).Rate(8f).Life(10f, 16f).Speed(0f, 0.03f)
            .Size(0.015f, 0.03f).Turbulence(0.05f, 0.2f, 0.05f).Fade(0.2f, 0.8f, 0.5f).MinSize(0.003f).External().Prewarm().Ps;
        Set(rig, "dust", dust);

        var box = new[] { "JunctionBox", "FireAlarm", "Siren", "GasManifold", "Beacon", "RadBeacon" }
            .Select(n => PropBounds(chamber, n)).FirstOrDefault(b => b.HasValue);
        if (box.HasValue)
        {
            var at = box.Value.center;
            var outward = new Vector3(o.x - at.x, 0.3f, o.z - at.z).normalized;
            var floor = FloorPlane(go.transform, o.y);
            var sparks = new Fx(go.transform, "BreachSparks", at, Quaternion.LookRotation(outward), Glow("VFX_Sparks", m =>
                {
                    m.SetColor("_Color", new Color(8f, 5f, 2.5f));
                    m.SetColor("_CoolColor", new Color(2f, 0.4f, 0.1f));
                    m.SetFloat("_CoreSize", 0.5f);
                    m.SetFloat("_HaloStrength", 0.4f);
                    m.SetFloat("_Flicker", 0.3f);
                    m.SetFloat("_ErodeOverLife", 0.4f);
                }), 200)
                .Cone(35f, 0.05f).Life(0.5f, 1.2f).Speed(2f, 4.5f).Size(0.02f, 0.035f).Gravity(1f).Stretch(0.05f)
                .Collide(floor, 0.35f, 0.2f).Fade(0f, 0.7f, 1f).MinSize(0.004f).Ps;
            Set(rig, "breachSparks", sparks);
        }

        if (shell != null) Set(rig, "shellMaterial", ShellMaterial(shell));

        var surfaces = go.AddComponent<ChamberSurfaces>();
        surfaces.Configure(
            FeedQuad(feed, "ChamberSurface", Mat("VFX_ChamberSurface", "SCP/VFX/ChamberSurface", m => m.SetFloat("_Reach", Mathf.Max(size.x, size.z)))),
            FeedQuad(feed, "FeedLens", Mat("VFX_FeedLens", "SCP/VFX/Lens", null)));
        EditorUtility.SetDirty(surfaces);
        Set(rig, "surfaces", surfaces);
        return rig;
    }

    /// <summary>A quad right in front of the feed camera; its shader spreads it over the whole picture.</summary>
    static Renderer FeedQuad(Camera feed, string name, Material material)
    {
        var old = feed.transform.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(feed.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(feed.nearClipPlane * 2f, 0.06f));
        go.transform.localScale = Vector3.one * 0.05f;
        go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var r = Bare(go.AddComponent<MeshRenderer>(), material);
        r.enabled = false;
        return r;
    }

    static Renderer Bare(Renderer r, Material material)
    {
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return r;
    }

    /// <summary>A flame standing on something: the Fire shader's card, turned to the camera by it.</summary>
    static Renderer FlameCard(Transform root, string name, Vector3 at, float width, float height, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = at;
        go.transform.localScale = new Vector3(width, height, width);
        go.AddComponent<MeshFilter>().sharedMesh = FlameMesh();
        var r = Bare(go.AddComponent<MeshRenderer>(), material);
        r.enabled = false;
        return r;
    }

    /// <summary>A strip from the foot (v 0) to the tip (v 1), with rows enough for it to sway.</summary>
    static Mesh FlameMesh()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(FlamePath);
        if (mesh != null) return mesh;
        const int rows = 14;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i <= rows; i++)
            for (int k = 0; k < 2; k++)
            {
                vertices.Add(new Vector3(k - 0.5f, i / (float)rows, 0f));
                uvs.Add(new Vector2(k, i / (float)rows));
                if (i < rows && k == 0) triangles.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            }
        mesh = new Mesh { name = "VFX_FlameCard" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 1.3f, 1.6f));
        AssetDatabase.CreateAsset(mesh, FlamePath);
        return mesh;
    }

    /// <summary>A sphere 1 across, round enough that a front filling the room shows no corners.</summary>
    static Mesh WaveSphere()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(SpherePath);
        if (mesh != null) return mesh;
        const int around = 48, down = 24;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i <= down; i++)
            for (int k = 0; k <= around; k++)
            {
                float a = k / (float)around * Mathf.PI * 2f, b = i / (float)down * Mathf.PI;
                var n = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                vertices.Add(n * 0.5f);
                normals.Add(n);
                uvs.Add(new Vector2(k / (float)around, i / (float)down));
                if (i == down || k == around) continue;
                int at = i * (around + 1) + k, below = at + around + 1;
                triangles.AddRange(new[] { at, at + 1, below, at + 1, below + 1, below });
            }
        mesh = new Mesh { name = "VFX_WaveSphere" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, SpherePath);
        return mesh;
    }

    static Transform FloorPlane(Transform root, float y)
    {
        var existing = root.Find("VfxFloor");
        if (existing != null) return existing;
        var t = new GameObject("VfxFloor").transform;
        t.SetParent(root, false);
        t.position = new Vector3(root.position.x, y, root.position.z);
        t.rotation = Quaternion.identity;
        return t;
    }

    /// <summary>A collision plane facing down: hot air and steam spread along the ceiling.</summary>
    static Transform CeilingPlane(Transform root, float y)
    {
        var t = new GameObject("VfxCeiling").transform;
        t.SetParent(root, false);
        t.position = new Vector3(root.position.x, y, root.position.z);
        t.rotation = Quaternion.Euler(180f, 0f, 0f);
        return t;
    }

    static ParticleSystemForceField ForceField(Transform root, string name, Vector3 position, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = position;
        var field = go.AddComponent<ParticleSystemForceField>();
        field.shape = ParticleSystemForceFieldShape.Sphere;
        field.startRange = 0f;
        field.endRange = range;
        field.gravity = 0f;
        field.gravityFocus = 0f;
        field.rotationSpeed = 0f;
        field.rotationAttraction = 0.5f;
        field.drag = 0f;
        field.multiplyDragByParticleSize = false;
        return field;
    }

    static Renderer Beam(Transform root, string name, Vector3 origin, Quaternion rotation, float radius, float length, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(origin, rotation);
        go.transform.localScale = new Vector3(radius, radius, length);
        go.AddComponent<MeshFilter>().sharedMesh = ConeMesh();
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return r;
    }

    /// <summary>
    /// An open cone along +Z from a small apex ring at 0 to radius 1 at 1, with u around and v
    /// along it, and enough rings for the beam shader's vertex displacement to bend smoothly.
    /// </summary>
    static Mesh ConeMesh()
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ConePath);
        if (mesh != null) return mesh;
        const int segments = 24, rings = 12;
        const float apex = 0.06f;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings;
            float radius = Mathf.Lerp(apex, 1f, v);
            for (int s = 0; s <= segments; s++)
            {
                float u = s / (float)segments, a = u * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                vertices.Add(dir * radius + Vector3.forward * v);
                normals.Add((dir - Vector3.forward * (1f - apex)).normalized);
                uvs.Add(new Vector2(u, v));
            }
        }
        int row = segments + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * row + s, b = a + 1, c = a + row, d = c + 1;
                triangles.AddRange(new[] { a, c, b, b, c, d });
            }
        mesh = new Mesh { name = "VFX_BeamCone" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, ConePath);
        return mesh;
    }

    // ---------------------------------------------------------------- materials

    static Material Mat(string name, string shader, System.Action<Material> setup)
    {
        var path = $"{MaterialDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var s = Shader.Find(shader);
        if (mat == null)
        {
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = s;
        if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
        if (mat.HasProperty("_FlowTex")) mat.SetTexture("_FlowTex", flowTex);
        if (mat.HasProperty("_DecayTex")) mat.SetTexture("_DecayTex", decayTex);
        if (mat.HasProperty("_CrystalTex")) mat.SetTexture("_CrystalTex", crystalTex);
        setup?.Invoke(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Smoke(string name, System.Action<Material> setup) => Mat(name, "SCP/VFX/Smoke", setup);
    static Material Glow(string name, System.Action<Material> setup) => Mat(name, "SCP/VFX/Glow", setup);
    static Material Fire(string name, System.Action<Material> setup) => Mat(name, "SCP/VFX/Fire", setup);

    /// <summary>A pressure front: how much it bends the room behind it, into how many colours, its crests, how thin its rim is.</summary>
    static Material Wavefront(string name, float strength, float dispersion, float crests, float rim, float glow) => Mat(name, "SCP/VFX/Wavefront", m =>
    {
        m.SetFloat("_Strength", strength);
        m.SetFloat("_Dispersion", dispersion);
        m.SetFloat("_Crests", crests);
        m.SetFloat("_Rim", rim);
        m.SetFloat("_Glow", glow);
    });

    static Material Distortion(string name, System.Action<Material> setup) => Mat(name, "SCP/VFX/Distortion", setup);
    static Material BeamMaterial(string name, System.Action<Material> setup) => Mat(name, "SCP/VFX/Beam", setup);

    static Material ShellMaterial(string name) => Mat(name, "SCP/VFX/Surface", m =>
    {
        m.SetFloat("_Amount", 0f);
        m.SetVector("_NoiseA", new Vector4(2.5f, 0f, 0f, 0f));
        m.SetVector("_NoiseB", new Vector4(5f, 0f, 0.02f, 0.05f));
    });

    static Material DustMaterial() => Glow("VFX_Dust", m =>
    {
        m.SetColor("_Color", new Color(0.55f, 0.55f, 0.5f));
        m.SetColor("_CoolColor", new Color(0.35f, 0.35f, 0.32f));
        m.SetFloat("_CoreSize", 0.5f);
        m.SetFloat("_HaloStrength", 0.3f);
        m.SetFloat("_Flicker", 0.25f);
        m.SetFloat("_ErodeOverLife", 0f);
    });

    static Material HeatHazeMaterial() => Distortion("VFX_HeatHaze", m =>
    {
        m.SetFloat("_Polar", 0f);
        m.SetFloat("_Strength", 0.035f);
        m.SetFloat("_Dispersion", 0.35f);
        m.SetVector("_NoiseA", new Vector4(1f, 1f, 0f, -0.4f));
        m.SetFloat("_FlowSpeed", 0.7f);
        m.SetColor("_Tint", new Color(0.06f, 0.02f, 0.005f));
    });

    static Material ShockwaveMaterial() => Wavefront("VFX_Shockwave", 0.2f, 2.2f, 1f, 4f, 1.1f);

    // ---------------------------------------------------------------- scene lookups

    static Transform Find(Transform root, string name) => root.Cast<Transform>().FirstOrDefault(t => t.name == name);

    static Light Light(Transform root, string name)
    {
        var t = root.Find(name);
        return t != null ? t.GetComponent<Light>() : null;
    }

    static Bounds? PropBounds(Transform root, string name)
    {
        var t = Find(root, name);
        return t != null ? Bounds(t.gameObject) : (Bounds?)null;
    }

    static Bounds Bounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    // ---------------------------------------------------------------- serialized fields

    static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string field, Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloats(Object target, string field, float[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).floatValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetFloat(Object target, string field, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetVector(Object target, string field, Vector3 value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).vector3Value = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- particle system setup

    /// <summary>A particle system under construction, one module per call.</summary>
    sealed class Fx
    {
        public readonly ParticleSystem Ps;

        public Fx(Transform parent, string name, Vector3 position, Quaternion rotation, Material material, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            Ps = go.AddComponent<ParticleSystem>();
            Ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = Ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = maxParticles;
            main.startSpeed = 0f;
            main.startColor = Color.white;
            // The feed camera draws a frame now and then; keep simulating between them.
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = Ps.emission;
            emission.rateOverTime = 0f;
            var shape = Ps.shape;
            shape.enabled = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.minParticleSize = 0f;
            r.maxParticleSize = 3f;
            r.SetActiveVertexStreams(Streams);
        }

        public Fx Rate(float perSecond) { var e = Ps.emission; e.rateOverTime = perSecond; return this; }
        public Fx Life(float min, float max) { var m = Ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(min, max); return this; }
        public Fx Speed(float min, float max) { var m = Ps.main; m.startSpeed = new ParticleSystem.MinMaxCurve(min, max); return this; }
        public Fx Size(float min, float max) { var m = Ps.main; m.startSize = new ParticleSystem.MinMaxCurve(min, max); return this; }
        /// <summary>Upright and this many times as tall as it is wide: tongues of flame.</summary>
        public Fx Tall(float min, float max, float ratio)
        {
            var m = Ps.main;
            m.startSize3D = true;
            m.startSizeX = m.startSizeZ = new ParticleSystem.MinMaxCurve(min, max);
            m.startSizeY = new ParticleSystem.MinMaxCurve(min * ratio, max * ratio);
            return this;
        }
        public Fx Gravity(float g) { var m = Ps.main; m.gravityModifier = g; return this; }
        public Fx Prewarm() { var m = Ps.main; m.prewarm = true; return this; }

        /// <summary>Random start rotation and a random spin of up to degreesPerSecond either way.</summary>
        public Fx Spin(float degreesPerSecond)
        {
            var m = Ps.main;
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var spin = Ps.rotationOverLifetime;
            spin.enabled = true;
            float rad = degreesPerSecond * Mathf.Deg2Rad;
            spin.z = new ParticleSystem.MinMaxCurve(-rad, rad);
            return this;
        }

        /// <summary>
        /// Alpha over life: rises to peak by fadeInEnd, holds, falls to zero from fadeOutStart. The
        /// shaders read this alpha as the erosion threshold, so the fade-out eats the shape away.
        /// </summary>
        public Fx Fade(float fadeInEnd, float fadeOutStart, float peak)
        {
            return Gradient(new[] { (0f, Color.white), (1f, Color.white) },
                new[] { (0f, 0f), (Mathf.Max(0.001f, fadeInEnd), peak), (Mathf.Max(fadeInEnd + 0.001f, fadeOutStart), peak), (1f, 0f) });
        }

        public Fx Gradient((float t, Color c)[] colors, (float t, float a)[] alphas)
        {
            var col = Ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(colors.Select(k => new GradientColorKey(k.c, k.t)).ToArray(), alphas.Select(k => new GradientAlphaKey(k.a, k.t)).ToArray());
            col.color = g;
            return this;
        }

        /// <summary>Size over life from one multiple of the start size to another, easing out (fast, then slow).</summary>
        public Fx Grow(float from, float to, float easeOut = 2f)
        {
            var sol = Ps.sizeOverLifetime;
            sol.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * easeOut), new Keyframe(1f, to, 0f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
            return this;
        }

        /// <summary>
        /// Air resistance proportional to speed squared (drag scaled by velocity), frame-rate
        /// independent: a jet leaves fast, slows within a metre or two and billows out.
        /// </summary>
        public Fx Drag(float coefficient)
        {
            var lv = Ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = 1000f;
            lv.dampen = 0f;
            lv.drag = coefficient;
            lv.multiplyDragByParticleVelocity = true;
            lv.multiplyDragByParticleSize = false;
            return this;
        }

        /// <summary>Curl-noise turbulence.</summary>
        public Fx Turbulence(float strength, float frequency, float scroll = 0.2f)
        {
            var n = Ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = frequency;
            n.scrollSpeed = scroll;
            n.damping = true;
            n.octaveCount = 2;
            n.quality = ParticleSystemNoiseQuality.Medium;
            return this;
        }

        public Fx Radial(float speed)
        {
            var v = Ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.Local;
            v.x = 0f; v.y = 0f; v.z = 0f;
            v.radial = speed;
            return this;
        }

        /// <summary>Pushed around by ParticleSystemForceFields (pumps, fans, hoods).</summary>
        public Fx External()
        {
            var ext = Ps.externalForces;
            ext.enabled = true;
            ext.multiplier = 1f;
            ext.influenceFilter = ParticleSystemGameObjectFilter.LayerMask;
            ext.influenceMask = ~0;
            return this;
        }

        public Fx Collide(Transform plane, float bounce, float lifetimeLoss)
        {
            var c = Ps.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.Planes;
            c.SetPlane(0, plane);
            c.bounce = bounce;
            c.dampen = bounce > 0f ? 0.3f : 1f;
            c.lifetimeLoss = lifetimeLoss;
            c.radiusScale = 0.2f;
            c.sendCollisionMessages = false;
            return this;
        }

        /// <summary>Stretched along velocity: fast particles read as streaks at the feed's 12 fps.</summary>
        public Fx Stretch(float velocityScale, float lengthScale = 1f)
        {
            var r = Ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
            return this;
        }

        /// <summary>Spheres instead of billboards; the size is how wide each one gets.</summary>
        public Fx Sphere(Mesh sphere)
        {
            var r = Ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = sphere;
            r.alignment = ParticleSystemRenderSpace.World;
            r.maxParticleSize = 100f;
            r.SetActiveVertexStreams(MeshStreams);
            return this;
        }

        public Fx Horizontal()
        {
            var r = Ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sortMode = ParticleSystemSortMode.OldestInFront;
            return this;
        }

        /// <summary>Smallest on-screen size as a fraction of the view, so motes never drop below a pixel.</summary>
        public Fx MinSize(float fraction) { Ps.GetComponent<ParticleSystemRenderer>().minParticleSize = fraction; return this; }

        public Fx Box(Vector3 scale) => Shape(s => { s.shapeType = ParticleSystemShapeType.Box; s.scale = scale; });
        public Fx Cone(float angle, float radius) => Shape(s => { s.shapeType = ParticleSystemShapeType.Cone; s.angle = angle; s.radius = radius; s.radiusThickness = 1f; });
        /// <summary>A cone emitting only from its rim: a ring of nozzles.</summary>
        public Fx ConeRim(float angle, float radius) => Shape(s => { s.shapeType = ParticleSystemShapeType.Cone; s.angle = angle; s.radius = radius; s.radiusThickness = 0f; });
        public Fx ConeVolume(float angle, float radius, float length) => Shape(s => { s.shapeType = ParticleSystemShapeType.ConeVolume; s.angle = angle; s.radius = radius; s.length = length; s.radiusThickness = 1f; });
        public Fx Sphere(float radius, bool shellOnly) => Shape(s => { s.shapeType = ParticleSystemShapeType.Sphere; s.radius = radius; s.radiusThickness = shellOnly ? 0f : 1f; });
        public Fx Point() => Shape(s => { s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.001f; s.radiusThickness = 1f; });

        Fx Shape(System.Action<ParticleSystem.ShapeModule> setup)
        {
            var s = Ps.shape;
            s.enabled = true;
            setup(s);
            return this;
        }
    }
}
