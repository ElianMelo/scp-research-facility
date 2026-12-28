using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// F1 opens the O5 override, a debug panel in every scene: credit knowledge in steps, refill the
/// desk's power, authorize the whole research grid, bring the subject to an emotion, declassify pieces of
/// its file, play any subject's game over (its ending, the incident's
/// file and the report), or wipe the facility's progress (click twice).
/// It lives across scene loads and takes the mouse while the pointer is over it.
/// </summary>
public class CheatMenu : MonoBehaviour
{
    static readonly (string label, float amount)[] Grants =
    {
        ("+100", 100f), ("+1,000", 1000f), ("+10,000", 10000f), ("+100,000", 100000f),
    };

    RectTransform canvas, panel;
    TextMeshProUGUI status, log;
    RawImage scanlines;
    FacilityUi.Row[] rows, endingRows, emotionRows;
    FacilityUi.Row refillRow, interferenceRow, roomRow, oddRow, faultRow, pieceRow, wholeRow, toldRow, lostRow, authorizeRow, wipeRow, closeRow;
    float wipeArmedUntil;
    float logAge = 99f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (FindFirstObjectByType<CheatMenu>() != null) return;
        var go = new GameObject("O5Override");
        DontDestroyOnLoad(go);
        go.AddComponent<CheatMenu>();
    }

    public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f1Key.wasPressedThisFrame) Toggle();
        if (!IsOpen) return;

        FacilityUi.ScrollScanlines(scanlines);
        Set(status, $"<color={FacilityUi.DimHex}>KNOWLEDGE</color>  {FacilityUi.Num(ResearchProgress.Knowledge)}    " +
                    $"<color={FacilityUi.DimHex}>NODES</color>  {ResearchProgress.OwnedCount()}/{UpgradeCatalog.Nodes.Count}");
        logAge += Time.unscaledDeltaTime;
        log.alpha = Mathf.Clamp01(3f - logAge);
        bool armed = Time.unscaledTime < wipeArmedUntil;
        wipeRow.Text = armed ? $"<color={FacilityUi.RedHex}>CLICK AGAIN TO WIPE ALL PROGRESS</color>" : "WIPE PROGRESS";
        refillRow.Enabled = GlobalValuesManager.Instance != null;
        interferenceRow.Enabled = faultRow.Enabled = FindFirstObjectByType<ContainmentInterference>() != null;
        foreach (var r in emotionRows) r.Enabled = interferenceRow.Enabled;

        var mouse = Mouse.current;
        if (mouse == null) return;
        var pointer = mouse.position.ReadValue();
        bool click = mouse.leftButton.wasPressedThisFrame;
        for (int i = 0; i < rows.Length; i++)
        {
            bool over = rows[i].Contains(pointer);
            rows[i].Paint(over);
            if (over && click) Activate(rows[i], i);
        }
    }

    void Toggle()
    {
        if (canvas == null) Build();
        bool open = !IsOpen;
        canvas.gameObject.SetActive(open);
        if (open)
        {
            FacilityUi.RegisterPointerPanel(panel);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            UiSounds.Open();
        }
        else
        {
            FacilityUi.UnregisterPointerPanel(panel);
            UiSounds.Tick();
        }
    }

    void Activate(FacilityUi.Row row, int index)
    {
        if (index < Grants.Length)
        {
            ResearchProgress.AddKnowledge(Grants[index].amount, false);
            Say($"+{FacilityUi.Num(Grants[index].amount)} KNOWLEDGE CREDITED.", FacilityUi.GreenHex);
            UiSounds.Chime();
        }
        else if (row == refillRow)
        {
            if (GlobalValuesManager.Instance == null) { Say("NO DESK POWER IN THIS ROOM.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            GlobalValuesManager.Instance.ResetBattery();
            Say("DESK POWER REFILLED.", FacilityUi.GreenHex);
            UiSounds.Chime();
        }
        else if (row == interferenceRow)
        {
            var director = FindFirstObjectByType<ContainmentInterference>();
            if (director == null) { Say("NO EXPERIMENT IN THIS ROOM.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            if (!director.Trigger()) { Say("AN INTERFERENCE IS ALREADY ACTIVE.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            Say($"INTERFERENCE TRIGGERED: {AnomalyInfo.Of(director.Active).Title}.", FacilityUi.RedHex);
            UiSounds.Chime();
        }
        else if (row == roomRow)
        {
            // What the next interferences do to the room: drawn as usual, or always the same.
            RoomAfflictions.Forced = (Affliction)(((int)RoomAfflictions.Forced + 1) % System.Enum.GetValues(typeof(Affliction)).Length);
            roomRow.Text = RoomLabel;
            UiSounds.Tick();
        }
        else if (row == oddRow)
        {
            // And what happens beside the operator meanwhile.
            ControlRoomAnomalyFx.ForcedOdd = (ControlRoomAnomalyFx.Odd)(((int)ControlRoomAnomalyFx.ForcedOdd + 1) % System.Enum.GetValues(typeof(ControlRoomAnomalyFx.Odd)).Length);
            oddRow.Text = OddLabel;
            UiSounds.Tick();
        }
        else if (row == faultRow)
        {
            var faults = FindFirstObjectByType<ControlFaults>();
            if (faults == null) { Say("NO EXPERIMENT IN THIS ROOM.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            if (!faults.Trigger()) { Say("NO MORE CONTROLS CAN FAIL NOW.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            Say("A CONTROL HAS LOST CONTACT.", FacilityUi.RedHex);
            UiSounds.Chime();
        }
        else if (System.Array.IndexOf(emotionRows, row) is int emotion and >= 0)
        {
            var room = FindFirstObjectByType<ExperimentController>();
            if (room == null || room.Emotions == null) { Say("NO EXPERIMENT IN THIS ROOM.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            if (!room.Emotions.Force((Emotion)emotion)) { Say("START THE EXPERIMENT FIRST.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            Say($"{room.SubjectId}: {EmotionCatalog.Name((Emotion)emotion)}. OBSERVED {ScpArchive.Reached(room.Profile.Id, (Emotion)emotion)} TIMES.", FacilityUi.GreenHex);
            UiSounds.Chime();
        }
        else if (row == pieceRow)
        {
            var (who, protocol) = OnFile();
            int pieces = 0;
            for (int i = 0; i < 5; i++) if (ScpArchive.Declassify(who, protocol) != null) pieces++;
            if (pieces == 0) { Say("NOTHING LEFT TO DECLASSIFY WITH THIS PROTOCOL.", FacilityUi.AmberHex); UiSounds.Clunk(); return; }
            Say($"{pieces} PIECES OF {SubjectCatalog.Of(who).Designation} DECLASSIFIED.", FacilityUi.GreenHex);
            UiSounds.Chime();
        }
        else if (row == wholeRow)
        {
            var (who, _) = OnFile();
            ScpArchive.OpenAll(who);
            Say($"THE WHOLE FILE ON {SubjectCatalog.Of(who).Designation} IS OPEN.", FacilityUi.GreenHex);
            UiSounds.Chime();
        }
        else if (System.Array.IndexOf(endingRows, row) is int ending and >= 0)
        {
            Toggle();
            StopAllCoroutines();
            StartCoroutine(GameOver((SubjectId)ending));
        }
        else if (row == toldRow)
        {
            // Which experiment SCP-939's ending goes with, whatever the room.
            int at = System.Array.IndexOf(Tellings, Ending.OutOf);
            Ending.OutOf = Tellings[(at + 1) % Tellings.Length];
            toldRow.Text = ToldLabel;
        }
        else if (row == lostRow)
        {
            Ending049.LostTo = Ending049.LostTo == null ? Ending049.Manner.Called : Ending049.LostTo == Ending049.Manner.Rounds ? (Ending049.Manner?)null : Ending049.LostTo + 1;
            lostRow.Text = LostLabel;
            UiSounds.Tick();
        }
        else if (row == authorizeRow)
        {
            ResearchProgress.AuthorizeAll();
            Say("EVERY NODE AUTHORIZED. ALL CONTROLS FITTED.", FacilityUi.GreenHex);
            UiSounds.Chime();
        }
        else if (row == wipeRow)
        {
            if (Time.unscaledTime < wipeArmedUntil)
            {
                ResearchProgress.Wipe();
                wipeArmedUntil = 0f;
                Say("PROGRESS WIPED. NEW FACILITY ON FILE.", FacilityUi.RedHex);
                UiSounds.Buzz();
            }
            else
            {
                wipeArmedUntil = Time.unscaledTime + 3f;
                UiSounds.Clunk();
            }
        }
        else if (row == closeRow) Toggle();
    }

    /// <summary>Whose file it is about: the subject and protocol of this room, or the ones chosen in the scheduler.</summary>
    static (SubjectId, Protocol) OnFile()
    {
        var room = FindFirstObjectByType<ExperimentController>();
        return room != null ? (room.Profile.Id, room.Protocol) : (Loadout.Chosen ?? SubjectId.Scp939, Protocol.Thermal);
    }

    /// <summary>
    /// Loses containment to a subject and plays all that follows: its ending, the incident's file, the run report. In
    /// this room, or from the menu in the subject's own. The room is loaded anew, so it can be done again and again, at
    /// any moment; what a run in progress had gathered is filed first.
    /// </summary>
    System.Collections.IEnumerator GameOver(SubjectId who)
    {
        var room = FindFirstObjectByType<ExperimentController>();
        if (room != null && !room.ContainmentLost) room.Bank();
        TrainingRun.End();
        var partner = SubjectCatalog.Of(who).Partner;
        string scene = room != null ? SceneManager.GetActiveScene().name : SubjectCatalog.Of(partner).Scene;
        // Theirs is another in every chamber, and is played where it belongs.
        if (who is SubjectId.Scp049 or SubjectId.Scp939 or SubjectId.Scp650 && Ending.OutOf is string told)
            scene = SubjectCatalog.Of(told == StolenVoices.Phonetic ? Protocol.Phonetic : told == StolenVoices.Rays ? Protocol.Radiological : told == StolenVoices.Gas ? Protocol.Chemical : Protocol.Thermal).Scene;
        Loadout.Chosen = who;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(scene);
        yield return null;
        ContainmentInterference director = null;
        for (float until = Time.unscaledTime + 8f; Time.unscaledTime < until; )
        {
            director = FindFirstObjectByType<ContainmentInterference>();
            if (director != null && director.Options.Length > 0 && Time.timeSinceLevelLoad > 0.6f) break;
            yield return null;
        }
        if (director != null) director.LoseNow();
    }

    static string RoomLabel => $"ROOM ANOMALY: <color={FacilityUi.AmberHex}>" + RoomAfflictions.Forced switch
    {
        Affliction.Melt => "MELTING", Affliction.Cold => "COLD WALLS", Affliction.Heat => "HOT WALLS", Affliction.Glass => "GLASS WALLS", Affliction.Dark => "DARKNESS",
        Affliction.Stitch => "STITCHED WALLS", Affliction.Breath => "BREATHING WALLS", Affliction.Record => "A RECORDING", Affliction.Flood => "FLOODED FLOOR", Affliction.Rise => "FALLING UPWARD", _ => "RANDOM",
    } + "</color>";

    static readonly string[] Tellings = { null, StolenVoices.Cold, StolenVoices.Hot, StolenVoices.Phonetic, StolenVoices.Rays, StolenVoices.Gas, Ending.Plain };
    static string LostLabel => $"049 LOST TO: <color={FacilityUi.AmberHex}>" + (Ending049.LostTo switch
    {
        Ending049.Manner.Called => "THE DIAGNOSIS", Ending049.Manner.Patience => "AGITATION", Ending049.Manner.Examined => "THE EXAMINATION", Ending049.Manner.Rounds => "THE CURED", _ => "ANY OF IT",
    }) + "</color>";
    static string ToldLabel => $"939, 049, 650 COME OUT OF: <color={FacilityUi.AmberHex}>" + (Ending.OutOf == null ? "THIS ROOM" : Ending.OutOf == Ending.Plain ? "ANY ROOM" : Ending.OutOf.ToUpperInvariant()) + "</color>";

    static string OddLabel => $"BESIDE YOU: <color={FacilityUi.AmberHex}>" + ControlRoomAnomalyFx.ForcedOdd switch
    {
        ControlRoomAnomalyFx.Odd.None => "RANDOM", ControlRoomAnomalyFx.Odd.Walls => "THE WALLS STIR", ControlRoomAnomalyFx.Odd.Lean => "SOMETHING LEANS", ControlRoomAnomalyFx.Odd.Sag => "LAMPS SINK",
        ControlRoomAnomalyFx.Odd.Door => "EXTRA DOOR", ControlRoomAnomalyFx.Odd.Window => "WRONG WINDOW", var odd => odd.ToString().ToUpperInvariant(),
    } + "</color>";

    void Say(string text, string color)
    {
        log.text = $"<color={color}>> {text}</color>";
        logAge = 0f;
    }

    void Build()
    {
        canvas = FacilityUi.Canvas("O5OverrideCanvas", 1000, transform);
        const float w = 560f, rowH = 41f, gap = 6f;
        float h = 150f + 15 * (rowH + gap) + 3 * 34f + 50f;
        panel = FacilityUi.Panel(canvas, "Panel", 40, 40, w, h, new Color(0.012f, 0.028f, 0.02f, 0.97f), true);
        var title = FacilityUi.Text(panel, "Title", 24, 16, w - 48, 44, 40, TextAlignmentOptions.TopLeft);
        title.text = $"<color={FacilityUi.AmberHex}>O5 OVERRIDE</color>  <size=70%><color={FacilityUi.DimHex}>// DEBUG</color></size>";
        var hint = FacilityUi.Text(panel, "Hint", 24, 60, w - 48, 30, 24, TextAlignmentOptions.TopLeft);
        hint.text = "Test tools. Not part of the facility's record.";
        hint.color = FacilityUi.Dim;
        status = FacilityUi.Text(panel, "Status", 24, 94, w - 48, 32, 28, TextAlignmentOptions.TopLeft);
        FacilityUi.Rule(panel, 24, 132, w - 48);

        var list = new System.Collections.Generic.List<FacilityUi.Row>();
        float y = 146f;
        const float quarter = (w - 48f - 3f * gap) / 4f, half = (w - 48f - gap) / 2f;
        Caption("CREDIT KNOWLEDGE");
        for (int i = 0; i < Grants.Length; i++)
            list.Add(FacilityUi.MakeRow(panel, "Row", 24f + i * (quarter + gap), y, quarter, rowH, Grants[i].label.Length > 7 ? 22 : 26, Grants[i].label));
        y += rowH + gap;
        refillRow = FacilityUi.MakeRow(panel, "Row_Refill", 24, y, w - 48, rowH, 30, "REFILL DESK POWER"); y += rowH + gap;
        interferenceRow = FacilityUi.MakeRow(panel, "Row_Interference", 24, y, w - 48, rowH, 30, "TRIGGER INTERFERENCE"); y += rowH + gap;
        roomRow = FacilityUi.MakeRow(panel, "Row_Room", 24, y, w - 48, rowH, 30, RoomLabel); y += rowH + gap;
        oddRow = FacilityUi.MakeRow(panel, "Row_Odd", 24, y, w - 48, rowH, 30, OddLabel); y += rowH + gap;
        faultRow = FacilityUi.MakeRow(panel, "Row_Fault", 24, y, w - 48, rowH, 30, "TRIGGER CONTROL FAULT"); y += rowH + gap;
        Caption("BRING THE SUBJECT TO");
        emotionRows = new FacilityUi.Row[EmotionCatalog.Count];
        for (int i = 0; i < emotionRows.Length; i++)
        {
            const float third = (w - 48f - 2f * gap) / 3f;
            emotionRows[i] = FacilityUi.MakeRow(panel, "Row_Emotion" + i, 24f + i % 3 * (third + gap), y + i / 3 * (rowH + gap), third, rowH, 26, EmotionCatalog.Name((Emotion)i));
        }
        list.AddRange(emotionRows);
        y += 2 * (rowH + gap);
        pieceRow = FacilityUi.MakeRow(panel, "Row_Pieces", 24, y, half, rowH, 26, "OPEN 5 FRAGMENTS");
        wholeRow = FacilityUi.MakeRow(panel, "Row_Whole", 24 + half + gap, y, half, rowH, 26, "OPEN WHOLE FILE");
        y += rowH + gap;
        Caption("GAME OVER: PLAY THE ENDING OF SCP-");
        endingRows = new FacilityUi.Row[4];
        for (int i = 0; i < 4; i++)
        {
            endingRows[i] = FacilityUi.MakeRow(panel, "Row_Ending" + i, 24f + i * (quarter + gap), y, quarter, rowH, 30, SubjectCatalog.Of((SubjectId)i).Code);
        }
        list.AddRange(endingRows);
        y += rowH + gap;
        toldRow = FacilityUi.MakeRow(panel, "Row_Told", 24, y, w - 48, rowH, 30, ToldLabel); y += rowH + gap;
        lostRow = FacilityUi.MakeRow(panel, "Row_Lost", 24, y, w - 48, rowH, 30, LostLabel); y += rowH + gap;
        authorizeRow = FacilityUi.MakeRow(panel, "Row_Authorize", 24, y, w - 48, rowH, 30, "AUTHORIZE ALL NODES"); y += rowH + gap;
        wipeRow = FacilityUi.MakeRow(panel, "Row_Wipe", 24, y, w - 48, rowH, 30, "WIPE PROGRESS"); y += rowH + gap;
        closeRow = FacilityUi.MakeRow(panel, "Row_Close", 24, y, w - 48, rowH, 30, "[F1]  CLOSE"); y += rowH + gap;
        list.AddRange(new[] { refillRow, interferenceRow, roomRow, oddRow, faultRow, pieceRow, wholeRow, toldRow, lostRow, authorizeRow, wipeRow, closeRow });
        rows = list.ToArray();
        log = FacilityUi.Text(panel, "Log", 24, y + 4, w - 48, 34, 26, TextAlignmentOptions.TopLeft);
        scanlines = FacilityUi.ScanlineOverlay(panel, 0.35f);
        canvas.gameObject.SetActive(false);

        void Caption(string text)
        {
            var caption = FacilityUi.Text(panel, "Caption", 24, y + 2f, w - 48, 30, 24, TextAlignmentOptions.TopLeft);
            caption.text = text;
            caption.color = FacilityUi.Dim;
            y += 34f;
        }
    }

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }
}
