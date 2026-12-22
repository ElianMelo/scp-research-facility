using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Furniture and clutter from the free Asset Store packs (StorePacks), each baked into one upright
/// mesh of real size: its foot at the origin, its front to -Z like the Tripo parts, so
/// TripoMockupKit.Spawn, OfficeKit.Hang and OfficeKit.Stand place it the same way. The baked
/// prefabs are derived from the packs, so they stay in Assets/_Licensed with them; without the packs
/// a role falls back to one of the project's own models, or is simply left out.
/// </summary>
public static class PropKit
{
    readonly struct Source
    {
        public readonly string Path, Fallback;
        public readonly Color Tone;
        public readonly float Yaw, Metres;
        public readonly char Axis;
        /// <summary>axis: which of its sizes (w, h, d, once turned) is metres long. tone (RRGGBB) dirties a pack's clean paint.</summary>
        public Source(string path, float yaw, char axis, float metres, string fallback, string tone = null)
        {
            Path = path; Yaw = yaw; Axis = axis; Metres = metres; Fallback = fallback;
            Tone = tone != null && ColorUtility.TryParseHtmlString("#" + tone, out var c) ? c : Color.white;
        }
    }

    static readonly Dictionary<string, Source> Sources = new Dictionary<string, Source>
    {
        ["OilDrum"] = new Source("IndustryProps/Prefabs/OilDrum.prefab", 0f, 'h', 0.88f, "ChemDrum", "B4B0A6"),
        ["JerryCan"] = new Source("IndustryProps/Prefabs/PlasticCan.prefab", 0f, 'h', 0.44f, null),
        ["HoseReel"] = new Source("IndustryProps/Prefabs/HosePulley.prefab", 0f, 'h', 0.7f, null),
        ["WallPhone"] = new Source("IndustryProps/Prefabs/Phone.prefab", 90f, 'h', 0.62f, null, "9A8F86"),
        ["SteelCabinetRed"] = new Source("IndustryProps/Prefabs/Cabinet_01.prefab", 180f, 'h', 1.85f, "TallCabinet", "8C7A74"),
        ["SteelCabinetGreen"] = new Source("IndustryProps/Prefabs/Cabinet_02.prefab", 180f, 'h', 1.2f, "TallCabinet"),
        ["SteelCabinetBlue"] = new Source("IndustryProps/Prefabs/Cabinet_03.prefab", 180f, 'h', 1.85f, "TallCabinet"),
        ["RackA"] = new Source("ControlPanels/Assets/Prefabs/Control_panel1.prefab", 0f, 'h', 1.95f, "EquipmentRack"),
        ["RackB"] = new Source("ControlPanels/Assets/Prefabs/Control_panel2.prefab", 0f, 'h', 1.95f, "EquipmentRack"),
        ["RackC"] = new Source("ControlPanels/Assets/Prefabs/Control_panel3.prefab", 0f, 'h', 1.95f, "EquipmentRack"),
        ["RackD"] = new Source("ControlPanels/Assets/Prefabs/Control_panel4.prefab", 0f, 'h', 1.95f, "EquipmentRack"),
        ["SecurityCamera"] = new Source("SurveillanceCamera/Prefabs/Surveillance Camera.prefab", 180f, 'h', 0.36f, null, "8A8A82"),
        ["AutopsyTable"] = new Source("Morgue/Prefabs/props/autopsy_table.prefab", 0f, 'h', 0.9f, "ExamTable", "A3A69A"),
        ["InstrumentTrolley"] = new Source("Morgue/Prefabs/props/instrument_trolley.prefab", 0f, 'h', 0.92f, "TrayCart", "A9AAA0"),
        ["OrganScale"] = new Source("Morgue/Prefabs/props/organ_scale.prefab", 0f, 'h', 1.75f, null, "9DA39C"),
        ["BrainJar"] = new Source("Morgue/Prefabs/props/brain_jar.prefab", 0f, 'h', 0.3f, null),
        ["SpecimenJar"] = new Source("Morgue/Prefabs/props/glass_jar.prefab", 0f, 'h', 0.24f, null),
        ["SteelTable"] = new Source("Morgue/Prefabs/props/steel_worktop.prefab", 90f, 'h', 0.98f, null, "A6A79C"),
        ["MorgueSink"] = new Source("Morgue/Prefabs/props/metal_sink.prefab", -90f, 'h', 1.0f, null, "A6A79C"),
        ["DeskLamp"] = new Source("Morgue/Prefabs/props/desk_lamp.prefab", 0f, 'h', 0.42f, null),
        ["Notebook"] = new Source("Morgue/Prefabs/props/notebook.prefab", 0f, 'w', 0.17f, null, "A8A292"),
        ["PencilHolder"] = new Source("Morgue/Prefabs/props/pencil_holder.prefab", 0f, 'h', 0.17f, null),
        ["PhotoFrame"] = new Source("Morgue/Prefabs/props/photo_frame.prefab", 180f, 'h', 0.19f, null),
        ["WorkTable"] = new Source("Morgue/Prefabs/props/table.prefab", 0f, 'h', 0.76f, null, "8C857A"),
        ["RedBin"] = new Source("Morgue/Prefabs/props/trash_can.prefab", 0f, 'h', 0.42f, "TrashBin", "8E807A"),
        ["WardBed"] = new Source("Hospital/Prefab/P_BedBedding.prefab", 0f, 'h', 1.05f, "ExamTable", "9C9A90"),
        ["BareBed"] = new Source("Hospital/Prefab/P_Bed_01.prefab", 0f, 'h', 1.05f, "ExamTable", "9C9A90"),
        ["WardDoor"] = new Source("Hospital/Prefab/P_Door_01_.prefab", 0f, 'h', 2.08f, "DoorLeaf", "8F8A80"),
        ["SurgicalChair"] = new Source("ColdNine/URP/Prefabs/P_RSG_sm_mg_armchair-6ce0e6-a27872b6.prefab", 0f, 'h', 1.35f, "RestraintChair", "6E746A"),
        ["FreightCrate"] = new Source("RustyProps/Prefabs/Container_Big.prefab", -90f, 'h', 1.05f, "Crates"),
        ["OpenCrate"] = new Source("RustyProps/Prefabs/Container_BigOpen.prefab", -90f, 'h', 0.9f, "Crates"),
        ["SmallCrates"] = new Source("RustyProps/Prefabs/Container_small.prefab", 0f, 'h', 0.6f, null),
        ["MeshCrate"] = new Source("RustyProps/Prefabs/ore_container.prefab", 0f, 'h', 1.0f, null),
        ["OxygenTank"] = new Source("RustyProps/Prefabs/Oxy_ballon.prefab", 0f, 'h', 1.5f, "GasCylinder"),
        ["PumpUnit"] = new Source("RustyProps/Prefabs/Oxy_agregate.prefab", 0f, 'h', 1.0f, null),
        ["PowerUnit"] = new Source("RustyProps/Prefabs/Old_computer.prefab", -90f, 'h', 0.62f, null),
        ["SwitchBoxes"] = new Source("RustyProps/Prefabs/Electroboxes.prefab", 90f, 'h', 1.5f, "FuseBox"),
        ["WallLadder"] = new Source("RustyProps/Prefabs/Ladder.prefab", 0f, 'h', 3.0f, null),
        ["SupplyBox"] = new Source("RustyProps/Prefabs/Supply_box.prefab", 0f, 'h', 0.8f, null),
        ["VentShaft"] = new Source("RustyProps/Prefabs/Vents.prefab", 0f, 'h', 0.5f, null),
    };

