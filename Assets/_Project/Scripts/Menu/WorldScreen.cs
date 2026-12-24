using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// A flat screen of the game that stands in the menu's room as a real tube: a canvas far below the world, filmed by a
/// camera of its own onto the curved glass of a television or a monitor (CrtScreen). The mouse is on it where the ray
/// through the pointer meets the glass, so whatever is written for a flat screen works on it: give it Pointer for the
/// mouse. It is only filmed while Live is on; after that the glass keeps the last picture.
/// </summary>
public class WorldScreen : MonoBehaviour
{
    const int UiLayer = 5;
    /// <summary>Where the pointer is when it is not on the glass.</summary>
    static readonly Vector2 Away = new Vector2(-1e5f, -1e5f);
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), PowerId = Shader.PropertyToID("_Power"), GlitchId = Shader.PropertyToID("_Glitch");

    [SerializeField] Vector2Int size = new Vector2Int(1440, 1080);
    [Tooltip("How much finer than its layout the picture is drawn.")]
    [SerializeField] float finer = 1.25f;
    [Tooltip("Each screen has its own place under the world.")]
    [SerializeField] int number;
    [SerializeField] Renderer glass;
    [SerializeField] MeshCollider touch;
    [Tooltip("Lights the things in front of the tube with what is on it.")]
    [SerializeField] Light shine;

    RectTransform root;
    Camera film;
    RenderTexture picture;
    Material tube;
    Vector2 last = Away;
    float power = 1f, glitch, shineLevel;

    public void Configure(Vector2Int layout, float fineness, int place, Renderer pane, MeshCollider surface, Light light)
    {
        size = layout; finer = fineness; number = place; glass = pane; touch = surface; shine = light;
    }

    public Renderer Glass => glass;

    /// <summary>What to build the screen on: size's pixels from its top left corner.</summary>
    public RectTransform Root { get { Ensure(); return root; } }

    /// <summary>Whether its picture is being drawn.</summary>
    public bool Live
    {
        get => film != null && film.enabled;
        set { Ensure(); film.enabled = value; }
    }

    /// <summary>The tube: 0 dark, 1 on.</summary>
    public float Power { get => power; set { Ensure(); power = value; tube.SetFloat(PowerId, value); } }

    /// <summary>The picture tears for a moment, as when a channel is changed.</summary>
    public void Tear(float amount = 0.8f) { if (GameSettings.CalmLights.On) amount *= 0.25f; glitch = Mathf.Max(glitch, amount); }

    void Ensure()
    {
        if (root != null) return;
        // Its lower left corner is at a round place, so that a point on it is the corner and the pixels.
        var corner = new Vector3(4000f * number, -4000f, 0f);
        var go = new GameObject(name + "_Screen", typeof(RectTransform)) { layer = UiLayer };
        root = (RectTransform)go.transform;
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        root.pivot = Vector2.zero;
        root.sizeDelta = size;
        root.position = corner;

        picture = new RenderTexture(Mathf.RoundToInt(size.x * finer), Mathf.RoundToInt(size.y * finer), 24, RenderTextureFormat.Default)
        {
            name = name, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp,
        };
        film = new GameObject(name + "_Film").AddComponent<Camera>();
        film.transform.position = corner + new Vector3(size.x * 0.5f, size.y * 0.5f, -50f);
        film.orthographic = true;
        film.orthographicSize = size.y * 0.5f;
        film.aspect = (float)size.x / size.y;
        film.nearClipPlane = 1f;
        film.farClipPlane = 100f;
        film.cullingMask = 1 << UiLayer;
        film.clearFlags = CameraClearFlags.SolidColor;
        film.backgroundColor = Color.black;
        film.targetTexture = picture;
        film.depth = -10f - number;
        var data = film.GetUniversalAdditionalCameraData();
        data.renderShadows = false;
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        canvas.worldCamera = film;

        tube = glass.material;
        tube.SetTexture(BaseMap, picture);
        if (shine != null) shineLevel = shine.intensity;
    }

    void Awake() => Ensure();

    void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
        if (film != null) Destroy(film.gameObject);
        if (picture != null) picture.Release();
        if (tube != null) Destroy(tube);
    }

    void Update()
    {
        glitch = Mathf.MoveTowards(glitch, 0f, Time.unscaledDeltaTime * 2.4f);
        tube.SetFloat(GlitchId, glitch * glitch);
        if (shine != null) shine.intensity = shineLevel * power * (1f - 0.3f * glitch);
    }

    /// <summary>Where the mouse is on the screen, in the canvas's own place, as the flat screens want it. While a button is down it stays at the edge it left by.</summary>
    public Vector2 Pointer(Camera eye)
    {
        var mouse = Mouse.current;
        if (mouse == null || eye == null) return Away;
        if (touch.Raycast(eye.ScreenPointToRay(mouse.position.ReadValue()), out var hit, 20f))
            return last = (Vector2)root.position + Vector2.Scale(hit.textureCoord, size);
        if (!mouse.leftButton.isPressed) last = Away;
        return last;
    }
}
