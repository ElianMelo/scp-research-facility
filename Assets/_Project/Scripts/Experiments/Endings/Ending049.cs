using System.Collections;
using UnityEngine;

/// <summary>
/// SCP-049, "The Plague Doctor". It is courteous, it believes it is curing people, and it is gentle about it. So: a knock
/// at the open door, and a bow. It asks after the operator's health, sees the Pestilence in them, and puts a hand to
/// their throat, which is all it takes. What comes after is the cure, seen from the table in the moments the eyes come
/// open, and then the patient, back in the chair, looking at what used to be their hands.
/// (Its own words here are the game's. Game addition: that the dead still see a little of it.)
/// </summary>
public sealed class Ending049 : Ending
{
    const string Evening = "G UH D IY1 V N IH NG , D AA1 K T ER .";
    const string Unwell = "Y UW D OW1 N T L UH K S OW1 V EH R IY W EH1 L .";
    const string Smell = "HH AH1 SH . AY K AE N S IY1 IH T IH N Y AO R AY1 Z .";
    const string Pestilence = "P EH1 S T IH L EH N S .";
    const string Afraid = "D UW N AA1 T B IY AX F R EY1 D .";
    const string Still = "B IY S T IH1 L . Y UW AA R AO1 L R AY1 T .";
    const string ThereItIs = "AA1 . DH EH1 R IH T IH Z .";
    const string Cured = "Y UW AA R K Y UH1 R D .";

    protected override (string, string, string[]) File => ("049-17", "REDESIGNATED SCP-049-2", new[]
    {
        "Found at the desk three hours later. Upright. Breathing. No pulse.",
        "",
        "It did not answer to its name. The incisions had been closed with great care.",
        "",
        "SCP-049 went back to its cell when asked and washed its hands. It says that the operation was a success, and that it is sorry they were not friends for longer.",
    });

    static AudioClip Voice(string take, string line, float echo = 0.25f) => EndingVoice.Say(EndingVoice.Who.Doctor, take, line, echo);

