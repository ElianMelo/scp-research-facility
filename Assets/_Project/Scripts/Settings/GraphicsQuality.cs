using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public enum GraphicsPreset { Low, Medium, High, Ultra, Custom }
public enum Smoothing { Off, Fxaa, Smaa, Taa, Msaa }

/// <summary>
/// Carries out what the player has set about the picture (GameSettings): on the render pipeline's asset, on the
/// cameras that draw to the screen, on the window, and as one more volume over every other. The pictures inside the
/// game (the security camera, the screens, the mirrors) keep their own size and look whatever is set, so that the
/// experiment stays as easy to see. What is changed on an asset is put back when the game ends, or it would be
/// changed for good in the Editor.
/// </summary>
public static class GraphicsQuality
{
    /// <summary>What FrameCap stands for: pictures a second, 0 for as many as it can.</summary>
    public static readonly int[] Caps = { 0, 30, 60, 90, 120, 144, 165, 240 };
    public static readonly int[] AnisotropySteps = { 0, 2, 4, 8, 16 };
    static readonly FullScreenMode[] windows = { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed };
    static readonly int[] shadowMaps = { 512, 1024, 2048, 4096 };
    static readonly float[] shadowReach = { 18f, 30f, 50f, 60f };
    static readonly UpscalingFilterSelection[] filters = { UpscalingFilterSelection.Auto, UpscalingFilterSelection.Linear, UpscalingFilterSelection.FSR, UpscalingFilterSelection.STP };

    static UniversalRenderPipelineAsset pipeline;
    static ScriptableRendererFeature occlusion;
    static System.Action restore;
    static Volume look;
    static bool setting;

    static float scale = 1f;
    static UpscalingFilterSelection filter;

    // ---------------------------------------------------------------- presets

    /// <summary>What each preset sets, in its order: low, medium, high, ultra.</summary>
    static IEnumerable<(Pref pref, float[] values)> Presets => new (Pref, float[])[]
    {
        (GameSettings.RenderScale, new[] { 0.7f, 0.85f, 1f, 1.25f }),
        (GameSettings.Upscaler, new[] { 2f, 2f, 0f, 0f }),
        (GameSettings.AntiAliasing, new[] { (float)Smoothing.Fxaa, (float)Smoothing.Smaa, (float)Smoothing.Smaa, (float)Smoothing.Smaa }),
        (GameSettings.Textures, new[] { 1f, 2f, 2f, 2f }),
        (GameSettings.Anisotropy, new[] { 1f, 3f, 4f, 4f }),
        (GameSettings.Shadows, new[] { 0f, 1f, 2f, 3f }),
        (GameSettings.Occlusion, new[] { 0f, 1f, 1f, 1f }),
        (GameSettings.Reflections, new[] { 0f, 1f, 1f, 2f }),
    };

    /// <summary>Sets everything a preset stands for.</summary>
    public static void Choose(GraphicsPreset preset)
    {
        if (preset == GraphicsPreset.Custom) return;
        setting = true;
        foreach (var (pref, values) in Presets) pref.Value = values[(int)preset];
        setting = false;
        GameSettings.Preset.Index = (int)preset;
        Apply();
    }

    /// <summary>The preset that everything happens to stand at, or that it is the player's own mix.</summary>
    static GraphicsPreset Matching()
    {
        for (int i = 0; i < 4; i++)
            if (Presets.All(p => Mathf.Abs(p.pref.Value - p.values[i]) < 0.005f)) return (GraphicsPreset)i;
        return GraphicsPreset.Custom;
    }

    // ---------------------------------------------------------------- the window

    /// <summary>The sizes the display can take, largest first.</summary>
    public static List<Vector2Int> Sizes()
    {
        var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Where(s => s.y >= 600).Distinct().OrderByDescending(s => s.x * s.y).ToList();
        var now = Size;
        if (!sizes.Contains(now)) sizes.Insert(0, now);
        return sizes;
    }

