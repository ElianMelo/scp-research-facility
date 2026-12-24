using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The mark in the middle of the view: a faint dot, that opens into a ring over something the hand can reach
/// and closes on it while it is held.
/// </summary>
public class OperatorCrosshair : MonoBehaviour
{
    RawImage dot, ring;
    Texture2D disc, circle;
    float open, held;

    public static OperatorCrosshair Make(Transform canvas)
    {
        var go = new GameObject("Crosshair", typeof(RectTransform));
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas, false);
        var mark = go.AddComponent<OperatorCrosshair>();
        mark.disc = Round(0f);
        mark.circle = Round(0.74f);
        mark.ring = mark.Part("Ring", mark.circle);
        mark.dot = mark.Part("Dot", mark.disc);
        mark.Show(false, false, false, 1f);
        return mark;
    }

    RawImage Part(string name, Texture2D look)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
        image.gameObject.layer = gameObject.layer;
        image.transform.SetParent(transform, false);
        image.texture = look;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>A disc with a soft edge, or a ring of it from so far out.</summary>
    static Texture2D Round(float hole)
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Crosshair", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude / (size * 0.5f - 2f);
                float a = Mathf.Clamp01((1f - r) * 14f) * (hole > 0f ? Mathf.Clamp01((r - hole) * 14f) : 1f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    /// <summary>Set every frame: whether it is there at all, over something in reach, and holding something.</summary>
    public void Show(bool on, bool over, bool holding, float dt)
    {
        open = Mathf.MoveTowards(open, on && (over || holding) ? 1f : 0f, dt * 9f);
        held = Mathf.MoveTowards(held, on && holding ? 1f : 0f, dt * 9f);
        dot.enabled = on;
        ring.enabled = on && open > 0.01f;
        if (!on) return;
        float unit = Mathf.Max(0.6f, Screen.height / 1080f);
        dot.rectTransform.sizeDelta = Vector2.one * (Mathf.Lerp(5f, 4f, open) * unit);
        ring.rectTransform.sizeDelta = Vector2.one * (Mathf.Lerp(Mathf.Lerp(8f, 24f, open), 15f, held) * unit);
        dot.color = new Color(0.85f, 1f, 0.88f, Mathf.Lerp(0.42f, 0.9f, open));
        ring.color = new Color(0.72f, 0.97f, 0.76f, 0.75f * open);
    }

    void OnDestroy()
    {
        Destroy(disc);
        Destroy(circle);
    }
}
