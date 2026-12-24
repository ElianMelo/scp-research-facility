using UnityEngine;

/// <summary>The mainframe's little lamps, which go on and off as it works: quietly, a few at a time.</summary>
public class MenuLamps : MonoBehaviour
{
    static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    [SerializeField] Renderer[] lamps;

    Color[] full;
    float[] level;
    bool[] on;
    float next;
    MaterialPropertyBlock block;

    public void Configure(Renderer[] all) => lamps = all;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        full = new Color[lamps.Length];
        level = new float[lamps.Length];
        on = new bool[lamps.Length];
        for (int i = 0; i < lamps.Length; i++) { full[i] = lamps[i].sharedMaterial.GetColor(Emission); on[i] = Random.value < 0.55f; }
    }

    void Update()
    {
        if (Time.unscaledTime > next)
        {
            next = Time.unscaledTime + (GameSettings.CalmLights.On ? 1.6f : Random.Range(0.12f, 0.5f));
            for (int k = 0; k < 3; k++) { int i = Random.Range(0, on.Length); on[i] = !on[i]; }
        }
        for (int i = 0; i < lamps.Length; i++)
        {
            float to = on[i] ? 1f : 0.04f;
            if (Mathf.Approximately(level[i], to)) continue;
            level[i] = Mathf.MoveTowards(level[i], to, Time.unscaledDeltaTime * 7f);
            lamps[i].GetPropertyBlock(block);
            block.SetColor(Emission, full[i] * level[i]);
            lamps[i].SetPropertyBlock(block);
        }
    }
}
