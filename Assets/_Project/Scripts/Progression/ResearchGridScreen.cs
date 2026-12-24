using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The research grid: the upgrade tree, drawn on the facility's terminal in the main menu's style.
/// Nodes show once their prerequisites are authorized; one step further they show as classified
/// silhouettes, and beyond that nothing. Each node reads at a glance: authorized (filled), ready
/// and affordable (pulsing bright border and glow, cost in green), ready but too dear (dim, cost in
/// red), part-bought (pips), classified (redacted). Clicking buys the next level, with a chime, a
/// flash and the knowledge counting down, or refuses with a buzz and a shake, and says why on the
/// prompt line. Drag to pan, wheel to zoom, Tab to jump to the next affordable node, Esc to leave.
/// </summary>
public class ResearchGridScreen : MonoBehaviour
{
    const float UnitX = 185f, UnitY = 160f;
    const float MinZoom = 0.45f, MaxZoom = 1.5f;
    const float ViewX = 72f, ViewY = 240f, ViewW = 1220f, ViewH = 660f;
    const float DetailX = 1316f, DetailW = 532f;

    static readonly Color FillIdle = new Color(0.02f, 0.05f, 0.032f, 1f);
    static readonly Color FillPartial = new Color(0.05f, 0.14f, 0.08f, 1f);
    static readonly Color FillOwned = new Color(0.1f, 0.3f, 0.15f, 1f);
    static readonly Color FillClassified = new Color(0.018f, 0.022f, 0.02f, 1f);
    static readonly Color FrameClassified = new Color(0.17f, 0.21f, 0.18f, 1f);
    static readonly Color LinkOwned = new Color(0.55f, 0.95f, 0.62f, 0.9f);
    static readonly Color LinkOpen = new Color(0.36f, 0.6f, 0.42f, 0.7f);
    static readonly Color LinkClassified = new Color(0.16f, 0.21f, 0.18f, 0.9f);

    class NodeView
    {
        public UpgradeNode Node;
        public RectTransform Root, Body;
        public Image Glow, Frame, Fill, Inner;
        public TextMeshProUGUI Code, Pips, Title, Sub;
        public CanvasGroup Group;
        public NodeState State = (NodeState)(-1);
        public float Flash, Shake, Reveal = 1f;
        public Color FlashColor;
        public float Size;
    }

    class LinkView
    {
        public NodeView From, To;
        public readonly List<Image> Segments = new List<Image>();
    }

    class WingLabel
    {
        public string Keystone;
        public TextMeshProUGUI Text;
        public string Name;
        public Image Divider;
    }

    class Floater
    {
        public TextMeshProUGUI Text;
        public float Age;
        public Vector2 Start;
    }

    public bool IsOpen { get; private set; }
    public event System.Action Closed;

    RectTransform canvas, viewport, content;
    RawImage gridDots, scanlines;
    TextMeshProUGUI clock, knowledgeText, prompt, footer, keys;
    TextMeshProUGUI dHeader, dTitle, dKind, dBody, dEffect, dLevel, dRequires, dCost, dAction;
    Image dActionBack;
    FacilityUi.Row backRow;
    readonly List<NodeView> views = new List<NodeView>();
    readonly Dictionary<string, NodeView> byId = new Dictionary<string, NodeView>();
    readonly List<LinkView> links = new List<LinkView>();
    readonly List<WingLabel> wings = new List<WingLabel>();
    readonly List<Floater> floaters = new List<Floater>();

    Vector2 pan;
    float zoom = 0.75f;
    bool dragging;
    Vector2 dragLast;
    NodeView hovered, selected;
    float shownKnowledge;
    float knowledgeFlash;
    string promptText = "";
    string promptColor = FacilityUi.GreenHex;
    float promptAge;
    float promptHold;
    int tabCursor = -1;
    int openedFrame = -1;

    RectTransform host;
    System.Func<Vector2> pointerOn;

    // ---------------------------------------------------------------- open / close

    /// <summary>On a monitor in the room (WorldScreen) instead of over the whole screen: its canvas, 1920×1080, and where the mouse is on it. It stays drawn while it is closed.</summary>
    public void Embed(RectTransform on, System.Func<Vector2> pointer)
    {
        host = on;
        pointerOn = pointer;
        Build();
        shownKnowledge = ResearchProgress.Knowledge;
        foreach (var v in views) v.State = ResearchProgress.State(v.Node);
        Refresh(true);
        var target = Frontier();
        Select(target);
        CenterOn(target != null ? target.Node.Position : Vector2.zero, true);
        Animate(0f);
    }

    public void Open(string focus = null)
    {
        if (canvas == null) Build();
        canvas.gameObject.SetActive(true);
        IsOpen = true;
        openedFrame = Time.frameCount;
        backRow.Text = $"[ESC]  {Loc.T("BACK TO THE CASE BOARD")}";
        shownKnowledge = ResearchProgress.Knowledge;
        foreach (var v in views) v.State = ResearchProgress.State(v.Node);
        Refresh(true);
        var target = focus != null && byId.TryGetValue(focus, out var f) ? f : Frontier();
        Select(target);
        CenterOn(target != null ? target.Node.Position : Vector2.zero, true);
        int ready = ResearchProgress.AffordableCount();
        Say(ready > 0 ? Loc.F("{0} NODES READY FOR AUTHORIZATION.", ready) : Loc.T("SELECT A NODE. RUN EXPERIMENTS TO EARN KNOWLEDGE."), FacilityUi.GreenHex, 0f);
        UiSounds.Open();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        dragging = false;
        if (host == null) canvas.gameObject.SetActive(false);
        UiSounds.Tick();
        Closed?.Invoke();
    }

