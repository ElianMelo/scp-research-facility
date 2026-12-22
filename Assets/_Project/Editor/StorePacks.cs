using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The free Asset Store packs, unpacked by Tools/AssetStore/unpack_packs.py into Assets/_Licensed/AssetStore.
/// Their licence forbids sharing the files, so git ignores them and everything built from them has a fallback:
/// ask <see cref="Has"/> first. Most were made for the built-in pipeline, so their materials are turned into URP ones.
/// </summary>
public static class StorePacks
{
    public const string Dir = "Assets/_Licensed/AssetStore/";

    public static bool Has(string pack) => AssetDatabase.IsValidFolder(Dir + pack);

    [MenuItem("Tools/Experiments/Prepare Store Packs")]
    public static void Prepare()
    {
        if (!AssetDatabase.IsValidFolder(Dir.TrimEnd('/'))) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        int converted = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Dir.TrimEnd('/') }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat")) continue; // materials inside a model file are never used
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material.shader.name.StartsWith("Universal Render Pipeline/")) continue;
            ToUrp(material, lit);
            converted++;
        }
        if (converted == 0) return;
        AssetDatabase.SaveAssets();
        Debug.Log($"Store packs: {converted} materials turned into URP ones.");
    }

    /// <summary>The saved values are read from the file: once the shader is gone or swapped, Material.GetX no longer sees them.</summary>
    static void ToUrp(Material material, Shader lit)
    {
        var saved = new SerializedObject(material);
        var textures = Read(saved, "m_TexEnvs", p => p.FindPropertyRelative("m_Texture").objectReferenceValue as Texture);
        var tiling = Read(saved, "m_TexEnvs", p => p.FindPropertyRelative("m_Scale").vector2Value);
        var offset = Read(saved, "m_TexEnvs", p => p.FindPropertyRelative("m_Offset").vector2Value);
        var floats = Read(saved, "m_Floats", p => p.floatValue);
        var colours = Read(saved, "m_Colors", p => p.colorValue);

        Texture Map(string name) => textures.TryGetValue(name, out var t) ? t : null;
        float Value(string name, float otherwise) => floats.TryGetValue(name, out var f) ? f : otherwise;
        Color Colour(string name, Color otherwise) => colours.TryGetValue(name, out var c) ? c : otherwise;

        bool transparent = Value("_Mode", 0f) >= 2f, cutout = Mathf.Approximately(Value("_Mode", 0f), 1f);
        material.shader = lit;
        material.SetColor("_BaseColor", Colour("_Color", Color.white));
        material.SetTexture("_BaseMap", Map("_MainTex"));
        if (tiling.TryGetValue("_MainTex", out var scale)) material.SetTextureScale("_BaseMap", scale);
        if (offset.TryGetValue("_MainTex", out var shift)) material.SetTextureOffset("_BaseMap", shift);

        material.SetTexture("_BumpMap", Map("_BumpMap"));
        material.SetFloat("_BumpScale", Value("_BumpScale", 1f));
        Keyword(material, "_NORMALMAP", Map("_BumpMap") != null);

        // The metallic map carries smoothness in its alpha; a pack with a separate roughness map leaves a flat value instead.
        bool roughness = Map("_SpecGlossMap") != null;
        var metallic = roughness ? null : Map("_MetallicGlossMap");
        material.SetTexture("_MetallicGlossMap", metallic);
        Keyword(material, "_METALLICSPECGLOSSMAP", metallic != null);
        material.SetFloat("_Metallic", roughness && Map("_MetallicGlossMap") != null ? 0.8f : Value("_Metallic", 0f));
        material.SetFloat("_Smoothness", metallic != null ? Value("_GlossMapScale", 1f) : roughness ? 0.45f : Value("_Glossiness", 0.4f));

        material.SetTexture("_OcclusionMap", Map("_OcclusionMap"));
        Keyword(material, "_OCCLUSIONMAP", Map("_OcclusionMap") != null);

        var glow = Colour("_EmissionColor", Color.black);
        material.SetColor("_EmissionColor", glow);
        material.SetTexture("_EmissionMap", Map("_EmissionMap"));
        Keyword(material, "_EMISSION", glow.maxColorComponent > 0.01f);
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

        material.SetFloat("_AlphaClip", cutout ? 1f : 0f);
        Keyword(material, "_ALPHATEST_ON", cutout);
        if (transparent)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
        }
        material.renderQueue = transparent ? 3000 : cutout ? 2450 : -1;
        EditorUtility.SetDirty(material);
    }

    static Dictionary<string, T> Read<T>(SerializedObject saved, string list, System.Func<SerializedProperty, T> value)
    {
        var found = new Dictionary<string, T>();
        var entries = saved.FindProperty("m_SavedProperties." + list);
        for (int i = 0; i < entries.arraySize; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i);
            found[entry.FindPropertyRelative("first").stringValue] = value(entry.FindPropertyRelative("second"));
        }
        return found;
    }

    static void Keyword(Material material, string keyword, bool on)
    {
        if (on) material.EnableKeyword(keyword); else material.DisableKeyword(keyword);
    }
}
