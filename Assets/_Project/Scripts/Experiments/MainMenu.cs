using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The experiment scheduler: pick a subject and a protocol, in any pairing the research grid has
/// cleared, and open the protocol's chamber with that subject in it (Loadout). A terminal-styled
/// screen: the subject column, the protocol column, the research grid, the SCP files and the exit; a
/// still of the pairing from the chamber's camera, its file, and the cross-test record of sessions
/// archived for every pairing, with how much of each subject's file is open. Mouse hover or the arrow keys move the cursor, left and right switch columns; a
/// click or Enter picks a subject, or picks a protocol and begins; 1-4 begin a protocol with the
/// picked subject, Q and E step through the subjects, R opens the research grid, F the subject's file,
/// Esc quits.
/// Subjects and protocols not yet cleared are classified and can't be picked.
/// Built by Tools → Experiments → Build Main Menu.
/// </summary>
public class MainMenu : MonoBehaviour
{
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
    /// <summary>The protocol picked last, kept while the game runs (the subject is in Loadout).</summary>
    static int lastProtocol = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => lastProtocol = -1;

    static readonly Color Green = new Color(0.72f, 0.97f, 0.76f);
    static readonly Color Dim = new Color(0.42f, 0.66f, 0.48f);
    static readonly Color RowIdle = new Color(0.03f, 0.07f, 0.045f, 0.6f);
    static readonly Color RowPicked = new Color(0.06f, 0.15f, 0.085f, 0.85f);
    static readonly Color RowSelected = new Color(0.1f, 0.26f, 0.14f, 0.95f);
    const string Bright = "#B8F8C2";
    const string Red = "#FF4A3D";

    [Tooltip("One row per subject, by SubjectId.")]
    [SerializeField] Row[] subjectRows;
    [Tooltip("One row per protocol, by Protocol.")]
    [SerializeField] Row[] protocolRows;
    [Tooltip("A still of each pairing from its chamber's camera: protocol × 4 + subject.")]
    [SerializeField] Texture[] previews;
    [SerializeField] Row gridRow;
    [SerializeField] Row filesRow;
    [SerializeField] Row quit;
    [SerializeField] RawImage preview;
    [SerializeField] TMP_Text previewOverlay;
    [SerializeField] TMP_Text detail;
    [SerializeField] TMP_Text prompt;
    [SerializeField] TMP_Text matrix;
    [SerializeField] TMP_Text clock;
    [SerializeField] TMP_Text footer;
    [SerializeField] RawImage scanlines;

    int subject, protocol;
    int focus = -1;
    int column = 1;
    bool leaving;
    Vector2 lastPointer;
    ResearchGridScreen grid;
    ScpFileScreen files;
    int gridClosedFrame = -1;
    string notice;
    float noticeUntil;

    int Subjects => subjectRows.Length;
    int Protocols => protocolRows.Length;
    int GridIndex => Subjects + Protocols;
    int FilesIndex => GridIndex + 1;
    int QuitIndex => GridIndex + 2;
    bool IsSubject(int row) => row >= 0 && row < Subjects;
    bool IsProtocol(int row) => row >= Subjects && row < GridIndex;

    public void Configure(Row[] subjectList, Row[] protocolList, Texture[] pairingStills, Row researchRow, Row scpFilesRow, Row quitRow,
        RawImage previewImage, TMP_Text overlay, TMP_Text detailText, TMP_Text promptText, TMP_Text matrixText,
        TMP_Text clockText, TMP_Text footerText, RawImage scanlineImage)
    {
        subjectRows = subjectList;
        protocolRows = protocolList;
        previews = pairingStills;
        gridRow = researchRow;
        filesRow = scpFilesRow;
        quit = quitRow;
        preview = previewImage;
        previewOverlay = overlay;
        detail = detailText;
        prompt = promptText;
        matrix = matrixText;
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
        files = GetComponent<ScpFileScreen>();
        if (files == null) files = gameObject.AddComponent<ScpFileScreen>();
        files.Closed += OnGridClosed;

        subject = Loadout.Chosen.HasValue ? (int)Loadout.Chosen.Value : 0;
        if (!SubjectCatalog.Cleared((SubjectId)subject)) subject = 0;
        protocol = lastProtocol >= 0 && SubjectCatalog.Cleared((Protocol)lastProtocol) ? lastProtocol : (int)SubjectCatalog.Of((SubjectId)subject).Partner;
        if (!SubjectCatalog.Cleared((Protocol)protocol)) protocol = 0;
        Focus(Subjects + protocol);
        if (OpenGridOnLoad)
        {
            OpenGridOnLoad = false;
            OpenGrid();
        }
    }