    /// <summary>The node to show first: the cheapest one ready to buy, else the last thing authorized.</summary>
    NodeView Frontier()
    {
        var ready = views.Where(v => ResearchProgress.State(v.Node) == NodeState.Available)
            .OrderByDescending(v => ResearchProgress.CanAfford(v.Node))
            .ThenBy(v => ResearchProgress.NextCost(v.Node)).FirstOrDefault();
        return ready ?? byId[UpgradeCatalog.Root];
    }

    // ---------------------------------------------------------------- building

    void Build()
    {
        // A root canvas of its own: nested under the menu's canvas it would lose its scaler.
        canvas = host != null ? host : FacilityUi.Canvas("ResearchGrid", 50);
        var root = canvas.transform;
        FacilityUi.Stretch(FacilityUi.Panel(root, "Background", 0, 0, 0, 0, FacilityUi.Background, false));
        FacilityUi.Panel(root, "Frame", 40, 40, 1840, 1000, FacilityUi.PanelColor, true);
        clock = FacilityUi.Header(root, "SITE-19  //  RESEARCH DIRECTORATE  //  RESEARCH GRID");

        var title = FacilityUi.Text(root, "GridTitle", 72, 194, 820, 36, 32, TextAlignmentOptions.TopLeft);
        Loc.Sign(title, "AUTHORIZE RESEARCH");
        title.color = FacilityUi.Dim;
        knowledgeText = FacilityUi.Text(root, "Knowledge", 900, 186, 948, 44, 40, TextAlignmentOptions.TopRight);

        // Tree viewport.
        viewport = FacilityUi.Panel(root, "Viewport", ViewX, ViewY, ViewW, ViewH, new Color(0.004f, 0.009f, 0.006f, 1f), true);
        viewport.gameObject.AddComponent<RectMask2D>();
        gridDots = new GameObject("Dots", typeof(RectTransform)).AddComponent<RawImage>();
        gridDots.rectTransform.SetParent(viewport, false);
        FacilityUi.Stretch(gridDots.rectTransform);
        gridDots.texture = DotTexture();
        gridDots.color = new Color(1f, 1f, 1f, 0.8f);
        gridDots.raycastTarget = false;
        // Centre pivot, so pan is measured from the middle of the view.
        var viewCentre = new GameObject("Centre", typeof(RectTransform)).GetComponent<RectTransform>();
        viewCentre.SetParent(viewport, false);
        viewCentre.anchorMin = viewCentre.anchorMax = viewCentre.pivot = new Vector2(0.5f, 0.5f);
        viewCentre.sizeDelta = Vector2.zero;
        content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(viewCentre, false);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
        content.sizeDelta = Vector2.zero;

        var linkLayer = Layer("Links");
        var labelLayer = Layer("Labels");
        var nodeLayer = Layer("Nodes");
        Layer("Floaters");

        BuildWings(labelLayer);
        foreach (var node in UpgradeCatalog.Nodes) BuildNode(nodeLayer, node);
        foreach (var v in views)
            foreach (var r in v.Node.Requires)
                if (byId.TryGetValue(r, out var from)) BuildLink(linkLayer, from, v);

        // Detail panel.
        var panel = FacilityUi.Panel(root, "Detail", DetailX, ViewY, DetailW, ViewH, FacilityUi.PanelColor, true);
        dHeader = FacilityUi.Text(panel, "Header", 24, 18, DetailW - 48, 30, 26, TextAlignmentOptions.TopLeft);
        dHeader.color = FacilityUi.Dim;
        dTitle = FacilityUi.Text(panel, "Title", 24, 52, DetailW - 48, 96, 46, TextAlignmentOptions.TopLeft);
        dTitle.textWrappingMode = TextWrappingModes.Normal;
        dTitle.lineSpacing = -18f;
        dKind = FacilityUi.Text(panel, "Kind", 24, 150, DetailW - 48, 30, 28, TextAlignmentOptions.TopLeft);
        FacilityUi.Rule(panel, 24, 188, DetailW - 48);
        dBody = FacilityUi.Text(panel, "Body", 24, 202, DetailW - 48, 150, 28, TextAlignmentOptions.TopLeft);
        dBody.textWrappingMode = TextWrappingModes.Normal;
        dBody.lineSpacing = -8f;
        dBody.color = FacilityUi.Dim;
        FacilityUi.MayShrink(dBody, 0.85f);
        dEffect = FacilityUi.Text(panel, "Effect", 24, 360, DetailW - 48, 64, 28, TextAlignmentOptions.TopLeft);
        dEffect.lineSpacing = -4f;
        FacilityUi.MayShrink(dEffect);
        dLevel = FacilityUi.Text(panel, "Level", 24, 430, DetailW - 48, 32, 28, TextAlignmentOptions.TopLeft);
        dRequires = FacilityUi.Text(panel, "Requires", 24, 468, DetailW - 48, 84, 26, TextAlignmentOptions.TopLeft);
        dRequires.lineSpacing = -6f;
        dCost = FacilityUi.Text(panel, "Cost", 24, 556, DetailW - 48, 40, 34, TextAlignmentOptions.TopLeft);
        var actionBack = FacilityUi.Panel(panel, "Action", 16, ViewH - 62, DetailW - 32, 48, FacilityUi.RowIdle, true);
        dActionBack = actionBack.GetComponent<Image>();
        dAction = FacilityUi.Text(actionBack, "Label", 16, 0, DetailW - 64, 48, 32, TextAlignmentOptions.Left);

        // Prompt and footer, as on the scheduler.
        prompt = FacilityUi.Text(root, "Prompt", 72, 914, 1220, 40, 32, TextAlignmentOptions.TopLeft);
        prompt.overflowMode = TextOverflowModes.Ellipsis;
        FacilityUi.MayShrink(prompt);
        backRow = FacilityUi.MakeRow(root, "Row_Back", DetailX, 908, DetailW, 48, 30, $"[ESC]  {Loc.T("BACK TO THE CASE BOARD")}");
        FacilityUi.Rule(root, 72, 962, 1776);
        footer = FacilityUi.Text(root, "Footer", 72, 978, 780, 40, 30, TextAlignmentOptions.TopLeft);
        FacilityUi.MayShrink(footer);
        keys = FacilityUi.Text(root, "Keys", 872, 980, 976, 40, 26, TextAlignmentOptions.TopRight);
        Loc.Sign(keys, "[DRAG] PAN   [WHEEL] ZOOM   [CLICK] AUTHORIZE   [TAB] NEXT READY   [F1] OVERRIDE   [ESC] BACK");
        Loc.Changed += Reword;
        keys.color = FacilityUi.Dim;
        FacilityUi.MayShrink(keys);
        // A real tube has its own.
        if (host != null) return;
        scanlines = FacilityUi.ScanlineOverlay(root);
        canvas.gameObject.SetActive(false);
    }

