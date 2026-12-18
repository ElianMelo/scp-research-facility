using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Splits a Tripo "kit" model (several objects generated side by side in one mesh)
/// into one mesh asset and one prefab per object.
/// Loose islands whose bounds overlap (bolts on a plate, a cap on a stem) stay together.
/// </summary>
public static class TripoKitTools
{
    const string TripoRoot = "Assets/_Project/Models/Tripo";

    [MenuItem("Tools/Tripo/Split All Kits")]
    public static void SplitAllMenu() => Debug.Log(SplitAll());

    /// <summary>Re-splits every kit without touching importers or materials.</summary>
    public static string SplitAll() =>
        string.Join("\n", FindKitModels().ToList().Select(path => SplitKit(path, BatchYawFix(path))));

    [MenuItem("Assets/Tripo/Split Kit Into Parts", true)]
    static bool SplitSelectedValidate() => Selection.activeObject != null &&
        AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(Selection.activeObject)) is ModelImporter;

    [MenuItem("Assets/Tripo/Split Kit Into Parts")]
    static void SplitSelected()
    {
        var path = AssetDatabase.GetAssetPath(Selection.activeObject);
        Debug.Log(SplitKit(path, BatchYawFix(path)));
    }

    public static IEnumerable<string> FindKitModels() =>
        AssetDatabase.FindAssets("t:Model", new[] { TripoRoot })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileName(Path.GetDirectoryName(p)) != "Parts");

    [MenuItem("Tools/Tripo/Import, Build Materials And Split All Kits")]
    public static void ProcessAllMenu() => Debug.Log(ProcessAll());

    /// <summary>Runs the whole pipeline on every kit under Models/Tripo that has no Parts folder yet.</summary>
    public static string ProcessAll(bool force = false)
    {
        AssetDatabase.Refresh();
        var reports = new List<string>();
        foreach (var path in FindKitModels().ToList())
        {
            var dir = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!force && AssetDatabase.IsValidFolder(dir + "/Parts")) continue;
            ConfigureImporter(path);
            BuildMaterial(path);
            reports.Add(SplitKit(path, BatchYawFix(path)));
        }
        return reports.Count == 0 ? "Nothing new to process" : string.Join("\n", reports);
    }

    /// <summary>Configures a Tripo FBX: no animation, no imported materials (BuildMaterial makes a URP one).</summary>
    public static void ConfigureImporter(string modelPath)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        importer.bakeAxisConversion = true;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();
    }

    /// <summary>
    /// Builds a URP Lit material from Tripo's maps in Textures/: basecolor, normal, metallic, roughness.
    /// URP reads metallic from R and smoothness from A of one texture, so those two are packed.
    /// </summary>
    public static Material BuildMaterial(string modelPath)
    {
        var kitName = Path.GetFileNameWithoutExtension(modelPath);
        var dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
        var texDir = dir + "/Textures";
        string Tex(string map) => AssetDatabase.FindAssets(kitName + "_" + map, new[] { texDir })
            .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == kitName + "_" + map);

        var basePath = Tex("basecolor");
        var normalPath = Tex("normal");
        var metallicPath = Tex("metallic");
        var roughPath = Tex("roughness");

        if (normalPath != null) SetTextureImport(normalPath, TextureImporterType.NormalMap, srgb: false, readable: false);
        if (metallicPath != null) SetTextureImport(metallicPath, TextureImporterType.Default, srgb: false, readable: true);
        if (roughPath != null) SetTextureImport(roughPath, TextureImporterType.Default, srgb: false, readable: true);

        string packedPath = null;
        if (metallicPath != null && roughPath != null)
        {
            var metal = AssetDatabase.LoadAssetAtPath<Texture2D>(metallicPath);
            var rough = AssetDatabase.LoadAssetAtPath<Texture2D>(roughPath);
            var m = metal.GetPixels();
            var r = rough.width == metal.width ? rough.GetPixels() : ResizePixels(rough, metal.width, metal.height);
            var packed = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false, true);
            var px = new Color[m.Length];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(m[i].r, m[i].r, m[i].r, 1f - r[i].r);
            packed.SetPixels(px);
            packedPath = $"{texDir}/{kitName}_MetallicSmoothness.png";
            File.WriteAllBytes(packedPath, packed.EncodeToPNG());
            Object.DestroyImmediate(packed);
            AssetDatabase.ImportAsset(packedPath);
            SetTextureImport(packedPath, TextureImporterType.Default, srgb: false, readable: false);
            // The source maps only fed the packed texture; keep them unreadable in builds.
            SetTextureImport(metallicPath, TextureImporterType.Default, srgb: false, readable: false);
            SetTextureImport(roughPath, TextureImporterType.Default, srgb: false, readable: false);
        }

        var matPath = $"{dir}/{kitName}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        if (basePath != null) mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
        if (normalPath != null)
        {
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.EnableKeyword("_NORMALMAP");
        }
        if (packedPath != null)
        {
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(packedPath));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f);
        }
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static void SetTextureImport(string path, TextureImporterType type, bool srgb, bool readable)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti.textureType == type && ti.sRGBTexture == srgb && ti.isReadable == readable) return;
        ti.textureType = type;
        ti.sRGBTexture = srgb;
        ti.isReadable = readable;
        ti.SaveAndReimport();
    }

    static Color[] ResizePixels(Texture2D src, int width, int height)
    {
        var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(src, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var px = tex.GetPixels();
        Object.DestroyImmediate(tex);
        return px;
    }

    /// <summary>
    /// Tripo's batch export ("Exportar em lote") comes in turned a quarter turn from a single
    /// export: the row runs along Z instead of X. Turning it +90 degrees puts the fronts back on
    /// -Z with the parts in Tripo's left-to-right order. The import step records which export it
    /// was in &lt;kit&gt;.tripo.json next to the model.
    /// </summary>
    public static float BatchYawFix(string modelPath)
    {
        var json = Path.ChangeExtension(modelPath, null) + ".tripo.json";
        return File.Exists(json) && File.ReadAllText(json).Contains("\"export\":\"batch\"") ? 90f : 0f;
    }

    /// <summary>
    /// Returns a short report line. Creates Parts/ meshes and prefabs next to the model.
    /// yawFix turns the kit about Y first, so every part ends up facing -Z.
    /// </summary>
    public static string SplitKit(string modelPath, float yawFix = 0f, float mergeMarginRatio = 0.01f)
    {
        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null) return $"{modelPath}: not a model";
        var kitName = Path.GetFileNameWithoutExtension(modelPath);
        var dir = Path.GetDirectoryName(modelPath).Replace('\\', '/');
        var partsDir = dir + "/Parts";
        if (!AssetDatabase.IsValidFolder(partsDir)) AssetDatabase.CreateFolder(dir, "Parts");
        var kitMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/{kitName}.mat");

        var instance = Object.Instantiate(modelAsset);
        try
        {
            var renderers = instance.GetComponentsInChildren<MeshRenderer>();
            int partIndex = 0;
            var report = new List<string>();
            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                // Tripo FBX roots carry the axis conversion (a 90 degree X rotation), so bake the full
                // world transform of the freshly instantiated model, root rotation included.
                var toRoot = Matrix4x4.Rotate(Quaternion.Euler(0, yawFix, 0)) * renderer.transform.localToWorldMatrix;
                var groups = FindObjectGroups(filter.sharedMesh, toRoot, mergeMarginRatio);
                foreach (var group in groups)
                {
                    partIndex++;
                    var partName = $"{kitName}_Part{partIndex:00}";
                    var mesh = BuildPartMesh(filter.sharedMesh, toRoot, group, out var size);
                    mesh.name = partName;
                    var meshPath = $"{partsDir}/{partName}.asset";
                    AssetDatabase.DeleteAsset(meshPath);
                    AssetDatabase.CreateAsset(mesh, meshPath);

                    var go = new GameObject(partName);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    // Tripo exports one material per model; parts are built as a single submesh.
                    go.AddComponent<MeshRenderer>().sharedMaterial = kitMaterial != null ? kitMaterial : renderer.sharedMaterial;
                    go.AddComponent<BoxCollider>();
                    PrefabUtility.SaveAsPrefabAsset(go, $"{partsDir}/{partName}.prefab");
                    Object.DestroyImmediate(go);
                    report.Add($"{partName} {size.x:0.00}x{size.y:0.00}x{size.z:0.00} ({mesh.triangles.Length / 3} tris)");
                }
            }
            // A re-split can produce fewer parts than before: drop the leftovers.
            foreach (var guid in AssetDatabase.FindAssets(kitName + "_Part", new[] { partsDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                if (int.TryParse(name.Substring(name.LastIndexOf("Part") + 4), out int n) && n > partIndex)
                    AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.SaveAssets();
            return $"{kitName}: {partIndex} parts\n  " + string.Join("\n  ", report);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    /// <summary>Groups triangles into objects: connected islands, then islands whose bounds touch.</summary>
    /// <summary>
    /// How much of the smaller box lies inside the larger one (0..1), per-axis overlap ratios
    /// multiplied. Each box is grown by margin first, so flat shells still have volume.
    /// </summary>
    static float ContainedFraction(Bounds a, Bounds b, float margin)
    {
        a.Expand(margin);
        b.Expand(margin);
        var small = a.size.x * a.size.y * a.size.z <= b.size.x * b.size.y * b.size.z ? a : b;
        float fraction = 1f;
        for (int axis = 0; axis < 3; axis++)
        {
            float overlap = Mathf.Min(a.max[axis], b.max[axis]) - Mathf.Max(a.min[axis], b.min[axis]);
            if (overlap <= 0f) return 0f;
            fraction *= overlap / small.size[axis];
        }
        return fraction;
    }

    static List<List<int>> FindObjectGroups(Mesh mesh, Matrix4x4 toRoot, float mergeMarginRatio)
    {
        var verts = mesh.vertices;
        var tris = mesh.triangles;

        // Weld vertices by position (UV seams duplicate them).
        var weld = new int[verts.Length];
        var keyToId = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < verts.Length; i++)
        {
            var v = verts[i];
            var key = new Vector3Int(Mathf.RoundToInt(v.x * 1e4f), Mathf.RoundToInt(v.y * 1e4f), Mathf.RoundToInt(v.z * 1e4f));
            if (!keyToId.TryGetValue(key, out var id)) { id = keyToId.Count; keyToId[key] = id; }
            weld[i] = id;
        }

        var uf = new UnionFind(keyToId.Count);
        for (int t = 0; t < tris.Length; t += 3)
        {
            uf.Union(weld[tris[t]], weld[tris[t + 1]]);
            uf.Union(weld[tris[t]], weld[tris[t + 2]]);
        }

        // Island bounds (in root space).
        var islandBounds = new Dictionary<int, Bounds>();
        var islandTris = new Dictionary<int, List<int>>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int root = uf.Find(weld[tris[t]]);
            if (!islandTris.TryGetValue(root, out var list)) islandTris[root] = list = new List<int>();
            list.Add(t);
            for (int k = 0; k < 3; k++)
            {
                var p = toRoot.MultiplyPoint3x4(verts[tris[t + k]]);
                if (islandBounds.TryGetValue(root, out var b)) { b.Encapsulate(p); islandBounds[root] = b; }
                else islandBounds[root] = new Bounds(p, Vector3.zero);
            }
        }

        var islands = islandTris.Keys.ToList();
        var total = islandBounds.Values.Aggregate((a, b) => { a.Encapsulate(b); return a; });
        float margin = total.size.magnitude * mergeMarginRatio;

        // Merge an island into another when most of its bounds sit inside the other's (bolts on a
        // plate, a label on a drum), until nothing changes. Two objects whose boxes only graze
        // each other, such as a drum beside a pipe stand, stay apart.
        var groupUf = new UnionFind(islands.Count);
        bool changed = true;
        var groupBounds = islands.Select(i => islandBounds[i]).ToArray();
        while (changed)
        {
            changed = false;
            for (int a = 0; a < islands.Count; a++)
            for (int b = a + 1; b < islands.Count; b++)
            {
                int ra = groupUf.Find(a), rb = groupUf.Find(b);
                if (ra == rb) continue;
                if (ContainedFraction(groupBounds[ra], groupBounds[rb], margin) < 0.4f) continue;
                groupUf.Union(ra, rb);
                int nr = groupUf.Find(ra);
                var merged = groupBounds[ra]; merged.Encapsulate(groupBounds[rb]);
                groupBounds[nr] = merged;
                changed = true;
            }
        }

        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < islands.Count; i++)
        {
            int r = groupUf.Find(i);
            if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
            g.AddRange(islandTris[islands[i]]);
        }

        // Tripo sometimes joins neighbours into one mesh (a cable plugged into a box, two objects
        // touching), so cut parts where almost no surface lies along the row, then fold stray
        // fragments back into their nearest part.
        var parts = groups.Values.SelectMany(p => SplitAtGaps(p, verts, tris, toRoot)).ToList();
        parts = FoldFragments(parts, verts, tris, toRoot, total);

        // Order parts along the kit's longest axis, so Part01 is the first object in the row.
        int axis = total.size.x >= total.size.z ? 0 : 2;
        return parts.OrderBy(p => TriBounds(p, verts, tris, toRoot).center[axis]).ToList();
    }

    static Bounds TriBounds(List<int> part, Vector3[] verts, int[] tris, Matrix4x4 toRoot)
    {
        var b = new Bounds(toRoot.MultiplyPoint3x4(verts[tris[part[0]]]), Vector3.zero);
        foreach (int t in part)
            for (int k = 0; k < 3; k++) b.Encapsulate(toRoot.MultiplyPoint3x4(verts[tris[t + k]]));
        return b;
    }

    /// <summary>
    /// Projects the part's surface area onto the row axis (X) and cuts it wherever that area drops
    /// below a few percent of the average, with a real share of the part on both sides of the cut.
    /// A thin cable or a seam between two touching objects is such a gap; a single object is not.
    /// </summary>
    static IEnumerable<List<int>> SplitAtGaps(List<int> part, Vector3[] verts, int[] tris, Matrix4x4 toRoot)
    {
        const int bins = 96;
        var centroid = new float[part.Count];
        var area = new float[part.Count];
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < part.Count; i++)
        {
            int t = part[i];
            var a = toRoot.MultiplyPoint3x4(verts[tris[t]]);
            var b = toRoot.MultiplyPoint3x4(verts[tris[t + 1]]);
            var c = toRoot.MultiplyPoint3x4(verts[tris[t + 2]]);
            centroid[i] = (a.x + b.x + c.x) / 3f;
            area[i] = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            min = Mathf.Min(min, centroid[i]);
            max = Mathf.Max(max, centroid[i]);
        }
        float width = max - min;
        if (width <= 0f) { yield return part; yield break; }

        var density = new float[bins];
        for (int i = 0; i < part.Count; i++)
            density[Mathf.Min(bins - 1, (int)((centroid[i] - min) / width * bins))] += area[i];
        float totalArea = density.Sum();
        float threshold = totalArea / bins * 0.06f;

        var cuts = new List<float>();
        float before = 0f;
        for (int b = 0; b < bins;)
        {
            if (density[b] > threshold) { before += density[b]; b++; continue; }
            int start = b;
            float run = 0f;
            while (b < bins && density[b] <= threshold) { run += density[b]; b++; }
            float after = totalArea - before - run;
            if (before > totalArea * 0.06f && after > totalArea * 0.06f)
                cuts.Add(min + (start + b) * 0.5f / bins * width);
            before += run;
        }
        if (cuts.Count == 0) { yield return part; yield break; }

        var pieces = Enumerable.Range(0, cuts.Count + 1).Select(_ => new List<int>()).ToArray();
        for (int i = 0; i < part.Count; i++) pieces[cuts.Count(c => centroid[i] > c)].Add(part[i]);
        foreach (var piece in pieces)
            if (piece.Count > 0) yield return piece;
    }

    /// <summary>Merges parts that are both tiny and few-triangled into the part nearest to them.</summary>
    static List<List<int>> FoldFragments(List<List<int>> parts, Vector3[] verts, int[] tris, Matrix4x4 toRoot, Bounds kit)
    {
        int totalTris = parts.Sum(p => p.Count);
        var result = parts.ToList();
        bool IsFragment(List<int> p) => p.Count < totalTris * 0.01f ||
            (p.Count < totalTris * 0.015f && TriBounds(p, verts, tris, toRoot).size.magnitude < kit.size.magnitude * 0.08f);
        foreach (var fragment in parts.Where(IsFragment).ToList())
        {
            var rest = result.Where(p => p != fragment && !IsFragment(p)).ToList();
            if (rest.Count == 0) break;
            var c = TriBounds(fragment, verts, tris, toRoot).center;
            var nearest = rest.OrderBy(p => TriBounds(p, verts, tris, toRoot).SqrDistance(c)).First();
            nearest.AddRange(fragment);
            result.Remove(fragment);
        }
        return result;
    }

    static Mesh BuildPartMesh(Mesh src, Matrix4x4 toRoot, List<int> triStarts, out Vector3 size)
    {
        var verts = src.vertices; var normals = src.normals; var tangents = src.tangents;
        var uv = src.uv; var uv2 = src.uv2; var colors = src.colors;
        var tris = src.triangles;
        var normalMatrix = toRoot.inverse.transpose;

        var remap = new Dictionary<int, int>();
        var newTris = new List<int>(triStarts.Count * 3);
        foreach (var t in triStarts)
            for (int k = 0; k < 3; k++)
            {
                int old = tris[t + k];
                if (!remap.TryGetValue(old, out var n)) { n = remap.Count; remap[old] = n; }
                newTris.Add(n);
            }

        var order = remap.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToArray();
        var pos = order.Select(i => toRoot.MultiplyPoint3x4(verts[i])).ToArray();
        var bounds = new Bounds(pos[0], Vector3.zero);
        foreach (var p in pos) bounds.Encapsulate(p);
        var pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        for (int i = 0; i < pos.Length; i++) pos[i] -= pivot;
        size = bounds.size;

        var mesh = new Mesh { indexFormat = pos.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.vertices = pos;
        if (normals.Length > 0) mesh.normals = order.Select(i => normalMatrix.MultiplyVector(normals[i]).normalized).ToArray();
        if (tangents.Length > 0) mesh.tangents = order.Select(i =>
        {
            var d = toRoot.MultiplyVector(new Vector3(tangents[i].x, tangents[i].y, tangents[i].z)).normalized;
            return new Vector4(d.x, d.y, d.z, tangents[i].w);
        }).ToArray();
        if (uv.Length > 0) mesh.uv = order.Select(i => uv[i]).ToArray();
        if (uv2.Length > 0) mesh.uv2 = order.Select(i => uv2[i]).ToArray();
        if (colors.Length > 0) mesh.colors = order.Select(i => colors[i]).ToArray();
        mesh.SetTriangles(newTris, 0);
        mesh.RecalculateBounds();
        if (normals.Length == 0) mesh.RecalculateNormals();
        return mesh;
    }

    class UnionFind
    {
        readonly int[] parent;
        public UnionFind(int n) { parent = Enumerable.Range(0, n).ToArray(); }
        public int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        public void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[b] = a; }
    }
}
