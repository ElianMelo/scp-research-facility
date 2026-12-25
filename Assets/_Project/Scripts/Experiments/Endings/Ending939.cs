using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-939, "With Many Voices". It has no eyes, it hunts in a pack, and it calls people to it in the voices of those it
/// has already taken. So: the power goes, and somebody at the dark door asks to be let in. Something walks up the hall,
/// on more than two feet, and claws close round the jamb as it comes by. It is not a person that comes in with the words.
/// It comes low, its spines flat to go through the door, then raised to feel the air; it stops, listens, and goes round behind the chair, where nobody can turn to look. It is blind; the
/// operator holds their breath and it goes by. It was never alone. The other one takes one bite, from the side nobody was
/// watching. Afterwards it hangs over the door on the limbs that its file says it climbs with, and calls down the hall in
/// the operator's own voice.
/// (Game additions: the red emergency lamp, that a held breath is enough to be passed over, how it walks, of which its file
/// says nothing, that it waits on the ceiling, and the door's voice lock.)
/// </summary>
public sealed class Ending939 : Ending
{
    const string Hello = "HH AH L OW1 ? HH UW1 IH Z DH EH1 R ?";
    const string Anybody = "HH AH L OW1 ? IH Z DH EH1 R EH1 N IY B AA D IY DH EH1 R ?";
    const string Please = "P L IY1 Z . DH EY T UH K DH AX AH1 DH ER Z . L EH1 T M IY IH1 N .";
    const string There = "DH EH1 R Y UW AA1 R .";

    protected override (string, string, string[]) File => ("939-41", "DECEASED", new[]
    {
        "One bite, to the back of the skull.",
        "",
        "Forty minutes later the voice lock at the end of the hall was opened from outside. The log has the operator asking, twice, whether somebody was in there. It is their voice. Two of the response team answered it.",
        "",
        "Voice locks have been taken off every door in this wing.",
    });

