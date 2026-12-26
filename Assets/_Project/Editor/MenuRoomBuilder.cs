using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static TripoMockupKit;

/// <summary>
/// The room of the main menu (MainMenuBuilder calls it): one long wall of an office at Site-19, seen from the front.
/// From the left: a desk with an old television and what somebody left beside it; a window on a dark hall with one of
/// the subjects in it; the case board over the desk with the SCP files; and the mainframe with the research grid on its
/// monitor. The menu's camera has a station in front of each (MenuCamera).
/// The wall stands at z 0 and faces -Z; right is +X; sizes in metres.
/// </summary>
internal static class MenuRoomBuilder
{
    const string Dir = "Assets/_Project/Models/Menu", MatDir = "Assets/_Project/Materials/Menu";
    /// <summary>Turns what the ShapeBuilder lays flat to stand against the wall: its top to the viewer, its length up.</summary>
    static readonly Quaternion Stand = Quaternion.Euler(-90f, 0f, 0f);
    /// <summary>Lays a leaf that hangs on the wall on a desk, its top away from the reader.</summary>
    static Quaternion Lying(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);

    const float DeskTop = 0.76f, TvX = -1.2f, TvYaw = -14f, WindowLeft = -0.36f, WindowRight = 0.98f, WindowFoot = 1.12f, WindowTop = 2.1f;
    const float BoardX = 2.95f, BoardY = 1.62f, MachineX = 5.85f;
    const float West = -5f, East = 9.5f, Ceiling = 2.95f, Front = -4.5f;

    static Transform root;
    static ScpFileTheme theme;
    static Texture[] stills;

    static readonly Color Ink = new Color(0.075f, 0.065f, 0.055f), Marker = new Color(0.1f, 0.12f, 0.26f), RedInk = new Color(0.46f, 0.04f, 0.03f);

    internal static void Build(ScpFileTheme fileTheme, Texture[] pairings)
    {
        theme = fileTheme;
        stills = pairings;
        ControlKit.Folder(Dir);
        ControlKit.Folder(MatDir);
        Begin();
        root = new GameObject("MenuRoom").transform;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.03f, 0.036f, 0.036f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        // No sky in the glass and the metal: there is none down here.
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;

        Shell();
        var guest = Hall();
        var television = Television();
        StillLife();
        var board = Board();
        FileDesk();
        var monitor = Mainframe();
        Lights();

        var eyes = Eyes(television, monitor);
        var sound = new GameObject("MenuRoomSound").AddComponent<MenuRoomSound>();
        sound.transform.SetParent(root, false);
        var window = new GameObject("WindowEar").transform;
        window.SetParent(root, false);
        window.position = new Vector3((WindowLeft + WindowRight) * 0.5f, 1.6f, 0.2f);
        sound.Configure(window, television.transform, monitor.transform);

        var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
        menu.Configure(eyes, television, monitor, board, guest, stills);
        if (log.Count > 0) Debug.LogWarning("Menu room: " + string.Join("; ", log.Distinct()));
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- materials

    static Material Wall => ControlKit.Mat("Menu_Wall", new Color(0.36f, 0.38f, 0.33f), 0f, 0.5f, "Office_Concrete", 0.42f, 0.8f);
    static Material Dado => ControlKit.Mat("Menu_Dado", new Color(0.1f, 0.155f, 0.125f), 0.1f, 0.75f, "Office_Enamel", 0.8f, 0.8f);
    static Material Floor => ControlKit.Mat("Menu_Floor", new Color(0.2f, 0.19f, 0.165f), 0.05f, 0.7f, "Office_Concrete", 0.5f, 0.7f);
    static Material Roof => ControlKit.Mat("Menu_Ceiling", new Color(0.25f, 0.26f, 0.23f), 0f, 0.4f, "Office_Ceiling", 0.5f, 0.6f);
    static Material Wood => ControlKit.Mat("Menu_Wood", new Color(0.15f, 0.078f, 0.04f), 0f, 0.72f, "Office_Wear", 2.2f, 0.9f);
    static Material Linoleum => ControlKit.Mat("Menu_Linoleum", new Color(0.115f, 0.075f, 0.05f), 0f, 0.62f, "Office_Wear", 1.4f, 0.8f);
    static Material DeskPaint => ControlKit.Mat("Menu_Desk", new Color(0.2f, 0.235f, 0.205f), 0.12f, 0.8f, "Office_Enamel", 1.2f, 0.8f);
    static Material Casing => ControlKit.Mat("Menu_Television", new Color(0.235f, 0.27f, 0.235f), 0.12f, 0.86f, "Office_Enamel", 1.5f, 0.8f);
    static Material Machine => ControlKit.Mat("Menu_Machine", new Color(0.23f, 0.25f, 0.235f), 0.15f, 0.82f, "Office_Enamel", 1.1f, 0.8f);
    static Material CorkSheet => ControlKit.Mat("Menu_Cork", new Color(0.8f, 0.76f, 0.7f), 0f, 0.4f, "Office_Cork", 1f, 0.8f);
    static Material HallWall => ControlKit.Mat("Menu_HallWall", new Color(0.24f, 0.29f, 0.28f), 0.05f, 0.75f, "Office_Metal", 0.5f, 0.8f);
    static Material HallFloor => ControlKit.Mat("Menu_HallFloor", new Color(0.15f, 0.165f, 0.16f), 0.05f, 0.92f, "Office_Concrete", 0.4f, 0.6f);
    static Material PinRed => ControlKit.Mat("Menu_PinRed", new Color(0.62f, 0.03f, 0.02f), 0f, 0.86f, "Office_Wear", 5f, 0.3f);
    static Material Lamp(string name, Color colour) => ControlKit.Mat("Menu_Lamp" + name, colour * 0.5f, 0f, 0.7f, "Office_Wear", 5f, 0.2f, 5f);

    static Material Asset(string name, string shader)
    {
        string path = $"{MatDir}/Menu_{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = Shader.Find(shader);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>A picture on paper or card, lit like anything else in the room. Cut: its own outline is cut out of it.</summary>
    static Material Print(string name, Texture picture, Color tone, float smooth = 0.15f, bool cut = false)
    {
        var mat = Asset(name, "Universal Render Pipeline/Lit");
        mat.SetTexture("_BaseMap", picture);
        mat.SetColor("_BaseColor", tone);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", smooth);
        mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.SetFloat("_AlphaClip", cut ? 1f : 0f);
        mat.SetFloat("_Cutoff", 0.45f);
        if (cut) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
        mat.renderQueue = cut ? (int)RenderQueue.AlphaTest : -1;
        return mat;
    }

    /// <summary>Ink on whatever is behind it: only the picture's alpha, in one colour, lit by the room.</summary>
    static Material Stamped(string name, Texture picture, Color ink)
    {
        var mat = Asset(name, "Universal Render Pipeline/Lit");
        mat.SetTexture("_BaseMap", picture);
        mat.SetColor("_BaseColor", ink);
        mat.SetFloat("_Smoothness", 0f);
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        // URP works these out again whenever it checks the material: say it its way, or the file changes back and forth.
        mat.SetFloat("_BlendModePreserveSpecular", 0f);
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.SetFloat("_QueueOffset", -10f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent - 10;
        return mat;
    }

    // ---------------------------------------------------------------- making things

    static GameObject Make(string name, ShapeBuilder shape, Transform parent, Vector3 local, float yaw = 0f)
    {
        var go = new GameObject(name);
        ControlKit.Fill(go, Dir, "Menu_" + name, shape);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    static Mesh Keep(Mesh mesh, string name)
    {
        string path = $"{Dir}/Menu_{name}.asset";
        mesh.name = "Menu_" + name;
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, old);
        Object.DestroyImmediate(mesh);
        return old;
    }

    static readonly Dictionary<string, Mesh> leaves = new Dictionary<string, Mesh>();

    /// <summary>
    /// A sheet that hangs from the middle of its top edge, facing -Z. Its lower corners come away from the wall by curl,
    /// one a little more than the other. on: which part of a larger sheet it is stuck to, so that it bends with that.
    /// </summary>
    static Mesh LeafMesh(float w, float h, float curl, Rect uv, Rect on)
    {
        string name = $"Leaf_{w * 1000f:0}x{h * 1000f:0}_{curl * 1000f:0}_{uv.x * 1000f:0}_{uv.y * 1000f:0}_{uv.width * 1000f:0}_{uv.height * 1000f:0}_{on.x * 100f:0}_{on.y * 100f:0}";
        if (leaves.TryGetValue(name, out var known) && known != null) return known;
        int nx = curl > 0f ? 16 : 1, ny = curl > 0f ? 16 : 1;
        var v = new List<Vector3>();
        var t = new List<Vector2>();
        var tri = new List<int>();
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float a = i / (float)nx, b = j / (float)ny; // b from the top
                float s = on.x + on.width * a, d = on.y + on.height * b;
                float right = Mathf.Clamp01((s * 0.55f + d - 1.18f) / 0.37f), left = Mathf.Clamp01(((1f - s) * 0.55f + d - 1.3f) / 0.25f);
                v.Add(new Vector3((a - 0.5f) * w, -b * h, -curl * (right * right + 0.5f * left * left)));
                t.Add(new Vector2(uv.x + uv.width * a, uv.y + uv.height * (1f - b)));
            }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int p = j * (nx + 1) + i, q = p + nx + 1;
                tri.AddRange(new[] { p, p + 1, q + 1, p, q + 1, q });
            }
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetUVs(0, t);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return leaves[name] = Keep(mesh, name);
    }

    static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);

