using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// The subject takes over the cameras. The hijacked picture covers the whole screen (the monitor, the
/// desk and the readouts are gone) at the screen's own resolution: the subject alone in the dark, an
/// outline against nothing or a face lit hard from one side, staring into the lens from angles no one
/// would mount a camera at. There are one or two cameras at a time, never the same run of shots twice
/// in a row: a shape in the distance that turns out to be looking, a lamp that fails and finds it
/// nearer each time, two lenses at once, cuts too short to be sure of, the control room with it
/// behind the operator's seat (CAM 00). Between them the screen is black and silent. A lost
/// containment always ends on its face. A glimpse of one shot flashes up when an interference gets
/// worse.
///
/// Each view is its own camera with its own copy of the subject (StaringFigure), standing on a stage of
/// its own far below the facility, where there is nothing but the view's two lamps. Those light only
/// the hijack's rendering layer, so in the control room shot it stays as dark as anywhere else.
/// </summary>
public class HijackFeed : MonoBehaviour
{
    /// <summary>The hijack on the screen now, or null.</summary>
    public static HijackFeed Current { get; private set; }

    const int Views = 2;
    /// <summary>Under the report and the pause menu, over everything else.</summary>
    const int SortingOrder = 90;
    /// <summary>The rendering layer (one the project defines: "Light Layer 7") the lamps light.</summary>
    const uint LampLayer = 1u << 7;
    const float FramesPerSecond = 24f;
    /// <summary>Seconds the control room is still seen, convulsing, before the screen goes black.</summary>
    const float Lead = 0.75f;
    static readonly Vector3 Stage = new Vector3(0f, -900f, 0f);

    /// <summary>How a shot is lit.</summary>
    enum Look
    {
        /// <summary>From behind on both sides: an outline, its face black.</summary>
        Outline,
        /// <summary>From one side, the other half lost.</summary>
        Side,
        /// <summary>From below, like a torch under a chin.</summary>
        Under,
        /// <summary>From straight above: the sockets and the mouth are holes.</summary>
        Top,
        /// <summary>A weak lamp at the lens.</summary>
        Lens,
    }

    /// <summary>What happens in a shot.</summary>
    enum Act
    {
        /// <summary>The lens creeps in.</summary>
        Creep,
        /// <summary>The lamp fails twice, and each time it comes back on the subject is nearer.</summary>
        Blackout,
        /// <summary>An outline that is suddenly lit, much nearer, looking into the lens.</summary>
        Reveal,
        /// <summary>It has its back to the lens, then it hasn't.</summary>
        Turn,
        /// <summary>It comes at the lens.</summary>
        Lunge,
    }

    struct Shot
    {
        /// <summary>The camera's name in the corner, or null for none.</summary>
        public string label;
        /// <summary>The control room's camera, on top of the operator's monitor.</summary>
        public bool room;
        /// <summary>Metres from the lens to its face (for a face the size of a man's).</summary>
        public float dist;
        /// <summary>Degrees the lens looks from above its face (negative: from below).</summary>
        public float rise;
        /// <summary>Degrees its body is turned away from the lens. Its head stays on the lens.</summary>
        public float body;
        public float roll, fov;
        /// <summary>Where its face sits in the picture, from the middle (0) to the edges (1).</summary>
        public Vector2 off;
        public Look look;
        public Act act;
        /// <summary>It hangs upside down (106).</summary>
        public bool hang;
        /// <summary>Which side the lamp is on: 1 or -1.</summary>
        public float side;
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
        public Material picture;
        public TMP_Text label;
        public Camera cam;
        public Light key, rim;
        public StaringFigure figure;
        public RenderTexture rt;
        public Shot shot;
        public Vector3 stage;
        public bool on;
        public int step;
        public float t, broken, nextFrame, level, wall, seed;
    }

    // Layouts, as rects across the screen from its top-left corner.
    static readonly Rect[] One = { new Rect(0f, 0f, 1f, 1f) };
    static readonly Rect[] Halves = { new Rect(0f, 0f, 0.5f, 1f), new Rect(0.5f, 0f, 0.5f, 1f) };
    static readonly Rect[] Stacked = { new Rect(0f, 0f, 1f, 0.5f), new Rect(0f, 0.5f, 1f, 0.5f) };
    static readonly Rect[] Narrow = { new Rect(0f, 0f, 0.66f, 1f), new Rect(0.66f, 0f, 0.34f, 1f) };
    static readonly Rect[] NarrowLeft = { new Rect(0.34f, 0f, 0.66f, 1f), new Rect(0f, 0f, 0.34f, 1f) };
    static readonly Rect[][] Pairs = { Halves, Stacked, Narrow, NarrowLeft };

    ExperimentController experiment;
    Transform subject;
    SubjectMotion motion;
    Camera feedCam, operatorCam;
    OperatorHands hands;
    RectTransform canvas;
    Image backing;
    readonly List<View> views = new List<View>();
    readonly List<Renderer> handRenderers = new List<Renderer>();
    Light wallLamp;
    AudioSource sound;
    bool prepared, failed;
    int layer, feedMask, operatorMask;
    bool masked;