    protected override IEnumerator Story()
    {
        var evening = Voice("LineEvening", Evening, 0.35f);
        var unwell = Voice("LineUnwell", Unwell);
        var smell = Voice("LineSmell", Smell);
        var pestilence = Voice("LinePestilence", Pestilence);
        var afraid = Voice("LineAfraid", Afraid, 0.12f);
        var way = AnyWay();
        var toDoor = Vector3.ProjectOnPlane(way.frame - seat, Vector3.up).normalized;
        var doctor = Actor();
        yield return Black(1.4f);

        // ---- it has stopped. All of it.
        Sit();
        MakeWay(way.In(-0.4f), seat);
        doctor.Stand(way.In(-0.12f), way.inward);
        doctor.Act("StandFolded", 0.2f, 0.8f, 0f);
        doctor.Eyes = true;
        var candle = Lamp("Door", way.In(0.75f) + Vector3.up * 2.15f, new Color(1f, 0.82f, 0.58f), 3.4f, 1.5f, OnlyThem | Room, way.In(-0.1f) + Vector3.up * 0.9f, 95f);
        yield return Shot(3.6f, (t, u) =>
        {
            level = Smooth(0f, 0.6f, t);
            RoomLight = 0.62f;
            ScreenLight = 0.8f;
            if (At(0f)) { World(0.5f, 0.8f); breathRate = 20f; breathVolume = 0.2f; }
            if (t < 2.25f) Look(Monitor, 0.8f);
            else Look(way.frame + Vector3.up * 1.5f, 0.9f);
            if (At(1.1f)) { Sound(way.frame + Vector3.up * 1.3f, OfficeAudio.Knock(0), 0.7f, 0.92f); World(0.12f, 1f); }
        });

        // ---- it bows.
        yield return Shot(5.2f, (t, u) =>
        {
            Look(Vector3.Lerp(way.frame + Vector3.up * 1.5f, doctor.Head, 0.7f), 0.8f);
            Zoom(BaseFov - 10f, 2.4f);
            if (At(0.5f)) doctor.Act("Bow", 0f, 0.85f, 0.4f);
            if (At(3.25f)) doctor.Act("StandFolded", 0f, 0.8f, 0.5f);
            if (At(1.5f)) Say(evening, "Good evening, doctor.", 0.75f, doctor.Head);
            if (t > 2.9f) doctor.Watch(eye, 0.9f, 0.7f, 5f);
            if (At(3.4f)) breathRate = 26f;
        });

        // ---- up, and back from it. It comes on as one comes up to a bed.
        var back = Floor(seat - toDoor * 0.95f - ahead * 0.75f, 0.9f);
        var stood = new Vector3(back.x, floorY + 1.62f, back.z);
        var facing = Vector3.ProjectOnPlane(way.frame - stood, Vector3.up).normalized;
        var close = Floor(back + facing * 0.92f, 0.35f);
        close = back + (close - back).normalized * 0.92f;
        if (legs != null) legs.LeaveChair(true, Vector3.ProjectOnPlane(seat + ahead * 0.05f, Vector3.up), 35f);
        yield return Shot(7.0f, (t, u) =>
        {
            Move(stood, 2.3f);
            Look(doctor.Head, 0.7f);
            Zoom(BaseFov - 2f, 1.5f);
            unsteady = 1.5f;
            if (At(0.05f)) Sound(OfficeAudio.Scrape(1), 0.3f, 1.25f);
            foreach (float at in new[] { 0.7f, 1.25f, 1.85f }) if (At(at)) Sound(OfficeAudio.Step(0, Mathf.RoundToInt(at * 7f)), 0.28f, 1.05f);
            if (t > 0.9f && !doctor.Walk(close, "Stroll", 0.52f)) Tread(doctor);
            else if (t > 1.5f) { doctor.Act("StandFolded", 0f, 0.8f, 0.6f); doctor.Turn(eye); }
            doctor.Watch(eye, 0.95f, 0.5f, 8f * Smooth(2f, 4f, t));
            if (At(2.3f)) Say(unwell, "You don't look so very well.", 0.8f, doctor.Head);
            if (At(3.4f)) { heartRate = 96f; heartVolume = 0.35f; }
            heartRate = t > 3.4f ? 96f + 20f * u : 0f;
        });

        // ---- it looks them over.
        yield return Shot(7.4f, (t, u) =>
        {
            Look(doctor.Head + Vector3.down * 0.04f, 0.6f);
            Zoom(BaseFov - 12f, 4f);
            if (!doctor.Walk(close, "Stroll", 0.5f)) { } else { doctor.Act("StandFolded", 0f, 0.7f, 0.6f); doctor.Turn(eye); }
            // Down to the chest, up to the throat, and then it holds quite still, breathing in.
            var where = t < 1.7f ? eye + Vector3.down * 0.55f : t < 3.1f ? eye + Vector3.down * 0.18f : eye;
            doctor.Watch(where, 1f, 0.8f, 8f + 13f * Smooth(1.2f, 3f, t));
            doctor.Lean(7f * Smooth(0.6f, 3.2f, t));
            if (At(0.9f)) Say(smell, "Hush.   I can see it in your eyes.", 0.85f, doctor.Head);
            if (At(5.0f)) Say(pestilence, "Pestilence.", 0.8f, doctor.Head);
            heartRate = 116f + 14f * u;
            heartVolume = 0.35f + 0.25f * u;
            tunnel = 0.16f * u;
            unsteady = 1.5f + 0.5f * u;
        });

        // ---- the hand.
        float up = 0f;
        yield return Shot(4.3f, (t, u) =>
        {
            Look(Vector3.Lerp(doctor.Head, doctor.Hand(true), 0.35f * Smooth(0.6f, 2f, t) * (1f - Smooth(2.4f, 3.3f, t))), 0.6f);
            doctor.Lean(7f + 5f * u);
            doctor.Watch(eye, 1f, 0.6f, 21f);
            if (At(0.15f)) Say(afraid, "Do not be afraid.", 0.85f, doctor.Head, 0.97f);
            up = Smooth(0.7f, 3.0f, t);
            var view = Gaze;
            var throat = eye + view * new Vector3(0.10f, -0.155f, 0.13f);
            var low = doctor.At + doctor.Forward * 0.34f + Vector3.up * 1.02f - Vector3.Cross(Vector3.up, doctor.Forward) * -0.2f;
            var mid = eye + view * new Vector3(0.16f, -0.13f, 0.36f);
            var hand = t < 2.1f ? Vector3.Lerp(low, mid, Smooth(0.7f, 2.1f, t)) : Vector3.Lerp(mid, throat, Smooth(2.1f, 3.05f, t));
            doctor.Reach(true, hand, up > 0f ? Mathf.Clamp01(up * 4f) : 0f, (view * new Vector3(-0.35f, 0.75f, -0.55f)).normalized);
            if (At(2.6f)) breathRate = 0f;
            if (At(3.05f))
            {
                // It touches them, and there is nothing to be heard at all.
                Quiet();
                World(0f, 30f);
                Muffle(0.85f);
                Under(EndingAudio.Ring(), 0.12f);
                Beat(0.9f, 0.7f);
            }
            if (t < 3.05f) { heartRate = 130f; return; }
            heartRate = 0f;
            fade = Smooth(3.05f, 3.7f, t) * 0.75f;
            tunnel = 0.16f + 0.3f * Smooth(3.05f, 4.1f, t);
            blur = 0.35f * Smooth(3.1f, 4.2f, t);
        });

        // ---- down.
        var fallen = new Vector3(stood.x, floorY + 0.13f, stood.z) - facing * 0.25f;
        yield return Shot(3.9f, (t, u) =>
        {
            float drop = Mathf.Clamp01(t / 0.95f);
            eye = Vector3.Lerp(stood, fallen, drop * drop);
            roll = 82f * Smooth(0.15f, 0.98f, t) - 5f * Mathf.Sin(Mathf.Clamp01((t - 0.98f) * 4f) * Mathf.PI);
            Look(t < 0.5f ? doctor.Head : doctor.At + Vector3.up * 0.28f, 0.7f);
            fade = 0.8f;
            blur = 0.35f + 0.3f * u;
            tunnel = 0.46f + 0.25f * u;
            unsteady = 0f;
            if (At(0.93f)) Sound(EndingAudio.Fall(), 0.8f);
            if (At(1.9f)) Beat(0.7f, 0.6f);
            if (At(1.2f)) doctor.Act("Examine", 0.05f, 0.7f, 0.8f);
            doctor.Lean(12f * (1f - Smooth(0.6f, 1.4f, t)));
            lids = 0.45f * Smooth(1.2f, 2.2f, t) + 0.55f * Smooth(2.7f, 3.5f, t);
        });
        doctor.Lean(0f);
        candle.enabled = false;
        yield return Black(2.1f, t => { if (At(0.6f)) Sound(OfficeAudio.Latch(), 0.25f, 0.8f, 0.3f); if (At(1.3f)) Sound(OfficeAudio.Latch(), 0.2f, 0.95f, 0.2f); });

        // ---- the table. The eyes come open twice.
        if (legs != null) legs.LeaveChair(false, Vector3.zero, 0f);
        RoomLight = 0.1f;
        ScreenLight = 0.3f;
        var ground = Floor(office.Behind, 0.8f);
        var cut = -toDoor;
        doctor.Stand(ground, cut);
        doctor.Act("Operate", 0f, 0.8f, 0f);
        doctor.Eyes = true;
        var side = Vector3.Cross(Vector3.up, cut);
        // Lying on their back, their head to its left, the lamp over it.
        var table = ground + cut * 0.46f + side * -0.36f + Vector3.up * 1.0f;
        var lamp = Lamp("Surgery", ground + cut * 0.42f + Vector3.up * (ceilingY - 0.12f), new Color(1f, 0.93f, 0.78f), 4f, 9f, OnlyThem | Room, ground + cut * 0.35f + Vector3.up, 88f, true);
        var kind = Lamp("Bounce", table + cut * 0.35f + Vector3.up * 0.1f, new Color(1f, 0.86f, 0.7f), 1.6f, 0.35f, OnlyThem);
        yield return Table(5.6f, doctor, table, Voice("LineStill", Still), "Be still.   You are all right.", 1.0f, 0.22f, 0.42f);
        yield return Black(1.3f, t => { if (At(0.5f)) Sound(EndingAudio.Wet(1), 0.4f, 0.8f); });
        doctor.Stand(ground, cut, 13f);
        yield return Table(4.6f, doctor, table - side * -0.08f, Voice("LineThereItIs", ThereItIs), "Ah.   There it is.", 0.8f, 0.10f, 0.30f);
        lamp.enabled = kind.enabled = false;
        yield return Black(3.0f, t =>
        {
            if (At(0f)) Under(null, 0f);
            if (At(1.9f)) Beat(1f, 0.5f);
        });

        // ---- three hours later.
        Sit();
        Muffle(0.25f);
        World(0.25f, 0.5f);
        RoomLight = 0.7f;
        ScreenLight = 1f;
        Veins = 1f;
        var beside = Floor(seat + toDoor * 0.95f + ahead * 0.05f, 0.6f);
        doctor.Stand(beside, Vector3.ProjectOnPlane(seat - beside, Vector3.up));
        doctor.Act("StandFolded", 0.4f, 0.7f, 0f);
        var moan = SoundBank.Take("CuredMoan", 1) ?? EndingAudio.Breath(false, 2);
        var cured = Voice("LineCured", Cured, 0.15f);
        yield return Shot(9.6f, (t, u) =>
        {
            lids = 1f - Smooth(0.2f, 1.6f, t) * 0.88f;
            veil = 0.9f;
            fade = 0.25f;
            blur = 0.5f - 0.32f * Smooth(1.5f, 4f, t);
            twice = 0.75f - 0.45f * Smooth(1.5f, 5f, t);
            tunnel = 0.18f;
            unsteady = 0.7f;
            if (hands != null) hands.Shown = t > 1.7f && t < 6.3f;
            Shaking = 0.25f;
            // The head hangs. It comes up as if it weighed more than it did.
            if (t < 5.2f) Look(Monitor + Vector3.down * (0.46f - 0.14f * Smooth(1f, 4f, t)), 1.6f);
            else Look(doctor.Head, 2.4f);
            Roll(t < 5.2f ? 7f : 15f, 2f);
            if (At(2.6f)) Sound(moan, 0.75f, 0.92f);
            doctor.Watch(eye, 1f, 0.6f, 10f);
            if (At(5.4f)) Say(cured, "You are cured.", 0.85f, doctor.Head);
            if (At(7.5f)) { doctor.Act("Bow", 0f, 0.7f, 0.5f); Sound(SoundBank.Take("CuredMoan", 3) ?? moan, 0.6f, 0.86f); }
            level = 1f - Smooth(9.0f, 9.5f, t);
        });
        if (hands != null) hands.Shown = false;
        Veins = Shaking = 0f;
    }

