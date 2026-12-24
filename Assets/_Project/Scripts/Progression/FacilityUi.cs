using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The look of the facility's flat screens (the main menu, the research grid, the run report, the
/// pause and override menus), built in code: dark green-black panels with a thin green border,
/// green-on-black VT323 text and scanlines. Layout helpers place rects by their top-left corner in
/// a 1920×1080 reference frame, as MainMenuBuilder does.
/// </summary>
public static class FacilityUi
{
    public static readonly Color Background = new Color(0.008f, 0.014f, 0.011f);
    public static readonly Color PanelColor = new Color(0.015f, 0.035f, 0.025f, 0.94f);
    public static readonly Color Border = new Color(0.25f, 0.45f, 0.3f, 0.9f);
    public static readonly Color Green = new Color(0.72f, 0.97f, 0.76f);
    public static readonly Color Dim = new Color(0.42f, 0.66f, 0.48f);
    public static readonly Color RowIdle = new Color(0.03f, 0.07f, 0.045f, 0.6f);
    public static readonly Color RowSelected = new Color(0.1f, 0.26f, 0.14f, 0.95f);
    public static readonly Color Amber = new Color(1f, 0.7f, 0.28f);
    public static readonly Color Red = new Color(1f, 0.29f, 0.24f);

    public const string GreenHex = "#B8F8C2";
    public const string DimHex = "#6BA87A";
    public const string AmberHex = "#FFB347";
    public const string RedHex = "#FF4A3D";
    public const string WhiteHex = "#E8F5E9";

    const int UiLayer = 5;

