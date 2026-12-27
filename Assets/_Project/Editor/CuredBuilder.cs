using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// SCP-049-2, whom CuredVisit walks up the halls during "The Cured". The body is Studio New Punch's free
/// zombie; he walks and stands on the project's own motion capture (the "Zombie" and "LimpLeft" styles of
/// 100STYLE), and only what that lacks, the blow, the flinch and a twitch, is Kevin Iglesias' free pack.
/// Both packs are under _Licensed (StorePacks), and so is everything made here. Without them
/// <see cref="Prefab"/> is null and the room does as it did: he is heard at the door and never seen.
/// </summary>
public static class CuredBuilder
{
    const string Model = StorePacks.Dir + "Cured/Model/ZombieMale_AAB.fbx";
    const string Skins = StorePacks.Dir + "Cured/Model/Materials/URP/";
    const string Moves = StorePacks.Dir + "ZombieAnimations/Animations/Zombie@";
    const string Built = StorePacks.Dir + "Built/";
    const string PrefabPath = Built + "SCP_049_2.prefab";

    /// <summary>The prefab, made if it is not there yet; null without the packs.</summary>
    public static CuredBody Prefab()
    {
        var made = AssetDatabase.LoadAssetAtPath<CuredBody>(PrefabPath);
        return made != null ? made : Build();
    }

    [MenuItem("Tools/Experiments/Build SCP-049-2")]
    public static void BuildMenu() => Debug.Log(Build() != null ? "SCP-049-2 built." : "SCP-049-2 needs the packs Cured and ZombieAnimations (Tools/AssetStore/unpack_packs.py).");

    public static CuredBody Build()
    {
        if (!File.Exists(Model) || !File.Exists(Moves + "Attack01.fbx")) return null;
        Directory.CreateDirectory(Built);
        var controller = Controller(out var swing);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        go.name = "SCP_049_2";
        try
        {
            var animator = go.GetComponent<Animator>();
            var bones = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            // As it stands bound the face looks straight ahead: remember which of the bone's own axes that is.
            var head = bones["head"];
            var forward = Quaternion.Inverse(head.rotation) * go.transform.forward;
            var side = Quaternion.Inverse(head.rotation) * go.transform.right;

            var skin = Skin("Body", "ZombieMale_Body_MAT_URP", new Color(1.05f, 1.2f, 1.28f), 0.7f);
            var face = Skin("Head", "ZombieMale_Head_V1_MAT 1", new Color(1.1f, 1.25f, 1.32f), 0.75f);
            var shirt = Skin("Shirt", "ZombieMale_Shirt_MAT_URP", new Color(1.35f, 1.42f, 1.45f), 0.45f);
            var trousers = Skin("Trousers", "ZombieMale_LowerBody_MAT_URP", new Color(0.55f, 0.56f, 0.55f), 0.45f);
            var eyes = Skin("Eyes", "Zombie_Eyes_MAT_URP", new Color(0.95f, 0.97f, 0.92f), 1f);
            var teeth = Skin("Teeth", null, new Color(0.42f, 0.36f, 0.25f), 0.55f);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? skin
                    : m.name.Contains("Teeth") ? teeth : m.name.Contains("Eyes") ? eyes : m.name.Contains("Head") ? face
                    : m.name.Contains("Shirt") ? shirt : m.name.Contains("LowerBody") ? trousers : skin).ToArray();
                // The halls' lamps, the room's, and the glow on his face alone (CuredVisit).
                r.renderingLayerMask = 3u | (1u << 6);
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
            }

            // While he still stands as he was bound.
            var badge = Badge(bones["spine_03"], go.transform);

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var feet = new[] { bones["foot_l"], bones["foot_r"] };
            var gaits = new[] { ("Shamble", "Stand", "Zombie"), ("Limp", "Lean", "LimpLeft") }.Select(g => new CuredBody.Gait
            {
                walk = g.Item1, stand = g.Item2, stride = SubjectAnimationBuilder.Stride(go, SubjectAnimationBuilder.Captured(g.Item3), feet),
                reach = Reach(go, SubjectAnimationBuilder.Captured(g.Item3 + "Stand"), bones["hand_l"], bones["hand_r"]),
            }).ToArray();
            var (contact, right) = Blow(go, swing, bones["pelvis"], bones["hand_l"], bones["hand_r"]);

