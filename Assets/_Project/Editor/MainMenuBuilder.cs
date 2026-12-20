using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Generates the main menu (an experiment scheduler in the CRT terminal style) and makes it the
/// first scene in the build. Each chamber's preview is a still from that room's security camera,
/// so build the experiment rooms first. Tools → Experiments → Build Main Menu.
/// </summary>
public static class MainMenuBuilder
{
    const string MenuScene = "Assets/_Project/Scenes/MainMenu.unity";
    const string GeneratedDir = "Assets/_Project/Scenes/Experiments/Generated";
    const string RoomDir = "Assets/_Project/Scenes/Experiments";
    const string FontPath = "Assets/_Project/Fonts/VT323/VT323 SDF.asset";
    const int UiLayer = 5;

    static readonly Color Background = new Color(0.008f, 0.014f, 0.011f);
    static readonly Color PanelColor = new Color(0.015f, 0.035f, 0.025f, 0.9f);
    static readonly Color Border = new Color(0.25f, 0.45f, 0.3f, 0.9f);
    static readonly Color Green = new Color(0.72f, 0.97f, 0.76f);
    static readonly Color Dim = new Color(0.42f, 0.66f, 0.48f);

    struct Chamber
    {
        public string Id, Scene, Cam, Name, Subject, Nickname, ObjectClass, Experiment, Summary;
    }

    static readonly Chamber[] Chambers =
    {
        new Chamber
        {
            Id = "939", Scene = "Experiment_939_Thermal", Cam = "CAM 02", Name = "THERMAL EXPERIMENT CHAMBER",
            Subject = "SCP-939", Nickname = "With Many Voices", ObjectClass = "KETER", Experiment = "THERMAL CONDITIONING",
            Summary = "Hold the chamber inside a temperature profile, from cryogenics to incineration, while the pack drifts toward aggression. Humidity and pressure shape its response.",
        },
        new Chamber
        {
            Id = "049", Scene = "Experiment_049_Phonetic", Cam = "CAM 04", Name = "PHONETIC TEST CHAMBER",
            Subject = "SCP-049", Nickname = "The Plague Doctor", ObjectClass = "EUCLID", Experiment = "PHONETIC RESPONSE",
            Summary = "Broadcast phrases with a chosen inflection and carrier frequency. Find the combination it answers to without provoking it.",
        },
        new Chamber
        {
            Id = "650", Scene = "Experiment_650_Radiological", Cam = "CAM 06", Name = "RADIATION CHAMBER",
            Subject = "SCP-650", Nickname = "Startling Statue", ObjectClass = "EUCLID", Experiment = "RADIOLOGICAL EXPOSURE",
            Summary = "Sweep ultraviolet, X-ray, gamma, infrared and microwave emissions across the statue. Find what it absorbs while keeping the dose down.",
        },
        new Chamber
        {
            Id = "106", Scene = "Experiment_106_Chemical", Cam = "CAM 07", Name = "CHEMICAL EXPERIMENT CHAMBER",
            Subject = "SCP-106", Nickname = "The Old Man", ObjectClass = "KETER", Experiment = "CHEMICAL IMMERSION",
            Summary = "Inject acids, solvents and oils as gas, mist or fog. Log its reactions while keeping toxicity below seal tolerance.",
        },
    };

    [MenuItem("Tools/Experiments/Build Main Menu", priority = 20)]
    static void BuildMenuItem() => Debug.Log(Build());