    readonly List<Beat> beats = new List<Beat>();
    float cursor;
    bool showing;
    float t, duration;
    int beat = -1;
    static int lastScript = -1;
    readonly List<int> bag = new List<int>();
    Vector3 seatEye, roomSpot, roomLens;

    /// <summary>Whether this is the end of a lost containment (rather than a glimpse).</summary>
    public bool Takeover { get; private set; }
    /// <summary>The hijack covers the screen now: nothing of the control room is seen.</summary>
    public bool Covering => showing && canvas != null && canvas.gameObject.activeSelf;
    /// <summary>The screen is black now: between shots, and once the signal is lost.</summary>
    public bool Cut => Covering && beat < 0;

    void OnDestroy()
    {
        if (Current == this) Current = null;
        foreach (var v in views)
        {
            if (v.rt != null) v.rt.Release();
            if (v.picture != null) Destroy(v.picture);
        }
        if (Takeover) Cursor.visible = true;
    }

    // ---------------------------------------------------------------- starting

    /// <summary>Makes the copies, the cameras and the sounds ahead of time, so the first shot lands without a hitch.</summary>
    public void Warm()
    {
        if (!Prepare()) return;
        AnomalyAudio.Shriek(experiment.Profile.Id);
        AnomalyAudio.Dread();
    }

    /// <summary>The end of a lost containment: the room convulses, the screen goes black, and then it is there.</summary>
    public void BeginTakeover(float seconds)
    {
        if (!Prepare()) return;
        Stop();
        Takeover = true;
        duration = seconds;
        var op = operatorCam != null ? operatorCam.GetComponent<OperatorInteraction>() : null;
        if (op != null) op.Lock(true);

        // Four runs of shots, never the same one twice in a row, each filled from the pools below.
        int script = Random.Range(0, 4);
        if (script == lastScript) script = (script + Random.Range(1, 4)) % 4;
        lastScript = script;
        switch (script)
        {
            case 0:
                Dark(0.9f); Alone(2.3f, Far());
                Dark(0.12f); Two(1.8f);
                Dark(0.35f); Cuts(3);
                Dark(0.5f); Seat(2.7f);
                Dark(0.9f); Face();
                break;
            case 1:
                Dark(1.1f); Seat(2.9f);
                Dark(0.4f); Alone(2.4f, Near(Act.Blackout));
                Dark(0.2f); Two(1.7f);
                Dark(1f); Face();
                break;
            case 2:
                Dark(0.8f); Two(2.1f);
                Dark(0.25f); Alone(2.2f, Behind());
                Dark(0.4f); Seat(2.6f);
                Dark(0.2f); Cuts(2);
                Dark(0.9f); Face();
                break;
            default:
                Dark(0.9f); Alone(2.6f, Near(Act.Blackout));
                Dark(0.3f); Cuts(3);
                Dark(0.5f); Alone(2.2f, Far());
                Dark(0.15f); Two(1.6f);
                Dark(1.1f); Face();
                break;
        }
        // Stretched or squeezed to the time there is; the last moment is black.
        float k = Mathf.Max(0.1f, seconds - Lead - 0.45f) / cursor;
        foreach (var b in beats) { b.start = Lead + b.start * k; b.end = Lead + b.end * k; }
        Begin();
    }

    /// <summary>One shot, over the whole screen for a moment, as an interference reaches a worse stage.</summary>
    public void Glimpse(int stage)
    {
        if (Takeover || !Prepare()) return;
        Stop();
        Takeover = false;
        if (stage < 3) Alone(0.42f, Close());
        else if (Random.value < 0.35f) Seat(0.6f, true);
        else if (Random.value < 0.5f) Two(0.6f);
        else { Alone(0.24f, Far(Act.Creep)); Dark(0.12f); Alone(0.34f, Extreme()); }
        duration = cursor;
        Begin();
        Play(AnomalyAudio.Static(), 0.35f);
    }

    // ---------------------------------------------------------------- the shots

    static float R(float a, float b) => Random.Range(a, b);
    static float Sign() => Random.value < 0.5f ? -1f : 1f;
    static string Cam() => "CAM " + (Random.value < 0.2f ? "??" : Random.Range(1, 17).ToString("00"));

    SubjectMotion.Style Style => motion != null ? motion.MotionStyle : SubjectMotion.Style.Walker;

    /// <summary>A shape a long way off in the dark.</summary>
    Shot Far(Act? act = null) => new Shot
    {
        label = Cam(), dist = R(1.9f, 2.6f), rise = R(-14f, 6f), body = R(15f, 55f) * Sign(), roll = R(-7f, 7f), fov = R(34f, 40f),
        off = new Vector2(R(-0.35f, 0.35f), R(0.1f, 0.35f)), look = Look.Outline, act = act ?? (Random.value < 0.65f ? Act.Reveal : Act.Creep), side = Sign(),
        hang = Style == SubjectMotion.Style.Phaser && Random.value < 0.35f,
    };

