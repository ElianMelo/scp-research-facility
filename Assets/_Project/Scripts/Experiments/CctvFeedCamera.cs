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

    public float FramesPerSecond => framesPerSecond;

    void Awake() => cam = GetComponent<Camera>();

    void Update()
    {
        cam.enabled = false;
        if (Time.unscaledTime < nextFrame) return;
        nextFrame = Time.unscaledTime + 1f / framesPerSecond;
        cam.enabled = Random.value >= dropChance;
    }
}
