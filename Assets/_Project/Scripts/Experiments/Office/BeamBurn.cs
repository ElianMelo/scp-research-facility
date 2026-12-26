using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the operator's flashlight does to a figure that stands near them (asked for: "if you hold the flashlight pointing to
/// them they should disappear"): held on it, the figure chars and comes apart from where the beam falls (the Undone shader), its ash
/// blows off away from the light, and it hisses. Taken off too soon, it closes up again. Whoever moves the figure
/// (HallStalker, CuredVisit) says how far it has got with Set, and makes it vanish at the end.
/// </summary>
public sealed class BeamBurn : MonoBehaviour
{
    static readonly int UndoneId = Shader.PropertyToID("_Undone"), HitId = Shader.PropertyToID("_Hit"), NoiseId = Shader.PropertyToID("_NoiseTex"), EmberId = Shader.PropertyToID("_Ember");

    readonly List<(Renderer of, Material[] whole, Material[] burning)> skins = new List<(Renderer, Material[], Material[])>();
    readonly List<Renderer> laidOn = new List<Renderer>(), hidden = new List<Renderer>();
    readonly List<Transform> bones = new List<Transform>();
    ParticleSystem ash;
    AudioSource hiss;
    float amount, tall = 1.8f, charge;
    bool shown, failed;

    /// <summary>How much of it is gone, 0 to 1.</summary>
    public float Amount => amount;

    public static BeamBurn Of(GameObject figure, float height)
    {
        var burn = figure.AddComponent<BeamBurn>();
        burn.tall = height;
        return burn;
    }

    bool Prepare()
    {
        if (skins.Count > 0) return true;
        if (failed) return false;
        failed = true;
        var look = Resources.Load<Material>("Undone");
        if (look == null) return false;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var whole = r.sharedMaterials;
            if (whole.Length == 0 || !System.Array.Exists(whole, Skin)) { laidOn.Add(r); continue; }
            var burning = System.Array.ConvertAll(whole, m =>
            {
                // Teeth have a shader of their own: they burn as pale skin.
                var b = Skin(m) ? new Material(m) { shader = look.shader, name = m.name + " (burning)", renderQueue = -1 } : new Material(look);
                b.SetTexture(NoiseId, look.GetTexture(NoiseId));
                b.SetColor(EmberId, look.GetColor(EmberId));
                return b;
            });
            skins.Add((r, whole, burning));
            if (r is SkinnedMeshRenderer skin) foreach (var bone in skin.bones) if (bone != null && !bones.Contains(bone)) bones.Add(bone);
        }
        if (RoomMelt.Current != null) ash = RoomMelt.Current.Shedding(Resources.Load<Material>("RisingGrit"), transform.parent);
        hiss = OfficeAmbience.Source(new GameObject("Audio_BeamBurn"), 1f, 11f);
        hiss.transform.SetParent(transform.parent, false);
        hiss.clip = AnomalyAudio.Sizzle();
        hiss.loop = true;
        hiss.volume = 0f;
        return skins.Count > 0;
    }

    static bool Skin(Material m) => m != null && m.HasProperty("_BaseMap") && m.HasProperty("_BumpMap");

    void Show(bool on)
    {
        if (shown == on) return;
        shown = on;
        foreach (var (of, whole, burning) in skins) if (of != null) of.sharedMaterials = on ? burning : whole;
        // What is laid over it (its eyes, its cut-out from the room's effects) goes with it: the burning skin has a cut-out of its own.
        if (on) { foreach (var r in laidOn) if (r != null && r.enabled) { r.enabled = false; hidden.Add(r); } }
        else { foreach (var r in hidden) if (r != null) r.enabled = true; hidden.Clear(); }
    }

    /// <summary>So much of it is gone. at: where the light falls on it; way: where the beam is going.</summary>
    public void Set(float gone, Vector3 at, Vector3 way)
    {
        gone = Mathf.Clamp01(gone);
        if (gone <= 0f && amount <= 0f) return;
        if (!Prepare()) { amount = gone; return; }
        bool more = gone > amount;
        amount = gone;
        Show(gone > 0f);
        foreach (var (_, _, burning) in skins)
            foreach (var m in burning) { m.SetFloat(UndoneId, gone); m.SetVector(HitId, new Vector4(at.x, at.y, at.z, tall)); }
        hiss.transform.position = at;
        hiss.volume = gone * 0.4f;
        if (gone > 0f && !hiss.isPlaying) hiss.Play();
        else if (gone <= 0f) hiss.Stop();
        if (more) Shed(at, way, Time.deltaTime * Mathf.Lerp(30f, 240f, gone));
    }

    /// <summary>There is nothing left of it: the last of the ash hangs in the beam. Call it before the figure is hidden.</summary>
    public void Gone(Vector3 at, Vector3 way)
    {
        if (Prepare()) Shed(at, way, 130f);
        Whole();
    }

    /// <summary>As it was, at once.</summary>
    public void Whole()
    {
        amount = charge = 0f;
        Show(false);
        if (hiss != null) { hiss.Stop(); hiss.volume = 0f; }
    }

    void Shed(Vector3 at, Vector3 way, float much)
    {
        if (ash == null || bones.Count == 0) return;
        for (charge += much; charge >= 1f; charge -= 1f)
        {
            var from = bones[Random.Range(0, bones.Count)].position + Random.insideUnitSphere * 0.09f;
            // Mostly from where the holes are.
            if ((from - at).magnitude > tall * (0.3f + amount) && Random.value < 0.7f) from = Vector3.Lerp(from, at, Random.value);
            ash.Emit(new ParticleSystem.EmitParams
            {
                position = from,
                velocity = way * Random.Range(0.15f, 0.7f) + Vector3.up * Random.Range(0.02f, 0.4f) + Random.insideUnitSphere * 0.18f,
                startSize = Mathf.Lerp(0.006f, 0.03f, Mathf.Pow(Random.value, 2f)),
                startLifetime = Random.Range(0.9f, 2.6f),
                startColor = Color.Lerp(new Color(0.35f, 0.33f, 0.31f), Color.white, Random.value),
                rotation3D = Random.insideUnitSphere * 360f,
                angularVelocity3D = Random.insideUnitSphere * 260f,
            }, 1);
        }
    }

    void OnDisable() => Whole();

    void OnDestroy()
    {
        foreach (var (_, _, burning) in skins) foreach (var m in burning) if (m != null) Destroy(m);
        if (ash != null) Destroy(ash.gameObject);
        if (hiss != null) Destroy(hiss.gameObject);
    }
}
