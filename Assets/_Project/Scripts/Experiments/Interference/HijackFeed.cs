using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// The subject takes over the CCTV feed. The CRT splits into views from cameras the facility never
/// fitted, at angles no one would mount one (on the floor, overhead, rolled on their side, upside
/// down), and in every one of them the subject stands looking into that lens. Views drop out and come
/// back with it nearer, or turned round to face the lens. At the end of a lost containment one of the
/// views is of the control room, with the subject standing behind the operator's seat; it turns from
/// the seat to the lens, there is a last close-up of its face, and the signal dies. A glimpse of the
/// grid flickers up when an interference gets worse.
///
/// Each view is its own camera with its own copy of the subject (StaringFigure) on a layer only that
/// camera sees, so every copy can stare into its own lens. Each camera carries a lamp, like an
/// infrared illuminator, that lights only its copy, so the face reads in a dark chamber.
/// </summary>
public class HijackFeed : MonoBehaviour
{
    /// <summary>The hijack on the feed now, or null.</summary>
    public static HijackFeed Current { get; private set; }

    const int MaxViews = 9;
    const float FeedWidth = 320f, FeedHeight = 240f;

    enum Kind { Chamber, Corner, ControlRoom }

    struct Shot
    {
        public string label;
        public Kind kind;
        /// <summary>Degrees round the subject from the side facing the real camera.</summary>
        public float yaw;
        /// <summary>Metres from its face (Corner: half the height framed round its face).</summary>
        public float dist;
        /// <summary>The lens's height, as a fraction of the subject's height.</summary>
        public float height;
        public float roll, fov;
        /// <summary>How far the lens closes in over the beat, as a factor on the field of view.</summary>
        public float push;
        /// <summary>It stands with its back to the lens until the picture drops.</summary>
        public bool away;
        /// <summary>It hangs upside down from the ceiling (106).</summary>
        public bool hang;
        /// <summary>ControlRoom: seconds it watches the seat before turning to the lens.</summary>
        public float turnAt;
        /// <summary>Its picture drops out now and then, and it is nearer when it comes back.</summary>
        public bool drops;
    }

    class Beat
    {
        public float start, end;
        public Rect[] layout;
        public Shot[] shots;
        public System.Action enter;
    }

    class View
    {
        public RectTransform rect;
        public RawImage image;
        public TMP_Text label, signal;
        public Camera cam;
        public CctvFeedCamera cctv;
        public Light lamp;
        public StaringFigure figure;
        public RenderTexture rt;
        public Shot shot;
        public bool on, turned, dropped;
        public float t, dist, look, nextDrop, dropUntil, garbleUntil;
    }

    // Layouts, as rects across the feed from its top-left corner.
    static readonly Rect[] One = { new Rect(0f, 0f, 1f, 1f) };
    static readonly Rect[] Four =
    {
        new Rect(0f, 0f, 0.5f, 0.5f), new Rect(0.5f, 0f, 0.5f, 0.5f),
        new Rect(0f, 0.5f, 0.5f, 0.5f), new Rect(0.5f, 0.5f, 0.5f, 0.5f),
    };
    static readonly Rect[] BigAndFive =
    {
        new Rect(0f, 0f, 2f / 3f, 2f / 3f),
        new Rect(2f / 3f, 0f, 1f / 3f, 1f / 3f), new Rect(2f / 3f, 1f / 3f, 1f / 3f, 1f / 3f),
        new Rect(0f, 2f / 3f, 1f / 3f, 1f / 3f), new Rect(1f / 3f, 2f / 3f, 1f / 3f, 1f / 3f), new Rect(2f / 3f, 2f / 3f, 1f / 3f, 1f / 3f),
    };
    static readonly Rect[] Nine = MakeNine();

    static Rect[] MakeNine()
    {
        var r = new Rect[9];
        for (int i = 0; i < 9; i++) r[i] = new Rect(i % 3 / 3f, i / 3 / 3f, 1f / 3f, 1f / 3f);
        return r;
    }

    ExperimentController experiment;
    Transform subject;
    SubjectMotion motion;
    CctvFeedCamera feedCctv;
    Camera feedCam;
    RawImage feedImage;
    RectTransform grid;
    TMP_FontAsset font;
    Camera operatorCam;
    OperatorHands hands;
    readonly List<Behaviour> overlay = new List<Behaviour>();
    readonly List<View> views = new List<View>();
    readonly List<(GameObject go, int layer)> moved = new List<(GameObject, int)>();
    int hiddenLayer = -1, viewMask, feedMask, operatorMask;
    int[] viewLayers;
    AudioSource sound;
    bool prepared, failed;

