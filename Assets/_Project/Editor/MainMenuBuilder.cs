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
/// Generates the main menu (an experiment scheduler in the CRT terminal style: a subject column, a
/// protocol column, the cross-test record) and makes it the first scene in the build. Each pairing's
/// preview is a still from its chamber's security camera with that subject switched on, so build the
/// experiment rooms first. Tools → Experiments → Build Main Menu. The SCP file is built with it
/// (ScpFileBuilder), since its test logs show the same stills.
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

    [MenuItem("Tools/Experiments/Build Main Menu", priority = 20)]
    static void BuildMenuItem() => Debug.Log(Build());

    /// <summary>The menu from the stills there are, without opening the four rooms.</summary>
    [MenuItem("Tools/Experiments/Build Main Menu (Keep Stills)", priority = 20)]
    static void BuildQuick() => Debug.Log(Build(false));

    public static string Build(bool capture = true)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "Cancelled.";
        Directory.CreateDirectory(GeneratedDir);
        var previews = capture ? CapturePreviews() : Previews();
        ScpFileBuilder.Build(previews, capture);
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

        // Subject and protocol columns (labels are painted by MainMenu from the catalog).
        const float columnWidth = 404f, rowTop = 246f, rowStep = 82f, rowHeight = 70f;
        var subjectTitle = Text(root, "SubjectTitle", 72, 200, columnWidth, 36, 32, TextAlignmentOptions.TopLeft);
        subjectTitle.text = "SUBJECT";
        subjectTitle.color = Dim;
        var protocolTitle = Text(root, "ProtocolTitle", 72 + columnWidth + 12, 200, columnWidth, 36, 32, TextAlignmentOptions.TopLeft);
        protocolTitle.text = "PROTOCOL";
        protocolTitle.color = Dim;
        var subjects = SubjectCatalog.Subjects.Select((sub, i) =>
            MakeRow(root, $"Row_Subject_{sub.Code}", 72, rowTop + i * rowStep, columnWidth, rowHeight, 36, sub.Designation)).ToArray();
        var protocols = SubjectCatalog.Protocols.Select((pro, i) =>
            MakeRow(root, $"Row_Protocol_{pro.Id}", 72 + columnWidth + 12, rowTop + i * rowStep, columnWidth, rowHeight, 36, pro.Short)).ToArray();
        float below = rowTop + SubjectCatalog.SubjectCount * rowStep + 10;
        var research = MakeRow(root, "Row_Research", 72, below, columnWidth, 58, 32, "[R]  RESEARCH GRID");
        var files = MakeRow(root, "Row_Files", 72 + columnWidth + 12, below, columnWidth, 58, 32, "[F]  SCP FILES");
        var quit = MakeRow(root, "Row_Quit", 72, below + 68, 820, 58, 32, "[ESC]  CLOSE TERMINAL");

        // The cross-test record: sessions on file for every pairing.
        var matrix = Text(root, "CrossTest", 72, below + 146, 820, 200, 27, TextAlignmentOptions.TopLeft);
        matrix.lineSpacing = -4f;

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
        keys.text = "[ARROWS] SELECT   [ENTER] PICK / BEGIN   [Q E] SUBJECT   [1-4] BEGIN PROTOCOL   [R] GRID   [F] FILES   [F1] OVERRIDE   [ESC] QUIT";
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
        menu.Configure(subjects, protocols, previews, research, files, quit, preview, overlay, detail, prompt, matrix, clock, footer, lines);
        canvasGo.AddComponent<ResearchGridScreen>();
        canvasGo.AddComponent<ScpFileScreen>();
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

    /// <summary>The stills captured last.</summary>
    public static Texture[] Previews()
    {
        var stills = new Texture[SubjectCatalog.ProtocolCount * SubjectCatalog.SubjectCount];
        foreach (var protocol in SubjectCatalog.Protocols)
            foreach (var subject in SubjectCatalog.Subjects)
                stills[(int)protocol.Id * SubjectCatalog.SubjectCount + (int)subject.Id] =
                    AssetDatabase.LoadAssetAtPath<Texture2D>($"{GeneratedDir}/MenuPreview_{protocol.Id}_{subject.Code}.png");
        return stills;
    }

    /// <summary>
    /// A still of every pairing, protocol × 4 + subject: each chamber's security camera with one
    /// subject at a time switched on (the scene is reopened, not saved).
    /// </summary>
    static Texture[] CapturePreviews()
    {
        // Stills from before subjects were paired, one per chamber.
        foreach (var id in new[] { "939", "049", "650", "106" }) AssetDatabase.DeleteAsset($"{GeneratedDir}/MenuPreview_{id}.png");
        var stills = new Texture[SubjectCatalog.ProtocolCount * SubjectCatalog.SubjectCount];
        foreach (var protocol in SubjectCatalog.Protocols)
        {
            var path = $"{RoomDir}/{protocol.Scene}.unity";
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var experiment = Object.FindFirstObjectByType<ExperimentController>();
            var feed = Object.FindFirstObjectByType<CctvFeedCamera>();
            var cam = feed != null ? feed.GetComponent<Camera>() : null;
            if (cam == null || experiment == null) { Debug.LogWarning("No security camera or experiment in " + path); continue; }
            var models = experiment.SubjectModels;
            var lamp = Object.FindFirstObjectByType<SubjectLamp>();
            foreach (var subject in SubjectCatalog.Subjects)
            {
                int i = (int)subject.Id;
                if (i >= models.Count || models[i] == null) continue;
                for (int k = 0; k < models.Count; k++)
                    if (models[k] != null) models[k].gameObject.SetActive(k == i);
                if (lamp != null) lamp.Pose(models[i], subject);
                stills[(int)protocol.Id * SubjectCatalog.SubjectCount + i] = CapturePreview(cam, $"{protocol.Id}_{subject.Code}");
            }
        }
        return stills;
    }

    /// <summary>Renders a security camera to a low-res still, graded like the CRT.</summary>
    static Texture2D CapturePreview(Camera cam, string name)
    {
        const int wide = TripoMockupKit.FeedWidth, high = TripoMockupKit.FeedHeight;
        var rt = new RenderTexture(wide, high, 24) { filterMode = FilterMode.Point };
        var previousTarget = cam.targetTexture;
        cam.targetTexture = rt;
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        else cam.Render();
        cam.targetTexture = previousTarget;

        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var image = new Texture2D(wide, high, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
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

        var pngPath = $"{GeneratedDir}/MenuPreview_{name}.png";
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
