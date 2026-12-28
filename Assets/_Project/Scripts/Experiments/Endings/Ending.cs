using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Containment is lost, and this is how the operator dies of it: a short scene in the control room itself,
/// seen through their own eyes, then the incident's file (the game over screen), then the run report. There is
/// one for each subject (Ending939, Ending049, Ending650, Ending106), made of what its file says it does to
/// people and how it goes about it. Nothing jumps at a lens and nobody shakes a head at it: the interference
/// stops, it gets quiet, and what comes takes its time.
///
/// This class is the projector: it owns the camera that stands in for the operator's eyes (or for a security
/// camera), what is wrong with those eyes (SCP/Ending/Sight), the room's light and sound while it plays
/// (ControlRoomAnomalyFx asks it), the captions, the skipping and the file at the end. A scene is a coroutine
/// of shots; the picture of each moment is worked out in LateUpdate, after the animation.
/// </summary>
[DefaultExecutionOrder(-40)]
public abstract partial class Ending : MonoBehaviour
{
    /// <summary>The ending on the screen now, or null.</summary>
    public static Ending Current { get; private set; }

    /// <summary>
    /// For the O5 Override: the experiment that whoever comes next comes out of (StolenVoices.Cold and the others, or Plain for
    /// none of them), whatever the room. Null: as the room has it. For those whose ending goes with it (939, 049 and 650).
    /// </summary>
    public static string OutOf;
    public const string Plain = "";

    /// <summary>Under the report and the pause menu, over everything else.</summary>
    const int SortingOrder = 90;
    /// <summary>The rendering layer ("Light Layer 7") of the lamps that light only whoever is in the scene.</summary>
    protected const uint OnlyThem = 1u << 7;
    protected const uint Room = 1u, Halls = 2u, Everything = Room | Halls | OnlyThem;

    // ---------------------------------------------------------------- the room, for ControlRoomAnomalyFx

    /// <summary>The room's lamps and the monitor's glow (1 as usual), and how badly the lamps stutter.</summary>
    public float RoomLight { get; protected set; } = 1f;
    public float ScreenLight { get; protected set; } = 1f;
    public float Flicker { get; protected set; }
    /// <summary>The monitor has no power: dark glass.</summary>
    public bool ScreenOut { get; protected set; }
    /// <summary>What is behind the operator is seen in the monitor's glass (MonitorReflection).</summary>
    public float Reflect { get; protected set; }
    /// <summary>The terminal says that all is well again (Ending106, which knows better).</summary>
    public static bool Relief => Current != null && Current.relieved;
    protected bool relieved;
    /// <summary>The terminal knows nothing of it, or not any more: a shift like any other is about to begin (Ending939.LastHour).</summary>
    public static bool Forgotten => Current != null && Current.forgotten;
    protected bool forgotten;
    /// <summary>The layer of whoever stands for the operator in the monitor's glass, or -1: then there is only their own dark shape in it.</summary>
    public int Stood { get; protected set; } = -1;
    /// <summary>Black veins on the operator's own hands.</summary>
    public float Veins { get; protected set; }
    /// <summary>The hands are shaking.</summary>
    public float Shaking { get; protected set; }

    // ---------------------------------------------------------------- the eyes

    protected Vector3 eye;
    protected float yaw, pitch, roll, fov = 60f;
    /// <summary>Levels of what is wrong with the eyes: see the Sight shader.</summary>
    protected float level = 1f, lids, dry, tunnel, fade, blur, twice, rise = -0.3f, rot, veil, tear;
    protected Vector2 rotAt = new Vector2(0.5f, 0.5f);
    /// <summary>A flash: how white it is, how blind it has left them, and how strong and how old (0 to 1) what it printed on their eyes is (Print).</summary>
    protected float white, blind, after, age;
    /// <summary>Blind: how much of what moves out there they are aware of all the same, black against whatever light there is.</summary>
    protected float through;
    /// <summary>What runs into their eyes from their own head (see Ending.Wounds for the claws).</summary>
    protected float blood;
    protected bool camera00;
    /// <summary>The security camera shows heat instead of light: what is as cold as the room is hardly there.</summary>
    protected bool warmth;
    /// <summary>What is on their sleeves that isn't theirs: 0 clean, 1 up to the elbow.</summary>
    protected float stain;
    /// <summary>How much a living head moves: 1 sitting still, more when they are frightened, 0 dead or a camera.</summary>
    protected float unsteady = 1f;
    float yawSpeed, pitchSpeed, rollSpeed, fovSpeed;
    Vector3 eyeSpeed;
    float blink = -1f, blinkShut;
    Action whileShut;

    // ---------------------------------------------------------------- everything else

    protected ExperimentController experiment;
    protected OperatorInteraction body;
    protected OperatorWalk legs;
    protected OperatorHands hands;
    protected Office office;
    protected Vector3 seat, ahead;
    protected float floorY, ceilingY;
    protected Transform stage;
    protected SubjectMotion motion;
    RunController run;
    Camera own, operatorCam;
    int operatorMask;
    RenderTexture picture, printed;
    Material sight;
    RectTransform canvas;
    RawImage image;
    TextMeshProUGUI caption, label, hint;
    readonly List<Renderer> handLook = new List<Renderer>();
    readonly List<AudioSource> voices = new List<AudioSource>();
    AudioSource bed;
    float bedded;
    AudioLowPassFilter muffler;
    float world = 1f, worldGoal = 1f, worldRate = 1f, muffled, muffledGoal, bedGoal;
    protected float heartRate, heartVolume = 0.6f, breathRate, breathVolume = 0.35f;
    float heartAt, breathAt, beat;
    bool breathIn;
    float captionUntil;

