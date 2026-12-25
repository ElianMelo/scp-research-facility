using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// SCP-939 as it is in its ending (EndingBeast): a rig of its own, with clean bones, spines that move and clips made for
/// that scene. Tools/Blender/bake_939_motion.py makes the model and its acts, and the walk, which is measured from a dog
/// of the Asset Store and so lies in Assets/_Licensed. Without it the subject's own walk is used. Part of Build All, or
/// on its own from the menu.
/// </summary>
public static class BeastBuilder
{
    const string Fbx = "Assets/_Project/Models/SCP 939/SCP_939_Rigged.fbx";
    const string StalkFbx = "Assets/_Licensed/Beast/SCP_939_Stalk.fbx";
    const string PrefabPath = "Assets/_Project/Resources/EndingBeast.prefab";

    [MenuItem("Tools/Experiments/Build Ending Beast")]
    public static void Build()
    {
        if (!File.Exists(Fbx)) { Debug.LogError($"{Fbx} is missing: bake it with Tools/Blender/bake_939_motion.py."); return; }
        Import(Fbx);
        bool stalks = File.Exists(StalkFbx);
        if (stalks) Import(StalkFbx);

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        try
        {
            go.name = "EndingBeast";
            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(Look).ToArray();

            var clips = Clips(Fbx);
            var takes = new List<EndingBeast.Take>();
            void Add(string name, AnimationClip clip, bool loops, float stride = 0f)
            {
                if (clip != null) takes.Add(new EndingBeast.Take { name = name, clip = clip, loops = loops, stride = stride });
                else Debug.LogWarning($"The ending's SCP-939 has no {name}.");
            }
            var stalk = stalks ? Clips(StalkFbx).FirstOrDefault(c => c.name == "Stalk") : null;
            if (stalk != null) Add("Stalk", stalk, true, Stride(stalk));
            // Its own, for where that one isn't.
            var walk = clips.FirstOrDefault(c => c.name == "Walking");
            Add("Walking", walk, true, walk != null ? Stride(walk) : 0f);
            foreach (var (name, loops) in new[] { ("Loom", false), ("Strike", false), ("Ambush", false) })
                Add(name, clips.FirstOrDefault(c => c.name == name), loops);
            go.AddComponent<EndingBeast>().Configure(takes.ToArray(), Claws(go));
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        }
        finally { Object.DestroyImmediate(go); }
    }

    /// <summary>The points of its claws: the furthest that the skin of each finger's and toe's last joint reaches.</summary>
    static EndingBeast.Claw[] Claws(GameObject go)
    {
        var skin = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var all = go.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name, t => t);
        var points = skin.sharedMesh.vertices;
        var weights = skin.sharedMesh.boneWeights;
        var bind = skin.sharedMesh.bindposes;
        var claws = new List<EndingBeast.Claw>();
        foreach (string side in new[] { ".L", ".R" })
            foreach (var (digit, joints, limb) in new[] { ("Index", "{0}{1}", 0), ("Middle", "{0}{1}", 0), ("Ring", "{0}{1}", 0), ("Thumb", "{0}{1}", 0), ("Toe1", "{0}_{1}", 2), ("Toe2", "{0}_{1}", 2), ("Toe3", "{0}_{1}", 2), ("Toe4", "{0}_{1}", 2) })
            {
                Transform Joint(int n) => all.TryGetValue(string.Format(joints, digit, n) + side, out var t) ? t : null;
                int last = 0;
                while (Joint(last + 1) != null) last++;
                if (last == 0) continue;
                int bone = System.Array.IndexOf(skin.bones, Joint(last));
                var far = Vector3.zero;
                for (int i = 0; bone >= 0 && i < points.Length; i++)
                {
                    if (weights[i].boneIndex0 != bone) continue;
                    var p = bind[bone].MultiplyPoint3x4(points[i]);
                    if (p.sqrMagnitude > far.sqrMagnitude) far = p;
                }
                claws.Add(new EndingBeast.Claw { root = Joint(1), last = Joint(last), point = far, limb = limb + (side == ".R" ? 1 : 0) });
            }
        return claws.ToArray();
    }

    static IEnumerable<AnimationClip> Clips(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview"));

    /// <summary>The metres that one round of a walk covers, by the feet that are on the ground.</summary>
    static float Stride(AnimationClip clip)
    {
        var probe = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        probe.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var feet = probe.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("FootPad.") || t.name.StartsWith("Middle1.")).ToArray();
            const int Samples = 60;
            var before = new Vector3[feet.Length];
            var back = new List<(float height, float metres)>();
            for (int i = 0; i <= Samples; i++)
            {
                clip.SampleAnimation(probe, clip.length * i / Samples);
                for (int f = 0; f < feet.Length; f++)
                {
                    var now = feet[f].position;
                    if (i > 0) back.Add((now.y, (before[f].z - now.z) * Samples));
                    before[f] = now;
                }
            }
            // The lower half of the time a foot is surely down, and then they all go back at the same speed.
            var down = back.OrderBy(b => b.height).Take(back.Count / 2).Select(b => b.metres).OrderBy(m => m).ToArray();
            return down[down.Length / 2];
        }
        finally { Object.DestroyImmediate(probe); }
    }

    /// <summary>The material that the subject in the chamber has in the slot of that name.</summary>
    static Material Look(Material slot)
    {
        var subject = (ModelImporter)AssetImporter.GetAtPath(SubjectAnimationBuilder.Scp939Fbx);
        var match = subject.GetExternalObjectMap().FirstOrDefault(e => slot != null && e.Key.name == slot.name).Value as Material;
        return match != null ? match : slot;
    }

    static void Import(string path)
    {
        AssetDatabase.ImportAsset(path);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        var clips = importer.importedTakeInfos.Select(take => new ModelImporterClipAnimation
        {
            name = take.name.Substring(take.name.LastIndexOf('|') + 1),
            takeName = take.name,
            firstFrame = Mathf.Round(take.startTime * take.sampleRate),
            lastFrame = Mathf.Max(Mathf.Round(take.stopTime * take.sampleRate), Mathf.Round(take.startTime * take.sampleRate) + 1f),
            lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
            keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
        }).ToArray();
        importer.bakeAxisConversion = true;
        // With nothing but bones in it, a file would lose the rig that they hang from, and with it their paths.
        importer.preserveHierarchy = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importLights = importer.importCameras = false;
        importer.materialImportMode = path == Fbx ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        // Feet that are down are to stay down: a finer grain than for the subjects in the chamber.
        importer.animationRotationError = importer.animationPositionError = 0.05f;
        importer.isReadable = true;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }
}
