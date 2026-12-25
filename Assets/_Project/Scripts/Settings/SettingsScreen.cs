using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The settings, on a facility screen of 1440×1080: on the television in the main menu, and over the pause screen of
/// a run. Six pages behind tabs. A row is a switch or a choice (click its arrows, or left and right), a bar that is
/// dragged, a pair of keys, or something to press. Everything is carried out at once and kept, but for the window's
/// size, which is only kept if the player says so in time.
/// A new option is a Pref in GameSettings and a line in one of the pages here.
/// </summary>
public class SettingsScreen
{
    public const float Wide = 1440f, High = 1080f;
    const float Left = 72f, Across = Wide - Left * 2f, Top = 222f, Tall = 668f, RowHigh = 50f, Gap = 6f;
    const float ValueX = 742f, ValueWide = Across - ValueX - 20f, BarWide = ValueWide - 116f;

    enum Kind { Heading, Choice, Bar, Keys, Press }

    class Row
    {
        public Kind kind;
        public string name, about;
        public RectTransform rect;
        public Image back;
        public TextMeshProUGUI label, value;
        public Func<bool> open = () => true;
        // A choice.
        public Func<string[]> options;
        public Func<int> at;
        public Action<int> pick;
        public RectTransform pips;
        // A bar.
        public Pref pref;
        public float step;
        public Func<string> reading;
        public RectTransform bar, fill;
        public Action heard;
        // Keys.
        public GameKey key;
        public RectTransform[] boxes;
        public TextMeshProUGUI[] names;
        // Something to press.
        public Action press;
    }

    static readonly string[] pages = { "GAME", "DISPLAY", "GRAPHICS", "AUDIO", "CONTROLS", "LANGUAGE" };
    // The page looked at last, for the next time.
    static int page;

    readonly RectTransform root;
    readonly Func<Vector2> pointer;
    readonly bool inRun;
    readonly List<Row> rows = new List<Row>();
    readonly List<(RectTransform rect, Image back, TextMeshProUGUI text)> tabs = new List<(RectTransform, Image, TextMeshProUGUI)>();
    RectTransform view, content, thumb, box;
    TextMeshProUGUI title, corner, about, hints, boxText;
    FacilityUi.Row yes, no;
    RawImage scanlines;

    int selected, slot;
    float scroll, scrollTo, tall;
    Row dragged;
    Vector2 lastPointer;
    int busyFrame = -1;
    string notice;
    float noticeUntil;
    float frames, framesAt;
    int counted;

    // The question over it.
    Action agreed, refused;
    Func<string> question;
    float answerBy;
    bool onYes;

    // The window as it is being chosen.
    Vector2Int size;
    int mode;

    public bool IsOpen { get; private set; }
    public event Action Closed;

    /// <summary>root is 1440×1080; pointer says where the mouse is on whatever it is drawn on.</summary>
    public SettingsScreen(RectTransform root, Func<Vector2> pointer, bool inRun)
    {
        this.root = root; this.pointer = pointer; this.inRun = inRun;
        Build();
        root.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- open and close

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        busyFrame = Time.frameCount;
        root.gameObject.SetActive(true);
        size = GraphicsQuality.Size;
        mode = GameSettings.WindowMode.Index;
        Loc.Changed += Reword;
        Turn(page, false);
    }

    public void Close()
    {
        if (!IsOpen) return;
        if (question != null) Answer(false);
        GameKeys.Stop();
        IsOpen = false;
        Loc.Changed -= Reword;
        GameSettings.Save();
        root.gameObject.SetActive(false);
        Closed?.Invoke();
    }

    /// <summary>For when whatever it is on goes.</summary>
    public void Drop()
    {
        Loc.Changed -= Reword;
        GameKeys.Stop();
    }

    // ---------------------------------------------------------------- the pages

    static string[] OnOff => new[] { Loc.T("OFF"), Loc.T("ON") };
    static string[] Words(params string[] words) => words.Select(Loc.T).ToArray();

    void Heading(string name) => rows.Add(new Row { kind = Kind.Heading, name = name });

    Row Choose(string name, string about, Func<string[]> options, Func<int> at, Action<int> pick)
    {
        var row = new Row { kind = Kind.Choice, name = name, about = about, options = options, at = at, pick = pick };
        rows.Add(row);
        return row;
    }

    Row Choose(string name, string about, Pref pref, Func<string[]> options) => Choose(name, about, options, () => pref.Index, i => pref.Index = i);
    Row Switch(string name, string about, Pref pref) => Choose(name, about, pref, () => OnOff);

    Row Bar(string name, string about, Pref pref, float step, Func<string> reading)
    {
        var row = new Row { kind = Kind.Bar, name = name, about = about, pref = pref, step = step, reading = reading };
        rows.Add(row);
        return row;
    }

    Row Percent(string name, string about, Pref pref, float step = 0.05f) => Bar(name, about, pref, step, () => $"{Mathf.RoundToInt(pref.Value * 100f)} %");

