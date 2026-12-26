using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-939, "With Many Voices". It has no eyes, it hunts in a pack, and it calls people to it in the voices of those it
/// has already taken. So: the power goes, and somebody at the dark door asks to be let in. Something walks up the hall,
/// on more than two feet, and it is not a person that comes in with the words: they come out of its mouth. It comes low,
/// its spines flat to go through the door, then raised to feel the air; it stops with a hand off the floor, tastes the
/// air, and goes round behind the chair, where nobody can turn to look. It is blind; the operator holds their breath and
/// it goes by. It was never alone. The other one takes one bite, from the side nobody was watching. Afterwards it clings
/// to the ceiling by the door, on the limbs that its file says it climbs with, and calls down the hall in the operator's
/// own voice. What it says, and what is still on it of what was done to it, goes with the experiment (Ending939.Rooms.cs).
/// (Game additions: the red emergency lamp, that a held breath is enough to be passed over, how it walks and how its mouth
/// goes with the voices, of which its file says nothing, that it waits on the ceiling, and the door's voice lock.)
/// </summary>
public sealed partial class Ending939 : Ending
{
    const string Hello = "HH AH L OW1 ? HH UW1 IH Z DH EH1 R ?";
    const string Anybody = "HH AH L OW1 ? IH Z DH EH1 R EH1 N IY B AA D IY DH EH1 R ?";
    const string Please = "P L IY1 Z . DH EY T UH K DH AX AH1 DH ER Z . L EH1 T M IY IH1 N .";
    const string There = "DH EH1 R Y UW AA1 R .";

    protected override (string, string, string[]) File { get { Recall(); return ("939-41", "DECEASED", told.filed); } }