    public static IEnumerable<string> Roles => Sources.Keys;

    /// <summary>Whether a role is one of these, and which of the project's own models stands in for it (null: none).</summary>
    internal static bool Stands(string role, out string fallback)
    {
        bool known = Sources.TryGetValue(role, out var s);
        fallback = known ? s.Fallback : null;
        return known;
    }

    [MenuItem("Tools/Experiments/Build Props")]
    public static void Build()
    {
        foreach (var pair in Sources)
            if (File.Exists(StorePacks.Dir + pair.Value.Path)) Bake(pair.Key, pair.Value);
        AssetDatabase.SaveAssets();
    }

    internal static void Ensure()
    {
        foreach (var pair in Sources)
            if (File.Exists(StorePacks.Dir + pair.Value.Path) && ControlKit.Prefab(pair.Key) == null) { StorePacks.Prepare(); Build(); return; }
    }

    static void Bake(string role, Source source)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StorePacks.Dir + source.Path);
        foreach (var f in prefab.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) Readable(f.sharedMesh);
        var go = Object.Instantiate(prefab);
        try
        {
            // Of a model with levels of detail only the finest is kept.
            var coarse = new HashSet<Renderer>();
            foreach (var group in go.GetComponentsInChildren<LODGroup>())
                foreach (var lod in group.GetLODs().Skip(1)) coarse.UnionWith(lod.renderers.Where(r => r != null));
            var parts = go.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null && f.TryGetComponent<MeshRenderer>(out var r) && r.enabled && !coarse.Contains(r)).ToList();
            var turn = Quaternion.Euler(0f, source.Yaw, 0f);
            go.transform.position = Vector3.zero;
            go.transform.rotation = turn * go.transform.rotation;

            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            foreach (var f in parts)
            {
                var materials = f.GetComponent<MeshRenderer>().sharedMaterials;
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++)
                {
                    var m = materials.Length == 0 ? null : materials[Mathf.Min(s, materials.Length - 1)];
                    if (m == null) continue;
                    if (!byMaterial.TryGetValue(m, out var list)) byMaterial[m] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = s, transform = f.transform.localToWorldMatrix });
                }
            }
            if (byMaterial.Count == 0) { Debug.LogWarning("PropKit: nothing to bake in " + source.Path); return; }

            var subs = new List<CombineInstance>();
            foreach (var list in byMaterial.Values)
            {
                var one = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                one.CombineMeshes(list.ToArray(), true, true);
                subs.Add(new CombineInstance { mesh = one, transform = Matrix4x4.identity });
            }
            var mesh = new Mesh { name = role, indexFormat = subs.Sum(c => c.mesh.vertexCount) < 65000 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(subs.ToArray(), false, false);
            foreach (var s in subs) Object.DestroyImmediate(s.mesh);

            // To real size, its foot in the middle of its floor.
            mesh.RecalculateBounds();
            var b = mesh.bounds;
            float size = source.Axis == 'w' ? b.size.x : source.Axis == 'h' ? b.size.y : b.size.z;
            float k = source.Metres / Mathf.Max(1e-4f, size);
            var foot = new Vector3(b.center.x, b.min.y, b.center.z);
            // Into a new mesh: one that CombineMeshes has filled is not always drawn once it is saved.
            var baked = new Mesh { name = role, indexFormat = mesh.vertexCount > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            baked.SetVertices(mesh.vertices.Select(v => (v - foot) * k).ToArray());
            baked.SetNormals(mesh.normals);
            baked.SetUVs(0, mesh.uv);
            baked.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) baked.SetTriangles(mesh.GetTriangles(i), i);
            baked.RecalculateBounds();
            baked.RecalculateTangents();
            Object.DestroyImmediate(mesh);
            ControlKit.SaveBuilt(role, baked, byMaterial.Keys.Select((m, i) => Toned(role, i, m, source.Tone)).ToArray());
        }
        finally { Object.DestroyImmediate(go); }
    }

    /// <summary>The pack's material, or a copy of it in a dirtier tone and with less shine, so nothing in the halls looks new.</summary>
    static Material Toned(string role, int index, Material from, Color tone)
    {
        if (tone == Color.white) return from;
        var path = $"{StorePacks.Dir}Built/Prop_{role}_{index}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) AssetDatabase.CreateAsset(mat = new Material(from), path);
        else mat.CopyPropertiesFromMaterial(from);
        var colour = from.GetColor("_BaseColor");
        mat.SetColor("_BaseColor", new Color(colour.r * tone.r, colour.g * tone.g, colour.b * tone.b, colour.a));
        mat.SetFloat("_Smoothness", from.GetFloat("_Smoothness") * 0.8f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Readable(Mesh mesh)
    {
        if (mesh.isReadable) return;
        if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModelImporter importer && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }
}
