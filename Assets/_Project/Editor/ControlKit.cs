using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The controls the operator's hands are on, and the console they are mounted in. Each is a prefab named
/// after its role, at its real size, which TripoMockupKit.Spawn uses instead of the Tripo part:
///   * modelled here (Models/Controls): the desk, the lit keys and their frames, dials, toggles, the key
///     switch, the purge box, the button that ends the run, the cartridges;
///   * cut out of the free Asset Store packs (Assets/_Licensed/AssetStore/Built, which git ignores):
///     buttons, knobs, levers, sliders, the breaker. The packs' parts are cleanly modelled but painted like
///     toys, so each loose piece is given one of our own worn materials. Without the packs Spawn falls back
///     to the Tripo parts (<see cref="Fallback"/>).
/// Everything is modelled lying on a desk: Y out of it, +Z away from the operator. A part that is set
/// into a surface by its face (LayInto, OnWall) is stood up at the end, so that its front looks to -Z.
/// </summary>
internal static class ControlKit
{
    const string OwnDir = "Assets/_Project/Models/Controls", MaterialDir = "Assets/_Project/Materials/Controls";
    const string StoreDir = StorePacks.Dir + "Built";
    const string Panel = StorePacks.Dir + "ControlPanel/prefagbs/ControlPanel.prefab";
    const string Shield = StorePacks.Dir + "ElectricalShield/Prefabs/Shield Metall rust.prefab";

    /// <summary>What stands in for a store part when the packs are not there.</summary>
    internal static readonly Dictionary<string, string> Fallback = new Dictionary<string, string>
    {
        ["MushroomHousing"] = "ButtonHousing", ["MushroomCap"] = "ButtonCap",
        ["StickBase"] = "LeverBase", ["Stick"] = "LeverHandle",
        ["BreakerBox"] = "KnifeBase", ["BreakerLever"] = "KnifeBlade",
    };

    static readonly Quaternion Upright = Quaternion.Euler(-90f, 0f, 0f);

    /// <summary>The prefab for a role, or null when the role is not one of ours (or its pack is missing).</summary>
    internal static GameObject Prefab(string role)
    {
        var own = AssetDatabase.LoadAssetAtPath<GameObject>($"{OwnDir}/{role}.prefab");
        return own != null ? own : AssetDatabase.LoadAssetAtPath<GameObject>($"{StoreDir}/{role}.prefab");
    }

    [MenuItem("Tools/Experiments/Build Controls")]
    public static void Build()
    {
        foreach (var dir in new[] { OwnDir, MaterialDir }) Folder(dir);
        BuildOwn();
        if (AssetDatabase.IsValidFolder(StorePacks.Dir.TrimEnd('/')))
        {
            StorePacks.Prepare();
            Folder(StoreDir);
            if (StorePacks.Has("ControlPanel")) BuildFromPanel();
            if (StorePacks.Has("ElectricalShield")) BuildBreaker();
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Builds the kit if it has not been built in this checkout yet.</summary>
    internal static void Ensure()
    {
        if (Prefab("Desk") == null || Prefab("StopBox") == null || Prefab("HeatScale") == null || Prefab("PaperBoard") == null || Prefab("ToneBoard") == null || (StorePacks.Has("ControlPanel") && Prefab("LeverHandle") == null)) Build();
    }

    internal static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        Directory.CreateDirectory(path);
        AssetDatabase.ImportAsset(path);
    }

    // ---------------------------------------------------------------- materials

    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    internal static Material Steel => Mat("Steel", new Color(0.46f, 0.45f, 0.42f), 0.85f, 0.62f);
    internal static Material DarkSteel => Mat("DarkSteel", new Color(0.16f, 0.16f, 0.155f), 0.7f, 0.55f);
    internal static Material Bakelite => Mat("Bakelite", new Color(0.032f, 0.03f, 0.028f), 0f, 0.78f);
    internal static Material Rubber => Mat("Rubber", new Color(0.03f, 0.03f, 0.031f), 0f, 0.38f);
    internal static Material Hole => Mat("Hole", new Color(0.006f, 0.006f, 0.006f), 0f, 0.2f);
    internal static Material Black => Mat("Black", new Color(0.02f, 0.018f, 0.016f), 0f, 0.3f);
    internal static Material Red => Mat("Red", new Color(0.5f, 0.022f, 0.014f), 0f, 0.8f);
    internal static Material Amber => Mat("Amber", new Color(0.62f, 0.27f, 0.02f), 0f, 0.7f);
    internal static Material Cream => Mat("Cream", new Color(0.5f, 0.45f, 0.33f), 0f, 0.62f);
    internal static Material Paint => Mat("White", new Color(0.7f, 0.68f, 0.58f), 0f, 0.4f);
    internal static Material Yellow => Mat("Yellow", new Color(0.6f, 0.4f, 0.03f), 0.1f, 0.55f);
    internal static Material Brass => Mat("Brass", new Color(0.62f, 0.45f, 0.18f), 0.75f, 0.6f);
    internal static Material Paper => Mat("Paper", new Color(0.62f, 0.57f, 0.44f), 0f, 0.2f);
    /// <summary>The console's own paint; every room mixes its own (see <see cref="PaintDesk"/>).</summary>
    internal static Material Enamel => Mat("Enamel", new Color(0.3f, 0.34f, 0.27f), 0.12f, 0.85f, "Office_Enamel", 1.3f, 0.8f);
    internal static Material Trim => Mat("Trim", new Color(0.12f, 0.125f, 0.115f), 0.35f, 0.75f, "Office_Enamel", 1.7f, 0.7f);

    /// <summary>
    /// One of the kit's materials: a colour under a worn surface whose alpha says where it is still
    /// shiny. glow lets a lamp behind the plastic through.
    /// </summary>
    internal static Material Mat(string name, Color colour, float metallic, float smooth, string texture = "Office_Wear", float tilesPerMetre = 5f, float bump = 0.6f, float glow = 0f)
    {
        if (materials.TryGetValue(name, out var known) && known != null) return known;
        var path = $"{MaterialDir}/Control_{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Folder(MaterialDir);
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smooth);
        mat.SetTexture("_BaseMap", OfficeTextureBuilder.Load(texture));
        mat.SetTexture("_BumpMap", OfficeTextureBuilder.Load(texture + "_N"));
        mat.SetTextureScale("_BaseMap", Vector2.one * tilesPerMetre);
        mat.SetFloat("_BumpScale", bump);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_SmoothnessTextureChannel", 1f);
        mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        mat.SetColor("_EmissionColor", colour * glow);
        if (glow > 0f) mat.EnableKeyword("_EMISSION"); else mat.DisableKeyword("_EMISSION");
        // Without a flag that says it glows, URP takes the keyword off again when the material is next checked.
        mat.globalIlluminationFlags = glow > 0f ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return materials[name] = mat;
    }

    /// <summary>A gauge's glass: all but clear, with the lamps' glints on it.</summary>
    internal static Material Glass
    {
        get
        {
            var glass = Mat("Glass", new Color(0.5f, 0.55f, 0.5f, 0.05f), 0f, 0.96f, "Office_Wear", 5f, 0f);
            glass.SetFloat("_Surface", 1f);
            glass.SetFloat("_Blend", 0f);
            glass.SetTexture("_BaseMap", null);
            glass.SetFloat("_SmoothnessTextureChannel", 0f);
            glass.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetFloat("_ZWrite", 0f);
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.renderQueue = 3000;
            return glass;
        }
    }

    /// <summary>The console in a room's own paint.</summary>
    internal static void PaintDesk(GameObject desk, string id, Color colour)
    {
        var paint = Mat("Enamel_" + id, colour, 0.12f, 0.85f, "Office_Enamel", 1.3f, 0.8f);
        foreach (var r in desk.GetComponentsInChildren<Renderer>(true))
        {
            var used = r.sharedMaterials;
            for (int i = 0; i < used.Length; i++) if (used[i] == Enamel) used[i] = paint;
            r.sharedMaterials = used;
        }
    }

    /// <summary>Another piece of furniture in the paint a room's desk was given.</summary>
    internal static void PaintLikeDesk(GameObject part, string id)
    {
        var paint = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/Control_Enamel_{id}.mat");
        if (part != null && paint != null) PaintDesk(part, id, paint.GetColor("_BaseColor"));
    }

    /// <summary>A key's plastic. GlowKit.Key takes the colour of its light from it.</summary>
    internal static Material KeyPlastic(Color colour) => Mat("Key_" + ColorUtility.ToHtmlStringRGB(colour), colour, 0f, 0.7f, "Office_Wear", 5f, 0.5f, 0.1f);

    // ---------------------------------------------------------------- writing

    /// <summary>Saves a part as a mesh and a prefab with one renderer and a box to grab it by. Returns the prefab's path.</summary>
    static string Save(string dir, string role, ShapeBuilder shape, System.Action<Transform> dress = null, bool collider = true)
    {
        var go = new GameObject(role);
        Fill(go, dir, role, shape);
        if (collider) go.AddComponent<BoxCollider>();
        dress?.Invoke(go.transform);
        var path = $"{dir}/{role}.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return path;
    }

