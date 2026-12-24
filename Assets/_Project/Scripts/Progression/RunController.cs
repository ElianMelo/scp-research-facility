using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One run in an experiment room: from entering the room until the desk's power is spent (it only
/// drains while a session runs) or the operator ends it early with the red button on the desk
/// (EndRunButton). Esc pauses the run, with the subject's file to read and the player's settings; the end of a
/// run archives the session, pays the stipend, files the run and shows the run report, from which the operator
/// opens the file or the research grid, starts a new run or leaves.
/// </summary>
public class RunController : MonoBehaviour
{
    enum Mode { Playing, Paused, Ending, Report }

    ExperimentController experiment;
    EndRunButton stop;
    Mode mode;
    bool modalPushed;
    float endingAt;
    string cause;

    // This run's figures.
    int sessions, breaches, rawData, credited, stipend;

    RectTransform canvas, pausePanel, reportPanel;
    RawImage scanlines;
    Image dimmer;
    TextMeshProUGUI pauseStatus, pausePrompt, reportTitle, reportCause, reportLines, reportTotal, reportHint;
    FacilityUi.Row resumeRow, fileRow, gridRow, againRow, menuRow, reportFileRow;
    SettingRows settings;
    ScpFileScreen file;
    int fileClosedFrame = -1;
    FacilityUi.Row[] pauseRows, reportRows;
    int selected;
    float reportAge;
    string[] reportText;

    void Start()
    {
        experiment = FindFirstObjectByType<ExperimentController>();
        if (experiment != null)
        {
            experiment.Credited += OnCredited;
            experiment.SessionStarted += OnSessionStarted;
            experiment.Breached += OnBreached;
        }
        stop = FindFirstObjectByType<EndRunButton>();
        if (stop != null) stop.Ended += OnEndedByHand;
        GameManager.OnGameStateChanged += OnGameStateChanged;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Build();
    }

