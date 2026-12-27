using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The monitor's glass as a mirror, for when there is something behind the operator. It is a true
/// reflection: a second camera stands where the operator's eye would be behind the glass and looks out
/// through it into the room, so what it shows is really there, where it is, and the room is dark enough
/// for it to be made out over the picture. When the picture drops out (Blackout) there is nothing else in
/// the glass. Drawn a dozen times a second and only while it is wanted; the CrtScreen shader lays it over
/// the terminal, with the operator's own head and shoulders in the way.
/// </summary>
[DefaultExecutionOrder(60)]
public class MonitorReflection : MonoBehaviour
{
    static readonly int MirrorId = Shader.PropertyToID("_Mirror");
    static readonly int PowerId = Shader.PropertyToID("_Power");
    static readonly int TextureId = Shader.PropertyToID("_MirrorTex");
    static readonly int ViewId = Shader.PropertyToID("_MirrorView");
    static readonly int HeadId = Shader.PropertyToID("_MirrorHead");

    const float FramesPerSecond = 15f;
    // The reflection is drawn larger than it would be, or what stands there would be a thumb's width.
    const float Larger = 1.75f;

    Renderer glass;
    Camera eye, mirror;
    RenderTexture picture;
    MaterialPropertyBlock block;
    float amount, power = 1f, blackUntil, nextFrame;
    bool dressed;

    /// <summary>How strongly the glass reflects now, 0 for not at all.</summary>
    public float Amount { get; set; }

    public void Configure(Renderer screen, Camera operatorEye)
    {
        glass = screen; eye = operatorEye;
    }

    /// <summary>The layer of whoever stands for the operator in the glass, or -1: then there is only their own dark head and shoulders in it (Ending).</summary>
    public int Stood { get; set; } = -1;

    /// <summary>The picture goes for a moment, and the glass is dark.</summary>
    public void Blackout(float seconds) => blackUntil = Mathf.Max(blackUntil, Time.time + seconds);

    void Build()
    {
        var size = GraphicsQuality.Picture(640, 480);
        picture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.DefaultHDR) { name = "MonitorReflection", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        mirror = new GameObject("MirrorCam").AddComponent<Camera>();
        mirror.transform.SetParent(transform, false);
        mirror.enabled = false;
        mirror.targetTexture = picture;
        mirror.clearFlags = CameraClearFlags.SolidColor;
        mirror.backgroundColor = Color.black;
        mirror.farClipPlane = 14f;
        mirror.depth = eye.depth - 2f;
        // Not the screens' own canvases. (The operator's own camera draws nothing while an ending plays.)
        mirror.cullingMask = (eye.cullingMask != 0 ? eye.cullingMask : ~0) & ~(1 << LayerMask.NameToLayer("UI"));
        var data = mirror.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
        block = new MaterialPropertyBlock();
    }

    void OnDestroy()
    {
        if (picture != null) picture.Release();
    }

    void LateUpdate()
    {
        if (glass == null || eye == null) return;
        float dt = Time.deltaTime, t = Time.time;
        amount = Mathf.MoveTowards(amount, Amount, dt * 0.9f);
        if (mirror != null) mirror.enabled = false;
        if (amount <= 0f && t >= blackUntil && power >= 1f)
        {
            if (dressed) Dress(0f, 1f, Vector4.zero);
            dressed = false;
            return;
        }
        if (mirror == null) Build();
        // It sinks, so that what stands in the glass comes up out of it slowly; coming back it stutters.
        power = t < blackUntil ? Mathf.MoveTowards(power, 0f, dt * 1.6f) : Mathf.MoveTowards(power, 1f, dt * 3.5f);
        float seen = power > 0.02f && power < 0.98f && Mathf.PerlinNoise(t * 31f, 2.2f) < 0.42f ? power * 0.4f : power;

        // The glass is upright and looks down the room; the eye's image is as far behind it as the eye is in front.
        var screen = glass.transform;
        Vector3 outward = -screen.forward, on = screen.position, from = eye.transform.position;
        float away = Vector3.Dot(from - on, outward);
        if (away > 0.05f && amount > 0f)
        {
            var image = from - outward * (2f * away);
            var foot = from - outward * away;
            if (t >= nextFrame)
            {
                nextFrame = t + 1f / FramesPerSecond;
                mirror.transform.SetPositionAndRotation(image, Quaternion.LookRotation(outward, Vector3.up));
                // A window the size of the glass, seen square on from wherever the eye is.
                var half = new Vector2(screen.lossyScale.x, screen.lossyScale.y) * 0.53f;
                var centre = Quaternion.Inverse(mirror.transform.rotation) * (on - image);
                float near = away + 0.012f, k = near / away;
                mirror.nearClipPlane = near;
                if (Stood >= 0) mirror.cullingMask |= 1 << Stood;
                mirror.projectionMatrix = Matrix4x4.Frustum((centre.x - half.x) * k, (centre.x + half.x) * k, (centre.y - half.y) * k, (centre.y + half.y) * k, near, mirror.farClipPlane);
                Shader.SetGlobalMatrix(ViewId, mirror.projectionMatrix * mirror.worldToCameraMatrix);
                mirror.enabled = true;
            }
            Dress(amount, seen, new Vector4(foot.x, foot.y, foot.z, Stood >= 0 ? -Larger : Larger));
        }
        else Dress(0f, seen, Vector4.zero);
        dressed = true;
    }

    void Dress(float reflects, float lit, Vector4 head)
    {
        block ??= new MaterialPropertyBlock();
        glass.GetPropertyBlock(block);
        block.SetFloat(MirrorId, reflects);
        block.SetFloat(PowerId, lit);
        block.SetVector(HeadId, head);
        if (picture != null) block.SetTexture(TextureId, picture);
        glass.SetPropertyBlock(block);
    }
}
