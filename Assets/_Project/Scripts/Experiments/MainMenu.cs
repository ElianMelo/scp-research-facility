using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The main menu, which is a room at Site-19. On a television there is what any game has: play, settings, credits and
/// quit. PLAY goes along the wall to the case board, where everything that belongs to the game is: which subject goes
/// through which protocol (CaseBoard), the upgrades on the mainframe's monitor (ResearchGridScreen, live on its glass)
/// and the SCP files in their folders on the desk under it (ScpFileScreen).
/// This sees to it that one of them has the player at a time, and sends the eyes from one to another (MenuCamera): only
/// then do they move. Esc goes back a step wherever one is.
/// Built by Tools → Experiments → Build Main Menu.
/// </summary>
public class MainMenu : MonoBehaviour
{
    /// <summary>Set by whoever loads the menu: where it opens (a run report asks for the board, or the upgrades).</summary>
    public static MenuPlace OpenOn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => OpenOn = MenuPlace.Title;

    [SerializeField] MenuCamera view;
    [SerializeField] WorldScreen television, monitor;
    [SerializeField] CaseBoard board;
    [SerializeField] MenuGuest guest;
    [Tooltip("A still of each pairing from its chamber's camera: protocol × 4 + subject.")]
    [SerializeField] Texture[] stills;

    TitleScreen title;
    SettingsScreen settings;
    CreditsScreen credits;
    ResearchGridScreen grid;
    ScpFileScreen files;
    TextMeshProUGUI hints, line, version;
    CanvasGroup words;
    bool busy;
    MenuPlace hintsFor;

    public void Configure(MenuCamera eyes, WorldScreen tv, WorldScreen mainframe, CaseBoard caseBoard, MenuGuest outside, Texture[] pairings)
    {
        view = eyes; television = tv; monitor = mainframe; board = caseBoard; guest = outside; stills = pairings;
    }

    void Start()
    {
        // Rooms may leave the cursor hidden or locked, and the game paused; the menu needs neither.
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Time.timeScale = 1f;
        AudioListener.pause = false;

        System.Func<Vector2> onTv = () => television.Pointer(view.Eye);
        title = new TitleScreen(Sheet("Title"), onTv, stills, Picked, () => television.Tear(0.5f));
        settings = new SettingsScreen(Sheet("Settings"), onTv, false);
        credits = new CreditsScreen(Sheet("Credits"), onTv);
        settings.Closed += BackToTitle;
        credits.Closed += BackToTitle;

        grid = gameObject.AddComponent<ResearchGridScreen>();
        grid.Embed(monitor.Root, () => monitor.Pointer(view.Eye));
        grid.Closed += () => StartCoroutine(ToBoard());
        files = gameObject.AddComponent<ScpFileScreen>();
        files.Closed += () => StartCoroutine(ToBoard());

        board.Back += () => StartCoroutine(ToTitle());
        board.Upgrades += () => StartCoroutine(ToUpgrades());
        board.Files += () => StartCoroutine(ToFiles());
        board.Begin += (s, p) => StartCoroutine(BeginRun(p));
        board.Training += () => StartCoroutine(BeginTraining());

        BuildWords();
        Loc.Changed += Reword;

        var place = OpenOn;
        OpenOn = MenuPlace.Title;
        if (place is not (MenuPlace.Board or MenuPlace.Upgrades)) place = MenuPlace.Title;
        view.Stand(place);
        television.Live = place == MenuPlace.Title;
        monitor.Live = place == MenuPlace.Upgrades;
        if (place == MenuPlace.Upgrades) grid.Open();
        else if (place == MenuPlace.Board) board.Enter();
        Reword();
        StartCoroutine(view.Fade(0f, 0.7f));
    }

    void OnDestroy()
    {
        Loc.Changed -= Reword;
        title?.Drop();
        settings?.Drop();
    }

    RectTransform Sheet(string name)
    {
        return FacilityUi.Panel(television.Root, name, 0, 0, SettingsScreen.Wide, SettingsScreen.High, FacilityUi.Background, false);
    }