    public static string Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "Cancelled.";
        Directory.CreateDirectory(GeneratedDir);
        var previews = Chambers.Select(CapturePreview).ToArray();
        var scanlines = ScanlineTexture();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("MenuCamera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 0;

        var canvasGo = new GameObject("MenuCanvas", typeof(RectTransform));
        canvasGo.layer = UiLayer;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = canvasGo.transform;

        Stretch(Panel(root, "Background", 0, 0, 0, 0, Background, false));
        Panel(root, "Frame", 40, 40, 1840, 1000, PanelColor, true);

        // Header.
        Text(root, "Title", 72, 58, 900, 60, 64, TextAlignmentOptions.TopLeft).text = "<b>SCP</b> FOUNDATION";
        var sub = Text(root, "Subtitle", 72, 122, 1200, 34, 30, TextAlignmentOptions.TopLeft);
        sub.text = "SITE-19  //  CONTAINMENT RESEARCH WING  //  EXPERIMENT SCHEDULER";
        sub.color = Dim;
        var clock = Text(root, "Clock", 1348, 64, 500, 36, 32, TextAlignmentOptions.TopRight);
        var motto = Text(root, "Motto", 1348, 104, 500, 32, 28, TextAlignmentOptions.TopRight);
        motto.text = "SECURE. CONTAIN. PROTECT.";
        motto.color = Dim;
        Rule(root, 72, 172, 1776);

        // Chamber list.
        var listTitle = Text(root, "ListTitle", 72, 200, 820, 36, 32, TextAlignmentOptions.TopLeft);
        listTitle.text = "SELECT TEST CHAMBER";
        listTitle.color = Dim;
        var entries = new MainMenu.Entry[Chambers.Length];
        for (int i = 0; i < Chambers.Length; i++)
        {
            var c = Chambers[i];
            var row = MakeRow(root, $"Row_{c.Id}", 72, 250 + i * 104, 820, 88, 42,
                $"[{i + 1}]  {c.Subject}  <size=70%><color=#{Hex(Dim)}>{c.Experiment}</color></size>");
            entries[i] = new MainMenu.Entry
            {
                scene = c.Scene, cam = c.Cam, chamber = c.Name, subject = c.Subject, nickname = c.Nickname,
                objectClass = c.ObjectClass, experiment = c.Experiment, summary = c.Summary, preview = previews[i], row = row,
            };
        }
        var research = MakeRow(root, "Row_Research", 72, 250 + Chambers.Length * 104 + 24, 820, 64, 34, "[R]  RESEARCH GRID");
        var quit = MakeRow(root, "Row_Quit", 72, 250 + Chambers.Length * 104 + 100, 820, 64, 34, "[ESC]  CLOSE TERMINAL");

        // Selected chamber: camera still and file.
        var previewFrame = Panel(root, "PreviewFrame", 940, 200, 908, 456, Color.black, true);
        var preview = new GameObject("Preview", typeof(RectTransform)).AddComponent<RawImage>();
        Place(preview.rectTransform, previewFrame, 4, 4, 900, 448);
        float crop = (4f / 3f) / (900f / 448f);
        preview.uvRect = new Rect(0f, (1f - crop) / 2f, 1f, crop);
        preview.raycastTarget = false;
        var overlay = Text(previewFrame, "Overlay", 20, 14, 860, 80, 32, TextAlignmentOptions.TopLeft);
        var rec = Text(previewFrame, "Rec", 600, 402, 286, 36, 30, TextAlignmentOptions.BottomRight);
        rec.text = "<color=#FF4A3D>*</color> REC";
        var detail = Text(root, "Detail", 940, 676, 908, 226, 32, TextAlignmentOptions.TopLeft);
        detail.textWrappingMode = TextWrappingModes.Normal;
        detail.lineSpacing = -6f;
        var prompt = Text(root, "Prompt", 940, 914, 908, 40, 34, TextAlignmentOptions.TopLeft);

        // Footer.
        Rule(root, 72, 962, 1776);
        var footer = Text(root, "Footer", 72, 978, 600, 40, 32, TextAlignmentOptions.TopLeft);
        var keys = Text(root, "Keys", 680, 982, 1168, 40, 26, TextAlignmentOptions.TopRight);
        keys.text = "[UP DOWN] SELECT   [ENTER] BEGIN   [1-4] QUICK START   [R] RESEARCH GRID   [F1] OVERRIDE   [ESC] QUIT";
        keys.color = Dim;

        // Scanlines over everything.
        var lines = new GameObject("Scanlines", typeof(RectTransform)).AddComponent<RawImage>();
        lines.rectTransform.SetParent(root, false);
        lines.gameObject.layer = UiLayer;
        Stretch(lines.rectTransform);
        lines.texture = scanlines;
        lines.uvRect = new Rect(0, 0, 1, 1080f / 3f);
        lines.color = new Color(1, 1, 1, 0.5f);
        lines.raycastTarget = false;

        var menu = canvasGo.AddComponent<MainMenu>();
        menu.Configure(entries, research, quit, preview, overlay, detail, prompt, clock, footer, lines);
        canvasGo.AddComponent<ResearchGridScreen>();
        BuildTheme();

        EditorSceneManager.SaveScene(scene, MenuScene);
        PutFirstInBuild();
        return "Saved " + MenuScene;
    }

