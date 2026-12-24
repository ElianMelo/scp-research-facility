using UnityEngine;

/// <summary>
/// SCP-939's thermal chamber, following the physics of the air it controls:
///   cold   dense air sinks: cryo fog pools on the floor and creeps outwards; a throw of the lever to the cold side is
///          a hiss (anticipation), a jet from the dewar that billows as drag catches it (climax),
///          and the fog it leaves spreading across the floor (dissipation). Frost forms on 939,
///          edges first (curvature mask), thickening as it gets colder.
///   heat   hot air rises: heat haze (refraction) over the burner and heat lamp, steam from the
///          floor grate when there is water in the air, a flame with embers past ~110 °C. A throw to the
///          hot side sputters embers, then the burner flares. 939 scorches, glowing at the front.
///   air    pressure let out fast chills the air it leaves into a flash of fog; low pressure draws
///          dust and wisps into the vacuum pump (a force field); fire starves. The emergency vent
///          swirls everything into the fan.
///   room   all of it is on the chamber too (ChamberSurfaces), so that the room looks as cold or as hot as it is:
///          below freezing frost grows out from the dewar until the walls are ice with icicles on them; warm, the air
///          shakes and the room turns red; past ~110 °C it chars and its metal glows. Humid air hangs in clouds, on
///          the floor if it is cold and under the ceiling if it is hot, and runs down the walls; dry air bleaches
///          them, cracks the paint and leaves dust. Ice or mist are on the camera's own glass.
/// </summary>
public class ThermalChamberVfx : ChamberVfx
{
    [Header("Cold")]
    [SerializeField] ParticleSystem cryoFog;
    [SerializeField] ParticleSystem cryoJet;
    [SerializeField] ParticleSystem cryoHiss;

    [Header("Heat")]
    [SerializeField] ParticleSystem steam;
    [SerializeField] ParticleSystem[] heatHaze;
    [SerializeField] ParticleSystem flame;
    [SerializeField] ParticleSystem embers;
    [Tooltip("The tall flame standing on the burner (the Fire shader's card).")]
    [SerializeField] Renderer flameCard;
    [Tooltip("What a throw of the lever to the hot side sends across the room, and what incineration keeps up.")]
    [SerializeField] ParticleSystem fireJet;
    [Tooltip("Flames out of the floor grate once it is hot enough to burn.")]
    [SerializeField] ParticleSystem grateFire;
    [SerializeField] Light fireLight;

    [Header("Air")]
    [SerializeField] ParticleSystem vacuumDust;
    [SerializeField] ParticleSystem vacuumMist;
    [SerializeField] ParticleSystem flashFog;
    [SerializeField] ParticleSystemForceField pumpField;
    [SerializeField] ParticleSystemForceField ventField;

    ThermalExperiment thermal;
    readonly VfxBeat coldShot = new VfxBeat(0.18f, 0.3f, 1.8f);
    readonly VfxBeat hotShot = new VfxBeat(0.15f, 0.3f, 1.2f);
    float frost, scorch, vent, roomFrost, roomChar, roomHot, roomWarm, roomDry, clouds, low = 0.5f, damp, lastPressure = 101.3f, drop;
    Material flameMat;
    static readonly int PowerId = Shader.PropertyToID("_Power");

    static readonly ShellLook Frost = new ShellLook
    {
        Color = new Color(0.5f, 0.64f, 0.76f, 0.82f),
        Edge = new Color(0.06f, 0.1f, 0.15f, 0f),
        Rim = new Color(0.05f, 0.09f, 0.14f, 0f),
        Pattern = new Vector4(0.45f, 0.8f, 0, 0), // ferns of ice over a bloom of it
        Displace = 0.008f,
        Curvature = 1f,
        Gloss = 0.5f,
    };

    static readonly ShellLook Scorch = new ShellLook
    {
        Color = new Color(0.05f, 0.035f, 0.03f, 0.85f),
        Edge = new Color(3f, 0.9f, 0.2f, 0f),
        Rim = new Color(0.3f, 0.07f, 0.01f, 0f),
        Pattern = new Vector4(0.6f, 0, 0.25f, 0.4f), // char spreading in patches, cracked
        Displace = 0.004f,
        Curvature = 0.5f,
    };

