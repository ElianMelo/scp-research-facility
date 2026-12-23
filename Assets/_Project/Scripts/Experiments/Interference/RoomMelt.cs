using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The control room turning into something else, as in Silent Hill: the paint cracks, runs down the
/// walls and comes off in flakes that drift up past the operator, and what was under it shows, rust or
/// sinew, wet and breathing. Three things do it together, all led by one amount (ControlRoomAnomalyFx):
/// the Otherworld shader, a full-screen quad that paints on whatever the operator's camera sees (walls,
/// ceiling, floor, furniture, the halls outside); the WallMelt shader, liquid hanging over the windows,
/// which have no depth to paint on; and what falls, floats and glows: flakes, ash, drips and two lamps
/// at the places it comes in by. Each subject has a look of its own, picked when the room loads.
/// It is one of the things an interference may do to the room (RoomAfflictions draws which, and shares the
/// room out when there are two); the places they all come in by are laid out here.
/// </summary>
[DefaultExecutionOrder(-500)]
public class RoomMelt : MonoBehaviour
{
    [Serializable]
    public struct Look
    {
        public SubjectId subject;
        [Tooltip("The Otherworld shader: what the room itself turns into.")]
        public Material paint;
        [Tooltip("The WallMelt shader: what hangs over the windows. None: nothing does.")]
        public Material goo;
        public Material flake, drip;
        [Tooltip("The light where it comes in.")]
        public Color light;
        [Tooltip("How thick what hangs over the windows is, how much comes off the walls and how much drips, 0 to 1.")]
        public float hang, shed, leak;
    }

    static readonly int AmountId = Shader.PropertyToID("_Amount");
    static readonly int ShareId = Shader.PropertyToID("_Share");
    static readonly int TopId = Shader.PropertyToID("_RoomTop");
    static readonly int SeedsId = Shader.PropertyToID("_RoomSeeds");
    static readonly int WallsId = Shader.PropertyToID("_RoomWalls");
    static readonly int WallCountId = Shader.PropertyToID("_RoomWallCount");
    static readonly int DeskCentreId = Shader.PropertyToID("_DeskCentre");
    static readonly int DeskHalfId = Shader.PropertyToID("_DeskHalf");
    static readonly int WorkCentreId = Shader.PropertyToID("_WorkCentre");
    static readonly int WorkHalfId = Shader.PropertyToID("_WorkHalf");
    static readonly int VeinGlowId = Shader.PropertyToID("_VeinGlow");
    static readonly int EdgeGlowId = Shader.PropertyToID("_EdgeGlow");
    static readonly int GrateGlowId = Shader.PropertyToID("_GrateGlow");
    static readonly int ReachId = Shader.PropertyToID("_Reach");
    static readonly int BandId = Shader.PropertyToID("_Band");

    const int MaxWalls = 10;

    [SerializeField] Office office;
    [Tooltip("The quad in front of the operator's camera.")]
    [SerializeField] Renderer paint;
    [Tooltip("The grid over the windows round the desk.")]
    [SerializeField] Renderer goo;
    [SerializeField] ParticleSystem flakes, drips;
    [SerializeField] Look[] looks = new Look[0];
    [Tooltip("Marks what stands in the halls, so that it isn't painted over.")]
    [SerializeField] Material spare;
    [SerializeField] Bounds desk, work;
    [SerializeField] float ceiling = 2.6f;

    public static RoomMelt Current { get; private set; }

    /// <summary>How far it has got, 0 to 1, as it is drawn: it lags what it is asked for.</summary>
    public float Amount { get; private set; }

    Look look;
    Material paintMat, gooMat;
    Color veinGlow, edgeGlow, grateGlow;
    float reach = 6.5f, band = 1.5f;
    Transform eye, station;
    readonly Vector4[] seeds = new Vector4[4];
    Vector4 share = Vector4.one;
    readonly Vector4[] walls = new Vector4[MaxWalls];
    Vector2[] plan;
    float[] edges;
    float perimeter;
    readonly Light[] lamps = new Light[2];
    float target, surge, shedCharge, ashCharge, dripCharge;
    bool rush, tinted;
    readonly HashSet<Transform> spared = new HashSet<Transform>();

