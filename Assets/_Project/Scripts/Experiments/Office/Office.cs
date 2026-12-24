using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The control room and the halls round it, as the scene builder laid them out (OfficeLayouts): its
/// lamps, its two doors, its windows, the experiment room far down the hall, the places something
/// can stand out there, and where the room's own effects belong (the wall that takes the shadow, the
/// walls that can be struck). Each experiment has its own layout; everything that haunts the room
/// (HallStalker, OfficeAmbience, ControlRoomAnomalyFx) reads it from here.
/// </summary>
[DefaultExecutionOrder(-600)]
public class Office : MonoBehaviour
{
    public static Office Current { get; private set; }

    public enum Place { Far, Hall, Glass, Door, Behind }

    /// <summary>Somewhere the subject can be found standing.</summary>
    [Serializable]
    public class Spot
    {
        public Place place;
        public Vector3 point;
        [Tooltip("The hall lamp over it, the window and the door it is at; -1 for none.")]
        public int lamp = -1, pane = -1, door = -1;
        [Tooltip("It can walk here from the spot before in a straight line; otherwise it is only ever suddenly here.")]
        public bool walk = true;
        [Tooltip("The height of a ceiling something can hang from here, or 0.")]
        public float ceiling;
    }

    /// <summary>A way in, from the far end of a hall to a door.</summary>
    [Serializable]
    public class Route
    {
        public string name;
        public Spot[] spots;
    }

    /// <summary>Something loose that is never quite where it was: moved while nobody looks.</summary>
    [Serializable]
    public class Loose
    {
        public Transform thing;
        public Vector3 shift;
        public float turn;
    }

    [SerializeField] string layoutName = "CONTROL ROOM";
    [SerializeField] HallLamp[] lamps = new HallLamp[0];
    [SerializeField] OfficeDoor[] doors = new OfficeDoor[0];
    [SerializeField] OfficeGlass[] panes = new OfficeGlass[0];
    [SerializeField] ChamberWindow chamber;
    [SerializeField] Route[] routes = new Route[0];
    [Tooltip("Right behind the seat, and which way lies the wall behind it.")]
    [SerializeField] Vector3 behind = new Vector3(0.15f, 0f, -1.5f);
    [Tooltip("The room's floor, corner by corner (x and z).")]
    [SerializeField] Vector2[] floor = new Vector2[0];
    [SerializeField] StepControl breaker;
    [SerializeField] ControlGlow trippedLamp;
    [SerializeField] Loose[] loose = new Loose[0];
    [SerializeField] Transform fan;
    [Tooltip("Lights in the room that come through the windows, following the hall lamps nearest them.")]
    [SerializeField] Light[] spills = new Light[0];
    [SerializeField] int[] spillLamps = new int[0];
    [Tooltip("What shiny things in here reflect.")]
    [SerializeField] ReflectionProbe reflections;

    [Header("Where the room's effects belong")]
    [Tooltip("The wall the subject's shadow falls on: a point at its foot, along it, and out of it into the room.")]
    [SerializeField] Vector3 wallFoot = new Vector3(0f, 0f, 1.75f);
    [SerializeField] Vector3 wallAlong = Vector3.right;
    [SerializeField] Vector3 wallOut = Vector3.back;
    [Tooltip("The part of it the shadow falls on: along from, to, up from, to (metres).")]
    [SerializeField] Vector4 wallArea = new Vector4(-1f, 1f, 0.4f, 2.4f);
    [Tooltip("Places on the room's walls and ceiling that something can hit from the other side.")]
    [SerializeField] Vector3[] strikes = new Vector3[0];
    [Tooltip("Where the countermeasure station is, for the terminal: 'behind your seat'.")]
    [SerializeField] string panelPlace = "behind you";

