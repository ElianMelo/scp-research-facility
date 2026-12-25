using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The SCP files: a folder on a dark desk, one file for each subject, three spreads each. A cover
/// sheet with the description and the containment procedures; the four test logs; and what the
/// subject can be brought to feel, with what every emotion is worth and what brings it on. Nearly all
/// of it starts under black bars. What experiments have declassified since it was last read is
/// uncovered while the reader looks on, with a highlighter over it. Opened from the scheduler, from a
/// paused run and from a run report. A and D turn the pages, Q and E change the file, Esc closes it.
/// </summary>
public class ScpFileScreen : MonoBehaviour
{
    const float PageW = 690f, PageH = 976f, PageTop = 36f, Spine = 960f, Gutter = 8f;
    const float Margin = 54f, Width = PageW - Margin * 2f;
    const int Spreads = 3;

    static readonly Color Ink = new Color(0.085f, 0.075f, 0.065f);
    static readonly Color InkSoft = new Color(0.085f, 0.075f, 0.065f, 0.62f);
    static readonly Color Plate = new Color(0.062f, 0.058f, 0.054f);
    static readonly Color Pale = new Color(0.93f, 0.90f, 0.82f);
    static readonly Color RedInk = new Color(0.66f, 0.09f, 0.07f);
    static readonly Color BlueInk = new Color(0.13f, 0.22f, 0.52f);
    static readonly Color GreenInk = new Color(0.12f, 0.37f, 0.17f);
    const string InkHex = "#16130F", BarHex = "#0E0D0C", MarkerHex = "#FFB01F66", RedHex = "#A81712", SoftHex = "#6B6152";

    public bool IsOpen { get; private set; }
    public event System.Action Closed;

    ScpFileTheme theme;
    RectTransform canvas, folder, stage;
    CanvasGroup fade;
    TextMeshProUGUI cardText, navigation;
    FacilityUi.Row closeRow;

    class Tab
    {
        public RectTransform Rect;
        public RawImage Back;
        public TextMeshProUGUI Code, Percent;
        public float Out;
    }

    readonly List<Tab> tabs = new List<Tab>();

    /// <summary>Two facing pages, and the sections on them whose bars can still come off.</summary>
    class Spread
    {
        public RectTransform Left, Right;
        public RawImage LeftShade, RightShade;
        public readonly List<(TMP_Text text, FileSection section, string after)> Sections = new List<(TMP_Text, FileSection, string)>();
    }

    SubjectId subject;
    int page;
    Spread shown, turning;
    int turn;
    float turned;

    // Fragments being uncovered: which, and how far the first of them is.
    readonly List<Fragment> uncovering = new List<Fragment>();
    readonly HashSet<string> fresh = new HashSet<string>();
    float uncovered, keyIn, waiting;
    float age;
    int openedFrame;
    bool ownChange;

    // ---------------------------------------------------------------- open / close

    /// <summary>Opens a subject's file, at the first page with something new in it.</summary>
    public void Open(SubjectId who)
    {
        if (canvas == null) Build();
        canvas.gameObject.SetActive(true);
        IsOpen = true;
        openedFrame = Time.frameCount;
        age = 0f;
        fresh.Clear();
        ScpArchive.Changed += OnArchive;
        Loc.Changed += OnArchive;
        Show(who, FirstNew(who));
        UiSounds.Page();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        ScpArchive.Changed -= OnArchive;
        Loc.Changed -= OnArchive;
        FinishTurn();
        canvas.gameObject.SetActive(false);
        UiSounds.Tick();
        Closed?.Invoke();
    }

    void OnDestroy()
    {
        ScpArchive.Changed -= OnArchive;
        Loc.Changed -= OnArchive;
    }

    void OnArchive()
    {
        if (ownChange || !IsOpen) return;
        FinishTurn();
        Show(subject, page);
    }

    static int SpreadOf(FileSection s) => s.Protocol.HasValue ? 1 : s.Key == ScpFile.Note ? 2 : 0;

    static int FirstNew(SubjectId who)
    {
        if (!SubjectCatalog.Cleared(who)) return 0;
        var unread = ScpFile.Of(who).Fragments.Where(f => ScpArchive.Unread(who, f)).ToList();
        return unread.Count == 0 ? 0 : unread.Min(f => SpreadOf(f.Section));
    }

    void Show(SubjectId who, int which)
    {
        subject = who;
        page = which;
        if (shown != null) Drop(shown);
        shown = BuildSpread(who, which);
        Settled();
    }

    /// <summary>A spread lies open: what is new on it comes out from under its bars.</summary>
    void Settled()
    {
        uncovering.Clear();
        uncovered = 0f;
        waiting = 0.45f;
        if (SubjectCatalog.Cleared(subject))
            foreach (var (_, section, _) in shown.Sections)
                foreach (var f in section.Fragments)
                    if (ScpArchive.Unread(subject, f)) uncovering.Add(f);
        Repaint();
    }

    // ---------------------------------------------------------------- update

