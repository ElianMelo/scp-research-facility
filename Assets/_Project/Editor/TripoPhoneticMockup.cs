using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static TripoMockupKit;

/// <summary>
/// Mockup of the SCP-049 phonetic experiment, built from the split Tripo kits: an operator desk with
/// audio controls (frequency dial, equalizer, push-to-talk, phrase cartridges, talkback mic) and a
/// CRT, and an acoustic test chamber filmed by a low-res security camera whose feed is on the CRT.
/// For checking the assets in context, not gameplay. Roles and helpers are in TripoMockupKit.
/// </summary>
public static class TripoPhoneticMockup
{
    const string Scp049Path = "Assets/_Project/Models/Lowpoly/049/SCP-049.fbx";
    static readonly Vector3 ChamberOrigin = new Vector3(0, 0, 40);

    // The phrases the operator can play to SCP-049, one per tape cartridge on the desk.
    static readonly string[] Phrases = { "HELLO?", "HOW OLD\nARE YOU?", "PLEASE\nHELP!", "WHAT IS\nYOUR NAME?", "WHAT DO\nYOU WANT?" };

    [MenuItem("Tools/Tripo/Build Phonetic (049) Mockup Scene")]
    public static void BuildMenu() => Debug.Log(Build());

    public static string Build(string path = null)
    {
        Begin();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.07f, 0.075f, 0.08f);
        RenderSettings.skybox = null;

        var chamber = new GameObject("TestChamber_049").transform;
        chamber.position = ChamberOrigin;
        var feed = BuildChamber(chamber);

        var control = new GameObject("ControlRoom").transform;
        BuildControlRoom(control, feed);

