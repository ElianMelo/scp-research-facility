using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCP-939 out of the radiological chamber: the after-image. It shuns bright light, so its file says, and the desk has the brightest
/// there is. The operator has their hand on BURST when it comes at them, and the light catches it up on its hind legs, an arm's length
/// off, with everything open. That is the last thing that they see properly, and it is all that they see from then on: it is printed on
/// them and goes wherever they look. The light has cost it a cry, and nothing more. It is in the room, low and quick, black against
/// whatever is left; it opens their face in passing, and asks for the light to be put out while it does. A second burst, with what
/// is left in the capacitors, only shows how near it is. Then they are on the floor, and it takes its time. Sight comes back from the
/// edges; the print moves on with the eyes, and one of the two shapes doesn't. What stays when everything else is gone is the print.
/// In the chamber, afterwards, one of them sleeps in the warmth of the lamp, and the other one is still eating.
/// (Game additions: how long they are blind, that it comes on through a burst, that it cuts before it bites, that it takes what it has
/// killed back to the beam, and its light: what went into it comes out again.)
/// </summary>
public sealed partial class Ending939
{
    IEnumerator AfterImage()
    {
        int which = Random.Range(0, told.there.Length);
        var hello = Line("LineHello", EndingVoice.Who.Stolen, Hello, 0.4f);
        var please = Line("LinePlease", EndingVoice.Who.Stolen, Please, 0.35f);
        var there = Line("LineThere", EndingVoice.Who.Stolen, There, 0.05f, false, which);
        var own = Line("LineOperator", EndingVoice.Who.Operator, Anybody, 0.35f, true);
        var way = AnyWay();
        var one = EndingBeast.Make(stage, Everything);
        var other = EndingBeast.Make(stage, Everything);
        if (one == null || other == null) yield break;
        one.Stepped += (at, hand) => Step(at, hand ? 0.46f : 0.34f);
        other.Stepped += (at, hand) => Step(at, hand ? 0.34f : 0.24f);
        one.Loosens = other.Loosens = 0.2f;
        bool calm = GameSettings.CalmLights.On;
        var right = Vector3.Cross(Vector3.up, ahead);
        yield return Black(0.1f);
        Loose(false);
        var round = Route(way, out float side);
        Loose(true);
        MakeWay(round, round, way.frame);
        var up = seat + ahead * 0.22f + Vector3.up * 0.13f;
        var toDoor = Vector3.ProjectOnPlane(way.frame - up, Vector3.up).normalized;
        var (spot, eyeOf, toLens, _) = Chamber();
        var cap = BurstSwitch(out var press, up);
        // The chair has been pushed back, out of the way of them.
        if (legs != null) legs.LeaveChair(true, seat + ahead * 0.35f - right * (side * 0.62f), side * 70f);
        Lamps(way);
        emergency.color = new Color(1f, 0.80f, 0.56f);
        emergency.shadows = LightShadows.Soft;
        // The beam's own colour: in at the door behind whoever stands there, and back off the steel walls into its face.
        var hue = experiment is RadiologicalExperiment rays ? rays.BeamColor : new Color(0.7f, 0.8f, 1f);
        var flash = Lamp("Burst", way.In(-1.35f) + Vector3.up * 1.35f, Color.Lerp(Color.white, hue, 0.18f), 14f, 0f, Everything, way.In(1f) + Vector3.up * 1.2f, 150f, true);
        var back = Lamp("Burst, off the walls", up, Color.Lerp(Color.white, hue, 0.10f), 12f, 0f, OnlyThem, up + toDoor, 150f);
        // What there is of light behind them, for as long as nothing else can be told apart.
        var dim = Lamp("Behind them", way.In(0.3f) + Vector3.up * 2.0f, new Color(1f, 0.72f, 0.5f), 6f, 0f, Room | Halls);
        void Lit(float strength, bool near)
        {
            var from = near ? one.Head : one.Chest;
            var to = Vector3.ProjectOnPlane(eye - from, Vector3.up).normalized;
            // From under the eyes and behind them, a little to one side: as much of it on the hands as on the chest, and shadows in it.
            back.transform.position = eye + Vector3.Cross(Vector3.up, to) * (near ? 0.8f : -1.2f) + Vector3.up * (near ? 0.3f : -0.2f) - to * (near ? 1.0f : 1.3f);
            back.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(one.Head, one.Chest, 0.3f) - back.transform.position);
            back.intensity = strength;
        }

