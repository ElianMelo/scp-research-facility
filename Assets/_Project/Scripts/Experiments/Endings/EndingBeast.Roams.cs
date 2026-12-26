using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-939 on its own feet, in the chamber (SubjectMotion) and in the halls (HallStalker). There is no scene here that
/// has laid a line for it: it is told where to go and finds its own (Go), an arc that no spine is too stiff for and then
/// straight on, clear of what stands about. Its body lies on that as it does in its ending. Where there is no room for
/// an arc it turns on the spot (Turn): its head goes first, its back bends after it and its feet step round one by one.
/// Whatever it does while it stands, its feet stay where they are until they are left behind (BeastLimb.Stand).
/// </summary>
public sealed partial class EndingBeast
{
    /// <summary>How high it is on all fours, to the points of its spines (m). Up on its hind legs it is half as high again.</summary>
    public const float Tall = 1.25f;
    /// <summary>Whether it goes about by itself, and not where a scene puts it.</summary>
    public bool Roams { get; private set; }
    /// <summary>Where the middle of its body is over the floor, and the way it faces (degrees).</summary>
    public Vector3 Spot { get; private set; }
    public float Heading { get; private set; }
    /// <summary>It is on its way to somewhere, and how far it has still to go (m).</summary>
    public bool Going => Roams && Rail != null;
    public float Left => Going ? Mathf.Max(0f, goal - Along) : 0f;
    /// <summary>The act it is in.</summary>
    public string Doing => now >= 0 ? takes[now].name : null;

    // The tightest arcs that it goes round in: more, and its back would have to leave the line.
    static readonly float[] Rounds = { 1.5f, 1.1f, 0.85f };
    // The line begins this far behind its hips.
    const float Tail = 0.4f;

    float goal, turning, curls, curled, curlSpeed, coasts;
    int turnedAt = -1;
    // How far each link of it is turned from its hips, and what is left of that from before it last began something else.
    readonly float[] bends = new float[7], left = new float[7], leftSpeed = new float[7];
    bool joins;

    /// <summary>Stands it somewhere, from now on by itself.</summary>
    public void Roam(Vector3 point, Vector3 facing, string take = "Idle")
    {
        Roams = true;
        Rail = null;
        Spot = point;
        Heading = Yaw(facing);
        Speed = Pace = turning = curls = curled = curlSpeed = coasts = 0f;
        shies = shy = shySpeed = 0f;
        Array.Clear(bends, 0, 7);
        Array.Clear(left, 0, 7);
        joins = false;
        foreach (var l in limbs) l.Every = 5;
        Act(take, 0f);
        Place(true);
    }

    /// <summary>
    /// Sets off to a place, if there is a way that its body fits round from how it stands. free: whether it could be at
    /// a point. False if there is none: it has to turn first, or it can't be reached.
    /// </summary>
    public bool Go(Vector3 target, Func<Vector3, bool> free)
    {
        var path = Way(target, free, out float length);
        if (path == null) return false;
        bool stood = Rail == null;
        Rail = Rail.Along(path);
        Along = Tail - ahead[0];
        goal = Along + length;
        joins = true;
        if (!stood) return true;
        Speed = Pace = 0f;
        turning = 0f;
        // At either of these moments of its stride one hind foot is just going to be lifted: the one that is further back.
        float Back(int leg) => Vector3.Dot(Bone(leg == 2 ? "Toe2_1.L" : "Toe2_1.R").position - transform.position, transform.forward);
        round = Back(2) < Back(3) ? BeastLimb.Duty : BeastLimb.Duty - 0.5f;
        return true;
    }

