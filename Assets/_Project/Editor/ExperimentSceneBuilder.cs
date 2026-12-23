using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static TripoMockupKit;

/// <summary>
/// Builds the playable experiment rooms from the Tripo mockup layouts: each room's mockup is
/// built into Scenes/Experiments, then given the control terminal on the CRT (security feed
/// overlay, log, subject file, readout, drawn through the CRT shader), working desk controls,
/// the room's experiment controller and the operator's interaction. Every subject stands in every
/// chamber, where the mockup put the chamber's partner; the room switches on the one the scheduler
/// picked when it loads (Loadout). Rebuild after changing a mockup layout; hand edits to these
/// scenes are overwritten.
/// </summary>
public static class ExperimentSceneBuilder
{
    const string Dir = "Assets/_Project/Scenes/Experiments";
    const string GeneratedDir = Dir + "/Generated";
    const int UiLayer = 5;
    // The terminal is laid out in 800x600 units and drawn at a higher resolution for sharp text.
    const int TerminalWidth = 800, TerminalHeight = 600;
    const int TerminalPixelsWide = 1024, TerminalPixelsHigh = 768;
    const string SystemPrefab = "Assets/_Project/Prefabs/System.prefab";
    // VT323 (Google Fonts, OFL): a CRT terminal face. Its capitals are ~20% shorter than
    // LiberationSans at the same size, so layout sizes below are scaled up by FontScale.
    const string UiFontPath = "Assets/_Project/Fonts/VT323/VT323 SDF.asset";
    const float FontScale = 1.25f;

    static readonly Color TextGreen = new Color(0.72f, 0.97f, 0.76f);
    static readonly Color PanelColor = new Color(0.035f, 0.05f, 0.04f);
    static readonly Color BorderColor = new Color(0.2f, 0.42f, 0.26f);

    // ---------------------------------------------------------------- menu

    [MenuItem("Tools/Experiments/Build All Experiment Scenes")]
    public static void BuildAllMenu() => Debug.Log(BuildAll());

    [MenuItem("Tools/Experiments/Build Thermal (939)")]
    public static void ThermalMenu() => Debug.Log(BuildThermal());

    [MenuItem("Tools/Experiments/Build Phonetic (049)")]
    public static void PhoneticMenu() => Debug.Log(BuildPhonetic());

    [MenuItem("Tools/Experiments/Build Radiological (650)")]
    public static void RadiologicalMenu() => Debug.Log(BuildRadiological());

    [MenuItem("Tools/Experiments/Build Chemical (106)")]
    public static void ChemicalMenu() => Debug.Log(BuildChemical());

    public static string BuildAll()
    {
        SubjectAnimationBuilder.BuildAll();
        // The desks' controls and the store packs' props, so that every room gets the latest.
        ControlKit.Build();
        PropKit.Build();
        CuredBuilder.Build();
        OperatorArmsBuilder.Build();
        var report = string.Join("\n", BuildThermal(), BuildPhonetic(), BuildRadiological(), BuildChemical());
        AddToBuildSettings();
        // The menu shows a still from each room's camera, so it is rebuilt after them.
        return report + "\n" + MainMenuBuilder.Build();
    }

    static string ScenePath(string name) => $"{Dir}/{name}.unity";

