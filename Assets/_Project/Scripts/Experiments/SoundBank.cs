using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's recorded sounds, by name: every clip called Key_0, Key_1... in a Resources/Sounds
/// folder is a variant of Key. A clip in a Resources/SoundsLicensed folder takes the place of those
/// (Assets/_Licensed, which is not in the repo: see Tools/AssetStore). Whoever plays a sound that has
/// no recording falls back to the synthesized one (AnomalyAudio, OfficeAudio).
/// </summary>
public static class SoundBank
{
    static Dictionary<string, AudioClip[]> bank;
    static readonly Dictionary<string, int> last = new Dictionary<string, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget()
    {
        bank = null;
        last.Clear();
    }

    /// <summary>Variant n of a sound (it wraps round), or null when nothing is recorded under that name.</summary>
    public static AudioClip Take(string key, int n = 0)
    {
        if (bank == null) Load();
        if (!bank.TryGetValue(key, out var clips)) return null;
        var clip = clips[(n % clips.Length + clips.Length) % clips.Length];
        return clip != null ? clip : null;
    }

    /// <summary>A variant at random, never the same one twice running, or null.</summary>
    public static AudioClip Any(string key)
    {
        if (bank == null) Load();
        if (!bank.TryGetValue(key, out var clips)) return null;
        int n = Random.Range(0, clips.Length);
        if (clips.Length > 1 && last.TryGetValue(key, out int before) && n == before) n = (n + 1) % clips.Length;
        last[key] = n;
        return Take(key, n);
    }

    static void Load()
    {
        bank = new Dictionary<string, AudioClip[]>();
        Read("Sounds");
        Read("SoundsLicensed");
    }

    static void Read(string folder)
    {
        var found = new SortedDictionary<string, SortedDictionary<int, AudioClip>>(System.StringComparer.Ordinal);
        foreach (var clip in Resources.LoadAll<AudioClip>(folder))
        {
            int cut = clip.name.LastIndexOf('_');
            if (cut <= 0 || !int.TryParse(clip.name.Substring(cut + 1), out int n)) continue;
            string key = clip.name.Substring(0, cut);
            if (!found.TryGetValue(key, out var set)) found[key] = set = new SortedDictionary<int, AudioClip>();
            set[n] = clip;
        }
        foreach (var pair in found) bank[pair.Key] = new List<AudioClip>(pair.Value.Values).ToArray();
    }
}
