using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>Puts the pictures of Tools/Icon/make_icon.py in the player settings, one for each size.</summary>
public static class GameIconBuilder
{
    const string Folder = "Assets/_Project/Textures/Icon";

    [MenuItem("Tools/Experiments/Set Game Icon")]
    public static void Set()
    {
        var target = NamedBuildTarget.Standalone;
        var icons = PlayerSettings.GetIconSizes(target, IconKind.Application).Select(Import).ToArray();
        PlayerSettings.SetIcons(target, icons, IconKind.Application);
        AssetDatabase.SaveAssets();
    }

    static Texture2D Import(int size)
    {
        string path = $"{Folder}/Icon_{size}.png";
        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
        {
            Debug.LogError($"No icon of {size} pixels: run Tools/Icon/make_icon.py");
            return null;
        }
        importer.textureType = TextureImporterType.GUI;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
