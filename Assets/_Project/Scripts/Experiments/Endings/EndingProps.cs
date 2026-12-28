using System.Collections.Generic;
using UnityEngine;

/// <summary>What somebody holds in an ending, modelled here because each is seen for a few seconds: a pocket lamp, a lancet, a journal and a pen, and the camera in the chamber.</summary>
public static class EndingProps
{
    static Material Made(Color colour, float metal, float smooth) => Lit(new Material(Shader.Find("Universal Render Pipeline/Lit")), colour, metal, smooth);

    static Material Lit(Material m, Color colour, float metal, float smooth)
    {
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    static Renderer Part(Transform on, string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(on, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.renderingLayerMask = 1u | 2u | 1u << 7;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    /// <summary>A pocket lamp that shines along its own forward, held round the middle.</summary>
    public static void Torch(Transform on)
    {
        // Radius at each place along it, the lens at the end.
        Part(on, "Body", Turned(20, (-0.075f, 0f), (-0.075f, 0.0125f), (-0.070f, 0.0145f), (0.040f, 0.0145f), (0.058f, 0.0215f), (0.086f, 0.0225f), (0.088f, 0.0195f), (0.082f, 0.0185f)), Made(new Color(0.045f, 0.047f, 0.05f), 0.75f, 0.48f));
        var glint = Resources.Load<Material>("HijackGlint");
        if (glint == null) return;
        var light = new Material(glint);
        // Far past white: the bloom of a lamp that shines into one's eye.
        light.SetColor("_BaseColor", new Color(1f, 0.95f, 0.82f) * 14f);
        light.SetColor("_Color", new Color(1f, 0.95f, 0.82f) * 14f);
        Part(on, "Lens", Turned(20, (0.083f, 0.0185f), (0.0845f, 0.012f), (0.085f, 0f)), light);
        Halo(on, new Vector3(0f, 0f, 0.095f), 0.28f, new Color(1f, 0.94f, 0.80f) * 0.85f);
    }

    /// <summary>The bloom that a bright light has in an eye: a card that looks at whoever sees it (EndingHalo, made by EndingBuilder).</summary>
    public static Renderer Halo(Transform on, Vector3 at, float size, Color colour)
    {
        var made = Resources.Load<Material>("EndingHalo");
        if (made == null) return null;
        var card = new Mesh();
        card.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) });
        card.SetUVs(0, new[] { new Vector4(0f, 0f, 0f, 0.4f), new Vector4(1f, 0f, 0f, 0.4f), new Vector4(0f, 1f, 0f, 0.4f), new Vector4(1f, 1f, 0f, 0.4f) });
        card.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
        card.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        card.RecalculateBounds();
        var material = new Material(made);
        material.SetColor("_Color", colour);
        var halo = Part(on, "Halo", card, material);
        halo.transform.localPosition = at;
        halo.transform.localScale = Vector3.one * size;
        halo.gameObject.AddComponent<FacesEye>();
        return halo;
    }

    /// <summary>The security camera in the chamber as whoever is in there sees it, looking along its own forward. Gives back the red light on it.</summary>
    public static Renderer Watcher(Transform on)
    {
        var housing = Made(new Color(0.32f, 0.33f, 0.31f), 0.4f, 0.35f);
        var dark = Made(new Color(0.02f, 0.02f, 0.022f), 0.2f, 0.85f);
        var box = Part(on, "Housing", Turned(4, (-0.26f, 0f), (-0.26f, 0.085f), (0.02f, 0.085f), (0.02f, 0.076f), (0f, 0.076f)), housing).transform;
        box.localRotation = Quaternion.Euler(0f, 0f, 45f);
        box.localScale = new Vector3(1f, 1f, 1f);
        Part(on, "Barrel", Turned(24, (-0.01f, 0.044f), (0.045f, 0.044f), (0.045f, 0.036f), (0.02f, 0.034f)), housing);
        Part(on, "Lens", Turned(24, (0.018f, 0.035f), (0.028f, 0.026f), (0.033f, 0.013f), (0.034f, 0f)), dark);
        var arm = Part(on, "Bracket", Turned(8, (-0.5f, 0.017f), (0f, 0.017f)), housing).transform;
        arm.localPosition = new Vector3(0f, 0.05f, -0.13f);
        arm.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
        var glint = Resources.Load<Material>("HijackGlint");
        var red = glint != null ? new Material(glint) : dark;
        red.SetColor("_BaseColor", new Color(1f, 0.05f, 0.03f) * 6f);
        red.SetColor("_Color", new Color(1f, 0.05f, 0.03f) * 6f);
        var tally = Part(on, "Tally", Turned(12, (0f, 0.0075f), (0.006f, 0.005f), (0.007f, 0f)), red);
        tally.transform.localPosition = new Vector3(0.043f, 0.043f, 0f);
        Halo(tally.transform, new Vector3(0f, 0f, 0.012f), 0.16f, new Color(1f, 0.06f, 0.04f) * 1.4f);
        return tally;
    }