    void Update()
    {
        title.Work(!busy && view.At == MenuPlace.Title && !FacilityUi.ModalOpen);
        if (!busy)
        {
            settings.Work();
            credits.Work();
            if (view.At == MenuPlace.Board) board.Work(view.Eye);
        }
        bool shown = !busy && view.At is MenuPlace.Title or MenuPlace.Board && !files.IsOpen;
        words.alpha = Mathf.MoveTowards(words.alpha, shown ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        string now = view.At == MenuPlace.Board && board.Line != "" ? $"> {board.Line}{FacilityUi.Caret}" : "";
        if (line.text != now) line.text = now;
        if (hintsFor != view.At) Reword();
    }

    // ---------------------------------------------------------------- from place to place

    void Picked(TitleScreen.Choice choice)
    {
        if (busy) return;
        UiSounds.Open();
        switch (choice)
        {
            case TitleScreen.Choice.Play: StartCoroutine(ToBoard()); break;
            case TitleScreen.Choice.Settings: StartCoroutine(ToScreen(true)); break;
            case TitleScreen.Choice.Credits: StartCoroutine(ToScreen(false)); break;
            default: StartCoroutine(Quit()); break;
        }
    }

    IEnumerator ToScreen(bool toSettings)
    {
        busy = true;
        television.Tear();
        title.Close();
        if (toSettings) settings.Open(); else credits.Open();
        yield return view.Go(MenuPlace.Screen);
        busy = false;
    }

    void BackToTitle() => StartCoroutine(ToTitle());

    IEnumerator ToTitle()
    {
        busy = true;
        board.Leave();
        television.Live = true;
        if (!title.IsOpen) { television.Tear(); title.Open(); }
        if (view.At != MenuPlace.Screen) guest.Unseen();
        yield return view.Go(MenuPlace.Title);
        busy = false;
    }

    IEnumerator ToBoard()
    {
        busy = true;
        // Out of a file it was dark.
        if (view.At == MenuPlace.Files) StartCoroutine(view.Fade(0f, 0.35f));
        yield return view.Go(MenuPlace.Board);
        // What can't be seen from there isn't drawn.
        television.Live = false;
        monitor.Live = false;
        board.Enter();
        busy = false;
    }

    IEnumerator ToUpgrades()
    {
        busy = true;
        board.Leave();
        monitor.Live = true;
        grid.Open();
        yield return view.Go(MenuPlace.Upgrades);
        busy = false;
    }

    IEnumerator ToFiles()
    {
        busy = true;
        board.Leave();
        yield return view.Go(MenuPlace.Files);
        yield return view.Fade(1f, 0.2f);
        files.Open(board.Subject);
        busy = false;
    }

    // ---------------------------------------------------------------- away from here

    /// <summary>The order is stamped, and the eyes go into the still until it is the chamber.</summary>
    IEnumerator BeginRun(Protocol protocol)
    {
        busy = true;
        string scene = SubjectCatalog.Of(protocol).Scene;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            board.Withdraw($"{scene} IS NOT IN THE BUILD SETTINGS.");
            UiSounds.Buzz();
            busy = false;
            yield break;
        }
        yield return board.Certify();
        board.Leave();
        if (!GameSettings.MenuCuts.On)
        {
            var (position, rotation, fov) = board.IntoTheStill();
            StartCoroutine(view.Travel(position, rotation, fov, 1.5f));
            yield return new WaitForSecondsRealtime(0.85f);
        }
        yield return view.Fade(1f, 0.55f);
        // Whoever has never run anything is shown how, first.
        if (TrainingRun.Due) { TrainingRun.Begin(true); scene = TrainingRun.Scene; }
        SceneManager.LoadScene(scene);
    }

    /// <summary>The training that is pinned to the board, for whoever wants it.</summary>
    IEnumerator BeginTraining()
    {
        if (busy) yield break;
        busy = true;
        UiSounds.Page();
        board.Leave();
        yield return view.Fade(1f, 0.55f);
        TrainingRun.Begin(false);
        SceneManager.LoadScene(TrainingRun.Scene);
    }

    /// <summary>The tube goes out.</summary>
    IEnumerator Quit()
    {
        busy = true;
        television.Tear();
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
        {
            television.Power = 1f - t;
            yield return null;
        }
        television.Power = 0f;
        GameSettings.Save();
        yield return view.Fade(1f, 0.35f);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- the words along the bottom

    void BuildWords()
    {
        var canvas = FacilityUi.Canvas("MenuWords", 20, transform);
        words = canvas.gameObject.AddComponent<CanvasGroup>();
        words.alpha = 0f;
        words.blocksRaycasts = false;
        // On any shape of screen they stay in its corners.
        TextMeshProUGUI Corner(string name, float side, float size, TextAlignmentOptions align)
        {
            var text = FacilityUi.Text(canvas, name, 0, 0, 1500, 40, size, align);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(side, 0f);
            text.rectTransform.anchoredPosition = new Vector2(side < 0.4f ? 36f : side > 0.6f ? -36f : 0f, 22f);
            return text;
        }
        hints = Corner("Hints", 1f, 28f, TextAlignmentOptions.BottomRight);
        hints.color = FacilityUi.Dim;
        version = Corner("Version", 0f, 24f, TextAlignmentOptions.BottomLeft);
        version.color = FacilityUi.Dim * 0.7f;
        version.text = "V" + Application.version;
        line = Corner("Line", 0f, 34f, TextAlignmentOptions.BottomLeft);
        line.rectTransform.anchoredPosition = new Vector2(36f, 52f);
    }

    void Reword()
    {
        hintsFor = view.At;
        hints.text = view.At == MenuPlace.Board
                ? $"[1-4] {Loc.T("PROTOCOL")}   [Q E] {Loc.T("SUBJECT")}   [R] {Loc.T("UPGRADES")}   [F] {Loc.T("FILES")}   [T] {Loc.T("TRAINING")}   [ENTER] {Loc.T("PICK")}   [ESC] {Loc.T("BACK")}"
                : $"[{Loc.T("ARROWS")}] {Loc.T("NAVIGATE")}   [ENTER] {Loc.T("CONFIRM")}";
    }
}
