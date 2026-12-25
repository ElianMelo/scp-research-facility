using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The tutorial messages of a room, out of the way until they are asked for: one line in the corner, and H opens
/// the whole list over it (the keys, how the room's countermeasure station is worked, where a run is ended) and
/// closes it again. With the tutorial switched off on the pause screen (GameSettings.Tutorial) neither is there.
/// </summary>
public class TutorialHud : MonoBehaviour
{
    const float Width = 600f, Margin = 24f, Pad = 20f, Line = 29f, KeyWide = 112f;

    /// <summary>The keys as the player has them (GameKeys), and what they do.</summary>
    static (string key, string does)[] Keys => new[]
    {
        (Loc.T("MOUSE"), "LOOK ABOUT"),
        (GameKeys.Name(GameKey.Forward) + Tie + GameKeys.Name(GameKey.Left) + Tie + GameKeys.Name(GameKey.Back) + Tie + GameKeys.Name(GameKey.Right), "WALK"),
        (GameKeys.Name(GameKey.Grab), "PRESS, OR HOLD ON TO"), (Loc.T("WHEEL"), "WORK WHAT IS HELD OR LOOKED AT"), (GameKeys.Name(GameKey.ByHand), "MOVE IT BY HAND"),
        (GameKeys.Name(GameKey.CloserLook), "CLOSER LOOK"), (GameKeys.Name(GameKey.LeanLeft) + " " + GameKeys.Name(GameKey.LeanRight), "LEAN"),
        (GameKeys.Name(GameKey.Duck), "DUCK"), (GameKeys.Name(GameKey.Flashlight), "FLASHLIGHT"), (GameKeys.Name(GameKey.ReadFile), "READ THE FILES"), ("ESC", "PAUSE AND SETTINGS"),
    };

    /// <summary>Four letters stand together, WASD; longer names need room between them.</summary>
    static string Tie => GameKeys.Name(GameKey.Forward).Length + GameKeys.Name(GameKey.Left).Length + GameKeys.Name(GameKey.Back).Length + GameKeys.Name(GameKey.Right).Length > 4 ? " " : "";

    // Opened once, it is still open in the next run.
    static bool open;

    OperatorInteraction interaction;
    RunController run;
    RectTransform canvas, prompt, panel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => open = false;

    void Start()
    {
        interaction = FindFirstObjectByType<OperatorInteraction>();
        run = FindFirstObjectByType<RunController>();
        Build();
        Refresh();
        Loc.Changed += Rebuild;
        GameKeys.Changed += Rebuild;
    }

    void OnDestroy()
    {
        Loc.Changed -= Rebuild;
        GameKeys.Changed -= Rebuild;
    }

    /// <summary>Another language, or other keys.</summary>
    void Rebuild()
    {
        Destroy(canvas.gameObject);
        Build();
        Refresh();
    }

    void Update()
    {
        // Switched off and on again, it starts closed.
        if (!GameSettings.Tutorial) open = false;
        else if (Wanted && GameKeys.Pressed(GameKey.Tutorial))
        {
            open = !open;
            if (open) UiSounds.Open(); else UiSounds.Tick();
        }
        Refresh();
    }

    /// <summary>Not under the pause screen or a report, nor in an ending; and in the training there is somebody to say it all.</summary>
    bool Wanted => GameSettings.Tutorial && !TrainingRun.On && !FacilityUi.ModalOpen && (interaction == null || !interaction.Locked) && (run == null || !run.Over);

    void Refresh()
    {
        bool shown = Wanted;
        if (prompt.gameObject.activeSelf != (shown && !open)) prompt.gameObject.SetActive(shown && !open);
        if (panel.gameObject.activeSelf != (shown && open)) panel.gameObject.SetActive(shown && open);
    }

    // ---------------------------------------------------------------- layout

