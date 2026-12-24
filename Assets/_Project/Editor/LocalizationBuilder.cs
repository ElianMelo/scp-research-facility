using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Metadata;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

/// <summary>
/// What Unity's Localization package needs for the game's languages (Loc): its settings, a locale for each language, and
/// the three tables. Tools → Localization → Make Missing Tables, which only makes what isn't there: the texts are written
/// in the tables themselves (Window → Asset Management → Localization Tables), never here. Check Translations goes
/// through them all and lists what a player would trip over.
/// </summary>
public static class LocalizationBuilder
{
    const string Root = "Assets/_Project/Localization", Fonts = "Assets/_Project/Fonts";
    static readonly string[] Stamps = { "Stamp_Classified", "Stamp_Confirmed", "Stamp_Researched", "Stamp_Restricted" };

    [MenuItem("Tools/Localization/Make Missing Tables")]
    static void BuildMenuItem() => Debug.Log(Build());

    [MenuItem("Tools/Localization/Check Translations")]
    static void CheckMenuItem() => Debug.Log(Check());

    public static string Build()
    {
        foreach (var folder in new[] { "Locales", "Tables" }) Directory.CreateDirectory($"{Root}/{folder}");
        AssetDatabase.Refresh();
        if (LocalizationEditorSettings.ActiveLocalizationSettings == null)
        {
            string path = $"{Root}/LocalizationSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "LocalizationSettings";
                AssetDatabase.CreateAsset(settings, path);
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            // The first text is written before the first scene is there: nothing waits for the tables.
            LocalizationSettings.InitializeSynchronously = true;
            EditorUtility.SetDirty(settings);
        }
        for (int i = 0; i < Loc.Languages.Length; i++)
        {
            string code = Loc.Languages[i].code;
            if (LocalizationEditorSettings.GetLocale(code) != null) continue;
            var locale = Locale.CreateLocale(code);
            locale.SortOrder = (ushort)i;
            AssetDatabase.CreateAsset(locale, $"{Root}/Locales/{locale.name}.asset");
            LocalizationEditorSettings.AddLocale(locale);
        }
        const string english = "The key is the English text as it stands in the code. {0} and {1} stay where they belong in the sentence; what is in capitals stays in capitals. ";
        foreach (var (name, about) in new[]
        {
            (Loc.Interface, "Menus, settings, reports, the tutorial and the case board."),
            (Loc.Room, "What the control rooms say: their terminals, the names of the controls and what is printed on them. A key that ends in (DESK) is that word at the desk, where it isn't what it is in the menus or has to be short to be printed on a key. "
                + "The names in the text have to be those on the desk."),
            (Loc.Grid, "The research grid: its nodes and what they do."),
            (Loc.Endings, "What is said and written when containment is lost. The voices stay English, so these are captions."),
        })
            Table(LocalizationEditorSettings.GetStringTableCollection(name), () => LocalizationEditorSettings.CreateStringTableCollection(name, $"{Root}/Tables"), english + about);
        Table(LocalizationEditorSettings.GetStringTableCollection(Loc.Files), () => LocalizationEditorSettings.CreateStringTableCollection(Loc.Files, $"{Root}/Tables"),
            "[[Double brackets]] hold what is blacked out until experiments declassify it. Every language has as many of them as English, in the same order and with the same facts in them. In a cover each line is LABEL|[[VALUE]].");
        Table(LocalizationEditorSettings.GetAssetTableCollection(Loc.Art), () => LocalizationEditorSettings.CreateAssetTableCollection(Loc.Art, $"{Root}/Tables"),
            "The stamps, printed by Tools/ScpFile/make_file.py.");
        string stamps = PutStamps();
        ShortNames();
        AssetDatabase.SaveAssets();
        return $"{Loc.Languages.Length} languages in {Root}. {stamps}";
    }

    static void Table(LocalizationTableCollection there, System.Func<LocalizationTableCollection> make, string about)
    {
        var table = there != null ? there : make();
        // A language that was added since.
        foreach (var locale in LocalizationEditorSettings.GetLocales())
            if (!table.ContainsTable(locale.Identifier)) table.AddNewTable(locale.Identifier);
        if (table.SharedData.Metadata.GetMetadata<Comment>() == null) table.SharedData.Metadata.AddMetadata(new Comment { CommentText = about });
        EditorUtility.SetDirty(table);
        EditorUtility.SetDirty(table.SharedData);
    }

    /// <summary>The package names its bundles by a hash as long as a path may be on Windows, and Addressables warns of each one.</summary>
    static void ShortNames()
    {
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        if (settings == null) return;
        foreach (var group in settings.groups)
        {
            var bundle = group != null ? group.GetSchema<BundledAssetGroupSchema>() : null;
            if (bundle == null || bundle.BundleNaming != BundledAssetGroupSchema.BundleNamingStyle.OnlyHash) continue;
            bundle.BundleNaming = BundledAssetGroupSchema.BundleNamingStyle.NoHash;
            EditorUtility.SetDirty(bundle);
        }
    }

