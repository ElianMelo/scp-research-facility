using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static TripoMockupKit;

/// <summary>
/// Builds the playable experiment rooms from the Tripo mockup layouts: each room's mockup is
/// built into Scenes/Experiments, then given the control terminal on the CRT (security feed
/// overlay, log, subject file, readout, drawn through the CRT shader), working desk controls,
/// the room's experiment controller and the operator's interaction. Rebuild after changing a
/// mockup layout; hand edits to these scenes are overwritten.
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
        Scp939Controller();
        var path = Prepare(ExperimentSceneSwitcher.Scenes[0]);
        var report = TripoThermalMockup.Build(path);
        var room = new Room("939", "ControlRoom", "TestChamber_939", "ChamberCam");

        var strip = Find(room.Control, "ButtonStrip");
        var profiles = Selector(strip, "PROFILE", ThermalExperiment.ProfileNames, Columns(strip, ThermalExperiment.ProfileNames));
        var caps = FindAll(room.Control, "ButtonCap");
        var cold = Button(caps[0], "COLD INJECTION", true);
        var hot = Button(caps[1], "HEAT INJECTION", true);
        var power = Knob(Find(room.Control, "Knob"), "THERMAL POWER", ThermalExperiment.PowerSteps, 2, -120f, 120f);
        var sliders = Sliders(room.Control);
        var humidity = Slider(sliders[0], "HUMIDITY", ThermalExperiment.HumiditySteps, 2);
        var pressure = Slider(sliders[1], "PRESSURE", ThermalExperiment.PressureSteps, 4);
        var lever = Flip(Find(room.Control, "LeverHandle").transform, "EXPERIMENT", new[] { "STANDBY", "RUNNING" }, 0, 28f, null);
        var sticks = FindAll(room.Control, "ToggleStick");
        var rec = Flip(sticks[0], "DATA RECORDING", new[] { "OFF", "ON" }, 1, 25f, new Color(1f, 0.2f, 0.15f));
        var lights = Flip(sticks[1], "CHAMBER LIGHTS", new[] { "OFF", "ON" }, 1, 25f, new Color(1f, 0.75f, 0.3f));
        var vent = Flip(sticks[2], "EMERGENCY VENT", new[] { "CLOSED", "OPEN" }, 0, 25f, new Color(1f, 0.2f, 0.15f));

        var experiment = room.Experiment<ThermalExperiment>(Find(room.Chamber, "SCP-939"));
        experiment.ConfigureIdentity("CAM 02", "THERMAL EXPERIMENT CHAMBER", "SCP-939", "With Many Voices", "KETER",
            "THERMAL CONDITIONING", "T",
            "Pack predators with no eyes, hunting by sound and mimicking human voices. Highly sensitive to environmental change: heat makes it aggressive.");
        experiment.ConfigureControls(profiles, cold, hot, power, humidity, pressure, lever, rec, lights, vent);
        var mist = Fog(room.Chamber, "Mist", room.Chamber.position + new Vector3(0, 0.6f, 0.4f), new Vector3(5.5f, 0.8f, 5.5f));
        experiment.ConfigureChamber(Light(room.Chamber, "Light_TubeCold"), Light(room.Chamber, "Light_HeatLamp"), Light(room.Chamber, "Light_Fill"), mist);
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
        var phrases = Selector(phraseRoot.gameObject, "PHRASE", PhoneticExperiment.Phrases.Select(p => $"\"{p}\"").ToArray(), cartridges, Vector3.up * 0.03f);

        var eq = Find(room.Control, "Equalizer");
        var emotions = Selector(eq, "INFLECTION", PhoneticExperiment.Emotions, Columns(eq, PhoneticExperiment.Emotions));
        var frequency = Knob(Find(room.Control, "Knob"), "CARRIER FREQUENCY", PhoneticExperiment.Frequencies, 2, -135f, 135f);
        var ptt = Find(room.Control, "PttBox");
        var pttZones = Zones(ptt, new[] { "TRANSMIT", "END SESSION" }, 1, 2);

        var experiment = room.Experiment<PhoneticExperiment>(Find(room.Chamber, "SCP-049"));
        experiment.ConfigureIdentity("CAM 04", "PHONETIC TEST CHAMBER", "SCP-049", "The Plague Doctor", "EUCLID",
            "PHONETIC RESPONSE", "PH",
            "Humanoid resembling a medieval plague doctor. Intelligent and conversational; believes it can cure a \"Pestilence\" only it perceives. Avoid physical contact.");
        experiment.ConfigureControls(phrases, emotions, frequency, pttZones[0], pttZones[1]);

        var speakerHost = Find(room.Control, "MonitorSpeaker") ?? room.Control.gameObject;
        var speaker = speakerHost.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0.5f;
        speaker.volume = 0.6f;
        experiment.ConfigureChamber(speaker, Light(room.Chamber, "Light_ExamLamp"));
        return Finish(room, path, report);
    }

    public static string BuildRadiological()
    {
        var path = Prepare(ExperimentSceneSwitcher.Scenes[2]);
        var report = TripoRadiologicalMockup.Build(path);
        var room = new Room("650", "ControlRoom", "TestChamber_650", "Chamber650Cam");

        var strip = Find(room.Control, "ButtonStrip");
        var emissions = Selector(strip, "EMISSION", RadiologicalExperiment.Emissions, Columns(strip, RadiologicalExperiment.Emissions));
        var tuningSteps = Enumerable.Range(0, RadiologicalExperiment.TuningSteps).Select(i => $"{i * 100 / (RadiologicalExperiment.TuningSteps - 1)} %").ToArray();
        var tuning = Fixed(Find(room.Control, "WavelengthPanel"), "TUNING", tuningSteps, RadiologicalExperiment.TuningSteps / 2, false, null, StepControl.DragStyle.Horizontal);
        var intensity = Fixed(Find(room.Control, "Joystick"), "INTENSITY", RadiologicalExperiment.Intensities, 0, false, null, StepControl.DragStyle.Vertical);
        var key = Fixed(Find(room.Control, "KeySwitch"), "EMITTERS", RadiologicalExperiment.KeyPositions, 0, false, new Color(1f, 0.15f, 0.1f), StepControl.DragStyle.Turn);
        var burst = Button(Find(room.Control, "GuardedSwitch").transform, "BURST", false);

        var experiment = room.Experiment<RadiologicalExperiment>(Find(room.Chamber, "Statue650"));
        experiment.ConfigureIdentity("CAM 06", "RADIATION CHAMBER", "SCP-650", "Startling Statue", "EUCLID",
            "RADIOLOGICAL EXPOSURE", "RAD",
            "Black humanoid statue that relocates behind observers when unwatched. Absorbs radiant energy at unknown frequencies. Keep the camera on it.");
        experiment.ConfigureControls(emissions, tuning, intensity, key, burst);
        experiment.ConfigureChamber(Light(room.Chamber, "Light_Uv"), Light(room.Chamber, "Light_Ir"), Light(room.Chamber, "Light_Beacon"));
        return Finish(room, path, report);
    }

    public static string BuildChemical()
    {
        var path = Prepare(ExperimentSceneSwitcher.Scenes[3]);
        var report = TripoChemicalMockup.Build(path);
        var room = new Room("106", "ControlRoom", "TestChamber_106", "Chamber106Cam");

        var selectorPart = Find(room.Control, "MixSelector");
        var agents = Selector(selectorPart, "AGENT", ChemicalExperiment.AgentNames, Columns(selectorPart, ChemicalExperiment.AgentNames));
        var mode = Knob(Find(room.Control, "Knob"), "INJECTION MODE", ChemicalExperiment.Modes, 0, -60f, 60f);
        var sliders = Sliders(room.Control);
        var dispersion = Slider(sliders[0], "DISPERSION", ChemicalExperiment.DispersionSteps, 2);
        var flow = Slider(sliders[1], "FLOW", ChemicalExperiment.FlowSteps, 2);
        var strip = Zones(Find(room.Control, "ButtonStrip"), ChemicalExperiment.StripButtons, ChemicalExperiment.StripButtons.Length, 1);
        var purge = Button(Find(room.Control, "PurgeBox").transform, "PURGE CHAMBER", false);

        var experiment = room.Experiment<ChemicalExperiment>(Find(room.Chamber, "Scp106"));
        experiment.ConfigureIdentity("CAM 07", "CHEMICAL EXPERIMENT CHAMBER", "SCP-106", "The Old Man", "KETER",
            "CHEMICAL IMMERSION", "CHM",
            "Elderly humanoid that corrodes all matter it touches and passes through solid walls. Responses to chemical agents vary. Keep toxicity below seal tolerance.");
        experiment.ConfigureControls(agents, mode, dispersion, flow, strip, purge);
        var gas = Fog(room.Chamber, "Gas", room.Chamber.position + new Vector3(0, 1.2f, 0.5f), new Vector3(4.5f, 2f, 4.5f));
        experiment.ConfigureChamber(gas, Light(room.Chamber, "Light_Gas"));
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

        public T Experiment<T>(GameObject subject) where T : ExperimentController
        {
            var go = new GameObject("Experiment");
            var e = go.AddComponent<T>();
            experiment = e;
            Subject = subject != null ? subject.transform : null;
            return e;
        }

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

        room.Terminal = BuildTerminal(room);
        room.Controller.ConfigureScene(room.Terminal, room.Subject, room.FeedClock);
        AddSubjectMotion(room);

        var op = room.Operator;
        op.cullingMask &= ~(1 << UiLayer);
        op.gameObject.AddComponent<AudioListener>();
        var interaction = op.gameObject.AddComponent<OperatorInteraction>();
        SetField(interaction, "hoverLabel", BuildHud());
        SetField(interaction, "monitorScreen", room.Control.Find("Screen_Feed"));
        op.gameObject.AddComponent<ExperimentSceneSwitcher>();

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
        help.rectTransform.sizeDelta = new Vector2(900, 24);
        help.rectTransform.sizeDelta = new Vector2(1200, 28);
        UseUiFont(help, 16f);
        help.color = new Color(0.42f, 0.66f, 0.48f, 0.85f);
        help.text = "[HOLD LMB] PRESS / GRAB    [MOVE] DRAG OR TURN    [WHEEL] FINE ADJUST    [SPACE] MONITOR    [1-4] ROOM    [ESC] MENU";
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
        return button;
    }

    const string Scp939Fbx = "Assets/_Project/Models/SCP 939/SCP_939.fbx";
    static readonly string[] Scp939States = { "Idle", "Walking", "Running", "Sleeping", "Attack1", "Attack2" };

    /// <summary>
    /// SCP-939's animations: the FBX holds the rig's takes, but its import made no usable clips.
    /// Imports the ones SubjectMotion plays (generic rig, attacks play once, the rest loop) and
    /// builds a controller with a state for each, named as SubjectMotion plays them.
    /// </summary>
    static AnimatorController Scp939Controller()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(Scp939Fbx);
        var clips = new List<ModelImporterClipAnimation>();
        foreach (var state in Scp939States)
        {
            var take = importer.importedTakeInfos.FirstOrDefault(t => t.name == "939_Rig|939_" + state);
            if (string.IsNullOrEmpty(take.name)) continue;
            clips.Add(new ModelImporterClipAnimation
            {
                name = "939_" + state,
                takeName = take.name,
                firstFrame = 0,
                lastFrame = Mathf.Round((take.stopTime - take.startTime) * take.sampleRate),
                loopTime = !state.StartsWith("Attack"),
                keepOriginalPositionXZ = true,
                keepOriginalPositionY = true,
                keepOriginalOrientation = true,
            });
        }
        bool same = importer.animationType == ModelImporterAnimationType.Generic &&
            importer.clipAnimations.Select(c => c.name).SequenceEqual(clips.Select(c => c.name));
        if (!same)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.clipAnimations = clips.ToArray();
            importer.SaveAndReimport();
        }

        var byName = AssetDatabase.LoadAllAssetsAtPath(Scp939Fbx).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
        var path = $"{GeneratedDir}/Scp939.controller";
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        foreach (var state in Scp939States)
        {
            if (!byName.TryGetValue("939_" + state, out var clip)) continue;
            var s = machine.AddState(state);
            s.motion = clip;
            if (state == "Idle") machine.defaultState = s;
        }
        return controller;
    }

    /// <summary>
    /// Has the subject move about its chamber by its mood (see SubjectMotion): how it moves, the
    /// floor it may roam (inside the walls), its size, which way the model faces.
    /// </summary>
    static void AddSubjectMotion(Room room)
    {
        var subject = room.Subject;
        if (subject == null) return;
        var style = room.Id switch
        {
            "939" => SubjectMotion.Style.Prowler,
            "049" => SubjectMotion.Style.Walker,
            "650" => SubjectMotion.Style.Statue,
            _ => SubjectMotion.Style.Phaser,
        };
        var floor = room.Chamber.Find("ConcreteFloor") ?? room.Chamber.Find("Floor");
        var area = floor != null ? RendererBounds(floor.gameObject) : new Bounds(subject.position, new Vector3(5f, 0f, 5f));
        area.Expand(new Vector3(-1.3f, 0f, -1.3f));

        var b = RendererBounds(subject.gameObject);
        float radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.9f, 0.3f, 0.55f);

        // Which way the model faces: from its head for a rigged body, else the mockup turned it to the camera.
        float yaw = subject.eulerAngles.y;
        float faceOffset;
        var head = FindDeep(subject, "Head");
        var hips = FindDeep(subject, "Hips");
        if (head != null && hips != null)
        {
            var front = head.position - hips.position;
            faceOffset = Mathf.DeltaAngle(Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg, yaw);
        }
        else
        {
            var toCamera = room.Feed.transform.position - subject.position;
            faceOffset = Mathf.DeltaAngle(Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg, yaw);
        }

        Animator animator = null;
        if (style == SubjectMotion.Style.Prowler)
        {
            animator = subject.GetComponent<Animator>();
            if (animator == null) animator = subject.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{GeneratedDir}/Scp939.controller");
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Scp939Fbx).OfType<Avatar>().FirstOrDefault();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
        }

        var motion = subject.gameObject.AddComponent<SubjectMotion>();
        motion.Configure(style, room.Controller, room.Feed.transform, area, radius, faceOffset, b.size.y, animator);
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    /// <summary>A knob turning about its own axis through its detents.</summary>
    static StepControl Knob(GameObject knob, string label, string[] steps, int start, float from, float to)
    {
        var control = knob.AddComponent<StepControl>();
        control.Configure(label, steps, start, false);
        control.ConfigureMotion(knob.transform, Vector3.up, from, to, Vector3.zero, Vector3.zero);
        control.ConfigureDrag(StepControl.DragStyle.Turn);
        return control;
    }

    /// <summary>
    /// A lever or toggle stick throwing fore and aft, square to the line from the operator's seat
    /// (parts on a curved desk are turned to face it): towards the operator in its first position,
    /// away in its last. A lamp beside it lights when it is on.
    /// </summary>
    static StepControl Flip(Transform stick, string label, string[] steps, int start, float angle, Color? lampColor)
    {
        var control = stick.gameObject.AddComponent<StepControl>();
        control.Configure(label, steps, start, true);
        var seat = GameObject.Find("OperatorCam");
        var away = seat != null ? Vector3.ProjectOnPlane(stick.position - seat.transform.position, Vector3.up).normalized : Vector3.forward;
        var axis = Quaternion.Inverse(stick.rotation) * Vector3.Cross(Vector3.up, away);
        control.ConfigureMotion(stick, axis, -angle, angle, Vector3.zero, Vector3.zero);
        if (lampColor.HasValue)
            control.ConfigureLamp(Lamp(stick.parent, stick.name + "_Lamp", stick.position + Vector3.up * 0.05f + Vector3.back * 0.03f, lampColor.Value), 0.12f);
        return control;
    }

    /// <summary>
    /// A control whose part doesn't move (a panel, a joystick housing): its state shows on the
    /// terminal. style says how the hand drags it.
    /// </summary>
    static StepControl Fixed(GameObject part, string label, string[] steps, int start, bool wrap, Color? lampColor, StepControl.DragStyle style)
    {
        var control = part.AddComponent<StepControl>();
        control.Configure(label, steps, start, wrap);
        control.ConfigureMotion(part.transform, Vector3.up, 0f, 0f, Vector3.zero, Vector3.zero);
        control.ConfigureDrag(style);
        if (lampColor.HasValue)
        {
            var b = BoundsOf(part);
            control.ConfigureLamp(Lamp(part.transform.parent, part.name + "_Lamp", b.center + Vector3.up * (b.extents.y + 0.03f), lampColor.Value), 0.15f);
        }
        return control;
    }

    /// <summary>The slider knobs and their tracks, paired in the order they were placed.</summary>
    static List<(Transform knob, Transform track)> Sliders(Transform root) =>
        FindAll(root, "SliderKnob").Zip(FindAll(root, "SliderTrack"), (k, t) => (k, t)).ToList();

    /// <summary>A slider knob running along its track, nearest the operator at its first step.</summary>
    static StepControl Slider((Transform knob, Transform track) s, string label, string[] steps, int start)
    {
        var control = s.knob.gameObject.AddComponent<StepControl>();
        control.Configure(label, steps, start, false);
        float length = Depth(s.track.gameObject);
        // Offsets are in the knob's parent's space (the control room, unrotated at the origin).
        var along = s.knob.parent.InverseTransformDirection(s.track.forward) * length;
        control.ConfigureMotion(s.knob, Vector3.up, 0f, 0f, -along * 0.5f, along * 0.2f);
        return control;
    }

    /// <summary>Equal columns across a part's width, one per name (left to right as the operator sees it).</summary>
    static PushButton[] Columns(GameObject part, string[] names) => Zones(part, names, names.Length, 1);

    /// <summary>
    /// Splits a part into a grid of push zones (cols across its width, rows down its height, row 0
    /// at the top), each a trigger-free box collider on its own child named after the zone.
    /// </summary>
    static PushButton[] Zones(GameObject part, string[] names, int cols, int rows)
    {
        var mb = part.GetComponent<MeshFilter>().sharedMesh.bounds;
        var zones = new PushButton[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            int c = i % cols, r = i / cols;
            var go = new GameObject("Zone_" + names[i]);
            go.transform.SetParent(part.transform, false);
            var box = go.AddComponent<BoxCollider>();
            var size = new Vector3(mb.size.x / cols, mb.size.y / rows, mb.size.z);
            box.center = new Vector3(mb.min.x + size.x * (c + 0.5f), mb.max.y - size.y * (r + 0.5f), mb.center.z);
            box.size = new Vector3(size.x * 0.96f, size.y * 0.96f, size.z * 1.02f);
            var button = go.AddComponent<PushButton>();
            button.Configure(names[i], null, Vector3.zero);
            button.SetHighlightRenderers();
            zones[i] = button;
        }
        return zones;
    }

    /// <summary>
    /// A selector over the zones of a part, with a small lamp sitting on the selected zone's
    /// front face. offset overrides where the lamp sits relative to the zone's centre.
    /// </summary>
    static ZoneSelector Selector(GameObject host, string title, string[] names, PushButton[] zones, Vector3? offset = null)
    {
        var selector = host.AddComponent<ZoneSelector>();
        var part = zones[0].transform.parent != null && zones[0].GetComponent<MeshFilter>() == null ? zones[0].transform.parent : zones[0].transform;
        var front = part.TransformDirection(Vector3.back).normalized * (Depth(part.gameObject) / 2f + 0.008f);
        var lamp = Lamp(host.transform.parent != null ? host.transform.parent : host.transform, title + "_Lamp", Vector3.zero, new Color(0.45f, 1f, 0.5f), true);
        selector.Configure(title, zones, names, lamp, offset ?? front);
        return selector;
    }

    /// <summary>A small glowing bead with a faint light, as an indicator lamp.</summary>
    static Light Lamp(Transform parent, string name, Vector3 position, Color color) => Lamp(parent, name, position, color, false).GetComponent<Light>();

    static Transform Lamp(Transform parent, string name, Vector3 position, Color color, bool bead)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        if (bead)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.name = "Bead";
            sphere.transform.SetParent(go.transform, false);
            sphere.transform.localScale = Vector3.one * 0.014f;
            sphere.GetComponent<Renderer>().sharedMaterial = LampMaterial(color);
        }
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = bead ? 0.07f : 0.12f;
        light.intensity = bead ? 0.25f : 0f;
        light.shadows = LightShadows.None;
        return go.transform;
    }

    static Material LampMaterial(Color color)
    {
        var path = $"{GeneratedDir}/Experiment_Lamp.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color * 1.6f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>A soft mist/gas volume; the experiment sets its rate and colour.</summary>
    static ParticleSystem Fog(Transform parent, string name, Vector3 position, Vector3 box)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 1f, 1f, 0.25f);
        main.maxParticles = 400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = box;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = FogMaterial();
        renderer.sortMode = ParticleSystemSortMode.Distance;
        return ps;
    }

    static Material FogMaterial()
    {
        var path = $"{GeneratedDir}/Experiment_Fog.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var source = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        mat = new Material(source);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void SetField(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
