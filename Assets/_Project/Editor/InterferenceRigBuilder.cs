using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// The scene side of what a room's subject does to the control room when it fights back
/// (ContainmentInterference, ControlRoomAnomalyFx): a shadow-only copy of the subject to throw its
/// shadow on the back wall, the rot that runs down the back wall, the haze over the operator's eyes,
/// the corruption of the camera feed on the terminal and the dust shaken from the ceiling.
/// Called by ExperimentSceneBuilder, which wires the countermeasure panel and the components.
/// </summary>
public static class InterferenceRigBuilder
{
    const string MaterialDir = "Assets/_Project/Materials/Anomaly";

    public struct Rig
    {
        /// <summary>The rig's own object in the control room, for the effects' driver.</summary>
        public Transform Root;
        public Transform Caster;
        /// <summary>The emergency lamp behind the seat that throws the shadow.</summary>
        public Light ShadowLight;
        public Renderer Melt, Haze;
        public RawImage Feed;
        public ParticleSystem Dust;
        public float WallZ;
        /// <summary>The part of the back wall the subject's shadow falls on: x from, x to, y from, y to.</summary>
        public Vector4 ShadowArea;
    }

    public static Rig Build(string id, Transform control, Camera op, Transform subject, TerminalScreen terminal)
    {
        var noise = VfxTextureBuilder.Generate().noise;
        if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Anomaly");

        var root = new GameObject("Interference").transform;
        root.SetParent(control, false);

        // The room box: DressRoom pushed its plain walls back 8 cm behind the panels' faces.
        float wallZ = Face(control, "Wall_Back", b => b.min.z - 0.08f, 1.75f);
        float left = Face(control, "Wall_Left", b => b.max.x + 0.08f, -2f);
        float right = Face(control, "Wall_Right", b => b.min.x - 0.08f, 2f);
        float ceiling = Face(control, "Ceiling", b => b.min.y, 2.6f);
        float front = Face(control, "Wall_Front", b => b.max.z + 0.08f, -1.75f);

        var rig = new Rig { Root = root, WallZ = wallZ };
        // The strip of back wall the seat sees left of the monitor, running a little way behind it
        // so the shape can slip out of sight there.
        var crt = control.Find("Crt");
        var cb = crt != null ? crt.GetComponent<Renderer>().bounds : new Bounds(new Vector3(0f, 1.46f, 1.29f), new Vector3(1.7f, 1.6f, 0.8f));
        var eye = op.transform.position;
        float seen = eye.x + (cb.min.x - eye.x) * (wallZ - eye.z) / (cb.min.z - eye.z);
        rig.ShadowArea = new Vector4(left + 0.05f, seen + 0.3f, 1.05f, ceiling - 0.1f);
        rig.ShadowLight = EmergencyLamp(root, new Vector3(Mathf.Lerp(left, cb.min.x, 0.85f), ceiling - 0.3f, front + 0.2f));

        rig.Caster = ShadowCaster(root, subject);
        rig.Melt = WallMelt(id, root, noise, wallZ, left, right, ceiling);
        rig.Haze = ScreenHaze(op, noise);
        rig.Feed = FeedImage(terminal, noise);
        rig.Dust = CeilingDust(root, noise, ceiling, wallZ);

        // The haze shows the operator's view doubled: it reads the frame drawn so far.
        var data = op.GetUniversalAdditionalCameraData();
        data.requiresColorOption = CameraOverrideOption.On;
        return rig;
    }

    static float Face(Transform control, string name, System.Func<Bounds, float> face, float fallback)
    {
        var t = control.Find(name);
        var r = t != null ? t.GetComponent<Renderer>() : null;
        return r != null ? face(r.bounds) : fallback;
    }

    // ---------------------------------------------------------------- the subject's shadow

