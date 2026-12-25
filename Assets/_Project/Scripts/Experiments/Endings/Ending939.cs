using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-939, "With Many Voices". It has no eyes, it hunts in a pack, and it calls people to it in the voices of those it
/// has already taken. So: the power goes, and somebody at the dark door asks to be let in. The same words come again,
/// the very same, nearer, and it is not a person that comes in with them. It is blind; the operator holds their breath
/// and it goes by. It was never alone. It takes one bite, from the side nobody was watching, and afterwards it stands in
/// the door and calls down the hall in the operator's own voice.
/// (Game additions: the red emergency lamp, that a held breath is enough to be passed over, and the door's voice lock.)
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
        var one = Actor();
        var other = Actor();
        yield return Black(1.3f);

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

        // ---- somebody at the door.
        yield return Shot(5.2f, (t, u) =>
        {
            if (At(0.25f)) Say(hello, "Hello?   Who is there?", 0.62f, way.hall + Vector3.up);
            if (t > 0.7f) Look(door, 1.1f);
            Zoom(BaseFov - 9f * Smooth(1.5f, 5f, t), 1f);
        });
        // Nobody is in it, for a while. Then what the voice comes out of.
        float pace = 0.62f;
        one.Stand(way.hall - way.inward * 0.9f, way.inward);
        yield return Shot(7.4f, (t, u) =>
        {
            Look(t < 2.6f ? door : Vector3.Lerp(door, one.Head, 0.75f), 0.9f);
            if (At(0.5f)) Say(please, "Please.   They took the others.   Let me in.", 0.66f, way.hall + Vector3.up * 0.9f);
            if (At(1.6f)) one.Act("Walking");
            if (t < 1.6f) return;
            one.Walk(way.In(0.55f), "Walking", pace);
            rim.intensity = 2.4f * Smooth(1.6f, 4f, t);
            sheen.intensity = 0.5f * Smooth(4f, 7f, t);
            Step(ref stepped, one, 0.42f);
            // The jaw hangs open. The words don't move it.
            one.Jaw(24f);
            one.Watch(one.At + one.Forward * 2f + Vector3.up * 0.8f, 0.4f);
            if (At(4.2f)) { breathRate = 0f; Sound(EndingAudio.Breath(true, 1), 0.4f, 1.15f); heartRate = 92f; heartVolume = 0.4f; }
        });

        // ---- it goes by, close, saying the same thing again.
        var past = Floor(seat - toDoor * 1.15f - ahead * 0.85f);
        var near = Floor(seat - ahead * 0.95f + toDoor * 0.35f);
        bool turned = false;
        yield return Shot(6.6f, (t, u) =>
        {
            Look(one.Head, 0.55f);
            sheen.intensity = 0.5f + 0.4f * Smooth(0.5f, 3f, t);
            Zoom(BaseFov + 2f, 1.2f);
            if (At(0.35f)) Say(please, "Please.   They took the others.   Let me in.", 0.85f, one.Head, 0.86f);
            if (!turned) turned = one.Walk(near, "Walking", pace * 1.05f, 95f) || (one.At - near).magnitude < 0.25f;
            else one.Walk(past, "Walking", pace, 95f);
            Step(ref stepped, one, 0.6f);
            one.Jaw(24f + 5f * Mathf.Sin(t * 1.7f));
            // Its head goes from side to side, feeling for warmth, and once it stops on the operator.
            float hold = Smooth(2.6f, 3.2f, t) * (1f - Smooth(4.4f, 5f, t));
            var sweep = one.At + one.Forward * 2f + Vector3.Cross(Vector3.up, one.Forward) * (Mathf.Sin(t * 1.9f) * 1.3f) + Vector3.up * 0.9f;
            one.Watch(Vector3.Lerp(sweep, eye, hold), 0.55f + 0.3f * hold, 0.5f);
            if (At(2.7f)) Sound(one.Head, OfficeAudio.Breathing(), 0.5f, 0.8f, 5f);
            heartRate = 92f + 46f * Smooth(1f, 4f, t);
            heartVolume = 0.4f + 0.35f * Smooth(1f, 4f, t);
            tunnel = 0.22f * Smooth(1.5f, 3.5f, t);
            unsteady = 1.3f + 0.6f * Smooth(1.5f, 3.5f, t);
        });

        // ---- the chair creaks. Its steps stop.
        var ear = seat + toDoor * 0.60f - ahead * 0.06f;
        // What little light there is on its teeth.
        var breathed = Lamp("Teeth", seat + Vector3.up * 0.25f - ahead * 0.25f, new Color(1f, 0.62f, 0.5f), 1.6f, 0f, OnlyThem);
        yield return Shot(3.75f, (t, u) =>
        {
            if (At(0f)) one.Act("Listen", 0f, 0.8f, 0.5f);
            if (At(0.7f)) { Sound(OfficeAudio.Scrape(0), 0.14f, 1.7f); }
            if (t < 0.8f) { one.Walk(past, "Walking", pace, 95f); Step(ref stepped, one, 0.5f); }
            else if (At(0.8f)) one.Hold("Listen", 0.2f);
            // It doesn't turn round. It has no need to.
            one.Watch(one.Head + one.Forward, t > 1.5f ? 0.2f : 0.5f, 0.5f);
            if (t < 2.75f) Look(one.Head, 0.6f);
            if (At(2.0f))
            {
                // Up on its hind legs, its head coming up to the height of theirs.
                other.Act("Attack1", 0.088f, 0.05f, 0f);
                other.Stand(new Vector3(ear.x, floorY, ear.z) + toDoor * 0.9f, -toDoor);
            }
            heartRate = t < 1.4f ? 138f : 0f;
            if (At(2.3f)) Say(there, "There you are.", 0.75f, ear, 0.94f, 0.05f);
            if (t < 2.0f) return;
            other.Jaw(20f);
            other.Watch(eye, 0.35f, 0.1f);
            other.HeadOver(ear);
            breathed.intensity = 0.55f * Smooth(2.6f, 3.2f, t);
            // Round to it: there is only a mouth.
            if (t > 2.9f) Look(other.Head, 0.42f);
            tunnel = 0.22f;
        });
        Sound(EndingAudio.Breath(true, 2), 0.5f, 1.6f);
        yield return Shot(0.34f, (t, u) =>
        {
            if (At(0f)) { other.Figure.Animator.speed = 1.0f; Write("", 0.01f); }
            float k = u * u;
            other.Jaw(20f + 34f * Mathf.Clamp01(u * 2f));
            other.Watch(eye, 0.35f, 0.05f);
            other.HeadOver(Vector3.Lerp(ear, eye + toDoor * 0.02f, k));
            Look(other.Head, 0.12f);
            level = 1f - Smooth(0.72f, 1f, u);
            if (At(0.2f)) Sound(EndingAudio.Bite(), 1f);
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
        var lens = Corner(way.In(0.3f) + Vector3.up * 0.8f, chair);
        var infrared = Lamp("Infrared", lens, Color.white, 9f, 5.5f, Everything, Vector3.Lerp(way.In(0.4f) + Vector3.up * 0.5f, chair, 0.4f), 100f, true);
        one.Stand(way.In(0.65f), -way.inward);
        one.Act("Call", 0f, 0.7f, 0f);
        var own = EndingVoice.Say(EndingVoice.Who.Operator, "LineOperator", Anybody, 0.35f, true);
        // It gives off heat: in infrared it is the brightest thing in the room.
        var warmth = Lamp("Warmth", Vector3.Lerp(way.In(0.6f), lens, 0.45f), Color.white, 5f, 5f, OnlyThem);
        Camera00(lens, way.In(0.5f) + Vector3.up * 0.8f, chair, "CAM 00   CONTROL ROOM\nINFRARED   +00:40:12");
        yield return Shot(9.2f, (t, u) =>
        {
            if (At(0f)) Under(AnomalyAudio.Hum(), 0.12f);
            one.Jaw(17f + 3f * Mathf.Sin(t * 1.3f));
            if (At(1.7f)) Say(own, "Hello?   Is there anybody there?", 0.7f, null, 1f, 1.2f);
            if (At(4.1f)) Label("CAM 00   CONTROL ROOM\nINFRARED   +00:40:12\nVOICE MATCH:  OPERATOR ON DUTY");
            if (At(4.1f)) Sound(AnomalyAudio.Click(), 0.3f);
            foreach (float at in new[] { 6.0f, 6.55f, 7.1f, 7.62f, 8.1f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 9f)), 0.1f + (at - 6f) * 0.12f, 0.95f);
            // Somebody is coming to see. It steps back from the door, out of the light of it.
            if (t > 6.9f) one.Watch(one.At + one.Forward * 3f + Vector3.up * 0.4f, 0.7f, 0.6f);
            if (t > 8.95f) level = 0f;
        });
        infrared.enabled = warmth.enabled = false;
        Under(null, 0f);
    }

    Light emergency, rim, sheen;
    const float Glow = 4.4f;
    float stepped;

    void Lamps(Way way)
    {
        // Out in the hall, over and behind whoever stands in the door.
        // On its back as it comes in, and a little off the wet of it on the operator's side: enough to know what it is.
        rim = Lamp("Rim", way.In(0.05f) + Vector3.up * 2.0f, new Color(1f, 0.16f, 0.09f), 5.5f, 0f, OnlyThem);
        sheen = Lamp("Sheen", seat + Vector3.up * 0.75f + ahead * 0.5f, new Color(0.62f, 0.72f, 0.80f), 4.5f, 0f, OnlyThem);
        emergency = Lamp("Emergency", way.hall - way.inward * 0.35f + Vector3.up * 2.2f, new Color(1f, 0.13f, 0.07f), 6.5f, 0f, Everything, null, 60f, true);
    }

    /// <summary>Claws on the floor, one for every stretch of it that it covers.</summary>
    void Step(ref float walked, EndingActor who, float volume)
    {
        float before = walked;
        walked += (who.At - lastAt).magnitude > 0.5f ? 0f : (who.At - lastAt).magnitude;
        lastAt = who.At;
        if (Mathf.Floor(walked / 0.27f) > Mathf.Floor(before / 0.27f)) Sound(who.At, OfficeAudio.Step(1, Random.Range(0, 5)), volume * Random.Range(0.75f, 1f), Random.Range(0.85f, 1.05f), 9f);
    }

    Vector3 lastAt;
}
