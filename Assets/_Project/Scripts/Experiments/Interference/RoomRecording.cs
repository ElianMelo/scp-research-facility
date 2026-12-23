using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// What the walls play back when the control room is a recording of itself (RoomAfflictions, the RecordedWalls shader):
/// the room is filmed from the operator's eyes a few times a second, and shown a little over half a second later on the
/// surfaces it was taken of. The tape sticks, then catches up. Each picture is kept with the view it was taken from.
/// </summary>
[DefaultExecutionOrder(60)]
public class RoomRecording : MonoBehaviour
{
    const int Kept = 5, Behind = 3;
    const float FramesPerSecond = 5.5f;
    static readonly int TexId = Shader.PropertyToID("_RecordTex"), ViewId = Shader.PropertyToID("_RecordView"), StateId = Shader.PropertyToID("_RecordState");

    Camera eye, film;
    readonly RenderTexture[] frames = new RenderTexture[Kept];
    readonly Matrix4x4[] views = new Matrix4x4[Kept];
    int taken;
    float nextFrame, stuckUntil, nextFault, fault;

    public bool On { get; set; }

    public void Configure(Camera sees) => eye = sees;

    void OnDestroy()
    {
        foreach (var f in frames) if (f != null) f.Release();
    }

    void Build()
    {
        for (int i = 0; i < Kept; i++)
            frames[i] = new RenderTexture(384, 216, 16, RenderTextureFormat.DefaultHDR) { name = "RoomRecording" + i, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        film = new GameObject("RecordingCam").AddComponent<Camera>();
        film.transform.SetParent(transform, false);
        film.enabled = false;
        film.clearFlags = CameraClearFlags.SolidColor;
        film.backgroundColor = Color.black;
        film.nearClipPlane = 1.08f;
        film.farClipPlane = 17f;
        film.depth = eye.depth - 4f;
        var data = film.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
    }

    void LateUpdate()
    {
        if (film != null) film.enabled = false;
        if (!On || eye == null) { taken = 0; return; }
        if (film == null) Build();
        float t = Time.time;
        if (t >= nextFault)
        {
            // It loses its place now and then: the picture stays, and rows of it slide.
            nextFault = t + Random.Range(1.8f, 5f);
            stuckUntil = t + Random.Range(0.3f, 1.1f);
            fault = Random.Range(0.4f, 1f);
        }
        fault = Mathf.MoveTowards(fault, 0f, Time.deltaTime * 1.1f);
        Shader.SetGlobalVector(StateId, new Vector4(fault, 0f, 0f, 0f));
        if (t < nextFrame) return;
        nextFrame = t + 1f / FramesPerSecond;

        int k = taken % Kept;
        var e = eye.transform;
        // From a step behind the eye, and clipped where the eye is: the full-screen quads before it are drawn by any
        // camera nearer to them than a metre (ScreenQuad), and the picture would be of itself.
        film.transform.SetPositionAndRotation(e.position - e.forward * 1.06f, e.rotation);
        film.cullingMask = (eye.cullingMask != 0 ? eye.cullingMask : ~0) & ~(1 << LayerMask.NameToLayer("UI"));
        film.fieldOfView = Mathf.Min(100f, eye.fieldOfView * 1.2f);
        film.aspect = 16f / 9f;
        film.targetTexture = frames[k];
        views[k] = film.projectionMatrix * film.worldToCameraMatrix;
        film.enabled = true;
        taken++;
        if (t < stuckUntil && taken > Behind + 1) return;
        int shown = Mathf.Max(0, taken - 1 - Behind) % Kept;
        if (taken == 1) shown = k;
        Shader.SetGlobalTexture(TexId, frames[shown]);
        Shader.SetGlobalMatrix(ViewId, views[shown]);
    }
}