    public string LayoutName => layoutName;
    public HallLamp[] Lamps => lamps;
    public OfficeDoor[] Doors => doors;
    public OfficeGlass[] Panes => panes;
    public ChamberWindow Chamber => chamber;
    public Route[] Routes => routes;
    public Vector3 Behind => behind;
    public Vector2[] Floor => floor;
    public StepControl Breaker => breaker;
    public Loose[] LooseThings => loose;
    public Transform Fan => fan;
    public Vector3 WallFoot => wallFoot;
    public Vector3 WallAlong => wallAlong;
    public Vector3 WallOut => wallOut;
    public Vector4 WallArea => wallArea;
    public Vector3[] Strikes => strikes;
    public string PanelPlace => panelPlace;

    /// <summary>The hall circuit is out, all of it.</summary>
    public bool HallsDark { get; private set; }
    public event Action<bool> HallsChanged;

    float[] spillLevels;
    /// <summary>When the picture that shiny things reflect has to be taken anew; 0 if the one there is will do.</summary>
    float reflectAt;
    float mirrored, roomLit = 1f, staleness = 1f;
    bool taken, haunted;
    readonly List<Renderer> unseen = new List<Renderer>();

    public void Configure(string title, HallLamp[] hallLamps, OfficeDoor[] shutters, OfficeGlass[] windows, ChamberWindow room, Route[] ways,
        Vector3 behindSeat, Loose[] things, Transform deskFan, Light[] throughWindows, int[] followed, ReflectionProbe mirrored)
    {
        layoutName = title; lamps = hallLamps; doors = shutters; panes = windows; chamber = room; routes = ways;
        behind = behindSeat; loose = things; fan = deskFan; spills = throughWindows; spillLamps = followed; reflections = mirrored;
    }

    public void ConfigureEffects(Vector3 foot, Vector3 along, Vector3 outward, Vector4 area, Vector3[] hits, string panel)
    {
        wallFoot = foot; wallAlong = along; wallOut = outward; wallArea = area; strikes = hits; panelPlace = panel;
    }

    public void ConfigureFloor(Vector2[] plan) => floor = plan;

    /// <summary>Whether a point of the floor is in the room, at least this far from its walls.</summary>
    public bool Inside(Vector2 p, float margin = 0f)
    {
        bool inside = false;
        for (int i = 0, j = floor.Length - 1; i < floor.Length; j = i++)
        {
            Vector2 a = floor[j], b = floor[i];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            if (margin <= 0f) continue;
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            if ((a + ab * t - p).sqrMagnitude < margin * margin) return false;
        }
        return inside;
    }

    public void ConfigureBreaker(StepControl knife, ControlGlow tripped)
    {
        breaker = knife; trippedLamp = tripped;
    }

    void Awake()
    {
        Current = this;
        spillLevels = Array.ConvertAll(spills, l => l != null ? l.intensity : 0f);
        if (reflections != null) mirrored = reflections.intensity;
    }

