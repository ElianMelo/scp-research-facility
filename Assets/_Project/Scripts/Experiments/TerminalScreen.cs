using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The control terminal shown on the operator's CRT: the security camera feed with its overlay
/// (camera, subject, clock, REC), the status panel, the experiment log, the experiment readout
/// and the operator's next step. A canvas drawn into a render texture, which the CRT shader displays.
/// </summary>
public class TerminalScreen : MonoBehaviour
{
    public const string Green = "#7CFF8A";
    public const string Dim = "#5E9468";
    public const string Amber = "#FFB347";
    public const string Red = "#FF4A3D";
    public const string White = "#E8F5E9";

    static readonly int GlitchId = Shader.PropertyToID("_Glitch");

    [SerializeField] TMP_Text header;
    [SerializeField] TMP_Text clock;
    [SerializeField] TMP_Text footer;
    [SerializeField] TMP_Text rec;
    [SerializeField] TMP_Text log;
    [SerializeField] TMP_Text status;
    [SerializeField] TMP_Text readoutTitle;
    [SerializeField] TMP_Text readout;
    [SerializeField] TMP_Text objective;
    [SerializeField] TMP_Text alert;
    [Tooltip("The CRT screen showing this terminal; its material takes the glitch amount.")]
    [SerializeField] Renderer crtScreen;
    [SerializeField] int logLines = 9;

    readonly List<string> lines = new List<string>();
    MaterialPropertyBlock block;
    float glitch;

    public bool Recording { get; set; } = true;
    public float FeedFps { get; set; } = 12f;

    /// <summary>How the terminal's clock runs: normally, jumping ahead (lost minutes) or backwards (an interference).</summary>
    public enum ClockMode { Normal, Jumping, Backwards }

    /// <summary>Characters of the log garbled, 0 to 1 (saturated electronics, a rotting display).</summary>
    public float Corruption { get; set; }
    /// <summary>Log entries gone missing, 0 to 1 (an amnestic in the air).</summary>
    public float Amnesia { get; set; }
    public ClockMode Clock { get; set; }

    // Time the clock has lost or gained; it stays lost once the interference is over.
    double clockOffset;
    float nextJump, nextGarble;
    int garbleSeed;
    bool garbled;

    /// <summary>The time the terminal shows, which an interference can push around.</summary>
    public DateTime Now => DateTime.Now.AddSeconds(clockOffset);

    void Awake()
    {
        if (alert != null) alert.text = "";
        if (log != null) log.text = "";
        // Another language may need more room for the same line.
        foreach (var line in new[] { header, footer, readoutTitle, objective, alert })
        {
            if (line == null) continue;
            line.fontSizeMax = line.fontSize;
            line.fontSizeMin = line.fontSize * 0.7f;
            line.enableAutoSizing = true;
        }
        if (log != null && log.transform.parent.parent.Find("Title") is Transform title && title.TryGetComponent(out TMP_Text name)) logTitle = name;
        Reword();
        Loc.Changed += Reword;
    }

    void OnDestroy() => Loc.Changed -= Reword;

    TMP_Text logTitle;

    void Reword()
    {
        if (logTitle != null) logTitle.text = $"<color={Dim}>{Loc.T("EXPERIMENT LOG")}</color>";
    }

    void Update()
    {
        switch (Clock)
        {
            case ClockMode.Backwards:
                clockOffset -= Time.deltaTime * 2.0;
                break;
            case ClockMode.Jumping:
                if (Time.unscaledTime >= nextJump)
                {
                    nextJump = Time.unscaledTime + UnityEngine.Random.Range(2.5f, 6f);
                    clockOffset += UnityEngine.Random.Range(40f, 900f);
                }
                break;
        }
        if (Corruption > 0.001f || Amnesia > 0.001f)
        {
            // Re-garbled a few times a second, so the damage crawls.
            if (Time.unscaledTime >= nextGarble)
            {
                nextGarble = Time.unscaledTime + 0.18f;
                garbleSeed++;
                RefreshLog();
            }
        }
        else if (garbled) RefreshLog();
        if (clock != null) clock.text = Now.ToString("dd/MM/yyyy  HH:mm:ss");
        if (rec != null)
        {
            bool on = Recording && Time.unscaledTime % 1f < 0.6f;
            rec.text = $"<color={(on ? Red : Dim)}>\u2022 {Loc.T("REC")}</color>  <color={Dim}>{Loc.F("{0} FPS", $"{FeedFps:0}")}</color>";
        }
        if (alert != null && !string.IsNullOrEmpty(alert.text))
            alert.alpha = Time.unscaledTime % 0.8f < 0.5f ? 1f : 0.25f;
    }

    public void Configure(TMP_Text headerText, TMP_Text clockText, TMP_Text footerText, TMP_Text recText, TMP_Text logText,
        TMP_Text statusText, TMP_Text readoutTitleText, TMP_Text readoutText, TMP_Text objectiveText, TMP_Text alertText, Renderer screen)
    {
        header = headerText; clock = clockText; footer = footerText; rec = recText; log = logText; status = statusText;
        readoutTitle = readoutTitleText; readout = readoutText; objective = objectiveText; alert = alertText; crtScreen = screen;
    }

