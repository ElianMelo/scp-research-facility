using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds review scenes for the split Tripo kits (see TripoKitTools).
/// Lineup: one row per kit, every part labelled, with a 1.8 m capsule for scale.
/// </summary>
public static class TripoReviewScenes
{
    const string TripoRoot = "Assets/_Project/Models/Tripo";
    const string SceneDir = "Assets/_Project/Scenes/AssetReview";

    // Tripo normalises each export so the whole kit fits in 1 m, and sizes inside a kit are
    // not consistent. For review, each kit is scaled so its largest part matches a real size (m).
    static readonly Dictionary<string, float> LargestPartSize = new Dictionary<string, float>
    {
        { "A1", 0.15f }, { "A2", 0.40f }, { "A3", 0.45f }, { "B", 1.60f },
        { "C", 2.40f }, { "C2", 2.40f }, { "D1", 2.30f }, { "D2", 0.60f },
        { "D3", 1.20f }, { "E1", 1.60f }, { "E2", 1.40f }, { "E3", 1.60f },
        { "F1", 1.60f }, { "F2", 0.15f }, { "F3", 0.35f }, { "F4", 1.35f }, { "F5", 0.55f },
        { "F6", 1.20f }, { "F7", 0.70f }, { "F8", 1.80f }, { "F9", 0.90f }, { "F10", 0.45f },
        // SCP-049 phonetic experiment
        { "G1", 0.48f }, { "G2", 0.45f }, { "G3", 1.80f }, { "G4", 1.80f }, { "G5", 1.80f },
        { "G6", 0.60f }, { "G7", 2.00f },
        // SCP-650 radiological experiment
        { "H1", 0.40f }, { "H2", 0.40f }, { "H3", 0.40f }, { "H4", 1.80f }, { "H5", 1.60f },
        { "H6", 2.20f }, { "H7", 1.90f }, { "H8", 1.00f },
        // Facility architecture and decoration
        { "I1", 3.00f }, { "I2", 2.00f }, { "I3", 2.60f }, { "I4", 3.00f },
        { "J1", 2.00f }, { "J2", 2.00f }, { "J3", 1.60f },
        { "K1", 0.60f }, { "K2", 0.45f }, { "K3", 1.30f }, { "K4", 1.90f }, { "K5", 0.45f }, { "K6", 1.00f },
        // SCP-106 chemical experiment
        { "L1", 0.60f }, { "L2", 1.20f }, { "L3", 1.20f }, { "L4", 1.40f },
        { "L5", 0.70f }, { "L6", 1.50f }, { "L7", 1.80f }, { "L8", 2.00f }, { "L9", 1.85f },
        // Regenerated one object per export (Ultra mesh, 4K textures) for the parts seen up close
        { "M01", 0.06f }, { "M02", 0.22f }, { "M03", 0.30f }, { "M04", 0.20f }, { "M05", 0.28f },
        { "M06", 0.09f }, { "M07", 0.10f }, { "M08", 0.20f }, { "M09", 0.08f }, { "M10", 0.34f },
        { "M11", 0.34f }, { "M12", 0.22f }, { "M13", 0.21f }, { "M14", 0.10f }, { "M15", 0.14f },
        { "M16", 0.27f }, { "M17", 1.00f }, { "M18", 0.31f }, { "M19", 0.50f }, { "M20", 0.35f },
        { "M21", 0.67f }, { "M22", 1.70f }, { "M23", 1.05f }, { "M24", 1.90f },
    };

    public static Dictionary<string, List<GameObject>> LoadKits()
    {
        var kits = new Dictionary<string, List<GameObject>>();
        if (!AssetDatabase.IsValidFolder(TripoRoot)) return kits;
        foreach (var kitDir in AssetDatabase.GetSubFolders(TripoRoot).OrderBy(d => d))
        {
            var partsDir = kitDir + "/Parts";
            if (!AssetDatabase.IsValidFolder(partsDir)) continue;
            var parts = AssetDatabase.FindAssets("t:Prefab", new[] { partsDir })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
            if (parts.Count > 0) kits[Path.GetFileName(kitDir)] = parts;
        }
        return kits;
    }

    public static Bounds PartBounds(GameObject prefab) =>
        prefab.GetComponent<MeshFilter>().sharedMesh.bounds;

    /// <summary>Kit folder names look like "Tripo_A1_Buttons"; the key is "A1".</summary>
    public static float KitScale(string kitName, IEnumerable<GameObject> parts)
    {
        var key = kitName.Split('_').ElementAtOrDefault(1) ?? "";
        float largest = parts.Max(p => { var s = PartBounds(p).size; return Mathf.Max(s.x, s.y, s.z); });
        return LargestPartSize.TryGetValue(key, out var target) && largest > 0 ? target / largest : 1f;
    }