    /// <summary>The size that is set.</summary>
    public static Vector2Int Size => GameSettings.ScreenWide.Index > 0 ? new Vector2Int(GameSettings.ScreenWide.Index, GameSettings.ScreenHigh.Index) : new Vector2Int(Screen.width, Screen.height);

    public static void SetWindow(Vector2Int size, int mode)
    {
        GameSettings.ScreenWide.Index = size.x;
        GameSettings.ScreenHigh.Index = size.y;
        GameSettings.WindowMode.Index = mode;
        Screen.SetResolution(size.x, size.y, windows[mode]);
    }

    // ---------------------------------------------------------------- carrying it out

    internal static void Begin()
    {
        GameSettings.WindowMode.UsuallyIs(Mathf.Max(0, System.Array.IndexOf(windows, Screen.fullScreenMode)));
        // Unity itself remembers the window, so it is only put right if it has been lost.
        if (GameSettings.WindowMode.Touched && GameSettings.ScreenWide.Index > 0 && !Application.isEditor
            && (Screen.fullScreenMode != windows[GameSettings.WindowMode.Index] || Screen.width != GameSettings.ScreenWide.Index)) SetWindow(Size, GameSettings.WindowMode.Index);

        pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        occlusion = null;
        if (pipeline != null)
            foreach (var data in pipeline.rendererDataList)
                if (data != null) occlusion ??= data.rendererFeatures.FirstOrDefault(f => f is ScreenSpaceAmbientOcclusion);
        Remember();
        RenderPipelineManager.beginCameraRendering -= OnCamera;
        RenderPipelineManager.beginCameraRendering += OnCamera;
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
        Application.quitting -= Restore;
        Application.quitting += Restore;
        Apply();
    }