    protected override IEnumerator Story()
    {
        var hello = EndingVoice.Say(EndingVoice.Who.Stolen, "LineHello", Hello, 0.4f);
        var please = EndingVoice.Say(EndingVoice.Who.Stolen, "LinePlease", Please, 0.35f);
        var there = EndingVoice.Say(EndingVoice.Who.Stolen, "LineThere", There, 0.05f);
        var way = AnyWay();
        var door = way.frame + Vector3.up * 1.05f;
        var toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        var one = EndingBeast.Make(stage, Everything);
        var other = EndingBeast.Make(stage, Everything);
        if (one == null || other == null) yield break;
        one.Stepped += (at, hand) => Step(at, hand ? 0.5f : 0.36f);
        other.Stepped += (at, hand) => Step(at, hand ? 0.20f : 0.14f);
        // Their ways are looked for while there is nothing to be seen: that takes some tenths of a second.
        yield return Black(0.1f);
        // Neither goes round a chair that only happens to stand there: that is out of their way before there is light.
        Loose(false);
        var route = Route(way, out float side);
        var over = Vector3.Cross(Vector3.up, ahead) * side;
        var second = Beside(way, over, other.Rump, out var haunches, out var turnedIn);
        Loose(true);
        MakeWay(route, second, way.frame);
        // It puts a hand to the door frame as it comes by, in the middle of a step, and swings itself in by it.
        BeastLimb.Grasp hold = null;
        yield return Black(1.2f, t =>
        {
            if (!At(0.3f)) return;
            var across = Vector3.Cross(Vector3.up, way.inward);
            hold = one.Seize(route, Edge(way, across), Edge(way, -across), seat);
        });

        // ---- it is over. Then the power goes.
        Sit();
        Lamps(way);
        yield return Shot(3.4f, (t, u) =>
        {
            level = Smooth(0f, 0.5f, t);
            Look(Monitor + Vector3.up * 0.05f * Mathf.Sin(t), 0.8f);
            if (At(0f)) { World(0.55f, 1f); breathRate = 17f; breathVolume = 0.14f; }
            RoomLight = t < 1.5f ? 0.9f : t < 1.58f ? 0.15f : t < 1.72f ? 0.7f : t < 1.84f ? 0.05f : t < 1.98f ? 0.4f : 0f;
            ScreenLight = t < 1.98f ? 1f : 0.05f;
            if (At(1.5f)) Sound(seat + Vector3.up, OfficeAudio.LampPop(), 0.5f);
            if (At(1.98f)) { PowerCut(); Sound(EndingAudio.PowerDown(), 0.55f); World(0.12f, 4f); office.TripHalls(); breathRate = 24f; breathVolume = 0.22f; unsteady = 1.3f; }
            emergency.intensity = t > 2.7f ? Glow * Smooth(2.7f, 3.3f, t) : 0f;
        });

        // ---- somebody at the door, and steps in the hall that aren't a person's.
        float wall = route.Nearest(way.frame);
        bool rightHand = hold != null && hold.right;
        float takes = hold?.lands ?? wall - 0.75f, starts = Unseen(route, wall, out bool dark);
        const float Comes = 0.52f, Reaches = 0.27f;
        float swing = 0.30f * one.Stride, walk = (takes - swing - starts) / Comes + swing / Reaches + 0.6f;
        // It has hold of the frame that long after the words.
        const float Taken = 3.4f, Asks = 5.2f;
        float sets = Mathf.Max(0.2f, Asks + Taken - walk), clock = 0f;
        one.Follow(route, starts, Mathf.Repeat(EndingBeast.Beat(rightHand) - (takes - starts) / one.Stride, 1f));
        one.Bristle = 0f;
        one.Haste = 1.4f;
        // Where all of it is in sight from the first, it has to come out of the dark.
        if (dark) emergency.range = Mathf.Clamp(Vector3.Distance(emergency.transform.position, route.At(starts + one.Nose)) - 0.2f, 2.2f, 6.5f);
        float took = -1f;
        one.Took += at =>
        {
            took = clock;
            Sound(at, OfficeAudio.Step(1, 2), 0.42f, 1.5f, 8f);
        };
        // Its shoulders are in the room: there it stops, one hand off the floor, and its spines come up.
        float stop = wall + 0.62f;
        float first = Mathf.Repeat(EndingBeast.Beat(rightHand) - (takes - starts) / one.Stride, 1f);
        float Next(float phase) { float m = starts + Mathf.Repeat(phase - first, 1f) * one.Stride; return m + Mathf.Ceil((stop - m) / one.Stride) * one.Stride; }
        stop = Mathf.Min(Next(0.10f), Next(0.60f));
        void Approach()
        {
            clock += Time.deltaTime;
            // The lamps in the hall take a moment to die, and some windows look out on it: it is there once they have.
            one.Shown = clock > 0.7f;
            if (clock < sets) { one.Pace = 0f; return; }
            // Up the hall, slower as the hand goes out, and still while its claws close, one after the other.
            if (one.Along < takes) one.Pace = one.Along < takes - swing - 0.05f ? Comes : Reaches;
            else if (hold != null && (took < 0f || clock - took < 1.15f)) one.Pace = 0f;
            else one.Pace = Slowing(one, stop, 0.50f);
            one.Haste = hold != null && one.Along >= takes && one.Pace == 0f ? 5f : 1.1f;
        }
        yield return Shot(Asks, (t, u) =>
        {
            Approach();
            if (At(0.25f)) Say(hello, "Hello?   Who is there?", 0.62f, way.hall + Vector3.up);
            if (t > 0.7f) Look(door, 1.1f);
            Zoom(BaseFov - 9f * Smooth(1.5f, 5f, t), 1f);
        });
        var edge = hold?.knuckles ?? door;
        float arrived = -1f;

        // It didn't come alone. The other one walks up the hall behind it, in by the same door, and stops beside the chair.
        float doorway = second.Nearest(way.frame), waits = second.Nearest(haunches) + other.Rump, enters = Unseen(second, doorway, out bool open);
        // A hall that lies open to its end can't hide it. There it waits beside the door until they have turned away from it.
        if (open) enters = doorway - 1.0f;
        // Where the first one goes by behind the chair, and where it stops.
        float behind = route.Nearest(Lane), end = route.Length - 1.25f;
        float hurried = 0.84f, quietly = open ? 0.92f : 0.80f;
        bool walking = false;
        // How long it still has to go, in seconds.
        float Left() { float at = walking ? other.Along : enters, slow = Mathf.Max(at, doorway - 1f); return (slow - at) / hurried + (waits - slow) / quietly + 0.8f; }
        void Second()
        {
            if (!walking) return;
            // Never closer than that to the first, for as long as they go the same way.
            float behindIt = one.Along - route.Nearest(way.frame) - 0.75f - (other.Along - doorway + other.Nose);
            bool shut = one.Along < end - 0.1f && other.Along < doorway + 0.6f && behindIt < 0.1f;
            other.Pace = shut || other.Along > waits - 0.01f ? 0f : other.Along < doorway - 1f ? hurried : Slowing(other, waits, quietly);
            Brush(other);
        }
        void SetOff()
        {
            if (walking) return;
            other.Follow(second, enters, 0.35f);
            other.Faces = turnedIn;
            other.Bristle = 0f;
            walking = true;
        }
        // The first needs about this long from where it stands in the door to the far side of the chair.
        float passes = (route.Length - 1.25f - stop) / 0.61f + 2.1f;
        yield return Shot(26f, (t, u) =>
        {
            Approach();
            Second();
            if (!open && arrived >= 0f && t - arrived >= 2.2f + passes - Left()) SetOff();
            bool near = one.Along > takes - 0.5f;
            Look(took < 0f ? (near ? Vector3.Lerp(door, edge, 0.5f) : door) : clock - took < 1.0f ? Vector3.Lerp(door, edge, 0.7f) : one.Head, took < 0f ? 0.9f : 0.75f);
            if (At(0.5f)) Say(please, "Please.   They took the others.   Let me in.", 0.66f, way.hall + Vector3.up * 0.9f);
            // Its claws, on the metal.
            for (int i = 1; i < 4; i++) if (took >= 0f && clock - took >= i * 0.15f && clock - took - Time.deltaTime < i * 0.15f) Sound(edge, OfficeAudio.Step(1, i), 0.34f, 1.6f + i * 0.08f, 8f);
            rim.intensity = 3.4f * Smooth(wall - 1.6f, wall - 0.7f, one.Along);
            float inside = Smooth(wall - 0.5f, stop, one.Along);
            Shine(one.Head, 0.95f * Smooth(wall - 1.0f, wall + 0.1f, one.Along));
            Brush(one);
            if (arrived < 0f && one.Along >= stop - 0.02f) arrived = t;
            float since = arrived < 0f ? -1f : t - arrived;
            one.Bristle = since > -0.5f && inside > 0.9f ? 1f : 0f;
            one.Rear = 34f * Smooth(0.75f, 1f, inside);
            one.Jaw = 6f + 4f * Smooth(0f, 0.6f, since);
            // The pits round its jaws, from one side to the other.
            one.Heed = Before(one, way.inward, Mathf.Sin(Mathf.Max(0f, since) * 2.1f) * 1.1f, 0.75f);
            one.Heeding = 0.75f * Smooth(0.7f, 1f, inside);
            if (since >= 0f && since - Time.deltaTime < 0f) { breathRate = 0f; Sound(EndingAudio.Breath(true, 1), 0.4f, 1.15f); heartRate = 92f; heartVolume = 0.4f; }
            if (since >= 0.6f && since - Time.deltaTime < 0.6f) Sound(one.Head, OfficeAudio.Breathing(), 0.5f, 0.85f, 6f);
            if (since > 2.2f) Cut();
        });

        // ---- it goes round behind them, close, saying the same thing again.
        // Its head at the operator's shoulder: there it stops again, for as long as a breath can be held.
        float feels = behind - 1.15f;
        feels = one.Along + one.Until(0.60f) + Mathf.Max(0f, Mathf.Round((feels - one.Along - one.Until(0.60f)) / one.Stride)) * one.Stride;
        float reaches = (feels - one.Along) / 0.60f + 0.6f;
        // A breath is held for a little longer where the other one has further to come.
        float late = Left() + (open ? 1.5f : 0f) - (reaches + 1.5f + (end - feels) / 0.62f) - 0.3f;
        bool bars = feels < route.Nearest(way.frame) + 1.9f;
        float leaves = reaches + 1.5f + (bars ? 0f : Mathf.Clamp(late, 0f, 1.4f)), goes = leaves + (end - feels) / 0.62f;

        yield return Shot(goes, (t, u) =>
        {
            if (open ? Vector3.Angle(Gaze * Vector3.forward, door - eye) > 80f : goes - t + 0.3f <= Left()) SetOff();
            Second();
            Follow(one.Head, t < reaches ? 0.6f : 0.75f);
            Shine(one.Head, Mathf.Lerp(0.95f, 0.34f, Smooth(0.5f, 2.5f, t)));
            Zoom(BaseFov + 2f, 1.2f);
            one.Haste = 0.9f;
            one.Pace = t < leaves ? Slowing(one, feels, 0.62f) : 0.64f;
            if (At(0.45f)) Say(please, "Please.   They took the others.   Let me in.", 0.85f, one.Head, 0.80f);
            one.Jaw = 7f + 3f * Mathf.Sin(t * 1.7f);
            float held = Smooth(reaches - 0.5f, reaches, t) * (1f - Smooth(leaves - 0.1f, leaves + 0.6f, t));
            one.Heed = Vector3.Lerp(Before(one, one.Forward, Mathf.Sin(t * 1.6f) * 0.9f, 0.7f), eye - Vector3.up * 0.1f, held);
            one.Heeding = 0.5f + 0.4f * held;
            one.Bristle = 1f;
            Brush(one);
            one.Rear = 34f * (1f - Smooth(0.2f, 1.4f, t)) + 26f * held;
            one.Breath = Mathf.Lerp(1.6f, 3f, held);
            if (At(reaches - 0.1f)) Sound(one.Head, OfficeAudio.Breathing(), 0.62f, 0.8f, 5f);
            float fear = Smooth(1f, reaches, t);
            heartRate = 92f + 46f * fear;
            heartVolume = 0.4f + 0.35f * fear;
            tunnel = 0.22f * fear;
            unsteady = 1.3f + 0.6f * fear;
        });

        // ---- the chair creaks. Its steps stop.
        // What little light there is on its teeth.
        var breathed = Lamp("Teeth", seat + Vector3.up * 0.28f + ahead * 0.18f + over * 0.12f, new Color(1f, 0.62f, 0.5f), 1.7f, 0f, OnlyThem);
        float rises = -1f;
        yield return Shot(14f, (t, u) =>
        {
            SetOff();
            Second();
            if (At(0.75f)) Sound(OfficeAudio.Scrape(0), 0.16f, 1.7f);
            // It doesn't turn round. It has no need to.
            one.Haste = 1.6f;
            Brush(one);
            one.Pace = t < 0.8f ? 0.55f : 0f;
            one.Heeding = Mathf.MoveTowards(one.Heeding, 0.15f, Time.deltaTime);
            one.Jaw = 4f;
            // It gets up beside the chair, off its hands, once it is there.
            if (rises < 0f && t > 0.4f && other.Along > waits - 0.03f) { rises = t; other.Act("Loom", 0.7f); }
            float r = rises < 0f ? -1f : t - rises;
            Shine(one.Head, 0.34f * (1f - Smooth(1.8f, 2.4f, r)));
            if (r < 2.1f) Follow(one.Head, 0.6f);
            heartRate = r < 0.9f ? 138f : 0f;
            if (r >= 1.9f && r - Time.deltaTime < 1.9f) Say(there, "There you are.", 0.75f, seat + over * 0.3f, 0.94f, 0.05f);
            other.Jaw = 6f;
            other.Bristle = 1f;
            other.Rear = 16f * Smooth(0f, 0.6f, r);
            other.Heed = eye + over * 0.04f;
            other.Heeding = 0.85f * Smooth(1.1f, 2.1f, r);
            breathed.intensity = 0.6f * Smooth(2.1f, 2.8f, r);
            // Round to it: there is only a mouth.
            if (r > 2.1f) Look(other.Head, 0.55f);
            tunnel = 0.22f;
            if (r > 3.5f) Cut();
        });
        Sound(EndingAudio.Breath(true, 2), 0.5f, 1.6f);
        yield return Shot(0.40f, (t, u) =>
        {
            if (At(0f)) { other.Act("Strike", 0.05f); Write("", 0.01f); }
            other.Jaw = 12f + 10f * Smooth(0f, 0.2f, t);
            other.Heed = eye;
            other.Heeding = 1f;
            Look(other.Head, 0.12f);
            level = 1f - Smooth(0.26f, 0.34f, t);
            if (At(0.27f)) Sound(EndingAudio.Bite(), 1f);
        });

        // ---- what can still be heard.
        heartRate = breathRate = 0f;
        emergency.intensity = breathed.intensity = rim.intensity = sheen.intensity = 0f;
        yield return Black(3.6f, t =>
        {
            if (At(0f)) { World(0f, 20f); Muffle(0.75f); }
            if (At(0.9f)) Sound(OfficeAudio.Scrape(1), 0.55f, 0.6f, -0.2f);
            if (At(1.7f)) Sound(OfficeAudio.Scrape(2), 0.42f, 0.55f, -0.5f);
            if (At(2.5f)) Sound(OfficeAudio.Scrape(0), 0.28f, 0.5f, -0.8f);
            foreach (float at in new[] { 1.1f, 1.5f, 2.1f, 2.4f, 3.0f }) if (At(at)) Sound(OfficeAudio.Step(1, Mathf.RoundToInt(at * 10f)), 0.4f * (1f - t / 4.5f), 0.8f, -0.2f - t * 0.2f);
        });

        // ---- forty minutes on, as the infrared camera has it.
        other.Shown = false;
        Muffle(0f);
        RoomLight = 0f;
        ScreenLight = 0.05f;
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat - ahead * 0.55f - toDoor * 0.35f, Vector3.up), 128f);
        var chair = new Vector3(seat.x, floorY + 0.7f, seat.z) - ahead * 0.4f;
        // Hung a little lower than the others are: what there is to see is up under the ceiling, and so are the lamps.
        var nest = way.In(0.62f) + Vector3.up * 2.05f;
        var lens = Corner(nest, chair) - Vector3.up * 0.38f;
        var infrared = Lamp("Infrared", lens, Color.white, 9f, 5.5f, Everything, Vector3.Lerp(way.In(0.4f) + Vector3.up * 0.5f, chair, 0.4f), 100f, true);
        // Over the door, by its hands and feet, its head down in the opening. Whoever comes looks straight ahead.
        one.Stand(way.In(1.02f) + Vector3.up * (ceilingY - 2.6f), -way.inward);
        one.Act("Ambush", 0f);
        one.Heeding = 0f;
        one.Bristle = 1f;
        one.Breath = 1.2f;
        var own = EndingVoice.Say(EndingVoice.Who.Operator, "LineOperator", Anybody, 0.35f, true);
        // It gives off heat: in infrared it is the brightest thing in the room.
        var warmth = Lamp("Warmth", Vector3.Lerp(nest, lens, 0.4f) - Vector3.up * 0.5f, Color.white, 5f, 5f, OnlyThem);
        Camera00(lens, nest + Vector3.up * 0.2f, chair + Vector3.up * 0.2f, "CAM 00   CONTROL ROOM\nINFRARED   +00:40:12");
        yield return Shot(9.2f, (t, u) =>
        {
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.12f);
            one.Jaw = 3f + 3f * Mathf.Sin(t * 1.3f);
            if (At(1.7f)) Say(own, "Hello?   Is there anybody there?", 0.7f, null, 1f, 1.2f);
            if (At(4.1f)) Label("CAM 00   CONTROL ROOM\nINFRARED   +00:40:12\nVOICE MATCH:  OPERATOR ON DUTY");
            if (At(4.1f)) Sound(AnomalyAudio.Click(), 0.3f);
            // Somebody is coming to see. It moves a hand nearer to the door, and lets itself down.
            foreach (float at in new[] { 6.0f, 6.55f, 7.1f, 7.62f, 8.1f, 8.6f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 9f)), 0.1f + (at - 6f) * 0.12f, 0.95f);
            if (t > 8.95f) level = 0f;
        });
        infrared.enabled = warmth.enabled = false;
        Under(null, 0f);
    }

    Light emergency, rim, sheen;
    const float Glow = 6.2f;

    /// <summary>The middle of the floor behind the chair, as wide as it is between its elbows.</summary>
    Vector3 Lane => new Vector3(seat.x, floorY, seat.z) - ahead * 0.80f;

    /// <summary>
    /// The way in, up to a step inside the room: along the hall to the door, round the jamb and straight through the
    /// middle of the doorway.
    /// </summary>
    System.Collections.Generic.List<Vector3> WayIn(Way way)
    {
        var across = Vector3.Cross(Vector3.up, way.inward);
        // Out in the hall: the way that is open for long enough, and the least to be seen from the chair.
        // Its elbows need 0.4 m to either side: this far out it turns, and this wide, and it clears the jamb by that.
        const float Out = 0.96f, Wide = 0.64f;
        var turning = way.In(-Out);
        var from = -way.inward;
        float best = float.MinValue, turned = 0f;
        for (int i = -9; i <= 9; i++)
        {
            var d = Quaternion.AngleAxis(i * 10f, Vector3.up) * -way.inward;
            float open = 4f;
            foreach (float h in new[] { 0.35f, 1.0f }) foreach (float o in new[] { -0.38f, 0f, 0.38f })
                if (Cast(turning + Vector3.up * h + Vector3.Cross(Vector3.up, d) * o, d, open, out var hit)) open = hit.distance;
            float score = Mathf.Min(open, 2.6f) + Mathf.Abs(i) * 0.07f;
            if (score > best) { best = score; from = d; turned = Mathf.Abs(i) * 10f; }
        }
        // The turn is an arc from the one line to the other.
        float arc = Wide * Mathf.Tan(turned * 0.5f * Mathf.Deg2Rad);
        Vector3 enters = turning + from * arc, leaves = turning + way.inward * arc;
        var bend = turning + (from + way.inward).normalized * (Wide / Mathf.Max(0.2f, Mathf.Cos(turned * 0.5f * Mathf.Deg2Rad)) - Wide);
        // Past what stands beside the door, on the side where there is less room for an elbow.
        float shift = 0f;
        for (float m = 0.15f; m < 1.0f; m += 0.12f) foreach (float h in new[] { 0.15f, 0.3f, 0.45f, 0.6f, 0.75f, 0.9f }) foreach (float s in new[] { -1f, 1f })
            if (Cast(way.In(m) + Vector3.up * h, across * s, 0.62f, out var beside) && 0.62f - beside.distance > Mathf.Abs(shift)) shift = -s * Mathf.Min(0.20f, 0.62f - beside.distance);
        var knots = new System.Collections.Generic.List<Vector3>
        {
            turning + from * 3.6f, turning + from * 2.1f, enters, bend, leaves, way.frame + across * Mathf.Clamp(shift, -0.06f, 0.06f), way.In(0.42f) + across * shift,
            way.In(0.85f) + across * shift,
        };
        return knots;
    }

    /// <summary>
    /// The way it goes: in, and round behind the chair to the other side of the room. side: on which side of the operator
    /// the other one comes up (1 right, -1 left).
    /// </summary>
    Rail Route(Way way, out float side)
    {
        var knots = WayIn(way);
        var right = Vector3.Cross(Vector3.up, ahead);
        float where = Vector3.Dot(Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized, right);
        var home = new Vector3(seat.x, floorY, seat.z);
        if (Mathf.Abs(where) > 0.5f)
        {
            side = Mathf.Sign(where);
            knots.Add(Lane + right * (side * 0.95f) + ahead * 0.10f);
            knots.Add(Lane + right * (side * 0.05f));
            knots.Add(Lane - right * (side * 0.95f) + ahead * 0.05f);
            knots.Add(home - right * (side * 1.75f) - ahead * 0.35f);
        }
        else
        {
            // The door is right behind the chair: round one side of it, and the other one comes up on the other.
            side = -1f;
            knots.Add(home + right * 0.80f - ahead * 0.95f);
            knots.Add(home + right * 1.12f - ahead * 0.35f);
            knots.Add(home + right * 1.15f + ahead * 0.35f);
        }
        return Ease(knots, 0f, 7);
    }

    /// <summary>
    /// The way of the one that comes after it: in by the same door, up to where its hips are to be beside the chair, and
    /// from there on the way that the rest of it lies while it stands there. facing: which way that is.
    /// </summary>
    Rail Follower(Way way, Vector3 hips, Vector3 facing)
    {
        const float Lies = 1.0f;
        var knots = WayIn(way);
        // Where it stops close to the door, it turns off as soon as its shoulders are through.
        if (Vector3.Dot(hips - way.frame, way.inward) < 1.0f) knots.RemoveAt(knots.Count - 1);
        int from = knots.Count - 1;
        knots.Add(hips);
        knots.Add(hips + facing * Lies * 0.5f);
        knots.Add(hips + facing * Lies);
        return Ease(knots, Lies * 0.7f, from);
    }

    /// <summary>
    /// Where the other one is to stand, and its way there. Its head comes up beside the operator's shoulder, half an arm
    /// away, to be turned to; its body may be anywhere round that, so it is where its back has to bend least to get there.
    /// </summary>
    Rail Beside(Way way, Vector3 over, float rump, out Vector3 hips, out Vector3 facing)
    {
        Rail best = null;
        float worst = float.MaxValue;
        hips = facing = Vector3.zero;
        var floor = new Vector3(seat.x, floorY, seat.z);
        // From behind it comes past them, neck and all, so there it keeps further out.
        bool atBack = Mathf.Abs(Vector3.Dot(Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized, over)) <= 0.5f;
        var head = floor + (atBack ? over * 0.80f - ahead * 0.10f : over * 0.42f + ahead * 0.12f);
        for (float a = 0.28f; a < 1.35f; a += 0.16f) for (float b = 0.04f; b < 1.15f; b += 0.13f)
        {
            var at = floor + over * a - ahead * b;
            float off = Vector3.Distance(at, head);
            if (off < 0.72f || off > 1.16f || !office.Inside(new Vector2(at.x, at.z), 0.3f)) continue;
            // It turns over its hips, so those are to come to where they will be when it has got up.
            var faces = (head - at) / off;
            var back = at - faces * rump;
            if (!office.Inside(new Vector2(back.x, back.z), 0.25f)) continue;
            var line = Follower(way, back, faces);
            float from = line.Nearest(way.frame) + 0.9f, free = Beside(line, from), sharp = 0f, near = 1f;
            // Its back bends no further than this in half its length: where the line does, it would swing out of it.
            for (float m = from; m < line.Length; m += 0.05f)
            {
                sharp = Mathf.Max(sharp, Vector3.Angle(line.Way(m - 0.3f, m), line.Way(m, m + 0.3f)));
                if (m < line.Length - 0.3f) near = Mathf.Min(near, Vector3.Distance(line.At(m), floor));
            }
            float bad = Mathf.Max(0f, sharp - 40f) / 45f + Mathf.Max(0f, 0.42f - free) * 4f + Mathf.Max(0f, 0.72f - near) * 3f + Mathf.Abs(off - 0.95f) * 0.8f;
            if (bad >= worst) continue;
            (best, worst, hips, facing) = (line, bad, back, faces);
        }
        if (best != null) return best;
        facing = ahead;
        hips = floor + over * 0.9f - ahead * (0.6f + rump);
        return Follower(way, hips, facing);
    }

    /// <summary>How much room there is beside a line where it is narrowest, from there to its end.</summary>
    static float Beside(Rail line, float from)
    {
        float least = 1f;
        for (float m = from; m < line.Length + 0.3f; m += 0.08f)
        {
            var across = Vector3.Cross(Vector3.up, line.Way(m - 0.05f, m + 0.05f));
            foreach (float h in new[] { 0.35f, 0.6f, 0.9f }) foreach (float s in new[] { -1f, 1f })
                if (Physics.Raycast(line.At(m) + Vector3.up * h, across * s, out var hit, least, ~0, QueryTriggerInteraction.Ignore)) least = hit.distance;
        }
        return least;
    }

    /// <summary>Whether what can be pushed about the room is there for a ray to find.</summary>
    void Loose(bool there)
    {
        foreach (var l in office.LooseThings) if (l.thing != null) foreach (var c in l.thing.GetComponentsInChildren<Collider>()) c.enabled = there;
        Physics.SyncTransforms();
    }

    /// <summary>What stands in their way is rolled to the nearest place on the floor where it doesn't.</summary>
    void MakeWay(Rail one, Rail two, Vector3 door)
    {
        // From the middle of a thing to what will be on its way through there.
        float Clear(Vector3 at)
        {
            float least = Vector3.ProjectOnPlane(at - seat, Vector3.up).magnitude - 0.35f;
            foreach (var line in new[] { one, two })
                for (float m = Mathf.Max(0f, line.Nearest(door) - 0.8f); m < line.Length + 0.2f; m += 0.06f)
                    least = Mathf.Min(least, Vector3.ProjectOnPlane(at - line.At(m), Vector3.up).magnitude);
            return least;
        }
        foreach (var l in office.LooseThings)
        {
            if (l.thing == null || !l.thing.gameObject.activeInHierarchy) continue;
            var parts = l.thing.GetComponentsInChildren<Collider>();
            if (parts.Length == 0) continue;
            var all = parts[0].bounds;
            foreach (var c in parts) all.Encapsulate(c.bounds);
            var from = new Vector3(all.center.x, floorY, all.center.z);
            float size = Mathf.Max(all.extents.x, all.extents.z), room = size + 0.44f;
            if (all.min.y > floorY + 0.3f || !office.Inside(new Vector2(from.x, from.z)) || Clear(from) >= room) continue;
            foreach (var c in parts) c.enabled = false;
            Physics.SyncTransforms();
            // The nearest with room enough, or else the one with the most of it.
            var to = from;
            float most = Clear(from) + 0.05f;
            for (float r = 0.1f; r < 3f && most < room; r += 0.1f)
                for (int i = 0; i < 24 && most < room; i++)
                {
                    var at = from + Quaternion.AngleAxis(i * 15f, Vector3.up) * Vector3.forward * r;
                    if (!office.Inside(new Vector2(at.x, at.z), size * 0.8f)) continue;
                    float clear = Clear(at), round = size * 0.85f;
                    if (clear <= most || Physics.CheckCapsule(at + Vector3.up * (round + 0.05f), at + Vector3.up * Mathf.Max(round + 0.06f, all.size.y - round), round, ~0, QueryTriggerInteraction.Ignore)) continue;
                    most = clear;
                    to = at;
                }
            l.thing.position += to - from;
            if (to != from) l.thing.RotateAround(to, Vector3.up, 50f);
            foreach (var c in parts) c.enabled = true;
            Physics.SyncTransforms();
        }
    }

    /// <summary>From the door on it finds its own way between what stands there and the operator. first: which of its places it starts from. straight: so much of its end, on which it is to stand, stays as it is.</summary>
    Rail Ease(System.Collections.Generic.List<Vector3> knots, float straight, int first)
    {
        var rough = new Rail(knots.ToArray());
        float begins = rough.Nearest(knots[first]), stops = rough.Length;
        int pieces = Mathf.Max(4, Mathf.RoundToInt((stops - begins) / 0.24f)), kept = straight > 0f ? pieces - Mathf.RoundToInt(straight / 0.26f) : pieces + 1;
        var band = new Vector3[pieces + 1];
        for (int i = 0; i <= pieces; i++) band[i] = rough.At(Mathf.Lerp(begins, stops, i / (float)pieces));
        for (int round = 0; round < 26; round++)
            for (int i = 1; i <= pieces && i < kept; i++)
            {
                var push = Shove(band[i], 0.50f);
                var off = Vector3.ProjectOnPlane(band[i] - seat, Vector3.up);
                if (off.magnitude < 0.60f) push += off.normalized * (0.60f - off.magnitude);
                if (i < pieces) push += ((band[i - 1] + band[i + 1]) * 0.5f - band[i]) * 0.5f;
                band[i] += Vector3.ClampMagnitude(push * 0.6f, 0.08f);
            }
        knots.RemoveRange(first, knots.Count - first);
        knots.AddRange(band);
        return new Rail(knots.ToArray());
    }

    /// <summary>One side of the door frame: the front edge of its inner face, on the floor, as far in as that face goes.</summary>
    BeastLimb.Side Edge(Way way, Vector3 into)
    {
        float deep = 0.05f, wide = 0.47f;
        for (float m = -0.1f; m < 0.2f; m += 0.005f)
            if (Cast(way.In(m) + Vector3.up * 0.7f, into, 0.7f, out var hit) && hit.distance < 0.49f) { deep = m; wide = hit.distance; }
        return new BeastLimb.Side { edge = way.In(deep) + into * wide, inward = way.inward, into = into };
    }

    /// <summary>
    /// Where on a line it can be put without being seen to appear: the nearest place before the door at which no part of
    /// it is in sight. dark: there is no such place, and it is as far off as the hall is long.
    /// </summary>
    float Unseen(Rail line, float wall, out bool dark)
    {
        dark = false;
        float least = float.MaxValue, best = wall - 2.6f;
        for (float m = wall - 1.6f; m > wall - 6f; m -= 0.1f)
        {
            int seen = 0;
            for (float s = -0.85f; s <= 1.3f; s += 0.14f)
            {
                var at = line.At(m + s);
                var beside = Vector3.Cross(Vector3.up, line.Way(m + s - 0.05f, m + s + 0.05f)) * 0.32f;
                foreach (float h in new[] { 0.08f, 0.45f, 0.8f, 1.15f }) for (int i = -1; i <= 1; i++)
                {
                    var p = at + beside * i + Vector3.up * h;
                    if (!Physics.Linecast(eye, p, ~0, QueryTriggerInteraction.Ignore)) seen++;
                }
            }
            if (seen == 0) return m - 0.1f;
            if (seen < least) { least = seen; best = m; }
        }
        if (least < 8) return best;
        // A hall that lies open to its end.
        dark = true;
        var back = -line.Way(0f, 0.4f);
        float free = Cast(line.At(0.6f) + Vector3.up * 0.5f, back, 6f, out var hit) ? hit.distance : 6f;
        return Mathf.Max(0.6f - free + 0.9f, wall - 5f);
    }

    /// <summary>Which way, and how far, to get that much room to every side from what stands round a place on the floor.</summary>
    static Vector3 Shove(Vector3 at, float room)
    {
        var push = Vector3.zero;
        for (int i = 0; i < 16; i++)
        {
            var d = Quaternion.AngleAxis(i * 22.5f, Vector3.up) * Vector3.forward;
            float free = room;
            foreach (float h in new[] { 0.22f, 0.5f, 0.85f })
                if (Physics.Raycast(at + Vector3.up * h, d, out var hit, free, ~0, QueryTriggerInteraction.Ignore)) free = hit.distance;
            push -= d * (room - free);
        }
        return push * 0.35f;
    }

    readonly System.Collections.Generic.Dictionary<Transform, float> brushed = new System.Collections.Generic.Dictionary<Transform, float>();

    /// <summary>A chair or a bin that is in its way is pushed aside by whatever part of it gets there, and heard.</summary>
    void Brush(EndingBeast who)
    {
        foreach (var l in office.LooseThings)
        {
            if (l.thing == null || !l.thing.gameObject.activeInHierarchy) continue;
            var body = l.thing.GetComponentInChildren<Collider>();
            if (body == null || body.bounds.min.y > 0.3f) continue;
            float size = Mathf.Max(body.bounds.extents.x, body.bounds.extents.z) * 0.85f;
            var middle = body.bounds.center;
            foreach (var (bone, room) in new[] { ("Spine3", 0.26f), ("Spine1", 0.24f), ("Hips", 0.24f), ("Head", 0.13f), ("Neck2", 0.13f), ("Hand.L", 0.09f), ("Hand.R", 0.09f), ("Foot.L", 0.09f), ("Foot.R", 0.09f), ("DownArm.L", 0.07f), ("DownArm.R", 0.07f) })
            {
                var off = Vector3.ProjectOnPlane(middle - who.Bone(bone).position, Vector3.up);
                float gap = size + room - off.magnitude;
                if (gap <= 0f || off.sqrMagnitude < 1e-4f) continue;
                var by = off.normalized * Mathf.Min(gap, Time.deltaTime * 1.1f);
                if (!office.Inside(new Vector2(middle.x + by.x, middle.z + by.z), 0.12f)) continue;
                l.thing.position += by;
                l.thing.RotateAround(middle, Vector3.up, by.magnitude * 70f);
                middle += by;
                brushed.TryGetValue(l.thing, out float before);
                brushed[l.thing] = before + by.magnitude;
                if (before < 0.03f && before + by.magnitude >= 0.03f) Sound(middle, OfficeAudio.Scrape(1), 0.4f, 0.9f, 7f);
            }
        }
    }

    /// <summary>The pace to come to a stand right there.</summary>
    static float Slowing(EndingBeast who, float at, float pace)
    {
        float left = at - who.Along;
        return left <= 0.004f ? 0f : Mathf.Min(pace, Mathf.Sqrt(2f * who.Haste * 0.8f * left) + 0.02f);
    }

    /// <summary>A place in front of it for its head to go by: across is how far to one side.</summary>
    static Vector3 Before(EndingBeast who, Vector3 way, float across, float height) =>
        new Vector3(who.Head.x, height, who.Head.z) + way * 1.6f + Vector3.Cross(Vector3.up, way) * across;

    /// <summary>The eyes go with it as far as a head turns. Behind the chair there is only the sound of it, and they look straight ahead until it comes out on the other side.</summary>
    void Follow(Vector3 point, float time)
    {
        var to = Vector3.ProjectOnPlane(point - eye, Vector3.up);
        float angle = Vector3.Angle(ahead, to);
        Look(angle < 122f ? point : Monitor + Vector3.up * 0.1f, angle < 122f ? time : 1.1f);
    }

    void Lamps(Way way)
    {
        // Out in the hall, over and behind whoever stands in the door.
        // On its back as it comes in, and a little off the wet of it on the operator's side: enough to know what it is.
        rim = Lamp("Rim", way.In(0.05f) + Vector3.up * 2.0f, new Color(1f, 0.16f, 0.09f), 5.5f, 0f, OnlyThem);
        sheen = Lamp("Sheen", seat + Vector3.up * 0.75f + ahead * 0.5f, new Color(0.62f, 0.72f, 0.80f), 3.2f, 0f, OnlyThem);
        emergency = Lamp("Emergency", way.hall - way.inward * 0.35f + Vector3.up * 2.2f, new Color(1f, 0.13f, 0.07f), 6.5f, 0f, Everything, null, 60f, true);
    }

    /// <summary>What there is of light on the wet of its head, from over it and a little to the operator's side: always enough to see where that is.</summary>
    void Shine(Vector3 head, float strength)
    {
        var to = Vector3.ProjectOnPlane(eye - head, Vector3.up).normalized;
        sheen.transform.position = Vector3.Lerp(sheen.transform.position, head + to * 0.65f + Vector3.Cross(Vector3.up, to) * 0.35f + Vector3.up * 0.75f, 1f - Mathf.Exp(-5f * Time.deltaTime));
        sheen.intensity = strength;
    }

    /// <summary>A hand or a foot put down: soft, and the claws after it.</summary>
    void Step(Vector3 at, float volume) => Sound(at, OfficeAudio.Step(1, Random.Range(0, 5)), volume * Random.Range(0.8f, 1f), Random.Range(0.85f, 1.05f), 9f);
}