    [MenuItem("Tools/Tripo/Build Lineup Scene")]
    public static string BuildLineup()
    {
        var kits = LoadKits();
        if (kits.Count == 0) return "No split kits found under " + TripoRoot;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var floorMat = GetOrCreateMaterial("Review_Floor", new Color(0.18f, 0.18f, 0.18f));
        var refMat = GetOrCreateMaterial("Review_Reference", new Color(0.2f, 0.45f, 0.8f));

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "Floor";
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // Rows run away from the camera along +Z, so labels lying on the floor read left to right.
        var root = new GameObject("TripoLineup").transform;
        float z = 0f, maxX = 0f;
        foreach (var kv in kits)
        {
            float scale = KitScale(kv.Key, kv.Value);
            float largest = kv.Value.Max(p => { var s = PartBounds(p).size; return Mathf.Max(s.x, s.y, s.z); }) * scale;
            float gap = Mathf.Max(0.05f, largest * 0.35f);
            float font = Mathf.Clamp(largest * 0.9f, 0.15f, 1.2f);
            float labelDepth = font * 0.25f;

            var row = new GameObject(kv.Key).transform;
            row.SetParent(root);
            row.localPosition = new Vector3(0, 0, z);

            var human = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            human.name = "Reference_1.8m";
            human.transform.SetParent(row, false);
            human.transform.localPosition = new Vector3(-gap - 0.35f, 0.9f, 0);
            human.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
            human.GetComponent<Renderer>().sharedMaterial = refMat;
            Label(row, kv.Key, new Vector3(-gap - 0.8f, 0.01f, 0), 3f, font, TextAlignmentOptions.Right);

            float x = 0f, rowDepth = 0f, rowHeight = 0f;
            foreach (var prefab in kv.Value)
            {
                var size = PartBounds(prefab).size * scale;
                x += size.x * 0.5f;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, row);
                go.transform.localPosition = new Vector3(x, 0, 0);
                go.transform.localScale = Vector3.one * scale;
                var shortName = prefab.name.Substring(prefab.name.LastIndexOf('_') + 1);
                Label(row, $"{shortName}\n{size.x:0.00}x{size.y:0.00}x{size.z:0.00} m",
                    new Vector3(x, 0.01f, -size.z * 0.5f - labelDepth), Mathf.Max(size.x + gap, largest), font * 0.6f, TextAlignmentOptions.Center);
                x += size.x * 0.5f + gap;
                rowDepth = Mathf.Max(rowDepth, size.z);
                rowHeight = Mathf.Max(rowHeight, size.y);
            }

            // Close-up camera per kit, framed on its parts (capture with camera "Cam_<kit>").
            var camGo = new GameObject("Cam_" + kv.Key);
            camGo.transform.SetParent(row, false);
            float width = x - gap;
            float dist = Mathf.Max(width, rowHeight * 2f) * 1.1f + largest * 0.5f;
            var target = new Vector3(width * 0.5f, rowHeight * 0.4f, 0);
            camGo.transform.localPosition = target + new Vector3(0, dist * 0.55f, -dist);
            camGo.transform.LookAt(row.TransformPoint(target));
            var rowCam = camGo.AddComponent<Camera>();
            rowCam.fieldOfView = 45f;
            rowCam.nearClipPlane = 0.01f;
            rowCam.enabled = false;

            maxX = Mathf.Max(maxX, x);
            z += Mathf.Max(rowDepth, rowHeight) * 1.5f + Mathf.Max(1.5f, largest * 1.5f);
        }

        floor.transform.position = new Vector3(maxX * 0.5f, 0, z * 0.5f);
        floor.transform.localScale = new Vector3((maxX + 8f) / 10f, 1, (z + 8f) / 10f);

        var cam = Camera.main;
        cam.transform.position = new Vector3(maxX * 0.5f, Mathf.Max(5f, z * 0.8f), -Mathf.Max(4f, z * 0.45f));
        cam.transform.LookAt(new Vector3(maxX * 0.5f, 0, z * 0.45f));
        cam.fieldOfView = 50f;

        Directory.CreateDirectory(SceneDir);
        var path = SceneDir + "/Tripo_Lineup.unity";
        EditorSceneManager.SaveScene(scene, path);
        return $"Saved {path} with {kits.Count} kits";
    }

    public static void Label(Transform parent, string text, Vector3 localPos, float width, float fontSize, TextAlignmentOptions align)
    {
        var go = new GameObject("Label_" + text.Split('\n')[0]);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = align;
        tmp.enableWordWrapping = false;
        tmp.color = new Color(0.75f, 1f, 0.75f);
        tmp.rectTransform.pivot = align == TextAlignmentOptions.Right ? new Vector2(1, 0.5f) : new Vector2(0.5f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(width, fontSize * 0.3f);
    }

    public static Material GetOrCreateMaterial(string name, Color color)
    {
        var dir = SceneDir + "/Materials";
        Directory.CreateDirectory(dir);
        var path = $"{dir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
