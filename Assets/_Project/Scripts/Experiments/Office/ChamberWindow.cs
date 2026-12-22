using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The experiment room, seen from the control room far down the hall. Its window glows with what the
/// chamber's own camera sees (blurred by thick frosted glass, ChamberGlass), and the light it throws
/// down the hall is the average of that picture: a fire in the chamber reddens the hall, a flash
/// bleaches it, and when the chamber's lamps fail it goes dark out there too. The beacon over it
/// turns while a session runs. Now and then the shape of the subject stands right behind the glass.
/// </summary>
public class ChamberWindow : MonoBehaviour
{
    static readonly int FigureId = Shader.PropertyToID("_Figure");
    static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] ExperimentController experiment;
    [SerializeField] RenderTexture feed;
    [SerializeField] Renderer glass;
    [SerializeField] Light spill;
    [SerializeField] Light beacon;
    [SerializeField] Renderer beaconLens;
    [SerializeField] float spillStrength = 14f;

    RenderTexture small;
    bool reading;
    Color seen = new Color(0.1f, 0.12f, 0.1f), shown;
    MaterialPropertyBlock block;
    float glassLevel;
    float figure, figureWant, figureX = 0.5f, figureUntil;
    float nextRead;

    public Vector3 Point => glass != null ? glass.bounds.center : transform.position;
    /// <summary>The average colour of the chamber's picture.</summary>
    public Color Glow => shown;

    public void Configure(ExperimentController e, RenderTexture picture) { experiment = e; feed = picture; }

    public void ConfigureScene(Renderer window, Light light, Light turning, Renderer lens)
    {
        glass = window; spill = light; beacon = turning; beaconLens = lens;
    }

    void Awake()
    {
        block = new MaterialPropertyBlock();
        glassLevel = glass != null ? glass.sharedMaterial.GetFloat(IntensityId) : 1f;
        small = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGB32) { name = "ChamberGlow" };
    }

    void OnDestroy()
    {
        if (small != null) small.Release();
    }

    /// <summary>The subject's shape comes up to the glass, or steps away from it.</summary>
    public void Stand(bool there, float seconds = 6f)
    {
        figureWant = there ? 1f : 0f;
        figureUntil = Time.time + seconds;
        if (there && figure < 0.05f) figureX = Random.Range(0.35f, 0.65f);
    }

    void Update()
    {
        float t = Time.time, dt = Time.deltaTime;
        if (feed != null && !reading && t >= nextRead && SystemInfo.supportsAsyncGPUReadback)
        {
            nextRead = t + 0.1f;
            reading = true;
            // Halved a few times over by the hardware's filter, then read back a frame or two later.
            var mid = RenderTexture.GetTemporary(40, 30, 0, small.format);
            mid.filterMode = FilterMode.Bilinear;
            Graphics.Blit(feed, mid);
            Graphics.Blit(mid, small);
            RenderTexture.ReleaseTemporary(mid);
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, Read);
        }
        shown = Color.Lerp(shown, seen, 1f - Mathf.Exp(-10f * dt));
        bool running = experiment != null && experiment.IsRunning;
        if (spill != null)
        {
            // Its brightness is the picture's; its colour is pushed a little, or everything reads grey.
            float level = Mathf.Max(shown.r, Mathf.Max(shown.g, shown.b));
            var colour = level > 0.001f ? shown / level : Color.white;
            float grey = (colour.r + colour.g + colour.b) / 3f;
            spill.color = new Color(Mathf.Clamp01(grey + (colour.r - grey) * 1.6f), Mathf.Clamp01(grey + (colour.g - grey) * 1.6f), Mathf.Clamp01(grey + (colour.b - grey) * 1.6f));
            spill.intensity = spillStrength * (0.12f + level * 1.6f) * (1f - 0.6f * figure);
        }

        if (figureWant > 0f && t >= figureUntil) figureWant = 0f;
        figure = Mathf.MoveTowards(figure, figureWant, dt * (figureWant > figure ? 0.7f : 1.6f));
        if (glass != null)
        {
            float sway = Mathf.Sin(t * 0.5f) * 0.012f;
            block.SetVector(FigureId, new Vector4(figureX + sway, 0.26f, 0.86f, figure));
            block.SetFloat(IntensityId, glassLevel);
            glass.SetPropertyBlock(block);
        }

        if (beacon != null)
        {
            beacon.transform.rotation = Quaternion.Euler(12f, t * 200f, 0f);
            bool lit = running || (experiment != null && (experiment.InBreach || experiment.ContainmentLost));
            beacon.enabled = lit;
            if (beaconLens != null)
            {
                block.Clear();
                block.SetColor(BaseColorId, beacon.color * (lit ? 2.2f : 0.06f));
                beaconLens.SetPropertyBlock(block);
                block.Clear();
            }
        }
    }

    void Read(AsyncGPUReadbackRequest request)
    {
        reading = false;
        if (this == null || request.hasError) return;
        var pixels = request.GetData<Color32>();
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < pixels.Length; i++) sum += new Vector3(pixels[i].r, pixels[i].g, pixels[i].b);
        sum /= Mathf.Max(1, pixels.Length) * 255f;
        seen = new Color(sum.x, sum.y, sum.z);
    }
}