    Action<float, float> frame;
    float shotTime, shotBefore, shotLength;
    bool telling, onFile, skipped, over, holding;
    float hintUntil, held;
    RectTransform heldBar, heldFill;
    /// <summary>How long the key is held before the scene is left, in seconds.</summary>
    const float HoldToSkip = 1f;
    Color skyLight, equatorLight, groundLight;
    float skyAmount, mirrored;
    /// <summary>What the run was lost to: CONTAINMENT LOST: and the interference, or ContainmentInterference.OutOfHand.</summary>
    protected string cause;

    // ---------------------------------------------------------------- starting

    /// <summary>Plays the subject's ending. False if there is no way to: the report comes by itself then.</summary>
    public static bool Begin(ExperimentController experiment, RunController run, string cause)
    {
        if (Current != null || experiment == null || experiment.Subject == null) return false;
        var go = new GameObject("Ending");
        Ending ending = experiment.Profile.Id switch
        {
            SubjectId.Scp939 => go.AddComponent<Ending939>(),
            SubjectId.Scp049 => go.AddComponent<Ending049>(),
            SubjectId.Scp650 => go.AddComponent<Ending650>(),
            _ => go.AddComponent<Ending106>(),
        };
        ending.experiment = experiment;
        ending.run = run;
        ending.cause = cause;
        if (!ending.Prepare()) { Destroy(go); return false; }
        Current = ending;
        ending.StartCoroutine(ending.Play());
        return true;
    }

    bool Prepare()
    {
        var look = Resources.Load<Material>("EndingSight");
        body = FindFirstObjectByType<OperatorInteraction>();
        office = Office.Current;
        if (look == null || body == null || office == null) return false;
        legs = FindFirstObjectByType<OperatorWalk>();
        hands = FindFirstObjectByType<OperatorHands>();
        motion = experiment.Subject.GetComponent<SubjectMotion>();
        operatorCam = body.GetComponent<Camera>();
        stage = new GameObject("Stage").transform;
        stage.SetParent(transform, false);

        // The room, as it is built: the seat, the way it faces, the floor and the ceiling.
        seat = body.HomePosition;
        ahead = Vector3.ProjectOnPlane(body.HomeRotation * Vector3.forward, Vector3.up).normalized;
        floorY = 0f;
        ceilingY = Ceiling();

        // Whoever was up is in the chair again; from here on the eyes are the scene's.
        body.Possess();
        if (hands != null) handLook.AddRange(hands.GetComponentsInChildren<Renderer>(true));

        // The scene's own camera, a copy of the operator's, drawing into the picture the shader looks at.
        float scale = Mathf.Min(1f, 1440f / Mathf.Max(1, Screen.height));
        picture = new RenderTexture(Mathf.Max(64, Mathf.RoundToInt(Screen.width * scale)), Mathf.Max(64, Mathf.RoundToInt(Screen.height * scale)), 24, RenderTextureFormat.ARGB32)
            { name = "Ending", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, antiAliasing = 4 };
        picture.Create();
        own = new GameObject("EndingCam").AddComponent<Camera>();
        own.transform.SetParent(transform, false);
        own.CopyFrom(operatorCam);
        own.targetTexture = picture;
        own.nearClipPlane = 0.02f;
        own.clearFlags = CameraClearFlags.SolidColor;
        own.backgroundColor = Color.black;
        own.depth = operatorCam.depth - 1f;
        var from = operatorCam.GetUniversalAdditionalCameraData();
        var data = own.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = from.renderPostProcessing;
        data.volumeLayerMask = from.volumeLayerMask;
        data.volumeTrigger = from.volumeTrigger;
        data.antialiasing = from.antialiasing;
        data.antialiasingQuality = from.antialiasingQuality;
        data.renderShadows = true;
        data.requiresColorOption = from.requiresColorOption;
        data.requiresDepthOption = CameraOverrideOption.On;
        operatorMask = operatorCam.cullingMask;
        operatorCam.cullingMask = 0;

        canvas = FacilityUi.Canvas("EndingCanvas", SortingOrder, transform);
        var black = FacilityUi.Stretch(FacilityUi.Panel(canvas, "Black", 0, 0, 0, 0, Color.black, false));
        image = new GameObject("Sight", typeof(RectTransform)).AddComponent<RawImage>();
        image.rectTransform.SetParent(canvas, false);
        FacilityUi.Stretch(image.rectTransform);
        image.texture = picture;
        image.material = sight = new Material(look);
        image.raycastTarget = false;
        var ears = FindFirstObjectByType<AudioListener>();
        if (ears != null)
        {
            muffler = ears.gameObject.GetComponent<AudioLowPassFilter>();
            if (muffler == null) muffler = ears.gameObject.AddComponent<AudioLowPassFilter>();
            muffler.cutoffFrequency = 22000f;
        }
        // After the filter, so that it hears what the operator does.
        PrepareWinding(ears);
        label = FacilityUi.Text(canvas, "Label", 64, 48, 1200, 120, 34, TextAlignmentOptions.TopLeft);
        label.color = new Color(0.78f, 0.9f, 0.82f, 0.85f);
        caption = FacilityUi.Text(canvas, "Caption", 260, 880, 1400, 110, 40, TextAlignmentOptions.Center);
        caption.color = new Color(0.86f, 0.9f, 0.86f, 0.95f);
        caption.textWrappingMode = TextWrappingModes.Normal;
        // To be read on something pale as well.
        caption.outlineWidth = 0.22f;
        caption.outlineColor = new Color32(0, 0, 0, 230);
        hint = FacilityUi.Text(canvas, "Hint", 1156, 1004, 700, 36, 26, TextAlignmentOptions.TopRight);
        hint.color = FacilityUi.Dim;
        Outlined(hint);
        heldBar = FacilityUi.Panel(canvas, "Held", 1156, 1042, 700, 4, new Color(0.42f, 0.66f, 0.48f, 0.25f), false);
        heldFill = FacilityUi.Panel(heldBar, "Fill", 0, 0, 0, 4, FacilityUi.Green, false);
        heldBar.gameObject.SetActive(false);
        PrepareCounter();

        for (int i = 0; i < 12; i++)
        {
            var a = new GameObject("Voice" + i).AddComponent<AudioSource>();
            a.transform.SetParent(transform, false);
            a.playOnAwake = false;
            a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 0.4f;
            // The world can be hushed without hushing the scene.
            voices.Add(AudioBuses.Apart(a));
        }
        bed = AudioBuses.Apart(new GameObject("Bed").AddComponent<AudioSource>());
        bed.transform.SetParent(transform, false);
        bed.loop = true;
        bed.playOnAwake = false;
        bed.volume = 0f;
        skyLight = RenderSettings.ambientSkyColor;
        equatorLight = RenderSettings.ambientEquatorColor;
        groundLight = RenderSettings.ambientGroundColor;
        skyAmount = RenderSettings.ambientIntensity;
        mirrored = RenderSettings.reflectionIntensity;
        Cursor.visible = false;
        level = 0f;
        Sit();
        return true;
    }

