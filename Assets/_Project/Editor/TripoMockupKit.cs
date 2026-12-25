using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Shared pieces of the Tripo mockup scenes: which kit part plays which role, its real-world size,
/// and helpers to place parts on surfaces and walls. Tripo parts face -Z and have their pivot at the
/// bottom centre (see TripoKitTools).
/// </summary>
public static class TripoMockupKit
{
    internal const string SceneDir = "Assets/_Project/Scenes/AssetReview";

    // Role -> kit key and part number. Part numbers follow each kit's left-to-right order in Tripo.
    internal static readonly Dictionary<string, (string kit, int part)> Roles = new Dictionary<string, (string kit, int part)>
    {
        ["ButtonHousing"] = ("M08", 1), ["ButtonCap"] = ("A1", 2), ["CagedLamp"] = ("A1", 3), ["Knob"] = ("M09", 1),
        ["LeverBase"] = ("M04", 1), ["LeverHandle"] = ("M05", 1), ["TogglePlate"] = ("M06", 1), ["ToggleStick"] = ("M07", 1),
        ["Gauge"] = ("A3", 1), ["Thermometer"] = ("A3", 2), ["Readout"] = ("A3", 3),
        ["Crt"] = ("M17", 1), ["Cabinet"] = ("B", 3),
        ["MachineA"] = ("C", 1), ["MachineB"] = ("C", 3), ["PipeValve"] = ("C", 4),
        ["Pedestal"] = ("C2", 1), ["TubeUnit"] = ("C2", 2),
        ["DoorAssembly"] = ("D1", 1),
        ["ValveWheel"] = ("D2", 1), ["ValveBody"] = ("D2", 2), ["SliderTrack"] = ("M03", 1), ["SliderKnob"] = ("M01", 1),
        ["CctvCamera"] = ("D3", 1), ["FluorescentLight"] = ("D3", 2), ["Beacon"] = ("D3", 3), ["JunctionBox"] = ("D3", 4),
        ["Dewar"] = ("F1", 1), ["HeatLamp"] = ("F1", 2), ["VacuumPump"] = ("F1", 3), ["Burner"] = ("F1", 4),
        ["KnifeBase"] = ("F3", 1), ["KnifeBlade"] = ("F3", 2), ["ButtonStrip"] = ("M10", 1), ["NixieDisplay"] = ("F3", 4),
        ["Chair"] = ("F4", 1), ["Phone"] = ("F4", 2), ["FilingCabinet"] = ("F4", 3), ["Clipboard"] = ("F4", 4),
        ["Printer"] = ("F5", 1), ["WallClock"] = ("F5", 3),
        ["WallPanel"] = ("F6", 1), ["FloorGrate"] = ("F6", 2), ["VentDuct"] = ("F6", 3), ["BarrierPost"] = ("F6", 4),
        ["Mug"] = ("F10", 1), ["Ashtray"] = ("F10", 2), ["DeskLamp"] = ("F10", 3), ["Folders"] = ("F10", 4),
        // SCP-049 phonetic experiment
        ["ReelToReel"] = ("E1", 1), ["MicStand"] = ("E1", 2), ["SpeakerCabinet"] = ("E1", 3), ["Oscilloscope"] = ("E1", 4),
        ["Headphones"] = ("F7", 1), ["FreqGenerator"] = ("F7", 2), ["DeskMic"] = ("F7", 3), ["TapeRack"] = ("F7", 4),
        ["VuMeters"] = ("G1", 1), ["FreqDial"] = ("M02", 1), ["PatchBay"] = ("G1", 3),
        ["CartDeck"] = ("G2", 1), ["Cartridge"] = ("G2", 2), ["PttBox"] = ("M13", 1), ["TalkbackMic"] = ("G2", 4),
        ["CageMic"] = ("G3", 1), ["HornSpeaker"] = ("G3", 2), ["FoamPanel"] = ("G3", 3), ["FoamPanelB"] = ("G3", 4), ["SoundBaffle"] = ("G3", 5),
        ["ExamTable"] = ("M22", 1), ["RestraintChair"] = ("M23", 1), ["TrayCart"] = ("G4", 3), ["ExamLamp"] = ("M24", 1),
        ["SpectrumAnalyzer"] = ("G5", 1), ["Equalizer"] = ("M12", 1), ["MonitorSpeaker"] = ("G5", 3), ["EquipmentRack"] = ("G5", 4),
        ["Siren"] = ("G6", 1), ["TuningForks"] = ("G6", 2), ["Bell"] = ("G6", 3),
        ["TilePanel"] = ("G7", 1), ["ObservationWindow"] = ("G7", 2), ["TallCabinet"] = ("G7", 3), ["MedicalStation"] = ("G7", 4),
        // SCP-650 radiological experiment
        ["LeadCanister"] = ("M19", 1), ["LeadShield"] = ("E2", 3),
        ["LeadCabinet"] = ("F8", 1), ["UvTube"] = ("F8", 2), ["RadSignPost"] = ("F8", 3), ["Tongs"] = ("F8", 4),
        ["GeigerMeter"] = ("H1", 1), ["ScintCounter"] = ("M18", 1), ["ChartRecorder"] = ("H1", 3), ["DosimeterCharger"] = ("H1", 4),
        ["WavelengthPanel"] = ("M16", 1), ["KeySwitch"] = ("M14", 1), ["Joystick"] = ("H2", 3), ["GuardedSwitch"] = ("M15", 1),
        ["LeadPig"] = ("H3", 1), ["RadiumJar"] = ("H3", 2), ["OreAndPlutonium"] = ("H3", 3),
        ["Irradiator"] = ("H4", 1), ["IrPanel"] = ("H4", 2), ["UvFlood"] = ("H4", 3), ["Laser"] = ("H4", 4),
        ["Manipulator"] = ("H5", 1), ["SourceDrum"] = ("H5", 2), ["SourceRails"] = ("H5", 3), ["LeadBricks"] = ("H5", 4), ["LeadWindow"] = ("H5", 5),
        ["RadBeacon"] = ("M20", 1), ["DeconShower"] = ("H6", 2), ["BadgeBoard"] = ("M21", 1), ["WasteDrum"] = ("H6", 4),
        ["Statue650"] = ("H7", 1), ["Statue650Side"] = ("H7", 2),
        ["OpticsBench"] = ("H8", 1),
        // Facility architecture: wall panels, wall runs, structure, wall sections
        ["SteelWall"] = ("I1", 1), ["PaintedWall"] = ("I1", 2), ["TileWall"] = ("I1", 3), ["CorrugatedWall"] = ("I1", 4),
        ["CableTray"] = ("I2", 1), ["PipeRun"] = ("I2", 2), ["Conduit"] = ("I2", 3), ["VentGrille"] = ("I2", 4),
        ["Pillar"] = ("I3", 1), ["IBeam"] = ("I3", 2), ["HazardFrame"] = ("I3", 3), ["DoorLeaf"] = ("I3", 4),
        ["WindowWall"] = ("I4", 1), ["PortholeWall"] = ("I4", 2), ["FanWall"] = ("I4", 3),
        // Floor tiles, floor details (modelled upright: lay them with LayDown), ceiling
        ["DiamondFloor"] = ("J1", 1), ["ConcreteFloor"] = ("J1", 2), ["CheckerFloor"] = ("J1", 3), ["GratingFloor"] = ("J1", 4),
        ["HazardStrip"] = ("J2", 1), ["FloorHatch"] = ("J2", 2), ["CableRamp"] = ("J2", 3), ["DrainCover"] = ("J2", 4),
        ["CeilingLight"] = ("J3", 1), ["CageBox"] = ("J3", 2), ["AirDuct"] = ("J3", 3), ["PipeBundle"] = ("J3", 4), ["PendantLamp"] = ("J3", 5),
        // Decoration
        ["Extinguisher"] = ("K1", 1), ["FirstAid"] = ("K1", 2), ["FireAlarm"] = ("K1", 3), ["EyeWash"] = ("K1", 4),
        ["SignRadiation"] = ("K2", 1), ["SignBiohazard"] = ("K2", 2), ["SignExit"] = ("K2", 3), ["SignNoEntry"] = ("K2", 4),
        ["WaterCooler"] = ("K3", 1), ["CoffeeMachine"] = ("K3", 2), ["TrashBin"] = ("K3", 3), ["BulletinBoard"] = ("K3", 4),
        ["Crates"] = ("K4", 1), ["Shelving"] = ("K4", 2), ["ArchiveBoxes"] = ("K4", 3), ["MopBucket"] = ("K4", 4),
        ["WallPhone"] = ("K5", 1), ["CardReader"] = ("K5", 2), ["FuseBox"] = ("K5", 3), ["RedBeacon"] = ("K5", 4),
        ["DeadPlant"] = ("K6", 1), ["FloorPlan"] = ("K6", 2), ["Calendar"] = ("K6", 3), ["Chalkboard"] = ("K6", 4),
        // SCP-106 chemical experiment
        ["GasCylinder"] = ("E3", 1), ["ChemDrum"] = ("E3", 2), ["GasManifold"] = ("E3", 3),
        ["GasMask"] = ("F9", 1), ["BottleRack"] = ("F9", 2), ["TubeRack"] = ("F9", 3), ["FumeHood"] = ("F9", 4),
        ["NeedleValve"] = ("L1", 1), ["Rotameter"] = ("L1", 2), ["GasRegulator"] = ("L1", 3), ["PurgeBox"] = ("L1", 4),
        ["Carboy"] = ("L2", 1), ["Jerrycan"] = ("L2", 2), ["PressureVessel"] = ("L2", 3), ["AcidBottle"] = ("L2", 4),
        ["GasInlet"] = ("L3", 1), ["NozzleRing"] = ("L3", 2), ["FogMachine"] = ("L3", 3), ["ExtractionHood"] = ("L3", 4),
        ["GasHatch"] = ("L4", 1), ["GasDetector"] = ("L4", 2), ["LouverVent"] = ("L4", 3), ["DrainSump"] = ("L4", 4),
        ["PhMeter"] = ("L5", 1), ["Chromatograph"] = ("L5", 2), ["RotaryDial"] = ("M02", 1), ["MixSelector"] = ("M11", 1),
        ["Workbench"] = ("L6", 1), ["FlammableCabinet"] = ("L6", 2), ["RingStand"] = ("L6", 3),
        ["HazmatSuit"] = ("L7", 1), ["Gloves"] = ("L7", 2), ["Sprayer"] = ("L7", 3), ["MaskRack"] = ("L7", 4),
        ["OozePanel"] = ("L8", 1), ["OozeTile"] = ("L8", 2), ["OozeBarrel"] = ("L8", 3), ["DripPipe"] = ("L8", 4),
        ["Scp106"] = ("L9", 1),
    };

