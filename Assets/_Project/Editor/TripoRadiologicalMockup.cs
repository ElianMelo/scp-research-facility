using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static TripoMockupKit;

/// <summary>
/// Mockup of the SCP-650 radiological experiment, built from the split Tripo kits: an operator desk
/// with a wavelength selector, key switch, joystick for the manipulator arm and a guarded switch,
/// radiation counters on the hutch, and a shielded concrete chamber where IR, UV, laser and gamma
/// emitters are aimed at the statue, filmed by a low-res security camera whose feed is on the CRT.
/// For checking the assets in context, not gameplay. Roles and helpers are in TripoMockupKit.
/// </summary>
public static class TripoRadiologicalMockup
{
    static readonly Vector3 ChamberOrigin = new Vector3(0, 0, 80);

    [MenuItem("Tools/Tripo/Build Radiological (650) Mockup Scene")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build(string path = null)
    {
        Begin();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.075f, 0.07f);
        RenderSettings.skybox = null;

        var chamber = new GameObject("TestChamber_650").transform;
        chamber.position = ChamberOrigin;
        var feed = BuildChamber(chamber);

        var control = new GameObject("ControlRoom").transform;
        BuildControlRoom(control, feed);

        Physics.SyncTransforms();
        path ??= SceneDir + "/Tripo_RadiologicalMockup.unity";
        EditorSceneManager.SaveScene(scene, path);
        return $"Saved {path}" + (log.Count > 0 ? "\n" + string.Join("\n", log) : "");
    }

    // ---------------------------------------------------------------- control room

