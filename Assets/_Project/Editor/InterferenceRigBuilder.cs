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
/// shadow on the wall the layout keeps for it, the room melting into something else (RoomMelt), the haze over the operator's eyes,
/// the corruption of the camera feed on the terminal and the dust shaken from the ceiling.
/// Called by ExperimentSceneBuilder, which wires the countermeasure station and the components.
/// </summary>
public static class InterferenceRigBuilder
{
    const string MaterialDir = "Assets/_Project/Materials/Anomaly";
    const string ResourceDir = "Assets/_Project/Resources";

    static Texture2D flowTex, decayTex, crystalTex;

    public struct Rig
    {
        /// <summary>The rig's own object in the control room, for the effects' driver.</summary>
        public Transform Root;
        public Transform Caster;
        /// <summary>The emergency lamp behind the seat that throws the shadow.</summary>
        public Light ShadowLight;
        public RoomMelt Melt;
        public RoomMarks Marks;
        public OperatorSight Haze;
        public RawImage Feed;
        public ParticleSystem Dust;
    }

    public static Rig Build(string id, Transform control, Camera op, Transform subject, TerminalScreen terminal)
    {
        Texture2D noise;
        (noise, flowTex, decayTex, crystalTex) = VfxTextureBuilder.Generate();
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
        rig.Melt = Melt(id, root, control, op, noise, office.melt, ceiling);
        rig.Marks = Marks(root, control, op, noise, ceiling);
        rig.Haze = ScreenHaze(op, noise);
        rig.Feed = FeedImage(terminal, noise);
        rig.Dust = CeilingDust(root, noise, ceiling);
        FigureMaterials();
        EndingBuilder.Build();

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
    /// The room turning into something else (RoomMelt): a full-screen quad in front of the operator's
    /// camera that paints on every surface it sees (Otherworld), a grid of liquid over the windows
    /// round the desk (WallMelt), flakes and ash, and drips from the ceiling. Any subject may be loaded
    /// into any room, so every room gets all four looks and RoomMelt picks one when it loads: SCP-106's
    /// black rot over rust, SCP-939's walls that bleed and turn to sinew, SCP-049's jaundiced plaster
    /// with dark veins, SCP-650's stone split by what it has absorbed.
    /// </summary>
    static RoomMelt Melt(string id, Transform root, Transform control, Camera op, Texture2D noise, Vector3[] path, float top)
    {
        // Looks of the melt before this one.
        foreach (var old in new[] { "939", "106", "939_Bleed", "939_Rot", "049_Bleed", "049_Rot", "650_Bleed", "650_Rot", "106_Bleed", "106_Rot" })
            AssetDatabase.DeleteAsset($"{MaterialDir}/Anomaly_WallMelt_{old}.mat");

        var holder = new GameObject("RoomMelt");
        holder.transform.SetParent(root, false);

        var quad = new GameObject("Otherworld");
        quad.transform.SetParent(op.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(op.nearClipPlane * 3f, 0.06f));
        quad.transform.localScale = Vector3.one * 0.05f;
        quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var paint = Plain(quad.AddComponent<MeshRenderer>());

        var grid = new GameObject("WallMelt");
        grid.transform.SetParent(holder.transform, false);
        grid.AddComponent<MeshFilter>().sharedMesh = WallGrid(id, path, 0.12f, top - 0.01f);
        var goo = Plain(grid.AddComponent<MeshRenderer>());

        // Along the walls in metres: the middle of the stretch ahead is behind the monitor, so it
        // hangs lowest on either side of it, where the seat sees the glass.
        float length = 0f;
        for (int i = 1; i < path.Length; i++) length += Vector3.Distance(path[i - 1], path[i]);
        float mid = length * 0.5f;
        Material Goo(string name, Color thick, Color thin, Color fill, float hang, float skin, float gloss) => Mat($"Anomaly_Goo_{id}_{name}", "SCP/Anomaly/WallMelt", noise, m =>
        {
            m.SetFloat("_Amount", 0f);
            m.SetFloat("_Top", top);
            m.SetVector("_Seed0", new Vector4(mid - 1.65f, top - 0.2f, 1.5f, 0f));
            m.SetVector("_Seed1", new Vector4(mid + 2.1f, top - 0.2f, 1.4f, 0f));
            m.SetVector("_Seed2", new Vector4(mid - 2.9f, top, 1.1f, 0f));
            m.SetColor("_Color", thick);
            m.SetColor("_ThinColor", thin);
            m.SetColor("_Fill", fill);
            m.SetFloat("_Hang", hang);
            m.SetFloat("_Skin", skin);
            m.SetFloat("_Gloss", gloss);
        });

        var looks = new[]
        {
            new RoomMelt.Look
            {
                subject = SubjectId.Scp106, hang = 1f, shed = 1f, leak = 1f, light = new Color(1f, 0.42f, 0.14f),
                paint = Otherworld("Rot", noise, m =>
                {
                    m.SetColor("_Stain", new Color(0.56f, 0.44f, 0.27f));
                    m.SetColor("_VeinColor", new Color(0.02f, 0.012f, 0.008f));
                    m.SetColor("_Deep", new Color(0.022f, 0.012f, 0.008f));
                    m.SetColor("_Mid", new Color(0.19f, 0.078f, 0.028f));
                    m.SetColor("_High", new Color(0.44f, 0.21f, 0.085f));
                    m.SetFloat("_Sinew", 0.18f);
                    m.SetFloat("_Grate", 0.75f);
                    m.SetColor("_GrateGlow", new Color(0.85f, 0.25f, 0.05f));
                    m.SetColor("_EdgeGlow", new Color(0.6f, 0.2f, 0.045f));
                    m.SetColor("_Wet", new Color(0.018f, 0.012f, 0.008f));
                    m.SetFloat("_Wetness", 0.85f);
                    m.SetColor("_Fill", new Color(0.055f, 0.034f, 0.024f));
                }),
                goo = Goo("Rot", new Color(0.018f, 0.012f, 0.008f), new Color(0.3f, 0.11f, 0.03f), new Color(0.024f, 0.014f, 0.01f), 1.15f, 0.7f, 160f),
                flake = Flake("Rot", noise, new Color(0.34f, 0.35f, 0.29f), new Color(0.24f, 0.1f, 0.04f), new Color(2.2f, 0.65f, 0.12f), 1f),
                drip = Flake("Drip_Rot", noise, new Color(0.03f, 0.022f, 0.016f), new Color(0.03f, 0.022f, 0.016f), Color.black, 0f),
            },
            new RoomMelt.Look
            {
                subject = SubjectId.Scp939, hang = 1f, shed = 0.55f, leak = 0.9f, light = new Color(1f, 0.16f, 0.1f),
                paint = Otherworld("Bleed", noise, m =>
                {
                    m.SetColor("_Stain", new Color(0.7f, 0.43f, 0.37f));
                    m.SetColor("_VeinColor", new Color(0.13f, 0.012f, 0.01f));
                    m.SetColor("_Deep", new Color(0.05f, 0.006f, 0.006f));
                    m.SetColor("_Mid", new Color(0.27f, 0.035f, 0.028f));
                    m.SetColor("_High", new Color(0.56f, 0.16f, 0.12f));
                    m.SetFloat("_Sinew", 1f);
                    m.SetFloat("_Breathe", 0.85f);
                    m.SetFloat("_Grate", 0f);
                    m.SetColor("_EdgeGlow", new Color(0.4f, 0.03f, 0.02f));
                    m.SetColor("_VeinGlow", new Color(0.16f, 0.008f, 0.005f));
                    m.SetColor("_Wet", new Color(0.085f, 0.005f, 0.004f));
                    m.SetFloat("_Wetness", 0.95f);
                    m.SetFloat("_Gloss", 160f);
                    m.SetColor("_Fill", new Color(0.055f, 0.022f, 0.02f));
                }),
                goo = Goo("Bleed", new Color(0.06f, 0.004f, 0.004f), new Color(0.72f, 0.05f, 0.03f), new Color(0.035f, 0.006f, 0.005f), 1.2f, 1f, 200f),
                flake = Flake("Bleed", noise, new Color(0.34f, 0.31f, 0.27f), new Color(0.26f, 0.04f, 0.03f), new Color(0.5f, 0.03f, 0.02f), 1f),
                drip = Flake("Drip_Bleed", noise, new Color(0.16f, 0.008f, 0.006f), new Color(0.16f, 0.008f, 0.006f), Color.black, 0f),
            },
            new RoomMelt.Look
            {
                subject = SubjectId.Scp049, hang = 0.5f, shed = 0.7f, leak = 0.3f, light = new Color(0.75f, 0.85f, 0.3f),
                paint = Otherworld("Pestilence", noise, m =>
                {
                    m.SetColor("_Stain", new Color(0.66f, 0.64f, 0.34f));
                    m.SetColor("_VeinColor", new Color(0.035f, 0.02f, 0.05f));
                    m.SetFloat("_Veins", 1f);
                    m.SetColor("_VeinGlow", new Color(0.035f, 0.012f, 0.05f));
                    m.SetColor("_Deep", new Color(0.018f, 0.017f, 0.01f));
                    m.SetColor("_Mid", new Color(0.15f, 0.13f, 0.055f));
                    m.SetColor("_High", new Color(0.38f, 0.34f, 0.18f));
                    m.SetFloat("_Sinew", 0.6f);
                    m.SetFloat("_Breathe", 0.5f);
                    m.SetFloat("_Grate", 0f);
                    m.SetFloat("_Band", 2.1f);
                    m.SetFloat("_Smear", 0.24f);
                    m.SetColor("_EdgeGlow", new Color(0.12f, 0.14f, 0.03f));
                    m.SetColor("_Wet", new Color(0.045f, 0.045f, 0.012f));
                    m.SetFloat("_Wetness", 0.6f);
                    m.SetColor("_Fill", new Color(0.042f, 0.04f, 0.024f));
                }),
                goo = Goo("Pestilence", new Color(0.035f, 0.032f, 0.012f), new Color(0.5f, 0.46f, 0.12f), new Color(0.02f, 0.02f, 0.008f), 0.9f, 1f, 90f),
                flake = Flake("Pestilence", noise, new Color(0.42f, 0.4f, 0.26f), new Color(0.2f, 0.17f, 0.08f), new Color(0.25f, 0.28f, 0.05f), 1f),
                drip = Flake("Drip_Pestilence", noise, new Color(0.09f, 0.085f, 0.03f), new Color(0.09f, 0.085f, 0.03f), Color.black, 0f),
            },
            new RoomMelt.Look
            {
                subject = SubjectId.Scp650, hang = 0f, shed = 0.85f, leak = 0f, light = new Color(0.6f, 1f, 0.7f),
                paint = Otherworld("Radiant", noise, m =>
                {
                    m.SetColor("_Stain", new Color(0.6f, 0.64f, 0.62f));
                    m.SetColor("_VeinColor", new Color(0.012f, 0.013f, 0.014f));
                    m.SetFloat("_Veins", 1f);
                    m.SetColor("_VeinGlow", new Color(0.2f, 0.42f, 0.25f));
                    m.SetColor("_Deep", new Color(0.01f, 0.011f, 0.012f));
                    m.SetColor("_Mid", new Color(0.06f, 0.063f, 0.068f));
                    m.SetColor("_High", new Color(0.19f, 0.2f, 0.21f));
                    m.SetFloat("_Sinew", 0f);
                    m.SetFloat("_Breathe", 0f);
                    m.SetFloat("_Smear", 0.06f);
                    m.SetFloat("_Grate", 0.55f);
                    m.SetColor("_GrateGlow", new Color(0.3f, 0.7f, 0.4f));
                    m.SetColor("_EdgeGlow", new Color(0.5f, 1.1f, 0.65f));
                    m.SetFloat("_Wetness", 0f);
                    m.SetColor("_Fill", new Color(0.028f, 0.034f, 0.031f));
                }),
                flake = Flake("Radiant", noise, new Color(0.3f, 0.31f, 0.3f), new Color(0.06f, 0.065f, 0.07f), new Color(1.2f, 2.4f, 1.5f), 1f),
            },
        };

        var (whole, work) = Desk(control);
        var spare = Mat("Anomaly_Spare", "SCP/Anomaly/Spare", null, null);
        var melt = holder.AddComponent<RoomMelt>();
        melt.Configure(control.GetComponentInChildren<Office>(), paint, goo, Flakes(holder.transform, looks[0].flake), Drips(holder.transform, looks[0].drip), looks, spare, whole, work, top);
        // The partner's look until the room loads and picks.
        var partner = looks.First(l => l.subject.ToString().EndsWith(id));
        paint.sharedMaterial = partner.paint;
        goo.sharedMaterial = partner.goo;
        return melt;
    }

    /// <summary>What the desk takes up with the monitor on it, and its top with the controls on it.</summary>
    static (Bounds whole, Bounds work) Desk(Transform control)
    {
        var desk = control.Find("Desk");
        var deskBox = desk != null ? TripoMockupKit.BoundsOf(desk.gameObject) : new Bounds(new Vector3(0f, 0.7f, 0.8f), new Vector3(2f, 1.4f, 1f));
        var crt = control.Find("Crt");
        var whole = deskBox;
        if (crt != null) whole.Encapsulate(TripoMockupKit.BoundsOf(crt.gameObject));
        var work = new Bounds(deskBox.center + Vector3.up * (deskBox.extents.y * 0.85f), Vector3.zero);
        foreach (var c in control.GetComponentsInChildren<Collider>())
        {
            var at = c.bounds;
            if (c.transform == desk || at.size.x > 0.6f || !deskBox.Intersects(at)) continue;
            work.Encapsulate(at);
        }
        return (whole, work);
    }

    /// <summary>
    /// What is done to the walls, the doorways and the dust on the desk (RoomMarks): another full-screen
    /// quad in front of the operator's camera, and the pieces that come off the walls.
    /// </summary>
    static RoomMarks Marks(Transform root, Transform control, Camera op, Texture2D noise, float top)
    {
        var holder = new GameObject("RoomMarks");
        holder.transform.SetParent(root, false);
        var quad = new GameObject("RoomMarksQuad");
        quad.transform.SetParent(op.transform, false);
        quad.transform.localPosition = new Vector3(0f, 0f, Mathf.Max(op.nearClipPlane * 3f, 0.06f));
        quad.transform.localScale = Vector3.one * 0.05f;
        quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var paint = Plain(quad.AddComponent<MeshRenderer>());
        paint.sharedMaterial = Mat("Anomaly_RoomMarks", "SCP/Anomaly/RoomMarks", noise, null);

        var chips = Emitter("Chips", holder.transform, 400);
        var main = chips.main;
        main.startRotation3D = true;
        main.gravityModifier = 1f;
        var r = chips.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = FlakeMesh();
        r.alignment = ParticleSystemRenderSpace.World;
        r.sharedMaterial = Flake("Chip", noise, new Color(0.4f, 0.4f, 0.35f), new Color(0.3f, 0.26f, 0.21f), Color.black, 0.8f);

        var marks = holder.AddComponent<RoomMarks>();
        marks.Configure(control.GetComponentInChildren<Office>(), paint, chips, Desk(control).work, top);
        return marks;
    }

    static Renderer Plain(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.renderingLayerMask = OfficeKit.Both;
        r.enabled = false;
        return r;
    }

    static Material Otherworld(string name, Texture2D noise, System.Action<Material> setup) => Mat("Anomaly_Otherworld_" + name, "SCP/Anomaly/Otherworld", noise, m =>
    {
        m.SetFloat("_Amount", 0f);
        setup(m);
    });

    static Material Flake(string name, Texture2D noise, Color front, Color back, Color edge, float torn) => Mat("Anomaly_Flake_" + name, "SCP/VFX/Flake", noise, m =>
    {
        m.SetColor("_Color", front);
        m.SetColor("_BackColor", back);
        m.SetColor("_EdgeGlow", edge);
        m.SetFloat("_Torn", torn);
    });

    /// <summary>Paint and ash: small curled sheets that tumble as they drift, emitted one by one by RoomMelt.</summary>
    static ParticleSystem Flakes(Transform root, Material material)
    {
        var ps = Emitter("Flakes", root, 900);
        var main = ps.main;
        main.startRotation3D = true;
        main.gravityModifier = -0.004f;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.16f;
        noise.frequency = 0.55f;
        noise.scrollSpeed = 0.2f;
        noise.octaveCount = 2;
        var drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.32f;
        drag.dampen = 0.04f;
        var turn = ps.rotationOverLifetime;
        turn.enabled = true;
        turn.separateAxes = true;
        turn.x = turn.y = turn.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.05f, 1f), new Keyframe(0.8f, 0.95f), new Keyframe(1f, 0.6f)));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = FlakeMesh();
        r.alignment = ParticleSystemRenderSpace.World;
        r.sharedMaterial = material;
        return ps;
    }

    /// <summary>What drips from the ceiling, drawn out by its fall.</summary>
    static ParticleSystem Drips(Transform root, Material material)
    {
        var ps = Emitter("Drips", root, 80);
        var main = ps.main;
        main.gravityModifier = 1f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 1.6f;
        r.velocityScale = 0.011f;
        r.sharedMaterial = material;
        return ps;
    }

    static ParticleSystem Emitter(string name, Transform root, int most)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.renderingLayerMask = OfficeKit.Both;
        r.minParticleSize = 0f;
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
        });
        return ps;
    }

    /// <summary>A sheet a metre across, curled up at two corners.</summary>
    static Mesh FlakeMesh()
    {
        const string file = MaterialDir + "/FlakeMesh.asset";
        const int n = 5;
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, v = j / (float)n, a = (u + v - 1f), b = u - v;
                vertices.Add(new Vector3(u - 0.5f, v - 0.5f, a * a * 0.42f - b * b * 0.1f));
                uvs.Add(new Vector2(u, v));
            }
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int p = j * (n + 1) + i, q = p + n + 1;
                triangles.AddRange(new[] { p, q, q + 1, p, q + 1, p + 1 });
            }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "FlakeMesh";
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(mesh, file);
        else EditorUtility.SetDirty(mesh);
        return mesh;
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

    /// <summary>The operator's view passed through the ScreenHaze shader (OperatorSight) while something is wrong with it.</summary>
    static OperatorSight ScreenHaze(Camera op, Texture2D noise)
    {
        var sight = op.gameObject.AddComponent<OperatorSight>();
        sight.Configure(Mat("Anomaly_ScreenHaze", "SCP/Anomaly/ScreenHaze", noise, m =>
        {
            foreach (var p in new[] { "_Haze", "_Double", "_Swim", "_Blood", "_Specks", "_Dark", "_Black" }) m.SetFloat(p, 0f);
        }));
        return sight;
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

    // ---------------------------------------------------------------- copies of the subject

    /// <summary>
    /// The looks of the copies of the subject (StaringFigure, WallFigure), which are made at run time and load them
    /// by name: the shape on the walls, and the points of light in their eyes.
    /// </summary>
    [MenuItem("Tools/Experiments/Build Figure Materials")]
    public static void FigureMaterials()
    {
        // Its shadow, or what a flash leaves of it, on the walls of the control room while a run is on (WallFigure).
        Mat("WallFigure", "SCP/Anomaly/WallFigure", VfxTextureBuilder.Generate().Item1, m =>
        {
            m.SetFloat("_Dark", 0.05f);
            m.SetColor("_Pool", new Color(0.4f, 0.3f, 0.21f));
            m.SetColor("_Flash", new Color(0.55f, 0.58f, 0.5f));
        }, ResourceDir);
        RoomMaterials();
        // One of them coming apart in the flashlight (BeamBurn).
        Mat("Undone", "SCP/Anomaly/Undone", VfxTextureBuilder.Generate().Item1, m => m.SetColor("_Ember", new Color(1.7f, 1.05f, 0.5f)), ResourceDir);
        Mat("HijackGlint", "Universal Render Pipeline/Unlit", null, m => m.SetColor("_BaseColor", new Color(0.95f, 0.98f, 1f)), ResourceDir);
    }

    // ---------------------------------------------------------------- the room afflicted

    /// <summary>
    /// What an interference may do to the control room besides melting it (RoomAfflictions, which is made at run
    /// time and loads them by name): the walls gone cold, hot or to glass, the dark, and the sparks off the hot ones.
    /// </summary>
    [MenuItem("Tools/Experiments/Build Room Affliction Materials")]
    public static void RoomMaterials()
    {
        Texture2D noise;
        (noise, flowTex, decayTex, crystalTex) = VfxTextureBuilder.Generate();
        // Their looks are the shaders' own; only what differs is set here.
        void Look(string name, System.Action<Material> setup = null) => Mat(name, "SCP/Anomaly/" + name, noise, m => { m.SetFloat("_Amount", 0f); setup?.Invoke(m); }, ResourceDir);
        Look("ColdWalls");
        Look("HotWalls");
        Look("GlassWalls");
        Look("Darkness");
        Look("StitchedWalls");
        Look("BreathingWalls");
        Look("RecordedWalls");
        Look("Flood");
        Look("Upward");
        Mat("Traces", "SCP/Anomaly/Traces", noise, null, ResourceDir);
        Mat("ExtraDoorway", "SCP/Anomaly/ExtraDoorway", noise, null, ResourceDir);
        Mat("WrongWindow", "SCP/Anomaly/WrongWindow", noise, null, ResourceDir);
        // What rises: water, grit and paper; and the coat of whoever sits in the wrong window.
        Mat("RisingDrop", "SCP/VFX/Flake", noise, m =>
        {
            m.SetColor("_Color", new Color(0.32f, 0.33f, 0.3f));
            m.SetColor("_BackColor", new Color(0.16f, 0.16f, 0.14f));
            m.SetColor("_EdgeGlow", Color.black);
            m.SetFloat("_LightInfluence", 1.6f);
            m.SetFloat("_Torn", 0f);
        }, ResourceDir);
        Mat("RisingGrit", "SCP/VFX/Flake", noise, m =>
        {
            m.SetColor("_Color", new Color(0.4f, 0.38f, 0.33f));
            m.SetColor("_BackColor", new Color(0.22f, 0.21f, 0.18f));
            m.SetColor("_EdgeGlow", Color.black);
            m.SetFloat("_LightInfluence", 1f);
            m.SetFloat("_Torn", 1f);
        }, ResourceDir);
        foreach (var (name, rough) in new[] { ("RisingPaper", 0.05f), ("SeatedCloth", 0.1f) })
            Mat(name, "Universal Render Pipeline/Lit", null, m =>
            {
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", rough);
                m.SetFloat("_Metallic", 0f);
            }, ResourceDir);
        Mat("RoomEmber", "SCP/VFX/Flake", noise, m =>
        {
            m.SetColor("_Color", new Color(4.5f, 1.5f, 0.3f));
            m.SetColor("_BackColor", new Color(3.2f, 0.8f, 0.12f));
            m.SetColor("_EdgeGlow", new Color(3f, 0.7f, 0.1f));
            m.SetFloat("_LightInfluence", 0f);
            m.SetFloat("_Torn", 0.6f);
        }, ResourceDir);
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
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.82f, 0.74f, 1f), new Color(0.6f, 0.57f, 0.52f, 0.9f));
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
        Lit(go.GetComponent<ParticleSystemRenderer>(), 0.0015f, Mat("Anomaly_CeilingDust", "SCP/VFX/Smoke", noise, m =>
        {
            m.SetColor("_Color", Color.white);
            m.SetColor("_EdgeColor", new Color(0.8f, 0.8f, 0.8f));
            m.SetFloat("_Density", 3f);
            m.SetFloat("_ErosionMix", 0f);
            m.SetFloat("_DepthGradient", 0f);
            m.SetFloat("_SoftDistance", 0.02f);
            m.SetFloat("_Limit", 1.2f);
            m.SetFloat("_LightInfluence", 0.45f); // the room is too dim to show grit by its own lamps alone
        }));

        // The veils that come down after the grit, and the cloud where something struck.
        var veil = Object.Instantiate(go, go.transform);
        veil.name = "Veils";
        veil.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        var veils = veil.GetComponent<ParticleSystem>();
        var vm = veils.main;
        vm.maxParticles = 90;
        vm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
        vm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.45f);
        vm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        vm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        vm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.8f, 0.72f, 1f), new Color(0.66f, 0.62f, 0.56f, 1f));
        vm.gravityModifier = 0.05f;
        var grow = veils.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f, 0f, 4f), new Keyframe(1f, 2.4f, 0.3f, 0f)));
        var fade = veils.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.08f), new GradientAlphaKey(0.5f, 0.45f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var slow = veils.limitVelocityOverLifetime;
        slow.enabled = true;
        slow.limit = 0.34f;
        slow.dampen = 0.07f;
        var stir = veils.noise;
        stir.strength = 0.14f;
        stir.frequency = 0.5f;
        Lit(veil.GetComponent<ParticleSystemRenderer>(), 0f, Mat("Anomaly_DustVeil", "SCP/VFX/Smoke", noise, m =>
        {
            m.SetColor("_Color", Color.white);
            m.SetColor("_EdgeColor", new Color(0.78f, 0.76f, 0.72f));
            m.SetColor("_ShadowColor", new Color(0.5f, 0.47f, 0.43f));
            m.SetFloat("_Density", 2f);
            m.SetFloat("_ErosionMix", 0.3f);
            m.SetFloat("_ErosionSoft", 0.5f);
            m.SetFloat("_FlowSpeed", 0.12f);
            m.SetFloat("_SoftDistance", 0.3f);
            m.SetFloat("_Limit", 0.9f);
            m.SetFloat("_LightInfluence", 0.62f);
        }));
        return ps;
    }

    /// <summary>What comes off the wall round a countermeasure station (StationClimate, which emits it by hand): soft, thin, lit by the room.</summary>
    internal static ParticleSystem Vapour(Transform root)
    {
        var (noise, flow, decay, crystal) = VfxTextureBuilder.Generate();
        flowTex = flow; decayTex = decay; crystalTex = crystal;
        var ps = Emitter("Vapour", root, 90);
        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f, 0f, 3f), new Keyframe(1f, 2.2f, 0.4f, 0f)));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.45f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var stir = ps.noise;
        stir.enabled = true;
        stir.strength = 0.09f;
        stir.frequency = 0.9f;
        Lit(ps.GetComponent<ParticleSystemRenderer>(), 0f, Mat("Anomaly_StationVapour", "SCP/VFX/Smoke", noise, m =>
        {
            m.SetColor("_Color", Color.white);
            m.SetColor("_EdgeColor", new Color(0.86f, 0.86f, 0.86f));
            m.SetColor("_ShadowColor", new Color(0.55f, 0.55f, 0.57f));
            m.SetFloat("_Density", 1.5f);
            m.SetFloat("_ErosionMix", 0.4f);
            m.SetFloat("_ErosionSoft", 0.55f);
            m.SetFloat("_FlowSpeed", 0.14f);
            m.SetFloat("_SoftDistance", 0.12f);
            m.SetFloat("_Limit", 0.9f);
            m.SetFloat("_LightInfluence", 0.7f);
        }));
        return ps;
    }

    /// <summary>Particles for the Smoke shader in the control room: lit by its lamps and the halls'.</summary>
    static void Lit(ParticleSystemRenderer r, float smallest, Material material)
    {
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.renderingLayerMask = OfficeKit.Both;
        r.minParticleSize = smallest;
        r.maxParticleSize = 2f;
        r.sharedMaterial = material;
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
        });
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
        if (mat.HasProperty("_FlowTex")) mat.SetTexture("_FlowTex", flowTex);
        if (mat.HasProperty("_DecayTex")) mat.SetTexture("_DecayTex", decayTex);
        if (mat.HasProperty("_CrystalTex")) mat.SetTexture("_CrystalTex", crystalTex);
        setup?.Invoke(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
