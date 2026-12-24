using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static TripoMockupKit;

/// <summary>
/// Mockup of the SCP-106 chemical experiment, built from the split Tripo kits: an operator desk
/// with a six-way chemical selector, a dosing dial, flow sliders and an emergency purge, a gas
/// chromatograph and pH meter on the hutch, and a corroded steel chamber where a nozzle ring
/// sprays mists over SCP-106, fed from cylinders, drums and a manifold, filmed by a low-res
/// security camera whose feed is on the CRT. For checking the assets in context, not gameplay.
/// Roles and helpers are in TripoMockupKit. SCP-106 is a Tripo stand-in (kit L9): the project's
/// own model is a .blend file, which Unity cannot import without Blender.
/// </summary>
public static class TripoChemicalMockup
{
    static readonly Vector3 ChamberOrigin = new Vector3(0, 0, 120);

    [MenuItem("Tools/Tripo/Build Chemical (106) Mockup Scene")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build(string path = null)
    {
        Begin();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.065f, 0.075f, 0.06f);
        RenderSettings.skybox = null;

        var chamber = new GameObject("TestChamber_106").transform;
        chamber.position = ChamberOrigin;
        var feed = BuildChamber(chamber);

        var control = new GameObject("ControlRoom").transform;
        BuildControlRoom(control, feed);

        Physics.SyncTransforms();
        path ??= SceneDir + "/Tripo_ChemicalMockup.unity";
        EditorSceneManager.SaveScene(scene, path);
        return $"Saved {path}" + (log.Count > 0 ? "\n" + string.Join("\n", log) : "");
    }

    // ---------------------------------------------------------------- control room

