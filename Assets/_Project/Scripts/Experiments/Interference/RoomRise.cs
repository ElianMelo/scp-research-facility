using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What falls upward in RoomAfflictions, besides the water on the walls (the Upward shader): drops leave the floor and
/// ring the pool on the ceiling, grit and flakes drift up, sheets of paper rise from the floor and lie against the ceiling, and the loose
/// things on the cabinets lift, turn and hang in the air. All of it comes down again when the station has been set
/// right, and every thing is put back exactly where it stood.
/// </summary>
public class RoomRise : MonoBehaviour
{
    const int Rings = 10, Sheets = 9;
    static readonly int RingsId = Shader.PropertyToID("_RiseRings");

    sealed class Adrift
    {
        public Transform thing;
        public Vector3 rest;
        public Quaternion turn;
        public float height, delay, seed, up;
        public bool sheet;
        public Vector3 drift;
    }

    Office office;
    RoomMelt melt;
    Camera eye;
    OperatorInteraction view;
    OperatorWalk walk;
    ParticleSystem drops, grit;
    Material paper;
    Texture2D typed;
    readonly List<Adrift> things = new List<Adrift>();
    readonly Vector4[] rings = new Vector4[Rings];
    readonly Queue<(float when, Vector3 at, float size)> landing = new Queue<(float, Vector3, float)>();
    int nextRing;
    float dropCharge, gritCharge, clock;
    bool loose;

    public float Amount { get; set; }
    /// <summary>It is lost: whatever is up stays there.</summary>
    public bool Lost { get; set; }

    const float Pull = 3.4f; // m/s2, upward

    public void Configure(Office layout, RoomMelt walls, Camera sees)
    {
        office = layout; melt = walls; eye = sees;
        view = eye.GetComponent<OperatorInteraction>();
        for (int i = 0; i < Rings; i++) rings[i] = new Vector4(0f, 0f, -100f, 0f);
        Shader.SetGlobalVectorArray(RingsId, rings);
        drops = melt.Dripping(Resources.Load<Material>("RisingDrop"), transform);
        if (drops != null)
        {
            var main = drops.main;
            main.gravityModifier = -Pull / 9.81f;
            main.maxParticles = 140;
        }
        grit = melt.Shedding(Resources.Load<Material>("RisingGrit"), transform);
    }

    void OnDestroy()
    {
        if (loose) OfficeAmbience.Adrift = false;
        if (paper != null) Destroy(paper);
        if (typed != null) Destroy(typed);
    }

    // ---------------------------------------------------------------- what goes up

    void Loosen()
    {
        loose = true;
        clock = 0f;
        OfficeAmbience.Adrift = true;
        things.RemoveAll(a => !a.sheet);
        if (walk == null) walk = FindFirstObjectByType<OperatorWalk>();
        var home = view.HomePosition;
        var ahead = view.HomeRotation * Vector3.forward;
        foreach (var l in office.LooseThings)
        {
            if (l.thing == null) continue;
            var p = l.thing.position;
            // Nothing hangs before the monitor.
            var to = Vector3.ProjectOnPlane(p - home, Vector3.up);
            bool before = Vector3.Angle(to, Vector3.ProjectOnPlane(ahead, Vector3.up)) < 34f && to.magnitude < 2f;
            things.Add(new Adrift
            {
                thing = l.thing, rest = p, turn = l.thing.rotation, seed = Random.value * 100f, delay = Random.Range(0.5f, 7f),
                height = before ? Random.Range(0.03f, 0.06f) : Random.Range(0.3f, 0.95f) * Mathf.Clamp01((melt.Ceiling - p.y - 0.3f) / 0.95f),
                drift = before ? Vector3.zero : new Vector3(Random.Range(-0.12f, 0.12f), 0f, Random.Range(-0.12f, 0.12f)),
            });
        }
        int sheets = 0;
        foreach (var a in things) if (a.sheet) sheets++;
        for (; sheets < Sheets; sheets++) { var a = Sheet(); if (a == null) break; things.Add(a); }
        foreach (var a in things) if (a.sheet) Lay(a);
    }

