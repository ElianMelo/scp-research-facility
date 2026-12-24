using UnityEngine;

/// <summary>
/// What the experiment leaves on the chamber and on the CCTV camera's glass: the levels of the
/// ChamberSurface shader (frost, char, liquid, acid, powder, fluorescence, a spectrum on the wall, the
/// bands of pressure waves) and of the Lens shader, and in the thermal chamber the clouds in its air. All are quads in front of the feed camera; a
/// room's ChamberVfx sets the levels from its experiment every frame and starts the waves.
/// </summary>
public class ChamberSurfaces : MonoBehaviour
{
    [SerializeField] Renderer surface;
    [SerializeField] Renderer lens;
    [Tooltip("Vapour in the air (ChamberClouds): only a chamber whose humidity is worked has it.")]
    [SerializeField] Renderer clouds;

    const int MaxWaves = 8;

    /// <summary>Frost over the room, char over it, how hot the source is; 0 to 1.</summary>
    public float Frost, Heat, Hot;
    /// <summary>How red with heat all of it is, how dried out, and how high its ceiling is, for the icicles (a very high one has none).</summary>
    public float Warm, Dry, Ceiling = 1000f;
    /// <summary>Clouds in the air, and whether they lie on the floor (1) or hang under the ceiling (0); the lamp that lights them, and whom they keep clear of.</summary>
    public float Clouds, CloudsLow = 0.5f;
    public Color CloudColor = Color.white, CloudShade = Color.grey;
    public Vector3 CloudLamp, CloudClear;
    /// <summary>Liquid on it, how much of an oil's colours that has, acid eating in, powder settling.</summary>
    public float Film, Oil, Etch, Crust;
    /// <summary>What glows under ultraviolet, the spectrum behind the subject, dust drawn to the pump.</summary>
    public float Fluor, Prism, Pull;
    public Color FilmColor = Color.white, AgentColor = Color.white, CrustColor = Color.white, FluorColor = new Color(0.45f, 0.3f, 1f);
    public Vector3 PullTo, PrismFrom, PrismDirection = Vector3.forward;
    /// <summary>On the camera's own glass.</summary>
    public float LensIce, LensMist, LensDrops, LensHits;
    public Color LensDropColor = Color.white;

    struct Wave
    {
        public Vector3 at;
        public float born, life, reach, strength, crests, width, bend;
        public Color colour;
    }

    readonly Wave[] waves = new Wave[MaxWaves];
    readonly Vector4[] spheres = new Vector4[MaxWaves], colours = new Vector4[MaxWaves], shapes = new Vector4[MaxWaves];
    readonly Vector4[] cold = new Vector4[3], hot = new Vector4[3];
    Material surfaceMat, lensMat, cloudMat;
    int next;

    static readonly int FrostId = Shader.PropertyToID("_Frost"), HeatId = Shader.PropertyToID("_Heat"), HotId = Shader.PropertyToID("_Hot"),
        FilmId = Shader.PropertyToID("_Film"), OilId = Shader.PropertyToID("_Oil"), EtchId = Shader.PropertyToID("_Etch"), CrustId = Shader.PropertyToID("_Crust"),
        FluorId = Shader.PropertyToID("_Fluor"), PrismId = Shader.PropertyToID("_Prism"), PullId = Shader.PropertyToID("_Pull"),
        FilmColorId = Shader.PropertyToID("_FilmColor"), AgentColorId = Shader.PropertyToID("_AgentColor"), CrustColorId = Shader.PropertyToID("_CrustColor"),
        FluorColorId = Shader.PropertyToID("_FluorColor"), PullToId = Shader.PropertyToID("_PullTo"), PrismFromId = Shader.PropertyToID("_PrismFrom"),
        PrismDirId = Shader.PropertyToID("_PrismDir"), ColdId = Shader.PropertyToID("_ColdSeeds"), HeatSeedsId = Shader.PropertyToID("_HeatSeeds"),
        WavesId = Shader.PropertyToID("_Waves"), WaveColorsId = Shader.PropertyToID("_WaveColors"), WaveShapesId = Shader.PropertyToID("_WaveShapes"),
        IceId = Shader.PropertyToID("_Ice"), MistId = Shader.PropertyToID("_Mist"), DropsId = Shader.PropertyToID("_Drops"), HitsId = Shader.PropertyToID("_Hits"),
        DropColorId = Shader.PropertyToID("_DropColor"), WarmId = Shader.PropertyToID("_Warm"), DryId = Shader.PropertyToID("_Dry"), CeilingId = Shader.PropertyToID("_Ceiling"),
        AmountId = Shader.PropertyToID("_Amount"), LowId = Shader.PropertyToID("_Low"), ColorId = Shader.PropertyToID("_Color"), ShadeId = Shader.PropertyToID("_Shade"),
        LampId = Shader.PropertyToID("_Lamp"), ClearId = Shader.PropertyToID("_Clear"), RoomFromId = Shader.PropertyToID("_RoomFrom"), RoomToId = Shader.PropertyToID("_RoomTo");

    public void Configure(Renderer surfaceQuad, Renderer lensQuad) { surface = surfaceQuad; lens = lensQuad; }

    /// <summary>The quad that draws the vapour, and the chamber it hangs in.</summary>
    public void ConfigureClouds(Renderer quad, Bounds chamber) { clouds = quad; room = chamber; }

    [SerializeField, HideInInspector] Bounds room;

