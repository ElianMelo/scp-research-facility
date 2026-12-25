using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A paper of the control room in the operator's hand (PaperSheet): it comes up at the right of the view, beside the
/// chamber's picture, and the run goes on behind it. The view, the legs and the controls stay the operator's: the file
/// can be read while the experiment is watched. The clipboard on the desk and the notice on the wall bring it up
/// (PaperBoard), and the key for the file from anywhere (GameKey.ReadFile); the same key puts either away.
/// Two sheets are under the clip, each with a tab that sticks out at the top: [1] the protocol's, and [2] the subject's,
/// with what each choice at the desk brings out in it. It opens at the one that was read last.
/// </summary>
public class RunPapers : MonoBehaviour
{
    public static RunPapers Current { get; private set; }

    const float Edge = 18f, Lean = -1.1f;
    /// <summary>How far the tabs stick out over the sheet.</summary>
    const float Tabs = 62f;

    static readonly Color TabHere = new Color(0.93f, 0.80f, 0.56f), TabBehind = new Color(0.50f, 0.405f, 0.27f), TabInk = new Color(0.085f, 0.075f, 0.065f);

    /// <summary>The sheet that was read last, in this run or the one before.</summary>
    static PaperKind last;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => last = PaperKind.Protocol;

    ExperimentController room;
    ContainmentInterference threat;
    OperatorInteraction interaction;
    RunController run;
    RectTransform canvas, holder;
    PaperSheet sheet;
    PaperKind kind;
    Sprite shadow;
    bool open;
    float shown, turned = 1f;
    CanvasGroup leaf;
    TMP_Text[] news = new TMP_Text[2];

    /// <summary>What the operator is reading, if anything.</summary>
    public PaperKind? Reading => open ? kind : (PaperKind?)null;

    /// <summary>How far to the right the view is free of paper, in pixels.</summary>
    public static float Free => Current == null || Current.holder == null || !Current.canvas.gameObject.activeSelf ? Screen.width
        : Mathf.Min(Screen.width, Current.holder.position.x - (PaperSheet.Wide + 40f) * Current.holder.lossyScale.x);

    void Awake() => Current = this;

    void Start()
    {
        room = FindFirstObjectByType<ExperimentController>();
        threat = FindFirstObjectByType<ContainmentInterference>();
        interaction = FindFirstObjectByType<OperatorInteraction>();
        run = FindFirstObjectByType<RunController>();
        canvas = FacilityUi.Canvas("RunPapers", 6, transform);
        canvas.gameObject.SetActive(false);
        Loc.Changed += Again;
        GameKeys.Changed += Again;
        ResearchProgress.Changed += Again;
        if (room != null && (ProtocolSheet.KnownCount(room.Protocol) == 0 || !room.Choices.Any(c => Seen(c.Stimulus))))
            room.Screen.Log(Loc.F("On the clipboard: how this is run, and what {0} answers to. [{1}]", room.SubjectId, GameKeys.Name(GameKey.ReadFile)), TerminalScreen.Amber);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        Loc.Changed -= Again;
        GameKeys.Changed -= Again;
        ResearchProgress.Changed -= Again;
        if (shadow != null) Destroy(shadow);
    }

    /// <summary>Another language, other keys, or a control newly fitted: the sheet is typed again.</summary>
    void Again()
    {
        if (sheet != null) Type();
    }

    bool Seen(Stimulus choice)
    {
        var response = EmotionCatalog.Answer(room.Profile, room.Protocol, choice, out var by);
        return by != null && ScpArchive.Known(room.Profile.Id, response.Emotion, by);
    }

    /// <summary>Whether a paper is what is up: the protocol's and the subject's sheets are under one clip.</summary>
    public bool Up(PaperKind which) => open && (kind == PaperKind.Notice) == (which == PaperKind.Notice);

    /// <summary>Brings a paper up, or puts it away if it is the one that is up.</summary>
    public void Toggle(PaperKind which)
    {
        if (Up(which)) { Close(); return; }
        kind = which == PaperKind.Notice ? which : room != null ? last : PaperKind.Protocol;
        open = true;
        shown = 0f;
        turned = 1f;
        Type();
        sheet.Wait(0.5f);
        UiSounds.Page();
    }

    /// <summary>Goes over to the other sheet under the clip.</summary>
    public void Turn(PaperKind to)
    {
        if (!open || kind == PaperKind.Notice || kind == to || room == null) return;
        kind = last = to;
        turned = 0f;
        Type();
        sheet.Wait(0.35f);
        UiSounds.Page();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        UiSounds.Page();
    }

    void Type()
    {
        if (holder != null) Destroy(holder.gameObject);
        holder = new GameObject("Holder", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(canvas, false);
        holder.gameObject.layer = 5;
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1f, 0.5f);
        holder.sizeDelta = new Vector2(PaperSheet.Wide, PaperSheet.Tall);
        var theme = Resources.Load<ScpFileTheme>("ScpFileTheme");
        bool clip = kind != PaperKind.Notice && room != null;
        if (theme != null)
        {
            Shade(theme, -26, -14, PaperSheet.Wide + 58, PaperSheet.Tall + 50);
            if (clip) Tab(theme, kind == PaperKind.Protocol ? PaperKind.Subject : PaperKind.Protocol);
            // The board it is clipped to.
            var back = ScpFileScreen.Picture(holder, "Folder", theme.folder, -13, -13, PaperSheet.Wide + 40, PaperSheet.Tall + 26, new Color(0.62f, 0.55f, 0.46f));
            back.uvRect = new Rect(0.02f, 0.02f, 0.46f, 0.96f);
            if (clip) Tab(theme, kind);
        }
        sheet = new PaperSheet(holder, kind, room != null ? room.Protocol : Protocol.Thermal, threat != null ? threat.Station : null, true, room);
        leaf = sheet.Root.gameObject.AddComponent<CanvasGroup>();
        if (theme != null && theme.paperclip != null && kind == PaperKind.Protocol)
            ScpFileScreen.Picture(holder, "Clip", theme.paperclip, PaperSheet.Wide * 0.5f - 34f, -30, 72, 97, Color.white);
        Pose();
    }