    /// <summary>A moment on the table: the lids come half up, it is at work over them, and they go down again.</summary>
    IEnumerator Table(float seconds, EndingActor doctor, Vector3 table, AudioClip line, string words, float at, float shut, float soft)
    {
        eye = table;
        LookNow(doctor.Head + Vector3.down * 0.18f);
        yield return Shot(seconds, (t, u) =>
        {
            unsteady = 0.25f;
            Look(doctor.Head + Vector3.down * 0.16f, 1.5f);
            roll = -9f;
            float open = Smooth(0f, 1.2f, t) * (1f - Smooth(seconds - 1.2f, seconds - 0.1f, t));
            lids = 1f - open * (0.74f - shut + 0.07f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.9f));
            blur = soft + 0.35f * (1f - open);
            twice = 0.5f * soft + 0.25f * (1f - open);
            fade = 0.42f;
            tunnel = 0.22f;
            doctor.Watch(table + Vector3.down * 0.05f + (doctor.At - table) * 0.2f, 0.8f, 0.6f, 12f);
            if (At(at)) Say(line, words, 0.8f, doctor.Head);
            if (At(0.4f)) Sound(EndingAudio.Wet(0), 0.32f, 0.9f, 0.15f);
            if (At(seconds * 0.55f)) Sound(EndingAudio.Wet(2), 0.38f, 0.85f, 0.2f);
            if (At(seconds * 0.8f)) Sound(EndingAudio.Crack(1), 0.2f, 0.8f, 0.2f);
        });
    }

    float walked;
    Vector3 lastAt;

    void Tread(EndingActor who)
    {
        float before = walked, d = (who.At - lastAt).magnitude;
        lastAt = who.At;
        walked += d > 0.5f ? 0f : d;
        if (Mathf.Floor(walked / 0.52f) > Mathf.Floor(before / 0.52f)) Sound(who.At, OfficeAudio.Step(0, Random.Range(0, 4)), 0.42f, 0.82f, 9f);
    }
}