        Physics.SyncTransforms();
        path ??= SceneDir + "/Tripo_PhoneticMockup.unity";
        EditorSceneManager.SaveScene(scene, path);
        return $"Saved {path}" + (log.Count > 0 ? "\n" + string.Join("\n", log) : "");
    }

    // ---------------------------------------------------------------- control room

    static void BuildControlRoom(Transform root, RenderTexture feed)
    {
        var size = new Vector3(4f, 2.6f, 3.5f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_ControlFloor", new Color(0.12f, 0.12f, 0.11f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_AudioWall", new Color(0.2f, 0.21f, 0.24f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        DressRoom(root, size, "CorrugatedWall", "DiamondFloor", 1.3f);
        float backZ = size.z / 2, rightX = size.x / 2, leftX = -size.x / 2;

        var desk = Spawn("Desk", root, Vector3.zero);
        if (desk == null) return;
        var deskSurface = Surface(desk);
        desk.transform.position += new Vector3(0, 0, backZ - 0.25f - BoundsOf(desk).max.z);
        desk.transform.position += new Vector3(-BoundsOf(desk).center.x, 0, 0);
        var db = BoundsOf(desk);

        // Hutch: VU meters, the CRT with the chamber feed, the oscilloscope showing the voice.
        var crt = PlaceMonitor(root, deskSurface, feed);
        BesideMonitor(Spawn("VuMeters", root, Vector3.zero), deskSurface, crt, -1, backZ);
        BesideMonitor(Spawn("Oscilloscope", root, Vector3.zero), deskSurface, crt, 1, backZ);

        // Desktop, on two rows curving round the seat, each part turned to face it:
        //   back row:  frequency dial (pitch) | equalizer (tone, centre) | push-to-talk
        //   front row: the phrase cartridges (centred) | the talkback mic on the right
        // The headphones hang off the desk's side on the cabinet.
        var area = deskSurface.GetComponent<Renderer>().bounds;
        float a = area.min.x, w = area.size.x;
        PlaceDial("FreqDial", root, deskSurface, Mathf.InverseLerp(a, a + w, area.center.x - 0.39f), V(area, BackRow(area, -0.39f)), FacingYaw(area, area.center.x - 0.39f, BackRow(area, -0.39f)));
        DeskInto(Spawn("Equalizer", root, Vector3.zero), deskSurface, 0f, BackRow(area, 0f));
        DeskAt(Spawn("PttBox", root, Vector3.zero), deskSurface, 0.25f, BackRow(area, 0.25f), true);
        DeskAt(Spawn("TalkbackMic", root, Vector3.zero), deskSurface, 0.45f, FrontRow(area, 0.45f) + 0.08f, false, -20f);
        for (int i = 0; i < Phrases.Length; i++)
        {
            // A cartridge lies from (u, v) back up the desk, so v is its near end.
            float x = (i - (Phrases.Length - 1) / 2f) * 0.113f - 0.02f;
            PlaceCartridge(root, deskSurface, U(area, area.center.x + x), V(area, FrontRow(area, x) - 0.058f), Phrases[i]);
        }

        // Side cabinet: the cartridge deck that plays the phrases, and a monitor speaker.
        var cabinet = Spawn("Cabinet", root, Vector3.zero);
        if (cabinet != null)
        {
            cabinet.transform.position = new Vector3(db.max.x + Width(cabinet) / 2 + 0.1f, 0, backZ - Depth(cabinet) / 2 - 0.05f);
            var top = Surface(cabinet);
            DropOnto(Spawn("CartDeck", root, Vector3.zero), top, 0.35f, 0.5f, false, -10f);
            DropOnto(Spawn("MonitorSpeaker", root, Vector3.zero), top, 0.82f, 0.5f, false, -20f);
            DropOnto(Spawn("Headphones", root, Vector3.zero), top, 0.55f, 0.15f, false, 10f);
            CountermeasurePanel(root, cabinet);
        }

        // Back wall: patch bay and a monitor speaker either side of the desk, the clock.
        WallMount(Spawn("PatchBay", root, Vector3.zero), new Vector3(-1.2f, 1.05f, backZ), 0f);
        WallMount(Spawn("SpectrumAnalyzer", root, Vector3.zero), new Vector3(-1.2f, 1.62f, backZ), 0f);
        WallMount(Spawn("WallClock", root, Vector3.zero), new Vector3(1.35f, 2.05f, backZ), 0f);

        // Left wall: equipment rack, filing cabinet with the reel-to-reel on top. Right wall: tape rack.
        WallMount(Spawn("EquipmentRack", root, Vector3.zero), new Vector3(leftX, 0, backZ - 0.45f), -90f);
        var filing = Spawn("FilingCabinet", root, Vector3.zero);
        WallMount(filing, new Vector3(leftX, 0, 0.45f), -90f);
        if (filing != null) DropOnto(Spawn("ReelToReel", root, Vector3.zero), Surface(filing), 0.5f, 0.5f, false, -90f);
        WallMount(Spawn("TapeRack", root, Vector3.zero), new Vector3(rightX, 0, 0.2f), 90f);
        WallMount(Spawn("FreqGenerator", root, Vector3.zero), new Vector3(rightX, 1.15f, -0.6f), 90f);

        Spawn("Chair", root, new Vector3(-0.9f, 0, db.min.z - 0.3f), 30f);

        // Office clutter: bulletin board and coffee machine at the front of the left wall,
        // calendar by the clock, card reader by the door side, cable tray along the right wall.
        WallMount(Spawn("BulletinBoard", root, Vector3.zero), new Vector3(leftX, 1.35f, -0.75f), -90f);
        WallMount(Spawn("CoffeeMachine", root, Vector3.zero), new Vector3(leftX, 0, -1.4f), -90f);
        WallMount(Spawn("Calendar", root, Vector3.zero), new Vector3(1.66f, 1.7f, backZ), 0f);
        WallMount(Spawn("CardReader", root, Vector3.zero), new Vector3(rightX, 1.2f, -1.4f), 90f);
        WallMount(Spawn("CableTray", root, Vector3.zero), new Vector3(rightX, 2.15f, 0.2f), 90f);
        Spawn("TrashBin", root, new Vector3(rightX - 0.35f, 0, -1.05f), -15f);

        var ceilingLight = Spawn("FluorescentLight", root, Vector3.zero);
        if (ceilingLight != null) ceilingLight.transform.position = new Vector3(0, size.y - Height(ceilingLight), -0.2f);
        AddLight(root, "Light_Ceiling", LightType.Point, new Vector3(0, size.y - 0.4f, -0.2f), new Color(1f, 0.9f, 0.72f), 1.4f, 5f);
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

    /// <summary>
    /// Puts a part on the desk tipped back by tilt degrees, its top away from the operator: at 90
    /// its front (-Z) faces straight up, like a mixing panel; less tips the front towards the operator.
    /// </summary>
    static bool LayFlat(GameObject item, MeshCollider surface, float u, float v, float tilt = 90f)
    {
        if (item == null) return false;
        float depth = Depth(item);
        if (!DropOnto(item, surface, u, v, true)) return false;
        var panel = item.transform.rotation;
        item.transform.rotation = panel * Quaternion.Euler(tilt, 0, 0);
        // Rotating about the bottom-centre pivot sinks the back edge by half the depth times sin(tilt).
        item.transform.position += panel * Vector3.up * (depth / 2 * Mathf.Sin(tilt * Mathf.Deg2Rad));
        return true;
    }

    /// <summary>A tape cartridge laid flat on the desk, label up, with the phrase it plays.</summary>
    static void PlaceCartridge(Transform root, MeshCollider surface, float u, float v, string phrase)
    {
        var cart = Spawn("Cartridge", root, Vector3.zero);
        if (cart == null) return;
        float thickness = Depth(cart);
        if (!LayFlat(cart, surface, u, v)) return;
        cart.name = "Cartridge_" + phrase.Replace("\n", " ");
        var panel = cart.transform.rotation * Quaternion.Euler(-90, 0, 0);

        var label = new GameObject("Label").AddComponent<TextMeshPro>();
        label.transform.SetParent(root, true);
        label.transform.SetPositionAndRotation(
            cart.transform.position + panel * Vector3.up * (thickness / 2 + 0.002f),
            panel * Quaternion.Euler(90, 0, 0));
        label.text = phrase;
        label.fontSize = 0.12f;
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.color = new Color(0.08f, 0.07f, 0.06f);
        label.rectTransform.sizeDelta = new Vector2(0.09f, 0.06f);
    }

    // ---------------------------------------------------------------- test chamber

    static RenderTexture BuildChamber(Transform root)
    {
        var size = new Vector3(6f, 3.4f, 6f);
        Room(root, size,
            TripoReviewScenes.GetOrCreateMaterial("Mock_MedicalFloor", new Color(0.32f, 0.33f, 0.31f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_TileWall", new Color(0.62f, 0.63f, 0.58f)),
            TripoReviewScenes.GetOrCreateMaterial("Mock_Ceiling", new Color(0.1f, 0.1f, 0.1f)));
        Vector3 o = root.position;
        float hx = size.x / 2, hz = size.z / 2;

        // White tile walls under the foam, checkerboard linoleum floor. Pipes under the ceiling,
        // a biohazard sign and the first aid cabinet beside the door, a hatch in the floor.
        DressRoom(root, size, "TileWall", "CheckerFloor", 1.0f);
        RunAlong("PipeBundle", root, o + new Vector3(-hx, size.y - 0.3f, hz - 0.3f), o + new Vector3(hx, size.y - 0.3f, hz - 0.3f), 90f);
        WallMount(Spawn("SignBiohazard", root, Vector3.zero), o + new Vector3(-hx, 2.0f, -2.6f), -90f);
        WallMount(Spawn("FirstAid", root, Vector3.zero), o + new Vector3(-hx, 1.2f, -0.6f), -90f);
        LayDown("FloorHatch", root, o + new Vector3(-1.4f, 0, -1.8f));

        // Back wall: observation window between a tall cabinet and the medical station.
        WallMount(Spawn("ObservationWindow", root, Vector3.zero), o + new Vector3(0, 0.2f, hz), 0f);
        WallMount(Spawn("TallCabinet", root, Vector3.zero), o + new Vector3(-1.6f, 0, hz), 0f);
        WallMount(Spawn("MedicalStation", root, Vector3.zero), o + new Vector3(1.7f, 0, hz), 0f);

        // Acoustic foam on both side walls; on the left it stops short of the door.
        FoamWall(root, "FoamPanel", o, -hx, -90f, 0.1f, 2.8f);
        FoamWall(root, "FoamPanelB", o, hx, 90f, -2.2f, 2.8f);

        // Centre: examination table and the restraint chair facing it, a mic on a stand in front
        // of the chair, the cage microphone hanging over the table.
        Spawn("ExamTable", root, o + new Vector3(0, 0, 0.9f));
        Spawn("RestraintChair", root, o + new Vector3(0, 0, -0.1f), 180f);
        Spawn("MicStand", root, o + new Vector3(-0.55f, 0, -0.5f), 150f);
        var cageMic = Spawn("CageMic", root, Vector3.zero);
        if (cageMic != null) cageMic.transform.position = o + new Vector3(0, size.y - Height(cageMic), 0.4f);

        var tray = Spawn("TrayCart", root, o + new Vector3(1.1f, 0, 1.0f), -20f);
        if (tray != null) DropOnto(Spawn("TuningForks", root, Vector3.zero), Surface(tray), 0.5f, 0.5f, false, -20f);
        Spawn("ExamLamp", root, o + new Vector3(-1.1f, 0, 1.2f), 30f);
        Spawn("SoundBaffle", root, o + new Vector3(-2.0f, 0, 0.2f), 70f);
        WallMount(Spawn("SpeakerCabinet", root, Vector3.zero), o + new Vector3(hx - 0.1f, 0, 2.0f), 90f);

        // Sound sources high on the walls: horn speakers, siren above the back wall, bell.
        WallMount(Spawn("HornSpeaker", root, Vector3.zero), o + new Vector3(-hx, 2.6f, 0.9f), -90f);
        WallMount(Spawn("HornSpeaker", root, Vector3.zero), o + new Vector3(hx, 2.6f, 0.2f), 90f);
        WallMount(Spawn("Siren", root, Vector3.zero), o + new Vector3(-0.9f, 2.45f, hz), 0f);
        WallMount(Spawn("Bell", root, Vector3.zero), o + new Vector3(-hx, 2.4f, 2.2f), -90f);

        WallMount(Spawn("DoorAssembly", root, Vector3.zero), o + new Vector3(-hx, 0, -1.6f), -90f);
        var grate = Spawn("FloorGrate", root, o + new Vector3(1.5f, 0, -0.4f));
        if (grate != null) grate.transform.rotation = Quaternion.Euler(90, 0, 0); // front (-Z) faces up

        // SCP-049, standing beside the chair, turned towards the security camera.
        PlaceModel(Scp049Path, "SCP-049", root, o + new Vector3(0.75f, 0, -0.55f), 140f, 1.95f);

        foreach (var z in new[] { -1.4f, 1.2f })
        {
            var tube = Spawn("FluorescentLight", root, Vector3.zero);
            if (tube != null) tube.transform.position = o + new Vector3(0, size.y - Height(tube), z);
        }
        AddLight(root, "Light_Overhead", LightType.Point, o + new Vector3(0, size.y - 0.5f, -0.2f), new Color(0.92f, 0.97f, 1f), 2.2f, 8f);
        AddLight(root, "Light_ExamLamp", LightType.Spot, o + new Vector3(-0.6f, 2.0f, 0.9f), new Color(1f, 0.95f, 0.85f), 5f, 5f, 50f);

        var cctvPos = o + new Vector3(hx - 0.45f, size.y - 0.7f, -hz + 0.35f);
        return SecurityFeed(root, "Chamber049Feed", cctvPos, o + new Vector3(-0.2f, 0.9f, 0.4f));
    }

    /// <summary>A grid of foam panels on a side wall, from 0.4 m to 2.2 m high, between zFrom and zTo.</summary>
    static void FoamWall(Transform root, string role, Vector3 o, float wallX, float yaw, float zFrom, float zTo)
    {
        var probe = Spawn(role, root, Vector3.zero);
        if (probe == null) return;
        float w = Width(probe), h = Height(probe);
        Object.DestroyImmediate(probe);
        int cols = Mathf.Max(1, Mathf.FloorToInt((zTo - zFrom) / w)), rows = Mathf.Max(1, Mathf.FloorToInt(1.8f / h));
        float start = (zFrom + zTo) / 2 - cols * w / 2 + w / 2;
        for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++)
            WallMount(Spawn(role, root, Vector3.zero), o + new Vector3(wallX, 0.4f + r * h, start + c * w), yaw);
    }
}