    /// <summary>Saves a mesh baked from a store pack (PropKit) as a part, among the pack-derived ones.</summary>
    internal static void SaveBuilt(string role, Mesh mesh, Material[] used)
    {
        Folder(StoreDir);
        var go = new GameObject(role);
        Fill(go, StoreDir, role, mesh, used);
        go.AddComponent<BoxCollider>();
        PrefabUtility.SaveAsPrefabAsset(go, $"{StoreDir}/{role}.prefab");
        Object.DestroyImmediate(go);
    }

    internal static void Fill(GameObject go, string dir, string name, ShapeBuilder shape)
    {
        var mesh = shape.ToMesh(name, out var used);
        Fill(go, dir, name, mesh, used);
    }

    static void Fill(GameObject go, string dir, string name, Mesh mesh, Material[] used)
    {
        var path = $"{dir}/{name}.asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null)
        {
            // In place, so what already uses the mesh keeps it.
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            mesh = old;
        }
        else AssetDatabase.CreateAsset(mesh, path);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = used;
    }

    /// <summary>Printed or engraved lettering, em metres high, lying on the desk to be read from the seat (or on whatever turn makes the desk).</summary>
    internal static TextMeshPro Letters(Transform parent, string text, Vector3 local, Quaternion turn, float em, Color colour, float width = 0.1f)
    {
        var label = new GameObject("Letters").AddComponent<TextMeshPro>();
        label.transform.SetParent(parent, false);
        label.transform.localPosition = local;
        label.transform.localRotation = turn * Quaternion.Euler(90f, 0f, 0f);
        label.text = text;
        label.fontSize = em * 10f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = colour;
        label.rectTransform.sizeDelta = new Vector2(width, em * 1.6f);
        label.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return label;
    }

    internal static readonly Color Ink = new Color(0.09f, 0.08f, 0.07f), Chalk = new Color(0.62f, 0.6f, 0.5f);

    // ---------------------------------------------------------------- our own parts