    void Awake()
    {
        if (surface != null) surfaceMat = surface.material;
        if (lens != null) lensMat = lens.material;
        if (clouds != null)
        {
            cloudMat = clouds.material;
            cloudMat.SetVector(RoomFromId, room.min);
            cloudMat.SetVector(RoomToId, room.max);
        }
        for (int i = 0; i < 3; i++) cold[i] = hot[i] = new Vector4(0f, -50f, 0f, 90f);
    }

    /// <summary>Where the cold comes from (w: metres it is held back there).</summary>
    public void ColdFrom(params Vector4[] places) => Fill(cold, places);
    public void HeatFrom(params Vector4[] places) => Fill(hot, places);

    static void Fill(Vector4[] to, Vector4[] from)
    {
        for (int i = 0; i < to.Length; i++) to[i] = i < from.Length ? from[i] : new Vector4(0f, -50f, 0f, 90f);
    }

    /// <summary>
    /// A pressure front leaves a point and sweeps over the room: how far it gets, how long it takes,
    /// how many crests it has (0: one plain front), how thick it is and how much it bends the picture.
    /// </summary>
    public void Sweep(Vector3 at, Color colour, float strength, float reach, float seconds, float crests = 0f, float width = 0.22f, float bend = 0.6f)
    {
        waves[next] = new Wave { at = at, born = Time.time, life = Mathf.Max(0.05f, seconds), reach = reach, strength = strength, crests = crests, width = width, bend = bend, colour = colour };
        next = (next + 1) % MaxWaves;
    }

    void LateUpdate()
    {
        if (surfaceMat != null)
        {
            bool sweeping = false;
            for (int i = 0; i < MaxWaves; i++)
            {
                var w = waves[i];
                float age = w.life > 0f ? (Time.time - w.born) / w.life : 1f;
                bool alive = age < 1f;
                sweeping |= alive;
                // It leaves fast and slows, and thins as it spreads.
                float out01 = 1f - (1f - age) * (1f - age);
                spheres[i] = new Vector4(w.at.x, w.at.y, w.at.z, out01 * w.reach);
                float level = alive ? w.strength * Mathf.Pow(1f - age, 1.3f) * Mathf.Clamp01(age * 14f) : 0f;
                colours[i] = new Vector4(w.colour.r, w.colour.g, w.colour.b, level);
                shapes[i] = new Vector4(w.crests, Mathf.Max(0.02f, w.width * (0.7f + 0.8f * age)), w.bend, 0f);
            }
            bool on = sweeping || Frost + Warm + Dry + Heat + Hot + Film + Etch + Crust + Fluor + Prism + Pull > 0.004f;
            surface.enabled = on;
            if (on)
            {
                surfaceMat.SetFloat(FrostId, Mathf.Clamp01(Frost));
                surfaceMat.SetFloat(WarmId, Mathf.Clamp01(Warm));
                surfaceMat.SetFloat(DryId, Mathf.Clamp01(Dry));
                surfaceMat.SetFloat(CeilingId, Ceiling);
                surfaceMat.SetFloat(HeatId, Mathf.Clamp01(Heat));
                surfaceMat.SetFloat(HotId, Mathf.Clamp01(Hot));
                surfaceMat.SetFloat(FilmId, Mathf.Clamp01(Film));
                surfaceMat.SetFloat(OilId, Mathf.Clamp01(Oil));
                surfaceMat.SetFloat(EtchId, Mathf.Clamp01(Etch));
                surfaceMat.SetFloat(CrustId, Mathf.Clamp01(Crust));
                surfaceMat.SetFloat(FluorId, Mathf.Clamp01(Fluor));
                surfaceMat.SetFloat(PrismId, Mathf.Clamp01(Prism));
                surfaceMat.SetFloat(PullId, Mathf.Clamp01(Pull));
                surfaceMat.SetColor(FilmColorId, FilmColor);
                surfaceMat.SetColor(AgentColorId, AgentColor);
                surfaceMat.SetColor(CrustColorId, CrustColor);
                surfaceMat.SetColor(FluorColorId, FluorColor);
                surfaceMat.SetVector(PullToId, PullTo);
                surfaceMat.SetVector(PrismFromId, PrismFrom);
                surfaceMat.SetVector(PrismDirId, PrismDirection.normalized);
                surfaceMat.SetVectorArray(ColdId, cold);
                surfaceMat.SetVectorArray(HeatSeedsId, hot);
                surfaceMat.SetVectorArray(WavesId, spheres);
                surfaceMat.SetVectorArray(WaveColorsId, colours);
                surfaceMat.SetVectorArray(WaveShapesId, shapes);
            }
        }
        if (cloudMat != null)
        {
            clouds.enabled = Clouds > 0.004f;
            if (clouds.enabled)
            {
                cloudMat.SetFloat(AmountId, Mathf.Clamp01(Clouds));
                cloudMat.SetFloat(LowId, Mathf.Clamp01(CloudsLow));
                cloudMat.SetColor(ColorId, CloudColor);
                cloudMat.SetColor(ShadeId, CloudShade);
                cloudMat.SetVector(LampId, CloudLamp);
                cloudMat.SetVector(ClearId, new Vector4(CloudClear.x, CloudClear.y, CloudClear.z, 1.25f));
            }
        }
        if (lensMat != null)
        {
            lens.enabled = LensIce + LensMist + LensDrops + LensHits > 0.004f;
            if (!lens.enabled) return;
            lensMat.SetFloat(IceId, Mathf.Clamp01(LensIce));
            lensMat.SetFloat(MistId, Mathf.Clamp01(LensMist));
            lensMat.SetFloat(DropsId, Mathf.Clamp01(LensDrops));
            lensMat.SetFloat(HitsId, LensHits);
            lensMat.SetColor(DropColorId, LensDropColor);
        }
    }
}