    static TMP_FontAsset font;
    static Texture2D scanlines;
    static readonly List<RectTransform> pointerPanels = new List<RectTransform>();
    static int modal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        modal = 0;
        pointerPanels.Clear();
    }

    // ---------------------------------------------------------------- input ownership

    /// <summary>A modal screen (pause, run report) is open: the desk and menus ignore the mouse and keys.</summary>
    public static bool ModalOpen => modal > 0;

    public static void PushModal() => modal++;
    public static void PopModal() => modal = Mathf.Max(0, modal - 1);

    /// <summary>Panels that take the mouse while the pointer is over them (the override menu).</summary>
    public static void RegisterPointerPanel(RectTransform panel) { if (!pointerPanels.Contains(panel)) pointerPanels.Add(panel); }
    public static void UnregisterPointerPanel(RectTransform panel) => pointerPanels.Remove(panel);

    /// <summary>Something on the screen is worked with the pointer: a room, where the mouse only looks about, lets go of the cursor for it.</summary>
    public static bool NeedsCursor
    {
        get
        {
            if (modal > 0) return true;
            foreach (var p in pointerPanels) if (p != null && p.gameObject.activeInHierarchy) return true;
            return false;
        }
    }

    /// <summary>Whether the pointer belongs to an overlay rather than the screen underneath.</summary>
    public static bool PointerCaptured(Vector2 pointer)
    {
        if (modal > 0) return true;
        foreach (var p in pointerPanels)
            if (p != null && p.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(p, pointer, null)) return true;
        return false;
    }

    // ---------------------------------------------------------------- assets

    public static TMP_FontAsset Font
    {
        get
        {
            if (font != null) return font;
            var theme = Resources.Load<FacilityUiTheme>("FacilityUiTheme");
            font = theme != null && theme.font != null ? theme.font : TMP_Settings.defaultFontAsset;
            return font;
        }
    }

    public static Texture2D Scanlines
    {
        get
        {
            if (scanlines != null) return scanlines;
            scanlines = new Texture2D(1, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Scanlines" };
            scanlines.SetPixels(new[] { new Color(0, 0, 0, 0.55f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f) });
            scanlines.Apply();
            return scanlines;
        }
    }

    // ---------------------------------------------------------------- building

    /// <summary>A screen-space overlay canvas scaled from 1920×1080, drawn above lower sorting orders.</summary>
    public static RectTransform Canvas(string name, int sortingOrder, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = UiLayer;
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)go.transform;
    }

    public static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color color, bool border)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        Place(rt, parent, x, y, w, h);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (border)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Border;
            outline.effectDistance = new Vector2(2f, -2f);
        }
        return rt;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, float x, float y, float w, float h, float size, TextAlignmentOptions align)
    {
        var text = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        Place(text.rectTransform, parent, x, y, w, h);
        var f = Font;
        if (f != null) { text.font = f; text.fontSharedMaterial = f.material; }
        text.fontSize = size;
        text.alignment = align;
        text.color = Green;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }

    /// <summary>Lets a line get smaller, down to that part of its size, before it runs out of its place: other languages are longer.</summary>
    public static void MayShrink(TMP_Text text, float least = 0.7f)
    {
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = text.fontSize * least;
        text.enableAutoSizing = true;
    }

    public static void Rule(Transform parent, float x, float y, float w) => Panel(parent, "Rule", x, y, w, 2, Border, false);

    /// <summary>The header every facility screen shares: SCP FOUNDATION, a subtitle, the clock and the motto.</summary>
    public static TextMeshProUGUI Header(Transform root, string subtitle)
    {
        Loc.Sign(Text(root, "Title", 72, 58, 900, 60, 64, TextAlignmentOptions.TopLeft), "<b>SCP</b> FOUNDATION");
        var sub = Text(root, "Subtitle", 72, 122, 1200, 34, 30, TextAlignmentOptions.TopLeft);
        Loc.Sign(sub, subtitle);
        sub.color = Dim;
        var clock = Text(root, "Clock", 1348, 64, 500, 36, 32, TextAlignmentOptions.TopRight);
        var motto = Text(root, "Motto", 1348, 104, 500, 32, 28, TextAlignmentOptions.TopRight);
        Loc.Sign(motto, "SECURE. CONTAIN. PROTECT.");
        motto.color = Dim;
        Rule(root, 72, 172, 1776);
        return clock;
    }

    /// <summary>Scanlines over the whole canvas; scroll them with ScrollScanlines.</summary>
    public static RawImage ScanlineOverlay(Transform root, float alpha = 0.5f)
    {
        var lines = new GameObject("Scanlines", typeof(RectTransform)).AddComponent<RawImage>();
        lines.rectTransform.SetParent(root, false);
        lines.gameObject.layer = UiLayer;
        Stretch(lines.rectTransform);
        lines.texture = Scanlines;
        lines.uvRect = new Rect(0, 0, 1, 1080f / 3f);
        lines.color = new Color(1, 1, 1, alpha);
        lines.raycastTarget = false;
        return lines;
    }

    public static void ScrollScanlines(RawImage lines)
    {
        if (lines == null) return;
        var uv = lines.uvRect;
        uv.y = Mathf.Repeat(uv.y + Time.unscaledDeltaTime * 0.6f, 1f);
        lines.uvRect = uv;
    }

    /// <summary>A selectable row like the main menu's: a panel with a label, highlighted when selected.</summary>
    public class Row
    {
        public RectTransform Rect;
        public Image Back;
        public TextMeshProUGUI Label;
        public string Text;
        public bool Enabled = true;

        public bool Contains(Vector2 screenPoint) => Rect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(Rect, screenPoint, null);

        public void Paint(bool selected)
        {
            Back.color = selected ? RowSelected : RowIdle;
            Label.text = (selected ? $"<color={GreenHex}>></color> " : "  ") + Text;
            Label.color = !Enabled ? Dim * 0.8f : selected ? Green : Dim;
        }
    }

    public static Row MakeRow(Transform parent, string name, float x, float y, float w, float h, float size, string label)
    {
        var back = Panel(parent, name, x, y, w, h, PanelColor, true);
        var text = Text(back, "Label", 24, 0, w - 48, h, size, TextAlignmentOptions.Left);
        var row = new Row { Rect = back, Back = back.GetComponent<Image>(), Label = text, Text = label };
        row.Paint(false);
        return row;
    }

    /// <summary>Positions a rect by its top-left corner, in pixels from its parent's top-left.</summary>
    public static void Place(RectTransform rt, Transform parent, float x, float y, float w, float h)
    {
        rt.SetParent(parent, false);
        rt.gameObject.layer = UiLayer;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    public static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    /// <summary>A number with thousands separators.</summary>
    public static string Num(float value) => Mathf.FloorToInt(value).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A blinking text cursor.</summary>
    public static string Caret => Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f ? "_" : " ";
}