    static void AddToBuildSettings()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        foreach (var name in ExperimentSceneSwitcher.Scenes)
        {
            var path = ScenePath(name);
            if (scenes.All(s => s.path != path)) scenes.Add(new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ---------------------------------------------------------------- rooms

    public static string BuildThermal()
    {
        var path = Prepare(ExperimentSceneSwitcher.Scenes[0]);
        var report = TripoThermalMockup.Build(path);
        var room = new Room("939", "ControlRoom", "TestChamber_939", "ChamberCam");

        var profiles = KeySelector(room.Control, "ProfileKeys", "PROFILE", ThermalExperiment.ProfileNames);
        var caps = FindAll(room.Control, "ButtonCap");
        var cold = Button(caps[0], "COLD INJECTION", true);
        var hot = Button(caps[1], "HEAT INJECTION", true);
        var housings = FindAll(room.Control, "ButtonHousing");
        GlowKit.Button(cold, housings[0], GlowKit.Blue);
        GlowKit.Button(hot, housings[1], GlowKit.Orange);
        var power = Knob(Find(room.Control, "Knob"), "THERMAL POWER", ThermalExperiment.PowerSteps, 2, -120f, 120f);
        GlowKit.Knob(power, Find(room.Control, "DialPlate").transform, GlowKit.Amber, -120f, 120f);
        var sliders = Sliders(room.Control);
        var humidity = Slider(sliders[0], "HUMIDITY", ThermalExperiment.HumiditySteps, 2, GlowKit.Cyan);
        var pressure = Slider(sliders[1], "PRESSURE", ThermalExperiment.PressureSteps, 4, GlowKit.Warm);
        var lever = Flip(Find(room.Control, "LeverHandle").transform, "EXPERIMENT", new[] { "STANDBY", "RUNNING" }, 0, 28f);
        GlowKit.Lever(lever, Find(room.Control, "LeverBase").transform, GlowKit.Green, false);
        var sticks = FindAll(room.Control, "ToggleStick");
        var rec = Flip(sticks[0], "DATA RECORDING", new[] { "OFF", "ON" }, 1, 25f);
        var lights = Flip(sticks[1], "CHAMBER LIGHTS", new[] { "OFF", "ON" }, 1, 25f);
        var plates = FindAll(room.Control, "TogglePlate");
        GlowKit.Toggle(rec, plates[0], GlowKit.Red);
        GlowKit.Toggle(lights, plates[1], GlowKit.Warm);
        // A hand wheel overhead, hauled round by more than half a turn.
        var vent = Wheel(Find(room.Control, "VentWheel"), "EMERGENCY VENT", new[] { "CLOSED", "OPEN" }, 200f);
        GlowKit.Wheel(vent, vent.transform.GetChild(0), GlowKit.Amber);

        var experiment = room.Experiment<ThermalExperiment>(Protocol.Thermal, Find(room.Chamber, "SCP-939"));
        experiment.ConfigureControls(profiles, cold, hot, power, humidity, pressure, lever, rec, lights, vent);
        experiment.ConfigureChamber(Light(room.Chamber, "Light_TubeCold"), Light(room.Chamber, "Light_HeatLamp"), Light(room.Chamber, "Light_Fill"));
        ChamberVfxBuilder.Thermal(room.Chamber, room.Feed, experiment);
        return Finish(room, path, report);
    }

    public static string BuildPhonetic()
    {
        var path = Prepare(ExperimentSceneSwitcher.Scenes[1]);
        var report = TripoPhoneticMockup.Build(path);
        var room = new Room("049", "ControlRoom", "TestChamber_049", "Chamber049Cam");

        // One cartridge per phrase, in the order they lie on the desk (left to right).
        var cartridges = room.Control.Cast<Transform>().Where(t => t.name.StartsWith("Cartridge_"))
            .OrderBy(t => t.position.x).Select(t => Button(t, "PHRASE", false, new Vector3(0, -0.004f, 0))).ToArray();
        var phraseRoot = new GameObject("PhraseSelector").transform;
        phraseRoot.SetParent(room.Control, false);
        foreach (var cartridge in cartridges)
        {
            cartridge.ConfigureVoice(ControlVoice.Cartridge);
            GlowKit.Cartridge(cartridge, GlowKit.Amber);
        }
        var phrases = Selector(phraseRoot.gameObject, "PHRASE", PhoneticExperiment.Phrases.Select(p => $"\"{p}\"").ToArray(), cartridges);

        var eq = Find(room.Control, "Equalizer");
        var emotions = Selector(eq, "INFLECTION", PhoneticExperiment.Emotions, Columns(eq, PhoneticExperiment.Emotions));
        GlowKit.Columns(emotions.Zones, eq.transform, GlowKit.Green);
        var frequency = Knob(Find(room.Control, "Knob"), "CARRIER FREQUENCY", PhoneticExperiment.Frequencies, 2, -135f, 135f);
        GlowKit.Knob(frequency, Find(room.Control, "FreqDial").transform, GlowKit.Cyan, -135f, 135f);
        var caps = FindAll(room.Control, "ButtonCap");
        var transmit = Button(caps[0], "TRANSMIT", true);
        var end = Button(caps[1], "END SESSION", true);
        var housings = FindAll(room.Control, "ButtonHousing");
        GlowKit.Button(transmit, housings[0], GlowKit.Amber);
        GlowKit.Button(end, housings[1], GlowKit.Red);

        var experiment = room.Experiment<PhoneticExperiment>(Protocol.Phonetic, Find(room.Chamber, "SCP-049"));
        experiment.ConfigureControls(phrases, emotions, frequency, transmit, end);

        // It stands on the floor with the office's things, not on the desk.
        var speakerHost = room.Control.GetComponentsInChildren<Transform>().First(t => t.name == "MonitorSpeaker").gameObject;
        var speaker = speakerHost.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0.5f;
        speaker.volume = 0.6f;
        experiment.ConfigureChamber(speaker, Light(room.Chamber, "Light_ExamLamp"));
        ChamberVfxBuilder.Phonetic(room.Chamber, room.Feed, experiment);
        return Finish(room, path, report);
    }

    public static string BuildRadiological()
    {
        var path = Prepare(ExperimentSceneSwitcher.Scenes[2]);
        var report = TripoRadiologicalMockup.Build(path);
        var room = new Room("650", "ControlRoom", "TestChamber_650", "Chamber650Cam");

        var emissions = KeySelector(room.Control, "EmissionKeys", "EMISSION", RadiologicalExperiment.Emissions);
        var tuningSteps = Enumerable.Range(0, RadiologicalExperiment.TuningSteps).Select(i => $"{i * 100 / (RadiologicalExperiment.TuningSteps - 1)} %").ToArray();
        var tuning = Knob(Find(room.Control, "Knob"), "TUNING", tuningSteps, RadiologicalExperiment.TuningSteps / 2, -120f, 120f);
        GlowKit.Knob(tuning, Find(room.Control, "TuningPlate").transform, GlowKit.Cyan, -120f, 120f);
        var spectrum = Find(room.Control, "SpectrumStrip").transform;
        spectrum.Find("Pointer").gameObject.AddComponent<StepPointer>().Configure(tuning, ControlKit.SpectrumAt(0f), ControlKit.SpectrumAt(1f));
        tuning.ConfigureMounts(Find(room.Control, "TuningPlate").transform, spectrum);
        var intensity = Flip(Find(room.Control, "Stick").transform, "INTENSITY", RadiologicalExperiment.Intensities, 0, 24f);
        GlowKit.Lever(intensity, Find(room.Control, "StickBase").transform, GlowKit.Amber, true);
        intensity.ConfigureMounts(Find(room.Control, "StickBase").transform);
        // From SAFE on the left of its plate to ARM on the right; the ring round it warns that it is armed.
        var turnKey = Find(room.Control, "SourceKey");
        var key = Knob(turnKey, "EMITTERS", RadiologicalExperiment.KeyPositions, 0, -40f, 40f);
        key.ConfigureVoice(ControlVoice.Lock);
        GlowKit.Lock(key, Find(room.Control, "KeyBarrel").transform, GlowKit.Red);
        var burst = Button(Find(room.Control, "BurstCap").transform, "BURST", true);
        burst.ConfigureMounts(Find(room.Control, "BurstHousing").transform, Find(room.Control, "BurstGuard").transform);
        GlowKit.Button(burst, Find(room.Control, "BurstHousing").transform, GlowKit.Orange, 1.2f);

        var experiment = room.Experiment<RadiologicalExperiment>(Protocol.Radiological, Find(room.Chamber, "Statue650"));
        experiment.ConfigureControls(emissions, tuning, intensity, key, burst);
        experiment.ConfigureChamber(Light(room.Chamber, "Light_Uv"), Light(room.Chamber, "Light_Ir"), Light(room.Chamber, "Light_Beacon"));
        ChamberVfxBuilder.Radiological(room.Chamber, room.Feed, experiment);
        return Finish(room, path, report);
    }

    public static string BuildChemical()
    {
        var path = Prepare(ExperimentSceneSwitcher.Scenes[3]);
        var report = TripoChemicalMockup.Build(path);
        var room = new Room("106", "ControlRoom", "TestChamber_106", "Chamber106Cam");

        var agents = KeySelector(room.Control, "AgentKeys", "AGENT", ChemicalExperiment.AgentNames);
        var mode = Knob(Find(room.Control, "Knob"), "INJECTION MODE", ChemicalExperiment.Modes, 0, -60f, 60f);
        GlowKit.Knob(mode, Find(room.Control, "RotaryDial").transform, GlowKit.Green, -60f, 60f);
        var sliders = Sliders(room.Control);
        var dispersion = Slider(sliders[0], "DISPERSION", ChemicalExperiment.DispersionSteps, 2, GlowKit.Cyan);
        var flow = Slider(sliders[1], "FLOW", ChemicalExperiment.FlowSteps, 2, GlowKit.Amber);
        var strip = Keys(room.Control, "ReleaseKeys", ChemicalExperiment.StripButtons);
        var purge = Button(Find(room.Control, "PurgeCap").transform, "PURGE CHAMBER", true);
        purge.ConfigureMounts(Find(room.Control, "PurgeHousing").transform, Find(room.Control, "PurgeBox").transform);
        GlowKit.Button(purge, Find(room.Control, "PurgeHousing").transform, GlowKit.Red, 1.2f);

        var experiment = room.Experiment<ChemicalExperiment>(Protocol.Chemical, Find(room.Chamber, "Scp106"));
        experiment.ConfigureControls(agents, mode, dispersion, flow, strip, purge);
        experiment.ConfigureChamber(Light(room.Chamber, "Light_Gas"));
        ChamberVfxBuilder.Chemical(room.Chamber, room.Feed, experiment);
        return Finish(room, path, report);
    }

    // ---------------------------------------------------------------- shared room setup

    /// <summary>The parts of a mockup scene the gameplay layer hooks into.</summary>
    class Room
    {
        public readonly string Id;
        public readonly Transform Control, Chamber;
        public readonly Camera Feed, Operator;
        public TerminalScreen Terminal;
        public CctvFeedCamera FeedClock;
        ExperimentController experiment;

        public Room(string id, string control, string chamber, string feedCamera)
        {
            Id = id;
            Control = GameObject.Find(control).transform;
            Chamber = GameObject.Find(chamber).transform;
            Feed = Chamber.Find(feedCamera).GetComponent<Camera>();
            Operator = Control.Find("OperatorCam").GetComponent<Camera>();
        }

        /// <summary>The room's controller; subject is the partner the mockup stood in the chamber.</summary>
        public T Experiment<T>(Protocol protocol, GameObject subject) where T : ExperimentController
        {
            var go = new GameObject("Experiment");
            var e = go.AddComponent<T>();
            experiment = e;
            Protocol = protocol;
            Subject = subject != null ? subject.transform : null;
            return e;
        }

        public Protocol Protocol;
        public SubjectId Partner => SubjectCatalog.Of(Protocol).Partner;
        /// <summary>The partner subject the mockup stood in the chamber.</summary>
        public Transform Subject;
        public ExperimentController Controller => experiment;
    }

    static string Prepare(string sceneName)
    {
        Directory.CreateDirectory(Dir);
        Directory.CreateDirectory(GeneratedDir);
        return ScenePath(sceneName);
    }

    static string Finish(Room room, string path, string mockupReport)
    {
        // The overview camera was for reviewing the layout; the game only needs the operator.
        var overview = room.Control.Find("ControlRoomOverviewCam");
        if (overview != null) Object.DestroyImmediate(overview.gameObject);

        room.Feed.cullingMask &= ~(1 << UiLayer);
        room.FeedClock = room.Feed.gameObject.AddComponent<CctvFeedCamera>();
        ChamberVfxBuilder.PrepareFeedCamera(room.Feed);

        room.Terminal = BuildTerminal(room);
        room.Controller.ConfigureScene(room.Terminal, room.Subject, room.FeedClock);
        AddSubjects(room);
        AddGauges(room);
        PairTags(room.Control);

        var op = room.Operator;
        op.cullingMask &= ~(1 << UiLayer);
        op.gameObject.AddComponent<AudioListener>();
        var interaction = op.gameObject.AddComponent<OperatorInteraction>();
        SetField(interaction, "hoverLabel", BuildHud());
        SetField(interaction, "monitorScreen", room.Control.Find("Screen_Feed"));
        op.gameObject.AddComponent<RunController>();
        var fx = AddInterference(room, interaction);
        AddOffice(room, interaction, fx);

        // The operator's arms, which reach for the controls as they are worked.
        if (AssetDatabase.LoadAssetAtPath<GameObject>(OperatorArmsBuilder.PrefabPath) == null) OperatorArmsBuilder.Build();
        var arms = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(OperatorArmsBuilder.PrefabPath));
        arms.transform.SetParent(op.transform.parent, false);
        arms.GetComponent<OperatorHands>().Configure(interaction);

        // The facility's managers and top HUD (knowledge, battery, security), as in SampleScene:
        // finished sessions are credited to its GlobalValuesManager.
        var system = AssetDatabase.LoadAssetAtPath<GameObject>(SystemPrefab);
        if (system != null) PrefabUtility.InstantiatePrefab(system);
        else Debug.LogWarning("System prefab not found at " + SystemPrefab);

        Physics.SyncTransforms();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, path);
        AssetDatabase.SaveAssets();
        var issues = mockupReport.Split('\n').Skip(1).ToList();
        return $"Saved {path}" + (issues.Count > 0 ? "\n  " + string.Join("\n  ", issues) : "");
    }

