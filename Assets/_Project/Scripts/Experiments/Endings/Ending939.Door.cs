using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-939 out of the phonetic chamber: the door. Its file says how it hunts, and there is no strength in it: it says what it
/// has heard somebody say, and people come to it. So nothing breaks in here. The operator has run back to the control room and
/// brought both shutters down, and is safe. Somebody on the other side of the steel asks for help. Then somebody says to them
/// what they said themselves over the desk an hour ago, in their own voice (PhoneticExperiment.LastSaid), and they lift the
/// shutter with their own hand. The hall is empty. While that motor ran, another one did, behind them.
/// It sits in the middle of the lit room and waits, like a dog. They get out and bring the shutter down between them, and are
/// safe a second time, on the wrong side: there were two of them. Afterwards one sits before the shut door and asks for a name,
/// in the operator's voice, and the other stands beside it, where nobody sees it who opens. Somebody opens.
/// (Game additions: that it knows what a door is, that it sits, and that the hall's cameras listen.)
/// </summary>
public sealed partial class Ending939
{
    IEnumerator Opened()
    {
        var hello = Line("LineHello", EndingVoice.Who.Stolen, Hello, 0.4f);
        var please = Line("LinePlease", EndingVoice.Who.Stolen, Please, 0.35f);
        var there = Line("LineThere", EndingVoice.Who.Stolen, There, 0.05f);
        var own = Line("LineOperator", EndingVoice.Who.Operator, Anybody, 0.35f, true);
        // What they said themselves, the last time that they said anything to it.
        string sent = told.hello;
        var said = experiment is PhoneticExperiment desk ? desk.LastSaid(out sent) : null;
        if (said == null) (said, sent) = (hello, told.hello);
        var ways = Ways();
        var one = EndingBeast.Make(stage, Everything);
        var other = EndingBeast.Make(stage, Everything);
        if (one == null || other == null || ways.Length < 2) yield break;
        one.Stepped += (at, hand) => Step(at, hand ? 0.3f : 0.2f);

        int which = Random.Range(0, 2);
        Way mine = ways[which], far = ways[1 - which];
        var button = mine.door.Button;
        var across = Vector3.Cross(Vector3.up, mine.inward);
        var cap = button != null ? button.HandPoint : mine.In(0.12f) + across * 0.56f + Vector3.up * 1.21f;
        // Whichever hand is on that side of somebody who faces the door.
        float side = Mathf.Sign(Vector3.Dot(cap - mine.frame, across));
        bool withRight = Vector3.Dot(across * side, Vector3.Cross(Vector3.up, -mine.inward)) > 0f;
        var beside = across * side;
        var steel = mine.door.Sill; steel.y = floorY;
        float tall = seat.y + 0.12f;
        Vector3 Eyes(float metres, float aside = 0f) => mine.In(metres) + beside * aside + Vector3.up * tall;
        var stands = Eyes(0.44f, 0.12f);
        var face = steel + Vector3.up * (tall - 0.06f);
        var theirs = far.door.Sill + Vector3.up * 1.2f;
        yield return Black(0.1f, t => { far.door.Drive(0f, 1f); mine.door.Drive(0f, 1f); });
        // Their buttons go on saying how the shutters are: red, and round it what still holds them.
        foreach (var way in ways) if (way.door.Button != null && way.door.Button.TryGetComponent<ControlGlow>(out var ring)) (ring.Held, ring.Spared) = (null, true);
        // The chair stands at the desk, as it was left.
        if (legs != null) legs.LeaveChair(true, seat + ahead * 0.10f, 24f);
        var sits = Waits(mine, far, stands);
        MakeWay(at => Mathf.Min(Off(at, mine.In(0.2f), mine.In(1.0f)), Off(at, sits, sits) - 0.35f, Off(at, far.frame, sits), Off(at, mine.In(0.2f), sits)));
        var beam = Lamp("Hall", mine.hall, new Color(1f, 0.86f, 0.62f), 7f, 0f, Everything, mine.frame + Vector3.up, 80f, true);

        // ---- they have run. Two shutters, one after the other.
        yield return Black(3.1f, t =>
        {
            far.door.Drive(t > 0.62f ? 1f : t / 0.62f, 1f);
            mine.door.Drive(Mathf.Clamp01((t - 1.95f) / 0.4f), 1f);
            if (At(0f)) { World(0.2f, 5f); breathRate = 46f; breathVolume = 0.42f; heartRate = 142f; heartVolume = 0.5f; }
            if (At(0.6f)) Sound(OfficeAudio.ShutterSlam(), 0.55f, 0.95f, -0.5f);
            foreach (float at in new[] { 0.10f, 0.42f, 0.86f, 1.12f, 1.38f, 1.64f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 20f)), 0.4f, 1.15f, -0.4f + 0.3f * at);
            if (At(1.92f)) Sound(OfficeAudio.Switch(), 0.5f);
            if (At(2.32f)) Sound(OfficeAudio.ShutterSlam(), 0.95f);
        });

