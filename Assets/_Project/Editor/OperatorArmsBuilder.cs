using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the operator's arms and body prefab: a researcher's bare hands in the sleeves of a lab coat, baked by
/// Tools/Blender/bake_operator_arms.py (the hands are the SCP Unity pack's, CC BY-SA 3.0; the sleeves
/// are the project's own), and the coat they belong to with what is under it, by bake_operator_body.py.
/// This sets the import settings, makes the materials and adds OperatorHands, which poses the fingers and
/// reaches for the controls, and OperatorBody, which stands under the eyes. ExperimentSceneBuilder puts the
/// prefab in every room.
/// </summary>
public static class OperatorArmsBuilder
{
    const string Dir = "Assets/_Project/Models/Hands/LabCoat";
    const string Model = Dir + "/OperatorArms.fbx", BodyModel = Dir + "/OperatorBody.fbx";
    public const string PrefabPath = Dir + "/OperatorArms.prefab";

    [MenuItem("Tools/Experiments/Build Operator Arms")]
    public static void BuildMenu() => Debug.Log("Saved " + Build());

    public static string Build()
    {
        AssetDatabase.Refresh();
        Import(Model);
        Import(BodyModel);
        ImportTextures();
        System.Action<Material> cotton = m =>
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
        };
        var coat = Material("Operator_Coat", "Operator_Coat", cotton);
        var bodyCoat = Material("Operator_BodyCoat", "Operator_Body", cotton);
        // Shirt, tie, trousers, shoes and what is in the pocket: all in the body's own colours.
        var bodyCloth = Material("Operator_BodyCloth", "Operator_Body", m =>
        {
            m.SetFloat("_Gloss", 1f);
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_Soft", 0.9f);
            m.SetFloat("_White", 0.5f);
            m.SetColor("_Edge", new Color(0.05f, 0.05f, 0.05f));
            m.SetFloat("_EdgePower", 3f);
            m.SetColor("_BaseColor", Color.white);
        });
        var skin = Material("Operator_Skin", "Operator_Skin", m =>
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
            Dress(instance, m => m.Contains("Skin") ? skin : coat);
            // Its own object, so that the script has a place that stands straight whatever the model's root does.
            var body = new GameObject("OperatorBody");
            body.transform.SetParent(instance.transform, false);
            var worn = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BodyModel));
            worn.transform.SetParent(body.transform, false);
            Dress(worn, m => m.Contains("Cloth") ? bodyCloth : bodyCoat);
            body.AddComponent<OperatorBody>();
            foreach (var animator in instance.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(animator);
            instance.AddComponent<OperatorHands>();
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        }
        finally { Object.DestroyImmediate(instance); }
        AssetDatabase.SaveAssets();
        return PrefabPath;
    }

    static void Dress(GameObject worn, System.Func<string, Material> cloth)
    {
        foreach (var smr in worn.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            smr.sharedMaterials = smr.sharedMaterials.Select(m => cloth(m != null ? m.name : "")).ToArray();
            smr.updateWhenOffscreen = true;
            smr.quality = SkinQuality.Bone4;
        }
    }

    static void Import(string path)
    {
        var model = (ModelImporter)AssetImporter.GetAtPath(path);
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
    }

    static void ImportTextures()
    {
        foreach (var name in new[] { "Operator_Coat", "Operator_Coat_N", "Operator_Skin", "Operator_Skin_N", "Operator_Body", "Operator_Body_N" })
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

    static Material Material(string name, string sheet, System.Action<Material> setup)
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
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{sheet}.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{sheet}_N.png"));
        setup(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
