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
        Make("EndingLinger", "SCP/Ending/Linger");
        Make("EndingTape", "SCP/Ending/Tape");
        Make("EndingStain", "SCP/Ending/Stain");
        // Blood on a floor (Ending.Wounds): a wet sheet over whatever it lies on.
        Make("EndingBlood", "Universal Render Pipeline/Lit", m =>
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Smoothness", 0.55f);
            // Its shine fades out with it, or the whole sheet shines, where there is no blood as well.
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        });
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
        // What is left on walls, floors and backs (Ending.Marks), and the bones of a hand with a light behind it.
        var (noise, _, decay, crystal) = VfxTextureBuilder.Generate();
        Make("EndingMark", "SCP/Ending/Mark", m => { m.SetTexture("_NoiseTex", noise); m.SetTexture("_CrystalTex", crystal); });
        Make("EndingBone", "SCP/Ending/Bone");
        Make("EndingMist", "SCP/Ending/Mist", m => m.SetTexture("_NoiseTex", noise));
        // On whoever is in the scene: rime all over them, and light that comes out along the cracks of a statue (Ending650).
        void Surface(Material m, Color itself, Color edge, Color rim, Vector4 pattern, float swells, float curves, float fine = 1f, float band = 0.08f)
        {
            m.SetTexture("_NoiseTex", noise);
            m.SetTexture("_DecayTex", decay);
            m.SetTexture("_CrystalTex", crystal);
            m.SetFloat("_Amount", 0f);
            m.SetColor("_Color", itself);
            m.SetColor("_EdgeColor", edge);
            m.SetColor("_RimColor", rim);
            m.SetVector("_PatternChannel", pattern);
            m.SetVector("_NoiseA", new Vector4(2.5f, 0f, 0f, 0f));
            m.SetVector("_NoiseB", new Vector4(5f, 0f, 0.02f, 0.05f));
            m.SetFloat("_PatternScale", fine);
            m.SetFloat("_EdgeWidth", band);
            m.SetFloat("_Displace", swells);
            m.SetFloat("_CurvatureWeight", curves);
        }
        Make("EndingRime", "SCP/VFX/Surface", m => Surface(m, new Color(0.40f, 0.46f, 0.52f, 0.88f), Color.clear, Color.clear, new Vector4(0.45f, 0.8f, 0f, 0f), 0.004f, 1f));
        Make("EndingVeins", "SCP/VFX/Surface", m => Surface(m, Color.clear, new Color(2.2f, 1.9f, 1.4f, 0f), new Color(0.8f, 0.7f, 0.5f, 0f), new Vector4(0.10f, 0f, 1.35f, 0f), 0f, 0.25f, 2.6f, 0.05f));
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
