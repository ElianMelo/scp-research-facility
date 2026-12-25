using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The papers of a control room.</summary>
public enum PaperKind
{
    /// <summary>The running protocol: what it is for, how it is run, and what has been found out about it (ProtocolSheet).</summary>
    Protocol,
    /// <summary>What to do when the subject reaches into the room, beside the countermeasure station.</summary>
    Notice,
    /// <summary>The subject's own file, as much of it as is of use at this desk: what each choice brings out in it (SubjectSheet.cs). Under the same clip as the protocol.</summary>
    Subject,
}

/// <summary>
/// One of the control room's papers, typed on the same stock and with the same stamps and bars as the SCP files
/// (ScpFileScreen): laid out on a canvas, for the screen (RunPapers) or to be photographed onto the sheet that lies on
/// the desk or hangs on the wall (PaperBoard). Its lines are set as large as they all go on it, in every language.
/// </summary>
public partial class PaperSheet
{
    public const float Wide = 680f, Tall = 1000f;
    const float Margin = 44f, Width = Wide - Margin * 2f;

    static readonly Color Ink = new Color(0.085f, 0.075f, 0.065f), InkSoft = new Color(0.085f, 0.075f, 0.065f, 0.62f), InkHint = new Color(0.085f, 0.075f, 0.065f, 0.84f), Plate = new Color(0.062f, 0.058f, 0.054f);
    static readonly Color Pale = new Color(0.93f, 0.90f, 0.82f), RedInk = new Color(0.66f, 0.09f, 0.07f), GreenInk = new Color(0.12f, 0.37f, 0.17f);
    const string BarHex = "#0E0D0C", MarkerHex = "#FFB01F66", RedHex = "#A81712", SoftHex = "#5E5548";

    public readonly RectTransform Root;
    public readonly PaperKind Kind;
    readonly ScpFileTheme theme;
    readonly Protocol protocol;
    readonly CountermeasureStation station;
    readonly ExperimentController room;
    /// <summary>On the screen: the keys are named on it, and what is new comes out from under its bar while it is read.</summary>
    readonly bool read;

    readonly List<TMP_Text> found = new List<TMP_Text>();
    TMP_Text count;
    Transform stamp;

    // What is being uncovered: a finding, and how far.
    int uncovering = -1;
    float uncovered, waiting, keyIn;
    readonly HashSet<int> fresh = new HashSet<int>();

