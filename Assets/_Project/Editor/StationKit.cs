using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The countermeasure stations on the walls (CountermeasureStation): one machine per protocol on the same
/// plate, a glass on the left that shows what is wrong, the room's own controls in the middle, and on the
/// right the heavy handle that tests the setting. Everything the operator needs to know is on the plate
/// itself: the terminal is behind them. No scale has a number on it: there is nothing to remember.
/// Modelled in code, in metres, with no store pack. A station stands on the wall by its middle, its front
/// to its own -Z, X to the operator's right.
/// </summary>
internal static class StationKit
{
    const string MeshDir = "Assets/_Project/Models/Controls/Stations", MaterialDir = "Assets/_Project/Materials/Controls/";
    /// <summary>Half the size of the plate, and how far its face stands off the wall.</summary>
    internal const float HalfWidth = 0.49f, HalfHeight = 0.245f;
    const float Face = 0.02f;

    /// <summary>A part modelled with Y out of its surface, stood on the wall.</summary>
    static readonly Quaternion Upright = Quaternion.Euler(-90f, 0f, 0f);

    static Transform root;
    static string kind;

    /// <summary>Fills an empty place on the wall (OfficeKit.Countermeasures) with the station of a protocol. id: whose desk paint it wears.</summary>
    internal static CountermeasureStation Build(Transform place, Protocol protocol, string id)
    {
        root = place;
        kind = protocol.ToString();
        ControlKit.Folder(MeshDir);
        Plate(id);
        var station = protocol switch
        {
            Protocol.Thermal => Air(),
            Protocol.Chemical => Neutralizer(),
            Protocol.Phonetic => Wave(),
            _ => Shields(),
        };
        station.ConfigureClimate(Climate(protocol switch { Protocol.Thermal => 0, Protocol.Chemical => 1, Protocol.Phonetic => 2, _ => 3 }));
        // They are all worked from one place, before the middle of it, stooping a little so as to face it squarely
        // (OperatorWalk.Place stands to the left of a point, with the eyes half a metre over it).
        var stand = new GameObject("Stand").transform;
        stand.SetParent(root, false);
        stand.localPosition = new Vector3(0.14f, -0.34f, 0f);
        foreach (var control in root.GetComponentsInChildren<PanelControl>())
        {
            control.ConfigureStand(stand, root, new Vector2(0.49f, 0.245f));
            control.ConfigureMounts();
        }
        return station;
    }

    // ---------------------------------------------------------------- putting parts on it

    /// <summary>A place on the plate, metres from its middle and out of its face.</summary>
    static Vector3 On(float x, float y, float proud = 0f) => new Vector3(x, y, -(Face + proud));