    // ---------------------------------------------------------------- interference

    /// <summary>
    /// The subject fighting back (ContainmentInterference): the countermeasure panel on a wall away
    /// from the desk (OfficeKit.Countermeasures: a dial choosing the countermeasure, ENGAGE held to fire it, which beats red while there is something to clear), and
    /// what an interference does to the control room (ControlRoomAnomalyFx, InterferenceRigBuilder).
    /// </summary>
    static ControlRoomAnomalyFx AddInterference(Room room, OperatorInteraction interaction)
    {
        var experiment = room.Controller;
        // The partner's countermeasures; the room relabels the dial for the subject it loads with.
        var names = SubjectCatalog.Of(room.Partner).Interferences.Select(a => AnomalyInfo.Of(a).Countermeasure).ToArray();
        StepControl dial = null;
        var knob = Find(room.Control, "CmKnob");
        if (knob != null && names.Length > 0)
        {
            dial = Knob(knob, "COUNTERMEASURE", names, 0, -60f, 60f);
            GlowKit.Knob(dial, Find(room.Control, "CmDial").transform, GlowKit.Amber, -60f, 60f);
        }
        PushButton engage = null;
        var cap = Find(room.Control, "CmCap");
        if (cap != null)
        {
            engage = Button(cap.transform, "ENGAGE COUNTERMEASURE", true);
            // It has to be found from across a dark room.
            GlowKit.Button(engage, Find(room.Control, "CmHousing").transform, GlowKit.Red, 2f);
        }

        var rig = InterferenceRigBuilder.Build(room.Id, room.Control, room.Operator, room.Subject, room.Terminal);
        var director = experiment.gameObject.AddComponent<ContainmentInterference>();
        var fx = rig.Root.gameObject.AddComponent<ControlRoomAnomalyFx>();
        director.Configure(experiment, fx, dial, engage);

        // The ceiling light first: it throws the subject's shadow.
        var roomLights = new[] { "Light_Ceiling", "Light_Beacon" }.Select(n => Light(room.Control, n)).Where(l => l != null).ToArray();
        var fixtures = room.Control.GetComponentsInChildren<Renderer>()
            .Where(r => r.name == "CagedLamp" || r.name == "PendantLamp" || r.name == "CeilingLight").ToArray();
        var chamberLights = room.Chamber.Cast<Transform>().Select(t => t.GetComponent<Light>()).Where(l => l != null).ToArray();
        fx.Configure(director, interaction, room.Terminal, roomLights, Light(room.Control, "Light_CrtGlow"), fixtures, chamberLights,
            rig.Caster, room.Control.GetComponentInChildren<Office>(), rig.Melt, rig.Marks, rig.Haze, rig.Feed, rig.Dust);
        fx.ConfigureShadowLight(rig.ShadowLight);
        return fx;
    }