        // ---- both are down. They hold, and there is light: it is over.
        eye = Eyes(0.58f, 0.10f);
        LookNow(steel + Vector3.up * 0.35f);
        RoomLight = 0.95f;
        float speaks = 5.6f, begs = speaks + (hello != null ? hello.length : 3f) + 0.5f, own_ = begs + (please != null ? please.length : 3f) + 0.7f, press = own_ + said.length / 0.96f + 1.1f, up = press + 2.4f;
        float open = 0f;
        // The hall's light comes in between the slats.
        beam.transform.position = mine.In(-1.9f) + Vector3.up * 1.5f;
        beam.transform.rotation = Quaternion.LookRotation(steel + Vector3.up * 1.1f - beam.transform.position);
        // They have a lamp over them on this side. It is as light in here as it has been all night.
        var over_ = Lamp("Over the door", mine.In(0.95f) + Vector3.up * 2.15f, new Color(1f, 0.90f, 0.72f), 3.8f, 1.5f, Everything);
        // Where its tip lies before it goes on, and on the cap.
        var fingers = (-mine.inward * 0.80f + beside * 0.30f + Vector3.up * 0.34f).normalized;
        var back = (Vector3.up * 0.8f + mine.inward * 0.45f - beside * 0.25f).normalized;
        void Finger(float off, float drop)
        {
            if (hands == null) return;
            var given = (hands.ToTouch(cap + mine.inward * off + Vector3.down * drop - beside * drop * 0.6f, mine.inward), fingers, back);
            if (withRight) hands.Given = given; else hands.GivenLeft = given;
        }
        yield return Shot(up + 0.5f, (t, u) =>
        {
            level = Smooth(0f, 0.7f, t);
            float calm = Smooth(0.5f, 5f, t);
            breathRate = t < own_ - 0.4f ? Mathf.Lerp(40f, 17f, calm) : 0f;
            breathVolume = Mathf.Lerp(0.42f, 0.13f, calm);
            heartRate = Mathf.Lerp(138f, 82f, calm) + 26f * Smooth(own_, press, t);
            heartVolume = 0.45f - 0.2f * calm;
            unsteady = Mathf.Lerp(1.7f, 0.8f, calm);
            // Over the shoulder to the other one: down as well.
            bool over = t > 1.7f && t < 3.5f;
            Move(t < 1.6f ? Eyes(0.58f, 0.10f) : over ? Eyes(0.60f, 0.12f) : Vector3.Lerp(stands, Eyes(0.20f, 0.10f), Smooth(begs, own_, t) * (1f - Smooth(press - 1.3f, press - 0.5f, t))), 1.3f);
            var at = t < 1.5f ? steel + Vector3.up * Mathf.Lerp(0.35f, 1.2f, Smooth(0.3f, 1.4f, t)) : over ? theirs : face;
            // To the button, as the hand is; then back to the steel as it goes up.
            float to = Smooth(own_ + 0.5f, press - 0.3f, t) * (1f - Smooth(press + 0.05f, press + 0.45f, t));
            Look(Vector3.Lerp(at, Vector3.Lerp(face, cap, 0.62f), to), over ? 1.0f : 0.9f);
            // Somebody on the other side. Knuckles, not claws.
            if (At(4.4f)) { Through(Sound(steel - mine.inward * 0.3f + Vector3.up * 1.2f, OfficeAudio.Knock(0), 0.55f, 1f, 9f), 900f); mine.door.Shake(0.12f); }
            if (At(speaks)) Through(Say(hello, told.hello, 0.9f, steel - mine.inward * 0.4f + Vector3.up * 1.3f), 1300f);
            if (At(begs)) Through(Say(please, told.please, 1f, steel - mine.inward * 0.25f + Vector3.up * 1.2f), 1500f);
            if (At(own_)) Through(Say(said, sent, 1f, steel - mine.inward * 0.2f + Vector3.up * 1.3f, 0.96f, 0.5f), 1900f);

            beam.intensity = 9f;

            // ---- their own hand.
            if (hands != null)
            {
                hands.Points = 1f;
                hands.Tremble = 0.6f;
                hands.Shown = t > own_ - 0.5f && t < press + 0.7f;
                // It stops short of it, and then it doesn't.
                float near = Mathf.Lerp(0.16f, 0.055f, Goes(own_, own_ + 1.2f, t)), onto = Goes(press - 0.32f, press, t);
                Finger(Mathf.Lerp(near, 0.002f, onto) + 0.10f * Goes(press + 0.25f, press + 0.8f, t), Mathf.Lerp(0.05f, 0f, onto) + 0.08f * Goes(press + 0.25f, press + 0.8f, t));
            }
            if (At(press)) { if (button != null) button.Grab(null, default); Sound(cap, OfficeAudio.Switch(), 0.6f); }
            if (At(press + 0.22f) && button != null) button.Release();
            // One motor, and for as long as that is heard nobody hears the other one.
            if (At(press + 0.3f)) { Sound(steel + Vector3.up * 2f, OfficeAudio.ShutterMotor(), 0.75f); breathRate = 0f; }
            if (At(press + 0.95f)) Sound(theirs, OfficeAudio.ShutterMotor(), 0.42f, 0.9f, 10f);
            open = Smooth(press + 0.35f, up, t);
            mine.door.Drive(1f - open, Mathf.Clamp01(1f - t / 30f));
            float opened = Smooth(press + 0.9f, up + 0.5f, t);
            // What holds the other one is running out: its button has said so for a while.
            far.door.Drive(1f - opened, Mathf.Clamp01(0.5f - t / (2f * press)));
        });