    void OnDestroy()
    {
        if (grid != null) grid.Closed -= OnGridClosed;
        if (files != null) files.Closed -= OnGridClosed;
    }

    void OnGridClosed()
    {
        gridClosedFrame = Time.frameCount;
        // Clearances may have changed, and what is new in the files: repaint.
        Repaint();
    }

    void Update()
    {
        clock.text = DateTime.Now.ToString("dd/MM/yyyy   HH:mm:ss");
        FacilityUi.ScrollScanlines(scanlines);
        int ready = ResearchProgress.AffordableCount();
        footer.text = $"KNOWLEDGE: <color={Bright}>{FacilityUi.Num(ResearchProgress.Knowledge)}</color>    RUNS: <color={Bright}>{ResearchProgress.Runs}</color>";
        string badge = ready > 0 ? $"  <size=70%><color={FacilityUi.AmberHex}>{ready} READY</color></size>" : "";
        string label = $"[R]  RESEARCH GRID{badge}";
        if (gridRow.label != label) { gridRow.label = label; Paint(gridRow, focus == GridIndex, false); }
        int unread = 0;
        foreach (var s in SubjectCatalog.Subjects) if (SubjectCatalog.Cleared(s.Id)) unread += ScpArchive.UnreadCount(s.Id);
        string filesLabel = $"[F]  SCP FILES{(unread > 0 ? $"  <size=70%><color={FacilityUi.AmberHex}>{unread} NEW</color></size>" : "")}";
        if (filesRow.label != filesLabel) { filesRow.label = filesLabel; Paint(filesRow, focus == FilesIndex, false); }

        if (grid != null && grid.IsOpen || files != null && files.IsOpen) return;
        if (preview != null && preview.texture != null)
        {
            var (s, p) = Shown();
            bool cleared = SubjectCatalog.Cleared(s) && SubjectCatalog.Cleared(p);
            preview.color = Color.white * UnityEngine.Random.Range(0.86f, 1f) * (cleared ? 1f : 0.16f);
        }

        if (leaving || Time.frameCount == gridClosedFrame) return;
        if (Time.unscaledTime < noticeUntil) prompt.text = notice;
        else prompt.text = Prompt();

        HandlePointer();
        HandleKeyboard();
    }

    string Prompt()
    {
        string caret = FacilityUi.Caret;
        if (focus == QuitIndex) return $"> PRESS ENTER TO CLOSE THE TERMINAL{caret}";
        if (focus == GridIndex) return $"> PRESS ENTER TO OPEN THE RESEARCH GRID{caret}";
        if (focus == FilesIndex) return $"> PRESS ENTER TO READ THE FILE ON {SubjectCatalog.Of((SubjectId)subject).Designation}{caret}";
        if (IsSubject(focus))
            return SubjectCatalog.Cleared((SubjectId)focus) ? $"> PRESS ENTER TO ASSIGN THE SUBJECT{caret}" : $"<color={FacilityUi.AmberHex}>> CLEARANCE REQUIRED{caret}</color>";
        var (s, p) = Shown();
        if (!SubjectCatalog.Cleared(p)) return $"<color={FacilityUi.AmberHex}>> CLEARANCE REQUIRED{caret}</color>";
        return $"> PRESS ENTER TO BEGIN: {SubjectCatalog.Of(s).Designation} / {SubjectCatalog.Of(p).Short}{caret}";
    }

    // ---------------------------------------------------------------- input