    /// <summary>Time that goes by unseen: the clock is that much further on, and the log stands empty or as it was.</summary>
    public void Pass(double seconds) => clockOffset += seconds;

    public void ClearLog() { lines.Clear(); RefreshLog(); }

    /// <summary>A line of the log. One that is always the same is given in English, one with something in it comes out of Loc.F. It stays in the language it was logged in.</summary>
    public void Log(string message, string color = null)
    {
        message = Loc.T(message);
        var stamp = Now.ToString("HH:mm:ss");
        lines.Add(color == null
            ? $"<color={Dim}>[{stamp}]</color> {message}"
            : $"<color={Dim}>[{stamp}]</color> <color={color}>{message}</color>");
        while (lines.Count > logLines) lines.RemoveAt(0);
        RefreshLog();
    }

    void RefreshLog()
    {
        if (log == null) return;
        garbled = Corruption > 0.001f || Amnesia > 0.001f;
        if (!garbled) { log.text = string.Join("\n", lines); return; }
        var rng = new System.Random(garbleSeed);
        var sb = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            // Older entries go first; the newest always shows.
            float age = 1f - i / (float)Mathf.Max(1, lines.Count - 1);
            var lineRng = new System.Random(i * 7919 + lines[i].Length + (int)(Amnesia * 4f));
            if (i < lines.Count - 1 && lineRng.NextDouble() < Amnesia * (0.4f + 0.6f * age))
            {
                sb.Append($"<color={Dim}>[--:--:--] -- {Loc.T("entry missing")} --</color>");
                continue;
            }
            sb.Append(Garble(lines[i], Corruption, rng));
        }
        log.text = sb.ToString();
    }

    const string GarbleChars = "#%&@$/\\|=+-_*?!";

    /// <summary>Replaces some of a line's characters with noise, leaving its rich-text tags alone.</summary>
    static string Garble(string line, float amount, System.Random rng)
    {
        if (amount <= 0.001f) return line;
        var sb = new StringBuilder(line.Length);
        bool tag = false;
        foreach (char ch in line)
        {
            if (ch == '<') tag = true;
            if (!tag && ch != ' ' && rng.NextDouble() < amount * 0.5f)
            {
                sb.Append(GarbleChars[rng.Next(GarbleChars.Length)]);
            }
            else sb.Append(ch);
            if (ch == '>') tag = false;
        }
        return sb.ToString();
    }

    public void SetHeader(string text) { if (header != null) header.text = text; }
    public void SetFooter(string text) { if (footer != null) footer.text = text; }
    public void SetStatus(string text) { if (status != null) status.text = text; }

    /// <summary>The readout panel: its title, its table of figures, and the next step beside the title.</summary>
    public void SetReadout(string title, string text, string nextStep)
    {
        if (readoutTitle != null) readoutTitle.text = title;
        if (objective != null) objective.text = nextStep;
        // Readouts are tables of figures and gauges: set them monospaced so the columns line up.
        // They are few lines, with room between them.
        if (readout != null) readout.text = $"<line-height=136%><mspace=0.44em>{text}</mspace>";
    }

    /// <summary>A flashing banner across the feed, given in English; null or empty hides it.</summary>
    public void Alert(string text)
    {
        if (alert != null) alert.text = Loc.T(text) ?? "";
    }

    /// <summary>The monitor's glass, for what is seen in it (MonitorReflection).</summary>
    public Renderer Glass => crtScreen;

    /// <summary>What can be pointed at on it: a line of the status panel, or of the readout.</summary>
    public enum Spot { Status, Emotion, Target, Gauge, Agitation }

    static readonly Vector3[] four = new Vector3[4];

    /// <summary>
    /// Where a line of the picture is on the monitor's glass, in the world: its four corners. The picture bulges on
    /// the tube (CrtScreen), and the glass itself is curved. False while it isn't there.
    /// </summary>
    public bool Find(Spot spot, Vector3[] corners)
    {
        // The lines are the ones that ExperimentController and the thermal room write; the readout's gauges end where their bracket closes.
        bool panel = spot is Spot.Status or Spot.Emotion;
        var text = panel ? status : readout;
        int line = spot switch { Spot.Status => 1, Spot.Emotion => 3, Spot.Target => 0, Spot.Gauge => 1, _ => 3 };
        if (text == null || crtScreen == null || text.textInfo == null || line >= text.textInfo.lineCount) return false;
        var info = text.textInfo.lineInfo[line];
        if (info.characterCount == 0) return false;
        float left = info.lineExtents.min.x, right = info.lineExtents.max.x;
        char end = spot switch { Spot.Gauge => ']', Spot.Agitation => '%', _ => '\0' };
        if (end != '\0')
            for (int i = info.firstCharacterIndex; i <= info.lastVisibleCharacterIndex; i++)
                if (text.textInfo.characterInfo[i].character == end) { right = text.textInfo.characterInfo[i].topRight.x; break; }
        four[0] = new Vector3(left, info.descender); four[1] = new Vector3(left, info.ascender);
        four[2] = new Vector3(right, info.ascender); four[3] = new Vector3(right, info.descender);
        if (film == null) film = GetComponentInParent<Canvas>().rootCanvas.worldCamera;
        if (film == null) return false;
        for (int i = 0; i < 4; i++) corners[i] = OnGlass(film.WorldToViewportPoint(text.transform.TransformPoint(four[i])));
        return true;
    }

    Camera film;
    float bulge = -1f;
    Vector3[] tube;

    /// <summary>A point of the picture (0 to 1) as it is seen on the glass.</summary>
    Vector3 OnGlass(Vector2 at)
    {
        if (bulge < 0f)
        {
            bulge = crtScreen.sharedMaterial.HasFloat("_Curvature") ? crtScreen.sharedMaterial.GetFloat("_Curvature") : 0f;
            var mesh = crtScreen.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            tube = mesh != null && mesh.isReadable ? mesh.vertices : new Vector3[0];
        }
        // The shader pushes what is on the tube outwards by c (1 + |c|^2 k): this is the way back.
        Vector2 want = at * 2f - Vector2.one, c = want;
        for (int i = 0; i < 4; i++) c = want / (1f + c.sqrMagnitude * bulge);
        var local = new Vector3(c.x * 0.5f, c.y * 0.5f, 0f);
        float least = float.MaxValue, deep = 0f;
        foreach (var v in tube)
        {
            float d = (v.x - local.x) * (v.x - local.x) + (v.y - local.y) * (v.y - local.y);
            if (d < least) { least = d; deep = v.z; }
        }
        local.z = deep;
        return crtScreen.transform.TransformPoint(local);
    }

    /// <summary>0 is a steady picture, 1 a badly breaking one.</summary>
    public void SetGlitch(float amount)
    {
        if (GameSettings.CalmLights.On) amount *= 0.25f;
        if (crtScreen == null || Mathf.Abs(amount - glitch) < 0.01f) return;
        glitch = amount;
        block ??= new MaterialPropertyBlock();
        crtScreen.GetPropertyBlock(block);
        block.SetFloat(GlitchId, glitch);
        crtScreen.SetPropertyBlock(block);
    }

    // ---------------------------------------------------------------- formatting helpers

    /// <summary>The names in front of a readout's figures, each as wide as the longest of them, and at least so wide.</summary>
    public static string[] Column(int least, params string[] english)
    {
        var names = Array.ConvertAll(english, Loc.Desk);
        foreach (var name in names) least = Mathf.Max(least, name.Length + 1);
        return Array.ConvertAll(names, name => name.PadRight(least));
    }

    /// <summary>
    /// A text gauge: '-' cells, '=' cells inside the target band, '|' where the value is.
    /// </summary>
    public static string Bar(float value, float min, float max, float bandLow, float bandHigh, int width = 34)
    {
        var sb = new StringBuilder("[");
        int at = Mathf.Clamp(Mathf.RoundToInt(Mathf.InverseLerp(min, max, value) * (width - 1)), 0, width - 1);
        bool inBand = value >= bandLow && value <= bandHigh;
        for (int i = 0; i < width; i++)
        {
            float cell = Mathf.Lerp(min, max, i / (float)(width - 1));
            float half = (max - min) / (width - 1) / 2f;
            bool band = cell + half >= bandLow && cell - half <= bandHigh;
            if (i == at) sb.Append($"<color={(inBand ? White : Amber)}>|</color>");
            else sb.Append(band ? $"<color={Green}>=</color>" : $"<color={Dim}>-</color>");
        }
        return sb.Append("]").ToString();
    }

    /// <summary>A filled progress meter, e.g. [#######.......].</summary>
    public static string Meter(float t, int width = 14, string color = Green)
    {
        int filled = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(t) * width), 0, width);
        return $"[<color={color}>{new string('#', filled)}</color><color={Dim}>{new string('.', width - filled)}</color>]";
    }

    /// <summary>A text oscilloscope trace of the given amplitude and frequency.</summary>
    public static string Wave(float amplitude, float frequency, float time, int width = 40)
    {
        const string levels = "_.-~^";
        var sb = new StringBuilder($"<color={Green}>");
        for (int i = 0; i < width; i++)
        {
            float s = Mathf.Sin(i * frequency * 0.35f + time * 9f) * amplitude
                      + (Mathf.PerlinNoise(i * 0.7f, time * 4f) - 0.5f) * 0.25f;
            int k = Mathf.Clamp(Mathf.RoundToInt((s * 0.5f + 0.5f) * (levels.Length - 1)), 0, levels.Length - 1);
            sb.Append(levels[k]);
        }
        return sb.Append("</color>").ToString();
    }
}
