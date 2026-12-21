using UnityEngine;

/// <summary>
/// Renders a security camera at a low frame rate, like an old CCTV feed, with the odd dropped
/// frame. The camera draws into its target texture only on the frames it is enabled.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CctvFeedCamera : MonoBehaviour
{
    [SerializeField] float framesPerSecond = 12f;
    [Range(0f, 0.5f)]
    [SerializeField] float dropChance = 0.06f;

    Camera cam;
    float nextFrame;

    public float FramesPerSecond
    {
        get => framesPerSecond;
        set => framesPerSecond = Mathf.Max(1f, value);
    }

    /// <summary>The chance each frame is dropped, 0 to 0.5.</summary>
    public float DropChance
    {
        get => dropChance;
        set => dropChance = Mathf.Clamp(value, 0f, 0.5f);
    }

    void Awake() => cam = GetComponent<Camera>();

    /// <summary>Draws a frame at the next update, whatever the frame rate.</summary>
    public void RenderNow() => nextFrame = 0f;

    void Update()
    {
        cam.enabled = false;
        if (Time.unscaledTime < nextFrame) return;
        nextFrame = Time.unscaledTime + 1f / framesPerSecond;
        cam.enabled = Random.value >= dropChance;
    }
}