    readonly List<Beat> beats = new List<Beat>();
    bool showing;
    float t, duration;
    int beat = -1;
    Vector3 spot, front;
    float ground, ceiling;
    Vector3 seatEye, roomSpot, roomLens;

    /// <summary>Whether this is the end of a lost containment (rather than a glimpse).</summary>
    public bool Takeover { get; private set; }
    /// <summary>The picture is cut (black) now: between views, and once the signal is lost.</summary>
    public bool Cut => showing && beat < 0;
    /// <summary>How badly the picture breaks up, 0 to 1.</summary>
    public float Noise => !Takeover || beats.Count == 0 ? 0.3f
        : t > beats[beats.Count - 1].end - 0.3f ? 1f
        : Mathf.Lerp(0.1f, 0.3f, duration > 0f ? t / duration : 1f);

    void OnDestroy()
    {
        if (Current == this) Current = null;
        foreach (var v in views) if (v.rt != null) v.rt.Release();
    }

    // ---------------------------------------------------------------- starting

    /// <summary>The end of a lost containment: the views close in on it, then the control room, then its face.</summary>
    public void BeginTakeover(float seconds)
    {
        if (!Prepare()) return;
        Stop();
        Takeover = true;
        duration = seconds;
        if (motion != null) motion.enabled = false;
        var op = operatorCam != null ? operatorCam.GetComponent<OperatorInteraction>() : null;
        if (op != null) op.Lock(true);
        // The feed's own camera has nothing left to show.
        feedCctv.enabled = false;
        feedCam.enabled = false;
        Stand(motion != null ? motion.AreaCentre : subject.position);

        float k = seconds / 11f;
        var s = motion != null ? motion.MotionStyle : SubjectMotion.Style.Walker;
        bool phaser = s == SubjectMotion.Style.Phaser;
        Add(0.5f * k, 2.9f * k, Four,
            Corner("CAM 01", 1.1f, 0.75f),
            At("CAM 07", 30f, 0.9f, 0.02f, 12f, 75f, drops: true),
            Away("CAM 13", 165f, 1.4f, 0.85f, -8f, 48f),
            At("CAM 04", -75f, 1.2f, 0.7f, 40f, 45f, drops: true));
        Add(3.0f * k, 5.4f * k, BigAndFive,
            At("CAM 02", 8f, 1.25f, 0.8f, -6f, 42f, 0.6f),
            phaser ? Hang("CAM 09", 20f, 0.9f, 0.05f, 0f, 72f) : At("CAM 09", 0f, 0.3f, 1.7f, 90f, 70f, drops: true),
            At("CAM 11", -35f, 1.0f, 1.05f, 180f, 45f, drops: true),
            At("CAM ??", 20f, 0.5f, 0.92f, -20f, 30f, 0.75f),
            At("CAM 05", -130f, 1.9f, 0.1f, 4f, 95f, drops: true),
            At("CAM 16", 120f, 0.9f, 0.95f, -65f, 40f, drops: true));
        Add(5.5f * k, 7.3f * k, Nine,
            At("CAM 03", 0f, 0.7f, 0.9f, 0f, 38f, drops: true),
            At("CAM 08", 60f, 0.6f, 0.2f, 25f, 60f, drops: true),
            At("CAM 12", -60f, 0.6f, 1.3f, -30f, 50f, drops: true),
            At("CAM 06", 150f, 0.7f, 0.9f, 180f, 45f, drops: true),
            At("CAM 10", 90f, 0.5f, 0.95f, -15f, 32f, drops: true),
            At("CAM 14", -150f, 0.55f, 0.6f, 90f, 45f, drops: true),
            At("CAM 15", -100f, 0.8f, 0.05f, 0f, 80f, drops: true),
            At("CAM ??", 30f, 0.45f, 0.95f, 160f, 30f, drops: true),
            Room("CAM 00", 99f));
        Add(7.4f * k, 9.4f * k, One, Room("CAM 00   CONTROL ROOM", 0.9f)).enter = () => Speak();
        Add(9.5f * k, 10.6f * k, One, At("CAM 01", 0f, 0.95f, 0.8f, -14f, 40f, 0.55f)).enter = () => Play(AnomalyAudio.Stinger(), 0.9f);
        Begin();
    }

