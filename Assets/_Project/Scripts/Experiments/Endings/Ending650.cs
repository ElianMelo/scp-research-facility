using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-650, "Startling Statue". It is never seen to move, it makes no sound, and it touches nobody: it is only ever
/// suddenly right behind whoever is watching it. Its file wants three observers. There is one. So nothing here plays a
/// sting, and nothing moves while the eyes are open: all of it happens in the blinks, and the operator does the rest to
/// themselves.
/// (Game addition: the file has it hurting no one. Here somebody dies of it, alone, of fright.)
/// </summary>
public sealed class Ending650 : Ending
{
    protected override (string, string, string[]) File => ("650-08", "DECEASED", new[]
    {
        "Heart failure. No injuries. Found under the desk with their eyes open.",
        "",
        "SCP-650 is to be watched by three people at all times. One was on duty.",
        "",
        "It has not moved since. It is crouched in the corner of the control room with its face to the wall, and everyone who has seen it says the same thing: it looks frightened.",
    });

    EndingActor statue;
    Light behind;
    float open;

    protected override IEnumerator Story()
    {
        var way = AnyWay();
        var ways = Ways();
        var second = ways.Length > 1 && (ways[0].frame - way.frame).sqrMagnitude < 0.01f ? ways[1] : ways.Length > 0 ? ways[0] : way;
        var toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        statue = Actor();
        yield return Black(1.6f);

        // ---- no hum, no fan, no steps. There has never been a room this quiet.
        Sit();
        if (experiment.Screen != null)
        {
            experiment.Screen.Log("OBSERVERS REQUIRED: 3", TerminalScreen.White);
            experiment.Screen.Log("OBSERVERS PRESENT:  1", TerminalScreen.Red);
        }
        World(0f, 30f);
        Under(EndingAudio.Ring(), 0.035f);
        statue.Stand(way.In(-0.05f), Vector3.ProjectOnPlane(seat - way.frame, Vector3.up));
        statue.Hold("Pose10");
        var fill = Lamp("Door", way.In(0.9f) + Vector3.up * 2.1f, new Color(0.86f, 0.95f, 1f), 3.2f, 1.7f, OnlyThem | Room, way.In(-0.05f) + Vector3.up * 1.1f, 80f, true);
        yield return Shot(4.2f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.55f;
            ScreenLight = 0.75f;
            if (At(0.4f)) { breathRate = 14f; breathVolume = 0.16f; }
            if (At(0.7f)) Write("OBSERVERS REQUIRED:  3\nOBSERVERS PRESENT:  1", 3.0f);
            if (At(0.7f)) Sound(AnomalyAudio.Click(), 0.25f);
            if (t < 2.5f) Look(Monitor, 0.8f);
            else Look(way.frame + Vector3.up * 1.35f, 1.1f);
        });

        // ---- it is in the door. As long as somebody looks at it, it is only a statue. The eyes hold out for nine seconds.
        yield return Shot(9.0f, (t, u) =>
        {
            Look(way.frame + Vector3.up * 1.35f, 0.9f);
            Zoom(BaseFov - 22f, 6f);
            unsteady = 0.6f + 0.9f * u;
            open += Time.deltaTime;
            dry = Smooth(1.5f, 8.4f, t);
            blur = 0.25f * Smooth(5f, 8.6f, t);
            // They want to close. They are not let.
            lids = 0.10f * dry + 0.34f * Pinch(t, 4.6f, 0.45f) + 0.46f * Pinch(t, 6.5f, 0.5f) + 0.62f * Pinch(t, 7.7f, 0.38f);
            if (At(3f)) { breathRate = 0f; Sound(EndingAudio.Breath(true, 0), 0.3f); }
            if (At(4.6f)) { heartRate = 84f; heartVolume = 0.3f; }
            if (At(8.5f)) Blink(() => { statue.Shown = false; dry = 0f; blur = 0f; lids = 0f; }, 0.09f);
        });

        // ---- gone.
        fill.enabled = false;
        statue.Shown = false;
        var spots = new[] { second.frame + Vector3.up * 1.3f, Monitor + Vector3.up * 0.1f, office.Behind + Vector3.up * 0.9f, seat - ahead * 1.2f - toDoor * 1.2f };
        yield return Shot(6.2f, (t, u) =>
        {
            Clearing();
            Zoom(BaseFov, 0.5f);
            unsteady = 1.7f;
            heartRate = 104f + 14f * u;
            heartVolume = 0.42f;
            if (At(0.35f)) { breathRate = 34f; breathVolume = 0.3f; }
            var at = t < 0.7f ? way.frame + Vector3.up * 1.35f : t < 1.9f ? spots[0] : t < 2.8f ? seat + ahead : t < 4.5f ? spots[2] : spots[1];
            Look(at, t < 0.7f ? 0.5f : 0.62f);
            if (At(3.6f)) Blink();
        });

