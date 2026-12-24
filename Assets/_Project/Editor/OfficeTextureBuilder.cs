using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tileable surfaces for the parts of the control rooms that are built rather than modelled (window
/// frames, ceilings, hall floors), and the masks for their dirty glass. All are generated, so their
/// scale and wear can be tuned here:
///   Office_Metal     painted steel, chipped to rust (alpha: smoothness), with a normal map
///   Office_Concrete  stained concrete with cracks and standing water, the wet parts smooth
///   Office_Ceiling   ceiling panels, water-stained
///   Office_Enamel    the desks' hammered enamel, scratched, chipped to bare steel along its use (alpha: smoothness)
///   Office_Wear      fine scratches, grease and dust over a control, near white to be tinted (alpha: smoothness)
///   Office_Glass     R film of grime, G runs down the pane, B scratches, A dust
///   Office_Prints    R a hand pressed on the pane (its fingers too long), G claw marks
///   Office_Cork      pressed cork for the menu's case board, a metre to the tile, made on its own
/// </summary>
public static class OfficeTextureBuilder
{
    const string Dir = "Assets/_Project/Textures/Office";

    public static Texture2D Load(string name)
    {
        var path = $"{Dir}/{name}.png";
        if (!File.Exists(path)) { if (name.StartsWith("Office_Cork")) Surface("Office_Cork", 1024, 1.5f, Cork); else Generate(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    [MenuItem("Tools/Experiments/Generate Office Textures")]
    public static void Generate()
    {
        Directory.CreateDirectory(Dir);
        const int n = 512;
        Surface("Office_Metal", n, 1.6f, Metal);
        Surface("Office_Concrete", n, 1.2f, Concrete);
        Surface("Office_Ceiling", n, 1.4f, CeilingPanel);
        Surface("Office_Enamel", 1024, 0.9f, Enamel);
        Surface("Office_Wear", 1024, 0.5f, Wear);
        Write("Office_Glass", Fill(n, (u, v) => new Color(
            Smooth(0.35f, 0.85f, Fbm(u, v, 3, 5, 3)),
            Runs(u, v),
            Mathf.Pow(Ridged(u, v * 0.98f, 12, 3, 21), 9f),
            Smooth(0.55f, 0.8f, Fbm(u, v, 24, 3, 9)))), false, false);
        Write("Office_Prints", Fill(256, (u, v) => new Color(Hand(u, v), Claws(u, v), 0f, 1f)), false, false);
    }

    // ---------------------------------------------------------------- surfaces

    /// <summary>Granules of all sizes and browns pressed together, dark where they meet, bleached and stained in patches.</summary>
    static (Color colour, float height) Cork(float u, float v)
    {
        // A coarse grain with a finer one in the gaps between; which granule a point is in is the nearest of a jittered grid.
        (float edge, float id, float kind) Grain(int cells, int seed)
        {
            float x = u * cells, y = v * cells, first = 9f, second = 9f, id = 0f, kind = 0f;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = ((cx + i) % cells + cells) % cells, gy = ((cy + j) % cells + cells) % cells;
                    float px = cx + i + Hash(gx, gy, seed), py = cy + j + Hash(gx, gy, seed + 1);
                    float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (d < first) { second = first; first = d; id = Hash(gx, gy, seed + 2); kind = Hash(gx, gy, seed + 3); }
                    else if (d < second) second = d;
                }
            return (second - first, id, kind);
        }
        var big = Grain(120, 400);
        var small = Grain(260, 440);
        bool fine = big.kind < 0.45f;
        float edge = Smooth(0.02f, 0.3f, fine ? small.edge : big.edge), id = fine ? small.id : big.id;
        var c = Color.Lerp(new Color(0.5f, 0.32f, 0.17f), new Color(0.72f, 0.51f, 0.3f), id);
        float dark = fine ? small.kind : (big.kind - 0.45f) / 0.55f;
        if (dark > 0.86f) c = Color.Lerp(new Color(0.23f, 0.12f, 0.06f), new Color(0.36f, 0.2f, 0.1f), id);
        else if (dark < 0.07f) c = new Color(0.8f, 0.63f, 0.42f);
        c *= Mathf.Lerp(0.62f, 1f, edge) * Mathf.Lerp(0.8f, 1.12f, Fbm(u, v, 3, 4, 460));
        // An old spill, and what years of pins have left.
        c = Color.Lerp(c, c * new Color(0.62f, 0.5f, 0.4f), 0.6f * Smooth(0.62f, 0.7f, Fbm(u, v, 2, 4, 470)));
        float hole = Hash(Mathf.FloorToInt(u * 400f), Mathf.FloorToInt(v * 400f), 480) > 0.9993f ? 1f : 0f;
        c = Color.Lerp(c, new Color(0.08f, 0.05f, 0.03f), hole);
        c.a = 0.12f;
        return (c, edge * (0.6f + 0.4f * id) * (dark > 0.86f ? 0.6f : 1f) - hole);
    }

    static (Color colour, float height) Metal(float u, float v)
    {
        float broad = Fbm(u, v, 3, 5, 11), fine = Fbm(u, v, 16, 4, 31);
        // Chipped only here and there: a few scabs with a stained rim, not a camouflage of them.
        float wear = broad * 0.62f + fine * 0.45f;
        float chips = Smooth(0.69f, 0.73f, wear);
        float edge = Smooth(0.6f, 0.7f, wear) - chips;
        var paint = Color.Lerp(new Color(0.52f, 0.53f, 0.5f), new Color(0.68f, 0.68f, 0.64f), Fbm(u, v, 6, 4, 5));
        var rust = Color.Lerp(new Color(0.3f, 0.17f, 0.1f), new Color(0.5f, 0.28f, 0.15f), fine);
        var c = Color.Lerp(paint, rust, chips);
        c = Color.Lerp(c, new Color(0.42f, 0.31f, 0.21f), edge * 0.55f);
        // Grime over the paint.
        c *= Mathf.Lerp(0.72f, 1.06f, Fbm(u, v, 5, 5, 77));
        c *= 1f - 0.35f * Runs(u, v);
        c.a = Mathf.Lerp(0.5f, 0.16f, Mathf.Max(chips, Runs(u, v) * 0.5f));
        return (c, (1f - chips) * 0.16f + fine * 0.05f);
    }

    static (Color, float) Enamel(float u, float v)
    {
        float broad = Fbm(u, v, 3, 5, 111), fine = Fbm(u, v, 48, 3, 131), pits = Fbm(u, v, 90, 2, 137);
        float scratch = Scratches(u, v, 0, 80, 0.0011f), scuff = Scratches(u, v, 200, 60, 0.0022f) * Smooth(0.4f, 0.65f, fine);
        // Bare metal where it is knocked and rubbed; round each chip the primer shows.
        float knock = broad * 0.3f + Fbm(u, v, 26, 5, 151) * 0.8f;
        float chip = Smooth(0.805f, 0.815f, knock), primer = Smooth(0.785f, 0.795f, knock) - chip;
        var c = Color.Lerp(new Color(0.6f, 0.6f, 0.58f), new Color(0.72f, 0.72f, 0.69f), Fbm(u, v, 5, 4, 141));
        // A mug stood here, more than once.
        float ring = Mathf.Max(MugRing(u, v, 0.27f, 0.62f, 0.052f, 3), MugRing(u, v, 0.31f, 0.58f, 0.052f, 5) * 0.7f);
        float grime = Smooth(0.36f, 0.9f, Fbm(u, v, 5, 7, 161) * 0.75f + fine * 0.25f);
        c *= Mathf.Lerp(1.04f, 0.66f, grime);
        c = Color.Lerp(c, new Color(0.23f, 0.15f, 0.08f), ring * 0.5f);
        c = Color.Lerp(c, new Color(0.42f, 0.24f, 0.16f), primer * 0.85f);
        c = Color.Lerp(c, Color.Lerp(new Color(0.34f, 0.33f, 0.31f), new Color(0.4f, 0.24f, 0.13f), fine), chip);
        c = Color.Lerp(c, new Color(0.86f, 0.85f, 0.8f), Mathf.Max(scratch * 0.5f, scuff * 0.28f) * (1f - chip));
        c.a = Mathf.Clamp01(Mathf.Lerp(0.62f, 0.3f, grime) - ring * 0.15f - scuff * 0.2f + scratch * 0.12f - chip * 0.12f + (fine - 0.5f) * 0.12f);
        return (c, (1f - chip) * 0.22f + pits * 0.07f - scratch * 0.06f);
    }

    static (Color, float) Wear(float u, float v)
    {
        float fine = Fbm(u, v, 40, 4, 211);
        float scratch = Scratches(u, v, 500, 130, 0.0009f);
        float grease = Smooth(0.38f, 0.85f, Fbm(u, v, 7, 6, 221) * 0.7f + fine * 0.3f), dust = Smooth(0.5f, 0.8f, Fbm(u, v, 9, 5, 231));
        float value = Mathf.Lerp(0.84f, 0.98f, fine) * Mathf.Lerp(1f, 0.74f, grease);
        var c = new Color(value, value * 0.985f, value * 0.95f);
        c = Color.Lerp(c, new Color(1f, 0.97f, 0.9f), scratch * 0.4f);
        c.a = Mathf.Clamp01(0.86f - dust * 0.34f + grease * 0.1f - scratch * 0.25f + (fine - 0.5f) * 0.14f);
        return (c, fine * 0.06f - scratch * 0.12f);
    }

    /// <summary>Straight scratches of every length and direction, thinning out to their ends; tileable.</summary>
    static float Scratches(float u, float v, int seed, int count, float width)
    {
        float most = 0f;
        for (int i = 0; i < count; i++)
        {
            float x = Hash(i, 1, seed + 7), y = Hash(i, 2, seed + 7), a = Hash(i, 3, seed + 7) * Mathf.PI;
            float half = Mathf.Lerp(0.015f, 0.13f, Mathf.Pow(Hash(i, 4, seed + 7), 2.5f)), deep = Mathf.Lerp(0.25f, 1f, Hash(i, 5, seed + 7));
            float dx = u - x, dy = v - y;
            dx -= Mathf.Round(dx); dy -= Mathf.Round(dy);
            float along = dx * Mathf.Cos(a) + dy * Mathf.Sin(a);
            if (along > half || along < -half) continue;
            float across = Mathf.Abs(dy * Mathf.Cos(a) - dx * Mathf.Sin(a) + along * along * 0.25f);
            if (across > width) continue;
            most = Mathf.Max(most, (1f - across / width) * (1f - Mathf.Abs(along) / half) * deep);
        }
        return Mathf.Clamp01(most * 1.6f);
    }

    static float MugRing(float u, float v, float x, float y, float radius, int seed)
    {
        float d = Mathf.Sqrt((u - x) * (u - x) + (v - y) * (v - y));
        return Mathf.Clamp01(1f - Mathf.Abs(d - radius) / 0.004f) * Smooth(0.35f, 0.65f, Fbm(u, v, 6, 3, seed + 171));
    }

    static (Color, float) Concrete(float u, float v)
    {
        float broad = Fbm(u, v, 2, 5, 41), fine = Fbm(u, v, 24, 4, 61);
        float crack = Mathf.Pow(Ridged(u, v, 5, 4, 71), 14f);
        float wet = Smooth(0.56f, 0.66f, Fbm(u, v, 2, 4, 83));
        var c = Color.Lerp(new Color(0.27f, 0.27f, 0.25f), new Color(0.47f, 0.46f, 0.42f), broad * 0.7f + fine * 0.3f);
        c = Color.Lerp(c, new Color(0.24f, 0.18f, 0.12f), Smooth(0.55f, 0.75f, Fbm(u, v, 4, 4, 91)) * 0.6f);
        c *= (1f - 0.7f * crack) * (1f - 0.5f * wet);
        c.a = Mathf.Lerp(0.18f + fine * 0.12f, 0.93f, wet);
        return (c, Mathf.Lerp(fine * 0.35f - crack * 0.6f, 0f, wet));
    }

    static (Color, float) CeilingPanel(float u, float v)
    {
        // Two panels each way over the tile.
        float px = Mathf.Abs(Mathf.Repeat(u * 2f, 1f) - 0.5f) * 2f, py = Mathf.Abs(Mathf.Repeat(v * 2f, 1f) - 0.5f) * 2f;
        float seam = Smooth(0.955f, 0.985f, Mathf.Max(px, py));
        float stain = Fbm(u, v, 3, 4, 17), ring = Mathf.Clamp01(1f - Mathf.Abs(stain - 0.6f) * 26f);
        float holes = Smooth(0.6f, 0.8f, Fbm(u, v, 40, 2, 23));
        var c = Color.Lerp(new Color(0.42f, 0.41f, 0.37f), new Color(0.27f, 0.2f, 0.13f), Smooth(0.52f, 0.64f, stain) * 0.7f);
        c = Color.Lerp(c, new Color(0.17f, 0.11f, 0.06f), ring * 0.6f);
        c *= (1f - 0.75f * seam) * (1f - 0.22f * holes);
        c.a = 0.1f;
        return (c, (1f - seam) * 0.35f - holes * 0.04f);
    }

    /// <summary>Dirty water that ran down and dried: thin columns broken along their length.</summary>
    static float Runs(float u, float v)
    {
        float column = Mathf.Pow(Ridged(u, 0.5f, 14, 3, 51), 5f);
        return column * Smooth(0.35f, 0.7f, Fbm(u, v * 1f, 3, 3, 57));
    }

    // ---------------------------------------------------------------- marks on the glass

    static float Hand(float u, float v)
    {
        // Heel and pads of the palm press hardest; its hollow hardly touches.
        float shake = (Fbm(u, v, 9, 3, 3) - 0.5f) * 0.03f;
        float x = u + shake, y = v - shake;
        float m = Soft(x, y, 0.38f, 0.2f, 0.4f, 0.35f, 0.075f);                             // under the little finger
        m = Mathf.Max(m, Soft(x, y, 0.56f, 0.17f, 0.55f, 0.27f, 0.082f));                   // heel of the thumb
        m = Mathf.Max(m, Soft(x, y, 0.36f, 0.37f, 0.6f, 0.35f, 0.055f));                    // roots of the fingers
        m = Mathf.Max(m, 0.45f * Soft(x, y, 0.47f, 0.2f, 0.48f, 0.33f, 0.12f));
        // Fingers, far too long: root, tip, thickness.
        m = Mathf.Max(m, Finger(x, y, 0.35f, 0.41f, 0.24f, 0.8f, 0.03f));
        m = Mathf.Max(m, Finger(x, y, 0.44f, 0.43f, 0.42f, 0.94f, 0.032f));
        m = Mathf.Max(m, Finger(x, y, 0.53f, 0.42f, 0.58f, 0.9f, 0.031f));
        m = Mathf.Max(m, Finger(x, y, 0.61f, 0.38f, 0.74f, 0.75f, 0.026f));
        m = Mathf.Max(m, Finger(x, y, 0.62f, 0.22f, 0.86f, 0.45f, 0.034f));
        // Smeared, and broken by the skin's own lines.
        return Mathf.Clamp01(m) * Mathf.Lerp(0.35f, 1f, Fbm(u, v, 12, 4, 5)) * (0.82f + 0.18f * Mathf.Sin((u * 1.3f + v) * 330f));
    }

    static float Soft(float u, float v, float x0, float y0, float x1, float y1, float r)
    {
        var a = new Vector2(x0, y0);
        var d = new Vector2(x1, y1) - a;
        var p = new Vector2(u, v) - a;
        return Smooth(r, r * 0.35f, (p - d * Mathf.Clamp01(Vector2.Dot(p, d) / d.sqrMagnitude)).magnitude);
    }

    static float Finger(float u, float v, float x0, float y0, float x1, float y1, float r)
    {
        var a = new Vector2(x0, y0);
        var d = new Vector2(x1, y1) - a;
        var p = new Vector2(u, v) - a;
        float t = Mathf.Clamp01(Vector2.Dot(p, d) / d.sqrMagnitude);
        // Three pads, fading at the joints; the tip is the fattest.
        float pad = 0.4f + 0.6f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 3f * Mathf.PI)), 0.6f);
        if (t > 0.98f) pad = 1f;
        float width = r * Mathf.Lerp(0.9f, 1.25f, Smooth(0.75f, 1f, t));
        return Smooth(width, width * 0.4f, (p - d * t).magnitude) * pad;
    }

    static float Claws(float u, float v)
    {
        float m = 0f;
        for (int i = 0; i < 4; i++)
        {
            float t = v, bend = Mathf.Sin(t * 2.2f + i * 0.4f) * 0.05f;
            float x = 0.24f + i * 0.17f + bend + (Fbm(0.13f * i, v, 6, 2, 7) - 0.5f) * 0.03f;
            float width = 0.012f * Mathf.Sin(Mathf.Clamp01((t - 0.05f - i * 0.03f) / 0.85f) * Mathf.PI);
            m = Mathf.Max(m, width > 0f ? Smooth(width, width * 0.3f, Mathf.Abs(u - x)) : 0f);
        }
        return m;
    }

    // ---------------------------------------------------------------- writing

    static Texture2D Fill(int size, System.Func<float, float, Color> at)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        var px = new Color[size * size];
        System.Threading.Tasks.Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++) px[y * size + x] = at((x + 0.5f) / size, (y + 0.5f) / size);
        });
        tex.SetPixels(px);
        return tex;
    }

    static void Surface(string name, int size, float bump, System.Func<float, float, (Color colour, float height)> at)
    {
        var height = new float[size * size];
        Write(name, Fill(size, (u, v) =>
        {
            var (c, h) = at(u, v);
            height[Mathf.Min(size - 1, (int)(v * size)) * size + Mathf.Min(size - 1, (int)(u * size))] = h;
            return c;
        }), true, false);
        float H(int x, int y) => height[(y + size) % size * size + (x + size) % size];
        Write(name + "_N", Fill(size, (u, v) =>
        {
            int x = (int)(u * size), y = (int)(v * size);
            var n = new Vector3((H(x - 1, y) - H(x + 1, y)) * bump * 4f, (H(x, y - 1) - H(x, y + 1)) * bump * 4f, 1f).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }), false, true);
    }

    static void Write(string name, Texture2D tex, bool colour, bool normal)
    {
        var path = $"{Dir}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = colour;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.wrapMode = name == "Office_Prints" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 8;
        importer.SaveAndReimport();
    }

    // ---------------------------------------------------------------- tileable noise

    static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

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

    static float Perlin(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float Dot(int ix, int iy, float dx, float dy)
        {
            float a = Hash(((ix % period) + period) % period, ((iy % period) + period) % period, seed) * Mathf.PI * 2f;
            return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
        }
        float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        float sx = Fade(fx), sy = Fade(fy);
        float lower = Mathf.Lerp(Dot(x0, y0, fx, fy), Dot(x0 + 1, y0, fx - 1, fy), sx);
        float upper = Mathf.Lerp(Dot(x0, y0 + 1, fx, fy - 1), Dot(x0 + 1, y0 + 1, fx - 1, fy - 1), sx);
        return Mathf.Lerp(lower, upper, sy) * 0.7071f + 0.5f;
    }

    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++) { sum += Perlin(u, v, period << o, seed + o * 17) * amp; norm += amp; amp *= 0.5f; }
        return Mathf.Clamp01((sum / norm - 0.5f) * 1.5f + 0.5f);
    }

    static float Ridged(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            float n = 1f - Mathf.Abs(Perlin(u, v, period << o, seed + o * 23) * 2f - 1f);
            sum += n * n * amp; norm += amp; amp *= 0.5f;
        }
        return Mathf.Clamp01(sum / norm);
    }
}
