using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What claws do to whoever's eyes these are (Ending): the blow that turns the head, the tears that it leaves across the face, what runs
/// into the eyes, the sleeve that was held up against it, and the blood on the floor afterwards. And what is still seen of something
/// that moves by eyes that have been burnt out (through).
/// </summary>
public abstract partial class Ending
{
    // ---------------------------------------------------------------- claws

    /// <summary>As many blows as can be seen at once (EndingSight: CUTS). The next one takes the place of the oldest.</summary>
    const int Most = 6;
    readonly List<(Vector4 at, float when, float seed, float deep)> cuts = new List<(Vector4, float, float, float)>();
    readonly Vector4[] cutAt = new Vector4[Most], cutHow = new Vector4[Most];

    /// <summary>
    /// One hand of claws across the face, in the picture: where the middle of the blow is (from the middle of the picture, in heights of
    /// it), which way it went (degrees, 0 to the right and 90 up), and how long it is.
    /// </summary>
    protected void Claw(float x, float y, float degrees, float length, float deep = 1f)
    {
        if (cuts.Count == Most) cuts.RemoveAt(0);
        cuts.Add((new Vector4(x, y, degrees * Mathf.Deg2Rad, length), Time.time, Random.Range(0f, 40f), deep));
    }

    /// <summary>None of it is to be seen any more. (A cut goes by itself after some seconds; what has run into the eyes, blood, doesn't.)</summary>
    protected void Heal() => cuts.Clear();

    /// <summary>How torn the operator's own sleeves are: 0 whole.</summary>
    protected float torn;

    Vector3 knocked, knocks;

    /// <summary>A blow to the head turns it, by about that many degrees (down, to the right, over on its side), and it comes back.</summary>
    protected void Blow(float down, float aside, float over)
    {
        const float Quick = 8f;
        knocks += new Vector3(down, aside, over) * (Quick * 2.718f * Mathf.Lerp(0.25f, 1f, GameSettings.Shake.Value));
    }

    Quaternion Knocked(float dt)
    {
        const float Quick = 8f;
        dt = Mathf.Min(dt, 0.15f);
        for (int i = 0; i < 4; i++)
        {
            knocks += (knocked * -(Quick * Quick) - knocks * (2f * Quick)) * (dt / 4f);
            knocked += knocks * (dt / 4f);
        }
        return Quaternion.Euler(knocked);
    }

    void Wounds(float dt)
    {
        for (int i = 0; i < cuts.Count; i++)
        {
            cutAt[i] = cuts[i].at;
            // They blink it away, but for a trace: more than the last two at once would hide what there is to see.
            float since = Time.time - cuts[i].when, gone = Mathf.SmoothStep(0f, 1f, (since - 1.9f) / 1.8f);
            cutHow[i] = new Vector4(since, cuts[i].seed, cuts[i].deep, gone);
        }
        sight.SetVectorArray(CutId, cutAt);
        sight.SetVectorArray(CutAgeId, cutHow);
        sight.SetFloat(CutsId, cuts.Count);
        sight.SetFloat(BloodId, blood);
        sight.SetFloat(ThroughId, through);
        Shader.SetGlobalFloat(TornId, torn);
        Lingers(dt);
    }

    static readonly int CutId = Shader.PropertyToID("_Cut"), CutAgeId = Shader.PropertyToID("_CutAge"), CutsId = Shader.PropertyToID("_Cuts"), BloodId = Shader.PropertyToID("_Blood"),
        ThroughId = Shader.PropertyToID("_Through"), LingerId = Shader.PropertyToID("_LingerTex"), LastId = Shader.PropertyToID("_Last"), KeepId = Shader.PropertyToID("_Keep"), TornId = Shader.PropertyToID("_ArmTorn");

    // ---------------------------------------------------------------- what gets through

    RenderTexture lingers, lingered;
    Material linger;

    /// <summary>The last moments, one over the other, for eyes that are slow to let go of anything.</summary>
    void Lingers(float dt)
    {
        if (through <= 0.001f) { if (lingers != null) NoLinger(); return; }
        bool fresh = lingers == null;
        if (fresh)
        {
            var look = Resources.Load<Material>("EndingLinger");
            if (look == null) { through = 0f; return; }
            linger = new Material(look);
            RenderTexture Small() => new RenderTexture(Mathf.Max(16, picture.width / 6), Mathf.Max(16, picture.height / 6), 0, RenderTextureFormat.ARGBHalf) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            (lingers, lingered) = (Small(), Small());
        }
        linger.SetTexture(LastId, lingers);
        linger.SetFloat(KeepId, fresh ? 0f : Mathf.Exp(-dt * 7f));
        Graphics.Blit(picture, lingered, linger);
        (lingers, lingered) = (lingered, lingers);
        sight.SetTexture(LingerId, lingers);
    }

