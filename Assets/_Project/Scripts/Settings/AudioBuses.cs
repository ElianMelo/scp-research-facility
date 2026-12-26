using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>The four kinds of sound that can be set apart from each other.</summary>
public enum AudioBus { Ambience, Effects, Voices, Interface }

/// <summary>
/// The game's mixer (Resources/GameMixer, made by AudioMixerBuilder): a group for each kind of sound under one master,
/// each with its volume in the settings. Whoever makes a sound source says which it is with Route; a source that
/// nobody has said anything about is an effect.
/// </summary>
public static class AudioBuses
{
    const string Path = "GameMixer";
    static AudioMixer mixer;
    static AudioMixerGroup[] groups;
    static Keeper keeper;

    /// <summary>What the listener itself has to be turned to: the player's volume, but only where there is no mixer to do it.</summary>
    public static float Without => Mixer != null ? 1f : GameSettings.Volume;

    static AudioMixer Mixer
    {
        get
        {
            if (mixer == null && (mixer = Resources.Load<AudioMixer>(Path)) != null)
            {
                groups = new AudioMixerGroup[4];
                for (int i = 0; i < groups.Length; i++)
                {
                    var found = mixer.FindMatchingGroups("Master/" + (AudioBus)i);
                    groups[i] = found.Length > 0 ? found[0] : null;
                }
            }
            return mixer;
        }
    }

    /// <summary>Sends a source's sound where it belongs, and gives the source back.</summary>
    public static AudioSource Route(AudioSource source, AudioBus bus)
    {
        if (source != null && Mixer != null) source.outputAudioMixerGroup = groups[(int)bus];
        return source;
    }

    /// <summary>
    /// For a source that has to be heard while the world is hushed (GameSettings.Hush). Hush turns down the listener, and what goes through
    /// a mixer can't get round the listener, whatever its ignoreListenerVolume says: such a source stays out of the mixer, and
    /// whoever plays it multiplies its volume by Level.
    /// </summary>
    public static AudioSource Apart(AudioSource source)
    {
        if (source == null) return null;
        source.outputAudioMixerGroup = null;
        source.ignoreListenerVolume = true;
        return source;
    }

    /// <summary>What the player has set for one kind of sound, the master included, as a volume from 0 to 1.</summary>
    public static float Level(AudioBus bus)
    {
        var own = bus switch { AudioBus.Ambience => GameSettings.Ambience, AudioBus.Voices => GameSettings.Voices, AudioBus.Interface => GameSettings.Interface, _ => GameSettings.Effects };
        return Mathf.Pow(10f, (Decibels(GameSettings.Volume) + Decibels(own.Value)) / 20f);
    }

    internal static void Begin()
    {
        if (keeper == null)
        {
            keeper = new GameObject("AudioBuses").AddComponent<Keeper>();
            Object.DontDestroyOnLoad(keeper.gameObject);
        }
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
    }

    static void OnScene(Scene scene, LoadSceneMode mode)
    {
        foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (source.outputAudioMixerGroup == null) Route(source, AudioBus.Effects);
        Apply();
    }

    /// <summary>Turns everything to what the player has set.</summary>
    internal static void Apply()
    {
        if (!Application.isPlaying) return;
        if (Mixer != null)
        {
            mixer.SetFloat("Master", Decibels(GameSettings.Volume));
            mixer.SetFloat("Ambience", Decibels(GameSettings.Ambience.Value));
            mixer.SetFloat("Effects", Decibels(GameSettings.Effects.Value));
            mixer.SetFloat("Voices", Decibels(GameSettings.Voices.Value));
            mixer.SetFloat("Interface", Decibels(GameSettings.Interface.Value));
        }
        else GameSettings.Hush = 1f;
        var ears = Object.FindFirstObjectByType<AudioListener>();
        if (ears == null) return;
        var both = ears.GetComponent<BothEars>();
        if (both == null && GameSettings.Mono.On) both = ears.gameObject.AddComponent<BothEars>();
        if (both != null) both.enabled = GameSettings.Mono.On;
    }

    /// <summary>A slider's place to what the ear takes for as loud.</summary>
    static float Decibels(float amount) => amount < 0.001f ? -80f : 20f * Mathf.Log10(amount * amount * 0.6f + amount * 0.4f);

    /// <summary>A mixer takes no volume before the first frame.</summary>
    class Keeper : MonoBehaviour
    {
        void Start() => Apply();
    }
}