    /// <summary>
    /// What stands in somebody's way is rolled to the nearest place on the floor where it doesn't, before there is light
    /// to see it by. clear: how far a place is from anything that will come by there (metres).
    /// </summary>
    protected void MakeWay(System.Func<Vector3, float> clear)
    {
        foreach (var l in office.LooseThings)
        {
            if (l.thing == null || !l.thing.gameObject.activeInHierarchy) continue;
            var parts = l.thing.GetComponentsInChildren<Collider>();
            if (parts.Length == 0) continue;
            var all = parts[0].bounds;
            foreach (var c in parts) all.Encapsulate(c.bounds);
            var from = new Vector3(all.center.x, floorY, all.center.z);
            float size = Mathf.Max(all.extents.x, all.extents.z), room = size + 0.44f;
            if (all.min.y > floorY + 0.3f || !office.Inside(new Vector2(from.x, from.z)) || clear(from) >= room) continue;
            foreach (var c in parts) c.enabled = false;
            Physics.SyncTransforms();
            // The nearest with room enough, or else the one with the most of it.
            var to = from;
            float most = clear(from) + 0.05f;
            for (float r = 0.1f; r < 3f && most < room; r += 0.1f)
                for (int i = 0; i < 24 && most < room; i++)
                {
                    var at = from + Quaternion.AngleAxis(i * 15f, Vector3.up) * Vector3.forward * r;
                    if (!office.Inside(new Vector2(at.x, at.z), size * 0.8f)) continue;
                    float free = clear(at), round = size * 0.85f;
                    if (free <= most || Physics.CheckCapsule(at + Vector3.up * (round + 0.05f), at + Vector3.up * Mathf.Max(round + 0.06f, all.size.y - round), round, ~0, QueryTriggerInteraction.Ignore)) continue;
                    most = free;
                    to = at;
                }
            l.thing.position += to - from;
            if (to != from) l.thing.RotateAround(to, Vector3.up, 50f);
            foreach (var c in parts) c.enabled = true;
            Physics.SyncTransforms();
        }
    }

    /// <summary>The same for somebody who walks straight from one place to another.</summary>
    protected void MakeWay(Vector3 from, Vector3 to)
    {
        MakeWay(at => Mathf.Min(Off(at, seat, seat) - 0.35f, Off(at, from, to)));
    }

    /// <summary>How far a place on the floor is from a straight line between two others.</summary>
    protected static float Off(Vector3 at, Vector3 from, Vector3 to)
    {
        var way = Vector3.ProjectOnPlane(to - from, Vector3.up);
        var off = Vector3.ProjectOnPlane(at - from, Vector3.up);
        return (off - way * Mathf.Clamp01(Vector3.Dot(off, way) / Mathf.Max(0.01f, way.sqrMagnitude))).magnitude;
    }

    /// <summary>How high the room is: the highest that is met from below, since a duct or a lamp may hang over any one place.</summary>
    float Ceiling()
    {
        float high = 0f;
        var middle = Vector2.zero;
        foreach (var p in office.Floor) middle += p / Mathf.Max(1, office.Floor.Length);
        foreach (var p in office.Floor)
            foreach (float part in new[] { 0.35f, 0.7f })
            {
                var q = Vector2.Lerp(middle, p, part);
                if (Cast(new Vector3(q.x, seat.y, q.y), Vector3.up, 3f, out var top)) high = Mathf.Max(high, top.point.y);
            }
        return high > seat.y + 0.3f ? high : 2.6f;
    }

    /// <summary>The light that is everywhere goes with the lamps: with the power gone the room is really dark.</summary>
    void Surroundings(float amount)
    {
        RenderSettings.ambientSkyColor = skyLight * amount;
        RenderSettings.ambientEquatorColor = equatorLight * amount;
        RenderSettings.ambientGroundColor = groundLight * amount;
        RenderSettings.ambientIntensity = skyAmount * amount;
        RenderSettings.reflectionIntensity = mirrored * amount;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        NoTape();
        if (sight != null) Surroundings(1f);
        GameSettings.Hush = 1f;
        Shader.SetGlobalFloat(StainId, 0f);
        Shader.SetGlobalFloat(TornId, 0f);
        Unmark();
        if (muffler != null) Destroy(muffler);
        if (operatorCam != null && operatorCam.cullingMask == 0) operatorCam.cullingMask = operatorMask;
        if (picture != null) picture.Release();
        if (printed != null) printed.Release();
        NoLinger();
        if (sight != null) Destroy(sight);
        Cursor.visible = true;
    }

    // ---------------------------------------------------------------- the run of it

    /// <summary>The scene.</summary>
    protected abstract IEnumerator Story();

    /// <summary>What is filed about it: a number, the verdict on the operator, and the lines under it.</summary>
    protected abstract (string number, string verdict, string[] lines) File { get; }