        // ---- something is in the door, low, and feels the air for them.
        float wall = round.Nearest(way.frame);
        float From(float near, float past)
        {
            for (float m = past; m < round.Length; m += 0.04f) if (Vector3.ProjectOnPlane(round.At(m) - up, Vector3.up).magnitude < near) return m;
            return past + 0.6f;
        }
        // Where it gets up, and where it stands the second time.
        const float Far = 1.36f, Near = 1.10f;
        float stop = From(Far, wall), close = From(Near, wall), waits = Mathf.Min(wall - 0.15f, stop - 0.9f);
        one.Follow(round, waits - 0.8f, 0.1f);
        one.Bristle = 0f;
        one.Rear = -8f;
        eye = up;
        LookNow(way.frame + Vector3.up * 0.95f);
        yield return Black(1.6f, t => { if (At(0f)) { World(0.3f, 4f); one.Pace = 0f; } if (At(0.5f)) Step(way.frame, 0.4f); if (At(1.05f)) Step(way.frame, 0.4f); });
        const float Reaches = 2.5f, Whines = 4.3f;
        float rose = -1f, fired = -1f;
        yield return Shot(14f, (t, u) =>
        {
            level = Smooth(0f, 0.5f, t);
            RoomLight = 0.24f;
            ScreenLight = 0.7f;
            emergency.intensity = 2.2f;
            rim.intensity = 1.6f;
            eye = up;
            breathRate = t < Whines ? 26f : 0f;
            breathVolume = 0.24f;
            heartRate = 104f + 40f * Smooth(1f, Whines, t);
            heartVolume = 0.42f;
            unsteady = 1.2f;
            bool comes = t > Whines + 0.12f;
            Shine(one.Head, comes ? 0.62f : 0.42f * Smooth(0.5f, 2f, t));
            // Quietly, as far as the door. Then the capacitors begin to whine, and it knows where they are.
            one.Haste = comes ? 7f : 0.9f;
            one.Pace = rose >= 0f ? Slowing(one, stop, 1.6f) : comes ? 2.7f : Slowing(one, waits, 0.55f);
            one.Bristle = t > Whines ? 1f : 0f;
            one.Rear = comes ? 6f : -8f;
            one.Heed = Vector3.Lerp(Before(one, way.inward, Mathf.Sin(t * 1.7f) * 0.8f, 0.55f), eye, Smooth(Whines, Whines + 0.2f, t));
            // Once it is up it has them before it, and nothing to turn its head for.
            one.Heeding = rose >= 0f ? 0f : Mathf.Lerp(0.5f, 0.85f, Smooth(Whines, Whines + 0.2f, t));
            one.Mouth.Open = 0.10f + 0.75f * Smooth(Whines, Whines + 0.5f, t);
            one.Mouth.Snarl = 0.15f + 0.85f * Smooth(Whines, Whines + 0.3f, t);
            one.Mouth.Taste = comes ? 0f : Smooth(0.8f, 1.6f, t);
            if (rose < 0f && comes && one.Along > stop - 0.30f)
            {
                rose = t;
                one.Faces = Vector3.ProjectOnPlane(up - round.At(stop), Vector3.up);
                one.Act("Rampant", 0.16f, 0.14f, 1.15f);
                Sound(one.Head, AnomalyAudio.Snarl(1), 0.75f, 0.92f, 16f);
            }
            if (fired < 0f && rose >= 0f && t > rose + 0.67f)
            {
                fired = t;
                // As the light takes it: full in the face, whatever the bend in its way was.
                var at = up + toDoor * Far;
                one.Stand(new Vector3(at.x, floorY, at.z), -toDoor);
                one.Act("Rampant", 0f, 0.92f, 0f);
            }
            // Up to the switch, and back to the door: whoever presses it wants to see it go.
            float to = Smooth(Reaches + 0.2f, Reaches + 0.9f, t) * (1f - Smooth(Whines - 0.35f, Whines + 0.15f, t));
            Look(to > 0.5f ? cap : rose >= 0f ? Vector3.Lerp(one.Head, one.Chest, 0.3f) : Vector3.Lerp(way.frame + Vector3.up * 0.9f, one.Head, 0.7f), comes ? 0.4f : 0.75f);
            if (hands != null)
            {
                hands.Points = 1f;
                hands.Tremble = 0.8f;
                hands.Shown = t > Reaches - 0.3f && t < Whines + 0.12f;
                float on = Goes(Whines - 0.55f, Whines - 0.1f, t);
                var fingers = (Vector3.ProjectOnPlane(cap - (up + right * 0.18f + Vector3.down * 0.31f), right).normalized * 0.9f - press * 0.35f).normalized;
                var over = Vector3.ProjectOnPlane(-ahead + Vector3.up * 0.3f, fingers).normalized;
                hands.Given = (hands.ToTouch(cap + press * Mathf.Lerp(0.07f, 0.002f, on) + Vector3.down * 0.05f * (1f - on), press), fingers, over);
            }
            if (At(Whines - 0.1f)) { Sound(cap, OfficeAudio.Latch(), 0.6f); if (burst != null) burst.Grab(null, default); }
            // The capacitors, from down the hall.
            if (At(Whines)) Sound(way.hall, AnomalyAudio.Hum(), 0.5f, 1.9f, 14f);
            RoomLight = 0.24f - 0.14f * Smooth(Whines, Whines + 1.6f, t);
            // For one moment there is nothing else.
            bool gone = fired >= 0f;
            flash.intensity = gone ? 60f : 0f;
            Lit(gone ? 110f : 0f, false);
            // With calm lights the eyes get less of it. What is printed on them doesn't change.
            level = gone && calm ? 0.35f : 1f;
            if (gone && t > fired + 0.05f) Cut();
        });
        if (burst != null) burst.Release();
        // The picture of that moment, before there is nothing but white.
        yield return null;
        Print();
        age = 0f;

