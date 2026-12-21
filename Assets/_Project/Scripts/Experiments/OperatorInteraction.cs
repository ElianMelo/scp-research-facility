using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The seated operator: looks around a little with the mouse, highlights the desk control under
/// the cursor and names it, and works it by hand: hold the left button to grab it (buttons go down while held) and move the
/// mouse to drag it (sliders slide, levers throw, knobs turn); the scroll wheel steps it.
/// Away from a control the scroll wheel zooms the view in and out, keeping what is under the cursor there.
/// Space or the middle button leans in to the monitor so the terminal can be read, and back.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OperatorInteraction : MonoBehaviour
{
    [SerializeField] float maxDistance = 3f;
    [Tooltip("Shows the name and value of the control under the cursor.")]
    [SerializeField] TMP_Text hoverLabel;
    [Tooltip("How far the head turns (degrees) when the cursor reaches the left or right edge, and the top edge.")]
    [SerializeField] Vector2 lookRange = new Vector2(7f, 3f);
    [Tooltip("How far the head tilts down (degrees) when the cursor reaches the bottom edge: the seat view frames " +
             "the monitor, and the front row of controls comes into view as the cursor goes down to the desk.")]
    [SerializeField] float lookDown = 10f;
    [SerializeField] float lookSpeed = 3f;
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
    Quaternion heldTurn = Quaternion.identity;
    AudioSource audioSource;
    AudioClip clickClip;
    readonly RaycastHit[] hits = new RaycastHit[16];

    /// <summary>The control under the cursor, or the one held.</summary>
    public PanelControl Hovered => hovered;
    /// <summary>The control held by the left button, if any.</summary>
    public PanelControl Grabbed => grabbed;
    public bool Leaning => leaning;
    public bool Locked => locked;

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
        if (hovered != null) { hovered.SetHover(false); hovered = null; }
        if (monitorScreen != null) leaning = true;
        zoom = 1f;
        if (hoverLabel != null) hoverLabel.text = "";
    }

    /// <summary>The seat: where the head rests, in world space, before it turns or leans. The body sits here.</summary>
    public Vector3 SeatPosition => transform.parent != null ? transform.parent.TransformPoint(restPosition) : restPosition;
    public Quaternion SeatRotation => transform.parent != null ? transform.parent.rotation * restRotation : restRotation;

    void Awake()
    {
        cam = GetComponent<Camera>();
        baseFov = cam.fieldOfView;
        restRotation = transform.localRotation;
        restPosition = transform.localPosition;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.volume = 0.5f;
        clickClip = MakeClick();
        PanelControl.Feedback = PlayClick;
        if (hoverLabel != null) hoverLabel.text = "";
        posePosition = restPosition;
        poseRotation = restRotation;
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
        }

        // Head turns towards the cursor near the screen edges, much less when leaning in.
        var n = new Vector2(pointer.x / Mathf.Max(1, Screen.width), pointer.y / Mathf.Max(1, Screen.height)) * 2f - Vector2.one;
        n = Vector2.ClampMagnitude(n, 1.4f);
        float reach = leaning ? 0.2f : 1f;
        float pitch = n.y * (n.y < 0f ? lookDown : lookRange.y) * reach;
        float yaw = n.x * lookRange.x * reach;
        float fov = ZoomedFov(zoom);
        // While a control is held the head stays put, so the control stays under the hand.
        var turn = locked ? Quaternion.identity : grabbed != null || captured ? heldTurn : LookTurn(n, pitch, yaw, fov);
        heldTurn = turn;
        var position = restPosition;
        var rotation = restRotation;
        if (leaning) MonitorPose(out position, out rotation);
        float k = 1f - Mathf.Exp(-lookSpeed * (locked ? 3f : 1.6f) * Time.deltaTime);
        posePosition = Vector3.Lerp(posePosition, position, k);
        poseRotation = Quaternion.Slerp(poseRotation, rotation * turn, k);
        // The offset is in the head's own axes; its local rotation takes it to the parent's.
        transform.localPosition = posePosition + poseRotation * shakeOffset;
        transform.localRotation = poseRotation * Quaternion.Euler(shakeEuler);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, k);

        // A held control keeps the hand until the button comes up, wherever the pointer goes.
        if (grabbed != null)
        {
            if (mouse.leftButton.isPressed) grabbed.Hold(cam, pointer);
            else { grabbed.Release(); grabbed = null; }
        }

        if (captured && grabbed != null) { grabbed.Release(); grabbed = null; }
        var control = grabbed != null ? grabbed : captured ? null : ControlUnder(pointer);
        if (control != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = control;
            if (hovered != null) hovered.SetHover(true);
        }

        if (grabbed == null && !captured)
        {
            if (hovered != null && mouse.leftButton.wasPressedThisFrame)
            {
                grabbed = hovered;
                grabbed.Grab(cam, pointer);
            }
            else
            {
                // The wheel steps the control under the cursor; anywhere else it zooms.
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    int direction = scroll > 0 ? 1 : -1;
                    if (hovered != null && hovered.AcceptsScroll)
                    {
                        hovered.Interact(direction);
                        PlayClick(direction > 0 ? 1f : 0.85f);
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
                string gesture = grabbed == null ? $"  <color={TerminalScreen.Dim}>[{hovered.Gesture}]</color>" : "";
                text = $"<mark=#040A06D8 padding=\"10,10,4,4\">{hovered.Label}{gesture}</mark>";
            }
            hoverLabel.text = text;
            hoverLabel.rectTransform.position = pointer + new Vector2(18f, -14f);
        }
    }

    void OnDisable()
    {
        if (grabbed != null) { grabbed.Release(); grabbed = null; }
        if (PanelControl.Feedback == (System.Action<float>)PlayClick) PanelControl.Feedback = null;
    }

    void PlayClick(float pitch)
    {
        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clickClip);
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
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var control = hits[i].collider.GetComponent<PanelControl>();
            if (control != null && control.isActiveAndEnabled && hits[i].distance < bestDistance)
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