    void Build()
    {
        canvas = FacilityUi.Canvas("TutorialCanvas", 9, transform);
        var backing = new Color(0.012f, 0.03f, 0.02f, 0.82f);

        const float low = 38f;
        prompt = FacilityUi.Panel(canvas, "Prompt", 0, 0, 100, low, backing, false);
        var line = FacilityUi.Text(prompt, "Text", 12, 0, 400, low, 26, TextAlignmentOptions.Left);
        line.color = FacilityUi.Dim;
        line.text = $"<color={FacilityUi.GreenHex}>[{GameKeys.Name(GameKey.Tutorial)}]</color>  {Loc.T("SHOW TUTORIAL")}";
        Corner(prompt, line.preferredWidth + 24f, low);

        panel = FacilityUi.Panel(canvas, "Tutorial", 0, 0, Width, 100, FacilityUi.PanelColor, true);
        const float inside = Width - Pad * 2f;
        float y = 14f;
        FacilityUi.Text(panel, "Title", Pad, y, inside, 36, 34, TextAlignmentOptions.Left).text = Loc.T("TUTORIAL");
        var close = FacilityUi.Text(panel, "Close", Pad, y, inside, 36, 26, TextAlignmentOptions.Right);
        close.color = FacilityUi.Dim;
        close.text = $"<color={FacilityUi.GreenHex}>[{GameKeys.Name(GameKey.Tutorial)}]</color>  {Loc.T("HIDE")}";
        y += 44f;
        FacilityUi.Rule(panel, Pad, y, inside);
        y += 10f;

        foreach (var (key, does) in Keys)
        {
            var name = FacilityUi.Text(panel, "Key", Pad, y, KeyWide, Line, 26, TextAlignmentOptions.Left);
            name.text = $"[{key}]";
            Fit(name, KeyWide - 8f);
            var text = FacilityUi.Text(panel, "Does", Pad + KeyWide, y, inside - KeyWide, Line, 26, TextAlignmentOptions.Left);
            text.color = FacilityUi.Dim;
            text.text = Loc.T(does);
            Fit(text, inside - KeyWide);
            y += Line;
        }

        var notes = new StringBuilder();
        var threat = FindFirstObjectByType<ContainmentInterference>();
        if (threat != null && threat.Station != null)
        {
            notes.Append($"<color={FacilityUi.GreenHex}>{Loc.T("AN ANOMALY")}</color>  {Loc.T("STOP THE EXPERIMENT, THEN GO TO THE STATION ON THE WALL.")}\n");
            notes.Append($"<color={FacilityUi.GreenHex}>{Loc.T(threat.Station.Procedure)}</color>  {Loc.T(threat.Station.Task).ToUpperInvariant()}. {Loc.T("GREEN IS RIGHT.")}\n");
        }
        notes.Append($"<color={FacilityUi.GreenHex}>{Loc.T("SOMEBODY OUT THERE")}</color>  {Loc.F("HOLD THE FLASHLIGHT ON IT [{0}] UNTIL IT IS GONE. THE SUBJECT CALMS DOWN A LITTLE.", GameKeys.Name(GameKey.Flashlight))}\n");
        notes.Append($"<color={FacilityUi.GreenHex}>{Loc.T("NEW EMOTIONS")}</color>  {Loc.F("THE FIRST TIME THAT ANYTHING ON THE DESK BRINGS ONE OUT PAYS A PACK OF KNOWLEDGE: [{0}] [2].", GameKeys.Name(GameKey.ReadFile))}\n");
        if (FindFirstObjectByType<EndRunButton>() != null)
            notes.Append($"<color={FacilityUi.GreenHex}>{Loc.T("END THE RUN")}</color>  {Loc.T("HOLD DOWN THE RED BUTTON ON THE RIGHT OF THE DESK.")}");
        if (notes.Length > 0)
        {
            y += 8f;
            FacilityUi.Rule(panel, Pad, y, inside);
            y += 10f;
            var text = FacilityUi.Text(panel, "Notes", Pad, y, inside, 100, 24, TextAlignmentOptions.TopLeft);
            text.color = FacilityUi.Dim;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.paragraphSpacing = 14f;
            text.text = notes.ToString();
            float tall = text.GetPreferredValues(text.text, inside, 0f).y;
            text.rectTransform.sizeDelta = new Vector2(inside, tall);
            y += tall;
        }
        Corner(panel, Width, y + 16f);
    }

    /// <summary>A long word still goes in its column, a little smaller.</summary>
    static void Fit(TMP_Text text, float room)
    {
        float wide = text.GetPreferredValues(text.text).x;
        if (wide > room) text.fontSize *= room / wide;
    }

    /// <summary>Stands a panel in the lower left corner of the screen, however tall that is.</summary>
    static void Corner(RectTransform rect, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(Margin, Margin);
        rect.sizeDelta = new Vector2(width, height);
    }
}
