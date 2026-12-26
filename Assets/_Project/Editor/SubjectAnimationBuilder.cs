using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// The subjects' rigged models and animations: import settings, materials and one animator controller
/// each, with a state per clip named as SubjectMotion and SubjectProfile.Reactions play them.
///
/// The rigs of 049, 106 and 650 are baked from the asset pack's .blend files by
/// Tools/Blender/bake_subjects.py; 939's FBX already holds its takes. 049 and 106 import as
/// humanoids, so any humanoid clip (motion capture included) can be put on them: add a row naming its
/// asset to their table. Their walks and stances are motion capture from the 100STYLE dataset (CC BY 4.0),
/// baked into MocapFbx by Tools/Blender/bake_mocap.py. A row may also name a clip under LicensedDir, which is kept out of git because
/// its licence forbids sharing the files; where it is missing the row falls back to the subject's own take.
/// </summary>
public static class SubjectAnimationBuilder
{
    const string Models = "Assets/_Project/Models/";
    const string ControllerDir = "Assets/_Project/Scenes/Experiments/Generated";
    /// <summary>Clips that may be used in the game but not redistributed as files (ignored by git).</summary>
    const string LicensedDir = "Assets/_Licensed/KevinIglesias/";

    /// <summary>Motion capture on a bare skeleton, a take per clip: "The 100STYLE Dataset", Ian Mason, CC BY 4.0.</summary>
    const string MocapFbx = Models + "Mocap/Mocap_100STYLE.fbx";

    /// <summary>Raise it when the way clips are imported changes, so models already imported are done again.</summary>
    const string Recipe = "SubjectAnimationBuilder 6";

    public const string Scp939Fbx = Models + "SCP 939/SCP_939.fbx";
    public const string Scp049Fbx = Models + "SCP 049/SCP_049_Rigged.fbx";
    public const string Scp650Fbx = Models + "SCP 650/SCP_650_Rigged.fbx";
    public const string Scp106Fbx = Models + "SCP 106/SCP_106_Rigged.fbx";

    /// <summary>One animator state: the subject's own take, or a humanoid clip from elsewhere.</summary>
    sealed class Clip
    {
        public string State, Take, Licensed, Inside, Mocap;
        public bool Loop;
        public bool Mirror;
        public float Speed = 1f;
        /// <summary>The part of a long clip that is wanted, in seconds, if not all of it.</summary>
        public float From, To;
    }

    static Clip Own(string state, bool loop, string take = null, float speed = 1f) => new Clip { State = state, Take = take ?? state, Loop = loop, Speed = speed };
    static Clip Package(string state, bool loop, string file, string fallback, bool mirror = false, float speed = 1f) =>
        new Clip { State = state, Take = fallback, Licensed = file, Loop = loop, Mirror = mirror, Speed = speed };

    /// <summary>A motion-captured idle of Morro Motion's pack: the file, and the name of the clip in it.</summary>
    static Clip Fidget(string state, string file, string inside, string fallback, float from = 0f, float to = 0f) =>
        new Clip { State = state, Take = fallback, Licensed = "../AssetStore/IdleMocap/Animations/" + file, Inside = inside, From = from, To = to };

    static Clip Captured(string state, string take, string fallback) => new Clip { State = state, Take = fallback, Mocap = take, Loop = true };

    // ---------------------------------------------------------------- what each subject can do

    static readonly Clip[] Scp939Clips =
    {
        Own("Idle", true), Own("Walking", true), Own("Running", true), Own("Sleeping", true),
        Own("Attack1", false), Own("Attack2", false), Own("Attack3", false),
        Own("Stagger", false, "FullStagger"), Own("FlinchHead", false, "AddStagger1"), Own("FlinchBody", false, "AddStagger2"), Own("FlinchBack", false, "AddStagger3"),
        Own("Crumple", false, "Die"), Own("Down", true, "Dead"), Own("Leap", false, "VentLeap"),
        Own("Listen", true, "HearSound"), Own("Call", true, "Vocalize"), Own("Scent", true, "IdleAction1"),
    };

