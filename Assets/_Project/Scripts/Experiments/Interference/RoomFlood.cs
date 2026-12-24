using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The black water of RoomAfflictions (the Flood shader): how high it stands, the rings on it, and what it mirrors.
/// The mirror is true: a second camera stands as far under the water's level as the operator's eye is over it, looks up
/// through it and is clipped at it, so that the shader can look any point of the surface up in its picture. It also sees
/// whoever stands in the room without being there (UnseenGuest), whose steps go through the water with a sound.
/// </summary>
[DefaultExecutionOrder(60)]
public class RoomFlood : MonoBehaviour
{
    const int Rings = 10;
    const float FramesPerSecond = 15f;
    static readonly int LevelId = Shader.PropertyToID("_FloodLevel"), RingsId = Shader.PropertyToID("_FloodRings"), TexId = Shader.PropertyToID("_FloodTex"),
        ViewId = Shader.PropertyToID("_FloodView"), StateId = Shader.PropertyToID("_FloodState");

    Camera eye, under;
    Office office;
    UnseenGuest guest;
    RenderTexture picture;
    readonly Vector4[] rings = new Vector4[Rings];
    int nextRing, steps;
    float depth, nextFrame, nextDrop, nextStep;
    Vector3 from, to;
    bool filmed;

    /// <summary>How far it has come, 0 to 1, and how much of the room's light there is to be seen in it.</summary>
    public float Amount { get; set; }
    public float Dim { get; set; } = 1f;
    public float Level { get; private set; } = -1f;

    public void Configure(Office layout, Camera sees, UnseenGuest who, float metres)
    {
        office = layout; eye = sees; guest = who; depth = metres;
        for (int i = 0; i < Rings; i++) rings[i] = new Vector4(0f, 0f, -100f, 0f);
        Shader.SetGlobalVectorArray(RingsId, rings);
        Shader.SetGlobalFloat(LevelId, -1f);
        if (guest != null) guest.Moved += Wade;
    }

    void OnDestroy()
    {
        if (guest != null) guest.Moved -= Wade;
        if (picture != null) picture.Release();
        Shader.SetGlobalFloat(LevelId, -1f);
    }

    void Build()
    {
        var size = GraphicsQuality.Picture(640, 360);
        picture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.DefaultHDR) { name = "FloodMirror", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        under = new GameObject("FloodCam").AddComponent<Camera>();
        under.transform.SetParent(transform, false);
        under.enabled = false;
        under.targetTexture = picture;
        under.clearFlags = CameraClearFlags.SolidColor;
        under.backgroundColor = Color.black;
        under.farClipPlane = 16f;
        under.nearClipPlane = 0.05f;
        under.depth = eye.depth - 3f;
        var data = under.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
        Shader.SetGlobalTexture(TexId, picture);
    }

    /// <summary>Something goes into the water there.</summary>
    public void Ring(Vector3 at, float strength)
    {
        rings[nextRing] = new Vector4(at.x, at.z, Time.time, strength);
        nextRing = (nextRing + 1) % Rings;
        Shader.SetGlobalVectorArray(RingsId, rings);
    }

    /// <summary>It has moved, out of sight: its steps are heard going there, and are still to be seen on the water.</summary>
    void Wade(Vector3 a, Vector3 b)
    {
        if (Level < 0.04f) return;
        from = a; to = b;
        steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / 0.55f), 2, 6);
        nextStep = Time.time + 0.1f;
    }

    void LateUpdate()
    {
        if (eye == null) return;
        if (under != null) under.enabled = false;
        float t = Time.time;
        if (Amount <= 0.002f)
        {
            if (Level > -1f) { Level = -1f; Shader.SetGlobalFloat(LevelId, Level); if (guest != null) guest.Water = 0f; }
            filmed = false;
            return;
        }
        Level = Mathf.Lerp(0f, depth, Mathf.Pow(Amount, 1.2f)) + 0.004f * Mathf.Sin(t * 0.7f);
        Shader.SetGlobalFloat(LevelId, Level);
        if (guest != null) guest.Water = Level;

        if (steps > 0 && t >= nextStep)
        {
            float k = 1f - (steps - 1) / 6f;
            var at = Vector3.Lerp(from, to, steps == 1 ? 1f : k) + new Vector3(Random.Range(-0.08f, 0.08f), 0f, Random.Range(-0.08f, 0.08f));
            Ring(at, 1f);
            OfficeAmbience.At(at + Vector3.up * Level, OfficeAudio.Step(2, Random.Range(0, 4)), 0.3f, Random.Range(0.62f, 0.75f), 9f);
            steps--;
            nextStep = t + Random.Range(0.55f, 0.75f);
        }
        if (t >= nextDrop)
        {
            nextDrop = t + Random.Range(0.35f, 1.9f);
            var at = eye.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.7f, 2.6f);
            if (office == null || office.Inside(new Vector2(at.x, at.z)))
            {
                Ring(at, Random.Range(0.25f, 0.55f));
                if (Random.value < 0.35f) OfficeAmbience.At(new Vector3(at.x, Level, at.z), OfficeAudio.Drip(Random.Range(0, 9)), 0.22f, Random.Range(0.7f, 0.95f), 8f);
            }
        }

        // The full-screen quads that hang before the operator's eyes must not find this camera as near to them (ScreenQuad).
        var e = eye.transform;
        float over = e.position.y - Level;
        if (t < nextFrame || over < 0.52f) return;
        nextFrame = t + 1f / FramesPerSecond;
        if (under == null) Build();
        int mask = eye.cullingMask != 0 ? eye.cullingMask : ~0;
        if (guest != null && guest.Layer >= 0) mask |= 1 << guest.Layer;
        under.cullingMask = mask & ~(1 << LayerMask.NameToLayer("UI"));
        Vector3 f = e.forward, at2 = e.position;
        f.y = -f.y; at2.y = Level - over;
        under.transform.SetPositionAndRotation(at2, Quaternion.LookRotation(f, Mathf.Abs(f.y) > 0.98f ? e.forward : Vector3.up));
        under.fieldOfView = Mathf.Min(110f, eye.fieldOfView + 14f);
        under.aspect = eye.aspect;
        under.ResetProjectionMatrix();
        var m = under.worldToCameraMatrix;
        Vector3 on = m.MultiplyPoint(new Vector3(0f, Level + 0.01f, 0f)), up = m.MultiplyVector(Vector3.up).normalized;
        under.projectionMatrix = under.CalculateObliqueMatrix(new Vector4(up.x, up.y, up.z, -Vector3.Dot(on, up)));
        Shader.SetGlobalMatrix(ViewId, under.projectionMatrix * m);
        under.enabled = true;
        filmed = true;
        Shader.SetGlobalVector(StateId, new Vector4(Dim, filmed ? 1f : 0f, 0f, 0f));
    }
}