        // ---- it was on its way already.
        var from_ = one.Head;
        yield return Shot(2.3f, (t, u) =>
        {
            if (At(0f))
            {
                World(0f, 30f); breathRate = 0f; heartRate = 0f;
                Sound(EndingAudio.Ring(), 0.42f);
                var cry = SoundBank.Take("Hurt939", 0);
                if (cry != null) Sound(from_, cry, 0.66f, 0.95f, 16f);
                Muffle(0.35f);
            }
            if (At(0.16f)) { Claw(0.16f, 0.06f, -128f, 1.05f, 0.9f); Blow(6f, 24f * side, 14f * side); Sound(EndingAudio.Wet(0), 0.8f, 1.1f); Sound(OfficeAudio.Scrape(2), 0.5f, 1.8f); }
            if (At(0.42f)) Sound(up - toDoor * 0.2f + Vector3.down * 0.4f, AnomalyAudio.Bang(2), 0.55f, 0.9f, 12f);
            for (int i = 0; i < 6; i++) if (At(0.7f + i * 0.14f)) Sound(way.In(0.5f + i * 0.25f), OfficeAudio.Step(1, i), 0.55f, 1.15f, 9f);
            float bright = calm ? 0.36f * Smooth(0f, 0.25f, t) : 1f;
            level = 1f;
            white = bright * (1f - Smooth(0.10f, calm ? 2.0f : 1.15f, t));
            blind = 1f;
            after = 0.95f * Smooth(0.25f, 1.1f, t);
            blood = 0.10f * Smooth(0.2f, 1.6f, t);
            flash.intensity = Mathf.Max(0f, 60f * (1f - t * 6f));
            back.intensity = 0f;
            if (t > 0.3f) one.Shown = false;
            if (hands != null && t > 0.25f) hands.Shown = false;
            emergency.intensity = rim.intensity = sheen.intensity = 0f;
        });