    static readonly Clip[] Scp049Clips =
    {
        Own("Idle", true), Own("Walking", true), Own("Examine", false), Own("Beckon", false),
        Own("BackTurned", true), Own("Reveal", false), Own("TouchBeak", false),
        Package("Talk1", false, "HumanM@Talk01", "Beckon"), Package("Talk2", false, "HumanM@Talk02", "Beckon"), Package("Talk3", false, "HumanM@Talk03", "TouchBeak"),
        Package("Ask1", false, "HumanM@Question01", "Beckon"), Package("Ask2", false, "HumanM@Question02", "TouchBeak"),
        Package("Bow", false, "HumanM@Reverence01", "TouchBeak"), Package("Refuse", false, "HumanM@HeadShake01", "TouchBeak"),
        Package("Rebuke", false, "HumanM@Angry01", "Beckon"), Package("Offended", false, "HumanM@Angry02", "Beckon"),
        Package("Recoil", false, "HumanM@Fear01", "TouchBeak"), Package("Ail", false, "HumanM@Pain01", "TouchBeak"),
        Package("Operate", true, "HumanM@SkinningTable01_R - Loop", "Idle"),
        Captured("Stroll", "Monk", "Walking"), Captured("StandFolded", "MonkStand", "Idle"),
        Captured("Pace", "ArmsBehindBack", "Walking"), Captured("StandBehind", "ArmsBehindBackStand", "Idle"),
        Captured("Stalk", "Stiff", "Walking"), Captured("StandStiff", "StiffStand", "Idle"),
        Captured("Reach", "InTheDark", "Walking"),
        // Between its rounds it is only a man waiting: it looks about, nods, greets, suffers the cold and the air.
        Fidget("LookAbout", "Looking_Around_01_MB_v01", "Looking_Around_Idle_01", "Idle"),
        Fidget("Greet", "Greeting_Stance_MB_v02", "Greet_Straight", "Beckon"), Fidget("Nod", "Greeting_Stance_MB_v02", "Nod_Straight", "TouchBeak"),
        Fidget("Chill1", "Cold_Idle_01_MB_v01", "Cold_Idle_01", "Idle"), Fidget("Chill2", "Cold_Idle_02_MBv01", "Cold_Idle_02", "Idle"),
        Fidget("Cough", "Coughing_Idle_MB_v01", "Coughing_Idle", "TouchBeak", 2.6f, 8.2f),
    };

    /// <summary>The walks and stances SCP-049-2 borrows (CuredBuilder).</summary>
    static readonly string[] CuredTakes = { "Zombie", "ZombieStand", "LimpLeft", "LimpLeftStand" };

    static readonly Clip[] Scp106Clips =
    {
        Own("Idle", true), Own("IdleOld", true), Own("Walking", true), Own("Shamble", true), Own("Creep", true),
        Own("Attack", false), Own("Spit", false), Own("SpitLong", false),
        Own("FloorDespawn", false), Own("FloorEmerge", false), Own("FloorEmergeSlow", false), Own("WallEmerge", false), Own("ShockDespawn", false),
        Own("LookLeft", false), Own("LookRight", false), Own("LookUp", false), Own("LookDown", false),
        Captured("Totter", "Old", "Shamble"), Captured("StandOld", "OldStand", "IdleOld"),
        Captured("Drag", "DragLeftLeg", "Shamble"), Captured("StandDrag", "DragLeftLegStand", "Idle"),
        Captured("Grasp", "Zombie", "Creep"), Captured("StandGrasp", "ZombieStand", "Idle"),
    };

    static readonly Clip[] Scp650Clips = Enumerable.Range(1, 14).Select(i => Own($"Pose{i:00}", true)).ToArray();

    // Unity's humanoid bones and what the two rigs call them. L and R follow.
    static readonly (string human, string bone)[] Middle =
    {
        ("Hips", "Hips"), ("Spine", "Spine1"), ("Chest", "Spine2"), ("Neck", "Neck"), ("Head", "Head"),
    };
    static readonly (string human, string bone)[] Sided =
    {
        ("Shoulder", "Shoulder"), ("UpperArm", "UpArm"), ("LowerArm", "DownArm"), ("Hand", "Hand"),
        ("UpperLeg", "Thigh"), ("LowerLeg", "Shin"), ("Foot", "Foot"), ("Toes", "Toe"),
        (" Thumb Proximal", "Thumb1"), (" Thumb Intermediate", "Thumb2"), (" Thumb Distal", "Thumb3"),
        (" Index Proximal", "Index1"), (" Index Intermediate", "Index2"), (" Index Distal", "Index3"),
        (" Middle Proximal", "Middle1"), (" Middle Intermediate", "Middle2"), (" Middle Distal", "Middle3"),
        (" Ring Proximal", "Ring1"), (" Ring Intermediate", "Ring2"), (" Ring Distal", "Ring3"),
        (" Little Proximal", "Pinky1"), (" Little Intermediate", "Pinky2"), (" Little Distal", "Pinky3"),
    };

