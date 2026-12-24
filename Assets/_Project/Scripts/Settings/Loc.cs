using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// The game's words in the player's language, out of Unity's Localization package (Window > Asset Management >
/// Localization Tables). Four tables have the English text itself for a key (Loc.T("RESUME RUN")): "Interface" (menus,
/// settings, reports, tutorial, forms), "Control Room" (the terminals, the controls and what is printed on them),
/// "Research Grid" and "Endings". A text is in one of them only, and what is in none stays English. The "SCP Files" table
/// has the text of the files (ScpFile), and "SCP File Art" their stamps.
/// Text with something in it goes through Loc.F, with {0} where that belongs; one that counts is a Smart String.
/// </summary>
public static class Loc
{
    /// <summary>The names of the tables.</summary>
    public const string Interface = "Interface", Room = "Control Room", Grid = "Research Grid", Endings = "Endings", Files = "SCP Files", Art = "SCP File Art";
    /// <summary>Those that have the English text for a key.</summary>
    public static readonly string[] Texts = { Interface, Room, Grid, Endings };
    /// <summary>At the end of a key: this is what the word is at the desk, where it means something else than in the menus (POWER, ON), or has to be short to be printed on a key.</summary>
    public const string AtDesk = " (DESK)";

    /// <summary>Each language's locale, and its name in itself. The player's choice is saved as a place in this list: add new ones at its end.</summary>
    public static readonly (string code, string name)[] Languages =
    {
        ("en", "ENGLISH"), ("pt-BR", "PORTUGUÊS (BRASIL)"), ("es", "ESPAÑOL"), ("fr", "FRANÇAIS"), ("de", "DEUTSCH"), ("it", "ITALIANO"),
    };
    public const int Count = 6;

    static readonly StringTable[] words = new StringTable[Texts.Length], english = new StringTable[Texts.Length];
    static StringTable files, englishFiles;
    static bool loaded;
    static readonly List<(TMP_Text text, string key)> signs = new List<(TMP_Text, string)>();
    static Pref chosen;

    /// <summary>Another language has been picked: whoever wrote a text once writes it again.</summary>
    public static event Action Changed;

