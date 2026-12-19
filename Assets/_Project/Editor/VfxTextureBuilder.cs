using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates the two textures every chamber effect samples, as VFX artists pack them: grayscale
/// masks in separate channels so one texture serves many effects and is tinted in the shader.
///   VFX_Noise (256², tileable): R, G two decorrelated fbm fields (density, and with R a distortion
///     vector), B cellular veins (Worley F2-F1: frost crystals, cracks, radiation veins), A ridged
///     fine fbm (wisps, crawl).
///   VFX_Flow (128², tileable): RG the curl of an fbm potential, a divergence-free flow field so
///     smoke swirls without bunching or thinning; B a slow noise for the flow's phase offset.
/// Both are linear data (no sRGB), uncompressed, repeat-wrapped.
/// </summary>
public static class VfxTextureBuilder
{
    public const string Dir = "Assets/_Project/Textures/VFX";
    public const string NoisePath = Dir + "/VFX_Noise.png";
    public const string FlowPath = Dir + "/VFX_Flow.png";

    [MenuItem("Tools/Experiments/VFX/Generate Noise Textures")]
    public static void GenerateMenu() { Generate(true); Debug.Log("VFX textures generated in " + Dir); }

    /// <summary>Makes the textures if missing (or always, with force) and returns them.</summary>
    public static (Texture2D noise, Texture2D flow) Generate(bool force = false)
    {
        Directory.CreateDirectory(Dir);
        if (force || !File.Exists(NoisePath)) Write(NoisePath, Noise(256));
        if (force || !File.Exists(FlowPath)) Write(FlowPath, Flow(128));
        return (AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath), AssetDatabase.LoadAssetAtPath<Texture2D>(FlowPath));
    }

    static void Write(string path, Texture2D tex)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    static Texture2D Noise(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (float)size, v = y / (float)size;
            float r = Fbm(u, v, 4, 5, 11);
            float g = Fbm(u, v, 4, 5, 37);
            float b = Veins(u, v, 6, 5);
            float a = Ridged(u, v, 8, 4, 73);
            px[y * size + x] = new Color(Contrast(r), Contrast(g), b, a);
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D Flow(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        var px = new Color[size * size];
        float e = 1f / size;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (float)size, v = y / (float)size;
            // Curl of a scalar potential: (dψ/dy, -dψ/dx). Divergence free, so it only swirls.
            float dy = Fbm(u, v + e, 3, 3, 5) - Fbm(u, v - e, 3, 3, 5);
            float dx = Fbm(u + e, v, 3, 3, 5) - Fbm(u - e, v, 3, 3, 5);
            var flow = new Vector2(dy, -dx) / (2f * e);
            flow = flow.normalized * Mathf.Clamp01(flow.magnitude / 4f + 0.35f);
            float phase = Fbm(u, v, 2, 2, 91);
            px[y * size + x] = new Color(flow.x * 0.5f + 0.5f, flow.y * 0.5f + 0.5f, phase, 1f);
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ---------------------------------------------------------------- tileable noise

    static float Contrast(float v) => Mathf.Clamp01((v - 0.5f) * 1.3f + 0.5f);

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    static int Wrap(int i, int period) => ((i % period) + period) % period;

    /// <summary>Gradient noise on a lattice of the given period over the unit square, so it tiles.</summary>
    static float Perlin(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float Dot(int ix, int iy, float dx, float dy)
        {
            float a = Hash(Wrap(ix, period), Wrap(iy, period), seed) * Mathf.PI * 2f;
            return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
        }
        float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        float n00 = Dot(x0, y0, fx, fy), n10 = Dot(x0 + 1, y0, fx - 1, fy);
        float n01 = Dot(x0, y0 + 1, fx, fy - 1), n11 = Dot(x0 + 1, y0 + 1, fx - 1, fy - 1);
        float sx = Fade(fx), sy = Fade(fy);
        return Mathf.Lerp(Mathf.Lerp(n00, n10, sx), Mathf.Lerp(n01, n11, sx), sy) * 0.7071f + 0.5f;
    }

    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += Perlin(u, v, period << o, seed + o * 17) * amp;
            norm += amp;
            amp *= 0.5f;
        }
        return sum / norm;
    }

    static float Ridged(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            float n = 1f - Mathf.Abs(Perlin(u, v, period << o, seed + o * 23) * 2f - 1f);
            sum += n * n * amp;
            norm += amp;
            amp *= 0.5f;
        }
        return Mathf.Clamp01(sum / norm);
    }

    /// <summary>Worley F2 - F1 on a wrapped grid, inverted: bright lines along the cell borders.</summary>
    static float Veins(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        float f1 = 9f, f2 = 9f;
        for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++)
        {
            int gx = cx + i, gy = cy + j;
            int wx = Wrap(gx, cells), wy = Wrap(gy, cells);
            float px = gx + Hash(wx, wy, seed), py = gy + Hash(wx, wy, seed + 1);
            float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            if (d < f1) { f2 = f1; f1 = d; }
            else if (d < f2) f2 = d;
        }
        float edge = Mathf.Clamp01((f2 - f1) * 3.5f);
        return Mathf.Pow(1f - edge, 3f);
    }
}
