using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// "Lost Sight": each time the chamber's lights trip, the last thing seen by them stays on the operator's
/// eyes, as it does after a flash: the statue, burnt pale into whatever they look at next, in the wrong
/// place and nearer every time. The shapes are pictures of a copy of it in three of its poses, taken once
/// on a stage of its own far under the facility against pure white; the ScreenHaze shader puts them in the
/// view, fixed to the eye, and lets them go through the colours of a fading afterimage.
/// </summary>
public class AfterImages : MonoBehaviour
{
    const int Count = 3;
    const uint LampLayer = 1u << 7;
    static readonly Vector3 Stage = new Vector3(-160f, -900f, 0f);
    static readonly int BurnsId = Shader.PropertyToID("_Burns");
    static readonly int AgesId = Shader.PropertyToID("_BurnAges");
    static readonly int CountId = Shader.PropertyToID("_BurnCount");
    static readonly int[] TextureIds = { Shader.PropertyToID("_Burn0"), Shader.PropertyToID("_Burn1"), Shader.PropertyToID("_Burn2") };

    readonly RenderTexture[] shapes = new RenderTexture[Count];
    readonly Vector4[] burns = new Vector4[Count], ages = new Vector4[Count];
    readonly float[] seconds = new float[Count], strength = new float[Count];
    StaringFigure figure;
    Camera cam;
    GameObject stage;
    int taking = -1, held, next;
    Material eyes;

    /// <summary>Something is still on them.</summary>
    public bool Any { get; private set; }

    /// <summary>Takes the pictures, over the next few frames.</summary>
    public void Prepare(Transform subject, Material sight)
    {
        eyes = sight;
        if (subject == null || taking >= 0 || shapes[0] != null) return;
        int layer = -1;
        for (int i = 31; i >= 8 && layer < 0; i--)
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) layer = i;
        if (layer < 0) return;
        stage = new GameObject("AfterImageStage");
        stage.transform.position = Stage;
        figure = StaringFigure.Copy(subject, stage.transform, layer, LampLayer);
        figure.Visible = false;
        cam = new GameObject("AfterImageCam").AddComponent<Camera>();
        cam.transform.SetParent(stage.transform, false);
        cam.enabled = false;
        cam.orthographic = true;
        cam.orthographicSize = figure.Height * 0.54f;
        cam.aspect = 0.5f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 8f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.white;
        cam.cullingMask = 1 << layer;
        cam.depth = -20f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        cam.transform.localPosition = new Vector3(0f, figure.Height * 0.5f, 4f);
        cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        // A weak light from one side, so that it is a body and not a hole.
        var lamp = new GameObject("Lamp").AddComponent<Light>();
        lamp.transform.SetParent(stage.transform, false);
        lamp.transform.localPosition = new Vector3(2.2f, figure.Height * 1.5f, 1.4f);
        lamp.type = LightType.Point;
        lamp.range = 8f;
        lamp.intensity = 22f;
        lamp.shadows = LightShadows.None;
        lamp.renderingLayerMask = (int)LampLayer;
        lamp.GetUniversalAdditionalLightData().renderingLayers = LampLayer;
        for (int i = 0; i < Count; i++)
            shapes[i] = new RenderTexture(256, 512, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "AfterImage" + i, useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear,
            };
        taking = 0;
    }

    void OnDestroy()
    {
        if (stage != null) Destroy(stage);
        foreach (var s in shapes) if (s != null) s.Release();
        if (eyes != null) eyes.SetFloat(CountId, 0f);
    }

    /// <summary>It is burnt in: where on the screen (0 to 1), how tall (of the screen's height), how strongly and for how long.</summary>
    public void Burn(Vector2 middle, float height, float strong, float lasts)
    {
        if (shapes[0] == null || taking >= 0) return;
        burns[next] = new Vector4(middle.x, middle.y, height, 0.001f);
        ages[next] = Vector4.zero;
        seconds[next] = lasts;
        strength[next] = strong;
        next = (next + 1) % Count;
    }

    /// <summary>The eyes are given something else to look at: whatever is on them goes quickly.</summary>
    public void Wash()
    {
        for (int i = 0; i < Count; i++) seconds[i] = Mathf.Min(seconds[i], 1.2f);
    }

    void LateUpdate()
    {
        if (taking >= 0) Take();
        float dt = Time.deltaTime;
        Any = false;
        for (int i = 0; i < Count; i++)
        {
            if (burns[i].w <= 0f) continue;
            ages[i].x += dt / Mathf.Max(0.1f, seconds[i]);
            if (ages[i].x >= 1f) { burns[i].w = 0f; continue; }
            // There at once, and it lingers.
            burns[i].w = Mathf.Max(0.001f, strength[i] * Mathf.Min(1f, ages[i].x * seconds[i] / 0.06f) * (1f - Mathf.Pow(ages[i].x, 2.2f)));
            // The eye drifts, and takes it along; it sinks.
            burns[i].x += Mathf.Sin(Time.time * 0.6f + i * 2f) * 0.004f * dt;
            burns[i].y -= 0.006f * dt;
            Any = true;
        }
        if (eyes == null || taking >= 0) return;
        eyes.SetFloat(CountId, Any ? Count : 0f);
        if (!Any) return;
        eyes.SetVectorArray(BurnsId, burns);
        eyes.SetVectorArray(AgesId, ages);
    }

    void Take()
    {
        // Each pose is held for a couple of frames, until its clip has moved it, and then taken.
        if (figure.Visible)
        {
            figure.Stare(cam.transform.position, 1f);
            if (++held < 3) return;
            cam.targetTexture = shapes[taking];
            cam.Render();
            cam.targetTexture = null;
            shapes[taking].GenerateMips();
            taking++;
            figure.Visible = false;
        }
        if (taking >= Count)
        {
            taking = -1;
            Destroy(stage);
            for (int i = 0; i < Count; i++) eyes.SetTexture(TextureIds[i], shapes[i]);
            return;
        }
        held = 0;
        figure.Visible = true;
        figure.Place(stage.transform.position);
    }
}
