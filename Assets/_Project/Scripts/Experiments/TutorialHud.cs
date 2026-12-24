using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The tutorial messages of a room, out of the way until they are asked for: one line in the corner, and H opens
/// the whole list over it (the keys, how the room's countermeasure station is worked, where a run is ended) and
/// closes it again. With the tutorial switched off on the pause screen (GameSettings.Tutorial) neither is there.
/// </summary>
public class TutorialHud : MonoBehaviour
{
    const float Width = 520f, Margin = 24f, Pad = 20f, Line = 29f;

    static readonly (string key, string does)[] Keys =
    {
        ("MOUSE", "LOOK ABOUT"), ("WASD", "WALK"), ("LMB", "PRESS, OR HOLD ON TO"), ("WHEEL", "WORK WHAT IS HELD OR LOOKED AT"), ("RMB", "MOVE IT BY HAND"),
        ("SPACE", "CLOSER LOOK"), ("Q E", "LEAN"), ("C", "DUCK"), ("F", "FLASHLIGHT"), ("ESC", "PAUSE AND SETTINGS"),
    };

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
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        // Switched off and on again, it starts closed.
        if (!GameSettings.Tutorial) open = false;
        else if (Wanted && keyboard != null && keyboard.hKey.wasPressedThisFrame)
        {
            open = !open;
            if (open) UiSounds.Open(); else UiSounds.Tick();
        }
        Refresh();
    }

    /// <summary>Not under the pause screen or a report, nor in an ending.</summary>
    bool Wanted => GameSettings.Tutorial && !FacilityUi.ModalOpen && (interaction == null || !interaction.Locked) && (run == null || !run.Over);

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
        line.text = $"<color={FacilityUi.GreenHex}>[H]</color>  SHOW TUTORIAL";
        Corner(prompt, line.preferredWidth + 24f, low);

        panel = FacilityUi.Panel(canvas, "Tutorial", 0, 0, Width, 100, FacilityUi.PanelColor, true);
        const float inside = Width - Pad * 2f;
        float y = 14f;
        FacilityUi.Text(panel, "Title", Pad, y, inside, 36, 34, TextAlignmentOptions.Left).text = "TUTORIAL";
        var close = FacilityUi.Text(panel, "Close", Pad, y, inside, 36, 26, TextAlignmentOptions.Right);
        close.color = FacilityUi.Dim;
        close.text = $"<color={FacilityUi.GreenHex}>[H]</color>  HIDE";
        y += 44f;
        FacilityUi.Rule(panel, Pad, y, inside);
        y += 10f;

        foreach (var (key, does) in Keys)
        {
            FacilityUi.Text(panel, "Key", Pad, y, 110, Line, 26, TextAlignmentOptions.Left).text = $"[{key}]";
            var text = FacilityUi.Text(panel, "Does", Pad + 112, y, inside - 112, Line, 26, TextAlignmentOptions.Left);
            text.color = FacilityUi.Dim;
            text.text = does;
            y += Line;
        }

        var notes = new StringBuilder();
        var threat = FindFirstObjectByType<ContainmentInterference>();
        if (threat != null && threat.Station != null)
            notes.Append($"<color={FacilityUi.GreenHex}>{threat.Station.Procedure} STATION</color>  {threat.Station.Task.ToUpperInvariant()}. GREEN IS RIGHT.\n");
        if (FindFirstObjectByType<EndRunButton>() != null)
            notes.Append($"<color={FacilityUi.GreenHex}>END THE RUN</color>  HOLD DOWN THE RED BUTTON ON THE RIGHT OF THE DESK.");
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

    /// <summary>Stands a panel in the lower left corner of the screen, however tall that is.</summary>
    static void Corner(RectTransform rect, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(Margin, Margin);
        rect.sizeDelta = new Vector2(width, height);
    }
}
