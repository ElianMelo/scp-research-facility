using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The operator in a swivel chair. The head follows the mouse a little; past the edge of the screen
/// (or with A and D, or dragging with the right button) the chair turns, all the way round, and the
/// view tips up to the ceiling. S swings round to look behind, W comes back to the desk, Q and E lean
/// out to see past something, C ducks. Whatever control is under the cursor is highlighted and named,
/// and worked by hand: hold the left button to grab it (buttons go down while held) and move the
/// mouse to drag it (sliders slide, levers throw, knobs turn). The scroll wheel works it as well, whether
/// the button holds it or not: the hand takes hold and stays for as long as the wheel is turned. For the back
/// of the desk the operator leans in, and what they reach for stays under the cursor. A control that
/// can't be reached from the chair is walked to (OperatorWalk): a click on it and they get up and go
/// there, with the hand on it as they arrive if the button is still held. W, Space or a click on the
/// desk, the monitor, the chair or anything on the desk takes them back to their seat.
/// While a control is held (not just tapped) the eyes go up to the monitor, to see what it does in the
/// chamber, with the hand still on it at the edge of the view; let go, they come back down to it.
/// Away from a control the scroll wheel zooms the view in and out, keeping what is under the cursor there.
/// Space or the middle button leans in to the monitor so the terminal can be read, and back.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OperatorInteraction : MonoBehaviour
{
    [SerializeField] float maxDistance = 6.5f;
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
    [Tooltip("How much further than an arm's length leaning in takes the hand, sitting and standing (metres). Anything beyond is walked to.")]
    [SerializeField] Vector2 leanIn = new Vector2(0.44f, 0.26f);
    [Tooltip("Higher than this (metres above the floor) it can only be worked standing.")]
    [SerializeField] float overhead = 1.75f;
    [SerializeField] OperatorWalk walk;
    [Tooltip("The desk and the monitor: clicked from across the room, they take the operator back to the chair.")]
    [SerializeField] Collider[] seatSpots;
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

    [Header("Eyes on the monitor while a control is held")]
    [Tooltip("How long it is held before the eyes go up (a tap leaves them where they are), and how long they stay there after it is let go of (seconds).")]
    [SerializeField] Vector2 watchTimes = new Vector2(0.16f, 0.5f);
    [Tooltip("The least and the most the view takes in then, against the unzoomed view: as close on the monitor as leaves the hand in it. " +
             "Past the seat's own view it only widens for as long as the monitor looks no smaller than from there.")]
    [SerializeField] Vector2 watchFov = new Vector2(0.84f, 1.18f);
    [Tooltip("How far out of that view the hand may be, sideways and up or down (degrees). Any further from the monitor and the eyes stay on the hand.")]
    [SerializeField] Vector2 watchSlack = new Vector2(6f, 36f);

    Camera cam;
    // The view as it is without the glance up at the monitor (never drawn): what the pointer points at and
    // drags is measured in this one, so a control doesn't move under the hand because the head has.
    Camera sights;
    float baseFov, sightsFov;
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
    // What the operator is on the way to take hold of, leaning or walking; and whether the button came up before they got there.
    PanelControl pending;
    bool tapped, crossing, leanOnArrival, squareUp;
    float tapUntil, pendingTime;
    // The wheel: notches the control in hand hasn't had yet, a part of a notch, and when it last turned. rolling: it is only
    // the wheel that holds the control, until then, with the pointer there; the button may take over from it.
    int spun;
    float wheelPart, wheelAt, rollUntil;
    bool rolling;
    Vector2 rollPointer, handOff, pointerNow;
    // What the wheel last worked: it goes on working that until the pointer is moved, though the part has gone from under it.
    PanelControl rolledLast;
    Quaternion heldTurn = Quaternion.identity;
    // Where the chair is turned to (degrees from the desk, up from level), and where it has got to.
    float yawGoal, pitchGoal, yawNow, pitchNow;
    float leanGoal, leanNow, duckNow;
    // Leaning in to a control: how far, and the point that is kept where it is on the screen meanwhile.
    Vector3 lean, leanVelocity, leanAt;
    Vector2 leftover;
    float leanUntil, bodyTurn;
    float fear;
    bool dragging;
    System.Collections.Generic.HashSet<Collider> solid, seating;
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
    /// <summary>The control the operator is about to take hold of: leaning in to it, or walking the last step to it.</summary>
    public PanelControl Reaching => pending != null && (!crossing || walk.Left < 0.55f) ? pending : null;
    /// <summary>The control the operator is going to, however far it is.</summary>
    public PanelControl GoingTo => pending;
    public bool Seated => walk == null || walk.Seated;
    public bool Walking => walk != null && walk.Walking;
    public float Pace => walk != null ? walk.Pace : 0f;
    public float Stride => walk != null ? walk.Stride : 0f;

    /// <summary>Where the eyes are, before the lean in to the monitor and any shaking: the shoulders hang from here.</summary>
    public Vector3 Head { get; private set; }
    /// <summary>Which way the body faces, upright.</summary>
    public Quaternion Body { get; private set; } = Quaternion.identity;
    /// <summary>How far down the view is tipped (degrees).</summary>
    public float LookingDown => Mathf.Asin(Mathf.Clamp(-transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

    /// <summary>The floor under the operator, and right behind their back: behind the chair, or wherever they stand.</summary>
    public Vector3 Feet => Seated ? new Vector3(HomePosition.x, 0f, HomePosition.z) : walk.Feet;
    public Vector3 Behind
    {
        get
        {
            var usual = Office.Current != null ? Office.Current.Behind : HomePosition + Vector3.back;
            if (Seated) return usual;
            var away = -Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            return walk.Near(walk.Feet + away * 0.95f + Vector3.up * usual.y, 0.4f) ?? usual;
        }
    }

    /// <summary>What the operator can feel is near, 0 to 1: the breathing quickens with it.</summary>
    public float Fear { set => fear = Mathf.Clamp01(value); }

    public void ConfigureBlockers(Collider[] solids) => blockers = solids;

    public void ConfigureWalk(OperatorWalk legs, Collider[] seat)
    {
        walk = legs;
        seatSpots = seat;
    }

    /// <summary>Turns the operator to face a point in the room (tests, and things that take the operator's attention).</summary>
    public void TurnTo(Vector3 point, bool atOnce = false)
    {
        // The chair turns about the upright; the desk's own downward tilt comes off the pitch.
        var home = HomeRotation * Vector3.forward;
        var to = point - (Seated ? HomePosition : walk.Eye);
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
        LetGo();
        Forget();
        leanOnArrival = false;
        if (hovered != null) { hovered.SetHover(false); hovered = null; }
        if (walk != null) walk.Drop();
        FaceDesk();
        if (monitorScreen != null) leaning = true;
        zoom = 1f;
        if (hoverLabel != null) hoverLabel.text = "";
    }

    /// <summary>
    /// The operator is out of it (Ending): their hands come off the desk, they are in the chair, and from here on
    /// whatever has their eyes says where those are (See).
    /// </summary>
    public void Possess()
    {
        LetGo();
        Forget();
        leanOnArrival = leaning = false;
        locked = true;
        if (hovered != null) { hovered.SetHover(false); hovered = null; }
        if (hoverLabel != null) hoverLabel.text = "";
        if (walk != null) walk.Drop(true);
        ShowCursor(true);
        enabled = false;
    }

    /// <summary>Where a possessed operator's eyes are and which way they look: the shoulders and the ears go with them.</summary>
    public void See(Vector3 eyes, Quaternion look)
    {
        transform.SetPositionAndRotation(eyes, look);
        Head = eyes;
        var level = Vector3.ProjectOnPlane(look * Vector3.forward, Vector3.up);
        if (level.sqrMagnitude > 1e-4f) Body = Quaternion.LookRotation(level.normalized, Vector3.up);
    }

    /// <summary>The seat facing the desk: where the head rests, in world space, before anything turns it.</summary>
    public Vector3 HomePosition => transform.parent != null ? transform.parent.TransformPoint(restPosition) : restPosition;
    public Quaternion HomeRotation => transform.parent != null ? transform.parent.rotation * restRotation : restRotation;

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
        baseFov = sightsFov = cam.fieldOfView;
        sights = new GameObject("OperatorSights").AddComponent<Camera>();
        sights.enabled = false;
        sights.transform.SetParent(transform.parent, false);
        sights.nearClipPlane = cam.nearClipPlane;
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
        seating = new System.Collections.Generic.HashSet<Collider>(seatSpots ?? new Collider[0]);
        Head = HomePosition;
        if (walk != null) walk.Settle(HomePosition);
    }

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var pointer = pointerNow = mouse.position.ReadValue();
        // A pause menu, the run report or the override panel under the pointer has the mouse.
        // Locked (containment lost), the hands are off the desk as well.
        bool captured = FacilityUi.PointerCaptured(pointer) || locked;

        var keyboard = Keyboard.current;
        if (!locked && !FacilityUi.ModalOpen && monitorScreen != null && (mouse.middleButton.wasPressedThisFrame || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)))
        {
            zoom = 1f; // the desk and the monitor each start unzoomed
            // From across the room they come back to the chair first.
            if (Seated) leaning = !leaning;
            else { SitDown(); leanOnArrival = true; }
            FaceDesk();
        }

        var n = new Vector2(pointer.x / Mathf.Max(1, Screen.width), pointer.y / Mathf.Max(1, Screen.height)) * 2f - Vector2.one;
        float dt = Time.deltaTime;
        if (walk != null) walk.Tick(dt);
        if (leanOnArrival && Seated) { leanOnArrival = false; leaning = !locked; }
        Turn(mouse, keyboard, n, captured, dt);

        // Head turns towards the cursor near the screen edges, much less when leaning in.
        var cursor = new Vector2(Mathf.Clamp(n.x, -0.92f, 0.92f), Mathf.Clamp(n.y, -0.92f, 0.92f));
        n = Vector2.ClampMagnitude(n, 1.4f);
        float follow = leaning ? 0.2f : 1f;
        float pitch = n.y * (n.y < 0f ? lookDown : lookRange.y) * follow;
        float yaw = n.x * lookRange.x * follow;
        FaceBoard();
        float fov = ZoomedFov(zoom);
        // While a control is held the head stays put, so the control stays under the hand.
        var turn = locked ? Quaternion.identity : grabbed != null || pending != null || dragging || captured ? heldTurn : LookTurn(n, pitch, yaw, fov);
        heldTurn = turn;

        float k = 1f - Mathf.Exp(-lookSpeed * (locked ? 3f : 1.6f) * dt);
        float quick = 1f - Mathf.Exp(-9f * dt);
        // What the operator is walking to stays under the cursor all the way there.
        if (crossing && pending != null) { sight = cursor; KeepUnder(sight, pending.HandPoint); }
        else if (walkedTo != null && walkedTo == (grabbed != null ? grabbed : pending)) KeepUnder(sight, leanAt);
        else walkedTo = null;
        quick = crossing || walkedTo != null ? 1f - Mathf.Exp(-14f * dt) : quick;
        yawNow = Mathf.Lerp(yawNow, yawGoal, quick);
        pitchNow = Mathf.Lerp(pitchNow, pitchGoal, quick);
        leanNow = Mathf.Lerp(leanNow, leanGoal, 1f - Mathf.Exp(-7f * dt));

        var swivel = Quaternion.Euler(0f, yawNow, 0f);
        // In the chair the head swings round its post; on their feet it is over them.
        var position = Seated ? Chair(yawNow) : Vector3.Lerp(Chair(yawNow) - restPosition, Vector3.zero, walk.Up) + ToLocal(walk.Eye);
        position += swivel * new Vector3(leanNow * leanOut.x, -Mathf.Abs(leanNow) * 0.07f - duckNow * leanOut.y, duckNow * 0.16f);
        var rotation = Facing(yawNow, pitchNow);
        straight = ToWorldTurn(rotation * turnNow);
        LeanIn(ToWorld(position), dt);
        var made = leftover + Shift(ToWorld(position), leanAt);
        rotation = Facing(yawNow + made.x, pitchNow + made.y);
        position = ToLocal(ToWorld(position) + lean);
        Head = ToWorld(position);
        Square(dt);
        // The chair's own turning is already smooth: only the lean in to the monitor and back is eased here.
        monitorNow = Mathf.Lerp(monitorNow, leaning ? 1f : 0f, k);
        if (monitorNow > 0.001f)
        {
            MonitorPose(out var closePosition, out var closeRotation);
            position = Vector3.Lerp(position, closePosition, monitorNow);
            rotation = Quaternion.Slerp(rotation, closeRotation, monitorNow);
        }
        turnNow = Quaternion.Slerp(turnNow, turn, k);
        posePosition = position;
        poseRotation = rotation * turnNow;

        // Breathing: hardly there at rest, quick and shallow when something is near.
        breath += dt * Mathf.Lerp(1.5f, 4.4f, fear);
        float chestRise = Mathf.Sin(breath) * Mathf.Lerp(0.0028f, 0.0055f, fear) * (1f - 0.7f * monitorNow);
        // The offset is in the head's own axes; its local rotation takes it to the parent's.
        sightsFov = Mathf.Lerp(sightsFov, fov, k);
        sights.transform.localPosition = posePosition;
        sights.transform.localRotation = poseRotation;
        sights.fieldOfView = sightsFov;
        var view = Watch(pointer, dt);
        transform.localPosition = posePosition + Vector3.up * chestRise + view * shakeOffset;
        transform.localRotation = view * Quaternion.Euler(shakeEuler + new Vector3(chestRise * 45f, 0f, 0f));
        cam.fieldOfView = Mathf.Lerp(sightsFov, watchView.z, watch);

        int notches = Notches(mouse);
        if (!captured && notches != 0) Wheel(notches, pointer);
        Arrive(mouse, pointer, dt);

        // A held control keeps the hand until the button comes up, wherever the pointer goes; or, with no button, until
        // the wheel has been still for a moment or the pointer goes away.
        if (grabbed != null)
        {
            leanUntil = Time.time + 0.8f;
            if (rolling && mouse.leftButton.isPressed)
            {
                rolling = false;
                handOff = rollPointer - pointer;
            }
            bool turned = spun != 0 && !captured;
            if (turned)
            {
                grabbed.Roll(spun);
                rollUntil = Time.time + grabbed.RollHold;
                rolledLast = grabbed;
            }
            spun = 0;
            bool gone = rolling && (pointer - rollPointer).magnitude > 0.03f * Screen.height;
            if (gone) rolledLast = null;
            bool keep = tapUntil > 0f ? Time.time < tapUntil : rolling ? Time.time < rollUntil && !gone : mouse.leftButton.isPressed;
            if (!captured && tapUntil <= 0f && (keep || turned)) grabbed.Hold(sights, rolling ? rollPointer : pointer + handOff);
            if (captured || !keep) LetGo();
        }
        else if (pending == null) spun = 0;
        if (captured) Forget();

        var control = grabbed != null ? grabbed : captured || dragging ? null : ControlUnder(pointer, out toSeat);
        if (grabbed != null || captured || dragging || control != null) toSeat = false;
        if (pending != null && !captured) { control = pending; toSeat = false; }
        if (rolledLast != null)
        {
            if (grabbed != null) rollPointer = rolling ? rollPointer : pointer;
            else if (captured || dragging || stirring || pending != null && pending != rolledLast || (pointer - rollPointer).magnitude > 0.008f * Screen.height || !(leaning || HandFor(rolledLast))) rolledLast = null;
            else { control = rolledLast; toSeat = false; }
        }
        if (control != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = control;
            if (hovered != null) hovered.SetHover(true);
        }

        if (grabbed == null && !captured)
        {
            if (mouse.leftButton.wasPressedThisFrame && !dragging)
            {
                // Another control, or a change of mind, while on the way to one.
                var aim = pending != null ? ControlUnder(pointer, out toSeat) : hovered;
                if (aim != null) { if (aim != pending) GoFor(aim, pointer); }
                else if (toSeat) SitDown();
            }
        }

        if (hoverLabel != null)
        {
            string text = "";
            if (hovered != null)
            {
                bool there = leaning || HandFor(hovered);
                string gesture = grabbed == null ? $"  <color={TerminalScreen.Dim}>[{(pending != null && crossing ? "ON THE WAY" : there ? hovered.Action : "WALK OVER")}]</color>" : "";
                text = $"<mark=#040A06D8 padding=\"10,10,4,4\">{hovered.Caption}{gesture}</mark>";
            }
            else if (toSeat) text = $"<mark=#040A06D8 padding=\"10,10,4,4\">DESK  <color={TerminalScreen.Dim}>[SIT DOWN]</color></mark>";
            hoverLabel.text = text;
            // Beside the cursor, or beside the hand while the eyes are on the monitor: never over the picture.
            var beside = pointer + new Vector2(18f, -14f);
            if (hovered != null && watch > 0.001f)
            {
                Vector2 by = cam.WorldToScreenPoint(hovered.HandPoint);
                var room = new Vector2(Screen.width, Screen.height);
                by.x = Mathf.Clamp(by.x + 0.045f * room.y, 8f, Mathf.Max(8f, room.x - hoverLabel.preferredWidth * hoverLabel.rectTransform.lossyScale.x - 16f));
                by.y = Mathf.Clamp(by.y, 0.095f * room.y, room.y - 8f); // clear of the key help
                beside = Vector2.Lerp(beside, by, watch);
            }
            hoverLabel.rectTransform.position = beside;
        }
    }

    /// <summary>
    /// How many notches the wheel has gone round since the last frame. A smooth wheel or a touchpad sends parts of
    /// one, which add up; a wheel that is spun, several at once.
    /// </summary>
    int Notches(Mouse mouse)
    {
        float turned = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(turned) < 0.001f) return 0;
        // One for a notch, unless it is in Windows' own units.
        if (Mathf.Abs(turned) >= 100f || InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange) turned /= 120f;
        if (Time.time > wheelAt + 0.4f || turned * wheelPart < 0f) wheelPart = 0f;
        wheelAt = Time.time;
        wheelPart += turned;
        int whole = (int)(wheelPart + Mathf.Sign(wheelPart) * 0.01f);
        wheelPart -= whole;
        return Mathf.Clamp(whole, -6, 6);
    }

    /// <summary>
    /// The wheel works what is in the hand or about to be, however it came there. Over a control with nothing in the hand, the
    /// hand takes hold of it for as long as the wheel is turned. Anywhere else it zooms.
    /// </summary>
    void Wheel(int notches, Vector2 pointer)
    {
        if (grabbed != null || pending != null)
        {
            // Still on the way across the room there is nothing to turn yet.
            if ((grabbed != null ? grabbed : pending).AcceptsScroll && !(pending != null && crossing)) spun += notches;
            return;
        }
        if (dragging) return;
        // Not from across the room: a control out of reach has to be gone to.
        if (hovered != null && hovered.AcceptsScroll && !hovered.Sealed && (leaning || HandFor(hovered)))
        {
            spun = notches;
            rollPointer = pointer;
            GoFor(hovered, pointer, true);
        }
        else if (scrollZoom) zoom = Mathf.Clamp(zoom * Mathf.Pow(zoomStep, notches), 1f, Mathf.Max(1f, maxZoom));
    }

    /// <summary>
    /// The chair: turned by the cursor at the screen's edge, the keys or a right-button drag. It
    /// settles square on to the desk when it is nearly there, and otherwise stays where it is put.
    /// </summary>
    void Turn(Mouse mouse, Keyboard keyboard, Vector2 n, bool captured, float dt)
    {
        bool busy = grabbed != null || pending != null;
        dragging = !captured && !leaning && !busy && mouse.rightButton.isPressed;
        bool ducking = false;
        float lean = 0f, turn = 0f, tip = 0f;
        stirring = dragging;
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
                    if (keyboard.sKey.wasPressedThisFrame) { yawGoal += Turned < -5f ? -180f - Turned : 180f - Turned; pitchGoal = 0f; stirring = true; }
                }
                if (keyboard.wKey.wasPressedThisFrame && grabbed == null)
                {
                    if (!Seated) SitDown();
                    if (pending == null) FaceDesk();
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
            stirring |= turn != 0f || tip != 0f;
            yawGoal += turn * dt;
            pitchGoal = Mathf.Clamp(pitchGoal + tip * dt, -pitchLimits.y, pitchLimits.x);
            float off = Mathf.DeltaAngle(0f, yawGoal);
            if (turn == 0f && !dragging && !busy && Seated && Mathf.Abs(off) < deskPull) yawGoal = Mathf.MoveTowards(yawGoal, yawGoal - off, 16f * dt);
        }
        leanGoal = lean;
        duckNow = Mathf.Lerp(duckNow, ducking ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
    }

    // ---------------------------------------------------------------- reaching, leaning, walking

    bool toSeat;
    // The control walked to last, while it is held, and where on the screen it is kept.
    PanelControl walkedTo;
    Vector2 sight;

    Vector3 ToWorld(Vector3 local) => transform.parent != null ? transform.parent.TransformPoint(local) : local;
    Vector3 ToLocal(Vector3 world) => transform.parent != null ? transform.parent.InverseTransformPoint(world) : world;

    Vector3 ToLocalWay(Vector3 world) => transform.parent != null ? transform.parent.InverseTransformVector(world) : world;
    Quaternion ToWorldTurn(Quaternion local) => transform.parent != null ? transform.parent.rotation * local : local;

    /// <summary>How far short of a control the hand falls, for eyes at a place (metres; none if it gets there).</summary>
    float Short(PanelControl control, Vector3 eyes) => OperatorHands.Short(eyes, Body, straight, sightsFov * 0.5f, control.HandPoint, control.Shape);

    /// <summary>Half the height of the view, in degrees.</summary>
    public float HalfView => cam.fieldOfView * 0.5f;
    // The way the head looks but for the lean's own turn.
    Quaternion straight = Quaternion.identity;

    /// <summary>Whether a control can be worked from where the operator is, leaning in to it if need be.</summary>
    public bool HandFor(PanelControl control)
    {
        if (walk == null) return true;
        if (control == null || (Walking && control != pending)) return control != null && walk.Left < 0.2f && Short(control, Head - lean) <= leanIn.y;
        var p = control.HandPoint;
        if (Seated && p.y > overhead) return false;
        return Short(control, Head - lean) <= (Seated ? leanIn.x : leanIn.y);
    }

    /// <summary>Whether it is one of those on the desk, that are worked from the chair.</summary>
    bool AtDesk(PanelControl control)
    {
        var p = control.HandPoint;
        if (p.y > overhead) return false;
        return p.z > HomePosition.z + 0.3f && OperatorHands.Short(HomePosition, HomeRotation, HomeRotation * Quaternion.Euler(12f, 0f, 0f), sightsFov * 0.5f, p, control.Shape) <= leanIn.x;
    }

    /// <summary>The left button went down on a control (or the wheel turned over it): takes hold of it, leans in to it, or sets off for it.</summary>
    void GoFor(PanelControl control, Vector2 pointer, bool byWheel = false)
    {
        rolling = byWheel;
        // The head stops where it is: from here on the control stays under the cursor.
        heldTurn = turnNow;
        if (leaning) { Take(control, pointer); return; }
        yawGoal = yawNow;
        pitchGoal = pitchNow;
        pending = control;
        pendingTime = 0f;
        tapped = false;
        squareUp = false;
        crossing = !HandFor(control);
        if (!crossing) { Anchor(control.HandPoint); return; }
        zoom = 1f;
        leanUntil = 0f;
        board = null;
        if (AtDesk(control)) { squareUp = true; if (!Seated) walk.Sit(); }
        else
        {
            var (feet, eye) = walk.Place(control.StandPoint, control.Outward(walk.Eye));
            walk.GoTo(feet, eye);
        }
    }

    /// <summary>Back to the chair, facing the desk.</summary>
    public void SitDown()
    {
        if (walk == null || walk.Seated) return;
        Forget();
        leanUntil = 0f;
        board = null;
        walk.Sit();
        FaceDesk();
    }

    /// <summary>Walks to a control (tests).</summary>
    public void WalkTo(PanelControl control) => GoFor(control, cam.WorldToScreenPoint(control.HandPoint));

    void Forget()
    {
        pending = null;
        crossing = tapped = false;
    }

    /// <summary>On the way to a control: the hand closes on it as soon as it is near enough.</summary>
    void Arrive(Mouse mouse, Vector2 pointer, float dt)
    {
        if (pending == null || grabbed != null) return;
        if (!pending.isActiveAndEnabled || pending.Sealed) { Forget(); return; }
        pendingTime += dt;
        if (mouse.leftButton.isPressed) rolling = false;
        else if (!rolling) tapped = true;
        if (crossing)
        {
            if (walk.Walking && (walk.Left > 0.12f || walk.Returning)) return;
            crossing = false;
            walkedTo = pending;
            pendingTime = 0f;
            At(pending);
            Anchor(pending.HandPoint);
        }
        float left = Short(pending, Head);
        if (left > 0.05f && pendingTime < 0.34f) return;
        var control = pending;
        bool tap = tapped;
        // Clicked and turned at once: the wheel has it.
        if (tap && spun != 0 && !(control is PushButton)) { tap = false; rolling = true; rollPointer = pointer; }
        Forget();
        // Let go of on the way: a button still gets its press, and the hand stays by anything else.
        if (!tap) Take(control, pointer);
        else if (control is PushButton) { Take(control, pointer); tapUntil = Time.time + 0.12f; }
        else leanUntil = Time.time + 0.8f;
    }

    void Take(PanelControl control, Vector2 pointer)
    {
        tapUntil = 0f;
        handOff = Vector2.zero;
        rollUntil = Time.time + control.RollHold;
        grabbed = control;
        if (rolledLast != control) rolledLast = null;
        At(control);
        grabbed.Grab(sights, pointer);
    }

    // The panel the operator stands at (one of its controls), and whether they are still facing it.
    PanelControl board;
    bool facing;

    void At(PanelControl control)
    {
        if (Seated || control.Board == null) return;
        board = control;
        facing = true;
    }

    /// <summary>
    /// Somebody working at a panel has all of it before them, not only the part their hand is on: once nothing is
    /// held the head turns square on to it and stays there, until the operator looks elsewhere. (While something is
    /// held the control has to stay under the cursor, so then it is only a glance: Watch.)
    /// </summary>
    void FaceBoard()
    {
        if (board == null) return;
        if (Seated || board.Board == null) { board = null; return; }
        if (stirring) facing = false;
        if (facing && grabbed == null && pending == null && !locked)
        {
            var by = Aim(Vector3.forward, ToLocal(board.BoardPoint(0f, 0f)) - ToLocal(walk.Eye));
            yawGoal = yawNow + by.x;
            pitchGoal = Mathf.Clamp(pitchNow + by.y, -pitchLimits.y, pitchLimits.x);
        }
        // Turned well away from it.
        else if (!facing && Mathf.Abs(Mathf.DeltaAngle(yawNow, BoardView(board, ToLocal(walk.Eye)).x)) > 55f) board = null;
    }

    /// <summary>The view, for eyes at a place, with the whole of a control's panel in it: round, up and field of view.</summary>
    Vector3 BoardView(PanelControl control, Vector3 eyes)
    {
        var middle = ToLocal(control.BoardPoint(0f, 0f)) - eyes;
        var look = Quaternion.Inverse(Quaternion.LookRotation(middle));
        float half = 0f;
        for (int i = 0; i < 4; i++)
        {
            var p = look * (ToLocal(control.BoardPoint(i % 2 * 2 - 1, i / 2 * 2 - 1)) - eyes);
            // Room is left at the sides: things happen there (WallFigure).
            half = Mathf.Max(half, Mathf.Abs(p.x) / Mathf.Max(0.1f, p.z) / cam.aspect / 0.62f, Mathf.Abs(p.y) / Mathf.Max(0.1f, p.z) / 0.9f);
        }
        float fov = Mathf.Clamp(2f * Mathf.Atan(half) * Mathf.Rad2Deg, baseFov, baseFov * 1.5f);
        return new Vector3(Mathf.Atan2(middle.x, middle.z) * Mathf.Rad2Deg, Mathf.Atan2(middle.y, new Vector2(middle.x, middle.z).magnitude) * Mathf.Rad2Deg, fov);
    }

    void LetGo()
    {
        if (grabbed == null) return;
        grabbed.Release();
        grabbed = null;
        tapUntil = 0f;
        rollPointer = pointerNow;
        rolling = false;
        spun = 0;
        ShowCursor(true);
        if (squareUp) { squareUp = false; if (Seated) FaceDesk(); }
    }

    /// <summary>The point that stays put on the screen while the body leans.</summary>
    void Anchor(Vector3 point)
    {
        // What is left of an earlier lean carries over, and is let go of slowly.
        var eyes = Head - lean;
        leftover += Shift(eyes, leanAt) - Shift(eyes, point);
        leanAt = point;
    }

    /// <summary>The head turned so far round and up, before it follows the cursor.</summary>
    Quaternion Facing(float yaw, float pitch) => Quaternion.Euler(0f, yaw, 0f) * restRotation * Quaternion.Euler(-pitch, 0f, -leanNow * 8f);

    /// <summary>How much further round and up the head has to look for something in its view to lie in another direction (degrees). Never tips it sideways.</summary>
    Vector2 Aim(Vector3 ray, Vector3 to)
    {
        float yaw = yawNow, pitch = pitchNow;
        for (int i = 0; i < 4; i++)
        {
            var d = Facing(yaw, pitch) * turnNow * ray;
            yaw += Mathf.DeltaAngle(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            pitch += (Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) - Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg;
        }
        return new Vector2(yaw - yawNow, pitch - pitchNow);
    }

    /// <summary>The turn of the head that makes up for the lean: a point stays where it was in the view.</summary>
    Vector2 Shift(Vector3 eyes, Vector3 point)
    {
        if (lean.sqrMagnitude < 1e-8f) return Vector2.zero;
        Vector3 at = ToLocal(point), from = ToLocal(eyes), to = ToLocal(eyes + lean);
        return Aim(Quaternion.Inverse(Facing(yawNow, pitchNow) * turnNow) * (at - from), at - to);
    }

    /// <summary>Which hand it is that is out for something on the desk: 1 the right, -1 the left, 0 for whichever is nearer (OperatorHands).</summary>
    public float HandSide { get; set; }

    /// <summary>In towards what the hand is on or going to, for as much as the arm is short of it; and back when it has been let go of for a while.</summary>
    void LeanIn(Vector3 eyes, float dt)
    {
        var goal = Vector3.zero;
        var control = grabbed != null ? grabbed : pending != null && !crossing ? pending : null;
        if (control != null && !leaning && walk != null)
        {
            float most = Seated ? leanIn.x : leanIn.y;
            // With the eyes up at the monitor the shoulders are out of the view by themselves, and less of a lean
            // does: the operator sits back a little to watch, with the hand where it was.
            var view = Quaternion.Slerp(straight, ToWorldTurn(Quaternion.Euler(-watchView.y, watchView.x, 0f)), watch);
            float half = Mathf.Lerp(sightsFov, watchView.z, watch) * 0.5f;
            float Left(Vector3 from) => OperatorHands.Short(from, Body, view, half, control.HandPoint, control.Shape, HandSide);
            float by = Mathf.Min(Left(eyes), most);
            if (by > 0.004f)
            {
                var way = (control.HandPoint - eyes + Vector3.up * 0.27f).normalized;
                way.y = Mathf.Clamp(way.y, -0.35f, 0.3f);
                way = way.normalized;
                // The body doesn't move quite the way the arm points: a little more, for what that leaves.
                for (int i = 0; i < 3; i++) by += Left(eyes + way * by);
                goal = way * Mathf.Min(by + 0.01f, most + 0.12f);
            }
            held = goal;
        }
        else if (Time.time < leanUntil && !leaning && !locked && !Walking) goal = held;
        lean = Vector3.SmoothDamp(lean, goal, ref leanVelocity, control != null ? 0.075f : 0.2f, 6f, dt);
        if (control == null && Time.time >= leanUntil) leftover = Vector2.Lerp(leftover, Vector2.zero, 1f - Mathf.Exp(-5f * dt));
    }
    Vector3 held;

    /// <summary>The body faces the way the head does, and partly round to what the hands are doing.</summary>
    void Square(float dt)
    {
        var control = grabbed != null ? grabbed : Reaching != null || leaning || locked ? Reaching : hovered;
        float want = 0f;
        var facing = Quaternion.Euler(0f, yawNow, 0f);
        if (control != null && (!Seated || HandFor(control)))
        {
            var to = ToLocal(control.HandPoint) - ToLocal(Head);
            float off = Mathf.Clamp(Mathf.DeltaAngle(yawNow, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -50f, 50f);
            // In the chair only for what is well off to a side: there the shoulders come round, the seat doesn't.
            want = Seated ? Mathf.Sign(off) * Mathf.Max(0f, Mathf.Abs(off) - 10f) * 0.9f : off * 0.7f;
        }
        bodyTurn = Mathf.Lerp(bodyTurn, want, 1f - Mathf.Exp(-8f * dt));
        var body = facing * Quaternion.Euler(0f, bodyTurn, 0f);
        Body = transform.parent != null ? transform.parent.rotation * body : body;
    }

    /// <summary>Turns the head so that a point is under the cursor, from where the eyes are now.</summary>
    void KeepUnder(Vector2 n, Vector3 point)
    {
        var by = Aim(CursorRay(n, sightsFov), ToLocal(point) - ToLocal(walk.Eye));
        yawGoal = yawNow + by.x;
        pitchGoal = Mathf.Clamp(pitchNow + by.y, -pitchLimits.y, pitchLimits.x);
    }

    float monitorNow, breath;
    Quaternion turnNow = Quaternion.identity;

    void OnDisable()
    {
        LetGo();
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

    // ---------------------------------------------------------------- eyes on the monitor

    // How far the eyes have gone up to the monitor (0 to 1), and the view they have there: round, up, field of view (degrees).
    float watch, watchVelocity, heldFor, watchUntil;
    Vector3 watchView, watchDrift;
    bool watching, stirring, cursorHidden;
    PanelControl watchedFor;
    Vector2 letGoAt;

    /// <summary>How far the eyes are on the monitor while a control is held, 0 to 1.</summary>
    public float Watching => watch;

    /// <summary>
    /// Where the head looks: as it was, or, while a control is held, up at the monitor with the hand at the edge
    /// of the view (or, for a part of a panel on the wall, at the whole of that panel). A tap doesn't move it, nor does a control with bad contacts (that is what has to be watched
    /// then), nor one too far from the monitor to see both. It stays a moment after the hand lets go, to see what
    /// that did, unless the operator moves on.
    /// </summary>
    Quaternion Watch(Vector2 pointer, float dt)
    {
        heldFor = grabbed != null ? heldFor + dt : 0f;
        if (leaning || locked || monitorScreen == null) watching = false;
        else if (grabbed != null)
        {
            if (grabbed == board) watching = true;
            else if (grabbed.Faulty) watching = false;
            else if (!watching && heldFor >= watchTimes.x) watching = Frame(grabbed, posePosition - ToLocalWay(lean), out _);
            if (watching)
            {
                watchedFor = grabbed;
                watchUntil = Time.time + watchTimes.y;
                letGoAt = pointer;
            }
            ShowCursor(!watching);
        }
        else if (Time.time >= watchUntil || stirring || (pending != null && pending != watchedFor) || (pointer - letGoAt).magnitude > 0.012f * Screen.height) watching = false;

        if (watching && watchedFor != null)
        {
            Vector3 goal;
            if (watchedFor == board) goal = BoardView(board, posePosition);
            else Frame(watchedFor, posePosition, out goal);
            if (watch < 0.001f) { watchView = goal; watchDrift = Vector3.zero; }
            // As the hand moves along with a slider, or the body leans in, the view goes after it without a jolt.
            watchView = new Vector3(Mathf.SmoothDampAngle(watchView.x, goal.x, ref watchDrift.x, 0.16f, 200f, dt),
                Mathf.SmoothDamp(watchView.y, goal.y, ref watchDrift.y, 0.16f, 200f, dt), Mathf.SmoothDamp(watchView.z, goal.z, ref watchDrift.z, 0.16f, 200f, dt));
        }
        // Up in a glance; down again quicker, so that the next control isn't waited for.
        watch = Mathf.SmoothDamp(watch, watching ? 1f : 0f, ref watchVelocity, watching ? 0.13f : 0.085f, 20f, dt);
        if (!watching && watch < 0.001f) { watch = watchVelocity = 0f; return poseRotation; }
        return Quaternion.Slerp(poseRotation, Quaternion.Euler(-watchView.y, watchView.x, -leanNow * 8f), watch);
    }

    /// <summary>
    /// The view, for eyes at a place, with the whole monitor in it and a control at its edge: round, up and field
    /// of view. When there isn't room for both it is the control that goes out of it; false if that is too far.
    /// </summary>
    bool Frame(PanelControl control, Vector3 eyes, out Vector3 view)
    {
        const float Edge = 1.2f, HandEdge = 3.4f;
        var hand = ToLocal(control.HandPoint) - eyes;
        var middle = ToLocal(monitorScreen.position) - eyes;

        // As wide as it may be: the monitor takes up no less of it than it does from the seat.
        float size = Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) * (ToLocal(monitorScreen.position) - restPosition).magnitude / Mathf.Max(0.3f, middle.magnitude);
        float widest = Mathf.Clamp(2f * Mathf.Atan(size) * Mathf.Rad2Deg, baseFov * 1.1f, baseFov * watchFov.y);
        float half = Mathf.Atan(Mathf.Tan(widest * 0.5f * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;

        // Round: square on to the monitor, but for what brings the hand in.
        float Round(Vector3 p) => Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
        float centre = Round(middle), left = 0f, right = 0f;
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.DeltaAngle(centre, Round(Corner(i)));
            left = Mathf.Min(left, a);
            right = Mathf.Max(right, a);
        }
        float across = Mathf.DeltaAngle(centre, Round(hand)), room = half - HandEdge;
        float yaw = Mathf.Clamp(0f, across - room, across + room);
        float most = left + half - Edge, least = right - half + Edge;
        yaw = least < most ? Mathf.Clamp(yaw, least, most) : (least + most) * 0.5f;
        float aside = Mathf.Abs(across - yaw) - room;

        // Up: from the top of the monitor down to the hand, or from a hand overhead down to its foot.
        var turn = Quaternion.Euler(0f, -(centre + yaw), 0f);
        float Up(Vector3 p) { p = turn * p; return Mathf.Atan2(p.y, Mathf.Max(0.02f, p.z)) * Mathf.Rad2Deg; }
        float low = 90f, high = -90f, at = Up(hand);
        for (int i = 0; i < 4; i++)
        {
            float a = Up(Corner(i));
            low = Mathf.Min(low, a - Edge);
            high = Mathf.Max(high, a + Edge);
        }
        bool over = at > high;
        low = Mathf.Min(low, at - HandEdge);
        high = Mathf.Max(high, at + HandEdge);
        float fov = Mathf.Clamp(high - low, baseFov * watchFov.x, widest), beyond = high - low - fov;
        view = new Vector3(centre + yaw, beyond <= 0f ? (low + high) * 0.5f : over ? low + fov * 0.5f : high - fov * 0.5f, fov);
        return aside <= watchSlack.x && beyond <= watchSlack.y;

        // A Unity quad: a metre square, about its middle.
        Vector3 Corner(int i) => ToLocal(monitorScreen.TransformPoint(new Vector3(i % 2 - 0.5f, i / 2 - 0.5f, 0f))) - eyes;
    }

    /// <summary>The cursor is out of the way of the picture while the eyes are on it.</summary>
    void ShowCursor(bool on)
    {
        if (cursorHidden != on) return;
        cursorHidden = !on;
        Cursor.visible = on;
    }

    /// <summary>The vertical field of view that magnifies the unzoomed view this many times.</summary>
    float ZoomedFov(float magnification) =>
        2f * Mathf.Atan(Mathf.Tan((board != null ? BoardView(board, ToLocal(walk.Eye)).z : baseFov) * 0.5f * Mathf.Deg2Rad) / magnification) * Mathf.Rad2Deg;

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

    /// <summary>The control the pointer is on; or whether it is on the desk or the chair, for an operator who is up.</summary>
    PanelControl ControlUnder(Vector2 pointer, out bool seat)
    {
        // On the way back down from the monitor, what is under the cursor is what will be there in a moment.
        var ray = (watch > 0.02f ? sights : cam).ScreenPointToRay(pointer);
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
        seat = false;
        if (best == null && !Seated)
            for (int i = 0; i < count; i++) seat |= hits[i].distance < wall + 0.01f && seating.Contains(hits[i].collider);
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