    Row Press(string name, string about, Action press)
    {
        var row = new Row { kind = Kind.Press, name = name, about = about, press = press };
        rows.Add(row);
        return row;
    }

    void List()
    {
        switch (page)
        {
            case 0:
                Switch("TUTORIAL MESSAGES", "THE LINE THAT OFFERS THE TUTORIAL IN A ROOM, AND HOW A CONTROL IS WORKED BESIDE ITS NAME.", GameSettings.TutorialPref);
                Switch("CAPTIONS", "WHAT IS SAID WHEN CONTAINMENT IS LOST IS ALSO WRITTEN.", GameSettings.Captions);
                Switch("CROSSHAIR", "THE DOT IN THE MIDDLE OF THE VIEW, AND THE RING OVER WHAT IS IN REACH.", GameSettings.Crosshair);
                Heading("COMFORT");
                Percent("CAMERA SHAKE", "HOW MUCH THE VIEW TREMBLES WHEN THE SUBJECT GETS INTO THE ROOM. NOTHING IS LOST WITHOUT IT.", GameSettings.Shake, 0.1f);
                Switch("REDUCE FLASHING", "LAMPS SINK AND RISE INSTEAD OF STUTTERING, AND SCREENS HARDLY TEAR.", GameSettings.CalmLights);
                Choose("MENU CAMERA", "BETWEEN THE PLACES OF THE MAIN MENU THE CAMERA TRAVELS, OR THE PICTURE CUTS.", GameSettings.MenuCuts, () => Words("TRAVEL", "CUT"));
                if (inRun) break;
                Heading("RECORDS");
                Press("ERASE ALL PROGRESS", "KNOWLEDGE, RESEARCH, SESSIONS AND SCP FILES ARE LOST FOR GOOD. SETTINGS STAY.", () =>
                    Ask(() => Loc.T("ERASE ALL RESEARCH, SESSIONS AND FILES?\nTHIS CANNOT BE UNDONE."), "ERASE", "KEEP", 0f, () => { ResearchProgress.Wipe(); Say(Loc.T("ALL PROGRESS HAS BEEN ERASED.")); UiSounds.Stamp(); }, null));
                break;
            case 1:
                Choose("DISPLAY MODE", "BORDERLESS CHANGES OVER TO OTHER WINDOWS FASTEST. TAKES EFFECT WITH APPLY.", () => Words("BORDERLESS", "FULLSCREEN", "WINDOWED"), () => mode, i => mode = i);
                Choose("RESOLUTION", "THE SIZE OF THE PICTURE. THE DISPLAY'S OWN IS THE SHARPEST. TAKES EFFECT WITH APPLY.", () => GraphicsQuality.Sizes().Select(s => $"{s.x} x {s.y}").ToArray(),
                    () => Mathf.Max(0, GraphicsQuality.Sizes().IndexOf(size)), i => size = GraphicsQuality.Sizes()[i]);
                var displays = new List<DisplayInfo>();
                Screen.GetDisplayLayout(displays);
                if (displays.Count > 1 && !Application.isEditor)
                    Choose("MONITOR", "THE DISPLAY THE GAME IS ON.", () => displays.Select((d, i) => $"{i + 1}: {d.name}").ToArray(),
                        () => Mathf.Max(0, displays.IndexOf(Screen.mainWindowDisplayInfo)), i => Screen.MoveMainWindowTo(displays[i], Vector2Int.zero));
                Press("APPLY", "CHANGES THE WINDOW. IT GOES BACK BY ITSELF IF NOBODY SAYS THAT IT IS ALL RIGHT.", ApplyWindow).open = () => size != GraphicsQuality.Size || mode != GameSettings.WindowMode.Index;
                Heading("PICTURE");
                Switch("V-SYNC", "THE PICTURE NEVER TEARS, FOR A LITTLE MORE DELAY. A DISPLAY WITH G-SYNC OR FREESYNC IS BEST WITH IT.", GameSettings.VSync);
                Choose("FRAME RATE LIMIT", "THE MOST PICTURES A SECOND. LESS HEAT AND NOISE. WITH V-SYNC THE DISPLAY SETS IT.", GameSettings.FrameCap,
                    () => GraphicsQuality.Caps.Select(c => c == 0 ? Loc.T("NONE") : c + " FPS").ToArray()).open = () => !GameSettings.VSync.On;
                Bar("BRIGHTNESS", "DARK CORNERS SHOULD BE DARK, WITH SOMETHING JUST TO BE MADE OUT IN THEM.", GameSettings.Brightness, 0.05f, () => $"{Mathf.RoundToInt(GameSettings.Brightness.Value * 100f):+0;-0;0}");
                Bar("FIELD OF VIEW", "HOW MUCH THE OPERATOR SEES AT ONCE. WIDER IS EASIER ON SOME EYES, AND THE MONITOR IS SMALLER.", GameSettings.WiderView, 1f, () => $"{Mathf.RoundToInt(62.5f + GameSettings.WiderView.Value)}°");
                break;
            case 2:
                Choose("QUALITY", "SETS EVERYTHING UNDER IT BUT THE LENS. THE CAMERA IN THE CHAMBER LOOKS THE SAME WITH ANY OF THEM.", () => Words("LOW", "MEDIUM", "HIGH", "ULTRA", "CUSTOM"),
                    () => GameSettings.Preset.Index, i => GraphicsQuality.Choose((GraphicsPreset)(i == (int)GraphicsPreset.Custom ? GameSettings.Preset.Index : i)));
                Heading("RESOLUTION SCALING");
                Bar("RENDER SCALE", "THE ROOM IS DRAWN SMALLER AND SCALED UP, WHICH IS FASTER, OR LARGER, WHICH IS SMOOTHER. TEXT STAYS SHARP.", GameSettings.RenderScale, 0.05f, () => $"{Mathf.RoundToInt(GameSettings.RenderScale.Value * 100f)} %");
                Choose("UPSCALING", "HOW A SMALLER PICTURE IS MADE LARGER. FSR SHARPENS THE EDGES; STP ALSO USES THE PICTURES BEFORE.", GameSettings.Upscaler, () => Words("AUTOMATIC", "BILINEAR", "FSR 1.0", "STP"));
                Percent("SHARPNESS", "FOR FSR AND TAA, WHICH SOFTEN THE PICTURE A LITTLE.", GameSettings.Sharpness).open = () => GameSettings.Upscaler.Index == 2 || GameSettings.AntiAliasing.Index == (int)Smoothing.Taa;
                Choose("ANTI-ALIASING", "TAKES THE STEPS OUT OF EDGES. FXAA IS THE FASTEST, TAA THE CALMEST, MSAA THE DEAREST. STP BRINGS ITS OWN.", GameSettings.AntiAliasing, () => Words("OFF", "FXAA", "SMAA", "TAA", "MSAA 4X")).open = () => GameSettings.Upscaler.Index != 3;
                Heading("DETAIL");
                Choose("TEXTURE QUALITY", "TAKES VIDEO MEMORY, AND HARDLY ANY SPEED.", GameSettings.Textures, () => Words("LOW", "MEDIUM", "HIGH"));
                Choose("TEXTURE FILTERING", "KEEPS FLOORS AND WALLS SHARP WHEN THEY ARE SEEN AT A SLANT. COSTS NEXT TO NOTHING.", GameSettings.Anisotropy, () => GraphicsQuality.AnisotropySteps.Select(n => n == 0 ? Loc.T("OFF") : n + "X").ToArray());
                Choose("SHADOW QUALITY", "HOW SHARP SHADOWS ARE AND HOW FAR OFF. THEY ARE NEVER OFF: SOMETIMES THE SHADOW IS ALL THERE IS TO SEE.", GameSettings.Shadows, () => Words("LOW", "MEDIUM", "HIGH", "ULTRA"));
                Switch("AMBIENT OCCLUSION", "SOFT DARK WHERE THINGS MEET.", GameSettings.Occlusion);
                Choose("REFLECTIONS", "HOW FINE THE PICTURE IN DARK GLASS AND WATER IS. FROM THE NEXT RUN ON.", GameSettings.Reflections, () => Words("LOW", "MEDIUM", "HIGH"));
                Heading("LENS");
                Switch("BLOOM", "LAMPS AND SCREENS GLOW IN THE DAMP AIR.", GameSettings.Bloom);
                Switch("FILM GRAIN", "NOISE IN THE DARK. OFF IS CLEANER.", GameSettings.Grain);
                Switch("VIGNETTE", "THE EDGES OF THE VIEW FALL INTO THE DARK.", GameSettings.Vignette);
                Switch("CHROMATIC ABERRATION", "COLOURED FRINGES TOWARDS THE EDGES.", GameSettings.Fringe);
                Switch("MOTION BLUR", "SMEARS THE VIEW WHEN IT TURNS QUICKLY.", GameSettings.MotionBlur);
                break;
            case 3:
                Percent("MASTER VOLUME", "HOW LOUD EVERYTHING IS.", GameSettings.VolumePref).heard = () => UiSounds.Try(null);
                Heading("MIX");
                Percent("AMBIENCE", "THE HUM OF THE ROOM, THE DRAUGHT IN THE HALLS, WHAT MOVES IN THE WALLS.", GameSettings.Ambience).heard = () => UiSounds.Try(AudioBus.Ambience);
                Percent("EFFECTS", "CONTROLS, MACHINES, STEPS, DOORS. SOME OF THEM ARE WARNINGS.", GameSettings.Effects).heard = () => UiSounds.Try(AudioBus.Effects);
                Percent("VOICES", "THE INTERCOM, THE SUBJECTS, AND WHAT SOUNDS LIKE SOMEBODY.", GameSettings.Voices).heard = () => UiSounds.Try(AudioBus.Voices);
                Percent("INTERFACE", "THE SOUNDS OF THE SCREENS AND OF PAPER.", GameSettings.Interface).heard = () => UiSounds.Try(AudioBus.Interface);
                Heading("OUTPUT");
                Switch("MONO", "BOTH EARS HEAR THE SAME. WHERE A SOUND COMES FROM IS THEN NOT TO BE HEARD.", GameSettings.Mono);
                Switch("MUTE IN BACKGROUND", "SILENT WHILE ANOTHER WINDOW IS IN FRONT.", GameSettings.MuteAway);
                break;
            case 4:
                Bar("MOUSE SPEED", "HOW FAST THE MOUSE TURNS THE VIEW.", GameSettings.LookPref, 0.05f, () => $"{Mathf.RoundToInt(GameSettings.LookSpeed * 100f)} %");
                Switch("INVERT MOUSE", "PUSHING THE MOUSE AWAY LOOKS DOWN.", GameSettings.InvertLook);
                Choose("DUCK", "THE KEY IS HELD, OR GOES OVER AT A PRESS.", GameSettings.DuckToggles, () => Words("HOLD", "TOGGLE"));
                Choose("FLASHLIGHT", "THE KEY IS HELD, OR GOES OVER AT A PRESS.", GameSettings.LightToggles, () => Words("HOLD", "TOGGLE"));
                Heading("KEYS");
                foreach (var (key, name) in KeyNames)
                    rows.Add(new Row { kind = Kind.Keys, key = key, name = name, about = "CLICK A PLACE OR PRESS ENTER, THEN THE NEW KEY OR MOUSE BUTTON. ESC LEAVES IT, DELETE EMPTIES IT." });
                Press("RESET ALL KEYS", "EVERY KEY GOES BACK WHERE IT WAS MADE.", () => { GameKeys.Reset(); Say(Loc.T("ALL KEYS ARE BACK WHERE THEY WERE.")); });
                break;
            case 5:
                for (int i = 0; i < Loc.Count; i++)
                {
                    int which = i;
                    Press(Loc.Languages[i].name, "THE WHOLE GAME: MENUS, TERMINALS, CONTROLS, REPORTS AND SCP FILES. WHAT IS SPOKEN STAYS ENGLISH, WITH CAPTIONS.", () => GameSettings.Language.Index = which)
                        .reading = () => Loc.Current == which ? "*" : "";
                }
                break;
        }
    }