        // ---- nobody. The hall is lit from one end to the other.
        var leans = Eyes(-0.16f, 0f);
        var along = across * side;
        var asks = 4.6f;
        // It has come in by the other one meanwhile, and sat down.
        one.Stand(sits, stands - sits);
        one.Act("Sit", 0f, 1.2f);
        one.Bristle = 0f;
        one.Breath = 1.2f;
        one.Mouth.Open = 0.12f;
        one.Mouth.Snarl = 0f;
        one.Shown = false;
        // The room's lamps are all behind it.
        var toIt = Vector3.ProjectOnPlane(sits - stands, Vector3.up).normalized;
        var front = Lamp("On its face", sits - toIt * 1.15f + Vector3.Cross(Vector3.up, toIt) * 0.8f + Vector3.up * 1.75f, new Color(1f, 0.93f, 0.80f), 3.6f, 1.9f, OnlyThem);
        var rim = Lamp("On its back", sits + toIt * 0.9f - Vector3.Cross(Vector3.up, toIt) * 0.7f + Vector3.up * 2.1f, new Color(0.62f, 0.86f, 1f), 3.6f, 3.2f, OnlyThem);
        float sees = asks + 0.75f, bolts = sees + 4.2f, down = bolts + 1.15f;
        yield return Shot(down + 0.5f, (t, u) =>
        {
            mine.door.Drive(t < down ? 0f : Mathf.Clamp01((t - down) / 0.42f), 0.35f);
            far.door.Drive(0f, 0.1f);
            // It is behind them, where nobody looks.
            if (At(0.4f)) one.Shown = true;
            if (t < asks) Move(t < 0.5f ? stands : leans, 1.5f);
            else if (t < bolts) Move(Eyes(-0.02f, 0f), 1.4f);
            else Move(Eyes(-0.72f, 0f), 1.0f);
            var outside = Eyes(-0.9f);
            Vector3 to = t < 0.7f ? outside : t < 2.2f ? outside + along * 2.6f + mine.inward * 0.5f : t < 3.9f ? outside - along * 2.6f + mine.inward * 0.5f : outside - along * 0.6f;
            if (t < asks + 0.25f) Look(to, 1.15f);
            else Look(Vector3.Lerp(one.Head, one.Chest, 0.35f), 0.85f);
            // Claws on lino, very softly, and then not any more.
            foreach (float at in new[] { 1.3f, 1.62f, 1.95f, 2.3f, 2.68f, 3.1f }) if (At(at)) Sound(Vector3.Lerp(far.frame, sits, at / 3.2f), OfficeAudio.Step(1, Mathf.RoundToInt(at * 10f)), 0.10f, 1.05f, 8f);
            if (At(asks)) one.Mouth.Speak(Say(there, told.there[0], 0.85f, one.Head, 0.94f));
            // It has asked. It waits for an answer, its head on one side, and then on the other.
            one.Heed = eye;
            one.Heeding = 0.7f;
            one.Tilt = t < sees + 0.9f ? 0f : t < sees + 2.7f ? 34f : -28f;
            one.Mouth.Taste = 0.5f * Smooth(sees + 1.6f, sees + 2.4f, t);
            breathRate = t < asks ? 16f : t < down ? 0f : 30f;
            breathVolume = 0.14f;
            if (At(asks + 0.8f)) Sound(EndingAudio.Breath(true, 1), 0.42f, 1.3f);
            heartRate = t < asks + 0.7f ? 78f : 118f + 20f * Smooth(sees, bolts, t);
            heartVolume = t < asks ? 0.2f : 0.55f;
            unsteady = t < asks ? 0.8f : 1.3f;
            tunnel = 0.12f * Smooth(sees, bolts, t);
            // Out backwards, a hand round the frame for the button. It doesn't get up.
            if (At(bolts)) Sound(OfficeAudio.Step(0, 1), 0.3f, 1.2f);
            if (At(bolts + 0.45f)) Sound(OfficeAudio.Step(0, 2), 0.3f, 1.2f);
            if (At(down - 0.12f)) Sound(cap, OfficeAudio.Switch(), 0.7f);
            if (At(down + 0.40f)) { Sound(steel + Vector3.up * 0.4f, OfficeAudio.ShutterSlam(), 1f); mine.door.Shake(0.6f); }
        });

