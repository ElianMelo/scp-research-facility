using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the operator's arms prefab: a researcher's bare hands in the sleeves of a lab coat, baked by
/// Tools/Blender/bake_operator_arms.py (the hands are the SCP Unity pack's, CC BY-SA 3.0; the sleeves
/// are the project's own). This sets the import settings, makes the two materials and adds
/// OperatorHands, which poses the fingers and reaches for the controls. ExperimentSceneBuilder puts
/// the prefab in every room.
/// </summary>
public static class OperatorArmsBuilder
{
    const string Dir = "Assets/_Project/Models/Hands/LabCoat";
    const string Model = Dir + "/OperatorArms.fbx";
    public const string PrefabPath = Dir + "/OperatorArms.prefab";

    [MenuItem("Tools/Experiments/Build Operator Arms")]
    public static void BuildMenu() => Debug.Log("Saved " + Build());

    public static string Build()
    {
        AssetDatabase.Refresh();
        Import();
        var coat = Material("Operator_Coat", m =>
        {
            m.SetFloat("_Gloss", 1f);
            m.SetFloat("_BumpScale", 1.7f);
            m.SetFloat("_Soft", 1.15f);
            // It has to read as a white coat under the desk's green light.
            m.SetFloat("_White", 0.55f);
            // Cotton: a bloom of light round its edges.
            m.SetColor("_Edge", new Color(0.10f, 0.10f, 0.10f));
            m.SetFloat("_EdgePower", 2.6f);
            m.SetColor("_BaseColor", new Color(0.92f, 0.93f, 0.93f));
        });
        var skin = Material("Operator_Skin", m =>
        {
            m.SetFloat("_Flat", 0.36f);
            m.SetFloat("_Soft", 0.8f);
            m.SetFloat("_BumpScale", 1f);
            // Blood under the skin, where light grazes it.
            m.SetColor("_Edge", new Color(0.13f, 0.045f, 0.03f));
            m.SetFloat("_EdgePower", 2.2f);
            m.SetColor("_BaseColor", new Color(1f, 0.96f, 0.92f));
        });

        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            instance.name = "OperatorArms";
            foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.sharedMaterials = smr.sharedMaterials.Select(m => m != null && m.name.Contains("Skin") ? skin : coat).ToArray();
                smr.updateWhenOffscreen = true;
                smr.quality = SkinQuality.Bone4;
            }
            foreach (var animator in instance.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(animator);
            instance.AddComponent<OperatorHands>();
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        }
        finally { Object.DestroyImmediate(instance); }
        AssetDatabase.SaveAssets();
        return PrefabPath;
    }

    static void Import()
    {
        var model = (ModelImporter)AssetImporter.GetAtPath(Model);
        // Without a rig type the skin itself isn't imported; there are no clips, and no avatar is needed.
        model.animationType = ModelImporterAnimationType.Generic;
        model.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        model.optimizeGameObjects = false;
        model.importAnimation = false;
        model.importCameras = model.importLights = false;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        model.importNormals = ModelImporterNormals.Import;
        model.importTangents = ModelImporterTangents.CalculateMikk;
        model.isReadable = false;
        model.SaveAndReimport();
        foreach (var name in new[] { "Operator_Coat", "Operator_Coat_N", "Operator_Skin", "Operator_Skin_N" })
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath($"{Dir}/{name}.png");
            bool normal = name.EndsWith("_N");
            texture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = !normal;
            texture.alphaIsTransparency = false;
            texture.mipmapEnabled = true;
            texture.anisoLevel = 8;
            texture.maxTextureSize = 2048;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
            texture.SaveAndReimport();
        }
    }

    static Material Material(string name, System.Action<Material> setup)
    {
        var path = $"{Dir}/{name}.mat";
        var shader = Shader.Find("SCP/Operator/Arm");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{name}.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{name}_N.png"));
        setup(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