    /// <summary>What each key does, in the order they are listed; the tutorial uses the same words.</summary>
    public static readonly (GameKey key, string name)[] KeyNames =
    {
        (GameKey.Forward, "WALK FORWARD"), (GameKey.Back, "WALK BACK"), (GameKey.Left, "WALK LEFT"), (GameKey.Right, "WALK RIGHT"),
        (GameKey.Grab, "PRESS, OR HOLD ON TO"), (GameKey.ByHand, "MOVE IT BY HAND"), (GameKey.CloserLook, "CLOSER LOOK"),
        (GameKey.LeanLeft, "LEAN LEFT"), (GameKey.LeanRight, "LEAN RIGHT"), (GameKey.Duck, "DUCK"), (GameKey.Flashlight, "FLASHLIGHT"), (GameKey.ReadFile, "READ THE FILES"), (GameKey.Tutorial, "SHOW TUTORIAL"),
    };

    void ApplyWindow()
    {
        var before = GraphicsQuality.Size;
        int modeBefore = GameSettings.WindowMode.Index;
        GraphicsQuality.SetWindow(size, mode);
        Ask(() => Loc.F("KEEP THIS DISPLAY MODE?\nGOING BACK IN {0} S", Mathf.CeilToInt(answerBy - Time.unscaledTime)), "KEEP", "GO BACK", 12f, null, () =>
        {
            size = before;
            mode = modeBefore;
            GraphicsQuality.SetWindow(before, modeBefore);
        });
    }

