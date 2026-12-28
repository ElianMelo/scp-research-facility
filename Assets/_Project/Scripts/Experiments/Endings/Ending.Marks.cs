using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What is left on things (Ending): the shape of somebody burnt into a wall, the warmth of feet on a floor, the oil of two hands on a
/// back, a patch of rime. Each is a thin box laid through a real surface (SCP/Ending/Mark), so it lies on whatever is there. Their
/// pictures are drawn here, out of distances to simple shapes. And what cold, rays and light do to the operator's own hands.
/// </summary>
public abstract partial class Ending
{
    protected enum Left { Burnt, Warm, Oil, Rime }

    protected sealed class Mark
    {
        public Transform Box;
        public Material Look;
        /// <summary>0 not there, 1 as strong as it was made.</summary>
        public float Strength { set { Look.SetFloat(StrengthId, Mathf.Clamp01(value)); Box.gameObject.SetActive(value > 0.002f); } }
        /// <summary>For one that glows: what of it itself, and what round it.</summary>
        public void Colours(Color itself, Color round) { Look.SetColor(ItselfId, itself); Look.SetColor(RoundId, round); }
    }

    static readonly int StrengthId = Shader.PropertyToID("_Strength"), ItselfId = Shader.PropertyToID("_Color"), RoundId = Shader.PropertyToID("_Round");

    /// <summary>
    /// Lays a mark on a surface. into: the way it is looked at, into the surface; up: which way the top of its picture is; size: how wide
    /// and high it is, and how deep the box that looks for the surface. Null if its shader is missing.
    /// </summary>
    protected Mark Marks(Texture2D picture, Left kind, Vector3 at, Vector3 into, Vector3 up, Vector3 size, Color itself, Color round, Transform on = null)
    {
        var look = Resources.Load<Material>("EndingMark");
        if (look == null) return null;
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(box.GetComponent<Collider>());
        box.name = "Mark_" + picture.name;
        box.transform.SetPositionAndRotation(at, Quaternion.LookRotation(into, up));
        box.transform.localScale = size;
        box.transform.SetParent(on != null ? on : stage, true);
        var r = box.GetComponent<Renderer>();
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.renderingLayerMask = Everything;
        var made = r.material = new Material(look);
        made.SetTexture("_Mask", picture);
        made.SetFloat("_Kind", (float)kind);
        made.SetFloat("_Seed", Random.Range(0f, 7f));
        var (src, dst) = kind == Left.Burnt ? (BlendMode.DstColor, BlendMode.SrcColor) : kind == Left.Rime ? (BlendMode.One, BlendMode.OneMinusSrcAlpha) : (BlendMode.One, BlendMode.One);
        made.SetFloat("_Src", (float)src);
        made.SetFloat("_Dst", (float)dst);
        var mark = new Mark { Box = box.transform, Look = made };
        mark.Colours(itself, round);
        return mark;
    }

    // ---------------------------------------------------------------- their pictures