    IEnumerator Play()
    {
        // Everything the interference was doing is cut off, in the middle.
        World(0f, 20f);
        Sound(AnomalyAudio.Clunk(), 0.8f, 0.8f);
        telling = true;
        Controls(0.22f);
        var story = StartCoroutine(Tell());
        while (telling && !skipped) yield return null;
        if (skipped) StopCoroutine(story);
        telling = false;
        yield return Filing();
        over = true;
        NoTape();
        Cursor.visible = true;
        World(1f, 1f);
        image.enabled = false;
        own.enabled = false;
        if (run != null) run.FinishEnding();
    }

    IEnumerator Tell()
    {
        yield return Story();
        telling = false;
    }

    /// <summary>Black, and nothing to be heard but what is asked for.</summary>
    protected IEnumerator Black(float seconds, Action<float> also = null)
    {
        Clear();
        yield return Shot(seconds, (t, u) => { level = 0f; also?.Invoke(t); });
        level = 1f;
    }

    /// <summary>A shot: what is seen at each moment of it, t in seconds and u from 0 to 1.</summary>
    protected IEnumerator Shot(float seconds, Action<float, float> picture)
    {
        frame = picture;
        shots++;
        shotTime = 0f;
        shotBefore = -1f;
        shotLength = seconds;
        while (shotTime < shotLength) yield return null;
    }

    /// <summary>The shot is over: what it waited for has happened.</summary>
    protected void Cut() => shotLength = shotTime;

    /// <summary>True in the one frame of a shot that passes this moment.</summary>
    protected bool At(float when) => shotBefore < when && shotTime >= when;