    /// <summary>A sheet goes back to the floor, somewhere it isn't seen to.</summary>
    void Lay(Adrift a)
    {
        a.thing.gameObject.SetActive(false);
        a.up = 0f;
        a.delay = Random.Range(0.5f, 14f);
        for (int k = 0; k < 24; k++)
        {
            var p = view.Feet + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.8f, 2.6f);
            if (!office.Inside(new Vector2(p.x, p.z), 0.3f) || walk != null && walk.Blocked(p, 0.12f)) continue;
            var v = eye.WorldToViewportPoint(p);
            if (v.z > 0f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f) continue;
            a.rest = new Vector3(p.x, 0.012f, p.z);
            a.turn = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            a.height = melt.Ceiling - 0.03f;
            a.drift = new Vector3(Random.Range(-0.35f, 0.35f), 0f, Random.Range(-0.35f, 0.35f));
            a.thing.SetPositionAndRotation(a.rest, a.turn);
            a.thing.gameObject.SetActive(true);
            return;
        }
        a.delay = float.MaxValue; // no room for it this time
    }

    Adrift Sheet()
    {
        if (paper == null)
        {
            var source = Resources.Load<Material>("RisingPaper");
            if (source == null) return null;
            typed = Typed();
            paper = new Material(source) { mainTexture = typed };
        }
        var go = new GameObject("RisingPaper");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = Curled(Random.Range(0.006f, 0.028f), Random.value * 6f);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = paper;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        r.renderingLayerMask = 3u;
        return new Adrift { thing = go.transform, sheet = true, seed = Random.value * 100f };
    }

    /// <summary>An A4 sheet, with a curl to it.</summary>
    static Mesh Curled(float curl, float turn)
    {
        const int n = 6;
        var v = new Vector3[n * n * 2];
        var uv = new Vector2[v.Length];
        var tris = new List<int>();
        for (int side = 0; side < 2; side++)
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f), w = y / (n - 1f), px = (u - 0.5f) * 0.21f, pz = (w - 0.5f) * 0.297f;
                    float along = px * Mathf.Cos(turn) + pz * Mathf.Sin(turn);
                    int i = side * n * n + y * n + x;
                    v[i] = new Vector3(px, along * along * curl * 55f, pz);
                    uv[i] = side == 0 ? new Vector2(u, w) : new Vector2(0.02f, 0.02f);
                    if (x == n - 1 || y == n - 1) continue;
                    if (side == 0) tris.AddRange(new[] { i, i + n, i + 1, i + 1, i + n, i + n + 1 });
                    else tris.AddRange(new[] { i, i + 1, i + n, i + 1, i + n + 1, i + n });
                }
        var m = new Mesh { name = "Sheet", vertices = v, uv = uv };
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A page of a report, typed; too small to read.</summary>
    static Texture2D Typed()
    {
        const int w = 128, h = 180;
        var t = new Texture2D(w, h, TextureFormat.RGB24, true) { name = "TypedSheet", anisoLevel = 4 };
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.74f, 0.71f, 0.62f) * (0.93f + 0.07f * Mathf.PerlinNoise(i % w * 0.07f, i / w * 0.07f));
        void Ink(int x, int y, float much) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = Color.Lerp(px[y * w + x], new Color(0.07f, 0.07f, 0.09f), much); }
        for (int x = 14; x < 74; x++) for (int y = 158; y < 163; y++) Ink(x, y, 0.85f);
        for (int line = 0; line < 22; line++)
        {
            if (line % 7 == 5) continue;
            int y = 148 - line * 6, end = Random.Range(70, 114);
            for (int x = 14; x < end; x++) if (Random.value < 0.78f) for (int k = 0; k < 2; k++) Ink(x, y + k, Random.Range(0.35f, 0.75f));
        }
        t.SetPixels(px);
        t.Apply(true, true);
        return t;
    }

    // ---------------------------------------------------------------- update

    void LateUpdate()
    {
        if (office == null || melt == null || eye == null) return;
        float dt = Time.deltaTime, t = Time.time;
        while (landing.Count > 0 && landing.Peek().when <= t)
        {
            var (_, at, size) = landing.Dequeue();
            rings[nextRing] = new Vector4(at.x, at.z, t, size);
            nextRing = (nextRing + 1) % Rings;
            Shader.SetGlobalVectorArray(RingsId, rings);
            if (Random.value < 0.18f) OfficeAmbience.At(at, OfficeAudio.Drip(Random.Range(0, 9)), 0.2f, Random.Range(1.1f, 1.4f), 8f);
        }
        if (Amount > 0.05f && !loose) Loosen();
        if (loose) Drift(dt, t);
        if (Amount <= 0.05f || Lost) return;
        clock += dt;
        dropCharge += dt * Mathf.Lerp(2f, 16f, Amount);
        for (; dropCharge >= 1f; dropCharge -= 1f) Drop(t);
        gritCharge += dt * Mathf.Lerp(3f, 14f, Amount);
        for (; gritCharge >= 1f; gritCharge -= 1f) Grit();
    }

    Vector3? Floor(float near, float far)
    {
        var way = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized;
        var p = view.Feet + way * Random.Range(near, far);
        return office.Inside(new Vector2(p.x, p.z), 0.12f) ? p : (Vector3?)null;
    }

    void Drop(float t)
    {
        if (drops == null || !(Floor(0.6f, 2.8f) is Vector3 p)) return;
        // Off the desk and the cabinets as well as off the floor.
        p.y = walk != null && walk.Blocked(p, 0f) ? Random.Range(0.78f, 0.95f) : 0.02f;
        if (melt.InTheWay(p + Vector3.up) || p.y > 0.5f && Vector3.Angle(Vector3.ProjectOnPlane(p - view.HomePosition, Vector3.up), Vector3.ProjectOnPlane(view.HomeRotation * Vector3.forward, Vector3.up)) < 30f) return;
        float seconds = Mathf.Sqrt(2f * (melt.Ceiling - p.y) / Pull), size = Random.Range(0.006f, 0.015f);
        drops.Emit(new ParticleSystem.EmitParams { position = p, velocity = Vector3.up * 0.02f, startSize = size, startLifetime = seconds, startColor = Color.white }, 1);
        landing.Enqueue((t + seconds, new Vector3(p.x, melt.Ceiling, p.z), Mathf.InverseLerp(0.004f, 0.015f, size)));
    }

    void Grit()
    {
        if (grit == null || !(Floor(0.5f, 3f) is Vector3 p)) return;
        p.y = Random.Range(0.02f, 1f);
        if (melt.InTheWay(p)) return;
        grit.Emit(new ParticleSystem.EmitParams
        {
            position = p,
            velocity = Vector3.up * Random.Range(0.12f, 0.4f) + Random.insideUnitSphere * 0.05f,
            startSize = Mathf.Lerp(0.003f, 0.02f, Mathf.Pow(Random.value, 3f)),
            startLifetime = Random.Range(4f, 8f),
            startColor = Color.Lerp(Color.white, new Color(0.5f, 0.47f, 0.42f), Random.value),
            rotation3D = Random.insideUnitSphere * 360f,
            angularVelocity3D = Random.insideUnitSphere * 120f,
        }, 1);
    }

    void Drift(float dt, float t)
    {
        bool up = Amount > 0.05f || Lost, any = false;
        foreach (var a in things)
        {
            if (a.thing == null) continue;
            float goal = up && clock > a.delay ? Mathf.Clamp01(Amount * 1.6f) : 0f;
            if (up && Lost) goal = a.up;
            // Paper is slow both ways; a mug is let go of and lands.
            a.up = Mathf.MoveTowards(a.up, goal, dt * (goal > a.up ? a.sheet ? 0.16f : 0.13f : a.sheet ? 0.22f : 0.55f));
            float rise = a.up * a.up * (3f - 2f * a.up), free = a.sheet ? Mathf.Sin(a.up * Mathf.PI) : rise;
            var at = a.rest + Vector3.up * (a.height * rise) + a.drift * rise;
            if (a.sheet)
            {
                // It slides from side to side as it goes, and lies flat against the ceiling at the end of it.
                at += new Vector3(Mathf.Sin(t * 1.3f + a.seed), 0f, Mathf.Cos(t * 1.1f + a.seed * 1.7f)) * (0.14f * free);
                var tip = Quaternion.Euler(Mathf.Sin(t * 1.6f + a.seed) * 38f * free, a.up * 110f + Mathf.Sin(t * 0.4f + a.seed) * 6f, Mathf.Cos(t * 1.25f + a.seed) * 32f * free);
                a.thing.SetPositionAndRotation(at, a.turn * tip);
                if (!up && a.up <= 0f && a.thing.gameObject.activeSelf)
                {
                    // It is only gone once it isn't looked at.
                    var v = eye.WorldToViewportPoint(a.rest);
                    if (!(v.z > 0f && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f)) a.thing.gameObject.SetActive(false);
                }
            }
            else
            {
                at += Vector3.up * (Mathf.Sin(t * 0.8f + a.seed) * 0.018f * rise);
                var tip = Quaternion.Euler(Mathf.Sin(t * 0.37f + a.seed) * 34f * rise, (Mathf.PerlinNoise(t * 0.05f, a.seed) - 0.5f) * 160f * rise, Mathf.Cos(t * 0.31f + a.seed) * 28f * rise);
                a.thing.SetPositionAndRotation(at, a.up <= 0f ? a.turn : tip * a.turn);
                any |= a.up > 0f;
            }
        }
        if (up || any) return;
        loose = false;
        OfficeAmbience.Adrift = false;
    }
}