    /// <summary>A lancet: a flat handle and a short blade with two edges, its point along its own forward. The fingers are at its middle.</summary>
    public static void Lancet(Transform on)
    {
        var steel = Made(new Color(0.78f, 0.80f, 0.82f), 0.95f, 0.80f);
        Part(on, "Blade", Leaf(new[] { (-0.052f, 0.0022f), (-0.046f, 0.0034f), (0.010f, 0.0026f), (0.013f, 0.0022f), (0.018f, 0.0046f), (0.028f, 0.0044f), (0.040f, 0.0022f), (0.047f, 0f) }, 0.0011f), steel);
    }

    /// <summary>
    /// Forceps, closed on something small, dark and wet. Their tips are along their own forward, the fingers at their middle.
    /// Gives back what hangs from them.
    /// </summary>
    public static Transform Forceps(Transform on)
    {
        var steel = Made(new Color(0.74f, 0.76f, 0.78f), 0.95f, 0.78f);
        // Two springs, joined at the back and bowed apart where they are held.
        var spring = Strip(new[] { (-0.072f, 0.0032f, 0.0004f), (-0.050f, 0.0042f, 0.0030f), (-0.012f, 0.0046f, 0.0052f), (0.012f, 0.0040f, 0.0048f), (0.036f, 0.0024f, 0.0026f), (0.062f, 0.0010f, 0.0003f) }, 0.0011f);
        foreach (float side in new[] { 0f, 180f }) Part(on, "Spring", spring, steel).transform.localRotation = Quaternion.Euler(0f, 0f, side);
        var wet = Made(new Color(0.075f, 0.010f, 0.009f), 0f, 0.93f);
        var hangs = new GameObject("Shred").transform;
        hangs.SetParent(on, false);
        hangs.localPosition = Vector3.forward * 0.060f;
        Part(hangs, "Strand", Turned(9, (-0.004f, 0f), (-0.002f, 0.0026f), (0.006f, 0.0034f), (0.013f, 0.0022f), (0.021f, 0.0030f), (0.029f, 0.0044f), (0.036f, 0.0040f), (0.042f, 0.0018f), (0.044f, 0f)), wet).transform.localScale = new Vector3(1.5f, 1.1f, 1.35f);
        var other = Part(hangs, "Other", Turned(8, (0f, 0f), (0.002f, 0.0016f), (0.012f, 0.0012f), (0.022f, 0.0021f), (0.026f, 0f)), wet).transform;
        other.localRotation = Quaternion.Euler(17f, 9f, 0f);
        return hangs;
    }

    /// <summary>A band of metal: places along it, half its width there, and how far off the middle it is bowed.</summary>
    static Mesh Strip((float at, float half, float off)[] line, float thick)
    {
        var points = new List<Vector3>();
        var faces = new List<int>();
        for (int k = 0; k + 1 < line.Length; k++)
        {
            var (a, b) = (line[k], line[k + 1]);
            Vector3 P((float at, float half, float off) p, float x, float y) => new Vector3(x * p.half, p.off + y * thick, p.at);
            foreach (var (x0, y0, x1, y1) in new[] { (-1f, 1f, 1f, 1f), (1f, 1f, 1f, 0f), (1f, 0f, -1f, 0f), (-1f, 0f, -1f, 1f) })
            {
                int first = points.Count;
                points.Add(P(a, x0, y0)); points.Add(P(a, x1, y1)); points.Add(P(b, x0, y0)); points.Add(P(b, x1, y1));
                faces.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
        }
        return Whole(points, faces);
    }

    /// <summary>A way through a wall, seen from outside: round, and nothing but dark in it. It looks along its own forward.</summary>
    public static void Hole(Transform on, float wide) => Part(on, "Dark", Turned(48, (-0.004f, 0f), (-0.003f, wide), (0.003f, wide), (0.004f, 0f)), Made(Color.black, 0f, 0f));

    /// <summary>A pen, its nib along its own forward. The fingers are at its middle.</summary>
    public static void Pen(Transform on) => Part(on, "Pen", Turned(10, (-0.105f, 0f), (-0.103f, 0.0032f), (0.012f, 0.0042f), (0.030f, 0.0030f), (0.043f, 0.0004f)), Made(new Color(0.06f, 0.05f, 0.045f), 0.2f, 0.6f));

    /// <summary>Its journal, open: thick leather, thick paper, and lines in a hand that nobody can read. Its pages look along its own up, the top of them along its forward.</summary>
    public static void Journal(Transform on)
    {
        var leather = Made(new Color(0.085f, 0.045f, 0.026f), 0f, 0.38f);
        var paper = Made(new Color(0.60f, 0.53f, 0.40f), 0f, 0.12f);
        var ink = Made(new Color(0.055f, 0.045f, 0.04f), 0f, 0.2f);
        const float high = 0.21f, wide = 0.145f;
        foreach (float side in new[] { -1f, 1f })
        {
            Part(on, "Cover", Slab(new Vector3(wide + 0.008f, 0.005f, high + 0.014f)), leather).transform.SetLocalPositionAndRotation(new Vector3(side * wide * 0.5f, -0.012f, 0f), Quaternion.Euler(0f, 0f, side * 5f));
            Part(on, "Pages", Slab(new Vector3(wide, 0.016f, high)), paper).transform.SetLocalPositionAndRotation(new Vector3(side * wide * 0.5f, 0f, 0f), Quaternion.Euler(0f, 0f, side * 5f));
            // Written full on the left, half on the right.
            for (int i = 0; i < (side < 0f ? 13 : 6); i++)
            {
                float length = wide * (0.62f + 0.16f * Mathf.PerlinNoise(i * 1.7f, side + 3f));
                Part(on, "Line", Slab(new Vector3(length, 0.0006f, 0.0032f)), ink).transform.SetLocalPositionAndRotation(
                    new Vector3(side * wide * 0.5f - (wide * 0.78f - length) * 0.5f, 0.0085f, high * 0.40f - i * 0.0135f), Quaternion.Euler(0f, 0f, side * 5f));
            }
        }
    }

    static Mesh Slab(Vector3 size)
    {
        var points = new List<Vector3>();
        var faces = new List<int>();
        foreach (var way in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
        {
            var a = new Vector3(way.y, way.z, way.x);
            var b = Vector3.Cross(way, a);
            int first = points.Count;
            foreach (var (u, v) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) }) points.Add(Vector3.Scale(way + a * u + b * v, size) * 0.5f);
            faces.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
        }
        return Whole(points, faces);
    }

