using UnityEngine;

/// <summary>
/// What the player has set to their liking (the pause screen, SettingRows): whether the tutorial messages are
/// shown, how fast the mouse turns the view, how loud it all is. Kept apart from the research progress, so wiping
/// that leaves it alone.
/// </summary>
public static class GameSettings
{
    const string TutorialKey = "settings.tutorial", LookKey = "settings.look", VolumeKey = "settings.volume";

    /// <summary>The slowest and the fastest the mouse can be set to turn the view, beside the usual.</summary>
    public const float SlowestLook = 0.2f, FastestLook = 1.8f;

    static bool tutorial = true;
    static float look = 1f, volume = 1f, hush = 1f;

    /// <summary>The tutorial messages: the [H] prompt with what it opens (TutorialHud), and how a control is worked beside its name.</summary>
    public static bool Tutorial
    {
        get => tutorial;
        set { tutorial = value; PlayerPrefs.SetInt(TutorialKey, value ? 1 : 0); }
    }

    /// <summary>How fast the mouse turns the view; 1 is as it was made.</summary>
    public static float LookSpeed
    {
        get => look;
        set { look = Mathf.Clamp(value, SlowestLook, FastestLook); PlayerPrefs.SetFloat(LookKey, look); }
    }

    /// <summary>How loud everything is, 0 to 1.</summary>
    public static float Volume
    {
        get => volume;
        set { volume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, volume); Apply(); }
    }

    /// <summary>How much of the world a scene lets be heard (Ending), 0 to 1, on top of the player's own volume. Set this and never AudioListener.volume.</summary>
    public static float Hush
    {
        set { hush = value; Apply(); }
    }

    static void Apply() => AudioListener.volume = hush * volume;

    public static void Save() => PlayerPrefs.Save();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        tutorial = PlayerPrefs.GetInt(TutorialKey, 1) != 0;
        look = Mathf.Clamp(PlayerPrefs.GetFloat(LookKey, 1f), SlowestLook, FastestLook);
        volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        hush = 1f;
        Apply();
    }
}