    static string Picture(string stamp, string code) => $"{ScpFileBuilder.Art}/{stamp}{(code == Loc.Languages[0].code ? "" : "_" + code)}.png";

    /// <summary>Puts every language's stamps in the art table.</summary>
    static string PutStamps()
    {
        var art = LocalizationEditorSettings.GetAssetTableCollection(Loc.Art);
        int put = 0;
        foreach (var stamp in Stamps)
            foreach (var (code, _) in Loc.Languages)
            {
                var picture = File.Exists(Picture(stamp, code)) ? ScpFileBuilder.Import(Path.GetFileNameWithoutExtension(Picture(stamp, code))) : null;
                if (picture == null) continue;
                art.AddAssetToTable(new LocaleIdentifier(code), stamp, picture);
                put++;
            }
        EditorUtility.SetDirty(art);
        LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(null, art);
        return $"{put} of {Stamps.Length * Loc.Languages.Length} stamps.";
    }

    // ---------------------------------------------------------------- checking

    /// <summary>Every text of a table in a language, by its key.</summary>
    static IEnumerable<(string key, string english, string text, bool smart, string code)> Texts(string table)
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection(table);
        if (collection == null) yield break;
        var first = (StringTable)collection.GetTable(Loc.Languages[0].code);
        foreach (var shared in collection.SharedData.Entries)
            foreach (var (code, _) in Loc.Languages)
            {
                var entry = ((StringTable)collection.GetTable(code))?.GetEntry(shared.Id);
                yield return (shared.Key, first.GetEntry(shared.Id)?.Value ?? "", entry?.Value ?? "", entry != null && entry.IsSmart, code);
            }
    }

    public static string Check()
    {
        var wrong = new List<string>();
        int texts = 0;
        // The menus' font, and the three of the files, in which a form's words can be too.
        var fonts = new[] { "VT323/VT323", "ScpFile/SpecialElite-Regular", "ScpFile/Oswald-Bold", "ScpFile/IndieFlower-Regular" }
            .Select(f => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{Fonts}/{f} SDF.asset")).Where(f => f != null).ToArray();
        var letters = new Dictionary<char, string>();
        var home = new Dictionary<string, string>();
        foreach (var table in Loc.Texts.Append(Loc.Files))
            foreach (var t in Texts(table))
            {
                texts++;
                if (home.TryGetValue(t.key, out var other) && other != table) { if (t.code == Loc.Languages[0].code) wrong.Add($"{table} / {t.key}: is in {other} as well"); }
                else home[t.key] = table;
                string where = $"{table} / {t.code} / {t.key.Replace("\n", " ")}";
                if (string.IsNullOrWhiteSpace(t.text)) { wrong.Add($"{where}: not translated"); continue; }
                if (t.text.Contains(Loc.AtDesk)) wrong.Add($"{where}: the mark{Loc.AtDesk} belongs in the key only");
                foreach (char c in t.text) if (c > '~') letters[c] = where;
                if (Places(t.text) != Places(t.key + (table == Loc.Files ? t.english : ""))) wrong.Add($"{where}: not the same {{0}} as in the key");
                if (t.text.Contains(":plural:") && !t.smart) wrong.Add($"{where}: has a plural, and isn't marked Smart");
                if (table != Loc.Files) continue;
                int here = Regex.Matches(t.text, @"\[\[[^\[\]]+\]\]").Count, there = Regex.Matches(t.english, @"\[\[[^\[\]]+\]\]").Count;
                if (here != there || t.text.Split("[[").Length != here + 1 || t.text.Split("]]").Length != here + 1) wrong.Add($"{where}: {here} fragments, {there} in English");
                if (t.text.Count(c => c == '|') != t.english.Count(c => c == '|') || t.text.Count(c => c == '\n') != t.english.Count(c => c == '\n')) wrong.Add($"{where}: not the same lines as in English");
            }
        foreach (var (c, where) in letters.OrderBy(l => l.Key))
            foreach (var font in fonts)
                if (!font.HasCharacter(c, true)) wrong.Add($"{font.name} has no {c} (U+{(int)c:X4}), as in {where}");
        var art = LocalizationEditorSettings.GetAssetTableCollection(Loc.Art);
        foreach (var stamp in Stamps)
            foreach (var (code, _) in Loc.Languages)
                if (art == null || string.IsNullOrEmpty(((AssetTable)art.GetTable(code))?.GetEntry(stamp)?.Guid)) wrong.Add($"{Loc.Art} / {code} / {stamp}: missing");
        if (texts == 0) return "No texts at all: Tools > Localization > Make Missing Tables.";
        return wrong.Count == 0 ? $"{texts} texts and {Stamps.Length * Loc.Languages.Length} stamps, nothing wrong."
            : new StringBuilder($"{wrong.Count} things wrong in {texts} texts:\n").AppendJoin("\n", wrong).ToString();

        // Which {0}, {1}... there are: what they do with them ({0:plural:...}) is each language's own affair.
        string Places(string text) => string.Join(",", Regex.Matches(text, @"\{(\d)").Select(m => m.Groups[1].Value).Distinct().OrderBy(n => n));
    }
}