    /// <summary>Between the tips of finger and thumb, pointing along a way, turned about itself by some degrees.</summary>
    public static void Hold(Transform thing, Transform finger, Transform thumb, Vector3 along, float turned, Transform hangs = null)
    {
        if (finger == null || thumb == null) return;
        var held = thing.GetComponent<HeldThing>();
        if (held == null) held = thing.gameObject.AddComponent<HeldThing>();
        (held.finger, held.thumb, held.along, held.turned, held.hangs) = (finger, thumb, along, turned, hangs);
    }

    static Mesh bone;
    /// <summary>A bone of a finger: 1 long and 1 thick (its radius), from where it stands along its own forward.</summary>
    public static Mesh Bone => bone != null ? bone : bone = Turned(10, (0f, 0f), (0.015f, 0.72f), (0.06f, 1.02f), (0.13f, 0.90f), (0.26f, 0.60f), (0.50f, 0.50f), (0.74f, 0.58f), (0.87f, 0.84f), (0.95f, 0.92f), (0.99f, 0.62f), (1f, 0f));

    /// <summary>A shape turned on a lathe round its own forward: places along it and how wide it is there.</summary>
    static Mesh Turned(int sides, params (float at, float wide)[] line)
    {
        var points = new List<Vector3>();
        var faces = new List<int>();
        for (int k = 0; k + 1 < line.Length; k++)
        {
            int first = points.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                points.Add(way * line[k].wide + Vector3.forward * line[k].at);
                points.Add(way * line[k + 1].wide + Vector3.forward * line[k + 1].at);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = first + i * 2;
                faces.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
        }
        return Whole(points, faces);
    }

    /// <summary>Something flat with a ridge down the middle of both faces: places along it and half its width there.</summary>
    static Mesh Leaf((float at, float half)[] line, float thick)
    {
        var points = new List<Vector3>();
        var faces = new List<int>();
        foreach (float up in new[] { 1f, -1f })
            foreach (float side in new[] { 1f, -1f })
            {
                int first = points.Count;
                foreach (var (at, half) in line)
                {
                    points.Add(new Vector3(0f, up * thick * Mathf.Min(1f, half / 0.0022f), at));
                    points.Add(new Vector3(side * half, 0f, at));
                }
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    int a = first + i * 2;
                    faces.AddRange(up * side > 0f ? new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 } : new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                }
            }
        return Whole(points, faces);
    }

    static Mesh Whole(List<Vector3> points, List<int> faces)
    {
        var mesh = new Mesh();
        mesh.SetVertices(points);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}

/// <summary>A card that is turned to whoever is looking.</summary>
[DefaultExecutionOrder(70)]
public sealed class FacesEye : MonoBehaviour
{
    void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Turn;
    void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Turn;
    void Turn(UnityEngine.Rendering.ScriptableRenderContext _, Camera eye) => transform.rotation = eye.transform.rotation;
}

/// <summary>Kept between two fingertips, after everything that moves them.</summary>
[DefaultExecutionOrder(60)]
public sealed class HeldThing : MonoBehaviour
{
    public Transform finger, thumb;
    public Vector3 along = Vector3.forward;
    public float turned;
    [Tooltip("Of it, whatever hangs straight down, and swings.")]
    public Transform hangs;

    void LateUpdate()
    {
        if (finger == null || thumb == null) return;
        transform.SetPositionAndRotation((finger.position + thumb.position) * 0.5f + along * 0.02f, Quaternion.AngleAxis(turned, along) * Quaternion.LookRotation(along));
        if (hangs != null) hangs.rotation = Quaternion.AngleAxis(turned * 1.6f, Vector3.up) * Quaternion.Euler(5f * Mathf.Sin(Time.time * 5.1f), 0f, 4f * Mathf.Sin(Time.time * 4.3f)) * Quaternion.LookRotation(Vector3.down, Vector3.forward);
    }
}