    // ---------------------------------------------------------------- entry points

    [MenuItem("Tools/Experiments/Build Subject Animations", priority = 20)]
    public static void BuildAll()
    {
        ImportMocap();
        foreach (var profile in SubjectCatalog.Subjects) Build(profile.Id);
        AssetDatabase.SaveAssets();
    }

    public static string Fbx(SubjectId id) => id switch
    {
        SubjectId.Scp939 => Scp939Fbx,
        SubjectId.Scp049 => Scp049Fbx,
        SubjectId.Scp650 => Scp650Fbx,
        _ => Scp106Fbx,
    };

    static Clip[] Clips(SubjectId id) => id switch
    {
        SubjectId.Scp939 => Scp939Clips,
        SubjectId.Scp049 => Scp049Clips,
        SubjectId.Scp650 => Scp650Clips,
        _ => Scp106Clips,
    };

    static string ControllerPath(SubjectId id) => $"{ControllerDir}/{id}.controller";

    /// <summary>Imports a subject's model and clips, makes its materials and builds its controller.</summary>
    public static AnimatorController Build(SubjectId id)
    {
        bool human = id == SubjectId.Scp049 || id == SubjectId.Scp106;
        var fbx = Fbx(id);
        if (!File.Exists(fbx))
        {
            Debug.LogWarning($"No rigged model for {SubjectCatalog.Of(id).Designation} at {fbx}. Bake it with Tools/Blender/bake_subjects.py.");
            return null;
        }
        Import(fbx, Clips(id), human, Materials(id), id == SubjectId.Scp939 ? "939_Rig|939_" : "Rig|");
        return Controller(id);
    }

    /// <summary>Imports the motion capture as humanoid loops. Without it those states play the subject's own takes.</summary>
    static void ImportMocap()
    {
        if (!File.Exists(MocapFbx))
        {
            Debug.LogWarning($"No motion capture at {MocapFbx}. Bake it with Tools/Blender/bake_mocap.py.");
            return;
        }
        var takes = Scp049Clips.Concat(Scp106Clips).Where(c => c.Mocap != null).Select(c => c.Mocap).Concat(CuredTakes).Distinct().Select(t => Own(t, true)).ToArray();
        Import(MocapFbx, takes, true, new (string, Material)[0], "Rig|");
    }

