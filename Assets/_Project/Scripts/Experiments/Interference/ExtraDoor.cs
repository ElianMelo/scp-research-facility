using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// A door in a wall of the control room that never had one: grey, old, and ajar. It is there when the operator turns
/// round, opens a little further while it is looked at, on a corridor (the ExtraDoorway shader) with somebody at the end of it, and
/// is gone when they look back. The flashlight held on it puts out the lamp in there, and whoever stood under it, and shuts it. It comes and goes only out of view, stands only where there is bare wall with the floor clear before it,
/// and closes if it is walked up to. A room with no wall for one has a hatch in its ceiling instead: the flap hangs down, and somebody leans over the edge.
/// The leaf and its frame are made here, in the paint of the room's own doors.
/// </summary>
public class ExtraDoor : MonoBehaviour
{
    const float Jamb = 0.07f;

    Office office;
    RoomMarks marks;
    Camera eye;
    OperatorInteraction view;
    ExperimentController experiment;
    readonly List<(Vector3 foot, Vector3 inward, Vector3 up)> spots = new List<(Vector3, Vector3, Vector3)>();
    Transform door, hinge;
    float wide = 0.84f, high = 2f;
    Material hallway;
    Light spill;
    AudioSource wind;
    OperatorFlashlight torch;
    float burnt, seen, unseen, open, goal, since, nextCreak, flicker;
    int last = -1;
    bool failed, shutting, hatch;

    public bool Holding { get; set; }
    public bool Here => door != null && door.gameObject.activeSelf;
    /// <summary>How many places in this room have room for it.</summary>
    public int Places => spots.Count;

    public void Configure(ExperimentController room, Office layout, RoomMarks wall, Camera sees)
    {
        experiment = room; office = layout; marks = wall; eye = sees;
        view = eye != null ? eye.GetComponent<OperatorInteraction>() : null;
        torch = eye != null ? eye.GetComponent<OperatorFlashlight>() : null;
    }

    /// <summary>Every stretch of wall it would fit on: as wide a door as there is room for, down to one a person has to turn sideways in. Failing that, the ceiling.</summary>
    void Survey()
    {
        foreach (float w in new[] { 0.84f, 0.72f, 0.6f, 0.5f })
        {
            wide = w;
            Fit();
            if (spots.Count > 0) return;
        }
        hatch = true;
        foreach (float w in new[] { 0.74f, 0.62f, 0.52f })
        {
            wide = high = w;
            Overhead();
            if (spots.Count > 0) return;
        }
    }

