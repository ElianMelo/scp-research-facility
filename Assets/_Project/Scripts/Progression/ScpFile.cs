using System.Collections.Generic;
using UnityEngine;

/// <summary>A stretch of a file's text that starts out blacked out and is declassified by experiments.</summary>
public sealed class Fragment
{
    /// <summary>What it is saved under: its section and its place in it.</summary>
    public string Key;
    public string Text;
    public FileSection Section;
    /// <summary>How deep in the file it lies: the least deep come out first.</summary>
    public int Depth;
}

/// <summary>A part of a file: prose, or a table with a "LABEL|value" on each line.</summary>
public sealed class FileSection
{
    public string Key;
    /// <summary>The protocol whose sessions declassify it; none for what any experiment on the subject does.</summary>
    public Protocol? Protocol;
    /// <summary>Its text in order: plain runs, and the fragments between them.</summary>
    public readonly List<(string plain, Fragment fragment)> Runs = new List<(string, Fragment)>();
    public readonly List<Fragment> Fragments = new List<Fragment>();
}

/// <summary>
/// One subject's file, in the player's language. What it says is in the "SCP Files" table (Loc), a text for each part of
/// each file ("939/cover", "106/log.thermal"): it comes from the subject's page on the SCP wiki, told in our own words
/// (CC BY-SA 3.0, see CLAUDE.md, "SCP lore"); the test logs, and what the notes make of it all, are the game's own.
/// In those texts [[double brackets]] hold what is redacted at first. A fragment is known by its place among them, so
/// every language has as many of them as English and in the same order; a text that hasn't is shown in English.
/// </summary>
public sealed class ScpFile
{
    public const string Cover = "cover", Warning = "warning", Procedures = "procedures", Description = "description", Note = "note";
    public static string Log(Protocol p) => "log." + p.ToString().ToLowerInvariant();

    public readonly SubjectId Subject;
    public readonly List<FileSection> Sections = new List<FileSection>();
    public readonly List<Fragment> Fragments = new List<Fragment>();

    static readonly ScpFile[] files = new ScpFile[SubjectCatalog.SubjectCount];
    static int language;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => System.Array.Clear(files, 0, files.Length);

    public static ScpFile Of(SubjectId subject)
    {
        if (language != Loc.Current)
        {
            ResetStatics();
            language = Loc.Current;
        }
        return files[(int)subject] ??= new ScpFile(subject);
    }

    public FileSection Section(string key) => Sections.Find(s => s.Key == key);

    ScpFile(SubjectId subject)
    {
        Subject = subject;
        // In the order in which experiments turn them up.
        foreach (var key in new[] { Cover, Warning, Description, Procedures }) Read(key);
        foreach (var p in SubjectCatalog.Protocols) Read(Log(p.Id), p.Id);
        Read(Note);
    }

    int general;

    /// <summary>
    /// Reads a section. The fragments of the general ones come out in the order they are in; a test log's are spread
    /// over the whole depth of the file.
    /// </summary>
    void Read(string key, Protocol? protocol = null)
    {
        string entry = $"{SubjectCatalog.Of(Subject).Code}/{key}", text = Loc.Prose(entry);
        var section = Parse(key, text, protocol);
        var original = Parse(key, Loc.Prose(entry, true), protocol);
        if (section.Fragments.Count != original.Fragments.Count)
        {
            if (text != "") Debug.LogWarning($"{Loc.Files}: {entry} has {section.Fragments.Count} fragments in {Loc.Languages[Loc.Current].name} and {original.Fragments.Count} in English.");
            section = original;
        }
        for (int n = 0; n < section.Fragments.Count; n++)
            section.Fragments[n].Depth = protocol.HasValue ? 2 + n * 5 : key == Note ? 100 + n : general++;
        Fragments.AddRange(section.Fragments);
        Sections.Add(section);
    }

    /// <summary>A text with what is under bars in [[double brackets]].</summary>
    public static FileSection Parse(string key, string text, Protocol? protocol)
    {
        var section = new FileSection { Key = key, Protocol = protocol };
        int at = 0;
        while (at < text.Length)
        {
            int open = text.IndexOf("[[", at, System.StringComparison.Ordinal);
            int close = open < 0 ? -1 : text.IndexOf("]]", open, System.StringComparison.Ordinal);
            if (close < 0) { section.Runs.Add((text.Substring(at), null)); break; }
            if (open > at) section.Runs.Add((text.Substring(at, open - at), null));
            var f = new Fragment { Key = $"{key}.{section.Fragments.Count}", Text = text.Substring(open + 2, close - open - 2), Section = section };
            section.Fragments.Add(f);
            section.Runs.Add((null, f));
            at = close + 2;
        }
        return section;
    }
}
