using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The seated operator: looks around a little with the mouse, highlights the desk control under
/// the cursor and names it, and works it (left click +1, right click -1, scroll wheel steps).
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
    [SerializeField] float lookDown = 7f;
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
    AudioSource audioSource;
    AudioClip clickClip;
    readonly RaycastHit[] hits = new RaycastHit[16];

    void Awake()
    {
        cam = GetComponent<Camera>();
        restRotation = transform.localRotation;
        restPosition = transform.localPosition;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.volume = 0.5f;
        clickClip = MakeClick();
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
        var turn = Quaternion.Euler(-n.y * (n.y < 0f ? lookDown : lookRange.y), n.x * lookRange.x, 0f);
        var position = restPosition;
        var rotation = restRotation;
        if (leaning) MonitorPose(out position, out rotation);
        float k = 1f - Mathf.Exp(-lookSpeed * 1.6f * Time.deltaTime);
        transform.localPosition = Vector3.Lerp(transform.localPosition, position, k);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, rotation * turn, k);

        var control = ControlUnder(pointer);
        if (control != hovered)
        {
            if (hovered != null) hovered.SetHover(false);
            hovered = control;
            if (hovered != null) hovered.SetHover(true);
        }

        if (hovered != null)
        {
            int direction = 0;
            if (mouse.leftButton.wasPressedThisFrame) direction = 1;
            else if (mouse.rightButton.wasPressedThisFrame) direction = -1;
            else if (hovered.AcceptsScroll)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) direction = scroll > 0 ? 1 : -1;
            }
            if (direction != 0)
            {
                hovered.Interact(direction);
                audioSource.pitch = direction > 0 ? 1f : 0.85f;
                audioSource.PlayOneShot(clickClip);
            }
        }

        if (hoverLabel != null)
        {
            hoverLabel.text = hovered != null ? $"<mark=#040A06D8 padding=\"10,10,4,4\">{hovered.Label}</mark>" : "";
            hoverLabel.rectTransform.position = pointer + new Vector2(18f, -14f);
        }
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