    public void Configure(Office layout, Renderer paintQuad, Renderer gooGrid, ParticleSystem flying, ParticleSystem falling, Look[] all, Material sparing,
        Bounds deskBounds, Bounds workBounds, float top)
    {
        office = layout; paint = paintQuad; goo = gooGrid; flakes = flying; drips = falling; looks = all; spare = sparing;
        desk = deskBounds; work = workBounds; ceiling = top;
    }

    void Awake()
    {
        Current = this;
        var experiment = FindFirstObjectByType<ExperimentController>(FindObjectsInactive.Include);
        // Before the room's own Awake this is the scheduler's pick (Loadout).
        var subject = experiment != null ? experiment.Profile.Id : SubjectId.Scp939;
        look = Array.Find(looks, l => l.subject == subject);
        if (paint != null && look.paint != null)
        {
            paint.sharedMaterial = look.paint;
            paintMat = paint.material;
            veinGlow = paintMat.GetColor(VeinGlowId);
            edgeGlow = paintMat.GetColor(EdgeGlowId);
            grateGlow = paintMat.GetColor(GrateGlowId);
            reach = paintMat.GetFloat(ReachId);
            band = paintMat.GetFloat(BandId);
            eye = paint.transform.parent;
        }
        if (goo != null && look.goo != null) { goo.sharedMaterial = look.goo; gooMat = goo.material; }
        if (flakes != null && look.flake != null) flakes.GetComponent<ParticleSystemRenderer>().sharedMaterial = look.flake;
        if (drips != null && look.drip != null) drips.GetComponent<ParticleSystemRenderer>().sharedMaterial = look.drip;
        if (paint != null) paint.enabled = false;
        if (goo != null) goo.enabled = false;
        Lay();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    /// <summary>What of the room the shader needs to know: its walls, its desk, and where it comes in.</summary>
    void Lay()
    {
        plan = office != null ? office.Floor : new Vector2[0];
        edges = new float[plan.Length];
        perimeter = 0f;
        var middle = Vector2.zero;
        foreach (var p in plan) middle += p / Mathf.Max(1, plan.Length);
        int count = 0;
        for (int i = 0; i < plan.Length; i++)
        {
            Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
            edges[i] = Vector2.Distance(a, b);
            perimeter += edges[i];
            if (count >= MaxWalls || edges[i] < 0.05f) continue;
            var n = new Vector2(b.y - a.y, a.x - b.x).normalized;
            if (Vector2.Dot(n, a - middle) < 0f) n = -n;
            walls[count++] = new Vector4(n.x, 0f, n.y, Vector2.Dot(n, a));
        }

        // It comes in at the top corners on either side of the monitor, where the seat sees it first, and round the
        // countermeasure station, where the operator will be standing.
        var seat = eye != null ? new Vector2(eye.position.x, eye.position.z) : Vector2.zero;
        seeds[0] = Seed(seat, -38f, ceiling - 0.05f, 0f);
        seeds[1] = Seed(seat, 46f, ceiling - 0.2f, 0.35f);
        seeds[2] = Seed(seat, -100f, 0.4f, 0.5f);
        seeds[3] = Seed(seat, 165f, ceiling - 0.1f, 0.7f);
        var worked = FindFirstObjectByType<CountermeasureStation>(FindObjectsInactive.Include);
        station = worked != null ? worked.transform : null;
        if (station != null)
        {
            // Over one shoulder of it, and under the other.
            seeds[2] = With(station.TransformPoint(new Vector3(-0.62f, 0.5f, 0f)), 0.1f);
            seeds[3] = With(station.TransformPoint(new Vector3(0.72f, -0.34f, 0f)), 0.3f);
        }

        Shader.SetGlobalVectorArray(SeedsId, seeds);
        Shader.SetGlobalVectorArray(WallsId, walls);
        Shader.SetGlobalFloat(WallCountId, count);
        Shader.SetGlobalFloat(TopId, ceiling);
        Shader.SetGlobalVector(DeskCentreId, With(desk.center, 1.6f));
        Shader.SetGlobalVector(DeskHalfId, desk.extents);
        Shader.SetGlobalVector(WorkCentreId, work.center);
        Shader.SetGlobalVector(WorkHalfId, work.extents);

        for (int i = 0; i < lamps.Length; i++)
        {
            var lamp = new GameObject("Light_Melt" + i).AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            Vector3 at = seeds[i], home = new Vector3(seat.x, at.y, seat.y);
            lamp.transform.position = at + (home - at).normalized * 0.65f + Vector3.down * 0.45f;
            lamp.type = LightType.Point;
            lamp.range = 4.2f;
            lamp.color = look.light;
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
            lamp.renderingLayerMask = 3;
            lamp.enabled = false;
            lamps[i] = lamp;
        }
    }

    static Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

    /// <summary>The point of the walls at a bearing from the seat (degrees to the right), at a height.</summary>
    Vector4 Seed(Vector2 seat, float bearing, float y, float delay)
    {
        var d = new Vector2(Mathf.Sin(bearing * Mathf.Deg2Rad), Mathf.Cos(bearing * Mathf.Deg2Rad));
        float nearest = 3f;
        for (int i = 0; i < plan.Length; i++)
        {
            Vector2 a = plan[i], e = plan[(i + 1) % plan.Length] - a;
            float cross = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(cross) < 1e-5f) continue;
            var to = a - seat;
            float t = (to.x * e.y - to.y * e.x) / cross, u = (to.x * d.y - to.y * d.x) / cross;
            if (t > 0.05f && u >= 0f && u <= 1f) nearest = Mathf.Min(nearest, t);
        }
        var p = seat + d * nearest;
        return new Vector4(p.x, y, p.y, delay);
    }