        // ---- they can see one thing. It is wherever they look, and it is not there. What is there goes past behind it.
        var turned = new List<Vector3>();
        for (float m = round.Length - 0.1f; m > wall - 1.2f; m -= 0.1f) turned.Add(round.At(m));
        var homeward = new Rail(Thinned(turned, 5));
        LitBy(one, OnlyThem);
        LitBy(other, OnlyThem);
        var far = round.At(round.Length - 0.3f) + Vector3.up * 0.9f;
        var gate = way.In(0.4f) + Vector3.up * 0.9f;
        const float Says = 1.9f, Cuts = 3.75f, Gropes = 4.7f, Clicks = 5.75f, Fires = 6.35f, Falls = Fires + 1.05f;
        float begs = Falls + 1.9f, pleads = please != null ? please.length : 4.4f, pulls = begs + 1.5f, over = begs + pleads + 0.5f;
        // Down against the desk, and then no longer up against anything.
        var slumped = new Vector3(seat.x, floorY + 0.60f, seat.z) + toDoor * 0.02f;
        Vector3 lies = slumped + toDoor * 0.34f - Vector3.up * 0.26f;
        // Counted in frames and not in time, or one that takes long would leave them nothing to be printed.
        int lit = 0;
        // That moment of its act at which its mouth is as wide open and as low as it gets, and both its arms are up.
        const float Caught = 0.515f;
        one.Rear = 0f;
        yield return Shot(over, (t, u) =>
        {
            RoomLight = 0.62f;
            ScreenLight = 0.45f;
            dim.intensity = 9f;
            Muffle(0.35f * (1f - Smooth(0f, 3f, t)));
            through = 1.8f * Smooth(0.3f, 1.8f, t);
            blind = 1f - 0.10f * u;
            if (lit < 4) { after = 0.95f - 0.30f * Smooth(0f, Fires, t); age = 0.05f + 0.35f * Smooth(0f, Fires, t); }
            else { after = 0.95f - 0.25f * Smooth(Fires, over, t); age = 0.02f + 0.30f * Smooth(Fires, over, t); }
            blood = 0.10f + 0.12f * Smooth(Cuts, Cuts + 1.5f, t) + 0.16f * Smooth(Fires, over, t);
            breathRate = t > 0.6f ? 34f : 0f;
            breathVolume = 0.30f;
            heartRate = 128f;
            heartVolume = 0.42f;
            unsteady = 1.7f;

            // ---- the one that has cut them: past them, round behind them, and past them again.
            if (At(0.05f)) { one.Follow(round, wall + 0.1f); one.Shown = true; one.Bristle = 1f; one.Haste = 5f; one.Heeding = 0.6f; }
            if (At(2.55f)) one.Follow(homeward, 0.4f);
            if (t < Gropes + 0.4f) one.Pace = one.Rail == round ? 1.9f : 1.8f;
            one.Heed = eye;
            one.Mouth.Open = 0.5f;
            one.Mouth.Snarl = 1f;
            // And another one, that talks.
            if (At(0.05f)) { other.Follow(round, wall - 0.5f); other.Shown = true; other.Bristle = 1f; }
            other.Haste = 2f;
            other.Heed = eye;
            other.Heeding = 0.6f;
            other.Mouth.Open = 0.2f;
            if (At(Says)) Say(hello, told.hello, 0.85f, gate);

            // In passing, from the side that they have turned away from.
            if (At(Cuts)) { Sound(one.Head, AnomalyAudio.Snarl(3), 0.6f, 1.05f, 14f); Sound(EndingAudio.Wet(1), 0.8f, 1.05f); Sound(OfficeAudio.Scrape(1), 0.4f, 1.9f); Claw(-0.30f, -0.10f, 28f, 0.95f, 0.85f); Blow(4f, -26f * side, -16f * side); }

            // ---- once more, with what there is left in it.
            if (At(Gropes)) Sound(cap, OfficeAudio.Knock(1), 0.35f, 1.4f, 6f);
            if (At(Gropes + 0.5f)) Sound(cap, OfficeAudio.Knock(2), 0.35f, 1.5f, 6f);
            if (At(Clicks)) { Sound(cap, OfficeAudio.Latch(), 0.6f); if (burst != null) burst.Grab(null, default); Sound(way.hall, AnomalyAudio.Hum(), 0.35f, 1.5f, 14f); }
            if (At(Gropes + 0.45f))
            {
                // While they feel for the switch it gets up in front of them, square to them, whatever way it came: that is what stays.
                // Nothing turns its head in this: how it is held is the act's own, and the same every time.
                var at = up + toDoor * Near;
                one.Stand(new Vector3(at.x, floorY, at.z), -toDoor);
                one.Act("Rampant", 0f, 0.05f, (Caught - 0.05f) / (Fires - Gropes - 0.45f));
            }
            if (t >= Fires && lit < 5) lit++;
            if (lit == 1) one.Act("Rampant", 0f, Caught, 0f);
            if (t > Gropes && lit < 4) one.Heeding = 0f;
            else if (lit == 4) { one.Act("Maul", 0.18f, 0.08f, 1f); one.Heeding = 0.6f; }
            // Only the one of them is printed.
            other.Shown = lit is 0 or > 4;
            bool lights = lit is > 0 and < 4;
            if (lit == 4) { Print(); if (burst != null) burst.Release(); }
            Lit(lights ? 60f : 0f, true);
            level = lights && calm ? 0.35f : 1f;
            flash.intensity = lights ? 20f : 0f;
            white = t < Fires ? 0f : (calm ? 0.25f : 0.7f) * (1f - Smooth(0f, calm ? 1.2f : 0.5f, t - Fires)) * (lit < 4 ? 0f : 1f);
            if (At(Fires + 0.26f)) { Claw(0.05f, 0.05f, -52f, 1.25f, 1.1f); Blow(12f, 22f * side, 18f * side); Sound(EndingAudio.Wet(2), 0.95f, 0.95f); Sound(AnomalyAudio.Thud(1), 0.7f); }
            if (At(Falls)) { Claw(-0.12f, 0.12f, -130f, 1.2f, 1.1f); Blow(14f, -26f * side, -20f * side); Sound(EndingAudio.Wet(0), 0.95f, 0.9f); Sound(EndingAudio.Crack(0), 0.5f, 1.1f); }
            if (At(Falls + 0.55f)) Sound(EndingAudio.Fall(), 0.8f);

            // ---- on the floor. It takes hold of a leg.
            float down = Smooth(Falls, Falls + 0.62f, t) ;
            float drawn = Goes(pulls, pulls + 0.5f, t) * 0.5f + Goes(pulls + 1.7f, pulls + 2.3f, t) * 0.5f;
            eye = Vector3.Lerp(Vector3.Lerp(up, slumped, down * down), lies, drawn);
            foreach (float at in new[] { 0f, 1.7f }) if (At(pulls + at)) { Sound(OfficeAudio.Scrape(1), 0.6f, 0.8f); Sound(EndingAudio.Wet(1), 0.6f, 0.85f); Blow(-9f, 6f * side, 5f); }
            if (At(pulls + 1.75f)) { Claw(0.34f, -0.36f, 160f, 0.55f, 0.8f); Sound(EndingAudio.Crack(1), 0.55f); }
            if (At(begs)) Say(please, told.please, 0.9f, one.Head);
            // Over them, from one side to the other.
            if (At(begs - 0.3f)) { one.Act("Stalk", 0.7f); one.Faces = Vector3.zero; }
            if (t > begs) { one.Haste = 1.6f; one.Pace = 0.55f * Mathf.Sin((t - begs) * 1.25f); }
            if (At(begs + 0.4f)) other.Follow(homeward, homeward.Length - 1.4f);
            other.Pace = t > begs + 0.4f ? 0f : other.Along < wall + 0.2f ? 0.5f : 0f;

            // They turn to wherever it was a moment ago.
            Vector3 to = t < 1.2f ? gate : t < 2.7f ? Vector3.Lerp(gate, far, 0.45f) : t < Cuts + 0.3f ? gate : t < Gropes + 0.2f ? Vector3.Lerp(gate, far, 0.6f) : t < Clicks + 0.1f ? Vector3.Lerp(cap, gate, 0.35f) : t < begs ? one.Head : Vector3.Lerp(one.Chest, one.Head, 0.5f);
            if (lit is > 0 and < 4) LookNow(Vector3.Lerp(one.Chest, one.Head, 0.86f));
            else Look(to, t > Fires ? 0.6f : 0.75f);
            Roll(9f * side * down, 0.8f);
            Air(one, other, way, Smooth(2f, 5f, t));
        });

