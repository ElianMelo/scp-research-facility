using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// SCP-939 as it is in its ending, in the chamber and in the halls (EndingBeast): a rig of its own, with clean bones, spines and long teeth that move,
/// and clips made for that scene. Tools/Blender/bake_939_motion.py makes the model and its acts, and the walk, which is measured from a dog
/// of the Asset Store and so lies in Assets/_Licensed. Without it the subject's own walk is used. Part of Build All, or
/// on its own from the menu.
/// </summary>
public static class BeastBuilder
{
    const string Fbx = "Assets/_Project/Models/SCP 939/SCP_939_Rigged.fbx";
    const string StalkFbx = "Assets/_Licensed/Beast/SCP_939_Stalk.fbx";
    public const string PrefabPath = "Assets/_Project/Resources/EndingBeast.prefab";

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
            void Add(string name, AnimationClip clip, bool loops, float stride = 0f, bool free = false)
            {
                if (clip != null) takes.Add(new EndingBeast.Take { name = name, clip = clip, loops = loops, stride = stride, free = free });
                else Debug.LogWarning($"The ending's SCP-939 has no {name}.");
            }
            var stalk = stalks ? Clips(StalkFbx).FirstOrDefault(c => c.name == "Stalk") : null;
            if (stalk != null) Add("Stalk", stalk, true, Stride(stalk));
            // Its own, for where that one isn't.
            var walk = clips.FirstOrDefault(c => c.name == "Walking");
            Add("Walking", walk, true, walk != null ? Stride(walk) : 0f);
            // Up on its hind legs, on a ceiling, lying down or at a gallop, its feet are where the clip has them.
            Add("Sit", clips.FirstOrDefault(c => c.name == "Sit"), true, 0f, true);
            foreach (var name in new[] { "Loom", "Strike", "Ambush", "Rampant", "Maul", "Pounce" }) Add(name, clips.FirstOrDefault(c => c.name == name), false, 0f, true);
            foreach (var name in new[] { "Pin", "Feed" }) Add(name, clips.FirstOrDefault(c => c.name == name), true, 0f, true);
            var run = clips.FirstOrDefault(c => c.name == "Running");
            Add("Running", run, true, run != null ? Stride(run) : 0f, true);
            Add("Sleeping", clips.FirstOrDefault(c => c.name == "Sleeping"), true, 0f, true);
            Add("Idle", clips.FirstOrDefault(c => c.name == "Idle"), true);
            // The subject's own takes, then the ones that bake_939_motion.py poses.
            foreach (var name in new[] { "Attack1", "Attack2", "Attack3", "Stagger", "FlinchHead", "FlinchBody", "FlinchBack", "Crumple", "Scent", "Listen", "Call", "Huddle", "Pant" })
                Add(name, clips.FirstOrDefault(c => c.name == name), false);
            go.AddComponent<EndingBeast>().Configure(takes.ToArray(), Made("Spit", "SCP/Ending/BeastSpit"));
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        }
        finally { Object.DestroyImmediate(go); }
    }

    static IEnumerable<AnimationClip> Clips(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview"));

    /// <summary>Stands one that is placed in a scene as it stands in the chamber, for whoever takes its picture.</summary>
    public static void Stand(Transform beast)
    {
        var clip = Clips(Fbx).FirstOrDefault(c => c.name == "Idle");
        if (clip == null) return;
        var (position, rotation) = (beast.position, beast.rotation);
        clip.SampleAnimation(beast.gameObject, 0f);
        beast.SetPositionAndRotation(position, rotation);
    }

    /// <summary>What SubjectMotion has to know of its takes.</summary>
    public static SubjectMotion.ClipInfo[] Measure()
    {
        var beast = AssetDatabase.LoadAssetAtPath<EndingBeast>(PrefabPath);
        return beast == null ? new SubjectMotion.ClipInfo[0] : beast.Takes.Where(t => t.clip != null).Select(t => new SubjectMotion.ClipInfo
        {
            State = t.name, Length = t.clip.length, Loops = t.loops, Stride = t.stride > 0f ? t.stride / t.clip.length : 0f,
        }).ToArray();
    }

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
        if (slot != null && slot.name == "scp939_teeth") return Made("Tooth", "SCP/Ending/BeastTooth");
        var subject = (ModelImporter)AssetImporter.GetAtPath(SubjectAnimationBuilder.Scp939Fbx);
        var match = subject.GetExternalObjectMap().FirstOrDefault(e => slot != null && e.Key.name == slot.name).Value as Material;
        return match != null ? match : slot;
    }

    /// <summary>A material of its own, made once with what its shader has for it; after that it is whoever changes it.</summary>
    static Material Made(string name, string shader)
    {
        string path = $"Assets/_Project/Materials/Ending/Beast_{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        material = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(material, path);
        return material;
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
