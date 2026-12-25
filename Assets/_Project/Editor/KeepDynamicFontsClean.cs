using System.Linq;
using TMPro;
using UnityEditor;

/// <summary>
/// A dynamic font draws the letters it lacks into its own asset while the game is played, and the
/// next save would write them to disk and show up in git. They are drawn again whenever they are
/// needed, so such a font is left out of every save. To really change its settings, take this file
/// away for that one save.
/// </summary>
class KeepDynamicFontsClean : AssetModificationProcessor
{
    static string[] OnWillSaveAssets(string[] paths) => paths.Where(path => !Dynamic(path)).ToArray();

    static bool Dynamic(string path)
    {
        if (!path.EndsWith(".asset") || !typeof(TMP_FontAsset).IsAssignableFrom(AssetDatabase.GetMainAssetTypeAtPath(path))) return false;
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        return font != null && font.atlasPopulationMode != AtlasPopulationMode.Static;
    }
}