    /// <summary>A moment of the grid on the feed, as an interference reaches a worse stage.</summary>
    public void Glimpse(int stage)
    {
        if (Takeover || !Prepare()) return;
        Stop();
        Takeover = false;
        Stand(subject.position);
        if (stage >= 3)
        {
            duration = 0.75f;
            Add(0.05f, 0.7f, Nine,
                At("CAM 03", 0f, 0.7f, 0.9f, 0f, 38f), At("CAM 08", 60f, 0.6f, 0.2f, 25f, 60f),
                At("CAM 12", -60f, 0.6f, 1.3f, -30f, 50f), At("CAM 06", 150f, 0.7f, 0.9f, 180f, 45f),
                At("CAM ??", 20f, 0.5f, 0.92f, -20f, 30f), At("CAM 14", -150f, 0.55f, 0.6f, 90f, 45f),
                At("CAM 15", -100f, 0.8f, 0.05f, 0f, 80f), At("CAM 10", 90f, 0.5f, 0.95f, -15f, 32f),
                Room("CAM 00", 99f));
        }
        else
        {
            duration = 0.55f;
            Add(0.05f, 0.5f, Four,
                At("CAM 07", 30f, 0.8f, 0.05f, 12f, 75f), At("CAM ??", 15f, 0.5f, 0.92f, -20f, 30f),
                At("CAM 11", -35f, 1.0f, 1.05f, 180f, 45f), At("CAM 04", -75f, 1.0f, 0.7f, 40f, 45f));
        }
        Begin();
    }

    static Shot At(string label, float yaw, float dist, float height, float roll, float fov, float push = 1f, bool drops = false) =>
        new Shot { label = label, kind = Kind.Chamber, yaw = yaw, dist = dist, height = height, roll = roll, fov = fov, push = push, drops = drops };

    static Shot Away(string label, float yaw, float dist, float height, float roll, float fov) =>
        new Shot { label = label, kind = Kind.Chamber, yaw = yaw, dist = dist, height = height, roll = roll, fov = fov, push = 1f, away = true, drops = true };

    static Shot Hang(string label, float yaw, float dist, float height, float roll, float fov) =>
        new Shot { label = label, kind = Kind.Chamber, yaw = yaw, dist = dist, height = height, roll = roll, fov = fov, push = 0.8f, hang = true };

    static Shot Corner(string label, float frame, float push) =>
        new Shot { label = label, kind = Kind.Corner, dist = frame, push = push, drops = true };

    static Shot Room(string label, float turnAt) =>
        new Shot { label = label, kind = Kind.ControlRoom, turnAt = turnAt, push = 0.7f };

    Beat Add(float start, float end, Rect[] layout, params Shot[] shots)
    {
        var b = new Beat { start = start, end = end, layout = layout, shots = shots };
        beats.Add(b);
        return b;
    }

    /// <summary>Where the copies stand, and the side of them facing the real camera.</summary>
    void Stand(Vector3 point)
    {
        ground = motion != null ? motion.GroundY : point.y;
        spot = new Vector3(point.x, ground, point.z);
        front = feedCam.transform.position - spot;
        front.y = 0f;
        front = front.sqrMagnitude > 1e-4f ? front.normalized : Vector3.forward;
        ceiling = Cast(spot + Vector3.up * 0.3f, Vector3.up, 6f, out var hit) ? hit.point.y : ground + 3.2f;
        ceiling = Mathf.Min(ceiling, ground + 4f);
    }

    void Begin()
    {
        showing = true;
        Current = this;
        t = 0f;
        beat = -1;
        grid.gameObject.SetActive(true);
        foreach (var b in overlay) if (b != null) b.enabled = false;
        // The real subject and the operator's arms leave the views; the copies stay out of every
        // other camera.
        Move(subject.gameObject);
        if (hands != null) foreach (var r in hands.GetComponentsInChildren<Renderer>(true)) Move(r.gameObject, false);
        feedCam.cullingMask = feedMask & ~viewMask & ~(1 << hiddenLayer);
        if (operatorCam != null) operatorCam.cullingMask = (operatorMask | (1 << hiddenLayer)) & ~viewMask;
        Play(AnomalyAudio.Static(), Takeover ? 0.5f : 0.3f);
    }

