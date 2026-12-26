using UnityEngine;

/// <summary>
/// SCP-939 out in the halls, on its own feet (EndingBeast). It is more than two metres long, so the places of a hall
/// are only roughly where it stands: it keeps its nose off the glass and its back out of the walls, gets up on its hind
/// legs at a window, and comes up to it then; it stands in a doorway with its claws over the sill, and is driven back out
/// of it by the shutter.
/// </summary>
public partial class HallStalker
{
    // How far out from a pane or a shutter its middle is: on all fours, so that it can turn its head round, and up against it.
    const float Off = 1.32f, Against = 1.07f;
    // From its middle to the end of its nose, and a little over.
    const float Nose = 1.26f;
    // Out from the sill of an open door.
    const float Across = 0.4f;

    static readonly Collider[] touching = new Collider[8];
    float turnsFor;
    Vector3 front = Vector3.forward;

    OfficeDoor DoorOf(Office.Spot s) => s.door >= 0 && s.door < office.Doors.Length ? office.Doors[s.door] : null;

    /// <summary>The way into the room through that window or door, and the point of it that a place is at.</summary>
    bool Opening(Office.Spot s, out Vector3 inward, out Vector3 sill)
    {
        inward = sill = Vector3.zero;
        if (s.place == Office.Place.Glass && s.pane >= 0)
        {
            var pane = office.Panes[s.pane];
            inward = Flat(pane.Inward);
            sill = s.point + inward * Vector3.Dot(pane.Centre - s.point, inward);
            return true;
        }
        if (s.place != Office.Place.Door || DoorOf(s) == null) return false;
        // A place at a door is in the doorway, on the room's side of the sill.
        sill = DoorOf(s).Sill;
        inward = Flat(DoorOf(s).Inward);
        return true;
    }

    /// <summary>Where it stands for one of the hall's places, and which way it looks there.</summary>
    Vector3 Berth(Office.Spot s, out Vector3 facing)
    {
        facing = Flat(eye.transform.position - s.point);
        if (!Opening(s, out var inward, out var sill))
        {
            var p = s.point;
            if (s.place == Office.Place.Behind && Back(ref p, ref facing)) return p;
            Room(ref p, ref facing, s.place != Office.Place.Behind);
            return p;
        }
        bool door = s.place == Office.Place.Door;
        if (door) facing = inward;
        float off = door && !DoorOf(s).Closing ? Across : Off;
        // Not over the edge of a catwalk.
        while (off > Across + 0.05f && !Physics.Raycast(sill - inward * (off + 0.3f) + Vector3.up * 0.4f, Vector3.down, 0.9f, ~0, QueryTriggerInteraction.Ignore)) off -= 0.08f;
        var at = sill - inward * off;
        at.y = s.point.y;
        // Where there is less floor before a pane than it is long, it stands along the glass, turned to whoever is behind it.
        if (!door && off < Nose)
        {
            float turn = Mathf.Min(82f, Mathf.Acos(Mathf.Clamp01((off - 0.2f) / Nose)) * Mathf.Rad2Deg), side = Mathf.Sign(Vector3.SignedAngle(inward, Flat(eye.transform.position - at), Vector3.up));
            facing = Quaternion.AngleAxis(turn * side, Vector3.up) * inward;
            if (!Roomy(at, facing) && Roomy(at, Quaternion.AngleAxis(-turn * side, Vector3.up) * inward)) facing = Quaternion.AngleAxis(-turn * side, Vector3.up) * inward;
            // Its hips go back along the glass, so that it is its head that is in the window.
            var back = at - Vector3.Cross(Vector3.up, inward) * (Mathf.Sign(Vector3.SignedAngle(inward, facing, Vector3.up)) * 0.5f);
            if (Physics.Raycast(back + Vector3.up * 0.4f, Vector3.down, 0.9f, ~0, QueryTriggerInteraction.Ignore) && Fits(back)) at = back;
        }
        return at;
    }