            var uniform = new[] { Find(go, "Male_Shirt_LongSleeve_Open"), badge };
            // Saved as it would be found: standing, not with its arms out.
            SubjectAnimationBuilder.Captured("ZombieStand").SampleAnimation(go, 0f);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var body = go.AddComponent<CuredBody>();
            body.Configure(animator, gaits, uniform, go.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial == skin || r.sharedMaterial == face).ToArray(),
                bones.TryGetValue("unrealJaw_M", out var jaw) ? jaw : null, forward, side, swing.length, contact, right);
            var saved = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Debug.Log($"SCP-049-2: strides {string.Join(", ", gaits.Select(g => g.stride.ToString("0.00")))} m/s, lands a {(right ? "right" : "left")} hand after {contact:0.00} s, stands {string.Join(", ", gaits.Select(g => g.reach.ToString("0.00")))} m from the glass.");
            return saved.GetComponent<CuredBody>();
        }
        finally { Object.DestroyImmediate(go); }
    }

    static GameObject Find(GameObject go, string name) => go.GetComponentsInChildren<Transform>(true).First(t => t.name == name).gameObject;

    static AnimatorController Controller(out AnimationClip swing)
    {
        var path = Built + "SCP_049_2.controller";
        // Emptied and filled again rather than made anew: the prefab and the rooms go on pointing at it.
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        else
        {
            controller.layers = new AnimatorControllerLayer[0];
            foreach (var part in AssetDatabase.LoadAllAssetsAtPath(path)) if (part != null && part != controller) Object.DestroyImmediate(part, true);
            controller.AddLayer("Base Layer");
        }
        var machine = controller.layers[0].stateMachine;
        AnimationClip Pack(string file) => SubjectAnimationBuilder.Find(Moves + file + ".fbx", null);
        swing = Pack("Attack01");
        foreach (var (name, clip) in new[]
        {
            ("Stand", SubjectAnimationBuilder.Captured("ZombieStand")), ("Shamble", SubjectAnimationBuilder.Captured("Zombie")),
            ("Lean", SubjectAnimationBuilder.Captured("LimpLeftStand")), ("Limp", SubjectAnimationBuilder.Captured("LimpLeft")),
            ("Twitch", Pack("Idle01_Action01")), ("Fall", Pack("Death01_A")),
        })
        {
            if (clip == null) { Debug.LogWarning("SCP-049-2 has no clip for " + name); continue; }
            var state = machine.AddState(name);
            state.motion = clip;
            state.iKOnFeet = true;
            state.writeDefaultValues = true;
            if (name == "Stand") machine.defaultState = state;
        }

        // The blow lunges a step and a half, which would put him through the window: only the body from the
        // waist up strikes, and the legs go on standing as they were captured.
        var waist = new AvatarMask { name = "From the waist up" };
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            waist.SetHumanoidBodyPartActive(part, part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm
                or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers);
        }
        AssetDatabase.AddObjectToAsset(waist, controller);
        var strikes = new AnimatorStateMachine { name = "Strikes", hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(strikes, controller);
        strikes.defaultState = strikes.AddState("None");
        foreach (var (name, clip) in new[] { ("Beat", swing), ("Flinch", Pack("Damage01")) })
        {
            var state = strikes.AddState(name);
            state.motion = clip;
            // And back to how he stood.
            var back = state.AddTransition(strikes.defaultState);
            back.hasExitTime = true;
            back.exitTime = 0.72f;
            back.hasFixedDuration = true;
            back.duration = 0.35f;
        }
        controller.AddLayer(new AnimatorControllerLayer { name = "Strikes", stateMachine = strikes, avatarMask = waist, defaultWeight = 1f, blendingMode = AnimatorLayerBlendingMode.Override });
        AssetDatabase.SaveAssets();
        return controller;
    }

    /// <summary>How far in front of him his hands are as he stands: at a window they lie on the glass.</summary>
    static float Reach(GameObject go, AnimationClip stand, params Transform[] hands)
    {
        stand.SampleAnimation(go, 0f);
        float far = hands.Max(h => go.transform.InverseTransformPoint(h.position).z) + 0.1f;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return Mathf.Clamp(far, 0.5f, 0.75f);
    }

    /// <summary>When in the blow the hand is farthest out in front of his hips, and which hand.</summary>
    static (float seconds, bool right) Blow(GameObject go, AnimationClip swing, Transform hips, Transform left, Transform right)
    {
        var best = (seconds: swing.length * 0.4f, metres: 0f, right: true);
        for (int i = 0; i <= 60; i++)
        {
            float t = swing.length * i / 60f;
            swing.SampleAnimation(go, t);
            foreach (var hand in new[] { left, right })
            {
                float z = go.transform.InverseTransformDirection(hand.position - hips.position).z;
                if (z > best.metres) best = (t, z, hand == right);
            }
        }
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return (best.seconds, best.right);
    }

    /// <summary>One of the pack's materials, paler and dirtier, and shut off from the scene's reflections (he is lit by lamps alone).</summary>
    static Material Skin(string name, string from, Color tint, float smoothness)
    {
        var path = $"{Built}SCP_049_2_{name}.mat";
        var source = from != null ? AssetDatabase.LoadAssetAtPath<Material>($"{Skins}{from}.mat") : null;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
        if (source != null) { mat.shader = source.shader; mat.CopyPropertiesFromMaterial(source); }
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// The badge the reader reported: a white card on his chest with a photograph and a bar of colour. No
    /// words on it, for it is never near enough to read; the terminal says whose it is.
    /// </summary>
    static GameObject Badge(Transform chest, Transform root)
    {
        var card = new GameObject("Badge");
        void Part(string name, Vector3 at, Vector3 size, Color colour)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.name = name;
            p.transform.SetParent(card.transform, false);
            p.transform.localPosition = at;
            p.transform.localScale = size;
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = Skin("Badge" + name, null, colour, 0.6f);
            r.renderingLayerMask = 3u | (1u << 6);
        }
        Part("Card", Vector3.zero, new Vector3(0.062f, 0.09f, 0.003f), new Color(0.78f, 0.78f, 0.72f));
        Part("Photo", new Vector3(0f, 0.012f, 0.002f), new Vector3(0.032f, 0.038f, 0.002f), new Color(0.2f, 0.19f, 0.18f));
        Part("Bar", new Vector3(0f, -0.028f, 0.002f), new Vector3(0.05f, 0.012f, 0.002f), new Color(0.45f, 0.05f, 0.04f));
        Part("Clip", new Vector3(0f, 0.052f, 0f), new Vector3(0.016f, 0.02f, 0.006f), new Color(0.25f, 0.25f, 0.25f));
        // On his left breast, lying on the shirt, a little askew.
        card.transform.SetPositionAndRotation(root.TransformPoint(new Vector3(-0.115f, 1.27f, 0.155f)), root.rotation * Quaternion.Euler(-14f, -16f, 9f));
        card.transform.SetParent(chest, true);
        return card;
    }
}