    void Update()
    {
        if (!IsOpen) return;
        float dt = Time.unscaledDeltaTime;
        age += dt;
        fade.alpha = Mathf.Clamp01(age * 6f);
        float settle = 1f - Mathf.Pow(1f - Mathf.Clamp01(age * 3.2f), 3f);
        folder.anchoredPosition = new Vector2(0f, -46f * (1f - settle));
        // On a screen that isn't 16:9 the whole folder still has to be in view.
        folder.localScale = Vector3.one * Mathf.Min(1f, canvas.rect.width / 1920f, canvas.rect.height / 1080f);
        if (turning != null) AnimateTurn(dt);
        else Uncover(dt);
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].Out = Mathf.MoveTowards(tabs[i].Out, i == (int)subject ? 1f : 0f, dt * 6f);
            var p = tabs[i].Rect.anchoredPosition;
            p.x = TabX + 14f * tabs[i].Out;
            tabs[i].Rect.anchoredPosition = p;
        }
        if (Time.frameCount != openedFrame) HandleInput();
    }

    void HandleInput()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.fKey.wasPressedThisFrame) { Close(); return; }
            if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) Turn(1);
            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) Turn(-1);
            if (keyboard.eKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame) Pick(((int)subject + 1) % SubjectCatalog.SubjectCount);
            if (keyboard.qKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame) Pick(((int)subject + SubjectCatalog.SubjectCount - 1) % SubjectCatalog.SubjectCount);
        }
        if (mouse == null) return;
        var pointer = mouse.position.ReadValue();
        if (FacilityUi.PointerCaptured(pointer)) return;
        bool over = closeRow.Contains(pointer);
        closeRow.Paint(over);
        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f && turning == null) Turn(wheel < 0f ? 1 : -1);
        if (!mouse.leftButton.wasPressedThisFrame) return;
        if (over) { Close(); return; }
        for (int i = 0; i < tabs.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(tabs[i].Rect, pointer, null)) { Pick(i); return; }
        if (shown == null || turning != null) return;
        // The outer half of a page turns it.
        if (Outer(shown.Right, pointer, 1)) Turn(1);
        else if (Outer(shown.Left, pointer, -1)) Turn(-1);
    }

    static bool Outer(RectTransform sheet, Vector2 pointer, int side)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet, pointer, null, out var p) || !sheet.rect.Contains(p)) return false;
        return side > 0 ? p.x > sheet.rect.center.x : p.x < sheet.rect.center.x;
    }

    void Pick(int who)
    {
        if (who == (int)subject) return;
        FinishTurn();
        fresh.Clear();
        Show((SubjectId)who, FirstNew((SubjectId)who));
        UiSounds.Page();
    }

    int Pages => SubjectCatalog.Cleared(subject) ? Spreads : 1;

    void Turn(int direction)
    {
        FinishTurn();
        int to = page + direction;
        if (to < 0 || to >= Pages) return;
        turning = shown;
        turn = direction;
        turned = 0f;
        page = to;
        shown = BuildSpread(subject, to);
        uncovering.Clear();
        // The new pages lie under the leaf that goes over; its other side is the new page nearest to it.
        shown.Left.SetAsFirstSibling();
        shown.Right.SetAsFirstSibling();
        (direction > 0 ? shown.Left : shown.Right).SetAsLastSibling();
        AnimateTurn(0f);
        Repaint();
        UiSounds.Page();
    }

    void AnimateTurn(float dt)
    {
        turned += dt / 0.42f;
        float t = Mathf.Clamp01(turned);
        t = t * t * (3f - 2f * t);
        var leaf = turn > 0 ? turning.Right : turning.Left;
        var leafShade = turn > 0 ? turning.RightShade : turning.LeftShade;
        var back = turn > 0 ? shown.Left : shown.Right;
        var backShade = turn > 0 ? shown.LeftShade : shown.RightShade;
        float down = Mathf.Cos(Mathf.PI * Mathf.Min(t, 0.5f)), up = -Mathf.Cos(Mathf.PI * Mathf.Max(t, 0.5f));
        leaf.localScale = new Vector3(Mathf.Max(0.001f, down), 1f + 0.03f * Mathf.Sin(Mathf.PI * t), 1f);
        back.localScale = new Vector3(Mathf.Max(0.001f, up), 1f + 0.03f * Mathf.Sin(Mathf.PI * t), 1f);
        leafShade.color = new Color(0f, 0f, 0f, 0.55f * (1f - down));
        backShade.color = new Color(0f, 0f, 0f, 0.55f * (1f - up));
        if (turned >= 1f) FinishTurn();
    }

    void FinishTurn()
    {
        if (turning == null) return;
        Drop(turning);
        turning = null;
        shown.Left.localScale = shown.Right.localScale = Vector3.one;
        shown.LeftShade.color = shown.RightShade.color = Color.clear;
        Settled();
    }

    static void Drop(Spread s)
    {
        s.Left.gameObject.SetActive(false);
        s.Right.gameObject.SetActive(false);
        Destroy(s.Left.gameObject);
        Destroy(s.Right.gameObject);
    }

    /// <summary>Takes the bar off one new fragment after another, a few letters at a time.</summary>
    void Uncover(float dt)
    {
        if (uncovering.Count == 0) return;
        if (waiting > 0f) { waiting -= dt; return; }
        var f = uncovering[0];
        uncovered += dt / Mathf.Clamp(f.Text.Length * 0.02f, 0.35f, 1.2f);
        keyIn -= dt;
        if (keyIn <= 0f) { keyIn = Random.Range(0.05f, 0.09f); UiSounds.Key(); }
        if (uncovered >= 1f)
        {
            uncovering.RemoveAt(0);
            uncovered = 0f;
            waiting = 0.12f;
            fresh.Add(f.Key);
            ownChange = true;
            ScpArchive.MarkRead(subject, new[] { f });
            ownChange = false;
            PaintTabs();
        }
        foreach (var (text, section, after) in shown.Sections)
            if (section.Fragments.Contains(f)) text.text = Rich(section) + after;
    }

    // ---------------------------------------------------------------- text under bars

    static string Bar(string text) => TextBars.Bar(text, BarHex);
    static string Marked(string text) => TextBars.Marker(text, MarkerHex);

    /// <summary>A section as it stands: what is declassified, what is new, and bars over the rest.</summary>
    string Rich(FileSection section, bool withheld = false)
    {
        var sb = new StringBuilder();
        foreach (var (plain, f) in section.Runs)
        {
            if (f == null) { sb.Append(withheld ? Bar(plain) : plain); continue; }
            if (withheld || !ScpArchive.Declassified(subject, f)) sb.Append(Bar(f.Text));
            else if (uncovering.Count > 0 && uncovering[0] == f && uncovered > 0f)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(uncovered * f.Text.Length), 0, f.Text.Length);
                sb.Append(Marked(f.Text.Substring(0, n)));
                if (n < f.Text.Length) sb.Append(Bar(f.Text.Substring(n)));
            }
            else if (uncovering.Contains(f) || ScpArchive.Unread(subject, f)) sb.Append(Bar(f.Text));
            else sb.Append(fresh.Contains(f.Key) ? Marked(f.Text) : f.Text);
        }
        return sb.ToString();
    }

    void Repaint()
    {
        foreach (var (text, section, after) in shown.Sections) text.text = Rich(section) + after;
        PaintTabs();
        bool cleared = SubjectCatalog.Cleared(subject);
        var s = SubjectCatalog.Of(subject);
        cardText.text = !cleared
            ? $"<size=150%>{Loc.T("FILE")}</size>\n{Loc.T("WITHHELD")}"
            : $"<size=88%>SCP-{s.Code}</size>\n<size=230%>{ScpArchive.Percent(subject)}%</size>\n<size=82%>{Loc.T("OF THE FILE IS OPEN")}\n\n{Loc.T("FRAGMENTS")}\n{Loc.F("{0} OF {1}", ScpArchive.Count(subject), ScpFile.Of(subject).Fragments.Count)}" +
              $"\n\n{Loc.T("EMOTIONS")}\n{Loc.F("{0} OF {1}", ScpArchive.ConfirmedCount(subject), EmotionCatalog.Count)}</size>";
        closeRow.Text = $"[ESC]  {Loc.T("CLOSE")}";
        // As wide as the word is in this language.
        closeRow.Rect.sizeDelta = new Vector2(Mathf.Max(186f, closeRow.Label.GetPreferredValues("> " + closeRow.Text, 999f, 99f).x + 48f), closeRow.Rect.sizeDelta.y);
        closeRow.Label.rectTransform.sizeDelta = new Vector2(closeRow.Rect.sizeDelta.x - 48f, closeRow.Label.rectTransform.sizeDelta.y);
        string dim = FacilityUi.DimHex;
        navigation.text = Pages == 1 ? $"<color={dim}>[Q E]  {Loc.T("OTHER FILES")}</color>"
            : $"<color={(page > 0 ? FacilityUi.GreenHex : "#2E4636")}><  [A]</color>   <color={dim}>{Loc.F("PAGES {0} OF {1}", $"</color>{page * 2 + 1}-{page * 2 + 2}<color={dim}>", Spreads * 2)}</color>   <color={(page < Pages - 1 ? FacilityUi.GreenHex : "#2E4636")}>[D]  ></color>";
    }

    void PaintTabs()
    {
        for (int i = 0; i < tabs.Count; i++)
        {
            var id = (SubjectId)i;
            bool cleared = SubjectCatalog.Cleared(id), here = id == subject;
            tabs[i].Back.color = here ? new Color(0.93f, 0.80f, 0.56f) : new Color(0.56f, 0.455f, 0.30f);
            tabs[i].Code.text = cleared ? SubjectCatalog.Of(id).Code : Bar("000");
            int unread = cleared ? ScpArchive.UnreadCount(id) : 0;
            tabs[i].Percent.text = !cleared ? Loc.T("WITHHELD") : Loc.F("{0}% OPEN", ScpArchive.Percent(id)) + (unread > 0 ? "\n" + TextBars.Marker(Loc.F("{0} NEW", unread), "#FFB01F88") : "");
        }
    }

    // ---------------------------------------------------------------- the desk

    const float TabX = 1670f;

    void Build()
    {
        theme = Resources.Load<ScpFileTheme>("ScpFileTheme");
        if (theme == null)
        {
            Debug.LogWarning("No SCP file theme; run Tools > Experiments > Build SCP File. The file is shown on plain sheets.");
            theme = ScriptableObject.CreateInstance<ScpFileTheme>();
        }
        canvas = FacilityUi.Canvas("ScpFile", 110);
        fade = canvas.gameObject.AddComponent<CanvasGroup>();
        var desk = Picture(canvas, "Desk", theme.desk, 0, 0, 10, 10, theme.desk != null ? Color.white : new Color(0.03f, 0.04f, 0.035f));
        FacilityUi.Stretch(desk.rectTransform);

        folder = new GameObject("Folder", typeof(RectTransform)).GetComponent<RectTransform>();
        folder.SetParent(canvas, false);
        folder.gameObject.layer = 5;
        folder.anchorMin = folder.anchorMax = folder.pivot = new Vector2(0.5f, 0.5f);
        folder.sizeDelta = new Vector2(1920f, 1080f);

        for (int i = 0; i < SubjectCatalog.SubjectCount; i++)
        {
            var tab = new Tab { Back = Picture(folder, "Tab", theme.tab, TabX, 74 + i * 224, 176, 208, Color.white) };
            tab.Rect = tab.Back.rectTransform;
            if (i % 2 == 1) tab.Back.uvRect = new Rect(0f, 1f, 1f, -1f);
            tab.Code = Type(tab.Rect, "Code", 14, 50, 140, 60, 46, Ink, TextAlignmentOptions.Center, Heavy);
            tab.Percent = Type(tab.Rect, "Percent", 8, 112, 152, 60, 17, Ink, TextAlignmentOptions.Top, Typewriter);
            Fit(tab.Percent, 11f);
            tabs.Add(tab);
        }
        Shadow(folder, Spine - PageW - 44, 10, PageW * 2 + 88, 1030, 60, 0.75f);
        Picture(folder, "Card", theme.folder, Spine - PageW - 34, 14, PageW * 2 + 68, 1020, theme.folder != null ? Color.white : new Color(0.62f, 0.49f, 0.3f));
        // The fold down the middle of it.
        Box(folder, "Fold", Spine - 1.5f, 16, 3, 1016, new Color(0.12f, 0.08f, 0.03f, 0.6f));
        stage = new GameObject("Pages", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(stage, folder, 0, 0, 1920, 1080);

        // How far the file is, on a card taped to the desk.
        var card = new GameObject("Progress", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(card, folder, 24, 150, 186, 322);
        card.localRotation = Quaternion.Euler(0f, 0f, 2.2f);
        Shadow(card, -16, -10, 218, 354, 34, 0.7f);
        var sheet = Picture(card, "Sheet", Paper(2), 0, 0, 186, 322, Color.white);
        sheet.uvRect = new Rect(0.2f, 0.3f, 0.5f, 0.6f);
        Picture(card, "Tape", theme.tape, 40, -20, 108, 36, new Color(1f, 1f, 1f, 0.9f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);
        cardText = Type(card, "Text", 10, 34, 166, 276, 21, Ink, TextAlignmentOptions.Top, Typewriter);
        cardText.lineSpacing = -6f;
        Fit(cardText, 14f);

        navigation = FacilityUi.Text(folder, "Navigation", 480, 1042, 960, 32, 26, TextAlignmentOptions.Center);
        closeRow = FacilityUi.MakeRow(folder, "Row_Close", 24, 1012, 186, 44, 26, "");
        canvas.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- pages

    Spread BuildSpread(SubjectId who, int which)
    {
        subject = who;
        var s = new Spread();
        s.Left = Sheet(true, which * 2, out s.LeftShade);
        s.Right = Sheet(false, which * 2 + 1, out s.RightShade);
        if (!SubjectCatalog.Cleared(who)) { Withheld(s); Finish(s); return s; }
        switch (which)
        {
            case 0: Cover(s); About(s); break;
            case 1:
                Header(s.Left); Header(s.Right);
                Log(s, s.Left, Protocol.Thermal, 104); Log(s, s.Left, Protocol.Phonetic, 520);
                Log(s, s.Right, Protocol.Radiological, 104); Log(s, s.Right, Protocol.Chemical, 520);
                break;
            default: Emotions(s.Left); Combinations(s); break;
        }
        Footer(s.Left, which * 2 + 1);
        Footer(s.Right, which * 2 + 2);
        Finish(s);
        return s;
    }

    /// <summary>The print is worn through to the paper here and there, and the shade of a turning leaf lies over all of it.</summary>
    void Finish(Spread s)
    {
        foreach (var sheet in new[] { s.Left, s.Right })
        {
            if (theme.wear == null) continue;
            var wear = Picture(sheet, "Wear", theme.wear, 8, 8, PageW - 16, PageH - 16, new Color(0.89f, 0.845f, 0.735f, 0.42f));
            if (sheet == s.Right) wear.uvRect = new Rect(1f, 1f, -1f, -1f);
        }
        // Photographs lie on the sheet: its creases don't run over them.
        foreach (var print in prints) print.SetAsLastSibling();
        prints.Clear();
        s.LeftShade.transform.SetAsLastSibling();
        s.RightShade.transform.SetAsLastSibling();
    }

    RectTransform Sheet(bool left, int number, out RawImage shade)
    {
        var rt = new GameObject(left ? "Left" : "Right", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(stage, false);
        rt.gameObject.layer = 5;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        // Hinged at the spine, and never quite straight.
        rt.pivot = new Vector2(left ? 1f : 0f, 0.5f);
        rt.sizeDelta = new Vector2(PageW, PageH);
        rt.anchoredPosition = new Vector2(Spine + (left ? -Gutter : Gutter), -(PageTop + PageH * 0.5f));
        rt.localRotation = Quaternion.Euler(0f, 0f, (left ? 0.35f : -0.25f) * (number % 4 < 2 ? 1f : -1f));
        Shadow(rt, -14, -8, PageW + 30, PageH + 26, 30, 0.5f);
        Picture(rt, "Paper", Paper(number % 3), 0, 0, PageW, PageH, theme.papers.Length > 0 ? Color.white : Pale);
        // The curve of the page into the fold.
        for (int i = 0; i < 4; i++)
            Box(rt, "Gutter", left ? PageW - 10 - i * 12 : 0, 3, 10 + i * 12, PageH - 6, new Color(0.10f, 0.06f, 0.02f, 0.05f));
        Picture(rt, "Watermark", theme.emblem, PageW / 2 - 220, PageH / 2 - 200, 440, 440, new Color(Ink.r, Ink.g, Ink.b, 0.035f));
        shade = Box(rt, "Shade", 0, 0, PageW, PageH, Color.clear);
        return rt;
    }

    void Header(RectTransform sheet)
    {
        var s = SubjectCatalog.Of(subject);
        Picture(sheet, "Emblem", theme.emblem, Margin, 34, 48, 48, Ink);
        Type(sheet, "Org", Margin + 58, 34, 300, 28, 22, Ink, TextAlignmentOptions.TopLeft, Heavy).text = Loc.T("SCP FOUNDATION");
        Type(sheet, "Motto", Margin + 58, 66, 300, 20, 13, InkSoft, TextAlignmentOptions.TopLeft, Typewriter).text = Loc.T("SECURE. CONTAIN. PROTECT.");
        var id = Type(sheet, "Item", Margin + 280, 38, Width - 280, 48, 16, Ink, TextAlignmentOptions.TopRight, Typewriter);
        id.text = Loc.F("ITEM #: {0}\nOBJECT CLASS: {1}", s.Designation, s.ObjectClass);
        Box(sheet, "Rule", Margin, 90, Width, 2, Ink);
    }

    void Footer(RectTransform sheet, int number)
    {
        Box(sheet, "Rule", Margin, 934, Width, 1, InkSoft);
        Type(sheet, "Confidential", Margin, 940, Width - 60, 18, 11.5f, InkSoft, TextAlignmentOptions.TopLeft, Typewriter).text = Loc.T("CONFIDENTIAL! UNAUTHORIZED READERS WILL BE GIVEN AMNESTICS.");
        Type(sheet, "Page", Margin + Width - 80, 940, 80, 18, 11.5f, InkSoft, TextAlignmentOptions.TopRight, Typewriter).text = $"{number} / {Spreads * 2}";
    }

    /// <summary>A black band with a heading in it, and something at its right end.</summary>
    void Band(RectTransform sheet, float y, string heading, string right)
    {
        var band = Box(sheet, "Band", Margin, y, Width, 30, Plate).rectTransform;
        Type(band, "Heading", 12, 0, Width - 24, 30, 17, Pale, TextAlignmentOptions.Left, Heavy).text = heading;
        Type(band, "Right", 12, 0, Width - 24, 30, 15, Pale, TextAlignmentOptions.Right, Typewriter).text = right;
    }

    // ------------------------------------------------ page 1

    void Cover(Spread spread)
    {
        var sheet = spread.Left;
        var s = SubjectCatalog.Of(subject);
        var file = ScpFile.Of(subject);
        Letterhead(sheet, s.Code);

        // The plate.
        var plate = Box(sheet, "Plate", Margin, 122, Width, 172, Plate).rectTransform;
        Type(plate, "Item", 22, 14, 200, 20, 14, new Color(Pale.r, Pale.g, Pale.b, 0.7f), TextAlignmentOptions.TopLeft, Typewriter).text = Loc.T("ITEM #");
        Type(plate, "Number", 18, 30, 370, 130, 100, Pale, TextAlignmentOptions.Left, Heavy).text = s.Designation;
        var danger = s.ObjectClass == "KETER" ? new Color(0.70f, 0.10f, 0.07f) : new Color(0.80f, 0.55f, 0.10f);
        var badge = Box(plate, "Class", Width - 176, 22, 154, 128, danger).rectTransform;
        Box(badge, "Inner", 5, 5, 144, 118, Plate);
        Say(badge, "Label", 8, 16, 138, 20, 13, Pale, TextAlignmentOptions.Top, Typewriter, Loc.T("OBJECT CLASS"));
        Type(badge, "Word", 6, 38, 142, 56, 42, Color.Lerp(danger, Color.white, 0.25f), TextAlignmentOptions.Center, Heavy).text = s.ObjectClass;
        Say(badge, "Level", 8, 95, 138, 20, 12, Pale, TextAlignmentOptions.Top, Typewriter, Loc.F("CLEARANCE {0}", 4));

        Facts(spread, sheet, file.Section(ScpFile.Cover), 308, false);
        Warning(spread, sheet, file.Section(ScpFile.Warning), 494, false);
        Record(sheet, 700);

        bool done = ScpArchive.Percent(subject) >= 100;
        if (done) Stamped(sheet, Loc.Picture("Stamp_Researched", theme.researched), 452, 640, 340, 80, GreenInk, 9f);
        else Stamped(sheet, Loc.Picture("Stamp_Classified", theme.classified), 492, 656, 288, 76, RedInk, 9f);
    }

    void Letterhead(RectTransform sheet, string code)
    {
        Picture(sheet, "Emblem", theme.emblem, Margin, 34, 72, 72, Ink);
        Type(sheet, "Org", Margin + 86, 32, 360, 42, 35, Ink, TextAlignmentOptions.TopLeft, Heavy).text = Loc.T("SCP FOUNDATION");
        Say(sheet, "Motto", Margin + 87, 82, 325, 24, 16, Ink, TextAlignmentOptions.TopLeft, Typewriter, Loc.T("SECURE. CONTAIN. PROTECT."));
        Picture(sheet, "Barcode", theme.barcode, Margin + Width - 158, 40, 158, 40, Ink);
        Type(sheet, "Code", Margin + Width - 158, 84, 158, 18, 12, Ink, TextAlignmentOptions.Top, Typewriter).text = $"SITE-19  /  {code}  /  RAISA";
    }

    /// <summary>The table of facts: a label and a value to a row.</summary>
    void Facts(Spread spread, RectTransform sheet, FileSection section, float y, bool withheld)
    {
        const float row = 43f, label = 134f;
        // The section is one text of "LABEL|value" lines: each row gets its own fragment.
        int i = 0;
        string head = null;
        foreach (var (plain, f) in section.Runs)
        {
            if (f == null) { head = plain.Trim('\n', '|'); continue; }
            float at = y + i * row;
            Box(sheet, "Line", Margin, at, Width, i == 0 ? 2 : 1, i == 0 ? Ink : InkSoft);
            Say(sheet, "Label", Margin + 4, at, label - 18, row, 15, Ink, TextAlignmentOptions.Left, Heavy, withheld ? Bar(head) : head);
            var one = new FileSection { Key = section.Key };
            one.Runs.Add((null, f));
            one.Fragments.Add(f);
            var value = Type(sheet, "Value", Margin + label, at, Width - label, row, 19f, Ink, TextAlignmentOptions.Left, Typewriter);
            Fit(value, 12f);
            value.text = Rich(one, withheld);
            if (!withheld) spread.Sections.Add((value, one, ""));
            i++;
        }
        Box(sheet, "Line", Margin, y + i * row, Width, 2, Ink);
        Box(sheet, "Column", Margin + label - 10, y, 1, i * row, InkSoft);
    }

    void Warning(Spread spread, RectTransform sheet, FileSection section, float y, bool withheld)
    {
        const float h = 188f;
        Box(sheet, "Panel", Margin + 15, y + 15, Width - 30, h - 30, new Color(0.96f, 0.74f, 0.22f, 0.30f));
        // Warning tape, stuck down on all four sides: the long strips over the short ones.
        Strip(sheet, Margin + 8.5f, y + h / 2f, h - 6, 17, 90f);
        Strip(sheet, Margin + Width - 8.5f, y + h / 2f, h - 6, 17, 90f);
        Strip(sheet, Margin + Width / 2f, y + 8.5f, Width + 6, 17, 0.12f);
        Strip(sheet, Margin + Width / 2f, y + h - 8.5f, Width + 4, 17, -0.15f);
        var frame = Box(sheet, "Frame", Margin + 15, y + 15, Width - 30, 2, Ink);
        Box(sheet, "Frame", Margin + 15, y + h - 17, Width - 30, 2, Ink);
        Box(sheet, "Frame", Margin + 15, y + 15, 2, h - 30, Ink);
        Box(sheet, "Frame", Margin + Width - 17, y + 15, 2, h - 30, Ink);
        Type(sheet, "Warning", Margin + 15, y + 17, Width - 30, 40, 31, Ink, TextAlignmentOptions.Center, Heavy).text = Loc.T("WARNING");
        var text = Type(sheet, "Text", Margin + 32, y + 58, Width - 64, h - 82, 19f, Ink, TextAlignmentOptions.Top, Typewriter);
        text.textWrappingMode = TextWrappingModes.Normal;
        Fit(text, 12f);
        text.text = Rich(section, withheld);
        if (!withheld) spread.Sections.Add((text, section, ""));
    }

    /// <summary>How much of each part of the file is open.</summary>
    void Record(RectTransform sheet, float y)
    {
        Band(sheet, y, Loc.T("RECORD OF DECLASSIFICATION"), "");
        var file = ScpFile.Of(subject);
        Type(sheet, "Percent", Margin, y + 40, 176, 84, 76, Ink, TextAlignmentOptions.Left, Heavy).text = $"{ScpArchive.Percent(subject)}%";
        Type(sheet, "Open", Margin + 2, y + 128, 176, 60, 14, Ink, TextAlignmentOptions.TopLeft, Typewriter).text =
            Loc.F("OPEN AFTER\n{0} SESSIONS", SubjectCatalog.Protocols.Sum(p => ResearchProgress.Sessions(subject, p.Id)));
        float x = Margin + 188, w = Width - 188;
        var general = file.Fragments.Where(f => f.Section.Protocol == null).ToList();
        Line(0, Loc.T("GENERAL FILE"), general.Count(f => ScpArchive.Declassified(subject, f)) / (float)general.Count);
        for (int i = 0; i < SubjectCatalog.ProtocolCount; i++)
        {
            var p = (Protocol)i;
            Line(i + 1, SubjectCatalog.Cleared(p) ? Loc.F("{0} TESTS", Loc.T(SubjectCatalog.Of(p).Short)) : Bar("RESTRICTED"), ScpArchive.LogProgress(subject, p));
        }
        Line(5, Loc.T("EMOTIONS"), ScpArchive.ConfirmedCount(subject) / (float)EmotionCatalog.Count);

        void Line(int i, string label, float t)
        {
            float at = y + 42 + i * 28.5f;
            Say(sheet, "Part", x, at, 166, 24, 14.5f, Ink, TextAlignmentOptions.Left, Typewriter, label);
            // Ten boxes, filled in by hand.
            const int boxes = 12;
            float side = 14f, step = (w - 172) / boxes;
            for (int k = 0; k < boxes; k++)
            {
                float bx = x + 172 + k * step;
                Box(sheet, "Box", bx, at + 5, side, side, InkSoft);
                Box(sheet, "Empty", bx + 1.5f, at + 6.5f, side - 3, side - 3, new Color(0.90f, 0.86f, 0.75f));
                if (t * boxes >= k + 0.999f || t > 0f && k == 0) Box(sheet, "Full", bx + 1.5f, at + 6.5f, side - 3, side - 3, Ink);
            }
        }
    }

    /// <summary>A length of warning tape, by its middle.</summary>
    void Strip(RectTransform sheet, float cx, float cy, float length, float wide, float angle)
    {
        var strip = Picture(sheet, "Hazard tape", theme.hazard, cx, cy, length, wide, theme.hazard != null ? Color.white : new Color(0.80f, 0.60f, 0.10f));
        if (theme.hazard != null) strip.uvRect = new Rect(cx * 0.013f % 1f, 0f, length / (wide * theme.hazard.width / theme.hazard.height), 1f);
        strip.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        strip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // ------------------------------------------------ page 2

    void About(Spread spread)
    {
        var sheet = spread.Right;
        var file = ScpFile.Of(subject);
        Header(sheet);
        Heading(sheet, Loc.T("SPECIAL CONTAINMENT PROCEDURES:"), 104, Width - 214f - 12f);
        const float photo = 214f;
        var procedures = Prose(sheet, Margin, 134, Width - photo - 26, 372);
        spread.Sections.Add((procedures, file.Section(ScpFile.Procedures), ""));

        var frame = new GameObject("Photograph", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(frame, sheet, Margin + Width - photo + 8, 122, photo, 286);
        frame.localRotation = Quaternion.Euler(0f, 0f, -2.6f);
        Shadow(frame, -12, -8, photo + 26, 312, 26, 0.6f);
        Mount(frame, photo, 286);
        var portrait = (int)subject < theme.portraits.Length ? theme.portraits[(int)subject] : null;
        Picture(frame, "Print", portrait, 9, 9, photo - 18, 238, portrait != null ? Color.white : Plate);
        Say(frame, "Caption", 10, 252, photo - 20, 30, 13, Ink, TextAlignmentOptions.Center, Typewriter, Loc.F("{0}, IN CONTAINMENT", SubjectCatalog.Of(subject).Designation));
        // A quarter of the clip stands above the edge it holds.
        if (theme.paperclip != null) Picture(frame, "Clip", theme.paperclip, 12, -34, 98, 132, Color.white);

        Heading(sheet, Loc.T("DESCRIPTION:"), 520);
        var description = Prose(sheet, Margin, 550, Width, 372);
        spread.Sections.Add((description, file.Section(ScpFile.Description), ""));
    }

    /// <summary>What was laid on the sheets that are being made.</summary>
    readonly List<Transform> prints = new List<Transform>();

    /// <summary>The white card a photograph is printed on.</summary>
    void Mount(RectTransform frame, float w, float h)
    {
        prints.Add(frame);
        var card = Picture(frame, "Border", Paper(2), 0, 0, w, h, theme.papers.Length > 0 ? new Color(0.985f, 1f, 1f) : new Color(0.90f, 0.885f, 0.84f));
        card.uvRect = new Rect(0.25f, 0.35f, w / PageW, h / PageH);
    }

    void Heading(RectTransform sheet, string text, float y, float w = Width) => Say(sheet, "Heading", Margin, y, w, 28, 19, Ink, TextAlignmentOptions.TopLeft, Heavy, text);

    TextMeshProUGUI Prose(RectTransform sheet, float x, float y, float w, float h)
    {
        var t = Type(sheet, "Prose", x, y, w, h, 21f, Ink, TextAlignmentOptions.TopLeft, Typewriter);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.lineSpacing = 9f;
        Fit(t, 12f);
        return t;
    }

    internal static void Fit(TMP_Text t, float smallest)
    {
        t.fontSizeMax = t.fontSize;
        t.fontSizeMin = smallest;
        t.enableAutoSizing = true;
    }

    // ------------------------------------------------ pages 3 and 4

    void Log(Spread spread, RectTransform sheet, Protocol protocol, float y)
    {
        var s = SubjectCatalog.Of(subject);
        var p = SubjectCatalog.Of(protocol);
        bool cleared = SubjectCatalog.Cleared(protocol);
        int sessions = ResearchProgress.Sessions(subject, protocol);
        Band(sheet, y, Loc.F("TEST LOG {0}", $"{s.Code}-{(int)protocol + 1}"), Loc.T(cleared ? p.Name : "PROTOCOL NOT CLEARED"));

        const float still = 196f;
        var frame = new GameObject("Still", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(frame, sheet, Margin - 4, y + 48, still, 164);
        frame.localRotation = Quaternion.Euler(0f, 0f, ((int)protocol % 2 == 0 ? 1.6f : -1.3f));
        Shadow(frame, -9, -6, still + 20, 182, 20, 0.5f);
        Mount(frame, still, 164);
        int index = (int)protocol * SubjectCatalog.SubjectCount + (int)subject;
        var picture = sessions > 0 && index < theme.stills.Length ? theme.stills[index] : null;
        Picture(frame, "Print", picture, 7, 7, still - 14, 137, picture != null ? new Color(0.95f, 0.88f, 0.80f) : Plate);
        if (picture == null) Type(frame, "None", 7, 7, still - 14, 137, 15, new Color(Pale.r, Pale.g, Pale.b, 0.65f), TextAlignmentOptions.Center, Typewriter).text = Loc.T("NO FOOTAGE");
        Type(frame, "Caption", 8, 145, still - 16, 18, 11, Ink, TextAlignmentOptions.Center, Typewriter).text = cleared ? $"{p.Cam}  /  {s.Designation}" : Bar("CAM 00  /  SCP-000");
        Picture(frame, "Tape", theme.tape, still / 2 - 38, -14, 76, 26, new Color(1f, 1f, 1f, 0.85f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3f);

        Say(sheet, "Sessions", Margin, y + 226, still + 6, 90, 14, Ink, TextAlignmentOptions.TopLeft, Typewriter,
            Loc.F("SESSIONS ON FILE: {0}\nLOG OPEN: {1}%", sessions, Mathf.RoundToInt(ScpArchive.LogProgress(subject, protocol) * 100f)) +
            $"\n\n<color={SoftHex}>{(cleared ? Loc.F("Only {0} tests\ndeclassify this log.", Loc.T(p.Short)) : Loc.T("Clear the protocol\nin the research grid."))}</color>");

        var text = Type(sheet, "Text", Margin + still + 18, y + 46, Width - still - 18, 352, 20.5f, Ink, TextAlignmentOptions.TopLeft, Typewriter);
        text.textWrappingMode = TextWrappingModes.Normal;
        text.lineSpacing = 9f;
        Fit(text, 12f);
        var section = ScpFile.Of(subject).Section(ScpFile.Log(protocol));
        text.text = Rich(section, !cleared);
        if (cleared) spread.Sections.Add((text, section, ""));
    }

    // ------------------------------------------------ page 5

    void Emotions(RectTransform sheet)
    {
        var s = SubjectCatalog.Of(subject);
        Header(sheet);
        Band(sheet, 104, Loc.F("ADDENDUM {0}", s.Code + "-E"), Loc.T("EMOTIONAL RESPONSE PROFILE"));
        var intro = Type(sheet, "Intro", Margin, 142, Width, 62, 14.5f, Ink, TextAlignmentOptions.TopLeft, Typewriter);
        intro.textWrappingMode = TextWrappingModes.Normal;
        Fit(intro, 11f);
        intro.text = Loc.T("What the subject can be brought to feel, and what a session is worth for as long as it lasts. Figures are entered once an emotion has been reached often enough, and are better from then on.");

        const float first = 246f, top = 212f, row = 112f;
        var metrics = EmotionCatalog.Metrics;
        float column = (Width - first) / metrics.Length;
        Box(sheet, "Head", Margin, top, Width, 28, Plate);
        Type(sheet, "HeadName", Margin + 12, top, first, 28, 15, Pale, TextAlignmentOptions.Left, Heavy).text = Loc.T("EMOTION");
        for (int m = 0; m < metrics.Length; m++)
            Say(sheet, "HeadMetric", Margin + first + m * column + 4, top, column - 8, 28, 15, Pale, TextAlignmentOptions.Center, Heavy, Loc.T(metrics[m].Name));

        for (int i = 0; i < EmotionCatalog.Count; i++)
        {
            var e = (Emotion)i;
            var r = System.Array.Find(s.Emotions, x => x.Emotion == e);
            bool confirmed = ScpArchive.Confirmed(subject, e);
            int times = ScpArchive.Reached(subject, e);
            float y = top + 28 + i * row;
            if (i % 2 == 1) Box(sheet, "Stripe", Margin, y, Width, row, new Color(0.10f, 0.07f, 0.03f, 0.055f));
            Box(sheet, "Line", Margin, y + row, Width, i == EmotionCatalog.Count - 1 ? 2 : 1, InkSoft);
            Reference(sheet, i < theme.emotions.Length ? theme.emotions[i] : null, Margin + 7, y + 6, i % 2 == 0 ? 1.3f : -1.1f, times > 0);
            Say(sheet, "Name", Margin + 102, y + 14, first - 108, 32, 24, Ink, TextAlignmentOptions.TopLeft, Heavy, Loc.T(EmotionCatalog.Name(e)));
            Say(sheet, "Observed", Margin + 103, y + 48, first - 108, 20, 14, Ink, TextAlignmentOptions.TopLeft, Typewriter,
                confirmed ? Loc.F("OBSERVED {0}", times) : Loc.F("OBSERVED {0} OF {1}", times, Bar("00")));
            if (!confirmed) Tally(sheet, Margin + 103, y + 72, Mathf.Min(times, EmotionCatalog.MostObservations));
            for (int m = 0; m < metrics.Length; m++)
            {
                float x = Margin + first + m * column;
                Box(sheet, "Column", x, y, 1, row, InkSoft);
                var info = metrics[m];
                float before = r.Of(info.Id, false), now = r.Of(info.Id, true);
                if (!confirmed)
                {
                    // Before its figure is entered, whoever has seen it pencils in how it looked: how well it pays, and which way it takes the subject.
                    bool seen = times > 0 && (info.Id == EmotionMetric.Knowledge || info.Id == EmotionMetric.Aggression);
                    Type(sheet, "Hidden", x, y - (seen ? 13f : 0f), column, row, 26, Ink, TextAlignmentOptions.Center, Typewriter).text = Bar("x0.00");
                    if (seen && info.Id == EmotionMetric.Knowledge)
                        Type(sheet, "Pencilled", x, y + 62, column, 34, 34, BlueInk, TextAlignmentOptions.Center, Hand).text = new string('+', EmotionCatalog.Pays(before));
                    else if (seen)
                    {
                        int way = EmotionCatalog.Stirs(before);
                        var arrows = new GameObject("Pencilled", typeof(RectTransform)).AddComponent<InkArrows>();
                        FacilityUi.Place(arrows.rectTransform, sheet, x + 14, y + 68, 20, 24);
                        arrows.color = BlueInk;
                        arrows.raycastTarget = false;
                        arrows.Heads = way;
                        Say(sheet, "Pencilled", x + 38, y + 65, column - 44, 30, 24, BlueInk, TextAlignmentOptions.Left, Hand, Loc.T(way < 0 ? "CALMS" : "STIRS").ToLower());
                    }
                    continue;
                }
                bool good = (now - 1f) * info.Good > 0.001f, bad = (now - 1f) * info.Good < -0.001f;
                Type(sheet, "Figure", x, y + 18, column, 46, 35, good ? GreenInk : bad ? RedInk : Ink, TextAlignmentOptions.Center, Heavy).text = "x" + EmotionCatalog.Figure(now);
                Type(sheet, "Before", x, y + 66, column, 24, 16, InkSoft, TextAlignmentOptions.Center, Typewriter).text = $"<s>x{EmotionCatalog.Figure(before)}</s>";
            }
            if (confirmed) Stamped(sheet, Loc.Picture("Stamp_Confirmed", theme.confirmed), Margin + 186, y + 88, 112, 31, new Color(BlueInk.r, BlueInk.g, BlueInk.b, 0.8f), 4f);
        }
    }

    /// <summary>
    /// The mask that the subject's expression is compared with, as a small print. Hardly to be made
    /// out until the emotion has been seen once.
    /// </summary>
    void Reference(RectTransform sheet, Texture2D mask, float x, float y, float angle, bool seen)
    {
        const float w = 82f, h = 101f;
        var frame = new GameObject("Reference", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(frame, sheet, x, y, w, h);
        frame.localRotation = Quaternion.Euler(0f, 0f, angle);
        Shadow(frame, -6, -4, w + 13, h + 12, 14, 0.5f);
        Mount(frame, w, h);
        Picture(frame, "Print", mask, 4, 4, w - 8, h - 8, mask == null ? Plate : seen ? Color.white : new Color(0.26f, 0.25f, 0.24f));
    }

    /// <summary>Strokes in blue, the fifth across the four before it.</summary>
    void Tally(RectTransform sheet, float x, float y, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float group = i / 5 * 33f;
            float lean = Mathf.Sin(i * 12.9f) * 5f;
            if (i % 5 == 4) Stroke(x + group + 10.5f, y + 9f, 28f, 62f + lean);
            else Stroke(x + group + 2f + i % 5 * 5.8f, y + 9f + Mathf.Sin(i * 7.7f) * 1.2f, 17f, lean);
        }
        void Stroke(float cx, float cy, float length, float angle)
        {
            var line = Box(sheet, "Tally", cx, cy, 2f, length, new Color(BlueInk.r, BlueInk.g, BlueInk.b, 0.9f)).rectTransform;
            line.pivot = new Vector2(0.5f, 0.5f);
            line.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    // ------------------------------------------------ page 6

    void Combinations(Spread spread)
    {
        var sheet = spread.Right;
        var s = SubjectCatalog.Of(subject);
        Header(sheet);
        Band(sheet, 104, Loc.F("ADDENDUM {0}", s.Code + "-F"), Loc.T("WHAT BRINGS THEM ON"));
        const float row = 108f;
        for (int i = 0; i < EmotionCatalog.Count; i++)
        {
            var e = (Emotion)i;
            var r = System.Array.Find(s.Emotions, x => x.Emotion == e);
            float y = 142 + i * row;
            Type(sheet, "Name", Margin, y + 2, 200, 24, 18, Ink, TextAlignmentOptions.TopLeft, Heavy).text = Loc.T(EmotionCatalog.Name(e));
            int known = r.Elicitations.Count(by => ScpArchive.Known(subject, e, by));
            Type(sheet, "Known", Margin, y + 7, Width, 20, 12.5f, InkSoft, TextAlignmentOptions.TopRight, Typewriter).text = Loc.F("{0} OF {1} RECORDED", known, r.Elicitations.Count);
            float at = y + 28f;
            for (int p = 0; p < SubjectCatalog.ProtocolCount; p++)
            {
                var protocol = (Protocol)p;
                bool cleared = SubjectCatalog.Cleared(protocol);
                // Voices are many, and long: they have two lines.
                var ways = r.Elicitations.Where(by => by.Protocol == protocol).ToList();
                float high = protocol == Protocol.Phonetic ? 27f : 16.5f;
                Type(sheet, "Protocol", Margin, at, 96, high, 13.5f, InkSoft, TextAlignmentOptions.Left, Typewriter).text = cleared ? Loc.T(SubjectCatalog.Of(protocol).Short) : Bar("RADIO");
                var line = Type(sheet, "By", Margin + 96, at, Width - 96, high, 14.5f, Ink, TextAlignmentOptions.Left, Typewriter);
                line.textWrappingMode = protocol == Protocol.Phonetic ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                if (protocol == Protocol.Phonetic) line.lineSpacing = -18f;
                Fit(line, 9f);
                line.text = string.Join($" <color={SoftHex}>{Loc.T("or")}</color> ", ways
                    .Select(by => ScpArchive.Known(subject, e, by) ? ScpArchive.Written(subject, e, by) : Bar(by.Written)));
                at += high;
            }
            Box(sheet, "Line", Margin, y + row - 2, Width, 1, InkSoft);
        }
        // What Dr. C. makes of it.
        var note = Type(sheet, "Note", Margin + 6, 806, Width - 20, 112, 29, BlueInk, TextAlignmentOptions.TopLeft, Hand);
        note.textWrappingMode = TextWrappingModes.Normal;
        note.lineSpacing = -14f;
        note.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.6f);
        Fit(note, 20f);
        spread.Sections.Add((note, ScpFile.Of(subject).Section(ScpFile.Note), "  <nobr>- Dr. C.</nobr>"));
    }

    // ------------------------------------------------ no clearance

    void Withheld(Spread spread)
    {
        var s = SubjectCatalog.Of(subject);
        var file = ScpFile.Of(subject);
        var sheet = spread.Left;
        Letterhead(sheet, "000");
        var plate = Box(sheet, "Plate", Margin, 122, Width, 172, Plate).rectTransform;
        Type(plate, "Item", 22, 14, 200, 20, 14, new Color(Pale.r, Pale.g, Pale.b, 0.7f), TextAlignmentOptions.TopLeft, Typewriter).text = Loc.T("ITEM #");
        Type(plate, "Number", 18, 30, 370, 130, 100, Pale, TextAlignmentOptions.Left, Heavy).text = "SCP-" + TextBars.Bar("000", "#EDE6D1");
        Facts(spread, sheet, file.Section(ScpFile.Cover), 308, true);
        Warning(spread, sheet, file.Section(ScpFile.Warning), 494, true);
        Stamped(sheet, Loc.Picture("Stamp_Restricted", theme.restricted), 345, 800, 400, 169, RedInk, 7f);

        sheet = spread.Right;
        Header(sheet);
        // The item number is the header's too: cover it.
        Box(sheet, "Cover", Margin + 300, 34, Width - 300, 48, Plate);
        Heading(sheet, Loc.T("SPECIAL CONTAINMENT PROCEDURES:"), 104);
        Prose(sheet, Margin, 134, Width, 330).text = Rich(file.Section(ScpFile.Procedures), true);
        Heading(sheet, Loc.T("DESCRIPTION:"), 480);
        Prose(sheet, Margin, 510, Width, 340).text = Rich(file.Section(ScpFile.Description), true);
        var node = UpgradeCatalog.Get(s.Clearance);
        bool known = node != null && ResearchProgress.Visible(node);
        var how = Type(sheet, "How", Margin, 866, Width, 56, 16, RedInk, TextAlignmentOptions.Center, Typewriter);
        how.textWrappingMode = TextWrappingModes.Normal;
        how.text = known ? Loc.F("AUTHORIZE \"{0}\" IN THE RESEARCH GRID TO OPEN THIS FILE.", node.Name) : Loc.T("THE CLEARANCE FOR THIS FILE IS ITSELF CLASSIFIED.");
    }

    // ---------------------------------------------------------------- parts

    TMP_FontAsset Typewriter => theme.typewriter != null ? theme.typewriter : FacilityUi.Font;
    TMP_FontAsset Heavy => theme.heavy != null ? theme.heavy : FacilityUi.Font;
    TMP_FontAsset Hand => theme.hand != null ? theme.hand : FacilityUi.Font;
    Texture2D Paper(int i) => theme.papers.Length > 0 ? theme.papers[i % theme.papers.Length] : null;

    internal static TextMeshProUGUI Type(Transform parent, string name, float x, float y, float w, float h, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        var bars = TextBars.Make(parent);
        var t = FacilityUi.Text(parent, name, x, y, w, h, size, align);
        bars.Follow(t);
        t.font = font;
        t.fontSharedMaterial = font.material;
        t.color = color;
        return t;
    }

    /// <summary>A label with only so much room, which not every language gets by with: it is set smaller where it has to be.</summary>
    internal static void Say(Transform parent, string name, float x, float y, float w, float h, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font, string text)
    {
        var t = Type(parent, name, x, y, w, h, size, color, align, font);
        Fit(t, size * 0.6f);
        t.text = text;
    }

    internal static RawImage Picture(Transform parent, string name, Texture texture, float x, float y, float w, float h, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<SoftImage>();
        FacilityUi.Place(image.rectTransform, parent, x, y, w, h);
        image.texture = texture;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static RawImage Box(Transform parent, string name, float x, float y, float w, float h, Color color) =>
        Picture(parent, name, null, x, y, w, h, color);

    /// <summary>A stamp, by its middle, a little askew; nothing without its picture.</summary>
    internal static RawImage Stamped(Transform parent, Texture texture, float cx, float cy, float w, float h, Color ink, float angle)
    {
        if (texture == null) return null;
        if (ink.a >= 1f) ink.a = 0.82f;
        var image = Picture(parent, "Stamp", texture, cx, cy, w, h, ink);
        image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return image;
    }

    Sprite shadow;

    void Shadow(Transform parent, float x, float y, float w, float h, float soft, float strength)
    {
        if (theme.shadow == null) return;
        if (shadow == null)
        {
            float n = theme.shadow.width, border = n * 0.42f;
            shadow = Sprite.Create(theme.shadow, new Rect(0, 0, n, theme.shadow.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }
        var image = FacilityUi.Panel(parent, "Shadow", x, y, w, h, new Color(0f, 0f, 0f, strength), false).GetComponent<Image>();
        image.sprite = shadow;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = theme.shadow.width * 0.42f / soft;
    }
}
