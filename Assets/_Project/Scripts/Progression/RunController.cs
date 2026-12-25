using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One run in an experiment room: from entering the room until the desk's power is spent (it only
/// drains while a session runs) or the operator ends it early with the red button on the desk
/// (EndRunButton). Esc pauses the run, with the subject's file to read and the settings (SettingsScreen); the end of a
/// run files the knowledge that it gathered (RunLedger) with its stipend and shows the run report, from which the operator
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
    int sessions, breaches, credited, stipend;

    RectTransform canvas, pausePanel, reportPanel;
    RawImage scanlines;
    Image dimmer;
    TextMeshProUGUI pauseWhere, pauseStatus, pausePrompt, reportTitle, reportCause, reportLines, reportTotal, reportHint;
    FacilityUi.Row resumeRow, fileRow, settingsRow, gridRow, againRow, menuRow, reportFileRow;
    SettingsScreen settings;
    RectTransform settingsCanvas;
    ScpFileScreen file;
    int fileClosedFrame = -1;
    FacilityUi.Row[] pauseRows, reportRows;
    FacilityUi.Row leaveRow;
    // This room is being left by a row of ours, which has seen to the training by itself.
    bool left;
    int selected;
    float reportAge;
    string[] reportText;

    void Start()
    {
        experiment = FindFirstObjectByType<ExperimentController>();
        if (experiment != null)
        {
            experiment.SessionStarted += OnSessionStarted;
            experiment.Breached += OnBreached;
        }
        stop = FindFirstObjectByType<EndRunButton>();
        if (stop != null) stop.Ended += OnEndedByHand;
        GameManager.OnGameStateChanged += OnGameStateChanged;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Build();
        Loc.Changed += Reword;
    }

    void OnDestroy()
    {
        if (experiment != null)
        {
            experiment.SessionStarted -= OnSessionStarted;
            experiment.Breached -= OnBreached;
        }
        if (stop != null) stop.Ended -= OnEndedByHand;
        Loc.Changed -= Reword;
        settings?.Drop();
        GameManager.OnGameStateChanged -= OnGameStateChanged;
        ReleaseModal();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (!left) TrainingRun.End();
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
            settings?.Close();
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
        if (settings != null && settings.IsOpen) { settings.Work(); return; }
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
                    if (keyboard.oKey.wasPressedThisFrame) { OpenSettings(); return; }
                    if (TrainingRun.On && keyboard.lKey.wasPressedThisFrame) { LeaveTraining(); return; }
                }
                if (Navigate(pauseRows, keyboard, pointer, click, out int pick))
                {
                    if (pick == 0) { Resume(); return; }
                    if (pick == 1) { ReadFile(); return; }
                    if (pick == 3) { LeaveTraining(); return; }
                    OpenSettings();
                    return;
                }
                RefreshPause();
                break;
            case Mode.Report:
                AnimateReport();
                if (TrainingRun.On) { AfterTraining(keyboard, pointer, click); break; }
                if (keyboard != null)
                {
                    if (keyboard.rKey.wasPressedThisFrame) { Leave(SceneManager.GetActiveScene().name, MenuPlace.Board); return; }
                    if (keyboard.fKey.wasPressedThisFrame) { ReadFile(); return; }
                    if (keyboard.mKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) { Leave(ExperimentSceneSwitcher.MenuScene, MenuPlace.Board); return; }
                }
                if (Navigate(reportRows, keyboard, pointer, click, out pick))
                {
                    if (pick == 0) Leave(ExperimentSceneSwitcher.MenuScene, MenuPlace.Upgrades);
                    else if (pick == 1) ReadFile();
                    else if (pick == 2) Leave(SceneManager.GetActiveScene().name, MenuPlace.Board);
                    else Leave(ExperimentSceneSwitcher.MenuScene, MenuPlace.Board);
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
        string label = $"[F]  {Loc.F("READ THE FILE ON {0}", experiment.SubjectId)}  <size=70%><color={FacilityUi.DimHex}>{Loc.F("{0}% OPEN", ScpArchive.Percent(Subject))}</color>" +
                       (unread > 0 ? $"  <color={FacilityUi.AmberHex}>{Loc.F("{0} NEW", unread)}</color>" : "") + "</size>";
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
        if (TrainingRun.On)
        {
            Set(pauseStatus, $"<color={FacilityUi.AmberHex}>{Loc.T("TRAINING")}</color>\n<color={FacilityUi.DimHex}>{Loc.T("NOTHING THAT HAPPENS HERE IS FILED,")}\n{Loc.T("AND NOTHING IS LOST BY LEAVING.")}</color>");
            Set(pausePrompt, $"<color={FacilityUi.GreenHex}>> {Loc.T(selected switch { 3 => TrainingRun.InPlaceOfARun ? "ON TO THE RUN THAT YOU ORDERED" : "BACK TO THE CASE BOARD", 2 => "PICTURE, SOUND, KEYS, LANGUAGE", 1 => "WHAT IS KNOWN OF THE SUBJECT, AND WHAT ITS EMOTIONS ARE WORTH", _ => "THE CHAMBER IS HELD WHILE PAUSED" })}{FacilityUi.Caret}</color>");
            return;
        }
        var values = GlobalValuesManager.Instance;
        string power = values != null ? $"{values.Battery:0} / {values.MaxBattery:0} s" : "--";
        var ledger = experiment != null ? experiment.Ledger : null;
        Set(pauseStatus,
            Name("POWER LEFT", 18) + $"{power}\n" +
            Name("THIS RUN", 18) + (ledger == null ? "--" : $"<color={FacilityUi.GreenHex}>+{FacilityUi.Num(ledger.Gathered)}</color> <color={FacilityUi.DimHex}>{Loc.T("KNOWLEDGE, LOST IF CONTAINMENT BREAKS")}</color>\n") +
            Name("FACILITY TOTAL", 18) + $"{FacilityUi.Num(ResearchProgress.Knowledge)} <color={FacilityUi.DimHex}>{Loc.T("ON FILE")}</color>");
        Set(pausePrompt, $"<color={FacilityUi.GreenHex}>> {Loc.T(selected == 2 ? "PICTURE, SOUND, KEYS, LANGUAGE" : selected == 1 ? "WHAT IS KNOWN OF THE SUBJECT, AND WHAT ITS EMOTIONS ARE WORTH" : "THE CHAMBER IS HELD WHILE PAUSED")}{FacilityUi.Caret}</color>");
    }

    /// <summary>What a figure is, in its own column: the letters are all as wide.</summary>
    static string Name(string what, int wide) => $"<color={FacilityUi.DimHex}>{Loc.T(what).PadRight(wide)}</color>";

    void OpenSettings()
    {
        if (settings == null)
        {
            settingsCanvas = FacilityUi.Canvas("SettingsCanvas", 105, transform);
            // The room, and what is written over it, are dark behind them.
            var shade = FacilityUi.Panel(settingsCanvas, "Shade", 0, 0, 0, 0, new Color(0f, 0.01f, 0.006f, 0.9f), false);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            var panel = FacilityUi.Panel(settingsCanvas, "Settings", (1920f - SettingsScreen.Wide) * 0.5f, 0, SettingsScreen.Wide, SettingsScreen.High, new Color(0.008f, 0.018f, 0.013f, 0.995f), true);
            // On a screen that isn't 16:9 it stays in the middle.
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = Vector2.zero;
            settings = new SettingsScreen(panel, () => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero, true);
            settings.Closed += () => { fileClosedFrame = Time.frameCount; settingsCanvas.gameObject.SetActive(false); canvas.gameObject.SetActive(mode == Mode.Paused); };
        }
        canvas.gameObject.SetActive(false);
        settingsCanvas.gameObject.SetActive(true);
        settings.Open();
        UiSounds.Open();
    }

    // ---------------------------------------------------------------- end of run

    void EndRun()
    {
        if (mode == Mode.Report) return;
        mode = Mode.Report;
        if (experiment != null) credited = experiment.Bank();
        // Nobody is paid for a room that was lost.
        bool lost = experiment != null && experiment.ContainmentLost;
        stipend = lost ? 0 : Mathf.RoundToInt(ResearchProgress.Stat(UpgradeStat.RunStipend));
        if (stipend > 0) ResearchProgress.AddKnowledge(stipend);
        ResearchProgress.RecordRun();

        PushModal();
        canvas.gameObject.SetActive(true);
        pausePanel.gameObject.SetActive(false);
        reportPanel.gameObject.SetActive(true);
        selected = 0;
        reportAge = 0f;
        if (TrainingRun.On) { ReportTraining(); return; }
        PaintFileRows();

        var ledger = experiment != null ? experiment.Ledger : new RunLedger();
        string where = experiment != null ? $"{experiment.CamId}  //  {experiment.SubjectId}" : SceneManager.GetActiveScene().name;
        Set(reportTitle, $"{Loc.T("RUN REPORT")}  <size=60%><color={FacilityUi.DimHex}>{Loc.T("FILE")} {(experiment != null ? experiment.SessionId : "#----")}</color></size>");
        bool bad = cause == "POWER DEPLETED" || cause.StartsWith("CONTAINMENT LOST");
        // What it was lost to has a name of its own after it.
        string why = Loc.Parts(cause);
        Set(reportCause, $"<color={(bad ? FacilityUi.RedHex : FacilityUi.AmberHex)}>{why}</color>");
        var interference = experiment != null ? experiment.Interference : null;
        string interferences = interference == null || interference.Started == 0 ? "0"
            : $"{interference.Started}  <color={FacilityUi.DimHex}>{Loc.T("CLEARED")}</color> {interference.Cleared}" +
              (interference.Lost ? $"  <color={FacilityUi.RedHex}>{Loc.T("CONTAINMENT LOST")}</color>" : "");
        reportText = new[]
        {
            Name("CHAMBER", 20) + where,
            Name("PROTOCOL", 20) + $"{(experiment != null ? Loc.T(experiment.ProtocolName) : "--")}" +
                // On a line of its own: beside the protocol's name it runs off the report in most languages.
                (experiment != null && experiment.NewPairing && credited > 0 ? $"\n{new string(' ', 20)}<color={FacilityUi.AmberHex}>{Loc.T("NEW PAIRING, KNOWLEDGE DOUBLED")}</color>" : ""),
            Name("SESSIONS RUN", 20) + sessions,
            Name("BREACHES", 20) + $"{(breaches > 0 ? $"<color={FacilityUi.RedHex}>{breaches}</color>" : "0")}" +
                (ledger.Lost >= 1f ? $"  <color={FacilityUi.RedHex}>{Loc.F("{0} KNOWLEDGE LOST", FacilityUi.Num(ledger.Lost))}</color>" : ""),
            Name("INTERFERENCES", 20) + interferences,
            Name("EMOTIONS REACHED", 20) + EmotionsReached(),
            Name("SUBJECT FILE", 20) + FileProgress(),
            Name("PROTOCOL FILE", 20) + FindingsMade(),
            Name("GATHERED", 20) + $"{FacilityUi.Num(credited)}  <color={FacilityUi.DimHex}>{Loc.F("AT BEST {0} / s", ledger.Best.ToString("0.0"))}</color>",
            Name("RUN STIPEND", 20) + $"+{FacilityUi.Num(stipend)}",
        };
        Set(reportTotal,
            Name("KNOWLEDGE EARNED", 20) + $"<color={FacilityUi.GreenHex}>+{FacilityUi.Num(credited + stipend)}</color>\n" +
            "<size=75%>" + Name("FACILITY TOTAL", 20) + $"{FacilityUi.Num(ResearchProgress.Knowledge)}     " + Name("RUNS ON FILE", 0) + $"  {ResearchProgress.Runs}</size>");
        reportTotal.alpha = 0f;
        Set(reportHint, NextStepHint());
        reportHint.alpha = 0f;
        UiSounds.Open();
    }

    // ---------------------------------------------------------------- a training run

    /// <summary>Its report: what there is to remember, and what it pays, which it does once.</summary>
    void ReportTraining()
    {
        bool done = GetGuide() is { Complete: true };
        string total = "", hint = "";
        int paid = 0;
        paid = TrainingRun.File(done, () => { total = FacilityUi.Num(ResearchProgress.Knowledge); hint = NextStepHint(); });
        Set(reportTitle, Loc.T("TRAINING REPORT"));
        Set(reportCause, $"<color={(done ? FacilityUi.GreenHex : FacilityUi.AmberHex)}>{Loc.T(done ? "TRAINING COMPLETE. YOU ARE CLEARED FOR THE CHAMBER." : "ENDED EARLY BY OPERATOR")}</color>");
        var lessons = TrainingGuide.Lessons;
        reportText = new string[lessons.Length + 1];
        reportText[0] = $"<color={FacilityUi.DimHex}>{Loc.T("WHAT TO REMEMBER")}</color>";
        for (int i = 0; i < lessons.Length; i++) reportText[i + 1] = $"<indent=0><color={FacilityUi.AmberHex}>{i + 1}</color></indent><indent=5%>{lessons[i]}</indent>";
        reportLines.textWrappingMode = TextWrappingModes.Normal;
        reportLines.fontSize = 30f;
        FacilityUi.MayShrink(reportLines, 0.75f);
        Set(reportTotal,
            Name("KNOWLEDGE EARNED", 20) + $"<color={FacilityUi.GreenHex}>+{FacilityUi.Num(paid)}</color>" + (paid > 0 ? $"  <size=70%><color={FacilityUi.DimHex}>{Loc.T("PAID ONCE, FOR THE FIRST TRAINING")}</color></size>" : "") + "\n" +
            "<size=75%>" + Name("FACILITY TOTAL", 20) + $"{total}</size>");
        reportTotal.alpha = 0f;
        Set(reportHint, hint);
        reportHint.alpha = 0f;
        gridRow.Text = $"[ENTER]  {Loc.T("OPEN RESEARCH GRID")}";
        reportFileRow.Text = $"[R]  {Loc.T("BEGIN A REAL RUN IN THIS CHAMBER")}";
        againRow.Text = $"[T]  {Loc.T("GO THROUGH THE TRAINING AGAIN")}";
        UiSounds.Open();
    }

    TrainingGuide GetGuide() => experiment != null ? experiment.GetComponent<TrainingGuide>() : null;

    void AfterTraining(Keyboard keyboard, Vector2 pointer, bool click)
    {
        int pick = -1;
        if (keyboard != null)
        {
            if (keyboard.rKey.wasPressedThisFrame) pick = 1;
            else if (keyboard.tKey.wasPressedThisFrame) pick = 2;
            else if (keyboard.mKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) pick = 3;
        }
        if (pick < 0 && !Navigate(reportRows, keyboard, pointer, click, out pick)) return;
        TrainingRun.End();
        if (pick == 0) Leave(ExperimentSceneSwitcher.MenuScene, MenuPlace.Upgrades);
        else if (pick == 3) Leave(ExperimentSceneSwitcher.MenuScene, MenuPlace.Board);
        else
        {
            if (pick == 2) TrainingRun.Begin(false);
            else Loadout.Chosen = SubjectId.Scp939;
            Leave(TrainingRun.Scene, MenuPlace.Board);
        }
    }

    /// <summary>Whoever came for a run and got this first goes on to that run; the others go back to the board. It stays there for whoever wants it.</summary>
    void LeaveTraining()
    {
        bool ordered = TrainingRun.InPlaceOfARun;
        TrainingRun.File(false);
        TrainingRun.End();
        if (ordered) Loadout.Chosen = SubjectId.Scp939;
        Leave(ordered ? TrainingRun.Scene : ExperimentSceneSwitcher.MenuScene, MenuPlace.Board);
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
            if (n > 0) list.Add((ScpArchive.Confirmed(Subject, e) ? $"<color={FacilityUi.GreenHex}>{Loc.T(EmotionCatalog.Name(e))}</color>" : Loc.T(EmotionCatalog.Name(e))) + (n > 1 ? $" x{n}" : ""));
        }
        // What was seen for the first time, and paid a pack.
        if (experiment.Ledger.PacksFiled > 0 && list.Count > 0) list[list.Count - 1] += $"  <color={FacilityUi.AmberHex}>{Loc.F("{0} NEW", experiment.Ledger.PacksFiled)}</color>";
        return list.Count == 0 ? Loc.T("NONE THIS RUN") : list.Count > 3 ? $"<size=80%>{string.Join(", ", list)}</size>" : string.Join(", ", list);
    }

    /// <summary>What the run added to the subject's file.</summary>
    string FileProgress()
    {
        var emotions = experiment != null ? experiment.Emotions : null;
        if (emotions == null) return "--";
        int now = ScpArchive.Percent(Subject);
        string found = emotions.FragmentsThisRun == 0 ? Loc.T("NOTHING NEW") : $"<color={FacilityUi.AmberHex}>{Loc.F("+{0} FRAGMENTS", emotions.FragmentsThisRun)}</color>";
        return now >= 100 ? $"{found}  <color={FacilityUi.GreenHex}>{Loc.T("FULLY RESEARCHED")}</color>" : $"{found}  {emotions.PercentAtStart}% <color={FacilityUi.DimHex}>></color> {now}%";
    }

    /// <summary>What the run found out about the protocol, and how much of its sheet is filled in.</summary>
    string FindingsMade()
    {
        if (experiment == null) return "--";
        int found = experiment.Study.FoundThisRun, known = ProtocolSheet.KnownCount(experiment.Protocol), all = ProtocolSheet.Count(experiment.Protocol);
        string what = found == 0 ? Loc.T("NOTHING NEW") : $"<color={FacilityUi.AmberHex}>{Loc.F("+{0} FINDINGS", found)}</color>";
        return $"{what}  <color={FacilityUi.DimHex}>{known} / {all}</color>";
    }

    /// <summary>What the grid has for the operator now: how many nodes are affordable, or the cheapest one still out of reach.</summary>
    static string NextStepHint()
    {
        int ready = ResearchProgress.AffordableCount();
        if (ready > 0) return $"<color={FacilityUi.GreenHex}>{Loc.F("{0} UPGRADES READY IN THE RESEARCH GRID.", ready)}</color>";
        var next = UpgradeCatalog.Nodes.Where(n => ResearchProgress.State(n) == NodeState.Available)
            .OrderBy(ResearchProgress.NextCost).FirstOrDefault();
        if (next == null) return $"<color={FacilityUi.DimHex}>{Loc.T("EVERY UPGRADE IN THE GRID IS AUTHORIZED.")}</color>";
        float missing = ResearchProgress.NextCost(next) - ResearchProgress.Knowledge;
        return $"<color={FacilityUi.DimHex}>{Loc.T("NEXT IN REACH")}: </color>{next.Name}  <color={FacilityUi.AmberHex}>{Loc.F("{0} MORE KNOWLEDGE", FacilityUi.Num(missing))}</color>";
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

    void Leave(string scene, MenuPlace place)
    {
        ReleaseModal();
        Time.timeScale = 1f;
        AudioListener.pause = false;
        MainMenu.OpenOn = place;
        left = true;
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
        const float pw = 820f;
        float ph = TrainingRun.On ? 618f : 546f;
        pausePanel = FacilityUi.Panel(canvas, "Pause", (1920 - pw) / 2f, (1080 - ph) / 2f, pw, ph, FacilityUi.PanelColor, true);
        var title = FacilityUi.Text(pausePanel, "Title", 32, 24, pw - 64, 56, 54, TextAlignmentOptions.TopLeft);
        Loc.Sign(title, "RUN PAUSED");
        var sub = FacilityUi.Text(pausePanel, "Sub", 32, 84, pw - 64, 32, 28, TextAlignmentOptions.TopLeft);
        pauseWhere = sub;
        sub.color = FacilityUi.Dim;
        FacilityUi.Rule(pausePanel, 32, 126, pw - 64);
        pauseStatus = FacilityUi.Text(pausePanel, "Status", 32, 140, pw - 64, 110, 30, TextAlignmentOptions.TopLeft);
        pauseStatus.lineSpacing = -4f;
        resumeRow = FacilityUi.MakeRow(pausePanel, "Row_Resume", 32, 262, pw - 64, 62, 38, "[ESC]  RESUME RUN");
        fileRow = FacilityUi.MakeRow(pausePanel, "Row_File", 32, 334, pw - 64, 62, 38, "[F]  READ THE FILE");
        settingsRow = FacilityUi.MakeRow(pausePanel, "Row_Settings", 32, 406, pw - 64, 62, 38, "[O]  SETTINGS");
        pauseRows = new[] { resumeRow, fileRow, settingsRow };
        if (TrainingRun.On)
        {
            leaveRow = FacilityUi.MakeRow(pausePanel, "Row_Leave", 32, 478, pw - 64, 62, 38, "[L]  LEAVE THE TRAINING");
            pauseRows = new[] { resumeRow, fileRow, settingsRow, leaveRow };
        }
        pausePrompt = FacilityUi.Text(pausePanel, "Prompt", 32, ph - 56f, pw - 64, 36, 28, TextAlignmentOptions.TopLeft);

        // Report.
        const float rw = 980f, rh = 936f;
        reportPanel = FacilityUi.Panel(canvas, "Report", (1920 - rw) / 2f, (1080 - rh) / 2f, rw, rh, FacilityUi.PanelColor, true);
        var header = FacilityUi.Text(reportPanel, "Org", 32, 20, rw - 64, 30, 26, TextAlignmentOptions.TopLeft);
        Loc.Sign(header, "<b>SCP</b> FOUNDATION  //  SITE-19 RESEARCH DIRECTORATE");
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
        Reword();
        canvas.gameObject.SetActive(false);
    }

    /// <summary>The rows, in the player's language.</summary>
    void Reword()
    {
        pauseWhere.text = experiment != null ? $"{experiment.CamId}  //  {Loc.T(experiment.ChamberName)}" : "";
        resumeRow.Text = $"[ESC]  {Loc.T("RESUME RUN")}";
        settingsRow.Text = $"[O]  {Loc.T("SETTINGS")}";
        if (leaveRow != null) leaveRow.Text = $"[L]  {Loc.T("LEAVE THE TRAINING")}";
        gridRow.Text = $"[ENTER]  {Loc.T("OPEN RESEARCH GRID")}";
        againRow.Text = $"[R]  {Loc.T("NEW RUN IN THIS CHAMBER")}";
        menuRow.Text = $"[M]  {Loc.T("BACK TO THE CASE BOARD")}";
        PaintFileRows();
    }

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }
}