    static void BuildOwn()
    {
        BuildDesk();
        BuildSideCabinet("SideCabinet", true);
        BuildSideCabinet("SideCabinetPlain", false);
        foreach (var (cols, rows) in new[] { (6, 1), (3, 2) }) BuildKeyFrame(cols, rows);

        // A key: a square of thick plastic on a stem, drawn in to its top, with a gap under it that the light comes out of.
        var key = new ShapeBuilder();
        key.At(0f, 0f, 0f).Plate(DarkSteel, 0.038f, 0.036f, 0.006f, 0.004f, 0.001f);
        key.At(0f, 0.005f, 0f).Plate(Mat("Key", Color.white, 0f, 0.7f), KeyWidth, KeyLength, 0.0165f, 0.0065f, 0.0032f, 0.0026f);
        Save(OwnDir, "Key", key);

        // Knobs' dials: a black disc marked for five settings from -120 to 120 degrees, and one for fine tuning.
        BuildDial("DialPlate", 5, 21);
        BuildDial("TuningPlate", 5, 21, "0", "25", "50", "75", "100");

        // The spectrum behind glass, from infrared to ultraviolet, and the pointer that runs along it.
        var spectrum = new ShapeBuilder();
        spectrum.Plate(DarkSteel, 0.232f, 0.034f, 0.003f, 0.004f, 0.0005f);
        spectrum.Frame(Steel, 0.236f, 0.038f, 0.0085f, 0.005f, 0.0055f, 0.0014f);
        for (int i = 0; i < 24; i++)
        {
            float t = i / 23f;
            var hue = Color.HSVToRGB(Mathf.Lerp(0f, 0.78f, Mathf.Clamp01((t - 0.08f) / 0.84f)), 0.95f, 0.55f * Mathf.Min(1f, 0.12f + 5f * Mathf.Min(t, 1f - t)));
            spectrum.At((t - 0.5f) * SpectrumLength, 0f, 0f).Plate(Mat("Spectrum" + i.ToString("00"), hue, 0f, 0.5f, "Office_Wear", 5f, 0.2f, 0.45f), SpectrumLength / 23f, 0.02f, 0.001f, 0.0002f, 0.0001f, 0f, 0.003f);
        }
        Save(OwnDir, "SpectrumStrip", spectrum, t =>
        {
            var hand = new ShapeBuilder();
            hand.Plate(Paint, 0.0024f, 0.0252f, 0.0012f, 0.0006f, 0.0004f);
            var pointer = new GameObject("Pointer");
            pointer.transform.SetParent(t, false);
            pointer.transform.localPosition = SpectrumAt(0.5f);
            Fill(pointer, OwnDir, "SpectrumPointer", hand);
        }, false);

        // A strip of embossed tape, as long as its words (TripoMockupKit.Tag writes them).
        var tape = new ShapeBuilder();
        tape.Plate(Rubber, 0.06f, 0.0165f, 0.0009f, 0.0014f, 0.0003f);
        var tag = new GameObject("Label");
        var strip = new GameObject("Tape");
        strip.transform.SetParent(tag.transform, false);
        Fill(strip, OwnDir, "Label", tape);
        PrefabUtility.SaveAsPrefabAsset(tag, $"{OwnDir}/Label.prefab");
        Object.DestroyImmediate(tag);

        // A toggle switch: a stamped plate, the nut that holds the switch, and its bat.
        const float nut = -0.0045f;
        var plate = new ShapeBuilder();
        plate.At(Vector3.zero, Upright).Plate(Steel, 0.056f, 0.09f, 0.0032f, 0.006f, 0.0011f);
        plate.Screw(Steel, Hole, 0f, 0.0032f, 0.037f, 0.0042f, 25f);
        plate.Screw(Steel, Hole, 0f, 0.0032f, -0.037f, 0.0042f, -50f);
        plate.At(Upright * new Vector3(0f, 0f, nut), Upright);
        plate.Turn(DarkSteel, 6, new Vector2(0.0125f, 0.003f), new Vector2(0.0125f, 0.0068f), new Vector2(0.0112f, 0.0078f));
        plate.Ring(Steel, 28, new Vector2(0.0084f, 0.007f), new Vector2(0.0084f, 0.0112f), new Vector2(0.0074f, 0.012f), new Vector2(0.0056f, 0.012f), new Vector2(0.0056f, 0.007f));
        plate.Turn(Hole, 20, new Vector2(0.0058f, 0.0096f), new Vector2(0.0058f, 0.0098f));
        Save(OwnDir, "TogglePlate", plate, t =>
        {
            Letters(t, "ON", Upright * new Vector3(0f, 0.0036f, 0.0185f), Upright, 0.01f, Ink, 0.05f);
            Letters(t, "OFF", Upright * new Vector3(0f, 0.0036f, -0.0265f), Upright, 0.01f, Ink, 0.05f);
        });
        var bat = new ShapeBuilder();
        bat.Turn(Steel, 28, new Vector2(0.0046f, -0.004f), new Vector2(0.0046f, 0.004f), new Vector2(0.0038f, 0.009f), new Vector2(0.0052f, 0.028f), new Vector2(0.0068f, 0.042f),
            new Vector2(0.0072f, 0.046f), new Vector2(0.0066f, 0.0498f), new Vector2(0.0048f, 0.0524f), new Vector2(0.0022f, 0.0535f), new Vector2(0f, 0.0537f));
        Save(OwnDir, "ToggleStick", bat, t =>
        {
            // More to take hold of than the bat itself.
            var box = t.GetComponent<BoxCollider>();
            box.size = new Vector3(0.026f, 0.06f, 0.026f);
        });

        // The key switch that arms the sources: a barrel in a yellow plate, and its key.
        var barrel = new ShapeBuilder();
        barrel.At(Vector3.zero, Upright).Plate(Yellow, 0.084f, 0.1f, 0.004f, 0.008f, 0.0013f);
        foreach (var x in new[] { -0.034f, 0.034f }) foreach (var z in new[] { -0.042f, 0.042f }) barrel.Screw(Steel, Hole, x, 0.004f, z, 0.0042f, x * 2000f + z * 900f);
        barrel.Turn(DarkSteel, 40, new Vector2(0.0245f, 0.003f), new Vector2(0.0245f, 0.007f), new Vector2(0.023f, 0.0085f));
        barrel.Ring(Steel, 40, new Vector2(0.0185f, 0.007f), new Vector2(0.0185f, 0.0135f), new Vector2(0.017f, 0.0155f), new Vector2(0.0125f, 0.0155f), new Vector2(0.0125f, 0.007f));
        barrel.Turn(Brass, 30, new Vector2(0.0126f, 0.013f), new Vector2(0.0126f, 0.0135f));
        Save(OwnDir, "KeyBarrel", barrel, t =>
        {
            Letters(t, "SAFE", Upright * new Vector3(-0.0235f, 0.0045f, 0.0315f), Upright, 0.0105f, Ink, 0.04f);
            Letters(t, "ARM", Upright * new Vector3(0.0235f, 0.0045f, 0.0315f), Upright, 0.0105f, Ink, 0.04f);
        });
        var turnKey = new ShapeBuilder();
        turnKey.At(0f, -0.004f, 0f).Turn(Steel, 16, new Vector2(0.0042f, 0f), new Vector2(0.0042f, 0.017f), new Vector2(0.0036f, 0.018f));
        turnKey.At(new Vector3(0f, 0.031f, -0.0016f), Quaternion.Euler(90f, 0f, 0f));
        turnKey.Ring(Steel, 32, new Vector2(0.0185f, 0.0004f), new Vector2(0.0185f, 0.0028f), new Vector2(0.0175f, 0.0032f), new Vector2(0.0085f, 0.0032f), new Vector2(0.0075f, 0.0028f), new Vector2(0.0075f, 0.0004f), new Vector2(0.0085f, 0f), new Vector2(0.0175f, 0f));
        Save(OwnDir, "SourceKey", turnKey, t =>
        {
            var box = t.GetComponent<BoxCollider>();
            box.size = new Vector3(0.042f, 0.056f, 0.03f);
        });

        // The purge station: a cast box in warning yellow, with a hood over its plunger.
        var purge = new ShapeBuilder();
        purge.Block(Yellow, new Vector3(0f, 0.11f, 0f), new Vector3(0.18f, 0.22f, 0.08f), 0.006f, Steel);
        purge.Block(DarkSteel, new Vector3(0f, 0.205f, -0.062f), new Vector3(0.17f, 0.006f, 0.06f), 0.001f);
        foreach (var x in new[] { -0.082f, 0.082f }) purge.Block(DarkSteel, new Vector3(x, 0.165f, -0.055f), new Vector3(0.005f, 0.08f, 0.04f), 0.001f);
        purge.At(new Vector3(0f, 0f, -0.04f), Upright);
        foreach (var x in new[] { -0.076f, 0.076f }) foreach (var z in new[] { 0.014f, 0.15f }) purge.Screw(Steel, Hole, x, 0f, z, 0.005f, x * 900f + z * 300f);
        purge.At(new Vector3(0f, 0.034f, -0.04f), Upright).Plate(Bakelite, 0.12f, 0.034f, 0.002f, 0.003f, 0.0008f);
        Save(OwnDir, "PurgeBox", purge, t => Letters(t, "PURGE", new Vector3(0f, 0.034f, -0.0425f), Upright, 0.026f, new Color(0.85f, 0.62f, 0.1f), 0.12f));

        // What ends the run: a cast box in warning yellow bolted to the desk's wing, a steel collar standing out of
        // it, and in that a red mushroom to be pushed down with a will.
        var stop = new ShapeBuilder();
        stop.Plate(DarkSteel, 0.14f, 0.166f, 0.004f, 0.01f, 0.001f);
        stop.Plate(Yellow, 0.128f, 0.154f, StopTop - 0.004f, 0.013f, 0.005f, 0.002f, 0.004f);
        foreach (var x in new[] { -0.05f, 0.05f }) foreach (var z in new[] { -0.063f, 0.063f }) stop.Screw(Steel, Hole, x, StopTop - 0.0004f, z, 0.0046f, x * 900f + z * 1300f);
        stop.At(0f, 0f, StopAhead).Ring(DarkSteel, 48, new Vector2(0.0465f, StopTop - 0.001f), new Vector2(0.0465f, StopTop + 0.009f), new Vector2(0.045f, StopTop + 0.0112f), new Vector2(0.0425f, StopTop + 0.0112f), new Vector2(0.0412f, StopTop + 0.009f), new Vector2(0.0412f, StopTop - 0.001f));
        stop.Turn(Hole, 40, new Vector2(0.0415f, StopTop - 0.001f), new Vector2(0.0415f, StopTop + 0.0004f));
        // Its nameplate, on the operator's side.
        stop.At(0f, 0f, -0.056f).Plate(Bakelite, 0.078f, 0.022f, 0.0018f, 0.003f, 0.0006f, 0f, StopTop - 0.0002f);
        Save(OwnDir, "StopBox", stop, t => Letters(t, "END RUN", new Vector3(0f, StopTop + 0.0019f, -0.056f), Quaternion.identity, 0.0155f, new Color(0.9f, 0.66f, 0.12f), 0.09f), false);
        var mushroom = new ShapeBuilder();
        mushroom.Turn(DarkSteel, 28, new Vector2(0.017f, -0.004f), new Vector2(0.017f, 0.014f));
        mushroom.Turn(Red, 56, new Vector2(0.03f, 0.0115f), new Vector2(0.0372f, 0.0125f), new Vector2(0.0385f, 0.0145f), new Vector2(0.0385f, 0.0205f), new Vector2(0.0372f, 0.025f), new Vector2(0.0335f, 0.0288f),
            new Vector2(0.027f, 0.0318f), new Vector2(0.018f, 0.0338f), new Vector2(0.009f, 0.0347f), new Vector2(0f, 0.035f));
        Save(OwnDir, "StopCap", mushroom);

        // A tape cartridge: a clip of tape behind a window, a paper label, a worn thumb grip.
        var clip = new ShapeBuilder();
        clip.At(new Vector3(0f, 0.035f, 0.009f), Upright).Plate(Mat("CartridgeShell", new Color(0.13f, 0.125f, 0.11f), 0f, 0.6f), 0.1f, 0.07f, 0.017f, 0.006f, 0.0022f);
        clip.Plate(Paper, 0.086f, 0.034f, 0.0004f, 0.002f, 0.0001f, 0f, 0.017f);
        clip.At(new Vector3(0f, 0.06f, 0.009f), Upright).Plate(Hole, 0.056f, 0.011f, 0.0003f, 0.003f, 0.0001f, 0f, 0.017f);
        foreach (var x in new[] { -0.017f, 0.017f })
            clip.At(new Vector3(x, 0.06f, 0.009f), Upright).Ring(Cream, 20, new Vector2(0.0046f, 0.0172f), new Vector2(0.0046f, 0.0178f), new Vector2(0.0026f, 0.0178f), new Vector2(0.0026f, 0.0172f));
        for (int i = 0; i < 7; i++)
            clip.At(new Vector3((i - 3) * 0.006f, 0.0085f, 0.009f), Upright).Plate(DarkSteel, 0.0026f, 0.009f, 0.001f, 0.001f, 0.0004f, 0f, 0.0168f);
        Save(OwnDir, "Cartridge", clip);

        // What stands painted in front of the temperature lever: a scale from deep blue to deep red, thin in the middle, where
        // the profile rests, and taller to either end.
        var scale = new ShapeBuilder();
        Color ice = new Color(0.33f, 0.52f, 0.6f), blue = new Color(0.015f, 0.09f, 0.5f), amber = new Color(0.62f, 0.4f, 0.1f), red = new Color(0.55f, 0.025f, 0.012f);
        for (int i = -8; i <= 8; i++)
        {
            float t = Mathf.Abs(i) / 8f;
            var paint = i == 0 ? Mat("Heat8", new Color(0.62f, 0.6f, 0.52f), 0f, 0.4f) : Mat("Heat" + (i + 8), i < 0 ? Color.Lerp(ice, blue, t) : Color.Lerp(amber, red, t), 0f, 0.4f);
            float tall = i == 0 ? 0.0165f : Mathf.Lerp(0.0045f, 0.0165f, t);
            scale.At(i * 0.0098f, 0f, -0.00825f + tall * 0.5f).Plate(paint, i == 0 ? 0.0022f : 0.0076f, tall, 0.0004f, 0.0005f, 0.0002f);
        }
        Save(OwnDir, "HeatScale", scale, t =>
        {
            Letters(t, "COLD", new Vector3(-0.044f, 0.0006f, 0.0068f), Quaternion.identity, 0.0088f, Chalk, 0.05f);
            Letters(t, "HOT", new Vector3(0.044f, 0.0006f, 0.0068f), Quaternion.identity, 0.0088f, Chalk, 0.05f);
        }, false);

        // A clipboard with a sheet on it: a worn hardboard, a sprung steel clip over the paper's upper edge, and the paper,
        // which gets its print as the room starts (PaperBoard).
        var board = new ShapeBuilder();
        board.Plate(Mat("Hardboard", new Color(0.2f, 0.115f, 0.055f), 0f, 0.42f), BoardWide, BoardLong, 0.0036f, 0.009f, 0.0012f);
        board.At(0f, 0.0036f, BoardLong * 0.5f - 0.0135f).Plate(Steel, 0.092f, 0.021f, 0.0016f, 0.003f, 0.0006f);
        board.At(0f, 0.0052f, BoardLong * 0.5f - 0.0125f).Plate(Steel, 0.078f, 0.0085f, 0.0062f, 0.0028f, 0.0026f);
        board.At(0f, 0.0046f, BoardLong * 0.5f - 0.0262f).Plate(DarkSteel, 0.086f, 0.0052f, 0.0022f, 0.0016f, 0.0009f);
        foreach (int s in new[] { -1, 1 }) board.At(0f, 0f, 0f).Screw(Steel, Hole, s * 0.0405f, 0.0051f, BoardLong * 0.5f - 0.0125f, 0.0032f, s * 40f);
        Save(OwnDir, "PaperBoard", board, t =>
        {
            var page = new GameObject("Page");
            page.transform.SetParent(t, false);
            page.transform.localPosition = new Vector3(0.0012f, 0.0043f, -0.0088f);
            page.transform.localRotation = Quaternion.Euler(90f, 0.6f, 0f);
            page.transform.localScale = new Vector3(0.297f * PaperSheet.Wide / PaperSheet.Tall, 0.297f, 1f);
            page.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = page.AddComponent<MeshRenderer>();
            r.sharedMaterial = Page;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        });

        BuildTones();

        // The plate over the lever with the protocol's name.
        var name = new ShapeBuilder();
        name.Plate(Brass, 0.3f, 0.062f, 0.002f, 0.004f, 0.0006f);
        foreach (int s in new[] { -1, 1 }) name.Screw(Steel, Hole, s * 0.141f, 0.0018f, 0f, 0.0042f, 35f * s);
        Save(OwnDir, "NamePlate", name, null, false);

        // A dial for the desk's face (Instruments prints its scale): a deep bezel, a lit card, a needle, a glass.
        var face = new ShapeBuilder();
        face.Ring(DarkSteel, 48, new Vector2(0.0615f, 0f), new Vector2(0.0615f, 0.006f), new Vector2(0.0595f, 0.0105f), new Vector2(0.0555f, 0.0125f), new Vector2(0.0515f, 0.0115f), new Vector2(0.0495f, 0.0085f), new Vector2(0.0495f, 0f));
        face.Turn(Mat("DialCard", new Color(0.56f, 0.5f, 0.36f), 0f, 0.25f, "Office_Wear", 5f, 0.2f, 0.16f), 48, new Vector2(0.0497f, 0f), new Vector2(0.0497f, 0.0035f));
        for (int i = 0; i < 3; i++)
        {
            var spot = Quaternion.Euler(0f, 60f + i * 120f, 0f) * Vector3.forward * 0.0565f;
            face.Screw(Steel, Hole, spot.x, 0.0121f, spot.z, 0.0026f, i * 50f);
        }
        Save(OwnDir, "PanelGauge", face, t =>
        {
            var hand = new ShapeBuilder();
            hand.Plate(Black, 0.0026f, 0.052f, 0.0008f, 0.0011f, 0.0003f);
            hand.At(0f, 0f, 0.0265f).Plate(Red, 0.0012f, 0.012f, 0.0008f, 0.0005f, 0.0003f);
            hand.At(0f, -0.0005f, -0.0115f).Turn(Bakelite, 24, new Vector2(0.0062f, 0f), new Vector2(0.0062f, 0.0026f), new Vector2(0.005f, 0.0036f));
            var needle = new GameObject("Needle");
            needle.transform.SetParent(t, false);
            var turned = new GameObject("Hand");
            turned.transform.SetParent(needle.transform, false);
            turned.transform.localPosition = new Vector3(0f, 0f, 0.0115f);
            needle.transform.localPosition = Vector3.up * 0.0056f;
            Fill(turned, OwnDir, "GaugeNeedle", hand);
            var glass = new ShapeBuilder();
            glass.Turn(Glass, 40, new Vector2(0.05f, 0.0088f), new Vector2(0.035f, 0.0098f), new Vector2(0.018f, 0.0103f), new Vector2(0f, 0.0105f));
            var pane = new GameObject("Glass");
            pane.transform.SetParent(t, false);
            Fill(pane, OwnDir, "GaugeGlass", glass);
            pane.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }, false);

        // The wire guard that keeps a sleeve off the burst button.
        var guard = new ShapeBuilder();
        guard.Hoop(Yellow, 0.064f, 0.0032f, 0.062f);
        for (int i = 0; i < 4; i++)
        {
            var out4 = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward * 0.064f;
            guard.Rod(Yellow, out4, out4 + Vector3.up * 0.062f, 0.0028f, 10);
            guard.At(out4, Quaternion.identity).Turn(Steel, 14, new Vector2(0.007f, 0f), new Vector2(0.007f, 0.002f), new Vector2(0.0055f, 0.003f));
            guard.At(0f, 0f, 0f);
        }
        Save(OwnDir, "BurstGuard", guard, null, false);
    }