    static Renderer Leaf(Transform parent, string name, Material mat, float x, float y, float w, float h, float z = 0f, float curl = 0f, Rect? uv = null, float roll = 0f, Rect? on = null)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        go.GetComponent<MeshFilter>().sharedMesh = LeafMesh(w, h, curl, uv ?? Whole, on ?? Whole);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = curl > 0f && !on.HasValue ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
        return r;
    }

    /// <summary>It says something: in the game it is the print in the player's language.</summary>
    static Renderer Worded(Renderer print, string key, Texture2D english)
    {
        print.gameObject.AddComponent<LocalizedPicture>().Configure(key, english);
        return print;
    }

    /// <summary>A picture stuck on a card (w × h, curl) that hangs from Over, bent with it.</summary>
    static Renderer Stuck(Transform parent, string name, Material mat, float cardW, float cardH, float curl, float down, float w, float h, Rect? uv = null) =>
        Leaf(parent, name, mat, 0f, Over - down, w, h, -0.0009f, curl, uv, 0f, new Rect(0.5f - w / cardW * 0.5f, down / cardH, w / cardW, h / cardH));

    /// <summary>Something flat in one colour (a bar, a rule).</summary>
    static Renderer Bar(Transform parent, float x, float y, float w, float h, float z, Material mat) => Leaf(parent, "Bar", mat, x, y, w, h, z);

    /// <summary>Lettering on paper or paint, by its upper left corner. It gets smaller where it doesn't fit.</summary>
    static TextMeshPro Letters(Transform parent, TMP_FontAsset font, string name, float x, float y, float w, float h, float em, Color ink, TextAlignmentOptions align, float z = -0.0016f)
    {
        var text = new GameObject(name).AddComponent<TextMeshPro>();
        text.transform.SetParent(parent, false);
        text.rectTransform.pivot = new Vector2(0f, 1f);
        // Ten times as large and drawn at a tenth: TextMeshPro looks for a size that fits in steps of 0.05, which are leaps in metres.
        text.transform.localScale = new Vector3(0.1f, 0.1f, 1f);
        text.rectTransform.sizeDelta = new Vector2(w, h) * 10f;
        text.transform.localPosition = new Vector3(x, y, z);
        text.font = font;
        text.fontSharedMaterial = font.material;
        text.enableAutoSizing = true;
        text.fontSizeMax = em * 100f;
        text.fontSizeMin = em * 45f;
        text.alignment = align;
        text.color = ink;
        text.textWrappingMode = TextWrappingModes.Normal;
        // A pen and a typewriter's ribbon are thin things to read across a room.
        if (font != theme.heavy) text.fontStyle = FontStyles.Bold;
        text.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return text;
    }

    static GameObject Prop(string role, float x, float y, float z, float yaw)
    {
        var go = Spawn(role, root, new Vector3(x, y, z), yaw);
        return go;
    }

    static ShapeBuilder On(this ShapeBuilder s, float x, float y, float z) => s.At(new Vector3(x, y, z), Stand);

    static Light Shine(string name, LightType type, Vector3 at, Vector3 to, Color colour, float intensity, float range, float angle, bool shadows)
    {
        AddLight(root, name, type, at, colour, intensity, range, angle);
        var light = root.Find(name).GetComponent<Light>();
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        if (type == LightType.Spot)
        {
            light.transform.rotation = Quaternion.LookRotation(to - at);
            light.innerSpotAngle = angle * 0.45f;
        }
        if (shadows) OfficeKit.ShadowTier(light, 2);
        return light;
    }

    // ---------------------------------------------------------------- the wall, the floor

    static void Shell()
    {
        const float dado = 1.02f;
        var s = new ShapeBuilder();
        void Face(Material m, float x0, float x1, float y0, float y1) => s.Quad(m, new Vector3(x0, y0, 0f), new Vector3(x0, y1, 0f), new Vector3(x1, y1, 0f), new Vector3(x1, y0, 0f), Vector3.back);
        Face(Wall, West, WindowLeft, dado, Ceiling);
        Face(Wall, WindowRight, East, dado, Ceiling);
        Face(Wall, WindowLeft, WindowRight, dado, WindowFoot);
        Face(Wall, WindowLeft, WindowRight, WindowTop, Ceiling);
        s.Block(Dado, new Vector3((West + East) * 0.5f, dado * 0.5f, 0f), new Vector3(East - West, dado, 0.03f), 0.004f);
        s.Block(ControlKit.DarkSteel, new Vector3((West + East) * 0.5f, dado + 0.012f, -0.006f), new Vector3(East - West, 0.03f, 0.036f), 0.006f);
        s.Block(ControlKit.Black, new Vector3((West + East) * 0.5f, 0.06f, -0.012f), new Vector3(East - West, 0.12f, 0.03f), 0.004f);
        // The opening's cheeks, and the frame round it.
        const float deep = 0.2f;
        Vector3 a = new Vector3(WindowLeft, WindowFoot, 0f), b = new Vector3(WindowRight, WindowTop, 0f), z = Vector3.forward * deep;
        Vector3 c = new Vector3(a.x, b.y, 0f), d = new Vector3(b.x, a.y, 0f);
        s.Quad(Wall, a, c, c + z, a + z, Vector3.right);
        s.Quad(Wall, d, b, b + z, d + z, Vector3.left);
        s.Quad(Wall, c, b, b + z, c + z, Vector3.down);
        s.Quad(Wall, a, d, d + z, a + z, Vector3.up);
        float midX = (WindowLeft + WindowRight) * 0.5f, midY = (WindowFoot + WindowTop) * 0.5f, wide = WindowRight - WindowLeft, high = WindowTop - WindowFoot;
        s.On(midX, midY, 0.001f).Frame(ControlKit.DarkSteel, wide + 0.12f, high + 0.12f, 0.028f, 0.012f, 0.075f, 0.005f);
        for (int i = 0; i < 6; i++)
            foreach (float y in new[] { WindowFoot - 0.025f, WindowTop + 0.025f })
                s.On(0f, 0f, -0.027f).Screw(ControlKit.Steel, ControlKit.Hole, Mathf.Lerp(WindowLeft, WindowRight, i / 5f), 0f, y, 0.011f, i * 47f);
        s.at = Matrix4x4.identity;
        s.Block(ControlKit.DarkSteel, new Vector3(midX, WindowFoot - 0.075f, -0.055f), new Vector3(wide + 0.16f, 0.028f, 0.13f), 0.005f);
        s.Quad(Floor, new Vector3(West, 0f, Front), new Vector3(West, 0f, 0f), new Vector3(East, 0f, 0f), new Vector3(East, 0f, Front), Vector3.up);
        s.Quad(Roof, new Vector3(West, Ceiling, Front), new Vector3(West, Ceiling, 0f), new Vector3(East, Ceiling, 0f), new Vector3(East, Ceiling, Front), Vector3.down);
        foreach (float x in new[] { West, East })
            s.Quad(Wall, new Vector3(x, 0f, Front), new Vector3(x, Ceiling, Front), new Vector3(x, Ceiling, 0f), new Vector3(x, 0f, 0f), x < 0f ? Vector3.right : Vector3.left);
        // Pipes and a conduit along the top, with a drop to the mainframe.
        foreach (var (y, r, m) in new[] { (2.62f, 0.045f, HallWall), (2.5f, 0.024f, ControlKit.DarkSteel) })
        {
            s.Rod(m, new Vector3(West, y, -0.11f), new Vector3(East, y, -0.11f), r, 14, false);
            for (float x = West + 0.6f; x < East; x += 1.45f) s.Block(ControlKit.DarkSteel, new Vector3(x, y, -0.06f), new Vector3(0.035f, r * 2.6f, 0.13f), 0.003f);
        }
        foreach (float x in new[] { 1.36f, 4.62f }) s.Rod(ControlKit.DarkSteel, new Vector3(x, 0.1f, -0.03f), new Vector3(x, 2.5f, -0.03f), 0.014f, 10, false);
        // A pier of the building between the window and the board, so that the camera passes something.
        s.Block(Wall, new Vector3(1.58f, Ceiling * 0.5f, -0.06f), new Vector3(0.16f, Ceiling, 0.14f), 0.006f);
        Make("Shell", s, root, Vector3.zero);

        // The Foundation's mark and the site's number, stencilled on the paint.
        var stencil = Stamped("Stencil", theme.emblem, new Color(0.045f, 0.06f, 0.05f, 0.62f));
        Leaf(root, "Emblem", stencil, -1.12f, 2.1f, 0.4f, 0.4f, -0.0015f);
        Letters(root, theme.heavy, "Site", -0.84f, 1.98f, 0.46f, 0.18f, 0.13f, new Color(0.04f, 0.055f, 0.045f, 0.7f), TextAlignmentOptions.Left, -0.0015f).text = "SITE-19";

        Prop("WallPhone", 1.22f, 1.28f, 0f, 0f).OnWall(1.24f, 1.22f);
        Prop("WallClock", 1.24f, 2.02f, 0f, 0f).OnWall(1.24f, 2f);
        Prop("FilingCabinet", -2.3f, 0f, -0.34f, 0f);
        Prop("ArchiveBoxes", -2.95f, 0f, -0.42f, 8f);
    }

    static void OnWall(this GameObject go, float x, float foot)
    {
        if (go == null) return;
        WallMount(go, new Vector3(x, foot, 0f), 0f);
        // Whatever its pivot is, its foot is there and its back on the wall.
        var b = RendererBounds(go);
        go.transform.position += new Vector3(x - b.center.x, foot - b.min.y, -0.004f - b.max.z);
    }

    // ---------------------------------------------------------------- the hall behind the window

    static MenuGuest Hall()
    {
        // It runs off to the right, along the line of sight from the television's place.
        const float yaw = 27f, half = 1.35f, long_ = 11f, high = 2.55f;
        var hall = new GameObject("Hall").transform;
        hall.SetParent(root, false);
        hall.position = new Vector3((WindowLeft + WindowRight) * 0.5f, 0f, 0f);
        hall.rotation = Quaternion.Euler(0f, yaw, 0f);
        // Nothing of it comes through the wall into the room.
        float Start(float x) => (0.21f + x * Mathf.Sin(yaw * Mathf.Deg2Rad)) / Mathf.Cos(yaw * Mathf.Deg2Rad);
        float w = Start(-half), e = Start(half);
        var s = new ShapeBuilder();
        Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
        s.Quad(HallFloor, P(-half, -0.01f, w), P(-half, -0.01f, long_), P(half, -0.01f, long_), P(half, -0.01f, e), Vector3.up);
        s.Quad(Roof, P(-half, high, w), P(-half, high, long_), P(half, high, long_), P(half, high, e), Vector3.down);
        s.Quad(HallWall, P(-half, 0f, w), P(-half, high, w), P(-half, high, long_), P(-half, 0f, long_), Vector3.right);
        s.Quad(HallWall, P(half, 0f, e), P(half, high, e), P(half, high, long_), P(half, 0f, long_), Vector3.left);
        s.Quad(HallWall, P(-half, 0f, long_), P(-half, high, long_), P(half, high, long_), P(half, 0f, long_), Vector3.back);
        // Ribs, a rail and pipes give it its length; a doorway stands dark in each wall.
        for (float z = 1.9f; z < long_; z += 2.1f)
        {
            foreach (float x in new[] { -half, half }) s.Block(ControlKit.DarkSteel, P(x - Mathf.Sign(x) * 0.04f, high * 0.5f, z), new Vector3(0.1f, high, 0.12f), 0.008f);
            s.Block(ControlKit.DarkSteel, P(0f, high - 0.05f, z), new Vector3(half * 2f, 0.12f, 0.1f), 0.008f);
        }
        s.Rod(ControlKit.DarkSteel, P(-half + 0.2f, high - 0.2f, w + 0.4f), P(-half + 0.2f, high - 0.2f, long_), 0.05f, 12, false);
        s.Rod(HallWall, P(-half + 0.34f, high - 0.16f, w + 0.5f), P(-half + 0.34f, high - 0.16f, long_), 0.03f, 12, false);
        s.Block(Dado, P(half - 0.012f, 0.55f, (e + long_) * 0.5f), new Vector3(0.03f, 1.1f, long_ - e - 0.05f), 0.004f);
        foreach (var (x, z) in new[] { (-half, 5f), (half, 7.1f) })
        {
            float side = -Mathf.Sign(x);
            s.Block(ControlKit.Hole, P(x + side * 0.025f, 1.03f, z), new Vector3(0.06f, 2.06f, 0.92f));
            foreach (float dz in new[] { -0.5f, 0.5f }) s.Block(ControlKit.DarkSteel, P(x + side * 0.04f, 1.05f, z + dz), new Vector3(0.11f, 2.1f, 0.09f), 0.008f);
            s.Block(ControlKit.DarkSteel, P(x + side * 0.04f, 2.12f, z), new Vector3(0.11f, 0.09f, 1.09f), 0.008f);
        }
        Make("HallShell", s, hall, Vector3.zero);
        hall.Find("HallShell").localRotation = Quaternion.identity;

        // The lamp, over where it may stand.
        var fitting = new ShapeBuilder();
        fitting.Block(ControlKit.DarkSteel, P(0f, high - 0.09f, 0f), new Vector3(0.16f, 0.05f, 1.1f), 0.006f);
        Make("HallFitting", fitting, hall, P(0f, 0f, 4.7f));
        var glow = new ShapeBuilder();
        var unlit = Asset("Tube", "Universal Render Pipeline/Unlit");
        unlit.SetColor("_BaseColor", new Color(1.2f, 1.5f, 1.4f));
        glow.Rod(unlit, P(0f, high - 0.135f, -0.48f), P(0f, high - 0.135f, 0.48f), 0.017f, 10);
        var tube = Make("HallTube", glow, hall, P(0f, 0f, 4.7f)).GetComponent<Renderer>();
        tube.shadowCastingMode = ShadowCastingMode.Off;
        var lamp = Shine("HallLamp", LightType.Spot, hall.TransformPoint(P(0f, high - 0.16f, 4.7f)), hall.TransformPoint(P(0f, 0f, 4.7f)), new Color(0.72f, 0.95f, 0.88f), 9f, 9f, 150f, true);
        // Far down it something small and red is on.
        Shine("HallEnd", LightType.Point, hall.TransformPoint(P(0.9f, 2.2f, long_ - 0.6f)), Vector3.zero, new Color(1f, 0.16f, 0.08f), 1.6f, 4.2f, 0f, false);

        // The pane.
        var pane = new GameObject("Pane", typeof(MeshFilter), typeof(MeshRenderer));
        pane.transform.SetParent(root, false);
        float wide = WindowRight - WindowLeft, tall = WindowTop - WindowFoot;
        pane.transform.localPosition = new Vector3(WindowLeft, WindowFoot, 0.09f);
        var mesh = new Mesh();
        mesh.SetVertices(new[] { P(0, 0, 0), P(0, tall, 0), P(wide, tall, 0), P(wide, 0, 0) });
        mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(0, tall), new Vector2(wide, tall), new Vector2(wide, 0) });
        mesh.SetUVs(1, new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateTangents();
        pane.GetComponent<MeshFilter>().sharedMesh = Keep(mesh, "Pane");
        var glass = Asset("Glass", "SCP/Office/Glass");
        glass.SetTexture("_MaskTex", OfficeTextureBuilder.Load("Office_Glass"));
        glass.SetTexture("_PrintTex", OfficeTextureBuilder.Load("Office_Prints"));
        glass.SetTexture("_NoiseTex", VfxTextureBuilder.Generate().noise);
        glass.SetFloat("_Gloss", 2200f);
        glass.SetFloat("_Grime", 0.6f);
        var r = pane.GetComponent<MeshRenderer>();
        r.sharedMaterial = glass;
        r.shadowCastingMode = ShadowCastingMode.Off;

        // Who may be out there, and where: the furthest first, always short of the light or past it.
        var spots = new[] { P(0.35f, 0f, 9.2f), P(-0.55f, 0f, 7.4f), P(0.5f, 0f, 6.1f), P(-0.2f, 0f, 3.9f) }.Select((at, i) =>
        {
            var spot = new GameObject("Spot_" + i).transform;
            spot.SetParent(hall, false);
            spot.localPosition = at;
            var to = new Vector3(-0.4f, 0f, -2f) - spot.position;
            spot.rotation = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
            return spot;
        }).ToArray();
        var stands = SubjectCatalog.Subjects.Select(sub =>
        {
            var stand = new GameObject("Guest_" + sub.Code);
            stand.transform.SetParent(hall, false);
            stand.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var model = ExperimentSceneBuilder.PlaceSubject(sub.Id, stand.transform, Vector3.zero, new Vector3(0f, 0f, 10f));
            if (model != null)
            {
                // It stands as its clip begins; nothing plays, so that it is never seen to move.
                if (model.TryGetComponent<EndingBeast>(out var beast)) beast.enabled = false;
                else SubjectAnimationBuilder.Stand(model, sub.Id);
                foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            }
            stand.transform.SetPositionAndRotation(spots[1].position, spots[1].rotation);
            stand.SetActive(false);
            return stand;
        }).ToArray();
        var guest = hall.gameObject.AddComponent<MenuGuest>();
        guest.Configure(stands, spots, lamp, tube);
        return guest;
    }

    // ---------------------------------------------------------------- desks

    /// <summary>A steel office desk: linoleum top in a steel edge, drawers at both ends. Its back is on the wall.</summary>
    static void Desk(string name, float x, float wide, float deep)
    {
        var s = new ShapeBuilder();
        const float top = DeskTop, slab = 0.036f;
        float z = -deep * 0.5f - 0.04f;
        s.Block(DeskPaint, new Vector3(0f, top - slab * 0.5f - 0.001f, z), new Vector3(wide, slab, deep), 0.006f, ControlKit.Steel);
        s.At(0f, top - 0.001f, z).Plate(Linoleum, wide - 0.05f, deep - 0.05f, 0.0016f, 0.012f, 0.0008f);
        s.at = Matrix4x4.identity;
        const float drawer = 0.44f;
        foreach (int side in new[] { -1, 1 })
        {
            float dx = side * (wide * 0.5f - drawer * 0.5f - 0.03f);
            s.Block(DeskPaint, new Vector3(dx, (top - slab) * 0.5f + 0.03f, z + 0.01f), new Vector3(drawer, top - slab - 0.06f, deep - 0.08f), 0.005f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.17f + i * 0.215f, front = z + 0.01f - (deep - 0.08f) * 0.5f;
                s.On(dx, y, front).Plate(DeskPaint, drawer - 0.04f, 0.2f, 0.012f, 0.008f, 0.003f);
                s.at = Matrix4x4.identity;
                s.Rod(ControlKit.Steel, new Vector3(dx - 0.06f, y + 0.04f, front - 0.036f), new Vector3(dx + 0.06f, y + 0.04f, front - 0.036f), 0.006f);
                foreach (int k in new[] { -1, 1 }) s.Rod(ControlKit.Steel, new Vector3(dx + k * 0.052f, y + 0.04f, front - 0.008f), new Vector3(dx + k * 0.052f, y + 0.04f, front - 0.034f), 0.005f);
                s.On(dx, y - 0.03f, front - 0.012f).Frame(ControlKit.Steel, 0.09f, 0.036f, 0.002f, 0.002f, 0.004f, 0.0006f);
                s.at = Matrix4x4.identity;
            }
        }
        s.Block(DeskPaint, new Vector3(0f, 0.42f, -0.06f), new Vector3(wide - drawer, 0.5f, 0.02f), 0.002f);
        Make(name, s, root, new Vector3(x, 0f, 0f));
    }

    // ---------------------------------------------------------------- the television

    /// <summary>A tube's face: w × h, swelling by bulge towards -Z in its middle, its edges at z 0; UVs over all of it.</summary>
    static Mesh Tube(string name, float w, float h, float bulge)
    {
        const int nx = 32, ny = 24;
        var v = new List<Vector3>();
        var t = new List<Vector2>();
        var tri = new List<int>();
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float a = i / (float)nx, b = j / (float)ny, x = a * 2f - 1f, y = b * 2f - 1f;
                v.Add(new Vector3(x * w * 0.5f, y * h * 0.5f, -bulge * (1f - x * x * 0.5f - y * y * 0.5f)));
                t.Add(new Vector2(a, b));
            }
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int p = j * (nx + 1) + i, q = p + nx + 1;
                tri.AddRange(new[] { p, q, q + 1, p, q + 1, p + 1 });
            }
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetUVs(0, t);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return Keep(mesh, name);
    }

    static WorldScreen Screen(string name, Transform on, Vector3 local, float w, float h, float bulge, Vector2Int layout, float finer, int number, float lines, Light light)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
        go.transform.SetParent(on, false);
        go.transform.localPosition = local;
        var mesh = Tube(name, w, h, bulge);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshCollider>().sharedMesh = mesh;
        var mat = Asset(name, "SCP/CrtScreen");
        mat.SetFloat("_Curvature", 0f);
        mat.SetFloat("_ScanlineCount", lines);
        mat.SetFloat("_ScanlineStrength", 0.16f);
        mat.SetFloat("_Saturation", 0.92f);
        mat.SetFloat("_Brightness", 1.5f);
        mat.SetFloat("_Vignette", 0.42f);
        mat.SetFloat("_Noise", 0.018f);
        mat.SetFloat("_Flicker", 0.02f);
        mat.SetColor("_Tint", new Color(0.92f, 1f, 0.94f));
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        // The faceplate, for the lamps' glints.
        var plate = new GameObject("Faceplate", typeof(MeshFilter), typeof(MeshRenderer));
        plate.transform.SetParent(go.transform, false);
        plate.transform.localPosition = new Vector3(0f, 0f, -0.0025f);
        plate.GetComponent<MeshFilter>().sharedMesh = mesh;
        plate.GetComponent<MeshRenderer>().sharedMaterial = ControlKit.Glass;
        plate.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var screen = go.AddComponent<WorldScreen>();
        screen.Configure(layout, finer, number, r, go.GetComponent<MeshCollider>(), light);
        return screen;
    }

    static WorldScreen Television()
    {
        Desk("TvDesk", -0.62f, 2.8f, 0.78f);
        var tv = new GameObject("Television").transform;
        tv.SetParent(root, false);
        tv.SetPositionAndRotation(new Vector3(TvX, DeskTop, -0.62f), Quaternion.Euler(0f, TvYaw, 0f));
        const float gx = -0.125f, gy = 0.47f; // the middle of the tube
        var s = new ShapeBuilder();
        s.On(0f, 0.455f, 0.46f).Plate(Casing, 1.14f, 0.85f, 0.44f, 0.055f, 0.018f);
        s.On(-0.04f, 0.47f, 0.6f).Plate(ControlKit.Black, 0.74f, 0.62f, 0.15f, 0.12f, 0.05f);
        s.On(0f, 0.455f, 0.032f).Frame(ControlKit.Steel, 1.156f, 0.866f, 0.02f, 0.06f, 0.014f, 0.005f);
        // The mask round the tube: a thick outer lip and a thinner inner one.
        s.On(gx, gy, 0.024f).Frame(ControlKit.Bakelite, 0.93f, 0.73f, 0.05f, 0.1f, 0.05f, 0.016f);
        s.On(gx, gy, 0.024f).Frame(ControlKit.Black, 0.832f, 0.632f, 0.034f, 0.06f, 0.022f, 0.008f);
        // The controls beside it.
        const float cx = 0.452f;
        s.On(cx, gy, 0.0205f).Plate(ControlKit.Trim, 0.17f, 0.72f, 0.012f, 0.014f, 0.003f);
        foreach (float y in new[] { 0.72f, 0.545f })
        {
            s.On(cx, y, 0.009f).Turn(ControlKit.Steel, 40, new Vector2(0.062f, 0f), new Vector2(0.06f, 0.004f), new Vector2(0.05f, 0.006f));
            s.On(cx, y, 0.004f).Turn(ControlKit.Bakelite, 40, new Vector2(0.046f, 0f), new Vector2(0.045f, 0.028f), new Vector2(0.041f, 0.034f), new Vector2(0.018f, 0.034f));
            s.On(cx, y, -0.03f).Turn(ControlKit.Steel, 32, new Vector2(0.02f, 0f), new Vector2(0.019f, 0.004f), new Vector2(0.0155f, 0.0055f));
        }
        for (int i = 0; i < 11; i++)
        {
            float a = Mathf.Lerp(-140f, 140f, i / 10f) * Mathf.Deg2Rad;
            s.At(cx + Mathf.Sin(a) * 0.069f, 0.72f + Mathf.Cos(a) * 0.069f, 0.0085f);
            s.Block(ControlKit.Paint, Vector3.zero, new Vector3(0.004f, 0.004f, 0.001f));
        }
        s.at = Matrix4x4.identity;
        s.Block(ControlKit.Hole, new Vector3(cx, 0.28f, 0.0082f), new Vector3(0.13f, 0.27f, 0.001f));
        for (int i = 0; i < 12; i++) s.Block(ControlKit.Steel, new Vector3(cx, 0.158f + i * 0.0222f, 0.003f), new Vector3(0.134f, 0.0095f, 0.011f), 0.002f);
        // A maker's plate, four feet, and ears for a picture there is no station for.
        s.On(gx, 0.078f, 0.0195f).Plate(ControlKit.Brass, 0.17f, 0.026f, 0.003f, 0.004f, 0.001f);
        foreach (float x in new[] { -0.46f, 0.46f })
            foreach (float z in new[] { 0.1f, 0.4f })
                s.At(x, 0f, z).Turn(ControlKit.Rubber, 18, new Vector2(0.026f, 0f), new Vector2(0.03f, 0.034f));
        s.At(0.12f, 0.878f, 0.24f).Turn(ControlKit.Bakelite, 28, new Vector2(0.062f, 0f), new Vector2(0.058f, 0.02f), new Vector2(0.03f, 0.042f), new Vector2(0f, 0.046f));
        s.at = Matrix4x4.identity;
        foreach (var tip in new[] { new Vector3(-0.2f, 1.25f, 0.26f), new Vector3(0.36f, 1.29f, 0.22f) })
        {
            var foot = new Vector3(0.12f, 0.915f, 0.24f);
            var joint = Vector3.Lerp(foot, tip, 0.5f);
            s.Rod(ControlKit.Steel, foot, joint, 0.0042f, 10);
            s.Rod(ControlKit.Steel, joint, tip, 0.0027f, 10);
            s.At(tip, Quaternion.identity).Turn(ControlKit.Steel, 12, new Vector2(0f, -0.006f), new Vector2(0.006f, 0f), new Vector2(0f, 0.006f));
            s.at = Matrix4x4.identity;
        }
        Make("TelevisionCase", s, tv, Vector3.zero);
        var on = new ShapeBuilder();
        on.On(cx, 0.446f, 0.0088f).Turn(Lamp("Amber", new Color(1f, 0.42f, 0.06f)), 20, new Vector2(0.0075f, 0f), new Vector2(0.0075f, 0.004f), new Vector2(0.004f, 0.0075f));
        Make("PowerLamp", on, tv, Vector3.zero);
        Letters(tv, theme.heavy, "Maker", gx - 0.08f, 0.09f, 0.16f, 0.024f, 0.015f, new Color(0.05f, 0.035f, 0.015f), TextAlignmentOptions.Center, 0.0158f).text = "PROMETHEUS LABS";

        // What the picture throws on the desk before it.
        var glow = Shine("TubeGlow", LightType.Spot, tv.TransformPoint(new Vector3(gx, gy, -0.07f)), tv.TransformPoint(new Vector3(gx, gy - 0.1f, -1f)), new Color(0.55f, 1f, 0.7f), 2.2f, 3f, 160f, false);
        return Screen("TelevisionTube", tv, new Vector3(gx, gy, 0.016f), 0.8f, 0.6f, 0.032f, new Vector2Int((int)SettingsScreen.Wide, (int)SettingsScreen.High), 1.2f, 0, 270f, glow);
    }

    /// <summary>What somebody left on the desk beside the television, under its lamp.</summary>
    static void StillLife()
    {
        const float y = DeskTop + 0.001f;
        Prop("DeskLamp", 0.42f, y, -0.3f, 200f);
        Prop("BrainJar", 0.02f, y, -0.26f, 20f);
        Prop("SpecimenJar", -0.2f, y, -0.2f, -30f);
        Prop("Mug", 0.12f, y, -0.6f, 35f);
        Prop("Ashtray", -0.18f, y, -0.62f, 10f);
        Prop("Notebook", 0.36f, y, -0.62f, -12f);
        Prop("PencilHolder", 0.6f, y, -0.24f, 0f);
        Prop("PhotoFrame", 0.66f, y, -0.5f, -28f);
        // A tape recorder's reel of paper, a print and a pencil on the notebook.
        var photo = Print("LooseStill", stills != null && stills.Length > 0 ? stills[0] : null, new Color(0.85f, 0.85f, 0.8f), 0.45f);
        var white = Print("Polaroid", theme.papers[1], new Color(0.95f, 0.94f, 0.9f), 0.35f);
        Loose("Loose_Tv", white, photo, new Vector3(-0.02f, y + 0.0012f, -0.47f), 24f, 0.15f, 0.125f);
    }

    /// <summary>A print that lies about.</summary>
    static void Loose(string name, Material card, Material picture, Vector3 at, float yaw, float w, float h)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        t.SetPositionAndRotation(at, Lying(yaw));
        Leaf(t, "Card", card, 0f, h * 0.5f, w, h, 0f, 0.005f);
        Leaf(t, "Picture", picture, 0f, h * 0.5f - 0.007f, w - 0.014f, h - 0.014f, -0.0012f, 0f, new Rect(0f, 0f, 1f, 1f));
    }

    // ---------------------------------------------------------------- the case board

    static Transform boardRoot;
    static Mesh pin;

    static Transform Pin(Transform on, Vector3 local, Material head, float size = 1.35f)
    {
        if (pin == null)
        {
            var s = new ShapeBuilder();
            s.On(0f, 0f, 0f).Turn(ControlKit.Red, 18, new Vector2(0.0011f, 0f), new Vector2(0.0011f, 0.0075f), new Vector2(0.0064f, 0.0085f), new Vector2(0.0056f, 0.0105f),
                new Vector2(0.004f, 0.0135f), new Vector2(0.0042f, 0.0175f), new Vector2(0.0062f, 0.0205f), new Vector2(0.0058f, 0.0225f), new Vector2(0f, 0.0235f));
            pin = Keep(s.ToMesh("Pin", out _), "Pin");
        }
        var go = new GameObject("Pin", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(on, false);
        go.transform.localPosition = local;
        go.transform.localScale = Vector3.one * size;
        go.GetComponent<MeshFilter>().sharedMesh = pin;
        go.GetComponent<MeshRenderer>().sharedMaterial = head;
        return go.transform;
    }

    /// <summary>What hangs from one pin: its own place is the pin's, and its sheet begins a little over it.</summary>
    static Transform Hang(string name, float x, float y, float roll, float z = -0.003f)
    {
        var t = new GameObject(name).transform;
        t.SetParent(boardRoot, false);
        t.localPosition = new Vector3(x, y, z);
        t.localRotation = Quaternion.Euler(0f, 0f, roll);
        return t;
    }

    const float Over = 0.014f;

    static BoardItem Item(Transform t, BoardItem.Kind kind, int index, float w, float h, TMP_Text[] lines, Renderer photo, GameObject bars, Renderer paper)
    {
        var touch = new GameObject("Touch").AddComponent<BoxCollider>();
        touch.transform.SetParent(t, false);
        touch.center = new Vector3(0f, Over - h * 0.5f, 0f);
        touch.size = new Vector3(w, h, 0.012f);
        var item = t.gameObject.AddComponent<BoardItem>();
        item.Configure(kind, index, lines, photo, bars, paper);
        return item;
    }

    static CaseBoard Board()
    {
        boardRoot = new GameObject("CaseBoard").transform;
        boardRoot.SetParent(root, false);
        boardRoot.position = new Vector3(BoardX, BoardY, -0.03f);

        const float wide = 2.5f, high = 1.42f;
        var s = new ShapeBuilder();
        s.On(0f, 0f, 0.026f).Plate(CorkSheet, wide + 0.02f, high + 0.02f, 0.026f, 0.004f, 0.001f);
        s.On(0f, 0f, 0.028f).Frame(Wood, wide + 0.13f, high + 0.13f, 0.05f, 0.008f, 0.066f, 0.007f);
        foreach (float x in new[] { -1f, 1f }) foreach (float y in new[] { -1f, 1f })
        {
            s.On(x * (wide * 0.5f + 0.012f), y * (high * 0.5f + 0.012f), -0.0215f).Plate(ControlKit.Brass, 0.07f, 0.07f, 0.002f, 0.006f, 0.0006f);
            s.On(x * (wide * 0.5f + 0.024f), y * (high * 0.5f + 0.024f), -0.0235f).Screw(ControlKit.Brass, ControlKit.Hole, 0f, 0f, 0f, 0.006f, 30f * x + 12f * y);
        }
        s.at = Matrix4x4.identity;
        Make("BoardFrame", s, boardRoot, Vector3.zero);

        var white = Print("Polaroid", theme.papers[1], new Color(0.95f, 0.94f, 0.9f), 0.35f);
        var typed = Print("SheetA", theme.papers[0], new Color(0.9f, 0.88f, 0.82f), 0.12f, true);
        var plain = Print("SheetB", theme.papers[2], new Color(0.88f, 0.85f, 0.78f), 0.12f, true);
        var card = Print("IndexCard", theme.papers[1], new Color(0.86f, 0.79f, 0.62f), 0.15f);
        var picture = Print("Photograph", Texture2D.blackTexture, new Color(0.8f, 0.8f, 0.8f), 0.3f);
        var black = Print("Bar", null, new Color(0.012f, 0.012f, 0.012f), 0.3f);
        var denied = Stamped("StampRestricted", theme.restricted, new Color(0.6f, 0.05f, 0.035f, 0.95f));
        var items = new List<BoardItem>();

        // The subjects, on the left.
        var turns = new[] { -2.2f, 1.6f, 1.1f, -1.4f };
        foreach (var sub in SubjectCatalog.Subjects)
        {
            int i = (int)sub.Id;
            const float w = 0.25f, h = 0.345f;
            var t = Hang("Subject_" + sub.Code, -1.07f + (i % 2) * 0.28f, 0.64f - (i / 2) * 0.375f, turns[i]);
            var paper = Leaf(t, "Card", white, 0f, Over, w, h, 0f, 0.014f);
            var photo = Stuck(t, "Photo", picture, w, h, 0.014f, 0.015f, 0.22f, 0.232f, new Rect(0f, 0.1f, 1f, 0.232f / 0.22f * 392f / 476f));
            var name = Letters(t, theme.hand, "Name", -w * 0.5f + 0.008f, Over - 0.248f, w - 0.016f, 0.056f, 0.05f, Marker, TextAlignmentOptions.Center);
            var kind = Letters(t, theme.heavy, "Class", -w * 0.5f + 0.008f, Over - 0.3f, w - 0.016f, 0.032f, 0.022f, Ink, TextAlignmentOptions.Center);
            var bars = new GameObject("Bars");
            bars.transform.SetParent(t, false);
            Bar(bars.transform, 0f, Over - 0.263f, 0.17f, 0.026f, -0.0017f, black);
            Bar(bars.transform, -0.01f, Over - 0.303f, 0.1f, 0.017f, -0.0017f, black);
            Worded(Leaf(bars.transform, "Stamp", denied, 0.01f, Over - 0.09f, 0.2f, 0.2f * 236f / 560f, -0.0019f, 0f, null, 9f), "Stamp_Restricted", theme.restricted);
            Pin(t, new Vector3(0f, 0f, -0.001f), PinRed);
            items.Add(Item(t, BoardItem.Kind.Subject, i, w, h, new TMP_Text[] { name, kind }, photo, bars, paper));
        }

        // The protocols, on the right: a card each, with the colour of what is done in it.
        var bands = new[] { new Color(0.62f, 0.2f, 0.05f), new Color(0.1f, 0.24f, 0.42f), new Color(0.5f, 0.42f, 0.05f), new Color(0.2f, 0.33f, 0.12f) };
        turns = new[] { 1.4f, -1.8f, -1f, 2f };
        foreach (var pro in SubjectCatalog.Protocols)
        {
            int i = (int)pro.Id;
            const float w = 0.255f, h = 0.3f;
            var t = Hang("Protocol_" + pro.Id, 0.79f + (i % 2) * 0.285f, 0.64f - (i / 2) * 0.33f, turns[i]);
            var paper = Leaf(t, "Card", card, 0f, Over, w, h, 0f, 0.012f);
            Leaf(t, "Band", Print("Band_" + pro.Id, theme.papers[1], bands[i], 0.15f), 0f, Over, w, 0.092f, -0.0006f);
            var number = Letters(t, theme.heavy, "Number", -w * 0.5f + 0.016f, Over - 0.002f, 0.09f, 0.09f, 0.085f, new Color(0.87f, 0.82f, 0.7f), TextAlignmentOptions.Left);
            var name = Letters(t, theme.heavy, "Name", -w * 0.5f + 0.014f, Over - 0.104f, w - 0.028f, 0.052f, 0.043f, Ink, TextAlignmentOptions.Left);
            var where = Letters(t, theme.typewriter, "Where", -w * 0.5f + 0.014f, Over - 0.162f, w - 0.028f, 0.11f, 0.023f, Ink, TextAlignmentOptions.TopLeft);
            var bars = new GameObject("Bars");
            bars.transform.SetParent(t, false);
            Bar(bars.transform, -0.02f, Over - 0.112f, 0.19f, 0.034f, -0.0017f, black);
            for (int k = 0; k < 3; k++) Bar(bars.transform, new[] { -0.05f, 0f, -0.02f }[k], Over - 0.17f - k * 0.03f, new[] { 0.12f, 0.22f, 0.18f }[k], 0.018f, -0.0017f, black);
            Worded(Leaf(bars.transform, "Stamp", denied, 0.012f, Over - 0.155f, 0.19f, 0.19f * 236f / 560f, -0.0019f, 0f, null, -7f), "Stamp_Restricted", theme.restricted);
            Pin(t, new Vector3(0f, 0f, -0.001f), PinRed);
            items.Add(Item(t, BoardItem.Kind.Protocol, i, w, h, new TMP_Text[] { number, name, where }, null, bars, paper));
        }

        // The pairing: its still, and the case sheet under it.
        var frame = Hang("Still", 0f, 0.652f, 0.6f);
        Leaf(frame, "Card", white, 0f, Over, 0.62f, 0.476f, 0f, 0.012f);
        var still = Stuck(frame, "Picture", picture, 0.62f, 0.476f, 0.012f, 0.018f, 0.584f, 0.438f);
        var over = Worded(Leaf(frame, "Restricted", denied, 0f, Over - 0.14f, 0.42f, 0.42f * 236f / 560f, -0.0019f, 0f, null, 8f), "Stamp_Restricted", theme.restricted).gameObject;
        var stillPin = Pin(frame, new Vector3(0f, 0f, -0.001f), PinRed);

        var sheet = Hang("CaseSheet", 0f, 0.152f, -0.5f);
        Leaf(sheet, "Paper", typed, 0f, Over, 0.8f, 0.53f, 0f, 0.016f, new Rect(0.02f, 0.45f, 0.96f, 0.5f));
        var title = Letters(sheet, theme.heavy, "Title", -0.36f, Over - 0.03f, 0.72f, 0.05f, 0.042f, Ink, TextAlignmentOptions.TopLeft);
        Bar(sheet, 0f, Over - 0.082f, 0.72f, 0.002f, -0.0012f, black);
        var body = Letters(sheet, theme.typewriter, "Body", -0.36f, Over - 0.094f, 0.72f, 0.36f, 0.0315f, Ink, TextAlignmentOptions.TopLeft);
        Pin(sheet, new Vector3(0f, 0f, -0.001f), ControlKit.Brass);

        // The record of every pairing.
        var log = Hang("Record", -0.81f, -0.115f, 1.2f);
        Leaf(log, "Paper", plain, 0f, Over, 0.72f, 0.44f, 0f, 0.018f, new Rect(0.02f, 0.5f, 0.96f, 0.42f));
        Letters(log, theme.heavy, "Title", -0.325f, Over - 0.04f, 0.65f, 0.042f, 0.034f, Ink, TextAlignmentOptions.TopLeft).gameObject.AddComponent<LocalizedLabel>().Configure("CROSS-TEST RECORD");
        Bar(log, 0f, Over - 0.086f, 0.65f, 0.002f, -0.0012f, black);
        var table = Letters(log, theme.typewriter, "Table", -0.325f, Over - 0.106f, 0.65f, 0.3f, 0.033f, Ink, TextAlignmentOptions.TopLeft);
        // One size in every language: its columns are as wide in all of them.
        table.enableAutoSizing = false;
        table.fontSize = 2.88f;
        table.lineSpacing = 62f;
        table.textWrappingMode = TextWrappingModes.NoWrap;
        table.overflowMode = TextOverflowModes.Overflow;
        Pin(log, new Vector3(0f, 0f, -0.001f), ControlKit.Brass);

        // The work order.
        const float ow = 0.62f, oh = 0.56f;
        var order = Hang("WorkOrder", 0.9f, -0.075f, -0.9f);
        var orderPaper = Leaf(order, "Paper", typed, 0f, Over, ow, oh, 0f, 0.02f, new Rect(0.02f, 0.02f, 0.96f, 0.6f));
        Leaf(order, "Emblem", Stamped("EmblemInk", theme.emblem, new Color(0.1f, 0.09f, 0.08f, 0.8f)), 0.235f, Over - 0.03f, 0.09f, 0.09f, -0.0012f);
        var head = Letters(order, theme.heavy, "Head", -0.27f, Over - 0.035f, 0.44f, 0.062f, 0.052f, Ink, TextAlignmentOptions.TopLeft);
        Bar(order, 0f, Over - 0.128f, 0.54f, 0.003f, -0.0012f, black);
        var what = Letters(order, theme.typewriter, "What", -0.27f, Over - 0.146f, 0.54f, 0.215f, 0.043f, Ink, TextAlignmentOptions.TopLeft);
        // The box that is stamped, or pressed: BEGIN.
        const float by = Over - 0.37f, bw = 0.54f, bh = 0.13f;
        var line = Print("RedRule", null, new Color(0.42f, 0.035f, 0.025f), 0.1f);
        Bar(order, 0f, by, bw, 0.005f, -0.0012f, line);
        Bar(order, 0f, by - bh + 0.005f, bw, 0.005f, -0.0012f, line);
        foreach (int side in new[] { -1, 1 }) Bar(order, side * (bw * 0.5f - 0.0025f), by, 0.005f, bh, -0.0013f, line);
        var begin = Letters(order, theme.heavy, "Begin", -0.22f, by, 0.44f, bh, 0.062f, RedInk, TextAlignmentOptions.Center);
        var stamp = Worded(Leaf(order, "Stamp", Stamped("StampCertified", theme.confirmed, new Color(0.55f, 0.05f, 0.04f, 0.92f)), 0.1f, Over - 0.19f, 0.36f, 0.36f * 84f / 300f, -0.002f, 0f, null, 9f), "Stamp_Confirmed", theme.confirmed);
        Pin(order, new Vector3(0f, 0f, -0.001f), PinRed);
        items.Add(Item(order, BoardItem.Kind.Order, 0, ow, oh, new TMP_Text[] { head, what, begin }, null, null, orderPaper));

        // The notes that lead elsewhere.
        var notes = new[] { (BoardItem.Kind.Training, new Color(0.60f, 0.72f, 0.80f), 1.5f), (BoardItem.Kind.Upgrades, new Color(0.86f, 0.74f, 0.26f), -2f), (BoardItem.Kind.Files, new Color(0.83f, 0.5f, 0.33f), 1.5f), (BoardItem.Kind.Back, new Color(0.56f, 0.68f, 0.62f), -1f) };
        for (int i = 0; i < notes.Length; i++)
        {
            var (kind, colour, turn) = notes[i];
            const float w = 0.225f, h = 0.2f;
            var t = Hang("Note_" + kind, -0.31f + i * 0.24f, -0.448f, turn);
            var paper = Leaf(t, "Paper", Print("Note_" + kind, theme.papers[1], colour, 0.08f), 0f, Over, w, h, 0f, 0.024f);
            var text = Letters(t, theme.hand, "Text", -w * 0.5f + 0.012f, Over - 0.03f, w - 0.024f, h - 0.05f, 0.044f, Marker, TextAlignmentOptions.Center);
            Pin(t, new Vector3(0f, 0f, -0.001f), kind == BoardItem.Kind.Upgrades ? ControlKit.Brass : PinRed);
            items.Add(Item(t, kind, 0, w, h, new TMP_Text[] { text }, null, null, paper));
        }

        // What else has been hung there: scraps in somebody's hand, held by tape.
        var tape = Print("Tape", theme.tape, new Color(0.8f, 0.76f, 0.62f), 0.3f, true);
        foreach (var (x, y, w, h, roll, em, words) in new[]
        {
            (-0.49f, 0.6f, 0.23f, 0.155f, 3f, 0.03f, "same words, every time. it only repeats"),
            (-0.5f, 0.36f, 0.22f, 0.125f, -4f, 0.03f, "why lavender??"),
            (0.48f, 0.57f, 0.23f, 0.145f, -3f, 0.03f, "three observers. ALWAYS three"),
            (0.5f, 0.345f, 0.2f, 0.12f, 5f, 0.03f, "it was not there before I blinked"),
        })
        {
            var t = Hang("Scrap", x, y, roll, -0.002f);
            Leaf(t, "Paper", plain, 0f, Over, w, h, 0f, 0.01f, new Rect(0.1f, 0.3f, 0.6f, 0.28f));
            Letters(t, theme.hand, "Words", -w * 0.5f + 0.014f, Over - 0.022f, w - 0.028f, h - 0.034f, em, Marker, TextAlignmentOptions.Center).gameObject.AddComponent<LocalizedLabel>().Configure(words);
            Leaf(t, "Tape", tape, 0f, Over + 0.014f, 0.085f, 0.03f, -0.0014f, 0f, null, -roll * 2f);
        }

        // Pins along the top for the thin wool.
        var hubs = Enumerable.Range(0, 4).Select(i => Pin(boardRoot, new Vector3(-0.42f + i * 0.28f, 0.69f, 0f), ControlKit.Brass, 0.9f)).ToArray();

        Material Wool(string name, Color colour) => Print(name, null, colour, 0.05f);
        var board = boardRoot.gameObject.AddComponent<CaseBoard>();
        board.Configure(items.ToArray(), still, stillPin, title, body, table, over, stamp, hubs, Wool("Wool", new Color(0.62f, 0.02f, 0.015f)), Wool("WoolThin", new Color(0.3f, 0.02f, 0.02f)),
            theme.portraits.Cast<Texture>().ToArray(), stills);
        return board;
    }

    // ---------------------------------------------------------------- the files on their desk

    static void FileDesk()
    {
        Desk("FileDesk", BoardX, 2.5f, 0.78f);
        const float y = DeskTop + 0.0012f;
        var folder = Print("Folder", theme.folder, new Color(0.92f, 0.9f, 0.84f), 0.18f, true);
        var white = Print("Polaroid", theme.papers[1], new Color(0.95f, 0.94f, 0.9f), 0.35f);
        var emblem = Stamped("EmblemFaint", theme.emblem, new Color(0.12f, 0.07f, 0.03f, 0.55f));
        var mark = Stamped("StampClassified", theme.classified, new Color(0.55f, 0.04f, 0.03f, 0.85f));
        var turns = new[] { -5f, 3f, -2f, 6f };
        foreach (var sub in SubjectCatalog.Subjects)
        {
            int i = (int)sub.Id;
            const float w = 0.245f, h = 0.33f;
            var at = new Vector3(BoardX - 0.435f + i * 0.29f, y, -0.42f - (i % 2) * 0.035f);
            // The papers in it, then the cover.
            var s = new ShapeBuilder();
            s.At(new Vector3(0.004f, 0.0006f, -0.003f), Quaternion.Euler(0f, 1.4f, 0f)).Plate(ControlKit.Paper, w - 0.02f, h - 0.016f, 0.009f + 0.002f * i, 0.002f, 0.0004f);
            Make("FilePapers_" + sub.Code, s, root, at, turns[i]);
            var t = new GameObject("File_" + sub.Code).transform;
            t.SetParent(root, false);
            t.SetPositionAndRotation(at + Vector3.up * (0.0112f + 0.002f * i), Lying(turns[i]));
            Leaf(t, "Back", folder, 0f, h * 0.5f, w, h, 0.0104f + 0.002f * i, 0.0001f, new Rect(0.5f, 0f, 0.5f, 1f));
            Leaf(t, "Cover", folder, 0f, h * 0.5f, w, h, 0f, 0.012f, new Rect(0.5f, 0f, 0.5f, 1f));
            Leaf(t, "Emblem", emblem, 0f, 0.115f, 0.1f, 0.1f, -0.0012f);
            Leaf(t, "Label", white, 0f, 0.002f, 0.15f, 0.05f, -0.001f);
            Letters(t, theme.typewriter, "Name", -0.072f, 0f, 0.144f, 0.046f, 0.03f, Ink, TextAlignmentOptions.Center, -0.0018f).text = sub.Designation;
            Worded(Leaf(t, "Mark", mark, 0.02f, -0.075f, 0.15f, 0.15f * 148f / 560f, -0.0013f, 0f, null, 12f - i * 5f), "Stamp_Classified", theme.classified);
        }
        Prop("DeskLamp", BoardX - 1.13f, y, -0.28f, 150f);
        Prop("PencilHolder", BoardX + 0.98f, y, -0.26f, 0f);
        Prop("Mug", BoardX + 0.82f, y, -0.5f, -60f);
        Prop("Phone", BoardX + 1.02f, y, -0.52f, -14f);
        Prop("Notebook", BoardX - 0.78f, y, -0.5f, 14f);
        // A magnifier across the corner of the last file.
        var lens = new ShapeBuilder();
        lens.Hoop(ControlKit.Brass, 0.045f, 0.0042f, 0.006f);
        lens.Rod(Wood, new Vector3(0f, 0.006f, -0.056f), new Vector3(0f, 0.006f, -0.15f), 0.0075f, 16);
        lens.Rod(ControlKit.Brass, new Vector3(0f, 0.006f, -0.047f), new Vector3(0f, 0.006f, -0.062f), 0.0055f, 14);
        Make("Magnifier", lens, root, new Vector3(BoardX + 0.6f, y + 0.0195f, -0.44f), 32f);
        var pane = new ShapeBuilder();
        pane.Turn(ControlKit.Glass, 36, new Vector2(0.043f, 0.004f), new Vector2(0.03f, 0.0075f), new Vector2(0f, 0.009f));
        Make("MagnifierLens", pane, root, new Vector3(BoardX + 0.6f, y + 0.0195f, -0.44f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ---------------------------------------------------------------- the mainframe

    static WorldScreen Mainframe()
    {
        var machine = new GameObject("Mainframe").transform;
        machine.SetParent(root, false);
        machine.position = new Vector3(MachineX, 0f, -0.04f);
        const float front = -0.56f, gy = 1.4f, gw = 1.2f, gh = 0.675f;
        var s = new ShapeBuilder();
        s.On(0f, 1.06f, 0f).Plate(Machine, 2.05f, 1.98f, -front, 0.02f, 0.01f);
        s.Block(ControlKit.Black, new Vector3(0f, 0.035f, front * 0.5f), new Vector3(1.96f, 0.07f, 0.5f));
        s.at = Matrix4x4.identity;
        // The monitor's mask.
        s.On(0f, gy, front + 0.002f).Frame(ControlKit.Trim, gw + 0.2f, gh + 0.2f, 0.03f, 0.05f, 0.06f, 0.008f);
        s.On(0f, gy, front + 0.002f).Frame(ControlKit.Bakelite, gw + 0.1f, gh + 0.1f, 0.05f, 0.075f, 0.052f, 0.014f);
        // Panels with lamps at both sides.
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 0.868f;
            s.On(x, gy, front + 0.001f).Plate(ControlKit.Trim, 0.25f, 0.9f, 0.012f, 0.012f, 0.003f);
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++)
                s.On(0f, 0f, front - 0.0112f).Screw(ControlKit.Steel, ControlKit.Hole, x + (i * 2 - 1) * 0.11f, 0f, gy + (j * 2 - 1) * 0.432f, 0.007f, i * 40f + j * 75f);
        }
        // Vents above, seams and doors below.
        s.at = Matrix4x4.identity;
        for (int i = 0; i < 26; i++) s.Block(ControlKit.Hole, new Vector3(-0.75f + i * 0.06f, 1.965f, front - 0.0006f), new Vector3(0.022f, 0.05f, 0.002f));
        foreach (int side in new[] { -1, 1 })
        {
            s.On(side * 0.5f, 0.43f, front + 0.001f).Plate(Machine, 0.95f, 0.6f, 0.014f, 0.012f, 0.004f);
            s.On(side * 0.1f, 0.5f, front - 0.012f).Plate(ControlKit.Steel, 0.03f, 0.12f, 0.018f, 0.008f, 0.004f);
        }
        // The keyboard on its shelf.
        s.at = Matrix4x4.identity;
        s.Cheek(Machine, ControlKit.Steel, -0.7f, 0.7f, 0.005f, new Vector2(front + 0.01f, 0.8f), new Vector2(front - 0.12f, 0.8f), new Vector2(front - 0.38f, 0.84f), new Vector2(front - 0.38f, 0.875f), new Vector2(front + 0.01f, 0.935f));
        var slope = Quaternion.Euler(Mathf.Atan2(0.06f, 0.39f) * -Mathf.Rad2Deg, 0f, 0f);
        for (int row = 0; row < 4; row++)
            for (int k = 0; k < 15; k++)
            {
                if (row == 3 && k > 4 && k < 10 && k != 7) continue;
                var at = new Vector3(-0.41f + k * 0.047f + row * 0.008f, 0.875f + 0.0008f + (0.09f - row * 0.047f + 0.1f) * 0.1538f, front - 0.38f + 0.09f + (3 - row) * 0.047f);
                s.At(at, slope).Plate(k == 0 || k == 14 ? ControlKit.Amber : (row == 3 ? ControlKit.Bakelite : ControlKit.Cream), row == 3 && k == 7 ? 0.225f : 0.038f, 0.038f, 0.014f, 0.006f, 0.003f, 0.004f);
            }
        s.at = Matrix4x4.identity;
        Make("MainframeCase", s, machine, Vector3.zero);
        Letters(machine, theme.heavy, "Plate", -0.5f, 1.925f, 1f, 0.06f, 0.034f, ControlKit.Chalk, TextAlignmentOptions.Center, front - 0.0016f).text = "RAISA  //  RESEARCH GRID";

        // Its lamps.
        var colours = new[] { Lamp("Green", new Color(0.2f, 1f, 0.38f)), Lamp("Amber", new Color(1f, 0.42f, 0.06f)), Lamp("Red", new Color(1f, 0.07f, 0.04f)) };
        var bulbs = colours.Select((m, i) =>
        {
            var b = new ShapeBuilder();
            b.On(0f, 0f, 0f).Plate(m, 0.03f, 0.018f, 0.006f, 0.003f, 0.0015f);
            return Keep(b.ToMesh("Bulb_" + i, out _), "Bulb_" + i);
        }).ToArray();
        var lamps = new List<Renderer>();
        var draw = new System.Random(19);
        foreach (int side in new[] { -1, 1 })
            for (int row = 0; row < 14; row++)
                for (int k = 0; k < 4; k++)
                {
                    int which = draw.NextDouble() < 0.72 ? 0 : draw.NextDouble() < 0.75 ? 1 : 2;
                    var go = new GameObject("Bulb", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(machine, false);
                    go.transform.localPosition = new Vector3(side * 0.868f + (k - 1.5f) * 0.05f, gy + 0.36f - row * 0.055f, front - 0.0105f);
                    go.GetComponent<MeshFilter>().sharedMesh = bulbs[which];
                    var r = go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = colours[which];
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    lamps.Add(r);
                }
        machine.gameObject.AddComponent<MenuLamps>().Configure(lamps.ToArray());

        // Only on its far side: on the near one they would stand between the camera and the board.
        float along = MachineX + 1.08f;
        foreach (var role in new[] { "RackA", "RackC", "RackB" })
        {
            var rack = Prop(role, along, 0f, -0.36f, 0f);
            if (rack == null) continue;
            var b = RendererBounds(rack);
            rack.transform.position += new Vector3(along - b.min.x, 0f, -0.05f - b.max.z);
            along += b.size.x + 0.03f;
        }

        var glow = Shine("MonitorGlow", LightType.Spot, machine.TransformPoint(new Vector3(0f, gy, front - 0.08f)), machine.TransformPoint(new Vector3(0f, gy - 0.12f, front - 1f)), new Color(0.55f, 1f, 0.7f), 2.4f, 3.4f, 160f, false);
        return Screen("MainframeTube", machine, new Vector3(0f, gy, front - 0.012f), gw, gh, 0.026f, new Vector2Int(1920, 1080), 1.15f, 1, 300f, glow);
    }

    // ---------------------------------------------------------------- light, and the eyes

    static void Lights()
    {
        var warm = new Color(1f, 0.72f, 0.42f);
        // The lamp on the television's desk, which lights the still life and grazes the wall.
        Shine("DeskLampTv", LightType.Spot, new Vector3(0.3f, 1.2f, -0.42f), new Vector3(0.14f, DeskTop, -0.46f), warm, 5f, 2.4f, 118f, true);
        Shine("DeskLampTvBounce", LightType.Point, new Vector3(0.2f, 1.0f, -0.75f), Vector3.zero, warm, 0.5f, 2.2f, 0f, false);
        // A picture lamp over the case board, and what comes back off the desk.
        Shine("BoardLamp", LightType.Spot, new Vector3(BoardX, 2.72f, -1.7f), new Vector3(BoardX, 1.42f, 0f), new Color(1f, 0.82f, 0.58f), 10f, 6f, 124f, true);
        Shine("DeskLampFiles", LightType.Spot, new Vector3(BoardX - 0.9f, 1.2f, -0.42f), new Vector3(BoardX - 0.45f, DeskTop, -0.46f), warm, 5f, 2.6f, 125f, true);
        // The machine is lit from above, coldly.
        Shine("MachineLamp", LightType.Spot, new Vector3(MachineX, 2.85f, -2f), new Vector3(MachineX, 1f, -0.4f), new Color(0.7f, 0.92f, 0.9f), 6f, 5f, 80f, true);
        // Between them the wall must not go quite black.
        // Just enough on the television's far side to tell it from the dark.
        Shine("TvFill", LightType.Point, new Vector3(TvX - 0.75f, 2.05f, -1.35f), Vector3.zero, new Color(0.5f, 0.78f, 0.72f), 0.55f, 2.6f, 0f, false);
        Shine("WallFill", LightType.Point, new Vector3(1.3f, 2.3f, -1.6f), Vector3.zero, new Color(0.55f, 0.75f, 0.75f), 0.7f, 4.5f, 0f, false);
    }

    static readonly Vector3 TitleEye = new Vector3(-0.8f, 1.3f, -2.24f), TitleAt = new Vector3(-0.72f, 1.24f, 0f);

    static MenuCamera Eyes(WorldScreen television, WorldScreen monitor)
    {
        var go = new GameObject("MenuCamera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
        var camera = go.GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 40f;
        camera.cullingMask = ~(1 << 5);
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.dithering = true;

        var volume = new GameObject("Look").AddComponent<Volume>();
        volume.transform.SetParent(root, false);
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Materials/Office/ControlRoomLook.asset");

        MenuCamera.Station To(MenuPlace place, Vector3 from, Vector3 at, float fov) => new MenuCamera.Station { place = place, position = from, euler = Quaternion.LookRotation(at - from).eulerAngles, fov = fov };
        // Right in front of a tube, square to it.
        MenuCamera.Station Before(MenuPlace place, WorldScreen screen, float far, float fov)
        {
            var glass = screen.transform;
            return new MenuCamera.Station { place = place, position = glass.position - glass.forward * far, euler = glass.eulerAngles, fov = fov };
        }
        var eyes = go.AddComponent<MenuCamera>();
        eyes.Configure(new[]
        {
            To(MenuPlace.Title, TitleEye, TitleAt, 42f),
            Before(MenuPlace.Screen, television, 0.87f, 40f),
            To(MenuPlace.Board, new Vector3(BoardX, 1.6f, -2.08f), new Vector3(BoardX, 1.6f, 0f), 42f),
            Before(MenuPlace.Upgrades, monitor, 1.05f, 40f),
            To(MenuPlace.Files, new Vector3(BoardX, 1.42f, -1.2f), new Vector3(BoardX, DeskTop, -0.42f), 42f),
        });
        go.transform.SetPositionAndRotation(TitleEye, Quaternion.LookRotation(TitleAt - TitleEye));
        camera.fieldOfView = 42f;
        return eyes;
    }
}