    static void BuildControlRoom(Transform root, RenderTexture feed)
    {
        // The cabin and the pit it hangs over (The Gantry).
        var kit = OfficeLayouts.Chemical(root, feed);
        const float backZ = 1.75f, ceiling = OfficeKit.RoomHeight;

        var desk = Spawn("Desk", root, Vector3.zero);
        if (desk == null) return;
        var deskSurface = Surface(desk);
        desk.transform.position += new Vector3(0, 0, backZ - 0.25f - BoundsOf(desk).max.z);
        desk.transform.position += new Vector3(-BoundsOf(desk).center.x, 0, 0);
        var db = BoundsOf(desk);
        ControlKit.PaintDesk(desk, "Chemical", new Color(0.36f, 0.4f, 0.35f));
        ControlKit.Instruments(desk, "CHEMICAL PROTOCOL", "CONTROL DESK 4", ChemicalExperiment.Instruments);

        // The monitor fills the desk's hutch; the meters stand on the cabinets beside it.
        var crt = PlaceMonitor(root, deskSurface, feed);

        // Desktop: a key for each of the six agents, the dosing dial, two flow sliders, the release keys
        // along the front. The emergency purge is on the wall by the west door, out of reach.
        // On two rows curving round the seat, each part turned to face it:
        //   back row:  agent keys | dosing dial (centre) | the sliders, running up the desk
        //   front row: release keys (centre)
        var area = deskSurface.GetComponent<Renderer>().bounds;
        float cx = area.center.x;
        PlaceKeys("AgentKeys", root, deskSurface, 3, 2, -0.34f, BackRow(area, -0.34f) - 0.03f,
            ("ACID", new Color(0.52f, 0.42f, 0.04f)), ("PEST.", new Color(0.12f, 0.34f, 0.07f)), ("GLYCER.", new Color(0.5f, 0.46f, 0.36f)),
            ("SODA", new Color(0.2f, 0.4f, 0.48f)), ("SOLVENT", new Color(0.4f, 0.13f, 0.04f)), ("OIL", new Color(0.12f, 0.075f, 0.03f)));
        Tag("AGENT", root, deskSurface, -0.302f, BackRow(area, -0.34f) - 0.132f);
        PlaceDial("RotaryDial", root, deskSurface, U(area, cx), V(area, BackRow(area, 0f) - 0.07f));
        TripoThermalMockup.PlaceSlider(root, deskSurface, U(area, cx + 0.245f), V(area, DeskLine(area) + 0.61f), 0.5f * FacingYaw(area, cx + 0.245f, DeskLine(area) + 0.61f));
        TripoThermalMockup.PlaceSlider(root, deskSurface, U(area, cx + 0.372f), V(area, DeskLine(area) + 0.61f), 0.5f * FacingYaw(area, cx + 0.372f, DeskLine(area) + 0.61f));
        Tag("DISPERSION", root, deskSurface, 0.262f, 0.44f, -0.5f * FacingYaw(area, 0.262f, 0.44f));
        Tag("FLOW", root, deskSurface, 0.36f, 0.44f, -0.5f * FacingYaw(area, 0.36f, 0.44f));
        PlaceKeys("ReleaseKeys", root, deskSurface, 6, 1, -0.02f, FrontRow(area, 0f),
            ("SAMPLE", new Color(0.5f, 0.46f, 0.34f)), ("START", new Color(0.06f, 0.33f, 0.09f)), ("INJECT", new Color(0.62f, 0.27f, 0.03f)),
            ("VENT", new Color(0.05f, 0.2f, 0.45f)), ("STOP", new Color(0.5f, 0.03f, 0.02f)), ("RECORD", new Color(0.4f, 0.04f, 0.17f)));

        PlaceStop(root, deskSurface);
        PlaceFile(root, deskSurface);

        // Side cabinets under the glass: the gas chromatograph reading the chamber air and a bottle of
        // acid on the right; the flow meter, a gas mask and the fan on the left.
        var cabinet = kit.SideCabinet(1.36f, 0.84f, 41f);
        kit.OnTop("Chromatograph", cabinet, 0.05f, 0.05f, -8f);
        kit.OnTop("AcidBottle", cabinet, -0.25f, -0.18f, 20f);
        var leftCabinet = kit.SideCabinet(-1.36f, 0.84f, -41f);
        kit.OnTop("GasMask", leftCabinet, 0.18f, -0.08f, 25f);
        var spot = kit.OnTop("PhMeter", leftCabinet, -0.14f, 0.06f, 0f);
        if (spot != null)
        {
            var at = spot.transform.position;
            Object.DestroyImmediate(spot);
            kit.Fan(at, -30f);
        }

        // The emergency purge: a hooded plunger on the solid wall on the left, by the door.
        var wall = new OfficeKit.Line(new Vector2(-2.2f, -0.65f), new Vector2(-2.2f, 0.65f));
        kit.Shell.Box(kit.frame, wall.At(0.3f, 1.36f, 0.03f), new Vector3(0.28f, 0.36f, 0.06f), wall.rot);
        kit.Shell.Box(kit.stripe, wall.At(0.3f, 1.515f, 0.062f), new Vector3(0.26f, 0.03f, 0.004f), wall.rot);
        kit.Shell.Bar(kit.pipe, wall.At(0.3f, 1.54f, 0.04f), wall.At(0.3f, ceiling, 0.04f), 0.024f, 10);
        var purge = Spawn("PurgeBox", root, Vector3.zero);
        // The box's pivot is in the middle of its 8 cm; the hood reaches out of it.
        purge.transform.SetPositionAndRotation(wall.At(0.3f, 1.25f, 0.06f + 0.04f), wall.rot);
        var plunger = Spawn("MushroomHousing", root, Vector3.zero);
        plunger.name = "PurgeHousing";
        OfficeKit.OnWall(plunger, wall.At(0.3f, 1.374f, 0.14f), wall.yaw, 0f);
        var head = Spawn("MushroomCap", root, Vector3.zero);
        head.name = "PurgeCap";
        OnFace(head, plunger, 0.5f, 0.5f, 0.012f);

        // One tired tube over the desk: the corners of the room are left to the dark and to what comes
        // in through the glass.
        var ceilingLight = Spawn("FluorescentLight", root, Vector3.zero);
        if (ceilingLight != null) ceilingLight.transform.position = new Vector3(0, ceiling - Height(ceilingLight), -0.2f);
        AddLight(root, "Light_Ceiling", LightType.Point, new Vector3(0, ceiling - 0.4f, -0.15f), new Color(0.9f, 1f, 0.8f), 1.8f, 5f);
        if (crt != null)
        {
            var cb = BoundsOf(crt);
            AddLight(root, "Light_CrtGlow", LightType.Point, new Vector3(cb.center.x, cb.center.y, cb.min.z - 0.35f), new Color(0.6f, 1f, 0.7f), 0.6f, 1.8f);
        }

        kit.Bake();

        // Operator's seated view over the controls, and a wide view for reviewing the layout.
        OperatorCamera(root, db);

        var overview = new GameObject("ControlRoomOverviewCam").AddComponent<Camera>();
        overview.transform.SetParent(root, false);
        overview.transform.position = new Vector3(-1.6f, 2.2f, -1.6f);
        overview.transform.LookAt(new Vector3(0.3f, 0.9f, db.center.z));
        overview.fieldOfView = 70f;
        overview.targetDisplay = 1; // Display 2, so the Game view keeps the operator's view
        overview.depth = -10;
    }

    // ---------------------------------------------------------------- test chamber

