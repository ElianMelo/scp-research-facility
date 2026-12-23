using UnityEngine;

/// <summary>
/// The wall round a countermeasure station answering to its setting (the Climate shader, painted on the real
/// wall in a box round the plate): frost or scorched paint, runs of water or curling flakes, acid, crust, oil,
/// ripples or rays, whatever the last test found wrong, each as strongly as it is off. It grows out of the
/// plate's edge, stands until the next test and draws back as the setting comes right, and a vapour goes with
/// it. The station says what it is (CountermeasureStation.Around).
/// </summary>
public class StationClimate : MonoBehaviour
{
    static readonly int SignsId = Shader.PropertyToID("_Signs");

    [SerializeField] Renderer wall;
    [Tooltip("Vapour, smoke or dust that comes off it.")]
    [SerializeField] ParticleSystem vapour;
    [SerializeField] Vector2 half = new Vector2(0.49f, 0.245f);

    Vector4 now;
    Material look;
    float charge;

    /// <summary>What is on the wall now, as the shader takes it.</summary>
    public Vector4 Now => now;

    public void Configure(Renderer box, ParticleSystem puffs, Vector2 plate)
    {
        wall = box; vapour = puffs; half = plate;
    }

    void Awake()
    {
        look = wall.material;
        wall.enabled = false;
    }

    /// <summary>What it should come to. quick: it has been put right, and all of it goes at once.</summary>
    public void Show(Vector4 want, bool quick, float dt)
    {
        for (int i = 0; i < 4; i++)
        {
            // It creeps out, and what is no longer so goes a little quicker. A sign never turns over without going through nothing.
            float to = want[i] * now[i] < 0f ? 0f : want[i];
            bool grows = Mathf.Abs(to) > Mathf.Abs(now[i]);
            now[i] = Mathf.MoveTowards(now[i], to, dt * (quick ? 1.6f : grows ? 0.55f : 0.8f));
        }
        bool any = Mathf.Abs(now.x) + Mathf.Abs(now.y) + Mathf.Abs(now.z) + Mathf.Abs(now.w) > 0.01f;
        if (wall.enabled != any) wall.enabled = any;
        if (any) look.SetVector(SignsId, now);
    }

    /// <summary>Puffs off the edge of the plate: up from the top of it, or down from the bottom.</summary>
    public void Breathe(float perSecond, Color colour, float rise, float size, float seconds, float dt)
    {
        if (vapour == null) return;
        charge += Mathf.Max(0f, perSecond) * dt;
        for (; charge >= 1f; charge -= 1f)
        {
            float x = Random.Range(-half.x, half.x) * 0.95f;
            var from = transform.TransformPoint(new Vector3(x, (rise > 0f ? 1f : -1f) * (half.y - 0.02f), -0.05f));
            vapour.Emit(new ParticleSystem.EmitParams
            {
                position = from,
                velocity = Vector3.up * rise * Random.Range(0.6f, 1.3f) - transform.forward * Random.Range(0.02f, 0.09f) + transform.right * Random.Range(-0.05f, 0.05f),
                startSize = size * Random.Range(0.6f, 1.4f),
                startLifetime = seconds * Random.Range(0.7f, 1.3f),
                startColor = colour,
                rotation = Random.Range(0f, 360f),
            }, 1);
        }
    }
}
