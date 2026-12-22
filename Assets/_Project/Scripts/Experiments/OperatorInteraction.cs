using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The operator in a swivel chair. The head follows the mouse a little; past the edge of the screen
/// (or with A and D, or dragging with the right button) the chair turns, all the way round, and the
/// view tips up to the ceiling. S swings round to look behind, W comes back to the desk, Q and E lean
/// out to see past something, C ducks. Whatever control is under the cursor is highlighted and named,
/// and worked by hand: hold the left button to grab it (buttons go down while held) and move the
/// mouse to drag it (sliders slide, levers throw, knobs turn); the scroll wheel steps it. A control
/// out of arm's reach has to be stretched for: the chair rolls towards it while the button is held,
/// and the hand gets there a moment later.
/// Away from a control the scroll wheel zooms the view in and out, keeping what is under the cursor there.
/// Space or the middle button leans in to the monitor so the terminal can be read, and back.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OperatorInteraction : MonoBehaviour
{
    [SerializeField] float maxDistance = 3.6f;
    [Tooltip("Shows the name and value of the control under the cursor.")]
    [SerializeField] TMP_Text hoverLabel;
    [Tooltip("How far the head turns (degrees) when the cursor reaches the left or right edge, and the top edge.")]
    [SerializeField] Vector2 lookRange = new Vector2(7f, 3f);
    [Tooltip("How far the head tilts down (degrees) when the cursor reaches the bottom edge: the seat view frames " +
             "the monitor, and the front row of controls comes into view as the cursor goes down to the desk.")]
    [SerializeField] float lookDown = 10f;
    [SerializeField] float lookSpeed = 3f;

    [Header("Turning round")]
    [Tooltip("How far across the screen (0 to 1) the cursor goes before the chair starts to turn.")]
    [SerializeField, Range(0.5f, 1f)] float edgeZone = 0.86f;
    [Tooltip("Degrees per second at the very edge of the screen, and with the keys.")]
    [SerializeField] float edgeTurn = 105f;
    [SerializeField] float keyTurn = 130f;
    [Tooltip("Degrees per pixel dragged with the right button.")]
    [SerializeField] float dragTurn = 0.16f;
    [Tooltip("How far the view tips up and down (degrees).")]
    [SerializeField] Vector2 pitchLimits = new Vector2(62f, 48f);
    [Tooltip("Within this many degrees of the desk the chair settles back square on to it.")]
    [SerializeField] float deskPull = 13f;
    [Tooltip("How far the head leans out to the side, and down when ducking (metres).")]
    [SerializeField] Vector2 leanOut = new Vector2(0.46f, 0.5f);

    [Header("Reaching")]
    [Tooltip("Controls further than this from the head (metres) have to be stretched for.")]
    [SerializeField] float armsReach = 1.18f;
    [Tooltip("How fast the chair rolls towards one (metres per second).")]
    [SerializeField] float stretchSpeed = 2.6f;
    [Tooltip("What hides a control behind it: the walls, the desk, the monitor.")]
    [SerializeField] Collider[] blockers;

    [Header("The monitor")]
    [Tooltip("The terminal screen to lean in to.")]
    [SerializeField] Transform monitorScreen;
    [Tooltip("How much of the view's height the screen fills when leaning in.")]
    [SerializeField] float monitorFill = 0.94f;
    [Tooltip("Scrolling the wheel away from a control zooms the view in and out.")]
    [SerializeField] bool scrollZoom = true;
    [Tooltip("The closest zoom, as a magnification of the unzoomed view. The view never zooms out past it, " +
             "so the body and the edges of the room stay out of sight.")]
    [SerializeField] float maxZoom = 3f;
    [Tooltip("How much one notch of the wheel magnifies the view.")]
    [SerializeField] float zoomStep = 1.2f;

    Camera cam;
    float baseFov;
    float zoom = 1f;
    Quaternion restRotation;
    Vector3 restPosition;
    bool leaning;
    bool locked;
    // The head's pose before any shake, smoothed towards where it looks; the shake goes on top.
    Vector3 posePosition;
    Quaternion poseRotation;
    Vector3 shakeOffset, shakeEuler;
    PanelControl hovered;
    PanelControl grabbed;
    PanelControl stretching;
    Quaternion heldTurn = Quaternion.identity;
    // Where the chair is turned to (degrees from the desk, up from level), and where it has got to.
    float yawGoal, pitchGoal, yawNow, pitchNow;
    float leanGoal, leanNow, duckNow;
    Vector3 reach;
    float stretchTime;
    float startle, fear;
    bool dragging;
    System.Collections.Generic.HashSet<Collider> solid;
    AudioSource audioSource;
    AudioClip clickClip;
    readonly RaycastHit[] hits = new RaycastHit[64];

    /// <summary>The control under the cursor, or the one held.</summary>
    public PanelControl Hovered => hovered;
    /// <summary>The control held by the left button, if any.</summary>
    public PanelControl Grabbed => grabbed;
    public bool Leaning => leaning;
    public bool Locked => locked;
    /// <summary>How far the chair is turned from the desk, -180 to 180 degrees.</summary>
    public float Turned => Mathf.DeltaAngle(0f, yawNow);
    /// <summary>The control the operator is stretching for, out of arm's reach.</summary>
    public PanelControl Stretching => stretching;

    /// <summary>What the operator can feel is near, 0 to 1: the breathing quickens with it.</summary>
    public float Fear { set => fear = Mathf.Clamp01(value); }

    /// <summary>A start: the head jerks and the breath catches.</summary>
    public void Startle(float amount) => startle = Mathf.Max(startle, amount);

    public void ConfigureBlockers(Collider[] solids) => blockers = solids;

    /// <summary>Turns the chair to face a point in the room (tests, and things that take the operator's attention).</summary>
    public void TurnTo(Vector3 point, bool atOnce = false)
    {
        // The chair turns about the upright; the desk's own downward tilt comes off the pitch.
        var home = HomeRotation * Vector3.forward;
        var to = point - HomePosition;
        yawGoal = Vector3.SignedAngle(Vector3.ProjectOnPlane(home, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
        float rise = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) - Mathf.Asin(Mathf.Clamp(home.normalized.y, -1f, 1f));
        pitchGoal = Mathf.Clamp(rise * Mathf.Rad2Deg, -pitchLimits.y, pitchLimits.x);
        if (atOnce) { yawNow = yawGoal; pitchNow = pitchGoal; }
    }

    /// <summary>Shakes, sways and rolls the view (an interference in the room): an offset in metres and a turn in degrees, set every frame.</summary>
    public void SetShake(Vector3 offset, Vector3 euler)
    {
        shakeOffset = offset;
        shakeEuler = euler;
    }

    /// <summary>
    /// Takes the operator's hands off the desk and pulls them in to the monitor (containment lost):
    /// nothing can be grabbed, and the view stays on the screen.
    /// </summary>
    public void Lock(bool on)
    {
        locked = on;
        if (!on) return;
        if (grabbed != null) { grabbed.Release(); grabbed = null; }
        stretching = null;
        if (hovered != null) { hovered.SetHover(false); hovered = null; }
        FaceDesk();
        if (monitorScreen != null) leaning = true;
        zoom = 1f;
        if (hoverLabel != null) hoverLabel.text = "";
    }

    /// <summary>The seat facing the desk: where the head rests, in world space, before anything turns it.</summary>
    public Vector3 HomePosition => transform.parent != null ? transform.parent.TransformPoint(restPosition) : restPosition;
    public Quaternion HomeRotation => transform.parent != null ? transform.parent.rotation * restRotation : restRotation;

    /// <summary>The seat as the chair is turned and rolled now: the body sits here.</summary>
    public Vector3 SeatPosition
    {
        get
        {
            var p = Chair(yawNow) + reach;
            return transform.parent != null ? transform.parent.TransformPoint(p) : p;
        }
    }
    public Quaternion SeatRotation
    {
        get
        {
            var r = Quaternion.Euler(0f, yawNow, 0f) * restRotation;
            return transform.parent != null ? transform.parent.rotation * r : r;
        }
    }

    /// <summary>The head swings round the chair's post, a little behind it.</summary>
    Vector3 Chair(float yaw) => restPosition + PostOffset - Quaternion.Euler(0f, yaw, 0f) * PostOffset;
    static readonly Vector3 PostOffset = new Vector3(0f, 0f, -0.12f);

    void FaceDesk()
    {
        // The short way round.
        float turns = Mathf.Round(yawNow / 360f) * 360f;
        yawNow -= turns;
        yawGoal = pitchGoal = 0f;
    }

    void Awake()
    {
        cam = GetComponent<Camera>();
        baseFov = cam.fieldOfView;
        restRotation = transform.localRotation;
        restPosition = transform.localPosition;
        // The sounds of the controls come from where the hand is.
        audioSource = new GameObject("Audio_Hands").AddComponent<AudioSource>();
        audioSource.transform.SetParent(transform.parent, false);
        audioSource.playOnAwake = false;
        audioSource.volume = 0.7f;
        audioSource.spatialBlend = 0.75f;
        audioSource.spread = 40f;
        audioSource.minDistance = 0.8f;
        audioSource.maxDistance = 8f;
        audioSource.dopplerLevel = 0f;
        clickClip = MakeClick();
        PanelControl.Feedback = PlayTouch;
        if (hoverLabel != null) hoverLabel.text = "";
        posePosition = restPosition;
        poseRotation = restRotation;
        solid = new System.Collections.Generic.HashSet<Collider>(blockers ?? new Collider[0]);
    }

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var pointer = mouse.position.ReadValue();
        // A pause menu, the run report or the override panel under the pointer has the mouse.
        // Locked (containment lost), the hands are off the desk as well.
        bool captured = FacilityUi.PointerCaptured(pointer) || locked;

        var keyboard = Keyboard.current;
        if (!locked && !FacilityUi.ModalOpen && monitorScreen != null && (mouse.middleButton.wasPressedThisFrame || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)))
        {
            leaning = !leaning;
            zoom = 1f; // the desk and the monitor each start unzoomed
            FaceDesk();
        }

        var n = new Vector2(pointer.x / Mathf.Max(1, Screen.width), pointer.y / Mathf.Max(1, Screen.height)) * 2f - Vector2.one;
        float dt = Time.deltaTime;
        Turn(mouse, keyboard, n, captured, dt);

        // Head turns towards the cursor near the screen edges, much less when leaning in.
        n = Vector2.ClampMagnitude(n, 1.4f);
        float follow = leaning ? 0.2f : 1f;
        float pitch = n.y * (n.y < 0f ? lookDown : lookRange.y) * follow;
        float yaw = n.x * lookRange.x * follow;
        float fov = ZoomedFov(zoom);
        // While a control is held the head stays put, so the control stays under the hand.
        var turn = locked ? Quaternion.identity : grabbed != null || stretching != null || dragging || captured ? heldTurn : LookTurn(n, pitch, yaw, fov);
        heldTurn = turn;

        float k = 1f - Mathf.Exp(-lookSpeed * (locked ? 3f : 1.6f) * dt);
        float quick = 1f - Mathf.Exp(-9f * dt);
        yawNow = Mathf.Lerp(yawNow, yawGoal, quick);
        pitchNow = Mathf.Lerp(pitchNow, pitchGoal, quick);
        leanNow = Mathf.Lerp(leanNow, leanGoal, 1f - Mathf.Exp(-7f * dt));

        var swivel = Quaternion.Euler(0f, yawNow, 0f);
        var position = Chair(yawNow) + swivel * new Vector3(leanNow * leanOut.x, -Mathf.Abs(leanNow) * 0.07f - duckNow * leanOut.y, duckNow * 0.16f);
        var rotation = swivel * restRotation * Quaternion.Euler(-pitchNow, 0f, -leanNow * 8f);
        // The chair's own turning is already smooth: only the lean in to the monitor and back is eased here.
        monitorNow = Mathf.Lerp(monitorNow, leaning ? 1f : 0f, k);
        if (monitorNow > 0.001f)
        {
            MonitorPose(out var closePosition, out var closeRotation);
            position = Vector3.Lerp(position, closePosition, monitorNow);
            rotation = Quaternion.Slerp(rotation, closeRotation, monitorNow);
        }
        turnNow = Quaternion.Slerp(turnNow, turn, k);
        posePosition = position + reach;
        poseRotation = rotation * turnNow;

        // Breathing: hardly there at rest, quick and shallow when something is near.
        breath += dt * Mathf.Lerp(1.5f, 4.4f, fear);
        float chestRise = Mathf.Sin(breath) * Mathf.Lerp(0.0028f, 0.0055f, fear) * (1f - 0.7f * monitorNow);
        startle = Mathf.MoveTowards(startle * Mathf.Exp(-3.2f * dt), 0f, dt * 0.05f);
        float jerk = Mathf.PerlinNoise(Time.time * 31f, 3f) - 0.5f;
        // The offset is in the head's own axes; its local rotation takes it to the parent's.
        transform.localPosition = posePosition + Vector3.up * chestRise + poseRotation * (shakeOffset + new Vector3(jerk * 0.02f, 0f, -0.05f) * startle);
        transform.localRotation = poseRotation * Quaternion.Euler(shakeEuler + new Vector3(chestRise * 45f + jerk * 3.5f * startle, (Mathf.PerlinNoise(3f, Time.time * 27f) - 0.5f) * 3f * startle, 0f));
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov * (1f - 0.05f * startle), k);

        Stretch(mouse, pointer, dt);

        // A held control keeps the hand until the button comes up, wherever the pointer goes.
        if (grabbed != null)
        {
            if (mouse.leftButton.isPressed) grabbed.Hold(cam, pointer);
            else { grabbed.Release(); grabbed = null; }
        }

        if (captured && grabbed != null) { grabbed.Release(); grabbed = null; }
        if (captured) stretching = null;
        var control = grabbed != null ? grabbed : stretching != null ? stretching : captured || dragging ? null : ControlUnder(pointer);
        if (control != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = control;
            if (hovered != null) hovered.SetHover(true);
        }

        if (grabbed == null && stretching == null && !captured)
        {
            if (hovered != null && mouse.leftButton.wasPressedThisFrame)
            {
                if (Vector3.Distance(transform.position, hovered.HandPoint) > armsReach && !leaning)
                {
                    stretching = hovered;
                    stretchTime = 0f;
                }
                else
                {
                    grabbed = hovered;
                    grabbed.Grab(cam, pointer);
                }
            }
            else
            {
                // The wheel steps the control under the cursor; anywhere else it zooms.
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    int direction = scroll > 0 ? 1 : -1;
                    // Not from across the room: a control out of reach has to be taken hold of.
                    if (hovered != null && hovered.AcceptsScroll && Vector3.Distance(transform.position, hovered.HandPoint) <= armsReach + 0.15f)
                    {
                        hovered.Interact(direction);
                    }
                    else if (scrollZoom)
                        zoom = Mathf.Clamp(zoom * Mathf.Pow(zoomStep, direction), 1f, Mathf.Max(1f, maxZoom));
                }
            }
        }

        if (hoverLabel != null)
        {
            string text = "";
            if (hovered != null)
            {
                bool far = stretching != null || Vector3.Distance(transform.position, hovered.HandPoint) > armsReach;
                string gesture = grabbed == null ? $"  <color={TerminalScreen.Dim}>[{(stretching != null ? "REACHING" : far && !leaning ? "HOLD TO REACH" : hovered.Action)}]</color>" : "";
                text = $"<mark=#040A06D8 padding=\"10,10,4,4\">{hovered.Caption}{gesture}</mark>";
            }
            hoverLabel.text = text;
            hoverLabel.rectTransform.position = pointer + new Vector2(18f, -14f);
        }
    }

    /// <summary>
    /// The chair: turned by the cursor at the screen's edge, the keys or a right-button drag. It
    /// settles square on to the desk when it is nearly there, and otherwise stays where it is put.
    /// </summary>
    void Turn(Mouse mouse, Keyboard keyboard, Vector2 n, bool captured, float dt)
    {
        bool busy = grabbed != null || stretching != null;
        dragging = !captured && !leaning && !busy && mouse.rightButton.isPressed;
        bool ducking = false;
        float lean = 0f, turn = 0f, tip = 0f;
        if (!captured && !leaning && !locked && !FacilityUi.ModalOpen)
        {
            if (keyboard != null)
            {
                if (keyboard.qKey.isPressed) lean -= 1f;
                if (keyboard.eKey.isPressed) lean += 1f;
                ducking = keyboard.cKey.isPressed || keyboard.leftCtrlKey.isPressed;
                if (!busy)
                {
                    if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) turn -= keyTurn;
                    if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) turn += keyTurn;
                    if (keyboard.upArrowKey.isPressed) tip += keyTurn * 0.6f;
                    if (keyboard.downArrowKey.isPressed) tip -= keyTurn * 0.6f;
                    // Round to whatever is behind: the way it is already turned, or over the right shoulder.
                    if (keyboard.sKey.wasPressedThisFrame) { yawGoal += Turned < -5f ? -180f - Turned : 180f - Turned; pitchGoal = 0f; }
                    if (keyboard.wKey.wasPressedThisFrame) FaceDesk();
                }
            }
            if (dragging)
            {
                var d = mouse.delta.ReadValue();
                yawGoal += d.x * dragTurn;
                pitchGoal += d.y * dragTurn;
            }
            else if (!busy && Application.isFocused && Mathf.Abs(n.x) <= 1.02f && Mathf.Abs(n.y) <= 1.02f)
            {
                float side = Mathf.InverseLerp(edgeZone, 0.995f, Mathf.Abs(n.x));
                turn += Mathf.Sign(n.x) * side * side * edgeTurn / Mathf.Sqrt(zoom);
                // Up to the ceiling at the top edge; down to the floor at the bottom one once turned from the desk
                // (at the desk the head already tilts down to the front row there).
                float top = Mathf.InverseLerp(0.93f, 1f, n.y), bottom = Mathf.InverseLerp(0.93f, 1f, -n.y);
                tip += top * edgeTurn * 0.55f;
                if (Mathf.Abs(Turned) > 35f || pitchGoal > 0f) tip -= bottom * edgeTurn * 0.6f;
                // Looking back down at the desk brings the head level again.
                if (tip == 0f && hovered == null && Mathf.Abs(pitchGoal) > 0.01f && n.y * Mathf.Sign(pitchGoal) < -0.2f)
                    pitchGoal = Mathf.MoveTowards(pitchGoal, 0f, 38f * dt);
            }
            yawGoal += turn * dt;
            pitchGoal = Mathf.Clamp(pitchGoal + tip * dt, -pitchLimits.y, pitchLimits.x);
            float off = Mathf.DeltaAngle(0f, yawGoal);
            if (turn == 0f && !dragging && !busy && Mathf.Abs(off) < deskPull) yawGoal = Mathf.MoveTowards(yawGoal, yawGoal - off, 16f * dt);
        }
        leanGoal = lean;
        duckNow = Mathf.Lerp(duckNow, ducking ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
    }

    /// <summary>
    /// Stretching for a control out of arm's reach: while the button is held the chair rolls towards
    /// it, and the hand takes hold once it is near enough. Let go, and the chair rolls back.
    /// </summary>
    void Stretch(Mouse mouse, Vector2 pointer, float dt)
    {
        if (stretching != null)
        {
            if (!mouse.leftButton.isPressed || locked) stretching = null;
            else
            {
                stretchTime += dt;
                var to = stretching.HandPoint - transform.position;
                float distance = to.magnitude;
                if (distance < armsReach * 0.86f || stretchTime > 1.6f)
                {
                    grabbed = stretching;
                    stretching = null;
                    grabbed.Grab(cam, pointer);
                    return;
                }
                to.y = Mathf.Clamp(to.y, -0.35f, 0.15f);
                var step = to.normalized * Mathf.Min(distance, stretchSpeed * Mathf.Clamp01(0.25f + stretchTime * 4f) * dt);
                reach += transform.parent != null ? transform.parent.InverseTransformVector(step) : step;
                return;
            }
        }
        if (grabbed == null) reach = Vector3.MoveTowards(reach, Vector3.zero, stretchSpeed * 0.8f * dt);
    }

    float monitorNow, breath;
    Quaternion turnNow = Quaternion.identity;

    void OnDisable()
    {
        if (grabbed != null) { grabbed.Release(); grabbed = null; }
        if (PanelControl.Feedback == (System.Action<PanelControl, ControlTouch, float>)PlayTouch) PanelControl.Feedback = null;
    }

    void PlayTouch(PanelControl control, ControlTouch touch, float along)
    {
        var (clip, volume) = ControlSounds.For(control.Voice, touch);
        if (clip == null)
        {
            // Nothing recorded for it: a plain click, unless this touch is meant to be silent.
            if (volume <= 0f) return;
            clip = clickClip;
        }
        audioSource.transform.position = control.HandPoint;
        // No two alike, and a little higher the further along it is.
        audioSource.pitch = (0.94f + 0.12f * along) * Random.Range(0.97f, 1.03f);
        audioSource.PlayOneShot(clip, volume);
    }

    /// <summary>In front of the monitor's screen, square on, close enough for it to fill the view.</summary>
    void MonitorPose(out Vector3 position, out Quaternion rotation)
    {
        // A Unity quad shows its face to -Z: the viewer stands on that side looking along +Z.
        float height = monitorScreen.lossyScale.y;
        // From the unzoomed view, so zooming magnifies the monitor rather than backing away from it.
        float distance = height / 2f / Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) / monitorFill;
        var world = monitorScreen.position - monitorScreen.forward * distance;
        var parent = transform.parent;
        position = parent != null ? parent.InverseTransformPoint(world) : world;
        var look = Quaternion.LookRotation(monitorScreen.forward, monitorScreen.up);
        rotation = parent != null ? Quaternion.Inverse(parent.rotation) * look : look;
    }

    /// <summary>The vertical field of view that magnifies the unzoomed view this many times.</summary>
    float ZoomedFov(float magnification) =>
        2f * Mathf.Atan(Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) / magnification) * Mathf.Rad2Deg;

    /// <summary>
    /// The head's turn for the cursor at n (-1 to 1 across the screen), given how far it turns up and
    /// round unzoomed. Zoomed in, it turns further, keeping under the cursor what is under it unzoomed:
    /// the screen's edges still reach the edges of the unzoomed view, and the cursor stays on the same
    /// thing while the view zooms.
    /// </summary>
    Quaternion LookTurn(Vector2 n, float pitch, float yaw, float fov)
    {
        var unzoomed = Quaternion.Euler(-pitch, yaw, 0f);
        if (fov >= baseFov - 0.01f) return unzoomed;
        var target = unzoomed * CursorRay(n, baseFov);
        var d = CursorRay(n, fov);
        // Tip the cursor's ray (about x) to the target's height: d.y cos a - d.z sin a = target.y.
        float a = Mathf.Acos(Mathf.Clamp(target.y / Mathf.Sqrt(d.y * d.y + d.z * d.z), -1f, 1f)) - Mathf.Atan2(d.z, d.y);
        float z = d.y * Mathf.Sin(a) + d.z * Mathf.Cos(a);
        // Then swing it round (about y) onto the target.
        float b = Mathf.Atan2(target.x, target.z) - Mathf.Atan2(d.x, z);
        return Quaternion.Euler(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg, 0f);
    }

    /// <summary>The camera-space direction through the cursor at n, for a vertical field of view.</summary>
    Vector3 CursorRay(Vector2 n, float fov)
    {
        float t = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        return new Vector3(n.x * t * cam.aspect, n.y * t, 1f).normalized;
    }

    PanelControl ControlUnder(Vector2 pointer)
    {
        var ray = cam.ScreenPointToRay(pointer);
        int count = Physics.RaycastNonAlloc(ray, hits, maxDistance, ~0, QueryTriggerInteraction.Collide);
        PanelControl best = null;
        float bestDistance = float.MaxValue, wall = float.MaxValue;
        for (int i = 0; i < count; i++)
            if (hits[i].distance < wall && solid.Contains(hits[i].collider)) wall = hits[i].distance;
        for (int i = 0; i < count; i++)
        {
            var control = hits[i].collider.GetComponent<PanelControl>();
            // A little slack: a control's collider can sink into what it is mounted on.
            if (control != null && control.isActiveAndEnabled && hits[i].distance < bestDistance && hits[i].distance < wall + 0.12f)
            {
                best = control;
                bestDistance = hits[i].distance;
            }
        }
        return best;
    }

    /// <summary>A short mechanical click: a decaying noise burst over a low thump.</summary>
    static AudioClip MakeClick()
    {
        const int rate = 44100;
        var data = new float[rate / 25];
        var rng = new System.Random(7);
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Exp(-t * 180f);
            data[i] = ((float)rng.NextDouble() * 2f - 1f) * env * 0.6f + Mathf.Sin(t * 2f * Mathf.PI * 140f) * Mathf.Exp(-t * 60f) * 0.4f;
        }
        var clip = AudioClip.Create("PanelClick", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
