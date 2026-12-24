using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// What the player's settings work on: the mixer with a group for each kind of sound (AudioBuses), the volume profile
/// with everything on the lens that can be switched (GraphicsQuality), and the letters with accents that the other
/// languages need, beside each of the game's fonts. Only what is missing is made: delete a file to have it anew.
/// Tools → Experiments → Build Settings Assets, and with the main menu.
/// </summary>
public static class SettingsAssetBuilder
{
    const string MixerPath = "Assets/_Project/Resources/GameMixer.mixer";
    const string LookPath = "Assets/_Project/Resources/PlayerLook.asset";
    const string Fonts = "Assets/_Project/Fonts";
    const string Letters = "ÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÑÒÓÔÕÖØÙÚÛÜÝßàáâãäåæçèéêëìíîïñòóôõöøùúûüýÿŒœŸ¿¡«»·°ºª–—‘’“”„…€×•";

    [MenuItem("Tools/Experiments/Build Settings Assets", priority = 23)]
    static void BuildMenuItem() => Debug.Log(Build());

    public static string Build()
    {
        Directory.CreateDirectory("Assets/_Project/Resources");
        Mixer();
        Look();
        foreach (var name in new[] { "VT323/VT323", "ScpFile/SpecialElite-Regular", "ScpFile/Oswald-Bold", "ScpFile/IndieFlower-Regular" }) Accents(name);
        AssetDatabase.SaveAssets();
        return "The settings' assets are in Resources.";
    }

    // ---------------------------------------------------------------- the mixer

    /// <summary>A mixer can only be put together through what the Editor's own window uses, which isn't public.</summary>
    static void Mixer()
    {
        if (File.Exists(MixerPath)) return;
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var editor = typeof(AssetDatabase).Assembly;
        Type controller = editor.GetType("UnityEditor.Audio.AudioMixerController"), groupType = editor.GetType("UnityEditor.Audio.AudioMixerGroupController"),
             pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath");
        var mixer = controller.GetMethod("CreateMixerControllerAtPath", Any).Invoke(null, new object[] { MixerPath });
        var master = controller.GetProperty("masterGroup", Any).GetValue(mixer);
        void Expose(object group)
        {
            var volume = groupType.GetMethod("GetGUIDForVolume", Any).Invoke(group, null);
            var path = Activator.CreateInstance(pathType, Any, null, new[] { group, volume }, null);
            controller.GetMethod("AddExposedParameter", Any).Invoke(mixer, new[] { path });
        }
        Expose(master);
        foreach (var name in Enum.GetNames(typeof(AudioBus)))
        {
            var group = controller.GetMethod("CreateNewGroup", Any).Invoke(mixer, new object[] { name, false });
            controller.GetMethod("AddChildToParent", Any).Invoke(mixer, new[] { group, master });
            Expose(group);
        }
        // Each is called what its group is called.
        var exposed = controller.GetProperty("exposedParameters", Any);
        var list = (Array)exposed.GetValue(mixer);
        var names = new[] { "Master" }.Concat(Enum.GetNames(typeof(AudioBus))).ToArray();
        var ids = new object[names.Length];
        var groups = ((AudioMixer)mixer).FindMatchingGroups("Master");
        for (int i = 0; i < names.Length; i++) ids[i] = groupType.GetMethod("GetGUIDForVolume", Any).Invoke(groups.First(g => g.name == names[i]), null);
        for (int i = 0; i < list.Length; i++)
        {
            var one = list.GetValue(i);
            var id = one.GetType().GetField("guid", Any).GetValue(one);
            one.GetType().GetField("name", Any).SetValue(one, names[Array.FindIndex(ids, x => x.Equals(id))]);
            list.SetValue(one, i);
        }
        exposed.SetValue(mixer, list);
        // What the mixer's window shows: all of them.
        var viewType = editor.GetType("UnityEditor.Audio.MixerGroupView");
        var view = Activator.CreateInstance(viewType);
        viewType.GetField("name", Any).SetValue(view, "View");
        viewType.GetField("guids", Any).SetValue(view, groups.Select(g => (GUID)groupType.GetProperty("groupID", Any).GetValue(g)).ToArray());
        var views = Array.CreateInstance(viewType, 1);
        views.SetValue(view, 0);
        controller.GetProperty("views", Any).SetValue(mixer, views);
        EditorUtility.SetDirty((UnityEngine.Object)mixer);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(MixerPath);
    }

    // ---------------------------------------------------------------- the lens

    /// <summary>Nothing in it is switched on: it is there so that a build keeps the shaders of all of it.</summary>
    static void Look()
    {
        if (File.Exists(LookPath)) return;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, LookPath);
        foreach (var type in new[] { typeof(FilmGrain), typeof(Vignette), typeof(ChromaticAberration), typeof(Bloom), typeof(MotionBlur), typeof(LiftGammaGain) })
        {
            var part = profile.Add(type);
            part.name = type.Name;
            AssetDatabase.AddObjectToAsset(part, profile);
        }
        EditorUtility.SetDirty(profile);
    }

    // ---------------------------------------------------------------- letters

    /// <summary>A second sheet of letters for a font, which it looks in when it doesn't have one itself.</summary>
    static void Accents(string name)
    {
        string source = $"{Fonts}/{name}.ttf", path = $"{Fonts}/{name} Accents SDF.asset";
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(File.Exists(source) ? source : $"{Fonts}/{name}-Regular.ttf");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{Fonts}/{name} SDF.asset");
        if (ttf == null || font == null) { Debug.LogWarning($"No {name} to make accents for."); return; }
        var accents = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (accents == null)
        {
            accents = TMP_FontAsset.CreateFontAsset(ttf, font.faceInfo.pointSize > 0 ? Mathf.Min(72, (int)font.faceInfo.pointSize) : 72, Mathf.Clamp(font.atlasPadding, 5, 9), font.atlasRenderMode, 1024, 1024, AtlasPopulationMode.Dynamic);
            accents.name = Path.GetFileName(name) + " Accents SDF";
            AssetDatabase.CreateAsset(accents, path);
            accents.TryAddCharacters(Letters, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"{name} has no: {missing}");
            accents.atlasPopulationMode = AtlasPopulationMode.Static;
            accents.material.name = accents.name + " Material";
            AssetDatabase.AddObjectToAsset(accents.material, accents);
            foreach (var atlas in accents.atlasTextures)
            {
                atlas.name = accents.name + " Atlas";
                AssetDatabase.AddObjectToAsset(atlas, accents);
            }
            EditorUtility.SetDirty(accents);
        }
        font.fallbackFontAssetTable ??= new System.Collections.Generic.List<TMP_FontAsset>();
        if (font.fallbackFontAssetTable.Contains(accents)) return;
        font.fallbackFontAssetTable.RemoveAll(f => f == null);
        font.fallbackFontAssetTable.Insert(0, accents);
        EditorUtility.SetDirty(font);
    }
}