    public PaperSheet(Transform parent, PaperKind kind, Protocol p, CountermeasureStation machine, bool onScreen, ExperimentController running = null)
    {
        room = running;
        theme = Theme;
        Kind = kind;
        protocol = p;
        station = machine;
        read = onScreen;
        Root = new GameObject(kind + "Sheet", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(Root, parent, 0, 0, Wide, Tall);
        Root.gameObject.layer = 5;
        ScpFileScreen.Picture(Root, "Paper", theme.papers.Length > 0 ? theme.papers[kind == PaperKind.Notice ? theme.papers.Length - 1 : kind == PaperKind.Subject ? 1 % theme.papers.Length : 0] : null, 0, 0, Wide, Tall, theme.papers.Length > 0 ? Color.white : Pale);
        switch (kind)
        {
            case PaperKind.Notice: Notice(); break;
            case PaperKind.Subject: SubjectFile(); break;
            default: ProtocolFile(); break;
        }
        if (theme.wear != null) ScpFileScreen.Picture(Root, "Wear", theme.wear, 6, 6, Wide - 12, Tall - 12, new Color(0.89f, 0.845f, 0.735f, 0.34f));
    }

    static ScpFileTheme shared;

    static ScpFileTheme Theme
    {
        get
        {
            if (shared == null) shared = Resources.Load<ScpFileTheme>("ScpFileTheme");
            return shared != null ? shared : shared = ScriptableObject.CreateInstance<ScpFileTheme>();
        }
    }

    TMP_FontAsset Typewriter => theme.typewriter != null ? theme.typewriter : FacilityUi.Font;
    TMP_FontAsset Heavy => theme.heavy != null ? theme.heavy : FacilityUi.Font;

    // ---------------------------------------------------------------- the protocol

    void ProtocolFile()
    {
        var sheet = ProtocolSheet.Of(protocol);
        var info = SubjectCatalog.Of(protocol);
        Letterhead();
        ScpFileScreen.Picture(Root, "Barcode", theme.barcode, Margin + Width - 130, 32, 130, 30, Ink);
        ScpFileScreen.Say(Root, "Code", Margin + Width - 130, 64, 130, 15, 10.5f, InkSoft, TextAlignmentOptions.Top, Typewriter, $"SITE-19  /  {info.Cam}");

        var plate = ScpFileScreen.Box(Root, "Plate", Margin, 88, Width, 66, Plate).rectTransform;
        ScpFileScreen.Say(plate, "What", 16, 7, Width - 32, 17, 13, new Color(Pale.r, Pale.g, Pale.b, 0.72f), TextAlignmentOptions.TopLeft, Typewriter, Loc.T("PROTOCOL FILE"));
        ScpFileScreen.Say(plate, "Name", 15, 20, Width - 30, 42, 33, Pale, TextAlignmentOptions.Left, Heavy, Loc.T(info.Name));

        // Everything below is of any length, by language: set as large as it all fits.
        const float top = 164f, bottom = 952f, number = 30f;
        var method = sheet.Method.Split('\n');
        int n = sheet.Findings.Count;
        var probe = ScpFileScreen.Type(Root, "Probe", 0, 0, Width, 10, 16, Ink, TextAlignmentOptions.TopLeft, Typewriter);
        probe.textWrappingMode = TextWrappingModes.Normal;
        float size = 18f, lead = 0f, y;
        for (; ; size -= 0.4f)
        {
            y = top + High(sheet.Purpose, size, Width) + 8f + Head(size);
            foreach (var line in method) y += High(line, size, Width - number) + 3f;
            y += 9f + Head(size) + 6f;
            for (int i = 0; i < n; i++) y += High(Hint(sheet, i), Small(size), Width - number) + High(Plain(sheet.Findings[i].text), size, Width - number) + 11f;
            if (y <= bottom || size < 10f) break;
        }
        // What is left over goes between the findings.
        lead = Mathf.Clamp((bottom - y) / Mathf.Max(1, n), 0f, 12f);
        Object.DestroyImmediate(probe.gameObject);

        y = top;
        Line(sheet.Purpose, Margin, ref y, size, Width, Ink);
        y += 8f;
        Heading(Loc.T("HOW IT IS RUN"), ref y, size);
        for (int i = 0; i < method.Length; i++)
        {
            ScpFileScreen.Type(Root, "Dash", Margin + 4, y, number, 24, size, Ink, TextAlignmentOptions.TopLeft, Typewriter).text = "-";
            Line(method[i], Margin + number, ref y, size, Width - number, Ink);
            y += 3f;
        }
        y += 9f;
        var band = ScpFileScreen.Box(Root, "Band", Margin, y, Width, Head(size), Plate).rectTransform;
        ScpFileScreen.Say(band, "Heading", 12, 0, Width * 0.7f, Head(size), size * 0.98f, Pale, TextAlignmentOptions.Left, Heavy, Loc.T("FINDINGS"));
        count = ScpFileScreen.Type(band, "Count", 12, 0, Width - 24, Head(size), size * 0.95f, Pale, TextAlignmentOptions.Right, Typewriter);
        y += Head(size) + 6f;
        for (int i = 0; i < n; i++)
        {
            ScpFileScreen.Type(Root, "Number", Margin, y - 1f, number, 26, size * 1.05f, Ink, TextAlignmentOptions.TopLeft, Heavy).text = (i + 1).ToString();
            Line(Hint(sheet, i), Margin + number, ref y, Small(size), Width - number, InkHint);
            found.Add(Line(Plain(sheet.Findings[i].text), Margin + number, ref y, size, Width - number, Ink));
            y += 5f + lead * 0.5f;
            if (i < n - 1) ScpFileScreen.Box(Root, "Rule", Margin + number, y, Width - number, 1, new Color(Ink.r, Ink.g, Ink.b, 0.22f));
            y += 6f + lead * 0.5f;
        }
        ScpFileScreen.Box(Root, "Rule", Margin, 958, Width, 1, InkSoft);
        Foot(Loc.T("Each finding is worth 14 seconds of knowledge."));
        Repaint();

        float High(string text, float s, float w)
        {
            probe.fontSize = s;
            return probe.GetPreferredValues(text, w, 0f).y;
        }
    }

    void Letterhead()
    {
        ScpFileScreen.Picture(Root, "Watermark", theme.emblem, Wide / 2 - 210, 380, 420, 420, new Color(Ink.r, Ink.g, Ink.b, 0.035f));
        ScpFileScreen.Picture(Root, "Emblem", theme.emblem, Margin, 28, 46, 46, Ink);
        ScpFileScreen.Say(Root, "Org", Margin + 56, 28, 330, 28, 22, Ink, TextAlignmentOptions.TopLeft, Heavy, Loc.T("SCP FOUNDATION"));
        ScpFileScreen.Say(Root, "Motto", Margin + 56, 57, 330, 18, 12.5f, InkSoft, TextAlignmentOptions.TopLeft, Typewriter, Loc.T("SECURE. CONTAIN. PROTECT."));
    }

    static float Small(float size) => size * 0.83f;
    static float Head(float size) => size * 1.6f;

    static string Plain(FileSection section)
    {
        var sb = new StringBuilder();
        foreach (var (plain, f) in section.Runs) sb.Append(plain ?? f.Text);
        return sb.ToString();
    }

    /// <summary>What to try; and if the desk hasn't the control for it yet, which that is.</summary>
    string Hint(ProtocolSheet sheet, int i)
    {
        string hint = sheet.Findings[i].hint, needs = ProtocolSheet.Needs(protocol, i);
        if (needs == "" || ResearchProgress.Has(needs) || ProtocolSheet.Known(protocol, i)) return hint;
        var node = UpgradeCatalog.Get(needs);
        return $"{hint}  <color={RedHex}>{(node != null && ResearchProgress.Visible(node) ? Loc.F("NOT FITTED YET: {0}", node.Name) : Loc.T("NOT FITTED YET"))}</color>";
    }

    /// <summary>A paragraph; y goes to its foot.</summary>
    TMP_Text Line(string text, float x, ref float y, float size, float width, Color ink, TMP_FontAsset font = null)
    {
        var t = ScpFileScreen.Type(Root, "Line", x, y, width, 10, size, ink, TextAlignmentOptions.TopLeft, font != null ? font : Typewriter);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.text = text;
        float high = t.GetPreferredValues(text, width, 0f).y;
        t.rectTransform.sizeDelta = new Vector2(width, high + 4f);
        y += high;
        return t;
    }

    void Heading(string text, ref float y, float size)
    {
        ScpFileScreen.Say(Root, "Heading", Margin, y, Width, Head(size), size, Ink, TextAlignmentOptions.Left, Heavy, text);
        y += Head(size);
    }

    void Foot(string text)
    {
        bool key = read;
        ScpFileScreen.Say(Root, "Foot", Margin, 964, key ? Width * 0.6f : Width, 20, 12.5f, InkHint, TextAlignmentOptions.TopLeft, Typewriter, text);
        if (key) ScpFileScreen.Say(Root, "Key", Margin + Width * 0.62f, 962, Width * 0.38f, 22, 15, Ink, TextAlignmentOptions.TopRight, Heavy, $"[{GameKeys.Name(GameKey.ReadFile)}]  {Loc.T("PUT AWAY")}");
    }

    /// <summary>The findings as they stand: what is known, what is new, and bars over the rest.</summary>
    public void Repaint()
    {
        if (Kind == PaperKind.Subject) RepaintAnswers();
        if (Kind != PaperKind.Protocol) return;
        var sheet = ProtocolSheet.Of(protocol);
        for (int i = 0; i < found.Count; i++) found[i].text = Rich(sheet.Findings[i].text, i);
        int known = ProtocolSheet.KnownCount(protocol), all = ProtocolSheet.Count(protocol);
        count.text = Loc.F("{0} OF {1}", known, all);
        if (known < all || stamp != null || theme.researched == null) return;
        var image = ScpFileScreen.Stamped(Root, Loc.Picture("Stamp_Researched", theme.researched), Wide - 190, 60, 300, 70, GreenInk, 7f);
        stamp = image != null ? image.transform : null;
    }

    string Rich(FileSection section, int i)
    {
        bool known = ProtocolSheet.Known(protocol, i), unread = known && ResearchProgress.UnreadFinding(ProtocolSheet.Key(protocol, i));
        // Whoever reads it sees it come out; on the sheet in the room it is simply there, with the marker over it.
        float open = !known ? 0f : !read || !unread ? 1f : i == uncovering ? uncovered : 0f;
        bool marked = unread || fresh.Contains(i);
        var sb = new StringBuilder();
        foreach (var (plain, f) in section.Runs)
        {
            if (f == null) { sb.Append(plain); continue; }
            int n = Mathf.Clamp(Mathf.CeilToInt(open * f.Text.Length), 0, f.Text.Length);
            if (n > 0) sb.Append(marked ? TextBars.Marker(f.Text.Substring(0, n), MarkerHex) : f.Text.Substring(0, n));
            if (n < f.Text.Length) sb.Append(TextBars.Bar(f.Text.Substring(n), BarHex));
        }
        return sb.ToString();
    }

    /// <summary>It is being read: what is new comes out from under its bar, a few letters at a time.</summary>
    public void Read(float dt)
    {
        if (Kind == PaperKind.Subject) { ReadAnswers(dt); return; }
        if (Kind != PaperKind.Protocol) return;
        if (waiting > 0f) { waiting -= dt; return; }
        if (uncovering < 0)
        {
            for (int i = 0; i < found.Count && uncovering < 0; i++)
                if (ProtocolSheet.Known(protocol, i) && ResearchProgress.UnreadFinding(ProtocolSheet.Key(protocol, i))) uncovering = i;
            if (uncovering < 0) { waiting = 0.25f; return; }
            uncovered = 0f;
        }
        var section = ProtocolSheet.Of(protocol).Findings[uncovering].text;
        uncovered += dt / Mathf.Clamp(section.Fragments.Sum(f => f.Text.Length) * 0.02f, 0.4f, 1.5f);
        keyIn -= dt;
        if (keyIn <= 0f) { keyIn = Random.Range(0.05f, 0.09f); UiSounds.Key(); }
        if (uncovered < 1f) { found[uncovering].text = Rich(section, uncovering); return; }
        fresh.Add(uncovering);
        ResearchProgress.ReadFinding(ProtocolSheet.Key(protocol, uncovering));
        uncovering = -1;
        waiting = 0.15f;
        Repaint();
    }

    /// <summary>A moment before the first bar comes off.</summary>
    public void Wait(float seconds) => waiting = seconds;

    // ---------------------------------------------------------------- the notice

    void Notice()
    {
        for (int i = 0; i < 2; i++)
        {
            float cy = i == 0 ? 34f : Tall - 34f;
            var strip = ScpFileScreen.Picture(Root, "Hazard tape", theme.hazard, Wide * 0.5f, cy, Wide - 20f, 30f, theme.hazard != null ? Color.white : new Color(0.80f, 0.60f, 0.10f));
            if (theme.hazard != null) strip.uvRect = new Rect(i * 0.37f, 0f, (Wide - 20f) / (30f * theme.hazard.width / theme.hazard.height), 1f);
            strip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            strip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 0.25f : -0.2f);
        }
        ScpFileScreen.Say(Root, "Warning", Margin, 58, Width, 74, 64, RedInk, TextAlignmentOptions.Center, Heavy, Loc.T("WARNING"));
        var plate = ScpFileScreen.Box(Root, "Plate", Margin, 136, Width, 46, Plate).rectTransform;
        ScpFileScreen.Say(plate, "Title", 10, 0, Width - 20, 46, 28, Pale, TextAlignmentOptions.Center, Heavy, Loc.Prose("notice/title"));

        string machine = station != null ? Loc.T(station.Procedure) : "";
        string intro = Loc.Prose("notice/intro"), end = Loc.Prose("notice/end");
        var steps = Loc.Prose("notice/steps").Split('\n').Select(s => s.Split('|')).Where(s => s.Length == 2).Select(s => (head: s[0].Trim(), text: s[1].Trim().Replace("{0}", machine))).ToArray();
        const float top = 198f, bottom = 806f, number = 62f;
        float size = 25f, y;
        var probe = ScpFileScreen.Type(Root, "Probe", 0, 0, Width, 10, 16, Ink, TextAlignmentOptions.TopLeft, Typewriter);
        probe.textWrappingMode = TextWrappingModes.Normal;
        for (; ; size -= 0.4f)
        {
            y = top + High(intro, size, Width, Typewriter) + 14f;
            foreach (var (head, text) in steps) y += High(head, size * 1.12f, Width - number, Heavy) + High(text, size * 0.94f, Width - number, Typewriter) + 18f;
            if (y <= bottom || size < 11f) break;
        }
        Object.DestroyImmediate(probe.gameObject);
        float lead = Mathf.Clamp((bottom - y) / Mathf.Max(1, steps.Length), 0f, 22f);

        y = top;
        Line(intro, Margin, ref y, size, Width, Ink);
        y += 14f + lead * 0.5f;
        for (int i = 0; i < steps.Length; i++)
        {
            ScpFileScreen.Box(Root, "Rule", Margin, y - 6f - lead * 0.5f, Width, 1, InkSoft);
            ScpFileScreen.Type(Root, "Number", Margin, y - size * 0.28f, number, size * 3f, size * 2.5f, RedInk, TextAlignmentOptions.TopLeft, Heavy).text = (i + 1).ToString();
            Line(steps[i].head, Margin + number, ref y, size * 1.12f, Width - number, Ink, Heavy);
            Line(steps[i].text, Margin + number, ref y, size * 0.94f, Width - number, Ink);
            y += 18f + lead;
        }
        var box = ScpFileScreen.Box(Root, "End", Margin, 818, Width, 104, RedInk).rectTransform;
        var last = ScpFileScreen.Type(box, "Text", 18, 6, Width - 36, 92, 22, Pale, TextAlignmentOptions.Center, Heavy);
        last.textWrappingMode = TextWrappingModes.Normal;
        ScpFileScreen.Fit(last, 12f);
        last.text = end;
        if (read) ScpFileScreen.Say(Root, "Key", Margin, 928, Width, 22, 15, Ink, TextAlignmentOptions.TopRight, Heavy, $"[{GameKeys.Name(GameKey.ReadFile)}]  {Loc.T("PUT AWAY")}");

        float High(string text, float s, float w, TMP_FontAsset font)
        {
            probe.font = font;
            probe.fontSize = s;
            return probe.GetPreferredValues(text, w, 0f).y;
        }
    }
}