    /// <summary>The language that is shown, by its place in Languages.</summary>
    public static int Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Changed = null;
        signs.Clear();
        Array.Clear(words, 0, words.Length);
        Array.Clear(english, 0, english.Length);
        files = englishFiles = null;
        loaded = false;
        Current = 0;
    }

    /// <summary>Until the player picks one it is their system's, if the game has it.</summary>
    internal static void Begin(Pref pref)
    {
        chosen = pref;
        pref.UsuallyIs(Application.systemLanguage switch
        {
            SystemLanguage.Portuguese => 1, SystemLanguage.Spanish => 2, SystemLanguage.French => 3, SystemLanguage.German => 4, SystemLanguage.Italian => 5, _ => 0,
        });
    }

    /// <summary>Hands the player's choice to the package, which tells everybody else (Follow).</summary>
    internal static void Tell()
    {
        if (!Application.isPlaying) return;
        if (!LocalizationSettings.HasSettings) { Debug.LogWarning("No localization settings; run Tools > Localization > Make Missing Tables. The game is in English."); return; }
        LocalizationSettings.SelectedLocaleChanged -= Follow;
        LocalizationSettings.SelectedLocaleChanged += Follow;
        var to = LocalizationSettings.AvailableLocales.GetLocale(Languages[chosen.Index].code);
        if (to == null) { Debug.LogWarning($"No locale for {Languages[chosen.Index].name}."); return; }
        LocalizationSettings.SelectedLocale = to;
        // It says nothing when it was that one already.
        if (Current != chosen.Index) Follow(to);
    }

    static void Follow(Locale to)
    {
        Current = Mathf.Max(0, Array.FindIndex(Languages, l => to != null && l.code == to.Identifier.Code));
        loaded = false;
        for (int i = signs.Count - 1; i >= 0; i--)
        {
            if (signs[i].text == null) signs.RemoveAt(i);
            else signs[i].text.text = T(signs[i].key);
        }
        Changed?.Invoke();
    }

    static void Load()
    {
        if (loaded || !Application.isPlaying || !LocalizationSettings.HasSettings) return;
        loaded = true;
        var strings = LocalizationSettings.StringDatabase;
        Locale first = LocalizationSettings.AvailableLocales.GetLocale(Languages[0].code), here = LocalizationSettings.AvailableLocales.GetLocale(Languages[Current].code);
        for (int i = 0; i < Texts.Length; i++)
        {
            english[i] = strings.GetTable(Texts[i], first);
            words[i] = here == first ? english[i] : strings.GetTable(Texts[i], here);
        }
        englishFiles = strings.GetTable(Files, first);
        files = here == first ? englishFiles : strings.GetTable(Files, here);
    }

    static StringTableEntry Entry(string key)
    {
        Load();
        return Entry(words, key) ?? Entry(english, key);
    }

    static StringTableEntry Entry(StringTable[] tables, string key)
    {
        foreach (var table in tables)
        {
            var entry = table != null ? table.GetEntry(key) : null;
            if (entry != null && !string.IsNullOrEmpty(entry.Value)) return entry;
        }
        return null;
    }

    /// <summary>A text in the player's language.</summary>
    public static string T(string english)
    {
        if (string.IsNullOrEmpty(english)) return english;
        var entry = Entry(english);
        return entry != null ? entry.Value : english;
    }

    /// <summary>One with something in it. A number that is counted goes in as a number: {0:plural:{} test|{} tests}.</summary>
    public static string F(string english, params object[] parts)
    {
        var entry = Entry(english);
        return entry == null ? string.Format(english, parts) : entry.IsSmart ? entry.GetLocalizedString(parts) : string.Format(entry.Value, parts);
    }

    /// <summary>What stands between a name and what it is: the French leave a space before it.</summary>
    public static string Colon => Languages[Current].code == "fr" ? "\u00a0: " : ": ";

    /// <summary>A name made of several (PROFILE: COLD, CONTAINMENT LOST: MANY VOICES), each of them a text of its own. What is in quotes keeps them.</summary>
    public static string Parts(string english)
    {
        if (string.IsNullOrEmpty(english)) return english;
        var whole = Entry(english);
        if (whole != null) return whole.Value;
        int at = english.IndexOf(": ", StringComparison.Ordinal);
        if (at > 0) return T(english.Substring(0, at)) + Colon + Parts(english.Substring(at + 2));
        return english.Length > 2 && english[0] == '"' && english[english.Length - 1] == '"' ? $"\"{T(english.Substring(1, english.Length - 2))}\"" : english;
    }

    /// <summary>A word as it stands on the desk and its instruments (AtDesk).</summary>
    public static string Desk(string english) => Printed(english) ?? english;

    /// <summary>The same, or null if it is no text of the tables, as a number.</summary>
    public static string Printed(string english)
    {
        if (string.IsNullOrEmpty(english)) return null;
        var entry = Entry(english + AtDesk) ?? Entry(english);
        return entry?.Value;
    }

    /// <summary>A part of an SCP file, by its key in that table ("939/cover"); empty if there is none.</summary>
    public static string Prose(string key, bool inEnglish = false)
    {
        Load();
        var table = inEnglish ? englishFiles : files;
        var entry = table != null ? table.GetEntry(key) : null;
        return entry != null ? entry.Value ?? "" : "";
    }

    /// <summary>A picture with words in it, in the player's language; the English one is given, and is what there is without it.</summary>
    public static Texture2D Picture(string key, Texture2D english)
    {
        if (Current == 0 || !Application.isPlaying) return english;
        var picture = LocalizationSettings.AssetDatabase.GetLocalizedAsset<Texture2D>(Art, key);
        return picture != null ? picture : english;
    }

    /// <summary>Writes a text that never changes but with the language, and keeps it right.</summary>
    public static TMP_Text Sign(TMP_Text text, string english)
    {
        signs.Add((text, english));
        text.text = T(english);
        return text;
    }
}