    /// <summary>The tone board: how far apart its faders stand, how high their strips lie over the desk, how far a fader runs, and how far up the board from its middle.</summary>
    internal const float TonePitch = 0.049f, ToneTop = 0.036f, ToneTravel = 0.128f, ToneAhead = 0.03f;
    const float ToneWide = 0.324f, ToneLong = 0.284f, ToneBay = 0.232f, ToneBayAt = 0.0125f;

    /// <summary>The middle of a fader's travel on the board, in the board's space, and that of the strip it runs in.</summary>
    internal static Vector3 ToneAt(int i) => new Vector3((i - 2.5f) * TonePitch, ToneTop, ToneAhead);
    internal static Vector3 ToneStripAt(int i) => new Vector3((i - 2.5f) * TonePitch, 0f, ToneBayAt);

    /// <summary>Where a strip has its name, and the 0 and the 1 of its scale, in the strip's space.</summary>
    internal static Vector3 ToneNameAt => new Vector3(0f, ToneTop + 0.0014f, -ToneBay * 0.5f + 0.0155f);
    internal static Vector3 ToneMarkAt(float level) => new Vector3(-0.0135f, ToneTop + 0.0002f, ToneAhead - ToneBayAt + (level - 0.5f) * ToneTravel + (level > 0.5f ? 0.0078f : -0.0078f));