    /// <summary>Beside or behind the chair, never over the desk, where the flap would hang before the monitor. It is hinged on its far side.</summary>
    void Overhead()
    {
        var home = view.HomePosition;
        float half = wide * 0.5f + Jamb;
        for (float x = -3f; x <= 3f; x += 0.15f)
            for (float z = -2.4f; z <= 1.6f; z += 0.15f)
            {
                var from = new Vector3(x - home.x, 0f, z - home.z);
                float far = from.magnitude;
                if (far < 1.05f || far > 2.6f || from.z / far > 0.5f) continue;
                if (!marks.BareCeiling(new Vector3(x, 0f, z), half, wide)) continue;
                // Square to the room.
                var away = Mathf.Abs(from.x) > Mathf.Abs(from.z) ? new Vector3(Mathf.Sign(from.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(from.z));
                var up = Vector3.Cross(Vector3.down, away);
                spots.Add((new Vector3(x, marks.Ceiling, z) - up * (high * 0.5f), Vector3.down, up));
            }
    }

    void Fit()
    {
        var plan = office.Floor;
        var walk = FindFirstObjectByType<OperatorWalk>();
        var home = view.HomePosition;
        for (int i = 0; i < plan.Length; i++)
        {
            Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
            float length = Vector2.Distance(a, b), half = wide * 0.5f + Jamb + 0.02f;
            var n = new Vector2(b.y - a.y, a.x - b.x).normalized;
            if (!office.Inside((a + b) * 0.5f + n * 0.1f)) n = -n;
            var inward = new Vector3(n.x, 0f, n.y);
            for (float x = half; x <= length - half; x += 0.12f)
            {
                var q = Vector2.Lerp(a, b, x / length);
                var foot = new Vector3(q.x, 0f, q.y);
                if (!marks.Plain(foot + Vector3.up * (high * 0.55f), inward, half, high * 0.475f, -0.12f)) continue;
                // Nothing stands before it, and the chair can see most of it.
                if (walk != null && (walk.Blocked(foot + inward * 0.25f, wide * 0.4f) || walk.Blocked(foot + inward * 0.55f, wide * 0.32f))) continue;
                if (!HallStalker.Clear(home, foot + inward * 0.2f + Vector3.up * (high * 0.85f))) continue;
                spots.Add((foot, inward, Vector3.up));
            }
        }
    }

    /// <summary>It is there, if there is a place for it that isn't looked at now.</summary>
    public bool Come()
    {
        if (Here || !Prepare()) return false;
        float best = 0f;
        int pick = -1;
        for (int i = 0; i < spots.Count; i++)
        {
            var (foot, inward, up) = spots[i];
            if (Seen(foot, inward, up, 0.06f) || Vector3.ProjectOnPlane(foot - view.Feet, Vector3.up).magnitude < (hatch ? 0.8f : 1.1f)) continue;
            // Near the edge of what they see, and not where it was the last time.
            float off = Vector3.Angle(Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up), Vector3.ProjectOnPlane(foot - eye.transform.position, Vector3.up));
            float score = 1f - Mathf.Abs(off - 70f) / 200f + Random.value * 0.35f;
            if (last >= 0 && (spots[last].foot - foot).sqrMagnitude < 0.5f) score *= 0.4f;
            if (score <= best) continue;
            best = score; pick = i;
        }
        if (pick < 0) return false;
        last = pick;
        var spot = spots[pick];
        door.SetPositionAndRotation(spot.foot + spot.inward * 0.002f, Quaternion.LookRotation(spot.inward, spot.up));
        // Hung on whichever side lets them see in past the leaf.
        door.localScale = new Vector3(!hatch && Vector3.Dot(eye.transform.position - spot.foot, door.right) > 0f ? -1f : 1f, 1f, 1f);
        hallway.SetVector("_Foot", spot.foot);
        hallway.SetVector("_In", -spot.inward);
        hallway.SetVector("_Up", spot.up);
        // It runs the way they look at it, whatever the wall says, or all they would see is its side.
        Vector3 into = -spot.inward, from = spot.foot - eye.transform.position;
        hallway.SetFloat("_Skew", hatch ? 0f : Mathf.Clamp(0.96f * Vector3.Dot(from, Vector3.Cross(spot.up, into)) / Mathf.Max(0.2f, Vector3.Dot(from, into)), -2.4f, 2.4f));
        hallway.SetFloat("_Shaft", hatch ? wide : 0f);
        hallway.SetFloat("_Stands", hatch ? Random.Range(0.2f, 0.28f) : Random.Range(4.6f, 5.4f));
        open = goal = hatch ? Random.Range(38f, 50f) : Random.Range(13f, 19f);
        seen = unseen = since = burnt = 0f;
        shutting = false;
        nextCreak = Time.time + 0.4f;
        door.gameObject.SetActive(true);
        // A latch, over there.
        OfficeAmbience.At(Middle, OfficeAudio.Latch(), 0.3f, 0.8f, 9f);
        return true;
    }

    Vector3 Middle => door.TransformPoint(0f, high * 0.55f, 0.05f);

    bool Seen(Vector3 foot, Vector3 inward, Vector3 up, float margin)
    {
        var along = Vector3.Cross(up, inward);
        // Its flap hangs into the view before the hole does.
        if (hatch && margin > 0f && OfficeAmbience.InView(foot + up * (high * 0.5f) + (along + inward) * (wide * 0.6f), margin)) return true;
        for (int x = -1; x <= 1; x++)
            for (int y = 0; y < 4; y++)
                if (OfficeAmbience.InView(foot + along * (x * (hatch ? wide * 0.5f : 0.5f)) + up * (high * (0.07f + y * 0.33f)), margin)) return true;
        return false;
    }