    // ---------------------------------------------------------------- layout

    void Build()
    {
        title = FacilityUi.Text(root, "Title", Left, 52, 800, 66, 66, TextAlignmentOptions.TopLeft);
        corner = FacilityUi.Text(root, "Corner", Wide - Left - 620, 72, 620, 40, 30, TextAlignmentOptions.TopRight);
        corner.color = FacilityUi.Dim;
        FacilityUi.Rule(root, Left, 128, Across);
        const float space = 8f;
        float each = (Across + space) / pages.Length;
        for (int i = 0; i < pages.Length; i++)
        {
            var tab = FacilityUi.Panel(root, "Tab_" + pages[i], Left + i * each, 146, each - space, 54, FacilityUi.PanelColor, true);
            tabs.Add((tab, tab.GetComponent<Image>(), FacilityUi.Text(tab, "Label", 0, 0, each - space, 54, 30, TextAlignmentOptions.Center)));
        }
        view = FacilityUi.Panel(root, "View", Left - 4, Top - 4, Across + 8, Tall + 8, new Color(0f, 0f, 0f, 0f), false);
        view.gameObject.AddComponent<RectMask2D>();
        content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        FacilityUi.Place(content, view, 4, 4, Across, Tall);
        thumb = FacilityUi.Panel(root, "Thumb", Wide - Left + 12, Top, 5, 100, FacilityUi.Dim, false);
        FacilityUi.Rule(root, Left, 904, Across);
        about = FacilityUi.Text(root, "About", Left, 914, Across, 70, 28, TextAlignmentOptions.TopLeft);
        about.textWrappingMode = TextWrappingModes.Normal;
        about.lineSpacing = -8f;
        hints = FacilityUi.Text(root, "Hints", Left, 992, Across, 36, 28, TextAlignmentOptions.TopLeft);
        hints.color = FacilityUi.Dim;

        box = FacilityUi.Panel(root, "Question", 300, 366, 840, 330, new Color(0.01f, 0.03f, 0.02f, 0.99f), true);
        boxText = FacilityUi.Text(box, "Text", 40, 34, 760, 130, 38, TextAlignmentOptions.Top);
        boxText.textWrappingMode = TextWrappingModes.Normal;
        yes = FacilityUi.MakeRow(box, "Row_Yes", 40, 186, 760, 54, 34, "");
        no = FacilityUi.MakeRow(box, "Row_No", 40, 250, 760, 54, 34, "");
        box.gameObject.SetActive(false);
    }

