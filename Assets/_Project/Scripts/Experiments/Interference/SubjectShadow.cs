using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The shadow-only copy of the subject that ControlRoomAnomalyFx throws onto the control room's
/// back wall: its meshes and animator and nothing else, its renderers casting shadows only and off
/// until a shadow is wanted. The scene builder makes one for the chamber's partner subject; when the
/// room loads with another subject in the chamber (Loadout), the effects copy that one instead.
/// </summary>
public static class SubjectShadow
{
    static readonly System.Type[] Kept = { typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SkinnedMeshRenderer), typeof(Animator) };

    /// <summary>What a copy of this subject is called, to tell whether a caster already is one.</summary>
    public static string NameFor(Transform subject) => "SubjectShadow_" + subject.name;

    /// <summary>The caster if it is already a copy of this subject, else a fresh copy in its place.</summary>
    public static Transform Match(Transform caster, Transform subject, Transform fallbackParent)
    {
        if (subject == null || (caster != null && caster.name == NameFor(subject))) return caster;
        var parent = caster != null ? caster.parent : fallbackParent;
        if (caster != null) Object.Destroy(caster.gameObject);
        return Copy(subject, parent);
    }

    /// <summary>Copies the subject (edit time or play time), parked under the floor.</summary>
    public static Transform Copy(Transform subject, Transform parent)
    {
        if (subject == null) return null;
        // Built under an inactive holder, so none of the subject's scripts wake up in the copy.
        var holder = new GameObject("ShadowHolder");
        holder.SetActive(false);
        holder.transform.SetParent(parent, false);
        // 939's body can only be made as it was bound, and moves itself (EndingBeast).
        var made = subject.GetComponent<EndingBeast>() != null ? Resources.Load<EndingBeast>("EndingBeast") : null;
        var copy = Object.Instantiate(made != null ? made.gameObject : subject.gameObject, subject.position, subject.rotation, holder.transform);
        copy.name = NameFor(subject);
        copy.SetActive(true);
        // Scripts first (they may require the rest), then anything else that is not a mesh or the animator.
        foreach (var c in copy.GetComponentsInChildren<MonoBehaviour>(true)) if (!(c is EndingBeast)) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<ParticleSystem>(true)) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<Component>(true))
            if (c != null && !(c is EndingBeast) && !Kept.Any(k => k.IsInstanceOfType(c))) Object.DestroyImmediate(c);
        // A shadow does with clothes that only go with the bones.
        if (Application.isPlaying) SubjectCloak.Undress(copy.transform);
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
        }
        copy.transform.SetParent(parent, true);
        copy.transform.localScale = subject.lossyScale;
        Object.DestroyImmediate(holder);
        // Parked out of the way under the floor; it is moved into place when it shows.
        copy.transform.position = new Vector3(0f, -10f, 0f);
        return copy.transform;
    }
}
