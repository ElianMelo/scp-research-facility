using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The experiment scheduler: a terminal-styled list of test chambers. Mouse hover or the arrow
/// keys select one, a click or Enter opens it, 1-4 open a chamber directly, Esc quits.
/// Built by Tools → Experiments → Build Main Menu.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public string scene;
        public string cam;
        public string chamber;
        public string subject;
        public string nickname;
        public string objectClass;
        public string experiment;
        [TextArea] public string summary;
        public Texture preview;
        public Row row;
    }

    [Serializable]
    public class Row
    {
        public RectTransform rect;
        public Image back;
        public TMP_Text text;
        public string label;
    }

    static readonly Color Green = new Color(0.72f, 0.97f, 0.76f);
    static readonly Color Dim = new Color(0.42f, 0.66f, 0.48f);
    static readonly Color RowIdle = new Color(0.03f, 0.07f, 0.045f, 0.6f);
    static readonly Color RowSelected = new Color(0.1f, 0.26f, 0.14f, 0.95f);

    [SerializeField] Entry[] entries;
    [SerializeField] Row quit;
    [SerializeField] RawImage preview;
    [SerializeField] TMP_Text previewOverlay;
    [SerializeField] TMP_Text detail;
    [SerializeField] TMP_Text prompt;
    [SerializeField] TMP_Text clock;
    [SerializeField] TMP_Text footer;
    [SerializeField] RawImage scanlines;

    int selected = -1;
    bool leaving;
    Vector2 lastPointer;

    int QuitIndex => entries.Length;

    public void Configure(Entry[] chambers, Row quitRow, RawImage previewImage, TMP_Text overlay, TMP_Text detailText,
        TMP_Text promptText, TMP_Text clockText, TMP_Text footerText, RawImage scanlineImage)
    {
        entries = chambers;
        quit = quitRow;
        preview = previewImage;
        previewOverlay = overlay;
        detail = detailText;
        prompt = promptText;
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
        footer.text = $"ARCHIVED KNOWLEDGE: <color=#B8F8C2>{GlobalValuesManager.TotalKnowledge:0}</color>";
        Select(0);
    }

    void Update()
    {
        clock.text = DateTime.Now.ToString("dd/MM/yyyy   HH:mm:ss");
        if (scanlines != null)
        {
            var uv = scanlines.uvRect;
            uv.y = Mathf.Repeat(uv.y + Time.unscaledDeltaTime * 0.6f, 1f);
            scanlines.uvRect = uv;
        }
        if (preview != null && preview.texture != null)
            preview.color = Color.white * UnityEngine.Random.Range(0.86f, 1f);

        if (leaving) return;
        bool cursorOn = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
        prompt.text = selected == QuitIndex
            ? $"> PRESS ENTER TO CLOSE THE TERMINAL{(cursorOn ? "_" : " ")}"
            : $"> PRESS ENTER TO ESTABLISH LINK{(cursorOn ? "_" : " ")}";

        HandlePointer();
        HandleKeyboard();
    }

    void HandlePointer()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var position = mouse.position.ReadValue();
        int hovered = RowAt(position);
        if (position != lastPointer && hovered >= 0) Select(hovered);
        lastPointer = position;
        if (mouse.leftButton.wasPressedThisFrame && hovered >= 0) Activate(hovered);
    }

    void HandleKeyboard()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        int count = entries.Length + 1;
        if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Select((selected + 1) % count);
        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Select((selected - 1 + count) % count);
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Activate(selected);
        if (keyboard.escapeKey.wasPressedThisFrame) Activate(QuitIndex);
        var digits = new[] { keyboard.digit1Key, keyboard.digit2Key, keyboard.digit3Key, keyboard.digit4Key };
        for (int i = 0; i < digits.Length && i < entries.Length; i++)
            if (digits[i].wasPressedThisFrame) { Select(i); Activate(i); }
    }

    int RowAt(Vector2 screenPoint)
    {
        for (int i = 0; i < entries.Length; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(entries[i].row.rect, screenPoint, null)) return i;
        if (RectTransformUtility.RectangleContainsScreenPoint(quit.rect, screenPoint, null)) return QuitIndex;
        return -1;
    }

    void Select(int index)
    {
        if (index == selected) return;
        selected = index;
        for (int i = 0; i < entries.Length; i++) Paint(entries[i].row, i == selected);
        Paint(quit, selected == QuitIndex);

        if (selected == QuitIndex)
        {
            preview.texture = null;
            preview.color = Color.black;
            previewOverlay.text = "<color=#FF4A3D>NO SIGNAL</color>";
            detail.text = $"<color=#{ColorUtility.ToHtmlStringRGB(Dim)}>Archive the session and close the control terminal.</color>";
            return;
        }

        var e = entries[selected];
        preview.texture = e.preview;
        previewOverlay.text = $"{e.cam} - {e.chamber}\n<size=80%><color=#{ColorUtility.ToHtmlStringRGB(Dim)}>LIVE FEED</color></size>";
        string classColor = e.objectClass == "KETER" ? "#FF4A3D" : "#FFB347";
        string dim = ColorUtility.ToHtmlStringRGB(Dim);
        detail.text =
            $"<mspace=0.5em><color=#{dim}>SUBJECT    </color></mspace>{e.subject}  <color=#{dim}>\"{e.nickname}\"</color>\n" +
            $"<mspace=0.5em><color=#{dim}>CLASS      </color></mspace><color={classColor}>{e.objectClass}</color>\n" +
            $"<mspace=0.5em><color=#{dim}>PROTOCOL   </color></mspace>{e.experiment}\n\n" +
            $"<color=#{dim}>{e.summary}</color>";
    }

    static void Paint(Row row, bool on)
    {
        row.back.color = on ? RowSelected : RowIdle;
        row.text.text = (on ? "<color=#B8F8C2>></color> " : "  ") + row.label;
        row.text.color = on ? Green : Dim;
    }

    void Activate(int index)
    {
        if (leaving || index < 0) return;
        Select(index);
        leaving = true;
        StartCoroutine(index == QuitIndex ? QuitRoutine() : OpenRoutine(entries[index]));
    }

    IEnumerator OpenRoutine(Entry entry)
    {
        prompt.text = $"> ESTABLISHING LINK TO {entry.cam}...";
        yield return new WaitForSecondsRealtime(0.6f);
        if (Application.CanStreamedLevelBeLoaded(entry.scene)) SceneManager.LoadScene(entry.scene);
        else
        {
            prompt.text = $"<color=#FF4A3D>> {entry.scene} IS NOT IN THE BUILD SETTINGS.</color>";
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
}