    protected override void Start()
    {
        base.Start();
        thermal = experiment as ThermalExperiment;
        if (thermal != null) { thermal.Injected += OnInjected; lastPressure = thermal.Pressure; }
        if (flameCard != null) flameMat = flameCard.material;
        if (surfaces != null)
        {
            // Cold from the dewar and the middle of the floor, where its fog pools; heat from the burner, the lamp and the grate.
            Vector3 dewar = cryoJet.transform.position, burner = flame.transform.position;
            surfaces.ColdFrom(dewar, With(new Vector3(dewar.x, transform.position.y, dewar.z), 0.2f), With(transform.position, 1.8f));
            surfaces.HeatFrom(With(burner, 0.1f), With(new Vector3(burner.x, transform.position.y, burner.z), 0.3f), With(steam.transform.position, 0.9f));
            surfaces.Ceiling = transform.position.y + 3.6f;
            surfaces.CloudLamp = heatHaze.Length > 1 ? heatHaze[1].transform.position + Vector3.up * 0.8f : transform.position + Vector3.up * 3f;
            surfaces.PullTo = pumpField != null ? pumpField.transform.position : transform.position;
        }
    }

    static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

    void OnDestroy()
    {
        if (thermal != null) thermal.Injected -= OnInjected;
    }

    void OnInjected(int direction, int power)
    {
        float strength = 0.4f + power * 0.12f;
        if (direction < 0)
        {
            coldShot.Fire(strength);
            Emit(cryoHiss, 2 + power); // the valve hisses before the jet
        }
        else
        {
            hotShot.Fire(strength);
            Emit(embers, 2 + power); // the igniter sputters before the flare
        }
    }