    void Move(GameObject go, bool children = true)
    {
        if (children)
        {
            foreach (var tr in go.GetComponentsInChildren<Transform>(true)) Move(tr.gameObject, false);
            return;
        }
        moved.Add((go, go.layer));
        go.layer = hiddenLayer;
    }

    /// <summary>Puts the feed back as it was (after a glimpse).</summary>
    void Stop()
    {
        if (!prepared) return;
        foreach (var v in views) Show(v, false);
        foreach (var (go, layer) in moved) if (go != null) go.layer = layer;
        moved.Clear();
        feedCam.cullingMask = feedMask;
        if (operatorCam != null) operatorCam.cullingMask = operatorMask;
        foreach (var b in overlay) if (b != null) b.enabled = true;
        grid.gameObject.SetActive(false);
        beats.Clear();
        beat = -1;
        showing = false;
        if (Current == this) Current = null;
    }

    // ---------------------------------------------------------------- set-up

    bool Prepare()
    {
        if (prepared) return true;
        if (failed) return false;
        failed = true;
        experiment = GetComponent<ExperimentController>();
        if (experiment == null) return false;
        subject = experiment.Subject;
        feedCctv = experiment.FeedCamera;
        feedCam = feedCctv != null ? feedCctv.GetComponent<Camera>() : null;
        var screen = experiment.Screen;
        var feedTr = screen != null ? screen.transform.Find("FeedFrame/Feed") : null;
        feedImage = feedTr != null ? feedTr.GetComponent<RawImage>() : null;
        if (subject == null || feedCam == null || feedImage == null) return false;
        motion = subject.GetComponent<SubjectMotion>();
        var anyText = screen.GetComponentInChildren<TMP_Text>(true);
        font = anyText != null ? anyText.font : null;
        foreach (var name in new[] { "Header", "Clock", "Footer", "Rec", "FeedFrame/TopBand", "FeedFrame/BottomBand" })
        {
            var tr = screen.transform.Find(name);
            var g = tr != null ? tr.GetComponent<Graphic>() : null;
            if (g != null) overlay.Add(g);
        }
        var op = FindFirstObjectByType<OperatorInteraction>();
        operatorCam = op != null ? op.GetComponent<Camera>() : Camera.main;
        hands = FindFirstObjectByType<OperatorHands>();

        // Layers no one has named: one to hide the real subject in, one for each view's copy.
        var free = new List<int>();
        for (int i = 31; i >= 8 && free.Count < MaxViews + 1; i--)
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) free.Add(i);
        if (free.Count < MaxViews + 1) return false;
        hiddenLayer = free[0];
        viewLayers = free.GetRange(1, MaxViews).ToArray();
        viewMask = 0;
        foreach (int l in viewLayers) viewMask |= 1 << l;
        feedMask = feedCam.cullingMask;
        operatorMask = operatorCam != null ? operatorCam.cullingMask : ~0;