    static void BuildControlRoom(Transform root, RenderTexture feed)
    {
        var size = new Vector3(4f, 2.6f, 3.5f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_ControlFloor", new Color(0.12f, 0.12f, 0.11f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_RadWall", new Color(0.24f, 0.26f, 0.22f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        DressRoom(root, size, "SteelWall", "GratingFloor", 1.3f);
        float backZ = size.z / 2, rightX = size.x / 2, leftX = -size.x / 2;

        var desk = Spawn("Desk", root, Vector3.zero);
        if (desk == null) return;
        var deskSurface = Surface(desk);
        desk.transform.position += new Vector3(0, 0, backZ - 0.25f - BoundsOf(desk).max.z);
        desk.transform.position += new Vector3(-BoundsOf(desk).center.x, 0, 0);
        var db = BoundsOf(desk);

        // Hutch: Geiger rate meter, the CRT with the chamber feed, the scintillation counter.
        var crt = PlaceMonitor(root, deskSurface, feed);
        BesideMonitor(Spawn("GeigerMeter", root, Vector3.zero), deskSurface, crt, -1, backZ);
        BesideMonitor(Spawn("ScintCounter", root, Vector3.zero), deskSurface, crt, 1, backZ);

        // Desktop: wavelength selector (IR to UV), key switch arming the sources, joystick for the
        // manipulator arm, guarded switch for the gamma source, the emitter selector buttons.
        // On two rows curving round the seat, each part turned to face it:
        //   back row:  wavelength panel | key switch | joystick (centre) | guarded switch | charger
        //   front row: mug | emission strip (centre)
        var area = deskSurface.GetComponent<Renderer>().bounds;
        DeskAt(Spawn("WavelengthPanel", root, Vector3.zero), deskSurface, -0.37f, BackRow(area, -0.37f), true);
        DeskInto(Spawn("KeySwitch", root, Vector3.zero), deskSurface, -0.145f, BackRow(area, -0.145f) - 0.06f);
        DeskAt(Spawn("Joystick", root, Vector3.zero), deskSurface, 0f, BackRow(area, 0f) - 0.07f, true);
        DeskAt(Spawn("GuardedSwitch", root, Vector3.zero), deskSurface, 0.19f, BackRow(area, 0.19f) - 0.03f, true);
        DeskInto(Spawn("ButtonStrip", root, Vector3.zero), deskSurface, 0f, FrontRow(area, 0f));
        DeskAt(Spawn("DosimeterCharger", root, Vector3.zero), deskSurface, 0.42f, BackRow(area, 0.42f) - 0.05f, true);
        DeskAt(Spawn("Mug", root, Vector3.zero), deskSurface, -0.42f, FrontRow(area, -0.42f) + 0.04f, false);

        // Side cabinet: chart recorder logging the dose, the rotating warning beacon.
        var cabinet = Spawn("Cabinet", root, Vector3.zero);
        if (cabinet != null)
        {
            cabinet.transform.position = new Vector3(db.max.x + Width(cabinet) / 2 + 0.1f, 0, backZ - Depth(cabinet) / 2 - 0.05f);
            var top = Surface(cabinet);
            DropOnto(Spawn("ChartRecorder", root, Vector3.zero), top, 0.35f, 0.5f, false, -10f);
            DropOnto(Spawn("RadBeacon", root, Vector3.zero), top, 0.8f, 0.55f, false);
            CountermeasurePanel(root, cabinet);
        }

        // Back wall: film badge board, clock. Left wall: lead-lined cabinet and filing cabinet.
        WallMount(Spawn("BadgeBoard", root, Vector3.zero), new Vector3(-1.65f, 0.62f, backZ), 0f);
        WallMount(Spawn("WallClock", root, Vector3.zero), new Vector3(1.35f, 2.05f, backZ), 0f);
        WallMount(Spawn("LeadCabinet", root, Vector3.zero), new Vector3(leftX, 0, backZ - 0.45f), -90f);
        WallMount(Spawn("FilingCabinet", root, Vector3.zero), new Vector3(leftX, 0, 0.35f), -90f);
        WallMount(Spawn("DeconShower", root, Vector3.zero), new Vector3(rightX, 0, -0.4f), 90f);

        Spawn("Chair", root, new Vector3(-0.9f, 0, db.min.z - 0.3f), 30f);

        // Radiation sign and fuse box on the back wall, chalkboard of dose formulas on the left
        // wall's front half, extinguisher and dead plant in the front corners.
        WallMount(Spawn("SignRadiation", root, Vector3.zero), new Vector3(1.6f, 1.72f, backZ), 0f);
        WallMount(Spawn("FuseBox", root, Vector3.zero), new Vector3(-1.75f, 1.75f, backZ), 0f);
        WallMount(Spawn("Chalkboard", root, Vector3.zero), new Vector3(leftX, 1.1f, -0.85f), -90f);
        WallMount(Spawn("Extinguisher", root, Vector3.zero), new Vector3(rightX, 0.3f, -1.35f), 90f);
        Spawn("DeadPlant", root, new Vector3(leftX + 0.3f, 0, -1.45f), 40f);

        var ceilingLight = Spawn("FluorescentLight", root, Vector3.zero);
        if (ceilingLight != null) ceilingLight.transform.position = new Vector3(0, size.y - Height(ceilingLight), -0.2f);
        AddLight(root, "Light_Ceiling", LightType.Point, new Vector3(0, size.y - 0.4f, -0.2f), new Color(1f, 0.92f, 0.75f), 1.3f, 5f);
        if (crt != null)
        {
            var cb = BoundsOf(crt);
            AddLight(root, "Light_CrtGlow", LightType.Point, new Vector3(cb.center.x, cb.center.y, cb.min.z - 0.35f), new Color(0.6f, 1f, 0.7f), 0.6f, 1.8f);
        }
        var beacon = root.Find("RadBeacon");
        if (beacon != null)
            AddLight(root, "Light_Beacon", LightType.Point, BoundsOf(beacon.gameObject).center + Vector3.up * 0.1f, new Color(1f, 0.2f, 0.8f), 0.8f, 2.5f);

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
            TripoReviewScenes.GetOrCreateMaterial("Mock_ConcreteWall", new Color(0.46f, 0.47f, 0.43f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        Vector3 o = root.position;
        float hx = size.x / 2, hz = size.z / 2;
        var statuePos = o + new Vector3(0, 0, 0.5f);
        var aim = statuePos + Vector3.up * 1.1f;

        // Painted concrete walls and floor, a porthole in the right wall, concrete pillars in the
        // back corners, a hazard frame round the door, signs, and hazard stripes round the plinth.
        DressRoom(root, size, "PaintedWall", "ConcreteFloor", 6f); // one tile: its drain sits under the plinth
        WallSection("PortholeWall", root, o + new Vector3(hx, 0, -1.6f), size.y, 90f);
        foreach (var x in new[] { -hx + 0.35f, hx - 0.35f })
            Spawn("Pillar", root, o + new Vector3(x, 0, hz - 0.35f));
        WallMount(Spawn("HazardFrame", root, Vector3.zero), o + new Vector3(-hx, 0, -1.9f), -90f);
        WallMount(Spawn("SignRadiation", root, Vector3.zero), o + new Vector3(-1.7f, 2.2f, hz), 0f);
        WallMount(Spawn("FireAlarm", root, Vector3.zero), o + new Vector3(-hx, 1.4f, -0.75f), -90f);
        foreach (var z in new[] { -0.45f, 1.45f })
            LayDown("HazardStrip", root, o + new Vector3(0, 0, z), 90f);

        // SCP-650 before the drain, near enough the security camera to be made out, turned towards it.
        var cctvPos = o + new Vector3(hx - 0.45f, size.y - 0.7f, -hz + 0.35f);
        var stand = o + new Vector3(0.5f, 0, -0.7f);
        PlaceModel(SubjectAnimationBuilder.Scp650Fbx, "Statue650", root, stand, Heading(stand, cctvPos), 1.67f);

        // Emitters in an arc around it, each aimed at the statue: gamma irradiator arm, infrared
        // panel, ultraviolet flood, laser on its tripod, the purple UV tube against the wall.
        SpawnFacing("Irradiator", root, o + new Vector3(-1.1f, 0, 1.6f), aim);
        SpawnFacing("IrPanel", root, o + new Vector3(1.4f, 0, 1.7f), aim);
        SpawnFacing("UvFlood", root, o + new Vector3(-1.7f, 0, -0.2f), aim);
        SpawnFacing("Laser", root, o + new Vector3(-1.0f, 0, -1.5f), aim);
        WallMount(Spawn("UvTube", root, Vector3.zero), o + new Vector3(-hx, 0, 1.6f), -90f);

        // Back wall: shielded observation window behind a low lead-brick wall, manipulator arm.
        WallMount(Spawn("LeadWindow", root, Vector3.zero), o + new Vector3(0.6f, 0.5f, hz), 0f);
        Spawn("LeadBricks", root, o + new Vector3(0.6f, 0, hz - 0.7f));
        SpawnFacing("Manipulator", root, o + new Vector3(-0.6f, 0, hz - 0.6f), aim);

        // Right wall: source drum on its rails running towards the statue. Left wall: the optics
        // bench on a pair of cabinets. Corners: lead canister and shield, waste drums, sign by the door.
        var rails = Spawn("SourceRails", root, o + new Vector3(2.1f, 0, 0.6f));
        if (rails != null) Spawn("SourceDrum", root, o + new Vector3(2.1f, Height(rails), 0.9f));
        OpticsBench(root, o + new Vector3(-hx, 0, 0.35f), -90f);

        var tray = Spawn("TrayCart", root, o + new Vector3(-0.75f, 0, -0.5f), 20f);
        if (tray != null)
        {
            var top = Surface(tray);
            DropOnto(Spawn("LeadPig", root, Vector3.zero), top, 0.3f, 0.5f, false, 20f);
            DropOnto(Spawn("RadiumJar", root, Vector3.zero), top, 0.7f, 0.5f, false, 20f);
        }
        Spawn("LeadCanister", root, o + new Vector3(2.45f, 0, 1.6f), -30f);
        Spawn("LeadShield", root, o + new Vector3(-2.2f, 0, 2.4f), 160f);
        Spawn("WasteDrum", root, o + new Vector3(2.4f, 0, 2.4f), 20f);
        Spawn("WasteDrum", root, o + new Vector3(1.85f, 0, 2.5f), -30f);
        Spawn("RadSignPost", root, o + new Vector3(-2.4f, 0, -0.8f), -90f);
        WallMount(Spawn("DoorAssembly", root, Vector3.zero), o + new Vector3(-hx, 0, -1.9f), -90f);
        WallMount(Spawn("RadBeacon", root, Vector3.zero), o + new Vector3(-hx, 2.5f, -0.9f), -90f);

        foreach (var z in new[] { -1.4f, 1.2f })
        {
            var tube = Spawn("FluorescentLight", root, Vector3.zero);
            if (tube != null) tube.transform.position = o + new Vector3(0, size.y - Height(tube), z);
        }
        AddLight(root, "Light_Overhead", LightType.Point, o + new Vector3(0, size.y - 0.5f, 0), new Color(0.85f, 0.95f, 0.9f), 1.6f, 8f);
        Aim(AddSpot(root, "Light_Uv", o + new Vector3(-1.6f, 1.5f, -0.15f), new Color(0.55f, 0.25f, 1f), 6f, 6f, 40f), aim);
        Aim(AddSpot(root, "Light_Ir", o + new Vector3(1.3f, 1.2f, 1.55f), new Color(1f, 0.15f, 0.05f), 5f, 5f, 50f), aim);
        AddLight(root, "Light_Beacon", LightType.Point, o + new Vector3(-hx + 0.3f, 2.65f, -0.9f), new Color(1f, 0.2f, 0.8f), 1.2f, 3f);

        return SecurityFeed(root, "Chamber650Feed", cctvPos, aim);
    }

    /// <summary>Spawns a part on the floor at position, its front (-Z) turned towards target.</summary>
    static GameObject SpawnFacing(string role, Transform root, Vector3 position, Vector3 target)
    {
        var d = target - position;
        return Spawn(role, root, position, Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg);
    }

    /// <summary>
    /// The optics bench on two side cabinets standing together against a wall; yaw as WallMount.
    /// </summary>
    static void OpticsBench(Transform root, Vector3 wallPoint, float yaw)
    {
        var a = Spawn("Cabinet", root, Vector3.zero);
        var b = Spawn("Cabinet", root, Vector3.zero);
        if (a == null || b == null) return;
        var along = Quaternion.Euler(0, yaw, 0) * Vector3.right * (Width(a) / 2);
        WallMount(a, wallPoint - along, yaw);
        WallMount(b, wallPoint + along, yaw);
        var bench = Spawn("OpticsBench", root, Vector3.zero);
        if (bench == null) return;
        WallMount(bench, wallPoint + new Vector3(0, BoundsOf(a).max.y, 0), yaw);
        bench.transform.position += Quaternion.Euler(0, yaw, 0) * Vector3.back * 0.08f;
    }

    static Light AddSpot(Transform root, string name, Vector3 position, Color color, float intensity, float range, float angle)
    {
        AddLight(root, name, LightType.Spot, position, color, intensity, range, angle);
        return root.Find(name).GetComponent<Light>();
    }

    static void Aim(Light light, Vector3 target) => light.transform.rotation = Quaternion.LookRotation(target - light.transform.position);
}