    /// <summary>
    /// The line: what its body lies on now, a turn, and then straight to the place. The first of a few turns to either
    /// side that is clear is not always the shortest, so they are all tried. Null if none is.
    /// </summary>
    List<Vector3> Way(Vector3 target, Func<Vector3, bool> free, out float length)
    {
        length = 0f;
        // Its shoulders are where it begins to turn.
        float lead = ahead[2];
        var start = Under(lead);
        var way = (start - Under(lead - 0.06f)).normalized;
        target.y = start.y;
        const float Step = 0.04f;
        List<Vector3> best = null;
        float least = float.MaxValue;
        foreach (float radius in Rounds)
            foreach (int side in new[] { 1, -1 })
            {
                var path = new List<Vector3>();
                var p = start;
                var d = way;
                float turned = 0f;
                bool there = false;
                for (int i = 0; i < 220 && !there; i++)
                {
                    var to = target - p;
                    float off = Vector3.SignedAngle(d, to, Vector3.up);
                    if (to.magnitude < Step * 1.5f || Mathf.Abs(off) < Step / radius * Mathf.Rad2Deg && Vector3.Dot(d, to) > 0f)
                    {
                        // Straight on from here.
                        int steps = Mathf.Max(1, Mathf.CeilToInt(to.magnitude / Step));
                        for (int k = 1; k <= steps; k++) path.Add(p + to * (k / (float)steps));
                        there = true;
                        break;
                    }
                    turned += Step / radius * Mathf.Rad2Deg;
                    if (turned > 215f) break;
                    d = Quaternion.AngleAxis(side * Step / radius * Mathf.Rad2Deg, Vector3.up) * d;
                    p += d * Step;
                    path.Add(p);
                }
                if (!there) continue;
                float cost = path.Count * Step + turned * 0.006f;
                if (cost >= least || !Clear(path, free)) continue;
                least = cost;
                best = path;
            }
        if (best == null) return null;
        length = lead + best.Count * Step;
        var line = new List<Vector3>();
        for (float s = ahead[0] - Tail; s < lead; s += Step) line.Add(Under(s));
        line.Add(start);
        line.AddRange(best);
        // Its neck lies on what comes after that.
        var last = (best[best.Count - 1] - (best.Count > 1 ? best[best.Count - 2] : start)).normalized;
        for (int k = 1; k <= 30; k++) line.Add(best[best.Count - 1] + last * (k * Step));
        return line;
    }

    /// <summary>The place under it that far ahead of its middle: on its line, if it is on one.</summary>
    Vector3 Under(float ahead) => Rail != null ? Rail.At(Along + ahead) : Spot + Quaternion.Euler(0f, Heading, 0f) * Vector3.forward * ahead;

    /// <summary>Its body goes all along it, and at the end its neck goes on over it.</summary>
    bool Clear(List<Vector3> path, Func<Vector3, bool> free)
    {
        if (free == null) return true;
        for (int i = 4; i < path.Count; i += 4) if (!free(path[i])) return false;
        var end = path[path.Count - 1];
        var on = (end - path[Mathf.Max(0, path.Count - 3)]).normalized;
        return free(end) && free(end + on * ahead[5]) && free(end + on * (ahead[7] + 0.1f));
    }

    /// <summary>Moves it as it stands, up on its hind legs behind a window or a shutter, where its feet aren't seen.</summary>
    public void Shift(Vector3 by) { if (Rail == null) Spot += by; }

    /// <summary>It stops where it is. What it had of speed goes out of it in the next moment.</summary>
    public void Halt()
    {
        if (Rail == null) return;
        coasts = Speed;
        Spot = transform.position;
        Heading = transform.eulerAngles.y;
        Rail = null;
        Speed = Pace = 0f;
        joins = true;
    }

    /// <summary>
    /// Has it turn on the spot, stepping round; called each frame for as long as it should. rate: degrees a second.
    /// Returns how far it has still to turn.
    /// </summary>
    public float Turn(Vector3 toward, float rate, float dt)
    {
        if (Rail != null) return 180f;
        float off = Mathf.DeltaAngle(Heading, Yaw(toward));
        float want = Mathf.Sign(off) * Mathf.Min(rate, Mathf.Abs(off) * 2.6f);
        turning = Mathf.MoveTowards(turning, want, rate * 2.5f * dt);
        Heading += Mathf.Clamp(turning * dt, -Mathf.Abs(off), Mathf.Abs(off));
        curls = Mathf.Clamp(off * 0.8f, -40f, 40f);
        turnedAt = Time.frameCount;
        return Mathf.Abs(off);
    }

    // How much of its bend each link has: the head goes first.
    static readonly float[] Curl = { 0f, 0.10f, 0.26f, 0.42f, 0.62f, 0.82f, 1f };