    /// <summary>The font the code-built screens (research grid, run report, override) load from Resources.</summary>
    const string ThemePath = "Assets/_Project/Resources/FacilityUiTheme.asset";

    [MenuItem("Tools/Experiments/Build UI Theme", priority = 21)]
    public static void BuildTheme()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
        var theme = AssetDatabase.LoadAssetAtPath<FacilityUiTheme>(ThemePath);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<FacilityUiTheme>();
            AssetDatabase.CreateAsset(theme, ThemePath);
        }
        theme.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- previews

    /// <summary>Renders the room's security camera to a low-res still, graded like the CRT.</summary>
    static Texture2D CapturePreview(Chamber chamber)
    {
        var path = $"{RoomDir}/{Path.GetFileName(chamber.Scene)}.unity";
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var feed = Object.FindFirstObjectByType<CctvFeedCamera>();
        var cam = feed != null ? feed.GetComponent<Camera>() : null;
        if (cam == null) { Debug.LogWarning("No security camera in " + path); return null; }

        var rt = new RenderTexture(320, 240, 24) { filterMode = FilterMode.Point };
        var previousTarget = cam.targetTexture;
        cam.targetTexture = rt;
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();
        cam.targetTexture = previousTarget;

        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var image = new Texture2D(320, 240, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 320, 240), 0, 0);
        RenderTexture.active = previous;
        rt.Release();
        Object.DestroyImmediate(rt);

        // Desaturate and lift toward green, as the terminal's CRT shader does.
        var pixels = image.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            float luma = p.r * 0.299f + p.g * 0.587f + p.b * 0.114f;
            var graded = Color.Lerp(new Color(luma, luma, luma), p, 0.5f) * 1.3f;
            pixels[i] = new Color(graded.r * 0.85f, graded.g, graded.b * 0.88f);
        }
        image.SetPixels(pixels);
        image.Apply();

        var pngPath = $"{GeneratedDir}/MenuPreview_{chamber.Id}.png";
        File.WriteAllBytes(pngPath, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        return ImportPixelTexture(pngPath, TextureWrapMode.Clamp);
    }

    static Texture2D ScanlineTexture()
    {
        var path = $"{GeneratedDir}/MenuScanlines.png";
        var tex = new Texture2D(1, 3, TextureFormat.RGBA32, false);
        tex.SetPixels(new[] { new Color(0, 0, 0, 0.55f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f) });
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return ImportPixelTexture(path, TextureWrapMode.Repeat);
    }

    static Texture2D ImportPixelTexture(string path, TextureWrapMode wrap)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.wrapMode = wrap;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------------------------------------------------------------- layout helpers

    static MainMenu.Row MakeRow(Transform root, string name, float x, float y, float w, float h, float size, string label)
    {
        var back = Panel(root, name, x, y, w, h, PanelColor, true);
        var text = Text(back, "Label", 24, 0, w - 48, h, size, TextAlignmentOptions.Left);
        text.text = label;
        return new MainMenu.Row { rect = back, back = back.GetComponent<Image>(), text = text, label = label };
    }

    static void Rule(Transform root, float x, float y, float w)
    {
        Panel(root, "Rule", x, y, w, 2, Border, false);
    }

    static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color color, bool border)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        Place(rt, parent, x, y, w, h);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (border)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Border;
            outline.effectDistance = new Vector2(2f, -2f);
        }
        return rt;
    }

    static TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, float size, TextAlignmentOptions align)
    {
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        Place(text.rectTransform, parent, x, y, w, h);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font != null) { text.font = font; text.fontSharedMaterial = font.material; }
        text.fontSize = size;
        text.alignment = align;
        text.color = Green;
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

    static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

    static void PutFirstInBuild()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != MenuScene).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(MenuScene, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