    static RenderTexture BuildChamber(Transform root)
    {
        var size = new Vector3(6f, 3.4f, 6f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_ConcreteFloor", new Color(0.3f, 0.3f, 0.28f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_ChamberWall", new Color(0.45f, 0.47f, 0.45f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        DressRoom(root, size, "SteelWall", "ConcreteFloor", 6f);
        Vector3 o = root.position;
        float hx = size.x / 2, hz = size.z / 2;
        var cctvPos = o + new Vector3(hx - 0.45f, size.y - 0.7f, -hz + 0.35f);
        var centre = o + new Vector3(0, 0, 0.5f);

        // SCP-106 in the middle on a corroded patch, turned towards the security camera, under the
        // nozzle ring that sprays the gases; the extraction hood draws them off at the back.
        LayDown("OozeTile", root, centre + new Vector3(0, 0, 0.15f), 20f, 0.04f);
        PlaceModel(SubjectAnimationBuilder.Scp106Fbx, "Scp106", root, centre, Heading(centre, cctvPos), 1.85f);
        var ring = Spawn("NozzleRing", root, Vector3.zero);
        if (ring != null) ring.transform.position = centre + Vector3.up * (size.y - Height(ring));
        var hood = Spawn("ExtractionHood", root, Vector3.zero);
        if (hood != null) hood.transform.position = o + new Vector3(1.5f, size.y - Height(hood), 1.9f);

        // Corrosion spreading from him: ooze-streaked panels on the walls the camera sees, black
        // puddles on the floor, a leaking barrel, a pipe dripping tar.
        WallMount(Spawn("OozePanel", root, Vector3.zero), o + new Vector3(-1.9f, 0.2f, hz), 0f);
        WallMount(Spawn("OozePanel", root, Vector3.zero), o + new Vector3(1.6f, 1.4f, hz), 0f);
        WallMount(Spawn("OozePanel", root, Vector3.zero), o + new Vector3(-hx, 1.5f, 1.3f), -90f);
        LayDown("OozeTile", root, o + new Vector3(-1.2f, 0, -0.6f), -35f, 0.04f);
        LayDown("OozeTile", root, o + new Vector3(1.0f, 0, 1.7f), 70f, 0.04f);
        WallMount(Spawn("DripPipe", root, Vector3.zero), o + new Vector3(-0.7f, 1.4f, hz), 0f);
        Spawn("OozeBarrel", root, o + new Vector3(-2.35f, 0, -0.4f), 30f);
        LayDown("DrainSump", root, o + new Vector3(0.9f, 0, -0.9f), 0f, 0.06f);

        // Left wall: the gas inlets the mists come in by, the fog machine, the gas-tight hatch and
        // a no-entry sign beside it, an orange beacon above.
        WallMount(Spawn("GasInlet", root, Vector3.zero), o + new Vector3(-hx, 0.9f, 0.2f), -90f);
        WallMount(Spawn("GasInlet", root, Vector3.zero), o + new Vector3(-hx, 0.9f, 2.3f), -90f);
        Spawn("FogMachine", root, o + new Vector3(-2.45f, 0, 0.9f), -90f);
        WallMount(Spawn("GasHatch", root, Vector3.zero), o + new Vector3(-hx, 0.15f, -1.9f), -90f);
        WallMount(Spawn("SignNoEntry", root, Vector3.zero), o + new Vector3(-hx, 2.05f, -0.8f), -90f);
        WallMount(Spawn("Beacon", root, Vector3.zero), o + new Vector3(-hx, 2.6f, -1.9f), -90f);

        // Right wall: the supply. Cylinders and a manifold, the pressure vessel and drums; carboys in
        // the back-left corner. Louvered vent high on the back wall.
        foreach (var z in new[] { 2.5f, 2.1f, 1.7f })
            WallMount(Spawn("GasCylinder", root, Vector3.zero), o + new Vector3(hx, 0, z), 90f);
        WallMount(Spawn("GasManifold", root, Vector3.zero), o + new Vector3(hx, 0, 0.9f), 90f);
        Spawn("PressureVessel", root, o + new Vector3(2.3f, 0, -0.3f), 90f);
        Spawn("ChemDrum", root, o + new Vector3(2.4f, 0, -1.3f), 15f);
        Spawn("Carboy", root, o + new Vector3(-2.35f, 0, 2.4f), 10f);
        Spawn("Jerrycan", root, o + new Vector3(-1.75f, 0, 2.55f), -20f);
        WallMount(Spawn("LouverVent", root, Vector3.zero), o + new Vector3(0.4f, 2.45f, hz), 0f);

        foreach (var z in new[] { -1.4f, 1.2f })
        {
            var tube = Spawn("FluorescentLight", root, Vector3.zero);
            if (tube != null) tube.transform.position = o + new Vector3(0, size.y - Height(tube), z);
        }
        AddLight(root, "Light_Overhead", LightType.Point, o + new Vector3(0, size.y - 0.5f, -0.2f), new Color(0.85f, 0.95f, 0.8f), 1.5f, 8f);
        // Sickly green wash from the nozzle ring: the gas.
        var gas = new GameObject("Light_Gas").AddComponent<Light>();
        gas.transform.SetParent(root, false);
        gas.type = LightType.Spot;
        gas.color = new Color(0.55f, 1f, 0.35f);
        gas.intensity = 5f;
        gas.range = 5f;
        gas.spotAngle = 70f;
        gas.transform.SetPositionAndRotation(centre + Vector3.up * (size.y - 0.4f), Quaternion.LookRotation(Vector3.down));
        AddLight(root, "Light_Beacon", LightType.Point, o + new Vector3(-hx + 0.35f, 2.7f, -1.9f), new Color(1f, 0.45f, 0.1f), 0.9f, 3f);

        return SecurityFeed(root, "Chamber106Feed", cctvPos, centre + Vector3.up * 1.0f);
    }
}
