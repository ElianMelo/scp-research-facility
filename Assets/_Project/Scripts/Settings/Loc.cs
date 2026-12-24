using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The languages of the game's own words: the menus, the settings, the reports, the tutorial. The English text is
/// the key (Loc.T("RESUME RUN")), and Resources/Localization.csv has a column for each other language; what isn't in
/// it stays English, and so do the Foundation's papers and terminals, for which there is one file each to translate.
/// Text with something in it goes through Loc.F, with {0} where that belongs.
/// </summary>
public static class Loc
{
    /// <summary>Each language's column in the table, and its name in itself.</summary>
    public static readonly (string code, string name)[] Languages =
    {
        ("en", "ENGLISH"), ("pt-BR", "PORTUGUÊS (BRASIL)"), ("es", "ESPAÑOL"), ("fr", "FRANÇAIS"), ("de", "DEUTSCH"), ("it", "ITALIANO"),
    };
    public const int Count = 6;

    static Dictionary<string, string[]> table;
    static readonly List<(TMP_Text text, string key)> signs = new List<(TMP_Text, string)>();
    static Pref chosen;

    /// <summary>Another language has been picked: whoever wrote a text once writes it again.</summary>
    public static event Action Changed;

    public static int Current => chosen != null ? chosen.Index : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Changed = null;
        signs.Clear();
        table = null;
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

    internal static void Tell()
    {
        if (!Application.isPlaying) return;
        for (int i = signs.Count - 1; i >= 0; i--)
        {
            if (signs[i].text == null) signs.RemoveAt(i);
            else signs[i].text.text = T(signs[i].key);
        }
        Changed?.Invoke();
    }

    /// <summary>A text in the player's language.</summary>
    public static string T(string english)
    {
        if (Current == 0 || string.IsNullOrEmpty(english)) return english;
        table ??= Read();
        return table.TryGetValue(english, out var row) && Current < row.Length && row[Current] != "" ? row[Current] : english;
    }

    public static string F(string english, params object[] parts) => string.Format(T(english), parts);

    /// <summary>Writes a text that never changes but with the language, and keeps it right.</summary>
    public static TMP_Text Sign(TMP_Text text, string english)
    {
        signs.Add((text, english));
        text.text = T(english);
        return text;
    }

    // ---------------------------------------------------------------- the table

    static Dictionary<string, string[]> Read()
    {
        var found = new Dictionary<string, string[]>();
        var file = Resources.Load<TextAsset>("Localization");
        if (file == null) return found;
        var rows = Cells(file.text);
        if (rows.Count == 0) return found;
        // By the names of the columns, in whatever order they are.
        var at = new int[Languages.Length];
        for (int i = 0; i < at.Length; i++) at[i] = rows[0].IndexOf(Languages[i].code);
        for (int r = 1; r < rows.Count; r++)
        {
            if (rows[r].Count < 2 || at[0] < 0) continue;
            var row = new string[Languages.Length];
            for (int i = 0; i < row.Length; i++) row[i] = at[i] >= 0 && at[i] < rows[r].Count ? rows[r][at[i]].Replace("\\n", "\n") : "";
            found[row[0]] = row;
        }
        return found;
    }

    /// <summary>Every key there is, for tests.</summary>
    public static IEnumerable<string> Keys { get { table ??= Read(); return table.Keys; } }

    /// <summary>Comma-separated values, quoted where there is a comma or a quote in them.</summary>
    static List<List<string>> Cells(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new List<string>(); }
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}
