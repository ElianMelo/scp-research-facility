using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// What is done to the control room from the other side of its walls (the RoomMarks shader, a full-screen
/// quad in front of the operator's camera that paints on the real surfaces): the wall swelling and
/// breaking where something throws itself at it, claws torn along it, the wall giving round a door, blood
/// coming in under it, and the dust on the desk gathered by a voice. Everything is in metres in the world,
/// stays where it was put for as long as the interference lasts, and closes up again when it is cleared.
/// </summary>
public class RoomMarks : MonoBehaviour
{
    const int Dents = 8, Claws = 8, Doors = 2;

    static readonly int DentsId = Shader.PropertyToID("_Dents");
    static readonly int DentShapeId = Shader.PropertyToID("_DentShape");
    static readonly int ClawsId = Shader.PropertyToID("_Claws");
    static readonly int ClawWayId = Shader.PropertyToID("_ClawWay");
    static readonly int ClawSideId = Shader.PropertyToID("_ClawSide");
    static readonly int DoorAtId = Shader.PropertyToID("_DoorAt");
    static readonly int DoorOutId = Shader.PropertyToID("_DoorOut");
    static readonly int DustModeId = Shader.PropertyToID("_DustMode");
    static readonly int DustStateId = Shader.PropertyToID("_DustState");

    [SerializeField] Office office;
    [Tooltip("The quad in front of the operator's camera.")]
    [SerializeField] Renderer paint;
    [Tooltip("Pieces of the wall, which fall.")]
    [SerializeField] ParticleSystem chips;
    [SerializeField] Bounds work;
    [SerializeField] float ceiling = 2.6f;

    public static RoomMarks Current { get; private set; }

    readonly Vector4[] dents = new Vector4[Dents], dentShape = new Vector4[Dents];
    readonly float[] dentGoal = new float[Dents];
    readonly Vector4[] claws = new Vector4[Claws], clawWay = new Vector4[Claws], clawSide = new Vector4[Claws];
    readonly float[] clawSpeed = new float[Claws];
    readonly Vector4[] doorAt = new Vector4[Doors], doorOut = new Vector4[Doors];
    readonly float[] broken = new float[Doors];
    Vector4 dustMode = new Vector4(3f, 5f, 2f, 3f);
    float dustTurn = 1f, dust, gather;
    int nextDent, nextClaw;
    readonly List<Vector3> controls = new List<Vector3>();
    Material material;
    Transform eye;
    bool any;

    /// <summary>Whether an interference still holds: when it doesn't, everything closes up again.</summary>
    public bool Holding { get; set; }
    /// <summary>How far the blood has come in under the doors (metres).</summary>
    public float Seep { get; set; }
    /// <summary>How much of the dust on the desk shows, and how sharply a voice has gathered it.</summary>
    public float Dust { get; set; }
    public float Gather { get; set; }

    public float Ceiling => ceiling;

    public void Configure(Office layout, Renderer quad, ParticleSystem pieces, Bounds desktop, float top)
    {
        office = layout; paint = quad; chips = pieces; work = desktop; ceiling = top;
    }

    void Awake()
    {
        Current = this;
        if (paint == null) { enabled = false; return; }
        material = paint.material;
        eye = paint.transform.parent;
        paint.enabled = false;
    }