    /// <summary>
    /// The board that a voice's tone is mixed on: a cast box with six bays, a strip that fits in each of them with the slot
    /// of its fader, and the fader's cap. A bay without a strip shows the socket at its bottom.
    /// </summary>
    static void BuildTones()
    {
        var green = Mat("ToneCase", new Color(0.095f, 0.135f, 0.075f), 0.12f, 0.8f, "Office_Enamel", 2.2f, 0.8f);
        var face = Mat("ToneFace", new Color(0.125f, 0.17f, 0.1f), 0.15f, 0.72f, "Office_Enamel", 2.9f, 0.5f);
        const float side = 0.0135f, front = (ToneLong - ToneBay) * 0.5f + ToneBayAt, back = (ToneLong - ToneBay) * 0.5f - ToneBayAt;
        var box = new ShapeBuilder();
        box.Plate(DarkSteel, ToneWide + 0.006f, ToneLong + 0.006f, 0.0035f, 0.009f, 0.001f);
        box.Plate(green, ToneWide, ToneLong, 0.0045f, 0.007f, 0.0008f, 0f, 0.003f);
        // Its four walls, a little higher than the strips that lie between them.
        foreach (int s in new[] { -1, 1 }) box.At(s * (ToneWide - side) * 0.5f, 0f, 0f).Plate(green, side, ToneLong, ToneTop - 0.0015f, 0.004f, 0.0024f, 0f, 0.004f);
        box.At(0f, 0f, -(ToneLong - front) * 0.5f).Plate(green, ToneWide - 0.001f, front, ToneTop - 0.0017f, 0.004f, 0.0024f, 0f, 0.004f);
        box.At(0f, 0f, (ToneLong - back) * 0.5f).Plate(green, ToneWide - 0.001f, back, ToneTop - 0.0017f, 0.004f, 0.0024f, 0f, 0.004f);
        box.At(0f, 0f, 0f);
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 })
            box.Screw(Steel, Hole, s * (ToneWide * 0.5f - 0.0068f), ToneTop + 0.0022f, t * (ToneLong * 0.5f - 0.0085f), 0.0038f, s * 40f + t * 65f);
        // The bottom of the bays, the rails between them, and in each the socket that a strip is plugged into.
        box.At(0f, 0f, ToneBayAt).Plate(Hole, ToneWide - side * 1.6f, ToneBay + 0.004f, 0.0016f, 0.001f, 0.0002f, 0f, 0.0068f);
        for (int i = 0; i < 6; i++)
        {
            float x = (i - 2.5f) * TonePitch;
            if (i > 0) box.At(x - TonePitch * 0.5f, 0f, ToneBayAt).Plate(DarkSteel, 0.0022f, ToneBay, ToneTop - 0.0085f, 0.0008f, 0.0005f, 0f, 0.007f);
            box.At(x, 0f, ToneBayAt + 0.05f).Plate(DarkSteel, 0.026f, 0.05f, 0.007f, 0.002f, 0.0008f, 0f, 0.008f);
            for (int k = 0; k < 7; k++) box.At(x, 0f, ToneBayAt + 0.05f + (k - 3) * 0.0062f).Plate(Brass, 0.015f, 0.0022f, 0.0012f, 0.0005f, 0.0002f, 0f, 0.0148f);
            foreach (int t in new[] { -1, 1 }) box.At(x, 0f, ToneBayAt).Screw(Steel, Hole, 0f, 0.0084f, t * 0.1f, 0.0036f, i * 37f + t * 20f);
        }
        box.At(0f, 0f, -ToneLong * 0.5f + front * 0.5f + 0.0004f).Plate(Bakelite, 0.112f, 0.0205f, 0.0018f, 0.003f, 0.0006f, 0f, ToneTop + 0.0022f);
        Save(OwnDir, "ToneBoard", box, t => Letters(t, "INFLECTION", new Vector3(0f, ToneTop + 0.0043f, -ToneLong * 0.5f + front * 0.5f + 0.0004f), Quaternion.identity, 0.0142f, Chalk * 1.15f, 0.106f), false);

        // A strip: its plate, the raised frame round the slot, a scale from 0 to 1 beside it, a trimmer nobody needs, and a place for the name.
        const float at = ToneAhead - ToneBayAt, slot = ToneTravel + 0.03f;
        var strip = new ShapeBuilder();
        strip.Plate(face, TonePitch - 0.0032f, ToneBay - 0.002f, 0.0035f, 0.0016f, 0.0008f, 0f, ToneTop - 0.0035f);
        strip.At(0f, 0f, at).Frame(DarkSteel, 0.0166f, slot + 0.006f, 0.003f, 0.004f, 0.0033f, 0.0009f, ToneTop - 0.0004f);
        strip.Plate(Hole, 0.0112f, slot, 0.0006f, 0.002f, 0.0001f, 0f, ToneTop);
        for (int i = 0; i <= 10; i++)
            foreach (int s in new[] { -1, 1 })
            {
                float tall = i % 5 == 0 ? 0.0074f : 0.0044f;
                strip.At(s * (0.0098f + tall * 0.5f), 0f, at + (i / 10f - 0.5f) * ToneTravel).Plate(Paint, tall, i % 5 == 0 ? 0.0013f : 0.0009f, 0.0003f, 0.0002f, 0.0001f, 0f, ToneTop - 0.0001f);
            }
        strip.At(0.0128f, 0f, -ToneBay * 0.5f + 0.0325f).Turn(Brass, 20, new Vector2(0.0031f, ToneTop - 0.0002f), new Vector2(0.0031f, ToneTop + 0.0006f), new Vector2(0.0026f, ToneTop + 0.0009f));
        strip.Plate(Hole, 0.0044f, 0.0008f, 0.0002f, 0.0002f, 0.00005f, 0f, ToneTop + 0.0009f);
        foreach (int t in new[] { -1, 1 }) strip.At(0f, 0f, 0f).Screw(Steel, Hole, t * 0.0162f, ToneTop - 0.0002f, ToneBay * 0.5f - 0.0065f, 0.0027f, 30f + t * 50f);
        strip.At(0f, 0f, -ToneBay * 0.5f + 0.0155f).Plate(Bakelite, TonePitch - 0.0062f, 0.0165f, 0.0013f, 0.002f, 0.0005f, 0f, ToneTop - 0.0002f);
        Save(OwnDir, "ToneStrip", strip, null, false);

        // The cap: dark steel drawn in towards the top, ribbed across for the finger, with a white line where it points.
        var cap = new ShapeBuilder();
        cap.At(0f, 0f, 0f).Plate(DarkSteel, 0.0062f, 0.017f, 0.012f, 0.001f, 0.0004f, 0f, -0.001f);
        cap.Plate(DarkSteel, 0.031f, 0.037f, 0.0135f, 0.0038f, 0.0022f, 0.0026f, 0.0062f);
        foreach (int s in new[] { -1, 1 })
            for (int k = 0; k < 4; k++) cap.At(0f, 0f, s * (0.0036f + k * 0.0031f)).Plate(Steel, 0.0232f, 0.0014f, 0.0013f + k * 0.0004f, 0.0006f, 0.0005f, 0f, 0.0193f);
        cap.At(0f, 0f, 0f).Plate(Paint, 0.0236f, 0.0018f, 0.0009f, 0.0004f, 0.0002f, 0f, 0.0194f);
        Save(OwnDir, "ToneFader", cap, t =>
        {
            // Nearly the whole strip is good to take it by: it moves along with the cap, and stays on the board at either end.
            var grab = t.GetComponent<BoxCollider>();
            grab.center = new Vector3(0f, 0.011f, 0f);
            grab.size = new Vector3(TonePitch - 0.002f, 0.022f, 0.09f);
        });
    }

    /// <summary>The box that ends the run: how high its top is over the desk, and how far up the desk from its middle its button stands.</summary>
    internal const float StopTop = 0.034f, StopAhead = 0.018f;

    const float SpectrumLength = 0.212f;

    /// <summary>Where the spectrum's pointer stands, from its red end (0) to its violet end (1), in the strip's space.</summary>
    internal static Vector3 SpectrumAt(float t) => new Vector3((t - 0.5f) * SpectrumLength, 0.0044f, 0f);

    static void BuildDial(string role, int numbers, int marks, params string[] text)
    {
        var dial = new ShapeBuilder();
        dial.At(Vector3.zero, Upright).Turn(Bakelite, 48, new Vector2(0.066f, 0f), new Vector2(0.066f, 0.003f), new Vector2(0.0645f, 0.0045f));
        dial.Ring(Steel, 48, new Vector2(0.0645f, 0.004f), new Vector2(0.0665f, 0.0046f), new Vector2(0.0685f, 0.0036f), new Vector2(0.069f, 0f), new Vector2(0.0655f, 0f));
        for (int i = 0; i < marks; i++)
        {
            var turn = Quaternion.Euler(0f, Mathf.Lerp(-120f, 120f, i / (marks - 1f)), 0f);
            bool major = i % ((marks - 1) / (numbers - 1)) == 0;
            dial.At(Upright * (turn * new Vector3(0f, 0.0045f, major ? 0.0475f : 0.0492f)), Upright * turn).Plate(Paint, major ? 0.0022f : 0.001f, major ? 0.008f : 0.0045f, 0.0002f, 0.0002f, 0.0001f);
        }
        Save(OwnDir, role, dial, t =>
        {
            for (int i = 0; i < numbers; i++)
            {
                var at = Quaternion.Euler(0f, Mathf.Lerp(-120f, 120f, i / (numbers - 1f)), 0f) * Vector3.forward * 0.058f;
                string number = text.Length > 0 ? text[i] : (i + 1).ToString();
                Letters(t, number, Upright * (at + Vector3.up * 0.0049f), Upright, number.Length > 1 ? 0.0092f : 0.0115f, Chalk, 0.02f);
            }
        });
    }

    /// <summary>
    /// The frame a block of keys sits in: a dark well with a switch post for each key (all that shows
    /// where a key is not fitted) and a raised rim. The light is under the keys (GlowKit.Key).
    /// </summary>
    /// <summary>KeyTop: how high the top of a key is over its foot. KeyWidth, KeyLength: its cap at the bottom. KeyRim: how wide the frame's rim is.</summary>
    internal const float KeyPitchX = 0.058f, KeyPitchZ = 0.06f, KeyWell = 0.004f, KeyTop = 0.0215f, KeyWidth = 0.0495f, KeyLength = 0.0465f, KeyRim = 0.0065f;
    internal static Vector3 KeyAt(int cols, int rows, int i) =>
        new Vector3((i % cols - (cols - 1) * 0.5f) * KeyPitchX, KeyWell, ((rows - 1) * 0.5f - i / cols) * KeyPitchZ);

    static void BuildKeyFrame(int cols, int rows)
    {
        float width = cols * KeyPitchX + 0.02f, length = rows * KeyPitchZ + 0.016f;
        var frame = new ShapeBuilder();
        frame.Plate(DarkSteel, width - 0.004f, length - 0.004f, KeyWell, 0.006f, 0.0005f);
        frame.Frame(Steel, width, length, 0.0125f, 0.0085f, KeyRim, 0.0018f);
        for (int i = 0; i < cols * rows; i++)
        {
            var at = KeyAt(cols, rows, i);
            frame.At(at.x, 0f, at.z).Plate(Hole, 0.052f, 0.049f, 0.0003f, 0.004f, 0.0001f, 0f, KeyWell);
            frame.Turn(Bakelite, 12, new Vector2(0.0055f, KeyWell), new Vector2(0.0055f, KeyWell + 0.004f), new Vector2(0.0048f, KeyWell + 0.005f));
            if (i % cols > 0) frame.At(at.x - KeyPitchX * 0.5f, 0f, at.z).Plate(DarkSteel, 0.0032f, 0.05f, 0.0095f, 0.0012f, 0.0006f);
        }
        for (int r = 1; r < rows; r++) frame.At(0f, 0f, ((rows - 1) * 0.5f - r + 0.5f) * KeyPitchZ).Plate(Steel, width - 0.01f, 0.004f, 0.0105f, 0.001f, 0.0008f);
        Save(OwnDir, $"KeyFrame{cols}x{rows}", frame);
    }

    // ---------------------------------------------------------------- the console

    /// <summary>
    /// The console: a sloping steel deck bolted down in three plates between two cheeks, a rubber rest
    /// for the forearms, and the hutch the monitor stands in, with louvres in its face. Its deck is
    /// where the layouts expect it (0.72 m at the operator's side, 0.79 m under the hutch's face). The
    /// root's mesh is what controls are set down on, so all that stands proud of the deck is on a child.
    /// Depths are the room's own z in all four rooms, taken from the middle of the desk's.
    /// </summary>
    internal const float DeskFront = 0.3f, DeskBack = 1.5f;

    /// <summary>A place on the hutch's face, y metres over the floor, in the desk's space; FaceTurn stands a part on it.</summary>
    static Vector3 OnFace(float x, float y) => new Vector3(x, y, Mathf.Lerp(0.885f, 0.899f, (y - 0.792f) / 0.274f) - (DeskFront + DeskBack) * 0.5f);
    static readonly Quaternion FaceTurn = Quaternion.LookRotation(new Vector3(0f, 1.066f - 0.792f, 0.899f - 0.885f), new Vector3(0f, 0.899f - 0.885f, 0.792f - 1.066f));

    /// <summary>
    /// The dials in the hutch's face, two on either side of a brass plate with the protocol's name.
    /// They are children of the desk, PanelGauge_0... (ExperimentSceneBuilder.AddGauges wires them).
    /// </summary>
    internal static void Instruments(GameObject desk, string title, string line, Instrument[] instruments)
    {
        for (int i = 0; i < instruments.Length; i++)
        {
            var it = instruments[i];
            var gauge = TripoMockupKit.Spawn("PanelGauge", desk.transform, Vector3.zero).transform;
            gauge.name = "PanelGauge_" + i;
            float x = (i < 2 ? -1f : 1f) * (i == 0 || i == 3 ? 0.515f : 0.355f);
            gauge.localPosition = OnFace(x, 0.944f) + FaceTurn * Vector3.up * 0.003f;
            gauge.localRotation = FaceTurn;
            const float card = 0.0037f, half = NeedleGauge.Sweep * 0.5f;
            Letters(gauge, it.Name, new Vector3(0f, card, -0.0315f), Quaternion.identity, 0.0088f, Ink, 0.08f);
            for (int end = 0; end < 2; end++)
            {
                string text = end == 0 ? it.Low : it.High;
                float a = (end == 0 ? -half : half) * Mathf.Deg2Rad;
                Letters(gauge, text, new Vector3(Mathf.Sin(a) * 0.0275f, card, Mathf.Cos(a) * 0.0275f), Quaternion.identity, 0.0078f, Ink, 0.03f);
            }
            var marks = new GameObject("Scale");
            marks.transform.SetParent(gauge, false);
            var scale = new ShapeBuilder();
            const int steps = 30;
            for (int k = 0; k <= steps; k++)
            {
                float t = k / (float)steps;
                var turn = Quaternion.Euler(0f, Mathf.Lerp(-half, half, t), 0f);
                bool major = k % 5 == 0;
                scale.At(turn * new Vector3(0f, card - 0.0002f, major ? 0.0415f : 0.0432f), turn).Plate(Black, major ? 0.0016f : 0.0008f, major ? 0.0075f : 0.004f, 0.0003f, 0.0002f, 0.0001f);
                if (t < it.Red || k == steps) continue;
                turn = Quaternion.Euler(0f, Mathf.Lerp(-half, half, t + 0.5f / steps), 0f);
                scale.At(turn * new Vector3(0f, card - 0.0002f, 0.0467f), turn).Plate(Red, 0.0068f, 0.0028f, 0.0002f, 0.0001f, 0.0001f);
            }
            Fill(marks, OwnDir, $"GaugeScale_{(int)(it.Red * 100f)}", scale);
        }
        var plate = TripoMockupKit.Spawn("NamePlate", desk.transform, Vector3.zero).transform;
        plate.localPosition = OnFace(0f, 0.985f) + FaceTurn * Vector3.up * 0.003f;
        plate.localRotation = FaceTurn;
        Letters(plate, title, new Vector3(0f, 0.0022f, 0.0095f), Quaternion.identity, 0.0205f, Ink, 0.3f);
        Letters(plate, line, new Vector3(0f, 0.0022f, -0.0145f), Quaternion.identity, 0.0115f, Ink, 0.3f);
    }

    /// <summary>The clipboard (PaperBoard), in metres.</summary>
    internal const float BoardWide = 0.226f, BoardLong = 0.326f;

    /// <summary>What a printed sheet is made of: dull paper, a little uneven, whose picture is put on it in the game.</summary>
    static Material Page
    {
        get
        {
            var mat = Mat("Page", new Color(0.86f, 0.84f, 0.79f), 0f, 0.12f, "Office_Wear", 1f, 0.12f);
            mat.SetTexture("_BaseMap", null);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            return mat;
        }
    }

    /// <summary>How far a side cabinet's front panels stand before its middle.</summary>
    internal const float SideCabinetFront = 0.322f;

    static void BuildDesk()
    {
        const float mid = (DeskFront + DeskBack) * 0.5f, side = 0.854f, inside = 0.8f;
        Vector2 P(float z, float y) => new Vector2(z - mid, y);
        float Deck(float z) => Mathf.LerpUnclamped(0.72f, 0.792f, (z - 0.372f) / 0.513f);
        var slope = Quaternion.Euler(-Mathf.Atan2(0.072f, 0.513f) * Mathf.Rad2Deg, 0f, 0f);

        var body = new ShapeBuilder();
        // From under the lip, round it, up the deck and the hutch's face to its back.
        body.Sheet(Enamel, -inside, inside, P(0.372f, 0.62f), P(0.312f, 0.665f));
        body.Sheet(Steel, -inside, inside, P(0.312f, 0.665f), P(0.303f, 0.672f), P(0.3f, 0.682f));
        body.Sheet(Enamel, -inside, inside, P(0.3f, 0.682f), P(0.3f, 0.7f), P(0.306f, 0.712f), P(0.318f, 0.72f), P(0.372f, 0.72f));
        body.Sheet(Enamel, -inside, inside, P(0.372f, 0.72f), P(0.885f, 0.792f));
        body.Sheet(Enamel, -inside, inside, P(0.885f, 0.792f), P(0.899f, 1.066f));
        body.Sheet(Steel, -inside, inside, P(0.899f, 1.066f), P(0.903f, 1.078f), P(0.915f, 1.084f));
        body.Sheet(Trim, -inside, inside, P(0.915f, 1.084f), P(DeskBack, 1.084f));
        // Under it: two pedestals with room for the operator's knees between them.
        foreach (int s in new[] { -1, 1 })
        {
            float x0 = s < 0 ? -inside : 0.44f, x1 = s < 0 ? -0.44f : inside;
            body.Sheet(Trim, x0, x1, P(0.47f, 0f), P(0.47f, 0.08f), P(0.42f, 0.08f));
            body.Sheet(Enamel, x0, x1, P(0.42f, 0.08f), P(0.42f, 0.655f));
            float x = s * 0.44f;
            body.Quad(Enamel, new Vector3(x, 0f, 0.42f - mid), new Vector3(x, 0.72f, 0.42f - mid), new Vector3(x, 0.72f, 0.95f - mid), new Vector3(x, 0f, 0.95f - mid), Vector3.left * s);
        }
        body.Sheet(Trim, -0.44f, 0.44f, P(0.95f, 0f), P(0.95f, 0.72f));
        body.Sheet(Trim, -0.44f, 0.44f, P(0.95f, 0.7f), P(0.372f, 0.62f));
        foreach (int s in new[] { -1, 1 })
            body.Cheek(Enamel, Steel, s < 0 ? -side : inside, s < 0 ? -inside : side, 0.0035f,
                P(0.40f, 0f), P(DeskBack, 0f), P(DeskBack, 1.1f), P(0.892f, 1.1f), P(0.872f, 1.088f), P(0.85f, 0.862f), P(0.825f, 0.832f), P(0.33f, 0.764f), P(0.29f, 0.742f), P(0.29f, 0.665f), P(0.40f, 0.61f));

        var trim = new ShapeBuilder();
        // The forearm rest.
        trim.At(0f, 0.703f, 0.336f - mid).Plate(Rubber, 1.592f, 0.07f, 0.034f, 0.02f, 0.014f);
        // The deck's plates, with a dark seam between them and a screw in every corner. The right wing is the wider one: it
        // carries the button that ends the run, near enough for a palm from where the operator starts.
        foreach (var (x0, x1, paint) in new[] { (-0.795f, -0.603f, Trim), (-0.599f, 0.571f, Enamel), (0.575f, 0.795f, Trim) })
        {
            const float z0 = 0.378f, z1 = 0.878f;
            float zc = (z0 + z1) * 0.5f, w = x1 - x0, l = (z1 - z0) / Mathf.Cos(slope.eulerAngles.x * Mathf.Deg2Rad);
            trim.At(new Vector3((x0 + x1) * 0.5f, Deck(zc), zc - mid), slope).Plate(paint, w, l, 0.0016f, 0.004f, 0.0009f);
            int across = w > 0.5f ? 4 : 2;
            for (int i = 0; i < across; i++)
                foreach (float end in new[] { -1f, 1f })
                    trim.Screw(Steel, Hole, Mathf.Lerp(-w * 0.5f + 0.014f, w * 0.5f - 0.014f, i / (across - 1f)), 0.0014f, end * (l * 0.5f - 0.013f), 0.0048f, i * 73f + end * 40f + x0 * 90f);
        }
        // Speaker slots in the left wing, louvres in the right.
        for (int i = 0; i < 9; i++)
            foreach (int s in new[] { -1, 1 })
            {
                float z = 0.72f + i * 0.0145f;
                trim.At(new Vector3(s < 0 ? -0.699f : 0.685f, Deck(z) + 0.0014f, z - mid), slope).Plate(Hole, 0.13f - (s < 0 ? Mathf.Abs(i - 4) * 0.011f : 0f), 0.0055f, 0.0005f, 0.0026f, 0.0001f);
            }
        // The hutch's face: a dark panel for the instruments, vents at both ends.
        var up = FaceTurn;
        float Face(float y) => OnFace(0f, y).z;
        trim.At(new Vector3(0f, 0.936f, Face(0.936f)), up).Plate(Trim, 1.2f, 0.225f, 0.003f, 0.008f, 0.0012f);
        for (int i = 0; i < 6; i++) foreach (float end in new[] { -1f, 1f }) trim.Screw(Steel, Hole, -0.585f + i * 0.234f, 0.0028f, end * 0.098f, 0.0045f, i * 57f + end * 20f);
        foreach (int s in new[] { -1, 1 })
            for (int i = 0; i < 11; i++)
            {
                float y = 0.845f + i * 0.0175f;
                trim.At(new Vector3(s * 0.7f, y, Face(y)), up * Quaternion.Euler(-24f, 0f, 0f)).Plate(Trim, 0.15f, 0.016f, 0.003f, 0.001f, 0.0008f);
                trim.At(new Vector3(s * 0.7f, y - 0.0085f, Face(y - 0.0085f)), up).Plate(Hole, 0.15f, 0.006f, 0.0008f, 0.001f, 0.0002f);
            }
        // The pedestals: a door in each, with a handle and hinges.
        trim.At(0f, 0f, 0f);
        foreach (int s in new[] { -1, 1 })
        {
            trim.Block(Enamel, new Vector3(s * 0.62f, 0.37f, 0.414f - mid), new Vector3(0.32f, 0.5f, 0.014f), 0.003f, Steel);
            float hx = s * 0.505f;
            trim.Rod(Steel, new Vector3(hx, 0.4f, 0.37f - mid), new Vector3(hx, 0.52f, 0.37f - mid), 0.0065f);
            foreach (float y in new[] { 0.41f, 0.51f }) trim.Rod(Steel, new Vector3(hx, y, 0.408f - mid), new Vector3(hx, y, 0.37f - mid), 0.005f, 10);
            foreach (float y in new[] { 0.19f, 0.55f }) trim.Rod(DarkSteel, new Vector3(s * 0.783f, y - 0.03f, 0.405f - mid), new Vector3(s * 0.783f, y + 0.03f, 0.405f - mid), 0.007f, 10);
        }

        Save(OwnDir, "Desk", body, t =>
        {
            var child = new GameObject("Trim");
            child.transform.SetParent(t, false);
            Fill(child, OwnDir, "DeskTrim", trim);
        });
    }

    /// <summary>The cabinet that stands at either end of the desk: two drawers over a louvred door, in the desk's paint. Without drawers its upper half is one flat panel, for a dial.</summary>
    static void BuildSideCabinet(string role, bool drawers)
    {
        const float front = -0.31f;
        var c = new ShapeBuilder();
        c.Block(Trim, new Vector3(0f, 0.04f, 0.015f), new Vector3(0.57f, 0.08f, 0.56f));
        c.Block(Enamel, new Vector3(0f, 0.495f, 0f), new Vector3(0.62f, 0.83f, 0.62f), 0.005f, Steel);
        c.At(0f, 0.91f, 0f).Plate(Trim, 0.644f, 0.644f, 0.034f, 0.012f, 0.005f);
        // A steel lip round the top, worn bright where things are dragged over it.
        c.At(0f, 0.906f, 0f).Frame(Steel, 0.652f, 0.652f, 0.03f, 0.014f, 0.006f, 0.0025f);
        for (int i = 0; i < 4; i++) c.At(0f, 0f, 0f).Screw(Steel, Hole, (i % 2 == 0 ? -1f : 1f) * 0.29f, 0.9432f, (i < 2 ? -1f : 1f) * 0.29f, 0.0055f, i * 61f + 20f);
        if (!drawers)
        {
            c.At(new Vector3(0f, 0.6935f, front), Upright).Plate(Hole, 0.572f, 0.392f, 0.0008f, 0.003f, 0.0002f);
            c.Plate(Enamel, 0.56f, 0.383f, 0.012f, 0.005f, 0.0035f);
            for (int i = 0; i < 6; i++) c.Screw(Steel, Hole, (i % 3 - 1) * 0.262f, 0.0122f, (i < 3 ? -1f : 1f) * 0.174f, 0.0055f, i * 47f);
        }
        foreach (var (low, high) in drawers ? new[] { (0.7f, 0.885f), (0.502f, 0.687f), (0.112f, 0.489f) } : new[] { (0.112f, 0.489f) })
        {
            float mid = (low + high) * 0.5f, tall = high - low;
            c.At(new Vector3(0f, mid, front), Upright).Plate(Hole, 0.572f, tall + 0.009f, 0.0008f, 0.003f, 0.0002f);
            c.Plate(Enamel, 0.56f, tall, 0.012f, 0.005f, 0.0035f);
            bool door = tall > 0.3f;
            // The pull: a bar on two feet, across a drawer, upright on the door.
            var along = door ? Vector3.up : Vector3.right;
            var at = door ? new Vector3(0.235f, high - 0.12f, front - 0.042f) : new Vector3(0f, mid - 0.012f, front - 0.042f);
            float half = door ? 0.062f : 0.075f;
            c.At(0f, 0f, 0f).Rod(Steel, at - along * half, at + along * half, 0.0068f, 14);
            foreach (float s in new[] { -0.8f, 0.8f }) c.Rod(DarkSteel, at + along * half * s, at + along * half * s + Vector3.forward * 0.034f, 0.005f, 10);
            // A card in its brass holder, and the lock.
            float cardY = door ? high - 0.05f : high - 0.036f;
            c.At(new Vector3(door ? -0.16f : 0f, cardY, front - 0.0115f), Upright).Frame(Brass, 0.092f, 0.036f, 0.0032f, 0.003f, 0.005f, 0.001f);
            c.Plate(Paper, 0.084f, 0.028f, 0.001f, 0.001f, 0.0002f);
            c.At(new Vector3(0.235f, door ? high - 0.045f : mid + 0.045f, front - 0.011f), Upright).Turn(Steel, 20, new Vector2(0.0095f, 0f), new Vector2(0.0095f, 0.003f), new Vector2(0.008f, 0.0045f), new Vector2(0f, 0.0045f));
            c.Plate(Hole, 0.0022f, 0.008f, 0.0049f, 0.001f, 0.0001f);
            if (!door) continue;
            for (int i = 0; i < 7; i++)
            {
                float y = low + 0.06f + i * 0.021f;
                c.At(new Vector3(-0.05f, y, front - 0.0115f), Upright).Plate(Hole, 0.3f, 0.011f, 0.0014f, 0.004f, 0.0002f);
                c.At(new Vector3(-0.05f, y + 0.0045f, front - 0.0105f), Upright * Quaternion.Euler(28f, 0f, 0f)).Plate(Enamel, 0.3f, 0.012f, 0.0025f, 0.004f, 0.0008f);
            }
            foreach (float y in new[] { low + 0.05f, high - 0.05f }) c.At(0f, 0f, 0f).Rod(DarkSteel, new Vector3(-0.286f, y - 0.026f, front - 0.008f), new Vector3(-0.286f, y + 0.026f, front - 0.008f), 0.007f, 10);
        }
        Save(OwnDir, role, c);
    }

    // ---------------------------------------------------------------- parts of the store packs

    /// <summary>One of our materials for a pack's piece, by the colour it was painted.</summary>
    static Material Dress(ShapeBuilder.Piece piece)
    {
        Color.RGBToHSV(piece.colour, out float hue, out float saturation, out float value);
        if (saturation > 0.45f && value > 0.22f) return hue < 0.045f || hue > 0.93f ? Red : hue < 0.17f ? Amber : Cream;
        return value > 0.3f ? Steel : value > 0.2f ? DarkSteel : Bakelite;
    }

    static readonly Dictionary<string, List<ShapeBuilder.Piece>> cut = new Dictionary<string, List<ShapeBuilder.Piece>>();

    static List<ShapeBuilder.Piece> Node(string node) =>
        cut.TryGetValue(node, out var pieces) ? pieces : cut[node] = ShapeBuilder.Pieces(Panel, node);

    /// <summary>Where a pack model's origin goes: its middle in x and z, y metres up in the pack's own space; the pack's front is +Z.</summary>
    static Matrix4x4 From(Bounds b, float y, float scale, float turn = 180f) =>
        Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f), Vector3.one * scale) * Matrix4x4.Translate(-new Vector3(b.center.x, y, b.center.z));

    static void BuildFromPanel()
    {
        cut.Clear();
        var upright = Matrix4x4.Rotate(Upright);
        Bounds Of(string node) => Node(node).Select(p => p.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });

        // A round push button: a steel collar, and a cap that stands out of it.
        var ring = Of("Circle.060");
        var housing = new ShapeBuilder { at = upright * From(ring, ring.min.y, 1.15f) };
        foreach (var p in Node("Circle.060")) housing.Add(p, Steel);
        housing.at = upright;
        housing.Turn(Hole, 32, new Vector2(0.044f, 0f), new Vector2(0.044f, 0.004f));
        Save(StoreDir, "ButtonHousing", housing);
        var cap = Of("Circle.059");
        var button = new ShapeBuilder { at = From(cap, cap.max.y - 0.03f, 1.15f) };
        foreach (var p in Node("Circle.059")) button.Add(p, Red);
        Save(StoreDir, "ButtonCap", button);

        // An emergency button: the same on a sprung stem, on a yellow plate.
        const float small = 0.76f;
        var mushroom = Node("Circle.048");
        var head = mushroom.OrderBy(p => p.bounds.center.y).Last();
        var bowl = Of("Circle.048");
        var stem = mushroom.Where(p => p != head).ToList();
        float stemTop = stem.Max(p => p.bounds.max.y);
        var station = new ShapeBuilder { at = upright };
        station.Plate(Yellow, 0.134f, 0.134f, 0.004f, 0.012f, 0.0014f);
        foreach (var x in new[] { -0.057f, 0.057f }) foreach (var z in new[] { -0.057f, 0.057f }) station.Screw(Steel, Hole, x, 0.004f, z, 0.0045f, x * 1500f + z * 700f);
        station.at = upright * Matrix4x4.Translate(Vector3.up * 0.0036f) * From(bowl, bowl.min.y, small);
        foreach (var p in stem) station.Add(p, p.bounds.size.x > 0.1f ? DarkSteel : Steel);
        Save(StoreDir, "MushroomHousing", station);
        var plunger = new ShapeBuilder { at = From(head.bounds, stemTop - 0.012f / small, small) };
        plunger.at = Matrix4x4.Scale(new Vector3(1.18f, 1f, 1.18f)) * plunger.at;
        plunger.Add(head, Red);
        Save(StoreDir, "MushroomCap", plunger);

        // A fluted knob; the notch in it is where it points, so that is turned to 12 o'clock and painted.
        var fluted = Node("Circle.054");
        var notch = fluted.OrderBy(p => p.triangles).First();
        var whole = Of("Circle.054");
        var way = notch.bounds.center - whole.center;
        float heading = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        var knob = new ShapeBuilder { at = From(whole, whole.min.y, 0.88f, -heading) };
        foreach (var p in fluted) if (p != notch) knob.Add(p, Bakelite);
        float top = whole.size.y * 0.88f;
        knob.At(0f, top - 0.0006f, 0.0235f).Plate(Paint, 0.0036f, 0.024f, 0.0011f, 0.0012f, 0.0004f);
        knob.At(0f, 0f, 0f).Turn(Steel, 40, new Vector2(0.0125f, top - 0.0012f), new Vector2(0.0125f, top + 0.0002f), new Vector2(0.0115f, top + 0.0008f));
        Save(StoreDir, "Knob", knob);

        // The experiment's lever: a ball on a tapered shaft in a rubber boot on a bolted plate.
        Lever("LeverBase", "LeverHandle", "Circle.043", "Circle.062", "Plane.104", 1.16f);
        // The source's stick: the same mounting with a cylinder grip.
        Lever("StickBase", "Stick", "Circle.045", "Circle.061", "Plane.141", 0.9f);

        // A slider: its track, marked at the five detents its knob runs through, and the knob.
        var slot = Of("Plane.118");
        var track = new ShapeBuilder { at = From(slot, slot.min.y, 1f) };
        foreach (var p in Node("Plane.118")) track.Add(p, DarkSteel);
        for (int i = 0; i < 9; i++)
            foreach (int s in new[] { -1, 1 })
                track.At(s * 0.0225f, slot.size.y - 0.0002f, Mathf.Lerp(-0.35f, 0.35f, i / 8f) * slot.size.z).Plate(Paint, i % 2 == 0 ? 0.011f : 0.006f, 0.0014f, 0.0004f, 0.0002f, 0.0001f);
        Save(StoreDir, "SliderTrack", track);
        var grip = Node("Plane.119");
        var grab = Of("Plane.119");
        // TripoThermalMockup.PlaceSlider stands the knob 0.6 of the track's height up it.
        var fader = new ShapeBuilder { at = Matrix4x4.Scale(new Vector3(1.35f, 1f, 1.12f)) * From(grab, slot.min.y + slot.size.y * 0.6f, 1f) };
        foreach (var p in grip) fader.Add(p, p.triangles > 600 ? Cream : p.bounds.min.y > grab.max.y - 0.02f ? Red : Steel);
        Save(StoreDir, "SliderKnob", fader);
    }

    /// <summary>A lever and its mounting. TripoMockupKit.StackOn stands the lever 0.8 of the mounting's height up it: that is where it swings.</summary>
    static void Lever(string baseRole, string handleRole, string handle, string boot, string plate, float scale)
    {
        var foot = Node(plate).Concat(Node(boot)).Select(p => p.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        var mount = new ShapeBuilder { at = From(foot, foot.min.y, scale) };
        foreach (var p in Node(plate)) mount.Add(p, p.triangles > 60 ? Steel : DarkSteel);
        foreach (var p in Node(boot)) mount.Add(p, Rubber);
        Save(StoreDir, baseRole, mount);

        var stick = new ShapeBuilder { at = From(foot, foot.min.y + foot.size.y * 0.8f, scale) };
        foreach (var p in Node(handle))
        {
            // The grip and the shaft are one piece in one of them: painted red above, steel below.
            if (Node(handle).Count == 1) SplitAt(stick, p, p.bounds.min.y + p.bounds.size.y * 0.565f, Bakelite, Red);
            else stick.Add(p, p.bounds.min.y > foot.max.y ? Red : Steel);
        }
        Save(StoreDir, handleRole, stick);
    }

    /// <summary>Adds a piece in one material below a height and another above it.</summary>
    static void SplitAt(ShapeBuilder shape, ShapeBuilder.Piece piece, float y, Material below, Material above)
    {
        foreach (var material in new[] { below, above })
        {
            var half = new ShapeBuilder.Piece { node = piece.node, material = piece.material };
            for (int i = 0; i < piece.v.Count; i += 3)
            {
                float middle = (piece.v[i].y + piece.v[i + 1].y + piece.v[i + 2].y) / 3f;
                if (middle > y != (material == above)) continue;
                for (int k = 0; k < 3; k++) { half.v.Add(piece.v[i + k]); half.n.Add(piece.n[i + k]); half.uv.Add(piece.uv[i + k]); }
            }
            shape.Add(half, material);
        }
    }

    /// <summary>The swing of the breaker's lever from OFF, hanging down, up to ON (degrees about its right).</summary>
    internal const float BreakerSwing = 136f;

    /// <summary>
    /// The hall lights' breaker: the pack's fuse box without its door, in its own materials, and its
    /// lever apart, hung on a "Hinge" in the box.
    /// </summary>
    static void BuildBreaker()
    {
        const float scale = 0.42f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Shield);
        if (prefab == null) return;
        var lever = new[] { "Main Knob", "Sphere001", "Rings" };
        var nodes = prefab.GetComponentsInChildren<MeshFilter>(true).Select(f => f.name).Distinct().Where(n => n != "Cup" && n != "lock" && !lever.Contains(n)).ToArray();
        var box = ShapeBuilder.Pieces(Shield, nodes);
        var arm = ShapeBuilder.Pieces(Shield, lever);
        if (box.Count == 0 || arm.Count == 0) return;
        var whole = box.Select(p => p.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        var ball = arm.Where(p => p.node == "Sphere001").Select(p => p.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        // The switch's curved face is symmetrical: the lever hangs from its middle, a little inside it.
        var face = box.Where(p => p.node == "Main Switch").Select(p => p.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        var hinge = new Vector3(ball.center.x - 0.158f, face.center.y - 0.005f, ball.center.z);
        // The box's door side is +X.
        Matrix4x4 To(Vector3 origin) => Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Vector3.one * scale) * Matrix4x4.Translate(-origin);
        var foot = new Vector3(whole.center.x, whole.min.y, whole.center.z);
        var shell = new ShapeBuilder { at = To(foot) };
        foreach (var p in box) shell.Add(p);
        Save(StoreDir, "BreakerBox", shell, t =>
        {
            var pin = new GameObject("Hinge").transform;
            pin.SetParent(t, false);
            pin.localPosition = To(foot).MultiplyPoint3x4(hinge);
        });
        var swing = new ShapeBuilder { at = To(hinge) };
        foreach (var p in arm) swing.Add(p, p.node == "Sphere001" ? Red : p.node == "Rings" ? Steel : null);
        Save(StoreDir, "BreakerLever", swing);
    }
}