    /// <summary>How far a point is from a limb that is so thick at one end and so thick at the other; below 0 it is in it.</summary>
    static float Limb(Vector2 p, float ax, float ay, float bx, float by, float ra, float rb)
    {
        Vector2 a = new Vector2(ax, ay), d = new Vector2(bx, by) - a;
        float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(1e-6f, d.sqrMagnitude));
        return (p - a - d * k).magnitude - Mathf.Lerp(ra, rb, k);
    }

    /// <summary>Two shapes run into each other as flesh does, not at a corner.</summary>
    static float Joined(float a, float b, float soft)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / soft);
        return Mathf.Lerp(b, a, h) - soft * h * (1f - h);
    }

    static Texture2D Drawn(string name, int w, int h, System.Func<Vector2, Vector2> picture, float wide, float high)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
        var all = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            var m = picture(new Vector2(((x + 0.5f) / w - 0.5f) * wide, ((y + 0.5f) / h - 0.5f) * high));
            all[y * w + x] = new Color32((byte)(Mathf.Clamp01(m.x) * 255f), (byte)(Mathf.Clamp01(m.y) * 255f), 0, 255);
        }
        tex.SetPixels32(all);
        tex.Apply(true, true);
        return tex;
    }

    static float Rough(Vector2 p, float each) => Mathf.PerlinNoise(p.x * each + 31.7f, p.y * each + 12.3f) - 0.5f;

    static Texture2D stood, feet, palms, patch;
    protected const float StoodWide = 2.0f, StoodHigh = 2.4f;
    /// <summary>In the picture of whoever stood there: how high above the floor (which is 0.08 m up from its lower edge) and how far aside their raised right hand is.</summary>
    protected static readonly Vector2 StoodHand = new Vector2(0.285f, 1.60f);

    /// <summary>
    /// Whoever stood before a light with both hands up against it: in a coat to the knees, the fingers spread, the head drawn down
    /// between the shoulders. In metres; the floor is 8 cm up from the lower edge.
    /// </summary>
    protected static Texture2D Stood_ => stood != null ? stood : stood = Drawn("Stood", 512, 614, p =>
    {
        float y = p.y + StoodHigh * 0.5f - 0.08f, x = p.x;
        var q = new Vector2(x, y);
        // Not square to it: a little turned away, one knee bent.
        float d = Limb(q, -0.115f, 0.03f, -0.105f, 0.80f, 0.062f, 0.088f);
        d = Joined(d, Limb(q, 0.150f, 0.03f, 0.165f, 0.42f, 0.060f, 0.064f), 0.03f);
        d = Joined(d, Limb(q, 0.165f, 0.42f, 0.085f, 0.82f, 0.064f, 0.090f), 0.03f);
        d = Joined(d, Limb(q, -0.120f, 0.01f, -0.190f, 0.00f, 0.040f, 0.032f), 0.02f);
        d = Joined(d, Limb(q, 0.155f, 0.01f, 0.235f, 0.00f, 0.040f, 0.032f), 0.02f);
        // The coat: down to the knees, wider there, open at one side.
        float coat = Mathf.Max(Mathf.Abs(x - 0.012f - 0.02f * Mathf.Sin(y * 5f)) - Mathf.Lerp(0.275f, 0.185f, Mathf.InverseLerp(0.52f, 1.02f, y)), Mathf.Max(0.53f + 0.05f * x + 0.02f * Mathf.Sin(x * 31f) - y, y - 1.16f));
        d = Joined(d, coat, 0.025f);
        d = Joined(d, Limb(q, -0.02f, 0.98f, 0.00f, 1.30f, 0.165f, 0.185f), 0.05f);
        d = Joined(d, Limb(q, -0.17f, 1.37f, 0.17f, 1.37f, 0.072f, 0.072f), 0.05f);
        // The head, down and turned aside.
        d = Joined(d, Limb(q, 0.00f, 1.42f, 0.012f, 1.50f, 0.058f, 0.056f), 0.03f);
        d = Joined(d, Limb(q, 0.018f, 1.565f, 0.034f, 1.625f, 0.082f, 0.088f), 0.02f);
        foreach (float s in new[] { -1f, 1f })
        {
            // Elbows out and low, the hands up beside the face.
            float drop = s > 0f ? 0f : -0.045f, out_ = s > 0f ? 0f : 0.03f;
            d = Joined(d, Limb(q, s * 0.185f, 1.36f, s * (0.360f + out_), 1.165f + drop, 0.064f, 0.056f), 0.03f);
            d = Joined(d, Limb(q, s * (0.360f + out_), 1.165f + drop, s * (0.300f + out_), 1.47f + drop, 0.054f, 0.036f), 0.02f);
            float hx = s * (StoodHand.x + out_), hy = StoodHand.y + drop - 0.04f;
            d = Joined(d, Limb(q, hx + s * 0.010f, hy - 0.055f, hx, hy + 0.012f, 0.030f, 0.041f), 0.02f);
            for (int f = 0; f < 4; f++)
            {
                float a = Mathf.Deg2Rad * (90f + s * (-20f + f * 13.5f) * -1f + (s < 0f ? 0f : 0f)), length = f switch { 0 => 0.074f, 1 => 0.084f, 2 => 0.078f, _ => 0.060f };
                float rx = hx + s * (-0.030f + f * 0.021f), ry = hy + 0.036f - Mathf.Abs(f - 1.3f) * 0.006f;
                d = Joined(d, Limb(q, rx, ry, rx + Mathf.Cos(a) * length, ry + Mathf.Sin(a) * length, 0.0105f, 0.0080f), 0.006f);
            }
            d = Joined(d, Limb(q, hx - s * 0.030f, hy - 0.020f, hx - s * 0.082f, hy + 0.028f, 0.0135f, 0.0095f), 0.010f);
        }
        // The further from the wall it was the softer its edge: the hands were nearest to the light.
        float soft = 0.006f + 0.012f * Mathf.InverseLerp(1.2f, 0f, y);
        float inside = Mathf.SmoothStep(0f, 1f, 0.5f - (d + 0.010f * Rough(p, 9f)) / (2f * soft));
        // What the light has done to the paint round it: most behind them, and it doesn't end anywhere.
        float r = new Vector2(x * 1.10f, (y - 1.15f) * 0.86f).magnitude + 0.10f * Rough(p, 3f);
        return new Vector2(inside, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.02f, 0.30f, r)) * Mathf.Min(1f, Mathf.InverseLerp(StoodWide * 0.5f, StoodWide * 0.5f - 0.2f, Mathf.Abs(x)) * Mathf.InverseLerp(StoodHigh * 0.5f, StoodHigh * 0.5f - 0.2f, Mathf.Abs(p.y))));
    }, StoodWide, StoodHigh);

    /// <summary>Two bare feet side by side, their toes up in the picture, and what of their warmth has gone into the floor round them. 0.9 m across.</summary>
    protected static Texture2D Feet_ => feet != null ? feet : feet = Drawn("Feet", 256, 256, p =>
    {
        float d = 9f;
        foreach (float s in new[] { -1f, 1f })
        {
            float ahead = s > 0f ? 0.05f : -0.03f;
            float one = Joined(Limb(p, s * 0.115f, -0.095f + ahead, s * 0.128f, 0.0f + ahead, 0.036f, 0.030f), Limb(p, s * 0.128f, 0.0f + ahead, s * 0.137f, 0.085f + ahead, 0.031f, 0.047f), 0.03f);
            d = Mathf.Min(d, one);
        }
        float round = new Vector2(p.x * 0.95f, p.y).magnitude + 0.06f * Rough(p, 7f);
        return new Vector2(Mathf.SmoothStep(0f, 1f, 0.5f - d / 0.030f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.02f, round)));
    }, 0.9f, 0.9f);

    /// <summary>Two hands that have pushed, their fingers up and a little apart, thumbs to each other; oil, so it is patchy, and has run. 0.5 m across.</summary>
    protected static Texture2D Palms_ => palms != null ? palms : palms = Drawn("Palms", 384, 384, p =>
    {
        float much = 0f;
        foreach (float s in new[] { -1f, 1f })
        {
            float hx = s * 0.082f, hy = s > 0f ? -0.030f : -0.042f;
            // The heel, the ball of the thumb, the pads: a hand is never flat on anything.
            float d = Limb(p, hx + s * 0.022f, hy - 0.036f, hx + s * 0.028f, hy + 0.030f, 0.021f, 0.019f);
            d = Joined(d, Limb(p, hx - s * 0.020f, hy - 0.036f, hx - s * 0.030f, hy + 0.002f, 0.022f, 0.016f), 0.012f);
            d = Joined(d, Limb(p, hx - s * 0.026f, hy + 0.040f, hx + s * 0.032f, hy + 0.036f, 0.0135f, 0.0125f), 0.010f);
            for (int f = 0; f < 4; f++)
            {
                float a = Mathf.Deg2Rad * (90f - s * (-9f + f * 7.5f)), length = f switch { 0 => 0.071f, 1 => 0.080f, 2 => 0.074f, _ => 0.056f };
                float rx = hx + s * (-0.029f + f * 0.0205f), ry = hy + 0.056f - (f == 3 ? 0.008f : 0f);
                Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                // One pad for each joint.
                d = Mathf.Min(d, Limb(p, rx + way.x * 0.004f, ry + way.y * 0.004f, rx + way.x * length * 0.34f, ry + way.y * length * 0.34f, 0.0088f, 0.0082f));
                d = Mathf.Min(d, Limb(p, rx + way.x * length * 0.55f, ry + way.y * length * 0.55f, rx + way.x * length * 0.66f, ry + way.y * length * 0.66f, 0.0080f, 0.0078f));
                d = Mathf.Min(d, Limb(p, rx + way.x * length * 0.90f, ry + way.y * length * 0.90f, rx + way.x * length * 1.04f, ry + way.y * length * 1.04f, 0.0084f, 0.0074f));
            }
            d = Mathf.Min(d, Limb(p, hx - s * 0.054f, hy + 0.012f, hx - s * 0.074f, hy + 0.034f, 0.0100f, 0.0090f));
            float print = Mathf.SmoothStep(0f, 1f, 0.5f - (d + 0.004f * Rough(p, 60f)) / 0.0075f) * Mathf.Clamp01(0.80f + 0.8f * Rough(p, 34f));
            // It has run a little from the heels of them.
            foreach (float at in new[] { 0.026f, -0.016f, 0.004f })
            {
                float x = p.x - hx - s * at - 0.003f * Mathf.Sin(p.y * 90f), length = 0.050f + 0.055f * Mathf.Abs(Rough(new Vector2(at * 40f, s), 1f) + 0.4f), down = hy - 0.050f - p.y;
                float run = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(x) / 0.0042f) * Mathf.Clamp01(down * 60f) * Mathf.SmoothStep(0f, 1f, (length - down) * 60f);
                print = Mathf.Max(print, run * 0.8f);
            }
            much = Mathf.Max(much, print);
        }
        return new Vector2(much, 0f);
    }, 0.5f, 0.5f);

    /// <summary>A ragged patch with nothing in the middle of it.</summary>
    protected static Texture2D Patch_ => patch != null ? patch : patch = Drawn("Patch", 256, 256, p =>
    {
        float r = p.magnitude + 0.22f * Rough(p, 3.1f) + 0.10f * Rough(p, 9f);
        return new Vector2(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.50f, r)), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, 0.55f, r)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.26f, 0.44f, r)));
    }, 2f, 2f);

    // ---------------------------------------------------------------- a wall to stand against

    /// <summary>
    /// The barest piece of the room's walls: a place on the floor before one, and the way out of it. wide and high: how much of the wall
    /// has to be flat. good (metres, less is better) says what else counts.
    /// </summary>
    protected (Vector3 foot, Vector3 out_) BareWall(float wide, float high, System.Func<Vector3, Vector3, float> good)
    {
        var best = (seat - ahead * 1.2f, ahead);
        best.Item1.y = floorY;
        float least = float.MaxValue;
        var plan = office.Floor;
        // What hangs on a wall to be worked has no collider of its own everywhere, but its controls are where it is.
        var controls = FindObjectsByType<PanelControl>(FindObjectsSortMode.None);
        for (int i = 0; i < plan.Length; i++)
        {
            Vector2 a = plan[i], b = plan[(i + 1) % plan.Length];
            float length = (b - a).magnitude;
            if (length < wide) continue;
            var along = new Vector3(b.x - a.x, 0f, b.y - a.y).normalized;
            var out_ = Vector3.Cross(Vector3.up, along);
            var middle = new Vector3((a.x + b.x) * 0.5f, floorY, (a.y + b.y) * 0.5f);
            if (!office.Inside(new Vector2(middle.x + out_.x * 0.1f, middle.z + out_.z * 0.1f))) out_ = -out_;
            for (float s = wide * 0.5f; s <= length - wide * 0.5f + 0.001f; s += 0.1f)
            {
                var foot = new Vector3(a.x, floorY, a.y) + along * s;
                float rough = 0f;
                int met = 0, tried = 0;
                for (float y = 0.35f; y <= high; y += 0.25f)
                    for (float x = -wide * 0.5f + 0.06f; x <= wide * 0.5f - 0.05f; x += 0.14f)
                    {
                        tried++;
                        if (!Cast(foot + along * x + Vector3.up * y + out_ * 0.7f, -out_, 1.1f, out var hit)) { rough += 0.7f; continue; }
                        met++;
                        float stands = 0.7f - hit.distance;
                        rough += Mathf.Min(0.7f, Mathf.Max(0f, Mathf.Abs(stands) - 0.025f) * 4f);
                    }
                float cost = rough / Mathf.Max(1, tried) * 12f + good(foot, out_);
                foreach (var c in controls)
                {
                    var to = c.transform.position - foot;
                    if (Mathf.Abs(Vector3.Dot(to, out_)) < 0.4f && Mathf.Abs(Vector3.Dot(to, along)) < wide * 0.5f + 0.12f && to.y > 0f && to.y < high + 0.1f) cost += 1.5f;
                }
                if (cost < least) { least = cost; best = (foot, out_); }
            }
        }
        return best;
    }

    // ---------------------------------------------------------------- the room's cold

    /// <summary>How far the room has gone under frost and ice, for RoomAfflictions, which has it.</summary>
    public float Frost { get; protected set; }
    /// <summary>The subject is still in its chamber on the monitor.</summary>
    public bool InChamber { get; protected set; }

    Vector4? workCentre, workHalf;

    /// <summary>There the frost doesn't come (at the desk's controls, usually): a box on the floor or anywhere.</summary>
    protected void Thaw(Vector3 at, Vector3 half)
    {
        workCentre ??= Shader.GetGlobalVector(WorkCentreId);
        workHalf ??= Shader.GetGlobalVector(WorkHalfId);
        Shader.SetGlobalVector(WorkCentreId, at);
        Shader.SetGlobalVector(WorkHalfId, half);
    }

    // ---------------------------------------------------------------- their hands

    /// <summary>Held out, palm up, with nothing asked of the fingers: each lies a little more shut than the one before.</summary>
    protected static readonly float[] Slack = { -4, 18, 14, /**/ 18, 27, 15, /**/ 25, 34, 18, /**/ 31, 39, 20, /**/ 34, 41, 22, /**/ 22, /**/ 4, 1, -3, -7 };
    /// <summary>Flat on something, with weight on it.</summary>
    protected static readonly float[] Presses_ = { 2, 6, 4, /**/ 5, 9, 4, /**/ 6, 10, 5, /**/ 7, 11, 5, /**/ 9, 13, 6, /**/ 6, /**/ 1, 0, -2, -4 };

    /// <summary>Rime on their own hands and sleeves, and how far up from the fingertips it has melted again.</summary>
    protected float rime, thawed;
    /// <summary>What rays have done to them: red, blistered, dead (0 to 1).</summary>
    protected float burnt;
    /// <summary>The light comes through the flesh of them, and the bones are seen in it.</summary>
    protected float shone;

    static readonly int WorkCentreId = Shader.PropertyToID("_WorkCentre"), WorkHalfId = Shader.PropertyToID("_WorkHalf"), FrostId = Shader.PropertyToID("_ArmFrost"), BurnId = Shader.PropertyToID("_ArmBurn"), LitId = Shader.PropertyToID("_ArmLit");

    // ---------------------------------------------------------------- fog

    /// <summary>Fog: how thick it is (0 none, 1 a hand before the eyes), how far round the eye it is open, and what it makes of the light.</summary>
    protected float mist, opens;
    protected Color fogged = new Color(0.80f, 0.86f, 0.62f);
    Renderer fog;
    static readonly int DensityId = Shader.PropertyToID("_Density"), OpenId = Shader.PropertyToID("_Clear"), FloorId = Shader.PropertyToID("_Floor");

    void Fogs()
    {
        if (fog == null)
        {
            var look = mist > 0.001f ? Resources.Load<Material>("EndingMist") : null;
            if (look == null) return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.name = "Mist";
            // Before the scene's own eye, whichever way that looks; its shader spreads it over the picture.
            quad.transform.SetParent(own.transform, false);
            quad.transform.localPosition = Vector3.forward * 0.1f;
            quad.transform.localScale = Vector3.one * 0.05f;
            fog = quad.GetComponent<Renderer>();
            fog.shadowCastingMode = ShadowCastingMode.Off;
            fog.renderingLayerMask = Room | Halls;
            fog.material = new Material(look);
        }
        fog.enabled = mist > 0.001f;
        fog.material.SetFloat(DensityId, 3.4f * mist * mist);
        fog.material.SetFloat(OpenId, opens);
        fog.material.SetColor(ItselfId, fogged);
        fog.material.SetVector(FloorId, new Vector4(floorY, 0.16f, 0f, 0f));
    }

    void Suffer()
    {
        Fogs();
        Shader.SetGlobalVector(FrostId, new Vector4(rime, thawed, 0f, 0f));
        Shader.SetGlobalFloat(BurnId, burnt);
        Shader.SetGlobalFloat(LitId, shone);
        if (shone > 0.001f && bones == null) bones = Bones();
        if (bones != null) foreach (var (bone, look) in bones) { bone.enabled = shone > 0.02f; look.SetColor("_BaseColor", new Color(0.055f, 0.012f, 0.008f, Mathf.Clamp01(shone * 1.2f))); }
    }

    void Unmark()
    {
        Shader.SetGlobalVector(FrostId, Vector4.zero);
        Shader.SetGlobalFloat(BurnId, 0f);
        Shader.SetGlobalFloat(LitId, 0f);
        if (workCentre.HasValue) Shader.SetGlobalVector(WorkCentreId, workCentre.Value);
        if (workHalf.HasValue) Shader.SetGlobalVector(WorkHalfId, workHalf.Value);
        if (bones != null) foreach (var (bone, look) in bones) { if (bone != null) Destroy(bone.gameObject); if (look != null) Destroy(look); }
        bones = null;
    }

    List<(Renderer, Material)> bones;

    /// <summary>The bones of both hands, each on its own joint: thin in the middle and knuckled at the ends, seen through whatever is round them.</summary>
    List<(Renderer, Material)> Bones()
    {
        var all = new List<(Renderer, Material)>();
        var look = Resources.Load<Material>("EndingBone");
        if (hands == null || look == null) return all;
        var by = new Dictionary<string, Transform>();
        foreach (var t in hands.GetComponentsInChildren<Transform>(true)) by[t.name] = t;
        void Bone(Transform on, Vector3 a, Vector3 b, float thick)
        {
            float length = (b - a).magnitude;
            if (length < 0.004f) return;
            var go = new GameObject("Bone");
            go.transform.SetPositionAndRotation(a, Quaternion.LookRotation(b - a));
            go.transform.localScale = new Vector3(thick, thick, length);
            go.transform.SetParent(on, true);
            go.AddComponent<MeshFilter>().sharedMesh = EndingProps.Bone;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            var own_ = r.material = new Material(look);
            all.Add((r, own_));
        }
        foreach (var s in new[] { "L", "R" })
        {
            if (!by.TryGetValue("hand." + s, out var hand) || !by.TryGetValue("forearm." + s, out var fore)) continue;
            // Two in the forearm, side by side.
            Vector3 wrist = hand.position, up = (wrist - fore.position).normalized;
            var first = by.TryGetValue("f_index.01." + s, out var i1) ? i1.position : wrist;
            var last = by.TryGetValue("f_pinky.01." + s, out var p1) ? p1.position : wrist;
            var across = Vector3.ProjectOnPlane(first - last, up).normalized;
            Bone(hand, wrist - up * 0.012f + across * 0.014f, wrist - up * 0.21f + across * 0.013f, 0.0085f);
            Bone(hand, wrist - up * 0.014f - across * 0.015f, wrist - up * 0.21f - across * 0.013f, 0.0070f);
            foreach (var f in new[] { "thumb", "f_index", "f_middle", "f_ring", "f_pinky" })
            {
                bool thumb = f == "thumb";
                if (!by.TryGetValue($"{f}.01.{s}", out var one) || !by.TryGetValue($"{f}.02.{s}", out var two) || !by.TryGetValue($"{f}.03.{s}", out var three)) continue;
                Vector3 tip = by.TryGetValue($"{f}.tip.{s}", out var end) ? end.position : three.position + (three.position - two.position) * 0.85f;
                float thick = thumb ? 0.0072f : f == "f_pinky" ? 0.0050f : 0.0060f;
                // The long one in the palm begins a little off the wrist.
                Bone(hand, Vector3.Lerp(wrist, one.position, thumb ? 0.24f : 0.27f), Vector3.Lerp(wrist, one.position, 0.96f), thick * 1.08f);
                Bone(one, one.position, Vector3.Lerp(one.position, two.position, 0.95f), thick);
                Bone(two, two.position, Vector3.Lerp(two.position, three.position, 0.95f), thick * 0.90f);
                Bone(three, three.position, Vector3.Lerp(three.position, tip, 0.86f), thick * 0.78f);
            }
            // And the small ones of the wrist.
            for (int k = 0; k < 7; k++)
            {
                var at = wrist + up * (0.006f + 0.013f * (k % 2)) + across * (-0.018f + 0.006f * k);
                Bone(hand, at - up * 0.0055f, at + up * 0.0055f, 0.0085f);
            }
        }
        return all;
    }

    // ---------------------------------------------------------------- themselves

    /// <summary>The operator, for a camera that sees them from outside: a man in a white coat, or null without the store packs. He stands.</summary>
    protected CuredBody Themselves(Vector3 at, Vector3 forward)
    {
        var self = CuredVisit.Current != null ? CuredVisit.Current.Another(0, stage, Everything, 0, 1) : null;
        if (self == null) return null;
        self.Visible = true;
        self.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up)));
        self.Stand();
        return self;
    }

    /// <summary>A layer of something on somebody (SCP/VFX/Surface, one of EndingBuilder's): its material, whose _Amount says how much. Null if it is missing.</summary>
    protected static Material Covers(Transform figure, string what)
    {
        var look = Resources.Load<Material>(what);
        if (look == null || figure == null) return null;
        var own_ = new Material(look);
        foreach (var r in SurfaceShell.Build(figure, own_)) r.renderingLayerMask = Everything;
        return own_;
    }
}