    // ---------------------------------------------------------------- the office

    /// <summary>
    /// The live side of the layout (Office, OfficeLayouts): the door buttons, the hall lights'
    /// breaker, the flashlight, what walks the halls and what is heard in them, and what the
    /// operator's view knows of the walls.
    /// </summary>
    static void AddOffice(Room room, OperatorInteraction interaction, ControlRoomAnomalyFx fx)
    {
        var office = room.Control.GetComponentInChildren<Office>();
        for (int i = 0; i < office.Doors.Length; i++)
        {
            var cap = Find(room.Control, "DoorCap" + i);
            var housing = Find(room.Control, "DoorHousing" + i);
            if (cap == null || housing == null) continue;
            var press = Button(cap.transform, office.Doors[i].DoorName, true);
            GlowKit.Button(press, housing.transform, GlowKit.Green, 1.3f);
            office.Doors[i].ConfigureButton(press);
        }

        var blade = Find(room.Control, "BreakerBlade");
        if (blade != null)
        {
            var knife = blade.AddComponent<StepControl>();
            knife.Configure("HALL LIGHTS", new[] { "TRIPPED", "ON" }, 1, false);
            var hinge = Find(room.Control, "BreakerBase").transform.Find("Hinge");
            if (hinge != null)
            {
                // It hangs down when it has tripped, and is thrown out and up to ON.
                knife.ConfigureMotion(blade.transform, Vector3.right, 0f, ControlKit.BreakerSwing, Vector3.zero, Vector3.zero);
                var reach = blade.GetComponent<MeshFilter>().sharedMesh.bounds;
                knife.ConfigureGrip(new Vector3(reach.center.x, reach.min.y + 0.03f, reach.min.z + 0.03f));
            }
            // The Tripo knife switch is hinged at its foot: out of its contacts and towards the operator when it has tripped.
            else knife.ConfigureMotion(blade.transform, Vector3.right, -62f, 0f, Vector3.zero, Vector3.zero);
            knife.ConfigureDrag(StepControl.DragStyle.Vertical);
            knife.ConfigureVoice(ControlVoice.Breaker);
            office.ConfigureBreaker(knife, GlowKit.Breaker(knife, Find(room.Control, "BreakerBase").transform));
        }
        office.Chamber.Configure(room.Controller, room.Feed.targetTexture);

        // The flashlight lights the room and the halls alike.
        var torch = new GameObject("Flashlight").AddComponent<Light>();
        torch.transform.SetParent(interaction.transform.parent, false);
        torch.type = LightType.Spot;
        torch.color = new Color(1f, 0.95f, 0.82f);
        torch.intensity = 34f;
        torch.range = 15f;
        torch.spotAngle = 46f;
        torch.innerSpotAngle = 17f;
        torch.shadows = LightShadows.Soft;
        torch.shadowNearPlane = 0.25f;
        OfficeKit.OnLayers(torch, OfficeKit.Both);
        OfficeKit.ShadowTier(torch, 2);
        var flashlight = interaction.gameObject.AddComponent<OperatorFlashlight>();
        flashlight.Configure(torch, interaction);

        var stalker = office.gameObject.AddComponent<HallStalker>();
        stalker.Configure(room.Controller, office, interaction, flashlight, fx);
        // SCP-049's patients, where there is a body for them.
        office.gameObject.AddComponent<CuredVisit>().Configure(CuredBuilder.Prefab(), room.Controller, office, interaction, fx);
        office.gameObject.AddComponent<OfficeAmbience>().Configure(room.Controller, office, interaction, stalker);

        Look(room);

        // What hides a control behind it: the walls, the shutters, the desk, the monitor.
        var solid = office.GetComponentsInChildren<Collider>().ToList();
        foreach (var name in new[] { "Desk", "Crt" })
        {
            var part = Find(room.Control, name);
            if (part != null) solid.AddRange(part.GetComponents<Collider>());
        }
        interaction.ConfigureBlockers(solid.ToArray());
        AddWalk(room, interaction, office);
    }

    /// <summary>
    /// What the operator needs to get up and walk (OperatorWalk): the footprints of what stands on the
    /// room's floor, the chair they leave behind, and what they click to sit down again.
    /// </summary>
    static void AddWalk(Room room, OperatorInteraction interaction, Office office)
    {
        var things = new List<OperatorWalk.Footprint>();
        foreach (var r in room.Control.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!r.enabled || mf == null || mf.sharedMesh == null) continue;
            var b = r.bounds;
            // What a person walks into: not the floor or the ducts, nor the walls themselves (the floor plan has those).
            if (b.max.y < 0.2f || b.min.y > 1.55f || Mathf.Max(b.size.x, b.size.z) > 2.6f || !office.Inside(new Vector2(b.center.x, b.center.z))) continue;
            things.Add(Footprint(r.transform, mf.sharedMesh.bounds, Vector3.zero, 0f));
            foreach (var l in office.LooseThings)
                if (l.thing != null && r.transform.IsChildOf(l.thing)) things.Add(Footprint(r.transform, mf.sharedMesh.bounds, l.shift, l.turn));
        }

        var chair = Spawn("Chair", office.transform, new Vector3(interaction.HomePosition.x, 0f, interaction.HomePosition.z - 0.06f), 180f);
        var seat = new List<Collider>();
        if (chair != null)
        {
            chair.name = "OperatorChair";
            OfficeKit.SetLayers(chair, OfficeKit.RoomLayer);
            foreach (var c in chair.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            var box = chair.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = chair.transform.InverseTransformPoint(chair.transform.position + Vector3.up * 0.5f);
            box.size = Vector3.Scale(new Vector3(0.55f, 1f, 0.55f), new Vector3(1f / chair.transform.lossyScale.x, 1f / chair.transform.lossyScale.y, 1f / chair.transform.lossyScale.z));
            seat.Add(box);
        }
        foreach (var name in new[] { "Desk", "Crt" })
        {
            var part = Find(room.Control, name);
            if (part != null) seat.AddRange(part.GetComponents<Collider>());
        }
        var walk = interaction.gameObject.AddComponent<OperatorWalk>();
        walk.Configure(office, things.ToArray(), chair != null ? chair.transform : null);
        interaction.ConfigureWalk(walk, seat.ToArray());
    }

