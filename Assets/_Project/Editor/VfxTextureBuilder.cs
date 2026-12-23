using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates the textures every effect samples, as VFX artists pack them: grayscale masks in
/// separate channels so one texture serves many effects and is tinted in the shader.
///   VFX_Noise (256², tileable): R, G two decorrelated fbm fields (density, and with R a distortion
///     vector), B cellular veins (Worley F2-F1: frost crystals, cracks, radiation veins), A ridged
///     fine fbm (wisps, crawl).
///   VFX_Flow (128², tileable): RG the curl of an fbm potential, a divergence-free flow field so
///     smoke swirls without bunching or thinning; B a slow noise for the flow's phase offset.
///   VFX_Decay (512², tileable): what is under the paint, and how the paint comes off. R pitted, scaled
///     rust as a height; G sinew, long fibres running up the texture, as a height; B a random number
///     per flake of paint, the order they fall in; A how far a point is from its flake's edge, so a
///     flake shrinks and curls from its rim.
///   VFX_Crystal (512², tileable): R frost ferns, branching at sixty degrees; G a fine crack network in
///     two sizes; B round blisters as a height; A sparse specks (glints, grit).
/// All are linear data (no sRGB), uncompressed, repeat-wrapped.
/// </summary>
public static class VfxTextureBuilder
{
    public const string Dir = "Assets/_Project/Textures/VFX";
    public const string NoisePath = Dir + "/VFX_Noise.png";
    public const string FlowPath = Dir + "/VFX_Flow.png";
    public const string DecayPath = Dir + "/VFX_Decay.png";
    public const string CrystalPath = Dir + "/VFX_Crystal.png";

    [MenuItem("Tools/Experiments/VFX/Generate Noise Textures")]
    public static void GenerateMenu() { Generate(true); Debug.Log("VFX textures generated in " + Dir); }

    /// <summary>Makes the textures if missing (or always, with force) and returns them.</summary>
    public static (Texture2D noise, Texture2D flow, Texture2D decay, Texture2D crystal) Generate(bool force = false)
    {
        Directory.CreateDirectory(Dir);
        if (force || !File.Exists(NoisePath)) Write(NoisePath, Noise(256));
        if (force || !File.Exists(FlowPath)) Write(FlowPath, Flow(128));
        if (force || !File.Exists(DecayPath)) Write(DecayPath, Decay(512));
        if (force || !File.Exists(CrystalPath)) Write(CrystalPath, Crystal(512));
        Texture2D Load(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        return (Load(NoisePath), Load(FlowPath), Load(DecayPath), Load(CrystalPath));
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
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 4;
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

    static Texture2D Pack(int size, System.Func<float, float, Color> at)
    {
        var px = new Color[size * size];
        System.Threading.Tasks.Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++) px[y * size + x] = at(x / (float)size, y / (float)size);
        });
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    /// <summary>Rust, sinew, and the flakes the paint over them comes off in.</summary>
    static Texture2D Decay(int size) => Pack(size, (u, v) =>
    {
        // Everything is bent by the same slow warp, so nothing shows its grid.
        float wx = Fbm(u, v, 4, 3, 211) - 0.5f, wy = Fbm(u, v, 4, 3, 223) - 0.5f;

        // Rust: scaled plates with pits eaten into them.
        float scale = Fbm(u + wx * 0.12f, v + wy * 0.12f, 5, 6, 131);
        Cells(u + wx * 0.05f, v + wy * 0.05f, 22, 141, out float pit, out _, out float pitId);
        float pits = Mathf.Clamp01(1f - pit * 1.9f) * (pitId > 0.45f ? 1f : 0.25f);
        float grain = Ridged(u, v, 24, 3, 151);
        float rust = Mathf.Clamp01(Contrast(scale) * 0.72f + grain * 0.28f - pits * 0.55f + 0.08f);

        // Sinew: fibres many times longer than they are wide, bundled and crossed by thin membranes.
        float bend = u + wx * 0.16f + (Fbm(u, v, 2, 2, 239) - 0.5f) * 0.2f;
        float strand = RidgedLong(bend, v, 20, 3, 3, 163);
        float bundle = RidgedLong(bend + 0.31f, v, 6, 2, 2, 173);
        float skin = Fbm(u, v, 9, 3, 181);
        float sinew = Mathf.Clamp01(bundle * 0.55f + strand * 0.42f + (skin - 0.5f) * 0.35f);

        // Flakes: large ones with small ones chipped out between them.
        Cells(u + wx * 0.1f, v + wy * 0.1f, 9, 191, out float a1, out float a2, out float big);
        Cells(u + wy * 0.05f, v + wx * 0.05f, 21, 197, out float b1, out float b2, out float small);
        float edgeBig = Mathf.Clamp01((a2 - a1) * 1.5f), edgeSmall = Mathf.Clamp01((b2 - b1) * 1.5f);
        bool chipped = small > 0.72f;
        float id = Mathf.Clamp01(chipped ? big * 0.75f + small * 0.25f - 0.12f : big);
        float edge = chipped ? Mathf.Min(edgeSmall, edgeBig + 0.25f) : edgeBig;
        return new Color(rust, sinew, id, Mathf.Clamp01(edge + (grain - 0.5f) * 0.12f));
    });