        // ---- safe, on this side of it. There is light behind them, and then something is in it.
        one.Shown = false;
        front.enabled = rim.enabled = false;
        var wall = steel - mine.inward * 0.02f;
        // It comes along the hall behind them, on the side that has more of it, and its shadow over the steel before them: from
        // the side, so that there is no mistaking what it is. The lamp for that is far behind the other wall, which throws none.
        float Free(float s) => Physics.Raycast(mine.In(-1.2f) + Vector3.up * 0.7f, across * s, out var met, 6f, ~0, QueryTriggerInteraction.Ignore) ? met.distance : 6f;
        var comes = across * (Free(1f) > Free(-1f) ? 1f : -1f);
        // Where its head is a little past them.
        float stop = 3.0f - other.Nose + 0.28f;
        other.Follow(new Rail(mine.In(-1.42f) + comes * 3.0f, mine.In(-1.42f) + comes * 1.6f, mine.In(-1.42f) - comes * 1.2f), 0f);
        other.Shown = true;
        other.Bristle = 0f;
        other.Haste = 1.4f;
        other.Faces = Vector3.zero;
        // Low and near to it, so that what falls on the steel is larger than it is and stands as high as they do. The hall's
        // other wall is between the two, and throws nothing.
        const float Far = 3.4f;
        beam.transform.position = mine.In(-Far) + Vector3.up * 0.2f;
        beam.transform.rotation = Quaternion.LookRotation(wall + Vector3.up * 1.25f - beam.transform.position);
        (beam.range, beam.spotAngle, beam.innerSpotAngle, beam.shadowNearPlane) = (10f, 44f, 32f, Far - 2.05f);
        over_.enabled = false;
        const float Falls = 2.1f, Says_ = 5.2f;
        float stood = -1f;
        float ends = Says_ + Mathf.Min(1.6f, said.length / 0.94f) + 0.35f;
        yield return Shot(ends, (t, u) =>
        {
            mine.door.Drive(1f, 1f);
            far.door.Drive(0f, 0.3f);
            Move(Eyes(-0.74f, 0f), 1.2f);
            float hears = Smooth(Falls + 0.5f, Falls + 1.8f, t);
            Look(t < ends - 0.75f ? wall + Vector3.up * Mathf.Lerp(1.25f, 1.45f, hears) : eye + comes * 0.8f - mine.inward * 0.45f, t < ends - 0.75f ? 1.1f : 1.5f);
            breathRate = t < Falls + 0.7f ? Mathf.Lerp(34f, 20f, t / 3f) : 0f;
            breathVolume = 0.34f - 0.06f * t;
            heartRate = t < Falls + 0.7f ? Mathf.Lerp(130f, 96f, t / 3f) : 134f;
            heartVolume = 0.5f;
            unsteady = 1.2f;
            tunnel = 0.10f + 0.14f * hears;
            if (At(0.35f)) Sound(EndingAudio.Breath(false, 0), 0.5f, 0.8f);
            // Its head comes in first, low. It stops, the head goes up on its long neck, and the spines behind it last.
            beam.intensity = 63f * Smooth(0.1f, 1.3f, t);
            other.Pace = other.Along < stop - 0.25f ? 0.85f : 0f;
            if (stood < 0f && other.Along > stop - 0.3f) stood = t;
            other.Rear = stood > 0f && t > stood + 0.15f ? 40f : -4f;
            other.Bristle = stood > 0f && t > stood + 0.8f ? 1f : 0f;
            other.Heed = eye;
            other.Heeding = 0.8f * Smooth(Says_ + 0.3f, Says_ + 1.3f, t);
            other.Mouth.Open = 0.10f + 0.45f * Smooth(Falls + 1.4f, ends, t);
            foreach (float at in new[] { 0.7f, 1.2f, 1.75f, 2.3f }) if (At(at)) Sound(other.Chest, OfficeAudio.Step(1, Mathf.RoundToInt(at * 10f)), 0.13f, 0.8f, 6f);
            // Right behind the ear, what they said to it.
            if (At(Says_)) other.Mouth.Speak(Say(said, sent, 0.95f, eye - mine.inward * 0.28f + comes * 0.16f, 0.94f, 0.05f));
            if (t > ends - 0.10f) level = 0f;
        });

