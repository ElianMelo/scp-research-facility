using UnityEditor;
using UnityEngine;

/// <summary>
/// The looks the endings load by name (Ending, which is made at run time): the operator's failing sight, SCP-106's
/// stain, and the hall it takes people to. Part of Build All, or on its own from the menu.
/// </summary>
public static class EndingBuilder
{
    const string Dir = "Assets/_Project/Resources";

    [MenuItem("Tools/Experiments/Build Ending Materials")]
    public static void Build()
    {
        Make("EndingSight", "SCP/Ending/Sight");
        Make("EndingStain", "SCP/Ending/Stain");
        Make("EndingHall", "SCP/Ending/Hall");
        // Round a lamp that shines into one's eye (EndingProps): only a halo, quite still.
        Make("EndingHalo", "SCP/VFX/Glow", m =>
        {
            m.SetFloat("_CoreSize", 0.16f);
            m.SetFloat("_HaloPower", 2.6f);
            m.SetFloat("_HaloStrength", 0.5f);
            m.SetFloat("_Flicker", 0f);
            m.SetFloat("_ErodeOverLife", 0f);
            m.SetFloat("_SoftDistance", 0.01f);
            m.SetFloat("_NearFade", 0.02f);
        });
    }

    static void Make(string name, string shaderName, System.Action<Material> setup = null)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogError($"{shaderName} is missing: the endings can't be shown without it."); return; }
        string path = $"{Dir}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(new Material(shader), path);
        else if (material.shader != shader) { material.shader = shader; EditorUtility.SetDirty(material); }
        material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (setup != null) { setup(material); EditorUtility.SetDirty(material); }
        AssetDatabase.SaveAssetIfDirty(material);
    }
}
