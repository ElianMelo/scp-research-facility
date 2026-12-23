using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One run in an experiment room: from entering the room until the desk's power is spent (it only
/// drains while a session runs) or the operator ends it early. Esc pauses the run with the option to
/// end it early; the end of a run archives the session, pays the stipend, files the run and shows
/// the run report, from which the operator opens the research grid, starts a new run or leaves.
/// </summary>
public class RunController : MonoBehaviour
{
    enum Mode { Playing, Paused, Ending, Report }

    ExperimentController experiment;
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
    FacilityUi.Row resumeRow, endRow, gridRow, againRow, menuRow;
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

    void Update()
    {
        FacilityUi.ScrollScanlines(scanlines);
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
                RefreshPause();
                if (keyboard != null)
                {
                    if (keyboard.escapeKey.wasPressedThisFrame) { Resume(); return; }
                    if (keyboard.eKey.wasPressedThisFrame) { EndEarly(); return; }
                }
                if (Navigate(pauseRows, keyboard, pointer, click, out int pick))
                {
                    if (pick == 0) Resume(); else EndEarly();
                }
                break;
            case Mode.Report:
                AnimateReport();
                if (keyboard != null)
                {
                    if (keyboard.rKey.wasPressedThisFrame) { Leave(SceneManager.GetActiveScene().name, false); return; }
                    if (keyboard.mKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) { Leave(ExperimentSceneSwitcher.MenuScene, false); return; }
                }
                if (Navigate(reportRows, keyboard, pointer, click, out pick))
                {
                    if (pick == 0) Leave(ExperimentSceneSwitcher.MenuScene, true);
                    else if (pick == 1) Leave(SceneManager.GetActiveScene().name, false);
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
        UiSounds.Tick();
    }

    void EndEarly()
    {
        cause = "ENDED EARLY BY OPERATOR";
        Time.timeScale = 1f;
        AudioListener.pause = false;
        EndRun();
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
        Set(pausePrompt, selected == 1
            ? $"<color={FacilityUi.AmberHex}>> ARCHIVES THE SESSION'S DATA AND FILES THE RUN REPORT{FacilityUi.Caret}</color>"
            : $"<color={FacilityUi.GreenHex}>> THE CHAMBER IS HELD WHILE PAUSED{FacilityUi.Caret}</color>");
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
        const float pw = 820f, ph = 470f;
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
        endRow = FacilityUi.MakeRow(pausePanel, "Row_End", 32, 334, pw - 64, 62, 38, $"[E]  END RUN EARLY  <size=70%><color={FacilityUi.DimHex}>FILE THE REPORT NOW</color></size>");
        pauseRows = new[] { resumeRow, endRow };
        pausePrompt = FacilityUi.Text(pausePanel, "Prompt", 32, 414, pw - 64, 36, 28, TextAlignmentOptions.TopLeft);

        // Report.
        const float rw = 980f, rh = 810f;
        reportPanel = FacilityUi.Panel(canvas, "Report", (1920 - rw) / 2f, (1080 - rh) / 2f, rw, rh, FacilityUi.PanelColor, true);
        var header = FacilityUi.Text(reportPanel, "Org", 32, 20, rw - 64, 30, 26, TextAlignmentOptions.TopLeft);
        header.text = "<b>SCP</b> FOUNDATION  //  SITE-19 RESEARCH DIRECTORATE";
        header.color = FacilityUi.Dim;
        reportTitle = FacilityUi.Text(reportPanel, "Title", 32, 54, rw - 64, 60, 56, TextAlignmentOptions.TopLeft);
        reportCause = FacilityUi.Text(reportPanel, "Cause", 32, 116, rw - 64, 36, 32, TextAlignmentOptions.TopLeft);
        FacilityUi.Rule(reportPanel, 32, 160, rw - 64);
        reportLines = FacilityUi.Text(reportPanel, "Lines", 32, 176, rw - 64, 300, 32, TextAlignmentOptions.TopLeft);
        reportLines.lineSpacing = -2f;
        FacilityUi.Rule(reportPanel, 32, 486, rw - 64);
        reportTotal = FacilityUi.Text(reportPanel, "Total", 32, 500, rw - 64, 96, 44, TextAlignmentOptions.TopLeft);
        reportTotal.lineSpacing = -6f;
        reportHint = FacilityUi.Text(reportPanel, "Hint", 32, 598, rw - 64, 34, 28, TextAlignmentOptions.TopLeft);
        gridRow = FacilityUi.MakeRow(reportPanel, "Row_Grid", 32, 646, rw - 64, 44, 32, "[ENTER]  OPEN RESEARCH GRID");
        againRow = FacilityUi.MakeRow(reportPanel, "Row_Again", 32, 698, rw - 64, 44, 32, "[R]  NEW RUN IN THIS CHAMBER");
        menuRow = FacilityUi.MakeRow(reportPanel, "Row_Menu", 32, 750, rw - 64, 44, 32, "[M]  EXPERIMENT SCHEDULER");
        reportRows = new[] { gridRow, againRow, menuRow };

        scanlines = FacilityUi.ScanlineOverlay(canvas, 0.45f);
        canvas.gameObject.SetActive(false);
    }

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }
}