        // ---- once, and then what is left of them slides down the steel.
        heartRate = breathRate = 0f;
        beam.intensity = 0f;
        yield return Black(3.4f, t =>
        {
            if (At(0.05f)) { Write("", 0.01f); Sound(EndingAudio.Bite(), 1f); World(0f, 20f); }
            if (At(0.35f)) Muffle(0.7f);
            if (At(0.8f)) Sound(OfficeAudio.Scrape(1), 0.4f, 0.55f, 0.1f);
            if (At(1.7f)) Sound(EndingAudio.Fall(), 0.4f, 0.9f);
            foreach (float at in new[] { 2.4f, 2.7f, 3.05f }) if (At(at)) Sound(OfficeAudio.Step(1, Mathf.RoundToInt(at * 10f)), 0.3f, 0.8f, 0.3f);
        });

        // ---- the same door, from outside. It has learnt what opens it.
        Muffle(0f);
        beam.enabled = false;
        RoomLight = 0.9f;
        float aside = HallCamera(mine, out var lens);
        // Its rump against the other wall, its nose half an arm from the steel.
        var before = mine.In(-1.36f);
        one.Stand(before, mine.inward);
        one.Act("Sit", 0f, 2f);
        one.Tilt = 0f;
        one.Heeding = 0f;
        one.Bristle = 0f;
        one.Mouth.Taste = 0f;
        // Beside the frame, down on the floor, where nobody sees it who comes out. The camera does.
        other.Stand(mine.In(-0.52f) + across * (aside * 1.85f), -across * aside);
        other.Act("Huddle", 0f, 1f);
        other.Heeding = 0.4f;
        other.Heed = steel + Vector3.up * 1.2f;
        other.Bristle = 1f;
        other.Mouth.Open = 0.12f;
        other.Mouth.Snarl = 0.3f;
        var lit = Lamp("Off the wall", Vector3.Lerp(before, lens, 0.55f) + Vector3.up * 0.4f, new Color(1f, 0.92f, 0.78f), 4.5f, 1.4f, OnlyThem);
        var slit = Lamp("Under the door", mine.In(0.75f) + Vector3.up * 1.9f, new Color(0.86f, 1f, 0.86f), 5f, 0f, Everything, mine.In(-0.75f), 74f, true);
        Camera00(lens, before + Vector3.up * 0.95f, steel + across * (aside * 0.7f) + Vector3.up * 0.55f, "CAM 02   CORRIDOR\n+00:40:12");
        yield return Shot(11.2f, (t, u) =>
        {
            float lifts = Smooth(9.0f, 10.9f, t) * 0.11f;
            mine.door.Drive(1f - lifts, 1f);
            far.door.Drive(1f, 1f);
            if (At(0f)) { Under(AnomalyAudio.Hum(), 0.10f); World(0f, 5f); }
            // It knocks first.
            if (At(1.5f)) Sound(OfficeAudio.Knock(1), 0.35f, 1f);
            if (At(3.4f)) one.Mouth.Speak(Say(own, told.own, 0.75f, null, 1f, 1.2f));
            one.Mouth.Open = 0.08f;
            if (At(6.4f)) Label("CAM 02   CORRIDOR\n+00:40:12\nVOICE MATCH:  OPERATOR ON DUTY");
            if (At(6.4f)) Sound(AnomalyAudio.Click(), 0.3f);
            // Its head goes to one side. There is somebody in there.
            one.Tilt = t > 7.3f ? -18f * aside : 0f;
            if (At(8.8f)) Sound(OfficeAudio.Switch(), 0.3f);
            if (At(9.0f)) Sound(OfficeAudio.ShutterMotor(), 0.4f);
            slit.intensity = 16f * Smooth(9.0f, 9.8f, t);
            other.Rear = 14f + 6f * Smooth(8.8f, 10f, t);
            if (t > 10.9f) level = 0f;
        });
        lit.enabled = slit.enabled = false;
        one.Shown = other.Shown = false;
    }

    /// <summary>
    /// Where it sits down in the room: in the open, a good way off and in full sight of whoever turns round at that door, on
    /// the side of the other one.
    /// </summary>
    Vector3 Waits(Way mine, Way far, Vector3 from)
    {
        var best = Vector3.Lerp(mine.frame, far.frame, 0.6f);
        float most = float.MinValue;
        Loose(false);
        for (float x = -3f; x <= 3f; x += 0.15f) for (float z = -3f; z <= 2f; z += 0.15f)
        {
            var at = new Vector3(x, floorY, z);
            if (!office.Inside(new Vector2(x, z), 0.55f)) continue;
            // Its body, and its rump behind it.
            var back = Vector3.ProjectOnPlane(at - from, Vector3.up).normalized;
            if (Physics.CheckCapsule(at + Vector3.up * 0.42f, at + Vector3.up * 1.1f, 0.34f, ~0, QueryTriggerInteraction.Ignore) || Physics.CheckSphere(at + back * 0.4f + Vector3.up * 0.42f, 0.33f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float away = Vector3.ProjectOnPlane(at - from, Vector3.up).magnitude, score = -Mathf.Abs(away - 2.35f) * 1.2f - Vector3.Distance(at, far.In(0.9f)) * 0.35f;
            // Clear of the operator's own chair, and not behind it.
            score -= Mathf.Max(0f, 0.95f - Vector3.ProjectOnPlane(at - seat, Vector3.up).magnitude) * 4f + Mathf.Max(0f, 0.62f - Off(seat, from, at)) * 5f;
            foreach (float h in new[] { 0.3f, 0.7f, 1.1f }) if (Physics.Linecast(from, at + Vector3.up * h - back * 0.2f, ~0, QueryTriggerInteraction.Ignore)) score -= 1.5f;
            if (score > most) { most = score; best = at; }
        }
        Loose(true);
        return best;
    }

    /// <summary>Up under the hall's ceiling, some steps down from a door, with it and the floor before it in sight. Returns on which side of the door that is.</summary>
    float HallCamera(Way way, out Vector3 lens)
    {
        var across = Vector3.Cross(Vector3.up, way.inward);
        float best = float.MinValue, side = 1f;
        lens = way.hall + across * 2.4f + Vector3.up * 2.2f;
        foreach (float s in new[] { 1f, -1f }) for (float m = 2.6f; m < 5.4f; m += 0.15f) for (float off = 0.9f; off < 2.1f; off += 0.15f)
        {
            var at = way.In(-off) + across * (s * m) + Vector3.up * 2.22f;
            if (Physics.CheckSphere(at, 0.16f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float score = -Mathf.Abs(m - 4.2f) * 0.8f + off * 0.8f;
            foreach (var to in new[] { way.In(-0.9f) + Vector3.up * 0.3f, way.In(-0.9f) + Vector3.up * 1.2f, way.In(-0.2f) + Vector3.up * 0.1f, way.In(-0.2f) + Vector3.up * 1.6f, way.In(-0.6f) + across * (s * 1.5f) + Vector3.up * 0.6f })
                if (Physics.Linecast(at, to, ~0, QueryTriggerInteraction.Ignore)) score -= 1.2f;
            // Where the other one is to stand there has to be floor for it.
            if (Physics.CheckCapsule(way.In(-0.62f) + across * (s * 1.1f) + Vector3.up * 0.55f, way.In(-0.62f) + across * (s * 2.5f) + Vector3.up * 0.55f, 0.34f, ~0, QueryTriggerInteraction.Ignore)) score -= 1.6f;
            if (score > best) { best = score; lens = at; side = s; }
        }
        return side;
    }
}