    /// <summary>The upright box round a mesh, seen from above, lying the way the thing is turned.</summary>
    static OperatorWalk.Footprint Footprint(Transform t, Bounds local, Vector3 shift, float turn)
    {
        var spin = Quaternion.Euler(0f, turn, 0f);
        var right = Vector3.zero;
        foreach (var axis in new[] { t.right, t.up, t.forward })
        {
            var level = Vector3.ProjectOnPlane(axis, Vector3.up);
            if (level.magnitude > right.magnitude) right = level;
        }
        right = (spin * right).normalized;
        var along = new Vector2(right.x, right.z);
        var across = new Vector2(-along.y, along.x);
        Vector2 min = Vector2.one * 1e5f, max = -min;
        for (int i = 0; i < 8; i++)
        {
            var corner = t.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
            corner = t.position + shift + spin * (corner - t.position);
            var p = new Vector2(Vector2.Dot(new Vector2(corner.x, corner.z), along), Vector2.Dot(new Vector2(corner.x, corner.z), across));
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        var middle = (min + max) * 0.5f;
        return new OperatorWalk.Footprint { centre = along * middle.x + across * middle.y, half = (max - min) * 0.5f, along = along };
    }

    // ---------------------------------------------------------------- terminal

    /// <summary>
    /// The control terminal: a canvas drawn by its own camera into a render texture, which the
    /// CRT's screen shows through the CRT shader. Laid out like the concept art: the camera feed
    /// with its overlay on the left, the status panel and log on the right, the readout and the
    /// operator's next step below.
    /// </summary>
    static TerminalScreen BuildTerminal(Room room)
    {
        var rtPath = $"{GeneratedDir}/Terminal_{room.Id}.renderTexture";
        var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
        if (rt == null)
        {
            rt = new RenderTexture(TerminalPixelsWide, TerminalPixelsHigh, 24) { name = "Terminal_" + room.Id };
            AssetDatabase.CreateAsset(rt, rtPath);
        }
        if (rt.width != TerminalPixelsWide || rt.height != TerminalPixelsHigh || !rt.useMipMap)
        {
            rt.Release();
            rt.width = TerminalPixelsWide;
            rt.height = TerminalPixelsHigh;
            rt.useMipMap = true;
            rt.autoGenerateMips = true;
        }
        rt.filterMode = FilterMode.Trilinear;
        EditorUtility.SetDirty(rt);

        var camGo = new GameObject("TerminalCam");
        camGo.transform.position = new Vector3(0, -300, 0);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << UiLayer;
        cam.targetTexture = rt;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 10f;

        var canvasGo = new GameObject("TerminalCanvas", typeof(RectTransform));
        canvasGo.layer = UiLayer;
        canvasGo.transform.SetParent(camGo.transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(TerminalWidth, TerminalHeight);
        scaler.matchWidthOrHeight = 0f;
        var root = canvasGo.transform;

        Panel(root, "Background", 0, 0, TerminalWidth, TerminalHeight, new Color(0.01f, 0.014f, 0.012f), false);

        // Camera feed (4:3, uncropped) and its overlay.
        var frame = Panel(root, "FeedFrame", 8, 8, 536, 402, PanelColor, true);
        var feedImage = new GameObject("Feed", typeof(RectTransform)).AddComponent<RawImage>();
        Place(feedImage.rectTransform, frame, 2, 2, 532, 398);
        feedImage.texture = room.Feed.targetTexture;
        feedImage.color = new Color(0.92f, 0.95f, 0.92f);
        feedImage.raycastTarget = false;
        // Dark bands behind the overlay text, so it reads over a bright chamber.
        var band = new Color(0f, 0.02f, 0.01f, 0.62f);
        Panel(frame, "TopBand", 2, 2, 532, 50, band, false);
        Panel(frame, "BottomBand", 2, 360, 532, 40, band, false);

        var header = Text(root, "Header", 18, 14, 400, 60, 16f, TextAlignmentOptions.TopLeft);
        var clock = Text(root, "Clock", 340, 16, 194, 22, 13f, TextAlignmentOptions.TopRight);
        var footer = Text(root, "Footer", 18, 366, 340, 34, 17f, TextAlignmentOptions.BottomLeft);
        var rec = Text(root, "Rec", 360, 376, 176, 24, 14f, TextAlignmentOptions.BottomRight);
        var alert = Text(root, "Alert", 8, 175, 536, 64, 40f, TextAlignmentOptions.Center);
        alert.characterSpacing = 8f;
        alert.color = new Color(1f, 0.3f, 0.25f);

        // Right column: status, experiment log.
        var statusPanel = Panel(root, "StatusPanel", 552, 8, 240, 178, PanelColor, true);
        var status = Text(statusPanel, "Status", 10, 8, 222, 164, 14f, TextAlignmentOptions.TopLeft);
        status.lineSpacing = 4f;

        var logPanel = Panel(root, "LogPanel", 552, 194, 240, 216, PanelColor, true);
        Text(logPanel, "Title", 10, 6, 220, 20, 13f, TextAlignmentOptions.TopLeft).text = $"<color={TerminalScreen.Dim}>EXPERIMENT LOG</color>";
        var logClip = Panel(logPanel, "Clip", 10, 28, 222, 182, null, false);
        logClip.gameObject.AddComponent<RectMask2D>();
        var log = Text(logClip, "Lines", 0, 0, 222, 182, 13f, TextAlignmentOptions.BottomLeft);
        log.overflowMode = TextOverflowModes.Overflow;
        log.textWrappingMode = TextWrappingModes.Normal;

        // Readout strip along the bottom, the next step beside its title.
        var readoutPanel = Panel(root, "ReadoutPanel", 8, 418, 784, 174, PanelColor, true);
        var readoutTitle = Text(readoutPanel, "Title", 10, 6, 250, 22, 14f, TextAlignmentOptions.TopLeft);
        var objective = Text(readoutPanel, "NextStep", 262, 7, 512, 22, 13f, TextAlignmentOptions.TopRight);
        objective.overflowMode = TextOverflowModes.Ellipsis;
        var readout = Text(readoutPanel, "Readout", 10, 32, 764, 140, 16.5f, TextAlignmentOptions.TopLeft);
        readout.lineSpacing = -2f;

        var terminal = canvasGo.AddComponent<TerminalScreen>();
        // The mockup's screen already fills the CRT's glass, following its curve.
        var screenQuad = room.Control.Find("Screen_Feed").GetComponent<Renderer>();
        terminal.Configure(header, clock, footer, rec, log, status, readoutTitle, readout, objective, alert, screenQuad);

        // The CRT shows the terminal through the CRT shader.
        var matPath = $"{GeneratedDir}/Crt_{room.Id}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("SCP/CrtScreen"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.shader = Shader.Find("SCP/CrtScreen");
        mat.SetTexture("_BaseMap", rt);
        mat.SetFloat("_Noise", 0.015f);
        mat.SetFloat("_Gamma", 0.7f);
        mat.SetFloat("_Vignette", 0.55f);
        mat.SetFloat("_Curvature", 0.035f);
        mat.SetFloat("_MirrorGain", 1.25f);
        EditorUtility.SetDirty(mat);
        screenQuad.sharedMaterial = mat;
        return terminal;
    }

    /// <summary>Screen-space label beside the cursor naming the control under it, and the key help.</summary>
    static TMP_Text BuildHud()
    {
        var canvasGo = new GameObject("OperatorHud", typeof(RectTransform));
        canvasGo.layer = UiLayer;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var label = new GameObject("HoverLabel", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.gameObject.layer = UiLayer;
        label.transform.SetParent(canvasGo.transform, false);
        label.rectTransform.pivot = new Vector2(0f, 1f);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.zero;
        label.rectTransform.sizeDelta = new Vector2(420, 40);
        UseUiFont(label, 22f);
        label.color = TextGreen;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;

        var help = new GameObject("Help", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        help.gameObject.layer = UiLayer;
        help.transform.SetParent(canvasGo.transform, false);
        help.rectTransform.anchorMin = help.rectTransform.anchorMax = help.rectTransform.pivot = Vector2.zero;
        help.rectTransform.anchoredPosition = new Vector2(14, 10);
        help.rectTransform.sizeDelta = new Vector2(1500, 28);
        UseUiFont(help, 16f);
        help.color = new Color(0.42f, 0.66f, 0.48f, 0.85f);
        help.text = "[LMB] GRAB, WALK TO   [WHEEL] ADJUST   [SPACE] MONITOR   [A/D] TURN   [S] BEHIND   [Q/E] LEAN   [C] DUCK   [F] FLASHLIGHT   [ESC] PAUSE";
        help.raycastTarget = false;
        return label;
    }

    static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color? color, bool border)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        Place(rt, parent, x, y, w, h);
        if (color.HasValue)
        {
            var image = go.AddComponent<Image>();
            image.color = color.Value;
            image.raycastTarget = false;
            if (border)
            {
                var outline = go.AddComponent<Outline>();
                outline.effectColor = BorderColor;
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }
        return rt;
    }

    static TMP_FontAsset UiFont()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFontPath);
        if (font == null) Debug.LogWarning("UI font not found at " + UiFontPath);
        return font;
    }

    static void UseUiFont(TMP_Text text, float size)
    {
        var font = UiFont();
        if (font != null) { text.font = font; text.fontSharedMaterial = font.material; size *= FontScale; }
        text.fontSize = size;
    }

    static TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, float size, TextAlignmentOptions align)
    {
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        Place(text.rectTransform, parent, x, y, w, h);
        UseUiFont(text, size);
        text.alignment = align;
        text.color = TextGreen;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }

