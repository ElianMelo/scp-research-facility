using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Takes buttons that aren't fitted yet off a part whose buttons are all one mesh (a strip of
/// presets, an equalizer, a selector panel). Each hidden zone's raised geometry (whatever stands
/// proud of the part's face inside that zone, see DeskPartProfile) is left out of a runtime copy of
/// the mesh, and the hole is plugged with a patch of the face. The shared mesh asset is never changed.
/// Added by PanelControl.SetSealed; the part's front is its local -Z, as for every desk part.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
public class ZoneMask : MonoBehaviour
{
    static Material blank;

    /// <summary>The blanking plate over an empty socket: dark, worn metal.</summary>
    static Material Blank
    {
        get
        {
            if (blank != null) return blank;
            blank = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SocketBlank" };
            blank.SetColor("_BaseColor", new Color(0.055f, 0.06f, 0.05f));
            blank.SetFloat("_Metallic", 0.4f);
            blank.SetFloat("_Smoothness", 0.25f);
            return blank;
        }
    }

    readonly List<BoxCollider> hidden = new List<BoxCollider>();
    readonly List<GameObject> plugs = new List<GameObject>();
    Mesh original, masked;

    public void SetHidden(BoxCollider zone, bool on)
    {
        if (zone == null) return;
        if (on == hidden.Contains(zone)) return;
        if (on) hidden.Add(zone);
        else hidden.Remove(zone);
        Rebuild();
    }

    void Rebuild()
    {
        var filter = GetComponent<MeshFilter>();
        if (original == null) original = filter.sharedMesh;
        foreach (var plug in plugs)
        {
            Destroy(plug.GetComponent<MeshFilter>().sharedMesh);
            Destroy(plug);
        }
        plugs.Clear();
        if (hidden.Count == 0 || original == null || !original.isReadable)
        {
            filter.sharedMesh = original;
            return;
        }

        var profile = DeskPartProfile.Of(original);
        if (profile == null)
        {
            filter.sharedMesh = original;
            return;
        }
        var vertices = original.vertices;
        var triangles = original.triangles;
        var drop = new bool[triangles.Length / 3];
        float depth = original.bounds.size.z;
        // Whatever stands proud of the face by more than a sliver goes; the sliver stays as the empty socket's rim.
        float sliver = Mathf.Max(depth * 0.004f, (profile.Face - profile.Front) * 0.1f);

        foreach (var zone in hidden)
        {
            // The zone's cell in mesh space (zones are unscaled children of the part, boxes 96 % of a cell).
            var centre = transform.InverseTransformPoint(zone.transform.TransformPoint(zone.center));
            var size = Vector3.Scale(zone.size, zone.transform.localScale) / 0.96f;
            float x0 = centre.x - size.x / 2f, x1 = centre.x + size.x / 2f;
            float y0 = centre.y - size.y / 2f, y1 = centre.y + size.y / 2f;
            float margin = size.x * 0.02f;
            // Only as high and low as this column's raised parts reach.
            var span = profile.RaisedSpan(x0 + margin, x1 - margin, sliver);
            if (span.x > span.y) continue;
            float pad = size.y * 0.02f;
            y0 = Mathf.Max(y0, span.x - pad);
            y1 = Mathf.Min(y1, span.y + pad);

            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            for (int t = 0; t < drop.Length; t++)
            {
                var a = vertices[triangles[t * 3]];
                var b = vertices[triangles[t * 3 + 1]];
                var c = vertices[triangles[t * 3 + 2]];
                var m = (a + b + c) / 3f;
                if (m.x < x0 + margin || m.x > x1 - margin || m.y < y0 || m.y > y1) continue;
                if (m.z >= profile.FaceAt(m.y) - sliver) continue;
                drop[t] = true;
                min = Vector2.Min(min, Vector2.Min(Vector2.Min(a, b), c));
                max = Vector2.Max(max, Vector2.Max(Vector2.Max(a, b), c));
            }
            if (min.x > max.x) continue;
            // The patch also covers what the part was set into round it (a fader's slot).
            var reach = new Vector2(0f, size.y * 0.04f);
            min = Vector2.Max(min - reach, new Vector2(x0 + margin, y0));
            max = Vector2.Min(max + reach, new Vector2(x1 - margin, y1));
            plugs.Add(Plug(profile, min, max, depth * 0.002f));
        }

        var kept = new List<int>(triangles.Length);
        for (int t = 0; t < drop.Length; t++)
        {
            if (drop[t]) continue;
            kept.Add(triangles[t * 3]);
            kept.Add(triangles[t * 3 + 1]);
            kept.Add(triangles[t * 3 + 2]);
        }
        if (masked == null)
        {
            masked = Instantiate(original);
            masked.name = original.name + " (fitted)";
        }
        masked.SetTriangles(kept, 0);
        filter.sharedMesh = masked;
    }

    /// <summary>
    /// A blanking plate over the hole, a row per band so it follows the face as it bends.
    /// </summary>
    GameObject Plug(DeskPartProfile profile, Vector2 min, Vector2 max, float lift)
    {
        var go = new GameObject("ZonePlug");
        go.transform.SetParent(transform, false);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var triangles = new List<int>();
        var rows = new List<float>(profile.BandEdges(min.y, max.y));
        for (int i = 0; i < rows.Count; i++)
        {
            float y = rows[i];
            float z = profile.FaceAt(y) - lift;
            // The face's slope here, for the row's normal (front is -Z).
            float dy = height(rows, i);
            float dz = profile.FaceAt(y + dy * 0.5f) - profile.FaceAt(y - dy * 0.5f);
            var normal = new Vector3(0f, dz, -dy).normalized;
            vertices.Add(new Vector3(min.x, y, z));
            vertices.Add(new Vector3(max.x, y, z));
            normals.Add(normal);
            normals.Add(normal);
            if (i == 0) continue;
            int a = vertices.Count - 4;
            // Two triangles per row, wound to face the front.
            triangles.AddRange(new[] { a, a + 3, a + 1, a + 3, a, a + 2 });
        }
        var mesh = new Mesh { name = "ZonePlug" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        var tangent = new Vector4(1, 0, 0, 1);
        mesh.SetTangents(vertices.ConvertAll(_ => tangent));
        mesh.SetUVs(0, vertices.ConvertAll(_ => profile.FaceUv));
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = Blank;
        r.shadowCastingMode = GetComponent<MeshRenderer>().shadowCastingMode;
        return go;
    }

    static float height(List<float> rows, int i) =>
        Mathf.Max(1e-4f, rows[Mathf.Min(i + 1, rows.Count - 1)] - rows[Mathf.Max(i - 1, 0)]);

    void OnDestroy()
    {
        if (masked != null) Destroy(masked);
    }
}
