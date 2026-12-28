using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-650 out of the chemical chamber. Its test log: in the fog nobody can see it, and so it moves; when the fog cleared it stood with
/// its face to the wall; and there are two handprints on it that oil doesn't lie on, and they fit one pair of hands. So the fog does
/// here what blinks do elsewhere. It is in the control room, it closes and opens, and each time it opens there is less room. The
/// operator gets out onto the catwalk, and there it stands, at the edge that has no rail, with its back to them. Nobody would not. They
/// push. It falls four metres, and they hear it land. It has never been touched by anybody, and it learns quickly.
/// (Game additions: that it can be pushed, and that it pushes back. It is the only one of the four in which it touches anybody.)
/// </summary>
public sealed partial class Ending650
{
    IEnumerator Rail()
    {
        var home = Vector3.ProjectOnPlane(seat, Vector3.up) + Vector3.up * floorY;
        statue = Actor();
        var arms = StatueArms.On(statue);
        statue.Shown = false;
        yield return Black(0.1f);
        // A door with a catwalk outside, and on that a place where there is nothing beside it but air.
        Way way = default;
        Vector3 edge = default, off = default;
        bool found = false;
        var ways = Ways();
        int from_ = Random.Range(0, Mathf.Max(1, ways.Length));
        for (int i = 0; i < ways.Length && !found; i++) { way = ways[(from_ + i) % ways.Length]; found = Brink(way, out edge, out off); }
        // There isn't one in every room; then it has to do with the chair and the door.
        if (!found) { yield return Observation(); yield break; }

        float deep = Cast(edge + off * 0.8f + Vector3.up * 0.3f, Vector3.down, 12f, out var bottom) ? floorY - bottom.point.y : 4f;
        var down = new Vector3(edge.x, floorY - deep, edge.z) + off * 2.0f;
        var toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        // Out of the chair, through the door, and along to it. They stop an arm's length short.
        var short_ = edge - off * 0.20f - off * 0.60f;
        var line = new[] { home, way.In(0.55f), way.In(-0.1f), Outside(way), short_ };
        MakeWay(home, way.In(0f));
        // Where it is each time that the fog opens in the room: over there, nearer, there.
        var far = Floor(home - toDoor * 2.1f, 0.6f);
        var close = Floor(home - toDoor * 1.25f - ahead * 0.3f, 0.5f);

        fogged = new Color(0.74f, 0.78f, 0.54f);
        opens = 0.35f;
        float next = 0f;
        void Coughs(float t, float every, float loud)
        {
            if (t < next) return;
            next = t + every * Random.Range(0.8f, 1.25f);
            Sound(SoundBank.Take("Choke", Random.Range(0, 6)) ?? EndingAudio.Breath(true, 1), loud, 1.05f);
            Blow(3.5f, 0f, 0f);
        }
        var cabin = Lamp("Cabin", seat + Vector3.up * 0.8f - ahead * 0.5f, new Color(0.90f, 0.98f, 0.80f), 5f, 0f, Room | OnlyThem);

        yield return Black(1.4f, t => { if (At(0.2f)) Under(AnomalyAudio.Hiss(), 0.16f); });

        // ---- the gas has come out of the chamber, and in under the door.
        Sit();
        World(0.3f, 1f);
        if (experiment.Screen != null) experiment.Screen.Log("GAS IN THE CONTROL ROOM", TerminalScreen.Red);
        yield return Shot(5.6f, (t, u) =>
        {
            level = Smooth(0f, 0.5f, t);
            RoomLight = 0.8f;
            mist = 0.10f + 0.62f * Smooth(0f, 5.2f, t);
            if (At(0.6f)) { Write("OBSERVERS PRESENT:  1\nVISIBILITY:  1 METRE", 3.0f); Sound(AnomalyAudio.Click(), 0.25f); }
            Look(t < 2.0f ? Monitor : home + ahead * 0.3f - toDoor * 1.6f + Vector3.up * 1.1f, 1.2f);
            unsteady = 1.2f;
            if (t > 2.4f) Coughs(t, 2.0f, 0.34f);
            heartRate = 84f + 10f * u;
            heartVolume = 0.3f;
        });

        // ---- it opens. It closes. It opens.
        next = 1.2f;
        statue.Shown = true;
        statue.Stand(far, home - far);
        statue.Hold("Pose12");
        void Wave(float t, float from, float opened, float shut, float least)
        {
            float open = Smooth(from, opened, t) * (1f - Smooth(shut, shut + 0.9f, t));
            mist = Mathf.Min(mist, Mathf.Lerp(0.98f, least, open));
        }
        yield return Shot(9.8f, (t, u) =>
        {
            RoomLight = 0.8f;
            unsteady = 1.7f;
            cabin.intensity = 2.0f;
            heartRate = 100f + 24f * u;
            heartVolume = 0.38f + 0.12f * u;
            mist = 1f;
            Wave(t, 1.0f, 2.0f, 2.7f, 0.34f);
            Wave(t, 4.2f, 5.0f, 5.5f, 0.30f);
            Wave(t, 7.0f, 7.8f, 8.4f, 0.34f);
            if (At(3.9f)) { statue.Stand(close, home - close); statue.Hold("Pose13"); }
            if (At(6.9f)) { statue.Stand(home, Vector3.ProjectOnPlane(seat - home, Vector3.up) + toDoor); statue.Hold("Pose09"); var by = seat - toDoor * 0.62f; statue.Stand(new Vector3(by.x, floorY, by.z), toDoor); statue.HeadOver(seat - toDoor * 0.50f); }
            // Where it was, and then where it is.
            Look(t < 6.9f ? statue.Head : t < 7.6f ? close + Vector3.up * 1.1f : statue.Head, t < 6.9f ? 1.0f : 0.5f);
            Coughs(t, 2.6f, 0.30f);
            if (At(7.9f)) Sound(EndingAudio.Breath(true, 1), 0.45f, 1.1f);
        });

        // ---- out. Backwards, because of what is in there.
        float whole = Whole(line), sill = Whole(new[] { line[0], line[1], line[2] });
        const float Out = 5.4f;
        yield return Shot(Out, (t, u) =>
        {
            float s = Mathf.Lerp(0f, sill + 0.5f, Goes(0f, Out - 0.3f, t));
            var on = Along(line, s);
            eye = new Vector3(on.x, Mathf.Lerp(seat.y, floorY + 1.56f, Smooth(0f, 0.8f, t)) + 0.02f * Mathf.Abs(Mathf.Sin(s * 4.2f)), on.z);
            if (At(0.1f)) { Sound(OfficeAudio.Scrape(1), 0.3f, 1.2f); statue.Shown = false; }
            for (int i = 0; i < 7; i++) if (At(0.8f + i * 0.58f)) Sound(eye + Vector3.down * 1.5f, OfficeAudio.Step(i < 4 ? 0 : 1, i), 0.34f, 1f, 9f);
            mist = 0.86f + 0.12f * Mathf.Sin(t * 1.4f);
            unsteady = 2f;
            heartRate = 128f;
            heartVolume = 0.42f;
            Look(t < 3.9f ? Vector3.Lerp(home, eye, 0.2f) + Vector3.up * 1.2f - Vector3.up * floorY : Vector3.Lerp(eye, edge + Vector3.up * 1.4f, 0.9f), t < 3.9f ? 0.7f : 1.1f);
            Coughs(t, 2.2f, 0.36f);
        });

        // ---- there. It has its back to them.
        statue.Shown = true;
        statue.Stand(edge - off * 0.20f, off);
        statue.Hold("Pose13");
        cabin.enabled = false;
        var over = Lamp("Over", short_ - off * 0.2f + Vector3.up * 2.3f + Vector3.Cross(off, Vector3.up) * 0.5f, new Color(0.92f, 1f, 0.76f), 5f, 0f, Halls | OnlyThem, edge + Vector3.up * 1.0f, 75f, true);
        // And a little from behind them, or their own arms are only black.
        var fill = Lamp("Fill", short_ - off * 0.5f + Vector3.up * 1.95f - Vector3.Cross(off, Vector3.up) * 0.4f, new Color(0.86f, 1f, 0.74f), 2.6f, 0f, Everything);
        var pit = Lamp("Pit", down + Vector3.up * 2.6f + off * 0.9f, new Color(0.56f, 1f, 0.34f), 6.5f, 0f, Everything);
        var shoulders = statue.Chest;
        // The place between its shoulders where one would push.
        var push = shoulders.at + Vector3.down * 0.03f - off * Behind_;
        var acrossIt = Vector3.Cross(Vector3.up, off);
        Mark prints = null;
        const float Reaches = 4.3f, Touches = 5.7f, Pushes = 7.3f, Lands = Pushes + 1.75f;
        var base_ = (at: statue.Root.position, turn: statue.Root.rotation);
        var toes = edge - off * 0.02f;
        bool fell = false;
        yield return Shot(Lands + 1.5f, (t, u) =>
        {
            float s = Mathf.Lerp(sill + 0.5f, whole, Goes(0.2f, 3.3f, t));
            var on = Along(line, s);
            eye = new Vector3(on.x, floorY + 1.55f, on.z) + off * (0.16f * Smooth(Pushes - 0.1f, Pushes + 0.22f, t) - 0.10f * Smooth(Pushes + 0.5f, Pushes + 1.4f, t));
            for (int i = 0; i < 4; i++) if (At(0.5f + i * 0.72f)) Sound(eye + Vector3.down * 1.5f, OfficeAudio.Step(1, i), 0.30f, 0.92f, 9f);
            mist = Mathf.Lerp(0.95f, 0.26f, Smooth(0.6f, 3.4f, t));
            over.intensity = 5.5f * Smooth(0.6f, 3.0f, t);
            fill.intensity = 1.1f * Smooth(2.5f, 4.5f, t);
            unsteady = t < Pushes ? 1.1f : 1.8f;
            breathRate = t < Reaches ? 22f : 0f;
            breathVolume = 0.2f;
            if (At(Touches + 0.2f)) Sound(EndingAudio.Breath(true, 1), 0.34f, 0.8f);
            heartRate = t < Pushes ? 108f + 26f * Smooth(3f, Pushes, t) : 140f;
            heartVolume = 0.42f + 0.2f * Smooth(3f, Pushes, t);
            var toppled = Mathf.Max(0f, t - Pushes - 0.05f);
            float angle = Mathf.Min(150f, 7f * (Mathf.Exp(3.4f * toppled) - 1f));
            var tip = Quaternion.AngleAxis(angle, Vector3.Cross(Vector3.up, off));
            Look(t < Pushes + 0.62f ? push + Vector3.up * 0.10f : edge + off * 0.9f + Vector3.down * 0.7f, t < Pushes ? 0.9f : 0.5f);
            if (hands != null)
            {
                hands.Shown = t > Reaches - 0.4f && t < Pushes + 0.95f;
                hands.AtWrist = true;
                hands.Lag = t > Pushes - 0.05f ? 0.03f : 0.09f;
                hands.Tremble = 1f - 0.7f * Smooth(Touches - 0.3f, Touches + 0.3f, t);
                hands.Lies = hands.LiesLeft = Presses_;
                float lays = Goes(Reaches, Touches, t), drops = Smooth(Pushes + 0.30f, Pushes + 0.85f, t);
                // With all their weight, as far as its back gives way to them; and then there is nothing there any more.
                float shove = Mathf.Clamp(Vector3.Dot(toes + tip * (push - toes) - push, off), 0f, 0.20f);
                (Vector3, Vector3, Vector3) Lays(float side)
                {
                    var ready = eye + off * 0.24f + acrossIt * (0.15f * side) + Vector3.down * 0.36f;
                    var wrist = push + acrossIt * (0.080f * side) + Vector3.down * 0.105f - off * 0.036f + off * shove;
                    // And they sink, and nobody looks at them any more.
                    wrist += (Vector3.down * 0.55f - off * 0.30f) * drops;
                    return (Vector3.Lerp(ready, wrist, lays), (Vector3.up * 0.96f + off * 0.12f - acrossIt * (0.10f * side)).normalized, (-off + Vector3.up * 0.12f).normalized);
                }
                (hands.Given, hands.GivenLeft) = (Lays(1f), Lays(-1f));
            }
            if (At(Touches)) Sound(push, EndingAudio.Wet(0), 0.12f, 0.8f, 6f);
            if (At(Pushes))
            {
                prints = Marks(Palms_, Left.Oil, push, off, Vector3.up, new Vector3(0.5f, 0.5f, 0.26f), new Color(1f, 0.98f, 0.86f), Color.black, statue.Bone("Spine2"));
                if (prints != null) prints.Strength = 0f;
                Sound(EndingAudio.Breath(false, 0), 0.6f, 1.2f);
                Sound(edge, OfficeAudio.Scrape(0), 0.55f, 0.8f, 12f);
            }
            // They are seen once the hands have come off it: a mark lies on whatever is in its place, the hands themselves too.
            if (prints != null) prints.Strength = Smooth(0.34f, 0.46f, toppled);
            // As a statue goes: over its toes, all of a piece. Then it isn't on anything.
            if (toppled > 0f && !fell)
            {
                float drop = toppled > 0.62f ? 4.9f * (toppled - 0.62f) * (toppled - 0.62f) : 0f;
                var at = toes + tip * (base_.at - toes) + Vector3.down * drop + off * (0.9f * Mathf.Max(0f, toppled - 0.62f));
                statue.Root.SetPositionAndRotation(at, tip * base_.turn);
                if (drop > deep - 0.4f) { fell = true; statue.Shown = false; }
            }
            if (At(Lands)) { Sound(down, AnomalyAudio.Bang(2), 1f, 0.62f, 30f); Sound(down, EndingAudio.Fall(), 0.9f, 0.7f, 30f); }
        });

        // ---- they have to see it.
        var lies = Quaternion.AngleAxis(88f, Vector3.Cross(Vector3.up, off));
        statue.Shown = true;
        statue.Hold("Pose13");
        statue.Root.SetPositionAndRotation(down - off * 0.7f + Vector3.up * 0.34f, lies * base_.turn);
        var onIt = Lamp("On it", down + Vector3.up * 1.5f - off * 0.4f + acrossIt * 1.1f, new Color(0.80f, 1f, 0.62f), 3.4f, 0f, OnlyThem);
        var leans = edge - off * 0.10f + Vector3.up * 1.42f;
        const float Shut = 3.2f, Gone = 5.6f;
        yield return Shot(Gone + 1.6f, (t, u) =>
        {
            if (hands != null) hands.Shown = false;
            Move(leans, 1.5f);
            pit.intensity = 8f * Smooth(0f, 1.6f, t);
            onIt.intensity = 9f * Smooth(0f, 1.6f, t);
            over.intensity = 3f;
            unsteady = 1.5f;
            // It closes over it, and opens.
            mist = Mathf.Max(0.13f, 0.98f * Smooth(Shut - 1.0f, Shut, t) * (1f - Smooth(Gone - 1.2f, Gone, t)));
            Look(down + Vector3.up * 0.1f, 1.1f);
            Zoom(BaseFov - 24f * Smooth(0.8f, 2.4f, t), 1.6f);
            breathRate = 20f;
            breathVolume = 0.2f;
            heartRate = Mathf.Lerp(130f, 96f, Smooth(0f, Shut, t)) + 34f * Smooth(Gone - 0.4f, Gone + 0.6f, t);
            heartVolume = 0.42f;
            if (At(Shut + 0.3f)) statue.Shown = false;
        });

        // ---- two arms, one on either side of their neck. They have no hands.
        statue.Stand(edge - off * 0.62f, off);
        statue.Hold("Pose14");
        statue.HeadOver(new Vector3(eye.x, floorY, eye.z) - off * 0.29f);
        foreach (bool r in new[] { true, false }) arms.Put(r, eye + off * 0.25f + acrossIt * (r ? 0.122f : -0.122f) + Vector3.down * 0.05f, acrossIt * (r ? 1f : -1f) + Vector3.down * 0.35f);
        statue.Shown = false;
        const float Falls = 3.3f;
        var stood_ = new Vector3(edge.x, floorY, edge.z) - off * 0.24f;
        // It is never seen to do it: they wince, and by then it has.
        void Pushed()
        {
            statue.Stand(stood_, off);
            statue.Hold("Pose14");
            // Both arms straight out, as theirs were.
            foreach (bool r in new[] { true, false }) arms.Put(r, stood_ + off * 0.60f + acrossIt * (r ? 0.13f : -0.13f) + Vector3.up * 1.30f, acrossIt * (r ? 1f : -1f) + Vector3.down);
            prints?.Box.gameObject.SetActive(false);
        }
        yield return Shot(Falls, (t, u) =>
        {
            pit.intensity = 8f;
            onIt.intensity = 0f;
            over.intensity = 4.5f;
            mist = 0.20f;
            Zoom(BaseFov, 0.8f);
            unsteady = t < 0.7f ? 1.5f : 0.4f;
            if (At(0.6f)) Blink(() => { statue.Shown = true; breathRate = 0f; }, 0.10f);
            if (At(0.95f)) { Under(null, 0f); World(0f, 8f); Sound(EndingAudio.Breath(true, 0), 0.42f, 1.2f); }
            heartRate = 132f;
            heartVolume = t < 0.9f ? 0.42f : 0.75f;
            if (At(Falls - 0.12f)) Blink(Pushed, 0.12f);
            // What comes into their sight comes into it on both sides.
            Look(t < 0.55f ? down + Vector3.up * 0.1f : eye + off + Vector3.down * 0.44f, t < 0.55f ? 0.8f : 0.32f);
        });

        // ---- it does it as it was done to it.
        var top = eye;
        const float Drops = 1.9f;
        yield return Shot(Drops, (t, u) =>
        {
            if (At(0f))
            {
                Sound(AnomalyAudio.Thud(0), 0.9f, 0.8f);
                Sound(EndingAudio.Breath(false, 0), 0.6f, 1.4f);
                Blow(-14f, 5f, 8f);
            }
            heartRate = 0f;
            pit.intensity = 9f;
            over.intensity = 7f;
            mist = 0.22f + 0.30f * u;
            unsteady = 2.5f;
            // A long way for four metres.
            eye = top + off * (0.75f * Smooth(0f, 0.6f, t) + 0.5f * u) + Vector3.down * ((deep + 0.9f) * u * u);
            // Round in the air, and up at it. It gets small.
            Look(t < 0.22f ? eye + off + Vector3.down * 0.6f : stood_ + Vector3.up * 1.2f, t < 0.22f ? 0.3f : 0.42f);
            Roll(-34f * Smooth(0.1f, 1.6f, t), 0.6f);
            Zoom(BaseFov + 10f, 0.6f);
            if (At(0.35f)) Sound(OfficeAudio.HallWind(), 0.7f, 1.5f);
        });
        yield return Black(3.2f, t =>
        {
            if (At(0f)) { Sound(EndingAudio.Fall(), 1f, 0.8f); Sound(EndingAudio.Crack(1), 0.8f, 0.8f); Muffle(0.7f); }
            if (At(0.12f)) Sound(EndingAudio.Crack(2), 0.6f, 0.7f);
            if (At(1.4f)) Sound(EndingAudio.Breath(false, 2), 0.3f, 0.5f);
            if (At(2.8f)) Muffle(0f);
        });

        // ---- the catwalk, with nobody on it. The fog clears. As it did in the chamber.
        Hands(false);
        pit.enabled = fill.enabled = false;
        World(0f, 5f);
        // Its face to the wall beside the door, and its back to the camera.
        var (wall, away) = Facade(way);
        arms.Let();
        statue.Stand(wall + away * 0.34f, -away);
        statue.Hold("Pose14");
        foreach (bool r in new[] { true, false }) arms.Put(r, wall + away * 0.31f + Vector3.Cross(Vector3.up, -away) * (r ? 0.215f : -0.215f) + Vector3.up * 0.75f, Vector3.Cross(Vector3.up, -away) * (r ? 1f : -1f));
        var spine = statue.Chest;
        prints = Marks(Palms_, Left.Oil, spine.at + Vector3.down * 0.03f + away * Behind_, -away, Vector3.up, new Vector3(0.5f, 0.5f, 0.26f), new Color(1f, 0.98f, 0.86f), Color.black, statue.Bone("Spine2"));
        // As far off as the catwalk is wide, and along it, high up.
        var beside = Vector3.ProjectOnPlane(way.hall - wall, away).normalized;
        if (beside.sqrMagnitude < 0.5f) beside = Vector3.Cross(Vector3.up, away);
        var hung = wall + away * 1.45f + beside * 0.75f + Vector3.up * 2.25f;
        var back_ = spine.at + Vector3.up * 0.02f;
        var night = Lamp("Camera", hung + Vector3.up * 0.1f + beside * 0.35f, new Color(0.95f, 1f, 0.90f), 6f, 3.2f, Everything, back_, 80f, true);
        // What makes oil shine is a lamp on the other side of it.
        var glint = Lamp("Glint", back_ + away * 0.75f - beside * 1.0f + Vector3.up * 0.55f, new Color(0.95f, 1f, 0.85f), 3f, 0.9f, OnlyThem);
        fogged = new Color(0.70f, 0.73f, 0.60f);
        const float Closer = 5.4f;
        Camera00(hung, back_, "CAM 04   CATWALK\n+00:09:00\nVISIBILITY:  1 METRE", 62f);
        yield return Shot(Closer + 4.4f, (t, u) =>
        {
            level = 1f;
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.10f);
            opens = 0f;
            mist = Mathf.Lerp(1f, 0.16f, Smooth(0.9f, 4.0f, t));
            if (At(3.4f)) Label("CAM 04   CATWALK\n+00:09:20\nVISIBILITY:  10 METRES");
            if (At(Closer))
            {
                tear = 0.9f;
                Sound(AnomalyAudio.Static(), 0.22f);
                Camera00(hung, back_, "CAM 04   CATWALK\n+00:09:40\nOBSERVERS PRESENT:  0", 30f);
            }
            if (t > Closer + 4.2f) level = 0f;
        });
        night.enabled = glint.enabled = over.enabled = fill.enabled = false;
    }

    /// <summary>From the middle of its chest to its back (metres).</summary>
    const float Behind_ = 0.10f;

    /// <summary>The middle of the boards before a door, on the floor.</summary>
    Vector3 Outside(Way way) { var at = way.In(-0.95f); at.y = floorY; return at; }

    /// <summary>
    /// A place outside a door where the boards end and there is no rail: the inner side of a catwalk, past the end of the cabin.
    /// edge: on the boards' very end; off: the way out over it. A rail has no collider, and stands on the other side.
    /// </summary>
    bool Brink(Way way, out Vector3 edge, out Vector3 off)
    {
        off = way.inward;
        edge = default;
        var along = Vector3.Cross(Vector3.up, way.inward);
        for (float s = 0.9f; s <= 4.4f; s += 0.15f)
            foreach (float side in new[] { 1f, -1f })
            {
                var on = Outside(way) + along * (s * side);
                if (!Carries(on, 0.18f) || !Bare(on, 0.28f)) continue;
                float e = 0f;
                while (e < 1.6f && Carries(on + off * e, 0.015f)) e += 0.02f;
                if (e >= 1.6f) continue;
                var at = on + off * e;
                // Air: out over it, on both sides, and a long way down.
                bool air_ = true;
                foreach (float a in new[] { -0.5f, 0f, 0.5f })
                {
                    var from = at + along * a;
                    foreach (float y in new[] { 0.3f, 1.0f, 1.6f }) air_ &= !Physics.Raycast(from + Vector3.up * y - off * 0.1f, off, 1.5f, ~0, QueryTriggerInteraction.Ignore);
                    foreach (float d in new[] { 0.3f, 0.8f, 1.35f }) air_ &= !Physics.Raycast(from + off * d + Vector3.up * 0.2f, Vector3.down, 2.6f, ~0, QueryTriggerInteraction.Ignore) && !Carries(from + off * d, 0.01f);
                }
                // And room for them to stand before it.
                if (!air_ || !Carries(at - off * 0.95f, 0.05f) || !Bare(at - off * 0.8f, 0.2f)) continue;
                edge = at;
                return true;
            }
        return false;
    }

    /// <summary>The cabin's own wall beside a door, seen from the catwalk: a place at the foot of it, and the way out of it.</summary>
    (Vector3 foot, Vector3 out_) Facade(Way way)
    {
        var out_ = -way.inward;
        var along = Vector3.Cross(Vector3.up, way.inward);
        foreach (float s in new[] { 1.0f, 1.15f, 1.3f, 0.9f, 1.5f })
            foreach (float side in new[] { 1f, -1f })
            {
                var on = Outside(way) + along * (s * side);
                if (!Carries(on, 0.1f)) continue;
                float near = 9f, far = 0f;
                foreach (float a in new[] { -0.22f, 0f, 0.22f })
                    foreach (float y in new[] { 0.6f, 1.1f, 1.6f })
                    {
                        float d = Cast(on + along * a + Vector3.up * y, way.inward, 1.6f, out var hit) ? hit.distance : 9f;
                        near = Mathf.Min(near, d);
                        far = Mathf.Max(far, d);
                    }
                if (far > 1.5f || far - near > 0.12f) continue;
                var foot = on + way.inward * near;
                if (Carries(foot + out_ * 0.32f, 0.1f)) return (foot, out_);
            }
        // With no wall there: the doorway itself, and the room behind it.
        return (way.hall + way.inward * 0.5f, out_);
    }
}