    void LateUpdate()
    {
        if (!Here) return;
        float dt = Time.deltaTime, t = Time.time;
        since += dt;
        var foot = door.position;
        bool looked = Seen(foot, door.forward, door.up, -0.06f), inView = looked || Seen(foot, door.forward, door.up, 0.04f);
        seen += looked ? dt : 0f;
        unseen = inView ? 0f : unseen + dt;
        // Somebody comes up to it, or it is over.
        float near = Vector3.ProjectOnPlane(foot - view.Feet, Vector3.up).magnitude;
        if (!shutting && (!Holding || near < (hatch ? 0.5f : 1.05f))) { shutting = true; goal = 0f; OfficeAmbience.At(Middle, OfficeAudio.Scrape(1), 0.25f, 0.6f, 9f); }
        bool lit = !shutting && looked && torch != null && torch.Lights(Middle, 0.2f);
        burnt = lit ? burnt + dt * torch.Level : shutting ? burnt : Mathf.Max(0f, burnt - dt * 0.6f);
        if (lit && burnt >= 1.1f)
        {
            shutting = true;
            goal = 0f;
            OfficeAmbience.At(Middle, OfficeAudio.LampPop(), 0.35f, 0.8f, 9f);
            experiment.Banished(0.06f, "There is nobody in the doorway. There is no doorway.");
        }
        if (looked && !shutting)
        {
            goal = Mathf.Min(hatch ? 94f : 47f, goal + dt * (hatch ? 9f : 6.5f));
            if (t >= nextCreak) { nextCreak = t + Random.Range(2.2f, 4f); OfficeAmbience.At(Middle, OfficeAudio.Scrape(Random.Range(0, 3)), 0.17f, Random.Range(0.5f, 0.65f), 9f); }
        }
        float was = open;
        open = Mathf.MoveTowards(open, goal, dt * (shutting ? 26f : hatch ? 8f : 5f));
        if (shutting && was > 0f && open <= 0f) OfficeAmbience.At(Middle, OfficeAudio.Latch(), 0.4f, 0.75f, 9f);
        hinge.localRotation = Quaternion.Euler(0f, open, 0f);

        flicker = Mathf.PerlinNoise(t * 9f, 0.4f) < 0.3f ? 0.25f : 0.85f + 0.3f * Mathf.PerlinNoise(t * 2.3f, 5f);
        flicker *= Mathf.Clamp01(1f - burnt / 1.1f);
        hallway.SetFloat("_Burns", flicker);
        float gap = Mathf.InverseLerp(0f, 40f, open);
        spill.intensity = 0.35f * flicker * gap;
        wind.volume = Mathf.MoveTowards(wind.volume, 0.2f * gap, dt * 0.2f);
        // Only while nobody looks: after it has been seen, or when it never was.
        if (unseen > 0.35f && (seen > 0.5f || shutting || since > 26f)) door.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- making it

    bool Prepare()
    {
        if (door != null) return spots.Count > 0;
        if (failed || office == null || marks == null || view == null || office.Doors.Length == 0) return false;
        failed = true;
        var source = Resources.Load<Material>("ExtraDoorway");
        Material steel = null, trim = null;
        foreach (var r in office.Doors[0].GetComponentsInChildren<MeshRenderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                if (m.name.EndsWith("_Frame")) trim = m;
                else if (m.name.EndsWith("_Shutter")) steel = m;
            }
        if (source == null || steel == null || trim == null) return false;
        Survey();

        door = new GameObject("ExtraDoor").transform;
        door.SetParent(transform, false);
        var frame = new Boxes();
        foreach (float s in new[] { -1f, 1f }) frame.Add(new Vector3(s * (wide + Jamb) * 0.5f, high * 0.5f, 0.03f), new Vector3(Jamb, high, 0.06f));
        frame.Add(new Vector3(0f, high + Jamb * 0.5f, 0.03f), new Vector3(wide + Jamb * 2f, Jamb, 0.06f));
        frame.Add(new Vector3(0f, 0.008f, 0.03f), new Vector3(wide, 0.016f, 0.062f));
        frame.Bake(door, "Frame", trim);

        hallway = new Material(source);
        var sheet = new Boxes();
        sheet.Sheet(new Vector3(0f, high * 0.5f, 0.004f), new Vector2(wide, high));
        sheet.Bake(door, "Hallway", hallway);

        // The leaf hangs on its left side and comes into the room.
        hinge = new GameObject("Leaf").transform;
        hinge.SetParent(door, false);
        hinge.localPosition = new Vector3(wide * 0.5f, 0f, 0.012f);
        var leaf = new Boxes();
        float half = wide * 0.5f;
        leaf.Add(new Vector3(-half, high * 0.5f + 0.006f, 0.02f), new Vector3(wide - 0.012f, high - 0.018f, 0.034f));
        // Two sunk panels, each with a moulding round it.
        foreach (var (y, tall) in hatch ? new[] { (high * 0.5f, high - 0.2f) } : new[] { (1.42f, 0.86f), (0.5f, 0.66f) })
        {
            const float thick = 0.028f;
            float across = wide - 0.24f;
            foreach (float s in new[] { -1f, 1f })
            {
                leaf.Add(new Vector3(-half + s * across * 0.5f, y, 0.041f), new Vector3(thick, tall, 0.012f));
                leaf.Add(new Vector3(-half, y + s * tall * 0.5f, 0.041f), new Vector3(across + thick, thick, 0.012f));
            }
        }
        leaf.Bake(hinge, "Panel", steel);
        var iron = new Boxes();
        float hand = Mathf.Min(1f, high * 0.52f);
        iron.Add(new Vector3(-wide + 0.07f, hand, 0.041f), new Vector3(0.05f, 0.2f, 0.012f));
        iron.Add(new Vector3(-wide + 0.07f, hand + 0.03f, 0.062f), new Vector3(0.018f, 0.018f, 0.05f));
        iron.Add(new Vector3(-wide + 0.12f, hand + 0.03f, 0.085f), new Vector3(0.12f, 0.02f, 0.016f));
        iron.Add(new Vector3(-half, high * 0.065f, 0.04f), new Vector3(wide - 0.06f, high * 0.1f, 0.008f));
        foreach (float y in new[] { 0.125f, 0.5f, 0.89f }) iron.Add(new Vector3(-0.004f, high * y, 0.036f), new Vector3(0.024f, 0.1f, 0.024f));
        iron.Bake(hinge, "Iron", trim);

        spill = new GameObject("Light_ExtraDoor").AddComponent<Light>();
        spill.transform.SetParent(door, false);
        spill.transform.localPosition = new Vector3(-0.2f, high * 0.6f, 0.35f);
        spill.type = LightType.Point;
        spill.color = new Color(1f, 0.76f, 0.44f);
        spill.range = 1.7f;
        spill.intensity = 0f;
        spill.shadows = LightShadows.None;
        spill.renderingLayerMask = 1;
        wind = OfficeAmbience.Source(new GameObject("Audio_ExtraDoor"), 1f, 7f);
        wind.transform.SetParent(door, false);
        wind.transform.localPosition = Vector3.up * (high * 0.6f);
        wind.clip = OfficeAudio.HallWind();
        wind.loop = true;
        wind.playOnAwake = true;
        wind.volume = 0f;
        wind.pitch = 0.7f;
        door.gameObject.SetActive(false);
        failed = false;
        return spots.Count > 0;
    }

    void OnDestroy()
    {
        if (hallway != null) Destroy(hallway);
    }

    /// <summary>Boxes in one mesh, their picture laid on in metres as on everything else in the room.</summary>
    sealed class Boxes
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        void Face(Vector3 c, Vector3 right, Vector3 up, Vector3 normal)
        {
            int at = v.Count;
            foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) })
            {
                var p = c + right * x + up * y;
                v.Add(p); n.Add(normal);
                uv.Add(new Vector2(Mathf.Abs(normal.x) > 0.5f ? p.z : p.x, Mathf.Abs(normal.y) > 0.5f ? p.z : p.y));
            }
            // Seen from outside, whichever way the two run.
            if (Vector3.Dot(Vector3.Cross(up, right), normal) > 0f) tris.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
            else tris.AddRange(new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
        }

        public void Add(Vector3 c, Vector3 size)
        {
            var h = size * 0.5f;
            foreach (float s in new[] { -1f, 1f })
            {
                Face(c + Vector3.right * (s * h.x), Vector3.forward * h.z, Vector3.up * h.y, Vector3.right * s);
                Face(c + Vector3.up * (s * h.y), Vector3.right * h.x, Vector3.forward * h.z, Vector3.up * s);
                Face(c + Vector3.forward * (s * h.z), Vector3.right * h.x, Vector3.up * h.y, Vector3.forward * s);
            }
        }

        public void Sheet(Vector3 c, Vector2 size) => Face(c, Vector3.right * (size.x * 0.5f), Vector3.up * (size.y * 0.5f), Vector3.forward);

        public void Bake(Transform parent, string name, Material look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.renderingLayerMask = 3u;
        }
    }
}