    /// <summary>Positions a rect by its top-left corner, in pixels from its parent's top-left.</summary>
    static void Place(RectTransform rt, Transform parent, float x, float y, float w, float h)
    {
        rt.SetParent(parent, false);
        rt.gameObject.layer = UiLayer;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // ---------------------------------------------------------------- controls

    static GameObject Find(Transform root, string name)
    {
        var t = root.Cast<Transform>().FirstOrDefault(c => c.name == name);
        if (t == null) Debug.LogWarning($"No {name} under {root.name}");
        return t != null ? t.gameObject : null;
    }

    /// <summary>All direct children with the name, in the order the mockup spawned them.</summary>
    static List<Transform> FindAll(Transform root, string name) => root.Cast<Transform>().Where(c => c.name == name).ToList();

    static Light Light(Transform root, string name)
    {
        var t = root.Find(name);
        return t != null ? t.GetComponent<Light>() : null;
    }

    /// <summary>A pressable part; its cap sinks a few millimetres into its housing.</summary>
    static PushButton Button(Transform part, string label, bool sinks, Vector3? offset = null)
    {
        var button = part.gameObject.AddComponent<PushButton>();
        var press = offset ?? (sinks ? -part.up * 0.008f : Vector3.zero);
        button.Configure(label, sinks || offset.HasValue ? part : null, press);
        button.ConfigureVoice(ControlVoice.Button);
        return button;
    }

    /// <summary>
    /// Stands every other subject where the mockup put the chamber's partner, turned to the security
    /// camera, gives each its motion, and hands them all to the controller; all but the partner are
    /// left switched off (the room switches on the one it loads with).
    /// </summary>
    static void AddSubjects(Room room)
    {
        var models = new Transform[SubjectCatalog.SubjectCount];
        var partner = room.Subject;
        if (partner != null)
        {
            models[(int)room.Partner] = partner;
            var b = RendererBounds(partner.gameObject);
            var spot = new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (var profile in SubjectCatalog.Subjects)
                if (profile.Id != room.Partner) models[(int)profile.Id] = PlaceSubject(profile.Id, room.Chamber, spot, room.Feed.transform.position);
        }
        foreach (var profile in SubjectCatalog.Subjects)
            if (models[(int)profile.Id] != null) AddSubjectMotion(room, models[(int)profile.Id], profile);
        room.Controller.ConfigureProtocol(room.Protocol, models);
        foreach (var model in models)
            if (model != null && model != partner) model.gameObject.SetActive(false);
        AddSubjectLamp(room);
    }

    /// <summary>The pair of lamps that light only the subject, whichever it is (see SubjectLamp).</summary>
    static void AddSubjectLamp(Room room)
    {
        var holder = new GameObject("SubjectLamp").transform;
        holder.SetParent(room.Chamber, false);
        UnityEngine.Light Spot(string name, Color color, float intensity)
        {
            var light = new GameObject(name).AddComponent<UnityEngine.Light>();
            light.transform.SetParent(holder, false);
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = 6f;
            light.spotAngle = 80f;
            light.innerSpotAngle = 50f;
            light.shadows = LightShadows.None;
            const int Mask = 1 << SubjectLamp.Layer;
            light.renderingLayerMask = Mask;
            light.GetUniversalAdditionalLightData().renderingLayers = Mask;
            return light;
        }
        var key = Spot("Key", new Color(1f, 0.96f, 0.88f), 2.6f);
        var rim = Spot("Rim", new Color(0.78f, 0.9f, 1f), 7f);
        var lamp = Light(room.Chamber, "Light_Fill") ?? Light(room.Chamber, "Light_Overhead");
        holder.gameObject.AddComponent<SubjectLamp>().Configure(room.Controller, room.Feed.transform, lamp, key, rim);
    }

    /// <summary>
    /// A subject's model standing on the floor at spot, turned to face the camera, at the size its
    /// own chamber gives it.
    /// </summary>
    static Transform PlaceSubject(SubjectId id, Transform chamber, Vector3 spot, Vector3 camera)
    {
        var d = camera - spot;
        float toCamera = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        GameObject go = null;
        switch (id)
        {
            case SubjectId.Scp939:
                // Sized by its length standing square, then turned so its head points at the camera.
                go = PlaceModel(SubjectAnimationBuilder.Scp939Fbx, "SCP-939", chamber, spot, 0f, 2.2f, true);
                var head = go != null ? FindDeep(go.transform, "Head") : null;
                var hips = go != null ? FindDeep(go.transform, "Hips") : null;
                if (head != null && hips != null)
                {
                    var front = head.position - hips.position;
                    go.transform.RotateAround(spot, Vector3.up, Mathf.DeltaAngle(Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg, toCamera));
                }
                break;
            // The baked rigs stand their own height and face +Z.
            case SubjectId.Scp049:
                go = PlaceModel(SubjectAnimationBuilder.Scp049Fbx, "SCP-049", chamber, spot, toCamera, 1.95f);
                break;
            case SubjectId.Scp650:
                go = PlaceModel(SubjectAnimationBuilder.Scp650Fbx, "Statue650", chamber, spot, toCamera, 1.67f);
                break;
            case SubjectId.Scp106:
                go = PlaceModel(SubjectAnimationBuilder.Scp106Fbx, "Scp106", chamber, spot, toCamera, 1.85f);
                break;
        }
        if (go == null) Debug.LogWarning($"Could not place {SubjectCatalog.Of(id).Designation} in {chamber.name}.");
        return go != null ? go.transform : null;
    }

    /// <summary>
    /// Has a subject move about its chamber by its mood (see SubjectMotion): how it moves, the
    /// floor it may roam (inside the walls), its size, which way the model faces.
    /// </summary>
    static void AddSubjectMotion(Room room, Transform subject, SubjectProfile profile)
    {
        if (subject == null) return;
        var style = profile.Motion;
        var floor = room.Chamber.Find("ConcreteFloor") ?? room.Chamber.Find("Floor");
        var area = floor != null ? RendererBounds(floor.gameObject) : new Bounds(subject.position, new Vector3(5f, 0f, 5f));
        area.Expand(new Vector3(-1.3f, 0f, -1.3f));

        var b = RendererBounds(subject.gameObject);
        float radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.9f, 0.3f, 0.55f);

        // Which way the model faces: every rig faces its own +Z, give or take how it was imported.
        float faceOffset = 0f;
        var animator = SubjectAnimationBuilder.Animate(subject, profile.Id);
        if (animator == null) Debug.LogWarning($"{profile.Designation} has no animations.");
        else SubjectAnimationBuilder.Stand(subject, profile.Id);
        var clips = SubjectAnimationBuilder.Measure(subject, profile.Id);

        var motion = subject.gameObject.AddComponent<SubjectMotion>();
        motion.Configure(style, room.Controller, room.Feed.transform, area, radius, faceOffset, b.size.y, animator, clips);
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    /// <summary>The strip of tape beside a control (TripoMockupKit.Tag).</summary>
    static void PairTags(Transform controlRoom)
    {
        var controls = controlRoom.GetComponentsInChildren<PanelControl>(true).Where(c => c.transform.parent == controlRoom && c.Voice != ControlVoice.Key).ToArray();
        foreach (Transform tag in controlRoom)
        {
            if (tag.name != "Label") continue;
            // A strip's tag stays: its keys leave the strip one by one.
            var own = controls.Where(c => Mathf.Abs(c.transform.position.x - tag.position.x) < 0.06f && Vector3.Distance(c.transform.position, tag.position) < 0.3f)
                .OrderBy(c => Vector3.Distance(c.transform.position, tag.position)).FirstOrDefault();
            if (own != null) own.ConfigureTag(tag);
        }
    }

    /// <summary>A knob turning about its own axis through its detents.</summary>
    static StepControl Knob(GameObject knob, string label, string[] steps, int start, float from, float to)
    {
        var control = knob.AddComponent<StepControl>();
        control.Configure(label, steps, start, false);
        control.ConfigureMotion(knob.transform, Vector3.up, from, to, Vector3.zero, Vector3.zero);
        control.ConfigureVoice(ControlVoice.Knob);
        control.ConfigureDrag(StepControl.DragStyle.Turn);
        return control;
    }

    /// <summary>
    /// How the operator's eye takes the room in: lamps bloom in the damp air, the edges of the view
    /// fall into the dark, the blacks sink a little cold, and there is film grain in it. Only the
    /// operator's camera has it: the CCTV and the hijack have their own pictures.
    /// </summary>
    static void Look(Room room)
    {
        const string path = "Assets/_Project/Materials/Office/ControlRoomLook.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        T Part<T>() where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var found)) return found;
            var part = profile.Add<T>(false);
            part.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(part, profile);
            return part;
        }
        var bloom = Part<Bloom>();
        bloom.threshold.Override(1.15f);
        bloom.intensity.Override(0.38f);
        bloom.scatter.Override(0.72f);
        bloom.tint.Override(new Color(0.94f, 1f, 0.95f));
        var edges = Part<Vignette>();
        edges.intensity.Override(0.34f);
        edges.smoothness.Override(0.5f);
        edges.color.Override(Color.black);
        var grain = Part<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Medium3);
        grain.intensity.Override(0.32f);
        grain.response.Override(0.75f);
        var tones = Part<Tonemapping>();
        tones.mode.Override(TonemappingMode.Neutral);
        var grade = Part<ColorAdjustments>();
        grade.postExposure.Override(0.12f);
        grade.contrast.Override(12f);
        grade.saturation.Override(-6f);
        var fringe = Part<ChromaticAberration>();
        fringe.intensity.Override(0.07f);
        foreach (var part in profile.components) EditorUtility.SetDirty(part);
        EditorUtility.SetDirty(profile);

