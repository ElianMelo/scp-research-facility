using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The experiment scheduler: a terminal-styled list of test chambers, the research grid and the
/// exit. Mouse hover or the arrow keys select a row, a click or Enter opens it, 1-4 open a chamber
/// directly, R opens the research grid, Esc quits. Chambers whose clearance is not yet authorized
/// in the research grid are classified and refuse to open. Built by Tools → Experiments → Build Main Menu.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string scene;
        public string cam;
        public string chamber;
        public string subject;
        public string nickname;
        public string objectClass;
        public string experiment;
        [TextArea] public string summary;
        public Texture preview;
        public Row row;
    }

    [Serializable]
    public class Row
    {
        public RectTransform rect;
        public Image back;
        public TMP_Text text;
        public string label;
    }

    /// <summary>Set by a run report that asked for the research grid: the menu opens on it.</summary>
    public static bool OpenGridOnLoad;

    static readonly Color Green = new Color(0.72f, 0.97f, 0.76f);
    static readonly Color Dim = new Color(0.42f, 0.66f, 0.48f);
    static readonly Color RowIdle = new Color(0.03f, 0.07f, 0.045f, 0.6f);
    static readonly Color RowSelected = new Color(0.1f, 0.26f, 0.14f, 0.95f);

    [SerializeField] Entry[] entries;
    [SerializeField] Row gridRow;
    [SerializeField] Row quit;
    [SerializeField] RawImage preview;
    [SerializeField] TMP_Text previewOverlay;
    [SerializeField] TMP_Text detail;
    [SerializeField] TMP_Text prompt;
    [SerializeField] TMP_Text clock;
    [SerializeField] TMP_Text footer;
    [SerializeField] RawImage scanlines;

    int selected = -1;
    bool leaving;
    Vector2 lastPointer;
    ResearchGridScreen grid;
    int gridClosedFrame = -1;
    string notice;
    float noticeUntil;

    bool HasGrid => gridRow != null && gridRow.rect != null;
    int GridIndex => HasGrid ? entries.Length : -1;
    int QuitIndex => entries.Length + (HasGrid ? 1 : 0);
    int RowCount => QuitIndex + 1;

    public void Configure(Entry[] chambers, Row researchRow, Row quitRow, RawImage previewImage, TMP_Text overlay, TMP_Text detailText,
        TMP_Text promptText, TMP_Text clockText, TMP_Text footerText, RawImage scanlineImage)
    {
        entries = chambers;
        gridRow = researchRow;
        quit = quitRow;
        preview = previewImage;
        previewOverlay = overlay;
        detail = detailText;
        prompt = promptText;
        clock = clockText;
        footer = footerText;
        scanlines = scanlineImage;
    }

    void Start()
    {
        // Rooms may leave the cursor hidden or locked; the menu needs it.
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        grid = GetComponent<ResearchGridScreen>();
        if (grid == null) grid = gameObject.AddComponent<ResearchGridScreen>();
        grid.Closed += OnGridClosed;
        Select(0);
        if (OpenGridOnLoad)
        {
            OpenGridOnLoad = false;
            OpenGrid();
        }
    }

    void OnDestroy()
    {
        if (grid != null) grid.Closed -= OnGridClosed;
    }

    void OnGridClosed()
    {
        gridClosedFrame = Time.frameCount;
        // Clearances may have changed: repaint the list.
        int keep = selected;
        selected = -1;
        Select(Mathf.Max(0, keep));
    }

    /// <summary>The research-grid node that clears an entry's chamber, or empty.</summary>
    static string Clearance(Entry e)
    {
        int i = Array.IndexOf(ExperimentSceneSwitcher.Scenes, e.scene);
        return i >= 0 ? ExperimentSceneSwitcher.Clearances[i] : "";
    }

    static bool Locked(Entry e) => !ResearchProgress.Has(Clearance(e));

    void Update()
    {
        clock.text = DateTime.Now.ToString("dd/MM/yyyy   HH:mm:ss");
        FacilityUi.ScrollScanlines(scanlines);
        int ready = ResearchProgress.AffordableCount();
        footer.text = $"KNOWLEDGE: <color=#B8F8C2>{FacilityUi.Num(ResearchProgress.Knowledge)}</color>    RUNS: <color=#B8F8C2>{ResearchProgress.Runs}</color>";
        if (HasGrid)
        {
            string badge = ready > 0 ? $"  <size=70%><color={FacilityUi.AmberHex}>{ready} READY</color></size>" : "";
            string label = $"[R]  RESEARCH GRID{badge}";
            if (gridRow.label != label) { gridRow.label = label; Paint(gridRow, selected == GridIndex); }
        }

        if (grid != null && grid.IsOpen) return;
        if (preview != null && preview.texture != null)
        {
            bool locked = selected >= 0 && selected < entries.Length && Locked(entries[selected]);
            preview.color = Color.white * UnityEngine.Random.Range(0.86f, 1f) * (locked ? 0.16f : 1f);
        }

        if (leaving || Time.frameCount == gridClosedFrame) return;
        if (Time.unscaledTime < noticeUntil) prompt.text = notice;
        else
        {
            string caret = FacilityUi.Caret;
            prompt.text = selected == QuitIndex ? $"> PRESS ENTER TO CLOSE THE TERMINAL{caret}"
                : selected == GridIndex ? $"> PRESS ENTER TO OPEN THE RESEARCH GRID{caret}"
                : selected >= 0 && selected < entries.Length && Locked(entries[selected]) ? $"<color={FacilityUi.AmberHex}>> CLEARANCE REQUIRED{caret}</color>"
                : $"> PRESS ENTER TO ESTABLISH LINK{caret}";
        }

        HandlePointer();
        HandleKeyboard();
    }

    void HandlePointer()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var position = mouse.position.ReadValue();
        if (FacilityUi.PointerCaptured(position)) return;
        int hovered = RowAt(position);
        if (position != lastPointer && hovered >= 0) Select(hovered);
        lastPointer = position;
        if (mouse.leftButton.wasPressedThisFrame && hovered >= 0) Activate(hovered);
    }

    void HandleKeyboard()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        int count = RowCount;
        if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Select((selected + 1) % count);
        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Select((selected - 1 + count) % count);
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Activate(selected);
        if (keyboard.escapeKey.wasPressedThisFrame) Activate(QuitIndex);
        if (HasGrid && (keyboard.rKey.wasPressedThisFrame || keyboard.gKey.wasPressedThisFrame)) Activate(GridIndex);
        var digits = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
        for (int i = 0; i < digits.Length && i < entries.Length; i++)
            if (digits[i].wasPressedThisFrame) { Select(i); Activate(i); }
    }

    int RowAt(Vector2 screenPoint)
    {
        for (int i = 0; i < entries.Length; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(entries[i].row.rect, screenPoint, null)) return i;
        if (HasGrid && RectTransformUtility.RectangleContainsScreenPoint(gridRow.rect, screenPoint, null)) return GridIndex;
        if (RectTransformUtility.RectangleContainsScreenPoint(quit.rect, screenPoint, null)) return QuitIndex;
        return -1;
    }

    void Select(int index)
    {
        if (index == selected) return;
        selected = index;
        for (int i = 0; i < entries.Length; i++) Paint(entries[i].row, i == selected, Locked(entries[i]) ? LockedLabel(i) : null);
        if (HasGrid) Paint(gridRow, selected == GridIndex);
        Paint(quit, selected == QuitIndex);
        string dim = ColorUtility.ToHtmlStringRGB(Dim);

        if (selected == QuitIndex)
        {
            preview.texture = null;
            preview.color = Color.black;
            previewOverlay.text = "<color=#FF4A3D>NO SIGNAL</color>";
            detail.text = $"<color=#{dim}>Archive the session and close the control terminal.</color>";
            return;
        }
        if (selected == GridIndex)
        {
            preview.texture = null;
            preview.color = Color.black;
            int ready = ResearchProgress.AffordableCount();
            previewOverlay.text = $"RESEARCH DIRECTORATE\n<size=80%><color=#{dim}>GRID LINK STANDING BY</color></size>";
            detail.text =
                $"<mspace=0.5em><color=#{dim}>AUTHORIZED </color></mspace>{ResearchProgress.OwnedCount()} / {UpgradeCatalog.Nodes.Count} NODES\n" +
                $"<mspace=0.5em><color=#{dim}>READY      </color></mspace>{(ready > 0 ? $"<color={FacilityUi.AmberHex}>{ready}</color>" : "0")}\n" +
                $"<mspace=0.5em><color=#{dim}>KNOWLEDGE  </color></mspace>{FacilityUi.Num(ResearchProgress.Knowledge)}\n\n" +
                $"<color=#{dim}>Spend the knowledge your runs earn: fit new desk tools, extend the power cells, open new chambers.</color>";
            return;
        }

        var e = entries[selected];
        preview.texture = e.preview;
        if (Locked(e))
        {
            var node = UpgradeCatalog.Get(Clearance(e));
            bool known = node != null && ResearchProgress.Visible(node);
            previewOverlay.text = $"{e.cam} - <color=#FF4A3D>NO CLEARANCE</color>\n<size=80%><color=#{dim}>FEED RESTRICTED</color></size>";
            detail.text =
                $"<mspace=0.5em><color=#{dim}>SUBJECT    </color></mspace>SCP-███  <color=#{dim}>\"██████████\"</color>\n" +
                $"<mspace=0.5em><color=#{dim}>CLASS      </color></mspace><color=#FF4A3D>CLASSIFIED</color>\n" +
                $"<mspace=0.5em><color=#{dim}>CLEARANCE  </color></mspace>{(known ? $"{node.Title}  <color={FacilityUi.AmberHex}>{FacilityUi.Num(node.Cost(0))} KN</color>" : "[REDACTED]")}\n\n" +
                $"<color=#{dim}>{(known ? "Authorize this chamber's clearance in the research grid to open it." : "Progress further through the research grid to declassify this chamber.")}</color>";
            return;
        }
        previewOverlay.text = $"{e.cam} - {e.chamber}\n<size=80%><color=#{dim}>LIVE FEED</color></size>";
        string classColor = e.objectClass == "KETER" ? "#FF4A3D" : "#FFB347";
        detail.text =
            $"<mspace=0.5em><color=#{dim}>SUBJECT    </color></mspace>{e.subject}  <color=#{dim}>\"{e.nickname}\"</color>\n" +
            $"<mspace=0.5em><color=#{dim}>CLASS      </color></mspace><color={classColor}>{e.objectClass}</color>\n" +
            $"<mspace=0.5em><color=#{dim}>PROTOCOL   </color></mspace>{e.experiment}\n\n" +
            $"<color=#{dim}>{e.summary}</color>";
    }

    string LockedLabel(int i) => $"[{i + 1}]  SCP-███  <size=70%><color=#FF4A3D>CLASSIFIED</color></size>";

    static void Paint(Row row, bool on, string labelOverride = null)
    {
        row.back.color = on ? RowSelected : RowIdle;
        row.text.text = (on ? "<color=#B8F8C2>></color> " : "  ") + (labelOverride ?? row.label);
        row.text.color = on ? Green : Dim;
    }

    void Activate(int index)
    {
        if (leaving || index < 0) return;
        Select(index);
        if (index == GridIndex) { OpenGrid(); return; }
        if (index < entries.Length && Locked(entries[index]))
        {
            var node = UpgradeCatalog.Get(Clearance(entries[index]));
            notice = $"<color=#FF4A3D>> ACCESS DENIED. {(node != null && ResearchProgress.Visible(node) ? $"AUTHORIZE {node.Title} IN THE RESEARCH GRID." : "CLEARANCE NOT ON FILE.")}</color>";
            noticeUntil = Time.unscaledTime + 2.5f;
            UiSounds.Buzz();
            return;
        }
        leaving = true;
        StartCoroutine(index == QuitIndex ? QuitRoutine() : OpenRoutine(entries[index]));
    }

    void OpenGrid()
    {
        if (grid == null) return;
        grid.Open();
    }

    IEnumerator OpenRoutine(Entry entry)
    {
        prompt.text = $"> ESTABLISHING LINK TO {entry.cam}...";
        yield return new WaitForSecondsRealtime(0.6f);
        if (Application.CanStreamedLevelBeLoaded(entry.scene)) SceneManager.LoadScene(entry.scene);
        else
        {
            prompt.text = $"<color=#FF4A3D>> {entry.scene} IS NOT IN THE BUILD SETTINGS.</color>";
            leaving = false;
        }
    }

    IEnumerator QuitRoutine()
    {
        prompt.text = "> TERMINAL CLOSING...";
        yield return new WaitForSecondsRealtime(0.4f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