    /// <summary>How far it should get. It creeps there; at the end (rushing) it takes the room at once.</summary>
    public void Drive(float amount, bool rushing)
    {
        target = Mathf.Clamp01(amount);
        rush = rushing;
    }

    /// <summary>The four places whatever takes the room comes in by; w: metres it is held back there.</summary>
    public Vector4[] Seeds => seeds;
    public float Ceiling => ceiling;

    /// <summary>Which of the four are its own, 1 or 0 each: the rest belong to something else that is in the room.</summary>
    public void Share(Vector4 own)
    {
        share = own;
        if (paintMat != null) paintMat.SetVector(ShareId, own);
    }

    /// <summary>A copy of what comes off the walls, for something else to come off them.</summary>
    public ParticleSystem Shedding(Material material, Transform root)
    {
        if (flakes == null || material == null) return null;
        var other = Instantiate(flakes, root);
        other.Clear();
        other.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return other;
    }

    /// <summary>The same drops as drip from its ceiling, of something else.</summary>
    public ParticleSystem Dripping(Material material, Transform root)
    {
        if (drips == null || material == null) return null;
        var other = Instantiate(drips, root);
        other.Clear();
        other.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return other;
    }

    /// <summary>How far it has got from its places (m), over how many metres it comes on, and which places are its own.</summary>
    public float Got => Amount * reach;
    public float Band => band;
    public Vector4 Owned => share;

    /// <summary>It jumps ahead: a stage begun, a blow landed, the station's handle slipped.</summary>
    public void Surge(float strength) => surge = Mathf.Max(surge, strength);

    /// <summary>Its glow takes a colour (SCP-650 gives back the beam's).</summary>
    public void Tint(Color colour)
    {
        if (paintMat == null) return;
        tinted = true;
        float most = Mathf.Max(0.05f, colour.maxColorComponent);
        colour = Color.Lerp(colour / most, Color.white, 0.04f);
        paintMat.SetColor(VeinGlowId, colour * veinGlow.maxColorComponent);
        paintMat.SetColor(EdgeGlowId, colour * edgeGlow.maxColorComponent);
        paintMat.SetColor(GrateGlowId, colour * grateGlow.maxColorComponent);
        foreach (var lamp in lamps) if (lamp != null) lamp.color = colour;
    }

