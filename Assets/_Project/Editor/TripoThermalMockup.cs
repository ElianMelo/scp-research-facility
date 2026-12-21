using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static TripoMockupKit;

/// <summary>
/// Mockup of the SCP-939 thermal experiment, built from the split Tripo kits: an operator desk with
/// physical controls and a CRT, and a separate test chamber filmed by a low-res security camera
/// whose feed is shown on the CRT. For checking the assets in context, not gameplay.
/// Roles, sizes and placement helpers are in TripoMockupKit.
/// </summary>
public static class TripoThermalMockup
{
    const string Scp939Path = "Assets/_Project/Models/SCP 939/SCP_939.fbx";
    static readonly Vector3 ChamberOrigin = new Vector3(0, 0, 40);

    [MenuItem("Tools/Tripo/Build Thermal Mockup Scene")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build(string path = null)
    {
        Begin();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.08f, 0.08f);
        RenderSettings.skybox = null;

        var chamber = new GameObject("TestChamber_939").transform;
        chamber.position = ChamberOrigin;
        var feed = BuildChamber(chamber);

        var control = new GameObject("ControlRoom").transform;
        BuildControlRoom(control, feed);

        Physics.SyncTransforms();
        path ??= SceneDir + "/Tripo_ThermalMockup.unity";
        EditorSceneManager.SaveScene(scene, path);
        return $"Saved {path}" + (log.Count > 0 ? "\n" + string.Join("\n", log) : "");
    }

    // ---------------------------------------------------------------- control room

