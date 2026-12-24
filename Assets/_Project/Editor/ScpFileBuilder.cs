using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Puts together what the SCP file (ScpFileScreen) is made of: the import settings of its pictures,
/// its three fonts, a black and white photograph of every subject, taken in its own chamber, and the
/// theme in Resources that holds them. Tools → Experiments → Build SCP File; the main menu's builder
/// calls it too. The pictures themselves are cut from photographs and scans by Tools/ScpFile/make_file.py.
/// </summary>
public static class ScpFileBuilder
{
    const string Art = "Assets/_Project/Textures/ScpFile";
    const string Fonts = "Assets/_Project/Fonts/ScpFile";
    const string RoomDir = "Assets/_Project/Scenes/Experiments";
    const string ThemePath = "Assets/_Project/Resources/ScpFileTheme.asset";
    const int PhotoWidth = 392, PhotoHeight = 476;

    [MenuItem("Tools/Experiments/Build SCP File", priority = 22)]
    static void BuildMenuItem()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log(Build(MainMenuBuilder.Previews(), true));
    }

    /// <summary>Makes the theme. Photographs are only taken anew when asked for, or missing; that opens the rooms.</summary>
    public static string Build(Texture[] stills, bool photographs)
    {
        Directory.CreateDirectory(Art);
        Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
        var theme = AssetDatabase.LoadAssetAtPath<ScpFileTheme>(ThemePath);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<ScpFileTheme>();
            AssetDatabase.CreateAsset(theme, ThemePath);
        }
        theme.typewriter = MakeFont("SpecialElite-Regular");
        theme.heavy = MakeFont("Oswald-Bold");
        theme.hand = MakeFont("IndieFlower-Regular");
        theme.papers = Enumerable.Range(0, 3).Select(i => Import("Paper_" + i)).ToArray();
        theme.folder = Import("Folder");
        theme.tab = Import("Tab");
        theme.desk = Import("Desk");
        theme.emblem = Import("Emblem");
        theme.barcode = Import("Barcode");
        theme.hazard = Import("Hazard", TextureWrapMode.Repeat);
        theme.shadow = Import("Shadow");
        theme.wear = Import("Wear");
        theme.paperclip = Import("Paperclip");
        theme.tape = Import("Tape");
        theme.classified = Import("Stamp_Classified");
        theme.confirmed = Import("Stamp_Confirmed");
        theme.researched = Import("Stamp_Researched");
        theme.restricted = Import("Stamp_Restricted");
        theme.emotions = Enumerable.Range(0, EmotionCatalog.Count).Select(i => Import("Emotion_" + (Emotion)i)).ToArray();
        theme.stills = stills;
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();

        // Opening a room unloads what is only held here: load the theme again after each.
        for (int i = 0; i < SubjectCatalog.SubjectCount; i++)
        {
            var subject = SubjectCatalog.Of((SubjectId)i);
            string path = $"{Art}/Photo_{subject.Code}.png";
            if (photographs || !File.Exists(path)) Photograph(subject, path);
        }
        theme = AssetDatabase.LoadAssetAtPath<ScpFileTheme>(ThemePath);
        theme.portraits = SubjectCatalog.Subjects.Select(s => Import("Photo_" + s.Code)).ToArray();
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
        return "Saved " + ThemePath;
    }

    static Texture2D Import(string name, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        string path = $"{Art}/{name}.png";
        if (!File.Exists(path))
        {
            Debug.LogWarning($"{path} is missing; make it with Tools/ScpFile/make_file.py.");
            return null;
        }
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        // Pages are shown smaller than they are drawn on most screens: mipmaps keep the print steady.
        if (importer.wrapMode != wrap || !importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None
            || importer.textureCompression != TextureImporterCompression.CompressedHQ || !importer.alphaIsTransparency)
        {
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------------------------------------------------------------- fonts

    /// <summary>Every character the file can show: all of its text, its labels and figures.</summary>
    static string Characters()
    {
        var all = new HashSet<char>();
        for (char c = ' '; c <= '~'; c++) all.Add(c);
        foreach (char c in "°×éèêëçàâôîïûüœ–—‘’“”…•\u00A0") all.Add(c);
        foreach (var s in SubjectCatalog.Subjects)
            foreach (var section in ScpFile.Of(s.Id).Sections)
                foreach (var (plain, f) in section.Runs)
                    foreach (char c in (plain ?? "") + (f != null ? f.Text : "")) if (c >= ' ') all.Add(c);
        return new string(all.OrderBy(c => c).ToArray());
    }

    static TMP_FontAsset MakeFont(string name)
    {
        string source = $"{Fonts}/{name}.ttf", path = $"{Fonts}/{name} SDF.asset";
        string characters = Characters();
        var made = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (made != null && made.characterLookupTable != null && characters.All(c => made.HasCharacter(c) || Lacks(source, c))) return made;
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(source);
        if (ttf == null) { Debug.LogWarning(source + " is missing."); return null; }
        if (made != null) AssetDatabase.DeleteAsset(path);
        var font = TMP_FontAsset.CreateFontAsset(ttf, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
        font.name = name + " SDF";
        AssetDatabase.CreateAsset(font, path);
        font.TryAddCharacters(characters, out string missing);
        if (!string.IsNullOrEmpty(missing)) Debug.Log($"{name} has no: {missing}");
        // One atlas, kept as it is from here on.
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        font.material.name = name + " Material";
        AssetDatabase.AddObjectToAsset(font.material, font);
        for (int i = 0; i < font.atlasTextures.Length; i++)
        {
            font.atlasTextures[i].name = $"{name} Atlas{(i > 0 ? " " + i : "")}";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[i], font);
        }
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
    }

    static bool Lacks(string source, char c)
    {
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(source);
        return ttf == null || !ttf.HasCharacter(c);
    }

    // ---------------------------------------------------------------- photographs

    /// <summary>
    /// An intake photograph: the subject in its own chamber, head and shoulders, from the camera's
    /// side, with one hard lamp on it; printed in grey, with grain. The scene is not saved.
    /// </summary>
    static void Photograph(SubjectProfile subject, string path)
    {
        EditorSceneManager.OpenScene($"{RoomDir}/{SubjectCatalog.Of(subject.Partner).Scene}.unity", OpenSceneMode.Single);
        var experiment = Object.FindFirstObjectByType<ExperimentController>();
        var feed = Object.FindFirstObjectByType<CctvFeedCamera>();
        int index = (int)subject.Id;
        if (experiment == null || feed == null || index >= experiment.SubjectModels.Count) { Debug.LogWarning("Nobody to photograph in " + subject.Partner); return; }
        var model = experiment.SubjectModels[index];
        for (int k = 0; k < experiment.SubjectModels.Count; k++)
            if (experiment.SubjectModels[k] != null) experiment.SubjectModels[k].gameObject.SetActive(k == index);

        var renderers = model.GetComponentsInChildren<Renderer>().Where(r => r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)).ToArray();
        var bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);
        var animator = model.GetComponentInChildren<Animator>();
        var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null) head = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.ToLowerInvariant().EndsWith("head"));
        var face = head != null ? head.position : new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, 0.88f), bounds.center.z);

        // From where the CCTV camera is, but at the height of the face and a little to one side.
        var toward = feed.transform.position - face;
        toward.y = 0f;
        toward = Quaternion.Euler(0f, 14f, 0f) * toward.normalized;
        bool beast = subject.Id == SubjectId.Scp939;
        float reach = beast ? 2.1f : 1.55f;
        var eye = face + toward * reach + Vector3.up * (beast ? 0.25f : 0.02f);
        var camera = new GameObject("Photographer").AddComponent<Camera>();
        camera.transform.position = eye;
        camera.transform.rotation = Quaternion.LookRotation(face + Vector3.down * (beast ? 0.12f : 0.10f) - eye);
        camera.fieldOfView = beast ? 36f : 32f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 12f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.02f, 0.02f);
        // Dust, gas and glass stay out of the picture.
        foreach (var p in Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None)) p.enabled = false;

        Lamp(eye + camera.transform.right * -0.9f + Vector3.up * 0.7f, face, 26f, 60f);
        Lamp(face - toward * 0.9f + camera.transform.right * 0.8f + Vector3.up * 0.7f, face, 20f, 80f);
        Lamp(eye + camera.transform.right * 0.7f, face, 3f, 70f);

        var target = new RenderTexture(PhotoWidth * 2, PhotoHeight * 2, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture = target;
        var request = new RenderPipeline.StandardRequest { destination = target };
        if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
        else camera.Render();
        camera.targetTexture = null;
        var small = RenderTexture.GetTemporary(PhotoWidth, PhotoHeight, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(target, small);
        var active = RenderTexture.active;
        RenderTexture.active = small;
        var image = new Texture2D(PhotoWidth, PhotoHeight, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, PhotoWidth, PhotoHeight), 0, 0);
        RenderTexture.active = active;
        RenderTexture.ReleaseTemporary(small);
        target.Release();
        Object.DestroyImmediate(target);

        Print(image, 939 + index);
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        AssetDatabase.ImportAsset(path);
    }

    static void Lamp(Vector3 at, Vector3 on, float power, float angle)
    {
        var light = new GameObject("Flash").AddComponent<Light>();
        light.type = LightType.Spot;
        light.transform.SetPositionAndRotation(at, Quaternion.LookRotation(on - at));
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.4f;
        light.range = 8f;
        light.intensity = power;
        light.shadows = LightShadows.Soft;
        var data = light.GetComponent<UniversalAdditionalLightData>();
        if (data == null) data = light.gameObject.AddComponent<UniversalAdditionalLightData>();
        data.renderingLayers = uint.MaxValue;
    }

    /// <summary>Grey, stretched from black to white, soft, grainy and darker at the corners, in warm old paper white.</summary>
    static void Print(Texture2D image, int seed)
    {
        var pixels = image.GetPixels();
        var grey = pixels.Select(p => p.r * 0.299f + p.g * 0.587f + p.b * 0.114f).ToArray();
        var sorted = grey.OrderBy(v => v).ToArray();
        float low = sorted[(int)(sorted.Length * 0.03f)], high = Mathf.Max(low + 0.05f, sorted[(int)(sorted.Length * 0.985f)]);
        var random = new System.Random(seed);
        int w = image.width, h = image.height;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = Mathf.Clamp01((grey[y * w + x] - low) / (high - low));
                v = Mathf.Pow(v, 0.82f);
                v = Mathf.Lerp(v, v * v * (3f - 2f * v), 0.6f);
                var d = new Vector2((x + 0.5f) / w - 0.5f, (y + 0.5f) / h - 0.5f);
                v *= 1f - Mathf.Clamp01(d.sqrMagnitude * 1.5f - 0.12f);
                v += ((float)random.NextDouble() - 0.5f) * 0.11f * (0.4f + v);
                v = 0.045f + 0.86f * Mathf.Clamp01(v);
                pixels[y * w + x] = new Color(v, v * 0.965f, v * 0.90f);
            }
        image.SetPixels(pixels);
        image.Apply();
    }
}