    /// <summary>Gives a placed subject model its animator, playing its own controller.</summary>
    public static Animator Animate(Transform subject, SubjectId id)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath(id));
        if (controller == null) controller = Build(id);
        if (controller == null) return null;
        var animator = subject.GetComponent<Animator>();
        if (animator == null) animator = subject.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Fbx(id)).OfType<Avatar>().FirstOrDefault();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        return animator;
    }

    /// <summary>The state a subject stands in before anything happens.</summary>
    static string Rest(SubjectId id) => id == SubjectId.Scp650 ? "Pose10" : "Idle";

    /// <summary>
    /// Stands a placed model in its rest pose, so the scene, the shadow on the wall and the menu's
    /// previews don't show it as it was bound.
    /// </summary>
    public static void Stand(Transform subject, SubjectId id)
    {
        var clip = State(id, Rest(id))?.motion as AnimationClip;
        if (clip == null) return;
        var (position, rotation) = (subject.position, subject.rotation);
        clip.SampleAnimation(subject.gameObject, 0f);
        subject.SetPositionAndRotation(position, rotation);
    }

    static AnimatorState State(SubjectId id, string name)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath(id));
        return controller != null ? controller.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) : null;
    }

    /// <summary>
    /// What SubjectMotion has to know of each state, measured on the model at the size it is placed:
    /// how long it lasts, whether it loops, and how fast the planted feet pass under it, which is the
    /// speed the walk has to be played at to stay on the ground.
    /// </summary>
    public static SubjectMotion.ClipInfo[] Measure(Transform subject, SubjectId id)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath(id));
        if (controller == null) return new SubjectMotion.ClipInfo[0];
        // The walks are the states a manner walks with.
        var walks = new HashSet<string>(SubjectCatalog.Of(id).Manners.Where(m => m?.Walks != null).Select(m => m.Walks)) { "Walking" };
        var probe = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(id)));
        probe.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            probe.transform.localScale = subject.lossyScale;
            Animate(probe.transform, id);
            var feet = probe.GetComponentsInChildren<Transform>()
                .Where(t => t.name == "Foot.L" || t.name == "Foot.R" || (id == SubjectId.Scp939 && (t.name == "Hand.L" || t.name == "Hand.R"))).ToArray();
            return controller.layers[0].stateMachine.states.Select(s => s.state).Where(s => s.motion is AnimationClip).Select(s =>
            {
                var clip = (AnimationClip)s.motion;
                bool walk = walks.Contains(s.name);
                return new SubjectMotion.ClipInfo
                {
                    State = s.name, Length = clip.length / Mathf.Max(0.01f, s.speed), Loops = clip.isLooping,
                    Stride = walk ? Stride(probe, clip, feet) * s.speed : 0f,
                };
            }).ToArray();
        }
        finally { Object.DestroyImmediate(probe); }
    }

    /// <summary>The speed of the feet that are on the ground, backwards under the body.</summary>
    internal static float Stride(GameObject probe, AnimationClip clip, Transform[] feet)
    {
        const int Samples = 48;
        var path = new Vector3[feet.Length, Samples + 1];
        for (int i = 0; i <= Samples; i++)
        {
            clip.SampleAnimation(probe, clip.length * i / Samples);
            for (int f = 0; f < feet.Length; f++) path[f, i] = feet[f].position;
        }
        if (feet.Length == 2)
        {
            // On two legs one foot always bears the weight, and that one goes back the fastest: the other is
            // swinging forward, however low. The value above the middle leaves out the steps from foot to foot.
            var back = new List<float>();
            for (int i = 0; i < Samples; i++) back.Add(Mathf.Max(path[0, i].z - path[0, i + 1].z, path[1, i].z - path[1, i + 1].z));
            back.Sort();
            return Mathf.Max(0f, back[Samples * 2 / 3]) * Samples / clip.length;
        }
        float sum = 0f;
        int count = 0;
        for (int f = 0; f < feet.Length; f++)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i <= Samples; i++) { low = Mathf.Min(low, path[f, i].y); high = Mathf.Max(high, path[f, i].y); }
            for (int i = 0; i < Samples; i++)
            {
                if (path[f, i].y > low + (high - low) * 0.25f) continue;
                sum += path[f, i].z - path[f, i + 1].z;
                count++;
            }
        }
        return count > 0 ? Mathf.Abs(sum / count) * Samples / clip.length : 0f;
    }

    // ---------------------------------------------------------------- import

    static void Import(string fbx, Clip[] table, bool human, (string slot, Material material)[] materials, string takePrefix)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        var wanted = human ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;
        var takes = importer.importedTakeInfos;
        var clips = new List<ModelImporterClipAnimation>();
        foreach (var row in table.Where(c => c.Take != null).GroupBy(c => c.Take).Select(g => g.OrderBy(c => c.Licensed != null || c.Mocap != null).First()))
        {
            var take = takes.FirstOrDefault(t => t.name == takePrefix + row.Take || t.name == row.Take);
            if (string.IsNullOrEmpty(take.name))
            {
                Debug.LogWarning($"{Path.GetFileName(fbx)} has no take {row.Take}.");
                continue;
            }
            clips.Add(new ModelImporterClipAnimation
            {
                name = row.Take,
                takeName = take.name,
                firstFrame = Mathf.Round(take.startTime * take.sampleRate),
                lastFrame = Mathf.Max(Mathf.Round(take.stopTime * take.sampleRate), Mathf.Round(take.startTime * take.sampleRate) + 1f),
                loopTime = row.Loop && row.Licensed == null && row.Mocap == null,
                // Everything the body does stays in the pose: SubjectMotion moves the object itself.
                lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
            });
        }

        // What is simulated as cloth is read by the game (ClothPattern).
        bool cloth = fbx == Scp049Fbx;
        string recipe = cloth ? Recipe + ", cloth" : Recipe;
        bool same = importer.animationType == wanted && importer.userData == recipe
            && importer.clipAnimations.Select(Signature).SequenceEqual(clips.Select(Signature))
            && (!human || importer.humanDescription.human.Length > 0);
        var remaps = importer.GetExternalObjectMap();
        bool dressed = materials.All(m => remaps.TryGetValue(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.slot), out var o) && o == m.material);
        if (same && dressed) return;

        foreach (var (slot, material) in materials)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), material);
        // The baked rigs come in standing upright, without Blender's quarter turn on their root.
        importer.bakeAxisConversion = fbx != Scp939Fbx;
        if (human)
        {
            // Read the rig as it is first; the avatar is described from it.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.SaveAndReimport();
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = Describe(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        }
        else
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
        importer.isReadable = cloth;
        importer.importLights = false;
        importer.importCameras = false;
        importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        importer.animationRotationError = 0.2f;
        importer.animationPositionError = 0.2f;
        if (human)
        {
            // The robes, the shawl, the jaw and the face are not part of a humanoid: keep their own curves.
            var mask = ExtraBones(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), importer.humanDescription);
            foreach (var clip in clips)
            {
                clip.maskType = ClipAnimationMaskType.CreateFromThisModel;
                clip.ConfigureClipFromMask(mask);
            }
            Object.DestroyImmediate(mask);
        }
        importer.clipAnimations = clips.ToArray();
        importer.userData = recipe;
        importer.SaveAndReimport();
    }

    static string Signature(ModelImporterClipAnimation c) => $"{c.name}|{c.takeName}|{c.firstFrame}|{c.lastFrame}|{c.loopTime}|{c.lockRootPositionXZ}";

    /// <summary>
    /// The whole humanoid body, and the transforms of only the bones it does not cover: a curve kept
    /// for a humanoid bone would be written over the retargeted pose.
    /// </summary>
    static AvatarMask ExtraBones(GameObject model, HumanDescription description)
    {
        var mapped = new HashSet<string>(description.human.Select(h => h.boneName));
        var skinned = new HashSet<string>(model.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.bones).Where(b => b != null).Select(b => b.name));
        var mask = new AvatarMask();
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, true);
        mask.AddTransformPath(model.transform, true);
        for (int i = 0; i < mask.transformCount; i++)
        {
            var name = mask.GetTransformPath(i).Split('/').Last();
            mask.SetTransformActive(i, skinned.Contains(name) && !mapped.Contains(name));
        }
        return mask;
    }

    /// <summary>
    /// A humanoid avatar for the baked rigs: which bone is which, and the skeleton stood in a T-pose
    /// (arms straight out, legs straight down), which Unity measures every retargeted clip against.
    /// </summary>
    static HumanDescription Describe(GameObject asset)
    {
        var model = Object.Instantiate(asset);
        model.name = asset.name;
        model.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>()) bones[t.name] = t;
            foreach (var side in new[] { "L", "R" })
            {
                float x = Mathf.Sign(bones["Hand." + side].position.x - model.transform.position.x);
                Point(bones["UpArm." + side], bones["DownArm." + side], Vector3.right * x);
                Point(bones["DownArm." + side], bones["Hand." + side], Vector3.right * x);
                if (bones.TryGetValue("Middle1." + side, out var finger)) Point(bones["Hand." + side], finger, Vector3.right * x);
                Point(bones["Thigh." + side], bones["Shin." + side], Vector3.down);
                Point(bones["Shin." + side], bones["Foot." + side], Vector3.down);
            }
            var human = new List<HumanBone>();
            void Map(string name, string bone)
            {
                if (bones.ContainsKey(bone)) human.Add(new HumanBone { humanName = name, boneName = bone, limit = new HumanLimit { useDefaultValues = true } });
            }
            foreach (var (h, b) in Middle) Map(h, b);
            foreach (var (h, b) in Sided)
            {
                Map("Left" + h, b + ".L");
                Map("Right" + h, b + ".R");
            }
            return new HumanDescription
            {
                human = human.ToArray(),
                skeleton = model.GetComponentsInChildren<Transform>().Select(t => new SkeletonBone
                {
                    name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale,
                }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
            };
        }
        finally { Object.DestroyImmediate(model); }
    }

    static void Point(Transform bone, Transform child, Vector3 direction) =>
        bone.rotation = Quaternion.FromToRotation(child.position - bone.position, direction) * bone.rotation;

    // ---------------------------------------------------------------- controllers

    /// <summary>One of the motion-captured loops.</summary>
    internal static AnimationClip Captured(string take) => Find(MocapFbx, take);

    internal static AnimationClip Find(string path, string name) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview") && (name == null || c.name == name));

    /// <summary>A clip of a store pack; the part of it that is wanted is cut in the pack's own import settings, which git ignores.</summary>
    static AnimationClip FromPack(Clip row)
    {
        var path = Path.GetFullPath($"{LicensedDir}{row.Licensed}.fbx").Replace('\\', '/').Substring(Path.GetFullPath(".").Length + 1);
        var whole = Find(path, row.Inside);
        if (whole == null || row.To <= row.From) return whole;
        if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return whole;
        var name = $"{row.State}_{Mathf.RoundToInt(row.From * 10f)}_{Mathf.RoundToInt(row.To * 10f)}";
        var part = Find(path, name);
        if (part != null) return part;
        // Two reads of the list give two copies of the clip: one stays as it is, the other becomes the part.
        var clips = importer.clipAnimations.Where(c => !c.name.StartsWith(row.State + "_")).ToList();
        var cut = importer.clipAnimations.FirstOrDefault(c => c.name == whole.name);
        if (cut == null) return whole;
        cut.lastFrame = Mathf.Min(cut.lastFrame, cut.firstFrame + row.To * whole.frameRate);
        cut.firstFrame += row.From * whole.frameRate;
        cut.name = name;
        cut.loopTime = cut.loopPose = false;
        clips.Add(cut);
        importer.clipAnimations = clips.ToArray();
        importer.SaveAndReimport();
        return Find(path, name) ?? whole;
    }

    static AnimatorController Controller(SubjectId id)
    {
        var path = ControllerPath(id);
        var fbx = Fbx(id);
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        foreach (var row in Clips(id))
        {
            var clip = row.Licensed != null ? FromPack(row) : null;
            if (row.Mocap != null) clip = Find(MocapFbx, row.Mocap);
            if (clip == null) clip = Find(fbx, row.Take);
            if (clip == null) continue;
            var state = machine.AddState(row.State);
            state.motion = clip;
            state.mirror = row.Mirror && clip.isHumanMotion;
            state.speed = row.Speed;
            state.iKOnFeet = clip.isHumanMotion;
            state.writeDefaultValues = true;
            if (row.State == Rest(id)) machine.defaultState = state;
        }
        return controller;
    }

    // ---------------------------------------------------------------- materials

    static (string slot, Material material)[] Materials(SubjectId id)
    {
        switch (id)
        {
            case SubjectId.Scp049:
                // Its robe is one sheet of cloth: where it isn't simulated (SubjectCloak gives it a lining) it is seen from both sides.
                var clothes = Surface(id, "SCP049_Clothes", "049_Textures/SCP049_low_SCP049_clothes", new Color(1f, 1f, 1f), 0.55f);
                clothes.SetFloat("_Cull", 0f);
                clothes.doubleSidedGI = true;
                return new[]
                {
                    ("SCP049_clothes", clothes),
                    ("SCP049_headTex", Surface(id, "SCP049_Head", "049_Textures/SCP049_low_SCP049_headTex", Color.white, 0.7f)),
                };
            case SubjectId.Scp106:
                return new[]
                {
                    ("Skin", Surface(id, "SCP106_Skin", "106_Textures/SCP106_low2_phong1", Color.white, 0.9f)),
                    ("Clothes", Surface(id, "SCP106_Clothes", "106_Textures/SCP106_low_clothes_phong2", Color.white, 0.75f)),
                };
            case SubjectId.Scp650:
                // Black, with the wear on its edges only just showing.
                return new[] { ("650", Surface(id, "SCP650_Body", "650_Textures/650", new Color(0.9f, 0.92f, 1f), 0.5f)) };
            default:
                return new (string, Material)[0];
        }
    }

    /// <summary>A URP material from one of the asset pack's texture sets (metal-smoothness workflow).</summary>
    static Material Surface(SubjectId id, string name, string set, Color tint, float smoothness)
    {
        var folder = Path.GetDirectoryName(Fbx(id)).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder + "/Materials")) AssetDatabase.CreateFolder(folder, "Materials");
        var path = $"{folder}/Materials/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        Texture2D Map(string suffix) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{set}_{suffix}.png");
        var albedo = Map("AlbedoTransparency") ?? Map("Base_Color");
        // 650's set has both conventions; Unity reads the OpenGL one.
        var normal = Map("Normal_OpenGL") ?? Map("Normal");
        var metal = Map("MetallicSmoothness");
        var glow = Map("Emission");
        if (normal != null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) is TextureImporter t && t.textureType != TextureImporterType.NormalMap)
        {
            t.textureType = TextureImporterType.NormalMap;
            t.SaveAndReimport();
        }
        material.SetTexture("_BaseMap", albedo);
        material.SetColor("_BaseColor", tint);
        material.SetTexture("_BumpMap", normal);
        if (normal != null) material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_MetallicGlossMap", metal);
        if (metal != null) material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.SetFloat("_Smoothness", smoothness);
        material.SetTexture("_EmissionMap", glow);
        if (glow != null)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", Color.white);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(material);
        return material;
    }
}
