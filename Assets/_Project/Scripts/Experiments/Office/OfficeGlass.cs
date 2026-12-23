using UnityEngine;

/// <summary>
/// One of the control room's windows onto the halls. Things are done to it from outside: breath fogs
/// it, hands press on it, claws score it, blows star it, mouths open in the breath on it, damp creeps in
/// from its edges, and everything on it slowly clears, leaving a little of itself behind. Points are given in the world and marked where they
/// fall on the pane (the Glass shader draws them, in metres along the window and up it).
/// </summary>
[RequireComponent(typeof(Renderer))]
public class OfficeGlass : MonoBehaviour
{
    static readonly int BreathId = Shader.PropertyToID("_Breath");
    static readonly int EdgeId = Shader.PropertyToID("_Edge");
    static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    static readonly int GrimeId = Shader.PropertyToID("_Grime");
    static readonly int ClawId = Shader.PropertyToID("_Claw");
    static readonly int PrintColorId = Shader.PropertyToID("_PrintColor");
    static readonly int[] HandIds = { Shader.PropertyToID("_Hand0"), Shader.PropertyToID("_Hand1"), Shader.PropertyToID("_Hand2"), Shader.PropertyToID("_Hand3") };

    static readonly int[] StarIds = { Shader.PropertyToID("_Star0"), Shader.PropertyToID("_Star1") };
    static readonly int[] MouthIds = { Shader.PropertyToID("_Mouth0"), Shader.PropertyToID("_Mouth1"), Shader.PropertyToID("_Mouth2") };
    static readonly int MouthsId = Shader.PropertyToID("_Mouths");

    [Tooltip("The window's lower left corner seen from inside, and which way it runs.")]
    [SerializeField] Vector3 origin;
    [SerializeField] Vector3 along = Vector3.right;
    [SerializeField] Vector2 size = new Vector2(2f, 1.3f);
    [Tooltip("Into the room.")]
    [SerializeField] Vector3 inward = Vector3.back;
    [SerializeField] float edge = 0.12f;
    [SerializeField] float grime = 0.8f;

    MaterialPropertyBlock block;
    Renderer pane;
    Vector4 breath;
    readonly Vector4[] hands = new Vector4[4];
    readonly float[] left = new float[4];
    Vector4 claw;
    readonly Vector4[] stars = new Vector4[2], mouths = new Vector4[3];
    readonly float[] starGoal = new float[2];
    Vector4 speaking;
    int nextStar;
    int nextHand;
    float creep;
    Color prints = new Color(0.75f, 0.78f, 0.72f);
    float rattle;
    Vector3 rest;

    public Vector3 Centre => origin + along * (size.x * 0.5f) + Vector3.up * (size.y * 0.5f);
    public Vector3 Inward => inward;
    public Vector3 Along => along;
    public Vector2 Size => size;

    /// <summary>Damp, frost or rot creeping in from the edges, 0 to 1, over its usual dirt.</summary>
    public float Creep { get; set; }
    /// <summary>The colour of what creeps in.</summary>
    public Color CreepColor { get; set; } = new Color(0.6f, 0.62f, 0.55f);

    public void Configure(Vector3 corner, Vector3 run, Vector2 metres, Vector3 into, float dirt)
    {
        origin = corner; along = run; size = metres; inward = into; grime = dirt;
    }

    void Awake()
    {
        pane = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        rest = transform.localPosition;
        creep = edge;
        Apply();
    }

    Vector2 OnPane(Vector3 world) => new Vector2(
        Mathf.Clamp(Vector3.Dot(world - origin, along), 0.15f, size.x - 0.15f),
        Mathf.Clamp(world.y - origin.y, 0.12f, size.y - 0.12f));

    /// <summary>A point on the pane, for something outside to be put up against it.</summary>
    public Vector3 Point(Vector3 near)
    {
        var p = OnPane(near);
        return origin + along * p.x + Vector3.up * p.y;
    }

    /// <summary>Breath on the glass at the point nearest this one: it spreads while it goes on, then clears.</summary>
    public void Breathe(Vector3 at, float amount)
    {
        var p = OnPane(at);
        if (breath.w < 0.05f) breath = new Vector4(p.x, p.y, 0.1f, 0f);
        breath.x = Mathf.Lerp(breath.x, p.x, 0.1f);
        breath.y = Mathf.Lerp(breath.y, p.y, 0.1f);
        breath.w = Mathf.Min(1f, breath.w + amount);
        breath.z = Mathf.Min(0.42f, breath.z + amount * 0.2f);
    }