    void NoLinger()
    {
        if (lingers != null) { lingers.Release(); lingered.Release(); Destroy(lingers); Destroy(lingered); }
        if (linger != null) Destroy(linger);
        (lingers, lingered, linger) = (null, null, null);
    }

    // ---------------------------------------------------------------- on the floor

    static Texture2D smears, pools;

    /// <summary>
    /// What is left of somebody who was dragged from one place on the floor to another: broad where they lay, then in streaks, thinner
    /// and thinner. A part of the picture's things, gone with them.
    /// </summary>
    protected Renderer Smear(Vector3 from, Vector3 to, float wide, float strength = 1f)
    {
        var way = Vector3.ProjectOnPlane(to - from, Vector3.up);
        if (smears == null) smears = Spilt(128, 512, (u, v) =>
        {
            // v: from where it began to where it ends; each streak goes as far as there was something in it.
            float across = Mathf.Abs(u - 0.5f) * 2f, wander = (Mathf.PerlinNoise(v * 3f, 0.7f) - 0.5f) * 0.35f;
            float edge = 1f - Mathf.Abs((u - 0.5f) * 2f + wander) / Mathf.Lerp(0.95f, 0.55f, v) + (Mathf.PerlinNoise(v * 26f, u * 5f) - 0.5f) * 0.35f;
            float streak = Mathf.PerlinNoise(u * 21f, v * 1.6f + 3f) * 0.6f + Mathf.PerlinNoise(u * 55f, v * 3f + 9f) * 0.4f;
            float lasts = Mathf.SmoothStep(0f, 1f, (streak - 0.18f - v * 0.42f) * 6f);
            return Mathf.Clamp01(edge * 5f) * lasts * Mathf.SmoothStep(0f, 1f, v * 14f) * Mathf.SmoothStep(0f, 1f, (1f - v) * 5f) * (across < 0.99f ? 1f : 0f);
        });
        return Lies(smears, Vector3.Lerp(from, to, 0.5f), way, wide, way.magnitude, strength, 0.004f);
    }

    /// <summary>What has run together under somebody.</summary>
    protected Renderer Pool(Vector3 at, Vector3 along, float wide, float strength = 1f)
    {
        if (pools == null) pools = Spilt(256, 256, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f, r = Mathf.Sqrt(x * x + y * y);
            float n = (Mathf.PerlinNoise(x * 2.1f + 5f, y * 2.1f + 5f) - 0.5f) * 0.9f + (Mathf.PerlinNoise(x * 6f + 1f, y * 6f + 4f) - 0.5f) * 0.25f;
            float drops = Mathf.PerlinNoise(x * 13f + 7f, y * 13f + 2f) > 0.80f && r < 0.95f ? 1f : 0f;
            return Mathf.Max(Mathf.Clamp01((0.62f + n - r) * 22f), drops);
        });
        return Lies(pools, at, along, wide, wide * 0.8f, strength, 0.006f);
    }

    static Texture2D Spilt(int w, int h, System.Func<float, float, float> much)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Spilt", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
        var all = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float a = much((x + 0.5f) / w, (y + 0.5f) / h);
            // Thin, it is red; where there is much of it, nearly black.
            var c = Color.Lerp(new Color(0.42f, 0.035f, 0.022f), new Color(0.13f, 0.010f, 0.008f), a);
            c.a = Mathf.Clamp01(a) * 0.96f;
            all[y * w + x] = c;
        }
        tex.SetPixels32(all);
        tex.Apply();
        return tex;
    }

    /// <summary>Flat on whatever floor there is.</summary>
    Renderer Lies(Texture2D what, Vector3 at, Vector3 along, float wide, float far, float strength, float over)
    {
        var look = Resources.Load<Material>("EndingBlood");
        if (look == null) return null;
        var it = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(it.GetComponent<Collider>());
        it.name = what.name;
        it.transform.SetParent(stage, false);
        it.transform.SetPositionAndRotation(at + Vector3.up * over, Quaternion.LookRotation(Vector3.down, Vector3.ProjectOnPlane(along, Vector3.up)));
        it.transform.localScale = new Vector3(wide, far, 1f);
        var r = it.GetComponent<Renderer>();
        r.material = look;
        r.material.SetTexture("_BaseMap", what);
        r.material.SetColor("_BaseColor", new Color(1f, 1f, 1f, strength));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.renderingLayerMask = Everything;
        return r;
    }
}
