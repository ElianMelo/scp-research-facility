using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-049's other patients (SCP-049-2) in its ending, and the ways that they and the operator go: round what stands in the
/// halls, never through it.
/// </summary>
public sealed partial class Ending049
{
    sealed class Dead
    {
        public CuredBody body;
        public Vector3 at, forward;
        public bool walks;
        DeadLimbs arms;
        /// <summary>His hands, where the scene puts them out.</summary>
        public DeadLimbs Arms => arms != null ? arms : arms = DeadLimbs.On(body);
    }

    readonly List<Dead> dead = new List<Dead>();

    /// <summary>One of its patients, or null without the packs: then they are only heard.</summary>
    Dead Patient(int who, Vector3 at, Vector3 forward, int layer = 0)
    {
        var body = CuredVisit.Current != null ? CuredVisit.Current.Another(who, stage, Everything, layer, 1) : null;
        if (body == null) return null;
        var one = new Dead { body = body };
        dead.Add(one);
        body.Visible = true;
        Put(one, at, forward);
        body.Stand();
        return one;
    }

    static void Put(Dead one, Vector3 at, Vector3 forward)
    {
        one.at = at;
        one.forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
        one.body.transform.SetPositionAndRotation(at, Quaternion.LookRotation(one.forward));
    }

    /// <summary>A step of his way to a place. True once he is there.</summary>
    bool Drags(Dead one, Vector3 to, float speed)
    {
        if (one == null) return true;
        var d = Vector3.ProjectOnPlane(to - one.at, Vector3.up);
        if (d.magnitude < 0.05f)
        {
            if (one.walks) { one.walks = false; one.body.Stand(); }
            return true;
        }
        if (!one.walks) { one.walks = true; one.body.Walk(speed / Mathf.Max(0.1f, one.body.Stride)); }
        var turned = Vector3.RotateTowards(one.forward, d.normalized, 100f * Mathf.Deg2Rad * Time.deltaTime, 0f);
        Put(one, one.at + d.normalized * Mathf.Min(d.magnitude, speed * Mathf.Clamp01(0.25f + Vector3.Dot(turned, d.normalized)) * Time.deltaTime), turned);
        return false;
    }

    /// <summary>They look on: whoever stands turns round to them, slowly.</summary>
    void Mourners()
    {
        foreach (var one in dead)
        {
            if (!one.body.Visible) continue;
            one.body.Look(eye, 0.8f);
            if (!one.walks) Put(one, one.at, Vector3.RotateTowards(one.forward, Vector3.ProjectOnPlane(eye - one.at, Vector3.up).normalized, 55f * Mathf.Deg2Rad * Time.deltaTime, 0f));
        }
    }

    static AudioClip Moan(int n) => SoundBank.Take("CuredMoan", n) ?? EndingAudio.Breath(false, 2);

    /// <summary>
    /// A place to stand by the door, out of the way that leads through it, where there is floor and nothing before it: about
    /// so far into the room and so far aside. And which way aside that is; rather the one that is further from the desk.
    /// </summary>
    (Vector3 place, Vector3 across) Beside(float inside, float aside)
    {
        var across = Vector3.Cross(Vector3.up, way.inward);
        if (Vector3.Dot(across, ahead) > 0f) across = -across;
        var through = Vector3.ProjectOnPlane(seat - way.frame, Vector3.up).normalized;
        var best = (way.In(inside) + across * aside, across);
        float least = float.MaxValue;
        foreach (float side in new[] { 1f, -1f })
            foreach (float further in new[] { 0f, 0.25f, 0.5f, 0.75f })
                foreach (float wider in new[] { 0f, 0.2f, 0.4f, 0.6f })
                {
                    var wanted = way.In(inside + further) + across * side * (aside + wider);
                    var at = Floor(wanted, 0.5f);
                    float clear = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(at - way.frame, Vector3.up), through).magnitude;
                    float cost = (at - wanted).magnitude * 2f + further + wider * 0.8f + (side < 0f ? 0.3f : 0f) + Mathf.Max(0f, 0.68f - clear) * 8f;
                    // Where there is no floor near it, that is a wall or a cupboard; and a body needs more room than a foot,
                    // there and on its way.
                    Vector3 low = Vector3.up * 0.4f, high = Vector3.up * 1.6f, door = way.In(0.3f), goes = Vector3.ProjectOnPlane(at - door, Vector3.up);
                    if (Physics.CheckCapsule(at + low, at + high, 0.22f, ~0, QueryTriggerInteraction.Ignore)) cost += 8f;
                    if (Physics.CapsuleCast(door + low, door + high, 0.2f, goes.normalized, goes.magnitude, ~0, QueryTriggerInteraction.Ignore)) cost += 4f;
                    if (legs != null && legs.Near(new Vector3(wanted.x, floorY, wanted.z), 0.5f) == null) cost += 20f;
                    var seen = at + Vector3.up * 0.9f - seat;
                    if (Cast(seat, seen.normalized, seen.magnitude - 0.35f, out _)) cost += 1.2f;
                    if (cost < least) (least, best) = (cost, (at, across * side));
                }
        return best;
    }
}