    protected override void Animate(float dt)
    {
        if (thermal == null) return;
        coldShot.Tick(dt);
        hotShot.Tick(dt);
        if (coldShot.ClimaxNow)
        {
            Emit(cryoJet, Mathf.RoundToInt(12f + 34f * coldShot.Strength));
            Sweep(cryoJet.transform.position, new Color(0.5f, 0.75f, 1f), 0.3f * coldShot.Strength, 7f, 1.3f, 0f, 0.35f, 0.4f);
        }
        if (hotShot.ClimaxNow)
        {
            Emit(flame, Mathf.RoundToInt(10f + 22f * hotShot.Strength));
            Emit(fireJet, Mathf.RoundToInt(16f + 40f * hotShot.Strength));
            Sweep(flame.transform.position, new Color(1f, 0.5f, 0.16f), 0.5f * hotShot.Strength, 7f, 1f, 0f, 0.4f, 0.6f);
            Emit(embers, Mathf.RoundToInt(10f + 26f * hotShot.Strength));
            if (surfaces == null) foreach (var haze in heatHaze) Emit(haze, 2);
        }

        float t = thermal.Temperature;
        float cold = Mathf.Clamp01((ThermalExperiment.AmbientTemperature - t) / 120f);
        float hot = Mathf.Clamp01((t - 40f) / 140f);
        float fire = Mathf.Clamp01((t - 110f) / 190f);
        float humid = thermal.Humidity / 100f;
        float air = Mathf.Clamp01(thermal.Pressure / 101.3f);
        float vacuum = 1f - air;

        Rate(cryoFog, (Mathf.Pow(cold, 1.3f) * 36f + coldShot.Value * 28f) * Mathf.Lerp(0.3f, 1f, air));
        Rate(steam, (hot * Mathf.Lerp(0.15f, 1f, humid) + Mathf.Clamp01((humid - 0.7f) / 0.3f) * 0.2f) * 14f * air);
        // A card of heat haze bends the bare room: it would cut a hole in what is on its walls and in the clouds before
        // them. Where those are drawn, the air shakes in them (_Warm).
        foreach (var haze in heatHaze) Rate(haze, surfaces != null ? 0f : hot * 7f + hotShot.Value * 5f);
        // Fire needs oxygen: in a vacuum the burner gutters.
        float burning = Mathf.Lerp(0.15f, 1f, air);
        Rate(flame, fire * 42f * burning);
        float jet = Mathf.InverseLerp(0.45f, 1f, fire) * burning;
        Rate(fireJet, jet * 34f + hotShot.Value * 30f * burning);
        Rate(grateFire, jet * 64f);
        // Lit, turned up, and thrown higher by each injection.
        float power = Mathf.Clamp01((hot * 0.35f + fire * 0.65f + hotShot.Value * 0.7f) * burning);
        if (flameCard != null) { flameCard.enabled = power > 0.01f; if (flameMat != null) flameMat.SetFloat(PowerId, power); }
        if (fireLight != null)
        {
            float gutter = 0.75f + 0.5f * (Mathf.PerlinNoise(Time.time * 7f, 0.3f) - 0.5f) + 0.35f * (Mathf.PerlinNoise(Time.time * 17f, 4.1f) - 0.5f);
            fireLight.enabled = power > 0.01f;
            fireLight.intensity = power * gutter * 13f;
        }
        Rate(embers, (fire * 22f + hot * 1.5f) * Mathf.Lerp(0.3f, 1f, air));
        Rate(vacuumDust, vacuum * vacuum * 170f);
        Rate(vacuumMist, vacuum * vacuum * 26f);
        // Air let out in a hurry turns to fog as it thins.
        float falling = Mathf.Max(0f, (lastPressure - thermal.Pressure) / Mathf.Max(dt, 1e-4f));
        lastPressure = thermal.Pressure;
        drop = Ease(drop, Mathf.Clamp01(falling / 22f), falling > 0.5f ? 8f : 1.6f, dt);
        Rate(flashFog, drop * Mathf.Lerp(0.55f, 1f, humid) * 90f);

        if (pumpField != null) pumpField.gravity = vacuum * 3.2f;
        vent = Ease(vent, thermal.VentOpen ? 1f : 0f, 1.5f, dt);
        if (ventField != null)
        {
            ventField.gravity = vent * 2.4f;
            ventField.rotationSpeed = vent * 1.1f;
        }

        // Frost gathers slowly and is shocked thicker by a jet; heat scorches.
        // Capped below 1 so they stay patches with a front, never a uniform coat.
        frost = Ease(frost, Mathf.Clamp01(cold * 0.75f - 0.05f + coldShot.Value * 0.1f), 0.5f, dt);
        scorch = Ease(scorch, Mathf.Clamp01(hot * 0.7f - 0.04f + hotShot.Value * 0.08f), 0.45f, dt);
        if (frost >= scorch) SetShell(frost * 0.82f, Frost); // never quite closed over: it is still seen for what it is
        else SetShell(scorch, Scorch);

        if (surfaces == null) return;
        // The room takes longer than its air: frost creeps, char stays long after the fire is out.
        float freezing = Mathf.Pow(Mathf.Clamp01((6f - t) / 116f), 0.62f), warm = Mathf.Clamp01((t - 30f) / 95f);
        roomFrost = Ease(roomFrost, Mathf.Clamp01(freezing + coldShot.Value * 0.1f * cold), freezing > roomFrost ? 0.5f : 0.3f + hot, dt);
        roomWarm = Ease(roomWarm, Mathf.Clamp01(Mathf.Pow(warm, 0.8f) + hotShot.Value * 0.15f * warm), 0.8f, dt);
        // Hot air can hold more, so the same water in it is drier.
        roomDry = Ease(roomDry, Mathf.Clamp01((0.46f - humid) / 0.46f + warm * 0.3f * (1f - humid)), 0.35f, dt);
        clouds = Ease(clouds, Mathf.Pow(Mathf.Clamp01((humid - 0.52f) / 0.48f), 0.9f) * Mathf.Lerp(0.25f, 1f, air), 0.4f, dt);
        low = Ease(low, t < 10f ? 1f : t > 45f ? 0f : 0.55f, 0.3f, dt);
        roomChar = Ease(roomChar, Mathf.Clamp01(fire * 0.95f + hot * 0.12f), fire > roomChar ? 0.35f : 0.02f, dt);
        roomHot = Ease(roomHot, Mathf.Clamp01(hot * 0.35f + fire * 0.7f + hotShot.Value * 0.35f), 0.7f, dt);
        damp = Ease(damp, Mathf.Clamp01((humid - 0.55f) / 0.45f) * (1f - cold) * air, 0.3f, dt);
        surfaces.Frost = roomFrost;
        surfaces.Warm = roomWarm;
        surfaces.Dry = roomDry;
        surfaces.Clouds = clouds;
        surfaces.CloudsLow = low;
        surfaces.CloudColor = Color.Lerp(Color.Lerp(new Color(0.93f, 0.95f, 0.96f), new Color(0.78f, 0.9f, 1f), cold), new Color(1f, 0.72f, 0.58f), warm);
        surfaces.CloudShade = Color.Lerp(Color.Lerp(new Color(0.34f, 0.39f, 0.44f), new Color(0.2f, 0.32f, 0.46f), cold), new Color(0.36f, 0.12f, 0.08f), warm);
        if (experiment.Subject != null) surfaces.CloudClear = experiment.Subject.position + Vector3.up * 0.7f;
        surfaces.Heat = roomChar;
        surfaces.Hot = roomHot;
        surfaces.Film = damp * 0.9f;
        surfaces.FilmColor = new Color(0.72f, 0.78f, 0.8f, 0.4f);
        surfaces.Pull = vacuum * vacuum;
        surfaces.LensIce = Mathf.InverseLerp(0.35f, 1f, roomFrost);
        surfaces.LensMist = Mathf.Clamp01(damp * 0.6f + hot * humid * 0.5f + drop * 0.5f);
    }
}
