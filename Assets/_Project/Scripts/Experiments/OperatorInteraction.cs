using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The operator, in the first person: the mouse looks about and W, A, S and D walk (OperatorWalk). Nothing else
/// moves the view: not a control, not a reach, not an interference but for a tremor.
///
/// What is in the middle of the view and within reach is worked by hand. The left button presses it or takes hold of
/// it, and it stays held, however the operator looks about, until the button comes up: that is how the monitor is
/// watched while a control is worked. The scroll wheel turns or slides whatever is held, or, with nothing held, what
/// is in the middle of the view; the hand then stays on it for a while, so that the wheel goes on working it with the
/// eyes elsewhere. While the right button is down the mouse moves the control and not the view.
///
/// For something further off the body leans in, but only the shoulders and the arms show it (Head): the eyes stay
/// where they are. Q and E lean out to see past something, C ducks. The wheel zooms where there is nothing to turn,
/// and Space or the middle button takes a closer look at whatever is in the middle of the view, and back.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OperatorInteraction : MonoBehaviour
{
    [SerializeField] float maxDistance = 6.5f;
    [Tooltip("Shows the name and value of the control in the middle of the view, or in the hand.")]
    [SerializeField] TMP_Text hoverLabel;

    [Header("Looking")]
    [Tooltip("Degrees for each count of the mouse, unzoomed.")]
    [SerializeField] float sensitivity = 0.1f;
    [Tooltip("How far up and down the view goes (degrees).")]
    [SerializeField] Vector2 pitchLimits = new Vector2(80f, 72f);
    [Tooltip("How far down they look as a run begins (degrees): the monitor, and the back of the desk under it.")]
    [SerializeField] float firstLook = 9f;
    [Tooltip("How far the head leans out to the side, and down when ducking (metres).")]
    [SerializeField] Vector2 leanOut = new Vector2(0.46f, 0.5f);

    [Header("Reaching")]
    [Tooltip("How much further than an arm's length the body leans to reach something, over a desk and to a wall (metres).")]
    [SerializeField] Vector2 leanIn = new Vector2(0.5f, 0.3f);
    [SerializeField] OperatorWalk walk;
    [Tooltip("What hides a control behind it: the walls, the desk, the monitor.")]
    [SerializeField] Collider[] blockers;

    [Header("A closer look")]
    [Tooltip("The closest zoom, as a magnification of the unzoomed view.")]
    [SerializeField] float maxZoom = 3f;
    [Tooltip("How much one notch of the wheel magnifies the view, and Space.")]
    [SerializeField] Vector2 zoomStep = new Vector2(1.2f, 1.9f);

    /// <summary>What has hold of the control.</summary>
    enum By { Nothing, Button, Wheel }

    Camera cam;
    // The control as it was seen when the hand took hold of it (never drawn): it is moved by hand in this view, whatever the eyes are on by then.
    Camera sights;
    Vector2 hand;
    float baseFov, zoom = 1f;
    Quaternion restRotation;
    Vector3 restPosition;
    float yaw, pitch, leanNow, duckNow, bodyYaw, breath, fear;
    Vector3 shakeOffset, shakeEuler;
    bool locked;
    // The first movements after the cursor is caught are its jump to the middle.
    int settling = 3;

    PanelControl hovered, grabbed;
    By by;
    // It has been held at least this long: a finger that is on its way still gets there.
    float heldUntil, rollUntil;
    int spun;
    float wheelPart, wheelAt;
    float aimedFor;
    // How far the body leans to what the hand is at.
    Vector3 lean, leanVelocity;

    HashSet<Collider> solid;
    AudioSource audioSource;
    AudioClip clickClip;
    OperatorCrosshair crosshair;
    readonly RaycastHit[] hits = new RaycastHit[64];

    /// <summary>The control in the middle of the view and in reach, or the one held.</summary>
    public PanelControl Hovered => hovered;
    /// <summary>The control in the hand, if any.</summary>
    public PanelControl Grabbed => grabbed;
    /// <summary>What a hand is out for: what is held, or what has been looked at for longer than a glance over the desk.</summary>
    public PanelControl HandOn => grabbed != null ? grabbed : aimedFor > 0.09f ? hovered : null;
    /// <summary>An ending has the operator.</summary>
    public bool Locked => locked;
    public float Pace => walk != null ? walk.Pace : 0f;
    public float Stride => walk != null ? walk.Stride : 0f;

    /// <summary>Where the head would be with the body leaning to what the hand is at: the shoulders hang from here. The eyes don't go along.</summary>
    public Vector3 Head { get; private set; }
    /// <summary>Which way the body faces, upright.</summary>
    public Quaternion Body { get; private set; } = Quaternion.identity;
    /// <summary>How far down the view is tipped (degrees).</summary>
    public float LookingDown => Mathf.Asin(Mathf.Clamp(-transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
    /// <summary>Half the height of the view, in degrees.</summary>
    public float HalfView => cam.fieldOfView * 0.5f;

    /// <summary>The place at the desk: where the eyes are in the chair, and which way it faces.</summary>
    public Vector3 HomePosition => transform.parent != null ? transform.parent.TransformPoint(restPosition) : restPosition;
    public Quaternion HomeRotation => transform.parent != null ? transform.parent.rotation * restRotation : restRotation;
    /// <summary>They stand about where the chair belongs, before the monitor.</summary>
    public bool AtDesk => Vector3.ProjectOnPlane(Feet - HomePosition, Vector3.up).magnitude < 0.75f;

    /// <summary>The floor under the operator, and right behind their back.</summary>
    public Vector3 Feet => walk != null ? walk.Feet : new Vector3(HomePosition.x, 0f, HomePosition.z);
    public Vector3 Behind
    {
        get
        {
            var usual = Office.Current != null ? Office.Current.Behind : HomePosition + Vector3.back;
            if (walk == null) return usual;
            return walk.Near(walk.Feet - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.95f + Vector3.up * usual.y, 0.4f) ?? usual;
        }
    }

    /// <summary>What the operator can feel is near, 0 to 1: the breathing quickens with it.</summary>
    public float Fear { set => fear = Mathf.Clamp01(value); }

    public void ConfigureBlockers(Collider[] solids) => blockers = solids;

    public void ConfigureWalk(OperatorWalk legs) => walk = legs;

    /// <summary>Turns the operator to face a point in the room (tests).</summary>
    public void TurnTo(Vector3 point)
    {
        var to = point - Eyes();
        yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -pitchLimits.y, pitchLimits.x);
    }

    /// <summary>Shakes the view a little (an interference in the room): an offset in metres and a turn in degrees, set every frame.</summary>
    public void SetShake(Vector3 offset, Vector3 euler)
    {
        shakeOffset = offset;
        shakeEuler = euler;
    }

    /// <summary>
    /// The operator is out of it (Ending): their hands come off the desk, they are in the chair, and from here on
    /// whatever has their eyes says where those are (See).
    /// </summary>
    public void Possess()
    {
        LetGo();
        locked = true;
        Hover(null);
        if (hoverLabel != null) hoverLabel.text = "";
        if (crosshair != null) crosshair.Show(false, false, false, 1f);
        if (walk != null) walk.TakeSeat();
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

    void Awake()
    {
        cam = GetComponent<Camera>();
        baseFov = cam.fieldOfView;
        sights = new GameObject("OperatorSights").AddComponent<Camera>();
        sights.enabled = false;
        sights.transform.SetParent(transform.parent, false);
        sights.nearClipPlane = cam.nearClipPlane;
        sights.fieldOfView = baseFov;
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
        solid = new HashSet<Collider>(blockers ?? new Collider[0]);
        if (hoverLabel != null)
        {
            hoverLabel.text = "";
            crosshair = OperatorCrosshair.Make(hoverLabel.canvas.transform);
        }
        yaw = bodyYaw = HomeRotation.eulerAngles.y;
        pitch = -firstLook;
        Head = HomePosition;
    }

    void Start()
    {
        if (walk != null) walk.Settle(HomePosition);
        Place(0f);
    }

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var keyboard = Keyboard.current;
        float dt = Time.deltaTime;
        // The pause menu, the run report or the override panel has the mouse, and gets the cursor back for it.
        bool menu = FacilityUi.NeedsCursor;
        Catch(!menu);
        if (menu) settling = 3;
        var moved = settling > 0 ? Vector2.zero : mouse.delta.ReadValue();
        if (settling > 0) settling--;

        bool left = !menu && mouse.leftButton.isPressed, right = !menu && mouse.rightButton.isPressed;
        bool byHand = right && grabbed != null && grabbed.Drags;
        if (menu) moved = Vector2.zero;
        if (byHand) hand += moved;
        else
        {
            float slow = sensitivity * cam.fieldOfView / baseFov;
            yaw = Mathf.Repeat(yaw + moved.x * slow + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch + moved.y * slow, -pitchLimits.y, pitchLimits.x);
        }
        Walk(FacilityUi.ModalOpen ? null : keyboard, dt);
        if (!menu && (mouse.middleButton.wasPressedThisFrame || keyboard != null && keyboard.spaceKey.wasPressedThisFrame)) zoom = zoom > 1.01f ? 1f : zoomStep.y;
        Place(dt);

        var aim = menu ? null : InSight();
        bool near = aim != null && HandFor(aim);
        if (!menu) Work(mouse, near ? aim : null);
        Held(left || right, byHand, menu, dt);

        Hover(grabbed != null ? grabbed : near ? aim : null, dt);
        Tell(menu ? null : aim, near, byHand, dt);
    }

    // ---------------------------------------------------------------- the view

    /// <summary>W, A, S and D or the arrows walk the way the view faces; Q and E lean, C ducks.</summary>
    void Walk(Keyboard keyboard, float dt)
    {
        var way = Vector2.zero;
        float lean = 0f;
        bool ducking = false;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) way.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) way.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) way.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) way.x -= 1f;
            if (keyboard.qKey.isPressed) lean -= 1f;
            if (keyboard.eKey.isPressed) lean += 1f;
            ducking = keyboard.cKey.isPressed || keyboard.leftCtrlKey.isPressed;
        }
        var over = Quaternion.Euler(0f, yaw, 0f) * new Vector3(way.x, 0f, way.y).normalized * (1f - 0.45f * duckNow);
        if (walk != null) walk.Step(new Vector2(over.x, over.z), dt);
        // No further than there is room for the head.
        if (lean != 0f && Physics.SphereCast(Standing(), 0.12f, Quaternion.Euler(0f, yaw, 0f) * Vector3.right * lean, out var wall, leanOut.x, ~0, QueryTriggerInteraction.Ignore))
            lean *= Mathf.Clamp01(wall.distance / leanOut.x);
        leanNow = Mathf.Lerp(leanNow, lean, 1f - Mathf.Exp(-9f * dt));
        duckNow = Mathf.Lerp(duckNow, ducking ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
    }

    Vector3 Standing() => walk != null ? walk.Eye : HomePosition;

    /// <summary>Where the eyes are, but for breathing and shaking.</summary>
    Vector3 Eyes() => Standing() + Quaternion.Euler(0f, yaw, 0f) * new Vector3(leanNow * leanOut.x, -Mathf.Abs(leanNow) * 0.07f - duckNow * leanOut.y, 0f);

    /// <summary>Puts the camera where the eyes are, and the body under it.</summary>
    void Place(float dt)
    {
        var eyes = Eyes();
        var look = Quaternion.Euler(-pitch, yaw, -leanNow * 6f);
        // Breathing: hardly there at rest, quick and shallow when something is near.
        breath += dt * Mathf.Lerp(1.5f, 4.4f, fear);
        float chest = Mathf.Sin(breath) * Mathf.Lerp(0.0022f, 0.0045f, fear);
        transform.SetPositionAndRotation(eyes + Vector3.up * chest + look * shakeOffset, look * Quaternion.Euler(shakeEuler));
        float fov = 2f * Mathf.Atan(Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad) / zoom) * Mathf.Rad2Deg;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-14f * dt));
        Reach(eyes, dt);
    }

    /// <summary>The cursor is caught in the middle of the view while the mouse looks about.</summary>
    static void Catch(bool on)
    {
        var want = on ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != want) Cursor.lockState = want;
        if (Cursor.visible == on) Cursor.visible = !on;
    }

    // ---------------------------------------------------------------- the body

    /// <summary>
    /// The body goes round with the head, but stays turned to what the hand is on, and leans to it for as much as the
    /// arm is short of it. None of it moves the eyes: only the shoulders go along (OperatorHands).
    /// </summary>
    void Reach(Vector3 eyes, float dt)
    {
        var control = HandOn;
        float want = yaw;
        if (control != null)
        {
            float to = Bearing(control.HandPoint - eyes), most = grabbed != null ? 18f : 40f;
            want = to + Mathf.Clamp(Mathf.DeltaAngle(to, yaw), -most, most);
        }
        bodyYaw = dt > 0f ? Mathf.LerpAngle(bodyYaw, want, 1f - Mathf.Exp((control != null ? -10f : -18f) * dt)) : want;
        Body = Quaternion.Euler(0f, bodyYaw, 0f);

        var goal = Vector3.zero;
        if (control != null)
        {
            float most = MostLean(control);
            float Left(Vector3 from) => OperatorHands.Short(from, Body, control.HandPoint, control.Shape, HandSide);
            float far = Mathf.Min(Left(eyes), most);
            if (far > 0.004f)
            {
                var way = (control.HandPoint - eyes + Vector3.up * 0.27f).normalized;
                way.y = Mathf.Clamp(way.y, -0.35f, 0.3f);
                way = way.normalized;
                // The body doesn't move quite the way the arm points: a little more, for what that leaves.
                for (int i = 0; i < 3; i++) far += Left(eyes + way * far);
                goal = way * Mathf.Min(far + 0.01f, most + 0.12f);
            }
        }
        if (dt > 0f) lean = Vector3.SmoothDamp(lean, goal, ref leanVelocity, control != null ? 0.075f : 0.16f, 6f, dt);
        Head = eyes + lean;
    }

    static float Bearing(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

    float MostLean(PanelControl control) => control.Outward(transform.position).y > 0.5f ? leanIn.x : leanIn.y;

    /// <summary>Which hand it is that is out for something on the desk: 1 the right, -1 the left, 0 for whichever is nearer (OperatorHands).</summary>
    public float HandSide { get; set; }

    /// <summary>Whether a control can be worked from where the operator stands, leaning to it if need be.</summary>
    public bool HandFor(PanelControl control, float slack = 0f)
    {
        var eyes = Eyes();
        // With the body turned to it.
        var body = Quaternion.Euler(0f, Bearing(control.HandPoint - eyes), 0f);
        return OperatorHands.Short(eyes, body, control.HandPoint, control.Shape) <= MostLean(control) + slack;
    }

    // ---------------------------------------------------------------- working the controls

    /// <summary>The buttons and the wheel, over a control in reach or over none.</summary>
    void Work(Mouse mouse, PanelControl aim)
    {
        bool press = mouse.leftButton.wasPressedThisFrame, take = mouse.rightButton.wasPressedThisFrame;
        if (press || take)
        {
            // Nothing is taken out of a hand that a button keeps closed.
            bool free = grabbed == null || by == By.Wheel;
            if (free && aim != null && aim != grabbed && !aim.Sealed && (press || aim.Drags)) Take(aim, By.Button, press);
            // What only the wheel had is held on to by the button from here on.
            else if (grabbed != null)
            {
                if (press && by == By.Wheel && aim == grabbed) grabbed.Click();
                by = By.Button;
            }
        }

        int notches = Notches(mouse);
        if (notches == 0) return;
        bool turns = aim != null && aim.AcceptsScroll && !aim.Sealed;
        if (turns && aim != grabbed && (grabbed == null || by == By.Wheel)) Take(aim, By.Wheel, false);
        if (grabbed != null && grabbed.AcceptsScroll) spun += notches;
        else zoom = Mathf.Clamp(zoom * Mathf.Pow(zoomStep.x, notches), 1f, Mathf.Max(1f, maxZoom));
    }

    /// <summary>What is in the hand, for a frame: turned by the wheel, moved by the mouse, or only held; and let go of.</summary>
    void Held(bool pressed, bool byHand, bool menu, float dt)
    {
        if (grabbed == null) { spun = 0; return; }
        // Walked away from, it slips out of the hand.
        if (menu || !grabbed.isActiveAndEnabled || grabbed.Sealed || !HandFor(grabbed, 0.14f)) { LetGo(); return; }
        if (spun != 0)
        {
            grabbed.Roll(spun);
            rollUntil = Time.time + grabbed.RollHold;
            spun = 0;
        }
        if (by == By.Button && pressed && !byHand) grabbed.Keep(dt);
        grabbed.Hold(sights, hand);
        if (by == By.Wheel ? Time.time >= rollUntil : !pressed && Time.time >= heldUntil) LetGo();
    }

    void Take(PanelControl control, By what, bool click)
    {
        LetGo();
        grabbed = control;
        by = what;
        heldUntil = Time.time + 0.14f;
        rollUntil = Time.time + control.RollHold;
        spun = 0;
        // As it is seen now, straight on: the mouse moves it in this view.
        var eyes = Eyes();
        sights.transform.SetPositionAndRotation(eyes, Quaternion.LookRotation(control.HandPoint - eyes));
        hand = new Vector2(Screen.width, Screen.height) * 0.5f;
        grabbed.Grab(sights, hand);
        if (click) grabbed.Click();
    }

    void LetGo()
    {
        if (grabbed == null) return;
        var control = grabbed;
        grabbed = null;
        by = By.Nothing;
        spun = 0;
        control.Release();
    }

    void Hover(PanelControl control, float dt = 0f)
    {
        aimedFor = control != null && control == hovered ? aimedFor + dt : 0f;
        if (control == hovered) return;
        // From one to the next the hand just goes along.
        bool along = hovered != null && control != null;
        if (hovered != null) hovered.SetHover(false);
        hovered = control;
        if (hovered != null) hovered.SetHover(true);
        if (along) aimedFor = 0.05f;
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

    /// <summary>The control in the middle of the view, near or far, with nothing before it.</summary>
    PanelControl InSight()
    {
        int count = Physics.RaycastNonAlloc(transform.position, transform.forward, hits, maxDistance, ~0, QueryTriggerInteraction.Collide);
        float wall = float.MaxValue, least = float.MaxValue;
        for (int i = 0; i < count; i++)
            if (hits[i].distance < wall && solid.Contains(hits[i].collider)) wall = hits[i].distance;
        PanelControl best = null;
        for (int i = 0; i < count; i++)
        {
            var control = hits[i].collider.GetComponent<PanelControl>();
            // A little slack: a control's collider can sink into what it is mounted on.
            if (control == null || !control.isActiveAndEnabled || hits[i].distance >= least || hits[i].distance >= wall + 0.12f) continue;
            best = control;
            least = hits[i].distance;
        }
        return best;
    }

    // ---------------------------------------------------------------- what is said about it

    /// <summary>The name and setting of what is looked at, beside the middle of the view; of what is held while the eyes are elsewhere, low down, clear of the picture.</summary>
    void Tell(PanelControl aim, bool near, bool byHand, float dt)
    {
        bool menu = FacilityUi.NeedsCursor;
        if (crosshair != null) crosshair.Show(!menu, near, grabbed != null, dt);
        if (hoverLabel == null) return;
        var about = menu ? null : grabbed != null ? grabbed : aim;
        if (about == null) { hoverLabel.text = ""; return; }
        string how = grabbed == null && !near ? "STEP CLOSER" : byHand ? "" : grabbed != null && !grabbed.Drags ? "" : about.Action;
        if (how != "") how = $"  <color={TerminalScreen.Dim}>[{how}]</color>";
        hoverLabel.text = $"<mark=#040A06D8 padding=\"10,10,4,4\">{about.Caption}{how}</mark>";
        float unit = Screen.height / 1080f;
        hoverLabel.rectTransform.position = about == aim
            ? new Vector2(Screen.width * 0.5f + 24f * unit, Screen.height * 0.5f - 18f * unit)
            : new Vector2((Screen.width - hoverLabel.preferredWidth * hoverLabel.rectTransform.lossyScale.x) * 0.5f, Screen.height * 0.1f);
    }

    void OnDisable()
    {
        LetGo();
        Catch(false);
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
