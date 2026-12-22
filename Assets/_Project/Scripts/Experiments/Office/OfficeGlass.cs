using UnityEngine;

/// <summary>
/// One of the control room's windows onto the halls. Things are done to it from outside: breath fogs
/// it, hands press on it, claws score it, damp creeps in from its edges, and everything on it slowly
/// clears, leaving a little of itself behind. Points are given in the world and marked where they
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
        block.SetFloat(EdgeId, creep);
        block.SetColor(EdgeColorId, CreepColor);
        block.SetColor(PrintColorId, prints);
        block.SetFloat(GrimeId, grime);
        pane.SetPropertyBlock(block);
    }
}
