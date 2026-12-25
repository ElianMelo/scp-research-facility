using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static TripoMockupKit;

/// <summary>
/// The building set for the control rooms and the halls round them (OfficeLayouts puts them
/// together, one layout per experiment): walls that follow any floor plan, windows, shutter doors,
/// lamps that can fail, hall walls, floors and ceilings in metres, and the experiment room at the
/// end of the hall. Structure is made here, from boxes and quads with metre UVs and generated
/// textures (OfficeTextureBuilder); props and wall panels are the Tripo parts.
///
/// Walls are given by two points on their visible face, left then right as seen by whoever looks at
/// it, so a room's walls run clockwise seen from above.
///
/// Light: halls are lit by their own lamps on rendering layer 1 and the room by its own on the
/// default layer, so neither leaks through a wall without needing shadows. The room's shell and
/// whatever stands in the halls take both; the flashlight lights both.
/// </summary>
internal sealed class OfficeKit
{
    internal const float RoomHeight = 2.6f, HallHeight = 2.75f, Thick = 0.14f;
    internal const uint RoomLayer = 1u, HallLayer = 2u, Both = 3u;
    const string MaterialDir = "Assets/_Project/Materials/Office";

    /// <summary>What a layout is made of and lit by.</summary>
    internal class Style
    {
        public string id, wallRole;
        public Color hallWall = new Color(0.34f, 0.38f, 0.32f), hallDado = new Color(0.2f, 0.23f, 0.19f), hallFloor = new Color(0.34f, 0.35f, 0.33f), hallCeiling = new Color(0.3f, 0.31f, 0.28f);
        public Color roomSill = new Color(0.36f, 0.39f, 0.33f), frame = new Color(0.27f, 0.285f, 0.26f), shutter = new Color(0.36f, 0.35f, 0.31f), stripe = new Color(0.62f, 0.46f, 0.08f);
        public Color lamp = new Color(0.86f, 1f, 0.86f);
        public string hallTexture = "Office_Metal";
        public float wet = 0.75f, gloss = 1f;
    }

    /// <summary>The layout being built, for the interference rig and the scene builder that come after it.</summary>
    internal static OfficeKit Current;

    internal readonly Transform control, root;
    internal readonly RenderTexture feed;
    internal readonly Style style;
    internal readonly List<HallLamp> lamps = new List<HallLamp>();
    internal readonly List<OfficeDoor> doors = new List<OfficeDoor>();
    internal readonly List<OfficeGlass> panes = new List<OfficeGlass>();
    internal readonly List<Office.Loose> loose = new List<Office.Loose>();
    internal readonly List<Light> spills = new List<Light>();
    internal readonly List<int> spillLamps = new List<int>();
    internal readonly List<Vector3> strikes = new List<Vector3>();
    internal readonly List<Office.Route> routes = new List<Office.Route>();
    internal ChamberWindow chamber;
    internal Transform fan;
    /// <summary>The top of the filing cabinet, for what stands on it.</summary>
    internal float fileTop;
    internal string title = "CONTROL ROOM", panelPlace = "behind you";
    internal Vector3 behind = new Vector3(0.2f, 0f, -1.5f);
    // The wall that takes the subject's shadow, the lamp that throws it, and the walls that can run.
    internal Vector3 wallFoot, wallAlong, wallOut, shadowLamp;
    internal Vector4 wallArea;
    internal Vector3[] melt;
    internal float shadowIntensity = 5f;

    internal readonly Material hallWall, hallDado, hallFloor, hallCeiling, sill, frame, shutter, stripe, black, rubber, roomCeiling, tube, shaft, glass, pipe, roomFloor;
    readonly Pile shell = new Pile { proud = 0.0006f }, hall = new Pile(), hallBare = new Pile();

    internal OfficeKit(Transform controlRoom, RenderTexture picture, Style look)
    {
        Current = this;
        control = controlRoom; feed = picture; style = look;
        root = new GameObject("Office").transform;
        root.SetParent(control, false);
        if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Office");
        string id = look.id;
        hallWall = Lit(id + "_HallWall", look.hallTexture, look.hallWall, 0.1f, 0.7f * look.gloss, 0.45f);
        hallDado = Lit(id + "_HallDado", look.hallTexture, look.hallDado, 0.1f, 0.85f * look.gloss, 0.45f);
        hallFloor = Lit(id + "_HallFloor", "Office_Concrete", look.hallFloor, 0.05f, look.wet, 0.4f);
        hallCeiling = Lit(id + "_HallCeiling", "Office_Ceiling", look.hallCeiling, 0.1f, 0.5f, 0.5f);
        roomCeiling = Lit(id + "_RoomCeiling", "Office_Ceiling", look.hallCeiling * 1.25f, 0.1f, 0.4f, 0.5f);
        roomFloor = Lit(id + "_RoomFloor", "Office_Concrete", look.hallFloor * 1.05f, 0.05f, 0.55f, 0.5f);
        sill = Lit(id + "_Sill", "Office_Metal", look.roomSill, 0.12f, 0.75f, 0.6f);
        frame = Lit(id + "_Frame", "Office_Metal", look.frame, 0.3f, 0.7f, 0.9f);
        shutter = Lit(id + "_Shutter", "Office_Metal", look.shutter, 0.45f, 0.85f, 0.8f);
        stripe = Lit("Stripe", "Office_Metal", look.stripe, 0.2f, 0.6f, 0.8f);
        black = Lit("Black", "Office_Metal", new Color(0.05f, 0.05f, 0.05f), 0.3f, 0.5f, 0.8f);
        rubber = Lit("Rubber", null, new Color(0.03f, 0.03f, 0.03f), 0f, 0.35f, 1f);
        pipe = Lit(id + "_Pipe", "Office_Metal", Color.Lerp(look.hallDado, new Color(0.3f, 0.2f, 0.13f), 0.45f), 0.7f, 0.9f, 0.7f);
        tube = Unlit(id + "_Tube", look.lamp);
        shaft = Shaded("LightShaft", "SCP/Office/LightShaft", m => m.SetFloat("_Strength", 0.05f));
        glass = Shaded(id + "_Glass", "SCP/Office/Glass", m =>
        {
            m.SetTexture("_MaskTex", OfficeTextureBuilder.Load("Office_Glass"));
            m.SetTexture("_PrintTex", OfficeTextureBuilder.Load("Office_Prints"));
            m.SetFloat("_Gloss", 2200f);
        });
    }

    // ---------------------------------------------------------------- materials

    static Material Asset(string name, Shader shader)
    {
        var path = $"{MaterialDir}/Office_{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        return mat;
    }