    void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (breaker != null) breaker.Changed -= OnBreaker;
    }

    void Start()
    {
        if (breaker != null)
        {
            breaker.Changed += OnBreaker;
            // Its two pilot lamps: green with the halls lit, red and beating once they have tripped.
            breaker.LitBy(() => HallsDark ? 0.03f : GlowSignal.On);
        }
        if (trippedLamp != null) trippedLamp.Source = () => !HallsDark ? 0.05f : Time.time * 1.5f % 1f < 0.6f ? 1.3f : 0.15f;
        // The lamps burn steadily for the first moments of a room.
        reflectAt = Time.time + 0.001f;
    }

    void OnBreaker(int position)
    {
        if (position > 0) RestoreHalls();
        else TripHalls(false);
    }

    /// <summary>The hall lamps go out one after another, and the breaker drops.</summary>
    public void TripHalls(bool dropBreaker = true)
    {
        if (HallsDark) return;
        HallsDark = true;
        StartCoroutine(TripInTurn());
        if (dropBreaker && breaker != null)
        {
            breaker.SetIndex(0, false);
            OfficeAmbience.At(breaker.transform.position, OfficeAudio.Latch(), 0.8f);
        }
        reflectAt = Time.time + 0.18f * lamps.Length + 0.3f;
        HallsChanged?.Invoke(true);
    }

    System.Collections.IEnumerator TripInTurn()
    {
        // The far ones first: the dark comes up the hall.
        var order = (HallLamp[])lamps.Clone();
        var seat = transform.position;
        Array.Sort(order, (a, b) => (b.Point - seat).sqrMagnitude.CompareTo((a.Point - seat).sqrMagnitude));
        foreach (var lamp in order)
        {
            if (!HallsDark) yield break;
            lamp.Trip();
            yield return new WaitForSeconds(0.16f);
        }
    }

    /// <summary>The breaker thrown: the near lamps strike first, then the rest.</summary>
    public void RestoreHalls()
    {
        bool were = HallsDark;
        HallsDark = false;
        float delay = 0.1f;
        foreach (var lamp in lamps)
        {
            lamp.Restore(delay);
            delay += UnityEngine.Random.Range(0.08f, 0.3f);
        }
        if (breaker != null && breaker.Index == 0) breaker.SetIndex(1, false);
        reflectAt = Time.time + delay + 1.5f;
        if (were) HallsChanged?.Invoke(false);
    }

    /// <summary>Wear and stutter in every lamp at once.</summary>
    public void FlickerHalls(float seconds, float strength)
    {
        foreach (var lamp in lamps) lamp.Flicker(seconds * UnityEngine.Random.Range(0.6f, 1.2f), strength);
    }

    // ---------------------------------------------------------------- what shines in here

    /// <summary>
    /// How much of the room's own light is left (1: all of it), and whether something has got into it. What shines sinks
    /// with the lamps, and no picture of the room is taken while it isn't itself.
    /// </summary>
    public void RoomIs(float lit, bool disturbed)
    {
        roomLit = lit;
        haunted = disturbed;
    }

    void Reflect()
    {
        if (reflections == null) return;
        bool due = reflectAt > 0f && Time.time >= reflectAt;
        // The first one at once, or it would be a blue sky until then. Later ones wait for a quiet moment.
        if (due && (!taken || !haunted && !HallStalker.InRoom.HasValue && (LampsSteady() || Time.time > reflectAt + 4f)))
        {
            reflections.timeSlicingMode = taken ? ReflectionProbeTimeSlicingMode.IndividualFaces : ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            reflections.RenderProbe();
            reflectAt = 0f;
            taken = true;
            due = false;
        }
        // The halls have gone dark and it still shows them lit.
        staleness = Mathf.MoveTowards(staleness, due && HallsDark ? 0.55f : 1f, Time.deltaTime * 1.5f);
        // The monitor and the halls are in it too, so it never goes out with the lamps.
        float amount = mirrored * Mathf.Lerp(0.14f, 1f, Mathf.Clamp01(roomLit)) * staleness;
        if (Mathf.Abs(reflections.intensity - amount) > 0.004f) reflections.intensity = amount;
    }

    /// <summary>None of those that are on is in the middle of a stutter.</summary>
    bool LampsSteady()
    {
        foreach (var lamp in lamps) if (lamp != null && !lamp.Tripped && lamp.Level < 0.75f) return false;
        return true;
    }

    /// <summary>What hangs before the operator's eyes (every effect that covers the view) would cover the probe's too.</summary>
    void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType != CameraType.Reflection) return;
        foreach (var eye in Camera.allCameras)
        {
            if (eye.targetTexture != null) continue;
            foreach (var r in eye.GetComponentsInChildren<Renderer>())
            {
                if (r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                unseen.Add(r);
            }
        }
    }

    void AfterCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType != CameraType.Reflection) return;
        foreach (var r in unseen) if (r != null) r.forceRenderingOff = false;
        unseen.Clear();
    }

    void LateUpdate()
    {
        Reflect();
        for (int i = 0; i < spills.Length; i++)
        {
            if (spills[i] == null) continue;
            var lamp = i < spillLamps.Length && spillLamps[i] >= 0 && spillLamps[i] < lamps.Length ? lamps[spillLamps[i]] : null;
            if (lamp == null) continue;
            spills[i].intensity = spillLevels[i] * lamp.Level;
            spills[i].enabled = lamp.Level > 0.01f;
        }
    }
}