        BuildGrid();
        var cams = new GameObject("HijackViews").transform;
        cams.SetParent(transform, false);
        var feedData = feedCam.GetUniversalAdditionalCameraData();
        for (int i = 0; i < MaxViews; i++) views.Add(BuildView(i, cams, feedData));
        MeasureRoom();

        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        prepared = true;
        failed = false;
        return true;
    }

    void BuildGrid()
    {
        var go = new GameObject("Hijack", typeof(RectTransform));
        go.layer = feedImage.gameObject.layer;
        grid = (RectTransform)go.transform;
        grid.SetParent(feedImage.transform.parent, false);
        var src = feedImage.rectTransform;
        grid.anchorMin = src.anchorMin;
        grid.anchorMax = src.anchorMax;
        grid.pivot = src.pivot;
        grid.anchoredPosition = src.anchoredPosition;
        grid.sizeDelta = src.sizeDelta;
        grid.SetAsLastSibling();
        var backing = go.AddComponent<Image>();
        backing.color = Color.black;
        backing.raycastTarget = false;
        go.SetActive(false);
    }

    View BuildView(int i, Transform cams, UniversalAdditionalCameraData feedData)
    {
        var v = new View();
        var go = new GameObject($"View{i}", typeof(RectTransform));
        go.layer = grid.gameObject.layer;
        v.rect = (RectTransform)go.transform;
        v.rect.SetParent(grid, false);
        v.image = go.AddComponent<RawImage>();
        v.image.material = feedImage.material;
        v.image.color = feedImage.color;
        v.image.raycastTarget = false;
        v.label = Label(v.rect, "Label", TextAlignmentOptions.TopLeft, new Color(0.86f, 0.9f, 0.86f), new Vector2(0f, 1f), new Vector2(6f, -4f));
        v.signal = Label(v.rect, "NoSignal", TextAlignmentOptions.Center, new Color(0.75f, 0.8f, 0.75f), new Vector2(0.5f, 0.5f), Vector2.zero);
        v.signal.text = "NO SIGNAL";
        go.SetActive(false);

        var camGo = new GameObject($"HijackCam{i}");
        camGo.transform.SetParent(cams, false);
        v.cam = camGo.AddComponent<Camera>();
        v.cam.CopyFrom(feedCam);
        v.cam.targetTexture = null;
        v.cam.cullingMask = (feedCam.cullingMask & ~viewMask & ~(1 << hiddenLayer)) | (1 << viewLayers[i]);
        v.cam.enabled = false;
        var data = v.cam.GetUniversalAdditionalCameraData();
        data.requiresDepthOption = CameraOverrideOption.On;
        data.requiresColorOption = CameraOverrideOption.On;
        data.renderPostProcessing = feedData.renderPostProcessing;
        data.antialiasing = feedData.antialiasing;
        v.cctv = camGo.AddComponent<CctvFeedCamera>();
        v.cctv.DropChance = 0.03f;
        v.cctv.enabled = false;

        // A lamp at the lens, like an infrared illuminator, that lights only this view's copy.
        uint only = 1u << (8 + i);
        var lampGo = new GameObject("Illuminator");
        lampGo.transform.SetParent(camGo.transform, false);
        lampGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        v.lamp = lampGo.AddComponent<Light>();
        v.lamp.type = LightType.Point;
        v.lamp.range = 6f;
        v.lamp.intensity = 1.6f;
        v.lamp.color = new Color(0.82f, 0.88f, 1f);
        v.lamp.shadows = LightShadows.None;
        v.lamp.renderingLayerMask = (int)only;
        v.lamp.GetUniversalAdditionalLightData().renderingLayers = only;
        v.lamp.enabled = false;

        v.figure = StaringFigure.Copy(subject, transform, viewLayers[i], only);
        return v;
    }

    /// <summary>A line of text pinned to a corner (or the middle) of a view, whatever the view's size.</summary>
    TMP_Text Label(RectTransform parent, string name, TextAlignmentOptions align, Color color, Vector2 anchor, Vector2 offset)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = offset;
        rt.sizeDelta = new Vector2(320f, 40f);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.alignment = align;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }

    /// <summary>The control room: the operator's eye, a spot behind the seat, a lens on top of the monitor.</summary>
    void MeasureRoom()
    {
        if (operatorCam == null) return;
        seatEye = operatorCam.transform.position;
        var forward = operatorCam.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
        var right = Vector3.Cross(Vector3.up, forward);
        float floor = Cast(seatEye, Vector3.down, 3f, out var hit) ? hit.point.y : seatEye.y - 1.4f;
        float top = Cast(seatEye, Vector3.up, 3f, out hit) ? hit.point.y : floor + 2.6f;
        float behind = Cast(seatEye, -forward, 3f, out hit) ? hit.distance : 1.3f;
        roomSpot = seatEye - forward * Mathf.Clamp(behind - 0.35f, 0.4f, 0.65f) + right * 0.1f;
        roomSpot.y = floor;
        // On top of the monitor, looking back over the desk at the seat (and whatever stands behind it).
        float ahead = Cast(seatEye, forward, 3f, out hit) ? hit.distance : 1.3f;
        roomLens = seatEye + forward * Mathf.Max(0.6f, ahead - 0.12f);
        roomLens.y = Mathf.Min(top - 0.15f, seatEye.y + 0.75f);
    }

    bool Cast(Vector3 from, Vector3 dir, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool any = false;
        foreach (var h in Physics.RaycastAll(from, dir, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (subject != null && h.collider.transform.IsChildOf(subject)) continue;
            if (!any || h.distance < nearest.distance) { nearest = h; any = true; }
        }
        return any;
    }

    // ---------------------------------------------------------------- running

    void Update()
    {
        if (!showing) return;
        float dt = Time.deltaTime;
        t += dt;
        int now = -1;
        for (int i = 0; i < beats.Count; i++)
            if (t >= beats[i].start && t < beats[i].end) { now = i; break; }
        if (now != beat)
        {
            beat = now;
            if (beat >= 0) Enter(beats[beat]);
            else
            {
                foreach (var v in views) Show(v, false);
                if (t < duration) { Play(AnomalyAudio.Static(), 0.4f); Play(AnomalyAudio.Clunk(), 0.35f); }
            }
        }
        if (!Takeover && t >= duration) { Stop(); return; }
        if (beat < 0) return;
        foreach (var v in views) if (v.on) Tick(v, dt);
    }

    void Enter(Beat b)
    {
        for (int i = 0; i < views.Count; i++)
        {
            var v = views[i];
            bool on = i < b.layout.Length && i < b.shots.Length;
            if (on) v.shot = b.shots[i];
            Show(v, on);
            if (!on) continue;
            var r = b.layout[i];
            v.rect.anchorMin = new Vector2(r.x, 1f - r.y - r.height);
            v.rect.anchorMax = new Vector2(r.x + r.width, 1f - r.y);
            v.rect.offsetMin = new Vector2(1f, 1f);
            v.rect.offsetMax = new Vector2(-1f, -1f);
            int w = Mathf.Max(32, Mathf.RoundToInt(r.width * FeedWidth));
            int h = Mathf.Max(24, Mathf.RoundToInt(r.height * FeedHeight));
            if (v.rt == null || v.rt.width != w || v.rt.height != h)
            {
                if (v.rt != null) { v.cam.targetTexture = null; v.rt.Release(); Destroy(v.rt); }
                v.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = $"Hijack{i}", filterMode = FilterMode.Point };
                v.rt.Create();
            }
            v.cam.targetTexture = v.rt;
            v.cam.ResetAspect();
            v.cam.enabled = true;
            v.cctv.RenderNow();
            v.image.texture = v.rt;
            float height = r.height * grid.rect.height;
            v.label.fontSize = Mathf.Clamp(height * 0.075f, 9f, 17f);
            v.signal.fontSize = Mathf.Clamp(height * 0.11f, 10f, 24f);
            v.shot = b.shots[i];
            v.t = 0f;
            v.dist = v.shot.dist;
            v.turned = !v.shot.away;
            v.look = 0f;
            v.dropped = false;
            v.nextDrop = Random.Range(0.6f, 1.4f);
        }
        b.enter?.Invoke();
    }

    void Show(View v, bool on)
    {
        v.on = on;
        // The control room is dark by now: its lamp is brighter.
        v.lamp.intensity = on && v.shot.kind == Kind.ControlRoom ? 2.8f : 1.6f;
        v.rect.gameObject.SetActive(on);
        v.figure.Visible = on;
        v.cctv.enabled = on;
        v.lamp.enabled = on;
        if (!on) v.cam.enabled = false;
    }

    void Tick(View v, float dt)
    {
        v.t += dt;
        if (Takeover && v.shot.drops && !v.dropped && v.t >= v.nextDrop)
        {
            v.dropped = true;
            v.dropUntil = v.t + Random.Range(0.08f, 0.22f);
            Play(AnomalyAudio.Static(), 0.06f);
        }
        if (v.dropped && v.t >= v.dropUntil)
        {
            // Back from the dropout, it is nearer, and if it had its back turned it is facing the lens.
            v.dropped = false;
            v.nextDrop = v.t + Random.Range(0.7f, 1.5f);
            v.dist = Mathf.Max(v.shot.kind == Kind.Corner ? 0.3f : 0.45f, v.dist * 0.75f);
            if (!v.turned) { v.turned = true; v.look = 1f; }
        }
        v.image.texture = v.dropped ? null : v.rt;
        v.image.color = v.dropped ? Color.black : feedImage.color;
        v.signal.enabled = v.dropped;
        if (Random.value < dt * 0.6f) v.garbleUntil = v.t + 0.12f;
        bool blink = Time.time * 1.6f % 1f < 0.55f;
        string name = v.t < v.garbleUntil ? Garble(v.shot.label) : v.shot.label;
        v.label.text = $"{name}  <color=#FF4A3A>{(blink ? "\u2022 REC" : "")}</color>";
    }

    static string Garble(string s)
    {
        const string junk = "#?%0X/7|=-";
        var c = s.ToCharArray();
        for (int i = 0; i < c.Length; i++) if (c[i] != ' ' && Random.value < 0.5f) c[i] = junk[Random.Range(0, junk.Length)];
        return new string(c);
    }

    void LateUpdate()
    {
        if (!showing || beat < 0) return;
        float length = beats[beat].end - beats[beat].start;
        foreach (var v in views) if (v.on) Frame(v, length);
    }

    /// <summary>Stands the view's copy, turns it to the lens, and points the lens at its face.</summary>
    void Frame(View v, float length)
    {
        var s = v.shot;
        var f = v.figure;
        float push = Mathf.Lerp(1f, s.push, Mathf.Clamp01(v.t / length));
        v.look = Mathf.MoveTowards(v.look, 1f, Time.deltaTime / 0.6f);
        float look = Mathf.SmoothStep(0f, 1f, v.look);

        if (s.kind == Kind.ControlRoom)
        {
            f.Place(roomSpot);
            // It watches the back of the operator's head, then turns to the lens.
            float turn = Mathf.SmoothStep(0f, 1f, (v.t - s.turnAt) / 0.9f);
            var target = Vector3.Lerp(seatEye + Vector3.down * 0.15f, roomLens, turn);
            f.Stare(target, 1f, turn);
            // Framed on its face over the empty seat, the desk's edge below.
            var focus = Vector3.Lerp(f.HeadPoint(), seatEye, 0.25f);
            float d = Vector3.Distance(roomLens, focus);
            Point(v, roomLens, focus, -4f, 2f * Mathf.Atan(0.85f / d) * Mathf.Rad2Deg * push);
            return;
        }

        f.Place(s.hang ? new Vector3(spot.x, ceiling, spot.z) : spot, s.hang);
        Vector3 lens;
        if (s.kind == Kind.Corner) lens = feedCam.transform.position;
        else
        {
            var dir = Quaternion.Euler(0f, s.yaw, 0f) * front;
            f.Face(spot + dir * 5f, 0f, !v.turned);
            var anchor = v.turned ? f.HeadPoint() : spot;
            float dist = v.turned ? v.dist : Mathf.Max(v.dist, f.ReachBack + 0.5f);
            float y = Mathf.Clamp(ground + s.height * f.Height, ground + 0.05f, ceiling - 0.12f);
            var from = new Vector3(anchor.x, y, anchor.z);
            lens = from + dir * dist;
            if (Cast(from, dir, dist + 0.15f, out var hit)) lens = from + dir * Mathf.Max(0.25f, hit.distance - 0.15f);
        }

        if (v.turned) f.Stare(lens, look, v.t > 1.1f ? 1f : 0f);
        else f.Face(lens, 0f, true);
        var aim = v.turned ? f.HeadPoint() : spot + Vector3.up * (f.Height * 0.7f);
        float fov = s.kind == Kind.Corner
            ? 2f * Mathf.Atan(v.dist / Mathf.Max(0.3f, Vector3.Distance(lens, aim))) * Mathf.Rad2Deg
            : s.fov;
        Point(v, lens, aim, s.roll, fov * push);
    }

    void Point(View v, Vector3 lens, Vector3 aim, float roll, float fov)
    {
        var forward = aim - lens;
        if (forward.sqrMagnitude < 1e-6f) forward = front;
        var up = Mathf.Abs(forward.normalized.y) > 0.97f ? -front : Vector3.up;
        v.cam.transform.SetPositionAndRotation(lens, Quaternion.LookRotation(forward, up) * Quaternion.Euler(0f, 0f, roll));
        v.cam.fieldOfView = Mathf.Clamp(fov, 8f, 110f);
    }

    // ---------------------------------------------------------------- sound

    void Play(AudioClip clip, float volume)
    {
        if (sound != null && clip != null) sound.PlayOneShot(clip, volume);
    }

    /// <summary>The control room view: 939 in a stolen voice, 049 in its own; 106 breathes; 650 is silent.</summary>
    void Speak()
    {
        var s = motion != null ? motion.MotionStyle : SubjectMotion.Style.Walker;
        switch (s)
        {
            case SubjectMotion.Style.Prowler: Play(AnomalyAudio.Voice(7, AnomalyAudio.VoiceStyle.Mimic), 0.7f); break;
            case SubjectMotion.Style.Walker: Play(AnomalyAudio.Voice(3, AnomalyAudio.VoiceStyle.Doctor), 0.7f); break;
            case SubjectMotion.Style.Phaser: Play(AnomalyAudio.Voice(5, AnomalyAudio.VoiceStyle.Whisper), 0.8f); break;
        }
    }
}
