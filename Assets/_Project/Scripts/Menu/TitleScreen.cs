using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// What is on the television when the game starts: its name, PLAY, SETTINGS, CREDITS and QUIT GAME, and behind them,
/// hardly to be made out, one chamber's camera after another. Everything that belongs to the game itself (the
/// experiments, the upgrades, the files) is behind PLAY, on the case board.
/// </summary>
public class TitleScreen
{
    public enum Choice { Play, Settings, Credits, Quit }

    static readonly string[] names = { "PLAY", "SETTINGS", "CREDITS", "QUIT GAME" };

    readonly RectTransform root;
    readonly Func<Vector2> pointer;
    readonly Texture[] stills;
    readonly Action<Choice> pick;
    readonly Action turned;
    readonly FacilityUi.Row[] rows = new FacilityUi.Row[names.Length];
    readonly RawImage feed;
    readonly TextMeshProUGUI status, clock;
    int selected;
    Vector2 lastPointer;
    float next;
    int opened = -1;

    public bool IsOpen => root.gameObject.activeSelf;

    /// <summary>root is 1440×1080. turned: the camera behind it has changed.</summary>
    public TitleScreen(RectTransform root, Func<Vector2> pointer, Texture[] stills, Action<Choice> pick, Action turned)
    {
        this.root = root; this.pointer = pointer; this.stills = stills; this.pick = pick; this.turned = turned;
        feed = new GameObject("Feed", typeof(RectTransform)).AddComponent<RawImage>();
        FacilityUi.Place(feed.rectTransform, root, 0, 0, 1440, 1080);
        feed.raycastTarget = false;
        // The words are easier to read than the picture: it is darkest under them.
        for (int i = 0; i < 12; i++) FacilityUi.Panel(root, "Shade", 0, 0, 340 + i * 60, 1080, new Color(0.004f, 0.012f, 0.008f, 0.14f), false);

        var scp = FacilityUi.Text(root, "Title", 104, 92, 900, 200, 230, TextAlignmentOptions.TopLeft);
        scp.text = "<b>SCP</b>";
        scp.characterSpacing = 6f;
        var name = FacilityUi.Text(root, "Name", 108, 282, 1200, 90, 88, TextAlignmentOptions.TopLeft);
        name.text = "RESEARCH FACILITY";
        name.characterSpacing = 4f;
        FacilityUi.Rule(root, 108, 384, 700);
        for (int i = 0; i < names.Length; i++) rows[i] = FacilityUi.MakeRow(root, "Row_" + names[i], 104, 430 + i * 112, 640, 94, 72, "");
        status = FacilityUi.Text(root, "Status", 108, 916, 1224, 40, 38, TextAlignmentOptions.TopLeft);
        status.color = FacilityUi.Dim;
        FacilityUi.Rule(root, 108, 964, 1224);
        var motto = FacilityUi.Text(root, "Motto", 108, 978, 800, 40, 36, TextAlignmentOptions.TopLeft);
        motto.text = "SECURE. CONTAIN. PROTECT.";
        motto.color = FacilityUi.Dim;
        clock = FacilityUi.Text(root, "Clock", 832, 978, 500, 40, 36, TextAlignmentOptions.TopRight);
        clock.color = FacilityUi.Dim;
        Loc.Changed += Paint;
        Turn();
        Paint();
    }

    public void Drop() => Loc.Changed -= Paint;

    public void Open()
    {
        root.gameObject.SetActive(true);
        opened = Time.frameCount;
        Paint();
    }

    public void Close() => root.gameObject.SetActive(false);

    void Paint()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].Text = Loc.T(names[i]);
            rows[i].Paint(i == selected);
            // A long word still goes in its row.
            rows[i].Label.fontSize = 72f;
            float wide = rows[i].Label.GetPreferredValues(rows[i].Label.text).x, room = rows[i].Label.rectTransform.sizeDelta.x;
            if (wide > room) rows[i].Label.fontSize = 72f * room / wide;
        }
        status.text = $"{Loc.T("KNOWLEDGE")} <color={FacilityUi.GreenHex}>{FacilityUi.Num(ResearchProgress.Knowledge)}</color>   {Loc.T("RUNS")} <color={FacilityUi.GreenHex}>{ResearchProgress.Runs}</color>";
    }

    /// <summary>The next chamber: one that the player is cleared for, with a subject they are cleared for.</summary>
    void Turn()
    {
        next = Time.unscaledTime + UnityEngine.Random.Range(6f, 10f);
        if (stills == null || stills.Length == 0) { feed.color = Color.black; return; }
        for (int k = 0; k < 24; k++)
        {
            int i = UnityEngine.Random.Range(0, stills.Length);
            if (stills[i] == null || stills[i] == feed.texture) continue;
            if (!SubjectCatalog.Cleared((SubjectId)(i % SubjectCatalog.SubjectCount)) || !SubjectCatalog.Cleared((Protocol)(i / SubjectCatalog.SubjectCount))) continue;
            feed.texture = stills[i];
            return;
        }
    }

    /// <summary>Every frame; listens is off while something else has the player.</summary>
    public void Work(bool listens)
    {
        if (!IsOpen) return;
        if (Time.unscaledTime > next) { Turn(); turned?.Invoke(); }
        feed.color = Color.white * 0.78f * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 31f));
        clock.text = DateTime.Now.ToString("dd/MM/yyyy  HH:mm:ss");
        if (!listens || Time.frameCount == opened) return;

        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        int before = selected;
        bool go = false;
        if (keyboard != null)
        {
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) selected = (selected + 1) % rows.Length;
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) selected = (selected + rows.Length - 1) % rows.Length;
            // Esc never closes the game by itself: it goes to where that is.
            if (keyboard.escapeKey.wasPressedThisFrame) selected = (int)Choice.Quit;
            go = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame;
        }
        if (mouse != null && !FacilityUi.PointerCaptured(mouse.position.ReadValue()))
        {
            var at = pointer();
            for (int i = 0; i < rows.Length; i++)
            {
                if (!rows[i].Contains(at)) continue;
                if ((at - lastPointer).sqrMagnitude > 0.5f) selected = i;
                if (mouse.leftButton.wasPressedThisFrame) { selected = i; go = true; }
            }
            lastPointer = at;
        }
        if (selected != before) { UiSounds.Tick(); Paint(); }
        if (go) pick((Choice)selected);
    }
}