    /// <summary>Its head and shoulders, half of it lost in the dark.</summary>
    Shot Near(Act act = Act.Creep) => new Shot
    {
        label = Cam(), dist = act == Act.Blackout ? R(1.7f, 2.1f) : R(0.85f, 1.2f), rise = R(-28f, 22f), body = R(5f, 35f) * Sign(), roll = R(4f, 24f) * Sign(), fov = R(34f, 44f),
        off = new Vector2(R(-0.2f, 0.2f), R(-0.05f, 0.2f)), look = Deal(Look.Side, Look.Under, Look.Top), act = act, side = Sign(),
    };

    /// <summary>Its face, filling the picture.</summary>
    Shot Close() => new Shot
    {
        dist = R(0.6f, 0.75f), rise = R(-18f, 14f), body = R(0f, 18f) * Sign(), roll = R(3f, 20f) * Sign(), fov = R(36f, 44f),
        off = new Vector2(R(-0.2f, 0.2f), R(-0.1f, 0.1f)), look = Deal(Look.Side, Look.Under, Look.Top), act = Act.Creep, side = Sign(),
    };

    /// <summary>Too close: part of its face, sideways or upside down.</summary>
    Shot Extreme() => new Shot
    {
        dist = R(0.42f, 0.5f), rise = R(-25f, 20f), body = R(0f, 15f) * Sign(), roll = Random.value < 0.35f ? 180f + R(-12f, 12f) : R(20f, 75f) * Sign(), fov = R(42f, 52f),
        off = new Vector2(R(0.1f, 0.4f) * Sign(), R(-0.2f, 0.2f)), look = Deal(Look.Side, Look.Under, Look.Top), act = Act.Creep, side = Sign(),
    };

    /// <summary>From the floor at its feet, looking up at it looking down.</summary>
    Shot Below() => new Shot
    {
        label = Cam(), dist = R(1.1f, 1.4f), rise = R(-58f, -42f), body = R(0f, 30f) * Sign(), roll = R(5f, 20f) * Sign(), fov = R(50f, 62f),
        off = new Vector2(R(-0.15f, 0.15f), 0.2f), look = Deal(Look.Side, Look.Outline), act = Act.Creep, side = Sign(),
    };

    /// <summary>From over its head, its face turned up.</summary>
    Shot Above() => new Shot
    {
        label = Cam(), dist = R(0.9f, 1.2f), rise = R(38f, 55f), body = R(0f, 40f) * Sign(), roll = R(8f, 40f) * Sign(), fov = R(44f, 54f),
        off = new Vector2(R(-0.2f, 0.2f), 0.15f), look = Deal(Look.Side, Look.Lens), act = Act.Creep, side = Sign(),
    };

    /// <summary>The camera is on its head, or the subject is.</summary>
    Shot Inverted()
    {
        bool hang = Style == SubjectMotion.Style.Phaser;
        return new Shot
        {
            label = Cam(), dist = R(0.9f, 1.3f), rise = R(-10f, 10f), body = R(0f, 25f) * Sign(), roll = hang ? R(-10f, 10f) : 180f + R(-14f, 14f), fov = R(38f, 46f),
            off = new Vector2(R(-0.2f, 0.2f), R(-0.1f, 0.1f)), look = Deal(Look.Side, Look.Outline, Look.Top), act = Act.Creep, side = Sign(), hang = hang,
        };
    }

    /// <summary>Its back.</summary>
    Shot Behind() => new Shot
    {
        label = Cam(), dist = R(1.5f, 1.9f), rise = R(-10f, 14f), body = 180f, roll = R(3f, 10f) * Sign(), fov = R(36f, 42f),
        off = new Vector2(R(-0.2f, 0.2f), R(0.05f, 0.2f)), look = Look.Outline, act = Act.Turn, side = Sign(),
    };

    Look Deal(params Look[] looks) => looks[Random.Range(0, looks.Length)];

    /// <summary>A shot for one of a pair of views: from a shuffled bag, so the two differ.</summary>
    Shot Draw()
    {
        if (bag.Count == 0)
        {
            for (int i = 0; i < 6; i++) bag.Insert(Random.Range(0, bag.Count + 1), i);
        }
        int pick = bag[bag.Count - 1];
        bag.RemoveAt(bag.Count - 1);
        switch (pick)
        {
            case 0: return Below();
            case 1: return Above();
            case 2: return Inverted();
            case 3: return Near();
            case 4: { var s = Extreme(); s.label = Cam(); return s; }
            default: return Far();
        }
    }

    void Dark(float seconds) => cursor += seconds;

    Beat Add(float seconds, Rect[] layout, params Shot[] shots)
    {
        var b = new Beat { start = cursor, end = cursor + seconds, layout = layout, shots = shots };
        beats.Add(b);
        cursor += seconds;
        return b;
    }