    /// <summary>In the room, behind whoever is at the desk: its face comes up to them, and the rest of it is further back.</summary>
    bool Back(ref Vector3 point, ref Vector3 facing)
    {
        var them = new Vector3(eye.transform.position.x, point.y, eye.transform.position.z);
        var back = Flat(point - them);
        foreach (float off in new[] { 0.6f, 0.4f, 0.25f })
            for (int k = 0; k < 13; k++)
            {
                var d = Quaternion.AngleAxis((k + 1) / 2 * (k % 2 == 0 ? -15f : 15f), Vector3.up) * back;
                var p = them + d * (Nose + off);
                if (!office.Inside(new Vector2(p.x, p.z), 0.3f) || !Roomy(p, -d)) continue;
                (point, facing) = (p, -d);
                return true;
            }
        return false;
    }

    /// <summary>The nearest way to stand about there with no part of it in a wall.</summary>
    static void Room(ref Vector3 point, ref Vector3 facing, bool moves)
    {
        var (from, way) = (point, facing);
        for (int step = 0; step <= (moves ? 4 : 0); step++)
            foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f, 60f, -60f, 80f, -80f })
            {
                var d = Quaternion.AngleAxis(turn, Vector3.up) * way;
                var p = from + way * (step * 0.22f);
                if (!Roomy(p, d)) continue;
                point = p;
                facing = d;
                return;
            }
    }

    /// <summary>Whether it has room to stand there and look that way.</summary>
    static bool Roomy(Vector3 p, Vector3 d)
    {
        foreach (float z in new[] { -0.72f, -0.3f, 0.2f, 0.65f, 1.1f })
            if (Physics.OverlapCapsuleNonAlloc(p + d * z + Vector3.up * 0.5f, p + d * z + Vector3.up * 0.95f, 0.16f, touching, ~0, QueryTriggerInteraction.Ignore) > 0) return false;
        return true;
    }

    static bool Fits(Vector3 p) => Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.55f, p + Vector3.up * 0.95f, 0.26f, touching, ~0, QueryTriggerInteraction.Ignore) == 0;

    /// <summary>It is suddenly there, standing.</summary>
    void Land(Office.Spot s)
    {
        position = Berth(s, out front);
        facing = front;
        figure.Land(position, front);
    }

    /// <summary>On its way, on its own feet.</summary>
    void Prowl(float dt)
    {
        var beast = figure.Beast;
        position = beast.Spot;
        if (beast.Going)
        {
            facing = beast.Forward;
            beast.Haste = 1.5f;
            beast.Pace = Mathf.Min(0.8f, Mathf.Sqrt(2.4f * beast.Left) + 0.06f);
            if (beast.Left > 0.03f) return;
            beast.Halt();
            walking = false;
            Berth(spot, out front);
            if (state != State.Passing) Stand();
            return;
        }
        // Round to where it is going (LateUpdate turns it), until there is a way from there.
        turnsFor += dt;
        facing = Flat(goal - position);
        if (figure.Reared) return;
        float off = Vector3.Angle(facing, beast.Forward);
        if (off < 70f && beast.Go(goal, Fits) || (off < 5f || turnsFor > 4f) && beast.Go(goal, null)) beast.Act("Stalk", 0.4f);
        else if (turnsFor > 5f) { walking = false; front = beast.Forward; Stand(); }
    }

    /// <summary>What it does where it stands: up at the glass, and up at a shutter that comes down in front of it.</summary>
    void Bearing(float dt)
    {
        var beast = figure.Beast;
        if (!walking && beast.Going) beast.Halt();
        position = beast.Spot;
        if (walking || spot == null || !Opening(spot, out var inward, out var sill)) return;
        bool shutter = spot.place == Office.Place.Door;
        if (shutter && !DoorOf(spot).Closing) { figure.Rear = 0f; return; }
        figure.Rear = 58f;
        if (!shutter && !figure.Reared) return;
        // It leans up to a pane once it is up; a shutter that falls pushes it out at once.
        float near = shutter ? Against : Against * Mathf.Max(0.4f, Vector3.Dot(front, inward));
        float off = Vector3.Dot(sill - beast.Spot, inward), to = Mathf.MoveTowards(off, near, dt * (shutter ? 2.4f : 0.22f));
        if (shutter || off > near) beast.Shift(inward * (off - to));
    }
}
