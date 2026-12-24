using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Generates the main menu, a room with a television, a case board and a mainframe (MenuRoomBuilder), and makes it the
/// first scene in the build. The still of each pairing that hangs on the board is from its chamber's security camera
/// with that subject switched on, so build the experiment rooms first. Tools → Experiments → Build Main Menu.
/// The SCP file is built with it (ScpFileBuilder), since its test logs show the same stills.
/// </summary>
public static class MainMenuBuilder
{
    const string MenuScene = "Assets/_Project/Scenes/MainMenu.unity";
    const string GeneratedDir = "Assets/_Project/Scenes/Experiments/Generated";
    const string RoomDir = "Assets/_Project/Scenes/Experiments";
    const string FontPath = "Assets/_Project/Fonts/VT323/VT323 SDF.asset";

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
        // After the file's fonts, which it gives their accents.
        SettingsAssetBuilder.Build();
        BuildTheme();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        MenuRoomBuilder.Build(AssetDatabase.LoadAssetAtPath<ScpFileTheme>("Assets/_Project/Resources/ScpFileTheme.asset"), Previews());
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

    static void PutFirstInBuild()
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.path != MenuScene).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(MenuScene, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