    static Material Lit(string name, string texture, Color colour, float metallic, float smooth, float tilesPerMetre)
    {
        var mat = Asset(name, Shader.Find("Universal Render Pipeline/Lit"));
        colour.a = 1f;
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smooth);
        if (texture != null)
        {
            mat.SetTexture("_BaseMap", OfficeTextureBuilder.Load(texture));
            mat.SetTexture("_BumpMap", OfficeTextureBuilder.Load(texture + "_N"));
            mat.SetTextureScale("_BaseMap", Vector2.one * tilesPerMetre);
            mat.SetFloat("_BumpScale", 0.7f);
            mat.EnableKeyword("_NORMALMAP");
            // The texture's alpha is where it is worn shiny.
            mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Unlit(string name, Color colour)
    {
        var mat = Asset(name, Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", colour);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material Shaded(string name, string shader, System.Action<Material> setup)
    {
        var found = Shader.Find(shader);
        if (found == null) { log.Add("Shader not found: " + shader); found = Shader.Find("Universal Render Pipeline/Unlit"); }
        var mat = Asset(name, found);
        if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", VfxTextureBuilder.Generate().noise);
        setup(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- meshes

    /// <summary>Boxes, quads and pipes gathered by material, with UVs in metres, baked to one mesh each.</summary>
    internal sealed class Pile
    {
        sealed class Part
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector4> t = new List<Vector4>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> tri = new List<int>();
        }

        readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();
        /// <summary>How far all its slats stand out past those of another pile that end on the same plane.</summary>
        public float proud;

        Part Of(Material m)
        {
            if (!parts.TryGetValue(m, out var p)) parts[m] = p = new Part();
            return p;
        }

        /// <summary>A rectangle seen from the front: its centre, which way is right and up on it, and its size.</summary>
        public void Face(Material m, Vector3 centre, Vector3 right, Vector3 up, float width, float height)
        {
            var p = Of(m);
            var n = -Vector3.Cross(right, up);
            int k = p.v.Count;
            foreach (var (x, y) in new[] { (-0.5f, -0.5f), (-0.5f, 0.5f), (0.5f, 0.5f), (0.5f, -0.5f) })
            {
                var at = centre + right * (x * width) + up * (y * height);
                p.v.Add(at);
                p.n.Add(n);
                p.t.Add(new Vector4(right.x, right.y, right.z, -1f));
                p.uv.Add(new Vector2(Vector3.Dot(at, right), Vector3.Dot(at, up)));
            }
            p.tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }

        public void Box(Material m, Vector3 centre, Vector3 size, Quaternion rot)
        {
            Vector3 x = rot * Vector3.right, y = rot * Vector3.up, z = rot * Vector3.forward;
            var h = size * 0.5f;
            Face(m, centre - z * h.z, x, y, size.x, size.y);
            Face(m, centre + z * h.z, -x, y, size.x, size.y);
            Face(m, centre + x * h.x, z, y, size.z, size.y);
            Face(m, centre - x * h.x, -z, y, size.z, size.y);
            Face(m, centre + y * h.y, x, z, size.x, size.z);
            Face(m, centre - y * h.y, x, -z, size.x, size.z);
        }

        /// <summary>A round bar from one point to another.</summary>
        public void Bar(Material m, Vector3 from, Vector3 to, float radius, int sides = 10)
        {
            var p = Of(m);
            var along = (to - from).normalized;
            var side = Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.Cross(Vector3.up, along).normalized;
            var other = Vector3.Cross(along, side);
            float length = Vector3.Distance(from, to);
            int k = p.v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                var n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                var t = -side * Mathf.Sin(a) + other * Mathf.Cos(a);
                foreach (var (at, v) in new[] { (from, 0f), (to, length) })
                {
                    p.v.Add(at + n * radius);
                    p.n.Add(n);
                    p.t.Add(new Vector4(t.x, t.y, t.z, 1f));
                    p.uv.Add(new Vector2(a * radius, v));
                }
            }
            for (int i = 0; i < sides; i++)
            {
                int a = k + i * 2;
                p.tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
        }

        /// <summary>A flat triangle fan, for floors and ceilings (points clockwise from above).</summary>
        public void Slab(Material m, IList<Vector3> points, bool faceUp)
        {
            var p = Of(m);
            var c = points.Aggregate(Vector3.zero, (s, q) => s + q) / points.Count;
            int k = p.v.Count;
            foreach (var q in new[] { c }.Concat(points)) Flat(p, q, faceUp);
            for (int i = 0; i < points.Count; i++)
            {
                int a = k + 1 + i, b = k + 1 + (i + 1) % points.Count;
                p.tri.AddRange(faceUp ? new[] { k, a, b } : new[] { k, b, a });
            }
        }

        static void Flat(Part p, Vector3 at, bool up)
        {
            p.v.Add(at);
            p.n.Add(up ? Vector3.up : Vector3.down);
            p.t.Add(new Vector4(1f, 0f, 0f, up ? -1f : 1f));
            p.uv.Add(new Vector2(at.x, at.z));
        }

        /// <summary>A flat rectangle with a hole in it: the hall's floor round the room's.</summary>
        public void Ring(Material m, IList<Vector2> hole, Rect outside, float y)
        {
            var p = Of(m);
            var c = hole.Aggregate(Vector2.zero, (s, q) => s + q) / hole.Count;
            var corners = new[] { outside.min, new Vector2(outside.xMin, outside.yMax), outside.max, new Vector2(outside.xMax, outside.yMin) };
            float Angle(Vector2 q) => Mathf.Atan2(q.x - c.x, q.y - c.y);
            var angles = hole.Concat(corners).Select(Angle).OrderBy(a => a).ToList();
            int k = p.v.Count;
            foreach (var a in angles)
            {
                var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                var near = c + d * Reach(c, d, hole);
                var far = c + d * Reach(c, d, corners);
                Flat(p, new Vector3(near.x, y, near.y), true);
                Flat(p, new Vector3(far.x, y, far.y), true);
            }
            for (int i = 0; i < angles.Count; i++)
            {
                int a = k + i * 2, b = k + (i + 1) % angles.Count * 2;
                p.tri.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }
        }

        static float Reach(Vector2 from, Vector2 d, IList<Vector2> polygon)
        {
            float best = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i], e = polygon[(i + 1) % polygon.Count] - a, w = a - from;
                float det = d.x * -e.y + e.x * d.y;
                if (Mathf.Abs(det) < 1e-7f) continue;
                float t = (w.x * -e.y + e.x * w.y) / det, s = (d.x * w.y - w.x * d.y) / det;
                if (t > 0f && s > -1e-4f && s < 1.0001f) best = Mathf.Max(best, t);
            }
            return best;
        }

        public void Bake(Transform parent, string name, uint layers, bool solid, ShadowCastingMode shadows = ShadowCastingMode.On)
        {
            foreach (var pair in parts)
            {
                var part = pair.Value;
                var mesh = new Mesh { name = name, indexFormat = part.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(part.v);
                mesh.SetNormals(part.n);
                mesh.SetTangents(part.t);
                mesh.SetUVs(0, part.uv);
                mesh.SetTriangles(part.tri, 0);
                mesh.RecalculateBounds();
                var go = new GameObject($"{name}_{pair.Key.name.Replace("Office_", "")}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = pair.Key;
                r.renderingLayerMask = layers;
                r.shadowCastingMode = shadows;
                if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            parts.Clear();
        }
    }

    // ---------------------------------------------------------------- walls

    /// <summary>A wall's line on the floor: a to b, left to right as seen by whoever looks at it.</summary>
    internal readonly struct Line
    {
        public readonly Vector3 a, b, along, into, outward;
        public readonly float length, yaw;
        public readonly Quaternion rot;

        public Line(Vector2 left, Vector2 right, float y = 0f)
        {
            a = new Vector3(left.x, y, left.y);
            b = new Vector3(right.x, y, right.y);
            along = (b - a).normalized;
            length = Vector3.Distance(a, b);
            yaw = Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg;
            rot = Quaternion.Euler(0f, yaw, 0f);
            // Into the wall, away from whoever looks at it; and back out towards them.
            into = rot * Vector3.forward;
            outward = -into;
        }

        /// <summary>A point on the wall's face: metres along it and up it.</summary>
        public Vector3 At(float x, float y, float proud = 0f) => a + along * x + Vector3.up * y + outward * proud;
        /// <summary>The same with x a fraction of its length.</summary>
        public Vector3 On(float f, float y, float proud = 0f) => At(f * length, y, proud);
    }

    static void Slat(Pile pile, Material m, in Line w, float x0, float x1, float y0, float y1, float front, float back)
    {
        // front and back: how far its faces stand from the wall's face, out of it (positive) or into it.
        pile.Box(m, w.At((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (front - back) * 0.5f), new Vector3(x1 - x0, y1 - y0, front + back) + Vector3.one * (2f * (pile.proud + Over(m))), w.rot);
    }

    /// <summary>
    /// How far a slat of this material stands out past the others on every side. A wall, the frame on it and the paint
    /// on that often end on one plane, as in the reveal of a doorway, where they would flicker through each other.
    /// </summary>
    static float Over(Material m) => m == Current.stripe ? 0.0036f : m == Current.black ? 0.0024f : m == Current.frame ? 0.0012f : 0f;

    /// <summary>A solid wall of the room: the layout's Tripo panels inside, hall wall on its other side.</summary>
    internal Line Solid(Vector2 a, Vector2 b)
    {
        var w = new Line(a, b);
        int before = root.childCount;
        PanelWall(root, style.wallRole, w.a, w.b, RoomHeight, w.yaw);
        for (int i = before; i < root.childCount; i++) SetLayers(root.GetChild(i).gameObject, RoomLayer);
        Slat(shell, hallWall, w, 0f, w.length, 0f, HallHeight, -0.045f, Thick);
        Slat(shell, frame, w, 0f, w.length, 0f, 0.1f, 0.02f, Thick + 0.012f);
        Slat(shell, frame, w, 0f, w.length, RoomHeight - 0.09f, RoomHeight, 0.025f, 0f);
        strikes.Add(w.On(0.5f, 1.4f));
        return w;
    }

    /// <summary>
    /// A window: a low wall with a ledge, a frame with mullions, and one pane of glass across it all.
    /// The bars keep out of the middle, where the view down the hall goes. Returns its index among the
    /// room's panes.
    /// </summary>
    internal int Window(Vector2 a, Vector2 b, float bottom = 0.95f, float top = 2.25f, int bays = 2, float bar = 0.05f, float dirt = 0.85f)
    {
        var w = new Line(a, b);
        Slat(shell, sill, w, 0f, w.length, 0f, bottom, 0f, Thick);
        Slat(shell, frame, w, 0f, w.length, 0f, 0.12f, 0.02f, Thick + 0.012f);
        Slat(shell, sill, w, 0f, w.length, top, HallHeight, 0f, Thick);
        // Ribs on the low wall, a riveted band under the ledge.
        int ribs = Mathf.Max(2, Mathf.RoundToInt(w.length / 0.55f));
        for (int i = 0; i <= ribs; i++)
        {
            float x = Mathf.Lerp(0.03f, w.length - 0.03f, i / (float)ribs);
            Slat(shell, frame, w, x - 0.02f, x + 0.02f, 0.12f, bottom - 0.08f, 0.012f, Thick + 0.01f);
        }
        Slat(shell, frame, w, 0f, w.length, bottom - 0.08f, bottom - 0.035f, 0.02f, Thick + 0.02f);
        // Ledge, head, jambs, mullions, and one transom high up.
        Slat(shell, frame, w, 0f, w.length, bottom - 0.035f, bottom + 0.02f, 0.09f, Thick + 0.05f);
        Slat(shell, frame, w, 0f, w.length, top - 0.05f, top + 0.03f, 0.03f, Thick + 0.02f);
        for (int i = 0; i <= bays; i++)
        {
            float x = Mathf.Lerp(bar * 0.5f, w.length - bar * 0.5f, i / (float)bays);
            Slat(shell, frame, w, x - bar * 0.5f, x + bar * 0.5f, bottom, top, 0.012f, Thick * 0.85f);
        }
        strikes.Add(w.On(0.5f, bottom * 0.6f));
        return Pane(w, bar, w.length - bar, bottom + 0.02f, top - 0.05f, bays, dirt);
    }

    int Pane(in Line w, float x0, float x1, float y0, float y1, int bays, float dirt)
    {
        float width = x1 - x0, height = y1 - y0;
        var corner = w.At(x0, y0, -Thick * 0.45f);
        var go = new GameObject("Glass" + panes.Count);
        go.transform.SetParent(root, false);
        go.transform.position = corner;
        go.AddComponent<MeshFilter>().sharedMesh = GlassMesh(w, width, height, bays);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = glass;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.renderingLayerMask = Both;
        var pane = go.AddComponent<OfficeGlass>();
        pane.Configure(corner, w.along, new Vector2(width, height), w.outward, dirt);
        panes.Add(pane);
        return panes.Count - 1;
    }

    static Mesh GlassMesh(in Line w, float width, float height, int bays)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv1 = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i < bays; i++)
        {
            float x0 = width * i / bays, x1 = width * (i + 1) / bays;
            int k = v.Count;
            foreach (var (x, y, p) in new[] { (x0, 0f, new Vector2(0, 0)), (x0, height, new Vector2(0, 1)), (x1, height, new Vector2(1, 1)), (x1, 0f, new Vector2(1, 0)) })
            {
                v.Add(w.along * x + Vector3.up * y);
                n.Add(w.outward);
                uv.Add(new Vector2(x, y));
                uv1.Add(p);
            }
            tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        var mesh = new Mesh { name = "Glass" };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv1); mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// A doorway with its steel shutter: 0.94 m wide, 2.1 m high, in the middle of its stretch of
    /// wall. The button and its lamp go on the wall beside it (buttonSide -1 left, +1 right).
    /// </summary>
    internal OfficeDoor Door(Vector2 a, Vector2 b, string label, int buttonSide)
    {
        const float open = 0.94f, high = 2.08f;
        var w = new Line(a, b);
        // The opening a little off centre: the button needs the wider side.
        float mid = w.length * 0.5f - buttonSide * 0.06f, x0 = mid - open * 0.5f, x1 = mid + open * 0.5f;
        foreach (var (l, r) in new[] { (0f, x0), (x1, w.length) })
        {
            Slat(shell, sill, w, l, r, 0f, HallHeight, 0f, Thick);
            Slat(shell, frame, w, l, r, 0f, 0.12f, 0.02f, Thick + 0.012f);
        }
        // The header is a housing the shutter rolls up into.
        Slat(shell, sill, w, x0, x1, high, HallHeight, 0f, Thick);
        Slat(shell, frame, w, x0 - 0.1f, x1 + 0.1f, high, high + 0.3f, 0.07f, Thick + 0.07f);
        foreach (var x in new[] { x0, x1 })
        {
            float s = x == x0 ? -1f : 1f;
            Slat(shell, frame, w, Mathf.Min(x, x + s * 0.1f), Mathf.Max(x, x + s * 0.1f), 0f, high, 0.045f, Thick + 0.045f);
            // Hazard bands up both jambs, inside and out.
            for (float y = 0.16f; y < high - 0.1f; y += 0.24f)
                Slat(shell, stripe, w, Mathf.Min(x, x + s * 0.05f), Mathf.Max(x, x + s * 0.05f), y, y + 0.12f, 0.049f, Thick + 0.049f);
        }
        Slat(shell, black, w, x0, x1, 0f, 0.022f, 0.06f, Thick + 0.06f);

        var holder = new GameObject("Door_" + label).transform;
        holder.SetParent(root, false);
        holder.SetPositionAndRotation(w.At(mid, 0f, -Thick * 0.5f), w.rot);
        var panel = new GameObject("Shutter").transform;
        panel.SetParent(holder, false);
        var slats = new Pile();
        for (int i = 0; i < 23; i++)
        {
            float y = 0.12f + i * 0.086f;
            slats.Box(shutter, new Vector3(0f, y + 0.043f, 0f), new Vector3(open + 0.05f, 0.074f, 0.034f), Quaternion.Euler(7f, 0f, 0f));
        }
        slats.Box(frame, new Vector3(0f, 0.06f, 0f), new Vector3(open + 0.04f, 0.12f, 0.07f), Quaternion.identity);
        for (int i = 0; i < 5; i++) slats.Box(stripe, new Vector3(-0.38f + i * 0.19f, 0.06f, 0f), new Vector3(0.09f, 0.07f, 0.076f), Quaternion.identity);
        slats.Bake(panel, "Slats", Both, false);
        var block = panel.gameObject.AddComponent<BoxCollider>();
        block.center = new Vector3(0f, 1.05f, 0f);
        block.size = new Vector3(open, 2.1f, 0.05f);

        var door = holder.gameObject.AddComponent<OfficeDoor>();
        door.Configure(label, panel, 2.02f, w.At(mid, 0f, -0.5f));
        int index = doors.Count;
        doors.Add(door);

        // The button in a box on the wall beside it, at the height of a light switch.
        float bx = buttonSide < 0 ? 0.15f : w.length - 0.15f;
        Slat(shell, frame, w, bx - 0.075f, bx + 0.075f, 1.1f, 1.38f, 0.085f, 0f);
        Slat(shell, stripe, w, bx - 0.06f, bx + 0.06f, 1.115f, 1.135f, 0.088f, 0f);
        shell.Bar(pipe, w.At(bx, 1.38f, 0.04f), w.At(bx, RoomHeight, 0.04f), 0.013f, 8);
        var housing = Spawn("ButtonHousing", control, Vector3.zero);
        housing.name = "DoorHousing" + index;
        OnWall(housing, w.At(bx, 1.21f, 0.085f), w.yaw, 0.03f);
        var cap = Spawn("ButtonCap", control, Vector3.zero);
        cap.name = "DoorCap" + index;
        cap.GetComponent<Renderer>().sharedMaterial = ControlKit.KeyPlastic(new Color(0.05f, 0.27f, 0.09f));
        OnFace(cap, housing, 0.5f, 0.5f, 0.012f);
        return door;
    }

    /// <summary>A post on a corner of the room, covering where two walls meet at an angle.</summary>
    internal void Post(Vector2 corner, float radius = 0.095f)
    {
        shell.Bar(frame, new Vector3(corner.x, 0f, corner.y), new Vector3(corner.x, HallHeight, corner.y), radius, 14);
    }

    Vector2[] floorPlan = new Vector2[0];

    /// <summary>The room's floor, in the layout's Tripo tiles (they run under the walls), and its ceiling.</summary>
    internal void RoomShell(IList<Vector2> plan, string floorRole, float tile)
    {
        var b = new Rect(plan.Min(p => p.x), plan.Min(p => p.y), 0f, 0f) { xMax = plan.Max(p => p.x), yMax = plan.Max(p => p.y) };
        int before = root.childCount;
        TileFloor(root, floorRole, new Vector3(b.center.x, 0f, b.center.y), b.width, b.height, tile);
        for (int i = before; i < root.childCount; i++) SetLayers(root.GetChild(i).gameObject, RoomLayer);
        // Under the hollows of the tiles as well, which go down to 3 cm.
        shell.Slab(roomFloor, plan.Select(p => new Vector3(p.x, -0.045f, p.y)).ToList(), true);
        // A little wider than the walls' faces, to close against them.
        var c = plan.Aggregate(Vector2.zero, (s, q) => s + q) / plan.Count;
        var lid = plan.Select(p => p + (p - c).normalized * 0.04f).ToList();
        shell.Slab(roomCeiling, lid.Select(p => new Vector3(p.x, RoomHeight, p.y)).ToList(), false);
        shell.Slab(black, lid.Select(p => new Vector3(p.x, RoomHeight + 0.02f, p.y)).ToList(), true);
        foreach (var p in plan) Post(p);
        floorPlan = plan.ToArray();
    }

    /// <summary>The hall's floor round the room and its ceiling over everything.</summary>
    internal void HallShell(IList<Vector2> plan, Rect area)
    {
        // Just over the room's tiles, which run out under the walls.
        hall.Ring(hallFloor, plan, area, 0.012f);
        var corners = new[] { area.min, new Vector2(area.xMin, area.yMax), area.max, new Vector2(area.xMax, area.yMin) };
        hall.Slab(hallCeiling, corners.Select(p => new Vector3(p.x, HallHeight, p.y)).ToList(), false);
    }

    /// <summary>Hall walls along a run of points, left to right as seen from the hall.</summary>
    internal void HallRun(params Vector2[] points)
    {
        for (int i = 0; i + 1 < points.Length; i++) HallWall(points[i], points[i + 1]);
    }

    internal Line HallWall(Vector2 a, Vector2 b, float bottom = 0f, float top = HallHeight, float pipes = 1f)
    {
        var w = new Line(a, b, bottom);
        float h = top - bottom;
        Slat(hall, hallWall, w, 0f, w.length, 1.02f, h, 0f, 0.12f);
        Slat(hall, hallDado, w, 0f, w.length, 0f, 1.02f, 0.012f, 0.12f);
        Slat(hall, frame, w, 0f, w.length, 0f, 0.15f, 0.03f, 0f);
        Slat(hall, frame, w, 0f, w.length, 0.99f, 1.06f, 0.035f, 0f);
        int ribs = Mathf.Max(1, Mathf.RoundToInt(w.length / 1.3f));
        for (int i = 0; i <= ribs; i++)
        {
            float x = w.length * i / ribs;
            Slat(hall, frame, w, Mathf.Max(0f, x - 0.035f), Mathf.Min(w.length, x + 0.035f), 0f, h, 0.022f, 0f);
        }
        if (pipes > 0f && w.length > 0.8f)
        {
            hall.Bar(pipe, w.At(0f, 2.46f, 0.09f), w.At(w.length, 2.46f, 0.09f), 0.045f);
            hall.Bar(pipe, w.At(0f, 2.34f, 0.07f), w.At(w.length, 2.34f, 0.07f), 0.025f, 8);
            for (float x = 0.4f; x < w.length; x += 1.3f) Slat(hall, frame, w, x - 0.02f, x + 0.02f, 2.28f, 2.53f, 0.15f, 0f);
        }
        return w;
    }

    /// <summary>A window between two halls: dirty glass in a steel frame. Nothing is done to it.</summary>
    internal void HallWindow(Vector2 a, Vector2 b, float bottom, float top, int bays)
    {
        var w = new Line(a, b);
        Slat(hall, hallDado, w, 0f, w.length, 0f, bottom, 0f, 0.12f);
        Slat(hall, hallWall, w, 0f, w.length, top, HallHeight, 0f, 0.12f);
        Slat(hall, frame, w, 0f, w.length, 0f, 0.15f, 0.03f, 0.15f);
        Slat(hall, frame, w, 0f, w.length, bottom - 0.04f, bottom + 0.03f, 0.06f, 0.18f);
        Slat(hall, frame, w, 0f, w.length, top - 0.05f, top + 0.03f, 0.03f, 0.15f);
        for (int i = 0; i <= bays; i++)
        {
            float x = Mathf.Lerp(0.03f, w.length - 0.03f, i / (float)bays);
            Slat(hall, frame, w, x - 0.03f, x + 0.03f, bottom, top, 0.02f, 0.14f);
        }
        var go = new GameObject("HallGlass");
        go.transform.SetParent(root, false);
        go.transform.position = w.At(0f, bottom, -0.06f);
        go.AddComponent<MeshFilter>().sharedMesh = GlassMesh(w, w.length, top - bottom, bays);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = glass;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.renderingLayerMask = Both;
    }

    // ---------------------------------------------------------------- the chemical hall's metalwork

    /// <summary>A steel walkway in the air, its deck at the room's floor level, with railings along either side.</summary>
    internal void Catwalk(Vector2 from, Vector2 to, float width, bool leftRail = true, bool rightRail = true)
    {
        Vector3 a = new Vector3(from.x, 0f, from.y), b = new Vector3(to.x, 0f, to.y), along = (b - a).normalized;
        var side = new Vector3(along.z, 0f, -along.x);
        var turn = Quaternion.LookRotation(along);
        float length = Vector3.Distance(a, b);
        hallBare.Box(shutter, (a + b) * 0.5f + Vector3.down * 0.015f, new Vector3(width - 0.1f, 0.03f, length), turn);
        for (float z = 0.15f; z < length; z += 0.3f) hallBare.Box(frame, a + along * z + Vector3.up * 0.004f, new Vector3(width - 0.12f, 0.014f, 0.035f), turn);
        foreach (var s in new[] { -1f, 1f })
        {
            var edge = side * (s * width * 0.5f);
            hallBare.Box(frame, (a + b) * 0.5f + edge + Vector3.down * 0.06f, new Vector3(0.07f, 0.2f, length), turn);
            if (s < 0f ? !leftRail : !rightRail) continue;
            foreach (var y in new[] { 0.55f, 1.02f }) hallBare.Bar(pipe, a + edge + Vector3.up * y, b + edge + Vector3.up * y, 0.02f, 8);
            int posts = Mathf.Max(1, Mathf.RoundToInt(length / 1.2f));
            for (int i = 0; i <= posts; i++)
            {
                var foot = Vector3.Lerp(a, b, i / (float)posts) + edge;
                hallBare.Bar(pipe, foot, foot + Vector3.up * 1.02f, 0.02f, 8);
            }
        }
        // Hangers and struts, so it doesn't float.
        for (float z = 0.5f; z < length; z += 2.4f)
            hallBare.Box(frame, a + along * z + Vector3.down * 0.12f, new Vector3(width, 0.1f, 0.08f), turn);
    }

    /// <summary>A storage tank standing on the hall's floor, banded and piped.</summary>
    internal void Tank(float x, float z, float radius, float bottom, float top, Material skin)
    {
        hall.Bar(skin, new Vector3(x, bottom, z), new Vector3(x, top, z), radius, 32);
        var rim = Enumerable.Range(0, 32).Select(i => new Vector3(x + Mathf.Sin(i * Mathf.PI / 16f) * radius, top, z + Mathf.Cos(i * Mathf.PI / 16f) * radius)).ToList();
        hall.Slab(skin, rim, true);
        for (float y = bottom + 0.6f; y < top; y += 1.25f) hall.Bar(frame, new Vector3(x, y, z), new Vector3(x, y + 0.09f, z), radius + 0.03f, 32);
        hall.Bar(pipe, new Vector3(x + radius * 0.4f, top - 0.05f, z), new Vector3(x + radius * 0.4f, 5f, z), 0.09f, 12);
    }

    /// <summary>A curtain on a rail: a zigzag of cloth, seen from both sides.</summary>
    internal void Curtain(Vector2 from, Vector2 to, float bottom, float top, Material cloth)
    {
        Vector3 a = new Vector3(from.x, 0f, from.y), b = new Vector3(to.x, 0f, to.y), along = (b - a).normalized;
        var side = new Vector3(along.z, 0f, -along.x);
        int folds = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.075f));
        Vector3 Fold(int i) => Vector3.Lerp(a, b, i / (float)folds) + side * ((i % 2 == 0 ? 1f : -1f) * (0.022f + 0.012f * Mathf.Sin(i * 1.7f)));
        for (int i = 0; i < folds; i++)
        {
            Vector3 p = Fold(i), q = Fold(i + 1), right = (q - p).normalized;
            var centre = (p + q) * 0.5f + Vector3.up * ((bottom + top) * 0.5f);
            hallBare.Face(cloth, centre, right, Vector3.up, Vector3.Distance(p, q), top - bottom);
            hallBare.Face(cloth, centre, -right, Vector3.up, Vector3.Distance(p, q), top - bottom);
        }
        hallBare.Bar(frame, a + Vector3.up * (top + 0.02f), b + Vector3.up * (top + 0.02f), 0.014f, 8);
    }

    internal Material Cloth(string name, Color colour) => Lit(name, "Office_Concrete", colour, 0f, 0.1f, 0.6f);

    /// <summary>A side cabinet beside the desk, under a window, its front to the seat.</summary>
    internal GameObject SideCabinet(float x, float z, float yaw, bool drawers = true)
    {
        var cabinet = Spawn(drawers ? "SideCabinet" : "SideCabinetPlain", control, Vector3.zero);
        ControlKit.PaintLikeDesk(cabinet, style.id);
        cabinet.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
        Surface(cabinet);
        return cabinet;
    }

    /// <summary>Puts something on top of a cabinet, at metres from the middle of it along its front and back into it.</summary>
    internal GameObject OnTop(string role, GameObject cabinet, float x, float back, float yaw, string name = null)
    {
        var item = Spawn(role, control, Vector3.zero);
        if (item == null || cabinet == null) return item;
        if (name != null) item.name = name;
        var top = cabinet.GetComponent<MeshCollider>();
        var b = BoundsOf(cabinet);
        var p = b.center + cabinet.transform.right * x + cabinet.transform.forward * back;
        return DropOnto(item, top, U(b, p.x), V(b, p.z), false, cabinet.transform.eulerAngles.y + yaw) ? item : null;
    }

    internal Pile Hall => hall;
    internal Pile Shell => shell;
    /// <summary>Hall pieces with nothing to bump into (railings, grating).</summary>
    internal Pile HallBare => hallBare;

    // ---------------------------------------------------------------- lamps

    /// <summary>
    /// A hall lamp: strip light on the ceiling, or a bulb on a cord if it hangs. It lights only the
    /// halls. A shadowed one costs more: keep them to where something will stand under one.
    /// </summary>
    internal int Lamp(Vector3 at, float yaw, float intensity, float wear, bool shadows = false, bool hangs = false, Color? colour = null, float angle = 128f, float range = 7f, float shaftHeight = 2.4f, float cordTop = HallHeight)
    {
        var c = colour ?? style.lamp;
        var holder = new GameObject("Hall_Lamp" + lamps.Count).transform;
        holder.SetParent(root, false);
        holder.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        Transform cord = null;
        Renderer bulb;
        var moving = holder;
        var fixture = new Pile();
        if (hangs)
        {
            cord = new GameObject("Cord").transform;
            cord.SetParent(holder, false);
            moving = cord;
            // Up to whatever ceiling there is, and down its own swinging cord.
            if (cordTop > at.y + 0.02f) hallBare.Bar(rubber, at, new Vector3(at.x, cordTop, at.z), 0.008f, 6);
            fixture.Bar(rubber, Vector3.zero, new Vector3(0f, -0.55f, 0f), 0.008f, 6);
            // A shallow enamel shade.
            for (int i = 0; i < 12; i++)
            {
                var turn = Quaternion.Euler(0f, i * 30f, 0f);
                fixture.Box(frame, new Vector3(0f, -0.6f, 0f) + turn * new Vector3(0f, 0f, 0.1f), new Vector3(0.095f, 0.012f, 0.2f), turn * Quaternion.Euler(28f, 0f, 0f));
            }
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.name = "Bulb";
            ball.transform.SetParent(cord, false);
            ball.transform.localPosition = new Vector3(0f, -0.64f, 0f);
            ball.transform.localScale = Vector3.one * 0.075f;
            bulb = ball.GetComponent<Renderer>();
        }
        else
        {
            fixture.Box(frame, new Vector3(0f, -0.03f, 0f), new Vector3(1.25f, 0.06f, 0.2f), Quaternion.identity);
            foreach (var x in new[] { -0.6f, 0.6f }) fixture.Box(frame, new Vector3(x, -0.075f, 0f), new Vector3(0.05f, 0.07f, 0.17f), Quaternion.identity);
            var tubes = new Pile();
            foreach (var z in new[] { -0.045f, 0.045f }) tubes.Bar(tube, new Vector3(-0.58f, -0.085f, z), new Vector3(0.58f, -0.085f, z), 0.019f, 8);
            tubes.Bake(moving, "Tubes", Both, false, ShadowCastingMode.Off);
            bulb = moving.GetComponentsInChildren<Renderer>().Last();
        }
        fixture.Bake(moving, "Fixture", Both, false, ShadowCastingMode.Off);
        bulb.sharedMaterial = tube;
        bulb.shadowCastingMode = ShadowCastingMode.Off;

        float drop = hangs ? 0.66f : 0.11f;
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(moving, false);
        light.transform.localPosition = new Vector3(0f, -drop, 0f);
        light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.45f;
        light.range = range;
        light.color = c;
        light.intensity = intensity;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        OnLayers(light, HallLayer);
        if (shadows) ShadowTier(light, 1);

        var cone = ShaftMesh(hangs ? 0.12f : 0.62f, hangs ? 0.12f : 0.1f, hangs ? 1.15f : 1.35f, hangs ? 1.15f : 0.85f, shaftHeight - drop);
        var beam = new GameObject("Shaft");
        beam.transform.SetParent(moving, false);
        beam.transform.localPosition = new Vector3(0f, -drop, 0f);
        beam.AddComponent<MeshFilter>().sharedMesh = cone;
        var br = beam.AddComponent<MeshRenderer>();
        br.sharedMaterial = shaft;
        br.shadowCastingMode = ShadowCastingMode.Off;
        br.receiveShadows = false;

        var lamp = holder.gameObject.AddComponent<HallLamp>();
        lamp.Configure(light, bulb, br, wear, c, cord);
        lamps.Add(lamp);
        return lamps.Count - 1;
    }

    /// <summary>An open cone from an oval at the lamp to a wider oval below it.</summary>
    static Mesh ShaftMesh(float x0, float z0, float x1, float z1, float height)
    {
        const int sides = 28, rows = 6;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides, k = j / (float)rows;
                float x = Mathf.Lerp(x0, x1, k), z = Mathf.Lerp(z0, z1, k);
                v.Add(new Vector3(Mathf.Cos(a) * x, -k * height, Mathf.Sin(a) * z));
                n.Add(new Vector3(Mathf.Cos(a) / Mathf.Max(x, 0.01f), 0.25f, Mathf.Sin(a) / Mathf.Max(z, 0.01f)).normalized);
                uv.Add(new Vector2(i / (float)sides, k));
            }
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < sides; i++)
            {
                int a = j * (sides + 1) + i, b = a + sides + 1;
                tri.AddRange(new[] { a, a + 1, b + 1, a, b + 1, b });
            }
        var mesh = new Mesh { name = "Shaft" };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The light of a hall lamp coming in through a window: a shadowed spot at the lamp that lights
    /// only the room, so the mullions and whatever stands at the glass throw their shadows across it.
    /// </summary>
    internal void Spill(int lamp, int pane, float intensity, float angle = 70f)
    {
        var from = lamps[lamp].GetComponentInChildren<Light>().transform.position;
        // OfficeGlass keeps its frame private to the scene; the mesh gives the same centre.
        var to = panes[pane].GetComponent<Renderer>().bounds.center;
        var light = new GameObject("Hall_Spill" + spills.Count).AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.6f;
        light.range = Vector3.Distance(from, to) + 4f;
        light.color = style.lamp;
        light.intensity = intensity;
        light.shadows = LightShadows.Soft;
        light.shadowNearPlane = 0.4f;
        OnLayers(light, RoomLayer);
        ShadowTier(light, 1);
        spills.Add(light);
        spillLamps.Add(lamp);
    }

    internal static void OnLayers(Light light, uint layers)
    {
        light.renderingLayerMask = (int)layers;
        light.GetUniversalAdditionalLightData().renderingLayers = layers;
    }

    /// <summary>Shadow resolution: 0 low, 1 medium, 2 high (URP asset tiers).</summary>
    internal static void ShadowTier(Light light, int tier)
    {
        var data = light.GetUniversalAdditionalLightData();
        var so = new SerializedObject(data);
        var p = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
        if (p != null) { p.intValue = tier; so.ApplyModifiedPropertiesWithoutUndo(); }
    }

    internal static void SetLayers(GameObject go, uint layers)
    {
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = layers;
    }

    /// <summary>A small steady light of its own (an exit sign, a panel), on the halls or in the room.</summary>
    internal Light Glow(string name, Vector3 at, Color colour, float intensity, float range, uint layers)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.position = at;
        light.type = LightType.Point;
        light.color = colour;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        OnLayers(light, layers);
        return light;
    }

    // ---------------------------------------------------------------- props

    /// <summary>A Tripo part against a wall of the hall or the room, by the wall's own line.</summary>
    internal GameObject Hang(string role, in Line w, float x, float y, uint layers, float proud = 0f)
    {
        var go = Spawn(role, root, Vector3.zero);
        if (go == null) return null;
        WallMount(go, w.At(x, y, proud), w.yaw);
        SetLayers(go, layers);
        return go;
    }

    internal GameObject Stand(string role, Vector3 at, float yaw, uint layers)
    {
        var go = Spawn(role, root, at, yaw);
        SetLayers(go, layers);
        return go;
    }

    internal void Shifts(GameObject go, Vector3 by, float turn)
    {
        if (go != null) loose.Add(new Office.Loose { thing = go.transform, shift = by, turn = turn });
    }

    /// <summary>
    /// Sets a front-facing panel part on an upright face turned any way:
    /// its front faces out, its top points up; point is on the face, the part's centre goes there.
    /// </summary>
    internal static void OnWall(GameObject item, Vector3 point, float yaw, float proud)
    {
        if (item == null) return;
        var turn = Quaternion.Euler(0f, yaw, 0f);
        item.transform.rotation = turn * Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(90, 0, 0);
        var mb = item.GetComponent<MeshFilter>().sharedMesh.bounds;
        var frontCentre = item.transform.TransformPoint(new Vector3(mb.center.x, mb.center.y, mb.min.z)) - item.transform.position;
        float depth = Depth(item);
        float lift = proud > 0 ? Mathf.Min(proud, depth) : depth;
        item.transform.position = point - frontCentre + turn * Vector3.back * lift;
    }

    /// <summary>
    /// The place of the countermeasure station on a wall away from the desk, under a hooded lamp so that it
    /// can be found in the dark. StationKit puts the machine there once the room's protocol is known
    /// (ExperimentSceneBuilder.AddInterference), its front to its own -Z. On a nail beside it, on the side given (-1 left,
    /// 1 right), hangs the notice that says what to do when something happens in the room (PaperBoard).
    /// </summary>
    internal void Countermeasures(in Line w, float x, float y, int side = -1, float proud = 0.002f)
    {
        var notice = Spawn("PaperBoard", control, Vector3.zero);
        notice.name = "AnomalyNotice";
        float beside = x + side * (StationKit.HalfWidth + 0.055f + ControlKit.BoardWide * 0.5f);
        notice.transform.SetPositionAndRotation(w.At(beside, y + 0.05f, proud), Quaternion.Euler(0f, w.yaw, 0f) * Quaternion.Euler(0f, 0f, side * 0.9f) * Quaternion.Euler(-90f, 0f, 0f));
        shell.Bar(pipe, w.At(beside, y + 0.05f + ControlKit.BoardLong * 0.5f + 0.004f), w.At(beside, y + 0.05f + ControlKit.BoardLong * 0.5f + 0.006f, proud + 0.018f), 0.0035f, 8);
        const float half = StationKit.HalfWidth, up = StationKit.HalfHeight;
        var place = new GameObject("CountermeasureStation").transform;
        place.SetParent(control, false);
        place.SetPositionAndRotation(w.At(x, y), Quaternion.Euler(0f, w.yaw, 0f));
        // The hood, with stripes on its lip.
        Slat(shell, frame, w, x - half - 0.02f, x + half + 0.02f, y + up + 0.052f, y + up + 0.072f, 0.17f, 0f);
        Slat(shell, frame, w, x - half - 0.02f, x + half + 0.02f, y + up + 0.03f, y + up + 0.072f, 0.176f, -0.166f);
        for (int i = 0; i < 13; i++) Slat(shell, stripe, w, x - half + i * 0.0775f, x - half + 0.04f + i * 0.0775f, y + up + 0.036f, y + up + 0.066f, 0.178f, -0.17f);
        foreach (int s in new[] { -1, 1 }) Slat(shell, frame, w, x + s * (half + 0.014f) - 0.005f, x + s * (half + 0.014f) + 0.005f, y + up - 0.02f, y + up + 0.06f, 0.12f, 0f);
        Slat(shell, black, w, x - 0.23f, x + 0.23f, y + up + 0.084f, y + up + 0.132f, 0.03f, 0f);
        Written(w, "COUNTERMEASURES", x, y + up + 0.108f, 0.03f, 0.034f, ControlKit.Chalk);
        // Its lamp, under the hood.
        GlowKit.Tube(control, "HoodLamp", w.At(x - 0.2f, y + up + 0.044f, 0.135f), w.At(x + 0.2f, y + up + 0.044f, 0.135f), 0.006f, new Color(1f, 0.58f, 0.28f));
        foreach (int s in new[] { -1, 1 }) Glow("Light_CmPanel", w.At(x + s * 0.24f, y + up + 0.02f, 0.26f), new Color(1f, 0.66f, 0.42f), 0.04f, 0.85f, RoomLayer);
        // Runs of conduit up to the ceiling.
        shell.Bar(pipe, w.At(x + 0.36f, y + up + 0.07f, 0.04f), w.At(x + 0.36f, RoomHeight, 0.04f), 0.02f, 8);
        shell.Bar(pipe, w.At(x - 0.36f, y + up + 0.07f, 0.04f), w.At(x - 0.36f, RoomHeight, 0.04f), 0.014f, 8);
        shell.Bar(pipe, w.At(x - 0.31f, y + up + 0.07f, 0.03f), w.At(x - 0.31f, RoomHeight, 0.03f), 0.009f, 8);
    }

    /// <summary>Stencilled lettering, em metres high, on something proud metres out of a wall of the room.</summary>
    void Written(in Line w, string text, float x, float y, float proud, float em, Color colour)
    {
        var letters = ControlKit.Letters(control, text, Vector3.zero, Quaternion.identity, em, colour, 0.5f);
        letters.name = "Stencil";
        letters.transform.SetPositionAndRotation(w.At(x, y, proud + 0.0015f), Quaternion.Euler(0f, w.yaw, 0f));
        SetLayers(letters.gameObject, RoomLayer);
    }

    /// <summary>The hall lights' breaker, on the wall: a fuse box with its door gone (BreakerBlade, its lever, is the control).</summary>
    internal void Breaker(in Line w, float x, float y)
    {
        var box = Spawn("BreakerBox", control, Vector3.zero);
        box.name = "BreakerBase";
        float half = Height(box) * 0.5f;
        WallMount(box, w.At(x, y - half), w.yaw);
        var blade = Spawn("BreakerLever", control, Vector3.zero);
        blade.name = "BreakerBlade";
        // The store pack's box has a pin to hang its lever on; the Tripo knife switch stands in front of its plate.
        var hinge = box.transform.Find("Hinge");
        if (hinge != null) blade.transform.SetPositionAndRotation(hinge.position, hinge.rotation);
        else WallMount(blade, w.At(x, y - 0.17f, Depth(box)), w.yaw);
        shell.Bar(pipe, w.At(x - 0.09f, y + half - 0.02f, 0.04f), w.At(x - 0.09f, RoomHeight, 0.04f), 0.02f, 8);
        shell.Bar(pipe, w.At(x - 0.03f, y + half - 0.02f, 0.04f), w.At(x - 0.03f, RoomHeight, 0.04f), 0.013f, 8);
        Slat(shell, stripe, w, x - 0.2f, x + 0.2f, y + half + 0.04f, y + half + 0.08f, 0.02f, 0f);
        Slat(shell, frame, w, x - 0.15f, x + 0.15f, y - half - 0.085f, y - half - 0.03f, 0.012f, 0f);
        Written(w, "HALL LIGHTS", x, y - half - 0.0575f, 0.012f, 0.03f, ControlKit.Chalk);
        GlowKit.Tube(control, "BreakerLamp", w.At(x - 0.13f, y + half + 0.06f, 0.036f), w.At(x + 0.13f, y + half + 0.06f, 0.036f), 0.007f, new Color(0.45f, 1f, 0.6f));
        Glow("Light_Breaker", w.At(x, y + half + 0.05f, 0.3f), new Color(0.6f, 1f, 0.7f), 0.045f, 1f, RoomLayer);
    }

    /// <summary>
    /// The desk fan: a wire cage, blades on a motor, a weighted foot. The blades' transform turns on
    /// its Z (OfficeAmbience spins it, and stops it when something is near).
    /// </summary>
    internal void Fan(Vector3 at, float yaw)
    {
        var holder = new GameObject("DeskFan").transform;
        holder.SetParent(root, false);
        holder.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        var body = new Pile();
        body.Bar(frame, new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0.03f, 0.02f), 0.085f, 18);
        body.Face(frame, new Vector3(0f, 0.03f, 0.02f), Vector3.right, Vector3.forward, 0.12f, 0.12f);
        body.Bar(pipe, new Vector3(0f, 0.02f, 0.03f), new Vector3(0f, 0.2f, 0.05f), 0.011f, 8);
        body.Bar(frame, new Vector3(0f, 0.24f, 0.015f), new Vector3(0f, 0.24f, 0.12f), 0.042f, 14);
        // The cage: rings and spokes, front and back.
        foreach (var (z, bulge) in new[] { (-0.055f, -0.02f), (0.03f, 0.012f) })
        {
            foreach (var (r, k) in new[] { (0.155f, 0f), (0.1f, 0.6f), (0.045f, 1f) })
                for (int i = 0; i < 22; i++)
                {
                    float a = i * Mathf.PI * 2f / 22f, b = (i + 1) * Mathf.PI * 2f / 22f;
                    body.Bar(shutter, new Vector3(Mathf.Cos(a) * r, 0.24f + Mathf.Sin(a) * r, z + bulge * k), new Vector3(Mathf.Cos(b) * r, 0.24f + Mathf.Sin(b) * r, z + bulge * k), k == 0f ? 0.004f : 0.0018f, 5);
                }
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI * 2f / 18f;
                body.Bar(shutter, new Vector3(Mathf.Cos(a) * 0.045f, 0.24f + Mathf.Sin(a) * 0.045f, z + bulge), new Vector3(Mathf.Cos(a) * 0.155f, 0.24f + Mathf.Sin(a) * 0.155f, z), 0.0016f, 4);
            }
        }
        body.Bake(holder, "Body", RoomLayer, false);
        fan = new GameObject("Blades").transform;
        fan.SetParent(holder, false);
        fan.localPosition = new Vector3(0f, 0.24f, -0.015f);
        var blades = new Pile();
        for (int i = 0; i < 4; i++)
        {
            var turn = Quaternion.Euler(0f, 0f, i * 90f);
            blades.Box(sill, turn * new Vector3(0.078f, 0f, 0f), new Vector3(0.115f, 0.075f, 0.003f), turn * Quaternion.Euler(24f, 0f, 0f));
        }
        blades.Bar(frame, new Vector3(0f, 0f, -0.018f), new Vector3(0f, 0f, 0.02f), 0.024f, 12);
        blades.Bake(fan, "Blades", RoomLayer, false);
    }

    // ---------------------------------------------------------------- the experiment room

    /// <summary>
    /// The experiment room as the halls see it: a steel cell standing at the end of the hall, five
    /// sided, its thick window glowing with what goes on inside, a door beside it, a beacon on top.
    /// centre is the foot of its front, dir the way from the operator to it.
    /// </summary>
    internal void Cell(Vector3 centre, Vector3 dir, float width = 2.5f, float height = 2.62f, float glassHeight = 1.55f, float glassFoot = 0.72f, float foot = 0f)
    {
        dir.y = 0f;
        dir.Normalize();
        var side = new Vector3(dir.z, 0f, -dir.x); // to the right, seen from the front
        Vector2 P(Vector3 v) => new Vector2(v.x, v.z);
        var left = centre - side * width * 0.5f;
        var right = centre + side * width * 0.5f;
        var backLeft = left - side * 1.0f + dir * 1.15f;
        var backRight = right + side * 1.0f + dir * 1.15f;
        var front = new Line(P(left), P(right), foot);
        float gw = width - 0.44f;
        float g0 = 0.22f, g1 = 0.22f + gw, y0 = glassFoot, y1 = glassFoot + glassHeight;
        Slat(hall, shutter, front, 0f, width, 0f, y0, 0f, 0.25f);
        Slat(hall, shutter, front, 0f, width, y1, height, 0f, 0.25f);
        Slat(hall, shutter, front, 0f, g0, y0, y1, 0f, 0.25f);
        Slat(hall, shutter, front, g1, width, y0, y1, 0f, 0.25f);
        // A heavy bolted frame round the glass, and a guard across its foot.
        Slat(hall, frame, front, g0 - 0.09f, g1 + 0.09f, y1, y1 + 0.1f, 0.09f, 0f);
        Slat(hall, frame, front, g0 - 0.09f, g1 + 0.09f, y0 - 0.1f, y0, 0.12f, 0f);
        Slat(hall, frame, front, g0 - 0.09f, g0, y0, y1, 0.09f, 0f);
        Slat(hall, frame, front, g1, g1 + 0.09f, y0, y1, 0.09f, 0f);
        for (int i = 1; i < 3; i++) { float x = Mathf.Lerp(g0, g1, i / 3f); Slat(hall, frame, front, x - 0.025f, x + 0.025f, y0, y1, 0.05f, 0f); }
        for (int i = 0; i < 12; i++)
        {
            float x = Mathf.Lerp(0.1f, width - 0.1f, i / 11f);
            Slat(hall, stripe, front, x - 0.055f, x + 0.055f, y0 - 0.36f, y0 - 0.24f, 0.006f, 0f);
        }
        Slat(hall, frame, front, 0f, width, 0f, 0.18f, 0.05f, 0f);
        foreach (var (a, b) in new[] { (backLeft, left), (right, backRight) })
        {
            var w = new Line(P(a), P(b), foot);
            Slat(hall, shutter, w, 0f, w.length, 0f, height, 0f, 0.2f);
            Slat(hall, frame, w, 0f, w.length, 0f, 0.18f, 0.05f, 0f);
            Slat(hall, frame, w, 0f, w.length, height - 0.14f, height, 0.05f, 0f);
            for (float y = 0.6f; y < height - 0.3f; y += 0.55f) Slat(hall, frame, w, 0f, w.length, y, y + 0.05f, 0.03f, 0f);
        }
        foreach (var p in new[] { left, right }) hall.Bar(frame, p + Vector3.up * foot, p + Vector3.up * (foot + height), 0.11f, 12);
        Slat(hall, frame, front, -0.05f, width + 0.05f, height - 0.1f, height + 0.06f, 0.1f, 0.3f);

        var holder = new GameObject("ExperimentCell").transform;
        holder.SetParent(root, false);
        // The window itself: 0..1 UVs, facing the hall.
        var pane = new GameObject("CellWindow");
        pane.transform.SetParent(holder, false);
        pane.transform.SetPositionAndRotation(front.At((g0 + g1) * 0.5f, (y0 + y1) * 0.5f, -0.08f), front.rot);
        pane.transform.localScale = new Vector3(gw, y1 - y0, 1f);
        pane.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var glassy = pane.AddComponent<MeshRenderer>();
        glassy.sharedMaterial = Shaded(style.id + "_ChamberGlass", "SCP/Office/ChamberGlass", m =>
        {
            m.SetTexture("_FeedTex", feed);
            m.SetTexture("_MaskTex", OfficeTextureBuilder.Load("Office_Glass"));
            m.SetFloat("_Aspect", gw / (y1 - y0));
            m.SetFloat("_Intensity", 13f);
        });
        glassy.shadowCastingMode = ShadowCastingMode.Off;

        var spill = new GameObject("Light_CellSpill").AddComponent<Light>();
        spill.transform.SetParent(holder, false);
        var eye = new Vector3(0f, 1f, -0.4f);
        var from = front.At(width * 0.5f, (y0 + y1) * 0.5f + 0.25f, -0.02f);
        spill.transform.SetPositionAndRotation(from, Quaternion.LookRotation(eye - from));
        spill.type = LightType.Spot;
        spill.spotAngle = 105f;
        spill.innerSpotAngle = 40f;
        spill.range = 13f;
        spill.intensity = 14f;
        spill.shadows = LightShadows.Soft;
        spill.shadowNearPlane = 0.3f;
        OnLayers(spill, HallLayer);
        ShadowTier(spill, 1);

        // The beacon over it.
        var top = front.At(width * 0.5f, height + 0.05f, -0.02f);
        var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(dome.GetComponent<Collider>());
        dome.name = "BeaconLens";
        dome.transform.SetParent(holder, false);
        dome.transform.position = foot + height > HallHeight - 0.1f ? front.At(0.12f, y1 - 0.08f, 0.09f) : top + Vector3.up * 0.06f;
        dome.transform.localScale = Vector3.one * 0.15f;
        var lens = dome.GetComponent<Renderer>();
        lens.sharedMaterial = Unlit("Beacon", new Color(0.1f, 0.01f, 0.01f));
        lens.shadowCastingMode = ShadowCastingMode.Off;
        var beacon = new GameObject("Light_CellBeacon").AddComponent<Light>();
        beacon.transform.SetParent(holder, false);
        beacon.transform.position = dome.transform.position - dir * 0.12f;
        beacon.type = LightType.Spot;
        beacon.spotAngle = 75f;
        beacon.innerSpotAngle = 25f;
        beacon.range = 9f;
        beacon.color = new Color(1f, 0.12f, 0.05f);
        beacon.intensity = 16f;
        beacon.shadows = LightShadows.None;
        OnLayers(beacon, HallLayer);

        chamber = holder.gameObject.AddComponent<ChamberWindow>();
        chamber.ConfigureScene(glassy, spill, beacon, lens);
    }

    // ---------------------------------------------------------------- finishing

    internal void Route(string name, params Office.Spot[] spots) => routes.Add(new Office.Route { name = name, spots = spots });

    internal static Office.Spot At(Office.Place place, float x, float z, int lamp = -1, int pane = -1, int door = -1, bool walk = true, float ceiling = HallHeight - 0.02f, float y = 0.012f) =>
        new Office.Spot { place = place, point = new Vector3(x, y, z), lamp = lamp, pane = pane, door = door, walk = walk, ceiling = ceiling };

    /// <summary>Which wall takes the subject's shadow, and where the lamp that throws it hangs.</summary>
    internal void ShadowWall(in Line w, float from, float to, float low, float high, Vector3 lamp, float intensity = 5f)
    {
        wallFoot = w.a;
        wallAlong = w.along;
        wallOut = w.outward;
        wallArea = new Vector4(from, to, low, high);
        shadowLamp = lamp;
        shadowIntensity = intensity;
    }

    /// <summary>
    /// What the wet floors, the glass of the instruments and the bare metal reflect: the rooms
    /// themselves, taken from the seat, instead of a sky that isn't there. Office renders it when the
    /// room loads and again when the halls go dark or light up. It needs Realtime Reflection Probes in
    /// the project's quality settings: without them it is never rendered, and everything that shines
    /// has Unity's blue sky in it.
    /// </summary>
    ReflectionProbe Reflections()
    {
        var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(root, false);
        probe.transform.position = new Vector3(0f, 1.75f, -0.75f);
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.resolution = 128;
        probe.size = new Vector3(40f, 14f, 50f);
        probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
        probe.backgroundColor = Color.black;
        probe.nearClipPlane = 0.1f;
        probe.farClipPlane = 25f;
        probe.shadowDistance = 0f;
        // More than there is: the corners behind the chair have hardly any other light.
        probe.intensity = 1.3f;
        return probe;
    }

    internal Office Bake()
    {
        shell.Bake(root, "Shell", Both, true);
        hall.Bake(root, "Halls", HallLayer, true);
        hallBare.Bake(root, "Halls", HallLayer, false);
        var office = root.gameObject.AddComponent<Office>();
        office.Configure(title, lamps.ToArray(), doors.ToArray(), panes.ToArray(), chamber, routes.ToArray(), behind, loose.ToArray(), fan, spills.ToArray(), spillLamps.ToArray(), Reflections());
        office.ConfigureFloor(floorPlan);
        office.ConfigureEffects(wallFoot, wallAlong, wallOut, wallArea, strikes.ToArray(), panelPlace);
        return office;
    }
}
