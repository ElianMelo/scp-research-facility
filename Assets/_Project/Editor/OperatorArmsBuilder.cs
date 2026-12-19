using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds the operator's arms prefab from the PSX First Person Arms pack (CC0, Drillimpact):
/// hand-shape clips cut from the pack's animations, an Animator controller that crossfades
/// between them, and the OperatorHands component that reaches for the desk controls.
/// ExperimentSceneBuilder puts the prefab in every room.
/// </summary>
public static class OperatorArmsBuilder
{
    const string Dir = "Assets/_Project/Models/Hands/PSXArms";
    const string Model = Dir + "/arms_rig.fbx";
    const string PoseDir = Dir + "/Poses";
    const string ControllerPath = Dir + "/OperatorArms.controller";
    const string MaterialPath = Dir + "/Arms.mat";
    // The pack's black-gloved hands; arms_01.png is the bare-handed version.
    const string TexturePath = Dir + "/arms_gloves_01.png";
    public const string PrefabPath = Dir + "/OperatorArms.prefab";

    [MenuItem("Tools/Experiments/Build Operator Arms")]
    public static void BuildMenu() => Debug.Log("Saved " + Build());

    public static string Build()
    {
        Directory.CreateDirectory(PoseDir);
        var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        var rig = Object.Instantiate(source);
        try
        {
            var poses = new Dictionary<string, Motion> { ["Rest"] = clips["relax"] };
            foreach (var side in new[] { "R", "L" })
            {
                // Open: the flat hand at the start of the push. Grip: the closed fist of the grab.
                // Point: the fist with the index finger out straight.
                // State names avoid dots: the Animator reads "A.B" as layer A, state B.
                poses["Open_" + side] = PoseClip(rig, clips, "Open_" + side, side, clips["push." + side], 0f, null, 0f);
                poses["Grip_" + side] = PoseClip(rig, clips, "Grip_" + side, side, clips["grab." + side], 0.49f, null, 0f);
                poses["Point_" + side] = PoseClip(rig, clips, "Point_" + side, side, clips["grab." + side], 0.49f, clips["push." + side], 0f);
            }
            BuildController(poses);
        }
        finally { Object.DestroyImmediate(rig); }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        try
        {
            instance.name = "OperatorArms";
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
            {
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
                EditorUtility.SetDirty(material);
            }
            foreach (var smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (material != null) smr.sharedMaterial = material;
                smr.updateWhenOffscreen = true;
            }
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (instance.GetComponent<OperatorHands>() == null) instance.AddComponent<OperatorHands>();
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        }
        finally { Object.DestroyImmediate(instance); }
        AssetDatabase.SaveAssets();
        return PrefabPath;
    }

    /// <summary>
    /// A one-frame clip: the whole rig as in the relax animation, except the hand on this side,
    /// which takes its shape from handClip at handTime, with its index finger from indexClip if given.
    /// </summary>
    static AnimationClip PoseClip(GameObject rig, Dictionary<string, AnimationClip> clips, string poseName, string side,
                                  AnimationClip handClip, float handTime, AnimationClip indexClip, float indexTime)
    {
        var bones = rig.GetComponentsInChildren<Transform>().Where(t => t != rig.transform && t.GetComponent<Renderer>() == null).ToList();
        var hand = bones.First(t => t.name == "hand." + side);
        bool InHand(Transform t) => t == hand || t.IsChildOf(hand);

        var pose = new Dictionary<Transform, (Vector3 pos, Quaternion rot)>();
        void Take(AnimationClip clip, float time, System.Func<Transform, bool> which)
        {
            clip.SampleAnimation(rig, time);
            foreach (var t in bones) if (which(t)) pose[t] = (t.localPosition, t.localRotation);
        }
        Take(clips["relax"], 0f, _ => true);
        Take(handClip, handTime, InHand);
        if (indexClip != null) Take(indexClip, indexTime, t => InHand(t) && t.name.StartsWith("f_index"));

        var clip = new AnimationClip { name = poseName, frameRate = 30f };
        foreach (var pair in pose)
        {
            string path = AnimationUtility.CalculateTransformPath(pair.Key, rig.transform);
            void Set(string property, float value) =>
                clip.SetCurve(path, typeof(Transform), property, AnimationCurve.Constant(0f, 1f / 30f, value));
            Set("m_LocalPosition.x", pair.Value.pos.x);
            Set("m_LocalPosition.y", pair.Value.pos.y);
            Set("m_LocalPosition.z", pair.Value.pos.z);
            Set("m_LocalRotation.x", pair.Value.rot.x);
            Set("m_LocalRotation.y", pair.Value.rot.y);
            Set("m_LocalRotation.z", pair.Value.rot.z);
            Set("m_LocalRotation.w", pair.Value.rot.w);
        }
        clip.EnsureQuaternionContinuity();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        string assetPath = $"{PoseDir}/{poseName}.anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(clip, existing);
            existing.name = poseName;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(clip, assetPath);
        return clip;
    }

    /// <summary>One state per hand shape; OperatorHands crossfades between them by name.</summary>
    static void BuildController(Dictionary<string, Motion> poses)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;
        int i = 0;
        foreach (var pair in poses)
        {
            var state = machine.AddState(pair.Key, new Vector3(300f, 60f * i++, 0f));
            state.motion = pair.Value;
            state.writeDefaultValues = true;
            if (pair.Key == "Rest") machine.defaultState = state;
        }
        EditorUtility.SetDirty(controller);
    }
}