    void OnDestroy()
    {
        if (experiment != null)
        {
            experiment.Credited -= OnCredited;
            experiment.SessionStarted -= OnSessionStarted;
            experiment.Breached -= OnBreached;
        }
        if (stop != null) stop.Ended -= OnEndedByHand;
        GameManager.OnGameStateChanged -= OnGameStateChanged;
        ReleaseModal();
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    /// <summary>The run is ending or over: the report is coming or up.</summary>
    public bool Over => mode == Mode.Ending || mode == Mode.Report;

    /// <summary>
    /// Ends the run after a while, with a cause for the report (containment lost: the ending plays
    /// out first, and calls FinishEnding). A pause in progress is closed.
    /// </summary>
    public void BeginEnding(string why, float delay)
    {
        if (mode == Mode.Report || mode == Mode.Ending) return;
        if (mode == Mode.Paused)
        {
            ReleaseModal();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            canvas.gameObject.SetActive(false);
        }
        mode = Mode.Ending;
        endingAt = Time.unscaledTime + delay;
        cause = why;
    }

    /// <summary>What was playing out has played out: the report comes now.</summary>
    public void FinishEnding()
    {
        if (mode == Mode.Ending) endingAt = Time.unscaledTime;
    }

    void OnCredited(int raw, int total) { rawData += raw; credited += total; }
    void OnSessionStarted() => sessions++;
    void OnBreached() => breaches++;

    /// <summary>The research phase ends when the battery is flat: that is the end of the run.</summary>
    void OnGameStateChanged(GameState state)
    {
        if (state != GameState.Upgrade || mode != Mode.Playing) return;
        mode = Mode.Ending;
        // A moment to read "BATTERY DEPLETED" on the terminal before the report covers it.
        endingAt = Time.unscaledTime + 1.6f;
        cause = "POWER DEPLETED";
    }

    /// <summary>The red button on the desk is right in: a moment to hear it go and read the terminal, and the report comes.</summary>
    void OnEndedByHand()
    {
        if (mode != Mode.Playing) return;
        if (experiment != null) experiment.Screen.Log("RUN ENDED BY OPERATOR. Filing the report.", TerminalScreen.Amber);
        BeginEnding("ENDED EARLY BY OPERATOR", 1.1f);
    }

    void Update()
    {
        FacilityUi.ScrollScanlines(scanlines);
        // The subject's file lies over the pause menu or the report while it is read.
        if (file != null && file.IsOpen || Time.frameCount == fileClosedFrame) return;
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        Vector2 pointer = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;

        switch (mode)
        {
            case Mode.Playing:
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Pause();
                break;
            case Mode.Ending:
                if (Time.unscaledTime >= endingAt) EndRun();
                break;
            case Mode.Paused:
                if (keyboard != null)
                {
                    if (keyboard.escapeKey.wasPressedThisFrame) { Resume(); return; }
                    if (keyboard.fKey.wasPressedThisFrame) { ReadFile(); return; }
                }
                if (Navigate(pauseRows, keyboard, pointer, click, out int pick))
                {
                    if (pick == 0) { Resume(); return; }
                    if (pick == 1) { ReadFile(); return; }
                    settings.Pick(pick - 2);
                }
                settings.Work(selected - 2, keyboard, mouse);
                RefreshPause();
                break;
            case Mode.Report:
                AnimateReport();
                if (keyboard != null)
                {
                    if (keyboard.rKey.wasPressedThisFrame) { Leave(SceneManager.GetActiveScene().name, false); return; }
                    if (keyboard.fKey.wasPressedThisFrame) { ReadFile(); return; }
                    if (keyboard.mKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) { Leave(ExperimentSceneSwitcher.MenuScene, false); return; }
                }
                if (Navigate(reportRows, keyboard, pointer, click, out pick))
                {
                    if (pick == 0) Leave(ExperimentSceneSwitcher.MenuScene, true);
                    else if (pick == 1) ReadFile();
                    else if (pick == 2) Leave(SceneManager.GetActiveScene().name, false);
                    else Leave(ExperimentSceneSwitcher.MenuScene, false);
                }
                break;
        }
    }

    /// <summary>Mouse hover or up/down select a row; a click or Enter picks it.</summary>
    bool Navigate(FacilityUi.Row[] rows, Keyboard keyboard, Vector2 pointer, bool click, out int pick)
    {
        pick = -1;
        for (int i = 0; i < rows.Length; i++)
            if (rows[i].Contains(pointer) && selected != i) { selected = i; UiSounds.Tick(); }
        if (keyboard != null)
        {
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) { selected = (selected + 1) % rows.Length; UiSounds.Tick(); }
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) { selected = (selected - 1 + rows.Length) % rows.Length; UiSounds.Tick(); }
        }
        for (int i = 0; i < rows.Length; i++) rows[i].Paint(i == selected);
        bool enter = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame);
        if (click && selected >= 0 && rows[selected].Contains(pointer)) pick = selected;
        else if (enter) pick = selected;
        return pick >= 0;
    }

    // ---------------------------------------------------------------- the subject's file

    SubjectId Subject => experiment != null ? experiment.Profile.Id : SubjectId.Scp939;

    void ReadFile()
    {
        if (experiment == null) return;
        if (file == null)
        {
            file = gameObject.AddComponent<ScpFileScreen>();
            file.Closed += () => { fileClosedFrame = Time.frameCount; PaintFileRows(); };
        }
        file.Open(Subject);
    }

    /// <summary>The rows that open the file say how much of it is open, and how much of that is new.</summary>
    void PaintFileRows()
    {
        if (experiment == null) return;
        int unread = ScpArchive.UnreadCount(Subject);
        string label = $"[F]  READ THE FILE ON {experiment.SubjectId}  <size=70%><color={FacilityUi.DimHex}>{ScpArchive.Percent(Subject)}% OPEN</color>" +
                       (unread > 0 ? $"  <color={FacilityUi.AmberHex}>{unread} NEW</color>" : "") + "</size>";
        fileRow.Text = reportFileRow.Text = label;
    }

    // ---------------------------------------------------------------- pause

    void Pause()
    {
        mode = Mode.Paused;
        selected = 0;
        PushModal();
        Time.timeScale = 0f;
        AudioListener.pause = true;
        canvas.gameObject.SetActive(true);
        pausePanel.gameObject.SetActive(true);
        reportPanel.gameObject.SetActive(false);
        PaintFileRows();
        RefreshPause();
        UiSounds.Open();
    }

    void Resume()
    {
        mode = Mode.Playing;
        ReleaseModal();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        canvas.gameObject.SetActive(false);
        GameSettings.Save();
        UiSounds.Tick();
    }

    void RefreshPause()
    {
        var values = GlobalValuesManager.Instance;
        string power = values != null ? $"{values.Battery:0} / {values.MaxBattery:0} s" : "--";
        float unarchived = experiment != null ? experiment.UnarchivedData : 0f;
        Set(pauseStatus,
            $"<color={FacilityUi.DimHex}>POWER LEFT      </color>{power}\n" +
            $"<color={FacilityUi.DimHex}>SESSION DATA    </color>{unarchived:0.0} <color={FacilityUi.DimHex}>NOT YET ARCHIVED</color>\n" +
            $"<color={FacilityUi.DimHex}>THIS RUN        </color><color={FacilityUi.GreenHex}>+{credited}</color> <color={FacilityUi.DimHex}>KNOWLEDGE CREDITED</color>");
        Set(pausePrompt, $"<color={FacilityUi.GreenHex}>> {(selected > 1 ? settings.About(selected - 2) : selected == 1 ? "WHAT IS KNOWN OF THE SUBJECT, AND WHAT ITS EMOTIONS ARE WORTH" : "THE CHAMBER IS HELD WHILE PAUSED")}{FacilityUi.Caret}</color>");
    }

    // ---------------------------------------------------------------- end of run

    void EndRun()
    {
        if (mode == Mode.Report) return;
        mode = Mode.Report;
        if (experiment != null) experiment.ArchiveBeforeLeaving();
        stipend = Mathf.RoundToInt(ResearchProgress.Stat(UpgradeStat.RunStipend));
        if (stipend > 0) ResearchProgress.AddKnowledge(stipend);
        ResearchProgress.RecordRun();

        PushModal();
        canvas.gameObject.SetActive(true);
        pausePanel.gameObject.SetActive(false);
        reportPanel.gameObject.SetActive(true);
        selected = 0;
        reportAge = 0f;
        PaintFileRows();

        float bonus = ResearchProgress.Stat(UpgradeStat.KnowledgeBonus);
        string where = experiment != null ? $"{experiment.CamId}  //  {experiment.SubjectId}" : SceneManager.GetActiveScene().name;
        Set(reportTitle, $"RUN REPORT  <size=60%><color={FacilityUi.DimHex}>FILE {(experiment != null ? experiment.SessionId : "#----")}</color></size>");
        bool bad = cause == "POWER DEPLETED" || cause.StartsWith("CONTAINMENT LOST");
        Set(reportCause, bad ? $"<color={FacilityUi.RedHex}>{cause}</color>" : $"<color={FacilityUi.AmberHex}>{cause}</color>");
        var interference = experiment != null ? experiment.Interference : null;
        string interferences = interference == null || interference.Started == 0 ? "0"
            : $"{interference.Started}  <color={FacilityUi.DimHex}>CLEARED</color> {interference.Cleared}" +
              (interference.Lost ? $"  <color={FacilityUi.RedHex}>CONTAINMENT LOST</color>" : "");
        reportText = new[]
        {
            $"<color={FacilityUi.DimHex}>CHAMBER           </color>{where}",
            $"<color={FacilityUi.DimHex}>PROTOCOL          </color>{(experiment != null ? experiment.ProtocolName : "--")}" +
                (experiment != null && experiment.NewPairingThisRun ? $"  <color={FacilityUi.AmberHex}>NEW PAIRING, DATA DOUBLED</color>" : ""),
            $"<color={FacilityUi.DimHex}>SESSIONS RUN      </color>{sessions}",
            $"<color={FacilityUi.DimHex}>BREACHES          </color>{(breaches > 0 ? $"<color={FacilityUi.RedHex}>{breaches}</color>" : "0")}",
            $"<color={FacilityUi.DimHex}>INTERFERENCES     </color>{interferences}",
            $"<color={FacilityUi.DimHex}>EMOTIONS REACHED  </color>{EmotionsReached()}",
            $"<color={FacilityUi.DimHex}>SUBJECT FILE      </color>{FileProgress()}",
            $"<color={FacilityUi.DimHex}>DATA ARCHIVED     </color>{rawData}",
            $"<color={FacilityUi.DimHex}>KNOWLEDGE BONUS   </color>+{bonus * 100f:0}%",
            $"<color={FacilityUi.DimHex}>RUN STIPEND       </color>+{stipend}",
        };
        Set(reportTotal,
            $"<color={FacilityUi.DimHex}>KNOWLEDGE EARNED  </color><color={FacilityUi.GreenHex}>+{FacilityUi.Num(credited + stipend)}</color>\n" +
            $"<size=75%><color={FacilityUi.DimHex}>FACILITY TOTAL    </color>{FacilityUi.Num(ResearchProgress.Knowledge)}     " +
            $"<color={FacilityUi.DimHex}>RUNS ON FILE  </color>{ResearchProgress.Runs}</size>");
        reportTotal.alpha = 0f;
        Set(reportHint, NextStepHint());
        reportHint.alpha = 0f;
        UiSounds.Open();
    }

    /// <summary>The emotions the subject was brought to in this run: "ANGER x2, FEAR".</summary>
    string EmotionsReached()
    {
        var emotions = experiment != null ? experiment.Emotions : null;
        if (emotions == null) return "--";
        var list = new System.Collections.Generic.List<string>();
        for (int i = 0; i < EmotionCatalog.Count; i++)
        {
            var e = (Emotion)i;
            int n = emotions.ReachedThisRun(e);
            if (n > 0) list.Add((ScpArchive.Confirmed(Subject, e) ? $"<color={FacilityUi.GreenHex}>{EmotionCatalog.Name(e)}</color>" : EmotionCatalog.Name(e)) + (n > 1 ? $" x{n}" : ""));
        }
        return list.Count == 0 ? "NONE" : list.Count > 3 ? $"<size=80%>{string.Join(", ", list)}</size>" : string.Join(", ", list);
    }

    /// <summary>What the run added to the subject's file.</summary>
    string FileProgress()
    {
        var emotions = experiment != null ? experiment.Emotions : null;
        if (emotions == null) return "--";
        int now = ScpArchive.Percent(Subject);
        string found = emotions.FragmentsThisRun == 0 ? "NOTHING NEW" : $"<color={FacilityUi.AmberHex}>+{emotions.FragmentsThisRun} FRAGMENT{(emotions.FragmentsThisRun == 1 ? "" : "S")}</color>";
        return now >= 100 ? $"{found}  <color={FacilityUi.GreenHex}>FULLY RESEARCHED</color>" : $"{found}  {emotions.PercentAtStart}% <color={FacilityUi.DimHex}>TO</color> {now}%";
    }

    /// <summary>What the grid has for the operator now: how many nodes are affordable, or the cheapest one still out of reach.</summary>
    static string NextStepHint()
    {
        int ready = ResearchProgress.AffordableCount();
        if (ready > 0) return $"<color={FacilityUi.GreenHex}>{ready} NODE{(ready == 1 ? "" : "S")} READY FOR AUTHORIZATION IN THE RESEARCH GRID.</color>";
        var next = UpgradeCatalog.Nodes.Where(n => ResearchProgress.State(n) == NodeState.Available)
            .OrderBy(ResearchProgress.NextCost).FirstOrDefault();
        if (next == null) return $"<color={FacilityUi.DimHex}>EVERY NODE IN THE GRID IS AUTHORIZED.</color>";
        float missing = ResearchProgress.NextCost(next) - ResearchProgress.Knowledge;
        return $"<color={FacilityUi.DimHex}>NEXT IN REACH: </color>{next.Title}  <color={FacilityUi.AmberHex}>{FacilityUi.Num(missing)} MORE KNOWLEDGE</color>";
    }

    void AnimateReport()
    {
        reportAge += Time.unscaledDeltaTime;
        // The lines type in one after another, then the total, then the hint.
        int lines = Mathf.Clamp(Mathf.FloorToInt(reportAge / 0.12f), 0, reportText.Length);
        Set(reportLines, string.Join("\n", reportText.Take(lines)));
        float totalAt = reportText.Length * 0.12f + 0.15f;
        reportTotal.alpha = Mathf.Clamp01((reportAge - totalAt) * 4f);
        reportHint.alpha = Mathf.Clamp01((reportAge - totalAt - 0.3f) * 4f);
    }

    void Leave(string scene, bool openGrid)
    {
        ReleaseModal();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        MainMenu.OpenGridOnLoad = openGrid;
        if (Application.CanStreamedLevelBeLoaded(scene)) SceneManager.LoadScene(scene);
        else Debug.LogWarning($"{scene} is not in the build settings.");
    }

    void PushModal()
    {
        if (modalPushed) return;
        modalPushed = true;
        FacilityUi.PushModal();
    }

    void ReleaseModal()
    {
        if (!modalPushed) return;
        modalPushed = false;
        FacilityUi.PopModal();
    }

    // ---------------------------------------------------------------- layout

    void Build()
    {
        canvas = FacilityUi.Canvas("RunCanvas", 100, transform);
        dimmer = FacilityUi.Stretch(FacilityUi.Panel(canvas, "Dimmer", 0, 0, 0, 0, new Color(0f, 0.01f, 0.005f, 0.72f), false)).GetComponent<Image>();

        // Pause.
        const float pw = 820f, ph = 686f;
        pausePanel = FacilityUi.Panel(canvas, "Pause", (1920 - pw) / 2f, (1080 - ph) / 2f, pw, ph, FacilityUi.PanelColor, true);
        var title = FacilityUi.Text(pausePanel, "Title", 32, 24, pw - 64, 56, 54, TextAlignmentOptions.TopLeft);
        title.text = "RUN PAUSED";
        var sub = FacilityUi.Text(pausePanel, "Sub", 32, 84, pw - 64, 32, 28, TextAlignmentOptions.TopLeft);
        sub.text = experiment != null ? $"{experiment.CamId}  //  {experiment.ChamberName}" : "EXPERIMENT ROOM";
        sub.color = FacilityUi.Dim;
        FacilityUi.Rule(pausePanel, 32, 126, pw - 64);
        pauseStatus = FacilityUi.Text(pausePanel, "Status", 32, 140, pw - 64, 110, 30, TextAlignmentOptions.TopLeft);
        pauseStatus.lineSpacing = -4f;
        resumeRow = FacilityUi.MakeRow(pausePanel, "Row_Resume", 32, 262, pw - 64, 62, 38, "[ESC]  RESUME RUN");
        fileRow = FacilityUi.MakeRow(pausePanel, "Row_File", 32, 334, pw - 64, 62, 38, "[F]  READ THE FILE");
        var heading = FacilityUi.Text(pausePanel, "Settings", 32, 416, pw - 64, 32, 28, TextAlignmentOptions.TopLeft);
        heading.text = "SETTINGS";
        heading.color = FacilityUi.Dim;
        FacilityUi.Rule(pausePanel, 32, 450, pw - 64);
        settings = new SettingRows(pausePanel, 32, 464, pw - 64, 46, 8);
        pauseRows = settings.Rows.Prepend(fileRow).Prepend(resumeRow).ToArray();
        pausePrompt = FacilityUi.Text(pausePanel, "Prompt", 32, 634, pw - 64, 36, 28, TextAlignmentOptions.TopLeft);

        // Report.
        const float rw = 980f, rh = 936f;
        reportPanel = FacilityUi.Panel(canvas, "Report", (1920 - rw) / 2f, (1080 - rh) / 2f, rw, rh, FacilityUi.PanelColor, true);
        var header = FacilityUi.Text(reportPanel, "Org", 32, 20, rw - 64, 30, 26, TextAlignmentOptions.TopLeft);
        header.text = "<b>SCP</b> FOUNDATION  //  SITE-19 RESEARCH DIRECTORATE";
        header.color = FacilityUi.Dim;
        reportTitle = FacilityUi.Text(reportPanel, "Title", 32, 54, rw - 64, 60, 56, TextAlignmentOptions.TopLeft);
        reportCause = FacilityUi.Text(reportPanel, "Cause", 32, 116, rw - 64, 36, 32, TextAlignmentOptions.TopLeft);
        FacilityUi.Rule(reportPanel, 32, 160, rw - 64);
        reportLines = FacilityUi.Text(reportPanel, "Lines", 32, 176, rw - 64, 374, 32, TextAlignmentOptions.TopLeft);
        reportLines.lineSpacing = -2f;
        FacilityUi.Rule(reportPanel, 32, 560, rw - 64);
        reportTotal = FacilityUi.Text(reportPanel, "Total", 32, 574, rw - 64, 96, 44, TextAlignmentOptions.TopLeft);
        reportTotal.lineSpacing = -6f;
        reportHint = FacilityUi.Text(reportPanel, "Hint", 32, 672, rw - 64, 34, 28, TextAlignmentOptions.TopLeft);
        gridRow = FacilityUi.MakeRow(reportPanel, "Row_Grid", 32, 720, rw - 64, 44, 32, "[ENTER]  OPEN RESEARCH GRID");
        reportFileRow = FacilityUi.MakeRow(reportPanel, "Row_File", 32, 772, rw - 64, 44, 32, "[F]  READ THE FILE");
        againRow = FacilityUi.MakeRow(reportPanel, "Row_Again", 32, 824, rw - 64, 44, 32, "[R]  NEW RUN IN THIS CHAMBER");
        menuRow = FacilityUi.MakeRow(reportPanel, "Row_Menu", 32, 876, rw - 64, 44, 32, "[M]  EXPERIMENT SCHEDULER");
        reportRows = new[] { gridRow, reportFileRow, againRow, menuRow };

        scanlines = FacilityUi.ScanlineOverlay(canvas, 0.45f);
        canvas.gameObject.SetActive(false);
    }

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }
}