    /// <summary>A hand put flat on the glass. Its print stays a long time.</summary>
    public void Press(Vector3 at, float angle, Color colour)
    {
        prints = colour;
        var p = OnPane(at);
        hands[nextHand] = new Vector4(p.x, p.y, angle * Mathf.Deg2Rad, 1f);
        left[nextHand] = Random.Range(40f, 70f);
        nextHand = (nextHand + 1) % hands.Length;
        rattle = Mathf.Max(rattle, 0.35f);
    }

    /// <summary>Claws dragged down it. These don't wipe off.</summary>
    public void Score(Vector3 at)
    {
        var p = OnPane(at);
        claw = new Vector4(p.x, p.y, Random.Range(-0.25f, 0.25f), 1f);
        rattle = 1f;
    }

    /// <summary>
    /// A blow stars it: cracks run out from where it landed, further with every blow near the same place.
    /// They stay until something puts the room right again (Mend).
    /// </summary>
    public void Star(Vector3 at, float force)
    {
        var p = OnPane(at);
        int i = -1;
        for (int k = 0; k < stars.Length; k++)
            if (stars[k].w > 0f && (new Vector2(stars[k].x, stars[k].y) - p).sqrMagnitude < 0.16f) i = k;
        if (i < 0)
        {
            i = nextStar;
            nextStar = (nextStar + 1) % stars.Length;
            stars[i] = new Vector4(p.x, p.y, Random.Range(0.34f, 0.46f), 0.001f);
            starGoal[i] = 0.18f;
        }
        starGoal[i] = Mathf.Min(1f, starGoal[i] + 0.2f + 0.3f * force);
        stars[i].z = Mathf.Min(0.85f, stars[i].z + 0.06f * force);
        rattle = 1f;
    }

    /// <summary>The cracks draw back into it.</summary>
    public void Mend()
    {
        for (int i = 0; i < starGoal.Length; i++) starGoal[i] = 0f;
    }

    /// <summary>One of three mouths in the breath on it: where, half how wide (metres), how far open and how much of it shows.</summary>
    public void Speak(int slot, Vector3 at, float size, float open, float shows)
    {
        if (slot < 0 || slot >= mouths.Length) return;
        var p = OnPane(at);
        mouths[slot] = new Vector4(p.x, p.y, size, open);
        speaking[slot] = shows;
    }

    /// <summary>The window shakes in its frame.</summary>
    public void Rattle(float force) => rattle = Mathf.Max(rattle, force);

    void Update()
    {
        float dt = Time.deltaTime;
        breath.w = Mathf.MoveTowards(breath.w, 0f, dt * 0.12f);
        for (int i = 0; i < hands.Length; i++)
        {
            if (hands[i].w <= 0f) continue;
            left[i] -= dt;
            if (left[i] < 0f) hands[i].w = Mathf.MoveTowards(hands[i].w, 0f, dt * 0.1f);
        }
        claw.w = Mathf.MoveTowards(claw.w, 0.45f * Mathf.Ceil(claw.w), dt * 0.05f);
        for (int i = 0; i < stars.Length; i++)
            if (stars[i].w > 0f)
                stars[i].w = starGoal[i] > stars[i].w ? Mathf.Lerp(stars[i].w, starGoal[i], 1f - Mathf.Exp(-30f * dt)) : Mathf.MoveTowards(stars[i].w, starGoal[i], dt * 0.45f);
        creep = Mathf.MoveTowards(creep, Mathf.Max(edge, Creep), dt * 0.15f);
        rattle = Mathf.MoveTowards(rattle * Mathf.Exp(-4f * dt), 0f, dt * 0.05f);
        transform.localPosition = rest + (rattle > 0f ? inward * (Mathf.Sin(Time.time * 90f) * 0.004f * rattle) : Vector3.zero);
        Apply();
    }

    void Apply()
    {
        block.SetVector(BreathId, breath);
        for (int i = 0; i < hands.Length; i++) block.SetVector(HandIds[i], hands[i]);
        block.SetVector(ClawId, claw);
        for (int i = 0; i < stars.Length; i++) block.SetVector(StarIds[i], stars[i]);
        for (int i = 0; i < mouths.Length; i++) block.SetVector(MouthIds[i], mouths[i]);
        block.SetVector(MouthsId, speaking);
        block.SetFloat(EdgeId, creep);
        block.SetColor(EdgeColorId, CreepColor);
        block.SetColor(PrintColorId, prints);
        block.SetFloat(GrimeId, grime);
        pane.SetPropertyBlock(block);
    }
}
