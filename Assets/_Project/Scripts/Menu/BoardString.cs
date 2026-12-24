using UnityEngine;

/// <summary>
/// Red wool from pin to pin on the case board, hanging a little between them. Drawn anew when what it joins changes: it
/// is then pulled out to its end in a moment, and its pins may move with what they hold.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class BoardString : MonoBehaviour
{
    const int Sides = 6, Steps = 14;

    Mesh mesh;
    Vector3[] through = new Vector3[0];
    float radius = 0.0022f, sag = 0.03f, drawn = 1f;
    readonly Vector3[] vertices = new Vector3[(Steps * 2 + 1) * Sides], normals = new Vector3[(Steps * 2 + 1) * Sides];
    readonly Vector2[] uvs = new Vector2[(Steps * 2 + 1) * Sides];
    int[] triangles;

    public static BoardString Make(Transform parent, string name, Material wool, float thick, float hanging)
    {
        var made = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<BoardString>();
        made.transform.SetParent(parent, false);
        made.GetComponent<MeshRenderer>().sharedMaterial = wool;
        made.radius = thick;
        made.sag = hanging;
        return made;
    }

    /// <summary>Two or three pins, in the board's own space. New: it is pulled out from the first of them.</summary>
    public void Join(bool anew, params Vector3[] pins)
    {
        bool same = through.Length == pins.Length;
        for (int i = 0; same && i < pins.Length; i++) same = (pins[i] - through[i]).sqrMagnitude < 1e-8f;
        if (same && !anew) return;
        through = pins;
        if (anew) drawn = 0f;
        gameObject.SetActive(pins.Length > 1);
        Draw();
    }

    void Update()
    {
        if (drawn >= 1f) return;
        drawn = Mathf.Min(1f, drawn + Time.unscaledDeltaTime * 3.2f);
        Draw();
    }

    void OnDestroy() { if (mesh != null) Destroy(mesh); }

    void Draw()
    {
        if (through.Length < 2) return;
        if (mesh == null)
        {
            mesh = new Mesh { name = "Wool" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
        int spans = through.Length - 1, rings = Steps * spans + 1;
        float shown = 1f - Mathf.Pow(1f - drawn, 3f);
        Vector3 At(float t)
        {
            float along = Mathf.Clamp(t * spans, 0f, spans - 0.0001f);
            int i = Mathf.FloorToInt(along);
            float k = along - i;
            var a = through[i];
            var b = through[i + 1];
            float hang = sag * Vector3.Distance(a, b) * 4f * k * (1f - k);
            // Between the pins it stands off the board less than at them.
            return Vector3.Lerp(a, b, k) + new Vector3(0f, -hang, 0.004f * 4f * k * (1f - k));
        }
        for (int r = 0; r < rings; r++)
        {
            float t = r / (float)(rings - 1) * shown;
            Vector3 p = At(t), ahead = (At(Mathf.Min(1f, t + 0.01f)) - At(Mathf.Max(0f, t - 0.01f))).normalized;
            var side = Vector3.Cross(ahead, Vector3.back).normalized;
            var up = Vector3.Cross(side, ahead);
            for (int s = 0; s < Sides; s++)
            {
                float a = s * Mathf.PI * 2f / Sides;
                var n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                int i = r * Sides + s;
                normals[i] = n;
                vertices[i] = p + n * radius;
                uvs[i] = new Vector2(s / (float)Sides, t * 40f);
            }
        }
        if (triangles == null || triangles.Length != (rings - 1) * Sides * 6)
        {
            triangles = new int[(rings - 1) * Sides * 6];
            int k = 0;
            for (int r = 0; r < rings - 1; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * Sides + s, b = r * Sides + (s + 1) % Sides, c = a + Sides, d = b + Sides;
                    triangles[k++] = a; triangles[k++] = b; triangles[k++] = c;
                    triangles[k++] = b; triangles[k++] = d; triangles[k++] = c;
                }
        }
        mesh.Clear();
        mesh.SetVertices(vertices, 0, rings * Sides);
        mesh.SetNormals(normals, 0, rings * Sides);
        mesh.SetUVs(0, uvs, 0, rings * Sides);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }
}
