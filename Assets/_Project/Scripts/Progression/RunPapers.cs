using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A paper of the control room in the operator's hand (PaperSheet): it comes up at the right of the view, beside the
/// chamber's picture, and the run goes on behind it. The view, the legs and the controls stay the operator's: the file
/// can be read while the experiment is watched. The clipboard on the desk and the notice on the wall bring it up
/// (PaperBoard), and the key for the file from anywhere (GameKey.ReadFile); the same key puts either away.
/// </summary>
public class RunPapers : MonoBehaviour
{
    public static RunPapers Current { get; private set; }

    const float Edge = 18f, Lean = -1.1f;

    ExperimentController room;
    ContainmentInterference threat;
    OperatorInteraction interaction;
    RunController run;
    RectTransform canvas, holder;
    PaperSheet sheet;
    PaperKind kind;
    Sprite shadow;
    bool open;
    float shown;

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
        if (room != null && ProtocolSheet.KnownCount(room.Protocol) == 0)
            room.Screen.Log(Loc.F("The protocol's file is on the clipboard: [{0}].", GameKeys.Name(GameKey.ReadFile)), TerminalScreen.Amber);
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

    /// <summary>Brings a paper up, or puts it away if it is the one that is up.</summary>
    public void Toggle(PaperKind which)
    {
        if (open && kind == which) { Close(); return; }
        kind = which;
        open = true;
        shown = 0f;
        Type();
        sheet.Wait(0.5f);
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
        if (theme != null)
        {
            Shade(theme, -26, -14, PaperSheet.Wide + 58, PaperSheet.Tall + 50);
            // The board it is clipped to.
            var back = ScpFileScreen.Picture(holder, "Folder", theme.folder, -13, -13, PaperSheet.Wide + 40, PaperSheet.Tall + 26, new Color(0.62f, 0.55f, 0.46f));
            back.uvRect = new Rect(0.02f, 0.02f, 0.46f, 0.96f);
        }
        sheet = new PaperSheet(holder, kind, room != null ? room.Protocol : Protocol.Thermal, threat != null ? threat.Station : null, true);
        if (theme != null && theme.paperclip != null && kind == PaperKind.Protocol)
            ScpFileScreen.Picture(holder, "Clip", theme.paperclip, PaperSheet.Wide * 0.5f - 34f, -30, 72, 97, Color.white);
        Pose();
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
        shown = Mathf.MoveTowards(shown, open ? 1f : 0f, Time.unscaledDeltaTime * 4.2f);
        bool there = shown > 0f && wanted;
        if (canvas.gameObject.activeSelf != there) canvas.gameObject.SetActive(there);
        if (!there) return;
        Pose();
        if (open && shown >= 1f) sheet.Read(Time.deltaTime);
    }

    /// <summary>It slides in from the right and comes to rest a little askew.</summary>
    void Pose()
    {
        float t = 1f - Mathf.Pow(1f - shown, 3f);
        holder.localScale = Vector3.one * Mathf.Min(1f, (canvas.rect.height - 44f) / PaperSheet.Tall, canvas.rect.width * 0.4f / PaperSheet.Wide);
        holder.anchoredPosition = new Vector2(Mathf.Lerp(PaperSheet.Wide + 120f, -Edge, t), -4f);
        holder.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-7f, Lean, t));
    }
}