    // Real-world size per role: which dimension (w = X, h = Y, d = Z) and how many metres.
    // Tripo normalises each kit to 1 m, so sizes inside a kit are not to scale.
    internal static readonly Dictionary<string, (char axis, float metres)> Sizes = new Dictionary<string, (char axis, float metres)>
    {
        ["Crt"] = ('w', 0.55f), ["Cabinet"] = ('h', 0.95f),
        ["ButtonHousing"] = ('w', 0.11f), ["ButtonCap"] = ('w', 0.085f), ["CagedLamp"] = ('w', 0.14f), ["Knob"] = ('w', 0.08f),
        ["LeverBase"] = ('w', 0.20f), ["LeverHandle"] = ('h', 0.26f), ["TogglePlate"] = ('w', 0.085f), ["ToggleStick"] = ('h', 0.09f),
        ["Gauge"] = ('w', 0.26f), ["Thermometer"] = ('h', 0.75f), ["Readout"] = ('w', 0.24f),
        ["SliderTrack"] = ('d', 0.30f), ["SliderKnob"] = ('w', 0.055f), ["ValveWheel"] = ('w', 0.45f), ["ValveBody"] = ('w', 0.28f),
        ["KnifeBase"] = ('h', 0.45f), ["KnifeBlade"] = ('h', 0.40f), ["ButtonStrip"] = ('w', 0.34f), ["NixieDisplay"] = ('w', 0.30f),
        ["Chair"] = ('h', 1.0f), ["Phone"] = ('w', 0.24f), ["FilingCabinet"] = ('h', 1.32f), ["Clipboard"] = ('h', 0.32f),
        ["Printer"] = ('w', 0.5f), ["WallClock"] = ('w', 0.32f),
        ["Mug"] = ('h', 0.10f), ["Ashtray"] = ('w', 0.15f), ["DeskLamp"] = ('h', 0.45f), ["Folders"] = ('w', 0.32f),
        ["FluorescentLight"] = ('w', 1.2f), ["CctvCamera"] = ('w', 0.45f), ["Beacon"] = ('h', 0.25f), ["JunctionBox"] = ('h', 0.5f),
        ["Pedestal"] = ('w', 1.9f), ["TubeUnit"] = ('h', 2.4f),
        ["MachineA"] = ('h', 1.9f), ["MachineB"] = ('h', 1.7f), ["PipeValve"] = ('h', 1.4f), ["DoorAssembly"] = ('h', 2.4f),
        ["Dewar"] = ('h', 1.6f), ["HeatLamp"] = ('h', 1.7f), ["VacuumPump"] = ('h', 1.0f), ["Burner"] = ('h', 1.3f),
        ["WallPanel"] = ('w', 1.2f), ["FloorGrate"] = ('w', 1.0f), ["VentDuct"] = ('w', 1.2f), ["BarrierPost"] = ('h', 1.0f),
        // SCP-049 phonetic experiment
        ["ReelToReel"] = ('w', 0.45f), ["MicStand"] = ('h', 1.6f), ["SpeakerCabinet"] = ('h', 1.0f), ["Oscilloscope"] = ('w', 0.34f),
        ["Headphones"] = ('w', 0.2f), ["FreqGenerator"] = ('w', 0.38f), ["DeskMic"] = ('h', 0.3f), ["TapeRack"] = ('h', 0.9f),
        ["VuMeters"] = ('w', 0.26f), ["FreqDial"] = ('w', 0.26f), ["PatchBay"] = ('w', 0.3f),
        ["CartDeck"] = ('h', 0.42f), ["Cartridge"] = ('w', 0.1f), ["PttBox"] = ('h', 0.2f), ["TalkbackMic"] = ('h', 0.38f),
        ["CageMic"] = ('h', 0.9f), ["HornSpeaker"] = ('w', 0.45f), ["FoamPanel"] = ('w', 0.6f), ["FoamPanelB"] = ('w', 0.6f), ["SoundBaffle"] = ('h', 1.8f),
        ["ExamTable"] = ('h', 0.9f), ["RestraintChair"] = ('h', 1.05f), ["TrayCart"] = ('h', 0.95f), ["ExamLamp"] = ('h', 1.9f),
        ["SpectrumAnalyzer"] = ('w', 0.36f), ["Equalizer"] = ('w', 0.21f), ["MonitorSpeaker"] = ('h', 0.42f), ["EquipmentRack"] = ('h', 1.9f),
        ["Siren"] = ('w', 0.55f), ["TuningForks"] = ('w', 0.42f), ["Bell"] = ('h', 0.5f),
        ["TilePanel"] = ('h', 2.0f), ["ObservationWindow"] = ('h', 2.0f), ["TallCabinet"] = ('h', 1.9f), ["MedicalStation"] = ('h', 2.0f),
        // SCP-650 radiological experiment
        ["LeadCanister"] = ('h', 0.5f), ["LeadShield"] = ('h', 1.1f),
        ["LeadCabinet"] = ('h', 1.5f), ["UvTube"] = ('h', 1.2f), ["RadSignPost"] = ('h', 1.6f), ["Tongs"] = ('h', 0.6f),
        ["GeigerMeter"] = ('w', 0.26f), ["ScintCounter"] = ('w', 0.22f), ["ChartRecorder"] = ('w', 0.3f), ["DosimeterCharger"] = ('w', 0.16f),
        ["WavelengthPanel"] = ('w', 0.26f), ["KeySwitch"] = ('w', 0.1f), ["Joystick"] = ('h', 0.2f), ["GuardedSwitch"] = ('w', 0.12f),
        ["LeadPig"] = ('h', 0.2f), ["RadiumJar"] = ('h', 0.14f), ["OreAndPlutonium"] = ('w', 0.42f),
        ["Irradiator"] = ('h', 1.9f), ["IrPanel"] = ('h', 1.6f), ["UvFlood"] = ('h', 1.7f), ["Laser"] = ('h', 1.4f),
        // The source cart is two parts (drum, rails) sharing one scale: rails 0.34 deep in the kit -> 1.2 m.
        ["Manipulator"] = ('h', 1.3f), ["SourceDrum"] = ('h', 0.56f), ["SourceRails"] = ('d', 1.2f), ["LeadBricks"] = ('w', 1.3f), ["LeadWindow"] = ('h', 1.6f),
        ["RadBeacon"] = ('h', 0.35f), ["DeconShower"] = ('h', 2.3f), ["BadgeBoard"] = ('w', 0.55f), ["WasteDrum"] = ('h', 0.88f),
        ["Statue650"] = ('h', 2.1f), ["Statue650Side"] = ('h', 2.1f),
        ["OpticsBench"] = ('w', 1.1f),
        // Facility architecture (wall panels and floor tiles are sized by PanelWall and TileFloor)
        ["CableTray"] = ('w', 1.2f), ["PipeRun"] = ('w', 2.4f), ["Conduit"] = ('w', 2.0f), ["VentGrille"] = ('w', 0.6f),
        ["Pillar"] = ('h', 2.6f), ["IBeam"] = ('h', 3.6f), ["HazardFrame"] = ('h', 2.3f), ["DoorLeaf"] = ('h', 2.2f),
        ["HazardStrip"] = ('h', 1.6f), ["FloorHatch"] = ('w', 0.8f), ["CableRamp"] = ('h', 1.6f), ["DrainCover"] = ('w', 0.5f),
        // Ducts and pipe bundles are modelled standing; RunAlong stretches them to length.
        ["CeilingLight"] = ('w', 1.2f), ["CageBox"] = ('w', 0.5f), ["AirDuct"] = ('w', 0.45f), ["PipeBundle"] = ('w', 0.3f), ["PendantLamp"] = ('h', 0.9f),
        ["Extinguisher"] = ('h', 0.6f), ["FirstAid"] = ('w', 0.4f), ["FireAlarm"] = ('w', 0.18f), ["EyeWash"] = ('h', 0.5f),
        ["SignRadiation"] = ('w', 0.4f), ["SignBiohazard"] = ('w', 0.4f), ["SignExit"] = ('w', 0.35f), ["SignNoEntry"] = ('w', 0.4f),
        ["WaterCooler"] = ('h', 1.25f), ["CoffeeMachine"] = ('h', 1.0f), ["TrashBin"] = ('h', 0.5f), ["BulletinBoard"] = ('w', 0.9f),
        ["Crates"] = ('h', 1.8f), ["Shelving"] = ('h', 1.9f), ["ArchiveBoxes"] = ('h', 0.9f), ["MopBucket"] = ('h', 1.2f),
        ["WallPhone"] = ('h', 0.5f), ["CardReader"] = ('h', 0.18f), ["FuseBox"] = ('h', 0.45f), ["RedBeacon"] = ('h', 0.25f),
        ["DeadPlant"] = ('h', 0.9f), ["FloorPlan"] = ('w', 0.7f), ["Calendar"] = ('h', 0.45f), ["Chalkboard"] = ('w', 1.1f),
        // SCP-106 chemical experiment
        ["GasCylinder"] = ('h', 1.4f), ["ChemDrum"] = ('h', 0.9f), ["GasManifold"] = ('h', 1.5f),
        ["GasMask"] = ('w', 0.25f), ["BottleRack"] = ('w', 0.45f), ["TubeRack"] = ('w', 0.4f), ["FumeHood"] = ('w', 0.6f),
        ["NeedleValve"] = ('h', 0.35f), ["Rotameter"] = ('h', 0.45f), ["GasRegulator"] = ('w', 0.25f), ["PurgeBox"] = ('h', 0.22f),
        ["Carboy"] = ('h', 0.6f), ["Jerrycan"] = ('h', 0.45f), ["PressureVessel"] = ('h', 1.3f), ["AcidBottle"] = ('h', 0.3f),
        ["GasInlet"] = ('w', 0.6f), ["NozzleRing"] = ('w', 1.4f), ["FogMachine"] = ('w', 0.55f), ["ExtractionHood"] = ('w', 1.1f),
        // The drain sump is modelled standing: its height becomes its length once laid down.
        ["GasHatch"] = ('h', 1.6f), ["GasDetector"] = ('h', 0.35f), ["LouverVent"] = ('w', 0.7f), ["DrainSump"] = ('h', 0.7f),
        ["PhMeter"] = ('w', 0.3f), ["Chromatograph"] = ('w', 0.55f), ["RotaryDial"] = ('w', 0.22f), ["MixSelector"] = ('w', 0.34f),
        ["Workbench"] = ('w', 1.3f), ["FlammableCabinet"] = ('h', 1.75f), ["RingStand"] = ('h', 0.9f),
        ["HazmatSuit"] = ('h', 1.75f), ["Gloves"] = ('h', 0.3f), ["Sprayer"] = ('h', 0.6f), ["MaskRack"] = ('h', 0.9f),
        ["OozePanel"] = ('h', 1.3f), ["OozeTile"] = ('h', 1.0f), ["OozeBarrel"] = ('h', 0.9f), ["DripPipe"] = ('h', 1.8f),
        ["Scp106"] = ('h', 1.85f),
    };