    void Reword() => Turn(page, true);

    /// <summary>Lays a page out afresh; stay keeps the place on it.</summary>
    void Turn(int to, bool stay)
    {
        page = to;
        title.text = Loc.T("SETTINGS");
        for (int i = 0; i < tabs.Count; i++)
        {
            tabs[i].text.text = Loc.T(pages[i]);
            // A long word in another language still has to go on its tab.
            float room = tabs[i].rect.sizeDelta.x - 14f;
            tabs[i].text.fontSize = Mathf.Min(30f, 30f * room / Mathf.Max(1f, tabs[i].text.GetPreferredValues(tabs[i].text.text).x * 30f / tabs[i].text.fontSize));
            tabs[i].back.color = i == page ? FacilityUi.RowSelected : FacilityUi.RowIdle;
            tabs[i].text.color = i == page ? FacilityUi.Green : FacilityUi.Dim;
        }
        foreach (var r in rows) if (r.rect != null) UnityEngine.Object.Destroy(r.rect.gameObject);
        rows.Clear();
        dragged = null;
        List();
        float y = 0f;
        foreach (var r in rows)
        {
            if (r.kind == Kind.Heading && y > 0f) y += 10f;
            Lay(r, y);
            y += (r.kind == Kind.Heading ? 40f : RowHigh) + Gap;
        }
        tall = y;
        if (!stay || selected >= rows.Count || rows[selected].kind == Kind.Heading)
        {
            selected = 0;
            slot = 0;
            scroll = scrollTo = 0f;
            notice = null;
        }
        thumb.gameObject.SetActive(tall > Tall);
        hints.text = $"[ESC] {Loc.T("BACK")}   [Q E] {Loc.T("PAGE")}   [{Loc.T("ARROWS")}] {Loc.T("CHOOSE AND CHANGE")}   [ENTER] {Loc.T("PICK")}   [R] {Loc.T("RESET THIS PAGE")}";
        Paint();
    }

    void Lay(Row r, float y)
    {
        if (r.kind == Kind.Heading)
        {
            r.rect = FacilityUi.Panel(content, "Heading", 0, y, Across, 40, new Color(0f, 0f, 0f, 0f), false);
            r.label = FacilityUi.Text(r.rect, "Label", 4, 4, Across, 34, 27, TextAlignmentOptions.BottomLeft);
            r.label.text = Loc.T(r.name);
            r.label.color = FacilityUi.Dim;
            FacilityUi.Rule(r.rect, 0, 38, Across);
            return;
        }
        r.rect = FacilityUi.Panel(content, "Row_" + r.name, 1, y + 1, Across - 2, RowHigh - 2, FacilityUi.RowIdle, true);
        r.back = r.rect.GetComponent<Image>();
        r.label = FacilityUi.Text(r.rect, "Label", 20, 0, ValueX - 30, RowHigh - 2, 32, TextAlignmentOptions.Left);
        r.label.overflowMode = TextOverflowModes.Ellipsis;
        const float inside = RowHigh - 2f;
        switch (r.kind)
        {
            case Kind.Choice:
                // More than two of them: little marks say how many, and which this is.
                int count = r.options().Length;
                bool marked = count is > 2 and <= 12;
                r.value = FacilityUi.Text(r.rect, "Value", ValueX, marked ? -4 : 0, ValueWide, inside, 32, TextAlignmentOptions.Center);
                r.pips = FacilityUi.Panel(r.rect, "Pips", ValueX, inside - 9, ValueWide, 4, new Color(0f, 0f, 0f, 0f), false);
                if (marked)
                {
                    float w = Mathf.Min(34f, (ValueWide - 100f) / count - 6f), x = (ValueWide - count * (w + 6f) + 6f) * 0.5f;
                    for (int i = 0; i < count; i++) FacilityUi.Panel(r.pips, "Pip", x + i * (w + 6f), 0, w, 3, FacilityUi.Dim, false);
                }
                break;
            case Kind.Bar:
                r.bar = FacilityUi.Panel(r.rect, "Bar", ValueX, (inside - 16f) * 0.5f, BarWide, 16f, new Color(0f, 0.02f, 0.01f, 0.9f), true);
                r.fill = FacilityUi.Panel(r.bar, "Fill", 2, 2, 0, 12f, FacilityUi.Dim, false);
                // Where it usually stands.
                FacilityUi.Panel(r.bar, "Usual", Mathf.InverseLerp(r.pref.Least, r.pref.Most, r.pref.Usual) * (BarWide - 4f) + 1f, -5, 2, 4, FacilityUi.Dim, false);
                r.value = FacilityUi.Text(r.rect, "Value", ValueX + BarWide, 0, ValueWide - BarWide, inside, 32, TextAlignmentOptions.Right);
                break;
            case Kind.Keys:
                r.boxes = new RectTransform[GameKeys.Slots];
                r.names = new TextMeshProUGUI[GameKeys.Slots];
                for (int s = 0; s < GameKeys.Slots; s++)
                {
                    float w = (ValueWide - 12f) / GameKeys.Slots;
                    r.boxes[s] = FacilityUi.Panel(r.rect, "Slot", ValueX + s * (w + 12f), 7, w, inside - 14, new Color(0f, 0.02f, 0.01f, 0.9f), true);
                    r.names[s] = FacilityUi.Text(r.boxes[s], "Name", 0, 0, w, inside - 14, 28, TextAlignmentOptions.Center);
                }
                break;
            case Kind.Press:
                r.value = FacilityUi.Text(r.rect, "Value", ValueX, 0, ValueWide, inside, 32, TextAlignmentOptions.Right);
                break;
        }
    }