    protected override IEnumerator Story()
    {
        Recall();
        // It isn't in there any more.
        experiment.Subject.gameObject.SetActive(false);
        int which = Random.Range(0, told.there.Length);
        var hello = Line("LineHello", EndingVoice.Who.Stolen, Hello, 0.4f);
        var please = Line("LinePlease", EndingVoice.Who.Stolen, Please, 0.35f);
        var there = Line("LineThere", EndingVoice.Who.Stolen, There, 0.05f, false, which);
        // What it says again behind the chair: the same. Or else the last thing that it was told itself.
        var (again, saying, slow) = (please, told.please, 0.80f);
        if (experiment is PhoneticExperiment desk && about == StolenVoices.Phonetic && desk.LastSaid(out string sent) is AudioClip last) (again, saying, slow) = (last, sent, 0.88f);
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
        // Where one of them is to be found afterwards.
        var nest = Overhead(way, out var clings, out var lens);
        yield return Black(1.2f);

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
        float starts = Unseen(route, wall, out bool dark);
        // Its shoulders are in the room: there it stops, with a hand off the floor, and its spines come up.
        const float Comes = 0.52f, Asks = 5.2f, Arrives = 4.7f;
        float Next(float phase) { float m = starts + phase * one.Stride; return m + Mathf.Ceil((wall + 0.62f - m) / one.Stride) * one.Stride; }
        float stop = Mathf.Min(Next(0.10f), Next(0.60f));
        // It is there as the words end.
        float sets = Mathf.Max(0.2f, Asks + Arrives - (stop - starts) / Comes - 0.6f), clock = 0f;
        one.Follow(route, starts);
        one.Bristle = 0f;
        one.Haste = 1.4f;
        // Where all of it is in sight from the first, it has to come out of the dark.
        if (dark) emergency.range = Mathf.Clamp(Vector3.Distance(emergency.transform.position, route.At(starts + one.Nose)) - 0.2f, 2.2f, 6.5f);
        void Approach()
        {
            clock += Time.deltaTime;
            // The lamps in the hall take a moment to die, and some windows look out on it: it is there once they have.
            one.Shown = clock > 0.7f;
            if (clock < sets) { one.Pace = 0f; return; }
            one.Pace = Slowing(one, stop, Comes);
            one.Haste = 1.1f;
        }
        yield return Shot(Asks, (t, u) =>
        {
            Approach();
            if (At(0.25f)) Say(hello, told.hello, 0.62f, way.hall + Vector3.up);
            if (t > 0.7f) Look(door, 1.1f);
            Zoom(BaseFov - 9f * Smooth(1.5f, 5f, t), 1f);
            Air(one, other, way, Smooth(0f, 2.5f, t));
        });
        float arrived = -1f;

        // It didn't come alone. The other one walks up the hall behind it, in by the same door, and stops beside the chair.
        float doorway = second.Nearest(way.frame), waits = second.Nearest(haunches) + other.Rump, enters = Unseen(second, doorway, out bool open);
        // A hall that lies open to its end can't hide it. There it waits beside the door until they have turned away from it.
        if (open) enters = doorway - 1.0f;
        // Where the first one goes by behind the chair, and where it stops.
        float behind = route.Nearest(Lane), furthest = Halts(route, one.Nose, route.Length - 0.85f), end = Mathf.Min(route.Length - 1.25f, furthest - 0.1f);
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
        float passes = (end - stop) / 0.61f + 2.1f;
        yield return Shot(26f, (t, u) =>
        {
            Approach();
            Second();
            if (!open && arrived >= 0f && t - arrived >= 2.2f + passes - Left()) SetOff();
            // It is lower than whoever is looked for there. The eyes come down to it as it comes out of the dark.
            Look(Vector3.Lerp(door, one.Head, Smooth(wall - one.Nose - 0.3f, wall - 0.35f, one.Along)), 0.8f);
            if (At(0.5f)) one.Mouth.Speak(Say(please, told.please, 0.66f, way.hall + Vector3.up * 0.9f));
            rim.intensity = 3.4f * Smooth(wall - 1.6f, wall - 0.7f, one.Along);
            float inside = Smooth(wall - 0.5f, stop, one.Along);
            Shine(one.Head, 0.95f * Smooth(wall - 1.0f, wall + 0.1f, one.Along));
            Brush(one);
            if (arrived < 0f && one.Along >= stop - 0.02f) arrived = t;
            float since = arrived < 0f ? -1f : t - arrived;
            one.Bristle = since > -0.5f && inside > 0.9f ? 1f : 0f;
            one.Rear = 34f * Smooth(0.75f, 1f, inside);
            // Shut but for the words. Then it tastes the air in here.
            one.Mouth.Open = 0.14f + 0.20f * Smooth(0.2f, 1.2f, since);
            one.Mouth.Snarl = 0.15f + 0.45f * Smooth(0.3f, 1.4f, since);
            one.Mouth.Taste = Smooth(0.5f, 1.2f, since);
            // The pits round its jaws, from one side to the other.
            one.Heed = Before(one, way.inward, Mathf.Sin(Mathf.Max(0f, since) * 2.1f) * 1.1f, 0.75f);
            one.Heeding = 0.25f + 0.5f * Smooth(0.7f, 1f, inside);
            if (since >= 0f && since - Time.deltaTime < 0f) { breathRate = 0f; Sound(EndingAudio.Breath(true, 1), 0.4f, 1.15f); heartRate = 92f; heartVolume = 0.4f; }
            if (since >= 0.6f && since - Time.deltaTime < 0.6f) Sound(one.Head, OfficeAudio.Breathing(), 0.5f, 0.85f, 6f);
            if (about == StolenVoices.Rays) PutOut(since, way);
            Air(one, other, way, 1f);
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
        var round = door;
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
            if (At(0.45f)) one.Mouth.Speak(Say(again, saying, 0.85f, one.Head, slow));
            float held = Smooth(reaches - 0.5f, reaches, t) * (1f - Smooth(leaves - 0.1f, leaves + 0.6f, t));
            one.Heed = Vector3.Lerp(Before(one, one.Forward, Mathf.Sin(t * 1.6f) * 0.9f, 0.7f), eye - Vector3.up * 0.1f, held);
            one.Heeding = 0.5f + 0.4f * held;
            one.Bristle = 1f;
            Brush(one);
            one.Rear = 34f * (1f - Smooth(0.2f, 1.4f, t)) + 26f * held;
            one.Breath = Mathf.Lerp(1.6f, 3f, held);
            one.Mouth.Open = Mathf.Lerp(0.34f, 0.16f, Smooth(0f, 0.8f, t)) + 0.30f * held;
            one.Mouth.Snarl = 0.25f + 0.6f * held;
            one.Mouth.Taste = 0.3f + 0.7f * held;
            if (At(reaches - 0.1f)) Sound(one.Head, OfficeAudio.Breathing(), 0.62f, 0.8f, 5f);
            float fear = Smooth(1f, reaches, t);
            heartRate = 92f + 46f * fear;
            heartVolume = 0.4f + 0.35f * fear;
            tunnel = 0.22f * fear;
            unsteady = 1.3f + 0.6f * fear;
            // They talk to each other in what they have heard: the one at the door asks, and this one turns its head to it.
            if (about == StolenVoices.Phonetic)
            {
                if (At(reaches + 0.1f)) other.Mouth.Speak(Say(hello, told.hello, 0.42f, other.Shown && walking ? other.Head : door, 0.86f));
                if (At(reaches + 0.35f)) round = Round(one, one.Heed, door);
                one.Heed = Vector3.Lerp(one.Heed, round, Smooth(reaches + 0.4f, reaches + 0.8f, t));
            }
            Air(one, other, way, 1f);
        });

        // ---- the chair creaks. Its steps stop.
        // What little light there is on its teeth.
        var breathed = Lamp("Teeth", seat + Vector3.up * 0.28f + ahead * 0.18f + over * 0.12f, new Color(1f, 0.62f, 0.5f), 1.7f, 0f, OnlyThem);
        // What takes longer to be said is heard to its end before they look.
        float rises = -1f, more = there != null ? Mathf.Clamp(there.length / 0.94f - 2.0f, 0f, 2.4f) : 0f;
        yield return Shot(14f, (t, u) =>
        {
            SetOff();
            Second();
            if (At(0.75f)) Sound(OfficeAudio.Scrape(0), 0.16f, 1.7f);
            // It doesn't turn round. It has no need to.
            one.Haste = 1.6f;
            Brush(one);
            one.Pace = t < 0.8f && one.Along < furthest ? 0.55f : 0f;
            one.Heeding = Mathf.MoveTowards(one.Heeding, 0.15f, Time.deltaTime);
            one.Mouth.Open = one.Mouth.Snarl = 0.12f;
            one.Mouth.Taste = 0f;
            // It gets up beside the chair, off its hands, once it is there.
            if (rises < 0f && t > 0.4f && other.Along > waits - 0.03f) { rises = t; other.Act("Loom", 0.7f); }
            float r = rises < 0f ? -1f : t - rises;
            Shine(one.Head, 0.34f * (1f - Smooth(1.8f, 2.4f, r)));
            if (r < 2.1f) Follow(one.Head, 0.6f);
            heartRate = r < 0.9f ? 138f : 0f;
            if (r >= 1.9f && r - Time.deltaTime < 1.9f) other.Mouth.Speak(Say(there, told.there[which], 0.75f, seat + over * 0.3f, 0.94f, 0.05f));
            // It opens as it is turned to: the words have stopped, and it goes on opening.
            other.Mouth.Open = 0.10f + 0.72f * Smooth(2.3f + more, 3.6f + more, r);
            other.Mouth.Snarl = 0.3f + 0.7f * Smooth(2.1f + more, 3.2f + more, r);
            other.Bristle = 1f;
            other.Rear = 16f * Smooth(0f, 0.6f, r);
            other.Heed = eye + over * 0.04f;
            other.Heeding = 0.85f * Smooth(1.1f, 2.1f, r);
            breathed.intensity = 0.6f * Smooth(2.1f + more * 0.8f, 2.8f + more, r);
            // Round to it: there is only a mouth.
            if (r > 2.1f + more * 0.8f) Look(other.Head, 0.55f);
            tunnel = 0.22f;
            Air(one, other, way, 1f);
            if (r > 3.5f + more) Cut();
        });
        Sound(EndingAudio.Breath(true, 2), 0.5f, 1.6f);
        yield return Shot(0.40f, (t, u) =>
        {
            if (At(0f)) { other.Act("Strike", 0.05f); Write("", 0.01f); }
            // Wider than it has been, and then it is dark.
            other.Mouth.Open = t < 0.27f ? 1.15f : 0f;
            other.Mouth.Snarl = 1f;
            other.Heed = eye;
            other.Heeding = 1f;
            Look(other.Head, 0.12f);
            level = 1f - Smooth(0.26f, 0.34f, t);
            if (At(0.27f)) Sound(EndingAudio.Bite(), 1f);
        });

        // ---- what can still be heard.
        heartRate = breathRate = 0f;
        emergency.intensity = breathed.intensity = rim.intensity = sheen.intensity = 0f;
        NoAir();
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
        var infrared = Lamp("Infrared", lens, Color.white, 9f, 5.5f, Everything, Vector3.Lerp(way.In(0.4f) + Vector3.up * 0.9f, chair + Vector3.up * 0.4f, 0.35f), 92f, true);
        // By the door, flat to the ceiling on its hands and feet. Whoever comes in looks straight ahead.
        one.Stand(new Vector3(nest.x, ceilingY - 2.6f, nest.z), clings);
        one.Act("Ambush", 0f);
        one.Heeding = 0f;
        one.Bristle = 1f;
        one.Breath = 1.2f;
        one.Mouth.Open = 0.10f;
        one.Mouth.Snarl = one.Mouth.Taste = 0f;
        var own = Line("LineOperator", EndingVoice.Who.Operator, Anybody, 0.35f, true);
        // It gives off heat: in infrared it is the brightest thing in the room. What comes back up off the floor shows what
        // it holds on to, and throws its shadow there.
        var toLens = Vector3.ProjectOnPlane(lens - nest, Vector3.up).normalized;
        var warmth = Lamp("Warmth", Vector3.Lerp(nest, lens, 0.4f) - Vector3.up * 0.5f, Color.white, 5f, 3.6f, OnlyThem);
        var below = nest + toLens * 0.55f + Vector3.Cross(Vector3.up, toLens) * 0.35f + Vector3.down * 1.25f;
        var floorlight = Lamp("Off the floor", below, Color.white, 4.5f, 5f, Everything, nest + Vector3.up * 0.4f, 128f, true);
        // It hangs in the upper third of the picture, with the ceiling over it and the door and the chair under it.
        const float Wide = 60f;
        // Its head reaches out further than its feet do: the middle of the picture is half way from the one to the other.
        Vector3 To(float along) => (nest + clings * along + Vector3.up * 0.1f - lens).normalized;
        var sees = (To(1.4f) + To(-0.95f)).normalized;
        Camera00(lens, lens + Quaternion.AngleAxis(Wide * 0.21f, Vector3.Cross(Vector3.up, sees)) * sees, "CAM 00   CONTROL ROOM\nINFRARED   +00:40:12", Wide);
        yield return Shot(9.2f, (t, u) =>
        {
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.12f);
            if (At(1.7f)) one.Mouth.Speak(Say(own, told.own, 0.7f, null, 1f, 1.2f));
            if (At(4.1f)) Label("CAM 00   CONTROL ROOM\nINFRARED   +00:40:12\nVOICE MATCH:  OPERATOR ON DUTY");
            if (At(4.1f)) Sound(AnomalyAudio.Click(), 0.3f);
            // Somebody is coming to see. It creeps on to meet them, one limb at a time, and lets its head down.
            for (int i = 0; i < Creeps.Length; i++) if (At(Creeps[i])) Sound(nest, OfficeAudio.Step(1, i), 0.15f, 1.7f + 0.08f * i, 8f);
            one.Mouth.Open = 0.10f + 0.55f * Smooth(7.8f, 9f, t);
            one.Mouth.Snarl = Smooth(5.6f, 8.6f, t);
            foreach (float at in new[] { 6.0f, 6.55f, 7.1f, 7.62f, 8.1f, 8.6f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 9f)), 0.1f + (at - 6f) * 0.12f, 0.95f);
            if (about == StolenVoices.Cold || about == StolenVoices.Rays) Air(one, other, way, 0.5f);
            if (t > 8.95f) level = 0f;
        });
        NoAir();
        infrared.enabled = warmth.enabled = floorlight.enabled = false;
        Under(null, 0f);
    }

    /// <summary>When each of its hands and feet takes hold of the ceiling again (bake_939_motion.py: CREEPS).</summary>
    static readonly float[] Creeps = { 6.35f, 6.85f, 7.40f, 7.90f };

    /// <summary>
    /// Where it can cling to the ceiling by the door: a piece of it that is bare under each of its hands and feet, with
    /// nothing hung where its body is, and its head towards whoever comes in. facing: which way that is. lens: the place
    /// along the walls from which it is seen best, from the side and with nothing in front of it.
    /// </summary>
    Vector3 Overhead(Way way, out Vector3 facing, out Vector3 lens)
    {
        var across = Vector3.Cross(Vector3.up, way.inward);
        var places = new System.Collections.Generic.List<(float bad, Vector3 at, Vector3 goes)>();
        for (float m = 0.5f; m < 2.4f; m += 0.14f) for (float s = -1.4f; s < 1.41f; s += 0.14f) for (int i = -6; i <= 6; i++)
        {
            var at = way.In(m) + across * s;
            if (!office.Inside(new Vector2(at.x, at.z), 0.35f)) continue;
            var goes = Quaternion.AngleAxis(i * 15f, Vector3.up) * -way.inward;
            var side = Vector3.Cross(Vector3.up, goes);
            float bad = Vector3.Distance(at + goes * 0.8f, way.In(0.45f)) + Mathf.Abs(i) * 0.03f;
            at.y = ceilingY - 0.42f;
            // What it holds on to, from one hand's furthest reach to the other foot's, looked at from below all that hangs there; then the room that its body takes, and its neck.
            for (float along = -1.05f; along < 0.8f && bad < 4f; along += 0.36f) for (int k = -1; k <= 1; k++)
                if (!Physics.Raycast(at + goes * along + side * (k * 0.62f) - Vector3.up * 0.45f, Vector3.up, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - ceilingY) > 0.02f) bad += 0.9f;
            if (bad < 4f && Physics.CheckBox(at - goes * 0.12f, new Vector3(0.66f, 0.36f, 1.0f), Quaternion.LookRotation(goes), ~0, QueryTriggerInteraction.Ignore)) bad += 1.5f;
            // Its neck reaches 1.4 m out from the middle of it, and further down as it lets its head hang: all of that is in the room, and clear.
            var head = at + goes * 1.5f;
            if (!office.Inside(new Vector2(head.x, head.z), 0.12f)) continue;
            foreach (float low in new[] { 0.12f, 0.42f })
                if (bad < 4f && Physics.CheckCapsule(at + goes * 0.7f - Vector3.up * 0.22f, at + goes * 1.28f - Vector3.up * low, 0.2f, ~0, QueryTriggerInteraction.Ignore)) bad += 1.2f;
            if (bad < 4f) places.Add((bad, at, goes));
        }
        places.Sort((a, b) => a.bad.CompareTo(b.bad));
        if (places.Count == 0) places.Add((0f, new Vector3(0f, ceilingY - 0.42f, 0f) + way.In(1.1f), -way.inward));

        var middle = Vector2.zero;
        foreach (var p in office.Floor) middle += p / Mathf.Max(1, office.Floor.Length);
        var best = places[0].at;
        facing = places[0].goes;
        lens = Corner(best, seat) - Vector3.up * 0.42f;
        float least = float.MaxValue;
        var plan = office.Floor;
        for (int e = 0; e < plan.Length; e++) for (int part = 0; part < 4; part++)
        {
            var p = Vector2.Lerp(plan[e], plan[(e + 1) % plan.Length], part / 4f);
            var q = p + (middle - p).normalized * 0.36f;
            // From lower down than the others hang: what there is to see is up under the ceiling.
            var from = new Vector3(q.x, ceilingY - 0.64f, q.y);
            if (Physics.CheckSphere(from, 0.14f, ~0, QueryTriggerInteraction.Ignore)) continue;
            for (int n = 0; n < places.Count && places[n].bad < least; n++)
            {
                var (bad, at, goes) = places[n];
                var side = Vector3.Cross(Vector3.up, goes);
                var to = Vector3.ProjectOnPlane(at - from, Vector3.up);
                float away = Vector3.Dot(goes, to.normalized), near = to.magnitude;
                bad += Mathf.Abs(away) * 1.2f + Mathf.Max(0f, away) * 3.5f + Mathf.Abs(near - 2.6f) * 0.7f + (near < 1.9f ? 2f : 0f);
                // Where its head is as it opens its mouth at the end: in sight, and not right in front of the lens.
                var last = at + goes * 1.5f - Vector3.up * 0.36f - from;
                bad += Mathf.Max(0f, 1.35f - last.magnitude) * 3f;
                if (bad < least && Physics.SphereCast(from, 0.12f, last, out _, last.magnitude - 0.2f, ~0, QueryTriggerInteraction.Ignore)) bad += 1.8f;
                // Above all what it holds on with, up at the ceiling.
                var holds = Vector3.up * 0.34f;
                foreach (var of in new[] { goes * 1.0f - holds, goes * 0.45f, Vector3.zero, goes * -0.5f, goes * 0.45f + side * 0.6f + holds, goes * 0.22f - side * 0.55f + holds, goes * -1.0f + side * 0.5f + holds, goes * -0.7f - side * 0.5f + holds })
                {
                    var there = at + of - from;
                    if (bad < least && Physics.SphereCast(from, 0.07f, there, out _, there.magnitude - 0.12f, ~0, QueryTriggerInteraction.Ignore)) bad += 0.6f;
                }
                // Nothing large right beside the lens either.
                foreach (int turn in new[] { -38, -20, 20, 38 })
                    if (bad < least && Physics.Raycast(from, Quaternion.AngleAxis(turn, Vector3.up) * to - Vector3.up * 0.8f, 1.1f, ~0, QueryTriggerInteraction.Ignore)) bad += 0.35f;
                if (bad < least) (least, best, facing, lens) = (bad, at, goes, from);
            }
        }
        return best;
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

    /// <summary>How far along its line it can stand with its nose clear of what is at the end of it, and at most that far.</summary>
    static float Halts(Rail line, float nose, float most)
    {
        for (float back = 0f; back < 0.8f; back += 0.05f)
        {
            Vector3 neck = line.At(most - back + nose - 0.35f), tip = line.At(most - back + nose + 0.05f);
            bool free = true;
            // From where it smells at the floor to where it holds its head as it walks.
            for (float h = 0.45f; h < 1.2f && free; h += 0.2f) free = !Physics.CheckCapsule(neck + Vector3.up * h, tip + Vector3.up * h, 0.14f, ~0, QueryTriggerInteraction.Ignore);
            if (free) return most - back;
        }
        return most - 0.4f;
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
        MakeWay(Clear);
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

    /// <summary>Where it looks when it wants to look from one place to another: as far round to it as its head can go before something stands there.</summary>
    static Vector3 Round(EndingBeast who, Vector3 from, Vector3 to)
    {
        var neck = who.Bone("Neck1").position;
        neck.y = who.Head.y;
        Vector3 before = Vector3.ProjectOnPlane(from - neck, Vector3.up).normalized, after = Vector3.ProjectOnPlane(to - neck, Vector3.up);
        float all = Vector3.SignedAngle(before, after, Vector3.up), turned = 0f;
        for (float a = 0f; a < Mathf.Abs(all); a += 6f)
        {
            var way = Quaternion.AngleAxis(Mathf.Sign(all) * a, Vector3.up) * before;
            if (Physics.CheckCapsule(neck + way * 0.4f, neck + way * 1.2f, 0.22f, ~0, QueryTriggerInteraction.Ignore)) return Aim(turned - 16f);
            turned = a;
        }
        return to;

        Vector3 Aim(float a) => neck + Quaternion.AngleAxis(Mathf.Sign(all) * Mathf.Max(0f, a), Vector3.up) * before * after.magnitude;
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
        rim = Lamp("Rim", way.In(0.05f) + Vector3.up * 2.0f, Behind, 5.5f, 0f, OnlyThem);
        sheen = Lamp("Sheen", seat + Vector3.up * 0.75f + ahead * 0.5f, new Color(0.62f, 0.72f, 0.80f), 3.2f, 0f, OnlyThem);
        emergency = Lamp("Emergency", way.hall - way.inward * 0.35f + Vector3.up * 2.2f, Warning, 6.5f, 0f, Everything, null, 60f, true);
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