        // ---- the edges come back. In the middle there is still only the print, and what is behind it.
        LitBy(one, Everything);
        LitBy(other, Everything);
        dim.intensity = 0f;
        through = 0f;
        var stands = round.At(close);
        var facing = Vector3.ProjectOnPlane(lies - stands, Vector3.up);
        // A step further off than it was, or round them a little, or not so far, if there is a wall at its back: up on its hind legs
        // its body is behind the place where it stands.
        float near = facing.magnitude, further = 0.72f;
        var straight = facing.normalized;
        for (int i = 0; i < 39; i++)
        {
            int k = i % 13;
            float more = 0.72f - 0.2f * (i / 13);
            var from = Quaternion.AngleAxis((k + 1) / 2 * (k % 2 == 0 ? 10f : -10f), Vector3.up) * straight;
            var at = lies - from * (near + more);
            at.y = floorY;
            if (Physics.CheckCapsule(at + Vector3.up * 0.6f - from * 0.36f, at + Vector3.up * 1.5f - from * 0.36f, 0.27f, ~0, QueryTriggerInteraction.Ignore)) continue;
            (facing, further) = (from * near, more);
            stands = at + from * more;
            break;
        }
        one.Rear = 0f;
        one.Stand(stands - facing.normalized * further, facing);
        one.Act("Rampant", 0f, 0.05f, 0f);
        one.Bristle = 1f;
        other.Shown = false;
        var off = Vector3.Cross(Vector3.up, facing.normalized) * -side;
        var mid = stands + Vector3.up * 0.95f;
        const float Finds = 3.4f, Leaves = 4.6f;
        float says = Leaves + 1.7f, ends = says + (there != null ? there.length / 0.95f - 0.35f : 1.4f);
        var ear = lies - facing.normalized * 0.05f - off * 0.34f;
        eye = lies;
        LookNow(mid - off * 0.2f);
        yield return Shot(ends + 0.62f, (t, u) =>
        {
            RoomLight = 0.17f;
            ScreenLight = 0.4f;
            eye = lies;
            blind = 0.62f - 0.42f * Smooth(0f, Leaves, t);
            // It pales as they see again, so that what stands behind it is told apart from it.
            after = 0.70f - 0.42f * Smooth(0.2f, Leaves, t);
            age = 0.34f + 0.26f * u;
            blood = 0.38f - 0.12f * Smooth(0f, 2f, t);
            roll = Mathf.Lerp(9f, 4f, Smooth(Leaves, says, t)) * side;
            emergency.intensity = 1.9f * Smooth(0.4f, 3f, t);
            rim.intensity = 1.1f * Smooth(1f, 4f, t);
            Shine(one.Head, 0.30f * Smooth(Finds, Leaves + 0.8f, t));
            Look(t < 1.0f ? mid - off * 0.2f : t < Finds - 1.0f ? mid - off * 1.2f : t < Leaves ? mid : t < says + 0.2f ? mid + off * 0.75f : Vector3.Lerp(one.Head, one.Chest, 0.25f), t < Leaves ? 1.2f : t < says + 0.2f ? 1.4f : 0.7f);
            // Without a sound it has got up behind it.
            one.Tempo = t < Finds ? 0f : 0.42f;
            one.Heed = eye;
            one.Heeding = 0.5f * Smooth(Leaves, says, t);
            one.Mouth.Open = 0.2f + 0.6f * Smooth(Leaves, says, t);
            one.Mouth.Snarl = 0.5f + 0.5f * Smooth(Leaves, says, t);
            breathRate = t < Leaves + 0.8f ? Mathf.Lerp(34f, 22f, u) : 0f;
            breathVolume = 0.24f;
            if (At(0.5f)) Sound(EndingAudio.Swallow(), 0.35f);
            heartRate = 96f + 40f * Smooth(Leaves, says, t);
            heartVolume = 0.5f;
            tunnel = 0.10f * Smooth(Leaves, says, t);
            // Not from it. From right beside them.
            if (At(says)) Say(there, told.there[which], 0.95f, ear, 0.95f, 0.05f);
            Air(one, other, way, 0.18f);
            // It comes over them, and there is nothing else to look at any more.
            if (At(ends)) { one.Act("Maul", 0.12f, 0.02f, 1.1f); Sound(one.Head, AnomalyAudio.Snarl(4), 0.7f, 0.9f, 14f); }
            if (t > ends) one.Tempo = 1.1f;
            if (At(ends + 0.30f)) { Claw(0f, 0.02f, -60f, 1.5f, 1.4f); Blow(16f, 20f * side, 20f * side); Sound(EndingAudio.Wet(2), 1f, 0.9f); }
            if (t > ends + 0.56f) lids = 1f;
        });