    /// <summary>Whoever stands in the halls isn't painted over: their shape goes into the stencil.</summary>
    public static void Spare(Transform figure)
    {
        if (Current == null || Current.spare == null || figure == null || !Current.spared.Add(figure)) return;
        foreach (var r in SurfaceShell.Build(figure, Current.spare, true)) r.renderingLayerMask = 3u;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (target > 0f || Amount > 0f)
        {
            // It goes in fits: it hangs, then gives.
            float gait = 0.45f + 1.1f * Mathf.PerlinNoise(Time.time * 0.7f, 3.1f) + surge * 5f;
            float speed = rush ? 1.4f : target > Amount ? 0.12f * gait : 0.3f;
            Amount = Mathf.MoveTowards(Amount, target, speed * dt);
        }
        surge = Mathf.MoveTowards(surge, 0f, dt * 1.1f);
        bool on = Amount > 0.002f;
        if (paint != null && paintMat != null) { paint.enabled = on; if (on) paintMat.SetFloat(AmountId, Amount); }
        if (goo != null && gooMat != null)
        {
            // It hangs over all the windows, thinner when only some of the room is its own.
            float hanging = Amount * look.hang * Mathf.Lerp(0.35f, 1f, Vector4.Dot(share, Vector4.one) * 0.25f);
            goo.enabled = hanging > 0.002f;
            if (goo.enabled) gooMat.SetFloat(AmountId, hanging);
        }
        for (int i = 0; i < lamps.Length; i++)
        {
            float level = Mathf.SmoothStep(0f, 1f, Amount * 1.8f - i * 0.12f);
            lamps[i].enabled = level > 0.01f;
            float beat = 0.7f + 0.3f * Mathf.Sin(Time.time * (2.1f + i * 0.4f) + i) + (Mathf.PerlinNoise(Time.time * 5f, i * 7f) - 0.5f) * 0.5f;
            lamps[i].intensity = level * 1.5f * Mathf.Max(0.1f, beat + surge * 1.2f);
        }
        if (!on)
        {
            if (tinted && target <= 0f && paintMat != null)
            {
                tinted = false;
                paintMat.SetColor(VeinGlowId, veinGlow);
                paintMat.SetColor(EdgeGlowId, edgeGlow);
                paintMat.SetColor(GrateGlowId, grateGlow);
                foreach (var lamp in lamps) lamp.color = look.light;
            }
            return;
        }
        Shed(dt);
    }

    // ---------------------------------------------------------------- what comes off

    void Shed(float dt)
    {
        bool growing = target >= Amount - 0.01f && target > 0f;
        if (flakes != null && look.shed > 0f)
        {
            // Off the front, where the paint is letting go, and a snow of ash everywhere.
            shedCharge += dt * look.shed * (growing ? 10f + 45f * Amount + 90f * surge + (rush ? 160f : 0f) : 4f * Amount);
            for (; shedCharge >= 1f; shedCharge -= 1f)
                if (Front(out var at, out var normal)) Peel(at, normal);
            ashCharge += dt * look.shed * Mathf.InverseLerp(0.12f, 0.8f, Amount) * 26f;
            for (; ashCharge >= 1f; ashCharge -= 1f) Ash();
        }
        if (drips != null && look.leak > 0f)
        {
            dripCharge += dt * look.leak * Amount * 16f;
            for (; dripCharge >= 1f; dripCharge -= 1f) Drip();
        }
    }

    float Arrive(Vector3 p)
    {
        return Arrive(p, share);
    }

    /// <summary>How far a point is from where it comes in, for something that has these of the four places (Arrival.hlsl); far off where another's is nearer.</summary>
    public float Arrive(Vector3 p, Vector4 owned)
    {
        float own = 100f, other = 100f;
        for (int i = 0; i < seeds.Length; i++)
        {
            var d = p - (Vector3)seeds[i];
            d.y *= 0.75f;
            float metres = d.magnitude + seeds[i].w;
            if (owned[i] > 0.5f) own = Mathf.Min(own, metres);
            else other = Mathf.Min(other, metres);
        }
        return own + (own > other ? 9f : 0f);
    }

    /// <summary>Before the face of the countermeasure station, where nothing may drift across what is being worked.</summary>
    public bool InTheWay(Vector3 at)
    {
        if (station == null) return false;
        var p = station.InverseTransformPoint(at);
        return Mathf.Abs(p.x) < 0.68f && Mathf.Abs(p.y) < 0.75f && Mathf.Abs(p.z) < 1.1f;
    }

    /// <summary>A point of the walls, the ceiling or the floor where the paint is coming off now.</summary>
    bool Front(out Vector3 at, out Vector3 normal) => Front(Amount * reach, band, share, out at, out normal);