    static Transform Mount(string name, float x, float y, float proud = 0f, Transform parent = null)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent != null ? parent : root, false);
        t.localPosition = parent != null ? new Vector3(x, y, -proud) : On(x, y, proud);
        return t;
    }

    /// <summary>A modelled part, its Y out of the plate.</summary>
    static GameObject Part(string name, ShapeBuilder shape, Transform mount, bool grab = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(mount, false);
        go.transform.localRotation = Upright;
        ControlKit.Fill(go, MeshDir, name, shape);
        if (grab) go.AddComponent<BoxCollider>();
        return go;
    }

    static void Text(string text, float x, float y, float em, Color colour, float proud = 0.0006f, float width = 0.4f) =>
        ControlKit.Letters(root, text, On(x, y, proud), Upright, em, colour, width).name = "Stencil";

    static Material Pane(string name, string shader, System.Action<Material> setup = null)
    {
        var path = $"{MaterialDir}Station_{name}.mat";
        var found = Shader.Find(shader);
        if (found == null) { Debug.LogError("Shader not found: " + shader); found = Shader.Find("Universal Render Pipeline/Unlit"); }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(found); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = found;
        var (noise, flow, decay, crystal) = VfxTextureBuilder.Generate();
        if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noise);
        if (mat.HasProperty("_FlowTex")) mat.SetTexture("_FlowTex", flow);
        if (mat.HasProperty("_DecayTex")) mat.SetTexture("_DecayTex", decay);
        if (mat.HasProperty("_CrystalTex")) mat.SetTexture("_CrystalTex", crystal);
        setup?.Invoke(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>A flat pane with a picture on it.</summary>
    static Renderer Glass(string name, float x, float y, float width, float height, float proud, Material picture)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = On(x, y, proud);
        go.transform.localScale = new Vector3(width, height, 1f);
        go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = picture;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    static Light Lamp(float x, float y)
    {
        var l = new GameObject("Light_Glass").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.transform.localPosition = On(x, y, 0.15f);
        l.type = LightType.Point;
        l.intensity = 0.02f;
        l.range = 0.75f;
        l.shadows = LightShadows.None;
        return l;
    }

    /// <summary>The wall round it: a box the Climate shader paints inside, and what comes off it.</summary>
    static StationClimate Climate(int kindOf)
    {
        var holder = new GameObject("Climate");
        holder.transform.SetParent(root, false);
        var box = new GameObject("ClimateBox");
        box.transform.SetParent(holder.transform, false);
        box.transform.localScale = new Vector3(HalfWidth * 2f + 1.7f, HalfHeight * 2f + 1.6f, 0.3f);
        box.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var r = box.AddComponent<MeshRenderer>();
        r.sharedMaterial = Pane("Climate_" + kind, "SCP/Stations/Climate", m =>
        {
            m.SetFloat("_Kind", kindOf);
            m.SetVector("_Half", new Vector4(HalfWidth, HalfHeight));
            m.SetVector("_Signs", Vector4.zero);
        });
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        var climate = holder.AddComponent<StationClimate>();
        climate.Configure(r, InterferenceRigBuilder.Vapour(holder.transform), new Vector2(HalfWidth, HalfHeight));
        return climate;
    }

    // ---------------------------------------------------------------- what they share

    /// <summary>The plate: a steel tray with the room's enamel let into it, bolted on, and a gutter along the bottom for the instructions.</summary>
    static void Plate(string id)
    {
        var s = new ShapeBuilder();
        s.Plate(ControlKit.DarkSteel, HalfWidth * 2f, HalfHeight * 2f, 0.016f, 0.014f, 0.004f);
        s.Plate(ControlKit.Enamel, HalfWidth * 2f - 0.024f, HalfHeight * 2f - 0.024f, 0.005f, 0.009f, 0.002f, 0f, 0.015f);
        foreach (int x in new[] { -1, 1 })
            foreach (int y in new[] { -1, 1 })
                s.Screw(ControlKit.Steel, ControlKit.Hole, x * (HalfWidth - 0.028f), 0.0198f, y * (HalfHeight - 0.028f), 0.0062f, x * 40f + y * 25f);
        var plate = Part("StationPlate", s, root);
        ControlKit.PaintLikeDesk(plate, id);
    }

    static void Title(string name, string how, float aside = 0f)
    {
        var s = new ShapeBuilder();
        s.Plate(ControlKit.Brass, 0.25f, 0.03f, 0.0018f, 0.003f, 0.0006f);
        foreach (int x in new[] { -1, 1 }) s.Screw(ControlKit.Steel, ControlKit.Hole, x * 0.1175f, 0.0016f, 0f, 0.003f, 30f * x);
        Part("StationName", s, Mount("Name", 0f, 0.208f));
        Text(name, 0f, 0.208f, 0.0165f, ControlKit.Ink, 0.0026f);

        var card = new ShapeBuilder();
        card.Plate(ControlKit.Mat("StationCard", new Color(0.66f, 0.6f, 0.44f), 0f, 0.35f, "Office_Wear", 5f, 0.3f, 0.2f), 0.9f, 0.038f, 0.0014f, 0.003f, 0.0004f);
        foreach (int x in new[] { -1, 1 }) card.Screw(ControlKit.Steel, ControlKit.Hole, x * 0.438f, 0.0012f, 0f, 0.0028f, 55f * x);
        Part("StationCard", card, Mount("Card", 0f, -0.2105f));
        Text(how, aside, -0.2105f, 0.0172f, new Color(0.03f, 0.025f, 0.02f), 0.0022f, 0.86f);
    }

    /// <summary>The bezel of a round glass: a heavy turned ring with bolts in it.</summary>
    static Renderer Porthole(string name, float x, float y, float radius, Material picture)
    {
        var s = new ShapeBuilder();
        s.Ring(ControlKit.DarkSteel, 56, new Vector2(radius + 0.024f, 0f), new Vector2(radius + 0.024f, 0.009f), new Vector2(radius + 0.0215f, 0.0125f), new Vector2(radius + 0.007f, 0.0145f),
            new Vector2(radius + 0.0055f, 0.0205f), new Vector2(radius + 0.001f, 0.0215f), new Vector2(radius - 0.002f, 0.019f), new Vector2(radius - 0.002f, 0f));
        for (int i = 0; i < 8; i++)
        {
            var at = Quaternion.Euler(0f, 22.5f + i * 45f, 0f) * Vector3.forward * (radius + 0.0148f);
            s.Screw(ControlKit.Steel, ControlKit.Hole, at.x, 0.0132f, at.z, 0.0044f, i * 53f);
        }
        // One mesh for each size: the stations do not all have the same glass.
        Part("Porthole_" + Mathf.RoundToInt(radius * 1000f), s, Mount("Bezel", x, y));
        return Glass(name, x, y, radius * 2f, radius * 2f, 0.0085f, picture);
    }

    const float Rest = -16f, Over = 88f;

    /// <summary>
    /// The handle: a dished steel boss with a scale round it (marks and no numbers), a heavy arm with a red
    /// ball on a stub that stands out for the fist, and under the arm the thin red hand that stays at the
    /// furthest it has been.
    /// </summary>
    static ReleaseHandle Handle(string label, float x, float y)
    {
        const float reach = 0.142f, stub = 0.074f;
        var mount = Mount("Handle", x, y);
        var boss = new ShapeBuilder();
        boss.Turn(ControlKit.Trim, 56, new Vector2(0.1f, 0f), new Vector2(0.1f, 0.0035f), new Vector2(0.097f, 0.0055f), new Vector2(0.072f, 0.0055f), new Vector2(0.068f, 0.004f), new Vector2(0.034f, 0.004f), new Vector2(0.031f, 0.02f), new Vector2(0.028f, 0.024f), new Vector2(0f, 0.024f));
        for (int i = 0; i <= 12; i++)
        {
            var turn = Quaternion.Euler(0f, Mathf.Lerp(Rest, Over, i / 12f), 0f);
            boss.At(turn * new Vector3(0f, 0.0054f, 0.0855f), turn).Plate(i == 12 ? ControlKit.Red : ControlKit.Paint, i % 3 == 0 ? 0.0024f : 0.0012f, i % 3 == 0 ? 0.017f : 0.01f, 0.0005f, 0.0003f, 0.0002f);
        }
        // The stops it comes up against.
        foreach (float a in new[] { Rest - 13f, Over + 13f })
        {
            var turn = Quaternion.Euler(0f, a, 0f);
            boss.At(turn * new Vector3(0f, 0.004f, 0.083f), turn).Plate(ControlKit.Steel, 0.012f, 0.026f, 0.017f, 0.003f, 0.0015f);
        }
        Part("HandleBoss", boss, mount);

        var hand = Mount("BestSoFar", 0f, 0f, 0.0068f, mount);
        var needle = new ShapeBuilder();
        needle.At(0f, 0f, 0.0665f).Plate(ControlKit.Red, 0.0042f, 0.057f, 0.0016f, 0.0018f, 0.0005f);
        Part("HandleRider", needle, hand);

        var arm = Mount("Arm", 0f, 0f, 0f, mount);
        var lever = new ShapeBuilder();
        lever.At(0f, 0f, 0f).Turn(ControlKit.Steel, 40, new Vector2(0.027f, 0.022f), new Vector2(0.027f, 0.04f), new Vector2(0.0245f, 0.0435f), new Vector2(0.013f, 0.0445f), new Vector2(0.012f, 0.049f), new Vector2(0f, 0.05f));
        lever.At(0f, 0.027f, reach * 0.5f).Plate(ControlKit.Steel, 0.0215f, reach + 0.02f, 0.0125f, 0.0105f, 0.003f);
        lever.At(0f, 0.0392f, reach * 0.52f).Plate(ControlKit.DarkSteel, 0.0085f, reach * 0.55f, 0.0008f, 0.004f, 0.0003f);
        lever.At(0f, 0f, 0f).Rod(ControlKit.Steel, new Vector3(0f, 0.036f, reach), new Vector3(0f, stub - 0.012f, reach), 0.0085f, 16, false);
        lever.At(0f, stub, reach).Turn(ControlKit.Red, 28, Ball(0.0225f));
        var body = Part("HandleArm", lever, arm);

        var control = mount.gameObject.AddComponent<ReleaseHandle>();
        var box = mount.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(-0.015f, 0.062f, -0.046f);
        box.size = new Vector3(0.105f, 0.215f, 0.1f);
        control.Configure(label, arm, hand, Rest, Over, new Vector3(0f, reach, -stub));
        control.SetHighlightRenderers(body.GetComponent<Renderer>());
        GlowKit.Release(control, mount, 0.1035f, GlowKit.Red, Rest, Over);
        Text(label, x, y - 0.139f, 0.0185f, ControlKit.Chalk);
        return control;
    }

    static Vector2[] Ball(float radius)
    {
        var line = new Vector2[13];
        for (int i = 0; i < 13; i++) { float a = Mathf.Lerp(-85f, 90f, i / 12f) * Mathf.Deg2Rad; line[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; }
        line[12].x = 0f;
        return line;
    }

    /// <summary>A hand wheel on a spindle.</summary>
    static FreeControl HandWheel(string label, float x, float y, Material paint, Color light, string low, string high)
    {
        const float rim = 0.052f, proud = 0.036f;
        var mount = Mount("Wheel_" + label, x, y);
        var foot = new ShapeBuilder();
        foot.Turn(ControlKit.DarkSteel, 32, new Vector2(0.024f, 0f), new Vector2(0.024f, 0.006f), new Vector2(0.02f, 0.009f), new Vector2(0.012f, 0.011f), new Vector2(0.0085f, 0.014f), new Vector2(0.0085f, proud));
        Part("WheelFoot", foot, mount);
        // Hung on a hub whose front looks out of the wall, as OperatorHands takes a wheel by its rim.
        var hub = Mount("Hub", 0f, 0f, proud, mount);
        var s = new ShapeBuilder();
        s.Hoop(paint, rim, 0.0068f, 0f, 44);
        for (int i = 0; i < 5; i++)
        {
            var way = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
            s.Rod(paint, way * 0.01f + Vector3.up * 0.002f, way * (rim - 0.003f), 0.0044f, 10, false);
        }
        s.Turn(paint, 28, new Vector2(0.0165f, -0.006f), new Vector2(0.0165f, 0.006f), new Vector2(0.0135f, 0.009f), new Vector2(0f, 0.009f));
        s.Turn(ControlKit.Steel, 6, new Vector2(0.0085f, 0.008f), new Vector2(0.0085f, 0.0135f), new Vector2(0.007f, 0.015f), new Vector2(0f, 0.015f));
        // Which way up it is.
        s.At(0f, 0.0062f, rim).Plate(ControlKit.Paint, 0.006f, 0.0085f, 0.0014f, 0.002f, 0.0005f);
        var wheel = Part("Wheel_" + (paint == ControlKit.Red ? "Red" : "Blue"), s, hub);
        hub.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.122f, 0.122f, 0.045f);
        var control = hub.gameObject.AddComponent<FreeControl>();
        control.Configure(label, FreeControl.Style.Wheel, 0.5f, low, high);
        control.ConfigureTurn(hub, Vector3.back, -150f, 150f, rim, 30, 0.95f);
        control.SetHighlightRenderers(wheel.GetComponent<Renderer>());
        GlowKit.Round(control, mount, 0.0635f, light, -150f, 150f);
        return control;
    }

    /// <summary>A dial with two words on it and no figures. Returns its needle.</summary>
    static Transform Dial(float x, float y, string low, string high)
    {
        var gauge = (GameObject)PrefabUtility.InstantiatePrefab(ControlKit.Prefab("PanelGauge"));
        gauge.name = "Dial_" + low;
        gauge.transform.SetParent(root, false);
        gauge.transform.localPosition = On(x, y);
        gauge.transform.localRotation = Upright;
        var marks = new ShapeBuilder();
        for (int i = 0; i <= 10; i++)
        {
            var turn = Quaternion.Euler(0f, (i / 10f - 0.5f) * NeedleGauge.Sweep, 0f);
            marks.At(turn * new Vector3(0f, 0.0036f, i % 5 == 0 ? 0.0425f : 0.0437f), turn).Plate(ControlKit.Black, i % 5 == 0 ? 0.0022f : 0.0011f, i % 5 == 0 ? 0.0095f : 0.006f, 0.0002f, 0.0002f, 0.00005f);
        }
        var scale = new GameObject("Marks");
        scale.transform.SetParent(gauge.transform, false);
        ControlKit.Fill(scale, MeshDir, "DialMarks", marks);
        ControlKit.Letters(gauge.transform, low, new Vector3(-0.0165f, 0.0039f, -0.0225f), Quaternion.identity, 0.0088f, ControlKit.Ink, 0.04f);
        ControlKit.Letters(gauge.transform, high, new Vector3(0.0165f, 0.0039f, -0.0225f), Quaternion.identity, 0.0088f, ControlKit.Ink, 0.04f);
        return gauge.transform.Find("Needle");
    }


    static T Finish<T>(ReleaseHandle handle, Renderer glass, Light lamp, params PanelControl[] settings) where T : CountermeasureStation
    {
        var station = root.gameObject.AddComponent<T>();
        station.ConfigureStation(handle, glass, lamp, settings);
        return station;
    }

    // ---------------------------------------------------------------- thermal

    static CountermeasureStation Air()
    {
        Title("AIR BALANCE", "1 PULL    2 TURN THE WAY THE LIGHT RUNS    3 PULL AGAIN    GREEN IS RIGHT");
        var glass = Porthole("AirGlass", -0.325f, 0.012f, 0.108f, Pane("AirGlass", "SCP/Stations/AirGlass"));
        var warm = Dial(-0.078f, 0.105f, "COLD", "HOT");
        var damp = Dial(0.078f, 0.105f, "DRY", "DAMP");
        var heat = HandWheel("HEAT", -0.078f, -0.067f, ControlKit.Red, GlowKit.Orange, "COLD", "HOT");
        var steam = HandWheel("STEAM", 0.078f, -0.067f, ControlKit.Mat("SteamBlue", new Color(0.05f, 0.16f, 0.26f), 0f, 0.75f), GlowKit.Cyan, "DRY", "DAMP");
        Text("HEAT", -0.078f, -0.158f, 0.0165f, ControlKit.Chalk);
        Text("STEAM", 0.078f, -0.158f, 0.0165f, ControlKit.Chalk);
        var handle = Handle("CIRCULATE", 0.318f, 0.02f);
        var station = Finish<AirBalanceStation>(handle, glass, Lamp(-0.325f, 0.012f), heat, steam);
        station.Configure(heat, steam, warm, damp);
        return station;
    }

    // ---------------------------------------------------------------- chemical

    static CountermeasureStation Neutralizer()
    {
        Title("NEUTRALIZER", "1 MIX    2 PULL    3 ADD WHERE THE LIGHT SWELLS    GREEN IS RIGHT", 0.14f);
        var glass = Porthole("ResidueDish", -0.342f, 0.012f, 0.1f, Pane("ResidueDish", "SCP/Stations/ResidueDish"));

        // The column, between two steel caps, with a rule beside it that has no figures.
        const float cx = -0.158f, bottom = -0.108f, height = 0.262f, out_ = 0.034f;
        var column = new GameObject("MixColumn");
        column.transform.SetParent(root, false);
        column.transform.localPosition = On(cx, bottom, out_);
        var tube = new ShapeBuilder();
        tube.Turn(Pane("MixColumn", "SCP/Stations/MixColumn", m => m.SetFloat("_Height", height)), 40, new Vector2(0.026f, 0f), new Vector2(0.026f, height));
        ControlKit.Fill(column, MeshDir, "MixColumn", tube);
        column.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        var caps = new ShapeBuilder();
        foreach (var (y, h) in new[] { (bottom - 0.014f, 0.016f), (bottom + height - 0.002f, 0.016f) })
        {
            // Turned about the column's own axis: Z of the plate.
            var keep = caps.At(new Vector3(cx, Face + out_, y), Quaternion.Euler(90f, 0f, 0f));
            keep.Turn(ControlKit.DarkSteel, 36, new Vector2(0.0315f, 0f), new Vector2(0.0325f, 0.002f), new Vector2(0.0325f, h - 0.002f), new Vector2(0.0315f, h));
            caps.At(new Vector3(cx, 0f, y + h * 0.5f), Quaternion.identity).Block(ControlKit.DarkSteel, new Vector3(0f, (Face + out_) * 0.5f, 0f), new Vector3(0.03f, Face + out_, 0.012f));
        }
        caps.At(0f, 0f, 0f);
        for (int i = 0; i <= 8; i++)
            caps.At(cx + 0.0425f, Face, bottom + 0.006f + i / 8f * (height - 0.012f)).Plate(ControlKit.Paint, i % 4 == 0 ? 0.012f : 0.007f, 0.0014f, 0.0004f, 0.0002f, 0.0001f);
        // The pipe that brings what is poured round to the top of it.
        var brass = ControlKit.Brass;
        const float run = -0.078f;
        caps.At(0f, 0f, 0f).Rod(brass, new Vector3(0.158f, Face + 0.02f, run), new Vector3(-0.093f, Face + 0.02f, run), 0.0062f, 12);
        caps.Rod(brass, new Vector3(-0.093f, Face + 0.02f, run - 0.004f), new Vector3(-0.093f, Face + 0.02f, bottom + height + 0.026f), 0.0062f, 12);
        caps.Rod(brass, new Vector3(-0.089f, Face + 0.02f, bottom + height + 0.026f), new Vector3(cx, Face + out_, bottom + height + 0.026f), 0.0062f, 12);
        caps.Rod(brass, new Vector3(cx, Face + out_, bottom + height + 0.03f), new Vector3(cx, Face + out_, bottom + height + 0.01f), 0.0075f, 12);
        foreach (var joint in new[] { new Vector3(-0.093f, Face + 0.02f, run), new Vector3(-0.093f, Face + 0.02f, bottom + height + 0.026f) })
            caps.At(joint - Vector3.up * 0.0098f, Quaternion.identity).Turn(brass, 20, Lift(Ball(0.0098f), 0.0098f));
        var frame = new GameObject("ColumnFrame");
        frame.transform.SetParent(root, false);
        frame.transform.localRotation = Upright;
        ControlKit.Fill(frame, MeshDir, "ColumnFrame", caps);

        string[] names = { "ACID", "CAUSTIC", "OIL" };
        var tints = new[] { new Color(0.66f, 0.68f, 0.05f), new Color(0.6f, 0.72f, 0.8f), new Color(0.62f, 0.23f, 0.025f) };
        var lights = new[] { new Color(0.85f, 1f, 0.12f), new Color(0.5f, 0.82f, 1f), new Color(1f, 0.45f, 0.08f) };
        var taps = new SpringTap[3];
        for (int i = 0; i < 3; i++)
        {
            float x = -0.04f + i * 0.092f;
            Bottle(names[i], x, 0.036f, tints[i]);
            taps[i] = Tap(names[i], x, -0.022f, ControlKit.Mat("Station" + names[i], tints[i], 0f, 0.8f, "Office_Wear", 5f, 0.3f, 0.12f), lights[i], run);
            Text(names[i], x, -0.1345f, 0.0138f, ControlKit.Chalk, 0.0006f, 0.1f);
        }
        var drain = Tap("DRAIN", cx, -0.158f, ControlKit.Bakelite, GlowKit.Warm, float.NaN);
        Text("DRAIN", cx + 0.066f, -0.158f, 0.0138f, ControlKit.Chalk, 0.0006f, 0.1f);
        var handle = Handle("APPLY", 0.335f, 0.02f);
        var station = Finish<NeutralizerStation>(handle, glass, Lamp(-0.342f, 0.012f), taps[0], taps[1], taps[2], drain);
        station.Configure(taps, drain, column.GetComponent<Renderer>());
        return station;
    }

    static Vector2[] Lift(Vector2[] line, float by)
    {
        for (int i = 0; i < line.Length; i++) line[i].y += by;
        return line;
    }

    /// <summary>What a tap draws on: a bottle hung neck down in a clip.</summary>
    static void Bottle(string name, float x, float y, Color tint)
    {
        var s = new ShapeBuilder();
        var liquid = ControlKit.Mat("Station" + name, tint, 0f, 0.8f, "Office_Wear", 5f, 0.3f, 0.12f);
        s.At(new Vector3(x, Face + 0.034f, y), Quaternion.Euler(90f, 0f, 0f));
        s.Turn(ControlKit.DarkSteel, 28, new Vector2(0.0135f, 0f), new Vector2(0.0135f, 0.017f), new Vector2(0.0115f, 0.019f));
        s.Turn(liquid, 32, new Vector2(0.0105f, 0.018f), new Vector2(0.0125f, 0.027f), new Vector2(0.026f, 0.043f), new Vector2(0.0285f, 0.05f), new Vector2(0.0285f, 0.104f));
        s.Turn(ControlKit.Bakelite, 32, new Vector2(0.0285f, 0.104f), new Vector2(0.0298f, 0.106f), new Vector2(0.0298f, 0.122f), new Vector2(0.027f, 0.126f));
        s.Turn(ControlKit.Steel, 32, new Vector2(0.0291f, 0.071f), new Vector2(0.0302f, 0.0725f), new Vector2(0.0302f, 0.0805f), new Vector2(0.0291f, 0.082f));
        s.At(new Vector3(x, 0f, y + 0.0765f), Quaternion.identity).Block(ControlKit.Steel, new Vector3(0f, (Face + 0.012f) * 0.5f, 0f), new Vector3(0.016f, Face + 0.012f, 0.009f));
        var go = new GameObject("Bottle_" + name);
        go.transform.SetParent(root, false);
        go.transform.localRotation = Upright;
        ControlKit.Fill(go, MeshDir, "Bottle_" + name, s);
    }

    /// <summary>A sprung tap: a body on the plate and a lever that stands out of it with a ball on its end. pipe: how high the pipe it empties into runs.</summary>
    static SpringTap Tap(string label, float x, float y, Material ball, Color light, float pipe)
    {
        var mount = Mount("Tap_" + label, x, y);
        var s = new ShapeBuilder();
        s.Turn(ControlKit.DarkSteel, 32, new Vector2(0.0215f, 0f), new Vector2(0.0215f, 0.003f), new Vector2(0.0195f, 0.0055f), new Vector2(0.0125f, 0.0065f), new Vector2(0.0125f, 0.026f), new Vector2(0.0105f, 0.0285f), new Vector2(0f, 0.0285f));
        s.Rod(ControlKit.Steel, new Vector3(-0.0165f, 0.02f, 0f), new Vector3(0.0165f, 0.02f, 0f), 0.0048f, 12);
        if (!float.IsNaN(pipe))
        {
            s.Rod(ControlKit.Brass, new Vector3(0f, 0.02f, 0.006f), new Vector3(0f, 0.02f, 0.06f), 0.0062f, 12);
            s.Rod(ControlKit.Brass, new Vector3(0f, 0.02f, -0.006f), new Vector3(0f, 0.02f, pipe - y), 0.0056f, 12);
        }
        Part(float.IsNaN(pipe) ? "TapBody_Drain" : "TapBody", s, mount);
        var pivot = Mount("Lever", 0f, 0f, 0.02f, mount);
        var lever = new ShapeBuilder();
        lever.Rod(ControlKit.Steel, Vector3.zero, new Vector3(0f, 0.041f, 0f), 0.0044f, 12, false);
        lever.At(0f, 0.049f, 0f).Turn(ball, 24, Ball(0.0128f));
        var arm = Part("TapLever_" + label, lever, pivot);
        var control = mount.gameObject.AddComponent<SpringTap>();
        var box = mount.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, -0.042f);
        box.size = new Vector3(0.046f, 0.046f, 0.084f);
        control.Configure(label, arm.transform, Vector3.right, -40f);
        control.SetHighlightRenderers(arm.GetComponent<Renderer>());
        GlowKit.Round(control, mount, 0.0232f, light);
        return control;
    }

    // ---------------------------------------------------------------- phonetic

    static CountermeasureStation Wave()
    {
        Title("SAFE WAVE", "1 PULL    2 TURN THE WAY THE LIGHT RUNS    3 PULL AGAIN    GREEN IS RIGHT");
        var glass = Porthole("Scope", -0.325f, 0.012f, 0.108f, Pane("Scope", "SCP/Stations/Scope"));

        // The band: a lit card behind a slot, marked and not numbered, and a hand that runs along it.
        const float bandY = 0.128f, half = 0.142f;
        var band = Mount("Band", 0f, bandY);
        var s = new ShapeBuilder();
        s.Frame(ControlKit.DarkSteel, 0.326f, 0.076f, 0.011f, 0.007f, 0.011f, 0.003f);
        s.Plate(ControlKit.Mat("DialCard", new Color(0.56f, 0.5f, 0.36f), 0f, 0.25f, "Office_Wear", 5f, 0.2f, 0.16f), 0.306f, 0.056f, 0.0022f, 0.002f, 0.0002f);
        for (int i = 0; i <= 40; i++)
        {
            float x = Mathf.Lerp(-half, half, i / 40f), length = i % 10 == 0 ? 0.017f : i % 5 == 0 ? 0.012f : 0.007f;
            s.At(x, 0.0021f, 0.022f - length * 0.5f).Plate(ControlKit.Black, i % 10 == 0 ? 0.0018f : 0.0009f, length, 0.0002f, 0.0001f, 0.00005f);
        }
        s.At(0f, 0.0021f, -0.001f).Plate(ControlKit.Black, half * 2f, 0.0008f, 0.0002f, 0.0001f, 0.00005f);
        Part("WaveBand", s, band);
        ControlKit.Letters(band, "LOW", new Vector3(-0.122f, -0.0155f, -0.0026f), Upright, 0.0105f, ControlKit.Ink, 0.06f);
        ControlKit.Letters(band, "HIGH", new Vector3(0.122f, -0.0155f, -0.0026f), Upright, 0.0105f, ControlKit.Ink, 0.06f);
        var needle = new ShapeBuilder();
        needle.Plate(ControlKit.Red, 0.0022f, 0.051f, 0.0014f, 0.0008f, 0.0004f);
        var pointer = Mount("Pointer", 0f, 0f, 0.0042f, band);
        Part("WaveNeedle", needle, pointer);

        var tune = Knob("TUNE", -0.07f, -0.032f, 0.046f, 0.0345f, GlowKit.Amber, "LOW", "HIGH", 48, 0.34f, 0.004f);
        var phase = Knob("PHASE", 0.092f, -0.032f, 0.036f, 0.03f, GlowKit.Cyan, "", "", 30, 0.8f, 0.01f);
        Text("TUNE", -0.07f, -0.128f, 0.0165f, ControlKit.Chalk);
        Text("PHASE", 0.092f, -0.128f, 0.0165f, ControlKit.Chalk);
        var handle = Handle("TRANSMIT", 0.318f, 0.02f);
        var station = Finish<SafeWaveStation>(handle, glass, Lamp(-0.325f, 0.012f), tune, phase);
        station.Configure(tune, phase, pointer, new Vector3(-half, 0f, -0.0042f), new Vector3(half, 0f, -0.0042f));
        return station;
    }

    /// <summary>A fluted bakelite knob with a white line, on a skirt.</summary>
    static FreeControl Knob(string label, float x, float y, float radius, float height, Color light, string low, string high, int clicks, float quick, float hair)
    {
        var mount = Mount("Knob_" + label, x, y);
        var s = new ShapeBuilder();
        s.Turn(ControlKit.Bakelite, 48, new Vector2(radius, 0.001f), new Vector2(radius, 0.0045f), new Vector2(radius - 0.003f, 0.0075f), new Vector2(radius * 0.8f, 0.009f), new Vector2(radius * 0.76f, height - 0.004f), new Vector2(radius * 0.7f, height), new Vector2(0f, height));
        for (int i = 0; i < 20; i++)
        {
            var way = Quaternion.Euler(0f, i * 18f, 0f) * Vector3.forward * radius * 0.775f;
            s.Rod(ControlKit.Bakelite, way + Vector3.up * 0.008f, way + Vector3.up * (height - 0.0035f), radius * 0.058f, 8);
        }
        s.Turn(ControlKit.Steel, 40, new Vector2(radius * 0.5f, height - 0.001f), new Vector2(radius * 0.5f, height + 0.0006f), new Vector2(radius * 0.46f, height + 0.0012f), new Vector2(0f, height + 0.0012f));
        s.At(0f, height - 0.0004f, radius * 0.6f).Plate(ControlKit.Paint, 0.003f, radius * 0.2f, 0.0012f, 0.001f, 0.0003f);
        s.At(0f, 0.0064f, radius * 0.9f).Plate(ControlKit.Paint, 0.0024f, radius * 0.14f, 0.0016f, 0.0008f, 0.0003f);
        var knob = Part("StationKnob_" + label, s, mount, true);
        var control = knob.AddComponent<FreeControl>();
        control.Configure(label, FreeControl.Style.Knob, 0.5f, low, high);
        control.ConfigureTurn(knob.transform, Vector3.up, -165f, 165f, 0f, clicks, quick);
        control.ConfigureHair(hair);
        GlowKit.Round(control, mount, radius + 0.006f, light, -165f, 165f);
        return control;
    }

    // ---------------------------------------------------------------- radiological

    static CountermeasureStation Shields()
    {
        Title("RAY SHIELDING", "1 PULL    2 SLIDE THE WAY THE LIGHT RUNS    3 PULL AGAIN    GREEN IS RIGHT");
        // The chamber's window, in a bolted frame of lead.
        const float gx = -0.316f, gy = 0.012f, width = 0.258f, height = 0.206f;
        var s = new ShapeBuilder();
        s.Frame(ControlKit.DarkSteel, width + 0.042f, height + 0.042f, 0.0165f, 0.014f, 0.0235f, 0.004f);
        for (int i = 0; i < 10; i++)
        {
            float x = i < 8 ? (i % 4 - 1.5f) / 1.5f * (width * 0.5f + 0.0095f) : (i == 8 ? -1f : 1f) * (width * 0.5f + 0.0095f), z = i < 4 ? height * 0.5f + 0.0095f : i < 8 ? -height * 0.5f - 0.0095f : 0f;
            s.Screw(ControlKit.Steel, ControlKit.Hole, x, 0.0162f, z, 0.0044f, i * 47f);
        }
        Part("ChamberFrame", s, Mount("Window", gx, gy));
        var glass = Glass("CloudChamber", gx, gy, width, height, 0.0085f, Pane("CloudChamber", "SCP/Stations/CloudChamber"));

        string[] rays = { "ALPHA", "BETA", "GAMMA" }, stuff = { "PAPER", "ALUMINIUM", "LEAD" };
        var paints = new[] { ControlKit.Cream, ControlKit.Steel, ControlKit.Mat("Lead", new Color(0.075f, 0.08f, 0.09f), 0.45f, 0.35f) };
        // None of them green: on a control that means it is right.
        var lights = new[] { GlowKit.Amber, GlowKit.Cyan, GlowKit.Violet };
        var slides = new FreeControl[3];
        for (int i = 0; i < 3; i++)
        {
            float x = -0.098f + i * 0.099f;
            slides[i] = Slide(rays[i], x, 0.012f, paints[i], lights[i]);
            Text(rays[i], x, 0.15f, 0.0155f, ControlKit.Chalk, 0.0006f, 0.1f);
            Text(stuff[i], x, -0.126f, 0.0118f, ControlKit.Chalk, 0.0006f, 0.1f);
        }
        var handle = Handle("EXPOSE", 0.33f, 0.02f);
        var station = Finish<RayShieldStation>(handle, glass, Lamp(gx, gy), slides[0], slides[1], slides[2]);
        station.Configure(slides);
        return station;
    }

    /// <summary>A shield on a slide: a slot with a wedge beside it, thin at the bottom and thick at the top, and a grip of the shield's own stuff.</summary>
    static FreeControl Slide(string label, float x, float y, Material stuff, Color light)
    {
        const float travel = 0.168f;
        var mount = Mount("Slide_" + label, x, y);
        var s = new ShapeBuilder();
        s.Frame(ControlKit.DarkSteel, 0.024f, travel + 0.056f, 0.0055f, 0.006f, 0.0066f, 0.0015f);
        s.Plate(ControlKit.Hole, 0.0115f, travel + 0.043f, 0.0008f, 0.003f, 0.0001f);
        for (int i = 0; i <= 12; i++)
        {
            float k = i / 12f, wide = Mathf.Lerp(0.0016f, 0.0145f, k);
            s.At(0.0175f + wide * 0.5f, 0f, (k - 0.5f) * travel).Plate(ControlKit.Paint, wide, 0.0052f, 0.0004f, 0.0003f, 0.0001f);
        }
        Part("ShieldTrack", s, mount);
        var grip = new ShapeBuilder();
        grip.Rod(ControlKit.DarkSteel, new Vector3(0f, 0.002f, 0f), new Vector3(0f, 0.013f, 0f), 0.0046f, 12, false);
        grip.Plate(stuff, 0.043f, 0.029f, 0.0135f, 0.005f, 0.0028f, 0.0015f, 0.011f);
        for (int i = -1; i <= 1; i++) grip.At(0f, 0.0242f, i * 0.0068f).Plate(ControlKit.Hole, 0.032f, 0.0018f, 0.0007f, 0.0005f, 0.0001f);
        var knob = Part("ShieldGrip_" + label, grip, mount, true);
        var control = knob.AddComponent<FreeControl>();
        control.Configure(label + " SHIELD", FreeControl.Style.Slide, 0.5f, "THIN", "THICK");
        control.ConfigureSlide(knob.transform, new Vector3(0f, -travel * 0.5f, 0f), new Vector3(0f, travel * 0.5f, 0f));
        GlowKit.Groove(control, mount, travel, light);
        return control;
    }
}