        // ---- the world goes. What they saw last doesn't, for as long as there is a heart to keep it.
        NoAir();
        one.Shown = other.Shown = false;
        emergency.intensity = rim.intensity = sheen.intensity = 0f;
        float kept = age;
        yield return Shot(6.4f, (t, u) =>
        {
            lids = 1f;
            blind = tunnel = 0f;
            unsteady = 0f;
            RoomLight = ScreenLight = 0f;
            if (At(0f)) { breathRate = heartRate = 0f; Sound(EndingAudio.Bite(), 1f); Heal(); blood = 0f; }
            if (At(0.5f)) Muffle(0.75f);
            if (At(0.9f)) Sound(OfficeAudio.Scrape(1), 0.5f, 0.6f, -0.2f);
            if (At(1.9f)) Sound(EndingAudio.Wet(1), 0.5f, 0.7f);
            if (At(3.1f)) Sound(OfficeAudio.Scrape(2), 0.4f, 0.55f, -0.5f);
            foreach (float at in new[] { 1.5f, 2.35f, 3.4f, 4.75f }) if (At(at)) Beat(0.5f - 0.08f * at, 0.9f);
            age = Mathf.Lerp(kept, 1f, Smooth(0f, 5f, t));
            after = 0.85f * (1f - Smooth(1.5f, 5.6f, t));
        });
        yield return Black(0.8f);