    // The arrow at an end: still to be seen, so that what it stands beside keeps its place.
    const string NoMore = "#8CFFB03C";

    void Paint()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r.kind == Kind.Heading) continue;
            bool on = i == selected, open = r.open();
            r.back.color = on ? FacilityUi.RowSelected : FacilityUi.RowIdle;
            // A language is named in itself, whatever the language.
            Write(r.label, (on ? "> " : "  ") + (page == 5 ? r.name : Loc.T(r.name)));
            var bright = !open ? FacilityUi.Dim * 0.74f : on ? FacilityUi.Green : FacilityUi.Dim;
            bright.a = 1f;
            r.label.color = bright;
            switch (r.kind)
            {
                case Kind.Choice:
                    var options = r.options();
                    int at = Mathf.Clamp(r.at(), 0, options.Length - 1);
                    Write(r.value, open ? $"<color={(at > 0 ? FacilityUi.GreenHex : NoMore)}><</color> {options[at]} <color={(at < options.Length - 1 ? FacilityUi.GreenHex : NoMore)}>></color>" : options[at]);
                    r.value.color = bright;
                    for (int k = 0; k < r.pips.childCount; k++) r.pips.GetChild(k).GetComponent<Image>().color = k == at ? bright : new Color(FacilityUi.Dim.r, FacilityUi.Dim.g, FacilityUi.Dim.b, 0.32f);
                    break;
                case Kind.Bar:
                    Write(r.value, r.reading());
                    r.value.color = bright;
                    r.fill.sizeDelta = new Vector2((BarWide - 4f) * r.pref.Along, 12f);
                    r.fill.GetComponent<Image>().color = bright;
                    break;
                case Kind.Keys:
                    for (int s = 0; s < r.boxes.Length; s++)
                    {
                        bool here = on && s == slot;
                        var name = GameKeys.Name(r.key, s);
                        bool none = name == "";
                        r.boxes[s].GetComponent<Outline>().effectColor = here ? FacilityUi.Green : FacilityUi.Border;
                        Write(r.names[s], here && GameKeys.Listening ? $"<color={FacilityUi.AmberHex}>{Loc.T("PRESS A KEY")}{FacilityUi.Caret}</color>" : none ? "--" : name);
                        r.names[s].color = none ? FacilityUi.Dim * 0.7f : here ? FacilityUi.Green : FacilityUi.Dim;
                    }
                    break;
                case Kind.Press:
                    Write(r.value, r.reading != null ? r.reading() : open ? "[ENTER]" : "");
                    r.value.color = bright;
                    break;
            }
        }
    }

    static void Write(TMP_Text text, string to) { if (text.text != to) text.text = to; }

    // ---------------------------------------------------------------- working it

    /// <summary>Every frame while it is open.</summary>
    public void Work()
    {
        if (!IsOpen) return;
        float dt = Time.unscaledDeltaTime;
        Count(dt);
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        var at = pointer();
        // The key or click that opened it, or that was the answer to something, does nothing else.
        if (Time.frameCount > busyFrame && !GameKeys.Listening)
        {
            if (question != null) Asked(keyboard, mouse, at);
            else
            {
                if (keyboard != null && !Keys(keyboard)) return;
                if (mouse != null) Point(mouse, at);
            }
        }
        lastPointer = at;

        scroll = Mathf.Lerp(scroll, scrollTo, 1f - Mathf.Exp(-16f * dt));
        content.anchoredPosition = new Vector2(4f, -4f + scroll);
        if (tall > Tall)
        {
            thumb.sizeDelta = new Vector2(5f, Tall * Tall / tall);
            thumb.anchoredPosition = new Vector2(Wide - Left + 12f, -Top - (Tall - thumb.sizeDelta.y) * scroll / (tall - Tall));
        }
        Paint();
        bool told = notice != null && Time.unscaledTime < noticeUntil;
        Write(about, told ? notice : selected < rows.Count && rows[selected].about != null ? Loc.T(rows[selected].about) : "");
        about.color = told ? FacilityUi.Amber : FacilityUi.Dim;
    }

    /// <summary>How many pictures a second there are, on the pages where that is what is being set.</summary>
    void Count(float dt)
    {
        framesAt += dt;
        counted++;
        if (framesAt >= 0.5f) { frames = counted / framesAt; counted = 0; framesAt = 0f; }
        Write(corner, page is 1 or 2 && frames > 0f ? $"{frames:0} FPS" : Loc.T("SITE-19 TERMINAL"));
    }

    bool Keys(Keyboard keyboard)
    {
        if (keyboard.escapeKey.wasPressedThisFrame) { UiSounds.Tick(); Close(); return false; }
        if (keyboard.qKey.wasPressedThisFrame) { Turn((page + pages.Length - 1) % pages.Length, false); UiSounds.Tick(); return true; }
        if (keyboard.eKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame) { Turn((page + 1) % pages.Length, false); UiSounds.Tick(); return true; }
        if (keyboard.rKey.wasPressedThisFrame) { ResetPage(); return true; }
        if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Move(1);
        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Move(-1);
        var r = rows[selected];
        bool less = keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame, more = keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame;
        if (less != more) Change(r, more ? 1 : -1, false);
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Enter(r);
        return IsOpen;
    }

    void Point(Mouse mouse, Vector2 at)
    {
        bool click = mouse.leftButton.wasPressedThisFrame;
        if (click)
            for (int i = 0; i < tabs.Count; i++)
                if (Over(tabs[i].rect, at) && i != page) { Turn(i, false); UiSounds.Tick(); return; }

        if (dragged != null)
        {
            if (mouse.leftButton.isPressed) Drag(at);
            else { dragged.heard?.Invoke(); dragged = null; }
            return;
        }
        if (!Over(view, at)) return;
        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f && tall > Tall) scrollTo = Mathf.Clamp(scrollTo - Mathf.Sign(wheel) * (RowHigh + Gap) * 2f, 0f, tall - Tall);
        int over = rows.FindIndex(r => r.kind != Kind.Heading && Over(r.rect, at));
        if (over < 0) return;
        if (at != lastPointer && over != selected) { selected = over; UiSounds.Tick(); }
        var row = rows[over];
        if (row.kind == Kind.Keys)
            for (int s = 0; s < row.boxes.Length; s++) if (Over(row.boxes[s], at) && (at != lastPointer || click)) slot = s;
        if (!click) return;
        selected = over;
        switch (row.kind)
        {
            case Kind.Choice:
                // On its left half back, on its right half on; on the name, on and round.
                RectTransformUtility.ScreenPointToLocalPointInRectangle(row.value.rectTransform, at, null, out var on);
                if (on.x < 0f) Change(row, 1, true); else Change(row, on.x < ValueWide * 0.5f ? -1 : 1, false);
                break;
            case Kind.Bar:
                if (row.open() && Along(row, at) is > -0.05f and < 1.05f) { dragged = row; Drag(at); }
                break;
            default: Enter(row); break;
        }
    }

    static bool Over(RectTransform rect, Vector2 at) => RectTransformUtility.RectangleContainsScreenPoint(rect, at, null);

    static float Along(Row r, Vector2 at) => RectTransformUtility.ScreenPointToLocalPointInRectangle(r.bar, at, null, out var on) ? on.x / BarWide : -1f;

    void Drag(Vector2 at) => Put(dragged, Mathf.Lerp(dragged.pref.Least, dragged.pref.Most, Along(dragged, at)), false);

    /// <summary>Sets a bar to the nearest of its steps, each of them heard.</summary>
    void Put(Row r, float value, bool said)
    {
        value = Mathf.Clamp(Mathf.Round(value / r.step) * r.step, r.pref.Least, r.pref.Most);
        if (Mathf.Abs(value - r.pref.Value) < r.step * 0.1f) return;
        r.pref.Value = value;
        if (said && r.heard != null) r.heard(); else UiSounds.Tick();
    }

    void Move(int by)
    {
        int to = selected;
        do to = (to + by + rows.Count) % rows.Count; while (rows[to].kind == Kind.Heading);
        selected = to;
        UiSounds.Tick();
        // Kept in view, with what is next to it.
        float y = -rows[to].rect.anchoredPosition.y;
        if (tall > Tall) scrollTo = Mathf.Clamp(scrollTo, Mathf.Max(0f, y + (RowHigh + Gap) * 2f - Tall), Mathf.Max(0f, y - RowHigh - Gap));
        scrollTo = Mathf.Clamp(scrollTo, 0f, Mathf.Max(0f, tall - Tall));
    }

    void Change(Row r, int by, bool round)
    {
        if (!r.open()) { UiSounds.Clunk(); return; }
        switch (r.kind)
        {
            case Kind.Choice:
                int count = r.options().Length, to = r.at() + by;
                // The player's own mix can't be picked, only made.
                if (r.name == "QUALITY" && to == (int)GraphicsPreset.Custom) to = round ? 0 : (int)GraphicsPreset.Ultra;
                to = round ? (to + count) % count : Mathf.Clamp(to, 0, count - 1);
                if (to == r.at()) return;
                r.pick(to);
                UiSounds.Tick();
                break;
            case Kind.Bar: Put(r, r.pref.Value + by * r.step, true); break;
            case Kind.Keys: slot = Mathf.Clamp(slot + by, 0, GameKeys.Slots - 1); UiSounds.Tick(); break;
        }
    }

    void Enter(Row r)
    {
        if (!r.open()) { UiSounds.Clunk(); return; }
        if (r.kind == Kind.Choice) Change(r, 1, true);
        else if (r.kind == Kind.Press) { UiSounds.Tick(); r.press(); }
        else if (r.kind == Kind.Keys)
        {
            UiSounds.Open();
            GameKeys.Listen(r.key, slot, (set, other) =>
            {
                busyFrame = Time.frameCount;
                if (!set) { UiSounds.Clunk(); return; }
                UiSounds.Chime();
                if (!other.HasValue) return;
                var name = Loc.T(KeyNames.First(k => k.key == other.Value).name);
                Say(GameKeys.Name(other.Value) == "--" ? Loc.F("{0} HAD THAT KEY, AND HAS NONE NOW.", name) : Loc.F("{0} HAD THAT KEY. THEY HAVE CHANGED PLACES.", name));
            });
        }
    }

    void ResetPage()
    {
        if (page == 4) GameKeys.Reset();
        if (page == 2) GraphicsQuality.Choose(GraphicsPreset.High);
        foreach (var r in rows) if (r.pref != null) r.pref.Forget();
        switch (page)
        {
            case 0: foreach (var p in new[] { GameSettings.TutorialPref, GameSettings.Captions, GameSettings.Crosshair, GameSettings.CalmLights, GameSettings.MenuCuts }) p.Forget(); break;
            case 1: GameSettings.VSync.Forget(); GameSettings.FrameCap.Forget(); break;
            case 2: foreach (var p in new[] { GameSettings.Bloom, GameSettings.Grain, GameSettings.Vignette, GameSettings.Fringe, GameSettings.MotionBlur }) p.Forget(); break;
            case 3: GameSettings.Mono.Forget(); GameSettings.MuteAway.Forget(); break;
            case 4: GameSettings.InvertLook.Forget(); GameSettings.DuckToggles.Forget(); GameSettings.LightToggles.Forget(); break;
            case 5: GameSettings.Language.Forget(); break;
        }
        UiSounds.Clunk();
        Say(Loc.T("THIS PAGE IS AS IT WAS MADE."));
    }

    void Say(string text) { notice = text; noticeUntil = Time.unscaledTime + 4f; }

    // ---------------------------------------------------------------- a question

    void Ask(Func<string> what, string agree, string refuse, float seconds, Action then, Action otherwise)
    {
        question = what;
        agreed = then;
        refused = otherwise;
        answerBy = seconds > 0f ? Time.unscaledTime + seconds : 0f;
        onYes = false;
        yes.Text = Loc.T(agree);
        no.Text = Loc.T(refuse);
        busyFrame = Time.frameCount;
        box.gameObject.SetActive(true);
        boxText.text = what();
        UiSounds.Open();
    }

    void Asked(Keyboard keyboard, Mouse mouse, Vector2 at)
    {
        boxText.text = question();
        if (yes.Contains(at) && !onYes && at != lastPointer) { onYes = true; UiSounds.Tick(); }
        if (no.Contains(at) && onYes && at != lastPointer) { onYes = false; UiSounds.Tick(); }
        if (keyboard != null && (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)) { onYes = !onYes; UiSounds.Tick(); }
        yes.Paint(onYes);
        no.Paint(!onYes);
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame || answerBy > 0f && Time.unscaledTime > answerBy || click && no.Contains(at)) Answer(false);
        else if (click && yes.Contains(at)) Answer(true);
        else if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) Answer(onYes);
    }

    void Answer(bool agree)
    {
        var then = agree ? agreed : refused;
        question = null;
        busyFrame = Time.frameCount;
        box.gameObject.SetActive(false);
        UiSounds.Tick();
        then?.Invoke();
    }
}