    void Alone(float seconds, Shot shot)
    {
        bool far = shot.act == Act.Reveal || shot.act == Act.Turn;
        Add(seconds, One, shot).enter = () =>
        {
            Play(AnomalyAudio.Dread(), far ? 0.9f : 0.7f);
            if (far && Takeover) Speak(0.35f);
        };
    }

    void Two(float seconds)
    {
        var layout = Pairs[Random.Range(0, Pairs.Length)];
        Add(seconds, layout, Draw(), Draw()).enter = () => { Play(AnomalyAudio.Thud(3), 0.8f); Play(AnomalyAudio.Static(), 0.25f); };
    }

    /// <summary>Its face, a few times, too briefly to be sure of.</summary>
    void Cuts(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var s = i % 2 == 0 ? Extreme() : Close();
            int seed = i;
            Add(R(0.2f, 0.28f), One, s).enter = () => { Play(AnomalyAudio.Bang(seed), 0.7f); Play(AnomalyAudio.Static(), 0.2f); };
            if (i < count - 1) Dark(R(0.12f, 0.24f));
        }
    }

    /// <summary>The control room: it is behind the operator's seat.</summary>
    void Seat(float seconds, bool still = false)
    {
        var shot = new Shot { label = "CAM 00   CONTROL ROOM", room = true, look = Look.Side, act = still ? Act.Creep : Act.Reveal, side = Sign(), fov = 40f };
        Add(seconds, One, shot).enter = () =>
        {
            Play(AnomalyAudio.Dread(), 0.8f);
            if (Takeover) Speak(0.75f);
        };
    }

    /// <summary>The end: it comes out of the dark at the lens.</summary>
    void Face()
    {
        Add(1.35f, One, new Shot
        {
            dist = 1.5f, rise = R(-14f, 4f), body = 0f, roll = R(4f, 14f) * Sign(), fov = 46f,
            look = Deal(Look.Side, Look.Under, Look.Top), act = Act.Lunge, side = Sign(),
        });
    }

    // ---------------------------------------------------------------- on and off

    void Begin()
    {
        showing = true;
        Current = this;
        t = 0f;
        beat = -1;
        if (!Takeover) Cover();
    }

    /// <summary>Puts the hijack over the screen. The operator's own view stops drawing behind it.</summary>
    void Cover()
    {
        canvas.gameObject.SetActive(true);
        Mask(true);
        if (Takeover) Cursor.visible = false;
        foreach (var r in handRenderers) if (r != null) r.forceRenderingOff = true;
    }

    void Mask(bool on)
    {
        if (masked == on) return;
        masked = on;
        if (on)
        {
            feedMask = feedCam.cullingMask;
            operatorMask = operatorCam != null ? operatorCam.cullingMask : 0;
        }
        feedCam.cullingMask = on ? 0 : feedMask;
        if (operatorCam != null) operatorCam.cullingMask = on ? 0 : operatorMask;
    }

    /// <summary>Gives the screen back (after a glimpse).</summary>
    void Stop()
    {
        if (!prepared) return;
        foreach (var v in views) Show(v, false);
        canvas.gameObject.SetActive(false);
        Mask(false);
        foreach (var r in handRenderers) if (r != null) r.forceRenderingOff = false;
        beats.Clear();
        cursor = 0f;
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
        if (experiment == null || experiment.FeedCamera == null) return false;
        subject = experiment.Subject;
        feedCam = experiment.FeedCamera.GetComponent<Camera>();
        var look = Resources.Load<Material>("HijackPicture");
        if (subject == null || feedCam == null || look == null) return false;
        motion = subject.GetComponent<SubjectMotion>();
        var op = FindFirstObjectByType<OperatorInteraction>();
        operatorCam = op != null ? op.GetComponent<Camera>() : Camera.main;
        hands = FindFirstObjectByType<OperatorHands>();
        if (hands != null) handRenderers.AddRange(hands.GetComponentsInChildren<Renderer>(true));

        // A layer no one has named, for the copies.
        layer = -1;
        for (int i = 31; i >= 8 && layer < 0; i--)
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) layer = i;
        if (layer < 0) return false;

        canvas = FacilityUi.Canvas("HijackCanvas", SortingOrder, transform);
        backing = Fill(new GameObject("Black", typeof(RectTransform)), canvas).gameObject.AddComponent<Image>();
        backing.color = Color.black;
        backing.raycastTarget = false;
        canvas.gameObject.SetActive(false);

        var root = new GameObject("HijackStages").transform;
        for (int i = 0; i < Views; i++) views.Add(BuildView(i, root, look));

        // A weak light on the wall behind the seat, so the room is made out around it.
        wallLamp = Lamp("WallLamp", root, LightType.Point, 1u);
        wallLamp.color = new Color(0.6f, 0.75f, 0.8f);
        wallLamp.range = 4f;
        wallLamp.shadows = LightShadows.None;
        MeasureRoom();

        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.spatialBlend = 0f;
        prepared = true;
        failed = false;
        return true;
    }

    static RectTransform Fill(GameObject go, Transform parent)
    {
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    View BuildView(int i, Transform root, Material look)
    {
        // Far enough apart that no view's lamps reach another's copy.
        var v = new View { stage = Stage + Vector3.right * (60f * i), seed = 17.3f * (i + 1) };
        var go = new GameObject($"View{i}", typeof(RectTransform));
        v.rect = Fill(go, canvas);
        v.image = go.AddComponent<RawImage>();
        v.picture = new Material(look);
        v.image.material = v.picture;
        v.image.raycastTarget = false;
        v.label = FacilityUi.Text(v.rect, "Label", 0f, 0f, 600f, 40f, 30f, TextAlignmentOptions.TopLeft);
        v.label.color = new Color(0.7f, 0.78f, 0.74f, 0.55f);
        var lr = v.label.rectTransform;
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0f, 1f);
        lr.anchoredPosition = new Vector2(34f, -28f);
        go.SetActive(false);

        var camGo = new GameObject($"HijackCam{i}");
        camGo.transform.SetParent(root, false);
        v.cam = camGo.AddComponent<Camera>();
        v.cam.clearFlags = CameraClearFlags.SolidColor;
        v.cam.backgroundColor = Color.black;
        v.cam.nearClipPlane = 0.02f;
        v.cam.farClipPlane = 25f;
        v.cam.depth = feedCam.depth;
        v.cam.enabled = false;
        v.cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        v.key = Lamp("Key", root, LightType.Spot, LampLayer);
        v.rim = Lamp("Rim", root, LightType.Spot, LampLayer);
        v.figure = StaringFigure.Copy(subject, root, layer, LampLayer);
        return v;
    }

    static Light Lamp(string name, Transform root, LightType type, uint layers)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.type = type;
        l.spotAngle = 75f;
        l.innerSpotAngle = 40f;
        l.range = 9f;
        l.shadows = LightShadows.Soft;
        l.shadowNearPlane = 0.1f;
        l.shadowBias = 0.02f;
        l.shadowNormalBias = 0.2f;
        l.renderingLayerMask = (int)layers;
        l.GetUniversalAdditionalLightData().renderingLayers = layers;
        l.enabled = false;
        return l;
    }

    /// <summary>The control room: the operator's eye, a spot behind the seat, a lens on top of the monitor.</summary>
    void MeasureRoom()
    {
        if (operatorCam == null) return;
        var op = operatorCam.GetComponent<OperatorInteraction>();
        seatEye = op != null ? op.HomePosition : operatorCam.transform.position;
        var forward = (op != null ? op.HomeRotation : operatorCam.transform.rotation) * Vector3.forward;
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
        wallLamp.transform.position = seatEye - forward * Mathf.Max(0.1f, behind - 1.1f) + right * 0.5f + Vector3.up * 0.8f;
    }

    bool Cast(Vector3 from, Vector3 dir, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool any = false;
        foreach (var h in Physics.RaycastAll(from, dir, distance, ~0, QueryTriggerInteraction.Ignore))
            if (!any || h.distance < nearest.distance) { nearest = h; any = true; }
        return any;
    }

    // ---------------------------------------------------------------- running

    void Update()
    {
        if (!showing) return;
        t += Time.deltaTime;
        if (Takeover && t >= Lead && !Covering) Cover();
        int now = -1;
        for (int i = 0; i < beats.Count; i++)
            if (t >= beats[i].start && t < beats[i].end) { now = i; break; }
        if (now != beat)
        {
            beat = now;
            if (beat >= 0) Enter(beats[beat]);
            else
            {
                // Black, and whatever it was doing is cut off.
                foreach (var v in views) Show(v, false);
                sound.Stop();
                // The report is next, and it is worked with the mouse.
                if (Takeover && t >= beats[beats.Count - 1].end) Cursor.visible = true;
            }
        }
        if (!Takeover && t >= duration) { Stop(); return; }
        if (beat < 0) return;
        foreach (var v in views) if (v.on) v.t += Time.deltaTime;
    }

    void Enter(Beat b)
    {
        for (int i = 0; i < views.Count; i++)
        {
            var v = views[i];
            bool on = i < b.layout.Length && i < b.shots.Length;
            Show(v, false);
            if (!on) continue;
            v.shot = b.shots[i];
            v.t = 0f;
            v.step = 0;
            v.level = 1f;
            v.nextFrame = 0f;
            v.broken = 0.5f;
            Lay(v, b.layout[i], b.layout.Length > 1);
            Show(v, true);
        }
        b.enter?.Invoke();
    }

    /// <summary>Puts a view in its part of the screen, with a picture as sharp as that part.</summary>
    void Lay(View v, Rect r, bool split)
    {
        v.rect.anchorMin = new Vector2(r.x, 1f - r.y - r.height);
        v.rect.anchorMax = new Vector2(r.x + r.width, 1f - r.y);
        float gap = split ? 3f : 0f;
        v.rect.offsetMin = new Vector2(gap, gap);
        v.rect.offsetMax = new Vector2(-gap, -gap);
        float scale = Mathf.Min(1f, 1440f / Mathf.Max(1, Screen.height));
        int w = Mathf.Max(64, Mathf.RoundToInt(r.width * Screen.width * scale));
        int h = Mathf.Max(64, Mathf.RoundToInt(r.height * Screen.height * scale));
        if (v.rt == null || v.rt.width != w || v.rt.height != h)
        {
            if (v.rt != null) { v.cam.targetTexture = null; v.rt.Release(); Destroy(v.rt); }
            v.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Hijack", filterMode = FilterMode.Bilinear, antiAliasing = 4 };
            v.rt.Create();
        }
        v.cam.targetTexture = v.rt;
        v.cam.ResetAspect();
        v.image.texture = v.rt;
        bool named = !string.IsNullOrEmpty(v.shot.label);
        v.label.enabled = named;
        if (named) v.label.text = $"{v.shot.label}  <color=#B0372A>\u2022 REC</color>";
        // Only the control room's camera sees anything but the copy.
        v.cam.cullingMask = v.shot.room ? ~0 & ~(1 << canvas.gameObject.layer) : 1 << layer;
    }

    void Show(View v, bool on)
    {
        v.on = on;
        v.rect.gameObject.SetActive(on);
        v.figure.Visible = on;
        v.key.enabled = v.rim.enabled = on;
        if (!on) v.cam.enabled = false;
        if (v == views[0]) wallLamp.enabled = on && v.shot.room;
    }

    void LateUpdate()
    {
        if (!showing || beat < 0) return;
        float length = beats[beat].end - beats[beat].start;
        foreach (var v in views)
        {
            if (!v.on) continue;
            Frame(v, Mathf.Clamp01(v.t / length));
            // Its own frame rate, a little short of smooth.
            v.cam.enabled = Time.unscaledTime >= v.nextFrame;
            if (v.cam.enabled) v.nextFrame = Time.unscaledTime + 1f / FramesPerSecond;
            v.broken = Mathf.MoveTowards(v.broken, 0f, Time.deltaTime * 4f);
            if (Random.value < Time.deltaTime * 0.5f) v.broken = Mathf.Max(v.broken, R(0.15f, 0.4f));
            v.picture.SetFloat(BreakId, v.broken);
        }
    }

    static readonly int BreakId = Shader.PropertyToID("_Break");

    /// <summary>One moment of a shot (u from 0 to 1): where it stands, what is lit, where the lens is.</summary>
    void Frame(View v, float u)
    {
        var s = v.shot;
        float near = 1f, body = s.body, level = 1f, jaw = 0f, shake = 0f;
        var look = s.look;
        switch (s.act)
        {
            case Act.Creep:
                near = Mathf.Lerp(1f, 0.8f, u);
                // A tube about to go.
                level = Flicker(v, 0.25f);
                jaw = u;
                break;
            case Act.Blackout:
                if (u < 0.32f) { level = Flicker(v, 0.4f); }
                else if (u < 0.44f) { level = 0f; Step(v, 1, false); }
                else if (u < 0.7f) { near = 0.62f; body *= 0.4f; level = Flicker(v, 0.4f); Step(v, 2, true); }
                else if (u < 0.79f) { near = 0.62f; body *= 0.4f; level = 0f; Step(v, 3, false); }
                else { near = 0.33f; body = 0f; jaw = 1f; Step(v, 4, true); }
                break;
            case Act.Reveal:
                if (s.room) { level = 1f; break; }
                if (u < 0.66f) near = Mathf.Lerp(1f, 0.9f, u / 0.66f);
                else if (u < 0.71f) { level = 0f; Step(v, 1, false); }
                else { near = 0.34f; body = 0f; jaw = 1f; look = s.side > 0f ? Look.Side : Look.Under; Step(v, 2, true); }
                break;
            case Act.Turn:
                if (u < 0.6f) near = Mathf.Lerp(1f, 0.92f, u / 0.6f);
                else if (u < 0.65f) { level = 0f; Step(v, 1, false); }
                else { near = 0.55f; body = 0f; jaw = 1f; look = Look.Side; Step(v, 2, true); }
                break;
            case Act.Lunge:
            {
                // Its outline, a held breath, and then it is on the lens.
                if (u < 0.3f) { look = Look.Outline; near = 1f; level = 0.55f; break; }
                if (u < 0.36f) { level = 0f; Step(v, 1, false); break; }
                if (v.step < 2) { v.step = 2; v.broken = 0.8f; v.figure.Reach(); Play(AnomalyAudio.Shriek(experiment.Profile.Id), 1f); }
                float k = Mathf.Clamp01((u - 0.36f) / 0.3f);
                near = Mathf.Lerp(0.5f, 0.27f, 1f - (1f - k) * (1f - k));
                // The statue does not move: it is simply there.
                if (!v.figure.Moves) near = 0.3f;
                jaw = 1f;
                shake = v.figure.Moves ? 1f : 0.35f;
                if (u > 0.9f) v.broken = Mathf.Max(v.broken, 0.9f);
                break;
            }
        }
        if (s.room) Room(v, u);
        else Pose(v, near, body, jaw, shake);
        Illuminate(v, look, level);
    }

    /// <summary>A change part-way through a shot, once: the lamp goes, or comes back on something nearer.</summary>
    void Step(View v, int step, bool lit)
    {
        if (v.step >= step) return;
        v.step = step;
        if (!lit) { Play(AnomalyAudio.Tick(), 0.6f); return; }
        v.broken = 0.45f;
        Play(AnomalyAudio.Bang(step), 0.85f);
        if (step >= 4 || v.shot.act != Act.Blackout) Play(AnomalyAudio.Stinger(), 0.45f);
    }

    /// <summary>A failing tube: mostly steady, with drops as deep as depth.</summary>
    static float Flicker(View v, float depth)
    {
        float n = Mathf.PerlinNoise(v.seed, Time.time * 9f);
        return 1f - depth * Mathf.SmoothStep(0f, 1f, (n - 0.55f) * 6f);
    }

    /// <summary>The copy on its stage, and the lens at its face.</summary>
    void Pose(View v, float near, float body, float jaw, float shake)
    {
        var s = v.shot;
        var f = v.figure;
        f.Place(v.stage + (s.hang ? Vector3.up * f.Height : Vector3.zero), s.hang);
        // In a wide, low picture the same lens shows less of its height: it stands closer.
        float dist = s.dist * near * f.FaceScale * (v.cam.aspect > 2.5f ? 0.6f : 1f);
        var out3 = Quaternion.Euler(-s.rise, 0f, 0f) * Vector3.forward;
        float weight = 1f;
        if (Style == SubjectMotion.Style.Prowler)
        {
            // Its jaws read from the side: it comes at the lens at an angle, its neck half round to it.
            if (Mathf.Abs(body) < 32f) body = 32f * s.side;
            weight = 0.6f;
            // Too long to stand behind: with its back to the lens, it is seen along its flank.
            if (Mathf.Abs(body) > 130f) { body = 118f * s.side; weight = 0f; dist *= 1.5f; }
        }
        // It is turned first, then its head: the lens follows where the head was, then where it is.
        var facing = Quaternion.Euler(0f, body, 0f) * Vector3.forward;
        f.Rear = 0f;
        f.Face(f.Root.position + facing * 5f);
        var lens = f.HeadPoint() + out3 * dist;
        f.Stare(lens, weight, jaw, facing);
        lens = f.HeadPoint() + out3 * dist;

        // It never quite holds still, except the one that never moves.
        if (f.Moves)
        {
            float time = Time.time;
            float twitch = Mathf.PerlinNoise(v.seed, time * 2.3f) > 0.72f ? 1f : 0.12f;
            twitch = Mathf.Max(twitch, shake * 2.2f);
            f.Root.Rotate(Vector3.up, (Mathf.PerlinNoise(time * 21f, v.seed) - 0.5f) * 7f * twitch, Space.World);
            f.Root.Rotate(out3, (Mathf.PerlinNoise(time * 17f, v.seed + 5f) - 0.5f) * 6f * twitch, Space.World);
        }
        var jitter = new Vector2(Mathf.PerlinNoise(Time.time * 26f, 3f) - 0.5f, Mathf.PerlinNoise(Time.time * 23f, 9f) - 0.5f) * (0.14f * shake);
        var drift = new Vector2(Mathf.Sin(Time.time * 0.5f + v.seed), Mathf.Cos(Time.time * 0.37f + v.seed)) * 0.015f;
        Point(v, lens, f.HeadPoint(), s.roll, s.fov, s.off * Mathf.Clamp01(near * 1.2f) + jitter + drift);
    }

    /// <summary>
    /// The control room: a black shape stands over the empty seat, watching where the operator's head
    /// would be. It turns to the lens, the light goes, and it is leaning over the desk.
    /// </summary>
    void Room(View v, float u)
    {
        var s = v.shot;
        var f = v.figure;
        bool still = s.act == Act.Creep;
        var spot = roomSpot;
        float turn = still ? 1f : Mathf.SmoothStep(0f, 1f, (u - 0.42f) / 0.14f);
        // Lit from nowhere at first: only the wall behind it shows it is there.
        v.level = still ? 0.12f : Mathf.Lerp(0.04f, 0.4f, Mathf.Clamp01((u - 0.5f) / 0.08f));
        v.wall = 1f;
        float fov = Mathf.Lerp(46f, 38f, u);
        if (!still && u >= 0.78f)
        {
            Step(v, 1, false);
            v.level = v.wall = 0f;
            var toLens = roomLens - roomSpot;
            toLens.y = 0f;
            spot += toLens * (Style == SubjectMotion.Style.Prowler ? 0.12f : 0.55f);
        }
        if (!still && u >= 0.83f) { v.level = 0.9f; v.wall = 0.5f; Step(v, 2, true); }
        // 939 goes on all fours, and is longer than the room behind the seat: it has reared up there on its
        // hind legs, its head where the operator's was.
        bool rears = Style == SubjectMotion.Style.Prowler;
        f.Rear = rears ? 48f : 0f;
        if (rears) spot += Vector3.up * 0.35f;
        f.Place(spot);
        f.Stare(Vector3.Lerp(seatEye + Vector3.down * 0.15f, roomLens, turn), 1f, turn);
        var focus = Vector3.Lerp(f.HeadPoint(), seatEye, u >= 0.78f && !still ? 0f : 0.2f);
        Point(v, roomLens, focus, -5f, fov, new Vector2(0f, 0.12f));
    }

    void Point(View v, Vector3 lens, Vector3 aim, float roll, float fov, Vector2 off)
    {
        var forward = aim - lens;
        if (forward.sqrMagnitude < 1e-6f) forward = Vector3.back;
        var up = Mathf.Abs(forward.normalized.y) > 0.97f ? Vector3.forward : Vector3.up;
        var rotation = Quaternion.LookRotation(forward, up) * Quaternion.Euler(0f, 0f, roll);
        // Its face goes where the shot wants it in the picture: turn the lens the other way.
        float half = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        rotation *= Quaternion.Euler(Mathf.Atan(off.y * half) * Mathf.Rad2Deg, -Mathf.Atan(off.x * half * v.cam.aspect) * Mathf.Rad2Deg, 0f);
        v.cam.transform.SetPositionAndRotation(lens, rotation);
        v.cam.fieldOfView = fov;
    }

    /// <summary>Sets the view's two lamps round its face, from the lens's side of it.</summary>
    void Illuminate(View v, Look look, float level)
    {
        if (v.shot.room) level *= v.level;
        // From above, 939's skull hides its jaws.
        if (look == Look.Top && Style == SubjectMotion.Style.Prowler) look = Look.Under;
        // From below there is no face on 650 to light.
        if (look == Look.Under && Style == SubjectMotion.Style.Statue) look = Look.Side;
        var f = v.figure;
        var face = f.HeadPoint();
        var to = v.cam.transform.position - face;
        to.y = 0f;
        to = to.sqrMagnitude > 1e-5f ? to.normalized : Vector3.forward;
        float side = v.shot.side;
        // Round from the lens, up from level, metres off, brightness: the key, then the rim.
        Vector4 key, rim;
        switch (look)
        {
            case Look.Outline: key = new Vector4(152f, 24f, 1.7f, 5f); rim = new Vector4(-146f, 38f, 1.7f, 8f); break;
            case Look.Side: key = new Vector4(78f, 14f, 1.4f, 5f); rim = new Vector4(-150f, 30f, 1.7f, 1.2f); break;
            case Look.Under: key = new Vector4(24f, -52f, 1.3f, 4f); rim = new Vector4(-155f, 35f, 1.7f, 1.2f); break;
            case Look.Top: key = new Vector4(20f, 68f, 1.3f, 5f); rim = new Vector4(-140f, 15f, 1.7f, 0.8f); break;
            default: key = new Vector4(12f, 12f, 1.6f, 2.4f); rim = new Vector4(-150f, 40f, 1.7f, 1.5f); break;
        }
        Aim(v.key, face, to, key, side, level, f, new Color(1f, 0.95f, 0.86f));
        Aim(v.rim, face, to, rim, side, level, f, new Color(0.72f, 0.88f, 1f));
        if (v.shot.room) wallLamp.intensity = 0.85f * v.wall * Flicker(v, 0.5f);
        f.Glints = true;
    }

    static void Aim(Light l, Vector3 face, Vector3 to, Vector4 from, float side, float level, StaringFigure f, Color color)
    {
        var dir = Quaternion.AngleAxis(from.x * side, Vector3.up) * to;
        dir = Quaternion.AngleAxis(-from.y, Vector3.Cross(Vector3.up, dir)) * dir;
        float d = from.z * Mathf.Lerp(1f, f.FaceScale, 0.5f);
        l.transform.SetPositionAndRotation(face + dir * d, Quaternion.LookRotation(-dir, Mathf.Abs(dir.y) > 0.97f ? Vector3.forward : Vector3.up));
        l.color = color;
        l.intensity = from.w * f.Exposure * d * d * level;
    }

    // ---------------------------------------------------------------- sound

    void Play(AudioClip clip, float volume)
    {
        if (sound != null && clip != null) sound.PlayOneShot(clip, volume);
    }

    /// <summary>939 in a stolen voice, 049 in its own; 106 breathes; 650 is silent.</summary>
    void Speak(float volume)
    {
        switch (Style)
        {
            case SubjectMotion.Style.Prowler: Play(AnomalyAudio.Voice(Random.Range(0, 8), AnomalyAudio.VoiceStyle.Mimic), volume); break;
            case SubjectMotion.Style.Walker: Play(AnomalyAudio.Voice(Random.Range(0, 8), AnomalyAudio.VoiceStyle.Doctor), volume); break;
            case SubjectMotion.Style.Phaser: Play(AnomalyAudio.Voice(Random.Range(0, 8), AnomalyAudio.VoiceStyle.Whisper), volume); break;
        }
    }
}