        // ---- the chamber, as its camera has it. They went back by themselves, and not with nothing.
        Muffle(0f);
        var across = Vector3.Cross(Vector3.up, toLens);
        // What it has there lies across the picture, and it stands over it, side on.
        var prey = spot + toLens * 0.70f + across * 0.55f;
        Pool(prey + across * 0.1f, across, 1.5f);
        Smear(prey + across * 0.5f, prey + across * 3.4f + toLens * 0.7f, 0.75f);
        var eaten = CuredVisit.Current != null ? CuredVisit.Current.Another(1, stage, Everything, 0, 1) : null;
        if (eaten != null)
        {
            eaten.transform.SetPositionAndRotation(prey + across * 0.85f, Quaternion.LookRotation(across));
            eaten.Visible = true;
            eaten.Stand();
            eaten.Lie();
        }
        one.Stand(spot - toLens * 1.15f + across * 0.9f, -across + toLens * 0.3f);
        TakeAway(spot - toLens * 1.15f + across * 0.2f, 1.3f, "TrayCart");
        one.Act("Sleeping", 0f);
        (one.Bristle, one.Heeding, one.Rear, one.Tilt, one.Shiver, one.Breath) = (0f, 0f, 0f, 0f, 0f, 2.6f);
        (one.Mouth.Open, one.Mouth.Snarl, one.Mouth.Taste) = (0.08f, 0f, 0f);
        other.Stand(prey - across * 1.15f, across + toLens * 0.12f);
        other.Act("Feed", 0f, 0.2f);
        (other.Bristle, other.Heeding, other.Rear, other.Tilt, other.Shiver) = (0f, 0f, 0f, 0f, 0f);
        (other.Mouth.Open, other.Mouth.Snarl, other.Mouth.Taste) = (0f, 0.6f, 0f);
        // Not over it but a little behind: what is wet doesn't throw it back at the camera then.
        var lamp = Lamp("Heat lamp", spot + Vector3.up * 2.35f + toLens * 0.5f - across * 0.5f, Color.white, 5.5f, 9f, Everything, prey - across * 0.4f, 92f, true);
        var bounced = Lamp("Off the floor", Vector3.Lerp(spot, eyeOf, 0.5f) + Vector3.down * 0.5f, Color.white, 5f, 1.3f, OnlyThem);
        Camera00(eyeOf, prey - across * 0.35f + Vector3.up * 0.35f, "CAM 01   TEST CHAMBER\nINFRARED   +00:40:12", 46f);
        yield return Shot(11.4f, (t, u) =>
        {
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.12f);
            foreach (var (at, n) in new[] { (0.9f, 0), (1.7f, 1), (4.1f, 2) }) if (At(at)) { Sound(EndingAudio.Wet(n), 0.32f, 0.85f); if (n == 1) Sound(EndingAudio.Crack(1), 0.25f, 0.9f); }
            // It stops, and lifts its head to the lamp.
            float lifts = Smooth(5.0f, 6.2f, t);
            other.Tempo = 1f - Smooth(4.6f, 5.1f, t);
            other.Rear = 74f * lifts;
            other.Bristle = lifts;
            other.Heed = lamp.transform.position;
            other.Heeding = 0.8f * lifts;
            other.Mouth.Open = 0.10f * lifts;
            other.Mouth.Snarl = 0.6f * (1f - lifts);
            if (At(6.4f)) other.Mouth.Speak(Say(own, told.own, 0.75f, null, 1f, 1.2f));
            if (At(8.1f)) { Label("CAM 01   TEST CHAMBER\nINFRARED   +00:40:12\nVOICE MATCH:  OPERATOR ON DUTY"); Sound(AnomalyAudio.Click(), 0.3f); }
            other.Tilt = 16f * Smooth(8.3f, 8.6f, t);
            // Whoever watches this puts it out.
            float lit = t < 10.2f ? 1f : 0f;
            if (At(10.2f)) Sound(OfficeAudio.Switch(), 0.4f);
            lamp.intensity = 9f * lit;
            bounced.intensity = 1.3f * lit;
            if (t > 10.25f) level = 0f;
        });
        lamp.enabled = bounced.enabled = false;
        one.Shown = other.Shown = false;
        if (eaten != null) eaten.Visible = false;
    }

    PushButton burst;

    /// <summary>The switch over the desk, and the way that it faces.</summary>
    Vector3 BurstSwitch(out Vector3 outward, Vector3 from)
    {
        foreach (var b in FindObjectsByType<PushButton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (b.name == "BurstCap") burst = b;
        if (burst != null)
        {
            outward = burst.Outward(from);
            return burst.HandPoint;
        }
        // Not fitted yet, or another desk: what they press then is up there all the same.
        outward = (-ahead * 0.8f - Vector3.up * 0.3f).normalized;
        return seat + ahead * 0.62f + Vector3.up * 0.6f + Vector3.Cross(Vector3.up, ahead) * 0.32f;
    }

    /// <summary>One point in so many, and the last.</summary>
    static Vector3[] Thinned(List<Vector3> all, int every)
    {
        var some = new List<Vector3>();
        for (int i = 0; i < all.Count; i += every) some.Add(all[i]);
        if ((all.Count - 1) % every != 0) some.Add(all[all.Count - 1]);
        return some.ToArray();
    }

    /// <summary>Which lamps fall on it.</summary>
    static void LitBy(EndingBeast it, uint layers)
    {
        foreach (var r in it.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = layers;
    }
}
