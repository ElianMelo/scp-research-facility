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
        var size = new Vector3(4f, 2.6f, 3.5f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_ControlFloor", new Color(0.12f, 0.12f, 0.11f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_LabWall", new Color(0.5f, 0.52f, 0.48f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        DressRoom(root, size, "TileWall", "ConcreteFloor", 4f);
        float backZ = size.z / 2, rightX = size.x / 2, leftX = -size.x / 2;

        var desk = Spawn("Desk", root, Vector3.zero);
        if (desk == null) return;
        var deskSurface = Surface(desk);
        desk.transform.position += new Vector3(0, 0, backZ - 0.25f - BoundsOf(desk).max.z);
        desk.transform.position += new Vector3(-BoundsOf(desk).center.x, 0, 0);
        var db = BoundsOf(desk);

        // Hutch: the pH meter, the CRT with the feed, the flow meter.
        var crt = PlaceMonitor(root, deskSurface, feed);
        BesideMonitor(Spawn("PhMeter", root, Vector3.zero), deskSurface, crt, -1, backZ);
        BesideMonitor(Spawn("Rotameter", root, Vector3.zero), deskSurface, crt, 1, backZ);

        // Desktop: six-way chemical selector, dosing dial, two flow sliders, the emergency purge,
        // the release button strip along the front.
        // On two rows curving round the seat, each part turned to face it:
        //   back row:  mix selector | dosing dial (centre) | the sliders, running up the desk | purge
        //   front row: release strip (centre)
        var area = deskSurface.GetComponent<Renderer>().bounds;
        float cx = area.center.x;
        DeskAt(Spawn("MixSelector", root, Vector3.zero), deskSurface, -0.34f, BackRow(area, -0.34f) - 0.02f, true);
        PlaceDial("RotaryDial", root, deskSurface, U(area, cx), V(area, BackRow(area, 0f) - 0.07f));
        TripoThermalMockup.PlaceSlider(root, deskSurface, U(area, cx + 0.225f), V(area, area.min.z + 0.61f), 0.5f * FacingYaw(area, cx + 0.225f, area.min.z + 0.61f));
        TripoThermalMockup.PlaceSlider(root, deskSurface, U(area, cx + 0.34f), V(area, area.min.z + 0.61f), 0.5f * FacingYaw(area, cx + 0.34f, area.min.z + 0.61f));
        DeskAt(Spawn("PurgeBox", root, Vector3.zero), deskSurface, 0.48f, area.min.z + 0.59f, true);
        // Dead centre: just off it, the strip straddles a raised patch of the desk and tips over.
        DeskInto(Spawn("ButtonStrip", root, Vector3.zero), deskSurface, 0f, FrontRow(area, 0f));

        // Side cabinet: the gas chromatograph reading the chamber air, a bottle of acid, a gas mask
        // within reach (the desk has no room left for it).
        var cabinet = Spawn("Cabinet", root, Vector3.zero);
        if (cabinet != null)
        {
            cabinet.transform.position = new Vector3(db.max.x + Width(cabinet) / 2 + 0.1f, 0, backZ - Depth(cabinet) / 2 - 0.05f);
            var top = Surface(cabinet);
            DropOnto(Spawn("Chromatograph", root, Vector3.zero), top, 0.45f, 0.5f, false, -10f);
            DropOnto(Spawn("AcidBottle", root, Vector3.zero), top, 0.88f, 0.3f, false, 20f);
            DropOnto(Spawn("GasMask", root, Vector3.zero), top, 0.2f, 0.25f, false, 25f);
            CountermeasurePanel(root, cabinet);
        }

        // Back wall: regulator and gas detector beside the desk, clock, biohazard sign.
        WallMount(Spawn("GasRegulator", root, Vector3.zero), new Vector3(-1.3f, 1.15f, backZ), 0f);
        WallMount(Spawn("GasDetector", root, Vector3.zero), new Vector3(-1.3f, 1.65f, backZ), 0f);
        WallMount(Spawn("WallClock", root, Vector3.zero), new Vector3(1.35f, 2.05f, backZ), 0f);
        WallMount(Spawn("SignBiohazard", root, Vector3.zero), new Vector3(1.65f, 1.78f, backZ), 0f);

        // Left wall: flammables cabinet, mask rack, the hazmat suit on its hook, sprayer by it.
        WallMount(Spawn("FlammableCabinet", root, Vector3.zero), new Vector3(leftX, 0, backZ - 0.45f), -90f);
        WallMount(Spawn("MaskRack", root, Vector3.zero), new Vector3(leftX, 1.0f, 0.4f), -90f);
        WallMount(Spawn("HazmatSuit", root, Vector3.zero), new Vector3(leftX, 0.1f, -0.65f), -90f);
        Spawn("Sprayer", root, new Vector3(leftX + 0.3f, 0, -1.35f), -60f);

        // Right wall: workbench with the bottle rack and ring stand, eye wash by the door side.
        var bench = Spawn("Workbench", root, Vector3.zero);
        WallMount(bench, new Vector3(rightX, 0, -0.35f), 90f);
        if (bench != null)
        {
            var top = Surface(bench);
            DropOnto(Spawn("BottleRack", root, Vector3.zero), top, 0.5f, 0.3f, false, 90f);
            DropOnto(Spawn("RingStand", root, Vector3.zero), top, 0.5f, 0.75f, false, 90f);
            DropOnto(Spawn("Gloves", root, Vector3.zero), top, 0.3f, 0.55f, false, 60f);
        }
        WallMount(Spawn("EyeWash", root, Vector3.zero), new Vector3(rightX, 0.8f, -1.45f), 90f);

        Spawn("Chair", root, new Vector3(-0.9f, 0, db.min.z - 0.3f), 30f);

        var ceilingLight = Spawn("FluorescentLight", root, Vector3.zero);
        if (ceilingLight != null) ceilingLight.transform.position = new Vector3(0, size.y - Height(ceilingLight), -0.2f);
        AddLight(root, "Light_Ceiling", LightType.Point, new Vector3(0, size.y - 0.4f, -0.2f), new Color(0.95f, 1f, 0.88f), 1.4f, 5f);
        if (crt != null)
        {
            var cb = BoundsOf(crt);
            AddLight(root, "Light_CrtGlow", LightType.Point, new Vector3(cb.center.x, cb.center.y, cb.min.z - 0.35f), new Color(0.6f, 1f, 0.7f), 0.6f, 1.8f);
        }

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
        SpawnFacing("Scp106", root, centre, cctvPos);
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

    /// <summary>Spawns a part on the floor at position, its front (-Z) turned towards target.</summary>
    static GameObject SpawnFacing(string role, Transform root, Vector3 position, Vector3 target)
    {
        var d = target - position;
        return Spawn(role, root, position, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
    }
}