    /// <summary>How the project has it, to go back to.</summary>
    static void Remember()
    {
        var p = pipeline;
        var o = occlusion;
        bool shaded = o != null && o.isActive;
        int mips = QualitySettings.globalTextureMipmapLimit, vsync = QualitySettings.vSyncCount;
        var anisotropy = QualitySettings.anisotropicFiltering;
        (float, UpscalingFilterSelection, bool, float, int, int, int, float) had = p == null ? default
            : (p.renderScale, p.upscalingFilter, p.fsrOverrideSharpness, p.fsrSharpness, p.msaaSampleCount, p.mainLightShadowmapResolution, p.additionalLightsShadowmapResolution, p.shadowDistance);
        restore = () =>
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            QualitySettings.globalTextureMipmapLimit = mips;
            QualitySettings.vSyncCount = vsync;
            QualitySettings.anisotropicFiltering = anisotropy;
            if (o != null) o.SetActive(shaded);
            if (p == null) return;
            (p.renderScale, p.upscalingFilter, p.fsrOverrideSharpness, p.fsrSharpness, p.msaaSampleCount, p.mainLightShadowmapResolution, p.additionalLightsShadowmapResolution, p.shadowDistance) = had;
        };
    }

    static void Restore()
    {
        restore?.Invoke();
        restore = null;
    }

    static void OnScene(Scene scene, LoadSceneMode mode) => Apply();

    /// <summary>Only what is drawn to the screen itself is drawn smaller and scaled up.</summary>
    static void OnCamera(ScriptableRenderContext context, Camera camera)
    {
        if (pipeline == null) return;
        bool screen = camera.cameraType == CameraType.Game && camera.targetTexture == null;
        pipeline.renderScale = screen ? scale : 1f;
        pipeline.upscalingFilter = screen ? filter : UpscalingFilterSelection.Linear;
    }

    /// <summary>A size for a mirror's or a second view's picture, as fine as reflections are set.</summary>
    public static Vector2Int Picture(int wide, int high)
    {
        float k = GameSettings.Reflections.Index switch { 0 => 0.5f, 2 => 1.75f, _ => 1f };
        return new Vector2Int(Mathf.RoundToInt(wide * k), Mathf.RoundToInt(high * k));
    }

    internal static void Apply()
    {
        if (setting || !Application.isPlaying) return;
        var preset = Matching();
        if (GameSettings.Preset.Index != (int)preset) GameSettings.Preset.Index = (int)preset;

        QualitySettings.vSyncCount = GameSettings.VSync.On ? 1 : 0;
        int cap = Caps[GameSettings.FrameCap.Index];
        Application.targetFrameRate = cap > 0 ? cap : -1;
        QualitySettings.globalTextureMipmapLimit = 2 - GameSettings.Textures.Index;
        int sharp = AnisotropySteps[GameSettings.Anisotropy.Index];
        QualitySettings.anisotropicFiltering = sharp == 0 ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
        if (sharp > 0) Texture.SetGlobalAnisotropicFilteringLimits(sharp, sharp);

        scale = GameSettings.RenderScale.Value;
        filter = filters[GameSettings.Upscaler.Index];
        var smooth = (Smoothing)GameSettings.AntiAliasing.Index;
        if (pipeline != null)
        {
            pipeline.fsrOverrideSharpness = true;
            pipeline.fsrSharpness = GameSettings.Sharpness.Value;
            pipeline.msaaSampleCount = smooth == Smoothing.Msaa ? 4 : 1;
            int map = shadowMaps[GameSettings.Shadows.Index];
            pipeline.mainLightShadowmapResolution = map;
            pipeline.additionalLightsShadowmapResolution = map;
            pipeline.shadowDistance = shadowReach[GameSettings.Shadows.Index];
        }
        if (occlusion != null) occlusion.SetActive(GameSettings.Occlusion.On);

        foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (camera.targetTexture != null || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) || !data.renderPostProcessing) continue;
            data.antialiasing = smooth switch
            {
                Smoothing.Fxaa => AntialiasingMode.FastApproximateAntialiasing,
                Smoothing.Smaa => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                Smoothing.Taa => AntialiasingMode.TemporalAntiAliasing,
                _ => AntialiasingMode.None,
            };
            data.antialiasingQuality = AntialiasingQuality.High;
            data.taaSettings.contrastAdaptiveSharpening = GameSettings.Sharpness.Value * 0.7f;
        }
        Grade();
    }

    /// <summary>What the player has turned off in the look of the picture, and how bright it is: one more volume over all the others.</summary>
    static void Grade()
    {
        if (look == null)
        {
            look = new GameObject("PlayerLook").AddComponent<Volume>();
            Object.DontDestroyOnLoad(look.gameObject);
            look.isGlobal = true;
            look.priority = 1000f;
            // Kept as an asset, so that a build has every effect in it.
            var made = Resources.Load<VolumeProfile>("PlayerLook");
            look.profile = made != null ? Object.Instantiate(made) : ScriptableObject.CreateInstance<VolumeProfile>();
        }
        T Part<T>() where T : VolumeComponent => look.profile.TryGet<T>(out var found) ? found : look.profile.Add<T>(false);
        void None(ClampedFloatParameter amount, bool allowed) { amount.overrideState = !allowed; amount.value = 0f; }
        None(Part<FilmGrain>().intensity, GameSettings.Grain.On);
        None(Part<Vignette>().intensity, GameSettings.Vignette.On);
        None(Part<ChromaticAberration>().intensity, GameSettings.Fringe.On);
        var bloom = Part<Bloom>().intensity;
        bloom.overrideState = !GameSettings.Bloom.On;
        bloom.value = 0f;
        var blur = Part<MotionBlur>();
        blur.intensity.overrideState = true;
        blur.intensity.value = GameSettings.MotionBlur.On ? 0.35f : 0f;
        blur.quality.overrideState = true;
        blur.quality.value = MotionBlurQuality.Medium;
        var gamma = Part<LiftGammaGain>().gamma;
        gamma.overrideState = Mathf.Abs(GameSettings.Brightness.Value) > 0.005f;
        gamma.value = new Vector4(1f, 1f, 1f, GameSettings.Brightness.Value * 0.3f);
    }
}
