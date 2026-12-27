using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-939 out of the chemical chamber: the last hour. What it breathes out, AMN-C227, takes from people the last hour and everything
/// that they knew in it. So the same shift begins again, three times over, with the same chair, the same switch and the same keys, and
/// each time there is less of whoever begins it. A shift begins: somebody out on the catwalk asks to be led out, and something comes out
/// of the fog at a run, and springs. A shift begins: the terminal has signed them in twice, their sleeve is in ribbons, and they don't
/// know why; it has been standing beside the chair for all that time, and says so, and has the arm. A shift begins, by the sound of it, and
/// they are on the floor, being hauled out at the door by that arm, to where the others are.
/// Nobody finds them. At the desk something stands up behind the chair, and the terminal signs them in once more, by voice.
/// (Game additions: that they are left alive for as long as this, that it hauls, and that the terminal listens for who is there.)
/// </summary>
public sealed partial class Ending939
{
    IEnumerator LastHour()
    {
        var sick = Line("LineHello", EndingVoice.Who.Stolen, Hello, 0.4f);
        var please = Line("LinePlease", EndingVoice.Who.Stolen, Please, 0.35f);
        var hush = Line("LineThere", EndingVoice.Who.Stolen, There, 0.05f);
        var own = Line("LineOperator", EndingVoice.Who.Operator, Anybody, 0.35f, true);
        var way = AnyWay();
        var one = EndingBeast.Make(stage, Everything);
        var other = EndingBeast.Make(stage, Everything);
        if (one == null || other == null) yield break;
        one.Stepped += (at, hand) => Step(at, hand ? 0.42f : 0.30f);
        other.Stepped += (at, hand) => Step(at, hand ? 0.30f : 0.22f);
        one.Loosens = other.Loosens = 0.16f;
        var screen = experiment.Screen;
        var right = Vector3.Cross(Vector3.up, ahead);
        var door = way.frame + Vector3.up * 1.05f;
        var toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        yield return Black(0.1f);
        forgotten = true;
        screen.Alert(null);
        Loose(false);
        // Straight at them out of the hall, and the way that they go out by themselves afterwards.
        var knots = WayIn(way);
        var home = new Vector3(seat.x, floorY, seat.z);
        var before = home + toDoor * 0.55f;
        if ((before - knots[knots.Count - 1]).magnitude > 0.35f) knots.Add(before);
        knots.Add(home);
        var line = new Rail(knots.ToArray());
        Route(way, out float side);
        var over = right * side;
        // Where one of them stands beside the chair, its head at their shoulder.
        var second = Beside(way, over, one.Rump, out var haunches, out _);
        Loose(true);
        MakeWay(at => Mathf.Min(Off(at, home, home) - 0.35f, Mathf.Min(Off(at, way.In(0f), home), Off(at, haunches, home))));
        var yellow = Lamp("Catwalk", way.In(-0.55f) + Vector3.up * 2.05f, new Color(0.95f, 0.86f, 0.30f), 6f, 0f, Everything, null, 60f, true);
        var low = Lamp("Low", way.In(0.3f) + Vector3.up * 1.7f, new Color(0.95f, 0.90f, 0.55f), 4f, 0f, OnlyThem);
        float wall = line.Nearest(way.frame);
        Lamps(way);
        emergency.intensity = rim.intensity = sheen.intensity = 0f;

        // The same first moments, to the breath: the chair, the screen, the keys.
        void Begins(float t)
        {
            if (At(0.12f)) Sound(seat + Vector3.down * 0.7f, OfficeAudio.Scrape(0), 0.22f, 1.5f, 6f);
            if (At(0.55f)) Sound(Monitor + Vector3.down * 0.5f, OfficeAudio.Switch(), 0.4f, 1f, 6f);
            if (At(1.15f)) Sound(Monitor, SoundBank.Take("UiTeletype") ?? AnomalyAudio.Click(), 0.38f, 1f, 6f);
            if (At(1.95f)) Sound(EndingAudio.Breath(false, 1), 0.22f, 0.8f);
        }
        void SignsIn() => screen.Log(Loc.T("Operator on duty: signed in."), TerminalScreen.Green);
        // How they sit down: from a hand higher, and back into the chair.
        void Settles(float t) => eye = seat + Vector3.up * 0.10f * (1f - Smooth(0f, 1.0f, t)) - ahead * 0.05f * (1f - Smooth(0f, 1.2f, t));
        // It lies on the floor before the door, and in it, and is thickest where nobody can see through it.
        float hides = 0f;
        void Fog(float thick)
        {
            if (thick <= 0f || Time.time < hides) return;
            hides = Time.time + 0.07f;
            var across = Vector3.Cross(Vector3.up, way.inward);
            Puff(way.In(Random.Range(-1.3f, 0.15f)) + across * Random.Range(-0.65f, 0.65f) + Vector3.up * Random.Range(0.15f, 1.35f), way.inward * 0.10f + Vector3.up * Random.Range(-0.02f, 0.05f), Random.Range(0.55f, 0.9f), Random.Range(1.6f, 2.4f), new Color(0.74f, 0.74f, 0.34f, 0.60f * thick));
        }

        // ---- a shift like any other.
        yield return Black(1.4f, t => { if (At(0f)) { World(0.7f, 2f); screen.ClearLog(); } });
        const float Calls = 4.4f, Runs = 4.3f;
        float called = Calls + (please != null ? please.length : 4.5f);
        float starts = Mathf.Max(0f, wall - 2.6f), springs = line.Length - 1.95f, lands = line.Length - 0.62f;
        // It doesn't wait for the end of it.
        float bolts = called - 0.55f, sprang = -1f;
        one.Follow(line, starts);
        one.Bristle = 1f;
        one.Shown = false;
        Sit();
        yield return Shot(bolts + 4f, (t, u) =>
        {
            Settles(t);
            RoomLight = 0.95f;
            ScreenLight = 1f;
            Begins(t);
            if (At(1.2f)) SignsIn();
            if (At(2.3f)) screen.Log(Loc.T("Respirator: on its hook."));
            bool comes = t > bolts;
            Look(t < 3.2f ? Monitor + Vector3.up * 0.03f : t < Calls + 0.5f ? Monitor - Vector3.up * 0.3f + right * (0.15f * side) : comes && one.Along > wall - 0.4f ? one.Head : door, comes ? 0.35f : t < Calls ? 1.0f : 1.3f);
            breathRate = t > 2.4f && !comes ? 14f : 0f;
            breathVolume = 0.09f;
            unsteady = 0.6f;
            if (At(Calls)) Say(please, told.please, 0.46f, way.hall - way.inward * 0.8f + Vector3.up);
            // It has been in the air for a while.
            float thick = Smooth(Calls, called - 1.2f, t);
            Air(one, other, way, 0.6f * thick);
            Fog(thick);
            yellow.intensity = 3.4f * thick;
            low.intensity = comes ? 1.1f : 0f;
            if (At(bolts))
            {
                one.Shown = true;
                one.Act("Running", 0f);
                one.Haste = 30f;
                one.Pace = Runs;
            }
            if (comes)
            {
                one.Heed = eye;
                one.Heeding = 0.8f;
                one.Mouth.Open = 0.5f + 0.5f * Smooth(bolts, bolts + 0.5f, t);
                one.Mouth.Snarl = 1f;
                if (sprang < 0f && one.Along >= springs) { sprang = t; one.Act("Pounce", 0.10f, 0.14f, 1.25f); Sound(one.Head, AnomalyAudio.Snarl(2), 0.8f, 0.95f, 16f); }
                if (one.Along >= lands || t > bolts + 2.5f) Cut();
            }
        });
        // It is on them. The rest is for the ears, and then not even for those.
        one.Shown = false;
        breathRate = 0f;
        yield return Black(3.6f, t =>
        {
            if (At(0f))
            {
                World(0f, 30f);
                Sound(EndingAudio.Fall(), 0.9f); Sound(AnomalyAudio.Bang(1), 0.55f, 0.9f); Sound(EndingAudio.Wet(0), 0.8f);
                heartRate = 150f; heartVolume = 0.5f;
            }
            if (At(0.35f)) Sound(SoundBank.Take("Choke", 1), 0.5f);
            if (At(0.55f)) { Sound(OfficeAudio.Scrape(1), 0.5f, 1.5f); Sound(EndingAudio.Wet(1), 0.8f, 0.9f); }
            if (At(0.95f)) Sound(EndingAudio.Crack(0), 0.6f);
            if (At(1.25f)) { Sound(EndingAudio.Wet(2), 0.7f, 0.85f); Muffle(0.6f); }
            // It breathes in their face, and they breathe it in.
            if (At(1.7f)) { Sound(EndingAudio.Breath(false, 0), 0.6f, 0.55f); heartRate = 90f; heartVolume = 0.3f; Muffle(0.85f); }
            if (At(2.5f)) heartRate = 0f;
            if (At(3.2f)) Quiet();
            if (At(3.3f)) Muffle(0f);
        });

        // ---- a shift like any other. It is later than it was.
        World(0.5f, 2f);
        yield return Black(1.3f, t =>
        {
            if (!At(0.1f)) return;
            screen.Pass(13 * 60 + 7);
            screen.Log(Loc.F("{0}: opened from inside.", Loc.T(way.door != null ? way.door.DoorName : "DOOR")), TerminalScreen.Amber);
            screen.Pass(60 + 20);
            screen.Log(Loc.F("{0}: held open.", Loc.T(way.door != null ? way.door.DoorName : "DOOR")), TerminalScreen.Amber);
            screen.Pass(6 * 60 + 31);
        });
        // It is beside the chair already, and has been there for as long as they have sat in it.
        one.Loosens = 0.3f;
        float waits = second.Nearest(haunches) + one.Rump;
        one.Follow(second, waits);
        one.Bristle = 0f;
        one.Heeding = 0f;
        one.Rear = 10f;
        one.Haste = 9f;
        stain = 1f;
        torn = 1f;
        const float Hand = 3.0f, Speaks = 6.4f;
        float turns = Speaks + 1.5f, snaps = Speaks + (sick != null ? sick.length : 3.9f) + 0.55f, bites = snaps + 0.42f, hauls = bites + 0.38f;
        // The arm that it is not beside: that one they look at. It takes it all the same.
        bool withRight = side < 0f;
        float hand = withRight ? 1f : -1f;
        var drops = Smear(way.In(0.2f), home + toDoor * 0.45f, 0.5f, 0.85f);
        Sit();
        yield return Shot(hauls + 0.42f, (t, u) =>
        {
            if (t < Speaks) Settles(t);
            RoomLight = 0.74f;
            ScreenLight = 1f;
            Begins(t);
            if (At(1.2f)) SignsIn();
            bool looks = t > Hand && t < turns + 0.15f, wards = t > snaps + 0.02f;
            breathRate = t > 2.4f && t < snaps ? 15f + 13f * Smooth(Hand, Speaks, t) : 0f;
            breathVolume = 0.12f + 0.10f * Smooth(Hand, Speaks, t);
            heartRate = t > Hand + 0.6f ? 84f + 40f * Smooth(Speaks, snaps, t) : 0f;
            heartVolume = 0.3f;
            unsteady = 0.9f;
            twice = 0.03f;
            blood = 0.13f + 0.03f * Smooth(0f, snaps, t);
            yellow.intensity = 3.4f;
            low.intensity = 0f;
            Air(one, other, way, 0.8f);
            Fog(0.8f);
            if (hands != null)
            {
                hands.Shown = looks || wards;
                hands.Tremble = 0.9f;
                (Vector3, Vector3, Vector3)? held = null;
                if (looks) held = Palm(hand, t - Hand);
                else if (wards)
                {
                    // Up before the face, as anybody would. It takes hold of that.
                    var to = Vector3.ProjectOnPlane(one.Head - eye, Vector3.up).normalized;
                    var aside = Vector3.Cross(Vector3.up, to) * hand;
                    held = (eye + to * 0.30f + Vector3.down * 0.13f + aside * 0.05f, (Vector3.up * 0.62f - aside * 0.72f + to * 0.18f).normalized, (-to + Vector3.up * 0.1f).normalized);
                }
                if (withRight) (hands.Given, hands.GivenLeft) = (held, null); else (hands.Given, hands.GivenLeft) = (null, held);
            }
            Vector3 palm = seat + Quaternion.LookRotation(ahead) * new Vector3(0.05f * hand, -0.29f, 0.36f);
            Look(t < 2.6f ? Monitor + Vector3.up * 0.03f : t < turns ? palm : one.Head, t < turns ? 1.0f : t < snaps ? 1.5f : 0.3f);
            // From right beside them. In the voice of whoever it was that asked before.
            if (At(Speaks)) one.Mouth.Speak(Say(sick, told.hello, 0.85f, one.Head));
            Shine(one.Head, 0.30f * Smooth(turns, turns + 1.2f, t) + 0.5f * Smooth(snaps, snaps + 0.2f, t));
            one.Heed = eye;
            one.Heeding = 0.9f * Smooth(Speaks - 1f, Speaks + 0.5f, t);
            one.Tilt = 14f * Smooth(turns + 0.6f, turns + 1.2f, t) * (1f - Smooth(snaps - 0.1f, snaps, t));
            one.Bristle = t > snaps ? 1f : 0f;
            if (At(snaps)) Sound(one.Head, AnomalyAudio.Snarl(4), 0.85f, 0.95f, 14f);
            if (t > snaps) { one.Mouth.Snarl = 1f; one.Mouth.Open = t < bites ? 1.1f : 0.12f; one.Rear = 16f; one.Pace = t < bites ? 0.9f : -1.4f; }
            else (one.Mouth.Open, one.Mouth.Snarl) = (0.10f, 0.35f * Smooth(turns, snaps, t));
            if (At(bites)) { Sound(EndingAudio.Bite(), 0.9f, 1.1f); Sound(EndingAudio.Crack(1), 0.7f); Blow(-8f, 10f * side, 12f * side); blood = 0.2f; }
            // And they are out of the chair.
            if (At(hauls - 0.1f)) { Sound(SoundBank.Take("Choke", 3), 0.6f); Sound(EndingAudio.Fall(), 0.7f, 1.1f); }
            float gone = Smooth(hauls - 0.14f, hauls + 0.42f, t);
            if (t > hauls - 0.14f)
            {
                eye = Vector3.Lerp(seat, haunches + over * 0.1f + Vector3.up * 0.42f, gone * 0.75f);
                roll = 48f * side * gone;
                if (At(hauls + 0.08f)) { Claw(0.05f, 0.04f, -60f, 1.2f, 1.1f); Sound(EndingAudio.Wet(2), 0.9f); Blow(10f, -20f * side, 10f * side); }
            }
        });
        one.Pace = 0f;
        one.Shown = false;
        if (hands != null) { hands.Shown = false; hands.Given = hands.GivenLeft = null; }
        yield return Black(3.0f, t =>
        {
            if (At(0f)) { World(0f, 30f); breathRate = 0f; Sound(AnomalyAudio.Thud(1), 0.8f); heartRate = 140f; }
            if (At(0.4f)) { Sound(EndingAudio.Wet(1), 0.8f, 0.85f); Sound(OfficeAudio.Scrape(2), 0.4f, 0.9f); }
            if (At(0.9f)) Muffle(0.7f);
            if (At(1.2f)) { Sound(EndingAudio.Breath(false, 0), 0.6f, 0.55f); heartRate = 80f; heartVolume = 0.25f; }
            if (At(2.0f)) heartRate = 0f;
            if (At(2.6f)) { Quiet(); Muffle(0f); screen.Pass(19 * 60 + 44); }
        });

        // ---- a shift like any other: the chair, the switch, the keys. But that is behind them, and somebody else's.
        if (legs != null) legs.LeaveChair(true, home + over * 0.25f - ahead * 0.05f, 40f * side);
        const float Ahead = 0.46f;
        float begins = line.Length - 0.42f - one.Nose, sill = wall - 0.55f - one.Nose - Ahead;
        one.Loosens = 0.05f;
        one.Follow(line, begins);
        one.Bristle = 0.6f;
        one.Rear = -20f;
        one.Haste = 3.2f;
        // The other one is out there, on the side that it doesn't back away to.
        var back = Vector3.ProjectOnPlane(knots[0] - knots[2], Vector3.up).normalized;
        var aside_ = Vector3.Cross(Vector3.up, way.inward);
        if (Vector3.Dot(aside_, back) > 0f) aside_ = -aside_;
        var stands = way.In(-1.05f) + aside_ * 1.62f;
        other.Stand(stands, way.In(-0.55f) - stands);
        other.Act("Stalk", 0f);
        other.Bristle = 0f;
        TakeAway(stands, 1.3f, "GasCylinder", "JerryCan");
        yellow.intensity = 4.2f;
        var trail = Smear(line.At(line.Length - 0.1f), way.In(-0.9f), 0.62f);
        float outside = -1f;
        yield return Shot(16f, (t, u) =>
        {
            level = 1f;
            RoomLight = 0.74f;
            ScreenLight = 1f;
            if (At(0f)) World(0.5f, 2f);
            Begins(t);
            if (At(1.2f)) SignsIn();
            lids = 1f - 0.92f * Smooth(1.5f, 2.3f, t);
            // By fits and starts, as something heavy is moved.
            float beat = Mathf.Repeat(t - 1.0f, 0.92f), tugs = t > 1.0f && beat < 0.50f ? 1f : 0f;
            one.Pace = outside >= 0f ? 0f : t < 1.0f ? 0f : -1.05f * tugs;
            for (int i = 0; i < 14; i++) if (At(1.0f + i * 0.92f) && outside < 0f) { Sound(OfficeAudio.Scrape(i % 3), 0.5f, 0.75f + 0.05f * (i % 3)); Blow(-3f, 2f * (i % 2 == 0 ? 1f : -1f), 3f); if (i % 3 == 1) Sound(EndingAudio.Wet(i % 3), 0.35f, 0.8f); }
            var on = line.At(one.Along + one.Nose + Ahead);
            eye = new Vector3(on.x, floorY + 0.34f + 0.02f * Mathf.Sin(t * 5f), on.z);
            roll = 17f * hand;
            var snout = one.Head + one.Forward * 0.10f;
            var to = Vector3.ProjectOnPlane(one.Head - eye, Vector3.up).normalized;
            breathRate = t > 2.1f ? 30f : 0f;
            breathVolume = 0.24f;
            heartRate = t > 2.1f ? 118f : 0f;
            heartVolume = 0.35f;
            unsteady = 1.2f;
            twice = 0.04f;
            blood = 0.24f + 0.10f * Smooth(2f, 8f, t);
            one.Heed = eye + Vector3.down * 0.1f;
            one.Heeding = 0.5f;
            one.Mouth.Snarl = 1f;
            one.Mouth.Open = 0.16f + 0.05f * tugs;
            Shine(one.Head, 0.55f);
            low.transform.position = eye - to * 0.2f + Vector3.up * 1.3f;
            low.intensity = 0.5f;
            if (hands != null)
            {
                // By the wrist, and the hand hangs out of the side of its mouth.
                hands.Shown = true;
                hands.Tremble = 0.4f;
                var aside = Vector3.Cross(Vector3.up, to) * hand;
                (Vector3, Vector3, Vector3)? held = (snout + Vector3.down * 0.02f - to * 0.05f, (to * 0.75f - aside * 0.35f + Vector3.down * 0.45f).normalized, (Vector3.up + to * 0.5f).normalized);
                if (withRight) (hands.Given, hands.GivenLeft) = (held, null); else (hands.Given, hands.GivenLeft) = (null, held);
            }
            Air(one, other, way, 1f);
            Fog(0.7f);
            if (outside < 0f && (one.Along <= sill || t > 9f)) outside = t;
            if (outside < 0f) { Look(Vector3.Lerp(one.Head, one.Chest, 0.25f) + Vector3.up * 0.05f, 0.5f); return; }
            // ---- over the sill. It lets go of them there, because it isn't alone.
            float s = t - outside, tells = 0.9f, comes = tells + (hush != null ? hush.length : 2.5f) - 0.35f;
            if (s - Time.deltaTime < tells && s >= tells) other.Mouth.Speak(Say(hush, told.there[0], 0.95f, other.Head, 0.96f, 0.3f));
            breathRate = s < tells + 1.2f ? 30f : 0f;
            other.Heed = eye;
            other.Heeding = 0.9f;
            Look(s < 0.5f ? one.Head : Vector3.Lerp(other.Head, other.Chest, 0.3f), 0.8f);
            if (s > comes && s - Time.deltaTime <= comes) { other.Act("Rampant", 0.18f, 0.12f, 1.2f); other.Bristle = 1f; Sound(other.Head, AnomalyAudio.Snarl(5), 0.8f, 0.95f, 14f); }
            if (s > comes) { other.Mouth.Open = Smooth(comes, comes + 0.4f, s); other.Mouth.Snarl = 1f; }
            float f = comes + 0.85f;
            if (s > f && s - Time.deltaTime <= f) other.Act("Maul", 0.12f, 0.05f, 1.1f);
            foreach (var (at, x, y, deg) in new[] { (f + 0.28f, 0.10f, 0.05f, -58f), (f + 1.0f, -0.12f, 0.08f, -122f) })
                if (s > at && s - Time.deltaTime <= at) { Claw(x, y, deg, 1.35f, 1.2f); Blow(10f, deg < -90f ? -18f : 18f, 12f); Sound(EndingAudio.Wet(deg < -90f ? 0 : 2), 0.95f, 0.9f); Sound(EndingAudio.Crack(1), 0.4f); }
            blood = Mathf.Lerp(blood, 0.66f, Smooth(f + 0.3f, f + 2.0f, s));
            // It goes, and what they were afraid of goes with it.
            float g = Smooth(f + 1.1f, f + 2.5f, s);
            fade = 0.6f * g;
            blur = g;
            Muffle(0.85f * g);
            level = 1f - Smooth(f + 1.2f, f + 2.4f, s);
            if (s > f + 2.6f) Cut();
        });

        // ---- nobody hears of them again.
        Quiet();
        if (hands != null) { hands.Shown = false; hands.Given = hands.GivenLeft = null; hands.Tremble = 0f; }
        one.Shown = other.Shown = false;
        stain = torn = 0f;
        yield return Black(1.6f, t => { if (At(0f)) World(0f, 5f); if (At(0.2f)) { screen.Pass(15 * 60 + 52); Muffle(0f); } });

        // ---- the desk. The door stands open.
        var chair = home - ahead * 0.10f;
        if (legs != null) legs.LeaveChair(true, seat - ahead * 0.10f, 6f * side);
        var (hung, camera) = DeskCamera(chair + Vector3.up * 0.9f, door);
        camera.intensity = 0.9f;
        one.Stand(chair - ahead * 0.62f, ahead);
        TakeAway(chair - ahead * 1.1f, 1.1f, "HazmatSuit", "JerryCan");
        one.Loosens = 0.05f;
        one.Act("Loom", 0f, 0f, 0f);
        (one.Bristle, one.Heeding, one.Rear, one.Tilt, one.Breath) = (0f, 0f, 0f, 0f, 2.2f);
        (one.Mouth.Open, one.Mouth.Snarl, one.Mouth.Taste) = (0.06f, 0f, 0f);
        Camera00(hung, chair + Vector3.up * 0.95f, way.frame + Vector3.up * 0.75f, "CAM 00   CONTROL ROOM\n+00:59:48\nOPERATORS ON DUTY:  0");
        yield return Shot(11.4f, (t, u) =>
        {
            RoomLight = 0.72f;
            ScreenLight = 1f;
            yellow.intensity = 3.8f;
            low.intensity = 0f;
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.10f);
            Air(one, other, way, 1f);
            twice = 0f;
            // It gets up behind the chair, with its hands on the back of it, as somebody does who looks over a colleague's shoulder.
            one.Tempo = t > 1.6f ? 0.85f : 0f;
            if (At(2.5f)) Sound(chair + Vector3.up * 0.6f, OfficeAudio.Scrape(0), 0.25f, 1.2f, 9f);
            one.Bristle = t > 3f ? 1f : 0f;
            one.Heed = Monitor;
            one.Heeding = 0.6f * Smooth(3f, 4.2f, t);
            if (At(4.9f)) one.Mouth.Speak(Say(own, told.own, 0.66f, null, 1f, 1.2f));
            if (At(7.4f))
            {
                SignsIn();
                Sound(SoundBank.Take("UiTeletype") ?? AnomalyAudio.Click(), 0.4f);
                Label("CAM 00   CONTROL ROOM\n+01:00:00\nOPERATORS ON DUTY:  1");
            }
            one.Tilt = 15f * Smooth(8.1f, 8.4f, t);
            if (t > 11.1f) level = 0f;
        });
        yellow.enabled = low.enabled = camera.enabled = false;
        one.Shown = false;
        forgotten = false;
    }

    /// <summary>
    /// The operator holds a hand out before them and looks into the palm: the forearm comes up from their side and the hand goes on in
    /// its line, half open, as if there might be something written in it. hand: 1 the right one, -1 the left. since: for how long.
    /// </summary>
    (Vector3 wrist, Vector3 fingers, Vector3 back) Palm(float hand, float since)
    {
        var from = Quaternion.LookRotation(ahead);
        // It is turned a little, and back, to see how far it goes.
        float turn = 16f * Mathf.Sin(since * 1.15f);
        var fingers = new Vector3(-0.50f * hand, 0.45f, 0.70f).normalized;
        var back = Quaternion.AngleAxis(turn * hand, fingers) * Vector3.ProjectOnPlane(new Vector3(0.10f * hand, -1f, 0.45f), fingers).normalized;
        return (seat + from * new Vector3(0.08f * hand, -0.18f, 0.31f), from * fingers, from * back);
    }

    /// <summary>
    /// Things of those names that stand where one of them has to be are taken away, for good: only in the black, and only what nobody
    /// would miss. A suit on its hook would hang inside it otherwise.
    /// </summary>
    static void TakeAway(Vector3 at, float within, params string[] named)
    {
        foreach (var c in Physics.OverlapCapsule(at + Vector3.up * 0.2f, at + Vector3.up * 1.6f, within, ~0, QueryTriggerInteraction.Ignore))
            foreach (var n in named)
                if (c.name.StartsWith(n)) { c.gameObject.SetActive(false); break; }
    }
}