    void Start()
    {
        for (int i = 0; i < Doors && office != null && i < office.Doors.Length; i++)
        {
            // The door's own object stands in the middle of the opening, looking into the wall.
            var door = office.Doors[i].transform;
            Vector3 o = -door.forward, foot = door.position;
            foot = OnWall(foot, o);
            doorAt[i] = new Vector4(foot.x, foot.y, foot.z, 0f);
            doorOut[i] = new Vector4(o.x, o.y, o.z, 0f);
        }
        // What has to be read or worked is left alone.
        foreach (var c in FindObjectsByType<PanelControl>(FindObjectsInactive.Include, FindObjectsSortMode.None)) controls.Add(c.transform.position);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    // ---------------------------------------------------------------- where the walls are

    /// <summary>The nearest of the room's walls to a point: its inward normal, and the point brought onto it.</summary>
    bool Wall(Vector3 at, out Vector3 on, out Vector3 inward)
    {
        on = at; inward = Vector3.back;
        var plan = office != null ? office.Floor : null;
        if (plan == null || plan.Length < 3) return false;
        var p = new Vector2(at.x, at.z);
        float best = float.MaxValue;
        for (int i = 0; i < plan.Length; i++)
        {
            Vector2 a = plan[i], ab = plan[(i + 1) % plan.Length] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            var q = a + ab * t;
            float d = (q - p).sqrMagnitude;
            if (d >= best) continue;
            best = d;
            var n = new Vector2(ab.y, -ab.x).normalized;
            if (!office.Inside(q + n * 0.1f)) n = -n;
            on = new Vector3(q.x, at.y, q.y);
            inward = new Vector3(n.x, 0f, n.y);
        }
        return true;
    }

    Vector3 OnWall(Vector3 at, Vector3 inward)
    {
        // The wall's face, which the floor plan runs along.
        if (!Wall(at, out var on, out var n) || Vector3.Dot(n, inward) < 0.7f) return at;
        return at + inward * Vector3.Dot(on - at, inward);
    }

    /// <summary>Whether a point of a wall is wall: not a window, not a doorway.</summary>
    bool Solid(Vector3 at, float margin)
    {
        if (at.y < 0.12f || at.y > ceiling - 0.12f) return false;
        foreach (var c in controls) if ((c - at).sqrMagnitude < (0.3f + margin) * (0.3f + margin)) return false;
        foreach (var pane in office.Panes)
        {
            var corner = pane.Centre - pane.Along * (pane.Size.x * 0.5f) - Vector3.up * (pane.Size.y * 0.5f);
            var d = at - corner;
            float u = Vector3.Dot(d, pane.Along);
            if (Mathf.Abs(Vector3.Dot(d, pane.Inward)) < 0.3f && u > -margin && u < pane.Size.x + margin && d.y > -margin && d.y < pane.Size.y + margin) return false;
        }
        foreach (var door in office.Doors)
        {
            var d = at - door.transform.position;
            if (Mathf.Abs(Vector3.Dot(d, door.transform.forward)) < 0.3f && Mathf.Abs(Vector3.Dot(d, door.transform.right)) < 0.6f + margin && at.y < 2.4f) return false;
        }
        return true;
    }

    /// <summary>A place on the walls, more often than not where the operator is looking.</summary>
    bool Find(float margin, float low, float high, out Vector3 at, out Vector3 inward)
    {
        at = inward = Vector3.zero;
        var plan = office.Floor;
        float best = -1f;
        for (int k = 0; k < 40; k++)
        {
            int i = Random.Range(0, plan.Length);
            Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
            float length = Vector2.Distance(a, b);
            if (length < 0.5f) continue;
            var q = Vector2.Lerp(a, b, Random.Range(0.15f, length - 0.15f) / length);
            var p = new Vector3(q.x, Random.Range(low, high), q.y);
            if (!Solid(p, margin) || !Wall(p, out var on, out var n)) continue;
            var to = on - eye.position;
            float ahead = Vector3.Dot(to.normalized, eye.forward);
            float score = Mathf.InverseLerp(0.1f, 0.85f, ahead) * Mathf.Clamp01(Vector3.Dot(-to.normalized, n) * 2f) + Random.value * 0.35f;
            // Behind a cabinet or the monitor it would be heard and not seen.
            if (ahead > 0.3f && !HallStalker.Clear(eye.position, on + n * 0.12f)) score *= 0.25f;
            // Not all in one place.
            foreach (var c in claws) if (c.w > 0f && ((Vector3)c - on).sqrMagnitude < 0.3f) score *= 0.4f;
            if (score <= best) continue;
            best = score; at = on; inward = n;
        }
        return best >= 0f;
    }

    /// <summary>
    /// A stretch of wall at the side of what the operator is looking at, never in the middle of it, for somebody to
    /// show on. margin: how much wall there has to be round it. found: it may also be out of view, on the wall nearest to it, to be found later.
    /// </summary>
    public bool Aside(float margin, out Vector3 at, out Vector3 inward, bool found = false)
    {
        at = inward = Vector3.zero;
        var plan = office != null ? office.Floor : null;
        if (!enabled || plan == null || plan.Length < 3) return false;
        var sees = eye.GetComponent<Camera>();
        float best = 0f;
        for (int k = 0; k < 160; k++)
        {
            int i = Random.Range(0, plan.Length);
            Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
            float length = Vector2.Distance(a, b);
            if (length < 0.5f) continue;
            var q = Vector2.Lerp(a, b, Random.Range(0.15f, length - 0.15f) / length);
            var p = new Vector3(q.x, Random.Range(1.25f, 1.55f), q.y);
            var v = sees.WorldToViewportPoint(p);
            if (!found && (v.z < 0.4f || v.x < 0.05f || v.x > 0.95f) || !Solid(p, margin) || !Wall(p, out var on, out var n)) continue;
            float off = Mathf.Abs(v.x - 0.5f) * 2f, square = Vector3.Dot((eye.position - on).normalized, n);
            if (found) off = 0.7f + Vector3.Angle(eye.forward, on - eye.position) / 180f;
            if (off < 0.42f || square < 0.2f || !HallStalker.Clear(eye.position, on + n * 0.15f)) continue;
            float score = 1.2f - Mathf.Abs(off - 0.8f) * 1.6f + square * 0.4f + Random.value * 0.4f;
            if (score <= best) continue;
            best = score; at = on; inward = n;
        }
        return best > 0f;
    }

    // ---------------------------------------------------------------- what is done to them

    /// <summary>A place on the walls for something to happen where the operator would see it.</summary>
    public Vector3? InSight() => enabled && Find(0.2f, 0.6f, ceiling - 0.45f, out var at, out _) ? at : (Vector3?)null;

    /// <summary>Something throws itself at the wall there: it comes in, further each time it is struck in the same place.</summary>
    public void Strike(Vector3 near, float force)
    {
        if (!enabled || !Wall(near, out var at, out var n)) return;
        // A window or a door is struck on the wall nearest to it.
        if (!Solid(at, 0.1f) && !Find(0.18f, 0.5f, ceiling - 0.4f, out at, out n)) return;
        int i = -1;
        for (int k = 0; k < Dents; k++) if (dents[k].w > 0f && ((Vector3)dents[k] - at).sqrMagnitude < 0.12f) i = k;
        if (i < 0)
        {
            i = nextDent;
            nextDent = (nextDent + 1) % Dents;
            dents[i] = new Vector4(at.x, at.y, at.z, 0.001f);
            dentShape[i] = new Vector4(n.x, n.y, n.z, Random.Range(0.34f, 0.5f));
            dentGoal[i] = 0f;
        }
        else at = dents[i];
        dentGoal[i] = Mathf.Min(1f, dentGoal[i] + 0.3f + 0.4f * force);
        dentShape[i].w = Mathf.Min(0.72f, dentShape[i].w + 0.05f * force);
        Throw(at, n, 0.16f, Mathf.RoundToInt(10 + 22 * force), 0.7f + force);
    }

    /// <summary>Claws go in somewhere the operator can see and are dragged along the wall. Where, or null if there is no wall to be seen.</summary>
    public Vector3? Tear(float force)
    {
        if (!enabled || !Find(0.1f, 0.6f, ceiling - 0.22f, out var at, out var n)) return null;
        var along = Vector3.Cross(Vector3.up, n);
        // Mostly downwards and across, and never off the wall.
        for (int k = 0; k < 24; k++)
        {
            // Over a window there is only room to go along it.
            float angle = (k < 12 ? Random.Range(-75f, -20f) : Random.Range(-14f, 9f)) * Mathf.Deg2Rad, length = Random.Range(0.55f, 1.05f) * (0.75f + 0.35f * force) * (1f - 0.05f * (k % 12));
            var way = (along * (Random.value < 0.5f ? -1f : 1f) * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * length;
            var start = at - way * 0.4f;
            var side = Vector3.Cross(n, way.normalized) * Random.Range(0.24f, 0.36f) * (k < 12 ? 1f : 0.7f);
            if (!Solid(start - side * 0.4f, 0f) || !Solid(start + side * 0.4f, 0f) || !Solid(start + way - side * 0.4f, 0f) || !Solid(start + way + side * 0.4f, 0f) || !Solid(at, 0.05f)) continue;
            if (!office.Inside(new Vector2(start.x + n.x * 0.05f, start.z + n.z * 0.05f)) || !office.Inside(new Vector2(start.x + way.x + n.x * 0.05f, start.z + way.z + n.z * 0.05f))) continue;
            int i = nextClaw;
            nextClaw = (nextClaw + 1) % Claws;
            claws[i] = new Vector4(start.x, start.y, start.z, 0.002f);
            clawWay[i] = new Vector4(way.x, way.y, way.z, 0.35f + 0.65f * Random.value);
            clawSide[i] = new Vector4(side.x, side.y, side.z, Random.value);
            clawSpeed[i] = Random.Range(1.7f, 2.6f);
            return start;
        }
        return null;
    }

    /// <summary>A blow on a door, or on whatever is nearest to it: the wall round it gives a little more.</summary>
    public void Batter(Vector3 near, float force)
    {
        if (!enabled) return;
        int i = -1;
        float best = float.MaxValue;
        for (int k = 0; k < Doors; k++)
        {
            if (((Vector3)doorOut[k]).sqrMagnitude < 0.5f) continue;
            float d = Vector3.ProjectOnPlane((Vector3)doorAt[k] - near, Vector3.up).sqrMagnitude;
            if (d < best) { best = d; i = k; }
        }
        if (i < 0) return;
        broken[i] = Mathf.Min(1f, broken[i] + 0.07f + 0.09f * force);
        Vector3 o = doorOut[i], along = Vector3.Cross(Vector3.up, o);
        for (int k = 0; k < 3; k++)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            bool over = Random.value < 0.4f;
            var at = (Vector3)doorAt[i] + along * (over ? Random.Range(-0.5f, 0.5f) : side * 0.62f) + Vector3.up * (over ? 2.3f : Random.Range(0.5f, 2.1f));
            Throw(at, o, 0.14f, Mathf.RoundToInt(5 + 9 * force), 0.8f + force);
        }
    }

    /// <summary>The voice says something else: the dust makes another figure.</summary>
    public void Figure()
    {
        dustMode.z = dustMode.x; dustMode.w = dustMode.y;
        int n = Random.Range(1, 5), m = n + Random.Range(1, 4);
        dustMode.x = n; dustMode.y = m;
        dustTurn = 0f;
    }

    /// <summary>Pieces of the wall come away and fall.</summary>
    void Throw(Vector3 at, Vector3 outward, float spread, int count, float force)
    {
        if (chips == null) return;
        for (int i = 0; i < count; i++)
        {
            var off = Vector3.ProjectOnPlane(Random.insideUnitSphere, outward) * spread;
            float size = Mathf.Lerp(0.006f, 0.05f, Mathf.Pow(Random.value, 3f));
            var from = at + off + outward * 0.03f;
            chips.Emit(new ParticleSystem.EmitParams
            {
                position = from,
                velocity = outward * Random.Range(0.4f, 2.1f) * force + off * 4f + Vector3.up * Random.Range(-0.2f, 1.1f) + Random.insideUnitSphere * 0.4f,
                startSize = size,
                // Until about when it is on the floor.
                startLifetime = Mathf.Sqrt(2f * Mathf.Max(0.2f, from.y) / 9.81f) * Random.Range(1f, 1.5f) + 0.1f,
                startColor = Color.Lerp(Color.white, new Color(0.5f, 0.47f, 0.42f), Random.value),
                rotation3D = Random.insideUnitSphere * 360f,
                angularVelocity3D = Random.insideUnitSphere * 720f,
            }, 1);
        }
    }

    // ---------------------------------------------------------------- update

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        any = false;
        for (int i = 0; i < Dents; i++)
        {
            if (dents[i].w <= 0f) continue;
            if (!Holding) dentGoal[i] = 0f;
            // In at once, out slowly, and it works a little while something leans on it.
            float want = dentGoal[i] * (1f + 0.05f * Mathf.Sin(Time.time * 2.3f + i * 1.7f));
            dents[i].w = Holding ? Mathf.Lerp(dents[i].w, want, 1f - Mathf.Exp(-22f * dt)) : Mathf.MoveTowards(dents[i].w, 0f, dt * 0.4f);
            any |= dents[i].w > 0f;
        }
        for (int i = 0; i < Claws; i++)
        {
            if (claws[i].w <= 0f) continue;
            if (Holding)
            {
                float was = claws[i].w;
                claws[i].w = Mathf.Min(1f, was + clawSpeed[i] * dt);
                if (claws[i].w > was)
                {
                    Vector3 way = clawWay[i], side = clawSide[i];
                    var n = Vector3.Cross(way.normalized, side.normalized);
                    if (Vector3.Dot(n, eye.position - (Vector3)claws[i]) < 0f) n = -n;
                    Throw((Vector3)claws[i] + way * claws[i].w, n, 0.1f, Random.Range(1, 4), 0.6f);
                }
            }
            // They close up from the end they were left at.
            else claws[i].w = Mathf.MoveTowards(claws[i].w, 0f, dt * 0.45f);
            any |= claws[i].w > 0f;
        }
        for (int i = 0; i < Doors; i++)
        {
            if (!Holding) broken[i] = 0f;
            doorAt[i].w = Holding ? Mathf.Lerp(doorAt[i].w, broken[i], 1f - Mathf.Exp(-14f * dt)) : Mathf.MoveTowards(doorAt[i].w, 0f, dt * 0.4f);
            float seep = ((Vector3)doorOut[i]).sqrMagnitude > 0.5f && Holding ? Seep * (i == 0 ? 1f : 0.72f) : 0f;
            doorOut[i].w = Mathf.MoveTowards(doorOut[i].w, seep, dt * (seep > doorOut[i].w ? 0.09f : 0.7f));
            any |= doorAt[i].w > 0.001f || doorOut[i].w > 0f;
        }
        dust = Mathf.MoveTowards(dust, Holding ? Dust : 0f, dt * 0.5f);
        gather = Mathf.Lerp(gather, Gather, 1f - Mathf.Exp(-(Gather > gather ? 9f : 0.7f) * dt));
        dustTurn = Mathf.MoveTowards(dustTurn, 1f, dt * 2.2f);
        any |= dust > 0f;

        if (paint.enabled != any) paint.enabled = any;
        if (!any) return;
        material.SetVectorArray(DentsId, dents);
        material.SetVectorArray(DentShapeId, dentShape);
        material.SetVectorArray(ClawsId, claws);
        material.SetVectorArray(ClawWayId, clawWay);
        material.SetVectorArray(ClawSideId, clawSide);
        material.SetVectorArray(DoorAtId, doorAt);
        material.SetVectorArray(DoorOutId, doorOut);
        material.SetVector(DustModeId, dustMode);
        material.SetVector(DustStateId, new Vector4(dust, Mathf.SmoothStep(0f, 1f, dustTurn), gather, 0f));
    }

    /// <summary>A place on the desktop, for something to jump from.</summary>
    public Vector3 OnDesk() => new Vector3(
        Mathf.Lerp(work.min.x, work.max.x, Random.value), work.max.y + 0.005f, Mathf.Lerp(work.min.z, work.max.z, Random.value));
}