    protected static float Smooth(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

    /// <summary>The eyes as good as new, and the head level.</summary>
    protected void Clear()
    {
        lids = dry = tunnel = fade = blur = twice = rot = veil = tear = roll = white = blind = after = through = blood = shone = 0f;
        Heal();
        rise = -0.3f;
        level = 1f;
        unsteady = 1f;
        fov = BaseFov;
        fovSpeed = rollSpeed = 0f;
        blink = -1f;
        if (camera00) { camera00 = false; label.text = ""; }
        warmth = false;
        Hands(true);
    }

    /// <summary>What they have just seen stays on their eyes: from now on it goes wherever they look (after, age).</summary>
    protected void Print()
    {
        if (printed == null) printed = new RenderTexture(picture.width / 2, picture.height / 2, 0, RenderTextureFormat.ARGB32) { name = "Printed", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Graphics.Blit(picture, printed);
        sight.SetTexture(AfterTexId, printed);
    }

    protected float BaseFov => operatorCam != null ? Mathf.Clamp(operatorCam.fieldOfView, 50f, 70f) : 60f;

    // ---------------------------------------------------------------- moving the head

    /// <summary>In the chair, facing the monitor.</summary>
    protected void Sit()
    {
        eye = seat;
        eyeSpeed = Vector3.zero;
        LookNow(Monitor);
    }

    protected Vector3 Monitor => experiment.Screen != null && experiment.Screen.Glass != null ? experiment.Screen.Glass.transform.position : seat + ahead;

    static (float yaw, float pitch) Towards(Vector3 from, Vector3 to)
    {
        var d = to - from;
        return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
    }

    protected void LookNow(Vector3 point)
    {
        (yaw, pitch) = Towards(eye, point);
        yawSpeed = pitchSpeed = 0f;
    }

    /// <summary>The head comes round to a point, as heads do: off slowly, then onto it. time: roughly how long.</summary>
    protected void Look(Vector3 point, float time)
    {
        var (y, p) = Towards(eye, point);
        yaw = Mathf.SmoothDampAngle(yaw, y, ref yawSpeed, time * 0.4f);
        pitch = Mathf.SmoothDampAngle(pitch, p, ref pitchSpeed, time * 0.4f);
    }

    /// <summary>The head goes to a place, in about that time.</summary>
    protected void Move(Vector3 point, float time) => eye = Vector3.SmoothDamp(eye, point, ref eyeSpeed, time * 0.4f);

    protected void Roll(float degrees, float time) => roll = Mathf.SmoothDamp(roll, degrees, ref rollSpeed, time * 0.4f);

    protected void Zoom(float degrees, float time) => fov = Mathf.SmoothDamp(fov, degrees, ref fovSpeed, time * 0.4f);

    protected Quaternion Gaze => Quaternion.Euler(pitch, yaw, roll);

    /// <summary>A blink; whatever is given happens while the eyes are shut.</summary>
    protected void Blink(Action shut = null, float shutFor = 0.07f)
    {
        if (blink >= 0f) return;
        blink = 0f;
        blinkShut = shutFor;
        whileShut = shut;
    }

    float Blinking(float dt)
    {
        if (blink < 0f) return 0f;
        const float close = 0.075f, open = 0.13f;
        blink += dt;
        if (blink < close) return blink / close;
        // However long the frame was: whatever is done is done behind shut eyes.
        if (whileShut != null) { var now = whileShut; whileShut = null; blink = close; now(); return 1f; }
        if (blink < close + blinkShut) return 1f;
        float k = 1f - (blink - close - blinkShut) / open;
        if (k <= 0f) { blink = -1f; return 0f; }
        return k;
    }

    // ---------------------------------------------------------------- places

    protected bool Cast(Vector3 from, Vector3 dir, float distance, out RaycastHit nearest)
    {
        nearest = default;
        bool any = false;
        foreach (var h in Physics.RaycastAll(from, dir, distance, ~0, QueryTriggerInteraction.Ignore))
            if (!any || h.distance < nearest.distance) { nearest = h; any = true; }
        return any;
    }

    /// <summary>A way in: the doorway, on the floor, the way in through it, and a place out in the hall.</summary>
    protected struct Way
    {
        public OfficeDoor door;
        public Vector3 frame, inward, hall;
        public Vector3 In(float metres) => frame + inward * metres;
    }

    protected Way[] Ways()
    {
        var all = new List<Way>();
        foreach (var door in office.Doors)
        {
            if (door == null) continue;
            var at = door.Threshold;
            at.y = floorY;
            // Square to its own wall, which needn't run along the room's axes (the thermal room's stand at an angle).
            var inward = Vector3.ProjectOnPlane(door.transform.forward, Vector3.up).normalized;
            if (Vector3.Dot(inward, seat - at) < 0f) inward = -inward;
            // To the wall itself: the first of the room's own floor.
            var frame = at;
            for (float s = 0f; s < 0.8f; s += 0.01f)
            {
                frame = at + inward * s;
                if (office.Inside(new Vector2(frame.x, frame.z))) break;
            }
            // As far out as the hall is wide.
            float wide = Cast(at + Vector3.up * 1.4f, -inward, 1.6f, out var far) ? far.distance - 0.3f : 1.3f;
            door.Raise();
            all.Add(new Way { door = door, frame = frame, inward = inward, hall = at - inward * Mathf.Min(1.3f, wide) });
        }
        return all.ToArray();
    }

    /// <summary>One of the two doors.</summary>
    protected Way AnyWay()
    {
        var ways = Ways();
        return ways.Length > 0 ? ways[UnityEngine.Random.Range(0, ways.Length)] : new Way { frame = seat - ahead * 1.6f, inward = ahead, hall = seat - ahead * 3f };
    }

    /// <summary>A place on the floor nobody would be standing in the furniture at.</summary>
    protected Vector3 Floor(Vector3 near, float within = 0.7f)
    {
        near.y = floorY;
        return legs != null ? legs.Near(near, within) ?? near : near;
    }

    /// <summary>Up under the ceiling in the corner from which the most is seen of two points.</summary>
    protected Vector3 Corner(Vector3 a, Vector3 b)
    {
        var plan = office.Floor;
        var middle = Vector2.zero;
        foreach (var p in plan) middle += p / Mathf.Max(1, plan.Length);
        var best = new Vector3(seat.x, ceilingY - 0.3f, seat.z + 0.6f);
        float most = float.MinValue;
        foreach (var p in plan)
        {
            var q = p + (middle - p).normalized * 0.4f;
            var c = new Vector3(q.x, ceilingY - 0.22f, q.y);
            float score = Mathf.Min(3.6f, (c - a).magnitude) + Mathf.Min(3f, (c - b).magnitude) * 0.6f;
            // Both of them in one picture, and nothing in the way.
            score -= Vector3.Angle(a - c, b - c) * 0.03f;
            foreach (var target in new[] { a, b })
                if (Cast(c, (target - c).normalized, (target - c).magnitude - 0.35f, out _)) score -= 2f;
            // Nor in something that hangs there.
            if (Physics.CheckSphere(c, 0.14f, ~0, QueryTriggerInteraction.Ignore)) score -= 4f;
            if (score > most) { most = score; best = c; }
        }
        return best;
    }

    // ---------------------------------------------------------------- who is in it, and what lights them

    protected EndingActor Actor(uint layers = Everything) => new EndingActor(experiment.Subject, stage, layers);

    /// <summary>A lamp of the scene's own. layers: whom it lights.</summary>
    protected Light Lamp(string name, Vector3 at, Color colour, float range, float intensity, uint layers, Vector3? aim = null, float angle = 60f, bool shadows = false)
    {
        var l = new GameObject(name).AddComponent<Light>();
        l.transform.SetParent(stage, false);
        l.transform.position = at;
        l.type = aim.HasValue ? LightType.Spot : LightType.Point;
        if (aim.HasValue)
        {
            l.transform.rotation = Quaternion.LookRotation(aim.Value - at, Mathf.Abs((aim.Value - at).normalized.y) > 0.97f ? Vector3.forward : Vector3.up);
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.45f;
        }
        l.color = colour;
        l.range = range;
        l.intensity = intensity;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.shadowNearPlane = 0.1f;
        l.shadowBias = 0.02f;
        l.shadowNormalBias = 0.2f;
        l.renderingLayerMask = (int)layers;
        l.GetUniversalAdditionalLightData().renderingLayers = layers;
        return l;
    }

    ParticleSystem air;
    bool noAir;

    /// <summary>A breath, some smoke, a drift of fog: a soft cloud that the scene's lamps light. way: how it goes, in metres a second.</summary>
    protected void Puff(Vector3 at, Vector3 way, float size, float seconds, Color colour)
    {
        if (air == null)
        {
            var veils = RoomAfflictions.Current != null ? RoomAfflictions.Current.Veils : null;
            if (noAir || veils == null) { noAir = true; return; }
            air = Instantiate(veils, stage);
            air.name = "Air";
            air.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            air.gameObject.SetActive(true);
            air.Clear();
            var main = air.main;
            main.maxParticles = 320;
            main.gravityModifier = 0f;
            var emission = air.emission;
            emission.enabled = false;
            foreach (var r in air.GetComponents<ParticleSystemRenderer>()) { r.enabled = true; r.renderingLayerMask = Everything; }
            air.Play();
        }
        air.Emit(new ParticleSystem.EmitParams
        {
            applyShapeToPosition = false, position = at, velocity = way, startSize = size, startLifetime = seconds, startColor = colour, rotation = UnityEngine.Random.Range(0f, 360f),
        }, 1);
    }

    // ---------------------------------------------------------------- sound

    AudioSource Free()
    {
        foreach (var v in voices) if (!v.isPlaying) return v;
        var last = voices[0];
        voices.RemoveAt(0);
        voices.Add(last);
        return last;
    }

    /// <summary>In the operator's own head.</summary>
    protected AudioSource Sound(AudioClip clip, float volume, float speed = 1f, float pan = 0f, AudioBus bus = AudioBus.Effects)
    {
        var v = Free();
        v.spatialBlend = 0f;
        v.panStereo = pan;
        return Fire(v, clip, volume, speed, bus);
    }

    /// <summary>Somewhere in the room.</summary>
    protected AudioSource Sound(Vector3 at, AudioClip clip, float volume, float speed = 1f, float reach = 14f, AudioBus bus = AudioBus.Effects)
    {
        var v = Free();
        v.transform.position = at;
        v.spatialBlend = 0.92f;
        v.panStereo = 0f;
        v.maxDistance = reach;
        return Fire(v, clip, volume, speed, bus);
    }

    /// <summary>Heard from the other side of a steel door: nothing above that many Hz comes through it.</summary>
    protected static AudioSource Through(AudioSource v, float below)
    {
        if (!v.TryGetComponent<AudioLowPassFilter>(out var filter)) filter = v.gameObject.AddComponent<AudioLowPassFilter>();
        (filter.enabled, filter.cutoffFrequency) = (true, below);
        return v;
    }

    /// <summary>What each of them was given for a pitch: how fast the scene runs comes on top of it (Ending.Wind).</summary>
    readonly Dictionary<AudioSource, float> pitches = new Dictionary<AudioSource, float>();

    AudioSource Fire(AudioSource v, AudioClip clip, float volume, float speed, AudioBus bus)
    {
        v.Stop();
        if (v.TryGetComponent<AudioLowPassFilter>(out var filter)) filter.enabled = false;
        v.clip = clip;
        v.volume = volume * AudioBuses.Level(bus);
        pitches[v] = speed;
        v.pitch = speed * Rate;
        if (clip != null) v.Play();
        return v;
    }

    /// <summary>What is said, and the words under the picture for as long as it lasts: in English here, and translated there. The voices speak English.</summary>
    protected AudioSource Say(AudioClip clip, string words, float volume, Vector3? at = null, float speed = 1f, float linger = 0.7f)
    {
        Write(words, (clip != null ? clip.length / Mathf.Max(0.1f, speed) : 1.5f) + linger);
        return at.HasValue ? Sound(at.Value, clip, volume, speed, 16f, AudioBus.Voices) : Sound(clip, volume, speed, 0f, AudioBus.Voices);
    }

    protected void Write(string words, float seconds)
    {
        caption.text = GameSettings.Captions.On ? Loc.T(words) : "";
        captionUntil = Time.time + seconds;
    }

    /// <summary>Everything that is not the scene's own (the room, the halls, the desk): 1 as usual, 0 silence.</summary>
    protected void World(float volume, float rate = 1.5f) { worldGoal = volume; worldRate = rate; }

    /// <summary>As if under water, 0 to 1.</summary>
    protected void Muffle(float amount) => muffledGoal = amount;

    /// <summary>A loop under it all, or none.</summary>
    protected void Under(AudioClip clip, float volume)
    {
        if (clip != null && bed.clip != clip) { bed.clip = clip; bed.Play(); }
        bedGoal = volume;
    }

    protected void Quiet()
    {
        foreach (var v in voices) v.Stop();
        heartRate = breathRate = 0f;
        bed.volume = bedded = bedGoal = 0f;
    }

    void Hear(float dt)
    {
        world = Mathf.MoveTowards(world, worldGoal, dt * worldRate);
        GameSettings.Hush = world;
        muffled = Mathf.MoveTowards(muffled, muffledGoal, dt * 3f);
        if (muffler != null) muffler.cutoffFrequency = Mathf.Lerp(22000f, 420f, Mathf.Sqrt(muffled));
        bedded = Mathf.MoveTowards(bedded, bedGoal, dt * 0.8f);
        bed.volume = bedded * AudioBuses.Level(AudioBus.Ambience);
        if (heartRate > 0f)
        {
            heartAt -= dt;
            if (heartAt <= 0f) { heartAt += 60f / heartRate; if (heartAt < 0f) heartAt = 60f / heartRate; Beat(heartVolume); }
        }
        else heartAt = 0f;
        beat = Mathf.MoveTowards(beat, 0f, dt * 3.2f);
        if (breathRate > 0f)
        {
            breathAt -= dt;
            if (breathAt <= 0f)
            {
                breathIn = !breathIn;
                breathAt = 60f / breathRate * (breathIn ? 0.42f : 0.58f);
                Sound(EndingAudio.Breath(breathIn, UnityEngine.Random.Range(0, 3)), breathVolume, Mathf.Clamp(breathRate / 26f, 0.8f, 1.5f));
            }
        }
        else breathAt = 0f;
    }

    /// <summary>The operator's heart, once.</summary>
    protected void Beat(float volume, float speed = 1f)
    {
        Sound(OfficeAudio.Heartbeat(), volume, speed);
        beat = 1f;
    }

    // ---------------------------------------------------------------- each frame

    void Update()
    {
        var keyboard = Keyboard.current;
        if (over || keyboard == null) return;
        if (telling || replaying) Skipping(keyboard);
        Wind(keyboard);
        Counter();
    }

    /// <summary>
    /// The scene is left by holding Space, never by a key that was only hit: any key shows how, and the bar under it fills for as
    /// long as Space is down and runs back when it is let go.
    /// </summary>
    void Skipping(Keyboard keyboard)
    {
        if (keyboard.anyKey.wasPressedThisFrame && !keyboard.f1Key.wasPressedThisFrame) hintUntil = Time.unscaledTime + 3f;
        // Whoever came in with the key down has to let it go first.
        if (keyboard.spaceKey.wasPressedThisFrame) holding = true;
        if (!keyboard.spaceKey.isPressed) holding = false;
        held = Mathf.Clamp01(held + Time.unscaledDeltaTime / (holding ? HoldToSkip : -0.35f));
        if (held > 0f) hintUntil = Mathf.Max(hintUntil, Time.unscaledTime + 1f);
        if (held >= 1f)
        {
            if (telling) skipped = true;
            Resume();
        }
        bool shown = Time.unscaledTime < hintUntil;
        if (shown && hint.text.Length == 0)
        {
            hint.text = $"[{Loc.T("SPACE")}]  {Loc.T("HOLD TO SKIP")}";
            // As wide as what it says, whatever the language.
            float wide = Mathf.Min(700f, hint.GetPreferredValues(hint.text, Mathf.Infinity, Mathf.Infinity).x);
            heldBar.anchoredPosition = new Vector2(1856f - wide, heldBar.anchoredPosition.y);
            heldBar.sizeDelta = new Vector2(wide, heldBar.sizeDelta.y);
        }
        else if (!shown) hint.text = "";
        if (heldBar.gameObject.activeSelf != shown) heldBar.gameObject.SetActive(shown);
        hint.color = Color.Lerp(FacilityUi.Dim, FacilityUi.Green, held * 3f);
        heldFill.sizeDelta = new Vector2(heldBar.sizeDelta.x * held, heldFill.sizeDelta.y);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (over)
        {
            // The room is heard again under the report.
            world = Mathf.MoveTowards(world, 1f, Time.unscaledDeltaTime);
            GameSettings.Hush = world;
            return;
        }
        if (replaying) { Replay(); return; }
        if (telling) Film(dt);
        if (!onFile)
        {
            frame?.Invoke(shotTime, Mathf.Clamp01(shotTime / Mathf.Max(0.01f, shotLength)));
            shotBefore = shotTime;
            shotTime += dt;
        }
        Surroundings(Mathf.Lerp(0.14f, 1f, RoomLight));
        Hear(dt);
        if (captionUntil > 0f && Time.time > captionUntil) { caption.text = ""; captionUntil = 0f; }

        // A head is never quite still, less so the more there is to be afraid of.
        float t = Time.time, much = camera00 ? 0f : unsteady;
        var sway = new Vector3(Wander(t * 0.45f, 1f) * 0.9f + Wander(t * 7f, 4f) * 0.10f * much, Wander(t * 0.38f, 2f) * 0.9f + Wander(t * 6f, 5f) * 0.10f * much, Wander(t * 0.31f, 3f) * 0.6f) * much;
        var shift = new Vector3(Wander(t * 0.6f, 6f) * 0.004f, Mathf.Sin(t * 1.5f) * 0.004f, 0f) * much;
        var turn = Quaternion.Euler(pitch, yaw, roll) * Knocked(dt) * Quaternion.Euler(sway);
        var at = eye + turn * shift;
        own.transform.SetPositionAndRotation(at, turn);
        own.fieldOfView = fov - beat * 0.35f * much;
        body.See(at, turn);

        Shader.SetGlobalFloat(StainId, stain);
        Suffer();
        sight.SetFloat(LevelId, onFile ? 0f : level);
        sight.SetFloat(LidsId, Mathf.Max(lids, Blinking(dt)));
        sight.SetFloat(DryId, dry);
        sight.SetFloat(TunnelId, Mathf.Clamp01(tunnel + beat * 0.06f * Mathf.Clamp01(tunnel * 4f)));
        sight.SetFloat(FadeId, fade);
        sight.SetFloat(BlurId, blur);
        sight.SetFloat(DoubleId, twice);
        sight.SetFloat(RiseId, rise);
        sight.SetFloat(RotId, rot);
        sight.SetVector(RotAtId, rotAt);
        sight.SetFloat(VeilId, veil);
        sight.SetFloat(CctvId, camera00 ? 1f : 0f);
        sight.SetFloat(HeatId, camera00 && warmth ? 1f : 0f);
        sight.SetFloat(BreakId, tear);
        sight.SetFloat(WhiteId, white);
        sight.SetFloat(BlindId, blind);
        sight.SetFloat(AfterId, after);
        sight.SetFloat(AgeId, age);
        Wounds(dt);
        if (camera00) tear = Mathf.MoveTowards(tear, 0.02f, dt * 1.6f);
    }

    static float Wander(float x, float seed) => Mathf.PerlinNoise(x, seed * 13.7f) * 2f - 1f;

    static readonly int LevelId = Shader.PropertyToID("_Level"), LidsId = Shader.PropertyToID("_Lids"), DryId = Shader.PropertyToID("_Dry"), TunnelId = Shader.PropertyToID("_Tunnel"),
        FadeId = Shader.PropertyToID("_Fade"), BlurId = Shader.PropertyToID("_Blur"), DoubleId = Shader.PropertyToID("_Double"), RiseId = Shader.PropertyToID("_Rise"),
        RotId = Shader.PropertyToID("_Rot"), RotAtId = Shader.PropertyToID("_RotAt"), VeilId = Shader.PropertyToID("_Veil"), CctvId = Shader.PropertyToID("_Cctv"), HeatId = Shader.PropertyToID("_Heat"), BreakId = Shader.PropertyToID("_Break"),
        WhiteId = Shader.PropertyToID("_White"), BlindId = Shader.PropertyToID("_Blind"), AfterId = Shader.PropertyToID("_After"), AfterTexId = Shader.PropertyToID("_AfterTex"), AgeId = Shader.PropertyToID("_Age"), StainId = Shader.PropertyToID("_ArmStain");

    /// <summary>Whether the operator's own arms are drawn.</summary>
    protected void Hands(bool shown)
    {
        foreach (var r in handLook) if (r != null) r.forceRenderingOff = !shown;
    }

    /// <summary>From here the picture is a security camera's: where it hangs, what it looks at, and what is written on it.</summary>
    protected void Camera00(Vector3 from, Vector3 at, string text, float lens = 74f)
    {
        Clear();
        camera00 = true;
        Hands(false);
        eye = from;
        LookNow(at);
        fov = lens;
        tear = 1f;
        Label(text);
        Sound(AnomalyAudio.Static(), 0.22f);
    }

    /// <summary>No power: the lamps on the desk and the walls go out with the rest.</summary>
    protected void PowerCut()
    {
        ScreenOut = true;
        Controls(0f);
    }

    /// <summary>How bright the lights in the controls are, all of them: 0 without power.</summary>
    protected static void Controls(float bright)
    {
        foreach (var glow in FindObjectsByType<ControlGlow>(FindObjectsSortMode.None)) glow.Held = bright;
    }

    /// <summary>The same, framed on two things: as close as it can be with both of them in the picture.</summary>
    protected void Camera00(Vector3 from, Vector3 a, Vector3 b, string text)
    {
        var aim = ((a - from).normalized + (b - from).normalized).normalized;
        Camera00(from, from + aim, text, Mathf.Clamp(Vector3.Angle(a - from, b - from) * 0.62f + 30f, 38f, 74f));
    }

    /// <summary>What the camera prints in the corner of its picture, given in English.</summary>
    protected void Label(string text) => label.text = Loc.T(text);

    // ---------------------------------------------------------------- the file on it: the game over screen

    /// <summary>One line, smaller if it is too long for the page.</summary>
    static void Fit(TextMeshProUGUI line, float room)
    {
        float wide = line.GetPreferredValues(line.text, Mathf.Infinity, Mathf.Infinity).x;
        if (wide > room) line.fontSize *= room / wide;
    }

    IEnumerator Filing()
    {
        Quiet();
        World(0f, 20f);
        Muffle(0f);
        onFile = true;
        camera00 = false;
        image.enabled = false;
        caption.text = label.text = hint.text = "";
        heldBar.gameObject.SetActive(false);
        Hands(false);
        foreach (Transform t in stage) t.gameObject.SetActive(false);
        tape.Deaf();
        yield return new WaitForSeconds(0.9f);

        var (number, verdict, lines) = File;
        var root = FacilityUi.Panel(canvas, "File", 360, 0, 1200, 1080, new Color(0f, 0f, 0f, 0f), false);
        TextMeshProUGUI Line(float y, float size, Color colour, float height = 60f)
        {
            var text = FacilityUi.Text(root, "Line", 0, y, 1200, height, size, TextAlignmentOptions.TopLeft);
            text.color = colour;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }
        var head = Line(212, 30, FacilityUi.Dim);
        var title = Line(252, 96, FacilityUi.Red, 120f);
        FacilityUi.Rule(root, 0, 372, 1200);
        var under = Line(392, 34, FacilityUi.Amber);
        var text = Line(456, 36, FacilityUi.Green, 420f);
        text.lineSpacing = 6f;
        var foot = Line(900, 30, FacilityUi.Dim);
        var scan = FacilityUi.ScanlineOverlay(canvas, 0.4f);
        filed = new[] { root.gameObject, scan.gameObject };
        // The scene can be gone back to from here as well.
        var again = FacilityUi.Panel(root, "Again", 0, 900, 1200, 36, Color.clear, false);
        float wide = Words(again, Key(again, Words(again, 0f, "[", 30f), Vector2.left, 30f), $"]  {Loc.T("SEE IT AGAIN")}", 30f);
        again.anchoredPosition = new Vector2(1200f - wide, again.anchoredPosition.y);
        again.gameObject.SetActive(false);

        head.text = $"{Loc.T("<b>SCP</b> FOUNDATION")}  //  {Loc.F("INCIDENT {0}", number)}  //  {Loc.T(experiment.ChamberName)}";
        Fit(head, 1200f);
        Sound(OfficeAudio.Switch(), 0.5f);
        yield return new WaitForSeconds(0.45f);
        title.text = Loc.T("CONTAINMENT LOST");
        Fit(title, 1200f);
        Sound(AnomalyAudio.Clunk(), 0.55f, 0.7f);
        yield return new WaitForSeconds(0.7f);
        under.text = $"{Loc.T("OPERATOR ON DUTY")}{Loc.Colon} <color={FacilityUi.RedHex}>{Loc.T(verdict)}</color>";
        Fit(under, 1200f);
        Sound(OfficeAudio.Switch(), 0.4f);
        yield return new WaitForSeconds(0.5f);

        // Typed out, a line at a time; a key finishes it, and another goes on to the report.
        var all = string.Join("\n", System.Array.ConvertAll(lines, Loc.T));
        text.text = all;
        text.maxVisibleCharacters = 0;
        float shown = 0f, since = 0f, tick = 0f;
        while (true)
        {
            if (replaying) { yield return null; continue; }
            FacilityUi.ScrollScanlines(scan);
            float dt = Time.unscaledDeltaTime;
            bool done = shown >= all.Length;
            if (!done)
            {
                shown += dt * 62f;
                tick -= dt;
                if (tick <= 0f) { tick = 0.055f; Sound(AnomalyAudio.Click(), 0.10f, UnityEngine.Random.Range(1.3f, 1.6f)); }
                text.maxVisibleCharacters = Mathf.FloorToInt(shown);
            }
            else since += dt;
            foot.text = since > 0.6f ? $"[{Loc.T("SPACE")}]  {Loc.T("RUN REPORT")}{FacilityUi.Caret}" : "";
            if (since > 0.6f && tape.Count > 0) again.gameObject.SetActive(true);
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            bool go = keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
                || mouse != null && mouse.leftButton.wasPressedThisFrame && !FacilityUi.PointerCaptured(mouse.position.ReadValue());
            if (go && !done) { shown = all.Length; text.maxVisibleCharacters = all.Length; }
            else if (go || since > 60f) break;
            yield return null;
        }
        foreach (var part in filed) Destroy(part);
        filed = null;
    }
}