    // Parts Tripo painted a bright lime, toned down to stand with the rest of the desk.
    static readonly Dictionary<string, Color> Toned = new Dictionary<string, Color>
    {
        ["Equalizer"] = new Color(0.4f, 0.4f, 0.42f), ["RotaryDial"] = new Color(0.45f, 0.45f, 0.45f), ["FreqDial"] = new Color(0.5f, 0.5f, 0.5f),
    };

    internal static Dictionary<string, List<GameObject>> kits;
    internal static List<string> log;

    /// <summary>Loads the split kits and clears the log; call at the start of a build.</summary>
    internal static void Begin()
    {
        ControlKit.Ensure();
        PropKit.Ensure();
        kits = TripoReviewScenes.LoadKits();
        log = new List<string>();
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>A part by its role: ours or a store pack's from the ControlKit, at its real size; otherwise the Tripo part.</summary>
    internal static GameObject Spawn(string role, Transform parent, Vector3 position, float yaw = 0f)
    {
        var made = ControlKit.Prefab(role);
        if (made != null)
        {
            var part = (GameObject)PrefabUtility.InstantiatePrefab(made, parent);
            part.name = role;
            part.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            return part;
        }
        if (ControlKit.Fallback.TryGetValue(role, out var other) || PropKit.Stands(role, out other))
        {
            if (other == null) return null;
            var part = Spawn(other, parent, position, yaw);
            if (part != null) part.name = role;
            return part;
        }
        var r = Roles[role];
        var kit = kits.FirstOrDefault(k => k.Key.Split('_').ElementAtOrDefault(1) == r.kit);
        if (kit.Value == null || r.part > kit.Value.Count)
        {
            log.Add($"Missing {role} (kit {r.kit} part {r.part})");
            return null;
        }
        var prefab = kit.Value[r.part - 1];
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = role;
        float scale = TripoReviewScenes.KitScale(kit.Key, kit.Value);
        if (Sizes.TryGetValue(role, out var s))
        {
            var raw = TripoReviewScenes.PartBounds(prefab).size;
            float dim = s.axis == 'w' ? raw.x : s.axis == 'h' ? raw.y : raw.z;
            if (dim > 0) scale = s.metres / dim;
        }
        go.transform.localScale = Vector3.one * scale;
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        if (Toned.TryGetValue(role, out var tone)) Tint(go, "Mock_" + role, tone);
        return go;
    }

    internal static Vector3 MeshSize(GameObject go) =>
        Vector3.Scale(go.GetComponent<MeshFilter>().sharedMesh.bounds.size, go.transform.lossyScale);
    internal static float Width(GameObject go) => MeshSize(go).x;
    internal static float Height(GameObject go) => MeshSize(go).y;
    internal static float Depth(GameObject go) => MeshSize(go).z;
    internal static Bounds BoundsOf(GameObject go) => go.GetComponent<Renderer>().bounds;

    internal static Bounds RendererBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    /// <summary>
    /// Places a model that isn't a Tripo part (an SCP, a Class-D), scaled so its height, or its
    /// longest side for something on all fours, is the given size, standing on the floor at pos.
    /// </summary>
    internal static GameObject PlaceModel(string path, string name, Transform parent, Vector3 pos, float yaw, float metres, bool byLongestSide = false)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
        {
            log.Add($"{name} model not found at {path}");
            return null;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.name = name;
        // Some of these FBX carry Blender lights hundreds of times too bright; they wash out the room.
        foreach (var light in go.GetComponentsInChildren<Light>()) light.enabled = false;
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        go.transform.position = pos;
        var b = RendererBounds(go);
        float size = byLongestSide ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        if (size > 0) go.transform.localScale *= metres / size;
        b = RendererBounds(go);
        go.transform.position += Vector3.up * (pos.y - b.min.y);
        return go;
    }

    /// <summary>The yaw that turns a model facing +Z from one point towards another.</summary>
    internal static float Heading(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

    /// <summary>The security cameras' resolution: low enough to be an old camera's, high enough to read the subject by.</summary>
    internal const int FeedWidth = 480, FeedHeight = 360;

    /// <summary>The texture a security camera draws into, in hard pixels.</summary>
    internal static RenderTexture FeedTexture(string feedName)
    {
        var path = SceneDir + "/" + feedName + ".renderTexture";
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt == null)
        {
            rt = new RenderTexture(FeedWidth, FeedHeight, 16) { filterMode = FilterMode.Point, name = feedName };
            AssetDatabase.CreateAsset(rt, path);
        }
        else if (rt.width != FeedWidth || rt.height != FeedHeight)
        {
            rt.Release();
            rt.width = FeedWidth;
            rt.height = FeedHeight;
            EditorUtility.SetDirty(rt);
        }
        return rt;
    }

    /// <summary>
    /// A low-res security camera feed: a CCTV camera model at cctvPos aimed at lookTarget, and a
    /// camera next to it rendering into a FeedTexture for a CRT to show.
    /// </summary>
    internal static RenderTexture SecurityFeed(Transform root, string feedName, Vector3 cctvPos, Vector3 lookTarget, float fov = 78f)
    {
        var flat = Vector3.ProjectOnPlane(lookTarget - cctvPos, Vector3.up);
        var cctv = Spawn("CctvCamera", root, cctvPos);
        if (cctv != null) cctv.transform.rotation = Quaternion.LookRotation(-flat);

        var rt = FeedTexture(feedName);
        var cam = new GameObject(feedName.Replace("Feed", "Cam")).AddComponent<Camera>();
        cam.transform.SetParent(root, false);
        cam.transform.position = cctvPos + Vector3.down * 0.05f + flat.normalized * 0.45f;
        cam.transform.LookAt(lookTarget);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.05f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.targetTexture = rt;
        return rt;
    }

    /// <summary>Swaps the part's box collider for a mesh collider, so others can be dropped onto it.</summary>
    internal static MeshCollider Surface(GameObject go)
    {
        if (go == null) return null;
        var box = go.GetComponent<BoxCollider>();
        if (box != null) Object.DestroyImmediate(box);
        var mc = go.GetComponent<MeshCollider>();
        if (mc == null) mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        Physics.SyncTransforms();
        return mc;
    }

    /// <summary>The line on the floor the desk's rows and the operator's seat are measured from, 0.29 m in front of the desk's edge.</summary>
    internal static float DeskLine(Bounds desk) => desk.max.z - 1.485f;

    /// <summary>The operator's eye over the floor: centred on the desk, 0.7 m in front of its edge (see OperatorCamera).</summary>
    internal static Vector3 SeatEye(Bounds desk) => new Vector3(desk.center.x, 0f, DeskLine(desk) - 0.42f);

    /// <summary>The yaw that turns a part standing at world (x, z) square on to the operator's seat.</summary>
    internal static float FacingYaw(Bounds desk, float x, float z)
    {
        var eye = SeatEye(desk);
        return Mathf.Atan2(x - eye.x, z - eye.z) * Mathf.Rad2Deg;
    }

    // The desk's two rows of controls, curving round the seat: x is metres from the desk's centre,
    // the result is the world z of the row there. The sloping deck runs from z 0.38 at the forearm
    // rest to the hutch at 0.88, and its middle plate from -0.6 to 0.6 m across.
    internal static float FrontRow(Bounds desk, float x) => DeskLine(desk) + 0.46f - 0.15f * x * x;
    internal static float BackRow(Bounds desk, float x) => DeskLine(desk) + 0.76f - 0.25f * x * x;

    /// <summary>Drops item on the desk x metres from its centre at world z, turned to face the seat.</summary>
    internal static GameObject DeskAt(GameObject item, MeshCollider desk, float x, float z, bool align, float extraYaw = 0f)
    {
        var area = desk.GetComponent<Renderer>().bounds;
        x += area.center.x;
        return DropOnto(item, desk, U(area, x), V(area, z), align, FacingYaw(area, x, z) + extraYaw) ? item : null;
    }

    /// <summary>Sets a panel into the desk x metres from its centre at world z, turned to face the seat.</summary>
    internal static GameObject DeskInto(GameObject item, MeshCollider desk, float x, float z, float extraYaw = 0f)
    {
        var area = desk.GetComponent<Renderer>().bounds;
        x += area.center.x;
        return LayInto(item, desk, U(area, x), V(area, z), 0f, FacingYaw(area, x, z) + extraYaw) ? item : null;
    }

    /// <summary>A world x or z as the u or v of a surface's bounds, for DropOnto and its kin.</summary>
    internal static float U(Bounds surface, float x) => Mathf.InverseLerp(surface.min.x, surface.max.x, x);
    internal static float V(Bounds surface, float z) => Mathf.InverseLerp(surface.min.z, surface.max.z, z);

    /// <summary>
    /// Drops item straight down onto surface at (u, v) of the surface's bounds: u runs left to
    /// right, v from the front (-Z, operator side) to the back. Optionally tilts it to the slope.
    /// </summary>
    internal static bool DropOnto(GameObject item, MeshCollider surface, float u, float v, bool alignToNormal, float yaw = 0f)
    {
        if (item == null || surface == null) return false;
        Physics.SyncTransforms();
        var b = surface.GetComponent<Renderer>().bounds;
        var origin = new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), b.max.y + 1f, Mathf.Lerp(b.min.z, b.max.z, v));
        if (!surface.Raycast(new Ray(origin, Vector3.down), out var hit, 10f))
        {
            log.Add($"{item.name}: nothing under u{u:0.00} v{v:0.00} of {surface.name}, left out");
            Object.DestroyImmediate(item);
            return false;
        }
        var rot = Quaternion.Euler(0, yaw, 0);
        if (alignToNormal) rot = Quaternion.FromToRotation(Vector3.up, SlopeNormal(surface, origin, hit.normal)) * rot;
        item.transform.SetPositionAndRotation(hit.point, rot);
        return true;
    }

    /// <summary>
    /// The slope of a surface around a point, from four hits 4 cm apart. Tripo meshes are dented,
    /// so a single triangle's normal can lean 45 degrees on a flat desk.
    /// </summary>
    static Vector3 SlopeNormal(MeshCollider surface, Vector3 origin, Vector3 fallback, float r = 0.04f)
    {
        var offsets = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
        var pts = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            if (!surface.Raycast(new Ray(origin + offsets[i] * r, Vector3.down), out var h, 10f)) return fallback;
            pts[i] = h.point;
        }
        var n = Vector3.Cross(pts[3] - pts[2], pts[1] - pts[0]).normalized;
        return n.y > 0.2f ? n : fallback;
    }

    /// <summary>Puts top on bottom, at the given fraction of bottom's height, sharing its tilt.</summary>
    internal static void StackOn(GameObject top, GameObject bottom, float heightFraction)
    {
        if (top == null || bottom == null) return;
        top.transform.SetPositionAndRotation(
            bottom.transform.position + bottom.transform.up * Height(bottom) * heightFraction,
            bottom.transform.rotation);
    }

    /// <summary>
    /// Sets a front-facing panel part (a plate, a strip of buttons, a fader panel) into a sloped
    /// surface like a control mounted in the desk: its front (-Z) faces up out of the surface and
    /// its top (+Y) points up the slope. It stands <paramref name="proud"/> metres above the
    /// surface and the rest sinks into it; 0 keeps the whole part above the surface.
    /// </summary>
    internal static bool LayInto(GameObject item, MeshCollider surface, float u, float v, float proud = 0f, float yaw = 0f)
    {
        if (!DropOnto(item, surface, u, v, true, yaw)) return false;
        var panel = item.transform.rotation;
        var hit = item.transform.position;
        item.transform.rotation = panel * Quaternion.Euler(90, 0, 0);
        var mb = item.GetComponent<MeshFilter>().sharedMesh.bounds;
        var frontCentre = item.transform.TransformPoint(new Vector3(mb.center.x, mb.center.y, mb.min.z)) - item.transform.position;
        float depth = Depth(item);
        float lift = proud > 0 ? Mathf.Min(proud, depth) : depth;
        item.transform.position = hit - frontCentre + panel * Vector3.up * lift;
        return true;
    }

    /// <summary>
    /// Stands a part on the front face of a part set with <see cref="LayInto"/>, at fractions
    /// (fx across, fy up the slope) of that face, upright on the panel. sink pushes it into the face.
    /// </summary>
    internal static void OnFace(GameObject top, GameObject plate, float fx, float fy, float sink = 0f)
    {
        if (top == null || plate == null) return;
        var mb = plate.GetComponent<MeshFilter>().sharedMesh.bounds;
        var point = plate.transform.TransformPoint(new Vector3(
            Mathf.Lerp(mb.min.x, mb.max.x, fx), Mathf.Lerp(mb.min.y, mb.max.y, fy), mb.min.z));
        var rot = plate.transform.rotation * Quaternion.Euler(-90, 0, 0);
        top.transform.SetPositionAndRotation(point - rot * Vector3.up * sink, rot);
    }

    /// <summary>
    /// A block of lit keys in its frame on the desk, x metres from its centre at world z. The frame is
    /// named block and its keys block_0, block_1... from the far left, for ExperimentSceneBuilder.Keys.
    /// </summary>
    internal static void PlaceKeys(string block, Transform root, MeshCollider desk, int cols, int rows, float x, float z, params (string legend, Color colour)[] keys)
    {
        var frame = DeskAt(Spawn($"KeyFrame{cols}x{rows}", root, Vector3.zero), desk, x, z, true);
        if (frame == null) return;
        frame.name = block;
        for (int i = 0; i < keys.Length; i++)
        {
            var key = Spawn("Key", root, Vector3.zero);
            key.name = $"{block}_{i}";
            key.transform.SetPositionAndRotation(frame.transform.TransformPoint(ControlKit.KeyAt(cols, rows, i)), frame.transform.rotation);
            var used = key.GetComponent<Renderer>().sharedMaterials;
            used[used.Length - 1] = ControlKit.KeyPlastic(keys[i].colour);
            key.GetComponent<Renderer>().sharedMaterials = used;
            // Clear plastic through a dark cap, which the light comes through (GlowKit.Key).
            var ink = keys[i].colour.grayscale > 0.3f ? ControlKit.Ink : ControlKit.Chalk * 1.35f;
            var legend = ControlKit.Letters(key.transform, keys[i].legend, new Vector3(0f, ControlKit.KeyTop + 0.0004f, 0f), Quaternion.identity, 0.0145f, ink, 0.06f);
            // As wide as the flat of the key at most.
            legend.fontSize *= Mathf.Min(1f, 0.0345f / legend.GetPreferredValues(keys[i].legend).x);
        }
    }

    /// <summary>The protocol's file, on a clipboard that lies on the desk's left wing in every room, a little askew. Keep the wing clear for it.</summary>
    internal static void PlaceFile(Transform root, MeshCollider desk)
    {
        const float x = -0.672f;
        var area = desk.GetComponent<Renderer>().bounds;
        float z = DeskLine(area) + 0.585f;
        var board = DeskAt(Spawn("PaperBoard", root, Vector3.zero), desk, x, z, true, -0.72f * FacingYaw(area, area.center.x + x, z));
        if (board == null) return;
        board.name = "ProtocolBoard";
        board.transform.localScale = Vector3.one * 0.86f;
    }

    /// <summary>
    /// The button that ends the run, bolted square on the desk's right wing: in the same place in every room,
    /// in reach and yet away from the controls of the protocol. Keep the wing round it clear.
    /// </summary>
    internal static void PlaceStop(Transform root, MeshCollider desk)
    {
        const float x = 0.643f;
        var area = desk.GetComponent<Renderer>().bounds;
        float z = DeskLine(area) + 0.445f;
        var box = DeskAt(Spawn("StopBox", root, Vector3.zero), desk, x, z, true, -FacingYaw(area, area.center.x + x, z));
        if (box == null) return;
        Spawn("StopCap", root, Vector3.zero).transform.SetPositionAndRotation(box.transform.TransformPoint(new Vector3(0f, ControlKit.StopTop, ControlKit.StopAhead)), box.transform.rotation);
    }

    /// <summary>A strip of embossed tape on the desk naming the control beside it, x metres from its centre at world z.</summary>
    internal static void Tag(string text, Transform root, MeshCollider desk, float x, float z, float extraYaw = 0f)
    {
        // "Label": what PanelControl removes along with a control that is not fitted.
        var tag = Spawn("Label", root, Vector3.zero);
        var letters = ControlKit.Letters(tag.transform, text, Vector3.up * 0.0012f, Quaternion.identity, 0.0125f, ControlKit.Chalk, 0.2f);
        var tape = tag.transform.Find("Tape");
        tape.localScale = new Vector3((letters.GetPreferredValues(text).x + 0.014f) / 0.06f, 1f, 1f);
        // The deck's bolted plates lie over the surface that controls are set down on.
        if (DeskAt(tag, desk, x, z, true, extraYaw) != null) tag.transform.position += tag.transform.up * 0.0016f;
    }

    /// <summary>A dial plate set into the desk with a pointer knob in its middle. Returns the plate.</summary>
    internal static GameObject PlaceDial(string role, Transform root, MeshCollider surface, float u, float v, float yaw = 0f)
    {
        var plate = Spawn(role, root, Vector3.zero);
        if (!LayInto(plate, surface, u, v, 0f, yaw)) return null;
        OnFace(Spawn("Knob", root, Vector3.zero), plate, 0.5f, 0.5f);
        return plate;
    }

    /// <summary>
    /// Places a part against a wall. wallPoint is on the wall's inner face (its y is the part's
    /// bottom); yaw turns the part's front (-Z) to face into the room: 0 back wall, 90 right, -90 left.
    /// </summary>
    internal static void WallMount(GameObject go, Vector3 wallPoint, float yaw)
    {
        if (go == null) return;
        var rot = Quaternion.Euler(0, yaw, 0);
        go.transform.SetPositionAndRotation(wallPoint + rot * Vector3.back * (Depth(go) / 2 + 0.01f), rot);
    }

    // ---------------------------------------------------------------- monitor and operator view

    /// <summary>
    /// The CRT that shows the experiment is as wide as the desk, so the chamber and the terminal
    /// read at a glance from the operator's seat. Its depth is held to MonitorDepth so it stays
    /// clear of the wall behind the desk (the seat never sees its sides or top).
    /// </summary>
    internal const float MonitorDepth = 0.8f;

    /// <summary>
    /// How far the bottom of the glass sits below the hutch top (negative: above it, clear of the
    /// hutch's front rail). The monitor's lower casing is sunk behind the hutch, so the glass
    /// starts just above the controls instead of a whole monitor stand above them.
    /// </summary>
    internal const float GlassBelowHutch = -0.03f;

    /// <summary>
    /// Puts the experiment monitor in the middle of the desk, its front just behind the hutch's face
    /// and its glass low over the controls, and shows the feed on it.
    /// </summary>
    internal static GameObject PlaceMonitor(Transform root, MeshCollider deskSurface, RenderTexture feed)
    {
        var crt = Spawn("Crt", root, Vector3.zero);
        if (crt == null) return null;
        // The desk has just been moved into place: its collider must follow before it is measured.
        Physics.SyncTransforms();
        var db = deskSurface.bounds;
        crt.transform.localScale *= (db.size.x - 0.012f) / Width(crt);
        var scale = crt.transform.localScale;
        if (Depth(crt) > MonitorDepth) crt.transform.localScale = new Vector3(scale.x, scale.y, scale.z * MonitorDepth / Depth(crt));
        // The regenerated casing is a bright lime; darken it to the desk's worn olive.
        Tint(crt, "Mock_CrtCasing", new Color(0.58f, 0.6f, 0.5f));
        if (!DropOnto(crt, deskSurface, 0.5f, 0.70f, false)) return null;
        Physics.SyncTransforms();
        var b = BoundsOf(crt);
        float hutchTop = b.min.y;
        // The hutch's front edge: going back from the desk front, the first point as high as the hutch.
        for (float z = db.min.z; z < db.max.z; z += 0.005f)
            if (deskSurface.Raycast(new Ray(new Vector3(b.center.x, db.max.y + 1f, z), Vector3.down), out var hit, 3f) && hit.point.y > b.min.y - 0.02f)
            {
                crt.transform.position += new Vector3(0, 0, z + 0.012f - b.min.z);
                break;
            }
        // Lower it until the glass (see AddScreen) starts just under the hutch top.
        GlassRect(b, out float glassCentre, out _, out float glassHeight);
        crt.transform.position += Vector3.down * (glassCentre - b.min.y - glassHeight / 2f + GlassBelowHutch);
        Physics.SyncTransforms();
        AddScreen(crt, feed);
        return crt;
    }

    /// <summary>
    /// Where the CRT model's glass is: its centre height, width and height, from the casing's bounds.
    /// Measured on the model by ray casts (the glass runs to the bevel inside the bezel): 79.5% of
    /// the casing's width, 62.6% of its height, centred 59.4% of the way up; close to 4:3.
    /// </summary>
    internal static void GlassRect(Bounds casing, out float centreY, out float width, out float height)
    {
        centreY = casing.min.y + casing.size.y * 0.594f;
        width = casing.size.x * 0.795f;
        height = casing.size.y * 0.626f;
    }

    /// <summary>
    /// Degrees of the desk's front edge left below the seat view's frame, so the monitor fills
    /// more of it; the operator's head tilts down to them (OperatorInteraction.lookDown).
    /// </summary>
    internal const float ControlsBelowFrame = 5f;

    /// <summary>
    /// The operator's seated camera in front of the desk, framing the controls (all but the
    /// front edge, ControlsBelowFrame) up to the top of the monitor's screen.
    /// </summary>
    internal static Camera OperatorCamera(Transform root, Bounds desk)
    {
        var cam = new GameObject("OperatorCam").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.SetParent(root, false);
        var eye = SeatEye(desk) + Vector3.up * 1.40f;
        var low = new Vector3(desk.center.x, 0.78f, DeskLine(desk) + 0.40f);
        var screen = root.Find("Screen_Feed");
        var high = screen != null
            ? screen.GetComponent<Renderer>().bounds.max + new Vector3(0, 0.05f, 0)
            : new Vector3(desk.center.x, 1.75f, desk.max.z);
        float aLow = Mathf.Atan2(low.y - eye.y, low.z - eye.z) * Mathf.Rad2Deg + ControlsBelowFrame;
        float aHigh = Mathf.Atan2(high.y - eye.y, high.z - eye.z) * Mathf.Rad2Deg;
        cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(-(aLow + aHigh) / 2f, 0, 0));
        cam.fieldOfView = (aHigh - aLow) * 1.04f;
        cam.nearClipPlane = 0.02f;
        // As far as the halls go; the test chamber stands well beyond.
        cam.farClipPlane = 30f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        return cam;
    }

    internal static GameObject AddScreen(GameObject crt, RenderTexture feed)
    {
        var mc = Surface(crt);
        var b = BoundsOf(crt);
        GlassRect(b, out float y, out float w, out float h);
        float z = b.min.z;
        if (mc.Raycast(new Ray(new Vector3(b.center.x, y, b.min.z - 0.5f), Vector3.forward), out var hit, 2f)) z = hit.point.z;

        // One material per feed, so each scene's CRT keeps showing its own chamber.
        var mat = TripoReviewScenes.GetOrCreateMaterial("Mock_Crt_" + feed.name, Color.white);
        mat.shader = Shader.Find("Universal Render Pipeline/Unlit");
        mat.SetTexture("_BaseMap", feed);
        mat.SetColor("_BaseColor", new Color(0.8f, 1f, 0.85f));
        EditorUtility.SetDirty(mat);

        // The screen fills the glass and follows its curve, just in front of it, so the picture
        // meets the bezel all round. Scaled to the glass like a quad (unit mesh, facing -Z), which
        // is what the lean-in view and the terminal expect.
        var quad = new GameObject("Screen_Feed", typeof(MeshFilter), typeof(MeshRenderer));
        quad.transform.SetParent(crt.transform.parent, true);
        quad.transform.position = new Vector3(b.center.x, y, z - 0.004f);
        quad.transform.localScale = new Vector3(w, h, 1f);
        quad.GetComponent<MeshFilter>().sharedMesh = GlassMesh(mc, quad.transform, b, z - 0.004f);
        quad.GetComponent<Renderer>().sharedMaterial = mat;
        return quad;
    }

    /// <summary>A grid over the unit square, each point pushed back onto the glass (2 mm in front of it).</summary>
    static Mesh GlassMesh(MeshCollider glass, Transform screen, Bounds casing, float flatZ)
    {
        const int nx = 32, ny = 24;
        var vertices = new Vector3[(nx + 1) * (ny + 1)];
        var uv = new Vector2[vertices.Length];
        for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                var u = new Vector2(i / (float)nx, j / (float)ny);
                var world = screen.TransformPoint(new Vector3(u.x - 0.5f, u.y - 0.5f, 0f));
                float z = flatZ;
                if (glass.Raycast(new Ray(new Vector3(world.x, world.y, casing.min.z - 0.5f), Vector3.forward), out var hit, 2f))
                    z = Mathf.Max(flatZ, hit.point.z - 0.002f);
                world.z = z;
                int k = j * (nx + 1) + i;
                vertices[k] = screen.InverseTransformPoint(world);
                uv[k] = u;
            }
        var triangles = new int[nx * ny * 6];
        int t = 0;
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * (nx + 1) + i, up = k + nx + 1;
                // Clockwise seen from -Z, the side the operator looks from.
                triangles[t++] = k; triangles[t++] = up; triangles[t++] = up + 1;
                triangles[t++] = k; triangles[t++] = up + 1; triangles[t++] = k + 1;
            }
        var mesh = new Mesh { name = "CrtGlass", vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    internal static void Tint(GameObject go, string materialName, Color color)
    {
        if (go == null) return;
        var source = go.GetComponent<Renderer>().sharedMaterial;
        var mat = TripoReviewScenes.GetOrCreateMaterial(materialName, color);
        mat.CopyPropertiesFromMaterial(source);
        mat.SetColor("_BaseColor", color);
        // URP keeps the old name for the colour in step by itself, which would change the file again later.
        mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    internal static void Room(Transform root, Vector3 size, Material floor, Material wall, Material ceiling)
    {
        var o = root.position;
        Box(root, "Floor", o + new Vector3(0, -0.05f, 0), new Vector3(size.x, 0.1f, size.z), floor);
        Box(root, "Ceiling", o + new Vector3(0, size.y + 0.05f, 0), new Vector3(size.x, 0.1f, size.z), ceiling);
        Box(root, "Wall_Back", o + new Vector3(0, size.y / 2, size.z / 2 + 0.05f), new Vector3(size.x, size.y, 0.1f), wall);
        Box(root, "Wall_Front", o + new Vector3(0, size.y / 2, -size.z / 2 - 0.05f), new Vector3(size.x, size.y, 0.1f), wall);
        Box(root, "Wall_Left", o + new Vector3(-size.x / 2 - 0.05f, size.y / 2, 0), new Vector3(0.1f, size.y, size.z), wall);
        Box(root, "Wall_Right", o + new Vector3(size.x / 2 + 0.05f, size.y / 2, 0), new Vector3(0.1f, size.y, size.z), wall);
    }

    // ---------------------------------------------------------------- architecture dressing

    /// <summary>
    /// Lines the inside of a room built by Room() with a wall panel part on all four walls and
    /// a floor tile part on the floor. The panels and tiles sit just behind the room's inner faces,
    /// so the plain boxes are pushed back 8 cm to stay out of their relief.
    /// </summary>
    internal static void DressRoom(Transform root, Vector3 size, string wallRole, string floorRole, float tile = 1.5f)
    {
        var o = root.position;
        float hx = size.x / 2, hz = size.z / 2;
        foreach (var (name, away) in new[] { ("Wall_Back", Vector3.forward), ("Wall_Front", Vector3.back),
                     ("Wall_Left", Vector3.left), ("Wall_Right", Vector3.right), ("Floor", Vector3.down) })
        {
            var box = root.Find(name);
            if (box != null) box.position += away * 0.08f;
        }
        PanelWall(root, wallRole, o + new Vector3(-hx, 0, hz), o + new Vector3(hx, 0, hz), size.y, 0f);
        PanelWall(root, wallRole, o + new Vector3(hx, 0, -hz), o + new Vector3(-hx, 0, -hz), size.y, 180f);
        PanelWall(root, wallRole, o + new Vector3(-hx, 0, -hz), o + new Vector3(-hx, 0, hz), size.y, -90f);
        PanelWall(root, wallRole, o + new Vector3(hx, 0, hz), o + new Vector3(hx, 0, -hz), size.y, 90f);
        TileFloor(root, floorRole, o, size.x, size.z, tile);
    }

    static Vector3 RawSize(GameObject go) => go.GetComponent<MeshFilter>().sharedMesh.bounds.size;

    /// <summary>
    /// Covers a wall from a to b (points on its inner face at floor level) with copies of a panel,
    /// each stretched to the wall's height and an equal share of its length, and flattened to
    /// a few centimetres. yaw turns the panels to face into the room, as in WallMount. Their
    /// fronts stand 5 to 8 mm proud of the wall and the rest lies behind it, so parts placed with
    /// WallMount (1 cm out) stay in front of them. Call it after DressRoom has pushed the box back.
    /// </summary>
    internal static void PanelWall(Transform root, string role, Vector3 a, Vector3 b, float height, float yaw, float thickness = 0.06f)
    {
        var probe = Spawn(role, root, Vector3.zero);
        if (probe == null) return;
        var raw = RawSize(probe);
        Object.DestroyImmediate(probe);

        float k = height / raw.y, length = Vector3.Distance(a, b);
        int n = Mathf.Max(1, Mathf.RoundToInt(length / (raw.x * k)));
        var rot = Quaternion.Euler(0, yaw, 0);
        for (int i = 0; i < n; i++)
        {
            var go = Spawn(role, root, Vector3.zero);
            // Neighbours overlap a little to hide the seam; staggered fronts keep the overlap from flickering.
            float proud = i % 2 == 0 ? 0.005f : 0.008f;
            go.transform.localScale = new Vector3(length / n / raw.x * 1.03f, k, thickness / raw.z);
            var p = Vector3.Lerp(a, b, (i + 0.5f) / n);
            // rot * forward points into the wall.
            go.transform.SetPositionAndRotation(p + rot * Vector3.forward * (thickness / 2 - proud), rot);
        }
    }

    /// <summary>
    /// One full-height wall section (window, porthole, fan) set into a wall: scaled to the
    /// height, flattened, its face 3 cm in front of the wall panels.
    /// </summary>
    internal static GameObject WallSection(string role, Transform root, Vector3 wallPoint, float height, float yaw, float thickness = 0.12f)
    {
        var go = Spawn(role, root, Vector3.zero);
        if (go == null) return null;
        var raw = RawSize(go);
        float k = height / raw.y;
        go.transform.localScale = new Vector3(k, k, thickness / raw.z);
        var rot = Quaternion.Euler(0, yaw, 0);
        go.transform.SetPositionAndRotation(wallPoint + rot * Vector3.forward * (thickness / 2 - 0.035f), rot);
        return go;
    }

    /// <summary>
    /// Tiles a floor of sizeX by sizeZ around center with a floor tile part, about tile metres
    /// a side, tops a few millimetres above the floor, every other tile turned round.
    /// </summary>
    internal static void TileFloor(Transform root, string role, Vector3 center, float sizeX, float sizeZ, float tile = 1.5f, float thickness = 0.04f)
    {
        var probe = Spawn(role, root, Vector3.zero);
        if (probe == null) return;
        var raw = RawSize(probe);
        Object.DestroyImmediate(probe);

        int nx = Mathf.Max(1, Mathf.RoundToInt(sizeX / tile)), nz = Mathf.Max(1, Mathf.RoundToInt(sizeZ / tile));
        float tx = sizeX / nx, tz = sizeZ / nz;
        for (int i = 0; i < nx; i++)
        for (int j = 0; j < nz; j++)
        {
            var go = Spawn(role, root, Vector3.zero);
            go.transform.localScale = new Vector3(tx / raw.x * 1.02f, thickness / raw.y, tz / raw.z * 1.02f);
            float top = (i + j) % 2 == 0 ? 0.004f : 0.006f;
            go.transform.SetPositionAndRotation(
                center + new Vector3(-sizeX / 2 + (i + 0.5f) * tx, top - thickness, -sizeZ / 2 + (j + 0.5f) * tz),
                Quaternion.Euler(0, (i * 3 + j) % 2 * 180f, 0));
        }
    }

    /// <summary>
    /// Lays a part modelled upright flat on the floor, front (-Z) up, centred on pos, its length
    /// along yaw. A thickness above zero squashes it to that many metres tall once laid, for parts
    /// whose depth would otherwise stand up as a box (a sump, a tile with a puddle in front).
    /// </summary>
    internal static GameObject LayDown(string role, Transform root, Vector3 pos, float yaw = 0f, float thickness = 0f)
    {
        var go = Spawn(role, root, Vector3.zero);
        if (go == null) return null;
        if (thickness > 0)
        {
            var s = go.transform.localScale;
            go.transform.localScale = new Vector3(s.x, s.y, s.z * thickness / Depth(go));
        }
        float h = Height(go), d = Depth(go);
        var turn = Quaternion.Euler(0, yaw, 0);
        go.transform.SetPositionAndRotation(
            pos + Vector3.up * (d / 2 + 0.008f) - turn * Vector3.forward * (h / 2),
            turn * Quaternion.Euler(90, 0, 0));
        return go;
    }

    /// <summary>Runs a part modelled standing (a duct, a pipe bundle) from one point to another, stretched to fit.</summary>
    internal static GameObject RunAlong(string role, Transform root, Vector3 from, Vector3 to, float roll = 0f)
    {
        var go = Spawn(role, root, Vector3.zero);
        if (go == null) return null;
        var dir = to - from;
        var s = go.transform.localScale;
        go.transform.localScale = new Vector3(s.x, s.y * dir.magnitude / Height(go), s.z);
        go.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, dir.normalized) * Quaternion.Euler(0, roll, 0));
        return go;
    }

    internal static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    internal static void AddLight(Transform parent, string name, LightType type, Vector3 position, Color color, float intensity, float range, float spotAngle = 30f)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(parent, true);
        light.transform.position = position;
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;
        if (type == LightType.Spot)
        {
            light.spotAngle = spotAngle;
            light.transform.rotation = Quaternion.LookRotation(Vector3.down);
        }
    }
}