    /// <summary>A point where something is just coming through that has got so far (m) from the places that are its own.</summary>
    public bool Front(float got, float across, Vector4 owned, out Vector3 at, out Vector3 normal)
    {
        at = normal = Vector3.zero;
        if (plan.Length < 3) return false;
        for (int k = 0; k < 14; k++)
        {
            if (Random.value < 0.6f)
            {
                float along = Random.value * perimeter;
                int i = 0;
                while (i < edges.Length - 1 && along > edges[i]) along -= edges[i++];
                Vector2 a = plan[i], b = plan[(i + 1) % plan.Length], p = Vector2.Lerp(a, b, along / Mathf.Max(0.01f, edges[i]));
                var n = new Vector2(a.y - b.y, b.x - a.x).normalized;
                if (!office.Inside(p + n * 0.1f)) n = -n;
                at = new Vector3(p.x + n.x * 0.05f, Random.Range(0.1f, ceiling), p.y + n.y * 0.05f);
                normal = new Vector3(n.x, 0f, n.y);
            }
            else
            {
                bool top = Random.value < 0.75f;
                var p = OnFloor();
                at = new Vector3(p.x, top ? ceiling - 0.04f : 0.04f, p.y);
                normal = top ? Vector3.down : Vector3.up;
            }
            float age = (got - Arrive(at, owned)) / across;
            if (age < 0.05f || age > 1.25f) continue;
            // Mostly where it is seen.
            if (eye != null && Vector3.Dot((at - eye.position).normalized, eye.forward) < 0.25f && Random.value < 0.7f) continue;
            return true;
        }
        return false;
    }

    Vector2 OnFloor()
    {
        Vector2 min = plan[0], max = plan[0];
        foreach (var p in plan) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        for (int i = 0; i < 6; i++)
        {
            var p = new Vector2(Random.Range(min.x, max.x), Random.Range(min.y, max.y));
            if (office.Inside(p)) return p;
        }
        return (min + max) * 0.5f;
    }

    void Peel(Vector3 at, Vector3 normal)
    {
        float size = Mathf.Lerp(0.02f, 0.085f, Mathf.Pow(Random.value, 2.2f));
        // Most of it lifts off and floats up: nothing here falls the way it should.
        bool rises = normal.y > -0.5f && Random.value < 0.75f;
        if (InTheWay(at)) return;
        flakes.Emit(new ParticleSystem.EmitParams
        {
            position = at,
            velocity = normal * Random.Range(0.08f, 0.35f) + Vector3.up * (rises ? Random.Range(0.05f, 0.3f) : Random.Range(-0.5f, -0.1f)) + Random.insideUnitSphere * 0.06f,
            startSize = size,
            startLifetime = Random.Range(3.5f, 7f),
            startColor = Color.Lerp(Color.white, new Color(0.55f, 0.5f, 0.45f), Random.value),
            rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
            angularVelocity3D = Random.insideUnitSphere * 160f,
        }, 1);
    }

    void Ash()
    {
        if (eye == null) return;
        // In a box round the operator, so that it drifts past the glass and the monitor.
        var at = eye.position + eye.forward * Random.Range(0.35f, 2.2f) + eye.right * Random.Range(-1.6f, 1.6f) + Vector3.up * Random.Range(-0.7f, 1f);
        if (!office.Inside(new Vector2(at.x, at.z))) return;
        if (InTheWay(at)) return;
        flakes.Emit(new ParticleSystem.EmitParams
        {
            position = at,
            velocity = new Vector3(Random.Range(-0.05f, 0.05f), Random.Range(-0.12f, 0.09f), Random.Range(-0.05f, 0.05f)),
            startSize = Random.Range(0.003f, 0.012f),
            startLifetime = Random.Range(4f, 8f),
            startColor = new Color(0.6f, 0.58f, 0.56f, 0.9f),
            rotation3D = Random.insideUnitSphere * 360f,
            angularVelocity3D = Random.insideUnitSphere * 220f,
        }, 1);
    }

    void Drip()
    {
        var p = OnFloor();
        var at = new Vector3(p.x, ceiling - 0.05f, p.y);
        // Not between the operator and what they are reading.
        if (Mathf.Abs(p.x - desk.center.x) < desk.extents.x && p.y > desk.min.z - 1.4f) return;
        if ((Amount * reach - Arrive(at)) / band < 0.5f) return;
        drips.Emit(new ParticleSystem.EmitParams
        {
            position = at,
            velocity = Vector3.down * 0.05f,
            startSize = Random.Range(0.006f, 0.013f),
            // As long as it takes to reach the floor (the desk hides those that would land on it).
            startLifetime = Mathf.Sqrt(2f * ceiling / 9.81f),
        }, 1);
    }
}