    /// <summary>Puts it where it stands by itself, or bends it to its line, and eases it out of how it was bent before.</summary>
    void Bear(float dt)
    {
        var target = headings;
        if (Rail == null)
        {
            if (Time.frameCount - turnedAt > 1) { turning = Mathf.MoveTowards(turning, 0f, 260f * dt); curls = 0f; }
            coasts = Mathf.MoveTowards(coasts, 0f, 5f * dt);
            Spot += Quaternion.Euler(0f, Heading, 0f) * Vector3.forward * (coasts * dt);
            curled = Mathf.SmoothDamp(curled, curls, ref curlSpeed, 0.3f, 200f, Mathf.Max(1e-4f, dt));
            transform.SetPositionAndRotation(Spot, Quaternion.Euler(0f, Heading, 0f));
            for (int i = 0; i < 7; i++) target[i] = Heading + curled * Curl[i];
        }
        else
        {
            var way = Rail.Way(Along + ahead[0] - 0.12f, Along + ahead[1]);
            var facing = Quaternion.LookRotation(way);
            transform.SetPositionAndRotation(Rail.At(Along + ahead[0]) - facing * new Vector3(0f, 0f, ahead[0]), facing);
            for (int i = 0; i < 7; i++) target[i] = Yaw(i == 0 ? way : Rail.Way(Along + ahead[i], Along + ahead[i + 1]));
            Spot = transform.position;
            Heading = target[0];
            curled = curls = curlSpeed = 0f;
        }
        if (joins)
        {
            // It is asked for another shape all at once: it keeps the one it had, and lets go of it.
            for (int i = 1; i < 7; i++) { left[i] = Mathf.DeltaAngle(target[i] - target[0], bends[i]); leftSpeed[i] = 0f; }
            joins = false;
        }
        float before = 0f;
        for (int i = 1; i < 7; i++)
        {
            left[i] = Mathf.SmoothDamp(left[i], 0f, ref leftSpeed[i], 0.28f, 400f, Mathf.Max(1e-4f, dt));
            bends[i] = Mathf.DeltaAngle(target[0], target[i]) + left[i];
            float bend = bends[i] + shy * Shy[i];
            chain[i].rotation = Quaternion.AngleAxis(bend - before, Vector3.up) * chain[i].rotation;
            before = bend;
            headings[i] = target[0] + bends[i];
        }
    }

    // How far its neck gives way to what is beside its head (degrees, to its right), and how much of that each link has.
    float shies, shy, shySpeed;
    static readonly float[] Shy = { 0f, 0f, 0f, 0.15f, 0.45f, 0.75f, 1f };
    static readonly float[] Aside = { 15f, 30f, 45f, 60f, 75f };
    static readonly Collider[] beside = new Collider[8];

    /// <summary>Its neck is a metre long, and it looks about: where its head would be in something, it holds it to the side that is free.</summary>
    void Feel(float dt)
    {
        if (Time.frameCount % 3 == 0)
        {
            var root = chain[4].position;
            var head = chain[6].position;
            var snout = head + (head - chain[5].position).normalized * 0.32f;
            // On its way round, where its head will be in a moment counts as well.
            float soon = Rail == null ? Mathf.Clamp(turning * 0.35f, -30f, 30f) : 0f;
            bool Open(float turn, float room) => Free(root, head, snout, turn - shy, room) && (Mathf.Abs(soon) < 4f || Free(root, head, snout, turn - shy + soon, room));
            // It comes back only when there is a little more room than it needs.
            if (Open(0f, shies == 0f ? 0.06f : 0.12f)) shies = 0f;
            else if (shies == 0f || !Open(shies, 0.06f))
            {
                float first = shies != 0f ? Mathf.Sign(shies) : curled < 0f ? -1f : 1f, found = shies;
                foreach (float a in Aside)
                {
                    if (Open(first * a, 0.1f)) { found = first * a; break; }
                    if (Open(-first * a, 0.1f)) { found = -first * a; break; }
                }
                shies = found;
            }
        }
        shy = Mathf.SmoothDamp(shy, shies, ref shySpeed, 0.18f, 260f, Mathf.Max(1e-4f, dt));
    }

    /// <summary>Whether there is nothing where its head would be if its neck went round by that much.</summary>
    bool Free(Vector3 root, Vector3 head, Vector3 snout, float turn, float room)
    {
        var round = Quaternion.AngleAxis(turn, Vector3.up);
        Vector3 from = root + round * (head - root), to = root + round * (snout - root);
        // The floor is there to be smelled at.
        from.y = Mathf.Max(from.y, transform.position.y + 0.2f);
        to.y = Mathf.Max(to.y, transform.position.y + 0.2f);
        int n = Physics.OverlapCapsuleNonAlloc(from, to, room, beside, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!beside[i].transform.IsChildOf(transform)) return false;
        return true;
    }

    /// <summary>Its hands and feet while it stands: the one that is worst left behind steps first, and never both of a pair.</summary>
    void Stance(float dt)
    {
        int worst = -1;
        for (int i = 0; i < 4; i++) if (worst < 0 || limbs[i].Astray > limbs[worst].Astray) worst = i;
        for (int i = 0; i < 4; i++)
        {
            // 0 and 1 are its hands, 2 and 3 its feet; left, right.
            bool pair = limbs[i ^ 1].Airborne;
            int up = 0;
            for (int k = 0; k < 4; k++) if (k != i && limbs[k].Airborne) up++;
            bool may = !pair && (up == 0 && i == worst || up <= 1 && limbs[i].Astray > 0.24f);
            limbs[i].Stand(headings[i < 2 ? 3 : 0], transform.position.y, turning, Spot, may, dt);
        }
    }
}