        // ---- back at the desk. The monitor goes out, and then there is only its glass, and the room behind them in it.
        var beside = Vector3.Cross(Vector3.up, ahead) * (Vector3.Dot(Vector3.Cross(Vector3.up, ahead), toDoor) >= 0f ? 0.36f : -0.36f);
        var back = seat - ahead * 0.62f;
        behind = Lamp("Behind", seat + Vector3.up * 0.75f - beside * 1.6f + ahead * 0.25f, new Color(0.88f, 0.95f, 1f), 4.5f, 0f, OnlyThem, seat - ahead * 1.2f + beside, 95f);
        yield return Shot(9.4f, (t, u) =>
        {
            // Their own arms would hang in the glass, where their own dark shape already is.
            if (At(0f)) Hands(false);
            if (At(0f)) Behind(seat - ahead * 1.45f + beside * 1.7f, "Pose10", 0.12f);
            RoomLight = Mathf.Lerp(0.55f, 0.16f, Smooth(0.8f, 1.8f, t));
            ScreenLight = Mathf.Lerp(0.75f, 0.03f, Smooth(0.8f, 1.4f, t));
            Reflect = 1f;
            if (At(0.9f)) { ScreenOut = true; Sound(Monitor, EndingAudio.PowerDown(), 0.22f, 1.3f); }
            behind.intensity = 6.5f * Smooth(1.0f, 2.2f, t);
            Look(Monitor + Vector3.up * 0.02f, 1.0f);
            Zoom(BaseFov - 12f * Smooth(1.5f, 7f, t), 2f);
            unsteady = 1.1f;
            heartRate = 96f + 14f * u;
            // It is by the wall. It is nearer. It is at their shoulder. (Raised a little: a statue is shorter than the
            // glass is high, and its feet are not in it.)
            if (At(4.1f)) Blink(() => Behind(seat - ahead * 0.85f + beside * 1.35f, "Pose14", 0.2f), 0.1f);
            if (At(4.6f)) { breathRate = 0f; Sound(EndingAudio.Breath(true, 2), 0.36f, 1.1f); }
            if (At(6.6f)) Blink(() => Behind(seat - ahead * 0.32f + beside * 1.05f, "Pose11", 0.34f), 0.1f);
        });

        // ---- the chair comes round. Slowly. It would be better not to.
        var face = seat - ahead * 0.46f;
        yield return Shot(5.4f, (t, u) =>
        {
            if (At(0f)) { Behind(back, "Pose11"); statue.HeadOver(face); behind.enabled = false; Hands(true); }
            Reflect = 0f;
            if (At(0.2f)) Sound(OfficeAudio.Scrape(2), 0.12f, 1.5f);
            RoomLight = 0.16f + 0.16f * Smooth(0.6f, 2.2f, t);
            unsteady = 1.5f;
            heartRate = 118f + 20f * u;
            heartVolume = 0.42f + 0.25f * u;
            var round = seat + Quaternion.AngleAxis(178f * Smooth(0.2f, 3.0f, t), Vector3.up) * ahead;
            var to = Vector3.Lerp(round + Vector3.down * 0.1f, statue.Head, Smooth(2.1f, 3.1f, t));
            Look(to, 0.35f);
            Zoom(BaseFov - 6f, 3f);
        });

        // ---- every time the eyes shut it is something else, and there is less room.
        var near = Lamp("Near", seat + Vector3.up * 0.55f + ahead * 0.35f + toDoor * 0.4f, new Color(0.86f, 0.95f, 1f), 2.4f, 0.9f, OnlyThem, face, 80f);
        yield return Shot(7.6f, (t, u) =>
        {
            Look(statue.Head, 0.22f);
            unsteady = 1.7f + u;
            dry = 0.5f * Smooth(0f, 1.2f, t);
            lids = 0.14f * dry;
            tunnel = 0.1f + 0.42f * u;
            heartRate = 138f + 44f * u;
            heartVolume = 0.65f + 0.3f * u;
            Muffle(0.5f * u);
            if (At(0.9f)) Next("Pose13", 0.42f);
            if (At(2.5f)) Next("Pose04", 0.44f);
            if (At(3.9f)) Next("Pose08", 0.36f);
            if (At(5.0f)) Next("Pose02", 0.32f);
            if (At(5.8f)) Next("Pose09", 0.30f);
            if (At(6.5f)) Next("Pose11", 0.24f);
            fade = 0.7f * Smooth(4.6f, 7.6f, t);
        });
        // The heart has been going too fast to go on. It misses, and misses again.
        yield return Shot(3.6f, (t, u) =>
        {
            heartRate = 0f;
            Look(statue.Head, 0.4f);
            unsteady = 1f - u;
            dry = 0.42f;
            fade = 0.7f + 0.2f * u;
            tunnel = 0.52f + 0.48f * Smooth(0f, 3f, t);
            blur = 0.5f * u;
            if (At(0.25f)) Beat(1f, 0.85f);
            if (At(1.25f)) Beat(0.7f, 0.7f);
            if (At(2.5f)) Beat(0.35f, 0.6f);
            // The eyes stay open.
        });
        near.enabled = behind.enabled = false;
        yield return Black(2.8f, t => { if (At(0f)) Under(null, 0f); if (At(0.6f)) Sound(EndingAudio.Fall(), 0.35f, 0.9f); });