    static readonly System.Type[] Kept = { typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SkinnedMeshRenderer), typeof(Animator) };

    /// <summary>
    /// A copy of the subject's model with nothing but its meshes and animator, casting shadows only.
    /// ControlRoomAnomalyFx places it between the ceiling light and the back wall; its renderers
    /// stay off until a shadow is wanted.
    /// </summary>
    static Transform ShadowCaster(Transform root, Transform subject)
    {
        if (subject == null) return null;
        var copy = Object.Instantiate(subject.gameObject, subject.position, subject.rotation, root);
        copy.name = "SubjectShadow";
        copy.transform.localScale = subject.lossyScale;
        // Scripts first (they may require the rest), then anything else that is not a mesh or the animator.
        foreach (var c in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<Component>(true))
            if (c != null && !Kept.Any(k => k.IsInstanceOfType(c))) Object.DestroyImmediate(c);
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
        }
        // Parked out of the way under the floor; it is moved into place when it shows.
        copy.transform.position = new Vector3(0f, -10f, 0f);
        return copy.transform;
    }

    /// <summary>
    /// A red emergency lamp over the door behind the seat, off until the subject's shadow shows: it
    /// throws the shadow forward onto the back wall, as if the thing stood behind the operator.
    /// ControlRoomAnomalyFx takes its intensity as the level to come on to.
    /// </summary>
    static Light EmergencyLamp(Transform root, Vector3 position)
    {
        var light = new GameObject("Light_Emergency").AddComponent<Light>();
        light.transform.SetParent(root, true);
        light.transform.position = position;
        light.type = LightType.Point;
        light.color = new Color(1f, 0.42f, 0.3f);
        light.intensity = 4.5f;
        light.range = 7f;
        // A hard, fine shadow: the shape has to read on a narrow strip of wall.
        light.shadows = LightShadows.Hard;
        light.shadowNearPlane = 0.1f;
        light.shadowBias = 0.02f;
        light.shadowNormalBias = 0.2f;
        var data = light.GetComponent<UniversalAdditionalLightData>();
        if (data == null) data = light.gameObject.AddComponent<UniversalAdditionalLightData>();
        var so = new SerializedObject(data);
        var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
        if (tier != null) { tier.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh; so.ApplyModifiedPropertiesWithoutUndo(); }
        light.enabled = false;
        return light;
    }

    // ---------------------------------------------------------------- the back wall running

    /// <summary>
    /// A grid quad over the back wall, a few millimetres in front of it, drawn with the WallMelt
    /// shader. SCP-106's corrosion is black mucus with a rusted halo; SCP-939's amnestic breath
    /// makes the wall seem to run red. Rooms whose interferences don't use it get none.
    /// </summary>
    static Renderer WallMelt(string id, Transform root, Texture2D noise, float wallZ, float left, float right, float top)
    {
        if (id != "939" && id != "106") return null;
        var go = new GameObject("WallMelt");
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(new Vector3(0f, 0f, wallZ - 0.006f), Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = WallGrid(id, left + 0.02f, right - 0.02f, 0.15f, top - 0.02f);
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.enabled = false;

        bool rot = id == "106";
        r.sharedMaterial = Mat("Anomaly_WallMelt_" + id, "SCP/Anomaly/WallMelt", noise, m =>
        {
            m.SetFloat("_Amount", 0f);
            if (rot)
            {
                // From the corners and the ceiling, where it comes through.
                m.SetVector("_Seed0", new Vector4(left + 0.7f, top - 0.35f, 1.6f, 0f));
                m.SetVector("_Seed1", new Vector4(right - 0.6f, top - 0.2f, 1.3f, 0f));
                m.SetVector("_Seed2", new Vector4(0f, top, 1.0f, 0f));
                m.SetColor("_Color", new Color(0.018f, 0.014f, 0.01f));
                m.SetColor("_RotColor", new Color(0.16f, 0.08f, 0.03f));
                m.SetFloat("_DripLength", 1.4f);
                m.SetFloat("_Bulge", 0.03f);
            }
            else
            {
                // The wall seems to bleed and run, beside the monitor and above it.
                m.SetVector("_Seed0", new Vector4(left + 0.9f, top - 0.5f, 1.3f, 0f));
                m.SetVector("_Seed1", new Vector4(right - 0.9f, top - 0.6f, 1.2f, 0f));
                m.SetVector("_Seed2", new Vector4(0f, top - 0.1f, 0.9f, 0f));
                m.SetColor("_Color", new Color(0.08f, 0.012f, 0.01f));
                m.SetColor("_RotColor", new Color(0.2f, 0.07f, 0.05f));
                m.SetFloat("_DripLength", 1.8f);
                m.SetFloat("_Bulge", 0.015f);
            }
        });
        return r;
    }

    /// <summary>A flat grid facing -Z, in metres, fine enough for the melt to bulge out of the wall.</summary>
    static Mesh WallGrid(string id, float x0, float x1, float y0, float y1)
    {
        const int cols = 64, rows = 40;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float u = i / (float)cols, v = j / (float)rows;
                vertices.Add(new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v), 0f));
                normals.Add(Vector3.back);
                uvs.Add(new Vector2(u, v));
            }
        var triangles = new List<int>();
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                int a = j * (cols + 1) + i, b = a + 1, c = a + cols + 1, d = c + 1;
                // Clockwise seen from the front (-Z).
                triangles.AddRange(new[] { a, c, d, a, d, b });
            }
        var mesh = new Mesh { name = "WallMeltGrid_" + id };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        // The melt bulges out of the wall: room for it in the bounds.
        var bounds = mesh.bounds;
        bounds.Expand(new Vector3(0f, 0f, 0.2f));
        mesh.bounds = bounds;
        var path = $"{MaterialDir}/WallMeltGrid_{id}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ---------------------------------------------------------------- the operator's eyes

    /// <summary>
    /// A small quad just in front of the operator's camera, drawn with the ScreenHaze shader over
    /// the whole view (the shader places it by its uvs, whatever its size).
    /// </summary>
    static Renderer ScreenHaze(Camera op, Texture2D noise)
    {
        var go = new GameObject("ScreenHaze");
        go.transform.SetParent(op.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(op.nearClipPlane * 3f, 0.06f));
        go.transform.localScale = Vector3.one * 0.05f;
        go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.enabled = false;
        r.sharedMaterial = Mat("Anomaly_ScreenHaze", "SCP/Anomaly/ScreenHaze", noise, m =>
        {
            m.SetFloat("_Haze", 0f);
            m.SetFloat("_Double", 0f);
            m.SetFloat("_Dark", 0f);
            m.SetFloat("_Black", 0f);
        });
        return r;
    }

    // ---------------------------------------------------------------- the camera feed

    /// <summary>The terminal's camera feed, drawn through the FeedCorrupt shader (clean at rest).</summary>
    static RawImage FeedImage(TerminalScreen terminal, Texture2D noise)
    {
        var t = terminal != null ? terminal.transform.Find("FeedFrame/Feed") : null;
        var image = t != null ? t.GetComponent<RawImage>() : null;
        if (image == null) { Debug.LogWarning("No terminal feed image for the interference"); return null; }
        image.material = Mat("Anomaly_FeedCorrupt", "SCP/Anomaly/FeedCorrupt", noise, m =>
        {
            m.SetColor("_Color", Color.white);
            foreach (var p in new[] { "_Snow", "_Tear", "_Ghost", "_Decay", "_Black" }) m.SetFloat(p, 0f);
        });
        return image;
    }

    // ---------------------------------------------------------------- dust

    /// <summary>Grit shaken down from the ceiling over the desk when something hits the room (emitted by hand).</summary>
    static ParticleSystem CeilingDust(Transform root, Texture2D noise, float ceiling, float wallZ)
    {
        var go = new GameObject("CeilingDust");
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(new Vector3(0f, ceiling - 0.05f, Mathf.Lerp(-0.4f, wallZ, 0.55f)), Quaternion.LookRotation(Vector3.down));
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.4f, 0.36f, 0.9f), new Color(0.25f, 0.24f, 0.22f, 0.7f));
        main.gravityModifier = 0.35f;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(3.2f, 1.6f, 0.02f);
        var noiseModule = ps.noise;
        noiseModule.enabled = true;
        noiseModule.strength = 0.08f;
        noiseModule.frequency = 0.6f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.minParticleSize = 0.0015f;
        r.sharedMaterial = Mat("Anomaly_CeilingDust", "Universal Render Pipeline/Particles/Unlit", noise, m =>
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
        });
        return ps;
    }

    // ---------------------------------------------------------------- materials

    static Material Mat(string name, string shaderName, Texture2D noise, System.Action<Material> setup)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogWarning("Shader not found: " + shaderName); return null; }
        var path = $"{MaterialDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noise);
        setup?.Invoke(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
