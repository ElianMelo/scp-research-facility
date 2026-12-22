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
/// shadow on the wall the layout keeps for it, the rot that runs down the walls round the desk, the haze over the operator's eyes,
/// the corruption of the camera feed on the terminal and the dust shaken from the ceiling.
/// Called by ExperimentSceneBuilder, which wires the countermeasure panel and the components.
/// </summary>
public static class InterferenceRigBuilder
{
    const string MaterialDir = "Assets/_Project/Materials/Anomaly";
    const string ResourceDir = "Assets/_Project/Resources";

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
    }

    public static Rig Build(string id, Transform control, Camera op, Transform subject, TerminalScreen terminal)
    {
        var noise = VfxTextureBuilder.Generate().noise;
        if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Anomaly");

        var root = new GameObject("Interference").transform;
        root.SetParent(control, false);

        // Where the walls are, and which of them takes the shadow, is the layout's to say.
        var office = OfficeKit.Current;
        const float ceiling = OfficeKit.RoomHeight;
        var rig = new Rig { Root = root };
        rig.ShadowLight = EmergencyLamp(root, office.shadowLamp, office.shadowIntensity);

        rig.Caster = SubjectShadow.Copy(subject, root);
        // It may fall on a wall of the hall, beyond the glass.
        if (rig.Caster != null) OfficeKit.SetLayers(rig.Caster.gameObject, OfficeKit.Both);
        rig.Melt = WallMelt(id, root, noise, office.melt, ceiling);
        rig.Haze = ScreenHaze(op, noise);
        rig.Feed = FeedImage(terminal, noise);
        rig.Dust = CeilingDust(root, noise, ceiling);
        HijackMaterials();

        // The haze shows the operator's view doubled: it reads the frame drawn so far.
        var data = op.GetUniversalAdditionalCameraData();
        data.requiresColorOption = CameraOverrideOption.On;
        return rig;
    }

    /// <summary>
    /// A red emergency lamp, off until the subject's shadow shows: it throws the shadow onto the
    /// layout's wall, as if the thing stood between them.
    /// ControlRoomAnomalyFx takes its intensity as the level to come on to.
    /// </summary>
    static Light EmergencyLamp(Transform root, Vector3 position, float intensity)
    {
        var light = new GameObject("Light_Emergency").AddComponent<Light>();
        light.transform.SetParent(root, true);
        light.transform.position = position;
        light.type = LightType.Point;
        light.color = new Color(1f, 0.42f, 0.3f);
        light.intensity = intensity;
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
        OfficeKit.OnLayers(light, OfficeKit.Both);
        light.enabled = false;
        return light;
    }

    // ---------------------------------------------------------------- the walls running

    /// <summary>
    /// A grid over the walls and windows round the desk, just in front of them, drawn with the
    /// WallMelt shader. SCP-106's corrosion is black mucus with a rusted halo; SCP-939's amnestic
    /// breath makes the walls seem to run red. Every room gets one, since either subject may be
    /// loaded into it: both looks are made for this room's walls and WallMeltStyle picks one when
    /// the room loads.
    /// </summary>
    static Renderer WallMelt(string id, Transform root, Texture2D noise, Vector3[] path, float top)
    {
        // The looks were once one per room, named after it.
        AssetDatabase.DeleteAsset($"{MaterialDir}/Anomaly_WallMelt_939.mat");
        AssetDatabase.DeleteAsset($"{MaterialDir}/Anomaly_WallMelt_106.mat");

        var go = new GameObject("WallMelt");
        go.transform.SetParent(root, false);
        go.AddComponent<MeshFilter>().sharedMesh = WallGrid(id, path, 0.12f, top - 0.01f);
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.renderingLayerMask = OfficeKit.Both;
        r.enabled = false;

        // Along the walls in metres: the middle of the stretch ahead is behind the monitor, so it
        // starts on either side of it, where the seat sees the glass.
        float length = 0f;
        for (int i = 1; i < path.Length; i++) length += Vector3.Distance(path[i - 1], path[i]);
        float mid = length * 0.5f;
        var bleed = Mat($"Anomaly_WallMelt_{id}_Bleed", "SCP/Anomaly/WallMelt", noise, m =>
        {
            m.SetFloat("_Amount", 0f);
            m.SetVector("_Seed0", new Vector4(mid - 1.75f, top - 0.35f, 1.3f, 0f));
            m.SetVector("_Seed1", new Vector4(mid + 1.9f, top - 0.45f, 1.2f, 0f));
            m.SetVector("_Seed2", new Vector4(mid - 2.8f, top - 0.1f, 1.0f, 0f));
            m.SetColor("_Color", new Color(0.08f, 0.012f, 0.01f));
            m.SetColor("_RotColor", new Color(0.2f, 0.07f, 0.05f));
            m.SetFloat("_DripLength", 1.8f);
            m.SetFloat("_Bulge", 0.015f);
        });
        // From the corners and the ceiling, where it comes through.
        var rot = Mat($"Anomaly_WallMelt_{id}_Rot", "SCP/Anomaly/WallMelt", noise, m =>
        {
            m.SetFloat("_Amount", 0f);
            m.SetVector("_Seed0", new Vector4(mid - 1.6f, top - 0.2f, 1.6f, 0f));
            m.SetVector("_Seed1", new Vector4(mid + 2.2f, top - 0.2f, 1.4f, 0f));
            m.SetVector("_Seed2", new Vector4(mid + 1.2f, top, 1.0f, 0f));
            m.SetColor("_Color", new Color(0.018f, 0.014f, 0.01f));
            m.SetColor("_RotColor", new Color(0.16f, 0.08f, 0.03f));
            m.SetFloat("_Specular", 0.75f);
            m.SetFloat("_DripLength", 1.4f);
            m.SetFloat("_Bulge", 0.03f);
        });
        // The partner's look until the room loads and picks.
        r.sharedMaterial = id == "106" ? rot : bleed;
        go.AddComponent<WallMeltStyle>().Configure(bleed, rot);
        return r;
    }

    /// <summary>
    /// A grid standing on a path of walls (left to right as seen from the room), a little in front of
    /// them, turning their corners, its UVs in metres along the path and up it.
    /// </summary>
    static Mesh WallGrid(string id, Vector3[] path, float y0, float y1)
    {
        const float proud = 0.034f, cell = 0.07f;
        const int rows = 36;
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        float metres = 0f;
        Vector3 Out(int i)
        {
            var along = (path[i + 1] - path[i]).normalized;
            return new Vector3(along.z, 0f, -along.x);
        }
        for (int s = 0; s + 1 < path.Length; s++)
        {
            Vector3 a = path[s], b = path[s + 1], along = (b - a).normalized, n = Out(s);
            // Mitred where it meets its neighbours, so the ooze runs round the corner unbroken.
            Vector3 Corner(Vector3 at, int other)
            {
                if (other < 0 || other + 1 >= path.Length) return at + n * proud;
                var m = (n + Out(other)).normalized;
                return at + m * (proud / Mathf.Max(0.3f, Vector3.Dot(m, n)));
            }
            Vector3 from = Corner(a, s - 1), to = Corner(b, s + 1);
            float length = Vector3.Distance(a, b);
            int cols = Mathf.Max(2, Mathf.CeilToInt(length / cell)), k = vertices.Count;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++)
                {
                    float u = i / (float)cols, y = Mathf.Lerp(y0, y1, j / (float)rows);
                    vertices.Add(Vector3.Lerp(from, to, u) + Vector3.up * y);
                    normals.Add(n);
                    tangents.Add(new Vector4(along.x, along.y, along.z, -1f));
                    uvs.Add(new Vector2(metres + length * u, y));
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int p = k + j * (cols + 1) + i, q = p + cols + 1;
                    // Clockwise seen from the room.
                    triangles.AddRange(new[] { p, q, q + 1, p, q + 1, p + 1 });
                }
            metres += length;
        }
        var mesh = new Mesh { name = "WallMeltGrid_" + id };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        // The melt bulges out of the wall: room for it in the bounds.
        var bounds = mesh.bounds;
        bounds.Expand(0.2f);
        mesh.bounds = bounds;
        var file = $"{MaterialDir}/WallMeltGrid_{id}.asset";
        AssetDatabase.DeleteAsset(file);
        AssetDatabase.CreateAsset(mesh, file);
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

    // ---------------------------------------------------------------- the hijack

    /// <summary>
    /// The looks of the hijacked screen (HijackFeed, which is made at run time and loads them by name):
    /// its picture, and the points of light in the eyes of the copies.
    /// </summary>
    [MenuItem("Tools/Experiments/Build Hijack Materials")]
    public static void HijackMaterials()
    {
        Mat("HijackPicture", "SCP/Anomaly/HijackPicture", null, m =>
        {
            m.SetColor("_Color", new Color(0.93f, 1f, 0.98f));
            m.SetFloat("_Level", 1f);
            m.SetFloat("_Break", 0f);
        }, ResourceDir);
        Mat("HijackGlint", "Universal Render Pipeline/Unlit", null, m => m.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1f)), ResourceDir);
    }

    // ---------------------------------------------------------------- dust

    /// <summary>Grit shaken down from the ceiling over the desk when something hits the room (emitted by hand).</summary>
    static ParticleSystem CeilingDust(Transform root, Texture2D noise, float ceiling)
    {
        var go = new GameObject("CeilingDust");
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(new Vector3(0f, ceiling - 0.05f, 0.75f), Quaternion.LookRotation(Vector3.down));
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

    static Material Mat(string name, string shaderName, Texture2D noise, System.Action<Material> setup, string dir = MaterialDir)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogWarning("Shader not found: " + shaderName); return null; }
        var path = $"{dir}/{name}.mat";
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
