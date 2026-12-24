using System;
using UnityEngine;

/// <summary>
/// What the player has set to their liking (SettingsScreen, from the main menu and the pause screen). Each is a Pref:
/// the ones about the picture are carried out by GraphicsQuality, the ones about sound by AudioBuses, the keys are
/// in GameKeys and the language in Loc. Kept apart from the research progress, so wiping that leaves it alone.
/// </summary>
public static class GameSettings
{
    /// <summary>Something has been set.</summary>
    public static event Action Changed;

    // ---------------------------------------------------------------- the game

    static readonly Pref tutorial = Pref.Switch("tutorial", true);
    /// <summary>What is said in the endings is written under them.</summary>
    public static readonly Pref Captions = Pref.Switch("captions", true);
    /// <summary>How much an interference makes the view tremble, 0 to 1. Nothing the player has to know is told by it alone.</summary>
    public static readonly Pref Shake = Pref.Amount("shake", 1f, 0f, 1f);
    /// <summary>Lamps don't stutter fast and screens don't tear: for eyes that can't bear it.</summary>
    public static readonly Pref CalmLights = Pref.Switch("calmlights", false);
    /// <summary>The dot in the middle of the view.</summary>
    public static readonly Pref Crosshair = Pref.Switch("crosshair", true);
    /// <summary>In the main menu the camera cuts from place to place instead of travelling.</summary>
    public static readonly Pref MenuCuts = Pref.Switch("menucuts", false);
    /// <summary>The language, by its place in Loc.Languages.</summary>
    public static readonly Pref Language = Pref.Choice("language", 0, Loc.Count, Loc.Tell);

    // ---------------------------------------------------------------- looking and moving

    /// <summary>The slowest and the fastest the mouse can be set to turn the view, beside the usual.</summary>
    public const float SlowestLook = 0.2f, FastestLook = 1.8f;
    static readonly Pref look = Pref.Amount("look", 1f, SlowestLook, FastestLook);
    /// <summary>Pushing the mouse away looks down.</summary>
    public static readonly Pref InvertLook = Pref.Switch("invert", false);
    /// <summary>The key to duck, and the one for the flashlight, go over at a press instead of being held.</summary>
    public static readonly Pref DuckToggles = Pref.Switch("duck", false), LightToggles = Pref.Switch("light", false);

    // ---------------------------------------------------------------- sound

    static readonly Pref volume = Pref.Amount("volume", 1f, 0f, 1f, AudioBuses.Apply);
    public static readonly Pref Ambience = Pref.Amount("ambience", 1f, 0f, 1f, AudioBuses.Apply), Effects = Pref.Amount("effects", 1f, 0f, 1f, AudioBuses.Apply),
        Voices = Pref.Amount("voices", 1f, 0f, 1f, AudioBuses.Apply), Interface = Pref.Amount("interface", 1f, 0f, 1f, AudioBuses.Apply);
    /// <summary>One ear hears what the other does.</summary>
    public static readonly Pref Mono = Pref.Switch("mono", false, AudioBuses.Apply);
    /// <summary>Nothing is heard while another window is in front.</summary>
    public static readonly Pref MuteAway = Pref.Switch("muteaway", true, () => Apply());

    // ---------------------------------------------------------------- the picture

    /// <summary>GraphicsQuality.Modes, Sizes and Caps say what these stand for.</summary>
    public static readonly Pref WindowMode = Pref.Choice("window", 0, 3), VSync = Pref.Switch("vsync", true, GraphicsQuality.Apply), FrameCap = Pref.Choice("cap", 0, GraphicsQuality.Caps.Length, GraphicsQuality.Apply);
    public static readonly Pref ScreenWide = Pref.Choice("wide", 0, 20000), ScreenHigh = Pref.Choice("high", 0, 20000);
    public static readonly Pref Brightness = Pref.Amount("brightness", 0f, -1f, 1f, GraphicsQuality.Apply);
    /// <summary>Degrees added to the height of the operator's view.</summary>
    public static readonly Pref WiderView = Pref.Amount("fov", 0f, -6f, 18f);

    public static readonly Pref Preset = Pref.Choice("preset", (int)GraphicsPreset.High, 5);
    public static readonly Pref RenderScale = Pref.Amount("scale", 1f, 0.5f, 1.5f, GraphicsQuality.Apply), Upscaler = Pref.Choice("upscaler", 0, 4, GraphicsQuality.Apply), Sharpness = Pref.Amount("sharpness", 0.5f, 0f, 1f, GraphicsQuality.Apply);
    public static readonly Pref AntiAliasing = Pref.Choice("aa", (int)Smoothing.Smaa, 5, GraphicsQuality.Apply), Textures = Pref.Choice("textures", 2, 3, GraphicsQuality.Apply), Anisotropy = Pref.Choice("aniso", 4, 5, GraphicsQuality.Apply);
    public static readonly Pref Shadows = Pref.Choice("shadows", 2, 4, GraphicsQuality.Apply), Occlusion = Pref.Switch("ao", true, GraphicsQuality.Apply), Reflections = Pref.Choice("reflections", 1, 3, GraphicsQuality.Apply);
    public static readonly Pref Bloom = Pref.Switch("bloom", true, GraphicsQuality.Apply), Grain = Pref.Switch("grain", true, GraphicsQuality.Apply), Vignette = Pref.Switch("vignette", true, GraphicsQuality.Apply),
        Fringe = Pref.Switch("fringe", true, GraphicsQuality.Apply), MotionBlur = Pref.Switch("motionblur", false, GraphicsQuality.Apply);

    // ---------------------------------------------------------------- what the rest of the game asks

    static float hush = 1f;

    /// <summary>The tutorial messages: the [H] prompt with what it opens (TutorialHud), and how a control is worked beside its name.</summary>
    public static bool Tutorial { get => tutorial.On; set => tutorial.On = value; }
    public static Pref TutorialPref => tutorial;

    /// <summary>How fast the mouse turns the view; 1 is as it was made.</summary>
    public static float LookSpeed { get => look.Value; set => look.Value = value; }
    public static Pref LookPref => look;

    /// <summary>How loud everything is, 0 to 1.</summary>
    public static float Volume { get => volume.Value; set => volume.Value = value; }
    public static Pref VolumePref => volume;

    /// <summary>How much of the world a scene lets be heard (Ending), 0 to 1, on top of the player's own volume. Set this and never AudioListener.volume.</summary>
    public static float Hush { set { hush = value; Apply(); } }

    static void Apply() => AudioListener.volume = hush * AudioBuses.Without * (MuteAway.On && !Application.isFocused && !Application.isEditor ? 0f : 1f);

    /// <summary>Called by a Pref that has been set.</summary>
    internal static void Tell() => Changed?.Invoke();

    public static void Save() => PlayerPrefs.Save();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Changed = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        Loc.Begin(Language);
        foreach (var p in Pref.All) p.Load();
        Loc.Tell();
        hush = 1f;
        Application.focusChanged -= Away;
        Application.focusChanged += Away;
        Apply();
        GameKeys.Load();
        GraphicsQuality.Begin();
        AudioBuses.Begin();
    }

    static void Away(bool focused)
    {
        Apply();
        if (!focused) Save();
    }
}