    internal static void BuildControlRoom(Transform root, RenderTexture feed)
    {
        var size = new Vector3(4f, 2.6f, 3.5f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_ControlFloor", new Color(0.12f, 0.12f, 0.11f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_ControlWall", new Color(0.22f, 0.24f, 0.22f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        DressRoom(root, size, "PaintedWall", "CheckerFloor", 1.3f);
        float backZ = size.z / 2, rightX = size.x / 2, leftX = -size.x / 2;

        var desk = Spawn("Desk", root, Vector3.zero);
        if (desk == null) return;
        var deskSurface = Surface(desk);
        desk.transform.position += new Vector3(0, 0, backZ - 0.25f - BoundsOf(desk).max.z);
        desk.transform.position += new Vector3(-BoundsOf(desk).center.x, 0, 0);
        var db = BoundsOf(desk);

        var cabinet = Spawn("Cabinet", root, Vector3.zero);
        if (cabinet != null)
        {
            cabinet.transform.position = new Vector3(db.max.x + Width(cabinet) / 2 + 0.1f, 0, backZ - Depth(cabinet) / 2 - 0.05f);
            var top = Surface(cabinet);
            DropOnto(Spawn("Printer", root, Vector3.zero), top, 0.5f, 0.5f, false, -10f);
            CountermeasurePanel(root, cabinet);
        }

        // Hutch along the back of the desk: CRT in the middle, temperature on the nixie display,
        // the green readout on the left.
        var crt = PlaceMonitor(root, deskSurface, feed);
        BesideMonitor(Spawn("NixieDisplay", root, Vector3.zero), deskSurface, crt, 1, backZ);
        BesideMonitor(Spawn("Readout", root, Vector3.zero), deskSurface, crt, -1, backZ);

        // Thermal controls on the desktop (x within ±0.55 m of the centre, z from the front edge
        // at 0.40 m to the hutch at 0.90 m), on two rows curving round the seat, each part turned
        // to face it like a console. Three zones with room between them:
        //   left:   cold and hot injection (back), the three toggles (front)
        //   centre: power dial and experiment lever (back), profile strip (front)
        //   right:  the two sliders, running up the desk
        // The mug and ashtray stand on the cabinet beside the desk.
        // Placement order matters: ExperimentSceneBuilder wires them by it.
        var area = deskSurface.GetComponent<Renderer>().bounds;
        float Back(float x) => BackRow(area, x);
        float Front(float x) => FrontRow(area, x);
        GameObject OnDesk(GameObject item, float x, float z, bool align, float extraYaw = 0f) =>
            DropOnto(item, deskSurface, U(area, x), V(area, z), align, FacingYaw(area, x, z) + extraYaw) ? item : null;

        LayInto(Spawn("ButtonStrip", root, Vector3.zero), deskSurface, U(area, 0f), V(area, Front(0f)));
        var cold = PlaceButton(root, deskSurface, U(area, -0.45f), V(area, Back(-0.45f)), FacingYaw(area, -0.45f, Back(-0.45f)));
        PlaceButton(root, deskSurface, U(area, -0.30f), V(area, Back(-0.30f)), FacingYaw(area, -0.30f, Back(-0.30f)));
        Tint(cold, "Mock_ButtonCold", new Color(0.3f, 0.55f, 1f));
        OnDesk(Spawn("Knob", root, Vector3.zero), -0.14f, Back(-0.14f), true);
        // Turned only part way to the seat: they are long, and fully turned they'd fan into the strip.
        PlaceSlider(root, deskSurface, U(area, 0.27f), V(area, 0.63f), 0.5f * FacingYaw(area, 0.27f, 0.63f));
        PlaceSlider(root, deskSurface, U(area, 0.42f), V(area, 0.63f), 0.5f * FacingYaw(area, 0.42f, 0.63f));

        // Lever: the base's slot runs towards the operator, so the handle throws fore and aft.
        var leverBase = OnDesk(Spawn("LeverBase", root, Vector3.zero), 0.02f, Back(0f) - 0.02f, true, 90f);
        if (leverBase != null)
            StackOn(Spawn("LeverHandle", root, Vector3.zero), leverBase, 0.8f);

        for (int i = 0; i < 3; i++)
        {
            float x = -0.50f + i * 0.13f;
            var plate = Spawn("TogglePlate", root, Vector3.zero);
            if (LayInto(plate, deskSurface, U(area, x), V(area, Front(x) + 0.02f), 0f, FacingYaw(area, x, Front(x))))
                OnFace(Spawn("ToggleStick", root, Vector3.zero), plate, 0.5f, 0.45f, 0.004f);
        }

        if (cabinet != null)
        {
            var top = Surface(cabinet);
            DropOnto(Spawn("CagedLamp", root, Vector3.zero), top, 0.85f, 0.2f, false);
            DropOnto(Spawn("Clipboard", root, Vector3.zero), top, 0.2f, 0.25f, false, 15f);
            DropOnto(Spawn("Ashtray", root, Vector3.zero), top, 0.5f, 0.72f, false, 20f);
            DropOnto(Spawn("Mug", root, Vector3.zero), top, 0.82f, 0.5f, false, 40f);
        }

        // Walls: instruments and clock at the back, valve and knife switch on the right.
        WallMount(Spawn("Thermometer", root, Vector3.zero), new Vector3(-1.88f, 1.15f, backZ), 0f);
        WallMount(Spawn("Gauge", root, Vector3.zero), new Vector3(-1.6f, 1.62f, backZ), 0f);
        WallMount(Spawn("WallClock", root, Vector3.zero), new Vector3(1.35f, 2.05f, backZ), 0f);

        var valveZ = db.min.z + 0.2f;
        var valveBody = Spawn("ValveBody", root, Vector3.zero);
        WallMount(valveBody, new Vector3(rightX, 0.95f, valveZ), 90f);
        var wheel = Spawn("ValveWheel", root, Vector3.zero);
        WallMount(wheel, new Vector3(rightX - (valveBody != null ? Depth(valveBody) : 0.15f), 0.95f, valveZ), 90f);

        var knife = Spawn("KnifeBase", root, Vector3.zero);
        WallMount(knife, new Vector3(rightX, 1.2f, valveZ - 0.75f), 90f);
        WallMount(Spawn("KnifeBlade", root, Vector3.zero), new Vector3(rightX - (knife != null ? Depth(knife) : 0.1f), 1.25f, valveZ - 0.75f), 90f);

        WallMount(Spawn("FilingCabinet", root, Vector3.zero), new Vector3(leftX, 0, 0.9f), -90f);
        Spawn("Chair", root, new Vector3(-1.1f, 0, db.min.z - 0.3f), 35f);
        WallMount(Spawn("DeskLamp", root, Vector3.zero), new Vector3(leftX + 0.05f, 1.32f, 0.9f), -90f);

        // Facility clutter: floor plan and extinguisher on the left wall, calendar by the clock,
        // phone and water cooler towards the front of the right wall, conduit along its top.
        WallMount(Spawn("FloorPlan", root, Vector3.zero), new Vector3(leftX, 1.25f, -0.2f), -90f);
        WallMount(Spawn("Extinguisher", root, Vector3.zero), new Vector3(leftX, 0.3f, -1.0f), -90f);
        Spawn("TrashBin", root, new Vector3(leftX + 0.3f, 0, 0.3f), 20f);
        WallMount(Spawn("Calendar", root, Vector3.zero), new Vector3(1.66f, 1.7f, backZ), 0f);
        WallMount(Spawn("WallPhone", root, Vector3.zero), new Vector3(rightX, 1.2f, -0.95f), 90f);
        WallMount(Spawn("WaterCooler", root, Vector3.zero), new Vector3(rightX, 0, -1.45f), 90f);
        WallMount(Spawn("Conduit", root, Vector3.zero), new Vector3(rightX, 2.1f, 0f), 90f);

        var ceilingLight = Spawn("FluorescentLight", root, Vector3.zero);
        if (ceilingLight != null) ceilingLight.transform.position = new Vector3(0, size.y - Height(ceilingLight), -0.2f);
        AddLight(root, "Light_Ceiling", LightType.Point, new Vector3(0, size.y - 0.4f, -0.2f), new Color(1f, 0.92f, 0.75f), 1.6f, 5f);
        if (crt != null)
        {
            var cb = BoundsOf(crt);
            AddLight(root, "Light_CrtGlow", LightType.Point, new Vector3(cb.center.x, cb.center.y, cb.min.z - 0.35f), new Color(0.6f, 1f, 0.7f), 0.6f, 1.8f);
        }

        // Operator's seated view, looking over the controls at the CRT.
        OperatorCamera(root, db);

        // Wide view of the whole room, for reviewing the layout.
        var overview = new GameObject("ControlRoomOverviewCam").AddComponent<Camera>();
        overview.transform.SetParent(root, false);
        overview.transform.position = new Vector3(-1.6f, 2.2f, -1.6f);
        overview.transform.LookAt(new Vector3(0.3f, 0.9f, db.center.z));
        overview.fieldOfView = 70f;
        overview.targetDisplay = 1; // Display 2, so the Game view keeps the operator's view
        overview.depth = -10;
    }

    /// <summary>
    /// A button housing set into the panel (its deep body sinks into the desk, the bezel stands
    /// proud) with its mushroom cap in the bezel. Returns the cap.
    /// </summary>
    internal static GameObject PlaceButton(Transform root, MeshCollider surface, float u, float v, float yaw = 0f)
    {
        var housing = Spawn("ButtonHousing", root, Vector3.zero);
        if (!LayInto(housing, surface, u, v, 0.03f, yaw)) return null;
        var cap = Spawn("ButtonCap", root, Vector3.zero);
        OnFace(cap, housing, 0.5f, 0.5f, 0.012f);
        return cap;
    }

    /// <summary>A slider track flat on the panel, its slot up the slope, with its knob part way up.</summary>
    internal static void PlaceSlider(Transform root, MeshCollider surface, float u, float v, float yaw = 0f)
    {
        var track = Spawn("SliderTrack", root, Vector3.zero);
        if (!DropOnto(track, surface, u, v, true, yaw)) return;
        var panel = track.transform.rotation;
        float thickness = Height(track), length = Depth(track);
        var knob = Spawn("SliderKnob", root, Vector3.zero);
        if (knob == null) return;
        knob.transform.rotation = panel;
        knob.transform.position = track.transform.position + panel * (Vector3.forward * length * 0.15f + Vector3.up * thickness * 0.6f);
    }

    // ---------------------------------------------------------------- test chamber

    internal static RenderTexture BuildChamber(Transform root)
    {
        var size = new Vector3(7f, 3.6f, 7f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_ChamberFloor", new Color(0.2f, 0.21f, 0.21f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_ChamberWall", new Color(0.45f, 0.47f, 0.45f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        Vector3 o = root.position;
        float hx = size.x / 2, hz = size.z / 2;

        // Riveted steel walls, diamond plate floor. An exhaust fan section in the left wall,
        // I-beam columns in the back corners, ducts and pipes under the ceiling.
        DressRoom(root, size, "SteelWall", "DiamondFloor", 1.4f);
        WallSection("FanWall", root, o + new Vector3(-hx, 0, 1.6f), size.y, -90f);
        foreach (var x in new[] { -hx + 0.2f, hx - 0.2f })
            Spawn("IBeam", root, o + new Vector3(x, 0, hz - 0.2f)); // half in the walls, clear of the pump
        RunAlong("AirDuct", root, o + new Vector3(-hx, size.y - 0.35f, 2.7f), o + new Vector3(hx, size.y - 0.35f, 2.7f));
        // Along the left wall: on the right it would cross the security camera's view.
        RunAlong("PipeBundle", root, o + new Vector3(-hx + 0.25f, size.y - 0.3f, hz), o + new Vector3(-hx + 0.25f, size.y - 0.3f, -hz));

        // Hazard stripes between the barrier posts, a no-entry sign by the door, eye wash on the
        // right wall, crates in the front corner.
        foreach (var x in new[] { -0.8f, 0.8f })
            LayDown("HazardStrip", root, o + new Vector3(x, 0, -0.6f), 90f);
        WallMount(Spawn("SignNoEntry", root, Vector3.zero), o + new Vector3(-hx, 1.5f, -2.4f), -90f);
        WallMount(Spawn("EyeWash", root, Vector3.zero), o + new Vector3(hx, 0.8f, -0.5f), 90f);
        WallMount(Spawn("Crates", root, Vector3.zero), o + new Vector3(-hx, 0, -2.6f), -90f);

        // Centre: cryo tube on its pedestal, a drain grate in front, barrier posts around it.
        var pedestal = Spawn("Pedestal", root, o + new Vector3(0, 0, 0.6f));
        var tube = Spawn("TubeUnit", root, o + new Vector3(0, 0, 0.6f));
        if (tube != null && pedestal != null) DropOnto(tube, Surface(pedestal), 0.5f, 0.5f, false);
        var grate = Spawn("FloorGrate", root, o + new Vector3(0, 0, -1.0f));
        if (grate != null) grate.transform.rotation = Quaternion.Euler(90, 0, 0); // front (-Z) faces up
        foreach (var x in new[] { -1.6f, 1.6f })
            Spawn("BarrierPost", root, o + new Vector3(x, 0, -0.6f));

        // Thermal hardware around the tube: heat lamp, burner, dewar, vacuum pump.
        Spawn("HeatLamp", root, o + new Vector3(1.5f, 0, 1.5f), -135f);
        Spawn("Burner", root, o + new Vector3(-1.4f, 0, 1.4f), 135f);
        WallMount(Spawn("Dewar", root, Vector3.zero), o + new Vector3(-hx, 0, 2.6f), -90f);
        WallMount(Spawn("VacuumPump", root, Vector3.zero), o + new Vector3(hx, 0, 2.6f), 90f);

        // SCP-939 on the floor in front of the tube.
        var scp = AssetDatabase.LoadAssetAtPath<GameObject>(Scp939Path);
        if (scp != null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(scp, root);
            go.name = "SCP-939";
            // The FBX carries Blender point lights of intensity 100 to 10000; they blow out the room.
            foreach (var light in go.GetComponentsInChildren<Light>()) light.enabled = false;
            go.transform.rotation = Quaternion.Euler(0, 200f, 0);
            go.transform.position = o + new Vector3(0.9f, 0, -1.6f);
            var b = RendererBounds(go);
            float longest = Mathf.Max(b.size.x, b.size.z);
            if (longest > 0) go.transform.localScale *= 2.2f / longest;
            b = RendererBounds(go);
            go.transform.position += Vector3.up * (o.y - b.min.y);
        }
        else log.Add("SCP-939 model not found at " + Scp939Path);

        // Machinery in front of the back wall panels, pipes and door on the sides.
        WallMount(Spawn("MachineA", root, Vector3.zero), o + new Vector3(-2.3f, 0, hz - 0.15f), 0f);
        WallMount(Spawn("MachineB", root, Vector3.zero), o + new Vector3(2.3f, 0, hz - 0.15f), 0f);
        WallMount(Spawn("PipeValve", root, Vector3.zero), o + new Vector3(hx, 0, 0.6f), 90f);
        WallMount(Spawn("DoorAssembly", root, Vector3.zero), o + new Vector3(-hx, 0, -0.9f), -90f);
        WallMount(Spawn("Beacon", root, Vector3.zero), o + new Vector3(-hx, 2.7f, 0.6f), -90f);
        WallMount(Spawn("JunctionBox", root, Vector3.zero), o + new Vector3(hx, 1.2f, -1.6f), 90f);

        var duct = Spawn("VentDuct", root, Vector3.zero);
        if (duct != null) duct.transform.position = o + new Vector3(-1.8f, size.y - Height(duct), 1.8f);
        var ceilingLight = Spawn("FluorescentLight", root, Vector3.zero);
        if (ceilingLight != null) ceilingLight.transform.position = o + new Vector3(0, size.y - Height(ceilingLight), -1.2f);

        AddLight(root, "Light_TubeCold", LightType.Spot, o + new Vector3(0, size.y - 0.2f, 0.6f), new Color(0.65f, 0.85f, 1f), 6f, 7f, 60f);
        AddLight(root, "Light_Fill", LightType.Point, o + new Vector3(0, size.y - 0.5f, -1.2f), new Color(0.9f, 0.95f, 1f), 1.4f, 9f);
        AddLight(root, "Light_Beacon", LightType.Point, o + new Vector3(-hx + 0.4f, 2.6f, 0.6f), new Color(1f, 0.45f, 0.1f), 0.8f, 3f);
        AddLight(root, "Light_HeatLamp", LightType.Point, o + new Vector3(1.2f, 1.5f, 1.2f), new Color(1f, 0.35f, 0.1f), 1.0f, 2.5f);

        // Security camera high in the front-right corner, aimed at the tube; its feed goes to the CRT.
        var lookTarget = o + new Vector3(0, 1.0f, 0.2f);
        var cctvPos = o + new Vector3(hx - 0.45f, size.y - 0.75f, -hz + 0.35f);
        var cctv = Spawn("CctvCamera", root, cctvPos);
        var flat = Vector3.ProjectOnPlane(lookTarget - cctvPos, Vector3.up);
        if (cctv != null) cctv.transform.rotation = Quaternion.LookRotation(-flat);

        var rtPath = SceneDir + "/ChamberFeed.renderTexture";
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
        if (rt == null)
        {
            rt = new RenderTexture(320, 240, 16) { filterMode = FilterMode.Point, name = "ChamberFeed" };
            AssetDatabase.CreateAsset(rt, rtPath);
        }
        var feedCam = new GameObject("ChamberCam").AddComponent<Camera>();
        feedCam.transform.SetParent(root, false);
        feedCam.transform.position = cctvPos + Vector3.down * 0.05f + flat.normalized * 0.45f;
        feedCam.transform.LookAt(lookTarget);
        feedCam.fieldOfView = 78f;
        feedCam.nearClipPlane = 0.05f;
        feedCam.clearFlags = CameraClearFlags.SolidColor;
        feedCam.backgroundColor = Color.black;
        feedCam.targetTexture = rt;
        return rt;
    }

}