        var volume = new GameObject("ControlRoomLook").AddComponent<Volume>();
        volume.transform.SetParent(room.Control, false);
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
        var data = room.Operator.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.dithering = true;
    }

    /// <summary>A valve's hand wheel, standing up with its face (-Z) to the operator, turned about its middle.</summary>
    static StepControl Wheel(GameObject wheel, string label, string[] steps, float turn)
    {
        // Its pivot is at its foot: it is hung on a hub in its middle, and the hub turns.
        var middle = BoundsOf(wheel).center;
        var hub = new GameObject(wheel.name + "Hub").transform;
        hub.SetParent(wheel.transform.parent, false);
        hub.SetPositionAndRotation(middle, wheel.transform.rotation);
        wheel.transform.SetParent(hub, true);
        // The hand finds a control by the collider on the control itself: a plate over the whole wheel,
        // which is mostly holes.
        var span = BoundsOf(wheel).size;
        float across = Mathf.Max(span.x, span.y);
        hub.gameObject.AddComponent<BoxCollider>().size = new Vector3(across, across, 0.06f) / hub.lossyScale.x;
        var control = hub.gameObject.AddComponent<StepControl>();
        control.Configure(label, steps, 0, false);
        // About the axis towards the operator, so it follows the hand; anticlockwise opens it, as a valve does.
        control.ConfigureMotion(hub, Vector3.back, 0f, -turn, Vector3.zero, Vector3.zero);
        control.ConfigureVoice(ControlVoice.Wheel);
        control.ConfigureDrag(StepControl.DragStyle.Turn);
        // Taken by the rim, low on the operator's right.
        control.ConfigureRim(across * 0.44f, -28f);
        control.SetHighlightRenderers(wheel.GetComponentsInChildren<Renderer>());
        return control;
    }

    /// <summary>
    /// A lever or toggle stick throwing fore and aft, square to the line from the operator's seat
    /// (parts on a curved desk are turned to face it): towards the operator in its first position,
    /// away in its last.
    /// </summary>
    static StepControl Flip(Transform stick, string label, string[] steps, int start, float angle)
    {
        var control = stick.gameObject.AddComponent<StepControl>();
        control.Configure(label, steps, start, true);
        var seat = GameObject.Find("OperatorCam");
        var away = seat != null ? Vector3.ProjectOnPlane(stick.position - seat.transform.position, Vector3.up).normalized : Vector3.forward;
        var axis = Quaternion.Inverse(stick.rotation) * Vector3.Cross(Vector3.up, away);
        control.ConfigureMotion(stick, axis, -angle, angle, Vector3.zero, Vector3.zero);
        control.ConfigureVoice(stick.name == "ToggleStick" ? ControlVoice.Toggle : ControlVoice.Lever);
        return control;
    }

    /// <summary>The slider knobs and their tracks, paired in the order they were placed.</summary>
    static List<(Transform knob, Transform track)> Sliders(Transform root) =>
        FindAll(root, "SliderKnob").Zip(FindAll(root, "SliderTrack"), (k, t) => (k, t)).ToList();

    /// <summary>A slider knob running along its track, nearest the operator at its first step.</summary>
    static StepControl Slider((Transform knob, Transform track) s, string label, string[] steps, int start, Color light)
    {
        var control = s.knob.gameObject.AddComponent<StepControl>();
        control.Configure(label, steps, start, false);
        float length = Depth(s.track.gameObject);
        // Offsets are in the knob's parent's space (the control room, unrotated at the origin).
        var along = s.knob.parent.InverseTransformDirection(s.track.forward) * length;
        control.ConfigureMotion(s.knob, Vector3.up, 0f, 0f, -along * 0.5f, along * 0.2f);
        control.ConfigureVoice(ControlVoice.Slider);
        GlowKit.Slider(control, s.track, light);
        return control;
    }

    /// <summary>Equal columns across a part's width, one per name (left to right as the operator sees it).</summary>
    static PushButton[] Columns(GameObject part, string[] names) => Zones(part, names, names.Length, 1);

    /// <summary>
    /// Splits a part into a grid of push zones (cols across its width, rows down its height, row 0
    /// at the top), each a trigger-free box collider on its own child named after the zone. A single
    /// row is fitted to the part's raised columns when there is one per zone (the moulded buttons
    /// aren't spread evenly over the part); otherwise the columns are equal.
    /// </summary>
    static PushButton[] Zones(GameObject part, string[] names, int cols, int rows)
    {
        var mesh = part.GetComponent<MeshFilter>().sharedMesh;
        var mb = mesh.bounds;
        var profile = rows == 1 && cols == names.Length ? DeskPartProfile.Of(mesh) : null;
        var raised = profile != null && profile.Columns.Count == cols ? profile.Columns : null;
        float spacing = mb.size.x / cols;
        if (raised != null)
            for (int c = 1; c < cols; c++)
                spacing = Mathf.Min(spacing, (raised[c].x + raised[c].y - raised[c - 1].x - raised[c - 1].y) / 2f);
        var zones = new PushButton[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            int c = i % cols, r = i / cols;
            var go = new GameObject("Zone_" + names[i]);
            go.transform.SetParent(part.transform, false);
            var box = go.AddComponent<BoxCollider>();
            var size = new Vector3(spacing, mb.size.y / rows, mb.size.z);
            float x = raised != null ? (raised[c].x + raised[c].y) / 2f : mb.min.x + size.x * (c + 0.5f);
            box.center = new Vector3(x, mb.max.y - size.y * (r + 0.5f), mb.center.z);
            box.size = new Vector3(size.x * 0.96f, size.y * 0.96f, size.z * 1.02f);
            var button = go.AddComponent<PushButton>();
            button.Configure(names[i], null, Vector3.zero);
            button.ConfigureVoice(ControlVoice.Key);
            button.SetHighlightRenderers();
            zones[i] = button;
        }
        return zones;
    }

    /// <summary>Lets the dials in the desk's face (ControlKit.Instruments) read the experiment.</summary>
    static void AddGauges(Room room)
    {
        var desk = Find(room.Control, "Desk").transform;
        for (int i = 0; desk.Find("PanelGauge_" + i) is Transform gauge && gauge != null; i++)
            gauge.gameObject.AddComponent<NeedleGauge>().Configure(room.Controller, i, gauge.Find("Needle"));
    }

    /// <summary>The keys of a block set down by TripoMockupKit.PlaceKeys, one per name; each sinks into its frame.</summary>
    static PushButton[] Keys(Transform root, string block, string[] names) => names.Select((name, i) =>
    {
        var key = Button(Find(root, $"{block}_{i}").transform, name, true);
        // The frame stays, with an empty well in it, where a key is not fitted.
        key.ConfigureMounts();
        key.ConfigureVoice(ControlVoice.Key);
        GlowKit.Key(key, Find(root, block).transform);
        return key;
    }).ToArray();

    /// <summary>A block of keys of which one is selected, and lit.</summary>
    static ZoneSelector KeySelector(Transform root, string block, string title, string[] names) => Selector(Find(root, block), title, names, Keys(root, block, names));

    /// <summary>A selector over the zones of a part, or over parts of their own.</summary>
    static ZoneSelector Selector(GameObject host, string title, string[] names, PushButton[] zones)
    {
        var selector = host.AddComponent<ZoneSelector>();
        selector.Configure(title, zones, names);
        return selector;
    }

    static void SetField(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