    /// <summary>Frost, cracks, blisters and specks.</summary>
    static Texture2D Crystal(int size)
    {
        var ferns = Ferns(size);
        return Pack(size, (u, v) =>
        {
            float wx = Fbm(u, v, 6, 3, 311) - 0.5f, wy = Fbm(u, v, 6, 3, 313) - 0.5f;
            Cells(u + wx * 0.09f, v + wy * 0.09f, 7, 331, out float a1, out float a2, out _);
            Cells(u + wy * 0.06f, v + wx * 0.06f, 19, 337, out float b1, out float b2, out float bid);
            float wide = Mathf.Pow(1f - Mathf.Clamp01((a2 - a1) * 6f), 2f);
            float thin = Mathf.Pow(1f - Mathf.Clamp01((b2 - b1) * 7f), 2f) * (0.35f + 0.65f * bid);
            Cells(u, v, 13, 347, out float c1, out _, out float cid);
            float blister = Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(c1 / Mathf.Lerp(0.25f, 0.62f, cid), 2f)));
            Cells(u, v, 40, 353, out float d1, out _, out float did);
            float speck = did > 0.6f ? Mathf.Clamp01(1f - d1 * 4.5f) : 0f;
            return new Color(ferns[Mathf.RoundToInt(v * size) % size * size + Mathf.RoundToInt(u * size) % size], Mathf.Max(wide, thin * 0.75f), blister, speck);
        });
    }

    /// <summary>
    /// Frost ferns: stems growing out of scattered seeds, each side branch at sixty degrees to its stem
    /// and shorter towards the tip, drawn into a height that wraps round the texture.
    /// </summary>
    static float[] Ferns(int size)
    {
        var px = new float[size * size];
        var random = new System.Random(77);
        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

        void Stroke(Vector2 from, Vector2 to, float width, float level)
        {
            float length = (to - from).magnitude;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                var at = Vector2.Lerp(from, to, t);
                float w = Mathf.Max(0.7f, width * (1f - t * 0.75f)), high = level * (1f - t * 0.45f);
                int reach = Mathf.CeilToInt(w * 2.2f);
                for (int y = -reach; y <= reach; y++)
                    for (int x = -reach; x <= reach; x++)
                    {
                        int cx = Mathf.FloorToInt(at.x) + x, cy = Mathf.FloorToInt(at.y) + y;
                        float d = new Vector2(cx + 0.5f - at.x, cy + 0.5f - at.y).magnitude / w;
                        float value = high * Mathf.Exp(-d * d);
                        int k = Wrap(cy, size) * size + Wrap(cx, size);
                        if (value > px[k]) px[k] = value;
                    }
            }
        }

        void Grow(Vector2 at, float angle, float length, int depth, float level)
        {
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var tip = at + dir * length;
            Stroke(at, tip, depth == 0 ? 2.1f : depth == 1 ? 1.35f : 0.85f, level);
            if (depth >= 2 || length < 7f) return;
            float gap = depth == 0 ? 7f : 5f;
            for (float s = gap; s < length - 2f; s += gap * R(0.8f, 1.2f))
            {
                float rest = (1f - s / length) * length * (depth == 0 ? 0.55f : 0.45f) + 2f;
                Grow(at + dir * s, angle + Mathf.PI / 3f, rest * R(0.75f, 1.1f), depth + 1, level * 0.82f);
                Grow(at + dir * s, angle - Mathf.PI / 3f, rest * R(0.75f, 1.1f), depth + 1, level * 0.82f);
            }
        }

        for (int i = 0; i < 64; i++)
        {
            var seed = new Vector2(R(0f, size), R(0f, size));
            float turn = R(0f, Mathf.PI * 2f);
            int arms = random.Next(2, 6);
            for (int k = 0; k < arms; k++) Grow(seed, turn + k * Mathf.PI / 3f, R(0.09f, 0.2f) * size, 0, R(0.75f, 1f));
        }
        return px;
    }

    // ---------------------------------------------------------------- tileable noise

    /// <summary>Worley noise on a wrapped grid: the distances to the two nearest points and the nearest one's own number.</summary>
    static void Cells(float u, float v, int cells, int seed, out float f1, out float f2, out float id)
    {
        float x = u * cells, y = v * cells;
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        f1 = f2 = 9f;
        id = 0f;
        for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++)
        {
            int gx = cx + i, gy = cy + j, wx = Wrap(gx, cells), wy = Wrap(gy, cells);
            // Never two points on top of each other: the cell between them would be all border.
            float px = gx + 0.12f + 0.76f * Hash(wx, wy, seed), py = gy + 0.12f + 0.76f * Hash(wx, wy, seed + 1);
            float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
            if (d < f1) { f2 = f1; f1 = d; id = Hash(wx, wy, seed + 2); }
            else if (d < f2) f2 = d;
        }
    }

    /// <summary>Ridged noise with its own period each way, for fibres that run up the texture.</summary>
    static float RidgedLong(float u, float v, int across, int along, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            float n = 1f - Mathf.Abs(Perlin(u, v, across << o, along << o, seed + o * 29) * 2f - 1f);
            sum += n * n * n * amp;
            norm += amp;
            amp *= 0.5f;
        }
        return Mathf.Clamp01(sum / norm);
    }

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
    static float Perlin(float u, float v, int period, int seed) => Perlin(u, v, period, period, seed);

    static float Perlin(float u, float v, int periodX, int periodY, int seed)
    {
        float x = u * periodX, y = v * periodY;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float Dot(int ix, int iy, float dx, float dy)
        {
            float a = Hash(Wrap(ix, periodX), Wrap(iy, periodY), seed) * Mathf.PI * 2f;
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