    /// <summary>In another language: on the monitor in the menu's room it stays drawn while the settings are open.</summary>
    void Reword()
    {
        backRow.Text = $"[ESC]  {Loc.T("BACK TO THE CASE BOARD")}";
        backRow.Paint(false);
        promptText = "";
        promptHold = 0.01f;
        Refresh(true);
    }

    Transform Layer(string name)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(content, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    static Vector2 ToContent(Vector2 grid) => new Vector2(grid.x * UnitX, grid.y * UnitY);

    void BuildWings(Transform layer)
    {
        (string keystone, float x, float divider, string name)[] list =
        {
            (UpgradeCatalog.Root, 3f, -1f, "SCP-939  +  THERMAL CONDITIONING"),
            ("k_049", 8.5f, 6f, "SCP-049  +  PHONETIC RESPONSE"),
            ("k_650", 13.5f, 11f, "SCP-650  +  RADIOLOGICAL EXPOSURE"),
            ("k_106", 18.5f, 16f, "SCP-106  +  CHEMICAL IMMERSION"),
        };
        foreach (var w in list)
        {
            var label = new WingLabel { Keystone = w.keystone, Name = w.name };
            label.Text = FacilityUi.Text(layer, "Wing_" + w.keystone, 0, 0, 620, 34, 28, TextAlignmentOptions.Center);
            Centre(label.Text.rectTransform, ToContent(new Vector2(w.x, 2.6f)), new Vector2(620, 34));
            if (w.divider >= 0f)
            {
                var line = new GameObject("Divider", typeof(RectTransform)).AddComponent<Image>();
                line.raycastTarget = false;
                Centre(line.rectTransform, ToContent(new Vector2(w.divider, 0.1f)), new Vector2(2f, UnitY * 5.4f), layer);
                label.Divider = line;
            }
            wings.Add(label);
        }
    }

    void BuildNode(Transform layer, UpgradeNode node)
    {
        float size = node.Kind switch { NodeKind.Keystone => 124f, NodeKind.Tool => 96f, _ => 76f };
        var v = new NodeView { Node = node, Size = size };
        v.Root = new GameObject("Node_" + node.Id, typeof(RectTransform)).GetComponent<RectTransform>();
        Centre(v.Root, ToContent(node.Position), new Vector2(184f, size + 64f), layer);
        v.Group = v.Root.gameObject.AddComponent<CanvasGroup>();
        v.Group.blocksRaycasts = false;

        v.Body = new GameObject("Body", typeof(RectTransform)).GetComponent<RectTransform>();
        Centre(v.Body, new Vector2(0f, 30f), new Vector2(size, size), v.Root);
        v.Glow = Box(v.Body, "Glow", size + 30f, new Color(0.5f, 1f, 0.6f, 0f));
        v.Frame = Box(v.Body, "Frame", size, FacilityUi.Border);
        v.Fill = Box(v.Body, "Fill", size - 6f, FillIdle);
        if (node.Kind == NodeKind.Keystone)
        {
            // Clearances get a second, inner border.
            v.Inner = Box(v.Body, "Inner", size - 18f, FacilityUi.Border);
            Box(v.Body, "InnerFill", size - 24f, FillIdle).name = "InnerFill";
        }
        float codeSize = node.Kind switch { NodeKind.Keystone => 46f, NodeKind.Tool => 38f, _ => 32f };
        v.Code = FacilityUi.Text(v.Body, "Code", 0, 0, size, size, codeSize, TextAlignmentOptions.Center);
        Centre(v.Code.rectTransform, new Vector2(0f, node.Kind == NodeKind.Minor ? 8f : 0f), new Vector2(size, size * 0.7f));
        v.Pips = FacilityUi.Text(v.Body, "Pips", 0, 0, size, 20, 18, TextAlignmentOptions.Center);
        Centre(v.Pips.rectTransform, new Vector2(0f, -size * 0.5f + 14f), new Vector2(size, 20f));
        v.Title = FacilityUi.Text(v.Root, "Title", 0, 0, 184, 26, 24, TextAlignmentOptions.Center);
        Centre(v.Title.rectTransform, new Vector2(0f, 30f - size * 0.5f - 17f), new Vector2(178f, 26f));
        v.Title.overflowMode = TextOverflowModes.Ellipsis;
        FacilityUi.MayShrink(v.Title, 0.72f);
        v.Sub = FacilityUi.Text(v.Root, "Sub", 0, 0, 184, 24, 22, TextAlignmentOptions.Center);
        Centre(v.Sub.rectTransform, new Vector2(0f, 30f - size * 0.5f - 40f), new Vector2(182f, 24f));
        views.Add(v);
        byId[node.Id] = v;
    }

    void BuildLink(Transform layer, NodeView from, NodeView to)
    {
        var link = new LinkView { From = from, To = to };
        Vector2 a = ToContent(from.Node.Position), b = ToContent(to.Node.Position);
        // Circuit-board routing: across, up or down at the midpoint, across again.
        var points = new List<Vector2> { a };
        if (!Mathf.Approximately(a.y, b.y) && !Mathf.Approximately(a.x, b.x))
        {
            float mx = (a.x + b.x) * 0.5f;
            points.Add(new Vector2(mx, a.y));
            points.Add(new Vector2(mx, b.y));
        }
        points.Add(b);
        for (int i = 0; i < points.Count - 1; i++)
        {
            var seg = new GameObject("Link", typeof(RectTransform)).AddComponent<Image>();
            seg.raycastTarget = false;
            var rt = seg.rectTransform;
            rt.SetParent(layer, false);
            Vector2 p = points[i], q = points[i + 1];
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (p + q) * 0.5f;
            bool horizontal = Mathf.Abs(q.x - p.x) > Mathf.Abs(q.y - p.y);
            float length = (q - p).magnitude + 3f;
            rt.sizeDelta = horizontal ? new Vector2(length, 3f) : new Vector2(3f, length);
            link.Segments.Add(seg);
        }
        links.Add(link);
    }

    static Image Box(Transform parent, string name, float size, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        img.raycastTarget = false;
        img.color = color;
        Centre(img.rectTransform, Vector2.zero, new Vector2(size, size), parent);
        return img;
    }

    static void Centre(RectTransform rt, Vector2 position, Vector2 size, Transform parent = null)
    {
        if (parent != null) rt.SetParent(parent, false);
        rt.gameObject.layer = 5;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    static Texture2D DotTexture()
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "GridDots" };
        var px = new Color[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
        var dot = new Color(0.2f, 0.4f, 0.27f, 0.55f);
        px[0] = px[1] = px[n] = px[n + 1] = dot;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    void OnDestroy()
    {
        Loc.Changed -= Reword;
        if (canvas != null && host == null) Destroy(canvas.gameObject);
    }

    // ---------------------------------------------------------------- frame

    void Update()
    {
        if (!IsOpen) return;
        float dt = Time.unscaledDeltaTime;
        clock.text = System.DateTime.Now.ToString("dd/MM/yyyy   HH:mm:ss");
        FacilityUi.ScrollScanlines(scanlines);
        HandleInput();
        Refresh(false);
        Animate(dt);
    }

    void HandleInput()
    {
        // The click or key that opened the grid is not also a purchase.
        if (Time.frameCount == openedFrame) return;
        var mouse = Mouse.current;
        var keyboard = Keyboard.current;
        Vector2 pointer = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        bool captured = FacilityUi.PointerCaptured(pointer);
        if (pointerOn != null) pointer = pointerOn();

        if (keyboard != null && !FacilityUi.ModalOpen)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (keyboard.tabKey.wasPressedThisFrame) NextReady();
            if ((keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) && selected != null) Buy(selected);
            var move = Vector2.zero;
            if (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) move.x += 1f;
            if (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) move.x -= 1f;
            if (keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed) move.y -= 1f;
            if (keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) move.y += 1f;
            if (move != Vector2.zero) { pan += move * 900f * Time.unscaledDeltaTime; ClampPan(); }
        }
        if (mouse == null) return;

        bool overBack = !captured && backRow.Contains(pointer);
        backRow.Paint(overBack);
        if (overBack && mouse.leftButton.wasPressedThisFrame) { Close(); return; }

        bool inView = !captured && RectTransformUtility.RectangleContainsScreenPoint(viewport, pointer, null);
        var over = inView && !dragging ? NodeAt(pointer) : null;
        if (over != hovered)
        {
            hovered = over;
            if (hovered != null) { Select(hovered); UiSounds.Tick(); }
        }

        if (inView && mouse.leftButton.wasPressedThisFrame)
        {
            if (hovered != null) Buy(hovered);
            else { dragging = true; dragLast = pointer; }
        }
        if (inView && (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)) { dragging = true; dragLast = pointer; }
        if (dragging)
        {
            if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed && !mouse.middleButton.isPressed) dragging = false;
            else
            {
                pan += (pointer - dragLast) / CanvasScale();
                dragLast = pointer;
                ClampPan();
            }
        }

        float scroll = mouse.scroll.ReadValue().y;
        if (inView && Mathf.Abs(scroll) > 0.01f)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, pointer, null, out var local);
            local -= viewport.rect.center;
            var under = (local - pan) / zoom;
            zoom = Mathf.Clamp(zoom * (scroll > 0 ? 1.12f : 1f / 1.12f), MinZoom, MaxZoom);
            pan = local - under * zoom;
            ClampPan();
        }
    }

    float CanvasScale() => canvas.GetComponent<Canvas>().scaleFactor;

    NodeView NodeAt(Vector2 pointer)
    {
        foreach (var v in views)
        {
            if (v.State == NodeState.Hidden) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(v.Body, pointer, null)) return v;
        }
        return null;
    }

    void NextReady()
    {
        var ready = views.Where(v => ResearchProgress.CanAfford(v.Node)).ToList();
        if (ready.Count == 0)
        {
            ready = views.Where(v => v.State == NodeState.Available).OrderBy(v => ResearchProgress.NextCost(v.Node)).ToList();
            if (ready.Count == 0) return;
            Say(Loc.T("NOTHING AFFORDABLE. SHOWING THE NEXT NODE IN REACH."), FacilityUi.AmberHex);
        }
        tabCursor = (tabCursor + 1) % ready.Count;
        Select(ready[tabCursor]);
        CenterOn(ready[tabCursor].Node.Position, false);
        UiSounds.Tick();
    }

    void CenterOn(Vector2 grid, bool instant)
    {
        // Across to the node. Zoomed out, all five rows fit, so the view stays on the middle row;
        // zoomed in, it follows the node up and down.
        float y = Mathf.Lerp(-0.05f, grid.y, Mathf.InverseLerp(0.8f, 1.3f, zoom));
        pan = -ToContent(new Vector2(grid.x, y)) * zoom;
        ClampPan();
    }

    void ClampPan()
    {
        // Keep the drawn part of the grid in view.
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var v in views)
        {
            if (v.State == NodeState.Hidden) continue;
            var p = ToContent(v.Node.Position);
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
        }
        if (minX > maxX) return;
        float marginX = ViewW * 0.4f, marginY = ViewH * 0.4f;
        pan.x = Mathf.Clamp(pan.x, -maxX * zoom - marginX + ViewW * 0.1f, -minX * zoom + marginX - ViewW * 0.1f);
        pan.y = Mathf.Clamp(pan.y, -maxY * zoom - marginY, -minY * zoom + marginY);
    }

    // ---------------------------------------------------------------- buying

    void Buy(NodeView v)
    {
        var node = v.Node;
        int cost = ResearchProgress.NextCost(node);
        var before = views.ToDictionary(x => x, x => x.State);
        switch (ResearchProgress.TryBuy(node))
        {
            case PurchaseResult.Bought:
                int level = ResearchProgress.Level(node.Id);
                v.Flash = 1f;
                v.FlashColor = Color.white;
                Float(v, $"-{FacilityUi.Num(cost)}", FacilityUi.AmberHex);
                UiSounds.Chime();
                string what = node.Kind == NodeKind.Minor
                    ? $"{node.Name}, {Loc.T("LEVEL")} {level}/{node.MaxLevel}. {node.Effect(level)}."
                    : node.Kind == NodeKind.Keystone ? (node.Id == "o5" ? $"{node.Name}." : $"{node.Name}. {Loc.T("NEW CHAMBER ON THE CASE BOARD.")}")
                    : node.Stat != UpgradeStat.None ? $"{node.Name}. {node.Effect(level)}." : $"{node.Name}. {Loc.T("CONTROL FITTED TO THE DESK.")}";
                Say(Loc.F("AUTHORIZED: {0}", what), FacilityUi.GreenHex);
                Refresh(true);
                // Newly declassified nodes fade in, one after another.
                int order = 0;
                foreach (var x in views)
                    if (before[x] != x.State && x != v && x.State != NodeState.Hidden && before[x] is NodeState.Hidden or NodeState.Classified)
                    {
                        x.Reveal = -0.15f * order++;
                        x.Flash = 0.6f;
                        x.FlashColor = FacilityUi.Green;
                    }
                if (order > 0) Say(Loc.F("AUTHORIZED: {0} DECLASSIFIED: +{1}.", what, order), FacilityUi.GreenHex);
                break;
            case PurchaseResult.TooExpensive:
                v.Shake = 1f;
                v.Flash = 0.8f;
                v.FlashColor = FacilityUi.Red;
                knowledgeFlash = 1f;
                UiSounds.Buzz();
                Say(Loc.F("DENIED: INSUFFICIENT KNOWLEDGE. {0} MORE REQUIRED.", FacilityUi.Num(cost - ResearchProgress.Knowledge)), FacilityUi.RedHex);
                break;
            case PurchaseResult.Maxed:
                v.Flash = 0.5f;
                v.FlashColor = FacilityUi.Amber;
                UiSounds.Clunk();
                Say(Loc.F(node.MaxLevel > 1 ? "{0}: THIS IS ITS LAST LEVEL." : "{0}: ALREADY AUTHORIZED.", node.Name), FacilityUi.AmberHex);
                break;
            default:
                v.Shake = 0.6f;
                UiSounds.Clunk();
                var missing = node.Requires.Where(r => !ResearchProgress.Has(r)).Select(r => ResearchProgress.Visible(UpgradeCatalog.Get(r)) ? UpgradeCatalog.Title(r) : Loc.T("[REDACTED]"));
                Say(Loc.F("CLASSIFIED. TO BE AUTHORIZED FIRST: {0}.", string.Join(", ", missing)), FacilityUi.AmberHex);
                break;
        }
        Select(v);
    }

    void Float(NodeView v, string text, string color)
    {
        var label = FacilityUi.Text(content.Find("Floaters"), "Floater", 0, 0, 200, 40, 34, TextAlignmentOptions.Center);
        label.text = $"<color={color}>{text}</color>";
        var start = ToContent(v.Node.Position) + new Vector2(0f, 30f + v.Size * 0.5f);
        Centre(label.rectTransform, start, new Vector2(200f, 40f));
        floaters.Add(new Floater { Text = label, Start = start });
    }

    void Say(string text, string color, float hold = 4f)
    {
        promptText = text;
        promptColor = color;
        promptAge = 0f;
        promptHold = hold;
    }

    // ---------------------------------------------------------------- drawing

    void Refresh(bool force)
    {
        float k = ResearchProgress.Knowledge;
        foreach (var v in views)
        {
            var state = ResearchProgress.State(v.Node);
            if (state != v.State)
            {
                if (!force && v.State is NodeState.Hidden or NodeState.Classified && state != NodeState.Hidden) { v.Reveal = 0f; v.Flash = 0.6f; v.FlashColor = FacilityUi.Green; }
                v.State = state;
            }
            v.Root.gameObject.SetActive(state != NodeState.Hidden);
            PaintNode(v, k);
        }
        foreach (var link in links) PaintLink(link);
        foreach (var w in wings)
        {
            var key = UpgradeCatalog.Get(w.Keystone);
            var state = ResearchProgress.State(key);
            bool known = state != NodeState.Hidden;
            w.Text.gameObject.SetActive(known);
            if (w.Divider != null) w.Divider.gameObject.SetActive(known);
            if (!known) continue;
            bool open = state == NodeState.Maxed;
            Set(w.Text, open ? Loc.T(w.Name) : state == NodeState.Available ? $"{w.Name.Split(' ')[0]}  //  {Loc.T("CLEARANCE PENDING")}" : "SCP-███  //  ████████████");
            w.Text.color = open ? FacilityUi.Dim : new Color(0.3f, 0.36f, 0.32f);
            if (w.Divider != null) w.Divider.color = open ? new Color(0.25f, 0.45f, 0.3f, 0.5f) : new Color(0.16f, 0.2f, 0.17f, 0.6f);
        }

        Set(knowledgeText, $"<color={FacilityUi.DimHex}>{Loc.T("KNOWLEDGE")}</color>  {FacilityUi.Num(shownKnowledge)}");
        Set(footer, $"{Loc.T("RUNS ON FILE")}: <color={FacilityUi.GreenHex}>{ResearchProgress.Runs}</color>    {Loc.T("NODES AUTHORIZED")}: <color={FacilityUi.GreenHex}>{ResearchProgress.OwnedCount()}/{UpgradeCatalog.Nodes.Count}</color>    {Loc.T("KNOWLEDGE TO DATE")}: <color={FacilityUi.GreenHex}>{FacilityUi.Num(ResearchProgress.Lifetime)}</color>");
        PaintDetail(selected);
        UpdatePrompt();
    }

    void PaintNode(NodeView v, float knowledge)
    {
        var node = v.Node;
        int level = ResearchProgress.Level(node.Id);
        int cost = node.Cost(level);
        bool keystone = node.Kind == NodeKind.Keystone;
        bool affordable = v.State == NodeState.Available && knowledge >= cost;
        Color accent = keystone ? FacilityUi.Amber : FacilityUi.Green;

        string code = node.Code, title = node.Name, sub;
        Color frame, fill, codeColor;
        switch (v.State)
        {
            case NodeState.Maxed:
                frame = accent;
                fill = keystone ? new Color(0.3f, 0.2f, 0.06f, 1f) : FillOwned;
                codeColor = keystone ? new Color(1f, 0.86f, 0.6f) : FacilityUi.Green;
                sub = $"<color={FacilityUi.DimHex}>{Loc.T("AUTHORIZED")}</color>";
                break;
            case NodeState.Available:
                frame = affordable ? accent : Color.Lerp(FacilityUi.Border, Color.black, 0.35f);
                fill = level > 0 ? FillPartial : FillIdle;
                codeColor = affordable ? accent : FacilityUi.Dim;
                sub = $"<color={(affordable ? FacilityUi.GreenHex : FacilityUi.RedHex)}>{Loc.F("{0} KN", FacilityUi.Num(cost))}</color>";
                break;
            default:
                frame = FrameClassified;
                fill = FillClassified;
                codeColor = new Color(0.3f, 0.36f, 0.32f);
                code = "???";
                title = new string('█', Mathf.Clamp(node.Title.Length / 2, 4, 9));
                sub = $"<color=#3E4A42>{Loc.T("CLASSIFIED")}</color>";
                break;
        }

        float pulse = affordable ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f) : 0f;
        if (affordable) frame = Color.Lerp(frame * 0.7f, Color.white, pulse * 0.35f);
        v.Glow.color = new Color(accent.r, accent.g, accent.b, affordable ? 0.08f + 0.14f * pulse : 0f);
        if (v.Flash > 0f)
        {
            fill = Color.Lerp(fill, v.FlashColor, v.Flash * 0.8f);
            frame = Color.Lerp(frame, v.FlashColor, v.Flash);
        }
        v.Frame.color = frame;
        v.Fill.color = fill;
        if (v.Inner != null)
        {
            v.Inner.color = Color.Lerp(frame, fill, 0.35f);
            v.Body.Find("InnerFill").GetComponent<Image>().color = fill;
        }
        v.Code.color = codeColor;
        Set(v.Code, code);

        string pips = "";
        if (node.MaxLevel > 1 && v.State != NodeState.Classified)
            pips = $"<color={FacilityUi.GreenHex}>{new string('■', level)}</color><color=#2A3A2E>{new string('■', node.MaxLevel - level)}</color>";
        Set(v.Pips, pips);
        Set(v.Title, title);
        v.Title.color = v.State == NodeState.Classified ? new Color(0.24f, 0.29f, 0.26f) : v.State == NodeState.Maxed ? FacilityUi.Green : FacilityUi.Dim;
        Set(v.Sub, sub);
        bool picked = v == selected;
        v.Title.fontStyle = picked ? FontStyles.Underline : FontStyles.Normal;
    }

    void PaintLink(LinkView link)
    {
        bool shown = link.To.State != NodeState.Hidden && link.From.State != NodeState.Hidden;
        Color color = !shown ? Color.clear
            : link.To.State == NodeState.Maxed || ResearchProgress.Level(link.To.Node.Id) > 0 ? LinkOwned
            : link.To.State == NodeState.Available ? LinkOpen
            : LinkClassified;
        float width = color == LinkOwned ? 4f : color == LinkOpen ? 3f : 2f;
        float alpha = Mathf.Min(Mathf.Clamp01(link.To.Reveal), Mathf.Clamp01(link.From.Reveal));
        foreach (var seg in link.Segments)
        {
            seg.gameObject.SetActive(shown);
            seg.color = new Color(color.r, color.g, color.b, color.a * alpha);
            var size = seg.rectTransform.sizeDelta;
            if (size.x > size.y) size.y = width; else size.x = width;
            seg.rectTransform.sizeDelta = size;
        }
    }

    void Select(NodeView v)
    {
        selected = v;
        PaintDetail(v);
    }

    void PaintDetail(NodeView v)
    {
        if (v == null) return;
        var node = v.Node;
        int level = ResearchProgress.Level(node.Id);
        int cost = node.Cost(level);
        float knowledge = ResearchProgress.Knowledge;
        string branch = node.Branch switch
        {
            NodeBranch.Thermal => "THERMAL DESK",
            NodeBranch.Phonetic => "PHONETIC DESK",
            NodeBranch.Radiological => "RADIOLOGICAL DESK",
            NodeBranch.Chemical => "CHEMICAL DESK",
            _ => "FACILITY",
        };
        branch = Loc.T(branch);

        if (v.State == NodeState.Classified)
        {
            Set(dHeader, $"{Loc.T("NODE")} ███  //  {branch}");
            Set(dTitle, $"<color=#3E4A42>{new string('█', Mathf.Clamp(node.Title.Length, 6, 16))}</color>");
            Set(dKind, $"<color={FacilityUi.AmberHex}>{Loc.T("CLASSIFIED FILE")}</color>");
            Set(dBody, Loc.T("Contents withheld pending clearance. Authorize every prerequisite listed below to declassify this file."));
            Set(dEffect, "");
            Set(dLevel, "");
            Set(dRequires, Requirements(node));
            Set(dCost, $"<color=#3E4A42>{Loc.T("COST")}  ██████</color>");
            Action(Loc.T("CLASSIFIED"), FacilityUi.AmberHex, new Color(0.12f, 0.09f, 0.03f, 0.95f));
            return;
        }

        string kind = node.Kind switch
        {
            NodeKind.Keystone => node.Id == UpgradeCatalog.Root ? "FOUNDING CHARTER" : node.Id == "o5" ? "COUNCIL CLEARANCE" : "CHAMBER CLEARANCE",
            NodeKind.Tool => node.Stat != UpgradeStat.None ? "FACILITY AUTHORIZATION" : "TOOL AUTHORIZATION",
            _ => "PROTOCOL UPGRADE",
        };
        Set(dHeader, $"{Loc.T("NODE")} {node.Code}  //  {branch}");
        Set(dTitle, node.Name);
        Set(dKind, $"<color={(node.Kind == NodeKind.Keystone ? FacilityUi.AmberHex : FacilityUi.GreenHex)}>{Loc.T(kind)}</color>" +
                   (node.Kind == NodeKind.Keystone && v.State != NodeState.Maxed ? $"  <color={FacilityUi.DimHex}>// {Loc.T("MAJOR")}</color>" : ""));
        Set(dBody, node.About);

        if (node.Stat != UpgradeStat.None)
        {
            string now = level > 0 ? node.Effect(level) : "--";
            string next = level < node.MaxLevel ? node.Effect(level + 1) : "";
            Set(dEffect, $"<color={FacilityUi.DimHex}>{Loc.T("NOW")}</color><pos={EffectAt}>{now}" + (next != "" ? $"\n<color={FacilityUi.DimHex}>{Loc.T("NEXT")}</color><pos={EffectAt}><color={FacilityUi.WhiteHex}>{next}</color>" : ""));
        }
        else Set(dEffect, $"<color={FacilityUi.DimHex}>{Loc.T("EFFECT")}</color>  {Loc.T(node.Kind == NodeKind.Keystone ? "OPENS A NEW TEST CHAMBER" : "FITS A NEW DESK CONTROL")}");

        Set(dLevel, node.MaxLevel > 1
            ? $"<color={FacilityUi.DimHex}>{Loc.T("LEVEL")}</color>  {level}/{node.MaxLevel}  <color={FacilityUi.GreenHex}>{new string('■', level)}</color><color=#2A3A2E>{new string('■', node.MaxLevel - level)}</color>"
            : "");
        Set(dRequires, Requirements(node));

        switch (v.State)
        {
            case NodeState.Maxed:
                Set(dCost, $"<color={FacilityUi.DimHex}>{Loc.T("COST")}</color>  <color={FacilityUi.DimHex}>{Loc.T("PAID")}</color>");
                Action(Loc.T(node.MaxLevel > 1 ? "AUTHORIZED  //  ALL LEVELS" : "AUTHORIZED"), FacilityUi.GreenHex, FacilityUi.RowSelected);
                break;
            default:
                bool affordable = knowledge >= cost;
                Set(dCost, $"<color={FacilityUi.DimHex}>{Loc.T("COST")}</color>  <color={(affordable ? FacilityUi.GreenHex : FacilityUi.RedHex)}>{FacilityUi.Num(cost)}</color> <size=70%><color={FacilityUi.DimHex}>{Loc.T("KNOWLEDGE")}</color></size>");
                if (affordable)
                {
                    bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
                    Action($"[{Loc.T("CLICK")}] {(level > 0 ? Loc.F("AUTHORIZE LEVEL {0}", level + 1) : Loc.T("AUTHORIZE"))}{(blink ? "_" : " ")}", FacilityUi.GreenHex, new Color(0.08f, 0.24f, 0.12f, 0.95f));
                }
                else Action(Loc.F("{0} MORE KNOWLEDGE", FacilityUi.Num(cost - knowledge)), FacilityUi.RedHex, new Color(0.18f, 0.04f, 0.03f, 0.95f));
                break;
        }
    }

    string Requirements(UpgradeNode node)
    {
        if (node.Requires.Length == 0) return $"<color={FacilityUi.DimHex}>{Loc.T("REQUIRES")}</color>  --";
        var parts = node.Requires.Select(r =>
        {
            var req = UpgradeCatalog.Get(r);
            bool has = ResearchProgress.Has(r);
            string name = ResearchProgress.Visible(req) ? req.Name : Loc.T("[REDACTED]");
            return has ? $"<color={FacilityUi.GreenHex}>[OK]</color> {name}" : $"<color={FacilityUi.RedHex}>[--]</color> <color={FacilityUi.DimHex}>{name}</color>";
        });
        return $"<color={FacilityUi.DimHex}>{Loc.T("REQUIRES")}</color>\n" + string.Join("\n", parts);
    }

    void Action(string text, string color, Color back)
    {
        Set(dAction, $"<color={color}>{text}</color>");
        dActionBack.color = back;
    }

    void UpdatePrompt()
    {
        string text = promptText;
        int shown = Mathf.Min(text.Length, Mathf.FloorToInt(promptAge * 90f));
        Set(prompt, $"<color={promptColor}>> {text.Substring(0, shown)}{FacilityUi.Caret}</color>");
    }

    void Animate(float dt)
    {
        promptAge += dt;
        if (promptHold > 0f && promptAge > promptHold + promptText.Length / 90f)
        {
            int ready = ResearchProgress.AffordableCount();
            promptHold = 0f;
            promptText = ready > 0 ? $"{Loc.F("{0} NODES READY FOR AUTHORIZATION.", ready)} {Loc.T("[TAB] TO FIND THEM.")}" : Loc.T("EARN KNOWLEDGE IN THE TEST CHAMBERS TO AUTHORIZE MORE.");
            promptColor = FacilityUi.DimHex;
            promptAge = 999f;
        }

        float target = ResearchProgress.Knowledge;
        shownKnowledge = Mathf.Abs(shownKnowledge - target) < 0.5f ? target : Mathf.Lerp(shownKnowledge, target, 1f - Mathf.Exp(-8f * dt));
        knowledgeFlash = Mathf.MoveTowards(knowledgeFlash, 0f, dt * 2.5f);
        knowledgeText.color = Color.Lerp(FacilityUi.Green, FacilityUi.Red, knowledgeFlash);

        content.localScale = Vector3.one * zoom;
        content.anchoredPosition = pan;
        var cell = 32f * zoom;
        gridDots.uvRect = new Rect(-pan.x / cell, -pan.y / cell, ViewW / cell, ViewH / cell);

        foreach (var v in views)
        {
            v.Flash = Mathf.MoveTowards(v.Flash, 0f, dt * 2.2f);
            v.Reveal = Mathf.MoveTowards(v.Reveal, 1f, dt * 2.5f);
            float reveal = Mathf.Clamp01(v.Reveal);
            v.Group.alpha = reveal;
            float shake = 0f;
            if (v.Shake > 0f)
            {
                v.Shake = Mathf.MoveTowards(v.Shake, 0f, dt * 3f);
                shake = Mathf.Sin(Time.unscaledTime * 70f) * 9f * v.Shake;
            }
            float punch = 1f + v.Flash * 0.18f;
            float grow = Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, reveal));
            v.Body.localScale = Vector3.one * punch * grow;
            v.Body.anchoredPosition = new Vector2(shake, 30f);
        }

        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            var f = floaters[i];
            f.Age += dt;
            f.Text.rectTransform.anchoredPosition = f.Start + new Vector2(0f, f.Age * 70f);
            f.Text.alpha = Mathf.Clamp01(1.4f - f.Age);
            if (f.Age > 1.4f)
            {
                Destroy(f.Text.gameObject);
                floaters.RemoveAt(i);
            }
        }
    }

    /// <summary>Where what an upgrade gives begins, past NOW and NEXT in any language.</summary>
    const int EffectAt = 92;

    static void Set(TMP_Text text, string value)
    {
        if (text.text != value) text.text = value;
    }
}