    void HandlePointer()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var position = mouse.position.ReadValue();
        if (FacilityUi.PointerCaptured(position)) return;
        int hovered = RowAt(position);
        if (position != lastPointer && hovered >= 0) Focus(hovered);
        lastPointer = position;
        if (mouse.leftButton.wasPressedThisFrame && hovered >= 0) Activate(hovered);
    }

    void HandleKeyboard()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Step(1);
        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Step(-1);
        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) Switch(0);
        if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) Switch(1);
        if (keyboard.qKey.wasPressedThisFrame) CycleSubject(-1);
        if (keyboard.eKey.wasPressedThisFrame) CycleSubject(1);
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Activate(focus);
        if (keyboard.escapeKey.wasPressedThisFrame) Activate(QuitIndex);
        if (keyboard.rKey.wasPressedThisFrame || keyboard.gKey.wasPressedThisFrame) Activate(GridIndex);
        // The file of the subject the cursor is on, picked or not.
        if (keyboard.fKey.wasPressedThisFrame && !leaving) files.Open(Shown().Item1);
        var digits = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
        for (int i = 0; i < digits.Length && i < Protocols; i++)
            if (digits[i].wasPressedThisFrame) { Focus(Subjects + i); Activate(Subjects + i); }
    }

    /// <summary>Up or down: within a column, then what lies under it (the grid or the files) and the exit below both.</summary>
    void Step(int direction)
    {
        int first = column == 0 ? 0 : Subjects, count = column == 0 ? Subjects : Protocols;
        var order = new int[count + 2];
        for (int i = 0; i < count; i++) order[i] = first + i;
        order[count] = column == 0 ? GridIndex : FilesIndex;
        order[count + 1] = QuitIndex;
        int at = Array.IndexOf(order, focus);
        Focus(order[((at < 0 ? 0 : at + direction) + order.Length) % order.Length]);
    }

    /// <summary>Left or right: to the picked row of the other column.</summary>
    void Switch(int to)
    {
        if (focus == GridIndex || focus == FilesIndex) { column = to; Focus(to == 0 ? GridIndex : FilesIndex); return; }
        if (!IsSubject(focus) && !IsProtocol(focus) || column == to) return;
        Focus(to == 0 ? subject : Subjects + protocol);
    }

    void CycleSubject(int direction)
    {
        for (int k = 1; k <= Subjects; k++)
        {
            int s = ((subject + direction * k) % Subjects + Subjects) % Subjects;
            if (!SubjectCatalog.Cleared((SubjectId)s)) continue;
            subject = s;
            UiSounds.Tick();
            Repaint();
            return;
        }
    }

    int RowAt(Vector2 screenPoint)
    {
        for (int i = 0; i < Subjects; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(subjectRows[i].rect, screenPoint, null)) return i;
        for (int i = 0; i < Protocols; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(protocolRows[i].rect, screenPoint, null)) return Subjects + i;
        if (RectTransformUtility.RectangleContainsScreenPoint(gridRow.rect, screenPoint, null)) return GridIndex;
        if (RectTransformUtility.RectangleContainsScreenPoint(filesRow.rect, screenPoint, null)) return FilesIndex;
        if (RectTransformUtility.RectangleContainsScreenPoint(quit.rect, screenPoint, null)) return QuitIndex;
        return -1;
    }

    void Focus(int row)
    {
        if (row == focus) return;
        focus = row;
        if (IsSubject(row)) column = 0;
        else if (IsProtocol(row)) column = 1;
        else if (row != QuitIndex) column = row == GridIndex ? 0 : 1;
        Repaint();
    }

    void Activate(int row)
    {
        if (leaving || row < 0) return;
        Focus(row);
        if (row == GridIndex) { OpenGrid(); return; }
        if (row == FilesIndex) { files.Open((SubjectId)subject); return; }
        if (row == QuitIndex)
        {
            leaving = true;
            StartCoroutine(QuitRoutine());
            return;
        }
        if (IsSubject(row))
        {
            var s = (SubjectId)row;
            if (!SubjectCatalog.Cleared(s)) { Deny(SubjectCatalog.Of(s).Clearance); return; }
            subject = row;
            UiSounds.Tick();
            // Next, the protocol to put it through.
            Focus(Subjects + protocol);
            Repaint();
            return;
        }
        var p = (Protocol)(row - Subjects);
        if (!SubjectCatalog.Cleared(p)) { Deny(SubjectCatalog.Of(p).Clearance); return; }
        protocol = (int)p;
        leaving = true;
        StartCoroutine(OpenRoutine((SubjectId)subject, p));
    }

    void Deny(string clearance)
    {
        var node = UpgradeCatalog.Get(clearance);
        notice = $"<color={Red}>> ACCESS DENIED. {(node != null && ResearchProgress.Visible(node) ? $"AUTHORIZE {node.Title} IN THE RESEARCH GRID." : "CLEARANCE NOT ON FILE.")}</color>";
        noticeUntil = Time.unscaledTime + 2.5f;
        UiSounds.Buzz();
    }

    void OpenGrid()
    {
        if (grid == null) return;
        grid.Open();
    }

    IEnumerator OpenRoutine(SubjectId s, Protocol p)
    {
        var info = SubjectCatalog.Of(p);
        Loadout.Chosen = s;
        lastProtocol = (int)p;
        prompt.text = $"> TRANSFERRING {SubjectCatalog.Of(s).Designation} TO {info.Cam}...";
        yield return new WaitForSecondsRealtime(0.6f);
        if (Application.CanStreamedLevelBeLoaded(info.Scene)) SceneManager.LoadScene(info.Scene);
        else
        {
            prompt.text = $"<color={Red}>> {info.Scene} IS NOT IN THE BUILD SETTINGS.</color>";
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

    // ---------------------------------------------------------------- painting

    /// <summary>The pairing the cursor is on: the hovered subject with the picked protocol, or the reverse.</summary>
    (SubjectId, Protocol) Shown()
    {
        int s = IsSubject(focus) ? focus : subject;
        int p = IsProtocol(focus) ? focus - Subjects : protocol;
        return ((SubjectId)s, (Protocol)p);
    }

    void Repaint()
    {
        for (int i = 0; i < Subjects; i++) Paint(subjectRows[i], focus == i, subject == i, SubjectLabel((SubjectId)i));
        for (int i = 0; i < Protocols; i++) Paint(protocolRows[i], focus == Subjects + i, protocol == i, ProtocolLabel((Protocol)i));
        Paint(gridRow, focus == GridIndex, false);
        Paint(filesRow, focus == FilesIndex, false);
        Paint(quit, focus == QuitIndex, false);
        PaintMatrix();
        PaintPreview();
    }

    static string SubjectLabel(SubjectId id)
    {
        var s = SubjectCatalog.Of(id);
        if (!SubjectCatalog.Cleared(id)) return $"SCP-███  <size=70%><color={Red}>CLASSIFIED</color></size>";
        string color = s.ObjectClass == "KETER" ? Red : FacilityUi.AmberHex;
        return $"{s.Designation}  <size=70%><color={color}>{s.ObjectClass}</color></size>";
    }

    static string ProtocolLabel(Protocol id)
    {
        var p = SubjectCatalog.Of(id);
        string key = $"[{(int)id + 1}]  ";
        if (!SubjectCatalog.Cleared(id)) return $"{key}█████  <size=70%><color={Red}>CLASSIFIED</color></size>";
        return $"{key}{p.Short}  <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Dim)}>{p.Cam}</color></size>";
    }

    static void Paint(Row row, bool focused, bool picked, string labelOverride = null)
    {
        if (labelOverride != null) row.label = labelOverride;
        row.back.color = focused ? RowSelected : picked ? RowPicked : RowIdle;
        string mark = focused ? $"<color={Bright}>></color> " : picked ? $"<color={Bright}>*</color> " : "  ";
        row.text.text = mark + row.label;
        row.text.color = focused || picked ? Green : Dim;
    }

    void PaintPreview()
    {
        string dim = ColorUtility.ToHtmlStringRGB(Dim);
        if (focus == QuitIndex || focus == GridIndex)
        {
            preview.texture = null;
            preview.color = Color.black;
            if (focus == QuitIndex)
            {
                previewOverlay.text = $"<color={Red}>NO SIGNAL</color>";
                detail.text = $"<color=#{dim}>Archive the session and close the control terminal.</color>";
                return;
            }
            int ready = ResearchProgress.AffordableCount();
            previewOverlay.text = $"RESEARCH DIRECTORATE\n<size=80%><color=#{dim}>GRID LINK STANDING BY</color></size>";
            detail.text =
                $"<mspace=0.5em><color=#{dim}>AUTHORIZED </color></mspace>{ResearchProgress.OwnedCount()} / {UpgradeCatalog.Nodes.Count} NODES\n" +
                $"<mspace=0.5em><color=#{dim}>READY      </color></mspace>{(ready > 0 ? $"<color={FacilityUi.AmberHex}>{ready}</color>" : "0")}\n" +
                $"<mspace=0.5em><color=#{dim}>KNOWLEDGE  </color></mspace>{FacilityUi.Num(ResearchProgress.Knowledge)}\n\n" +
                $"<color=#{dim}>Spend the knowledge your runs earn: fit new desk tools, extend the power cells, clear new subjects and chambers.</color>";
            return;
        }

        var (sid, pid) = Shown();
        var s = SubjectCatalog.Of(sid);
        var p = SubjectCatalog.Of(pid);
        if (focus == FilesIndex)
        {
            int still = (int)pid * SubjectCatalog.SubjectCount + (int)sid;
            preview.texture = previews != null && still < previews.Length ? previews[still] : null;
            int waiting = ScpArchive.UnreadCount(sid);
            previewOverlay.text = $"RECORDS AND INFORMATION SECURITY\n<size=80%><color=#{dim}>FILE ON {s.Designation}</color></size>";
            detail.text =
                $"<mspace=0.5em><color=#{dim}>FILE OPEN  </color></mspace>{ScpArchive.Percent(sid)}%  <color=#{dim}>{ScpArchive.Count(sid)} OF {ScpFile.Of(sid).Fragments.Count} FRAGMENTS</color>\n" +
                $"<mspace=0.5em><color=#{dim}>EMOTIONS   </color></mspace>{ScpArchive.ConfirmedCount(sid)} / {EmotionCatalog.Count} CONFIRMED\n" +
                $"<mspace=0.5em><color=#{dim}>UNREAD     </color></mspace>{(waiting > 0 ? $"<color={FacilityUi.AmberHex}>{waiting} NEW</color>" : "0")}\n\n" +
                $"<color=#{dim}>Every experiment declassifies a little more of its subject's file: what it is, what each protocol does to it, and what its emotions are worth.</color>";
            return;
        }
        bool subjectCleared = SubjectCatalog.Cleared(sid), protocolCleared = SubjectCatalog.Cleared(pid);
        int index = (int)pid * SubjectCatalog.SubjectCount + (int)sid;
        preview.texture = previews != null && index < previews.Length ? previews[index] : null;
        if (preview.texture == null) preview.color = Color.black;

        string subjectLine = subjectCleared
            ? $"{s.Designation}  <color=#{dim}>\"{s.Nickname}\"</color>  <color={(s.ObjectClass == "KETER" ? Red : FacilityUi.AmberHex)}>{s.ObjectClass}</color>"
            : $"SCP-███  <color={Red}>CLASSIFIED</color>";
        string protocolLine = protocolCleared ? $"{p.Name}  <color=#{dim}>{p.Cam}</color>" : $"████████  <color={Red}>CLASSIFIED</color>";
        var sb = new StringBuilder();
        sb.AppendLine($"<mspace=0.5em><color=#{dim}>SUBJECT    </color></mspace>{subjectLine}");
        sb.AppendLine($"<mspace=0.5em><color=#{dim}>PROTOCOL   </color></mspace>{protocolLine}");

        if (!subjectCleared || !protocolCleared)
        {
            var node = UpgradeCatalog.Get(!protocolCleared ? p.Clearance : s.Clearance);
            bool known = node != null && ResearchProgress.Visible(node);
            previewOverlay.text = $"{(protocolCleared ? p.Cam : "CAM ██")} - <color={Red}>NO CLEARANCE</color>\n<size=80%><color=#{dim}>FEED RESTRICTED</color></size>";
            sb.AppendLine($"<mspace=0.5em><color=#{dim}>CLEARANCE  </color></mspace>{(known ? $"{node.Title}  <color={FacilityUi.AmberHex}>{FacilityUi.Num(node.Cost(0))} KN</color>" : "[REDACTED]")}");
            sb.Append($"\n<color=#{dim}>{(known ? "Authorize this clearance in the research grid: it clears a subject and its chamber together." : "Progress further through the research grid to declassify it.")}</color>");
            detail.text = sb.ToString();
            return;
        }

        previewOverlay.text = $"{p.Cam} - {p.Chamber}\n<size=80%><color=#{dim}>LIVE FEED  //  {s.Designation}</color></size>";
        int sessions = ResearchProgress.Sessions(sid, pid);
        sb.AppendLine($"<mspace=0.5em><color=#{dim}>ON FILE    </color></mspace>" + (sessions > 0
            ? $"{sessions} SESSION{(sessions == 1 ? "" : "S")}  <color=#{dim}>FILE {ScpArchive.Percent(sid)}% OPEN</color>"
            : $"<color={FacilityUi.AmberHex}>NONE. NEW PAIRING: THE FIRST SESSION COUNTS DOUBLE</color>"));
        string text = sessions > 0 ? $"<color={FacilityUi.AmberHex}>FILE NOTE</color>  {s.Notes[(int)pid]}" : IsSubject(focus) ? s.File : p.Summary;
        sb.Append($"\n<color=#{dim}>{text}</color>");
        detail.text = sb.ToString();
    }

    /// <summary>
    /// The cross-test record: sessions archived for every pairing, NEW where a cleared pairing has
    /// none yet, dashes where either side is classified; the shown pairing is bracketed. The last
    /// column is how much of the subject's file is open.
    /// </summary>
    void PaintMatrix()
    {
        if (matrix == null) return;
        const int nameWidth = 10, cellWidth = 10;
        string dim = "#" + ColorUtility.ToHtmlStringRGB(Dim);
        var (shownS, shownP) = Shown();
        bool cursorOnPairing = IsSubject(focus) || IsProtocol(focus);
        var sb = new StringBuilder();
        sb.Append($"<color={dim}>CROSS-TEST RECORD  //  PAIRINGS ON FILE </color>{ResearchProgress.PairingsOnFile()} / {SubjectCatalog.SubjectCount * SubjectCatalog.ProtocolCount}\n");
        sb.Append("<mspace=0.5em>");
        sb.Append($"<color={dim}>{"".PadRight(nameWidth)}");
        foreach (var p in SubjectCatalog.Protocols)
            sb.Append((SubjectCatalog.Cleared(p.Id) ? p.Short : "███").PadRight(cellWidth));
        sb.Append("FILE</color>\n");
        foreach (var s in SubjectCatalog.Subjects)
        {
            bool sCleared = SubjectCatalog.Cleared(s.Id);
            sb.Append($"<color={(sCleared ? Bright : dim)}>{(sCleared ? s.Designation : "SCP-███").PadRight(nameWidth)}</color>");
            foreach (var p in SubjectCatalog.Protocols)
            {
                bool cleared = sCleared && SubjectCatalog.Cleared(p.Id);
                int n = cleared ? ResearchProgress.Sessions(s.Id, p.Id) : 0;
                string cell = !cleared ? "---" : n > 0 ? n.ToString() : "NEW";
                string color = !cleared ? dim : n > 0 ? Bright : FacilityUi.AmberHex;
                bool here = cursorOnPairing && s.Id == shownS && p.Id == shownP;
                if (here) cell = $"[{cell}]";
                sb.Append($"<color={color}>{cell}</color>{new string(' ', Mathf.Max(1, cellWidth - cell.Length))}");
            }
            sb.Append(sCleared ? $"<color={(ScpArchive.UnreadCount(s.Id) > 0 ? FacilityUi.AmberHex : Bright)}>{ScpArchive.Percent(s.Id)}%</color>" : $"<color={dim}>---</color>");
            sb.Append('\n');
        }
        sb.Append("</mspace>");
        matrix.text = sb.ToString();
    }
}