        // ---- nobody is watching it now but a camera.
        Muffle(0f);
        RoomLight = 0.5f;
        ScreenLight = 0.6f;
        ScreenOut = false;
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat - ahead * 0.12f, Vector3.up), 155f);
        var chair = new Vector3(seat.x, floorY + 0.7f, seat.z);
        var corner = Hiding(chair, out var lens);
        var hung = Lamp("Camera", lens, Color.white, 9f, 3.5f, Everything, Vector3.Lerp(corner, chair, 0.5f), 105f, true);
        statue.Stand(Vector3.ProjectOnPlane(seat - ahead * 0.10f, Vector3.up) + Vector3.up * floorY, lens - seat);
        statue.Hold("Pose11");
        Camera00(lens, corner + Vector3.up * 0.4f, chair, "CAM 00   CONTROL ROOM\n+00:02:31\nOBSERVERS PRESENT:  0");
        var pale = Lamp("Pale", Vector3.Lerp(corner, lens, 0.35f) + Vector3.up * 0.3f, Color.white, 4f, 2.2f, OnlyThem);
        yield return Shot(6.6f, (t, u) =>
        {
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.1f);
            // It has taken their chair. The picture skips, and it is in the corner, with its face to the wall.
            if (At(3.5f))
            {
                tear = 1f;
                Sound(AnomalyAudio.Static(), 0.25f);
                statue.Stand(corner, corner - Vector3.ProjectOnPlane(seat - ahead * 0.6f, Vector3.up));
                statue.Hold("Pose04");
                Label("CAM 00   CONTROL ROOM\n+00:02:32\nOBSERVERS PRESENT:  0");
            }
            if (t > 6.4f) level = 0f;
        });
        hung.enabled = pale.enabled = false;
        Under(null, 0f);
    }

    /// <summary>Lids that are fought: down, and forced up again.</summary>
    static float Pinch(float t, float at, float half) => Mathf.Clamp01(1f - Mathf.Abs(t - at) / half);

    void Clearing()
    {
        dry = blur = lids = 0f;
    }

    void Behind(Vector3 at, string pose, float raised = 0f)
    {
        statue.Shown = true;
        statue.Stand(new Vector3(at.x, floorY + raised, at.z), ahead);
        statue.Hold(pose);
    }

    /// <summary>In a blink: another pose, its face this far from the operator's.</summary>
    void Next(string pose, float from) => Blink(() =>
    {
        statue.Stand(new Vector3(seat.x, floorY, seat.z) - ahead * 0.7f, ahead);
        statue.Hold(pose);
        statue.HeadOver(seat - ahead * from);
    }, 0.06f);

    /// <summary>
    /// A corner of the room far from the desk with a floor to crouch on, and where the camera has to be to see into it:
    /// nothing may stand on the first stretch of floor between the two.
    /// </summary>
    Vector3 Hiding(Vector3 from, out Vector3 lens)
    {
        var best = office.Behind;
        lens = Corner(best + Vector3.up * 0.5f, from);
        var middle = Vector3.ProjectOnPlane(seat - ahead * 0.8f, Vector3.up) + Vector3.up * floorY;
        float most = float.MinValue;
        foreach (var p in office.Floor)
            foreach (float inwards in new[] { 0.45f, 0.65f, 0.9f })
            {
                var plan = new Vector3(p.x, floorY, p.y);
                var q = Floor(plan + (middle - plan).normalized * inwards, 0.3f);
                if (Vector3.Dot(q - from, ahead) > 0.3f) continue;
                var c = Corner(q + Vector3.up * 0.5f, from);
                var way = Vector3.ProjectOnPlane(c - q, Vector3.up).normalized;
                // Not with the chair in front of it.
                float score = (q - from).magnitude - inwards * 0.8f - 0.12f * Mathf.Max(0f, 18f - Vector3.Angle(Vector3.ProjectOnPlane(from - c, Vector3.up), Vector3.ProjectOnPlane(q - c, Vector3.up)));
                for (float d = 0.2f; d < 1.5f; d += 0.2f)
                    if (legs != null && !legs.Near(q + way * d, 0.05f).HasValue) score -= 0.7f;
                if (score > most) { most = score; best = q; lens = c; }
            }
        best.y = floorY;
        return best;
    }
}