    /// <summary>The tab of one of the two sheets: the one that is read is in front, the other's stands behind the board.</summary>
    void Tab(ScpFileTheme theme, PaperKind which)
    {
        bool here = which == kind;
        int i = which == PaperKind.Subject ? 1 : 0;
        const float wide = PaperSheet.Wide * 0.5f - 14f, tall = 104f;
        float x = 6f + i * (wide + 16f), up = here ? Tabs : Tabs - 8f;
        var tab = new GameObject("Tab", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(tab, holder, x, -up, wide, tall);
        // The picture is of a tab at the side of a folder: it is turned to stand up.
        var back = ScpFileScreen.Picture(tab, "Back", theme.tab, 0, 0, tall, wide, here ? TabHere : TabBehind).rectTransform;
        back.pivot = new Vector2(0.5f, 0.5f);
        back.anchoredPosition = new Vector2(wide * 0.5f, -tall * 0.5f);
        back.localRotation = Quaternion.Euler(0f, 0f, 90f);
        if (i == 1) back.localScale = new Vector3(1f, -1f, 1f);
        var ink = here ? TabInk : new Color(TabInk.r, TabInk.g, TabInk.b, 0.86f);
        string name = which == PaperKind.Subject ? room.SubjectId : Loc.T("PROTOCOL");
        ScpFileScreen.Say(tab, "Name", 18, here ? 10 : 7, wide - 128f, 34, 23, ink, TMPro.TextAlignmentOptions.Left, theme.heavy != null ? theme.heavy : FacilityUi.Font, $"[{i + 1}]  {name}");
        news[i] = ScpFileScreen.Type(tab, "New", wide - 112f, here ? 12 : 9, 96f, 30, 16, ink, TMPro.TextAlignmentOptions.Right, theme.typewriter != null ? theme.typewriter : FacilityUi.Font);
        ScpFileScreen.Fit(news[i], 9f);
        News();
    }

    /// <summary>What each sheet has that hasn't been read yet, on its tab.</summary>
    void News()
    {
        if (room == null) return;
        int findings = 0;
        for (int i = 0; i < ProtocolSheet.Count(room.Protocol); i++) if (ResearchProgress.UnreadFinding(ProtocolSheet.Key(room.Protocol, i))) findings++;
        Mark(news[0], findings);
        Mark(news[1], ScpArchive.UnseenCount(room.Profile.Id, room.Protocol));

        static void Mark(TMP_Text text, int count)
        {
            if (text != null) text.text = count > 0 ? TextBars.Marker(Loc.F("{0} NEW", count), "#FFB01FB0") : "";
        }
    }

    void Shade(ScpFileTheme theme, float x, float y, float w, float h)
    {
        if (theme.shadow == null) return;
        float n = theme.shadow.width, border = n * 0.42f;
        if (shadow == null) shadow = Sprite.Create(theme.shadow, new Rect(0, 0, n, theme.shadow.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        var image = FacilityUi.Panel(holder, "Shadow", x, y, w, h, new Color(0f, 0f, 0f, 0.8f), false).GetComponent<Image>();
        image.sprite = shadow;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = border / 46f;
    }

    /// <summary>Not under the pause screen or a report, nor in an ending.</summary>
    bool Wanted => !FacilityUi.ModalOpen && (interaction == null || !interaction.Locked) && (run == null || !run.Over);

    void Update()
    {
        bool wanted = Wanted;
        if (!wanted && (run != null && run.Over || interaction != null && interaction.Locked)) open = false;
        if (wanted && GameKeys.Pressed(GameKey.ReadFile))
        {
            if (open) Close(); else Toggle(PaperKind.Protocol);
        }
        if (wanted && open && Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) Turn(PaperKind.Protocol);
            else if (Keyboard.current.digit2Key.wasPressedThisFrame) Turn(PaperKind.Subject);
        }
        shown = Mathf.MoveTowards(shown, open ? 1f : 0f, Time.unscaledDeltaTime * 4.2f);
        bool there = shown > 0f && wanted;
        if (canvas.gameObject.activeSelf != there) canvas.gameObject.SetActive(there);
        if (!there) return;
        turned = Mathf.MoveTowards(turned, 1f, Time.unscaledDeltaTime * 4.5f);
        Pose();
        if (kind != PaperKind.Notice) News();
        if (open && shown >= 1f) sheet.Read(Time.deltaTime);
    }

    /// <summary>It slides in from the right and comes to rest a little askew.</summary>
    void Pose()
    {
        float t = 1f - Mathf.Pow(1f - shown, 3f);
        // The tabs need room over the sheet.
        float over = kind == PaperKind.Notice ? 0f : Tabs, scale = Mathf.Min(1f, (canvas.rect.height - 40f) / (PaperSheet.Tall + over), canvas.rect.width * 0.4f / PaperSheet.Wide);
        holder.localScale = Vector3.one * scale;
        holder.anchoredPosition = new Vector2(Mathf.Lerp(PaperSheet.Wide + 120f, -Edge, t), -4f - over * 0.5f * scale);
        holder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-7f, Lean, t));
        // A sheet that was turned up comes down into its place.
        float left = Mathf.Pow(1f - turned, 2f);
        sheet.Root.localRotation = Quaternion.Euler(0f, 0f, 2.6f * left);
        leaf.alpha = Mathf.Clamp01(turned * 2.2f + 0.05f);
    }
}
