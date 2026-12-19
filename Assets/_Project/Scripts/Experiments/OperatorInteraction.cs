using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The seated operator: looks around a little with the mouse, highlights the desk control under
/// the cursor and names it, and works it by hand: hold the left button to grab it (buttons go down while held) and move the
/// mouse to drag it (sliders slide, levers throw, knobs turn); the scroll wheel steps it.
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

    Camera cam;
    Quaternion restRotation;
    Vector3 restPosition;
    bool leaning;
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

    /// <summary>The seat: where the head rests, in world space, before it turns or leans. The body sits here.</summary>
    public Vector3 SeatPosition => transform.parent != null ? transform.parent.TransformPoint(restPosition) : restPosition;
    public Quaternion SeatRotation => transform.parent != null ? transform.parent.rotation * restRotation : restRotation;

    void Awake()
    {
        cam = GetComponent<Camera>();
        restRotation = transform.localRotation;
        restPosition = transform.localPosition;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.volume = 0.5f;
        clickClip = MakeClick();
        PanelControl.Feedback = PlayClick;
        if (hoverLabel != null) hoverLabel.text = "";
    }

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        var pointer = mouse.position.ReadValue();

        var keyboard = Keyboard.current;
        if (monitorScreen != null && (mouse.middleButton.wasPressedThisFrame || (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)))
            leaning = !leaning;

        // Head turns towards the cursor near the screen edges, much less when leaning in.
        var n = new Vector2(pointer.x / Mathf.Max(1, Screen.width), pointer.y / Mathf.Max(1, Screen.height)) * 2f - Vector2.one;
        n = Vector2.ClampMagnitude(n, 1.4f) * (leaning ? 0.2f : 1f);
        // While a control is held the head stays put, so the control stays under the hand.
        var turn = grabbed != null ? heldTurn : Quaternion.Euler(-n.y * (n.y < 0f ? lookDown : lookRange.y), n.x * lookRange.x, 0f);
        heldTurn = turn;
        var position = restPosition;
        var rotation = restRotation;
        if (leaning) MonitorPose(out position, out rotation);
        float k = 1f - Mathf.Exp(-lookSpeed * 1.6f * Time.deltaTime);
        transform.localPosition = Vector3.Lerp(transform.localPosition, position, k);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, rotation * turn, k);

        // A held control keeps the hand until the button comes up, wherever the pointer goes.
        if (grabbed != null)
        {
            if (mouse.leftButton.isPressed) grabbed.Hold(cam, pointer);
            else { grabbed.Release(); grabbed = null; }
        }

        var control = grabbed != null ? grabbed : ControlUnder(pointer);
        if (control != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = control;
            if (hovered != null) hovered.SetHover(true);
        }

        if (hovered != null && grabbed == null)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                grabbed = hovered;
                grabbed.Grab(cam, pointer);
            }
            else if (hovered.AcceptsScroll)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    int direction = scroll > 0 ? 1 : -1;
                    hovered.Interact(direction);
                    PlayClick(direction > 0 ? 1f : 0.85f);
                }
            }
        }

        if (hoverLabel != null)
        {
            string gesture = grabbed == null && hovered != null ? $"  <color={TerminalScreen.Dim}>[{hovered.Gesture}]</color>" : "";
            hoverLabel.text = hovered != null ? $"<mark=#040A06D8 padding=\"10,10,4,4\">{hovered.Label}{gesture}</mark>" : "";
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
        float distance = height / 2f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / monitorFill;
        var world = monitorScreen.position - monitorScreen.forward * distance;
        var parent = transform.parent;
        position = parent != null ? parent.InverseTransformPoint(world) : world;
        var look = Quaternion.LookRotation(monitorScreen.forward, monitorScreen.up);
        rotation = parent != null ? Quaternion.Inverse(parent.rotation) * look : look;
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
